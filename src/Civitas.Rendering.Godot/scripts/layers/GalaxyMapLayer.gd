extends RefCounted

# Civitas #114 — Zoom Layer 3: Master of Orion Spiral Galaxy Map Renderer
# Consumes C# data/galaxy_blueprint.json:
# - Luminous golden-white spiral galactic core fading into indigo-blue spiral arms & dust lanes
# - 30 named star systems + 3 glowing orange-amber Wormholes
# - Crisp glowing star-lane constellation web
# - Subtle glowing faction/discovery rings (cyan, violet, emerald, amber)
# - Crisp 2D projected HUD labels with tiny planet-count pips (••••) above each star name!

const GALAXY_BLUEPRINT_PATH := "res://data/galaxy_blueprint.json"
const COMFORTABLE_MIN_DIST := 24.0
const COMFORTABLE_MAX_DIST := 148.0
const DEFAULT_DIST := 76.0
const ENTER_SYSTEM_TARGET_MIN := 19.0
const ENTER_SYSTEM_THRESHOLD := 22.0
const LANDING_FROM_SYSTEM_DIST := 34.0

var root: Node3D
var cam: Camera3D
var world_env: WorldEnvironment
var label_layer: CanvasLayer

var galaxy_data: Dictionary = {}
var systems_by_id: Dictionary = {}
var selected_system: Dictionary = {}

var _system_nodes: Array[Dictionary] = []
var _selection_ring: MeshInstance3D
var _star_lanes_mesh: MeshInstance3D
var star_lanes_enabled: bool = true
var _is_active: bool = false

var _target_focus := Vector3(0.0, 0.0, 1.0)
var _current_focus := Vector3(0.0, 0.0, 1.0)
var _target_yaw: float = 0.0
var _current_yaw: float = 0.0
var _target_pitch: float = 0.92
var _current_pitch: float = 0.92
var _target_dist: float = DEFAULT_DIST
var _current_dist: float = DEFAULT_DIST
var _pending_enter_down: bool = false
var _zoom_transition_locked: bool = false

var _is_orbiting := false
var _is_panning := false
var _mouse_down_pos := Vector2.ZERO
var _mouse_dragged := false
var _zoom_anchor_active := false
var _zoom_anchor_world := Vector3.ZERO
var _zoom_anchor_ray_dir := Vector3.DOWN
var _last_zoom_world_xz := Vector3.ZERO
var _has_last_zoom_world := false
var _last_click_time_ms: int = 0
var _last_click_id: String = ""

var _on_system_selected: Callable
var _on_system_open_requested: Callable
var on_zoom_enter_down: Callable


func build(parent: Node3D, on_selected: Callable, on_open_requested: Callable) -> bool:
	_on_system_selected = on_selected
	_on_system_open_requested = on_open_requested

	var raw := FileAccess.get_file_as_string(GALAXY_BLUEPRINT_PATH)
	if raw.is_empty():
		push_error("[GalaxyMapLayer] Failed to read %s" % GALAXY_BLUEPRINT_PATH)
		return false
	if raw.unicode_at(0) == 0xFEFF:
		raw = raw.substr(1)
	var parsed: Variant = JSON.parse_string(raw)
	if not (parsed is Dictionary):
		push_error("[GalaxyMapLayer] Invalid JSON in %s" % GALAXY_BLUEPRINT_PATH)
		return false
	galaxy_data = parsed

	root = Node3D.new()
	root.name = "GalaxyMapRoot"
	root.visible = false
	parent.add_child(root)

	cam = Camera3D.new()
	cam.name = "GalaxyMapCamera"
	cam.fov = 39.0
	cam.near = 0.2
	cam.far = 1600.0
	root.add_child(cam)

	label_layer = CanvasLayer.new()
	label_layer.name = "GalaxyMapLabels"
	label_layer.layer = 5
	label_layer.visible = false
	parent.add_child(label_layer)

	_build_environment()
	_build_spiral_core()
	_build_systems_and_lanes()
	_sync_camera()

	var default_id := str(galaxy_data.get("defaultSystemId", "sol"))
	select_system(default_id)
	return true


func get_system(system_id: String) -> Dictionary:
	return systems_by_id.get(system_id, {})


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


func select_system(system_id: String) -> void:
	if not systems_by_id.has(system_id):
		return
	selected_system = systems_by_id[system_id]
	var pos := Vector3(
		float(selected_system.get("galaxyX", 0.0)),
		float(selected_system.get("galaxyY", 0.0)),
		float(selected_system.get("galaxyZ", 0.0))
	)
	if _selection_ring:
		_selection_ring.position = pos
		_selection_ring.visible = true
	if _on_system_selected.is_valid():
		_on_system_selected.call(selected_system)


