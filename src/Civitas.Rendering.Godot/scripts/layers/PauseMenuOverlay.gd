extends RefCounted

const CameraAndHudLayerScript := preload("res://scripts/layers/CameraAndHudLayer.gd")

# Civitas 3 — Translucent Dark-Charcoal + Teal/Gold Pause & Settings Menu Overlay ([ESC])
# Ported & adapted from Civitas 1 PauseGameMenuOverlay for pure natural-world / graphics mode
# (ZERO gameplay / settlements / save-turn clutter):
#   - Main View:     Weiterspielen [ESC], Einstellungen, Tastenbelegung, Beenden
#   - Settings View: Grafik-Stil, Fenstermodus, Tageszeit, Jahreszeit, Wetter,
#                    Kamera-Zoom/Pan-Tempo, Ambient-Lautstärke, Overlays [R]/[Y]/[G], Reset
#   - Controls View: Clean 2-column keyboard & mouse reference across all 3 zoom layers.

var canvas: CanvasLayer
var is_open: bool = false

var _backdrop: ColorRect
var _modal_panel: PanelContainer
var _main_view: VBoxContainer
var _settings_view: VBoxContainer
var _controls_view: VBoxContainer

var _context_label: Label
var _status_label: Label

# Settings controls
var _opt_style: OptionButton
var _opt_window: OptionButton
var _opt_time: OptionButton
var _opt_season: OptionButton
var _opt_weather: OptionButton
var _row_season: HBoxContainer
var _row_weather: HBoxContainer
var _slider_zoom: HSlider
var _lbl_zoom_val: Label
var _slider_pan: HSlider
var _lbl_pan_val: Label
var _slider_min_zoom: HSlider
var _lbl_min_zoom_val: Label
var _slider_exit_zoom: HSlider
var _lbl_exit_zoom_val: Label
var _slider_volume: HSlider
var _lbl_volume_val: Label
var _chk_muted: CheckBox
var _chk_resources: CheckBox
var _chk_yields: CheckBox
var _chk_grid: CheckBox

var _suppress_signals: bool = false
var _on_setting_changed: Callable
var _on_reset_settings: Callable
var _on_quit_requested: Callable
var _on_closed: Callable

var _style_btn_primary: StyleBoxFlat
var _style_btn_normal: StyleBoxFlat
var _style_btn_hover: StyleBoxFlat
var _style_btn_danger: StyleBoxFlat


func build(
	parent: Node3D,
	on_setting_changed: Callable,
	on_reset_settings: Callable,
	on_quit_requested: Callable,
	on_closed: Callable = Callable()
) -> void:
	_on_setting_changed = on_setting_changed
	_on_reset_settings = on_reset_settings
	_on_quit_requested = on_quit_requested
	_on_closed = on_closed

	canvas = CanvasLayer.new()
	canvas.name = "CivitasPauseMenuOverlay"
	canvas.layer = 25
	canvas.visible = false
	parent.add_child(canvas)

	_init_styles()

	# Dimmed translucent backdrop that absorbs mouse/scroll events while open
	_backdrop = ColorRect.new()
	_backdrop.name = "PauseBackdrop"
	_backdrop.set_anchors_preset(Control.PRESET_FULL_RECT)
	_backdrop.color = Color(0.08, 0.06, 0.04, 0.56)
	_backdrop.mouse_filter = Control.MOUSE_FILTER_STOP
	canvas.add_child(_backdrop)

	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	center.mouse_filter = Control.MOUSE_FILTER_IGNORE
	canvas.add_child(center)

	_modal_panel = PanelContainer.new()
	_modal_panel.name = "PauseModalPanel"
	_modal_panel.custom_minimum_size = Vector2(560.0, 0.0)
	_modal_panel.mouse_filter = Control.MOUSE_FILTER_STOP

	var panel_style := StyleBoxFlat.new()
	panel_style.bg_color = Color(0.95, 0.91, 0.84, 0.96)
	panel_style.border_color = Color(0.68, 0.52, 0.26, 0.92)
	panel_style.set_border_width_all(2)
	panel_style.set_corner_radius_all(14)
	panel_style.shadow_color = Color(0.06, 0.04, 0.02, 0.42)
	panel_style.shadow_size = 20
	panel_style.content_margin_left = 26
	panel_style.content_margin_right = 26
	panel_style.content_margin_top = 22
	panel_style.content_margin_bottom = 22
	_modal_panel.add_theme_stylebox_override("panel", panel_style)
	center.add_child(_modal_panel)

	var outer_vbox := VBoxContainer.new()
	outer_vbox.add_theme_constant_override("separation", 10)
	_modal_panel.add_child(outer_vbox)

	_build_main_view(outer_vbox)
	_build_settings_view(outer_vbox)
	_build_controls_view(outer_vbox)

	_status_label = Label.new()
	_status_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status_label.add_theme_font_size_override("font_size", 14)
	_status_label.add_theme_color_override("font_color", Color(0.46, 0.34, 0.16, 0.95))
	_status_label.visible = false
	outer_vbox.add_child(_status_label)


