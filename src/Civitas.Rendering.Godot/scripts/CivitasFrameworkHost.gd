extends Node3D

# Civitas #115 — Modular Godot 4.7 Forward+ 4X Renderer Host
# Thin orchestrator wiring all decoupled layers consuming C# Civitas.Rendering.Contracts JSON:
#   1. BlueprintLoader          (parses C# blueprint JSON + validates AssetManifest provenance & paths)
#   2. WegC_StyleApplier / StyleProfileApplier (pluggable Tiny Glade Weg C default & Leckerbissen)
#   3. TerrainAndWaterLayer     (organic coastline + multi-river terrain, opaque SSR ocean, waterfalls, swamp mist)
#   4. MiniatureWorldPropsLayer (MultiMesh 144 or 25 miniature worlds + birds, ducks & meadow bunnies)
#   5. CameraAndHudLayer        (smooth 4X orbit/pan/zoom, [1-5], [G] hex grid, [H] HUD, [F1/F2] live style)
#
# CLI Options:
#   --style=tinyglade|leckerbissen   (default: tinyglade — official Civitas 3 Weg C art direction)
#   --blueprint=<path>               (default: res://data/showcase_12x12_wegC.json for tinyglade)
#   --capture-dir=<abs_path> --auto-quit

const BlueprintLoaderScript := preload("res://scripts/layers/BlueprintLoader.gd")
const StyleProfileApplierScript := preload("res://scripts/layers/StyleProfileApplier.gd")
const WegCStyleApplierScript := preload("res://scripts/WegC_StyleApplier.gd")
const TerrainAndWaterLayerScript := preload("res://scripts/layers/TerrainAndWaterLayer.gd")
const MiniatureWorldPropsLayerScript := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const CameraAndHudLayerScript := preload("res://scripts/layers/CameraAndHudLayer.gd")

const DEFAULT_BLUEPRINT_TINYGLADE := "res://data/showcase_12x12_wegC.json"
const DEFAULT_BLUEPRINT_LECKERBISSEN := "res://data/showcase_12x12_leckerbissen.json"

const WARMUP_FRAMES := 16
const SAMPLE_FRAMES := 24

const CAPTURE_PRESETS_12X12: Array[String] = ["wide", "north", "heartland", "south"]
const CAPTURE_PRESETS_5X5: Array[String] = ["wide", "north", "south"]

var _loader: RefCounted
var _style: RefCounted
var _wegC: RefCounted
var _terrain_water: RefCounted
var _props: RefCounted
var _cam_hud: RefCounted

var _active_style: String = "tinyglade"
var _blueprint_path: String = ""
var _capture_dir: String = ""
var _auto_quit: bool = false
var _capture_presets: Array[String] = CAPTURE_PRESETS_12X12
var _shot_idx: int = 0
var _frame_in_shot: int = 0
var _last_usec: int = 0
var _elapsed_time: float = 0.0
var _frame_times_ms: Array[float] = []
var _draw_call_samples: Array[int] = []
var _telemetry: Dictionary = {}


func _ready() -> void:
	if not _parse_args():
		return

	_loader = BlueprintLoaderScript.new()
	if not _loader.load_all(_blueprint_path):
		push_error("[CivitasFrameworkHost] Aborting: failed to load or validate C# blueprint '%s'." % _blueprint_path)
		if _auto_quit:
			get_tree().quit(1)
		return

	_capture_presets = CAPTURE_PRESETS_12X12 if _loader.width >= 10 else CAPTURE_PRESETS_5X5

	_terrain_water = TerrainAndWaterLayerScript.new()
	_terrain_water.build(self, _loader)

	_props = MiniatureWorldPropsLayerScript.new()
	_props.build(self, _loader)

	_cam_hud = CameraAndHudLayerScript.new()
	_cam_hud.build(self, _loader, _terrain_water.terrain_mat, _auto_quit)

	_apply_style_profile(_active_style)

	var vp_size := get_viewport().get_visible_rect().size
	var vp_w := int(vp_size.x)
	var vp_h := int(vp_size.y)

	_last_usec = Time.get_ticks_usec()
	_telemetry = {
		"scene": "Civitas115_FrameworkHost_%dx%d" % [_loader.width, _loader.height],
		"blueprint": _loader.world_name,
		"blueprint_path": _blueprint_path,
		"style_key": _active_style,
		"style_profile": _loader.style_profile.get("id", _active_style),
		"verified_assets": _loader.asset_manifest.size(),
		"tiles": _loader.tiles.size(),
		"river_hexes": _loader.river_path.size(),
		"tributary_rivers": _loader.tributary_paths.size(),
		"adapter": RenderingServer.get_video_adapter_name(),
		"vendor": RenderingServer.get_video_adapter_vendor(),
		"width": vp_w,
		"height": vp_h,
		"viewport": [vp_w, vp_h],
		"shots": {},
	}
	print("[Civitas115] Ready | %s | Style: %s (%s) | %d tiles | %d verified assets | %dx%d | GPU: %s" % [
		_loader.world_name,
		_active_style,
		_telemetry["style_profile"],
		_loader.tiles.size(),
		_loader.asset_manifest.size(),
		vp_w,
		vp_h,
		_telemetry["adapter"],
	])


