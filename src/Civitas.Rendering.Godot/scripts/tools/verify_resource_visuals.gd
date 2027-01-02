extends SceneTree

# Real Godot headless runtime verification for Civitas 3 Slice B (All Resources Visible):
# Exercises the REAL _populate_all_tiles(loader) dispatcher across:
# - Ocean tiles with REAL underwater height (-1.20 m): pearls & coralFish (distinct assets!)
# - Custom-archetype tiles (is_custom_archetype=true) with marble (verifies skip_biome_dedup=true through dispatcher!)
# - Mars & Moon crater tiles with REAL negative crater floor height (-0.25 m) through is_mars() / is_moon() branches!
# - All Earth & Exoplanet resources (incl. wildWheat 220-tri sheaf, horses, wine, exo_xenolith, exo_biolum)
# Asserts exact expected batch_key, expected asset_id, and transform proximity to tile center (cx, cz).

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")


func _set_flat_height(loader: RefCounted, h_val: float) -> void:
	loader.grid_n = 4
	loader.min_x = -50.0
	loader.max_x = 50.0
	loader.min_z = -50.0
	loader.max_z = 50.0
	var hm := PackedFloat32Array()
	hm.resize(16)
	hm.fill(h_val)
	loader._hm_data = hm


func _check_case(props: RefCounted, loader: RefCounted, tc: Dictionary) -> String:
	props._batches.clear()
	_set_flat_height(loader, float(tc["height"]))
	var tile := {
		"q": 5, "r": 5, "cx": 2.0, "cz": -3.0,
		"biome": tc["biome"],
		"resource": tc["resource"],
		"is_custom_archetype": tc["custom"],
		"prop_rules": [{"asset": "biome-boulder-stylized-a", "count": 1}] if tc["custom"] else [],
	}
	loader.tiles.clear()
	loader.tiles.append(tile)
	props._populate_all_tiles(loader)

	var exp_batch: String = str(tc["batch"])
	var exp_asset: String = str(tc["asset"])
	if not props._batches.has(exp_batch):
		return "%s: missing expected batch '%s' (got: %s)" % [tc["name"], exp_batch, str(props._batches.keys())]
	var b: Dictionary = props._batches[exp_batch]
	if str(b.get("asset_id", "")) != exp_asset:
		return "%s: batch '%s' has asset '%s', expected '%s'" % [tc["name"], exp_batch, str(b.get("asset_id", "")), exp_asset]
	var xforms: Array = b.get("transforms", [])
	if xforms.is_empty():
		return "%s: batch '%s' has 0 transforms" % [tc["name"], exp_batch]
	var near_ok := false
	for xf in xforms:
		var p: Vector3 = (xf as Transform3D).origin
		if Vector2(p.x - 2.0, p.z - (-3.0)).length() <= 2.6:
			near_ok = true
			break
	if not near_ok:
		return "%s: no transform in batch '%s' near tile center (2.0, -3.0)" % [tc["name"], exp_batch]
	return ""


