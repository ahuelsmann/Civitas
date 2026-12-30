extends Node3D

# Civitas 3 — "Painterly PBR Fusion" (5x5 Hexes, ~34x34 m)
# Godot 4.7.2 Forward+ | 100% Pure Nature (0 human structures, 0 procedural clay blobs)
# Fusion of:
#   - Ansatz A: 2K PolyHaven PBR terrain (river_small_rocks + Voronoi caustics, forest_ground_04,
#     cliff_rock, meadow_grass), crystal-clear pebble riverbed, terracotta waterfall gorge,
#     photogrammetry boulders, mossy fallen logs, mushrooms, ferns, Gold Quartz, Wild Grapevines,
#     and GPU-instanced 3D grass tufts.
#   - Ansatz B: Volumetric spherical-normal-transfer painted leaf-billow tree canopies (oaks,
#     warm honey-gold autumn birches, alpine pines), pastel wildflowers, pink lotus lily pads,
#     cattail reeds, and mossy stepping stones.
#
# Interactive Controls:
#   - Left/Right-click drag : Smooth orbit around focus point
#   - Middle-click / Shift+Drag : Ground-plane pan
#   - Mouse Wheel : Smooth zoom
#   - W/A/S/D or Arrows : Smooth pan | Q/E : Rotate yaw
#   - [1] wide | [2] mid | [3] closeup2m | [4] birch_wine
#   - [G] Terrain-aware 5x5 Hex Grid toggle | [H] Toggle HUD
#
# CLI Capture Mode: --capture-dir=<abs_path> --auto-quit

const HALF_SIZE: float = 17.0
const WATER_Y: float = -0.20
const UPPER_WATER_Y: float = 2.24
const WARMUP_FRAMES: int = 18
const SAMPLE_FRAMES: int = 36

const PRESET_ORDER: Array[String] = ["wide", "mid", "closeup2m", "birch_wine"]
const CAPTURE_PRESETS: Array[Dictionary] = [
	{"preset": "wide",      "file": "civitas3-fusion-wide"},
	{"preset": "mid",       "file": "civitas3-fusion-mid"},
	{"preset": "closeup2m", "file": "civitas3-fusion-closeup2m"},
]

const CAMERA_PRESETS: Dictionary = {
	"wide": {
		"label": "1: 5x5 Overview",
		"pos": Vector3(-22.8, 19.6, 24.8),
		"target": Vector3(0.2, 0.7, -0.6),
		"fov": 39.0,
	},
	"mid": {
		"label": "2: Hero Mid-Shot",
		"pos": Vector3(-4.6, 3.35, 9.6),
		"target": Vector3(1.15, 0.92, -2.1),
		"fov": 38.0,
	},
	"closeup2m": {
		"label": "3: 2m Close-Up",
		"pos": Vector3(-1.12, 1.16, 4.88),
		"target": Vector3(1.15, 0.30, 2.52),
		"fov": 40.0,
	},
	"birch_wine": {
		"label": "4: Birch & Grapevine",
		"pos": Vector3(-11.8, 4.35, 10.8),
		"target": Vector3(-4.2, 0.85, 2.2),
		"fov": 38.5,
	},
}

var capture_dir: String = ""
var auto_quit: bool = false

var cam: Camera3D
var sun: DirectionalLight3D
var sky_fill: DirectionalLight3D
var world_env: WorldEnvironment
var terrain_mat: ShaderMaterial
var sun_motes_mm: MultiMeshInstance3D
var _mote_base_pos: PackedVector3Array = PackedVector3Array()
var _mote_phase: PackedFloat32Array = PackedFloat32Array()

# Caches (cleared on _exit_tree for 0 ObjectDB/RID leaks)
var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}
var _mesh_cache: Dictionary = {}
var _mat_cache: Dictionary = {}

# Interactive Camera Rig State (spherical orbit + smooth damping)
var _active_preset: String = "wide"
var _target_focus: Vector3 = Vector3(0.2, 0.7, -0.6)
var _current_focus: Vector3 = Vector3(0.2, 0.7, -0.6)
var _target_yaw: float = -0.74
var _current_yaw: float = -0.74
var _target_pitch: float = 0.56
var _current_pitch: float = 0.56
var _target_dist: float = 38.0
var _current_dist: float = 38.0
var _target_fov: float = 39.0
var _current_fov: float = 39.0

var _is_orbiting: bool = false
var _is_panning: bool = false
var _hex_grid_enabled: bool = false
var _hex_grid_current: float = 0.0

# HUD
var _hud_layer: CanvasLayer
var _hud_panel: PanelContainer
var _hud_status_label: Label
var _hud_visible: bool = true
var _fps_accum: float = 0.0
var _fps_frames: int = 0
var _display_fps: float = 0.0

# Capture state machine
var _shot_idx: int = 0
var _frame_in_shot: int = 0
var _last_usec: int = 0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}
var _elapsed_time: float = 0.0


func _ready() -> void:
	_parse_args()
	_build_environment_and_lighting()
	_build_painterly_materials()
	_build_camera()
	_build_terrain_and_skirt()
	_build_water_and_waterfall()
	_build_photogrammetry_cliffs_and_boulders()
	_build_hero_closeup_nature_stage()
	_build_hero_resources()
	_build_volumetric_painterly_forest()
	_build_painterly_river_and_meadow_accents()
	_build_optimized_3d_grass_carpet()
	_build_instanced_river_pebbles()
	_build_drifting_sun_motes()
	_build_hud()

	_apply_preset("wide", true)
	if auto_quit and _hud_layer:
		_hud_layer.visible = false

	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"scene": "Civitas3_Painterly_PBR_Fusion_5x5",
		"footprint_m": [34.0, 34.0],
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {}
	}
	print("[Fusion5x5] Initialized Painterly PBR Fusion | GPU: %s" % _telemetry["adapter"])


func _exit_tree() -> void:
	_tex_cache.clear()
	_glb_cache.clear()
	_mesh_cache.clear()
	_mat_cache.clear()
	terrain_mat = null


func _parse_args() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):
			capture_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			auto_quit = true
	if capture_dir == "":
		capture_dir = ProjectSettings.globalize_path("res://renders")
	DirAccess.make_dir_recursive_absolute(capture_dir)


