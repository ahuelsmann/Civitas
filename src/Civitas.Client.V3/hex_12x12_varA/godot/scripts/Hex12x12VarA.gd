extends Node3D

# Civitas 3 — Micro-Sprint #6 ("32x40 = 1,280-Hex North-to-South Climate Continent — Humankind-2 Richness")
# 5 True North-to-South Climate Belts (Arctic -> Sub-North Steppe -> Temperate Heartland -> Tropics -> Desert Oasis),
# Broad Photogrammetry Alpine Peaks, 6 PBR/Photogrammetry 4X Resources, 8 Collision-Free Wildlife Species,
# 100% Pure Untouched Nature (human_structures = 0), MultiMesh GPU Instancing & Zero-Leak Exit.

var shot_mode: String = "interactive"
var hex_mode: String = "off"
var hud_mode: String = "auto"
var out_dir: String = ""
var auto_quit: bool = false

var cam: Camera3D
var sun: DirectionalLight3D
var world_env: WorldEnvironment
var terrain_smat: ShaderMaterial
var water_smat: ShaderMaterial
var hex_tint_lut_tex: ImageTexture
var hex_climate_lut_tex: ImageTexture

var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}
var _shared_assets_root: String = ""
var _hexes: Array = []
var _hex_grid: Dictionary = {}  # Vector2i(q, r) -> hex dict
var _hm_grid_nx: int = 240
var _hm_grid_nz: int = 300
var _hm_half_x: float = 84.0
var _hm_half_z: float = 92.0
var _hm_data: PackedFloat32Array = PackedFloat32Array()
var _waterfall_info: Dictionary = {}
var _resources_manifest: Dictionary = {}

var _shots_queue: Array[Dictionary] = []
var _shot_idx: int = 0
var _phase: int = 0
var _frame_counter: int = 0
var _last_usec: int = 0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}

# Living pure-nature wildlife & obstacle collision avoidance state (8 species!)
var _sim_time: float = 0.0
var _wildlife_counts: Dictionary = {}
var _obstacles: Array[Dictionary] = []
var _pond_reed_obs: Array[Dictionary] = []
var _wildlife_collisions: int = 0
var _wildlife_min_hex_sep: int = 99

var _bunny_mm: MultiMesh = null
var _bunny_agents: Array[Dictionary] = []
var _deer_mm: MultiMesh = null
var _deer_agents: Array[Dictionary] = []
var _fox_mm: MultiMesh = null
var _fox_agents: Array[Dictionary] = []
var _duck_mm: MultiMesh = null
var _duck_agents: Array[Dictionary] = []
var _fish_mm: MultiMesh = null
var _fish_agents: Array[Dictionary] = []
var _butterfly_mm: MultiMesh = null
var _butterfly_agents: Array[Dictionary] = []
var _dragonfly_mm: MultiMesh = null
var _dragonfly_agents: Array[Dictionary] = []
var _bird_mm: MultiMesh = null
var _bird_agents: Array[Dictionary] = []

# Interactive camera & hex picking state
var _interactive_mode: bool = true
var _hex_grid_on: bool = false
var _cam_target: Vector3 = Vector3(0.0, 1.2, 4.0)
var _cam_yaw: float = 0.14
var _cam_pitch: float = deg_to_rad(42.0)
var _cam_dist: float = 116.0
var _tgt_target: Vector3 = Vector3(0.0, 1.2, 4.0)
var _tgt_yaw: float = 0.14
var _tgt_pitch: float = deg_to_rad(42.0)
var _tgt_dist: float = 116.0

var _lmb_down: bool = false
var _rmb_down: bool = false
var _lmb_press_pos: Vector2 = Vector2.ZERO
var _lmb_dragged: bool = false

var _selection_ring: MeshInstance3D = null
var _selected_hex: Vector2i = Vector2i(-1, -1)

# Minimal Dark-Glass HUD
var _hud_layer: CanvasLayer = null
var _hud_controls_label: Label = null
var _hud_tile_panel: PanelContainer = null
var _hud_tile_coord: Label = null
var _hud_tile_name: Label = null
var _hud_tile_meta: Label = null
var _fps_accum: float = 0.0
var _fps_frames: int = 0
var _fps_display: float = 60.0

const GRID_Q: int = 32
const GRID_R: int = 40
const HEX_RADIUS: float = 2.6
const HEX_DX: float = 4.503332099679081
const HEX_DZ: float = 3.900000000000000
const HEX_X0: float = 70.92748056994553
const HEX_Z0: float = 76.05000000000000
const WATER_Y: float = -0.22
const WARMUP_FRAMES: int = 18
const SAMPLE_FRAMES: int = 30

const BIOME_LABELS := {
	"arctic_sea_ice": "Arktisches Eismeer · Arctic Sea Ice",
	"arctic_snowfield": "Arktisches Schneefeld · Arctic Snowfield",
	"glacial_lake": "Türkiser Gletschersee · Glacial Alpine Lake",
	"alpine_massif": "Breites Alpengipfel-Massiv · Broad Alpine Peaks",
	"tundra_steppe": "Ockerfarbene Tundra-Steppe · Wind-Swept Steppe",
	"nordic_pine_forest": "Nordischer Taiga-Kiefernwald · Nordic Taiga",
	"alpine_meadow": "Alpine Hochwiese · Alpine Highland Meadow",
	"rocky_crag_outcrop": "Raue Felsformation · Rugged Cliff Crags",
	"wildflower_meadow": "Bunte Wildblumenwiese · Colorful Wildflower Meadow",
	"golden_wheatfield": "Sonnige Goldsteppe · Sunlit Golden Plains",
	"oak_woodland": "Sonniger Eichenwald · Sunlit Oak Woodland",
	"autumn_birch_grove": "Goldener Herbst-Birkenhain · Autumn Birch Grove",
	"river_valley": "Kristallklares Flusstal · River Valley",
	"sunlit_river_ford": "Sonnige Flussfurt · Sunlit River Ford",
	"inland_lake": "Großer Binnensee · Organic Inland Lake",
	"clear_pond_lilypad": "Seerosen-Teich · Lilypad Pond",
	"reed_wetland": "Schilf-Feuchtgebiet · Reed Wetland",
	"lush_jungle": "Tropischer Dschungel & Palmen · Tropical Jungle",
	"tropical_lagoon": "Türkise Tropenlagune · Tropical Lagoon",
	"swamp_marsh": "Flussdelta-Moor · River Delta Marsh",
	"sandy_shore_cove": "Goldene Sandbucht · Golden Sandy Beach",
	"coastal_bay_water": "Tiefblaues Küstenmeer · Coastal Ocean",
	"desert_dunes": "Goldene Wüstendünen · Golden & Terracotta Dunes",
	"desert_mesa": "Rote Sandstein-Mesa · Red-Sandstone Desert Mesa",
	"desert_river": "Großer Wüstenfluss (Nil) · Grand Desert River",
	"desert_oasis_lake": "Palmen-Oasensee · Palm-Fringed Oasis Lake",
	"resource_gold_vein": "Goldader (Ressource) · Gold Outcrop",
	"resource_copper_iron": "Kupfer- & Eisenerz (Ressource) · Copper & Iron Vein",
	"resource_wine_vines": "Wilder Wein (Ressource) · Wild Grapevines",
	"resource_marble_outcrop": "Weißer Marmor (Ressource) · White Carrara Marble",
	"resource_wild_wheat": "Wilder Goldweizen (Ressource) · Golden Wild Wheat",
	"resource_coral_reef": "Korallenriff & Fischschwärme (Ressource) · Coral Reef & Fish",
}


func _ready() -> void:
	_shared_assets_root = ProjectSettings.globalize_path("res://../../diorama_compare/godot/assets").simplify_path()
	_parse_args()
	_load_hex_manifest_and_lut()
	_build_environment_and_sun()
	_build_camera()
	_build_terrain()
	_build_water()
	_build_waterfall()
	_populate_all_625_hex_biotopes()
	_spawn_living_wildlife()
	_spawn_sunlit_pollen_motes()
	_build_hex_selection_ring()
	_build_cozy_hud()

	_telemetry = {
		"style": "Variant A MS6 — 32x40 North-to-South Climate Continent (Arctic -> Steppe -> Heartland -> Tropics -> Desert Oasis)",
		"godot_version": Engine.get_version_info().get("string", "4.7.2"),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"grid_dimensions": [GRID_Q, GRID_R],
		"hex_count": _hexes.size(),
		"human_structures": 0,
		"natural_resources": _resources_manifest,
		"obstacle_count": _obstacles.size(),
		"wildlife_collisions": _wildlife_collisions,
		"wildlife_min_species_hex_separation": _wildlife_min_hex_sep,
		"wildlife_counts": _wildlife_counts,
		"shots": {}
	}

	_interactive_mode = not auto_quit

	if auto_quit:
		_set_hud_visible(hud_mode == "on")
		_prepare_shot_queue()
		if _shots_queue.size() > 0:
			_apply_shot_preset(_shots_queue[0])
		_animate_living_world(0.0)
	else:
		_set_hud_visible(hud_mode != "off")
		_hex_grid_on = (hex_mode == "on")
		_set_hex_grid(0.40 if _hex_grid_on else 0.0)
		_jump_interactive_preset("wide", true)
		_select_hex(Vector2i(15, 19))
		_animate_living_world(0.0)

	_last_usec = Time.get_ticks_usec()
	print("[Hex32x40VarA] Ready | %d pure-nature hexes | human_structures=0 | wildlife_collisions=%d | min_species_hex_sep=%d | obstacles=%d | wildlife=%s | mode=%s | GPU=%s" % [
		_hexes.size(), _wildlife_collisions, _wildlife_min_hex_sep, _obstacles.size(), JSON.stringify(_wildlife_counts), shot_mode, _telemetry["adapter"]
	])


func _exit_tree() -> void:
	for key in _glb_cache.keys():
		var cached = _glb_cache[key]
		if is_instance_valid(cached) and cached is Node and not (cached as Node).is_inside_tree():
			(cached as Node).free()
	_glb_cache.clear()
	_tex_cache.clear()


func _parse_args() -> void:
	var explicit_shot := false
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shot="):
			shot_mode = arg.split("=")[1].strip_edges().to_lower()
			explicit_shot = true
		elif arg.begins_with("--hex="):
			hex_mode = arg.split("=")[1].strip_edges().to_lower()
		elif arg.begins_with("--hud="):
			hud_mode = arg.split("=")[1].strip_edges().to_lower()
		elif arg.begins_with("--out-dir="):
			out_dir = arg.split("=")[1].strip_edges()
		elif arg.begins_with("--out="):
			out_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			auto_quit = true
	if auto_quit and not explicit_shot:
		shot_mode = "ms6_stills"
	if out_dir == "":
		out_dir = ProjectSettings.globalize_path("res://../evidence-out").simplify_path()
	DirAccess.make_dir_recursive_absolute(out_dir)


func _load_hex_manifest_and_lut() -> void:
	var mpath := ProjectSettings.globalize_path("res://../hex-manifest-12x12.json").simplify_path()
	var text := FileAccess.get_file_as_string(mpath)
	var data = JSON.parse_string(text)
	if data is Dictionary:
		if data.has("hexes"):
			_hexes = data["hexes"]
		if data.has("waterfall") and data["waterfall"] is Dictionary:
			_waterfall_info = data["waterfall"]
		if data.has("resources") and data["resources"] is Dictionary:
			_resources_manifest = data["resources"]
		if data.has("heightmap") and data["heightmap"] is Dictionary:
			var hm: Dictionary = data["heightmap"]
			_hm_grid_nx = int(hm.get("grid_nx", hm.get("grid_n", 240)))
			_hm_grid_nz = int(hm.get("grid_nz", hm.get("grid_n", 300)))
			_hm_half_x = float(hm.get("half_x", 84.0))
			_hm_half_z = float(hm.get("half_z", 92.0))
			var hm_path := _local_mesh_abs(String(hm.get("file", "terrain_heightmap.bin")))
			var raw := FileAccess.get_file_as_bytes(hm_path)
			if raw.size() == (_hm_grid_nx + 1) * (_hm_grid_nz + 1) * 4:
				_hm_data = raw.to_float32_array()
			else:
				push_error("Heightmap size mismatch: %d bytes at %s" % [raw.size(), hm_path])
	var lut_img := Image.create(GRID_Q, GRID_R, false, Image.FORMAT_RGBA8)
	var clim_img := Image.create(GRID_Q, GRID_R, false, Image.FORMAT_RGBA8)
	for h in _hexes:
		var q := int(h["q"])
		var r := int(h["r"])
		_hex_grid[Vector2i(q, r)] = h
		var t: Array = h.get("tint_rgb", [1.0, 1.0, 1.0])
		var is_swamp := 1.0 if String(h["biome"]) == "swamp_marsh" else 0.0
		lut_img.set_pixel(q, r, Color(clampf(float(t[0]) / 1.5, 0.0, 1.0), clampf(float(t[1]) / 1.5, 0.0, 1.0), clampf(float(t[2]) / 1.5, 0.0, 1.0), is_swamp))
		var c: Array = h.get("climate_rgba", [0.0, 0.0, 0.0, 0.0])
		clim_img.set_pixel(q, r, Color(clampf(float(c[0]), 0.0, 1.0), clampf(float(c[1]), 0.0, 1.0), clampf(float(c[2]), 0.0, 1.0), clampf(float(c[3]), 0.0, 1.0)))
	hex_tint_lut_tex = ImageTexture.create_from_image(lut_img)
	hex_climate_lut_tex = ImageTexture.create_from_image(clim_img)


func _prepare_shot_queue() -> void:
	_shots_queue.clear()
	if shot_mode == "ms6_stills" or shot_mode == "all_stills":
		_shots_queue = [
			{"key": "wide_32x40", "preset": "wide", "hex": false, "file": "civitas3-ms6-wide-32x40.png"},
			{"key": "arctic_steppe", "preset": "arctic_steppe", "hex": false, "file": "civitas3-ms6-arctic-steppe.png"},
			{"key": "heartland_lakes", "preset": "heartland_lakes", "hex": false, "file": "civitas3-ms6-heartland-lakes.png"},
			{"key": "tropics_desert", "preset": "tropics_desert", "hex": false, "file": "civitas3-ms6-tropics-desert.png"},
		]
	else:
		var use_hex := (hex_mode == "on")
		var suffix := "-hex" if use_hex else ""
		var fname := "civitas3-ms6-%s%s.png" % [shot_mode, suffix]
		_shots_queue = [
			{"key": "%s%s" % [shot_mode, "_hex" if use_hex else ""], "preset": shot_mode, "hex": use_hex, "file": fname}
		]


func _set_hex_grid(opacity: float) -> void:
	if terrain_smat:
		terrain_smat.set_shader_parameter("hex_grid_opacity", opacity)
	if water_smat:
		water_smat.set_shader_parameter("hex_grid_opacity", opacity)


func _get_camera_preset(preset: String) -> Dictionary:
	var c_arctic := _hex_center_xz(16, 4)
	var c_steppe := _hex_center_xz(21, 10)
	var c_valley := _hex_center_xz(14, 17)
	var c_tropics := _hex_center_xz(21, 28)
	var c_desert := _hex_center_xz(16, 34)
	match preset:
		"wide":
			# Full 32x40 North-to-South continent overview: Arctic snow at top -> Steppe -> Green Heartland -> Tropics -> Golden Desert & Oasis at bottom!
			return {
				"pos": Vector3(-18.0, 92.0, 128.0),
				"look": Vector3(2.0, 1.0, -2.0),
				"fov": 42.0,
			}
		"arctic":
			# Belt 1: Arctic snowfields, floating ice floes, glacial turquoise lake & broad alpine peaks
			return {
				"pos": Vector3(c_arctic.x - 16.0, 22.0, c_arctic.y + 34.0),
				"look": Vector3(c_arctic.x + 2.0, 2.2, c_arctic.y - 2.0),
				"fov": 38.0,
			}
		"arctic_steppe":
			# QA Shot 2: Arctic snow/ice + broad alpine peaks + Sub-North steppe cliffs, Gold & Copper/Iron veins!
			return {
				"pos": Vector3(c_steppe.x - 20.0, 28.0, c_steppe.y + 38.0),
				"look": Vector3(c_steppe.x - 4.0, 2.6, c_steppe.y - 10.0),
				"fov": 40.0,
			}
		"steppe_gold":
			# Belt 2: Rugged Sub-North steppe, L2 photogrammetry cliffs, Gold & Copper/Iron outcrops
			return {
				"pos": Vector3(c_steppe.x - 12.0, 11.5, c_steppe.y + 15.0),
				"look": Vector3(c_steppe.x + 1.5, 2.2, c_steppe.y - 1.5),
				"fov": 36.0,
			}
		"valley_wine", "heartland_lakes":
			# Belt 3 / QA Shot 3: Temperate lakes, animated waterfall, colorful wildflowers, Wine, Marble, Wild Wheat, deer & foxes!
			return {
				"pos": Vector3(c_valley.x - 12.0, 26.0, c_valley.y + 36.0),
				"look": Vector3(c_valley.x + 2.0, 1.4, c_valley.y - 4.0),
				"fov": 38.0,
			}
		"tropics":
			# Belt 4: Tropical jungle, palms, bright turquoise lagoon, coral reef & swimming fish!
			return {
				"pos": Vector3(c_tropics.x - 14.0, 16.0, c_tropics.y + 22.0),
				"look": Vector3(c_tropics.x + 2.0, 0.8, c_tropics.y - 1.0),
				"fov": 38.0,
			}
		"desert_oasis":
			# Belt 5: Golden & terracotta desert dunes, red-sandstone mesas, Nile desert river & palm oasis lakes!
			return {
				"pos": Vector3(c_desert.x - 14.0, 20.0, c_desert.y + 28.0),
				"look": Vector3(c_desert.x + 1.0, 1.2, c_desert.y - 2.0),
				"fov": 38.0,
			}
		"tropics_desert":
			# QA Shot 4: Tropical jungle, palms, turquoise lagoon & coral transitioning into golden desert dunes, Nile river & palm oasis!
			return {
				"pos": Vector3(c_desert.x - 24.0, 32.0, c_desert.y + 34.0),
				"look": Vector3(c_desert.x + 4.0, 1.0, c_desert.y - 10.0),
				"fov": 42.0,
			}
		_:
			return {
				"pos": Vector3(-18.0, 92.0, 128.0),
				"look": Vector3(2.0, 1.0, -2.0),
				"fov": 42.0,
			}


