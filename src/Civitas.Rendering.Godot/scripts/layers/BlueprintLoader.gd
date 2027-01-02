extends RefCounted

# Parses canonical C# WorldMapBlueprint JSON (Civitas.Rendering.Contracts),
# validates schemaVersion & AssetManifest provenance, exposes manifest-resolved paths (Single Source of Truth),
# records hard asset failures for strict capture/startup propagation,
# and loads package-bound heightmap + coast SDF + multi-river spline metadata (5x5, 12x12, 24x24).

const BLUEPRINT_PATH := "res://data/showcase_32x32_wegC.json"
const ARCHETYPE_CATALOG_PATH := "res://data/landscape_archetypes.json"
const SUPPORTED_SCHEMA_VERSION := 1

const FOREST_BIOMES_FALLBACK := {
	"pineTaiga": true,
	"oakForest": true,
	"birchForest": true,
	"mistySwamp": true,
	"tropicalJungle": true,
	"cherryBlossomGrove": true,
	"crimsonMapleGrove": true,
	"bambooGrove": true,
	"mangroveDelta": true,
	"orchardHillside": true,
	"mixedForest": true,
	"orchidRainforest": true,
	"fernJungle": true,
	"cypressSwamp": true,
	"cedarHighland": true,
}

const BIOME_LABELS := {
	"ocean": ["Ozean", "Ocean"],
	"snowGlacier": ["Schnee-Gletscher", "Snow Glacier"],
	"alpineMountain": ["Alpengipfel", "Alpine Mountain Peak"],
	"pineTaiga": ["Tannen-Taiga", "Pine Taiga Forest"],
	"oakForest": ["Smaragd-Eichenwald", "Emerald Oak Forest"],
	"birchForest": ["Herbst-Birkenwald", "Autumn Birch Forest"],
	"wildflowerMeadow": ["Blumenwiese", "Wildflower Meadow"],
	"goldenWheat": ["Goldenes Weizenfeld", "Golden Wheat Field"],
	"crystalPond": ["Kristall-Teich", "Crystal Pond"],
	"mistySwamp": ["Nebel-Sumpf", "Misty Swamp"],
	"tropicalJungle": ["Tropen-Dschungel", "Tropical Jungle"],
	"rockyMesa": ["Fels-Canyon", "Rocky Mesa"],
	"desertDunes": ["Goldene Sanddünen", "Golden Desert Dunes"],
	"desertOasis": ["Palmen-Oase", "Palm Desert Oasis"],
	"coastalCove": ["Goldene Sandbucht", "Golden Coastal Cove"],
	"goldHill": ["Goldader-Hügel", "Gold Ore Hill"],
	"wineHills": ["Sonniger Weinberg", "Sunny Vineyard Slope"],
	"cherryBlossomGrove": ["Kirschblüten-Hain", "Wild Cherry-Blossom Grove"],
	"glacialLake": ["Gletscher-Bergsee", "Glacial Highland Lake"],
	"coralLagoon": ["Korallen-Lagune", "Turquoise Coral Lagoon"],
	"marbleOutcrop": ["Marmor-Felswand", "White Marble Outcrop"],
	"copperCrag": ["Kupfer-Felsklippe", "Copper & Iron Crag"],
	"lavenderMeadow": ["Lavendel-Wiese", "Lavender Meadow"],
	"crimsonMapleGrove": ["Herbst-Ahorn-Hain", "Crimson Maple Grove"],
	"acaciaSavanna": ["Akazien-Savanne", "Acacia Savanna"],
	"cottonPlains": ["Baumwoll-Ebene", "Cotton Plains"],
	"bambooGrove": ["Bambus-Hain", "Bamboo Grove"],
	"sunflowerMeadow": ["Sonnenblumen-Wiese", "Sunflower Meadow"],
	"geyserBasin": ["Geysir-Thermalbecken", "Geyser Thermal Basin"],
	"basaltCliffs": ["Basalt-Klippen", "Basalt Cliffs"],
	"coralReefAtoll": ["Korallenriff-Atoll", "Coral Reef Atoll"],
	"mangroveDelta": ["Mangroven-Delta", "Mangrove Delta"],
	"saltFlats": ["Salzpfanne", "Salt Flats"],
	"volcanicCaldera": ["Vulkan-Caldera", "Volcanic Caldera"],
	"orchardHillside": ["Streuobst-Hügel", "Orchard Hillside"],
	"chalkCliffs": ["Kreide-Klippen", "Chalk Cliffs"],
	"mixedForest": ["Mischwald", "Mixed Conifer & Deciduous Forest"],
	"orchidRainforest": ["Orchideen-Regenwald", "Orchid Rainforest"],
	"fernJungle": ["Riesenfarn-Dschungel", "Giant Fern Jungle"],
	"redCanyon": ["Rote Schlucht", "Red Canyon"],
	"fjordCliff": ["Fjord-Klippe", "Fjord Cliff"],
	"mistyMoor": ["Nebel-Moor", "Misty Moor"],
	"cypressSwamp": ["Zypressen-Sumpf", "Cypress Swamp"],
	"cedarHighland": ["Zedern-Hochwald", "Cedar Highland"],
	"heatherMoor": ["Heide-Moor", "Heather Moor"],
	"terracedHills": ["Terrassen-Hügel", "Terraced Hills"],
	"iceCavern": ["Eis-Grotte", "Ice Cavern"],
	"thermalSprings": ["Thermal-Quellen", "Thermal Springs"],
	"shellLagoon": ["Muschel-Lagune", "Shell Lagoon"],
	"craterLake": ["Krater-See", "Crater Lake"],
	"edelweissMeadow": ["Edelweiß-Alm", "Edelweiss Alpine Meadow"],
}

