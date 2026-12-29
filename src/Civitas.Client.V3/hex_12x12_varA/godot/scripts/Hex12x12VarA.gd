extends Node3D

# Civitas 3 — Full 12x12 (144 Pointy-Top Hexes) Per-Hex Distinct Biotope Board (Variant A)
# Driven directly by hex-manifest-12x12.json — every individual hex (q, r) is its own readable biotope!

var shot_mode: String = "all_stills"
var hex_mode: String = "off"
var out_dir: String = ""
var auto_quit: bool = false

var cam: Camera3D
var sun: DirectionalLight3D
var world_env: WorldEnvironment
var terrain_smat: ShaderMaterial
var water_smat: ShaderMaterial
var hex_tint_lut_tex: ImageTexture

var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}
var _shared_assets_root: String = ""
var _hexes: Array = []
var _hex_grid: Dictionary = {}  # Vector2i(q, r) -> hex dict

var _shots_queue: Array[Dictionary] = []
var _shot_idx: int = 0
var _phase: int = 0
var _frame_counter: int = 0
var _last_usec: int = 0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}

var _clip_frame: int = 0
const CLIP_TOTAL_FRAMES: int = 600

const GRID_Q: int = 12
const GRID_R: int = 12
const HEX_RADIUS: float = 2.6
const HEX_DX: float = 4.503332099679081
const HEX_DZ: float = 3.900000000000000
const HEX_X0: float = 25.894159573154715
const HEX_Z0: float = 21.450000000000000
const WATER_Y: float = -0.22
const WARMUP_FRAMES: int = 24
const SAMPLE_FRAMES: int = 48


func _ready() -> void:
	_shared_assets_root = ProjectSettings.globalize_path("res://../../diorama_compare/godot/assets").simplify_path()
	_parse_args()
	_init_river_spine()
	_load_hex_manifest_and_lut()
	_build_environment_and_sun()
	_build_camera()
	_build_terrain()
	_build_water()
	_populate_all_144_hex_biotopes()

	_telemetry = {
		"style": "Variant A — Warm Tactile Stylized 4X Studio-PBR (Per-Hex 144-Biotope Board)",
		"godot_version": Engine.get_version_info().get("string", "4.7.2"),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {}
	}

	if shot_mode == "clip":
		_set_hex_grid(0.0)
		_update_clip_camera(0)
	else:
		_prepare_shot_queue()
		if _shots_queue.size() > 0:
			_apply_shot_preset(_shots_queue[0])

	_last_usec = Time.get_ticks_usec()
	print("[Hex12x12VarA] Ready | 144 per-hex biotopes loaded | shot=%s hex=%s | GPU=%s" % [shot_mode, hex_mode, _telemetry["adapter"]])


func _parse_args() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shot="):
			shot_mode = arg.split("=")[1].strip_edges().to_lower()
		elif arg.begins_with("--hex="):
			hex_mode = arg.split("=")[1].strip_edges().to_lower()
		elif arg.begins_with("--out-dir="):
			out_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			auto_quit = true
	if out_dir == "":
		out_dir = ProjectSettings.globalize_path("res://../evidence-out").simplify_path()
	DirAccess.make_dir_recursive_absolute(out_dir)


func _load_hex_manifest_and_lut() -> void:
	var mpath := ProjectSettings.globalize_path("res://../hex-manifest-12x12.json").simplify_path()
	var text := FileAccess.get_file_as_string(mpath)
	var data = JSON.parse_string(text)
	if data is Dictionary and data.has("hexes"):
		_hexes = data["hexes"]
	var lut_img := Image.create(GRID_Q, GRID_R, false, Image.FORMAT_RGBA8)
	for h in _hexes:
		var q := int(h["q"])
		var r := int(h["r"])
		_hex_grid[Vector2i(q, r)] = h
		var t: Array = h.get("tint_rgb", [1.0, 1.0, 1.0])
		var is_swamp := 1.0 if String(h["biome"]) == "swamp_marsh" else 0.0
		lut_img.set_pixel(q, r, Color(clampf(float(t[0]) / 1.5, 0.0, 1.0), clampf(float(t[1]) / 1.5, 0.0, 1.0), clampf(float(t[2]) / 1.5, 0.0, 1.0), is_swamp))
	hex_tint_lut_tex = ImageTexture.create_from_image(lut_img)


func _prepare_shot_queue() -> void:
	_shots_queue.clear()
	if shot_mode == "all_stills":
		_shots_queue = [
			{"key": "close", "preset": "close", "hex": false, "file": "civitas3-hex12x12-varA-close.png"},
			{"key": "tactical_hex", "preset": "tactical", "hex": true, "file": "civitas3-hex12x12-varA-tactical-hex.png"},
			{"key": "wide", "preset": "wide", "hex": false, "file": "civitas3-hex12x12-varA-wide.png"},
			{"key": "wide_hex", "preset": "wide", "hex": true, "file": "civitas3-hex12x12-varA-wide-hex.png"},
		]
	else:
		var use_hex := (hex_mode == "on")
		var suffix := "-hex" if use_hex else ""
		var fname := "civitas3-hex12x12-varA-%s%s.png" % [shot_mode, suffix]
		_shots_queue = [
			{"key": "%s%s" % [shot_mode, "_hex" if use_hex else ""], "preset": shot_mode, "hex": use_hex, "file": fname}
		]


func _set_hex_grid(opacity: float) -> void:
	if terrain_smat:
		terrain_smat.set_shader_parameter("hex_grid_opacity", opacity)
	if water_smat:
		water_smat.set_shader_parameter("hex_grid_opacity", opacity)


func _apply_shot_preset(spec: Dictionary) -> void:
	var preset: String = spec["preset"]
	var use_hex: bool = spec["hex"]
	_set_hex_grid(0.42 if use_hex else 0.0)
	match preset:
		"close":
			cam.fov = 35.0
			var c_lodge := _hex_center_xz(5, 5)
			cam.position = Vector3(c_lodge.x + 8.6, 7.6, c_lodge.y + 11.8)
			cam.look_at(Vector3(c_lodge.x - 0.3, 1.15, c_lodge.y + 1.8), Vector3.UP)
		"tactical":
			cam.fov = 35.0
			cam.position = Vector3(-4.0, 23.0, 30.0)
			cam.look_at(Vector3(1.0, 0.5, 0.0), Vector3.UP)
		"wide":
			cam.fov = 36.0
			cam.position = Vector3(-22.0, 33.0, 42.0)
			cam.look_at(Vector3(1.0, 1.6, -1.2), Vector3.UP)
		_:
			cam.fov = 36.0
			cam.position = Vector3(-22.0, 33.0, 42.0)
			cam.look_at(Vector3(1.0, 1.6, -1.2), Vector3.UP)


