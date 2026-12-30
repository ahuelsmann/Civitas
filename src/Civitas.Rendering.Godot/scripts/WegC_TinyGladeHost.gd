extends Node3D

# Civitas #115 Track C (Weg C) — Immaculate Reduced Art Style Showcase Host
# Inspired by Tiny Glade, Bad North & Dorfromantik on the canonical 5x5 Blueprint.
# Reuses BlueprintLoader, TerrainAndWaterLayer, MiniatureWorldPropsLayer & CameraAndHudLayer
# without modifying CivitasFrameworkHost.tscn!
#
# CLI Capture Mode: --capture-dir=<abs_path> --auto-quit

const BlueprintLoaderScript := preload("res://scripts/layers/BlueprintLoader.gd")
const TerrainAndWaterLayerScript := preload("res://scripts/layers/TerrainAndWaterLayer.gd")
const MiniatureWorldPropsLayerScript := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const CameraAndHudLayerScript := preload("res://scripts/layers/CameraAndHudLayer.gd")
const WegCStyleApplierScript := preload("res://scripts/WegC_StyleApplier.gd")

const WARMUP_FRAMES := 16
const SAMPLE_FRAMES := 24

const WEGC_PRESETS := {
	"wide": {
		"pos": Vector3(-16.5, 22.8, 28.8),
		"target": Vector3(-0.3, 0.4, -0.2),
		"fov": 38.5,
	},
	"close": {
		"pos": Vector3(-11.4, 8.6, 13.6),
		"target": Vector3(-1.2, 0.85, -1.8),
		"fov": 37.5,
	},
}

const CAPTURE_SHOTS: Array[Dictionary] = [
	{"preset": "wide",  "file": "civitas3-wegC-tinyglade-wide"},
	{"preset": "close", "file": "civitas3-wegC-tinyglade-close"},
]

var _loader: RefCounted
var _terrain_water: RefCounted
var _props: RefCounted
var _cam_hud: RefCounted
var _wegC: RefCounted

var _capture_dir: String = ""
var _auto_quit: bool = false
var _shot_idx: int = 0
var _frame_in_shot: int = 0
var _last_usec: int = 0
var _elapsed_time: float = 0.0
var _frame_times_ms: Array[float] = []
var _telemetry: Dictionary = {}


func _ready() -> void:
	_parse_args()

	# TAA + FXAA are already active in project.godot; disabling redundant 4x MSAA on this stylized
	# scene keeps native 1920x1080 razor-crisp while lifting iGPU frame rate comfortably >= 30 FPS!
	get_viewport().msaa_3d = Viewport.MSAA_DISABLED

	_loader = BlueprintLoaderScript.new()
	if not _loader.load_all():
		push_error("[WegC_TinyGladeHost] Aborting: failed to load C# blueprint.")
		if _auto_quit:
			get_tree().quit(1)
		return

	_wegC = WegCStyleApplierScript.new()
	_wegC.build_environment(self)

	_terrain_water = TerrainAndWaterLayerScript.new()
	_terrain_water.build(self, _loader)

	_props = MiniatureWorldPropsLayerScript.new()
	_props.build(self, _loader)

	# Apply cohesive matte-velvet stylized shaders & palette + drifting clouds & golden pollen motes
	_wegC.apply_stylized_palette(self, _terrain_water, _props)
	_wegC.spawn_atmospheric_magic(self, _loader)

	_cam_hud = CameraAndHudLayerScript.new()
	_cam_hud.build(self, _loader, _terrain_water.terrain_mat, _auto_quit)
	# Default Hex Grid OFF for pure living miniature painting (still toggleable with [G]!)
	_cam_hud.hex_grid_enabled = false
	_cam_hud.hex_grid_current = 0.0
	if _terrain_water.terrain_mat:
		_terrain_water.terrain_mat.set_shader_parameter("hex_grid_alpha", 0.0)

	# Attach subtle Tilt-Shift Miniature Depth-of-Field
	_wegC.attach_tilt_shift_dof(_cam_hud.cam)
	_apply_wegC_preset("wide", true)

	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"scene": "WegC_TinyGladeStyle_5x5",
		"blueprint": _loader.world_name,
		"style_profile": "wegC-tinyglade-badnorth-dorfromantik",
		"tiles": _loader.tiles.size(),
		"river_hexes": _loader.river_path.size(),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {},
	}
	print("[WegC] Ready | %s | Style: Tiny Glade / Bad North / Dorfromantik | GPU: %s" % [
		_loader.world_name,
		_telemetry["adapter"],
	])


func _exit_tree() -> void:
	if _wegC:
		_wegC.cleanup()
	if _terrain_water:
		_terrain_water.cleanup()
	if _props:
		_props.cleanup()


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_1:
			_apply_wegC_preset("wide", false)
			return
		elif event.keycode == KEY_2:
			_apply_wegC_preset("close", false)
			return
	if _cam_hud:
		_cam_hud.handle_input(event)


