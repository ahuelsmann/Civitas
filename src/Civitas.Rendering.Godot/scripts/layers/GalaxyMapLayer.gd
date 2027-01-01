extends RefCounted

# Civitas #114 — Zoom Layer 3: Master of Orion Spiral Galaxy Map Renderer
# Consumes C# data/galaxy_blueprint.json:
# - Luminous golden-white spiral galactic core fading into indigo-blue spiral arms & dust lanes
# - 30 named star systems + 3 glowing orange-amber Wormholes
# - Crisp glowing star-lane constellation web
# - Subtle glowing faction/discovery rings (cyan, violet, emerald, amber)
# - Crisp 2D projected HUD labels with tiny planet-count pips (••••) above each star name!

const GALAXY_BLUEPRINT_PATH := "res://data/galaxy_blueprint.json"
const GALAXY_SPREAD_MULT := 1.42
const COMFORTABLE_MIN_DIST := 2.4
const COMFORTABLE_MAX_DIST := 185.0
const DEFAULT_DIST := 98.0
const SYSTEM_FOCUS_DIST := 5.8
const GALAXY_OVERVIEW_DIST := 98.0
const ENTER_SURFACE_TARGET_MIN := 1.85
const ENTER_SURFACE_THRESHOLD := 2.15
const LANDING_FROM_SURFACE_DIST := 5.8
const SYSTEM_REVEAL_START_DIST := 24.0
const SYSTEM_REVEAL_FULL_DIST := 11.0
const SYSTEM_HUD_THRESHOLD := 15.0
const ENTER_SYSTEM_TARGET_MIN := 19.0
const ENTER_SYSTEM_THRESHOLD := 22.0
const LANDING_FROM_SYSTEM_DIST := 34.0

const OUTER_SPIRAL_STAR_IDS := [
	"aldebaran", "betelgeuse", "canopus", "fomalhaut", "mira", "procyon",
	"bellatrix", "achernar", "hadar", "alnilam", "castor", "pollux",
	"shaula", "mimosa", "adhara", "regor", "wezen", "sargas",
	"mirfak", "dubhe", "alioth", "alkaid", "avior", "menkalinan",
	"atria", "peacock", "elnath", "alhena", "saiph", "kochab",
	"rasalhague", "algol", "denebola", "alpheratz", "hamal", "diphda",
	"nunki", "enif", "markab", "schedar", "naos", "suhail",
	"mizar", "merak", "phecda", "megrez", "kaus", "aludra",
]

var root: Node3D
var cam: Camera3D
var world_env: WorldEnvironment
var label_layer: CanvasLayer

var galaxy_data: Dictionary = {}
var systems_by_id: Dictionary = {}
var selected_system: Dictionary = {}
var hardware_profile: Dictionary = {}
var surface_blueprints_by_body_id: Dictionary = {}
var _star_system_count: int = 0
var _wormhole_count: int = 0
var _pan_limit_x: float = 36.0
var _pan_limit_z: float = 24.0
var zoom_speed_mult: float = 1.0
var pan_speed_mult: float = 1.0

var _system_nodes: Array[Dictionary] = []
var _deep_space_resources: Array[Dictionary] = []
var selected_deep_space_resource: Dictionary = {}
var _deep_space_root: Node3D
var _anim_time: float = 0.0
var _selection_ring: MeshInstance3D
var _star_lanes_mesh: MeshInstance3D
var star_lanes_enabled: bool = true
var _is_active: bool = false

var _target_focus := Vector3(0.0, 0.0, 1.0)
var _current_focus := Vector3(0.0, 0.0, 1.0)
var _target_yaw: float = 0.0
var _current_yaw: float = 0.0
var _target_pitch: float = 0.92
var _current_pitch: float = 0.92
var _target_dist: float = DEFAULT_DIST
var _current_dist: float = DEFAULT_DIST
var _pending_enter_down: bool = false
var _zoom_transition_locked: bool = false

var _is_orbiting := false
var _is_panning := false
var _mouse_down_pos := Vector2.ZERO
var _mouse_dragged := false
var _zoom_anchor_active := false
var _zoom_anchor_world := Vector3.ZERO
var _zoom_anchor_ray_dir := Vector3.DOWN
var _last_zoom_world_xz := Vector3.ZERO
var _has_last_zoom_world := false
var _last_click_time_ms: int = 0
var _last_click_id: String = ""

var _on_system_selected: Callable
var _on_system_open_requested: Callable
var on_deep_space_resource_selected: Callable
var on_zoom_enter_down: Callable
var on_zoom_enter_surface: Callable
var on_space_scale_changed: Callable

var _embedded_system: RefCounted
var _mounted_system_id: String = ""
var _in_system_scale: bool = false
var _last_reveal_weight: float = 0.0


func build(parent: Node3D, on_selected: Callable, on_open_requested: Callable) -> bool:
	_on_system_selected = on_selected
	_on_system_open_requested = on_open_requested

	var raw := FileAccess.get_file_as_string(GALAXY_BLUEPRINT_PATH)
	if raw.is_empty():
		push_error("[GalaxyMapLayer] Failed to read %s" % GALAXY_BLUEPRINT_PATH)
		return false
	if raw.unicode_at(0) == 0xFEFF:
		raw = raw.substr(1)
	var parsed: Variant = JSON.parse_string(raw)
	if not (parsed is Dictionary):
		push_error("[GalaxyMapLayer] Invalid JSON in %s" % GALAXY_BLUEPRINT_PATH)
		return false
	galaxy_data = parsed

	# Civitas #122 — Hardware-Scaled Startup Universe Generation (fast deterministic expansion)
	var gen_start_usec := Time.get_ticks_usec()
	hardware_profile = _detect_hardware_profile()
	_scale_galaxy_for_hardware(hardware_profile)
	_pregenerate_surface_blueprints()
	hardware_profile["generation_ms"] = float(Time.get_ticks_usec() - gen_start_usec) / 1000.0
	hardware_profile["star_system_count"] = _star_system_count
	hardware_profile["wormhole_count"] = _wormhole_count
	hardware_profile["surface_blueprint_count"] = surface_blueprints_by_body_id.size()

	root = Node3D.new()
	root.name = "GalaxyMapRoot"
	root.visible = false
	parent.add_child(root)

	cam = Camera3D.new()
	cam.name = "GalaxyMapCamera"
	cam.fov = 39.0
	cam.near = 0.04
	cam.far = 1600.0
	root.add_child(cam)

	label_layer = CanvasLayer.new()
	label_layer.name = "GalaxyMapLabels"
	label_layer.layer = 5
	label_layer.visible = false
	parent.add_child(label_layer)

	_build_environment()
	_build_spiral_core()
	_build_systems_and_lanes()
	_sync_camera()

	var default_id := str(galaxy_data.get("defaultSystemId", "sol"))
	select_system(default_id)
	return true


func get_system(system_id: String) -> Dictionary:
	return systems_by_id.get(system_id, {})


func get_star_system_count() -> int:
	return _star_system_count


func get_wormhole_count() -> int:
	return _wormhole_count


func get_hardware_telemetry_line() -> String:
	var tier := str(hardware_profile.get("tier", "Standard"))
	var threads := int(hardware_profile.get("threads", OS.get_processor_count()))
	var ram_gib := int(hardware_profile.get("ram_gib", 16))
	var gpu_tag := "dGPU" if bool(hardware_profile.get("is_discrete_gpu", false)) else "iGPU"
	return "Universum: %d Systeme · Stufe: %s (%d Threads · %d GB RAM · %s)" % [_star_system_count, tier, threads, ram_gib, gpu_tag]


func get_surface_blueprint_for_body(body_id: String) -> Dictionary:
	return surface_blueprints_by_body_id.get(body_id, {})


func _detect_hardware_profile() -> Dictionary:
	var threads := maxi(1, OS.get_processor_count())
	var gpu_name := RenderingServer.get_video_adapter_name()
	if gpu_name.is_empty():
		gpu_name = "Unknown GPU"
	var mem_info := OS.get_memory_info()
	var phys_bytes: int = int(mem_info.get("physical", 0))
	var ram_gib := int(round(float(phys_bytes) / (1024.0 * 1024.0 * 1024.0))) if phys_bytes > 0 else 16
	ram_gib = maxi(2, ram_gib)
	var is_discrete := _detect_discrete_gpu(gpu_name)
	var low_gpu := gpu_name.to_lower()
	var is_software_gpu := low_gpu.contains("microsoft basic") or low_gpu.contains("llvmpipe") or low_gpu.contains("swiftshader")

	var tier := "Minimal"
	var target_systems := 8
	var max_planets_per_sys := 3
	var pregen_target := 4
	var max_map_size := 12
	var galaxy_radius := 38.0 * GALAXY_SPREAD_MULT
	if is_software_gpu or threads <= 2 or ram_gib < 6:
		tier = "Minimal"
		target_systems = 6
		max_planets_per_sys = 3
		pregen_target = 3
		max_map_size = 40
		galaxy_radius = 32.0 * GALAXY_SPREAD_MULT
	elif (threads >= 16 and ram_gib >= 32 and is_discrete):
		tier = "Epic"
		target_systems = 60
		max_planets_per_sys = 8
		pregen_target = 20
		max_map_size = 112
		galaxy_radius = 56.0 * GALAXY_SPREAD_MULT
	elif (threads >= 8 and ram_gib >= 16 and is_discrete):
		tier = "Grand"
		target_systems = 36
		max_planets_per_sys = 7
		pregen_target = 14
		max_map_size = 96
		galaxy_radius = 50.0 * GALAXY_SPREAD_MULT
	elif (threads >= 6 and ram_gib >= 12):
		tier = "Standard"
		target_systems = 18
		max_planets_per_sys = 6
		pregen_target = 8
		max_map_size = 72
		galaxy_radius = 42.0 * GALAXY_SPREAD_MULT
	else:
		tier = "Compact"
		target_systems = 10
		max_planets_per_sys = 4
		pregen_target = 5
		max_map_size = 56
		galaxy_radius = 36.0 * GALAXY_SPREAD_MULT

	_pan_limit_x = galaxy_radius * 0.85
	_pan_limit_z = galaxy_radius * 0.62
	return {
		"tier": tier,
		"threads": threads,
		"ram_gib": ram_gib,
		"gpu": gpu_name,
		"is_discrete_gpu": is_discrete,
		"target_star_systems": target_systems,
		"max_planets_per_system": max_planets_per_sys,
		"pregen_target": pregen_target,
		"max_exoplanet_map_size": max_map_size,
		"galaxy_radius": galaxy_radius,
	}


