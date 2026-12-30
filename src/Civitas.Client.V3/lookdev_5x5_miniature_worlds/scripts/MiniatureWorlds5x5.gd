extends Node3D

# Civitas 3 — Ansatz D: "5x5 Living Miniature-World Hex Tiles" (True 4X Scale)
# Godot 4.7.2 Forward+ | HEX_RADIUS = 3.20 m | 25 Distinct Miniature Worlds (0 human buildings!)
#
# Interactive Controls:
#   - Left-click (tap)          : Select Hex (Gold Ring + German/English HUD Info)
#   - Left/Right-click drag     : Smooth Orbit
#   - Middle-click / Shift+Drag : Ground-Plane Pan
#   - Mouse Wheel               : Smooth Zoom
#   - W/A/S/D or Arrows         : Pan | Q/E : Rotate Yaw
#   - [1] Full 5x5 Board | [2] North/Center Tactical | [3] Heartland | [4] South Tropics & Desert
#   - [G] Toggle Hex Grid (starts ON at 0.32) | [H] Toggle HUD
#
# CLI Capture Mode: --capture-dir=<abs_path> --auto-quit

const HEX_RADIUS: float = 3.20
const WATER_Y: float = 0.00
const WARMUP_FRAMES: int = 18
const SAMPLE_FRAMES: int = 32

const PRESET_ORDER: Array[String] = ["wide", "mid", "heartland", "south"]
const CAPTURE_PRESETS: Array[Dictionary] = [
	{"preset": "wide",  "file": "civitas3-ansatzD-wide"},
	{"preset": "mid",   "file": "civitas3-ansatzD-mid"},
	{"preset": "south", "file": "civitas3-ansatzD-south"},
]

const CAMERA_PRESETS: Dictionary = {
	"wide": {
		"label": "1: Full 5x5 Miniature Worlds",
		"pos": Vector3(-18.2, 25.5, 30.2),
		"target": Vector3(0.0, 0.2, 0.9),
		"fov": 40.0,
	},
	"mid": {
		"label": "2: Mountains, Forest, Pond & Wheat",
		"pos": Vector3(-6.8, 9.6, 12.4),
		"target": Vector3(0.4, 0.6, -2.5),
		"fov": 38.0,
	},
	"heartland": {
		"label": "3: Pond, Wheat, Meadow & Wine",
		"pos": Vector3(-11.2, 8.6, 11.4),
		"target": Vector3(-2.4, 0.3, 1.2),
		"fov": 38.0,
	},
	"south": {
		"label": "4: Jungle, Swamp, Dunes & Oasis",
		"pos": Vector3(-2.2, 9.2, 18.6),
		"target": Vector3(4.6, 0.3, 6.2),
		"fov": 38.5,
	},
}

var capture_dir: String = ""
var auto_quit: bool = false

# Heightmap data loaded from Blender export
var _hm_n: int = 220
var _hm_min_x: float = -22.5
var _hm_max_x: float = 22.5
var _hm_min_z: float = -19.5
var _hm_max_z: float = 19.5
var _hm_offset_x: float = 12.470766
var _hm_offset_z: float = 9.60
var _hm_data: PackedFloat32Array = PackedFloat32Array()
var _hexes: Array = []
var _hex_map: Dictionary = {} # "q,r" -> Dictionary

# Scene nodes
var cam: Camera3D
var sun: DirectionalLight3D
var sky_fill: DirectionalLight3D
var world_env: WorldEnvironment
var terrain_mat: ShaderMaterial
var sun_motes_mm: MultiMeshInstance3D
var _mote_base_pos: PackedVector3Array = PackedVector3Array()
var _mote_phase: PackedFloat32Array = PackedFloat32Array()

# Caches (freed in _exit_tree -> 0 leaks)
var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}
var _mat_cache: Dictionary = {}
var _glb_parts_cache: Dictionary = {} # glb_name -> Array of {mesh, name, aabb_y}

# Camera orbit state
var _active_preset: String = "wide"
var _target_focus: Vector3 = Vector3(0.0, 0.4, 0.2)
var _current_focus: Vector3 = Vector3(0.0, 0.4, 0.2)
var _target_yaw: float = -0.57
var _current_yaw: float = -0.57
var _target_pitch: float = 0.65
var _current_pitch: float = 0.65
var _target_dist: float = 36.0
var _current_dist: float = 36.0
var _target_fov: float = 40.0
var _current_fov: float = 40.0

var _is_orbiting: bool = false
var _is_panning: bool = false
var _mouse_down_pos: Vector2 = Vector2.ZERO
var _mouse_dragged: bool = false
var _hex_grid_enabled: bool = true
var _hex_grid_current: float = 0.32
var _selected_hex: Dictionary = {}

# HUD
var _hud_layer: CanvasLayer
var _hud_panel: PanelContainer
var _hud_status_label: Label
var _hud_hex_label: Label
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
	_load_heightmap_and_hexes()
	_build_environment_and_lighting()
	_build_materials()
	_build_camera()
	_build_terrain_and_ocean()
	_populate_all_25_miniature_worlds()
	_build_drifting_sun_motes()
	_build_hud()

	_apply_preset("wide", true)
	if auto_quit and _hud_layer:
		_hud_layer.visible = false

	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"scene": "Civitas3_AnsatzD_5x5_MiniatureWorlds",
		"hex_radius_m": HEX_RADIUS,
		"hex_count": _hexes.size(),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {}
	}
	print("[AnsatzD] Initialized 5x5 Living Miniature Worlds (%d hexes) | GPU: %s" % [_hexes.size(), _telemetry["adapter"]])


func _exit_tree() -> void:
	_tex_cache.clear()
	_glb_cache.clear()
	_mat_cache.clear()
	_glb_parts_cache.clear()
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
# Heightmap Loading & Exact Bilinear Grounding
# ---------------------------------------------------------------------------
func _load_heightmap_and_hexes() -> void:
	var meta_text := FileAccess.get_file_as_string("res://assets/glb/terrain_heightmap.json")
	var meta: Variant = JSON.parse_string(meta_text)
	if meta is Dictionary:
		_hm_n = int(meta.get("grid_n", 220))
		_hm_min_x = float(meta.get("min_x", -22.5))
		_hm_max_x = float(meta.get("max_x", 22.5))
		_hm_min_z = float(meta.get("min_z", -19.5))
		_hm_max_z = float(meta.get("max_z", 19.5))
		_hm_offset_x = float(meta.get("offset_x", 12.470766))
		_hm_offset_z = float(meta.get("offset_z", 9.60))
		_hexes = meta.get("hexes", [])
		for h in _hexes:
			_hex_map["%d,%d" % [int(h["q"]), int(h["r"])]] = h

	var f := FileAccess.open("res://assets/glb/terrain_heightmap.bin", FileAccess.READ)
	if f:
		var raw := f.get_buffer(f.get_length())
		_hm_data = raw.to_float32_array()
		f.close()


func terrain_height(gx: float, gz: float) -> float:
	if _hm_data.is_empty():
		return 0.45
	var u := clampf((gx - _hm_min_x) / (_hm_max_x - _hm_min_x), 0.0, 1.0)
	var v := clampf((gz - _hm_min_z) / (_hm_max_z - _hm_min_z), 0.0, 1.0)
	var fx := u * float(_hm_n - 1)
	var fz := v * float(_hm_n - 1)
	var ix0 := clampi(int(floor(fx)), 0, _hm_n - 2)
	var iz0 := clampi(int(floor(fz)), 0, _hm_n - 2)
	var tx := fx - float(ix0)
	var tz := fz - float(iz0)
	var h00 := _hm_data[iz0 * _hm_n + ix0]
	var h10 := _hm_data[iz0 * _hm_n + (ix0 + 1)]
	var h01 := _hm_data[(iz0 + 1) * _hm_n + ix0]
	var h11 := _hm_data[(iz0 + 1) * _hm_n + (ix0 + 1)]
	return lerpf(lerpf(h00, h10, tx), lerpf(h01, h11, tx), tz)


