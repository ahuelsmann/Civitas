extends Node3D

# Civitas 3 — Full 12x12 (144 Pointy-Top Hexes) 100% Pure Untouched Nature World (Variant A — MS3)
# Vivid Stylized Game-Graphics Lighting, Vibrant Azure-Gold Sky, Sculpted Snow-Capped Granite Peaks,
# Crystal Turquoise-Sapphire Water, Zero Human Structures, Spatially Separated Collision-Free Wildlife,
# Interactive Playable Hex Client, and Zero-Leak Exit.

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

# Living pure-nature wildlife & obstacle collision avoidance state
var _sim_time: float = 0.0
var _wildlife_counts: Dictionary = {}
var _obstacles: Array[Dictionary] = []       # {pos: Vector2, r: float, kind: String}
var _pond_reed_obs: Array[Dictionary] = []   # {pos: Vector2, r: float}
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
var _cam_target: Vector3 = Vector3(0.0, 0.7, 0.0)
var _cam_yaw: float = 0.42
var _cam_pitch: float = deg_to_rad(38.0)
var _cam_dist: float = 28.0
var _tgt_target: Vector3 = Vector3(0.0, 0.7, 0.0)
var _tgt_yaw: float = 0.42
var _tgt_pitch: float = deg_to_rad(38.0)
var _tgt_dist: float = 28.0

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

const BIOME_LABELS := {
	"sunlit_river_ford": "Sonnige Flussfurt · Sunlit River Ford",
	"coastal_bay_water": "Türkisblaue Bucht · Coastal Bay Water",
	"river_valley": "Kristallklares Flusstal · River Valley",
	"mountain_peak": "Schneebedeckter Gipfel · Mountain Peak",
	"alpine_snow_ridge": "Alpiner Schneegrat · Alpine Snow Ridge",
	"golden_wheatfield": "Goldene Wildsteppe · Golden Wild Steppe",
	"clear_pond_lilypad": "Seerosen-Teich · Clear Lilypad Pond",
	"swamp_marsh": "Moosiges Smaragd-Moor · Emerald Swamp Marsh",
	"lush_jungle": "Tropischer Dschungel · Lush Tropical Jungle",
	"nordic_pine_forest": "Nordischer Kiefernwald · Nordic Pine Forest",
	"autumn_birch_grove": "Goldener Birkenhain · Autumn Birch Grove",
	"oak_woodland": "Sonniger Eichenwald · Sunlit Oak Woodland",
	"wildflower_meadow": "Blühende Wildblumenwiese · Wildflower Meadow",
	"rocky_crag_outcrop": "Moosige Felsformation · Rocky Crag Outcrop",
	"sandy_shore_cove": "Goldene Sandbucht · Golden Sandy Cove",
	"reed_wetland": "Schilf-Feuchtgebiet · Reed Wetland",
	"resource_wine_vines": "Wein-Vorkommen (Ressource) · Wild Grapevines",
	"resource_gold_vein": "Goldader (Ressource) · Gold Ore Vein",
}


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
	_spawn_living_wildlife()
	_spawn_sunlit_pollen_motes()
	_build_hex_selection_ring()
	_build_cozy_hud()

	_telemetry = {
		"style": "Variant A MS3 — 100% Pure Untouched Nature, Vivid Stylized 4X Game-Graphics (144 Unique Hexes)",
		"godot_version": Engine.get_version_info().get("string", "4.7.2"),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"human_structures": 0,
		"natural_resources": {"wine": [4, 5], "gold": [8, 4]},
		"obstacle_count": _obstacles.size(),
		"wildlife_collisions": _wildlife_collisions,
		"wildlife_min_species_hex_separation": _wildlife_min_hex_sep,
		"wildlife_counts": _wildlife_counts,
		"shots": {}
	}

	_interactive_mode = (not auto_quit and shot_mode != "clip")

	if shot_mode == "clip":
		_set_hex_grid(0.0)
		_set_hud_visible(hud_mode == "on")
		_animate_living_world(0.0)
		_update_clip_camera(0)
	elif auto_quit:
		_set_hud_visible(hud_mode == "on")
		_prepare_shot_queue()
		if _shots_queue.size() > 0:
			_apply_shot_preset(_shots_queue[0])
		_animate_living_world(0.0)
	else:
		_set_hud_visible(hud_mode != "off")
		_hex_grid_on = (hex_mode == "on")
		_set_hex_grid(0.40 if _hex_grid_on else 0.0)
		_jump_interactive_preset("nature_valley", true)
		_select_hex(Vector2i(5, 5))
		_animate_living_world(0.0)

	_last_usec = Time.get_ticks_usec()
	print("[Hex12x12VarA] Ready | 144 pure-nature hexes | human_structures=0 | wildlife_collisions=%d | min_species_hex_sep=%d | obstacles=%d | wildlife=%s | mode=%s | GPU=%s" % [
		_wildlife_collisions, _wildlife_min_hex_sep, _obstacles.size(), JSON.stringify(_wildlife_counts), shot_mode, _telemetry["adapter"]
	])


func _exit_tree() -> void:
	# Zero-leak clean exit: free every unparented GLB template cached in _glb_cache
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
		shot_mode = "ms3_stills"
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
	if shot_mode == "ms3_stills" or shot_mode == "all_stills":
		_shots_queue = [
			{"key": "nature_valley", "preset": "nature_valley", "hex": false, "file": "civitas3-ms3-nature-valley.png"},
			{"key": "pond_ducks_hex", "preset": "pond_ducks", "hex": true, "file": "civitas3-ms3-pond-ducks-hex.png"},
			{"key": "tactical_hex", "preset": "tactical", "hex": true, "file": "civitas3-ms3-tactical-hex.png"},
			{"key": "wide_12x12", "preset": "wide", "hex": false, "file": "civitas3-ms3-wide-12x12.png"},
		]
	else:
		var use_hex := (hex_mode == "on")
		var suffix := "-hex" if use_hex else ""
		var fname := "civitas3-ms3-%s%s.png" % [shot_mode, suffix]
		_shots_queue = [
			{"key": "%s%s" % [shot_mode, "_hex" if use_hex else ""], "preset": shot_mode, "hex": use_hex, "file": fname}
		]


func _set_hex_grid(opacity: float) -> void:
	if terrain_smat:
		terrain_smat.set_shader_parameter("hex_grid_opacity", opacity)
	if water_smat:
		water_smat.set_shader_parameter("hex_grid_opacity", opacity)