func _apply_shot_preset(spec: Dictionary) -> void:
	var preset: String = spec["preset"]
	var use_hex: bool = spec["hex"]
	_set_hex_grid(0.38 if use_hex else 0.0)
	var cp := _get_camera_preset(preset)
	cam.fov = float(cp["fov"])
	cam.position = cp["pos"]
	cam.look_at(cp["look"], Vector3.UP)


func _jump_interactive_preset(preset: String, immediate: bool = false) -> void:
	var cp := _get_camera_preset(preset)
	var pos: Vector3 = cp["pos"]
	var look: Vector3 = cp["look"]
	var offset := pos - look
	var dist := clampf(offset.length(), 7.0, 168.0)
	var horiz := Vector2(offset.x, offset.z).length()
	var pitch := clampf(atan2(offset.y, maxf(horiz, 0.001)), deg_to_rad(20.0), deg_to_rad(72.0))
	var yaw := atan2(offset.x, offset.z)
	_tgt_target = look
	_tgt_dist = dist
	_tgt_pitch = pitch
	_tgt_yaw = yaw
	cam.fov = float(cp["fov"])
	if immediate:
		_cam_target = _tgt_target
		_cam_dist = _tgt_dist
		_cam_pitch = _tgt_pitch
		_cam_yaw = _tgt_yaw
		_apply_interactive_camera_transform()


func _apply_interactive_camera_transform() -> void:
	var cp := cos(_cam_pitch)
	var sp := sin(_cam_pitch)
	var offset := Vector3(sin(_cam_yaw) * cp, sp, cos(_cam_yaw) * cp) * _cam_dist
	cam.position = _cam_target + offset
	cam.look_at(_cam_target, Vector3.UP)


# ---------------------------------------------------------------------------
# Exact 25x25 Hex Math & Terrain Height Function (Millimeter Grounding)
# ---------------------------------------------------------------------------
func _hex_center_xz(q: int, r: int) -> Vector2:
	return Vector2(HEX_DX * (float(q) + 0.5 * float(r & 1)) - HEX_X0, HEX_DZ * float(r) - HEX_Z0)


func _odd_r_to_axial(h: Vector2i) -> Vector2i:
	var q_ax := h.x - (h.y >> 1)
	return Vector2i(q_ax, h.y)


func _hex_distance(a: Vector2i, b: Vector2i) -> int:
	var aa := _odd_r_to_axial(a)
	var bb := _odd_r_to_axial(b)
	var dq := aa.x - bb.x
	var dr := aa.y - bb.y
	return (absi(dq) + absi(dq + dr) + absi(dr)) / 2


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


func terrain_height(gx: float, gz: float) -> float:
	if _hm_data.is_empty():
		return -3.20
	var stride := _hm_grid_nx + 1
	var fx := (gx + _hm_half_x) / (_hm_half_x * 2.0) * float(_hm_grid_nx)
	var fz := (gz + _hm_half_z) / (_hm_half_z * 2.0) * float(_hm_grid_nz)
	if fx <= 0.0 or fx >= float(_hm_grid_nx) or fz <= 0.0 or fz >= float(_hm_grid_nz):
		return -3.20
	var ix := int(fx)
	var iz := int(fz)
	var tx := fx - float(ix)
	var tz := fz - float(iz)
	var idx0 := iz * stride + ix
	var idx1 := (iz + 1) * stride + ix
	var h00 := _hm_data[idx0]
	var h10 := _hm_data[idx0 + 1]
	var h01 := _hm_data[idx1]
	var h11 := _hm_data[idx1 + 1]
	return lerpf(lerpf(h00, h10, tx), lerpf(h01, h11, tx), tz)


func terrain_slope(gx: float, gz: float) -> float:
	var eps := 0.42
	var hx := (terrain_height(gx + eps, gz) - terrain_height(gx - eps, gz)) / (2.0 * eps)
	var hz := (terrain_height(gx, gz + eps) - terrain_height(gx, gz - eps)) / (2.0 * eps)
	var ny := 1.0 / sqrt(hx * hx + 1.0 + hz * hz)
	return 1.0 - ny


func _terrain_grad_xz(gx: float, gz: float) -> Vector2:
	var eps := 0.55
	var hx := (terrain_height(gx + eps, gz) - terrain_height(gx - eps, gz)) / (2.0 * eps)
	var hz := (terrain_height(gx, gz + eps) - terrain_height(gx, gz - eps)) / (2.0 * eps)
	return Vector2(hx, hz)


func _polyhaven_mesh_abs(filename: String) -> String:
	return ProjectSettings.globalize_path("res://assets/meshes/polyhaven/" + filename).simplify_path()


func _make_photogrammetry_rock_shader_from_mesh(mesh: Mesh, snow_enabled: float, rock_tint: Color = Color(0.86, 0.88, 0.94)) -> Mesh:
	if mesh == null:
		return null
	var m_dup := mesh.duplicate() as Mesh
	var fallback_maps := _load_pbr_set("cliff_rock")
	var rock_sh := load("res://shaders/pbr_mountain_rock.gdshader") as Shader
	for s in range(m_dup.get_surface_count()):
		var orig := m_dup.surface_get_material(s)
		var smat := ShaderMaterial.new()
		smat.shader = rock_sh
		var alb: Texture2D = fallback_maps.get("diff")
		var nrm: Texture2D = fallback_maps.get("nor_gl")
		var arm: Texture2D = fallback_maps.get("rough")
		if orig is BaseMaterial3D:
			var bm := orig as BaseMaterial3D
			if bm.albedo_texture: alb = bm.albedo_texture
			if bm.normal_texture: nrm = bm.normal_texture
			if bm.roughness_texture: arm = bm.roughness_texture
			elif bm.ao_texture: arm = bm.ao_texture
		smat.set_shader_parameter("albedo_tex", alb)
		smat.set_shader_parameter("normal_tex", nrm)
		smat.set_shader_parameter("arm_tex", arm)
		smat.set_shader_parameter("rock_tint", rock_tint)
		smat.set_shader_parameter("snow_color", Color(0.95, 0.96, 0.99))
		smat.set_shader_parameter("normal_depth", 1.30)
		smat.set_shader_parameter("snow_start_y", 3.3)
		smat.set_shader_parameter("snow_full_y", 5.2)
		smat.set_shader_parameter("snow_enabled", snow_enabled)
		smat.set_shader_parameter("base_moss_height", 1.8 if snow_enabled > 0.5 else 0.75)
		m_dup.surface_set_material(s, smat)
	return m_dup


func _configure_photogrammetry_foliage_mesh(mesh: Mesh, leaf_keywords: Array[String], leaf_tint: Color = Color.WHITE) -> Mesh:
	if mesh == null:
		return null
	for s in range(mesh.get_surface_count()):
		var orig := mesh.surface_get_material(s)
		if orig is BaseMaterial3D:
			var bm := (orig as BaseMaterial3D).duplicate() as BaseMaterial3D
			var mname := bm.resource_name.to_lower()
			var is_leaf := false
			for kw in leaf_keywords:
				if mname.contains(kw):
					is_leaf = true
					break
			if is_leaf:
				bm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
				bm.alpha_scissor_threshold = 0.35
				bm.cull_mode = BaseMaterial3D.CULL_DISABLED
				bm.albedo_color = bm.albedo_color * leaf_tint
				bm.roughness = clampf(bm.roughness, 0.55, 0.85)
			else:
				bm.roughness = clampf(bm.roughness, 0.72, 0.95)
			mesh.surface_set_material(s, bm)
	return mesh


# ---------------------------------------------------------------------------
# Environment: Painterly AgX, Aerial Perspective Horizon Mist, Warm Golden Sun
# ---------------------------------------------------------------------------
func _build_environment_and_sun() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()

	sky_mat.sky_top_color = Color(0.11, 0.36, 0.74)
	sky_mat.sky_horizon_color = Color(0.62, 0.78, 0.90)
	sky_mat.sky_curve = 0.22
	sky_mat.sky_energy_multiplier = 0.96
	sky_mat.ground_bottom_color = Color(0.06, 0.19, 0.40)
	sky_mat.ground_horizon_color = Color(0.38, 0.62, 0.82)
	sky_mat.ground_curve = 0.08
	sky_mat.sun_angle_max = 18.0
	sky_mat.sun_curve = 0.12
	sky_mat.energy_multiplier = 0.96

	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY

	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.26, 0.46, 0.78)
	env.ambient_light_sky_contribution = 0.52
	env.ambient_light_energy = 0.34
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.96

	# True Godot 4.7 Forward+ AAA Lighting: SSAO + SSIL + SSR
	env.ssao_enabled = true
	env.ssao_radius = 1.15
	env.ssao_intensity = 2.05
	env.ssao_power = 1.45
	env.ssao_detail = 0.65

	env.ssil_enabled = true
	env.ssil_radius = 4.0
	env.ssil_intensity = 0.45
	env.ssil_sharpness = 0.90

	env.ssr_enabled = true
	env.ssr_max_steps = 48
	env.ssr_fade_in = 0.15
	env.ssr_fade_out = 2.0
	env.ssr_depth_tolerance = 0.25

	env.glow_enabled = false

	# Depth-only horizon haze starting well past the 32x40 continent (ZERO milky veil over the map!)
	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_DEPTH
	env.fog_depth_begin = 210.0
	env.fog_depth_end = 460.0
	env.fog_depth_curve = 1.4
	env.fog_density = 0.42
	env.fog_aerial_perspective = 0.18
	env.fog_light_color = Color(0.58, 0.76, 0.90)
	env.fog_sun_scatter = 0.18
	env.fog_sky_affect = 0.22

	env.adjustment_enabled = true
	env.adjustment_saturation = 1.24
	env.adjustment_contrast = 1.14
	env.adjustment_brightness = 1.00

	world_env.environment = env
	add_child(world_env)

	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	sun.shadow_bias = 0.025
	sun.shadow_normal_bias = 1.15
	sun.shadow_blur = 1.15
	sun.directional_shadow_max_distance = 235.0
	sun.light_color = Color(1.0, 0.94, 0.82)
	sun.light_energy = 1.76
	sun.rotation_degrees = Vector3(-35.0, -44.0, 0.0)
	add_child(sun)


func _build_camera() -> void:
	cam = Camera3D.new()
	cam.near = 0.2
	cam.far = 760.0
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


func _wildlife_mesh_abs(filename: String) -> String:
	return ProjectSettings.globalize_path("res://assets/wildlife/" + filename).simplify_path()


func _shared_mesh_abs(filename: String) -> String:
	return _shared_assets_root.path_join("meshes/" + filename)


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
	inst.free()
	if found_mesh and mat_map.size() > 0:
		for s in range(found_mesh.get_surface_count()):
			var orig: Material = found_mesh.surface_get_material(s)
			var mname: String = orig.resource_name if orig else ""
			if mat_map.has(mname):
				found_mesh.surface_set_material(s, mat_map[mname])
	var aabb := found_xf * found_mesh.get_aabb() if found_mesh else AABB()
	return {"mesh": found_mesh, "aabb": aabb, "xf": found_xf}


func _create_multimesh(mesh: Mesh, xforms: Array[Transform3D], cast_shadows: bool = true, colors: Array[Color] = []) -> MultiMeshInstance3D:
	if mesh == null or xforms.is_empty():
		return null
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = not colors.is_empty()
	mm.mesh = mesh
	mm.instance_count = xforms.size()
	for i in range(xforms.size()):
		mm.set_instance_transform(i, xforms[i])
		if mm.use_colors and i < colors.size():
			mm.set_instance_color(i, colors[i])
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
	smat.set_shader_parameter("wind_strength", 0.044)
	smat.set_shader_parameter("roughness_val", 0.68)
	return smat