# ---------------------------------------------------------------------------
# Exact Mirror of Blender Per-Hex Height Function (Millimeter Grounding!)
# ---------------------------------------------------------------------------
func _smoothstep_f(edge0: float, edge1: float, x: float) -> float:
	if edge1 == edge0:
		return 0.0
	var t := clampf((x - edge0) / (edge1 - edge0), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)


func _fbm_noise(x: float, z: float) -> float:
	var v := 0.0
	v += 0.50 * sin(x * 0.24 + 0.7) * cos(z * 0.22 - 0.4)
	v += 0.28 * sin(x * 0.52 - z * 0.39 + 1.9)
	v += 0.14 * cos(x * 1.05 + z * 0.91 - 0.8)
	return v


func _hex_center_xz(q: int, r: int) -> Vector2:
	return Vector2(HEX_DX * (float(q) + 0.5 * float(r & 1)) - HEX_X0, HEX_DZ * float(r) - HEX_Z0)


func _world_to_hex(gx: float, gz: float) -> Vector2i:
	var px := gx + HEX_X0
	var pz := gz + HEX_Z0
	var qf := (sqrt(3.0) / 3.0 * px - (1.0 / 3.0) * pz) / HEX_RADIUS
	var rf := (2.0 / 3.0 * pz) / HEX_RADIUS
	var sf := -qf - rf
	var rq := roundf(qf)
	var rr := roundf(rf)
	var rs := roundf(sf)
	var dq := absf(rq - qf)
	var dr := absf(rr - rf)
	var ds := absf(rs - sf)
	if dq > dr and dq > ds:
		rq = -rr - rs
	elif dr > ds:
		rr = -rq - rs
	var ro := int(rr)
	var qo := int(rq) + (ro >> 1)
	return Vector2i(qo, ro)


func _hex_target_elevation(biome: String, gx: float, gz: float, cx: float, cz: float) -> float:
	var local_r := Vector2(gx - cx, gz - cz).length() / HEX_RADIUS
	var inner := 1.0 - _smoothstep_f(0.45, 0.95, local_r)
	match biome:
		"coastal_bay_water":
			return -1.45 + 0.08 * sin(gx * 0.5 + gz * 0.4)
		"coastal_jetty_cove":
			var shore_t := _smoothstep_f(-1.4, 1.4, (gx - cx) * 0.7 - (gz - cz) * 0.7)
			return lerpf(-0.95, 0.28, shore_t)
		"river_valley", "river_bridge_crossing":
			return 0.42 * (1.0 - inner) - 0.82 * inner
		"clear_pond_lilypad":
			var pond_inner := 1.0 - _smoothstep_f(0.42, 0.86, local_r)
			return 0.48 * (1.0 - pond_inner) - 0.98 * pond_inner
		"swamp_marsh":
			var puddle := sin(gx * 0.95 + 0.4) * cos(gz * 0.95 - 0.3)
			return -0.14 + 0.28 * puddle
		"sandy_shore_cove":
			return 0.14 + 0.12 * _fbm_noise(gx, gz)
		"reed_wetland":
			return 0.12 + 0.16 * _fbm_noise(gx, gz)
		"mountain_peak":
			return 0.85 + 1.85 * inner
		"alpine_snow_ridge":
			return 1.15 + 1.25 * inner + 0.22 * _fbm_noise(gx, gz)
		"rocky_quarry_boulders":
			return 0.78 + 0.55 * inner + 0.16 * _fbm_noise(gx, gz)
		"settlement_hearth":
			return 0.62
		"golden_wheatfield":
			return 0.64 + 0.08 * sin(gx * 0.4) * cos(gz * 0.4)
		"lush_jungle":
			return 0.74 + 0.28 * _fbm_noise(gx, gz)
		"nordic_pine_forest":
			return 0.82 + 0.26 * _fbm_noise(gx, gz)
		"silver_birch_grove":
			return 0.68 + 0.20 * _fbm_noise(gx, gz)
		"oak_woodland":
			return 0.72 + 0.22 * _fbm_noise(gx, gz)
		"timber_camp_clearing":
			return 0.60 + 0.12 * _fbm_noise(gx, gz)
		_:
			return 0.56 + 0.20 * _fbm_noise(gx, gz)


var _river_spine_pts: Array[Vector2] = []


func _init_river_spine() -> void:
	_river_spine_pts.clear()
	for hq in [[9, 2], [8, 3], [7, 4], [6, 5], [5, 6], [4, 7], [3, 8], [2, 9]]:
		_river_spine_pts.append(_hex_center_xz(hq[0], hq[1]))


func _dist_to_river_spine(gx: float, gz: float) -> float:
	var best := 1e9
	var p := Vector2(gx, gz)
	for i in range(_river_spine_pts.size() - 1):
		var a := _river_spine_pts[i]
		var b := _river_spine_pts[i + 1]
		var ab := b - a
		var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 0.0001), 0.0, 1.0)
		var d := p.distance_to(a + ab * t)
		if d < best:
			best = d
	return best


func terrain_height(gx: float, gz: float) -> float:
	var h0 := _world_to_hex(gx, gz)
	var in_board := (h0.x >= 0 and h0.x < GRID_Q and h0.y >= 0 and h0.y < GRID_R)
	var w_sum := 0.0
	var h_sum := 0.0
	for dr in range(-1, 2):
		for dq in range(-1, 2):
			var key := Vector2i(h0.x + dq, h0.y + dr)
			if _hex_grid.has(key):
				var c := _hex_center_xz(key.x, key.y)
				var d2 := (gx - c.x) * (gx - c.x) + (gz - c.y) * (gz - c.y)
				var w := exp(-d2 / (HEX_RADIUS * HEX_RADIUS * 0.52))
				var b: String = _hex_grid[key]["biome"]
				h_sum += w * _hex_target_elevation(b, gx, gz, c.x, c.y)
				w_sum += w
	if w_sum < 0.0001:
		return -1.45
	var h := h_sum / w_sum
	var rd := _dist_to_river_spine(gx, gz)
	var rw := 1.65 + 0.18 * sin(gx * 0.45 + gz * 0.35)
	var river_t := 1.0 - _smoothstep_f(rw * 0.38, rw * 1.38, rd)
	if river_t > 0.0:
		h = lerpf(h, -0.86, river_t)
	if not in_board:
		var c := _hex_center_xz(clampi(h0.x, 0, GRID_Q - 1), clampi(h0.y, 0, GRID_R - 1))
		var edge_d := Vector2(gx - c.x, gz - c.y).length()
		var sea_t := _smoothstep_f(HEX_RADIUS * 0.85, HEX_RADIUS * 1.95, edge_d)
		h = lerpf(h, -1.45, sea_t)
	return h


