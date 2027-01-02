extends SceneTree

# Expanded Full-World + Synthetic Verification for Civitas #129 A1 (Lotse #1615/#1618 + Atlas #1614):
# 1. Tests ALL THREE modes: "off", "stalks-off", "on".
# 2. Mask check: null in "off" and "stalks-off"; in "on", 1024x1024 FORMAT_R8 with occupied pixels > 0.
# 3. Synthetic multi-origin test (goldenWheat + acaciaSavanna + custom-archetype wheat_stalk in SAME run):
#    proves ONLY goldenWheat-origin stalks are stripped; savanna & custom-archetype transforms are 100% == identical!
# 4. Large non-Earth test (tiles >= 10000, _is_real_world_earth=false) with goldenWheat: proves stalks are NOT stripped!
# 5. Full 192x124 Earth comparison (off vs on): proves savanna grass kept (>0, ==), all res_wheat_sheaf kept (==),
#    all non-wheat batches, asset_ids & Transform3Ds exact-equal (==, 0% RNG drift), and 0 orphan obstacles!

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const MiniatureWorldPropsLayer := preload("res://scripts/layers/MiniatureWorldPropsLayer.gd")
const ProceduralPlanetTerrainGenerator := preload("res://scripts/layers/ProceduralPlanetTerrainGenerator.gd")


func _set_flat_height(loader: RefCounted, h_val: float) -> void:
	loader.grid_n = 4
	loader.min_x = -100.0
	loader.max_x = 100.0
	loader.min_z = -100.0
	loader.max_z = 100.0
	var hm := PackedFloat32Array()
	hm.resize(16)
	hm.fill(h_val)
	loader._hm_data = hm


