extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

# GPU MultiMeshInstance3D batching of all 25 Living Miniature Worlds (0 human structures!):
# - Exact AABB height normalization (_glb_norm_scale) for true 1-Hex = 1-Kleine-Welt scale
# - Pillar 4: Dense overlapping forest canopy clouds (28-32 varied-scale 0.62-1.05m trees!)
# - Pillar 4: 5 curved, terraced vineyard rows on WineHills (ZERO dot-grids!)
# - Pillar 4: Feathered organic Golden Wheat & Wildflower Meadows (avoiding the flowing river!)
# - Photogrammetry Gold Ore, Granite/Coastal Rocks, Glacier Spires, Palms & Reeds
# - Pillar 5: Soaring Alpine Birds above the 3 peaks & Cute White Ducks on the Crystal Pond!

const WATER_Y := 0.00

var foliage_materials: Array[ShaderMaterial] = []
var wheat_material: ShaderMaterial

var _tex_cache: Dictionary = {}
var _mat_cache: Dictionary = {}
var _glb_parts_cache: Dictionary = {}
var _batches: Dictionary = {}

var _bird_orbits: Array[Dictionary] = []
var _duck_orbits: Array[Dictionary] = []


func build(parent: Node3D, loader: BlueprintLoader) -> void:
	_build_materials()
	_populate_all_tiles(loader)
	_flush_multimeshes(parent)
	_spawn_living_wildlife(parent, loader)


func update(elapsed_time: float) -> void:
	for b in _bird_orbits:
		var node: Node3D = b["node"]
		var ang: float = b["phase"] + elapsed_time * b["speed"]
		var rx: float = b["rx"]
		var rz: float = b["rz"]
		var center: Vector3 = b["center"]
		var x := center.x + cos(ang) * rx
		var z := center.z + sin(ang) * rz
		var y := center.y + sin(ang * 2.0 + b["phase"]) * 0.25
		var vx := -sin(ang) * rx
		var vz := cos(ang) * rz
		node.position = Vector3(x, y, z)
		node.rotation = Vector3(0.0, atan2(vx, vz), 0.24)

	for d in _duck_orbits:
		var node: Node3D = d["node"]
		var ang: float = d["phase"] + elapsed_time * d["speed"]
		var r: float = d["radius"]
		var center: Vector3 = d["center"]
		var x := center.x + cos(ang) * r
		var z := center.z + sin(ang * 1.4) * r * 0.72
		var vx := -sin(ang) * r
		var vz := cos(ang * 1.4) * 1.4 * r * 0.72
		var bob := sin(elapsed_time * 2.6 + d["phase"]) * 0.012
		node.position = Vector3(x, WATER_Y + 0.025 + bob, z)
		node.rotation = Vector3(0.0, atan2(vx, vz), 0.0)


func cleanup() -> void:
	_tex_cache.clear()
	_mat_cache.clear()
	_glb_parts_cache.clear()
	_batches.clear()
	foliage_materials.clear()
	_bird_orbits.clear()
	_duck_orbits.clear()
	wheat_material = null


func _load_tex(res_path: String) -> ImageTexture:
	if _tex_cache.has(res_path):
		return _tex_cache[res_path]
	var abs_path := ProjectSettings.globalize_path(res_path)
	var img := Image.new()
	if img.load(abs_path) != OK:
		return null
	if img.get_width() > 256:
		img.generate_mipmaps()
	var tex := ImageTexture.create_from_image(img)
	_tex_cache[res_path] = tex
	return tex


func _make_foliage_mat(leaf_tex_path: String, deep: Color, mid: Color, top: Color, rim: Color) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_foliage.gdshader")
	mat.set_shader_parameter("leaf_tex", _load_tex(leaf_tex_path))
	mat.set_shader_parameter("tint_deep", Vector3(deep.r, deep.g, deep.b))
	mat.set_shader_parameter("tint_mid", Vector3(mid.r, mid.g, mid.b))
	mat.set_shader_parameter("tint_top", Vector3(top.r, top.g, top.b))
	mat.set_shader_parameter("rim_color", Vector3(rim.r, rim.g, rim.b))
	foliage_materials.append(mat)
	return mat