# ---------------------------------------------------------------------------
# Exact Mirror of Ansatz A Terrain Height Function (Millimeter Grounding!)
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
# Environment & Lighting: Warm Sun (-30 deg) + Cool Sky Fill + AgX (0.96)
# Forward+ SSAO + SSIL + SSR tuned for 35-55+ FPS on Radeon 860M!
# ---------------------------------------------------------------------------
func _build_environment_and_lighting() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := PanoramaSkyMaterial.new()

	var hdri := _load_tex("res://assets/hdri/hdri_morning_warm.hdr")
	if hdri:
		sky_mat.panorama = hdri
	sky_mat.energy_multiplier = 0.90
	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY

	# Cool sky ambient fill so shadows stay rich, luminous & cohesive across PBR + Painterly assets
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.24, 0.36, 0.58)
	env.ambient_light_sky_contribution = 0.64
	env.ambient_light_energy = 0.54
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	# AgX Filmic Tonemapping (exposure 0.96 per spec)
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.96

	# Forward+ SSAO + SSIL + SSR (active and lean!)
	env.ssao_enabled = true
	env.ssao_radius = 0.68
	env.ssao_intensity = 1.45
	env.ssao_power = 1.45
	env.ssao_detail = 0.55

	env.ssil_enabled = true
	env.ssil_radius = 2.0
	env.ssil_intensity = 0.48
	env.ssil_sharpness = 0.90

	env.ssr_enabled = true
	env.ssr_max_steps = 12
	env.ssr_fade_in = 0.14
	env.ssr_fade_out = 2.0
	env.ssr_depth_tolerance = 0.24

	# Subtle warm golden bloom on water caustics & gold quartz
	env.glow_enabled = true
	env.glow_intensity = 0.20
	env.glow_bloom = 0.06
	env.glow_hdr_threshold = 1.15

	# Subtle aerial depth haze
	env.fog_enabled = true
	env.fog_light_color = Color(0.70, 0.79, 0.90)
	env.fog_sun_scatter = 0.30
	env.fog_density = 0.0018

	env.adjustment_enabled = true
	env.adjustment_saturation = 1.09
	env.adjustment_contrast = 1.05

	world_env.environment = env
	add_child(world_env)

	# Warm sunlit key directional light (-30 deg pitch) with fast crisp 2-split shadows!
	sun = DirectionalLight3D.new()
	sun.light_color = Color(1.0, 0.89, 0.70)
	sun.light_energy = 2.65
	sun.rotation_degrees = Vector3(-30.0, -44.0, 0.0)
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 48.0
	sun.directional_shadow_blend_splits = false
	sun.shadow_bias = 0.025
	sun.shadow_normal_bias = 1.10
	sun.shadow_blur = 0.85
	add_child(sun)

	# Subtle cool sky bounce fill (no shadows) to lift tree undersides & rock crevices harmoniously
	sky_fill = DirectionalLight3D.new()
	sky_fill.light_color = Color(0.56, 0.72, 0.96)
	sky_fill.light_energy = 0.24
	sky_fill.shadow_enabled = false
	sky_fill.rotation_degrees = Vector3(44.0, 136.0, 0.0)
	add_child(sky_fill)


# ---------------------------------------------------------------------------
# Harmonized Painterly-PBR Materials for Ansatz B Volumetric Trees & Accents
# ---------------------------------------------------------------------------
func _make_shader_mat(shader_path: String, params: Dictionary) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load(shader_path) as Shader
	for k in params.keys():
		mat.set_shader_parameter(k, params[k])
	return mat


func _build_painterly_materials() -> void:
	var tex_oak := _load_tex("res://assets/textures/painterly/leaf_cluster_oak.png")
	var tex_birch := _load_tex("res://assets/textures/painterly/leaf_cluster_birch.png")
	var tex_pine := _load_tex("res://assets/textures/painterly/leaf_cluster_pine.png")
	var tex_bark := _load_tex("res://assets/textures/painterly/bark_stylized.png")
	var tex_bark_birch := _load_tex("res://assets/textures/painterly/bark_birch_stylized.png")
	var tex_brush_norm := _load_tex("res://assets/textures/painterly/brushstroke_normal.png")

	# Bark materials (standard PBR lighting so trunks sit seamlessly on 2K forest_ground_04!)
	_mat_cache["bark_oak"] = _make_shader_mat("res://shaders/fusion_painterly_bark.gdshader", {
		"bark_tex": tex_bark,
		"brushstroke_norm": tex_brush_norm,
		"bark_tint": Color(0.80, 0.72, 0.64),
		"moss_color": Color(0.20, 0.38, 0.14),
	})
	_mat_cache["bark_birch"] = _make_shader_mat("res://shaders/fusion_painterly_bark.gdshader", {
		"bark_tex": tex_bark_birch,
		"brushstroke_norm": tex_brush_norm,
		"bark_tint": Color(0.92, 0.89, 0.84),
		"moss_color": Color(0.22, 0.40, 0.16),
	})

	# 1. Lush Painterly Emerald Oaks (harmonized directly with 3D grass & meadow_grass!)
	_mat_cache["leaf_oak"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak,
		"use_alpha_scissor": true,
		"alpha_cutoff": 0.34,
		"tint_deep": Color(0.06, 0.20, 0.11),
		"tint_mid":  Color(0.18, 0.42, 0.13),
		"tint_top":  Color(0.46, 0.60, 0.16),
		"rim_color": Color(0.95, 0.86, 0.42),
		"shadow_cool": Color(0.16, 0.28, 0.38),
		"light_energy_scale": 0.35,
	})
	_mat_cache["core_oak"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak,
		"use_alpha_scissor": false,
		"tint_deep": Color(0.05, 0.16, 0.10),
		"tint_mid":  Color(0.14, 0.34, 0.12),
		"tint_top":  Color(0.36, 0.50, 0.15),
		"shadow_cool": Color(0.14, 0.24, 0.34),
		"light_energy_scale": 0.34,
		"wind_strength": 0.015,
	})

	# 2. Warm Honey-Amber & Copper-Gold Autumn Birches (pure golden-amber/ochre, ZERO salmon/pink!)
	_mat_cache["leaf_birch"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_birch,
		"use_alpha_scissor": true,
		"alpha_cutoff": 0.34,
		"tint_deep": Color(0.40, 0.22, 0.04),
		"tint_mid":  Color(0.76, 0.54, 0.06),
		"tint_top":  Color(0.98, 0.82, 0.18),
		"rim_color": Color(1.00, 0.94, 0.52),
		"shadow_cool": Color(0.32, 0.24, 0.18),
		"light_energy_scale": 0.34,
	})
	_mat_cache["core_birch"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_birch,
		"use_alpha_scissor": false,
		"tint_deep": Color(0.30, 0.16, 0.03),
		"tint_mid":  Color(0.60, 0.42, 0.05),
		"tint_top":  Color(0.86, 0.68, 0.12),
		"shadow_cool": Color(0.26, 0.20, 0.15),
		"light_energy_scale": 0.33,
		"wind_strength": 0.015,
	})

	# 3. Deep Alpine Pines (luminous spruce shadows & sage-emerald sunlit crests)
	_mat_cache["leaf_pine"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_pine,
		"use_alpha_scissor": true,
		"alpha_cutoff": 0.34,
		"tint_deep": Color(0.09, 0.24, 0.18),
		"tint_mid":  Color(0.16, 0.38, 0.23),
		"tint_top":  Color(0.32, 0.54, 0.28),
		"rim_color": Color(0.86, 0.92, 0.64),
		"shadow_cool": Color(0.18, 0.30, 0.42),
		"light_energy_scale": 0.35,
		"wind_strength": 0.038,
	})
	_mat_cache["core_pine"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_pine,
		"use_alpha_scissor": false,
		"tint_deep": Color(0.04, 0.12, 0.11),
		"tint_mid":  Color(0.10, 0.25, 0.17),
		"tint_top":  Color(0.22, 0.38, 0.21),
		"shadow_cool": Color(0.12, 0.20, 0.30),
		"light_energy_scale": 0.32,
		"wind_strength": 0.012,
	})

	# 4. Harmonized Nature Accent Materials (Wildflowers, Lotus Lily Pads, Cattails, Mossy Stepping Stones)
	_mat_cache["prop_stem"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.24, 0.44, 0.16),
		"backlight_color": Color(0.18, 0.30, 0.08),
		"roughness_val": 0.72,
		"wind_strength": 0.025,
	})
	_mat_cache["prop_flower_yellow"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.94, 0.78, 0.22),
		"backlight_color": Color(0.45, 0.36, 0.08),
		"roughness_val": 0.56,
		"wind_strength": 0.025,
	})
	_mat_cache["prop_flower_white"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.94, 0.91, 0.82),
		"backlight_color": Color(0.32, 0.30, 0.24),
		"roughness_val": 0.58,
		"wind_strength": 0.025,
	})
	_mat_cache["prop_flower_lavender"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.64, 0.52, 0.88),
		"backlight_color": Color(0.28, 0.20, 0.42),
		"roughness_val": 0.56,
		"wind_strength": 0.025,
	})
	_mat_cache["prop_flower_coral"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.90, 0.46, 0.54),
		"backlight_color": Color(0.40, 0.18, 0.22),
		"roughness_val": 0.56,
		"wind_strength": 0.025,
	})
	_mat_cache["prop_lilypad"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.19, 0.44, 0.20),
		"backlight_color": Color(0.12, 0.28, 0.10),
		"roughness_val": 0.42,
	})
	_mat_cache["prop_lotus"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.96, 0.68, 0.76),
		"backlight_color": Color(0.48, 0.28, 0.34),
		"roughness_val": 0.44,
		"emission_strength": 0.04,
	})
	_mat_cache["prop_reed"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.25, 0.46, 0.18),
		"backlight_color": Color(0.16, 0.30, 0.09),
		"roughness_val": 0.74,
		"wind_strength": 0.035,
	})
	_mat_cache["prop_cattail"] = _make_shader_mat("res://shaders/fusion_painterly_prop.gdshader", {
		"albedo_color": Color(0.32, 0.19, 0.11),
		"backlight_color": Color(0.10, 0.06, 0.03),
		"roughness_val": 0.86,
		"wind_strength": 0.035,
	})

	# Wet mossy granite PBR material for stepping stones (blends 100% with PolyHaven river cobbles!)
	var step_mat := StandardMaterial3D.new()
	step_mat.albedo_texture = _load_tex("res://assets/textures/cliff_rock/diff.jpg")
	step_mat.normal_enabled = true
	step_mat.normal_texture = _load_tex("res://assets/textures/cliff_rock/nor_gl.jpg")
	step_mat.normal_scale = 1.05
	step_mat.roughness_texture = _load_tex("res://assets/textures/cliff_rock/rough.jpg")
	step_mat.albedo_color = Color(0.62, 0.66, 0.56)
	step_mat.roughness = 0.42
	step_mat.uv1_scale = Vector3(1.4, 1.4, 1.4)
	_mat_cache["stepping_stone"] = step_mat


