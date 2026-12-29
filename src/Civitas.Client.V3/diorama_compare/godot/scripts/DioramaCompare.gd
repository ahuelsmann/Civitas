extends Node3D

# Civitas 3 — Studio-Quality 2 x (3x3) Diorama Comparison Controller (Godot 4.7.2 Forward+)
# Supports: --variant=A|B  --capture-dir=<abs_path>  --auto-quit

var variant: String = "A"
var capture_dir: String = ""
var auto_quit: bool = false

var cam: Camera3D
var sun: DirectionalLight3D
var world_env: WorldEnvironment

var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}

# Capture state machine
var _stage: int = 0
var _frame_counter: int = 0
var _last_usec: int = 0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}

const WATER_Y: float = -0.22
const WARMUP_FRAMES: int = 28
const SAMPLE_FRAMES: int = 60


func _ready() -> void:
	_parse_args()
	_build_environment_and_sun()
	_build_camera()
	_build_terrain()
	_build_river_water()
	_build_hero_lodge_and_yard()
	_build_hero_bridge()
	_build_polyhaven_rocks_and_nature()
	_build_organic_forest()
	_build_instanced_meadow_foliage()

	_set_camera_overview()
	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"variant": variant,
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {}
	}
	print("[DioramaCompare] Initialized Variant %s | GPU: %s" % [variant, _telemetry["adapter"]])


func _parse_args() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--variant="):
			variant = arg.split("=")[1].strip_edges().to_upper()
		elif arg.begins_with("--capture-dir="):
			capture_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			auto_quit = true
	if capture_dir == "":
		capture_dir = ProjectSettings.globalize_path("res://../evidence-out")
	DirAccess.make_dir_recursive_absolute(capture_dir)


# ---------------------------------------------------------------------------
# Exact Mirror of Blender Terrain Height Function (Millimeter Grounding!)
# ---------------------------------------------------------------------------
func river_center_z(gx: float) -> float:
	return 2.25 + 0.85 * sin(gx * 0.34 + 0.4) + 0.25 * cos(gx * 0.72)


func path_center_x(gz: float) -> float:
	if gz < -0.5:
		return 0.0
	var t := gz - 2.25
	return 0.55 * sin(t * 0.42) + 0.12 * maxf(0.0, t)


func _smoothstep_f(edge0: float, edge1: float, x: float) -> float:
	if edge1 == edge0:
		return 0.0
	var t := clampf((x - edge0) / (edge1 - edge0), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)


func _fbm_noise(x: float, z: float) -> float:
	var v := 0.0
	v += 0.50 * sin(x * 0.41 + 0.7) * cos(z * 0.37 - 0.4)
	v += 0.28 * sin(x * 0.89 - z * 0.63 + 1.9)
	v += 0.14 * cos(x * 1.73 + z * 1.51 - 0.8)
	v += 0.08 * sin(x * 3.17 - z * 2.89 + 2.4)
	return v


func terrain_height(gx: float, gz: float) -> float:
	var h := 0.42 + 0.18 * _fbm_noise(gx, gz)

	# Back-left craggy outcrop
	var dx_r := (gx + 5.4) / 3.9
	var dz_r := (gz + 5.2) / 3.6
	var d_r := sqrt(dx_r * dx_r + dz_r * dz_r)
	if d_r < 1.35:
		var rock_bump := pow(1.0 - _smoothstep_f(0.0, 1.35, d_r), 1.45)
		var strata := 0.14 * sin(gx * 1.4 + gz * 1.1) + 0.08 * cos(gx * 2.7 - gz * 2.2)
		h += 2.35 * rock_bump + strata * rock_bump

	# Back-right gentle wooded hill
	var dx_h := (gx - 5.8) / 4.4
	var dz_h := (gz + 4.6) / 4.2
	var d_h := sqrt(dx_h * dx_h + dz_h * dz_h)
	if d_h < 1.25:
		var hill_bump := pow(1.0 - _smoothstep_f(0.0, 1.25, d_h), 1.6)
		h += 1.18 * hill_bump

	# Foreground knoll
	var dx_f := (gx + 5.6) / 3.6
	var dz_f := (gz - 6.0) / 3.2
	var d_f := sqrt(dx_f * dx_f + dz_f * dz_f)
	if d_f < 1.2:
		h += 0.48 * (1.0 - _smoothstep_f(0.0, 1.2, d_f))

	# Flatten settlement terrace
	var dx_t := (gx - 0.0) / 3.6
	var dz_t := (gz + 2.2) / 2.9
	var d_t := sqrt(dx_t * dx_t + dz_t * dz_t)
	var terrace_w := 1.0 - _smoothstep_f(0.55, 1.15, d_t)
	h = lerpf(h, 0.58, terrace_w)

	# Carve winding river
	var rz := river_center_z(gx)
	var dist_river := absf(gz - rz)
	var river_width := 1.65 + 0.22 * sin(gx * 0.55)
	var river_t := 1.0 - _smoothstep_f(river_width * 0.35, river_width * 1.45, dist_river)
	var river_bed_y := -0.82 + 0.06 * sin(gx * 1.3 + gz * 2.1)
	h = lerpf(h, river_bed_y, river_t)

	return h


