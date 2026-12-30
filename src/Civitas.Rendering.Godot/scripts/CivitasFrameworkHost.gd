extends Node3D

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

const DEFAULT_BLUEPRINT_EARTH := "res://data/showcase_24x24_wegC.json"
const DEFAULT_BLUEPRINT_KEPLER := "res://data/exoplanet_24x24_wegC.json"
const DEFAULT_BLUEPRINT_LECKERBISSEN := "res://data/showcase_24x24_leckerbissen.json"

const WARMUP_FRAMES := 16
const SAMPLE_FRAMES := 24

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

var _active_layer: String = "surface"
var _active_planet: String = "earth"
var _active_system_id: String = "sol"
var _active_style: String = "tinyglade"
var _active_time: String = "day"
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
		return

	# 1. Build Surface Root (24x24 Weg C Earth / Exoplanet — 576 miniature worlds)
	_surface_root = Node3D.new()
	_surface_root.name = "SurfaceLayerRoot"
	add_child(_surface_root)

	_loader = BlueprintLoaderScript.new()
	if not _loader.load_all(_blueprint_path):
		_fail_hard_asset_gate("Failed to load or validate C# blueprint '%s'." % _blueprint_path, _loader.asset_failures)
		return

	_terrain_water = TerrainAndWaterLayerScript.new()
	var terrain_ok: bool = _terrain_water.build(_surface_root, _loader)

	_props = MiniatureWorldPropsLayerScript.new()
	var props_ok: bool = _props.build(_surface_root, _loader)

	if not terrain_ok or not props_ok or _loader.has_asset_failures():
		_fail_hard_asset_gate("Hard asset failure(s) while building surface '%s'." % _blueprint_path, _loader.asset_failures)
		return

	_cam_hud = CameraAndHudLayerScript.new()
	_cam_hud.build(_surface_root, _loader, _terrain_water.terrain_mat, true)
	_cam_hud.on_hex_selected = Callable(self, "_on_surface_hex_selected")

	_apply_surface_style(_active_style, _active_planet == "kepler")

	# 2. Build Galaxy Layer (Master of Orion Spiral Galaxy)
	_galaxy_layer = GalaxyMapLayerScript.new()
	if not _galaxy_layer.build(
		self,
		Callable(self, "_on_galaxy_system_selected"),
		Callable(self, "_on_galaxy_system_open")
	):
		_fail_hard_asset_gate("Failed to load C# galaxy_blueprint.json.", ["Missing or invalid galaxy_blueprint.json"])
		return

	# 3. Build Planetary System Layer (Sol / Kepler / any selected Star System)
	_system_layer = PlanetarySystemLayerScript.new()
	_system_layer.build(
		self,
		Callable(self, "_on_system_planet_selected"),
		Callable(self, "_on_system_planet_land")
	)
	var init_sys: Dictionary = _galaxy_layer.get_system(_active_system_id)
	if init_sys.is_empty():
		init_sys = _galaxy_layer.get_system("sol")
	_system_layer.load_system(init_sys)

	# 4. Build Minimal Sleek 3-Layer Zoom HUD
	_zoom_hud = MinimalZoomHudScript.new()
	_zoom_hud.build(
		self,
		Callable(self, "_switch_layer"),
		Callable(self, "_switch_planet"),
		Callable(self, "_toggle_hex_grid"),
		Callable(self, "_on_inspector_action"),
		Callable(self, "_cycle_time_of_day"),
		Callable(self, "_toggle_dev_panel")
	)
	if _show_dev_panel_arg:
		_zoom_hud.set_dev_visible(true)

	_apply_time_of_day(_active_time, true)
	_switch_layer(_active_layer)
	_apply_initial_hex_selection()

	var vp_size := get_viewport().get_visible_rect().size
	_last_usec = Time.get_ticks_usec()
	print("[Civitas114] Ready | Layer: %s | Planet: %s | Map: %dx%d | System: %s | %dx%d | GPU: %s" % [
		_active_layer,
		_active_planet,
		_loader.width,
		_loader.height,
		_active_system_id,
		int(vp_size.x),
		int(vp_size.y),
		RenderingServer.get_video_adapter_name(),
	])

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