func _make_bark_mat(bark_path: String, tint: Color) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_bark.gdshader")
	mat.set_shader_parameter("bark_tex", _load_tex(bark_path))
	mat.set_shader_parameter("tint_color", Vector3(tint.r, tint.g, tint.b))
	return mat


func _make_prop_mat(base_c: Color, top_c: Color, rough: float = 0.62, metal: float = 0.0, emit: float = 0.0, wind: float = 0.0) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_prop.gdshader")
	mat.set_shader_parameter("base_tint", Vector3(base_c.r, base_c.g, base_c.b))
	mat.set_shader_parameter("top_tint", Vector3(top_c.r, top_c.g, top_c.b))
	mat.set_shader_parameter("roughness_val", rough)
	mat.set_shader_parameter("metallic_val", metal)
	mat.set_shader_parameter("emission_strength", emit)
	mat.set_shader_parameter("wind_amp", wind)
	return mat


func _build_materials() -> void:
	_mat_cache["oak_leaf"] = _make_foliage_mat(
		"res://assets/textures/painterly/leaf_cluster_oak.png",
		Color(0.03, 0.16, 0.07), Color(0.11, 0.38, 0.11), Color(0.36, 0.58, 0.14), Color(0.96, 0.84, 0.36)
	)
	_mat_cache["birch_leaf"] = _make_foliage_mat(
		"res://assets/textures/painterly/leaf_cluster_birch.png",
		Color(0.42, 0.15, 0.04), Color(0.84, 0.44, 0.07), Color(0.98, 0.78, 0.18), Color(1.00, 0.90, 0.48)
	)
	_mat_cache["pine_leaf"] = _make_foliage_mat(
		"res://assets/textures/painterly/leaf_cluster_pine.png",
		Color(0.02, 0.11, 0.09), Color(0.06, 0.24, 0.14), Color(0.17, 0.38, 0.18), Color(0.76, 0.86, 0.55)
	)
	_mat_cache["jungle_leaf"] = _make_foliage_mat(
		"res://assets/textures/painterly/leaf_cluster_oak.png",
		Color(0.02, 0.18, 0.11), Color(0.07, 0.42, 0.18), Color(0.28, 0.66, 0.24), Color(0.88, 0.94, 0.42)
	)
	_mat_cache["swamp_leaf"] = _make_foliage_mat(
		"res://assets/textures/painterly/leaf_cluster_oak.png",
		Color(0.05, 0.15, 0.12), Color(0.14, 0.28, 0.17), Color(0.28, 0.42, 0.22), Color(0.68, 0.80, 0.58)
	)
	_mat_cache["bark_oak"] = _make_bark_mat("res://assets/textures/painterly/bark_stylized.png", Color(0.42, 0.28, 0.18))
	_mat_cache["bark_birch"] = _make_bark_mat("res://assets/textures/painterly/bark_birch_stylized.png", Color(0.84, 0.80, 0.74))
	_mat_cache["bark_pine"] = _make_bark_mat("res://assets/textures/painterly/bark_stylized.png", Color(0.32, 0.22, 0.15))

	wheat_material = ShaderMaterial.new()
	wheat_material.shader = load("res://shaders/leckerbissen_wheat.gdshader")
	_mat_cache["wheat"] = wheat_material

	_mat_cache["vine_green"] = _make_prop_mat(Color(0.08, 0.28, 0.08), Color(0.26, 0.54, 0.15), 0.72, 0.0, 0.0, 0.015)
	_mat_cache["vine_burgundy"] = _make_prop_mat(Color(0.22, 0.12, 0.16), Color(0.50, 0.12, 0.28), 0.56, 0.0, 0.0, 0.015)
	_mat_cache["flower_warm"] = _make_prop_mat(Color(0.18, 0.46, 0.14), Color(0.98, 0.80, 0.20), 0.62, 0.0, 0.0, 0.02)
	_mat_cache["flower_pink"] = _make_prop_mat(Color(0.16, 0.44, 0.15), Color(0.92, 0.36, 0.66), 0.62, 0.0, 0.0, 0.02)
	_mat_cache["gold_crystal"] = _make_prop_mat(Color(0.86, 0.62, 0.12), Color(1.00, 0.86, 0.28), 0.20, 0.92, 0.35, 0.0)
	_mat_cache["ice_spire"] = _make_prop_mat(Color(0.56, 0.78, 0.94), Color(0.94, 0.98, 1.00), 0.16, 0.05, 0.08, 0.0)
	_mat_cache["lilypad"] = _make_prop_mat(Color(0.10, 0.38, 0.14), Color(0.32, 0.62, 0.22), 0.55, 0.0, 0.0, 0.01)
	_mat_cache["reed"] = _make_prop_mat(Color(0.18, 0.34, 0.12), Color(0.46, 0.34, 0.16), 0.78, 0.0, 0.0, 0.03)
	_mat_cache["fern"] = _make_prop_mat(Color(0.06, 0.26, 0.10), Color(0.24, 0.54, 0.18), 0.68, 0.0, 0.0, 0.02)