func open_menu(state: Dictionary) -> void:
	if canvas == null:
		return
	sync_state(state)
	is_open = true
	canvas.visible = true
	var initial_tab := "main"
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--pause-tab="):
			initial_tab = arg.substr("--pause-tab=".length()).strip_edges().to_lower()
	_show_subview(initial_tab if (initial_tab == "settings" or initial_tab == "controls") else "main")


func close_menu() -> void:
	if canvas == null or not is_open:
		return
	is_open = false
	canvas.visible = false
	if _on_closed.is_valid():
		_on_closed.call()


func handle_escape(state: Dictionary) -> void:
	if not is_open:
		open_menu(state)
		return
	if _settings_view.visible or _controls_view.visible:
		_show_subview("main")
	else:
		close_menu()


func sync_state(state: Dictionary) -> void:
	if _context_label == null:
		return
	_suppress_signals = true

	var layer_de := str(state.get("layer_label", "Oberfläche"))
	var world_de := str(state.get("world_label", "Erde"))
	_context_label.text = "%s  ·  %s" % [layer_de, world_de]

	var style_key := str(state.get("style", "tinyglade"))
	_opt_style.selected = 1 if style_key == "leckerbissen" else 0

	var win_mode := str(state.get("window_mode", "windowed"))
	match win_mode:
		"borderless": _opt_window.selected = 1
		"fullscreen": _opt_window.selected = 2
		_: _opt_window.selected = 0

	var time_auto := bool(state.get("time_auto", true))
	var time_mode := str(state.get("time", "day"))
	if time_auto:
		_opt_time.selected = 0
	else:
		match time_mode:
			"sunset": _opt_time.selected = 2
			"night": _opt_time.selected = 3
			_: _opt_time.selected = 1

	var has_living := bool(state.get("has_living_climate", true))
	_row_season.visible = has_living
	_row_weather.visible = has_living

	var season_auto := bool(state.get("season_auto", true))
	var season_mode := str(state.get("season", "spring"))
	if season_auto:
		_opt_season.selected = 0
	else:
		match season_mode:
			"spring": _opt_season.selected = 1
			"summer": _opt_season.selected = 2
			"autumn": _opt_season.selected = 3
			_: _opt_season.selected = 4

	var weather_auto := bool(state.get("weather_auto", true))
	var weather_mode := str(state.get("weather", "clear"))
	if weather_auto:
		_opt_weather.selected = 0
	else:
		match weather_mode:
			"clear": _opt_weather.selected = 1
			"rain": _opt_weather.selected = 2
			"snow": _opt_weather.selected = 3
			_: _opt_weather.selected = 4

	var zoom_spd := float(state.get("zoom_speed", 1.0))
	_slider_zoom.value = zoom_spd
	_lbl_zoom_val.text = "%.2f×" % zoom_spd

	var pan_spd := float(state.get("pan_speed", 1.0))
	_slider_pan.value = pan_spd
	_lbl_pan_val.text = "%.2f×" % pan_spd

	if _slider_min_zoom:
		var min_z := float(state.get("surface_min_dist", 28.0))
		_slider_min_zoom.value = min_z
		_lbl_min_zoom_val.text = "%.0f m" % min_z
	if _slider_exit_zoom:
		var exit_z := float(state.get("surface_exit_dist", 290.0))
		_slider_exit_zoom.value = exit_z
		_lbl_exit_zoom_val.text = _format_exit_zoom_label(exit_z)

	var vol_pct := float(state.get("audio_volume", 50.0))
	_slider_volume.value = vol_pct
	_lbl_volume_val.text = "%d%%" % int(roundf(vol_pct))

	_chk_muted.button_pressed = bool(state.get("audio_muted", false))
	_chk_resources.button_pressed = bool(state.get("resources_on", true))
	_chk_yields.button_pressed = bool(state.get("yields_on", false))
	_chk_grid.button_pressed = bool(state.get("grid_on", false))

	_suppress_signals = false


