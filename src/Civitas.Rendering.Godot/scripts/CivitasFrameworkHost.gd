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

const DEFAULT_BLUEPRINT_EARTH := "res://data/showcase_12x12_wegC.json"
const DEFAULT_BLUEPRINT_KEPLER := "res://data/exoplanet_12x12_wegC.json"
const DEFAULT_BLUEPRINT_LECKERBISSEN := "res://data/showcase_12x12_leckerbissen.json"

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
var _blueprint_path: String = ""
var _capture_dir: String = ""
var _capture_file: String = ""
var _auto_quit: bool = false

var _frame_in_shot: int = 0
var _last_usec: int = 0
var _elapsed_time: float = 0.0
var _frame_times_ms: Array[float] = []
var _draw_call_samples: Array[int] = []
var _captured_done: bool = false


func _ready() -> void:
	if not _parse_args():
		return

	# 1. Build Surface Root (12x12 Weg C Earth / Exoplanet)
	_surface_root = Node3D.new()
	_surface_root.name = "SurfaceLayerRoot"
	add_child(_surface_root)

	_loader = BlueprintLoaderScript.new()
	if not _loader.load_all(_blueprint_path):
		push_error("[CivitasFrameworkHost] Aborting: failed to load or validate C# blueprint '%s'." % _blueprint_path)
		if _auto_quit:
			get_tree().quit(1)
		return

	_terrain_water = TerrainAndWaterLayerScript.new()
	_terrain_water.build(_surface_root, _loader)

	_props = MiniatureWorldPropsLayerScript.new()
	_props.build(_surface_root, _loader)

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
		push_error("[CivitasFrameworkHost] Aborting: failed to load C# galaxy_blueprint.json.")
		if _auto_quit:
			get_tree().quit(1)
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
		Callable(self, "_on_inspector_action")
	)

	_switch_layer(_active_layer)

	var vp_size := get_viewport().get_visible_rect().size
	_last_usec = Time.get_ticks_usec()
	print("[Civitas114] Ready | Layer: %s | Planet: %s | System: %s | %dx%d | GPU: %s" % [
		_active_layer,
		_active_planet,
		_active_system_id,
		int(vp_size.x),
		int(vp_size.y),
		RenderingServer.get_video_adapter_name(),
	])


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
				_wegC.update(_elapsed_time)
			if _cam_hud:
				_cam_hud.update(delta)
		"system":
			if _system_layer:
				_system_layer.update(delta)
		"galaxy":
			if _galaxy_layer:
				_galaxy_layer.update(delta)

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
	_active_planet = norm
	_reload_surface_blueprint_if_needed(_active_planet, "tinyglade")
	_apply_surface_style("tinyglade", _active_planet == "kepler")
	if _active_layer == "surface":
		_refresh_surface_hud()


func _reload_surface_blueprint_if_needed(planet_key: String, style_key: String) -> void:
	var target_bp := DEFAULT_BLUEPRINT_EARTH
	if planet_key == "kepler":
		target_bp = DEFAULT_BLUEPRINT_KEPLER
	elif style_key == "leckerbissen":
		target_bp = DEFAULT_BLUEPRINT_LECKERBISSEN

	if target_bp == _blueprint_path:
		return

	if not _loader.load_all(target_bp):
		push_error("[CivitasFrameworkHost] Failed to reload surface blueprint '%s'." % target_bp)
		return
	_blueprint_path = target_bp

	# Rebuild surface geometry & props cleanly from the newly loaded planet blueprint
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

	_terrain_water = TerrainAndWaterLayerScript.new()
	_terrain_water.build(_surface_root, _loader)

	_props = MiniatureWorldPropsLayerScript.new()
	_props.build(_surface_root, _loader)

	if _cam_hud:
		_cam_hud._loader = _loader
		_cam_hud._terrain_mat = _terrain_water.terrain_mat
		_cam_hud._selected_tile = {}
		_cam_hud.refresh_hud()