func _glb_norm_scale(glb_file: String, target_height_m: float) -> float:
	var parts := _extract_glb_parts(glb_file)
	if parts.is_empty():
		return 1.0
	return target_height_m / maxf(float(parts[0]["total_h"]), 0.05)


func _queue_prop(batch_key: String, glb_file: String, xform: Transform3D, mat_map: Dictionary = {}) -> void:
	if not _batches.has(batch_key):
		_batches[batch_key] = {
			"glb": glb_file,
			"mat_map": mat_map,
			"transforms": [] as Array[Transform3D],
		}
	_batches[batch_key]["transforms"].append(xform)


func _make_xform(pos: Vector3, yaw: float, scale_v: Vector3, tilt_x: float = 0.0, tilt_z: float = 0.0) -> Transform3D:
	var b := Basis.from_euler(Vector3(tilt_x, yaw, tilt_z)).scaled(scale_v)
	return Transform3D(b, pos)


func _populate_all_tiles(loader: BlueprintLoader) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = loader.seed_value + 11502

	for tile in loader.tiles:
		var biome: String = tile["biome"]
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])
		var q := int(tile["q"])
		var r := int(tile["r"])

		match biome:
			"oakForest":
				_populate_overlapping_forest(rng, loader, cx, cz, "oak", 32, 0.68, 1.12, true)
			"birchForest":
				_populate_overlapping_forest(rng, loader, cx, cz, "birch", 32, 0.68, 1.08, true)
			"pineTaiga":
				if q == 3 and r == 0:
					_populate_alpine_pine_foothills(rng, loader, cx, cz)
				else:
					_populate_overlapping_forest(rng, loader, cx, cz, "pine", 32, 0.70, 1.15, false)
			"tropicalJungle":
				_populate_tropical_jungle(rng, loader, cx, cz)
			"wineHills":
				_populate_curved_vineyard_terraces(rng, loader, cx, cz)
			"goldenWheat":
				_populate_feathered_wheat(rng, loader, cx, cz)
			"wildflowerMeadow":
				_populate_feathered_meadow(rng, loader, cx, cz)
			"goldHill":
				_populate_gold_hill(rng, loader, cx, cz)
			"rockyMesa":
				_populate_rocky_mesa(rng, loader, cx, cz)
			"snowGlacier":
				_populate_snow_glacier(rng, loader, cx, cz)
			"alpineMountain":
				_populate_alpine_mountain_accents(rng, loader, cx, cz)
			"crystalPond":
				_populate_crystal_pond(rng, loader, cx, cz)
			"mistySwamp":
				_populate_misty_swamp(rng, loader, cx, cz)
			"desertDunes":
				_populate_desert_dunes(rng, loader, cx, cz)
			"desertOasis":
				_populate_desert_oasis(rng, loader, cx, cz)
			"coastalCove":
				_populate_coastal_cove(rng, loader, cx, cz)


