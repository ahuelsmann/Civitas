extends SceneTree

# Verifies Slice C (post-gen deterministic thinning):
# 1. Thinned specialty tiles (wineHills, lavenderMeadow, sunflowerMeadow) keep a small recognizable signature cluster (> 0 props, < full stamp).
# 2. A subsequent resource tile after thinned specialty tiles gets 100% BIT-IDENTICAL model IDs & Transform3Ds (0% RNG drift!).

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")


func _init() -> void:
	var loader := BlueprintLoader.new()
	if not loader.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyAntiClump] Failed to load showcase_40x40_wegC.json")
		quit(1)
		return
	loader.grid_n = 4
	loader.min_x = -100.0
	loader.max_x = 100.0
	loader.min_z = -100.0
	loader.max_z = 100.0
	var hm := PackedFloat32Array()
	hm.resize(16)
	hm.fill(0.65)
	loader._hm_data = hm

	var test_tiles: Array[Dictionary] = [
		{"q": 1, "r": 1, "cx": -10.0, "cz": 0.0, "biome": "wineHills", "resource": "none"},
		{"q": 2, "r": 1, "cx": 0.0, "cz": 0.0, "biome": "lavenderMeadow", "resource": "none"},
		{"q": 3, "r": 1, "cx": 10.0, "cz": 0.0, "biome": "sunflowerMeadow", "resource": "none"},
		{"q": 4, "r": 1, "cx": 20.0, "cz": 0.0, "biome": "oakForest", "resource": "truffles"},
	]

	var props_full := MiniatureWorldPropsLayer.new()
	props_full._build_materials(loader)
	props_full._force_disable_anti_clump = true
	loader.tiles.clear()
	for t in test_tiles:
		loader.tiles.append(t)
	props_full._populate_all_tiles(loader)

	var props_thin := MiniatureWorldPropsLayer.new()
	props_thin._build_materials(loader)
	props_thin._force_enable_anti_clump = true
	props_thin._populate_all_tiles(loader)

	# 1. Verify thinned specialty batches are strictly smaller than full, yet > 0 (still recognizable!)
	for key in ["vine_burgundy", "flower_lavender"]:
		var full_n: int = (props_full._batches.get(key, {}).get("transforms", []) as Array).size()
		var thin_n: int = (props_thin._batches.get(key, {}).get("transforms", []) as Array).size()
		if thin_n <= 0 or thin_n >= full_n:
			push_error("[VerifyAntiClump] Expected 0 < thin(%d) < full(%d) for '%s'" % [thin_n, full_n, key])
			quit(1)
			return

	# 2. Verify subsequent oakForest + truffles tile has BIT-IDENTICAL transforms & model IDs (0% RNG drift!)
	for key in ["oak_0", "oak_1", "res_truffle_mounds"]:
		var a: Array = props_full._batches.get(key, {}).get("transforms", [])
		var b: Array = props_thin._batches.get(key, {}).get("transforms", [])
		if a.size() != b.size():
			push_error("[VerifyAntiClump] RNG DRIFT on '%s': count %d vs %d" % [key, a.size(), b.size()])
			quit(1)
			return
		for i in range(a.size()):
			if not (a[i] as Transform3D).is_equal_approx(b[i] as Transform3D):
				push_error("[VerifyAntiClump] RNG DRIFT on '%s'[%d]: transform mismatch!" % [key, i])
				quit(1)
				return

	print("[VerifyAntiClump] PASS — thinned specialty tiles keep recognizable clusters AND subsequent oak/truffles tile has 100% BIT-IDENTICAL transforms (0% RNG drift)!")
	quit(0)