# ---------------------------------------------------------------------------
# Terrain, Expansive Sun-Glinting Ocean/River Water & Animated Cliff Waterfall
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
	terrain_smat.set_shader_parameter("hex_climate_lut", hex_climate_lut_tex)
	terrain_smat.set_shader_parameter("water_level", WATER_Y)
	terrain_smat.set_shader_parameter("uv_scale", 1.25)
	terrain_smat.set_shader_parameter("rock_triplanar_scale", 0.34)
	terrain_smat.set_shader_parameter("normal_strength", 1.32)
	terrain_smat.set_shader_parameter("cloud_shadow_strength", 0.24)
	terrain_smat.set_shader_parameter("hex_grid_opacity", 0.0)

	_apply_material_map(terrain, {"Mat_TerrainSplat": terrain_smat})
	for child in terrain.get_children():
		if child is GeometryInstance3D:
			(child as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(terrain)


func _build_water() -> void:
	var water := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(760.0, 760.0)
	plane.subdivide_width = 80
	plane.subdivide_depth = 80
	water.mesh = plane
	water.position = Vector3(0.0, WATER_Y, 0.0)
	water.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	water_smat = ShaderMaterial.new()
	water_smat.shader = load("res://shaders/pbr_river_water.gdshader") as Shader
	water_smat.set_shader_parameter("hex_tint_lut", hex_tint_lut_tex)
	water_smat.set_shader_parameter("shallow_color", Color(0.145, 0.620, 0.640))
	water_smat.set_shader_parameter("deep_color", Color(0.042, 0.165, 0.295))
	water_smat.set_shader_parameter("horizon_ocean", Color(0.032, 0.135, 0.255))
	water_smat.set_shader_parameter("foam_color", Color(0.95, 0.98, 0.99))
	water_smat.set_shader_parameter("depth_min", 0.14)
	water_smat.set_shader_parameter("depth_max", 1.48)
	water_smat.set_shader_parameter("foam_width", 0.22)
	water_smat.set_shader_parameter("water_roughness", 0.08)
	water_smat.set_shader_parameter("wave_strength", 0.22)
	water_smat.set_shader_parameter("sun_dir", (-sun.global_transform.basis.z).normalized() if sun else Vector3(0.56, 0.59, 0.58))
	water_smat.set_shader_parameter("cloud_shadow_strength", 0.22)
	water_smat.set_shader_parameter("hex_grid_opacity", 0.0)
	water.material_override = water_smat
	add_child(water)


func _build_waterfall() -> void:
	var top_arr: Array = _waterfall_info.get("top_xz", [])
	var bot_arr: Array = _waterfall_info.get("bot_xz", [])
	var top_xz := Vector2(float(top_arr[0]), float(top_arr[1])) if top_arr.size() == 2 else _hex_center_xz(15, 12)
	var bot_xz := Vector2(float(bot_arr[0]), float(bot_arr[1])) if bot_arr.size() == 2 else _hex_center_xz(15, 13)
	var top_y := float(_waterfall_info.get("top_y", 1.66))
	var bot_y := float(_waterfall_info.get("bot_y", WATER_Y))

	# 1. Upper L2 Highland River Pool feeding cleanly into the waterfall crest!
	var upper_c0 := _hex_center_xz(15, 10)
	var upper_c1 := top_xz
	var upper_mid := (upper_c0 + upper_c1) * 0.5
	var upper_len := upper_c0.distance_to(upper_c1) + 1.2
	var upper_dir := (upper_c1 - upper_c0).normalized()
	var upper_pool := MeshInstance3D.new()
	var uplane := PlaneMesh.new()
	uplane.size = Vector2(2.4, upper_len)
	upper_pool.mesh = uplane
	upper_pool.position = Vector3(upper_mid.x, top_y, upper_mid.y)
	upper_pool.rotation.y = atan2(upper_dir.x, upper_dir.y)
	upper_pool.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var up_mat := StandardMaterial3D.new()
	up_mat.albedo_color = Color(0.24, 0.74, 0.74, 0.90)
	up_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	up_mat.roughness = 0.16
	up_mat.specular_mode = BaseMaterial3D.SPECULAR_SCHLICK_GGX
	upper_pool.material_override = up_mat
	add_child(upper_pool)

	# 2. Curved 3D Waterfall Ribbon Mesh cascading down the L2->L1 cliff escarpment!
	var wf_dir := (bot_xz - top_xz).normalized()
	var wf_right := Vector2(-wf_dir.y, wf_dir.x)
	var half_w := 1.18
	var segs_v := 14
	var segs_u := 8

	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var verts: Array = []
	for iv in range(segs_v + 1):
		var v := float(iv) / float(segs_v)
		# Smooth parabolic waterfall arc over cliff lip
		var horiz_t := pow(v, 0.78)
		var pxz := top_xz.lerp(bot_xz, horiz_t)
		var py := lerpf(top_y + 0.04, bot_y - 0.08, pow(v, 1.48))
		var row: Array = []
		for iu in range(segs_u + 1):
			var u := float(iu) / float(segs_u)
			var lat := (u - 0.5) * 2.0 * half_w * (1.0 + 0.18 * v)
			# Subtle convex pillowing in center of falls
			var bulge := 0.22 * (1.0 - pow((u - 0.5) * 2.0, 2.0)) * sin(v * PI)
			var wx := pxz.x + wf_right.x * lat + wf_dir.x * bulge
			var wz := pxz.y + wf_right.y * lat + wf_dir.y * bulge
			row.append([Vector3(wx, py, wz), Vector2(u, v)])
		verts.append(row)

	for iv in range(segs_v):
		for iu in range(segs_u):
			var a = verts[iv][iu]
			var b = verts[iv][iu + 1]
			var c = verts[iv + 1][iu + 1]
			var d = verts[iv + 1][iu]
			st.set_uv(a[1]); st.add_vertex(a[0])
			st.set_uv(b[1]); st.add_vertex(b[0])
			st.set_uv(c[1]); st.add_vertex(c[0])
			st.set_uv(a[1]); st.add_vertex(a[0])
			st.set_uv(c[1]); st.add_vertex(c[0])
			st.set_uv(d[1]); st.add_vertex(d[0])
	st.generate_normals()

	var wf_mesh := MeshInstance3D.new()
	wf_mesh.name = "NorthernCliffWaterfall"
	wf_mesh.mesh = st.commit()
	wf_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var wf_smat := ShaderMaterial.new()
	wf_smat.shader = load("res://shaders/waterfall.gdshader") as Shader
	wf_mesh.material_override = wf_smat
	add_child(wf_mesh)

	# 3. Soft Radial-Fade Animated Splash Pool Foam at the Plunge Basin (ZERO hard cylinder rim!)
	var splash := MeshInstance3D.new()
	var splane := PlaneMesh.new()
	splane.size = Vector2(4.4, 4.4)
	splash.mesh = splane
	splash.position = Vector3(bot_xz.x, bot_y + 0.04, bot_xz.y)
	splash.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var sp_smat := ShaderMaterial.new()
	sp_smat.shader = load("res://shaders/waterfall_splash.gdshader") as Shader
	splash.material_override = sp_smat
	add_child(splash)

	# 4. Soft Radial-Billboard Rising Waterfall Mist Particles (ZERO round sphere bubbles!)
	var mist := GPUParticles3D.new()
	mist.name = "WaterfallMist"
	mist.position = Vector3(bot_xz.x, bot_y + 0.30, bot_xz.y)
	mist.amount = 28
	mist.lifetime = 2.4
	mist.preprocess = 2.0
	mist.fixed_fps = 30
	mist.visibility_aabb = AABB(Vector3(-4.0, -1.0, -4.0), Vector3(8.0, 6.0, 8.0))

	var mp := ParticleProcessMaterial.new()
	mp.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
	mp.emission_sphere_radius = 1.10
	mp.direction = Vector3(0.0, 1.0, 0.20).normalized()
	mp.spread = 42.0
	mp.initial_velocity_min = 0.45
	mp.initial_velocity_max = 1.05
	mp.gravity = Vector3(0.0, 0.14, 0.0)
	mp.scale_min = 0.85
	mp.scale_max = 1.85

	var mgrad := Gradient.new()
	mgrad.set_offset(0, 0.0)
	mgrad.set_color(0, Color(0.95, 0.99, 1.0, 0.0))
	mgrad.add_point(0.28, Color(0.95, 0.99, 1.0, 0.28))
	mgrad.add_point(0.72, Color(0.92, 0.97, 1.0, 0.14))
	mgrad.set_offset(mgrad.get_point_count() - 1, 1.0)
	mgrad.set_color(mgrad.get_point_count() - 1, Color(0.90, 0.96, 1.0, 0.0))
	var mgrad_tex := GradientTexture1D.new()
	mgrad_tex.gradient = mgrad
	mp.color_ramp = mgrad_tex
	mist.process_material = mp

	# Soft radial falloff puff texture generated procedurally in memory
	var rtex := GradientTexture2D.new()
	rtex.width = 64
	rtex.height = 64
	rtex.fill = GradientTexture2D.FILL_RADIAL
	rtex.fill_from = Vector2(0.5, 0.5)
	rtex.fill_to = Vector2(0.5, 0.0)
	var rg := Gradient.new()
	rg.set_offset(0, 0.0)
	rg.set_color(0, Color(1.0, 1.0, 1.0, 0.85))
	rg.add_point(0.5, Color(1.0, 1.0, 1.0, 0.35))
	rg.set_offset(rg.get_point_count() - 1, 1.0)
	rg.set_color(rg.get_point_count() - 1, Color(1.0, 1.0, 1.0, 0.0))
	rtex.gradient = rg

	var puff := QuadMesh.new()
	puff.size = Vector2(1.35, 1.35)
	var puff_mat := StandardMaterial3D.new()
	puff_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	puff_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	puff_mat.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	puff_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	puff_mat.vertex_color_use_as_albedo = true
	puff_mat.albedo_texture = rtex
	puff.material = puff_mat
	mist.draw_pass_1 = puff
	add_child(mist)


# ---------------------------------------------------------------------------
# Golden Sunlit Pollen Motes across the 25x25 Continent
# ---------------------------------------------------------------------------
func _spawn_sunlit_pollen_motes() -> void:
	var pollen := GPUParticles3D.new()
	pollen.name = "SunlitPollenMotes"
	pollen.position = Vector3(0.0, 2.4, 0.0)
	pollen.amount = 140
	pollen.lifetime = 9.0
	pollen.preprocess = 6.0
	pollen.fixed_fps = 30
	pollen.visibility_aabb = AABB(Vector3(-55.0, -3.0, -45.0), Vector3(110.0, 14.0, 90.0))

	var pmat := ParticleProcessMaterial.new()
	pmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pmat.emission_box_extents = Vector3(42.0, 3.0, 34.0)
	pmat.direction = Vector3(0.65, 0.15, -0.35).normalized()
	pmat.spread = 35.0
	pmat.initial_velocity_min = 0.25
	pmat.initial_velocity_max = 0.55
	pmat.gravity = Vector3(0.04, 0.02, -0.02)
	pmat.scale_min = 0.65
	pmat.scale_max = 1.25

	var pgrad := Gradient.new()
	pgrad.set_offset(0, 0.0)
	pgrad.set_color(0, Color(1.0, 0.94, 0.62, 0.0))
	pgrad.add_point(0.25, Color(1.0, 0.93, 0.60, 0.60))
	pgrad.add_point(0.75, Color(1.0, 0.90, 0.52, 0.45))
	pgrad.set_offset(pgrad.get_point_count() - 1, 1.0)
	pgrad.set_color(pgrad.get_point_count() - 1, Color(1.0, 0.92, 0.58, 0.0))
	var pgrad_tex := GradientTexture1D.new()
	pgrad_tex.gradient = pgrad
	pmat.color_ramp = pgrad_tex
	pollen.process_material = pmat

	var mote := SphereMesh.new()
	mote.radius = 0.032
	mote.height = 0.064
	mote.radial_segments = 6
	mote.rings = 4
	var msmat := StandardMaterial3D.new()
	msmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	msmat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	msmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	msmat.vertex_color_use_as_albedo = true
	mote.material = msmat
	pollen.draw_pass_1 = mote
	add_child(pollen)

	# Subtle localized ground-mist wisps drifting gently in river valleys & mountain foothills (ZERO global veil!)
	var mist_spots: Array[Vector3] = [
		Vector3(_hex_center_xz(15, 6).x, 1.4, _hex_center_xz(15, 6).y),
		Vector3(_hex_center_xz(14, 15).x, 0.8, _hex_center_xz(14, 15).y),
		Vector3(_hex_center_xz(20, 19).x, 0.8, _hex_center_xz(20, 19).y),
	]
	var rtex := GradientTexture2D.new()
	rtex.width = 64
	rtex.height = 64
	rtex.fill = GradientTexture2D.FILL_RADIAL
	rtex.fill_from = Vector2(0.5, 0.5)
	rtex.fill_to = Vector2(0.5, 0.0)
	var rg := Gradient.new()
	rg.set_offset(0, 0.0)
	rg.set_color(0, Color(0.95, 0.98, 1.0, 0.38))
	rg.add_point(0.55, Color(0.92, 0.97, 1.0, 0.14))
	rg.set_offset(rg.get_point_count() - 1, 1.0)
	rg.set_color(rg.get_point_count() - 1, Color(0.92, 0.97, 1.0, 0.0))
	rtex.gradient = rg
	var wisp_quad := QuadMesh.new()
	wisp_quad.size = Vector2(6.5, 3.2)
	var wisp_mat := StandardMaterial3D.new()
	wisp_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	wisp_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	wisp_mat.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	wisp_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	wisp_mat.vertex_color_use_as_albedo = true
	wisp_mat.albedo_texture = rtex
	wisp_quad.material = wisp_mat

	for idx in range(mist_spots.size()):
		var vm := GPUParticles3D.new()
		vm.name = "ValleyMistWisp_%d" % idx
		vm.position = mist_spots[idx]
		vm.amount = 10
		vm.lifetime = 8.0
		vm.preprocess = 5.0
		vm.fixed_fps = 24
		vm.visibility_aabb = AABB(Vector3(-12.0, -2.0, -12.0), Vector3(24.0, 8.0, 24.0))
		var vmp := ParticleProcessMaterial.new()
		vmp.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
		vmp.emission_box_extents = Vector3(6.5, 0.6, 5.5)
		vmp.direction = Vector3(0.8, 0.08, 0.2).normalized()
		vmp.spread = 28.0
		vmp.initial_velocity_min = 0.18
		vmp.initial_velocity_max = 0.42
		vmp.gravity = Vector3.ZERO
		vmp.scale_min = 0.9
		vmp.scale_max = 1.6
		var vgrad := Gradient.new()
		vgrad.set_offset(0, 0.0)
		vgrad.set_color(0, Color(1.0, 1.0, 1.0, 0.0))
		vgrad.add_point(0.35, Color(0.95, 0.98, 1.0, 0.22))
		vgrad.add_point(0.75, Color(0.92, 0.96, 1.0, 0.14))
		vgrad.set_offset(vgrad.get_point_count() - 1, 1.0)
		vgrad.set_color(vgrad.get_point_count() - 1, Color(0.92, 0.96, 1.0, 0.0))
		var vgrad_tex := GradientTexture1D.new()
		vgrad_tex.gradient = vgrad
		vmp.color_ramp = vgrad_tex
		vm.process_material = vmp
		vm.draw_pass_1 = wisp_quad
		add_child(vm)


# ---------------------------------------------------------------------------
# Populate ALL 625 Hexes with 100% GPU-Instanced MultiMeshInstance3D Batches!
# ---------------------------------------------------------------------------
func _record_obstacle(gx: float, gz: float, radius: float, kind: String) -> void:
	_obstacles.append({"pos": Vector2(gx, gz), "r": radius, "kind": kind})


func _sample_hex_tree_cluster(cx: float, cz: float, target_count: int, max_radius: float, min_spacing: float, rng: RandomNumberGenerator) -> Array[Vector2]:
	var pts: Array[Vector2] = []
	for _attempt in range(target_count * 16):
		if pts.size() >= target_count:
			break
		var a := rng.randf_range(0.0, TAU)
		var rad := max_radius * sqrt(rng.randf())
		var gx := cx + cos(a) * rad
		var gz := cz + sin(a) * rad
		var gy := terrain_height(gx, gz)
		if gy < WATER_Y + 0.18 or terrain_slope(gx, gz) > 0.22:
			continue
		var p := Vector2(gx, gz)
		var ok := true
		for prev in pts:
			if p.distance_squared_to(prev) < min_spacing * min_spacing:
				ok = false
				break
		if ok:
			pts.append(p)
	return pts


func _populate_all_625_hex_biotopes() -> void:
	_obstacles.clear()
	_pond_reed_obs.clear()

	var mat_bark := _make_pbr_mat("tree_bark", 1.2, Color(0.86, 0.78, 0.68), 0.92, 1.35)
	var mat_birch_bark := StandardMaterial3D.new()
	mat_birch_bark.albedo_texture = _load_tex_abs(_shared_assets_root.path_join("foliage/bark_birch_diff.png"))
	mat_birch_bark.normal_enabled = true
	mat_birch_bark.normal_texture = _load_tex_abs(_shared_assets_root.path_join("foliage/bark_birch_nor.png"))
	mat_birch_bark.albedo_color = Color(1.06, 1.04, 1.00)
	mat_birch_bark.roughness = 0.80

	var mat_oak_leaf := _make_foliage_shader_mat("foliage/leaf_oak_diff.png", "foliage/leaf_oak_nor.png", Color(0.64, 0.84, 0.38), Color(0.24, 0.38, 0.12))
	var mat_autumn_birch_leaf := _make_foliage_shader_mat("foliage/leaf_birch_diff.png", "foliage/leaf_birch_nor.png", Color(1.16, 0.74, 0.24), Color(0.54, 0.32, 0.08))
	var mat_pine_leaf := _make_foliage_shader_mat("foliage/needle_pine_diff.png", "foliage/needle_pine_nor.png", Color(0.38, 0.64, 0.44), Color(0.12, 0.28, 0.16))
	var mat_jungle_leaf := _make_foliage_shader_mat("foliage/leaf_oak_diff.png", "foliage/leaf_oak_nor.png", Color(0.26, 0.68, 0.38), Color(0.14, 0.36, 0.16))
	var mat_swamp_leaf := _make_foliage_shader_mat("foliage/leaf_oak_diff.png", "foliage/leaf_oak_nor.png", Color(0.30, 0.52, 0.34), Color(0.10, 0.22, 0.14))

	var tree_mats := {
		"Mat_TreeBark": mat_bark,
		"Mat_BirchBark": mat_birch_bark,
		"Mat_FoliageOak": mat_oak_leaf,
		"Mat_FoliageBirch": mat_autumn_birch_leaf,
		"Mat_FoliagePine": mat_pine_leaf,
		"Mat_FoliageJungle": mat_jungle_leaf,
	}
	var swamp_mats := {
		"Mat_TreeBark": _make_pbr_mat("tree_bark", 1.2, Color(0.44, 0.48, 0.40), 0.95, 1.4),
		"Mat_FoliageOak": mat_swamp_leaf,
	}

	# True AAA PolyHaven Photogrammetry Rock Formations (ZERO smooth clay blobs, ZERO boxy cliff walls!)
	var peak_a_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("alpine_peak_ph_a.glb"))
	var peak_b_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("alpine_peak_ph_b.glb"))
	var peak_c_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("alpine_peak_ph_c.glb"))
	var cliff01_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coastal_cliff_01.glb"))
	var cliff02_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coastal_cliff_02.glb"))
	var rocks01_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coast_rocks_01.glb"))
	var rocks02_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coast_rocks_02.glb"))

	# Snow-capped dark-bronze/slate alpine photogrammetry peaks (Humankind-2 vertically fluted ridges!)
	var peak_a_mtn_mesh := _make_photogrammetry_rock_shader_from_mesh(peak_a_raw["mesh"], 1.0, Color(0.66, 0.62, 0.60))
	var peak_b_mtn_mesh := _make_photogrammetry_rock_shader_from_mesh(peak_b_raw["mesh"], 1.0, Color(0.68, 0.64, 0.61))
	var peak_c_mtn_mesh := _make_photogrammetry_rock_shader_from_mesh(peak_c_raw["mesh"], 1.0, Color(0.64, 0.60, 0.59))
	var rocks01_mtn_mesh := _make_photogrammetry_rock_shader_from_mesh(rocks01_raw["mesh"], 1.0, Color(0.70, 0.66, 0.64))

	# Warm ochre-copper striated canyon cliff walls for L1->L2 Sub-North steppe plateaus & waterfall gorge
	var cliff01_wall_mesh := _make_photogrammetry_rock_shader_from_mesh(cliff01_raw["mesh"], 0.0, Color(1.04, 0.78, 0.56))
	var cliff02_wall_mesh := _make_photogrammetry_rock_shader_from_mesh(cliff02_raw["mesh"], 0.0, Color(0.98, 0.74, 0.54))
	var rocks02_wall_mesh := _make_photogrammetry_rock_shader_from_mesh(rocks02_raw["mesh"], 0.0, Color(0.96, 0.76, 0.58))

	# Warm red-sandstone copper-terracotta photogrammetry cliff walls for Southern Desert Mesas!
	var cliff01_mesa_mesh := _make_photogrammetry_rock_shader_from_mesh(cliff01_raw["mesh"], 0.0, Color(1.24, 0.60, 0.32))
	var cliff02_mesa_mesh := _make_photogrammetry_rock_shader_from_mesh(cliff02_raw["mesh"], 0.0, Color(1.20, 0.56, 0.30))

	# High-Detail AAA PBR Materials for ALL 6 Natural 4X Resources
	var mat_gold_vein := StandardMaterial3D.new()
	mat_gold_vein.albedo_color = Color(0.955, 0.775, 0.220)
	mat_gold_vein.metallic = 0.94
	mat_gold_vein.roughness = 0.15
	mat_gold_vein.emission_enabled = true
	mat_gold_vein.emission = Color(0.96, 0.76, 0.20)
	mat_gold_vein.emission_energy_multiplier = 0.14

	var mat_quartz_seam := StandardMaterial3D.new()
	mat_quartz_seam.albedo_color = Color(0.94, 0.91, 0.84)
	mat_quartz_seam.metallic = 0.10
	mat_quartz_seam.roughness = 0.22

	var mat_marble_carrara := _make_pbr_mat("cliff_rock", 1.8, Color(0.96, 0.97, 0.99), 0.34, 0.65)
	var mat_marble_vein := StandardMaterial3D.new()
	mat_marble_vein.albedo_color = Color(0.64, 0.68, 0.75)
	mat_marble_vein.roughness = 0.38

	var mat_copper_patina := StandardMaterial3D.new()
	mat_copper_patina.albedo_color = Color(0.14, 0.78, 0.62)
	mat_copper_patina.metallic = 0.48
	mat_copper_patina.roughness = 0.34
	mat_copper_patina.emission_enabled = true
	mat_copper_patina.emission = Color(0.10, 0.62, 0.48)
	mat_copper_patina.emission_energy_multiplier = 0.14

	var mat_copper_metal := StandardMaterial3D.new()
	mat_copper_metal.albedo_color = Color(0.90, 0.46, 0.20)
	mat_copper_metal.metallic = 0.94
	mat_copper_metal.roughness = 0.18
	mat_copper_metal.emission_enabled = true
	mat_copper_metal.emission = Color(0.84, 0.38, 0.14)
	mat_copper_metal.emission_energy_multiplier = 0.14

	var mat_iron_ore := StandardMaterial3D.new()
	mat_iron_ore.albedo_color = Color(0.54, 0.60, 0.70)
	mat_iron_ore.metallic = 0.90
	mat_iron_ore.roughness = 0.24

	var mat_vine_bark := _make_pbr_mat("tree_bark", 1.4, Color(0.46, 0.30, 0.18), 0.88, 1.2)
	var mat_vine_leaf := _make_foliage_shader_mat(
		"foliage/leaf_oak_diff.png",
		"foliage/leaf_oak_nor.png",
		Color(0.56, 0.78, 0.28),
		Color(0.24, 0.38, 0.10)
	)
	var mat_grape_berry := StandardMaterial3D.new()
	mat_grape_berry.albedo_color = Color(0.32, 0.04, 0.20)
	mat_grape_berry.roughness = 0.22
	mat_grape_berry.metallic = 0.05
	mat_grape_berry.metallic_specular = 0.60

	var mat_palm_trunk := _make_pbr_mat("tree_bark", 1.6, Color(0.68, 0.54, 0.36), 0.88, 1.2)
	var mat_palm_frond := StandardMaterial3D.new()
	mat_palm_frond.albedo_color = Color(0.18, 0.62, 0.20)
	mat_palm_frond.roughness = 0.52
	mat_palm_frond.cull_mode = BaseMaterial3D.CULL_DISABLED

	# Extract ALL static meshes into MultiMesh templates
	var oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), tree_mats)
	var swamp_oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), swamp_mats)
	var birch_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_birch_detailed.glb"), tree_mats)
	var fir_info := _extract_mesh_and_aabb(_polyhaven_mesh_abs("fir_tree_01.glb"), tree_mats)
	var island_tree_info := _extract_mesh_and_aabb(_polyhaven_mesh_abs("island_tree_01.glb"))
	_configure_photogrammetry_foliage_mesh(island_tree_info["mesh"], ["leaves", "leaf", "twig"], Color(0.54, 0.96, 0.48))

	var palm_info := _extract_mesh_and_aabb(_local_mesh_abs("prop_palm_tree.glb"), {"Mat_PalmTrunk": mat_palm_trunk, "Mat_PalmFrond": mat_palm_frond})
	var ice_floe_info := _extract_mesh_and_aabb(_local_mesh_abs("prop_ice_floe.glb"))
	var iceberg_info := _extract_mesh_and_aabb(_local_mesh_abs("prop_iceberg.glb"))
	var dead_log_info := _extract_mesh_and_aabb(_local_mesh_abs("dead_tree_trunk_lod.glb"))

	var boulder_info := _extract_mesh_and_aabb(_polyhaven_mesh_abs("namaqualand_boulder_02.glb"))
	var fern_info := _extract_mesh_and_aabb(_local_mesh_abs("fern_aaa.glb"))
	var mat_fern_fast := StandardMaterial3D.new()
	mat_fern_fast.albedo_color = Color(0.16, 0.48, 0.16)
	mat_fern_fast.roughness = 0.65
	mat_fern_fast.cull_mode = BaseMaterial3D.CULL_DISABLED
	if fern_info["mesh"]:
		(fern_info["mesh"] as Mesh).surface_set_material(0, mat_fern_fast)

	# Sweeping Humankind-2 Vertically-Fluted Pyramidal Alpine Massif Ridge (ZERO spiky vertical pillars!)
	var ridge_inst := _instantiate_glb_abs(_local_mesh_abs("alpine_massif_ridge.glb"))
	var ridge_maps := _load_pbr_set("cliff_rock")
	var ridge_smat := ShaderMaterial.new()
	ridge_smat.shader = load("res://shaders/pbr_mountain_rock.gdshader") as Shader
	ridge_smat.set_shader_parameter("albedo_tex", ridge_maps.get("diff"))
	ridge_smat.set_shader_parameter("normal_tex", ridge_maps.get("nor_gl"))
	ridge_smat.set_shader_parameter("arm_tex", ridge_maps.get("rough"))
	ridge_smat.set_shader_parameter("rock_tint", Color(0.68, 0.63, 0.58))
	ridge_smat.set_shader_parameter("snow_color", Color(0.96, 0.98, 1.00))
	ridge_smat.set_shader_parameter("normal_depth", 1.38)
	ridge_smat.set_shader_parameter("snow_start_y", 3.6)
	ridge_smat.set_shader_parameter("snow_full_y", 5.8)
	ridge_smat.set_shader_parameter("snow_enabled", 1.0)
	ridge_smat.set_shader_parameter("base_moss_height", 1.9)
	_apply_material_map(ridge_inst, {"Mat_MountainRock": ridge_smat})
	add_child(ridge_inst)

	var gold_info := _extract_mesh_and_aabb(_local_mesh_abs("resource_gold_outcrop.glb"), {"Mat_GoldVein": mat_gold_vein, "Mat_QuartzSeam": mat_quartz_seam})
	var copper_info := _extract_mesh_and_aabb(_local_mesh_abs("resource_copper_iron_vein.glb"), {"Mat_CopperPatina": mat_copper_patina, "Mat_CopperBurnished": mat_copper_metal, "Mat_IronOre": mat_iron_ore})
	var marble_info := _extract_mesh_and_aabb(_local_mesh_abs("resource_marble_outcrop.glb"), {"Mat_MarbleCarrara": mat_marble_carrara, "Mat_MarbleVein": mat_marble_vein})
	var coral_info := _extract_mesh_and_aabb(_local_mesh_abs("resource_coral_reef.glb"))
	var wine_info := _extract_mesh_and_aabb(_local_mesh_abs("resource_grapevine.glb"), {"Mat_VineBark": mat_vine_bark, "Mat_VineLeaf": mat_vine_leaf, "Mat_GrapeBerry": mat_grape_berry})

	var grass_mesh: Mesh = _extract_mesh_and_aabb(_shared_mesh_abs("foliage_grass_clump.glb"))["mesh"]
	var flower_mesh: Mesh = _extract_mesh_and_aabb(_shared_mesh_abs("foliage_wildflower_clump.glb"))["mesh"]
	var wheat_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_wheat_clump.glb"))["mesh"]
	var reed_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_reed_clump.glb"))["mesh"]
	var lily_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_lily_pad.glb"))["mesh"]

	var grass_shader := load("res://shaders/grass_instanced.gdshader") as Shader
	var mat_grass := ShaderMaterial.new()
	mat_grass.shader = grass_shader
	mat_grass.set_shader_parameter("root_tint", Color(0.20, 0.38, 0.16))
	mat_grass.set_shader_parameter("tip_tint", Color(0.56, 0.74, 0.32))
	mat_grass.set_shader_parameter("backlight_color", Color(0.24, 0.40, 0.14))
	mat_grass.set_shader_parameter("wind_strength", 0.052)
	mat_grass.set_shader_parameter("gust_strength", 0.045)
	mat_grass.set_shader_parameter("is_flower_petal", false)

	var mat_petal := ShaderMaterial.new()
	mat_petal.shader = grass_shader
	mat_petal.set_shader_parameter("wind_strength", 0.052)
	mat_petal.set_shader_parameter("gust_strength", 0.045)
	mat_petal.set_shader_parameter("is_flower_petal", true)

	var mat_wheat := ShaderMaterial.new()
	mat_wheat.shader = grass_shader
	mat_wheat.set_shader_parameter("root_tint", Color(0.54, 0.36, 0.12))
	mat_wheat.set_shader_parameter("tip_tint", Color(0.88, 0.72, 0.28))
	mat_wheat.set_shader_parameter("backlight_color", Color(0.42, 0.30, 0.10))
	mat_wheat.set_shader_parameter("wind_strength", 0.075)
	mat_wheat.set_shader_parameter("gust_strength", 0.095)
	mat_wheat.set_shader_parameter("is_flower_petal", false)

	var mat_reed_blade := ShaderMaterial.new()
	mat_reed_blade.shader = grass_shader
	mat_reed_blade.set_shader_parameter("root_tint", Color(0.10, 0.32, 0.14))
	mat_reed_blade.set_shader_parameter("tip_tint", Color(0.34, 0.62, 0.22))
	mat_reed_blade.set_shader_parameter("backlight_color", Color(0.18, 0.38, 0.12))
	mat_reed_blade.set_shader_parameter("wind_strength", 0.060)
	mat_reed_blade.set_shader_parameter("gust_strength", 0.065)
	mat_reed_blade.set_shader_parameter("is_flower_petal", false)

	var mat_cattail := StandardMaterial3D.new()
	mat_cattail.albedo_color = Color(0.34, 0.16, 0.07)
	mat_cattail.roughness = 0.86

	var lily_shader := load("res://shaders/lily_bob.gdshader") as Shader
	var mat_lily_green := ShaderMaterial.new()
	mat_lily_green.shader = lily_shader
	mat_lily_green.set_shader_parameter("base_color", Color(0.12, 0.56, 0.22))
	mat_lily_green.set_shader_parameter("roughness_val", 0.28)
	mat_lily_green.set_shader_parameter("bob_amp", 0.018)

	var mat_lily_blossom := ShaderMaterial.new()
	mat_lily_blossom.shader = lily_shader
	mat_lily_blossom.set_shader_parameter("base_color", Color(1.0, 0.72, 0.84))
	mat_lily_blossom.set_shader_parameter("roughness_val", 0.42)
	mat_lily_blossom.set_shader_parameter("bob_amp", 0.018)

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

	# GPU-Instanced Transform Arrays for ALL 1,280 Hexes!
	var oak_xf: Array[Transform3D] = []
	var swamp_oak_xf: Array[Transform3D] = []
	var birch_xf: Array[Transform3D] = []
	var fir_xf: Array[Transform3D] = []
	var island_tree_xf: Array[Transform3D] = []
	var palm_xf: Array[Transform3D] = []
	var ice_floe_xf: Array[Transform3D] = []
	var iceberg_xf: Array[Transform3D] = []
	var dead_log_xf: Array[Transform3D] = []
	var boulder_xf: Array[Transform3D] = []
	var fern_xf: Array[Transform3D] = []
	var gold_xf: Array[Transform3D] = []
	var copper_xf: Array[Transform3D] = []
	var marble_xf: Array[Transform3D] = []
	var coral_xf: Array[Transform3D] = []
	var wine_xf: Array[Transform3D] = []
	var grass_xf: Array[Transform3D] = []
	var flower_xf: Array[Transform3D] = []
	var flower_colors: Array[Color] = []
	var wheat_xf: Array[Transform3D] = []
	var reed_xf: Array[Transform3D] = []
	var lily_xf: Array[Transform3D] = []

	# Real Photogrammetry Broad Alpine Mountain Peaks & L1->L2 Cliff Walls (Granite + Red-Sandstone Mesa!)
	var peak_a_mtn_xf: Array[Transform3D] = []
	var peak_b_mtn_xf: Array[Transform3D] = []
	var peak_c_mtn_xf: Array[Transform3D] = []
	var rocks01_mtn_xf: Array[Transform3D] = []
	var cliff01_wall_xf: Array[Transform3D] = []
	var cliff02_wall_xf: Array[Transform3D] = []
	var rocks02_wall_xf: Array[Transform3D] = []
	var cliff01_mesa_xf: Array[Transform3D] = []
	var cliff02_mesa_xf: Array[Transform3D] = []

	var fir_aabb: AABB = fir_info["aabb"]
	var fir_h := maxf(fir_aabb.size.y, 0.1)
	var isl_aabb: AABB = island_tree_info["aabb"]
	var isl_h := maxf(isl_aabb.size.y, 0.1)
	var log_aabb: AABB = dead_log_info["aabb"]
	var log_max := maxf(log_aabb.size.x, maxf(log_aabb.size.y, log_aabb.size.z))
	var log_off := Vector3(-(log_aabb.position.x + log_aabb.size.x * 0.5), -log_aabb.position.y, -(log_aabb.position.z + log_aabb.size.z * 0.5))

	var pa_sz: Vector3 = (peak_a_raw["aabb"] as AABB).size
	var pb_sz: Vector3 = (peak_b_raw["aabb"] as AABB).size
	var pc_sz: Vector3 = (peak_c_raw["aabb"] as AABB).size
	var c01_sz: Vector3 = (cliff01_raw["aabb"] as AABB).size
	var c02_sz: Vector3 = (cliff02_raw["aabb"] as AABB).size
	var r01_sz: Vector3 = (rocks01_raw["aabb"] as AABB).size
	var r02_sz: Vector3 = (rocks02_raw["aabb"] as AABB).size

	# Humankind-2 Vivid Wildflower Palette (Poppy Red, Lavender, Golden Buttercup, Sky Blue, Warm Cream!)
	var pastel_palette: Array[Color] = [
		Color(0.96, 0.24, 0.20),  # Vivid Poppy Red
		Color(0.64, 0.42, 1.00),  # Rich Lavender
		Color(1.00, 0.84, 0.14),  # Golden Buttercup
		Color(0.32, 0.76, 1.00),  # Cornflower Blue
		Color(1.00, 0.50, 0.72),  # Wild Rose Pink
		Color(1.00, 0.98, 0.88),  # Daisy Cream
	]

	var b_aabb: AABB = boulder_info["aabb"]
	var b_max := maxf(b_aabb.size.x, maxf(b_aabb.size.y, b_aabb.size.z))
	var b_off := Vector3(-(b_aabb.position.x + b_aabb.size.x * 0.5), -b_aabb.position.y, -(b_aabb.position.z + b_aabb.size.z * 0.5))

	var f_aabb: AABB = fern_info["aabb"]
	var f_max := maxf(f_aabb.size.x, maxf(f_aabb.size.y, f_aabb.size.z))
	var f_off := Vector3(-(f_aabb.position.x + f_aabb.size.x * 0.5), -f_aabb.position.y, -(f_aabb.position.z + f_aabb.size.z * 0.5))

	var rng := RandomNumberGenerator.new()
	rng.seed = 20261255

	for h in _hexes:
		var q := int(h["q"])
		var r := int(h["r"])
		var biome: String = h["biome"]
		var cx := float(h["center_xz"][0])
		var cz := float(h["center_xz"][1])

		match biome:
			"sunlit_river_ford":
				var ford_stones := [
					[cx - 1.05, cz - 0.50, 0.82],
					[cx - 0.28, cz - 0.10, 0.78],
					[cx + 0.42, cz + 0.28, 0.85],
					[cx + 1.12, cz + 0.70, 0.76],
				]
				for fs in ford_stones:
					var sx := float(fs[0])
					var sz := float(fs[1])
					var ext := float(fs[2])
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.15, bsc * 0.62, bsc * 1.05))
					boulder_xf.append(Transform3D(b_bas, Vector3(sx, WATER_Y - 0.16, sz) + b_bas * b_off))
					_record_obstacle(sx, sz, ext * 0.50 + 0.55, "ford_boulder")
				for i in range(5):
					var a := (float(i) / 5.0) * TAU + rng.randf_range(-0.2, 0.2)
					var gx := cx + cos(a) * rng.randf_range(1.55, 1.95)
					var gz := cz + sin(a) * rng.randf_range(1.55, 1.95)
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y - 0.05 and terrain_slope(gx, gz) < 0.25:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.05)), Vector3(gx, gy - 0.04, gz)))

			"arctic_sea_ice":
				# Floating flat angular glacial ice floes PLUS towering glowing cyan-base icebergs in the Arctic sea!
				if terrain_height(cx, cz) < WATER_Y - 0.35:
					if (q * 7 + r * 13) % 3 == 0:
						var floe_n := 2 if (q + r) % 2 == 0 else 1
						for k in range(floe_n):
							var fx := cx + rng.randf_range(-1.45, 1.45)
							var fz := cz + rng.randf_range(-1.45, 1.45)
							if terrain_height(fx, fz) < WATER_Y - 0.28:
								var fsc := rng.randf_range(0.95, 1.95)
								var fbas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(fsc * rng.randf_range(0.9, 1.35), rng.randf_range(0.65, 1.05), fsc * rng.randf_range(0.85, 1.25)))
								ice_floe_xf.append(Transform3D(fbas, Vector3(fx, WATER_Y + 0.02, fz)))
					if (q * 11 + r * 5) % 9 == 0 and terrain_height(cx, cz) < WATER_Y - 0.60:
						var bsc := rng.randf_range(1.15, 1.85)
						var bbas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc, bsc * rng.randf_range(0.95, 1.35), bsc * rng.randf_range(0.85, 1.15)))
						iceberg_xf.append(Transform3D(bbas, Vector3(cx + rng.randf_range(-0.6, 0.6), WATER_Y + 0.02, cz + rng.randf_range(-0.6, 0.6))))

			"arctic_snowfield":
				# Crisp Arctic snowfields with occasional frost-dusted boulders & lone taiga pines near southern edge
				if r >= 5 and (q + r) % 3 == 0:
					var p_pts := _sample_hex_tree_cluster(cx, cz, 2, 1.25, 0.75, rng)
					for pt in p_pts:
						var sc := rng.randf_range(2.1, 2.7) / fir_h
						fir_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * sc), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.08, pt.y)))
						_record_obstacle(pt.x, pt.y, 0.55, "arctic_pine")
				elif (q * 5 + r) % 4 == 0:
					var gx := cx + rng.randf_range(-1.1, 1.1)
					var gz := cz + rng.randf_range(-1.1, 1.1)
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.20 and terrain_slope(gx, gz) < 0.22:
						var ext := rng.randf_range(0.70, 1.10)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
						boulder_xf.append(Transform3D(b_bas, Vector3(gx, gy - ext * 0.24, gz) + b_bas * b_off))

			"glacial_lake":
				# Floating mini ice floes on the icy turquoise alpine lake!
				for k in range(2):
					var fx := cx + rng.randf_range(-0.85, 0.85)
					var fz := cz + rng.randf_range(-0.85, 0.85)
					if terrain_height(fx, fz) < WATER_Y - 0.20:
						var fsc := rng.randf_range(0.55, 0.95)
						ice_floe_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(fsc, 0.65, fsc * 0.85)), Vector3(fx, WATER_Y + 0.02, fz)))

			"alpine_massif":
				_record_obstacle(cx, cz, 2.55, "alpine_massif")
				# Subtle photogrammetry foothill crags integrated at the base of the sweeping fluted alpine ridge
				if (q + r) % 3 == 0:
					var bx := cx + rng.randf_range(-1.6, 1.6)
					var bz := cz + rng.randf_range(1.8, 3.2)
					var bw := rng.randf_range(5.5, 8.2)
					var bh := rng.randf_range(2.0, 3.2)
					var bd := rng.randf_range(4.8, 7.2)
					var scb := Vector3(bw / maxf(r01_sz.x, 0.1), bh / maxf(r01_sz.y, 0.1), bd / maxf(r01_sz.z, 0.1))
					rocks01_mtn_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(scb), Vector3(bx, terrain_height(bx, bz) - 0.85, bz)))

			"tundra_steppe":
				# Wind-swept ochre steppe grass tufts & weathered boulders
				for i in range(6):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.25 or terrain_slope(gx, gz) > 0.22:
						continue
					var sc := rng.randf_range(0.70, 0.98)
					wheat_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * 0.68, sc)), Vector3(gx, gy - 0.03, gz)))
				if (q * 3 + r) % 4 == 0:
					var bx := cx + rng.randf_range(-1.1, 1.1)
					var bz := cz + rng.randf_range(-1.1, 1.1)
					if terrain_slope(bx, bz) < 0.22:
						var ext := rng.randf_range(0.75, 1.15)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
						boulder_xf.append(Transform3D(b_bas, Vector3(bx, terrain_height(bx, bz) - ext * 0.24, bz) + b_bas * b_off))
						_record_obstacle(bx, bz, ext * 0.45 + 0.45, "steppe_boulder")

			"inland_lake":
				# Organic inland lake shorelines with subtle reed clumps & floating lilypads near shallow banks
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var gx := cx + cos(a) * rng.randf_range(1.2, 2.0)
					var gz := cz + sin(a) * rng.randf_range(1.2, 2.0)
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y - 0.14 and gy < WATER_Y + 0.18 and terrain_slope(gx, gz) < 0.24:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.08)), Vector3(gx, gy - 0.04, gz)))
				if (q + r) % 2 == 0 and terrain_height(cx, cz) < WATER_Y - 0.12:
					for k in range(3):
						var lx := cx + rng.randf_range(-1.1, 1.1)
						var lz := cz + rng.randf_range(-1.1, 1.1)
						if terrain_height(lx, lz) < WATER_Y - 0.12:
							lily_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.72, 1.05)), Vector3(lx, WATER_Y + 0.015, lz)))

			"desert_dunes":
				# Clean sun-baked golden & terracotta desert dunes with occasional sun-bleached desert crag stones
				if (q * 5 + r * 3) % 7 == 0:
					var bx := cx + rng.randf_range(-1.0, 1.0)
					var bz := cz + rng.randf_range(-1.0, 1.0)
					var gy := terrain_height(bx, bz)
					if gy > WATER_Y + 0.25 and terrain_slope(bx, bz) < 0.22:
						var ext := rng.randf_range(0.62, 0.95)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.1, bsc * 0.65, bsc))
						boulder_xf.append(Transform3D(b_bas, Vector3(bx, gy - ext * 0.22, bz) + b_bas * b_off))

			"desert_mesa":
				# Red-sandstone L2 desert mesa cap boulders
				for k in range(2):
					var bx := cx + rng.randf_range(-1.05, 1.05)
					var bz := cz + rng.randf_range(-1.05, 1.05)
					if terrain_slope(bx, bz) < 0.24:
						var ext := rng.randf_range(0.95, 1.45)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.15, bsc * 0.72, bsc))
						boulder_xf.append(Transform3D(b_bas, Vector3(bx, terrain_height(bx, bz) - ext * 0.24, bz) + b_bas * b_off))
						_record_obstacle(bx, bz, ext * 0.48 + 0.45, "mesa_boulder")

			"desert_river", "desert_oasis_lake":
				# Fertile green Nile banks & Palm-Fringed Desert Oasis Lakes!
				for i in range(5):
					var a := (float(i) / 5.0) * TAU + rng.randf_range(-0.32, 0.32)
					var rad := rng.randf_range(1.45, 2.25)
					var px := cx + cos(a) * rad
					var pz := cz + sin(a) * rad
					var py := terrain_height(px, pz)
					if py > WATER_Y + 0.14 and terrain_slope(px, pz) < 0.24:
						var psc := rng.randf_range(0.88, 1.24)
						palm_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * psc), Vector3(px, py - 0.08, pz)))
						_record_obstacle(px, pz, 0.55, "oasis_palm")
				for i in range(7):
					var a := rng.randf_range(0.0, TAU)
					var rad := rng.randf_range(1.25, 2.15)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y - 0.05 and gy < WATER_Y + 0.55 and terrain_slope(gx, gz) < 0.25:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.05)), Vector3(gx, gy - 0.04, gz)))

			"resource_copper_iron":
				var ore_spots := [
					[0.0, 0.0, 1.38, 35.0],
					[1.18, 0.62, 0.90, 155.0],
					[-1.08, -0.56, 0.86, 275.0],
				]
				for os in ore_spots:
					var ox := cx + float(os[0])
					var oz := cz + float(os[1])
					var osc := float(os[2])
					copper_xf.append(Transform3D(Basis(Vector3.UP, deg_to_rad(float(os[3]))).scaled(Vector3.ONE * osc), Vector3(ox, terrain_height(ox, oz) - 0.08, oz)))
					_record_obstacle(ox, oz, 0.78 * osc + 0.48, "copper_iron_outcrop")

			"resource_marble_outcrop":
				var m_spots := [
					[0.0, 0.0, 1.44, 18.0],
					[1.16, -0.55, 0.92, 132.0],
					[-1.05, 0.64, 0.88, 245.0],
				]
				for ms in m_spots:
					var ox := cx + float(ms[0])
					var oz := cz + float(ms[1])
					var osc := float(ms[2])
					marble_xf.append(Transform3D(Basis(Vector3.UP, deg_to_rad(float(ms[3]))).scaled(Vector3.ONE * osc), Vector3(ox, terrain_height(ox, oz) - 0.08, oz)))
					_record_obstacle(ox, oz, 0.82 * osc + 0.48, "marble_outcrop")

			"resource_wild_wheat":
				# Extra-dense sunlit golden wild wheat field (crisp 4X agricultural resource!)
				for i in range(22):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.92 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.18 or terrain_slope(gx, gz) > 0.22:
						continue
					var sc := rng.randf_range(0.95, 1.32)
					wheat_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.95, 1.22), sc)), Vector3(gx, gy - 0.03, gz)))

			"resource_coral_reef":
				# Vibrant coral reef clusters glowing beneath sparkling turquoise tropical shallows!
				for k in range(5):
					var a := (float(k) / 5.0) * TAU + rng.randf_range(-0.35, 0.35)
					var rad := 0.0 if k == 0 else rng.randf_range(0.85, 1.55)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					var csc := rng.randf_range(1.15, 1.65) if k == 0 else rng.randf_range(0.75, 1.15)
					coral_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * csc), Vector3(gx, maxf(gy, WATER_Y - 0.55) - 0.04, gz)))

			"alpine_meadow":
				for i in range(8):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.25 or terrain_slope(gx, gz) > 0.22:
						continue
					var sc := rng.randf_range(0.80, 1.15)
					var xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * sc), Vector3(gx, gy - 0.03, gz))
					if i < 3:
						flower_xf.append(xf)
						flower_colors.append(pastel_palette[flower_colors.size() % pastel_palette.size()])
					else:
						grass_xf.append(xf)
				if (q + r) % 3 == 0:
					var ba := rng.randf_range(0.0, TAU)
					var bx := cx + cos(ba) * 1.15
					var bz := cz + sin(ba) * 1.15
					if terrain_slope(bx, bz) < 0.22:
						var ext := rng.randf_range(0.65, 0.95)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
						boulder_xf.append(Transform3D(b_bas, Vector3(bx, terrain_height(bx, bz) - ext * 0.22, bz) + b_bas * b_off))
						_record_obstacle(bx, bz, ext * 0.45 + 0.45, "alpine_boulder")

			"golden_wheatfield":
				for i in range(14):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.80 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.20 or terrain_slope(gx, gz) > 0.22:
						continue
					var sc := rng.randf_range(0.82, 1.14)
					wheat_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.85, 1.10), sc)), Vector3(gx, gy - 0.03, gz)))

			"clear_pond_lilypad":
				for i in range(5):
					var a := rng.randf_range(0.0, TAU)
					var rad := rng.randf_range(0.18, 0.90)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					if terrain_height(gx, gz) < WATER_Y - 0.10:
						lily_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.15)), Vector3(gx, WATER_Y + 0.015, gz)))
				for i in range(6):
					var a := (float(i) / 6.0) * TAU + rng.randf_range(-0.22, 0.22)
					var rad := rng.randf_range(1.52, 1.92)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if terrain_slope(gx, gz) < 0.26:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.78, 1.08)), Vector3(gx, gy - 0.04, gz)))
						_pond_reed_obs.append({"pos": Vector2(gx, gz), "r": 0.42})
				var ba := rng.randf_range(0.0, TAU)
				var bx := cx + cos(ba) * 1.68
				var bz := cz + sin(ba) * 1.68
				if terrain_slope(bx, bz) < 0.25:
					var bsc := 0.78 / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
					boulder_xf.append(Transform3D(b_bas, Vector3(bx, terrain_height(bx, bz) - 0.20, bz) + b_bas * b_off))
					_record_obstacle(bx, bz, 0.42 + 0.55, "pond_boulder")

			"swamp_marsh":
				var swamp_pts := _sample_hex_tree_cluster(cx, cz, 5, 1.30, 0.54, rng)
				for pt in swamp_pts:
					var tilt := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.12, 0.12))
					swamp_oak_xf.append(Transform3D(tilt.scaled(Vector3.ONE * rng.randf_range(0.30, 0.37)), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.08, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.26 + 0.38, "swamp_tree")
				for i in range(6):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.08)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))

			"lush_jungle":
				var j_pts := _sample_hex_tree_cluster(cx, cz, 6 if (q + r) % 2 == 0 else 5, 1.40, 0.56, rng)
				for idx_j in range(j_pts.size()):
					var pt: Vector2 = j_pts[idx_j]
					if idx_j % 2 == 0:
						var target_h := rng.randf_range(1.75, 2.35)
						var sc := target_h / isl_h
						island_tree_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc * rng.randf_range(0.92, 1.08), sc, sc * rng.randf_range(0.92, 1.08))), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.08, pt.y)))
					else:
						var psc := rng.randf_range(0.76, 1.05)
						palm_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * psc), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.08, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.28 + 0.38, "jungle_tree")
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.48 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.24:
						var fsc := rng.randf_range(0.78, 1.12) / maxf(f_max, 0.001)
						var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
						fern_xf.append(Transform3D(f_bas, Vector3(gx, gy - 0.04, gz) + f_bas * f_off))

			"nordic_pine_forest":
				var pine_n := 7 if (q + r) % 2 == 0 else 6
				if (q * 3 + r) % 5 == 0:
					pine_n = 8
				var p_pts := _sample_hex_tree_cluster(cx, cz, pine_n, 1.42, 0.52, rng)
				for pt in p_pts:
					var target_h := rng.randf_range(1.90, 2.55)
					var sc := target_h / fir_h
					fir_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc * rng.randf_range(0.92, 1.08), sc, sc * rng.randf_range(0.92, 1.08))), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.08, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.26 + 0.36, "pine")

			"autumn_birch_grove":
				var b_pts := _sample_hex_tree_cluster(cx, cz, 7 if (q + r) % 2 == 0 else 6, 1.38, 0.50, rng)
				for pt in b_pts:
					var sc := rng.randf_range(0.30, 0.38)
					birch_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.94, 1.10), sc)), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.07, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.24 + 0.36, "birch")
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.65 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.22:
						grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.76, 1.05)), Vector3(gx, gy - 0.03, gz)))

			"oak_woodland":
				var o_pts := _sample_hex_tree_cluster(cx, cz, 7 if (q + r) % 2 == 0 else 6, 1.38, 0.52, rng)
				for pt in o_pts:
					var sc := rng.randf_range(0.30, 0.38)
					oak_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.94, 1.08), sc)), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.07, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.26 + 0.36, "oak")
				# Mossy dead logs & forest ferns for rich woodland detail!
				if (q + r) % 2 == 0 and log_max > 0.05:
					var lx := cx + rng.randf_range(-1.1, 1.1)
					var lz := cz + rng.randf_range(-1.1, 1.1)
					var ly := terrain_height(lx, lz)
					if ly > WATER_Y + 0.20 and terrain_slope(lx, lz) < 0.20:
						var lsc := rng.randf_range(0.95, 1.35) / log_max
						var lbas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * lsc)
						dead_log_xf.append(Transform3D(lbas, Vector3(lx, ly - 0.08, lz) + lbas * log_off))
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.65 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.22:
						if i < 2:
							var fsc := rng.randf_range(0.65, 0.92) / maxf(f_max, 0.001)
							var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
							fern_xf.append(Transform3D(f_bas, Vector3(gx, gy - 0.04, gz) + f_bas * f_off))
						else:
							grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.05)), Vector3(gx, gy - 0.03, gz)))

			"wildflower_meadow":
				for i in range(11):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.85 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.20 or terrain_slope(gx, gz) > 0.22:
						continue
					var sc := rng.randf_range(0.80, 1.18)
					var xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.88, 1.14), sc)), Vector3(gx, gy - 0.03, gz))
					if i < 5:
						flower_xf.append(xf)
						flower_colors.append(pastel_palette[flower_colors.size() % pastel_palette.size()])
					else:
						grass_xf.append(xf)

			"rocky_crag_outcrop":
				for i in range(2):
					var a := float(i) * PI + rng.randf_range(-0.5, 0.5)
					var rad := rng.randf_range(0.45, 1.05)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					if terrain_slope(gx, gz) > 0.26:
						continue
					var ext := rng.randf_range(1.05, 1.55)
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
					boulder_xf.append(Transform3D(b_bas, Vector3(gx, terrain_height(gx, gz) - ext * 0.24, gz) + b_bas * b_off))
					_record_obstacle(gx, gz, ext * 0.50 + 0.55, "crag_boulder")

			"reed_wetland":
				for i in range(8):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if terrain_slope(gx, gz) < 0.24:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.78, 1.12)), Vector3(gx, gy - 0.04, gz)))

			"resource_wine_vines":
				var vine_offsets := [
					[0.0, 0.0, 1.44],
					[1.10, 0.52, 1.22],
					[-1.08, 0.58, 1.24],
					[0.62, -1.02, 1.20],
					[-0.74, -0.92, 1.16],
				]
				for vo in vine_offsets:
					var vx := cx + float(vo[0])
					var vz := cz + float(vo[1])
					var vsc := float(vo[2])
					var v_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * vsc)
					wine_xf.append(Transform3D(v_bas, Vector3(vx, terrain_height(vx, vz) - 0.04, vz)))
					_record_obstacle(vx, vz, 0.62 * vsc + 0.42, "wine_vine")
				for i in range(6):
					var a := rng.randf_range(0.0, TAU)
					var rad := rng.randf_range(1.15, 1.85)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.24:
						grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.05)), Vector3(gx, gy - 0.03, gz)))

			"resource_gold_vein":
				var gold_spots := [
					[0.0, 0.0, 1.42, 22.0],
					[1.22, 0.68, 0.92, 145.0],
					[-1.12, -0.52, 0.88, 265.0],
				]
				for gs in gold_spots:
					var ox := cx + float(gs[0])
					var oz := cz + float(gs[1])
					var osc := float(gs[2])
					var g_bas := Basis(Vector3.UP, deg_to_rad(float(gs[3]))).scaled(Vector3.ONE * osc)
					gold_xf.append(Transform3D(g_bas, Vector3(ox, terrain_height(ox, oz) - 0.08, oz)))
					_record_obstacle(ox, oz, 0.80 * osc + 0.50, "gold_outcrop")
				var glint := GPUParticles3D.new()
				glint.name = "GoldVeinShimmer_%d_%d" % [q, r]
				glint.position = Vector3(cx, terrain_height(cx, cz) + 1.15, cz)
				glint.amount = 10
				glint.lifetime = 2.4
				glint.preprocess = 2.0
				glint.fixed_fps = 30
				var gmat := ParticleProcessMaterial.new()
				gmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
				gmat.emission_sphere_radius = 1.35
				gmat.direction = Vector3(0.0, 1.0, 0.0)
				gmat.spread = 22.0
				gmat.initial_velocity_min = 0.10
				gmat.initial_velocity_max = 0.28
				gmat.gravity = Vector3(0.0, 0.04, 0.0)
				gmat.scale_min = 0.65
				gmat.scale_max = 1.15
				var ggrad := Gradient.new()
				ggrad.set_offset(0, 0.0)
				ggrad.set_color(0, Color(1.0, 0.90, 0.42, 0.0))
				ggrad.add_point(0.35, Color(1.0, 0.86, 0.34, 0.85))
				ggrad.set_offset(ggrad.get_point_count() - 1, 1.0)
				ggrad.set_color(ggrad.get_point_count() - 1, Color(1.0, 0.80, 0.24, 0.0))
				var ggrad_tex := GradientTexture1D.new()
				ggrad_tex.gradient = ggrad
				gmat.color_ramp = ggrad_tex
				glint.process_material = gmat
				var gm := SphereMesh.new()
				gm.radius = 0.042
				gm.height = 0.084
				gm.radial_segments = 6
				gm.rings = 4
				var gms := StandardMaterial3D.new()
				gms.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
				gms.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
				gms.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
				gms.vertex_color_use_as_albedo = true
				gm.material = gms
				glint.draw_pass_1 = gm
				add_child(glint)

			"sandy_shore_cove", "river_valley":
				if (q + r) % 2 == 0:
					var a := rng.randf_range(0.0, TAU)
					var gx := cx + cos(a) * 1.35
					var gz := cz + sin(a) * 1.35
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.14 and terrain_slope(gx, gz) < 0.24:
						var ext := rng.randf_range(0.75, 1.12)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
						boulder_xf.append(Transform3D(b_bas, Vector3(gx, gy - ext * 0.24, gz) + b_bas * b_off))
						_record_obstacle(gx, gz, ext * 0.48 + 0.50, "shore_boulder")
				# Driftwood logs on beaches & tropical coastal palms!
				if biome == "sandy_shore_cove":
					if (q * 3 + r) % 4 == 0 and log_max > 0.05:
						var lx := cx + rng.randf_range(-1.1, 1.1)
						var lz := cz + rng.randf_range(-1.1, 1.1)
						var ly := terrain_height(lx, lz)
						if ly > WATER_Y + 0.12 and terrain_slope(lx, lz) < 0.20:
							var lsc := rng.randf_range(0.90, 1.28) / log_max
							var lbas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * lsc)
							dead_log_xf.append(Transform3D(lbas, Vector3(lx, ly - 0.08, lz) + lbas * log_off))
					if r >= 24 and (q + r) % 2 == 0:
						var px := cx + rng.randf_range(-0.9, 0.9)
						var pz := cz + rng.randf_range(-0.9, 0.9)
						var py := terrain_height(px, pz)
						if py > WATER_Y + 0.18 and terrain_slope(px, pz) < 0.22:
							palm_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.88, 1.18)), Vector3(px, py - 0.08, pz)))
							_record_obstacle(px, pz, 0.55, "beach_palm")

	# Add REAL 3D Photogrammetry Cliff Walls along steep L1->L2 plateau escarpments & waterfall gorge!
	var cliff_placed: Array[Vector2] = []
	for h in _hexes:
		var tier := int(h.get("tier", 0))
		if tier >= 1 and not (String(h["biome"]) in ["river_valley", "sunlit_river_ford", "clear_pond_lilypad", "alpine_massif"]):
			var cx := float(h["center_xz"][0])
			var cz := float(h["center_xz"][1])
			for k in range(3):
				var a := rng.randf_range(0.0, TAU)
				var gx := cx + cos(a) * rng.randf_range(1.2, 2.3)
				var gz := cz + sin(a) * rng.randf_range(1.2, 2.3)
				var gy := terrain_height(gx, gz)
				var sl := terrain_slope(gx, gz)
				if sl > 0.27 and gy > 0.32 and gy < 1.68:
					var p2 := Vector2(gx, gz)
					var too_close := false
					for prev in cliff_placed:
						if p2.distance_squared_to(prev) < 2.6 * 2.6:
							too_close = true
							break
					if too_close:
						continue
					cliff_placed.append(p2)
					var grad := _terrain_grad_xz(gx, gz)
					# Face cliff outward (downhill direction = -grad)
					var face_yaw := atan2(-grad.x, -grad.y) + rng.randf_range(-0.22, 0.22)
					var w_w := rng.randf_range(3.2, 4.8)
					var w_h := rng.randf_range(1.45, 2.15)
					var w_d := rng.randf_range(1.4, 2.2)
					var w_rot := Basis(Vector3.UP, face_yaw)
					var pick := cliff_placed.size() % 3
					var is_south_mesa := (gz > 40.0)
					if is_south_mesa:
						if pick % 2 == 0:
							var sc := Vector3(w_w / maxf(c02_sz.x, 0.1), w_h / maxf(c02_sz.y, 0.1), w_d / maxf(c02_sz.z, 0.1))
							cliff02_mesa_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.85, gz)))
						else:
							var sc := Vector3(w_w / maxf(c01_sz.x, 0.1), w_h / maxf(c01_sz.y, 0.1), w_d / maxf(c01_sz.z, 0.1))
							cliff01_mesa_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.85, gz)))
					elif pick == 0:
						var sc := Vector3(w_w / maxf(c02_sz.x, 0.1), w_h / maxf(c02_sz.y, 0.1), w_d / maxf(c02_sz.z, 0.1))
						cliff02_wall_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.85, gz)))
					elif pick == 1:
						var sc := Vector3(w_w / maxf(c01_sz.x, 0.1), w_h / maxf(c01_sz.y, 0.1), w_d / maxf(c01_sz.z, 0.1))
						cliff01_wall_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.85, gz)))
					else:
						var sc := Vector3(w_w * 0.85 / maxf(r02_sz.x, 0.1), w_h * 0.85 / maxf(r02_sz.y, 0.1), w_d * 1.15 / maxf(r02_sz.z, 0.1))
						rocks02_wall_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.65, gz)))

	# Dedicated photogrammetry cliff walls framing both flanks of the Northern Waterfall Gorge!
	var wf_top_arr: Array = _waterfall_info.get("top_xz", [])
	var wf_bot_arr: Array = _waterfall_info.get("bot_xz", [])
	var wf_top := Vector2(float(wf_top_arr[0]), float(wf_top_arr[1])) if wf_top_arr.size() == 2 else _hex_center_xz(15, 12)
	var wf_bot := Vector2(float(wf_bot_arr[0]), float(wf_bot_arr[1])) if wf_bot_arr.size() == 2 else _hex_center_xz(15, 13)
	var wf_mid := (wf_top + wf_bot) * 0.5
	var wf_dir := (wf_bot - wf_top).normalized()
	var wf_right := Vector2(-wf_dir.y, wf_dir.x)
	var wf_yaw := atan2(wf_dir.x, wf_dir.y)
	for side: float in [-1.0, 1.0]:
		var fpos: Vector2 = wf_mid + wf_right * (side * 2.15)
		var frot := Basis(Vector3.UP, wf_yaw + side * 0.35)
		var sc_f := Vector3(3.8 / maxf(c02_sz.x, 0.1), 2.35 / maxf(c02_sz.y, 0.1), 2.4 / maxf(c02_sz.z, 0.1))
		cliff02_wall_xf.append(Transform3D(frot.scaled(sc_f), Vector3(fpos.x, WATER_Y - 0.15, fpos.y)))
		var fpos2: Vector2 = wf_mid + wf_right * (side * 3.95) - wf_dir * 0.45
		var frot2 := Basis(Vector3.UP, wf_yaw + side * 0.15)
		var sc_f2 := Vector3(4.2 / maxf(c01_sz.x, 0.1), 2.15 / maxf(c01_sz.y, 0.1), 2.1 / maxf(c01_sz.z, 0.1))
		cliff01_wall_xf.append(Transform3D(frot2.scaled(sc_f2), Vector3(fpos2.x, WATER_Y - 0.10, fpos2.y)))

	# Emit ALL static meshes as GPU-Instanced MultiMeshInstance3D batches!
	_create_multimesh(peak_a_mtn_mesh, peak_a_mtn_xf, true)
	_create_multimesh(peak_b_mtn_mesh, peak_b_mtn_xf, true)
	_create_multimesh(peak_c_mtn_mesh, peak_c_mtn_xf, true)
	_create_multimesh(rocks01_mtn_mesh, rocks01_mtn_xf, true)
	_create_multimesh(cliff01_wall_mesh, cliff01_wall_xf, true)
	_create_multimesh(cliff02_wall_mesh, cliff02_wall_xf, true)
	_create_multimesh(rocks02_wall_mesh, rocks02_wall_xf, true)
	_create_multimesh(cliff01_mesa_mesh, cliff01_mesa_xf, true)
	_create_multimesh(cliff02_mesa_mesh, cliff02_mesa_xf, true)
	_create_multimesh(oak_info["mesh"], oak_xf, true)
	_create_multimesh(swamp_oak_info["mesh"], swamp_oak_xf, true)
	_create_multimesh(birch_info["mesh"], birch_xf, true)
	_create_multimesh(fir_info["mesh"], fir_xf, true)
	_create_multimesh(island_tree_info["mesh"], island_tree_xf, true)
	_create_multimesh(palm_info["mesh"], palm_xf, true)
	_create_multimesh(ice_floe_info["mesh"], ice_floe_xf, true)
	_create_multimesh(iceberg_info["mesh"], iceberg_xf, true)
	_create_multimesh(dead_log_info["mesh"], dead_log_xf, false)
	_create_multimesh(boulder_info["mesh"], boulder_xf, false)
	_create_multimesh(gold_info["mesh"], gold_xf, true)
	_create_multimesh(copper_info["mesh"], copper_xf, true)
	_create_multimesh(marble_info["mesh"], marble_xf, true)
	_create_multimesh(coral_info["mesh"], coral_xf, false)
	_create_multimesh(wine_info["mesh"], wine_xf, true)
	_create_multimesh(fern_info["mesh"], fern_xf, false)
	_create_multimesh(grass_mesh, grass_xf, false)
	_create_multimesh(flower_mesh, flower_xf, false, flower_colors)
	_create_multimesh(wheat_mesh, wheat_xf, false)
	_create_multimesh(reed_mesh, reed_xf, false)
	_create_multimesh(lily_mesh, lily_xf, false)


