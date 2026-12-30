extends RefCounted

# Civitas #115 Weg C — Immaculate Reduced Art Style (Tiny Glade / Bad North / Dorfromantik)
# Scales seamlessly across both 5x5 and 12x12 Living Miniature-World Continents:
# - Luminous late-spring morning sunlight (-32 deg) + soft sky-blue/lavender shadow bounce
# - True sRGB->Linear matte-velvet pastel-earthy palette + Wild Cherry-Blossom Spring Groves!
# - Subtle tilt-shift miniature DoF tuned per shot, drifting matte clouds & golden pollen motes!

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

var sun: DirectionalLight3D
var sky_fill: DirectionalLight3D
var world_env: WorldEnvironment
var cam_attrs: CameraAttributesPractical

var _is_large_map: bool = true
var _is_24x24_map: bool = false
var _is_exoplanet: bool = false
var _time_mode: String = "day" # "day" | "sunset" | "night"
var _time_blend_done: bool = true
var _target_tod: Dictionary = {}
var _current_tod: Dictionary = {}
var _ocean_mat: ShaderMaterial
var _cloud_mat: StandardMaterial3D
var _cloud_mmi: MultiMeshInstance3D
var _pollen_mat: StandardMaterial3D
var _night_stars_mmi: MultiMeshInstance3D
var _cloud_mm: MultiMesh
var _cloud_instances: Array[Dictionary] = []
var _pollen_mm: MultiMesh
var _pollen_seeds: Array[Dictionary] = []


func build_environment(parent: Node3D, loader: BlueprintLoader = null, is_exoplanet: bool = false) -> void:
	_is_large_map = (loader != null and loader.width >= 10)
	_is_24x24_map = (loader != null and loader.width >= 20)
	_is_exoplanet = is_exoplanet

	# 1. Warm Golden-Hour Humankind Key Sun (-26.5 deg -> dramatic sculpted relief shadows across ridges & forests!)
	sun = DirectionalLight3D.new()
	sun.name = "WegC_SpringMorningSun"
	sun.light_color = Color(1.0, 0.85, 0.74) if is_exoplanet else Color(1.0, 0.91, 0.76)
	sun.light_energy = 1.66 if is_exoplanet else 1.74
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL if _is_large_map else DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 175.0 if _is_24x24_map else (96.0 if _is_large_map else 54.0)
	sun.shadow_bias = 0.028
	sun.shadow_normal_bias = 0.72
	sun.shadow_blur = 1.45
	sun.rotation_degrees = Vector3(-26.0, 142.0, 0.0) if is_exoplanet else Vector3(-26.5, 134.0, 0.0)
	parent.add_child(sun)

	# 2. Cool Cerulean-Slate Sky Fill (sculpts cool azure alpine & valley shadows!)
	sky_fill = DirectionalLight3D.new()
	sky_fill.name = "WegC_LavenderSkyBounce"
	sky_fill.light_color = Color(0.38, 0.52, 0.88) if is_exoplanet else Color(0.44, 0.58, 0.86)
	sky_fill.light_energy = 0.36 if is_exoplanet else 0.32
	sky_fill.shadow_enabled = false
	sky_fill.rotation_degrees = Vector3(-48.0, -46.0, 0.0)
	parent.add_child(sky_fill)

	# 3. Serene Pastel Late-Spring Sky (Earth) or Alien Turquoise-Violet Sky (Exoplanet)
	var sky_mat := ProceduralSkyMaterial.new()
	if is_exoplanet:
		sky_mat.sky_top_color = Color(0.14, 0.24, 0.58)
		sky_mat.sky_horizon_color = Color(0.76, 0.64, 0.82)
		sky_mat.ground_bottom_color = Color(0.08, 0.20, 0.44)
		sky_mat.ground_horizon_color = Color(0.44, 0.72, 0.84)
	else:
		sky_mat.sky_top_color = Color(0.32, 0.58, 0.88)
		sky_mat.sky_horizon_color = Color(0.92, 0.90, 0.84)
		sky_mat.ground_bottom_color = Color(0.18, 0.44, 0.62)
		sky_mat.ground_horizon_color = Color(0.68, 0.82, 0.90)
	sky_mat.sun_angle_max = 20.0
	sky_mat.sun_curve = 0.16

	var sky := Sky.new()
	sky.sky_material = sky_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.46, 0.64, 0.90) if is_exoplanet else Color(0.62, 0.72, 0.94)
	env.ambient_light_sky_contribution = 0.68
	env.ambient_light_energy = 0.44

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.97 if is_exoplanet else 0.96
	env.tonemap_white = 6.0

	env.adjustment_enabled = true
	env.adjustment_brightness = 1.00
	env.adjustment_contrast = 1.08
	env.adjustment_saturation = 1.18 if is_exoplanet else 1.15

	env.ssao_enabled = true
	env.ssao_radius = 0.96
	env.ssao_intensity = 1.18
	env.ssao_power = 1.30

	# Disable expensive full-screen SSIL on 12x12 for >=35-50 FPS on Radeon 860M (sky bounce + velvet shader provide rich GI!)
	env.ssil_enabled = not _is_large_map
	env.ssil_radius = 1.65
	env.ssil_intensity = 0.46

	# Disable full-screen SSR on 24x24 (painterly ocean fresnel + sky sheen + caustics look glassy & hits >=40-50 FPS on iGPU!)
	env.ssr_enabled = not _is_24x24_map
	env.ssr_max_steps = 6 if _is_large_map else 12
	env.ssr_fade_in = 0.16
	env.ssr_fade_out = 1.50
	env.ssr_depth_tolerance = 0.32

	env.glow_enabled = true
	env.glow_intensity = 0.20 if is_exoplanet else 0.16
	env.glow_strength = 0.68 if is_exoplanet else 0.66
	env.glow_bloom = 0.12 if is_exoplanet else 0.10
	env.glow_hdr_threshold = 1.05
	env.glow_hdr_scale = 1.5

	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_DEPTH
	env.fog_light_color = Color(0.62, 0.74, 0.88) if is_exoplanet else Color(0.76, 0.83, 0.88)
	env.fog_light_energy = 0.96
	env.fog_depth_begin = 165.0 if _is_24x24_map else (125.0 if _is_large_map else 92.0)
	env.fog_depth_end = 460.0 if _is_24x24_map else (380.0 if _is_large_map else 280.0)
	env.fog_depth_curve = 1.42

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