# ---------------------------------------------------------------------------
# Environment, HDRI & Sun (Variant A)
# ---------------------------------------------------------------------------
func _build_environment_and_sun() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := PanoramaSkyMaterial.new()

	var hdri_tex := _load_tex_abs(_shared_assets_root.path_join("polyhaven/hdri/hdri_morning_warm.hdr"))
	if hdri_tex:
		sky_mat.panorama = hdri_tex
	sky_mat.energy_multiplier = 1.18
	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_sky_contribution = 0.82
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.06

	env.ssao_enabled = true
	env.ssao_radius = 0.80
	env.ssao_intensity = 1.20
	env.ssao_power = 1.35
	env.glow_enabled = false

	env.fog_enabled = true
	env.fog_light_color = Color(0.95, 0.87, 0.74)
	env.fog_density = 0.0028
	env.fog_sky_affect = 0.35

	env.adjustment_enabled = true
	env.adjustment_saturation = 1.15
	env.adjustment_contrast = 1.05

	world_env.environment = env
	add_child(world_env)

	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
	sun.shadow_bias = 0.035
	sun.shadow_normal_bias = 1.35
	sun.directional_shadow_max_distance = 100.0
	sun.light_color = Color(1.0, 0.90, 0.74)
	sun.light_energy = 2.40
	sun.rotation_degrees = Vector3(-34.0, -40.0, 0.0)
	add_child(sun)


func _build_camera() -> void:
	cam = Camera3D.new()
	cam.near = 0.15
	cam.far = 260.0
	cam.current = true
	add_child(cam)


# ---------------------------------------------------------------------------
# Texture, Material & GLB Helpers
# ---------------------------------------------------------------------------
func _load_tex_abs(abs_path: String) -> Texture2D:
	if _tex_cache.has(abs_path):
		return _tex_cache[abs_path]
	if FileAccess.file_exists(abs_path):
		var img := Image.load_from_file(abs_path)
		if img:
			if not abs_path.ends_with(".hdr"):
				img.generate_mipmaps()
			var tex := ImageTexture.create_from_image(img)
			_tex_cache[abs_path] = tex
			return tex
	push_warning("Missing texture: " + abs_path)
	return null


func _load_pbr_set(alias: String) -> Dictionary:
	var base := _shared_assets_root.path_join("polyhaven/textures/%s" % alias)
	var out := {}
	for k: String in ["diff", "nor_gl", "rough"]:
		for ext: String in ["jpg", "png"]:
			var p: String = base.path_join("%s.%s" % [k, ext])
			if FileAccess.file_exists(p):
				out[k] = _load_tex_abs(p)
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


func _instantiate_glb_abs(abs_path: String) -> Node3D:
	if _glb_cache.has(abs_path):
		return (_glb_cache[abs_path] as Node3D).duplicate() as Node3D
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var err := gltf.append_from_file(abs_path, state)
	if err != OK:
		push_error("Failed to load glTF/GLB (%d): %s" % [err, abs_path])
		return Node3D.new()
	var node := gltf.generate_scene(state) as Node3D
	if node == null:
		return Node3D.new()
	_glb_cache[abs_path] = node
	return node.duplicate() as Node3D


func _local_mesh_abs(filename: String) -> String:
	return ProjectSettings.globalize_path("res://assets/meshes/" + filename).simplify_path()


func _shared_mesh_abs(filename: String) -> String:
	return _shared_assets_root.path_join("meshes/" + filename)


func _shared_polyhaven_model_abs(rel_path: String) -> String:
	return _shared_assets_root.path_join("polyhaven/models/" + rel_path)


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


func _extract_mesh_and_aabb(abs_path: String, mat_map: Dictionary = {}) -> Dictionary:
	var inst := _instantiate_glb_abs(abs_path)
	var found_mesh: Mesh = null
	var found_xf: Transform3D = Transform3D.IDENTITY
	var stack: Array = [[inst, Transform3D.IDENTITY]]
	while stack.size() > 0:
		var pair = stack.pop_back()
		var n: Node = pair[0]
		var xf: Transform3D = pair[1]
		if n is Node3D and n != inst:
			xf = xf * (n as Node3D).transform
		if n is MeshInstance3D and (n as MeshInstance3D).mesh:
			found_mesh = (n as MeshInstance3D).mesh.duplicate() as Mesh
			found_xf = xf
			break
		for c in n.get_children():
			stack.append([c, xf])
	inst.queue_free()
	if found_mesh and mat_map.size() > 0:
		for s in range(found_mesh.get_surface_count()):
			var orig: Material = found_mesh.surface_get_material(s)
			var mname: String = orig.resource_name if orig else ""
			if mat_map.has(mname):
				found_mesh.surface_set_material(s, mat_map[mname])
	var aabb := found_xf * found_mesh.get_aabb() if found_mesh else AABB()
	return {"mesh": found_mesh, "aabb": aabb, "xf": found_xf}


func _place_normalized_model_abs(abs_path: String, gx: float, gz: float, target_extent: float, yaw_deg: float, sink: float = 0.03) -> Node3D:
	var holder := Node3D.new()
	var inst := _instantiate_glb_abs(abs_path)
	var aabb := _compute_local_aabb(inst)
	var max_dim := maxf(aabb.size.x, maxf(aabb.size.y, aabb.size.z))
	var sc := target_extent / max_dim if max_dim > 0.001 else 1.0
	inst.scale = Vector3.ONE * sc
	inst.position = Vector3(-(aabb.position.x + aabb.size.x * 0.5) * sc, -aabb.position.y * sc, -(aabb.position.z + aabb.size.z * 0.5) * sc)
	holder.add_child(inst)
	holder.position = Vector3(gx, terrain_height(gx, gz) - sink, gz)
	holder.rotation_degrees = Vector3(0.0, yaw_deg, 0.0)
	add_child(holder)
	return holder


func _create_multimesh(mesh: Mesh, xforms: Array[Transform3D], cast_shadows: bool = true) -> MultiMeshInstance3D:
	if mesh == null or xforms.is_empty():
		return null
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = xforms.size()
	for i in range(xforms.size()):
		mm.set_instance_transform(i, xforms[i])
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadows else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mmi)
	return mmi


func _make_foliage_shader_mat(diff_rel: String, nor_rel: String, tint: Color, backlight: Color) -> ShaderMaterial:
	var smat := ShaderMaterial.new()
	smat.shader = load("res://shaders/foliage_wind.gdshader") as Shader
	smat.set_shader_parameter("albedo_tex", _load_tex_abs(_shared_assets_root.path_join(diff_rel)))
	smat.set_shader_parameter("normal_tex", _load_tex_abs(_shared_assets_root.path_join(nor_rel)))
	smat.set_shader_parameter("foliage_tint", tint)
	smat.set_shader_parameter("backlight_color", backlight)
	smat.set_shader_parameter("alpha_scissor", 0.42)
	smat.set_shader_parameter("wind_strength", 0.038)
	smat.set_shader_parameter("roughness_val", 0.72)
	return smat


