extends RefCounted

const DEFAULT_PATH := "res://data/resource_values.json"
const MAX_BYTES := 256 * 1024
const SCHEMA_VERSION := 1
const MIN_VALUE := -5
const MAX_VALUE := 10
const MAP_FIELDS := ["nameDe", "nameEn", "symbol", "group", "food", "production", "beauty"]
const SPACE_FIELDS := ["nameDe", "nameEn", "strategy", "research", "energy"]
const GROUPS := ["luxury", "strategic", "food", "future"]


static func read_document(path: String) -> Dictionary:
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return {}
	if file.get_length() > MAX_BYTES:
		return {}
	return parse_document(file.get_buffer(MAX_BYTES + 1))


static func parse_document(bytes: PackedByteArray) -> Dictionary:
	if bytes.size() > MAX_BYTES:
		return {}
	var raw := bytes.get_string_from_utf8()
	if raw.begins_with("\uFEFF"):
		raw = raw.substr(1)
	var parser := JSON.new()
	if parser.parse(raw) != OK or not parser.data is Dictionary:
		return {}
	var document: Dictionary = parser.data
	var version: Variant = document.get("schemaVersion")
	if (not version is int and not version is float) or version != SCHEMA_VERSION:
		return {}
	return document


static func validate_defaults(document: Dictionary) -> bool:
	for section in ["resources", "spaceResources"]:
		var entries: Variant = document.get(section)
		if not entries is Dictionary or entries.is_empty():
			return false
		var fields := MAP_FIELDS if section == "resources" else SPACE_FIELDS
		for entry: Variant in entries.values():
			if not entry is Dictionary or entry.size() != fields.size():
				return false
			for field in fields:
				if not _valid_field(field, entry.get(field)):
					return false
	return true


static func resolve(defaults: Dictionary, player: Dictionary, original: Dictionary = {}) -> Dictionary:
	var resolved := defaults.duplicate(true)
	var warnings: Array[String] = []
	if player.is_empty():
		warnings.append("Ressourcendatei ungültig. Die Standardwerte werden verwendet.")
		return {"catalog": resolved, "warnings": warnings}
	for section in ["resources", "spaceResources"]:
		if not player.has(section):
			continue
		if not player[section] is Dictionary:
			warnings.append("Ungültiger Ressourcenabschnitt: %s." % section)
			continue
		var fields := MAP_FIELDS if section == "resources" else SPACE_FIELDS
		var entries: Dictionary = resolved[section]
		var original_entries: Variant = original.get(section, {})
		for id: Variant in player[section]:
			if not entries.has(id):
				warnings.append("Unbekannte Ressource im Abschnitt %s." % section)
				continue
			var overrides: Variant = player[section][id]
			if not overrides is Dictionary:
				warnings.append("Ungültige Ressourcendaten für %s." % id)
				continue
			var original_entry: Variant = original_entries.get(id, {}) if original_entries is Dictionary else {}
			for field: Variant in overrides:
				var value: Variant = overrides[field]
				if not fields.has(field) or not _valid_field(field, value):
					warnings.append("Ungültiges Feld für %s. Der Standardwert gilt." % id)
					continue
				if original_entry is Dictionary and original_entry.has(field) and original_entry[field] == value:
					continue
				entries[id][field] = value
	return {"catalog": resolved, "warnings": warnings}


static func _valid_field(field: String, value: Variant) -> bool:
	match field:
		"nameDe", "nameEn":
			return _valid_label(value, 40)
		"symbol":
			return _valid_label(value, 2)
		"group":
			return value is String and value in GROUPS
		_:
			if not value is int and not value is float:
				return false
			var number := float(value)
			return is_finite(number) and number >= MIN_VALUE and number <= MAX_VALUE and number == floorf(number)


static func _valid_label(value: Variant, max_length: int) -> bool:
	if not value is String or value.strip_edges().is_empty() or value.length() > max_length:
		return false
	for index in range(value.length()):
		var code: int = value.unicode_at(index)
		if code < 32 or (code >= 127 and code <= 159) or code in [37, 91, 93, 123, 125]:
			return false
	return true