const MARS_BIOME_LABELS := {
	"volcanicCaldera": ["Olympus-Schildvulkan", "Martian Shield Volcano"],
	"alpineMountain": ["Tharsis-Vulkanmassiv", "Tharsis Volcanic Ridge"],
	"rockyMesa": ["Valles-Marineris-Canyon", "Stratified Canyon Butte"],
	"copperCrag": ["Einschlagskrater", "Impact Crater Ring"],
	"desertDunes": ["Rote Dünen-Ebene", "Rust-Dune Erg Basin"],
	"snowGlacier": ["CO₂-Polarkappe", "Polar CO2 & Water Ice Cap"],
	"basaltCliffs": ["Basalt-Lavaebene", "Basalt Lava Plain"],
	"goldHill": ["Eisenoxid-Ödland", "Iron-Oxide Badlands"],
	"marbleOutcrop": ["Untergrund-Eiskluft", "Subsurface Ice Pocket"],
	"geyserBasin": ["Urzeit-Trockenfluss", "Ancient Dry Riverbed"],
	"saltFlats": ["Regolith-Staubbecken", "Ochre Regolith Basin"],
}

const MOON_BIOME_LABELS := {
	"volcanicCaldera": ["Tycho-Großkrater", "Tycho Major Impact Crater"],
	"copperCrag": ["Einschlagskrater", "Sunken Impact Crater"],
	"rockyMesa": ["Kraterwall-Kamm", "Crater Rim Massif"],
	"basaltCliffs": ["Montes-Apenninus-Hochland", "Lunar Highland Ridge"],
	"marbleOutcrop": ["Kraterstrahl-Auswurf", "Bright Crater-Ray Ejecta"],
	"saltFlats": ["Mare-Basaltebene", "Lunar Mare Basalt Plain"],
	"desertDunes": ["Silber-Regolith-Ebene", "Silver Regolith Plain"],
	"goldHill": ["Helium-3-Regolith", "Lunar Regolith Shelf"],
}

const ELEVATION_LABELS := {
	"l0Ocean": "Ozean (L0)",
	"l1Lowland": "Tiefland (L1)",
	"l2Highland": "Hochland (L2)",
	"l3Alpine": "Hochgebirge (L3)",
}

const BIOME_BASE_YIELDS := {
	"ocean": [1, 0, 1],
	"snowGlacier": [0, 1, 3],
	"alpineMountain": [0, 3, 3],
	"pineTaiga": [1, 2, 2],
	"oakForest": [1, 2, 2],
	"birchForest": [1, 2, 3],
	"wildflowerMeadow": [2, 1, 2],
	"goldenWheat": [3, 1, 2],
	"crystalPond": [2, 0, 3],
	"mistySwamp": [1, 1, 2],
	"tropicalJungle": [2, 2, 2],
	"rockyMesa": [0, 3, 2],
	"desertDunes": [0, 1, 2],
	"desertOasis": [2, 1, 3],
	"coastalCove": [2, 1, 2],
	"goldHill": [0, 3, 2],
	"wineHills": [2, 1, 3],
	"cherryBlossomGrove": [2, 1, 4],
	"glacialLake": [1, 0, 4],
	"coralLagoon": [2, 0, 3],
	"marbleOutcrop": [0, 3, 3],
	"copperCrag": [0, 3, 2],
	"lavenderMeadow": [2, 1, 4],
	"crimsonMapleGrove": [1, 2, 4],
	"acaciaSavanna": [2, 1, 3],
	"cottonPlains": [2, 2, 2],
	"bambooGrove": [2, 2, 3],
	"sunflowerMeadow": [3, 1, 4],
	"geyserBasin": [0, 2, 4],
	"basaltCliffs": [0, 3, 3],
	"coralReefAtoll": [2, 1, 4],
	"mangroveDelta": [2, 1, 3],
	"saltFlats": [0, 2, 3],
	"volcanicCaldera": [0, 3, 4],
	"orchardHillside": [3, 1, 3],
	"chalkCliffs": [1, 2, 4],
	"mixedForest": [1, 2, 3],
	"orchidRainforest": [2, 2, 4],
	"fernJungle": [2, 2, 3],
	"redCanyon": [0, 3, 3],
	"fjordCliff": [1, 2, 4],
	"mistyMoor": [1, 1, 3],
	"cypressSwamp": [1, 2, 3],
	"cedarHighland": [1, 3, 3],
	"heatherMoor": [2, 1, 4],
	"terracedHills": [3, 2, 4],
	"iceCavern": [0, 2, 4],
	"thermalSprings": [1, 2, 4],
	"shellLagoon": [2, 1, 4],
	"craterLake": [1, 1, 5],
	"edelweissMeadow": [2, 1, 5],
}