func _detect_discrete_gpu(adapter: String) -> bool:
	var low := adapter.to_lower()
	if low.is_empty():
		return false
	for integrated_marker in ["microsoft basic", "llvmpipe", "swiftshader", "uhd graphics", "iris", "intel hd", "intel(r) hd"]:
		if low.contains(integrated_marker):
			return false
	for discrete_marker in ["nvidia", "geforce", "rtx", "gtx", "quadro", "radeon rx", "radeon pro", "firepro", "intel arc", "intel(r) arc"]:
		if low.contains(discrete_marker):
			return true
	return false


func _scale_galaxy_for_hardware(profile: Dictionary) -> void:
	var target_stars := int(profile.get("target_star_systems", 36))
	var galaxy_radius := float(profile.get("galaxy_radius", 48.0))
	var raw_systems: Array = galaxy_data.get("systems", []) if galaxy_data.get("systems", []) is Array else []
	var star_systems: Array = []
	var wormholes: Array = []

	for s_var in raw_systems:
		if not (s_var is Dictionary):
			continue
		var s: Dictionary = (s_var as Dictionary).duplicate(true)
		# Give generous breathing room between star systems across the galaxy!
		s["galaxyX"] = float(s.get("galaxyX", 0.0)) * GALAXY_SPREAD_MULT
		s["galaxyZ"] = float(s.get("galaxyZ", 0.0)) * GALAXY_SPREAD_MULT
		if str(s.get("spectralKind", "")) == "wormhole":
			wormholes.append(s)
		else:
			_ensure_system_planets_landable(s)
			star_systems.append(s)

	if star_systems.size() > target_stars:
		star_systems = star_systems.slice(0, target_stars)
	elif star_systems.size() < target_stars:
		var extra := target_stars - star_systems.size()
		_append_outer_spiral_systems(star_systems, extra, galaxy_radius)

	var combined: Array = []
	combined.append_array(star_systems)
	combined.append_array(wormholes)

	_star_system_count = star_systems.size()
	_wormhole_count = wormholes.size()
	galaxy_data["systems"] = combined
	galaxy_data["galaxyRadius"] = galaxy_radius
	galaxy_data["starLanes"] = _rebuild_constellation_lanes(combined)


func _ensure_system_planets_landable(sys: Dictionary) -> void:
	var sid := str(sys.get("id", ""))
	var planets_raw: Variant = sys.get("planets", [])
	if not (planets_raw is Array):
		return
	var planets := planets_raw as Array
	var has_landable := false
	for p_var in planets:
		if not (p_var is Dictionary):
			continue
		var p := p_var as Dictionary
		var kind := str(p.get("kind", "barrenRock"))
		if sid != "sol" and sid != "kepler":
			if kind != "gasGiantRinged":
				p["canLand"] = true
				p["surfaceBlueprintId"] = _resolve_surface_preset_for_kind(kind)
				p["summaryDe"] = "Landbare Welt — dynamische 24×24 Weg-C-Oberfläche beim Hineinzoomen."
				p["summaryEn"] = "Landable world — dynamic 24x24 Weg C surface on zoom-in."
		if bool(p.get("canLand", false)):
			has_landable = true
	if not has_landable and not planets.is_empty() and planets[0] is Dictionary:
		var p0 := planets[0] as Dictionary
		p0["kind"] = "exoplanetLush"
		p0["hasRings"] = false
		p0["canLand"] = true
		p0["surfaceBlueprintId"] = "kepler"
		p0["summaryDe"] = "Landbarer Exoplanet — dynamische 24×24 Weg-C-Oberfläche beim Hineinzoomen."


func _append_outer_spiral_systems(star_systems: Array, extra_count: int, galaxy_radius: float) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 2026122
	var spectral_pool := ["yellowG", "orangeK", "blueWhiteB", "redDwarfM", "redSupergiant", "binaryCyanViolet"]
	var accent_pool := ["none", "none", "cyan", "emerald", "violet", "amber"]
	var planet_pool := ["barrenRock", "desertWorld", "exoplanetLush", "oceanWorld", "gasGiantRinged", "iceWorld"]
	var numerals := ["I", "II", "III", "IV", "V", "VI"]

	for i in range(extra_count):
		var sid: String = str(OUTER_SPIRAL_STAR_IDS[i]) if i < OUTER_SPIRAL_STAR_IDS.size() else ("sector-%02d" % (i + 1))
		var sname: String = sid.to_upper()
		var spectral: String = "redSupergiant" if sid == "betelgeuse" else ("binaryCyanViolet" if sid == "castor" else spectral_pool[rng.randi_range(0, spectral_pool.size() - 1)])
		var is_bin := (spectral == "binaryCyanViolet")
		var accent: String = "amber" if sid == "betelgeuse" else accent_pool[rng.randi_range(0, accent_pool.size() - 1)]
		var p_count := rng.randi_range(3, 5)
		var star_r := snappedf(rng.randf_range(1.88, 2.12) if spectral == "redSupergiant" else (rng.randf_range(1.36, 1.64) if spectral == "blueWhiteB" else (rng.randf_range(0.76, 0.94) if spectral == "redDwarfM" else rng.randf_range(1.02, 1.36))), 0.01)

		var arm := i % 3
		var arm_base := float(arm) * (TAU / 3.0)
		var gx := 0.0
		var gz := 0.0
		var gy := snappedf(rng.randf_range(-0.7, 0.7), 0.01)

		for _attempt in range(28):
			var r := rng.randf_range(0.42, 0.94) * (galaxy_radius * 0.92)
			var ang := arm_base + r * 0.055 + rng.randf_range(-0.29, 0.29)
			var cx := cos(ang) * r
			var cz := sin(ang) * r * 0.72
			if cx * cx + cz * cz < 15.0 * 15.0:
				continue
			var too_close := false
			for ex_var in star_systems:
				var ex := ex_var as Dictionary
				var dx := float(ex.get("galaxyX", 0.0)) - cx
				var dz := float(ex.get("galaxyZ", 0.0)) - cz
				if dx * dx + dz * dz < 6.8 * 6.8:
					too_close = true
					break
			gx = cx
			gz = cz
			if not too_close:
				break

		var planets: Array = []
		var orbit := 7.2
		var any_landable := false
		for pi in range(p_count):
			var kind: String = "barrenRock" if (pi == 0 and p_count >= 3) else planet_pool[rng.randi_range(0, planet_pool.size() - 1)]
			var is_gas := (kind == "gasGiantRinged")
			var has_rings := is_gas and rng.randf() < 0.65
			var can_land := not is_gas
			if can_land:
				any_landable = true
			var surf_id := _resolve_surface_preset_for_kind(kind)
			var rad := rng.randf_range(1.25, 1.66) if is_gas else rng.randf_range(0.48, 0.90)
			var spd := maxf(0.045, 0.34 / (1.0 + float(pi) * 0.58))
			var init_ang := rng.randf_range(0.0, 360.0)
			var num_str: String = numerals[pi] if pi < numerals.size() else str(pi + 1)
			var p_dict := {
				"id": "%s-%d" % [sid, pi + 1],
				"name": "%s %s" % [sname, num_str],
				"kind": kind,
				"orbitRadius": snappedf(orbit, 0.1),
				"orbitSpeed": snappedf(spd, 0.001),
				"initialAngleDegrees": snappedf(init_ang, 0.1),
				"radius": snappedf(rad, 0.02),
				"hasRings": has_rings,
				"canLand": can_land,
				"surfaceBlueprintId": surf_id,
				"summaryDe": "Landbare Welt — dynamische 24×24 Weg-C-Oberfläche beim Hineinzoomen." if can_land else "Gasriese im äußeren Spiralarm.",
				"summaryEn": "Landable world — dynamic 24x24 Weg C surface on zoom-in." if can_land else "Gas giant in the outer spiral arm.",
			}
			if is_gas and rng.randf() < 0.55:
				p_dict["moons"] = [{
					"id": "%s-%d-moon-a" % [sid, pi + 1],
					"name": "%s %s-a" % [sname, num_str],
					"kind": "iceWorld" if rng.randf() < 0.5 else "barrenRock",
					"orbitRadius": snappedf(rad * 2.4, 0.05),
					"orbitSpeed": 1.15,
					"initialAngleDegrees": snappedf(rng.randf_range(0.0, 360.0), 0.1),
					"radius": 0.22,
					"summaryDe": "Landbarer Mond im äußeren Orbit.",
					"summaryEn": "Landable moon in outer orbit.",
				}]
			planets.append(p_dict)
			orbit += 6.6 if is_gas else 5.1

		if not any_landable and not planets.is_empty():
			var p0 := planets[0] as Dictionary
			p0["kind"] = "exoplanetLush"
			p0["hasRings"] = false
			p0["canLand"] = true
			p0["surfaceBlueprintId"] = "kepler"
			p0["summaryDe"] = "Landbarer Exoplanet — dynamische 24×24 Weg-C-Oberfläche beim Hineinzoomen."

		var space_res: Array = [
			{
				"id": "%s-res-1" % sid,
				"kind": "durantiumAsteroids" if (i % 2 == 0) else "promethionNebula",
				"nameDe": "Durantium-Asteroiden" if (i % 2 == 0) else "Promethion-Nebel",
				"nameEn": "Durantium Asteroids" if (i % 2 == 0) else "Promethion Nebula",
				"categoryDe": "Strategisches Erz" if (i % 2 == 0) else "Kosmischer Nebel",
				"categoryEn": "Strategic Ore" if (i % 2 == 0) else "Cosmic Nebula",
				"orbitRadius": 15.5,
				"orbitSpeed": 0.09,
				"initialAngleDegrees": snappedf(rng.randf_range(0.0, 360.0), 0.1),
				"orbitInclination": 0.08,
				"strategicYield": 3 if (i % 2 == 0) else 2,
				"researchYield": 0 if (i % 2 == 0) else 2,
				"energyYield": 1 if (i % 2 == 0) else 3,
				"descriptionDe": "Strategische 3D-Weltraumressource im %s-Sektor." % sname,
				"descriptionEn": "Strategic 3D space resource in the %s sector." % sname,
			},
			{
				"id": "%s-res-2" % sid,
				"kind": "antimatterCloud" if (i % 3 == 0) else ("eleriumCrystal" if (i % 3 == 1) else "precursorRelic"),
				"nameDe": "Antimaterie-Wolke" if (i % 3 == 0) else ("Elerium-Kristall" if (i % 3 == 1) else "Vorläufer-Relikt"),
				"nameEn": "Antimatter Cloud" if (i % 3 == 0) else ("Elerium Crystal" if (i % 3 == 1) else "Precursor Relic"),
				"categoryDe": "Hochenergie-Anomalie" if (i % 3 == 0) else ("Quanten-Kristall" if (i % 3 == 1) else "Uraltes Artefakt"),
				"categoryEn": "High-Energy Anomaly" if (i % 3 == 0) else ("Quantum Crystal" if (i % 3 == 1) else "Ancient Artifact"),
				"orbitRadius": 23.2,
				"orbitSpeed": 0.06,
				"initialAngleDegrees": snappedf(rng.randf_range(0.0, 360.0), 0.1),
				"orbitInclination": -0.10,
				"strategicYield": 2,
				"researchYield": 3,
				"energyYield": 3,
				"descriptionDe": "Seltene kosmische Ressource im äußeren %s-System." % sname,
				"descriptionEn": "Rare cosmic resource in the outer %s system." % sname,
			},
		]

		star_systems.append({
			"id": sid,
			"name": sname,
			"spectralKind": spectral,
			"isBinary": is_bin,
			"galaxyX": snappedf(gx, 0.01),
			"galaxyY": gy,
			"galaxyZ": snappedf(gz, 0.01),
			"starRadius": star_r,
			"ringAccent": accent,
			"asteroidBeltInnerRadius": 24.5,
			"asteroidBeltOuterRadius": 26.8,
			"cometCount": 1,
			"descriptionDe": "Dynamisch generiertes Spiralarmsystem im Sektor %s mit landbaren Welten." % sname,
			"descriptionEn": "Dynamically generated spiral arm system in the %s sector with landable worlds." % sname,
			"planets": planets,
			"spaceResources": space_res,
		})


