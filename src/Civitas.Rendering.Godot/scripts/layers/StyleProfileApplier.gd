extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

# Consumes LightingProfile, WaterStyleProfile & AtmosphereProfile from C# WorldMapBlueprint JSON
# and configures Godot 4.7 Forward+ directional sun, cool indigo sky fill, AgX + SSAO + SSIL + SSR.

var sun: DirectionalLight3D
var sky_fill: DirectionalLight3D
var world_env: WorldEnvironment


func build_environment(parent: Node3D, loader: BlueprintLoader) -> void:
	var profile: Dictionary = loader.style_profile
	var lighting: Dictionary = profile.get("lighting", {})
	var atmosphere: Dictionary = profile.get("atmosphere", {})

	var sun_elev := float(lighting.get("sunElevationDegrees", -26.0))
	var sun_azim := float(lighting.get("sunAzimuthDegrees", 142.0))
	var sun_col := loader.color_from_dict(lighting.get("sunColor", {}), Color(1.0, 0.91, 0.74))
	var sun_energy := clampf(float(lighting.get("sunIntensity", 1.45)) * 1.14, 1.2, 2.2) # ~1.65 golden afternoon sun
	var shadow_col := loader.color_from_dict(lighting.get("shadowColor", {}), Color(0.18, 0.24, 0.42))
	var ambient_col := loader.color_from_dict(lighting.get("ambientColor", {}), Color(0.42, 0.52, 0.68))
	var ambient_energy := float(lighting.get("ambientIntensity", 0.48))
	var bloom_int := float(atmosphere.get("bloomIntensity", 0.18))
	var sat_boost := float(atmosphere.get("saturationBoost", 1.12))
	var fog_col := loader.color_from_dict(atmosphere.get("horizonFogColor", {}), Color(0.84, 0.88, 0.92))

	# 1. Warm Golden Afternoon Key Sun (-26 deg elevation -> long velvety shadows!)
	sun = DirectionalLight3D.new()
	sun.name = "GoldenAfternoonSun"
	sun.light_color = sun_col
	sun.light_energy = sun_energy
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL if loader.width >= 10 else DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 115.0 if loader.width >= 10 else 58.0
	sun.shadow_bias = 0.025
	sun.shadow_normal_bias = 0.68
	sun.shadow_blur = 1.15
	sun.rotation_degrees = Vector3(sun_elev, sun_azim, 0.0)
	parent.add_child(sun)

	# 2. Cool-Indigo Hemisphere Sky Fill (no shadows -> velvety indigo shadow troughs!)
	sky_fill = DirectionalLight3D.new()
	sky_fill.name = "CoolIndigoSkyFill"
	sky_fill.light_color = shadow_col.lerp(ambient_col, 0.55)
	sky_fill.light_energy = 0.36
	sky_fill.shadow_enabled = false
	sky_fill.rotation_degrees = Vector3(-48.0, sun_azim + 165.0, 0.0)
	parent.add_child(sky_fill)

	# 3. Procedural Golden-Afternoon Sky & AgX + SSAO + SSIL + SSR WorldEnvironment
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.16, 0.42, 0.78)
	sky_mat.sky_horizon_color = Color(0.86, 0.84, 0.76)
	sky_mat.ground_bottom_color = Color(0.06, 0.16, 0.28)
	sky_mat.ground_horizon_color = Color(0.45, 0.64, 0.76)
	sky_mat.sun_angle_max = 18.0
	sky_mat.sun_curve = 0.14

	var sky := Sky.new()
	sky.sky_material = sky_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = ambient_col
	env.ambient_light_sky_contribution = 0.62
	env.ambient_light_energy = clampf(ambient_energy * 0.82, 0.28, 0.65)

	# Cinema AgX Tonemapping (exposure 0.96 -> rich saturated natural depth!)
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.96
	env.tonemap_white = 6.0

	env.adjustment_enabled = true
	env.adjustment_brightness = 1.00
	env.adjustment_contrast = 1.06
	env.adjustment_saturation = clampf(sat_boost, 1.04, 1.22)

	# Forward+ SSAO + SSIL (5x5 only) + SSR tuned for Release 60 FPS on iGPU
	env.ssao_enabled = true
	env.ssao_radius = 1.15
	env.ssao_intensity = 1.45
	env.ssao_power = 1.35

	env.ssil_enabled = not (loader.width >= 10)
	env.ssil_radius = 1.8
	env.ssil_intensity = 0.44

	env.ssr_enabled = true
	env.ssr_max_steps = 16 if loader.width >= 10 else 20
	env.ssr_fade_in = 0.14
	env.ssr_fade_out = 1.6
	env.ssr_depth_tolerance = 0.28

	# Subtle golden bloom on sunlit peaks & water glints
	env.glow_enabled = true
	env.glow_intensity = clampf(bloom_int, 0.08, 0.28)
	env.glow_strength = 0.62
	env.glow_bloom = 0.08
	env.glow_hdr_threshold = 1.15

	# Depth-only horizon haze starting well past the island (ZERO milky veil!)
	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_DEPTH
	env.fog_light_color = fog_col.lerp(Color(0.74, 0.82, 0.90), 0.35)
	env.fog_light_energy = 0.95
	env.fog_depth_begin = 1450.0 if loader.width >= 112 else (145.0 if loader.width >= 10 else 110.0)
	env.fog_depth_end = 2600.0 if loader.width >= 112 else (420.0 if loader.width >= 10 else 340.0)
	env.fog_depth_curve = 1.45

	world_env = WorldEnvironment.new()
	world_env.name = "LeckerbissenWorldEnvironment"
	world_env.environment = env
	parent.add_child(world_env)


