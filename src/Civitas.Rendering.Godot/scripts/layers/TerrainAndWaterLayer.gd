extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

# Loads the manifest-resolved organic-coastline + multi-river terrain GLB (5x5 or 12x12),
# builds the 950m opaque-pipeline Forward+ SSR ocean disc, adds foaming alpine waterfall cascades,
# spawns low swamp mist wisps, and supports clean F1/F2 material restoration.

const WATER_Y := 0.00

var terrain_mat: ShaderMaterial
var ocean_mat: ShaderMaterial
var mars_horizon_mat: ShaderMaterial
var swamp_water_mmi: MultiMeshInstance3D
var _tex_cache: Dictionary = {}
var _swamp_base_mat: StandardMaterial3D
var _proc_terrain: Dictionary = {}
static var painted_wheat_shader_enabled: bool = false


static func _is_painted_wheat_shader_on() -> bool:
	if painted_wheat_shader_enabled:
		return true
	for arg in OS.get_cmdline_user_args():
		if arg == "--painted-wheat=on" or arg == "--painted-wheat=shader-only":
			return true
	return false


func build(parent: Node3D, loader: BlueprintLoader, procedural_terrain: Dictionary = {}) -> bool:
	_proc_terrain = procedural_terrain
	if not _build_terrain(parent, loader):
		return false
	if loader.is_mars():
		_build_mars_dry_horizon_skirt(parent, false, false, loader)
	elif loader.is_moon():
		_build_mars_dry_horizon_skirt(parent, true, false, loader)
	elif loader.is_europa():
		_build_mars_dry_horizon_skirt(parent, true, true, loader)
	elif loader.is_titan():
		_build_opaque_ssr_ocean(parent, loader)
	else:
		_build_opaque_ssr_ocean(parent, loader)
		if _proc_terrain.is_empty():
			_build_alpine_waterfall_cascades(parent, loader)
			_build_swamp_water_and_mist(parent, loader)
		elif _proc_terrain.get("river_mesh") is Mesh:
			_build_procedural_river_ribbons(parent, _proc_terrain["river_mesh"] as Mesh)
	return not loader.has_asset_failures()


func _build_procedural_river_ribbons(parent: Node3D, rmesh: Mesh) -> void:
	var sh := Shader.new()
	sh.code = """
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx;
void fragment() {
	float edge = smoothstep(0.0, 0.24, UV.x) * (1.0 - smoothstep(0.76, 1.0, UV.x));
	float flow = sin(UV.y * 14.0 - TIME * 2.2) * 0.5 + 0.5;
	float sparkle = pow(sin(UV.y * 28.0 - TIME * 3.4 + UV.x * 9.0) * 0.5 + 0.5, 5.0);
	vec3 deep_c = vec3(0.11, 0.48, 0.72);
	vec3 shallow_c = vec3(0.28, 0.76, 0.82);
	vec3 col = mix(shallow_c, deep_c, edge * 0.78) + vec3(0.22, 0.26, 0.28) * (flow * 0.14 + sparkle * 0.26);
	ALBEDO = col;
	ROUGHNESS = 0.14;
	SPECULAR = 0.65;
	ALPHA = smoothstep(0.0, 0.20, UV.x) * (1.0 - smoothstep(0.80, 1.0, UV.x)) * COLOR.a;
}
"""
	var rmat := ShaderMaterial.new()
	rmat.shader = sh
	var rmi := MeshInstance3D.new()
	rmi.name = "RealWorldRiverRibbons"
	rmi.mesh = rmesh
	rmi.material_override = rmat
	rmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(rmi)


func restore_leckerbissen_materials(loader: BlueprintLoader) -> void:
	if terrain_mat:
		terrain_mat.shader = load("res://shaders/leckerbissen_terrain.gdshader")
		_apply_base_terrain_params(loader)
	if ocean_mat:
		ocean_mat.shader = load("res://shaders/leckerbissen_ocean.gdshader")
		var sdf_tex: Variant = _proc_terrain.get("coast_sdf", null) if not _proc_terrain.is_empty() else _load_tex(loader.resolve_asset("terrain-coast-sdf"))
		ocean_mat.set_shader_parameter("coast_sdf", sdf_tex)
		ocean_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
		ocean_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))
	if _swamp_base_mat and is_instance_valid(swamp_water_mmi):
		swamp_water_mmi.material_override = _swamp_base_mat


