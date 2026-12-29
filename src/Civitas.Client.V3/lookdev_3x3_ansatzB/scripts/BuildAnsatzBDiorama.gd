extends Node3D

# Civitas 3 — Ansatz B: True Hand-Crafted Stylized Painterly 3D Diorama (5x5 Hexes, ~34x34 m)
# Style: Studio Ghibli / Zelda: Breath of the Wild / Dorfromantik / Civ VI
# 100% Pure Nature (ZERO human buildings), ZERO post-process Kuwahara blur.

const SHOT_CONFIGS := {
	"wide": {
		"pos": Vector3(18.8, 15.8, 24.2),
		"target": Vector3(-0.8, 1.5, -1.5),
		"fov": 42.0,
		"file": "civitas3-ansatzB-wide.png",
	},
	"mid": {
		"pos": Vector3(4.6, 3.65, 7.6),
		"target": Vector3(-3.8, 2.1, -5.2),
		"fov": 42.0,
		"file": "civitas3-ansatzB-mid.png",
	},
	"closeup2m": {
		"pos": Vector3(-0.65, 2.18, 5.25),
		"target": Vector3(-0.20, 0.55, 1.50),
		"fov": 44.0,
		"file": "civitas3-ansatzB-closeup2m.png",
	},
}

const HEX_RADIUS := 3.85
const WATER_Y := 0.0

var _rng := RandomNumberGenerator.new()
var _tex_cache := {}
var _mat_cache := {}
var _cam: Camera3D
var _render_dir := ""
var _frame_count := 0
var _shot_index := 0
var _shot_keys := ["wide", "mid", "closeup2m"]
var _fps_samples := []
var _start_msec := 0


func _ready() -> void:
	_rng.seed = 20260505
	_start_msec = Time.get_ticks_msec()
	_render_dir = ProjectSettings.globalize_path("res://renders")
	DirAccess.make_dir_recursive_absolute(_render_dir)

	_load_textures()
	_build_materials()
	_setup_atmosphere_and_lighting()
	_build_5x5_hex_terrain()
	_build_distant_painterly_horizon()
	_build_water_and_waterfall()
	_place_cliffs_and_boulders()
	_place_stylized_trees()
	_place_nature_hero_props()
	_build_28k_stylized_grass_carpet()
	_build_ambient_particles()

	_cam = Camera3D.new()
	_cam.near = 0.08
	_cam.far = 350.0
	add_child(_cam)
	_cam.current = true
	_apply_shot(_shot_keys[0])


func _process(_delta: float) -> void:
	_frame_count += 1
	if _frame_count > 5:
		_fps_samples.append(Engine.get_frames_per_second())

	# Wait 14 warm-up frames per shot so shadows, particles & GI settle cleanly
	var local_f := _frame_count - (_shot_index * 16)
	if local_f == 14:
		_capture_current_shot()
		_shot_index += 1
		if _shot_index >= _shot_keys.size():
			_print_telemetry_and_quit()
		else:
			_apply_shot(_shot_keys[_shot_index])


func _apply_shot(key: String) -> void:
	var cfg: Dictionary = SHOT_CONFIGS[key]
	_cam.fov = cfg["fov"]
	_cam.global_position = cfg["pos"]
	_cam.look_at(cfg["target"], Vector3.UP)


func _capture_current_shot() -> void:
	var key: String = _shot_keys[_shot_index]
	var cfg: Dictionary = SHOT_CONFIGS[key]
	var out_path := _render_dir.path_join(cfg["file"])
	var img := get_viewport().get_texture().get_image()
	var err := img.save_png(out_path)
	print("[ANSATZ_B] Captured %s -> %s (err=%d)" % [key, out_path, err])


func _print_telemetry_and_quit() -> void:
	var avg_fps := 0.0
	if _fps_samples.size() > 0:
		for s in _fps_samples:
			avg_fps += float(s)
		avg_fps /= float(_fps_samples.size())
	var vram_mb := Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / (1024.0 * 1024.0)
	var draw_calls := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	var prims := Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)
	var elapsed := (Time.get_ticks_msec() - _start_msec) / 1000.0
	print("[ANSATZ_B_TELEMETRY] avg_fps=%.1f vram_mb=%.1f draw_calls=%d primitives=%d elapsed_s=%.2f" % [
		avg_fps, vram_mb, int(draw_calls), int(prims), elapsed
	])
	get_tree().quit(0)


func _load_textures() -> void:
	var names := [
		"leaf_cluster_oak.png",
		"leaf_cluster_birch.png",
		"leaf_cluster_pine.png",
		"brushstroke_tile.png",
		"brushstroke_normal.png",
		"bark_stylized.png",
		"bark_birch_stylized.png",
		"foam_painterly.png",
	]
	for n in names:
		var abs_p := ProjectSettings.globalize_path("res://textures/" + n)
		var img := Image.load_from_file(abs_p)
		if img != null:
			img.generate_mipmaps()
			_tex_cache[n] = ImageTexture.create_from_image(img)
		else:
			push_warning("Missing texture: " + abs_p)


func _make_shader_mat(shader_path: String, params: Dictionary) -> ShaderMaterial:
	var sh := load(shader_path) as Shader
	var mat := ShaderMaterial.new()
	mat.shader = sh
	for k in params.keys():
		mat.set_shader_parameter(k, params[k])
	return mat


