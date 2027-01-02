extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

# Interactive 4X Camera (smooth orbit/pan/zoom + WASD + [1-5] 12x12 or [1-4] 5x5 presets)
# + [G] subtle land-only Hex Grid toggle + [H] HUD toggle + [F1/F2] live style HUD refresh
# + Left-Click Hex Selection Ring & Bilingual German/English HUD reading directly from C# Blueprint!

const CAMERA_PRESETS_40X40 := {
	"hero": {
		"label": "1: 40x40 Grand Continent & Wide Meadows (46 deg Startup Vista)",
		"pos": Vector3(-30.0, 80.0, 76.0),
		"target": Vector3(-22.0, 0.0, -4.0),
		"fov": 38.5,
	},
	"wide": {
		"label": "2: Full 40x40 Earth — Grand Main Continent & Separate Eastern Neighbor Island (1,600 Hexes)",
		"pos": Vector3(-68.0, 122.0, 158.0),
		"target": Vector3(6.0, 1.0, 4.0),
		"fov": 40.5,
	},
	"alpine": {
		"label": "3: Northern Alpine Range, Glacial Lakes & Pine Taiga",
		"pos": Vector3(-44.0, 22.0, -18.0),
		"target": Vector3(-24.0, 3.5, -62.0),
		"fov": 35.5,
	},
	"close": {
		"label": "4: Wide Contiguous Horse Pastures & Open Green Meadows",
		"pos": Vector3(-42.0, 14.5, 22.0),
		"target": Vector3(-28.0, 0.5, -4.0),
		"fov": 35.5,
	},
	"south": {
		"label": "5: Eastern Sea Strait & Separate Neighbor Island (Volcano, Bay & Vineyards)",
		"pos": Vector3(36.0, 38.0, 72.0),
		"target": Vector3(66.0, 1.2, 10.0),
		"fov": 37.5,
	},
	"liguria_strategic": {
		"label": "6: #129 Liguria Strategic — Gulf of Genoa, Maritime Alps & Ligurian Apennines",
		"pos": Vector3(4.0, 26.0, -34.0),
		"target": Vector3(10.0, 1.5, -74.0),
		"fov": 35.5,
	},
	"liguria_mid": {
		"label": "6b: #129 Liguria Mid — Genoa Bay Headlands & Sunlit Beach",
		"pos": Vector3(6.2, 18.0, -45.0),
		"target": Vector3(10.1, 1.5, -74.0),
		"fov": 35.0,
	},
	"liguria_close": {
		"label": "7: #129 Liguria Close — Genoa Shoreline, Coastal Valley & Rising Ridge",
		"pos": Vector3(8.5, 11.5, -55.0),
		"target": Vector3(10.2, 1.6, -74.2),
		"fov": 34.5,
	},
}

const CAMERA_PRESETS_32X32 := {
	"hero": {
		"label": "1: 32x32 4X Strategy Overview (46 deg Startup Vista — Alpine Peaks, 4 Rivers, Heartland & Inland Sea)",
		"pos": Vector3(-8.0, 74.0, 72.0),
		"target": Vector3(-2.0, 0.0, -4.0),
		"fov": 38.5,
	},
	"wide": {
		"label": "2: Full 32x32 Grand Continent, Sheltered Inland Sea, Archipelago & Outer Islands (1,024 Hexes)",
		"pos": Vector3(-72.0, 96.0, 128.0),
		"target": Vector3(0.0, 1.0, 4.0),
		"fov": 40.0,
	},
	"alpine": {
		"label": "3: Northern Fjords, Ice Caverns, Crater Lakes & Interlocking Alpine Massifs",
		"pos": Vector3(-28.0, 18.0, -14.0),
		"target": Vector3(0.0, 3.5, -54.0),
		"fov": 35.5,
	},
	"close": {
		"label": "4: Heartland Details Close-Up — Tea Terraces, Heather, Edelweiss, Truffles, Salt, Obsidian & Butterflies",
		"pos": Vector3(-16.5, 11.2, -11.5),
		"target": Vector3(-4.5, 0.8, -26.0),
		"fov": 34.5,
	},
	"details_closeup": {
		"label": "4b: Civitas #126 Details Close-Up — Tea, Coffee, Silk, Salt, Obsidian, Truffles, Heather, Edelweiss & Butterflies",
		"pos": Vector3(-5.5, 11.2, -11.5),
		"target": Vector3(3.5, 0.8, -25.0),
		"fov": 35.5,
	},
	"south": {
		"label": "5: Southern Archipelago, Coral/Shell Lagoons, Cypress Swamps & Active Volcano",
		"pos": Vector3(-18.0, 22.0, 76.0),
		"target": Vector3(12.0, 1.4, 24.0),
		"fov": 36.0,
	},
	"volcano_close": {
		"label": "6: Jagged Dark-Basalt Volcano & Crusted-Basalt Magma Caldera Close-Up",
		"pos": Vector3(44.0, 10.5, 12.5),
		"target": Vector3(53.5, 2.8, -2.5),
		"fov": 34.5,
	},
	"crab_beach": {
		"label": "7: Articulated Coastal Crabs, Shell Lagoon & Wheeling Seagulls Close-Up",
		"pos": Vector3(-46.5, 5.2, -1.5),
		"target": Vector3(-48.5, 0.4, -10.5),
		"fov": 34.0,
	},
}

