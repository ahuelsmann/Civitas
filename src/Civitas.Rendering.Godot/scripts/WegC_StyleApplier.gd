extends RefCounted

# Civitas #115 + #124 + #120 — Weg C Painterly Art Style, AAA Graphics & Dynamic Seasons/Weather
# - SSIL subtle color-bleeding + grounded SSAO contact shadows & crisp directional shadow bias (#124-2)
# - Coherent drifting cloud shadows + peripheral cloud banks with Soft Focus & Settlement Clear-Mask (#124-1)
# - Global wind wave field boost + non-blinding SSS + distance-only Painterly Aerial Perspective (#124-3/4/6)
# - Micro-storytelling particle magic: Warm Glowing Fireflies (Sunset/Night), Cherry Petals & Autumn Maple Leaves,
#   Geyser Steam Plumes, Volcanic Embers & Expanding Water Ripples (#124-7)
# - 4 Seasons (Frühling / Sommer / Herbst / Winter) & Peripheral Dynamic Weather (Klar / Schauer / Schnee / Sturm) (#120)

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

var sun: DirectionalLight3D
var sky_fill: DirectionalLight3D
var world_env: WorldEnvironment
var cam_attrs: CameraAttributesPractical

var _is_large_map: bool = true
var _is_24x24_map: bool = false
var _is_32x32_map: bool = false
var _is_exoplanet: bool = false
var _is_mars: bool = false
var _is_moon: bool = false
var _is_europa: bool = false
var _is_titan: bool = false
var _exo_profile: Dictionary = {}
var _time_mode: String = "day"       # "day" | "sunset" | "night"
var _season_mode: String = "summer"  # "spring" | "summer" | "autumn" | "winter"
var _weather_mode: String = "clear"  # "clear" | "rain" | "snow" | "storm"
var _time_blend_done: bool = true
var _time_blend_rate: float = 1.8
var _target_tod: Dictionary = {}
var _current_tod: Dictionary = {}
var _season_blend_done: bool = true
var _season_blend_rate: float = 1.8
var _target_season_state: Dictionary = {}
var _current_season_state: Dictionary = {}

var _clear_focus_xz: Vector2 = Vector2(0.0, -14.0)
var _clear_radius: float = 19.0
var _settlement_clear_zones: Array = [
	Vector4(0.0, 0.0, 12.0, 0.0),
	Vector4(0.0, 0.0, 12.0, 0.0),
	Vector4(0.0, 0.0, 12.0, 0.0),
	Vector4(0.0, 0.0, 12.0, 0.0),
]

var _terrain_mat: ShaderMaterial
var _ocean_mat: ShaderMaterial
var _mars_horizon_mat: ShaderMaterial
var _wheat_mat: ShaderMaterial
var _foliage_mats: Dictionary = {}
var _geology_mats: Array[ShaderMaterial] = []
var _wind_prop_mats: Array[ShaderMaterial] = []

var _peripheral_cloud_mat: ShaderMaterial
var _peripheral_cloud_mmi: MultiMeshInstance3D
var _peripheral_cloud_mm: MultiMesh
var _peripheral_clouds: Array[Dictionary] = []

var _diorama_cloud_mat: ShaderMaterial
var _diorama_cloud_mmi: MultiMeshInstance3D
var _diorama_cloud_mm: MultiMesh
var _diorama_curtain_mat: ShaderMaterial
var _diorama_curtain_mmi: MultiMeshInstance3D
var _diorama_curtain_mm: MultiMesh
var _diorama_cloud_clusters: Array[Dictionary] = []
var _aura_world_half_x: float = 105.0
var _aura_world_half_z: float = 92.0
var _aura_clear_zones: Dictionary = {} # id -> {"pos": Vector2, "radius": float} for future cities, land units & ships!
var _aura_wind_dir: Vector2 = Vector2(0.86, -0.51).normalized()
var _aura_camera_dist: float = 115.0
var _aura_zoom_part_weight: float = 0.0
var _lightning_bolts: Array[Dictionary] = []
var _lightning_mat: ShaderMaterial
var _lightning_cooldown: float = 0.75
var _lightning_light_boost: float = 0.0
var _lightning_rng := RandomNumberGenerator.new()
var on_thunder_strike: Callable

var _pollen_mat: StandardMaterial3D
var _pollen_mmi: MultiMeshInstance3D
var _pollen_mm: MultiMesh
var _pollen_seeds: Array[Dictionary] = []

var _firefly_mat: ShaderMaterial
var _firefly_mmi: MultiMeshInstance3D
var _firefly_mm: MultiMesh
var _firefly_seeds: Array[Dictionary] = []

var _soaring_birds_mat: ShaderMaterial
var _soaring_birds_mmi: MultiMeshInstance3D
var _soaring_birds_mm: MultiMesh

var _mosquito_mat: ShaderMaterial
var _mosquito_mmi: MultiMeshInstance3D
var _mosquito_mm: MultiMesh

var _petal_mmi: MultiMeshInstance3D
var _petal_mm: MultiMesh
var _petal_seeds: Array[Dictionary] = []

var _geyser_mmi: MultiMeshInstance3D
var _geyser_mm: MultiMesh
var _geyser_seeds: Array[Dictionary] = []

var _ember_mmi: MultiMeshInstance3D
var _ember_mm: MultiMesh
var _ember_seeds: Array[Dictionary] = []

var _ripple_mmi: MultiMeshInstance3D

var _rain_mat: ShaderMaterial
var _rain_mmi: MultiMeshInstance3D
var _rain_mm: MultiMesh
var _rain_drops: Array[Dictionary] = []

var _snow_mat: ShaderMaterial
var _snow_mmi: MultiMeshInstance3D
var _snow_mm: MultiMesh
var _snow_flakes: Array[Dictionary] = []

var _night_stars_mmi: MultiMeshInstance3D
var _sunbeam_mmi: MultiMeshInstance3D
var _valley_mist_mmi: MultiMeshInstance3D
var _horizon_thunder_mmi: MultiMeshInstance3D
var _horizon_thunder_mat: ShaderMaterial
var _lunar_earthrise_root: Node3D
var _europa_jupiter_root: Node3D
var _titan_saturn_root: Node3D

# Civitas #120 — Nature's Fury Trio: Tornados (Windhosen), Ocean Hurricane (Orkan) & Active Volcanoes
var _tornado_mat: ShaderMaterial
var _tornado_mmi: MultiMeshInstance3D
var _tornado_mm: MultiMesh
var _tornado_dust_mmi: MultiMeshInstance3D
var _tornado_dust_mm: MultiMesh
var _tornado_tracks: Array[Dictionary] = []

var _hurricane_mat: ShaderMaterial
var _hurricane_mi: MeshInstance3D
var _hurricane_base_pos: Vector3 = Vector3(-46.0, 9.2, -32.0)

var _volcano_plume_mat: ShaderMaterial
var _volcano_plume_mmi: MultiMeshInstance3D
var _volcano_plume_mm: MultiMesh
var _volcano_plume_seeds: Array[Dictionary] = []
var _volcano_glow_mmi: MultiMeshInstance3D
var _volcano_glow_mat: ShaderMaterial
var _volcano_lights: Array[OmniLight3D] = []


func build_environment(
	parent: Node3D,
	loader: BlueprintLoader = null,
	is_exoplanet: bool = false,
	is_mars: bool = false,
	is_moon: bool = false,
	is_europa: bool = false,
	is_titan: bool = false,
	exo_profile: Dictionary = {}
) -> void:
	_is_large_map = (loader != null and loader.width >= 10)
	_is_24x24_map = (loader != null and loader.width >= 20)
	_is_32x32_map = (loader != null and loader.width >= 28)
	_is_exoplanet = is_exoplanet
	_is_mars = is_mars
	_is_moon = is_moon
	_is_europa = is_europa
	_is_titan = is_titan
	_exo_profile = exo_profile

	var airless := is_moon or is_europa
	var no_earth_climate := is_mars or is_moon or is_europa or is_titan

	# 1. Cheerful, Luminous Morning Sun (or World-Specific Sun)
	sun = DirectionalLight3D.new()
	sun.name = "WegC_SpringMorningSun"
	if is_europa:
		sun.light_color = Color(0.86, 0.94, 1.00)
		sun.light_energy = 1.96
	elif is_titan:
		sun.light_color = Color(1.00, 0.78, 0.42)
		sun.light_energy = 1.72
	elif is_exoplanet and not exo_profile.is_empty():
		sun.light_color = exo_profile.get("sun_color", Color(1.0, 0.85, 0.74))
		sun.light_energy = 1.68
	else:
		sun.light_color = Color(1.0, 0.85, 0.74) if is_exoplanet else Color(1.0, 0.95, 0.85)
		sun.light_energy = 1.66 if is_exoplanet else 1.82
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL if _is_large_map else DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 210.0 if _is_32x32_map else (165.0 if _is_24x24_map else (96.0 if _is_large_map else 54.0))
	sun.shadow_bias = 0.075 if (airless or is_mars) else 0.028
	sun.shadow_normal_bias = 1.85 if (airless or is_mars) else 0.72
	sun.shadow_blur = 1.45 if airless else 1.65
	sun.rotation_degrees = Vector3(-26.0, 142.0, 0.0) if (is_exoplanet or is_titan) else Vector3(-32.0, 138.0, 0.0)
	parent.add_child(sun)

	# 2. Soft Ambient Shadow Bounce
	sky_fill = DirectionalLight3D.new()
	sky_fill.name = "WegC_LavenderSkyBounce"
	if is_europa:
		sky_fill.light_color = Color(0.28, 0.48, 0.78)
		sky_fill.light_energy = 0.34
	elif is_titan:
		sky_fill.light_color = Color(0.76, 0.48, 0.22)
		sky_fill.light_energy = 0.44
	elif is_exoplanet and not exo_profile.is_empty():
		sky_fill.light_color = exo_profile.get("sky_fill", Color(0.38, 0.52, 0.88))
		sky_fill.light_energy = 0.38
	else:
		sky_fill.light_color = Color(0.38, 0.52, 0.88) if is_exoplanet else Color(0.56, 0.68, 0.96)
		sky_fill.light_energy = 0.36 if is_exoplanet else 0.38
	sky_fill.shadow_enabled = false
	sky_fill.rotation_degrees = Vector3(-52.0, -42.0, 0.0)
	parent.add_child(sky_fill)

	# 3. Serene Painterly Panorama Sky
	var sky := Sky.new()
	if is_mars or airless:
		var sky_mat := ProceduralSkyMaterial.new()
		sky_mat.sky_top_color = Color(0.002, 0.004, 0.014) if airless else Color(0.28, 0.54, 0.84)
		sky_mat.sky_horizon_color = Color(0.008, 0.016, 0.036) if is_europa else (Color(0.005, 0.008, 0.018) if is_moon else Color(0.90, 0.88, 0.82))
		sky_mat.ground_bottom_color = Color(0.004, 0.008, 0.020) if airless else Color(0.14, 0.38, 0.56)
		sky_mat.ground_horizon_color = Color(0.012, 0.022, 0.044) if airless else Color(0.62, 0.78, 0.86)
		sky_mat.sun_angle_max = 20.0
		sky_mat.sun_curve = 0.16
		sky.sky_material = sky_mat
	else:
		var sky_shader_mat := ShaderMaterial.new()
		sky_shader_mat.shader = load("res://shaders/wegC_sky.gdshader")
		if is_titan:
			sky_shader_mat.set_shader_parameter("sky_top_color", Color(0.46, 0.24, 0.07))
			sky_shader_mat.set_shader_parameter("sky_mid_color", Color(0.76, 0.46, 0.16))
			sky_shader_mat.set_shader_parameter("sky_horizon_color", Color(0.98, 0.74, 0.36))
			sky_shader_mat.set_shader_parameter("ground_bottom_color", Color(0.24, 0.12, 0.04))
			sky_shader_mat.set_shader_parameter("ground_horizon_color", Color(0.72, 0.46, 0.18))
			sky_shader_mat.set_shader_parameter("sun_halo_color", Color(1.00, 0.84, 0.48))
			sky_shader_mat.set_shader_parameter("cloud_wisp_color", Color(0.98, 0.78, 0.44))
		elif is_exoplanet and not exo_profile.is_empty():
			sky_shader_mat.set_shader_parameter("sky_top_color", exo_profile.get("sky_top", Color(0.12, 0.22, 0.54)))
			sky_shader_mat.set_shader_parameter("sky_mid_color", exo_profile.get("sky_mid", Color(0.34, 0.46, 0.78)))
			sky_shader_mat.set_shader_parameter("sky_horizon_color", exo_profile.get("sky_horizon", Color(0.84, 0.70, 0.84)))
			sky_shader_mat.set_shader_parameter("ground_bottom_color", exo_profile.get("ground_bottom", Color(0.06, 0.16, 0.38)))
			sky_shader_mat.set_shader_parameter("ground_horizon_color", exo_profile.get("ground_horizon", Color(0.42, 0.66, 0.80)))
			sky_shader_mat.set_shader_parameter("sun_halo_color", exo_profile.get("sun_halo", Color(1.00, 0.84, 0.78)))
			sky_shader_mat.set_shader_parameter("cloud_wisp_color", exo_profile.get("cloud_wisp", Color(0.98, 0.90, 0.96)))
		elif is_exoplanet:
			sky_shader_mat.set_shader_parameter("sky_top_color", Color(0.12, 0.22, 0.54))
			sky_shader_mat.set_shader_parameter("sky_mid_color", Color(0.34, 0.46, 0.78))
			sky_shader_mat.set_shader_parameter("sky_horizon_color", Color(0.84, 0.70, 0.84))
			sky_shader_mat.set_shader_parameter("ground_bottom_color", Color(0.06, 0.16, 0.38))
			sky_shader_mat.set_shader_parameter("ground_horizon_color", Color(0.42, 0.66, 0.80))
			sky_shader_mat.set_shader_parameter("sun_halo_color", Color(1.00, 0.84, 0.78))
			sky_shader_mat.set_shader_parameter("cloud_wisp_color", Color(0.98, 0.90, 0.96))
		else:
			sky_shader_mat.set_shader_parameter("sky_top_color", Color(0.18, 0.42, 0.78))
			sky_shader_mat.set_shader_parameter("sky_mid_color", Color(0.46, 0.70, 0.90))
			sky_shader_mat.set_shader_parameter("sky_horizon_color", Color(0.96, 0.90, 0.78))
			sky_shader_mat.set_shader_parameter("ground_bottom_color", Color(0.08, 0.22, 0.36))
			sky_shader_mat.set_shader_parameter("ground_horizon_color", Color(0.58, 0.74, 0.82))
			sky_shader_mat.set_shader_parameter("sun_halo_color", Color(1.00, 0.92, 0.72))
			sky_shader_mat.set_shader_parameter("cloud_wisp_color", Color(1.00, 0.97, 0.91))
		sky_shader_mat.set_shader_parameter("sun_halo_strength", 0.62 if is_titan else 0.74)
		sky_shader_mat.set_shader_parameter("cloud_wisp_strength", 0.24 if is_titan else 0.14)
		sky_shader_mat.set_shader_parameter("night_mix", 0.0)
		sky.sky_material = sky_shader_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.76, 0.50, 0.22) if is_titan else (Color(0.24, 0.38, 0.58) if is_europa else (Color(0.46, 0.64, 0.90) if is_exoplanet else Color(0.62, 0.73, 0.95)))
	env.ambient_light_sky_contribution = 0.68
	env.ambient_light_energy = 0.48 if is_titan else (0.34 if is_europa else (0.42 if is_exoplanet else 0.48))

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.96 if (is_exoplanet or is_titan) else 1.02
	env.tonemap_white = 6.0

	env.adjustment_enabled = true
	env.adjustment_brightness = 1.00 if (is_exoplanet or is_titan) else 1.03
	env.adjustment_contrast = 1.14
	env.adjustment_saturation = 1.24 if (is_exoplanet or is_titan) else 1.32

	# Grounded Contact Shadows via SSAO (#124-2)
	env.ssao_enabled = true
	env.ssao_radius = 0.92
	env.ssao_intensity = 1.24
	env.ssao_power = 1.35
	env.ssao_horizon = 0.06

	# Subtle, Radeon-860M-friendly SSIL for soft painterly color-bleeding (disabled on 32x32 for 35-45+ FPS!)
	env.ssil_enabled = not _is_32x32_map
	env.ssil_radius = 1.75
	env.ssil_intensity = 0.36
	env.ssil_sharpness = 0.94
	env.ssil_normal_rejection = 1.0

	# Keep SSR off on 24x24 for steady 40-50+ FPS on iGPU
	env.ssr_enabled = not _is_24x24_map
	env.ssr_max_steps = 6 if _is_large_map else 12
	env.ssr_fade_in = 0.16
	env.ssr_fade_out = 1.50
	env.ssr_depth_tolerance = 0.32

	env.glow_enabled = true
	env.glow_intensity = 0.22 if (is_europa or is_titan) else (0.18 if is_exoplanet else 0.15)
	env.glow_strength = 0.64
	env.glow_bloom = 0.12 if (is_europa or is_titan) else (0.10 if is_exoplanet else 0.09)
	env.glow_hdr_threshold = 1.08
	env.glow_hdr_scale = 1.5

	# Far-only depth fog (disabled on airless Moon & Europa; warm amber haze on Titan!)
	env.fog_enabled = not airless
	env.fog_mode = Environment.FOG_MODE_DEPTH
	if is_titan:
		env.fog_light_color = Color(0.88, 0.56, 0.22)
		env.fog_light_energy = 0.96
		env.fog_depth_begin = 95.0
		env.fog_depth_end = 265.0
		env.fog_depth_curve = 1.35
	elif is_mars:
		env.fog_light_color = Color(0.84, 0.56, 0.40)
		env.fog_light_energy = 0.94
		env.fog_depth_begin = 175.0
		env.fog_depth_end = 360.0
		env.fog_depth_curve = 1.45
	else:
		env.fog_light_color = exo_profile.get("fog_color", Color(0.56, 0.70, 0.86)) if (is_exoplanet and not exo_profile.is_empty()) else (Color(0.56, 0.70, 0.86) if is_exoplanet else Color(0.68, 0.78, 0.88))
		env.fog_light_energy = 0.92
		env.fog_depth_begin = 380.0 if _is_32x32_map else (240.0 if _is_24x24_map else (165.0 if _is_large_map else 100.0))
		env.fog_depth_end = 980.0 if _is_32x32_map else (640.0 if _is_24x24_map else (440.0 if _is_large_map else 300.0))
		env.fog_depth_curve = 1.65
	if no_earth_climate:
		_season_mode = "summer"
		_weather_mode = "clear"

	world_env = WorldEnvironment.new()
	world_env.name = "WegC_WorldEnvironment"
	world_env.environment = env
	parent.add_child(world_env)

	_current_tod = _get_tod_preset("day")
	_target_tod = _current_tod.duplicate()
	_time_mode = "day"
	_time_blend_done = true


func attach_tilt_shift_dof(cam: Camera3D) -> void:
	cam_attrs = CameraAttributesPractical.new()
	cam_attrs.exposure_multiplier = 1.0
	cam.attributes = cam_attrs
	update_dof_for_shot("wide")


func update_dof_for_shot(_preset_name: String) -> void:
	if cam_attrs == null:
		return
	# Maintainer Directive (Andreas): 100% razor-sharp foreground to horizon — ZERO Tilt-Shift / DoF blur!
	cam_attrs.dof_blur_far_enabled = false
	cam_attrs.dof_blur_near_enabled = false
	cam_attrs.dof_blur_amount = 0.0