func update_dof_for_shot(preset_name: String) -> void:
	if cam_attrs == null:
		return
	if _is_24x24_map:
		# Keep 24x24 razor-sharp across all views & skip full-screen bokeh pass for >=40-50 FPS on Radeon 860M!
		cam_attrs.dof_blur_far_enabled = false
		cam_attrs.dof_blur_near_enabled = false
	elif _is_large_map:
		if preset_name == "wide":
			cam_attrs.dof_blur_far_enabled = true
			cam_attrs.dof_blur_far_distance = 108.0
			cam_attrs.dof_blur_far_transition = 45.0
			cam_attrs.dof_blur_near_enabled = false
			cam_attrs.dof_blur_amount = 0.052
		else:
			cam_attrs.dof_blur_far_enabled = true
			cam_attrs.dof_blur_far_distance = 44.0
			cam_attrs.dof_blur_far_transition = 24.0
			cam_attrs.dof_blur_near_enabled = true
			cam_attrs.dof_blur_near_distance = 15.0
			cam_attrs.dof_blur_near_transition = 8.0
			cam_attrs.dof_blur_amount = 0.058
	else:
		if preset_name == "close":
			cam_attrs.dof_blur_far_enabled = true
			cam_attrs.dof_blur_far_distance = 28.0
			cam_attrs.dof_blur_far_transition = 17.0
			cam_attrs.dof_blur_near_enabled = true
			cam_attrs.dof_blur_near_distance = 11.5
			cam_attrs.dof_blur_near_transition = 6.5
			cam_attrs.dof_blur_amount = 0.062
		else:
			cam_attrs.dof_blur_far_enabled = true
			cam_attrs.dof_blur_far_distance = 49.0
			cam_attrs.dof_blur_far_transition = 26.0
			cam_attrs.dof_blur_near_enabled = true
			cam_attrs.dof_blur_near_distance = 23.0
			cam_attrs.dof_blur_near_transition = 10.5
			cam_attrs.dof_blur_amount = 0.065


