extends RefCounted

# Civitas #127 — 4X Readability: Sleek Toggleable [R] Resource Medallions Overlay
# Projects crisp, category-colored circular Dark-Charcoal/Teal medallions onto every Surface hex
# carrying a natural resource (Erde, Kepler-442b, Mars, Mond):
#   - Gold/Amber rim:  Luxury & Precious Metals (Gold, Silber, Diamanten, Wein, Perlen, Seide, Bernstein, Jade, Trüffel, Marmor)
#   - Cyan/Steel rim:  Strategic & Mineral (Kohle, Öl, Kupfer, Obsidian, Salz, Elfenbein)
#   - Emerald/Wheat:   Food & Agricultural (Weizen, Fisch, Thunfisch, Krebse, Baumwolle, Tee, Kaffee, Kakao, Gewürze, Honig)
# Clicking a medallion selects that hex cleanly. Zooming closer (< 75m) reveals a compact German name pill.

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

const MEDALLION_SIZE := 26.0
const LABEL_ZOOM_THRESHOLD := 75.0
const TOP_BAR_SAFE_Y := 52.0
const INSPECTOR_SAFE_X := 424.0
const INSPECTOR_SAFE_Y_OFFSET := 135.0

const CATEGORY_GOLD := "gold"
const CATEGORY_STRATEGIC := "strategic"
const CATEGORY_FOOD := "food"

const RESOURCE_META := {
	"gold": ["Au", CATEGORY_GOLD],
	"goldOre": ["Au", CATEGORY_GOLD],
	"silver": ["Ag", CATEGORY_GOLD],
	"diamonds": ["♦", CATEGORY_GOLD],
	"wine": ["Wn", CATEGORY_GOLD],
	"wildWine": ["Wn", CATEGORY_GOLD],
	"pearls": ["Pe", CATEGORY_GOLD],
	"silk": ["Sd", CATEGORY_GOLD],
	"amber": ["Be", CATEGORY_GOLD],
	"jade": ["Jd", CATEGORY_GOLD],
	"truffles": ["Tr", CATEGORY_GOLD],
	"marble": ["Ma", CATEGORY_GOLD],

	"coal": ["C", CATEGORY_STRATEGIC],
	"oil": ["Öl", CATEGORY_STRATEGIC],
	"copper": ["Cu", CATEGORY_STRATEGIC],
	"copperIron": ["Cu", CATEGORY_STRATEGIC],
	"obsidian": ["Ob", CATEGORY_STRATEGIC],
	"salt": ["Na", CATEGORY_STRATEGIC],
	"ivory": ["El", CATEGORY_STRATEGIC],

	"wildWheat": ["Wz", CATEGORY_FOOD],
	"fishShoal": ["Fi", CATEGORY_FOOD],
	"coralFish": ["Fi", CATEGORY_FOOD],
	"tuna": ["Th", CATEGORY_FOOD],
	"crabs": ["Kr", CATEGORY_FOOD],
	"cotton": ["Bw", CATEGORY_FOOD],
	"tea": ["Te", CATEGORY_FOOD],
	"coffee": ["Kf", CATEGORY_FOOD],
	"cocoa": ["Kk", CATEGORY_FOOD],
	"spices": ["Gw", CATEGORY_FOOD],
	"honey": ["Ho", CATEGORY_FOOD],
}

var canvas: CanvasLayer
var enabled: bool = true

var _layer_active: bool = true
var _entries: Array[Dictionary] = []
var _selected_qr: Vector2i = Vector2i(-9999, -9999)
var _on_tile_clicked: Callable

var _styles_normal: Dictionary = {}
var _styles_hover: Dictionary = {}
var _styles_selected: Dictionary = {}
var _style_label_bg: StyleBoxFlat
var _category_text_colors: Dictionary = {}


func build(parent: Node3D, loader: BlueprintLoader, on_tile_clicked: Callable) -> void:
	cleanup()
	_on_tile_clicked = on_tile_clicked
	_init_styles()

	canvas = CanvasLayer.new()
	canvas.name = "CivitasResourceMedallionOverlay"
	canvas.layer = 8
	canvas.visible = enabled and _layer_active
	parent.add_child(canvas)

	_rebuild_entries(loader)


