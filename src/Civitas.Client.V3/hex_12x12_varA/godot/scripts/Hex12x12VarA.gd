extends Node3D

# Civitas 3 — Micro-Sprint #5 ("25x25 Continent Scale + Civ 7 / Humankind 2 AAA Polish + 45+ FPS GPU Instancing")
# 625 Pointy-Top Hexes, Cohesive Multi-Hex Landscape Formations, Smooth-Shaded PBR Sculpts,
# Animated Cliff Waterfall + Mist, Sun-Glinting Water, Drifting Cloud Shadows, Full MultiMesh GPU Instancing,
# 100% Pure Untouched Nature (human_structures = 0), Collision-Free Wildlife, and Zero-Leak Exit.

var shot_mode: String = "interactive"
var art_style: String = "pbr"
var hex_mode: String = "off"
var hud_mode: String = "auto"
var out_dir: String = ""
var auto_quit: bool = false

var cam: Camera3D
var _post_quad: MeshInstance3D = null
var _post_painterly_mat: ShaderMaterial = null
var _post_watercolor_mat: ShaderMaterial = null
var _pbr_cam_attrs: CameraAttributesPractical = null
var _pollen_particles: GPUParticles3D = null
var _birch_leaf_particles: GPUParticles3D = null
var _stone_ripples: Array[Vector4] = []
var sun: DirectionalLight3D
var world_env: WorldEnvironment
var terrain_smat: ShaderMaterial
var water_smat: ShaderMaterial
var upper_pool_smat: ShaderMaterial
var alpine_smat: ShaderMaterial
var _cliff_smats: Array[ShaderMaterial] = []
var _foliage_smats: Dictionary = {}
var hex_tint_lut_tex: ImageTexture
var coast_sdf_tex: ImageTexture
var terrain_heightmap_tex: ImageTexture

const ART_STYLE_NAMES := {
	"pbr": "Photorealistic Miniature PBR Diorama",
	"painterly": "Hand-Painted Oil-Brush Stylized (Malerisch)",
	"watercolor": "Illustrated Ink & Watercolor Cartography",
}

var _tex_cache: Dictionary = {}
var _glb_cache: Dictionary = {}
var _shared_assets_root: String = ""
var _hexes: Array = []
var _hex_grid: Dictionary = {}  # Vector2i(q, r) -> hex dict
var _hm_grid_n: int = 240
var _hm_half_x: float = 68.0
var _hm_half_z: float = 58.0
var _hm_data: PackedFloat32Array = PackedFloat32Array()
var _waterfall_info: Dictionary = {}
var _wine_hexes: Array = []
var _gold_hexes: Array = []

var _shots_queue: Array[Dictionary] = []
var _shot_idx: int = 0
var _phase: int = 0
var _frame_counter: int = 0
var _last_usec: int = 0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}

# Living pure-nature wildlife & obstacle collision avoidance state
var _sim_time: float = 0.0
var _wildlife_counts: Dictionary = {}
var _obstacles: Array[Dictionary] = []
var _pond_reed_obs: Array[Dictionary] = []
var _wildlife_collisions: int = 0
var _wildlife_min_hex_sep: int = 99

var _bunny_mm: MultiMesh = null
var _bunny_agents: Array[Dictionary] = []
var _duck_mm: MultiMesh = null
var _duck_agents: Array[Dictionary] = []
var _butterfly_mm: MultiMesh = null
var _butterfly_agents: Array[Dictionary] = []
var _dragonfly_mm: MultiMesh = null
var _dragonfly_agents: Array[Dictionary] = []
var _bird_mm: MultiMesh = null
var _bird_agents: Array[Dictionary] = []

# Interactive camera & hex picking state
var _interactive_mode: bool = true
var _hex_grid_on: bool = false
var _cam_target: Vector3 = Vector3(0.0, 1.2, 2.0)
var _cam_yaw: float = 0.25
var _cam_pitch: float = deg_to_rad(38.0)
var _cam_dist: float = 68.0
var _tgt_target: Vector3 = Vector3(0.0, 1.2, 2.0)
var _tgt_yaw: float = 0.25
var _tgt_pitch: float = deg_to_rad(38.0)
var _tgt_dist: float = 68.0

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

const GRID_Q: int = 25
const GRID_R: int = 25
const HEX_RADIUS: float = 2.6
const HEX_DX: float = 4.503332099679081
const HEX_DZ: float = 3.900000000000000
const HEX_X0: float = 55.16581822106874
const HEX_Z0: float = 46.80000000000000
const WATER_Y: float = -0.22
const WARMUP_FRAMES: int = 18
const SAMPLE_FRAMES: int = 36