func _build_materials() -> void:
	_mat_cache["terrain"] = _make_shader_mat("res://shaders/stylized_terrain.gdshader", {
		"brushstroke_tex": _tex_cache["brushstroke_tile.png"],
		"brushstroke_norm": _tex_cache["brushstroke_normal.png"],
	})
	_mat_cache["rock"] = _make_shader_mat("res://shaders/stylized_rock.gdshader", {
		"brushstroke_tex": _tex_cache["brushstroke_tile.png"],
		"brushstroke_norm": _tex_cache["brushstroke_normal.png"],
		"moss_amount": 1.05,
	})
	_mat_cache["rock_dark"] = _make_shader_mat("res://shaders/stylized_rock.gdshader", {
		"brushstroke_tex": _tex_cache["brushstroke_tile.png"],
		"brushstroke_norm": _tex_cache["brushstroke_normal.png"],
		"stone_base": Color(0.32, 0.34, 0.42),
		"stone_warm": Color(0.46, 0.45, 0.50),
		"edge_highlight": Color(0.72, 0.70, 0.74),
		"moss_amount": 0.45,
	})
	_mat_cache["bark_oak"] = _make_shader_mat("res://shaders/stylized_bark.gdshader", {
		"bark_tex": _tex_cache["bark_stylized.png"],
		"brushstroke_norm": _tex_cache["brushstroke_normal.png"],
		"bark_tint": Color(1.0, 0.94, 0.88),
	})
	_mat_cache["bark_birch"] = _make_shader_mat("res://shaders/stylized_bark.gdshader", {
		"bark_tex": _tex_cache["bark_birch_stylized.png"],
		"brushstroke_norm": _tex_cache["brushstroke_normal.png"],
		"bark_tint": Color(1.0, 0.99, 0.96),
	})
	# Oak foliage (lush Ghibli spring emerald -> golden sunlit crown)
	_mat_cache["leaf_oak"] = _make_shader_mat("res://shaders/stylized_foliage.gdshader", {
		"leaf_tex": _tex_cache["leaf_cluster_oak.png"],
		"use_alpha_scissor": true,
		"alpha_cutoff": 0.42,
		"tint_deep": Color(0.08, 0.30, 0.26),
		"tint_mid": Color(0.18, 0.56, 0.22),
		"tint_top": Color(0.60, 0.78, 0.20),
		"rim_color": Color(1.0, 0.92, 0.48),
	})
	_mat_cache["core_oak"] = _make_shader_mat("res://shaders/stylized_foliage.gdshader", {
		"leaf_tex": _tex_cache["leaf_cluster_oak.png"],
		"use_alpha_scissor": false,
		"tint_deep": Color(0.06, 0.24, 0.22),
		"tint_mid": Color(0.14, 0.44, 0.20),
		"tint_top": Color(0.42, 0.62, 0.18),
		"wind_strength": 0.02,
	})
	# Sunlit Copper-Gold Autumn Birch foliage (rich amber-copper -> radiant honey-gold!)
	_mat_cache["leaf_birch"] = _make_shader_mat("res://shaders/stylized_foliage.gdshader", {
		"leaf_tex": _tex_cache["leaf_cluster_birch.png"],
		"use_alpha_scissor": true,
		"alpha_cutoff": 0.40,
		"tint_deep": Color(0.62, 0.20, 0.06),
		"tint_mid": Color(0.88, 0.48, 0.08),
		"tint_top": Color(1.00, 0.78, 0.16),
		"rim_color": Color(1.00, 0.92, 0.52),
		"shadow_cool": Color(0.42, 0.24, 0.38),
	})
	_mat_cache["core_birch"] = _make_shader_mat("res://shaders/stylized_foliage.gdshader", {
		"leaf_tex": _tex_cache["leaf_cluster_birch.png"],
		"use_alpha_scissor": false,
		"tint_deep": Color(0.48, 0.14, 0.04),
		"tint_mid": Color(0.74, 0.36, 0.06),
		"tint_top": Color(0.92, 0.64, 0.12),
		"shadow_cool": Color(0.38, 0.22, 0.36),
		"wind_strength": 0.02,
	})
	# Alpine Spruce/Pine foliage
	_mat_cache["leaf_pine"] = _make_shader_mat("res://shaders/stylized_foliage.gdshader", {
		"leaf_tex": _tex_cache["leaf_cluster_pine.png"],
		"use_alpha_scissor": true,
		"alpha_cutoff": 0.40,
		"tint_deep": Color(0.09, 0.28, 0.28),
		"tint_mid": Color(0.18, 0.50, 0.36),
		"tint_top": Color(0.42, 0.72, 0.42),
		"rim_color": Color(0.92, 0.96, 0.72),
		"wind_strength": 0.045,
	})
	_mat_cache["core_pine"] = _make_shader_mat("res://shaders/stylized_foliage.gdshader", {
		"leaf_tex": _tex_cache["leaf_cluster_pine.png"],
		"use_alpha_scissor": false,
		"tint_deep": Color(0.07, 0.22, 0.24),
		"tint_mid": Color(0.14, 0.42, 0.32),
		"tint_top": Color(0.32, 0.58, 0.36),
		"wind_strength": 0.015,
	})
	_mat_cache["grass"] = _make_shader_mat("res://shaders/stylized_grass.gdshader", {})
	_mat_cache["water"] = _make_shader_mat("res://shaders/stylized_water.gdshader", {
		"foam_tex": _tex_cache["foam_painterly.png"],
	})
	_mat_cache["waterfall"] = _make_shader_mat("res://shaders/stylized_waterfall.gdshader", {
		"foam_tex": _tex_cache["foam_painterly.png"],
	})

	# Prop painterly materials
	_mat_cache["prop_moss"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.28, 0.64, 0.24), "roughness_val": 0.85})
	_mat_cache["prop_shroom_cap"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.92, 0.20, 0.16), "roughness_val": 0.45, "rim_strength": 0.45})
	_mat_cache["prop_shroom_stem"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.98, 0.94, 0.82), "roughness_val": 0.68})
	_mat_cache["prop_shroom_spot"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(1.0, 0.99, 0.92), "roughness_val": 0.55})
	_mat_cache["prop_gold"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {
		"albedo_color": Color(1.0, 0.80, 0.18),
		"roughness_val": 0.18,
		"rim_color": Color(1.0, 0.98, 0.72),
		"rim_strength": 0.65,
		"emission_strength": 0.42,
	})
	_mat_cache["prop_grape"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {
		"albedo_color": Color(0.42, 0.14, 0.58),
		"roughness_val": 0.28,
		"rim_color": Color(0.88, 0.68, 1.0),
		"rim_strength": 0.55,
	})
	_mat_cache["prop_vine_leaf"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.28, 0.66, 0.26), "roughness_val": 0.68})
	_mat_cache["prop_fern"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.26, 0.64, 0.26), "roughness_val": 0.70})
	_mat_cache["prop_lilypad"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.24, 0.62, 0.30), "roughness_val": 0.58})
	_mat_cache["prop_lotus"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(1.0, 0.76, 0.84), "roughness_val": 0.45, "emission_strength": 0.08})
	_mat_cache["prop_reed"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.32, 0.60, 0.24), "roughness_val": 0.75})
	_mat_cache["prop_cattail"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.40, 0.24, 0.14), "roughness_val": 0.86})
	_mat_cache["prop_flower_yellow"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(1.0, 0.88, 0.20), "roughness_val": 0.52, "emission_strength": 0.08})
	_mat_cache["prop_flower_white"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.99, 0.98, 0.92), "roughness_val": 0.55})
	_mat_cache["prop_flower_lavender"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(0.68, 0.54, 1.0), "roughness_val": 0.52, "emission_strength": 0.06})
	_mat_cache["prop_flower_coral"] = _make_shader_mat("res://shaders/stylized_prop.gdshader", {"albedo_color": Color(1.0, 0.50, 0.62), "roughness_val": 0.52, "emission_strength": 0.06})