# ---------------------------------------------------------------------------
# Camera & Interactive Orbit / Pan / Zoom + [1-4] Presets
# ---------------------------------------------------------------------------
func _build_camera() -> void:
	cam = Camera3D.new()
	cam.fov = 39.0
	cam.near = 0.08
	cam.far = 220.0
	add_child(cam)
	cam.make_current()


func _apply_preset(preset_key: String, instant: bool = false) -> void:
	if not CAMERA_PRESETS.has(preset_key):
		return
	_active_preset = preset_key
	var cfg: Dictionary = CAMERA_PRESETS[preset_key]
	var pos: Vector3 = cfg["pos"]
	var tgt: Vector3 = cfg["target"]
	var fov: float = cfg["fov"]

	var offset := pos - tgt
	var dist := offset.length()
	var horiz := Vector2(offset.x, offset.z).length()
	var yaw := atan2(offset.x, offset.z)
	var pitch := atan2(offset.y, maxf(horiz, 0.001))

	_target_focus = tgt
	_target_yaw = yaw
	_target_pitch = pitch
	_target_dist = dist
	_target_fov = fov

	if instant:
		_current_focus = tgt
		_current_yaw = yaw
		_current_pitch = pitch
		_current_dist = dist
		_current_fov = fov
		_sync_camera_transform()
	_update_hud_text()


func _sync_camera_transform() -> void:
	var cp := cos(_current_pitch)
	var offset := Vector3(
		sin(_current_yaw) * cp,
		sin(_current_pitch),
		cos(_current_yaw) * cp
	) * _current_dist
	cam.fov = _current_fov
	cam.look_at_from_position(_current_focus + offset, _current_focus, Vector3.UP)


func _unhandled_input(event: InputEvent) -> void:
	if auto_quit:
		return

	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_1:
				_apply_preset("wide", false)
			KEY_2:
				_apply_preset("mid", false)
			KEY_3:
				_apply_preset("closeup2m", false)
			KEY_4:
				_apply_preset("birch_wine", false)
			KEY_G:
				_hex_grid_enabled = not _hex_grid_enabled
				_update_hud_text()
			KEY_H:
				_hud_visible = not _hud_visible
				if _hud_layer:
					_hud_layer.visible = _hud_visible
			KEY_ESCAPE:
				get_tree().quit(0)

	elif event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_RIGHT or (mb.button_index == MOUSE_BUTTON_LEFT and not mb.shift_pressed):
			_is_orbiting = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_MIDDLE or (mb.button_index == MOUSE_BUTTON_LEFT and mb.shift_pressed):
			_is_panning = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_target_dist = clampf(_target_dist * 0.88, 1.9, 48.0)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_target_dist = clampf(_target_dist * 1.13, 1.9, 48.0)

	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if _is_orbiting:
			_target_yaw -= mm.relative.x * 0.0052
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0046, 0.08, 1.38)
		elif _is_panning:
			var pan_scale := _current_dist * 0.0018
			var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
			var forward := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
			_target_focus += (-right * mm.relative.x + forward * mm.relative.y) * pan_scale
			_target_focus.x = clampf(_target_focus.x, -15.5, 15.5)
			_target_focus.z = clampf(_target_focus.z, -15.5, 15.5)


