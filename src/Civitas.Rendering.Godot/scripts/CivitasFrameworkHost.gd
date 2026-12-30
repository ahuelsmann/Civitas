extends Node3D

# Civitas #115 Stage 2 — Modular Godot 4.7 Forward+ 4X Renderer Host
# Thin orchestrator wiring all 5 decoupled layers consuming C# Civitas.Rendering.Contracts JSON:
#   1. BlueprintLoader          (parses showcase_5x5_leckerbissen.json + heightmap)
#   2. StyleProfileApplier      (applies Lighting, Water & Atmosphere profiles from C# JSON)
#   3. TerrainAndWaterLayer     (organic coastline + river terrain, opaque SSR ocean, waterfall, swamp mist)
#   4. MiniatureWorldPropsLayer (MultiMesh 25 miniature worlds + soaring alpine birds & pond ducks)
#   5. CameraAndHudLayer        (smooth 4X orbit/pan/zoom, [1-4], [G] hex grid, [H] HUD, hex picking)
#
# CLI Capture Mode: --capture-dir=<abs_path> --auto-quit

const BlueprintLoaderScript := preload("res://scripts/layers/BlueprintLoader.gd")
const StyleProfileApplierScript := preload("res://scripts/layers/StyleProfileApplier.gd")
const TerrainAndWaterLayerScript := preload("res://scripts/layers/TerrainAndWaterLayer.gd")
const MiniatureWorldPropsLayerScript := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const CameraAndHudLayerScript := preload("res://scripts/layers/CameraAndHudLayer.gd")

const WARMUP_FRAMES := 16
const SAMPLE_FRAMES := 24

const CAPTURE_SHOTS: Array[Dictionary] = [
	{"preset": "wide",  "file": "civitas3-115-leckerbissen-wide"},
	{"preset": "north", "file": "civitas3-115-leckerbissen-north"},
	{"preset": "south", "file": "civitas3-115-leckerbissen-south"},
]

var _loader: RefCounted
var _style: RefCounted
var _terrain_water: RefCounted
var _props: RefCounted
var _cam_hud: RefCounted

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

	_loader = BlueprintLoaderScript.new()
	if not _loader.load_all():
		push_error("[CivitasFrameworkHost] Aborting: failed to load C# blueprint.")
		return

	_style = StyleProfileApplierScript.new()
	_style.build_environment(self, _loader)

	_terrain_water = TerrainAndWaterLayerScript.new()
	_terrain_water.build(self, _loader)

	_props = MiniatureWorldPropsLayerScript.new()
	_props.build(self, _loader)

	_style.apply_profile_to_shaders(
		_loader,
		_terrain_water.terrain_mat,
		_terrain_water.ocean_mat,
		_props.foliage_materials,
		_props.wheat_material
	)

	_cam_hud = CameraAndHudLayerScript.new()
	_cam_hud.build(self, _loader, _terrain_water.terrain_mat, _auto_quit)

	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"scene": "Civitas115_Stage2_Leckerbissen_5x5",
		"blueprint": _loader.world_name,
		"style_profile": _loader.style_profile.get("id", ""),
		"tiles": _loader.tiles.size(),
		"river_hexes": _loader.river_path.size(),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"viewport": [1920, 1080],
		"shots": {},
	}
	print("[Civitas115] Ready | %s | Style: %s | %d tiles | River: %d hexes | GPU: %s" % [
		_loader.world_name,
		_telemetry["style_profile"],
		_loader.tiles.size(),
		_loader.river_path.size(),
		_telemetry["adapter"],
	])


func _exit_tree() -> void:
	if _terrain_water:
		_terrain_water.cleanup()
	if _props:
		_props.cleanup()


func _unhandled_input(event: InputEvent) -> void:
	if _cam_hud:
		_cam_hud.handle_input(event)


func _process(delta: float) -> void:
	var now_usec := Time.get_ticks_usec()
	var dt_ms := float(now_usec - _last_usec) / 1000.0
	_last_usec = now_usec
	_elapsed_time += delta

	if _props:
		_props.update(_elapsed_time)
	if _cam_hud:
		_cam_hud.update(delta)

	if _auto_quit:
		_step_capture(dt_ms)


func _parse_args() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):
			_capture_dir = arg.split("=")[1].strip_edges()
		elif arg == "--auto-quit":
			_auto_quit = true
	if _capture_dir.is_empty():
		_capture_dir = ProjectSettings.globalize_path("res://renders")
	DirAccess.make_dir_recursive_absolute(_capture_dir)


func _step_capture(dt_ms: float) -> void:
	if _shot_idx >= CAPTURE_SHOTS.size():
		return

	var shot: Dictionary = CAPTURE_SHOTS[_shot_idx]
	if _frame_in_shot == 0:
		_cam_hud.apply_preset(shot["preset"], true)
		_frame_times_ms.clear()

	_frame_in_shot += 1
	if _frame_in_shot > WARMUP_FRAMES:
		_frame_times_ms.append(dt_ms)

	if _frame_in_shot >= WARMUP_FRAMES + SAMPLE_FRAMES:
		var out_path := _capture_dir.path_join(str(shot["file"]) + ".png")
		var img := get_viewport().get_texture().get_image()
		img.save_png(out_path)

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
		print("[Civitas115] Captured %s | %.1f FPS (%.2f ms) | VRAM %.1f MB" % [
			shot["file"], fps, avg_ms, vram_mb
		])

		_shot_idx += 1
		_frame_in_shot = 0

		if _shot_idx >= CAPTURE_SHOTS.size():
			var tele_path := _capture_dir.path_join("telemetry.json")
			var f := FileAccess.open(tele_path, FileAccess.WRITE)
			if f:
				f.store_string(JSON.stringify(_telemetry, "  "))
				f.close()
			print("[Civitas115] All %d shots captured. Telemetry -> %s" % [CAPTURE_SHOTS.size(), tele_path])
			get_tree().quit(0)