func cleanup() -> void:
	_tex_cache.clear()
	swamp_water_mmi = null
	_swamp_base_mat = null
	terrain_mat = null
	ocean_mat = null
	mars_horizon_mat = null


func _load_tex(res_path: String, loader: BlueprintLoader = null) -> ImageTexture:
	if res_path.is_empty():
		return null
	if _tex_cache.has(res_path):
		return _tex_cache[res_path]
	var abs_path := ProjectSettings.globalize_path(res_path)
	var img := Image.new()
	if img.load(abs_path) != OK:
		var msg := "[TerrainAndWaterLayer] Missing or unreadable required texture: %s" % res_path
		if loader != null:
			loader.record_asset_failure(msg)
		else:
			push_error(msg)
		return null
	if img.get_width() > 512:
		img.generate_mipmaps()
	var tex := ImageTexture.create_from_image(img)
	_tex_cache[res_path] = tex
	return tex


func _apply_base_terrain_params(loader: BlueprintLoader) -> void:
	if not _proc_terrain.is_empty():
		terrain_mat.set_shader_parameter("splat_a", _proc_terrain.get("splat_a"))
		terrain_mat.set_shader_parameter("splat_b", _proc_terrain.get("splat_b"))
		terrain_mat.set_shader_parameter("coast_sdf", _proc_terrain.get("coast_sdf"))
		var is_earth_mega := loader.tiles.size() >= 10000 and (not loader.is_mars()) and (not loader.is_moon()) and (not loader.is_europa()) and (not loader.is_titan())
		var use_pw := _is_painted_wheat_shader_on() and _proc_terrain.has("wheat_field_mask") and is_earth_mega
		terrain_mat.set_shader_parameter("painted_wheat_enabled", 1.0 if use_pw else 0.0)
		if use_pw:
			terrain_mat.set_shader_parameter("wheat_field_mask", _proc_terrain.get("wheat_field_mask"))
	else:
		terrain_mat.set_shader_parameter("splat_a", _load_tex(loader.resolve_asset("terrain-splat-a"), loader))
		terrain_mat.set_shader_parameter("splat_b", _load_tex(loader.resolve_asset("terrain-splat-b"), loader))
		terrain_mat.set_shader_parameter("coast_sdf", _load_tex(loader.resolve_asset("terrain-coast-sdf"), loader))

	# Performance & UMA VRAM Optimization: Weg C (default) uses purely procedural painterly watercolor shading
	# and NEVER samples the 12 high-res Leckerbissen PBR textures (~80-120 MB VRAM saved, keeping 160x90 Earth
	# comfortably inside Radeon 860M's fast 512 MB dedicated UMA buffer!). They load lazily in restore_leckerbissen_materials().

	terrain_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
	terrain_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))
	terrain_mat.set_shader_parameter("water_level", WATER_Y)
	terrain_mat.set_shader_parameter("hex_radius", loader.hex_radius)
	terrain_mat.set_shader_parameter("hex_offset", Vector2(loader.offset_x, loader.offset_z))
	terrain_mat.set_shader_parameter("board_size", Vector2(float(loader.width), float(loader.height)))
	terrain_mat.set_shader_parameter("hex_grid_alpha", 0.24)


func _build_terrain(parent: Node3D, loader: BlueprintLoader) -> bool:
	var root_node: Node3D
	if not _proc_terrain.is_empty() and _proc_terrain.get("meshes") is Array and not (_proc_terrain["meshes"] as Array).is_empty():
		root_node = Node3D.new()
		root_node.name = "TerrainContinentMesh"
		var chunk_arr: Array = _proc_terrain["meshes"]
		for ci in range(chunk_arr.size()):
			var c_mesh: Mesh = chunk_arr[ci] as Mesh
			if c_mesh == null:
				continue
			var cmi := MeshInstance3D.new()
			cmi.name = "TerrainChunk_%d" % ci
			cmi.mesh = c_mesh
			root_node.add_child(cmi)
		parent.add_child(root_node)
	elif not _proc_terrain.is_empty() and _proc_terrain.get("mesh") is Mesh:
		var mi := MeshInstance3D.new()
		mi.name = "TerrainContinentMesh"
		mi.mesh = _proc_terrain["mesh"] as Mesh
		root_node = mi
		parent.add_child(root_node)
	else:
		var gltf := GLTFDocument.new()
		var state := GLTFState.new()
		var terrain_res := loader.resolve_asset("terrain-mesh")
		if terrain_res.is_empty():
			return false
		var abs_path := ProjectSettings.globalize_path(terrain_res)
		if gltf.append_from_file(abs_path, state) != OK:
			loader.record_asset_failure("[TerrainAndWaterLayer] Failed to import terrain GLB: %s" % abs_path)
			return false
		root_node = gltf.generate_scene(state)
		if root_node == null:
			loader.record_asset_failure("[TerrainAndWaterLayer] GLTF scene generation returned null for: %s" % abs_path)
			return false
		root_node.name = "TerrainContinentMesh"
		parent.add_child(root_node)

	terrain_mat = ShaderMaterial.new()
	terrain_mat.shader = load("res://shaders/leckerbissen_terrain.gdshader")
	_apply_base_terrain_params(loader)
	var terrain_casts_shadow := loader.is_mars() or loader.is_moon() or loader.is_europa()
	_apply_mat_recursive(root_node, terrain_mat, terrain_casts_shadow)
	return not loader.has_asset_failures()


