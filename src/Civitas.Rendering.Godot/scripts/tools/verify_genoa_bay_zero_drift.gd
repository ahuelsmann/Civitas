extends SceneTree

# Full 192x124 (23,808 tiles) End-to-End Verification for Genoa Bay-Only (#129, Lotse #1518 + Atlas #1516):
# 1. Generates TWO COMPLETE 192x124 Earths from scratch (enable_local_detail_patch = false vs true, fresh cache!)
#    and runs full _populate_all_tiles(loader) on ALL 23,808 tiles for both.
# 2. Asserts ALL tiles outside the Genoa patch have 100% identical biome & resource.
# 3. Asserts ALL prop batches outside the Genoa patch have 100% identical batch keys, asset_ids & Transform3Ds (==).
# 4. Asserts transition-zone coast_img texels with unchanged height are 100% bit-identical (R,G,B,A) and changed
#    texels have consistent R, G (depth = clampf(-ph/4.2, 0, 1)), B (river preserved), and A (1.0 if ph>=0 else 0.0).
# 5. Asserts exact triangle-diagonal height (0.000m delta), 0 submerged land props inside patch, and 0 orphan obstacles.

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const ProceduralPlanetTerrainGenerator := preload("res://scripts/layers/ProceduralPlanetTerrainGenerator.gd")