const BIOME_LABELS := {
	"sunlit_river_ford": "Sonnige Flussfurt · Sunlit River Ford",
	"coastal_bay_water": "Türkisblaue Bucht · Coastal Bay Water",
	"river_valley": "Kristallklares Flusstal · River Valley",
	"alpine_massif": "Alpines Gebirgsmassiv · Connected Alpine Massif",
	"alpine_meadow": "Alpine Hochwiese · Alpine Highland Meadow",
	"golden_wheatfield": "Goldene Wildsteppe · Golden Mediterranean Plains",
	"clear_pond_lilypad": "Seerosen-Teich · Organic Lilypad Pond",
	"swamp_marsh": "Moosiges Smaragd-Moor · Emerald Swamp Marsh",
	"lush_jungle": "Tropischer Dschungel · Lush Tropical Cove",
	"nordic_pine_forest": "Nordischer Kiefernwald · Nordic Taiga Belt",
	"autumn_birch_grove": "Goldener Birkenhain · Autumn Birch Belt",
	"oak_woodland": "Sonniger Eichenwald · Sunlit Oak Woodland",
	"wildflower_meadow": "Blühende Wildblumenwiese · Wildflower Meadow",
	"rocky_crag_outcrop": "Moosige Felsformation · Rocky Crag Outcrop",
	"sandy_shore_cove": "Goldene Sandbucht · Golden Sandy Beach",
	"reed_wetland": "Schilf-Feuchtgebiet · Reed Wetland",
	"resource_wine_vines": "Wein-Vorkommen (Ressource) · Wild Grapevines",
	"resource_gold_vein": "Goldader (Ressource) · Gold Ore Vein",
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
	_apply_art_style(art_style)

	_telemetry = {
		"style": "Civitas 3 — 3-Style Render Pipeline (%s: %s) + 8 Micro-Details | 25x25 Continent" % [art_style, ART_STYLE_NAMES.get(art_style, "Photorealistic Miniature PBR Diorama")],
		"art_style_id": art_style,
		"art_style_name": ART_STYLE_NAMES.get(art_style, "Photorealistic Miniature PBR Diorama"),
		"godot_version": Engine.get_version_info().get("string", "4.7.2"),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"grid_dimensions": [GRID_Q, GRID_R],
		"hex_count": _hexes.size(),
		"human_structures": 0,
		"natural_resources": {"wine": _wine_hexes, "gold": _gold_hexes},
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
		_select_hex(Vector2i(12, 10))
		_animate_living_world(0.0)

	_last_usec = Time.get_ticks_usec()
	print("[Hex25x25VarA] Ready | %d pure-nature hexes | human_structures=0 | wildlife_collisions=%d | min_species_hex_sep=%d | obstacles=%d | wildlife=%s | mode=%s | GPU=%s" % [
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
		elif arg.begins_with("--art-style="):
			art_style = arg.split("=")[1].strip_edges().to_lower()
			if not ART_STYLE_NAMES.has(art_style):
				art_style = "pbr"
		elif arg.begins_with("--style="):
			var legacy := arg.split("=")[1].strip_edges().to_lower()
			if ART_STYLE_NAMES.has(legacy):
				art_style = legacy
			elif legacy == "d":
				art_style = "painterly"
			else:
				art_style = "pbr"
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
		shot_mode = "civitas108_stills"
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
			_wine_hexes = data["resources"].get("wine", [])
			_gold_hexes = data["resources"].get("gold", [])
		if data.has("heightmap") and data["heightmap"] is Dictionary:
			var hm: Dictionary = data["heightmap"]
			_hm_grid_n = int(hm.get("grid_n", 240))
			_hm_half_x = float(hm.get("half_x", 68.0))
			_hm_half_z = float(hm.get("half_z", 58.0))
			var hm_path := _local_mesh_abs(String(hm.get("file", "terrain_heightmap.bin")))
			var raw := FileAccess.get_file_as_bytes(hm_path)
			if raw.size() == (_hm_grid_n + 1) * (_hm_grid_n + 1) * 4:
				_hm_data = raw.to_float32_array()
				var hm_img := Image.create_from_data(_hm_grid_n + 1, _hm_grid_n + 1, false, Image.FORMAT_RF, raw)
				terrain_heightmap_tex = ImageTexture.create_from_image(hm_img)
			else:
				push_error("Heightmap size mismatch: %d bytes at %s" % [raw.size(), hm_path])
		if data.has("coast_sdf") and data["coast_sdf"] is Dictionary:
			var csdf: Dictionary = data["coast_sdf"]
			var sdf_w := int(csdf.get("width", 512))
			var sdf_h := int(csdf.get("height", 512))
			var sdf_path := _local_mesh_abs(String(csdf.get("file", "coast_sdf.bin")))
			var sdf_raw := FileAccess.get_file_as_bytes(sdf_path)
			if sdf_raw.size() == sdf_w * sdf_h * 4:
				var sdf_img := Image.create_from_data(sdf_w, sdf_h, false, Image.FORMAT_RF, sdf_raw)
				coast_sdf_tex = ImageTexture.create_from_image(sdf_img)
			else:
				push_error("Coast SDF size mismatch: %d bytes at %s" % [sdf_raw.size(), sdf_path])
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
	if shot_mode == "art_style_stills" or shot_mode == "style_compare" or shot_mode == "style_stills":
		_shots_queue = [
			{"key": "%s_wide" % art_style, "preset": "wide", "hex": false, "file": "civitas3-art-%s-wide.png" % art_style},
			{"key": "%s_tactical" % art_style, "preset": "tactical", "hex": true, "file": "civitas3-art-%s-tactical.png" % art_style},
			{"key": "%s_detail" % art_style, "preset": "detail", "hex": false, "file": "civitas3-art-%s-detail.png" % art_style},
		]
	elif shot_mode == "civitas108_stills" or shot_mode == "ms5_stills" or shot_mode == "ms5b_stills" or shot_mode == "all_stills":
		_shots_queue = [
			{"key": "wide_25x25", "preset": "wide", "hex": false, "file": "civitas3-108-wide-25x25.png"},
			{"key": "tactical_hex", "preset": "tactical", "hex": true, "file": "civitas3-108-tactical-hex.png"},
			{"key": "detail_valley", "preset": "detail", "hex": false, "file": "civitas3-108-detail-valley.png"},
			{"key": "alpine_close", "preset": "alpine_close", "hex": false, "file": "civitas3-108-alpine-close.png"},
		]
	else:
		var use_hex := (hex_mode == "on")
		var suffix := "-hex" if use_hex else ""
		var fname := "civitas3-art-%s-%s%s.png" % [art_style, shot_mode, suffix]
		_shots_queue = [
			{"key": "%s_%s%s" % [art_style, shot_mode, "_hex" if use_hex else ""], "preset": shot_mode, "hex": use_hex, "file": fname}
		]


func _set_hex_grid(opacity: float) -> void:
	if terrain_smat:
		terrain_smat.set_shader_parameter("hex_grid_opacity", opacity)
	if water_smat:
		water_smat.set_shader_parameter("hex_grid_opacity", opacity)


func _get_camera_preset(preset: String) -> Dictionary:
	var c_gold := _hex_center_xz(16, 9)
	var c_wine := _hex_center_xz(8, 12)
	var c_wf := _hex_center_xz(12, 6)
	var c_ford := _hex_center_xz(12, 10)
	var c_alp := _hex_center_xz(11, 2)
	var c_bay := _hex_center_xz(11, 16)
	match preset:
		"wide":
			# Full 25x25 articulated continent overview: southern bay, 3 offshore islets, 2 rivers, cliffs, 12-hex alpine range!
			return {
				"pos": Vector3(-16.0, 56.0, 88.0),
				"look": Vector3(0.0, 1.0, -2.0),
				"fov": 38.0,
			}
		"tactical":
			# Tactical hex view over central river valley, animated waterfall, Wine hillside & East Gold plateau!
			return {
				"pos": Vector3(c_ford.x - 10.5, 25.0, c_ford.y + 30.0),
				"look": Vector3(c_ford.x + 2.0, 1.2, c_ford.y - 6.0),
				"fov": 36.0,
			}
		"detail":
			# Loving hero valley micro-detail diorama: river bend with stepping stones & underwater caustics,
			# wet pebble shoals, mossy fallen log with woodland mushrooms & ferns, wild grapevines, autumn birches,
			# hopping bunnies, drifting golden leaves, and the foaming waterfall + 5-summit Alps in the background!
			return {
				"pos": Vector3(c_ford.x - 5.1, 3.85, c_ford.y + 6.4),
				"look": Vector3(c_ford.x - 0.15, 0.45, c_ford.y - 3.4),
				"fov": 38.0,
			}
		"hero":
			# Dramatic mid-close hero framing: 5-summit Alps, rocky waterfall gorge + plunge pool, northern taiga, valley & horizon ocean!
			return {
				"pos": Vector3(c_alp.x - 15.5, 16.0, c_alp.y + 34.5),
				"look": Vector3(c_alp.x + 2.5, 4.6, c_alp.y + 3.0),
				"fov": 38.0,
			}
		"alpine_close":
			# Close-up of sweeping 5-summit eroded Alpine Mountain Range + 2K PBR granite + snow couloirs + northern taiga!
			return {
				"pos": Vector3(c_alp.x - 14.0, 14.5, c_alp.y + 30.0),
				"look": Vector3(c_alp.x + 2.0, 5.8, c_alp.y + 0.5),
				"fov": 38.0,
			}
		"coast_valley":
			# Close-up of seamless wet-to-dry beaches, opaque Forward+ SSR water reflections, dense forest carpets, Wine & Gold!
			return {
				"pos": Vector3(c_bay.x - 14.5, 13.5, c_bay.y + 22.5),
				"look": Vector3(c_bay.x + 2.5, 0.8, c_bay.y - 12.0),
				"fov": 38.0,
			}
		"plateau_gold":
			return {
				"pos": Vector3(c_gold.x - 9.2, 6.8, c_gold.y + 9.8),
				"look": Vector3(c_gold.x + 0.3, 2.35, c_gold.y - 0.5),
				"fov": 36.0,
			}
		"valley_wine":
			return {
				"pos": Vector3(c_wine.x - 5.2, 6.2, c_wine.y + 8.8),
				"look": Vector3(lerpf(c_wine.x, c_wf.x, 0.32), 1.35, lerpf(c_wine.y, c_wf.y, 0.28)),
				"fov": 38.0,
			}
		_:
			return {
				"pos": Vector3(-16.0, 56.0, 88.0),
				"look": Vector3(0.0, 1.0, -2.0),
				"fov": 38.0,
			}


func _apply_shot_preset(spec: Dictionary) -> void:
	var preset: String = spec["preset"]
	var use_hex: bool = spec["hex"]
	_set_hex_grid(0.38 if use_hex else 0.0)
	var cp := _get_camera_preset(preset)
	cam.fov = float(cp["fov"])
	cam.position = cp["pos"]
	cam.look_at(cp["look"], Vector3.UP)
	_update_camera_dof((cp["pos"] as Vector3).distance_to(cp["look"] as Vector3))


func _jump_interactive_preset(preset: String, immediate: bool = false) -> void:
	var cp := _get_camera_preset(preset)
	var pos: Vector3 = cp["pos"]
	var look: Vector3 = cp["look"]
	var offset := pos - look
	var dist := clampf(offset.length(), 7.0, 118.0)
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
	_update_camera_dof(_cam_dist)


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
	var stride := _hm_grid_n + 1
	var fx := (gx + _hm_half_x) / (_hm_half_x * 2.0) * float(_hm_grid_n)
	var fz := (gz + _hm_half_z) / (_hm_half_z * 2.0) * float(_hm_grid_n)
	if fx <= 0.0 or fx >= float(_hm_grid_n) or fz <= 0.0 or fz >= float(_hm_grid_n):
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


func _make_photogrammetry_rock_shader_from_mesh(mesh: Mesh, snow_enabled: float, rock_tint: Color = Color(0.66, 0.61, 0.57)) -> Mesh:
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
		smat.set_shader_parameter("snow_enabled", snow_enabled)
		smat.set_shader_parameter("base_moss_height", 2.0 if snow_enabled > 0.5 else 0.75)
		_cliff_smats.append(smat)
		m_dup.surface_set_material(s, smat)
	return m_dup


func _make_wet_pebble_mesh(mesh: Mesh, rock_tint: Color = Color(0.84, 0.80, 0.74)) -> Mesh:
	if mesh == null:
		return null
	var m_dup := mesh.duplicate() as Mesh
	var fallback_maps := _load_pbr_set("cliff_rock")
	var wet_sh := load("res://shaders/pbr_wet_pebble.gdshader") as Shader
	for s in range(m_dup.get_surface_count()):
		var orig := m_dup.surface_get_material(s)
		var smat := ShaderMaterial.new()
		smat.shader = wet_sh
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
		smat.set_shader_parameter("water_level", WATER_Y)
		smat.set_shader_parameter("normal_depth", 1.15)
		m_dup.surface_set_material(s, smat)
	return m_dup


func _make_mossy_log_mesh(mesh: Mesh) -> Mesh:
	if mesh == null:
		return null
	var m_dup := mesh.duplicate() as Mesh
	var fallback_maps := _load_pbr_set("tree_bark")
	var log_sh := load("res://shaders/pbr_mossy_log.gdshader") as Shader
	for s in range(m_dup.get_surface_count()):
		var orig := m_dup.surface_get_material(s)
		var smat := ShaderMaterial.new()
		smat.shader = log_sh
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
		smat.set_shader_parameter("bark_tint", Color(0.92, 0.82, 0.70))
		smat.set_shader_parameter("moss_color", Color(0.24, 0.48, 0.14))
		smat.set_shader_parameter("moss_strength", 0.58)
		smat.set_shader_parameter("normal_depth", 1.35)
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

	sky_mat.sky_top_color = Color(0.18, 0.43, 0.74)
	sky_mat.sky_horizon_color = Color(0.74, 0.84, 0.91)
	sky_mat.sky_curve = 0.22
	sky_mat.sky_energy_multiplier = 0.94
	sky_mat.ground_bottom_color = Color(0.08, 0.22, 0.42)
	sky_mat.ground_horizon_color = Color(0.48, 0.68, 0.84)
	sky_mat.ground_curve = 0.08
	sky_mat.sun_angle_max = 18.0
	sky_mat.sun_curve = 0.12
	sky_mat.energy_multiplier = 0.95

	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY

	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.38, 0.54, 0.80)
	env.ambient_light_sky_contribution = 0.54
	env.ambient_light_energy = 0.36
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.95

	# Civitas #108 Sunlit Cartographic Diorama Forward+ Lighting: SSAO + SSIL + SSR
	env.ssao_enabled = true
	env.ssao_radius = 1.15
	env.ssao_intensity = 1.45
	env.ssao_power = 1.35
	env.ssao_detail = 0.60

	env.ssil_enabled = true
	env.ssil_radius = 4.2
	env.ssil_intensity = 0.48
	env.ssil_sharpness = 0.90

	env.ssr_enabled = true
	env.ssr_max_steps = 24
	env.ssr_fade_in = 0.15
	env.ssr_fade_out = 2.0
	env.ssr_depth_tolerance = 0.25

	env.glow_enabled = false

	# Depth-only horizon haze starting past the continent (170 m -> 620 m, ZERO milky veil!)
	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_DEPTH
	env.fog_depth_begin = 170.0
	env.fog_depth_end = 620.0
	env.fog_depth_curve = 1.55
	env.fog_density = 0.88
	env.fog_aerial_perspective = 0.22
	env.fog_light_color = Color(0.70, 0.83, 0.92)
	env.fog_sun_scatter = 0.22
	env.fog_sky_affect = 0.85

	env.adjustment_enabled = true
	env.adjustment_saturation = 1.10
	env.adjustment_contrast = 1.08
	env.adjustment_brightness = 1.00

	world_env.environment = env
	add_child(world_env)

	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.shadow_bias = 0.025
	sun.shadow_normal_bias = 1.15
	sun.shadow_blur = 0.85
	sun.directional_shadow_max_distance = 135.0
	sun.light_color = Color(1.0, 0.93, 0.80)
	sun.light_energy = 1.55
	sun.rotation_degrees = Vector3(-35.0, -44.0, 0.0)
	add_child(sun)


func _build_camera() -> void:
	cam = Camera3D.new()
	cam.near = 0.2
	cam.far = 950.0
	cam.current = true
	add_child(cam)

	# Subtle miniature tabletop Tilt-Shift DoF (used exclusively in Style 1: PBR)
	_pbr_cam_attrs = CameraAttributesPractical.new()
	_pbr_cam_attrs.dof_blur_far_enabled = true
	_pbr_cam_attrs.dof_blur_near_enabled = true
	_pbr_cam_attrs.dof_blur_amount = 0.038
	_pbr_cam_attrs.dof_blur_far_distance = 80.0
	_pbr_cam_attrs.dof_blur_far_transition = 45.0
	_pbr_cam_attrs.dof_blur_near_distance = 12.0
	_pbr_cam_attrs.dof_blur_near_transition = 8.0

	# Camera-child Fullscreen Post-Process Quad for Style 2 (Painterly Kuwahara) & Style 3 (Watercolor Ink)
	# render_priority = -100 so transparent waterfall, mist, pollen & falling birch leaves draw cleanly on top!
	_post_painterly_mat = ShaderMaterial.new()
	_post_painterly_mat.shader = load("res://shaders/post_painterly_kuwahara.gdshader") as Shader
	_post_painterly_mat.render_priority = -100

	_post_watercolor_mat = ShaderMaterial.new()
	_post_watercolor_mat.shader = load("res://shaders/post_watercolor_ink.gdshader") as Shader
	_post_watercolor_mat.render_priority = -100

	_post_quad = MeshInstance3D.new()
	_post_quad.name = "ArtStylePostQuad"
	var qm := QuadMesh.new()
	qm.size = Vector2(2.0, 2.0)
	_post_quad.mesh = qm
	_post_quad.position = Vector3(0.0, 0.0, -1.0)
	_post_quad.extra_cull_margin = 16384.0
	_post_quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_post_quad.visible = false
	cam.add_child(_post_quad)


func _update_camera_dof(focus_dist: float) -> void:
	if _pbr_cam_attrs == null:
		return
	var d := maxf(focus_dist, 4.0)
	_pbr_cam_attrs.dof_blur_far_distance = d * 1.48
	_pbr_cam_attrs.dof_blur_far_transition = maxf(d * 0.85, 8.0)
	_pbr_cam_attrs.dof_blur_near_distance = maxf(d * 0.45, 2.2)
	_pbr_cam_attrs.dof_blur_near_transition = maxf(d * 0.30, 1.8)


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
	if coast_sdf_tex:
		terrain_smat.set_shader_parameter("coast_sdf_tex", coast_sdf_tex)
	terrain_smat.set_shader_parameter("terrain_half_extents", Vector2(_hm_half_x, _hm_half_z))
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


func _build_radial_ocean_disc(max_radius: float = 850.0, radial_segs: int = 72, ring_count: int = 24) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rings: Array[float] = [0.0]
	for ir in range(1, ring_count + 1):
		var t := float(ir) / float(ring_count)
		# Dense concentric rings over the 25x25 continent (0..95m), expanding smoothly to 850m horizon
		var r := max_radius * pow(t, 2.35)
		rings.append(r)

	var center_v := Vector3.ZERO
	var center_uv := Vector2(0.5, 0.5)
	for iseg in range(radial_segs):
		var a0 := (float(iseg) / float(radial_segs)) * TAU
		var a1 := (float(iseg + 1) / float(radial_segs)) * TAU
		var r1 := rings[1]
		var p0 := Vector3(cos(a0) * r1, 0.0, sin(a0) * r1)
		var p1 := Vector3(cos(a1) * r1, 0.0, sin(a1) * r1)
		st.set_normal(Vector3.UP); st.set_uv(center_uv); st.add_vertex(center_v)
		st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + p0.x / (max_radius * 2.0), 0.5 + p0.z / (max_radius * 2.0))); st.add_vertex(p0)
		st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + p1.x / (max_radius * 2.0), 0.5 + p1.z / (max_radius * 2.0))); st.add_vertex(p1)

	for ir in range(1, ring_count):
		var r0 := rings[ir]
		var r1 := rings[ir + 1]
		for iseg in range(radial_segs):
			var a0 := (float(iseg) / float(radial_segs)) * TAU
			var a1 := (float(iseg + 1) / float(radial_segs)) * TAU
			var v00 := Vector3(cos(a0) * r0, 0.0, sin(a0) * r0)
			var v10 := Vector3(cos(a1) * r0, 0.0, sin(a1) * r0)
			var v01 := Vector3(cos(a0) * r1, 0.0, sin(a0) * r1)
			var v11 := Vector3(cos(a1) * r1, 0.0, sin(a1) * r1)
			st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + v00.x / (max_radius * 2.0), 0.5 + v00.z / (max_radius * 2.0))); st.add_vertex(v00)
			st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + v01.x / (max_radius * 2.0), 0.5 + v01.z / (max_radius * 2.0))); st.add_vertex(v01)
			st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + v11.x / (max_radius * 2.0), 0.5 + v11.z / (max_radius * 2.0))); st.add_vertex(v11)
			st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + v00.x / (max_radius * 2.0), 0.5 + v00.z / (max_radius * 2.0))); st.add_vertex(v00)
			st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + v11.x / (max_radius * 2.0), 0.5 + v11.z / (max_radius * 2.0))); st.add_vertex(v11)
			st.set_normal(Vector3.UP); st.set_uv(Vector2(0.5 + v10.x / (max_radius * 2.0), 0.5 + v10.z / (max_radius * 2.0))); st.add_vertex(v10)
	return st.commit()


