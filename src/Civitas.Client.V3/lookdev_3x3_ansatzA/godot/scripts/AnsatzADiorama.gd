extends Node3D

# Civitas 3 — Ansatz A: True 4K-Grade Photogrammetry AAA Close-Up Diorama (5x5 Hexes, 34x34m)
# Godot 4.7.2 Forward+ | 100% Pure Nature | Multi-Pass Cold-Eye Verified
# CLI args: --capture-dir=<abs_path>  --auto-quit

const HALF_SIZE: float = 17.0
const WATER_Y: float = -0.20
const UPPER_WATER_Y: float = 2.24
const WARMUP_FRAMES: int = 24
const SAMPLE_FRAMES: int = 45

var capture_dir: String = ""
var auto_quit: bool = false

var cam: Camera3D
var cam_attr: CameraAttributesPractical
var sun: DirectionalLight3D
var world_env: WorldEnvironment
var sun_motes_mm: MultiMeshInstance3D
var _mote_base_pos: PackedVector3Array = PackedVector3Array()
var _mote_phase: PackedFloat32Array = PackedFloat32Array()

var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}
var _mesh_cache: Dictionary = {}

# Capture state machine: 0=wide, 1=mid, 2=closeup2m
var _shot_idx: int = 0
var _frame_in_shot: int = 0
var _last_usec: int = 0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}
var _elapsed_time: float = 0.0

const SHOT_NAMES: Array[String] = [
	"civitas3-ansatzA-wide",
	"civitas3-ansatzA-mid",
	"civitas3-ansatzA-closeup2m",
]


func _ready() -> void:
	_parse_args()
	_build_environment_and_sun()
	_build_camera()
	_build_terrain()
	_build_water_and_waterfall()
	_build_photogrammetry_cliffs_and_boulders()
	_build_hero_closeup_nature_stage()
	_build_hero_resources()
	_build_mixed_woodland_forest()
	_build_instanced_3d_grass_and_clover()
	_build_instanced_river_pebbles()
	_build_drifting_sun_motes()

	_apply_camera_shot(0)
	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"ansatz": "A_Photogrammetry_5x5",
		"footprint_m": [34.0, 34.0],
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {}
	}
	print("[AnsatzA] Initialized 5x5 Photogrammetry Diorama | GPU: %s" % _telemetry["adapter"])


func _exit_tree() -> void:
	_tex_cache.clear()
	_glb_cache.clear()
	_mesh_cache.clear()


func _parse_args() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):
			capture_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			auto_quit = true
	if capture_dir == "":
		capture_dir = ProjectSettings.globalize_path("res://../evidence-out")
	DirAccess.make_dir_recursive_absolute(capture_dir)


# ---------------------------------------------------------------------------
# Exact Mirror of Blender 5.3.1 Terrain Height Function (Millimeter Grounding!)
# ---------------------------------------------------------------------------
func _smoothstep_f(e0: float, e1: float, x: float) -> float:
	if e1 == e0:
		return 0.0
	var t := clampf((x - e0) / (e1 - e0), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)


func _fbm(x: float, z: float) -> float:
	var v := 0.0
	v += 0.50 * sin(x * 0.28 + 0.7) * cos(z * 0.25 - 0.4)
	v += 0.27 * sin(x * 0.64 - z * 0.51 + 1.9)
	v += 0.14 * cos(x * 1.37 + z * 1.19 - 0.8)
	v += 0.06 * sin(x * 2.81 - z * 2.43 + 2.4)
	v += 0.03 * cos(x * 5.13 + z * 4.71 - 1.2)
	return v


func river_center_x(gz: float) -> float:
	var dz := gz + 3.0
	return 1.6 - 3.4 * sin(dz * 0.18) + 0.8 * (cos(dz * 0.36) - 1.0)


func upper_brook_x(gz: float) -> float:
	return 1.6 + (-5.2 - gz) * 0.48 + 0.65 * sin((gz + 5.2) * 0.34)


func river_half_width(gz: float) -> float:
	var base := 1.65 + 0.25 * sin(gz * 0.28)
	var pool_w := 1.05 * exp(-pow(gz + 2.4, 2.0) / 3.8)
	var bend_w := 0.55 * exp(-pow(gz - 3.8, 2.0) / 10.0)
	return base + pool_w + bend_w


func terrain_height(gx: float, gz: float) -> float:
	var h := 0.46 + 0.28 * _fbm(gx, gz)

	var escarp_z := -4.9 + 0.16 * (gx - 1.6) + 1.15 * sin(gx * 0.22 + 0.5)
	var cliff_t := _smoothstep_f(escarp_z + 2.8, escarp_z - 1.6, gz)
	var ne_boost := 1.65 * _smoothstep_f(-2.0, 14.0, gx) * _smoothstep_f(-1.0, -14.0, gz)
	var nw_boost := 1.25 * _smoothstep_f(2.0, -15.0, gx) * _smoothstep_f(-3.0, -15.0, gz)
	var strata := (0.14 * sin(gx * 0.9 + gz * 0.7) + 0.08 * cos(gx * 2.1 - gz * 1.8)) * cliff_t
	h += (2.35 + ne_boost + nw_boost) * cliff_t + strata

	var dx_e := (gx - 11.2) / 6.8
	var dz_e := (gz - 3.2) / 8.5
	var d_e := sqrt(dx_e * dx_e + dz_e * dz_e)
	if d_e < 1.35:
		h += 1.75 * pow(1.0 - _smoothstep_f(0.0, 1.35, d_e), 1.45)

	var dx_w := (gx + 10.2) / 7.2
	var dz_w := (gz - 1.8) / 7.8
	var d_w := sqrt(dx_w * dx_w + dz_w * dz_w)
	if d_w < 1.35:
		h += 1.15 * pow(1.0 - _smoothstep_f(0.0, 1.35, d_w), 1.5)

	var dx_sw := (gx + 11.5) / 6.0
	var dz_sw := (gz - 12.2) / 5.5
	var d_sw := sqrt(dx_sw * dx_sw + dz_sw * dz_sw)
	if d_sw < 1.3:
		h += 0.95 * pow(1.0 - _smoothstep_f(0.0, 1.3, d_sw), 1.4)

	var dx_b := (gx - 1.4) / 4.2
	var dz_b := (gz - 3.2) / 4.8
	var d_b := sqrt(dx_b * dx_b + dz_b * dz_b)
	var bank_flat := 1.0 - _smoothstep_f(0.35, 1.15, d_b)
	h = lerpf(h, 0.34 + 0.08 * _fbm(gx * 2.0, gz * 2.0), bank_flat * 0.55)

	if gz < -3.6:
		var ux := upper_brook_x(gz)
		var udist := absf(gx - ux)
		var uw := 1.25 + 0.18 * sin(gz * 0.45)
		var u_mask := _smoothstep_f(-3.8, -5.4, gz)
		var u_carve := (1.0 - _smoothstep_f(uw * 0.35, uw * 1.65, udist)) * u_mask
		var upper_bed := UPPER_WATER_Y - 0.36 + 0.05 * sin(gx * 2.2 + gz * 1.9)
		h = lerpf(h, upper_bed, u_carve)

	var rx := river_center_x(maxf(gz, -4.5))
	var rw := river_half_width(gz)
	var rdist := absf(gx - rx)
	var lower_mask := _smoothstep_f(-5.0, -2.9, gz)
	var river_t := (1.0 - _smoothstep_f(rw * 0.30, rw * 1.55, rdist)) * lower_mask

	var pool_deep := -0.52 * exp(-(pow(gx - 1.6, 2.0) + pow(gz + 2.4, 2.0)) / 4.2)
	var shoal_lift := 0.18 * _smoothstep_f(-0.2, 1.4, gx - rx) * exp(-pow(gz - 3.6, 2.0) / 14.0)
	var pebble_micro := 0.045 * sin(gx * 1.9 + gz * 2.3) + 0.025 * cos(gx * 3.7 - gz * 3.1)
	var river_bed_y := -0.66 + pool_deep + shoal_lift + pebble_micro
	h = lerpf(h, river_bed_y, river_t)

	var wf_lip := exp(-pow(gx - 1.6, 2.0) / 1.45 - pow(gz + 4.9, 2.0) / 0.85)
	h = lerpf(h, 1.92, wf_lip * 0.45)

	return h


