extends RefCounted

# Civitas #114 + #116 — Minimal Sleek Translucent Dark-Charcoal + Teal-Cyan 3-Zoom-Layer HUD
# Strictly scoped to the 3 map zoom layers with ZERO settlements, ZERO buildings, ZERO units:
#   - Top bar: 3-Layer Zoom Tabs ([F5] Oberfläche · [F6] Planetensystem · [F7] Galaxie),
#              active planet/system title, Surface-only Planet Toggle (Erde / Kepler-442b),
#              [F8] Day/Sunset/Night cycle pill, [G] Hex Grid toggle, and minimal camera hint.
#   - Bottom-left: Rich Selected-Hex Field Properties Panel (Feld-Eigenschaften-Fenster) on Surface
#                  with DE/EN biome name, (q,r) coords, planet, elevation tier & height (m),
#                  natural resource, visual natural-yield pills, and "Zurück ins Planetensystem".

var canvas: CanvasLayer

var _tab_surface: Button
var _tab_system: Button
var _tab_galaxy: Button
var _title_label: Label
var _surface_tools_box: HBoxContainer
var _btn_earth: Button
var _btn_moon: Button
var _btn_mars: Button
var _btn_kepler: Button
var _btn_time: Button
var _btn_season: Button
var _btn_weather: Button
var _btn_grid: Button
var _btn_resources: Button
var _btn_yields: Button
var _btn_audio: Button
var _btn_dev: Button
var _btn_menu: Button
var _hint_label: Label
var _audio_muted: bool = false

var _toast_panel: PanelContainer
var _toast_label: Label
var _toast_timer: float = 0.0

var _dev_panel: PanelContainer
var _dev_body: Label
var _dev_visible: bool = false

var _inspector_card: PanelContainer
var _inspector_title: Label
var _inspector_subtitle: Label
var _inspector_meta: Label
var _inspector_body: Label
var _inspector_pills: HFlowContainer
var _inspector_action: Button

# Civitas 3 UI 2.0 ("Cartographer's Glass & Antique Brass") Floating Capsules & Dual-Theme
var _ui2_top_left_pill: PanelContainer
var _ui2_top_center_pill: PanelContainer
var _ui2_top_right_pill: PanelContainer
var _ui2_dock_panel: PanelContainer
var _ui2_zoom_rail_panel: PanelContainer
var _btn_rail_galaxy: Button
var _btn_rail_system: Button
var _btn_rail_surface: Button
var _is_surface_theme: bool = true

# Civitas 1 -> UI 2.0 Bottom-Right Dock: Interactive Minimap, Quick-Nav Bar & Live Rotating Compass Rose
var _bottom_right_box: VBoxContainer
var _minimap_panel: PanelContainer
var _minimap_tex_rect: TextureRect
var _minimap_overlay: Control
var _minimap_dragging: bool = false
var _minimap_world_min := Vector2(-40.0, -40.0)
var _minimap_world_max := Vector2(40.0, 40.0)
var _minimap_focus_uv := Vector2(0.5, 0.5)

var _btn_undo: Button
var _btn_redo: Button
var _btn_zoom_out: Button
var _btn_zoom_in: Button
var _btn_cam_reset: Button
var _compass_btn: Button
var _compass_canvas: Control
var _compass_yaw_rad: float = 0.0
var _last_drawn_yaw: float = -999.0
var _last_drawn_uv := Vector2(-1.0, -1.0)

var _on_compass_north: Callable
var _on_zoom_step: Callable
var _on_camera_reset: Callable
var _on_undo_clicked: Callable
var _on_redo_clicked: Callable
var _on_minimap_jump: Callable

var _style_tab_active: StyleBoxFlat
var _style_tab_idle: StyleBoxFlat
var _style_pill_active: StyleBoxFlat
var _style_pill_idle: StyleBoxFlat
var _style_time_day: StyleBoxFlat
var _style_time_sunset: StyleBoxFlat
var _style_time_night: StyleBoxFlat
var _style_season_spring: StyleBoxFlat
var _style_season_summer: StyleBoxFlat
var _style_season_autumn: StyleBoxFlat
var _style_season_winter: StyleBoxFlat
var _style_weather_clear: StyleBoxFlat
var _style_weather_active: StyleBoxFlat

var _active_layer: String = "surface"
var _active_planet: String = "earth"
var _active_time: String = "day"
var _active_season: String = "summer"
var _active_weather: String = "clear"
var _hex_grid_on: bool = false
var _resources_on: bool = true
var _yields_on: bool = false

var _on_layer_requested: Callable
var _on_planet_requested: Callable
var _on_grid_toggled: Callable
var _on_resources_toggled: Callable
var _on_yields_toggled: Callable
var _on_menu_requested: Callable
var _on_time_cycled: Callable
var _on_season_cycled: Callable
var _on_weather_cycled: Callable
var _on_dev_toggled: Callable
var _on_audio_toggled: Callable
var _on_inspector_action: Callable


func build(
	parent: Node3D,
	on_layer_requested: Callable,
	on_planet_requested: Callable,
	on_grid_toggled: Callable,
	on_inspector_action: Callable,
	on_time_cycled: Callable = Callable(),
	on_dev_toggled: Callable = Callable(),
	on_season_cycled: Callable = Callable(),
	on_weather_cycled: Callable = Callable(),
	on_audio_toggled: Callable = Callable(),
	on_resources_toggled: Callable = Callable(),
	on_yields_toggled: Callable = Callable(),
	on_menu_requested: Callable = Callable()
) -> void:
	_on_layer_requested = on_layer_requested
	_on_planet_requested = on_planet_requested
	_on_grid_toggled = on_grid_toggled
	_on_resources_toggled = on_resources_toggled
	_on_yields_toggled = on_yields_toggled
	_on_menu_requested = on_menu_requested
	_on_inspector_action = on_inspector_action
	_on_time_cycled = on_time_cycled
	_on_dev_toggled = on_dev_toggled
	_on_season_cycled = on_season_cycled
	_on_weather_cycled = on_weather_cycled
	_on_audio_toggled = on_audio_toggled

	canvas = CanvasLayer.new()
	canvas.name = "CivitasMinimalZoomHud"
	canvas.layer = 10
	parent.add_child(canvas)

	_init_styles()
	_build_top_bar()
	_build_inspector_card()
	_build_bottom_right_dock()
	_build_dev_panel()
	_build_toast_banner()


func set_civitas1_callbacks(
	on_compass_north: Callable,
	on_zoom_step: Callable,
	on_camera_reset: Callable,
	on_undo_clicked: Callable,
	on_redo_clicked: Callable,
	on_minimap_jump: Callable
) -> void:
	_on_compass_north = on_compass_north
	_on_zoom_step = on_zoom_step
	_on_camera_reset = on_camera_reset
	_on_undo_clicked = on_undo_clicked
	_on_redo_clicked = on_redo_clicked
	_on_minimap_jump = on_minimap_jump