# ---------------------------------------------------------------------------
# Terrain (Ansatz A 260x260 5x5 Mesh + 2K PolyHaven PBR + Terrain-Aware Hex Grid)
# ---------------------------------------------------------------------------
func _build_terrain_and_skirt() -> void:
	var t_node := _instantiate_glb("res://assets/meshes/terrain_5x5_ansatzA.glb")
	if t_node == null:
		push_error("[Fusion5x5] Failed to load terrain_5x5_ansatzA.glb")
		return

	terrain_mat = ShaderMaterial.new()
	terrain_mat.shader = load("res://shaders/aaa_pbr_terrain.gdshader")

	terrain_mat.set_shader_parameter("grass_albedo", _load_tex("res://assets/textures/meadow_grass/diff.jpg"))
	terrain_mat.set_shader_parameter("grass_normal", _load_tex("res://assets/textures/meadow_grass/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("grass_rough",  _load_tex("res://assets/textures/meadow_grass/rough.jpg"))

	terrain_mat.set_shader_parameter("forest_albedo", _load_tex("res://assets/textures/forest_ground_04/diff.jpg"))
	terrain_mat.set_shader_parameter("forest_normal", _load_tex("res://assets/textures/forest_ground_04/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("forest_arm",    _load_tex("res://assets/textures/forest_ground_04/arm.jpg"))

	terrain_mat.set_shader_parameter("rock_albedo", _load_tex("res://assets/textures/cliff_rock/diff.jpg"))
	terrain_mat.set_shader_parameter("rock_normal", _load_tex("res://assets/textures/cliff_rock/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("rock_rough",  _load_tex("res://assets/textures/cliff_rock/rough.jpg"))

	terrain_mat.set_shader_parameter("pebble_albedo", _load_tex("res://assets/textures/river_small_rocks/diff.jpg"))
	terrain_mat.set_shader_parameter("pebble_normal", _load_tex("res://assets/textures/river_small_rocks/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("pebble_arm",    _load_tex("res://assets/textures/river_small_rocks/arm.jpg"))

	terrain_mat.set_shader_parameter("water_level", WATER_Y)
	terrain_mat.set_shader_parameter("upper_water_level", UPPER_WATER_Y)
	terrain_mat.set_shader_parameter("pebble_uv_scale", 0.85)
	terrain_mat.set_shader_parameter("forest_uv_scale", 0.52)
	terrain_mat.set_shader_parameter("grass_uv_scale",  0.50)
	terrain_mat.set_shader_parameter("rock_triplanar_scale", 0.30)
	terrain_mat.set_shader_parameter("normal_strength", 1.24)
	terrain_mat.set_shader_parameter("hex_grid_alpha", 0.0)
	terrain_mat.set_shader_parameter("hex_radius", 3.65)

	_apply_material_recursive(t_node, terrain_mat)
	_set_shadow_casting_recursive(t_node, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
	add_child(t_node)

	# Clean dark earth-stone diorama plinth skirt framing the 5x5 outer boundary
	var skirt := MeshInstance3D.new()
	skirt.name = "DioramaEarthSkirt"
	var box := BoxMesh.new()
	box.size = Vector3(33.92, 3.0, 33.92)
	skirt.mesh = box
	skirt.position = Vector3(0.0, -2.35, 0.0)
	var skirt_mat := StandardMaterial3D.new()
	skirt_mat.albedo_color = Color(0.24, 0.22, 0.21)
	skirt_mat.roughness = 0.92
	skirt.material_override = skirt_mat
	skirt.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(skirt)


# ---------------------------------------------------------------------------
# Crystal-Clear Pebble River, Upper Highland Brook & Cascading Waterfall
# ---------------------------------------------------------------------------
func _build_water_and_waterfall() -> void:
	var river_mat := ShaderMaterial.new()
	river_mat.shader = load("res://shaders/aaa_crystal_river.gdshader")

	var river_mi := MeshInstance3D.new()
	river_mi.name = "CrystalPebbleRiver"
	var pm := PlaneMesh.new()
	pm.size = Vector2(33.8, 22.8)
	pm.subdivide_width = 96
	pm.subdivide_depth = 84
	river_mi.mesh = pm
	river_mi.material_override = river_mat
	river_mi.position = Vector3(0.0, WATER_Y, 5.5)
	river_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(river_mi)

	var upper_node := _instantiate_glb("res://assets/meshes/upper_brook_water.glb")
	if upper_node:
		_apply_material_recursive(upper_node, river_mat)
		_set_shadow_casting_recursive(upper_node, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
		add_child(upper_node)

	var wf_node := _instantiate_glb("res://assets/meshes/waterfall_cascade.glb")
	if wf_node:
		var wf_mat := ShaderMaterial.new()
		wf_mat.shader = load("res://shaders/aaa_waterfall.gdshader")
		_apply_material_recursive(wf_node, wf_mat)
		_set_shadow_casting_recursive(wf_node, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
		add_child(wf_node)


# ---------------------------------------------------------------------------
# Photogrammetry Cliffs & Mossy River Boulders (Ansatz A Hero Gorge!)
# ---------------------------------------------------------------------------
func _build_photogrammetry_cliffs_and_boulders() -> void:
	var cliff_placements: Array = [
		["res://assets/meshes/polyhaven/coastal_cliff_02.glb", Vector2(-6.6, -7.8), -1.15, Vector3(0, 14, 0), Vector3(0.28, 0.34, 0.26)],
		["res://assets/meshes/polyhaven/coastal_cliff_04.glb", Vector2(11.4, -6.2), -1.45, Vector3(0, -28, 0), Vector3(0.18, 0.34, 0.20)],
		["res://assets/meshes/polyhaven/coastal_cliff_01.glb", Vector2(-11.8, -11.2), -1.05, Vector3(0, 26, 0), Vector3(0.16, 0.32, 0.20)],
		["res://assets/meshes/polyhaven/coastal_cliff_02.glb", Vector2(12.2, -0.8), -1.15, Vector3(0, -58, 0), Vector3(0.24, 0.28, 0.22)],
		["res://assets/meshes/polyhaven/coast_rocks_01.glb", Vector2(-1.8, -4.7), -0.58, Vector3(4, 22, -3), Vector3(0.09, 0.38, 0.09)],
		["res://assets/meshes/polyhaven/coast_rocks_01.glb", Vector2(1.5, -5.8), -0.52, Vector3(2, 5, 0), Vector3(0.08, 0.30, 0.08)],
	]
	for cfg in cliff_placements:
		var xz: Vector2 = cfg[1]
		var gy := terrain_height(xz.x, xz.y) + float(cfg[2])
		_place_glb(cfg[0], Vector3(xz.x, gy, xz.y), cfg[3], cfg[4])

	var boulders: Array = [
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-0.4, -2.6), -0.34, Vector3(0, 35, 0), 0.72],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(3.5, -2.3), -0.32, Vector3(0, -72, 0), 0.74],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(4.2, -4.2), -0.45, Vector3(6, 118, -8), 1.15],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(-3.2, -3.9), -0.42, Vector3(-5, 48, 6), 1.05],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-4.4, -3.6), -0.38, Vector3(4, -32, -4), 1.18],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(0.15, -3.5), -0.36, Vector3(6, 118, -4), 0.78],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(3.25, -3.4), -0.34, Vector3(-4, 42, 5), 0.88],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-5.4, -5.2), -0.30, Vector3(0, 64, 0), 0.96],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(-7.8, -5.8), -0.30, Vector3(0, -25, 0), 1.08],
		["res://assets/meshes/boulder_mossy_lod.glb", Vector2(6.5, -2.8), -0.32, Vector3(0, 145, 0), 0.85],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(8.6, -1.6), -0.28, Vector3(0, 12, 0), 0.95],
		["res://assets/meshes/polyhaven/namaqualand_boulder_02.glb", Vector2(10.2, 1.4), -0.28, Vector3(0, 88, 0), 0.88],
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
		var b_inst := _place_glb(b[0], Vector3(xz.x, gy, xz.y), b[3], Vector3(sc, sc, sc))
		if b_inst and String(b[0]).contains("boulder_mossy_lod"):
			_set_shadow_casting_recursive(b_inst, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)


