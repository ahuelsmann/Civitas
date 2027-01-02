extends RefCounted

# Civitas #114 — Zoom Layer 2: Planetary System / Sector Renderer
# Renders the active StarSystemBlueprint (e.g. SOL or KEPLER) against a crimson-copper & deep-cobalt
# volumetric space nebula sky with radiant central star, textured 3D orbiting planets, translucent
# planetary rings, crisp elliptical orbit rings, raycast selection, and 2D screen-projected planet labels.

const COMFORTABLE_MIN_DIST := 18.0
const COMFORTABLE_MAX_DIST := 98.0
const DEFAULT_DIST := 60.0
const ENTER_SURFACE_TARGET_MIN := 14.5
const ENTER_SURFACE_THRESHOLD := 16.5
const LANDING_FROM_SURFACE_DIST := 26.0
const EXIT_GALAXY_TARGET_MAX := 112.0
const EXIT_GALAXY_THRESHOLD := 104.0
const LANDING_FROM_GALAXY_DIST := 84.0
const PAN_LIMIT := 46.0
const EMBEDDED_SCALE := 0.095

var root: Node3D
var cam: Camera3D
var world_env: WorldEnvironment
var label_layer: CanvasLayer
var embedded_mode: bool = false

var active_system: Dictionary = {}
var selected_planet: Dictionary = {}

var _planet_entries: Array[Dictionary] = []
var _moon_entries: Array[Dictionary] = []
var _resource_entries: Array[Dictionary] = []
var _comet_entries: Array[Dictionary] = []
var _binary_stars: Array[Dictionary] = []
var _asteroid_belt_mmi: MultiMeshInstance3D
var _asteroid_belt_mm: MultiMesh
var _asteroid_seeds: Array[Dictionary] = []
var _orbit_ring_nodes: Array[MeshInstance3D] = []
var orbit_rings_enabled: bool = true
var _selection_ring: MeshInstance3D
var _orbit_time: float = 0.0
var _is_active: bool = false

var _target_focus := Vector3.ZERO
var _current_focus := Vector3.ZERO
var _target_yaw: float = 0.52
var _current_yaw: float = 0.52
var _target_pitch: float = 0.46
var _current_pitch: float = 0.46
var _target_dist: float = DEFAULT_DIST
var _current_dist: float = DEFAULT_DIST
var _pending_enter_down: bool = false
var _pending_exit_up: bool = false
var _zoom_transition_locked: bool = false
var _is_orbiting := false
var _is_panning := false
var zoom_speed_mult: float = 1.0
var pan_speed_mult: float = 1.0
var _mouse_down_pos := Vector2.ZERO
var _mouse_dragged := false
var _zoom_anchor_active := false
var _zoom_anchor_world := Vector3.ZERO
var _zoom_anchor_ray_dir := Vector3.DOWN
var _last_zoom_world_xz := Vector3.ZERO
var _has_last_zoom_world := false
var _last_click_time_ms: int = 0
var _last_click_id: String = ""

var _on_planet_selected: Callable
var _on_planet_land_requested: Callable
var on_zoom_enter_down: Callable
var on_zoom_exit_up: Callable


func build(parent: Node3D, on_selected: Callable, on_land_requested: Callable) -> void:
	embedded_mode = false
	_on_planet_selected = on_selected
	_on_planet_land_requested = on_land_requested

	root = Node3D.new()
	root.name = "PlanetarySystemRoot"
	root.visible = false
	parent.add_child(root)

	cam = Camera3D.new()
	cam.name = "PlanetarySystemCamera"
	cam.fov = 40.0
	cam.near = 0.2
	cam.far = 1600.0
	root.add_child(cam)

	label_layer = CanvasLayer.new()
	label_layer.name = "PlanetarySystemLabels"
	label_layer.layer = 5
	label_layer.visible = false
	parent.add_child(label_layer)


func build_embedded(
	galaxy_root: Node3D,
	shared_cam: Camera3D,
	label_parent: Node,
	on_selected: Callable,
	on_land_requested: Callable
) -> void:
	embedded_mode = true
	_on_planet_selected = on_selected
	_on_planet_land_requested = on_land_requested

	root = Node3D.new()
	root.name = "EmbeddedPlanetarySystemRoot"
	root.visible = false
	root.scale = Vector3.ONE * EMBEDDED_SCALE
	galaxy_root.add_child(root)

	cam = shared_cam

	label_layer = CanvasLayer.new()
	label_layer.name = "PlanetarySystemLabels"
	label_layer.layer = 5
	label_layer.visible = false
	label_parent.add_child(label_layer)


func update_embedded(delta: float, reveal_weight: float, equiv_dist: float) -> void:
	if not embedded_mode or root == null:
		return
	var vis := reveal_weight > 0.01
	root.visible = vis
	if not vis:
		_is_active = false
		if label_layer:
			label_layer.visible = false
		return
	root.scale = Vector3.ONE * (EMBEDDED_SCALE * clampf(reveal_weight, 0.01, 1.0))
	_orbit_time += delta
	_current_dist = equiv_dist
	_update_planet_positions()
	var show_lbls := reveal_weight > 0.35
	_is_active = show_lbls
	if label_layer:
		label_layer.visible = show_lbls
	if show_lbls:
		_update_labels()


func pick_embedded(screen_pos: Vector2) -> bool:
	if not embedded_mode or root == null or not root.visible:
		return false
	return _pick_planet_at(screen_pos)


static func _safe_str_field(d: Dictionary, key: String) -> String:
	var v = d.get(key, null)
	if v == null:
		return ""
	var s := str(v).strip_edges()
	return "" if (s.is_empty() or s == "<null>") else s


func _make_moon_dict(raw_md: Dictionary) -> Dictionary:
	var md: Dictionary = raw_md.duplicate(true)
	md["canLand"] = bool(raw_md.get("canLand", false))
	md["isMoon"] = true
	md["surfaceBlueprintId"] = _safe_str_field(raw_md, "surfaceBlueprintId")
	return md


func _find_closest_body_in_space(world_xz: Vector3, use_global: bool, landable_only: bool = true) -> Dictionary:
	_update_planet_positions()
	var s_scale := 1.0
	if use_global and root != null:
		s_scale = maxf(root.global_transform.basis.get_scale().x, 1e-4)

	# Rule A (Unified #1756 + #1759): Visible planet body first (visual_radius * 1.05), landable OR not!
	var hit_planet_d2 := 1e12
	var hit_planet_entry: Dictionary = {}
	var fallback_planet_d2 := 1e12
	var fallback_planet: Dictionary = {}

	for pe in _planet_entries:
		var d: Dictionary = pe["data"]
		var node: Node3D = pe["node"]
		var ppos: Vector3 = node.global_position if use_global else node.position
		var dx := ppos.x - world_xz.x
		var dz := ppos.z - world_xz.z
		var d2 := dx * dx + dz * dz
		var vis_r := float(pe.get("visual_radius", 0.5)) * 1.05 * s_scale
		if d2 <= vis_r * vis_r and d2 < hit_planet_d2:
			hit_planet_d2 = d2
			hit_planet_entry = pe
		if (not landable_only or bool(d.get("canLand", false))) and d2 < fallback_planet_d2:
			fallback_planet_d2 = d2
			fallback_planet = d

	if not hit_planet_entry.is_empty():
		var hd: Dictionary = hit_planet_entry["data"]
		if not landable_only or bool(hd.get("canLand", false)):
			return hd
		# Hit planet is NOT landable -> pick its nearest landable moon (e.g. Jupiter->Europa, Saturn->Titan); if none, block landing!
		var hit_pid := str(hd.get("id", ""))
		var best_pm_d2 := 1e12
		var best_pm: Dictionary = {}
		for me in _moon_entries:
			if str(me.get("parent_id", "")) != hit_pid:
				continue
			var raw_md: Dictionary = me["data"]
			if not bool(raw_md.get("canLand", false)):
				continue
			var gpos := (me["node"] as Node3D).global_position
			var mpos: Vector3 = gpos if use_global else (root.to_local(gpos) if root else gpos)
			var dx := mpos.x - world_xz.x
			var dz := mpos.z - world_xz.z
			var d2 := dx * dx + dz * dz
			if d2 < best_pm_d2:
				best_pm_d2 = d2
				best_pm = _make_moon_dict(raw_md)
		if not best_pm.is_empty():
			return best_pm
		return {"_blocked_non_landable": true, "id": str(hd.get("id", ""))}

	# Rule B: Else nearest moon whose click radius is hit (max(2.4 * r, 0.72))
	var best_moon_d2 := 1e12
	var best_moon: Dictionary = {}
	for me in _moon_entries:
		var raw_md: Dictionary = me["data"]
		var moon_can_land := bool(raw_md.get("canLand", false))
		if landable_only and not moon_can_land:
			continue
		var gpos := (me["node"] as Node3D).global_position
		var mpos: Vector3 = gpos if use_global else (root.to_local(gpos) if root else gpos)
		var dx := mpos.x - world_xz.x
		var dz := mpos.z - world_xz.z
		var d2 := dx * dx + dz * dz
		var m_hit_r := maxf(float(me.get("visual_radius", 0.25)) * 2.4, 0.72) * s_scale
		if d2 <= m_hit_r * m_hit_r and d2 < best_moon_d2:
			best_moon_d2 = d2
			best_moon = _make_moon_dict(raw_md)
	if not best_moon.is_empty():
		return best_moon

	# Rule C: Fallback to nearest landable planet
	return fallback_planet


func find_closest_planet_to_world_global(world_xz: Vector3, landable_only: bool = true) -> Dictionary:
	return _find_closest_body_in_space(world_xz, true, landable_only)