func set_layer_state(
	layer_key: String,
	planet_key: String,
	title_text: String,
	hex_grid_on: bool,
	time_mode: String = "day",
	season_mode: String = "summer",
	weather_mode: String = "clear",
	time_auto: bool = false,
	season_auto: bool = false,
	weather_auto: bool = false,
	resources_on: bool = true,
	yields_on: bool = false
) -> void:
	_active_layer = layer_key
	_active_planet = planet_key
	_hex_grid_on = hex_grid_on
	_resources_on = resources_on
	_yields_on = yields_on
	_active_time = time_mode
	_active_season = season_mode
	_active_weather = weather_mode

	_apply_ui2_theme(layer_key == "surface")

	_apply_tab_style(_tab_surface, layer_key == "surface")
	_apply_tab_style(_tab_system, layer_key == "system")
	_apply_tab_style(_tab_galaxy, layer_key == "galaxy")
	if _btn_rail_surface:
		_apply_pill_style(_btn_rail_surface, layer_key == "surface")
		_apply_pill_style(_btn_rail_system, layer_key == "system")
		_apply_pill_style(_btn_rail_galaxy, layer_key == "galaxy")

	# Compact, crisp cartouche title (never bloats into neighboring capsules!)
	var short_title := title_text.replace(" PLANETEN-OBERFLÄCHE (WEG C)", "").replace(" (WEG C)", "").replace(" (LECKERBISSEN)", "")
	_title_label.text = short_title
	_surface_tools_box.visible = (layer_key == "surface")
	if _minimap_panel:
		_minimap_panel.visible = (layer_key == "surface")

	_apply_pill_style(_btn_earth, planet_key == "earth")
	if _btn_moon:
		_apply_pill_style(_btn_moon, planet_key == "moon")
	_apply_pill_style(_btn_mars, planet_key == "mars")
	_apply_pill_style(_btn_kepler, planet_key == "kepler")
	_apply_pill_style(_btn_grid, hex_grid_on)
	match layer_key:
		"system":
			_btn_grid.text = "◎ Bahnen"
			_btn_grid.tooltip_text = "Umlaufbahnen ein/aus [G]"
		"galaxy":
			_btn_grid.text = "✦ Linien"
			_btn_grid.tooltip_text = "Sternenstraßen ein/aus [G]"
		_:
			_btn_grid.text = "⬡ Gitter"
			_btn_grid.tooltip_text = "Hex-Gitter ein/aus [G]"
	if _btn_resources:
		_btn_resources.visible = (layer_key == "surface")
		_btn_resources.text = "◆ Ress."
		_btn_resources.tooltip_text = "Ressourcen-Medaillons ein/aus [R]"
		_apply_pill_style(_btn_resources, resources_on)
	if _btn_yields:
		_btn_yields.visible = (layer_key == "surface")
		_btn_yields.text = "★ Erträge"
		_btn_yields.tooltip_text = "Feld-Erträge ein/aus [Y]"
		_apply_pill_style(_btn_yields, yields_on)
	if _btn_audio:
		_btn_audio.text = "♪" if not _audio_muted else "♪×"
		_btn_audio.tooltip_text = "Audio an/aus [M]"
		_apply_pill_style(_btn_audio, not _audio_muted)
	if _btn_menu:
		_apply_pill_style(_btn_menu, false)
	_update_time_button(time_mode, time_auto)
	_update_season_button(season_mode, season_auto)
	_update_weather_button(weather_mode, weather_auto)
	if _btn_season:
		_btn_season.visible = (layer_key == "surface" and planet_key != "mars" and planet_key != "moon" and planet_key != "europa" and planet_key != "titan")
	if _btn_weather:
		_btn_weather.visible = (layer_key == "surface" and planet_key != "mars" and planet_key != "moon" and planet_key != "europa" and planet_key != "titan")
	if _btn_dev:
		_apply_pill_style(_btn_dev, _dev_visible)

	_hint_label.visible = false


func set_inspector(title_text: String, body_text: String, action_text: String = "") -> void:
	if _inspector_title == null:
		return
	_inspector_title.text = title_text
	_inspector_subtitle.visible = false
	_inspector_meta.visible = false
	_inspector_pills.visible = false
	_clear_pills()
	_inspector_body.text = body_text
	_inspector_body.visible = not body_text.is_empty()
	if action_text.is_empty():
		_inspector_action.visible = false
	else:
		_inspector_action.text = action_text
		_inspector_action.visible = true


func set_space_resource_inspector(res: Dictionary) -> void:
	if _inspector_title == null:
		return
	var name_de := str(res.get("nameDe", "Weltraumressource"))
	var name_en := str(res.get("nameEn", "Space Resource"))
	var cat_de := str(res.get("categoryDe", "Kosmische Ressource"))
	var cat_en := str(res.get("categoryEn", "Cosmic Resource"))
	var desc_de := str(res.get("descriptionDe", ""))
	var strat := int(res.get("strategicYield", 0))
	var sci := int(res.get("researchYield", 0))
	var eng := int(res.get("energyYield", 0))

	_inspector_title.text = "◆ %s" % name_de
	_inspector_subtitle.text = "%s  ·  %s (%s)" % [name_en, cat_de, cat_en]
	_inspector_subtitle.visible = true
	_inspector_meta.visible = false
	_inspector_body.text = desc_de
	_inspector_body.visible = not desc_de.is_empty()

	_clear_pills()
	if strat > 0:
		_add_yield_pill("Strategie +%d" % strat, Color(0.30, 0.22, 0.08, 0.92), Color(0.98, 0.78, 0.30, 0.92), Color(1.00, 0.93, 0.68))
	if sci > 0:
		_add_yield_pill("Forschung +%d" % sci, Color(0.10, 0.24, 0.36, 0.92), Color(0.38, 0.80, 1.00, 0.92), Color(0.82, 0.96, 1.00))
	if eng > 0:
		_add_yield_pill("Energie +%d" % eng, Color(0.28, 0.12, 0.36, 0.92), Color(0.88, 0.44, 1.00, 0.92), Color(0.96, 0.82, 1.00))
	_inspector_pills.visible = (_inspector_pills.get_child_count() > 0)
	_inspector_action.visible = false


func set_hex_inspector(
	tile: Dictionary,
	_planet_name: String,
	_elev_label: String,
	_height_m: float,
	_yields: Dictionary,
	action_text: String = "Zurück ins Planetensystem"
) -> void:
	if _inspector_title == null:
		return
	var name_de := str(tile.get("name_de", ""))
	var res_de := str(tile.get("res_de", "Keine")).strip_edges()
	if res_de.is_empty():
		res_de = "Keine"

	# Ultra-clean minimalist Feld-Eigenschaften: ONLY Feld-Typ + Ressource!
	_inspector_title.text = "%s" % name_de
	_inspector_subtitle.visible = false

	_inspector_meta.text = "Ressource: %s" % res_de
	var res_col: Color
	if _is_surface_theme:
		res_col = Color(0.46, 0.39, 0.30, 0.88) if res_de == "Keine" else Color(0.20, 0.14, 0.08, 1.0)
	else:
		res_col = Color(0.62, 0.72, 0.80, 0.85) if res_de == "Keine" else Color(0.92, 0.96, 0.99, 1.0)
	_inspector_meta.add_theme_color_override("font_color", res_col)
	_inspector_meta.visible = true
	_inspector_body.visible = false

	_clear_pills()
	_inspector_pills.visible = false

	if action_text.is_empty():
		_inspector_action.visible = false
	else:
		_inspector_action.text = action_text
		_inspector_action.visible = true


func set_visible(vis: bool) -> void:
	if canvas:
		canvas.visible = vis


func set_dev_visible(vis: bool) -> void:
	_dev_visible = vis
	if _dev_panel:
		_dev_panel.visible = vis
	if _btn_dev:
		_apply_pill_style(_btn_dev, vis)