const CAMERA_PRESETS_24X24 := {
	"hero": {
		"label": "1: 4X Strategy Overview (Northern Peaks, Rivers, Heartland, Western Chalk Island & Eastern Sea)",
		"pos": Vector3(-4.0, 62.0, 56.0),
		"target": Vector3(1.0, 0.0, -5.0),
		"fov": 38.5,
	},
	"low_panorama": {
		"label": "1b: Miniaturwelt-Panorama (Low Horizon River Valley, Meadows, Woodlands & Alpine Peaks)",
		"pos": Vector3(-19.5, 14.2, 32.0),
		"target": Vector3(1.5, 4.2, -20.0),
		"fov": 35.5,
	},
	"wide": {
		"label": "2: Full 24x24 Grand Continent (576 Miniature Worlds)",
		"pos": Vector3(-56.0, 72.0, 98.0),
		"target": Vector3(0.0, 1.0, 2.0),
		"fov": 40.0,
	},
	"alpine": {
		"label": "3: Alpine Panorama — Sculpted Massifs, Layered Forests & Carved River Valley",
		"pos": Vector3(-22.0, 14.8, -4.0),
		"target": Vector3(2.0, 3.4, -38.0),
		"fov": 35.0,
	},
	"close": {
		"label": "4: Micro-World Close-Up — Sunflowers, Lavender, Vineyards & Woodland Edge",
		"pos": Vector3(-13.5, 8.2, 6.5),
		"target": Vector3(-3.5, 0.8, -12.5),
		"fov": 34.5,
	},
	"south": {
		"label": "5: South Coast & Savanna — Jungle, Coral Lagoons, Mesas & Oases",
		"pos": Vector3(-14.0, 16.5, 54.0),
		"target": Vector3(12.0, 1.4, 14.0),
		"fov": 35.5,
	},
	"panorama_profile": {
		"label": "4b: Low-Angle Side-Profile Close-Up (Sunflowers, Grounded Wildlife & Fluffy Trees)",
		"pos": Vector3(-6.2, 4.6, -2.5),
		"target": Vector3(-1.2, 0.7, -14.2),
		"fov": 34.0,
	},
	"wildlife": {
		"label": "6: Close-Up Living Wildlife, Mixed Forest & Heartland Meadows",
		"pos": Vector3(-12.5, 9.2, -3.5),
		"target": Vector3(-8.2, 0.7, -17.8),
		"fov": 36.0,
	},
	"critters": {
		"label": "7: Close-Up Savanna, Orchid Rainforest, Giant Ferns & 1/4-Scale Critters",
		"pos": Vector3(4.5, 8.2, 34.5),
		"target": Vector3(7.2, 0.5, 22.0),
		"fov": 35.5,
	},
	"horses_close": {
		"label": "8: Tight Close-Up Organic Horses, Deer & Meadow Bunnies",
		"pos": Vector3(15.5, 4.6, -4.8),
		"target": Vector3(18.0, 0.5, -12.0),
		"fov": 35.0,
	},
	"savanna_close": {
		"label": "9: Tight Close-Up Savanna Lions, Elephants, Camels & 1/4-Scale Critters",
		"pos": Vector3(11.5, 5.6, 29.8),
		"target": Vector3(10.8, 0.5, 21.2),
		"fov": 35.0,
	},
	"coast_fish": {
		"label": "10: Coastal Cove Water-Only Fish, Tuna & Whale Verification",
		"pos": Vector3(-32.0, 9.5, -28.0),
		"target": Vector3(-34.0, 0.1, -41.5),
		"fov": 36.0,
	},
	"storm_horizon": {
		"label": "11: Distant Horizon Anvil Thunderclouds & Clear Island Focus",
		"pos": Vector3(-18.0, 17.5, 42.0),
		"target": Vector3(0.0, 3.0, -34.0),
		"fov": 40.0,
	},
	"volcano_night": {
		"label": "12: Active Volcanic Caldera, Molten Crater Glow & Night Fireflies",
		"pos": Vector3(23.5, 11.8, 22.5),
		"target": Vector3(42.5, 3.2, 7.2),
		"fov": 36.5,
	},
}

