extends RefCounted

# Civitas #127 / Sprint C — Single-Draw-Call [R] Resource Medallions Overlay
# Renders ALL visible category-colored circular Dark-Charcoal/Teal medallions in ONE custom
# _draw() Control node using 2-pass single-atlas batching (Pass 1: single 128x64 RGBA8 atlas
# for all shadows/fills/rings/pills = 1 draw call; Pass 2: all glyphs/labels = 1-2 draw calls!),
# cutting ~400 UI draw calls down to ~2-4 draw calls total!
#   - Gold/Amber rim:  Luxury & Precious Metals (Gold, Silber, Diamanten, Wein, Perlen, Seide, Bernstein, Jade, Trüffel, Marmor)
#   - Cyan/Steel rim:  Strategic & Mineral (Kohle, Öl, Kupfer, Obsidian, Salz, Elfenbein)
#   - Emerald/Wheat:   Food & Agricultural (Weizen, Fisch, Thunfisch, Krebse, Baumwolle, Tee, Kaffee, Kakao, Gewürze, Honig)
# Single _gui_input hit-test loop selects the clicked hex cleanly. Zooming closer (< 75m) reveals a compact German name pill.

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

const MEDALLION_SIZE := 26.0
const MEDALLION_RADIUS := 13.0
const LABEL_ZOOM_THRESHOLD := 75.0
const TOP_BAR_SAFE_Y := 52.0
const INSPECTOR_SAFE_X := 424.0
const INSPECTOR_SAFE_Y_OFFSET := 135.0

const CATEGORY_GOLD := "gold"
const CATEGORY_STRATEGIC := "strategic"
const CATEGORY_FOOD := "food"
const CATEGORY_FUTURE := "future"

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
	"horses": ["Pf", CATEGORY_STRATEGIC],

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

	# Rare-Earth & Future-Tech Exoplanet Deposits!
	"aetherium": ["Ae", CATEGORY_FUTURE],
	"neodymium": ["Ne", CATEGORY_FUTURE],
	"quantumQuartz": ["Qr", CATEGORY_FUTURE],
	"chronoAmber": ["Ch", CATEGORY_FUTURE],
	"gravitonOre": ["Gr", CATEGORY_FUTURE],
	"biolumResin": ["Bi", CATEGORY_FUTURE],
	"plasmaThulium": ["Pl", CATEGORY_FUTURE],
	"xenoMycelium": ["Xe", CATEGORY_FUTURE],
	"starIridium": ["Sr", CATEGORY_FUTURE],
	"psiAmethyst": ["Ps", CATEGORY_FUTURE],
}

const PALETTES := {
	CATEGORY_GOLD: {
		"bg": Color(0.08, 0.09, 0.12, 0.90),
		"bg_hover": Color(0.22, 0.17, 0.06, 0.96),
		"border": Color(0.96, 0.78, 0.26, 0.98),
		"text": Color(1.00, 0.93, 0.68, 1.0),
	},
	CATEGORY_STRATEGIC: {
		"bg": Color(0.06, 0.10, 0.14, 0.90),
		"bg_hover": Color(0.08, 0.24, 0.30, 0.96),
		"border": Color(0.32, 0.84, 0.94, 0.98),
		"text": Color(0.80, 0.96, 1.00, 1.0),
	},
	CATEGORY_FOOD: {
		"bg": Color(0.06, 0.11, 0.10, 0.90),
		"bg_hover": Color(0.10, 0.26, 0.16, 0.96),
		"border": Color(0.44, 0.88, 0.54, 0.98),
		"text": Color(0.84, 1.00, 0.86, 1.0),
	},
	CATEGORY_FUTURE: {
		"bg": Color(0.11, 0.05, 0.16, 0.92),
		"bg_hover": Color(0.26, 0.10, 0.34, 0.96),
		"border": Color(0.86, 0.46, 1.00, 0.98),
		"text": Color(0.96, 0.86, 1.00, 1.0),
	},
}

const COLOR_SELECTED_RING := Color(0.32, 0.98, 0.92, 1.0)
const COLOR_SELECTED_HALO := Color(0.32, 0.98, 0.92, 0.44)
const COLOR_HOVER_RING := Color(1.0, 1.0, 1.0, 0.98)
const COLOR_SHADOW := Color(0.0, 0.0, 0.0, 0.36)
const COLOR_LABEL_BG := Color(0.04, 0.07, 0.11, 0.88)
const COLOR_LABEL_BORDER := Color(0.24, 0.72, 0.76, 0.70)
const COLOR_LABEL_TEXT := Color(0.92, 0.96, 0.98, 0.96)