func _apply_mat_recursive(node: Node, mat: Material, casts_shadow: bool = true) -> void:
	if node is MeshInstance3D:
		var mi := node as MeshInstance3D
		mi.material_override = mat
		if not casts_shadow:
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for child in node.get_children():
		_apply_mat_recursive(child, mat, casts_shadow)


func _build_opaque_ssr_ocean(parent: Node3D, loader: BlueprintLoader) -> void:
	# 1250 m seamless radial ocean disc with high vertex density across the entire 24x24 continent!
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	var segs := 88
	var rings: Array[float] = [
		0.0, 4.0, 8.0, 13.0, 18.0, 24.0, 30.0, 36.0, 44.0, 52.0, 60.0, 70.0, 82.0,
		98.0, 125.0, 165.0, 230.0, 330.0, 470.0, 680.0, 950.0, 1250.0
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
	var sdf_tex: Variant = _proc_terrain.get("coast_sdf", null) if not _proc_terrain.is_empty() else _load_tex(loader.resolve_asset("terrain-coast-sdf"))
	ocean_mat.set_shader_parameter("coast_sdf", sdf_tex)
	ocean_mat.set_shader_parameter("terrain_min", Vector2(loader.min_x, loader.min_z))
	ocean_mat.set_shader_parameter("terrain_max", Vector2(loader.max_x, loader.max_z))

	var ocean_mi := MeshInstance3D.new()
	ocean_mi.name = "OpaqueSSROceanAndRiver"
	ocean_mi.mesh = st.commit()
	ocean_mi.material_override = ocean_mat
	ocean_mi.position = Vector3(0.0, WATER_Y, 0.0)
	ocean_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(ocean_mi)


func _build_mars_dry_horizon_skirt(parent: Node3D, is_moon: bool = false, is_europa: bool = false, loader: BlueprintLoader = null) -> void:
	# Seamless wide dry horizon skirt for Mars (ochre sand), Moon (silver-grey regolith), or Europa (fractured ice)!
	# Always build a hollow outer frame outside the terrain bounds so sunken canyons & craters are NEVER clipped!
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var ix := (absf(loader.max_x) - 1.2) if loader != null else (41.2 if (is_moon or is_europa) else 74.5)
	var iz := (absf(loader.max_z) - 1.2) if loader != null else (37.2 if (is_moon or is_europa) else 64.5)
	var ox := 620.0
	var oz := 620.0
	var quads := [
		[Vector3(-ox, 0.0, -oz), Vector3(ox, 0.0, -oz), Vector3(ox, 0.0, -iz), Vector3(-ox, 0.0, -iz)], # North
		[Vector3(-ox, 0.0, iz),  Vector3(ox, 0.0, iz),  Vector3(ox, 0.0, oz),  Vector3(-ox, 0.0, oz)],  # South
		[Vector3(-ox, 0.0, -iz), Vector3(-ix, 0.0, -iz), Vector3(-ix, 0.0, iz), Vector3(-ox, 0.0, iz)], # West
		[Vector3(ix, 0.0, -iz),  Vector3(ox, 0.0, -iz), Vector3(ox, 0.0, iz),  Vector3(ix, 0.0, iz)],   # East
	]
	for q in quads:
		st.set_normal(Vector3.UP); st.add_vertex(q[0])
		st.set_normal(Vector3.UP); st.add_vertex(q[1])
		st.set_normal(Vector3.UP); st.add_vertex(q[2])
		st.set_normal(Vector3.UP); st.add_vertex(q[0])
		st.set_normal(Vector3.UP); st.add_vertex(q[2])
		st.set_normal(Vector3.UP); st.add_vertex(q[3])
	var mesh_to_use: Mesh = st.commit()

	mars_horizon_mat = ShaderMaterial.new()
	mars_horizon_mat.shader = load("res://shaders/wegC_mars_horizon.gdshader")
	var airless := is_moon or is_europa
	mars_horizon_mat.set_shader_parameter("aerial_color", Color(0.015, 0.02, 0.04) if airless else Color(0.80, 0.52, 0.38))
	mars_horizon_mat.set_shader_parameter("aerial_strength", 0.0 if airless else 0.48)
	mars_horizon_mat.set_shader_parameter("cloud_shadow_opacity", 0.0 if airless else 0.10)
	mars_horizon_mat.set_shader_parameter("cloud_drift_speed", 0.0 if airless else 0.28)
	mars_horizon_mat.set_shader_parameter("moon_mix", 1.0 if (is_moon and not is_europa) else 0.0)
	mars_horizon_mat.set_shader_parameter("europa_mix", 1.0 if is_europa else 0.0)

	var mi := MeshInstance3D.new()
	mi.name = "EuropaIceHorizonSkirt" if is_europa else ("MoonDryHorizonSkirt" if is_moon else "MarsDryHorizonSkirt")
	mi.mesh = mesh_to_use
	mi.material_override = mars_horizon_mat
	mi.position = Vector3(0.0, 0.244, 0.0)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)