func _build_water() -> void:
	var water := MeshInstance3D.new()
	water.mesh = _build_radial_ocean_disc(850.0, 72, 24)
	water.position = Vector3(0.0, WATER_Y, 0.0)
	water.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	water_smat = ShaderMaterial.new()
	water_smat.shader = load("res://shaders/pbr_river_water.gdshader") as Shader
	if terrain_heightmap_tex:
		water_smat.set_shader_parameter("terrain_heightmap_tex", terrain_heightmap_tex)
	water_smat.set_shader_parameter("hex_tint_lut", hex_tint_lut_tex)
	water_smat.set_shader_parameter("terrain_half_extents", Vector2(_hm_half_x, _hm_half_z))
	water_smat.set_shader_parameter("water_level", WATER_Y)
	water_smat.set_shader_parameter("shallow_color", Color(0.141, 0.616, 0.600))  # #249D99
	water_smat.set_shader_parameter("deep_color", Color(0.035, 0.173, 0.286))     # #092C49
	water_smat.set_shader_parameter("horizon_ocean", Color(0.025, 0.135, 0.245))
	water_smat.set_shader_parameter("foam_color", Color(0.92, 0.96, 0.98))
	water_smat.set_shader_parameter("depth_min", 0.14)
	water_smat.set_shader_parameter("depth_max", 2.45)
	water_smat.set_shader_parameter("foam_width", 0.11)
	water_smat.set_shader_parameter("water_roughness", 0.12)
	water_smat.set_shader_parameter("wave_strength", 0.20)
	water_smat.set_shader_parameter("sun_dir", (-sun.global_transform.basis.z).normalized() if sun else Vector3(0.56, 0.59, 0.58))
	water_smat.set_shader_parameter("cloud_shadow_strength", 0.22)
	water_smat.set_shader_parameter("hex_grid_opacity", 0.0)
	water.material_override = water_smat
	add_child(water)


func _build_waterfall() -> void:
	var top_arr: Array = _waterfall_info.get("top_xz", [])
	var bot_arr: Array = _waterfall_info.get("bot_xz", [])
	var top_xz := Vector2(float(top_arr[0]), float(top_arr[1])) if top_arr.size() == 2 else _hex_center_xz(12, 5)
	var bot_xz := Vector2(float(bot_arr[0]), float(bot_arr[1])) if bot_arr.size() == 2 else _hex_center_xz(12, 6)
	var top_y := float(_waterfall_info.get("top_y", 1.62))
	var bot_y := float(_waterfall_info.get("bot_y", WATER_Y))

	# 1. Upper L2 Highland River Pool feeding cleanly into the waterfall crest (animated water shader + sunken gorge channel)!
	var upper_c0 := _hex_center_xz(12, 4)
	var upper_c1 := top_xz
	var upper_mid := (upper_c0 + upper_c1) * 0.5
	var upper_len := upper_c0.distance_to(upper_c1) + 0.9
	var upper_dir := (upper_c1 - upper_c0).normalized()
	var upper_pool := MeshInstance3D.new()
	var uplane := PlaneMesh.new()
	uplane.size = Vector2(1.45, upper_len)
	uplane.subdivide_width = 8
	uplane.subdivide_depth = 14
	upper_pool.mesh = uplane
	upper_pool.position = Vector3(upper_mid.x, top_y - 0.16, upper_mid.y)
	upper_pool.rotation.y = atan2(upper_dir.x, upper_dir.y)
	upper_pool.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	upper_pool_smat = ShaderMaterial.new()
	upper_pool_smat.shader = load("res://shaders/pbr_river_water.gdshader") as Shader
	if terrain_heightmap_tex:
		upper_pool_smat.set_shader_parameter("terrain_heightmap_tex", terrain_heightmap_tex)
	upper_pool_smat.set_shader_parameter("hex_tint_lut", hex_tint_lut_tex)
	upper_pool_smat.set_shader_parameter("terrain_half_extents", Vector2(_hm_half_x, _hm_half_z))
	upper_pool_smat.set_shader_parameter("water_level", top_y - 0.12)
	upper_pool_smat.set_shader_parameter("shallow_color", Color(0.141, 0.616, 0.600))
	upper_pool_smat.set_shader_parameter("deep_color", Color(0.035, 0.173, 0.286))
	upper_pool_smat.set_shader_parameter("horizon_ocean", Color(0.025, 0.135, 0.245))
	upper_pool_smat.set_shader_parameter("foam_color", Color(0.92, 0.96, 0.98))
	upper_pool_smat.set_shader_parameter("depth_min", 0.04)
	upper_pool_smat.set_shader_parameter("depth_max", 0.85)
	upper_pool_smat.set_shader_parameter("foam_width", 0.14)
	upper_pool_smat.set_shader_parameter("water_roughness", 0.12)
	upper_pool_smat.set_shader_parameter("wave_strength", 0.24)
	upper_pool_smat.set_shader_parameter("flow_speed", 0.62)
	upper_pool_smat.set_shader_parameter("sun_dir", (-sun.global_transform.basis.z).normalized() if sun else Vector3(0.56, 0.59, 0.58))
	upper_pool_smat.set_shader_parameter("cloud_shadow_strength", 0.20)
	upper_pool_smat.set_shader_parameter("hex_grid_opacity", 0.0)
	upper_pool.material_override = upper_pool_smat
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
	wf_smat.render_priority = 10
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
	sp_smat.render_priority = 10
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
	puff_mat.render_priority = 10
	puff.material = puff_mat
	mist.draw_pass_1 = puff
	add_child(mist)