func _rebuild_constellation_lanes(systems: Array) -> Array:
	var lanes: Array = []
	var edge_set: Dictionary = {}
	var by_id: Dictionary = {}
	for s_var in systems:
		if s_var is Dictionary:
			var sd := s_var as Dictionary
			by_id[str(sd.get("id", ""))] = sd

	for i in range(systems.size()):
		var a: Dictionary = systems[i]
		var ax := float(a.get("galaxyX", 0.0))
		var az := float(a.get("galaxyZ", 0.0))
		var candidates: Array = []
		for j in range(systems.size()):
			if i == j:
				continue
			var b: Dictionary = systems[j]
			var bx := float(b.get("galaxyX", 0.0))
			var bz := float(b.get("galaxyZ", 0.0))
			var dx := ax - bx
			var dz := az - bz
			var d2 := dx * dx + dz * dz
			if d2 > 28.0 * 28.0:
				continue
			if _crosses_core(ax, az, bx, bz, 7.6):
				continue
			candidates.append({"sys": b, "d2": d2})
		candidates.sort_custom(func(x: Dictionary, y: Dictionary) -> bool: return float(x["d2"]) < float(y["d2"]))
		var max_links := 2 if str(a.get("spectralKind", "")) == "wormhole" else 3
		var added := 0
		for cand in candidates:
			if added >= max_links:
				break
			if added >= 2 and float(cand["d2"]) > 16.5 * 16.5:
				break
			var target: Dictionary = cand["sys"]
			var is_wh := str(a.get("spectralKind", "")) == "wormhole" or str(target.get("spectralKind", "")) == "wormhole"
			var acc := "amber" if is_wh else (str(a.get("ringAccent", "none")) if str(a.get("ringAccent", "none")) == str(target.get("ringAccent", "none")) and str(a.get("ringAccent", "none")) != "none" else "slate")
			_try_add_lane(lanes, edge_set, str(a.get("id", "")), str(target.get("id", "")), is_wh, acc)
			added += 1

	if by_id.has("sol") and by_id.has("centauri"):
		_try_add_lane(lanes, edge_set, "sol", "centauri", false, "cyan")
	if by_id.has("kepler") and by_id.has("andromeda-gate"):
		_try_add_lane(lanes, edge_set, "kepler", "andromeda-gate", false, "emerald")
	return lanes


func _crosses_core(ax: float, az: float, bx: float, bz: float, core_r: float) -> bool:
	var abx := bx - ax
	var abz := bz - az
	var ab_len2 := abx * abx + abz * abz
	if ab_len2 < 0.0001:
		return false
	var t := clampf(-(ax * abx + az * abz) / ab_len2, 0.0, 1.0)
	var px := ax + abx * t
	var pz := az + abz * t
	return (px * px + pz * pz) < (core_r * core_r)


func _try_add_lane(lanes: Array, edge_set: Dictionary, from_id: String, to_id: String, is_wh: bool, accent: String) -> void:
	if from_id.is_empty() or to_id.is_empty() or from_id == to_id:
		return
	var key := "%s|%s" % [from_id, to_id] if from_id < to_id else "%s|%s" % [to_id, from_id]
	if edge_set.has(key):
		return
	edge_set[key] = true
	lanes.append({
		"fromSystemId": from_id,
		"toSystemId": to_id,
		"isWormholeLink": is_wh,
		"accentColor": accent,
	})


func _pregenerate_surface_blueprints() -> void:
	surface_blueprints_by_body_id.clear()
	var max_map := int(hardware_profile.get("max_exoplanet_map_size", 24))
	var systems_raw: Variant = galaxy_data.get("systems", [])
	if not (systems_raw is Array):
		return
	for s_var in (systems_raw as Array):
		if not (s_var is Dictionary):
			continue
		var sys := s_var as Dictionary
		var sid := str(sys.get("id", ""))
		var planets_raw: Variant = sys.get("planets", [])
		if not (planets_raw is Array):
			continue
		for p_var in (planets_raw as Array):
			if not (p_var is Dictionary):
				continue
			var p := p_var as Dictionary
			var pid := str(p.get("id", ""))
			var p_kind := str(p.get("kind", "barrenRock"))
			var p_rad := float(p.get("radius", 0.72))
			if bool(p.get("canLand", false)):
				var preset := str(p.get("surfaceBlueprintId", ""))
				if pid == "sol-mercury":
					preset = "moon"
				elif pid == "sol-venus":
					preset = "titan"
				elif preset.is_empty() or (sid != "sol" and (preset == "earth" or preset == "mars")):
					preset = _resolve_surface_preset_for_kind(p_kind, sid == "sol", false)
				var map_sz := _resolve_world_map_size(pid, p_rad, false, max_map)
				surface_blueprints_by_body_id[pid] = {
					"body_id": pid,
					"display_name": str(p.get("name", pid)),
					"system_id": sid,
					"preset": preset,
					"kind": p_kind,
					"is_moon": false,
					"map_size": map_sz,
					"default_season": _resolve_default_season_for_kind(p_kind, pid),
					"surface_seed": pid.hash(),
				}
			var moons_raw: Variant = p.get("moons", [])
			if moons_raw is Array:
				for m_var in (moons_raw as Array):
					if not (m_var is Dictionary):
						continue
					var m := m_var as Dictionary
					var mid := str(m.get("id", ""))
					var m_kind := str(m.get("kind", "barrenRock"))
					var explicit_mp := str(m.get("surfaceBlueprintId", ""))
					var m_preset := explicit_mp if (not explicit_mp.is_empty() and sid == "sol") else _resolve_surface_preset_for_kind(m_kind, sid == "sol", true)
					surface_blueprints_by_body_id[mid] = {
						"body_id": mid,
						"display_name": str(m.get("name", mid)),
						"system_id": sid,
						"preset": m_preset,
						"kind": m_kind,
						"is_moon": true,
						"map_size": 12,
						"default_season": _resolve_default_season_for_kind(m_kind, mid),
						"surface_seed": mid.hash(),
					}


func _resolve_world_map_size(body_id: String, body_radius: float, is_moon: bool, max_map: int) -> int:
	if body_id == "sol-earth" or body_id == "sol-mars":
		return 24
	if body_id == "kepler-442b":
		return mini(24, max_map)
	if is_moon or body_radius < 0.72 or max_map <= 12:
		return 12
	return 24


func _resolve_surface_preset_for_kind(kind: String, is_sol: bool = false, is_moon: bool = false) -> String:
	if is_sol:
		match kind:
			"terrestrialEarth", "oceanWorld":
				return "earth"
			"desertWorld", "barrenRock":
				return "moon" if is_moon else "mars"
			"iceWorld":
				return "europa" if is_moon else "kepler"
			"exoplanetLush":
				return "kepler"
			_:
				return "moon" if is_moon else "earth"
	# Foreign star systems NEVER reuse Sol's Earth or Sol's Mars!
	# Every foreign planet/moon gets a 100% unique procedural 3D world seeded by its body_id.
	if is_moon:
		match kind:
			"iceWorld":
				return "europa"
			"desertWorld":
				return "titan"
			"exoplanetLush", "terrestrialEarth", "oceanWorld":
				return "kepler"
			_:
				return "moon"
	match kind:
		"barrenRock":
			return "moon"
		"terrestrialEarth", "oceanWorld", "exoplanetLush", "desertWorld", "iceWorld":
			return "kepler"
		_:
			return "kepler"


func _resolve_default_season_for_kind(kind: String, body_id: String) -> String:
	if body_id == "sol-earth" or body_id == "sol-mars" or body_id == "kepler-442b":
		return "summer"
	match kind:
		"iceWorld":
			return "winter"
		"oceanWorld":
			return "spring"
		"exoplanetLush":
			return "autumn" if (abs(body_id.hash()) % 3 == 0) else "summer"
		_:
			return "summer"


func attach_embedded_system(sys_layer: RefCounted) -> void:
	_embedded_system = sys_layer
	_mounted_system_id = ""


func is_in_system_scale() -> bool:
	return _in_system_scale


func get_mounted_system_id() -> String:
	return _mounted_system_id


func warm_startup_views(system_id: String, wait_for_render: Callable) -> void:
	var focus := _current_focus
	var distance := _current_dist
	var pitch := _current_pitch
	var mounted := _mounted_system_id
	var scale_callback := on_space_scale_changed
	on_space_scale_changed = Callable()

	_current_dist = GALAXY_OVERVIEW_DIST
	_current_pitch = 0.92
	_sync_camera()
	_step_embedded_system(0.0)
	await wait_for_render.call("Galaxie wird vorbereitet", "warm-galaxy")

	var system: Dictionary = get_system(system_id)
	if system.is_empty() or str(system.get("spectralKind", "")) == "wormhole":
		system = get_system("sol")
	if not system.is_empty():
		_mount_embedded_system(system)
		_current_focus = Vector3(
			clampf(float(system.get("galaxyX", 0.0)), -_pan_limit_x, _pan_limit_x),
			0.0,
			clampf(float(system.get("galaxyZ", 0.0)), -_pan_limit_z, _pan_limit_z)
		)
		_current_dist = SYSTEM_FOCUS_DIST
		_current_pitch = 0.56
		_sync_camera()
		_step_embedded_system(0.0)
		await wait_for_render.call("Planetensystem wird vorbereitet", "warm-system")

	_current_focus = focus
	_current_dist = distance
	_current_pitch = pitch
	_sync_camera()
	_step_embedded_system(0.0)
	_mounted_system_id = mounted
	on_space_scale_changed = scale_callback


