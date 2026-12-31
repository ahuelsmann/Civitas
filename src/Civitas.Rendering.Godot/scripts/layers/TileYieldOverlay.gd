extends RefCounted

# Civitas 3 — Single-Draw-Call [Y] Hex Yield Overlay (Ertrags-Overlay pro Hex)
# Ported & upgraded from Civitas 1 TileYieldResourceOverlay with 2-pass single-atlas batching
# (1 draw call for all pill backgrounds/borders/dots + 1 draw call for all yield digits = ~2 DC total!).
# Off by default; toggled via [Y] or HUD button.
# Displays natural tile yields per hex:
#   - Green dot + digit:  Nahrung (Food)
#   - Amber dot + digit:  Produktion (Production)
#   - Gold  dot + digit:  Wohlstand / Schönheit (Beauty / Wealth)
#   - Cyan  dot (extra):  Süßwasser (Fresh Water river/lake access)

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")

const TOP_BAR_SAFE_Y := 54.0
const INSPECTOR_SAFE_X := 424.0
const INSPECTOR_SAFE_Y_OFFSET := 135.0
const MAX_VISIBLE_PILLS := 120

const COL_PILL_BG := Color(0.04, 0.07, 0.11, 0.84)
const COL_PILL_BORDER := Color(0.24, 0.64, 0.70, 0.62)
const COL_PILL_SEL_BORDER := Color(0.32, 0.98, 0.92, 0.98)
const COL_FOOD := Color(0.42, 0.92, 0.48, 1.0)
const COL_PROD := Color(0.98, 0.68, 0.26, 1.0)
const COL_GOLD := Color(0.98, 0.88, 0.34, 1.0)
const COL_WATER := Color(0.36, 0.88, 1.00, 1.0)
const COL_TEXT := Color(0.94, 0.97, 0.99, 0.98)

const SRC_DISC := Rect2(0.0, 0.0, 64.0, 64.0)
const SRC_SOLID := Rect2(28.0, 28.0, 8.0, 8.0)


class YieldBatchControl extends Control:
	var visible_items: Array[Dictionary] = []
	var selected_qr: Vector2i = Vector2i(-9999, -9999)
	var atlas_tex: ImageTexture

	func _ready() -> void:
		set_anchors_preset(Control.PRESET_FULL_RECT)
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _draw() -> void:
		if visible_items.is_empty() or atlas_tex == null:
			return
		var font := get_theme_default_font()
		if font == null:
			font = ThemeDB.fallback_font
		if font == null:
			return

		var ascent := font.get_ascent(10)
		var descent := font.get_descent(10)
		var baseline_off := (ascent - descent) * 0.5

		# Precompute pill layouts so Pass 1 (atlas quads/dots) & Pass 2 (digits) never break batches!
		var layouts: Array[Dictionary] = []
		layouts.resize(visible_items.size())

		for i in range(visible_items.size()):
			var item: Dictionary = visible_items[i]
			var f_val: int = item["food"]
			var p_val: int = item["prod"]
			var b_val: int = item["beauty"]
			var fw: bool = item["fresh_water"]

			var slots: Array[Dictionary] = []
			if f_val > 0:
				slots.append({"val": str(f_val), "col": COL_FOOD})
			if p_val > 0:
				slots.append({"val": str(p_val), "col": COL_PROD})
			if b_val > 0:
				slots.append({"val": str(b_val), "col": COL_GOLD})

			var slot_w := 18.0
			var fw_w := 8.0 if fw else 0.0
			var pill_w := maxf(24.0, float(slots.size()) * slot_w + fw_w + 8.0)
			var pill_h := 16.0
			var center: Vector2 = item["pos"]
			var rect := Rect2(
				roundf(center.x - pill_w * 0.5),
				roundf(center.y - pill_h * 0.5),
				roundf(pill_w),
				pill_h
			)
			layouts[i] = {"rect": rect, "slots": slots, "fw": fw}

		# --- PASS 1: ALL pill borders, backgrounds & colored yield dots in ONE single atlas batch! ---
		for i in range(visible_items.size()):
			var item: Dictionary = visible_items[i]
			var lay: Dictionary = layouts[i]
			var rect: Rect2 = lay["rect"]
			var is_sel := (int(item["q"]) == selected_qr.x and int(item["r"]) == selected_qr.y)
			var b_col := COL_PILL_SEL_BORDER if is_sel else COL_PILL_BORDER

			draw_texture_rect_region(atlas_tex, rect, SRC_SOLID, b_col)
			draw_texture_rect_region(atlas_tex, rect.grow(-1.0), SRC_SOLID, COL_PILL_BG)

			var x_cursor := rect.position.x + 5.0
			var cy := rect.position.y + rect.size.y * 0.5
			var slots: Array = lay["slots"]
			for s in slots:
				draw_texture_rect_region(
					atlas_tex,
					Rect2(x_cursor, cy - 3.0, 6.0, 6.0),
					SRC_DISC,
					s["col"] as Color
				)
				x_cursor += 18.0

			if bool(lay["fw"]):
				draw_texture_rect_region(
					atlas_tex,
					Rect2(x_cursor + 1.0, cy - 2.5, 5.0, 5.0),
					SRC_DISC,
					COL_WATER
				)

		# --- PASS 2: ALL crisp yield digits in ONE single font batch! ---
		for i in range(visible_items.size()):
			var lay: Dictionary = layouts[i]
			var rect: Rect2 = lay["rect"]
			var x_cursor := rect.position.x + 5.0
			var text_y := rect.position.y + rect.size.y * 0.5 + baseline_off
			var slots: Array = lay["slots"]
			for s in slots:
				draw_string(
					font,
					Vector2(x_cursor + 7.5, text_y),
					str(s["val"]),
					HORIZONTAL_ALIGNMENT_LEFT,
					-1.0,
					10,
					COL_TEXT
				)
				x_cursor += 18.0