func focus_on_system(system_id: String, instant: bool = true) -> void:
	if not systems_by_id.has(system_id):
		return
	select_system(system_id)
	var sys: Dictionary = systems_by_id[system_id]
	var pos := Vector3(
		clampf(float(sys.get("galaxyX", 0.0)), -36.0, 36.0),
		0.0,
		clampf(float(sys.get("galaxyZ", 0.0)), -24.0, 24.0)
	)
	_zoom_anchor_active = false
	_has_last_zoom_world = false
	_target_focus = pos
	if instant:
		_current_focus = pos
		_sync_camera()


func find_closest_system_to_world(world_xz: Vector3, max_radius: float = 28.0) -> Dictionary:
	var best_d2 := max_radius * max_radius
	var best_sys: Dictionary = {}
	for entry in _system_nodes:
		var data: Dictionary = entry["data"]
		if str(data.get("spectralKind", "")) == "wormhole":
			continue
		var pos: Vector3 = entry["pos"]
		var dx := pos.x - world_xz.x
		var dz := pos.z - world_xz.z
		var d2 := dx * dx + dz * dz
		if d2 < best_d2:
			best_d2 = d2
			best_sys = data
	return best_sys


func set_star_lanes_visible(enabled: bool) -> void:
	star_lanes_enabled = enabled
	if is_instance_valid(_star_lanes_mesh):
		_star_lanes_mesh.visible = enabled


func toggle_star_lanes() -> bool:
	set_star_lanes_visible(not star_lanes_enabled)
	return star_lanes_enabled


func set_zoom_transition_locked(locked: bool) -> void:
	_zoom_transition_locked = locked
	if locked:
		_pending_enter_down = false
		_target_dist = clampf(_target_dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)


func set_zoom_distance(dist: float, instant: bool = true) -> void:
	_pending_enter_down = false
	_zoom_anchor_active = false
	_target_dist = clampf(dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)
	if instant:
		_current_dist = _target_dist
		_sync_camera()


func update(delta: float) -> void:
	if not _is_active:
		return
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
				clampf(cur_cam_pos.x - offset_dir.x * _current_dist, -36.0, 36.0),
				0.0,
				clampf(cur_cam_pos.z - offset_dir.z * _current_dist, -24.0, 24.0)
			)
		if absf(_current_dist - _target_dist) <= 1e-3:
			_zoom_anchor_active = false
	else:
		_current_focus = _current_focus.lerp(_target_focus, t)
	_sync_camera()
	_update_labels()

	if not _zoom_transition_locked and _pending_enter_down and _current_dist <= ENTER_SYSTEM_THRESHOLD:
		_pending_enter_down = false
		var probe_xz := _last_zoom_world_xz if _has_last_zoom_world else _current_focus
		var target_sys := find_closest_system_to_world(probe_xz)
		if target_sys.is_empty():
			target_sys = selected_system
		if not target_sys.is_empty():
			select_system(str(target_sys.get("id", "")))
		if on_zoom_enter_down.is_valid():
			on_zoom_enter_down.call(target_sys)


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
				if mb.shift_pressed:
					_is_panning = true
				else:
					_is_orbiting = true
			else:
				if not _mouse_dragged and not _is_panning:
					_pick_system_at(mb.position)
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
			_target_yaw -= mm.relative.x * 0.0045
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0042, 0.45, 1.48)
		elif _is_panning:
			_zoom_anchor_active = false
			var pan_scale := _target_dist * 0.0014
			var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
			var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
			_target_focus += (-right * mm.relative.x + fwd * mm.relative.y) * pan_scale
			_target_focus.x = clampf(_target_focus.x, -36.0, 36.0)
			_target_focus.z = clampf(_target_focus.z, -24.0, 24.0)


func _zoom_toward_mouse(screen_pos: Vector2, zoom_factor: float) -> void:
	var old_dist := _target_dist
	var min_allowed := COMFORTABLE_MIN_DIST if _zoom_transition_locked else ENTER_SYSTEM_TARGET_MIN
	var new_dist := clampf(old_dist * zoom_factor, min_allowed, COMFORTABLE_MAX_DIST)
	if zoom_factor < 1.0:
		if not _zoom_transition_locked and new_dist < COMFORTABLE_MIN_DIST:
			_pending_enter_down = true
	else:
		_pending_enter_down = false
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
			clampf(new_cam_pos.x - offset_dir.x * new_dist, -36.0, 36.0),
			0.0,
			clampf(new_cam_pos.z - offset_dir.z * new_dist, -24.0, 24.0)
		)