# ---------------------------------------------------------------------------
# Terrain & Water
# ---------------------------------------------------------------------------
func _build_terrain() -> void:
	var terrain := _instantiate_glb_abs(_local_mesh_abs("terrain_12x12_hex.glb"))
	terrain_smat = ShaderMaterial.new()
	terrain_smat.shader = load("res://shaders/pbr_splat_hex_terrain.gdshader") as Shader

	var g_maps := _load_pbr_set("meadow_grass")
	var d_maps := _load_pbr_set("forest_floor")
	var r_maps := _load_pbr_set("cliff_rock")
	var s_maps := _load_pbr_set("river_sand")

	terrain_smat.set_shader_parameter("grass_albedo", g_maps.get("diff"))
	terrain_smat.set_shader_parameter("grass_normal", g_maps.get("nor_gl"))
	terrain_smat.set_shader_parameter("grass_rough", g_maps.get("rough"))
	terrain_smat.set_shader_parameter("dirt_albedo", d_maps.get("diff"))
	terrain_smat.set_shader_parameter("dirt_normal", d_maps.get("nor_gl"))
	terrain_smat.set_shader_parameter("dirt_rough", d_maps.get("rough"))
	terrain_smat.set_shader_parameter("rock_albedo", r_maps.get("diff"))
	terrain_smat.set_shader_parameter("rock_normal", r_maps.get("nor_gl"))
	terrain_smat.set_shader_parameter("rock_rough", r_maps.get("rough"))
	terrain_smat.set_shader_parameter("sand_albedo", s_maps.get("diff"))
	terrain_smat.set_shader_parameter("sand_normal", s_maps.get("nor_gl"))
	terrain_smat.set_shader_parameter("sand_rough", s_maps.get("rough"))
	terrain_smat.set_shader_parameter("hex_tint_lut", hex_tint_lut_tex)
	terrain_smat.set_shader_parameter("water_level", WATER_Y)
	terrain_smat.set_shader_parameter("uv_scale", 1.25)
	terrain_smat.set_shader_parameter("rock_triplanar_scale", 0.34)
	terrain_smat.set_shader_parameter("normal_strength", 1.20)
	terrain_smat.set_shader_parameter("hex_grid_opacity", 0.0)

	_apply_material_map(terrain, {"Mat_TerrainSplat": terrain_smat})
	for child in terrain.get_children():
		if child is GeometryInstance3D:
			(child as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(terrain)


func _build_water() -> void:
	var water := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(72.0, 64.0)
	plane.subdivide_width = 32
	plane.subdivide_depth = 28
	water.mesh = plane
	water.position = Vector3(0.0, WATER_Y, 0.0)
	water.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	water_smat = ShaderMaterial.new()
	water_smat.shader = load("res://shaders/pbr_river_water.gdshader") as Shader
	water_smat.set_shader_parameter("hex_tint_lut", hex_tint_lut_tex)
	water_smat.set_shader_parameter("shallow_color", Color(0.14, 0.62, 0.58))
	water_smat.set_shader_parameter("deep_color", Color(0.04, 0.24, 0.34))
	water_smat.set_shader_parameter("foam_color", Color(0.95, 0.98, 1.0))
	water_smat.set_shader_parameter("absorption_depth", 0.92)
	water_smat.set_shader_parameter("foam_width", 0.18)
	water_smat.set_shader_parameter("water_roughness", 0.06)
	water_smat.set_shader_parameter("hex_grid_opacity", 0.0)
	water.material_override = water_smat
	add_child(water)


# ---------------------------------------------------------------------------
# Populate EVERY SINGLE ONE of the 144 Hexes with its Own Distinct Biotope!
# ---------------------------------------------------------------------------
func _populate_all_144_hex_biotopes() -> void:
	# Shared PBR materials
	var mat_stone := _make_pbr_mat("stone_masonry", 1.15, Color(0.95, 0.92, 0.88), 0.92, 1.35)
	var mat_plaster := _make_pbr_mat("wall_plaster", 1.2, Color(1.02, 0.96, 0.86), 0.90, 1.0)
	var mat_timber := _make_pbr_mat("timber_oak", 1.1, Color(0.76, 0.58, 0.42), 0.84, 1.2)
	var mat_planks := _make_pbr_mat("bridge_planks", 1.3, Color(0.92, 0.80, 0.66), 0.86, 1.25)
	var mat_roof := _make_pbr_mat("roof_thatch", 1.5, Color(1.12, 0.98, 0.72), 0.95, 1.35)
	var mat_bark := _make_pbr_mat("tree_bark", 1.2, Color(0.92, 0.86, 0.78), 0.94, 1.35)

	var mat_window := StandardMaterial3D.new()
	mat_window.albedo_color = Color(0.98, 0.78, 0.40)
	mat_window.roughness = 0.18
	mat_window.emission_enabled = true
	mat_window.emission = Color(1.0, 0.68, 0.25)
	mat_window.emission_energy_multiplier = 1.65

	var mat_iron := StandardMaterial3D.new()
	mat_iron.albedo_color = Color(0.16, 0.16, 0.18)
	mat_iron.metallic = 0.82
	mat_iron.roughness = 0.42

	var mat_birch_bark := StandardMaterial3D.new()
	mat_birch_bark.albedo_texture = _load_tex_abs(_shared_assets_root.path_join("foliage/bark_birch_diff.png"))
	mat_birch_bark.normal_enabled = true
	mat_birch_bark.normal_texture = _load_tex_abs(_shared_assets_root.path_join("foliage/bark_birch_nor.png"))
	mat_birch_bark.roughness = 0.85

	var mat_oak_leaf := _make_foliage_shader_mat("foliage/leaf_oak_diff.png", "foliage/leaf_oak_nor.png", Color(1.06, 1.12, 0.84), Color(0.34, 0.48, 0.14))
	var mat_birch_leaf := _make_foliage_shader_mat("foliage/leaf_birch_diff.png", "foliage/leaf_birch_nor.png", Color(1.12, 1.14, 0.82), Color(0.42, 0.54, 0.16))
	var mat_pine_leaf := _make_foliage_shader_mat("foliage/needle_pine_diff.png", "foliage/needle_pine_nor.png", Color(0.95, 1.08, 0.88), Color(0.18, 0.34, 0.16))
	var mat_jungle_leaf := _make_foliage_shader_mat("foliage/leaf_oak_diff.png", "foliage/leaf_oak_nor.png", Color(0.32, 0.82, 0.40), Color(0.14, 0.42, 0.18))
	var mat_swamp_leaf := _make_foliage_shader_mat("foliage/leaf_oak_diff.png", "foliage/leaf_oak_nor.png", Color(0.52, 0.62, 0.34), Color(0.16, 0.24, 0.10))

	var tree_mats := {"Mat_TreeBark": mat_bark, "Mat_BirchBark": mat_birch_bark, "Mat_FoliageOak": mat_oak_leaf, "Mat_FoliageBirch": mat_birch_leaf, "Mat_FoliagePine": mat_pine_leaf, "Mat_FoliageJungle": mat_jungle_leaf}
	var swamp_mats := {"Mat_TreeBark": _make_pbr_mat("tree_bark", 1.2, Color(0.55, 0.54, 0.46), 0.96, 1.4), "Mat_FoliageOak": mat_swamp_leaf}

	var r_maps := _load_pbr_set("cliff_rock")
	var mtn_smat := ShaderMaterial.new()
	mtn_smat.shader = load("res://shaders/pbr_mountain_rock.gdshader") as Shader
	mtn_smat.set_shader_parameter("rock_albedo", r_maps.get("diff"))
	mtn_smat.set_shader_parameter("rock_normal", r_maps.get("nor_gl"))
	mtn_smat.set_shader_parameter("rock_rough", r_maps.get("rough"))
	mtn_smat.set_shader_parameter("rock_tint", Color(0.84, 0.85, 0.88))
	mtn_smat.set_shader_parameter("snow_color", Color(0.97, 0.96, 0.94))
	mtn_smat.set_shader_parameter("triplanar_scale", 0.30)
	mtn_smat.set_shader_parameter("snow_start_y", 4.6)
	mtn_smat.set_shader_parameter("snow_full_y", 6.8)

	# Extract MultiMesh templates
	var oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), tree_mats)
	var swamp_oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), swamp_mats)
	var birch_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_birch_detailed.glb"), tree_mats)
	var pine_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_pine_detailed.glb"), tree_mats)
	var jungle_info := _extract_mesh_and_aabb(_local_mesh_abs("tree_jungle_canopy.glb"), tree_mats)
	var boulder_info := _extract_mesh_and_aabb(_local_mesh_abs("boulder_mossy_lod.glb"))
	var fern_info := _extract_mesh_and_aabb(_local_mesh_abs("fern_02_lod.glb"))
	var log_info := _extract_mesh_and_aabb(_local_mesh_abs("dead_tree_trunk_lod.glb"))
	var fence_info := _extract_mesh_and_aabb(_local_mesh_abs("prop_wheat_fence.glb"), {"Mat_TimberOak": mat_timber})
	var barrel_info := _extract_mesh_and_aabb(_shared_mesh_abs("prop_oak_barrel.glb"), {"Mat_TimberOak": mat_timber, "Mat_IronHardware": mat_iron})

	var grass_mesh: Mesh = _extract_mesh_and_aabb(_shared_mesh_abs("foliage_grass_clump.glb"))["mesh"]
	var flower_mesh: Mesh = _extract_mesh_and_aabb(_shared_mesh_abs("foliage_wildflower_clump.glb"))["mesh"]
	var wheat_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_wheat_clump.glb"))["mesh"]
	var reed_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_reed_clump.glb"))["mesh"]
	var lily_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_lily_pad.glb"))["mesh"]

	# Assign foliage shaders/materials
	var grass_shader := load("res://shaders/grass_instanced.gdshader") as Shader
	var mat_grass := ShaderMaterial.new()
	mat_grass.shader = grass_shader
	mat_grass.set_shader_parameter("root_tint", Color(0.28, 0.44, 0.14))
	mat_grass.set_shader_parameter("tip_tint", Color(0.76, 0.94, 0.44))
	mat_grass.set_shader_parameter("backlight_color", Color(0.32, 0.48, 0.14))
	mat_grass.set_shader_parameter("is_flower_petal", false)

	var mat_petal := ShaderMaterial.new()
	mat_petal.shader = grass_shader
	mat_petal.set_shader_parameter("is_flower_petal", true)

	var mat_wheat := ShaderMaterial.new()
	mat_wheat.shader = grass_shader
	mat_wheat.set_shader_parameter("root_tint", Color(0.56, 0.38, 0.10))
	mat_wheat.set_shader_parameter("tip_tint", Color(0.96, 0.72, 0.20))
	mat_wheat.set_shader_parameter("backlight_color", Color(0.45, 0.32, 0.08))
	mat_wheat.set_shader_parameter("wind_strength", 0.085)
	mat_wheat.set_shader_parameter("is_flower_petal", false)

	var mat_reed_blade := ShaderMaterial.new()
	mat_reed_blade.shader = grass_shader
	mat_reed_blade.set_shader_parameter("root_tint", Color(0.14, 0.26, 0.10))
	mat_reed_blade.set_shader_parameter("tip_tint", Color(0.34, 0.50, 0.18))
	mat_reed_blade.set_shader_parameter("backlight_color", Color(0.18, 0.30, 0.10))
	mat_reed_blade.set_shader_parameter("wind_strength", 0.065)
	mat_reed_blade.set_shader_parameter("is_flower_petal", false)

	var mat_cattail := StandardMaterial3D.new()
	mat_cattail.albedo_color = Color(0.30, 0.15, 0.07)
	mat_cattail.roughness = 0.88

	var mat_lily_green := StandardMaterial3D.new()
	mat_lily_green.albedo_color = Color(0.14, 0.42, 0.16)
	mat_lily_green.roughness = 0.30

	var mat_lily_blossom := StandardMaterial3D.new()
	mat_lily_blossom.albedo_color = Color(0.98, 0.84, 0.82)
	mat_lily_blossom.roughness = 0.48

	if grass_mesh: grass_mesh.surface_set_material(0, mat_grass)
	if flower_mesh:
		flower_mesh.surface_set_material(0, mat_grass)
		if flower_mesh.get_surface_count() > 1: flower_mesh.surface_set_material(1, mat_petal)
	if wheat_mesh: wheat_mesh.surface_set_material(0, mat_wheat)
	if reed_mesh:
		reed_mesh.surface_set_material(0, mat_reed_blade)
		if reed_mesh.get_surface_count() > 1: reed_mesh.surface_set_material(1, mat_cattail)
	if lily_mesh:
		lily_mesh.surface_set_material(0, mat_lily_green)
		if lily_mesh.get_surface_count() > 1: lily_mesh.surface_set_material(1, mat_lily_blossom)

	# MultiMesh transform arrays
	var oak_xf: Array[Transform3D] = []
	var swamp_oak_xf: Array[Transform3D] = []
	var birch_xf: Array[Transform3D] = []
	var pine_xf: Array[Transform3D] = []
	var jungle_xf: Array[Transform3D] = []
	var boulder_xf: Array[Transform3D] = []
	var fern_xf: Array[Transform3D] = []
	var log_xf: Array[Transform3D] = []
	var fence_xf: Array[Transform3D] = []
	var barrel_xf: Array[Transform3D] = []
	var grass_xf: Array[Transform3D] = []
	var flower_xf: Array[Transform3D] = []
	var wheat_xf: Array[Transform3D] = []
	var reed_xf: Array[Transform3D] = []
	var lily_xf: Array[Transform3D] = []

	var b_aabb: AABB = boulder_info["aabb"]
	var b_max := maxf(b_aabb.size.x, maxf(b_aabb.size.y, b_aabb.size.z))
	var b_off := Vector3(-(b_aabb.position.x + b_aabb.size.x * 0.5), -b_aabb.position.y, -(b_aabb.position.z + b_aabb.size.z * 0.5))

	var f_aabb: AABB = fern_info["aabb"]
	var f_max := maxf(f_aabb.size.x, maxf(f_aabb.size.y, f_aabb.size.z))
	var f_off := Vector3(-(f_aabb.position.x + f_aabb.size.x * 0.5), -f_aabb.position.y, -(f_aabb.position.z + f_aabb.size.z * 0.5))

	var l_aabb: AABB = log_info["aabb"]
	var l_max := maxf(l_aabb.size.x, maxf(l_aabb.size.y, l_aabb.size.z))
	var l_off := Vector3(-(l_aabb.position.x + l_aabb.size.x * 0.5), -l_aabb.position.y, -(l_aabb.position.z + l_aabb.size.z * 0.5))

	var rng := RandomNumberGenerator.new()
	rng.seed = 20261231
	var peak_files := ["mountain_peak_01.glb", "mountain_peak_02.glb", "mountain_peak_03.glb", "mountain_peak_04.glb", "mountain_peak_05.glb"]

	# Iterate EVERY SINGLE ONE of the 144 hexes and populate its exact biotope!
	for h in _hexes:
		var q := int(h["q"])
		var r := int(h["r"])
		var biome: String = h["biome"]
		var cx := float(h["center_xz"][0])
		var cz := float(h["center_xz"][1])

		match biome:
			"settlement_hearth":
				var lodge := _instantiate_glb_abs(_shared_mesh_abs("hero_timber_lodge.glb"))
				lodge.position = Vector3(cx, terrain_height(cx, cz), cz - 0.35)
				lodge.rotation_degrees = Vector3(0.0, 6.0, 0.0)
				_apply_material_map(lodge, {"Mat_StoneMasonry": mat_stone, "Mat_WallPlaster": mat_plaster, "Mat_TimberOak": mat_timber, "Mat_RoofSurface": mat_roof, "Mat_WindowGlow": mat_window, "Mat_IronHardware": mat_iron})
				add_child(lodge)
				var porch_light := OmniLight3D.new()
				porch_light.position = Vector3(cx, terrain_height(cx, cz) + 1.85, cz + 1.9)
				porch_light.light_color = Color(1.0, 0.74, 0.38)
				porch_light.light_energy = 1.45
				porch_light.omni_range = 5.2
				add_child(porch_light)
				for bp in [[cx - 1.45, cz + 1.55, 0.85], [cx - 1.95, cz + 1.25, 0.80]]:
					barrel_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * float(bp[2])), Vector3(bp[0], terrain_height(bp[0], bp[1]) - 0.02, bp[1])))
				_place_normalized_model_abs(_shared_polyhaven_model_abs("folding_wooden_stool/folding_wooden_stool_1k.gltf"), cx + 1.38, cz + 1.55, 0.62, -28.0, 0.01)
				_place_normalized_model_abs(_shared_polyhaven_model_abs("ceramic_pot/ceramic_pot_1k.gltf"), cx + 0.94, cz + 1.30, 0.48, 42.0, 0.01)

			"river_bridge_crossing":
				var bridge := _instantiate_glb_abs(_shared_mesh_abs("hero_stone_timber_bridge.glb"))
				bridge.position = Vector3(cx, 0.14, cz)
				bridge.rotation_degrees = Vector3(0.0, 38.0, 0.0)
				_apply_material_map(bridge, {"Mat_StoneMasonry": mat_stone, "Mat_TimberOak": mat_timber, "Mat_BridgePlanks": mat_planks})
				add_child(bridge)

			"coastal_jetty_cove":
				var jetty := _instantiate_glb_abs(_local_mesh_abs("coastal_jetty.glb"))
				jetty.position = Vector3(cx + 0.8, WATER_Y - 0.12, cz - 0.6)
				jetty.rotation_degrees = Vector3(0.0, 215.0, 0.0)
				_apply_material_map(jetty, {"Mat_TimberOak": mat_timber, "Mat_BridgePlanks": mat_planks})
				add_child(jetty)
				barrel_xf.append(Transform3D(Basis(Vector3.UP, 0.4).scaled(Vector3.ONE * 0.78), Vector3(cx - 0.8, WATER_Y + 0.38, cz + 0.45)))

			"mountain_peak":
				var pfile: String = peak_files[(q * 3 + r * 5) % peak_files.size()]
				var p_inst := _instantiate_glb_abs(_local_mesh_abs(pfile))
				_apply_material_map(p_inst, {"Mat_MountainRock": mtn_smat})
				p_inst.position = Vector3(cx, terrain_height(cx, cz) - 0.65, cz)
				p_inst.scale = Vector3(rng.randf_range(0.95, 1.18), rng.randf_range(0.92, 1.24), rng.randf_range(0.95, 1.18))
				p_inst.rotation_degrees = Vector3(0.0, rng.randf_range(0.0, 360.0), 0.0)
				add_child(p_inst)

			"alpine_snow_ridge":
				# Secondary sculpted crag + alpine pines + mossy boulders
				var pfile: String = peak_files[(q + r * 2) % peak_files.size()]
				var p_inst := _instantiate_glb_abs(_local_mesh_abs(pfile))
				_apply_material_map(p_inst, {"Mat_MountainRock": mtn_smat})
				p_inst.position = Vector3(cx, terrain_height(cx, cz) - 0.55, cz)
				p_inst.scale = Vector3(0.72, 0.58, 0.72)
				p_inst.rotation_degrees = Vector3(0.0, rng.randf_range(0.0, 360.0), 0.0)
				add_child(p_inst)
				for i in range(2):
					var a := rng.randf_range(0.0, TAU)
					var gx := cx + cos(a) * 1.65
					var gz := cz + sin(a) * 1.65
					pine_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.65, 0.85)), Vector3(gx, terrain_height(gx, gz) - 0.14, gz)))

			"golden_wheatfield":
				# Dense swaying golden wheat inside this hex + 2 rustic oak split-rail fences along edge!
				for i in range(54):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.95 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.15: continue
					var sc := rng.randf_range(0.95, 1.38)
					wheat_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.9, 1.15), sc)), Vector3(gx, gy - 0.03, gz)))
				for f_ang in [0.52, 2.62]:
					var fx := cx + cos(f_ang) * 1.95
					var fz := cz + sin(f_ang) * 1.95
					fence_xf.append(Transform3D(Basis(Vector3.UP, f_ang + PI * 0.5), Vector3(fx, terrain_height(fx, fz) - 0.05, fz)))

			"clear_pond_lilypad":
				# Floating emerald lily pads on WATER_Y + shoreline reeds/cattails + mossy rock!
				for i in range(7):
					var a := rng.randf_range(0.0, TAU)
					var rad := rng.randf_range(0.15, 1.15)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					if terrain_height(gx, gz) < WATER_Y - 0.08:
						lily_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.25)), Vector3(gx, WATER_Y + 0.015, gz)))
				for i in range(10):
					var a := (float(i) / 10.0) * TAU + rng.randf_range(-0.2, 0.2)
					var rad := rng.randf_range(1.45, 2.05)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.25)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))
				var ba := rng.randf_range(0.0, TAU)
				var bx := cx + cos(ba) * 1.75
				var bz := cz + sin(ba) * 1.75
				var bsc := 0.95 / maxf(b_max, 0.001)
				var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
				boulder_xf.append(Transform3D(b_bas, Vector3(bx, terrain_height(bx, bz) - 0.22, bz) + b_bas * b_off))

			"swamp_marsh":
				# Murky marsh puddle + 1 gnarled swamp oak + 1 fallen dead tree snag + dense cattails + ferns!
				var sa := rng.randf_range(0.0, TAU)
				var sx := cx + cos(sa) * 0.95
				var sz := cz + sin(sa) * 0.95
				var tilt := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.14, 0.14))
				swamp_oak_xf.append(Transform3D(tilt.scaled(Vector3.ONE * rng.randf_range(0.68, 0.88)), Vector3(sx, terrain_height(sx, sz) - 0.15, sz)))
				# Fallen dead tree trunk
				var lx := cx - cos(sa) * 0.75
				var lz := cz - sin(sa) * 0.75
				var lsc := 2.1 / maxf(l_max, 0.001)
				var l_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * lsc)
				log_xf.append(Transform3D(l_bas, Vector3(lx, terrain_height(lx, lz) - 0.12, lz) + l_bas * l_off))
				for i in range(14):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.95 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.9, 1.35)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))
				for i in range(3):
					var a := rng.randf_range(0.0, TAU)
					var gx := cx + cos(a) * rng.randf_range(0.6, 1.8)
					var gz := cz + sin(a) * rng.randf_range(0.6, 1.8)
					var fsc := rng.randf_range(0.85, 1.2) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(gx, terrain_height(gx, gz) - 0.04, gz) + f_bas * f_off))

			"lush_jungle":
				# Dense deep-emerald tropical canopy trees + oversized PolyHaven ferns!
				for i in range(3):
					var a := (float(i) / 3.0) * TAU + rng.randf_range(-0.35, 0.35)
					var rad := rng.randf_range(0.55, 1.25)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var sc := rng.randf_range(0.85, 1.15)
					jungle_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.95, 1.15), sc)), Vector3(gx, terrain_height(gx, gz) - 0.16, gz)))
				for i in range(5):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.85 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var fsc := rng.randf_range(1.45, 2.05) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(gx, terrain_height(gx, gz) - 0.05, gz) + f_bas * f_off))

			"nordic_pine_forest":
				for i in range(3):
					var a := (float(i) / 3.0) * TAU + rng.randf_range(-0.3, 0.3)
					var rad := rng.randf_range(0.55, 1.35)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					pine_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.82, 1.10)), Vector3(gx, terrain_height(gx, gz) - 0.14, gz)))
				for i in range(2):
					var a := rng.randf_range(0.0, TAU)
					var gx := cx + cos(a) * 1.4
					var gz := cz + sin(a) * 1.4
					var fsc := rng.randf_range(0.75, 1.05) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(gx, terrain_height(gx, gz) - 0.04, gz) + f_bas * f_off))

			"silver_birch_grove":
				for i in range(3):
					var a := (float(i) / 3.0) * TAU + rng.randf_range(-0.3, 0.3)
					var rad := rng.randf_range(0.50, 1.30)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					birch_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.80, 1.05)), Vector3(gx, terrain_height(gx, gz) - 0.12, gz)))
				for i in range(18):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.9 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.3)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz))
					if i < 5:
						flower_xf.append(xf)
					else:
						grass_xf.append(xf)

			"oak_woodland":
				for i in range(2):
					var a := float(i) * PI + rng.randf_range(-0.5, 0.5)
					var gx := cx + cos(a) * 0.85
					var gz := cz + sin(a) * 0.85
					oak_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.82, 1.04)), Vector3(gx, terrain_height(gx, gz) - 0.12, gz)))
				for i in range(16):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.9 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.35)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz)))

			"wildflower_meadow":
				# Lush sunlit breathing-room meadow + rich white/gold wildflowers!
				for i in range(42):
					var a := rng.randf_range(0.0, TAU)
					var rad := 2.05 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.18: continue
					var sc := rng.randf_range(0.85, 1.42)
					var xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.85, 1.2), sc)), Vector3(gx, gy - 0.03, gz))
					if i < 14:
						flower_xf.append(xf)
					else:
						grass_xf.append(xf)

			"rocky_quarry_boulders":
				for i in range(3):
					var a := (float(i) / 3.0) * TAU + rng.randf_range(-0.4, 0.4)
					var rad := rng.randf_range(0.35, 1.25)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var ext := rng.randf_range(1.15, 2.05)
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
					boulder_xf.append(Transform3D(b_bas, Vector3(gx, terrain_height(gx, gz) - ext * 0.24, gz) + b_bas * b_off))
				barrel_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * 0.85), Vector3(cx + 1.2, terrain_height(cx + 1.2, cz + 0.8) - 0.02, cz + 0.8)))

			"timber_camp_clearing":
				# Felled PolyHaven logs + stacked oak barrels + split-rail fence!
				for i in range(2):
					var a := float(i) * 1.8 + 0.4
					var lx := cx + cos(a) * 0.85
					var lz := cz + sin(a) * 0.85
					var lsc := 2.2 / maxf(l_max, 0.001)
					var l_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * lsc)
					log_xf.append(Transform3D(l_bas, Vector3(lx, terrain_height(lx, lz) - 0.10, lz) + l_bas * l_off))
				for i in range(2):
					var bx := cx - 0.9 + float(i) * 0.65
					var bz := cz + 0.8
					barrel_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * 0.86), Vector3(bx, terrain_height(bx, bz) - 0.02, bz)))
				for i in range(20):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.95 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.8, 1.25)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz)))

			"reed_wetland":
				for i in range(18):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.95 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.9, 1.35)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))
				for i in range(14):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.95 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.9, 1.3)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz)))

			"sandy_shore_cove", "river_valley":
				var a := rng.randf_range(0.0, TAU)
				var gx := cx + cos(a) * 1.45
				var gz := cz + sin(a) * 1.45
				if terrain_height(gx, gz) > WATER_Y - 0.05:
					var ext := rng.randf_range(0.85, 1.40)
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
					boulder_xf.append(Transform3D(b_bas, Vector3(gx, terrain_height(gx, gz) - ext * 0.24, gz) + b_bas * b_off))

	_create_multimesh(oak_info["mesh"], oak_xf, true)
	_create_multimesh(swamp_oak_info["mesh"], swamp_oak_xf, true)
	_create_multimesh(birch_info["mesh"], birch_xf, true)
	_create_multimesh(pine_info["mesh"], pine_xf, true)
	_create_multimesh(jungle_info["mesh"], jungle_xf, true)
	_create_multimesh(boulder_info["mesh"], boulder_xf, false)
	_create_multimesh(fern_info["mesh"], fern_xf, false)
	_create_multimesh(log_info["mesh"], log_xf, false)
	_create_multimesh(fence_info["mesh"], fence_xf, false)
	_create_multimesh(barrel_info["mesh"], barrel_xf, false)
	_create_multimesh(grass_mesh, grass_xf, false)
	_create_multimesh(flower_mesh, flower_xf, false)
	_create_multimesh(wheat_mesh, wheat_xf, false)
	_create_multimesh(reed_mesh, reed_xf, false)
	_create_multimesh(lily_mesh, lily_xf, false)