# --- Pillar 4: Dense Overlapping Forest Canopy Clouds (28-32 varied-scale 0.68-1.12m trees!) ---
func _populate_overlapping_forest(
	rng: RandomNumberGenerator,
	loader: BlueprintLoader,
	cx: float,
	cz: float,
	kind: String,
	count: int,
	min_h: float,
	max_h: float,
	add_understory: bool
) -> void:
	var s_oak_a := _glb_norm_scale("tree_stylized_oak_a.glb", 1.0)
	var s_oak_b := _glb_norm_scale("tree_stylized_oak_b.glb", 1.0)
	var s_birch := _glb_norm_scale("tree_stylized_birch.glb", 1.0)
	var s_pine := _glb_norm_scale("tree_stylized_pine.glb", 1.0)
	var s_fern := _glb_norm_scale("fern_stylized.glb", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 12):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		var max_r := 2.38 + 0.30 * sin(ang * 3.0 + cx) + 0.18 * cos(ang * 5.0 - cz)
		var rad := sqrt(rng.randf()) * max_r
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.86:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		# Tight organic spacing (0.46m) so miniature canopies OVERLAP into continuous woodland clouds!
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.46:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))

		var core_t := 1.0 - clampf(rad / 2.60, 0.0, 1.0)
		var target_h := rng.randf_range(min_h, max_h) * lerpf(0.84, 1.12, core_t)
		var yaw := rng.randf_range(0.0, TAU)

		if kind == "oak":
			var is_a := (placed.size() % 2 == 0)
			var glb := "tree_stylized_oak_a.glb" if is_a else "tree_stylized_oak_b.glb"
			var sc := target_h * (s_oak_a if is_a else s_oak_b)
			_queue_prop("oak_%d" % (placed.size() % 2), glb, _make_xform(Vector3(px, py - 0.03, pz), yaw, Vector3(sc, sc * rng.randf_range(0.92, 1.10), sc)), {"leaf": _mat_cache["oak_leaf"], "bark": _mat_cache["bark_oak"]})
		elif kind == "birch":
			var sc := target_h * s_birch
			_queue_prop("birch", "tree_stylized_birch.glb", _make_xform(Vector3(px, py - 0.03, pz), yaw, Vector3(sc, sc * rng.randf_range(0.94, 1.12), sc)), {"leaf": _mat_cache["birch_leaf"], "bark": _mat_cache["bark_birch"]})
		elif kind == "pine":
			var sc := target_h * s_pine
			_queue_prop("pine", "tree_stylized_pine.glb", _make_xform(Vector3(px, py - 0.04, pz), yaw, Vector3(sc, sc * rng.randf_range(0.94, 1.14), sc)), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})

	if add_understory:
		for _f in range(14):
			var ang := rng.randf_range(0.0, TAU)
			var rad := rng.randf_range(0.35, 2.25)
			var px := cx + cos(ang) * rad
			var pz := cz + sin(ang) * rad
			if loader.distance_to_river(px, pz) < 0.72:
				continue
			var py := loader.terrain_height(px, pz)
			if py < 0.14:
				continue
			var sc := rng.randf_range(0.14, 0.22) * s_fern
			_queue_prop("fern", "fern_stylized.glb", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"*": _mat_cache["fern"]})


func _populate_alpine_pine_foothills(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_pine := _glb_norm_scale("tree_stylized_pine.glb", 1.0)
	var placed: Array[Vector2] = []
	for _i in range(260):
		if placed.size() >= 26:
			break
		var ang := rng.randf_range(-0.35, PI + 0.35)
		var rad := rng.randf_range(0.95, 2.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.18 or py > 1.95:
			continue
		var ok := true
		for p in placed:
			if p.distance_to(Vector2(px, pz)) < 0.44:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))
		var sc := rng.randf_range(0.65, 1.02) * s_pine
		_queue_prop("pine", "tree_stylized_pine.glb", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})


