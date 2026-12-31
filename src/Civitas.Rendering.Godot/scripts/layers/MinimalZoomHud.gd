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
	_build_dev_panel()
	_build_toast_banner()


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

	_apply_tab_style(_tab_surface, layer_key == "surface")
	_apply_tab_style(_tab_system, layer_key == "system")
	_apply_tab_style(_tab_galaxy, layer_key == "galaxy")

	_title_label.text = title_text
	_surface_tools_box.visible = (layer_key == "surface")

	_apply_pill_style(_btn_earth, planet_key == "earth")
	if _btn_moon:
		_apply_pill_style(_btn_moon, planet_key == "moon")
	_apply_pill_style(_btn_mars, planet_key == "mars")
	_apply_pill_style(_btn_kepler, planet_key == "kepler")
	_apply_pill_style(_btn_grid, hex_grid_on)
	match layer_key:
		"system":
			_btn_grid.text = "[G] Bahnen: AN" if hex_grid_on else "[G] Bahnen: AUS"
		"galaxy":
			_btn_grid.text = "[G] Linien: AN" if hex_grid_on else "[G] Linien: AUS"
		_:
			_btn_grid.text = "[G] Gitter: AN" if hex_grid_on else "[G] Gitter: AUS"
	if _btn_resources:
		_btn_resources.visible = (layer_key == "surface")
		_btn_resources.text = "[R] Ress.: AN" if resources_on else "[R] Ress.: AUS"
		_apply_pill_style(_btn_resources, resources_on)
	if _btn_yields:
		_btn_yields.visible = (layer_key == "surface")
		_btn_yields.text = "[Y] Erträge: AN" if yields_on else "[Y] Erträge: AUS"
		_apply_pill_style(_btn_yields, yields_on)
	_update_time_button(time_mode, time_auto)
	_update_season_button(season_mode, season_auto)
	_update_weather_button(weather_mode, weather_auto)
	if _btn_season:
		_btn_season.visible = (planet_key != "mars" and planet_key != "moon" and planet_key != "europa" and planet_key != "titan")
	if _btn_weather:
		_btn_weather.visible = (planet_key != "mars" and planet_key != "moon" and planet_key != "europa" and planet_key != "titan")
	if _btn_dev:
		_apply_pill_style(_btn_dev, _dev_visible)

	match layer_key:
		"surface":
			_hint_label.visible = false
		"system":
			_hint_label.visible = true
			_hint_label.text = "LMB Orbit · Shift+LMB/MMB/WASD Pan · Scroll Zoom"
		"galaxy":
			_hint_label.visible = true
			_hint_label.text = "LMB Orbit · Shift+LMB/MMB/WASD Pan · Scroll Zoom"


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
	var res_col := Color(0.62, 0.72, 0.80, 0.85) if res_de == "Keine" else Color(0.92, 0.96, 0.99, 1.0)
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
		_btn_audio.text = "[M] Audio: AUS" if muted else "[M] Audio: AN"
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
	_style_tab_active.content_margin_left = 12
	_style_tab_active.content_margin_right = 12
	_style_tab_active.content_margin_top = 5
	_style_tab_active.content_margin_bottom = 5

	_style_tab_idle = StyleBoxFlat.new()
	_style_tab_idle.bg_color = Color(0.08, 0.11, 0.16, 0.78)
	_style_tab_idle.border_color = Color(0.26, 0.38, 0.48, 0.48)
	_style_tab_idle.set_border_width_all(1)
	_style_tab_idle.set_corner_radius_all(5)
	_style_tab_idle.content_margin_left = 12
	_style_tab_idle.content_margin_right = 12
	_style_tab_idle.content_margin_top = 5
	_style_tab_idle.content_margin_bottom = 5

	_style_pill_active = _style_tab_active.duplicate() as StyleBoxFlat
	_style_pill_active.content_margin_left = 8
	_style_pill_active.content_margin_right = 8
	_style_pill_active.content_margin_top = 4
	_style_pill_active.content_margin_bottom = 4

	_style_pill_idle = _style_tab_idle.duplicate() as StyleBoxFlat
	_style_pill_idle.content_margin_left = 8
	_style_pill_idle.content_margin_right = 8
	_style_pill_idle.content_margin_top = 4
	_style_pill_idle.content_margin_bottom = 4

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
	var bar := PanelContainer.new()
	bar.anchor_left = 0.0
	bar.anchor_top = 0.0
	bar.anchor_right = 1.0
	bar.anchor_bottom = 0.0
	bar.offset_left = 0.0
	bar.offset_top = 0.0
	bar.offset_right = 0.0
	bar.offset_bottom = 46.0

	var bar_style := StyleBoxFlat.new()
	bar_style.bg_color = Color(0.04, 0.06, 0.10, 0.84)
	bar_style.border_color = Color(0.18, 0.64, 0.68, 0.62)
	bar_style.border_width_bottom = 1
	bar_style.content_margin_left = 16
	bar_style.content_margin_right = 16
	bar_style.content_margin_top = 6
	bar_style.content_margin_bottom = 6
	bar.add_theme_stylebox_override("panel", bar_style)
	canvas.add_child(bar)

	var hbox := HBoxContainer.new()
	hbox.add_theme_constant_override("separation", 6)
	bar.add_child(hbox)

	# 3-Layer Zoom Tabs
	_tab_surface = _make_button("[F5] Oberfläche", func() -> void: _on_layer_requested.call("surface"))
	_tab_system = _make_button("[F6] Planetensystem", func() -> void: _on_layer_requested.call("system"))
	_tab_galaxy = _make_button("[F7] Galaxie", func() -> void: _on_layer_requested.call("galaxy"))
	hbox.add_child(_tab_surface)
	hbox.add_child(_tab_system)
	hbox.add_child(_tab_galaxy)

	# Center active system/planet title
	_title_label = Label.new()
	_title_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_title_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_title_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_title_label.add_theme_font_size_override("font_size", 14)
	_title_label.add_theme_color_override("font_color", Color(0.84, 0.96, 0.98))
	hbox.add_child(_title_label)

	# Surface-only quick Planet Toggle + [F8] Time-of-Day + [G] Hex Grid toggle
	_surface_tools_box = HBoxContainer.new()
	_surface_tools_box.add_theme_constant_override("separation", 6)
	hbox.add_child(_surface_tools_box)

	_btn_earth = _make_button("Erde", func() -> void: _on_planet_requested.call("earth"))
	_btn_moon = _make_button("Mond", func() -> void: _on_planet_requested.call("moon"))
	_btn_mars = _make_button("Mars", func() -> void: _on_planet_requested.call("mars"))
	_btn_kepler = _make_button("Kepler-442b", func() -> void: _on_planet_requested.call("kepler"))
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
	_surface_tools_box.add_child(_btn_earth)
	_surface_tools_box.add_child(_btn_moon)
	_surface_tools_box.add_child(_btn_mars)
	_surface_tools_box.add_child(_btn_kepler)
	_surface_tools_box.add_child(_btn_time)
	_surface_tools_box.add_child(_btn_season)
	_surface_tools_box.add_child(_btn_weather)

	# Layer-aware [G] overlay toggle (Hex-Gitter / Planetenbahnen / Sternen-Linien)
	_btn_grid = _make_button("[G] Hex-Gitter: AUS", func() -> void: _on_grid_toggled.call())
	hbox.add_child(_btn_grid)

	# Surface-only [R] Resource Medallions & [Y] Hex Yields toggles
	_btn_resources = _make_button("[R] Ressourcen: AN", func() -> void:
		if _on_resources_toggled.is_valid():
			_on_resources_toggled.call()
	)
	_apply_pill_style(_btn_resources, _resources_on)
	hbox.add_child(_btn_resources)

	_btn_yields = _make_button("[Y] Erträge: AUS", func() -> void:
		if _on_yields_toggled.is_valid():
			_on_yields_toggled.call()
	)
	_apply_pill_style(_btn_yields, _yields_on)
	hbox.add_child(_btn_yields)

	# Quick [M] Audio mute toggle
	_btn_audio = _make_button("[M] Audio: AN", func() -> void:
		if _on_audio_toggled.is_valid():
			_on_audio_toggled.call()
	)
	_apply_pill_style(_btn_audio, not _audio_muted)
	hbox.add_child(_btn_audio)

	# Top-right [F12] Dev toggle + [ESC] Menü + minimal 1-line camera controls hint
	_btn_dev = _make_button("[F12] Dev", func() -> void:
		if _on_dev_toggled.is_valid():
			_on_dev_toggled.call()
	)
	_apply_pill_style(_btn_dev, false)
	hbox.add_child(_btn_dev)

	_btn_menu = _make_button("[ESC] Menü", func() -> void:
		if _on_menu_requested.is_valid():
			_on_menu_requested.call()
	)
	_apply_pill_style(_btn_menu, false)
	hbox.add_child(_btn_menu)

	_hint_label = Label.new()
	_hint_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_hint_label.add_theme_font_size_override("font_size", 12)
	_hint_label.add_theme_color_override("font_color", Color(0.64, 0.78, 0.86, 0.88))
	hbox.add_child(_hint_label)