const RESOURCE_LABELS := {
	"none": ["Keine", "None"],
	"goldOre": ["Golderz", "Gold Ore"],
	"wildWine": ["Wilder Wein", "Wild Wine"],
	"wildWheat": ["Wildweizen", "Wild Wheat"],
	"marble": ["Marmor", "Marble"],
	"copperIron": ["Kupfer & Eisen", "Copper / Iron"],
	"coralFish": ["Korallen & Fisch", "Coral & Fish"],
	"wine": ["Wein", "Wine"],
	"gold": ["Gold", "Gold"],
	"silver": ["Silber", "Silver"],
	"copper": ["Kupfer", "Copper"],
	"coal": ["Kohle", "Coal"],
	"oil": ["Öl", "Oil"],
	"cotton": ["Baumwolle", "Cotton"],
	"diamonds": ["Diamanten", "Diamonds"],
	"fishShoal": ["Fischbestände", "Fish Shoal"],
	"tuna": ["Thunfisch", "Tuna"],
	"crabs": ["Krebse", "Crabs"],
	"pearls": ["Perlen", "Pearls"],
	"amber": ["Bernstein", "Amber"],
	"spices": ["Gewürze", "Spices"],
	"honey": ["Honig", "Honey"],
	"jade": ["Jade", "Jade"],
	"tea": ["Tee", "Tea"],
	"coffee": ["Kaffee", "Coffee"],
	"cocoa": ["Kakao", "Cocoa"],
	"silk": ["Seide", "Silk"],
	"ivory": ["Elfenbein", "Ivory"],
	"salt": ["Salz", "Salt"],
	"obsidian": ["Obsidian", "Obsidian"],
	"truffles": ["Trüffel", "Truffles"],
	"horses": ["Pferde", "Horses"],
}

var world_name: String = ""
var schema_version: int = 0
var width: int = 24
var height: int = 24
var seed_value: int = 0
var scale_mode: String = ""
var heightmap_file: String = ""
var coast_sdf_file: String = ""
var style_profile: Dictionary = {}
var _style_profiles_cache: Dictionary = {} # "tinyglade" / "leckerbissen" -> Dictionary
var asset_manifest: Array[Dictionary] = []
var asset_paths_by_id: Dictionary = {} # assetId -> "res://..."
var asset_licenses_by_id: Dictionary = {} # assetId -> normalized allowed license
var asset_failures: Array[String] = []
var archetypes_by_id: Dictionary = {} # archetypeId -> Dictionary from landscape_archetypes.json
var tiles: Array[Dictionary] = []
var tile_map: Dictionary = {} # "q,r" -> Dictionary
var river_path: Array[Vector2i] = []
var tributary_paths: Array = [] # Array[Array[Vector2i]]
var river_spline: PackedVector2Array = PackedVector2Array()
var tributary_splines: Array = [] # Array[PackedVector2Array]

var hex_radius: float = 3.20
var offset_x: float = 31.869740
var offset_z: float = 26.40
var grid_n: int = 260
var min_x: float = -42.0
var max_x: float = 42.0
var min_z: float = -38.0
var max_z: float = 38.0
var _hm_data: PackedFloat32Array = PackedFloat32Array()
var _local_detail_patch: Dictionary = {}
var _local_detail_patches: Array[Dictionary] = []
var _bypass_local_patch: bool = false
var _is_real_world_earth: bool = false
var _coast_sdf_img: Image = null