func world_to_hex_qr(wx: float, wz: float) -> Vector2i:
	var px := wx + _hm_offset_x
	var pz := wz + _hm_offset_z
	var q := (0.577350269 * px - 0.333333333 * pz) / HEX_RADIUS
	var rr := (0.666666667 * pz) / HEX_RADIUS
	var s := -q - rr
	var rq := roundf(q)
	var rrr := roundf(rr)
	var rs := roundf(s)
	var dq := absf(rq - q)
	var dr := absf(rrr - rr)
	var ds := absf(rs - s)
	if dq > dr and dq > ds:
		rq = -rrr - rs
	elif dr > ds:
		rrr = -rq - rs
	var q_oddr := int(rq + floor(rrr * 0.5))
	var r_oddr := int(rrr)
	return Vector2i(q_oddr, r_oddr)


# ---------------------------------------------------------------------------
# Environment & Lighting: Painterly Sunlit AgX (Zero Milky Veil!)
# ---------------------------------------------------------------------------
func _build_environment_and_lighting() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := PanoramaSkyMaterial.new()

	var hdri := _load_tex("res://assets/hdri/hdri_morning_warm.hdr")
	if hdri:
		sky_mat.panorama = hdri
	sky_mat.energy_multiplier = 0.92
	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY

	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.24, 0.38, 0.62)
	env.ambient_light_sky_contribution = 0.62
	env.ambient_light_energy = 0.56
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	# Crisp AgX Painterly Sunlit Tonemapping (zero milky veil!)
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.98

	# Lean Forward+ SSAO (40-60 FPS target on Radeon 860M!)
	env.ssao_enabled = true
	env.ssao_radius = 0.52
	env.ssao_intensity = 1.35
	env.ssao_power = 1.40
	env.ssao_detail = 0.50

	env.ssil_enabled = false
	env.ssr_enabled = false

	env.glow_enabled = true
	env.glow_intensity = 0.18
	env.glow_bloom = 0.05
	env.glow_hdr_threshold = 1.18

	# Very subtle aerial depth haze only at far horizon (zero milky veil on board!)
	env.fog_enabled = true
	env.fog_light_color = Color(0.68, 0.80, 0.94)
	env.fog_sun_scatter = 0.24
	env.fog_density = 0.0008

	env.adjustment_enabled = true
	env.adjustment_saturation = 1.12
	env.adjustment_contrast = 1.06

	world_env.environment = env
	add_child(world_env)

	# Warm golden key sun (-34 deg pitch) with crisp shadows
	sun = DirectionalLight3D.new()
	sun.light_color = Color(1.0, 0.90, 0.72)
	sun.light_energy = 2.65
	sun.rotation_degrees = Vector3(-34.0, -40.0, 0.0)
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 58.0
	sun.directional_shadow_blend_splits = false
	sun.shadow_bias = 0.025
	sun.shadow_normal_bias = 1.05
	sun.shadow_blur = 0.80
	add_child(sun)

	# Cool indigo-blue sky bounce fill (no shadows)
	sky_fill = DirectionalLight3D.new()
	sky_fill.light_color = Color(0.52, 0.70, 0.96)
	sky_fill.light_energy = 0.26
	sky_fill.shadow_enabled = false
	sky_fill.rotation_degrees = Vector3(44.0, 140.0, 0.0)
	add_child(sky_fill)


# ---------------------------------------------------------------------------
# Materials & Asset Loaders
# ---------------------------------------------------------------------------
func _load_tex(path: String) -> Texture2D:
	if _tex_cache.has(path):
		return _tex_cache[path]
	var tex := load(path) as Texture2D
	if tex:
		_tex_cache[path] = tex
	return tex


func _make_shader_mat(shader_path: String, params: Dictionary) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load(shader_path) as Shader
	for k in params.keys():
		mat.set_shader_parameter(k, params[k])
	return mat


func _make_std_mat(col: Color, rough: float = 0.75) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = col
	m.roughness = rough
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