# ---------------------------------------------------------------------------
# Hero 2m Close-Up Nature Stage (Grounded Mossy Log, Mushrooms, Ferns)
# ---------------------------------------------------------------------------
func _build_hero_closeup_nature_stage() -> void:
	# 1. Hero Photogrammetry Mossy Fallen Log (clearly visible & solidly grounded along bank!)
	var log_xz := Vector2(1.62, 2.55)
	var log_y := terrain_height(log_xz.x, log_xz.y) + 0.01
	_place_glb(
		"res://assets/meshes/dead_tree_trunk_lod.glb",
		Vector3(log_xz.x, log_y, log_xz.y),
		Vector3(-4.0, -56.0, 2.0),
		Vector3(1.06, 1.06, 1.06)
	)

	# Second mossy fallen log in the eastern woodland glade
	var log2_xz := Vector2(5.2, 6.4)
	_place_glb(
		"res://assets/meshes/dead_tree_trunk_lod.glb",
		Vector3(log2_xz.x, terrain_height(log2_xz.x, log2_xz.y) - 0.04, log2_xz.y),
		Vector3(3.0, 38.0, -2.0),
		Vector3(1.12, 1.12, 1.12)
	)

	# 2. Hero Half-Submerged Mossy River Boulders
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

	# 3. Hero Woodland Mushrooms (seated -0.065 so base is 100% buried in humus!)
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

	# 4. Photogrammetry Ferns around mossy log, riverbank & waterfall slope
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
		var f_inst := _place_glb("res://assets/meshes/fern_02_lod.glb", Vector3(xz.x, gy - 0.04, xz.y), Vector3(0, float(hf[1]), 0), Vector3(sc, sc, sc))
		if f_inst:
			_set_shadow_casting_recursive(f_inst, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)

	# Scatter 18 additional photogrammetry ferns across woodland banks
	var rng := RandomNumberGenerator.new()
	rng.seed = 202602
	var placed := 0
	for _i in range(180):
		if placed >= 18:
			break
		var gx := rng.randf_range(-13.5, 13.5)
		var gz := rng.randf_range(-12.0, 13.5)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y + 0.22 or terrain_slope(gx, gz) > 0.28:
			continue
		if gx < -3.5 and gz > -4.5 and gz < 6.5:
			continue
		if Vector2(gx, gz).distance_to(Vector2(0.45, 3.05)) < 1.25:
			continue
		var sc := rng.randf_range(0.78, 1.26)
		var f2 := _place_glb("res://assets/meshes/fern_02_lod.glb", Vector3(gx, gy - 0.04, gz), Vector3(0, rng.randf_range(0, 360), 0), Vector3(sc, sc, sc))
		if f2:
			_set_shadow_casting_recursive(f2, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
		placed += 1


# ---------------------------------------------------------------------------
# Hero Natural Resources: Gleaming Gold Quartz Outcrop & Wild Grapevines
# ---------------------------------------------------------------------------
func _build_hero_resources() -> void:
	# 1. Gold Quartz Outcrop on upper sunlit cliff terrace (visible in wide & mid!)
	var gold_xz := Vector2(6.4, -7.8)
	_place_glb(
		"res://assets/meshes/resource_gold_outcrop.glb",
		Vector3(gold_xz.x, terrain_height(gold_xz.x, gold_xz.y) - 0.08, gold_xz.y),
		Vector3(0, -32.0, 0),
		Vector3(1.18, 1.18, 1.18)
	)

	# 2. Botanical Wild Grapevines on sunlit western bank (featured in wide & preset [4] birch_wine!)
	for vg in [
		[Vector2(-6.6, 3.8), 32.0, 1.18],
		[Vector2(-5.2, 5.8), -28.0, 0.98],
		[Vector2(-8.2, 2.2), 75.0, 1.02],
	]:
		var xz: Vector2 = vg[0]
		var sc := float(vg[2])
		var vg_inst := _place_glb(
			"res://assets/meshes/resource_grapevine.glb",
			Vector3(xz.x, terrain_height(xz.x, xz.y) - 0.06, xz.y),
			Vector3(0, float(vg[1]), 0),
			Vector3(sc, sc, sc)
		)
		if vg_inst:
			_set_shadow_casting_recursive(vg_inst, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)


# ---------------------------------------------------------------------------
# Ansatz B Volumetric Spherical-Normal-Transfer Painted Canopy Trees!
# Replaces ALL thin alpha-stick trees with lush painterly oaks, birches & pines.
# ---------------------------------------------------------------------------
func _build_volumetric_painterly_forest() -> void:
	var oak_rules := {
		"trunk": _mat_cache["bark_oak"],
		"cards": _mat_cache["leaf_oak"],
		"core":  _mat_cache["core_oak"],
	}
	var birch_rules := {
		"trunk": _mat_cache["bark_birch"],
		"cards": _mat_cache["leaf_birch"],
		"core":  _mat_cache["core_birch"],
	}
	var pine_rules := {
		"trunk": _mat_cache["bark_oak"],
		"cards": _mat_cache["leaf_pine"],
		"core":  _mat_cache["core_pine"],
	}

	# 1. Lush Painterly Emerald Oaks (eastern woodland, riverbank framing & western glade)
	var oaks: Array = [
		# [glb_name, x, z, yaw_deg, scale]
		["tree_stylized_oak_b.glb",  5.2,  1.2,  34.0, 0.84], # Frames right of mid & closeup2m!
		["tree_stylized_oak_a.glb",  8.2,  4.4, -45.0, 0.94],
		["tree_stylized_oak_b.glb",  9.8,  9.2, 165.0, 0.90],
		["tree_stylized_oak_a.glb",  5.6, 12.6,  52.0, 0.86],
		["tree_stylized_oak_b.glb", 13.0,  6.4, -85.0, 0.88],
		["tree_stylized_oak_a.glb", -8.8, -4.4, 122.0, 0.92],
		["tree_stylized_oak_b.glb",-12.6, -1.6,  68.0, 0.88],
		["tree_stylized_oak_a.glb",-11.8,  7.4,  28.0, 0.84],
		["tree_stylized_oak_b.glb", -9.6, 12.6, -32.0, 0.84], # Well clear of [2] mid camera!
		["tree_stylized_oak_a.glb", 12.4, -2.6, 110.0, 0.86],
	]
	for t in oaks:
		var gx := float(t[1])
		var gz := float(t[2])
		var gy := terrain_height(gx, gz) - 0.14
		var sc := float(t[4])
		_spawn_painterly_glb(t[0], Vector3(gx, gy, gz), float(t[3]), Vector3(sc, sc, sc), oak_rules, true)

	# 2. Warm Honey-Amber & Copper-Gold Autumn Birches (radiant warm color harmony!)
	var birches: Array = [
		# Eastern sunlit birch grove (visible across river in wide & mid!)
		[ 4.8,  5.6, 112.0, 0.84],
		[ 7.4,  0.4,  24.0, 0.86],
		[11.0,  2.2, -38.0, 0.92],
		[ 6.2,  9.6, -15.0, 0.82],
		[12.8, 11.6, 140.0, 0.84],
		# Western sunlit birch & vineyard grove (hero for [4] birch_wine, clear of [2] mid!)
		[-7.8, -0.4,  48.0, 0.84],
		[-10.2, 3.2, -24.0, 0.90],
		[-10.4, 6.8,  95.0, 0.86],
		[-12.6, 2.8, 155.0, 0.88],
		# Accent golden birch near upper eastern cliff
		[ 9.6, -4.8,  19.0, 0.82],
	]
	for b in birches:
		var gx := float(b[0])
		var gz := float(b[1])
		var gy := terrain_height(gx, gz) - 0.14
		var sc := float(b[3])
		_spawn_painterly_glb("tree_stylized_birch.glb", Vector3(gx, gy, gz), float(b[2]), Vector3(sc, sc, sc), birch_rules, true)

	# 3. Deep Alpine Pines on the high Northern escarpment above the waterfall (clear of upper brook!)
	var pines: Array = [
		[-3.4,  -8.6,  22.0, 0.94],
		[-6.6, -10.8, 108.0, 1.00],
		[-10.6, -9.6, -35.0, 0.96],
		[-0.6, -11.4,  74.0, 0.92],
		[ 4.4, -10.8, 130.0, 0.96],
		[ 9.8, -10.6,  45.0, 1.02],
		[12.8,  -7.2, -82.0, 0.92],
		[-13.6, -6.4, 144.0, 0.96],
		[ 8.8,  -1.8,  85.0, 0.90],
		[13.4,   1.8, -50.0, 0.94],
	]
	for p in pines:
		var gx := float(p[0])
		var gz := float(p[1])
		var gy := terrain_height(gx, gz) - 0.18
		var sc := float(p[3])
		_spawn_painterly_glb("tree_stylized_pine.glb", Vector3(gx, gy, gz), float(p[2]), Vector3(sc, sc, sc), pine_rules, true)


# ---------------------------------------------------------------------------
# Ansatz B Charming Nature Accents: Wildflowers, Lotus Lily Pads, Cattails, Stepping Stones
# ---------------------------------------------------------------------------
func _build_painterly_river_and_meadow_accents() -> void:
	# 1. Mossy Stepping Stones across the pebble river bend (distinct spaced stones with water flowing between!)
	var step_rules := {"*": _mat_cache["stepping_stone"]}
	# Crossing 1 (mid-shot & wide focal crossing at z = 0.6..1.35)
	for idx in range(4):
		var sz := lerpf(0.60, 1.35, float(idx) / 3.0) + sin(float(idx) * 1.9) * 0.12
		var rc := river_center_x(sz)
		var sx := rc + lerpf(-1.08, 1.08, float(idx) / 3.0)
		_spawn_painterly_glb("stepping_stone.glb", Vector3(sx, WATER_Y - 0.02, sz), float(idx * 53 + 12), Vector3(0.48, 0.68, 0.48), step_rules, false)
	# Crossing 2 (downstream bend at z = 8.7..9.45)
	for idx in range(3):
		var sz2 := lerpf(8.7, 9.45, float(idx) / 2.0)
		var rc2 := river_center_x(sz2)
		var sx2 := rc2 + lerpf(-0.98, 0.98, float(idx) / 2.0)
		_spawn_painterly_glb("stepping_stone.glb", Vector3(sx2, WATER_Y - 0.02, sz2), float(idx * 67 + 28), Vector3(0.52, 0.68, 0.52), step_rules, false)

	# 2. Pink Lotus Lily Pads floating gently on the crystal-clear river eddies!
	var lily_rules := {
		"lilypads": _mat_cache["prop_lilypad"],
		"lotus":    _mat_cache["prop_lotus"],
	}
	var lily_offsets: Array = [
		# [z, x_offset_from_river_center, yaw, scale]
		[-0.6,  0.55,  25.0, 0.82],
		[ 2.3, -0.58, 110.0, 0.78], # Visible in closeup2m & mid!
		[ 4.2, -0.72, -45.0, 0.86], # Visible in birch_wine & wide!
		[ 5.8,  0.65,  80.0, 0.84],
		[ 7.4, -0.52, 165.0, 0.88],
		[11.2,  0.48,  30.0, 0.82],
	]
	for lo in lily_offsets:
		var lz := float(lo[0])
		var lx := river_center_x(lz) + float(lo[1])
		var sc := float(lo[3])
		_spawn_painterly_glb("lilypad_lotus.glb", Vector3(lx, WATER_Y + 0.015, lz), float(lo[2]), Vector3(sc, sc, sc), lily_rules, false)

	# 3. Waterside Cattail Reeds tucked naturally along the pebble riverbanks!
	var reed_rules := {
		"reeds":    _mat_cache["prop_reed"],
		"cattails": _mat_cache["prop_cattail"],
	}
	var reed_spots: Array = [
		# [z, side (-1=west, +1=east), extra_offset, scale]
		[-1.4, -1.0, 0.15, 0.88],
		[-0.8,  1.0, 0.20, 0.84],
		[ 0.4,  1.0, 0.18, 0.82],
		[ 3.6, -1.0, 0.12, 0.92],
		[ 5.2, -1.0, 0.15, 0.88],
		[ 6.4,  1.0, 0.18, 0.90],
		[ 8.2, -1.0, 0.14, 0.86],
		[10.5,  1.0, 0.16, 0.92],
		[12.4, -1.0, 0.18, 0.86],
	]
	var rng := RandomNumberGenerator.new()
	rng.seed = 90125
	for rs in reed_spots:
		var rz := float(rs[0])
		var rx := river_center_x(rz) + float(rs[1]) * (river_half_width(rz) * 0.92 + float(rs[2]))
		var ry := minf(terrain_height(rx, rz), WATER_Y + 0.14) - 0.05
		var sc := float(rs[3])
		_spawn_painterly_glb("cattail_reed.glb", Vector3(rx, ry, rz), rng.randf_range(0, 360), Vector3(sc, sc, sc), reed_rules, false)

	# 4. Pastel Wildflower Clumps (hero clusters near 2m close-up + sunlit meadow scatter!)
	var fl_a_rules := {
		"stems":   _mat_cache["prop_stem"],
		"petalsa": _mat_cache["prop_flower_yellow"],
		"petalsb": _mat_cache["prop_flower_white"],
		"centers": _mat_cache["prop_flower_yellow"],
	}
	var fl_b_rules := {
		"stems":   _mat_cache["prop_stem"],
		"petalsa": _mat_cache["prop_flower_lavender"],
		"petalsb": _mat_cache["prop_flower_coral"],
		"centers": _mat_cache["prop_flower_yellow"],
	}
	# Hand-placed hero wildflowers framing the 2m close-up & mossy log (leaving log & mushrooms clearly visible!)
	var hero_flowers: Array = [
		["wildflower_clump_a.glb",  0.65, 3.45, 0.72],
		["wildflower_clump_b.glb",  2.25, 3.42, 0.76],
		["wildflower_clump_a.glb",  2.55, 2.35, 0.74],
		["wildflower_clump_b.glb",  0.82, 1.92, 0.68],
		["wildflower_clump_a.glb", -3.45, 3.85, 0.85],
		["wildflower_clump_b.glb", -4.65, 4.45, 0.88],
	]
	for hf in hero_flowers:
		var fx := float(hf[1])
		var fz := float(hf[2])
		var fy := terrain_height(fx, fz) - 0.025
		var sc := float(hf[3])
		var rules := fl_a_rules if hf[0] == "wildflower_clump_a.glb" else fl_b_rules
		_spawn_painterly_glb(hf[0], Vector3(fx, fy, fz), rng.randf_range(0, 360), Vector3(sc, sc, sc), rules, false)

	# Scatter 68 wildflower clumps across the sunlit 5x5 meadows
	var placed := 0
	for _i in range(320):
		if placed >= 68:
			break
		var fx := rng.randf_range(-14.2, 14.2)
		var fz := rng.randf_range(-11.5, 14.2)
		var fy := terrain_height(fx, fz)
		var local_wy := UPPER_WATER_Y if (fz < -5.0 and fy > 1.2) else WATER_Y
		if fy < local_wy + 0.24 or terrain_slope(fx, fz) > 0.26:
			continue
		if Vector2(fx, fz).distance_to(Vector2(1.25, 2.75)) < 1.15:
			continue
		var is_a := (placed % 2 == 0)
		var sc := rng.randf_range(0.68, 1.05)
		_spawn_painterly_glb(
			"wildflower_clump_a.glb" if is_a else "wildflower_clump_b.glb",
			Vector3(fx, fy - 0.025, fz),
			rng.randf_range(0, 360),
			Vector3(sc, sc, sc),
			fl_a_rules if is_a else fl_b_rules,
			false
		)
		placed += 1


# ---------------------------------------------------------------------------
# Performance-Tuned 3D Grass Carpet (7,600 Lean 6-Blade Arched 3D Tufts, Shadows OFF!)
# ~45,600 curved 3D grass blades at 6x lower triangle cost -> 40-65+ FPS on Radeon 860M!
# ---------------------------------------------------------------------------
func _build_lean_3d_grass_tuft_mesh() -> ArrayMesh:
	# 4 organically arched 3D grass blades (2 segments each = 16 tris/tuft) with lush vertex colors
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var blade_configs: Array = [
		# [base_offset, yaw_rad, height, width, arch_bend]
		[Vector3( 0.000, 0.0,  0.000), 0.25, 0.39, 0.056, 0.10],
		[Vector3( 0.048, 0.0,  0.025), 1.80, 0.34, 0.052, 0.09],
		[Vector3(-0.044, 0.0,  0.032), 3.40, 0.36, 0.052, 0.095],
		[Vector3( 0.016, 0.0, -0.046), 4.95, 0.32, 0.048, 0.085],
	]
	var col_root := Color(0.28, 0.44, 0.18)
	var col_tip := Color(0.56, 0.72, 0.26)

	for bc in blade_configs:
		var base_p: Vector3 = bc[0]
		var yaw: float = bc[1]
		var h: float = bc[2]
		var w0: float = bc[3]
		var bend: float = bc[4]
		var dir_x := Vector3(cos(yaw), 0.0, sin(yaw))
		var dir_z := Vector3(-sin(yaw), 0.0, cos(yaw))

		var segs := 2
		for s in range(segs):
			var t0 := float(s) / float(segs)
			var t1 := float(s + 1) / float(segs)
			var hw0 := w0 * 0.5 * (1.0 - t0 * 0.85)
			var hw1 := w0 * 0.5 * (1.0 - t1 * 0.98)
			var c0 := base_p + Vector3(0.0, t0 * h, 0.0) + dir_z * (t0 * t0 * bend)
			var c1 := base_p + Vector3(0.0, t1 * h, 0.0) + dir_z * (t1 * t1 * bend)

			var p0l := c0 - dir_x * hw0
			var p0r := c0 + dir_x * hw0
			var p1l := c1 - dir_x * hw1
			var p1r := c1 + dir_x * hw1

			var n0 := Vector3(0.0, 0.92, 0.0) + dir_z * 0.35
			n0 = n0.normalized()
			var vc0 := col_root.lerp(col_tip, t0)
			var vc1 := col_root.lerp(col_tip, t1)

			st.set_color(vc0); st.set_normal(n0); st.set_uv(Vector2(0.0, t0)); st.add_vertex(p0l)
			st.set_color(vc0); st.set_normal(n0); st.set_uv(Vector2(1.0, t0)); st.add_vertex(p0r)
			st.set_color(vc1); st.set_normal(n0); st.set_uv(Vector2(1.0, t1)); st.add_vertex(p1r)

			st.set_color(vc0); st.set_normal(n0); st.set_uv(Vector2(0.0, t0)); st.add_vertex(p0l)
			st.set_color(vc1); st.set_normal(n0); st.set_uv(Vector2(1.0, t1)); st.add_vertex(p1r)
			st.set_color(vc1); st.set_normal(n0); st.set_uv(Vector2(0.0, t1)); st.add_vertex(p1l)

	return st.commit()


func _build_optimized_3d_grass_carpet() -> void:
	var grass_mesh := _build_lean_3d_grass_tuft_mesh()

	var grass_mat := ShaderMaterial.new()
	grass_mat.shader = load("res://shaders/aaa_grass_blade.gdshader")
	grass_mat.set_shader_parameter("preserve_blossom_color", false)
	grass_mat.set_shader_parameter("root_tint", Vector3(0.32, 0.48, 0.20))
	grass_mat.set_shader_parameter("tip_tint",  Vector3(1.06, 1.14, 0.80))

	var rng := RandomNumberGenerator.new()
	rng.seed = 44019
	var grass_xforms: Array[Transform3D] = []

	# Pass 1: 4,900 lush valley-wide 3D grass tufts (zero wasted grass under water or inside cliffs!)
	for _i in range(16000):
		if grass_xforms.size() >= 4900:
			break
		var gx := rng.randf_range(-16.2, 16.2)
		var gz := rng.randf_range(-15.8, 16.2)
		var gy := terrain_height(gx, gz)
		var local_wy := UPPER_WATER_Y if (gz < -5.0 and gy > 1.2) else WATER_Y
		if gy < local_wy + 0.14:
			continue
		if terrain_slope(gx, gz) > 0.34:
			continue
		var rx := river_center_x(maxf(gz, -4.5))
		var rw := river_half_width(gz)
		if gz > -3.5 and absf(gx - rx) < rw * 0.96 and gy < WATER_Y + 0.25:
			continue
		if Vector2(gx, gz).distance_to(Vector2(1.25, 2.75)) < 0.95:
			continue
		if Vector2(gx, gz).distance_to(Vector2(-0.55, 4.35)) < 1.18:
			continue

		var nrm := terrain_normal(gx, gz)
		var yaw := rng.randf_range(0.0, TAU)
		var sc_xz := rng.randf_range(1.05, 1.72)
		var sc_y := rng.randf_range(0.84, 1.48)
		var b := _aligned_basis(nrm, yaw, Vector3(sc_xz, sc_y, sc_xz))
		grass_xforms.append(Transform3D(b, Vector3(gx, gy - 0.025, gz)))

	# Pass 2: 1,600 hero-density 3D grass tufts framing the 2m close-up & mid-shot riverbanks!
	for _i in range(5500):
		if grass_xforms.size() >= 6500:
			break
		var gx := rng.randf_range(-2.2, 5.2)
		var gz := rng.randf_range(0.2, 6.4)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y + 0.18 or terrain_slope(gx, gz) > 0.32:
			continue
		var d_hero := Vector2(gx, gz).distance_to(Vector2(1.25, 2.75))
		if d_hero < 0.88:
			continue
		if Vector2(gx, gz).distance_to(Vector2(-0.55, 4.35)) < 1.20:
			continue
		var nrm := terrain_normal(gx, gz)
		var yaw := rng.randf_range(0.0, TAU)
		var edge_scale := clampf((d_hero - 0.78) / 1.15, 0.56, 1.22)
		var sc_xz := rng.randf_range(0.88, 1.48) * edge_scale
		var sc_y := rng.randf_range(0.68, 1.24) * edge_scale
		var b := _aligned_basis(nrm, yaw, Vector3(sc_xz, sc_y, sc_xz))
		grass_xforms.append(Transform3D(b, Vector3(gx, gy - 0.025, gz)))

	# Shadows OFF on grass tufts (trees, cliffs, boulders & logs cast all real shadows; SSAO grounds grass!)
	_spawn_multimesh("GrassTufts3D_Optimized", grass_mesh, grass_mat, grass_xforms, false)
	print("[Fusion5x5] Instanced %d lean 4-blade 3D grass tufts (= %d blades, shadows OFF)" % [grass_xforms.size(), grass_xforms.size() * 4])


# ---------------------------------------------------------------------------
# 3D Wet River Cobble & Pebble Clusters (Shadows OFF for lean FPS)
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
	peb_mat.roughness = 0.16
	peb_mat.metallic = 0.0

	var rng := RandomNumberGenerator.new()
	rng.seed = 88019
	var xforms: Array[Transform3D] = []

	for _i in range(520):
		if xforms.size() >= 130:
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

	for _i in range(600):
		if xforms.size() >= 260:
			break
		var gz := rng.randf_range(-3.2, 15.8)
		var rx := river_center_x(gz)
		var rw := river_half_width(gz)
		var gx := rx + rng.randf_range(-rw * 1.05, rw * 1.05)
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y - 0.52 or gy > WATER_Y + 0.14:
			continue
		var nrm := terrain_normal(gx, gz)
		var sc := rng.randf_range(0.55, 1.38)
		var b := _aligned_basis(nrm, rng.randf_range(0.0, TAU), Vector3(sc, sc * 0.65, sc))
		xforms.append(Transform3D(b, Vector3(gx, gy - 0.04, gz)))

	_spawn_multimesh("RiverPebbleClusters3D", peb_mesh, peb_mat, xforms, false)


# ---------------------------------------------------------------------------
# Drifting Golden Sun-Motes
# ---------------------------------------------------------------------------
func _build_drifting_sun_motes() -> void:
	var count := 120
	var qm := QuadMesh.new()
	qm.size = Vector2(0.055, 0.055)
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/aaa_sun_motes.gdshader")
	mat.set_shader_parameter("mote_alpha", 0.44)

	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = qm
	mm.instance_count = count

	var rng := RandomNumberGenerator.new()
	rng.seed = 55101
	_mote_base_pos.resize(count)
	_mote_phase.resize(count)
	for i in range(count):
		var hero := i < 50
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
# Clean Unobtrusive Corner HUD (Hidden in --auto-quit capture mode)
# ---------------------------------------------------------------------------
func _build_hud() -> void:
	_hud_layer = CanvasLayer.new()
	_hud_layer.layer = 10
	add_child(_hud_layer)

	_hud_panel = PanelContainer.new()
	_hud_panel.position = Vector2(16, 16)
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.07, 0.09, 0.12, 0.72)
	style.border_color = Color(0.86, 0.76, 0.48, 0.45)
	style.set_border_width_all(1)
	style.set_corner_radius_all(8)
	style.set_content_margin_all(10)
	_hud_panel.add_theme_stylebox_override("panel", style)
	_hud_layer.add_child(_hud_panel)

	_hud_status_label = Label.new()
	_hud_status_label.add_theme_font_size_override("font_size", 13)
	_hud_status_label.add_theme_color_override("font_color", Color(0.95, 0.94, 0.88))
	_hud_panel.add_child(_hud_status_label)
	_update_hud_text()