const CAMERA_PRESETS_12X12 := {
	"wide": {
		"label": "1: Full 12x12 Organic Continent",
		"pos": Vector3(-34.0, 44.0, 56.0),
		"target": Vector3(0.0, 0.8, 0.5),
		"fov": 38.5,
	},
	"earthrise": {
		"label": "1b: Lunar Earthrise Vista (Sunken Craters, Maria & Earth above Horizon)",
		"pos": Vector3(10.0, 12.5, 34.0),
		"target": Vector3(-2.0, 4.0, -10.0),
		"fov": 40.0,
	},
	"north": {
		"label": "2: Northern Alps, Glacial Lake & Waterfall",
		"pos": Vector3(-11.5, 16.5, 2.5),
		"target": Vector3(0.2, 2.4, -17.5),
		"fov": 37.0,
	},
	"heartland": {
		"label": "3: Heartland Lakes, Cherry Blossoms & Vineyards",
		"pos": Vector3(-16.5, 15.2, 18.8),
		"target": Vector3(-1.5, 0.6, -1.2),
		"fov": 38.0,
	},
	"south": {
		"label": "4: Jungle, Swamp & Turquoise Coral Bay",
		"pos": Vector3(-14.0, 15.8, 35.5),
		"target": Vector3(1.5, 0.4, 15.2),
		"fov": 38.5,
	},
	"desert": {
		"label": "5: Desert Dunes & Twin Palm Oases",
		"pos": Vector3(26.5, 14.5, 31.5),
		"target": Vector3(15.5, 0.6, 12.5),
		"fov": 38.0,
	},
}

const CAMERA_PRESETS_5X5 := {
	"wide": {
		"label": "1: Full 5x5 Organic Miniature World",
		"pos": Vector3(-17.8, 23.2, 29.5),
		"target": Vector3(-0.2, 0.3, 0.6),
		"fov": 39.0,
	},
	"north": {
		"label": "2: Eroded Alpine Peaks, River & Canopies",
		"pos": Vector3(-5.8, 9.2, 11.8),
		"target": Vector3(0.4, 1.1, -4.4),
		"fov": 37.5,
	},
	"south": {
		"label": "3: Vineyard, Wheat, Swamp, Jungle & Oasis",
		"pos": Vector3(-12.2, 9.6, 18.6),
		"target": Vector3(-0.8, 0.3, 3.6),
		"fov": 39.5,
	},
	"river": {
		"label": "4: Mountain-to-Sea River Vista",
		"pos": Vector3(-13.5, 7.8, 18.4),
		"target": Vector3(-1.2, 0.4, 2.2),
		"fov": 38.0,
	},
}

static var active_default_exit_up_threshold: float = 290.0

var cam: Camera3D
var active_preset: String = "wide"
var hex_grid_enabled: bool = false
var hex_grid_current: float = 0.0
var hud_visible: bool = true

var _loader: BlueprintLoader
var _terrain_mat: ShaderMaterial
var _presets: Dictionary = CAMERA_PRESETS_12X12
var _hud_layer: CanvasLayer
var _hud_status_label: Label
var _hud_hex_label: Label

var _target_focus := Vector3.ZERO
var _current_focus := Vector3.ZERO
var _target_yaw: float = -0.55
var _current_yaw: float = -0.55
var _target_pitch: float = 0.65
var _current_pitch: float = 0.65
var _target_dist: float = 65.0
var _current_dist: float = 65.0
var _target_fov: float = 38.5
var _current_fov: float = 38.5
var _min_dist: float = 8.0
var _max_dist: float = 115.0
var _exit_up_threshold: float = 122.0
var _exit_up_target_max: float = 128.0
var _landing_from_system_dist: float = 96.0
var _default_max_dist: float = 115.0
var _default_exit_up_threshold: float = 122.0
var _default_exit_up_target_max: float = 128.0
var _default_landing_from_system_dist: float = 96.0
var _pending_exit_up: bool = false
var _zoom_transition_locked: bool = false
var _pan_limit_x: float = 36.0
var _pan_limit_z: float = 32.0
var _custom_min_dist_override: float = -1.0
var _custom_exit_up_override: float = -1.0
var zoom_speed_mult: float = 1.0
var pan_speed_mult: float = 1.0