func load_all(blueprint_path: String = BLUEPRINT_PATH) -> bool:
	clear_asset_failures()
	clear_local_detail_patches()
	_bypass_local_patch = false
	_is_real_world_earth = false
	var raw_text := FileAccess.get_file_as_string(blueprint_path)
	if raw_text.is_empty():
		record_asset_failure("[BlueprintLoader] Failed to read blueprint: %s" % blueprint_path)
		return false
	if raw_text.unicode_at(0) == 0xFEFF:
		raw_text = raw_text.substr(1)

	var parsed: Variant = JSON.parse_string(raw_text)
	if not (parsed is Dictionary):
		record_asset_failure("[BlueprintLoader] Invalid JSON in %s" % blueprint_path)
		return false

	var bp: Dictionary = parsed
	if not bp.has("schemaVersion"):
		record_asset_failure("[BlueprintLoader] Missing required schemaVersion in %s" % blueprint_path)
		return false
	schema_version = int(bp.get("schemaVersion", -1))
	if schema_version != SUPPORTED_SCHEMA_VERSION:
		record_asset_failure("[BlueprintLoader] Unsupported schemaVersion '%d' in %s (expected %d)." % [
			schema_version, blueprint_path, SUPPORTED_SCHEMA_VERSION
		])
		return false

	world_name = str(bp.get("name", "Civitas 24x24"))
	width = int(bp.get("width", 24))
	height = int(bp.get("height", 24))
	seed_value = int(bp.get("seed", 0))
	scale_mode = str(bp.get("scaleMode", "miniatureWorldPerHex"))
	heightmap_file = str(bp.get("heightmapFile", "")).strip_edges()
	coast_sdf_file = str(bp.get("coastSdfFile", "")).strip_edges()
	style_profile = bp.get("styleProfile", {})

	_style_profiles_cache.clear()
	var loaded_id := str(style_profile.get("id", "")).to_lower()
	if loaded_id.contains("tinyglade"):
		_style_profiles_cache["tinyglade"] = style_profile
	elif loaded_id.contains("leckerbissen"):
		_style_profiles_cache["leckerbissen"] = style_profile

	if not _validate_and_load_asset_manifest(bp, blueprint_path):
		return false

	river_path.clear()
	for rc in bp.get("riverPath", []):
		if rc is Dictionary:
			river_path.append(Vector2i(int(rc.get("q", 0)), int(rc.get("r", 0))))

	tributary_paths.clear()
	var raw_tribs: Variant = bp.get("tributaryRivers", null)
	if raw_tribs is Array:
		for trib in (raw_tribs as Array):
			if trib is Array:
				var path_arr: Array[Vector2i] = []
				for rc in (trib as Array):
					if rc is Dictionary:
						path_arr.append(Vector2i(int(rc.get("q", 0)), int(rc.get("r", 0))))
				if not path_arr.is_empty():
					tributary_paths.append(path_arr)

	if not _load_heightmap_metadata(blueprint_path):
		return false

	_load_landscape_archetypes()

	tiles.clear()
	tile_map.clear()
	var mars_mode := is_mars()
	var moon_mode := is_moon()
	var titan_mode := is_titan()
	for t in bp.get("tiles", []):
		if not (t is Dictionary):
			continue
		var coord: Dictionary = t.get("coord", {})
		var q := int(coord.get("q", 0))
		var r := int(coord.get("r", 0))
		var center := hex_to_world(q, r)
		var biome := str(t.get("biome", "ocean"))
		var resource := str(t.get("resource", "none"))
		var raw_arch: Variant = t.get("archetypeId", null)
		var archetype_id := "" if raw_arch == null else str(raw_arch).strip_edges()
		var labels: Array = MOON_BIOME_LABELS.get(biome, BIOME_LABELS.get(biome, [biome, biome])) if moon_mode else (MARS_BIOME_LABELS.get(biome, BIOME_LABELS.get(biome, [biome, biome])) if mars_mode else BIOME_LABELS.get(biome, [biome, biome]))
		if titan_mode and biome == "ocean":
			labels = ["Titan-Goldener-Methan-See", "Titan Golden Methane Lake"]
		var res_labels: Array = RESOURCE_LABELS.get(resource, [resource, resource])

		var name_de := str(labels[0])
		var name_en := str(labels[1])
		var is_forest := bool(FOREST_BIOMES_FALLBACK.get(biome, false))
		var prop_rules: Array = []
		var is_custom_archetype := false

		if not mars_mode and not moon_mode:
			var base_arch: Variant = archetypes_by_id.get(biome, null)
			if base_arch is Dictionary:
				is_forest = bool((base_arch as Dictionary).get("isForestOrJungle", is_forest))
			if not archetype_id.is_empty() and archetypes_by_id.has(archetype_id):
				var arch_def: Dictionary = archetypes_by_id[archetype_id]
				name_de = str(arch_def.get("displayNameDe", name_de))
				name_en = str(arch_def.get("displayNameEn", name_en))
				is_forest = bool(arch_def.get("isForestOrJungle", is_forest))
				var raw_rules: Variant = arch_def.get("propRules", [])
				if raw_rules is Array:
					prop_rules = raw_rules as Array
				is_custom_archetype = (archetype_id.to_lower() != biome.to_lower())

		var entry := {
			"q": q,
			"r": r,
			"cx": center.x,
			"cz": center.y,
			"biome": biome,
			"archetype_id": archetype_id,
			"is_custom_archetype": is_custom_archetype,
			"is_forest": is_forest,
			"prop_rules": prop_rules,
			"elevation": str(t.get("elevation", "l1Lowland")),
			"resource": resource,
			"has_river": bool(t.get("hasRiver", false)),
			"human_structures": int(t.get("humanStructureCount", 0)),
			"height_offset": float(t.get("heightOffset", 0.0)),
			"rotation_deg": float(t.get("rotationDegrees", 0.0)),
			"name_de": name_de,
			"name_en": name_en,
			"res_de": str(res_labels[0]),
			"res_en": str(res_labels[1]),
		}
		tiles.append(entry)
		tile_map["%d,%d" % [q, r]] = entry

	return true


func _load_landscape_archetypes() -> void:
	archetypes_by_id.clear()
	if not FileAccess.file_exists(ARCHETYPE_CATALOG_PATH):
		return
	var raw_text := FileAccess.get_file_as_string(ARCHETYPE_CATALOG_PATH)
	if raw_text.is_empty():
		return
	if raw_text.unicode_at(0) == 0xFEFF:
		raw_text = raw_text.substr(1)
	var parsed: Variant = JSON.parse_string(raw_text)
	if not (parsed is Dictionary):
		push_warning("[BlueprintLoader] Invalid JSON in %s" % ARCHETYPE_CATALOG_PATH)
		return
	var raw_list: Variant = (parsed as Dictionary).get("archetypes", [])
	if not (raw_list is Array):
		return
	for item in (raw_list as Array):
		if item is Dictionary:
			var aid := str((item as Dictionary).get("id", "")).strip_edges()
			if not aid.is_empty():
				archetypes_by_id[aid] = item as Dictionary