func _get_camera_preset(preset: String) -> Dictionary:
	var c_valley := _hex_center_xz(5, 5)
	var c_ford := _hex_center_xz(5, 6)
	var c_pond := _hex_center_xz(3, 5)
	match preset:
		"nature_valley":
			# Sunlit river bend (5,6) with stepping boulders, lush wildflower meadow (5,5), hopping bunnies, wine vines & autumn birches
			return {
				"pos": Vector3(c_valley.x - 3.6, 5.9, c_ford.y + 7.2),
				"look": Vector3(c_valley.x - 0.1, 0.70, c_valley.y + 0.5),
				"fov": 38.0,
			}
		"pond_ducks":
			return {
				"pos": Vector3(c_pond.x + 3.8, 5.4, c_pond.y + 5.6),
				"look": Vector3(c_pond.x - 0.10, 0.05, c_pond.y - 0.45),
				"fov": 36.0,
			}
		"tactical":
			return {
				"pos": Vector3(-4.0, 23.0, 30.0),
				"look": Vector3(1.0, 0.5, 0.0),
				"fov": 35.0,
			}
		"wide":
			return {
				"pos": Vector3(-22.0, 32.5, 42.5),
				"look": Vector3(1.0, 1.4, -1.2),
				"fov": 36.0,
			}
		_:
			return {
				"pos": Vector3(-22.0, 32.5, 42.5),
				"look": Vector3(1.0, 1.4, -1.2),
				"fov": 36.0,
			}


func _apply_shot_preset(spec: Dictionary) -> void:
	var preset: String = spec["preset"]
	var use_hex: bool = spec["hex"]
	_set_hex_grid(0.40 if use_hex else 0.0)
	var cp := _get_camera_preset(preset)
	cam.fov = float(cp["fov"])
	cam.position = cp["pos"]
	cam.look_at(cp["look"], Vector3.UP)


func _jump_interactive_preset(preset: String, immediate: bool = false) -> void:
	var cp := _get_camera_preset(preset)
	var pos: Vector3 = cp["pos"]
	var look: Vector3 = cp["look"]
	var offset := pos - look
	var dist := clampf(offset.length(), 6.0, 62.0)
	var horiz := Vector2(offset.x, offset.z).length()
	var pitch := clampf(atan2(offset.y, maxf(horiz, 0.001)), deg_to_rad(22.0), deg_to_rad(72.0))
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
# Exact Hex Math & Terrain Height Function (Millimeter Grounding)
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


func _hex_target_elevation(biome: String, gx: float, gz: float, cx: float, cz: float) -> float:
	var local_r := Vector2(gx - cx, gz - cz).length() / HEX_RADIUS
	var inner := 1.0 - _smoothstep_f(0.45, 0.95, local_r)
	match biome:
		"coastal_bay_water":
			return -1.45 + 0.08 * sin(gx * 0.5 + gz * 0.4)
		"river_valley", "sunlit_river_ford":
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
		"rocky_crag_outcrop", "resource_gold_vein":
			return 0.78 + 0.55 * inner + 0.16 * _fbm_noise(gx, gz)
		"resource_wine_vines":
			return 0.66 + 0.22 * inner + 0.12 * _fbm_noise(gx, gz)
		"golden_wheatfield":
			return 0.64 + 0.08 * sin(gx * 0.4) * cos(gz * 0.4)
		"lush_jungle":
			return 0.74 + 0.28 * _fbm_noise(gx, gz)
		"nordic_pine_forest":
			return 0.82 + 0.26 * _fbm_noise(gx, gz)
		"autumn_birch_grove":
			return 0.68 + 0.20 * _fbm_noise(gx, gz)
		"oak_woodland":
			return 0.72 + 0.22 * _fbm_noise(gx, gz)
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
# Environment: Vivid Stylized Azure-to-Gold Game Sky + Dramatic 3D Sun Lighting
# ---------------------------------------------------------------------------
func _build_environment_and_sun() -> void:
	world_env = WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()

	# Soft, harmonious hand-painted cerulean-to-warm-ivory sky (zero harsh glare!)
	sky_mat.sky_top_color = Color(0.18, 0.42, 0.72)
	sky_mat.sky_horizon_color = Color(0.70, 0.80, 0.88)
	sky_mat.sky_curve = 0.22
	sky_mat.sky_energy_multiplier = 0.92
	sky_mat.ground_bottom_color = Color(0.08, 0.22, 0.42)
	sky_mat.ground_horizon_color = Color(0.46, 0.66, 0.82)
	sky_mat.ground_curve = 0.08
	sky_mat.sun_angle_max = 18.0
	sky_mat.sun_curve = 0.12
	sky_mat.energy_multiplier = 0.94

	sky.sky_material = sky_mat
	env.sky = sky
	env.background_mode = Environment.BG_SKY

	# Cozy cool-slate-blue shadows with gentle painterly fill
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_color = Color(0.42, 0.56, 0.76)
	env.ambient_light_sky_contribution = 0.55
	env.ambient_light_energy = 0.48
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 0.92

	env.ssao_enabled = true
	env.ssao_radius = 0.88
	env.ssao_intensity = 1.25
	env.ssao_power = 1.30

	# Soft painterly sunlit bloom (<= 0.18, zero harsh glare)
	env.glow_enabled = true
	env.glow_normalized = true
	env.glow_intensity = 0.14
	env.glow_strength = 0.46
	env.glow_bloom = 0.05
	env.glow_hdr_threshold = 1.18
	env.glow_blend_mode = Environment.GLOW_BLEND_MODE_SOFTLIGHT

	# Subtle warm-azure atmospheric perspective in the far distance
	env.fog_enabled = true
	env.fog_light_color = Color(0.72, 0.81, 0.89)
	env.fog_sun_scatter = 0.28
	env.fog_density = 0.0014
	env.fog_sky_affect = 0.22

	# Tasteful, harmonious painterly color grading (zero neon/acidic over-saturation)
	env.adjustment_enabled = true
	env.adjustment_saturation = 1.06
	env.adjustment_contrast = 1.05
	env.adjustment_brightness = 0.99

	world_env.environment = env
	add_child(world_env)

	# Warm Painterly Golden-Morning Key Light (soft sculptural contrast, zero blowout)
	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	sun.shadow_bias = 0.024
	sun.shadow_normal_bias = 1.15
	sun.shadow_blur = 1.35
	sun.directional_shadow_max_distance = 120.0
	sun.light_color = Color(1.0, 0.91, 0.76)
	sun.light_energy = 1.48
	sun.rotation_degrees = Vector3(-37.0, -42.0, 0.0)
	add_child(sun)