func get_planet_global_pos(planet_id_or_surface_id: String) -> Vector3:
	_update_planet_positions()
	for pe in _planet_entries:
		var d: Dictionary = pe["data"]
		var pid := str(d.get("id", ""))
		var sid := str(d.get("surfaceBlueprintId", ""))
		if pid == planet_id_or_surface_id or (not sid.is_empty() and sid == planet_id_or_surface_id):
			return (pe["node"] as Node3D).global_position
	for me in _moon_entries:
		var md: Dictionary = me["data"]
		var mid := str(md.get("id", ""))
		var msid := str(md.get("surfaceBlueprintId", ""))
		if mid == planet_id_or_surface_id or (not msid.is_empty() and msid == planet_id_or_surface_id):
			return (me["node"] as Node3D).global_position
	return root.global_position if root else Vector3.ZERO


func load_system(system_dict: Dictionary) -> void:
	active_system = system_dict
	selected_planet = {}
	_orbit_time = 0.0
	_clear_system_nodes()

	# 1. Crimson-Copper & Deep-Cobalt Space Nebula Environment (skipped in unified embedded galaxy mode)
	if embedded_mode:
		root.position = Vector3(
			float(system_dict.get("galaxyX", 0.0)),
			float(system_dict.get("galaxyY", 0.0)),
			float(system_dict.get("galaxyZ", 0.0))
		)
	else:
		var sky_mat := ShaderMaterial.new()
		sky_mat.shader = load("res://shaders/space_nebula_sky.gdshader")
		sky_mat.set_shader_parameter("nebula_intensity", 1.15)
		sky_mat.set_shader_parameter("warm_nebula_weight", 1.12)
		sky_mat.set_shader_parameter("star_density", 1.15)

		var sky := Sky.new()
		sky.sky_material = sky_mat

		var env := Environment.new()
		env.background_mode = Environment.BG_SKY
		env.sky = sky
		env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
		env.ambient_light_color = Color(0.18, 0.22, 0.34)
		env.ambient_light_energy = 0.38
		env.tonemap_mode = Environment.TONE_MAPPER_AGX
		env.tonemap_exposure = 1.05
		env.tonemap_white = 6.5
		env.glow_enabled = true
		env.glow_intensity = 0.42
		env.glow_strength = 0.85
		env.glow_bloom = 0.18
		env.glow_hdr_threshold = 0.95

		world_env = WorldEnvironment.new()
		world_env.name = "SystemSpaceEnvironment"
		world_env.environment = env
		if _is_active:
			root.add_child(world_env)

	# 2. Radiant Central Star (Varied Size & Color, or Twin Orbiting Binary Suns!) + Corona Halo
	var spectral := str(system_dict.get("spectralKind", "yellowG"))
	var is_binary := bool(system_dict.get("isBinary", false)) or (spectral == "binaryCyanViolet")
	var raw_star_r := float(system_dict.get("starRadius", 1.3))
	var star_radius := _resolve_visual_star_radius(spectral, raw_star_r)

	if is_binary:
		_spawn_binary_stars(star_radius)
	else:
		var star_colors := _spectral_colors(spectral)
		var star_mesh := SphereMesh.new()
		star_mesh.radius = star_radius
		star_mesh.height = star_radius * 2.0
		star_mesh.radial_segments = 44
		star_mesh.rings = 28

		var star_mat := ShaderMaterial.new()
		star_mat.shader = load("res://shaders/star_corona_3d.gdshader")
		star_mat.set_shader_parameter("core_color", star_colors[0])
		star_mat.set_shader_parameter("plasma_color", star_colors[1])
		star_mat.set_shader_parameter("emission_boost", 2.65 if spectral == "redSupergiant" else (2.55 if spectral == "blueWhiteB" else 2.35))

		var star_node := MeshInstance3D.new()
		star_node.name = "CentralStar"
		star_node.mesh = star_mesh
		star_node.material_override = star_mat
		star_node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(star_node)

		var flare_quad := QuadMesh.new()
		var flare_mult := 8.8 if spectral == "redSupergiant" else (8.4 if spectral == "blueWhiteB" else 7.6)
		flare_quad.size = Vector2(star_radius * flare_mult, star_radius * flare_mult)
		var flare_mat := ShaderMaterial.new()
		flare_mat.shader = load("res://shaders/space_flare_billboard.gdshader")
		flare_mat.set_shader_parameter("flare_color", star_colors[1])
		flare_mat.set_shader_parameter("intensity", 1.85 if spectral == "redSupergiant" else 1.65)
		flare_mat.set_shader_parameter("is_wormhole", spectral == "wormhole")

		var star_flare := MeshInstance3D.new()
		star_flare.name = "CentralStarFlare"
		star_flare.mesh = flare_quad
		star_flare.material_override = flare_mat
		star_flare.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(star_flare)

		var sun_light := OmniLight3D.new()
		sun_light.name = "CentralStarLight"
		sun_light.light_color = star_colors[0].lerp(star_colors[1], 0.30)
		sun_light.light_energy = 10.5 if spectral == "redSupergiant" else 8.8
		sun_light.omni_range = 180.0 * (EMBEDDED_SCALE if embedded_mode else 1.0)
		sun_light.omni_attenuation = 0.22
		root.add_child(sun_light)

	# Subtle cool rim directional light so night sides of planets remain legible against deep space
	if not embedded_mode:
		var fill_light := DirectionalLight3D.new()
		fill_light.name = "NebulaFillLight"
		fill_light.light_color = Color(0.36, 0.52, 0.88)
		fill_light.light_energy = 0.34
		fill_light.rotation_degrees = Vector3(-35.0, -140.0, 0.0)
		root.add_child(fill_light)

	# 3. Orbiting 3D Planets + Terminator Atmospheres + Crisp Elliptical Orbit Rings + Labels
	var planets_raw: Variant = system_dict.get("planets", [])
	if planets_raw is Array:
		var idx := 0
		for p_var in (planets_raw as Array):
			if p_var is Dictionary:
				_spawn_planet(p_var as Dictionary, idx)
				idx += 1

	# 3b. Batched 3D Asteroid Belt — always placed as the outermost ring beyond the farthest planet!
	var belt_in := float(system_dict.get("asteroidBeltInnerRadius", 0.0))
	var belt_out := float(system_dict.get("asteroidBeltOuterRadius", 0.0))
	if belt_out > belt_in and belt_in > 3.0:
		var max_planet_orbit := 0.0
		for pe in _planet_entries:
			max_planet_orbit = maxf(max_planet_orbit, float(pe.get("orbit_r", 0.0)))
		var outer_belt_in := maxf(belt_in, max_planet_orbit + 3.2)
		var outer_belt_out := outer_belt_in + clampf(belt_out - belt_in, 2.6, 4.2)
		_spawn_asteroid_belt(outer_belt_in, outer_belt_out, str(system_dict.get("id", "sol")).hash())

	# 3c. Glowing Icy Comets with Tapered Cyan-Gold Tails pointing away from the star!
	var comet_count := int(system_dict.get("cometCount", 1))
	if comet_count > 0 and spectral != "wormhole":
		_spawn_comets(comet_count, str(system_dict.get("id", "sol")).hash())

	# 3d. Galactic Civilizations IV 3D Strategic Space Resources (clickable 3D orbiting nodes!)
	var res_raw: Variant = system_dict.get("spaceResources", [])
	if res_raw is Array:
		var r_idx := 0
		for r_var in (res_raw as Array):
			if r_var is Dictionary:
				_spawn_space_resource(r_var as Dictionary, r_idx)
				r_idx += 1

	# 4. Selection Ring (subtle glowing cyan orbital reticle around selected planet)
	_selection_ring = _create_orbit_ring_mesh(1.65, 0.055, Color(0.24, 0.94, 0.92, 0.92), 64)
	_selection_ring.name = "PlanetSelectionRing"
	_selection_ring.visible = false
	root.add_child(_selection_ring)

	# Default selection: first landable planet (e.g. Erde or Kepler-442b), else first planet
	var default_pick: Dictionary = {}
	for pe in _planet_entries:
		if bool(pe["data"].get("canLand", false)):
			default_pick = pe["data"]
			break
	if default_pick.is_empty() and not _planet_entries.is_empty():
		default_pick = _planet_entries[0]["data"]

	_target_focus = Vector3(-1.5, 0.0, 0.5)
	_current_focus = _target_focus
	_target_yaw = 0.42
	_current_yaw = _target_yaw
	_target_pitch = 0.46
	_current_pitch = _target_pitch
	_target_dist = DEFAULT_DIST
	_current_dist = _target_dist
	_pending_enter_down = false
	_pending_exit_up = false
	_update_planet_positions()
	if not embedded_mode:
		_sync_camera()

	if not default_pick.is_empty():
		select_planet(str(default_pick.get("id", "")))


func set_active(enabled: bool) -> void:
	_is_active = enabled
	if not enabled:
		_is_orbiting = false
		_is_panning = false
	if root:
		root.visible = enabled
	if label_layer:
		label_layer.visible = enabled
	if world_env:
		if enabled and world_env.get_parent() == null:
			root.add_child(world_env)
		elif not enabled and world_env.get_parent() != null:
			root.remove_child(world_env)
	if enabled and cam:
		cam.current = true
		_sync_camera()
		_update_labels()