func apply_stylized_palette(
	parent: Node3D,
	terrain_water: RefCounted,
	props: RefCounted,
	is_exoplanet: bool = false,
	is_mars: bool = false,
	is_moon: bool = false,
	is_europa: bool = false,
	is_titan: bool = false,
	exo_profile: Dictionary = {}
) -> void:
	_is_mars = is_mars
	_is_moon = is_moon
	_is_europa = is_europa
	_is_titan = is_titan
	if not exo_profile.is_empty():
		_exo_profile = exo_profile
	_foliage_mats.clear()
	_geology_mats.clear()
	_wind_prop_mats.clear()

	var airless := is_moon or is_europa

	# 1. Terrain Shader
	if terrain_water and terrain_water.terrain_mat:
		var tmat: ShaderMaterial = terrain_water.terrain_mat
		_terrain_mat = tmat
		tmat.shader = load("res://shaders/wegC_terrain.gdshader")
		tmat.set_shader_parameter("hex_grid_alpha", 0.0)
		tmat.set_shader_parameter("cloud_shadow_opacity", 0.0 if airless else (0.10 if (is_mars or is_titan) else 0.16))
		tmat.set_shader_parameter("cloud_drift_speed", 0.0 if airless else (0.28 if is_mars else 0.24))
		tmat.set_shader_parameter("caustics_intensity", 0.0 if (is_mars or airless or is_titan) else (0.52 if is_exoplanet else 0.45))
		tmat.set_shader_parameter("exoplanet_mix", 1.0 if is_exoplanet else 0.0)
		tmat.set_shader_parameter("mars_mix", 1.0 if is_mars else 0.0)
		tmat.set_shader_parameter("moon_mix", 1.0 if is_moon else 0.0)
		tmat.set_shader_parameter("europa_mix", 1.0 if is_europa else 0.0)
		tmat.set_shader_parameter("titan_mix", 1.0 if is_titan else 0.0)
		if is_exoplanet and not _exo_profile.is_empty():
			tmat.set_shader_parameter("exo_tint_a", _exo_profile.get("terrain_tint_a", Color(1.0, 1.0, 1.0)))
			tmat.set_shader_parameter("exo_tint_b", _exo_profile.get("terrain_tint_b", Color(1.0, 1.0, 1.0)))
		else:
			tmat.set_shader_parameter("exo_tint_a", Color(1.0, 1.0, 1.0))
			tmat.set_shader_parameter("exo_tint_b", Color(1.0, 1.0, 1.0))

	_mars_horizon_mat = terrain_water.mars_horizon_mat if (terrain_water and terrain_water.mars_horizon_mat) else null

	# 2. Ocean Shader
	if terrain_water and terrain_water.ocean_mat:
		var omat: ShaderMaterial = terrain_water.ocean_mat
		_ocean_mat = omat
		omat.shader = load("res://shaders/wegC_ocean.gdshader")
		if is_titan:
			# Titan: glossy dark-amber liquid methane lakes (Kraken Mare / Ligeia Mare) reflecting golden haze!
			omat.set_shader_parameter("shallow_tint", Color(0.64, 0.36, 0.10))
			omat.set_shader_parameter("shoal_sand", Color(0.84, 0.56, 0.22))
			omat.set_shader_parameter("mid_ocean", Color(0.32, 0.16, 0.05))
			omat.set_shader_parameter("deep_marine", Color(0.14, 0.07, 0.025))
			omat.set_shader_parameter("river_tint", Color(0.56, 0.32, 0.09))
			omat.set_shader_parameter("foam_color", Color(0.96, 0.78, 0.42))
			omat.set_shader_parameter("caustics_intensity", 0.10)
		elif is_exoplanet and not _exo_profile.is_empty():
			var sh: Color = _exo_profile.get("ocean_shallow", Color(0.12, 0.56, 0.62))
			var dp: Color = _exo_profile.get("ocean_deep", Color(0.04, 0.10, 0.28))
			var fm: Color = _exo_profile.get("ocean_foam", Color(0.82, 0.94, 0.98))
			omat.set_shader_parameter("shallow_tint", sh)
			omat.set_shader_parameter("shoal_sand", sh.lerp(Color(0.82, 0.68, 0.58), 0.45))
			omat.set_shader_parameter("mid_ocean", sh.lerp(dp, 0.55))
			omat.set_shader_parameter("deep_marine", dp)
			omat.set_shader_parameter("river_tint", sh.lightened(0.08))
			omat.set_shader_parameter("foam_color", fm)
			omat.set_shader_parameter("caustics_intensity", 0.48)
		elif is_exoplanet:
			omat.set_shader_parameter("shallow_tint", Color(0.12, 0.56, 0.62))
			omat.set_shader_parameter("shoal_sand", Color(0.64, 0.42, 0.46))
			omat.set_shader_parameter("mid_ocean", Color(0.06, 0.22, 0.44))
			omat.set_shader_parameter("deep_marine", Color(0.04, 0.10, 0.28))
			omat.set_shader_parameter("river_tint", Color(0.16, 0.60, 0.64))
			omat.set_shader_parameter("foam_color", Color(0.82, 0.94, 0.98))
			omat.set_shader_parameter("caustics_intensity", 0.46)
		else:
			# Humankind 2 archipelago palette: crisp golden-sand shoals, marshy teal shallows & deep atmospheric slate-blue ocean
			omat.set_shader_parameter("shallow_tint", Color(0.18, 0.46, 0.48))
			omat.set_shader_parameter("shoal_sand", Color(0.82, 0.70, 0.44))
			omat.set_shader_parameter("mid_ocean", Color(0.12, 0.25, 0.34))
			omat.set_shader_parameter("deep_marine", Color(0.07, 0.16, 0.25))
			omat.set_shader_parameter("river_tint", Color(0.18, 0.46, 0.50))
			omat.set_shader_parameter("foam_color", Color(0.92, 0.94, 0.90))
			omat.set_shader_parameter("caustics_intensity", 0.36)
		omat.set_shader_parameter("wave_amplitude", 0.035 if is_titan else 0.05)
		omat.set_shader_parameter("cloud_shadow_opacity", 0.10 if is_titan else 0.16)
		omat.set_shader_parameter("cloud_drift_speed", 0.18 if is_titan else 0.22)

	# 3. Swamp Water
	if terrain_water and is_instance_valid(terrain_water.swamp_water_mmi):
		var smat := StandardMaterial3D.new()
		smat.albedo_color = Color(0.18, 0.16, 0.46, 1.0) if is_exoplanet else Color(0.16, 0.44, 0.44, 1.0)
		smat.roughness = 0.44
		smat.metallic = 0.0
		smat.metallic_specular = 0.22
		terrain_water.swamp_water_mmi.material_override = smat

	# 4. Foliage, Wheat, Geology & Props
	var wegC_foliage_shader: Shader = load("res://shaders/wegC_foliage.gdshader")
	var wegC_wheat_shader: Shader = load("res://shaders/wegC_wheat.gdshader")
	var lavender_bounce := Color(0.38, 0.54, 0.88) if is_exoplanet else Color(0.46, 0.56, 0.82)

	if props and props._mat_cache is Dictionary:
		var mc: Dictionary = props._mat_cache
		for fk in ["oak_leaf", "birch_leaf", "cherry_leaf", "maple_leaf", "pine_leaf", "jungle_leaf", "swamp_leaf"]:
			if mc.get(fk) is ShaderMaterial:
				_foliage_mats[fk] = mc.get(fk)

		if is_exoplanet:
			var f_deep: Color = _exo_profile.get("foliage_deep", Color(0.08, 0.34, 0.36))
			var f_mid: Color = _exo_profile.get("foliage_mid", Color(0.14, 0.58, 0.52))
			var f_top: Color = _exo_profile.get("foliage_top", Color(0.34, 0.84, 0.72))
			var f_rim: Color = _exo_profile.get("foliage_rim", Color(0.74, 1.00, 0.94))
			_tune_foliage(mc.get("oak_leaf"), wegC_foliage_shader, f_deep, f_mid, f_top, f_rim, lavender_bounce)
			_tune_foliage(mc.get("birch_leaf"), wegC_foliage_shader,
				f_deep.lerp(Color(0.36, 0.14, 0.48), 0.55), f_mid.lerp(Color(0.62, 0.26, 0.72), 0.55), f_top.lerp(Color(0.88, 0.52, 0.92), 0.55),
				f_rim, lavender_bounce)
			_tune_foliage(mc.get("cherry_leaf"), wegC_foliage_shader,
				Color(0.64, 0.22, 0.46), Color(0.92, 0.44, 0.68), Color(1.00, 0.78, 0.88),
				Color(1.00, 0.94, 0.96), lavender_bounce)
			_tune_foliage(mc.get("maple_leaf"), wegC_foliage_shader,
				Color(0.56, 0.12, 0.34), Color(0.88, 0.22, 0.48), Color(1.00, 0.56, 0.62),
				Color(1.00, 0.86, 0.84), lavender_bounce)
			_tune_foliage(mc.get("pine_leaf"), wegC_foliage_shader,
				f_deep.darkened(0.18), f_mid.darkened(0.14), f_top.darkened(0.10),
				f_rim, lavender_bounce)
			_tune_foliage(mc.get("jungle_leaf"), wegC_foliage_shader, f_deep, f_mid, f_top, f_rim, lavender_bounce)
			_tune_foliage(mc.get("swamp_leaf"), wegC_foliage_shader,
				f_deep.lerp(Color(0.24, 0.18, 0.44), 0.5), f_mid.lerp(Color(0.42, 0.32, 0.66), 0.5), f_top.lerp(Color(0.62, 0.54, 0.86), 0.5),
				f_rim, lavender_bounce)

			_tune_bark(mc.get("bark_oak"), Color(0.34, 0.28, 0.42))
			_tune_bark(mc.get("bark_birch"), Color(0.82, 0.86, 0.94))
			_tune_bark(mc.get("bark_pine"), Color(0.28, 0.24, 0.38))

			if props.wheat_material:
				_wheat_mat = props.wheat_material
				props.wheat_material.shader = wegC_wheat_shader
				props.wheat_material.set_shader_parameter("stalk_base", Color(0.62, 0.28, 0.44))
				props.wheat_material.set_shader_parameter("ear_gold", Color(0.98, 0.64, 0.56))
				props.wheat_material.set_shader_parameter("ear_tip", Color(1.00, 0.86, 0.78))
				props.wheat_material.set_shader_parameter("cloud_shadow_opacity", 0.14)
				props.wheat_material.set_shader_parameter("cloud_drift_speed", 0.24)
		else:
			_apply_earth_foliage_palette_for_season(_season_mode, wegC_foliage_shader, lavender_bounce)

			_tune_bark(mc.get("bark_oak"), Color(0.36, 0.26, 0.18))
			_tune_bark(mc.get("bark_birch"), Color(0.82, 0.78, 0.72))
			_tune_bark(mc.get("bark_pine"), Color(0.28, 0.20, 0.16))

			if props.wheat_material:
				_wheat_mat = props.wheat_material
				props.wheat_material.shader = wegC_wheat_shader
				props.wheat_material.set_shader_parameter("stalk_base", Color(0.68, 0.48, 0.14))
				props.wheat_material.set_shader_parameter("ear_gold", Color(0.92, 0.74, 0.26))
				props.wheat_material.set_shader_parameter("ear_tip", Color(0.98, 0.90, 0.54))
				props.wheat_material.set_shader_parameter("cloud_shadow_opacity", 0.16)
				props.wheat_material.set_shader_parameter("cloud_drift_speed", 0.22)

		var exo_f := 1.0 if is_exoplanet else 0.0
		var mars_f := 1.0 if is_mars else 0.0
		for gk in ["geology_alpine", "geology_mesa", "geology_coast"]:
			if mc.get(gk) is ShaderMaterial:
				var gsm := mc.get(gk) as ShaderMaterial
				gsm.set_shader_parameter("exoplanet_mix", exo_f)
				gsm.set_shader_parameter("mars_mix", mars_f)
				gsm.set_shader_parameter("cloud_shadow_opacity", 0.12 if is_mars else 0.16)
				gsm.set_shader_parameter("cloud_drift_speed", 0.28 if is_mars else 0.22)
				_geology_mats.append(gsm)

		_tune_prop(mc.get("vine_green"), Color(0.20, 0.34, 0.16), Color(0.46, 0.72, 0.30), 0.82, 0.0, 0.0)
		_tune_prop(mc.get("vine_burgundy"), Color(0.26, 0.14, 0.16), Color(0.62, 0.16, 0.48), 0.72, 0.0, 0.02)
		_tune_prop(mc.get("flower_warm"), Color(0.32, 0.58, 0.26), Color(1.00, 0.88, 0.38), 0.78, 0.0, 0.14)
		_tune_prop(mc.get("flower_pink"), Color(0.30, 0.56, 0.28), Color(0.98, 0.56, 0.72), 0.78, 0.0, 0.14)
		_tune_prop(mc.get("flower_lavender"), Color(0.24, 0.42, 0.28), Color(0.66, 0.42, 0.98), 0.76, 0.0, 0.16)
		_tune_prop(mc.get("gold_crystal"), Color(0.90, 0.68, 0.20), Color(1.00, 0.90, 0.44), 0.24, 0.82, 0.32)
		_tune_prop(mc.get("marble_rock"), Color(0.80, 0.82, 0.86), Color(0.98, 0.98, 0.99), 0.54, 0.0, 0.04)
		_tune_prop(mc.get("copper_rock"), Color(0.62, 0.32, 0.20), Color(0.88, 0.54, 0.30), 0.48, 0.32, 0.08)
		_tune_prop(mc.get("ice_spire"), Color(0.76, 0.58, 0.58) if is_mars else Color(0.66, 0.84, 0.96), Color(0.98, 0.93, 0.91) if is_mars else Color(0.98, 0.99, 1.00), 0.34 if is_mars else 0.22, 0.0, 0.08 if is_mars else 0.10)
		_tune_prop(mc.get("lilypad"), Color(0.24, 0.56, 0.28), Color(0.50, 0.78, 0.38), 0.74, 0.0, 0.0)
		_tune_prop(mc.get("reed"), Color(0.34, 0.52, 0.26), Color(0.64, 0.48, 0.28), 0.84, 0.0, 0.0)
		_tune_prop(mc.get("fern"), Color(0.20, 0.48, 0.24), Color(0.44, 0.72, 0.34), 0.82, 0.0, 0.0)

		for wk in ["vine_green", "vine_burgundy", "flower_warm", "flower_pink", "flower_lavender", "lilypad", "reed", "fern"]:
			if mc.get(wk) is ShaderMaterial:
				_wind_prop_mats.append(mc.get(wk) as ShaderMaterial)

	# 5. Harmonize un-overridden GLB boulders
	var mm_container := parent.get_node_or_null("MiniatureWorldMultiMeshes")
	if mm_container:
		var lunar_stone_mat := _make_stylized_stone_mat(Color(0.24, 0.26, 0.32), Color(0.72, 0.75, 0.80))
		var creamy_stone_mat := _make_stylized_stone_mat(Color(0.54, 0.55, 0.64), Color(0.80, 0.78, 0.80))
		var mesa_stone_mat := _make_stylized_stone_mat(Color(0.68, 0.42, 0.30), Color(0.88, 0.64, 0.46))
		for child in mm_container.get_children():
			if not (child is MultiMeshInstance3D):
				continue
			var mmi := child as MultiMeshInstance3D
			if is_exoplanet and not _exo_profile.is_empty() and mmi.material_override is ShaderMaterial:
				var wsm := mmi.material_override as ShaderMaterial
				if wsm.shader and wsm.shader.resource_path.ends_with("wegC_wildlife_anim.gdshader"):
					var wt: Color = _exo_profile.get("wildlife_tint", Color(0.92, 1.14, 1.24))
					var we: float = float(_exo_profile.get("wildlife_emit", 0.24))
					wsm.set_shader_parameter("albedo_tint", Vector3(wt.r, wt.g, wt.b))
					wsm.set_shader_parameter("emission_strength", we)
					wsm.set_shader_parameter("rim_color", wt.lerp(Color.WHITE, 0.45))
			if mmi.material_override == null:
				if mmi.name.begins_with("MM_boulder_") or mmi.name.begins_with("MM_namaqualand"):
					if is_moon:
						mmi.material_override = lunar_stone_mat
					else:
						mmi.material_override = mesa_stone_mat if mmi.name.begins_with("MM_namaqualand") else creamy_stone_mat

	_push_clear_focus_uniforms()
	_apply_season_state()
	_apply_weather_state()


func spawn_atmospheric_magic(parent: Node3D, loader: BlueprintLoader) -> void:
	if _is_moon:
		# Airless Moon: pitch-black starry sky ALWAYS visible + glowing blue-white Earthrise hanging above the horizon!
		# ZERO weather, ZERO clouds, ZERO fog, ZERO pollen/fireflies/petals!
		_spawn_night_starfield(parent)
		if is_instance_valid(_night_stars_mmi):
			_night_stars_mmi.visible = true
		_spawn_lunar_earthrise(parent)
		_apply_season_state()
		_apply_weather_state()
		return
	if _is_europa:
		# Ice World Europa: pitch-black starry Jovian sky + banded Jupiter with Great Red Spot on the horizon + cryogeyser frost plumes!
		_spawn_night_starfield(parent)
		if is_instance_valid(_night_stars_mmi):
			_night_stars_mmi.visible = true
		_spawn_europa_jupiter(parent)
		_spawn_geyser_steam_and_volcanic_embers(parent, loader)
		_apply_season_state()
		_apply_weather_state()
		return
	if _is_titan:
		# Golden Titan: warm amber atmospheric haze + majestic ringed Saturn glowing softly on the horizon + golden haze motes!
		_spawn_titan_saturn(parent)
		_spawn_golden_pollen_motes(parent, loader)
		if _pollen_mat:
			_pollen_mat.albedo_color = Color(1.00, 0.78, 0.36, 0.52)
			_pollen_mat.emission = Color(0.96, 0.66, 0.24)
			_pollen_mat.emission_energy_multiplier = 0.72
		_apply_season_state()
		_apply_weather_state()
		return
	if _is_mars:
		# Mars: subtle floating dust motes & starry Martian night (ZERO valley mist, ZERO floating cloud banks, ZERO Earth fireflies/petals!)
		_spawn_golden_pollen_motes(parent, loader)
		if _pollen_mat:
			_pollen_mat.albedo_color = Color(0.92, 0.56, 0.36, 0.55)
			_pollen_mat.emission = Color(0.86, 0.48, 0.30)
			_pollen_mat.emission_energy_multiplier = 0.75
		_spawn_night_starfield(parent)
		_apply_season_state()
		_apply_weather_state()
		return
	_spawn_valley_mist_and_sunbeams(parent, loader)
	_spawn_peripheral_cloud_banks(parent, loader)
	_spawn_diorama_weather_clouds(parent, loader)
	_spawn_horizon_thunderclouds(parent, loader)
	# Legacy flat-disc hurricane swirl & tornado cones retired (looked artificial on the ocean surface!).
	_spawn_golden_pollen_motes(parent, loader)
	_spawn_warm_fireflies(parent, loader)
	_spawn_civitas1_soaring_birds(parent, loader)
	_spawn_tropical_mosquito_swarms(parent, loader)
	_spawn_blossom_petals_and_maple_leaves(parent, loader)
	_spawn_geyser_steam_and_volcanic_embers(parent, loader)
	_spawn_fish_water_ripples(parent, loader)
	_spawn_blue_hole_atoll(parent, loader)
	_spawn_peripheral_weather_precip(parent, loader)
	_spawn_night_starfield(parent)
	_apply_season_state()
	_apply_weather_state()


func set_clear_focus(focus_xz: Vector2, radius: float = 19.0) -> void:
	if _clear_focus_xz.distance_to(focus_xz) < 0.08 and absf(_clear_radius - radius) < 0.08:
		return
	_clear_focus_xz = focus_xz
	_clear_radius = radius
	_push_clear_focus_uniforms()


func set_camera_distance(dist: float) -> void:
	_aura_camera_dist = dist
	# Zoom-to-Mouse Cloud Dispersal:
	# Far overview (dist >= 115m) -> 0.0 (clouds drift naturally across the entire island!)
	# Zooming closer (115m -> 48m) -> 1.0 (clouds smoothly part & disperse away from the zoom focus!)
	var next_w := clampf((115.0 - dist) / (115.0 - 48.0), 0.0, 1.0)
	if absf(next_w - _aura_zoom_part_weight) > 0.005:
		_aura_zoom_part_weight = next_w
		if _diorama_cloud_mat:
			_diorama_cloud_mat.set_shader_parameter("clear_strength", _aura_zoom_part_weight)
		if _diorama_curtain_mat:
			_diorama_curtain_mat.set_shader_parameter("clear_strength", _aura_zoom_part_weight)


func set_settlement_clear_zones(zones: Array) -> void:
	for i in range(4):
		if i < zones.size() and zones[i] is Vector4:
			_settlement_clear_zones[i] = zones[i]
		else:
			_settlement_clear_zones[i] = Vector4(0.0, 0.0, 12.0, 0.0)
	_push_clear_focus_uniforms()


func register_clear_zone(zone_id: String, pos_xz: Vector2, radius: float = 16.0) -> void:
	# AURA Adaptive Weather System API: register any city, land unit, or ship so weather fronts steer around it!
	_aura_clear_zones[zone_id] = {"pos": pos_xz, "radius": maxf(radius, 8.0)}
	_sync_aura_shader_clear_zones()


func unregister_clear_zone(zone_id: String) -> void:
	if _aura_clear_zones.erase(zone_id):
		_sync_aura_shader_clear_zones()


func get_aura_status_summary() -> String:
	var zone_cnt := 1 + _aura_clear_zones.size() # 1 = active camera focus / selected hex
	return "AURA (Adaptiv · %d Schutzzone%s)" % [zone_cnt, "" if zone_cnt == 1 else "n"]


func _sync_aura_shader_clear_zones() -> void:
	var list: Array = []
	for z in _aura_clear_zones.values():
		if list.size() >= 4:
			break
		var p: Vector2 = z["pos"]
		list.append(Vector4(p.x, p.y, float(z["radius"]), 1.0))
	set_settlement_clear_zones(list)


func set_time_of_day(mode: String, instant: bool = false, cinematic: bool = false) -> void:
	var norm := mode.strip_edges().to_lower()
	if norm != "sunset" and norm != "night":
		norm = "day"
	_time_mode = norm
	_target_tod = _get_tod_preset(norm)
	_time_blend_rate = 0.22 if cinematic else 1.8
	if instant or _current_tod.is_empty():
		_current_tod = _target_tod.duplicate()
		_time_blend_done = true
		_apply_tod_state(_current_tod)
	else:
		_time_blend_done = false


func set_season(mode: String, instant: bool = false, cinematic: bool = false) -> void:
	if _is_mars or _is_moon or _is_europa or _is_titan:
		_season_mode = "summer"
		_current_season_state = _get_season_preset("summer")
		_target_season_state = _current_season_state.duplicate(true)
		_season_blend_done = true
		_apply_season_state_dict(_current_season_state)
		_apply_tod_state(_current_tod)
		return
	var norm := mode.strip_edges().to_lower()
	if norm != "spring" and norm != "autumn" and norm != "winter":
		norm = "summer"
	_season_mode = norm
	_target_season_state = _get_season_preset(norm)
	_season_blend_rate = 0.14 if cinematic else 1.8
	if instant or _current_season_state.is_empty():
		_current_season_state = _target_season_state.duplicate(true)
		_season_blend_done = true
		_apply_season_state_dict(_current_season_state)
		_apply_tod_state(_current_tod)
	else:
		_season_blend_done = false


func set_weather(mode: String, _instant: bool = false) -> void:
	if _is_mars or _is_moon or _is_europa or _is_titan:
		_weather_mode = "clear"
		_apply_tod_state(_current_tod)
		_apply_weather_state()
		return
	var norm := mode.strip_edges().to_lower()
	if norm != "rain" and norm != "snow" and norm != "storm":
		norm = "clear"
	_weather_mode = norm
	# Apply Time-of-Day FIRST, then Weather SECOND so storm fog, dark tempest sky & mood lighting are NEVER overwritten!
	_apply_tod_state(_current_tod)
	_apply_weather_state()
	if _weather_mode == "storm":
		# Guarantee an immediate dramatic lightning strike when entering Storm!
		_lightning_cooldown = 0.0