func _build_camera() -> void:
	cam = Camera3D.new()
	cam.near = 0.15
	cam.far = 360.0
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
# Terrain & Expansive Vibrant Ocean/River Water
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
	terrain_smat.set_shader_parameter("normal_strength", 1.32)
	terrain_smat.set_shader_parameter("hex_grid_opacity", 0.0)

	_apply_material_map(terrain, {"Mat_TerrainSplat": terrain_smat})
	for child in terrain.get_children():
		if child is GeometryInstance3D:
			(child as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(terrain)


func _build_water() -> void:
	var water := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	# Wide ocean expanse so the azure-sapphire sea blends seamlessly into the horizon!
	plane.size = Vector2(380.0, 380.0)
	plane.subdivide_width = 64
	plane.subdivide_depth = 64
	water.mesh = plane
	water.position = Vector3(0.0, WATER_Y, 0.0)
	water.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	water_smat = ShaderMaterial.new()
	water_smat.shader = load("res://shaders/pbr_river_water.gdshader") as Shader
	water_smat.set_shader_parameter("hex_tint_lut", hex_tint_lut_tex)
	water_smat.set_shader_parameter("shallow_color", Color(0.12, 0.58, 0.60))
	water_smat.set_shader_parameter("deep_color", Color(0.06, 0.24, 0.44))
	water_smat.set_shader_parameter("horizon_ocean", Color(0.10, 0.32, 0.52))
	water_smat.set_shader_parameter("foam_color", Color(0.92, 0.94, 0.95))
	water_smat.set_shader_parameter("absorption_depth", 0.92)
	water_smat.set_shader_parameter("foam_width", 0.20)
	water_smat.set_shader_parameter("water_roughness", 0.07)
	water_smat.set_shader_parameter("hex_grid_opacity", 0.0)
	water.material_override = water_smat
	add_child(water)


# ---------------------------------------------------------------------------
# Golden Sunlit Pollen Motes across the Pure Nature Valley
# ---------------------------------------------------------------------------
func _spawn_sunlit_pollen_motes() -> void:
	var pollen := GPUParticles3D.new()
	pollen.name = "SunlitPollenMotes"
	pollen.position = Vector3(0.0, 2.2, 0.0)
	pollen.amount = 110
	pollen.lifetime = 8.5
	pollen.preprocess = 6.0
	pollen.fixed_fps = 30
	pollen.visibility_aabb = AABB(Vector3(-28.0, -3.0, -24.0), Vector3(56.0, 12.0, 48.0))

	var pmat := ParticleProcessMaterial.new()
	pmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pmat.emission_box_extents = Vector3(22.0, 2.6, 18.0)
	pmat.direction = Vector3(0.65, 0.15, -0.35).normalized()
	pmat.spread = 35.0
	pmat.initial_velocity_min = 0.22
	pmat.initial_velocity_max = 0.50
	pmat.gravity = Vector3(0.04, 0.02, -0.02)
	pmat.scale_min = 0.65
	pmat.scale_max = 1.25

	var pgrad := Gradient.new()
	pgrad.set_offset(0, 0.0)
	pgrad.set_color(0, Color(1.0, 0.94, 0.62, 0.0))
	pgrad.add_point(0.25, Color(1.0, 0.93, 0.60, 0.65))
	pgrad.add_point(0.75, Color(1.0, 0.90, 0.52, 0.50))
	pgrad.set_offset(pgrad.get_point_count() - 1, 1.0)
	pgrad.set_color(pgrad.get_point_count() - 1, Color(1.0, 0.92, 0.58, 0.0))
	var pgrad_tex := GradientTexture1D.new()
	pgrad_tex.gradient = pgrad
	pmat.color_ramp = pgrad_tex
	pollen.process_material = pmat

	var mote := SphereMesh.new()
	mote.radius = 0.030
	mote.height = 0.060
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


# ---------------------------------------------------------------------------
# Populate EVERY SINGLE ONE of the 144 Hexes — 100% Pure Untouched Nature!
# Calm, Readable Game-Tile Density + Full 2D Obstacle Registration!
# ---------------------------------------------------------------------------
func _record_obstacle(gx: float, gz: float, radius: float, kind: String) -> void:
	_obstacles.append({"pos": Vector2(gx, gz), "r": radius, "kind": kind})


func _populate_all_144_hex_biotopes() -> void:
	_obstacles.clear()
	_pond_reed_obs.clear()

	var mat_bark := _make_pbr_mat("tree_bark", 1.2, Color(0.86, 0.78, 0.68), 0.92, 1.35)
	var mat_birch_bark := StandardMaterial3D.new()
	mat_birch_bark.albedo_texture = _load_tex_abs(_shared_assets_root.path_join("foliage/bark_birch_diff.png"))
	mat_birch_bark.normal_enabled = true
	mat_birch_bark.normal_texture = _load_tex_abs(_shared_assets_root.path_join("foliage/bark_birch_nor.png"))
	mat_birch_bark.albedo_color = Color(1.06, 1.04, 1.00)
	mat_birch_bark.roughness = 0.80

	# Harmonious painterly storybook / Civ-VI biome canopy palette (zero acidic glare!)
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

	var r_maps := _load_pbr_set("cliff_rock")
	var mtn_smat := ShaderMaterial.new()
	mtn_smat.shader = load("res://shaders/pbr_mountain_rock.gdshader") as Shader
	mtn_smat.set_shader_parameter("rock_albedo", r_maps.get("diff"))
	mtn_smat.set_shader_parameter("rock_normal", r_maps.get("nor_gl"))
	mtn_smat.set_shader_parameter("rock_rough", r_maps.get("rough"))
	mtn_smat.set_shader_parameter("rock_tint", Color(0.84, 0.88, 0.96))
	mtn_smat.set_shader_parameter("warm_ridge_tint", Color(0.96, 0.92, 0.84))
	mtn_smat.set_shader_parameter("snow_color", Color(0.92, 0.91, 0.89))
	mtn_smat.set_shader_parameter("triplanar_scale", 0.28)
	mtn_smat.set_shader_parameter("snow_start_y", 4.5)
	mtn_smat.set_shader_parameter("snow_full_y", 7.4)

	# Extract pure-nature MultiMesh templates (ZERO buildings, bridges, jetties, fences, barrels!)
	var oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), tree_mats)
	var swamp_oak_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_oak_detailed.glb"), swamp_mats)
	var birch_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_birch_detailed.glb"), tree_mats)
	var pine_info := _extract_mesh_and_aabb(_shared_mesh_abs("tree_pine_detailed.glb"), tree_mats)
	var jungle_info := _extract_mesh_and_aabb(_local_mesh_abs("tree_jungle_canopy.glb"), tree_mats)
	var boulder_info := _extract_mesh_and_aabb(_local_mesh_abs("boulder_mossy_lod.glb"))
	var fern_info := _extract_mesh_and_aabb(_local_mesh_abs("fern_02_lod.glb"))
	var log_info := _extract_mesh_and_aabb(_local_mesh_abs("dead_tree_trunk_lod.glb"))

	# Natural 4X Resource Materials (Velvety Burgundy Grapevines & Warm Burnished Gold Ore Vein)
	var mat_gold_vein := StandardMaterial3D.new()
	mat_gold_vein.albedo_color = Color(0.85, 0.66, 0.22)
	mat_gold_vein.metallic = 0.86
	mat_gold_vein.roughness = 0.28
	mat_gold_vein.emission_enabled = true
	mat_gold_vein.emission = Color(0.88, 0.68, 0.20)
	mat_gold_vein.emission_energy_multiplier = 0.20

	var mat_ore_rock := StandardMaterial3D.new()
	mat_ore_rock.albedo_color = Color(0.24, 0.28, 0.34)
	mat_ore_rock.roughness = 0.86
	mat_ore_rock.metallic = 0.05

	var mat_grape_berry := StandardMaterial3D.new()
	mat_grape_berry.albedo_color = Color(0.36, 0.08, 0.30)
	mat_grape_berry.roughness = 0.34
	mat_grape_berry.metallic = 0.04
	mat_grape_berry.emission_enabled = true
	mat_grape_berry.emission = Color(0.30, 0.06, 0.24)
	mat_grape_berry.emission_energy_multiplier = 0.06

	var mat_vine_leaf := StandardMaterial3D.new()
	mat_vine_leaf.albedo_color = Color(0.22, 0.46, 0.22)
	mat_vine_leaf.roughness = 0.68

	var grass_mesh: Mesh = _extract_mesh_and_aabb(_shared_mesh_abs("foliage_grass_clump.glb"))["mesh"]
	var flower_mesh: Mesh = _extract_mesh_and_aabb(_shared_mesh_abs("foliage_wildflower_clump.glb"))["mesh"]
	var wheat_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_wheat_clump.glb"))["mesh"]
	var reed_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_reed_clump.glb"))["mesh"]
	var lily_mesh: Mesh = _extract_mesh_and_aabb(_local_mesh_abs("foliage_lily_pad.glb"))["mesh"]

	# Harmonious painterly foliage shaders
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

	# Pure-nature MultiMesh transform arrays
	var oak_xf: Array[Transform3D] = []
	var swamp_oak_xf: Array[Transform3D] = []
	var birch_xf: Array[Transform3D] = []
	var pine_xf: Array[Transform3D] = []
	var jungle_xf: Array[Transform3D] = []
	var boulder_xf: Array[Transform3D] = []
	var fern_xf: Array[Transform3D] = []
	var log_xf: Array[Transform3D] = []
	var grass_xf: Array[Transform3D] = []
	var flower_xf: Array[Transform3D] = []
	var flower_colors: Array[Color] = []
	var wheat_xf: Array[Transform3D] = []
	var reed_xf: Array[Transform3D] = []
	var lily_xf: Array[Transform3D] = []

	var pastel_palette: Array[Color] = [
		Color(1.00, 0.56, 0.74),  # rose pink
		Color(0.46, 0.80, 1.00),  # sky blue
		Color(1.00, 0.88, 0.24),  # golden buttercup
		Color(0.82, 0.58, 1.00),  # lavender
		Color(1.00, 0.99, 0.92),  # crisp ivory white
	]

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

	for h in _hexes:
		var q := int(h["q"])
		var r := int(h["r"])
		var biome: String = h["biome"]
		var cx := float(h["center_xz"][0])
		var cz := float(h["center_xz"][1])

		match biome:
			"sunlit_river_ford":
				# Natural stepping-stone boulders across the sunlit shallow river bend + shoreline reeds
				var ford_stones := [
					[cx - 1.10, cz - 0.55, 0.92],
					[cx - 0.30, cz - 0.12, 0.85],
					[cx + 0.45, cz + 0.32, 0.95],
					[cx + 1.20, cz + 0.78, 0.82],
				]
				for fs in ford_stones:
					var sx := float(fs[0])
					var sz := float(fs[1])
					var ext := float(fs[2])
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(bsc * 1.15, bsc * 0.62, bsc * 1.05))
					boulder_xf.append(Transform3D(b_bas, Vector3(sx, WATER_Y - 0.18, sz) + b_bas * b_off))
					_record_obstacle(sx, sz, ext * 0.55 + 0.65, "ford_boulder")
				for i in range(6):
					var a := (float(i) / 6.0) * TAU + rng.randf_range(-0.2, 0.2)
					var gx := cx + cos(a) * rng.randf_range(1.65, 2.05)
					var gz := cz + sin(a) * rng.randf_range(1.65, 2.05)
					var gy := terrain_height(gx, gz)
					if gy > WATER_Y - 0.05:
						reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.15)), Vector3(gx, gy - 0.04, gz)))

			"mountain_peak":
				var pfile: String = peak_files[(q * 3 + r * 5) % peak_files.size()]
				var p_inst := _instantiate_glb_abs(_local_mesh_abs(pfile))
				_apply_material_map(p_inst, {"Mat_MountainRock": mtn_smat})
				p_inst.position = Vector3(cx, terrain_height(cx, cz) - 0.65, cz)
				p_inst.scale = Vector3(rng.randf_range(0.95, 1.18), rng.randf_range(0.95, 1.26), rng.randf_range(0.95, 1.18))
				p_inst.rotation_degrees = Vector3(0.0, rng.randf_range(0.0, 360.0), 0.0)
				add_child(p_inst)
				_record_obstacle(cx, cz, 2.4, "mountain")

			"alpine_snow_ridge":
				var pfile: String = peak_files[(q + r * 2) % peak_files.size()]
				var p_inst := _instantiate_glb_abs(_local_mesh_abs(pfile))
				_apply_material_map(p_inst, {"Mat_MountainRock": mtn_smat})
				p_inst.position = Vector3(cx, terrain_height(cx, cz) - 0.55, cz)
				p_inst.scale = Vector3(0.74, 0.64, 0.74)
				p_inst.rotation_degrees = Vector3(0.0, rng.randf_range(0.0, 360.0), 0.0)
				add_child(p_inst)
				_record_obstacle(cx, cz, 1.85, "ridge")
				var a := rng.randf_range(0.0, TAU)
				var gx := cx + cos(a) * 1.65
				var gz := cz + sin(a) * 1.65
				pine_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.68, 0.85)), Vector3(gx, terrain_height(gx, gz) - 0.14, gz)))
				_record_obstacle(gx, gz, 0.45 + 0.75, "pine")

			"golden_wheatfield":
				# Pure wild golden steppe/prairie grain — ZERO wooden fences!
				for i in range(34):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.90 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.16:
						continue
					var sc := rng.randf_range(0.95, 1.34)
					wheat_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.90, 1.15), sc)), Vector3(gx, gy - 0.03, gz)))

			"clear_pond_lilypad":
				for i in range(5):
					var a := rng.randf_range(0.0, TAU)
					var rad := rng.randf_range(0.18, 1.05)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					if terrain_height(gx, gz) < WATER_Y - 0.10:
						lily_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.80, 1.25)), Vector3(gx, WATER_Y + 0.015, gz)))
				for i in range(6):
					var a := (float(i) / 6.0) * TAU + rng.randf_range(-0.22, 0.22)
					var rad := rng.randf_range(1.55, 2.02)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.18)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))
					_pond_reed_obs.append({"pos": Vector2(gx, gz), "r": 0.45})
				var ba := rng.randf_range(0.0, TAU)
				var bx := cx + cos(ba) * 1.78
				var bz := cz + sin(ba) * 1.78
				var bsc := 0.90 / maxf(b_max, 0.001)
				var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
				boulder_xf.append(Transform3D(b_bas, Vector3(bx, terrain_height(bx, bz) - 0.22, bz) + b_bas * b_off))
				_record_obstacle(bx, bz, 0.45 + 0.65, "pond_boulder")

			"swamp_marsh":
				var sa := rng.randf_range(0.0, TAU)
				var sx := cx + cos(sa) * 0.95
				var sz := cz + sin(sa) * 0.95
				var tilt := Basis(Vector3.UP, rng.randf_range(0.0, TAU)) * Basis(Vector3.RIGHT, rng.randf_range(-0.14, 0.14))
				swamp_oak_xf.append(Transform3D(tilt.scaled(Vector3.ONE * rng.randf_range(0.68, 0.86)), Vector3(sx, terrain_height(sx, sz) - 0.15, sz)))
				_record_obstacle(sx, sz, 0.50 + 0.75, "swamp_tree")
				if (q + r) % 2 == 0:
					var lx := cx - cos(sa) * 0.78
					var lz := cz - sin(sa) * 0.78
					var lsc := 1.95 / maxf(l_max, 0.001)
					var l_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * lsc)
					log_xf.append(Transform3D(l_bas, Vector3(lx, terrain_height(lx, lz) - 0.12, lz) + l_bas * l_off))
					_record_obstacle(lx, lz, 0.95 + 0.65, "swamp_log")
				for i in range(8):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.90 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.88, 1.28)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))
				for i in range(2):
					var a := rng.randf_range(0.0, TAU)
					var gx := cx + cos(a) * rng.randf_range(0.65, 1.75)
					var gz := cz + sin(a) * rng.randf_range(0.65, 1.75)
					var fsc := rng.randf_range(0.85, 1.15) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(gx, terrain_height(gx, gz) - 0.04, gz) + f_bas * f_off))

			"lush_jungle":
				for i in range(2):
					var a := float(i) * PI + rng.randf_range(-0.45, 0.45)
					var rad := rng.randf_range(0.60, 1.15)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var sc := rng.randf_range(0.88, 1.14)
					jungle_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.95, 1.12), sc)), Vector3(gx, terrain_height(gx, gz) - 0.16, gz)))
					_record_obstacle(gx, gz, 0.50 + 0.75, "jungle_tree")
				for i in range(3):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.75 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var fsc := rng.randf_range(1.40, 1.90) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(gx, terrain_height(gx, gz) - 0.05, gz) + f_bas * f_off))

			"nordic_pine_forest":
				var pine_n := 3 if (q + r) % 2 == 0 else 2
				for i in range(pine_n):
					var a := (float(i) / float(pine_n)) * TAU + rng.randf_range(-0.3, 0.3)
					var rad := rng.randf_range(0.58, 1.28)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					pine_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.82, 1.08)), Vector3(gx, terrain_height(gx, gz) - 0.14, gz)))
					_record_obstacle(gx, gz, 0.45 + 0.75, "pine")
				var fa := rng.randf_range(0.0, TAU)
				var fgx := cx + cos(fa) * 1.35
				var fgz := cz + sin(fa) * 1.35
				var fsc := rng.randf_range(0.75, 1.05) / maxf(f_max, 0.001)
				var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
				fern_xf.append(Transform3D(f_bas, Vector3(fgx, terrain_height(fgx, fgz) - 0.04, fgz) + f_bas * f_off))

			"autumn_birch_grove":
				# Vibrant autumn-gold & warm-amber birch trees for rich Civ-VI biome storytelling!
				for i in range(2):
					var a := float(i) * PI + rng.randf_range(-0.45, 0.45)
					var rad := rng.randf_range(0.55, 1.20)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					birch_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.84, 1.08)), Vector3(gx, terrain_height(gx, gz) - 0.12, gz)))
					_record_obstacle(gx, gz, 0.42 + 0.75, "birch")
				for i in range(8):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.80 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.22)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz))
					if i < 3:
						flower_xf.append(xf)
						flower_colors.append(pastel_palette[flower_colors.size() % pastel_palette.size()])
					else:
						grass_xf.append(xf)

			"oak_woodland":
				for i in range(2):
					var a := float(i) * PI + rng.randf_range(-0.45, 0.45)
					var gx := cx + cos(a) * 0.88
					var gz := cz + sin(a) * 0.88
					oak_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.82, 1.04)), Vector3(gx, terrain_height(gx, gz) - 0.12, gz)))
					_record_obstacle(gx, gz, 0.48 + 0.75, "oak")
				for i in range(9):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.85 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.28)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz)))

			"wildflower_meadow":
				# Calm, sunlit open emerald meadow with crisp pastel wildflower clusters
				for i in range(22):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.95 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var gy := terrain_height(gx, gz)
					if gy < WATER_Y + 0.22:
						continue
					var sc := rng.randf_range(0.88, 1.38)
					var xf := Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3(sc, sc * rng.randf_range(0.88, 1.18), sc)), Vector3(gx, gy - 0.03, gz))
					if i < 10:
						flower_xf.append(xf)
						flower_colors.append(pastel_palette[flower_colors.size() % pastel_palette.size()])
					else:
						grass_xf.append(xf)

			"rocky_crag_outcrop":
				# Pure wild granite/mossy boulder outcrop — ZERO barrels or quarry props!
				for i in range(2):
					var a := float(i) * PI + rng.randf_range(-0.5, 0.5)
					var rad := rng.randf_range(0.45, 1.10)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					var ext := rng.randf_range(1.25, 1.95)
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
					boulder_xf.append(Transform3D(b_bas, Vector3(gx, terrain_height(gx, gz) - ext * 0.24, gz) + b_bas * b_off))
					_record_obstacle(gx, gz, ext * 0.52 + 0.65, "crag_boulder")
				for i in range(2):
					var fa := rng.randf_range(0.0, TAU)
					var fgx := cx + cos(fa) * 1.45
					var fgz := cz + sin(fa) * 1.45
					var fsc := rng.randf_range(0.80, 1.15) / maxf(f_max, 0.001)
					var f_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * fsc)
					fern_xf.append(Transform3D(f_bas, Vector3(fgx, terrain_height(fgx, fgz) - 0.04, fgz) + f_bas * f_off))

			"reed_wetland":
				for i in range(10):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.90 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					reed_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.88, 1.28)), Vector3(gx, terrain_height(gx, gz) - 0.04, gz)))
				for i in range(8):
					var a := rng.randf_range(0.0, TAU)
					var rad := 1.90 * sqrt(rng.randf())
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.22)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz)))

			"resource_wine_vines":
				# Natural wild sunlit grapevine mounds studded with deep-purple grape clusters (ZERO human trellises!)
				var vine_offsets := [
					[0.0, 0.0, 1.48],
					[1.15, 0.55, 1.25],
					[-1.12, 0.62, 1.28],
					[0.65, -1.08, 1.22],
					[-0.78, -0.96, 1.18],
				]
				for vo in vine_offsets:
					var vx := cx + float(vo[0])
					var vz := cz + float(vo[1])
					var vsc := float(vo[2])
					var vine := _instantiate_glb_abs(_local_mesh_abs("resource_grapevine.glb"))
					_apply_material_map(vine, {"Mat_VineLeaf": mat_vine_leaf, "Mat_GrapeBerry": mat_grape_berry})
					vine.position = Vector3(vx, terrain_height(vx, vz) - 0.04, vz)
					vine.scale = Vector3.ONE * vsc
					vine.rotation_degrees = Vector3(0.0, rng.randf_range(0.0, 360.0), 0.0)
					add_child(vine)
					_record_obstacle(vx, vz, 0.65 * vsc + 0.55, "wine_vine")
				for i in range(8):
					var a := rng.randf_range(0.0, TAU)
					var rad := rng.randf_range(1.15, 1.95)
					var gx := cx + cos(a) * rad
					var gz := cz + sin(a) * rad
					grass_xf.append(Transform3D(Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * rng.randf_range(0.85, 1.20)), Vector3(gx, terrain_height(gx, gz) - 0.03, gz)))

			"resource_gold_vein":
				# Dramatic natural dark-slate rock outcrop pierced by gleaming true-metallic gold ore veins!
				var gold_spots := [
					[0.0, 0.0, 1.65, 18.0],
					[1.18, 0.68, 1.02, 140.0],
					[-1.12, -0.52, 0.96, 265.0],
				]
				for gs in gold_spots:
					var ox := cx + float(gs[0])
					var oz := cz + float(gs[1])
					var osc := float(gs[2])
					var ore := _instantiate_glb_abs(_local_mesh_abs("resource_gold_outcrop.glb"))
					_apply_material_map(ore, {"Mat_OreRock": mat_ore_rock, "Mat_GoldVein": mat_gold_vein})
					ore.position = Vector3(ox, terrain_height(ox, oz) - 0.16, oz)
					ore.scale = Vector3.ONE * osc
					ore.rotation_degrees = Vector3(0.0, float(gs[3]), 0.0)
					add_child(ore)
					_record_obstacle(ox, oz, 0.85 * osc + 0.65, "gold_outcrop")
				# Subtle warm golden shimmer glints catching the morning sun above the gold vein
				var glint := GPUParticles3D.new()
				glint.name = "GoldVeinShimmer"
				glint.position = Vector3(cx, terrain_height(cx, cz) + 1.15, cz)
				glint.amount = 18
				glint.lifetime = 2.4
				glint.preprocess = 2.0
				glint.fixed_fps = 30
				var gmat := ParticleProcessMaterial.new()
				gmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
				gmat.emission_sphere_radius = 1.45
				gmat.direction = Vector3(0.0, 1.0, 0.0)
				gmat.spread = 22.0
				gmat.initial_velocity_min = 0.12
				gmat.initial_velocity_max = 0.32
				gmat.gravity = Vector3(0.0, 0.05, 0.0)
				gmat.scale_min = 0.7
				gmat.scale_max = 1.3
				var ggrad := Gradient.new()
				ggrad.set_offset(0, 0.0)
				ggrad.set_color(0, Color(1.0, 0.92, 0.45, 0.0))
				ggrad.add_point(0.35, Color(1.0, 0.88, 0.35, 0.92))
				ggrad.set_offset(ggrad.get_point_count() - 1, 1.0)
				ggrad.set_color(ggrad.get_point_count() - 1, Color(1.0, 0.82, 0.25, 0.0))
				var ggrad_tex := GradientTexture1D.new()
				ggrad_tex.gradient = ggrad
				gmat.color_ramp = ggrad_tex
				glint.process_material = gmat
				var gm := SphereMesh.new()
				gm.radius = 0.048
				gm.height = 0.096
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
				# Pure natural shore boulder on dry ground — ZERO jetties or human props!
				var a := rng.randf_range(0.0, TAU)
				var gx := cx + cos(a) * 1.45
				var gz := cz + sin(a) * 1.45
				if terrain_height(gx, gz) > WATER_Y + 0.05:
					var ext := rng.randf_range(0.85, 1.35)
					var bsc := ext / maxf(b_max, 0.001)
					var b_bas := Basis(Vector3.UP, rng.randf_range(0.0, TAU)).scaled(Vector3.ONE * bsc)
					boulder_xf.append(Transform3D(b_bas, Vector3(gx, terrain_height(gx, gz) - ext * 0.24, gz) + b_bas * b_off))
					_record_obstacle(gx, gz, ext * 0.50 + 0.65, "shore_boulder")

	_create_multimesh(oak_info["mesh"], oak_xf, true)
	_create_multimesh(swamp_oak_info["mesh"], swamp_oak_xf, true)
	_create_multimesh(birch_info["mesh"], birch_xf, true)
	_create_multimesh(pine_info["mesh"], pine_xf, true)
	_create_multimesh(jungle_info["mesh"], jungle_xf, true)
	_create_multimesh(boulder_info["mesh"], boulder_xf, true)
	_create_multimesh(fern_info["mesh"], fern_xf, false)
	_create_multimesh(log_info["mesh"], log_xf, false)
	_create_multimesh(grass_mesh, grass_xf, false)
	_create_multimesh(flower_mesh, flower_xf, false, flower_colors)
	_create_multimesh(wheat_mesh, wheat_xf, false)
	_create_multimesh(reed_mesh, reed_xf, false)
	_create_multimesh(lily_mesh, lily_xf, false)