func set_audio_muted(muted: bool) -> void:
	_audio_muted = muted
	if _btn_audio:
		_btn_audio.text = "♪×" if muted else "♪"
		_btn_audio.tooltip_text = "Audio an/aus [M]"
		_apply_pill_style(_btn_audio, not muted)


func show_toast(message: String, duration: float = 2.2) -> void:
	if _toast_panel == null or _toast_label == null:
		return
	_toast_label.text = message
	_toast_timer = duration
	_toast_panel.modulate.a = 1.0
	_toast_panel.visible = true


func update_toast(delta: float) -> void:
	if _toast_panel == null or not _toast_panel.visible:
		return
	_toast_timer -= delta
	if _toast_timer <= 0.0:
		_toast_panel.visible = false
		_toast_panel.modulate.a = 0.0
	elif _toast_timer < 0.45:
		_toast_panel.modulate.a = clampf(_toast_timer / 0.45, 0.0, 1.0)


func is_dev_visible() -> bool:
	return _dev_visible


func update_dev_telemetry(
	active_layer_label: String,
	surf_zoom: Dictionary,
	sys_zoom: Dictionary,
	gal_zoom: Dictionary,
	fps: float,
	frame_ms: float,
	draw_calls: int,
	vram_mb: float,
	style_label: String,
	time_label: String,
	transition_status: String = "Bereit",
	season_label: String = "Sommer",
	weather_label: String = "Klar",
	universe_line: String = "",
	history_line: String = "",
	audio_line: String = ""
) -> void:
	if _dev_body == null or not _dev_visible:
		return
	var s_mark := ">" if active_layer_label == "Oberfläche" else " "
	var p_mark := ">" if active_layer_label == "Planetensystem" else " "
	var g_mark := ">" if active_layer_label == "Galaxie" else " "
	var extra_lines := ""
	if not universe_line.is_empty():
		extra_lines += "\n" + universe_line
	if not history_line.is_empty() or not audio_line.is_empty():
		extra_lines += "\nVerlauf: %s  ·  Audio: %s" % [history_line, audio_line]
	_dev_body.text = (
		"Aktive Ebene: %s\n"
		+ "Zoom-Stufe pro Ebene:\n"
		+ "%s Oberfläche:     %3.0f%%  (%.1f m · %s)\n"
		+ "%s Planetensystem: %3.0f%%  (%.1f AE · %s)\n"
		+ "%s Galaxie:        %3.0f%%  (%.1f Lj · %s)\n"
		+ "Ebenen-Übergang: %s\n"
		+ "Leistung: %.1f FPS (%.2f ms) · %d Draw Calls · %.1f MB VRAM\n"
		+ "Stil: %s  ·  Tageszeit: %s\n"
		+ "Jahreszeit: %s  ·  Wetter: %s%s"
	) % [
		active_layer_label,
		s_mark, float(surf_zoom.get("pct", 0.0)), float(surf_zoom.get("dist", 0.0)), str(surf_zoom.get("tier", "")),
		p_mark, float(sys_zoom.get("pct", 0.0)), float(sys_zoom.get("dist", 0.0)), str(sys_zoom.get("tier", "")),
		g_mark, float(gal_zoom.get("pct", 0.0)), float(gal_zoom.get("dist", 0.0)), str(gal_zoom.get("tier", "")),
		transition_status,
		fps, frame_ms, draw_calls, vram_mb,
		style_label, time_label,
		season_label, weather_label,
		extra_lines,
	]


func cleanup() -> void:
	if is_instance_valid(canvas):
		canvas.queue_free()
	canvas = null


func _init_styles() -> void:
	_style_tab_active = StyleBoxFlat.new()
	_style_tab_active.bg_color = Color(0.08, 0.34, 0.38, 0.92)
	_style_tab_active.border_color = Color(0.24, 0.88, 0.86, 0.95)
	_style_tab_active.set_border_width_all(1)
	_style_tab_active.set_corner_radius_all(5)
	_style_tab_active.content_margin_left = 13
	_style_tab_active.content_margin_right = 13
	_style_tab_active.content_margin_top = 6
	_style_tab_active.content_margin_bottom = 6

	_style_tab_idle = StyleBoxFlat.new()
	_style_tab_idle.bg_color = Color(0.08, 0.11, 0.16, 0.78)
	_style_tab_idle.border_color = Color(0.26, 0.38, 0.48, 0.48)
	_style_tab_idle.set_border_width_all(1)
	_style_tab_idle.set_corner_radius_all(5)
	_style_tab_idle.content_margin_left = 13
	_style_tab_idle.content_margin_right = 13
	_style_tab_idle.content_margin_top = 6
	_style_tab_idle.content_margin_bottom = 6

	_style_pill_active = _style_tab_active.duplicate() as StyleBoxFlat
	_style_pill_active.content_margin_left = 10
	_style_pill_active.content_margin_right = 10
	_style_pill_active.content_margin_top = 6
	_style_pill_active.content_margin_bottom = 6

	_style_pill_idle = _style_tab_idle.duplicate() as StyleBoxFlat
	_style_pill_idle.content_margin_left = 10
	_style_pill_idle.content_margin_right = 10
	_style_pill_idle.content_margin_top = 6
	_style_pill_idle.content_margin_bottom = 6

	_style_time_day = _style_pill_active.duplicate() as StyleBoxFlat
	_style_time_day.bg_color = Color(0.32, 0.26, 0.08, 0.90)
	_style_time_day.border_color = Color(0.96, 0.82, 0.36, 0.95)

	_style_time_sunset = _style_pill_active.duplicate() as StyleBoxFlat
	_style_time_sunset.bg_color = Color(0.38, 0.16, 0.12, 0.92)
	_style_time_sunset.border_color = Color(0.98, 0.56, 0.34, 0.95)

	_style_time_night = _style_pill_active.duplicate() as StyleBoxFlat
	_style_time_night.bg_color = Color(0.10, 0.16, 0.34, 0.92)
	_style_time_night.border_color = Color(0.46, 0.74, 0.98, 0.95)

	_style_season_spring = _style_pill_active.duplicate() as StyleBoxFlat
	_style_season_spring.bg_color = Color(0.12, 0.30, 0.18, 0.90)
	_style_season_spring.border_color = Color(0.48, 0.88, 0.56, 0.95)

	_style_season_summer = _style_pill_active.duplicate() as StyleBoxFlat
	_style_season_summer.bg_color = Color(0.24, 0.28, 0.10, 0.90)
	_style_season_summer.border_color = Color(0.84, 0.88, 0.38, 0.95)

	_style_season_autumn = _style_pill_active.duplicate() as StyleBoxFlat
	_style_season_autumn.bg_color = Color(0.36, 0.18, 0.09, 0.92)
	_style_season_autumn.border_color = Color(0.96, 0.58, 0.26, 0.95)

	_style_season_winter = _style_pill_active.duplicate() as StyleBoxFlat
	_style_season_winter.bg_color = Color(0.14, 0.24, 0.36, 0.92)
	_style_season_winter.border_color = Color(0.68, 0.88, 1.00, 0.95)

	_style_weather_clear = _style_pill_idle.duplicate() as StyleBoxFlat
	_style_weather_active = _style_pill_active.duplicate() as StyleBoxFlat
	_style_weather_active.bg_color = Color(0.12, 0.24, 0.34, 0.92)
	_style_weather_active.border_color = Color(0.52, 0.82, 0.98, 0.95)