# ---------------------------------------------------------------------------
# Pure Wild Animated Nature (5 Crisp Wild Species — Spatially Separated, Collision-Free!)
# ---------------------------------------------------------------------------
func _make_wing_shader_mat(col: Color, use_inst_col: bool, speed: float, amp: float, root_x: float, rough: float = 0.55) -> ShaderMaterial:
	var smat := ShaderMaterial.new()
	smat.shader = load("res://shaders/wildlife_wing_flap.gdshader") as Shader
	smat.set_shader_parameter("base_color", col)
	smat.set_shader_parameter("use_instance_color", use_inst_col)
	smat.set_shader_parameter("flap_speed", speed)
	smat.set_shader_parameter("flap_amplitude", amp)
	smat.set_shader_parameter("wing_root_x", root_x)
	smat.set_shader_parameter("roughness_val", rough)
	return smat


func _create_dynamic_multimesh(mesh: Mesh, count: int, cast_shadows: bool = true, colors: Array[Color] = []) -> MultiMesh:
	if mesh == null or count <= 0:
		return null
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = not colors.is_empty()
	mm.mesh = mesh
	mm.instance_count = count
	for i in range(count):
		mm.set_instance_transform(i, Transform3D.IDENTITY)
		if mm.use_colors and i < colors.size():
			mm.set_instance_color(i, colors[i])
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadows else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mmi.custom_aabb = AABB(Vector3(-96.0, -4.0, -96.0), Vector3(192.0, 28.0, 192.0))
	add_child(mmi)
	return mm