func _build_materials() -> void:
	var tex_oak := _load_tex("res://assets/textures/painterly/leaf_cluster_oak.png")
	var tex_birch := _load_tex("res://assets/textures/painterly/leaf_cluster_birch.png")
	var tex_pine := _load_tex("res://assets/textures/painterly/leaf_cluster_pine.png")
	var tex_bark := _load_tex("res://assets/textures/painterly/bark_stylized.png")
	var tex_bark_birch := _load_tex("res://assets/textures/painterly/bark_birch_stylized.png")
	var tex_brush_norm := _load_tex("res://assets/textures/painterly/brushstroke_normal.png")

	# Bark materials
	_mat_cache["bark_oak"] = _make_shader_mat("res://shaders/fusion_painterly_bark.gdshader", {
		"bark_tex": tex_bark,
		"brushstroke_norm": tex_brush_norm,
		"bark_tint": Color(0.76, 0.66, 0.56),
		"moss_color": Color(0.20, 0.38, 0.14),
	})
	_mat_cache["bark_birch"] = _make_shader_mat("res://shaders/fusion_painterly_bark.gdshader", {
		"bark_tex": tex_bark_birch,
		"brushstroke_norm": tex_brush_norm,
		"bark_tint": Color(0.94, 0.91, 0.86),
		"moss_color": Color(0.22, 0.40, 0.16),
	})
	_mat_cache["bark_palm"] = _make_shader_mat("res://shaders/fusion_painterly_bark.gdshader", {
		"bark_tex": tex_bark,
		"brushstroke_norm": tex_brush_norm,
		"bark_tint": Color(0.68, 0.54, 0.38),
		"moss_color": Color(0.26, 0.42, 0.18),
	})
	_mat_cache["bark_swamp"] = _make_shader_mat("res://shaders/fusion_painterly_bark.gdshader", {
		"bark_tex": tex_bark,
		"brushstroke_norm": tex_brush_norm,
		"bark_tint": Color(0.42, 0.40, 0.34),
		"moss_color": Color(0.18, 0.34, 0.22),
	})

	# 1. Lush Emerald Oak Foliage
	_mat_cache["leaf_oak"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak, "use_alpha_scissor": true, "alpha_cutoff": 0.34,
		"tint_deep": Color(0.05, 0.20, 0.10), "tint_mid": Color(0.16, 0.44, 0.13), "tint_top": Color(0.44, 0.64, 0.16),
		"rim_color": Color(0.95, 0.86, 0.42), "shadow_cool": Color(0.16, 0.28, 0.40),
		"light_energy_scale": 0.36, "wind_strength": 0.025,
	})
	_mat_cache["core_oak"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak, "use_alpha_scissor": false,
		"tint_deep": Color(0.04, 0.16, 0.09), "tint_mid": Color(0.13, 0.36, 0.11), "tint_top": Color(0.35, 0.52, 0.14),
		"shadow_cool": Color(0.14, 0.24, 0.34), "light_energy_scale": 0.35, "wind_strength": 0.010,
	})

	# 2. Warm Honey-Amber Autumn Birch Foliage
	_mat_cache["leaf_birch"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_birch, "use_alpha_scissor": true, "alpha_cutoff": 0.34,
		"tint_deep": Color(0.48, 0.20, 0.05), "tint_mid": Color(0.84, 0.48, 0.08), "tint_top": Color(0.99, 0.78, 0.18),
		"rim_color": Color(1.00, 0.90, 0.45), "shadow_cool": Color(0.28, 0.22, 0.36),
		"light_energy_scale": 0.38, "wind_strength": 0.028,
	})
	_mat_cache["core_birch"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_birch, "use_alpha_scissor": false,
		"tint_deep": Color(0.42, 0.17, 0.04), "tint_mid": Color(0.76, 0.42, 0.07), "tint_top": Color(0.94, 0.72, 0.16),
		"shadow_cool": Color(0.24, 0.20, 0.32), "light_energy_scale": 0.36, "wind_strength": 0.010,
	})

	# 3. Deep Alpine Pine Taiga Foliage
	_mat_cache["leaf_pine"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_pine, "use_alpha_scissor": true, "alpha_cutoff": 0.34,
		"tint_deep": Color(0.03, 0.12, 0.11), "tint_mid": Color(0.08, 0.25, 0.18), "tint_top": Color(0.18, 0.40, 0.24),
		"rim_color": Color(0.76, 0.88, 0.64), "shadow_cool": Color(0.12, 0.22, 0.36),
		"light_energy_scale": 0.35, "wind_strength": 0.018,
	})
	_mat_cache["core_pine"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_pine, "use_alpha_scissor": false,
		"tint_deep": Color(0.02, 0.10, 0.09), "tint_mid": Color(0.06, 0.20, 0.15), "tint_top": Color(0.14, 0.33, 0.20),
		"shadow_cool": Color(0.10, 0.19, 0.32), "light_energy_scale": 0.34, "wind_strength": 0.008,
	})

	# 4. Lush Tropical Jungle & Palm Foliage (volumetric painted emerald rainforest!)
	_mat_cache["palm_frond"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak, "use_alpha_scissor": false,
		"tint_deep": Color(0.06, 0.28, 0.10), "tint_mid": Color(0.18, 0.56, 0.14), "tint_top": Color(0.48, 0.78, 0.18),
		"rim_color": Color(0.88, 0.96, 0.42), "shadow_cool": Color(0.12, 0.28, 0.32),
		"light_energy_scale": 0.38, "wind_strength": 0.032,
	})
	_mat_cache["leaf_jungle"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak, "use_alpha_scissor": true, "alpha_cutoff": 0.34,
		"tint_deep": Color(0.02, 0.18, 0.13), "tint_mid": Color(0.06, 0.42, 0.20), "tint_top": Color(0.22, 0.66, 0.22),
		"rim_color": Color(0.76, 0.96, 0.44), "shadow_cool": Color(0.08, 0.24, 0.34),
		"light_energy_scale": 0.37, "wind_strength": 0.022,
	})
	_mat_cache["core_jungle"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_oak, "use_alpha_scissor": false,
		"tint_deep": Color(0.02, 0.14, 0.11), "tint_mid": Color(0.05, 0.34, 0.17), "tint_top": Color(0.18, 0.54, 0.18),
		"shadow_cool": Color(0.08, 0.20, 0.30), "light_energy_scale": 0.35, "wind_strength": 0.010,
	})

	# 5. Misty Swamp Willow Foliage (volumetric painted mossy dark-teal / olive)
	_mat_cache["leaf_swamp"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_birch, "use_alpha_scissor": true, "alpha_cutoff": 0.34,
		"tint_deep": Color(0.04, 0.13, 0.12), "tint_mid": Color(0.13, 0.28, 0.17), "tint_top": Color(0.28, 0.44, 0.22),
		"rim_color": Color(0.68, 0.80, 0.48), "shadow_cool": Color(0.10, 0.20, 0.30),
		"light_energy_scale": 0.35, "wind_strength": 0.022,
	})
	_mat_cache["core_swamp"] = _make_shader_mat("res://shaders/fusion_painterly_foliage.gdshader", {
		"leaf_tex": tex_birch, "use_alpha_scissor": false,
		"tint_deep": Color(0.03, 0.10, 0.10), "tint_mid": Color(0.10, 0.22, 0.14), "tint_top": Color(0.22, 0.36, 0.18),
		"shadow_cool": Color(0.08, 0.18, 0.26), "light_energy_scale": 0.34, "wind_strength": 0.008,
	})

	# 6. Golden Wheat, Glacier Ice, Gold Vein & Painted Nature Props (ZERO white untextured props!)
	_mat_cache["wheat"] = _make_shader_mat("res://shaders/mini_wheat_sway.gdshader", {
		"base_color": Color(0.62, 0.44, 0.10),
		"tip_color":  Color(0.98, 0.84, 0.26),
		"wind_speed": 1.65,
		"wind_amp":   0.048,
	})
	_mat_cache["prop_fern"] = _make_std_mat(Color(0.14, 0.44, 0.16), 0.78)
	_mat_cache["prop_lilypad"] = _make_std_mat(Color(0.12, 0.46, 0.20), 0.55)
	_mat_cache["prop_lotus"] = _make_std_mat(Color(0.96, 0.52, 0.72), 0.48)
	_mat_cache["prop_reed"] = _make_std_mat(Color(0.22, 0.44, 0.16), 0.76)
	_mat_cache["prop_cattail"] = _make_std_mat(Color(0.36, 0.20, 0.10), 0.84)
	_mat_cache["prop_flower_stem"] = _make_std_mat(Color(0.18, 0.48, 0.16), 0.78)
	_mat_cache["prop_flower_a"] = _make_std_mat(Color(0.98, 0.78, 0.20), 0.52) # Golden buttercups & daisies
	_mat_cache["prop_flower_b"] = _make_std_mat(Color(0.86, 0.42, 0.76), 0.52) # Lavender & wild rose blooms
	_mat_cache["prop_vine_leaf"] = _make_std_mat(Color(0.20, 0.48, 0.15), 0.72)
	_mat_cache["prop_grape"] = _make_std_mat(Color(0.36, 0.10, 0.44), 0.36)
	_mat_cache["prop_vine_wood"] = _make_std_mat(Color(0.36, 0.24, 0.14), 0.86)
	var ice_mat := StandardMaterial3D.new()
	ice_mat.albedo_color = Color(0.76, 0.91, 0.99)
	ice_mat.roughness = 0.20
	ice_mat.metallic = 0.05
	ice_mat.emission_enabled = true
	ice_mat.emission = Color(0.32, 0.56, 0.78)
	ice_mat.emission_energy_multiplier = 0.14
	_mat_cache["glacier_ice"] = ice_mat

	var gold_mat := StandardMaterial3D.new()
	gold_mat.albedo_color = Color(0.98, 0.78, 0.18)
	gold_mat.metallic = 0.92
	gold_mat.roughness = 0.22
	gold_mat.emission_enabled = true
	gold_mat.emission = Color(0.95, 0.70, 0.12)
	gold_mat.emission_energy_multiplier = 0.18
	_mat_cache["gold_vein"] = gold_mat


func _extract_glb_parts(glb_name: String) -> Array:
	if _glb_parts_cache.has(glb_name):
		return _glb_parts_cache[glb_name]
	var path := "res://assets/glb/" + glb_name
	var packed := load(path) as PackedScene
	if not packed:
		push_warning("[AnsatzD] Missing GLB: " + path)
		_glb_parts_cache[glb_name] = []
		return []
	var root := packed.instantiate()
	var parts: Array = []
	var min_y: float = 9999.0
	var max_y: float = -9999.0
	_collect_mesh_parts(root, Transform3D.IDENTITY, parts)
	for p in parts:
		var aabb: AABB = p["mesh"].get_aabb()
		var xform: Transform3D = p["xform"]
		for corner_i in range(8):
			var c := xform * aabb.get_endpoint(corner_i)
			min_y = minf(min_y, c.y)
			max_y = maxf(max_y, c.y)
	var total_h := maxf(max_y - min_y, 0.05)
	for p in parts:
		p["total_h"] = total_h
		p["min_y"] = min_y
	root.queue_free()
	_glb_parts_cache[glb_name] = parts
	return parts


func _collect_mesh_parts(node: Node, parent_xform: Transform3D, out_parts: Array) -> void:
	var cur_xform := parent_xform
	if node is Node3D:
		cur_xform = parent_xform * (node as Node3D).transform
	if node is MeshInstance3D and (node as MeshInstance3D).mesh:
		out_parts.append({
			"name": node.name.to_lower(),
			"mesh": (node as MeshInstance3D).mesh,
			"xform": cur_xform,
		})
	for child in node.get_children():
		_collect_mesh_parts(child, cur_xform, out_parts)