func _exit_tree() -> void:
	if _wegC:
		_wegC.cleanup()
	if _style:
		_style.detach()
	if _terrain_water:
		_terrain_water.cleanup()
	if _props:
		_props.cleanup()


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_F1:
			_apply_style_profile("tinyglade")
			return
		elif event.keycode == KEY_F2:
			_apply_style_profile("leckerbissen")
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
	if _wegC and _active_style == "tinyglade":
		_wegC.update(_elapsed_time)
	if _cam_hud:
		_cam_hud.update(delta)

	if _auto_quit:
		_step_capture(dt_ms)


func _apply_style_profile(style_key: String) -> void:
	var normalized := style_key.strip_edges().to_lower()
	if normalized == "wegc" or normalized == "tinyglade-stylized":
		normalized = "tinyglade"
	elif normalized == "miniature-worlds-leckerbissen":
		normalized = "leckerbissen"
	elif normalized != "tinyglade" and normalized != "leckerbissen":
		push_warning("[CivitasFrameworkHost] Unknown style '%s', falling back to 'tinyglade'." % style_key)
		normalized = "tinyglade"

	_active_style = normalized
	_loader.set_active_style_profile(_active_style)

	# Detach previous style nodes cleanly so live F1/F2 switching never leaks or duplicates lights
	if _wegC:
		_wegC.detach(self, _cam_hud.cam if _cam_hud else null)
		_wegC = null
	if _style:
		_style.detach()
		_style = null

	if _active_style == "tinyglade":
		get_viewport().msaa_3d = Viewport.MSAA_DISABLED

		# Restore clean base params first, then apply Tiny Glade palette cleanly
		if _terrain_water:
			_terrain_water.restore_leckerbissen_materials(_loader)
		if _props:
			_props.restore_leckerbissen_materials(self)

		_wegC = WegCStyleApplierScript.new()
		_wegC.build_environment(self, _loader)
		_wegC.apply_stylized_palette(self, _terrain_water, _props)
		_wegC.spawn_atmospheric_magic(self, _loader)

		if _cam_hud:
			_cam_hud.hex_grid_enabled = false
			_cam_hud.hex_grid_current = 0.0
			if _terrain_water.terrain_mat:
				_terrain_water.terrain_mat.set_shader_parameter("hex_grid_alpha", 0.0)
			_wegC.attach_tilt_shift_dof(_cam_hud.cam)
			_wegC.update_dof_for_shot(_cam_hud.active_preset)
			_cam_hud.refresh_hud()
	else:
		get_viewport().msaa_3d = Viewport.MSAA_2X

		# Cleanly restore ALL original Leckerbissen shaders, uniforms, swamp water & boulder materials
		if _terrain_water:
			_terrain_water.restore_leckerbissen_materials(_loader)
		if _props:
			_props.restore_leckerbissen_materials(self)

		_style = StyleProfileApplierScript.new()
		_style.build_environment(self, _loader)
		_style.apply_profile_to_shaders(
			_loader,
			_terrain_water.terrain_mat,
			_terrain_water.ocean_mat,
			_props.foliage_materials,
			_props.wheat_material
		)

		if _cam_hud:
			_cam_hud.hex_grid_enabled = true
			_cam_hud.hex_grid_current = 0.24
			if _terrain_water.terrain_mat:
				_terrain_water.terrain_mat.set_shader_parameter("hex_grid_alpha", 0.24)
			_cam_hud.refresh_hud()

	print("[Civitas115] Active Style -> %s (%s)" % [_active_style, _loader.style_profile.get("id", _active_style)])


