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

var root: Node3D
var cam: Camera3D
var world_env: WorldEnvironment
var label_layer: CanvasLayer

var active_system: Dictionary = {}
var selected_planet: Dictionary = {}

var _planet_entries: Array[Dictionary] = []
var _moon_entries: Array[Dictionary] = []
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


func load_system(system_dict: Dictionary) -> void:
	active_system = system_dict
	selected_planet = {}
	_orbit_time = 0.0
	_clear_system_nodes()

	# 1. Crimson-Copper & Deep-Cobalt Space Nebula Environment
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

	# 2. Radiant Central Star + Warm Point Light + Soft Corona Halo
	var spectral := str(system_dict.get("spectralKind", "yellowG"))
	var star_colors := _spectral_colors(spectral)
	var star_radius := clampf(float(system_dict.get("starRadius", 1.3)) * 1.95, 1.8, 3.1)

	var star_mesh := SphereMesh.new()
	star_mesh.radius = star_radius
	star_mesh.height = star_radius * 2.0
	star_mesh.radial_segments = 40
	star_mesh.rings = 24

	var star_mat := ShaderMaterial.new()
	star_mat.shader = load("res://shaders/star_corona_3d.gdshader")
	star_mat.set_shader_parameter("core_color", star_colors[0])
	star_mat.set_shader_parameter("plasma_color", star_colors[1])
	star_mat.set_shader_parameter("emission_boost", 2.35)

	var star_node := MeshInstance3D.new()
	star_node.name = "CentralStar"
	star_node.mesh = star_mesh
	star_node.material_override = star_mat
	star_node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(star_node)

	var flare_quad := QuadMesh.new()
	flare_quad.size = Vector2(star_radius * 7.8, star_radius * 7.8)
	var flare_mat := ShaderMaterial.new()
	flare_mat.shader = load("res://shaders/space_flare_billboard.gdshader")
	flare_mat.set_shader_parameter("flare_color", star_colors[1])
	flare_mat.set_shader_parameter("intensity", 1.65)
	flare_mat.set_shader_parameter("is_wormhole", spectral == "wormhole")

	var star_flare := MeshInstance3D.new()
	star_flare.name = "CentralStarFlare"
	star_flare.mesh = flare_quad
	star_flare.material_override = flare_mat
	star_flare.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(star_flare)

	var sun_light := OmniLight3D.new()
	sun_light.name = "CentralStarLight"
	sun_light.light_color = star_colors[0].lerp(star_colors[1], 0.25)
	sun_light.light_energy = 8.5
	sun_light.omni_range = 160.0
	sun_light.omni_attenuation = 0.22
	root.add_child(sun_light)

	# Subtle cool rim directional light so night sides of planets remain legible against deep space
	var fill_light := DirectionalLight3D.new()
	fill_light.name = "NebulaFillLight"
	fill_light.light_color = Color(0.36, 0.52, 0.88)
	fill_light.light_energy = 0.42
	fill_light.rotation_degrees = Vector3(-35.0, -140.0, 0.0)
	root.add_child(fill_light)

	# 3. Orbiting 3D Planets + Crisp Elliptical Orbit Rings + Labels
	var planets_raw: Variant = system_dict.get("planets", [])
	if planets_raw is Array:
		var idx := 0
		for p_var in (planets_raw as Array):
			if p_var is Dictionary:
				_spawn_planet(p_var as Dictionary, idx)
				idx += 1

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
	_sync_camera()

	if not default_pick.is_empty():
		select_planet(str(default_pick.get("id", "")))


func set_active(enabled: bool) -> void:
	_is_active = enabled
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
			var surf_id := "kepler" if (kind == "iceWorld" or kind == "exoplanetLush") else ("earth" if (kind == "terrestrialEarth" or kind == "oceanWorld") else "mars")
			selected_planet = md.duplicate(true)
			selected_planet["canLand"] = true
			selected_planet["isMoon"] = true
			selected_planet["surfaceBlueprintId"] = surf_id
			if _selection_ring:
				var mr := float(me["visual_radius"])
				_selection_ring.scale = Vector3.ONE * maxf(mr * 1.55, 0.38)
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
	var pos := Vector3(clampf(node.position.x, -28.0, 28.0), 0.0, clampf(node.position.z, -28.0, 28.0))
	_zoom_anchor_active = false
	_has_last_zoom_world = false
	_target_focus = pos
	if instant:
		_current_focus = pos
		_sync_camera()


func find_closest_planet_to_world(world_xz: Vector3, landable_only: bool = true) -> Dictionary:
	_update_planet_positions()
	var best_d2 := 1e12
	var best_data: Dictionary = {}
	for pe in _planet_entries:
		var d: Dictionary = pe["data"]
		if landable_only and not bool(d.get("canLand", false)):
			continue
		var node: Node3D = pe["node"]
		var dx := node.position.x - world_xz.x
		var dz := node.position.z - world_xz.z
		var d2 := dx * dx + dz * dz
		if d2 < best_d2:
			best_d2 = d2
			best_data = d
	return best_data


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
				clampf(cur_cam_pos.x - offset_dir.x * _current_dist, -28.0, 28.0),
				0.0,
				clampf(cur_cam_pos.z - offset_dir.z * _current_dist, -28.0, 28.0)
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