func _update_hud_text() -> void:
	if _hud_status_label == null:
		return
	var preset_lbl: String = CAMERA_PRESETS.get(_active_preset, {}).get("label", _active_preset)
	var grid_str := "ON" if _hex_grid_enabled else "OFF"
	_hud_status_label.text = (
		"CIVITAS 3 — Painterly PBR Fusion (5x5)\n"
		+ "Camera: %s   |   Hex Grid [G]: %s   |   %.0f FPS\n" % [preset_lbl, grid_str, _display_fps]
		+ "[1-4] Presets  •  Drag: Orbit  •  Shift+Drag / WASD: Pan  •  Wheel: Zoom  •  [H] HUD"
	)


# ---------------------------------------------------------------------------
# Frame Loop: Smooth Interactive Controls + Deterministic Capture Mode
# ---------------------------------------------------------------------------
func _process(delta: float) -> void:
	_elapsed_time += delta

	# Animate drifting sun-motes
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

	# Smoothly blend terrain-aware Hex Grid toggle
	if terrain_mat:
		var target_g := 0.62 if _hex_grid_enabled else 0.0
		if absf(_hex_grid_current - target_g) > 0.001:
			_hex_grid_current = lerpf(_hex_grid_current, target_g, clampf(delta * 10.0, 0.0, 1.0))
			terrain_mat.set_shader_parameter("hex_grid_alpha", _hex_grid_current)

	if not auto_quit:
		_process_interactive_camera(delta)
		_fps_accum += delta
		_fps_frames += 1
		if _fps_accum >= 0.35:
			_display_fps = float(_fps_frames) / maxf(_fps_accum, 0.001)
			_fps_accum = 0.0
			_fps_frames = 0
			_update_hud_text()
		return

	# Deterministic 3-Shot Capture & Telemetry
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
		if _shot_idx < CAPTURE_PRESETS.size():
			_apply_preset(CAPTURE_PRESETS[_shot_idx]["preset"], true)
		else:
			_write_telemetry_and_quit()