func _exit_tree() -> void:
	if _zoom_hud:
		_zoom_hud.cleanup()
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
			KEY_F12:
				_toggle_dev_panel()
				return
			KEY_F1:
				if _active_layer == "surface":
					_apply_surface_style("tinyglade", _active_planet == "kepler")
				return
			KEY_F2:
				if _active_layer == "surface":
					_apply_surface_style("leckerbissen", false)
				return
			KEY_G:
				if _active_layer == "surface":
					_toggle_hex_grid()
				return
			KEY_H:
				if _zoom_hud and _zoom_hud.canvas:
					_zoom_hud.set_visible(not _zoom_hud.canvas.visible)
				return

	match _active_layer:
		"surface":
			if _cam_hud:
				_cam_hud.handle_input(event)
		"system":
			if _system_layer:
				_system_layer.handle_input(event)
		"galaxy":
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
				_props.update(_elapsed_time)
			if _wegC and _active_style == "tinyglade":
				_wegC.update(_elapsed_time, delta)
			if _cam_hud:
				_cam_hud.update(delta)
		"system":
			if _system_layer:
				_system_layer.update(delta)
		"galaxy":
			if _galaxy_layer:
				_galaxy_layer.update(delta)

	_smooth_dt_ms = lerpf(_smooth_dt_ms, clampf(dt_ms, 1.0, 200.0), 0.12)
	_dev_refresh_accum += delta
	if _zoom_hud and _zoom_hud.is_dev_visible() and _dev_refresh_accum >= 0.10:
		_dev_refresh_accum = 0.0
		_refresh_dev_panel()

	if _auto_quit and not _captured_done:
		_step_single_capture(dt_ms)


func _switch_layer(layer_key: String) -> void:
	var norm := layer_key.strip_edges().to_lower()
	if norm != "surface" and norm != "system" and norm != "galaxy":
		norm = "surface"
	_active_layer = norm

	# Ensure only ONE WorldEnvironment & ONE active Camera3D exist in the tree at any time
	var is_surface := (norm == "surface")
	var is_system := (norm == "system")
	var is_galaxy := (norm == "galaxy")

	_set_surface_active(is_surface)
	if _system_layer:
		_system_layer.set_active(is_system)
	if _galaxy_layer:
		_galaxy_layer.set_active(is_galaxy)

	if is_surface:
		_refresh_surface_hud()
	elif is_system:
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


func _switch_planet(planet_key: String) -> void:
	var norm := "kepler" if planet_key.strip_edges().to_lower().begins_with("kepler") else "earth"
	if not _reload_surface_blueprint_atomic(norm, "tinyglade"):
		push_error("[CivitasFrameworkHost] Planet switch to '%s' aborted; keeping live planet '%s' untouched." % [norm, _active_planet])
		return
	if _active_layer == "surface":
		_refresh_surface_hud()


func _reload_surface_blueprint_atomic(planet_key: String, style_key: String, explicit_bp_path: String = "") -> bool:
	var target_bp := explicit_bp_path
	if target_bp.is_empty():
		target_bp = DEFAULT_BLUEPRINT_EARTH
		if planet_key == "kepler":
			target_bp = DEFAULT_BLUEPRINT_KEPLER
		elif style_key == "leckerbissen":
			target_bp = DEFAULT_BLUEPRINT_LECKERBISSEN

	if target_bp == _blueprint_path:
		_active_planet = planet_key
		_apply_surface_style(style_key, _active_planet == "kepler")
		return true

	# Stage & validate completely in an isolated BlueprintLoader + detached Node3D before touching live state!
	var staged_loader: RefCounted = BlueprintLoaderScript.new()
	if not staged_loader.load_all(target_bp):
		push_error("[CivitasFrameworkHost] Atomic reload staging failed for '%s'; live scene preserved." % target_bp)
		return false

	var staged_root := Node3D.new()
	staged_root.name = "SurfaceStagedRoot"
	var staged_terrain: RefCounted = TerrainAndWaterLayerScript.new()
	var staged_terrain_ok: bool = staged_terrain.build(staged_root, staged_loader)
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

	if _cam_hud:
		_cam_hud.reconfigure_for_loader(_loader, _terrain_water.terrain_mat)

	_apply_surface_style(style_key, _active_planet == "kepler")
	return true