func show_status(msg: String) -> void:
	if _status_label == null:
		return
	_status_label.text = msg
	_status_label.visible = not msg.is_empty()


func cleanup() -> void:
	if is_instance_valid(canvas):
		canvas.queue_free()
	canvas = null


func _show_subview(view_name: String) -> void:
	_main_view.visible = (view_name == "main")
	_settings_view.visible = (view_name == "settings")
	_controls_view.visible = (view_name == "controls")
	_modal_panel.custom_minimum_size = Vector2(560.0 if view_name != "main" else 440.0, 0.0)
	_status_label.visible = false


func _emit_change(key: String, value: Variant) -> void:
	if _suppress_signals:
		return
	if _on_setting_changed.is_valid():
		_on_setting_changed.call(key, value)


static func _format_exit_zoom_label(raw_val: float) -> String:
	var clamped := clampf(raw_val, 150.0, 340.0)
	var default_exit: float = CameraAndHudLayerScript.active_default_exit_up_threshold
	if default_exit > 340.0:
		var ratio := clampf(clamped / 290.0, 0.40, 1.0)
		var pct := int(roundf(ratio * 100.0))
		var eff_m := int(roundf(default_exit * ratio))
		return "%d %% (%d m)" % [pct, eff_m]
	return "%.0f m" % clamped


func _init_styles() -> void:
	_style_btn_primary = StyleBoxFlat.new()
	_style_btn_primary.bg_color = Color(0.74, 0.54, 0.22, 0.96)
	_style_btn_primary.border_color = Color(0.52, 0.36, 0.12, 0.96)
	_style_btn_primary.set_border_width_all(1)
	_style_btn_primary.set_corner_radius_all(8)
	_style_btn_primary.content_margin_left = 14
	_style_btn_primary.content_margin_right = 14
	_style_btn_primary.content_margin_top = 9
	_style_btn_primary.content_margin_bottom = 9

	_style_btn_normal = StyleBoxFlat.new()
	_style_btn_normal.bg_color = Color(0.89, 0.84, 0.75, 0.88)
	_style_btn_normal.border_color = Color(0.68, 0.54, 0.32, 0.62)
	_style_btn_normal.set_border_width_all(1)
	_style_btn_normal.set_corner_radius_all(8)
	_style_btn_normal.content_margin_left = 14
	_style_btn_normal.content_margin_right = 14
	_style_btn_normal.content_margin_top = 9
	_style_btn_normal.content_margin_bottom = 9

	_style_btn_hover = StyleBoxFlat.new()
	_style_btn_hover.bg_color = Color(0.82, 0.64, 0.34, 0.94)
	_style_btn_hover.border_color = Color(0.56, 0.38, 0.14, 0.95)
	_style_btn_hover.set_border_width_all(1)
	_style_btn_hover.set_corner_radius_all(8)
	_style_btn_hover.content_margin_left = 14
	_style_btn_hover.content_margin_right = 14
	_style_btn_hover.content_margin_top = 9
	_style_btn_hover.content_margin_bottom = 9

	_style_btn_danger = StyleBoxFlat.new()
	_style_btn_danger.bg_color = Color(0.76, 0.34, 0.28, 0.90)
	_style_btn_danger.border_color = Color(0.54, 0.20, 0.16, 0.92)
	_style_btn_danger.set_border_width_all(1)
	_style_btn_danger.set_corner_radius_all(8)
	_style_btn_danger.content_margin_left = 14
	_style_btn_danger.content_margin_right = 14
	_style_btn_danger.content_margin_top = 9
	_style_btn_danger.content_margin_bottom = 9