func _setup_atmosphere_and_lighting() -> void:
	# Warm Golden-Afternoon Ghibli Sky
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.24, 0.56, 0.92)
	sky_mat.sky_horizon_color = Color(0.84, 0.92, 0.98)
	sky_mat.ground_bottom_color = Color(0.38, 0.54, 0.64)
	sky_mat.ground_horizon_color = Color(0.80, 0.88, 0.94)
	sky_mat.sun_angle_max = 36.0
	sky_mat.sun_curve = 0.09

	var sky := Sky.new()
	sky.sky_material = sky_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_sky_contribution = 0.65
	env.ambient_light_color = Color(0.52, 0.66, 0.88)
	env.ambient_light_energy = 0.34

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.02
	env.glow_enabled = true
	env.glow_intensity = 0.22
	env.glow_strength = 0.38
	env.glow_bloom = 0.10
	env.glow_hdr_threshold = 1.12

	# Soft luminous golden-blue painterly aerial perspective (subtle so 5x5 stays crisp!)
	env.fog_enabled = true
	env.fog_light_color = Color(0.76, 0.88, 0.98)
	env.fog_sun_scatter = 0.38
	env.fog_density = 0.0028
	env.fog_aerial_perspective = 0.42

	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)

	# Warm golden afternoon key sun
	var sun := DirectionalLight3D.new()
	sun.light_color = Color(1.0, 0.94, 0.80)
	sun.light_energy = 1.48
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	sun.directional_shadow_max_distance = 65.0
	sun.shadow_bias = 0.03
	sun.shadow_normal_bias = 1.15
	sun.shadow_blur = 1.4
	sun.rotation_degrees = Vector3(-34.0, 42.0, 0.0)
	add_child(sun)

	# Soft cool sky-bounce fill light (no shadow) to keep shadows luminous Ghibli periwinkle
	var fill := DirectionalLight3D.new()
	fill.light_color = Color(0.56, 0.74, 1.0)
	fill.light_energy = 0.22
	fill.shadow_enabled = false
	fill.rotation_degrees = Vector3(48.0, -135.0, 0.0)
	add_child(fill)


# ── Analytical 5×5 Hex Valley Heightfield & River SDF ────────────────────────

func _river_center_x(z: float) -> float:
	# Winding S-curve river flowing from NW waterfall plunge pool (-5.4, -6.4) through center to SE (11.5, 13.5)
	return -0.2 + z * 0.76 + sin(z * 0.24 + 0.5) * 2.15


func _river_dist(x: float, z: float) -> float:
	# Plunge pool at (-5.4, -6.2)
	var d_pool := Vector2(x + 5.4, z + 6.2).length() - 3.35
	# River ribbon starting south-east of waterfall cliff
	var rc := _river_center_x(z)
	var half_w := 1.75 + 0.35 * sin(z * 0.31)
	var d_stream := absf(x - rc) - half_w
	if z < -7.2:
		d_stream = 100.0
	return minf(d_pool, d_stream)


func _terrain_height(x: float, z: float) -> float:
	# Rolling 5×5 valley base elevation
	var h := 0.58
	# Gentle sunlit rolling hills
	h += sin(x * 0.17 + 0.4) * cos(z * 0.16 - 0.3) * 0.65
	h += sin(x * 0.34 - z * 0.28) * 0.24

	# High alpine terraced ridge on the NW / North side (waterfall source!)
	var nw_t := clampf((-(x * 0.55 + z * 0.85) - 2.2) / 10.5, 0.0, 1.0)
	var nw_smooth := nw_t * nw_t * (3.0 - 2.0 * nw_t)
	h += nw_smooth * 5.4

	# Sunlit Eastern Birch Hill (NE / E)
	var east_d := Vector2(x - 10.5, z + 3.5).length()
	h += clampf(1.0 - east_d / 11.5, 0.0, 1.0) * 2.55

	# South-West Gold Crystal Ledge Hill
	var sw_d := Vector2(x + 8.5, z - 7.5).length()
	h += clampf(1.0 - sw_d / 9.5, 0.0, 1.0) * 1.95

	# Subtle Dorfromantik / Civ VI terraced hex steps on hillsides (keeps meadow smooth!)
	if h > 1.8:
		var step_h: float = floorf(h / 1.35) * 1.35
		h = lerpf(h, step_h + 0.65, 0.22)

	# Carve river bed & waterfall plunge pool cleanly below WATER_Y (0.0)
	var rd := _river_dist(x, z)
	if rd < 2.2:
		var bank_t := clampf((rd + 1.1) / 3.3, 0.0, 1.0)
		var smooth_bank := bank_t * bank_t * (3.0 - 2.0 * bank_t)
		var bed_y := -1.15 if rd < 0.0 else -0.35
		h = lerpf(bed_y, h, smooth_bank)

	# Keep hero 2m closeup clearing around (-1.6, 2.6) gently sloped & photogenic
	var close_d := Vector2(x + 1.6, z - 2.6).length()
	if close_d < 3.4 and rd > 0.6:
		var ct := clampf(1.0 - close_d / 3.4, 0.0, 1.0)
		h = lerpf(h, 0.42 + (z - 2.6) * 0.04, ct * 0.55)

	return h