func _toggle_hex_grid() -> void:
	if _cam_hud == null:
		return
	_cam_hud.hex_grid_enabled = not _cam_hud.hex_grid_enabled
	_refresh_surface_hud()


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
	var time_lbl := "Tag" if _active_time == "day" else ("Abend" if _active_time == "sunset" else "Nacht")
	_zoom_hud.update_dev_telemetry(
		layer_lbl, surf_z, sys_z, gal_z,
		fps, _smooth_dt_ms, draw_calls, vram_mb,
		style_lbl, time_lbl
	)


func _cycle_time_of_day() -> void:
	match _active_time:
		"day":
			_active_time = "sunset"
		"sunset":
			_active_time = "night"
		_:
			_active_time = "day"
	_apply_time_of_day(_active_time, false)
	if _active_layer == "surface":
		_refresh_surface_hud()


func _apply_time_of_day(mode: String, instant: bool) -> void:
	if _wegC and _active_style == "tinyglade":
		_wegC.set_time_of_day(mode, instant)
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


func _apply_surface_style(style_key: String, is_exoplanet: bool) -> void:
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
		if _loader and not is_exoplanet:
			_loader.set_active_style_profile("tinyglade")
		if _terrain_water:
			_terrain_water.restore_leckerbissen_materials(_loader)
		if _props:
			_props.restore_leckerbissen_materials(_surface_root)

		_wegC = WegCStyleApplierScript.new()
		_wegC.build_environment(_surface_root, _loader, is_exoplanet)
		_wegC.apply_stylized_palette(_surface_root, _terrain_water, _props, is_exoplanet)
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
	var title := "KEPLER-442B — %dx%d EXOPLANET (%s)" % [map_w, map_h, style_tag] if _active_planet == "kepler" else "ERDE — %dx%d PLANETEN-OBERFLÄCHE (%s)" % [map_w, map_h, style_tag]
	var grid_on: bool = bool(_cam_hud.hex_grid_enabled) if _cam_hud else false
	_zoom_hud.set_layer_state("surface", _active_planet, title, grid_on, _active_time)

	if _cam_hud and not _cam_hud._selected_tile.is_empty():
		_on_surface_hex_selected(_cam_hud._selected_tile)
	else:
		var planet_name := "Kepler-442b (Exoplanet)" if _active_planet == "kepler" else "Erde (Sol-System)"
		var desc := "%d Miniatur-Welten (%dx%d Weg C). Klicke ein Hex für Biom-Details oder wechsle oben die Zoom-Ebene." % [tile_count, map_w, map_h]
		_zoom_hud.set_inspector(planet_name, desc, "Zurück ins Planetensystem")


func _refresh_system_hud() -> void:
	if _zoom_hud == null or _system_layer == null:
		return
	var sys: Dictionary = _system_layer.active_system
	var sys_name := str(sys.get("name", "SOL")).to_upper()
	var p_count := (sys.get("planets", []) as Array).size() if sys.get("planets", []) is Array else 0
	var title := "%s-SYSTEM — %d PLANETEN" % [sys_name, p_count]
	_zoom_hud.set_layer_state("system", _active_planet, title, false)
	_on_system_planet_selected(_system_layer.selected_planet)


func _refresh_galaxy_hud() -> void:
	if _zoom_hud == null or _galaxy_layer == null:
		return
	_zoom_hud.set_layer_state("galaxy", _active_planet, "GALAXIE — 30 STERNENSYSTEME · 3 WURMLÖCHER", false)
	_on_galaxy_system_selected(_galaxy_layer.selected_system)