func is_mars() -> bool:
	var sid := str(style_profile.get("id", "")).to_lower()
	return sid.contains("mars") or world_name.to_lower().contains("mars")


func is_moon() -> bool:
	var sid := str(style_profile.get("id", "")).to_lower()
	var wn := world_name.to_lower()
	return sid.contains("moon") or wn.contains("mond —") or wn.begins_with("mond") or wn.contains("moon")


func is_europa() -> bool:
	var sid := str(style_profile.get("id", "")).to_lower()
	var wn := world_name.to_lower()
	return sid.contains("europa") or wn.contains("europa")


func is_titan() -> bool:
	var sid := str(style_profile.get("id", "")).to_lower()
	var wn := world_name.to_lower()
	return sid.contains("titan") or wn.contains("titan")


func clear_asset_failures() -> void:
	asset_failures.clear()


func record_asset_failure(message: String) -> void:
	asset_failures.append(message)
	push_error(message)


func has_asset_failures() -> bool:
	return not asset_failures.is_empty()


func resolve_asset(asset_id: String) -> String:
	if asset_paths_by_id.has(asset_id) and asset_licenses_by_id.has(asset_id):
		return str(asset_paths_by_id[asset_id])
	record_asset_failure("[BlueprintLoader] Strict Asset-Manifest Gate: required asset '%s' is missing from validated manifest or lacks an allowed license (CC0 / AuthoredOriginal)." % asset_id)
	return ""


func _is_allowed_license(raw_license: String) -> bool:
	var norm := raw_license.strip_edges().to_lower().replace(" ", "").replace("-", "").replace("_", "")
	return norm == "cc0" or norm == "cc0publicdomain" or norm == "cc01.0" or norm == "cc010" or norm == "authoredoriginal"


func get_style_profile_for(style_key: String) -> Dictionary:
	var key := "tinyglade" if (style_key == "tinyglade" or style_key == "wegc") else "leckerbissen"
	if _style_profiles_cache.has(key):
		return _style_profiles_cache[key]

	var size_tag := "40x40" if width >= 36 else ("32x32" if width >= 28 else ("24x24" if width >= 20 else ("12x12" if width >= 10 else "5x5")))
	var suffix := "wegC" if key == "tinyglade" else "leckerbissen"
	var sibling_path := "res://data/showcase_%s_%s.json" % [size_tag, suffix]
	var raw_text := FileAccess.get_file_as_string(sibling_path)
	if not raw_text.is_empty():
		if raw_text.unicode_at(0) == 0xFEFF:
			raw_text = raw_text.substr(1)
		var parsed: Variant = JSON.parse_string(raw_text)
		if parsed is Dictionary:
			var prof: Dictionary = (parsed as Dictionary).get("styleProfile", {})
			if not prof.is_empty():
				_style_profiles_cache[key] = prof
				return prof

	return style_profile


func set_active_style_profile(style_key: String) -> Dictionary:
	style_profile = get_style_profile_for(style_key)
	return style_profile


func _validate_and_load_asset_manifest(bp: Dictionary, blueprint_path: String) -> bool:
	asset_manifest.clear()
	asset_paths_by_id.clear()
	asset_licenses_by_id.clear()
	var raw_manifest: Variant = bp.get("assetManifest", bp.get("asset_manifest", null))
	if not (raw_manifest is Array) or (raw_manifest as Array).is_empty():
		push_error("[BlueprintLoader] Asset manifest missing or empty in %s (Zero Procedural Placeholders gate)." % blueprint_path)
		return false

	var seen_ids: Dictionary = {}
	for entry_var in (raw_manifest as Array):
		if not (entry_var is Dictionary):
			push_error("[BlueprintLoader] Invalid non-dictionary entry in assetManifest of %s." % blueprint_path)
			return false
		var entry: Dictionary = entry_var
		var asset_id := str(entry.get("assetId", entry.get("asset_id", ""))).strip_edges()
		if asset_id.is_empty():
			push_error("[BlueprintLoader] Asset manifest entry missing assetId in %s." % blueprint_path)
			return false
		if seen_ids.has(asset_id):
			push_error("[BlueprintLoader] Duplicate assetId '%s' in %s." % [asset_id, blueprint_path])
			return false
		seen_ids[asset_id] = true

		var is_placeholder := bool(entry.get("isProceduralPlaceholder", false)) or bool(entry.get("procedural_placeholder", false))
		if is_placeholder:
			push_error("[BlueprintLoader] REJECTED asset '%s' in %s: procedural_placeholder == true violates Zero Procedural Placeholders gate!" % [asset_id, blueprint_path])
			return false

		var rel_path := str(entry.get("relativePath", entry.get("relative_path", ""))).strip_edges()
		if rel_path.is_empty() or rel_path.contains(".."):
			push_error("[BlueprintLoader] Invalid relativePath '%s' for asset '%s' in %s." % [rel_path, asset_id, blueprint_path])
			return false

		var prov: Variant = entry.get("provenance", null)
		if not (prov is Dictionary):
			push_error("[BlueprintLoader] Asset '%s' missing provenance metadata in %s." % [asset_id, blueprint_path])
			return false
		var prov_dict: Dictionary = prov
		var source_name := str(prov_dict.get("sourceName", prov_dict.get("source_name", ""))).strip_edges()
		var author := str(prov_dict.get("author", "")).strip_edges()
		var license_str := str(prov_dict.get("license", "")).strip_edges()
		if source_name.is_empty() or author.is_empty():
			push_error("[BlueprintLoader] Asset '%s' has incomplete provenance (sourceName/author) in %s." % [asset_id, blueprint_path])
			return false
		if not _is_allowed_license(license_str):
			push_error("[BlueprintLoader] REJECTED asset '%s' in %s: license '%s' is not in allowed set (CC0 / AuthoredOriginal)." % [asset_id, blueprint_path, license_str])
			return false

		asset_manifest.append(entry)
		asset_paths_by_id[asset_id] = "res://" + rel_path
		asset_licenses_by_id[asset_id] = license_str

	return true