var _is_orbiting := false
var _is_panning := false
var _mouse_down_pos := Vector2.ZERO
var _mouse_dragged := false
var _zoom_anchor_active := false
var _zoom_anchor_world := Vector3.ZERO
var _zoom_anchor_ray_dir := Vector3.DOWN
var _zoom_anchor_plane_y: float = 0.35
var _selected_tile: Dictionary = {}
var on_hex_selected: Callable
var on_zoom_exit_up: Callable
var on_preset_applied: Callable
var _fps_accum: float = 0.0
var _fps_frames: int = 0
var _display_fps: float = 0.0


func build(parent: Node3D, loader: BlueprintLoader, terrain_mat: ShaderMaterial, hide_hud: bool) -> void:
	_configure_bounds(loader, terrain_mat)

	cam = Camera3D.new()
	cam.name = "Civitas4XCamera"
	cam.near = 0.16
	cam.far = 2800.0
	cam.current = true
	parent.add_child(cam)

	_build_hud(parent)
	if hide_hud and _hud_layer:
		_hud_layer.visible = false
		hud_visible = false

	var init_preset := "earthrise" if ((loader.is_moon() or loader.is_europa() or loader.is_titan()) and _presets.has("earthrise")) else ("hero" if _presets.has("hero") else "wide")
	apply_preset(init_preset, true)


func reconfigure_for_loader(loader: BlueprintLoader, terrain_mat: ShaderMaterial) -> void:
	_configure_bounds(loader, terrain_mat)
	_selected_tile = {}
	if (loader.is_moon() or loader.is_europa() or loader.is_titan()) and _presets.has("earthrise"):
		apply_preset("earthrise", true)
	_clamp_focus()
	refresh_hud()


func _configure_bounds(loader: BlueprintLoader, terrain_mat: ShaderMaterial) -> void:
	_loader = loader
	_terrain_mat = terrain_mat

	if loader.width >= 176:
		_presets = CAMERA_PRESETS_40X40
		_min_dist = 28.0
		_max_dist = 980.0
		_exit_up_threshold = 1020.0
		_exit_up_target_max = 1060.0
		_landing_from_system_dist = 740.0
		_pan_limit_x = 490.0
		_pan_limit_z = 275.0
	elif loader.width >= 144:
		_presets = CAMERA_PRESETS_40X40
		_min_dist = 28.0
		_max_dist = 840.0
		_exit_up_threshold = 875.0
		_exit_up_target_max = 910.0
		_landing_from_system_dist = 640.0
		_pan_limit_x = 410.0
		_pan_limit_z = 230.0
	elif loader.width >= 112:
		_presets = CAMERA_PRESETS_40X40
		_min_dist = 28.0
		_max_dist = 690.0
		_exit_up_threshold = 720.0
		_exit_up_target_max = 750.0
		_landing_from_system_dist = 520.0
		_pan_limit_x = 325.0
		_pan_limit_z = 185.0
	elif loader.width >= 72:
		_presets = CAMERA_PRESETS_40X40
		_min_dist = 28.0
		_max_dist = 390.0
		_exit_up_threshold = 408.0
		_exit_up_target_max = 425.0
		_landing_from_system_dist = 315.0
		_pan_limit_x = 225.0
		_pan_limit_z = 142.0
	elif loader.width >= 56:
		_presets = CAMERA_PRESETS_40X40
		_min_dist = 28.0
		_max_dist = 335.0
		_exit_up_threshold = 350.0
		_exit_up_target_max = 368.0
		_landing_from_system_dist = 275.0
		_pan_limit_x = 178.0
		_pan_limit_z = 122.0
	elif loader.width >= 36:
		_presets = CAMERA_PRESETS_40X40
		_min_dist = 28.0
		_max_dist = 275.0
		_exit_up_threshold = 290.0
		_exit_up_target_max = 305.0
		_landing_from_system_dist = 225.0
		_pan_limit_x = 118.0
		_pan_limit_z = 102.0
	elif loader.width >= 28:
		_presets = CAMERA_PRESETS_32X32
		_min_dist = 28.0
		_max_dist = 235.0
		_exit_up_threshold = 248.0
		_exit_up_target_max = 260.0
		_landing_from_system_dist = 195.0
		_pan_limit_x = 92.0
		_pan_limit_z = 78.0
	elif loader.width >= 20:
		_presets = CAMERA_PRESETS_24X24
		_min_dist = 26.0
		_max_dist = 185.0
		_exit_up_threshold = 196.0
		_exit_up_target_max = 205.0
		_landing_from_system_dist = 155.0
		_pan_limit_x = 68.0
		_pan_limit_z = 58.0
	elif loader.width >= 10:
		_presets = CAMERA_PRESETS_12X12
		_min_dist = 22.0
		_max_dist = 115.0
		_exit_up_threshold = 122.0
		_exit_up_target_max = 128.0
		_landing_from_system_dist = 96.0
		_pan_limit_x = 36.0
		_pan_limit_z = 32.0
	else:
		_presets = CAMERA_PRESETS_5X5
		_min_dist = 18.0
		_max_dist = 65.0
		_exit_up_threshold = 70.0
		_exit_up_target_max = 74.0
		_landing_from_system_dist = 54.0
		_pan_limit_x = 16.0
		_pan_limit_z = 14.0

	_default_max_dist = _max_dist
	_default_exit_up_threshold = _exit_up_threshold
	_default_exit_up_target_max = _exit_up_target_max
	_default_landing_from_system_dist = _landing_from_system_dist
	active_default_exit_up_threshold = _default_exit_up_threshold

	if _custom_min_dist_override > 0.0:
		apply_custom_zoom_bounds(_custom_min_dist_override, _custom_exit_up_override)


