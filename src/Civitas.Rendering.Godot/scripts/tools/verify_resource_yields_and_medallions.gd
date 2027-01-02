extends SceneTree

# Verifies Civitas #129 Horses / Coal / Oil yields & medallion coverage (Lotse #1511 + #1515):
# 1. wildflowerMeadow (no river) without horses = 2/1/2; with horses = 3/3/2.
# 2. wildflowerMeadow (no river) with coal = 1/3/2.
# 3. desertDunes (no river) with oil = 0/4/2 (food clamped >= 0, never negative!).
# 4. Every Earth resource in BlueprintLoader.RESOURCE_LABELS (except "none") has BOTH
#    an explicit entry in ResourceMedallionOverlay.RESOURCE_META AND a non-zero yield delta.

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const ResourceMedallionOverlay := preload("res://scripts/layers/ResourceMedallionOverlay.gd")


func _assert_yield(loader: RefCounted, label: String, tile: Dictionary, exp_f: int, exp_p: int, exp_b: int) -> bool:
	var y: Dictionary = loader.get_tile_yields(tile)
	if int(y["food"]) != exp_f or int(y["production"]) != exp_p or int(y["beauty"]) != exp_b:
		push_error("[VerifyYields] %s: got (%d/%d/%d), expected (%d/%d/%d)" % [
			label, int(y["food"]), int(y["production"]), int(y["beauty"]), exp_f, exp_p, exp_b
		])
		return false
	return true


func _init() -> void:
	var loader := BlueprintLoader.new()
	var ok := true

	ok = _assert_yield(loader, "wildflowerMeadow no resource", {"biome": "wildflowerMeadow", "resource": "none", "has_river": false}, 2, 1, 2) and ok
	ok = _assert_yield(loader, "wildflowerMeadow horses", {"biome": "wildflowerMeadow", "resource": "horses", "has_river": false}, 3, 3, 2) and ok
	ok = _assert_yield(loader, "wildflowerMeadow coal", {"biome": "wildflowerMeadow", "resource": "coal", "has_river": false}, 1, 3, 2) and ok
	ok = _assert_yield(loader, "desertDunes oil (clamped >= 0)", {"biome": "desertDunes", "resource": "oil", "has_river": false}, 0, 4, 2) and ok

	# Check horses medallion explicitly
	var meta: Dictionary = ResourceMedallionOverlay.RESOURCE_META
	if not meta.has("horses") or meta["horses"] != ["Pf", ResourceMedallionOverlay.CATEGORY_STRATEGIC]:
		push_error("[VerifyYields] ResourceMedallionOverlay.RESOURCE_META['horses'] mismatch: %s" % str(meta.get("horses")))
		ok = false

	# Check EVERY Earth resource in RESOURCE_LABELS (except "none") has both medallion & non-zero yield delta
	var base_y: Dictionary = loader.get_tile_yields({"biome": "wildflowerMeadow", "resource": "none", "has_river": false})
	var checked := 0
	for res_id in BlueprintLoader.RESOURCE_LABELS.keys():
		if res_id == "none":
			continue
		if not meta.has(res_id):
			push_error("[VerifyYields] Missing RESOURCE_META medallion entry for '%s'!" % str(res_id))
			ok = false
		var ry: Dictionary = loader.get_tile_yields({"biome": "wildflowerMeadow", "resource": res_id, "has_river": false})
		if ry["food"] == base_y["food"] and ry["production"] == base_y["production"] and ry["beauty"] == base_y["beauty"]:
			push_error("[VerifyYields] Resource '%s' has ZERO yield delta in get_tile_yields()!" % str(res_id))
			ok = false
		checked += 1

	if not ok:
		quit(1)
		return

	print("[VerifyYields] PASS — horses (3/3/2, 'Pf'), coal (1/3/2), desert oil (0/4/2 clamped >= 0), and all %d Earth resources have medallion + yield coverage!" % checked)
	quit(0)