func terrain_normal(gx: float, gz: float) -> Vector3:
	var eps := 0.14
	var hx := (terrain_height(gx + eps, gz) - terrain_height(gx - eps, gz)) / (2.0 * eps)
	var hz := (terrain_height(gx, gz + eps) - terrain_height(gx, gz - eps)) / (2.0 * eps)
	return Vector3(-hx, 1.0, -hz).normalized()


func terrain_slope(gx: float, gz: float) -> float:
	return 1.0 - terrain_normal(gx, gz).y


# ---------------------------------------------------------------------------
# Environment: AgX, Golden Raking Sun (-32 deg), Cool-Indigo Sky Fill, SSAO+SSIL+SSR
# ---------------------------------------------------------------------------
func _build_environment_and_sun() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := PanoramaSkyMaterial.new()

	var hdri := _load_tex("res://assets/hdri/hdri_morning_warm.hdr")
	if hdri:
		sky_mat.panorama = hdri
	sky_mat.energy_multiplier = 0.88
	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY

	# Deep cool-indigo sky fill for rich golden-sun vs cool-indigo shadow cinematic contrast
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.18, 0.28, 0.52)
	env.ambient_light_sky_contribution = 0.62
	env.ambient_light_energy = 0.58
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	# AgX filmic tonemapping
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.04

	# SSAO + SSIL + SSR (Full AAA Forward+ GI & Reflections)
	env.ssao_enabled = true
	env.ssao_radius = 0.72
	env.ssao_intensity = 1.55
	env.ssao_power = 1.50
	env.ssao_detail = 0.65

	env.ssil_enabled = true
	env.ssil_radius = 2.2
	env.ssil_intensity = 0.58
	env.ssil_sharpness = 0.92

	env.ssr_enabled = true
	env.ssr_max_steps = 32
	env.ssr_fade_in = 0.14
	env.ssr_fade_out = 2.0
	env.ssr_depth_tolerance = 0.2

	# Subtle golden bloom on sunlit water caustics & gold quartz
	env.glow_enabled = true
	env.glow_intensity = 0.22
	env.glow_bloom = 0.07
	env.glow_hdr_threshold = 1.12

	# Subtle crisp atmospheric depth haze
	env.fog_enabled = true
	env.fog_light_color = Color(0.68, 0.76, 0.88)
	env.fog_sun_scatter = 0.32
	env.fog_density = 0.0022

	env.adjustment_enabled = true
	env.adjustment_saturation = 1.12
	env.adjustment_contrast = 1.07

	world_env.environment = env
	add_child(world_env)

	# Golden raking sunlight (-28 deg pitch, carving deep sculptural shadows across cliffs & foliage)
	sun = DirectionalLight3D.new()
	sun.light_color = Color(1.0, 0.86, 0.64)
	sun.light_energy = 3.05
	sun.rotation_degrees = Vector3(-28.0, -46.0, 0.0)
	sun.shadow_enabled = true
	sun.shadow_bias = 0.025
	sun.shadow_normal_bias = 1.15
	sun.directional_shadow_max_distance = 62.0
	sun.directional_shadow_blend_splits = true
	add_child(sun)


func _build_camera() -> void:
	cam = Camera3D.new()
	cam.fov = 38.0
	cam.near = 0.08
	cam.far = 220.0
	cam_attr = CameraAttributesPractical.new()
	cam_attr.dof_blur_far_enabled = true
	cam_attr.dof_blur_near_enabled = false
	cam_attr.dof_blur_amount = 0.045
	cam.attributes = cam_attr
	add_child(cam)
	cam.make_current()


func _apply_camera_shot(idx: int) -> void:
	if idx == 0:
		# Shot 0: Wide 5x5 (34x34m) Hero Overview from SW elevated angle (unobstructed!)
		cam.fov = 39.0
		cam.look_at_from_position(Vector3(-23.5, 20.5, 25.5), Vector3(0.2, 0.5, -0.8), Vector3.UP)
		cam_attr.dof_blur_far_enabled = true
		cam_attr.dof_blur_far_distance = 44.0
		cam_attr.dof_blur_far_transition = 20.0
		cam_attr.dof_blur_amount = 0.028
	elif idx == 1:
		# Shot 1: Dramatic Mid-Shot across pebble river bend toward waterfall, cliffs & woodland
		cam.fov = 37.0
		cam.look_at_from_position(Vector3(-5.2, 3.25, 10.6), Vector3(1.15, 0.85, -2.1), Vector3.UP)
		cam_attr.dof_blur_far_enabled = true
		cam_attr.dof_blur_far_distance = 24.0
		cam_attr.dof_blur_far_transition = 14.0
		cam_attr.dof_blur_amount = 0.036
	else:
		# Shot 2: BRUTAL 2-METER CLOSE-UP (~2.2m from hero mossy log, mushrooms, ferns & pebble riverbank!)
		# Unobstructed view over crystal-clear shallow water with caustics -> wet cobbles -> grounded mossy log
		# -> realistic woodland mushrooms & lush ferns on dark forest_ground_04 humus -> dense 3D grass -> waterfall!
		cam.fov = 40.0
		var cam_pos := Vector3(-1.15, 1.16, 4.90)
		var target := Vector3(1.15, 0.28, 2.55)
		cam.look_at_from_position(cam_pos, target, Vector3.UP)
		cam_attr.dof_blur_far_enabled = true
		cam_attr.dof_blur_far_distance = 8.0
		cam_attr.dof_blur_far_transition = 8.5
		cam_attr.dof_blur_amount = 0.052