# ---------------------------------------------------------------------------
# Pure Wild Animated Nature (5 Crisp Wild Species — ZERO Sheep!)
# Enforced: Max 1 Species/Hex, Spaced >= 2 Hexes Apart, ZERO Obstacles Collisions!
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
	mmi.custom_aabb = AABB(Vector3(-36.0, -4.0, -32.0), Vector3(72.0, 24.0, 64.0))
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
		if p.distance_to(hex_center) > 1.85:
			return false
		if terrain_height(p.x, p.y) < 0.18:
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
	var occupied_hexes: Dictionary = {}  # Vector2i -> species name

	# 1. Hopping Bunnies (7 bunnies across 4 separated open wildflower_meadow hexes — 100% obstacle & water free!)
	var mat_bunny_fur := StandardMaterial3D.new()
	mat_bunny_fur.albedo_color = Color(0.86, 0.68, 0.48)
	mat_bunny_fur.roughness = 0.84
	var bunny_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_bunny.glb"), {"Mat_BunnyFur": mat_bunny_fur})["mesh"]
	_bunny_agents.clear()
	var bunny_candidates: Array[Vector2i] = [Vector2i(5, 5)]
	for c in _hex_coords_by_biome(["wildflower_meadow"]):
		if c != Vector2i(5, 5):
			bunny_candidates.append(c)
	var bunny_hexes: Array[Vector2i] = []
	for c in bunny_candidates:
		if bunny_hexes.size() >= 4:
			break
		if _can_claim_wildlife_hex(c, "bunny", occupied_hexes, 2, 2):
			occupied_hexes[c] = "bunny"
			bunny_hexes.append(c)
	for hc in bunny_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		var per_hex := 2 if hc == Vector2i(5, 5) else 2
		for _b in range(per_hex):
			if _bunny_agents.size() >= 8:
				break
			var placed := false
			for _attempt in range(48):
				var off := Vector2(rng.randf_range(-0.95, 0.95), rng.randf_range(-0.95, 0.95))
				var rad := rng.randf_range(0.32, 0.56)
				var home := center + off
				if _is_bunny_path_safe(home, rad, center):
					_bunny_agents.append({
						"home": home,
						"hex": hc,
						"radius": rad,
						"speed": rng.randf_range(0.55, 0.82),
						"phase": rng.randf_range(0.0, TAU),
						"scale": rng.randf_range(1.02, 1.18),
					})
					placed = true
					break
			if not placed and _is_bunny_path_safe(center, 0.25, center):
				_bunny_agents.append({
					"home": center,
					"hex": hc,
					"radius": 0.25,
					"speed": 0.65,
					"phase": rng.randf_range(0.0, TAU),
					"scale": 1.08,
				})
	_bunny_mm = _create_dynamic_multimesh(bunny_mesh, _bunny_agents.size(), true)

	# 2. Swimming Ducks (7 ducks across 3–4 separated clear_pond_lilypad hexes — strictly inside open water!)
	var duck_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_duck.glb"))["mesh"]
	_duck_agents.clear()
	var duck_candidates: Array[Vector2i] = [Vector2i(3, 5)]
	for c in _hex_coords_by_biome(["clear_pond_lilypad"]):
		if c != Vector2i(3, 5):
			duck_candidates.append(c)
	var duck_hexes: Array[Vector2i] = []
	for c in duck_candidates:
		if duck_hexes.size() >= 4:
			break
		if _can_claim_wildlife_hex(c, "duck", occupied_hexes, 2, 2):
			occupied_hexes[c] = "duck"
			duck_hexes.append(c)
	for hc in duck_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		var per_pond := 3 if hc == Vector2i(3, 5) else 2
		for idx in range(per_pond):
			if _duck_agents.size() >= 8:
				break
			var rx := 0.56 + float(idx) * 0.14
			var rz := 0.48 + float(idx) * 0.12
			var fig8 := (idx == 0)
			# Shrink loop gently if needed until 100% open-water & reed-free
			while rx > 0.22 and not _is_duck_path_safe(center, rx, rz, fig8):
				rx *= 0.85
				rz *= 0.85
			if _is_duck_path_safe(center, rx, rz, fig8):
				_duck_agents.append({
					"center": center,
					"hex": hc,
					"rx": rx,
					"rz": rz,
					"figure8": fig8,
					"speed": 0.40 + float(idx) * 0.10,
					"phase": float(idx) * 2.1 + rng.randf_range(0.0, 0.5),
					"scale": rng.randf_range(1.22, 1.38),
				})
	_duck_mm = _create_dynamic_multimesh(duck_mesh, _duck_agents.size(), true)

	# 3. Fluttering Pastel Butterflies (12 butterflies across 4 separated golden_wheatfield / wildflower_meadow hexes, >=2 hexes from other species!)
	var bfly_wing_mat := _make_wing_shader_mat(Color.WHITE, true, 18.0, 0.72, 0.012, 0.48)
	var bfly_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_butterfly.glb"), {"Mat_ButterflyWing": bfly_wing_mat})["mesh"]
	var bfly_palette: Array[Color] = [
		Color(1.00, 0.90, 0.28),
		Color(0.46, 0.84, 1.00),
		Color(1.00, 0.54, 0.72),
		Color(0.84, 0.62, 1.00),
	]
	var bfly_colors: Array[Color] = []
	_butterfly_agents.clear()
	var bfly_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["golden_wheatfield", "wildflower_meadow"]):
		if bfly_hexes.size() >= 4:
			break
		if _can_claim_wildlife_hex(c, "butterfly", occupied_hexes, 2, 2):
			occupied_hexes[c] = "butterfly"
			bfly_hexes.append(c)
	for hc in bfly_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		for i in range(3):
			_butterfly_agents.append({
				"center": center,
				"hex": hc,
				"radius": rng.randf_range(0.80, 1.45),
				"height": rng.randf_range(0.75, 1.45),
				"speed": rng.randf_range(0.65, 1.05),
				"phase": rng.randf_range(0.0, TAU),
				"scale": rng.randf_range(1.42, 1.72),
			})
			bfly_colors.append(bfly_palette[bfly_colors.size() % bfly_palette.size()])
	_butterfly_mm = _create_dynamic_multimesh(bfly_mesh, _butterfly_agents.size(), false, bfly_colors)

	# 4. Hovering Turquoise Dragonflies (7 dragonflies across 3 separated reed_wetland / swamp_marsh hexes, >=2 hexes from other species!)
	var dfly_wing_mat := _make_wing_shader_mat(Color(0.74, 0.98, 1.0), false, 34.0, 0.42, 0.015, 0.25)
	var dfly_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_dragonfly.glb"), {"Mat_DragonflyWing": dfly_wing_mat})["mesh"]
	_dragonfly_agents.clear()
	var dfly_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["reed_wetland", "swamp_marsh"]):
		if dfly_hexes.size() >= 3:
			break
		if _can_claim_wildlife_hex(c, "dragonfly", occupied_hexes, 2, 2):
			occupied_hexes[c] = "dragonfly"
			dfly_hexes.append(c)
	for hc in dfly_hexes:
		var center := _hex_center_xz(hc.x, hc.y)
		var per_h := 3 if dfly_hexes.find(hc) == 0 else 2
		for i in range(per_h):
			_dragonfly_agents.append({
				"center": center,
				"hex": hc,
				"radius": 0.85 + float(i) * 0.24,
				"height": 0.46 + float(i) * 0.20,
				"speed": 0.92 + float(i) * 0.20,
				"phase": float(i) * 2.1 + rng.randf_range(0.0, 0.4),
				"scale": rng.randf_range(1.32, 1.54),
			})
	_dragonfly_mm = _create_dynamic_multimesh(dfly_mesh, _dragonfly_agents.size(), false)

	# 5. Soaring Birds (6 graceful birds circling high over the alpine mountain peaks!)
	var bird_wing_mat := _make_wing_shader_mat(Color(0.46, 0.34, 0.24), false, 4.8, 0.38, 0.055, 0.78)
	var bird_mesh: Mesh = _extract_mesh_and_aabb(_wildlife_mesh_abs("animal_bird.glb"), {"Mat_BirdWing": bird_wing_mat})["mesh"]
	_bird_agents.clear()
	var bird_hexes: Array[Vector2i] = []
	for c in _hex_coords_by_biome(["mountain_peak", "alpine_snow_ridge"]):
		if bird_hexes.size() >= 3:
			break
		if _can_claim_wildlife_hex(c, "bird", occupied_hexes, 2, 2):
			occupied_hexes[c] = "bird"
			bird_hexes.append(c)
	for i in range(6):
		var hc: Vector2i = bird_hexes[i % max(bird_hexes.size(), 1)]
		var center := _hex_center_xz(hc.x, hc.y)
		_bird_agents.append({
			"center": center,
			"hex": hc,
			"radius": rng.randf_range(5.5, 9.5),
			"altitude": rng.randf_range(9.4, 12.6),
			"speed": rng.randf_range(0.22, 0.30),
			"phase": float(i) * 1.05,
			"scale": rng.randf_range(1.55, 1.75),
		})
	_bird_mm = _create_dynamic_multimesh(bird_mesh, _bird_agents.size(), true)

	# Verify exact cross-species hex separation & zero wildlife collisions!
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

	# 1. Hopping Bunnies (verified obstacle-free & dry-ground parabolic hops!)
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

	# 2. Gliding Ducks (strictly in verified open pond water)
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

	# 3. Fluttering Pastel Butterflies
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

	# 4. Hovering & Darting Dragonflies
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

	# 5. Soaring Birds high over snow-capped peaks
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

	# Subtle golden pulse on hex selection ring if visible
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
	for step in range(1, 180):
		var t := float(step) * 0.65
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
	top_pill.offset_left = -730
	top_pill.offset_right = -18
	top_pill.offset_top = 16
	top_pill.offset_bottom = 54
	top_pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(top_pill)

	_hud_controls_label = Label.new()
	_hud_controls_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_hud_controls_label.add_theme_font_size_override("font_size", 14)
	_hud_controls_label.add_theme_color_override("font_color", Color(0.96, 0.94, 0.88))
	_hud_controls_label.text = "[G] Hex-Gitter · [1–4] Kamera (1 Flusstal · 2 Taktik · 3 Wildnis · 4 Teich) · Maus: Schwenken/Drehen/Zoom · 60 FPS"
	top_pill.add_child(_hud_controls_label)

	_hud_tile_panel = PanelContainer.new()
	_hud_tile_panel.add_theme_stylebox_override("panel", _make_glass_style(14))
	_hud_tile_panel.anchor_left = 0.0
	_hud_tile_panel.anchor_right = 0.0
	_hud_tile_panel.anchor_top = 1.0
	_hud_tile_panel.anchor_bottom = 1.0
	_hud_tile_panel.offset_left = 20
	_hud_tile_panel.offset_right = 440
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
# Interactive Input Handling (Pan, Orbit, Zoom, 1-4 Presets, G Hex Toggle, Click Pick)
# ---------------------------------------------------------------------------
func _unhandled_input(event: InputEvent) -> void:
	if not _interactive_mode:
		return

	if event is InputEventKey and event.pressed and not event.echo:
		var ke := event as InputEventKey
		match ke.keycode:
			KEY_G:
				_hex_grid_on = not _hex_grid_on
				_set_hex_grid(0.40 if _hex_grid_on else 0.0)
			KEY_1:
				_jump_interactive_preset("nature_valley", false)
			KEY_2:
				_jump_interactive_preset("tactical", false)
			KEY_3:
				_jump_interactive_preset("wide", false)
			KEY_4:
				_jump_interactive_preset("pond_ducks", false)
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
			_tgt_dist = clampf(_tgt_dist * 0.88, 6.0, 62.0)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_tgt_dist = clampf(_tgt_dist * 1.13, 6.0, 62.0)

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
				_tgt_target.x = clampf(_tgt_target.x, -26.0, 26.0)
				_tgt_target.z = clampf(_tgt_target.z, -22.0, 22.0)
		elif _rmb_down:
			_tgt_yaw -= mm.relative.x * 0.0055
			_tgt_pitch = clampf(_tgt_pitch + mm.relative.y * 0.0045, deg_to_rad(22.0), deg_to_rad(72.0))