func _hex_coords_by_biome(biomes: Array[String]) -> Array[Vector2i]:
	var out: Array[Vector2i] = []
	for h in _hexes:
		if biomes.has(String(h["biome"])):
			out.append(Vector2i(int(h["q"]), int(h["r"])))
	return out


func _can_claim_wildlife_hex(coord: Vector2i, species: String, occupied: Dictionary, min_other_sep: int = 2, min_same_sep: int = 2) -> bool:
	for k in occupied.keys():
		var other_coord: Vector2i = k
		var other_sp: String = occupied[k]
		var d := _hex_distance(coord, other_coord)
		if other_sp != species and d < min_other_sep:
			return false
		if other_sp == species and d < min_same_sep:
			return false
	return true


func _is_point_clear_of_obstacles(p: Vector2, extra_margin: float = 0.25) -> bool:
	for obs in _obstacles:
		var op: Vector2 = obs["pos"]
		var r: float = float(obs["r"]) + extra_margin
		if p.distance_squared_to(op) < r * r:
			return false
	return true


func _is_bunny_path_safe(home: Vector2, rad: float, hex_center: Vector2) -> bool:
	for s in range(32):
		var ang := (float(s) / 32.0) * TAU
		var p := Vector2(home.x + cos(ang) * rad, home.y + sin(ang) * rad * 0.82)
		if p.distance_to(hex_center) > 1.75:
			return false
		if terrain_height(p.x, p.y) < 0.18:
			return false
		if terrain_slope(p.x, p.y) > 0.20:
			return false
		if not _is_point_clear_of_obstacles(p, 0.25):
			return false
	return true