func rebuild_for_loader(loader: BlueprintLoader) -> void:
	_clear_entries()
	if is_instance_valid(canvas) and loader != null:
		_rebuild_entries(loader)


func set_enabled(is_enabled: bool) -> void:
	enabled = is_enabled
	if is_instance_valid(canvas):
		canvas.visible = enabled and _layer_active


func set_layer_active(active: bool) -> void:
	_layer_active = active
	if is_instance_valid(canvas):
		canvas.visible = enabled and _layer_active


func set_selected_hex(q: int, r: int) -> void:
	_selected_qr = Vector2i(q, r)
	for entry in _entries:
		var is_sel := (int(entry["q"]) == q and int(entry["r"]) == r)
		var btn: Button = entry["button"]
		var cat: String = entry["category"]
		if is_instance_valid(btn):
			var st: StyleBoxFlat = _styles_selected[cat] if is_sel else _styles_normal[cat]
			btn.add_theme_stylebox_override("normal", st)


func clear_selected_hex() -> void:
	set_selected_hex(-9999, -9999)


func update(cam: Camera3D, cam_dist: float) -> void:
	if not enabled or not _layer_active or not is_instance_valid(canvas) or cam == null or _entries.is_empty():
		return

	var vp := cam.get_viewport()
	if vp == null:
		return
	var vp_size := vp.get_visible_rect().size
	if vp_size.x <= 1.0 or vp_size.y <= 1.0:
		return

	var show_labels := cam_dist < LABEL_ZOOM_THRESHOLD
	var half := MEDALLION_SIZE * 0.5
	var inspector_top_y := vp_size.y - INSPECTOR_SAFE_Y_OFFSET

	for entry in _entries:
		var root: Control = entry["root"]
		var world_pos: Vector3 = entry["world_pos"]
		if cam.is_position_behind(world_pos):
			root.visible = false
			continue

		var screen_pos := cam.unproject_position(world_pos)
		if (
			screen_pos.x < 16.0
			or screen_pos.x > vp_size.x - 16.0
			or screen_pos.y < TOP_BAR_SAFE_Y + half
			or screen_pos.y > vp_size.y - 20.0
		):
			root.visible = false
			continue

		# Keep bottom-left Feld-Eigenschaften inspector card completely unobstructed
		if screen_pos.x < INSPECTOR_SAFE_X and screen_pos.y > inspector_top_y:
			root.visible = false
			continue

		root.visible = true
		root.position = Vector2(roundf(screen_pos.x - half), roundf(screen_pos.y - half))

		var lbl_pill: PanelContainer = entry["label_pill"]
		if is_instance_valid(lbl_pill):
			lbl_pill.visible = show_labels


func cleanup() -> void:
	_clear_entries()
	if is_instance_valid(canvas):
		canvas.queue_free()
	canvas = null


func _clear_entries() -> void:
	for entry in _entries:
		var root: Variant = entry.get("root", null)
		if is_instance_valid(root):
			(root as Node).queue_free()
	_entries.clear()