func _create_multimesh_batch(glb_name: String, transforms: Array[Transform3D], mat_rules: Dictionary, cast_shadow: bool = true) -> void:
	if transforms.is_empty():
		return
	var parts := _extract_glb_parts(glb_name)
	if parts.is_empty():
		return
	for p in parts:
		var mmi := MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = p["mesh"]
		mm.instance_count = transforms.size()
		var part_xform: Transform3D = p["xform"]
		for i in range(transforms.size()):
			mm.set_instance_transform(i, transforms[i] * part_xform)
		mmi.multimesh = mm
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var pname: String = p["name"]
		var matched_mat: Material = null
		for key in mat_rules.keys():
			if key != "*" and pname.contains(key):
				matched_mat = mat_rules[key]
				break
		if matched_mat == null and mat_rules.has("*"):
			matched_mat = mat_rules["*"]
		if matched_mat != null:
			mmi.material_override = matched_mat
		add_child(mmi)


func _glb_norm_scale(glb_name: String, target_height_m: float) -> float:
	var parts := _extract_glb_parts(glb_name)
	if parts.is_empty():
		return 1.0
	return target_height_m / maxf(float(parts[0]["total_h"]), 0.05)


# ---------------------------------------------------------------------------
# Terrain Mesh + Vast 800m Radial Ocean Disc + Swamp Marsh Water
# ---------------------------------------------------------------------------
func _build_terrain_and_ocean() -> void:
	terrain_mat = _make_shader_mat("res://shaders/mini_worlds_terrain.gdshader", {
		"splat_a": _load_tex("res://assets/textures/splat_a.png"),
		"splat_b": _load_tex("res://assets/textures/splat_b.png"),
		"grass_albedo":  _load_tex("res://assets/textures/meadow_grass/diff.jpg"),
		"grass_normal":  _load_tex("res://assets/textures/meadow_grass/nor_gl.jpg"),
		"grass_rough":   _load_tex("res://assets/textures/meadow_grass/rough.jpg"),
		"forest_albedo": _load_tex("res://assets/textures/forest_ground_04/diff.jpg"),
		"forest_normal": _load_tex("res://assets/textures/forest_ground_04/nor_gl.jpg"),
		"forest_arm":    _load_tex("res://assets/textures/forest_ground_04/arm.jpg"),
		"rock_albedo":   _load_tex("res://assets/textures/cliff_rock/diff.jpg"),
		"rock_normal":   _load_tex("res://assets/textures/cliff_rock/nor_gl.jpg"),
		"rock_rough":    _load_tex("res://assets/textures/cliff_rock/rough.jpg"),
		"pebble_albedo": _load_tex("res://assets/textures/river_small_rocks/diff.jpg"),
		"pebble_normal": _load_tex("res://assets/textures/river_small_rocks/nor_gl.jpg"),
		"pebble_arm":    _load_tex("res://assets/textures/river_small_rocks/arm.jpg"),
		"terrain_min": Vector2(_hm_min_x, _hm_min_z),
		"terrain_max": Vector2(_hm_max_x, _hm_max_z),
		"water_level": WATER_Y,
		"hex_grid_alpha": _hex_grid_current,
		"hex_radius": HEX_RADIUS,
		"hex_offset": Vector2(_hm_offset_x, _hm_offset_z),
		"selected_hex_qr": Vector2(-99.0, -99.0),
	})

	var packed := load("res://assets/glb/terrain_5x5_worlds.glb") as PackedScene
	if packed:
		var t_node := packed.instantiate()
		_apply_material_recursive(t_node, terrain_mat)
		add_child(t_node)

	# Vast 800m radial ocean disc (zero square horizon edge!) seamlessly filling ponds & cove!
	var ocean_mi := MeshInstance3D.new()
	var disc := CylinderMesh.new()
	disc.top_radius = 400.0
	disc.bottom_radius = 400.0
	disc.height = 0.02
	disc.radial_segments = 64
	disc.rings = 1
	ocean_mi.mesh = disc
	ocean_mi.position = Vector3(0.0, WATER_Y - 0.01, 0.0)
	ocean_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ocean_mi.material_override = _make_shader_mat("res://shaders/mini_ocean_water.gdshader", {})
	add_child(ocean_mi)

	# Dedicated dark-teal misty marsh water inside Hex (2,3) Swamp Marsh
	if _hex_map.has("2,3"):
		var sw: Dictionary = _hex_map["2,3"]
		var sw_mi := MeshInstance3D.new()
		var sw_plane := PlaneMesh.new()
		sw_plane.size = Vector2(5.2, 5.2)
		sw_plane.subdivide_width = 8
		sw_plane.subdivide_depth = 8
		sw_mi.mesh = sw_plane
		sw_mi.position = Vector3(float(sw["cx"]), WATER_Y + 0.03, float(sw["cz"]))
		sw_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		sw_mi.material_override = _make_shader_mat("res://shaders/mini_swamp_water.gdshader", {})
		add_child(sw_mi)


func _apply_material_recursive(node: Node, mat: Material) -> void:
	if node is MeshInstance3D:
		(node as MeshInstance3D).material_override = mat
	for child in node.get_children():
		_apply_material_recursive(child, mat)


# ---------------------------------------------------------------------------
# Populate ALL 25 Living Miniature-World Hexes at True 4X Diorama Scale!
# ---------------------------------------------------------------------------
func _sample_hex_disk_points(cx: float, cz: float, count: int, max_r: float, min_dist: float, rng: RandomNumberGenerator, min_r: float = 0.0) -> Array[Vector2]:
	var pts: Array[Vector2] = []
	var attempts := 0
	while pts.size() < count and attempts < count * 28:
		attempts += 1
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf_range(min_r * min_r, max_r * max_r))
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var ok := true
		for other in pts:
			if other.distance_squared_to(Vector2(px, pz)) < min_dist * min_dist:
				ok = false
				break
		if ok:
			pts.append(Vector2(px, pz))
	return pts


func _make_xform(px: float, py: float, pz: float, yaw: float, scale_v: Vector3, tilt_x: float = 0.0, tilt_z: float = 0.0) -> Transform3D:
	var b := Basis.IDENTITY
	b = b.rotated(Vector3.UP, yaw)
	if absf(tilt_x) > 0.001:
		b = b.rotated(Vector3.RIGHT, tilt_x)
	if absf(tilt_z) > 0.001:
		b = b.rotated(Vector3.FORWARD, tilt_z)
	b = b.scaled(scale_v)
	return Transform3D(b, Vector3(px, py, pz))