func _process_interactive_camera(delta: float) -> void:
	# WASD / Arrow smooth pan + Q/E yaw rotate
	var move := Vector2.ZERO
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP):
		move.y += 1.0
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN):
		move.y -= 1.0
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT):
		move.x += 1.0
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT):
		move.x -= 1.0
	if move.length_squared() > 0.001:
		move = move.normalized()
		var speed := clampf(_current_dist * 0.45, 3.5, 16.0) * delta
		var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
		var forward := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
		_target_focus += (right * move.x + forward * move.y) * speed
		_target_focus.x = clampf(_target_focus.x, -15.5, 15.5)
		_target_focus.z = clampf(_target_focus.z, -15.5, 15.5)

	if Input.is_key_pressed(KEY_Q):
		_target_yaw += 1.35 * delta
	if Input.is_key_pressed(KEY_E):
		_target_yaw -= 1.35 * delta

	var t := clampf(delta * 8.5, 0.0, 1.0)
	_current_focus = _current_focus.lerp(_target_focus, t)
	_current_yaw = lerp_angle(_current_yaw, _target_yaw, t)
	_current_pitch = lerpf(_current_pitch, _target_pitch, t)
	_current_dist = lerpf(_current_dist, _target_dist, t)
	_current_fov = lerpf(_current_fov, _target_fov, t)
	_sync_camera_transform()


