extends SceneTree

# Verifies Slice C v2 (post-gen deterministic thinning + obstacle cleanup):
# 1. Thinned specialty tiles (wineHills, lavenderMeadow, sunflowerMeadow) keep a small recognizable signature cluster
#    (0 < thin < full) for vine_burgundy, flower_lavender AND sunflower_patch.
# 2. ALL props (batch keys, asset_ids, Transform3Ds) on the subsequent oakForest + truffles tile (x >= 15.0) are
#    non-empty and EXACTLY equal (==) with 0% RNG drift.
# 3. ZERO orphan entries in _obstacle_cells: every registered obstacle in props_thin matches an existing kept prop
#    in props_thin._batches, and total obstacle count strictly shrinks compared to props_full.

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")


func _collect_subsequent_tile_props(props: RefCounted, min_x: float) -> Dictionary:
	var out: Dictionary = {}
	for k in props._batches.keys():
		var b: Dictionary = props._batches[k]
		var xforms: Array = b.get("transforms", [])
		var matched: Array[Transform3D] = []
		for xf in xforms:
			var t := xf as Transform3D
			if t.origin.x >= min_x:
				matched.append(t)
		if not matched.is_empty():
			out[k] = {
				"asset_id": str(b.get("asset_id", "")),
				"transforms": matched,
			}
	return out


func _count_unique_obstacles(obs_cells: Dictionary) -> Dictionary:
	var unique: Dictionary = {}
	for cell in obs_cells.values():
		for entry in (cell as Array[Vector3]):
			unique[entry] = true
	return unique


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

	# 1. Verify ALL THREE thinned specialty batches (vine, lavender, sunflower) are strictly smaller than full, yet > 0!
	for key in ["vine_burgundy", "flower_lavender", "sunflower_patch"]:
		var full_n: int = (props_full._batches.get(key, {}).get("transforms", []) as Array).size()
		var thin_n: int = (props_thin._batches.get(key, {}).get("transforms", []) as Array).size()
		if thin_n <= 0 or thin_n >= full_n:
			push_error("[VerifyAntiClump] Expected 0 < thin(%d) < full(%d) for '%s'" % [thin_n, full_n, key])
			quit(1)
			return

	# 2. Verify ALL props on subsequent oakForest + truffles tile (x >= 15.0) are non-empty & EXACTLY equal (==)
	var sub_full := _collect_subsequent_tile_props(props_full, 15.0)
	var sub_thin := _collect_subsequent_tile_props(props_thin, 15.0)
	if sub_full.is_empty() or not sub_full.has("res_truffle_mounds"):
		push_error("[VerifyAntiClump] Subsequent oak/truffles tile produced no expected props: %s" % str(sub_full.keys()))
		quit(1)
		return
	var keys_full := sub_full.keys()
	var keys_thin := sub_thin.keys()
	keys_full.sort()
	keys_thin.sort()
	if keys_full != keys_thin:
		push_error("[VerifyAntiClump] RNG DRIFT: subsequent tile batch keys differ: %s vs %s" % [str(keys_full), str(keys_thin)])
		quit(1)
		return
	var total_checked := 0
	for k in keys_full:
		var bf: Dictionary = sub_full[k]
		var bt: Dictionary = sub_thin[k]
		if str(bf["asset_id"]) != str(bt["asset_id"]):
			push_error("[VerifyAntiClump] RNG DRIFT on '%s': asset_id '%s' vs '%s'" % [k, str(bf["asset_id"]), str(bt["asset_id"])])
			quit(1)
			return
		var af: Array = bf["transforms"]
		var at: Array = bt["transforms"]
		if af.size() != at.size():
			push_error("[VerifyAntiClump] RNG DRIFT on '%s': count %d vs %d" % [k, af.size(), at.size()])
			quit(1)
			return
		for i in range(af.size()):
			if (af[i] as Transform3D) != (at[i] as Transform3D):
				push_error("[VerifyAntiClump] RNG DRIFT on '%s'[%d]: exact Transform3D != mismatch!" % [k, i])
				quit(1)
				return
			total_checked += 1

	# 3. Verify ZERO orphan obstacles in props_thin._obstacle_cells
	var expected_obs: Dictionary = {}
	for k in props_thin._batches.keys():
		var xforms: Array = props_thin._batches[k]["transforms"]
		for xf in xforms:
			var t := xf as Transform3D
			var r := props_thin._get_obstacle_radius_for_batch(k, t)
			if r > 0.01:
				expected_obs[Vector3(t.origin.x, t.origin.z, r)] = true

	var actual_thin_obs := _count_unique_obstacles(props_thin._obstacle_cells)
	var actual_full_obs := _count_unique_obstacles(props_full._obstacle_cells)
	if actual_thin_obs.size() >= actual_full_obs.size():
		push_error("[VerifyAntiClump] Expected fewer obstacles after thinning: thin=%d vs full=%d" % [actual_thin_obs.size(), actual_full_obs.size()])
		quit(1)
		return
	for obs_entry in actual_thin_obs.keys():
		if not expected_obs.has(obs_entry):
			push_error("[VerifyAntiClump] ORPHAN OBSTACLE in _obstacle_cells with no matching kept prop: %s" % str(obs_entry))
			quit(1)
			return
	if actual_thin_obs.size() != expected_obs.size():
		push_error("[VerifyAntiClump] Obstacle count mismatch: actual=%d vs expected=%d" % [actual_thin_obs.size(), expected_obs.size()])
		quit(1)
		return

	print("[VerifyAntiClump] PASS — vine/lavender/sunflower thinned, all %d subsequent-tile transforms & asset_ids exact-equal (==, 0%% RNG drift), and %d/%d obstacles exact-matched with ZERO orphans!" % [
		total_checked, actual_thin_obs.size(), actual_full_obs.size()
	])
	quit(0)
