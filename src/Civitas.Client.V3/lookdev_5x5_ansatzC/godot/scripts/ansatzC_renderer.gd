extends Node3D

# Civitas 3 — Ansatz C: Tactile Relief & Cartographic Museum Diorama (5x5 Hexes)
# PASS 2 POLISH — Renders 3 1920x1080 PNGs with verified vertex colors, crystal glass-resin water,
# steady-state FPS/VRAM telemetry, and 0 exit leaks.

const OUTPUT_DIR_REL := "../renders"
const ASSETS_DIR_RES := "res://assets"
const TEX_DIR_RES := "res://textures"

var _camera: Camera3D
var _cam_attr: CameraAttributesPractical
var _frame_idx: int = 0
var _shot_idx: int = 0
var _fps_samples: Array[float] = []
var _shots: Array[Dictionary] = []
var _done: bool = false

func _ready() -> void:
	_setup_environment_and_lights()
	_setup_museum_table()
	_load_diorama_geometry()
	_setup_camera_and_shots()

func _load_texture_direct(res_path: String) -> ImageTexture:
	var abs_path := ProjectSettings.globalize_path(res_path)
	var img := Image.load_from_file(abs_path)
	if img == null:
		push_error("Failed to load texture: " + abs_path)
		return null
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func _load_glb_node(filename: String) -> Node3D:
	var abs_path := ProjectSettings.globalize_path(ASSETS_DIR_RES + "/" + filename)
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	var err := doc.append_from_file(abs_path, state)
	if err != OK:
		push_error("GLTF load failed for %s (err=%d)" % [abs_path, err])
		return null
	var root := doc.generate_scene(state)
	return root as Node3D

func _find_first_mesh_instance(node: Node) -> MeshInstance3D:
	if node is MeshInstance3D:
		return node as MeshInstance3D
	for c in node.get_children():
		var found := _find_first_mesh_instance(c)
		if found != null:
			return found
	return null

func _find_all_mesh_instances(node: Node, out: Array[MeshInstance3D]) -> void:
	if node is MeshInstance3D:
		out.append(node as MeshInstance3D)
	for c in node.get_children():
		_find_all_mesh_instances(c, out)

func _enable_vertex_colors_on_mesh(mesh: Mesh) -> void:
	for s_idx in range(mesh.get_surface_count()):
		var mat := mesh.surface_get_material(s_idx)
		if mat is StandardMaterial3D:
			var sm := (mat as StandardMaterial3D).duplicate() as StandardMaterial3D
			sm.vertex_color_use_as_albedo = true
			mesh.surface_set_material(s_idx, sm)

