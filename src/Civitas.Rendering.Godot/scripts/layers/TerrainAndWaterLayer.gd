extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

# Loads the manifest-resolved organic-coastline + multi-river terrain GLB (5x5 or 12x12),
# builds the 950m opaque-pipeline Forward+ SSR ocean disc, adds foaming alpine waterfall cascades,
# spawns low swamp mist wisps, and supports clean F1/F2 material restoration.

const WATER_Y := 0.00

var terrain_mat: ShaderMaterial
var ocean_mat: ShaderMaterial
var _tex_cache: Dictionary = {}
var _swamp_water_nodes: Array[MeshInstance3D] = []
var _swamp_base_mat: StandardMaterial3D


func build(parent: Node3D, loader: BlueprintLoader) -> void:
	_build_terrain(parent, loader)
	_build_opaque_ssr_ocean(parent, loader)
	_build_alpine_waterfall_cascades(parent, loader)
	_build_swamp_water_and_mist(parent, loader)


func restore_leckerbissen_materials(loader: BlueprintLoader) -> void:
	if terrain_mat:
		terrain_mat.shader = load("res://shaders/leckerbissen_terrain.gdshader")
		_apply_base_terrain_params(loader)
	if ocean_mat:
		ocean_mat.shader = load("res://shaders/leckerbissen_ocean.gdshader")
		ocean_mat.set_shader_parameter("coast_sdf", _load_tex(loader.resolve_asset("terrain-coast-sdf", "res://assets/textures/coast_sdf.png")))
		ocean_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
		ocean_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))
	if _swamp_base_mat:
		for node in _swamp_water_nodes:
			if is_instance_valid(node):
				node.material_override = _swamp_base_mat


func cleanup() -> void:
	_tex_cache.clear()
	_swamp_water_nodes.clear()
	_swamp_base_mat = null
	terrain_mat = null
	ocean_mat = null


func _load_tex(res_path: String) -> ImageTexture:
	if _tex_cache.has(res_path):
		return _tex_cache[res_path]
	var abs_path := ProjectSettings.globalize_path(res_path)
	var img := Image.new()
	if img.load(abs_path) != OK:
		push_warning("[TerrainAndWaterLayer] Missing texture: %s" % res_path)
		return null
	if img.get_width() > 512:
		img.generate_mipmaps()
	var tex := ImageTexture.create_from_image(img)
	_tex_cache[res_path] = tex
	return tex


func _apply_base_terrain_params(loader: BlueprintLoader) -> void:
	terrain_mat.set_shader_parameter("splat_a", _load_tex(loader.resolve_asset("terrain-splat-a", "res://assets/textures/splat_a.png")))
	terrain_mat.set_shader_parameter("splat_b", _load_tex(loader.resolve_asset("terrain-splat-b", "res://assets/textures/splat_b.png")))
	terrain_mat.set_shader_parameter("coast_sdf", _load_tex(loader.resolve_asset("terrain-coast-sdf", "res://assets/textures/coast_sdf.png")))

	terrain_mat.set_shader_parameter("grass_albedo", _load_tex(loader.resolve_asset("texture-meadow-grass-diff", "res://assets/textures/meadow_grass/diff.jpg")))
	terrain_mat.set_shader_parameter("grass_normal", _load_tex(loader.resolve_asset("texture-meadow-grass-nor", "res://assets/textures/meadow_grass/nor_gl.jpg")))
	terrain_mat.set_shader_parameter("grass_rough", _load_tex(loader.resolve_asset("texture-meadow-grass-rough", "res://assets/textures/meadow_grass/rough.jpg")))

	terrain_mat.set_shader_parameter("forest_albedo", _load_tex(loader.resolve_asset("texture-forest-ground-04-diff", "res://assets/textures/forest_ground_04/diff.jpg")))
	terrain_mat.set_shader_parameter("forest_normal", _load_tex(loader.resolve_asset("texture-forest-ground-04-nor", "res://assets/textures/forest_ground_04/nor_gl.jpg")))
	terrain_mat.set_shader_parameter("forest_arm", _load_tex(loader.resolve_asset("texture-forest-ground-04-arm", "res://assets/textures/forest_ground_04/arm.jpg")))

	terrain_mat.set_shader_parameter("rock_albedo", _load_tex(loader.resolve_asset("texture-cliff-rock-diff", "res://assets/textures/cliff_rock/diff.jpg")))
	terrain_mat.set_shader_parameter("rock_normal", _load_tex(loader.resolve_asset("texture-cliff-rock-nor", "res://assets/textures/cliff_rock/nor_gl.jpg")))
	terrain_mat.set_shader_parameter("rock_rough", _load_tex(loader.resolve_asset("texture-cliff-rock-rough", "res://assets/textures/cliff_rock/rough.jpg")))

	terrain_mat.set_shader_parameter("pebble_albedo", _load_tex(loader.resolve_asset("texture-river-rocks-diff", "res://assets/textures/river_small_rocks/diff.jpg")))
	terrain_mat.set_shader_parameter("pebble_normal", _load_tex(loader.resolve_asset("texture-river-rocks-nor", "res://assets/textures/river_small_rocks/nor_gl.jpg")))
	terrain_mat.set_shader_parameter("pebble_arm", _load_tex(loader.resolve_asset("texture-river-rocks-arm", "res://assets/textures/river_small_rocks/arm.jpg")))

	terrain_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
	terrain_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))
	terrain_mat.set_shader_parameter("water_level", WATER_Y)
	terrain_mat.set_shader_parameter("hex_radius", loader.hex_radius)
	terrain_mat.set_shader_parameter("hex_offset", Vector2(loader.offset_x, loader.offset_z))
	terrain_mat.set_shader_parameter("board_size", Vector2(float(loader.width), float(loader.height)))
	terrain_mat.set_shader_parameter("hex_grid_alpha", 0.24)