func _populate_tropical_jungle(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_oak_a := _glb_norm_scale("tree_stylized_oak_a.glb", 1.0)
	var s_palm := _glb_norm_scale("palm_tropical.glb", 1.0)
	var s_fern := _glb_norm_scale("fern_stylized.glb", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(280):
		if placed.size() >= 28:
			break
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * (2.38 + 0.28 * sin(ang * 3.0))
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var ok := true
		for p in placed:
			if p.distance_to(Vector2(px, pz)) < 0.48:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))
		if placed.size() % 4 == 0:
			var sc := rng.randf_range(0.85, 1.22) * s_palm
			_queue_prop("palm", "palm_tropical.glb", _make_xform(Vector3(px, py - 0.03, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
		else:
			var sc := rng.randf_range(0.68, 1.08) * s_oak_a
			_queue_prop("jungle", "tree_stylized_oak_a.glb", _make_xform(Vector3(px, py - 0.03, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["jungle_leaf"], "bark": _mat_cache["bark_oak"]})

	for _f in range(18):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.3, 2.35)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.16, 0.26) * s_fern
		_queue_prop("fern", "fern_stylized.glb", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"*": _mat_cache["fern"]})


# --- Pillar 4: 5 Curved, Dense, Terraced Vineyard Rows (ZERO dot-grid!) ---
func _populate_curved_vineyard_terraces(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_vine := _glb_norm_scale("wild_grapevine.glb", 1.0)
	var s_boulder := _glb_norm_scale("boulder_stylized_a.glb", 1.0)

	var pivot := Vector2(cx + 0.55, cz - 2.35)
	var row_radii: Array[float] = [1.02, 1.56, 2.10, 2.64, 3.18]
	for ri in range(row_radii.size()):
		var r_arc := row_radii[ri]
		var steps := 12 + ri * 3
		for si in range(steps):
			var t := float(si) / float(steps - 1)
			var ang := lerpf(0.70, 2.44, t)
			var px := pivot.x + cos(ang) * r_arc + rng.randf_range(-0.05, 0.05)
			var pz := pivot.y + sin(ang) * r_arc + rng.randf_range(-0.05, 0.05)
			if Vector2(px - cx, pz - cz).length() > 2.42:
				continue
			var py := loader.terrain_height(px, pz)
			if py < 0.22:
				continue
			var tangent_yaw := ang + PI * 0.5
			var sc := rng.randf_range(0.30, 0.44) * s_vine
			var xf := _make_xform(Vector3(px, py - 0.02, pz), tangent_yaw, Vector3(sc * 1.25, sc, sc))
			var mat_key := "vine_burgundy" if ((si + ri) % 3 == 0) else "vine_green"
			_queue_prop(mat_key, "wild_grapevine.glb", xf, {"*": _mat_cache[mat_key]})

	for _r in range(4):
		var px := cx + rng.randf_range(-1.5, 1.5)
		var pz := cz - rng.randf_range(1.2, 2.0)
		var py := loader.terrain_height(px, pz)
		if py > 0.35:
			var sc := rng.randf_range(0.22, 0.34) * s_boulder
			_queue_prop("boulder_a", "boulder_stylized_a.glb", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


# --- Pillar 4: Feathered, Organic Irregular Golden Wheat Field ---
func _populate_feathered_wheat(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_wheat := _glb_norm_scale("wheat_stalk_clump.glb", 1.0)
	for _i in range(340):
		var ang := rng.randf_range(0.0, TAU)
		var edge_r := 2.38 + 0.44 * sin(ang * 3.0 + 0.8) + 0.26 * cos(ang * 5.0 - 1.1)
		var u := pow(rng.randf(), 0.56)
		var rad := u * edge_r
		if u > 0.78 and rng.randf() > (1.0 - (u - 0.78) / 0.22) * 0.85:
			continue
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.76:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.44, 0.68) * lerpf(1.10, 0.76, u) * s_wheat
		_queue_prop("wheat_stalk", "wheat_stalk_clump.glb", _make_xform(Vector3(px, py - 0.02, pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.35, sc, sc * 1.35)), {"*": wheat_material})


# --- Pillar 4: Feathered Wildflower Meadow ---
func _populate_feathered_meadow(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_fa := _glb_norm_scale("wildflower_clump_a.glb", 1.0)
	var s_fb := _glb_norm_scale("wildflower_clump_b.glb", 1.0)
	for i in range(110):
		var ang := rng.randf_range(0.0, TAU)
		var edge_r := 2.35 + 0.45 * sin(ang * 2.0 + cx) + 0.25 * cos(ang * 4.0 - cz)
		var rad := sqrt(rng.randf()) * edge_r
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.80:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.15:
			continue
		var target_h := rng.randf_range(0.16, 0.28)
		if i % 2 == 0:
			_queue_prop("flower_warm", "wildflower_clump_a.glb", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (target_h * s_fa)), {"*": _mat_cache["flower_warm"]})
		else:
			_queue_prop("flower_pink", "wildflower_clump_b.glb", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (target_h * s_fb)), {"*": _mat_cache["flower_pink"]})


func _populate_gold_hill(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_gold_out := _glb_norm_scale("resource_gold_outcrop.glb", 1.0)
	var s_gold_cry := _glb_norm_scale("gold_crystal_rock.glb", 1.0)
	var s_boulder := _glb_norm_scale("namaqualand_boulder_02.glb", 1.0)

	for i in range(7):
		var ang := (float(i) / 7.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := 0.22 if i == 0 else rng.randf_range(0.75, 1.70)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		var th := rng.randf_range(0.55, 0.78) if i == 0 else rng.randf_range(0.36, 0.56)
		_queue_prop("gold_outcrop", "resource_gold_outcrop.glb", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (th * s_gold_out)))
		_queue_prop("gold_crystal", "gold_crystal_rock.glb", _make_xform(Vector3(px + 0.16, py - 0.03, pz - 0.10), rng.randf_range(0.0, TAU), Vector3.ONE * (th * 0.68 * s_gold_cry)), {"*": _mat_cache["gold_crystal"]})

	for _r in range(6):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.2, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.25:
			_queue_prop("namaqualand", "namaqualand_boulder_02.glb", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.46) * s_boulder)))