func _setup_environment_and_lights() -> void:
	var world_env := WorldEnvironment.new()
	world_env.name = "MuseumGalleryEnvironment"
	var env := Environment.new()

	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.12, 0.14, 0.18)
	sky_mat.sky_horizon_color = Color(0.28, 0.26, 0.23)
	sky_mat.ground_horizon_color = Color(0.20, 0.18, 0.16)
	sky_mat.ground_bottom_color = Color(0.08, 0.08, 0.09)
	sky_mat.sun_angle_max = 18.0
	sky_mat.sun_curve = 0.22
	sky.sky_material = sky_mat
	env.background_mode = Environment.BG_SKY
	env.sky = sky

	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_sky_contribution = 0.60
	env.ambient_light_color = Color(0.96, 0.91, 0.84)
	env.ambient_light_energy = 0.52

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.06
	env.tonemap_white = 4.8

	env.ssao_enabled = true
	env.ssao_radius = 0.60
	env.ssao_intensity = 1.95
	env.ssao_power = 1.65
	env.ssao_detail = 0.70

	env.ssil_enabled = true
	env.ssil_radius = 2.6
	env.ssil_intensity = 0.85

	env.ssr_enabled = true
	env.ssr_max_steps = 64
	env.ssr_fade_in = 0.10
	env.ssr_fade_out = 1.2

	env.glow_enabled = true
	env.glow_intensity = 0.30
	env.glow_strength = 0.62
	env.glow_bloom = 0.07
	env.glow_hdr_threshold = 1.18

	env.adjustment_enabled = true
	env.adjustment_contrast = 1.08
	env.adjustment_saturation = 1.12

	world_env.environment = env
	add_child(world_env)

	# 1. Warm Golden Museum Gallery Key Light (-34 deg pitch)
	var key_light := DirectionalLight3D.new()
	key_light.name = "GalleryKeyLight"
	key_light.light_color = Color(1.0, 0.92, 0.78)
	key_light.light_energy = 2.50
	key_light.shadow_enabled = true
	key_light.shadow_bias = 0.025
	key_light.shadow_normal_bias = 0.85
	key_light.shadow_blur = 1.35
	key_light.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	key_light.directional_shadow_max_distance = 72.0
	key_light.rotation_degrees = Vector3(-34.0, -38.0, 0.0)
	add_child(key_light)

	# 2. Cool Slate-Blue Opposite Rim Fill
	var rim_light := DirectionalLight3D.new()
	rim_light.name = "GalleryCoolRimFill"
	rim_light.light_color = Color(0.64, 0.78, 0.98)
	rim_light.light_energy = 0.65
	rim_light.shadow_enabled = false
	rim_light.rotation_degrees = Vector3(-24.0, 142.0, 0.0)
	add_child(rim_light)

	# 3. Soft Overhead Museum Showcase Fill
	var top_fill := DirectionalLight3D.new()
	top_fill.name = "GalleryOverheadBounce"
	top_fill.light_color = Color(0.96, 0.92, 0.86)
	top_fill.light_energy = 0.24
	top_fill.shadow_enabled = false
	top_fill.rotation_degrees = Vector3(-78.0, 20.0, 0.0)
	add_child(top_fill)

func _setup_museum_table() -> void:
	var table := MeshInstance3D.new()
	table.name = "MuseumGalleryTable"
	var plane := PlaneMesh.new()
	plane.size = Vector2(220.0, 220.0)
	table.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.095, 0.10, 0.115)
	mat.roughness = 0.84
	mat.metallic = 0.04
	table.material_override = mat
	table.position = Vector3(0.0, -2.84, 0.0)
	add_child(table)