func apply_custom_zoom_bounds(min_dist_m: float, exit_up_m: float = -1.0) -> void:
	_custom_min_dist_override = clampf(min_dist_m, 18.0, 65.0)
	_min_dist = _custom_min_dist_override
	if exit_up_m > 0.0:
		_custom_exit_up_override = clampf(exit_up_m, maxf(_min_dist + 60.0, 140.0), 340.0)
		if _default_exit_up_threshold > 340.0:
			var scale_ratio := clampf(_custom_exit_up_override / 290.0, 0.40, 1.0)
			_exit_up_threshold = _default_exit_up_threshold * scale_ratio
			_max_dist = _default_max_dist * scale_ratio
			_exit_up_target_max = _default_exit_up_target_max * scale_ratio
			_landing_from_system_dist = clampf(_default_landing_from_system_dist * scale_ratio, _min_dist + 25.0, _max_dist - 18.0)
		else:
			_exit_up_threshold = _custom_exit_up_override
			_max_dist = _exit_up_threshold - 14.0
			_exit_up_target_max = _exit_up_threshold + 16.0
			_landing_from_system_dist = clampf(_exit_up_threshold * 0.78, _min_dist + 25.0, _max_dist - 18.0)
	_target_dist = clampf(_target_dist, _min_dist, _max_dist)
	_current_dist = clampf(_current_dist, _min_dist, _max_dist)


func refresh_hud() -> void:
	_update_hud_text()


func set_zoom_transition_locked(locked: bool) -> void:
	_zoom_transition_locked = locked
	if locked:
		_pending_exit_up = false
		_target_dist = clampf(_target_dist, _min_dist, _max_dist)


func get_landing_from_system_dist() -> float:
	return _landing_from_system_dist


func set_zoom_distance(dist: float, instant: bool = true) -> void:
	_pending_exit_up = false
	_zoom_anchor_active = false
	_target_dist = clampf(dist, _min_dist, _max_dist)
	if instant:
		_current_dist = _target_dist
		_sync_camera()


func get_zoom_telemetry() -> Dictionary:
	var span := maxf(_max_dist - _min_dist, 0.01)
	var pct := clampf((1.0 - (_current_dist - _min_dist) / span) * 100.0, 0.0, 100.0)
	var tier := "Nahaufnahme" if pct >= 70.0 else ("Region" if pct >= 35.0 else "Kontinent")
	return {
		"dist": _current_dist,
		"target_dist": _target_dist,
		"min_dist": _min_dist,
		"max_dist": _max_dist,
		"exit_up_threshold": _exit_up_threshold,
		"pending_exit_up": _pending_exit_up,
		"pct": pct,
		"tier": tier,
	}


func apply_preset(preset_name: String, instant: bool = false) -> void:
	if not _presets.has(preset_name):
		return
	active_preset = preset_name
	var p: Dictionary = _presets[preset_name]
	var pos: Vector3 = p["pos"]
	var tgt: Vector3 = p["target"]
	var offset := pos - tgt
	_target_focus = tgt
	_target_dist = clampf(offset.length(), _min_dist, _max_dist)
	_pending_exit_up = false
	_zoom_anchor_active = false
	_target_yaw = atan2(offset.x, offset.z)
	_target_pitch = clampf(asin(clampf(offset.y / maxf(_target_dist, 0.01), -0.98, 0.98)), 0.14, 1.38)
	_target_fov = float(p.get("fov", 38.5))

	if instant:
		_current_focus = _target_focus
		_current_dist = _target_dist
		_current_yaw = _target_yaw
		_current_pitch = _target_pitch
		_current_fov = _target_fov
		_sync_camera()
	if on_preset_applied.is_valid():
		on_preset_applied.call(preset_name)