# ---------------------------------------------------------------------------
# Terrain (5x5 260x260 High-Density Mesh + 4-Layer 2K Photogrammetry PBR)
# ---------------------------------------------------------------------------
func _build_terrain() -> void:
	var t_node := _instantiate_glb("res://assets/meshes/terrain_5x5_ansatzA.glb")
	if t_node == null:
		push_error("[AnsatzA] Failed to load terrain_5x5_ansatzA.glb")
		return

	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/aaa_pbr_terrain.gdshader")

	mat.set_shader_parameter("grass_albedo", _load_tex("res://assets/textures/meadow_grass/diff.jpg"))
	mat.set_shader_parameter("grass_normal", _load_tex("res://assets/textures/meadow_grass/nor_gl.jpg"))
	mat.set_shader_parameter("grass_rough",  _load_tex("res://assets/textures/meadow_grass/rough.jpg"))

	mat.set_shader_parameter("forest_albedo", _load_tex("res://assets/textures/forest_ground_04/diff.jpg"))
	mat.set_shader_parameter("forest_normal", _load_tex("res://assets/textures/forest_ground_04/nor_gl.jpg"))
	mat.set_shader_parameter("forest_arm",    _load_tex("res://assets/textures/forest_ground_04/arm.jpg"))

	mat.set_shader_parameter("rock_albedo", _load_tex("res://assets/textures/cliff_rock/diff.jpg"))
	mat.set_shader_parameter("rock_normal", _load_tex("res://assets/textures/cliff_rock/nor_gl.jpg"))
	mat.set_shader_parameter("rock_rough",  _load_tex("res://assets/textures/cliff_rock/rough.jpg"))

	mat.set_shader_parameter("pebble_albedo", _load_tex("res://assets/textures/river_small_rocks/diff.jpg"))
	mat.set_shader_parameter("pebble_normal", _load_tex("res://assets/textures/river_small_rocks/nor_gl.jpg"))
	mat.set_shader_parameter("pebble_arm",    _load_tex("res://assets/textures/river_small_rocks/arm.jpg"))

	mat.set_shader_parameter("water_level", WATER_Y)
	mat.set_shader_parameter("upper_water_level", UPPER_WATER_Y)
	mat.set_shader_parameter("pebble_uv_scale", 0.85)
	mat.set_shader_parameter("forest_uv_scale", 0.52)
	mat.set_shader_parameter("grass_uv_scale",  0.50)
	mat.set_shader_parameter("rock_triplanar_scale", 0.30)
	mat.set_shader_parameter("normal_strength", 1.28)

	_apply_material_recursive(t_node, mat)
	add_child(t_node)


# ---------------------------------------------------------------------------
# Crystal-Clear Pebble River, Upper Highland Brook & Cascading Waterfall
# ---------------------------------------------------------------------------
func _build_water_and_waterfall() -> void:
	var river_mat := ShaderMaterial.new()
	river_mat.shader = load("res://shaders/aaa_crystal_river.gdshader")

	# Lower River Surface Plane (covers full lower valley at WATER_Y = -0.20)
	var river_mi := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(33.8, 22.8)
	pm.subdivide_width = 120
	pm.subdivide_depth = 100
	river_mi.mesh = pm
	river_mi.material_override = river_mat
	river_mi.position = Vector3(0.0, WATER_Y, 5.5)
	river_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(river_mi)

	# Upper Highland Brook Water
	var upper_node := _instantiate_glb("res://assets/meshes/upper_brook_water.glb")
	if upper_node:
		_apply_material_recursive(upper_node, river_mat)
		_set_shadow_casting_recursive(upper_node, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
		add_child(upper_node)

	# Cascading Waterfall Ribbon over Mossy Stone Ledge
	var wf_node := _instantiate_glb("res://assets/meshes/waterfall_cascade.glb")
	if wf_node:
		var wf_mat := ShaderMaterial.new()
		wf_mat.shader = load("res://shaders/aaa_waterfall.gdshader")
		_apply_material_recursive(wf_node, wf_mat)
		_set_shadow_casting_recursive(wf_node, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
		add_child(wf_node)


# ---------------------------------------------------------------------------
# Real Photogrammetry Cliff Wall & Talus Scree Boulders
# ---------------------------------------------------------------------------
func _build_photogrammetry_cliffs_and_boulders() -> void:
	# Cliff Wall along the North & East escarpment using real PolyHaven coastal_cliff_01/02/04
	# Deeply embedded into the terrain slope so ZERO floating overhangs or blocky cutouts appear!
	var cliff_placements: Array = [
		# [path, pos_xz, y_offset, rot_deg, scale_vec]
		["res://assets/meshes/polyhaven/coastal_cliff_02.glb", Vector2(-6.6, -7.8), -1.15, Vector3(0, 14, 0), Vector3(0.28, 0.34, 0.26)],
		["res://assets/meshes/polyhaven/coastal_cliff_04.glb", Vector2(11.4, -6.2), -1.45, Vector3(0, -28, 0), Vector3(0.18, 0.34, 0.20)],
		["res://assets/meshes/polyhaven/coastal_cliff_01.glb", Vector2(-11.8, -11.2), -1.05, Vector3(0, 26, 0), Vector3(0.16, 0.32, 0.20)],
		["res://assets/meshes/polyhaven/coastal_cliff_02.glb", Vector2(12.2, -0.8), -1.15, Vector3(0, -58, 0), Vector3(0.24, 0.28, 0.22)],
		# Waterfall lip & left gorge rocky buttress
		["res://assets/meshes/polyhaven/coast_rocks_01.glb", Vector2(-1.8, -4.7), -0.58, Vector3(4, 22, -3), Vector3(0.09, 0.38, 0.09)],
		["res://assets/meshes/polyhaven/coast_rocks_01.glb", Vector2(1.5, -5.8), -0.52, Vector3(2, 5, 0), Vector3(0.08, 0.30, 0.08)],
	]
	for cfg in cliff_placements:
		var xz: Vector2 = cfg[1]
		var gy := terrain_height(xz.x, xz.y) + float(cfg[2])
		_place_glb(cfg[0], Vector3(xz.x, gy, xz.y), cfg[3], cfg[4])

	# Talus Scree & Mossy River Boulders (deeply seated, framing both sides of waterfall & left slope!)
	var boulders: Array = [
		# Plunge pool & waterfall flank boulders (replaces blocky cliff cutout on right + frames left gorge!)
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-0.4, -2.6), -0.34, Vector3(0, 35, 0), 0.72],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(3.5, -2.3), -0.32, Vector3(0, -72, 0), 0.74],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(4.2, -4.2), -0.45, Vector3(6, 118, -8), 1.15],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-3.2, -3.9), -0.42, Vector3(-5, 48, 6), 1.05],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-4.4, -3.6), -0.38, Vector3(4, -32, -4), 1.18],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(0.15, -3.5), -0.36, Vector3(6, 118, -4), 0.78],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(3.25, -3.4), -0.34, Vector3(-4, 42, 5), 0.88],
		# Talus scree at cliff foot
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-5.4, -5.2), -0.30, Vector3(0, 64, 0), 0.96],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-7.8, -5.8), -0.30, Vector3(0, -25, 0), 1.08],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(6.5, -2.8), -0.32, Vector3(0, 145, 0), 0.85],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(8.6, -1.6), -0.28, Vector3(0, 12, 0), 0.95],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(10.2, 1.4), -0.28, Vector3(0, 88, 0), 0.88],
		# Riverbend half-submerged & shoreline mossy boulders (hero composition!)
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-1.4, -0.4), -0.28, Vector3(0, 18, 0), 0.56],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-3.8, 2.6), -0.28, Vector3(0, 110, 0), 0.62],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-4.4, 5.4), -0.26, Vector3(0, -45, 0), 0.68],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-1.2, 9.2), -0.28, Vector3(0, 74, 0), 0.64],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(1.8, 12.2), -0.26, Vector3(0, 155, 0), 0.72],
	]
	for b in boulders:
		var xz: Vector2 = b[1]
		var gy := terrain_height(xz.x, xz.y) + float(b[2])
		var sc := float(b[4])
		_place_glb(b[0], Vector3(xz.x, gy, xz.y), b[3], Vector3(sc, sc, sc))