func _update_interactive_camera(delta: float) -> void:
	var pan_dir := Vector2.ZERO
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP): pan_dir.y += 1.0
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN): pan_dir.y -= 1.0
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT): pan_dir.x += 1.0
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT): pan_dir.x -= 1.0
	if pan_dir.length_squared() > 0.001:
		pan_dir = pan_dir.normalized()
		var spd := maxf(_cam_dist * 0.72, 8.0) * delta
		var right := Vector3(cos(_cam_yaw), 0.0, -sin(_cam_yaw))
		var fwd := Vector3(-sin(_cam_yaw), 0.0, -cos(_cam_yaw))
		_tgt_target += (right * pan_dir.x + fwd * pan_dir.y) * spd
		_tgt_target.x = clampf(_tgt_target.x, -26.0, 26.0)
		_tgt_target.z = clampf(_tgt_target.z, -22.0, 22.0)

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
			_hud_controls_label.text = "[G] Hex-Gitter (%s) · [1–4] Kamera · Maus: Schwenken / Drehen / Zoom / Feld wählen · %d FPS" % [grid_txt, int(roundf(_fps_display))]


# ---------------------------------------------------------------------------
# 20-Second Deterministic Pure-Nature Flyover Spline (600 frames @ 30 FPS)
# ---------------------------------------------------------------------------
func _update_clip_camera(frame_idx: int) -> void:
	var u := clampf(float(frame_idx) / float(CLIP_TOTAL_FRAMES - 1), 0.0, 1.0)
	var p_valley := _get_camera_preset("nature_valley")
	var p_pond := _get_camera_preset("pond_ducks")
	var p_tact := _get_camera_preset("tactical")
	var p_wide := _get_camera_preset("wide")

	var pos: Vector3
	var look: Vector3
	if u < 0.28:
		var t := _smoothstep_f(0.0, 0.28, u)
		var p0: Vector3 = p_valley["pos"] + Vector3(1.8, -0.3, 0.8)
		var p1: Vector3 = p_valley["pos"] + Vector3(-1.8, 0.5, 0.3)
		pos = p0.lerp(p1, t)
		look = p_valley["look"]
		cam.fov = 38.0
	elif u < 0.56:
		var t := _smoothstep_f(0.28, 0.56, u)
		pos = (p_valley["pos"] + Vector3(-1.8, 0.5, 0.3)).lerp(p_pond["pos"], t)
		look = (p_valley["look"] as Vector3).lerp(p_pond["look"], t)
		cam.fov = lerpf(38.0, 36.0, t)
	elif u < 0.80:
		var t := _smoothstep_f(0.56, 0.80, u)
		pos = (p_pond["pos"] as Vector3).lerp(p_tact["pos"], t)
		look = (p_pond["look"] as Vector3).lerp(p_tact["look"], t)
		cam.fov = lerpf(36.0, 35.0, t)
	else:
		var t := _smoothstep_f(0.80, 1.0, u)
		pos = (p_tact["pos"] as Vector3).lerp(p_wide["pos"], t)
		look = (p_tact["look"] as Vector3).lerp(p_wide["look"], t)
		cam.fov = lerpf(35.0, 36.0, t)

	var hex_alpha := (_smoothstep_f(0.46, 0.56, u) * (1.0 - _smoothstep_f(0.82, 0.90, u))) * 0.40
	_set_hex_grid(hex_alpha)
	cam.position = pos
	cam.look_at(look, Vector3.UP)


# ---------------------------------------------------------------------------
# Frame Loop
# ---------------------------------------------------------------------------
func _process(delta: float) -> void:
	_animate_living_world(delta)

	if shot_mode == "clip":
		_update_clip_camera(_clip_frame)
		_clip_frame += 1
		return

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