func get_zoom_telemetry() -> Dictionary:
	var min_d := COMFORTABLE_MIN_DIST
	var max_d := COMFORTABLE_MAX_DIST
	var pct := clampf((1.0 - (_current_dist - min_d) / (max_d - min_d)) * 100.0, 0.0, 100.0)
	var tier := "Sternen-Cluster" if pct >= 70.0 else ("Spiralarm" if pct >= 35.0 else "Galaxie-Totale")
	return {
		"dist": _current_dist,
		"target_dist": _target_dist,
		"min_dist": min_d,
		"max_dist": max_d,
		"enter_down_threshold": ENTER_SYSTEM_THRESHOLD,
		"pending_enter_down": _pending_enter_down,
		"pct": pct,
		"tier": tier,
	}


func cleanup() -> void:
	_system_nodes.clear()
	systems_by_id.clear()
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


func _build_environment() -> void:
	var sky_mat := ShaderMaterial.new()
	sky_mat.shader = load("res://shaders/space_nebula_sky.gdshader")
	sky_mat.set_shader_parameter("nebula_intensity", 0.62)
	sky_mat.set_shader_parameter("warm_nebula_weight", 0.14)
	sky_mat.set_shader_parameter("star_density", 1.25)

	var sky := Sky.new()
	sky.sky_material = sky_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.14, 0.20, 0.36)
	env.ambient_light_energy = 0.35
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.06
	env.tonemap_white = 6.5
	env.glow_enabled = true
	env.glow_intensity = 0.44
	env.glow_strength = 0.88
	env.glow_bloom = 0.18
	env.glow_hdr_threshold = 0.92

	world_env = WorldEnvironment.new()
	world_env.name = "GalaxySpaceEnvironment"
	world_env.environment = env


func _build_spiral_core() -> void:
	var disc_mesh := PlaneMesh.new()
	disc_mesh.size = Vector2(118.0, 92.0)

	var disc_mat := ShaderMaterial.new()
	disc_mat.shader = load("res://shaders/galaxy_spiral_core.gdshader")
	disc_mat.set_shader_parameter("spin_speed", 0.014)
	disc_mat.set_shader_parameter("core_intensity", 1.72)

	var disc := MeshInstance3D.new()
	disc.name = "GalacticSpiralCoreDisc"
	disc.mesh = disc_mesh
	disc.material_override = disc_mat
	disc.position = Vector3(0.0, -0.8, 0.0)
	disc.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(disc)