func apply_stylized_palette(parent: Node3D, terrain_water: RefCounted, props: RefCounted, is_exoplanet: bool = false) -> void:
	# 1. Swap Terrain Shader -> Weg C Matte-Velvet Stylized Terrain (Earth vs. Kepler-442b Exoplanet)
	if terrain_water and terrain_water.terrain_mat:
		var tmat: ShaderMaterial = terrain_water.terrain_mat
		tmat.shader = load("res://shaders/wegC_terrain.gdshader")
		tmat.set_shader_parameter("hex_grid_alpha", 0.0)
		tmat.set_shader_parameter("cloud_shadow_opacity", 0.14)
		tmat.set_shader_parameter("cloud_drift_speed", 0.24)
		tmat.set_shader_parameter("caustics_intensity", 0.52 if is_exoplanet else 0.45)
		tmat.set_shader_parameter("exoplanet_mix", 1.0 if is_exoplanet else 0.0)

	# 2. Swap Ocean Shader -> Humankind Atmospheric Painterly Coastal Water (deep slate-teal + golden-sand shoals!)
	if terrain_water and terrain_water.ocean_mat:
		var omat: ShaderMaterial = terrain_water.ocean_mat
		_ocean_mat = omat
		omat.shader = load("res://shaders/wegC_ocean.gdshader")
		if is_exoplanet:
			omat.set_shader_parameter("shallow_tint", Color(0.12, 0.56, 0.62))
			omat.set_shader_parameter("shoal_sand", Color(0.64, 0.42, 0.46))
			omat.set_shader_parameter("mid_ocean", Color(0.06, 0.22, 0.44))
			omat.set_shader_parameter("deep_marine", Color(0.04, 0.10, 0.28))
			omat.set_shader_parameter("river_tint", Color(0.16, 0.60, 0.64))
			omat.set_shader_parameter("foam_color", Color(0.82, 0.94, 0.98))
			omat.set_shader_parameter("caustics_intensity", 0.46)
		else:
			omat.set_shader_parameter("shallow_tint", Color(0.18, 0.56, 0.52))
			omat.set_shader_parameter("shoal_sand", Color(0.72, 0.60, 0.34))
			omat.set_shader_parameter("mid_ocean", Color(0.07, 0.25, 0.36))
			omat.set_shader_parameter("deep_marine", Color(0.04, 0.14, 0.25))
			omat.set_shader_parameter("river_tint", Color(0.14, 0.48, 0.46))
			omat.set_shader_parameter("foam_color", Color(0.92, 0.94, 0.90))
			omat.set_shader_parameter("caustics_intensity", 0.38)
		omat.set_shader_parameter("wave_amplitude", 0.05)
		omat.set_shader_parameter("cloud_shadow_opacity", 0.16)
		omat.set_shader_parameter("cloud_drift_speed", 0.22)

	# 3. Soften Swamp Water to cohesive misty pastel sage-teal (or violet-indigo on Exoplanet)
	if terrain_water and is_instance_valid(terrain_water.swamp_water_mmi):
		var smat := StandardMaterial3D.new()
		smat.albedo_color = Color(0.18, 0.16, 0.46, 1.0) if is_exoplanet else Color(0.16, 0.44, 0.44, 1.0)
		smat.roughness = 0.44
		smat.metallic = 0.0
		smat.metallic_specular = 0.22
		terrain_water.swamp_water_mmi.material_override = smat

	# 4. Unify Foliage, Cherry Blossoms, Wheat, Vineyard, Flowers, Gold, Marble & Ice
	var wegC_foliage_shader: Shader = load("res://shaders/wegC_foliage.gdshader")
	var wegC_wheat_shader: Shader = load("res://shaders/wegC_wheat.gdshader")
	var lavender_bounce := Color(0.38, 0.54, 0.88) if is_exoplanet else Color(0.46, 0.56, 0.82)

	if props and props._mat_cache is Dictionary:
		var mc: Dictionary = props._mat_cache

		if is_exoplanet:
			# Exoplanet Kepler-442b: amethyst/violet & jade exotic canopies!
			_tune_foliage(mc.get("oak_leaf"), wegC_foliage_shader,
				Color(0.08, 0.34, 0.36), Color(0.14, 0.58, 0.52), Color(0.34, 0.84, 0.72),
				Color(0.74, 1.00, 0.94), lavender_bounce)
			_tune_foliage(mc.get("birch_leaf"), wegC_foliage_shader,
				Color(0.36, 0.14, 0.48), Color(0.62, 0.26, 0.72), Color(0.88, 0.52, 0.92),
				Color(1.00, 0.82, 0.98), lavender_bounce)
			_tune_foliage(mc.get("cherry_leaf"), wegC_foliage_shader,
				Color(0.64, 0.22, 0.46), Color(0.92, 0.44, 0.68), Color(1.00, 0.78, 0.88),
				Color(1.00, 0.94, 0.96), lavender_bounce)
			_tune_foliage(mc.get("maple_leaf"), wegC_foliage_shader,
				Color(0.56, 0.12, 0.34), Color(0.88, 0.22, 0.48), Color(1.00, 0.56, 0.62),
				Color(1.00, 0.86, 0.84), lavender_bounce)
			_tune_foliage(mc.get("pine_leaf"), wegC_foliage_shader,
				Color(0.08, 0.22, 0.36), Color(0.16, 0.38, 0.52), Color(0.32, 0.62, 0.72),
				Color(0.76, 0.92, 0.98), lavender_bounce)
			_tune_foliage(mc.get("jungle_leaf"), wegC_foliage_shader,
				Color(0.06, 0.34, 0.40), Color(0.12, 0.62, 0.64), Color(0.34, 0.88, 0.82),
				Color(0.78, 1.00, 0.96), lavender_bounce)
			_tune_foliage(mc.get("swamp_leaf"), wegC_foliage_shader,
				Color(0.24, 0.18, 0.44), Color(0.42, 0.32, 0.66), Color(0.62, 0.54, 0.86),
				Color(0.84, 0.86, 1.00), lavender_bounce)

			_tune_bark(mc.get("bark_oak"), Color(0.34, 0.28, 0.42))
			_tune_bark(mc.get("bark_birch"), Color(0.82, 0.86, 0.94))
			_tune_bark(mc.get("bark_pine"), Color(0.28, 0.24, 0.38))

			if props.wheat_material:
				props.wheat_material.shader = wegC_wheat_shader
				props.wheat_material.set_shader_parameter("stalk_base", Color(0.62, 0.28, 0.44))
				props.wheat_material.set_shader_parameter("ear_gold", Color(0.98, 0.64, 0.56))
				props.wheat_material.set_shader_parameter("ear_tip", Color(1.00, 0.86, 0.78))
				props.wheat_material.set_shader_parameter("cloud_shadow_opacity", 0.14)
				props.wheat_material.set_shader_parameter("cloud_drift_speed", 0.24)
		else:
			# Humankind Painterly Woodland Palettes: deep mossy-indigo shadows -> warm olive/emerald/gold/crimson tips!
			_tune_foliage(mc.get("oak_leaf"), wegC_foliage_shader,
				Color(0.05, 0.16, 0.11), Color(0.17, 0.34, 0.14), Color(0.42, 0.52, 0.20),
				Color(0.98, 0.90, 0.58), lavender_bounce)

			# Autumn Birches: painterly muted ochre-amber & warm honey-sienna!
			_tune_foliage(mc.get("birch_leaf"), wegC_foliage_shader,
				Color(0.32, 0.16, 0.08), Color(0.60, 0.36, 0.14), Color(0.84, 0.62, 0.24),
				Color(0.98, 0.90, 0.64), lavender_bounce)

			# Wild Cherry-Blossom Spring Groves: soft watercolor dusty-rose & warm cream-blush (NOT bubblegum!)
			_tune_foliage(mc.get("cherry_leaf"), wegC_foliage_shader,
				Color(0.38, 0.20, 0.26), Color(0.68, 0.44, 0.50), Color(0.88, 0.74, 0.76),
				Color(0.98, 0.92, 0.92), lavender_bounce)

			# Crimson Maple Autumn Groves: deep painterly russet-burgundy & burnt sienna-red (NOT neon orange!)
			_tune_foliage(mc.get("maple_leaf"), wegC_foliage_shader,
				Color(0.24, 0.06, 0.06), Color(0.54, 0.15, 0.10), Color(0.76, 0.32, 0.15),
				Color(0.96, 0.72, 0.44), lavender_bounce)

			# Pine Taiga: deep alpine slate-pine & viridian!
			_tune_foliage(mc.get("pine_leaf"), wegC_foliage_shader,
				Color(0.04, 0.14, 0.14), Color(0.10, 0.26, 0.21), Color(0.22, 0.40, 0.27),
				Color(0.76, 0.86, 0.68), lavender_bounce)

			# Tropical Jungle: rich rainforest viridian & warm sunlit olive-jade!
			_tune_foliage(mc.get("jungle_leaf"), wegC_foliage_shader,
				Color(0.04, 0.18, 0.13), Color(0.14, 0.38, 0.18), Color(0.38, 0.58, 0.24),
				Color(0.92, 0.94, 0.56), lavender_bounce)

			# Swamp Willows: moody misty sage-olive
			_tune_foliage(mc.get("swamp_leaf"), wegC_foliage_shader,
				Color(0.09, 0.20, 0.16), Color(0.22, 0.36, 0.24), Color(0.42, 0.52, 0.32),
				Color(0.82, 0.88, 0.72), lavender_bounce)

			_tune_bark(mc.get("bark_oak"), Color(0.36, 0.26, 0.18))
			_tune_bark(mc.get("bark_birch"), Color(0.82, 0.78, 0.72))
			_tune_bark(mc.get("bark_pine"), Color(0.28, 0.20, 0.16))

			if props.wheat_material:
				props.wheat_material.shader = wegC_wheat_shader
				props.wheat_material.set_shader_parameter("stalk_base", Color(0.68, 0.48, 0.14))
				props.wheat_material.set_shader_parameter("ear_gold", Color(0.92, 0.74, 0.26))
				props.wheat_material.set_shader_parameter("ear_tip", Color(0.98, 0.90, 0.54))
				props.wheat_material.set_shader_parameter("cloud_shadow_opacity", 0.16)
				props.wheat_material.set_shader_parameter("cloud_drift_speed", 0.22)

		# Sync Exoplanet mix to sculpted Humankind geology shaders
		var exo_f := 1.0 if is_exoplanet else 0.0
		for gk in ["geology_alpine", "geology_mesa", "geology_coast"]:
			if mc.get(gk) is ShaderMaterial:
				var gsm := mc.get(gk) as ShaderMaterial
				gsm.set_shader_parameter("exoplanet_mix", exo_f)
				gsm.set_shader_parameter("cloud_shadow_opacity", 0.16)
				gsm.set_shader_parameter("cloud_drift_speed", 0.22)

		_tune_prop(mc.get("vine_green"), Color(0.20, 0.34, 0.16), Color(0.46, 0.72, 0.30), 0.82, 0.0, 0.0)
		_tune_prop(mc.get("vine_burgundy"), Color(0.26, 0.14, 0.16), Color(0.62, 0.16, 0.48), 0.72, 0.0, 0.02)
		_tune_prop(mc.get("flower_warm"), Color(0.32, 0.58, 0.26), Color(1.00, 0.88, 0.38), 0.78, 0.0, 0.14)
		_tune_prop(mc.get("flower_pink"), Color(0.30, 0.56, 0.28), Color(0.98, 0.56, 0.72), 0.78, 0.0, 0.14)
		_tune_prop(mc.get("flower_lavender"), Color(0.24, 0.42, 0.28), Color(0.66, 0.42, 0.98), 0.76, 0.0, 0.16)
		_tune_prop(mc.get("gold_crystal"), Color(0.90, 0.68, 0.20), Color(1.00, 0.90, 0.44), 0.24, 0.82, 0.32)
		_tune_prop(mc.get("marble_rock"), Color(0.80, 0.82, 0.86), Color(0.98, 0.98, 0.99), 0.54, 0.0, 0.04)
		_tune_prop(mc.get("copper_rock"), Color(0.62, 0.32, 0.20), Color(0.88, 0.54, 0.30), 0.48, 0.32, 0.08)
		_tune_prop(mc.get("ice_spire"), Color(0.66, 0.84, 0.96), Color(0.98, 0.99, 1.00), 0.22, 0.0, 0.10)
		_tune_prop(mc.get("lilypad"), Color(0.24, 0.56, 0.28), Color(0.50, 0.78, 0.38), 0.74, 0.0, 0.0)
		_tune_prop(mc.get("reed"), Color(0.34, 0.52, 0.26), Color(0.64, 0.48, 0.28), 0.84, 0.0, 0.0)
		_tune_prop(mc.get("fern"), Color(0.20, 0.48, 0.24), Color(0.44, 0.72, 0.34), 0.82, 0.0, 0.0)

	# 5. Harmonize un-overridden GLB boulders into creamy lavender-slate & warm terracotta stone
	var mm_container := parent.get_node_or_null("MiniatureWorldMultiMeshes")
	if mm_container:
		var creamy_stone_mat := _make_stylized_stone_mat(Color(0.54, 0.55, 0.64), Color(0.80, 0.78, 0.80))
		var mesa_stone_mat := _make_stylized_stone_mat(Color(0.68, 0.42, 0.30), Color(0.88, 0.64, 0.46))
		for child in mm_container.get_children():
			if not (child is MultiMeshInstance3D):
				continue
			var mmi := child as MultiMeshInstance3D
			if mmi.material_override == null:
				if mmi.name.begins_with("MM_boulder_") or mmi.name.begins_with("MM_namaqualand"):
					mmi.material_override = mesa_stone_mat if mmi.name.begins_with("MM_namaqualand") else creamy_stone_mat


