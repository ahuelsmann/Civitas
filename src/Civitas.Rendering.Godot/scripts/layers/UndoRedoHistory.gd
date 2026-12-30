extends RefCounted

# Civitas #123 — Lightweight Reversible View/State Undo/Redo History (Strg+Z / Strg+Y)
# Pure RefCounted stack (zero Nodes, zero RID leaks) recording user navigation & environment actions:
#   - Layer switch (Surface / System / Galaxy)
#   - Planet / World switch
#   - Time-of-day [F8], Season [F9], Weather [F10]
#   - Hex selection on Surface
#   - Overlay toggle [G] (Hex grid / Orbit rings / Star lanes)

const MAX_HISTORY_DEPTH := 64

var _undo_stack: Array[Dictionary] = []
var _redo_stack: Array[Dictionary] = []
var _last_action_label: String = ""


func push_action(label: String, before_state: Dictionary, after_state: Dictionary) -> void:
	if _states_equal(before_state, after_state):
		return
	_undo_stack.append({
		"label": label,
		"before": before_state.duplicate(true),
		"after": after_state.duplicate(true),
	})
	if _undo_stack.size() > MAX_HISTORY_DEPTH:
		_undo_stack.pop_front()
	_redo_stack.clear()
	_last_action_label = label


func can_undo() -> bool:
	return not _undo_stack.is_empty()


func can_redo() -> bool:
	return not _redo_stack.is_empty()


func undo() -> Dictionary:
	if _undo_stack.is_empty():
		return {}
	var entry: Dictionary = _undo_stack.pop_back()
	_redo_stack.append(entry)
	var lbl := str(entry.get("label", ""))
	_last_action_label = "Undo: %s" % lbl
	return {
		"label": lbl,
		"state": (entry.get("before", {}) as Dictionary).duplicate(true),
	}


func redo() -> Dictionary:
	if _redo_stack.is_empty():
		return {}
	var entry: Dictionary = _redo_stack.pop_back()
	_undo_stack.append(entry)
	var lbl := str(entry.get("label", ""))
	_last_action_label = "Redo: %s" % lbl
	return {
		"label": lbl,
		"state": (entry.get("after", {}) as Dictionary).duplicate(true),
	}


func get_undo_count() -> int:
	return _undo_stack.size()


func get_redo_count() -> int:
	return _redo_stack.size()


func get_status_summary() -> String:
	return "Undo: %d · Redo: %d" % [_undo_stack.size(), _redo_stack.size()]


func get_last_action_label() -> String:
	return _last_action_label


func clear() -> void:
	_undo_stack.clear()
	_redo_stack.clear()
	_last_action_label = ""


func _states_equal(a: Dictionary, b: Dictionary) -> bool:
	if a.size() != b.size():
		return false
	for key in a.keys():
		if not b.has(key):
			return false
		if a[key] != b[key]:
			return false
	return true