func _build_terrain(parent: Node3D, loader: BlueprintLoader) -> void:
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var default_glb := "res://assets/glb/terrain_wegC_12x12.glb" if loader.width >= 10 else "res://assets/glb/terrain_leckerbissen_5x5.glb"
	var terrain_res := loader.resolve_asset("terrain-mesh", default_glb)
	var abs_path := ProjectSettings.globalize_path(terrain_res)
	if gltf.append_from_file(abs_path, state) != OK:
		push_error("[TerrainAndWaterLayer] Failed to load terrain GLB: %s" % abs_path)
		return
	var root_node := gltf.generate_scene(state)
	root_node.name = "TerrainContinentMesh"
	parent.add_child(root_node)

	terrain_mat = ShaderMaterial.new()
	terrain_mat.shader = load("res://shaders/leckerbissen_terrain.gdshader")
	_apply_base_terrain_params(loader)
	_apply_mat_recursive(root_node, terrain_mat)


func _apply_mat_recursive(node: Node, mat: Material) -> void:
	if node is MeshInstance3D:
		(node as MeshInstance3D).material_override = mat
	for child in node.get_children():
		_apply_mat_recursive(child, mat)


func _build_opaque_ssr_ocean(parent: Node3D, loader: BlueprintLoader) -> void:
	# 950 m seamless radial ocean disc with high vertex density across the entire 12x12 continent!
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var segs := 80
	var rings: Array[float] = [
		0.0, 3.0, 6.0, 9.0, 12.0, 16.0, 20.0, 24.0, 28.0, 32.0, 36.0, 40.0, 46.0,
		54.0, 68.0, 92.0, 130.0, 190.0, 270.0, 380.0, 520.0, 720.0, 950.0
	]
	var ring_verts: Array = []
	for r_val in rings:
		var rv: PackedVector3Array = PackedVector3Array()
		for s in range(segs):
			var ang := (float(s) / float(segs)) * TAU
			rv.append(Vector3(cos(ang) * r_val, 0.0, sin(ang) * r_val))
		ring_verts.append(rv)

	for ri in range(rings.size() - 1):
		var inner: PackedVector3Array = ring_verts[ri]
		var outer: PackedVector3Array = ring_verts[ri + 1]
		for s in range(segs):
			var sn := (s + 1) % segs
			var a := inner[s]
			var b := outer[s]
			var c := outer[sn]
			var d := inner[sn]
			st.set_normal(Vector3.UP)
			st.add_vertex(a)
			st.set_normal(Vector3.UP)
			st.add_vertex(b)
			st.set_normal(Vector3.UP)
			st.add_vertex(c)
			if ri > 0:
				st.set_normal(Vector3.UP)
				st.add_vertex(a)
				st.set_normal(Vector3.UP)
				st.add_vertex(c)
				st.set_normal(Vector3.UP)
				st.add_vertex(d)

	ocean_mat = ShaderMaterial.new()
	ocean_mat.shader = load("res://shaders/leckerbissen_ocean.gdshader")
	ocean_mat.set_shader_parameter("coast_sdf", _load_tex(loader.resolve_asset("terrain-coast-sdf", "res://assets/textures/coast_sdf.png")))
	ocean_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
	ocean_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))

	var ocean_mi := MeshInstance3D.new()
	ocean_mi.name = "OpaqueSSROceanAndRiver"
	ocean_mi.mesh = st.commit()
	ocean_mi.material_override = ocean_mat
	ocean_mi.position = Vector3(0.0, WATER_Y, 0.0)
	ocean_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(ocean_mi)