const SRC_DISC := Rect2(0.0, 0.0, 64.0, 64.0)
const SRC_RING := Rect2(64.0, 0.0, 64.0, 64.0)
const SRC_SOLID := Rect2(28.0, 28.0, 8.0, 8.0) # Solid white center of the disc for zero-switch pill quads


class MedallionBatchControl extends Control:
	var visible_items: Array[Dictionary] = []
	var selected_qr: Vector2i = Vector2i(-9999, -9999)
	var show_labels: bool = false
	var hovered_idx: int = -1
	var on_tile_clicked: Callable
	var atlas_tex: ImageTexture

	func _ready() -> void:
		set_anchors_preset(Control.PRESET_FULL_RECT)
		mouse_filter = Control.MOUSE_FILTER_PASS

	func _gui_input(event: InputEvent) -> void:
		if not visible or visible_items.is_empty():
			return

		if event is InputEventMouseMotion:
			var mpos := (event as InputEventMouseMotion).position
			var hit := _hit_test(mpos)
			if hit != hovered_idx:
				hovered_idx = hit
				if hit >= 0:
					tooltip_text = str(visible_items[hit]["tooltip"])
					mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
				else:
					tooltip_text = ""
					mouse_default_cursor_shape = Control.CURSOR_ARROW
				queue_redraw()
			return

		if event is InputEventMouseButton:
			var mb := event as InputEventMouseButton
			if mb.button_index == MOUSE_BUTTON_LEFT and mb.pressed:
				var hit := _hit_test(mb.position)
				if hit >= 0:
					var item: Dictionary = visible_items[hit]
					if on_tile_clicked.is_valid():
						on_tile_clicked.call(int(item["q"]), int(item["r"]))
					accept_event()

	func _hit_test(pos: Vector2) -> int:
		var hit_r_sq := (MEDALLION_RADIUS + 2.0) * (MEDALLION_RADIUS + 2.0)
		for i in range(visible_items.size() - 1, -1, -1):
			var c: Vector2 = visible_items[i]["pos"]
			if pos.distance_squared_to(c) <= hit_r_sq:
				return i
		return -1

	func _draw() -> void:
		if visible_items.is_empty() or atlas_tex == null:
			return
		var font := get_theme_default_font()
		if font == null:
			font = ThemeDB.fallback_font
		if font == null:
			return

		var ascent_11 := font.get_ascent(11)
		var descent_11 := font.get_descent(11)
		var baseline_off_11 := (ascent_11 - descent_11) * 0.5
		var ascent_10 := font.get_ascent(10)
		var descent_10 := font.get_descent(10)
		var baseline_off_10 := (ascent_10 - descent_10) * 0.5

		var pill_rects: Array[Rect2] = []
		if show_labels:
			pill_rects.resize(visible_items.size())

		# --- PASS 1: ALL medallion shadows, fills, rings, selection halos & label pills in ONE single texture-atlas batch! ---
		var disc_sz := Vector2(MEDALLION_SIZE, MEDALLION_SIZE)
		var shadow_sz := Vector2(MEDALLION_SIZE + 2.0, MEDALLION_SIZE + 2.0)
		var halo_sz := Vector2(MEDALLION_SIZE + 8.0, MEDALLION_SIZE + 8.0)

		for i in range(visible_items.size()):
			var item: Dictionary = visible_items[i]
			var center: Vector2 = item["pos"]
			var cat: String = item["category"]
			var is_sel := (int(item["q"]) == selected_qr.x and int(item["r"]) == selected_qr.y)
			var is_hov := (i == hovered_idx)

			var pal: Dictionary = PALETTES.get(cat, PALETTES[CATEGORY_STRATEGIC])
			var bg_col: Color = pal["bg_hover"] if (is_sel or is_hov) else pal["bg"]
			var ring_col: Color = COLOR_SELECTED_RING if is_sel else (COLOR_HOVER_RING if is_hov else pal["border"])

			# Subtle drop shadow
			draw_texture_rect_region(
				atlas_tex,
				Rect2(center - shadow_sz * 0.5 + Vector2(0.0, 1.5), shadow_sz),
				SRC_DISC,
				COLOR_SHADOW
			)

			# Glowing teal outer ring on selected hex
			if is_sel:
				draw_texture_rect_region(
					atlas_tex,
					Rect2(center - halo_sz * 0.5, halo_sz),
					SRC_RING,
					COLOR_SELECTED_HALO
				)

			# Dark-charcoal circular medallion fill + crisp category-colored rim
			var med_rect := Rect2(center - disc_sz * 0.5, disc_sz)
			draw_texture_rect_region(atlas_tex, med_rect, SRC_DISC, bg_col)
			draw_texture_rect_region(atlas_tex, med_rect, SRC_RING, ring_col)

			# Compact German name pill underneath when zoomed closer (< 75m)
			if show_labels:
				var res_de: String = item["res_de"]
				var str_size := font.get_string_size(res_de, HORIZONTAL_ALIGNMENT_LEFT, -1.0, 10)
				var pill_w := roundf(maxf(str_size.x + 12.0, 44.0))
				var pill_h := 16.0
				var pill_rect := Rect2(
					roundf(center.x - pill_w * 0.5),
					roundf(center.y + MEDALLION_RADIUS + 3.0),
					pill_w,
					pill_h
				)
				pill_rects[i] = pill_rect
				# Outer 1px border quad + inner dark-charcoal fill quad (same atlas = 0 batch breaks!)
				draw_texture_rect_region(atlas_tex, pill_rect, SRC_SOLID, COLOR_LABEL_BORDER)
				draw_texture_rect_region(atlas_tex, pill_rect.grow(-1.0), SRC_SOLID, COLOR_LABEL_BG)

		# --- PASS 2: ALL crisp 2-letter glyphs & optional German pill labels in ONE single font-atlas batch! ---
		for i in range(visible_items.size()):
			var item: Dictionary = visible_items[i]
			var center: Vector2 = item["pos"]
			var cat: String = item["category"]
			var glyph: String = item["glyph"]
			var is_sel := (int(item["q"]) == selected_qr.x and int(item["r"]) == selected_qr.y)
			var is_hov := (i == hovered_idx)

			var pal: Dictionary = PALETTES.get(cat, PALETTES[CATEGORY_STRATEGIC])
			var text_col: Color = Color(1.0, 1.0, 1.0, 1.0) if (is_sel or is_hov) else pal["text"]
			var f_size := 11 if glyph.length() <= 2 else 10
			var b_off := baseline_off_11 if f_size == 11 else baseline_off_10
			draw_string(
				font,
				Vector2(center.x - MEDALLION_SIZE * 0.5, center.y + b_off),
				glyph,
				HORIZONTAL_ALIGNMENT_CENTER,
				MEDALLION_SIZE,
				f_size,
				text_col
			)

			if show_labels:
				var pill_rect: Rect2 = pill_rects[i]
				draw_string(
					font,
					Vector2(pill_rect.position.x, pill_rect.position.y + pill_rect.size.y * 0.5 + baseline_off_10),
					str(item["res_de"]),
					HORIZONTAL_ALIGNMENT_CENTER,
					pill_rect.size.x,
					10,
					COLOR_LABEL_TEXT
				)