func _build_top_bar() -> void:
	# Civitas 3 UI 2.0: Airy Floating Cartographer's Glass Capsules (ZERO full-width bar!)
	# 1. Top-Left Floating Breadcrumb & World Switcher Capsule
	_ui2_top_left_pill = PanelContainer.new()
	_ui2_top_left_pill.name = "Ui2TopLeftBreadcrumb"
	_ui2_top_left_pill.set_anchors_preset(Control.PRESET_TOP_LEFT)
	_ui2_top_left_pill.offset_left = 14
	_ui2_top_left_pill.offset_top = 12
	canvas.add_child(_ui2_top_left_pill)

	var left_row := HBoxContainer.new()
	left_row.add_theme_constant_override("separation", 4)
	_ui2_top_left_pill.add_child(left_row)

	_tab_galaxy = _make_button("Galaxie", func() -> void: _on_layer_requested.call("galaxy"))
	_tab_galaxy.tooltip_text = "Galaxie [F7]"
	var sep1 := Label.new()
	sep1.text = "›"
	sep1.add_theme_color_override("font_color", Color(0.68, 0.54, 0.30, 0.85))
	_tab_system = _make_button("System", func() -> void: _on_layer_requested.call("system"))
	_tab_system.tooltip_text = "Planetensystem [F6]"
	var sep2 := Label.new()
	sep2.text = "›"
	sep2.add_theme_color_override("font_color", Color(0.68, 0.54, 0.30, 0.85))
	_tab_surface = _make_button("Oberfläche", func() -> void: _on_layer_requested.call("surface"))
	_tab_surface.tooltip_text = "Planeten-Oberfläche [F5]"

	left_row.add_child(_tab_galaxy)
	left_row.add_child(sep1)
	left_row.add_child(_tab_system)
	left_row.add_child(sep2)
	left_row.add_child(_tab_surface)

	# Surface-only quick Planet Switcher nestled cleanly inside the left capsule
	_surface_tools_box = HBoxContainer.new()
	_surface_tools_box.add_theme_constant_override("separation", 4)
	left_row.add_child(_surface_tools_box)

	var vsep := VSeparator.new()
	vsep.modulate = Color(0.72, 0.56, 0.30, 0.55)
	_surface_tools_box.add_child(vsep)

	_btn_earth = _make_button("Erde", func() -> void: _on_planet_requested.call("earth"))
	_btn_moon = _make_button("Mond", func() -> void: _on_planet_requested.call("moon"))
	_btn_mars = _make_button("Mars", func() -> void: _on_planet_requested.call("mars"))
	_btn_kepler = _make_button("Kepler", func() -> void: _on_planet_requested.call("kepler"))
	_surface_tools_box.add_child(_btn_earth)
	_surface_tools_box.add_child(_btn_moon)
	_surface_tools_box.add_child(_btn_mars)
	_surface_tools_box.add_child(_btn_kepler)

	# 2. Top-Center Floating Cartouche Title Pill
	_ui2_top_center_pill = PanelContainer.new()
	_ui2_top_center_pill.name = "Ui2TopCenterTitle"
	_ui2_top_center_pill.set_anchors_preset(Control.PRESET_CENTER_TOP)
	_ui2_top_center_pill.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_ui2_top_center_pill.offset_top = 12
	canvas.add_child(_ui2_top_center_pill)

	_title_label = Label.new()
	_title_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_title_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_title_label.add_theme_font_size_override("font_size", 16)
	_ui2_top_center_pill.add_child(_title_label)

	# 3. Top-Right Floating Instrument Cluster (Atmosphere, Lenses, Audio, Dev, Menu)
	_ui2_top_right_pill = PanelContainer.new()
	_ui2_top_right_pill.name = "Ui2TopRightInstruments"
	_ui2_top_right_pill.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	_ui2_top_right_pill.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	_ui2_top_right_pill.offset_right = -14
	_ui2_top_right_pill.offset_top = 12
	canvas.add_child(_ui2_top_right_pill)

	var right_row := HBoxContainer.new()
	right_row.add_theme_constant_override("separation", 5)
	_ui2_top_right_pill.add_child(right_row)

	_btn_time = _make_button("[F8] Tag", func() -> void:
		if _on_time_cycled.is_valid():
			_on_time_cycled.call()
	)
	_btn_season = _make_button("[F9] Sommer", func() -> void:
		if _on_season_cycled.is_valid():
			_on_season_cycled.call()
	)
	_btn_weather = _make_button("[F10] Klar", func() -> void:
		if _on_weather_cycled.is_valid():
			_on_weather_cycled.call()
	)
	right_row.add_child(_btn_time)
	right_row.add_child(_btn_season)
	right_row.add_child(_btn_weather)

	_btn_grid = _make_button("[G] Gitter", func() -> void: _on_grid_toggled.call())
	right_row.add_child(_btn_grid)

	_btn_resources = _make_button("[R] Ress.", func() -> void:
		if _on_resources_toggled.is_valid():
			_on_resources_toggled.call()
	)
	right_row.add_child(_btn_resources)

	_btn_yields = _make_button("[Y] Erträge", func() -> void:
		if _on_yields_toggled.is_valid():
			_on_yields_toggled.call()
	)
	right_row.add_child(_btn_yields)

	_btn_audio = _make_button("[M] Ton", func() -> void:
		if _on_audio_toggled.is_valid():
			_on_audio_toggled.call()
	)
	right_row.add_child(_btn_audio)

	_btn_dev = _make_button("[F12]", func() -> void:
		if _on_dev_toggled.is_valid():
			_on_dev_toggled.call()
	)
	_btn_dev.tooltip_text = "Dev-Telemetrie [F12]"
	right_row.add_child(_btn_dev)

	_btn_menu = _make_button("☰ Menü", func() -> void:
		if _on_menu_requested.is_valid():
			_on_menu_requested.call()
	)
	_btn_menu.tooltip_text = "Pausenmenü & Einstellungen [ESC]"
	right_row.add_child(_btn_menu)

	_hint_label = Label.new()
	_hint_label.visible = false
	right_row.add_child(_hint_label)


func _build_inspector_card() -> void:
	_inspector_card = PanelContainer.new()
	_inspector_card.anchor_left = 0.0
	_inspector_card.anchor_top = 1.0
	_inspector_card.anchor_right = 0.0
	_inspector_card.anchor_bottom = 1.0
	_inspector_card.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_inspector_card.offset_left = 18.0
	_inspector_card.offset_right = 464.0
	_inspector_card.offset_bottom = -18.0
	_inspector_card.custom_minimum_size = Vector2(446.0, 0.0)

	var card_style := StyleBoxFlat.new()
	card_style.bg_color = Color(0.04, 0.07, 0.11, 0.88)
	card_style.border_color = Color(0.20, 0.74, 0.76, 0.74)
	card_style.set_border_width_all(1)
	card_style.set_corner_radius_all(8)
	card_style.content_margin_left = 16
	card_style.content_margin_right = 16
	card_style.content_margin_top = 12
	card_style.content_margin_bottom = 12
	_inspector_card.add_theme_stylebox_override("panel", card_style)
	canvas.add_child(_inspector_card)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 6)
	_inspector_card.add_child(vbox)

	_inspector_title = Label.new()
	_inspector_title.add_theme_font_size_override("font_size", 19)
	_inspector_title.add_theme_color_override("font_color", Color(0.46, 0.96, 0.92))
	vbox.add_child(_inspector_title)

	_inspector_subtitle = Label.new()
	_inspector_subtitle.add_theme_font_size_override("font_size", 14)
	_inspector_subtitle.add_theme_color_override("font_color", Color(0.68, 0.84, 0.90))
	_inspector_subtitle.visible = false
	vbox.add_child(_inspector_subtitle)

	_inspector_meta = Label.new()
	_inspector_meta.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_inspector_meta.add_theme_font_size_override("font_size", 15)
	_inspector_meta.add_theme_color_override("font_color", Color(0.88, 0.93, 0.97))
	_inspector_meta.visible = false
	vbox.add_child(_inspector_meta)

	_inspector_body = Label.new()
	_inspector_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_inspector_body.add_theme_font_size_override("font_size", 14)
	_inspector_body.add_theme_color_override("font_color", Color(0.84, 0.90, 0.96))
	vbox.add_child(_inspector_body)

	_inspector_pills = HFlowContainer.new()
	_inspector_pills.add_theme_constant_override("h_separation", 6)
	_inspector_pills.add_theme_constant_override("v_separation", 5)
	_inspector_pills.visible = false
	vbox.add_child(_inspector_pills)

	_inspector_action = _make_button("Aktion", func() -> void: _on_inspector_action.call())
	_inspector_action.visible = false
	_apply_tab_style(_inspector_action, true)
	vbox.add_child(_inspector_action)