func terrain_slope(gx: float, gz: float) -> float:
	var eps := 0.14
	var hx := (terrain_height(gx + eps, gz) - terrain_height(gx - eps, gz)) / (2.0 * eps)
	var hz := (terrain_height(gx, gz + eps) - terrain_height(gx, gz - eps)) / (2.0 * eps)
	var ny := 1.0 / sqrt(hx * hx + 1.0 + hz * hz)
	return 1.0 - ny


# ---------------------------------------------------------------------------
# Environment, PolyHaven HDRI Sky & Sun Lighting (Variant A vs Variant B)
# ---------------------------------------------------------------------------
func _build_environment_and_sun() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := PanoramaSkyMaterial.new()

	var hdri_path := "res://assets/polyhaven/hdri/hdri_morning_warm.hdr" if variant == "A" else "res://assets/polyhaven/hdri/hdri_crisp_afternoon.hdr"
	var hdri_tex := _load_tex(hdri_path)
	if hdri_tex:
		sky_mat.panorama = hdri_tex
	sky_mat.energy_multiplier = 1.18 if variant == "A" else 1.02
	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	# AgX studio filmic tonemapper
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.06 if variant == "A" else 0.98

	# Contact SSAO for rich miniature grounding
	env.ssao_enabled = true
	env.ssao_radius = 0.65 if variant == "A" else 0.90
	env.ssao_intensity = 1.25 if variant == "A" else 1.75
	env.ssao_power = 1.4

	# Subtle studio bloom
	env.glow_enabled = true
	env.glow_intensity = 0.26 if variant == "A" else 0.14
	env.glow_bloom = 0.08 if variant == "A" else 0.04
	env.glow_hdr_threshold = 1.05

	# Subtle atmospheric depth fog
	env.fog_enabled = true
	if variant == "A":
		env.ambient_light_sky_contribution = 0.82
		env.fog_light_color = Color(0.95, 0.86, 0.72)
		env.fog_density = 0.0045
		env.adjustment_enabled = true
		env.adjustment_saturation = 1.14
		env.adjustment_contrast = 1.04
	else:
		env.ambient_light_sky_contribution = 0.75
		env.fog_light_color = Color(0.74, 0.82, 0.90)
		env.fog_density = 0.0055
		env.adjustment_enabled = true
		env.adjustment_saturation = 0.96
		env.adjustment_contrast = 1.08

	world_env.environment = env
	add_child(world_env)

	# Primary Sun DirectionalLight3D with crisp 4K soft shadows
	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.shadow_bias = 0.03
	sun.shadow_normal_bias = 1.2
	sun.directional_shadow_max_distance = 45.0
	sun.directional_shadow_blend_splits = true
	if variant == "A":
		sun.light_color = Color(1.0, 0.90, 0.74)
		sun.light_energy = 2.40
		sun.rotation_degrees = Vector3(-34.0, -40.0, 0.0)
	else:
		sun.light_color = Color(1.0, 0.96, 0.91)
		sun.light_energy = 2.15
		sun.rotation_degrees = Vector3(-40.0, -46.0, 0.0)
	add_child(sun)


func _build_camera() -> void:
	cam = Camera3D.new()
	cam.near = 0.1
	cam.far = 160.0
	cam.current = true
	add_child(cam)


func _set_camera_overview() -> void:
	cam.fov = 34.0
	cam.position = Vector3(11.4, 9.6, 12.6)
	cam.look_at(Vector3(-0.35, 0.75, -0.45), Vector3.UP)


func _set_camera_hero_close() -> void:
	cam.fov = 36.0
	cam.position = Vector3(4.5, 2.95, 5.45)
	cam.look_at(Vector3(-0.15, 1.45, -1.65), Vector3.UP)


# ---------------------------------------------------------------------------
# Texture & Real PBR Material Helpers
# ---------------------------------------------------------------------------
func _load_tex(res_path: String) -> Texture2D:
	if _tex_cache.has(res_path):
		return _tex_cache[res_path]
	var abs_path := ProjectSettings.globalize_path(res_path)
	if FileAccess.file_exists(abs_path):
		var img := Image.load_from_file(abs_path)
		if img:
			if not res_path.ends_with(".hdr"):
				img.generate_mipmaps()
			var tex := ImageTexture.create_from_image(img)
			_tex_cache[res_path] = tex
			return tex
	push_warning("Missing texture: " + res_path)
	return null


func _load_pbr_set(alias: String) -> Dictionary:
	var base := "res://assets/polyhaven/textures/%s/" % alias
	var out := {}
	for k: String in ["diff", "nor_gl", "rough"]:
		for ext: String in ["jpg", "png"]:
			var p: String = base + k + "." + ext
			if ResourceLoader.exists(p) or FileAccess.file_exists(ProjectSettings.globalize_path(p)):
				out[k] = _load_tex(p)
				break
	return out