func select_planet(planet_id: String) -> void:
	for pe in _planet_entries:
		var d: Dictionary = pe["data"]
		if str(d.get("id", "")) == planet_id:
			selected_planet = d
			if _selection_ring:
				var r := float(pe["visual_radius"])
				_selection_ring.scale = Vector3.ONE * (r * 1.18)
				_selection_ring.visible = true
			if _on_planet_selected.is_valid():
				_on_planet_selected.call(selected_planet)
			return
	for me in _moon_entries:
		var md: Dictionary = me["data"]
		if str(md.get("id", "")) == planet_id:
			var kind := str(md.get("kind", "barrenRock"))
			var explicit_surf := _safe_str_field(md, "surfaceBlueprintId")
			var surf_id := explicit_surf if not explicit_surf.is_empty() else ("kepler" if (kind == "iceWorld" or kind == "exoplanetLush") else ("earth" if (kind == "terrestrialEarth" or kind == "oceanWorld") else "mars"))
			selected_planet = md.duplicate(true)
			selected_planet["canLand"] = bool(md.get("canLand", false))
			selected_planet["isMoon"] = true
			selected_planet["surfaceBlueprintId"] = surf_id
			if _selection_ring:
				var mr := float(me["visual_radius"])
				_selection_ring.scale = Vector3.ONE * maxf(mr * 1.55, 0.38)
				_selection_ring.visible = true
			if _on_planet_selected.is_valid():
				_on_planet_selected.call(selected_planet)
			return
	for re in _resource_entries:
		var rd: Dictionary = re["data"]
		if str(rd.get("id", "")) == planet_id:
			selected_planet = rd.duplicate(true)
			selected_planet["isSpaceResource"] = true
			selected_planet["canLand"] = false
			if _selection_ring:
				_selection_ring.scale = Vector3.ONE * 1.15
				_selection_ring.visible = true
			if _on_planet_selected.is_valid():
				_on_planet_selected.call(selected_planet)
			return


func focus_on_planet(planet_id_or_surface_id: String, instant: bool = true) -> void:
	_update_planet_positions()
	var target_entry: Dictionary = {}
	for pe in _planet_entries:
		var d: Dictionary = pe["data"]
		var pid := str(d.get("id", ""))
		var sid := str(d.get("surfaceBlueprintId", ""))
		if pid == planet_id_or_surface_id or (not sid.is_empty() and sid == planet_id_or_surface_id):
			target_entry = pe
			break
	if target_entry.is_empty():
		return
	var d: Dictionary = target_entry["data"]
	select_planet(str(d.get("id", "")))
	var node: Node3D = target_entry["node"]
	var pos := Vector3(clampf(node.position.x, -PAN_LIMIT, PAN_LIMIT), 0.0, clampf(node.position.z, -PAN_LIMIT, PAN_LIMIT))
	_zoom_anchor_active = false
	_has_last_zoom_world = false
	_target_focus = pos
	if instant:
		_current_focus = pos
		_sync_camera()


func find_closest_planet_to_world(world_xz: Vector3, landable_only: bool = true) -> Dictionary:
	return _find_closest_body_in_space(world_xz, false, landable_only)


func set_orbit_rings_visible(enabled: bool) -> void:
	orbit_rings_enabled = enabled
	for ring_mi in _orbit_ring_nodes:
		if is_instance_valid(ring_mi):
			ring_mi.visible = enabled


func toggle_orbit_rings() -> bool:
	set_orbit_rings_visible(not orbit_rings_enabled)
	return orbit_rings_enabled


func set_zoom_transition_locked(locked: bool) -> void:
	_zoom_transition_locked = locked
	if locked:
		_pending_enter_down = false
		_pending_exit_up = false
		_target_dist = clampf(_target_dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)


func set_zoom_distance(dist: float, instant: bool = true) -> void:
	_pending_enter_down = false
	_pending_exit_up = false
	_zoom_anchor_active = false
	_target_dist = clampf(dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)
	if instant:
		_current_dist = _target_dist
		_sync_camera()


func update(delta: float) -> void:
	if not _is_active:
		return
	_handle_keyboard_pan(delta)
	_orbit_time += delta
	_update_planet_positions()

	var t := clampf(delta * 8.0, 0.0, 1.0)
	_current_yaw = lerp_angle(_current_yaw, _target_yaw, t)
	_current_pitch = lerpf(_current_pitch, _target_pitch, t)
	var zoom_blend := 1.0 - exp(-10.0 * delta)
	var cur_log := log(maxf(0.01, _current_dist))
	var tgt_log := log(maxf(0.01, _target_dist))
	var next_dist := exp(lerpf(cur_log, tgt_log, zoom_blend))
	_current_dist = _target_dist if absf(next_dist - _target_dist) <= 1e-4 else next_dist
	if _zoom_anchor_active and absf(_zoom_anchor_ray_dir.y) > 0.01:
		var cos_p := cos(_current_pitch)
		var offset_dir := Vector3(sin(_current_yaw) * cos_p, sin(_current_pitch), cos(_current_yaw) * cos_p)
		var t_cur := (0.0 - (_current_focus.y + offset_dir.y * _current_dist)) / _zoom_anchor_ray_dir.y
		if t_cur > 0.0:
			var cur_cam_pos := _zoom_anchor_world - _zoom_anchor_ray_dir * t_cur
			_current_focus = Vector3(
				clampf(cur_cam_pos.x - offset_dir.x * _current_dist, -PAN_LIMIT, PAN_LIMIT),
				0.0,
				clampf(cur_cam_pos.z - offset_dir.z * _current_dist, -PAN_LIMIT, PAN_LIMIT)
			)
		if absf(_current_dist - _target_dist) <= 1e-3:
			_zoom_anchor_active = false
	else:
		_current_focus = _current_focus.lerp(_target_focus, t)
	_sync_camera()
	_update_labels()

	if not _zoom_transition_locked:
		if _pending_enter_down and _current_dist <= ENTER_SURFACE_THRESHOLD:
			_pending_enter_down = false
			var probe_xz := _last_zoom_world_xz if _has_last_zoom_world else _current_focus
			var target_planet := find_closest_planet_to_world(probe_xz, true)
			if bool(target_planet.get("_blocked_non_landable", false)):
				# Non-landable planet with no landable moons -> stay in system, never fall back to selected_planet!
				_target_dist = maxf(_target_dist, ENTER_SURFACE_THRESHOLD + 0.6)
				return
			if target_planet.is_empty():
				target_planet = selected_planet
			if not target_planet.is_empty():
				select_planet(str(target_planet.get("id", "")))
			if on_zoom_enter_down.is_valid():
				on_zoom_enter_down.call(target_planet)
		elif _pending_exit_up and _current_dist >= EXIT_GALAXY_THRESHOLD:
			_pending_exit_up = false
			if on_zoom_exit_up.is_valid():
				on_zoom_exit_up.call()


func _handle_keyboard_pan(delta: float) -> void:
	var move_dir := Vector2.ZERO
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP):
		move_dir.y += 1.0
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN):
		move_dir.y -= 1.0
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT):
		move_dir.x -= 1.0
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT):
		move_dir.x += 1.0
	if move_dir.length_squared() > 0.001:
		_zoom_anchor_active = false
		move_dir = move_dir.normalized()
		var speed := _target_dist * 0.45 * pan_speed_mult * delta
		var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
		var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
		_target_focus += (right * move_dir.x + fwd * move_dir.y) * speed
		_target_focus.x = clampf(_target_focus.x, -PAN_LIMIT, PAN_LIMIT)
		_target_focus.z = clampf(_target_focus.z, -PAN_LIMIT, PAN_LIMIT)
	if Input.is_key_pressed(KEY_Q):
		_target_yaw -= 1.2 * delta
	if Input.is_key_pressed(KEY_E):
		_target_yaw += 1.2 * delta


func handle_input(event: InputEvent) -> void:
	if not _is_active:
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_zoom_toward_mouse(mb.position, pow(0.88, zoom_speed_mult))
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_zoom_toward_mouse(mb.position, pow(1.14, zoom_speed_mult))
		elif mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				_mouse_down_pos = mb.position
				_mouse_dragged = false
				if mb.shift_pressed:
					_is_panning = true
				else:
					_is_orbiting = true
			else:
				if not _mouse_dragged and not _is_panning:
					_pick_planet_at(mb.position)
				_is_orbiting = false
				_is_panning = false
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			_is_orbiting = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_MIDDLE:
			_is_panning = mb.pressed
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if (_is_orbiting or _is_panning) and mm.position.distance_to(_mouse_down_pos) > 5.0:
			_mouse_dragged = true
		if _is_orbiting:
			_zoom_anchor_active = false
			_target_yaw -= mm.relative.x * 0.0052
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0046, 0.16, 1.28)
		elif _is_panning:
			_zoom_anchor_active = false
			var pan_scale := _target_dist * 0.0014 * pan_speed_mult
			var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
			var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
			_target_focus += (-right * mm.relative.x + fwd * mm.relative.y) * pan_scale
			_target_focus.x = clampf(_target_focus.x, -PAN_LIMIT, PAN_LIMIT)
			_target_focus.z = clampf(_target_focus.z, -PAN_LIMIT, PAN_LIMIT)


func _zoom_toward_mouse(screen_pos: Vector2, zoom_factor: float) -> void:
	var old_dist := _target_dist
	var min_allowed := COMFORTABLE_MIN_DIST if _zoom_transition_locked else ENTER_SURFACE_TARGET_MIN
	var max_allowed := COMFORTABLE_MAX_DIST if _zoom_transition_locked else EXIT_GALAXY_TARGET_MAX
	var new_dist := clampf(old_dist * zoom_factor, min_allowed, max_allowed)
	if zoom_factor < 1.0:
		_pending_exit_up = false
		if not _zoom_transition_locked and new_dist < COMFORTABLE_MIN_DIST:
			_pending_enter_down = true
	else:
		_pending_enter_down = false
		if not _zoom_transition_locked and new_dist > COMFORTABLE_MAX_DIST:
			_pending_exit_up = true
	if absf(new_dist - old_dist) < 0.001:
		return
	_target_dist = new_dist
	if cam == null:
		return
	var origin := cam.project_ray_origin(screen_pos)
	var ray_dir := cam.project_ray_normal(screen_pos)
	if ray_dir.y > -0.01:
		return
	var t_hit := (0.0 - origin.y) / ray_dir.y
	if t_hit <= 0.0:
		return
	var anchor_world := origin + ray_dir * t_hit
	_zoom_anchor_active = true
	_zoom_anchor_world = anchor_world
	_zoom_anchor_ray_dir = ray_dir
	_last_zoom_world_xz = Vector3(anchor_world.x, 0.0, anchor_world.z)
	_has_last_zoom_world = true

	var cos_p := cos(_target_pitch)
	var offset_dir := Vector3(sin(_target_yaw) * cos_p, sin(_target_pitch), cos(_target_yaw) * cos_p)
	var t_new := (0.0 - (_target_focus.y + offset_dir.y * new_dist)) / ray_dir.y
	if t_new > 0.0:
		var new_cam_pos := anchor_world - ray_dir * t_new
		_target_focus = Vector3(
			clampf(new_cam_pos.x - offset_dir.x * new_dist, -PAN_LIMIT, PAN_LIMIT),
			0.0,
			clampf(new_cam_pos.z - offset_dir.z * new_dist, -PAN_LIMIT, PAN_LIMIT)
		)