func _build_dev_panel() -> void:
	_dev_panel = PanelContainer.new()
	_dev_panel.anchor_left = 1.0
	_dev_panel.anchor_top = 0.0
	_dev_panel.anchor_right = 1.0
	_dev_panel.anchor_bottom = 0.0
	_dev_panel.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	_dev_panel.offset_top = 56.0
	_dev_panel.offset_right = -18.0
	_dev_panel.custom_minimum_size = Vector2(400.0, 0.0)
	_dev_panel.visible = false

	var st := StyleBoxFlat.new()
	st.bg_color = Color(0.03, 0.06, 0.10, 0.88)
	st.border_color = Color(0.22, 0.78, 0.80, 0.74)
	st.set_border_width_all(1)
	st.set_corner_radius_all(8)
	st.content_margin_left = 14
	st.content_margin_right = 14
	st.content_margin_top = 10
	st.content_margin_bottom = 10
	_dev_panel.add_theme_stylebox_override("panel", st)
	canvas.add_child(_dev_panel)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 4)
	_dev_panel.add_child(vbox)

	var title := Label.new()
	title.text = "DEV TELEMETRIE [F12]"
	title.add_theme_font_size_override("font_size", 13)
	title.add_theme_color_override("font_color", Color(0.46, 0.96, 0.92))
	vbox.add_child(title)

	_dev_body = Label.new()
	_dev_body.add_theme_font_size_override("font_size", 12)
	_dev_body.add_theme_color_override("font_color", Color(0.86, 0.92, 0.97))
	vbox.add_child(_dev_body)


func _build_toast_banner() -> void:
	_toast_panel = PanelContainer.new()
	_toast_panel.anchor_left = 0.5
	_toast_panel.anchor_top = 0.0
	_toast_panel.anchor_right = 0.5
	_toast_panel.anchor_bottom = 0.0
	_toast_panel.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_toast_panel.offset_top = 56.0
	_toast_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_toast_panel.visible = false

	var st := StyleBoxFlat.new()
	st.bg_color = Color(0.05, 0.10, 0.15, 0.90)
	st.border_color = Color(0.28, 0.86, 0.84, 0.82)
	st.set_border_width_all(1)
	st.set_corner_radius_all(6)
	st.content_margin_left = 14
	st.content_margin_right = 14
	st.content_margin_top = 6
	st.content_margin_bottom = 6
	_toast_panel.add_theme_stylebox_override("panel", st)
	canvas.add_child(_toast_panel)

	_toast_label = Label.new()
	_toast_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_toast_label.add_theme_font_size_override("font_size", 14)
	_toast_label.add_theme_color_override("font_color", Color(0.88, 0.98, 0.98))
	_toast_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_toast_panel.add_child(_toast_label)


func _clear_pills() -> void:
	if _inspector_pills == null:
		return
	for child in _inspector_pills.get_children():
		child.queue_free()


func _add_yield_pill(text: String, bg_col: Color, border_col: Color, font_col: Color) -> void:
	var p := PanelContainer.new()
	var st := StyleBoxFlat.new()
	st.bg_color = bg_col
	st.border_color = border_col
	st.set_border_width_all(1)
	st.set_corner_radius_all(10)
	st.content_margin_left = 9
	st.content_margin_right = 9
	st.content_margin_top = 3
	st.content_margin_bottom = 3
	p.add_theme_stylebox_override("panel", st)

	var lbl := Label.new()
	lbl.text = text
	lbl.add_theme_font_size_override("font_size", 11)
	lbl.add_theme_color_override("font_color", font_col)
	p.add_child(lbl)
	_inspector_pills.add_child(p)


func _update_time_button(mode: String, is_auto: bool = false) -> void:
	if _btn_time == null:
		return
	var icon := "☀"
	var name_txt := "Tag"
	if mode == "sunset":
		icon = "◐"
		name_txt = "Abend"
	elif mode == "night":
		icon = "☾"
		name_txt = "Nacht"
	_btn_time.text = "%s %s" % [icon, name_txt]
	_btn_time.tooltip_text = ("Tageszeit: Auto (%s) [F8]" if is_auto else "Tageszeit: %s [F8]") % name_txt
	_apply_pill_style(_btn_time, false)


func _update_season_button(mode: String, is_auto: bool = false) -> void:
	if _btn_season == null:
		return
	var icon := "☀"
	var name_txt := "Sommer"
	match mode:
		"spring":
			icon = "✿"
			name_txt = "Frühling"
		"autumn":
			icon = "❦"
			name_txt = "Herbst"
		"winter":
			icon = "❄"
			name_txt = "Winter"
	_btn_season.text = "%s %s" % [icon, name_txt]
	_btn_season.tooltip_text = ("Jahreszeit: Auto (%s) [F9]" if is_auto else "Jahreszeit: %s [F9]") % name_txt
	_apply_pill_style(_btn_season, false)


func _update_weather_button(mode: String, is_auto: bool = false) -> void:
	if _btn_weather == null:
		return
	var icon := "○"
	var name_txt := "Klar"
	var is_active := false
	match mode:
		"rain":
			icon = "☂"
			name_txt = "Schauer"
			is_active = true
		"snow":
			icon = "❄"
			name_txt = "Schnee"
			is_active = true
		"storm":
			icon = "⚡"
			name_txt = "Sturm"
			is_active = true
	_btn_weather.text = "%s %s" % [icon, name_txt]
	_btn_weather.tooltip_text = ("Wetter: Auto (%s) [F10]" if is_auto else "Wetter: %s [F10]") % name_txt
	_apply_pill_style(_btn_weather, is_active)


func _make_button(label_text: String, cb: Callable) -> Button:
	var btn := Button.new()
	btn.text = label_text
	btn.focus_mode = Control.FOCUS_NONE
	btn.add_theme_font_size_override("font_size", 14)
	btn.pressed.connect(cb)
	return btn