func _build_main_view(parent: VBoxContainer) -> void:
	_main_view = VBoxContainer.new()
	_main_view.add_theme_constant_override("separation", 10)
	parent.add_child(_main_view)

	var title := Label.new()
	title.text = "CIVITAS 3 — PAUSE"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 28)
	title.add_theme_color_override("font_color", Color(0.24, 0.16, 0.08))
	_main_view.add_child(title)

	_context_label = Label.new()
	_context_label.text = "Oberfläche  ·  Erde"
	_context_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_context_label.add_theme_font_size_override("font_size", 18)
	_context_label.add_theme_color_override("font_color", Color(0.46, 0.36, 0.24))
	_main_view.add_child(_context_label)

	_main_view.add_child(_make_divider())

	_main_view.add_child(_make_menu_button("Weiterspielen  [ESC]", func() -> void: close_menu(), true))
	_main_view.add_child(_make_menu_button("Einstellungen (Grafik, Atmosphäre, Kamera, Audio)", func() -> void: _show_subview("settings")))
	_main_view.add_child(_make_menu_button("Tastenbelegung & Steuerung", func() -> void: _show_subview("controls")))

	_main_view.add_child(_make_divider())

	var quit_btn := _make_menu_button("Civitas 3 beenden", func() -> void:
		if _on_quit_requested.is_valid():
			_on_quit_requested.call()
	)
	quit_btn.add_theme_stylebox_override("normal", _style_btn_danger)
	quit_btn.add_theme_color_override("font_color", Color(1.0, 0.96, 0.92))
	_main_view.add_child(quit_btn)


func _build_settings_view(parent: VBoxContainer) -> void:
	_settings_view = VBoxContainer.new()
	_settings_view.visible = false
	_settings_view.add_theme_constant_override("separation", 8)
	parent.add_child(_settings_view)

	var title := Label.new()
	title.text = "EINSTELLUNGEN"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 21)
	title.add_theme_color_override("font_color", Color(0.24, 0.16, 0.08))
	_settings_view.add_child(title)

	var sub := Label.new()
	sub.text = "Änderungen wirken sofort und werden automatisch gespeichert."
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	sub.add_theme_font_size_override("font_size", 14)
	sub.add_theme_color_override("font_color", Color(0.48, 0.38, 0.26))
	_settings_view.add_child(sub)

	_settings_view.add_child(_make_divider())

	_opt_style = _add_option_row(_settings_view, "Grafik-Stil", ["Weg C (Aquarell)", "Leckerbissen"], func(idx: int) -> void:
		_emit_change("style", "leckerbissen" if idx == 1 else "tinyglade")
	)

	_opt_window = _add_option_row(_settings_view, "Fenstermodus", ["Fenster", "Randloses Vollbild", "Vollbild"], func(idx: int) -> void:
		var mode := "windowed"
		if idx == 1:
			mode = "borderless"
		elif idx == 2:
			mode = "fullscreen"
		_emit_change("window_mode", mode)
	)

	_opt_time = _add_option_row(_settings_view, "Tageszeit [F8]", ["Automatik", "Tag", "Abend", "Nacht"], func(idx: int) -> void:
		var modes := ["auto", "day", "sunset", "night"]
		_emit_change("time_mode", modes[clampi(idx, 0, modes.size() - 1)])
	)

	var s_res := _add_option_row_with_container(_settings_view, "Jahreszeit [F9]", ["Automatik (2 Min)", "Frühling", "Sommer", "Herbst", "Winter"], func(idx: int) -> void:
		var modes := ["auto", "spring", "summer", "autumn", "winter"]
		_emit_change("season_mode", modes[clampi(idx, 0, modes.size() - 1)])
	)
	_row_season = s_res[0]
	_opt_season = s_res[1]

	var w_res := _add_option_row_with_container(_settings_view, "Wetter [F10]", ["Automatik", "Klar", "Schauer", "Schnee", "Sturm"], func(idx: int) -> void:
		var modes := ["auto", "clear", "rain", "snow", "storm"]
		_emit_change("weather_mode", modes[clampi(idx, 0, modes.size() - 1)])
	)
	_row_weather = w_res[0]
	_opt_weather = w_res[1]

	_settings_view.add_child(_make_divider())

	var z_res := _add_slider_row(_settings_view, "Zoom-Geschwindigkeit", 0.5, 2.0, 0.05, 1.0, func(val: float) -> void:
		_lbl_zoom_val.text = "%.2f×" % val
		_emit_change("zoom_speed", val)
	)
	_slider_zoom = z_res[0]
	_lbl_zoom_val = z_res[1]

	var p_res := _add_slider_row(_settings_view, "Verschiebe-Tempo (Pan)", 0.5, 2.0, 0.05, 1.0, func(val: float) -> void:
		_lbl_pan_val.text = "%.2f×" % val
		_emit_change("pan_speed", val)
	)
	_slider_pan = p_res[0]
	_lbl_pan_val = p_res[1]

	var mz_res := _add_slider_row(_settings_view, "Nahzoom-Grenze (Qualität)", 18.0, 60.0, 2.0, 28.0, func(val: float) -> void:
		_lbl_min_zoom_val.text = "%.0f m" % val
		_emit_change("surface_min_dist", val)
	)
	_slider_min_zoom = mz_res[0]
	_lbl_min_zoom_val = mz_res[1]

	var ez_res := _add_slider_row(_settings_view, "Schwelle → Planetensystem", 150.0, 340.0, 10.0, 290.0, func(val: float) -> void:
		_lbl_exit_zoom_val.text = _format_exit_zoom_label(val)
		_emit_change("surface_exit_dist", val)
	)
	_slider_exit_zoom = ez_res[0]
	_lbl_exit_zoom_val = ez_res[1]

	var v_res := _add_slider_row(_settings_view, "Ambient-Lautstärke", 0.0, 100.0, 5.0, 50.0, func(val: float) -> void:
		_lbl_volume_val.text = "%d%%" % int(roundf(val))
		_emit_change("audio_volume", val)
	)
	_slider_volume = v_res[0]
	_lbl_volume_val = v_res[1]

	_chk_muted = _add_checkbox_row(_settings_view, "Audio stummschalten [M]", false, func(pressed: bool) -> void:
		_emit_change("audio_muted", pressed)
	)

	_settings_view.add_child(_make_divider())

	var ov_box := HBoxContainer.new()
	ov_box.add_theme_constant_override("separation", 14)
	_settings_view.add_child(ov_box)
	_chk_resources = _make_inline_checkbox("Ressourcen [R]", true, func(p: bool) -> void: _emit_change("resources_on", p))
	_chk_yields = _make_inline_checkbox("Erträge [Y]", false, func(p: bool) -> void: _emit_change("yields_on", p))
	_chk_grid = _make_inline_checkbox("Hex-Gitter [G]", false, func(p: bool) -> void: _emit_change("grid_on", p))
	ov_box.add_child(_chk_resources)
	ov_box.add_child(_chk_yields)
	ov_box.add_child(_chk_grid)

	_settings_view.add_child(_make_divider())

	var footer := HBoxContainer.new()
	footer.add_theme_constant_override("separation", 10)
	_settings_view.add_child(footer)

	var reset_btn := _make_menu_button("Zurücksetzen", func() -> void:
		if _on_reset_settings.is_valid():
			_on_reset_settings.call()
		show_status("Standardeinstellungen wiederhergestellt.")
	)
	reset_btn.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var back_btn := _make_menu_button("Zurück", func() -> void: _show_subview("main"), true)
	back_btn.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	footer.add_child(reset_btn)
	footer.add_child(back_btn)