func _process(delta: float) -> void:
	var now_usec := Time.get_ticks_usec()
	var dt_ms := float(now_usec - _last_usec) / 1000.0
	_last_usec = now_usec
	_elapsed_time += delta

	if _props:
		_props.update(_elapsed_time)
	if _wegC:
		_wegC.update(_elapsed_time)
	if _cam_hud:
		_cam_hud.update(delta)

	if _auto_quit:
		_step_capture(dt_ms)


func _apply_wegC_preset(preset_name: String, instant: bool) -> void:
	if not WEGC_PRESETS.has(preset_name) or _cam_hud == null:
		return
	var p: Dictionary = WEGC_PRESETS[preset_name]
	var pos: Vector3 = p["pos"]
	var tgt: Vector3 = p["target"]
	var offset := pos - tgt
	_cam_hud._target_focus = tgt
	_cam_hud._target_dist = offset.length()
	_cam_hud._target_yaw = atan2(offset.x, offset.z)
	_cam_hud._target_pitch = clampf(asin(clampf(offset.y / maxf(_cam_hud._target_dist, 0.01), -0.98, 0.98)), 0.18, 1.38)
	_cam_hud._target_fov = float(p.get("fov", 38.0))
	if instant:
		_cam_hud._current_focus = _cam_hud._target_focus
		_cam_hud._current_dist = _cam_hud._target_dist
		_cam_hud._current_yaw = _cam_hud._target_yaw
		_cam_hud._current_pitch = _cam_hud._target_pitch
		_cam_hud._current_fov = _cam_hud._target_fov
		_cam_hud._sync_camera()
	_wegC.update_dof_for_shot(preset_name)


func _parse_args() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):
			_capture_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			_auto_quit = true
	if _capture_dir.is_empty():
		_capture_dir = ProjectSettings.globalize_path("res://renders")
	var mk_err := DirAccess.make_dir_recursive_absolute(_capture_dir)
	if mk_err != OK:
		push_error("[WegC_TinyGladeHost] Failed to create capture directory '%s' (err=%d)." % [_capture_dir, mk_err])
		if _auto_quit:
			get_tree().quit(1)


func _step_capture(dt_ms: float) -> void:
	if _shot_idx >= CAPTURE_SHOTS.size():
		return

	var shot: Dictionary = CAPTURE_SHOTS[_shot_idx]
	if _frame_in_shot == 0:
		_apply_wegC_preset(shot["preset"], true)
		_frame_times_ms.clear()

	_frame_in_shot += 1
	if _frame_in_shot > WARMUP_FRAMES:
		_frame_times_ms.append(dt_ms)

	if _frame_in_shot >= WARMUP_FRAMES + SAMPLE_FRAMES:
		var out_path := _capture_dir.path_join(str(shot["file"]) + ".png")
		var img := get_viewport().get_texture().get_image()
		var save_err := img.save_png(out_path)
		if save_err != OK:
			push_error("[WegC_TinyGladeHost] Failed to save capture PNG '%s' (err=%d)." % [out_path, save_err])
			get_tree().quit(1)
			return

		var avg_ms := 0.0
		for v in _frame_times_ms:
			avg_ms += v
		avg_ms /= maxf(float(_frame_times_ms.size()), 1.0)
		var fps := 1000.0 / maxf(avg_ms, 0.01)
		var vram_mb := float(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)) / (1024.0 * 1024.0)

		_telemetry["shots"][shot["preset"]] = {
			"file": out_path,
			"avg_ms": snappedf(avg_ms, 0.01),
			"fps": snappedf(fps, 0.1),
			"vram_mb": snappedf(vram_mb, 0.1),
		}
		print("[WegC] Captured %s | %.1f FPS (%.2f ms) | VRAM %.1f MB" % [
			shot["file"], fps, avg_ms, vram_mb
		])

		_shot_idx += 1
		_frame_in_shot = 0

		if _shot_idx >= CAPTURE_SHOTS.size():
			var tele_path := _capture_dir.path_join("wegC_telemetry.json")
			var f := FileAccess.open(tele_path, FileAccess.WRITE)
			if f == null:
				push_error("[WegC_TinyGladeHost] Failed to open telemetry JSON '%s' for writing (err=%d)." % [tele_path, FileAccess.get_open_error()])
				get_tree().quit(1)
				return
			f.store_string(JSON.stringify(_telemetry, "  "))
			var write_err := f.get_error()
			f.close()
			if write_err != OK:
				push_error("[WegC_TinyGladeHost] Failed writing telemetry JSON '%s' (err=%d)." % [tele_path, write_err])
				get_tree().quit(1)
				return
			print("[WegC] All %d shots captured. Telemetry -> %s" % [CAPTURE_SHOTS.size(), tele_path])
			get_tree().quit(0)