func _normalize_package_res_path(raw_path: String) -> String:
	var p := raw_path.strip_edges().replace("\\", "/")
	if p.is_empty() or p.contains(".."):
		return ""
	if p.begins_with("res://"):
		return p
	return "res://" + p.trim_prefix("/")


func _load_heightmap_metadata(blueprint_path: String) -> bool:
	var hm_bin_path := ""
	var hm_json_path := ""

	if not heightmap_file.is_empty():
		hm_bin_path = _normalize_package_res_path(heightmap_file)
		if hm_bin_path.is_empty():
			record_asset_failure("[BlueprintLoader] Invalid heightmapFile '%s' in %s." % [heightmap_file, blueprint_path])
			return false
		if hm_bin_path.ends_with(".bin"):
			hm_json_path = hm_bin_path.substr(0, hm_bin_path.length() - 4) + ".json"
		else:
			hm_json_path = hm_bin_path + ".json"
	else:
		# Legacy fallback for blueprints without explicit package heightmapFile
		hm_bin_path = "res://data/terrain_heightmap_12x12.bin" if width >= 10 else "res://data/terrain_heightmap.bin"
		hm_json_path = "res://data/terrain_heightmap_12x12.json" if width >= 10 else "res://data/terrain_heightmap.json"

	if not coast_sdf_file.is_empty():
		var sdf_res := _normalize_package_res_path(coast_sdf_file)
		if sdf_res.is_empty() or not FileAccess.file_exists(sdf_res):
			record_asset_failure("[BlueprintLoader] Package coastSdfFile '%s' is invalid or missing for %s." % [coast_sdf_file, blueprint_path])
			return false
		var sdf_img := Image.new()
		if sdf_img.load(ProjectSettings.globalize_path(sdf_res)) == OK:
			_coast_sdf_img = sdf_img
	else:
		_coast_sdf_img = null

	var meta_text := FileAccess.get_file_as_string(hm_json_path)
	if meta_text.is_empty():
		record_asset_failure("[BlueprintLoader] Failed to load heightmap metadata '%s' for %s." % [hm_json_path, blueprint_path])
		return false

	var meta: Variant = JSON.parse_string(meta_text)
	if not (meta is Dictionary):
		record_asset_failure("[BlueprintLoader] Invalid heightmap metadata JSON in '%s'." % hm_json_path)
		return false

	grid_n = int(meta.get("grid_n", 512 if width >= 20 else (260 if width >= 10 else 220)))
	min_x = float(meta.get("min_x", -102.0 if width >= 28 else (-76.0 if width >= 20 else (-42.0 if width >= 10 else -24.0))))
	max_x = float(meta.get("max_x", 102.0 if width >= 28 else (76.0 if width >= 20 else (42.0 if width >= 10 else 24.0))))
	min_z = float(meta.get("min_z", -88.0 if width >= 28 else (-66.0 if width >= 20 else (-38.0 if width >= 10 else -21.0))))
	max_z = float(meta.get("max_z", 88.0 if width >= 28 else (66.0 if width >= 20 else (38.0 if width >= 10 else 21.0))))
	hex_radius = float(meta.get("hex_radius", 3.20))
	offset_x = float(meta.get("offset_x", ((width - 1) * 0.5 + 0.25) * sqrt(3.0) * hex_radius))
	offset_z = float(meta.get("offset_z", ((height - 1) * 0.5) * 1.5 * hex_radius))
	river_spline.clear()
	for pt in meta.get("river_spline", []):
		if pt is Array and pt.size() >= 2:
			river_spline.append(Vector2(float(pt[0]), float(pt[1])))
	tributary_splines.clear()
	for sp in meta.get("tributary_splines", []):
		if sp is Array:
			var sp_arr := PackedVector2Array()
			for pt in (sp as Array):
				if pt is Array and pt.size() >= 2:
					sp_arr.append(Vector2(float(pt[0]), float(pt[1])))
			if sp_arr.size() >= 2:
				tributary_splines.append(sp_arr)

	var f := FileAccess.open(hm_bin_path, FileAccess.READ)
	if f == null:
		record_asset_failure("[BlueprintLoader] Failed to open heightmap binary '%s' for %s." % [hm_bin_path, blueprint_path])
		return false
	var raw := f.get_buffer(f.get_length())
	_hm_data = raw.to_float32_array()
	f.close()
	if _hm_data.size() < grid_n * grid_n:
		record_asset_failure("[BlueprintLoader] Heightmap '%s' has %d floats, expected %d (%dx%d)." % [
			hm_bin_path, _hm_data.size(), grid_n * grid_n, grid_n, grid_n
		])
		return false
	return true