var canvas: CanvasLayer
var enabled: bool = true

var _layer_active: bool = true
var _entries: Array[Dictionary] = []
var _selected_qr: Vector2i = Vector2i(-9999, -9999)
var _on_tile_clicked: Callable
var _draw_ctrl: MedallionBatchControl
var _atlas_tex: ImageTexture


func build(parent: Node3D, loader: BlueprintLoader, on_tile_clicked: Callable) -> void:
	cleanup()
	_on_tile_clicked = on_tile_clicked
	_atlas_tex = _build_medallion_atlas()

	canvas = CanvasLayer.new()
	canvas.name = "CivitasResourceMedallionOverlay"
	canvas.layer = 8
	canvas.visible = enabled and _layer_active
	parent.add_child(canvas)

	_draw_ctrl = MedallionBatchControl.new()
	_draw_ctrl.name = "MedallionBatchDraw"
	_draw_ctrl.selected_qr = _selected_qr
	_draw_ctrl.on_tile_clicked = _on_tile_clicked
	_draw_ctrl.atlas_tex = _atlas_tex
	canvas.add_child(_draw_ctrl)

	_rebuild_entries(loader)


func rebuild_for_loader(loader: BlueprintLoader) -> void:
	_clear_entries()
	if is_instance_valid(canvas) and loader != null:
		_rebuild_entries(loader)


func set_enabled(is_enabled: bool) -> void:
	enabled = is_enabled
	if is_instance_valid(canvas):
		canvas.visible = enabled and _layer_active
	if is_instance_valid(_draw_ctrl) and canvas.visible:
		_draw_ctrl.queue_redraw()


func set_layer_active(active: bool) -> void:
	_layer_active = active
	if is_instance_valid(canvas):
		canvas.visible = enabled and _layer_active
	if is_instance_valid(_draw_ctrl) and canvas.visible:
		_draw_ctrl.queue_redraw()


