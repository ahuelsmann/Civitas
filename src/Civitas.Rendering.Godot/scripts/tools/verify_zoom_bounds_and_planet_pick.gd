extends SceneTree

# Verification for Civitas #130 Zoom Mini-Slice (Lotse #1697, #1701, #1715):
# 1. CameraAndHudLayer zoom bounds:
#    - 192x124 Earth default slider (290) -> _max_dist == 980.0, _exit_up_threshold == 1020.0, _landing_from_system_dist < _max_dist.
#    - Slider 150 shortens proportionally; slider 340 caps cleanly at 980/1020.
#    - Repeated _configure_bounds (reconfigure) -> 0.000 drift (no double-scaling).
#    - Earth (192x124) -> Moon (12x12) -> Earth (192x124) round-trip restores 980/1020.
#    - Small maps (40x40, 12x12) preserve exact existing bounds.
# 2. PlanetarySystemLayer + GalaxyMapLayer planet/moon targeting:
#    - Cursor on Earth across 8 Moon orbit positions -> ALWAYS sol-earth.
#    - Cursor directly on Moon outside Earth click radius -> sol-moon.
#    - Cursor directly on Phobos across 8 orbit positions around Mars -> ALWAYS sol-mars (never Phobos/Kepler).
#    - Europa and Titan targeted directly outside parent planet radius -> sol-europa / sol-titan.
#    - Zero "<null>" presets in GalaxyMapLayer; zero Sol bodies map to "kepler".

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const CameraAndHudLayer := preload("res://scripts/layers/CameraAndHudLayer.gd")
const GalaxyMapLayer := preload("res://scripts/layers/GalaxyMapLayer.gd")
const PlanetarySystemLayer := preload("res://scripts/layers/PlanetarySystemLayer.gd")


func _initialize() -> void:
	_run_tests()