func _populate_rocky_mesa(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_b := _glb_norm_scale("namaqualand_boulder_02.glb", 1.0)
	var s_ba := _glb_norm_scale("boulder_stylized_a.glb", 1.0)
	for i in range(10):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.30, 1.95)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.22:
			continue
		if i % 2 == 0:
			_queue_prop("namaqualand", "namaqualand_boulder_02.glb", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.38, 0.66) * s_b)))
		else:
			_queue_prop("boulder_a", "boulder_stylized_a.glb", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.32, 0.56) * s_ba)))


func _populate_snow_glacier(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_ice := _glb_norm_scale("glacier_ice_spire.glb", 1.0)
	for _i in range(9):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.85, 2.15)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.35:
			continue
		_queue_prop("glacier_spire", "glacier_ice_spire.glb", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.55, 0.95) * s_ice)), {"*": _mat_cache["ice_spire"]})


func _populate_alpine_mountain_accents(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_bm := _glb_norm_scale("boulder_mossy_lod.glb", 1.0)
	for _i in range(8):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.65, 2.60)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.65:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.25 or py > 1.85:
			continue
		_queue_prop("boulder_mossy", "boulder_mossy_lod.glb", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.48) * s_bm)))


func _populate_crystal_pond(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_lily := _glb_norm_scale("lilypad_lotus.glb", 1.0)
	var s_reed := _glb_norm_scale("cattail_reed.glb", 1.0)

	for _i in range(12):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.55, 1.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.terrain_height(px, pz) > -0.05:
			continue
		_queue_prop("lilypad", "lilypad_lotus.glb", _make_xform(Vector3(px, WATER_Y + 0.015, pz), rng.randf_range(0.0, TAU), Vector3.ONE * rng.randf_range(0.18, 0.28)), {"*": _mat_cache["lilypad"]})

	for _r in range(18):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.85, 2.42)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.72:
			continue
		var py := loader.terrain_height(px, pz)
		if py < -0.04 or py > 0.55:
			continue
		_queue_prop("reed", "cattail_reed.glb", _make_xform(Vector3(px, py - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.30, 0.48) * s_reed)), {"*": _mat_cache["reed"]})