# ---------------------------------------------------------------------------
# 20-Second Deterministic Flyover Camera Spline (600 frames @ 30 FPS)
# ---------------------------------------------------------------------------
func _update_clip_camera(frame_idx: int) -> void:
	var u := clampf(float(frame_idx) / float(CLIP_TOTAL_FRAMES - 1), 0.0, 1.0)
	var pos: Vector3
	var look: Vector3
	var c_lodge := _hex_center_xz(5, 5)
	if u < 0.30:
		var t := _smoothstep_f(0.0, 0.30, u)
		pos = Vector3(-19.5, 11.5, 22.5).lerp(Vector3(c_lodge.x + 8.6, 7.8, c_lodge.y + 11.8), t)
		look = Vector3(-10.0, 0.4, 8.0).lerp(Vector3(c_lodge.x, 1.1, c_lodge.y + 1.5), t)
		cam.fov = lerpf(38.0, 35.0, t)
	elif u < 0.65:
		var t := _smoothstep_f(0.30, 0.65, u)
		pos = Vector3(c_lodge.x + 8.6, 7.8, c_lodge.y + 11.8).lerp(Vector3(-4.0, 23.0, 30.0), t)
		look = Vector3(c_lodge.x, 1.1, c_lodge.y + 1.5).lerp(Vector3(1.0, 0.5, 0.0), t)
		cam.fov = 35.0
	else:
		var t := _smoothstep_f(0.65, 1.0, u)
		pos = Vector3(-4.0, 23.0, 30.0).lerp(Vector3(-22.0, 33.0, 42.0), t)
		look = Vector3(1.0, 0.5, 0.0).lerp(Vector3(1.0, 1.6, -1.2), t)
		cam.fov = lerpf(35.0, 36.0, t)

	var hex_alpha := _smoothstep_f(0.72, 0.84, u) * 0.42
	_set_hex_grid(hex_alpha)
	cam.position = pos
	cam.look_at(look, Vector3.UP)