func _apply_tab_style(btn: Button, is_active: bool) -> void:
	var st := _style_tab_active if is_active else _style_tab_idle
	var col: Color
	if _is_surface_theme:
		col = Color(1.0, 0.98, 0.92) if is_active else Color(0.24, 0.19, 0.14)
	else:
		col = Color(0.96, 0.98, 0.96) if is_active else Color(0.76, 0.84, 0.90)
	btn.add_theme_stylebox_override("normal", st)
	btn.add_theme_stylebox_override("hover", _style_tab_active)
	btn.add_theme_stylebox_override("pressed", _style_tab_active)
	btn.add_theme_color_override("font_color", col)
	btn.add_theme_color_override("font_hover_color", Color(1.0, 0.98, 0.94))


func _apply_pill_style(btn: Button, is_active: bool) -> void:
	var st := _style_pill_active if is_active else _style_pill_idle
	var col: Color
	if _is_surface_theme:
		col = Color(1.0, 0.98, 0.92) if is_active else Color(0.24, 0.19, 0.14)
	else:
		col = Color(0.96, 0.98, 0.96) if is_active else Color(0.76, 0.84, 0.90)
	btn.add_theme_stylebox_override("normal", st)
	btn.add_theme_stylebox_override("hover", _style_pill_active)
	btn.add_theme_stylebox_override("pressed", _style_pill_active)
	btn.add_theme_color_override("font_color", col)
	btn.add_theme_color_override("font_hover_color", Color(1.0, 0.98, 0.94))


# ==============================================================================
# Civitas 1 -> UI 2.0 Bottom-Right Dock: Live Painterly Minimap + Quick-Nav + Compass Rose
# ==============================================================================

func _build_bottom_right_dock() -> void:
	_bottom_right_box = VBoxContainer.new()
	_bottom_right_box.name = "Ui2BottomRightDock"
	_bottom_right_box.set_anchors_preset(Control.PRESET_BOTTOM_RIGHT)
	_bottom_right_box.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	_bottom_right_box.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_bottom_right_box.offset_right = -16
	_bottom_right_box.offset_bottom = -16
	_bottom_right_box.alignment = BoxContainer.ALIGNMENT_END
	_bottom_right_box.add_theme_constant_override("separation", 8)
	_bottom_right_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	canvas.add_child(_bottom_right_box)

	# 1. Interactive Painterly World Minimap + Vertical 3-Zone Zoom-Scale Rail
	var top_br_row := HBoxContainer.new()
	top_br_row.alignment = BoxContainer.ALIGNMENT_END
	top_br_row.add_theme_constant_override("separation", 8)
	top_br_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_bottom_right_box.add_child(top_br_row)

	_minimap_panel = PanelContainer.new()
	_minimap_panel.name = "Ui2WorldMinimap"
	_minimap_panel.size_flags_horizontal = Control.SIZE_SHRINK_END
	top_br_row.add_child(_minimap_panel)

	var mm_holder := Control.new()
	mm_holder.custom_minimum_size = Vector2(196, 196)
	mm_holder.mouse_filter = Control.MOUSE_FILTER_STOP
	mm_holder.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	mm_holder.gui_input.connect(_on_minimap_gui_input)
	_minimap_panel.add_child(mm_holder)

	_minimap_tex_rect = TextureRect.new()
	_minimap_tex_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	_minimap_tex_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_minimap_tex_rect.stretch_mode = TextureRect.STRETCH_SCALE
	_minimap_tex_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	mm_holder.add_child(_minimap_tex_rect)

	_minimap_overlay = Control.new()
	_minimap_overlay.set_anchors_preset(Control.PRESET_FULL_RECT)
	_minimap_overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_minimap_overlay.draw.connect(_draw_minimap_overlay)
	mm_holder.add_child(_minimap_overlay)

	# Vertical 3-Zone Zoom-Scale Rail (GAL / SYS / MAP)
	_ui2_zoom_rail_panel = PanelContainer.new()
	_ui2_zoom_rail_panel.name = "Ui2ZoomScaleRail"
	_ui2_zoom_rail_panel.size_flags_vertical = Control.SIZE_SHRINK_END
	top_br_row.add_child(_ui2_zoom_rail_panel)

	var rail_vb := VBoxContainer.new()
	rail_vb.add_theme_constant_override("separation", 4)
	_ui2_zoom_rail_panel.add_child(rail_vb)

	_btn_rail_galaxy = _make_button("GAL", func() -> void: _on_layer_requested.call("galaxy"))
	_btn_rail_galaxy.tooltip_text = "Ebene 3: Galaxie [F7]"
	_btn_rail_galaxy.custom_minimum_size = Vector2(50, 34)
	_btn_rail_system = _make_button("SYS", func() -> void: _on_layer_requested.call("system"))
	_btn_rail_system.tooltip_text = "Ebene 2: Planetensystem [F6]"
	_btn_rail_system.custom_minimum_size = Vector2(50, 34)
	_btn_rail_surface = _make_button("MAP", func() -> void: _on_layer_requested.call("surface"))
	_btn_rail_surface.tooltip_text = "Ebene 1: Oberfläche [F5]"
	_btn_rail_surface.custom_minimum_size = Vector2(50, 34)
	rail_vb.add_child(_btn_rail_galaxy)
	rail_vb.add_child(_btn_rail_system)
	rail_vb.add_child(_btn_rail_surface)

	# 2. Compact Quick-Action Dock + Live Rotating Civitas 1 Compass Rose
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_END
	row.add_theme_constant_override("separation", 8)
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_bottom_right_box.add_child(row)

	_ui2_dock_panel = PanelContainer.new()
	_ui2_dock_panel.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(_ui2_dock_panel)

	var hbox := HBoxContainer.new()
	hbox.add_theme_constant_override("separation", 4)
	_ui2_dock_panel.add_child(hbox)

	_btn_undo = _make_dock_icon_btn("↺", "Rückgängig (Strg+Z)", func(): if _on_undo_clicked.is_valid(): _on_undo_clicked.call())
	_btn_redo = _make_dock_icon_btn("↻", "Wiederholen (Strg+Y)", func(): if _on_redo_clicked.is_valid(): _on_redo_clicked.call())
	_btn_zoom_out = _make_dock_icon_btn("−", "Herauszoomen", func(): if _on_zoom_step.is_valid(): _on_zoom_step.call(1.35))
	_btn_zoom_in = _make_dock_icon_btn("+", "Hineinzoomen", func(): if _on_zoom_step.is_valid(): _on_zoom_step.call(0.74))
	_btn_cam_reset = _make_dock_icon_btn("⌖", "Kamera zentrieren", func(): if _on_camera_reset.is_valid(): _on_camera_reset.call())

	hbox.add_child(_btn_undo)
	hbox.add_child(_btn_redo)
	hbox.add_child(_btn_zoom_out)
	hbox.add_child(_btn_zoom_in)
	hbox.add_child(_btn_cam_reset)

	# 3. Iconic Civitas 1 Circular Rotating Compass Rose (1-click Align North!)
	_compass_btn = Button.new()
	_compass_btn.name = "Ui2CompassRoseButton"
	_compass_btn.text = ""
	_compass_btn.tooltip_text = "Kompass — Klick richtet Kamera nach Norden aus"
	_compass_btn.custom_minimum_size = Vector2(64, 64)
	_compass_btn.focus_mode = Control.FOCUS_NONE
	_compass_btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	var c_st := StyleBoxFlat.new()
	c_st.bg_color = Color(0.06, 0.08, 0.12, 0.88)
	c_st.border_color = Color(0.84, 0.72, 0.42, 0.78)
	c_st.set_border_width_all(2)
	c_st.set_corner_radius_all(32)
	var c_hov := c_st.duplicate() as StyleBoxFlat
	c_hov.bg_color = Color(0.10, 0.16, 0.22, 0.94)
	c_hov.border_color = Color(0.38, 0.94, 0.92, 0.95)
	_compass_btn.add_theme_stylebox_override("normal", c_st)
	_compass_btn.add_theme_stylebox_override("hover", c_hov)
	_compass_btn.add_theme_stylebox_override("pressed", c_hov)
	_compass_btn.pressed.connect(func(): if _on_compass_north.is_valid(): _on_compass_north.call())
	row.add_child(_compass_btn)

	_compass_canvas = Control.new()
	_compass_canvas.set_anchors_preset(Control.PRESET_FULL_RECT)
	_compass_canvas.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_compass_canvas.draw.connect(_draw_compass_rose)
	_compass_btn.add_child(_compass_canvas)