func apply_profile_to_shaders(
	loader: BlueprintLoader,
	terrain_mat: ShaderMaterial,
	ocean_mat: ShaderMaterial,
	foliage_mats: Array[ShaderMaterial],
	wheat_mat: ShaderMaterial
) -> void:
	var profile: Dictionary = loader.style_profile
	var water: Dictionary = profile.get("water", {})
	var atmosphere: Dictionary = profile.get("atmosphere", {})
	var lighting: Dictionary = profile.get("lighting", {})

	var clouds_on := bool(atmosphere.get("enableDriftingCloudShadows", true))
	var cloud_op := float(atmosphere.get("cloudShadowOpacity", 0.28)) if clouds_on else 0.0
	var cloud_spd := float(atmosphere.get("cloudDriftSpeed", 0.35))
	var caustics_on := bool(water.get("enableCaustics", true))
	var caustics_int := float(water.get("causticsIntensity", 0.55)) if caustics_on else 0.0
	var wave_amp := float(water.get("waveAmplitude", 0.14))

	var shallow_col := loader.color_from_dict(water.get("shallowColor", {}), Color(0.141, 0.616, 0.600))
	var deep_col := loader.color_from_dict(water.get("deepColor", {}), Color(0.035, 0.173, 0.286))
	var foam_col := loader.color_from_dict(water.get("foamColor", {}), Color(0.95, 0.97, 0.98))
	var shadow_col := loader.color_from_dict(lighting.get("shadowColor", {}), Color(0.18, 0.24, 0.42))

	if terrain_mat:
		terrain_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
		terrain_mat.set_shader_parameter("cloud_drift_speed", cloud_spd)
		terrain_mat.set_shader_parameter("caustics_intensity", caustics_int)

	if ocean_mat:
		ocean_mat.set_shader_parameter("shallow_tint", shallow_col)
		ocean_mat.set_shader_parameter("deep_marine", Color(deep_col.r * 0.72, deep_col.g * 0.80, deep_col.b * 0.82))
		ocean_mat.set_shader_parameter("foam_color", foam_col)
		ocean_mat.set_shader_parameter("caustics_intensity", caustics_int)
		ocean_mat.set_shader_parameter("wave_amplitude", wave_amp)
		ocean_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
		ocean_mat.set_shader_parameter("cloud_drift_speed", cloud_spd)

	for fm in foliage_mats:
		fm.set_shader_parameter("cloud_shadow_opacity", cloud_op)
		fm.set_shader_parameter("cloud_drift_speed", cloud_spd)
		fm.set_shader_parameter("shadow_cool", shadow_col)

	if wheat_mat:
		wheat_mat.set_shader_parameter("cloud_shadow_opacity", cloud_op)
		wheat_mat.set_shader_parameter("cloud_drift_speed", cloud_spd)


func set_time_of_day(mode: String) -> void:
	var norm := mode.strip_edges().to_lower()
	if not is_instance_valid(sun) or not is_instance_valid(world_env) or world_env.environment == null:
		return
	var env := world_env.environment
	var sm: ProceduralSkyMaterial = env.sky.sky_material as ProceduralSkyMaterial if (env.sky and env.sky.sky_material is ProceduralSkyMaterial) else null
	if norm == "sunset":
		sun.rotation_degrees = Vector3(-16.0, 118.0, 0.0)
		sun.light_color = Color(1.00, 0.58, 0.34)
		sun.light_energy = 1.92
		if is_instance_valid(sky_fill):
			sky_fill.light_color = Color(0.44, 0.34, 0.78)
			sky_fill.light_energy = 0.42
		env.fog_light_color = Color(0.90, 0.54, 0.40)
		if sm:
			sm.sky_top_color = Color(0.18, 0.16, 0.44)
			sm.sky_horizon_color = Color(0.98, 0.54, 0.34)
	elif norm == "night":
		sun.rotation_degrees = Vector3(-38.0, 152.0, 0.0)
		sun.light_color = Color(0.56, 0.72, 1.00)
		sun.light_energy = 0.78
		if is_instance_valid(sky_fill):
			sky_fill.light_color = Color(0.18, 0.28, 0.56)
			sky_fill.light_energy = 0.32
		env.fog_light_color = Color(0.08, 0.14, 0.26)
		if sm:
			sm.sky_top_color = Color(0.02, 0.04, 0.11)
			sm.sky_horizon_color = Color(0.09, 0.16, 0.30)
	else:
		sun.rotation_degrees = Vector3(-26.0, 142.0, 0.0)
		sun.light_color = Color(1.0, 0.91, 0.74)
		sun.light_energy = 1.65
		if is_instance_valid(sky_fill):
			sky_fill.light_color = Color(0.32, 0.42, 0.60)
			sky_fill.light_energy = 0.36
		env.fog_light_color = Color(0.78, 0.84, 0.90)
		if sm:
			sm.sky_top_color = Color(0.16, 0.42, 0.78)
			sm.sky_horizon_color = Color(0.86, 0.84, 0.76)


func detach() -> void:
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
	sun = null
	sky_fill = null
	world_env = null