func _build_5x5_hex_terrain() -> void:
	# High-resolution sculpted 5x5 hex valley (~36 x 36 m) with subtle hex border craft
	var res := 164
	var half_size := 18.2
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	# Precompute heights & normals
	var grid_h := PackedFloat32Array()
	grid_h.resize((res + 1) * (res + 1))
	for iz in range(res + 1):
		var vz := lerpf(-half_size, half_size, float(iz) / float(res))
		for ix in range(res + 1):
			var vx := lerpf(-half_size, half_size, float(ix) / float(res))
			grid_h[iz * (res + 1) + ix] = _terrain_height(vx, vz)

	var step := (half_size * 2.0) / float(res)

	for iz in range(res):
		for ix in range(res):
			var pts := [
				Vector2i(ix, iz),
				Vector2i(ix + 1, iz),
				Vector2i(ix + 1, iz + 1),
				Vector2i(ix, iz + 1),
			]
			var vpos: Array[Vector3] = []
			var vcol: Array[Color] = []
			var vnorm: Array[Vector3] = []
			for p in pts:
				var px := lerpf(-half_size, half_size, float(p.x) / float(res))
				var pz := lerpf(-half_size, half_size, float(p.y) / float(res))
				var py := grid_h[p.y * (res + 1) + p.x]
				vpos.append(Vector3(px, py, pz))

				# Finite-difference normal
				var hx0 := grid_h[p.y * (res + 1) + max(0, p.x - 1)]
				var hx1 := grid_h[p.y * (res + 1) + min(res, p.x + 1)]
				var hz0 := grid_h[max(0, p.y - 1) * (res + 1) + p.x]
				var hz1 := grid_h[min(res, p.y + 1) * (res + 1) + p.x]
				var n := Vector3(hx0 - hx1, 2.0 * step, hz0 - hz1).normalized()
				vnorm.append(n)

				# Vertex color channels for stylized_terrain.gdshader
				var rd := _river_dist(px, pz)
				var sunlit_r := clampf(0.55 + sin(px * 0.22 + pz * 0.18) * 0.45, 0.0, 1.0)
				var bank_g := clampf(1.0 - maxf(0.0, rd - 0.1) / 1.55, 0.0, 1.0)
				var cliff_b := clampf((py - 3.9) / 2.2, 0.0, 1.0)
				# Subtle 5x5 hex-cell edge accent (gives tactile Dorfromantik/CivVI readability!)
				var hex_a := _hex_edge_accent(px, pz)
				vcol.append(Color(sunlit_r, bank_g, cliff_b, hex_a))

			for tri in [[0, 1, 2], [0, 2, 3]]:
				for idx in tri:
					st.set_color(vcol[idx])
					st.set_normal(vnorm[idx])
					st.set_uv(Vector2(vpos[idx].x * 0.1, vpos[idx].z * 0.1))
					st.add_vertex(vpos[idx])

	var mesh := st.commit()
	var mi := MeshInstance3D.new()
	mi.name = "Terrain_5x5_HexValley"
	mi.mesh = mesh
	mi.material_override = _mat_cache["terrain"]
	add_child(mi)

	# Add a clean beveled diorama earth-skirt around the 5x5 outer edge so wide shot looks grounded
	var skirt := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(half_size * 2.0, 3.2, half_size * 2.0)
	skirt.mesh = box
	skirt.position = Vector3(0.0, -2.15, 0.0)
	skirt.material_override = _mat_cache["rock_dark"]
	add_child(skirt)


func _hex_edge_accent(x: float, z: float) -> float:
	# Soft, subtle hex-grid terrace highlight at HEX_RADIUS spacing
	var q := (sqrt(3.0) / 3.0 * x - 1.0 / 3.0 * z) / HEX_RADIUS
	var r := (2.0 / 3.0 * z) / HEX_RADIUS
	var s := -q - r
	var rq := roundf(q)
	var rr := roundf(r)
	var rs := roundf(s)
	var dq := absf(rq - q)
	var dr := absf(rr - r)
	var ds := absf(rs - s)
	if dq > dr and dq > ds:
		rq = -rr - rs
	elif dr > ds:
		rr = -rq - rs
	var cx := HEX_RADIUS * sqrt(3.0) * (rq + rr * 0.5)
	var cz := HEX_RADIUS * 1.5 * rr
	var d := Vector2(x - cx, z - cz).length() / HEX_RADIUS
	return smoothstep(0.84, 0.96, d) * 0.75


func _build_distant_painterly_horizon() -> void:
	# Clean Ghibli azure sky with puffy sunlit painted cumulus clouds framing the 5x5 diorama!
	var cloud_mat := _make_shader_mat("res://shaders/stylized_prop.gdshader", {
		"albedo_color": Color(1.0, 0.99, 0.95),
		"shadow_tint": Color(0.76, 0.85, 0.97),
		"roughness_val": 0.95,
		"emission_strength": 0.24,
		"rim_strength": 0.30,
	})
	var cloud_anchors := [
		Vector3(-56, 20, -92), Vector3(-14, 24, -104), Vector3(34, 22, -96),
		Vector3(76, 18, -62), Vector3(-82, 16, -42),
	]
	for ca in cloud_anchors:
		for p in range(6):
			var puff := MeshInstance3D.new()
			var sm := SphereMesh.new()
			sm.radius = _rng.randf_range(4.2, 7.6)
			sm.height = sm.radius * 1.08
			sm.radial_segments = 12
			sm.rings = 8
			puff.mesh = sm
			puff.material_override = cloud_mat
			puff.position = ca + Vector3((p - 2.5) * 4.8, _rng.randf_range(-1.0, 2.2), _rng.randf_range(-2.4, 2.4))
			puff.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			add_child(puff)


func _build_water_and_waterfall() -> void:
	# Continuous subdivided water plane at WATER_Y = 0.0 across the valley river & plunge pool
	var water := MeshInstance3D.new()
	water.name = "StylizedRiverWater"
	var pm := PlaneMesh.new()
	pm.size = Vector2(36.0, 36.0)
	pm.subdivide_width = 72
	pm.subdivide_depth = 72
	water.mesh = pm
	water.position = Vector3(0.0, WATER_Y, 0.0)
	water.material_override = _mat_cache["water"]
	water.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(water)

	# Upper alpine feed pool above the waterfall cliff at (-6.8, 4.45, -9.8)
	var upper_pool := MeshInstance3D.new()
	var up_m := PlaneMesh.new()
	up_m.size = Vector2(5.2, 4.8)
	up_m.subdivide_width = 16
	up_m.subdivide_depth = 16
	upper_pool.mesh = up_m
	upper_pool.position = Vector3(-6.8, 4.55, -9.6)
	upper_pool.material_override = _mat_cache["water"]
	upper_pool.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(upper_pool)

	# Curved plunging waterfall sheet from (-6.1, 4.55, -7.8) down into plunge pool (-5.5, -0.1, -6.4)
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var segs_u := 12
	var segs_v := 18
	var wf_w := 2.75
	for iv in range(segs_v):
		var v0 := float(iv) / float(segs_v)
		var v1 := float(iv + 1) / float(segs_v)
		for iu in range(segs_u):
			var u0 := float(iu) / float(segs_u)
			var u1 := float(iu + 1) / float(segs_u)
			var quad: Array[Vector2] = [
				Vector2(u0, v0), Vector2(u1, v0),
				Vector2(u1, v1), Vector2(u0, v1),
			]
			var qpos: Array[Vector3] = []
			for uv in quad:
				var x_off: float = (uv.x - 0.5) * wf_w
				# Graceful parabolic waterfall arc clearing the rock lip cleanly!
				var y: float = lerpf(4.65, -0.15, uv.y * uv.y * 0.72 + uv.y * 0.28)
				var z_arc: float = sin(uv.y * PI * 0.65) * 1.75 + uv.y * 0.55
				qpos.append(Vector3(x_off, y, z_arc))
			for tri in [[0, 1, 2], [0, 2, 3]]:
				for idx in tri:
					st.set_uv(quad[idx])
					st.set_normal(Vector3(0, 0.25, 1.0).normalized())
					st.add_vertex(qpos[idx])
	var wf_mesh := st.commit()
	var wf_mi := MeshInstance3D.new()
	wf_mi.name = "HeroWaterfallSheet"
	wf_mi.mesh = wf_mesh
	wf_mi.material_override = _mat_cache["waterfall"]
	wf_mi.position = Vector3(-5.65, 0.0, -7.25)
	wf_mi.rotation_degrees = Vector3(0.0, 24.0, 0.0)
	wf_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(wf_mi)

	# Stylized frothy white plunge-pool mist puffs at the base of the waterfall!
	var mist_mat := _make_shader_mat("res://shaders/stylized_prop.gdshader", {
		"albedo_color": Color(0.96, 0.99, 1.0),
		"shadow_tint": Color(0.68, 0.84, 0.94),
		"emission_strength": 0.22,
		"roughness_val": 0.85,
	})
	for i in range(9):
		var puff := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = _rng.randf_range(0.42, 0.82)
		sm.height = sm.radius * 0.95
		sm.radial_segments = 10
		sm.rings = 6
		puff.mesh = sm
		puff.material_override = mist_mat
		var t := float(i) / 8.0 - 0.5
		puff.position = Vector3(-5.35 + t * 2.4, 0.14 + absf(sin(i * 1.7)) * 0.22, -6.55 + _rng.randf_range(-0.45, 0.45))
		puff.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(puff)


