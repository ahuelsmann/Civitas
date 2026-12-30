extends RefCounted

# Civitas #114 — Minimal Sleek Translucent Dark-Charcoal + Teal-Cyan 3-Zoom-Layer HUD
# Strictly scoped to the 3 map zoom layers with ZERO settlements, ZERO buildings, ZERO units:
#   - Top bar: 3-Layer Zoom Tabs ([F5] Oberfläche · [F6] Planetensystem · [F7] Galaxie),
#              active planet/system title, Surface-only Planet Toggle (Erde / Kepler-442b) + [G] Hex Grid,
#              and minimal 1-line camera controls hint.
#   - Bottom-left: Compact context inspector card (Hex biome on Surface, Planet + "Oberfläche betreten"
#                  in System, Star/Wormhole + "System öffnen" in Galaxy).

var canvas: CanvasLayer

var _tab_surface: Button
var _tab_system: Button
var _tab_galaxy: Button
var _title_label: Label
var _surface_tools_box: HBoxContainer
var _btn_earth: Button
var _btn_kepler: Button
var _btn_grid: Button
var _hint_label: Label

var _inspector_title: Label
var _inspector_body: Label
var _inspector_action: Button

var _style_tab_active: StyleBoxFlat
var _style_tab_idle: StyleBoxFlat
var _style_pill_active: StyleBoxFlat
var _style_pill_idle: StyleBoxFlat

var _active_layer: String = "surface"
var _active_planet: String = "earth"
var _hex_grid_on: bool = false

var _on_layer_requested: Callable
var _on_planet_requested: Callable
var _on_grid_toggled: Callable
var _on_inspector_action: Callable


func build(
	parent: Node3D,
	on_layer_requested: Callable,
	on_planet_requested: Callable,
	on_grid_toggled: Callable,
	on_inspector_action: Callable
) -> void:
	_on_layer_requested = on_layer_requested
	_on_planet_requested = on_planet_requested
	_on_grid_toggled = on_grid_toggled
	_on_inspector_action = on_inspector_action

	canvas = CanvasLayer.new()
	canvas.name = "CivitasMinimalZoomHud"
	canvas.layer = 10
	parent.add_child(canvas)

	_init_styles()
	_build_top_bar()
	_build_inspector_card()


func set_layer_state(layer_key: String, planet_key: String, title_text: String, hex_grid_on: bool) -> void:
	_active_layer = layer_key
	_active_planet = planet_key
	_hex_grid_on = hex_grid_on

	_apply_tab_style(_tab_surface, layer_key == "surface")
	_apply_tab_style(_tab_system, layer_key == "system")
	_apply_tab_style(_tab_galaxy, layer_key == "galaxy")

	_title_label.text = title_text
	_surface_tools_box.visible = (layer_key == "surface")

	_apply_pill_style(_btn_earth, planet_key == "earth")
	_apply_pill_style(_btn_kepler, planet_key == "kepler")
	_apply_pill_style(_btn_grid, hex_grid_on)
	_btn_grid.text = "[G] Hex-Gitter: AN" if hex_grid_on else "[G] Hex-Gitter: AUS"

	match layer_key:
		"surface":
			_hint_label.text = "LMB Orbit · Scroll Zoom · WASD Pan · Klick Hex"
		"system":
			_hint_label.text = "LMB Orbit · Scroll Zoom · Klick Planet · Doppelklick Landen"
		"galaxy":
			_hint_label.text = "LMB Orbit · Shift+LMB Pan · Scroll Zoom · Klick System"


func set_inspector(title_text: String, body_text: String, action_text: String = "") -> void:
	if _inspector_title == null:
		return
	_inspector_title.text = title_text
	_inspector_body.text = body_text
	if action_text.is_empty():
		_inspector_action.visible = false
	else:
		_inspector_action.text = action_text
		_inspector_action.visible = true


func set_visible(vis: bool) -> void:
	if canvas:
		canvas.visible = vis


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
	_style_pill_active.content_margin_left = 10
	_style_pill_active.content_margin_right = 10
	_style_pill_active.content_margin_top = 4
	_style_pill_active.content_margin_bottom = 4

	_style_pill_idle = _style_tab_idle.duplicate() as StyleBoxFlat
	_style_pill_idle.content_margin_left = 10
	_style_pill_idle.content_margin_right = 10
	_style_pill_idle.content_margin_top = 4
	_style_pill_idle.content_margin_bottom = 4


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
	hbox.add_theme_constant_override("separation", 10)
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

	# Surface-only quick Planet Toggle (Erde / Kepler-442b) + [G] Hex Grid toggle
	_surface_tools_box = HBoxContainer.new()
	_surface_tools_box.add_theme_constant_override("separation", 6)
	hbox.add_child(_surface_tools_box)

	_btn_earth = _make_button("Erde", func() -> void: _on_planet_requested.call("earth"))
	_btn_kepler = _make_button("Kepler-442b", func() -> void: _on_planet_requested.call("kepler"))
	_btn_grid = _make_button("[G] Hex-Gitter: AUS", func() -> void: _on_grid_toggled.call())
	_surface_tools_box.add_child(_btn_earth)
	_surface_tools_box.add_child(_btn_kepler)
	_surface_tools_box.add_child(_btn_grid)

	# Top-right minimal 1-line camera controls hint
	_hint_label = Label.new()
	_hint_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_hint_label.add_theme_font_size_override("font_size", 12)
	_hint_label.add_theme_color_override("font_color", Color(0.64, 0.78, 0.86, 0.88))
	hbox.add_child(_hint_label)


func _build_inspector_card() -> void:
	var card := PanelContainer.new()
	card.anchor_left = 0.0
	card.anchor_top = 1.0
	card.anchor_right = 0.0
	card.anchor_bottom = 1.0
	card.offset_left = 18.0
	card.offset_top = -132.0
	card.offset_right = 376.0
	card.offset_bottom = -18.0

	var card_style := StyleBoxFlat.new()
	card_style.bg_color = Color(0.04, 0.07, 0.11, 0.84)
	card_style.border_color = Color(0.20, 0.72, 0.74, 0.68)
	card_style.set_border_width_all(1)
	card_style.set_corner_radius_all(7)
	card_style.content_margin_left = 14
	card_style.content_margin_right = 14
	card_style.content_margin_top = 10
	card_style.content_margin_bottom = 10
	card.add_theme_stylebox_override("panel", card_style)
	canvas.add_child(card)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 5)
	card.add_child(vbox)

	_inspector_title = Label.new()
	_inspector_title.add_theme_font_size_override("font_size", 14)
	_inspector_title.add_theme_color_override("font_color", Color(0.44, 0.96, 0.92))
	vbox.add_child(_inspector_title)

	_inspector_body = Label.new()
	_inspector_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_inspector_body.add_theme_font_size_override("font_size", 12)
	_inspector_body.add_theme_color_override("font_color", Color(0.84, 0.90, 0.96))
	vbox.add_child(_inspector_body)

	_inspector_action = _make_button("Aktion", func() -> void: _on_inspector_action.call())
	_inspector_action.visible = false
	_apply_tab_style(_inspector_action, true)
	vbox.add_child(_inspector_action)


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