func update(delta: float) -> void:
	_handle_keyboard_pan(delta)

	var t := clampf(delta * 8.5, 0.0, 1.0)
	_current_yaw = lerp_angle(_current_yaw, _target_yaw, t)
	_current_pitch = lerpf(_current_pitch, _target_pitch, t)
	var zoom_blend := 1.0 - exp(-15.0 * delta)
	var cur_log := log(maxf(0.01, _current_dist))
	var tgt_log := log(maxf(0.01, _target_dist))
	var next_dist := exp(lerpf(cur_log, tgt_log, zoom_blend))
	_current_dist = _target_dist if absf(next_dist - _target_dist) <= 1e-4 else next_dist
	if _zoom_anchor_active:
		var cos_p := cos(_current_pitch)
		var offset_dir := Vector3(sin(_current_yaw) * cos_p, sin(_current_pitch), cos(_current_yaw) * cos_p)
		var cam_z := offset_dir
		var cam_x := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
		var cam_y := cam_z.cross(cam_x)
		var cur_ray_dir := (cam_x * _zoom_anchor_ray_dir.x + cam_y * _zoom_anchor_ray_dir.y + cam_z * _zoom_anchor_ray_dir.z).normalized()
		if absf(cur_ray_dir.y) > 0.01:
			var t_cur := (_zoom_anchor_plane_y - (_current_focus.y + offset_dir.y * _current_dist)) / cur_ray_dir.y
			if t_cur > 0.0:
				var cur_cam_pos := _zoom_anchor_world - cur_ray_dir * t_cur
				_current_focus = Vector3(
					clampf(cur_cam_pos.x - offset_dir.x * _current_dist, -_pan_limit_x, _pan_limit_x),
					_current_focus.y,
					clampf(cur_cam_pos.z - offset_dir.z * _current_dist, -_pan_limit_z, _pan_limit_z)
				)
		if absf(_current_dist - _target_dist) <= 1e-3 and absf(_current_pitch - _target_pitch) <= 1e-3:
			_zoom_anchor_active = false
	else:
		_current_focus = _current_focus.lerp(_target_focus, t)
	_current_fov = lerpf(_current_fov, _target_fov, t)
	_sync_camera()

	if not _zoom_transition_locked and _pending_exit_up and _current_dist >= _exit_up_threshold:
		_pending_exit_up = false
		if on_zoom_exit_up.is_valid():
			on_zoom_exit_up.call()

	var target_grid := 0.24 if hex_grid_enabled else 0.0
	hex_grid_current = lerpf(hex_grid_current, target_grid, clampf(delta * 10.0, 0.0, 1.0))
	if _terrain_mat:
		_terrain_mat.set_shader_parameter("hex_grid_alpha", hex_grid_current)

	_fps_accum += delta
	_fps_frames += 1
	if _fps_accum >= 0.35:
		_display_fps = float(_fps_frames) / _fps_accum
		_fps_accum = 0.0
		_fps_frames = 0
		_update_hud_text()


func handle_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if _loader.width >= 20:
			match event.keycode:
				KEY_1:
					apply_preset("hero", false)
				KEY_2:
					apply_preset("wide", false)
				KEY_3:
					apply_preset("alpine", false)
				KEY_4:
					apply_preset("close", false)
				KEY_5:
					apply_preset("south", false)
				KEY_G:
					hex_grid_enabled = not hex_grid_enabled
					_update_hud_text()
				KEY_H:
					hud_visible = not hud_visible
					if _hud_layer:
						_hud_layer.visible = hud_visible
		elif _loader.width >= 10:
			match event.keycode:
				KEY_1:
					apply_preset("wide", false)
				KEY_2:
					apply_preset("north", false)
				KEY_3:
					apply_preset("heartland", false)
				KEY_4:
					apply_preset("south", false)
				KEY_5:
					apply_preset("desert", false)
				KEY_G:
					hex_grid_enabled = not hex_grid_enabled
					_update_hud_text()
				KEY_H:
					hud_visible = not hud_visible
					if _hud_layer:
						_hud_layer.visible = hud_visible
		else:
			match event.keycode:
				KEY_1:
					apply_preset("wide", false)
				KEY_2:
					apply_preset("north", false)
				KEY_3:
					apply_preset("south", false)
				KEY_4:
					apply_preset("river", false)
				KEY_G:
					hex_grid_enabled = not hex_grid_enabled
					_update_hud_text()
				KEY_H:
					hud_visible = not hud_visible
					if _hud_layer:
						_hud_layer.visible = hud_visible
	elif event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_zoom_toward_mouse(mb.position, pow(0.76, zoom_speed_mult))
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_zoom_toward_mouse(mb.position, pow(1.31, zoom_speed_mult))
		elif mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				_mouse_down_pos = mb.position
				_mouse_dragged = false
				if mb.shift_pressed:
					_is_panning = true
				else:
					_is_orbiting = true
			else:
				if not _mouse_dragged and not _is_panning:
					_pick_hex_at(mb.position)
				_is_orbiting = false
				_is_panning = false
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			_is_orbiting = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_MIDDLE:
			_is_panning = mb.pressed
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if (_is_orbiting or _is_panning) and mm.position.distance_to(_mouse_down_pos) > 5.0:
			_mouse_dragged = true
		if _is_orbiting:
			_zoom_anchor_active = false
			_target_yaw -= mm.relative.x * 0.0055
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0048, 0.20, 1.38)
		elif _is_panning:
			_zoom_anchor_active = false
			var pan_scale := _target_dist * 0.0014 * pan_speed_mult
			var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
			var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
			_target_focus += (-right * mm.relative.x + fwd * mm.relative.y) * pan_scale
			_clamp_focus()


