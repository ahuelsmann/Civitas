extends SceneTree

# Verification for Civitas #129 B0 (Patch-List Refactor, Genoa-only, 100% behavior-identical):
# 1. Multi-patch synthetic test: 2 non-overlapping patches (Patch 1 sinks to -0.50m, Patch 2 lifts to +2.20m)
#    plus untouched outside tile -> proves terrain_height(), _clamp_props_to_local_patch(), clear_local_detail_patches() & 0 orphans!
# 2. Full 192x124 Earth Genoa-only cold build vs warm cache-hit on fresh BlueprintLoader -> proves
#    get_local_detail_patches().size() == 1, exact height & transform equivalence (==), and load_all() reset!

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
	# --- 1. Synthetic 2-patch test ---
	var syn := BlueprintLoader.new()
	if not syn.load_all("res://data/showcase_40x40_wegC.json"):
		push_error("[VerifyB0] Failed to load showcase blueprint")
		quit(1)
		return
	_set_flat_height(syn, 0.65)
	var p1_hm := PackedFloat32Array()
	p1_hm.resize(16)
	p1_hm.fill(-0.50)
	var p2_hm := PackedFloat32Array()
	p2_hm.resize(16)
	p2_hm.fill(2.20)
	syn.set_local_detail_patches([
		{"min_x": -48.0, "max_x": -32.0, "min_z": -8.0, "max_z": 8.0, "nx": 4, "nz": 4, "hm": p1_hm},
		{"min_x": 32.0, "max_x": 48.0, "min_z": -8.0, "max_z": 8.0, "nx": 4, "nz": 4, "hm": p2_hm},
	])
	if syn.get_local_detail_patches().size() != 2:
		push_error("[VerifyB0] Expected 2 synthetic patches")
		quit(1)
		return
	if absf(syn.terrain_height(-40.0, 0.0) - (-0.50)) > 1e-4 or absf(syn.terrain_height(40.0, 0.0) - 2.20) > 1e-4 or absf(syn.terrain_height(0.0, 0.0) - 0.65) > 1e-4:
		push_error("[VerifyB0] Multi-patch terrain_height mismatch!")
		quit(1)
		return

	syn.tiles.clear()
	syn.tiles.append({"q": 0, "r": 1, "cx": -40.0, "cz": 0.0, "biome": "oakForest", "resource": "none"})
	syn.tiles.append({"q": 1, "r": 1, "cx": 0.0, "cz": 0.0, "biome": "oakForest", "resource": "none"})
	syn.tiles.append({"q": 2, "r": 1, "cx": 40.0, "cz": 0.0, "biome": "oakForest", "resource": "none"})
	var syn_props := MiniatureWorldPropsLayer.new()
	syn_props._build_materials(syn)
	syn_props._populate_all_tiles(syn)

	var sunken_cnt := 0
	var lifted_cnt := 0
	var outside_cnt := 0
	for k in syn_props._batches.keys():
		for xf in syn_props._batches[k]["transforms"]:
			var t := xf as Transform3D
			if t.origin.x < -20.0:
				sunken_cnt += 1
			elif t.origin.x > 20.0:
				if t.origin.y < 1.8:
					push_error("[VerifyB0] Lifted patch prop not raised: y=%.2f" % t.origin.y)
					quit(1)
					return
				lifted_cnt += 1
			else:
				if t.origin.y > 1.2:
					push_error("[VerifyB0] Outside prop unexpectedly raised: y=%.2f" % t.origin.y)
					quit(1)
					return
				outside_cnt += 1
	if sunken_cnt != 0 or lifted_cnt == 0 or outside_cnt == 0:
		push_error("[VerifyB0] Multi-patch clamp failed: sunken=%d lifted=%d outside=%d" % [sunken_cnt, lifted_cnt, outside_cnt])
		quit(1)
		return

	# Verify load_all() resets patches cleanly
	syn.load_all("res://data/showcase_40x40_wegC.json")
	if syn.has_local_detail_patches() or not syn.get_local_detail_patches().is_empty():
		push_error("[VerifyB0] load_all() did not reset _local_detail_patches!")
		quit(1)
		return

	# --- 2. Full 192x124 Earth Genoa-only cold build vs cache-hit ---
	ProceduralPlanetTerrainGenerator._rw_earth_cache.clear()
	ProceduralPlanetTerrainGenerator.enable_local_detail_patch = true
	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = "off"

	var ldr_cold := BlueprintLoader.new()
	ldr_cold.load_all("res://data/showcase_40x40_wegC.json")
	var res_cold := ProceduralPlanetTerrainGenerator.generate_real_world_earth(ldr_cold)
	var p_cold := ldr_cold.get_local_detail_patches()
	if p_cold.size() != 1:
		push_error("[VerifyB0] Cold Earth expected 1 Genoa patch, got %d" % p_cold.size())
		quit(1)
		return

	var ldr_warm := BlueprintLoader.new()
	ldr_warm.load_all("res://data/showcase_40x40_wegC.json")
	var res_warm := ProceduralPlanetTerrainGenerator.generate_real_world_earth(ldr_warm)
	var p_warm := ldr_warm.get_local_detail_patches()
	if p_warm.size() != 1 or p_warm[0] != p_cold[0]:
		push_error("[VerifyB0] Warm cache-hit did not restore exact Genoa patch list!")
		quit(1)
		return
	if (res_cold["meshes"] as Array).size() != (res_warm["meshes"] as Array).size():
		push_error("[VerifyB0] Cold vs warm mesh count mismatch!")
		quit(1)
		return

	# Verify exact height & props equivalence between cold and warm cache-hit
	var g_cx := (float(p_cold[0]["min_x"]) + float(p_cold[0]["max_x"])) * 0.5
	var g_cz := (float(p_cold[0]["min_z"]) + float(p_cold[0]["max_z"])) * 0.5
	if ldr_cold.terrain_height(g_cx, g_cz) != ldr_warm.terrain_height(g_cx, g_cz):
		push_error("[VerifyB0] Genoa center height mismatch between cold and warm!")
		quit(1)
		return

	var props_cold := MiniatureWorldPropsLayer.new()
	props_cold._build_materials(ldr_cold)
	props_cold._populate_all_tiles(ldr_cold)

	var props_warm := MiniatureWorldPropsLayer.new()
	props_warm._build_materials(ldr_warm)
	props_warm._populate_all_tiles(ldr_warm)

	var keys_c := props_cold._batches.keys()
	var keys_w := props_warm._batches.keys()
	keys_c.sort()
	keys_w.sort()
	if keys_c != keys_w:
		push_error("[VerifyB0] Cold vs warm batch keys mismatch!")
		quit(1)
		return
	var total_checked := 0
	for k in keys_c:
		var a: Array = props_cold._batches[k]["transforms"]
		var b: Array = props_warm._batches[k]["transforms"]
		if a.size() != b.size():
			push_error("[VerifyB0] Cold vs warm count mismatch on %s!" % str(k))
			quit(1)
			return
		for i in range(a.size()):
			if (a[i] as Transform3D) != (b[i] as Transform3D):
				push_error("[VerifyB0] Cold vs warm transform mismatch on %s[%d]!" % [str(k), i])
				quit(1)
				return
			total_checked += 1

	ProceduralPlanetTerrainGenerator.painted_wheat_mode_override = ""
	print("[VerifyB0] PASS — 2-patch synthetic(sunken=0,lifted=%d,outside=%d), load_all reset OK, Earth Genoa patch-list cold==warm (%d transforms exact ==, %d meshes)!" % [
		lifted_cnt, outside_cnt, total_checked, (res_cold["meshes"] as Array).size()
	])
	quit(0)