func get_zoom_telemetry() -> Dictionary:
	var min_d := COMFORTABLE_MIN_DIST
	var max_d := COMFORTABLE_MAX_DIST
	var pct := clampf((1.0 - (_current_dist - min_d) / (max_d - min_d)) * 100.0, 0.0, 100.0)
	var tier := "Planeten-Orbit" if pct >= 70.0 else ("Inneres System" if pct >= 35.0 else "Sektor-Übersicht")
	return {
		"dist": _current_dist,
		"target_dist": _target_dist,
		"min_dist": min_d,
		"max_dist": max_d,
		"enter_down_threshold": ENTER_SURFACE_THRESHOLD,
		"exit_up_threshold": EXIT_GALAXY_THRESHOLD,
		"pending_enter_down": _pending_enter_down,
		"pending_exit_up": _pending_exit_up,
		"pct": pct,
		"tier": tier,
	}


func cleanup() -> void:
	_clear_system_nodes()
	if is_instance_valid(world_env):
		if world_env.get_parent() != null:
			world_env.get_parent().remove_child(world_env)
		world_env.free()
	if is_instance_valid(label_layer):
		label_layer.queue_free()
	if is_instance_valid(root):
		root.queue_free()
	world_env = null
	label_layer = null
	root = null
	cam = null


func _clear_system_nodes() -> void:
	_planet_entries.clear()
	_moon_entries.clear()
	_resource_entries.clear()
	_comet_entries.clear()
	_binary_stars.clear()
	_asteroid_seeds.clear()
	_asteroid_belt_mm = null
	_asteroid_belt_mmi = null
	_orbit_ring_nodes.clear()
	_selection_ring = null
	if is_instance_valid(world_env):
		if world_env.get_parent() != null:
			world_env.get_parent().remove_child(world_env)
		world_env.free()
		world_env = null
	if root:
		for child in root.get_children():
			if child != cam:
				child.queue_free()
	if label_layer:
		for child in label_layer.get_children():
			child.queue_free()


func _spawn_planet(p_dict: Dictionary, idx: int) -> void:
	var orbit_r := float(p_dict.get("orbitRadius", 10.0))
	var orbit_spd := float(p_dict.get("orbitSpeed", 0.15))
	var init_deg := float(p_dict.get("initialAngleDegrees", 0.0))
	var vis_r := clampf(float(p_dict.get("radius", 0.8)) * 1.18, 0.48, 2.25)
	var kind_str := str(p_dict.get("kind", "barrenRock"))
	var has_rings := bool(p_dict.get("hasRings", false))
	var can_land := bool(p_dict.get("canLand", false))
	var p_name := str(p_dict.get("name", "Planet"))

	# Filigree, softly translucent orbital ring (toggleable with [G])
	var ring_col := Color(0.26, 0.86, 0.90, 0.18) if can_land else Color(0.48, 0.60, 0.78, 0.09)
	var orbit_mesh := _create_orbit_ring_mesh(orbit_r, 0.022 if can_land else 0.015, ring_col, 112)
	orbit_mesh.name = "OrbitRing_%d" % idx
	orbit_mesh.visible = orbit_rings_enabled
	root.add_child(orbit_mesh)
	_orbit_ring_nodes.append(orbit_mesh)

	var pivot := Node3D.new()
	pivot.name = "Planet_%s" % str(p_dict.get("id", idx))
	root.add_child(pivot)

	var sphere := SphereMesh.new()
	sphere.radius = vis_r
	sphere.height = vis_r * 2.0
	sphere.radial_segments = 36
	sphere.rings = 22

	var pmat := ShaderMaterial.new()
	pmat.shader = load("res://shaders/planet_surface_3d.gdshader")
	pmat.set_shader_parameter("planet_kind", _planet_kind_index(kind_str))
	pmat.set_shader_parameter("seed_offset", float(idx) * 2.71 + 0.65)
	pmat.set_shader_parameter("spin_speed", 0.12 + float(idx % 3) * 0.04)
	pmat.set_shader_parameter("accent_tint", _planet_accent_tint(p_name, kind_str))

	var body := MeshInstance3D.new()
	body.mesh = sphere
	body.material_override = pmat
	body.rotation_degrees = Vector3(12.0 if can_land else 8.0, 0.0, 14.0 if has_rings else 5.0)
	pivot.add_child(body)

	# Terminator-Coupled Planetary Atmosphere Fresnel Shell (#125)
	_attach_terminator_atmosphere(pivot, vis_r, p_name, kind_str)

	if has_rings:
		var ring_mi := _create_planetary_ring(vis_r, p_name, kind_str)
		ring_mi.rotation_degrees = Vector3(24.0, 0.0, 16.0)
		pivot.add_child(ring_mi)

	# Larger, crisper 2D projected label above planet
	var lbl := Label.new()
	lbl.text = p_name.to_upper() + ("  [LAND]" if can_land else "")
	lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	lbl.add_theme_font_size_override("font_size", 15 if can_land else 13)
	lbl.add_theme_color_override("font_color", Color(0.56, 0.98, 0.94) if can_land else Color(0.80, 0.88, 0.96, 0.92))
	lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.08, 0.96))
	lbl.add_theme_constant_override("outline_size", 5)
	lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label_layer.add_child(lbl)

	_planet_entries.append({
		"data": p_dict,
		"node": pivot,
		"label": lbl,
		"orbit_r": orbit_r,
		"orbit_speed": orbit_spd * 0.12,
		"init_rad": deg_to_rad(init_deg),
		"visual_radius": vis_r,
	})

	# Spawn iconic orbiting 3D moons around this planet (e.g. Mond, Phobos, Io, Europa, Ganymed, Titan, Titania, Triton)
	var moons_raw: Variant = p_dict.get("moons", [])
	if moons_raw is Array:
		var m_idx := 0
		for m_var in (moons_raw as Array):
			if m_var is Dictionary:
				_spawn_moon(m_var as Dictionary, pivot, str(p_dict.get("id", "")), vis_r, has_rings, idx, m_idx)
				m_idx += 1


func _spawn_moon(
	m_dict: Dictionary,
	parent_pivot: Node3D,
	parent_id: String,
	parent_vis_r: float,
	parent_has_rings: bool,
	planet_idx: int,
	moon_idx: int
) -> void:
	var raw_orbit := float(m_dict.get("orbitRadius", 1.4))
	var min_orbit := parent_vis_r * (2.52 if parent_has_rings else 1.55)
	var m_orbit_r := maxf(raw_orbit, min_orbit + float(moon_idx) * 0.72)
	var m_spd := float(m_dict.get("orbitSpeed", 1.0)) * 0.16
	var m_init_deg := float(m_dict.get("initialAngleDegrees", float(moon_idx) * 115.0))
	var m_vis_r := clampf(float(m_dict.get("radius", 0.20)) * 1.18, 0.14, 0.36)
	var m_kind := str(m_dict.get("kind", "barrenRock"))
	var m_name := str(m_dict.get("name", "Mond"))

	# Delicate translucent mini-orbit ring around parent planet (respects [G] Bahnen: AN/AUS!)
	var moon_ring := _create_orbit_ring_mesh(m_orbit_r, 0.011, Color(0.58, 0.76, 0.94, 0.17), 48)
	moon_ring.name = "MoonOrbitRing_%s" % str(m_dict.get("id", moon_idx))
	moon_ring.visible = orbit_rings_enabled
	parent_pivot.add_child(moon_ring)
	_orbit_ring_nodes.append(moon_ring)

	var m_sphere := SphereMesh.new()
	m_sphere.radius = m_vis_r
	m_sphere.height = m_vis_r * 2.0
	m_sphere.radial_segments = 20
	m_sphere.rings = 12

	var m_mat := ShaderMaterial.new()
	m_mat.shader = load("res://shaders/planet_surface_3d.gdshader")
	m_mat.set_shader_parameter("planet_kind", _planet_kind_index(m_kind))
	m_mat.set_shader_parameter("seed_offset", float(planet_idx) * 5.3 + float(moon_idx) * 1.9 + 0.4)
	m_mat.set_shader_parameter("spin_speed", 0.18 + float(moon_idx) * 0.05)
	m_mat.set_shader_parameter("accent_tint", _moon_accent_tint(m_name))

	var m_body := MeshInstance3D.new()
	m_body.name = "Moon_%s" % str(m_dict.get("id", moon_idx))
	m_body.mesh = m_sphere
	m_body.material_override = m_mat
	parent_pivot.add_child(m_body)

	# Atmospheric moons (e.g. Titan honey-gold haze) get terminator-coupled atmosphere rim!
	if m_name.to_lower().contains("titan"):
		_attach_terminator_atmosphere(m_body, m_vis_r, m_name, m_kind)

	var m_lbl := Label.new()
	m_lbl.text = m_name
	m_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	m_lbl.add_theme_font_size_override("font_size", 12)
	m_lbl.add_theme_color_override("font_color", Color(0.78, 0.90, 0.98, 0.92))
	m_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.08, 0.95))
	m_lbl.add_theme_constant_override("outline_size", 4)
	m_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label_layer.add_child(m_lbl)

	_moon_entries.append({
		"data": m_dict,
		"node": m_body,
		"parent_pivot": parent_pivot,
		"parent_id": parent_id,
		"label": m_lbl,
		"orbit_r": m_orbit_r,
		"orbit_speed": m_spd,
		"init_rad": deg_to_rad(m_init_deg),
		"visual_radius": m_vis_r,
		"inclination": 0.14 * float((moon_idx % 3) - 1),
	})