func _init() -> void:
	# Run A: Full 192x124 Earth WITHOUT local detail patch
	ProceduralPlanetTerrainGenerator._rw_earth_cache.clear()
	ProceduralPlanetTerrainGenerator.enable_local_detail_patch = false
	var loader_no := BlueprintLoader.new()
	if not loader_no.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyGenoaBay] Failed to load showcase_40x40_wegC.json (no patch)")
		quit(1)
		return
	var res_no := ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader_no)
	var coast_no: Image = res_no["coast_img_visual"]
	var props_no := MiniatureWorldPropsLayer.new()
	props_no._build_materials(loader_no)
	props_no._populate_all_tiles(loader_no)

	# Run B: Full 192x124 Earth WITH Genoa Bay-Only local detail patch
	ProceduralPlanetTerrainGenerator._rw_earth_cache.clear()
	ProceduralPlanetTerrainGenerator.enable_local_detail_patch = true
	var loader_yes := BlueprintLoader.new()
	if not loader_yes.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyGenoaBay] Failed to load showcase_40x40_wegC.json (with patch)")
		quit(1)
		return
	var res_yes := ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader_yes)
	var coast_yes: Image = res_yes["coast_img_visual"]
	var patches := loader_yes.get_local_detail_patches()
	if patches.is_empty():
		push_error("[VerifyGenoaBay] _local_detail_patches is empty!")
		quit(1)
		return
	var props_yes := MiniatureWorldPropsLayer.new()
	props_yes._build_materials(loader_yes)
	props_yes._populate_all_tiles(loader_yes)

	var patch: Dictionary = patches[0]
	var pmin_x: float = float(patch["min_x"])
	var pmax_x: float = float(patch["max_x"])
	var pmin_z: float = float(patch["min_z"])
	var pmax_z: float = float(patch["max_z"])

	# 1. Exact triangle-diagonal height check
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
	if absf(loader_yes.terrain_height(test_x, test_z) - tri_h) > 1e-5:
		push_error("[VerifyGenoaBay] Triangle height mismatch!")
		quit(1)
		return

	# 2. Check ALL 23,808 tiles: outside patch 100% identical; inside patch consistent with -0.04 threshold & maxf(h, 0.0)
	var checked_tiles := 0
	var inner_unchanged := 0
	var inner_height_only := 0
	var inner_crossed := 0
	for i in range(loader_no.tiles.size()):
		var t_no: Dictionary = loader_no.tiles[i]
		var t_yes: Dictionary = loader_yes.tiles[i]
		var cx := float(t_no["cx"])
		var cz := float(t_no["cz"])
		if cx >= pmin_x and cx <= pmax_x and cz >= pmin_z and cz <= pmax_z:
			var old_h := loader_yes.terrain_height_coarse(cx, cz)
			var new_h := loader_yes.terrain_height(cx, cz)
			if absf(new_h - old_h) <= 0.005:
				if str(t_no["biome"]) != str(t_yes["biome"]) or str(t_no["elevation"]) != str(t_yes["elevation"]) or str(t_no["resource"]) != str(t_yes["resource"]) or absf(float(t_no["height_offset"]) - float(t_yes["height_offset"])) > 1e-5:
					push_error("[VerifyGenoaBay] Unchanged interior tile modified at q=%d r=%d!" % [int(t_no["q"]), int(t_no["r"])])
					quit(1)
					return
				inner_unchanged += 1
			else:
				var exp_ho := maxf(new_h, 0.0)
				if absf(float(t_yes["height_offset"]) - exp_ho) > 1e-5 or float(t_yes["height_offset"]) < 0.0:
					push_error("[VerifyGenoaBay] Bad interior height_offset at q=%d r=%d: got=%.4f exp=%.4f" % [int(t_no["q"]), int(t_no["r"]), float(t_yes["height_offset"]), exp_ho])
					quit(1)
					return
				var old_ocean := old_h < -0.04
				var new_ocean := new_h < -0.04
				if old_ocean == new_ocean:
					if str(t_no["biome"]) != str(t_yes["biome"]) or str(t_no["elevation"]) != str(t_yes["elevation"]) or str(t_no["resource"]) != str(t_yes["resource"]):
						push_error("[VerifyGenoaBay] Interior tile changed biome without crossing -0.04 at q=%d r=%d!" % [int(t_no["q"]), int(t_no["r"])])
						quit(1)
						return
					inner_height_only += 1
				else:
					var exp_b := "ocean" if new_ocean else "wildflowerMeadow"
					var exp_e := "l0Ocean" if new_ocean else "l1Lowland"
					if str(t_yes["biome"]) != exp_b or str(t_yes["elevation"]) != exp_e or str(t_yes["resource"]) != "none":
						push_error("[VerifyGenoaBay] Interior coast-crossed tile inconsistent at q=%d r=%d: (%s,%s,%s)" % [int(t_no["q"]), int(t_no["r"]), str(t_yes["biome"]), str(t_yes["elevation"]), str(t_yes["resource"])])
						quit(1)
						return
					inner_crossed += 1
			continue
		if str(t_no["biome"]) != str(t_yes["biome"]) or str(t_no["resource"]) != str(t_yes["resource"]):
			push_error("[VerifyGenoaBay] TILE DRIFT outside patch at q=%d r=%d: (%s,%s) vs (%s,%s)" % [
				int(t_no["q"]), int(t_no["r"]), str(t_no["biome"]), str(t_no["resource"]), str(t_yes["biome"]), str(t_yes["resource"])
			])
			quit(1)
			return
		checked_tiles += 1

	# 3. Check ALL prop batches, asset_ids & Transform3Ds outside Genoa patch across the ENTIRE 192x124 world!
	var keys_no := props_no._batches.keys()
	var keys_yes := props_yes._batches.keys()
	keys_no.sort()
	keys_yes.sort()
	if keys_no != keys_yes:
		push_error("[VerifyGenoaBay] Batch keys differ globally: %s vs %s" % [str(keys_no), str(keys_yes)])
		quit(1)
		return
	var checked_outside := 0
	for k in keys_no:
		if str(props_no._batches[k]["asset_id"]) != str(props_yes._batches[k]["asset_id"]):
			push_error("[VerifyGenoaBay] asset_id mismatch on batch '%s'" % str(k))
			quit(1)
			return
		var out_a: Array[Transform3D] = []
		var out_b: Array[Transform3D] = []
		for xf in props_no._batches[k]["transforms"]:
			var t := xf as Transform3D
			if not (t.origin.x >= pmin_x and t.origin.x <= pmax_x and t.origin.z >= pmin_z and t.origin.z <= pmax_z):
				out_a.append(t)
		for xf in props_yes._batches[k]["transforms"]:
			var t := xf as Transform3D
			if not (t.origin.x >= pmin_x and t.origin.x <= pmax_x and t.origin.z >= pmin_z and t.origin.z <= pmax_z):
				out_b.append(t)
		if out_a.size() != out_b.size():
			push_error("[VerifyGenoaBay] WORLD RNG DRIFT outside patch on '%s': %d vs %d" % [str(k), out_a.size(), out_b.size()])
			quit(1)
			return
		for idx in range(out_a.size()):
			if out_a[idx] != out_b[idx]:
				push_error("[VerifyGenoaBay] WORLD RNG DRIFT outside patch on '%s'[%d]: Transform3D != mismatch!" % [str(k), idx])
				quit(1)
				return
			checked_outside += 1

	# 4. Transition-zone coast_img texel consistency check (Atlas #1516)
	var unchanged_verified := 0
	var changed_verified := 0
	for iz in range(93, 105):
		for ix in range(126, 137):
			var c_no := coast_no.get_pixel(ix, iz)
			var c_yes := coast_yes.get_pixel(ix, iz)
			var fx := (ix - 126) * 4
			var fz := (iz - 93) * 4
			var ph := phm[fz * pnx + fx]
			var base_h := loader_no._hm_data[iz * loader_no.grid_n + ix]
			if absf(ph - base_h) <= 0.005 or ix == 126 or ix == 136 or iz == 93 or iz == 104:
				if c_no != c_yes:
					push_error("[VerifyGenoaBay] Unchanged coast_img texel (%d,%d) was overwritten!" % [ix, iz])
					quit(1)
					return
				unchanged_verified += 1
			else:
				var exp_r := clampf(((-ph * 2.6) + 6.0) / 16.0, 0.0, 1.0)
				var exp_g := clampf(-ph / 4.2, 0.0, 1.0)
				var exp_a := 1.0 if ph >= 0.0 else 0.0
				if absf(c_yes.r - exp_r) > 0.01 or absf(c_yes.g - exp_g) > 0.01 or absf(c_yes.a - exp_a) > 0.01 or absf(c_yes.b - c_no.b) > 0.005:
					push_error("[VerifyGenoaBay] Inconsistent coast_img at changed texel (%d,%d): got=%s exp_r=%.3f exp_g=%.3f exp_a=%.1f" % [ix, iz, str(c_yes), exp_r, exp_g, exp_a])
					quit(1)
					return
				changed_verified += 1
	if unchanged_verified == 0 or changed_verified == 0:
		push_error("[VerifyGenoaBay] Expected both unchanged(%d) and changed(%d) coast_img texels!" % [unchanged_verified, changed_verified])
		quit(1)
		return

	# 5. Zero submerged land props inside patch & zero orphan obstacles
	var expected_obs: Dictionary = {}
	for k in props_yes._batches.keys():
		var ks := str(k)
		var is_water_or_mtn: bool = ks.begins_with("alpine_massif") or ks.begins_with("coral_") or ks.begins_with("sea_ice") or ks.begins_with("iceberg") or ks == "res_pearl_oysters" or ks == "res_coral_fish"
		for xf in props_yes._batches[k]["transforms"]:
			var t := xf as Transform3D
			var r := props_yes._get_obstacle_radius_for_batch(ks, t)
			if r > 0.01:
				expected_obs[Vector3(t.origin.x, t.origin.z, r)] = true
			if not is_water_or_mtn and t.origin.x >= pmin_x and t.origin.x <= pmax_x and t.origin.z >= pmin_z and t.origin.z <= pmax_z:
				var h := loader_yes.terrain_height(t.origin.x, t.origin.z)
				if h < 0.08:
					push_error("[VerifyGenoaBay] Submerged land prop '%s' at (%.2f, %.2f) h=%.3f!" % [ks, t.origin.x, t.origin.z, h])
					quit(1)
					return

	for cell in props_yes._obstacle_cells.values():
		for entry in (cell as Array[Vector3]):
			if not expected_obs.has(entry):
				push_error("[VerifyGenoaBay] ORPHAN OBSTACLE in _obstacle_cells: %s" % str(entry))
				quit(1)
				return

	print("[VerifyGenoaBay] FULL 192x124 PASS — %d outer tiles & %d outside-patch transforms exact-equal (==, 0%% world drift), inner tiles (%d unchanged, %d height-only, %d coast-crossed), coast_img %d unchanged / %d consistent R/G/B/A changed texels, 0.000m tri height, 0 submerged, 0 orphans!" % [
		checked_tiles, checked_outside, inner_unchanged, inner_height_only, inner_crossed, unchanged_verified, changed_verified
	])
	quit(0)
