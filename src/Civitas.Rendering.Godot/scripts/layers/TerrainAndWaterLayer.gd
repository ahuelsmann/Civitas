extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

# Loads the 220x220 organic-coastline + river terrain GLB, builds the 800m opaque-pipeline
# Forward+ SSR ocean disc, adds the alpine meltwater waterfall cascade, and spawns low swamp mist wisps.

const WATER_Y := 0.00

var terrain_mat: ShaderMaterial
var ocean_mat: ShaderMaterial
var _tex_cache: Dictionary = {}


func build(parent: Node3D, loader: BlueprintLoader) -> void:
	_build_terrain(parent, loader)
	_build_opaque_ssr_ocean(parent, loader)
	_build_alpine_waterfall_cascade(parent, loader)
	_build_swamp_water_and_mist(parent, loader)


func cleanup() -> void:
	_tex_cache.clear()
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


func _build_terrain(parent: Node3D, loader: BlueprintLoader) -> void:
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var abs_path := ProjectSettings.globalize_path("res://assets/glb/terrain_leckerbissen_5x5.glb")
	if gltf.append_from_file(abs_path, state) != OK:
		push_error("[TerrainAndWaterLayer] Failed to load terrain GLB: %s" % abs_path)
		return
	var root_node := gltf.generate_scene(state)
	root_node.name = "TerrainLeckerbissen5x5"
	parent.add_child(root_node)

	terrain_mat = ShaderMaterial.new()
	terrain_mat.shader = load("res://shaders/leckerbissen_terrain.gdshader")
	terrain_mat.set_shader_parameter("splat_a", _load_tex("res://assets/textures/splat_a.png"))
	terrain_mat.set_shader_parameter("splat_b", _load_tex("res://assets/textures/splat_b.png"))
	terrain_mat.set_shader_parameter("coast_sdf", _load_tex("res://assets/textures/coast_sdf.png"))

	terrain_mat.set_shader_parameter("grass_albedo", _load_tex("res://assets/textures/meadow_grass/diff.jpg"))
	terrain_mat.set_shader_parameter("grass_normal", _load_tex("res://assets/textures/meadow_grass/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("grass_rough", _load_tex("res://assets/textures/meadow_grass/rough.jpg"))

	terrain_mat.set_shader_parameter("forest_albedo", _load_tex("res://assets/textures/forest_ground_04/diff.jpg"))
	terrain_mat.set_shader_parameter("forest_normal", _load_tex("res://assets/textures/forest_ground_04/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("forest_arm", _load_tex("res://assets/textures/forest_ground_04/arm.jpg"))

	terrain_mat.set_shader_parameter("rock_albedo", _load_tex("res://assets/textures/cliff_rock/diff.jpg"))
	terrain_mat.set_shader_parameter("rock_normal", _load_tex("res://assets/textures/cliff_rock/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("rock_rough", _load_tex("res://assets/textures/cliff_rock/rough.jpg"))

	terrain_mat.set_shader_parameter("pebble_albedo", _load_tex("res://assets/textures/river_small_rocks/diff.jpg"))
	terrain_mat.set_shader_parameter("pebble_normal", _load_tex("res://assets/textures/river_small_rocks/nor_gl.jpg"))
	terrain_mat.set_shader_parameter("pebble_arm", _load_tex("res://assets/textures/river_small_rocks/arm.jpg"))

	terrain_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
	terrain_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))
	terrain_mat.set_shader_parameter("water_level", WATER_Y)
	terrain_mat.set_shader_parameter("hex_radius", loader.hex_radius)
	terrain_mat.set_shader_parameter("hex_offset", Vector2(loader.offset_x, loader.offset_z))
	terrain_mat.set_shader_parameter("hex_grid_alpha", 0.24)

	_apply_mat_recursive(root_node, terrain_mat)


func _apply_mat_recursive(node: Node, mat: Material) -> void:
	if node is MeshInstance3D:
		(node as MeshInstance3D).material_override = mat
	for child in node.get_children():
		_apply_mat_recursive(child, mat)


func _build_opaque_ssr_ocean(parent: Node3D, loader: BlueprintLoader) -> void:
	# 800 m seamless radial disc with high vertex density across the 5x5 continent & river!
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var segs := 72
	var rings: Array[float] = [
		0.0, 2.0, 4.0, 6.0, 8.0, 10.0, 12.0, 14.0, 16.0, 18.0, 20.0, 22.0, 24.0, 27.0, 32.0,
		40.0, 55.0, 80.0, 120.0, 180.0, 260.0, 360.0, 480.0, 640.0, 800.0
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
	ocean_mat.set_shader_parameter("coast_sdf", _load_tex("res://assets/textures/coast_sdf.png"))
	ocean_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
	ocean_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))

	var ocean_mi := MeshInstance3D.new()
	ocean_mi.name = "OpaqueSSROceanAndRiver"
	ocean_mi.mesh = st.commit()
	ocean_mi.material_override = ocean_mat
	ocean_mi.position = Vector3(0.0, WATER_Y, 0.0)
	ocean_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(ocean_mi)


func _build_alpine_waterfall_cascade(parent: Node3D, loader: BlueprintLoader) -> void:
	# Shimmering meltwater ribbon cascading from the southern slope of (2,0) into the oak-forest river (2,1)!
	if loader.river_spline.size() < 16:
		return
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var steps := 14
	var half_w := 0.36
	var prev_l := Vector3.ZERO
	var prev_r := Vector3.ZERO

	for i in range(steps):
		var pt := loader.river_spline[i]
		var next_pt := loader.river_spline[mini(i + 1, loader.river_spline.size() - 1)]
		var dir := (next_pt - pt).normalized()
		if dir.length() < 0.01:
			dir = Vector2(0.0, 1.0)
		var perp := Vector2(-dir.y, dir.x)
		var y_h := maxf(loader.terrain_height(pt.x, pt.y) + 0.07, WATER_Y + 0.02)
		var w_scale := lerpf(0.65, 1.25, float(i) / float(steps - 1))
		var left_v := Vector3(pt.x - perp.x * half_w * w_scale, y_h, pt.y - perp.y * half_w * w_scale)
		var right_v := Vector3(pt.x + perp.x * half_w * w_scale, y_h, pt.y + perp.y * half_w * w_scale)

		if i > 0:
			var v0 := float(i - 1) / float(steps - 1)
			var v1 := float(i) / float(steps - 1)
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
	wf_mi.name = "AlpineRiverCascade"
	wf_mi.mesh = st.commit()
	wf_mi.material_override = wf_mat
	wf_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(wf_mi)


func _build_swamp_water_and_mist(parent: Node3D, loader: BlueprintLoader) -> void:
	var mist_mat := ShaderMaterial.new()
	mist_mat.shader = load("res://shaders/leckerbissen_swamp_mist.gdshader")

	var swamp_mat := StandardMaterial3D.new()
	swamp_mat.albedo_color = Color(0.04, 0.15, 0.12, 1.0)
	swamp_mat.roughness = 0.76
	swamp_mat.metallic = 0.0
	swamp_mat.metallic_specular = 0.15

	for tile in loader.tiles:
		if tile["biome"] != "mistySwamp":
			continue
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])

		# Dark-teal marsh water surface slightly above ocean plane inside the swamp basin
		var disc := CylinderMesh.new()
		disc.top_radius = 2.12
		disc.bottom_radius = 2.12
		disc.height = 0.02
		disc.radial_segments = 24
		var swamp_mi := MeshInstance3D.new()
		swamp_mi.name = "SwampWater_%d_%d" % [tile["q"], tile["r"]]
		swamp_mi.mesh = disc
		swamp_mi.material_override = swamp_mat
		swamp_mi.position = Vector3(cx, WATER_Y + 0.015, cz)
		swamp_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		parent.add_child(swamp_mi)

		# 3 layered translucent drifting mist wisps floating above the swamp!
		for layer_i in range(3):
			var plane := PlaneMesh.new()
			var r_size := 3.8 + float(layer_i) * 0.65
			plane.size = Vector2(r_size, r_size)
			var mist_mi := MeshInstance3D.new()
			mist_mi.name = "SwampMist_%d_%d_%d" % [tile["q"], tile["r"], layer_i]
			mist_mi.mesh = plane
			mist_mi.material_override = mist_mat
			mist_mi.position = Vector3(
				cx + (float(layer_i) - 1.0) * 0.35,
				WATER_Y + 0.22 + float(layer_i) * 0.20,
				cz + (float(layer_i) - 1.0) * 0.25
			)
			mist_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			parent.add_child(mist_mi)