func glide_to_system(system_id: String, instant: bool = false) -> void:
	if not systems_by_id.has(system_id):
		system_id = "sol"
	if not systems_by_id.has(system_id):
		return
	var sys: Dictionary = systems_by_id[system_id]
	select_system(system_id)
	_mount_embedded_system(sys)
	var pos := Vector3(
		clampf(float(sys.get("galaxyX", 0.0)), -_pan_limit_x, _pan_limit_x),
		0.0,
		clampf(float(sys.get("galaxyZ", 0.0)), -_pan_limit_z, _pan_limit_z)
	)
	_zoom_anchor_active = false
	_has_last_zoom_world = false
	_pending_enter_down = false
	_target_focus = pos
	_target_dist = SYSTEM_FOCUS_DIST
	_target_pitch = 0.56
	if instant:
		_current_focus = _target_focus
		_current_dist = _target_dist
		_current_pitch = _target_pitch
		_sync_camera()
		_step_embedded_system(0.0)


func glide_to_galaxy(instant: bool = false) -> void:
	_zoom_anchor_active = false
	_has_last_zoom_world = false
	_pending_enter_down = false
	_target_dist = GALAXY_OVERVIEW_DIST
	_target_pitch = 0.92
	if instant:
		_current_dist = _target_dist
		_current_pitch = _target_pitch
		_sync_camera()
		_step_embedded_system(0.0)


func focus_on_embedded_planet(system_id: String, planet_id_or_surface_id: String, landing_dist: float = LANDING_FROM_SURFACE_DIST) -> void:
	if not systems_by_id.has(system_id):
		system_id = "sol"
	if systems_by_id.has(system_id):
		var sys: Dictionary = systems_by_id[system_id]
		select_system(system_id)
		_mount_embedded_system(sys)
		if _embedded_system:
			_embedded_system.update_embedded(0.0, 1.0, landing_dist / 0.095)
			var p_pos: Vector3 = _embedded_system.get_planet_global_pos(planet_id_or_surface_id)
			_zoom_anchor_active = false
			_has_last_zoom_world = false
			_pending_enter_down = false
			_target_focus = Vector3(clampf(p_pos.x, -_pan_limit_x, _pan_limit_x), 0.0, clampf(p_pos.z, -_pan_limit_z, _pan_limit_z))
			_current_focus = _target_focus
			_target_dist = clampf(landing_dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)
			_current_dist = _target_dist
			_target_pitch = 0.56
			_current_pitch = _target_pitch
			_sync_camera()
			_step_embedded_system(0.0)


func _mount_embedded_system(sys: Dictionary) -> void:
	if _embedded_system == null or sys.is_empty():
		return
	var sid := str(sys.get("id", ""))
	if sid.is_empty() or str(sys.get("spectralKind", "")) == "wormhole":
		return
	if sid == _mounted_system_id:
		return
	_mounted_system_id = sid
	_embedded_system.load_system(sys)


func _step_embedded_system(delta: float) -> void:
	if _embedded_system == null:
		return
	var reveal := 0.0
	if _current_dist < SYSTEM_REVEAL_START_DIST:
		var nearest := find_closest_system_to_world(_current_focus, 14.0)
		if not nearest.is_empty():
			var n_id := str(nearest.get("id", ""))
			if n_id != _mounted_system_id:
				_mount_embedded_system(nearest)
				if on_space_scale_changed.is_valid():
					on_space_scale_changed.call(true, n_id)
		reveal = clampf((SYSTEM_REVEAL_START_DIST - _current_dist) / (SYSTEM_REVEAL_START_DIST - SYSTEM_REVEAL_FULL_DIST), 0.0, 1.0)
		reveal = reveal * reveal * (3.0 - 2.0 * reveal)
	_last_reveal_weight = reveal
	_embedded_system.update_embedded(delta, reveal, _current_dist / 0.095)

	# Hide galaxy placeholder star core, faction ring, selection ring & star lanes smoothly as the 3D system unfolds!
	var gal_overlay_alpha := clampf(1.0 - reveal * 1.55, 0.0, 1.0)
	for entry in _system_nodes:
		var sid := str((entry["data"] as Dictionary).get("id", ""))
		var hide_placeholder := (sid == _mounted_system_id and reveal > 0.25)
		var core_mi: MeshInstance3D = entry.get("core_mi", null)
		var bin_mi: MeshInstance3D = entry.get("bin_mi", null)
		var flare_mi: MeshInstance3D = entry.get("flare_mi", null)
		var ring_mi: MeshInstance3D = entry.get("ring_mi", null)
		if is_instance_valid(core_mi):
			core_mi.visible = not hide_placeholder
		if is_instance_valid(bin_mi):
			bin_mi.visible = not hide_placeholder
		if is_instance_valid(flare_mi):
			flare_mi.visible = not hide_placeholder
		if is_instance_valid(ring_mi):
			var hide_ring := (sid == _mounted_system_id and reveal > 0.15) or (gal_overlay_alpha <= 0.02)
			ring_mi.visible = not hide_ring
			if not hide_ring and ring_mi.material_override is StandardMaterial3D:
				var rmat := ring_mi.material_override as StandardMaterial3D
				var base_a := float(entry.get("ring_base_alpha", 0.9))
				rmat.albedo_color.a = base_a * gal_overlay_alpha

	if is_instance_valid(_selection_ring):
		var show_sel := (not selected_system.is_empty()) and (gal_overlay_alpha > 0.02)
		_selection_ring.visible = show_sel
		if show_sel and _selection_ring.material_override is StandardMaterial3D:
			(_selection_ring.material_override as StandardMaterial3D).albedo_color.a = 0.95 * gal_overlay_alpha

	if is_instance_valid(_star_lanes_mesh):
		var show_lanes := star_lanes_enabled and (gal_overlay_alpha > 0.02)
		_star_lanes_mesh.visible = show_lanes
		if show_lanes and _star_lanes_mesh.material_override is StandardMaterial3D:
			(_star_lanes_mesh.material_override as StandardMaterial3D).albedo_color.a = gal_overlay_alpha

	if is_instance_valid(_deep_space_root):
		_deep_space_root.visible = (reveal < 0.72)

	if label_layer:
		label_layer.visible = _is_active and (reveal < 0.55)

	var now_sys_scale := (_current_dist <= SYSTEM_HUD_THRESHOLD and not _mounted_system_id.is_empty())
	if now_sys_scale != _in_system_scale:
		_in_system_scale = now_sys_scale
		if on_space_scale_changed.is_valid():
			on_space_scale_changed.call(_in_system_scale, _mounted_system_id)


func set_active(enabled: bool) -> void:
	_is_active = enabled
	if not enabled:
		_is_orbiting = false
		_is_panning = false
		if _embedded_system:
			_embedded_system.update_embedded(0.0, 0.0, 99.0)
	if root:
		root.visible = enabled
	if label_layer:
		label_layer.visible = enabled and (_last_reveal_weight < 0.55)
	if world_env:
		if enabled and world_env.get_parent() == null:
			root.add_child(world_env)
		elif not enabled and world_env.get_parent() != null:
			root.remove_child(world_env)
	if enabled and cam:
		cam.current = true
		_sync_camera()
		_update_labels()


func select_system(system_id: String) -> void:
	if not systems_by_id.has(system_id):
		return
	selected_deep_space_resource = {}
	selected_system = systems_by_id[system_id]
	var pos := Vector3(
		float(selected_system.get("galaxyX", 0.0)),
		float(selected_system.get("galaxyY", 0.0)),
		float(selected_system.get("galaxyZ", 0.0))
	)
	if _selection_ring:
		_selection_ring.position = pos
		_selection_ring.scale = Vector3.ONE
		_selection_ring.visible = (_last_reveal_weight < 0.55)
	if _on_system_selected.is_valid():
		_on_system_selected.call(selected_system)


func select_deep_space_resource(res_id: String) -> void:
	for entry in _deep_space_resources:
		var data: Dictionary = entry["data"]
		if str(data.get("id", "")) == res_id:
			selected_system = {}
			selected_deep_space_resource = data
			var pos: Vector3 = entry["pos"]
			if _selection_ring:
				_selection_ring.position = pos
				_selection_ring.scale = Vector3.ONE * 0.62
				_selection_ring.visible = (_last_reveal_weight < 0.55)
			if on_deep_space_resource_selected.is_valid():
				on_deep_space_resource_selected.call(data)
			return


func focus_on_system(system_id: String, instant: bool = true) -> void:
	if not systems_by_id.has(system_id):
		return
	select_system(system_id)
	var sys: Dictionary = systems_by_id[system_id]
	var pos := Vector3(
		clampf(float(sys.get("galaxyX", 0.0)), -_pan_limit_x, _pan_limit_x),
		0.0,
		clampf(float(sys.get("galaxyZ", 0.0)), -_pan_limit_z, _pan_limit_z)
	)
	_zoom_anchor_active = false
	_has_last_zoom_world = false
	_target_focus = pos
	if instant:
		_current_focus = pos
		_sync_camera()


func find_closest_system_to_world(world_xz: Vector3, max_radius: float = 28.0) -> Dictionary:
	var best_d2 := max_radius * max_radius
	var best_sys: Dictionary = {}
	for entry in _system_nodes:
		var data: Dictionary = entry["data"]
		if str(data.get("spectralKind", "")) == "wormhole":
			continue
		var pos: Vector3 = entry["pos"]
		var dx := pos.x - world_xz.x
		var dz := pos.z - world_xz.z
		var d2 := dx * dx + dz * dz
		if d2 < best_d2:
			best_d2 = d2
			best_sys = data
	return best_sys


func set_star_lanes_visible(enabled: bool) -> void:
	star_lanes_enabled = enabled
	if is_instance_valid(_star_lanes_mesh):
		_star_lanes_mesh.visible = enabled


func toggle_star_lanes() -> bool:
	set_star_lanes_visible(not star_lanes_enabled)
	return star_lanes_enabled


func set_zoom_transition_locked(locked: bool) -> void:
	_zoom_transition_locked = locked
	if locked:
		_pending_enter_down = false
		_target_dist = clampf(_target_dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)


func set_zoom_distance(dist: float, instant: bool = true) -> void:
	_pending_enter_down = false
	_zoom_anchor_active = false
	_target_dist = clampf(dist, COMFORTABLE_MIN_DIST, COMFORTABLE_MAX_DIST)
	if instant:
		_current_dist = _target_dist
		_sync_camera()