func _parse_args() -> bool:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):
			_capture_dir = arg.substr("--capture-dir=".length()).strip_edges()
		elif arg.begins_with("--style="):
			_active_style = arg.substr("--style=".length()).strip_edges().to_lower()
		elif arg.begins_with("--blueprint="):
			_blueprint_path = arg.substr("--blueprint=".length()).strip_edges()
		elif arg == "--auto-quit":
			_auto_quit = true

	if _active_style == "wegc" or _active_style == "tinyglade-stylized" or _active_style.is_empty():
		_active_style = "tinyglade"
	elif _active_style == "miniature-worlds-leckerbissen":
		_active_style = "leckerbissen"

	if _blueprint_path.is_empty():
		_blueprint_path = DEFAULT_BLUEPRINT_TINYGLADE if _active_style == "tinyglade" else DEFAULT_BLUEPRINT_LECKERBISSEN

	if _capture_dir.is_empty():
		_capture_dir = ProjectSettings.globalize_path("res://renders")

	var mk_err := DirAccess.make_dir_recursive_absolute(_capture_dir)
	if mk_err != OK:
		push_error("[CivitasFrameworkHost] Failed to create capture directory '%s' (err=%d)." % [_capture_dir, mk_err])
		if _auto_quit:
			get_tree().quit(1)
		return false

	return true


func _step_capture(dt_ms: float) -> void:
	if _shot_idx >= _capture_presets.size():
		return

	var preset: String = _capture_presets[_shot_idx]
	var shot_file := (
		"civitas3-wegC-12x12-%s" % preset
		if (_loader.width >= 10 and _active_style == "tinyglade")
		else "civitas3-115-%s-%dx%d-%s" % [_active_style, _loader.width, _loader.height, preset]
	)

	if _frame_in_shot == 0:
		_cam_hud.apply_preset(preset, true)
		if _wegC and _active_style == "tinyglade":
			_wegC.update_dof_for_shot(preset if _loader.width >= 10 else ("wide" if preset == "wide" else "close"))
		_frame_times_ms.clear()
		_draw_call_samples.clear()

	_frame_in_shot += 1
	if _frame_in_shot > WARMUP_FRAMES:
		_frame_times_ms.append(dt_ms)
		_draw_call_samples.append(int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)))

	if _frame_in_shot >= WARMUP_FRAMES + SAMPLE_FRAMES:
		var out_path := _capture_dir.path_join(shot_file + ".png")
		var img := get_viewport().get_texture().get_image()
		var save_err := img.save_png(out_path)
		if save_err != OK:
			push_error("[CivitasFrameworkHost] Failed to save capture PNG '%s' (err=%d)." % [out_path, save_err])
			get_tree().quit(1)
			return

		var avg_ms := 0.0
		for v in _frame_times_ms:
			avg_ms += v
		avg_ms /= maxf(float(_frame_times_ms.size()), 1.0)
		var fps := 1000.0 / maxf(avg_ms, 0.01)

		var avg_dc := 0
		if not _draw_call_samples.is_empty():
			var dc_sum := 0
			for dc in _draw_call_samples:
				dc_sum += dc
			avg_dc = int(round(float(dc_sum) / float(_draw_call_samples.size())))

		var vram_mb := float(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)) / (1024.0 * 1024.0)
		var vp_size := get_viewport().get_visible_rect().size
		var vp_w := int(vp_size.x)
		var vp_h := int(vp_size.y)

		_telemetry["shots"][preset] = {
			"file": out_path,
			"width": vp_w,
			"height": vp_h,
			"draw_calls": avg_dc,
			"avg_ms": snappedf(avg_ms, 0.01),
			"fps": snappedf(fps, 0.1),
			"vram_mb": snappedf(vram_mb, 0.1),
		}
		print("[Civitas115] Captured %s | %dx%d | %.1f FPS (%.2f ms) | %d draw calls | VRAM %.1f MB" % [
			shot_file, vp_w, vp_h, fps, avg_ms, avg_dc, vram_mb
		])

		_shot_idx += 1
		_frame_in_shot = 0

		if _shot_idx >= _capture_presets.size():
			var tele_path := _capture_dir.path_join("telemetry.json")
			var f := FileAccess.open(tele_path, FileAccess.WRITE)
			if f == null:
				push_error("[CivitasFrameworkHost] Failed to open telemetry JSON '%s' for writing (err=%d)." % [tele_path, FileAccess.get_open_error()])
				get_tree().quit(1)
				return
			f.store_string(JSON.stringify(_telemetry, "  "))
			var write_err := f.get_error()
			f.close()
			if write_err != OK:
				push_error("[CivitasFrameworkHost] Failed writing telemetry JSON '%s' (err=%d)." % [tele_path, write_err])
				get_tree().quit(1)
				return
			print("[Civitas115] All %d shots captured. Telemetry -> %s" % [_capture_presets.size(), tele_path])
			get_tree().quit(0)