func _build_alpine_waterfall_cascades(parent: Node3D, loader: BlueprintLoader) -> void:
	_build_single_waterfall(parent, loader, loader.river_spline, "AlpineRiverCascadeMain", 16, 0.42)
	for idx in range(loader.tributary_splines.size()):
		_build_single_waterfall(parent, loader, loader.tributary_splines[idx], "AlpineRiverCascadeTrib_%d" % idx, 12, 0.30)


func _build_single_waterfall(parent: Node3D, loader: BlueprintLoader, spline: PackedVector2Array, node_name: String, max_steps: int, half_w: float) -> void:
	if spline.size() < max_steps + 2:
		return
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var prev_l := Vector3.ZERO
	var prev_r := Vector3.ZERO

	for i in range(max_steps):
		var pt := spline[i]
		var next_pt := spline[mini(i + 1, spline.size() - 1)]
		var dir := (next_pt - pt).normalized()
		if dir.length() < 0.01:
			dir = Vector2(0.0, 1.0)
		var perp := Vector2(-dir.y, dir.x)
		var y_h := maxf(loader.terrain_height(pt.x, pt.y) + 0.08, WATER_Y + 0.025)
		var w_scale := lerpf(0.62, 1.28, float(i) / float(max_steps - 1))
		var left_v := Vector3(pt.x - perp.x * half_w * w_scale, y_h, pt.y - perp.y * half_w * w_scale)
		var right_v := Vector3(pt.x + perp.x * half_w * w_scale, y_h, pt.y + perp.y * half_w * w_scale)

		if i > 0:
			var v0 := float(i - 1) / float(max_steps - 1)
			var v1 := float(i) / float(max_steps - 1)
			st.set_normal(Vector3.UP)
			st.set_uv(Vector2(0.0, v0))
			st.add_vertex(prev_l)
			st.set_uv(Vector2(1.0, v0))
			st.add_vertex(prev_r)
			st.set_uv(Vector2(1.0, v1))
			st.add_vertex(right_v)

			st.set_uv(Vector2(0.0, v0))
			st.add_vertex(prev_l)
			st.set_uv(Vector2(1.0, v1))
			st.add_vertex(right_v)
			st.set_uv(Vector2(0.0, v1))
			st.add_vertex(left_v)
		prev_l = left_v
		prev_r = right_v

	var wf_mat := ShaderMaterial.new()
	wf_mat.shader = load("res://shaders/leckerbissen_waterfall.gdshader")

	var wf_mi := MeshInstance3D.new()
	wf_mi.name = node_name
	wf_mi.mesh = st.commit()
	wf_mi.material_override = wf_mat
	wf_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(wf_mi)


func _build_swamp_water_and_mist(parent: Node3D, loader: BlueprintLoader) -> void:
	var mist_mat := ShaderMaterial.new()
	mist_mat.shader = load("res://shaders/leckerbissen_swamp_mist.gdshader")

	_swamp_base_mat = StandardMaterial3D.new()
	_swamp_base_mat.albedo_color = Color(0.04, 0.15, 0.12, 1.0)
	_swamp_base_mat.roughness = 0.76
	_swamp_base_mat.metallic = 0.0
	_swamp_base_mat.metallic_specular = 0.15
	_swamp_water_nodes.clear()

	for tile in loader.tiles:
		if tile["biome"] != "mistySwamp":
			continue
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])

		var disc := CylinderMesh.new()
		disc.top_radius = 2.12
		disc.bottom_radius = 2.12
		disc.height = 0.02
		disc.radial_segments = 24
		var swamp_mi := MeshInstance3D.new()
		swamp_mi.name = "SwampWater_%d_%d" % [tile["q"], tile["r"]]
		swamp_mi.mesh = disc
		swamp_mi.material_override = _swamp_base_mat
		swamp_mi.position = Vector3(cx, WATER_Y + 0.015, cz)
		swamp_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(swamp_mi)
		_swamp_water_nodes.append(swamp_mi)

		for layer_i in range(2):
			var plane := PlaneMesh.new()
			var r_size := 3.8 + float(layer_i) * 0.75
			plane.size = Vector2(r_size, r_size)
			var mist_mi := MeshInstance3D.new()
			mist_mi.name = "SwampMist_%d_%d_%d" % [tile["q"], tile["r"], layer_i]
			mist_mi.mesh = plane
			mist_mi.material_override = mist_mat
			mist_mi.position = Vector3(
				cx + (float(layer_i) - 0.5) * 0.35,
				WATER_Y + 0.22 + float(layer_i) * 0.22,
				cz + (float(layer_i) - 0.5) * 0.25
			)
			mist_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			parent.add_child(mist_mi)