func _is_duck_path_safe(center: Vector2, rx: float, rz: float, figure8: bool) -> bool:
	for s in range(32):
		var ang := (float(s) / 32.0) * TAU
		var p: Vector2
		if figure8:
			p = Vector2(center.x + sin(ang) * rx, center.y + sin(ang * 2.0) * rz * 0.55)
		else:
			p = Vector2(center.x + cos(ang) * rx, center.y + sin(ang) * rz)
		if terrain_height(p.x, p.y) > WATER_Y - 0.14:
			return false
		if not _is_point_clear_of_obstacles(p, 0.25):
			return false
		for ro in _pond_reed_obs:
			var rp: Vector2 = ro["pos"]
			var rr: float = float(ro["r"])
			if p.distance_squared_to(rp) < rr * rr:
				return false
	return true


func _spawn_living_wildlife() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261299
	var occupied_hexes: Dictionary = {}

	# 1. Hopping Bunnies (12 bunnies across 6 separated open wildflower_meadow hexes)
	var mat_bunny_fur := StandardMaterial3D.new()
	mat_bunny_fur.albedo_color = Color(0.86, 0.68, 0.48)
	mat_bunny_fur.roughness = 0.84
	var bunny_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_bunny.glb"), {"Mat_BunnyFur": mat_bunny_fur})["mesh"]
	_bunny_agents.clear()
	var bunny_candidates: Array[Vector2i] = [Vector2i(13, 18), Vector2i(16, 17)]
	for c in _hex_coords_by_biome(["wildflower_meadow"]):
		if not bunny_candidates.has(c):
			bunny_candidates.append(c)
	var bunny_hexes: Array[Vector2i] = []
	for c in bunny_candidates:
		if bunny_hexes.size() >= 6:
			break
		if _can_claim_wildlife_hex(c, "bunny", occupied_hexes, 2, 3):
			occupied_hexes[c] = "bunny"
			bunny_hexes.append(c)
	for hc in bunny_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for _b in range(2):
			if _bunny_agents.size() >= 12:
				break
			var placed := false
			for _attempt in range(48):
				var off := Vector2(rng.randf_range(-0.95, 0.95), rng.randf_range(-0.95, 0.95))
				var rad := rng.randf_range(0.32, 0.54)
				var home := center + off
				if _is_bunny_path_safe(home, rad, center):
					_bunny_agents.append({
						"home": home, "hex": hc, "radius": rad,
						"speed": rng.randf_range(0.55, 0.82), "phase": rng.randf_range(0.0, TAU),
						"scale": rng.randf_range(1.02, 1.18),
					})
					placed = true
					break
			if not placed and _is_bunny_path_safe(center, 0.24, center):
				_bunny_agents.append({
					"home": center, "hex": hc, "radius": 0.24,
					"speed": 0.65, "phase": rng.randf_range(0.0, TAU), "scale": 1.08,
				})
	_bunny_mm = _create_dynamic_multimesh(bunny_mesh, _bunny_agents.size(), true)

	# 1b. Graceful Grazing Deer / Stags (10 deer across 5 separated temperate meadow & alpine meadow clearings!)
	var deer_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_deer.glb"))["mesh"]
	_deer_agents.clear()
	var deer_candidates: Array[Vector2i] = [Vector2i(14, 17), Vector2i(17, 19), Vector2i(10, 20)]
	for c in _hex_coords_by_biome(["wildflower_meadow", "alpine_meadow"]):
		if not deer_candidates.has(c):
			deer_candidates.append(c)
	var deer_hexes: Array[Vector2i] = []
	for c in deer_candidates:
		if deer_hexes.size() >= 5:
			break
		if _can_claim_wildlife_hex(c, "deer", occupied_hexes, 2, 3):
			occupied_hexes[c] = "deer"
			deer_hexes.append(c)
	for hc in deer_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for _d in range(2):
			if _deer_agents.size() >= 10:
				break
			var placed := false
			for _attempt in range(48):
				var off := Vector2(rng.randf_range(-0.85, 0.85), rng.randf_range(-0.85, 0.85))
				var rad := rng.randf_range(0.42, 0.68)
				var home := center + off
				if _is_bunny_path_safe(home, rad, center):
					_deer_agents.append({
						"home": home, "hex": hc, "radius": rad,
						"speed": rng.randf_range(0.24, 0.38), "phase": rng.randf_range(0.0, TAU),
						"scale": rng.randf_range(0.92, 1.12),
					})
					placed = true
					break
			if not placed and _is_bunny_path_safe(center, 0.30, center):
				_deer_agents.append({
					"home": center, "hex": hc, "radius": 0.30,
					"speed": 0.30, "phase": rng.randf_range(0.0, TAU), "scale": 1.0,
				})
	_deer_mm = _create_dynamic_multimesh(deer_mesh, _deer_agents.size(), true)

	# 1c. Trotting Red Foxes (8 foxes across 4 separated tundra_steppe & autumn_birch / meadow edge hexes!)
	var fox_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_fox.glb"))["mesh"]
	_fox_agents.clear()
	var fox_candidates: Array[Vector2i] = [Vector2i(18, 12), Vector2i(11, 13), Vector2i(19, 16)]
	for c in _hex_coords_by_biome(["tundra_steppe", "golden_wheatfield"]):
		if not fox_candidates.has(c):
			fox_candidates.append(c)
	var fox_hexes: Array[Vector2i] = []
	for c in fox_candidates:
		if fox_hexes.size() >= 4:
			break
		if _can_claim_wildlife_hex(c, "fox", occupied_hexes, 2, 3):
			occupied_hexes[c] = "fox"
			fox_hexes.append(c)
	for hc in fox_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for _f in range(2):
			if _fox_agents.size() >= 8:
				break
			var placed := false
			for _attempt in range(48):
				var off := Vector2(rng.randf_range(-0.85, 0.85), rng.randf_range(-0.85, 0.85))
				var rad := rng.randf_range(0.42, 0.66)
				var home := center + off
				if _is_bunny_path_safe(home, rad, center):
					_fox_agents.append({
						"home": home, "hex": hc, "radius": rad,
						"speed": rng.randf_range(0.44, 0.66), "phase": rng.randf_range(0.0, TAU),
						"scale": rng.randf_range(1.00, 1.18),
					})
					placed = true
					break
			if not placed and _is_bunny_path_safe(center, 0.28, center):
				_fox_agents.append({
					"home": center, "hex": hc, "radius": 0.28,
					"speed": 0.52, "phase": rng.randf_range(0.0, TAU), "scale": 1.08,
				})
	_fox_mm = _create_dynamic_multimesh(fox_mesh, _fox_agents.size(), true)

	# 2. Swimming Ducks across inland lakes & organic lilypad ponds!
	var duck_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_duck.glb"))["mesh"]
	_duck_agents.clear()
	var duck_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["clear_pond_lilypad", "inland_lake"]):
		if duck_hexes.size() >= 5:
			break
		if _can_claim_wildlife_hex(c, "duck", occupied_hexes, 2, 2):
			occupied_hexes[c] = "duck"
			duck_hexes.append(c)
	for hc in duck_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for idx in range(3):
			var rx := 0.52 + float(idx) * 0.14
			var rz := 0.44 + float(idx) * 0.12
			var fig8 := (idx == 0)
			while rx > 0.20 and not _is_duck_path_safe(center, rx, rz, fig8):
				rx *= 0.85
				rz *= 0.85
			if _is_duck_path_safe(center, rx, rz, fig8):
				_duck_agents.append({
					"center": center, "hex": hc, "rx": rx, "rz": rz, "figure8": fig8,
					"speed": 0.40 + float(idx) * 0.10, "phase": float(idx) * 2.1 + rng.randf_range(0.0, 0.5),
					"scale": rng.randf_range(1.22, 1.38),
				})
	_duck_mm = _create_dynamic_multimesh(duck_mesh, _duck_agents.size(), true)

	# 2b. Swimming Fish Shoals gliding through coral reefs, tropical lagoons, inland lakes & desert oasis lakes!
	var fish_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_fish.glb"))["mesh"]
	_fish_agents.clear()
	var fish_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["resource_coral_reef", "tropical_lagoon", "inland_lake", "desert_oasis_lake"]):
		if fish_hexes.size() >= 8:
			break
		if _can_claim_wildlife_hex(c, "fish", occupied_hexes, 2, 2):
			occupied_hexes[c] = "fish"
			fish_hexes.append(c)
	for hc in fish_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for k in range(5):
			_fish_agents.append({
				"center": center, "hex": hc,
				"rx": rng.randf_range(0.55, 1.25), "rz": rng.randf_range(0.45, 1.10),
				"speed": rng.randf_range(0.55, 0.92), "phase": float(k) * 1.25 + rng.randf_range(0.0, 0.5),
				"depth": rng.randf_range(0.10, 0.22),
				"scale": rng.randf_range(1.15, 1.55),
			})
	_fish_mm = _create_dynamic_multimesh(fish_mesh, _fish_agents.size(), false)

	# 3. Fluttering Pastel Butterflies across 6 separated golden plains / meadows
	var bfly_wing_mat := _make_wing_shader_mat(Color.WHITE, true, 18.0, 0.72, 0.012, 0.48)
	var bfly_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_butterfly.glb"), {"Mat_ButterflyWing": bfly_wing_mat})["mesh"]
	var bfly_palette: Array[Color] = [
		Color(1.00, 0.90, 0.28), Color(0.46, 0.84, 1.00),
		Color(1.00, 0.54, 0.72), Color(0.84, 0.62, 1.00),
	]
	var bfly_colors: Array[Color] = []
	_butterfly_agents.clear()
	var bfly_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["golden_wheatfield", "wildflower_meadow"]):
		if bfly_hexes.size() >= 6:
			break
		if _can_claim_wildlife_hex(c, "butterfly", occupied_hexes, 2, 4):
			occupied_hexes[c] = "butterfly"
			bfly_hexes.append(c)
	for hc in bfly_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for i in range(3):
			_butterfly_agents.append({
				"center": center, "hex": hc, "radius": rng.randf_range(0.80, 1.45),
				"height": rng.randf_range(0.75, 1.45), "speed": rng.randf_range(0.65, 1.05),
				"phase": rng.randf_range(0.0, TAU), "scale": rng.randf_range(1.42, 1.72),
			})
			bfly_colors.append(bfly_palette[bfly_colors.size() % bfly_palette.size()])
	_butterfly_mm = _create_dynamic_multimesh(bfly_mesh, _butterfly_agents.size(), false, bfly_colors)

	# 4. Hovering Turquoise Dragonflies across reed wetlands & marsh
	var dfly_wing_mat := _make_wing_shader_mat(Color(0.74, 0.98, 1.0), false, 34.0, 0.42, 0.015, 0.25)
	var dfly_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_dragonfly.glb"), {"Mat_DragonflyWing": dfly_wing_mat})["mesh"]
	_dragonfly_agents.clear()
	var dfly_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["reed_wetland", "swamp_marsh"]):
		if dfly_hexes.size() >= 4:
			break
		if _can_claim_wildlife_hex(c, "dragonfly", occupied_hexes, 2, 2):
			occupied_hexes[c] = "dragonfly"
			dfly_hexes.append(c)
	for hc in dfly_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for i in range(2):
			_dragonfly_agents.append({
				"center": center, "hex": hc, "radius": 0.85 + float(i) * 0.24,
				"height": 0.46 + float(i) * 0.20, "speed": 0.92 + float(i) * 0.20,
				"phase": float(i) * 2.1 + rng.randf_range(0.0, 0.4), "scale": rng.randf_range(1.32, 1.54),
			})
	_dragonfly_mm = _create_dynamic_multimesh(dfly_mesh, _dragonfly_agents.size(), false)

	# 5. Soaring Birds high over the 12-hex northern alpine range!
	var bird_wing_mat := _make_wing_shader_mat(Color(0.46, 0.34, 0.24), false, 4.8, 0.38, 0.055, 0.78)
	var bird_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_bird.glb"), {"Mat_BirdWing": bird_wing_mat})["mesh"]
	_bird_agents.clear()
	var bird_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["alpine_massif"]):
		if bird_hexes.size() >= 4:
			break
		if _can_claim_wildlife_hex(c, "bird", occupied_hexes, 2, 3):
			occupied_hexes[c] = "bird"
			bird_hexes.append(c)
	for i in range(10):
		var hc: Vector2i = bird_hexes[i % max(bird_hexes.size(), 1)]
		var center := _hex_center_xz(hc.x, hc.y)
		_bird_agents.append({
			"center": center, "hex": hc, "radius": rng.randf_range(6.5, 12.0),
			"altitude": rng.randf_range(10.0, 14.2), "speed": rng.randf_range(0.20, 0.30),
			"phase": float(i) * 0.72, "scale": rng.randf_range(1.60, 1.85),
		})
	_bird_mm = _create_dynamic_multimesh(bird_mesh, _bird_agents.size(), true)

	_wildlife_min_hex_sep = 99
	var occ_keys := occupied_hexes.keys()
	for i in range(occ_keys.size()):
		for j in range(i + 1, occ_keys.size()):
			var ka: Vector2i = occ_keys[i]
			var kb: Vector2i = occ_keys[j]
			if occupied_hexes[ka] != occupied_hexes[kb]:
				_wildlife_min_hex_sep = mini(_wildlife_min_hex_sep, _hex_distance(ka, kb))

	_wildlife_collisions = 0
	for a in _bunny_agents:
		var hc: Vector2i = a["hex"]
		if not _is_bunny_path_safe(a["home"], float(a["radius"]), _hex_center_xz(hc.x, hc.y)):
			_wildlife_collisions += 1
	for a in _deer_agents:
		var hc: Vector2i = a["hex"]
		if not _is_bunny_path_safe(a["home"], float(a["radius"]), _hex_center_xz(hc.x, hc.y)):
			_wildlife_collisions += 1
	for a in _fox_agents:
		var hc: Vector2i = a["hex"]
		if not _is_bunny_path_safe(a["home"], float(a["radius"]), _hex_center_xz(hc.x, hc.y)):
			_wildlife_collisions += 1
	for a in _duck_agents:
		if not _is_duck_path_safe(a["center"], float(a["rx"]), float(a["rz"]), bool(a["figure8"])):
			_wildlife_collisions += 1

	_wildlife_counts = {
		"bunnies": _bunny_agents.size(),
		"deer": _deer_agents.size(),
		"foxes": _fox_agents.size(),
		"ducks": _duck_agents.size(),
		"fish": _fish_agents.size(),
		"butterflies": _butterfly_agents.size(),
		"dragonflies": _dragonfly_agents.size(),
		"birds": _bird_agents.size(),
		"total": _bunny_agents.size() + _deer_agents.size() + _fox_agents.size() + _duck_agents.size() + _fish_agents.size() + _butterfly_agents.size() + _dragonfly_agents.size() + _bird_agents.size(),
	}