func _build_controls_view(parent: VBoxContainer) -> void:
	_controls_view = VBoxContainer.new()
	_controls_view.visible = false
	_controls_view.add_theme_constant_override("separation", 8)
	parent.add_child(_controls_view)

	var title := Label.new()
	title.text = "TASTENBELEGUNG & STEUERUNG"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 21)
	title.add_theme_color_override("font_color", Color(0.24, 0.16, 0.08))
	_controls_view.add_child(title)

	_controls_view.add_child(_make_divider())

	var rows := [
		["LMB / RMB ziehen", "Kamera drehen & kippen (Orbit)"],
		["Shift+LMB · MMB · WASD", "Karte verschieben (alle 3 Ebenen)"],
		["Q / E", "Kamera sanft rotieren"],
		["Mausrad", "Nahtloser Zoom-to-Mouse über alle Ebenen"],
		["F5 / F6 / F7", "Oberfläche · Planetensystem · Galaxie"],
		["F8 / F9 / F10", "Tageszeit · Jahreszeit · Wetter"],
		["R / Y / G", "Ressourcen · Erträge · Gitter/Bahnen/Linien"],
		["H / F12", "HUD ausblenden · Dev-Telemetrie"],
		["M / Strg+Z / Strg+Y", "Audio stumm · Rückgängig · Wiederholen"],
		["ESC", "Pause- & Einstellungsmenü"],
	]
	for pair in rows:
		var hb := HBoxContainer.new()
		var k_lbl := Label.new()
		k_lbl.text = str(pair[0])
		k_lbl.custom_minimum_size = Vector2(210.0, 0.0)
		k_lbl.add_theme_font_size_override("font_size", 15)
		k_lbl.add_theme_color_override("font_color", Color(0.56, 0.36, 0.10))
		var v_lbl := Label.new()
		v_lbl.text = str(pair[1])
		v_lbl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		v_lbl.add_theme_font_size_override("font_size", 15)
		v_lbl.add_theme_color_override("font_color", Color(0.22, 0.18, 0.13))
		hb.add_child(k_lbl)
		hb.add_child(v_lbl)
		_controls_view.add_child(hb)

	_controls_view.add_child(_make_divider())
	_controls_view.add_child(_make_menu_button("Zurück", func() -> void: _show_subview("main"), true))


