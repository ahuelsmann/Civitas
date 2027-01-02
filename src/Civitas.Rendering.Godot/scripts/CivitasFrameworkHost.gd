extends Node3D

signal startup_phase_changed(message: String)
signal startup_finished(success: bool, message: String)

const StartupFrameGate = preload("res://scripts/CivitasStartupFrameGate.gd")

var use_startup_overlay := false
var _startup_phase_started_usec: int
var _startup_previous_phase := ""
var _startup_phase_message := "Spielstart"

# Civitas #114 — Unified 3-Zoom-Layer Civitas 3 Client
# Modular Godot 4.7 Forward+ orchestrator consuming C# Civitas.Rendering.Contracts JSON:
#   Layer 1 [F5]: Planeten-Oberfläche (12x12 Weg C Earth & Kepler-442b Exoplanet, 144 miniature worlds)
#   Layer 2 [F6]: Planetensystem / Sektor (crimson-copper & cobalt nebula, radiant star, 3D orbiting planets & rings)
#   Layer 3 [F7]: Master of Orion Spiral Galaxy (golden core, 30 star systems, 3 wormholes, star-lane web)
#   HUD:          MinimalZoomHud (translucent dark-charcoal + teal-cyan top bar & bottom-left inspector; ZERO settlements/units!)
#
# CLI Options:
#   --layer=surface|system|galaxy    (default: surface)
#   --planet=earth|kepler            (default: earth)
#   --system=sol|kepler|...          (default: sol)
#   --style=tinyglade|leckerbissen   (default: tinyglade — official Civitas 3 Weg C art direction)
#   --blueprint=<path>
#   --capture-dir=<abs_path> --capture-file=<basename> --auto-quit

const BlueprintLoaderScript := preload("res://scripts/layers/BlueprintLoader.gd")
const StyleProfileApplierScript := preload("res://scripts/layers/StyleProfileApplier.gd")
const WegCStyleApplierScript := preload("res://scripts/WegC_StyleApplier.gd")
const TerrainAndWaterLayerScript := preload("res://scripts/layers/TerrainAndWaterLayer.gd")
const MiniatureWorldPropsLayerScript := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const CameraAndHudLayerScript := preload("res://scripts/layers/CameraAndHudLayer.gd")
const PlanetarySystemLayerScript := preload("res://scripts/layers/PlanetarySystemLayer.gd")
const GalaxyMapLayerScript := preload("res://scripts/layers/GalaxyMapLayer.gd")
const MinimalZoomHudScript := preload("res://scripts/layers/MinimalZoomHud.gd")
const ResourceMedallionOverlayScript := preload("res://scripts/layers/ResourceMedallionOverlay.gd")
const TileYieldOverlayScript := preload("res://scripts/layers/TileYieldOverlay.gd")
const PauseMenuOverlayScript := preload("res://scripts/layers/PauseMenuOverlay.gd")
const UndoRedoHistoryScript := preload("res://scripts/layers/UndoRedoHistory.gd")
const CivitasAmbientAudioLayerScript := preload("res://scripts/layers/CivitasAmbientAudioLayer.gd")
const ExoplanetIdentityGeneratorScript := preload("res://scripts/layers/ExoplanetIdentityGenerator.gd")
const ProceduralPlanetTerrainScript := preload("res://scripts/layers/ProceduralPlanetTerrainGenerator.gd")

const SETTINGS_FILE_PATH := "user://civitas3_settings.json"

const DEFAULT_BLUEPRINT_EARTH := "res://data/showcase_40x40_wegC.json"
const DEFAULT_BLUEPRINT_EARTH_32 := "res://data/showcase_32x32_wegC.json"
const DEFAULT_BLUEPRINT_EARTH_24 := "res://data/showcase_24x24_wegC.json"
const DEFAULT_BLUEPRINT_EARTH_12 := "res://data/showcase_12x12_wegC.json"
const DEFAULT_BLUEPRINT_EARTH_5 := "res://data/showcase_5x5_wegC.json"
const DEFAULT_BLUEPRINT_MOON := "res://data/moon_12x12_wegC.json"
const DEFAULT_BLUEPRINT_EUROPA := "res://data/europa_12x12_wegC.json"
const DEFAULT_BLUEPRINT_TITAN := "res://data/titan_12x12_wegC.json"
const DEFAULT_BLUEPRINT_MARS := "res://data/mars_24x24_wegC.json"
const DEFAULT_BLUEPRINT_KEPLER := "res://data/exoplanet_24x24_wegC.json"
const DEFAULT_BLUEPRINT_KEPLER_12 := "res://data/exoplanet_12x12_wegC.json"
const DEFAULT_BLUEPRINT_LECKERBISSEN := "res://data/showcase_40x40_leckerbissen.json"

const WARMUP_FRAMES := 16
const SAMPLE_FRAMES := 24
const TRANSITION_DURATION := 0.54
const TRANSITION_COOLDOWN := 0.35

const AUTO_TIME_DURATIONS := {
	"day": 70.0,
	"sunset": 25.0,
	"night": 35.0,
}
const AUTO_TIME_ORDER := ["day", "sunset", "night"]
const AUTO_SEASON_DURATION := 120.0
const AUTO_SEASON_ORDER := ["spring", "summer", "autumn", "winter"]
const AUTO_WEATHER_DURATION := 50.0
const AUTO_WEATHER_PATTERNS := {
	"spring": ["clear", "rain", "clear", "storm"],
	"summer": ["clear", "clear", "storm", "rain"],
	"autumn": ["rain", "clear", "storm", "rain"],
	"winter": ["snow", "clear", "snow", "storm"],
}

var _surface_root: Node3D
var _loader: RefCounted
var _style: RefCounted
var _wegC: RefCounted
var _terrain_water: RefCounted
var _props: RefCounted
var _cam_hud: RefCounted
var _system_layer: RefCounted
var _galaxy_layer: RefCounted
var _zoom_hud: RefCounted
var _resource_overlay: RefCounted
var _resource_medallions_enabled: bool = true
var _yield_overlay: RefCounted
var _yield_overlay_enabled: bool = false
var _pause_menu: RefCounted
var _show_pause_menu_arg: bool = false
var _window_mode: String = "windowed"
var _zoom_speed_mult: float = 1.0
var _pan_speed_mult: float = 1.0
var _surface_min_dist: float = 28.0
var _surface_exit_dist: float = 290.0
var _audio_volume_pct: float = 50.0
var _history: RefCounted
var _audio: RefCounted
var _is_applying_history: bool = false
var _last_recorded_hex: Vector2i = Vector2i(-9999, -9999)
var _has_recorded_hex: bool = false

var _transition_canvas: CanvasLayer
var _transition_veil: ColorRect
var _transition_active: bool = false
var _transition_phase: int = 0
var _transition_elapsed: float = 0.0
var _transition_cooldown: float = 0.0
var _transition_target_layer: String = ""
var _transition_landing_dist: float = -1.0
var _transition_target_planet: String = ""
var _transition_target_planet_body: Dictionary = {}
var _transition_target_system: Dictionary = {}
var _transition_tint: Color = Color(0.02, 0.04, 0.08, 0.0)
var _transition_label: String = ""

var _active_layer: String = "surface"
var _active_planet: String = "earth"
var _active_planet_body_id: String = ""
var _last_loaded_body_id: String = ""
var _active_planet_display_name: String = ""
var _active_planet_is_moon: bool = false
var _active_exo_profile: Dictionary = {}
var _active_surface_system_id: String = "sol"
var _active_system_id: String = "sol"
var _active_style: String = "tinyglade"
var _active_time: String = "day"
var _active_season: String = "spring"
var _active_weather: String = "clear"
var _time_auto: bool = true
var _season_auto: bool = true
var _weather_auto: bool = true
var _time_cycle_elapsed: float = 0.0
var _season_cycle_elapsed: float = 0.0
var _weather_cycle_elapsed: float = 0.0
var _weather_cycle_idx: int = 0
var _cli_time_set: bool = false
var _cli_season_set: bool = false
var _cli_weather_set: bool = false
var _active_preset_arg: String = "hero"
var _select_hex_arg: String = ""
var _show_dev_panel_arg: bool = false
var _dev_refresh_accum: float = 0.0
var _smooth_dt_ms: float = 16.6
var _blueprint_path: String = ""
var _capture_dir: String = ""
var _capture_file: String = ""
var _telemetry_out: String = ""
var _test_invalid_reload_path: String = ""
var _test_zoom_transitions: bool = false
var _zoom_test_stage: int = 0
var _zoom_test_phase: int = 0
var _zoom_test_settle_frames: int = 0
var _zoom_test_elapsed: float = 0.0
var _zoom_test_cooldown_checked: bool = false
var _auto_quit: bool = false
var _has_hard_asset_failure: bool = false

var _frame_in_shot: int = 0
var _last_usec: int = 0
var _elapsed_time: float = 0.0
var _frame_times_ms: Array[float] = []
var _draw_call_samples: Array[int] = []
var _captured_done: bool = false


func _ready() -> void:
	if not _parse_args():
		if use_startup_overlay:
			startup_finished.emit(false, "Die Starteinstellungen konnten nicht geladen werden.")
		return

	if use_startup_overlay:
		set_process(false)
		set_process_unhandled_input(false)
		await _startup_checkpoint("Welt wird geladen", "blueprint")

	# 1. Build Surface Root (24x24 Weg C Earth / Exoplanet — 576 miniature worlds)
	_surface_root = Node3D.new()
	_surface_root.name = "SurfaceLayerRoot"
	add_child(_surface_root)

	_loader = BlueprintLoaderScript.new()
	if not _loader.load_all(_blueprint_path):
		_fail_hard_asset_gate("Failed to load or validate C# blueprint '%s'." % _blueprint_path, _loader.asset_failures)
		return

	if use_startup_overlay:
		await _startup_checkpoint("Gelände wird aufgebaut", "terrain-generation")

	var startup_proc_terrain: Dictionary = {}
	if _active_planet == "earth" or _active_planet == "realworld":
		_active_exo_profile = {}
		startup_proc_terrain = ProceduralPlanetTerrainScript.generate_real_world_earth(_loader)
	elif _active_planet == "mars":
		_active_exo_profile = {}
		startup_proc_terrain = ProceduralPlanetTerrainScript.generate_mars_calm(_loader)
	elif _active_planet == "moon" or _active_planet == "europa" or _active_planet == "titan":
		_active_exo_profile = {}
		var rocky_id := _active_planet_body_id if not _active_planet_body_id.is_empty() else _active_planet
		startup_proc_terrain = ProceduralPlanetTerrainScript.generate_unique_moon_or_rocky(_loader, rocky_id, _active_planet)
	elif _active_planet == "kepler":
		var exo_id := _active_planet_body_id if not _active_planet_body_id.is_empty() else "kepler-442b"
		_active_exo_profile = ExoplanetIdentityGeneratorScript.build_profile(exo_id, _active_planet_display_name)
		startup_proc_terrain = ProceduralPlanetTerrainScript.generate_for_loader(_loader, _active_exo_profile)
		ExoplanetIdentityGeneratorScript.apply_to_loader(_loader, _active_exo_profile)
	else:
		_active_exo_profile = {}

	if use_startup_overlay:
		await _startup_checkpoint("Oberfläche wird geladen", "terrain-attach")

	_terrain_water = TerrainAndWaterLayerScript.new()
	var terrain_ok: bool = _terrain_water.build(_surface_root, _loader, startup_proc_terrain)

	if use_startup_overlay:
		await _startup_checkpoint("Landschaft wird vorbereitet", "props-attach")

	_props = MiniatureWorldPropsLayerScript.new()
	var props_ok: bool = _props.build(_surface_root, _loader)

	if not terrain_ok or not props_ok or _loader.has_asset_failures():
		_fail_hard_asset_gate("Hard asset failure(s) while building surface '%s'." % _blueprint_path, _loader.asset_failures)
		return

	_cam_hud = CameraAndHudLayerScript.new()
	_cam_hud.build(_surface_root, _loader, _terrain_water.terrain_mat, true)
	_cam_hud.on_hex_selected = Callable(self, "_on_surface_hex_selected")
	_cam_hud.on_zoom_exit_up = Callable(self, "_on_surface_zoom_exit_up")
	_cam_hud.on_preset_applied = Callable(self, "_on_surface_preset_applied")

	_apply_surface_style(_active_style, _active_planet == "kepler", _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")

	if use_startup_overlay:
		await _startup_checkpoint("Galaxie wird geladen", "space-attach")

	# 2. Build Galaxy Layer (Master of Orion Spiral Galaxy)
	_galaxy_layer = GalaxyMapLayerScript.new()
	if not _galaxy_layer.build(
		self,
		Callable(self, "_on_galaxy_system_selected"),
		Callable(self, "_on_galaxy_system_open")
	):
		_fail_hard_asset_gate("Failed to load C# galaxy_blueprint.json.", ["Missing or invalid galaxy_blueprint.json"])
		return
	_galaxy_layer.on_zoom_enter_down = Callable(self, "_on_galaxy_zoom_enter_down")
	_galaxy_layer.on_zoom_enter_surface = Callable(self, "_on_system_zoom_enter_down")
	_galaxy_layer.on_space_scale_changed = Callable(self, "_on_space_scale_changed")
	_galaxy_layer.on_deep_space_resource_selected = Callable(self, "_on_galaxy_resource_selected")

	# 3. Build Embedded Planetary System Layer INSIDE Unified Galaxy 3D Space (seamless continuous zoom!)
	_system_layer = PlanetarySystemLayerScript.new()
	_system_layer.build_embedded(
		_galaxy_layer.root,
		_galaxy_layer.cam,
		self,
		Callable(self, "_on_system_planet_selected"),
		Callable(self, "_on_system_planet_land")
	)
	_galaxy_layer.attach_embedded_system(_system_layer)
	var init_sys: Dictionary = _galaxy_layer.get_system(_active_system_id)
	if init_sys.is_empty():
		init_sys = _galaxy_layer.get_system("sol")
	_system_layer.load_system(init_sys)

	if use_startup_overlay:
		await _startup_checkpoint("Spieloberfläche wird geladen", "interface-attach")

	# 4. Build Minimal Sleek 3-Layer Zoom HUD + Undo/Redo History + Subtle Ambient Audio + Cross-Fade Veil
	_history = UndoRedoHistoryScript.new()
	_audio = CivitasAmbientAudioLayerScript.new()
	_audio.build(self, _auto_quit or _test_zoom_transitions)

	_zoom_hud = MinimalZoomHudScript.new()
	_zoom_hud.build(
		self,
		Callable(self, "_switch_layer"),
		Callable(self, "_switch_planet"),
		Callable(self, "_toggle_hex_grid"),
		Callable(self, "_on_inspector_action"),
		Callable(self, "_cycle_time_of_day"),
		Callable(self, "_toggle_dev_panel"),
		Callable(self, "_cycle_season"),
		Callable(self, "_cycle_weather"),
		Callable(self, "_toggle_audio"),
		Callable(self, "_toggle_resource_medallions"),
		Callable(self, "_toggle_yield_overlay"),
		Callable(self, "_open_pause_menu")
	)
	_zoom_hud.set_audio_muted(_audio.is_muted())
	_zoom_hud.set_civitas1_callbacks(
		Callable(self, "_align_camera_north"),
		Callable(self, "_zoom_step_from_hud"),
		Callable(self, "_reset_camera_from_hud"),
		Callable(self, "_perform_undo"),
		Callable(self, "_perform_redo"),
		Callable(self, "_jump_camera_from_minimap")
	)
	_zoom_hud.rebuild_minimap(_loader)
	if _show_dev_panel_arg:
		_zoom_hud.set_dev_visible(true)

	_resource_overlay = ResourceMedallionOverlayScript.new()
	_resource_overlay.enabled = _resource_medallions_enabled
	_resource_overlay.build(self, _loader, Callable(self, "_on_medallion_hex_clicked"))

	_yield_overlay = TileYieldOverlayScript.new()
	_yield_overlay.enabled = _yield_overlay_enabled
	_yield_overlay.set_medallions_active(_resource_medallions_enabled)
	_yield_overlay.build(self, _loader)

	_pause_menu = PauseMenuOverlayScript.new()
	_pause_menu.build(
		self,
		Callable(self, "_on_pause_setting_changed"),
		Callable(self, "_reset_user_settings"),
		Callable(self, "_quit_application")
	)

	_build_transition_overlay()

	if use_startup_overlay:
		await _warm_startup_layers()

	_is_applying_history = true
	if not _auto_quit and not _test_zoom_transitions:
		_load_user_settings()
	_apply_season(_active_season, true)
	_apply_weather(_active_weather, true)
	_apply_time_of_day(_active_time, true)
	_switch_layer(_active_layer)
	_apply_initial_hex_selection()
	_is_applying_history = false
	_sync_audio_context()
	if _show_pause_menu_arg and _pause_menu:
		_pause_menu.open_menu(_build_pause_menu_state())

	var vp_size := get_viewport().get_visible_rect().size
	_last_usec = Time.get_ticks_usec()
	print("[Civitas114] Ready | Layer: %s | Planet: %s | Map: %dx%d | System: %s | %s | %dx%d | GPU: %s" % [
		_active_layer,
		_active_planet,
		_loader.width,
		_loader.height,
		_active_system_id,
		_galaxy_layer.get_hardware_telemetry_line(),
		int(vp_size.x),
		int(vp_size.y),
		RenderingServer.get_video_adapter_name(),
	])

	if use_startup_overlay:
		await _warm_startup_view("Startansicht wird vorbereitet", "warm-start-view")
		_log_startup_phase()
		_last_usec = Time.get_ticks_usec()
		set_process(true)
		set_process_unhandled_input(true)
		startup_finished.emit(true, "")

	if not _test_invalid_reload_path.is_empty():
		var prev_planet := _active_planet
		var prev_bp := _blueprint_path
		var prev_loader := _loader
		var reload_ok: bool = _reload_surface_blueprint_atomic("kepler", "tinyglade", _test_invalid_reload_path)
		var state_intact: bool = (not reload_ok) and (_active_planet == prev_planet) and (_blueprint_path == prev_bp) and (_loader == prev_loader) and (not bool(_loader.has_asset_failures()))
		if state_intact:
			print("[Civitas114] Atomic reload rollback verified: live planet '%s' (%s) remained untouched after failed reload to '%s'." % [
				_active_planet, _blueprint_path, _test_invalid_reload_path
			])
			get_tree().quit(0)
		else:
			push_error("[Civitas114] Atomic reload rollback FAILED! reload_ok=%s planet=%s bp=%s" % [
				str(reload_ok), _active_planet, _blueprint_path
			])
			get_tree().quit(1)
		return


func _warm_startup_layers() -> void:
	_galaxy_layer.set_active(false)
	_set_surface_active(true)
	await _warm_startup_view("Oberfläche wird vorbereitet", "warm-surface")
	_set_surface_active(false)
	_galaxy_layer.set_active(true)
	await _galaxy_layer.warm_startup_views(_active_system_id, _warm_startup_view)
	_galaxy_layer.set_active(false)
	_set_surface_active(true)


func _warm_startup_view(message: String, phase: String) -> void:
	await _startup_checkpoint(message, phase)
	if not await StartupFrameGate.wait_for_pipeline_quiet(get_tree()):
		print("[CivitasStartup] %s: no stable pipeline sample before timeout" % phase)


func _startup_checkpoint(message: String, phase: String) -> void:
	_log_startup_phase()
	_startup_phase_message = message
	startup_phase_changed.emit(message)
	await StartupFrameGate.wait_for_draw(get_tree())
	_startup_previous_phase = phase
	_startup_phase_started_usec = Time.get_ticks_usec()


func _log_startup_phase() -> void:
	if _startup_previous_phase.is_empty():
		return
	var elapsed_ms := float(Time.get_ticks_usec() - _startup_phase_started_usec) / 1000.0
	var counts := StartupFrameGate.pipeline_counts()
	print("[CivitasStartup] %s: %.1f ms | pipelines mesh=%d surface=%d draw=%d specialization=%d canvas=%d | GPU memory=%.1f MiB" % [
		_startup_previous_phase,
		elapsed_ms,
		counts[0], counts[1], counts[2], counts[3], counts[4],
		float(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)) / 1048576.0,
	])


