extends SceneTree

const Catalog := preload("res://scripts/ResourceValueCatalog.gd")
var _failed := 0


func _initialize() -> void:
	var defaults := Catalog.read_document(Catalog.DEFAULT_PATH)
	_check(Catalog.validate_defaults(defaults), "shipped schema and entries")
	if _failed > 0:
		quit(1)
		return
	_check_blueprints(defaults)
	_check(defaults.resources.size() == 47 and defaults.spaceResources.size() == 6, "shipped resource counts")
	_check(defaults.resources.horses == {
		"nameDe": "Pferde", "nameEn": "Horses", "symbol": "Pf", "group": "strategic",
		"food": 1.0, "production": 2.0, "beauty": 0.0,
	}, "horse defaults")
	_check(defaults.resources.coal.food == -1 and defaults.resources.oil.food == -1, "coal and oil food")
	_check(Catalog.parse_document("\uFEFF{\"schemaVersion\":1}".to_utf8_buffer()).has("schemaVersion"), "Windows BOM")
	_check(Catalog.parse_document("{invalid".to_utf8_buffer()).is_empty(), "invalid JSON")
	_check(Catalog.parse_document('{"schemaVersion":2}'.to_utf8_buffer()).is_empty(), "unknown version")
	var oversized := PackedByteArray()
	oversized.resize(Catalog.MAX_BYTES + 1)
	_check(Catalog.parse_document(oversized).is_empty(), "file size")
	var bad_file := Catalog.resolve(defaults, {})
	_check(bad_file.catalog == defaults and bad_file.warnings.size() == 1, "file fallback")
	var player := {
		"resources": {
			"horses": {"food": 2, "production": 1.5, "symbol": "abc", "beauty": 999, "nameDe": "[b]Pferde"},
			"coal": {"food": false, "nameEn": "Coal\n"},
			"oil": {"production": INF},
			"unknown": {"food": 2},
		},
		"spaceResources": {"durantiumAsteroids": {"energy": 3}},
	}
	var result := Catalog.resolve(defaults, player)
	_check(result.catalog.resources.horses.food == 2, "valid field survives")
	_check(result.catalog.resources.horses.production == 2 and result.catalog.resources.horses.symbol == "Pf", "invalid fields fall back")
	_check(result.catalog.resources.horses.beauty == 0 and result.catalog.resources.horses.nameDe == "Pferde", "range and markup")
	_check(result.catalog.resources.coal == defaults.resources.coal and result.catalog.resources.oil == defaults.resources.oil, "type, controls and infinity")
	_check(not result.catalog.resources.has("unknown") and result.warnings.size() == 8, "unknown ids and warnings")
	_check(result.catalog.spaceResources.durantiumAsteroids.energy == 3, "space override")
	_check(defaults.resources.horses.food == 1, "defaults remain independent")
	var original := defaults.duplicate(true)
	original.resources.horses.food = 2
	var upgrade := Catalog.resolve(defaults, {"resources": {"horses": {"food": 2, "beauty": 3}}}, original)
	_check(upgrade.catalog.resources.horses.food == 1 and upgrade.catalog.resources.horses.beauty == 3, "changed defaults and preserved edits")
	if _failed == 0:
		print("[ResourceValueCatalog] all validation checks passed.")
	quit(0 if _failed == 0 else 1)


func _check_blueprints(defaults: Dictionary) -> void:
	var map_entries := 0
	var space_entries := 0
	for file in DirAccess.get_files_at("res://data"):
		if not file.ends_with(".json"):
			continue
		if file == "galaxy_blueprint.json":
			var galaxy: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://data/" + file))
			_check(galaxy is Dictionary, "galaxy blueprint is readable")
			if galaxy is Dictionary:
				for system: Dictionary in galaxy.systems:
					for deposit: Dictionary in system.spaceResources:
						_check(defaults.spaceResources.has(deposit.kind), "space resource " + str(deposit.kind))
						space_entries += 1
		elif file.ends_with("_wegC.json") or file.ends_with("_leckerbissen.json"):
			var blueprint: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://data/" + file))
			_check(blueprint is Dictionary and blueprint.has("tiles"), "readable map " + file)
			if not blueprint is Dictionary or not blueprint.has("tiles"):
				continue
			for tile: Dictionary in blueprint.tiles:
				var resource: String = tile.resource
				if resource == "none":
					continue
				_check(defaults.resources.has(resource), "map resource " + resource)
				map_entries += 1
	_check(map_entries > 0 and space_entries > 0, "blueprint coverage reached map and space resources")


func _check(condition: bool, label: String) -> void:
	if not condition:
		push_error("[ResourceValueCatalog] failed: " + label)
		_failed += 1