func _populate_misty_swamp(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_birch := _glb_norm_scale("tree_stylized_birch.glb", 1.0)
	var s_reed := _glb_norm_scale("cattail_reed.glb", 1.0)

	for _w in range(10):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.45, 2.15)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.04:
			continue
		var sc := rng.randf_range(0.58, 0.92) * s_birch
		_queue_prop("swamp_willow", "tree_stylized_birch.glb", _make_xform(Vector3(px, py - 0.03, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["swamp_leaf"], "bark": _mat_cache["bark_oak"]})

	for _r in range(24):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.3, 2.2)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < -0.08:
			continue
		_queue_prop("reed", "cattail_reed.glb", _make_xform(Vector3(px, maxf(py, WATER_Y) - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.46) * s_reed)), {"*": _mat_cache["reed"]})


func _populate_desert_dunes(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_b := _glb_norm_scale("namaqualand_boulder_02.glb", 1.0)
	for _i in range(5):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.6, 2.1)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.20:
			continue
		_queue_prop("namaqualand", "namaqualand_boulder_02.glb", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.26, 0.44) * s_b)))


func _populate_desert_oasis(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_palm := _glb_norm_scale("palm_tropical.glb", 1.0)
	for i in range(11):
		var ang := (float(i) / 11.0) * TAU + rng.randf_range(-0.2, 0.2)
		var rad := rng.randf_range(1.25, 1.92)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.05:
			continue
		_queue_prop("palm", "palm_tropical.glb", _make_xform(Vector3(px, py - 0.03, pz), ang + PI, Vector3.ONE * (rng.randf_range(0.78, 1.15) * s_palm)))


func _populate_coastal_cove(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_palm := _glb_norm_scale("palm_tropical.glb", 1.0)
	var s_b := _glb_norm_scale("namaqualand_boulder_02.glb", 1.0)

	for _p in range(6):
		var ang := rng.randf_range(-PI * 0.85, -PI * 0.15)
		var rad := rng.randf_range(1.45, 2.35)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.95:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		_queue_prop("palm", "palm_tropical.glb", _make_xform(Vector3(px, py - 0.03, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.72, 1.05) * s_palm)))

	for _i in range(5):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.5, 2.4)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < -0.15 or py > 0.65:
			continue
		_queue_prop("namaqualand", "namaqualand_boulder_02.glb", _make_xform(Vector3(px, py - 0.05, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.24, 0.42) * s_b)))


# ---------------------------------------------------------------------------
# GPU MultiMeshInstance3D Batching with Exact AABB Height Measurement
# ---------------------------------------------------------------------------
func _extract_glb_parts(glb_file: String) -> Array:
	if _glb_parts_cache.has(glb_file):
		return _glb_parts_cache[glb_file]
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var abs_path := ProjectSettings.globalize_path("res://assets/glb/" + glb_file)
	var parts: Array = []
	if gltf.append_from_file(abs_path, state) == OK:
		var root := gltf.generate_scene(state)
		_collect_meshes(root, Transform3D.IDENTITY, parts)
		var min_y := 9999.0
		var max_y := -9999.0
		for p in parts:
			var aabb: AABB = p["mesh"].get_aabb()
			var xf: Transform3D = p["local_xf"]
			for ci in range(8):
				var c := xf * aabb.get_endpoint(ci)
				min_y = minf(min_y, c.y)
				max_y = maxf(max_y, c.y)
		var total_h := maxf(max_y - min_y, 0.05)
		for p in parts:
			p["total_h"] = total_h
			p["min_y"] = min_y
		root.free()
	else:
		push_warning("[MiniatureWorldPropsLayer] Missing GLB: %s" % glb_file)
	_glb_parts_cache[glb_file] = parts
	return parts


func _collect_meshes(node: Node, parent_xf: Transform3D, out_parts: Array) -> void:
	var cur_xf := parent_xf
	if node is Node3D:
		cur_xf = parent_xf * (node as Node3D).transform
	if node is MeshInstance3D:
		var mi := node as MeshInstance3D
		if mi.mesh != null:
			out_parts.append({
				"mesh": mi.mesh,
				"name": mi.name.to_lower(),
				"local_xf": cur_xf,
			})
	for child in node.get_children():
		_collect_meshes(child, cur_xf, out_parts)