func _update_planet_positions() -> void:
	var sel_id := str(selected_planet.get("id", ""))

	# Animate twin binary suns orbiting their barycenter (calm majestic speed)
	for bs in _binary_stars:
		var ang_b: float = float(bs["phase"]) + _orbit_time * 0.15
		var sep: float = float(bs["orbit_r"])
		var b_node: Node3D = bs["node"]
		b_node.position = Vector3(cos(ang_b) * sep, sin(ang_b * 0.5) * 0.18, sin(ang_b) * sep)

	for pe in _planet_entries:
		var ang: float = float(pe["init_rad"]) + _orbit_time * float(pe["orbit_speed"])
		var r: float = float(pe["orbit_r"])
		var pos := Vector3(cos(ang) * r, 0.0, sin(ang) * r * 0.92)
		var node: Node3D = pe["node"]
		node.position = pos
		if _selection_ring and str(pe["data"].get("id", "")) == sel_id:
			_selection_ring.position = pos

	for me in _moon_entries:
		var m_ang: float = float(me["init_rad"]) + _orbit_time * float(me["orbit_speed"])
		var mr: float = float(me["orbit_r"])
		var inc: float = float(me["inclination"])
		var m_node: Node3D = me["node"]
		m_node.position = Vector3(cos(m_ang) * mr, sin(m_ang) * inc, sin(m_ang) * mr * 0.92)
		if _selection_ring and str(me["data"].get("id", "")) == sel_id:
			_selection_ring.position = m_node.global_position

	# Orbiting 3D GalCiv IV Space Resources (serene cosmic drift)
	for re in _resource_entries:
		var r_ang: float = float(re["init_rad"]) + _orbit_time * float(re["orbit_speed"])
		var rr: float = float(re["orbit_r"])
		var r_inc: float = float(re["inclination"])
		var r_node: Node3D = re["node"]
		var r_pos := Vector3(cos(r_ang) * rr, sin(r_ang * 1.4) * rr * r_inc * 0.35 + 0.35, sin(r_ang) * rr * 0.92)
		r_node.position = r_pos
		r_node.rotation.y = _orbit_time * float(re["spin_speed"]) * 0.35
		if _selection_ring and str(re["data"].get("id", "")) == sel_id:
			_selection_ring.position = r_pos

	# Slowly rotating 3D Asteroid Belt (calm ~35% speed)
	if is_instance_valid(_asteroid_belt_mmi):
		_asteroid_belt_mmi.rotation.y = _orbit_time * 0.0075

	# Glowing Comets on inclined elliptical orbits with tails always streaming AWAY from central star!
	for ce in _comet_entries:
		var c_ang: float = float(ce["init_rad"]) + _orbit_time * float(ce["orbit_speed"])
		var a_rad: float = float(ce["semi_major"])
		var b_rad: float = float(ce["semi_minor"])
		var focal_x: float = float(ce["focal_offset"])
		var tilt: float = float(ce["inclination"])
		var rot_y: float = float(ce["orbit_yaw"])
		var local_p := Vector3(cos(c_ang) * a_rad - focal_x, sin(c_ang) * b_rad * sin(tilt), sin(c_ang) * b_rad * cos(tilt))
		var world_p := local_p.rotated(Vector3.UP, rot_y)
		var c_node: Node3D = ce["node"]
		c_node.position = world_p
		# Orient tail away from star (0,0,0): tail extends along +X in local space
		var away := world_p.normalized()
		if away.length() > 0.001:
			var up_ref := Vector3.UP if absf(away.y) < 0.95 else Vector3.RIGHT
			var z_axis := away.cross(up_ref).normalized()
			var y_axis := z_axis.cross(away).normalized()
			var tail_root: Node3D = ce["tail_root"]
			tail_root.global_basis = Basis(away, y_axis, z_axis)


func _update_labels() -> void:
	if cam == null or not _is_active:
		return
	var s := root.scale.x if (embedded_mode and root) else 1.0
	var vp_rect := cam.get_viewport().get_visible_rect()
	for pe in _planet_entries:
		var node: Node3D = pe["node"]
		var lbl: Label = pe["label"]
		var world_pos := node.global_position + Vector3(0.0, (float(pe["visual_radius"]) + 1.05) * s, 0.0)
		if cam.is_position_behind(world_pos):
			lbl.visible = false
			continue
		var screen_pos := cam.unproject_position(world_pos)
		if screen_pos.x < 10 or screen_pos.x > vp_rect.size.x - 10 or screen_pos.y < 60 or screen_pos.y > vp_rect.size.y - 20:
			lbl.visible = false
			continue
		lbl.visible = true
		var sz := lbl.get_minimum_size()
		lbl.position = Vector2(screen_pos.x - sz.x * 0.5, screen_pos.y - sz.y)

	var sel_id := str(selected_planet.get("id", ""))
	for me in _moon_entries:
		var m_node: Node3D = me["node"]
		var m_lbl: Label = me["label"]
		var is_sel_parent: bool = (str(me["parent_id"]) == sel_id)
		var is_sel_moon: bool = (str(me["data"].get("id", "")) == sel_id)
		var show_moon_lbl := is_sel_parent or is_sel_moon or (_current_dist < 42.0)
		if not show_moon_lbl:
			m_lbl.visible = false
			continue
		var m_world := m_node.global_position + Vector3(0.0, (float(me["visual_radius"]) + 0.34) * s, 0.0)
		if cam.is_position_behind(m_world):
			m_lbl.visible = false
			continue
		var m_screen := cam.unproject_position(m_world)
		if m_screen.x < 10 or m_screen.x > vp_rect.size.x - 10 or m_screen.y < 54 or m_screen.y > vp_rect.size.y - 16:
			m_lbl.visible = false
			continue
		m_lbl.visible = true
		var m_sz := m_lbl.get_minimum_size()
		m_lbl.position = Vector2(m_screen.x - m_sz.x * 0.5, m_screen.y - m_sz.y)

	# 2D Labels for clickable 3D GalCiv IV Space Resources (shown ONLY when selected OR zoomed close < 44.0)
	for re in _resource_entries:
		var r_node: Node3D = re["node"]
		var r_lbl: Label = re["label"]
		var is_sel_res: bool = (str(re["data"].get("id", "")) == sel_id)
		if not (is_sel_res or _current_dist < 44.0):
			r_lbl.visible = false
			continue
		var r_world := r_node.global_position + Vector3(0.0, 1.35 * s, 0.0)
		if cam.is_position_behind(r_world):
			r_lbl.visible = false
			continue
		var r_screen := cam.unproject_position(r_world)
		if r_screen.x < 10 or r_screen.x > vp_rect.size.x - 10 or r_screen.y < 54 or r_screen.y > vp_rect.size.y - 16:
			r_lbl.visible = false
			continue
		r_lbl.visible = true
		var r_sz := r_lbl.get_minimum_size()
		r_lbl.position = Vector2(r_screen.x - r_sz.x * 0.5, r_screen.y - r_sz.y)


func _pick_planet_at(screen_pos: Vector2) -> bool:
	if cam == null:
		return false
	var s := maxf(root.global_transform.basis.get_scale().x, 1e-4) if (embedded_mode and root) else 1.0
	var ro := cam.project_ray_origin(screen_pos)
	var rd := cam.project_ray_normal(screen_pos)
	var best_id := ""
	var best_data: Dictionary = {}

	# Rule A (Unified #1756 + #1759): Visible planet body first (visual_radius * 1.05), wins over overlapping moons!
	var best_vis_dist := 1e9
	for pe in _planet_entries:
		var center: Vector3 = (pe["node"] as Node3D).global_position
		var vis_r := float(pe["visual_radius"]) * 1.05 * s
		var oc := center - ro
		var proj := oc.dot(rd)
		if proj < 0.0:
			continue
		var perp2 := oc.length_squared() - proj * proj
		if perp2 <= vis_r * vis_r and proj < best_vis_dist:
			best_vis_dist = proj
			best_data = pe["data"]
			best_id = str(best_data.get("id", ""))

	# Rule B: Else nearest moon inside moon click radius (max(2.4 * r, 0.72))
	if best_id.is_empty():
		var best_moon_dist := 1e9
		for me in _moon_entries:
			var m_center: Vector3 = (me["node"] as Node3D).global_position
			var m_pick_r := maxf(float(me["visual_radius"]) * 2.4, 0.72) * s
			var moc := m_center - ro
			var mproj := moc.dot(rd)
			if mproj < 0.0:
				continue
			var mperp2 := moc.length_squared() - mproj * mproj
			if mperp2 <= m_pick_r * m_pick_r and mproj < best_moon_dist:
				best_moon_dist = mproj
				best_data = _make_moon_dict(me["data"] as Dictionary)
				best_id = str(best_data.get("id", ""))

	# Rule C: Else nearest planet in generous click radius (max(1.65 * r, 1.35)) or space resource
	if best_id.is_empty():
		var best_gen_dist := 1e9
		for pe in _planet_entries:
			var center: Vector3 = (pe["node"] as Node3D).global_position
			var pick_r := maxf(float(pe["visual_radius"]) * 1.65, 1.35) * s
			var oc := center - ro
			var proj := oc.dot(rd)
			if proj < 0.0:
				continue
			var perp2 := oc.length_squared() - proj * proj
			if perp2 <= pick_r * pick_r and proj < best_gen_dist:
				best_gen_dist = proj
				best_data = pe["data"]
				best_id = str(best_data.get("id", ""))

		for re in _resource_entries:
			var r_center: Vector3 = (re["node"] as Node3D).global_position
			var r_pick_r := 1.65 * s
			var roc := r_center - ro
			var rproj := roc.dot(rd)
			if rproj < 0.0:
				continue
			var rperp2 := roc.length_squared() - rproj * rproj
			if rperp2 <= r_pick_r * r_pick_r and rproj < best_gen_dist:
				best_gen_dist = rproj
				var rd_copy: Dictionary = (re["data"] as Dictionary).duplicate(true)
				rd_copy["isSpaceResource"] = true
				rd_copy["canLand"] = false
				best_data = rd_copy
				best_id = str(rd_copy.get("id", ""))

	if not best_id.is_empty():
		var now_ms := Time.get_ticks_msec()
		var is_double := (best_id == _last_click_id and (now_ms - _last_click_time_ms) < 420)
		_last_click_id = best_id
		_last_click_time_ms = now_ms
		select_planet(best_id)
		if is_double and bool(best_data.get("canLand", false)) and _on_planet_land_requested.is_valid():
			_on_planet_land_requested.call(best_data)
		return true
	return false