func _init() -> void:
	var earth_loader := BlueprintLoader.new()
	if not earth_loader.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyResources] Failed to load showcase_40x40_wegC.json")
		quit(1)
		return
	var mars_loader := BlueprintLoader.new()
	if not mars_loader.load_all("res://data/mars_24x24_wegC.json"):
		push_error("[VerifyResources] Failed to load mars_24x24_wegC.json")
		quit(1)
		return
	var moon_loader := BlueprintLoader.new()
	if not moon_loader.load_all("res://data/moon_12x12_wegC.json"):
		push_error("[VerifyResources] Failed to load moon_12x12_wegC.json")
		quit(1)
		return

	var props := MiniatureWorldPropsLayer.new()
	props._build_materials(earth_loader)

	var earth_cases := [
		# Real underwater height (-1.20) through _populate_all_tiles ocean branch!
		{"name": "ocean_pearls", "biome": "ocean", "resource": "pearls", "custom": false, "height": -1.20, "batch": "res_pearl_oysters", "asset": "res-pearl-oysters"},
		{"name": "ocean_coralFish_distinct", "biome": "ocean", "resource": "coralFish", "custom": false, "height": -1.20, "batch": "res_coral_fish", "asset": "res-fish-shoal"},
		# Real custom-archetype path through _populate_all_tiles dispatcher!
		{"name": "custom_archetype_marble", "biome": "marbleOutcrop", "resource": "marble", "custom": true, "height": 0.65, "batch": "marble_rock", "asset": "biome-boulder-stylized-a"},
		{"name": "forest_marble", "biome": "oakForest", "resource": "marble", "custom": false, "height": 0.65, "batch": "marble_rock", "asset": "biome-boulder-stylized-a"},
		{"name": "plains_wildWheat_sheaf", "biome": "wildflowerMeadow", "resource": "wildWheat", "custom": false, "height": 0.65, "batch": "res_wheat_sheaf", "asset": "res-wheat-sheaf"},
		{"name": "forest_wine", "biome": "oakForest", "resource": "wine", "custom": false, "height": 0.65, "batch": "vine_burgundy", "asset": "biome-grapevine"},
		{"name": "forest_wildWine", "biome": "birchForest", "resource": "wildWine", "custom": false, "height": 0.65, "batch": "vine_burgundy", "asset": "biome-grapevine"},
		{"name": "plains_horses", "biome": "wildflowerMeadow", "resource": "horses", "custom": false, "height": 0.65, "batch": "res_horses", "asset": "wildlife-horse"},
		{"name": "forest_goldOre", "biome": "oakForest", "resource": "goldOre", "custom": false, "height": 0.65, "batch": "res_gold_vein", "asset": "res-gold-vein"},
		{"name": "forest_copperIron", "biome": "oakForest", "resource": "copperIron", "custom": false, "height": 0.65, "batch": "res_copper_vein", "asset": "res-copper-vein"},
		{"name": "plains_gold", "biome": "wildflowerMeadow", "resource": "gold", "custom": false, "height": 0.65, "batch": "res_gold_vein", "asset": "res-gold-vein"},
		{"name": "plains_silver", "biome": "wildflowerMeadow", "resource": "silver", "custom": false, "height": 0.65, "batch": "res_silver_vein", "asset": "res-silver-vein"},
		{"name": "plains_copper", "biome": "wildflowerMeadow", "resource": "copper", "custom": false, "height": 0.65, "batch": "res_copper_vein", "asset": "res-copper-vein"},
		{"name": "plains_coal", "biome": "wildflowerMeadow", "resource": "coal", "custom": false, "height": 0.65, "batch": "res_coal_seam", "asset": "res-coal-seam"},
		{"name": "plains_oil", "biome": "wildflowerMeadow", "resource": "oil", "custom": false, "height": 0.65, "batch": "res_oil_seep", "asset": "res-oil-seep"},
		{"name": "plains_diamonds", "biome": "wildflowerMeadow", "resource": "diamonds", "custom": false, "height": 0.65, "batch": "res_diamond_crystal", "asset": "res-diamond-crystal"},
		{"name": "plains_cotton", "biome": "wildflowerMeadow", "resource": "cotton", "custom": false, "height": 0.65, "batch": "res_cotton_bolls", "asset": "res-cotton-bolls"},
		{"name": "plains_amber", "biome": "wildflowerMeadow", "resource": "amber", "custom": false, "height": 0.65, "batch": "res_amber_resin", "asset": "res-amber-resin"},
		{"name": "plains_spices", "biome": "wildflowerMeadow", "resource": "spices", "custom": false, "height": 0.65, "batch": "res_spice_blossoms", "asset": "res-spice-blossoms"},
		{"name": "plains_jade", "biome": "wildflowerMeadow", "resource": "jade", "custom": false, "height": 0.65, "batch": "res_jade_outcrop", "asset": "res-jade-outcrop"},
		{"name": "plains_tea", "biome": "wildflowerMeadow", "resource": "tea", "custom": false, "height": 0.65, "batch": "res_tea_terraces", "asset": "res-tea-terraces"},
		{"name": "plains_coffee", "biome": "wildflowerMeadow", "resource": "coffee", "custom": false, "height": 0.65, "batch": "res_coffee_shrubs", "asset": "res-coffee-shrubs"},
		{"name": "plains_cocoa", "biome": "wildflowerMeadow", "resource": "cocoa", "custom": false, "height": 0.65, "batch": "res_cocoa_pods", "asset": "res-cocoa-pods"},
		{"name": "plains_silk", "biome": "wildflowerMeadow", "resource": "silk", "custom": false, "height": 0.65, "batch": "res_silk_cocoons", "asset": "res-silk-cocoons"},
		{"name": "plains_ivory", "biome": "wildflowerMeadow", "resource": "ivory", "custom": false, "height": 0.65, "batch": "res_ivory_tusks", "asset": "res-ivory-tusks"},
		{"name": "plains_salt", "biome": "wildflowerMeadow", "resource": "salt", "custom": false, "height": 0.65, "batch": "res_salt_crystals", "asset": "res-salt-crystals"},
		{"name": "plains_obsidian", "biome": "wildflowerMeadow", "resource": "obsidian", "custom": false, "height": 0.65, "batch": "res_obsidian_spires", "asset": "res-obsidian-spires"},
		{"name": "plains_truffles", "biome": "wildflowerMeadow", "resource": "truffles", "custom": false, "height": 0.65, "batch": "res_truffle_mounds", "asset": "res-truffle-mounds"},
		{"name": "plains_honey", "biome": "wildflowerMeadow", "resource": "honey", "custom": false, "height": 0.65, "batch": "flower_warm", "asset": "biome-wildflower-a"},
		{"name": "exo_cryonite", "biome": "wildflowerMeadow", "resource": "exo_cryonite", "custom": false, "height": 0.65, "batch": "res_diamond_crystal", "asset": "res-diamond-crystal"},
		{"name": "exo_aether", "biome": "wildflowerMeadow", "resource": "exo_aether", "custom": false, "height": 0.65, "batch": "res_obsidian_spires", "asset": "res-obsidian-spires"},
		{"name": "exo_solarite", "biome": "wildflowerMeadow", "resource": "exo_solarite", "custom": false, "height": 0.65, "batch": "res_amber_resin", "asset": "res-amber-resin"},
		{"name": "exo_titanium", "biome": "wildflowerMeadow", "resource": "exo_titanium", "custom": false, "height": 0.65, "batch": "res_silver_vein", "asset": "res-silver-vein"},
		{"name": "exo_xenolith", "biome": "wildflowerMeadow", "resource": "exo_xenolith", "custom": false, "height": 0.65, "batch": "res_jade_outcrop", "asset": "res-jade-outcrop"},
		{"name": "exo_biolum", "biome": "wildflowerMeadow", "resource": "exo_biolum", "custom": false, "height": 0.65, "batch": "res_spice_blossoms", "asset": "res-spice-blossoms"},
	]

	var mars_cases := [
		{"name": "mars_crater_copper", "biome": "redCanyon", "resource": "copper", "custom": false, "height": -0.25, "batch": "res_copper_vein", "asset": "res-copper-vein"},
		{"name": "mars_crater_obsidian", "biome": "rockyMesa", "resource": "obsidian", "custom": false, "height": -0.25, "batch": "res_obsidian_spires", "asset": "res-obsidian-spires"},
	]

	var moon_cases := [
		{"name": "moon_crater_exo_titanium", "biome": "rockyMesa", "resource": "exo_titanium", "custom": false, "height": -0.25, "batch": "res_silver_vein", "asset": "res-silver-vein"},
		{"name": "moon_crater_silver", "biome": "rockyMesa", "resource": "silver", "custom": false, "height": -0.25, "batch": "res_silver_vein", "asset": "res-silver-vein"},
		{"name": "moon_crater_marble", "biome": "rockyMesa", "resource": "marble", "custom": false, "height": -0.25, "batch": "marble_rock", "asset": "biome-boulder-stylized-a"},
	]

	var failures: Array[String] = []
	for tc in earth_cases:
		var err := _check_case(props, earth_loader, tc)
		if not err.is_empty():
			failures.append(err)
	for tc in mars_cases:
		var err := _check_case(props, mars_loader, tc)
		if not err.is_empty():
			failures.append(err)
	for tc in moon_cases:
		var err := _check_case(props, moon_loader, tc)
		if not err.is_empty():
			failures.append(err)

	var total := earth_cases.size() + mars_cases.size() + moon_cases.size()
	if not failures.is_empty():
		push_error("[VerifyResources] FAILED (%d/%d): %s" % [failures.size(), total, " | ".join(failures)])
		quit(1)
		return

	print("[VerifyResources] PASS — all %d real dispatcher cases (Earth, underwater Ocean Pearls/CoralFish, Custom-Archetype Marble, Mars & Moon negative-crater floors) matched exact batch, asset_id & tile center!" % total)
	quit(0)