func _handle_keyboard_pan(delta: float) -> void:
	var move_dir := Vector2.ZERO
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP):
		move_dir.y += 1.0
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN):
		move_dir.y -= 1.0
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT):
		move_dir.x -= 1.0
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT):
		move_dir.x += 1.0
	if move_dir.length_squared() > 0.001:
		_zoom_anchor_active = false
		move_dir = move_dir.normalized()
		var speed := _target_dist * 0.45 * pan_speed_mult * delta
		var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
		var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
		_target_focus += (right * move_dir.x + fwd * move_dir.y) * speed
		_clamp_focus()
	if Input.is_key_pressed(KEY_Q):
		_target_yaw -= 1.2 * delta
	if Input.is_key_pressed(KEY_E):
		_target_yaw += 1.2 * delta


func _clamp_focus() -> void:
	_target_focus.x = clampf(_target_focus.x, -_pan_limit_x, _pan_limit_x)
	_target_focus.z = clampf(_target_focus.z, -_pan_limit_z, _pan_limit_z)


func _sync_camera() -> void:
	var cos_p := cos(_current_pitch)
	var offset := Vector3(
		sin(_current_yaw) * cos_p,
		sin(_current_pitch),
		cos(_current_yaw) * cos_p
	) * _current_dist
	cam.position = _current_focus + offset
	cam.fov = _current_fov
	cam.look_at(_current_focus, Vector3.UP)


func _raycast_ground(screen_pos: Vector2, plane_y: float = 0.35) -> Dictionary:
	if cam == null:
		return {}
	var origin := cam.project_ray_origin(screen_pos)
	var dir := cam.project_ray_normal(screen_pos)
	if absf(dir.y) < 0.001:
		return {}
	var t := (plane_y - origin.y) / dir.y
	if t <= 0.0:
		return {}
	return {"pos": origin + dir * t}


func _zoom_toward_mouse(screen_pos: Vector2, zoom_factor: float) -> void:
	var old_dist := _target_dist
	var max_allowed := _max_dist if _zoom_transition_locked else _exit_up_target_max
	var new_dist := clampf(old_dist * zoom_factor, _min_dist, max_allowed)
	if zoom_factor > 1.0 and not _zoom_transition_locked and new_dist > _max_dist:
		_pending_exit_up = true
	elif zoom_factor < 1.0:
		_pending_exit_up = false
	if absf(new_dist - old_dist) < 0.001:
		return
	_target_dist = new_dist
	if cam == null:
		return
	# Pixel-locked analytical Zoom-to-Mouse:
	# Intersect the untouched live camera ray at screen_pos with ground plane Y=0.35,
	# then solve the exact focus point that keeps anchor_world glued to screen_pos at new_dist.
	var origin := cam.project_ray_origin(screen_pos)
	var ray_dir := cam.project_ray_normal(screen_pos)
	if ray_dir.y > -0.01:
		return
	var plane_y := 0.35
	var t_hit := (plane_y - origin.y) / ray_dir.y
	if t_hit <= 0.0:
		return
	var anchor_world := origin + ray_dir * t_hit
	var local_ray := cam.global_basis.inverse() * ray_dir
	_zoom_anchor_active = true
	_zoom_anchor_world = anchor_world
	_zoom_anchor_ray_dir = local_ray
	_zoom_anchor_plane_y = plane_y

	# Dynamic Civ 7 / Humankind "Weite" pitch curve: glides smoothly down to a sweeping 33° horizon vista
	# at close-up zoom, and rises to a clean 58° strategic globe view at high overview!
	var zoom_frac := clampf((new_dist - _min_dist) / maxf(_max_dist - _min_dist, 1.0), 0.0, 1.0)
	var ideal_pitch := lerpf(0.56, 1.02, pow(zoom_frac, 0.65))
	_target_pitch = lerpf(_target_pitch, ideal_pitch, 0.28)

	var cos_p := cos(_target_pitch)
	var offset_dir := Vector3(sin(_target_yaw) * cos_p, sin(_target_pitch), cos(_target_yaw) * cos_p)
	var tgt_x := Vector3(cos(_target_yaw), 0.0, -sin(_target_yaw))
	var tgt_y := offset_dir.cross(tgt_x)
	var new_ray_dir := (tgt_x * local_ray.x + tgt_y * local_ray.y + offset_dir * local_ray.z).normalized()
	if absf(new_ray_dir.y) > 0.01:
		var t_new := (plane_y - (_target_focus.y + offset_dir.y * new_dist)) / new_ray_dir.y
		if t_new > 0.0:
			var new_cam_pos := anchor_world - new_ray_dir * t_new
			_target_focus = Vector3(
				new_cam_pos.x - offset_dir.x * new_dist,
				_target_focus.y,
				new_cam_pos.z - offset_dir.z * new_dist
			)
			_clamp_focus()