func update(delta: float) -> void:
	if not _is_active:
		return
	_handle_keyboard_pan(delta)
	_animate_stars(delta)
	var t := clampf(delta * 8.0, 0.0, 1.0)
	_current_yaw = lerp_angle(_current_yaw, _target_yaw, t)
	_current_pitch = lerpf(_current_pitch, _target_pitch, t)
	var zoom_blend := 1.0 - exp(-15.0 * delta)
	var cur_log := log(maxf(0.01, _current_dist))
	var tgt_log := log(maxf(0.01, _target_dist))
	var next_dist := exp(lerpf(cur_log, tgt_log, zoom_blend))
	_current_dist = _target_dist if absf(next_dist - _target_dist) <= 1e-4 else next_dist
	if _zoom_anchor_active and absf(_zoom_anchor_ray_dir.y) > 0.01:
		var cos_p := cos(_current_pitch)
		var offset_dir := Vector3(sin(_current_yaw) * cos_p, sin(_current_pitch), cos(_current_yaw) * cos_p)
		var t_cur := (0.0 - (_current_focus.y + offset_dir.y * _current_dist)) / _zoom_anchor_ray_dir.y
		if t_cur > 0.0:
			var cur_cam_pos := _zoom_anchor_world - _zoom_anchor_ray_dir * t_cur
			_current_focus = Vector3(
				clampf(cur_cam_pos.x - offset_dir.x * _current_dist, -_pan_limit_x, _pan_limit_x),
				0.0,
				clampf(cur_cam_pos.z - offset_dir.z * _current_dist, -_pan_limit_z, _pan_limit_z)
			)
		if absf(_current_dist - _target_dist) <= 1e-3:
			_zoom_anchor_active = false
	else:
		_current_focus = _current_focus.lerp(_target_focus, t)
	_sync_camera()
	_step_embedded_system(delta)
	_update_labels()

	if not _zoom_transition_locked and _pending_enter_down and _current_dist <= ENTER_SURFACE_THRESHOLD:
		_pending_enter_down = false
		if _embedded_system and on_zoom_enter_surface.is_valid():
			var probe_xz := _last_zoom_world_xz if _has_last_zoom_world else _current_focus
			var target_planet: Dictionary = _embedded_system.find_closest_planet_to_world_global(probe_xz, true)
			if target_planet.is_empty():
				target_planet = _embedded_system.selected_planet
			if not target_planet.is_empty():
				_embedded_system.select_planet(str(target_planet.get("id", "")))
				on_zoom_enter_surface.call(target_planet)


func _handle_keyboard_pan(delta: float) -> void:
	var move_dir := Vector2.ZERO
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP):
		move_dir.y += 1.0
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN):
		move_dir.y -= 1.0
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT):
		move_dir.x -= 1.0
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT):
		move_dir.x += 1.0
	if move_dir.length_squared() > 0.001:
		_zoom_anchor_active = false
		move_dir = move_dir.normalized()
		var speed := _target_dist * 0.45 * pan_speed_mult * delta
		var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
		var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
		_target_focus += (right * move_dir.x + fwd * move_dir.y) * speed
		_target_focus.x = clampf(_target_focus.x, -_pan_limit_x, _pan_limit_x)
		_target_focus.z = clampf(_target_focus.z, -_pan_limit_z, _pan_limit_z)
	if Input.is_key_pressed(KEY_Q):
		_target_yaw -= 1.2 * delta
	if Input.is_key_pressed(KEY_E):
		_target_yaw += 1.2 * delta


func _animate_stars(delta: float) -> void:
	_anim_time += delta
	for entry in _system_nodes:
		var ph: float = float(entry.get("pulse_phase", 0.0))
		var spd: float = float(entry.get("pulse_speed", 1.2))
		var breath := 1.0 + 0.065 * sin(_anim_time * spd + ph) + 0.025 * sin(_anim_time * spd * 2.1 + ph * 1.4)
		var core_mi: MeshInstance3D = entry.get("core_mi", null)
		var base_core_s: float = float(entry.get("base_core_scale", 1.0))
		if is_instance_valid(core_mi):
			core_mi.scale = Vector3.ONE * (base_core_s * breath)
			core_mi.rotation.y += delta * 0.18
		var bin_mi: MeshInstance3D = entry.get("bin_mi", null)
		if is_instance_valid(bin_mi):
			var base_bin_s: float = float(entry.get("base_bin_scale", 0.6))
			var b_breath := 1.0 + 0.075 * sin(_anim_time * (spd * 1.25) + ph + 1.9)
			bin_mi.scale = Vector3.ONE * (base_bin_s * b_breath)
			var ang := _anim_time * 0.42 + ph
			var sep := 0.34
			if is_instance_valid(core_mi):
				core_mi.position = Vector3(cos(ang) * sep * 0.8, 0.0, sin(ang) * sep * 0.8)
			bin_mi.position = Vector3(-cos(ang) * sep, 0.0, -sin(ang) * sep)
		var flare_mi: MeshInstance3D = entry.get("flare_mi", null)
		if is_instance_valid(flare_mi):
			var base_fl_s: float = float(entry.get("base_flare_scale", 1.0))
			flare_mi.scale = Vector3.ONE * (base_fl_s * (1.0 + 0.11 * sin(_anim_time * spd + ph)))

	# Gentle cosmic animation for interstellar deep-space resources
	for re in _deep_space_resources:
		var rnode: Node3D = re.get("node", null)
		if not is_instance_valid(rnode):
			continue
		var rph: float = float(re.get("phase", 0.0))
		var rspd: float = float(re.get("spin_speed", 0.35))
		var base_pos: Vector3 = re.get("pos", Vector3.ZERO)
		rnode.rotation.y += delta * rspd
		rnode.position.y = base_pos.y + sin(_anim_time * 1.15 + rph) * 0.14
		var halo: MeshInstance3D = re.get("halo_mi", null)
		if is_instance_valid(halo):
			var base_hs: float = float(re.get("halo_scale", 1.0))
			halo.scale = Vector3.ONE * (base_hs * (1.0 + 0.10 * sin(_anim_time * 1.6 + rph)))


func handle_input(event: InputEvent) -> void:
	if not _is_active:
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_zoom_toward_mouse(mb.position, pow(0.72, zoom_speed_mult))
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_zoom_toward_mouse(mb.position, pow(1.38, zoom_speed_mult))
		elif mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				_mouse_down_pos = mb.position
				_mouse_dragged = false
				if mb.shift_pressed:
					_is_panning = true
				else:
					_is_orbiting = true
			else:
				if not _mouse_dragged and not _is_panning:
					var picked_planet := false
					if _embedded_system and _last_reveal_weight > 0.45:
						picked_planet = _embedded_system.pick_embedded(mb.position)
					if not picked_planet:
						_pick_system_at(mb.position)
				_is_orbiting = false
				_is_panning = false
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			_is_orbiting = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_MIDDLE:
			_is_panning = mb.pressed
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if (_is_orbiting or _is_panning) and mm.position.distance_to(_mouse_down_pos) > 5.0:
			_mouse_dragged = true
		if _is_orbiting:
			_zoom_anchor_active = false
			_target_yaw -= mm.relative.x * 0.0045
			_target_pitch = clampf(_target_pitch + mm.relative.y * 0.0042, 0.45, 1.48)
		elif _is_panning:
			_zoom_anchor_active = false
			var pan_scale := _target_dist * 0.0014 * pan_speed_mult
			var right := Vector3(cos(_current_yaw), 0.0, -sin(_current_yaw))
			var fwd := Vector3(-sin(_current_yaw), 0.0, -cos(_current_yaw))
			_target_focus += (-right * mm.relative.x + fwd * mm.relative.y) * pan_scale
			_target_focus.x = clampf(_target_focus.x, -_pan_limit_x, _pan_limit_x)
			_target_focus.z = clampf(_target_focus.z, -_pan_limit_z, _pan_limit_z)


func _zoom_toward_mouse(screen_pos: Vector2, zoom_factor: float) -> void:
	var old_dist := _target_dist
	var min_allowed := COMFORTABLE_MIN_DIST if _zoom_transition_locked else ENTER_SURFACE_TARGET_MIN
	var new_dist := clampf(old_dist * zoom_factor, min_allowed, COMFORTABLE_MAX_DIST)
	if zoom_factor < 1.0:
		if not _zoom_transition_locked and new_dist < COMFORTABLE_MIN_DIST:
			_pending_enter_down = true
	else:
		_pending_enter_down = false
	if absf(new_dist - old_dist) < 0.001:
		return
	_target_dist = new_dist
	if cam == null:
		return
	var origin := cam.project_ray_origin(screen_pos)
	var ray_dir := cam.project_ray_normal(screen_pos)
	if ray_dir.y > -0.01:
		return
	var t_hit := (0.0 - origin.y) / ray_dir.y
	if t_hit <= 0.0:
		return
	var anchor_world := origin + ray_dir * t_hit
	_zoom_anchor_active = true
	_zoom_anchor_world = anchor_world
	_zoom_anchor_ray_dir = ray_dir
	_last_zoom_world_xz = Vector3(anchor_world.x, 0.0, anchor_world.z)
	_has_last_zoom_world = true

	var cos_p := cos(_target_pitch)
	var offset_dir := Vector3(sin(_target_yaw) * cos_p, sin(_target_pitch), cos(_target_yaw) * cos_p)
	var t_new := (0.0 - (_target_focus.y + offset_dir.y * new_dist)) / ray_dir.y
	if t_new > 0.0:
		var new_cam_pos := anchor_world - ray_dir * t_new
		_target_focus = Vector3(
			clampf(new_cam_pos.x - offset_dir.x * new_dist, -_pan_limit_x, _pan_limit_x),
			0.0,
			clampf(new_cam_pos.z - offset_dir.z * new_dist, -_pan_limit_z, _pan_limit_z)
		)


func get_zoom_telemetry() -> Dictionary:
	var min_d := COMFORTABLE_MIN_DIST
	var max_d := COMFORTABLE_MAX_DIST
	var pct := clampf((1.0 - (log(_current_dist) - log(min_d)) / (log(max_d) - log(min_d))) * 100.0, 0.0, 100.0)
	var tier := "Planeten-Orbit" if _current_dist <= 8.0 else ("Sternensystem" if _current_dist <= SYSTEM_HUD_THRESHOLD else ("Spiralarm" if _current_dist <= 65.0 else "Galaxie-Totale"))
	return {
		"dist": _current_dist,
		"target_dist": _target_dist,
		"min_dist": min_d,
		"max_dist": max_d,
		"enter_down_threshold": ENTER_SURFACE_THRESHOLD,
		"pending_enter_down": _pending_enter_down,
		"pct": pct,
		"tier": tier,
	}


func cleanup() -> void:
	_system_nodes.clear()
	_deep_space_resources.clear()
	selected_deep_space_resource = {}
	systems_by_id.clear()
	surface_blueprints_by_body_id.clear()
	if is_instance_valid(world_env):
		if world_env.get_parent() != null:
			world_env.get_parent().remove_child(world_env)
		world_env.free()
	if is_instance_valid(label_layer):
		label_layer.queue_free()
	if is_instance_valid(root):
		root.queue_free()
	world_env = null
	label_layer = null
	root = null
	cam = null