func _sync_camera() -> void:
	if cam == null:
		return
	var cp := cos(_current_pitch)
	var offset := Vector3(
		sin(_current_yaw) * cp,
		sin(_current_pitch),
		cos(_current_yaw) * cp
	) * _current_dist
	cam.position = _current_focus + offset
	cam.look_at(_current_focus, Vector3.UP)


func _create_orbit_ring_mesh(radius: float, half_width: float, color: Color, segments: int) -> MeshInstance3D:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLE_STRIP)
	for i in range(segments + 1):
		var a := (float(i) / float(segments)) * TAU
		var ca := cos(a)
		var sa := sin(a)
		var r_in := maxf(radius - half_width, 0.1)
		var r_out := radius + half_width
		st.set_uv(Vector2(float(i) / float(segments), 0.0))
		st.add_vertex(Vector3(ca * r_in, 0.0, sa * r_in * 0.92))
		st.set_uv(Vector2(float(i) / float(segments), 1.0))
		st.add_vertex(Vector3(ca * r_out, 0.0, sa * r_out * 0.92))

	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.no_depth_test = false

	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


func _create_planetary_ring(planet_radius: float, planet_name: String, kind_str: String) -> MeshInstance3D:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLE_STRIP)
	var outer := planet_radius * 2.38
	var inner := planet_radius * 1.28
	var segs := 72
	for i in range(segs + 1):
		var a := (float(i) / float(segs)) * TAU
		var ca := cos(a)
		var sa := sin(a)
		st.add_vertex(Vector3(ca * (inner / outer), 0.0, sa * (inner / outer)))
		st.add_vertex(Vector3(ca * 1.0, 0.0, sa * 1.0))

	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/planet_ring_3d.gdshader")
	if kind_str == "iceWorld":
		mat.set_shader_parameter("inner_color", Color(0.66, 0.90, 0.98))
		mat.set_shader_parameter("outer_color", Color(0.40, 0.66, 0.86))
		mat.set_shader_parameter("ring_opacity", 0.52)
	elif planet_name.to_lower().contains("kepler"):
		mat.set_shader_parameter("inner_color", Color(0.74, 0.58, 0.92))
		mat.set_shader_parameter("outer_color", Color(0.36, 0.78, 0.84))
		mat.set_shader_parameter("ring_opacity", 0.78)
	else:
		mat.set_shader_parameter("inner_color", Color(0.92, 0.82, 0.62))
		mat.set_shader_parameter("outer_color", Color(0.64, 0.54, 0.42))
		mat.set_shader_parameter("ring_opacity", 0.84)

	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.scale = Vector3.ONE * outer
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


func _spectral_colors(spectral: String) -> Array[Color]:
	match spectral:
		"redSupergiant":
			return [Color(1.0, 0.48, 0.22), Color(0.96, 0.08, 0.06)]
		"blueWhiteB":
			return [Color(0.92, 0.97, 1.0), Color(0.28, 0.64, 1.0)]
		"redDwarfM":
			return [Color(1.0, 0.80, 0.60), Color(0.94, 0.24, 0.12)]
		"orangeK":
			return [Color(1.0, 0.92, 0.72), Color(1.0, 0.50, 0.14)]
		"binaryCyanViolet":
			return [Color(0.84, 0.98, 1.0), Color(0.32, 0.86, 1.0)]
		"wormhole":
			return [Color(1.0, 0.88, 0.52), Color(1.0, 0.44, 0.08)]
		_:
			return [Color(1.0, 0.97, 0.84), Color(1.0, 0.68, 0.18)]


func _resolve_visual_star_radius(spectral: String, raw_radius: float) -> float:
	match spectral:
		"redSupergiant":
			return clampf(raw_radius * 2.05, 3.6, 4.4)
		"blueWhiteB":
			return clampf(raw_radius * 1.98, 2.5, 3.4)
		"redDwarfM":
			return clampf(raw_radius * 1.75, 1.35, 1.95)
		"binaryCyanViolet":
			return clampf(raw_radius * 1.35, 1.55, 2.05)
		_:
			return clampf(raw_radius * 1.95, 1.9, 3.2)


func _spawn_binary_stars(star_radius: float) -> void:
	# Twin orbiting suns: luminous sapphire-cyan primary + radiant violet-magenta companion!
	var configs := [
		{
			"name": "BinaryStarA",
			"r": star_radius * 1.02,
			"orbit_r": star_radius * 1.35,
			"phase": 0.0,
			"core": Color(0.88, 0.98, 1.0),
			"plasma": Color(0.22, 0.86, 1.0),
		},
		{
			"name": "BinaryStarB",
			"r": star_radius * 0.78,
			"orbit_r": star_radius * 1.65,
			"phase": PI,
			"core": Color(1.0, 0.86, 1.0),
			"plasma": Color(0.76, 0.24, 1.0),
		},
	]
	for cfg in configs:
		var pivot := Node3D.new()
		pivot.name = str(cfg["name"])
		root.add_child(pivot)

		var r := float(cfg["r"])
		var sm := SphereMesh.new()
		sm.radius = r
		sm.height = r * 2.0
		sm.radial_segments = 36
		sm.rings = 22
		var mat := ShaderMaterial.new()
		mat.shader = load("res://shaders/star_corona_3d.gdshader")
		mat.set_shader_parameter("core_color", cfg["core"])
		mat.set_shader_parameter("plasma_color", cfg["plasma"])
		mat.set_shader_parameter("emission_boost", 2.55)
		var mi := MeshInstance3D.new()
		mi.mesh = sm
		mi.material_override = mat
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		pivot.add_child(mi)

		var fq := QuadMesh.new()
		fq.size = Vector2(r * 7.8, r * 7.8)
		var fm := ShaderMaterial.new()
		fm.shader = load("res://shaders/space_flare_billboard.gdshader")
		fm.set_shader_parameter("flare_color", cfg["plasma"])
		fm.set_shader_parameter("intensity", 1.75)
		fm.set_shader_parameter("is_wormhole", false)
		var fmi := MeshInstance3D.new()
		fmi.mesh = fq
		fmi.material_override = fm
		fmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		pivot.add_child(fmi)

		var lt := OmniLight3D.new()
		lt.light_color = (cfg["core"] as Color).lerp(cfg["plasma"] as Color, 0.35)
		lt.light_energy = 5.4
		lt.omni_range = 170.0
		lt.omni_attenuation = 0.22
		pivot.add_child(lt)

		_binary_stars.append({
			"node": pivot,
			"orbit_r": float(cfg["orbit_r"]),
			"phase": float(cfg["phase"]),
		})


func _attach_terminator_atmosphere(parent_node: Node3D, body_radius: float, body_name: String, kind_str: String) -> void:
	# Skip airless rocky worlds (Mercury, barren moons) unless specifically atmospheric (Titan)
	var n := body_name.to_lower()
	if kind_str == "barrenRock" and not n.contains("titan"):
		return
	var atmo_col := Color(0.28, 0.72, 1.0)
	var term_col := Color(0.95, 0.50, 0.26)
	var strength := 1.45
	if n.contains("erde") or kind_str == "terrestrialEarth":
		atmo_col = Color(0.24, 0.72, 1.0)
		term_col = Color(0.96, 0.52, 0.30)
		strength = 1.65
	elif n.contains("venus"):
		atmo_col = Color(1.0, 0.76, 0.34)
		term_col = Color(1.0, 0.54, 0.20)
		strength = 1.55
	elif n.contains("mars"):
		atmo_col = Color(0.96, 0.48, 0.30)
		term_col = Color(0.94, 0.36, 0.24)
		strength = 1.15
	elif n.contains("titan"):
		atmo_col = Color(0.98, 0.72, 0.28)
		term_col = Color(0.95, 0.52, 0.18)
		strength = 1.45
	elif n.contains("kepler") or kind_str == "exoplanetLush":
		atmo_col = Color(0.28, 0.94, 0.88)
		term_col = Color(0.74, 0.40, 1.0)
		strength = 1.65
	elif kind_str == "iceWorld":
		atmo_col = Color(0.46, 0.88, 1.0)
		term_col = Color(0.62, 0.74, 1.0)
		strength = 1.25
	elif kind_str == "oceanWorld":
		atmo_col = Color(0.22, 0.58, 1.0)
		term_col = Color(0.46, 0.68, 1.0)
		strength = 1.40
	elif kind_str == "gasGiantRinged":
		atmo_col = Color(0.92, 0.76, 0.54) if not n.contains("kepler") else Color(0.68, 0.56, 1.0)
		term_col = Color(0.94, 0.52, 0.30)
		strength = 1.10
	else:
		atmo_col = Color(0.94, 0.56, 0.32)
		strength = 1.05

	var shell := SphereMesh.new()
	shell.radius = body_radius * 1.075
	shell.height = body_radius * 2.15
	shell.radial_segments = 36
	shell.rings = 22

	var amat := ShaderMaterial.new()
	amat.shader = load("res://shaders/planet_atmosphere_rim.gdshader")
	amat.set_shader_parameter("atmo_color", atmo_col)
	amat.set_shader_parameter("terminator_tint", term_col)
	var star_pos := Vector3(
		float(active_system.get("galaxyX", 0.0)),
		float(active_system.get("galaxyY", 0.0)),
		float(active_system.get("galaxyZ", 0.0))
	) if embedded_mode else Vector3.ZERO
	amat.set_shader_parameter("star_world_pos", star_pos)
	amat.set_shader_parameter("atmo_intensity", strength)
	amat.set_shader_parameter("rim_power", 2.5)
	amat.set_shader_parameter("terminator_warmth", 0.30)

	var ami := MeshInstance3D.new()
	ami.name = "AtmosphereShell"
	ami.mesh = shell
	ami.material_override = amat
	ami.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent_node.add_child(ami)