func _flush_multimeshes(parent: Node3D) -> void:
	var container := Node3D.new()
	container.name = "MiniatureWorldMultiMeshes"
	parent.add_child(container)

	for batch_key in _batches.keys():
		var batch: Dictionary = _batches[batch_key]
		var transforms: Array = batch["transforms"]
		if transforms.is_empty():
			continue
		var parts := _extract_glb_parts(batch["glb"])
		var mat_map: Dictionary = batch["mat_map"]

		for part_idx in range(parts.size()):
			var part: Dictionary = parts[part_idx]
			var mesh: Mesh = part["mesh"]
			var pname: String = part["name"]
			var local_xf: Transform3D = part["local_xf"]

			var mm := MultiMesh.new()
			mm.transform_format = MultiMesh.TRANSFORM_3D
			mm.mesh = mesh
			mm.instance_count = transforms.size()
			for i in range(transforms.size()):
				mm.set_instance_transform(i, transforms[i] * local_xf)

			var mmi := MultiMeshInstance3D.new()
			mmi.name = "MM_%s_%d" % [batch_key, part_idx]
			mmi.multimesh = mm

			if mat_map.has("*"):
				mmi.material_override = mat_map["*"]
			elif (pname.contains("leaf") or pname.contains("canopy") or pname.contains("crown") or pname.contains("foliage") or pname.contains("needle")) and mat_map.has("leaf"):
				mmi.material_override = mat_map["leaf"]
			elif (pname.contains("trunk") or pname.contains("bark") or pname.contains("stem") or pname.contains("wood")) and mat_map.has("bark"):
				mmi.material_override = mat_map["bark"]

			container.add_child(mmi)


# ---------------------------------------------------------------------------
# Pillar 5: Soaring Alpine Birds & Cute White Pond Ducks
# ---------------------------------------------------------------------------
func _load_wildlife_scene(glb_name: String) -> Node3D:
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var abs_path := ProjectSettings.globalize_path("res://assets/wildlife/" + glb_name)
	if gltf.append_from_file(abs_path, state) != OK:
		return null
	return gltf.generate_scene(state) as Node3D


func _spawn_living_wildlife(parent: Node3D, loader: BlueprintLoader) -> void:
	var container := Node3D.new()
	container.name = "LivingWildlife"
	parent.add_child(container)

	var peak_center := loader.hex_to_world(2, 0)
	for i in range(7):
		var bird := _load_wildlife_scene("animal_bird.glb")
		if bird == null:
			break
		bird.name = "AlpineBird_%d" % i
		bird.scale = Vector3.ONE * (0.38 + float(i % 3) * 0.07)
		container.add_child(bird)
		_bird_orbits.append({
			"node": bird,
			"center": Vector3(peak_center.x + (float(i % 3) - 1.0) * 3.8, 5.2 + float(i % 3) * 0.70, peak_center.y + 0.4),
			"rx": 2.6 + float(i % 4) * 0.75,
			"rz": 1.8 + float(i % 3) * 0.65,
			"speed": 0.42 + float(i % 3) * 0.11,
			"phase": float(i) * 1.15,
		})

	var pond_tile := loader.get_tile(2, 2)
	if not pond_tile.is_empty():
		var px := float(pond_tile["cx"])
		var pz := float(pond_tile["cz"])
		for i in range(4):
			var duck := _load_wildlife_scene("animal_duck.glb")
			if duck == null:
				break
			duck.name = "PondDuck_%d" % i
			duck.scale = Vector3.ONE * (0.36 + float(i % 2) * 0.06)
			container.add_child(duck)
			_duck_orbits.append({
				"node": duck,
				"center": Vector3(px + (float(i % 2) - 0.5) * 0.65, WATER_Y, pz + (float(i / 2) - 0.5) * 0.55),
				"radius": 0.40 + float(i) * 0.15,
				"speed": 0.36 + float(i % 2) * 0.12,
				"phase": float(i) * 1.6,
			})