func _populate_all_25_miniature_worlds() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 20260417

	var x_oak_a: Array[Transform3D] = []
	var x_oak_b: Array[Transform3D] = []
	var x_birch: Array[Transform3D] = []
	var x_pine: Array[Transform3D] = []
	var x_palm: Array[Transform3D] = []
	var x_jungle: Array[Transform3D] = []
	var x_swamp: Array[Transform3D] = []
	var x_wheat: Array[Transform3D] = []
	var x_flower_a: Array[Transform3D] = []
	var x_flower_b: Array[Transform3D] = []
	var x_fern: Array[Transform3D] = []
	var x_reed: Array[Transform3D] = []
	var x_lily: Array[Transform3D] = []
	var x_grass: Array[Transform3D] = []
	var x_glacier: Array[Transform3D] = []
	var x_gold: Array[Transform3D] = []
	var x_vine: Array[Transform3D] = []
	var x_boulder_a: Array[Transform3D] = []
	var x_coast_rock: Array[Transform3D] = []
	var x_pebble: Array[Transform3D] = []

	# Pre-compute normalized scale factors for exact true-miniature heights!
	var s_oak_a := _glb_norm_scale("tree_stylized_oak_a.glb", 1.0)
	var s_oak_b := _glb_norm_scale("tree_stylized_oak_b.glb", 1.0)
	var s_birch := _glb_norm_scale("tree_stylized_birch.glb", 1.0)
	var s_pine  := _glb_norm_scale("tree_stylized_pine.glb", 1.0)
	var s_palm  := _glb_norm_scale("palm_tropical.glb", 1.0)
	var s_jungle := s_oak_a
	var s_swamp := s_birch
	var s_glacier := _glb_norm_scale("glacier_ice_spire.glb", 1.0)
	var s_gold := _glb_norm_scale("gold_crystal_rock.glb", 1.0)
	var s_vine := _glb_norm_scale("wild_grapevine.glb", 1.0)
	var s_flower_a := _glb_norm_scale("wildflower_clump_a.glb", 1.0)
	var s_flower_b := _glb_norm_scale("wildflower_clump_b.glb", 1.0)
	var s_fern := _glb_norm_scale("fern_stylized.glb", 1.0)
	var s_reed := _glb_norm_scale("cattail_reed.glb", 1.0)
	var s_lily := _glb_norm_scale("lilypad_lotus.glb", 1.0)
	var s_boulder := _glb_norm_scale("namaqualand_boulder_02.glb", 1.0)
	var s_coast := _glb_norm_scale("coast_rocks_01.glb", 1.0)

	for h in _hexes:
		var cx: float = float(h["cx"])
		var cz: float = float(h["cz"])
		var biome: String = str(h["biome"])

		match biome:
			"oak_forest":
				# 24 TINY volumetric painted oaks (0.62 - 0.92 m tall!) -> complete miniature woodland!
				var pts := _sample_hex_disk_points(cx, cz, 24, 2.32, 0.56, rng)
				for i in range(pts.size()):
					var p := pts[i]
					var gy := terrain_height(p.x, p.y) - 0.04
					var th := rng.randf_range(0.62, 0.92)
					if i % 2 == 0:
						x_oak_a.append(_make_xform(p.x, gy, p.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_oak_a)))
					else:
						x_oak_b.append(_make_xform(p.x, gy, p.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_oak_b)))
				# Tiny forest undergrowth ferns
				for fp in _sample_hex_disk_points(cx, cz, 12, 2.25, 0.40, rng):
					var fgy := terrain_height(fp.x, fp.y) - 0.02
					x_fern.append(_make_xform(fp.x, fgy, fp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.11, 0.17) * s_fern)))

			"birch_forest":
				# 23 TINY warm honey-gold autumn birches (0.64 - 0.94 m tall!)
				for p in _sample_hex_disk_points(cx, cz, 23, 2.32, 0.56, rng):
					var gy := terrain_height(p.x, p.y) - 0.04
					var th := rng.randf_range(0.64, 0.94)
					x_birch.append(_make_xform(p.x, gy, p.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_birch)))
				for fp in _sample_hex_disk_points(cx, cz, 8, 2.20, 0.45, rng):
					var fgy := terrain_height(fp.x, fp.y) - 0.02
					x_fern.append(_make_xform(fp.x, fgy, fp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.10, 0.15) * s_fern)))

			"pine_taiga":
				# 26 TINY crisp alpine pines (0.65 - 1.02 m tall!)
				for p in _sample_hex_disk_points(cx, cz, 26, 2.34, 0.52, rng):
					var gy := terrain_height(p.x, p.y) - 0.05
					var th := rng.randf_range(0.65, 1.02)
					x_pine.append(_make_xform(p.x, gy, p.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_pine)))
				for bp in _sample_hex_disk_points(cx, cz, 3, 2.1, 0.9, rng):
					var bgy := terrain_height(bp.x, bp.y) - 0.08
					x_boulder_a.append(_make_xform(bp.x, bgy, bp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.32, 0.48) * s_boulder)))

			"tropical_jungle":
				# 14 lush broad-leaf tropical umbrella canopies + 9 arched palms + 22 tiny ferns!
				for p in _sample_hex_disk_points(cx, cz, 14, 2.28, 0.62, rng):
					var gy := terrain_height(p.x, p.y) - 0.04
					var th := rng.randf_range(0.62, 0.92)
					x_jungle.append(_make_xform(p.x, gy, p.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_jungle)))
				for pp in _sample_hex_disk_points(cx, cz, 9, 2.30, 0.62, rng):
					var gy := terrain_height(pp.x, pp.y) - 0.04
					var th := rng.randf_range(0.75, 1.08)
					x_palm.append(_make_xform(pp.x, gy, pp.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_palm), rng.randf_range(-0.10, 0.10), rng.randf_range(-0.10, 0.10)))
				for fp in _sample_hex_disk_points(cx, cz, 18, 2.30, 0.38, rng):
					var fgy := terrain_height(fp.x, fp.y) - 0.02
					x_fern.append(_make_xform(fp.x, fgy, fp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.13, 0.20) * s_fern)))

			"wheat_field":
				# 125 dense swaying golden wheat stalk clumps cleanly filling the hex!
				for wp in _sample_hex_disk_points(cx, cz, 125, 2.36, 0.28, rng):
					var gy := terrain_height(wp.x, wp.y) - 0.03
					var sc := rng.randf_range(0.85, 1.22)
					x_wheat.append(_make_xform(wp.x, gy, wp.y, rng.randf_range(0, TAU), Vector3(sc, sc * rng.randf_range(0.9, 1.15), sc)))

			"flower_meadow":
				# 42 vibrant blooming wildflower clumps + 80 tiny 3D grass tufts!
				var fpts := _sample_hex_disk_points(cx, cz, 42, 2.34, 0.36, rng)
				for i in range(fpts.size()):
					var fp := fpts[i]
					var gy := terrain_height(fp.x, fp.y) - 0.02
					var fh := rng.randf_range(0.24, 0.38)
					if i % 2 == 0:
						x_flower_a.append(_make_xform(fp.x, gy, fp.y, rng.randf_range(0, TAU), Vector3.ONE * (fh * s_flower_a)))
					else:
						x_flower_b.append(_make_xform(fp.x, gy, fp.y, rng.randf_range(0, TAU), Vector3.ONE * (fh * s_flower_b)))
				for gp in _sample_hex_disk_points(cx, cz, 75, 2.35, 0.24, rng):
					var gy := terrain_height(gp.x, gp.y) - 0.02
					var gsc := rng.randf_range(0.32, 0.52)
					x_grass.append(_make_xform(gp.x, gy, gp.y, rng.randf_range(0, TAU), Vector3(gsc, gsc, gsc)))

			"pond_lake":
				# Shimmering crystal pond with cattail reeds, floating pink lotus lily pads & pebble rim!
				for ri in range(12):
					var ang := (float(ri) / 12.0) * TAU + rng.randf_range(-0.18, 0.18)
					var rr := rng.randf_range(1.75, 2.25)
					var rx := cx + cos(ang) * rr
					var rz := cz + sin(ang) * rr
					var ry := minf(terrain_height(rx, rz), WATER_Y + 0.12) - 0.04
					x_reed.append(_make_xform(rx, ry, rz, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.42, 0.62) * s_reed)))
				for lp in _sample_hex_disk_points(cx, cz, 5, 1.35, 0.58, rng, 0.35):
					x_lily.append(_make_xform(lp.x, WATER_Y + 0.015, lp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.052, 0.078) * s_lily)))
				for pi in range(8):
					var ang := (float(pi) / 8.0) * TAU + rng.randf_range(-0.2, 0.2)
					var px := cx + cos(ang) * rng.randf_range(1.95, 2.38)
					var pz := cz + sin(ang) * rng.randf_range(1.95, 2.38)
					var py := terrain_height(px, pz) - 0.06
					x_pebble.append(_make_xform(px, py, pz, rng.randf_range(0, TAU), Vector3.ONE * rng.randf_range(0.28, 0.46)))

			"swamp_marsh":
				# Dark-teal marsh with 10 gnarled swamp willows on hummocks, reeds & lily pads!
				for p in _sample_hex_disk_points(cx, cz, 10, 2.22, 0.68, rng, 0.25):
					var gy := maxf(terrain_height(p.x, p.y), WATER_Y - 0.06) - 0.04
					var th := rng.randf_range(0.62, 0.92)
					x_swamp.append(_make_xform(p.x, gy, p.y, rng.randf_range(0, TAU), Vector3.ONE * (th * s_swamp)))
				for rp in _sample_hex_disk_points(cx, cz, 15, 2.28, 0.40, rng):
					var rgy := minf(terrain_height(rp.x, rp.y), WATER_Y + 0.08) - 0.04
					x_reed.append(_make_xform(rp.x, rgy, rp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.45, 0.68) * s_reed)))
				for lp in _sample_hex_disk_points(cx, cz, 4, 1.65, 0.65, rng):
					if terrain_height(lp.x, lp.y) < WATER_Y + 0.02:
						x_lily.append(_make_xform(lp.x, WATER_Y + 0.035, lp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.052, 0.076) * s_lily)))

			"wine_hills":
				# 4 neat sunlit contoured rows of miniature grapevines climbing the terraced slope!
				for row in range(4):
					var rz_off := lerpf(-1.55, 1.55, float(row) / 3.0)
					var half_span := 1.85 if (row == 1 or row == 2) else 1.25
					var cols := 5 if (row == 1 or row == 2) else 4
					for col in range(cols):
						var rx_off := lerpf(-half_span, half_span, float(col) / maxf(float(cols - 1), 1.0))
						var vx := cx + rx_off + rng.randf_range(-0.08, 0.08)
						var vz := cz + rz_off + rng.randf_range(-0.06, 0.06)
						var vy := terrain_height(vx, vz) - 0.03
						var vh := rng.randf_range(0.42, 0.56)
						x_vine.append(_make_xform(vx, vy, vz, rng.randf_range(-0.25, 0.25), Vector3.ONE * (vh * s_vine)))

			"gold_hill":
				# Rugged rocky hill crowned by gleaming metallic Gold Quartz crystal veins!
				var gold_spots: Array[Vector3] = [
					Vector3(0.0, 0.0, 1.08),
					Vector3(-0.92, 0.52, 0.78),
					Vector3(0.88, -0.48, 0.82),
					Vector3(0.32, 0.95, 0.66),
				]
				for gs: Vector3 in gold_spots:
					var gx: float = cx + gs.x
					var gz: float = cz + gs.y
					var gy: float = terrain_height(gx, gz) - 0.12
					x_gold.append(_make_xform(gx, gy, gz, rng.randf_range(0, TAU), Vector3.ONE * (gs.z * s_gold)))
				for bp in _sample_hex_disk_points(cx, cz, 5, 2.20, 0.85, rng, 1.15):
					var gy := terrain_height(bp.x, bp.y) - 0.12
					x_boulder_a.append(_make_xform(bp.x, gy, bp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.38, 0.58) * s_boulder)))

			"rocky_mesa":
				# Stepped canyon mesa accented with weathered photogrammetry boulders!
				for bp in _sample_hex_disk_points(cx, cz, 7, 2.15, 0.78, rng, 0.35):
					var gy := terrain_height(bp.x, bp.y) - 0.14
					x_coast_rock.append(_make_xform(bp.x, gy, bp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.45, 0.78) * s_coast)))

			"snow_glacier":
				# Crisp alpine snow plateau with faceted crystalline glacier spires & frost pines!
				var spire_spots: Array[Vector3] = [
					Vector3(0.0, -0.1, 1.35),
					Vector3(-1.05, 0.45, 0.95),
					Vector3(0.95, 0.35, 1.05),
					Vector3(-0.35, -1.10, 0.85),
					Vector3(0.55, 1.15, 0.75),
				]
				for ss: Vector3 in spire_spots:
					var sx: float = cx + ss.x
					var sz: float = cz + ss.y
					var sy: float = terrain_height(sx, sz) - 0.12
					x_glacier.append(_make_xform(sx, sy, sz, rng.randf_range(0, TAU), Vector3.ONE * (ss.z * s_glacier)))
				# 5 tiny treeline pines on the snowy lower rim
				for pp in _sample_hex_disk_points(cx, cz, 5, 2.35, 0.65, rng, 1.45):
					var gy := terrain_height(pp.x, pp.y) - 0.05
					x_pine.append(_make_xform(pp.x, gy, pp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.52, 0.74) * s_pine)))

			"mountain_hero", "mountain_peak":
				# Sculpted 1-hex alpine peak accented with treeline miniature pines at its base!
				for pp in _sample_hex_disk_points(cx, cz, 7, 2.50, 0.65, rng, 1.75):
					var gy := terrain_height(pp.x, pp.y)
					if gy < 1.55 and gy > 0.25:
						x_pine.append(_make_xform(pp.x, gy - 0.05, pp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.48, 0.72) * s_pine)))
				for bp in _sample_hex_disk_points(cx, cz, 4, 2.35, 0.95, rng, 1.55):
					var gy := terrain_height(bp.x, bp.y)
					if gy < 1.70:
						x_boulder_a.append(_make_xform(bp.x, gy - 0.12, bp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.35, 0.55) * s_boulder)))

			"desert_dunes":
				# Graceful golden sand dunes with just 2 small weathered desert stones
				for bp in _sample_hex_disk_points(cx, cz, 2, 1.85, 1.2, rng, 0.85):
					var gy := terrain_height(bp.x, bp.y) - 0.10
					x_coast_rock.append(_make_xform(bp.x, gy, bp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.30, 0.44) * s_coast)))

			"desert_oasis":
				# Central turquoise oasis pool ringed by 10 miniature date palms & reeds!
				for pi in range(10):
					var ang := (float(pi) / 10.0) * TAU + rng.randf_range(-0.18, 0.18)
					var rad := rng.randf_range(1.42, 2.08)
					var px := cx + cos(ang) * rad
					var pz := cz + sin(ang) * rad
					var py := terrain_height(px, pz) - 0.04
					var th := rng.randf_range(0.72, 1.08)
					x_palm.append(_make_xform(px, py, pz, ang + PI, Vector3.ONE * (th * s_palm), rng.randf_range(-0.12, 0.12), rng.randf_range(-0.12, 0.12)))
				for ri in range(8):
					var ang := (float(ri) / 8.0) * TAU + 0.2
					var rx := cx + cos(ang) * rng.randf_range(1.18, 1.48)
					var rz := cz + sin(ang) * rng.randf_range(1.18, 1.48)
					var ry := minf(terrain_height(rx, rz), WATER_Y + 0.08) - 0.04
					x_reed.append(_make_xform(rx, ry, rz, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.38, 0.55) * s_reed)))

			"coastal_cove":
				# Golden sandy cove with 4 leaning coastal palms on upper berm & shoreline rocks!
				for pi in range(4):
					var ang := lerpf(-0.9, 0.9, float(pi) / 3.0) - 0.75
					var px := cx + cos(ang) * rng.randf_range(1.4, 2.1) + 0.45
					var pz := cz + sin(ang) * rng.randf_range(1.4, 2.1) - 0.45
					var py := terrain_height(px, pz)
					if py > 0.12:
						x_palm.append(_make_xform(px, py - 0.04, pz, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.72, 1.02) * s_palm)))
				for bp in _sample_hex_disk_points(cx, cz, 5, 2.30, 0.75, rng, 1.0):
					var gy := terrain_height(bp.x, bp.y) - 0.08
					x_coast_rock.append(_make_xform(bp.x, gy, bp.y, rng.randf_range(0, TAU), Vector3.ONE * (rng.randf_range(0.32, 0.52) * s_coast)))

	# Commit ALL GPU-instanced MultiMesh batches!
	var oak_rules := {"trunk": _mat_cache["bark_oak"], "cards": _mat_cache["leaf_oak"], "core": _mat_cache["core_oak"]}
	var birch_rules := {"trunk": _mat_cache["bark_birch"], "cards": _mat_cache["leaf_birch"], "core": _mat_cache["core_birch"]}
	var pine_rules := {"trunk": _mat_cache["bark_oak"], "cards": _mat_cache["leaf_pine"], "core": _mat_cache["core_pine"]}
	var palm_rules := {"trunk": _mat_cache["bark_palm"], "frond": _mat_cache["palm_frond"]}
	var jungle_rules := {"trunk": _mat_cache["bark_oak"], "cards": _mat_cache["leaf_jungle"], "core": _mat_cache["core_jungle"]}
	var swamp_rules := {"trunk": _mat_cache["bark_swamp"], "cards": _mat_cache["leaf_swamp"], "core": _mat_cache["core_swamp"]}
	var flower_a_rules := {"stem": _mat_cache["prop_flower_stem"], "leaf": _mat_cache["prop_flower_stem"], "petal": _mat_cache["prop_flower_a"], "flower": _mat_cache["prop_flower_a"], "*": _mat_cache["prop_flower_a"]}
	var flower_b_rules := {"stem": _mat_cache["prop_flower_stem"], "leaf": _mat_cache["prop_flower_stem"], "petal": _mat_cache["prop_flower_b"], "flower": _mat_cache["prop_flower_b"], "*": _mat_cache["prop_flower_b"]}
	var lily_rules := {"lotus": _mat_cache["prop_lotus"], "petal": _mat_cache["prop_lotus"], "flower": _mat_cache["prop_lotus"], "*": _mat_cache["prop_lilypad"]}
	var reed_rules := {"cattail": _mat_cache["prop_cattail"], "head": _mat_cache["prop_cattail"], "*": _mat_cache["prop_reed"]}
	var vine_rules := {"grape": _mat_cache["prop_grape"], "berry": _mat_cache["prop_grape"], "wood": _mat_cache["prop_vine_wood"], "trunk": _mat_cache["prop_vine_wood"], "stake": _mat_cache["prop_vine_wood"], "*": _mat_cache["prop_vine_leaf"]}

	_create_multimesh_batch("tree_stylized_oak_a.glb", x_oak_a, oak_rules, true)
	_create_multimesh_batch("tree_stylized_oak_b.glb", x_oak_b, oak_rules, true)
	_create_multimesh_batch("tree_stylized_birch.glb", x_birch, birch_rules, true)
	_create_multimesh_batch("tree_stylized_pine.glb",  x_pine,  pine_rules,  true)
	_create_multimesh_batch("palm_tropical.glb",       x_palm,  palm_rules,  true)
	_create_multimesh_batch("tree_stylized_oak_a.glb", x_jungle, jungle_rules, true)
	_create_multimesh_batch("tree_stylized_birch.glb", x_swamp, swamp_rules, true)
	_create_multimesh_batch("wheat_stalk_clump.glb",   x_wheat, {"*": _mat_cache["wheat"]}, false)
	_create_multimesh_batch("glacier_ice_spire.glb",   x_glacier, {"*": _mat_cache["glacier_ice"]}, false)
	_create_multimesh_batch("gold_crystal_rock.glb",   x_gold,  {"gold": _mat_cache["gold_vein"], "crystal": _mat_cache["gold_vein"]}, false)
	_create_multimesh_batch("wild_grapevine.glb",      x_vine,  vine_rules, false)
	_create_multimesh_batch("wildflower_clump_a.glb",  x_flower_a, flower_a_rules, false)
	_create_multimesh_batch("wildflower_clump_b.glb",  x_flower_b, flower_b_rules, false)
	_create_multimesh_batch("fern_stylized.glb",       x_fern,  {"*": _mat_cache["prop_fern"]}, false)
	_create_multimesh_batch("cattail_reed.glb",        x_reed,  reed_rules, false)
	_create_multimesh_batch("lilypad_lotus.glb",       x_lily,  lily_rules, false)
	_create_multimesh_batch("grass_tuft_3d.glb",       x_grass, {}, false)
	_create_multimesh_batch("namaqualand_boulder_02.glb", x_boulder_a, {}, false)
	_create_multimesh_batch("coast_rocks_01.glb",      x_coast_rock, {}, false)
	_create_multimesh_batch("river_pebble_cluster.glb", x_pebble, {}, false)

	print("[AnsatzD] Instanced miniature worlds: %d oaks, %d birches, %d pines, %d palms, %d jungle, %d swamp, %d wheat clumps" % [
		x_oak_a.size() + x_oak_b.size(), x_birch.size(), x_pine.size(),
		x_palm.size(), x_jungle.size(), x_swamp.size(), x_wheat.size()
	])