func spawn_atmospheric_magic(parent: Node3D, loader: BlueprintLoader) -> void:
	_spawn_valley_mist_and_sunbeams(parent, loader)
	_spawn_golden_pollen_motes(parent, loader)
	_spawn_night_starfield(parent)


func set_time_of_day(mode: String, instant: bool = false) -> void:
	var norm := mode.strip_edges().to_lower()
	if norm != "sunset" and norm != "night":
		norm = "day"
	_time_mode = norm
	_target_tod = _get_tod_preset(norm)
	if instant or _current_tod.is_empty():
		_current_tod = _target_tod.duplicate()
		_time_blend_done = true
		_apply_tod_state(_current_tod)
	else:
		_time_blend_done = false


func update(elapsed_time: float, delta: float = 0.016) -> void:
	if not _time_blend_done and not _current_tod.is_empty() and not _target_tod.is_empty():
		var t := clampf(delta * 3.8, 0.0, 1.0)
		_lerp_tod_state(t)
		_apply_tod_state(_current_tod)
		if t >= 0.99 or (_current_tod["sun_rot"] as Vector3).distance_to(_target_tod["sun_rot"] as Vector3) < 0.05:
			_current_tod = _target_tod.duplicate()
			_apply_tod_state(_current_tod)
			_time_blend_done = true

	if _cloud_mm:
		for i in range(_cloud_instances.size()):
			var c: Dictionary = _cloud_instances[i]
			var base_pos: Vector3 = c["base_pos"]
			var speed: float = c["speed"]
			var phase: float = c["phase"]
			var c_scale: float = c["cloud_scale"]
			var puff_off: Vector3 = c["puff_offset"]
			var puff_sc: Vector3 = c["puff_scale_v"]
			var drift_x := fmod(elapsed_time * speed + phase * 8.0, 72.0) - 36.0
			var bob_y := sin(elapsed_time * 0.45 + phase) * 0.20
			var cloud_pos := Vector3(base_pos.x + drift_x * 0.16, base_pos.y + bob_y, base_pos.z + sin(elapsed_time * 0.25 + phase) * 0.6)
			_cloud_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(puff_sc * c_scale), cloud_pos + puff_off * c_scale))

	if _pollen_mm:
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