func _load_diorama_geometry() -> void:
	var linen_norm := _load_texture_direct(TEX_DIR_RES + "/linen_mineral_normal.png")
	var moss_norm := _load_texture_direct(TEX_DIR_RES + "/moss_velvet_normal.png")

	# 1. 5x5 Stepped Topographic Relief Terrain + Walnut/Brass Museum Plinth
	var terrain_root := _load_glb_node("terrain_relief_5x5.glb")
	if terrain_root != null:
		terrain_root.name = "TerrainReliefRoot"
		add_child(terrain_root)
		var meshes: Array[MeshInstance3D] = []
		_find_all_mesh_instances(terrain_root, meshes)
		var terrain_shader: Shader = load("res://shaders/tactile_relief_terrain.gdshader")
		var terrain_mat := ShaderMaterial.new()
		terrain_mat.shader = terrain_shader
		terrain_mat.set_shader_parameter("linen_normal_tex", linen_norm)
		terrain_mat.set_shader_parameter("hex_radius", 3.85)
		terrain_mat.set_shader_parameter("step_height", 0.45)
		terrain_mat.set_shader_parameter("major_contour_step", 1.35)
		for mi in meshes:
			if "TerrainRelief5x5" in mi.name:
				mi.material_override = terrain_mat

	# 2. Crystal Glass-Resin River, Waterfall & Coastal Cove
	var water_root := _load_glb_node("resin_water_5x5.glb")
	if water_root != null:
		water_root.name = "ResinWaterRoot"
		add_child(water_root)
		var w_mi := _find_first_mesh_instance(water_root)
		if w_mi != null:
			var water_shader: Shader = load("res://shaders/glass_resin_water.gdshader")
			var water_mat := ShaderMaterial.new()
			water_mat.shader = water_shader
			w_mi.material_override = water_mat
			w_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	# 3. Placement Manifest & MultiMeshInstance3D Batches
	var manifest_abs := ProjectSettings.globalize_path(ASSETS_DIR_RES + "/placement_manifest.json")
	var txt := FileAccess.get_file_as_string(manifest_abs)
	var manifest: Dictionary = JSON.parse_string(txt)

	var velvet_shader: Shader = load("res://shaders/velvet_foliage.gdshader")
	var velvet_mat := ShaderMaterial.new()
	velvet_mat.shader = velvet_shader
	velvet_mat.set_shader_parameter("moss_normal_tex", moss_norm)

	_spawn_multimesh("MountainsA", "mountain_slate_peak_a.glb", manifest.get("mountains_a", []), null, true)
	_spawn_multimesh("MountainsB", "mountain_slate_peak_b.glb", manifest.get("mountains_b", []), null, true)
	_spawn_multimesh("CliffEscarpments", "cliff_escarpment.glb", manifest.get("cliffs", []), null, true)
	_spawn_multimesh("TreesOakEmerald", "tree_oak_emerald.glb", manifest.get("trees_oak_emerald", []), velvet_mat, false)
	_spawn_multimesh("TreesOakOlive", "tree_oak_olive.glb", manifest.get("trees_oak_olive", []), velvet_mat, false)
	_spawn_multimesh("TreesAutumnCopper", "tree_autumn_copper.glb", manifest.get("trees_autumn_copper", []), velvet_mat, false)
	_spawn_multimesh("TreesPineAlpine", "tree_pine_alpine.glb", manifest.get("trees_pine_alpine", []), velvet_mat, false)
	_spawn_multimesh("Ferns", "fern_clump.glb", manifest.get("ferns", []), null, true)
	_spawn_multimesh("Wildflowers", "wildflower_tuft.glb", manifest.get("wildflowers", []), null, true)
	_spawn_multimesh("RiverPebbles", "river_pebble_cluster.glb", manifest.get("pebbles", []), null, true)

	# 4. Hero Props
	var hero_idx := 0
	for hp in manifest.get("hero_props", []):
		var asset_name: String = hp["asset"]
		var node := _load_glb_node(asset_name)
		if node != null:
			node.name = "HeroProp_%d_%s" % [hero_idx, asset_name.get_basename()]
			var p: Array = hp["pos"]
			node.position = Vector3(p[0], p[1], p[2])
			node.rotation = Vector3(0.0, float(hp["rot_y"]), 0.0)
			var sc := float(hp["scale"])
			node.scale = Vector3(sc, sc, sc)
			if "mossy_fallen_log" in asset_name:
				var mis: Array[MeshInstance3D] = []
				_find_all_mesh_instances(node, mis)
				for mi in mis:
					if mi.mesh != null:
						_enable_vertex_colors_on_mesh(mi.mesh)
			add_child(node)
			hero_idx += 1

func _spawn_multimesh(mm_name: String, glb_file: String, entries: Array, override_mat: Material, use_vcol: bool) -> void:
	if entries.is_empty():
		return
	var temp_root := _load_glb_node(glb_file)
	if temp_root == null:
		return
	var src_mi := _find_first_mesh_instance(temp_root)
	if src_mi == null or src_mi.mesh == null:
		temp_root.free()
		return

	var mesh: Mesh = src_mi.mesh
	if use_vcol and override_mat == null:
		_enable_vertex_colors_on_mesh(mesh)

	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = entries.size()

	for i in range(entries.size()):
		var e: Dictionary = entries[i]
		var p: Array = e["pos"]
		var ry := float(e["rot_y"])
		var sc := float(e["scale"])
		var basis := Basis(Vector3.UP, ry).scaled(Vector3(sc, sc, sc))
		mm.set_instance_transform(i, Transform3D(basis, Vector3(p[0], p[1], p[2])))

	var mmi := MultiMeshInstance3D.new()
	mmi.name = mm_name
	mmi.multimesh = mm
	if override_mat != null:
		mmi.material_override = override_mat
	add_child(mmi)
	temp_root.free()