func _animate_living_world(delta: float) -> void:
	_sim_time += delta
	var t := _sim_time

	if _bunny_mm:
		for i in range(_bunny_agents.size()):
			var a: Dictionary = _bunny_agents[i]
			var home: Vector2 = a["home"]
			var rad: float = a["radius"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var ang := t * spd + ph
			var gx := home.x + cos(ang) * rad
			var gz := home.y + sin(ang) * rad * 0.82
			var vx := -sin(ang) * rad * spd
			var vz := cos(ang) * rad * 0.82 * spd
			var yaw := atan2(vx, vz)
			var hop_cycle := fmod(t * 1.45 + ph, 1.0)
			var hop_y := 0.0
			var sy := 1.0
			var sxz := 1.0
			var pitch := 0.0
			if hop_cycle < 0.62:
				var u := hop_cycle / 0.62
				hop_y = 4.0 * u * (1.0 - u) * 0.34
				sy = 1.0 + 0.16 * sin(u * PI)
				sxz = 1.0 / sqrt(sy)
				pitch = (0.5 - u) * 0.34
			else:
				var u := (hop_cycle - 0.62) / 0.38
				sy = 1.0 - 0.10 * sin(u * PI)
				sxz = 1.0 / sqrt(sy)
			var gy := maxf(terrain_height(gx, gz), 0.18) + hop_y
			var bas := Basis(Vector3.UP, yaw) * Basis(Vector3.RIGHT, pitch)
			bas = bas.scaled(Vector3(sc * sxz, sc * sy, sc * sxz))
			_bunny_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _deer_mm:
		for i in range(_deer_agents.size()):
			var a: Dictionary = _deer_agents[i]
			var home: Vector2 = a["home"]
			var rad: float = a["radius"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var ang := t * spd + ph
			var gx := home.x + cos(ang) * rad
			var gz := home.y + sin(ang) * rad * 0.85
			var vx := -sin(ang) * rad * spd
			var vz := cos(ang) * rad * 0.85 * spd
			var yaw := atan2(vx, vz)
			var step_bob := absf(sin(t * 2.2 + ph)) * 0.035
			var graze_pitch := 0.14 * maxf(0.0, sin(t * 0.55 + ph))
			var gy := maxf(terrain_height(gx, gz), 0.18) + step_bob
			var bas := (Basis(Vector3.UP, yaw) * Basis(Vector3.RIGHT, graze_pitch)).scaled(Vector3.ONE * sc)
			_deer_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _fox_mm:
		for i in range(_fox_agents.size()):
			var a: Dictionary = _fox_agents[i]
			var home: Vector2 = a["home"]
			var rad: float = a["radius"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var ang := t * spd + ph
			var gx := home.x + cos(ang) * rad
			var gz := home.y + sin(ang) * rad * 0.78
			var vx := -sin(ang) * rad * spd
			var vz := cos(ang) * rad * 0.78 * spd
			var yaw := atan2(vx, vz)
			var trot_bob := absf(sin(t * 4.2 + ph)) * 0.055
			var gy := maxf(terrain_height(gx, gz), 0.18) + trot_bob
			var bas := Basis(Vector3.UP, yaw).scaled(Vector3.ONE * sc)
			_fox_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _fish_mm:
		for i in range(_fish_agents.size()):
			var a: Dictionary = _fish_agents[i]
			var c: Vector2 = a["center"]
			var rx: float = a["rx"]
			var rz: float = a["rz"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var depth: float = a["depth"]
			var ang := t * spd + ph
			var gx := c.x + cos(ang) * rx
			var gz := c.y + sin(ang) * rz
			var vx := -sin(ang) * rx * spd
			var vz := cos(ang) * rz * spd
			var yaw := atan2(vx, vz) + sin(t * 6.5 + ph) * 0.12
			var gy := WATER_Y - depth + sin(t * 2.0 + ph) * 0.02
			var bas := Basis(Vector3.UP, yaw).scaled(Vector3.ONE * sc)
			_fish_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _duck_mm:
		for i in range(_duck_agents.size()):
			var a: Dictionary = _duck_agents[i]
			var c: Vector2 = a["center"]
			var rx: float = a["rx"]
			var rz: float = a["rz"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var ang := t * spd + ph
			var gx: float
			var gz: float
			var vx: float
			var vz: float
			if bool(a["figure8"]):
				gx = c.x + sin(ang) * rx
				gz = c.y + sin(ang * 2.0) * rz * 0.55
				vx = cos(ang) * rx * spd
				vz = cos(ang * 2.0) * rz * 1.10 * spd
			else:
				gx = c.x + cos(ang) * rx
				gz = c.y + sin(ang) * rz
				vx = -sin(ang) * rx * spd
				vz = cos(ang) * rz * spd
			var yaw := atan2(vx, vz)
			var bob := sin(t * 2.4 + ph) * 0.018
			var roll := cos(t * 1.8 + ph) * 0.055
			var bas := (Basis(Vector3.UP, yaw) * Basis(Vector3.FORWARD, roll)).scaled(Vector3.ONE * sc)
			_duck_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, WATER_Y + 0.01 + bob, gz)))

	if _butterfly_mm:
		for i in range(_butterfly_agents.size()):
			var a: Dictionary = _butterfly_agents[i]
			var c: Vector2 = a["center"]
			var rad: float = a["radius"]
			var h0: float = a["height"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var ang := t * spd + ph
			var gx := c.x + cos(ang) * rad + sin(ang * 2.3) * 0.24
			var gz := c.y + sin(ang) * rad * 0.85 + cos(ang * 1.9) * 0.24
			var vx := -sin(ang) * rad * spd + cos(ang * 2.3) * 0.24 * 2.3 * spd
			var vz := cos(ang) * rad * 0.85 * spd - sin(ang * 1.9) * 0.24 * 1.9 * spd
			var yaw := atan2(vx, vz)
			var gy := maxf(terrain_height(gx, gz), WATER_Y + 0.2) + h0 + sin(t * 3.2 + ph) * 0.24
			var bank := clampf(sin(ang * 2.0) * 0.22, -0.28, 0.28)
			var bas := (Basis(Vector3.UP, yaw) * Basis(Vector3.FORWARD, bank)).scaled(Vector3.ONE * sc)
			_butterfly_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _dragonfly_mm:
		for i in range(_dragonfly_agents.size()):
			var a: Dictionary = _dragonfly_agents[i]
			var c: Vector2 = a["center"]
			var rad: float = a["radius"]
			var h0: float = a["height"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var dart_ang := t * spd + 0.42 * sin(t * spd * 2.0 + ph) + ph
			var gx := c.x + cos(dart_ang) * rad
			var gz := c.y + sin(dart_ang * 1.5) * rad * 0.72
			var vx := -sin(dart_ang) * rad
			var vz := cos(dart_ang * 1.5) * rad * 1.08
			var yaw := atan2(vx, vz)
			var gy := maxf(terrain_height(gx, gz), WATER_Y) + h0 + sin(t * 4.2 + ph) * 0.12
			var bas := Basis(Vector3.UP, yaw).scaled(Vector3.ONE * sc)
			_dragonfly_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _bird_mm:
		for i in range(_bird_agents.size()):
			var a: Dictionary = _bird_agents[i]
			var c: Vector2 = a["center"]
			var rad: float = a["radius"]
			var alt: float = a["altitude"]
			var spd: float = a["speed"]
			var ph: float = a["phase"]
			var sc: float = a["scale"]
			var ang := t * spd + ph
			var gx := c.x + cos(ang) * rad
			var gz := c.y + sin(ang) * rad * 0.78
			var vx := -sin(ang) * rad * spd
			var vz := cos(ang) * rad * 0.78 * spd
			var yaw := atan2(vx, vz)
			var gy := alt + sin(t * 0.65 + ph) * 0.65
			var bank := 0.24
			var bas := (Basis(Vector3.UP, yaw) * Basis(Vector3.FORWARD, bank)).scaled(Vector3.ONE * sc)
			_bird_mm.set_instance_transform(i, Transform3D(bas, Vector3(gx, gy, gz)))

	if _selection_ring and _selection_ring.visible:
		var sm := _selection_ring.material_override as StandardMaterial3D
		if sm:
			sm.emission_energy_multiplier = 1.65 + 0.45 * sin(t * 3.4)


# ---------------------------------------------------------------------------
# Glowing Warm-Gold Hex Selection Ring & Terrain Raycast Picker
# ---------------------------------------------------------------------------
func _build_hex_selection_ring() -> void:
	_selection_ring = MeshInstance3D.new()
	_selection_ring.name = "HexSelectionRing"
	_selection_ring.visible = false
	_selection_ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(1.0, 0.88, 0.34)
	mat.emission_enabled = true
	mat.emission = Color(1.0, 0.80, 0.22)
	mat.emission_energy_multiplier = 1.85
	mat.roughness = 0.25
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	_selection_ring.material_override = mat
	add_child(_selection_ring)


func _select_hex(coord: Vector2i) -> void:
	if not _hex_grid.has(coord):
		return
	_selected_hex = coord
	var h: Dictionary = _hex_grid[coord]
	var cx := float(h["center_xz"][0])
	var cz := float(h["center_xz"][1])

	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var r_outer := HEX_RADIUS * 0.985
	var r_inner := HEX_RADIUS * 0.895
	var segs_per_edge := 4
	var outer_pts: Array[Vector3] = []
	var inner_pts: Array[Vector3] = []
	for e in range(6):
		var a0 := deg_to_rad(60.0 * float(e) - 30.0)
		var a1 := deg_to_rad(60.0 * float((e + 1) % 6) - 30.0)
		var p0o := Vector2(cx + cos(a0) * r_outer, cz + sin(a0) * r_outer)
		var p1o := Vector2(cx + cos(a1) * r_outer, cz + sin(a1) * r_outer)
		var p0i := Vector2(cx + cos(a0) * r_inner, cz + sin(a0) * r_inner)
		var p1i := Vector2(cx + cos(a1) * r_inner, cz + sin(a1) * r_inner)
		for s in range(segs_per_edge):
			var u := float(s) / float(segs_per_edge)
			var po := p0o.lerp(p1o, u)
			var pi := p0i.lerp(p1i, u)
			outer_pts.append(Vector3(po.x, maxf(terrain_height(po.x, po.y), WATER_Y) + 0.08, po.y))
			inner_pts.append(Vector3(pi.x, maxf(terrain_height(pi.x, pi.y), WATER_Y) + 0.08, pi.y))
	var n := outer_pts.size()
	for i in range(n):
		var j := (i + 1) % n
		st.set_normal(Vector3.UP)
		st.add_vertex(outer_pts[i])
		st.add_vertex(outer_pts[j])
		st.add_vertex(inner_pts[j])
		st.add_vertex(outer_pts[i])
		st.add_vertex(inner_pts[j])
		st.add_vertex(inner_pts[i])
	_selection_ring.mesh = st.commit()
	_selection_ring.visible = _interactive_mode or (hud_mode == "on")

	if _hud_tile_panel:
		var biome: String = String(h["biome"])
		var label_str: String = BIOME_LABELS.get(biome, biome.capitalize())
		var elev := float(h.get("elevation", 0.0))
		var tags: Array[String] = ["Höhe: %.2f m" % elev]
		if bool(h.get("has_river", false)):
			tags.append("Fluss · River")
		if bool(h.get("has_coast", false)):
			tags.append("Küste · Coast")
		_hud_tile_coord.text = "HEX (%d, %d)" % [coord.x, coord.y]
		_hud_tile_name.text = label_str
		_hud_tile_meta.text = "  ·  ".join(tags)
		_hud_tile_panel.visible = true


func _pick_hex_at_screen_pos(screen_pos: Vector2) -> void:
	var ro := cam.project_ray_origin(screen_pos)
	var rd := cam.project_ray_normal(screen_pos)
	if rd.y >= -0.01:
		return
	var prev_t := 0.5
	var hit_pos := Vector3.ZERO
	var found := false
	for step in range(1, 240):
		var t := float(step) * 0.90
		var p := ro + rd * t
		var gh := maxf(terrain_height(p.x, p.z), WATER_Y)
		if p.y <= gh:
			var lo := prev_t
			var hi := t
			for _b in range(6):
				var mid := 0.5 * (lo + hi)
				var mp := ro + rd * mid
				if mp.y <= maxf(terrain_height(mp.x, mp.z), WATER_Y):
					hi = mid
				else:
					lo = mid
			hit_pos = ro + rd * (0.5 * (lo + hi))
			found = true
			break
		prev_t = t
	if found:
		var coord := _world_to_hex(hit_pos.x, hit_pos.z)
		if coord.x >= 0 and coord.x < GRID_Q and coord.y >= 0 and coord.y < GRID_R:
			_select_hex(coord)


# ---------------------------------------------------------------------------
# Minimal Translucent Dark-Glass HUD
# ---------------------------------------------------------------------------
func _make_glass_style(radius: int = 12) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.08, 0.10, 0.13, 0.72)
	sb.border_color = Color(0.95, 0.84, 0.52, 0.34)
	sb.set_border_width_all(1)
	sb.set_corner_radius_all(radius)
	sb.content_margin_left = 14
	sb.content_margin_right = 14
	sb.content_margin_top = 10
	sb.content_margin_bottom = 10
	return sb


func _build_cozy_hud() -> void:
	_hud_layer = CanvasLayer.new()
	_hud_layer.name = "CozyHUD"
	add_child(_hud_layer)

	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hud_layer.add_child(root)

	var top_pill := PanelContainer.new()
	top_pill.add_theme_stylebox_override("panel", _make_glass_style(16))
	top_pill.anchor_left = 1.0
	top_pill.anchor_right = 1.0
	top_pill.anchor_top = 0.0
	top_pill.anchor_bottom = 0.0
	top_pill.offset_left = -760
	top_pill.offset_right = -18
	top_pill.offset_top = 16
	top_pill.offset_bottom = 54
	top_pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(top_pill)

	_hud_controls_label = Label.new()
	_hud_controls_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_hud_controls_label.add_theme_font_size_override("font_size", 14)
	_hud_controls_label.add_theme_color_override("font_color", Color(0.96, 0.94, 0.88))
	_hud_controls_label.text = "[G] Hex-Gitter · [1–6] Kamera (1 Kontinent · 2 Arktis · 3 Steppe/Gold · 4 Tal/Wein · 5 Tropen · 6 Wüste/Oase) · Maus: Schwenken/Drehen/Zoom · 60 FPS"
	top_pill.add_child(_hud_controls_label)

	_hud_tile_panel = PanelContainer.new()
	_hud_tile_panel.add_theme_stylebox_override("panel", _make_glass_style(14))
	_hud_tile_panel.anchor_left = 0.0
	_hud_tile_panel.anchor_right = 0.0
	_hud_tile_panel.anchor_top = 1.0
	_hud_tile_panel.anchor_bottom = 1.0
	_hud_tile_panel.offset_left = 20
	_hud_tile_panel.offset_right = 460
	_hud_tile_panel.offset_top = -114
	_hud_tile_panel.offset_bottom = -20
	_hud_tile_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hud_tile_panel.visible = false
	root.add_child(_hud_tile_panel)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 3)
	_hud_tile_panel.add_child(vbox)

	_hud_tile_coord = Label.new()
	_hud_tile_coord.add_theme_font_size_override("font_size", 12)
	_hud_tile_coord.add_theme_color_override("font_color", Color(0.98, 0.84, 0.44))
	vbox.add_child(_hud_tile_coord)

	_hud_tile_name = Label.new()
	_hud_tile_name.add_theme_font_size_override("font_size", 17)
	_hud_tile_name.add_theme_color_override("font_color", Color(0.98, 0.97, 0.94))
	vbox.add_child(_hud_tile_name)

	_hud_tile_meta = Label.new()
	_hud_tile_meta.add_theme_font_size_override("font_size", 13)
	_hud_tile_meta.add_theme_color_override("font_color", Color(0.78, 0.86, 0.92))
	vbox.add_child(_hud_tile_meta)


func _set_hud_visible(vis: bool) -> void:
	if _hud_layer:
		_hud_layer.visible = vis
	if _selection_ring and not vis:
		_selection_ring.visible = false


# ---------------------------------------------------------------------------
# Interactive Input Handling (25x25 Continent Pan/Orbit/Zoom Bounds)
# ---------------------------------------------------------------------------
func _unhandled_input(event: InputEvent) -> void:
	if not _interactive_mode:
		return

	if event is InputEventKey and event.pressed and not event.echo:
		var ke := event as InputEventKey
		match ke.keycode:
			KEY_G:
				_hex_grid_on = not _hex_grid_on
				_set_hex_grid(0.38 if _hex_grid_on else 0.0)
			KEY_1:
				_jump_interactive_preset("wide", false)
			KEY_2:
				_jump_interactive_preset("arctic", false)
			KEY_3:
				_jump_interactive_preset("steppe_gold", false)
			KEY_4:
				_jump_interactive_preset("valley_wine", false)
			KEY_5:
				_jump_interactive_preset("tropics", false)
			KEY_6:
				_jump_interactive_preset("desert_oasis", false)
			KEY_ESCAPE:
				get_tree().quit(0)

	elif event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				_lmb_down = true
				_lmb_press_pos = mb.position
				_lmb_dragged = false
			else:
				if _lmb_down and not _lmb_dragged:
					_pick_hex_at_screen_pos(mb.position)
				_lmb_down = false
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			_rmb_down = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_tgt_dist = clampf(_tgt_dist * 0.88, 7.0, 168.0)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_tgt_dist = clampf(_tgt_dist * 1.13, 7.0, 168.0)

	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if _lmb_down:
			if mm.position.distance_to(_lmb_press_pos) > 6.0:
				_lmb_dragged = true
			if _lmb_dragged:
				var pan_scale := _cam_dist * 0.00145
				var right := Vector3(cos(_cam_yaw), 0.0, -sin(_cam_yaw))
				var fwd := Vector3(-sin(_cam_yaw), 0.0, -cos(_cam_yaw))
				_tgt_target += (-right * mm.relative.x + fwd * mm.relative.y) * pan_scale
				_tgt_target.x = clampf(_tgt_target.x, -78.0, 78.0)
				_tgt_target.z = clampf(_tgt_target.z, -86.0, 86.0)
		elif _rmb_down:
			_tgt_yaw -= mm.relative.x * 0.0055
			_tgt_pitch = clampf(_tgt_pitch + mm.relative.y * 0.0045, deg_to_rad(20.0), deg_to_rad(72.0))


func _update_interactive_camera(delta: float) -> void:
	var pan_dir := Vector2.ZERO
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP): pan_dir.y += 1.0
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN): pan_dir.y -= 1.0
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT): pan_dir.x += 1.0
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT): pan_dir.x -= 1.0
	if pan_dir.length_squared() > 0.001:
		pan_dir = pan_dir.normalized()
		var spd := maxf(_cam_dist * 0.72, 10.0) * delta
		var right := Vector3(cos(_cam_yaw), 0.0, -sin(_cam_yaw))
		var fwd := Vector3(-sin(_cam_yaw), 0.0, -cos(_cam_yaw))
		_tgt_target += (right * pan_dir.x + fwd * pan_dir.y) * spd
		_tgt_target.x = clampf(_tgt_target.x, -78.0, 78.0)
		_tgt_target.z = clampf(_tgt_target.z, -86.0, 86.0)

	var k := 1.0 - exp(-9.5 * delta)
	_cam_target = _cam_target.lerp(_tgt_target, k)
	_cam_yaw = lerp_angle(_cam_yaw, _tgt_yaw, k)
	_cam_pitch = lerpf(_cam_pitch, _tgt_pitch, k)
	_cam_dist = lerpf(_cam_dist, _tgt_dist, k)
	_apply_interactive_camera_transform()

	_fps_accum += delta
	_fps_frames += 1
	if _fps_accum >= 0.35:
		_fps_display = float(_fps_frames) / maxf(_fps_accum, 0.001)
		_fps_accum = 0.0
		_fps_frames = 0
		if _hud_controls_label:
			var grid_txt := "AN" if _hex_grid_on else "AUS"
			_hud_controls_label.text = "[G] Hex-Gitter (%s) · [1–6] Kamera (32×40 Kontinent) · Maus: Schwenken / Drehen / Zoom · %d FPS" % [grid_txt, int(roundf(_fps_display))]


# ---------------------------------------------------------------------------
# Frame Loop (Fast 4-Still Capture + Interactive Mode)
# ---------------------------------------------------------------------------
func _process(delta: float) -> void:
	_animate_living_world(delta)

	if _interactive_mode:
		_update_interactive_camera(delta)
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