func _build_inspector_card() -> void:
	_inspector_card = PanelContainer.new()
	_inspector_card.anchor_left = 0.0
	_inspector_card.anchor_top = 1.0
	_inspector_card.anchor_right = 0.0
	_inspector_card.anchor_bottom = 1.0
	_inspector_card.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_inspector_card.offset_left = 18.0
	_inspector_card.offset_right = 412.0
	_inspector_card.offset_bottom = -18.0
	_inspector_card.custom_minimum_size = Vector2(394.0, 0.0)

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
	_inspector_title.add_theme_font_size_override("font_size", 16)
	_inspector_title.add_theme_color_override("font_color", Color(0.46, 0.96, 0.92))
	vbox.add_child(_inspector_title)

	_inspector_subtitle = Label.new()
	_inspector_subtitle.add_theme_font_size_override("font_size", 12)
	_inspector_subtitle.add_theme_color_override("font_color", Color(0.68, 0.84, 0.90))
	_inspector_subtitle.visible = false
	vbox.add_child(_inspector_subtitle)

	_inspector_meta = Label.new()
	_inspector_meta.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_inspector_meta.add_theme_font_size_override("font_size", 12)
	_inspector_meta.add_theme_color_override("font_color", Color(0.88, 0.93, 0.97))
	_inspector_meta.visible = false
	vbox.add_child(_inspector_meta)

	_inspector_body = Label.new()
	_inspector_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_inspector_body.add_theme_font_size_override("font_size", 12)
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
	_toast_label.add_theme_font_size_override("font_size", 12)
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
	var st := _style_time_day
	var col := Color(1.00, 0.95, 0.78)
	var name_txt := "Tag"
	if mode == "sunset":
		st = _style_time_sunset
		col = Color(1.00, 0.88, 0.78)
		name_txt = "Abend"
	elif mode == "night":
		st = _style_time_night
		col = Color(0.84, 0.94, 1.00)
		name_txt = "Nacht"
	_btn_time.text = ("[F8] Auto: %s" if is_auto else "[F8] %s") % name_txt
	_btn_time.add_theme_stylebox_override("normal", st)
	_btn_time.add_theme_stylebox_override("hover", st)
	_btn_time.add_theme_stylebox_override("pressed", st)
	_btn_time.add_theme_color_override("font_color", col)
	_btn_time.add_theme_color_override("font_hover_color", Color(1.0, 1.0, 1.0))