func _make_dock_icon_btn(icon_txt: String, tip: String, cb: Callable) -> Button:
	var b := Button.new()
	b.text = icon_txt
	b.tooltip_text = tip
	b.custom_minimum_size = Vector2(38, 38)
	b.focus_mode = Control.FOCUS_NONE
	b.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	b.add_theme_font_size_override("font_size", 18)
	_apply_pill_style(b, false)
	b.pressed.connect(cb)
	return b


func rebuild_minimap(loader: RefCounted) -> void:
	if loader == null or _minimap_tex_rect == null:
		return
	var w: int = maxi(1, int(loader.width))
	var h: int = maxi(1, int(loader.height))
	var min_x := 1e9
	var max_x := -1e9
	var min_z := 1e9
	var max_z := -1e9
	for t in loader.tiles:
		var tx := float(t.get("cx", 0.0))
		var tz := float(t.get("cz", 0.0))
		min_x = minf(min_x, tx)
		max_x = maxf(max_x, tx)
		min_z = minf(min_z, tz)
		max_z = maxf(max_z, tz)
	_minimap_world_min = Vector2(min_x - 2.0, min_z - 2.0)
	_minimap_world_max = Vector2(max_x + 2.0, max_z + 2.0)

	var img := Image.create(w, h, false, Image.FORMAT_RGBA8)
	var is_mars: bool = loader.is_mars()
	var is_moon: bool = loader.is_moon()
	var is_exo: bool = (_active_planet == "kepler")
	for t in loader.tiles:
		var q := clampi(int(t.get("q", 0)), 0, w - 1)
		var r := clampi(int(t.get("r", 0)), 0, h - 1)
		var biome := str(t.get("biome", "ocean"))
		var col := _minimap_biome_color(biome, is_mars, is_moon, is_exo)
		if bool(t.get("has_river", false)) and not is_mars and not is_moon:
			col = col.lerp(Color(0.26, 0.68, 0.92), 0.55)
		img.set_pixel(q, r, col)
	_minimap_tex_rect.texture = ImageTexture.create_from_image(img)
	if _minimap_overlay:
		_minimap_overlay.queue_redraw()


func _minimap_biome_color(biome: String, is_mars: bool, is_moon: bool, is_exo: bool) -> Color:
	if is_moon:
		if biome == "volcanicCaldera" or biome == "copperCrag":
			return Color(0.32, 0.35, 0.40)
		if biome == "basaltCliffs" or biome == "rockyMesa":
			return Color(0.50, 0.53, 0.58)
		return Color(0.68, 0.71, 0.76)
	if is_mars:
		if biome == "snowGlacier":
			return Color(0.88, 0.84, 0.82)
		if biome == "geyserBasin":
			return Color(0.46, 0.20, 0.12)
		if biome == "volcanicCaldera" or biome == "basaltCliffs":
			return Color(0.54, 0.22, 0.12)
		return Color(0.78, 0.38, 0.20)
	if biome == "ocean" or biome == "deepOcean":
		return Color(0.10, 0.36, 0.52) if is_exo else Color(0.12, 0.32, 0.54)
	if biome == "coastalCove" or biome == "coralLagoon" or biome == "shellLagoon" or biome == "coralReefAtoll":
		return Color(0.22, 0.64, 0.72)
	if biome == "snowGlacier" or biome == "alpineMountain":
		return Color(0.82, 0.88, 0.94)
	if biome == "volcanicCaldera":
		return Color(0.58, 0.24, 0.18)
	if biome == "desertDunes" or biome == "rockyMesa" or biome == "saltFlats" or biome == "sandstoneCanyon":
		return Color(0.80, 0.68, 0.44)
	if biome.contains("Forest") or biome.contains("Jungle") or biome.contains("Grove") or biome.contains("Taiga"):
		return Color(0.40, 0.24, 0.66) if is_exo else Color(0.18, 0.44, 0.20)
	return Color(0.24, 0.64, 0.54) if is_exo else Color(0.42, 0.68, 0.30)


func update_camera_telemetry(yaw_rad: float, focus_xz: Vector2, undo_avail: bool, redo_avail: bool) -> void:
	_compass_yaw_rad = yaw_rad
	if absf(_compass_yaw_rad - _last_drawn_yaw) > 0.015 and is_instance_valid(_compass_canvas):
		_last_drawn_yaw = _compass_yaw_rad
		_compass_canvas.queue_redraw()
	if _btn_undo:
		_btn_undo.disabled = not undo_avail
		_btn_undo.modulate.a = 1.0 if undo_avail else 0.42
	if _btn_redo:
		_btn_redo.disabled = not redo_avail
		_btn_redo.modulate.a = 1.0 if redo_avail else 0.42
	if _active_layer == "surface" and is_instance_valid(_minimap_overlay):
		var span := (_minimap_world_max - _minimap_world_min).max(Vector2(1.0, 1.0))
		var uv := ((focus_xz - _minimap_world_min) / span).clamp(Vector2.ZERO, Vector2.ONE)
		if uv.distance_to(_last_drawn_uv) > 0.005:
			_last_drawn_uv = uv
			_minimap_focus_uv = uv
			_minimap_overlay.queue_redraw()


func _on_minimap_gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			_minimap_dragging = mb.pressed
			if mb.pressed:
				_jump_from_minimap_pos(mb.position)
	elif event is InputEventMouseMotion and _minimap_dragging:
		_jump_from_minimap_pos((event as InputEventMouseMotion).position)


func _jump_from_minimap_pos(local_pos: Vector2) -> void:
	if not _on_minimap_jump.is_valid():
		return
	var sz := _minimap_overlay.size if is_instance_valid(_minimap_overlay) else Vector2(164, 164)
	var uv := Vector2(clampf(local_pos.x / maxf(sz.x, 1.0), 0.0, 1.0), clampf(local_pos.y / maxf(sz.y, 1.0), 0.0, 1.0))
	var world_xz := _minimap_world_min + (_minimap_world_max - _minimap_world_min) * uv
	_on_minimap_jump.call(world_xz)


func _draw_minimap_overlay() -> void:
	if not is_instance_valid(_minimap_overlay):
		return
	var sz := _minimap_overlay.size
	var pt := Vector2(_minimap_focus_uv.x * sz.x, _minimap_focus_uv.y * sz.y)
	var box_s := Vector2(28.0, 20.0)
	var rect := Rect2(pt - box_s * 0.5, box_s)
	_minimap_overlay.draw_rect(rect, Color(0.32, 0.96, 0.92, 0.14), true)
	_minimap_overlay.draw_rect(rect, Color(0.96, 0.86, 0.44, 0.92), false, 1.6)
	_minimap_overlay.draw_circle(pt, 2.5, Color(0.98, 0.92, 0.56, 0.98))