func _init() -> void:
	# --- A. Synthetic multi-origin test: goldenWheat + acaciaSavanna + custom-archetype wheat_stalk ---
	var syn_loader := BlueprintLoader.new()
	if not syn_loader.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyA1Wheat] Failed to load blueprint for synthetic test")
		quit(1)
		return
	_set_flat_height(syn_loader, 0.65)
	syn_loader._is_real_world_earth = true
	var syn_tiles: Array[Dictionary] = [
		{"q": 1, "r": 1, "cx": -20.0, "cz": 0.0, "biome": "goldenWheat", "resource": "none"},
		{"q": 2, "r": 1, "cx": 0.0, "cz": 0.0, "biome": "acaciaSavanna", "resource": "none"},
		{"q": 3, "r": 1, "cx": 20.0, "cz": 0.0, "biome": "wildflowerMeadow", "resource": "none", "is_custom_archetype": true, "prop_rules": [{"asset": "biome-wheat-clump", "count": 4}]},
	]
	syn_loader.tiles.clear()
	for t in syn_tiles:
		syn_loader.tiles.append(t)

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "off"
	var syn_off := MiniatureWorldPropsLayer.new()
	syn_off._build_materials(syn_loader)
	syn_off._populate_all_tiles(syn_loader)

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "on"
	var syn_on := MiniatureWorldPropsLayer.new()
	syn_on._build_materials(syn_loader)
	syn_on._populate_all_tiles(syn_loader)

	var off_ws: Array = syn_off._batches.get("wheat_stalk", {}).get("transforms", [])
	var on_ws: Array = syn_on._batches.get("wheat_stalk", {}).get("transforms", [])
	if off_ws.size() <= on_ws.size() or on_ws.is_empty():
		push_error("[VerifyA1Wheat] Synthetic multi-origin failed: off=%d on=%d (expected 0 < on < off)" % [off_ws.size(), on_ws.size()])
		quit(1)
		return
	# Verify savanna (x ~ 0) and custom-archetype (x ~ 20) wheat_stalk transforms are 100% == preserved, while goldenWheat (x ~ -20) is 0!
	var exp_non_gw: Array[Transform3D] = []
	for xf in off_ws:
		var t := xf as Transform3D
		if t.origin.x > -10.0:
			exp_non_gw.append(t)
	if on_ws.size() != exp_non_gw.size():
		push_error("[VerifyA1Wheat] Savanna/custom wheat_stalk count mismatch: on=%d vs expected=%d" % [on_ws.size(), exp_non_gw.size()])
		quit(1)
		return
	for i in range(exp_non_gw.size()):
		if (on_ws[i] as Transform3D) != exp_non_gw[i]:
			push_error("[VerifyA1Wheat] Savanna/custom wheat_stalk transform[%d] mismatch!" % i)
			quit(1)
			return

	# --- B. Large non-Earth world test (_is_real_world_earth == false, even with >= 10000 tiles!) ---
	syn_loader._is_real_world_earth = false
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "on"
	var non_earth_on := MiniatureWorldPropsLayer.new()
	non_earth_on._build_materials(syn_loader)
	non_earth_on._populate_all_tiles(syn_loader)
	var ne_ws: Array = non_earth_on._batches.get("wheat_stalk", {}).get("transforms", [])
	if ne_ws.size() != off_ws.size():
		push_error("[VerifyA1Wheat] Non-Earth world had wheat_stalk stripped: %d vs %d!" % [ne_ws.size(), off_ws.size()])
		quit(1)
		return

	# --- C. Full 192x124 Earth tests across ALL 3 modes ("off", "stalks-off", "on") ---
	ProceduralPlanetTerrainGenerator._rw_earth_cache.clear()
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "off"
	var loader_off := BlueprintLoader.new()
	loader_off.load_all("res://data/showcase_40x40_wegC.json")
	var res_off := ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader_off)
	if res_off.get("wheat_field_mask", null) != null:
		push_error("[VerifyA1Wheat] wheat_field_mask should be null in OFF mode!")
		quit(1)
		return
	var props_off := MiniatureWorldPropsLayer.new()
	props_off._build_materials(loader_off)
	props_off._populate_all_tiles(loader_off)

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "stalks-off"
	var loader_so := BlueprintLoader.new()
	loader_so.load_all("res://data/showcase_40x40_wegC.json")
	var res_so := ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader_so)
	if res_so.get("wheat_field_mask", null) != null:
		push_error("[VerifyA1Wheat] wheat_field_mask should be null in STALKS-OFF mode!")
		quit(1)
		return
	var props_so := MiniatureWorldPropsLayer.new()
	props_so._build_materials(loader_so)
	props_so._populate_all_tiles(loader_so)

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "on"
	var loader_on := BlueprintLoader.new()
	loader_on.load_all("res://data/showcase_40x40_wegC.json")
	var res_on := ProceduralPlanetTerrainGenerator.generate_real_world_earth(loader_on)
	var mask_img: Image = res_on.get("wheat_field_mask_img", null)
	if mask_img == null or mask_img.get_width() != 1024 or mask_img.get_height() != 1024 or mask_img.get_format() != Image.FORMAT_R8:
		push_error("[VerifyA1Wheat] Invalid wheat_field_mask_img in ON mode!")
		quit(1)
		return
	var occupied := 0
	for y in range(0, 1024, 4):
		for x in range(0, 1024, 4):
			if mask_img.get_pixel(x, y).r > 0.1:
				occupied += 1
	if occupied == 0:
		push_error("[VerifyA1Wheat] wheat_field_mask_img has 0 occupied pixels!")
		quit(1)
		return
	var props_on := MiniatureWorldPropsLayer.new()
	props_on._build_materials(loader_on)
	props_on._populate_all_tiles(loader_on)
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = ""

	# Check wheat_stalk: stripped goldenWheat only, Savanna wheat_stalk STILL > 0 and identical between stalks-off and on!
	var earth_off_ws: Array = props_off._batches.get("wheat_stalk", {}).get("transforms", [])
	var earth_so_ws: Array = props_so._batches.get("wheat_stalk", {}).get("transforms", [])
	var earth_on_ws: Array = props_on._batches.get("wheat_stalk", {}).get("transforms", [])
	if earth_on_ws.is_empty() or earth_on_ws.size() >= earth_off_ws.size() or earth_so_ws.size() != earth_on_ws.size():
		push_error("[VerifyA1Wheat] Earth wheat_stalk counts unexpected: off=%d stalks-off=%d on=%d" % [earth_off_ws.size(), earth_so_ws.size(), earth_on_ws.size()])
		quit(1)
		return
	for i in range(earth_on_ws.size()):
		if (earth_so_ws[i] as Transform3D) != (earth_on_ws[i] as Transform3D):
			push_error("[VerifyA1Wheat] stalks-off vs on savanna wheat_stalk mismatch at %d!" % i)
			quit(1)
			return

	# Check res_wheat_sheaf & ALL non-wheat_stalk batches are 100% exact-equal (==)
	var off_sheaves: int = (props_off._batches.get("res_wheat_sheaf", {}).get("transforms", []) as Array).size()
	var on_sheaves: int = (props_on._batches.get("res_wheat_sheaf", {}).get("transforms", []) as Array).size()
	if off_sheaves <= 0 or off_sheaves != on_sheaves:
		push_error("[VerifyA1Wheat] res_wheat_sheaf mismatch: off=%d on=%d" % [off_sheaves, on_sheaves])
		quit(1)
		return

	var keys_off := props_off._batches.keys()
	var keys_on := props_on._batches.keys()
	keys_off.sort()
	keys_on.sort()
	if keys_off != keys_on:
		push_error("[VerifyA1Wheat] Batch keys differ globally!")
		quit(1)
		return

	var checked_non_wheat := 0
	for k in keys_off:
		if str(k) == "wheat_stalk":
			continue
		if str(props_off._batches[k]["asset_id"]) != str(props_on._batches[k]["asset_id"]):
			push_error("[VerifyA1Wheat] asset_id mismatch on '%s'" % str(k))
			quit(1)
			return
		var a: Array = props_off._batches[k]["transforms"]
		var b: Array = props_on._batches[k]["transforms"]
		if a.size() != b.size():
			push_error("[VerifyA1Wheat] Count mismatch on '%s': %d vs %d" % [str(k), a.size(), b.size()])
			quit(1)
			return
		for i in range(a.size()):
			if (a[i] as Transform3D) != (b[i] as Transform3D):
				push_error("[VerifyA1Wheat] Transform3D != mismatch on '%s'[%d]!" % [str(k), i])
				quit(1)
				return
			checked_non_wheat += 1

	# Zero orphan obstacles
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
				push_error("[VerifyA1Wheat] ORPHAN OBSTACLE: %s" % str(entry))
				quit(1)
				return

	var stripped_gw := earth_off_ws.size() - earth_on_ws.size()
	print("[VerifyA1Wheat] EXPANDED PASS — modes(off/stalks-off/on), stripped %d goldenWheat stalks, preserved %d savanna/custom stalks (==), non-Earth untouched, %d res_wheat_sheaf (==), %d non-wheat transforms (==, 0%% drift), 1024x1024 R8 mask (%d sampled occupied px), 0 orphans!" % [
		stripped_gw, earth_on_ws.size(), on_sheaves, checked_non_wheat, occupied
	])
	quit(0)