func update(elapsed_time: float, delta: float = 0.016) -> void:
	if not _time_blend_done and not _current_tod.is_empty() and not _target_tod.is_empty():
		var t := clampf(delta * _time_blend_rate, 0.0, 1.0)
		_lerp_tod_state(t)
		_apply_tod_state(_current_tod)
		if t >= 0.99 or (_current_tod["sun_rot"] as Vector3).distance_to(_target_tod["sun_rot"] as Vector3) < 0.04:
			_current_tod = _target_tod.duplicate()
			_apply_tod_state(_current_tod)
			_time_blend_done = true

	if not _season_blend_done and not _current_season_state.is_empty() and not _target_season_state.is_empty():
		var st_t := clampf(delta * _season_blend_rate, 0.0, 1.0)
		_lerp_season_state(st_t)
		_apply_season_state_dict(_current_season_state)
		var frost_diff := absf(float(_current_season_state["frost_mix"]) - float(_target_season_state["frost_mix"]))
		var grass_diff := (_current_season_state["grass_tint"] as Color).r - (_target_season_state["grass_tint"] as Color).r
		var oak_diff := (_current_season_state["oak_mid"] as Color).g - (_target_season_state["oak_mid"] as Color).g
		if st_t >= 0.99 or (frost_diff < 0.004 and absf(grass_diff) < 0.004 and absf(oak_diff) < 0.004):
			_current_season_state = _target_season_state.duplicate(true)
			_apply_season_state_dict(_current_season_state)
			_season_blend_done = true

	# Coherent drifting peripheral cloud banks (#124-1)
	if _peripheral_cloud_mm and is_instance_valid(_peripheral_cloud_mmi) and _peripheral_cloud_mmi.visible:
		var wind_mult := 1.65 if _weather_mode == "storm" else (1.25 if _weather_mode == "rain" else 1.0)
		for i in range(_peripheral_clouds.size()):
			var c: Dictionary = _peripheral_clouds[i]
			var base_pos: Vector3 = c["pos"]
			var sc: Vector3 = c["scale"]
			var yaw: float = c["yaw"]
			var spd: float = c["speed"]
			var ph: float = c["phase"]
			var dx := sin(elapsed_time * spd * wind_mult + ph) * 6.5
			var dz := cos(elapsed_time * spd * 0.72 * wind_mult + ph) * 4.2
			var dy := sin(elapsed_time * 0.35 + ph) * 0.35
			_peripheral_cloud_mm.set_instance_transform(
				i,
				Transform3D(Basis.from_euler(Vector3(0.0, yaw, 0.0)).scaled(sc), base_pos + Vector3(dx, dy, dz))
			)

	# AURA — Adaptives Wetter-System (AWS):
	# Cohesive, towering, slow-gliding 3D diorama weather fronts (bright sunlit cumulus banks +
	# brooding black-indigo supercell storm fronts) steering gracefully around focus, cities & units!
	if _diorama_cloud_mm and is_instance_valid(_diorama_cloud_mmi) and _diorama_cloud_mmi.visible and not _diorama_cloud_clusters.is_empty():
		var w_mult := 1.25 if _weather_mode == "storm" else (1.00 if _weather_mode == "rain" else 0.72)
		var is_clear_mode := (_weather_mode == "clear")
		var is_storm_mode := (_weather_mode == "storm")
		var puff_idx := 0
		var curt_idx := 0
		var storm_candidates: Array[int] = []
		var dt_step := clampf(delta, 0.001, 0.05)

		# Collect all active Clear-Zones (camera focus + registered cities/units/ships)
		var clear_zones: Array[Dictionary] = [{"pos": _clear_focus_xz, "radius": maxf(_clear_radius, 24.0)}]
		for cz in _aura_clear_zones.values():
			clear_zones.append(cz)

		for cl_i in range(_diorama_cloud_clusters.size()):
			var cl: Dictionary = _diorama_cloud_clusters[cl_i]
			var pos_xz: Vector2 = cl["pos_xz"]
			var spd: float = float(cl["speed"]) * w_mult
			var ph: float = float(cl["phase"])
			var is_dark: bool = bool(cl["is_dark"])

			# Calm, stately prevailing wind drift (SW -> NE) with slow dignified undulation
			var perp_wind := Vector2(-_aura_wind_dir.y, _aura_wind_dir.x)
			var vel := _aura_wind_dir * spd + perp_wind * sin(elapsed_time * 0.08 + ph) * (spd * 0.14)

			# Zoom-driven AURA Clear-Zone Steering:
			# In wide overview (_aura_zoom_part_weight ≈ 0), clouds drift naturally right across the land!
			# As the player zooms in toward the map, clouds actively part & disperse away from the focus!
			var min_clear_ratio := 10.0
			for cz_i in range(clear_zones.size()):
				var cz: Dictionary = clear_zones[cz_i]
				var z_weight := _aura_zoom_part_weight if cz_i == 0 else maxf(_aura_zoom_part_weight, 0.45)
				if z_weight <= 0.01:
					continue
				var z_pos: Vector2 = cz["pos"]
				var z_rad: float = float(cz["radius"])
				var avoid_r := z_rad * 1.85
				var offset := pos_xz - z_pos
				var dist := offset.length()
				if dist < avoid_r:
					min_clear_ratio = minf(min_clear_ratio, dist / maxf(z_rad, 1.0))
					var dir_out := offset.normalized() if dist > 0.1 else perp_wind
					var strength := pow(1.0 - dist / avoid_r, 1.25) * z_weight
					var side := 1.0 if (_aura_wind_dir.x * offset.y - _aura_wind_dir.y * offset.x) >= 0.0 else -1.0
					var tangent := Vector2(-dir_out.y, dir_out.x) * side
					vel += (dir_out * 2.1 + tangent * 1.45) * (maxf(spd * 4.5, 2.2) * strength)

			pos_xz += vel * dt_step

			if pos_xz.x > _aura_world_half_x:
				pos_xz.x -= _aura_world_half_x * 2.0
			elif pos_xz.x < -_aura_world_half_x:
				pos_xz.x += _aura_world_half_x * 2.0
			if pos_xz.y > _aura_world_half_z:
				pos_xz.y -= _aura_world_half_z * 2.0
			elif pos_xz.y < -_aura_world_half_z:
				pos_xz.y += _aura_world_half_z * 2.0
			cl["pos_xz"] = pos_xz

			var cy := float(cl["alt_y"]) + sin(elapsed_time * 0.22 + ph) * 0.20
			var center := Vector3(pos_xz.x, cy, pos_xz.y)
			cl["live_pos"] = center

			var fl := maxf(0.0, float(cl.get("flash", 0.0)) - dt_step * 3.8)
			cl["flash"] = fl

			# Allow dramatic 3D branching lightning strikes from ANY active dark storm front!
			if (is_dark or is_storm_mode) and is_storm_mode and min_clear_ratio > 0.35:
				storm_candidates.append(cl_i)

			var show_this := (not is_clear_mode) or (not is_dark)
			var eff_darkness := 0.96 if is_storm_mode else (0.05 if not is_dark else (0.72 if _weather_mode == "rain" else 0.36))
			var puffs: Array = cl["puffs"]
			for pf in puffs:
				if show_this:
					var off: Vector3 = pf["offset"]
					var storm_swell := 1.16 if is_storm_mode else (0.85 if is_clear_mode else 1.0)
					var sc: Vector3 = pf["scale"] * storm_swell
					_diorama_cloud_mm.set_instance_transform(
						puff_idx,
						Transform3D(Basis.IDENTITY.scaled(sc), center + off)
					)
				else:
					_diorama_cloud_mm.set_instance_transform(puff_idx, Transform3D(Basis.IDENTITY.scaled(Vector3.ZERO), center))
				_diorama_cloud_mm.set_instance_custom_data(puff_idx, Color(float(cl["seed"]), eff_darkness, fl, 1.0))
				puff_idx += 1

			if _diorama_curtain_mm and is_instance_valid(_diorama_curtain_mmi) and _diorama_curtain_mmi.visible:
				var curt_offsets: Array = cl["curtain_offsets"]
				var curt_h: float = cl["curtain_h"]
				var curt_w: float = cl["curtain_w"]
				var yaw_c: float = cl["curtain_yaw"]
				var curt_y := cy - 0.50 - curt_h * 0.5
				var show_curt := (not is_clear_mode) and (is_dark or is_storm_mode or _weather_mode == "snow")
				for co in curt_offsets:
					var c_off: Vector2 = co
					if show_curt:
						_diorama_curtain_mm.set_instance_transform(
							curt_idx,
							Transform3D(Basis.from_euler(Vector3(0.0, yaw_c, 0.0)).scaled(Vector3(curt_w, curt_h, 1.0)), Vector3(center.x + c_off.x, curt_y, center.z + c_off.y))
						)
					else:
						_diorama_curtain_mm.set_instance_transform(curt_idx, Transform3D(Basis.IDENTITY.scaled(Vector3.ZERO), center))
					curt_idx += 1

		# Step 3D lightning bolts, storm-sky flash, ground glint & synchronized rolling thunder
		_step_coastal_lightning(dt_step, is_storm_mode, storm_candidates)
		if _lightning_light_boost > 0.001:
			_lightning_light_boost = maxf(0.0, _lightning_light_boost - dt_step * 5.2)
			if is_instance_valid(sun):
				var base_e := float(_current_tod.get("sun_e", 1.35))
				sun.light_energy = base_e + _lightning_light_boost * 0.85
			if is_instance_valid(world_env) and world_env.environment and world_env.environment.sky and world_env.environment.sky.sky_material is ShaderMaterial:
				(world_env.environment.sky.sky_material as ShaderMaterial).set_shader_parameter("storm_flash", _lightning_light_boost * 1.15)

	# Daytime golden pollen motes
	if _pollen_mm and is_instance_valid(_pollen_mmi) and _pollen_mmi.visible:
		for i in range(_pollen_seeds.size()):
			var s: Dictionary = _pollen_seeds[i]
			var base: Vector3 = s["pos"]
			var ph: float = s["phase"]
			var spd: float = s["speed"]
			var sc: float = s["scale"]
			var x := base.x + sin(elapsed_time * spd + ph) * 0.65
			var y := base.y + sin(elapsed_time * (spd * 1.4) + ph * 1.7) * 0.28
			var z := base.z + cos(elapsed_time * (spd * 0.85) + ph * 1.2) * 0.65
			var pulse := sc * (0.78 + 0.28 * sin(elapsed_time * 2.2 + ph * 2.3))
			_pollen_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * pulse), Vector3(x, y, z)))

	# Warm Glowing Fireflies are now 100% GPU-animated via shaders/civitas1_fireflies.gdshader (0 CPU cost!)

	# Floating Cherry Blossom Petals & Autumn Maple Leaves (#124-7)
	if _petal_mm and is_instance_valid(_petal_mmi) and _petal_mmi.visible:
		for i in range(_petal_seeds.size()):
			var p: Dictionary = _petal_seeds[i]
			var base: Vector3 = p["pos"]
			var ph: float = p["phase"]
			var spd: float = p["speed"]
			var sc: float = p["scale"]
			var cycle := fmod(elapsed_time * spd * 0.24 + ph, 1.0)
			var y := base.y + (1.0 - cycle) * 2.2
			var x := base.x + sin(elapsed_time * spd + ph * 4.0) * 1.1 + cycle * 1.6
			var z := base.z + cos(elapsed_time * spd * 0.85 + ph * 3.0) * 0.9 + cycle * 0.8
			var rot := Vector3(elapsed_time * 1.8 + ph, elapsed_time * 2.2 + ph * 2.0, sin(elapsed_time * 2.6 + ph) * 0.8)
			_petal_mm.set_instance_transform(i, Transform3D(Basis.from_euler(rot).scaled(Vector3.ONE * sc), Vector3(x, y, z)))

	# Rising Geyser & Thermal Spring Steam Plumes with Rhythmic Pulse Cycles (#124-7 + #126)
	if _geyser_mm and is_instance_valid(_geyser_mmi) and _geyser_mmi.visible:
		for i in range(_geyser_seeds.size()):
			var g: Dictionary = _geyser_seeds[i]
			var base: Vector3 = g["pos"]
			var ph: float = g["phase"]
			var sc: float = g["scale"]
			var pulse := 0.62 + 0.38 * sin(elapsed_time * 0.58 + float(g.get("tile_phase", 0.0)))
			var cycle := fmod(elapsed_time * 0.34 + ph, 1.0)
			var y := base.y + cycle * (2.6 * pulse + 0.5)
			var drift := sin(elapsed_time * 0.9 + ph * 6.0) * 0.28 * cycle
			var puff_sc := sc * (0.50 + cycle * 1.15) * sin(cycle * PI) * pulse
			_geyser_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3(puff_sc, puff_sc * 0.85, puff_sc)), Vector3(base.x + drift, y, base.z + drift * 0.5)))

	# Rising Volcanic Embers — graceful parabolic ballistic eruptions (#120 + #124-7)
	if _ember_mm and is_instance_valid(_ember_mmi) and _ember_mmi.visible:
		for i in range(_ember_seeds.size()):
			var e: Dictionary = _ember_seeds[i]
			var base: Vector3 = e["pos"]
			var ph: float = e["phase"]
			var sc: float = e["scale"]
			var ang: float = e["ang"]
			var spread: float = e["spread"]
			var peak_h: float = e["peak_h"]
			var cycle := fmod(elapsed_time * 0.42 + ph, 1.0)
			# Parabolic arc: shoots up swiftly from caldera throat and arcs outward
			var y := base.y + sin(cycle * PI * 0.88) * peak_h
			var out_r := cycle * spread
			var x := base.x + cos(ang) * out_r + sin(elapsed_time * 2.1 + ph * 8.0) * 0.22 * cycle
			var z := base.z + sin(ang) * out_r + cos(elapsed_time * 1.8 + ph * 7.0) * 0.22 * cycle
			var s_now := sc * sin(cycle * PI)
			_ember_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * s_now), Vector3(x, y, z)))

	# Active Volcano Billowing Smoke Plumes & Pulsing Molten Crater Glow (#120)
	if _volcano_plume_mm and is_instance_valid(_volcano_plume_mmi) and _volcano_plume_mmi.visible:
		for i in range(_volcano_plume_seeds.size()):
			var vp: Dictionary = _volcano_plume_seeds[i]
			var base: Vector3 = vp["pos"]
			var ph: float = vp["phase"]
			var sc: float = vp["scale"]
			var rise_h: float = vp["rise_h"]
			var cycle := fmod(elapsed_time * 0.14 + ph, 1.0)
			var y := base.y + cycle * rise_h
			var drift_x := cycle * 2.8 + sin(elapsed_time * 0.65 + ph * 5.0) * 0.45 * cycle
			var drift_z := cycle * 1.6 + cos(elapsed_time * 0.55 + ph * 4.0) * 0.35 * cycle
			var puff_s := sc * (0.48 + cycle * 1.65)
			_volcano_plume_mm.set_instance_transform(
				i,
				Transform3D(Basis.IDENTITY.scaled(Vector3(puff_s, puff_s * 0.82, puff_s)), Vector3(base.x + drift_x, y, base.z + drift_z))
			)
			_volcano_plume_mm.set_instance_custom_data(i, Color(cycle, ph, 0.0, 1.0))

	if not _volcano_lights.is_empty():
		var lava_pulse := 0.82 + 0.22 * sin(elapsed_time * 2.9) + 0.10 * cos(elapsed_time * 5.3)
		var night_mul := 1.85 if _time_mode == "night" else (1.35 if _time_mode == "sunset" else 0.72)
		for vl in _volcano_lights:
			if is_instance_valid(vl):
				vl.light_energy = 2.8 * lava_pulse * night_mul
		if _volcano_glow_mat:
			_volcano_glow_mat.set_shader_parameter("glow_intensity", (2.2 + 1.6 * (night_mul - 0.72)) * lava_pulse)

	# Nature's Fury: Drifting 3D Tornados (Windhosen) & Rotating Ocean Hurricane (Orkan) during Sturm (#120)
	if _tornado_mm and is_instance_valid(_tornado_mmi) and _tornado_mmi.visible:
		for i in range(_tornado_tracks.size()):
			var tr: Dictionary = _tornado_tracks[i]
			var center: Vector3 = tr["center"]
			var rx: float = tr["rx"]
			var rz: float = tr["rz"]
			var spd: float = tr["speed"]
			var ph: float = tr["phase"]
			var h_col: float = tr["height"]
			var rad_col: float = tr["radius"]
			var ang := elapsed_time * spd + ph
			var tx := center.x + cos(ang) * rx
			var tz := center.z + sin(ang) * rz
			var ty := center.y
			_tornado_mm.set_instance_transform(
				i,
				Transform3D(Basis.IDENTITY.scaled(Vector3(rad_col, h_col, rad_col)), Vector3(tx, ty + h_col * 0.5, tz))
			)
			if _tornado_dust_mm and is_instance_valid(_tornado_dust_mmi):
				var spin_b := Basis.from_euler(Vector3(0.0, -elapsed_time * 3.8 + ph, 0.0)).scaled(Vector3(rad_col * 2.2, 0.65, rad_col * 2.2))
				_tornado_dust_mm.set_instance_transform(i, Transform3D(spin_b, Vector3(tx, ty + 0.16, tz)))

	if is_instance_valid(_hurricane_mi) and _hurricane_mi.visible:
		var hx := _hurricane_base_pos.x + sin(elapsed_time * 0.06) * 4.5
		var hz := _hurricane_base_pos.z + cos(elapsed_time * 0.045) * 3.5
		_hurricane_mi.position = Vector3(hx, _hurricane_base_pos.y + sin(elapsed_time * 0.32) * 0.25, hz)

	# Peripheral Rain Streaks (#120)
	if _rain_mm and is_instance_valid(_rain_mmi) and _rain_mmi.visible:
		var fall_spd := 18.0 if _weather_mode == "storm" else 13.5
		var slant_x := 2.6 if _weather_mode == "storm" else 1.4
		var slant_b := Basis.from_euler(Vector3(0.0, 0.0, -0.18 if _weather_mode == "storm" else -0.10))
		for i in range(_rain_drops.size()):
			var r: Dictionary = _rain_drops[i]
			var base: Vector3 = r["pos"]
			var ph: float = r["phase"]
			var h_span: float = r["span"]
			var sc: Vector3 = r["scale"]
			var frac := fmod(elapsed_time * (fall_spd / h_span) + ph, 1.0)
			var y := base.y + (1.0 - frac) * h_span
			var x := base.x + frac * slant_x
			_rain_mm.set_instance_transform(i, Transform3D(slant_b.scaled(sc), Vector3(x, y, base.z)))

	# Peripheral Northern Snow Flurries (#120)
	if _snow_mm and is_instance_valid(_snow_mmi) and _snow_mmi.visible:
		for i in range(_snow_flakes.size()):
			var sf: Dictionary = _snow_flakes[i]
			var base: Vector3 = sf["pos"]
			var ph: float = sf["phase"]
			var h_span: float = sf["span"]
			var sc: float = sf["scale"]
			var frac := fmod(elapsed_time * 0.14 + ph, 1.0)
			var y := base.y + (1.0 - frac) * h_span
			var x := base.x + sin(elapsed_time * 1.1 + ph * 9.0) * 1.4
			var z := base.z + cos(elapsed_time * 0.9 + ph * 7.0) * 1.1
			_snow_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), Vector3(x, y, z)))


func cleanup() -> void:
	_peripheral_clouds.clear()
	_peripheral_cloud_mm = null
	_peripheral_cloud_mmi = null
	_peripheral_cloud_mat = null
	_diorama_cloud_clusters.clear()
	_aura_clear_zones.clear()
	for lb in _lightning_bolts:
		var n: Node3D = lb.get("node", null)
		if is_instance_valid(n):
			n.queue_free()
	_lightning_bolts.clear()
	_lightning_mat = null
	_diorama_cloud_mm = null
	_diorama_cloud_mmi = null
	_diorama_cloud_mat = null
	_diorama_curtain_mm = null
	_diorama_curtain_mmi = null
	_diorama_curtain_mat = null
	_pollen_seeds.clear()
	_pollen_mm = null
	_pollen_mmi = null
	_pollen_mat = null
	_firefly_seeds.clear()
	_firefly_mm = null
	_firefly_mmi = null
	_firefly_mat = null
	_soaring_birds_mm = null
	_soaring_birds_mmi = null
	_soaring_birds_mat = null
	_mosquito_mm = null
	_mosquito_mmi = null
	_mosquito_mat = null
	_petal_seeds.clear()
	_petal_mm = null
	_petal_mmi = null
	_geyser_seeds.clear()
	_geyser_mm = null
	_geyser_mmi = null
	_ember_seeds.clear()
	_ember_mm = null
	_ember_mmi = null
	_ripple_mmi = null
	_rain_drops.clear()
	_rain_mm = null
	_rain_mmi = null
	_rain_mat = null
	_snow_flakes.clear()
	_snow_mm = null
	_snow_mmi = null
	_snow_mat = null
	_night_stars_mmi = null
	_sunbeam_mmi = null
	_valley_mist_mmi = null
	_horizon_thunder_mmi = null
	_horizon_thunder_mat = null
	_lunar_earthrise_root = null
	_europa_jupiter_root = null
	_titan_saturn_root = null
	_tornado_tracks.clear()
	_tornado_mm = null
	_tornado_mmi = null
	_tornado_mat = null
	_tornado_dust_mm = null
	_tornado_dust_mmi = null
	_hurricane_mi = null
	_hurricane_mat = null
	_volcano_plume_seeds.clear()
	_volcano_plume_mm = null
	_volcano_plume_mmi = null
	_volcano_plume_mat = null
	_volcano_glow_mmi = null
	_volcano_glow_mat = null
	_volcano_lights.clear()
	_terrain_mat = null
	_ocean_mat = null
	_mars_horizon_mat = null
	_wheat_mat = null
	_foliage_mats.clear()
	_geology_mats.clear()
	_wind_prop_mats.clear()
	if is_instance_valid(world_env):
		if world_env.get_parent() != null:
			world_env.get_parent().remove_child(world_env)
		world_env.free()
	sun = null
	sky_fill = null
	world_env = null
	cam_attrs = null


func detach(parent: Node3D, cam: Camera3D = null) -> void:
	if cam != null and cam.attributes == cam_attrs:
		cam.attributes = null
	if is_instance_valid(sun):
		if sun.get_parent() == null:
			sun.free()
		else:
			sun.queue_free()
	if is_instance_valid(sky_fill):
		if sky_fill.get_parent() == null:
			sky_fill.free()
		else:
			sky_fill.queue_free()
	if is_instance_valid(world_env):
		if world_env.get_parent() != null:
			world_env.get_parent().remove_child(world_env)
		world_env.free()
	for node_name in [
		"WegC_ValleyMist",
		"WegC_GoldenSunbeams",
		"WegC_PeripheralClouds",
		"WegC_DioramaWeatherClouds",
		"WegC_DioramaWeatherCurtains",
		"WegC_CoastalLightning_0",
		"WegC_CoastalLightning_1",
		"WegC_CoastalLightning_2",
		"WegC_CoastalLightning_3",
		"WegC_CoastalLightning_4",
		"WegC_GoldenPollenMotes",
		"WegC_Fireflies",
		"WegC_PetalsAndLeaves",
		"WegC_GeyserSteam",
		"WegC_VolcanicEmbers",
		"WegC_WaterRipples",
		"WegC_BlueHoleAtoll",
		"WegC_WeatherRain",
		"WegC_WeatherSnow",
		"WegC_NightStars",
		"WegC_HorizonThunderclouds",
		"WegC_LunarEarthrise",
		"WegC_EuropaJupiter",
		"WegC_TitanSaturn",
		"WegC_Tornados",
		"WegC_TornadoDustRings",
		"WegC_OceanHurricane",
		"WegC_VolcanoSmokePlume",
		"WegC_VolcanoCraterGlow",
		"WegC_VolcanoLights",
	]:
		var n := parent.get_node_or_null(node_name)
		if is_instance_valid(n):
			n.queue_free()
	cleanup()


func _push_clear_focus_uniforms() -> void:
	var mats: Array[ShaderMaterial] = []
	if _terrain_mat:
		mats.append(_terrain_mat)
	if _ocean_mat:
		mats.append(_ocean_mat)
	if _wheat_mat:
		mats.append(_wheat_mat)
	if _peripheral_cloud_mat:
		mats.append(_peripheral_cloud_mat)
	if _diorama_cloud_mat:
		mats.append(_diorama_cloud_mat)
	if _diorama_curtain_mat:
		mats.append(_diorama_curtain_mat)
	if _tornado_mat:
		mats.append(_tornado_mat)
	if _rain_mat:
		mats.append(_rain_mat)
	if _snow_mat:
		mats.append(_snow_mat)
	for fm in _foliage_mats.values():
		if fm is ShaderMaterial:
			mats.append(fm as ShaderMaterial)
	for gm in _geology_mats:
		mats.append(gm)

	for m in mats:
		m.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
		m.set_shader_parameter("clear_radius", _clear_radius)
		m.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)


func _apply_season_state() -> void:
	_current_season_state = _get_season_preset(_season_mode)
	_target_season_state = _current_season_state.duplicate(true)
	_season_blend_done = true
	_apply_season_state_dict(_current_season_state)


func _get_season_preset(season: String) -> Dictionary:
	match season:
		"spring":
			return {
				"grass_tint": Color(0.95, 1.08, 0.96),
				"snow_shift": 0.25,
				"frost_mix": 0.0,
				"oak_deep": Color(0.118, 0.200, 0.125), "oak_mid": Color(0.263, 0.400, 0.192), "oak_top": Color(0.490, 0.580, 0.282), "oak_rim": Color(0.96, 0.90, 0.62),
				"birch_deep": Color(0.18, 0.24, 0.12), "birch_mid": Color(0.40, 0.47, 0.21), "birch_top": Color(0.68, 0.70, 0.34), "birch_rim": Color(0.98, 0.92, 0.64),
				"cherry_deep": Color(0.44, 0.30, 0.33), "cherry_mid": Color(0.74, 0.58, 0.60), "cherry_top": Color(0.93, 0.86, 0.84), "cherry_rim": Color(1.00, 0.94, 0.92),
				"maple_deep": Color(0.16, 0.21, 0.10), "maple_mid": Color(0.36, 0.41, 0.17), "maple_top": Color(0.62, 0.58, 0.27), "maple_rim": Color(0.96, 0.88, 0.56),
			}
		"autumn":
			# Indian Summer Aerial Masterpiece (Andreas Photo 6): blazing scarlet, crimson, tangerine & burnished gold!
			return {
				"grass_tint": Color(1.18, 0.94, 0.70),
				"snow_shift": -0.25,
				"frost_mix": 0.0,
				"oak_deep": Color(0.32, 0.12, 0.06), "oak_mid": Color(0.74, 0.34, 0.10), "oak_top": Color(0.96, 0.64, 0.18), "oak_rim": Color(1.00, 0.88, 0.46),
				"birch_deep": Color(0.42, 0.22, 0.06), "birch_mid": Color(0.84, 0.56, 0.12), "birch_top": Color(1.00, 0.84, 0.26), "birch_rim": Color(1.00, 0.95, 0.58),
				"cherry_deep": Color(0.40, 0.10, 0.10), "cherry_mid": Color(0.78, 0.26, 0.14), "cherry_top": Color(0.96, 0.52, 0.22), "cherry_rim": Color(1.00, 0.80, 0.48),
				"maple_deep": Color(0.36, 0.04, 0.04), "maple_mid": Color(0.82, 0.14, 0.07), "maple_top": Color(0.98, 0.38, 0.12), "maple_rim": Color(1.00, 0.72, 0.34),
			}
		"winter":
			return {
				"grass_tint": Color(0.82, 0.88, 0.94),
				"snow_shift": -1.45,
				"frost_mix": 0.86,
				"oak_deep": Color(0.14, 0.17, 0.18), "oak_mid": Color(0.28, 0.32, 0.32), "oak_top": Color(0.54, 0.58, 0.62), "oak_rim": Color(0.88, 0.92, 0.98),
				"birch_deep": Color(0.24, 0.22, 0.22), "birch_mid": Color(0.46, 0.44, 0.44), "birch_top": Color(0.72, 0.74, 0.78), "birch_rim": Color(0.92, 0.95, 1.00),
				"cherry_deep": Color(0.30, 0.26, 0.30), "cherry_mid": Color(0.54, 0.50, 0.56), "cherry_top": Color(0.78, 0.78, 0.84), "cherry_rim": Color(0.94, 0.96, 1.00),
				"maple_deep": Color(0.22, 0.16, 0.18), "maple_mid": Color(0.40, 0.32, 0.34), "maple_top": Color(0.64, 0.62, 0.66), "maple_rim": Color(0.90, 0.92, 0.98),
			}
		_: # summer
			return {
				"grass_tint": Color(1.02, 1.00, 0.94),
				"snow_shift": 0.35,
				"frost_mix": 0.0,
				"oak_deep": Color(0.118, 0.200, 0.125), "oak_mid": Color(0.263, 0.400, 0.192), "oak_top": Color(0.490, 0.580, 0.282), "oak_rim": Color(0.96, 0.90, 0.60),
				"birch_deep": Color(0.21, 0.24, 0.11), "birch_mid": Color(0.46, 0.48, 0.21), "birch_top": Color(0.76, 0.72, 0.34), "birch_rim": Color(0.98, 0.90, 0.60),
				"cherry_deep": Color(0.44, 0.30, 0.33), "cherry_mid": Color(0.74, 0.58, 0.60), "cherry_top": Color(0.93, 0.86, 0.84), "cherry_rim": Color(1.00, 0.94, 0.92),
				"maple_deep": Color(0.16, 0.21, 0.10), "maple_mid": Color(0.36, 0.41, 0.17), "maple_top": Color(0.64, 0.58, 0.27), "maple_rim": Color(0.96, 0.88, 0.58),
			}