func _draw_compass_rose() -> void:
	if not is_instance_valid(_compass_canvas):
		return
	var c := _compass_canvas.size * 0.5
	var r := minf(c.x, c.y) - 5.0
	# Subtle inner brass/teal dial ring
	_compass_canvas.draw_arc(c, r, 0.0, TAU, 36, Color(0.45, 0.72, 0.76, 0.35), 1.2, true)
	# Cardinal tick marks rotated by camera yaw so North points toward map North!
	var north_dir := Vector2(-sin(_compass_yaw_rad), -cos(_compass_yaw_rad))
	var east_dir := Vector2(cos(_compass_yaw_rad), -sin(_compass_yaw_rad))
	for d_vec in [east_dir, -east_dir, -north_dir]:
		_compass_canvas.draw_line(c + d_vec * (r - 4.0), c + d_vec * (r + 1.0), Color(0.68, 0.78, 0.86, 0.55), 1.3, true)
	# Crimson-Gold North Needle + Slate South Counter-Needle
	var tip_n := c + north_dir * (r - 2.0)
	var tip_s := c - north_dir * (r - 5.0)
	var side_l := c - east_dir * 4.2
	var side_r := c + east_dir * 4.2
	_compass_canvas.draw_colored_polygon(PackedVector2Array([tip_n, side_r, side_l]), Color(0.96, 0.34, 0.28, 0.96))
	_compass_canvas.draw_colored_polygon(PackedVector2Array([tip_s, side_l, side_r]), Color(0.56, 0.66, 0.76, 0.72))
	_compass_canvas.draw_circle(c, 3.0, Color(0.96, 0.84, 0.44, 1.0))


func _apply_ui2_theme(is_surface: bool) -> void:
	_is_surface_theme = is_surface

	# Dual-theme Cartographer's Glass:
	#   Surface -> Warm Parchment Frosted Glass (#F4ECE0) + Antique Brass (#AD8444) + Espresso Ink (#282018)
	#   Space   -> Deep Night-Sky Glass (#0C121E) + Antique Gold (#C8A25C) + Starlight Ivory (#F2EDE2)
	var bg_col := Color(0.95, 0.91, 0.84, 0.86) if is_surface else Color(0.05, 0.08, 0.14, 0.84)
	var border_col := Color(0.68, 0.52, 0.26, 0.82) if is_surface else Color(0.76, 0.62, 0.36, 0.66)
	var title_col := Color(0.18, 0.14, 0.10, 0.98) if is_surface else Color(0.94, 0.92, 0.86, 0.98)
	var body_col := Color(0.28, 0.23, 0.18, 0.92) if is_surface else Color(0.78, 0.84, 0.90, 0.92)

	# Update shared button styles for warm/cold glass harmony
	if is_surface:
		_style_tab_active.bg_color = Color(0.74, 0.54, 0.22, 0.94)
		_style_tab_active.border_color = Color(0.52, 0.36, 0.12, 0.95)
		_style_tab_idle.bg_color = Color(0.88, 0.83, 0.74, 0.65)
		_style_tab_idle.border_color = Color(0.68, 0.54, 0.32, 0.45)
	else:
		_style_tab_active.bg_color = Color(0.10, 0.32, 0.38, 0.92)
		_style_tab_active.border_color = Color(0.82, 0.68, 0.40, 0.92)
		_style_tab_idle.bg_color = Color(0.08, 0.12, 0.18, 0.78)
		_style_tab_idle.border_color = Color(0.32, 0.44, 0.56, 0.46)

	_style_pill_active.bg_color = _style_tab_active.bg_color
	_style_pill_active.border_color = _style_tab_active.border_color
	_style_pill_idle.bg_color = _style_tab_idle.bg_color
	_style_pill_idle.border_color = _style_tab_idle.border_color
	_style_tab_active.set_corner_radius_all(8)
	_style_tab_idle.set_corner_radius_all(8)
	_style_pill_active.set_corner_radius_all(7)
	_style_pill_idle.set_corner_radius_all(7)

	var make_glass := func(pad_x: int, pad_y: int, rad: int = 12) -> StyleBoxFlat:
		var sb := StyleBoxFlat.new()
		sb.bg_color = bg_col
		sb.border_color = border_col
		sb.set_border_width_all(1)
		sb.set_corner_radius_all(rad)
		sb.content_margin_left = pad_x
		sb.content_margin_right = pad_x
		sb.content_margin_top = pad_y
		sb.content_margin_bottom = pad_y
		sb.shadow_color = Color(0.02, 0.03, 0.05, 0.22)
		sb.shadow_size = 6
		return sb

	if _ui2_top_left_pill:
		_ui2_top_left_pill.add_theme_stylebox_override("panel", make_glass.call(10, 6, 12))
	if _ui2_top_center_pill:
		_ui2_top_center_pill.add_theme_stylebox_override("panel", make_glass.call(16, 7, 12))
	if _ui2_top_right_pill:
		_ui2_top_right_pill.add_theme_stylebox_override("panel", make_glass.call(10, 6, 12))
	if _inspector_card:
		_inspector_card.add_theme_stylebox_override("panel", make_glass.call(14, 12, 12))
	if _minimap_panel:
		_minimap_panel.add_theme_stylebox_override("panel", make_glass.call(5, 5, 11))
	if _ui2_dock_panel:
		_ui2_dock_panel.add_theme_stylebox_override("panel", make_glass.call(6, 5, 11))
	if _ui2_zoom_rail_panel:
		_ui2_zoom_rail_panel.add_theme_stylebox_override("panel", make_glass.call(5, 5, 11))
	if _toast_panel:
		_toast_panel.add_theme_stylebox_override("panel", make_glass.call(14, 6, 10))
	if _toast_label:
		_toast_label.add_theme_color_override("font_color", title_col)
	if _dev_panel:
		_dev_panel.add_theme_stylebox_override("panel", make_glass.call(14, 10, 11))
	if _dev_body:
		_dev_body.add_theme_color_override("font_color", body_col)

	if _title_label:
		_title_label.add_theme_color_override("font_color", title_col)
	if _inspector_title:
		_inspector_title.add_theme_color_override("font_color", title_col)
	if _inspector_body:
		_inspector_body.add_theme_color_override("font_color", body_col)
	if _inspector_action:
		_apply_tab_style(_inspector_action, true)
	if _btn_time:
		_btn_time.visible = is_surface
	if _btn_undo:
		_apply_pill_style(_btn_undo, false)
		_apply_pill_style(_btn_redo, false)
		_apply_pill_style(_btn_zoom_out, false)
		_apply_pill_style(_btn_zoom_in, false)
		_apply_pill_style(_btn_cam_reset, false)
	if _compass_btn:
		var c_st := StyleBoxFlat.new()
		c_st.bg_color = bg_col
		c_st.border_color = border_col
		c_st.set_border_width_all(2)
		c_st.set_corner_radius_all(32)
		var c_hov := c_st.duplicate() as StyleBoxFlat
		c_hov.border_color = Color(0.76, 0.56, 0.22, 0.98) if is_surface else Color(0.38, 0.94, 0.92, 0.95)
		_compass_btn.add_theme_stylebox_override("normal", c_st)
		_compass_btn.add_theme_stylebox_override("hover", c_hov)
		_compass_btn.add_theme_stylebox_override("pressed", c_hov)
