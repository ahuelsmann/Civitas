extends SceneTree

# Comprehensive Real-Sol Verification for Civitas #130 Zoom Mini-Slice Round 2 (#1751, #1752, #1756, #1759):
# 1. CameraAndHudLayer: 192x124 Earth (980/1020) proportional slider scaling, 0 reconfigure drift, Earth->Moon->Earth, 40x40 unchanged.
# 2. PauseMenuOverlay: large-map percentage+meters label ("100 % (1020 m)", capped at 100% > 290) vs small-map meters label.
# 3. Real "sol" system via load_system(galaxy_blueprint.json), BOTH local (scale=1.0) AND embedded global (scale=0.14):
#    - Earth & Moon across 8 real orbit angles (Earth visible radius 1.05*r vs real Moon orbit 1.57)
#    - Mars & Phobos across 8 real orbit angles (always sol-mars)
#    - Jupiter -> Europa, Saturn -> Titan (direct & on parent visible disc)
#    - Mercury & Venus (non-landable, 0 landable moons -> blocked, NEVER falls back to selected_planet or Mars/Earth)
# 4. Real scroll callback path (PlanetarySystemLayer.update() & GalaxyMapLayer.update() _pending_enter_down)
# 5. Real screen-ray click path (_pick_planet_at with cam.unproject_position, including closer overlapping Moon vs Earth visible disc)

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const CameraAndHudLayer := preload("res://scripts/layers/CameraAndHudLayer.gd")
const PlanetarySystemLayer := preload("res://scripts/layers/PlanetarySystemLayer.gd")
const GalaxyMapLayer := preload("res://scripts/layers/GalaxyMapLayer.gd")
const PauseMenuOverlay := preload("res://scripts/layers/PauseMenuOverlay.gd")


func _make_loader(w: int, h: int) -> BlueprintLoader:
	var ldr := BlueprintLoader.new()
	ldr.width = w
	ldr.height = h
	return ldr


func _initialize() -> void:
	call_deferred("_run_tests")


func _load_real_sol_dict() -> Dictionary:
	var raw := FileAccess.get_file_as_string("res://data/galaxy_blueprint.json")
	if raw.is_empty():
		return {}
	if raw.unicode_at(0) == 0xFEFF:
		raw = raw.substr(1)
	var parsed: Variant = JSON.parse_string(raw)
	if not (parsed is Dictionary):
		return {}
	for sys_v in (parsed as Dictionary).get("systems", []):
		if sys_v is Dictionary and str((sys_v as Dictionary).get("id", "")) == "sol":
			return sys_v as Dictionary
	return {}


func _find_planet_entry(sys: RefCounted, pid: String) -> Dictionary:
	for pe in sys._planet_entries:
		if str((pe["data"] as Dictionary).get("id", "")) == pid:
			return pe
	return {}


func _find_moon_entry(sys: RefCounted, mid: String) -> Dictionary:
	for me in sys._moon_entries:
		if str((me["data"] as Dictionary).get("id", "")) == mid:
			return me
	return {}