func _build_systems_and_lanes() -> void:
	var systems_raw: Variant = galaxy_data.get("systems", [])
	var sphere_mesh := SphereMesh.new()
	sphere_mesh.radius = 0.34
	sphere_mesh.height = 0.68
	sphere_mesh.radial_segments = 16
	sphere_mesh.rings = 10

	var flare_mesh := QuadMesh.new()
	flare_mesh.size = Vector2(3.6, 3.6)

	if systems_raw is Array:
		for s_var in (systems_raw as Array):
			if not (s_var is Dictionary):
				continue
			var s: Dictionary = s_var
			var sid := str(s.get("id", ""))
			systems_by_id[sid] = s
			var pos := Vector3(
				float(s.get("galaxyX", 0.0)),
				float(s.get("galaxyY", 0.0)),
				float(s.get("galaxyZ", 0.0))
			)
			var spectral := str(s.get("spectralKind", "yellowG"))
			var is_wormhole := (spectral == "wormhole")
			var star_r := float(s.get("starRadius", 1.1))
			var ring_accent := str(s.get("ringAccent", "none"))
			var star_col := _spectral_color(spectral)

			var node := Node3D.new()
			node.name = "Star_%s" % sid
			node.position = pos
			root.add_child(node)

			if not is_wormhole:
				var core_mat := StandardMaterial3D.new()
				core_mat.albedo_color = star_col.lerp(Color.WHITE, 0.55)
				core_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
				var core_mi := MeshInstance3D.new()
				core_mi.mesh = sphere_mesh
				core_mi.scale = Vector3.ONE * star_r
				core_mi.material_override = core_mat
				core_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				node.add_child(core_mi)

			var fmat := ShaderMaterial.new()
			fmat.shader = load("res://shaders/space_flare_billboard.gdshader")
			fmat.set_shader_parameter("flare_color", star_col)
			fmat.set_shader_parameter("intensity", 2.05 if is_wormhole else 1.55)
			fmat.set_shader_parameter("is_wormhole", is_wormhole)

			var flare_mi := MeshInstance3D.new()
			flare_mi.mesh = flare_mesh
			flare_mi.scale = Vector3.ONE * (1.28 if is_wormhole else star_r * 0.92)
			flare_mi.material_override = fmat
			flare_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			node.add_child(flare_mi)

			# Subtle glowing faction/discovery ring around key systems
			if ring_accent != "none":
				var rcol := _accent_color(ring_accent)
				var ring_mi := _create_ring_mesh(1.55 if not is_wormhole else 1.75, 0.068, rcol, 48)
				ring_mi.position = Vector3(0.0, -0.04, 0.0)
				node.add_child(ring_mi)

			# Crisp 2D projected label with tiny planet-count pips (••••) above system name!
			var vbox := VBoxContainer.new()
			vbox.add_theme_constant_override("separation", -2)
			vbox.mouse_filter = Control.MOUSE_FILTER_IGNORE
			label_layer.add_child(vbox)

			var planets_arr: Array = s.get("planets", []) if s.get("planets", []) is Array else []
			var pip_count := mini(planets_arr.size(), 8)
			if pip_count > 0:
				var pips_lbl := Label.new()
				pips_lbl.text = "•".repeat(pip_count)
				pips_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
				pips_lbl.add_theme_font_size_override("font_size", 11)
				pips_lbl.add_theme_color_override("font_color", _label_accent_color(ring_accent, is_wormhole).lerp(Color.WHITE, 0.35))
				pips_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.09, 0.95))
				pips_lbl.add_theme_constant_override("outline_size", 3)
				pips_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
				vbox.add_child(pips_lbl)

			var name_lbl := Label.new()
			name_lbl.text = str(s.get("name", sid)).to_upper()
			name_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			name_lbl.add_theme_font_size_override("font_size", 12 if (sid == "sol" or sid == "kepler") else 11)
			name_lbl.add_theme_color_override("font_color", _label_accent_color(ring_accent, is_wormhole))
			name_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.09, 0.96))
			name_lbl.add_theme_constant_override("outline_size", 4)
			name_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
			vbox.add_child(name_lbl)

			_system_nodes.append({
				"data": s,
				"pos": pos,
				"control": vbox,
			})

	# Build crisp glowing Star-Lane constellation web (ribbons on galactic plane)
	_build_star_lanes()

	# Selection reticle ring
	_selection_ring = _create_ring_mesh(2.15, 0.09, Color(0.32, 0.98, 0.94, 0.95), 56)
	_selection_ring.name = "GalaxySelectionRing"
	_selection_ring.visible = false
	root.add_child(_selection_ring)


func _build_star_lanes() -> void:
	var lanes_raw: Variant = galaxy_data.get("starLanes", [])
	if not (lanes_raw is Array):
		return

	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	for l_var in (lanes_raw as Array):
		if not (l_var is Dictionary):
			continue
		var lane: Dictionary = l_var
		var a_dict: Dictionary = systems_by_id.get(str(lane.get("fromSystemId", "")), {})
		var b_dict: Dictionary = systems_by_id.get(str(lane.get("toSystemId", "")), {})
		if a_dict.is_empty() or b_dict.is_empty():
			continue

		var p0 := Vector3(float(a_dict.get("galaxyX", 0.0)), float(a_dict.get("galaxyY", 0.0)) - 0.06, float(a_dict.get("galaxyZ", 0.0)))
		var p1 := Vector3(float(b_dict.get("galaxyX", 0.0)), float(b_dict.get("galaxyY", 0.0)) - 0.06, float(b_dict.get("galaxyZ", 0.0)))
		var is_wh := bool(lane.get("isWormholeLink", false))
		var accent := str(lane.get("accentColor", "slate"))
		var col := _lane_color(accent, is_wh)
		var width := 0.034 if is_wh else 0.026

		var dir := (p1 - p0).normalized()
		var side := dir.cross(Vector3.UP).normalized() * width

		if is_wh:
			# Dashed wormhole corridor segments
			var segs := 14
			for si in range(segs):
				if (si % 2) == 1:
					continue
				var q0 := p0.lerp(p1, float(si) / float(segs))
				var q1 := p0.lerp(p1, float(si + 1) / float(segs))
				_append_ribbon_quad(st, q0, q1, side, col)
		else:
			_append_ribbon_quad(st, p0, p1, side, col)

	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED

	var mi := MeshInstance3D.new()
	mi.name = "StarLaneConstellationWeb"
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.visible = star_lanes_enabled
	root.add_child(mi)
	_star_lanes_mesh = mi