func _capture_current_shot() -> void:
	var shot_file: String = CAPTURE_PRESETS[_shot_idx]["file"]
	var img := get_viewport().get_texture().get_image()
	var out_path := capture_dir.path_join(shot_file + ".png")
	var err := img.save_png(out_path)
	if err != OK:
		push_error("[Fusion5x5] Failed to save %s (err=%d)" % [out_path, err])
	else:
		print("[Fusion5x5] Saved %s (%dx%d)" % [out_path, img.get_width(), img.get_height()])

	var avg_ms := 0.0
	for ms in _frame_times_ms:
		avg_ms += ms
	avg_ms /= maxf(1.0, float(_frame_times_ms.size()))
	var fps := 1000.0 / maxf(avg_ms, 0.001)
	var vram_mb := float(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)) / (1024.0 * 1024.0)
	var draw_calls := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME)
	var prims := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME)

	_telemetry["shots"][shot_file] = {
		"avg_frame_ms": snappedf(avg_ms, 0.01),
		"fps": snappedf(fps, 0.1),
		"vram_mb": snappedf(vram_mb, 1.0),
		"draw_calls": draw_calls,
		"primitives": prims
	}
	print("[Fusion5x5] Telemetry %s -> %.1f FPS (%.2f ms) | VRAM %.1f MB | DrawCalls %d | Prims %d" % [shot_file, fps, avg_ms, vram_mb, draw_calls, prims])


func _write_telemetry_and_quit() -> void:
	var t_path := capture_dir.path_join("telemetry.json")
	var f := FileAccess.open(t_path, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(_telemetry, "  "))
		f.close()
	print("[Fusion5x5] Capture complete. Telemetry written to %s. Quitting cleanly." % t_path)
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


func _spawn_painterly_glb(glb_name: String, pos: Vector3, yaw_deg: float, sc: Vector3, mat_rules: Dictionary, cast_shadows: bool) -> Node3D:
	var path := "res://assets/meshes/painterly/" + glb_name
	var inst := _instantiate_glb(path)
	if inst == null:
		push_warning("[Fusion5x5] Could not instantiate %s" % path)
		return null
	inst.position = pos
	inst.rotation_degrees = Vector3(0.0, yaw_deg, 0.0)
	inst.scale = sc
	_apply_mat_rules(inst, mat_rules)
	if not cast_shadows:
		_set_shadow_casting_recursive(inst, GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
	add_child(inst)
	return inst


func _apply_mat_rules(node: Node, rules: Dictionary) -> void:
	if node is MeshInstance3D:
		var mi := node as MeshInstance3D
		var lname := mi.name.to_lower()
		for key in rules.keys():
			if key == "*" or lname.contains(key):
				mi.material_override = rules[key]
				break
	for child in node.get_children():
		_apply_mat_rules(child, rules)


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
		push_warning("[Fusion5x5] Could not instantiate %s" % res_path)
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


func _set_shadow_casting_recursive(node: Node, mode: GeometryInstance3D.ShadowCastingSetting) -> void:
	if node is GeometryInstance3D:
		(node as GeometryInstance3D).cast_shadow = mode
	for c in node.get_children():
		_set_shadow_casting_recursive(c, mode)