func _run_tests() -> void:
	await process_frame
	# --- 1. CameraAndHudLayer zoom bounds tests (#1697) ---
	var cam := CameraAndHudLayer.new()
	var ldr_earth := BlueprintLoader.new()
	ldr_earth.width = 192
	ldr_earth.height = 124
	var ldr_moon := BlueprintLoader.new()
	ldr_moon.width = 12
	ldr_moon.height = 12
	var ldr_40 := BlueprintLoader.new()
	ldr_40.width = 40
	ldr_40.height = 40

	cam._configure_bounds(ldr_earth, null)
	cam.apply_custom_zoom_bounds(28.0, 290.0)
	if absf(cam._max_dist - 980.0) > 0.01 or absf(cam._exit_up_threshold - 1020.0) > 0.01:
		push_error("[VerifyZoom] 192x124 default 290 failed: max=%.2f exit=%.2f (expected 980/1020)" % [cam._max_dist, cam._exit_up_threshold])
		quit(1)
		return
	if cam._landing_from_system_dist >= cam._max_dist:
		push_error("[VerifyZoom] landing_from_system_dist >= max_dist!")
		quit(1)
		return

	# Slider 150 shortens proportionally
	cam.apply_custom_zoom_bounds(28.0, 150.0)
	var max_150 := cam._max_dist
	var exit_150 := cam._exit_up_threshold
	if max_150 >= 980.0 or exit_150 >= 1020.0 or exit_150 <= 340.0 or cam._landing_from_system_dist >= max_150:
		push_error("[VerifyZoom] 192x124 slider 150 unexpected: max=%.2f exit=%.2f" % [max_150, exit_150])
		quit(1)
		return

	# Repeated reconfigure must NOT double-scale!
	cam._configure_bounds(ldr_earth, null)
	cam._configure_bounds(ldr_earth, null)
	if absf(cam._max_dist - max_150) > 0.01 or absf(cam._exit_up_threshold - exit_150) > 0.01:
		push_error("[VerifyZoom] Double-scaling drift on reconfigure: %.2f/%.2f vs %.2f/%.2f" % [cam._max_dist, cam._exit_up_threshold, max_150, exit_150])
		quit(1)
		return

	# Slider 340 caps at map default 980/1020
	cam.apply_custom_zoom_bounds(28.0, 340.0)
	if absf(cam._max_dist - 980.0) > 0.01 or absf(cam._exit_up_threshold - 1020.0) > 0.01:
		push_error("[VerifyZoom] 192x124 slider 340 should cap at 980/1020, got %.2f/%.2f" % [cam._max_dist, cam._exit_up_threshold])
		quit(1)
		return

	# Round-trip Earth -> Moon -> Earth with default slider 290
	cam.apply_custom_zoom_bounds(28.0, 290.0)
	cam._configure_bounds(ldr_moon, null)
	if absf(cam._exit_up_threshold - 290.0) > 0.01:
		push_error("[VerifyZoom] 12x12 Moon with slider 290 expected exit=290, got %.2f" % cam._exit_up_threshold)
		quit(1)
		return
	cam._configure_bounds(ldr_earth, null)
	if absf(cam._max_dist - 980.0) > 0.01 or absf(cam._exit_up_threshold - 1020.0) > 0.01:
		push_error("[VerifyZoom] Earth->Moon->Earth round-trip failed: %.2f/%.2f" % [cam._max_dist, cam._exit_up_threshold])
		quit(1)
		return

	# Small map 40x40 unchanged
	cam._configure_bounds(ldr_40, null)
	if absf(cam._exit_up_threshold - 290.0) > 0.01 or absf(cam._max_dist - 276.0) > 0.01:
		push_error("[VerifyZoom] 40x40 small map bounds changed unexpectedly: %.2f/%.2f" % [cam._max_dist, cam._exit_up_threshold])
		quit(1)
		return

	# --- 2. GalaxyMapLayer Sol preset hygiene (#1701) ---
	var gal := GalaxyMapLayer.new()
	var gal_root := Node3D.new()
	root.add_child(gal_root)
	gal.build(gal_root, Callable(), Callable())
	for bid in gal.surface_blueprints_by_body_id.keys():
		var meta: Dictionary = gal.surface_blueprints_by_body_id[bid]
		var preset := str(meta.get("preset", ""))
		if preset == "<null>" or preset.is_empty():
			push_error("[VerifyZoom] Body '%s' has invalid preset '%s'!" % [str(bid), preset])
			quit(1)
			return
		if str(meta.get("system_id", "")) == "sol" and preset == "kepler":
			push_error("[VerifyZoom] Sol body '%s' illegally maps to 'kepler'!" % str(bid))
			quit(1)
			return

	# --- 3. PlanetarySystemLayer planet/moon selection rules (#1701 + #1715) ---
	var sys := PlanetarySystemLayer.new()
	var sys_root := Node3D.new()
	root.add_child(sys_root)
	sys.root = sys_root

	var earth_node := Node3D.new()
	earth_node.position = Vector3(10.0, 0.0, 0.0)
	sys_root.add_child(earth_node)
	var moon_node := Node3D.new()
	earth_node.add_child(moon_node)

	var mars_node := Node3D.new()
	mars_node.position = Vector3(25.0, 0.0, 0.0)
	sys_root.add_child(mars_node)
	var phobos_node := Node3D.new()
	mars_node.add_child(phobos_node)

	var jup_node := Node3D.new()
	jup_node.position = Vector3(45.0, 0.0, 0.0)
	sys_root.add_child(jup_node)
	var europa_node := Node3D.new()
	jup_node.add_child(europa_node)

	var sat_node := Node3D.new()
	sat_node.position = Vector3(65.0, 0.0, 0.0)
	sys_root.add_child(sat_node)
	var titan_node := Node3D.new()
	sat_node.add_child(titan_node)

	sys._planet_entries = [
		{"node": earth_node, "visual_radius": 0.9, "orbit_r": 10.0, "init_rad": 0.0, "orbit_speed": 0.0, "data": {"id": "sol-earth", "canLand": true, "surfaceBlueprintId": "earth"}},
		{"node": mars_node, "visual_radius": 0.7, "orbit_r": 25.0, "init_rad": 0.0, "orbit_speed": 0.0, "data": {"id": "sol-mars", "canLand": true, "surfaceBlueprintId": "mars"}},
		{"node": jup_node, "visual_radius": 1.4, "orbit_r": 45.0, "init_rad": 0.0, "orbit_speed": 0.0, "data": {"id": "sol-jupiter", "canLand": false, "surfaceBlueprintId": null}},
		{"node": sat_node, "visual_radius": 1.2, "orbit_r": 65.0, "init_rad": 0.0, "orbit_speed": 0.0, "data": {"id": "sol-saturn", "canLand": false, "surfaceBlueprintId": null}},
	]
	sys._moon_entries = [
		{"node": moon_node, "parent_node": earth_node, "visual_radius": 0.25, "orbit_r": 3.2, "init_rad": 0.0, "orbit_speed": 0.0, "inclination": 0.0, "data": {"id": "sol-moon", "canLand": true, "surfaceBlueprintId": "moon"}},
		{"node": phobos_node, "parent_node": mars_node, "visual_radius": 0.14, "orbit_r": 2.5, "init_rad": 0.0, "orbit_speed": 0.0, "inclination": 0.0, "data": {"id": "sol-phobos", "canLand": false, "surfaceBlueprintId": null}},
		{"node": europa_node, "parent_node": jup_node, "visual_radius": 0.24, "orbit_r": 4.5, "init_rad": 0.0, "orbit_speed": 0.0, "inclination": 0.0, "data": {"id": "sol-europa", "canLand": true, "surfaceBlueprintId": "europa"}},
		{"node": titan_node, "parent_node": sat_node, "visual_radius": 0.28, "orbit_r": 4.5, "init_rad": 0.0, "orbit_speed": 0.0, "inclination": 0.0, "data": {"id": "sol-titan", "canLand": true, "surfaceBlueprintId": "titan"}},
	]

	# 8 orbit positions for Moon around Earth (radius 3.2m, outside Earth click radius 2.16m)
	for step in range(8):
		var ang := float(step) * TAU / 8.0
		sys._moon_entries[0]["init_rad"] = ang
		sys._update_planet_positions()
		# Cursor on Earth -> ALWAYS sol-earth (both local & global)
		var p_loc := sys.find_closest_planet_to_world(earth_node.position, true)
		var p_glb := sys.find_closest_planet_to_world_global(earth_node.global_position, true)
		if str(p_loc.get("id", "")) != "sol-earth" or str(p_glb.get("id", "")) != "sol-earth":
			push_error("[VerifyZoom] Earth pick failed at moon step %d: loc=%s glb=%s" % [step, str(p_loc.get("id", "")), str(p_glb.get("id", ""))])
			quit(1)
			return
		# Cursor directly on Moon outside Earth click radius -> ALWAYS sol-moon!
		var m_loc := sys.find_closest_planet_to_world(sys_root.to_local(moon_node.global_position), true)
		var m_glb := sys.find_closest_planet_to_world_global(moon_node.global_position, true)
		if str(m_loc.get("id", "")) != "sol-moon" or str(m_glb.get("id", "")) != "sol-moon":
			push_error("[VerifyZoom] Moon direct pick failed at step %d: loc=%s glb=%s" % [step, str(m_loc.get("id", "")), str(m_glb.get("id", ""))])
			quit(1)
			return

	# Overlap check: Moon inside Earth's click radius -> Earth wins!
	sys._moon_entries[0]["orbit_r"] = 1.5
	sys._moon_entries[0]["init_rad"] = 0.0
	sys._update_planet_positions()
	var overlap_pick := sys.find_closest_planet_to_world(sys_root.to_local(moon_node.global_position), true)
	if str(overlap_pick.get("id", "")) != "sol-earth":
		push_error("[VerifyZoom] Overlapping Earth/Moon should pick sol-earth, got %s" % str(overlap_pick.get("id", "")))
		quit(1)
		return

	# 8 orbit positions for Phobos around Mars (even with cursor EXACTLY on Phobos -> ALWAYS sol-mars!)
	for step in range(8):
		var ang := float(step) * TAU / 8.0
		sys._moon_entries[1]["init_rad"] = ang
		sys._update_planet_positions()
		var mp_loc := sys.find_closest_planet_to_world(sys_root.to_local(phobos_node.global_position), true)
		var mp_glb := sys.find_closest_planet_to_world_global(phobos_node.global_position, true)
		if str(mp_loc.get("id", "")) != "sol-mars" or str(mp_glb.get("id", "")) != "sol-mars":
			push_error("[VerifyZoom] Phobos cursor pick failed at step %d: loc=%s glb=%s (expected sol-mars)" % [step, str(mp_loc.get("id", "")), str(mp_glb.get("id", ""))])
			quit(1)
			return

	# Europa & Titan directly targeted -> sol-europa & sol-titan!
	sys._update_planet_positions()
	var eu_pick := sys.find_closest_planet_to_world_global(europa_node.global_position, true)
	var ti_pick := sys.find_closest_planet_to_world_global(titan_node.global_position, true)
	if str(eu_pick.get("id", "")) != "sol-europa" or str(ti_pick.get("id", "")) != "sol-titan":
		push_error("[VerifyZoom] Europa/Titan direct pick failed: eu=%s ti=%s" % [str(eu_pick.get("id", "")), str(ti_pick.get("id", ""))])
		quit(1)
		return

	print("[VerifyZoom] PASS — 192x124 Earth 980/1020 + slider 150/340 + 0 reconfigure drift + Earth->Moon->Earth + 40x40 unchanged + 0 '<null>'/kepler in Sol + Earth(8 Moon pos) + Moon direct + overlap->Earth + Mars(8 Phobos pos) + Europa + Titan!")
	quit(0)