func _make_divider() -> ColorRect:
	var d := ColorRect.new()
	d.custom_minimum_size = Vector2(0.0, 1.0)
	d.color = Color(0.68, 0.52, 0.26, 0.45)
	return d


func _make_menu_button(text: String, cb: Callable, primary: bool = false) -> Button:
	var b := Button.new()
	b.text = text
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_size_override("font_size", 18)
	b.add_theme_color_override("font_color", Color(1.0, 0.98, 0.92) if primary else Color(0.22, 0.16, 0.10))
	b.add_theme_color_override("font_hover_color", Color(1.0, 0.98, 0.92))
	b.add_theme_stylebox_override("normal", _style_btn_primary if primary else _style_btn_normal)
	b.add_theme_stylebox_override("hover", _style_btn_hover)
	b.add_theme_stylebox_override("pressed", _style_btn_primary)
	b.pressed.connect(cb)
	return b


func _add_option_row(parent: VBoxContainer, label_text: String, items: Array, on_selected: Callable) -> OptionButton:
	var res := _add_option_row_with_container(parent, label_text, items, on_selected)
	return res[1] as OptionButton


func _add_option_row_with_container(parent: VBoxContainer, label_text: String, items: Array, on_selected: Callable) -> Array:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	var lbl := Label.new()
	lbl.text = label_text
	lbl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lbl.add_theme_font_size_override("font_size", 17)
	lbl.add_theme_color_override("font_color", Color(0.22, 0.18, 0.13))
	var opt := OptionButton.new()
	opt.custom_minimum_size = Vector2(230.0, 34.0)
	opt.focus_mode = Control.FOCUS_NONE
	opt.add_theme_font_size_override("font_size", 17)
	opt.add_theme_color_override("font_color", Color(0.20, 0.15, 0.10))
	opt.add_theme_stylebox_override("normal", _style_btn_normal)
	opt.add_theme_stylebox_override("hover", _style_btn_hover)
	for item in items:
		opt.add_item(str(item))
	opt.item_selected.connect(on_selected)
	row.add_child(lbl)
	row.add_child(opt)
	parent.add_child(row)
	return [row, opt]


func _add_slider_row(parent: VBoxContainer, label_text: String, min_v: float, max_v: float, step_v: float, init_v: float, on_changed: Callable) -> Array:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	var lbl := Label.new()
	lbl.text = label_text
	lbl.custom_minimum_size = Vector2(205.0, 0.0)
	lbl.add_theme_font_size_override("font_size", 17)
	lbl.add_theme_color_override("font_color", Color(0.22, 0.18, 0.13))

	var slider := HSlider.new()
	slider.min_value = min_v
	slider.max_value = max_v
	slider.step = step_v
	slider.value = init_v
	slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	slider.focus_mode = Control.FOCUS_NONE
	slider.value_changed.connect(on_changed)

	var val_lbl := Label.new()
	val_lbl.custom_minimum_size = Vector2(118.0, 0.0)
	val_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	val_lbl.add_theme_font_size_override("font_size", 15)
	val_lbl.add_theme_color_override("font_color", Color(0.56, 0.36, 0.10))

	row.add_child(lbl)
	row.add_child(slider)
	row.add_child(val_lbl)
	parent.add_child(row)
	return [slider, val_lbl]


func _add_checkbox_row(parent: VBoxContainer, label_text: String, init_val: bool, on_toggled: Callable) -> CheckBox:
	var chk := _make_inline_checkbox(label_text, init_val, on_toggled)
	parent.add_child(chk)
	return chk


func _make_inline_checkbox(label_text: String, init_val: bool, on_toggled: Callable) -> CheckBox:
	var chk := CheckBox.new()
	chk.text = label_text
	chk.button_pressed = init_val
	chk.focus_mode = Control.FOCUS_NONE
	chk.add_theme_font_size_override("font_size", 17)
	chk.add_theme_color_override("font_color", Color(0.22, 0.18, 0.13))
	chk.add_theme_color_override("font_hover_color", Color(0.46, 0.30, 0.10))
	chk.add_theme_color_override("font_pressed_color", Color(0.22, 0.18, 0.13))
	chk.toggled.connect(on_toggled)
	return chk