# ---------------------------------------------------------------------------
# Hero 2-Meter Close-Up Nature Stage (Mossy Log, Ferns, Mushrooms, River Stones)
# ---------------------------------------------------------------------------
func _build_hero_closeup_nature_stage() -> void:
	# 1. Hero Photogrammetry Mossy Fallen Log — seated solidly along the bank contour (ZERO floating tips!)
	var log_xz := Vector2(1.62, 2.55)
	var log_y := terrain_height(log_xz.x, log_xz.y) - 0.04
	_place_glb(
		"res://assets/meshes/dead_tree_trunk_lod.glb",
		Vector3(log_xz.x, log_y, log_xz.y),
		Vector3(-4.0, -56.0, 2.0),
		Vector3(1.02, 1.02, 1.02)
	)

	# Second mossy fallen log deeper in the eastern woodland glade
	var log2_xz := Vector2(5.2, 6.4)
	_place_glb(
		"res://assets/meshes/dead_tree_trunk_lod.glb",
		Vector3(log2_xz.x, terrain_height(log2_xz.x, log2_xz.y) - 0.03, log2_xz.y),
		Vector3(3.0, 38.0, -2.0),
		Vector3(1.12, 1.12, 1.12)
	)

	# 2. Hero Half-Submerged Mossy River Boulders right at the water edge in 2m close-up!
	var hb_xz := Vector2(-0.32, 2.85)
	_place_glb(
		"res://assets/meshes/boulder_mossy_lod.glb",
		Vector3(hb_xz.x, terrain_height(hb_xz.x, hb_xz.y) - 0.16, hb_xz.y),
		Vector3(0, 62, 0),
		Vector3(0.42, 0.36, 0.42)
	)
	var hb2_xz := Vector2(0.45, 1.45)
	_place_glb(
		"res://assets/meshes/polyhaven/namaqualand_boulder_02.glb",
		Vector3(hb2_xz.x, terrain_height(hb2_xz.x, hb2_xz.y) - 0.16, hb2_xz.y),
		Vector3(4, -28, -3),
		Vector3(0.38, 0.34, 0.38)
	)

	# 3. Hero Mushrooms Clusters — realistic scale (0.52-0.66) & deeply seated (-0.065) so flat base disc is 100% buried!
	var mush_spots: Array = [
		[Vector2(1.08, 2.82), 24.0, 0.62],
		[Vector2(1.48, 3.05), 135.0, 0.54],
		[Vector2(1.22, 2.22), -40.0, 0.50],
		[Vector2(1.98, 2.48), 78.0, 0.58],
		[Vector2(4.85, 6.15), 110.0, 0.65],
	]
	for m in mush_spots:
		var xz: Vector2 = m[0]
		var gy := terrain_height(xz.x, xz.y) - 0.065
		var sc := float(m[2])
		_place_glb("res://assets/meshes/prop_mushrooms_cluster.glb", Vector3(xz.x, gy, xz.y), Vector3(0, float(m[1]), 0), Vector3(sc, sc, sc))

	# 4. Dense Real Photogrammetry Ferns (fern_02_lod.glb) — framing the mossy log, bank & left waterfall slope!
	var hero_ferns: Array = [
		[Vector2(1.75, 2.98), 15.0, 1.08],
		[Vector2(1.38, 3.38), 88.0, 0.94],
		[Vector2(2.15, 2.15), 162.0, 1.18],
		[Vector2(1.55, 1.72), 48.0, 1.04],
		[Vector2(2.42, 3.22), 210.0, 1.22],
		[Vector2(1.92, 3.85), -72.0, 1.12],
		[Vector2(2.75, 2.60), 32.0, 1.18],
		[Vector2(1.18, 1.32), 145.0, 0.94],
		[Vector2(2.15, 0.72), -18.0, 1.14],
		[Vector2(3.15, 1.45), 96.0, 1.25],
		# Extra ferns dressing the left waterfall gorge slope!
		[Vector2(-2.6, -3.5), 42.0, 1.18],
		[Vector2(-3.8, -3.2), 125.0, 1.26],
		[Vector2(-4.8, -2.8), -30.0, 1.15],
		[Vector2(-3.2, -2.2), 200.0, 1.10],
	]
	for hf in hero_ferns:
		var xz: Vector2 = hf[0]
		var gy := terrain_height(xz.x, xz.y)
		if gy < WATER_Y + 0.14:
			continue
		var sc := float(hf[2])
		_place_glb("res://assets/meshes/fern_02_lod.glb", Vector3(xz.x, gy - 0.04, xz.y), Vector3(0, float(hf[1]), 0), Vector3(sc, sc, sc))

	# Scatter 44 additional photogrammetry ferns across shaded woodland banks & waterfall mist zone
	var rng := RandomNumberGenerator.new()
	rng.seed = 202602
	var placed := 0
	for _i in range(280):
		if placed >= 44:
			break
		var gx := rng.randf_range(-13.5, 13.5)
		var gz := rng.randf_range(-12.0, 13.5)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y + 0.22 or terrain_slope(gx, gz) > 0.28:
			continue
		if gx < -3.5 and gz > -4.5 and gz < 6.5:
			continue
		# Keep immediate 2m close-up water-edge pocket clean
		if Vector2(gx, gz).distance_to(Vector2(0.45, 3.05)) < 1.25:
			continue
		var sc := rng.randf_range(0.78, 1.30)
		_place_glb("res://assets/meshes/fern_02_lod.glb", Vector3(gx, gy - 0.04, gz), Vector3(0, rng.randf_range(0, 360), 0), Vector3(sc, sc, sc))
		placed += 1