func _append_ribbon_quad(st: SurfaceTool, p0: Vector3, p1: Vector3, side: Vector3, col: Color) -> void:
	var v0 := p0 - side
	var v1 := p0 + side
	var v2 := p1 + side
	var v3 := p1 - side
	st.set_color(col); st.add_vertex(v0)
	st.set_color(col); st.add_vertex(v1)
	st.set_color(col); st.add_vertex(v2)
	st.set_color(col); st.add_vertex(v0)
	st.set_color(col); st.add_vertex(v2)
	st.set_color(col); st.add_vertex(v3)


func _update_labels() -> void:
	if cam == null or not _is_active:
		return
	var vp_rect := cam.get_viewport().get_visible_rect()
	for entry in _system_nodes:
		var pos: Vector3 = entry["pos"]
		var ctrl: Control = entry["control"]
		var world_pos := pos + Vector3(0.0, 1.35, -0.55)
		if cam.is_position_behind(world_pos):
			ctrl.visible = false
			continue
		var screen_pos := cam.unproject_position(world_pos)
		if screen_pos.x < 12 or screen_pos.x > vp_rect.size.x - 12 or screen_pos.y < 54 or screen_pos.y > vp_rect.size.y - 16:
			ctrl.visible = false
			continue
		ctrl.visible = true
		var sz := ctrl.get_minimum_size()
		ctrl.position = Vector2(screen_pos.x - sz.x * 0.5, screen_pos.y - sz.y)


func _pick_system_at(screen_pos: Vector2) -> void:
	if cam == null:
		return
	var best_px := 34.0
	var best_id := ""
	for entry in _system_nodes:
		var pos: Vector3 = entry["pos"]
		if cam.is_position_behind(pos):
			continue
		var sp := cam.unproject_position(pos)
		var d := sp.distance_to(screen_pos)
		if d < best_px:
			best_px = d
			best_id = str((entry["data"] as Dictionary).get("id", ""))

	if not best_id.is_empty():
		var now_ms := Time.get_ticks_msec()
		var is_double := (best_id == _last_click_id and (now_ms - _last_click_time_ms) < 420)
		_last_click_id = best_id
		_last_click_time_ms = now_ms
		select_system(best_id)
		if is_double and _on_system_open_requested.is_valid():
			_on_system_open_requested.call(systems_by_id[best_id])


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


func _create_ring_mesh(radius: float, half_width: float, color: Color, segments: int) -> MeshInstance3D:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLE_STRIP)
	for i in range(segments + 1):
		var a := (float(i) / float(segments)) * TAU
		var ca := cos(a)
		var sa := sin(a)
		var r_in := maxf(radius - half_width, 0.1)
		var r_out := radius + half_width
		st.add_vertex(Vector3(ca * r_in, 0.0, sa * r_in))
		st.add_vertex(Vector3(ca * r_out, 0.0, sa * r_out))

	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED

	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


func _spectral_color(spectral: String) -> Color:
	match spectral:
		"blueWhiteB": return Color(0.54, 0.80, 1.0)
		"redDwarfM":  return Color(1.0, 0.42, 0.24)
		"orangeK":    return Color(1.0, 0.68, 0.28)
		"wormhole":   return Color(1.0, 0.56, 0.14)
		_:            return Color(1.0, 0.90, 0.56)


func _accent_color(accent: String) -> Color:
	match accent:
		"cyan":    return Color(0.18, 0.84, 0.98, 0.72)
		"violet":  return Color(0.76, 0.34, 0.96, 0.70)
		"emerald": return Color(0.22, 0.92, 0.64, 0.72)
		"amber":   return Color(1.00, 0.62, 0.18, 0.78)
		_:         return Color(0.56, 0.68, 0.86, 0.35)


func _label_accent_color(accent: String, is_wormhole: bool) -> Color:
	if is_wormhole:
		return Color(1.0, 0.74, 0.34)
	match accent:
		"cyan":    return Color(0.54, 0.94, 1.0)
		"violet":  return Color(0.88, 0.64, 1.0)
		"emerald": return Color(0.52, 0.98, 0.78)
		"amber":   return Color(1.0, 0.82, 0.48)
		_:         return Color(0.84, 0.90, 0.98)


func _lane_color(accent: String, is_wormhole: bool) -> Color:
	if is_wormhole:
		return Color(1.0, 0.58, 0.18, 0.24)
	match accent:
		"cyan":    return Color(0.26, 0.76, 0.96, 0.22)
		"violet":  return Color(0.68, 0.38, 0.92, 0.21)
		"emerald": return Color(0.26, 0.84, 0.62, 0.21)
		"amber":   return Color(0.94, 0.62, 0.24, 0.20)
		_:         return Color(0.46, 0.62, 0.84, 0.15)
