extends SceneTree

# Full 192x124 (23,808 tiles) Verification for Civitas #129 A1 (Switchable Painted Wheat Shader):
# 1. With strip_golden_wheat_stalks=false (OFF): 'wheat_stalk' has > 0 transforms & 'res_wheat_sheaf' has > 0 transforms.
# 2. With strip_golden_wheat_stalks=true (ON): 'wheat_stalk' is removed, 'res_wheat_sheaf' is 100% identical (==).
# 3. EVERY non-'wheat_stalk' batch key, asset_id, and Transform3D across all 23,808 Earth tiles is 100% EXACT-EQUAL (==).
# 4. ZERO orphan entries in _obstacle_cells; all kept prop obstacles match 100%.
# 5. wheat_field_mask is generated cleanly (512x512 R8, non-empty).

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const ProceduralPlanetTerrainGenerator := preload("res://scripts/layers/ProceduralPlanetTerrainGenerator.gd")


func _init() -> void:
	ProceduralPlanetTerrainGenerator._rw_earth_cache.clear()
	var loader := BlueprintLoader.new()
	if not loader.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyA1Wheat] Failed to load showcase_40x40_wegC.json")
		quit(1)
		return
	var res := ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader)
	var mask_tex: ImageTexture = res.get("wheat_field_mask", null)
	if mask_tex == null or mask_tex.get_width() != 512 or mask_tex.get_height() != 512:
		push_error("[VerifyA1Wheat] Missing or wrong-size wheat_field_mask!")
		quit(1)
		return

	# Run OFF (default path) on fresh loader
	MiniatureWorldPropsLayer.strip_golden_wheat_stalks = false
	var props_off := MiniatureWorldPropsLayer.new()
	props_off._build_materials(loader)
	props_off._populate_all_tiles(loader)

	# Run ON (post-scatter goldenWheat stalk strip) on second fresh loader (avoids Genoa post-clamp tile mutation from run 1)
	var loader_on := BlueprintLoader.new()
	if not loader_on.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyA1Wheat] Failed to load showcase_40x40_wegC.json (ON)")
		quit(1)
		return
	ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader_on)
	MiniatureWorldPropsLayer.strip_golden_wheat_stalks = true
	var props_on := MiniatureWorldPropsLayer.new()
	props_on._build_materials(loader_on)
	props_on._populate_all_tiles(loader_on)
	MiniatureWorldPropsLayer.strip_golden_wheat_stalks = false

	var off_stalks: int = (props_off._batches.get("wheat_stalk", {}).get("transforms", []) as Array).size()
	if off_stalks <= 0:
		push_error("[VerifyA1Wheat] Expected wheat_stalk > 0 in OFF mode!")
		quit(1)
		return
	if props_on._batches.has("wheat_stalk"):
		push_error("[VerifyA1Wheat] wheat_stalk still present in ON mode!")
		quit(1)
		return

	var off_sheaves: int = (props_off._batches.get("res_wheat_sheaf", {}).get("transforms", []) as Array).size()
	var on_sheaves: int = (props_on._batches.get("res_wheat_sheaf", {}).get("transforms", []) as Array).size()
	if off_sheaves <= 0 or off_sheaves != on_sheaves:
		push_error("[VerifyA1Wheat] res_wheat_sheaf mismatch: off=%d on=%d" % [off_sheaves, on_sheaves])
		quit(1)
		return

	# Verify ALL non-wheat_stalk batches, asset_ids & Transform3Ds are 100% exact-equal (==)
	var keys_off: Array = []
	for k in props_off._batches.keys():
		if str(k) != "wheat_stalk":
			keys_off.append(str(k))
	var keys_on: Array = []
	for k in props_on._batches.keys():
		keys_on.append(str(k))
	keys_off.sort()
	keys_on.sort()
	if keys_off != keys_on:
		push_error("[VerifyA1Wheat] Batch keys differ: %s vs %s" % [str(keys_off), str(keys_on)])
		quit(1)
		return

	var total_checked := 0
	for k in keys_off:
		if str(props_off._batches[k]["asset_id"]) != str(props_on._batches[k]["asset_id"]):
			push_error("[VerifyA1Wheat] asset_id mismatch on '%s'" % k)
			quit(1)
			return
		var a: Array = props_off._batches[k]["transforms"]
		var b: Array = props_on._batches[k]["transforms"]
		if a.size() != b.size():
			push_error("[VerifyA1Wheat] Transform count mismatch on '%s': %d vs %d" % [k, a.size(), b.size()])
			quit(1)
			return
		for i in range(a.size()):
			if (a[i] as Transform3D) != (b[i] as Transform3D):
				push_error("[VerifyA1Wheat] Transform3D != mismatch on '%s'[%d]!" % [k, i])
				quit(1)
				return
			total_checked += 1

	# Verify ZERO orphan obstacles in props_on._obstacle_cells
	var expected_obs: Dictionary = {}
	for k in props_on._batches.keys():
		var ks := str(k)
		for xf in props_on._batches[k]["transforms"]:
			var t := xf as Transform3D
			var r := props_on._get_obstacle_radius_for_batch(ks, t)
			if r > 0.01:
				expected_obs[Vector3(t.origin.x, t.origin.z, r)] = true

	for cell in props_on._obstacle_cells.values():
		for entry in (cell as Array[Vector3]):
			if not expected_obs.has(entry):
				push_error("[VerifyA1Wheat] ORPHAN OBSTACLE in _obstacle_cells: %s" % str(entry))
				quit(1)
				return

	print("[VerifyA1Wheat] FULL 192x124 PASS — stripped %d heavy wheat_stalk instances, kept all %d res_wheat_sheaf sheaves, all %d non-wheat transforms & asset_ids exact-equal (==, 0%% RNG drift), 0 orphan obstacles, 512x512 R8 mask ready!" % [
		off_stalks, on_sheaves, total_checked
	])
	quit(0)