# ---------------------------------------------------------------------------
# Hero Natural Resources: Gold Quartz Outcrop & Wild Grapevine
# ---------------------------------------------------------------------------
func _build_hero_resources() -> void:
	# 1. Gleaming Photogrammetry Gold Quartz Outcrop on upper sunlit cliff terrace
	var gold_xz := Vector2(6.4, -7.8)
	var gold_y := terrain_height(gold_xz.x, gold_xz.y) - 0.08
	_place_glb(
		"res://assets/meshes/resource_gold_outcrop.glb",
		Vector3(gold_xz.x, gold_y, gold_xz.y),
		Vector3(0, -32.0, 0),
		Vector3(1.15, 1.15, 1.15)
	)

	# 2. Botanical Wild Grapevine on the sunlit western bank (prominent unobstructed view in wide.png!)
	var wine_xz := Vector2(-6.6, 3.8)
	var wine_y := terrain_height(wine_xz.x, wine_xz.y) - 0.05
	_place_glb(
		"res://assets/meshes/resource_grapevine.glb",
		Vector3(wine_xz.x, wine_y, wine_xz.y),
		Vector3(0, 32.0, 0),
		Vector3(1.15, 1.15, 1.15)
	)


# ---------------------------------------------------------------------------
# Lush Multi-Species Mixed Woodland Forest (Clear Sightlines for All 3 Shots!)
# ---------------------------------------------------------------------------
func _make_foliage_shader_mat(diff_path: String, nor_path: String, tint: Color, backlight: Color) -> ShaderMaterial:
	var smat := ShaderMaterial.new()
	smat.shader = load("res://shaders/foliage_wind.gdshader") as Shader
	smat.set_shader_parameter("albedo_tex", _load_tex(diff_path))
	smat.set_shader_parameter("normal_tex", _load_tex(nor_path))
	smat.set_shader_parameter("foliage_tint", tint)
	smat.set_shader_parameter("backlight_color", backlight)
	smat.set_shader_parameter("alpha_scissor", 0.42)
	smat.set_shader_parameter("wind_strength", 0.035)
	smat.set_shader_parameter("roughness_val", 0.74)
	return smat


func _build_mixed_woodland_forest() -> void:
	# Real PBR bark + botanical alpha-cutout leaf/needle shaders for detailed trees!
	var mat_bark := StandardMaterial3D.new()
	mat_bark.albedo_texture = _load_tex("res://assets/textures/tree_bark/diff.jpg")
	mat_bark.normal_enabled = true
	mat_bark.normal_texture = _load_tex("res://assets/textures/tree_bark/nor_gl.jpg")
	mat_bark.normal_scale = 1.35
	mat_bark.roughness_texture = _load_tex("res://assets/textures/tree_bark/rough.jpg")
	mat_bark.roughness = 0.92
	mat_bark.albedo_color = Color(0.84, 0.78, 0.72)

	var mat_birch_bark := StandardMaterial3D.new()
	mat_birch_bark.albedo_texture = _load_tex("res://assets/foliage/bark_birch_diff.png")
	mat_birch_bark.normal_enabled = true
	mat_birch_bark.normal_texture = _load_tex("res://assets/foliage/bark_birch_nor.png")
	mat_birch_bark.roughness = 0.85

	var mat_oak_leaf := _make_foliage_shader_mat("res://assets/foliage/leaf_oak_diff.png", "res://assets/foliage/leaf_oak_nor.png", Color(0.88, 0.98, 0.74), Color(0.30, 0.45, 0.12))
	var mat_birch_leaf := _make_foliage_shader_mat("res://assets/foliage/leaf_birch_diff.png", "res://assets/foliage/leaf_birch_nor.png", Color(0.98, 1.04, 0.74), Color(0.38, 0.50, 0.14))
	var mat_pine_leaf := _make_foliage_shader_mat("res://assets/foliage/needle_pine_diff.png", "res://assets/foliage/needle_pine_nor.png", Color(0.76, 0.92, 0.76), Color(0.16, 0.30, 0.14))

	var tree_mats := {
		"Mat_TreeBark": mat_bark,
		"Mat_BirchBark": mat_birch_bark,
		"Mat_FoliageOak": mat_oak_leaf,
		"Mat_FoliageBirch": mat_birch_leaf,
		"Mat_FoliagePine": mat_pine_leaf,
	}

	# Hand-crafted hero framing trees (clear sightlines for wide, mid, AND 2m close-up!)
	var hero_trees: Array = [
		# [glb_path, xz, yaw_deg, scale, needs_foliage_mat]
		# Eastern woodland bank framing the 2m close-up & mid-shot
		["res://assets/meshes/polyhaven/island_tree_01.glb", Vector2(4.6, 1.1), 34.0, 0.95, false],
		["res://assets/meshes/tree_birch_detailed.glb", Vector2(4.4, 4.8), 112.0, 1.20, true],
		["res://assets/meshes/tree_oak_detailed.glb", Vector2(7.0, 3.8), -45.0, 1.28, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(6.5, -0.8), 18.0, 1.34, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(9.4, 2.2), 85.0, 1.44, true],
		["res://assets/meshes/tree_oak_detailed.glb", Vector2(8.6, 7.6), 210.0, 1.26, true],
		["res://assets/meshes/tree_birch_detailed.glb", Vector2(4.6, 9.2), -15.0, 1.18, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(11.6, 6.4), 64.0, 1.42, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(12.8, 11.4), 140.0, 1.32, true],
		["res://assets/meshes/tree_oak_detailed.glb", Vector2(7.8, 12.6), 52.0, 1.20, true],
		["res://assets/meshes/polyhaven/island_tree_01.glb", Vector2(10.6, 10.2), -80.0, 0.92, false],

		# Northern highland cliff crest pines & photogrammetry trees (WELL CLEAR of upper brook!)
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(-3.2, -8.8), 22.0, 1.40, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(-6.4, -10.8), 108.0, 1.48, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(-10.8, -9.6), -35.0, 1.36, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(-0.8, -11.4), 74.0, 1.42, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(10.2, -10.8), 45.0, 1.50, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(12.8, -7.2), -82.0, 1.34, true],
		["res://assets/meshes/polyhaven/island_tree_01.glb", Vector2(-8.2, -6.0), 128.0, 0.92, false],
		["res://assets/meshes/tree_birch_detailed.glb", Vector2(11.4, -3.4), 19.0, 1.18, true],

		# Western & NW framing groves (keeping SW camera sightline & Wild Grapevine completely open!)
		["res://assets/meshes/tree_oak_detailed.glb", Vector2(-12.2, -2.6), 68.0, 1.26, true],
		["res://assets/meshes/tree_birch_detailed.glb", Vector2(-12.8, 2.4), -22.0, 1.20, true],
		["res://assets/meshes/tree_pine_detailed.glb", Vector2(-13.8, -6.2), 144.0, 1.44, true],
		["res://assets/meshes/polyhaven/island_tree_01.glb", Vector2(-6.2, -3.0), 204.0, 0.88, false],
		["res://assets/meshes/tree_birch_detailed.glb", Vector2(-12.4, 8.8), 95.0, 1.12, true],
	]

	for t in hero_trees:
		var xz: Vector2 = t[1]
		var gy := terrain_height(xz.x, xz.y) - 0.12
		var sc := float(t[3])
		var inst := _place_glb(t[0], Vector3(xz.x, gy, xz.y), Vector3(0, float(t[2]), 0), Vector3(sc, sc, sc))
		if inst and bool(t[4]):
			_apply_material_map(inst, tree_mats)