# ---------------------------------------------------------------------------
# Golden Sunlit Pollen Motes & Falling Autumn Birch Leaves
# ---------------------------------------------------------------------------
func _spawn_sunlit_pollen_motes() -> void:
	var pollen := GPUParticles3D.new()
	pollen.name = "SunlitPollenMotes"
	pollen.position = Vector3(0.0, 2.4, 0.0)
	pollen.amount = 160
	pollen.lifetime = 9.0
	pollen.preprocess = 6.0
	pollen.fixed_fps = 30
	pollen.visibility_aabb = AABB(Vector3(-55.0, -3.0, -45.0), Vector3(110.0, 14.0, 90.0))

	var pmat := ParticleProcessMaterial.new()
	pmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pmat.emission_box_extents = Vector3(40.0, 3.0, 32.0)
	pmat.direction = Vector3(0.65, 0.15, -0.35).normalized()
	pmat.spread = 35.0
	pmat.initial_velocity_min = 0.25
	pmat.initial_velocity_max = 0.55
	pmat.gravity = Vector3(0.04, 0.02, -0.02)
	pmat.scale_min = 0.72
	pmat.scale_max = 1.35

	var pgrad := Gradient.new()
	pgrad.set_offset(0, 0.0)
	pgrad.set_color(0, Color(1.0, 0.94, 0.62, 0.0))
	pgrad.add_point(0.25, Color(1.0, 0.93, 0.60, 0.68))
	pgrad.add_point(0.75, Color(1.0, 0.90, 0.52, 0.52))
	pgrad.set_offset(pgrad.get_point_count() - 1, 1.0)
	pgrad.set_color(pgrad.get_point_count() - 1, Color(1.0, 0.92, 0.58, 0.0))
	var pgrad_tex := GradientTexture1D.new()
	pgrad_tex.gradient = pgrad
	pmat.color_ramp = pgrad_tex
	pollen.process_material = pmat

	var mote := SphereMesh.new()
	mote.radius = 0.036
	mote.height = 0.072
	mote.radial_segments = 6
	mote.rings = 4
	var msmat := StandardMaterial3D.new()
	msmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	msmat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	msmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	msmat.vertex_color_use_as_albedo = true
	msmat.render_priority = 10
	mote.material = msmat
	pollen.draw_pass_1 = mote
	add_child(pollen)
	_pollen_particles = pollen

	# Micro-Detail #8: Drifting Golden Pollen & Falling Autumn Birch Leaves over Hero Valley & Birch Groves!
	var c_ford := _hex_center_xz(12, 10)
	var leaves := GPUParticles3D.new()
	leaves.name = "FallingBirchLeaves"
	leaves.position = Vector3(c_ford.x - 2.0, 3.6, c_ford.y + 0.8)
	leaves.amount = 110
	leaves.lifetime = 6.5
	leaves.preprocess = 5.0
	leaves.fixed_fps = 30
	leaves.visibility_aabb = AABB(Vector3(-22.0, -5.0, -18.0), Vector3(44.0, 12.0, 36.0))

	var lmat := ParticleProcessMaterial.new()
	lmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	lmat.emission_box_extents = Vector3(11.5, 2.2, 9.5)
	lmat.direction = Vector3(0.55, -0.45, 0.25).normalized()
	lmat.spread = 40.0
	lmat.initial_velocity_min = 0.35
	lmat.initial_velocity_max = 0.75
	lmat.gravity = Vector3(0.10, -0.18, 0.04)
	lmat.angular_velocity_min = -90.0
	lmat.angular_velocity_max = 90.0
	lmat.scale_min = 0.75
	lmat.scale_max = 1.45

	var lgrad := Gradient.new()
	lgrad.set_offset(0, 0.0)
	lgrad.set_color(0, Color(1.0, 0.78, 0.18, 0.0))
	lgrad.add_point(0.18, Color(1.0, 0.76, 0.16, 0.95))
	lgrad.add_point(0.68, Color(0.95, 0.58, 0.12, 0.90))
	lgrad.set_offset(lgrad.get_point_count() - 1, 1.0)
	lgrad.set_color(lgrad.get_point_count() - 1, Color(0.90, 0.48, 0.10, 0.0))
	var lgrad_tex := GradientTexture1D.new()
	lgrad_tex.gradient = lgrad
	lmat.color_ramp = lgrad_tex
	leaves.process_material = lmat

	# Crisp diamond/leaf-shaped autumn birch leaf quad
	var lst := SurfaceTool.new()
	lst.begin(Mesh.PRIMITIVE_TRIANGLES)
	var lw := 0.055
	var lh := 0.088
	lst.set_normal(Vector3.UP); lst.add_vertex(Vector3(0.0, 0.0, -lh))
	lst.set_normal(Vector3.UP); lst.add_vertex(Vector3(lw, 0.012, 0.0))
	lst.set_normal(Vector3.UP); lst.add_vertex(Vector3(0.0, 0.0, lh))
	lst.set_normal(Vector3.UP); lst.add_vertex(Vector3(0.0, 0.0, -lh))
	lst.set_normal(Vector3.UP); lst.add_vertex(Vector3(0.0, 0.0, lh))
	lst.set_normal(Vector3.UP); lst.add_vertex(Vector3(-lw, 0.012, 0.0))
	var leaf_mesh := lst.commit()
	var lsmat := StandardMaterial3D.new()
	lsmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	lsmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	lsmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	lsmat.vertex_color_use_as_albedo = true
	lsmat.render_priority = 10
	leaf_mesh.surface_set_material(0, lsmat)
	leaves.draw_pass_1 = leaf_mesh
	add_child(leaves)
	_birch_leaf_particles = leaves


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
	_foliage_smats["oak"] = mat_oak_leaf
	_foliage_smats["birch"] = mat_autumn_birch_leaf
	_foliage_smats["pine"] = mat_pine_leaf
	_foliage_smats["jungle"] = mat_jungle_leaf
	_foliage_smats["swamp"] = mat_swamp_leaf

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

	# Single Sweeping Eroded 5-Summit Alpine Mountain Range (`alpine_range_hero.glb`) with 2K PolyHaven `cliff_rock` triplanar PBR!
	var alpine_range_node := _instantiate_glb_abs(_local_mesh_abs("alpine_range_hero.glb"))
	var cliff_maps := _load_pbr_set("cliff_rock")
	alpine_smat = ShaderMaterial.new()
	alpine_smat.shader = load("res://shaders/pbr_mountain_rock.gdshader") as Shader
	alpine_smat.set_shader_parameter("albedo_tex", cliff_maps.get("diff"))
	alpine_smat.set_shader_parameter("normal_tex", cliff_maps.get("nor_gl"))
	alpine_smat.set_shader_parameter("arm_tex", cliff_maps.get("rough"))
	alpine_smat.set_shader_parameter("rock_tint", Color(0.58, 0.54, 0.52))
	alpine_smat.set_shader_parameter("snow_color", Color(0.95, 0.97, 1.00))
	alpine_smat.set_shader_parameter("triplanar_scale", 0.24)
	alpine_smat.set_shader_parameter("normal_depth", 1.35)
	alpine_smat.set_shader_parameter("snow_enabled", 1.0)
	alpine_smat.set_shader_parameter("base_moss_height", 3.2)
	_apply_material_map(alpine_range_node, {"Mat_MountainRock": alpine_smat})
	add_child(alpine_range_node)

	# True AAA PolyHaven Photogrammetry Cliff Walls & Foothill Boulders
	var cliff01_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coastal_cliff_01.glb"))
	var cliff02_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coastal_cliff_02.glb"))
	var rocks01_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coast_rocks_01.glb"))
	var rocks02_raw := _extract_mesh_and_aabb(_polyhaven_mesh_abs("coast_rocks_02.glb"))

	# Non-snow jagged photogrammetry cliff walls for L1->L2 plateau escarpments & waterfall gorge
	var cliff01_wall_mesh := _make_photogrammetry_rock_shader_from_mesh(cliff01_raw["mesh"], 0.0, Color(0.68, 0.65, 0.62))
	var cliff02_wall_mesh := _make_photogrammetry_rock_shader_from_mesh(cliff02_raw["mesh"], 0.0, Color(0.66, 0.63, 0.60))
	var rocks02_wall_mesh := _make_photogrammetry_rock_shader_from_mesh(rocks02_raw["mesh"], 0.0, Color(0.66, 0.64, 0.61))
	var rocks01_mtn_mesh := _make_photogrammetry_rock_shader_from_mesh(rocks01_raw["mesh"], 0.0, Color(0.62, 0.59, 0.57))

	# High-Detail AAA PBR Materials for Gold & Wine Resources (keep real photogrammetry rocks intact!)
	var mat_gold_vein := StandardMaterial3D.new()
	mat_gold_vein.albedo_color = Color(0.955, 0.775, 0.220)  # Rich metallic gold
	mat_gold_vein.metallic = 0.94
	mat_gold_vein.roughness = 0.15
	mat_gold_vein.emission_enabled = true
	mat_gold_vein.emission = Color(0.96, 0.76, 0.20)
	mat_gold_vein.emission_energy_multiplier = 0.14

	var mat_quartz_seam := StandardMaterial3D.new()
	mat_quartz_seam.albedo_color = Color(0.94, 0.91, 0.84)
	mat_quartz_seam.metallic = 0.10
	mat_quartz_seam.roughness = 0.22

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

	# Extract ALL static meshes into MultiMesh templates (100% real PolyHaven photogrammetry hero rocks & conifers!)
	var oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), tree_mats)
	var swamp_oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), swamp_mats)
	var birch_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_birch_detailed.glb"), tree_mats)

	var fir_info := _extract_mesh_and_aabb(_polyhaven_mesh_abs("fir_tree_01.glb"), tree_mats)

	var island_tree_info := _extract_mesh_and_aabb(_polyhaven_mesh_abs("island_tree_01.glb"))
	_configure_photogrammetry_foliage_mesh(island_tree_info["mesh"], ["leaves", "leaf", "twig"], Color(0.64, 0.96, 0.58))

	var boulder_info := _extract_mesh_and_aabb(_polyhaven_mesh_abs("namaqualand_boulder_02.glb"))
	var wet_pebble_a_mesh := _make_wet_pebble_mesh(boulder_info["mesh"], Color(0.84, 0.80, 0.74))
	var wet_pebble_b_mesh := _make_wet_pebble_mesh(rocks02_raw["mesh"], Color(0.76, 0.74, 0.70))
	var dead_log_info := _extract_mesh_and_aabb(_local_mesh_abs("dead_tree_trunk_lod.glb"))
	var mossy_log_mesh := _make_mossy_log_mesh(dead_log_info["mesh"])
	var mushroom_info := _extract_mesh_and_aabb(_local_mesh_abs("prop_mushrooms_cluster.glb"))
	var fern_info := _extract_mesh_and_aabb(_local_mesh_abs("fern_02_lod.glb"))
	_configure_photogrammetry_foliage_mesh(fern_info["mesh"], ["fern", "leaf"], Color(0.90, 1.00, 0.84))

	# Preserve real photogrammetry `boulder_02` material on Gold & Wine; only enhance gold/quartz/vine leaf/bark/grape slots!
	var gold_info := _extract_mesh_and_aabb(_local_mesh_abs("resource_gold_outcrop.glb"), {"Mat_GoldVein": mat_gold_vein, "Mat_QuartzSeam": mat_quartz_seam})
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
	_foliage_smats["grass"] = mat_grass
	_foliage_smats["wheat"] = mat_wheat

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

	# GPU-Instanced Transform Arrays for ALL 625 Hexes!
	var oak_xf: Array[Transform3D] = []
	var oak_colors: Array[Color] = []
	var swamp_oak_xf: Array[Transform3D] = []
	var birch_xf: Array[Transform3D] = []
	var birch_colors: Array[Color] = []
	var fir_xf: Array[Transform3D] = []
	var fir_colors: Array[Color] = []
	var island_tree_xf: Array[Transform3D] = []
	var boulder_xf: Array[Transform3D] = []
	var wet_pebble_a_xf: Array[Transform3D] = []
	var wet_pebble_b_xf: Array[Transform3D] = []
	var fallen_log_xf: Array[Transform3D] = []
	var mushroom_xf: Array[Transform3D] = []
	var fern_xf: Array[Transform3D] = []
	_stone_ripples.clear()
	var gold_xf: Array[Transform3D] = []
	var wine_xf: Array[Transform3D] = []
	var grass_xf: Array[Transform3D] = []
	var flower_xf: Array[Transform3D] = []
	var flower_colors: Array[Color] = []
	var wheat_xf: Array[Transform3D] = []
	var reed_xf: Array[Transform3D] = []
	var lily_xf: Array[Transform3D] = []

	# Photogrammetry Foothill Boulders & L1->L2 Cliff Walls
	var rocks01_mtn_xf: Array[Transform3D] = []
	var cliff01_wall_xf: Array[Transform3D] = []
	var cliff02_wall_xf: Array[Transform3D] = []
	var rocks02_wall_xf: Array[Transform3D] = []

	var fir_aabb: AABB = fir_info["aabb"]
	var fir_h := maxf(fir_aabb.size.y, 0.1)
	var isl_aabb: AABB = island_tree_info["aabb"]
	var isl_h := maxf(isl_aabb.size.y, 0.1)

	var c01_sz: Vector3 = (cliff01_raw["aabb"] as AABB).size
	var c02_sz: Vector3 = (cliff02_raw["aabb"] as AABB).size
	var r01_sz: Vector3 = (rocks01_raw["aabb"] as AABB).size
	var r02_sz: Vector3 = (rocks02_raw["aabb"] as AABB).size

	var pastel_palette: Array[Color] = [
		Color(1.00, 0.56, 0.74),
		Color(0.46, 0.80, 1.00),
		Color(1.00, 0.88, 0.24),
		Color(0.82, 0.58, 1.00),
		Color(1.00, 0.99, 0.92),
	]

	var b_aabb: AABB = boulder_info["aabb"]
	var b_max := maxf(b_aabb.size.x, maxf(b_aabb.size.y, b_aabb.size.z))
	var b_off := Vector3(-(b_aabb.position.x + b_aabb.size.x * 0.5), -b_aabb.position.y, -(b_aabb.position.z + b_aabb.size.z * 0.5))

	var f_aabb: AABB = fern_info["aabb"]
	var f_max := maxf(f_aabb.size.x, maxf(f_aabb.size.y, f_aabb.size.z))
	var f_off := Vector3(-(f_aabb.position.x + f_aabb.size.x * 0.5), -f_aabb.position.y, -(f_aabb.position.z + f_aabb.size.z * 0.5))

	var log_aabb: AABB = dead_log_info["aabb"]
	var log_max := maxf(log_aabb.size.x, maxf(log_aabb.size.y, log_aabb.size.z))
	var log_off := Vector3(-(log_aabb.position.x + log_aabb.size.x * 0.5), -log_aabb.position.y, -(log_aabb.position.z + log_aabb.size.z * 0.5))

	var r02_aabb: AABB = rocks02_raw["aabb"]
	var r02_max := maxf(r02_aabb.size.x, maxf(r02_aabb.size.y, r02_aabb.size.z))
	var r02_off := Vector3(-(r02_aabb.position.x + r02_aabb.size.x * 0.5), -r02_aabb.position.y, -(r02_aabb.position.z + r02_aabb.size.z * 0.5))

	var m_aabb: AABB = mushroom_info["aabb"]
	var m_off := Vector3(-(m_aabb.position.x + m_aabb.size.x * 0.5), -m_aabb.position.y, -(m_aabb.position.z + m_aabb.size.z * 0.5))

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
					var ext := float(fs[2]) * 1.18
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.15, bsc * 0.92, bsc * 1.05))
					wet_pebble_a_xf.append(Transform3D(b_bas, Vector3(sx, WATER_Y - 0.12, sz) + b_bas * b_off))
					_record_obstacle(sx, sz, ext * 0.50 + 0.55, "ford_boulder")
					if _stone_ripples.size() < 16:
						_stone_ripples.append(Vector4(sx, sz, ext * 0.36, 1.0))
				# Micro-Detail #1: Clustered submerged & shoreline river pebble shoals around the sunlit ford!
				for pi in range(36):
					var pa := rng.randf_range(0.0, TAU)
					var prad := rng.randf_range(0.55, 2.55)
					var px := cx + cos(pa) * prad
					var pz := cz + sin(pa) * prad
					var py := terrain_height(px, pz)
					if py > WATER_Y - 0.08 and py < WATER_Y + 0.24:
						var pext := rng.randf_range(0.20, 0.44)
						if pi % 2 == 0:
							var psc := pext / maxf(b_max, 0.001)
							var p_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(psc * rng.randf_range(0.95, 1.35), psc * rng.randf_range(0.68, 0.95), psc * rng.randf_range(0.90, 1.25)))
							wet_pebble_a_xf.append(Transform3D(p_bas, Vector3(px, py - pext * 0.16, pz) + p_bas * b_off))
						else:
							var psc := pext / maxf(r02_max, 0.001)
							var p_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(psc * rng.randf_range(0.95, 1.30), psc * rng.randf_range(0.68, 0.95), psc * rng.randf_range(0.90, 1.25)))
							wet_pebble_b_xf.append(Transform3D(p_bas, Vector3(px, py - pext * 0.16, pz) + p_bas * r02_off))
				for i in range(5):
					var a := (float(i) / 5.0) * TAU + rng.randf_range(-0.2, 0.2)
					var gx := cx + cos(a) * rng.randf_range(1.55, 1.95)
					var gz := cz + sin(a) * rng.randf_range(1.55, 1.95)
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y - 0.05 and terrain_slope(gx, gz) < 0.25:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.05)), Vector3(gx, gy - 0.04, gz)))

			"alpine_massif":
				_record_obstacle(cx, cz, 2.45, "alpine_massif")
				# Tuck a handful of real photogrammetry foothill boulders naturally along the southern alpine skirt!
				if (q + r) % 2 == 0:
					var bx := cx + rng.randf_range(-1.4, 1.4)
					var bz := cz + rng.randf_range(4.2, 6.2)
					var by := terrain_height(bx, bz)
					if by > 1.6 and terrain_slope(bx, bz) < 0.35:
						var ext := rng.randf_range(1.15, 1.85)
						var bsc := ext / maxf(b_max, 0.001)
						var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.25, bsc * 0.85, bsc * 1.15))
						boulder_xf.append(Transform3D(b_bas, Vector3(bx, by - ext * 0.28, bz) + b_bas * b_off))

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
				var swamp_pts := _sample_hex_tree_cluster(cx, cz, 4, 1.25, 0.58, rng)
				for pt in swamp_pts:
					var tilt := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.12, 0.12))
					swamp_oak_xf.append(Transform3D(tilt.scaled(Vector3.ONE * rng.randf_range(0.38, 0.45)), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.08, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.28 + 0.42, "swamp_tree")
				for i in range(6):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.08)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))

			"lush_jungle":
				var j_cnt := rng.randi_range(12, 16)
				var j_pts := _sample_hex_tree_cluster(cx, cz, j_cnt, 1.95, 0.42, rng)
				for pt in j_pts:
					var target_h := rng.randf_range(1.45, 2.18)
					var sc := target_h / isl_h
					var j_rot := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.08, 0.08)) * Basis(Vector3.FORWARD, rng.randf_range(-0.08, 0.08))
					island_tree_xf.append(Transform3D(j_rot.scaled(Vector3(sc * rng.randf_range(0.92, 1.08), sc, sc * rng.randf_range(0.92, 1.08))), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.06, pt.y)))
					_record_obstacle(pt.x, pt.y, 0.24 + 0.36, "jungle_tree")
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.65 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.24:
						var fsc := rng.randf_range(0.78, 1.08) / maxf(f_max, 0.001)
						var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
						fern_xf.append(Transform3D(f_bas, Vector3(gx, gy - 0.04, gz) + f_bas * f_off))

			"nordic_pine_forest":
				var pine_n := rng.randi_range(13, 18)
				var p_pts := _sample_hex_tree_cluster(cx, cz, pine_n, 1.95, 0.42, rng)
				for pt in p_pts:
					var target_h := rng.randf_range(1.50, 2.22)
					var sc := target_h / fir_h
					var p_rot := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.07, 0.07)) * Basis(Vector3.FORWARD, rng.randf_range(-0.07, 0.07))
					fir_xf.append(Transform3D(p_rot.scaled(Vector3(sc * rng.randf_range(0.92, 1.08), sc, sc * rng.randf_range(0.92, 1.08))), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.06, pt.y)))
					var cv := rng.randf_range(0.86, 1.14)
					fir_colors.append(Color(cv * rng.randf_range(0.94, 1.04), cv * rng.randf_range(0.96, 1.06), cv * rng.randf_range(0.92, 1.04)))
					_record_obstacle(pt.x, pt.y, 0.22 + 0.34, "pine")
				# Micro-Detail #5: Layered forest ferns carpeting shaded pine bases
				for fi in range(3):
					var fa := rng.randf_range(0.0, TAU)
					var fx := cx + cos(fa) * rng.randf_range(0.45, 1.75)
					var fz := cz + sin(fa) * rng.randf_range(0.45, 1.75)
					var fy := terrain_height(fx, fz)
					if fy > WATER_Y + 0.16 and terrain_slope(fx, fz) < 0.24:
						var fsc := rng.randf_range(0.58, 0.92) / maxf(f_max, 0.001)
						var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
						fern_xf.append(Transform3D(f_bas, Vector3(fx, fy - 0.04, fz) + f_bas * f_off))
				# Micro-Detail #4 & #6: Mossy fallen log + woodland mushroom cluster in select pine clearings
				if (q * 3 + r) % 4 == 0:
					var lx := cx + rng.randf_range(-0.9, 0.9)
					var lz := cz + rng.randf_range(-0.9, 0.9)
					var ly := terrain_height(lx, lz)
					if ly > WATER_Y + 0.22 and terrain_slope(lx, lz) < 0.18:
						var lsc := rng.randf_range(1.15, 1.65) / maxf(log_max, 0.001)
						var l_yaw := rng.randf_range(0.0, TAU)
						var l_bas := Basis(Vector3.UP, l_yaw).scaled(Vector3.ONE * lsc)
						fallen_log_xf.append(Transform3D(l_bas, Vector3(lx, ly - 0.06, lz) + l_bas * log_off))
						var m_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.10))
						var mx := lx + cos(l_yaw + 1.4) * 0.42
						var mz := lz + sin(l_yaw + 1.4) * 0.42
						mushroom_xf.append(Transform3D(m_bas, Vector3(mx, terrain_height(mx, mz) - 0.02, mz) + m_bas * m_off))

			"autumn_birch_grove":
				var b_cnt := rng.randi_range(12, 17)
				var b_pts := _sample_hex_tree_cluster(cx, cz, b_cnt, 1.95, 0.42, rng)
				for pt in b_pts:
					var sc := rng.randf_range(0.32, 0.46)
					var b_rot := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.08, 0.08)) * Basis(Vector3.FORWARD, rng.randf_range(-0.08, 0.08))
					birch_xf.append(Transform3D(b_rot.scaled(Vector3(sc, sc * rng.randf_range(0.92, 1.10), sc)), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.06, pt.y)))
					var cv := rng.randf_range(0.88, 1.14)
					birch_colors.append(Color(cv * rng.randf_range(0.96, 1.06), cv * rng.randf_range(0.90, 1.06), cv * rng.randf_range(0.84, 1.00)))
					_record_obstacle(pt.x, pt.y, 0.22 + 0.34, "birch")
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.22:
						grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.76, 1.05)), Vector3(gx, gy - 0.03, gz)))
				# Micro-Detail #5 & #6: Layered ferns & woodland mushrooms around autumn birch roots
				for fi in range(3):
					var fa := rng.randf_range(0.0, TAU)
					var fx := cx + cos(fa) * rng.randf_range(0.45, 1.70)
					var fz := cz + sin(fa) * rng.randf_range(0.45, 1.70)
					var fy := terrain_height(fx, fz)
					if fy > WATER_Y + 0.16 and terrain_slope(fx, fz) < 0.22:
						var fsc := rng.randf_range(0.60, 0.94) / maxf(f_max, 0.001)
						var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
						fern_xf.append(Transform3D(f_bas, Vector3(fx, fy - 0.04, fz) + f_bas * f_off))
				if (q + r) % 2 == 0:
					var mx := cx + rng.randf_range(-1.1, 1.1)
					var mz := cz + rng.randf_range(-1.1, 1.1)
					var my := terrain_height(mx, mz)
					if my > WATER_Y + 0.18 and terrain_slope(mx, mz) < 0.20:
						var m_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.80, 1.15))
						mushroom_xf.append(Transform3D(m_bas, Vector3(mx, my - 0.02, mz) + m_bas * m_off))

			"oak_woodland":
				var o_cnt := rng.randi_range(12, 17)
				var o_pts := _sample_hex_tree_cluster(cx, cz, o_cnt, 1.95, 0.42, rng)
				for pt in o_pts:
					var sc := rng.randf_range(0.32, 0.46)
					var o_rot := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.08, 0.08)) * Basis(Vector3.FORWARD, rng.randf_range(-0.08, 0.08))
					oak_xf.append(Transform3D(o_rot.scaled(Vector3(sc, sc * rng.randf_range(0.92, 1.08), sc)), Vector3(pt.x, terrain_height(pt.x, pt.y) - 0.06, pt.y)))
					var cv := rng.randf_range(0.86, 1.14)
					oak_colors.append(Color(cv * rng.randf_range(0.92, 1.06), cv * rng.randf_range(0.96, 1.06), cv * rng.randf_range(0.88, 1.02)))
					_record_obstacle(pt.x, pt.y, 0.22 + 0.34, "oak")
				for i in range(4):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y + 0.16 and terrain_slope(gx, gz) < 0.22:
						grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.75, 1.05)), Vector3(gx, gy - 0.03, gz)))
				# Micro-Detail #4, #5 & #6: Layered ferns, mossy fallen logs & woodland mushrooms in oak woodlands
				for fi in range(4):
					var fa := rng.randf_range(0.0, TAU)
					var fx := cx + cos(fa) * rng.randf_range(0.40, 1.75)
					var fz := cz + sin(fa) * rng.randf_range(0.40, 1.75)
					var fy := terrain_height(fx, fz)
					if fy > WATER_Y + 0.16 and terrain_slope(fx, fz) < 0.22:
						var fsc := rng.randf_range(0.62, 0.96) / maxf(f_max, 0.001)
						var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
						fern_xf.append(Transform3D(f_bas, Vector3(fx, fy - 0.04, fz) + f_bas * f_off))
				if (q + r * 2) % 3 == 0:
					var lx := cx + rng.randf_range(-0.95, 0.95)
					var lz := cz + rng.randf_range(-0.95, 0.95)
					var ly := terrain_height(lx, lz)
					if ly > WATER_Y + 0.22 and terrain_slope(lx, lz) < 0.18:
						var lsc := rng.randf_range(1.25, 1.75) / maxf(log_max, 0.001)
						var l_yaw := rng.randf_range(0.0, TAU)
						var l_bas := Basis(Vector3.UP, l_yaw).scaled(Vector3.ONE * lsc)
						fallen_log_xf.append(Transform3D(l_bas, Vector3(lx, ly - 0.06, lz) + l_bas * log_off))
						var mx := lx + cos(l_yaw + 1.5) * 0.45
						var mz := lz + sin(l_yaw + 1.5) * 0.45
						var m_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.80, 1.18))
						mushroom_xf.append(Transform3D(m_bas, Vector3(mx, terrain_height(mx, mz) - 0.02, mz) + m_bas * m_off))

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
						wet_pebble_a_xf.append(Transform3D(b_bas, Vector3(gx, gy - ext * 0.24, gz) + b_bas * b_off))
						_record_obstacle(gx, gz, ext * 0.48 + 0.50, "shore_boulder")
				# Micro-Detail #1: Clustered submerged & shoreline river pebble shoals with wet-edge darkening!
				var peb_cnt := 14 if biome == "river_valley" else 9
				for pi in range(peb_cnt):
					var pa := rng.randf_range(0.0, TAU)
					var prad := rng.randf_range(0.60, 2.45)
					var px := cx + cos(pa) * prad
					var pz := cz + sin(pa) * prad
					var py := terrain_height(px, pz)
					if py > WATER_Y - 0.08 and py < WATER_Y + 0.24:
						var pext := rng.randf_range(0.20, 0.44)
						if pi % 2 == 0:
							var psc := pext / maxf(b_max, 0.001)
							var p_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(psc * rng.randf_range(0.95, 1.35), psc * rng.randf_range(0.68, 0.95), psc * rng.randf_range(0.90, 1.25)))
							wet_pebble_a_xf.append(Transform3D(p_bas, Vector3(px, py - pext * 0.16, pz) + p_bas * b_off))
						else:
							var psc := pext / maxf(r02_max, 0.001)
							var p_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(psc * rng.randf_range(0.95, 1.30), psc * rng.randf_range(0.68, 0.95), psc * rng.randf_range(0.90, 1.25)))
							wet_pebble_b_xf.append(Transform3D(p_bas, Vector3(px, py - pext * 0.16, pz) + p_bas * r02_off))
				# Micro-Detail #3: Occasional emergent river boulders with concentric foam rings in hero valley bends
				if biome == "river_valley" and r >= 6 and r <= 12 and q >= 10 and q <= 13 and _stone_ripples.size() < 12:
					var rx := cx + rng.randf_range(-0.65, 0.65)
					var rz := cz + rng.randf_range(-0.65, 0.65)
					if terrain_height(rx, rz) < WATER_Y - 0.12:
						var rext := rng.randf_range(0.72, 0.96)
						var rbsc := rext / maxf(b_max, 0.001)
						var r_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(rbsc * 1.12, rbsc * 0.92, rbsc * 1.04))
						wet_pebble_a_xf.append(Transform3D(r_bas, Vector3(rx, WATER_Y - 0.10, rz) + r_bas * b_off))
						_stone_ripples.append(Vector4(rx, rz, rext * 0.34, 1.0))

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
					if pick == 0:
						var sc := Vector3(w_w / maxf(c02_sz.x, 0.1), w_h / maxf(c02_sz.y, 0.1), w_d / maxf(c02_sz.z, 0.1))
						cliff02_wall_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.85, gz)))
					elif pick == 1:
						var sc := Vector3(w_w / maxf(c01_sz.x, 0.1), w_h / maxf(c01_sz.y, 0.1), w_d / maxf(c01_sz.z, 0.1))
						cliff01_wall_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.85, gz)))
					else:
						var sc := Vector3(w_w * 0.85 / maxf(r02_sz.x, 0.1), w_h * 0.85 / maxf(r02_sz.y, 0.1), w_d * 1.15 / maxf(r02_sz.z, 0.1))
						rocks02_wall_xf.append(Transform3D(w_rot.scaled(sc), Vector3(gx, gy - 0.65, gz)))

					# Authentic geological talus scree rocks scattered at the base of L1->L2 cliff escarpments!
					var down_dir := (-grad).normalized() if grad.length_squared() > 0.0001 else Vector2(cos(face_yaw), sin(face_yaw))
					var perp_dir := Vector2(-down_dir.y, down_dir.x)
					for ts in range(2):
						var sx := gx + down_dir.x * rng.randf_range(1.15, 2.05) + perp_dir.x * rng.randf_range(-1.35, 1.35)
						var sz := gz + down_dir.y * rng.randf_range(1.15, 2.05) + perp_dir.y * rng.randf_range(-1.35, 1.35)
						var sy := terrain_height(sx, sz)
						if sy > WATER_Y + 0.08:
							var sext := rng.randf_range(0.36, 0.78)
							var sbsc := sext / maxf(b_max, 0.001)
							var s_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sbsc * rng.randf_range(0.9, 1.25), sbsc * rng.randf_range(0.65, 0.95), sbsc * rng.randf_range(0.9, 1.2)))
							boulder_xf.append(Transform3D(s_bas, Vector3(sx, sy - sext * 0.28, sz) + s_bas * b_off))
					# Micro-Detail #7: Cliff-crevice grass & wildflower tufts softening rock-to-meadow seams!
					for ct in range(4):
						var tx := gx + down_dir.x * rng.randf_range(0.55, 1.75) + perp_dir.x * rng.randf_range(-1.65, 1.65)
						var tz := gz + down_dir.y * rng.randf_range(0.55, 1.75) + perp_dir.y * rng.randf_range(-1.65, 1.65)
						var ty := terrain_height(tx, tz)
						if ty > WATER_Y + 0.14:
							var tsc := rng.randf_range(0.72, 1.12)
							var t_xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * tsc), Vector3(tx, ty - 0.03, tz))
							if ct == 0:
								flower_xf.append(t_xf)
								flower_colors.append(pastel_palette[flower_colors.size() % pastel_palette.size()])
							else:
								grass_xf.append(t_xf)

	# Dedicated photogrammetry cliff walls framing both flanks of the Northern Waterfall Gorge!
	var wf_top_arr: Array = _waterfall_info.get("top_xz", [])
	var wf_bot_arr: Array = _waterfall_info.get("bot_xz", [])
	var wf_top := Vector2(float(wf_top_arr[0]), float(wf_top_arr[1])) if wf_top_arr.size() == 2 else _hex_center_xz(12, 5)
	var wf_bot := Vector2(float(wf_bot_arr[0]), float(wf_bot_arr[1])) if wf_bot_arr.size() == 2 else _hex_center_xz(12, 6)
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

	# Natural rocky alpine gorge framing around the upper waterfall headwater pool & crest lip!
	var up_c0 := _hex_center_xz(12, 4)
	var up_dir := (wf_top - up_c0).normalized()
	var up_right := Vector2(-up_dir.y, up_dir.x)
	var up_yaw := atan2(up_dir.x, up_dir.y)
	for ti in range(7):
		var u := float(ti) / 6.0
		var spine := up_c0.lerp(wf_top, u)
		for side: float in [-1.0, 1.0]:
			var bank_off := rng.randf_range(0.72, 1.28)
			var rp := spine + up_right * (side * bank_off) + up_dir * rng.randf_range(-0.25, 0.25)
			var ry := terrain_height(rp.x, rp.y)
			if ti % 2 == 0:
				var rsc := Vector3(
					rng.randf_range(1.25, 1.85) / maxf(r02_sz.x, 0.1),
					rng.randf_range(0.68, 1.15) / maxf(r02_sz.y, 0.1),
					rng.randf_range(1.15, 1.75) / maxf(r02_sz.z, 0.1)
				)
				var rrot := Basis(Vector3.UP, up_yaw + side * rng.randf_range(0.2, 1.1))
				rocks02_wall_xf.append(Transform3D(rrot.scaled(rsc), Vector3(rp.x, ry - 0.28, rp.y)))
			else:
				var ext := rng.randf_range(0.85, 1.45)
				var bsc := ext / maxf(b_max, 0.001)
				var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.25, bsc * 0.78, bsc * 1.10))
				boulder_xf.append(Transform3D(b_bas, Vector3(rp.x, ry - ext * 0.30, rp.y) + b_bas * b_off))
			# Mossy bank reeds & ferns hugging the headwater gorge rocks
			var fp := rp + up_right * (side * rng.randf_range(0.35, 0.75))
			var fy := terrain_height(fp.x, fp.y)
			if ti % 2 == 0:
				reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.70, 0.98)), Vector3(fp.x, fy - 0.04, fp.y)))
			else:
				var fsc := rng.randf_range(0.72, 1.02) / maxf(f_max, 0.001)
				var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
				fern_xf.append(Transform3D(f_bas, Vector3(fp.x, fy - 0.04, fp.y) + f_bas * f_off))
	# Headwater spring source rock cluster tucking the upper pool origin into the alpine foothills!
	for k in range(3):
		var sp := up_c0 - up_dir * rng.randf_range(0.25, 1.10) + up_right * (float(k - 1) * 0.95)
		var sy := terrain_height(sp.x, sp.y)
		var rsc := Vector3(
			rng.randf_range(1.6, 2.3) / maxf(r01_sz.x, 0.1),
			rng.randf_range(0.95, 1.45) / maxf(r01_sz.y, 0.1),
			rng.randf_range(1.5, 2.1) / maxf(r01_sz.z, 0.1)
		)
		rocks01_mtn_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(rsc), Vector3(sp.x, sy - 0.35, sp.y)))

	# Hero Valley Micro-Detail Showcase around Sunlit River Ford (12, 10) for the `detail` camera diorama!
	# Carefully placed on the foreground west/southwest riverbank with mossy fallen logs, layered ferns,
	# woodland mushrooms, wild grapevine, autumn birches, and extra sunlit pebble shoals (0 wildlife collisions!).
	var c_ford := _hex_center_xz(12, 10)
	var hero_log_specs := [
		[c_ford.x - 2.35, c_ford.y + 2.45, 2.95, 0.48],
		[c_ford.x + 2.45, c_ford.y - 1.55, 2.45, -0.68],
	]
	for hls in hero_log_specs:
		var lx := float(hls[0])
		var lz := float(hls[1])
		var lext := float(hls[2])
		var lyaw := float(hls[3])
		var ly := terrain_height(lx, lz)
		if ly > WATER_Y + 0.16:
			var lsc := lext / maxf(log_max, 0.001)
			var l_bas := Basis(Vector3.UP, lyaw).scaled(Vector3(lsc * 1.45, lsc * 1.55, lsc))
			fallen_log_xf.append(Transform3D(l_bas, Vector3(lx, ly - 0.03, lz) + l_bas * log_off))
			_record_obstacle(lx, lz, lext * 0.42 + 0.35, "hero_fallen_log")
			# Dense layered forest ferns hugging the mossy fallen log
			for fi in range(7):
				var fa := (float(fi) / 7.0) * TAU + rng.randf_range(-0.22, 0.22)
				var fx := lx + cos(fa) * rng.randf_range(0.55, 1.25)
				var fz := lz + sin(fa) * rng.randf_range(0.55, 1.25)
				var fy := terrain_height(fx, fz)
				if fy > WATER_Y + 0.10:
					var fsc := rng.randf_range(0.95, 1.38) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(fx, fy - 0.04, fz) + f_bas * f_off))
			# Crisp woodland mushroom clusters tucked right beside the mossy fallen log!
			for mi in range(2):
				var ma := lyaw + (1.35 if mi == 0 else -1.55)
				var mx := lx + cos(ma) * rng.randf_range(0.48, 0.80)
				var mz := lz + sin(ma) * rng.randf_range(0.48, 0.80)
				var my := terrain_height(mx, mz)
				if my > WATER_Y + 0.12:
					var m_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.72, 0.90))
					mushroom_xf.append(Transform3D(m_bas, Vector3(mx, my - 0.045, mz) + m_bas * m_off))

	# Framing autumn birches & wild grapevine on the sunlit bank beside the hero detail meadow
	var hero_birches := [
		[c_ford.x - 5.10, c_ford.y + 0.65, 0.42],
		[c_ford.x - 4.45, c_ford.y - 2.10, 0.38],
		[c_ford.x + 3.85, c_ford.y - 2.85, 0.40],
	]
	for hb in hero_birches:
		var bx := float(hb[0])
		var bz := float(hb[1])
		var bsc := float(hb[2])
		var by := terrain_height(bx, bz)
		if by > WATER_Y + 0.20:
			var b_rot := Basis(Vector3.UP, rng.randf_range(0.0, TAU))
			birch_xf.append(Transform3D(b_rot.scaled(Vector3.ONE * bsc), Vector3(bx, by - 0.06, bz)))
			birch_colors.append(Color(1.06, 0.96, 0.88))
			_record_obstacle(bx, bz, 0.52, "hero_birch")
			# Mushroom cluster + ferns at birch root
			var m_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * 0.72)
			mushroom_xf.append(Transform3D(m_bas, Vector3(bx + 0.42, terrain_height(bx + 0.42, bz + 0.28) - 0.045, bz + 0.28) + m_bas * m_off))
	var hero_vine_pos := Vector2(c_ford.x - 3.95, c_ford.y + 1.15)
	var hvy := terrain_height(hero_vine_pos.x, hero_vine_pos.y)
	if hvy > WATER_Y + 0.20:
		wine_xf.append(Transform3D(Basis(Vector3.UP, 0.65).scaled(Vector3.ONE * 1.18), Vector3(hero_vine_pos.x, hvy - 0.04, hero_vine_pos.y)))
		_record_obstacle(hero_vine_pos.x, hero_vine_pos.y, 0.85, "hero_vine")

	# Push stepping-stone & emergent river boulder ripple array to water shader!
	if water_smat:
		var padded_ripples: Array[Vector4] = []
		for i in range(16):
			padded_ripples.append(_stone_ripples[i] if i < _stone_ripples.size() else Vector4.ZERO)
		water_smat.set_shader_parameter("stone_ripples", padded_ripples)
		water_smat.set_shader_parameter("stone_ripple_count", mini(_stone_ripples.size(), 16))

	# Emit ALL static meshes as GPU-Instanced MultiMeshInstance3D batches!
	_create_multimesh(rocks01_mtn_mesh, rocks01_mtn_xf, true)
	_create_multimesh(cliff01_wall_mesh, cliff01_wall_xf, true)
	_create_multimesh(cliff02_wall_mesh, cliff02_wall_xf, true)
	_create_multimesh(rocks02_wall_mesh, rocks02_wall_xf, true)
	_create_multimesh(oak_info["mesh"], oak_xf, true, oak_colors)
	_create_multimesh(swamp_oak_info["mesh"], swamp_oak_xf, true)
	_create_multimesh(birch_info["mesh"], birch_xf, true, birch_colors)
	_create_multimesh(fir_info["mesh"], fir_xf, true, fir_colors)
	_create_multimesh(island_tree_info["mesh"], island_tree_xf, true)
	_create_multimesh(boulder_info["mesh"], boulder_xf, false)
	_create_multimesh(wet_pebble_a_mesh, wet_pebble_a_xf, false)
	_create_multimesh(wet_pebble_b_mesh, wet_pebble_b_xf, false)
	_create_multimesh(mossy_log_mesh, fallen_log_xf, true)
	_create_multimesh(mushroom_info["mesh"], mushroom_xf, false)
	_create_multimesh(gold_info["mesh"], gold_xf, true)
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
	mmi.custom_aabb = AABB(Vector3(-70.0, -4.0, -60.0), Vector3(140.0, 26.0, 120.0))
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
	var bunny_candidates: Array[Vector2i] = [Vector2i(9, 12), Vector2i(10, 10)]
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

	# 2. Swimming Ducks across the 3 organic irregular ponds!
	var duck_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_duck.glb"))["mesh"]
	_duck_agents.clear()
	var duck_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["clear_pond_lilypad"]):
		if _can_claim_wildlife_hex(c, "duck", occupied_hexes, 2, 2):
			occupied_hexes[c] = "duck"
			duck_hexes.append(c)
	for hc in duck_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for idx in range(3):
			var rx := 0.52 + float(idx) * 0.12
			var rz := 0.44 + float(idx) * 0.10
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
	for a in _duck_agents:
		if not _is_duck_path_safe(a["center"], float(a["rx"]), float(a["rz"]), bool(a["figure8"])):
			_wildlife_collisions += 1

	_wildlife_counts = {
		"bunnies": _bunny_agents.size(),
		"ducks": _duck_agents.size(),
		"butterflies": _butterfly_agents.size(),
		"dragonflies": _dragonfly_agents.size(),
		"birds": _bird_agents.size(),
		"total": _bunny_agents.size() + _duck_agents.size() + _butterfly_agents.size() + _dragonfly_agents.size() + _bird_agents.size(),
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
	top_pill.offset_left = -980
	top_pill.offset_right = -18
	top_pill.offset_top = 16
	top_pill.offset_bottom = 54
	top_pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(top_pill)

	_hud_controls_label = Label.new()
	_hud_controls_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_hud_controls_label.add_theme_font_size_override("font_size", 14)
	_hud_controls_label.add_theme_color_override("font_color", Color(0.96, 0.94, 0.88))
	_hud_controls_label.text = "[F1–F4] Stil A: Sunlit Cartographic Diorama · [G] Hex · [1–4] Kamera · 60 FPS"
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


func _update_hud_label() -> void:
	if _hud_controls_label:
		var grid_txt := "AN" if _hex_grid_on else "AUS"
		var sname: String = ART_STYLE_NAMES.get(art_style, "Photorealistic Miniature PBR Diorama")
		_hud_controls_label.text = "[F1–F3] %s · [G] Hex (%s) · [1–5] Kamera · %d FPS" % [sname, grid_txt, int(roundf(_fps_display))]


# ---------------------------------------------------------------------------
# 3 Genuinely Distinct Game Graphic Rendering Pipelines (--art-style=pbr|painterly|watercolor & F1–F3)
# ---------------------------------------------------------------------------
func _apply_art_style(new_style: String) -> void:
	var sid := new_style.strip_edges().to_lower()
	if not ART_STYLE_NAMES.has(sid):
		sid = "pbr"
	art_style = sid

	if world_env == null or world_env.environment == null or sun == null:
		return
	var env := world_env.environment
	var sky_mat := env.sky.sky_material as ProceduralSkyMaterial

	# Base defaults — Style 1: `pbr` (Photorealistic Miniature PBR Diorama — Humankind 2 / Anno 1800)
	var sun_rot := Vector3(-34.0, -44.0, 0.0)
	var sun_col := Color(1.0, 0.93, 0.80)
	var sun_energy := 1.58
	var sun_blur := 0.82

	var sky_top := Color(0.17, 0.43, 0.76)
	var sky_hor := Color(0.72, 0.84, 0.93)
	var gnd_bot := Color(0.08, 0.22, 0.42)
	var gnd_hor := Color(0.48, 0.68, 0.84)
	var sky_energy := 0.95
	var sun_ang_max := 18.0
	var sun_crv := 0.12

	var amb_col := Color(0.36, 0.52, 0.80)
	var amb_energy := 0.36
	var amb_sky_contrib := 0.54

	var tonemap := Environment.TONE_MAPPER_AGX
	var exposure := 0.96
	var sat := 1.10
	var contrast := 1.08
	var brightness := 1.00

	var ssao_int := 1.48
	var ssil_int := 0.48
	var ssr_on := true
	var glow_on := false
	var glow_int := 0.0
	var glow_bloom := 0.0
	var glow_thresh := 1.10

	var fog_begin := 170.0
	var fog_end := 620.0
	var fog_curve := 1.55
	var fog_dens := 0.88
	var fog_col := Color(0.70, 0.83, 0.92)
	var fog_scatter := 0.22
	var fog_aerial := 0.20

	var w_shallow := Color(0.141, 0.616, 0.600)
	var w_deep := Color(0.035, 0.173, 0.286)
	var w_hor := Color(0.028, 0.145, 0.255)
	var w_fresnel := Color(0.46, 0.68, 0.86)
	var w_glint := Color(1.0, 0.93, 0.76)
	var w_glint_int := 1.05
	var w_foam := Color(0.92, 0.96, 0.98)
	var w_rough := 0.12
	var w_wave := 0.20
	var w_caustics := 0.42
	var w_stylized_foam := 0.0
	var cloud_str := 0.22

	var t_grass := Color(0.86, 0.95, 0.66)
	var t_dirt := Color(0.88, 0.78, 0.60)
	var t_rock := Color(0.76, 0.78, 0.82)
	var t_sand := Color(1.22, 1.12, 0.84)
	var t_grade := Color(1.00, 1.00, 1.00)
	var t_micro := 0.28

	var alp_rock := Color(0.58, 0.54, 0.52)
	var alp_snow := Color(0.95, 0.97, 1.00)
	var alp_shad := Color(0.74, 0.83, 0.98)
	var alp_sun := Color(1.06, 1.02, 0.95)
	var alp_snow_off := 0.0
	var cliff_rock_tint := Color(0.66, 0.63, 0.60)

	var f_oak := Color(0.64, 0.84, 0.38)
	var f_birch := Color(1.16, 0.74, 0.24)
	var f_pine := Color(0.38, 0.64, 0.44)
	var g_root := Color(0.20, 0.38, 0.16)
	var g_tip := Color(0.56, 0.74, 0.32)
	var wh_tip := Color(0.88, 0.72, 0.28)

	match sid:
		"pbr":
			# Style 1 — Photorealistic Miniature PBR Diorama + Tilt-Shift DoF (NO post-process quad!)
			if _post_quad:
				_post_quad.visible = false
			if cam:
				cam.attributes = _pbr_cam_attrs
			if _pollen_particles:
				_pollen_particles.amount_ratio = 0.72
			if _birch_leaf_particles:
				_birch_leaf_particles.amount_ratio = 0.78

		"painterly":
			# Style 2 — Hand-Painted Oil-Brush Stylized (Arcane / Civ VI / Dorfromantik — "Malerisch!")
			if _post_quad:
				_post_quad.material_override = _post_painterly_mat
				_post_quad.visible = true
			if cam:
				cam.attributes = null
			if _pollen_particles:
				_pollen_particles.amount_ratio = 1.0
			if _birch_leaf_particles:
				_birch_leaf_particles.amount_ratio = 1.0

			sun_rot = Vector3(-32.0, -34.0, 0.0)
			sun_col = Color(1.0, 0.90, 0.72)
			sun_energy = 1.56
			sun_blur = 1.05

			sky_top = Color(0.18, 0.48, 0.82)
			sky_hor = Color(0.84, 0.89, 0.90)
			gnd_bot = Color(0.10, 0.28, 0.48)
			gnd_hor = Color(0.56, 0.76, 0.86)
			sky_energy = 1.02
			sun_ang_max = 22.0

			amb_col = Color(0.32, 0.56, 0.78)
			amb_energy = 0.46
			amb_sky_contrib = 0.60

			tonemap = Environment.TONE_MAPPER_AGX
			exposure = 1.00
			sat = 1.24
			contrast = 1.06
			brightness = 1.02

			ssao_int = 1.26
			ssil_int = 0.56
			ssr_on = true
			glow_on = true
			glow_int = 0.14
			glow_bloom = 0.08
			glow_thresh = 1.02

			fog_begin = 165.0
			fog_end = 600.0
			fog_curve = 1.50
			fog_dens = 0.86
			fog_col = Color(0.78, 0.87, 0.90)
			fog_scatter = 0.28
			fog_aerial = 0.20

			w_shallow = Color(0.14, 0.72, 0.68)
			w_deep = Color(0.05, 0.24, 0.42)
			w_hor = Color(0.045, 0.20, 0.36)
			w_fresnel = Color(0.52, 0.78, 0.92)
			w_glint = Color(1.0, 0.94, 0.72)
			w_glint_int = 1.10
			w_foam = Color(0.98, 0.98, 0.94)
			w_rough = 0.14
			w_wave = 0.18
			w_caustics = 0.46
			w_stylized_foam = 1.0
			cloud_str = 0.16

			t_grass = Color(0.88, 1.04, 0.56)
			t_dirt = Color(0.96, 0.80, 0.54)
			t_rock = Color(0.80, 0.76, 0.74)
			t_sand = Color(1.30, 1.16, 0.78)
			t_grade = Color(1.03, 1.01, 0.96)
			t_micro = 0.22

			alp_rock = Color(0.60, 0.54, 0.52)
			alp_snow = Color(0.99, 0.98, 0.94)
			alp_shad = Color(0.68, 0.82, 0.98)
			alp_sun = Color(1.12, 1.04, 0.90)
			alp_snow_off = -0.10
			cliff_rock_tint = Color(0.72, 0.66, 0.60)

			f_oak = Color(0.68, 0.94, 0.32)
			f_birch = Color(1.40, 0.66, 0.14)
			f_pine = Color(0.32, 0.66, 0.44)
			g_root = Color(0.20, 0.44, 0.15)
			g_tip = Color(0.66, 0.86, 0.30)
			wh_tip = Color(1.00, 0.78, 0.24)

		"watercolor":
			# Style 3 — Illustrated Ink & Watercolor Cartography (Signature Civitas 3!)
			if _post_quad:
				_post_quad.material_override = _post_watercolor_mat
				_post_quad.visible = true
			if cam:
				cam.attributes = null
			if _pollen_particles:
				_pollen_particles.amount_ratio = 0.75
			if _birch_leaf_particles:
				_birch_leaf_particles.amount_ratio = 0.85

			sun_rot = Vector3(-38.0, -40.0, 0.0)
			sun_col = Color(1.0, 0.95, 0.86)
			sun_energy = 1.42
			sun_blur = 1.15

			sky_top = Color(0.44, 0.66, 0.82)
			sky_hor = Color(0.94, 0.91, 0.83)
			gnd_bot = Color(0.32, 0.46, 0.56)
			gnd_hor = Color(0.84, 0.83, 0.76)
			sky_energy = 1.04
			sun_ang_max = 24.0

			amb_col = Color(0.66, 0.72, 0.78)
			amb_energy = 0.58
			amb_sky_contrib = 0.65

			tonemap = Environment.TONE_MAPPER_AGX
			exposure = 1.03
			sat = 0.96
			contrast = 0.96
			brightness = 1.04

			ssao_int = 1.05
			ssil_int = 0.42
			ssr_on = false
			glow_on = false

			fog_begin = 140.0
			fog_end = 520.0
			fog_curve = 1.35
			fog_dens = 0.88
			fog_col = Color(0.92, 0.89, 0.80)
			fog_scatter = 0.20
			fog_aerial = 0.18

			w_shallow = Color(0.24, 0.66, 0.64)
			w_deep = Color(0.14, 0.34, 0.48)
			w_hor = Color(0.26, 0.44, 0.54)
			w_fresnel = Color(0.74, 0.84, 0.88)
			w_glint = Color(1.0, 0.96, 0.86)
			w_glint_int = 0.52
			w_foam = Color(0.98, 0.96, 0.90)
			w_rough = 0.12
			w_wave = 0.14
			w_caustics = 0.28
			w_stylized_foam = 0.45
			cloud_str = 0.12

			t_grass = Color(0.88, 0.96, 0.68)
			t_dirt = Color(0.94, 0.84, 0.66)
			t_rock = Color(0.84, 0.80, 0.74)
			t_sand = Color(1.24, 1.14, 0.86)
			t_grade = Color(1.02, 1.00, 0.94)
			t_micro = 0.18

			alp_rock = Color(0.68, 0.64, 0.58)
			alp_snow = Color(0.99, 0.98, 0.93)
			alp_shad = Color(0.82, 0.86, 0.92)
			alp_sun = Color(1.05, 1.02, 0.94)
			alp_snow_off = -0.10
			cliff_rock_tint = Color(0.76, 0.72, 0.66)

			f_oak = Color(0.68, 0.86, 0.42)
			f_birch = Color(1.24, 0.74, 0.24)
			f_pine = Color(0.38, 0.64, 0.46)
			g_root = Color(0.24, 0.42, 0.18)
			g_tip = Color(0.60, 0.78, 0.36)
			wh_tip = Color(0.92, 0.76, 0.34)

	# Apply Sun
	sun.rotation_degrees = sun_rot
	sun.light_color = sun_col
	sun.light_energy = sun_energy
	sun.shadow_blur = sun_blur
	var sun_dir_vec := (Basis.from_euler(Vector3(deg_to_rad(sun_rot.x), deg_to_rad(sun_rot.y), deg_to_rad(sun_rot.z))) * Vector3(0.0, 0.0, 1.0)).normalized()

	# Apply Sky & Environment
	if sky_mat:
		sky_mat.sky_top_color = sky_top
		sky_mat.sky_horizon_color = sky_hor
		sky_mat.ground_bottom_color = gnd_bot
		sky_mat.ground_horizon_color = gnd_hor
		sky_mat.sky_energy_multiplier = sky_energy
		sky_mat.energy_multiplier = sky_energy
		sky_mat.sun_angle_max = sun_ang_max
		sky_mat.sun_curve = sun_crv

	env.ambient_light_color = amb_col
	env.ambient_light_energy = amb_energy
	env.ambient_light_sky_contribution = amb_sky_contrib
	env.tonemap_mode = tonemap
	env.tonemap_exposure = exposure
	env.adjustment_enabled = true
	env.adjustment_saturation = sat
	env.adjustment_contrast = contrast
	env.adjustment_brightness = brightness
	env.ssao_intensity = ssao_int
	env.ssil_intensity = ssil_int
	env.ssr_enabled = ssr_on
	env.glow_enabled = glow_on
	env.glow_intensity = glow_int
	env.glow_bloom = glow_bloom
	env.glow_hdr_threshold = glow_thresh

	env.fog_depth_begin = fog_begin
	env.fog_depth_end = fog_end
	env.fog_depth_curve = fog_curve
	env.fog_density = fog_dens
	env.fog_light_color = fog_col
	env.fog_sun_scatter = fog_scatter
	env.fog_aerial_perspective = fog_aerial
	env.fog_sky_affect = 0.85

	# Apply Terrain Shader
	if terrain_smat:
		terrain_smat.set_shader_parameter("grass_tint", t_grass)
		terrain_smat.set_shader_parameter("dirt_tint", t_dirt)
		terrain_smat.set_shader_parameter("rock_tint", t_rock)
		terrain_smat.set_shader_parameter("sand_tint", t_sand)
		terrain_smat.set_shader_parameter("style_grade_tint", t_grade)
		terrain_smat.set_shader_parameter("cloud_shadow_strength", cloud_str)
		terrain_smat.set_shader_parameter("micro_detail_strength", t_micro)

	# Apply Ocean & Upper Waterfall Pool Water Shaders
	for wm: ShaderMaterial in [water_smat, upper_pool_smat]:
		if wm:
			wm.set_shader_parameter("shallow_color", w_shallow)
			wm.set_shader_parameter("deep_color", w_deep)
			wm.set_shader_parameter("horizon_ocean", w_hor)
			wm.set_shader_parameter("fresnel_sky_color", w_fresnel)
			wm.set_shader_parameter("glint_color", w_glint)
			wm.set_shader_parameter("glint_intensity", w_glint_int)
			wm.set_shader_parameter("foam_color", w_foam)
			wm.set_shader_parameter("water_roughness", w_rough)
			wm.set_shader_parameter("wave_strength", w_wave)
			wm.set_shader_parameter("caustics_strength", w_caustics)
			wm.set_shader_parameter("stylized_foam", w_stylized_foam)
			wm.set_shader_parameter("sun_dir", sun_dir_vec)
			wm.set_shader_parameter("cloud_shadow_strength", cloud_str)

	# Apply Alpine Mountain Range & Cliff Escarpment Shaders
	if alpine_smat:
		alpine_smat.set_shader_parameter("rock_tint", alp_rock)
		alpine_smat.set_shader_parameter("snow_color", alp_snow)
		alpine_smat.set_shader_parameter("sun_dir", sun_dir_vec)
		alpine_smat.set_shader_parameter("shadow_face_tint", alp_shad)
		alpine_smat.set_shader_parameter("sun_face_tint", alp_sun)
		alpine_smat.set_shader_parameter("snow_line_offset", alp_snow_off)
	for cm: ShaderMaterial in _cliff_smats:
		if cm:
			cm.set_shader_parameter("rock_tint", cliff_rock_tint)
			cm.set_shader_parameter("sun_dir", sun_dir_vec)
			cm.set_shader_parameter("shadow_face_tint", alp_shad)
			cm.set_shader_parameter("sun_face_tint", alp_sun)

	# Apply Foliage Shaders
	if _foliage_smats.has("oak"):
		(_foliage_smats["oak"] as ShaderMaterial).set_shader_parameter("foliage_tint", f_oak)
	if _foliage_smats.has("birch"):
		(_foliage_smats["birch"] as ShaderMaterial).set_shader_parameter("foliage_tint", f_birch)
	if _foliage_smats.has("pine"):
		(_foliage_smats["pine"] as ShaderMaterial).set_shader_parameter("foliage_tint", f_pine)
	if _foliage_smats.has("grass"):
		var gm := _foliage_smats["grass"] as ShaderMaterial
		gm.set_shader_parameter("root_tint", g_root)
		gm.set_shader_parameter("tip_tint", g_tip)
	if _foliage_smats.has("wheat"):
		(_foliage_smats["wheat"] as ShaderMaterial).set_shader_parameter("tip_tint", wh_tip)

	_update_hud_label()
	print("[ArtStyle] Applied %s — %s" % [art_style, ART_STYLE_NAMES.get(art_style, "")])


# ---------------------------------------------------------------------------
# Interactive Input Handling (25x25 Continent Pan/Orbit/Zoom + F1–F3 Styles)
# ---------------------------------------------------------------------------
func _unhandled_input(event: InputEvent) -> void:
	if not _interactive_mode:
		return

	if event is InputEventKey and event.pressed and not event.echo:
		var ke := event as InputEventKey
		match ke.keycode:
			KEY_F1:
				_apply_art_style("pbr")
			KEY_F2:
				_apply_art_style("painterly")
			KEY_F3:
				_apply_art_style("watercolor")
			KEY_G:
				_hex_grid_on = not _hex_grid_on
				_set_hex_grid(0.38 if _hex_grid_on else 0.0)
				_update_hud_label()
			KEY_1:
				_jump_interactive_preset("wide", false)
			KEY_2:
				_jump_interactive_preset("tactical", false)
			KEY_3:
				_jump_interactive_preset("hero", false)
			KEY_4:
				_jump_interactive_preset("detail", false)
			KEY_5:
				_jump_interactive_preset("coast_valley", false)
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
			_tgt_dist = clampf(_tgt_dist * 0.88, 7.0, 118.0)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_tgt_dist = clampf(_tgt_dist * 1.13, 7.0, 118.0)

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
				_tgt_target.x = clampf(_tgt_target.x, -56.0, 56.0)
				_tgt_target.z = clampf(_tgt_target.z, -48.0, 48.0)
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
		_tgt_target.x = clampf(_tgt_target.x, -56.0, 56.0)
		_tgt_target.z = clampf(_tgt_target.z, -48.0, 48.0)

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
		_update_hud_label()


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
	var tname := "telemetry_art_%s.json" % art_style if (shot_mode == "art_style_stills" or shot_mode == "style_compare" or shot_mode == "style_stills") else "telemetry_hex12x12_varA.json"
	var tpath := out_dir.path_join(tname)
	var f := FileAccess.open(tpath, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(_telemetry, "  "))
		f.close()