func set_selected_hex(q: int, r: int) -> void:
	_selected_qr = Vector2i(q, r)
	if is_instance_valid(_draw_ctrl):
		_draw_ctrl.selected_qr = _selected_qr
		_draw_ctrl.queue_redraw()


func clear_selected_hex() -> void:
	set_selected_hex(-9999, -9999)


func update(cam: Camera3D, cam_dist: float) -> void:
	if not enabled or not _layer_active or not is_instance_valid(canvas) or not is_instance_valid(_draw_ctrl) or cam == null:
		return

	if _entries.is_empty():
		if not _draw_ctrl.visible_items.is_empty():
			_draw_ctrl.visible_items.clear()
			_draw_ctrl.hovered_idx = -1
			_draw_ctrl.queue_redraw()
		return

	var vp := cam.get_viewport()
	if vp == null:
		return
	var vp_size := vp.get_visible_rect().size
	if vp_size.x <= 1.0 or vp_size.y <= 1.0:
		return

	var show_labels := cam_dist < LABEL_ZOOM_THRESHOLD
	var half := MEDALLION_RADIUS
	var inspector_top_y := vp_size.y - INSPECTOR_SAFE_Y_OFFSET

	var visible_list: Array[Dictionary] = []
	for entry in _entries:
		var world_pos: Vector3 = entry["world_pos"]
		if cam.is_position_behind(world_pos):
			continue

		var screen_pos := cam.unproject_position(world_pos)
		if (
			screen_pos.x < 16.0
			or screen_pos.x > vp_size.x - 16.0
			or screen_pos.y < TOP_BAR_SAFE_Y + half
			or screen_pos.y > vp_size.y - 20.0
		):
			continue

		# Keep bottom-left Feld-Eigenschaften inspector card completely unobstructed
		if screen_pos.x < INSPECTOR_SAFE_X and screen_pos.y > inspector_top_y:
			continue

		visible_list.append({
			"q": entry["q"],
			"r": entry["r"],
			"category": entry["category"],
			"glyph": entry["glyph"],
			"res_de": entry["res_de"],
			"tooltip": entry["tooltip"],
			"pos": Vector2(roundf(screen_pos.x), roundf(screen_pos.y)),
		})

	_draw_ctrl.visible_items = visible_list
	_draw_ctrl.show_labels = show_labels
	if _draw_ctrl.hovered_idx >= visible_list.size():
		_draw_ctrl.hovered_idx = -1
	_draw_ctrl.queue_redraw()


func cleanup() -> void:
	_clear_entries()
	_on_tile_clicked = Callable()
	if is_instance_valid(_draw_ctrl):
		_draw_ctrl.on_tile_clicked = Callable()
		_draw_ctrl.visible_items.clear()
		_draw_ctrl.atlas_tex = null
	_draw_ctrl = null
	_atlas_tex = null
	if is_instance_valid(canvas):
		canvas.queue_free()
	canvas = null


func _clear_entries() -> void:
	_entries.clear()
	if is_instance_valid(_draw_ctrl):
		_draw_ctrl.visible_items.clear()
		_draw_ctrl.hovered_idx = -1
		_draw_ctrl.queue_redraw()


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

		_entries.append({
			"q": q,
			"r": r,
			"category": category,
			"glyph": glyph,
			"res_de": res_de,
			"tooltip": "%s (%s)" % [res_de, str(tile.get("name_de", ""))],
			"world_pos": world_pos,
		})


static func _build_medallion_atlas() -> ImageTexture:
	# 128x64 RGBA8 atlas: left 64x64 = smooth anti-aliased disc, right 64x64 = smooth anti-aliased ring
	var img := Image.create(128, 64, false, Image.FORMAT_RGBA8)
	img.fill(Color(1.0, 1.0, 1.0, 0.0))
	var outer_r := 30.0
	var inner_r := 24.2
	var aa := 1.4
	for y in range(64):
		var dy := float(y) + 0.5 - 32.0
		for x in range(64):
			var dx := float(x) + 0.5 - 32.0
			var d := sqrt(dx * dx + dy * dy)
			var disc_a := clampf((outer_r - d) / aa, 0.0, 1.0)
			if disc_a > 0.001:
				img.set_pixel(x, y, Color(1.0, 1.0, 1.0, disc_a))
			var ring_outer := clampf((outer_r - d) / aa, 0.0, 1.0)
			var ring_inner := clampf((d - inner_r) / aa, 0.0, 1.0)
			var ring_a := ring_outer * ring_inner
			if ring_a > 0.001:
				img.set_pixel(64 + x, y, Color(1.0, 1.0, 1.0, ring_a))
	return ImageTexture.create_from_image(img)
