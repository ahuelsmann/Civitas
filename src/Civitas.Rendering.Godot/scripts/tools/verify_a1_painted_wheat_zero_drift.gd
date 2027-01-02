extends SceneTree

# Expanded Full-World + Synthetic Verification for Civitas #129 A1 Round 3 (Lotse #1623 + Atlas #1621):
# 1. Synthetic multi-origin + sunken-clamp regression:
#    - Early sunken tile (clamped out by _clamp_props_to_local_patch) BEFORE later goldenWheat, acaciaSavanna & custom-archetype ("assetId": "biome-wheat-clump").
#    - Proves pre-clamp stripping prevents index shifts, goldenWheat == 0, savanna >= 1, custom >= 1, exact transforms & obstacles ==!
# 2. True >= 10,000-tile non-Earth world test (_is_real_world_earth = false): proves stalks are NOT stripped!
# 3. Full 192x124 Earth across ALL 3 modes ("off", "stalks-off", "on"):
#    - Mask null in "off" and "stalks-off"; in "on", 1024x1024 FORMAT_R8 with occupied px > 0.
#    - Mask continuity: edge midpoint of 2 neighboring goldenWheat tiles >= 0.9 AND shared corner of 3 neighboring goldenWheat tiles >= 0.9!
#    - Direct Earth comparison: on == off minus goldenWheat-origin indices (exact Transform3D ==), stalks-off == on,
#      all res_wheat_sheaf ==, all non-wheat batches == (0% RNG drift), and 0 orphan obstacles!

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


func _sample_mask_world(mask_img: Image, loader: RefCounted, wx: float, wz: float) -> float:
	var mw := mask_img.get_width()
	var mh := mask_img.get_height()
	var span_x := maxf(loader.max_x - loader.min_x, 1e-4)
	var span_z := maxf(loader.max_z - loader.min_z, 1e-4)
	var u := clampf((wx - loader.min_x) / span_x, 0.0, 0.9999)
	var v := clampf((wz - loader.min_z) / span_z, 0.0, 0.9999)
	var ix := clampi(int(roundf(u * float(mw - 1))), 0, mw - 1)
	var iz := clampi(int(roundf(v * float(mh - 1))), 0, mh - 1)
	return mask_img.get_pixel(ix, iz).r


func _make_synthetic_loader() -> RefCounted:
	var ldr := BlueprintLoader.new()
	if not ldr.load_all("res://data/showcase_40x40_wegC.json"):
		return null
	_set_flat_height(ldr, 0.65)
	ldr._is_real_world_earth = true
	var patch_hm := PackedFloat32Array()
	patch_hm.resize(16)
	patch_hm.fill(-0.50)
	ldr.set_local_detail_patches([{
		"min_x": -48.0, "max_x": -32.0, "min_z": -8.0, "max_z": 8.0,
		"nx": 4, "nz": 4, "hm": patch_hm,
	}])
	var syn_tiles: Array[Dictionary] = [
		{"q": 0, "r": 1, "cx": -40.0, "cz": 0.0, "biome": "acaciaSavanna", "resource": "none"},
		{"q": 1, "r": 1, "cx": -20.0, "cz": 0.0, "biome": "goldenWheat", "resource": "none"},
		{"q": 2, "r": 1, "cx": 0.0, "cz": 0.0, "biome": "acaciaSavanna", "resource": "none"},
		{"q": 3, "r": 1, "cx": 20.0, "cz": 0.0, "biome": "wildflowerMeadow", "resource": "none", "is_custom_archetype": true, "prop_rules": [{"assetId": "biome-wheat-clump", "count": 4}]},
	]
	ldr.tiles.clear()
	for t in syn_tiles:
		ldr.tiles.append(t)
	return ldr