# ---------------------------------------------------------------------------
# Ultra-Dense GPU-Instanced 3D Multi-Blade Grass & Meadow Clover (MultiMeshInstance3D)
# ---------------------------------------------------------------------------
func _build_instanced_3d_grass_and_clover() -> void:
	var grass_mesh := _extract_first_mesh("res://assets/meshes/grass_tuft_3d.glb")
	var clover_mesh := _extract_first_mesh("res://assets/meshes/clover_tuft_3d.glb")
	if grass_mesh == null or clover_mesh == null:
		push_error("[AnsatzA] Missing 3D grass or clover mesh!")
		return

	var grass_mat := ShaderMaterial.new()
	grass_mat.shader = load("res://shaders/aaa_grass_blade.gdshader")
	grass_mat.set_shader_parameter("preserve_blossom_color", false)
	grass_mat.set_shader_parameter("root_tint", Vector3(0.32, 0.46, 0.20))
	grass_mat.set_shader_parameter("tip_tint",  Vector3(1.06, 1.14, 0.80))

	var clover_mat := ShaderMaterial.new()
	clover_mat.shader = load("res://shaders/aaa_grass_blade.gdshader")
	clover_mat.set_shader_parameter("preserve_blossom_color", true)
	clover_mat.set_shader_parameter("root_tint", Vector3(0.36, 0.50, 0.24))
	clover_mat.set_shader_parameter("tip_tint",  Vector3(0.98, 1.06, 0.78))

	var rng := RandomNumberGenerator.new()
	rng.seed = 44019

	var grass_xforms: Array[Transform3D] = []
	var clover_xforms: Array[Transform3D] = []

	# Pass 1: 11,400 broad 3D grass tufts across the entire 34x34m 5x5 diorama (covering steeper slopes up to 0.36!)
	for _i in range(25000):
		if grass_xforms.size() >= 11400:
			break
		var gx := rng.randf_range(-16.4, 16.4)
		var gz := rng.randf_range(-16.4, 16.4)
		var gy := terrain_height(gx, gz)
		# Keep out of submerged water & bare vertical cliff faces
		var local_wy := UPPER_WATER_Y if (gz < -5.0 and gy > 1.2) else WATER_Y
		if gy < local_wy + 0.12:
			continue
		if terrain_slope(gx, gz) > 0.36:
			continue
		# Avoid covering the wet river pebble bar & immediate 2m close-up mossy-log humus pocket!
		var rx := river_center_x(maxf(gz, -4.5))
		var rw := river_half_width(gz)
		if gz > -3.5 and absf(gx - rx) < rw * 0.96 and gy < WATER_Y + 0.25:
			continue
		if Vector2(gx, gz).distance_to(Vector2(1.25, 2.75)) < 0.95:
			continue
		# Keep camera lens foreground clear for closeup2m
		if Vector2(gx, gz).distance_to(Vector2(-0.55, 4.35)) < 1.15:
			continue

		var nrm := terrain_normal(gx, gz)
		var yaw := rng.randf_range(0.0, TAU)
		var sc_xz := rng.randf_range(0.82, 1.55)
		var sc_y := rng.randf_range(0.70, 1.42)
		var b := _aligned_basis(nrm, yaw, Vector3(sc_xz, sc_y, sc_xz))
		grass_xforms.append(Transform3D(b, Vector3(gx, gy - 0.025, gz)))

	# Pass 2: 2,800 EXTRA HERO DENSITY 3D grass tufts framing the 2-meter close-up riverbank & glade!
	for _i in range(7800):
		if grass_xforms.size() >= 14200:
			break
		var gx := rng.randf_range(-2.2, 5.2)
		var gz := rng.randf_range(0.2, 6.4)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y + 0.18 or terrain_slope(gx, gz) > 0.32:
			continue
		# Keep mossy log + mushrooms humus pocket unobstructed while densely framing with 3D grass right up to it!
		var d_hero := Vector2(gx, gz).distance_to(Vector2(1.25, 2.75))
		if d_hero < 0.88:
			continue
		if Vector2(gx, gz).distance_to(Vector2(-0.55, 4.35)) < 1.18:
			continue
		var nrm := terrain_normal(gx, gz)
		var yaw := rng.randf_range(0.0, TAU)
		# Delicate shorter 3D grass right around the humus edge, fuller lush grass behind!
		var edge_scale := clampf((d_hero - 0.78) / 1.15, 0.52, 1.18)
		var sc_xz := rng.randf_range(0.72, 1.32) * edge_scale
		var sc_y := rng.randf_range(0.58, 1.16) * edge_scale
		var b := _aligned_basis(nrm, yaw, Vector3(sc_xz, sc_y, sc_xz))
		grass_xforms.append(Transform3D(b, Vector3(gx, gy - 0.025, gz)))

	# Pass 3: 2,400 subtle small 3D meadow clover accents (tucked naturally inside the 3D grass, NEVER a geometric foreground mat!)
	for _i in range(8000):
		if clover_xforms.size() >= 2400:
			break
		var gx := rng.randf_range(-16.0, 16.0)
		var gz := rng.randf_range(-16.0, 16.0)
		var gy := terrain_height(gx, gz)
		var local_wy := UPPER_WATER_Y if (gz < -5.0 and gy > 1.2) else WATER_Y
		if gy < local_wy + 0.22 or terrain_slope(gx, gz) > 0.26:
			continue
		# Keep the 2-meter close-up foreground clean of geometric pinwheels so 3D grass, humus & pebbles shine!
		if Vector2(gx, gz).distance_to(Vector2(0.85, 3.25)) < 2.35:
			continue
		var nrm := terrain_normal(gx, gz)
		var yaw := rng.randf_range(0.0, TAU)
		var sc := rng.randf_range(0.45, 0.72)
		var b := _aligned_basis(nrm, yaw, Vector3(sc, sc, sc))
		clover_xforms.append(Transform3D(b, Vector3(gx, gy - 0.02, gz)))

	_spawn_multimesh("GrassTufts3D", grass_mesh, grass_mat, grass_xforms, false)
	_spawn_multimesh("CloverTufts3D", clover_mesh, clover_mat, clover_xforms, false)
	print("[AnsatzA] Instanced %d 3D grass tufts + %d 3D clover tufts" % [grass_xforms.size(), clover_xforms.size()])