func _make_pbr_mat(alias: String, uv_scale: float = 1.0, tint: Color = Color.WHITE, rough_scale: float = 1.0, normal_scale: float = 1.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	var maps := _load_pbr_set(alias)
	if maps.has("diff"):
		m.albedo_texture = maps["diff"]
	if maps.has("nor_gl"):
		m.normal_enabled = true
		m.normal_texture = maps["nor_gl"]
		m.normal_scale = normal_scale
	if maps.has("rough"):
		m.roughness_texture = maps["rough"]
		m.roughness_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_RED
	m.albedo_color = tint
	m.roughness = rough_scale
	m.uv1_scale = Vector3(uv_scale, uv_scale, uv_scale)
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m


func _apply_material_map(root: Node, mat_map: Dictionary) -> void:
	if root is MeshInstance3D:
		var mi := root as MeshInstance3D
		if mi.mesh:
			for s in range(mi.mesh.get_surface_count()):
				var orig: Material = mi.mesh.surface_get_material(s)
				var mname: String = orig.resource_name if orig else ""
				if mat_map.has(mname):
					mi.set_surface_override_material(s, mat_map[mname])
	for child in root.get_children():
		_apply_material_map(child, mat_map)


func _instantiate_glb(res_path: String) -> Node3D:
	if _glb_cache.has(res_path):
		return (_glb_cache[res_path] as Node3D).duplicate() as Node3D
	var abs_path := ProjectSettings.globalize_path(res_path)
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var err := gltf.append_from_file(abs_path, state)
	if err != OK:
		push_error("Failed to load glTF/GLB (%d): %s" % [err, abs_path])
		return Node3D.new()
	var node := gltf.generate_scene(state) as Node3D
	if node == null:
		push_error("GLTFDocument.generate_scene returned null: " + abs_path)
		return Node3D.new()
	_glb_cache[res_path] = node
	return node.duplicate() as Node3D


func _compute_local_aabb(node: Node3D) -> AABB:
	var combined := AABB()
	var has_any := false
	var stack: Array = [[node, Transform3D.IDENTITY]]
	while stack.size() > 0:
		var pair = stack.pop_back()
		var n: Node = pair[0]
		var xf: Transform3D = pair[1]
		if n is Node3D and n != node:
			xf = xf * (n as Node3D).transform
		if n is MeshInstance3D and (n as MeshInstance3D).mesh:
			var aabb := xf * (n as MeshInstance3D).mesh.get_aabb()
			if not has_any:
				combined = aabb
				has_any = true
			else:
				combined = combined.merge(aabb)
		for c in n.get_children():
			stack.append([c, xf])
	return combined


func _place_normalized_model(res_path: String, gx: float, gz: float, target_extent: float, yaw_deg: float, sink: float = 0.03, pitch_deg: float = 0.0, roll_deg: float = 0.0) -> Node3D:
	var holder := Node3D.new()
	var inst := _instantiate_glb(res_path)
	var aabb := _compute_local_aabb(inst)
	var max_dim := maxf(aabb.size.x, maxf(aabb.size.y, aabb.size.z))
	var sc := 1.0
	if max_dim > 0.001:
		sc = target_extent / max_dim
	inst.scale = Vector3.ONE * sc
	# Shift so bottom of mesh rests at y = 0 inside holder
	inst.position = Vector3(
		-(aabb.position.x + aabb.size.x * 0.5) * sc,
		-aabb.position.y * sc,
		-(aabb.position.z + aabb.size.z * 0.5) * sc
	)
	holder.add_child(inst)
	holder.position = Vector3(gx, terrain_height(gx, gz) - sink, gz)
	holder.rotation_degrees = Vector3(pitch_deg, yaw_deg, roll_deg)
	add_child(holder)
	return holder


# ---------------------------------------------------------------------------
# 1. Terrain with 4-Layer Real PBR Splatting Shader
# ---------------------------------------------------------------------------
func _build_terrain() -> void:
	var terrain := _instantiate_glb("res://assets/meshes/terrain_3x3.glb")
	var shader := load("res://shaders/pbr_splat_terrain.gdshader") as Shader
	var smat := ShaderMaterial.new()
	smat.shader = shader

	var g_maps := _load_pbr_set("meadow_grass")
	var d_maps := _load_pbr_set("forest_floor")
	var r_maps := _load_pbr_set("cliff_rock")
	var s_maps := _load_pbr_set("river_sand")

	smat.set_shader_parameter("grass_albedo", g_maps.get("diff"))
	smat.set_shader_parameter("grass_normal", g_maps.get("nor_gl"))
	smat.set_shader_parameter("grass_rough", g_maps.get("rough"))

	smat.set_shader_parameter("dirt_albedo", d_maps.get("diff"))
	smat.set_shader_parameter("dirt_normal", d_maps.get("nor_gl"))
	smat.set_shader_parameter("dirt_rough", d_maps.get("rough"))

	smat.set_shader_parameter("rock_albedo", r_maps.get("diff"))
	smat.set_shader_parameter("rock_normal", r_maps.get("nor_gl"))
	smat.set_shader_parameter("rock_rough", r_maps.get("rough"))

	smat.set_shader_parameter("sand_albedo", s_maps.get("diff"))
	smat.set_shader_parameter("sand_normal", s_maps.get("nor_gl"))
	smat.set_shader_parameter("sand_rough", s_maps.get("rough"))

	smat.set_shader_parameter("water_level", WATER_Y)
	smat.set_shader_parameter("uv_scale", 1.25)
	smat.set_shader_parameter("rock_triplanar_scale", 0.34)
	smat.set_shader_parameter("normal_strength", 1.25)

	if variant == "A":
		# Warm vibrant spring meadow & golden stone feel
		smat.set_shader_parameter("grass_tint", Color(1.06, 1.12, 0.86))
		smat.set_shader_parameter("dirt_tint", Color(1.08, 0.98, 0.86))
		smat.set_shader_parameter("rock_tint", Color(1.04, 1.00, 0.94))
		smat.set_shader_parameter("sand_tint", Color(1.10, 1.02, 0.88))
	else:
		# Grounded mossy Nordic / European photorealistic miniature
		smat.set_shader_parameter("grass_tint", Color(0.84, 0.92, 0.78))
		smat.set_shader_parameter("dirt_tint", Color(0.86, 0.82, 0.76))
		smat.set_shader_parameter("rock_tint", Color(0.88, 0.90, 0.94))
		smat.set_shader_parameter("sand_tint", Color(0.86, 0.84, 0.80))

	_apply_material_map(terrain, {"Mat_TerrainSplat": smat})
	add_child(terrain)

	# Dark earth pedestal skirt around the 18x18 edge so the miniature slab has crisp thickness
	var skirt := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(17.96, 1.5, 17.96)
	skirt.mesh = box
	skirt.position = Vector3(0.0, -1.55, 0.0)
	skirt.material_override = _make_pbr_mat("cliff_rock", 4.0, Color(0.45, 0.42, 0.38), 0.95, 1.1)
	add_child(skirt)


# ---------------------------------------------------------------------------
# 2. Animated PBR River Water Plane
# ---------------------------------------------------------------------------
func _build_river_water() -> void:
	var water := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(18.0, 9.2)
	plane.subdivide_width = 72
	plane.subdivide_depth = 36
	water.mesh = plane
	water.position = Vector3(0.0, WATER_Y, 2.5)
	water.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	var smat := ShaderMaterial.new()
	smat.shader = load("res://shaders/pbr_river_water.gdshader") as Shader
	if variant == "A":
		smat.set_shader_parameter("shallow_color", Color(0.14, 0.62, 0.58))
		smat.set_shader_parameter("deep_color", Color(0.04, 0.24, 0.32))
		smat.set_shader_parameter("foam_color", Color(0.95, 0.98, 1.0))
		smat.set_shader_parameter("absorption_depth", 0.68)
		smat.set_shader_parameter("foam_width", 0.16)
		smat.set_shader_parameter("water_roughness", 0.06)
	else:
		smat.set_shader_parameter("shallow_color", Color(0.12, 0.34, 0.32))
		smat.set_shader_parameter("deep_color", Color(0.03, 0.11, 0.15))
		smat.set_shader_parameter("foam_color", Color(0.84, 0.89, 0.92))
		smat.set_shader_parameter("absorption_depth", 0.52)
		smat.set_shader_parameter("foam_width", 0.13)
		smat.set_shader_parameter("water_roughness", 0.04)

	water.material_override = smat
	add_child(water)


# ---------------------------------------------------------------------------
# 3. Hero Timber Hearth Lodge + Rustic Settlement Props (PolyHaven CC0!)
# ---------------------------------------------------------------------------
func _build_hero_lodge_and_yard() -> void:
	var lodge := _instantiate_glb("res://assets/meshes/hero_timber_lodge.glb")
	var lx := 0.0
	var lz := -2.35
	lodge.position = Vector3(lx, terrain_height(lx, lz), lz)
	lodge.rotation_degrees = Vector3(0.0, 4.0, 0.0)

	var mat_stone := _make_pbr_mat("stone_masonry", 1.15, Color(0.95, 0.92, 0.88) if variant == "A" else Color(0.82, 0.83, 0.84), 0.92, 1.35)
	var mat_plaster := _make_pbr_mat("wall_plaster", 1.2, Color(1.02, 0.96, 0.86) if variant == "A" else Color(0.90, 0.87, 0.82), 0.90, 1.0)
	var mat_timber := _make_pbr_mat("timber_oak", 1.1, Color(0.76, 0.58, 0.42) if variant == "A" else Color(0.54, 0.44, 0.36), 0.84, 1.2)
	var mat_roof: StandardMaterial3D
	if variant == "A":
		mat_roof = _make_pbr_mat("roof_thatch", 1.5, Color(1.12, 0.98, 0.72), 0.95, 1.35)
	else:
		mat_roof = _make_pbr_mat("roof_slate", 1.7, Color(0.78, 0.80, 0.84), 0.78, 1.25)

	var mat_window := StandardMaterial3D.new()
	mat_window.albedo_color = Color(0.98, 0.78, 0.40)
	mat_window.roughness = 0.18
	mat_window.emission_enabled = true
	mat_window.emission = Color(1.0, 0.68, 0.25)
	mat_window.emission_energy_multiplier = 1.65 if variant == "A" else 1.25

	var mat_iron := StandardMaterial3D.new()
	mat_iron.albedo_color = Color(0.16, 0.16, 0.18)
	mat_iron.metallic = 0.82
	mat_iron.roughness = 0.42

	_apply_material_map(lodge, {
		"Mat_StoneMasonry": mat_stone,
		"Mat_WallPlaster": mat_plaster,
		"Mat_TimberOak": mat_timber,
		"Mat_RoofSurface": mat_roof,
		"Mat_WindowGlow": mat_window,
		"Mat_IronHardware": mat_iron,
	})
	add_child(lodge)

	# Warm hearth/porch lantern bounce light right under the porch awning
	var porch_light := OmniLight3D.new()
	porch_light.position = Vector3(lx, terrain_height(lx, lz) + 1.85, lz + 2.25)
	porch_light.light_color = Color(1.0, 0.74, 0.38)
	porch_light.light_energy = 1.45 if variant == "A" else 1.15
	porch_light.omni_range = 4.6
	porch_light.omni_attenuation = 1.6
	add_child(porch_light)

	# Real Medieval Oak Barrels + PolyHaven CC0 Settlement Props nestled naturally around the lodge porch!
	for bp in [[-1.42, -0.38, 0.88, 24.0], [-1.98, -0.66, 0.82, 118.0]]:
		var b_inst := _instantiate_glb("res://assets/meshes/prop_oak_barrel.glb")
		_apply_material_map(b_inst, {"Mat_TimberOak": mat_timber, "Mat_IronHardware": mat_iron})
		b_inst.position = Vector3(bp[0], terrain_height(bp[0], bp[1]) - 0.02, bp[1])
		b_inst.scale = Vector3.ONE * float(bp[2])
		b_inst.rotation_degrees = Vector3(0.0, float(bp[3]), 0.0)
		add_child(b_inst)

	_place_normalized_model("res://assets/polyhaven/models/folding_wooden_stool/folding_wooden_stool_1k.gltf", 1.38, -0.32, 0.62, -28.0, 0.01)
	_place_normalized_model("res://assets/polyhaven/models/ceramic_pot/ceramic_pot_1k.gltf", 0.94, -0.58, 0.48, 42.0, 0.01)


# ---------------------------------------------------------------------------
# 4. Hero Arched Stone & Timber Footbridge
# ---------------------------------------------------------------------------
func _build_hero_bridge() -> void:
	var bridge := _instantiate_glb("res://assets/meshes/hero_stone_timber_bridge.glb")
	var bx := 0.05
	var bz := river_center_z(bx)
	# Bridge deck springs cleanly from bank height smoothly over water (-0.22m)
	bridge.position = Vector3(bx, 0.16, bz)
	bridge.rotation_degrees = Vector3(0.0, -7.0, 0.0)

	var mat_stone := _make_pbr_mat("stone_masonry", 1.2, Color(0.92, 0.90, 0.86) if variant == "A" else Color(0.80, 0.82, 0.84), 0.92, 1.3)
	var mat_timber := _make_pbr_mat("timber_oak", 1.15, Color(0.78, 0.60, 0.44) if variant == "A" else Color(0.56, 0.46, 0.38), 0.84, 1.2)
	var mat_planks := _make_pbr_mat("bridge_planks", 1.3, Color(0.92, 0.80, 0.66) if variant == "A" else Color(0.72, 0.66, 0.58), 0.86, 1.25)

	_apply_material_map(bridge, {
		"Mat_StoneMasonry": mat_stone,
		"Mat_TimberOak": mat_timber,
		"Mat_BridgePlanks": mat_planks,
	})
	add_child(bridge)


# ---------------------------------------------------------------------------
# 5. PolyHaven CC0 Sculpted Boulders, Rocky Outcrops, Fallen Log & Ferns
# ---------------------------------------------------------------------------
func _build_polyhaven_rocks_and_nature() -> void:
	# Sculpted mossy granite boulders (decimated PolyHaven boulder_01 CC0) forming the back-left rocky outcrop & riverbanks
	var boulders := [
		# Back-left rocky outcrop cluster (deeply rooted into hill, ZERO floating!)
		[-5.6, -4.8, 3.2, 32.0, 0.65],
		[-4.2, -5.6, 2.5, 148.0, 0.55],
		[-6.4, -3.2, 2.2, 224.0, 0.48],
		[-3.4, -4.2, 1.65, 86.0, 0.35],
		# Riverbank & hillside boulders
		[-3.6, 1.3, 1.25, 18.0, 0.24],
		[3.4, 1.65, 1.35, 128.0, 0.28],
		[4.6, 3.6, 1.05, 235.0, 0.22],
		[-4.2, 4.1, 1.15, 74.0, 0.22],
		[3.1, -4.8, 1.30, 55.0, 0.26],
	]
	for b in boulders:
		_place_normalized_model("res://assets/meshes/boulder_mossy.glb", b[0], b[1], b[2], b[3], b[4])

	# Extra mossy shoreline boulders in Variant B for dense photorealistic miniature feel
	if variant == "B":
		_place_normalized_model("res://assets/meshes/boulder_mossy.glb", -1.9, 3.8, 0.85, 44.0, 0.18)
		_place_normalized_model("res://assets/meshes/boulder_mossy.glb", 2.2, 0.85, 0.78, 165.0, 0.16)

	# Fallen weathered tree trunk resting naturally in the wooded back-right clearing (well clear of lodge porch!)
	_place_normalized_model("res://assets/polyhaven/models/dead_tree_trunk/dead_tree_trunk_1k.gltf", 5.2, -0.35, 2.45, 52.0, 0.14)

	# Sculpted PolyHaven forest ferns clustered near boulders, trees & riverbanks
	var ferns := [
		[-3.1, 0.8, 0.68, 15.0],
		[-3.8, -2.8, 0.76, 85.0],
		[-4.5, 3.6, 0.64, 140.0],
		[3.1, 0.9, 0.70, 210.0],
		[4.1, -2.5, 0.78, 305.0],
		[2.6, -4.0, 0.66, 52.0],
		[-2.4, -4.1, 0.72, 175.0],
		[5.2, 1.4, 0.68, 95.0],
	]
	if variant == "B":
		ferns.append_array([
			[-2.2, 4.2, 0.62, 22.0],
			[2.5, 4.1, 0.66, 118.0],
			[3.8, -0.4, 0.72, 245.0],
			[-5.1, 0.5, 0.74, 315.0],
		])
	for f in ferns:
		_place_normalized_model("res://assets/polyhaven/models/fern_02/fern_02_1k.gltf", f[0], f[1], f[2], f[3], 0.04)


# ---------------------------------------------------------------------------
# 6. Organic Multi-Branch Forest (Oak, Birch, Pine — Botanical Alpha Cards!)
# ---------------------------------------------------------------------------
func _make_foliage_shader_mat(diff_path: String, nor_path: String, tint: Color, backlight: Color) -> ShaderMaterial:
	var smat := ShaderMaterial.new()
	smat.shader = load("res://shaders/foliage_wind.gdshader") as Shader
	smat.set_shader_parameter("albedo_tex", _load_tex(diff_path))
	smat.set_shader_parameter("normal_tex", _load_tex(nor_path))
	smat.set_shader_parameter("foliage_tint", tint)
	smat.set_shader_parameter("backlight_color", backlight)
	smat.set_shader_parameter("alpha_scissor", 0.42)
	smat.set_shader_parameter("wind_strength", 0.038)
	smat.set_shader_parameter("roughness_val", 0.72 if variant == "A" else 0.78)
	return smat


func _build_organic_forest() -> void:
	var mat_bark := _make_pbr_mat("tree_bark", 1.2, Color(0.92, 0.86, 0.78) if variant == "A" else Color(0.76, 0.74, 0.72), 0.94, 1.35)
	var mat_birch_bark := StandardMaterial3D.new()
	mat_birch_bark.albedo_texture = _load_tex("res://assets/foliage/bark_birch_diff.png")
	mat_birch_bark.normal_enabled = true
	mat_birch_bark.normal_texture = _load_tex("res://assets/foliage/bark_birch_nor.png")
	mat_birch_bark.roughness = 0.85

	var oak_tint := Color(1.06, 1.12, 0.84) if variant == "A" else Color(0.80, 0.88, 0.74)
	var birch_tint := Color(1.12, 1.14, 0.82) if variant == "A" else Color(0.90, 0.94, 0.76)
	var pine_tint := Color(0.95, 1.08, 0.88) if variant == "A" else Color(0.74, 0.84, 0.76)

	var mat_oak_leaf := _make_foliage_shader_mat("res://assets/foliage/leaf_oak_diff.png", "res://assets/foliage/leaf_oak_nor.png", oak_tint, Color(0.34, 0.48, 0.14))
	var mat_birch_leaf := _make_foliage_shader_mat("res://assets/foliage/leaf_birch_diff.png", "res://assets/foliage/leaf_birch_nor.png", birch_tint, Color(0.42, 0.54, 0.16))
	var mat_pine_leaf := _make_foliage_shader_mat("res://assets/foliage/needle_pine_diff.png", "res://assets/foliage/needle_pine_nor.png", pine_tint, Color(0.18, 0.34, 0.16))

	var tree_mats := {
		"Mat_TreeBark": mat_bark,
		"Mat_BirchBark": mat_birch_bark,
		"Mat_FoliageOak": mat_oak_leaf,
		"Mat_FoliageBirch": mat_birch_leaf,
		"Mat_FoliagePine": mat_pine_leaf,
	}

	# Carefully composed tree placements framing the Lodge & River without blocking hero cameras!
	var trees := [
		# [type, x, z, scale, yaw_deg]
		["pine",  -6.8, -6.2, 1.08, 15.0],
		["pine",  -3.4, -6.8, 0.96, 112.0],
		["pine",   4.6, -6.0, 1.12, 205.0],
		["pine",   7.1, -3.4, 1.02, 58.0],
		["pine",   6.6, -6.8, 0.92, 285.0],
		["oak",   -5.8, -0.4, 1.05, 42.0],
		["oak",    5.6, -1.8, 0.98, 164.0],
		["oak",   -6.6,  5.6, 0.92, 240.0],
		["birch", -3.8, -3.6, 0.94, 28.0],
		["birch",  3.6, -3.8, 1.02, 136.0],
		["birch",  7.6,  0.4, 0.90, 310.0],
		["birch", -5.2,  6.8, 0.84, 88.0],
	]

	for t in trees:
		var path := "res://assets/meshes/tree_%s_detailed.glb" % t[0]
		var inst := _instantiate_glb(path)
		_apply_material_map(inst, tree_mats)
		var gx: float = t[1]
		var gz: float = t[2]
		inst.position = Vector3(gx, terrain_height(gx, gz) - 0.08, gz)
		inst.scale = Vector3.ONE * float(t[3])
		inst.rotation_degrees = Vector3(0.0, float(t[4]), 0.0)
		add_child(inst)


# ---------------------------------------------------------------------------
# 7. GPU-Instanced Grass Blades & Wildflowers (MultiMeshInstance3D)
# ---------------------------------------------------------------------------
func _extract_first_mesh(res_path: String) -> Mesh:
	var inst := _instantiate_glb(res_path)
	var found: Mesh = null
	var stack: Array = [inst]
	while stack.size() > 0:
		var n: Node = stack.pop_back()
		if n is MeshInstance3D and (n as MeshInstance3D).mesh:
			found = (n as MeshInstance3D).mesh
			break
		for c in n.get_children():
			stack.append(c)
	inst.queue_free()
	return found


func _build_instanced_meadow_foliage() -> void:
	var grass_mesh := _extract_first_mesh("res://assets/meshes/foliage_grass_clump.glb")
	var flower_mesh := _extract_first_mesh("res://assets/meshes/foliage_wildflower_clump.glb")
	if grass_mesh == null or flower_mesh == null:
		return

	var grass_shader := load("res://shaders/grass_instanced.gdshader") as Shader
	var mat_grass := ShaderMaterial.new()
	mat_grass.shader = grass_shader
	if variant == "A":
		mat_grass.set_shader_parameter("root_tint", Color(0.28, 0.44, 0.14))
		mat_grass.set_shader_parameter("tip_tint", Color(0.76, 0.94, 0.44))
		mat_grass.set_shader_parameter("backlight_color", Color(0.32, 0.48, 0.14))
	else:
		mat_grass.set_shader_parameter("root_tint", Color(0.20, 0.34, 0.14))
		mat_grass.set_shader_parameter("tip_tint", Color(0.56, 0.72, 0.38))
		mat_grass.set_shader_parameter("backlight_color", Color(0.20, 0.34, 0.12))
	mat_grass.set_shader_parameter("is_flower_petal", false)

	var mat_petal := ShaderMaterial.new()
	mat_petal.shader = grass_shader
	mat_petal.set_shader_parameter("is_flower_petal", true)

	grass_mesh = grass_mesh.duplicate()
	grass_mesh.surface_set_material(0, mat_grass)

	flower_mesh = flower_mesh.duplicate()
	flower_mesh.surface_set_material(0, mat_grass)
	if flower_mesh.get_surface_count() > 1:
		flower_mesh.surface_set_material(1, mat_petal)

	var rng := RandomNumberGenerator.new()
	rng.seed = 20261229

	var grass_target := 2200 if variant == "A" else 2600
	var flower_target := 180 if variant == "A" else 90

	var grass_xforms: Array[Transform3D] = []
	var flower_xforms: Array[Transform3D] = []

	var attempts := 0
	while (grass_xforms.size() < grass_target or flower_xforms.size() < flower_target) and attempts < 14000:
		attempts += 1
		var gx := rng.randf_range(-8.4, 8.4)
		var gz := rng.randf_range(-8.4, 8.4)
		var gy := terrain_height(gx, gz)

		# Skip underwater / wet riverbed
		if gy < WATER_Y + 0.16:
			continue
		# Skip steep rocky cliff faces
		if terrain_slope(gx, gz) > 0.24:
			continue
		# Skip hero lodge footprint + front entrance courtyard
		if absf(gx) < 2.55 and gz > -4.35 and gz < -0.35:
			continue
		# Skip worn dirt footpath
		if gz > -0.6 and gz < 7.2 and absf(gx - path_center_x(gz)) < 0.72:
			continue
		# Skip bridge abutments
		if absf(gx) < 1.35 and absf(gz - river_center_z(gx)) < 2.9:
			continue

		var sc := rng.randf_range(0.75, 1.38)
		var yaw := rng.randf_range(0.0, TAU)
		var xf := Transform3D(Basis(Vector3.UP, yaw).scaled(Vector3(sc, sc * rng.randf_range(0.85, 1.2), sc)), Vector3(gx, gy - 0.02, gz))

		if flower_xforms.size() < flower_target and rng.randf() < 0.14:
			flower_xforms.append(xf)
		elif grass_xforms.size() < grass_target:
			grass_xforms.append(xf)

	# Create Grass MultiMeshInstance3D
	var mm_grass := MultiMesh.new()
	mm_grass.transform_format = MultiMesh.TRANSFORM_3D
	mm_grass.mesh = grass_mesh
	mm_grass.instance_count = grass_xforms.size()
	for i in range(grass_xforms.size()):
		mm_grass.set_instance_transform(i, grass_xforms[i])
	var mmi_grass := MultiMeshInstance3D.new()
	mmi_grass.multimesh = mm_grass
	mmi_grass.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mmi_grass)

	# Create Wildflower MultiMeshInstance3D
	var mm_flower := MultiMesh.new()
	mm_flower.transform_format = MultiMesh.TRANSFORM_3D
	mm_flower.mesh = flower_mesh
	mm_flower.instance_count = flower_xforms.size()
	for i in range(flower_xforms.size()):
		mm_flower.set_instance_transform(i, flower_xforms[i])
	var mmi_flower := MultiMeshInstance3D.new()
	mmi_flower.multimesh = mm_flower
	mmi_flower.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mmi_flower)