func hex_to_world(q: int, r: int) -> Vector2:
	var dx := sqrt(3.0) * hex_radius
	var dz := 1.5 * hex_radius
	var wx := dx * (float(q) + (0.5 if (r & 1) != 0 else 0.0)) - offset_x
	var wz := dz * float(r) - offset_z
	return Vector2(wx, wz)


func world_to_hex(wx: float, wz: float) -> Vector2i:
	var px := wx + offset_x
	var pz := wz + offset_z
	var qf := (0.577350269 * px - 0.333333333 * pz) / hex_radius
	var rf := (0.666666667 * pz) / hex_radius
	var sf := -qf - rf
	var rq := roundf(qf)
	var rr := roundf(rf)
	var rs := roundf(sf)
	var dq := absf(rq - qf)
	var dr := absf(rr - rf)
	var ds := absf(rs - sf)
	if dq > dr and dq > ds:
		rq = -rr - rs
	elif dr > ds:
		rr = -rq - rs
	var q_oddr := int(rq + floorf(rr * 0.5))
	return Vector2i(q_oddr, int(rr))


func get_tile(q: int, r: int) -> Dictionary:
	return tile_map.get("%d,%d" % [q, r], {})


func get_elevation_label(elev_key: String) -> String:
	return str(ELEVATION_LABELS.get(elev_key, elev_key))


func get_tile_yields(tile: Dictionary) -> Dictionary:
	var biome := str(tile.get("biome", "ocean"))
	var res := str(tile.get("resource", "none"))
	var has_river := bool(tile.get("has_river", false))
	var base: Array = BIOME_BASE_YIELDS.get(biome, [1, 1, 1])
	var food: int = int(base[0])
	var prod: int = int(base[1])
	var beauty: int = int(base[2])
	var fresh_water := has_river or biome == "crystalPond" or biome == "glacialLake" or biome == "desertOasis"
	if has_river:
		food += 1
		beauty += 1
	match res:
		"goldOre", "gold":
			prod += 1
			beauty += 2
		"silver":
			prod += 1
			beauty += 2
		"wildWine", "wine":
			food += 1
			beauty += 2
		"wildWheat":
			food += 2
		"marble":
			prod += 1
			beauty += 1
		"copperIron", "copper":
			prod += 2
		"coal":
			food -= 1
			prod += 2
		"oil":
			food -= 1
			prod += 3
		"cotton":
			food += 1
			prod += 1
			beauty += 1
		"diamonds":
			prod += 1
			beauty += 3
		"coralFish", "fishShoal":
			food += 2
		"tuna":
			food += 3
		"crabs":
			food += 2
			beauty += 1
		"pearls":
			food += 1
			beauty += 3
		"amber":
			beauty += 2
		"spices":
			food += 1
			beauty += 2
		"honey":
			food += 2
			beauty += 1
		"jade":
			prod += 1
			beauty += 2
		"tea":
			food += 1
			beauty += 3
		"coffee":
			food += 1
			prod += 1
			beauty += 2
		"cocoa":
			food += 2
			beauty += 2
		"silk":
			beauty += 3
		"ivory":
			prod += 1
			beauty += 2
		"salt":
			food += 1
			prod += 2
		"obsidian":
			prod += 2
			beauty += 2
		"truffles":
			food += 2
			beauty += 2
		"horses":
			food += 1
			prod += 2
	food = maxi(food, 0)
	return {
		"food": food,
		"production": prod,
		"beauty": beauty,
		"fresh_water": fresh_water,
	}


func terrain_height_coarse(gx: float, gz: float) -> float:
	if _hm_data.is_empty():
		return 0.45
	var u := clampf((gx - min_x) / (max_x - min_x), 0.0, 1.0)
	var v := clampf((gz - min_z) / (max_z - min_z), 0.0, 1.0)
	var fx := u * float(grid_n - 1)
	var fz := v * float(grid_n - 1)
	var x0 := int(floorf(fx))
	var z0 := int(floorf(fz))
	var x1 := mini(x0 + 1, grid_n - 1)
	var z1 := mini(z0 + 1, grid_n - 1)
	var tx := fx - float(x0)
	var tz := fz - float(z0)
	var h00 := _hm_data[z0 * grid_n + x0]
	var h10 := _hm_data[z0 * grid_n + x1]
	var h01 := _hm_data[z1 * grid_n + x0]
	var h11 := _hm_data[z1 * grid_n + x1]
	return lerpf(lerpf(h00, h10, tx), lerpf(h01, h11, tx), tz)


