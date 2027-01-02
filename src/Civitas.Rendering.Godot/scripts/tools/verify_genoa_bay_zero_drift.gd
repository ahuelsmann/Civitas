extends SceneTree

# Verifies Genoa Bay-Only slice (Lotse #1423 + Atlas #1426):
# 1. Exact 0% RNG drift: every batch, asset_id, and Transform3D outside the Genoa bay patch is EXACTLY equal (==)
#    with vs. without _local_detail_patch!
# 2. Zero submerged land props inside the Genoa bay patch (all kept land props have new_h >= 0.08).
# 3. Zero orphan entries in _obstacle_cells after clamping submerged bay props.
# 4. Exact triangle-diagonal height match inside _local_detail_patch (0.000 m discrepancy vs. mesh triangle).

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const ProceduralPlanetTerrainGenerator := preload("res://scripts/layers/ProceduralPlanetTerrainGenerator.gd")


func _init() -> void:
	var loader := BlueprintLoader.new()
	if not loader.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyGenoaBay] Failed to load showcase_40x40_wegC.json")
		quit(1)
		return

	# Build real Earth terrain + Genoa Bay-Only detail patch
	ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader)
	if loader._local_detail_patch.is_empty():
		push_error("[VerifyGenoaBay] _local_detail_patch is empty after Earth generation!")
		quit(1)
		return

	var patch := loader._local_detail_patch
	var pmin_x: float = float(patch["min_x"])
	var pmax_x: float = float(patch["max_x"])
	var pmin_z: float = float(patch["min_z"])
	var pmax_z: float = float(patch["max_z"])

	# 1. Verify exact triangle-diagonal height match at a non-grid interior point of the patch
	var pnx: int = int(patch["nx"])
	var pnz: int = int(patch["nz"])
	var phm: PackedFloat32Array = patch["hm"]
	var test_x := lerpf(pmin_x, pmax_x, 0.37)
	var test_z := lerpf(pmin_z, pmax_z, 0.61)
	var pu := (test_x - pmin_x) / (pmax_x - pmin_x)
	var pv := (test_z - pmin_z) / (pmax_z - pmin_z)
	var px0 := int(floorf(pu * float(pnx - 1)))
	var pz0 := int(floorf(pv * float(pnz - 1)))
	var ptx := pu * float(pnx - 1) - float(px0)
	var ptz := pv * float(pnz - 1) - float(pz0)
	var ph00 := phm[pz0 * pnx + px0]
	var ph10 := phm[pz0 * pnx + mini(px0 + 1, pnx - 1)]
	var ph01 := phm[mini(pz0 + 1, pnz - 1) * pnx + px0]
	var ph11 := phm[mini(pz0 + 1, pnz - 1) * pnx + mini(px0 + 1, pnx - 1)]
	var tri_h := (ph00 + ptx * (ph10 - ph00) + ptz * (ph01 - ph00)) if (ptx + ptz <= 1.0) else (ph11 + (1.0 - ptx) * (ph01 - ph11) + (1.0 - ptz) * (ph10 - ph11))
	var queried_h := loader.terrain_height(test_x, test_z)
	if absf(queried_h - tri_h) > 1e-5:
		push_error("[VerifyGenoaBay] Triangle height mismatch: queried=%.6f vs tri=%.6f" % [queried_h, tri_h])
		quit(1)
		return

	# Select a deterministic subset of tiles: some inside Genoa bay patch + several outside (before & after!)
	var subset: Array[Dictionary] = []
	var inside_count := 0
	var outside_count := 0
	for tile in loader.tiles:
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])
		var in_patch := (cx >= pmin_x - 2.0 and cx <= pmax_x + 2.0 and cz >= pmin_z - 2.0 and cz <= pmax_z + 2.0)
		if in_patch and str(tile.get("biome", "")) != "ocean" and inside_count < 12:
			subset.append(tile)
			inside_count += 1
		elif not in_patch and str(tile.get("biome", "")) == "oakForest" and outside_count < 6:
			subset.append(tile)
			outside_count += 1
		if inside_count >= 12 and outside_count >= 6:
			break

	loader.tiles.clear()
	for t in subset:
		loader.tiles.append(t)

	# Run WITH Genoa bay patch
	var props_with := MiniatureWorldPropsLayer.new()
	props_with._build_materials(loader)
	props_with._populate_all_tiles(loader)

	# Run WITHOUT Genoa bay patch
	loader._local_detail_patch = {}
	var props_without := MiniatureWorldPropsLayer.new()
	props_without._build_materials(loader)
	props_without._populate_all_tiles(loader)
	loader._local_detail_patch = patch

	# 2. Verify EVERY transform outside patch is EXACTLY equal (==) in both runs
	var checked_outside := 0
	for k in props_without._batches.keys():
		var a: Array = props_without._batches[k]["transforms"]
		var b: Array = props_with._batches.get(k, {}).get("transforms", [])
		var out_a: Array[Transform3D] = []
		var out_b: Array[Transform3D] = []
		for xf in a:
			var t := xf as Transform3D
			if not (t.origin.x >= pmin_x and t.origin.x <= pmax_x and t.origin.z >= pmin_z and t.origin.z <= pmax_z):
				out_a.append(t)
		for xf in b:
			var t := xf as Transform3D
			if not (t.origin.x >= pmin_x and t.origin.x <= pmax_x and t.origin.z >= pmin_z and t.origin.z <= pmax_z):
				out_b.append(t)
		if out_a.size() != out_b.size():
			push_error("[VerifyGenoaBay] RNG DRIFT outside patch on '%s': %d vs %d" % [k, out_a.size(), out_b.size()])
			quit(1)
			return
		for i in range(out_a.size()):
			if out_a[i] != out_b[i]:
				push_error("[VerifyGenoaBay] RNG DRIFT outside patch on '%s'[%d]: exact Transform3D != mismatch!" % [k, i])
				quit(1)
				return
			checked_outside += 1

	if checked_outside == 0:
		push_error("[VerifyGenoaBay] No outside-patch props checked!")
		quit(1)
		return

	# 3. Verify ZERO submerged land props inside patch & ZERO orphan obstacles
	var expected_obs: Dictionary = {}
	for k in props_with._batches.keys():
		var ks := str(k)
		var is_water_or_mtn: bool = ks.begins_with("alpine_massif") or ks.begins_with("coral_") or ks.begins_with("sea_ice") or ks.begins_with("iceberg") or ks == "res_pearl_oysters" or ks == "res_coral_fish"
		for xf in props_with._batches[k]["transforms"]:
			var t := xf as Transform3D
			var r := props_with._get_obstacle_radius_for_batch(k, t)
			if r > 0.01:
				expected_obs[Vector3(t.origin.x, t.origin.z, r)] = true
			if not is_water_or_mtn and t.origin.x >= pmin_x and t.origin.x <= pmax_x and t.origin.z >= pmin_z and t.origin.z <= pmax_z:
				var h := loader.terrain_height(t.origin.x, t.origin.z)
				if h < 0.08:
					push_error("[VerifyGenoaBay] Submerged land prop '%s' inside bay at (%.2f, %.2f) h=%.3f!" % [k, t.origin.x, t.origin.z, h])
					quit(1)
					return

	for cell in props_with._obstacle_cells.values():
		for entry in (cell as Array[Vector3]):
			if not expected_obs.has(entry):
				push_error("[VerifyGenoaBay] ORPHAN OBSTACLE in _obstacle_cells: %s" % str(entry))
				quit(1)
				return

	print("[VerifyGenoaBay] PASS — exact triangle height (0.000m delta), all %d outside-patch transforms exact-equal (==, 0%% RNG drift), 0 submerged land props, 0 orphan obstacles!" % checked_outside)
	quit(0)