func _lerp_season_state(t: float) -> void:
	for k in _target_season_state.keys():
		var a: Variant = _current_season_state.get(k, _target_season_state[k])
		var b: Variant = _target_season_state[k]
		if a is Color and b is Color:
			_current_season_state[k] = (a as Color).lerp(b as Color, t)
		elif (a is float or a is int) and (b is float or b is int):
			_current_season_state[k] = lerpf(float(a), float(b), t)


func _apply_season_state_dict(st: Dictionary) -> void:
	if st.is_empty():
		return
	var grass_tint: Color = st["grass_tint"]
	var snow_shift: float = float(st["snow_shift"])
	var frost_mix: float = float(st["frost_mix"])

	if _terrain_mat:
		_terrain_mat.set_shader_parameter("season_grass_tint", grass_tint)
		_terrain_mat.set_shader_parameter("season_snow_shift", snow_shift)
		_terrain_mat.set_shader_parameter("season_frost_mix", frost_mix)

	for gm in _geology_mats:
		gm.set_shader_parameter("season_snow_shift", snow_shift)
		gm.set_shader_parameter("season_frost_mix", frost_mix)

	if _wheat_mat:
		_wheat_mat.set_shader_parameter("season_frost_mix", frost_mix)

	for wm in _wind_prop_mats:
		wm.set_shader_parameter("season_frost_mix", frost_mix)

	var wegC_foliage_shader: Shader = load("res://shaders/wegC_foliage.gdshader")
	var lavender_bounce := Color(0.38, 0.54, 0.88) if _is_exoplanet else Color(0.52, 0.64, 0.90)
	if not _is_exoplanet:
		_tune_foliage(_foliage_mats.get("oak_leaf"), wegC_foliage_shader, st["oak_deep"], st["oak_mid"], st["oak_top"], st["oak_rim"], lavender_bounce)
		_tune_foliage(_foliage_mats.get("birch_leaf"), wegC_foliage_shader, st["birch_deep"], st["birch_mid"], st["birch_top"], st["birch_rim"], lavender_bounce)
		_tune_foliage(_foliage_mats.get("cherry_leaf"), wegC_foliage_shader, st["cherry_deep"], st["cherry_mid"], st["cherry_top"], st["cherry_rim"], lavender_bounce)
		_tune_foliage(_foliage_mats.get("maple_leaf"), wegC_foliage_shader, st["maple_deep"], st["maple_mid"], st["maple_top"], st["maple_rim"], lavender_bounce)
		_tune_foliage(_foliage_mats.get("pine_leaf"), wegC_foliage_shader,
			Color(0.075, 0.145, 0.125), Color(0.155, 0.255, 0.195), Color(0.285, 0.395, 0.265),
			Color(0.78, 0.86, 0.66), lavender_bounce)
		_tune_foliage(_foliage_mats.get("jungle_leaf"), wegC_foliage_shader,
			Color(0.085, 0.185, 0.115), Color(0.210, 0.365, 0.175), Color(0.440, 0.545, 0.255),
			Color(0.92, 0.92, 0.56), lavender_bounce)
		_tune_foliage(_foliage_mats.get("swamp_leaf"), wegC_foliage_shader,
			Color(0.095, 0.185, 0.155), Color(0.215, 0.335, 0.235), Color(0.395, 0.485, 0.315),
			Color(0.82, 0.88, 0.70), lavender_bounce)

	for fm in _foliage_mats.values():
		if fm is ShaderMaterial:
			(fm as ShaderMaterial).set_shader_parameter("season_frost_mix", frost_mix)

	if is_instance_valid(_petal_mmi):
		_petal_mmi.visible = (frost_mix < 0.35)


func _apply_earth_foliage_palette_for_season(season: String, shader: Shader, shadow_c: Color) -> void:
	# Museum-grade Humankind 2 earthy watercolor woodland palettes (ZERO toy-box neon greens or candy pinks!)
	match season:
		"spring":
			_tune_foliage(_foliage_mats.get("oak_leaf"), shader,
				Color(0.118, 0.200, 0.125), Color(0.263, 0.400, 0.192), Color(0.490, 0.580, 0.282),
				Color(0.96, 0.90, 0.62), shadow_c)
			_tune_foliage(_foliage_mats.get("birch_leaf"), shader,
				Color(0.18, 0.24, 0.12), Color(0.40, 0.47, 0.21), Color(0.68, 0.70, 0.34),
				Color(0.98, 0.92, 0.64), shadow_c)
			# Refined soft dusty-ivory & delicate pale rose (NOT neon candy pink!)
			_tune_foliage(_foliage_mats.get("cherry_leaf"), shader,
				Color(0.44, 0.30, 0.33), Color(0.74, 0.58, 0.60), Color(0.93, 0.86, 0.84),
				Color(1.00, 0.94, 0.92), shadow_c)
			_tune_foliage(_foliage_mats.get("maple_leaf"), shader,
				Color(0.16, 0.21, 0.10), Color(0.36, 0.41, 0.17), Color(0.62, 0.58, 0.27),
				Color(0.96, 0.88, 0.56), shadow_c)
		"autumn":
			# Indian Summer Aerial Masterpiece (Andreas Photo 6): blazing scarlet, crimson, tangerine & burnished gold!
			_tune_foliage(_foliage_mats.get("oak_leaf"), shader,
				Color(0.32, 0.12, 0.06), Color(0.74, 0.34, 0.10), Color(0.96, 0.64, 0.18),
				Color(1.00, 0.88, 0.46), shadow_c)
			_tune_foliage(_foliage_mats.get("birch_leaf"), shader,
				Color(0.42, 0.22, 0.06), Color(0.84, 0.56, 0.12), Color(1.00, 0.84, 0.26),
				Color(1.00, 0.95, 0.58), shadow_c)
			_tune_foliage(_foliage_mats.get("cherry_leaf"), shader,
				Color(0.40, 0.10, 0.10), Color(0.78, 0.26, 0.14), Color(0.96, 0.52, 0.22),
				Color(1.00, 0.80, 0.48), shadow_c)
			# Blazing Indian-Summer Crimson & Scarlet Maple canopy!
			_tune_foliage(_foliage_mats.get("maple_leaf"), shader,
				Color(0.36, 0.04, 0.04), Color(0.82, 0.14, 0.07), Color(0.98, 0.38, 0.12),
				Color(1.00, 0.72, 0.34), shadow_c)
		"winter":
			_tune_foliage(_foliage_mats.get("oak_leaf"), shader,
				Color(0.14, 0.17, 0.18), Color(0.28, 0.32, 0.32), Color(0.54, 0.58, 0.62),
				Color(0.88, 0.92, 0.98), shadow_c)
			_tune_foliage(_foliage_mats.get("birch_leaf"), shader,
				Color(0.24, 0.22, 0.22), Color(0.46, 0.44, 0.44), Color(0.72, 0.74, 0.78),
				Color(0.92, 0.95, 1.00), shadow_c)
			_tune_foliage(_foliage_mats.get("cherry_leaf"), shader,
				Color(0.30, 0.26, 0.30), Color(0.54, 0.50, 0.56), Color(0.78, 0.78, 0.84),
				Color(0.94, 0.96, 1.00), shadow_c)
			_tune_foliage(_foliage_mats.get("maple_leaf"), shader,
				Color(0.22, 0.16, 0.18), Color(0.40, 0.32, 0.34), Color(0.64, 0.62, 0.66),
				Color(0.90, 0.92, 0.98), shadow_c)
		_: # summer
			# Deep mossy emerald (#1E3320) -> rich sunlit olive (#436631) -> warm sage-gold tips (#7D9448)
			_tune_foliage(_foliage_mats.get("oak_leaf"), shader,
				Color(0.118, 0.200, 0.125), Color(0.263, 0.400, 0.192), Color(0.490, 0.580, 0.282),
				Color(0.96, 0.90, 0.60), shadow_c)
			# Warm sunlit honey-olive & subtle antique gold
			_tune_foliage(_foliage_mats.get("birch_leaf"), shader,
				Color(0.21, 0.24, 0.11), Color(0.46, 0.48, 0.21), Color(0.76, 0.72, 0.34),
				Color(0.98, 0.90, 0.60), shadow_c)
			# Refined soft dusty-ivory & delicate pale rose
			_tune_foliage(_foliage_mats.get("cherry_leaf"), shader,
				Color(0.44, 0.30, 0.33), Color(0.74, 0.58, 0.60), Color(0.93, 0.86, 0.84),
				Color(1.00, 0.94, 0.92), shadow_c)
			# Warm sunlit honey-olive & antique bronze in Summer (blazes russet-crimson ONLY in Autumn!)
			_tune_foliage(_foliage_mats.get("maple_leaf"), shader,
				Color(0.16, 0.21, 0.10), Color(0.36, 0.41, 0.17), Color(0.64, 0.58, 0.27),
				Color(0.96, 0.88, 0.58), shadow_c)

	# Evergreens & Swamp stay grounded across seasons
	_tune_foliage(_foliage_mats.get("pine_leaf"), shader,
		Color(0.075, 0.145, 0.125), Color(0.155, 0.255, 0.195), Color(0.285, 0.395, 0.265),
		Color(0.78, 0.86, 0.66), shadow_c)
	_tune_foliage(_foliage_mats.get("jungle_leaf"), shader,
		Color(0.085, 0.185, 0.115), Color(0.210, 0.365, 0.175), Color(0.440, 0.545, 0.255),
		Color(0.92, 0.92, 0.56), shadow_c)
	_tune_foliage(_foliage_mats.get("swamp_leaf"), shader,
		Color(0.095, 0.185, 0.155), Color(0.215, 0.335, 0.235), Color(0.395, 0.485, 0.315),
		Color(0.82, 0.88, 0.70), shadow_c)


func _apply_weather_state() -> void:
	var cloud_op := 0.16
	var bank_op := 0.22
	var wind_boost := 1.0
	var show_rain := false
	var show_snow := false

	if _is_mars or _is_moon:
		_weather_mode = "clear"
		cloud_op = 0.0 if _is_moon else 0.08
		bank_op = 0.0
		wind_boost = 1.0
	else:
		match _weather_mode:
			"rain":
				cloud_op = 0.28
				bank_op = 0.42
				wind_boost = 1.55
				show_rain = true
			"snow":
				cloud_op = 0.24
				bank_op = 0.38
				wind_boost = 1.25
				show_snow = true
			"storm":
				cloud_op = 0.58
				bank_op = 0.64
				wind_boost = 2.15
				show_rain = true
			_: # clear
				cloud_op = 0.15
				bank_op = 0.20
				wind_boost = 1.0

	if _terrain_mat:
		_terrain_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
	if _mars_horizon_mat:
		_mars_horizon_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
	if _ocean_mat:
		_ocean_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
		_ocean_mat.set_shader_parameter("wave_amplitude", 0.16 if _weather_mode == "storm" else (0.09 if _weather_mode == "rain" else 0.05))
	if _wheat_mat:
		_wheat_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
		_wheat_mat.set_shader_parameter("weather_wind_boost", wind_boost)
	for fm in _foliage_mats.values():
		if fm is ShaderMaterial:
			var sm := fm as ShaderMaterial
			sm.set_shader_parameter("cloud_shadow_opacity", cloud_op)
			sm.set_shader_parameter("weather_wind_boost", wind_boost)
	for gm in _geology_mats:
		gm.set_shader_parameter("cloud_shadow_opacity", cloud_op)
	for wm in _wind_prop_mats:
		wm.set_shader_parameter("weather_wind_boost", wind_boost)

	if _peripheral_cloud_mat:
		_peripheral_cloud_mat.set_shader_parameter("cloud_opacity", bank_op)
	if is_instance_valid(_rain_mmi):
		_rain_mmi.visible = show_rain
	if _rain_mat:
		_rain_mat.set_shader_parameter("precip_opacity", 0.68 if _weather_mode == "storm" else 0.54)
	if is_instance_valid(_snow_mmi):
		_snow_mmi.visible = show_snow
	if is_instance_valid(_horizon_thunder_mmi):
		_horizon_thunder_mmi.visible = false

	var is_living_world := (not _is_mars) and (not _is_moon) and (not _is_europa) and (not _is_titan)
	var show_diorama_curtains := is_living_world and (_weather_mode == "rain" or _weather_mode == "snow" or _weather_mode == "storm")
	# Transform sky dome into brooding black-indigo tempest sky during Storm (Chiaroscuro contrast!)
	if is_instance_valid(world_env) and world_env.environment:
		var env := world_env.environment
		if env.sky and env.sky.sky_material is ShaderMaterial:
			var smat := env.sky.sky_material as ShaderMaterial
			var smix := 0.0
			if is_living_world:
				if _weather_mode == "storm":
					smix = 0.95
				elif _weather_mode == "rain":
					smix = 0.42
				elif _weather_mode == "snow":
					smix = 0.24
			smat.set_shader_parameter("storm_mix", smix)
			if _weather_mode != "storm":
				smat.set_shader_parameter("storm_flash", 0.0)
		# Shift horizon fog & ambient light into brooding tempest indigo during Storm so the black-sky mood reads from 45°!
		if is_living_world and not _current_tod.is_empty():
			var base_fog: Color = _current_tod.get("fog_c", Color(0.68, 0.80, 0.92))
			var base_amb_e: float = float(_current_tod.get("amb_e", 0.48))
			var base_sun_e: float = float(_current_tod.get("sun_e", 1.35))
			if _weather_mode == "storm":
				env.fog_light_color = base_fog.lerp(Color(0.11, 0.14, 0.22), 0.78)
				env.ambient_light_energy = base_amb_e * 0.52
				if is_instance_valid(sun):
					sun.light_energy = base_sun_e * 0.82
			elif _weather_mode == "rain":
				env.fog_light_color = base_fog.lerp(Color(0.28, 0.34, 0.44), 0.48)
				env.ambient_light_energy = base_amb_e * 0.78
				if is_instance_valid(sun):
					sun.light_energy = base_sun_e * 0.92
			else:
				env.fog_light_color = base_fog
				env.ambient_light_energy = base_amb_e
				if is_instance_valid(sun):
					sun.light_energy = base_sun_e
	if is_instance_valid(_diorama_cloud_mmi):
		_diorama_cloud_mmi.visible = is_living_world
	if is_instance_valid(_diorama_curtain_mmi):
		_diorama_curtain_mmi.visible = show_diorama_curtains
	if not (_weather_mode == "storm"):
		for lb in _lightning_bolts:
			var n: Node3D = lb.get("node", null)
			if is_instance_valid(n):
				n.visible = false
	if is_living_world:
		if _diorama_cloud_mat:
			match _weather_mode:
				"snow":
					_diorama_cloud_mat.set_shader_parameter("bright_base_color", Color(0.76, 0.84, 0.94))
					_diorama_cloud_mat.set_shader_parameter("bright_top_color", Color(1.00, 1.00, 1.00))
					_diorama_cloud_mat.set_shader_parameter("cloud_base_color", Color(0.42, 0.50, 0.64))
					_diorama_cloud_mat.set_shader_parameter("cloud_top_color", Color(0.88, 0.93, 0.98))
					_diorama_cloud_mat.set_shader_parameter("cloud_opacity", 0.78)
					_diorama_cloud_mat.set_shader_parameter("lightning_intensity", 0.0)
				"storm":
					_diorama_cloud_mat.set_shader_parameter("bright_base_color", Color(0.58, 0.64, 0.74))
					_diorama_cloud_mat.set_shader_parameter("bright_top_color", Color(0.98, 0.96, 0.92))
					_diorama_cloud_mat.set_shader_parameter("cloud_base_color", Color(0.025, 0.035, 0.075))
					_diorama_cloud_mat.set_shader_parameter("cloud_top_color", Color(0.24, 0.29, 0.42))
					_diorama_cloud_mat.set_shader_parameter("cloud_opacity", 0.94)
					_diorama_cloud_mat.set_shader_parameter("lightning_intensity", 1.75)
				"rain":
					_diorama_cloud_mat.set_shader_parameter("bright_base_color", Color(0.72, 0.78, 0.88))
					_diorama_cloud_mat.set_shader_parameter("bright_top_color", Color(0.98, 0.98, 0.99))
					_diorama_cloud_mat.set_shader_parameter("cloud_base_color", Color(0.22, 0.27, 0.38))
					_diorama_cloud_mat.set_shader_parameter("cloud_top_color", Color(0.70, 0.75, 0.85))
					_diorama_cloud_mat.set_shader_parameter("cloud_opacity", 0.80)
					_diorama_cloud_mat.set_shader_parameter("lightning_intensity", 0.0)
				_: # clear — calm, luminous sunlit watercolor cumulus banks
					_diorama_cloud_mat.set_shader_parameter("bright_base_color", Color(0.80, 0.86, 0.94))
					_diorama_cloud_mat.set_shader_parameter("bright_top_color", Color(1.00, 0.99, 0.96))
					_diorama_cloud_mat.set_shader_parameter("cloud_base_color", Color(0.68, 0.74, 0.84))
					_diorama_cloud_mat.set_shader_parameter("cloud_top_color", Color(0.96, 0.97, 0.99))
					_diorama_cloud_mat.set_shader_parameter("cloud_opacity", 0.56)
					_diorama_cloud_mat.set_shader_parameter("lightning_intensity", 0.0)
		if show_diorama_curtains and _diorama_curtain_mat:
			var is_sn := (_weather_mode == "snow")
			_diorama_curtain_mat.set_shader_parameter("is_snow", is_sn)
			_diorama_curtain_mat.set_shader_parameter("curtain_color", Color(0.95, 0.98, 1.00) if is_sn else (Color(0.58, 0.68, 0.84) if _weather_mode == "storm" else Color(0.74, 0.84, 0.96)))
			_diorama_curtain_mat.set_shader_parameter("curtain_opacity", 0.54 if _weather_mode == "storm" else (0.36 if is_sn else 0.34))
			_diorama_curtain_mat.set_shader_parameter("fall_speed", 2.05 if _weather_mode == "storm" else 1.45)
			_diorama_curtain_mat.set_shader_parameter("slant", 0.24 if _weather_mode == "storm" else 0.12)
	if is_instance_valid(_sunbeam_mmi):
		_sunbeam_mmi.visible = (_weather_mode == "clear" and _time_mode != "night")

	# Nature's Fury Trio: Tornados (Windhosen) & Rotating Ocean Hurricane (Orkan) ONLY on Earth & Kepler during Sturm!
	var show_storm_fury := (not _is_mars) and (not _is_moon) and (_weather_mode == "storm")
	if is_instance_valid(_tornado_mmi):
		_tornado_mmi.visible = show_storm_fury
	if is_instance_valid(_tornado_dust_mmi):
		_tornado_dust_mmi.visible = show_storm_fury
	if is_instance_valid(_hurricane_mi):
		_hurricane_mi.visible = show_storm_fury