func _toggle_hex_grid() -> void:
	if _cam_hud == null:
		return
	_cam_hud.hex_grid_enabled = not _cam_hud.hex_grid_enabled
	_refresh_surface_hud()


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
	if _active_layer == "surface":
		_refresh_surface_hud()
	else:
		_set_surface_active(false)


func _refresh_surface_hud() -> void:
	if _zoom_hud == null:
		return
	var style_tag := "LECKERBISSEN" if _active_style == "leckerbissen" else "WEG C"
	var title := "KEPLER-442B — 12x12 EXOPLANET (%s)" % style_tag if _active_planet == "kepler" else "ERDE — 12x12 PLANETEN-OBERFLÄCHE (%s)" % style_tag
	var grid_on: bool = bool(_cam_hud.hex_grid_enabled) if _cam_hud else false
	_zoom_hud.set_layer_state("surface", _active_planet, title, grid_on)

	if _cam_hud and not _cam_hud._selected_tile.is_empty():
		_on_surface_hex_selected(_cam_hud._selected_tile)
	else:
		var planet_name := "Kepler-442b (Exoplanet)" if _active_planet == "kepler" else "Erde (Sol-System)"
		var desc := "144 Miniatur-Welten (12x12 Weg C). Klicke ein Hex für Biom-Details oder wechsle oben die Zoom-Ebene."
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
	if _zoom_hud == null or _active_layer != "surface":
		return
	var river_txt := " · Fluss" if bool(tile.get("has_river", false)) else ""
	var title := "Hex (%d,%d) — %s" % [int(tile.get("q", 0)), int(tile.get("r", 0)), str(tile.get("name_de", ""))]
	var body := "%s · Ressource: %s%s" % [str(tile.get("elevation", "")), str(tile.get("res_de", "")), river_txt]
	_zoom_hud.set_inspector(title, body, "Zurück ins Planetensystem")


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
	_active_planet = "kepler" if surf_id == "kepler" else "earth"
	_reload_surface_blueprint_if_needed(_active_planet, "tinyglade")
	_apply_surface_style("tinyglade", _active_planet == "kepler")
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
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):
			_capture_dir = arg.substr("--capture-dir=".length()).strip_edges()
		elif arg.begins_with("--capture-file="):
			_capture_file = arg.substr("--capture-file=".length()).strip_edges()
		elif arg.begins_with("--layer="):
			_active_layer = arg.substr("--layer=".length()).strip_edges().to_lower()
		elif arg.begins_with("--planet="):
			_active_planet = arg.substr("--planet=".length()).strip_edges().to_lower()
		elif arg.begins_with("--system="):
			_active_system_id = arg.substr("--system=".length()).strip_edges().to_lower()
		elif arg.begins_with("--style="):
			_active_style = arg.substr("--style=".length()).strip_edges().to_lower()
		elif arg.begins_with("--blueprint="):
			_blueprint_path = arg.substr("--blueprint=".length()).strip_edges()
		elif arg == "--auto-quit":
			_auto_quit = true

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


func _step_single_capture(dt_ms: float) -> void:
	if _frame_in_shot == 0:
		if _active_layer == "surface" and _cam_hud:
			_cam_hud.apply_preset("wide", true)
			if _wegC:
				_wegC.update_dof_for_shot("wide")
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
				_: fname = "civitas3-114-surface-%s" % ("exoplanet" if _active_planet == "kepler" else "earth")
		if not fname.ends_with(".png"):
			fname += ".png"

		var out_path := _capture_dir.path_join(fname)
		var img := get_viewport().get_texture().get_image()
		var save_err := img.save_png(out_path)
		if save_err != OK:
			push_error("[CivitasFrameworkHost] Failed to save PNG '%s' (err=%d)." % [out_path, save_err])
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

		print("[Civitas114] Captured %s | %dx%d | %.1f FPS (%.2f ms) | %d draw calls | VRAM %.1f MB" % [
			fname, int(vp_size.x), int(vp_size.y), fps, avg_ms, avg_dc, vram_mb
		])
		get_tree().quit(0)