func _build_environment() -> void:
	var sky_mat := ShaderMaterial.new()
	sky_mat.shader = load("res://shaders/space_nebula_sky.gdshader")
	sky_mat.set_shader_parameter("nebula_intensity", 0.62)
	sky_mat.set_shader_parameter("warm_nebula_weight", 0.14)
	sky_mat.set_shader_parameter("star_density", 1.25)

	var sky := Sky.new()
	sky.sky_material = sky_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.14, 0.20, 0.36)
	env.ambient_light_energy = 0.35
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.06
	env.tonemap_white = 6.5
	env.glow_enabled = true
	env.glow_intensity = 0.44
	env.glow_strength = 0.88
	env.glow_bloom = 0.18
	env.glow_hdr_threshold = 0.92

	world_env = WorldEnvironment.new()
	world_env.name = "GalaxySpaceEnvironment"
	world_env.environment = env


func _build_spiral_core() -> void:
	var g_rad := float(galaxy_data.get("galaxyRadius", 48.0))
	var scale_ratio := maxf(1.0, g_rad / 48.0)
	var disc_mesh := PlaneMesh.new()
	disc_mesh.size = Vector2(118.0 * scale_ratio, 92.0 * scale_ratio)

	var disc_mat := ShaderMaterial.new()
	disc_mat.shader = load("res://shaders/galaxy_spiral_core.gdshader")
	disc_mat.set_shader_parameter("spin_speed", 0.014)
	disc_mat.set_shader_parameter("core_intensity", 1.72)

	var disc := MeshInstance3D.new()
	disc.name = "GalacticSpiralCoreDisc"
	disc.mesh = disc_mesh
	disc.material_override = disc_mat
	disc.position = Vector3(0.0, -0.8, 0.0)
	disc.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(disc)


func _build_systems_and_lanes() -> void:
	var systems_raw: Variant = galaxy_data.get("systems", [])
	var sphere_mesh := SphereMesh.new()
	sphere_mesh.radius = 0.34
	sphere_mesh.height = 0.68
	sphere_mesh.radial_segments = 16
	sphere_mesh.rings = 10

	var flare_mesh := QuadMesh.new()
	flare_mesh.size = Vector2(3.6, 3.6)

	if systems_raw is Array:
		for s_var in (systems_raw as Array):
			if not (s_var is Dictionary):
				continue
			var s: Dictionary = s_var
			var sid := str(s.get("id", ""))
			systems_by_id[sid] = s
			var pos := Vector3(
				float(s.get("galaxyX", 0.0)),
				float(s.get("galaxyY", 0.0)),
				float(s.get("galaxyZ", 0.0))
			)
			var spectral := str(s.get("spectralKind", "yellowG"))
			var is_wormhole := (spectral == "wormhole")
			var star_r := float(s.get("starRadius", 1.1))
			var ring_accent := str(s.get("ringAccent", "none"))
			var star_col := _spectral_color(spectral)

			var node := Node3D.new()
			node.name = "Star_%s" % sid
			node.position = pos
			root.add_child(node)

			var pulse_phase := float(abs(sid.hash()) % 628) * 0.01
			var pulse_speed := 0.85 if spectral == "redSupergiant" else (1.75 if spectral == "blueWhiteB" else (1.50 if spectral == "binaryCyanViolet" else 1.18))
			var core_mi: MeshInstance3D = null
			var bin_mi: MeshInstance3D = null
			var base_core_scale := star_r
			var base_bin_scale := star_r * 0.58

			if not is_wormhole:
				var is_bin := bool(s.get("isBinary", false)) or (spectral == "binaryCyanViolet")
				base_core_scale = star_r * (0.72 if is_bin else 1.0)
				var core_mat := ShaderMaterial.new()
				core_mat.shader = load("res://shaders/star_corona_3d.gdshader")
				core_mat.set_shader_parameter("core_color", star_col.lerp(Color.WHITE, 0.55))
				core_mat.set_shader_parameter("plasma_color", star_col)
				core_mat.set_shader_parameter("emission_boost", 1.65)
				core_mat.set_shader_parameter("pulse_phase", pulse_phase)
				core_mi = MeshInstance3D.new()
				core_mi.mesh = sphere_mesh
				core_mi.scale = Vector3.ONE * base_core_scale
				core_mi.position = Vector3(-0.28, 0.0, 0.0) if is_bin else Vector3.ZERO
				core_mi.material_override = core_mat
				core_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				node.add_child(core_mi)
				if is_bin:
					var bin_mat := ShaderMaterial.new()
					bin_mat.shader = load("res://shaders/star_corona_3d.gdshader")
					bin_mat.set_shader_parameter("core_color", Color(0.96, 0.78, 1.0))
					bin_mat.set_shader_parameter("plasma_color", Color(0.86, 0.40, 1.0))
					bin_mat.set_shader_parameter("emission_boost", 1.75)
					bin_mat.set_shader_parameter("pulse_phase", pulse_phase + 1.9)
					bin_mi = MeshInstance3D.new()
					bin_mi.mesh = sphere_mesh
					bin_mi.scale = Vector3.ONE * base_bin_scale
					bin_mi.position = Vector3(0.32, 0.0, 0.14)
					bin_mi.material_override = bin_mat
					bin_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
					node.add_child(bin_mi)

			var fmat := ShaderMaterial.new()
			fmat.shader = load("res://shaders/space_flare_billboard.gdshader")
			fmat.set_shader_parameter("flare_color", star_col)
			fmat.set_shader_parameter("intensity", 2.05 if is_wormhole else 1.55)
			fmat.set_shader_parameter("is_wormhole", is_wormhole)
			fmat.set_shader_parameter("pulse_phase", pulse_phase)
			fmat.set_shader_parameter("pulse_speed", pulse_speed)

			var base_flare_scale := 1.28 if is_wormhole else star_r * 0.92
			var flare_mi := MeshInstance3D.new()
			flare_mi.mesh = flare_mesh
			flare_mi.scale = Vector3.ONE * base_flare_scale
			flare_mi.material_override = fmat
			flare_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			node.add_child(flare_mi)

			# Refined filigree glowing faction/discovery ring around key systems
			var ring_mi: MeshInstance3D = null
			var ring_base_alpha := 0.9
			if ring_accent != "none":
				var rcol := _accent_color(ring_accent)
				ring_base_alpha = rcol.a
				ring_mi = _create_ring_mesh(1.55 if not is_wormhole else 1.75, 0.044, rcol, 56)
				ring_mi.position = Vector3(0.0, -0.04, 0.0)
				node.add_child(ring_mi)

			# Crisp, larger 2D projected label with planet-count pips (••••) cleanly above rings!
			var vbox := VBoxContainer.new()
			vbox.add_theme_constant_override("separation", -2)
			vbox.mouse_filter = Control.MOUSE_FILTER_IGNORE
			label_layer.add_child(vbox)

			var planets_arr: Array = s.get("planets", []) if s.get("planets", []) is Array else []
			var pip_count := mini(planets_arr.size(), 8)
			if pip_count > 0:
				var pips_lbl := Label.new()
				pips_lbl.text = "•".repeat(pip_count)
				pips_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
				pips_lbl.add_theme_font_size_override("font_size", 13)
				pips_lbl.add_theme_color_override("font_color", _label_accent_color(ring_accent, is_wormhole).lerp(Color.WHITE, 0.35))
				pips_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.09, 0.96))
				pips_lbl.add_theme_constant_override("outline_size", 4)
				pips_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
				vbox.add_child(pips_lbl)

			var name_lbl := Label.new()
			name_lbl.text = str(s.get("name", sid)).to_upper()
			name_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			name_lbl.add_theme_font_size_override("font_size", 16 if (sid == "sol" or sid == "kepler") else 15)
			name_lbl.add_theme_color_override("font_color", _label_accent_color(ring_accent, is_wormhole))
			name_lbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.09, 0.98))
			name_lbl.add_theme_constant_override("outline_size", 5)
			name_lbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
			vbox.add_child(name_lbl)

			_system_nodes.append({
				"data": s,
				"pos": pos,
				"control": vbox,
				"core_mi": core_mi,
				"bin_mi": bin_mi,
				"flare_mi": flare_mi,
				"ring_mi": ring_mi,
				"ring_base_alpha": ring_base_alpha,
				"base_core_scale": base_core_scale,
				"base_bin_scale": base_bin_scale,
				"base_flare_scale": base_flare_scale,
				"pulse_phase": pulse_phase,
				"pulse_speed": pulse_speed,
			})

	# Build crisp glowing Star-Lane constellation web (ribbons on galactic plane)
	_build_star_lanes()

	# Build rich 3D interstellar deep-space resources scattered between the stars
	_build_deep_space_resources()

	# Refined filigree selection reticle ring
	_selection_ring = _create_ring_mesh(2.15, 0.056, Color(0.32, 0.98, 0.94, 0.95), 64)
	_selection_ring.name = "GalaxySelectionRing"
	_selection_ring.visible = false
	root.add_child(_selection_ring)


func _build_star_lanes() -> void:
	var lanes_raw: Variant = galaxy_data.get("starLanes", [])
	if not (lanes_raw is Array):
		return

	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	for l_var in (lanes_raw as Array):
		if not (l_var is Dictionary):
			continue
		var lane: Dictionary = l_var
		var a_dict: Dictionary = systems_by_id.get(str(lane.get("fromSystemId", "")), {})
		var b_dict: Dictionary = systems_by_id.get(str(lane.get("toSystemId", "")), {})
		if a_dict.is_empty() or b_dict.is_empty():
			continue

		var p0 := Vector3(float(a_dict.get("galaxyX", 0.0)), float(a_dict.get("galaxyY", 0.0)) - 0.06, float(a_dict.get("galaxyZ", 0.0)))
		var p1 := Vector3(float(b_dict.get("galaxyX", 0.0)), float(b_dict.get("galaxyY", 0.0)) - 0.06, float(b_dict.get("galaxyZ", 0.0)))
		var is_wh := bool(lane.get("isWormholeLink", false))
		var accent := str(lane.get("accentColor", "slate"))
		var col := _lane_color(accent, is_wh)
		var width := 0.034 if is_wh else 0.026

		var dir := (p1 - p0).normalized()
		var side := dir.cross(Vector3.UP).normalized() * width

		if is_wh:
			# Dashed wormhole corridor segments
			var segs := 14
			for si in range(segs):
				if (si % 2) == 1:
					continue
				var q0 := p0.lerp(p1, float(si) / float(segs))
				var q1 := p0.lerp(p1, float(si + 1) / float(segs))
				_append_ribbon_quad(st, q0, q1, side, col)
		else:
			_append_ribbon_quad(st, p0, p1, side, col)

	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED

	var mi := MeshInstance3D.new()
	mi.name = "StarLaneConstellationWeb"
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.visible = star_lanes_enabled
	root.add_child(mi)
	_star_lanes_mesh = mi