# ---------------------------------------------------------------------------
# 3D Sculpted River Cobble & Pebble Clusters Along Shallow Water & Shoreline
# ---------------------------------------------------------------------------
func _build_instanced_river_pebbles() -> void:
	var peb_mesh := _extract_first_mesh("res://assets/meshes/river_pebble_cluster.glb")
	if peb_mesh == null:
		return

	var peb_mat := StandardMaterial3D.new()
	peb_mat.vertex_color_use_as_albedo = false
	peb_mat.albedo_color = Color(0.76, 0.73, 0.68)
	peb_mat.albedo_texture = _load_tex("res://assets/textures/river_small_rocks/diff.jpg")
	peb_mat.normal_enabled = true
	peb_mat.normal_texture = _load_tex("res://assets/textures/river_small_rocks/nor_gl.jpg")
	peb_mat.normal_scale = 0.95
	peb_mat.roughness = 0.16 # Wet river cobble sheen!
	peb_mat.metallic = 0.0

	var rng := RandomNumberGenerator.new()
	rng.seed = 88019
	var xforms: Array[Transform3D] = []

	# 1. Organic 3D cobble clusters scattered across the shallow shoal & wet pebble edge (NOT in a rigid line!)
	for _i in range(600):
		if xforms.size() >= 150:
			break
		var gz := rng.randf_range(0.4, 6.2)
		var rx := river_center_x(gz)
		var rw := river_half_width(gz)
		var gx := rx + rng.randf_range(-rw * 0.55, rw * 1.15)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y - 0.48 or gy > WATER_Y + 0.16:
			continue
		var nrm := terrain_normal(gx, gz)
		var sc := rng.randf_range(0.45, 1.25)
		var b := _aligned_basis(nrm, rng.randf_range(0.0, TAU), Vector3(sc, sc * 0.65, sc))
		xforms.append(Transform3D(b, Vector3(gx, gy - 0.035, gz)))

	# 2. Additional 160 cobble clusters along the full river length
	for _i in range(700):
		if xforms.size() >= 310:
			break
		var gz := rng.randf_range(-3.2, 15.8)
		var rx := river_center_x(gz)
		var rw := river_half_width(gz)
		var gx := rx + rng.randf_range(-rw * 1.05, rw * 1.05)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y - 0.52 or gy > WATER_Y + 0.14:
			continue
		var nrm := terrain_normal(gx, gz)
		var sc := rng.randf_range(0.55, 1.40)
		var b := _aligned_basis(nrm, rng.randf_range(0.0, TAU), Vector3(sc, sc * 0.65, sc))
		xforms.append(Transform3D(b, Vector3(gx, gy - 0.04, gz)))

	_spawn_multimesh("RiverPebbleClusters3D", peb_mesh, peb_mat, xforms, true)


# ---------------------------------------------------------------------------
# Drifting Golden Sun-Motes (Woodland Pollen Catching Raking Sunbeams)
# ---------------------------------------------------------------------------
func _build_drifting_sun_motes() -> void:
	var count := 160
	var qm := QuadMesh.new()
	qm.size = Vector2(0.055, 0.055)
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/aaa_sun_motes.gdshader")
	mat.set_shader_parameter("mote_alpha", 0.48)

	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = qm
	mm.instance_count = count

	var rng := RandomNumberGenerator.new()
	rng.seed = 55101
	_mote_base_pos.resize(count)
	_mote_phase.resize(count)
	for i in range(count):
		var hero := i < 65
		var gx := rng.randf_range(-2.2, 4.0) if hero else rng.randf_range(-12.0, 12.0)
		var gz := rng.randf_range(0.2, 5.8) if hero else rng.randf_range(-9.0, 12.0)
		var gy := terrain_height(gx, gz) + rng.randf_range(0.35, 2.6)
		_mote_base_pos[i] = Vector3(gx, gy, gz)
		_mote_phase[i] = rng.randf_range(0.0, TAU)
		mm.set_instance_transform(i, Transform3D(Basis(), _mote_base_pos[i]))

	sun_motes_mm = MultiMeshInstance3D.new()
	sun_motes_mm.name = "GoldenSunMotes"
	sun_motes_mm.multimesh = mm
	sun_motes_mm.material_override = mat
	sun_motes_mm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(sun_motes_mm)