var canvas: CanvasLayer
var enabled: bool = false

var _layer_active: bool = true
var _entries: Array[Dictionary] = []
var _selected_qr: Vector2i = Vector2i(-9999, -9999)
var _batch: YieldBatchControl
var _atlas_tex: ImageTexture
var _medallions_active: bool = true


func build(parent: Node3D, loader: BlueprintLoader) -> void:
	canvas = CanvasLayer.new()
	canvas.name = "CivitasHexYieldOverlay"
	canvas.layer = 5
	parent.add_child(canvas)

	_atlas_tex = _create_atlas_texture()

	_batch = YieldBatchControl.new()
	_batch.name = "YieldBatchControl"
	_batch.atlas_tex = _atlas_tex
	canvas.add_child(_batch)

	rebuild_for_loader(loader)
	_sync_visibility()


func rebuild_for_loader(loader: BlueprintLoader) -> void:
	_entries.clear()
	if loader == null:
		return

	for tile in loader.tiles:
		var yields: Dictionary = loader.get_tile_yields(tile)
		var f_val := int(yields.get("food", 0))
		var p_val := int(yields.get("production", 0))
		var b_val := int(yields.get("beauty", 0))
		var fw := bool(yields.get("fresh_water", false))
		var total := f_val + p_val + b_val + (1 if fw else 0)
		if total <= 0:
			continue

		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var h: float = maxf(loader.terrain_height(cx, cz), 0.12)
		var has_res := str(tile.get("res_id", "none")) != "none" and not str(tile.get("res_id", "")).is_empty()

		_entries.append({
			"q": int(tile.get("q", 0)),
			"r": int(tile.get("r", 0)),
			"world_pos": Vector3(cx, h + 0.55, cz),
			"food": f_val,
			"prod": p_val,
			"beauty": b_val,
			"fresh_water": fw,
			"score": total + (3 if has_res else 0),
			"has_res": has_res,
		})


func set_enabled(on: bool) -> void:
	enabled = on
	_sync_visibility()


func set_layer_active(active: bool) -> void:
	_layer_active = active
	_sync_visibility()


func set_medallions_active(active: bool) -> void:
	_medallions_active = active


func set_selected_hex(q: int, r: int) -> void:
	_selected_qr = Vector2i(q, r)
	if _batch:
		_batch.selected_qr = _selected_qr
		if _batch.visible:
			_batch.queue_redraw()


func clear_selected_hex() -> void:
	_selected_qr = Vector2i(-9999, -9999)
	if _batch:
		_batch.selected_qr = _selected_qr
		if _batch.visible:
			_batch.queue_redraw()


func update(cam: Camera3D, _cam_dist: float) -> void:
	if canvas == null or not canvas.visible or cam == null or _batch == null:
		return
	var vp := cam.get_viewport()
	if vp == null:
		return
	var vp_size := vp.get_visible_rect().size
	var cam_pos := cam.global_position
	var cam_fwd := -cam.global_transform.basis.z

	var candidates: Array[Dictionary] = []
	for entry in _entries:
		var wp: Vector3 = entry["world_pos"]
		var to_pt := wp - cam_pos
		if to_pt.dot(cam_fwd) <= 0.15:
			continue
		var screen_pos := cam.unproject_position(wp)
		# Offset cleanly below any resource medallion on the same tile so they never overlap
		if _medallions_active and bool(entry["has_res"]):
			screen_pos.y += 24.0
		var in_bounds := (
			screen_pos.x >= 28.0
			and screen_pos.x <= vp_size.x - 28.0
			and screen_pos.y >= TOP_BAR_SAFE_Y
			and screen_pos.y <= vp_size.y - 22.0
		)
		if in_bounds and screen_pos.x < INSPECTOR_SAFE_X and screen_pos.y > vp_size.y - INSPECTOR_SAFE_Y_OFFSET:
			in_bounds = false
		if not in_bounds:
			continue

		var dist_sq := to_pt.length_squared()
		candidates.append({
			"q": entry["q"],
			"r": entry["r"],
			"pos": screen_pos,
			"food": entry["food"],
			"prod": entry["prod"],
			"beauty": entry["beauty"],
			"fresh_water": entry["fresh_water"],
			"sort_key": dist_sq - float(entry["score"]) * 45.0,
		})

	if candidates.size() > MAX_VISIBLE_PILLS:
		candidates.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
			return float(a["sort_key"]) < float(b["sort_key"])
		)
		candidates = candidates.slice(0, MAX_VISIBLE_PILLS)

	_batch.visible_items = candidates
	_batch.queue_redraw()


func cleanup() -> void:
	_entries.clear()
	if is_instance_valid(canvas):
		canvas.queue_free()
	canvas = null
	_batch = null
	_atlas_tex = null


func _sync_visibility() -> void:
	if canvas:
		canvas.visible = enabled and _layer_active


func _create_atlas_texture() -> ImageTexture:
	var img := Image.create(64, 64, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))
	var center := Vector2(31.5, 31.5)
	for y in range(64):
		for x in range(64):
			var d := Vector2(float(x), float(y)).distance_to(center)
			var a := clampf((30.0 - d) / 1.8, 0.0, 1.0)
			if a > 0.0:
				img.set_pixel(x, y, Color(1.0, 1.0, 1.0, a))
	return ImageTexture.create_from_image(img)