# ---------------------------------------------------------------------------
# Subtle Drifting Sun Motes over the Mini-Continent
# ---------------------------------------------------------------------------
func _build_drifting_sun_motes() -> void:
	var count := 64
	sun_motes_mm = MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var qm := QuadMesh.new()
	qm.size = Vector2(0.08, 0.08)
	mm.mesh = qm
	mm.instance_count = count
	var rng := RandomNumberGenerator.new()
	rng.seed = 777
	_mote_base_pos.resize(count)
	_mote_phase.resize(count)
	for i in range(count):
		var mx := rng.randf_range(-14.0, 14.0)
		var mz := rng.randf_range(-11.0, 11.0)
		var my := maxf(terrain_height(mx, mz), 0.2) + rng.randf_range(0.6, 3.2)
		_mote_base_pos[i] = Vector3(mx, my, mz)
		_mote_phase[i] = rng.randf_range(0.0, TAU)
		mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, _mote_base_pos[i]))
	sun_motes_mm.multimesh = mm
	sun_motes_mm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	sun_motes_mm.material_override = _make_shader_mat("res://shaders/aaa_sun_motes.gdshader", {})
	add_child(sun_motes_mm)


# ---------------------------------------------------------------------------
# Camera, Orbit Controls, Click-to-Select Hex & German/English HUD
# ---------------------------------------------------------------------------
func _build_camera() -> void:
	cam = Camera3D.new()
	cam.near = 0.25
	cam.far = 900.0
	cam.current = true
	add_child(cam)