# ── GLB Loader & Material Binder ─────────────────────────────────────────────

func _spawn_glb(glb_name: String, pos: Vector3, rot_y_deg: float, scale_v: Vector3, mat_rules: Dictionary) -> Node3D:
	var path := "res://assets/glb/" + glb_name
	var scene := load(path) as PackedScene
	if scene == null:
		push_warning("Could not load GLB: " + path)
		return null
	var inst := scene.instantiate() as Node3D
	inst.position = pos
	inst.rotation_degrees = Vector3(0.0, rot_y_deg, 0.0)
	inst.scale = scale_v
	_apply_mat_rules(inst, mat_rules)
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


func _place_cliffs_and_boulders() -> void:
	var rock_rules := {"*": _mat_cache["rock"]}

	# 1. Hero Waterfall Cliff Framing Pillars!
	_spawn_glb("cliff_stylized_waterfall.glb", Vector3(-6.2, 2.35, -8.3), 24.0, Vector3(1.18, 1.15, 1.18), rock_rules)

	# 2. Towering NW / North Alpine Crags framing the 5x5 valley skyline
	var crags := [
		[Vector3(-12.2, 4.6, -10.5), 18.0, Vector3(1.35, 1.35, 1.30)],
		[Vector3(-9.8, 4.9, -12.8), -32.0, Vector3(1.25, 1.25, 1.20)],
		[Vector3(-2.4, 3.8, -11.6), 54.0, Vector3(1.22, 1.15, 1.18)],
		[Vector3(2.8, 3.1, -12.5), -14.0, Vector3(1.15, 1.05, 1.15)],
		[Vector3(-14.2, 3.2, -4.8), 72.0, Vector3(1.20, 1.12, 1.18)],
	]
	for c in crags:
		_spawn_glb("cliff_stylized_crag.glb", c[0], c[1], c[2], rock_rules)

	# 3. Broad Terraced Ledges around hills
	var ledges := [
		[Vector3(-10.8, 1.8, 1.8), 35.0, Vector3(1.1, 0.95, 1.1)],
		[Vector3(-10.2, 2.1, 8.2), -20.0, Vector3(1.15, 1.0, 1.1)],
		[Vector3(11.8, 2.0, -5.2), 110.0, Vector3(1.15, 1.05, 1.1)],
		[Vector3(12.5, 1.5, 1.6), -65.0, Vector3(1.05, 0.90, 1.05)],
	]
	for l in ledges:
		_spawn_glb("cliff_stylized_ledge.glb", l[0], l[1], l[2], rock_rules)

	# 4. Hero Riverbank Mossy Boulders (including right next to the 2m close-up!)
	var boulders := [
		# Hero 2m closeup boulders right on both mossy riverbanks!
		["boulder_stylized_a.glb", Vector3(0.05, 0.08, 1.95), 28.0, Vector3(0.76, 0.72, 0.76)],
		["boulder_stylized_b.glb", Vector3(-2.65, 0.36, 1.45), -42.0, Vector3(0.65, 0.62, 0.65)],
		["boulder_stylized_b.glb", Vector3(2.85, 0.35, 0.65), 118.0, Vector3(0.88, 0.78, 0.85)],
		["boulder_stylized_a.glb", Vector3(3.45, 0.25, 2.35), -52.0, Vector3(0.82, 0.72, 0.80)],
		# Plunge pool framing boulders
		["boulder_stylized_b.glb", Vector3(-7.8, 0.35, -5.2), 15.0, Vector3(1.15, 1.05, 1.10)],
		["boulder_stylized_a.glb", Vector3(-2.6, 0.12, -5.8), 64.0, Vector3(1.05, 0.95, 1.00)],
		["boulder_stylized_b.glb", Vector3(-3.8, 0.02, -3.2), -25.0, Vector3(0.85, 0.75, 0.85)],
		# Along the winding river
		["boulder_stylized_a.glb", Vector3(2.9, 0.15, -1.2), 112.0, Vector3(0.95, 0.85, 0.92)],
		["boulder_stylized_b.glb", Vector3(4.2, 0.20, 4.4), 48.0, Vector3(1.00, 0.88, 0.95)],
		["boulder_stylized_a.glb", Vector3(8.4, 0.12, 8.6), -80.0, Vector3(1.10, 0.92, 1.05)],
		["boulder_stylized_b.glb", Vector3(5.6, 0.08, 10.2), 14.0, Vector3(0.92, 0.80, 0.92)],
		["boulder_stylized_a.glb", Vector3(-5.8, 0.52, -0.8), 77.0, Vector3(0.90, 0.82, 0.88)],
	]
	for b in boulders:
		var p: Vector3 = b[1]
		var gy := maxf(WATER_Y - 0.12, _terrain_height(p.x, p.z))
		_spawn_glb(b[0], Vector3(p.x, gy + 0.12, p.z), b[2], b[3], rock_rules)

	# 5. Mossy Flat Stepping Stones cleanly aligned across the turquoise river center!
	var crossing_z := [2.25, 2.00, 1.75, 1.50]
	for idx in range(crossing_z.size()):
		var sz: float = crossing_z[idx]
		var rc: float = _river_center_x(sz)
		var sx: float = rc + lerpf(-1.05, 1.05, float(idx) / 3.0)
		_spawn_glb("stepping_stone.glb", Vector3(sx, 0.03, sz), float(idx * 53), Vector3(0.72, 0.85, 0.72), rock_rules)
	# Second crossing further downstream
	for idx in range(3):
		var sz2: float = 7.4 - float(idx) * 0.28
		var rc2: float = _river_center_x(sz2)
		var sx2: float = rc2 + lerpf(-0.95, 0.95, float(idx) / 2.0)
		_spawn_glb("stepping_stone.glb", Vector3(sx2, 0.03, sz2), float(idx * 67 + 20), Vector3(0.74, 0.85, 0.74), rock_rules)