func cleanup() -> void:
	_cloud_instances.clear()
	_cloud_mm = null
	_pollen_seeds.clear()
	_pollen_mm = null
	_ocean_mat = null
	_cloud_mat = null
	_cloud_mmi = null
	_pollen_mat = null
	_night_stars_mmi = null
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
	var mist_node := parent.get_node_or_null("WegC_ValleyMist")
	if is_instance_valid(mist_node):
		mist_node.queue_free()
	var beams_node := parent.get_node_or_null("WegC_GoldenSunbeams")
	if is_instance_valid(beams_node):
		beams_node.queue_free()
	var pollen_node := parent.get_node_or_null("WegC_GoldenPollenMotes")
	if is_instance_valid(pollen_node):
		pollen_node.queue_free()
	var stars_node := parent.get_node_or_null("WegC_NightStars")
	if is_instance_valid(stars_node):
		stars_node.queue_free()
	cleanup()


func _get_tod_preset(mode: String) -> Dictionary:
	if mode == "sunset":
		if _is_exoplanet:
			return {
				"sun_rot": Vector3(-15.5, 118.0, 0.0),
				"sun_col": Color(1.00, 0.54, 0.44),
				"sun_energy": 1.92,
				"fill_col": Color(0.46, 0.30, 0.82),
				"fill_energy": 0.44,
				"sky_top": Color(0.14, 0.12, 0.42),
				"sky_horizon": Color(0.96, 0.46, 0.48),
				"ground_bottom": Color(0.10, 0.12, 0.34),
				"ground_horizon": Color(0.76, 0.42, 0.52),
				"ambient_col": Color(0.56, 0.38, 0.72),
				"ambient_energy": 0.42,
				"fog_col": Color(0.88, 0.48, 0.50),
				"glow_intensity": 0.30,
				"glow_bloom": 0.18,
				"exposure": 0.98,
				"cloud_col": Color(1.00, 0.76, 0.68),
				"cloud_emit": 0.34,
				"ocean_sheen": Color(0.96, 0.58, 0.48),
				"night_shimmer": 0.0,
				"pollen_col": Color(1.00, 0.78, 0.48),
				"pollen_emit": 2.0,
				"stars_vis": 0.0,
			}
		return {
			"sun_rot": Vector3(-16.0, 118.0, 0.0),
			"sun_col": Color(1.00, 0.58, 0.34),
			"sun_energy": 1.96,
			"fill_col": Color(0.44, 0.34, 0.78),
			"fill_energy": 0.42,
			"sky_top": Color(0.18, 0.16, 0.44),
			"sky_horizon": Color(0.98, 0.54, 0.34),
			"ground_bottom": Color(0.14, 0.18, 0.36),
			"ground_horizon": Color(0.88, 0.50, 0.40),
			"ambient_col": Color(0.54, 0.42, 0.72),
			"ambient_energy": 0.40,
			"fog_col": Color(0.92, 0.56, 0.42),
			"glow_intensity": 0.28,
			"glow_bloom": 0.16,
			"exposure": 0.98,
			"cloud_col": Color(1.00, 0.78, 0.62),
			"cloud_emit": 0.32,
			"ocean_sheen": Color(0.98, 0.62, 0.44),
			"night_shimmer": 0.0,
			"pollen_col": Color(1.00, 0.80, 0.42),
			"pollen_emit": 2.1,
			"stars_vis": 0.0,
		}
	elif mode == "night":
		return {
			"sun_rot": Vector3(-38.0, 152.0, 0.0),
			"sun_col": Color(0.56, 0.72, 1.00),
			"sun_energy": 0.82,
			"fill_col": Color(0.18, 0.28, 0.56),
			"fill_energy": 0.34,
			"sky_top": Color(0.015, 0.030, 0.095),
			"sky_horizon": Color(0.08, 0.15, 0.30),
			"ground_bottom": Color(0.02, 0.05, 0.12),
			"ground_horizon": Color(0.07, 0.14, 0.28),
			"ambient_col": Color(0.18, 0.28, 0.54),
			"ambient_energy": 0.36,
			"fog_col": Color(0.08, 0.14, 0.26),
			"glow_intensity": 0.24,
			"glow_bloom": 0.14,
			"exposure": 0.94,
			"cloud_col": Color(0.24, 0.32, 0.52),
			"cloud_emit": 0.10,
			"ocean_sheen": Color(0.46, 0.74, 0.98),
			"night_shimmer": 1.0,
			"pollen_col": Color(0.76, 1.00, 0.48),
			"pollen_emit": 3.2,
			"stars_vis": 1.0,
		}
	# Default: "day"
	if _is_exoplanet:
		return {
			"sun_rot": Vector3(-26.0, 142.0, 0.0),
			"sun_col": Color(1.0, 0.85, 0.74),
			"sun_energy": 1.66,
			"fill_col": Color(0.38, 0.52, 0.88),
			"fill_energy": 0.36,
			"sky_top": Color(0.12, 0.22, 0.52),
			"sky_horizon": Color(0.76, 0.62, 0.78),
			"ground_bottom": Color(0.06, 0.16, 0.36),
			"ground_horizon": Color(0.40, 0.64, 0.78),
			"ambient_col": Color(0.44, 0.60, 0.86),
			"ambient_energy": 0.42,
			"fog_col": Color(0.62, 0.74, 0.88),
			"glow_intensity": 0.18,
			"glow_bloom": 0.10,
			"exposure": 0.98,
			"cloud_col": Color(0.96, 0.95, 1.00),
			"cloud_emit": 0.25,
			"ocean_sheen": Color(0.44, 0.68, 0.84),
			"night_shimmer": 0.0,
			"pollen_col": Color(1.00, 0.92, 0.66),
			"pollen_emit": 1.55,
			"stars_vis": 0.0,
		}
	return {
		"sun_rot": Vector3(-26.5, 134.0, 0.0),
		"sun_col": Color(1.0, 0.91, 0.76),
		"sun_energy": 1.74,
		"fill_col": Color(0.44, 0.58, 0.86),
		"fill_energy": 0.32,
		"sky_top": Color(0.24, 0.48, 0.78),
		"sky_horizon": Color(0.88, 0.85, 0.76),
		"ground_bottom": Color(0.08, 0.22, 0.34),
		"ground_horizon": Color(0.56, 0.70, 0.78),
		"ambient_col": Color(0.54, 0.64, 0.84),
		"ambient_energy": 0.40,
		"fog_col": Color(0.76, 0.83, 0.88),
		"glow_intensity": 0.15,
		"glow_bloom": 0.09,
		"exposure": 0.97,
		"cloud_col": Color(0.98, 0.98, 1.00),
		"cloud_emit": 0.25,
		"ocean_sheen": Color(0.46, 0.62, 0.74),
		"night_shimmer": 0.0,
		"pollen_col": Color(1.00, 0.92, 0.56),
		"pollen_emit": 1.50,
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
	if is_instance_valid(sun):
		sun.rotation_degrees = st["sun_rot"]
		sun.light_color = st["sun_col"]
		sun.light_energy = float(st["sun_energy"])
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
			sm.sky_top_color = st["sky_top"]
			sm.sky_horizon_color = st["sky_horizon"]
			sm.ground_bottom_color = st["ground_bottom"]
			sm.ground_horizon_color = st["ground_horizon"]
	if _cloud_mat:
		_cloud_mat.albedo_color = st["cloud_col"]
		_cloud_mat.emission = st["cloud_col"]
		_cloud_mat.emission_energy_multiplier = float(st["cloud_emit"])
	if _ocean_mat:
		_ocean_mat.set_shader_parameter("sky_sheen_color", st["ocean_sheen"])
		_ocean_mat.set_shader_parameter("night_shimmer", float(st["night_shimmer"]))
	if _pollen_mat:
		var pc: Color = st["pollen_col"]
		_pollen_mat.albedo_color = pc
		_pollen_mat.emission = pc
		_pollen_mat.emission_energy_multiplier = float(st["pollen_emit"])
	if is_instance_valid(_cloud_mmi):
		# Hide matte daytime cloud spheres during Sunset/Night so no stray dark silhouette ever appears on the top-right horizon!
		_cloud_mmi.visible = (_time_mode == "day")
	if is_instance_valid(_night_stars_mmi):
		_night_stars_mmi.visible = (float(st["stars_vis"]) > 0.15)


func _tune_foliage(mat: Variant, shader: Shader, deep: Color, mid: Color, top: Color, rim: Color, shadow_c: Color) -> void:
	if not (mat is ShaderMaterial):
		return
	var sm := mat as ShaderMaterial
	sm.shader = shader
	sm.set_shader_parameter("tint_deep", deep)
	sm.set_shader_parameter("tint_mid", mid)
	sm.set_shader_parameter("tint_top", top)
	sm.set_shader_parameter("rim_color", rim)
	sm.set_shader_parameter("shadow_cool", shadow_c)
	sm.set_shader_parameter("cloud_shadow_opacity", 0.14)
	sm.set_shader_parameter("cloud_drift_speed", 0.24)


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
	# Replaces chunky cartoon pillow-clouds with delicate Humankind painterly valley mist & golden sunbeam shafts!
	_cloud_instances.clear()
	_cloud_mm = null
	_cloud_mmi = null
	_cloud_mat = null
	if loader == null:
		return

	# 1. Delicate translucent valley & fjord mist ribbons nestled around alpine passes & river bends (1 draw call!)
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
		mist_mat.set_shader_parameter("mist_opacity", 0.22)

		var mist_mm := MultiMesh.new()
		mist_mm.transform_format = MultiMesh.TRANSFORM_3D
		mist_mm.mesh = mist_plane
		mist_mm.instance_count = mist_positions.size()
		for i in range(mist_positions.size()):
			var sc := 8.5 + float(i % 4) * 2.4
			var yaw := float(i) * 1.1
			mist_mm.set_instance_transform(i, Transform3D(Basis.from_euler(Vector3(0.0, yaw, 0.0)).scaled(Vector3(sc, 1.0, sc * 0.72)), mist_positions[i]))

		var mist_mmi := MultiMeshInstance3D.new()
		mist_mmi.name = "WegC_ValleyMist"
		mist_mmi.multimesh = mist_mm
		mist_mmi.material_override = mist_mat
		mist_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(mist_mmi)

	# 2. Subtle golden-hour god-ray sunbeam shafts over hero coves & valleys (Humankind Image 1 signature, 1 draw call!)
	var beam_targets: Array[Vector3] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b == "crystalPond" or b == "coralLagoon":
			beam_targets.append(Vector3(float(tile["cx"]), 0.2, float(tile["cz"])))
		if beam_targets.size() >= 4:
			break

	if not beam_targets.is_empty():
		var beam_quad := QuadMesh.new()
		beam_quad.size = Vector2(5.2, 26.0)
		var beam_mat := ShaderMaterial.new()
		beam_mat.shader = load("res://shaders/wegC_sunbeam.gdshader")
		beam_mat.set_shader_parameter("beam_color", Color(0.92, 0.86, 1.00) if _is_exoplanet else Color(1.00, 0.92, 0.68))
		beam_mat.set_shader_parameter("beam_opacity", 0.11)

		var beam_mm := MultiMesh.new()
		beam_mm.transform_format = MultiMesh.TRANSFORM_3D
		beam_mm.mesh = beam_quad
		beam_mm.instance_count = beam_targets.size() * 2
		var b_idx := 0
		for tgt in beam_targets:
			for cross_i in range(2):
				var yaw := 0.55 + float(cross_i) * (PI * 0.5)
				var xf := Transform3D(Basis.from_euler(Vector3(0.08, yaw, -0.18)), tgt + Vector3(0.0, 12.2, 0.0))
				beam_mm.set_instance_transform(b_idx, xf)
				b_idx += 1

		var beam_mmi := MultiMeshInstance3D.new()
		beam_mmi.name = "WegC_GoldenSunbeams"
		beam_mmi.multimesh = beam_mm
		beam_mmi.material_override = beam_mat
		beam_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(beam_mmi)


func _spawn_golden_pollen_motes(parent: Node3D, loader: BlueprintLoader) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 2026115

	var mote_mesh := SphereMesh.new()
	mote_mesh.radius = 0.044
	mote_mesh.height = 0.088
	mote_mesh.radial_segments = 6
	mote_mesh.rings = 4

	var mote_mat := StandardMaterial3D.new()
	mote_mat.albedo_color = Color(1.00, 0.95, 0.68, 1.0)
	mote_mat.emission_enabled = true
	mote_mat.emission = Color(1.00, 0.92, 0.56)
	mote_mat.emission_energy_multiplier = 1.65
	mote_mat.roughness = 0.4
	mote_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_pollen_mat = mote_mat

	var is_24 := loader != null and loader.width >= 20
	var is_large := loader != null and loader.width >= 10
	var count := 180 if is_24 else (130 if is_large else 72)
	var rx := 52.0 if is_24 else (28.0 if is_large else 13.5)
	var rz := 44.0 if is_24 else (24.0 if is_large else 10.5)

	_pollen_mm = MultiMesh.new()
	_pollen_mm.transform_format = MultiMesh.TRANSFORM_3D
	_pollen_mm.mesh = mote_mesh
	_pollen_mm.instance_count = count

	_pollen_seeds.clear()
	for i in range(count):
		var px := rng.randf_range(-rx, rx)
		var pz := rng.randf_range(-rz, rz)
		var ground_y := maxf(loader.terrain_height(px, pz), 0.1)
		var py := ground_y + rng.randf_range(0.55, 3.10)
		var sc := rng.randf_range(0.55, 1.25)
		_pollen_seeds.append({
			"pos": Vector3(px, py, pz),
			"phase": rng.randf_range(0.0, TAU),
			"speed": rng.randf_range(0.35, 0.78),
			"scale": sc,
		})
		_pollen_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), Vector3(px, py, pz)))

	var mmi := MultiMeshInstance3D.new()
	mmi.name = "WegC_GoldenPollenMotes"
	mmi.multimesh = _pollen_mm
	mmi.material_override = mote_mat
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mmi)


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

	var count := 260
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = star_mesh
	mm.instance_count = count

	for i in range(count):
		var az := rng.randf_range(0.0, TAU)
		var elev := rng.randf_range(0.08, 1.28)
		var dist := rng.randf_range(210.0, 320.0)
		var pos := Vector3(
			cos(az) * cos(elev) * dist,
			sin(elev) * dist,
			sin(az) * cos(elev) * dist
		)
		var sc := rng.randf_range(0.45, 1.35)
		mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * sc), pos))

	_night_stars_mmi = MultiMeshInstance3D.new()
	_night_stars_mmi.name = "WegC_NightStars"
	_night_stars_mmi.multimesh = mm
	_night_stars_mmi.material_override = star_mat
	_night_stars_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_night_stars_mmi.visible = (_time_mode == "night")
	parent.add_child(_night_stars_mmi)