func _apply_preset(preset_name: String, instant: bool = false) -> void:
	if not CAMERA_PRESETS.has(preset_name):
		return
	_active_preset = preset_name
	var p: Dictionary = CAMERA_PRESETS[preset_name]
	var pos: Vector3 = p["pos"]
	var tgt: Vector3 = p["target"]
	var diff := pos - tgt
	_target_focus = tgt
	_target_dist = diff.length()
	_target_yaw = atan2(diff.x, diff.z)
	_target_pitch = asin(clampf(diff.y / maxf(_target_dist, 0.01), -0.95, 0.95))
	_target_fov = float(p["fov"])
	if instant:
		_current_focus = _target_focus
		_current_dist = _target_dist
		_current_yaw = _target_yaw
		_current_pitch = _target_pitch
		_current_fov = _target_fov
		_update_camera_transform()
	_refresh_hud_text()


func _update_camera_transform() -> void:
	var horiz := cos(_current_pitch) * _current_dist
	var offset := Vector3(sin(_current_yaw) * horiz, sin(_current_pitch) * _current_dist, cos(_current_yaw) * horiz)
	cam.position = _current_focus + offset
	cam.look_at(_current_focus, Vector3.UP)
	cam.fov = _current_fov


func _build_hud() -> void:
	_hud_layer = CanvasLayer.new()
	add_child(_hud_layer)

	_hud_panel = PanelContainer.new()
	_hud_panel.position = Vector2(20, 18)
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.06, 0.09, 0.14, 0.78)
	sb.border_color = Color(0.88, 0.78, 0.48, 0.65)
	sb.set_border_width_all(1)
	sb.set_corner_radius_all(8)
	sb.content_margin_left = 14
	sb.content_margin_right = 14
	sb.content_margin_top = 10
	sb.content_margin_bottom = 10
	_hud_panel.add_theme_stylebox_override("panel", sb)
	_hud_layer.add_child(_hud_panel)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 4)
	_hud_panel.add_child(vbox)

	var title := Label.new()
	title.text = "CIVITAS 3 · ANSATZ D — 5×5 MINIATURE WORLDS (HEX R = 3.2m)"
	title.add_theme_color_override("font_color", Color(0.98, 0.89, 0.62))
	title.add_theme_font_size_override("font_size", 15)
	vbox.add_child(title)

	_hud_hex_label = Label.new()
	_hud_hex_label.text = "Klicke auf ein Hex-Feld / Click any hex to inspect its miniature world"
	_hud_hex_label.add_theme_color_override("font_color", Color(0.92, 0.96, 1.0))
	_hud_hex_label.add_theme_font_size_override("font_size", 14)
	vbox.add_child(_hud_hex_label)

	_hud_status_label = Label.new()
	_hud_status_label.add_theme_color_override("font_color", Color(0.76, 0.84, 0.92))
	_hud_status_label.add_theme_font_size_override("font_size", 12)
	vbox.add_child(_hud_status_label)
	_refresh_hud_text()