func _get_tod_preset(mode: String) -> Dictionary:
	if _is_europa:
		return {
			"sun_rot": Vector3(-20.0 if mode == "sunset" else -25.0, 134.0, 0.0),
			"sun_col": Color(0.84, 0.94, 1.00),
			"sun_energy": 1.15 if mode == "night" else 1.98,
			"fill_col": Color(0.24, 0.44, 0.78),
			"fill_energy": 0.34,
			"sky_top": Color(0.002, 0.005, 0.016),
			"sky_horizon": Color(0.010, 0.022, 0.048),
			"ground_bottom": Color(0.004, 0.009, 0.022),
			"ground_horizon": Color(0.014, 0.028, 0.056),
			"ambient_col": Color(0.22, 0.36, 0.58),
			"ambient_energy": 0.34,
			"fog_col": Color(0.010, 0.022, 0.048),
			"aerial_col": Color(0.010, 0.022, 0.048),
			"aerial_str": 0.0,
			"glow_intensity": 0.24,
			"glow_bloom": 0.14,
			"exposure": 0.98,
			"cloud_col": Color(0.1, 0.1, 0.1),
			"ocean_sheen": Color(0.4, 0.7, 0.9),
			"night_shimmer": 0.0,
			"firefly_vis": 0.0,
			"pollen_vis": 0.0,
			"stars_vis": 1.0,
		}
	if _is_titan:
		return {
			"sun_rot": Vector3(-20.0 if mode == "sunset" else -26.0, 142.0, 0.0),
			"sun_col": Color(1.00, 0.74, 0.34) if mode == "sunset" else Color(1.00, 0.80, 0.44),
			"sun_energy": 1.05 if mode == "night" else 1.72,
			"fill_col": Color(0.76, 0.48, 0.22),
			"fill_energy": 0.44,
			"sky_top": Color(0.46, 0.24, 0.07),
			"sky_horizon": Color(0.98, 0.74, 0.36),
			"ground_bottom": Color(0.24, 0.12, 0.04),
			"ground_horizon": Color(0.72, 0.46, 0.18),
			"ambient_col": Color(0.76, 0.50, 0.22),
			"ambient_energy": 0.48,
			"fog_col": Color(0.88, 0.56, 0.22),
			"aerial_col": Color(0.84, 0.54, 0.20),
			"aerial_str": 0.32,
			"glow_intensity": 0.22,
			"glow_bloom": 0.12,
			"exposure": 0.96,
			"cloud_col": Color(0.96, 0.74, 0.40),
			"ocean_sheen": Color(0.98, 0.74, 0.32),
			"night_shimmer": 0.0,
			"firefly_vis": 0.0,
			"pollen_vis": 0.65,
			"stars_vis": 0.0,
		}
	if _is_moon:
		if mode == "night":
			return {
				"sun_rot": Vector3(-34.0, 148.0, 0.0),
				"sun_col": Color(0.58, 0.74, 1.00),
				"sun_energy": 0.92,
				"fill_col": Color(0.14, 0.22, 0.46),
				"fill_energy": 0.28,
				"sky_top": Color(0.002, 0.003, 0.008),
				"sky_horizon": Color(0.004, 0.006, 0.014),
				"ground_bottom": Color(0.002, 0.003, 0.006),
				"ground_horizon": Color(0.005, 0.008, 0.018),
				"ambient_col": Color(0.14, 0.20, 0.38),
				"ambient_energy": 0.26,
				"fog_col": Color(0.004, 0.006, 0.014),
				"aerial_col": Color(0.004, 0.006, 0.014),
				"aerial_str": 0.0,
				"glow_intensity": 0.26,
				"glow_bloom": 0.14,
				"exposure": 0.96,
				"cloud_col": Color(0.1, 0.1, 0.1),
				"ocean_sheen": Color(0.3, 0.5, 0.8),
				"night_shimmer": 1.0,
				"firefly_vis": 0.0,
				"pollen_vis": 0.0,
				"stars_vis": 1.0,
			}
		# Crisp Sunlit Lunar Day / Earthrise: pitch-black starry sky, stark sunlit lunar silver-grey highlights, deep ink-indigo shadows!
		return {
			"sun_rot": Vector3(-19.0 if mode == "sunset" else -24.0, 128.0, 0.0),
			"sun_col": Color(0.98, 0.97, 0.95) if mode == "sunset" else Color(0.97, 0.98, 1.00),
			"sun_energy": 2.15,
			"fill_col": Color(0.14, 0.20, 0.42),
			"fill_energy": 0.26,
			"sky_top": Color(0.002, 0.003, 0.008),
			"sky_horizon": Color(0.005, 0.008, 0.018),
			"ground_bottom": Color(0.003, 0.004, 0.008),
			"ground_horizon": Color(0.008, 0.011, 0.022),
			"ambient_col": Color(0.16, 0.21, 0.38),
			"ambient_energy": 0.24,
			"fog_col": Color(0.005, 0.008, 0.016),
			"aerial_col": Color(0.005, 0.008, 0.016),
			"aerial_str": 0.0,
			"glow_intensity": 0.24,
			"glow_bloom": 0.14,
			"exposure": 0.98,
			"cloud_col": Color(0.1, 0.1, 0.1),
			"ocean_sheen": Color(0.3, 0.5, 0.8),
			"night_shimmer": 0.0,
			"firefly_vis": 0.0,
			"pollen_vis": 0.0,
			"stars_vis": 1.0,
		}
	if _is_mars:
		if mode == "sunset":
			# Blue Martian Sunset: crisp warm sunlit terracotta-ochre foreground/midground with deep plum-violet shadows;
			# ONLY the far horizon sky glows dusty twilight blue!
			return {
				"sun_rot": Vector3(-15.0, 120.0, 0.0),
				"sun_col": Color(1.00, 0.74, 0.50),
				"sun_energy": 1.80,
				"fill_col": Color(0.46, 0.28, 0.58),
				"fill_energy": 0.36,
				"sky_top": Color(0.11, 0.13, 0.30),
				"sky_horizon": Color(0.42, 0.66, 0.94),
				"ground_bottom": Color(0.24, 0.10, 0.09),
				"ground_horizon": Color(0.44, 0.56, 0.76),
				"ambient_col": Color(0.48, 0.34, 0.54),
				"ambient_energy": 0.34,
				"fog_col": Color(0.42, 0.58, 0.80),
				"aerial_col": Color(0.42, 0.54, 0.74),
				"aerial_str": 0.22,
				"glow_intensity": 0.22,
				"glow_bloom": 0.11,
				"exposure": 0.98,
				"cloud_col": Color(0.56, 0.70, 0.88),
				"ocean_sheen": Color(0.46, 0.68, 0.92),
				"night_shimmer": 0.0,
				"firefly_vis": 0.0,
				"pollen_vis": 0.45,
				"stars_vis": 0.32,
			}
		elif mode == "night":
			return {
				"sun_rot": Vector3(-38.0, 152.0, 0.0),
				"sun_col": Color(0.58, 0.68, 0.96),
				"sun_energy": 0.74,
				"fill_col": Color(0.22, 0.24, 0.44),
				"fill_energy": 0.30,
				"sky_top": Color(0.015, 0.022, 0.075),
				"sky_horizon": Color(0.09, 0.12, 0.24),
				"ground_bottom": Color(0.04, 0.03, 0.06),
				"ground_horizon": Color(0.10, 0.10, 0.20),
				"ambient_col": Color(0.20, 0.24, 0.44),
				"ambient_energy": 0.32,
				"fog_col": Color(0.08, 0.10, 0.20),
				"aerial_col": Color(0.10, 0.13, 0.26),
				"aerial_str": 0.36,
				"glow_intensity": 0.24,
				"glow_bloom": 0.14,
				"exposure": 0.94,
				"cloud_col": Color(0.28, 0.26, 0.38),
				"ocean_sheen": Color(0.40, 0.58, 0.86),
				"night_shimmer": 1.0,
				"firefly_vis": 0.0,
				"pollen_vis": 0.0,
				"stars_vis": 1.0,
			}
		# Mars Daylight: Butterscotch-salmon Martian sky, warm dusty-ochre sun, cool dusty-violet shadows!
		return {
			"sun_rot": Vector3(-25.0, 138.0, 0.0),
			"sun_col": Color(1.00, 0.84, 0.66),
			"sun_energy": 1.72,
			"fill_col": Color(0.52, 0.40, 0.64),
			"fill_energy": 0.36,
			"sky_top": Color(0.58, 0.35, 0.25),
			"sky_horizon": Color(0.92, 0.66, 0.48),
			"ground_bottom": Color(0.32, 0.14, 0.08),
			"ground_horizon": Color(0.76, 0.44, 0.28),
			"ambient_col": Color(0.70, 0.48, 0.44),
			"ambient_energy": 0.42,
			"fog_col": Color(0.84, 0.56, 0.40),
			"aerial_col": Color(0.80, 0.52, 0.38),
			"aerial_str": 0.26,
			"glow_intensity": 0.16,
			"glow_bloom": 0.09,
			"exposure": 0.96,
			"cloud_col": Color(0.88, 0.56, 0.38),
			"ocean_sheen": Color(0.76, 0.48, 0.34),
			"night_shimmer": 0.0,
			"firefly_vis": 0.0,
			"pollen_vis": 0.85,
			"stars_vis": 0.0,
		}
	if mode == "sunset":
		if _is_exoplanet:
			return {
				"sun_rot": Vector3(-15.5, 118.0, 0.0),
				"sun_col": Color(1.00, 0.54, 0.44),
				"sun_energy": 1.88,
				"fill_col": Color(0.46, 0.30, 0.82),
				"fill_energy": 0.44,
				"sky_top": Color(0.14, 0.12, 0.42),
				"sky_horizon": Color(0.96, 0.46, 0.48),
				"ground_bottom": Color(0.10, 0.12, 0.34),
				"ground_horizon": Color(0.76, 0.42, 0.52),
				"ambient_col": Color(0.56, 0.38, 0.72),
				"ambient_energy": 0.42,
				"fog_col": Color(0.84, 0.48, 0.54),
				"aerial_col": Color(0.68, 0.46, 0.64),
				"aerial_str": 0.34,
				"glow_intensity": 0.28,
				"glow_bloom": 0.15,
				"exposure": 0.96,
				"cloud_col": Color(0.98, 0.74, 0.68),
				"ocean_sheen": Color(0.96, 0.58, 0.48),
				"night_shimmer": 0.0,
				"firefly_vis": 0.65,
				"pollen_vis": 0.45,
				"stars_vis": 0.0,
			}
		return {
			"sun_rot": Vector3(-16.0, 118.0, 0.0),
			"sun_col": Color(1.00, 0.58, 0.34),
			"sun_energy": 1.92,
			"fill_col": Color(0.44, 0.34, 0.78),
			"fill_energy": 0.42,
			"sky_top": Color(0.18, 0.16, 0.44),
			"sky_horizon": Color(0.98, 0.54, 0.34),
			"ground_bottom": Color(0.14, 0.18, 0.36),
			"ground_horizon": Color(0.88, 0.50, 0.40),
			"ambient_col": Color(0.54, 0.42, 0.72),
			"ambient_energy": 0.40,
			"fog_col": Color(0.88, 0.56, 0.46),
			"aerial_col": Color(0.72, 0.52, 0.58),
			"aerial_str": 0.34,
			"glow_intensity": 0.26,
			"glow_bloom": 0.14,
			"exposure": 0.96,
			"cloud_col": Color(0.98, 0.78, 0.62),
			"ocean_sheen": Color(0.98, 0.62, 0.44),
			"night_shimmer": 0.0,
			"firefly_vis": 0.70,
			"pollen_vis": 0.40,
			"stars_vis": 0.0,
		}
	elif mode == "night":
		return {
			"sun_rot": Vector3(-38.0, 152.0, 0.0),
			"sun_col": Color(0.56, 0.72, 1.00),
			"sun_energy": 0.80,
			"fill_col": Color(0.18, 0.28, 0.56),
			"fill_energy": 0.34,
			"sky_top": Color(0.015, 0.030, 0.095),
			"sky_horizon": Color(0.08, 0.15, 0.30),
			"ground_bottom": Color(0.02, 0.05, 0.12),
			"ground_horizon": Color(0.07, 0.14, 0.28),
			"ambient_col": Color(0.18, 0.28, 0.54),
			"ambient_energy": 0.35,
			"fog_col": Color(0.07, 0.13, 0.26),
			"aerial_col": Color(0.09, 0.16, 0.32),
			"aerial_str": 0.36,
			"glow_intensity": 0.26,
			"glow_bloom": 0.16,
			"exposure": 0.94,
			"cloud_col": Color(0.24, 0.32, 0.50),
			"ocean_sheen": Color(0.46, 0.74, 0.98),
			"night_shimmer": 1.0,
			"firefly_vis": 1.0,
			"pollen_vis": 0.0,
			"stars_vis": 1.0,
		}
	# Default: "day"
	if _is_exoplanet:
		var ep := _exo_profile
		return {
			"sun_rot": Vector3(-26.0, 142.0, 0.0),
			"sun_col": ep.get("sun_color", Color(1.0, 0.85, 0.74)),
			"sun_energy": 1.68,
			"fill_col": ep.get("sky_fill", Color(0.38, 0.52, 0.88)),
			"fill_energy": 0.38,
			"sky_top": ep.get("sky_top", Color(0.12, 0.22, 0.52)),
			"sky_horizon": ep.get("sky_horizon", Color(0.76, 0.62, 0.78)),
			"ground_bottom": ep.get("ground_bottom", Color(0.06, 0.16, 0.36)),
			"ground_horizon": ep.get("ground_horizon", Color(0.40, 0.64, 0.78)),
			"ambient_col": ep.get("sky_fill", Color(0.44, 0.60, 0.86)),
			"ambient_energy": 0.44,
			"fog_col": ep.get("fog_color", Color(0.56, 0.68, 0.86)),
			"aerial_col": ep.get("fog_color", Color(0.46, 0.58, 0.84)),
			"aerial_str": 0.30,
			"glow_intensity": 0.20,
			"glow_bloom": 0.11,
			"exposure": 0.98,
			"cloud_col": ep.get("cloud_wisp", Color(0.94, 0.93, 1.00)),
			"ocean_sheen": ep.get("ocean_shallow", Color(0.44, 0.68, 0.84)),
			"night_shimmer": 0.0,
			"firefly_vis": 0.0,
			"pollen_vis": 1.0,
			"stars_vis": 0.0,
		}
	return {
		"sun_rot": Vector3(-32.0, 138.0, 0.0),
		"sun_col": Color(1.0, 0.95, 0.85),
		"sun_energy": 1.82,
		"fill_col": Color(0.56, 0.68, 0.96),
		"fill_energy": 0.38,
		"sky_top": Color(0.32, 0.58, 0.88),
		"sky_horizon": Color(0.92, 0.90, 0.84),
		"ground_bottom": Color(0.18, 0.44, 0.62),
		"ground_horizon": Color(0.68, 0.82, 0.90),
		"ambient_col": Color(0.62, 0.73, 0.95),
		"ambient_energy": 0.48,
		"fog_col": Color(0.80, 0.88, 0.94),
		"aerial_col": Color(0.64, 0.78, 0.90),
		"aerial_str": 0.26,
		"glow_intensity": 0.16,
		"glow_bloom": 0.10,
		"exposure": 1.02,
		"cloud_col": Color(0.98, 0.98, 1.00),
		"ocean_sheen": Color(0.56, 0.74, 0.86),
		"night_shimmer": 0.0,
		"firefly_vis": 0.0,
		"pollen_vis": 1.0,
		"stars_vis": 0.0,
	}


func _lerp_tod_state(t: float) -> void:
	for k in _target_tod.keys():
		var a: Variant = _current_tod.get(k, _target_tod[k])
		var b: Variant = _target_tod[k]
		if a is Color and b is Color:
			_current_tod[k] = (a as Color).lerp(b as Color, t)
		elif a is Vector3 and b is Vector3:
			_current_tod[k] = (a as Vector3).lerp(b as Vector3, t)
		elif (a is float or a is int) and (b is float or b is int):
			_current_tod[k] = lerpf(float(a), float(b), t)


func _apply_tod_state(st: Dictionary) -> void:
	if st.is_empty():
		return
	var weather_sun_mul := 1.0
	var weather_cool_tint := Color(1.0, 1.0, 1.0)
	if _weather_mode == "rain":
		weather_sun_mul = 0.82
		weather_cool_tint = Color(0.90, 0.94, 1.00)
	elif _weather_mode == "storm":
		weather_sun_mul = 0.66
		weather_cool_tint = Color(0.80, 0.87, 0.98)
	elif _weather_mode == "snow":
		weather_sun_mul = 0.90
		weather_cool_tint = Color(0.92, 0.96, 1.00)

	if is_instance_valid(sun):
		sun.rotation_degrees = st["sun_rot"]
		sun.light_color = (st["sun_col"] as Color) * weather_cool_tint
		sun.light_energy = float(st["sun_energy"]) * weather_sun_mul
	if is_instance_valid(sky_fill):
		sky_fill.light_color = st["fill_col"]
		sky_fill.light_energy = float(st["fill_energy"])
	if is_instance_valid(world_env) and world_env.environment:
		var env := world_env.environment
		env.ambient_light_color = st["ambient_col"]
		env.ambient_light_energy = float(st["ambient_energy"])
		env.fog_light_color = st["fog_col"]
		env.glow_intensity = float(st["glow_intensity"])
		env.glow_bloom = float(st["glow_bloom"])
		env.tonemap_exposure = float(st["exposure"])
		if env.sky and env.sky.sky_material is ProceduralSkyMaterial:
			var sm := env.sky.sky_material as ProceduralSkyMaterial
			sm.sky_top_color = (st["sky_top"] as Color).lerp(Color(0.20, 0.27, 0.38), 0.35 if _weather_mode == "storm" else (0.16 if _weather_mode == "rain" else 0.0))
			sm.sky_horizon_color = (st["sky_horizon"] as Color).lerp(Color(0.54, 0.60, 0.68), 0.38 if _weather_mode == "storm" else (0.18 if _weather_mode == "rain" else 0.0))
			sm.ground_bottom_color = st["ground_bottom"]
			sm.ground_horizon_color = st["ground_horizon"]
		elif env.sky and env.sky.sky_material is ShaderMaterial:
			var ssm := env.sky.sky_material as ShaderMaterial
			var w_top := 0.36 if _weather_mode == "storm" else (0.16 if _weather_mode == "rain" else 0.0)
			var w_hor := 0.40 if _weather_mode == "storm" else (0.18 if _weather_mode == "rain" else 0.0)
			var top_c := (st["sky_top"] as Color).lerp(Color(0.18, 0.25, 0.36), w_top)
			var hor_c := (st["sky_horizon"] as Color).lerp(Color(0.54, 0.60, 0.68), w_hor)
			var mid_base: Color = hor_c.lerp(top_c, 0.48)
			if _time_mode == "day" and not _is_exoplanet:
				hor_c = hor_c.lerp(Color(0.98, 0.92, 0.80), 0.38 * (1.0 - w_hor))
				mid_base = Color(0.44, 0.70, 0.92).lerp(Color(0.40, 0.48, 0.58), w_top)
			elif _time_mode == "sunset":
				mid_base = (Color(0.56, 0.32, 0.62) if _is_exoplanet else Color(0.62, 0.38, 0.58)).lerp(Color(0.36, 0.34, 0.46), w_top)
			ssm.set_shader_parameter("sky_top_color", top_c)
			ssm.set_shader_parameter("sky_mid_color", mid_base)
			ssm.set_shader_parameter("sky_horizon_color", hor_c)
			ssm.set_shader_parameter("ground_bottom_color", st["ground_bottom"])
			ssm.set_shader_parameter("ground_horizon_color", st["ground_horizon"])
			var halo_col: Color = Color(1.00, 0.68, 0.46) if _time_mode == "sunset" else (Color(0.58, 0.72, 1.00) if _time_mode == "night" else Color(1.00, 0.93, 0.74))
			var halo_str := 1.05 if _time_mode == "sunset" else (0.36 if _time_mode == "night" else 0.76)
			if _weather_mode == "storm":
				halo_str *= 0.35
			elif _weather_mode == "rain":
				halo_str *= 0.65
			ssm.set_shader_parameter("sun_halo_color", halo_col)
			ssm.set_shader_parameter("sun_halo_strength", halo_str)
			ssm.set_shader_parameter("cloud_wisp_color", st.get("cloud_col", Color(1.00, 0.97, 0.91)))
			ssm.set_shader_parameter("cloud_wisp_strength", 0.05 if _time_mode == "night" else (0.24 if _weather_mode == "storm" else 0.14))
			ssm.set_shader_parameter("night_mix", 1.0 if _time_mode == "night" else 0.0)

	var aerial_col: Color = st.get("aerial_col", Color(0.46, 0.62, 0.82))
	var aerial_str: float = float(st.get("aerial_str", 0.34))
	if _season_mode == "winter" and _time_mode == "day":
		aerial_col = aerial_col.lerp(Color(0.62, 0.74, 0.88), 0.35)
	if _weather_mode == "rain" or _weather_mode == "storm":
		aerial_col = aerial_col.lerp(Color(0.38, 0.48, 0.62), 0.32)

	if _terrain_mat:
		_terrain_mat.set_shader_parameter("aerial_color", aerial_col)
		_terrain_mat.set_shader_parameter("aerial_strength", aerial_str)
	if _mars_horizon_mat:
		_mars_horizon_mat.set_shader_parameter("aerial_color", aerial_col)
		_mars_horizon_mat.set_shader_parameter("aerial_strength", aerial_str)
	if _ocean_mat:
		_ocean_mat.set_shader_parameter("sky_sheen_color", st["ocean_sheen"])
		_ocean_mat.set_shader_parameter("night_shimmer", float(st["night_shimmer"]))
		_ocean_mat.set_shader_parameter("aerial_color", aerial_col)
		_ocean_mat.set_shader_parameter("aerial_strength", aerial_str)
	for fm in _foliage_mats.values():
		if fm is ShaderMaterial:
			(fm as ShaderMaterial).set_shader_parameter("aerial_color", aerial_col)
			(fm as ShaderMaterial).set_shader_parameter("aerial_strength", aerial_str * 0.92)
	for gm in _geology_mats:
		gm.set_shader_parameter("aerial_color", aerial_col)
		gm.set_shader_parameter("aerial_strength", aerial_str * 1.05)

	if _peripheral_cloud_mat:
		var c_col: Color = st.get("cloud_col", Color(0.96, 0.97, 1.00))
		if _weather_mode == "storm":
			c_col = c_col.lerp(Color(0.32, 0.38, 0.48), 0.55)
		elif _weather_mode == "rain":
			c_col = c_col.lerp(Color(0.60, 0.66, 0.74), 0.35)
		_peripheral_cloud_mat.set_shader_parameter("cloud_color", c_col)

	var firefly_vis := float(st.get("firefly_vis", 0.0))
	if is_instance_valid(_firefly_mmi):
		_firefly_mmi.visible = (firefly_vis > 0.08 and _season_mode != "winter")
	if _firefly_mat:
		# Saturated jewel-like glow calibrated for AGX (no white blowout!)
		_firefly_mat.set_shader_parameter("glow_boost", lerpf(1.45, 2.25, clampf(firefly_vis, 0.0, 1.0)))

	if is_instance_valid(_soaring_birds_mmi):
		_soaring_birds_mmi.visible = (_time_mode != "night" and _weather_mode != "storm")
	if is_instance_valid(_mosquito_mmi):
		_mosquito_mmi.visible = (_season_mode != "winter" and _weather_mode != "storm")

	var pollen_vis := float(st.get("pollen_vis", 1.0))
	if is_instance_valid(_pollen_mmi):
		_pollen_mmi.visible = (pollen_vis > 0.10 and _season_mode != "winter")

	if is_instance_valid(_night_stars_mmi):
		_night_stars_mmi.visible = (float(st.get("stars_vis", 0.0)) > 0.15)
	if is_instance_valid(_sunbeam_mmi):
		_sunbeam_mmi.visible = (_weather_mode == "clear" and _time_mode != "night")
	if _volcano_plume_mat:
		_volcano_plume_mat.set_shader_parameter("night_glow_boost", 2.1 if _time_mode == "night" else (1.45 if _time_mode == "sunset" else 0.65))


func _tune_foliage(mat: Variant, shader: Shader, deep: Color, mid: Color, top: Color, rim: Color, shadow_c: Color) -> void:
	if not (mat is ShaderMaterial):
		return
	var sm := mat as ShaderMaterial
	sm.shader = shader
	sm.set_shader_parameter("use_alpha_scissor", true)
	sm.set_shader_parameter("alpha_cutoff", 0.42)
	sm.set_shader_parameter("tint_deep", deep)
	sm.set_shader_parameter("tint_mid", mid)
	sm.set_shader_parameter("tint_top", top)
	sm.set_shader_parameter("rim_color", rim)
	sm.set_shader_parameter("shadow_cool", shadow_c)
	sm.set_shader_parameter("cloud_shadow_opacity", 0.16)
	sm.set_shader_parameter("cloud_drift_speed", 0.22)


func _tune_bark(mat: Variant, tint: Color) -> void:
	if mat is ShaderMaterial:
		(mat as ShaderMaterial).set_shader_parameter("tint_color", tint)


func _tune_prop(mat: Variant, base_c: Color, top_c: Color, rough: float, metal: float, emit: float) -> void:
	if not (mat is ShaderMaterial):
		return
	var sm := mat as ShaderMaterial
	sm.set_shader_parameter("base_tint", base_c)
	sm.set_shader_parameter("top_tint", top_c)
	sm.set_shader_parameter("roughness_val", rough)
	sm.set_shader_parameter("metallic_val", metal)
	sm.set_shader_parameter("emission_strength", emit)


func _make_stylized_stone_mat(base_c: Color, top_c: Color) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_prop.gdshader")
	mat.set_shader_parameter("base_tint", base_c)
	mat.set_shader_parameter("top_tint", top_c)
	mat.set_shader_parameter("roughness_val", 0.88)
	mat.set_shader_parameter("metallic_val", 0.0)
	mat.set_shader_parameter("emission_strength", 0.0)
	mat.set_shader_parameter("wind_amp", 0.0)
	return mat


func _spawn_valley_mist_and_sunbeams(parent: Node3D, loader: BlueprintLoader) -> void:
	if loader == null:
		return

	var mist_positions: Array[Vector3] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b == "glacialLake" or b == "crystalPond" or b == "snowGlacier" or b == "alpineMountain":
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			var y_base := maxf(loader.terrain_height(cx, cz), 0.15)
			if b == "alpineMountain" or b == "snowGlacier":
				mist_positions.append(Vector3(cx + 1.8, y_base * 0.48 + 0.65, cz + 2.2))
			else:
				mist_positions.append(Vector3(cx, y_base + 0.45, cz))

	if not mist_positions.is_empty():
		var mist_plane := PlaneMesh.new()
		mist_plane.size = Vector2(1.0, 1.0)
		var mist_mat := ShaderMaterial.new()
		mist_mat.shader = load("res://shaders/wegC_valley_mist.gdshader")
		mist_mat.set_shader_parameter("mist_color", Color(0.76, 0.84, 0.96) if _is_exoplanet else Color(0.88, 0.93, 0.96))
		mist_mat.set_shader_parameter("mist_opacity", 0.20)

		var mist_mm := MultiMesh.new()
		mist_mm.transform_format = MultiMesh.TRANSFORM_3D
		mist_mm.mesh = mist_plane
		mist_mm.instance_count = mist_positions.size()
		for i in range(mist_positions.size()):
			var sc := 8.5 + float(i % 4) * 2.4
			var yaw := float(i) * 1.1
			mist_mm.set_instance_transform(i, Transform3D(Basis.from_euler(Vector3(0.0, yaw, 0.0)).scaled(Vector3(sc, 1.0, sc * 0.72)), mist_positions[i]))

		_valley_mist_mmi = MultiMeshInstance3D.new()
		_valley_mist_mmi.name = "WegC_ValleyMist"
		_valley_mist_mmi.multimesh = mist_mm
		_valley_mist_mmi.material_override = mist_mat
		_valley_mist_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(_valley_mist_mmi)

	# Radiant Golden-Hour Sunbeam Shafts (Humankind coastal headland & alpine valley signature!)
	var beam_targets: Array[Vector3] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])
		if b == "coastalCove" or b == "coralLagoon" or b == "chalkCliffs":
			var too_close := false
			for prev in beam_targets:
				if prev.distance_to(Vector3(cx, 0.2, cz)) < 22.0:
					too_close = true
					break
			if not too_close:
				beam_targets.append(Vector3(cx, maxf(loader.terrain_height(cx, cz), 0.15), cz))
		if beam_targets.size() >= 2:
			break
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b == "crystalPond" or b == "glacialLake":
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			beam_targets.append(Vector3(cx, maxf(loader.terrain_height(cx, cz), 0.2), cz))
			break

	if not beam_targets.is_empty():
		var beam_quad := QuadMesh.new()
		beam_quad.size = Vector2(7.8, 34.0)
		var beam_mat := ShaderMaterial.new()
		beam_mat.shader = load("res://shaders/wegC_sunbeam.gdshader")
		beam_mat.set_shader_parameter("beam_color", Color(0.92, 0.86, 1.00) if _is_exoplanet else Color(1.00, 0.94, 0.74))
		beam_mat.set_shader_parameter("beam_opacity", 0.24)

		var beam_mm := MultiMesh.new()
		beam_mm.transform_format = MultiMesh.TRANSFORM_3D
		beam_mm.mesh = beam_quad
		beam_mm.instance_count = beam_targets.size() * 3
		var b_idx := 0
		for tgt in beam_targets:
			for cross_i in range(3):
				var yaw := 0.35 + float(cross_i) * (PI / 3.0)
				var xf := Transform3D(Basis.from_euler(Vector3(0.05, yaw, -0.10)), tgt + Vector3(0.0, 13.8, 0.0))
				beam_mm.set_instance_transform(b_idx, xf)
				b_idx += 1

		_sunbeam_mmi = MultiMeshInstance3D.new()
		_sunbeam_mmi.name = "WegC_GoldenSunbeams"
		_sunbeam_mmi.multimesh = beam_mm
		_sunbeam_mmi.material_override = beam_mat
		_sunbeam_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(_sunbeam_mmi)