func handle_input(event: InputEvent) -> void:
	if not _is_active:
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_zoom_toward_mouse(mb.position, 0.88)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_zoom_toward_mouse(mb.position, 1.14)
		elif mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				_mouse_down_pos = mb.position
				_mouse_dragged = false
				_is_orbiting = true
			else:
				if not _mouse_dragged:
					_pick_planet_at(mb.position)
				_is_orbiting = false
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			_is_orbiting = mb.pressed
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if _is_orbiting and mm.position.distance_to(_mouse_down_pos) > 5.0:
			_mouse_dragged = true
		if _is_orbiting:
			_zoom_anchor_active = false
			_target_yaw -= mm.relative.x * 0.0052
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0046, 0.16, 1.28)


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
			clampf(new_cam_pos.x - offset_dir.x * new_dist, -28.0, 28.0),
			0.0,
			clampf(new_cam_pos.z - offset_dir.z * new_dist, -28.0, 28.0)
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
		"orbit_speed": orbit_spd * 0.35,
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
	var m_spd := float(m_dict.get("orbitSpeed", 1.0)) * 0.45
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


func _update_labels() -> void:
	if cam == null or not _is_active:
		return
	var vp_rect := cam.get_viewport().get_visible_rect()
	for pe in _planet_entries:
		var node: Node3D = pe["node"]
		var lbl: Label = pe["label"]
		var world_pos := node.position + Vector3(0.0, float(pe["visual_radius"]) + 1.05, 0.0)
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
		var show_moon_lbl := (_current_dist <= 62.0) or (is_sel_parent and _current_dist <= 78.0)
		if not show_moon_lbl:
			m_lbl.visible = false
			continue
		var m_world := m_node.global_position + Vector3(0.0, float(me["visual_radius"]) + 0.34, 0.0)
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


func _pick_planet_at(screen_pos: Vector2) -> void:
	if cam == null:
		return
	var ro := cam.project_ray_origin(screen_pos)
	var rd := cam.project_ray_normal(screen_pos)
	var best_dist := 1e9
	var best_id := ""
	var best_data: Dictionary = {}

	for pe in _planet_entries:
		var center: Vector3 = (pe["node"] as Node3D).position
		var pick_r := maxf(float(pe["visual_radius"]) * 1.65, 1.35)
		var oc := center - ro
		var proj := oc.dot(rd)
		if proj < 0.0:
			continue
		var perp2 := oc.length_squared() - proj * proj
		if perp2 <= pick_r * pick_r and proj < best_dist:
			best_dist = proj
			best_data = pe["data"]
			best_id = str(best_data.get("id", ""))

	for me in _moon_entries:
		var m_center: Vector3 = (me["node"] as Node3D).global_position
		var m_pick_r := maxf(float(me["visual_radius"]) * 2.4, 0.72)
		var moc := m_center - ro
		var mproj := moc.dot(rd)
		if mproj < 0.0:
			continue
		var mperp2 := moc.length_squared() - mproj * mproj
		if mperp2 <= m_pick_r * m_pick_r and mproj < best_dist:
			best_dist = mproj
			var md: Dictionary = (me["data"] as Dictionary).duplicate(true)
			var mkind := str(md.get("kind", "barrenRock"))
			md["canLand"] = true
			md["isMoon"] = true
			md["surfaceBlueprintId"] = "kepler" if (mkind == "iceWorld" or mkind == "exoplanetLush") else ("earth" if (mkind == "terrestrialEarth" or mkind == "oceanWorld") else "mars")
			best_data = md
			best_id = str(md.get("id", ""))

	if not best_id.is_empty():
		var now_ms := Time.get_ticks_msec()
		var is_double := (best_id == _last_click_id and (now_ms - _last_click_time_ms) < 420)
		_last_click_id = best_id
		_last_click_time_ms = now_ms
		select_planet(best_id)
		if is_double and bool(best_data.get("canLand", false)) and _on_planet_land_requested.is_valid():
			_on_planet_land_requested.call(best_data)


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
		"blueWhiteB":
			return [Color(0.90, 0.96, 1.0), Color(0.36, 0.68, 1.0)]
		"redDwarfM":
			return [Color(1.0, 0.84, 0.68), Color(0.96, 0.28, 0.14)]
		"orangeK":
			return [Color(1.0, 0.92, 0.74), Color(1.0, 0.52, 0.16)]
		"wormhole":
			return [Color(1.0, 0.88, 0.52), Color(1.0, 0.44, 0.08)]
		_:
			return [Color(1.0, 0.97, 0.84), Color(1.0, 0.68, 0.18)]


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