func _create_jagged_asteroid_mesh(seed_val: int) -> ArrayMesh:
	# Sculpted jagged rocky asteroid geometry for batched MultiMeshInstance3D belt
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_val
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var lat_steps := 5
	var lon_steps := 7
	var pts: Array = []
	for iy in range(lat_steps + 1):
		var v := float(iy) / float(lat_steps)
		var phi := v * PI
		var row: Array[Vector3] = []
		for ix in range(lon_steps):
			var u := float(ix) / float(lon_steps)
			var theta := u * TAU
			var dir := Vector3(sin(phi) * cos(theta), cos(phi), sin(phi) * sin(theta))
			var crag := 0.72 + 0.42 * absf(sin(dir.x * 3.7 + dir.y * 2.9) * cos(dir.z * 3.3 - dir.x * 2.1))
			if iy == 0 or iy == lat_steps:
				crag = 0.85
			row.append(dir * Vector3(1.15, 0.82, 0.96) * crag)
		pts.append(row)

	for iy in range(lat_steps):
		for ix in range(lon_steps):
			var ixn := (ix + 1) % lon_steps
			var a: Vector3 = pts[iy][ix]
			var b: Vector3 = pts[iy + 1][ix]
			var c: Vector3 = pts[iy + 1][ixn]
			var d: Vector3 = pts[iy][ixn]
			st.add_vertex(a); st.add_vertex(b); st.add_vertex(c)
			st.add_vertex(a); st.add_vertex(c); st.add_vertex(d)
	st.generate_normals()
	return st.commit()


func _spawn_asteroid_belt(inner_r: float, outer_r: float, seed_val: int) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_val ^ 0x5A17
	var rock_mesh := _create_jagged_asteroid_mesh(seed_val ^ 0x19)

	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.roughness = 0.88
	mat.metallic = 0.18
	mat.emission_enabled = true
	mat.emission = Color(0.18, 0.16, 0.15)
	mat.emission_energy_multiplier = 0.16

	var count := 105
	_asteroid_belt_mm = MultiMesh.new()
	_asteroid_belt_mm.transform_format = MultiMesh.TRANSFORM_3D
	_asteroid_belt_mm.use_colors = true
	_asteroid_belt_mm.mesh = rock_mesh
	_asteroid_belt_mm.instance_count = count

	for i in range(count):
		var ang := (float(i) / float(count)) * TAU + rng.randf_range(-0.08, 0.08)
		var r := rng.randf_range(inner_r, outer_r)
		var y := rng.randf_range(-0.42, 0.42)
		var pos := Vector3(cos(ang) * r, y, sin(ang) * r * 0.92)
		var sc := Vector3(rng.randf_range(0.065, 0.18), rng.randf_range(0.055, 0.15), rng.randf_range(0.065, 0.17))
		var rot := Vector3(rng.randf_range(0.0, TAU), rng.randf_range(0.0, TAU), rng.randf_range(0.0, TAU))
		_asteroid_belt_mm.set_instance_transform(i, Transform3D(Basis.from_euler(rot).scaled(sc), pos))
		var warm := rng.randf()
		var col := Color(0.36, 0.33, 0.30).lerp(Color(0.56, 0.48, 0.39), warm)
		_asteroid_belt_mm.set_instance_color(i, col)

	_asteroid_belt_mmi = MultiMeshInstance3D.new()
	_asteroid_belt_mmi.name = "AsteroidBelt3D"
	_asteroid_belt_mmi.multimesh = _asteroid_belt_mm
	_asteroid_belt_mmi.material_override = mat
	_asteroid_belt_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(_asteroid_belt_mmi)


func _spawn_comets(count: int, seed_val: int) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_val ^ 0xC03E
	var tail_shader: Shader = load("res://shaders/comet_tail_3d.gdshader")
	var flare_shader: Shader = load("res://shaders/space_flare_billboard.gdshader")

	for i in range(mini(count, 1)):
		var c_root := Node3D.new()
		c_root.name = "Comet_%d" % i
		root.add_child(c_root)

		# Icy glowing nucleus (delicate & serene)
		var nuc := SphereMesh.new()
		nuc.radius = 0.16
		nuc.height = 0.32
		var nuc_mat := StandardMaterial3D.new()
		nuc_mat.albedo_color = Color(0.86, 0.96, 1.0)
		nuc_mat.emission_enabled = true
		nuc_mat.emission = Color(0.52, 0.88, 0.98)
		nuc_mat.emission_energy_multiplier = 2.1
		nuc_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		var nuc_mi := MeshInstance3D.new()
		nuc_mi.mesh = nuc
		nuc_mi.material_override = nuc_mat
		c_root.add_child(nuc_mi)

		# Soft cyan-white coma glow
		var coma_q := QuadMesh.new()
		coma_q.size = Vector2(1.85, 1.85)
		var coma_mat := ShaderMaterial.new()
		coma_mat.shader = flare_shader
		coma_mat.set_shader_parameter("flare_color", Color(0.46, 0.88, 0.98))
		coma_mat.set_shader_parameter("intensity", 1.15)
		coma_mat.set_shader_parameter("is_wormhole", false)
		var coma_mi := MeshInstance3D.new()
		coma_mi.mesh = coma_q
		coma_mi.material_override = coma_mat
		coma_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		c_root.add_child(coma_mi)

		# Crossed dual-plane streaming tapered cyan-gold tail (oriented radially away from star!)
		var tail_root := Node3D.new()
		tail_root.name = "CometTailRoot"
		c_root.add_child(tail_root)

		var tail_len := 7.2
		var tail_w := 1.35
		var tail_mat := ShaderMaterial.new()
		tail_mat.shader = tail_shader
		tail_mat.set_shader_parameter("ion_color", Color(0.32, 0.88, 1.0))
		tail_mat.set_shader_parameter("dust_color", Color(1.0, 0.84, 0.48))
		tail_mat.set_shader_parameter("tail_intensity", 1.20)

		for plane_i in range(2):
			var st := SurfaceTool.new()
			st.begin(Mesh.PRIMITIVE_TRIANGLES)
			st.set_uv(Vector2(0.0, 0.0)); st.add_vertex(Vector3(0.0, -tail_w * 0.5, 0.0))
			st.set_uv(Vector2(1.0, 0.0)); st.add_vertex(Vector3(tail_len, -tail_w * 0.5, 0.0))
			st.set_uv(Vector2(1.0, 1.0)); st.add_vertex(Vector3(tail_len, tail_w * 0.5, 0.0))
			st.set_uv(Vector2(0.0, 0.0)); st.add_vertex(Vector3(0.0, -tail_w * 0.5, 0.0))
			st.set_uv(Vector2(1.0, 1.0)); st.add_vertex(Vector3(tail_len, tail_w * 0.5, 0.0))
			st.set_uv(Vector2(0.0, 1.0)); st.add_vertex(Vector3(0.0, tail_w * 0.5, 0.0))
			var tmi := MeshInstance3D.new()
			tmi.mesh = st.commit()
			tmi.material_override = tail_mat
			tmi.rotation.x = float(plane_i) * (PI * 0.5)
			tmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			tail_root.add_child(tmi)

		_comet_entries.append({
			"node": c_root,
			"tail_root": tail_root,
			"semi_major": 22.0 if i == 0 else 28.5,
			"semi_minor": 14.5 if i == 0 else 18.0,
			"focal_offset": 7.5 if i == 0 else -9.0,
			"inclination": 0.34 if i == 0 else -0.42,
			"orbit_yaw": 0.55 if i == 0 else 2.45,
			"init_rad": 0.85 if i == 0 else 3.75,
			"orbit_speed": 0.024 if i == 0 else 0.018,
		})