func _spawn_peripheral_cloud_banks(parent: Node3D, loader: BlueprintLoader) -> void:
	# Soft atmospheric peripheral cloud-bank wisps high above the map edges & oceans (1 draw call!)
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261241

	var plane := PlaneMesh.new()
	plane.size = Vector2(1.0, 1.0)
	_peripheral_cloud_mat = ShaderMaterial.new()
	_peripheral_cloud_mat.shader = load("res://shaders/wegC_cloud_bank.gdshader")
	_peripheral_cloud_mat.set_shader_parameter("cloud_color", Color(0.96, 0.97, 1.00))
	_peripheral_cloud_mat.set_shader_parameter("cloud_opacity", 0.22)
	_peripheral_cloud_mat.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
	_peripheral_cloud_mat.set_shader_parameter("clear_radius", _clear_radius)
	_peripheral_cloud_mat.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)

	var ring_rx := 66.0 if _is_24x24_map else (36.0 if _is_large_map else 20.0)
	var ring_rz := 58.0 if _is_24x24_map else (32.0 if _is_large_map else 18.0)
	var count := 28 if _is_24x24_map else 18

	_peripheral_cloud_mm = MultiMesh.new()
	_peripheral_cloud_mm.transform_format = MultiMesh.TRANSFORM_3D
	_peripheral_cloud_mm.mesh = plane
	_peripheral_cloud_mm.instance_count = count
	_peripheral_clouds.clear()

	for i in range(count):
		var ang := (float(i) / float(count)) * TAU + rng.randf_range(-0.14, 0.14)
		var rad_mul := rng.randf_range(0.72, 1.32)
		var cx := cos(ang) * ring_rx * rad_mul
		var cz := sin(ang) * ring_rz * rad_mul
		var cy := rng.randf_range(16.5, 24.0)
		var sc_x := rng.randf_range(24.0, 44.0)
		var sc_z := sc_x * rng.randf_range(0.55, 0.85)
		var yaw := rng.randf_range(0.0, TAU)
		var entry := {
			"pos": Vector3(cx, cy, cz),
			"scale": Vector3(sc_x, 1.0, sc_z),
			"yaw": yaw,
			"speed": rng.randf_range(0.06, 0.14),
			"phase": rng.randf_range(0.0, TAU),
		}
		_peripheral_clouds.append(entry)
		_peripheral_cloud_mm.set_instance_transform(
			i,
			Transform3D(Basis.from_euler(Vector3(0.0, yaw, 0.0)).scaled(entry["scale"]), entry["pos"])
		)

	_peripheral_cloud_mmi = MultiMeshInstance3D.new()
	_peripheral_cloud_mmi.name = "WegC_PeripheralClouds"
	_peripheral_cloud_mmi.multimesh = _peripheral_cloud_mm
	_peripheral_cloud_mmi.material_override = _peripheral_cloud_mat
	_peripheral_cloud_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(_peripheral_cloud_mmi)


func _spawn_diorama_weather_clouds(parent: Node3D, loader: BlueprintLoader) -> void:
	# AURA — Adaptives Wetter-System (AWS):
	# 4 cohesive, towering, slow-gliding 3D Diorama Cloud Fronts (2 brooding ink-black supercell storm
	# banks + 2 luminous sunlit cream-white cumulus banks, 28 interlocking sculpted puffs each!) that
	# drift calmly with the wind and dynamically steer/part around focus, cities, land units & ships.
	if loader == null or _is_mars or _is_moon or _is_europa or _is_titan:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261209
	_lightning_rng.seed = 20261231

	_aura_world_half_x = maxf(absf(loader.max_x), 48.0) * 1.12
	_aura_world_half_z = maxf(absf(loader.max_z), 42.0) * 1.12

	# 4 cohesive, towering Diorama Supercell Weather Fronts (3 dramatic dark thunderstorm anvil
	# fronts across the continent & coastline + 1 bright companion cumulus bank that also darkens in Storm!).
	# As soon as the player zooms in via Zoom-to-Mouse, AURA smoothly disperses clouds from the focus!
	var front_specs := [
		{"pos": Vector2(-22.0, -14.0), "is_dark": true,  "span": 42.0, "width": 20.0, "alt": 8.8},
		{"pos": Vector2(22.0, -6.0),   "is_dark": true,  "span": 38.0, "width": 18.0, "alt": 9.4},
		{"pos": Vector2(-6.0, 22.0),   "is_dark": true,  "span": 36.0, "width": 17.0, "alt": 9.1},
		{"pos": Vector2(52.0, 24.0),   "is_dark": false, "span": 32.0, "width": 15.0, "alt": 9.6},
	]
	if loader.width < 20:
		for fs in front_specs:
			fs["pos"] = (fs["pos"] as Vector2) * 0.42
			fs["span"] = float(fs["span"]) * 0.55
			fs["width"] = float(fs["width"]) * 0.55

	var puffs_per_front := 28
	var curtains_per_front := 4

	_diorama_cloud_clusters.clear()
	for i in range(front_specs.size()):
		var spec: Dictionary = front_specs[i]
		var pos_xz: Vector2 = spec["pos"]
		var is_dark: bool = bool(spec["is_dark"])
		var span_len: float = float(spec["span"])
		var span_w: float = float(spec["width"])
		var alt_y: float = float(spec["alt"])
		var bank_yaw := rng.randf_range(-0.45, 0.45)
		var c_y := cos(bank_yaw)
		var s_y := sin(bank_yaw)

		# Sculpt a cohesive, dramatic multi-layered diorama cloud bank (flat dark base + towering cumulonimbus domes!)
		var puffs: Array = []
		for p_i in range(puffs_per_front):
			var u := (float(p_i) / float(puffs_per_front - 1)) * 2.0 - 1.0 # -1..+1 along the front
			var along := u * (span_len * 0.5) + rng.randf_range(-2.2, 2.2)
			var across := rng.randf_range(-span_w * 0.45, span_w * 0.45) * (1.0 - absf(u) * 0.35)
			var rx_p := along * c_y - across * s_y
			var rz_p := along * s_y + across * c_y
			# Center core rises higher into a towering supercell anvil dome; flanks stay lower & cohesive
			var dome_env := clampf(1.0 - absf(u) * 0.72, 0.25, 1.0)
			var is_upper_dome := (p_i % 3 == 0)
			var oy := (rng.randf_range(1.6, 3.8) * dome_env) if (is_upper_dome and is_dark) else (rng.randf_range(0.5, 1.8) * dome_env if is_upper_dome else rng.randf_range(-0.6, 0.7))
			var base_r := rng.randf_range(3.2, 5.2) * (0.75 + 0.35 * dome_env)
			if not is_dark:
				base_r *= 0.85
			puffs.append({
				"offset": Vector3(rx_p, oy, rz_p),
				"scale": Vector3(base_r * 1.24, base_r * (0.64 if is_upper_dome else 0.48), base_r * 1.02),
			})

		var curt_offsets: Array = []
		for ci in range(curtains_per_front):
			var cu := (float(ci) / float(curtains_per_front - 1)) * 1.4 - 0.7
			var ca := cu * (span_len * 0.45)
			curt_offsets.append(Vector2(ca * c_y, ca * s_y))

		var curt_h := clampf(alt_y - 0.35, 6.2, 9.6)
		_diorama_cloud_clusters.append({
			"pos_xz": pos_xz,
			"alt_y": alt_y,
			"live_pos": Vector3(pos_xz.x, alt_y, pos_xz.y),
			"speed": rng.randf_range(0.36, 0.54), # Calm, slow, dignified diorama drift!
			"phase": rng.randf_range(0.0, TAU),
			"is_dark": is_dark,
			"flash": 0.0,
			"puffs": puffs,
			"curtain_offsets": curt_offsets,
			"curtain_h": curt_h,
			"curtain_w": span_len * 0.38,
			"curtain_yaw": bank_yaw,
			"seed": rng.randf(),
		})

	var puff_sphere := SphereMesh.new()
	puff_sphere.radius = 1.0
	puff_sphere.height = 2.0
	puff_sphere.radial_segments = 20
	puff_sphere.rings = 12

	_diorama_cloud_mat = ShaderMaterial.new()
	_diorama_cloud_mat.shader = load("res://shaders/wegC_diorama_cloud.gdshader")
	_diorama_cloud_mat.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
	_diorama_cloud_mat.set_shader_parameter("clear_radius", _clear_radius)
	_diorama_cloud_mat.set_shader_parameter("clear_strength", _aura_zoom_part_weight)
	_diorama_cloud_mat.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)

	_diorama_cloud_mm = MultiMesh.new()
	_diorama_cloud_mm.transform_format = MultiMesh.TRANSFORM_3D
	_diorama_cloud_mm.use_custom_data = true
	_diorama_cloud_mm.mesh = puff_sphere
	_diorama_cloud_mm.instance_count = front_specs.size() * puffs_per_front

	var curt_quad := QuadMesh.new()
	curt_quad.size = Vector2(1.0, 1.0)

	_diorama_curtain_mat = ShaderMaterial.new()
	_diorama_curtain_mat.shader = load("res://shaders/wegC_cloud_curtain.gdshader")
	_diorama_curtain_mat.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
	_diorama_curtain_mat.set_shader_parameter("clear_radius", _clear_radius)
	_diorama_curtain_mat.set_shader_parameter("clear_strength", _aura_zoom_part_weight)
	_diorama_curtain_mat.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)

	_diorama_curtain_mm = MultiMesh.new()
	_diorama_curtain_mm.transform_format = MultiMesh.TRANSFORM_3D
	_diorama_curtain_mm.use_custom_data = true
	_diorama_curtain_mm.mesh = curt_quad
	_diorama_curtain_mm.instance_count = front_specs.size() * curtains_per_front

	var p_idx := 0
	var c_idx := 0
	for cl in _diorama_cloud_clusters:
		var center: Vector3 = cl["live_pos"]
		var sd: float = cl["seed"]
		var dk := 1.0 if bool(cl["is_dark"]) else 0.06
		for pf in (cl["puffs"] as Array):
			_diorama_cloud_mm.set_instance_transform(
				p_idx,
				Transform3D(Basis.IDENTITY.scaled(pf["scale"]), center + pf["offset"])
			)
			_diorama_cloud_mm.set_instance_custom_data(p_idx, Color(sd, dk, 0.0, 1.0))
			p_idx += 1
		var curt_h: float = cl["curtain_h"]
		var curt_w: float = cl["curtain_w"]
		var yaw_c: float = cl["curtain_yaw"]
		var curt_y := center.y - 0.50 - curt_h * 0.5
		for co in (cl["curtain_offsets"] as Array):
			var c_off: Vector2 = co
			_diorama_curtain_mm.set_instance_transform(
				c_idx,
				Transform3D(Basis.from_euler(Vector3(0.0, yaw_c, 0.0)).scaled(Vector3(curt_w, curt_h, 1.0)), Vector3(center.x + c_off.x, curt_y, center.z + c_off.y))
			)
			_diorama_curtain_mm.set_instance_custom_data(c_idx, Color(sd, 0.0, 0.0, 1.0))
			c_idx += 1

	_diorama_cloud_mmi = MultiMeshInstance3D.new()
	_diorama_cloud_mmi.name = "WegC_DioramaWeatherClouds"
	_diorama_cloud_mmi.multimesh = _diorama_cloud_mm
	_diorama_cloud_mmi.material_override = _diorama_cloud_mat
	_diorama_cloud_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_diorama_cloud_mmi.visible = true
	parent.add_child(_diorama_cloud_mmi)

	_diorama_curtain_mmi = MultiMeshInstance3D.new()
	_diorama_curtain_mmi.name = "WegC_DioramaWeatherCurtains"
	_diorama_curtain_mmi.multimesh = _diorama_curtain_mm
	_diorama_curtain_mmi.material_override = _diorama_curtain_mat
	_diorama_curtain_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_diorama_curtain_mmi.visible = false
	parent.add_child(_diorama_curtain_mmi)

	# 2. Build 5 AAA Fractal Plasma 3D Lightning Bolts (white-hot core + electric cyan-violet ionization halo + live ground flash!)
	_lightning_mat = ShaderMaterial.new()
	_lightning_mat.shader = load("res://shaders/civitas3_lightning_bolt.gdshader")
	_lightning_mat.set_shader_parameter("intensity", 6.8)

	_lightning_bolts.clear()
	for bi in range(5):
		var bolt_mi := MeshInstance3D.new()
		bolt_mi.name = "WegC_CoastalLightning_%d" % bi
		bolt_mi.mesh = _build_jagged_lightning_mesh(bi * 37 + 11)
		bolt_mi.material_override = _lightning_mat
		bolt_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		bolt_mi.visible = false
		parent.add_child(bolt_mi)

		# Real transient OmniLight3D at ground strike point so terrain, trees & ocean flash electric blue-white!
		var strike_light := OmniLight3D.new()
		strike_light.name = "StrikeLight"
		strike_light.light_color = Color(0.66, 0.86, 1.00)
		strike_light.light_energy = 7.5
		strike_light.omni_range = 34.0
		strike_light.omni_attenuation = 1.35
		strike_light.shadow_enabled = false
		strike_light.position = Vector3(0.0, -0.82, 0.0)
		bolt_mi.add_child(strike_light)

		_lightning_bolts.append({
			"node": bolt_mi,
			"timer": 0.0,
			"duration": 0.42,
			"cluster_idx": -1,
		})


func _build_jagged_lightning_mesh(seed_val: int) -> ArrayMesh:
	# High-detail 14-segment fractal vertical lightning bolt (y=0 cloud belly -> y=-1.0 ground)
	# with 5 primary jagged forks + 3 delicate micro-branches & full UV plasma halo!
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_val
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var main_pts: Array[Vector3] = []
	var segs := 14
	var cur := Vector3.ZERO
	main_pts.append(cur)
	for s in range(1, segs + 1):
		var t := float(s) / float(segs)
		var env := sin(t * PI)
		var jitter := (0.04 + env * 0.13)
		cur = Vector3(
			cur.x * 0.62 + rng.randf_range(-jitter, jitter),
			-t,
			cur.z * 0.62 + rng.randf_range(-jitter, jitter)
		)
		main_pts.append(cur)

	# Wide halo ribbon (shader renders razor-sharp white-hot core inside wide electric cyan-violet plasma aura!)
	_append_bolt_ribbon(st, main_pts, 0.165)

	# Five jagged fractal primary forks + micro sub-twigs
	for b_idx in [2, 4, 6, 8, 10]:
		if b_idx < main_pts.size():
			var start_p: Vector3 = main_pts[b_idx]
			var side_dir := Vector3(rng.randf_range(-0.24, 0.24), -0.11, rng.randf_range(-0.24, 0.24))
			var p1 := start_p + side_dir * 0.55 + Vector3(rng.randf_range(-0.04, 0.04), -0.02, rng.randf_range(-0.04, 0.04))
			var p2 := start_p + side_dir * 1.15
			var p3 := p2 + Vector3(side_dir.x * 0.85 + rng.randf_range(-0.05, 0.05), -0.14, side_dir.z * 0.85 + rng.randf_range(-0.05, 0.05))
			_append_bolt_ribbon(st, [start_p, p1, p2, p3], 0.088)
			# Delicate micro-twig off mid-branch
			if b_idx in [4, 6, 8]:
				var twig_end := p2 + Vector3(-side_dir.z * 0.55, -0.10, side_dir.x * 0.55)
				_append_bolt_ribbon(st, [p1, p2, twig_end], 0.046)

	return st.commit()


func _append_bolt_ribbon(st: SurfaceTool, pts: Array[Vector3], half_w: float) -> void:
	var n := pts.size()
	for i in range(n - 1):
		var a := pts[i]
		var b := pts[i + 1]
		var v0_y := float(i) / float(maxi(n - 1, 1))
		var v1_y := float(i + 1) / float(maxi(n - 1, 1))
		var w0 := half_w * (1.0 - v0_y * 0.50)
		var w1 := half_w * (1.0 - v1_y * 0.50)
		# Crossed ribbons (X-axis and Z-axis) with UV.x = 0..1 across width for plasma core+halo shader!
		for axis: Vector3 in [Vector3(1, 0, 0), Vector3(0, 0, 1)]:
			var p0: Vector3 = a - axis * w0
			var p1: Vector3 = a + axis * w0
			var p2: Vector3 = b + axis * w1
			var p3: Vector3 = b - axis * w1
			st.set_uv(Vector2(0.0, v0_y)); st.add_vertex(p0)
			st.set_uv(Vector2(1.0, v0_y)); st.add_vertex(p1)
			st.set_uv(Vector2(1.0, v1_y)); st.add_vertex(p2)
			st.set_uv(Vector2(0.0, v0_y)); st.add_vertex(p0)
			st.set_uv(Vector2(1.0, v1_y)); st.add_vertex(p2)
			st.set_uv(Vector2(0.0, v1_y)); st.add_vertex(p3)


func _step_coastal_lightning(delta: float, is_storm_mode: bool, storm_candidates: Array[int]) -> void:
	for lb in _lightning_bolts:
		var node: Node3D = lb["node"]
		if not is_instance_valid(node):
			continue
		var t: float = float(lb["timer"])
		if t > 0.0:
			t -= delta
			lb["timer"] = t
			if t <= 0.0 or not is_storm_mode:
				node.visible = false
			else:
				# Realistic double-flicker visibility
				var u := 1.0 - (t / maxf(float(lb["duration"]), 0.05))
				node.visible = (u < 0.42) or (u > 0.56 and u < 0.92)
		else:
			node.visible = false

	if not is_storm_mode or storm_candidates.is_empty():
		return

	_lightning_cooldown -= delta
	if _lightning_cooldown > 0.0:
		return

	_lightning_cooldown = _lightning_rng.randf_range(0.45, 1.35)
	for lb in _lightning_bolts:
		if float(lb["timer"]) <= 0.0:
			var cl_idx: int = storm_candidates[_lightning_rng.randi_range(0, storm_candidates.size() - 1)]
			var cl: Dictionary = _diorama_cloud_clusters[cl_idx]
			var cpos: Vector3 = cl["live_pos"]
			# Strike from a random offset along the wide supercell front belly!
			var strike_off := Vector2(_lightning_rng.randf_range(-11.0, 11.0), _lightning_rng.randf_range(-5.5, 5.5))
			var bolt_h := maxf(cpos.y - 0.15, 5.6)
			var node: Node3D = lb["node"]
			node.position = Vector3(cpos.x + strike_off.x, cpos.y - 0.30, cpos.z + strike_off.y)
			node.rotation = Vector3(0.0, _lightning_rng.randf_range(0.0, TAU), 0.0)
			node.scale = Vector3(bolt_h, bolt_h, bolt_h)
			node.visible = true
			lb["duration"] = _lightning_rng.randf_range(0.42, 0.65)
			lb["timer"] = lb["duration"]
			lb["cluster_idx"] = cl_idx
			cl["flash"] = 2.60
			_lightning_light_boost = 1.25
			if on_thunder_strike.is_valid():
				var pan := clampf(node.position.x / maxf(_aura_world_half_x * 0.65, 35.0), -0.75, 0.75)
				on_thunder_strike.call(_lightning_rng.randf_range(0.70, 1.0), pan)
			break


func _spawn_golden_pollen_motes(parent: Node3D, loader: BlueprintLoader) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 2026115

	var mote_mesh := SphereMesh.new()
	mote_mesh.radius = 0.040
	mote_mesh.height = 0.080
	mote_mesh.radial_segments = 6
	mote_mesh.rings = 4

	var mote_mat := StandardMaterial3D.new()
	mote_mat.albedo_color = Color(1.00, 0.95, 0.68, 1.0)
	mote_mat.emission_enabled = true
	mote_mat.emission = Color(1.00, 0.92, 0.56)
	mote_mat.emission_energy_multiplier = 1.45
	mote_mat.roughness = 0.4
	mote_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_pollen_mat = mote_mat

	var count := 140 if _is_24x24_map else (100 if _is_large_map else 60)
	var rx := 50.0 if _is_24x24_map else (28.0 if _is_large_map else 13.5)
	var rz := 42.0 if _is_24x24_map else (24.0 if _is_large_map else 10.5)

	_pollen_mm = MultiMesh.new()
	_pollen_mm.transform_format = MultiMesh.TRANSFORM_3D
	_pollen_mm.mesh = mote_mesh
	_pollen_mm.instance_count = count

	_pollen_seeds.clear()
	for i in range(count):
		var px := rng.randf_range(-rx, rx)
		var pz := rng.randf_range(-rz, rz)
		var ground_y := maxf(loader.terrain_height(px, pz), 0.1) if loader else 0.2
		var py := ground_y + rng.randf_range(0.55, 2.90)
		var sc := rng.randf_range(0.55, 1.15)
		_pollen_seeds.append({
			"pos": Vector3(px, py, pz),
			"phase": rng.randf_range(0.0, TAU),
			"speed": rng.randf_range(0.35, 0.78),
			"scale": sc,
		})
		_pollen_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), Vector3(px, py, pz)))

	_pollen_mmi = MultiMeshInstance3D.new()
	_pollen_mmi.name = "WegC_GoldenPollenMotes"
	_pollen_mmi.multimesh = _pollen_mm
	_pollen_mmi.material_override = mote_mat
	_pollen_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(_pollen_mmi)


func _spawn_warm_fireflies(parent: Node3D, loader: BlueprintLoader) -> void:
	# Original Civitas 1 Warm Glowing Fireflies — 100% GPU-animated MultiMesh (1 draw call, 0 CPU overhead!)
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261247

	var habitat_tiles: Array[Dictionary] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b in [
			"wildflowerMeadow", "lavenderMeadow", "sunflowerMeadow", "orchardHillside",
			"crystalPond", "glacialLake", "mistySwamp", "grassland", "meadow",
			"oakForest", "birchForest", "mixedForest", "cherryBlossomGrove", "crimsonMapleGrove",
		]:
			habitat_tiles.append(tile)
	if habitat_tiles.is_empty():
		return

	var ff_mesh := SphereMesh.new()
	ff_mesh.radius = 0.092
	ff_mesh.height = 0.184
	ff_mesh.radial_segments = 8
	ff_mesh.rings = 5

	_firefly_mat = ShaderMaterial.new()
	_firefly_mat.shader = load("res://shaders/civitas1_fireflies.gdshader")
	_firefly_mat.set_shader_parameter("glow_boost", 1.95)

	var target_count := 130 if _is_24x24_map else 65
	_firefly_mm = MultiMesh.new()
	_firefly_mm.transform_format = MultiMesh.TRANSFORM_3D
	_firefly_mm.use_custom_data = true
	_firefly_mm.mesh = ff_mesh
	_firefly_mm.instance_count = target_count
	_firefly_seeds.clear()

	for i in range(target_count):
		var tile: Dictionary = habitat_tiles[i % habitat_tiles.size()]
		var cx := float(tile["cx"]) + rng.randf_range(-2.6, 2.6)
		var cz := float(tile["cz"]) + rng.randf_range(-2.6, 2.6)
		var gy := maxf(loader.terrain_height(cx, cz), 0.12)
		var py := gy + rng.randf_range(0.65, 2.85)
		var sc := rng.randf_range(0.80, 1.45)
		_firefly_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, Vector3(cx, py, cz)))
		_firefly_mm.set_instance_custom_data(i, Color(
			rng.randf_range(0.0, TAU),
			rng.randf_range(0.45, 0.95),
			sc,
			rng.randf_range(0.85, 1.55)
		))

	_firefly_mmi = MultiMeshInstance3D.new()
	_firefly_mmi.name = "WegC_Fireflies"
	_firefly_mmi.multimesh = _firefly_mm
	_firefly_mmi.material_override = _firefly_mat
	_firefly_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_firefly_mmi.visible = (_time_mode != "day" and _season_mode != "winter")
	parent.add_child(_firefly_mmi)