func select_hex(q: int, r: int) -> void:
	if _loader == null:
		return
	var tile := _loader.get_tile(q, r)
	if tile.is_empty():
		return
	_selected_tile = tile
	if _terrain_mat:
		_terrain_mat.set_shader_parameter("selected_hex_qr", Vector2(float(q), float(r)))
	_update_hud_text()
	if on_hex_selected.is_valid():
		on_hex_selected.call(_selected_tile)


func _pick_hex_at(screen_pos: Vector2) -> void:
	if cam == null or _loader == null:
		return
	var hit_res := _raycast_ground(screen_pos, 0.35)
	if hit_res.is_empty():
		return
	var hit: Vector3 = hit_res["pos"]
	var qr := _loader.world_to_hex(hit.x, hit.z)
	select_hex(qr.x, qr.y)


func _build_hud(parent: Node3D) -> void:
	_hud_layer = CanvasLayer.new()
	_hud_layer.name = "CivitasHud"
	parent.add_child(_hud_layer)

	var panel := PanelContainer.new()
	panel.position = Vector2(18, 18)
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.06, 0.09, 0.14, 0.78)
	style.border_color = Color(0.86, 0.74, 0.42, 0.70)
	style.set_border_width_all(1)
	style.set_corner_radius_all(8)
	style.content_margin_left = 14
	style.content_margin_right = 14
	style.content_margin_top = 10
	style.content_margin_bottom = 10
	panel.add_theme_stylebox_override("panel", style)
	_hud_layer.add_child(panel)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 4)
	panel.add_child(vbox)

	var title := Label.new()
	title.text = "CIVITAS #115 — %s" % _loader.world_name
	title.add_theme_color_override("font_color", Color(0.98, 0.88, 0.56))
	title.add_theme_font_size_override("font_size", 16)
	vbox.add_child(title)

	_hud_status_label = Label.new()
	_hud_status_label.add_theme_color_override("font_color", Color(0.88, 0.92, 0.96))
	_hud_status_label.add_theme_font_size_override("font_size", 13)
	vbox.add_child(_hud_status_label)

	_hud_hex_label = Label.new()
	_hud_hex_label.add_theme_color_override("font_color", Color(0.76, 0.94, 0.86))
	_hud_hex_label.add_theme_font_size_override("font_size", 13)
	vbox.add_child(_hud_hex_label)

	_update_hud_text()


func _update_hud_text() -> void:
	if _hud_status_label == null:
		return
	var style_name := str(_loader.style_profile.get("displayName", "Tiny Glade"))
	var grid_txt := "ON" if hex_grid_enabled else "OFF"
	var preset_hint := "[1-5]" if _loader.width >= 10 else "[1-4]"
	_hud_status_label.text = "Style [F1/F2]: %s | FPS: %.0f | Grid [G]: %s | Presets %s | HUD [H]" % [
		style_name, _display_fps, grid_txt, preset_hint
	]
	if _selected_tile.is_empty():
		_hud_hex_label.text = "Klicke ein Hex / Click any hex to inspect C# blueprint data"
	else:
		var river_str := " | Fluss / River" if bool(_selected_tile["has_river"]) else ""
		_hud_hex_label.text = "Hex (%d,%d): %s / %s | %s | Ressource: %s (%s)%s" % [
			_selected_tile["q"], _selected_tile["r"],
			_selected_tile["name_de"], _selected_tile["name_en"],
			_selected_tile["elevation"],
			_selected_tile["res_de"], _selected_tile["res_en"],
			river_str
		]