func _build_alpine_waterfall_cascades(parent: Node3D, loader: BlueprintLoader) -> void:
	var spray_anchors: Array[Vector3] = []
	_build_single_waterfall(parent, loader, loader.river_spline, "AlpineRiverCascadeMain", 16, 0.48, spray_anchors)
	for idx in range(loader.tributary_splines.size()):
		_build_single_waterfall(parent, loader, loader.tributary_splines[idx], "AlpineRiverCascadeTrib_%d" % idx, 12, 0.34, spray_anchors)
	_build_waterfall_spray_mist(parent, spray_anchors)


func _build_single_waterfall(parent: Node3D, loader: BlueprintLoader, spline: PackedVector2Array, node_name: String, max_steps: int, half_w: float, spray_anchors: Array[Vector3]) -> void:
	if spline.size() < max_steps + 2:
		return
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	# Build a 2-layer sculpted 3D waterfall cascade (main rushing stream + raised outer foaming veil)
	for layer_i in range(2):
		var prev_l := Vector3.ZERO
		var prev_r := Vector3.ZERO
		var y_lift := 0.08 if layer_i == 0 else 0.17
		var w_mult := 1.0 if layer_i == 0 else 0.78

		for i in range(max_steps):
			var pt := spline[i]
			var next_pt := spline[mini(i + 1, spline.size() - 1)]
			var dir := (next_pt - pt).normalized()
			if dir.length() < 0.01:
				dir = Vector2(0.0, 1.0)
			var perp := Vector2(-dir.y, dir.x)
			var t_step := float(i) / float(max_steps - 1)
			var raw_h := loader.terrain_height(pt.x, pt.y)
			# Subtle arched cascade crest over upper alpine drop
			var arch := sin(t_step * PI) * (0.12 if layer_i == 1 else 0.05)
			var y_h := maxf(raw_h + y_lift + arch, WATER_Y + 0.03)
			var w_scale := lerpf(0.66, 1.38, t_step) * w_mult
			var left_v := Vector3(pt.x - perp.x * half_w * w_scale, y_h, pt.y - perp.y * half_w * w_scale)
			var right_v := Vector3(pt.x + perp.x * half_w * w_scale, y_h, pt.y + perp.y * half_w * w_scale)

			if layer_i == 0 and (i == int(max_steps * 0.45) or i == max_steps - 2 or i == max_steps - 1):
				spray_anchors.append(Vector3(pt.x, y_h + 0.18, pt.y))

			if i > 0:
				var v0 := float(i - 1) / float(max_steps - 1)
				var v1 := t_step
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