func _spawn_space_resource(r_dict: Dictionary, idx: int) -> void:
	# Galactic Civilizations IV 3D Strategic Space Resource Node (unmistakable 3D geometry + glow!)
	var kind := str(r_dict.get("kind", "durantiumAsteroids"))
	var name_de := str(r_dict.get("nameDe", "Ressource"))
	var orbit_r := float(r_dict.get("orbitRadius", 16.0))
	var orbit_spd := float(r_dict.get("orbitSpeed", 0.08))
	var init_deg := float(r_dict.get("initialAngleDegrees", float(idx) * 95.0))
	var incl := float(r_dict.get("orbitInclination", 0.08))

	var pivot := Node3D.new()
	pivot.name = "SpaceResource_%s" % str(r_dict.get("id", idx))
	root.add_child(pivot)

	var label_col := Color(1.0, 0.86, 0.42)
	var spin_spd := 0.55

	match kind:
		"durantiumAsteroids":
			# Warm metallic-gold ore cluster
			label_col = Color(1.0, 0.84, 0.38)
			var rock := _create_jagged_asteroid_mesh(901 + idx)
			var gmat := StandardMaterial3D.new()
			gmat.albedo_color = Color(0.95, 0.72, 0.24)
			gmat.metallic = 0.86
			gmat.roughness = 0.28
			gmat.emission_enabled = true
			gmat.emission = Color(0.96, 0.68, 0.16)
			gmat.emission_energy_multiplier = 0.85
			var offsets := [Vector3(0, 0, 0), Vector3(0.55, 0.24, -0.35), Vector3(-0.52, -0.18, 0.38), Vector3(0.22, -0.36, 0.48)]
			var scales := [0.52, 0.34, 0.30, 0.26]
			for k in range(offsets.size()):
				var mi := MeshInstance3D.new()
				mi.mesh = rock
				mi.material_override = gmat
				mi.position = offsets[k]
				mi.scale = Vector3.ONE * float(scales[k])
				mi.rotation_degrees = Vector3(k * 35.0, k * 64.0, k * 21.0)
				pivot.add_child(mi)

		"antimatterCloud":
			# Pulsing violet-magenta plasma vortex
			label_col = Color(0.96, 0.56, 1.0)
			spin_spd = 0.95
			var vmat := ShaderMaterial.new()
			vmat.shader = load("res://shaders/space_resource_vortex.gdshader")
			vmat.set_shader_parameter("inner_color", Color(1.0, 0.56, 0.98))
			vmat.set_shader_parameter("outer_color", Color(0.46, 0.10, 0.94))
			vmat.set_shader_parameter("swirl_speed", 1.55)
			vmat.set_shader_parameter("intensity", 1.85)
			var vq := QuadMesh.new()
			vq.size = Vector2(2.6, 2.6)
			for rot_v in [Vector3(PI * 0.5, 0, 0), Vector3(0.35, 0.4, 0.2), Vector3(-0.35, 1.9, -0.2)]:
				var vmi := MeshInstance3D.new()
				vmi.mesh = vq
				vmi.material_override = vmat
				vmi.rotation = rot_v
				vmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				pivot.add_child(vmi)

		"eleriumCrystal":
			# Luminous cyan-emerald floating crystal spire cluster
			label_col = Color(0.42, 1.0, 0.86)
			var cmat := StandardMaterial3D.new()
			cmat.albedo_color = Color(0.24, 0.96, 0.78)
			cmat.roughness = 0.14
			cmat.metallic = 0.25
			cmat.emission_enabled = true
			cmat.emission = Color(0.18, 0.96, 0.80)
			cmat.emission_energy_multiplier = 2.1
			var spire := CylinderMesh.new()
			spire.top_radius = 0.02
			spire.bottom_radius = 0.28
			spire.height = 1.45
			spire.radial_segments = 6
			var s_main := MeshInstance3D.new()
			s_main.mesh = spire
			s_main.material_override = cmat
			pivot.add_child(s_main)
			var s_bot := MeshInstance3D.new()
			s_bot.mesh = spire
			s_bot.material_override = cmat
			s_bot.rotation_degrees = Vector3(180.0, 30.0, 0.0)
			s_bot.scale = Vector3(0.85, 0.65, 0.85)
			s_bot.position = Vector3(0.0, -0.45, 0.0)
			pivot.add_child(s_bot)
			for k in range(3):
				var a := float(k) * (TAU / 3.0)
				var shard := MeshInstance3D.new()
				shard.mesh = spire
				shard.material_override = cmat
				shard.scale = Vector3(0.48, 0.56, 0.48)
				shard.position = Vector3(cos(a) * 0.48, -0.05, sin(a) * 0.48)
				shard.rotation = Vector3(sin(a) * 0.32, a, -cos(a) * 0.32)
				pivot.add_child(shard)

		"promethionNebula":
			# Golden radiant nebula pocket
			label_col = Color(1.0, 0.88, 0.48)
			spin_spd = 0.40
			var pmat := ShaderMaterial.new()
			pmat.shader = load("res://shaders/space_resource_vortex.gdshader")
			pmat.set_shader_parameter("inner_color", Color(1.0, 0.94, 0.62))
			pmat.set_shader_parameter("outer_color", Color(0.96, 0.48, 0.12))
			pmat.set_shader_parameter("swirl_speed", 0.85)
			pmat.set_shader_parameter("intensity", 1.75)
			var pq := QuadMesh.new()
			pq.size = Vector2(2.8, 2.8)
			for rot_p in [Vector3(PI * 0.5, 0, 0), Vector3(0.5, 0.6, 0.0), Vector3(-0.5, 2.1, 0.0)]:
				var pmi := MeshInstance3D.new()
				pmi.mesh = pq
				pmi.material_override = pmat
				pmi.rotation = rot_p
				pmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				pivot.add_child(pmi)

		"thuliumIsotope":
			# Deep cobalt glowing shard + energy ring
			label_col = Color(0.46, 0.76, 1.0)
			var tmat := StandardMaterial3D.new()
			tmat.albedo_color = Color(0.22, 0.54, 1.0)
			tmat.metallic = 0.45
			tmat.roughness = 0.18
			tmat.emission_enabled = true
			tmat.emission = Color(0.20, 0.58, 1.0)
			tmat.emission_energy_multiplier = 2.4
			var shard_m := PrismMesh.new()
			shard_m.size = Vector3(0.68, 1.42, 0.68)
			var tmi := MeshInstance3D.new()
			tmi.mesh = shard_m
			tmi.material_override = tmat
			pivot.add_child(tmi)
			var tring := _create_orbit_ring_mesh(0.88, 0.055, Color(0.36, 0.78, 1.0, 0.90), 32)
			tring.rotation_degrees = Vector3(28.0, 0.0, 22.0)
			pivot.add_child(tring)

		_: # precursorRelic
			# Ancient geometric golden-teal monolith ring + floating inner core
			label_col = Color(0.54, 0.96, 0.88)
			var ring_m := TorusMesh.new()
			ring_m.inner_radius = 0.62
			ring_m.outer_radius = 0.88
			ring_m.rings = 8
			ring_m.ring_segments = 6
			var rmat := StandardMaterial3D.new()
			rmat.albedo_color = Color(0.92, 0.76, 0.34)
			rmat.metallic = 0.88
			rmat.roughness = 0.24
			rmat.emission_enabled = true
			rmat.emission = Color(0.88, 0.68, 0.24)
			rmat.emission_energy_multiplier = 0.85
			var rmi := MeshInstance3D.new()
			rmi.mesh = ring_m
			rmi.material_override = rmat
			rmi.rotation_degrees = Vector3(68.0, 15.0, 22.0)
			pivot.add_child(rmi)

			var core_m := SphereMesh.new()
			core_m.radius = 0.28
			core_m.height = 0.56
			core_m.radial_segments = 6
			core_m.rings = 4
			var core_mat := StandardMaterial3D.new()
			core_mat.albedo_color = Color(0.24, 0.96, 0.88)
			core_mat.emission_enabled = true
			core_mat.emission = Color(0.20, 0.96, 0.86)
			core_mat.emission_energy_multiplier = 2.6
			core_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			var cmi := MeshInstance3D.new()
			cmi.mesh = core_m
			cmi.material_override = core_mat
			pivot.add_child(cmi)

	var r_lbl := Label.new()
	r_lbl.text = "◆ " + name_de.to_upper()
	r_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	r_lbl.add_theme_font_size_override("font_size", 12)
	r_lbl.add_theme_color_override("font_color", label_col)
	r_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.08, 0.96))
	r_lbl.add_theme_constant_override("outline_size", 4)
	r_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label_layer.add_child(r_lbl)

	_resource_entries.append({
		"data": r_dict,
		"node": pivot,
		"label": r_lbl,
		"orbit_r": orbit_r,
		"orbit_speed": orbit_spd * 0.12,
		"init_rad": deg_to_rad(init_deg),
		"inclination": incl,
		"spin_speed": spin_spd,
	})


func _planet_kind_index(kind_str: String) -> int:
	match kind_str:
		"terrestrialEarth": return 0
		"exoplanetLush": return 1
		"desertWorld": return 2
		"iceWorld": return 3
		"gasGiantRinged": return 4
		"barrenRock": return 5
		"oceanWorld": return 6
		_: return 5


func _planet_accent_tint(planet_name: String, kind_str: String) -> Color:
	var n := planet_name.to_lower()
	if n.contains("venus"):
		return Color(1.12, 0.92, 0.64)
	if n.contains("mars"):
		return Color(1.18, 0.56, 0.34)
	if n.contains("saturn"):
		return Color(1.05, 0.96, 0.82)
	if n.contains("kepler") and kind_str == "gasGiantRinged":
		return Color(0.76, 0.68, 1.05)
	return Color(1.0, 1.0, 1.0)


func _moon_accent_tint(moon_name: String) -> Color:
	var n := moon_name.to_lower()
	if n.contains("io"):
		return Color(1.24, 1.02, 0.44)
	if n.contains("titan"):
		return Color(1.16, 0.86, 0.46)
	if n.contains("europa"):
		return Color(0.96, 1.04, 1.12)
	if n.contains("phobos"):
		return Color(0.86, 0.72, 0.64)
	if n.contains("mond"):
		return Color(1.08, 1.08, 1.10)
	if n.contains("triton"):
		return Color(0.92, 0.96, 1.06)
	return Color(0.96, 0.94, 0.92)