func _rebuild_entries(loader: BlueprintLoader) -> void:
	if loader == null or not is_instance_valid(canvas):
		return

	for tile in loader.tiles:
		var res := str(tile.get("resource", "none"))
		if res.is_empty() or res == "none":
			continue

		var meta: Array = RESOURCE_META.get(res, [res.substr(0, 2).capitalize(), CATEGORY_STRATEGIC])
		var glyph := str(meta[0])
		var category := str(meta[1])
		var q := int(tile.get("q", 0))
		var r := int(tile.get("r", 0))
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var ground_y := maxf(loader.terrain_height(cx, cz), 0.02)
		var world_pos := Vector3(cx, ground_y + 1.35, cz)
		var res_de := str(tile.get("res_de", res))

		var root := Control.new()
		root.size = Vector2(MEDALLION_SIZE, MEDALLION_SIZE)
		root.mouse_filter = Control.MOUSE_FILTER_IGNORE
		root.visible = false

		var btn := Button.new()
		btn.text = glyph
		btn.tooltip_text = "%s (%s)" % [res_de, str(tile.get("name_de", ""))]
		btn.focus_mode = Control.FOCUS_NONE
		btn.position = Vector2.ZERO
		btn.size = Vector2(MEDALLION_SIZE, MEDALLION_SIZE)
		btn.custom_minimum_size = Vector2(MEDALLION_SIZE, MEDALLION_SIZE)
		btn.add_theme_font_size_override("font_size", 11 if glyph.length() <= 2 else 10)
		btn.add_theme_color_override("font_color", _category_text_colors[category])
		btn.add_theme_color_override("font_hover_color", Color(1.0, 1.0, 1.0))
		btn.add_theme_color_override("font_pressed_color", Color(1.0, 1.0, 1.0))
		btn.add_theme_stylebox_override("normal", _styles_normal[category])
		btn.add_theme_stylebox_override("hover", _styles_hover[category])
		btn.add_theme_stylebox_override("pressed", _styles_selected[category])
		btn.pressed.connect(func() -> void:
			if _on_tile_clicked.is_valid():
				_on_tile_clicked.call(q, r)
		)
		root.add_child(btn)

		var lbl_pill := PanelContainer.new()
		lbl_pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
		lbl_pill.visible = false
		lbl_pill.add_theme_stylebox_override("panel", _style_label_bg)
		lbl_pill.position = Vector2(-24.0, MEDALLION_SIZE + 2.0)
		lbl_pill.custom_minimum_size = Vector2(74.0, 0.0)

		var lbl := Label.new()
		lbl.text = res_de
		lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
		lbl.add_theme_font_size_override("font_size", 10)
		lbl.add_theme_color_override("font_color", Color(0.92, 0.96, 0.98, 0.96))
		lbl_pill.add_child(lbl)
		root.add_child(lbl_pill)

		canvas.add_child(root)
		_entries.append({
			"q": q,
			"r": r,
			"category": category,
			"world_pos": world_pos,
			"root": root,
			"button": btn,
			"label_pill": lbl_pill,
		})


func _init_styles() -> void:
	_styles_normal.clear()
	_styles_hover.clear()
	_styles_selected.clear()
	_category_text_colors = {
		CATEGORY_GOLD: Color(1.00, 0.93, 0.68),
		CATEGORY_STRATEGIC: Color(0.80, 0.96, 1.00),
		CATEGORY_FOOD: Color(0.84, 1.00, 0.86),
	}

	var palettes := {
		CATEGORY_GOLD: [Color(0.08, 0.09, 0.12, 0.88), Color(0.96, 0.78, 0.26, 0.96), Color(0.22, 0.17, 0.06, 0.95)],
		CATEGORY_STRATEGIC: [Color(0.06, 0.10, 0.14, 0.88), Color(0.32, 0.84, 0.94, 0.96), Color(0.08, 0.24, 0.30, 0.95)],
		CATEGORY_FOOD: [Color(0.06, 0.11, 0.10, 0.88), Color(0.44, 0.88, 0.54, 0.96), Color(0.10, 0.26, 0.16, 0.95)],
	}

	for cat in palettes.keys():
		var cols: Array = palettes[cat]
		var norm := StyleBoxFlat.new()
		norm.bg_color = cols[0]
		norm.border_color = cols[1]
		norm.set_border_width_all(2)
		norm.set_corner_radius_all(13)
		norm.anti_aliasing = true
		norm.content_margin_left = 0
		norm.content_margin_right = 0
		norm.content_margin_top = 0
		norm.content_margin_bottom = 0
		_styles_normal[cat] = norm

		var hov := norm.duplicate() as StyleBoxFlat
		hov.bg_color = cols[2]
		hov.border_color = Color(1.0, 1.0, 1.0, 0.98)
		_styles_hover[cat] = hov

		var sel := hov.duplicate() as StyleBoxFlat
		sel.border_color = Color(0.32, 0.98, 0.92, 1.0)
		sel.set_border_width_all(3)
		_styles_selected[cat] = sel

	_style_label_bg = StyleBoxFlat.new()
	_style_label_bg.bg_color = Color(0.04, 0.07, 0.11, 0.86)
	_style_label_bg.border_color = Color(0.24, 0.72, 0.76, 0.65)
	_style_label_bg.set_border_width_all(1)
	_style_label_bg.set_corner_radius_all(4)
	_style_label_bg.content_margin_left = 5
	_style_label_bg.content_margin_right = 5
	_style_label_bg.content_margin_top = 1
	_style_label_bg.content_margin_bottom = 1