# ---------------------------------------------------------------------------
# Frame Loop: Warmup -> Telemetry Sample -> 1920x1080 PNG Capture
# ---------------------------------------------------------------------------
func _process(_delta: float) -> void:
	if not auto_quit:
		return

	var now := Time.get_ticks_usec()
	var dt_ms := float(now - _last_usec) / 1000.0
	_last_usec = now

	_frame_counter += 1

	# Stage 0: Warmup overview_3x3 -> Stage 1: Sample + capture overview_3x3
	# Stage 2: Warmup hero_close   -> Stage 3: Sample + capture hero_close -> Quit
	if _stage == 0:
		if _frame_counter >= WARMUP_FRAMES:
			_stage = 1
			_frame_counter = 0
			_frame_times_ms.clear()
	elif _stage == 1:
		_frame_times_ms.append(dt_ms)
		if _frame_counter >= SAMPLE_FRAMES:
			_record_and_save_shot("overview_3x3", "civitas3-var%s-overview.png" % variant)
			_set_camera_hero_close()
			_stage = 2
			_frame_counter = 0
	elif _stage == 2:
		if _frame_counter >= WARMUP_FRAMES:
			_stage = 3
			_frame_counter = 0
			_frame_times_ms.clear()
	elif _stage == 3:
		_frame_times_ms.append(dt_ms)
		if _frame_counter >= SAMPLE_FRAMES:
			_record_and_save_shot("hero_close", "civitas3-var%s-close.png" % variant)
			_write_telemetry()
			_stage = 4
			get_tree().quit(0)