func _spawn_civitas1_soaring_birds(parent: Node3D, loader: BlueprintLoader) -> void:
	# Original Civitas 1 Soaring Bird Flocks (ported from WildlifeController.Prototypes.cs + WildlifeShaderFactory.cs)
	# 100% GPU vertex-animated wing-flapping bursts + thermal gliding in 1 single draw call!
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 2026119

	var sky_tiles: Array[Dictionary] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if not (b in ["deepOcean", "ocean", "volcano"]):
			sky_tiles.append(tile)
	if sky_tiles.is_empty():
		return

	# Build exact original Civitas 1 swept-wing bird mesh (scaled 4.8x to our Weg C world units)
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var s := 4.8
	var c_body := Color("#2B3542")
	var c_inner := Color("#4A586B")
	var c_tip := Color("#909EAE")

	# Sleek fuselage wedge & tail fan
	var _add_tri := func(a: Vector3, b: Vector3, c: Vector3, col: Color) -> void:
		var n := (b - a).cross(c - a)
		n = n.normalized() if n.length_squared() > 1e-6 else Vector3.UP
		st.set_normal(n); st.set_color(col); st.add_vertex(a * s)
		st.set_normal(n); st.set_color(col); st.add_vertex(b * s)
		st.set_normal(n); st.set_color(col); st.add_vertex(c * s)

	# Fuselage top + keel
	_add_tri.call(Vector3(0.0, 0.012, -0.060), Vector3(-0.020, 0.0, 0.030), Vector3(0.020, 0.0, 0.030), c_body)
	_add_tri.call(Vector3(0.0, -0.012, -0.052), Vector3(0.020, 0.0, 0.030), Vector3(-0.020, 0.0, 0.030), c_body)
	# Tail fan
	_add_tri.call(Vector3(-0.030, 0.006, 0.078), Vector3(0.030, 0.006, 0.078), Vector3(0.0, 0.002, 0.022), c_inner)
	# Left swept wing (inner + outer tip)
	_add_tri.call(Vector3(-0.016, 0.005, -0.028), Vector3(-0.180, 0.015, 0.030), Vector3(-0.016, 0.005, 0.034), c_inner)
	_add_tri.call(Vector3(-0.016, 0.005, -0.028), Vector3(-0.140, 0.011, -0.020), Vector3(-0.180, 0.015, 0.030), c_tip)
	# Right swept wing (inner + outer tip)
	_add_tri.call(Vector3(0.016, 0.005, -0.028), Vector3(0.016, 0.005, 0.034), Vector3(0.180, 0.015, 0.030), c_inner)
	_add_tri.call(Vector3(0.016, 0.005, -0.028), Vector3(0.180, 0.015, 0.030), Vector3(0.140, 0.011, -0.020), c_tip)

	var bird_mesh := st.commit()

	_soaring_birds_mat = ShaderMaterial.new()
	_soaring_birds_mat.shader = load("res://shaders/civitas1_soaring_bird.gdshader")

	var flock_count := 13 if _is_24x24_map else 7
	var birds: Array[Dictionary] = []
	for fi in range(flock_count):
		var tile: Dictionary = sky_tiles[rng.randi_range(0, sky_tiles.size() - 1)]
		var base_x := float(tile["cx"])
		var base_z := float(tile["cz"])
		var gy := maxf(loader.terrain_height(base_x, base_z), 0.5)
		var base_y := gy + rng.randf_range(7.8, 13.8)
		var flock_phase := rng.randf_range(0.0, TAU)
		var flock_orbit := rng.randf_range(3.2, 6.4)
		var flock_size := rng.randi_range(3, 5)
		for bi in range(flock_size):
			# V-formation spacing inside the soaring flock
			var wing_idx := float(bi) - float(flock_size - 1) * 0.5
			var off := Vector3(wing_idx * 1.45, absf(wing_idx) * 0.18 + rng.randf_range(-0.25, 0.25), absf(wing_idx) * 1.15)
			birds.append({
				"pos": Vector3(base_x, base_y, base_z) + off,
				"scale": rng.randf_range(0.86, 1.18),
				"phase": flock_phase + float(bi) * 0.32,
				"flap_speed": rng.randf_range(4.4, 5.8),
				"glide_amp": rng.randf_range(0.32, 0.58),
				"orbit_r": flock_orbit + float(bi) * 0.28,
			})

	_soaring_birds_mm = MultiMesh.new()
	_soaring_birds_mm.transform_format = MultiMesh.TRANSFORM_3D
	_soaring_birds_mm.use_custom_data = true
	_soaring_birds_mm.mesh = bird_mesh
	_soaring_birds_mm.instance_count = birds.size()

	for i in range(birds.size()):
		var b_entry: Dictionary = birds[i]
		var sc: float = float(b_entry["scale"])
		_soaring_birds_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), b_entry["pos"]))
		_soaring_birds_mm.set_instance_custom_data(i, Color(
			float(b_entry["phase"]),
			float(b_entry["flap_speed"]),
			float(b_entry["glide_amp"]),
			float(b_entry["orbit_r"])
		))

	_soaring_birds_mmi = MultiMeshInstance3D.new()
	_soaring_birds_mmi.name = "WegC_Civitas1SoaringBirds"
	_soaring_birds_mmi.multimesh = _soaring_birds_mm
	_soaring_birds_mmi.material_override = _soaring_birds_mat
	_soaring_birds_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	_soaring_birds_mmi.visible = (_time_mode != "night" and _weather_mode != "storm")
	parent.add_child(_soaring_birds_mmi)


func _spawn_tropical_mosquito_swarms(parent: Node3D, loader: BlueprintLoader) -> void:
	# 100% GPU-animated Tropical & Marsh Mosquito Swarms (1 draw call, 0 CPU overhead!)
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261299

	var marsh_tiles: Array[Dictionary] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b in ["tropicalJungle", "mangroveDelta", "mistySwamp", "crystalPond", "cypressSwamp"]:
			marsh_tiles.append(tile)
	if marsh_tiles.is_empty():
		return

	var mq_mesh := SphereMesh.new()
	mq_mesh.radius = 0.042
	mq_mesh.height = 0.064
	mq_mesh.radial_segments = 6
	mq_mesh.rings = 4

	_mosquito_mat = ShaderMaterial.new()
	_mosquito_mat.shader = load("res://shaders/civitas1_mosquitoes.gdshader")

	var swarms := mini(marsh_tiles.size(), 18 if _is_24x24_map else 8)
	var per_swarm := 10
	var total := swarms * per_swarm
	_mosquito_mm = MultiMesh.new()
	_mosquito_mm.transform_format = MultiMesh.TRANSFORM_3D
	_mosquito_mm.use_custom_data = true
	_mosquito_mm.mesh = mq_mesh
	_mosquito_mm.instance_count = total

	var idx := 0
	for si in range(swarms):
		var tile: Dictionary = marsh_tiles[(si * 3) % marsh_tiles.size()]
		var cx := float(tile["cx"]) + rng.randf_range(-1.2, 1.2)
		var cz := float(tile["cz"]) + rng.randf_range(-1.2, 1.2)
		var gy := maxf(loader.terrain_height(cx, cz), 0.15)
		for _mi in range(per_swarm):
			var pos := Vector3(cx + rng.randf_range(-0.45, 0.45), gy + rng.randf_range(0.55, 1.55), cz + rng.randf_range(-0.45, 0.45))
			_mosquito_mm.set_instance_transform(idx, Transform3D(Basis.IDENTITY, pos))
			_mosquito_mm.set_instance_custom_data(idx, Color(
				rng.randf_range(0.0, TAU),
				rng.randf_range(2.6, 4.4),
				rng.randf_range(0.75, 1.25),
				rng.randf_range(0.35, 0.85)
			))
			idx += 1

	_mosquito_mmi = MultiMeshInstance3D.new()
	_mosquito_mmi.name = "WegC_TropicalMosquitoSwarms"
	_mosquito_mmi.multimesh = _mosquito_mm
	_mosquito_mmi.material_override = _mosquito_mat
	_mosquito_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_mosquito_mmi.visible = (_season_mode != "winter" and _weather_mode != "storm")
	parent.add_child(_mosquito_mmi)


func _spawn_blossom_petals_and_maple_leaves(parent: Node3D, loader: BlueprintLoader) -> void:
	# Floating Cherry Blossom Petals & Autumn Maple Leaves (1 single batched draw call!)
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261248

	var entries: Array[Dictionary] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		var col := Color.WHITE
		var per_tile := 0
		if b == "cherryBlossomGrove":
			col = Color(0.99, 0.72, 0.82)
			per_tile = 9
		elif b == "crimsonMapleGrove":
			col = Color(0.92, 0.30, 0.14)
			per_tile = 9
		elif b == "birchForest":
			col = Color(0.96, 0.74, 0.24)
			per_tile = 5
		for _k in range(per_tile):
			var px := float(tile["cx"]) + rng.randf_range(-2.3, 2.3)
			var pz := float(tile["cz"]) + rng.randf_range(-2.3, 2.3)
			var gy := maxf(loader.terrain_height(px, pz), 0.15)
			entries.append({
				"pos": Vector3(px, gy + 0.45, pz),
				"phase": rng.randf_range(0.0, 1.0),
				"speed": rng.randf_range(0.45, 0.85),
				"scale": rng.randf_range(0.075, 0.13),
				"color": col,
			})
	if entries.is_empty():
		return

	var quad := QuadMesh.new()
	quad.size = Vector2(1.0, 0.68)

	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.roughness = 0.72
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_PER_VERTEX

	_petal_mm = MultiMesh.new()
	_petal_mm.transform_format = MultiMesh.TRANSFORM_3D
	_petal_mm.use_colors = true
	_petal_mm.mesh = quad
	_petal_mm.instance_count = entries.size()
	_petal_seeds = entries

	for i in range(entries.size()):
		var e: Dictionary = entries[i]
		_petal_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * float(e["scale"])), e["pos"]))
		_petal_mm.set_instance_color(i, e["color"])

	_petal_mmi = MultiMeshInstance3D.new()
	_petal_mmi.name = "WegC_PetalsAndLeaves"
	_petal_mmi.multimesh = _petal_mm
	_petal_mmi.material_override = mat
	_petal_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(_petal_mmi)


func _spawn_geyser_steam_and_volcanic_embers(parent: Node3D, loader: BlueprintLoader) -> void:
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261249

	# 1. Geyser & Thermal Spring Steam Plumes (1 draw call)
	_geyser_seeds.clear()
	for tile in loader.tiles:
		if tile["biome"] == "geyserBasin" or tile["biome"] == "thermalSprings":
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			var gy := maxf(loader.terrain_height(cx, cz), 0.15)
			var t_ph := rng.randf_range(0.0, TAU)
			var puff_n := 6 if tile["biome"] == "thermalSprings" else 8
			for k in range(puff_n):
				_geyser_seeds.append({
					"pos": Vector3(cx + rng.randf_range(-1.1, 1.1), gy + 0.25, cz + rng.randf_range(-1.1, 1.1)),
					"phase": float(k) / float(puff_n) + rng.randf_range(0.0, 0.12),
					"tile_phase": t_ph,
					"scale": rng.randf_range(0.55, 1.05),
				})
	if not _geyser_seeds.is_empty():
		var puff_mesh := SphereMesh.new()
		puff_mesh.radius = 0.45
		puff_mesh.height = 0.80
		puff_mesh.radial_segments = 8
		puff_mesh.rings = 5
		var steam_mat := StandardMaterial3D.new()
		steam_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		steam_mat.albedo_color = Color(0.94, 0.97, 1.00, 0.34)
		steam_mat.roughness = 0.95
		steam_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		steam_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED

		_geyser_mm = MultiMesh.new()
		_geyser_mm.transform_format = MultiMesh.TRANSFORM_3D
		_geyser_mm.mesh = puff_mesh
		_geyser_mm.instance_count = _geyser_seeds.size()
		for i in range(_geyser_seeds.size()):
			var g: Dictionary = _geyser_seeds[i]
			_geyser_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * float(g["scale"])), g["pos"]))

		_geyser_mmi = MultiMeshInstance3D.new()
		_geyser_mmi.name = "WegC_GeyserSteam"
		_geyser_mmi.multimesh = _geyser_mm
		_geyser_mmi.material_override = steam_mat
		_geyser_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(_geyser_mmi)

	# 2. Active Volcanoes (#120): Billowing Smoke Plume + Pulsing Molten Crater Glow + Parabolic Ember Eruptions!
	_ember_seeds.clear()
	_volcano_plume_seeds.clear()
	_volcano_lights.clear()
	var volcano_centers: Array[Vector3] = []
	for tile in loader.tiles:
		if tile["biome"] == "volcanicCaldera":
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			var gy := maxf(loader.terrain_height(cx, cz), 0.45)
			var crater_top := Vector3(cx, gy + 1.12, cz)
			volcano_centers.append(crater_top)
			for k in range(28):
				_ember_seeds.append({
					"pos": Vector3(cx + rng.randf_range(-0.65, 0.65), crater_top.y + 0.10, cz + rng.randf_range(-0.65, 0.65)),
					"phase": float(k) / 28.0 + rng.randf_range(0.0, 0.05),
					"scale": rng.randf_range(0.08, 0.16),
					"ang": rng.randf_range(0.0, TAU),
					"spread": rng.randf_range(1.6, 3.8),
					"peak_h": rng.randf_range(3.6, 6.8),
				})
			for p_i in range(14):
				_volcano_plume_seeds.append({
					"pos": Vector3(cx + rng.randf_range(-0.55, 0.55), crater_top.y + 0.35, cz + rng.randf_range(-0.55, 0.55)),
					"phase": float(p_i) / 14.0,
					"scale": rng.randf_range(1.25, 1.95),
					"rise_h": rng.randf_range(9.5, 13.5),
				})

	if not _ember_seeds.is_empty():
		var ember_mesh := SphereMesh.new()
		ember_mesh.radius = 0.55
		ember_mesh.height = 1.10
		ember_mesh.radial_segments = 6
		ember_mesh.rings = 4
		var ember_mat := StandardMaterial3D.new()
		ember_mat.albedo_color = Color(1.00, 0.58, 0.18, 1.0)
		ember_mat.emission_enabled = true
		ember_mat.emission = Color(1.00, 0.42, 0.08)
		ember_mat.emission_energy_multiplier = 4.2
		ember_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED

		_ember_mm = MultiMesh.new()
		_ember_mm.transform_format = MultiMesh.TRANSFORM_3D
		_ember_mm.mesh = ember_mesh
		_ember_mm.instance_count = _ember_seeds.size()
		for i in range(_ember_seeds.size()):
			var e: Dictionary = _ember_seeds[i]
			_ember_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * float(e["scale"])), e["pos"]))

		_ember_mmi = MultiMeshInstance3D.new()
		_ember_mmi.name = "WegC_VolcanicEmbers"
		_ember_mmi.multimesh = _ember_mm
		_ember_mmi.material_override = ember_mat
		_ember_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(_ember_mmi)

	if not _volcano_plume_seeds.is_empty():
		var plume_sphere := SphereMesh.new()
		plume_sphere.radius = 0.85
		plume_sphere.height = 1.60
		plume_sphere.radial_segments = 10
		plume_sphere.rings = 6

		_volcano_plume_mat = ShaderMaterial.new()
		_volcano_plume_mat.shader = load("res://shaders/wegC_volcano_plume.gdshader")
		_volcano_plume_mat.set_shader_parameter("night_glow_boost", 0.65)

		_volcano_plume_mm = MultiMesh.new()
		_volcano_plume_mm.transform_format = MultiMesh.TRANSFORM_3D
		_volcano_plume_mm.use_custom_data = true
		_volcano_plume_mm.mesh = plume_sphere
		_volcano_plume_mm.instance_count = _volcano_plume_seeds.size()
		for i in range(_volcano_plume_seeds.size()):
			var vp: Dictionary = _volcano_plume_seeds[i]
			_volcano_plume_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * float(vp["scale"])), vp["pos"]))
			_volcano_plume_mm.set_instance_custom_data(i, Color(float(vp["phase"]), float(vp["phase"]), 0.0, 1.0))

		_volcano_plume_mmi = MultiMeshInstance3D.new()
		_volcano_plume_mmi.name = "WegC_VolcanoSmokePlume"
		_volcano_plume_mmi.multimesh = _volcano_plume_mm
		_volcano_plume_mmi.material_override = _volcano_plume_mat
		_volcano_plume_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(_volcano_plume_mmi)

	if not volcano_centers.is_empty():
		# Textured Crusted-Basalt Magma Caldera Disc (deeply recessed inside jagged dark-basalt crater throat!)
		var lava_disc := CylinderMesh.new()
		lava_disc.top_radius = 0.84
		lava_disc.bottom_radius = 0.72
		lava_disc.height = 0.12
		lava_disc.radial_segments = 20

		_volcano_glow_mat = ShaderMaterial.new()
		_volcano_glow_mat.shader = load("res://shaders/wegC_volcano_lava.gdshader")
		_volcano_glow_mat.set_shader_parameter("pulse_speed", 1.15)
		_volcano_glow_mat.set_shader_parameter("glow_intensity", 2.5)

		var glow_mm := MultiMesh.new()
		glow_mm.transform_format = MultiMesh.TRANSFORM_3D
		glow_mm.mesh = lava_disc
		glow_mm.instance_count = volcano_centers.size()
		var lights_root := Node3D.new()
		lights_root.name = "WegC_VolcanoLights"
		parent.add_child(lights_root)

		for i in range(volcano_centers.size()):
			var cpos: Vector3 = volcano_centers[i]
			glow_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, cpos))
			var light := OmniLight3D.new()
			light.name = "VolcanoGlow_%d" % i
			light.light_color = Color(1.00, 0.42, 0.12)
			light.light_energy = 2.6
			light.omni_range = 16.0
			light.omni_attenuation = 1.4
			light.shadow_enabled = false
			light.position = cpos + Vector3(0.0, 1.1, 0.0)
			lights_root.add_child(light)
			_volcano_lights.append(light)

		_volcano_glow_mmi = MultiMeshInstance3D.new()
		_volcano_glow_mmi.name = "WegC_VolcanoCraterGlow"
		_volcano_glow_mmi.multimesh = glow_mm
		_volcano_glow_mmi.material_override = _volcano_glow_mat
		_volcano_glow_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(_volcano_glow_mmi)


func _spawn_fish_water_ripples(parent: Node3D, loader: BlueprintLoader) -> void:
	# Delicate expanding water ripples around FishShoal / Tuna / Crabs (1 draw call!)
	if loader == null:
		return
	var anchors: Array[Vector3] = []
	for tile in loader.tiles:
		var res: String = tile["resource"]
		if res == "fishShoal" or res == "tuna" or res == "crabs" or res == "coralFish":
			anchors.append(Vector3(float(tile["cx"]), 0.035, float(tile["cz"])))
	if anchors.is_empty():
		return

	var plane := PlaneMesh.new()
	plane.size = Vector2(3.6, 3.6)
	var ripple_mat := ShaderMaterial.new()
	ripple_mat.shader = load("res://shaders/wegC_water_ripple.gdshader")
	ripple_mat.set_shader_parameter("ripple_color", Color(0.86, 0.96, 0.98))
	ripple_mat.set_shader_parameter("ripple_opacity", 0.42)

	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = plane
	mm.instance_count = anchors.size()
	for i in range(anchors.size()):
		mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, anchors[i]))

	_ripple_mmi = MultiMeshInstance3D.new()
	_ripple_mmi.name = "WegC_WaterRipples"
	_ripple_mmi.multimesh = mm
	_ripple_mmi.material_override = ripple_mat
	_ripple_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(_ripple_mmi)


func _spawn_blue_hole_atoll(parent: Node3D, loader: BlueprintLoader) -> void:
	# Civitas 3 — Great Blue Hole & Coral Atoll Ocean Landmark (inspired by Andreas's Belize aerial photo!)
	# Spawns in a guaranteed open-ocean pocket on Earth & CoralAtollKarstWorld exoplanets (1 draw call!).
	if loader == null or _is_mars or _is_moon or _is_europa or _is_titan:
		return
	# Spawn Great Blue Hole Atoll on CoralAtollKarstWorld exoplanets (keeps Real-World Earth oceans 100% authentic!)
	var is_atoll_exo := _is_exoplanet and str(_exo_profile.get("theme_id", "")) == "CoralAtollKarstWorld"
	if not is_atoll_exo:
		return

	# Build fast lookup of ocean tiles to find a clean open-water spot near the eastern strait
	var ocean_set := {}
	for tile in loader.tiles:
		if str(tile.get("biome", "")) == "ocean":
			ocean_set[Vector2i(int(tile.get("q", 0)), int(tile.get("r", 0)))] = tile

	var best_pos := Vector3.ZERO
	var best_score := -1e9
	for key in ocean_set.keys():
		var q: int = key.x
		var r: int = key.y
		var all_water := true
		for dr in range(-2, 3):
			for dq in range(-2, 3):
				if not ocean_set.has(Vector2i(q + dq, r + dr)):
					all_water = false
					break
			if not all_water:
				break
		if not all_water:
			continue
		var tile: Dictionary = ocean_set[key]
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		# Prefer visible eastern/northeastern ocean near the continent coast (around x=+36, z=-18)
		var score := -Vector2(cx - 38.0, cz + 18.0).length()
		if score > best_score:
			best_score = score
			best_pos = Vector3(cx, 0.045, cz)

	if best_score < -1e8:
		return

	var plane := PlaneMesh.new()
	plane.size = Vector2(18.5, 18.5)
	var atoll_mat := ShaderMaterial.new()
	atoll_mat.shader = load("res://shaders/civitas3_blue_hole_atoll.gdshader")
	var atoll_mi := MeshInstance3D.new()
	atoll_mi.name = "WegC_BlueHoleAtoll"
	atoll_mi.mesh = plane
	atoll_mi.material_override = atoll_mat
	atoll_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	atoll_mi.position = best_pos
	atoll_mi.rotation = Vector3(0.0, 0.42, 0.0)
	parent.add_child(atoll_mi)