# ---------------------------------------------------------------------------
# Frame Loop: Animate Sun-Motes + Deterministic 3-Shot Capture & Telemetry
# ---------------------------------------------------------------------------
func _process(delta: float) -> void:
	_elapsed_time += delta
	if sun_motes_mm and sun_motes_mm.multimesh:
		var mm := sun_motes_mm.multimesh
		for i in range(_mote_base_pos.size()):
			var p := _mote_base_pos[i]
			var ph := _mote_phase[i]
			var offset := Vector3(
				sin(_elapsed_time * 0.65 + ph) * 0.22,
				sin(_elapsed_time * 0.45 + ph * 1.7) * 0.14,
				cos(_elapsed_time * 0.55 + ph * 0.9) * 0.20
			)
			mm.set_instance_transform(i, Transform3D(Basis(), p + offset))

	if not auto_quit:
		return

	var now_usec := Time.get_ticks_usec()
	var dt_ms := float(now_usec - _last_usec) / 1000.0
	_last_usec = now_usec

	_frame_in_shot += 1
	if _frame_in_shot > WARMUP_FRAMES:
		_frame_times_ms.append(dt_ms)

	if _frame_in_shot >= WARMUP_FRAMES + SAMPLE_FRAMES:
		_capture_current_shot()
		_shot_idx += 1
		_frame_in_shot = 0
		_frame_times_ms.clear()
		if _shot_idx < SHOT_NAMES.size():
			_apply_camera_shot(_shot_idx)
		else:
			_write_telemetry_and_quit()


func _capture_current_shot() -> void:
	var shot_name := SHOT_NAMES[_shot_idx]
	var img := get_viewport().get_texture().get_image()
	var out_path := capture_dir.path_join(shot_name + ".png")
	var err := img.save_png(out_path)
	if err != OK:
		push_error("[AnsatzA] Failed to save %s (err=%d)" % [out_path, err])
	else:
		print("[AnsatzA] Saved %s (%dx%d)" % [out_path, img.get_width(), img.get_height()])

	var avg_ms := 0.0
	for ms in _frame_times_ms:
		avg_ms += ms
	avg_ms /= maxf(1.0, float(_frame_times_ms.size()))
	var fps := 1000.0 / maxf(avg_ms, 0.001)
	var vram_mb := float(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)) / (1024.0 * 1024.0)
	var draw_calls := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME)

	_telemetry["shots"][shot_name] = {
		"avg_frame_ms": snappedf(avg_ms, 0.01),
		"fps": snappedf(fps, 0.1),
		"vram_mb": snappedf(vram_mb, 1.0),
		"draw_calls": draw_calls
	}
	print("[AnsatzA] Telemetry %s -> %.1f FPS (%.2f ms) | VRAM %.1f MB | DrawCalls %d" % [shot_name, fps, avg_ms, vram_mb, draw_calls])


func _write_telemetry_and_quit() -> void:
	var t_path := capture_dir.path_join("telemetry.json")
	var f := FileAccess.open(t_path, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(_telemetry, "  "))
		f.close()
	print("[AnsatzA] Capture complete. Telemetry written to %s. Quitting cleanly." % t_path)
	get_tree().quit(0)


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------
func _aligned_basis(up_nrm: Vector3, yaw: float, sc: Vector3) -> Basis:
	var up := up_nrm.lerp(Vector3.UP, 0.55).normalized()
	var fwd := Vector3(sin(yaw), 0.0, cos(yaw))
	var right := up.cross(fwd).normalized()
	fwd = right.cross(up).normalized()
	return Basis(right * sc.x, up * sc.y, fwd * sc.z)


func _spawn_multimesh(node_name: String, mesh: Mesh, mat: Material, xforms: Array[Transform3D], cast_shadows: bool) -> void:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = xforms.size()
	for i in range(xforms.size()):
		mm.set_instance_transform(i, xforms[i])
	var mmi := MultiMeshInstance3D.new()
	mmi.name = node_name
	mmi.multimesh = mm
	mmi.material_override = mat
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadows else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mmi)


func _load_tex(res_path: String) -> Texture2D:
	if _tex_cache.has(res_path):
		return _tex_cache[res_path]
	var tex: Texture2D = null
	if ResourceLoader.exists(res_path):
		tex = load(res_path) as Texture2D
	if tex == null:
		var abs_p := ProjectSettings.globalize_path(res_path)
		if FileAccess.file_exists(abs_p):
			var img := Image.load_from_file(abs_p)
			if img:
				img.generate_mipmaps()
				tex = ImageTexture.create_from_image(img)
	if tex:
		_tex_cache[res_path] = tex
	return tex


func _instantiate_glb(res_path: String) -> Node3D:
	var packed: PackedScene = null
	if _glb_cache.has(res_path):
		packed = _glb_cache[res_path]
	else:
		if ResourceLoader.exists(res_path):
			packed = load(res_path) as PackedScene
		if packed:
			_glb_cache[res_path] = packed
	if packed:
		return packed.instantiate() as Node3D
	return null


func _extract_first_mesh(res_path: String) -> Mesh:
	if _mesh_cache.has(res_path):
		return _mesh_cache[res_path]
	var inst := _instantiate_glb(res_path)
	if inst == null:
		return null
	var found := _find_mesh_recursive(inst)
	inst.free()
	if found:
		_mesh_cache[res_path] = found
	return found


func _find_mesh_recursive(node: Node) -> Mesh:
	if node is MeshInstance3D and (node as MeshInstance3D).mesh != null:
		return (node as MeshInstance3D).mesh
	for c in node.get_children():
		var m := _find_mesh_recursive(c)
		if m:
			return m
	return null


func _place_glb(res_path: String, pos: Vector3, rot_deg: Vector3, sc: Vector3) -> Node3D:
	var inst := _instantiate_glb(res_path)
	if inst == null:
		push_warning("[AnsatzA] Could not instantiate %s" % res_path)
		return null
	inst.position = pos
	inst.rotation_degrees = rot_deg
	inst.scale = sc
	add_child(inst)
	return inst


func _apply_material_recursive(node: Node, mat: Material) -> void:
	if node is MeshInstance3D:
		(node as MeshInstance3D).material_override = mat
	for c in node.get_children():
		_apply_material_recursive(c, mat)


func _apply_material_map(node: Node, mat_map: Dictionary) -> void:
	if node is MeshInstance3D:
		var mi := node as MeshInstance3D
		if mi.mesh:
			for s in range(mi.mesh.get_surface_count()):
				var surf_mat := mi.mesh.surface_get_material(s)
				if surf_mat and mat_map.has(surf_mat.resource_name):
					mi.set_surface_override_material(s, mat_map[surf_mat.resource_name])
	for c in node.get_children():
		_apply_material_map(c, mat_map)


func _set_shadow_casting_recursive(node: Node, mode: GeometryInstance3D.ShadowCastingSetting) -> void:
	if node is GeometryInstance3D:
		(node as GeometryInstance3D).cast_shadow = mode
	for c in node.get_children():
		_set_shadow_casting_recursive(c, mode)