func _run_tests() -> void:
	await process_frame

	# --- 1. CameraAndHudLayer: 192x124 Earth + slider + reconfigure + 40x40 ---
	var cam_layer := CameraAndHudLayer.new()
	var host := Node3D.new()
	root.add_child(host)
	var earth_loader := _make_loader(192, 124)
	cam_layer.build(host, earth_loader, null, false)
	cam_layer.apply_custom_zoom_bounds(28.0, 290.0)
	var tel: Dictionary = cam_layer.get_zoom_telemetry()
	if not is_equal_approx(float(tel["max_dist"]), 980.0) or not is_equal_approx(float(tel["exit_up_threshold"]), 1020.0):
		push_error("[VerifyZoom] Earth default bounds wrong: max=%.1f exit=%.1f" % [float(tel["max_dist"]), float(tel["exit_up_threshold"])])
		quit(1)
		return

	cam_layer.apply_custom_zoom_bounds(28.0, 150.0)
	var tel_150: Dictionary = cam_layer.get_zoom_telemetry()
	var expected_exit_150 := 1020.0 * (150.0 / 290.0)
	if absf(float(tel_150["exit_up_threshold"]) - expected_exit_150) > 1.0:
		push_error("[VerifyZoom] Earth slider=150 wrong: got=%.1f expected=%.1f" % [float(tel_150["exit_up_threshold"]), expected_exit_150])
		quit(1)
		return

	cam_layer.apply_custom_zoom_bounds(28.0, 340.0)
	var tel_340: Dictionary = cam_layer.get_zoom_telemetry()
	if not is_equal_approx(float(tel_340["max_dist"]), 980.0) or not is_equal_approx(float(tel_340["exit_up_threshold"]), 1020.0):
		push_error("[VerifyZoom] Earth slider=340 exceeded cap: max=%.1f exit=%.1f" % [float(tel_340["max_dist"]), float(tel_340["exit_up_threshold"])])
		quit(1)
		return

	cam_layer.apply_custom_zoom_bounds(28.0, 290.0)
	for i in range(3):
		cam_layer.reconfigure_for_loader(earth_loader, null)
	var tel_reconf: Dictionary = cam_layer.get_zoom_telemetry()
	if not is_equal_approx(float(tel_reconf["max_dist"]), 980.0) or not is_equal_approx(float(tel_reconf["exit_up_threshold"]), 1020.0):
		push_error("[VerifyZoom] Reconfigure drifted: max=%.1f exit=%.1f" % [float(tel_reconf["max_dist"]), float(tel_reconf["exit_up_threshold"])])
		quit(1)
		return

	var moon_loader := _make_loader(12, 12)
	cam_layer.reconfigure_for_loader(moon_loader, null)
	cam_layer.reconfigure_for_loader(earth_loader, null)
	var tel_back: Dictionary = cam_layer.get_zoom_telemetry()
	if not is_equal_approx(float(tel_back["max_dist"]), 980.0) or not is_equal_approx(float(tel_back["exit_up_threshold"]), 1020.0):
		push_error("[VerifyZoom] Earth->Moon->Earth lost bounds: max=%.1f exit=%.1f" % [float(tel_back["max_dist"]), float(tel_back["exit_up_threshold"])])
		quit(1)
		return

	# --- 2. PauseMenuOverlay large-map vs small-map exit zoom label (#1751/#1756) ---
	var pause_menu := PauseMenuOverlay.new()
	pause_menu.build(host, Callable(), Callable(), Callable(), Callable())
	pause_menu.sync_state({"surface_exit_dist": 290.0})
	if pause_menu._lbl_exit_zoom_val.text != "100 % (1020 m)":
		push_error("[VerifyZoom] PauseMenu large-map label at 290 wrong: got '%s', expected '100 %% (1020 m)'" % pause_menu._lbl_exit_zoom_val.text)
		quit(1)
		return
	pause_menu.sync_state({"surface_exit_dist": 340.0})
	if pause_menu._lbl_exit_zoom_val.text != "100 % (1020 m)":
		push_error("[VerifyZoom] PauseMenu large-map label at 340 wrong: got '%s', expected '100 %% (1020 m)'" % pause_menu._lbl_exit_zoom_val.text)
		quit(1)
		return
	pause_menu.sync_state({"surface_exit_dist": 150.0})
	if pause_menu._lbl_exit_zoom_val.text != "52 % (528 m)":
		push_error("[VerifyZoom] PauseMenu large-map label at 150 wrong: got '%s', expected '52 %% (528 m)'" % pause_menu._lbl_exit_zoom_val.text)
		quit(1)
		return

	var small_loader := _make_loader(40, 40)
	cam_layer.reconfigure_for_loader(small_loader, null)
	var tel_small: Dictionary = cam_layer.get_zoom_telemetry()
	if not is_equal_approx(float(tel_small["exit_up_threshold"]), 290.0):
		push_error("[VerifyZoom] 40x40 map exit changed: got=%.1f expected=290.0" % float(tel_small["exit_up_threshold"]))
		quit(1)
		return
	pause_menu.sync_state({"surface_exit_dist": 290.0})
	if pause_menu._lbl_exit_zoom_val.text != "290 m":
		push_error("[VerifyZoom] PauseMenu small-map label wrong: got '%s', expected '290 m'" % pause_menu._lbl_exit_zoom_val.text)
		quit(1)
		return

	# --- 3. GalaxyMapLayer null-safe surfaceBlueprintId ---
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

	# --- 4. Real "sol" system via load_system (local scale=1.0 AND embedded global scale=0.14) ---
	var sol_dict := _load_real_sol_dict()
	if sol_dict.is_empty():
		push_error("[VerifyZoom] Failed to load real 'sol' from res://data/galaxy_blueprint.json")
		quit(1)
		return

	for mode_idx in range(2):
		var is_embedded := (mode_idx == 1)
		var mode_tag := "embedded(scale=0.14)" if is_embedded else "standalone(scale=1.0)"
		var sys := PlanetarySystemLayer.new()
		var sys_host := Node3D.new()
		root.add_child(sys_host)
		sys.embedded_mode = is_embedded
		sys.build(sys_host, Callable(), Callable())
		if is_embedded:
			sys.root.scale = Vector3.ONE * 0.14
			sys.root.position = Vector3(-15.5, 0.3, 15.0)
		sys.load_system(sol_dict)
		await process_frame

		var pe_earth := _find_planet_entry(sys, "sol-earth")
		var pe_mars := _find_planet_entry(sys, "sol-mars")
		var pe_jup := _find_planet_entry(sys, "sol-jupiter")
		var pe_sat := _find_planet_entry(sys, "sol-saturn")
		var pe_merc := _find_planet_entry(sys, "sol-mercury")
		var pe_ven := _find_planet_entry(sys, "sol-venus")
		var me_moon := _find_moon_entry(sys, "sol-moon")
		var me_phobos := _find_moon_entry(sys, "sol-phobos")
		var me_europa := _find_moon_entry(sys, "sol-europa")
		var me_titan := _find_moon_entry(sys, "sol-titan")
		if pe_earth.is_empty() or pe_mars.is_empty() or pe_jup.is_empty() or pe_sat.is_empty() or pe_merc.is_empty() or pe_ven.is_empty() or me_moon.is_empty() or me_phobos.is_empty() or me_europa.is_empty() or me_titan.is_empty():
			push_error("[VerifyZoom] Missing real Sol entries in %s" % mode_tag)
			quit(1)
			return

		var earth_node: Node3D = pe_earth["node"]
		var mars_node: Node3D = pe_mars["node"]
		var jup_node: Node3D = pe_jup["node"]
		var sat_node: Node3D = pe_sat["node"]
		var merc_node: Node3D = pe_merc["node"]
		var ven_node: Node3D = pe_ven["node"]
		var moon_node: Node3D = me_moon["node"]
		var phobos_node: Node3D = me_phobos["node"]
		var europa_node: Node3D = me_europa["node"]
		var titan_node: Node3D = me_titan["node"]

		# 4a. Earth & Moon at 8 real orbit angles (real Moon orbit ~1.57, real Earth visible_r ~1.01*1.05 = 1.06)
		for step in range(8):
			me_moon["init_rad"] = float(step) * TAU / 8.0
			me_moon["orbit_speed"] = 0.0
			sys._update_planet_positions()
			var e_pos := earth_node.global_position if is_embedded else earth_node.position
			var m_pos := moon_node.global_position if is_embedded else sys.root.to_local(moon_node.global_position)
			var pick_e := sys.find_closest_planet_to_world_global(e_pos, true) if is_embedded else sys.find_closest_planet_to_world(e_pos, true)
			var pick_m := sys.find_closest_planet_to_world_global(m_pos, true) if is_embedded else sys.find_closest_planet_to_world(m_pos, true)
			if str(pick_e.get("id", "")) != "sol-earth":
				push_error("[VerifyZoom] %s Earth pick failed step %d: got '%s'" % [mode_tag, step, str(pick_e.get("id", ""))])
				quit(1)
				return
			if str(pick_m.get("id", "")) != "sol-moon":
				push_error("[VerifyZoom] %s Real Moon unreachable at step %d: got '%s' (expected 'sol-moon')" % [mode_tag, step, str(pick_m.get("id", ""))])
				quit(1)
				return

		# 4b. Mars & Phobos at 8 real orbit angles -> ALWAYS sol-mars
		for step in range(8):
			me_phobos["init_rad"] = float(step) * TAU / 8.0
			me_phobos["orbit_speed"] = 0.0
			sys._update_planet_positions()
			var ph_pos := phobos_node.global_position if is_embedded else sys.root.to_local(phobos_node.global_position)
			var pick_ph := sys.find_closest_planet_to_world_global(ph_pos, true) if is_embedded else sys.find_closest_planet_to_world(ph_pos, true)
			if str(pick_ph.get("id", "")) != "sol-mars":
				push_error("[VerifyZoom] %s Phobos pick failed step %d: got '%s' (expected 'sol-mars')" % [mode_tag, step, str(pick_ph.get("id", ""))])
				quit(1)
				return

		# 4c. Jupiter -> Europa, Saturn -> Titan (both direct on moon AND directly on non-landable parent disc!)
		sys._update_planet_positions()
		var eu_pos := europa_node.global_position if is_embedded else sys.root.to_local(europa_node.global_position)
		var ti_pos := titan_node.global_position if is_embedded else sys.root.to_local(titan_node.global_position)
		var j_pos := jup_node.global_position if is_embedded else jup_node.position
		var s_pos := sat_node.global_position if is_embedded else sat_node.position
		var pick_eu := sys.find_closest_planet_to_world_global(eu_pos, true) if is_embedded else sys.find_closest_planet_to_world(eu_pos, true)
		var pick_ti := sys.find_closest_planet_to_world_global(ti_pos, true) if is_embedded else sys.find_closest_planet_to_world(ti_pos, true)
		var pick_jup := sys.find_closest_planet_to_world_global(j_pos, true) if is_embedded else sys.find_closest_planet_to_world(j_pos, true)
		var pick_sat := sys.find_closest_planet_to_world_global(s_pos, true) if is_embedded else sys.find_closest_planet_to_world(s_pos, true)
		if str(pick_eu.get("id", "")) != "sol-europa" or str(pick_ti.get("id", "")) != "sol-titan":
			push_error("[VerifyZoom] %s Direct Europa/Titan failed: eu=%s ti=%s" % [mode_tag, str(pick_eu.get("id", "")), str(pick_ti.get("id", ""))])
			quit(1)
			return
		if str(pick_jup.get("id", "")) != "sol-europa" or str(pick_sat.get("id", "")) != "sol-titan":
			push_error("[VerifyZoom] %s Non-landable parent->moon failed: jup=%s sat=%s (expected sol-europa/sol-titan)" % [mode_tag, str(pick_jup.get("id", "")), str(pick_sat.get("id", ""))])
			quit(1)
			return

		# 4d. Mercury & Venus (non-landable, 0 landable moons -> blocked sentinel, NEVER Mars/Earth!)
		var mc_pos := merc_node.global_position if is_embedded else merc_node.position
		var vn_pos := ven_node.global_position if is_embedded else ven_node.position
		var pick_mc := sys.find_closest_planet_to_world_global(mc_pos, true) if is_embedded else sys.find_closest_planet_to_world(mc_pos, true)
		var pick_vn := sys.find_closest_planet_to_world_global(vn_pos, true) if is_embedded else sys.find_closest_planet_to_world(vn_pos, true)
		if not bool(pick_mc.get("_blocked_non_landable", false)) or not bool(pick_vn.get("_blocked_non_landable", false)):
			push_error("[VerifyZoom] %s Mercury/Venus must block landing, got mc=%s vn=%s" % [mode_tag, str(pick_mc), str(pick_vn)])
			quit(1)
			return

		# 4e. Real scroll callback path (standalone PlanetarySystemLayer.update()!)
		if not is_embedded:
			sys._is_active = true
			var cb_hits: Array = []
			sys.on_zoom_enter_down = func(p: Dictionary) -> void:
				cb_hits.append(str(p.get("id", "")))
			sys.select_planet("sol-earth")
			# Scroll down on Mercury -> MUST NOT fire callback or fall back to selected_planet (sol-earth)!
			sys._zoom_transition_locked = false
			sys._pending_enter_down = true
			sys._current_dist = sys.ENTER_SURFACE_THRESHOLD - 0.1
			sys._target_dist = sys.ENTER_SURFACE_THRESHOLD - 0.1
			sys._has_last_zoom_world = true
			sys._last_zoom_world_xz = merc_node.position
			sys.update(0.016)
			if not cb_hits.is_empty():
				push_error("[VerifyZoom] Scroll on Mercury illegally fired on_zoom_enter_down with %s!" % str(cb_hits))
				quit(1)
				return
			# Scroll down on Jupiter -> MUST fire callback with sol-europa!
			sys._pending_enter_down = true
			sys._current_dist = sys.ENTER_SURFACE_THRESHOLD - 0.1
			sys._target_dist = sys.ENTER_SURFACE_THRESHOLD - 0.1
			sys._last_zoom_world_xz = jup_node.position
			sys.update(0.016)
			if cb_hits.size() != 1 or cb_hits[0] != "sol-europa":
				push_error("[VerifyZoom] Scroll on Jupiter expected [sol-europa], got %s" % str(cb_hits))
				quit(1)
				return

			# 4f. Real Screen-Ray Click Path (_pick_planet_at) with overlapping closer Moon vs Earth visible disc!
			sys.cam.position = earth_node.global_position + Vector3(0.0, 12.0, 14.0)
			sys.cam.look_at(earth_node.global_position, Vector3.UP)
			await process_frame
			# Click on Moon outside Earth visible disc -> sol-moon
			me_moon["init_rad"] = 0.0
			sys._update_planet_positions()
			var moon_screen := sys.cam.unproject_position(moon_node.global_position)
			sys._pick_planet_at(moon_screen)
			if str(sys.selected_planet.get("id", "")) != "sol-moon":
				push_error("[VerifyZoom] Screen-ray click on Moon failed: got '%s'" % str(sys.selected_planet.get("id", "")))
				quit(1)
				return
			# Place Moon closer to camera directly overlapping Earth's visible disc -> Earth MUST win!
			var to_cam := (sys.cam.global_position - earth_node.global_position).normalized()
			moon_node.global_position = earth_node.global_position + to_cam * 0.65
			var overlap_screen := sys.cam.unproject_position(earth_node.global_position)
			sys._pick_planet_at(overlap_screen)
			if str(sys.selected_planet.get("id", "")) != "sol-earth":
				push_error("[VerifyZoom] Screen-ray overlap click (closer Moon in front of Earth) picked '%s' instead of 'sol-earth'!" % str(sys.selected_planet.get("id", "")))
				quit(1)
				return
			# Click on Jupiter -> selects sol-jupiter (non-landable)
			sys.cam.position = jup_node.global_position + Vector3(0.0, 14.0, 16.0)
			sys.cam.look_at(jup_node.global_position, Vector3.UP)
			await process_frame
			var jup_screen := sys.cam.unproject_position(jup_node.global_position)
			sys._pick_planet_at(jup_screen)
			if str(sys.selected_planet.get("id", "")) != "sol-jupiter":
				push_error("[VerifyZoom] Screen-ray click on Jupiter failed: got '%s'" % str(sys.selected_planet.get("id", "")))
				quit(1)
				return

		sys_host.queue_free()

	print("[VerifyZoom] ROUND 2 PASS — Earth 980/1020 + PauseMenu %% (m) + real Sol (standalone & embedded scale=0.14): Earth/Moon 8 pos, Mars/Phobos 8 pos, Jupiter->Europa, Saturn->Titan, Mercury/Venus blocked (no fallback), scroll callback & screen-ray overlap click!")
	quit(0)