func _build_waterfall_spray_mist(parent: Node3D, anchors: Array[Vector3]) -> void:
	if anchors.is_empty():
		return
	var quad := QuadMesh.new()
	quad.size = Vector2(1.0, 1.0)
	var mist_mat := ShaderMaterial.new()
	mist_mat.shader = load("res://shaders/wegC_valley_mist.gdshader")
	mist_mat.set_shader_parameter("mist_color", Color(0.92, 0.97, 1.00))
	mist_mat.set_shader_parameter("mist_opacity", 0.36)
	mist_mat.set_shader_parameter("drift_speed", 0.16)

	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = quad
	mm.instance_count = anchors.size() * 2
	var idx := 0
	for a_i in range(anchors.size()):
		var pos := anchors[a_i]
		for cross_i in range(2):
			var sc := 2.2 + float(a_i % 3) * 0.55
			var yaw := 0.45 + float(cross_i) * (PI * 0.5) + float(a_i) * 0.35
			var xf := Transform3D(Basis.from_euler(Vector3(-0.22, yaw, 0.0)).scaled(Vector3(sc, sc * 0.82, 1.0)), pos + Vector3(0.0, 0.35 + float(cross_i) * 0.20, 0.0))
			mm.set_instance_transform(idx, xf)
			idx += 1

	var mmi := MultiMeshInstance3D.new()
	mmi.name = "AlpineWaterfallMistMultiMesh"
	mmi.multimesh = mm
	mmi.material_override = mist_mat
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mmi)


func _build_swamp_water_and_mist(parent: Node3D, loader: BlueprintLoader) -> void:
	var mist_mat := ShaderMaterial.new()
	mist_mat.shader = load("res://shaders/leckerbissen_swamp_mist.gdshader")

	_swamp_base_mat = StandardMaterial3D.new()
	_swamp_base_mat.albedo_color = Color(0.04, 0.15, 0.12, 1.0)
	_swamp_base_mat.roughness = 0.76
	_swamp_base_mat.metallic = 0.0
	_swamp_base_mat.metallic_specular = 0.15
	swamp_water_mmi = null

	var swamp_tiles: Array[Dictionary] = []
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b == "mistySwamp" or b == "cypressSwamp" or b == "mistyMoor":
			swamp_tiles.append(tile)
	if swamp_tiles.is_empty():
		return

	# Batch all swamp water discs into 1 single MultiMeshInstance3D (1 draw call!)
	var disc := CylinderMesh.new()
	disc.top_radius = 2.12
	disc.bottom_radius = 2.12
	disc.height = 0.02
	disc.radial_segments = 24

	var water_mm := MultiMesh.new()
	water_mm.transform_format = MultiMesh.TRANSFORM_3D
	water_mm.mesh = disc
	water_mm.instance_count = swamp_tiles.size()
	for i in range(swamp_tiles.size()):
		var tile := swamp_tiles[i]
		water_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, Vector3(float(tile["cx"]), WATER_Y + 0.015, float(tile["cz"]))))

	swamp_water_mmi = MultiMeshInstance3D.new()
	swamp_water_mmi.name = "SwampWaterMultiMesh"
	swamp_water_mmi.multimesh = water_mm
	swamp_water_mmi.material_override = _swamp_base_mat
	swamp_water_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(swamp_water_mmi)

	# Batch all swamp mist planes into 1 single MultiMeshInstance3D (1 draw call!)
	var plane := PlaneMesh.new()
	plane.size = Vector2(1.0, 1.0)

	var mist_mm := MultiMesh.new()
	mist_mm.transform_format = MultiMesh.TRANSFORM_3D
	mist_mm.mesh = plane
	mist_mm.instance_count = swamp_tiles.size() * 2
	var m_idx := 0
	for tile in swamp_tiles:
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])
		for layer_i in range(2):
			var r_size := 3.8 + float(layer_i) * 0.75
			var pos := Vector3(
				cx + (float(layer_i) - 0.5) * 0.35,
				WATER_Y + 0.22 + float(layer_i) * 0.22,
				cz + (float(layer_i) - 0.5) * 0.25
			)
			mist_mm.set_instance_transform(m_idx, Transform3D(Basis.IDENTITY.scaled(Vector3(r_size, 1.0, r_size)), pos))
			m_idx += 1

	var mist_mmi := MultiMeshInstance3D.new()
	mist_mmi.name = "SwampMistMultiMesh"
	mist_mmi.multimesh = mist_mm
	mist_mmi.material_override = mist_mat
	mist_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mist_mmi)