# ---------------------------------------------------------------------------
# Frame Loop
# ---------------------------------------------------------------------------
func _process(_delta: float) -> void:
	if shot_mode == "clip":
		_update_clip_camera(_clip_frame)
		_clip_frame += 1
		return

	if not auto_quit or _shot_idx >= _shots_queue.size():
		return

	var now := Time.get_ticks_usec()
	var dt_ms := float(now - _last_usec) / 1000.0
	_last_usec = now
	_frame_counter += 1

	if _phase == 0:
		if _frame_counter >= WARMUP_FRAMES:
			_phase = 1
			_frame_counter = 0
			_frame_times_ms.clear()
	else:
		_frame_times_ms.append(dt_ms)
		if _frame_counter >= SAMPLE_FRAMES:
			var spec := _shots_queue[_shot_idx]
			_record_and_save_shot(spec)
			_shot_idx += 1
			if _shot_idx < _shots_queue.size():
				_apply_shot_preset(_shots_queue[_shot_idx])
				_phase = 0
				_frame_counter = 0
			else:
				_write_telemetry()
				get_tree().quit(0)


func _record_and_save_shot(spec: Dictionary) -> void:
	var sorted: Array[float] = _frame_times_ms.duplicate()
	sorted.sort()
	var n: int = sorted.size()
	var med_ms: float = sorted[n / 2] if n > 0 else 16.6
	var p95_ms: float = sorted[mini(n - 1, int(float(n) * 0.95))] if n > 0 else 16.6
	var med_fps: float = 1000.0 / maxf(med_ms, 0.001)

	var draw_calls := int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	var primitives := int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
	var vram_mb := float(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)) / (1024.0 * 1024.0)

	var fname: String = spec["file"]
	var out_path := out_dir.path_join(fname)
	var img := get_viewport().get_texture().get_image()
	img.save_png(out_path)

	_telemetry["shots"][spec["key"]] = {
		"file": out_path,
		"preset": spec["preset"],
		"hex_overlay": spec["hex"],
		"median_fps": snappedf(med_fps, 0.1),
		"median_ms": snappedf(med_ms, 0.01),
		"p95_ms": snappedf(p95_ms, 0.01),
		"draw_calls": draw_calls,
		"primitives": primitives,
		"vram_mb": snappedf(vram_mb, 0.1),
	}
	print("[CAPTURE] %s -> %s | FPS=%.1f (med=%.2fms p95=%.2fms) DC=%d Prim=%d VRAM=%.1fMB" % [
		spec["key"], fname, med_fps, med_ms, p95_ms, draw_calls, primitives, vram_mb
	])


func _write_telemetry() -> void:
	var tpath := out_dir.path_join("telemetry_hex12x12_varA.json")
	var f := FileAccess.open(tpath, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(_telemetry, "  "))
		f.close()