func _place_stylized_trees() -> void:
	var oak_rules := {
		"trunk": _mat_cache["bark_oak"],
		"cards": _mat_cache["leaf_oak"],
		"core": _mat_cache["core_oak"],
	}
	var birch_rules := {
		"trunk": _mat_cache["bark_birch"],
		"cards": _mat_cache["leaf_birch"],
		"core": _mat_cache["core_birch"],
	}
	var pine_rules := {
		"trunk": _mat_cache["bark_oak"],
		"cards": _mat_cache["leaf_pine"],
		"core": _mat_cache["core_pine"],
	}

	# Hero Ghibli Oak Trees (gracefully scaled & grouped into scenic groves, leaving river & waterfall sightline wide open!)
	var oaks := [
		# Low-hanging hero oak framing the left of the 2m close-up!
		["tree_stylized_oak_b.glb", -3.85, 1.45, 38.0, 0.78],
		["tree_stylized_oak_a.glb", -7.8, -1.6, 120.0, 0.92],
		["tree_stylized_oak_b.glb", -10.2, 3.6, -40.0, 0.88],
		["tree_stylized_oak_a.glb", -4.8, 10.6, 74.0, 0.86],
		["tree_stylized_oak_b.glb", 0.2, 12.2, 15.0, 0.82],
		["tree_stylized_oak_a.glb", 4.4, -5.8, -62.0, 0.90],
		["tree_stylized_oak_b.glb", 9.0, -9.2, 95.0, 0.85],
		["tree_stylized_oak_a.glb", 13.0, 6.2, 210.0, 0.90],
		["tree_stylized_oak_b.glb", 11.4, 12.2, -110.0, 0.82],
		["tree_stylized_oak_a.glb", -12.4, 6.6, 165.0, 0.90],
		["tree_stylized_oak_b.glb", -13.2, -0.4, 22.0, 0.86],
		["tree_stylized_oak_a.glb", 1.2, -10.2, 82.0, 0.88],
	]
	for t in oaks:
		var gy := _terrain_height(t[1], t[2])
		var sc: float = t[4]
		_spawn_glb(t[0], Vector3(t[1], gy - 0.08, t[2]), t[3], Vector3(sc, sc, sc), oak_rules)

	# Sunlit Copper-Gold Autumn Birches (radiant warm color contrast across the eastern hills & riverbank!)
	var birches := [
		# Hero golden birch across the river visible in mid & closeup2m (not blocking mid camera!)
		[3.65, -0.85, 25.0, 0.78],
		[6.8, -3.2, 88.0, 0.88],
		[9.6, -4.6, -34.0, 0.92],
		[12.2, -1.6, 140.0, 0.86],
		[10.2, 2.2, 52.0, 0.88],
		[13.8, -8.2, -75.0, 0.84],
		[9.6, 6.4, 185.0, 0.84],
		[-1.6, -6.2, 44.0, 0.76],
		[-8.8, 7.6, -18.0, 0.82],
	]
	for b in birches:
		var gy := _terrain_height(b[0], b[1])
		var sc: float = b[3]
		_spawn_glb("tree_stylized_birch.glb", Vector3(b[0], gy - 0.08, b[1]), b[2], Vector3(sc, sc, sc), birch_rules)

	# Alpine Spruce/Pines on the high NW/North crags above the waterfall
	var pines := [
		[-11.2, -8.2, 12.0, 0.94],
		[-8.8, -11.6, 78.0, 1.00],
		[-4.6, -12.6, 145.0, 0.92],
		[-1.0, -13.2, -52.0, 0.96],
		[-13.8, -7.2, 210.0, 0.92],
		[-14.6, -11.8, 35.0, 1.02],
		[5.2, -12.2, -90.0, 0.90],
		[10.8, -11.6, 60.0, 0.88],
		[-13.2, 10.2, 118.0, 0.88],
	]
	for p in pines:
		var gy := _terrain_height(p[0], p[1])
		var sc: float = p[3]
		_spawn_glb("tree_stylized_pine.glb", Vector3(p[0], gy - 0.12, p[1]), p[2], Vector3(sc, sc, sc), pine_rules)