func _exit_tree() -> void:
	if is_instance_valid(_transition_canvas):
		_transition_canvas.queue_free()
	_transition_canvas = null
	_transition_veil = null
	if _audio:
		_audio.cleanup()
		_audio = null
	if _history:
		_history.clear()
		_history = null
	if _zoom_hud:
		_zoom_hud.cleanup()
	if _resource_overlay:
		_resource_overlay.cleanup()
		_resource_overlay = null
	if _yield_overlay:
		_yield_overlay.cleanup()
		_yield_overlay = null
	if _pause_menu:
		_pause_menu.cleanup()
		_pause_menu = null
	if _galaxy_layer:
		_galaxy_layer.cleanup()
	if _system_layer:
		_system_layer.cleanup()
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
		if event.keycode == KEY_ESCAPE:
			_handle_escape()
			return
		if _pause_menu and _pause_menu.is_open:
			return
		if event.ctrl_pressed:
			if event.keycode == KEY_Z and not event.shift_pressed:
				_perform_undo()
				return
			if event.keycode == KEY_Y or (event.keycode == KEY_Z and event.shift_pressed):
				_perform_redo()
				return
		match event.keycode:
			KEY_F5:
				_switch_layer("surface")
				return
			KEY_F6:
				_switch_layer("system")
				return
			KEY_F7:
				_switch_layer("galaxy")
				return
			KEY_F8:
				if _active_layer == "surface":
					_cycle_time_of_day()
				return
			KEY_F9:
				if _active_layer == "surface" and _has_living_climate():
					_cycle_season()
				return
			KEY_F10:
				if _active_layer == "surface" and _has_living_climate():
					_cycle_weather()
				return
			KEY_F12:
				_toggle_dev_panel()
				return
			KEY_M:
				_toggle_audio()
				return
			KEY_F1:
				if _active_layer == "surface":
					_apply_surface_style("tinyglade", _active_planet == "kepler", _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")
				return
			KEY_F2:
				if _active_layer == "surface":
					_apply_surface_style("leckerbissen", false, _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")
				return
			KEY_G:
				_toggle_hex_grid()
				return
			KEY_R:
				if _active_layer == "surface":
					_toggle_resource_medallions()
				return
			KEY_Y:
				if _active_layer == "surface":
					_toggle_yield_overlay()
				return
			KEY_H:
				if _zoom_hud and _zoom_hud.canvas:
					var next_hud: bool = not bool(_zoom_hud.canvas.visible)
					_zoom_hud.set_visible(next_hud)
					if _resource_overlay:
						_resource_overlay.set_layer_active(next_hud and _active_layer == "surface")
					if _yield_overlay:
						_yield_overlay.set_layer_active(next_hud and _active_layer == "surface")
				return

	if _pause_menu and _pause_menu.is_open:
		return

	match _active_layer:
		"surface":
			if _cam_hud:
				_cam_hud.handle_input(event)
		"system", "galaxy":
			if _galaxy_layer:
				_galaxy_layer.handle_input(event)


func _process(delta: float) -> void:
	var now_usec := Time.get_ticks_usec()
	var dt_ms := float(now_usec - _last_usec) / 1000.0
	_last_usec = now_usec
	_elapsed_time += delta

	match _active_layer:
		"surface":
			if _props:
				_props.update(_elapsed_time, _active_time == "day")
				if _cam_hud and _cam_hud.cam:
					_props.update_chunk_shadows(_cam_hud.cam.global_position, delta, _auto_quit and _frame_in_shot < 4)
			if _cam_hud:
				_cam_hud.update(delta)
				if _resource_overlay:
					_resource_overlay.update(_cam_hud.cam, _cam_hud._current_dist)
				if _yield_overlay:
					_yield_overlay.update(_cam_hud.cam, _cam_hud._current_dist)
			if not (_pause_menu and _pause_menu.is_open):
				_step_auto_cycles(delta)
			if _wegC and _active_style == "tinyglade":
				if _cam_hud:
					var focus_xz := Vector2(_cam_hud._current_focus.x, _cam_hud._current_focus.z)
					if not _cam_hud._selected_tile.is_empty():
						focus_xz = Vector2(float(_cam_hud._selected_tile.get("cx", focus_xz.x)), float(_cam_hud._selected_tile.get("cz", focus_xz.y)))
					_wegC.set_clear_focus(focus_xz, 22.0)
					_wegC.set_camera_distance(_cam_hud._current_dist)
				_wegC.update(_elapsed_time, delta)
		"system", "galaxy":
			if _galaxy_layer:
				_galaxy_layer.update(delta)

	_update_transition(delta)
	if _audio:
		_audio.update(delta)
	if _zoom_hud:
		_zoom_hud.update_toast(delta)
		var hud_yaw := 0.0
		var hud_focus := Vector2.ZERO
		if _active_layer == "surface" and _cam_hud:
			hud_yaw = _cam_hud._current_yaw
			hud_focus = Vector2(_cam_hud._current_focus.x, _cam_hud._current_focus.z)
		elif _galaxy_layer:
			hud_yaw = _galaxy_layer._current_yaw
			hud_focus = Vector2(_galaxy_layer._current_focus.x, _galaxy_layer._current_focus.z)
		_zoom_hud.update_camera_telemetry(
			hud_yaw,
			hud_focus,
			_history != null and _history.can_undo(),
			_history != null and _history.can_redo()
		)
		# Continuous 3-Zone Zoom-Progress (0.0=Close Surface -> 0.33=System -> 0.66=Galaxy -> 1.0=Wide Galaxy)
		var zp := 0.15
		if _active_layer == "surface" and _cam_hud:
			var s_pct := clampf((_cam_hud._current_dist - _cam_hud._min_dist) / maxf(_cam_hud._max_dist - _cam_hud._min_dist, 1.0), 0.0, 1.0)
			zp = s_pct * 0.333
		elif _galaxy_layer:
			var gd := float(_galaxy_layer._current_dist)
			if gd <= GalaxyMapLayerScript.SYSTEM_HUD_THRESHOLD:
				var sys_t := clampf((gd - GalaxyMapLayerScript.COMFORTABLE_MIN_DIST) / maxf(GalaxyMapLayerScript.SYSTEM_HUD_THRESHOLD - GalaxyMapLayerScript.COMFORTABLE_MIN_DIST, 0.1), 0.0, 1.0)
				zp = 0.333 + sys_t * 0.333
			else:
				var gal_t := clampf((gd - GalaxyMapLayerScript.SYSTEM_HUD_THRESHOLD) / maxf(GalaxyMapLayerScript.COMFORTABLE_MAX_DIST - GalaxyMapLayerScript.SYSTEM_HUD_THRESHOLD, 1.0), 0.0, 1.0)
				zp = 0.666 + gal_t * 0.334
		_zoom_hud.update_zoom_progress(zp)

	_smooth_dt_ms = lerpf(_smooth_dt_ms, clampf(dt_ms, 1.0, 200.0), 0.12)
	_dev_refresh_accum += delta
	if _zoom_hud and _zoom_hud.is_dev_visible() and _dev_refresh_accum >= 0.10:
		_dev_refresh_accum = 0.0
		_refresh_dev_panel()

	if _test_zoom_transitions:
		_step_zoom_transitions_self_test(delta)
		return

	if _auto_quit and not _captured_done:
		_step_single_capture(dt_ms)


func _switch_layer(layer_key: String, from_scroll_transition: bool = false) -> void:
	var norm := layer_key.strip_edges().to_lower()
	if norm != "surface" and norm != "system" and norm != "galaxy":
		norm = "surface"
	var prev_layer := _active_layer
	var before_state := _capture_history_state() if (not _is_applying_history and norm != _active_layer) else {}
	if not from_scroll_transition:
		_cancel_transition_state()
	_active_layer = norm

	# Unified Space Layer: "system" and "galaxy" share ONE continuous 3D camera & scene!
	var is_surface := (norm == "surface")
	var is_system := (norm == "system")
	var is_space := not is_surface
	var was_space := (prev_layer == "system" or prev_layer == "galaxy")

	_set_surface_active(is_surface)
	var hud_vis: bool = true if (_zoom_hud == null or _zoom_hud.canvas == null) else bool(_zoom_hud.canvas.visible)
	if _resource_overlay:
		_resource_overlay.set_layer_active(is_surface and hud_vis)
	if _yield_overlay:
		_yield_overlay.set_layer_active(is_surface and hud_vis)
	if _galaxy_layer:
		_galaxy_layer.set_active(is_space)
		if is_space and not from_scroll_transition:
			var instant_move := (not was_space) or _auto_quit or _test_zoom_transitions
			if is_system:
				_galaxy_layer.glide_to_system(_active_system_id, instant_move)
			else:
				_galaxy_layer.glide_to_galaxy(instant_move)

	if is_surface:
		_refresh_surface_hud()
	elif is_system:
		_refresh_system_hud()
	else:
		_refresh_galaxy_hud()

	_sync_audio_context()
	if not before_state.is_empty():
		var lbl := "Ebene: Oberfläche" if norm == "surface" else ("Ebene: Planetensystem" if norm == "system" else "Ebene: Galaxie")
		_record_history_action(lbl, before_state)


func _on_space_scale_changed(in_system: bool, mounted_sys_id: String) -> void:
	if _active_layer == "surface":
		return
	if not mounted_sys_id.is_empty():
		_active_system_id = mounted_sys_id
	var next_layer := "system" if in_system else "galaxy"
	if next_layer != _active_layer:
		_active_layer = next_layer
	if _active_layer == "system":
		_refresh_system_hud()
	else:
		_refresh_galaxy_hud()


func _set_surface_active(enabled: bool) -> void:
	if _surface_root:
		_surface_root.visible = enabled
	if _wegC and is_instance_valid(_wegC.world_env):
		if enabled and _wegC.world_env.get_parent() == null:
			_surface_root.add_child(_wegC.world_env)
		elif not enabled and _wegC.world_env.get_parent() != null:
			_surface_root.remove_child(_wegC.world_env)
	if _style and is_instance_valid(_style.world_env):
		if enabled and _style.world_env.get_parent() == null:
			_surface_root.add_child(_style.world_env)
		elif not enabled and _style.world_env.get_parent() != null:
			_surface_root.remove_child(_style.world_env)
	if enabled and _cam_hud and _cam_hud.cam:
		_cam_hud.cam.current = true


func _has_living_climate() -> bool:
	return _active_planet != "mars" and _active_planet != "moon" and _active_planet != "europa" and _active_planet != "titan"


func _normalize_planet_key(raw_key: String) -> String:
	var k := raw_key.strip_edges().to_lower()
	if k.is_empty() or k == "earth" or k == "erde" or k == "sol-earth" or k == "realworld" or k == "weltkarte" or k == "real-world":
		return "earth"
	if k.begins_with("europa") or k == "sol-europa":
		return "europa"
	if k.begins_with("titan") or k == "sol-titan":
		return "titan"
	if k.begins_with("mars") or k == "sol-mars":
		return "mars"
	if k.begins_with("moon") or k.begins_with("mond") or k == "sol-moon":
		return "moon"
	# Any other planet id (kepler, kepler-442b, antares-1, vega-2, sirius-3, etc.) is a unique exoplanet!
	return "kepler"


const SHOWCASE_EXO_IDS := ["kepler-442b", "rubin-canyon", "iris-terraces", "smaragd-delta", "karmin-herbst", "alpen-seen"]
var _showcase_exo_idx: int = 0


func _switch_planet(planet_key: String) -> void:
	var before_state := _capture_history_state() if not _is_applying_history else {}
	var norm := _normalize_planet_key(planet_key)
	if norm == "kepler":
		if _active_planet == "kepler":
			_showcase_exo_idx = (_showcase_exo_idx + 1) % SHOWCASE_EXO_IDS.size()
		_active_planet_body_id = SHOWCASE_EXO_IDS[_showcase_exo_idx]
	else:
		_active_planet_body_id = ""
	_active_planet_display_name = ""
	_active_planet_is_moon = (norm == "moon" or norm == "europa" or norm == "titan")
	_active_surface_system_id = "kepler" if norm == "kepler" else "sol"
	if not _reload_surface_blueprint_atomic(norm, "tinyglade"):
		push_error("[CivitasFrameworkHost] Planet switch to '%s' aborted; keeping live planet '%s' untouched." % [norm, _active_planet])
		return
	if _active_layer == "surface":
		_refresh_surface_hud()
	_sync_audio_context()
	if not before_state.is_empty():
		var p_lbl := "Kepler-442b" if norm == "kepler" else ("Mars" if norm == "mars" else ("Europa" if norm == "europa" else ("Titan" if norm == "titan" else ("Mond" if norm == "moon" else "Erde"))))
		_record_history_action("Planet: %s" % p_lbl, before_state)


func _resolve_blueprint_path_for_world(preset_key: String, map_size: int) -> String:
	# Minimum playable world/moon size is 12x12 (144 hexes) — NEVER 5x5!
	if preset_key == "europa":
		return DEFAULT_BLUEPRINT_EUROPA
	if preset_key == "titan":
		return DEFAULT_BLUEPRINT_TITAN
	if preset_key == "moon":
		return DEFAULT_BLUEPRINT_MOON
	if preset_key == "mars":
		return DEFAULT_BLUEPRINT_MARS
	if map_size <= 12:
		if preset_key == "kepler":
			return DEFAULT_BLUEPRINT_KEPLER_12
		return DEFAULT_BLUEPRINT_EARTH_12
	if preset_key == "kepler":
		return DEFAULT_BLUEPRINT_KEPLER
	return DEFAULT_BLUEPRINT_EARTH


func _reload_surface_blueprint_atomic(planet_key: String, style_key: String, explicit_bp_path: String = "") -> bool:
	var target_bp := explicit_bp_path
	if target_bp.is_empty():
		target_bp = DEFAULT_BLUEPRINT_EARTH
		if planet_key == "kepler":
			target_bp = DEFAULT_BLUEPRINT_KEPLER
		elif planet_key == "mars":
			target_bp = DEFAULT_BLUEPRINT_MARS
		elif planet_key == "moon":
			target_bp = DEFAULT_BLUEPRINT_MOON
		elif planet_key == "europa":
			target_bp = DEFAULT_BLUEPRINT_EUROPA
		elif planet_key == "titan":
			target_bp = DEFAULT_BLUEPRINT_TITAN
		elif style_key == "leckerbissen":
			target_bp = DEFAULT_BLUEPRINT_LECKERBISSEN

	var is_real_earth: bool = (planet_key == "earth" or planet_key == "realworld") and (_active_planet_body_id.is_empty() or _active_planet_body_id == "sol-earth")
	var is_real_mars: bool = (planet_key == "mars") and (_active_planet_body_id.is_empty() or _active_planet_body_id == "sol-mars")
	if (planet_key == "earth" or planet_key == "mars") and not is_real_earth and not is_real_mars:
		planet_key = "kepler"
		if explicit_bp_path.is_empty() or target_bp == DEFAULT_BLUEPRINT_EARTH or target_bp == DEFAULT_BLUEPRINT_MARS:
			target_bp = DEFAULT_BLUEPRINT_KEPLER

	var next_exo_profile: Dictionary = {}
	if planet_key == "kepler":
		var exo_id := _active_planet_body_id if not _active_planet_body_id.is_empty() else "kepler-442b"
		next_exo_profile = ExoplanetIdentityGeneratorScript.build_profile(exo_id, _active_planet_display_name)
		var hw_max_w: int = int(_galaxy_layer.hardware_profile.get("max_exoplanet_map_size", 72)) if _galaxy_layer else 72
		next_exo_profile["map_width"] = 36 if _active_planet_is_moon else hw_max_w

	var same_body_identity: bool = (planet_key == _active_planet) and (_active_planet_body_id == _last_loaded_body_id)
	var same_exo_identity: bool = (planet_key != "kepler") or (str(next_exo_profile.get("body_id", "")) == str(_active_exo_profile.get("body_id", "")))
	if target_bp == _blueprint_path and same_body_identity and same_exo_identity:
		_active_planet = planet_key
		_active_exo_profile = next_exo_profile
		_apply_surface_style(style_key, _active_planet == "kepler", _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")
		return true

	# Stage & validate completely in an isolated BlueprintLoader + detached Node3D before touching live state!
	var staged_loader: RefCounted = BlueprintLoaderScript.new()
	if not staged_loader.load_all(target_bp):
		push_error("[CivitasFrameworkHost] Atomic reload staging failed for '%s'; live scene preserved." % target_bp)
		return false

	var staged_proc_terrain: Dictionary = {}
	if planet_key == "earth" or planet_key == "realworld":
		staged_proc_terrain = ProceduralPlanetTerrainScript.generate_real_world_earth(staged_loader)
	elif planet_key == "mars":
		staged_proc_terrain = ProceduralPlanetTerrainScript.generate_mars_calm(staged_loader)
	elif planet_key == "moon" or planet_key == "europa" or planet_key == "titan":
		var rocky_id := _active_planet_body_id if not _active_planet_body_id.is_empty() else planet_key
		staged_proc_terrain = ProceduralPlanetTerrainScript.generate_unique_moon_or_rocky(staged_loader, rocky_id, planet_key)
	elif planet_key == "kepler" and not next_exo_profile.is_empty():
		staged_proc_terrain = ProceduralPlanetTerrainScript.generate_for_loader(staged_loader, next_exo_profile)
		ExoplanetIdentityGeneratorScript.apply_to_loader(staged_loader, next_exo_profile)

	var staged_root := Node3D.new()
	staged_root.name = "SurfaceStagedRoot"
	var staged_terrain: RefCounted = TerrainAndWaterLayerScript.new()
	var staged_terrain_ok: bool = staged_terrain.build(staged_root, staged_loader, staged_proc_terrain)
	var staged_props: RefCounted = MiniatureWorldPropsLayerScript.new()
	var staged_props_ok: bool = staged_props.build(staged_root, staged_loader)

	if not staged_terrain_ok or not staged_props_ok or staged_loader.has_asset_failures():
		push_error("[CivitasFrameworkHost] Atomic reload asset validation failed for '%s'; live scene preserved." % target_bp)
		staged_terrain.cleanup()
		staged_props.cleanup()
		staged_root.free()
		return false

	# Full success — atomically swap live surface geometry, loader, active planet, and style!
	if _wegC:
		_wegC.detach(_surface_root, _cam_hud.cam if _cam_hud else null)
		_wegC = null
	if _style:
		_style.detach()
		_style = null
	if _terrain_water:
		_terrain_water.cleanup()
	if _props:
		_props.cleanup()

	for child in _surface_root.get_children():
		if _cam_hud and (child == _cam_hud.cam or child == _cam_hud._hud_layer):
			continue
		child.queue_free()

	for staged_child in staged_root.get_children():
		staged_root.remove_child(staged_child)
		_surface_root.add_child(staged_child)
	staged_root.free()

	_loader = staged_loader
	_terrain_water = staged_terrain
	_props = staged_props
	_blueprint_path = target_bp
	_active_planet = planet_key
	_last_loaded_body_id = _active_planet_body_id
	_active_exo_profile = next_exo_profile

	if _cam_hud:
		_cam_hud.reconfigure_for_loader(_loader, _terrain_water.terrain_mat)
	if _resource_overlay:
		_resource_overlay.rebuild_for_loader(_loader)
		_resource_overlay.clear_selected_hex()
	if _yield_overlay:
		_yield_overlay.rebuild_for_loader(_loader)
		_yield_overlay.clear_selected_hex()
	if _zoom_hud:
		_zoom_hud.rebuild_minimap(_loader)

	_apply_surface_style(style_key, _active_planet == "kepler", _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")
	return true


func _align_camera_north() -> void:
	if _active_layer == "surface" and _cam_hud:
		_cam_hud._target_yaw = 0.0
		_cam_hud._zoom_anchor_active = false
	elif _galaxy_layer:
		_galaxy_layer._target_yaw = 0.0
		_galaxy_layer._zoom_anchor_active = false
	if _zoom_hud:
		_zoom_hud.show_toast("Kompass: Norden ausgerichtet")


func _zoom_step_from_hud(factor: float) -> void:
	var vp_center := get_viewport().get_visible_rect().size * 0.5
	if _active_layer == "surface" and _cam_hud:
		_cam_hud._zoom_toward_mouse(vp_center, factor)
	elif _galaxy_layer:
		_galaxy_layer._zoom_toward_mouse(vp_center, factor)


func _reset_camera_from_hud() -> void:
	match _active_layer:
		"surface":
			if _cam_hud:
				_cam_hud.apply_preset("hero", false)
		"system":
			if _galaxy_layer:
				_galaxy_layer.glide_to_system(_active_system_id, false)
		"galaxy":
			if _galaxy_layer:
				_galaxy_layer.glide_to_galaxy(false)
	if _zoom_hud:
		_zoom_hud.show_toast("Kamera zentriert")


func _jump_camera_from_minimap(world_xz: Vector2) -> void:
	if _active_layer != "surface" or _cam_hud == null:
		return
	_cam_hud._zoom_anchor_active = false
	_cam_hud._target_focus = Vector3(world_xz.x, _cam_hud._target_focus.y, world_xz.y)


func _toggle_hex_grid() -> void:
	var before_state := _capture_history_state() if not _is_applying_history else {}
	var next_on := false
	match _active_layer:
		"surface":
			if _cam_hud == null:
				return
			_cam_hud.hex_grid_enabled = not _cam_hud.hex_grid_enabled
			next_on = _cam_hud.hex_grid_enabled
			_refresh_surface_hud()
		"system":
			if _system_layer == null:
				return
			next_on = _system_layer.toggle_orbit_rings()
			_refresh_system_hud()
		"galaxy":
			if _galaxy_layer == null:
				return
			next_on = _galaxy_layer.toggle_star_lanes()
			_refresh_galaxy_hud()
	if not before_state.is_empty():
		_record_history_action("Overlay: %s" % ("AN" if next_on else "AUS"), before_state)


func _toggle_audio() -> void:
	if _audio == null:
		return
	var muted: bool = _audio.toggle_muted()
	if _zoom_hud:
		_zoom_hud.set_audio_muted(muted)
		_zoom_hud.show_toast("Audio: AUS" if muted else "Audio: AN (dezent)")
		if _zoom_hud.is_dev_visible():
			_refresh_dev_panel()


func _toggle_resource_medallions() -> void:
	if _active_layer != "surface":
		return
	_resource_medallions_enabled = not _resource_medallions_enabled
	if _resource_overlay:
		_resource_overlay.set_enabled(_resource_medallions_enabled)
		if _resource_medallions_enabled and _cam_hud:
			_resource_overlay.update(_cam_hud.cam, _cam_hud._current_dist)
	if _yield_overlay:
		_yield_overlay.set_medallions_active(_resource_medallions_enabled)
	_refresh_surface_hud()
	if _zoom_hud:
		_zoom_hud.show_toast("Ressourcen-Medaillons: AN" if _resource_medallions_enabled else "Ressourcen-Medaillons: AUS")


func _toggle_yield_overlay() -> void:
	if _active_layer != "surface":
		return
	_yield_overlay_enabled = not _yield_overlay_enabled
	if _yield_overlay:
		_yield_overlay.set_medallions_active(_resource_medallions_enabled)
		_yield_overlay.set_enabled(_yield_overlay_enabled)
		if _yield_overlay_enabled and _cam_hud:
			_yield_overlay.update(_cam_hud.cam, _cam_hud._current_dist)
	_refresh_surface_hud()
	if _zoom_hud:
		_zoom_hud.show_toast("Ertrags-Overlay: AN" if _yield_overlay_enabled else "Ertrags-Overlay: AUS")


func _open_pause_menu() -> void:
	if _pause_menu == null:
		return
	if _pause_menu.is_open:
		_pause_menu.close_menu()
	else:
		_pause_menu.open_menu(_build_pause_menu_state())


func _handle_escape() -> void:
	if _pause_menu == null:
		return
	_pause_menu.handle_escape(_build_pause_menu_state())


func _quit_application() -> void:
	_save_user_settings()
	get_tree().quit(0)


func _build_pause_menu_state() -> Dictionary:
	var layer_lbl := "Oberfläche"
	if _active_layer == "system":
		layer_lbl = "Planetensystem"
	elif _active_layer == "galaxy":
		layer_lbl = "Galaxie"
	var world_lbl := _active_planet_display_name if not _active_planet_display_name.is_empty() else _active_planet.capitalize()
	if _active_planet == "earth" and _active_planet_display_name.is_empty():
		world_lbl = "Erde (%dx%d)" % [_loader.width, _loader.height] if _loader else "Erde"
	var grid_on := false
	match _active_layer:
		"surface": grid_on = bool(_cam_hud.hex_grid_enabled) if _cam_hud else false
		"system": grid_on = bool(_system_layer.orbit_rings_enabled) if _system_layer else true
		"galaxy": grid_on = bool(_galaxy_layer.star_lanes_enabled) if _galaxy_layer else true
	return {
		"layer_label": layer_lbl,
		"world_label": world_lbl,
		"style": _active_style,
		"window_mode": _window_mode,
		"time": _active_time,
		"time_auto": _time_auto,
		"season": _active_season,
		"season_auto": _season_auto,
		"weather": _active_weather,
		"weather_auto": _weather_auto,
		"has_living_climate": _has_living_climate(),
		"zoom_speed": _zoom_speed_mult,
		"pan_speed": _pan_speed_mult,
		"surface_min_dist": _surface_min_dist,
		"surface_exit_dist": _surface_exit_dist,
		"audio_volume": _audio_volume_pct,
		"audio_muted": _audio.is_muted() if _audio else false,
		"resources_on": _resource_medallions_enabled,
		"yields_on": _yield_overlay_enabled,
		"grid_on": grid_on,
	}


func _on_pause_setting_changed(key: String, value: Variant) -> void:
	match key:
		"style":
			var s_key := str(value)
			if _active_layer == "surface":
				_apply_surface_style(s_key, _active_planet == "kepler", _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")
			else:
				_active_style = s_key
		"window_mode":
			_window_mode = str(value)
			_apply_window_mode()
		"time_mode":
			var tm := str(value)
			if tm == "auto":
				_time_auto = true
				_time_cycle_elapsed = 0.0
			else:
				_time_auto = false
				_active_time = tm
				_apply_time_of_day(_active_time, false)
			if _active_layer == "surface":
				_refresh_surface_hud()
			_sync_audio_context()
		"season_mode":
			if _has_living_climate():
				var sm := str(value)
				if sm == "auto":
					_season_auto = true
					_season_cycle_elapsed = 0.0
				else:
					_season_auto = false
					_active_season = sm
					_apply_season(_active_season, false)
				if _active_layer == "surface":
					_refresh_surface_hud()
		"weather_mode":
			if _has_living_climate():
				var wm := str(value)
				if wm == "auto":
					_weather_auto = true
					_weather_cycle_elapsed = 0.0
				else:
					_weather_auto = false
					_active_weather = wm
					_apply_weather(_active_weather, false)
				if _active_layer == "surface":
					_refresh_surface_hud()
				_sync_audio_context()
		"zoom_speed":
			_zoom_speed_mult = clampf(float(value), 0.5, 2.0)
			_apply_camera_speeds()
		"pan_speed":
			_pan_speed_mult = clampf(float(value), 0.5, 2.0)
			_apply_camera_speeds()
		"surface_min_dist":
			_surface_min_dist = clampf(float(value), 18.0, 60.0)
			if _cam_hud:
				_cam_hud.apply_custom_zoom_bounds(_surface_min_dist, _surface_exit_dist)
		"surface_exit_dist":
			_surface_exit_dist = clampf(float(value), 150.0, 340.0)
			if _cam_hud:
				_cam_hud.apply_custom_zoom_bounds(_surface_min_dist, _surface_exit_dist)
		"audio_volume":
			_audio_volume_pct = clampf(float(value), 0.0, 100.0)
			if _audio:
				_audio.set_volume_percent(_audio_volume_pct)
		"audio_muted":
			var m := bool(value)
			if _audio:
				_audio.set_muted(m)
			if _zoom_hud:
				_zoom_hud.set_audio_muted(m)
		"resources_on":
			_resource_medallions_enabled = bool(value)
			if _resource_overlay:
				_resource_overlay.set_enabled(_resource_medallions_enabled)
			if _yield_overlay:
				_yield_overlay.set_medallions_active(_resource_medallions_enabled)
			if _active_layer == "surface":
				_refresh_surface_hud()
		"yields_on":
			_yield_overlay_enabled = bool(value)
			if _yield_overlay:
				_yield_overlay.set_medallions_active(_resource_medallions_enabled)
				_yield_overlay.set_enabled(_yield_overlay_enabled)
			if _active_layer == "surface":
				_refresh_surface_hud()
		"grid_on":
			var g_on := bool(value)
			if _cam_hud:
				_cam_hud.hex_grid_enabled = g_on
			if _active_layer == "surface":
				_refresh_surface_hud()
	_save_user_settings()


func _reset_user_settings() -> void:
	_window_mode = "windowed"
	_zoom_speed_mult = 1.0
	_pan_speed_mult = 1.0
	_surface_min_dist = 28.0
	_surface_exit_dist = 290.0
	if _cam_hud:
		_cam_hud.apply_custom_zoom_bounds(_surface_min_dist, _surface_exit_dist)
	_audio_volume_pct = 50.0
	_time_auto = true
	_season_auto = true
	_weather_auto = true
	_resource_medallions_enabled = true
	_yield_overlay_enabled = false
	if _cam_hud:
		_cam_hud.hex_grid_enabled = false
	if _audio:
		_audio.set_volume_percent(_audio_volume_pct)
		_audio.set_muted(false)
	if _zoom_hud:
		_zoom_hud.set_audio_muted(false)
	if _resource_overlay:
		_resource_overlay.set_enabled(true)
	if _yield_overlay:
		_yield_overlay.set_medallions_active(true)
		_yield_overlay.set_enabled(false)
	_apply_camera_speeds()
	if _cam_hud:
		_cam_hud.apply_custom_zoom_bounds(_surface_min_dist, _surface_exit_dist)
	_apply_window_mode()
	if _active_style != "tinyglade" and _active_layer == "surface":
		_apply_surface_style("tinyglade", _active_planet == "kepler", _active_planet == "mars", _active_planet == "moon", _active_planet == "europa", _active_planet == "titan")
	if _active_layer == "surface":
		_refresh_surface_hud()
	if _pause_menu:
		_pause_menu.sync_state(_build_pause_menu_state())
	_save_user_settings()


func _apply_camera_speeds() -> void:
	if _cam_hud:
		_cam_hud.zoom_speed_mult = _zoom_speed_mult
		_cam_hud.pan_speed_mult = _pan_speed_mult
	if _system_layer:
		_system_layer.zoom_speed_mult = _zoom_speed_mult
		_system_layer.pan_speed_mult = _pan_speed_mult
	if _galaxy_layer:
		_galaxy_layer.zoom_speed_mult = _zoom_speed_mult
		_galaxy_layer.pan_speed_mult = _pan_speed_mult


func _apply_window_mode() -> void:
	if _auto_quit or _test_zoom_transitions:
		return
	match _window_mode:
		"borderless":
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)
		"fullscreen":
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_EXCLUSIVE_FULLSCREEN)
		_:
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)


func _save_user_settings() -> void:
	if _auto_quit or _test_zoom_transitions:
		return
	var data := {
		"window_mode": _window_mode,
		"zoom_speed": _zoom_speed_mult,
		"pan_speed": _pan_speed_mult,
		"surface_min_dist": _surface_min_dist,
		"surface_exit_dist": _surface_exit_dist,
		"audio_volume": _audio_volume_pct,
		"audio_muted": _audio.is_muted() if _audio else false,
		"resources_on": _resource_medallions_enabled,
		"yields_on": _yield_overlay_enabled,
	}
	var f := FileAccess.open(SETTINGS_FILE_PATH, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(data, "  "))
		f.close()


func _load_user_settings() -> void:
	if not FileAccess.file_exists(SETTINGS_FILE_PATH):
		return
	var raw := FileAccess.get_file_as_string(SETTINGS_FILE_PATH)
	if raw.is_empty():
		return
	var parsed: Variant = JSON.parse_string(raw)
	if not (parsed is Dictionary):
		return
	var d := parsed as Dictionary
	_window_mode = str(d.get("window_mode", "windowed"))
	_zoom_speed_mult = clampf(float(d.get("zoom_speed", 1.0)), 0.5, 2.0)
	_pan_speed_mult = clampf(float(d.get("pan_speed", 1.0)), 0.5, 2.0)
	_surface_min_dist = clampf(float(d.get("surface_min_dist", 28.0)), 18.0, 60.0)
	_surface_exit_dist = clampf(float(d.get("surface_exit_dist", 225.0)), 150.0, 340.0)
	_audio_volume_pct = clampf(float(d.get("audio_volume", 50.0)), 0.0, 100.0)
	_resource_medallions_enabled = bool(d.get("resources_on", true))
	_yield_overlay_enabled = bool(d.get("yields_on", false))
	var muted := bool(d.get("audio_muted", false))
	if _audio:
		_audio.set_volume_percent(_audio_volume_pct)
		_audio.set_muted(muted)
	if _zoom_hud:
		_zoom_hud.set_audio_muted(muted)
	if _resource_overlay:
		_resource_overlay.set_enabled(_resource_medallions_enabled)
	if _yield_overlay:
		_yield_overlay.set_medallions_active(_resource_medallions_enabled)
		_yield_overlay.set_enabled(_yield_overlay_enabled)
	_apply_camera_speeds()
	if _cam_hud:
		_cam_hud.apply_custom_zoom_bounds(_surface_min_dist, _surface_exit_dist)
	_apply_window_mode()


func _on_medallion_hex_clicked(q: int, r: int) -> void:
	if _active_layer != "surface" or _cam_hud == null:
		return
	_cam_hud.select_hex(q, r)


func _sync_audio_context() -> void:
	if _audio == null:
		return
	_audio.set_context(_active_layer, _active_planet, _active_time, _active_weather)


func _on_coastal_thunder_strike(intensity: float, pan: float) -> void:
	if _audio and _active_layer == "surface":
		_audio.trigger_thunder(intensity, pan)


func _capture_history_state() -> Dictionary:
	var overlay_on := false
	match _active_layer:
		"surface": overlay_on = bool(_cam_hud.hex_grid_enabled) if _cam_hud else false
		"system": overlay_on = bool(_system_layer.orbit_rings_enabled) if _system_layer else true
		"galaxy": overlay_on = bool(_galaxy_layer.star_lanes_enabled) if _galaxy_layer else true
	var hex_sel: bool = (_cam_hud != null and not _cam_hud._selected_tile.is_empty())
	var hex_q: int = int(_cam_hud._selected_tile.get("q", 0)) if hex_sel else 0
	var hex_r: int = int(_cam_hud._selected_tile.get("r", 0)) if hex_sel else 0
	return {
		"layer": _active_layer,
		"planet": _active_planet,
		"blueprint_path": _blueprint_path,
		"planet_display_name": _active_planet_display_name,
		"planet_is_moon": _active_planet_is_moon,
		"surface_system_id": _active_surface_system_id,
		"system_id": _active_system_id,
		"time": _active_time,
		"season": _active_season,
		"weather": _active_weather,
		"time_auto": _time_auto,
		"season_auto": _season_auto,
		"weather_auto": _weather_auto,
		"overlay_on": overlay_on,
		"hex_selected": hex_sel,
		"hex_q": hex_q,
		"hex_r": hex_r,
	}


func _record_history_action(label: String, before_state: Dictionary) -> void:
	if _history == null or _is_applying_history:
		return
	_history.push_action(label, before_state, _capture_history_state())


func _apply_history_state(state: Dictionary) -> void:
	if state.is_empty():
		return
	_is_applying_history = true
	var target_sys_id := str(state.get("system_id", _active_system_id))
	if target_sys_id != _active_system_id and _galaxy_layer and _system_layer:
		var sys: Dictionary = _galaxy_layer.get_system(target_sys_id)
		if not sys.is_empty():
			_active_system_id = target_sys_id
			_system_layer.load_system(sys)

	var target_planet := str(state.get("planet", _active_planet))
	var target_bp := str(state.get("blueprint_path", ""))
	_active_planet_display_name = str(state.get("planet_display_name", ""))
	_active_planet_is_moon = bool(state.get("planet_is_moon", false))
	_active_surface_system_id = str(state.get("surface_system_id", "sol"))
	if target_planet != _active_planet or (not target_bp.is_empty() and target_bp != _blueprint_path):
		_reload_surface_blueprint_atomic(target_planet, _active_style, target_bp)

	_active_season = str(state.get("season", _active_season))
	_active_weather = str(state.get("weather", _active_weather))
	_active_time = str(state.get("time", _active_time))
	_time_auto = bool(state.get("time_auto", _time_auto))
	_season_auto = bool(state.get("season_auto", _season_auto))
	_weather_auto = bool(state.get("weather_auto", _weather_auto))
	_apply_season(_active_season, false)
	_apply_weather(_active_weather, false)
	_apply_time_of_day(_active_time, false)

	var target_layer := str(state.get("layer", _active_layer))
	_switch_layer(target_layer)

	var overlay_on := bool(state.get("overlay_on", false))
	match target_layer:
		"surface":
			if _cam_hud:
				_cam_hud.hex_grid_enabled = overlay_on
				if bool(state.get("hex_selected", false)):
					_cam_hud.select_hex(int(state.get("hex_q", 0)), int(state.get("hex_r", 0)))
				else:
					_cam_hud._selected_tile = {}
			_refresh_surface_hud()
		"system":
			if _system_layer:
				_system_layer.set_orbit_rings_visible(overlay_on)
			_refresh_system_hud()
		"galaxy":
			if _galaxy_layer:
				_galaxy_layer.set_star_lanes_visible(overlay_on)
			_refresh_galaxy_hud()

	_sync_audio_context()
	_is_applying_history = false
	if _zoom_hud and _zoom_hud.is_dev_visible():
		_refresh_dev_panel()


func _perform_undo() -> void:
	if _history == null or not _history.can_undo():
		if _zoom_hud:
			_zoom_hud.show_toast("Nichts zum Rückgängigmachen")
		return
	var entry: Dictionary = _history.undo()
	_apply_history_state(entry.get("state", {}))
	if _zoom_hud:
		_zoom_hud.show_toast("Rückgängig: %s" % str(entry.get("label", "")))


func _perform_redo() -> void:
	if _history == null or not _history.can_redo():
		if _zoom_hud:
			_zoom_hud.show_toast("Nichts zum Wiederholen")
		return
	var entry: Dictionary = _history.redo()
	_apply_history_state(entry.get("state", {}))
	if _zoom_hud:
		_zoom_hud.show_toast("Wiederholen: %s" % str(entry.get("label", "")))


func _toggle_dev_panel() -> void:
	if _zoom_hud == null:
		return
	_zoom_hud.set_dev_visible(not _zoom_hud.is_dev_visible())
	if _zoom_hud.is_dev_visible():
		_refresh_dev_panel()


func _refresh_dev_panel() -> void:
	if _zoom_hud == null or not _zoom_hud.is_dev_visible():
		return
	var layer_lbl := "Oberfläche"
	if _active_layer == "system":
		layer_lbl = "Planetensystem"
	elif _active_layer == "galaxy":
		layer_lbl = "Galaxie"
	var surf_z: Dictionary = _cam_hud.get_zoom_telemetry() if _cam_hud else {}
	var sys_z: Dictionary = _system_layer.get_zoom_telemetry() if _system_layer else {}
	var gal_z: Dictionary = _galaxy_layer.get_zoom_telemetry() if _galaxy_layer else {}
	var fps := 1000.0 / maxf(_smooth_dt_ms, 0.01)
	var draw_calls := int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	var vram_mb := float(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)) / (1024.0 * 1024.0)
	var style_lbl := "Leckerbissen" if _active_style == "leckerbissen" else "Weg C (Tiny Glade)"
	var has_living_climate := _has_living_climate()
	var time_cur_lbl := _format_time_label(_active_time)
	var time_lbl := "%s (Manuell)" % time_cur_lbl
	if _time_auto and not _auto_quit and not _test_zoom_transitions:
		var t_dur := float(AUTO_TIME_DURATIONS.get(_active_time, 70.0))
		var t_rem := maxf(0.0, t_dur - _time_cycle_elapsed)
		time_lbl = "Auto: %s (→ %s in %s)" % [time_cur_lbl, _format_time_label(_get_next_auto_time(_active_time)), _format_countdown(t_rem)]

	var non_living_name := "Mars" if _active_planet == "mars" else ("Europa" if _active_planet == "europa" else ("Titan" if _active_planet == "titan" else "Mond"))
	var season_lbl := "Deaktiviert (%s)" % non_living_name
	if has_living_climate:
		var s_cur_lbl := _format_season_label(_active_season)
		if _season_auto and not _auto_quit and not _test_zoom_transitions:
			var s_rem := maxf(0.0, AUTO_SEASON_DURATION - _season_cycle_elapsed)
			season_lbl = "Auto: %s (→ %s in %s)" % [s_cur_lbl, _format_season_label(_get_next_auto_season(_active_season)), _format_countdown(s_rem)]
		else:
			season_lbl = "%s (Manuell)" % s_cur_lbl

	var weather_lbl := "Deaktiviert (%s)" % non_living_name
	if has_living_climate:
		var w_cur_lbl := _format_weather_label(_active_weather)
		var aura_tag: String = _wegC.get_aura_status_summary() if (_wegC and _active_style == "tinyglade") else "AURA"
		if _weather_auto and not _auto_quit and not _test_zoom_transitions:
			var w_rem := maxf(0.0, AUTO_WEATHER_DURATION - _weather_cycle_elapsed)
			var pattern: Array = AUTO_WEATHER_PATTERNS.get(_active_season, ["clear"])
			var next_idx := (_weather_cycle_idx + 1) % maxi(pattern.size(), 1)
			var next_w := _get_auto_weather_for_season(_active_season, next_idx)
			weather_lbl = "%s · Auto: %s (→ %s in %s)" % [aura_tag, w_cur_lbl, _format_weather_label(next_w), _format_countdown(w_rem)]
		else:
			weather_lbl = "%s · %s (Manuell)" % [aura_tag, w_cur_lbl]

	var trans_lbl := _format_transition_status(surf_z, sys_z, gal_z)
	var universe_line: String = _galaxy_layer.get_hardware_telemetry_line() if _galaxy_layer else ""
	var history_line: String = _history.get_status_summary() if _history else "Undo: 0 · Redo: 0"
	var audio_line: String = _audio.get_status_label() if _audio else "AUS"
	_zoom_hud.update_dev_telemetry(
		layer_lbl, surf_z, sys_z, gal_z,
		fps, _smooth_dt_ms, draw_calls, vram_mb,
		style_lbl, time_lbl, trans_lbl,
		season_lbl, weather_lbl,
		universe_line, history_line, audio_line
	)


func _format_time_label(mode: String) -> String:
	match mode:
		"sunset": return "Abend"
		"night": return "Nacht"
		_: return "Tag"


func _format_season_label(mode: String) -> String:
	match mode:
		"spring": return "Frühling"
		"autumn": return "Herbst"
		"winter": return "Winter"
		_: return "Sommer"


func _format_weather_label(mode: String) -> String:
	match mode:
		"rain": return "Schauer"
		"snow": return "Schnee"
		"storm": return "Sturm"
		_: return "Klar"


func _format_countdown(seconds: float) -> String:
	var total := maxi(0, int(ceilf(seconds)))
	if total >= 60:
		return "%d:%02d" % [total / 60, total % 60]
	return "%ds" % total


func _get_next_auto_time(cur: String) -> String:
	var idx := AUTO_TIME_ORDER.find(cur)
	if idx < 0:
		return "sunset"
	return AUTO_TIME_ORDER[(idx + 1) % AUTO_TIME_ORDER.size()]


func _get_next_auto_season(cur: String) -> String:
	var idx := AUTO_SEASON_ORDER.find(cur)
	if idx < 0:
		return "summer"
	return AUTO_SEASON_ORDER[(idx + 1) % AUTO_SEASON_ORDER.size()]


func _get_auto_weather_for_season(season: String, idx: int) -> String:
	var pattern: Array = AUTO_WEATHER_PATTERNS.get(season, ["clear"])
	if pattern.is_empty():
		return "clear"
	return str(pattern[idx % pattern.size()])


func _step_auto_cycles(delta: float) -> void:
	if _auto_quit or _test_zoom_transitions or _active_layer != "surface":
		return
	var hud_dirty := false
	var audio_dirty := false

	if _time_auto:
		_time_cycle_elapsed += delta
		var dur := float(AUTO_TIME_DURATIONS.get(_active_time, 70.0))
		if _time_cycle_elapsed >= dur:
			_time_cycle_elapsed -= dur
			_active_time = _get_next_auto_time(_active_time)
			_apply_time_of_day(_active_time, false, true)
			hud_dirty = true
			audio_dirty = true

	var has_living_climate := _has_living_climate()
	if has_living_climate and _season_auto:
		_season_cycle_elapsed += delta
		if _season_cycle_elapsed >= AUTO_SEASON_DURATION:
			_season_cycle_elapsed -= AUTO_SEASON_DURATION
			_active_season = _get_next_auto_season(_active_season)
			_apply_season(_active_season, false, true)
			hud_dirty = true
			if _weather_auto:
				_weather_cycle_idx = 0
				_weather_cycle_elapsed = 0.0
				var season_weather := _get_auto_weather_for_season(_active_season, _weather_cycle_idx)
				if season_weather != _active_weather:
					_active_weather = season_weather
					_apply_weather(_active_weather, false)
					audio_dirty = true

	if has_living_climate and _weather_auto:
		_weather_cycle_elapsed += delta
		if _weather_cycle_elapsed >= AUTO_WEATHER_DURATION:
			_weather_cycle_elapsed -= AUTO_WEATHER_DURATION
			var pattern: Array = AUTO_WEATHER_PATTERNS.get(_active_season, ["clear"])
			_weather_cycle_idx = (_weather_cycle_idx + 1) % maxi(pattern.size(), 1)
			var next_w := _get_auto_weather_for_season(_active_season, _weather_cycle_idx)
			if next_w != _active_weather:
				_active_weather = next_w
				_apply_weather(_active_weather, false)
				hud_dirty = true
				audio_dirty = true

	if hud_dirty:
		_refresh_surface_hud()
	if audio_dirty:
		_sync_audio_context()


func _cycle_season() -> void:
	if not _has_living_climate():
		return
	var before_state := _capture_history_state() if not _is_applying_history else {}
	if _season_auto:
		_season_auto = false
		_active_season = "spring"
	else:
		match _active_season:
			"spring": _active_season = "summer"
			"summer": _active_season = "autumn"
			"autumn": _active_season = "winter"
			_:
				_season_auto = true
				_active_season = "spring"
				_season_cycle_elapsed = 0.0
	_apply_season(_active_season, false)
	if _active_layer == "surface":
		_refresh_surface_hud()
	if not before_state.is_empty():
		var lbl := ("Auto: %s" if _season_auto else "%s") % _format_season_label(_active_season)
		_record_history_action("Jahreszeit: %s" % lbl, before_state)


func _apply_season(mode: String, instant: bool, cinematic: bool = false) -> void:
	var eff_mode := "summer" if not _has_living_climate() else mode
	if not _has_living_climate():
		_active_season = "summer"
	if _wegC and _active_style == "tinyglade":
		_wegC.set_season(eff_mode, instant, cinematic)


func _cycle_weather() -> void:
	if not _has_living_climate():
		return
	var before_state := _capture_history_state() if not _is_applying_history else {}
	if _weather_auto:
		_weather_auto = false
		_active_weather = "clear"
	else:
		match _active_weather:
			"clear": _active_weather = "rain"
			"rain": _active_weather = "snow"
			"snow": _active_weather = "storm"
			_:
				_weather_auto = true
				_weather_cycle_idx = 0
				_weather_cycle_elapsed = 0.0
				_active_weather = _get_auto_weather_for_season(_active_season, 0)
	_apply_weather(_active_weather, false)
	if _active_layer == "surface":
		_refresh_surface_hud()
	_sync_audio_context()
	if not before_state.is_empty():
		var lbl := ("Auto: %s" if _weather_auto else "%s") % _format_weather_label(_active_weather)
		_record_history_action("Wetter: %s" % lbl, before_state)


func _apply_weather(mode: String, instant: bool) -> void:
	var eff_mode := "clear" if not _has_living_climate() else mode
	if not _has_living_climate():
		_active_weather = "clear"
	if _wegC and _active_style == "tinyglade":
		_wegC.set_weather(eff_mode, instant)


func _cycle_time_of_day() -> void:
	var before_state := _capture_history_state() if not _is_applying_history else {}
	if _time_auto:
		_time_auto = false
		_active_time = "day"
	else:
		match _active_time:
			"day":
				_active_time = "sunset"
			"sunset":
				_active_time = "night"
			_:
				_time_auto = true
				_active_time = "day"
				_time_cycle_elapsed = 0.0
	_apply_time_of_day(_active_time, false)
	if _active_layer == "surface":
		_refresh_surface_hud()
	_sync_audio_context()
	if not before_state.is_empty():
		var t_lbl := ("Auto: %s" if _time_auto else "%s") % _format_time_label(_active_time)
		_record_history_action("Tageszeit: %s" % t_lbl, before_state)


func _apply_time_of_day(mode: String, instant: bool, cinematic: bool = false) -> void:
	if _wegC and _active_style == "tinyglade":
		_wegC.set_time_of_day(mode, instant, cinematic)
	elif _style and _active_style == "leckerbissen":
		_style.set_time_of_day(mode)


func _apply_initial_hex_selection() -> void:
	if _select_hex_arg.is_empty() or _cam_hud == null:
		return
	var parts := _select_hex_arg.split(",")
	if parts.size() >= 2:
		var q := int(parts[0].strip_edges())
		var r := int(parts[1].strip_edges())
		_cam_hud.select_hex(q, r)


func _on_surface_preset_applied(preset_name: String) -> void:
	if _wegC and _active_style == "tinyglade":
		_wegC.update_dof_for_shot(preset_name)


func _apply_surface_style(
	style_key: String,
	is_exoplanet: bool,
	is_mars: bool = false,
	is_moon: bool = false,
	is_europa: bool = false,
	is_titan: bool = false
) -> void:
	var normalized := style_key.strip_edges().to_lower()
	if normalized == "leckerbissen" or normalized == "miniature-worlds-leckerbissen":
		normalized = "leckerbissen"
	else:
		normalized = "tinyglade"
	_active_style = normalized

	if _wegC:
		_wegC.detach(_surface_root, _cam_hud.cam if _cam_hud else null)
		_wegC = null
	if _style:
		_style.detach()
		_style = null

	# TAA + FXAA + FSR 1.0 are configured in project.godot; keep MSAA disabled in both styles for Release 60 FPS!
	get_viewport().msaa_3d = Viewport.MSAA_DISABLED

	if _active_style == "tinyglade":
		if _loader and not is_exoplanet and not is_mars and not is_moon and not is_europa and not is_titan:
			_loader.set_active_style_profile("tinyglade")
		if _terrain_water:
			_terrain_water.restore_leckerbissen_materials(_loader)
		if _props:
			_props.restore_leckerbissen_materials(_surface_root)

		_wegC = WegCStyleApplierScript.new()
		_wegC.on_thunder_strike = Callable(self, "_on_coastal_thunder_strike")
		_wegC.build_environment(_surface_root, _loader, is_exoplanet, is_mars, is_moon, is_europa, is_titan, _active_exo_profile)
		_wegC.apply_stylized_palette(_surface_root, _terrain_water, _props, is_exoplanet, is_mars, is_moon, is_europa, is_titan, _active_exo_profile)
		_wegC.spawn_atmospheric_magic(_surface_root, _loader)

		if _cam_hud:
			_cam_hud.hex_grid_enabled = false
			_cam_hud.hex_grid_current = 0.0
			if _terrain_water.terrain_mat:
				_terrain_water.terrain_mat.set_shader_parameter("hex_grid_alpha", 0.0)
			_wegC.attach_tilt_shift_dof(_cam_hud.cam)
			_wegC.update_dof_for_shot(_cam_hud.active_preset)
	else:
		if _loader:
			_loader.set_active_style_profile("leckerbissen")
		if _terrain_water:
			_terrain_water.restore_leckerbissen_materials(_loader)
		if _props:
			_props.restore_leckerbissen_materials(_surface_root)

		_style = StyleProfileApplierScript.new()
		_style.build_environment(_surface_root, _loader)
		_style.apply_profile_to_shaders(
			_loader,
			_terrain_water.terrain_mat,
			_terrain_water.ocean_mat,
			_props.foliage_materials,
			_props.wheat_material
		)

	if _cam_hud:
		_cam_hud.refresh_hud()
	_apply_season(_active_season, true)
	_apply_weather(_active_weather, true)
	_apply_time_of_day(_active_time, true)
	if _active_layer == "surface":
		_refresh_surface_hud()
	else:
		_set_surface_active(false)


func _refresh_surface_hud() -> void:
	if _zoom_hud == null:
		return
	var style_tag := "LECKERBISSEN" if _active_style == "leckerbissen" else "WEG C"
	var map_w: int = _loader.width if _loader else 24
	var map_h: int = _loader.height if _loader else 24
	var tile_count: int = map_w * map_h
	var title := "ERDE — %dx%d PLANETEN-OBERFLÄCHE (%s)" % [map_w, map_h, style_tag]
	if _active_planet == "realworld":
		title = "WELTKARTE — %dx%d ECHTE ERDKARTE (%s)" % [map_w, map_h, style_tag]
	elif _active_planet == "europa":
		title = "EUROPA — %dx%d EISMOND (%s)" % [map_w, map_h, style_tag]
	elif _active_planet == "titan":
		title = "TITAN — %dx%d GOLDENER SATURNMOND (%s)" % [map_w, map_h, style_tag]
	elif _active_planet == "kepler" and not _active_exo_profile.is_empty():
		var exo_disp := str(_active_exo_profile.get("display_name", "Kepler-442b")).to_upper()
		var exo_theme := str(_active_exo_profile.get("theme_label_de", "EXOPLANET"))
		title = "%s — %dx%d %s (%s)" % [exo_disp, map_w, map_h, exo_theme, style_tag]
	elif not _active_planet_display_name.is_empty():
		var kind_tag := "MOND-OBERFLÄCHE" if _active_planet_is_moon else "EXOPLANET"
		title = "%s — %dx%d %s (%s)" % [_active_planet_display_name.to_upper(), map_w, map_h, kind_tag, style_tag]
	elif _active_planet == "kepler":
		title = "KEPLER-442B — %dx%d EXOPLANET (%s)" % [map_w, map_h, style_tag]
	elif _active_planet == "mars":
		title = "MARS — %dx%d ROTER PLANET (%s)" % [map_w, map_h, style_tag]
	elif _active_planet == "moon":
		title = "MOND — %dx%d ERDTRABANT (%s)" % [map_w, map_h, style_tag]
	var grid_on: bool = bool(_cam_hud.hex_grid_enabled) if _cam_hud else false
	var show_time_auto := _time_auto and not _auto_quit and not _test_zoom_transitions
	var has_living_climate := _has_living_climate()
	var show_season_auto := has_living_climate and _season_auto and not _auto_quit and not _test_zoom_transitions
	var show_weather_auto := has_living_climate and _weather_auto and not _auto_quit and not _test_zoom_transitions
	_zoom_hud.set_layer_state(
		"surface", _active_planet, title, grid_on,
		_active_time, _active_season, _active_weather,
		show_time_auto, show_season_auto, show_weather_auto,
		_resource_medallions_enabled, _yield_overlay_enabled
	)

	if _cam_hud and not _cam_hud._selected_tile.is_empty():
		_on_surface_hex_selected(_cam_hud._selected_tile)
	else:
		var planet_name := _active_planet_display_name if not _active_planet_display_name.is_empty() else "Erde (Sol-System)"
		if _active_planet == "europa":
			planet_name = "Europa (Eismond · Jupiter · Sol)"
		elif _active_planet == "titan":
			planet_name = "Titan (Goldener Mond · Saturn · Sol)"
		elif _active_planet == "kepler" and not _active_exo_profile.is_empty():
			planet_name = "%s (%s)" % [str(_active_exo_profile.get("display_name", "Kepler-442b")), str(_active_exo_profile.get("theme_label_de", "Exoplanet"))]
		elif _active_planet_display_name.is_empty():
			if _active_planet == "kepler":
				planet_name = "Kepler-442b (Exoplanet)"
			elif _active_planet == "mars":
				planet_name = "Mars (Sol-System)"
			elif _active_planet == "moon":
				planet_name = "Mond (Erdtrabant · Sol)"
		var desc := "%d Miniatur-Welten (%dx%d Weg C). Klicke ein Hex für Biom-Details oder wechsle oben die Zoom-Ebene." % [tile_count, map_w, map_h]
		_zoom_hud.set_inspector(planet_name, desc, "Zurück ins Planetensystem")


func _refresh_system_hud() -> void:
	if _zoom_hud == null or _system_layer == null:
		return
	var sys: Dictionary = _system_layer.active_system
	var sys_name := str(sys.get("name", "SOL")).to_upper()
	var p_count := (sys.get("planets", []) as Array).size() if sys.get("planets", []) is Array else 0
	var title := "%s-SYSTEM — %d PLANETEN" % [sys_name, p_count]
	_zoom_hud.set_layer_state("system", _active_planet, title, bool(_system_layer.orbit_rings_enabled))
	_on_system_planet_selected(_system_layer.selected_planet)


func _refresh_galaxy_hud() -> void:
	if _zoom_hud == null or _galaxy_layer == null:
		return
	var star_cnt: int = _galaxy_layer.get_star_system_count()
	var wh_cnt: int = _galaxy_layer.get_wormhole_count()
	var tier := str(_galaxy_layer.hardware_profile.get("tier", "Standard")).to_upper()
	_zoom_hud.set_layer_state(
		"galaxy",
		_active_planet,
		"GALAXIE — %d STERNENSYSTEME · %d WURMLÖCHER (%s)" % [star_cnt, wh_cnt, tier],
		bool(_galaxy_layer.star_lanes_enabled)
	)
	_on_galaxy_system_selected(_galaxy_layer.selected_system)


func _on_surface_hex_selected(tile: Dictionary) -> void:
	if _zoom_hud == null or _active_layer != "surface" or _loader == null:
		return
	var hex_vec := Vector2i(int(tile.get("q", 0)), int(tile.get("r", 0)))
	if _resource_overlay:
		_resource_overlay.set_selected_hex(hex_vec.x, hex_vec.y)
	if _yield_overlay:
		_yield_overlay.set_selected_hex(hex_vec.x, hex_vec.y)
	if not _is_applying_history and (not _has_recorded_hex or hex_vec != _last_recorded_hex):
		var before_hex := _capture_history_state()
		before_hex["hex_selected"] = _has_recorded_hex
		before_hex["hex_q"] = _last_recorded_hex.x
		before_hex["hex_r"] = _last_recorded_hex.y
		_last_recorded_hex = hex_vec
		_has_recorded_hex = true
		_record_history_action("Hex (%d, %d)" % [hex_vec.x, hex_vec.y], before_hex)
	var planet_name := _active_planet_display_name if not _active_planet_display_name.is_empty() else "Erde"
	if _active_planet == "europa":
		planet_name = "Europa"
	elif _active_planet == "titan":
		planet_name = "Titan"
	elif _active_planet == "kepler" and not _active_exo_profile.is_empty():
		planet_name = str(_active_exo_profile.get("display_name", "Kepler-442b"))
	elif _active_planet_display_name.is_empty():
		if _active_planet == "kepler":
			planet_name = "Kepler-442b"
		elif _active_planet == "mars":
			planet_name = "Mars"
		elif _active_planet == "moon":
			planet_name = "Mond"
	var cx := float(tile.get("cx", 0.0))
	var cz := float(tile.get("cz", 0.0))
	var height_m: float = _loader.terrain_height(cx, cz)
	var elev_label: String = _loader.get_elevation_label(str(tile.get("elevation", "l1Lowland")))
	var yields: Dictionary = _loader.get_tile_yields(tile)
	_zoom_hud.set_hex_inspector(tile, planet_name, elev_label, height_m, yields, "Zurück ins Planetensystem")


func _on_system_planet_selected(planet: Dictionary) -> void:
	if _zoom_hud == null or _active_layer != "system":
		return
	if planet.is_empty():
		_zoom_hud.set_inspector("Planetensystem", "Klicke einen Planeten oder eine 3D-Ressource für Details.", "Zur Galaxie")
		return
	if bool(planet.get("isSpaceResource", false)):
		_zoom_hud.set_space_resource_inspector(planet)
		return
	var p_name := str(planet.get("name", "Planet"))
	var summary := str(planet.get("summaryDe", ""))
	var orbit_r := float(planet.get("orbitRadius", 0.0))
	var can_land := bool(planet.get("canLand", false))
	var is_moon := bool(planet.get("isMoon", false))
	var pid := str(planet.get("id", ""))
	var bp_meta: Dictionary = _galaxy_layer.get_surface_blueprint_for_body(pid) if _galaxy_layer else {}
	var map_sz := maxi(12, int(bp_meta.get("map_size", 12 if is_moon else 24)))
	var moon_line := ""
	var moons_raw: Variant = planet.get("moons", [])
	if moons_raw is Array and not (moons_raw as Array).is_empty():
		var m_names: PackedStringArray = PackedStringArray()
		for m_var in (moons_raw as Array):
			if m_var is Dictionary:
				m_names.append(str((m_var as Dictionary).get("name", "")))
		if not m_names.is_empty():
			moon_line = "\nMonde (landbar): %s" % ", ".join(m_names)
	var orbit_prefix := "Mond-Orbit" if is_moon else ("Orbit %.1f AE" % (orbit_r * 0.1))
	var size_tag := " · %dx%d Karte" % [map_sz, map_sz] if can_land else ""
	var body := "%s%s · %s%s" % [orbit_prefix, size_tag, summary, moon_line]
	var action_lbl := "Oberfläche betreten (%dx%d)" % [map_sz, map_sz] if can_land else ""
	_zoom_hud.set_inspector(p_name, body, action_lbl)


func _on_system_planet_land(planet: Dictionary) -> void:
	var before_state := _capture_history_state() if not _is_applying_history else {}
	var pid := str(planet.get("id", ""))
	var bp_meta: Dictionary = _galaxy_layer.get_surface_blueprint_for_body(pid) if _galaxy_layer else {}
	var surf_id := str(bp_meta.get("preset", planet.get("surfaceBlueprintId", "earth")))
	var target_planet := _normalize_planet_key(surf_id)
	var is_moon := bool(planet.get("isMoon", bp_meta.get("is_moon", false)))
	var map_sz := maxi(12, int(bp_meta.get("map_size", 12 if is_moon else 24)))
	var target_bp := _resolve_blueprint_path_for_world(target_planet, map_sz)

	var p_name := str(planet.get("name", ""))
	_active_planet_body_id = pid
	if pid == "sol-earth" or pid == "sol-mars" or pid == "sol-europa" or pid == "sol-titan":
		_active_planet_display_name = ""
		_active_planet_is_moon = (pid == "sol-europa" or pid == "sol-titan")
	elif pid == "kepler-442b":
		_active_planet_display_name = "Kepler-442b"
		_active_planet_is_moon = false
	else:
		_active_planet_display_name = p_name
		_active_planet_is_moon = is_moon
	_active_surface_system_id = _active_system_id

	if not _reload_surface_blueprint_atomic(target_planet, "tinyglade", target_bp):
		push_error("[CivitasFrameworkHost] Landing on '%s' aborted; surface reload failed." % target_planet)
		return
	var def_season := str(bp_meta.get("default_season", ""))
	if not def_season.is_empty():
		_active_season = def_season
		_apply_season(_active_season, true)
	_is_applying_history = true
	_switch_layer("surface")
	_is_applying_history = false
	if not before_state.is_empty():
		_record_history_action("Landung: %s (%dx%d)" % [p_name, map_sz, map_sz], before_state)


func _on_galaxy_system_selected(sys: Dictionary) -> void:
	if _zoom_hud == null or _active_layer != "galaxy":
		return
	if sys.is_empty():
		_zoom_hud.set_inspector("Galaxie", "Klicke ein Sternensystem, Wurmloch oder eine Weltraumressource.", "")
		return
	var s_name := str(sys.get("name", "System"))
	var spectral := str(sys.get("spectralKind", "yellowG"))
	var desc := str(sys.get("descriptionDe", ""))
	var p_count := (sys.get("planets", []) as Array).size() if sys.get("planets", []) is Array else 0
	if spectral == "wormhole":
		_zoom_hud.set_inspector("WURMLOCH — Tiefraum-Anomalie", desc, "")
	else:
		_zoom_hud.set_inspector("%s (%d Planeten)" % [s_name, p_count], desc, "System öffnen")


func _on_galaxy_resource_selected(res: Dictionary) -> void:
	if _zoom_hud == null or _active_layer != "galaxy" or res.is_empty():
		return
	var r_name := str(res.get("nameDe", "Weltraumressource"))
	var r_cat := str(res.get("categoryDe", "Tiefraum-Ressource"))
	var strat := int(res.get("strategicYield", 0))
	var sci := int(res.get("researchYield", 0))
	var eng := int(res.get("energyYield", 0))
	var yields: Array[String] = []
	if strat > 0:
		yields.append("+%d Strategie" % strat)
	if sci > 0:
		yields.append("+%d Forschung" % sci)
	if eng > 0:
		yields.append("+%d Energie" % eng)
	var yield_str := " · ".join(yields)
	var desc := "%s (%s)\n%s" % [r_cat, yield_str, str(res.get("descriptionDe", ""))]
	_zoom_hud.set_inspector("◆ %s" % r_name, desc, "")


func _on_galaxy_system_open(sys: Dictionary) -> void:
	if sys.is_empty() or str(sys.get("spectralKind", "")) == "wormhole":
		return
	_active_system_id = str(sys.get("id", "sol"))
	_switch_layer("system")


func _on_inspector_action() -> void:
	match _active_layer:
		"surface":
			_switch_layer("system")
		"system":
			if _system_layer and bool(_system_layer.selected_planet.get("canLand", false)):
				_on_system_planet_land(_system_layer.selected_planet)
		"galaxy":
			if _galaxy_layer and not _galaxy_layer.selected_system.is_empty():
				_on_galaxy_system_open(_galaxy_layer.selected_system)


func _build_transition_overlay() -> void:
	_transition_canvas = CanvasLayer.new()
	_transition_canvas.name = "ZoomTransitionVeilLayer"
	_transition_canvas.layer = 20
	add_child(_transition_canvas)

	_transition_veil = ColorRect.new()
	_transition_veil.name = "ZoomTransitionVeil"
	_transition_veil.set_anchors_preset(Control.PRESET_FULL_RECT)
	_transition_veil.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_transition_veil.color = Color(0.76, 0.89, 0.99, 1.0)
	var dive_mat := ShaderMaterial.new()
	dive_mat.shader = load("res://shaders/atmospheric_dive_veil.gdshader")
	dive_mat.set_shader_parameter("progress", 0.0)
	dive_mat.set_shader_parameter("parting", 0.0)
	_transition_veil.material = dive_mat
	_transition_veil.visible = false
	_transition_canvas.add_child(_transition_veil)


func _atmosphere_dive_tint(planet_key: String) -> Color:
	match _normalize_planet_key(planet_key):
		"mars":   return Color(0.88, 0.56, 0.42, 1.0)
		"moon":   return Color(0.76, 0.82, 0.90, 1.0)
		"europa": return Color(0.66, 0.92, 0.99, 1.0)
		"titan":  return Color(0.95, 0.78, 0.44, 1.0)
		"kepler": return Color(0.56, 0.90, 0.92, 1.0)
		_:        return Color(0.76, 0.89, 0.99, 1.0)


func _set_transition_veil_state(progress_val: float, parting_val: float) -> void:
	if not is_instance_valid(_transition_veil):
		return
	var mat := _transition_veil.material as ShaderMaterial
	if mat:
		mat.set_shader_parameter("progress", clampf(progress_val, 0.0, 1.0))
		mat.set_shader_parameter("parting", clampf(parting_val, 0.0, 1.0))
		mat.set_shader_parameter("tint_color", _transition_tint)
	else:
		_transition_veil.color = Color(_transition_tint.r, _transition_tint.g, _transition_tint.b, clampf(progress_val, 0.0, 0.95))


func _set_layers_transition_locked(locked: bool) -> void:
	if _cam_hud:
		_cam_hud.set_zoom_transition_locked(locked)
	if _system_layer:
		_system_layer.set_zoom_transition_locked(locked)
	if _galaxy_layer:
		_galaxy_layer.set_zoom_transition_locked(locked)


func _cancel_transition_state() -> void:
	_transition_active = false
	_transition_phase = 0
	_transition_elapsed = 0.0
	_transition_cooldown = 0.0
	_transition_target_layer = ""
	_transition_target_planet = ""
	_transition_target_planet_body = {}
	_transition_target_system = {}
	_transition_label = ""
	if is_instance_valid(_transition_veil):
		_set_transition_veil_state(0.0, 0.0)
		_transition_veil.visible = false
	_set_layers_transition_locked(false)


func _begin_scroll_transition(
	target_layer: String,
	landing_dist: float,
	target_planet: String,
	target_system: Dictionary,
	tint: Color,
	label: String
) -> void:
	if _transition_active or _transition_cooldown > 0.0:
		return
	_transition_active = true
	_transition_phase = 1
	_transition_elapsed = 0.0
	_transition_target_layer = target_layer
	_transition_landing_dist = landing_dist
	_transition_target_planet = target_planet
	_transition_target_system = target_system
	_transition_tint = tint
	_transition_label = label
	_set_layers_transition_locked(true)
	# Give continuous dive/ascent camera momentum BEFORE the cloud-break swap!
	if target_layer == "surface" and _galaxy_layer:
		var dive_id := str(_transition_target_planet_body.get("id", target_planet))
		if _system_layer and not dive_id.is_empty():
			var p_pos: Vector3 = _system_layer.get_planet_global_pos(dive_id)
			_galaxy_layer._target_focus = Vector3(p_pos.x, 0.0, p_pos.z)
		_galaxy_layer._target_dist = maxf(0.85, _galaxy_layer._current_dist * 0.42)
	elif target_layer == "system" and _cam_hud:
		_cam_hud._target_dist = _cam_hud._current_dist * 1.18
	if is_instance_valid(_transition_veil):
		_set_transition_veil_state(0.0, 0.0)
		_transition_veil.visible = true


func _update_transition(delta: float) -> void:
	var step := minf(delta, 0.05)
	if _transition_active:
		var half := TRANSITION_DURATION * 0.5
		_transition_elapsed += step
		if _transition_phase == 1:
			var t := clampf(_transition_elapsed / maxf(half, 0.001), 0.0, 1.0)
			var p_val := smoothstep(0.0, 1.0, t)
			_set_transition_veil_state(p_val, 0.0)
			if _transition_elapsed >= half:
				_execute_transition_swap()
				_transition_phase = 2
				_transition_elapsed = 0.0
		elif _transition_phase == 2:
			var t := clampf(_transition_elapsed / maxf(half, 0.001), 0.0, 1.0)
			var p_val := 1.0 - smoothstep(0.0, 1.0, t)
			_set_transition_veil_state(p_val, 1.0)
			if _transition_elapsed >= half:
				_transition_active = false
				_transition_phase = 0
				_transition_elapsed = 0.0
				_transition_cooldown = TRANSITION_COOLDOWN
				if is_instance_valid(_transition_veil):
					_set_transition_veil_state(0.0, 0.0)
					_transition_veil.visible = false
	elif _transition_cooldown > 0.0:
		_transition_cooldown = maxf(0.0, _transition_cooldown - step)
		if _transition_cooldown <= 0.0:
			_transition_label = ""
			_set_layers_transition_locked(false)


func _execute_transition_swap() -> void:
	match _transition_target_layer:
		"surface":
			if not _transition_target_planet_body.is_empty():
				var pid := str(_transition_target_planet_body.get("id", ""))
				var bp_meta: Dictionary = _galaxy_layer.get_surface_blueprint_for_body(pid) if _galaxy_layer else {}
				var preset := _normalize_planet_key(str(bp_meta.get("preset", _transition_target_planet)))
				var is_moon := bool(_transition_target_planet_body.get("isMoon", bp_meta.get("is_moon", false)))
				var map_sz := maxi(12, int(bp_meta.get("map_size", 12 if is_moon else 24)))
				var target_bp := _resolve_blueprint_path_for_world(preset, map_sz)
				_active_planet_body_id = pid
				if pid == "sol-earth" or pid == "sol-mars" or pid == "sol-europa" or pid == "sol-titan":
					_active_planet_display_name = ""
					_active_planet_is_moon = (pid == "sol-europa" or pid == "sol-titan")
				elif pid == "kepler-442b":
					_active_planet_display_name = "Kepler-442b"
					_active_planet_is_moon = false
				else:
					_active_planet_display_name = str(_transition_target_planet_body.get("name", ""))
					_active_planet_is_moon = is_moon
				_active_surface_system_id = _active_system_id
				if not _reload_surface_blueprint_atomic(preset, "tinyglade", target_bp):
					push_error("[CivitasFrameworkHost] Scroll transition surface reload failed for '%s'." % preset)
			elif not _transition_target_planet.is_empty() and _transition_target_planet != _active_planet:
				if not _reload_surface_blueprint_atomic(_transition_target_planet, "tinyglade"):
					push_error("[CivitasFrameworkHost] Scroll transition surface reload failed for '%s'." % _transition_target_planet)
			_switch_layer("surface", true)
			if _cam_hud and _transition_landing_dist > 0.0:
				# Emerge through the sunlit cloud-break gliding smoothly downward onto the continent!
				var high_entry := minf(_cam_hud._max_dist - 4.0, _transition_landing_dist * 1.15)
				_cam_hud.set_zoom_distance(high_entry, true)
				_cam_hud._target_dist = _transition_landing_dist
		"system":
			if not _transition_target_system.is_empty():
				_active_system_id = str(_transition_target_system.get("id", "sol"))
			_switch_layer("system", true)
			if _galaxy_layer:
				var land_d := _transition_landing_dist if _transition_landing_dist > 0.0 else GalaxyMapLayerScript.LANDING_FROM_SURFACE_DIST
				var close_emerge := maxf(3.2, land_d * 0.62)
				if not _transition_target_planet.is_empty():
					# Emerge over the planet you just left, then glide smoothly into the centered hero solar-system vista!
					_galaxy_layer.focus_on_embedded_planet(_active_system_id, _transition_target_planet, close_emerge)
					var sys_d: Dictionary = _galaxy_layer.get_system(_active_system_id)
					if not sys_d.is_empty():
						var sx := clampf(float(sys_d.get("galaxyX", 0.0)), -_galaxy_layer._pan_limit_x, _galaxy_layer._pan_limit_x)
						var sz := clampf(float(sys_d.get("galaxyZ", 0.0)), -_galaxy_layer._pan_limit_z, _galaxy_layer._pan_limit_z)
						_galaxy_layer._target_focus = Vector3(sx, 0.0, sz)
					_galaxy_layer._target_dist = land_d
					_galaxy_layer._target_pitch = 0.58
				else:
					_galaxy_layer.glide_to_system(_active_system_id, true)
					_galaxy_layer.set_zoom_distance(close_emerge, true)
					_galaxy_layer._target_dist = land_d
		"galaxy":
			_switch_layer("galaxy", true)
			if _galaxy_layer:
				_galaxy_layer.glide_to_galaxy(true)


func _on_surface_zoom_exit_up() -> void:
	var target_sys_id := _active_surface_system_id if not _active_surface_system_id.is_empty() else ("kepler" if _active_planet == "kepler" else "sol")
	var sys: Dictionary = _galaxy_layer.get_system(target_sys_id) if _galaxy_layer else {}
	if sys.is_empty() and _galaxy_layer:
		sys = _galaxy_layer.get_system("sol")
	_begin_scroll_transition(
		"system",
		GalaxyMapLayerScript.LANDING_FROM_SURFACE_DIST,
		_active_planet,
		sys,
		_atmosphere_dive_tint(_active_planet),
		"Oberfläche ↑ Planetensystem"
	)


func _on_system_zoom_enter_down(selected_planet: Dictionary) -> void:
	var target_planet := _active_planet
	var target_body: Dictionary = {}
	if not selected_planet.is_empty() and bool(selected_planet.get("canLand", false)):
		target_body = selected_planet
		var pid_z := str(selected_planet.get("id", ""))
		var bp_z: Dictionary = _galaxy_layer.get_surface_blueprint_for_body(pid_z) if _galaxy_layer else {}
		var fallback_p := "moon" if bool(selected_planet.get("isMoon", false)) else "kepler"
		var surf_id := str(bp_z.get("preset", selected_planet.get("surfaceBlueprintId", fallback_p)))
		if surf_id.is_empty():
			surf_id = fallback_p
		target_planet = _normalize_planet_key(surf_id)
	elif _system_layer and _system_layer.active_system.get("planets", []) is Array:
		for p_var in (_system_layer.active_system.get("planets", []) as Array):
			if p_var is Dictionary and bool((p_var as Dictionary).get("canLand", false)):
				target_body = p_var as Dictionary
				var pid_z2 := str(target_body.get("id", ""))
				var bp_z2: Dictionary = _galaxy_layer.get_surface_blueprint_for_body(pid_z2) if _galaxy_layer else {}
				var surf_id := str(bp_z2.get("preset", target_body.get("surfaceBlueprintId", "kepler")))
				target_planet = _normalize_planet_key(surf_id)
				break
	_transition_target_planet_body = target_body
	var landing_dist: float = _cam_hud.get_landing_from_system_dist() if _cam_hud else 155.0
	_begin_scroll_transition(
		"surface",
		landing_dist,
		target_planet,
		{},
		_atmosphere_dive_tint(target_planet),
		"Planetensystem ↓ Oberfläche"
	)


func _on_system_zoom_exit_up() -> void:
	if _galaxy_layer and not _active_system_id.is_empty():
		_galaxy_layer.select_system(_active_system_id)
	_begin_scroll_transition(
		"galaxy",
		GalaxyMapLayerScript.LANDING_FROM_SYSTEM_DIST,
		"",
		{},
		Color(0.02, 0.03, 0.08, 0.0),
		"Planetensystem ↑ Galaxie"
	)


func _on_galaxy_zoom_enter_down(selected_sys: Dictionary) -> void:
	var target_sys := selected_sys
	if target_sys.is_empty() or str(target_sys.get("spectralKind", "")) == "wormhole":
		target_sys = _galaxy_layer.get_system(_active_system_id) if _galaxy_layer else {}
	if target_sys.is_empty() and _galaxy_layer:
		target_sys = _galaxy_layer.get_system("sol")
	_begin_scroll_transition(
		"system",
		PlanetarySystemLayerScript.LANDING_FROM_GALAXY_DIST,
		"",
		target_sys,
		Color(0.02, 0.04, 0.10, 0.0),
		"Galaxie ↓ Planetensystem"
	)


func _format_transition_status(surf_z: Dictionary, sys_z: Dictionary, gal_z: Dictionary) -> String:
	if _transition_active:
		var half := TRANSITION_DURATION * 0.5
		var progress := (_transition_elapsed / maxf(half, 0.001)) * 50.0
		if _transition_phase == 2:
			progress += 50.0
		return "Blende %s (%.0f%%)" % [_transition_label, clampf(progress, 0.0, 100.0)]
	if _transition_cooldown > 0.0:
		return "Hysterese-Cooldown (%.2f s)" % _transition_cooldown
	match _active_layer:
		"surface":
			var th := float(surf_z.get("exit_up_threshold", 196.0))
			if bool(surf_z.get("pending_exit_up", false)):
				return "Schwelle ↑ System (%.1f / %.1f m)" % [float(surf_z.get("dist", 0.0)), th]
			return "Bereit (↑ System ab %.0f m)" % th
		"system":
			var down_th := float(sys_z.get("enter_down_threshold", 16.5))
			var up_th := float(sys_z.get("exit_up_threshold", 104.0))
			if bool(sys_z.get("pending_enter_down", false)):
				return "Schwelle ↓ Oberfläche (%.1f / %.1f)" % [float(sys_z.get("dist", 0.0)), down_th]
			if bool(sys_z.get("pending_exit_up", false)):
				return "Schwelle ↑ Galaxie (%.1f / %.1f)" % [float(sys_z.get("dist", 0.0)), up_th]
			return "Bereit (↓ %.1f · ↑ %.0f)" % [down_th, up_th]
		_:
			var down_th := float(gal_z.get("enter_down_threshold", 22.0))
			if bool(gal_z.get("pending_enter_down", false)):
				return "Schwelle ↓ System (%.1f / %.1f)" % [float(gal_z.get("dist", 0.0)), down_th]
			return "Bereit (↓ System ab %.0f)" % down_th


func _emit_wheel_scroll(wheel_button: MouseButton) -> void:
	var mb := InputEventMouseButton.new()
	mb.button_index = wheel_button
	mb.pressed = true
	mb.position = get_viewport().get_visible_rect().size * 0.5
	_unhandled_input(mb)


func _step_zoom_transitions_self_test(delta: float) -> void:
	_zoom_test_elapsed += delta
	if _zoom_test_elapsed > 18.0:
		push_error("[Civitas114] Zoom transition self-test TIMEOUT at stage=%d phase=%d layer=%s" % [
			_zoom_test_stage, _zoom_test_phase, _active_layer
		])
		get_tree().quit(1)
		return

	# Phase 0: scroll toward threshold until transition starts
	# Phase 1: wait for transition + cooldown to complete (testing cooldown guard once)
	# Phase 2: settle for 6 frames and verify landing distance & zero bounce-back
	match _zoom_test_stage:
		0:
			# 1. surface zoom-out -> system
			if _zoom_test_phase == 0:
				if _transition_active:
					_zoom_test_phase = 1
					return
				if _active_layer != "surface":
					push_error("[Civitas114] Self-test stage 0 expected layer 'surface', got '%s'" % _active_layer)
					get_tree().quit(1)
					return
				_emit_wheel_scroll(MOUSE_BUTTON_WHEEL_DOWN)
				if _transition_active:
					_zoom_test_phase = 1
			elif _zoom_test_phase == 1:
				if not _transition_active and _transition_cooldown > 0.05 and not _zoom_test_cooldown_checked:
					# Exercise cooldown guard: reverse wheel flick during cooldown must NOT bounce back!
					_emit_wheel_scroll(MOUSE_BUTTON_WHEEL_UP)
					_zoom_test_cooldown_checked = true
				if not _transition_active and _transition_cooldown <= 0.0:
					_zoom_test_phase = 2
					_zoom_test_settle_frames = 0
			elif _zoom_test_phase == 2:
				_zoom_test_settle_frames += 1
				if _zoom_test_settle_frames >= 6:
					var dist: float = float(_galaxy_layer._current_dist)
					var ok: bool = (_active_layer == "system") \
						and (dist >= GalaxyMapLayerScript.COMFORTABLE_MIN_DIST) \
						and (dist > GalaxyMapLayerScript.ENTER_SURFACE_THRESHOLD + 0.5) \
						and (dist <= GalaxyMapLayerScript.SYSTEM_HUD_THRESHOLD)
					if not ok:
						push_error("[Civitas114] Stage 1 FAILED (surface->unified system): layer=%s dist=%.2f" % [_active_layer, dist])
						get_tree().quit(1)
						return
					print("[Civitas114] [PASS 1/4] surface -> unified space (system) | landing_dist=%.2f (hysteresis > %.2f, cooldown guard verified)" % [
						dist, GalaxyMapLayerScript.ENTER_SURFACE_THRESHOLD
					])
					_zoom_test_stage = 1
					_zoom_test_phase = 0
		1:
			# 2. continuous scroll out inside unified space: system -> galaxy (ZERO fade cut!)
			if _zoom_test_phase == 0:
				_emit_wheel_scroll(MOUSE_BUTTON_WHEEL_DOWN)
				if _active_layer == "galaxy" and _galaxy_layer._current_dist >= 30.0:
					_zoom_test_phase = 2
					_zoom_test_settle_frames = 0
			elif _zoom_test_phase == 2:
				_zoom_test_settle_frames += 1
				if _zoom_test_settle_frames >= 4:
					var dist: float = float(_galaxy_layer._current_dist)
					if _active_layer != "galaxy" or _transition_active:
						push_error("[Civitas114] Stage 2 FAILED (continuous system->galaxy): layer=%s dist=%.2f trans=%s" % [_active_layer, dist, str(_transition_active)])
						get_tree().quit(1)
						return
					print("[Civitas114] [PASS 2/4] continuous system -> galaxy | dist=%.1f (ZERO cut, seamless unified space!)" % dist)
					_zoom_test_stage = 2
					_zoom_test_phase = 0
		2:
			# 3. continuous scroll in inside unified space: galaxy -> system (ZERO fade cut!)
			if _zoom_test_phase == 0:
				_emit_wheel_scroll(MOUSE_BUTTON_WHEEL_UP)
				if _active_layer == "system" and _galaxy_layer._current_dist <= 8.0:
					_zoom_test_phase = 2
					_zoom_test_settle_frames = 0
			elif _zoom_test_phase == 2:
				_zoom_test_settle_frames += 1
				if _zoom_test_settle_frames >= 4:
					var dist: float = float(_galaxy_layer._current_dist)
					if _active_layer != "system" or _transition_active:
						push_error("[Civitas114] Stage 3 FAILED (continuous galaxy->system): layer=%s dist=%.2f" % [_active_layer, dist])
						get_tree().quit(1)
						return
					print("[Civitas114] [PASS 3/4] continuous galaxy -> system | dist=%.2f (ZERO cut, embedded system active!)" % dist)
					_zoom_test_stage = 3
					_zoom_test_phase = 0
		3:
			# 4. system zoom-in -> surface
			if _zoom_test_phase == 0:
				_emit_wheel_scroll(MOUSE_BUTTON_WHEEL_UP)
				if _transition_active:
					_zoom_test_phase = 1
			elif _zoom_test_phase == 1:
				if not _transition_active and _transition_cooldown <= 0.0:
					_zoom_test_phase = 2
					_zoom_test_settle_frames = 0
			elif _zoom_test_phase == 2:
				_zoom_test_settle_frames += 1
				if _zoom_test_settle_frames >= 6:
					var dist: float = float(_cam_hud._current_dist)
					var min_d: float = float(_cam_hud._min_dist)
					var max_d: float = float(_cam_hud._max_dist)
					var exit_th: float = float(_cam_hud._exit_up_threshold)
					var ok: bool = (_active_layer == "surface") \
						and (dist >= min_d) \
						and (dist <= max_d) \
						and (dist < exit_th - 20.0)
					if not ok:
						push_error("[Civitas114] Stage 4 FAILED (system->surface): layer=%s dist=%.2f" % [_active_layer, dist])
						get_tree().quit(1)
						return
					print("[Civitas114] [PASS 4/4] system -> surface | landing_dist=%.1f m (hysteresis < %.1f m)" % [
						dist, exit_th
					])
					if not _verify_zoom_to_mouse_all_layers():
						get_tree().quit(1)
						return
					print("[Civitas114] ALL 4 ZOOM TRANSITION STAGES + 3-LAYER ZOOM-TO-MOUSE PASSED (0 bounce-backs, %.2f s elapsed)." % _zoom_test_elapsed)
					get_tree().quit(0)


func _verify_zoom_to_mouse_all_layers() -> bool:
	var vp_size := get_viewport().get_visible_rect().size
	var cursor := Vector2(vp_size.x * 0.74, vp_size.y * 0.34)
	var checks := [
		{"layer": "surface", "plane_y": 0.35},
		{"layer": "system", "plane_y": 0.0},
		{"layer": "galaxy", "plane_y": 0.0},
	]
	for chk in checks:
		var lname: String = chk["layer"]
		var plane_y: float = chk["plane_y"]
		_switch_layer(lname)
		var layer_cam: Camera3D = null
		var focus_before := Vector3.ZERO
		match lname:
			"surface":
				_cam_hud.apply_preset("hero", true)
				layer_cam = _cam_hud.cam
				focus_before = _cam_hud._current_focus
			"system":
				_galaxy_layer.glide_to_system("sol", true)
				layer_cam = _galaxy_layer.cam
				focus_before = _galaxy_layer._current_focus
			"galaxy":
				_galaxy_layer.glide_to_galaxy(true)
				layer_cam = _galaxy_layer.cam
				focus_before = _galaxy_layer._current_focus
		var origin := layer_cam.project_ray_origin(cursor)
		var dir := layer_cam.project_ray_normal(cursor)
		var t_hit := (plane_y - origin.y) / dir.y
		var anchor_world := origin + dir * t_hit
		for _i in range(4):
			var mb := InputEventMouseButton.new()
			mb.button_index = MOUSE_BUTTON_WHEEL_UP
			mb.pressed = true
			mb.position = cursor
			_unhandled_input(mb)
		for _f in range(30):
			match lname:
				"surface": _cam_hud.update(0.016)
				"system", "galaxy": _galaxy_layer.update(0.016)
		var focus_after := Vector3.ZERO
		match lname:
			"surface": focus_after = _cam_hud._current_focus
			"system", "galaxy": focus_after = _galaxy_layer._current_focus
		var after_screen := layer_cam.unproject_position(anchor_world)
		var px_err := after_screen.distance_to(cursor)
		var focus_shift := focus_after.distance_to(focus_before)
		var min_shift := 0.25 if lname == "system" else 1.0
		if focus_shift < min_shift or px_err > 1.5:
			push_error("[Civitas114] Zoom-to-Mouse FAILED on '%s': focus_shift=%.2f px_err=%.2f" % [lname, focus_shift, px_err])
			return false
		print("[Civitas114] [PASS Zoom-to-Mouse] %-7s | focus_shift=%.2f m | cursor_lock_err=%.3f px" % [lname, focus_shift, px_err])
	# Verify cursor-targeted system selection in Galaxy & lift-off focus alignment
	var kepler_sys: Dictionary = _galaxy_layer.get_system("kepler")
	if not kepler_sys.is_empty():
		var kpos := Vector3(float(kepler_sys.get("galaxyX", 0.0)), 0.0, float(kepler_sys.get("galaxyZ", 0.0)))
		var picked_sys: Dictionary = _galaxy_layer.find_closest_system_to_world(kpos)
		if str(picked_sys.get("id", "")) != "kepler":
			push_error("[Civitas114] Cursor-targeted Galaxy lookup FAILED: expected 'kepler', got '%s'" % str(picked_sys.get("id", "")))
			return false
		_galaxy_layer.focus_on_system("kepler", true)
		var exp_focus := Vector3(clampf(kpos.x, -_galaxy_layer._pan_limit_x, _galaxy_layer._pan_limit_x), 0.0, clampf(kpos.z, -_galaxy_layer._pan_limit_z, _galaxy_layer._pan_limit_z))
		if _galaxy_layer._current_focus.distance_to(exp_focus) > 0.05:
			push_error("[Civitas114] Galaxy lift-off focus_on_system('kepler') FAILED.")
			return false
		print("[Civitas114] [PASS Cursor-Target] galaxy->kepler & lift-off focus aligned.")
	_system_layer.load_system(_galaxy_layer.get_system("sol"))
	_system_layer.focus_on_planet("earth", true)
	var picked_planet: Dictionary = _system_layer.find_closest_planet_to_world(_system_layer._current_focus, true)
	if str(picked_planet.get("surfaceBlueprintId", "")) != "earth":
		push_error("[Civitas114] Cursor-targeted System lookup FAILED: expected 'earth', got '%s'" % str(picked_planet.get("surfaceBlueprintId", "")))
		return false
	_system_layer.focus_on_planet("mars", true)
	var picked_mars: Dictionary = _system_layer.find_closest_planet_to_world(_system_layer._current_focus, true)
	if str(picked_mars.get("surfaceBlueprintId", "")) != "mars":
		push_error("[Civitas114] Cursor-targeted System lookup FAILED: expected 'mars', got '%s'" % str(picked_mars.get("surfaceBlueprintId", "")))
		return false
	print("[Civitas114] [PASS Cursor-Target] system->earth & system->mars & lift-off focus aligned.")

	# Verify Undo/Redo (Strg+Z / Strg+Y) round-trip cleanly with 0 leaks
	_switch_layer("surface")
	var orig_time := _active_time
	var orig_weather := _active_weather
	_cycle_time_of_day()
	_cycle_weather()
	if _active_time == orig_time or _active_weather == orig_weather:
		push_error("[Civitas114] Undo/Redo pre-check failed: state did not advance.")
		return false
	_perform_undo()
	_perform_undo()
	if _active_time != orig_time or _active_weather != orig_weather:
		push_error("[Civitas114] Undo FAILED: expected time=%s weather=%s, got time=%s weather=%s" % [
			orig_time, orig_weather, _active_time, _active_weather
		])
		return false
	_perform_redo()
	if _active_time == orig_time:
		push_error("[Civitas114] Redo FAILED: expected time to advance again.")
		return false
	_perform_undo()
	print("[Civitas114] [PASS Undo/Redo] Strg+Z / Strg+Y round-trip verified | %s" % _galaxy_layer.get_hardware_telemetry_line())
	return true


func _parse_args() -> bool:
	var user_args := OS.get_cmdline_user_args()
	var idx := 0
	while idx < user_args.size():
		var arg := user_args[idx]
		if arg.begins_with("--capture-dir="):
			_capture_dir = arg.substr("--capture-dir=".length()).strip_edges()
		elif arg.begins_with("--capture-file="):
			_capture_file = arg.substr("--capture-file=".length()).strip_edges()
		elif arg.begins_with("--capture-out="):
			var full_out := arg.substr("--capture-out=".length()).strip_edges()
			_capture_dir = full_out.get_base_dir()
			_capture_file = full_out.get_file()
		elif arg == "--capture-out" and idx + 1 < user_args.size():
			idx += 1
			var full_out := user_args[idx].strip_edges()
			_capture_dir = full_out.get_base_dir()
			_capture_file = full_out.get_file()
		elif arg.begins_with("--telemetry-out="):
			_telemetry_out = arg.substr("--telemetry-out=".length()).strip_edges()
		elif arg == "--telemetry-out" and idx + 1 < user_args.size():
			idx += 1
			_telemetry_out = user_args[idx].strip_edges()
		elif arg.begins_with("--layer="):
			_active_layer = arg.substr("--layer=".length()).strip_edges().to_lower()
		elif arg.begins_with("--planet="):
			_active_planet = arg.substr("--planet=".length()).strip_edges().to_lower()
		elif arg == "--planet" and idx + 1 < user_args.size():
			idx += 1
			_active_planet = user_args[idx].strip_edges().to_lower()
		elif arg.begins_with("--system="):
			_active_system_id = arg.substr("--system=".length()).strip_edges().to_lower()
		elif arg.begins_with("--style="):
			_active_style = arg.substr("--style=".length()).strip_edges().to_lower()
		elif arg.begins_with("--time="):
			_active_time = arg.substr("--time=".length()).strip_edges().to_lower()
			_cli_time_set = true
			_time_auto = false
		elif arg.begins_with("--season="):
			_active_season = arg.substr("--season=".length()).strip_edges().to_lower()
			_cli_season_set = true
			_season_auto = false
		elif arg.begins_with("--weather="):
			_active_weather = arg.substr("--weather=".length()).strip_edges().to_lower()
			_cli_weather_set = true
			_weather_auto = false
		elif arg.begins_with("--preset="):
			_active_preset_arg = arg.substr("--preset=".length()).strip_edges().to_lower()
		elif arg.begins_with("--select-hex="):
			_select_hex_arg = arg.substr("--select-hex=".length()).strip_edges()
		elif arg.begins_with("--resources=") or arg.begins_with("--medallions="):
			var eq_idx := arg.find("=")
			var r_val := arg.substr(eq_idx + 1).strip_edges().to_lower()
			_resource_medallions_enabled = not (r_val == "off" or r_val == "false" or r_val == "0" or r_val == "aus")
		elif arg.begins_with("--yields="):
			var y_val := arg.substr("--yields=".length()).strip_edges().to_lower()
			_yield_overlay_enabled = (y_val == "on" or y_val == "true" or y_val == "1" or y_val == "an")
		elif arg == "--pause-menu":
			_show_pause_menu_arg = true
		elif arg == "--dev-panel":
			_show_dev_panel_arg = true
		elif arg.begins_with("--blueprint="):
			_blueprint_path = arg.substr("--blueprint=".length()).strip_edges()
		elif arg.begins_with("--test-invalid-reload="):
			_test_invalid_reload_path = arg.substr("--test-invalid-reload=".length()).strip_edges()
		elif arg == "--test-zoom-transitions":
			_test_zoom_transitions = true
		elif arg == "--auto-quit":
			_auto_quit = true
		idx += 1

	var raw_planet_arg := _active_planet
	_active_planet = _normalize_planet_key(raw_planet_arg)
	if _active_planet == "kepler":
		_active_planet_body_id = "kepler-442b" if (raw_planet_arg == "kepler" or raw_planet_arg == "kepler-442b") else raw_planet_arg
		if raw_planet_arg != "kepler" and raw_planet_arg != "kepler-442b":
			var parts := raw_planet_arg.split("-")
			var nice := parts[0].capitalize()
			if parts.size() >= 2:
				var num := int(parts[1])
				var romans := ["", "I", "II", "III", "IV", "V", "VI"]
				nice += " " + (romans[num] if (num >= 1 and num < romans.size()) else parts[1].to_upper())
			_active_planet_display_name = nice
		else:
			_active_planet_display_name = "Kepler-442b"
	if _active_layer != "system" and _active_layer != "galaxy":
		_active_layer = "surface"

	if _auto_quit or _test_zoom_transitions:
		_time_auto = false
		_season_auto = false
		_weather_auto = false

	if not _has_living_climate():
		_active_season = "summer"
		_active_weather = "clear"
	else:
		if _season_auto and not _cli_season_set:
			_active_season = "spring"
		if _weather_auto and not _cli_weather_set:
			_weather_cycle_idx = 0
			_active_weather = _get_auto_weather_for_season(_active_season, 0)

	if _blueprint_path.is_empty():
		if _active_style == "leckerbissen":
			_blueprint_path = DEFAULT_BLUEPRINT_LECKERBISSEN
		elif _active_planet == "kepler":
			_blueprint_path = DEFAULT_BLUEPRINT_KEPLER
		elif _active_planet == "mars":
			_blueprint_path = DEFAULT_BLUEPRINT_MARS
		elif _active_planet == "moon":
			_blueprint_path = DEFAULT_BLUEPRINT_MOON
		elif _active_planet == "europa":
			_blueprint_path = DEFAULT_BLUEPRINT_EUROPA
		elif _active_planet == "titan":
			_blueprint_path = DEFAULT_BLUEPRINT_TITAN
		else:
			_blueprint_path = DEFAULT_BLUEPRINT_EARTH

	if _capture_dir.is_empty():
		_capture_dir = ProjectSettings.globalize_path("res://renders")

	var mk_err := DirAccess.make_dir_recursive_absolute(_capture_dir)
	if mk_err != OK:
		push_error("[CivitasFrameworkHost] Failed to create capture directory '%s' (err=%d)." % [_capture_dir, mk_err])
		if _auto_quit:
			get_tree().quit(1)
		return false
	return true


func _fail_hard_asset_gate(summary: String, failures: Array) -> void:
	_has_hard_asset_failure = true
	push_error("[CivitasFrameworkHost] HARD ASSET FAILURE: %s" % summary)
	for msg in failures:
		push_error("  - %s" % str(msg))
	if _auto_quit or not _telemetry_out.is_empty():
		_write_telemetry_file("", 0.0, 0.0, 0, 0.0, 1, failures)
	if _auto_quit:
		get_tree().quit(1)
	if use_startup_overlay:
		startup_finished.emit(false, "Ein Spielinhalt konnte nicht geladen werden (%s)." % _startup_phase_message)


func _resolve_telemetry_path(capture_out_path: String) -> String:
	if not _telemetry_out.is_empty():
		return _telemetry_out
	if capture_out_path.is_empty():
		return ""
	var stem := capture_out_path.get_basename()
	return stem + ".telemetry.json"


func _write_telemetry_file(
	capture_out_path: String,
	fps: float,
	avg_ms: float,
	avg_dc: int,
	vram_mb: float,
	exit_status: int,
	failures: Array
) -> void:
	var tel_path := _resolve_telemetry_path(capture_out_path)
	if tel_path.is_empty():
		return
	var vp := get_viewport()
	var vp_size := vp.get_visible_rect().size if vp else Vector2.ZERO
	var res_scale := float(vp.scaling_3d_scale) if vp else 1.0
	var cam_pos_arr: Array = []
	var cam_target_arr: Array = []
	var cam_fov_val: float = 0.0
	if _active_layer == "surface" and _cam_hud and _cam_hud.cam:
		var cp: Vector3 = _cam_hud.cam.global_position
		var ct: Vector3 = _cam_hud._current_focus
		cam_pos_arr = [snappedf(cp.x, 0.01), snappedf(cp.y, 0.01), snappedf(cp.z, 0.01)]
		cam_target_arr = [snappedf(ct.x, 0.01), snappedf(ct.y, 0.01), snappedf(ct.z, 0.01)]
		cam_fov_val = snappedf(float(_cam_hud.cam.fov), 0.01)
	var payload := {
		"captureFile": capture_out_path,
		"layer": _active_layer,
		"planet": _active_planet,
		"system": _active_system_id,
		"style": _active_style,
		"timeOfDay": _active_time,
		"season": _active_season,
		"weather": _active_weather,
		"preset": _active_preset_arg,
		"cameraPos": cam_pos_arr,
		"cameraTarget": cam_target_arr,
		"cameraFov": cam_fov_val,
		"mapWidth": _loader.width if _loader else 0,
		"mapHeight": _loader.height if _loader else 0,
		"tileCount": _loader.tiles.size() if _loader else 0,
		"width": int(vp_size.x),
		"height": int(vp_size.y),
		"resolutionScale": snappedf(res_scale, 0.001),
		"fps": snappedf(fps, 0.1),
		"avgFrameMs": snappedf(avg_ms, 0.01),
		"drawCalls": avg_dc,
		"vramMb": snappedf(vram_mb, 0.1),
		"gpu": RenderingServer.get_video_adapter_name(),
		"exitStatus": exit_status,
		"assetFailures": failures,
	}
	var parent_dir := tel_path.get_base_dir()
	if not parent_dir.is_empty():
		DirAccess.make_dir_recursive_absolute(parent_dir)
	var f := FileAccess.open(tel_path, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(payload, "  ") + "\n")
		f.close()


func _step_single_capture(dt_ms: float) -> void:
	if _has_hard_asset_failure:
		_captured_done = true
		get_tree().quit(1)
		return

	if _frame_in_shot == 0:
		if _active_layer == "surface" and _cam_hud:
			_cam_hud.apply_preset(_active_preset_arg, true)
			if _wegC:
				_wegC.update_dof_for_shot(_active_preset_arg)
		_frame_times_ms.clear()
		_draw_call_samples.clear()

	_frame_in_shot += 1
	if _frame_in_shot > WARMUP_FRAMES:
		_frame_times_ms.append(dt_ms)
		_draw_call_samples.append(int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)))

	if _frame_in_shot >= WARMUP_FRAMES + SAMPLE_FRAMES:
		_captured_done = true
		var fname := _capture_file
		if fname.is_empty():
			match _active_layer:
				"galaxy": fname = "civitas3-114-galaxy-moo"
				"system": fname = "civitas3-114-system-%s" % _active_system_id
				_: fname = "civitas3-113-24x24-%s" % ("kepler" if _active_planet == "kepler" else "earth")
		if not fname.ends_with(".png"):
			fname += ".png"

		var out_path := _capture_dir.path_join(fname)
		var img := get_viewport().get_texture().get_image()
		var save_err := img.save_png(out_path)
		if save_err != OK:
			push_error("[CivitasFrameworkHost] Failed to save PNG '%s' (err=%d)." % [out_path, save_err])
			_write_telemetry_file(out_path, 0.0, 0.0, 0, 0.0, 1, ["Failed to save PNG"])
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

		_write_telemetry_file(out_path, fps, avg_ms, avg_dc, vram_mb, 0, [])

		print("[Civitas114] Captured %s | %dx%d | %.1f FPS (%.2f ms) | %d draw calls | VRAM %.1f MB" % [
			fname, int(vp_size.x), int(vp_size.y), fps, avg_ms, avg_dc, vram_mb
		])
		get_tree().quit(0)