func _spawn_peripheral_weather_precip(parent: Node3D, loader: BlueprintLoader) -> void:
	# Peripheral Rain Streaks & Northern Snow Flurries (each 1 draw call, hidden when weather == clear!)
	if loader == null:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261201

	var rx := 58.0 if _is_24x24_map else 32.0
	var rz := 50.0 if _is_24x24_map else 28.0

	# 1. Rain streaks
	var rain_quad := QuadMesh.new()
	rain_quad.size = Vector2(0.065, 1.55)
	_rain_mat = ShaderMaterial.new()
	_rain_mat.shader = load("res://shaders/wegC_weather_precip.gdshader")
	_rain_mat.set_shader_parameter("precip_color", Color(0.78, 0.88, 0.98))
	_rain_mat.set_shader_parameter("precip_opacity", 0.56)
	_rain_mat.set_shader_parameter("is_snow", false)
	_rain_mat.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
	_rain_mat.set_shader_parameter("clear_radius", _clear_radius)
	_rain_mat.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)

	var rain_count := 420 if _is_24x24_map else 240
	_rain_mm = MultiMesh.new()
	_rain_mm.transform_format = MultiMesh.TRANSFORM_3D
	_rain_mm.mesh = rain_quad
	_rain_mm.instance_count = rain_count
	_rain_drops.clear()
	for i in range(rain_count):
		var px := rng.randf_range(-rx, rx)
		var pz := rng.randf_range(-rz, rz)
		var gy := maxf(loader.terrain_height(px, pz), 0.1)
		var span := rng.randf_range(16.0, 24.0)
		var sc := Vector3(rng.randf_range(0.8, 1.3), rng.randf_range(0.85, 1.45), 1.0)
		_rain_drops.append({
			"pos": Vector3(px, gy, pz),
			"phase": rng.randf_range(0.0, 1.0),
			"span": span,
			"scale": sc,
		})
		_rain_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(sc), Vector3(px, gy + span * 0.5, pz)))

	_rain_mmi = MultiMeshInstance3D.new()
	_rain_mmi.name = "WegC_WeatherRain"
	_rain_mmi.multimesh = _rain_mm
	_rain_mmi.material_override = _rain_mat
	_rain_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_rain_mmi.visible = false
	parent.add_child(_rain_mmi)

	# 2. Snow flurries
	var snow_quad := QuadMesh.new()
	snow_quad.size = Vector2(0.18, 0.18)
	_snow_mat = ShaderMaterial.new()
	_snow_mat.shader = load("res://shaders/wegC_weather_precip.gdshader")
	_snow_mat.set_shader_parameter("precip_color", Color(0.96, 0.98, 1.00))
	_snow_mat.set_shader_parameter("precip_opacity", 0.72)
	_snow_mat.set_shader_parameter("is_snow", true)
	_snow_mat.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
	_snow_mat.set_shader_parameter("clear_radius", _clear_radius)
	_snow_mat.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)

	var snow_count := 360 if _is_24x24_map else 200
	_snow_mm = MultiMesh.new()
	_snow_mm.transform_format = MultiMesh.TRANSFORM_3D
	_snow_mm.mesh = snow_quad
	_snow_mm.instance_count = snow_count
	_snow_flakes.clear()
	for i in range(snow_count):
		var px := rng.randf_range(-rx, rx)
		var pz := rng.randf_range(-rz, rz * 0.65)
		var gy := maxf(loader.terrain_height(px, pz), 0.1)
		var span := rng.randf_range(14.0, 22.0)
		var sc := rng.randf_range(0.75, 1.55)
		_snow_flakes.append({
			"pos": Vector3(px, gy, pz),
			"phase": rng.randf_range(0.0, 1.0),
			"span": span,
			"scale": sc,
		})
		_snow_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), Vector3(px, gy + span * 0.5, pz)))

	_snow_mmi = MultiMeshInstance3D.new()
	_snow_mmi.name = "WegC_WeatherSnow"
	_snow_mmi.multimesh = _snow_mm
	_snow_mmi.material_override = _snow_mat
	_snow_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_snow_mmi.visible = false
	parent.add_child(_snow_mmi)


func _spawn_night_starfield(parent: Node3D) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 2026116

	var star_mesh := SphereMesh.new()
	star_mesh.radius = 0.42
	star_mesh.height = 0.84
	star_mesh.radial_segments = 6
	star_mesh.rings = 4

	var star_mat := StandardMaterial3D.new()
	star_mat.albedo_color = Color(0.92, 0.96, 1.00, 1.0)
	star_mat.emission_enabled = true
	star_mat.emission = Color(0.88, 0.94, 1.00)
	star_mat.emission_energy_multiplier = 2.6
	star_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	star_mat.disable_fog = true

	var airless_stars := _is_moon or _is_europa
	var count := 680 if airless_stars else 260
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = star_mesh
	mm.instance_count = count

	for i in range(count):
		var az := rng.randf_range(0.0, TAU)
		var elev := rng.randf_range(0.025, 0.65 if (i % 2 == 0 and airless_stars) else 1.28)
		var dist := rng.randf_range(210.0, 320.0)
		var pos := Vector3(
			cos(az) * cos(elev) * dist,
			sin(elev) * dist,
			sin(az) * cos(elev) * dist
		)
		var sc := rng.randf_range(0.45, 1.55 if airless_stars else 1.35)
		mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), pos))

	_night_stars_mmi = MultiMeshInstance3D.new()
	_night_stars_mmi.name = "WegC_NightStars"
	_night_stars_mmi.multimesh = mm
	_night_stars_mmi.material_override = star_mat
	_night_stars_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_night_stars_mmi.visible = (_time_mode == "night" or airless_stars)
	parent.add_child(_night_stars_mmi)


func _spawn_europa_jupiter(parent: Node3D) -> void:
	# Civitas Sprint B — Colossal banded Jupiter with Great Red Spot glowing on Europa's starry horizon!
	_europa_jupiter_root = Node3D.new()
	_europa_jupiter_root.name = "WegC_EuropaJupiter"
	_europa_jupiter_root.position = Vector3(-28.0, 29.0, -172.0)
	parent.add_child(_europa_jupiter_root)

	var jup_r := 26.0
	var sphere := SphereMesh.new()
	sphere.radius = jup_r
	sphere.height = jup_r * 2.0
	sphere.radial_segments = 48
	sphere.rings = 32

	var jup_shader := Shader.new()
	jup_shader.code = """
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, unshaded, fog_disabled;

uniform vec3 sun_dir = vec3(0.74, 0.44, 0.48);

varying vec3 v_local;
varying vec3 v_wnrm;

void vertex() {
	v_local = normalize(VERTEX);
	v_wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	float lat = v_local.y;
	float lon = atan(v_local.z, v_local.x);
	float turb = sin(lat * 26.0 + sin(lon * 4.0) * 0.65) * 0.5 + 0.5;
	float band_a = sin(lat * 18.0 + sin(lon * 2.0 + lat * 6.0) * 0.35) * 0.5 + 0.5;
	float band_b = cos(lat * 32.0 - cos(lon * 3.0) * 0.25) * 0.5 + 0.5;
	vec3 cream = vec3(0.95, 0.89, 0.78);
	vec3 ochre = vec3(0.84, 0.62, 0.40);
	vec3 rust  = vec3(0.66, 0.34, 0.22);
	vec3 slate = vec3(0.54, 0.56, 0.64);
	vec3 col = mix(cream, ochre, smoothstep(0.25, 0.78, band_a));
	col = mix(col, rust, smoothstep(0.62, 0.92, band_b * turb) * 0.75);
	col = mix(col, slate, smoothstep(0.68, 0.95, abs(lat)) * 0.55);

	// Iconic Great Red Spot!
	vec2 spot_d = vec2((lon - 0.45) * 1.15, (lat + 0.26) * 2.65);
	float spot = 1.0 - smoothstep(0.14, 0.34, length(spot_d));
	col = mix(col, vec3(0.84, 0.32, 0.20), spot * 0.88);

	float ndl = dot(normalize(v_wnrm), normalize(sun_dir));
	float lit = smoothstep(-0.18, 0.42, ndl);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.8);
	vec3 final_col = col * mix(0.06, 1.18, lit) + vec3(0.52, 0.68, 0.96) * rim * (0.28 + 0.45 * lit);
	ALBEDO = final_col;
}
"""
	var jup_mat := ShaderMaterial.new()
	jup_mat.shader = jup_shader

	var jup_mi := MeshInstance3D.new()
	jup_mi.name = "JupiterGlobe"
	jup_mi.mesh = sphere
	jup_mi.material_override = jup_mat
	jup_mi.rotation_degrees = Vector3(8.0, -18.0, -12.0)
	jup_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_europa_jupiter_root.add_child(jup_mi)


func _spawn_titan_saturn(parent: Node3D) -> void:
	# Civitas Sprint B — Majestic ringed Saturn glowing softly through Titan's golden amber haze!
	_titan_saturn_root = Node3D.new()
	_titan_saturn_root.name = "WegC_TitanSaturn"
	_titan_saturn_root.position = Vector3(-22.0, 30.0, -178.0)
	_titan_saturn_root.rotation_degrees = Vector3(14.0, -12.0, -22.0)
	parent.add_child(_titan_saturn_root)

	var sat_r := 18.0
	var sphere := SphereMesh.new()
	sphere.radius = sat_r
	sphere.height = sat_r * 2.0
	sphere.radial_segments = 40
	sphere.rings = 28

	var sat_shader := Shader.new()
	sat_shader.code = """
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, unshaded, fog_disabled;

uniform vec3 sun_dir = vec3(0.76, 0.46, 0.44);
varying vec3 v_local;
varying vec3 v_wnrm;

void vertex() {
	v_local = normalize(VERTEX);
	v_wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	float lat = v_local.y;
	float band = sin(lat * 20.0) * 0.5 + 0.5;
	vec3 cream_gold = vec3(0.98, 0.86, 0.60);
	vec3 warm_amber = vec3(0.86, 0.64, 0.34);
	vec3 col = mix(warm_amber, cream_gold, smoothstep(0.22, 0.82, band));
	float ndl = dot(normalize(v_wnrm), normalize(sun_dir));
	float lit = smoothstep(-0.22, 0.45, ndl);
	// Softly veiled in Titan's golden atmospheric haze!
	vec3 haze_col = vec3(0.92, 0.64, 0.28);
	vec3 final_col = mix(col * mix(0.28, 1.12, lit), haze_col, 0.34);
	ALBEDO = final_col;
}
"""
	var sat_mat := ShaderMaterial.new()
	sat_mat.shader = sat_shader

	var sat_mi := MeshInstance3D.new()
	sat_mi.name = "SaturnGlobe"
	sat_mi.mesh = sphere
	sat_mi.material_override = sat_mat
	sat_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_titan_saturn_root.add_child(sat_mi)

	# Tilted translucent multi-band icy ring disc around Saturn!
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var r_in := sat_r * 1.28
	var r_out := sat_r * 2.38
	var segs := 64
	for i in range(segs):
		var a0 := (float(i) / float(segs)) * TAU
		var a1 := (float(i + 1) / float(segs)) * TAU
		var p0 := Vector3(cos(a0) * r_in, 0.0, sin(a0) * r_in)
		var p1 := Vector3(cos(a0) * r_out, 0.0, sin(a0) * r_out)
		var p2 := Vector3(cos(a1) * r_out, 0.0, sin(a1) * r_out)
		var p3 := Vector3(cos(a1) * r_in, 0.0, sin(a1) * r_in)
		st.set_uv(Vector2(0.0, float(i) / float(segs))); st.add_vertex(p0)
		st.set_uv(Vector2(1.0, float(i) / float(segs))); st.add_vertex(p1)
		st.set_uv(Vector2(1.0, float(i + 1) / float(segs))); st.add_vertex(p2)
		st.set_uv(Vector2(0.0, float(i) / float(segs))); st.add_vertex(p0)
		st.set_uv(Vector2(1.0, float(i + 1) / float(segs))); st.add_vertex(p2)
		st.set_uv(Vector2(0.0, float(i + 1) / float(segs))); st.add_vertex(p3)

	var ring_shader := Shader.new()
	ring_shader.code = """
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded, fog_disabled;

void fragment() {
	float u = UV.x;
	float cassini = smoothstep(0.62, 0.65, u) * (1.0 - smoothstep(0.69, 0.72, u));
	float bands = 0.62 + 0.38 * sin(u * 42.0) * cos(u * 17.0);
	float edge = smoothstep(0.0, 0.08, u) * (1.0 - smoothstep(0.90, 1.0, u));
	vec3 col = mix(vec3(0.92, 0.72, 0.42), vec3(1.00, 0.90, 0.68), bands);
	ALBEDO = col;
	ALPHA = clamp(edge * (0.58 * bands) * (1.0 - cassini * 0.85), 0.0, 0.68);
}
"""
	var ring_mat := ShaderMaterial.new()
	ring_mat.shader = ring_shader

	var ring_mi := MeshInstance3D.new()
	ring_mi.name = "SaturnRings"
	ring_mi.mesh = st.commit()
	ring_mi.material_override = ring_mat
	ring_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_titan_saturn_root.add_child(ring_mi)


func _spawn_lunar_earthrise(parent: Node3D) -> void:
	# Civitas #125 — Gorgeous glowing blue-white Earth hanging above the lunar horizon (Earthrise vista!)
	_lunar_earthrise_root = Node3D.new()
	_lunar_earthrise_root.name = "WegC_LunarEarthrise"
	# Positioned prominently above the northern-western lunar horizon so Earthrise frames majestically!
	_lunar_earthrise_root.position = Vector3(-24.0, 23.0, -165.0)
	parent.add_child(_lunar_earthrise_root)

	var earth_r := 14.5
	var sphere := SphereMesh.new()
	sphere.radius = earth_r
	sphere.height = earth_r * 2.0
	sphere.radial_segments = 48
	sphere.rings = 32

	var earth_mat := ShaderMaterial.new()
	earth_mat.shader = load("res://shaders/planet_surface_3d.gdshader")
	earth_mat.set_shader_parameter("planet_kind", 0) # TerrestrialEarth
	earth_mat.set_shader_parameter("seed_offset", 1.35)
	earth_mat.set_shader_parameter("spin_speed", 0.025)
	earth_mat.set_shader_parameter("accent_tint", Color(1.06, 1.08, 1.12))

	var earth_mi := MeshInstance3D.new()
	earth_mi.name = "EarthriseGlobe"
	earth_mi.mesh = sphere
	earth_mi.material_override = earth_mat
	earth_mi.rotation_degrees = Vector3(14.0, 22.0, -18.0)
	earth_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_lunar_earthrise_root.add_child(earth_mi)

	# Rich swirling white atmospheric cloud wisps over Earthrise so Earth reads luminous & photographic!
	var cloud_sphere := SphereMesh.new()
	cloud_sphere.radius = earth_r * 1.022
	cloud_sphere.height = earth_r * 2.044
	cloud_sphere.radial_segments = 48
	cloud_sphere.rings = 32

	var cloud_shader := Shader.new()
	cloud_shader.code = """
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded;

uniform vec3 sun_dir = vec3(0.76, 0.48, 0.42);

varying vec3 v_obj_pos;
varying vec3 v_world_nrm;

float hash31(vec3 p) {
	p = fract(p * vec3(443.897, 441.423, 437.195));
	p += dot(p, p.yzx + 19.19);
	return fract((p.x + p.y) * p.z);
}

float noise3d(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float n000 = hash31(i + vec3(0.0, 0.0, 0.0));
	float n100 = hash31(i + vec3(1.0, 0.0, 0.0));
	float n010 = hash31(i + vec3(0.0, 1.0, 0.0));
	float n110 = hash31(i + vec3(1.0, 1.0, 0.0));
	float n001 = hash31(i + vec3(0.0, 0.0, 1.0));
	float n101 = hash31(i + vec3(1.0, 0.0, 1.0));
	float n011 = hash31(i + vec3(0.0, 1.0, 1.0));
	float n111 = hash31(i + vec3(1.0, 1.0, 1.0));
	return mix(mix(mix(n000, n100, f.x), mix(n010, n110, f.x), f.y),
	           mix(mix(n001, n101, f.x), mix(n011, n111, f.x), f.y), f.z);
}

float fbm(vec3 p) {
	float v = 0.0;
	float a = 0.52;
	for (int i = 0; i < 5; i++) {
		v += a * noise3d(p);
		p = p * 2.08 + vec3(5.3, -3.7, 4.1);
		a *= 0.50;
	}
	return v;
}

void vertex() {
	v_obj_pos = normalize(VERTEX);
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 p = normalize(v_obj_pos);
	float ang = TIME * 0.018 + 0.65;
	vec3 sp = vec3(p.x * cos(ang) - p.z * sin(ang), p.y, p.x * sin(ang) + p.z * cos(ang));
	// Domain-warped swirling cyclone & trade-wind cloud bands
	vec3 swirl = vec3(
		fbm(sp * 2.6 + vec3(1.3, -2.2, 0.7)) - 0.5,
		fbm(sp * 2.6 + vec3(-2.7, 1.5, 3.1)) - 0.5,
		fbm(sp * 2.6 + vec3(3.4, 0.8, -1.9)) - 0.5
	) * 1.15;
	float wisps_broad = fbm((sp + swirl * 0.55) * vec3(2.8, 4.4, 2.8) + vec3(2.1, -1.4, 0.8));
	float wisps_fine = fbm((sp - swirl * 0.35) * 6.8 + vec3(-1.2, 3.3, -2.4));
	float cloud_mask = smoothstep(0.46, 0.74, wisps_broad * 0.70 + wisps_fine * 0.30);

	float ndotl = dot(normalize(v_world_nrm), normalize(sun_dir));
	float day_lit = smoothstep(-0.18, 0.52, ndotl);
	float limb = 1.0 - pow(1.0 - clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0), 3.0);

	vec3 col = mix(vec3(0.48, 0.66, 0.92), vec3(0.98, 0.99, 1.00), day_lit);
	ALBEDO = col * (0.35 + 0.95 * day_lit);
	ALPHA = clamp(cloud_mask * (0.28 + 0.64 * day_lit) * (0.35 + 0.65 * limb), 0.0, 0.88);
}
"""
	var cloud_mat := ShaderMaterial.new()
	cloud_mat.shader = cloud_shader
	cloud_mat.set_shader_parameter("sun_dir", Vector3(0.76, 0.48, 0.42).normalized())

	var cloud_mi := MeshInstance3D.new()
	cloud_mi.name = "EarthriseClouds"
	cloud_mi.mesh = cloud_sphere
	cloud_mi.material_override = cloud_mat
	cloud_mi.rotation_degrees = Vector3(14.0, 22.0, -18.0)
	cloud_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_lunar_earthrise_root.add_child(cloud_mi)

	# Terminator-coupled luminous azure-cyan atmospheric crescent around Earthrise!
	var atmo_sphere := SphereMesh.new()
	atmo_sphere.radius = earth_r * 1.075
	atmo_sphere.height = earth_r * 2.15
	atmo_sphere.radial_segments = 48
	atmo_sphere.rings = 32

	var atmo_mat := ShaderMaterial.new()
	atmo_mat.shader = load("res://shaders/planet_atmosphere_rim.gdshader")
	atmo_mat.set_shader_parameter("atmo_color", Color(0.28, 0.74, 1.0))
	atmo_mat.set_shader_parameter("terminator_tint", Color(0.70, 0.88, 1.0))
	atmo_mat.set_shader_parameter("star_world_pos", Vector3(260.0, 180.0, 120.0))
	atmo_mat.set_shader_parameter("atmo_intensity", 1.75)
	atmo_mat.set_shader_parameter("rim_power", 2.4)
	atmo_mat.set_shader_parameter("terminator_warmth", 0.16)

	var atmo_mi := MeshInstance3D.new()
	atmo_mi.name = "EarthriseAtmosphere"
	atmo_mi.mesh = atmo_sphere
	atmo_mi.material_override = atmo_mat
	atmo_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_lunar_earthrise_root.add_child(atmo_mi)


func _spawn_horizon_thunderclouds(_parent: Node3D, _loader: BlueprintLoader) -> void:
	# Replaced by the low-hanging coastal diorama storm ring (_spawn_diorama_weather_clouds)
	# so storms glide right along the island's coastline in diorama scale instead of distant flat horizon blobs!
	return


func _spawn_natures_fury_storm_phenomena(parent: Node3D, loader: BlueprintLoader) -> void:
	# Civitas #120 — Nature's Fury Trio:
	# 1. Windhosen (2 twisting 3D Tornados with swirling dust rings on open plains/coasts — Earth & Kepler ONLY!)
	# 2. Orkane (Rotating Spiral Ocean Hurricane Eye over peripheral open ocean — Earth & Kepler ONLY!)
	if loader == null or _is_mars or _is_moon:
		return

	# Pick up to 2 open-plain / coastal anchor points well clear of forest trunks & central focus
	_tornado_tracks.clear()
	var open_candidates: Array[Vector3] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b in ["wildflowerMeadow", "goldenWheat", "cottonPlains", "acaciaSavanna", "coastalCove", "desertDunes"]:
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			if Vector2(cx, cz).distance_to(_clear_focus_xz) < 16.0:
				continue
			var gy := maxf(loader.terrain_height(cx, cz), 0.12)
			if gy > 1.8:
				continue
			open_candidates.append(Vector3(cx, gy, cz))

	if open_candidates.size() >= 1:
		var chosen: Array[Vector3] = [open_candidates[0]]
		for cand in open_candidates:
			if cand.distance_to(chosen[0]) > 26.0:
				chosen.append(cand)
				break
		for idx in range(chosen.size()):
			_tornado_tracks.append({
				"center": chosen[idx],
				"rx": 2.8,
				"rz": 2.2,
				"speed": 0.24 + float(idx) * 0.05,
				"phase": float(idx) * 2.4,
				"height": 11.5 + float(idx) * 1.4,
				"radius": 1.45,
			})

	if not _tornado_tracks.is_empty():
		var funnel_cyl := CylinderMesh.new()
		funnel_cyl.top_radius = 1.0
		funnel_cyl.bottom_radius = 1.0
		funnel_cyl.height = 1.0
		funnel_cyl.radial_segments = 20
		funnel_cyl.rings = 14
		funnel_cyl.cap_top = false
		funnel_cyl.cap_bottom = false

		_tornado_mat = ShaderMaterial.new()
		_tornado_mat.shader = load("res://shaders/wegC_tornado.gdshader")
		_tornado_mat.set_shader_parameter("clear_focus_xz", _clear_focus_xz)
		_tornado_mat.set_shader_parameter("clear_radius", _clear_radius)
		_tornado_mat.set_shader_parameter("settlement_clear_zones", _settlement_clear_zones)

		_tornado_mm = MultiMesh.new()
		_tornado_mm.transform_format = MultiMesh.TRANSFORM_3D
		_tornado_mm.mesh = funnel_cyl
		_tornado_mm.instance_count = _tornado_tracks.size()

		var dust_torus := TorusMesh.new()
		dust_torus.inner_radius = 0.45
		dust_torus.outer_radius = 1.05
		dust_torus.rings = 18
		dust_torus.ring_segments = 8
		var dust_mat := StandardMaterial3D.new()
		dust_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		dust_mat.albedo_color = Color(0.56, 0.48, 0.36, 0.48)
		dust_mat.roughness = 0.95
		dust_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		dust_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED

		_tornado_dust_mm = MultiMesh.new()
		_tornado_dust_mm.transform_format = MultiMesh.TRANSFORM_3D
		_tornado_dust_mm.mesh = dust_torus
		_tornado_dust_mm.instance_count = _tornado_tracks.size()

		for i in range(_tornado_tracks.size()):
			var tr: Dictionary = _tornado_tracks[i]
			var c: Vector3 = tr["center"]
			var h_col: float = tr["height"]
			var r_col: float = tr["radius"]
			_tornado_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3(r_col, h_col, r_col)), Vector3(c.x, c.y + h_col * 0.5, c.z)))
			_tornado_dust_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3(r_col * 2.2, 0.65, r_col * 2.2)), Vector3(c.x, c.y + 0.16, c.z)))

		_tornado_mmi = MultiMeshInstance3D.new()
		_tornado_mmi.name = "WegC_Tornados"
		_tornado_mmi.multimesh = _tornado_mm
		_tornado_mmi.material_override = _tornado_mat
		_tornado_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_tornado_mmi.visible = false
		parent.add_child(_tornado_mmi)

		_tornado_dust_mmi = MultiMeshInstance3D.new()
		_tornado_dust_mmi.name = "WegC_TornadoDustRings"
		_tornado_dust_mmi.multimesh = _tornado_dust_mm
		_tornado_dust_mmi.material_override = dust_mat
		_tornado_dust_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_tornado_dust_mmi.visible = false
		parent.add_child(_tornado_dust_mmi)

	# 2. Rotating Spiral Ocean Hurricane Eye (Orkan) over visible peripheral northeast open ocean
	var ocean_spot := Vector3(52.0, 6.8, -48.0) if _is_32x32_map else (Vector3(34.0, 6.4, -36.0) if _is_24x24_map else Vector3(-24.0, 7.2, -18.0))
	_hurricane_base_pos = ocean_spot

	var hurr_plane := PlaneMesh.new()
	hurr_plane.size = Vector2(38.0, 38.0) if _is_24x24_map else Vector2(22.0, 22.0)

	_hurricane_mat = ShaderMaterial.new()
	_hurricane_mat.shader = load("res://shaders/wegC_hurricane.gdshader")
	if _is_exoplanet:
		_hurricane_mat.set_shader_parameter("storm_outer", Color(0.26, 0.24, 0.44))
		_hurricane_mat.set_shader_parameter("storm_ridge", Color(0.84, 0.80, 0.96))

	_hurricane_mi = MeshInstance3D.new()
	_hurricane_mi.name = "WegC_OceanHurricane"
	_hurricane_mi.mesh = hurr_plane
	_hurricane_mi.material_override = _hurricane_mat
	_hurricane_mi.position = _hurricane_base_pos
	_hurricane_mi.rotation_degrees = Vector3(14.0, 0.0, -8.0)
	_hurricane_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_hurricane_mi.visible = false
	parent.add_child(_hurricane_mi)