func _place_nature_hero_props() -> void:
	# 1. Hero Mossy Fallen Oak Log with 7 Cute Red-Spotted Ghibli Toadstools (centerpiece of 2m close-up!)
	var log_rules := {
		"fallenlog": _mat_cache["bark_oak"],
		"logmoss": _mat_cache["prop_moss"],
		"stems": _mat_cache["prop_shroom_stem"],
		"caps": _mat_cache["prop_shroom_cap"],
		"spots": _mat_cache["prop_shroom_spot"],
	}
	var lx := -1.55
	var lz := 2.45
	_spawn_glb("fallen_log_toadstools.glb", Vector3(lx, _terrain_height(lx, lz) - 0.04, lz), -18.0, Vector3(0.92, 0.92, 0.92), log_rules)

	# 2. Stylized Wild Grapevines (sunlit hillside terrace + secondary cluster!)
	var vine_rules := {
		"rock": _mat_cache["rock"],
		"stems": _mat_cache["bark_oak"],
		"leaves": _mat_cache["prop_vine_leaf"],
		"grapes": _mat_cache["prop_grape"],
	}
	for vp in [
		[Vector2(6.2, 2.2), 28.0, 1.05],
		[Vector2(7.8, 0.4), -45.0, 0.92],
		[Vector2(-3.5, 4.4), 115.0, 0.85],
	]:
		var p2: Vector2 = vp[0]
		_spawn_glb("wild_grapevine.glb", Vector3(p2.x, _terrain_height(p2.x, p2.y) - 0.06, p2.y), vp[1], Vector3(vp[2], vp[2], vp[2]), vine_rules)

	# 3. Dramatic Gold Crystal Rock Outcrops (warm glowing amber-gold luxury resource, 100% natural!)
	var gold_rules := {
		"hostrock": _mat_cache["rock_dark"],
		"crystals": _mat_cache["prop_gold"],
	}
	for gp in [
		[Vector2(-5.4, 5.2), 32.0, 1.12],
		[Vector2(-7.2, 7.0), -58.0, 0.88],
	]:
		var g2: Vector2 = gp[0]
		_spawn_glb("gold_crystal_rock.glb", Vector3(g2.x, _terrain_height(g2.x, g2.y) - 0.05, g2.y), gp[1], Vector3(gp[2], gp[2], gp[2]), gold_rules)

	# 4. Blooming Stylized Wildflower Clumps (dense around 2m close-up & across the sunlit 5x5 meadows!)
	var fl_a_rules := {
		"stems": _mat_cache["prop_reed"],
		"petalsa": _mat_cache["prop_flower_yellow"],
		"petalsb": _mat_cache["prop_flower_white"],
		"centers": _mat_cache["prop_flower_yellow"],
	}
	var fl_b_rules := {
		"stems": _mat_cache["prop_reed"],
		"petalsa": _mat_cache["prop_flower_lavender"],
		"petalsb": _mat_cache["prop_flower_coral"],
		"centers": _mat_cache["prop_flower_yellow"],
	}
	# Hand-placed hero foreground wildflowers for the 2m close-up!
	var hero_flowers := [
		["wildflower_clump_a.glb", -0.75, 3.15, 0.92],
		["wildflower_clump_b.glb", -1.95, 3.32, 0.88],
		["wildflower_clump_a.glb", -0.35, 2.55, 0.78],
		["wildflower_clump_b.glb", -2.35, 2.15, 0.85],
		["wildflower_clump_a.glb", -1.25, 1.72, 0.82],
		["wildflower_clump_b.glb", 0.25, 3.35, 0.90],
	]
	for hf in hero_flowers:
		var gy := _terrain_height(hf[1], hf[2])
		var rules := fl_a_rules if hf[0] == "wildflower_clump_a.glb" else fl_b_rules
		_spawn_glb(hf[0], Vector3(hf[1], gy - 0.02, hf[2]), _rng.randf_range(0, 360), Vector3(hf[3], hf[3], hf[3]), rules)

	# Scatter 75 additional wildflower clumps across the 5x5 meadows
	for i in range(75):
		var fx := _rng.randf_range(-13.5, 13.5)
		var fz := _rng.randf_range(-11.0, 13.5)
		var fy := _terrain_height(fx, fz)
		if _river_dist(fx, fz) < 0.9 or fy > 3.2 or fy < 0.15:
			continue
		var is_a := (i % 2 == 0)
		var sc := _rng.randf_range(0.75, 1.18)
		_spawn_glb(
			"wildflower_clump_a.glb" if is_a else "wildflower_clump_b.glb",
			Vector3(fx, fy - 0.02, fz),
			_rng.randf_range(0, 360),
			Vector3(sc, sc, sc),
			fl_a_rules if is_a else fl_b_rules
		)

	# 5. Woodland Ferns around tree roots, boulders & fallen log
	var fern_rules := {"*": _mat_cache["prop_fern"]}
	var fern_spots := [
		Vector2(-2.2, 2.75), Vector2(-0.95, 1.92), Vector2(-2.85, 1.95),
		Vector2(-3.2, 0.9), Vector2(3.1, 0.1), Vector2(-5.4, -1.6),
		Vector2(4.4, 3.8), Vector2(-4.2, 6.2), Vector2(5.2, -3.2),
		Vector2(-7.2, -4.6), Vector2(-2.2, -5.2), Vector2(8.0, 7.6),
	]
	for fs in fern_spots:
		var gy := _terrain_height(fs.x, fs.y)
		var sc := _rng.randf_range(0.85, 1.25)
		_spawn_glb("fern_stylized.glb", Vector3(fs.x, gy - 0.02, fs.y), _rng.randf_range(0, 360), Vector3(sc, sc, sc), fern_rules)

	# 6. Stylized Water Lily Pads & Pink Lotus Blossoms floating on the turquoise river!
	var lily_rules := {
		"lilypads": _mat_cache["prop_lilypad"],
		"lotus": _mat_cache["prop_lotus"],
	}
	var lily_spots := [
		Vector2(0.85, 2.75),  # right in the 2m close-up water!
		Vector2(1.45, 0.85),
		Vector2(-0.45, -1.2),
		Vector2(-3.6, -4.8),
		Vector2(4.6, 5.4),
		Vector2(7.4, 8.2),
	]
	for ls in lily_spots:
		var sc := _rng.randf_range(0.85, 1.18)
		_spawn_glb("lilypad_lotus.glb", Vector3(ls.x, WATER_Y + 0.01, ls.y), _rng.randf_range(0, 360), Vector3(sc, sc, sc), lily_rules)

	# 7. Waterside Cattail Reeds
	var reed_rules := {
		"reeds": _mat_cache["prop_reed"],
		"cattails": _mat_cache["prop_cattail"],
	}
	var reed_spots := [
		Vector2(0.35, 1.55), Vector2(2.65, 2.35), Vector2(-1.6, -2.5),
		Vector2(-2.9, -6.2), Vector2(3.6, 3.2), Vector2(6.8, 5.4),
		Vector2(8.8, 9.8), Vector2(4.4, 8.4),
	]
	for rs in reed_spots:
		var gy := _terrain_height(rs.x, rs.y)
		var sc := _rng.randf_range(0.85, 1.20)
		_spawn_glb("cattail_reed.glb", Vector3(rs.x, minf(gy, 0.15) - 0.04, rs.y), _rng.randf_range(0, 360), Vector3(sc, sc, sc), reed_rules)


# ── 28,000+ GPU-Instanced Curved Stylized Grass Blades (MultiMeshInstance3D) ──