func clear_local_detail_patches() -> void:
	_local_detail_patches.clear()
	_local_detail_patch = {}


func set_local_detail_patches(patches: Array) -> void:
	_local_detail_patches.clear()
	for p in patches:
		if p is Dictionary and not (p as Dictionary).is_empty():
			_local_detail_patches.append(p as Dictionary)
	_local_detail_patch = _local_detail_patches[0] if not _local_detail_patches.is_empty() else {}


func get_local_detail_patches() -> Array[Dictionary]:
	if not _local_detail_patches.is_empty():
		return _local_detail_patches
	if not _local_detail_patch.is_empty():
		return [_local_detail_patch]
	return []


func has_local_detail_patches() -> bool:
	return not _local_detail_patches.is_empty() or not _local_detail_patch.is_empty()


func terrain_height(gx: float, gz: float) -> float:
	if not _bypass_local_patch and has_local_detail_patches():
		for patch in get_local_detail_patches():
			var pmin_x: float = float(patch["min_x"])
			var pmax_x: float = float(patch["max_x"])
			var pmin_z: float = float(patch["min_z"])
			var pmax_z: float = float(patch["max_z"])
			if gx >= pmin_x and gx <= pmax_x and gz >= pmin_z and gz <= pmax_z:
				var pnx: int = int(patch["nx"])
				var pnz: int = int(patch["nz"])
				var phm: PackedFloat32Array = patch["hm"]
				var pu := clampf((gx - pmin_x) / maxf(pmax_x - pmin_x, 1e-5), 0.0, 1.0)
				var pv := clampf((gz - pmin_z) / maxf(pmax_z - pmin_z, 1e-5), 0.0, 1.0)
				var pfx := pu * float(pnx - 1)
				var pfz := pv * float(pnz - 1)
				var px0 := int(floorf(pfx))
				var pz0 := int(floorf(pfz))
				var px1 := mini(px0 + 1, pnx - 1)
				var pz1 := mini(pz0 + 1, pnz - 1)
				var ptx := pfx - float(px0)
				var ptz := pfz - float(pz0)
				var ph00 := phm[pz0 * pnx + px0]
				var ph10 := phm[pz0 * pnx + px1]
				var ph01 := phm[pz1 * pnx + px0]
				var ph11 := phm[pz1 * pnx + px1]
				# Exact barycentric triangle height matching mesh diagonals (a-b-c / b-d-c) -> 0.000 m mesh delta!
				if ptx + ptz <= 1.0:
					return ph00 + ptx * (ph10 - ph00) + ptz * (ph01 - ph00)
				return ph11 + (1.0 - ptx) * (ph01 - ph11) + (1.0 - ptz) * (ph10 - ph11)
	return terrain_height_coarse(gx, gz)


func coast_sdf_offshore(gx: float, gz: float) -> float:
	# Returns signed offshore distance in meters (> 0.0 is open water offshore, <= 0.0 is land/inland),
	# matching wegC_ocean.gdshader: sdf_m = cs.r * 16.0 - 6.0.
	if _coast_sdf_img == null:
		return -terrain_height(gx, gz) * 4.0
	var u := clampf((gx - min_x) / (max_x - min_x), 0.001, 0.999)
	var v := clampf((gz - min_z) / (max_z - min_z), 0.001, 0.999)
	var px := clampi(int(roundf(u * float(_coast_sdf_img.get_width() - 1))), 0, _coast_sdf_img.get_width() - 1)
	var pz := clampi(int(roundf(v * float(_coast_sdf_img.get_height() - 1))), 0, _coast_sdf_img.get_height() - 1)
	var c := _coast_sdf_img.get_pixel(px, pz)
	return c.r * 16.0 - 6.0


func _dist_to_spline(spline: PackedVector2Array, p: Vector2) -> float:
	if spline.size() < 2:
		return 99.0
	var best_d2 := 1e9
	for i in range(spline.size() - 1):
		var a := spline[i]
		var b := spline[i + 1]
		var ab := b - a
		var ab2 := ab.length_squared()
		var t := 0.0 if ab2 < 1e-6 else clampf((p - a).dot(ab) / ab2, 0.0, 1.0)
		var proj := a + ab * t
		var d2 := p.distance_squared_to(proj)
		if d2 < best_d2:
			best_d2 = d2
	return sqrt(best_d2)


func distance_to_river(gx: float, gz: float) -> float:
	var p := Vector2(gx, gz)
	var best := _dist_to_spline(river_spline, p)
	for sp in tributary_splines:
		best = minf(best, _dist_to_spline(sp, p))
	return best


func color_from_dict(d: Dictionary, fallback: Color = Color.WHITE) -> Color:
	if d.is_empty():
		return fallback
	return Color(
		float(d.get("r", fallback.r)),
		float(d.get("g", fallback.g)),
		float(d.get("b", fallback.b)),
		float(d.get("a", fallback.a))
	)