func _build_deep_space_resources() -> void:
	_deep_space_resources.clear()
	_deep_space_root = Node3D.new()
	_deep_space_root.name = "InterstellarDeepSpaceResources"
	root.add_child(_deep_space_root)

	var catalog := [
		{
			"kind": "durantiumAsteroids",
			"nameDe": "Durantium-Asteroidenfeld",
			"shortDe": "Durantium",
			"categoryDe": "Strategisches Erz",
			"color": Color(0.95, 0.72, 0.34),
			"strategicYield": 3, "researchYield": 0, "energyYield": 1,
			"descriptionDe": "Dichtes interstellares Asteroidenfeld voller Durantium-Erz für Raumschiff-Panzerungen und Werften.",
		},
		{
			"kind": "promethionNebula",
			"nameDe": "Promethion-Nebel",
			"shortDe": "Promethion",
			"categoryDe": "Kosmische Gaswolke",
			"color": Color(0.26, 0.94, 0.74),
			"strategicYield": 2, "researchYield": 2, "energyYield": 3,
			"descriptionDe": "Leuchtender smaragdfarbener Plasma-Nebel zwischen den Sternen — wertvoll für Medizin und Antriebstechnik.",
		},
		{
			"kind": "antimatterCloud",
			"nameDe": "Antimaterie-Anomalie",
			"shortDe": "Antimaterie",
			"categoryDe": "Hochenergie-Feld",
			"color": Color(0.84, 0.36, 1.0),
			"strategicYield": 1, "researchYield": 2, "energyYield": 4,
			"descriptionDe": "Pulsierende Antimaterie-Konzentration im Tiefraum — liefert gewaltige Energie für Großprojekte.",
		},
		{
			"kind": "eleriumCrystal",
			"nameDe": "Elerium-Kristallhaufen",
			"shortDe": "Elerium",
			"categoryDe": "Quanten-Kristall",
			"color": Color(0.32, 0.88, 1.0),
			"strategicYield": 1, "researchYield": 3, "energyYield": 2,
			"descriptionDe": "Frei schwebende Quanten-Kristalle mit starker Resonanz — begehrt für Sensorik und Forschung.",
		},
		{
			"kind": "precursorRelic",
			"nameDe": "Vorläufer-Relikt",
			"shortDe": "Relikt",
			"categoryDe": "Uraltes Artefakt",
			"color": Color(1.0, 0.84, 0.36),
			"strategicYield": 2, "researchYield": 4, "energyYield": 1,
			"descriptionDe": "Rätselhaftes Relikt einer vergessenen Zivilisation — birgt uraltes Wissen im interstellaren Raum.",
		},
		{
			"kind": "helium3Cloud",
			"nameDe": "Helium-3-Gaswolke",
			"shortDe": "Helium-3",
			"categoryDe": "Fusions-Treibstoff",
			"color": Color(1.0, 0.62, 0.30),
			"strategicYield": 1, "researchYield": 0, "energyYield": 3,
			"descriptionDe": "Warme, goldschimmernde Gaswolke reich an Helium-3 für effiziente Fusionsreaktoren.",
		},
		{
			"kind": "darkMatterRift",
			"nameDe": "Dunkle-Materie-Riss",
			"shortDe": "Dunkle Materie",
			"categoryDe": "Exotische Anomalie",
			"color": Color(0.60, 0.44, 1.0),
			"strategicYield": 0, "researchYield": 3, "energyYield": 3,
			"descriptionDe": "Seltene Gravitations-Verwerfung zwischen den Spiralarmen — erschließt exotische Physik.",
		},
		{
			"kind": "iceCometCluster",
			"nameDe": "Kometen-Eisreservoir",
			"shortDe": "Eiskometen",
			"categoryDe": "Tiefraum-Wasser",
			"color": Color(0.64, 0.94, 1.0),
			"strategicYield": 2, "researchYield": 1, "energyYield": 1,
			"descriptionDe": "Glitzernder Schwarm aus Wassereis-Kometen und gefrorenen Mineralien im interstellaren Korridor.",
		},
	]

	# Shared lightweight meshes for compact VRAM & draw-call budget
	var rock_mesh := SphereMesh.new()
	rock_mesh.radius = 0.24
	rock_mesh.height = 0.36
	rock_mesh.radial_segments = 8
	rock_mesh.rings = 5

	var crystal_mesh := PrismMesh.new()
	crystal_mesh.size = Vector3(0.28, 0.72, 0.28)

	var puff_mesh := SphereMesh.new()
	puff_mesh.radius = 0.48
	puff_mesh.height = 0.78
	puff_mesh.radial_segments = 14
	puff_mesh.rings = 8

	var relic_mesh := BoxMesh.new()
	relic_mesh.size = Vector3(0.42, 0.42, 0.42)

	var core_sphere := SphereMesh.new()
	core_sphere.radius = 0.28
	core_sphere.height = 0.56
	core_sphere.radial_segments = 14
	core_sphere.rings = 8

	var flare_quad := QuadMesh.new()
	flare_quad.size = Vector2(2.1, 2.1)

	# Collect candidate positions between stars (near star-lane midpoints + spiral-arm pockets)
	var rng := RandomNumberGenerator.new()
	rng.seed = 2026129
	var candidates: Array[Vector3] = []

	var lanes_raw: Variant = galaxy_data.get("starLanes", [])
	if lanes_raw is Array:
		for l_var in (lanes_raw as Array):
			if not (l_var is Dictionary):
				continue
			var lane: Dictionary = l_var
			var a_d: Dictionary = systems_by_id.get(str(lane.get("fromSystemId", "")), {})
			var b_d: Dictionary = systems_by_id.get(str(lane.get("toSystemId", "")), {})
			if a_d.is_empty() or b_d.is_empty():
				continue
			var p0 := Vector3(float(a_d.get("galaxyX", 0.0)), 0.0, float(a_d.get("galaxyZ", 0.0)))
			var p1 := Vector3(float(b_d.get("galaxyX", 0.0)), 0.0, float(b_d.get("galaxyZ", 0.0)))
			if p0.distance_to(p1) < 8.5:
				continue
			var mid := p0.lerp(p1, rng.randf_range(0.38, 0.62))
			var dir := (p1 - p0).normalized()
			var perp := Vector3(-dir.z, 0.0, dir.x)
			var offset := perp * rng.randf_range(1.6, 3.0) * (1.0 if rng.randf() > 0.5 else -1.0)
			candidates.append(mid + offset + Vector3(0.0, rng.randf_range(-0.35, 0.45), 0.0))

	# Add off-lane spiral-arm exploration pockets
	var g_rad := float(galaxy_data.get("galaxyRadius", 48.0))
	for _k in range(32):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(11.5, g_rad * 0.86)
		candidates.append(Vector3(cos(ang) * rad, rng.randf_range(-0.35, 0.45), sin(ang) * rad * 0.70))

	var placed_positions: Array[Vector3] = []
	var target_count := mini(22, maxi(14, int(round(float(_star_system_count) * 0.6))))
	var res_idx := 0

	for cand in candidates:
		if placed_positions.size() >= target_count:
			break
		if Vector2(cand.x, cand.z).length() < 12.5:
			continue
		var clear := true
		for sn in _system_nodes:
			var spos: Vector3 = sn["pos"]
			if Vector2(cand.x - spos.x, cand.z - spos.z).length() < 5.6:
				clear = false
				break
		if not clear:
			continue
		for prev in placed_positions:
			if Vector2(cand.x - prev.x, cand.z - prev.z).length() < 6.4:
				clear = false
				break
		if not clear:
			continue

		placed_positions.append(cand)
		var tpl: Dictionary = catalog[res_idx % catalog.size()]
		var kind := str(tpl["kind"])
		var col: Color = tpl["color"]
		var rid := "deep-res-%02d-%s" % [res_idx + 1, kind]
		var res_data := tpl.duplicate(true)
		res_data["id"] = rid
		res_data["isDeepSpaceResource"] = true

		var node := Node3D.new()
		node.name = "DeepSpaceRes_%s" % rid
		node.position = cand
		_deep_space_root.add_child(node)

		var solid_mat := StandardMaterial3D.new()
		solid_mat.albedo_color = col
		solid_mat.emission_enabled = true
		solid_mat.emission = col
		solid_mat.emission_energy_multiplier = 0.75 if kind == "durantiumAsteroids" else 1.45
		solid_mat.roughness = 0.78 if kind == "durantiumAsteroids" else 0.25
		solid_mat.metallic = 0.55 if (kind == "durantiumAsteroids" or kind == "precursorRelic") else 0.15

		match kind:
			"durantiumAsteroids":
				var rock_offsets := [
					Vector3(0.0, 0.04, 0.0), Vector3(0.46, 0.14, 0.22), Vector3(-0.42, -0.08, 0.30),
					Vector3(0.20, -0.10, -0.44), Vector3(-0.34, 0.16, -0.32),
				]
				for ri in range(rock_offsets.size()):
					var rmi := MeshInstance3D.new()
					rmi.mesh = rock_mesh
					rmi.position = rock_offsets[ri]
					rmi.scale = Vector3(rng.randf_range(0.75, 1.35), rng.randf_range(0.65, 1.15), rng.randf_range(0.75, 1.30))
					rmi.rotation = Vector3(rng.randf_range(0.0, TAU), rng.randf_range(0.0, TAU), rng.randf_range(0.0, TAU))
					rmi.material_override = solid_mat
					rmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
					node.add_child(rmi)
			"eleriumCrystal", "iceCometCluster":
				var spire_count := 4 if kind == "eleriumCrystal" else 3
				for ci in range(spire_count):
					var cmi := MeshInstance3D.new()
					cmi.mesh = crystal_mesh
					var cang := float(ci) * (TAU / float(spire_count))
					cmi.position = Vector3(cos(cang) * 0.28, 0.04 * float(ci % 2), sin(cang) * 0.28)
					cmi.rotation = Vector3(0.35 * cos(cang), cang, 0.35 * sin(cang))
					cmi.scale = Vector3.ONE * rng.randf_range(0.78, 1.15)
					cmi.material_override = solid_mat
					cmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
					node.add_child(cmi)
			"promethionNebula", "helium3Cloud":
				var neb_mat := StandardMaterial3D.new()
				neb_mat.albedo_color = Color(col.r, col.g, col.b, 0.34)
				neb_mat.emission_enabled = true
				neb_mat.emission = col
				neb_mat.emission_energy_multiplier = 1.25
				neb_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
				neb_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
				neb_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
				var puff_pts := [Vector3(0.0, 0.0, 0.0), Vector3(0.45, 0.10, 0.22), Vector3(-0.42, -0.06, 0.26), Vector3(0.12, 0.08, -0.42)]
				for pi in range(puff_pts.size()):
					var pmi := MeshInstance3D.new()
					pmi.mesh = puff_mesh
					pmi.position = puff_pts[pi]
					pmi.scale = Vector3(1.25 - float(pi) * 0.14, 0.72, 1.15 - float(pi) * 0.12)
					pmi.material_override = neb_mat
					pmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
					node.add_child(pmi)
			"precursorRelic":
				var mon := MeshInstance3D.new()
				mon.mesh = relic_mesh
				mon.rotation = Vector3(0.62, 0.45, 0.78)
				mon.material_override = solid_mat
				mon.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				node.add_child(mon)
				var r1 := _create_ring_mesh(0.68, 0.036, Color(col.r, col.g, col.b, 0.88), 32)
				r1.rotation = Vector3(0.48, 0.0, 0.22)
				node.add_child(r1)
			_:
				# antimatterCloud / darkMatterRift
				var core := MeshInstance3D.new()
				core.mesh = core_sphere
				if kind == "darkMatterRift":
					var dark_mat := StandardMaterial3D.new()
					dark_mat.albedo_color = Color(0.06, 0.03, 0.14)
					dark_mat.emission_enabled = true
					dark_mat.emission = Color(0.32, 0.14, 0.65)
					dark_mat.emission_energy_multiplier = 0.9
					core.material_override = dark_mat
				else:
					core.material_override = solid_mat
				core.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				node.add_child(core)
				var ring_a := _create_ring_mesh(0.62, 0.034, Color(col.r, col.g, col.b, 0.85), 32)
				ring_a.rotation = Vector3(0.55, 0.0, 0.35)
				node.add_child(ring_a)
				var ring_b := _create_ring_mesh(0.80, 0.026, Color(col.r, col.g, col.b, 0.55), 32)
				ring_b.rotation = Vector3(-0.42, 0.65, -0.25)
				node.add_child(ring_b)

		# Subtle glowing cosmic flare billboard so resources read crisply from Galaxy overview
		var fmat := ShaderMaterial.new()
		fmat.shader = load("res://shaders/space_flare_billboard.gdshader")
		fmat.set_shader_parameter("flare_color", col)
		fmat.set_shader_parameter("intensity", 0.92 if (kind == "promethionNebula" or kind == "helium3Cloud") else 0.72)
		fmat.set_shader_parameter("is_wormhole", false)
		fmat.set_shader_parameter("pulse_phase", float(res_idx) * 0.83)
		fmat.set_shader_parameter("pulse_speed", 1.15)
		var halo_mi := MeshInstance3D.new()
		halo_mi.mesh = flare_quad
		var halo_s := 1.05 if (kind == "promethionNebula" or kind == "helium3Cloud") else 0.78
		halo_mi.scale = Vector3.ONE * halo_s
		halo_mi.material_override = fmat
		halo_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		node.add_child(halo_mi)

		# Compact, color-tinted 2D badge (shown on medium/close galaxy zoom or when selected!)
		var rlbl := Label.new()
		rlbl.text = "◆ " + str(tpl["shortDe"]).to_upper()
		rlbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		rlbl.add_theme_font_size_override("font_size", 11)
		rlbl.add_theme_color_override("font_color", col.lerp(Color.WHITE, 0.30))
		rlbl.add_theme_color_override("font_outline_color", Color(0.02, 0.04, 0.09, 0.95))
		rlbl.add_theme_constant_override("outline_size", 4)
		rlbl.mouse_filter = Control.MOUSE_FILTER_IGNORE
		rlbl.visible = false
		label_layer.add_child(rlbl)

		_deep_space_resources.append({
			"data": res_data,
			"node": node,
			"pos": cand,
			"label": rlbl,
			"halo_mi": halo_mi,
			"halo_scale": halo_s,
			"phase": float(res_idx) * 1.17,
			"spin_speed": rng.randf_range(0.18, 0.45) * (1.0 if (res_idx % 2 == 0) else -1.0),
		})
		res_idx += 1