func _init() -> void:
	# --- 0. Verify default mode without CLI flag is "on" (Civitas #129 preview default) ---
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = ""
	if ProceduralPlanetTerrainGenerator.get_painted_wheat_mode() != "on":
		push_error("[VerifyA1Wheat] Default painted_wheat mode without CLI flag must be 'on', got '%s'!" % ProceduralPlanetTerrainGenerator.get_painted_wheat_mode())
		quit(1)
		return

	# --- A. Synthetic multi-origin + sunken-clamp regression ---
	# Tile 0 (x=-40): acaciaSavanna inside local patch that sinks to -0.50m (clamped out by _clamp_props_to_local_patch!)
	# Tile 1 (x=-20): goldenWheat (must be stripped)
	# Tile 2 (x=0):   acaciaSavanna (must be preserved >= 1)
	# Tile 3 (x=20):  custom-archetype with production key "assetId": "biome-wheat-clump" (must be preserved >= 1)
	var syn_loader_off := _make_synthetic_loader()
	var syn_loader_on := _make_synthetic_loader()
	if syn_loader_off == null or syn_loader_on == null:
		push_error("[VerifyA1Wheat] Failed to load blueprint for synthetic test")
		quit(1)
		return

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "off"
	var syn_off := MiniatureWorldPropsLayer.new()
	syn_off._build_materials(syn_loader_off)
	syn_off._populate_all_tiles(syn_loader_off)

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "on"
	var syn_on := MiniatureWorldPropsLayer.new()
	syn_on._build_materials(syn_loader_on)
	syn_on._populate_all_tiles(syn_loader_on)

	var off_ws: Array = syn_off._batches.get("wheat_stalk", {}).get("transforms", [])
	var on_ws: Array = syn_on._batches.get("wheat_stalk", {}).get("transforms", [])

	var syn_sunken_in_on := 0
	var syn_gw_in_on := 0
	var syn_sav_in_on := 0
	var syn_cust_in_on := 0
	for xf in on_ws:
		var tx := (xf as Transform3D).origin.x
		if tx < -30.0:
			syn_sunken_in_on += 1
		elif tx < -10.0:
			syn_gw_in_on += 1
		elif tx < 10.0:
			syn_sav_in_on += 1
		else:
			syn_cust_in_on += 1
	if syn_sunken_in_on != 0 or syn_gw_in_on != 0 or syn_sav_in_on < 1 or syn_cust_in_on < 1:
		push_error("[VerifyA1Wheat] Synthetic sunken+multi-origin failed: sunken=%d gw=%d sav=%d custom=%d" % [
			syn_sunken_in_on, syn_gw_in_on, syn_sav_in_on, syn_cust_in_on
		])
		quit(1)
		return

	# Exact comparison: on_ws == off_ws minus goldenWheat (x in [-30, -10])
	var exp_syn_on: Array[Transform3D] = []
	for xf in off_ws:
		var t := xf as Transform3D
		if t.origin.x < -30.0 or t.origin.x >= -10.0:
			exp_syn_on.append(t)
	if on_ws.size() != exp_syn_on.size():
		push_error("[VerifyA1Wheat] Synthetic exact count mismatch: on=%d vs expected=%d" % [on_ws.size(), exp_syn_on.size()])
		quit(1)
		return
	for i in range(exp_syn_on.size()):
		if (on_ws[i] as Transform3D) != exp_syn_on[i]:
			push_error("[VerifyA1Wheat] Synthetic sunken+multi-origin transform[%d] mismatch!" % i)
			quit(1)
			return

	# Check zero orphan obstacles in synthetic run too
	var syn_exp_obs: Dictionary = {}
	for k in syn_on._batches.keys():
		var ks := str(k)
		for xf in syn_on._batches[k]["transforms"]:
			var t := xf as Transform3D
			var r := syn_on._get_obstacle_radius_for_batch(ks, t)
			if r > 0.01:
				syn_exp_obs[Vector3(t.origin.x, t.origin.z, r)] = true
	for cell in syn_on._obstacle_cells.values():
		for entry in (cell as Array[Vector3]):
			if not syn_exp_obs.has(entry):
				push_error("[VerifyA1Wheat] Synthetic ORPHAN OBSTACLE: %s" % str(entry))
				quit(1)
				return

	# --- B. True >= 10,000-tile non-Earth world test (_is_real_world_earth == false) ---
	var ne_loader := BlueprintLoader.new()
	ne_loader.load_all("res://data/showcase_40x40_wegC.json")
	_set_flat_height(ne_loader, 0.65)
	ne_loader._is_real_world_earth = false
	ne_loader.tiles.clear()
	ne_loader.tiles.append({"q": 1, "r": 1, "cx": -20.0, "cz": 0.0, "biome": "goldenWheat", "resource": "none"})
	ne_loader.tiles.append({"q": 2, "r": 1, "cx": 0.0, "cz": 0.0, "biome": "acaciaSavanna", "resource": "none"})
	ne_loader.tiles.append({"q": 3, "r": 1, "cx": 20.0, "cz": 0.0, "biome": "wildflowerMeadow", "resource": "none", "is_custom_archetype": true, "prop_rules": [{"assetId": "biome-wheat-clump", "count": 4}]})
	for idx in range(9997):
		ne_loader.tiles.append({"q": 10 + (idx % 200), "r": 10 + int(idx / 200), "cx": -90.0, "cz": -90.0, "biome": "deepOcean", "resource": "none"})
	if ne_loader.tiles.size() < 10000:
		push_error("[VerifyA1Wheat] Non-Earth fixture size < 10000!")
		quit(1)
		return
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "off"
	var ne_off := MiniatureWorldPropsLayer.new()
	ne_off._build_materials(ne_loader)
	ne_off._populate_all_tiles(ne_loader)
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "on"
	var ne_on := MiniatureWorldPropsLayer.new()
	ne_on._build_materials(ne_loader)
	ne_on._populate_all_tiles(ne_loader)
	var ne_off_ws: Array = ne_off._batches.get("wheat_stalk", {}).get("transforms", [])
	var ne_on_ws: Array = ne_on._batches.get("wheat_stalk", {}).get("transforms", [])
	if ne_on_ws.size() != ne_off_ws.size() or ne_on_ws.is_empty():
		push_error("[VerifyA1Wheat] 10,000-tile non-Earth world had wheat_stalk stripped: %d vs %d!" % [ne_on_ws.size(), ne_off_ws.size()])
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

	# Mask continuity check: edge midpoint of 2 neighboring goldenWheat tiles >= 0.9 AND shared corner of 3 goldenWheat tiles >= 0.9!
	var gw_tiles: Array[Dictionary] = []
	for t in loader_on.tiles:
		if str(t.get("biome", "")) == "goldenWheat":
			gw_tiles.append(t)
	var hex_r := maxf(float(loader_on.hex_radius), 1.0)
	var nb_dist_max := hex_r * 1.90
	var checked_edge := false
	var checked_corner := false
	var edge_val := 0.0
	var corner_val := 0.0
	for i in range(gw_tiles.size()):
		if checked_edge and checked_corner:
			break
		var a: Dictionary = gw_tiles[i]
		var ax := float(a.get("cx", 0.0))
		var az := float(a.get("cz", 0.0))
		var nbs: Array[Dictionary] = []
		for j in range(i + 1, gw_tiles.size()):
			var b: Dictionary = gw_tiles[j]
			var bx := float(b.get("cx", 0.0))
			var bz := float(b.get("cz", 0.0))
			if Vector2(ax - bx, az - bz).length() <= nb_dist_max:
				nbs.append(b)
		if not checked_edge and not nbs.is_empty():
			var b: Dictionary = nbs[0]
			var mx := (ax + float(b.get("cx", 0.0))) * 0.5
			var mz := (az + float(b.get("cz", 0.0))) * 0.5
			edge_val = _sample_mask_world(mask_img, loader_on, mx, mz)
			checked_edge = true
		if not checked_corner and nbs.size() >= 2:
			for ni in range(nbs.size()):
				for nj in range(ni + 1, nbs.size()):
					var b: Dictionary = nbs[ni]
					var c: Dictionary = nbs[nj]
					var bx := float(b.get("cx", 0.0))
					var bz := float(b.get("cz", 0.0))
					var cx_p := float(c.get("cx", 0.0))
					var cz_p := float(c.get("cz", 0.0))
					if Vector2(bx - cx_p, bz - cz_p).length() <= nb_dist_max:
						var tri_x := (ax + bx + cx_p) / 3.0
						var tri_z := (az + bz + cz_p) / 3.0
						corner_val = _sample_mask_world(mask_img, loader_on, tri_x, tri_z)
						checked_corner = true
						break
				if checked_corner:
					break
	if not checked_edge or edge_val < 0.9 or not checked_corner or corner_val < 0.9:
		push_error("[VerifyA1Wheat] Mask continuity failed: edge_ok=%s (%.3f) corner_ok=%s (%.3f) — expected >= 0.9!" % [
			str(checked_edge), edge_val, str(checked_corner), corner_val
		])
		quit(1)
		return

	var props_on := MiniatureWorldPropsLayer.new()
	props_on._build_materials(loader_on)
	props_on._populate_all_tiles(loader_on)
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = ""

	# Direct full-Earth verification: on == off minus goldenWheat-origin indices (NOT just stalks-off vs on!)
	var earth_off_ws: Array = props_off._batches.get("wheat_stalk", {}).get("transforms", [])
	var earth_so_ws: Array = props_so._batches.get("wheat_stalk", {}).get("transforms", [])
	var earth_on_ws: Array = props_on._batches.get("wheat_stalk", {}).get("transforms", [])
	var gw_idx_off: Dictionary = props_off._golden_wheat_stalk_indices
	var exp_earth_non_gw: Array[Transform3D] = []
	for i in range(earth_off_ws.size()):
		if not gw_idx_off.has(i):
			exp_earth_non_gw.append(earth_off_ws[i] as Transform3D)
	if earth_on_ws.is_empty() or earth_on_ws.size() != exp_earth_non_gw.size() or earth_so_ws.size() != earth_on_ws.size():
		push_error("[VerifyA1Wheat] Earth wheat_stalk mismatch: off=%d exp_non_gw=%d stalks-off=%d on=%d" % [
			earth_off_ws.size(), exp_earth_non_gw.size(), earth_so_ws.size(), earth_on_ws.size()
		])
		quit(1)
		return
	for i in range(earth_on_ws.size()):
		if (earth_on_ws[i] as Transform3D) != exp_earth_non_gw[i]:
			push_error("[VerifyA1Wheat] Earth on != (off minus goldenWheat) at index %d!" % i)
			quit(1)
			return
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
	print("[VerifyA1Wheat] ROUND 3 PASS — sunken+multi-origin(sav=%d,custom=%d,gw=0), 10000-tile non-Earth untouched, mask continuity(edge=%.2f,corner=%.2f >=0.9, 1024x1024 R8 %d px), Earth on==(off-gw) (%d stripped, %d kept), %d res_wheat_sheaf (==), %d non-wheat (==, 0%% drift), 0 orphans!" % [
		syn_sav_in_on, syn_cust_in_on, edge_val, corner_val, occupied, stripped_gw, earth_on_ws.size(), on_sheaves, checked_non_wheat
	])
	quit(0)