func _record_and_save_shot(shot_key: String, filename: String) -> void:
	var sorted: Array[float] = _frame_times_ms.duplicate()
	sorted.sort()
	var n: int = sorted.size()
	var med_ms: float = sorted[n / 2] if n > 0 else 16.6
	var p95_ms: float = sorted[mini(n - 1, int(float(n) * 0.95))] if n > 0 else 16.6
	var med_fps: float = 1000.0 / maxf(med_ms, 0.001)

	var draw_calls := int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	var primitives := int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
	var vram_mb := float(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)) / (1024.0 * 1024.0)

	var out_path := capture_dir.path_join(filename)
	var img := get_viewport().get_texture().get_image()
	img.save_png(out_path)

	_telemetry["shots"][shot_key] = {
		"file": out_path,
		"median_fps": snappedf(med_fps, 0.1),
		"median_ms": snappedf(med_ms, 0.01),
		"p95_ms": snappedf(p95_ms, 0.01),
		"draw_calls": draw_calls,
		"primitives": primitives,
		"vram_mb": snappedf(vram_mb, 0.1),
	}
	print("[CAPTURE] Variant %s | %s -> %s | FPS=%.1f (med=%.2fms p95=%.2fms) DC=%d Prim=%d VRAM=%.1fMB" % [
		variant, shot_key, filename, med_fps, med_ms, p95_ms, draw_calls, primitives, vram_mb
	])


func _write_telemetry() -> void:
	var tpath := capture_dir.path_join("telemetry_var%s.json" % variant)
	var f := FileAccess.open(tpath, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(_telemetry, "  "))
		f.close()