func _update_season_button(mode: String, is_auto: bool = false) -> void:
	if _btn_season == null:
		return
	var st := _style_season_summer
	var col := Color(0.96, 0.98, 0.78)
	var name_txt := "Sommer"
	match mode:
		"spring":
			st = _style_season_spring
			col = Color(0.84, 1.00, 0.88)
			name_txt = "Frühling"
		"autumn":
			st = _style_season_autumn
			col = Color(1.00, 0.88, 0.74)
			name_txt = "Herbst"
		"winter":
			st = _style_season_winter
			col = Color(0.88, 0.96, 1.00)
			name_txt = "Winter"
	_btn_season.text = ("[F9] Auto: %s" if is_auto else "[F9] %s") % name_txt
	_btn_season.add_theme_stylebox_override("normal", st)
	_btn_season.add_theme_stylebox_override("hover", st)
	_btn_season.add_theme_stylebox_override("pressed", st)
	_btn_season.add_theme_color_override("font_color", col)
	_btn_season.add_theme_color_override("font_hover_color", Color(1.0, 1.0, 1.0))


func _update_weather_button(mode: String, is_auto: bool = false) -> void:
	if _btn_weather == null:
		return
	var st := _style_weather_clear
	var col := Color(0.76, 0.86, 0.94)
	var name_txt := "Klar"
	match mode:
		"rain":
			st = _style_weather_active
			col = Color(0.86, 0.95, 1.00)
			name_txt = "Schauer"
		"snow":
			st = _style_weather_active
			col = Color(0.92, 0.97, 1.00)
			name_txt = "Schnee"
		"storm":
			st = _style_weather_active
			col = Color(0.96, 0.90, 1.00)
			name_txt = "Sturm"
	_btn_weather.text = ("[F10] Auto: %s" if is_auto else "[F10] %s") % name_txt
	_btn_weather.add_theme_stylebox_override("normal", st)
	_btn_weather.add_theme_stylebox_override("hover", _style_weather_active)
	_btn_weather.add_theme_stylebox_override("pressed", _style_weather_active)
	_btn_weather.add_theme_color_override("font_color", col)
	_btn_weather.add_theme_color_override("font_hover_color", Color(1.0, 1.0, 1.0))


func _make_button(label_text: String, cb: Callable) -> Button:
	var btn := Button.new()
	btn.text = label_text
	btn.focus_mode = Control.FOCUS_NONE
	btn.add_theme_font_size_override("font_size", 12)
	btn.pressed.connect(cb)
	return btn


func _apply_tab_style(btn: Button, is_active: bool) -> void:
	var st := _style_tab_active if is_active else _style_tab_idle
	var col := Color(0.88, 1.0, 0.98) if is_active else Color(0.70, 0.80, 0.88)
	btn.add_theme_stylebox_override("normal", st)
	btn.add_theme_stylebox_override("hover", _style_tab_active)
	btn.add_theme_stylebox_override("pressed", _style_tab_active)
	btn.add_theme_color_override("font_color", col)
	btn.add_theme_color_override("font_hover_color", Color(0.96, 1.0, 1.0))


func _apply_pill_style(btn: Button, is_active: bool) -> void:
	var st := _style_pill_active if is_active else _style_pill_idle
	var col := Color(0.88, 1.0, 0.98) if is_active else Color(0.72, 0.82, 0.90)
	btn.add_theme_stylebox_override("normal", st)
	btn.add_theme_stylebox_override("hover", _style_pill_active)
	btn.add_theme_stylebox_override("pressed", _style_pill_active)
	btn.add_theme_color_override("font_color", col)
	btn.add_theme_color_override("font_hover_color", Color(0.96, 1.0, 1.0))