func _refresh_hud_text() -> void:
	if not _hud_status_label:
		return
	var lbl := str(CAMERA_PRESETS[_active_preset]["label"])
	var grid_str := "ON" if _hex_grid_enabled else "OFF"
	_hud_status_label.text = "[1-4] %s  |  [G] Hex Grid: %s  |  [WASD/Drag/Wheel] Orbit  |  %.0f FPS" % [lbl, grid_str, _display_fps]
	if _hud_hex_label and not _selected_hex.is_empty():
		_hud_hex_label.text = "HEX (%d,%d) · %s / %s" % [
			int(_selected_hex["q"]), int(_selected_hex["r"]),
			str(_selected_hex["name_de"]), str(_selected_hex["name_en"])
		]


func _try_pick_hex(screen_pos: Vector2) -> void:
	var ro := cam.project_ray_origin(screen_pos)
	var rd := cam.project_ray_normal(screen_pos)
	if absf(rd.y) < 0.001:
		return
	# Ray-march quickly to intersect sculpted terrain heightfield
	var hit := Vector3.ZERO
	var found := false
	for step in range(1, 140):
		var t := float(step) * 0.45
		var p := ro + rd * t
		var th := terrain_height(p.x, p.z)
		if p.y <= th:
			hit = p
			found = true
			break
	if not found:
		var t0 := (0.4 - ro.y) / rd.y
		if t0 > 0.0:
			hit = ro + rd * t0
	var qr := world_to_hex_qr(hit.x, hit.z)
	var key := "%d,%d" % [qr.x, qr.y]
	if _hex_map.has(key):
		_selected_hex = _hex_map[key]
		if terrain_mat:
			terrain_mat.set_shader_parameter("selected_hex_qr", Vector2(float(qr.x), float(qr.y)))
		_refresh_hud_text()


func _unhandled_input(event: InputEvent) -> void:
	if auto_quit:
		return
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_1: _apply_preset("wide")
			KEY_2: _apply_preset("mid")
			KEY_3: _apply_preset("heartland")
			KEY_4: _apply_preset("south")
			KEY_G:
				_hex_grid_enabled = not _hex_grid_enabled
				_refresh_hud_text()
			KEY_H:
				_hud_visible = not _hud_visible
				if _hud_layer:
					_hud_layer.visible = _hud_visible
			KEY_ESCAPE:
				get_tree().quit()
	elif event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				_mouse_down_pos = mb.position
				_mouse_dragged = false
				if mb.shift_pressed:
					_is_panning = true
				else:
					_is_orbiting = true
			else:
				_is_orbiting = false
				_is_panning = false
				if not _mouse_dragged and mb.position.distance_to(_mouse_down_pos) < 6.0:
					_try_pick_hex(mb.position)
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			_is_orbiting = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_MIDDLE:
			_is_panning = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_target_dist = clampf(_target_dist * 0.88, 7.0, 62.0)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_target_dist = clampf(_target_dist * 1.12, 7.0, 62.0)
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if mm.position.distance_to(_mouse_down_pos) > 5.0:
			_mouse_dragged = true
		if _is_orbiting:
			_target_yaw -= mm.relative.x * 0.0055
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0055, 0.22, 1.38)
		elif _is_panning:
			var pan_sc := _current_dist * 0.0018
			var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
			var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
			_target_focus -= right * mm.relative.x * pan_sc
			_target_focus += fwd * mm.relative.y * pan_sc
			_target_focus.x = clampf(_target_focus.x, -16.0, 16.0)
			_target_focus.z = clampf(_target_focus.z, -14.0, 14.0)


func _process(delta: float) -> void:
	_elapsed_time += delta

	# Smooth keyboard pan/rotate
	if not auto_quit:
		var pan_spd := _current_dist * 0.65 * delta
		var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
		var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
		if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP):
			_target_focus += fwd * pan_spd
		if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN):
			_target_focus -= fwd * pan_spd
		if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT):
			_target_focus += right * pan_spd
		if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT):
			_target_focus -= right * pan_spd
		if Input.is_key_pressed(KEY_Q):
			_target_yaw -= 1.2 * delta
		if Input.is_key_pressed(KEY_E):
			_target_yaw += 1.2 * delta

	var damp := 1.0 - exp(-9.5 * delta)
	_current_focus = _current_focus.lerp(_target_focus, damp)
	_current_yaw = lerpf(_current_yaw, _target_yaw, damp)
	_current_pitch = lerpf(_current_pitch, _target_pitch, damp)
	_current_dist = lerpf(_current_dist, _target_dist, damp)
	_current_fov = lerpf(_current_fov, _target_fov, damp)
	_update_camera_transform()

	# Smooth Hex Grid fade
	var target_grid := 0.32 if _hex_grid_enabled else 0.0
	if absf(_hex_grid_current - target_grid) > 0.001:
		_hex_grid_current = lerpf(_hex_grid_current, target_grid, damp)
		if terrain_mat:
			terrain_mat.set_shader_parameter("hex_grid_alpha", _hex_grid_current)

	# Gentle floating sun motes
	if sun_motes_mm and sun_motes_mm.multimesh:
		var mm := sun_motes_mm.multimesh
		for i in range(_mote_base_pos.size()):
			var b := _mote_base_pos[i]
			var ph := _mote_phase[i]
			var pos := b + Vector3(sin(_elapsed_time * 0.4 + ph) * 0.35, sin(_elapsed_time * 0.65 + ph) * 0.22, cos(_elapsed_time * 0.35 + ph) * 0.35)
			mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, pos))

	# FPS readout
	_fps_accum += delta
	_fps_frames += 1
	if _fps_accum >= 0.4:
		_display_fps = float(_fps_frames) / _fps_accum
		_fps_accum = 0.0
		_fps_frames = 0
		_refresh_hud_text()

	# Automated CLI Screenshot & Telemetry Capture
	if auto_quit:
		_step_capture()


func _step_capture() -> void:
	var now_usec := Time.get_ticks_usec()
	var dt_ms := float(now_usec - _last_usec) / 1000.0
	_last_usec = now_usec

	if _shot_idx >= CAPTURE_PRESETS.size():
		var tel_path := capture_dir.path_join("telemetry.json")
		var tf := FileAccess.open(tel_path, FileAccess.WRITE)
		if tf:
			tf.store_string(JSON.stringify(_telemetry, "  "))
			tf.close()
		print("[AnsatzD] Capture complete! Telemetry saved to " + tel_path)
		get_tree().quit()
		return

	if _frame_in_shot == 0:
		var shot: Dictionary = CAPTURE_PRESETS[_shot_idx]
		_apply_preset(shot["preset"], true)
		_frame_times_ms.clear()

	_frame_in_shot += 1
	if _frame_in_shot > WARMUP_FRAMES:
		_frame_times_ms.append(dt_ms)

	if _frame_in_shot >= WARMUP_FRAMES + SAMPLE_FRAMES:
		var shot: Dictionary = CAPTURE_PRESETS[_shot_idx]
		var out_png := capture_dir.path_join(str(shot["file"]) + ".png")
		var img := get_viewport().get_texture().get_image()
		if img:
			img.save_png(out_png)
		var sum_ms := 0.0
		for ms in _frame_times_ms:
			sum_ms += ms
		var avg_ms := sum_ms / maxf(float(_frame_times_ms.size()), 1.0)
		var avg_fps := 1000.0 / maxf(avg_ms, 0.01)
		_telemetry["shots"][str(shot["preset"])] = {
			"file": out_png,
			"avg_ms": snappedf(avg_ms, 0.01),
			"avg_fps": snappedf(avg_fps, 0.1),
		}
		print("[AnsatzD] Captured %s | %.1f FPS (%.2f ms)" % [out_png, avg_fps, avg_ms])
		_shot_idx += 1
		_frame_in_shot = 0