func _on_surface_hex_selected(tile: Dictionary) -> void:
	if _zoom_hud == null or _active_layer != "surface" or _loader == null:
		return
	var planet_name := "Kepler-442b" if _active_planet == "kepler" else "Erde"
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
		_zoom_hud.set_inspector("Planetensystem", "Klicke einen Planeten für Orbit-Details.", "Zur Galaxie")
		return
	var p_name := str(planet.get("name", "Planet"))
	var summary := str(planet.get("summaryDe", ""))
	var orbit_r := float(planet.get("orbitRadius", 0.0))
	var can_land := bool(planet.get("canLand", false))
	var body := "Orbit %.1f AE · %s" % [orbit_r * 0.1, summary]
	_zoom_hud.set_inspector(p_name, body, "Oberfläche betreten" if can_land else "")


func _on_system_planet_land(planet: Dictionary) -> void:
	var surf_id := str(planet.get("surfaceBlueprintId", "earth"))
	var target_planet := "kepler" if surf_id == "kepler" else "earth"
	if not _reload_surface_blueprint_atomic(target_planet, "tinyglade"):
		push_error("[CivitasFrameworkHost] Landing on '%s' aborted; surface reload failed." % target_planet)
		return
	_switch_layer("surface")


func _on_galaxy_system_selected(sys: Dictionary) -> void:
	if _zoom_hud == null or _active_layer != "galaxy":
		return
	if sys.is_empty():
		_zoom_hud.set_inspector("Galaxie", "Klicke ein Sternensystem oder Wurmloch.", "")
		return
	var s_name := str(sys.get("name", "System"))
	var spectral := str(sys.get("spectralKind", "yellowG"))
	var desc := str(sys.get("descriptionDe", ""))
	var p_count := (sys.get("planets", []) as Array).size() if sys.get("planets", []) is Array else 0
	if spectral == "wormhole":
		_zoom_hud.set_inspector("WURMLOCH — Tiefraum-Anomalie", desc, "")
	else:
		_zoom_hud.set_inspector("%s (%d Planeten)" % [s_name, p_count], desc, "System öffnen")


func _on_galaxy_system_open(sys: Dictionary) -> void:
	if sys.is_empty() or str(sys.get("spectralKind", "")) == "wormhole":
		return
	_active_system_id = str(sys.get("id", "sol"))
	_system_layer.load_system(sys)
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
		elif arg.begins_with("--preset="):
			_active_preset_arg = arg.substr("--preset=".length()).strip_edges().to_lower()
		elif arg.begins_with("--select-hex="):
			_select_hex_arg = arg.substr("--select-hex=".length()).strip_edges()
		elif arg == "--dev-panel":
			_show_dev_panel_arg = true
		elif arg.begins_with("--blueprint="):
			_blueprint_path = arg.substr("--blueprint=".length()).strip_edges()
		elif arg.begins_with("--test-invalid-reload="):
			_test_invalid_reload_path = arg.substr("--test-invalid-reload=".length()).strip_edges()
		elif arg == "--auto-quit":
			_auto_quit = true
		idx += 1

	if _active_planet != "kepler":
		_active_planet = "earth"
	if _active_layer != "system" and _active_layer != "galaxy":
		_active_layer = "surface"

	if _blueprint_path.is_empty():
		if _active_style == "leckerbissen":
			_blueprint_path = DEFAULT_BLUEPRINT_LECKERBISSEN
		elif _active_planet == "kepler":
			_blueprint_path = DEFAULT_BLUEPRINT_KEPLER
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
	var payload := {
		"captureFile": capture_out_path,
		"layer": _active_layer,
		"planet": _active_planet,
		"system": _active_system_id,
		"style": _active_style,
		"timeOfDay": _active_time,
		"preset": _active_preset_arg,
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