func _append_ribbon_quad(st: SurfaceTool, p0: Vector3, p1: Vector3, side: Vector3, col: Color) -> void:
	var v0 := p0 - side
	var v1 := p0 + side
	var v2 := p1 + side
	var v3 := p1 - side
	st.set_color(col); st.add_vertex(v0)
	st.set_color(col); st.add_vertex(v1)
	st.set_color(col); st.add_vertex(v2)
	st.set_color(col); st.add_vertex(v0)
	st.set_color(col); st.add_vertex(v2)
	st.set_color(col); st.add_vertex(v3)


func _update_labels() -> void:
	if cam == null or not _is_active:
		return
	var vp_rect := cam.get_viewport().get_visible_rect()
	for entry in _system_nodes:
		var pos: Vector3 = entry["pos"]
		var ctrl: Control = entry["control"]
		# Sit cleanly above the selection & sector rings with zero overlap!
		var world_pos := pos + Vector3(0.0, 2.35, -1.65)
		if cam.is_position_behind(world_pos):
			ctrl.visible = false
			continue
		var screen_pos := cam.unproject_position(world_pos)
		if screen_pos.x < 12 or screen_pos.x > vp_rect.size.x - 12 or screen_pos.y < 54 or screen_pos.y > vp_rect.size.y - 16:
			ctrl.visible = false
			continue
		ctrl.visible = true
		var sz := ctrl.get_minimum_size()
		ctrl.position = Vector2(screen_pos.x - sz.x * 0.5, screen_pos.y - sz.y - 6.0)

	var sel_res_id := str(selected_deep_space_resource.get("id", ""))
	for re in _deep_space_resources:
		var rlbl: Label = re["label"]
		var rid := str((re["data"] as Dictionary).get("id", ""))
		var show_rlbl := (rid == sel_res_id) or (_current_dist < 58.0 and _last_reveal_weight < 0.45)
		if not show_rlbl:
			rlbl.visible = false
			continue
		var rpos: Vector3 = (re["node"] as Node3D).position + Vector3(0.0, 1.05, 0.0)
		if cam.is_position_behind(rpos):
			rlbl.visible = false
			continue
		var rsp := cam.unproject_position(rpos)
		if rsp.x < 12 or rsp.x > vp_rect.size.x - 12 or rsp.y < 54 or rsp.y > vp_rect.size.y - 16:
			rlbl.visible = false
			continue
		rlbl.visible = true
		var rsz := rlbl.get_minimum_size()
		rlbl.position = Vector2(rsp.x - rsz.x * 0.5, rsp.y - rsz.y)


func _pick_system_at(screen_pos: Vector2) -> void:
	if cam == null:
		return
	var best_px := 34.0
	var best_id := ""
	var best_is_resource := false
	for entry in _system_nodes:
		var pos: Vector3 = entry["pos"]
		if cam.is_position_behind(pos):
			continue
		var sp := cam.unproject_position(pos)
		var d := sp.distance_to(screen_pos)
		if d < best_px:
			best_px = d
			best_id = str((entry["data"] as Dictionary).get("id", ""))
			best_is_resource = false

	for re in _deep_space_resources:
		var rpos: Vector3 = (re["node"] as Node3D).position
		if cam.is_position_behind(rpos):
			continue
		var rsp := cam.unproject_position(rpos)
		var rd := rsp.distance_to(screen_pos)
		if rd < best_px:
			best_px = rd
			best_id = str((re["data"] as Dictionary).get("id", ""))
			best_is_resource = true

	if not best_id.is_empty():
		if best_is_resource:
			select_deep_space_resource(best_id)
			return
		var now_ms := Time.get_ticks_msec()
		var is_double := (best_id == _last_click_id and (now_ms - _last_click_time_ms) < 420)
		_last_click_id = best_id
		_last_click_time_ms = now_ms
		select_system(best_id)
		if is_double and _on_system_open_requested.is_valid():
			_on_system_open_requested.call(systems_by_id[best_id])


func _sync_camera() -> void:
	if cam == null:
		return
	var cp := cos(_current_pitch)
	var offset := Vector3(
		sin(_current_yaw) * cp,
		sin(_current_pitch),
		cos(_current_yaw) * cp
	) * _current_dist
	cam.position = _current_focus + offset
	cam.look_at(_current_focus, Vector3.UP)


func _create_ring_mesh(radius: float, half_width: float, color: Color, segments: int) -> MeshInstance3D:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLE_STRIP)
	for i in range(segments + 1):
		var a := (float(i) / float(segments)) * TAU
		var ca := cos(a)
		var sa := sin(a)
		var r_in := maxf(radius - half_width, 0.1)
		var r_out := radius + half_width
		st.add_vertex(Vector3(ca * r_in, 0.0, sa * r_in))
		st.add_vertex(Vector3(ca * r_out, 0.0, sa * r_out))

	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED

	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


func _spectral_color(spectral: String) -> Color:
	match spectral:
		"redSupergiant":    return Color(1.0, 0.22, 0.16)
		"blueWhiteB":       return Color(0.46, 0.78, 1.0)
		"redDwarfM":        return Color(1.0, 0.42, 0.24)
		"orangeK":          return Color(1.0, 0.68, 0.28)
		"binaryCyanViolet": return Color(0.36, 0.90, 1.0)
		"wormhole":         return Color(1.0, 0.56, 0.14)
		_:                  return Color(1.0, 0.90, 0.56)


func _accent_color(accent: String) -> Color:
	match accent:
		"cyan":    return Color(0.18, 0.84, 0.98, 0.72)
		"violet":  return Color(0.76, 0.34, 0.96, 0.70)
		"emerald": return Color(0.22, 0.92, 0.64, 0.72)
		"amber":   return Color(1.00, 0.62, 0.18, 0.78)
		_:         return Color(0.56, 0.68, 0.86, 0.35)


func _label_accent_color(accent: String, is_wormhole: bool) -> Color:
	if is_wormhole:
		return Color(1.0, 0.74, 0.34)
	match accent:
		"cyan":    return Color(0.54, 0.94, 1.0)
		"violet":  return Color(0.88, 0.64, 1.0)
		"emerald": return Color(0.52, 0.98, 0.78)
		"amber":   return Color(1.0, 0.82, 0.48)
		_:         return Color(0.84, 0.90, 0.98)


func _lane_color(accent: String, is_wormhole: bool) -> Color:
	if is_wormhole:
		return Color(1.0, 0.58, 0.18, 0.24)
	match accent:
		"cyan":    return Color(0.26, 0.76, 0.96, 0.22)
		"violet":  return Color(0.68, 0.38, 0.92, 0.21)
		"emerald": return Color(0.26, 0.84, 0.62, 0.21)
		"amber":   return Color(0.94, 0.62, 0.24, 0.20)
		_:         return Color(0.46, 0.62, 0.84, 0.15)