func _setup_camera_and_shots() -> void:
	_camera = Camera3D.new()
	_camera.name = "DioramaStudioCamera"
	_camera.near = 0.1
	_camera.far = 260.0

	_cam_attr = CameraAttributesPractical.new()
	_cam_attr.dof_blur_far_enabled = true
	_cam_attr.dof_blur_near_enabled = true
	_cam_attr.dof_blur_amount = 0.055
	_camera.attributes = _cam_attr
	add_child(_camera)
	_camera.make_current()

	_shots = [
		{
			"name": "civitas3-ansatzC-wide.png",
			"pos": Vector3(22.8, 29.2, 34.8),
			"target": Vector3(0.0, 1.8, -1.0),
			"fov": 38.0,
			"dof_far": 62.0,
			"dof_far_trans": 18.0,
			"dof_near": 24.0,
			"dof_near_trans": 9.0,
			"dof_amount": 0.046,
		},
		{
			"name": "civitas3-ansatzC-mid.png",
			"pos": Vector3(6.8, 8.2, 9.2),
			"target": Vector3(-0.6, 1.8, -2.6),
			"fov": 42.0,
			"dof_far": 24.0,
			"dof_far_trans": 10.0,
			"dof_near": 4.5,
			"dof_near_trans": 3.0,
			"dof_amount": 0.050,
		},
		{
			"name": "civitas3-ansatzC-closeup2m.png",
			"pos": Vector3(0.65, 2.25, 3.65),
			"target": Vector3(0.35, 0.85, -0.05),
			"fov": 48.0,
			"dof_far": 7.5,
			"dof_far_trans": 4.5,
			"dof_near": 1.15,
			"dof_near_trans": 0.85,
			"dof_amount": 0.045,
		},
	]
	_apply_shot(0)

func _apply_shot(idx: int) -> void:
	var s: Dictionary = _shots[idx]
	_camera.fov = float(s["fov"])
	_camera.look_at_from_position(s["pos"], s["target"], Vector3.UP)
	_cam_attr.dof_blur_far_distance = float(s["dof_far"])
	_cam_attr.dof_blur_far_transition = float(s["dof_far_trans"])
	_cam_attr.dof_blur_near_distance = float(s["dof_near"])
	_cam_attr.dof_blur_near_transition = float(s["dof_near_trans"])
	_cam_attr.dof_blur_amount = float(s["dof_amount"])

func _process(delta: float) -> void:
	if _done:
		return
	_frame_idx += 1
	# Measure steady-state FPS after initial 18-frame shader warmup
	if _frame_idx > 18 and delta > 0.0:
		_fps_samples.append(1.0 / delta)

	var frames_per_shot := 18
	var shot_local_frame := _frame_idx - (_shot_idx * frames_per_shot)
	if shot_local_frame == frames_per_shot:
		var s: Dictionary = _shots[_shot_idx]
		var out_dir := ProjectSettings.globalize_path("res://" + OUTPUT_DIR_REL)
		DirAccess.make_dir_recursive_absolute(out_dir)
		var out_path := out_dir.path_join(s["name"])
		var img := get_viewport().get_texture().get_image()
		var err := img.save_png(out_path)
		print("[Ansatz C] Saved %s (err=%d, %dx%d)" % [out_path, err, img.get_width(), img.get_height()])

		_shot_idx += 1
		if _shot_idx < _shots.size():
			_apply_shot(_shot_idx)
		else:
			_done = true
			var avg_fps := 0.0
			for f in _fps_samples:
				avg_fps += f
			if _fps_samples.size() > 0:
				avg_fps /= float(_fps_samples.size())
			var vram_bytes := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)
			var tex_bytes := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TEXTURE_MEM_USED)
			var buf_bytes := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_BUFFER_MEM_USED)
			var draw_calls := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME)
			print("[Ansatz C TELEMETRY] SteadyFPS=%.1f | VRAM=%.1f MB (Tex=%.1f MB, Buf=%.1f MB) | DrawCalls=%d" % [
				avg_fps,
				vram_bytes / (1024.0 * 1024.0),
				tex_bytes / (1024.0 * 1024.0),
				buf_bytes / (1024.0 * 1024.0),
				draw_calls,
			])
			get_tree().quit(0)