func _build_curved_grass_tuft_mesh() -> ArrayMesh:
	# Build a lush 3-blade arched tuft mesh (each blade curved in 3 segments) so every
	# MultiMesh instance looks organic, airy, and hand-crafted even at 2m close-up!
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var blade_configs := [
		[Vector3(0.0, 0.0, 0.0), 0.0, 0.44, 0.068, 0.11],
		[Vector3(0.045, 0.0, 0.025), 2.1, 0.36, 0.058, 0.09],
		[Vector3(-0.042, 0.0, 0.030), 4.2, 0.39, 0.060, 0.10],
	]
	for bc in blade_configs:
		var base_p: Vector3 = bc[0]
		var yaw: float = bc[1]
		var h: float = bc[2]
		var w0: float = bc[3]
		var bend: float = bc[4]
		var dir_x := Vector3(cos(yaw), 0.0, sin(yaw))
		var dir_z := Vector3(-sin(yaw), 0.0, cos(yaw))

		var segs := 3
		for s in range(segs):
			var t0 := float(s) / float(segs)
			var t1 := float(s + 1) / float(segs)
			var hw0 := w0 * 0.5 * (1.0 - t0 * 0.92)
			var hw1 := w0 * 0.5 * (1.0 - t1 * 0.98)
			var c0 := base_p + Vector3(0.0, t0 * h, 0.0) + dir_z * (t0 * t0 * bend)
			var c1 := base_p + Vector3(0.0, t1 * h, 0.0) + dir_z * (t1 * t1 * bend)

			var p0l := c0 - dir_x * hw0
			var p0r := c0 + dir_x * hw0
			var p1l := c1 - dir_x * hw1
			var p1r := c1 + dir_x * hw1

			var n := Vector3(0.0, 1.0, 0.0)
			st.set_normal(n); st.set_uv(Vector2(0.0, t0)); st.add_vertex(p0l)
			st.set_normal(n); st.set_uv(Vector2(1.0, t0)); st.add_vertex(p0r)
			st.set_normal(n); st.set_uv(Vector2(1.0, t1)); st.add_vertex(p1r)

			st.set_normal(n); st.set_uv(Vector2(0.0, t0)); st.add_vertex(p0l)
			st.set_normal(n); st.set_uv(Vector2(1.0, t1)); st.add_vertex(p1r)
			st.set_normal(n); st.set_uv(Vector2(0.0, t1)); st.add_vertex(p1l)

	return st.commit()


func _build_28k_stylized_grass_carpet() -> void:
	# 10,500 3-blade tufts = 31,500 individual curved stylized grass blades!
	var transforms: Array[Transform3D] = []

	# 1. Extra-lush dense carpet in the 2m hero closeup clearing & opposite bank!
	for _i in range(2600):
		var gx := _rng.randf_range(-4.5, 5.2)
		var gz := _rng.randf_range(-1.8, 5.6)
		var rd := _river_dist(gx, gz)
		if rd < 0.35:
			continue
		if Vector2(gx + 1.55, gz - 2.45).length() < 0.62:
			continue
		var gy := _terrain_height(gx, gz)
		if gy < 0.10 or gy > 3.2:
			continue
		# Keep grass right in front of the closeup lens slightly lower so fallen log & toadstools shine!
		var near_cam := Vector2(gx + 0.35, gz - 4.4).length()
		var sc := _rng.randf_range(0.58, 0.85) if near_cam < 1.6 else _rng.randf_range(0.78, 1.24)
		var basis := Basis.from_euler(Vector3(_rng.randf_range(-0.1, 0.1), _rng.randf_range(0.0, TAU), _rng.randf_range(-0.1, 0.1)))
		basis = basis.scaled(Vector3(sc, sc * _rng.randf_range(0.85, 1.22), sc))
		transforms.append(Transform3D(basis, Vector3(gx, gy - 0.03, gz)))

	# 2. Lush valley-wide 5x5 meadow carpet across all 25 hexes
	for _i in range(11000):
		var gx := _rng.randf_range(-16.5, 16.5)
		var gz := _rng.randf_range(-15.5, 16.5)
		var rd := _river_dist(gx, gz)
		if rd < 0.55:
			continue
		var gy := _terrain_height(gx, gz)
		if gy < 0.18 or gy > 3.65:
			continue
		# Skip very steep cliff slopes
		var slope_x := absf(_terrain_height(gx + 0.35, gz) - gy) / 0.35
		var slope_z := absf(_terrain_height(gx, gz + 0.35) - gy) / 0.35
		if slope_x + slope_z > 0.72:
			continue
		var sc := _rng.randf_range(0.85, 1.48)
		var basis := Basis.from_euler(Vector3(0.0, _rng.randf_range(0.0, TAU), 0.0))
		basis = basis.scaled(Vector3(sc, sc * _rng.randf_range(0.85, 1.30), sc))
		transforms.append(Transform3D(basis, Vector3(gx, gy - 0.03, gz)))

	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = _build_curved_grass_tuft_mesh()
	mm.instance_count = transforms.size()
	for idx in range(transforms.size()):
		mm.set_instance_transform(idx, transforms[idx])

	var mmi := MultiMeshInstance3D.new()
	mmi.name = "StylizedGrassCarpet_30kBlades"
	mmi.multimesh = mm
	mmi.material_override = _mat_cache["grass"]
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mmi)
	print("[ANSATZ_B] Instanced %d stylized 3-blade grass tufts (= %d blades)" % [transforms.size(), transforms.size() * 3])


func _build_ambient_particles() -> void:
	# Floating golden afternoon pollen & blossom petals (GPUParticles3D)
	var gp := GPUParticles3D.new()
	gp.name = "GoldenPollenAndPetals"
	gp.amount = 220
	gp.lifetime = 8.0
	gp.preprocess = 5.0
	gp.visibility_aabb = AABB(Vector3(-18, -2, -18), Vector3(36, 14, 36))

	var pm := ParticleProcessMaterial.new()
	pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pm.emission_box_extents = Vector3(14.0, 4.5, 14.0)
	pm.direction = Vector3(0.6, -0.15, 0.35)
	pm.spread = 35.0
	pm.initial_velocity_min = 0.25
	pm.initial_velocity_max = 0.65
	pm.gravity = Vector3(0.0, -0.05, 0.0)
	pm.scale_min = 0.035
	pm.scale_max = 0.085
	gp.process_material = pm

	var quad := QuadMesh.new()
	quad.size = Vector2(0.085, 0.085)
	quad.material = _make_shader_mat("res://shaders/stylized_pollen.gdshader", {
		"mote_color": Color(1.0, 0.94, 0.58),
	})
	gp.draw_pass_1 = quad
	gp.position = Vector3(0.0, 3.8, 0.0)
	add_child(gp)
