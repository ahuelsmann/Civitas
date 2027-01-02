extends RefCounted

const BlueprintLoader := preload("res://scripts/layers/BlueprintLoader.gd")
const ProceduralPlanetTerrainScript := preload("res://scripts/layers/ProceduralPlanetTerrainGenerator.gd")

# GPU MultiMeshInstance3D batching of all Living Miniature Worlds (5x5 = 25 or 12x12 = 144 hexes, 0 human structures!):
# - Exact AABB height normalization (_glb_norm_scale) for true 1-Hex = 1-Kleine-Welt scale
# - Dense overlapping forest canopy clouds (Oak, Autumn Birch, Pine Taiga, Cherry-Blossom Spring Groves, Tropical Jungle)
# - Curved terraced vineyard rows, feathered golden wheat fields, vibrant wildflower meadows
# - White Marble Outcrops, Copper/Iron Crags, Gold Ore Hills, Glacial Lake, Coral Lagoons, Palm Oases
# - Living wildlife: soaring alpine birds over mountain peaks, ducks on crystal ponds, hopping meadow bunnies!
# - Full restore_leckerbissen_materials() for zero-leak live F1/F2 style switching!

const WATER_Y := 0.00
const OBSTACLE_CELL_SIZE := 2.0
const NON_BLOCKING_BATCH_KEYS := {
	"wheat_stalk": true,
	"flower_warm": true,
	"flower_pink": true,
	"flower_lavender": true,
	"fern": true,
	"reed": true,
	"lilypad": true,
	"coral_reef": true,
	"res_cotton_bolls": true,
	"res_pearl_oysters": true,
	"res_crabs_cluster": true,
	"res_spice_blossoms": true,
	"flora_giant_fern": true,
	"flora_exotic_orchids": true,
	"heather_tuft": true,
	"edelweiss_alpine": true,
	"res_tea_terraces": true,
	"res_truffle_mounds": true,
}
const NO_SHADOW_BATCH_KEYS := {
	"wheat_stalk": true,
	"flower_warm": true,
	"flower_pink": true,
	"flower_lavender": true,
	"fern": true,
	"reed": true,
	"lilypad": true,
	"vine_trellis": true,
	"boulder_stylized": true,
	"boulder_mossy": true,
	"namaqualand": true,
	"coast_rock": true,
	"gold_crystal": true,
	"gold_outcrop": true,
	"marble_rock": true,
	"copper_rock": true,
	"sunflower_patch": true,
	"coral_reef": true,
	"res_gold_vein": true,
	"res_silver_vein": true,
	"res_copper_vein": true,
	"res_coal_seam": true,
	"res_oil_seep": true,
	"res_diamond_crystal": true,
	"res_cotton_bolls": true,
	"res_pearl_oysters": true,
	"res_crabs_cluster": true,
	"res_amber_resin": true,
	"res_spice_blossoms": true,
	"res_jade_outcrop": true,
	"flora_giant_fern": true,
	"flora_exotic_orchids": true,
	"flora_liana_canopy": true,
	"res_tea_terraces": true,
	"res_coffee_shrubs": true,
	"res_cocoa_pods": true,
	"res_silk_cocoons": true,
	"res_salt_crystals": true,
	"res_obsidian_spires": true,
	"res_truffle_mounds": true,
	"res_ivory_tusks": true,
	"heather_tuft": true,
	"edelweiss_alpine": true,
	"ice_arch": true,
	"oasis_pool": true,
	"iceberg_sculpted": true,
	"boulder_meadow": true,
}

var foliage_materials: Array[ShaderMaterial] = []
var wheat_material: ShaderMaterial

var _loader_ref: BlueprintLoader
var _tex_cache: Dictionary = {}
var _mat_cache: Dictionary = {}
var _glb_parts_cache: Dictionary = {}
var _batches: Dictionary = {}
var _force_disable_anti_clump: bool = false
var _force_enable_anti_clump: bool = false
var _golden_wheat_stalk_indices: Dictionary = {}
var _obstacle_cells: Dictionary = {} # Vector2i -> Array[Vector3(x, z, radius)]
var _spawned_land_animals: Array[Vector3] = [] # Vector3(x, z, radius) for cross-species spawn spacing
var _wildlife_anim_mats: Array[ShaderMaterial] = []
var _last_update_time: float = -1.0

var _bird_mms: Array[Dictionary] = []
var _bird_orbits: Array[Dictionary] = []
var _duck_mms: Array[Dictionary] = []
var _duck_orbits: Array[Dictionary] = []
var _bunny_mms: Array[Dictionary] = []
var _bunny_hops: Array[Dictionary] = []
var _fish_mms: Array[Dictionary] = []
var _fish_orbits: Array[Dictionary] = []
var _tuna_mms: Array[Dictionary] = []
var _tuna_orbits: Array[Dictionary] = []
var _butterfly_mms: Array[Dictionary] = []
var _butterfly_mmi_nodes: Array[MultiMeshInstance3D] = []
var _butterfly_arcs: Array[Dictionary] = []
var _seagull_mms: Array[Dictionary] = []
var _seagull_orbits: Array[Dictionary] = []
var _splash_ring_mm: MultiMesh
var _splash_ring_anchors: Array[Dictionary] = []
var _thermal_ring_mm: MultiMesh
var _thermal_ring_anchors: Array[Dictionary] = []
var _wildlife_groups: Array[Dictionary] = []
var _shadow_chunks: Array[Dictionary] = []
var _shadow_update_accum: float = 0.0


func build(parent: Node3D, loader: BlueprintLoader) -> bool:
	_loader_ref = loader
	_obstacle_cells.clear()
	_spawned_land_animals.clear()
	_wildlife_anim_mats.clear()
	_shadow_chunks.clear()
	_shadow_update_accum = 0.0
	_last_update_time = -1.0
	_build_materials(loader)
	_populate_all_tiles(loader)
	_flush_multimeshes(parent, loader)
	_spawn_living_wildlife(parent, loader)
	return not loader.has_asset_failures()


func restore_leckerbissen_materials(parent: Node3D) -> void:
	var leck_foliage: Shader = load("res://shaders/leckerbissen_foliage.gdshader")
	var leck_wheat: Shader = load("res://shaders/leckerbissen_wheat.gdshader")

	_reset_foliage(_mat_cache.get("oak_leaf"), leck_foliage,
		Color(0.03, 0.16, 0.07), Color(0.11, 0.38, 0.11), Color(0.36, 0.58, 0.14), Color(0.96, 0.84, 0.36))
	_reset_foliage(_mat_cache.get("birch_leaf"), leck_foliage,
		Color(0.42, 0.15, 0.04), Color(0.84, 0.44, 0.07), Color(0.98, 0.78, 0.18), Color(1.00, 0.90, 0.48))
	_reset_foliage(_mat_cache.get("cherry_leaf"), leck_foliage,
		Color(0.58, 0.24, 0.36), Color(0.88, 0.52, 0.64), Color(0.99, 0.86, 0.90), Color(1.00, 0.95, 0.96))
	_reset_foliage(_mat_cache.get("maple_leaf"), leck_foliage,
		Color(0.46, 0.08, 0.08), Color(0.78, 0.16, 0.12), Color(0.96, 0.38, 0.16), Color(1.00, 0.72, 0.36))
	_reset_foliage(_mat_cache.get("pine_leaf"), leck_foliage,
		Color(0.02, 0.11, 0.09), Color(0.06, 0.24, 0.14), Color(0.17, 0.38, 0.18), Color(0.76, 0.86, 0.55))
	_reset_foliage(_mat_cache.get("jungle_leaf"), leck_foliage,
		Color(0.02, 0.18, 0.11), Color(0.07, 0.42, 0.18), Color(0.28, 0.66, 0.24), Color(0.88, 0.94, 0.42))
	_reset_foliage(_mat_cache.get("swamp_leaf"), leck_foliage,
		Color(0.05, 0.15, 0.12), Color(0.14, 0.28, 0.17), Color(0.28, 0.42, 0.22), Color(0.68, 0.80, 0.58))

	_reset_bark(_mat_cache.get("bark_oak"), Color(0.42, 0.28, 0.18))
	_reset_bark(_mat_cache.get("bark_birch"), Color(0.84, 0.80, 0.74))
	_reset_bark(_mat_cache.get("bark_pine"), Color(0.32, 0.22, 0.15))

	if wheat_material:
		wheat_material.shader = leck_wheat
		wheat_material.set_shader_parameter("stalk_base", Color(0.64, 0.44, 0.12))
		wheat_material.set_shader_parameter("ear_gold", Color(0.95, 0.76, 0.22))

	_reset_prop(_mat_cache.get("vine_green"), Color(0.08, 0.28, 0.08), Color(0.26, 0.54, 0.15), 0.72, 0.0, 0.0)
	_reset_prop(_mat_cache.get("vine_burgundy"), Color(0.22, 0.12, 0.16), Color(0.50, 0.12, 0.28), 0.56, 0.0, 0.0)
	_reset_prop(_mat_cache.get("flower_warm"), Color(0.18, 0.46, 0.14), Color(0.98, 0.80, 0.20), 0.62, 0.0, 0.0)
	_reset_prop(_mat_cache.get("flower_pink"), Color(0.16, 0.44, 0.15), Color(0.92, 0.36, 0.66), 0.62, 0.0, 0.0)
	_reset_prop(_mat_cache.get("flower_lavender"), Color(0.22, 0.36, 0.24), Color(0.58, 0.34, 0.92), 0.68, 0.0, 0.0)
	_reset_prop(_mat_cache.get("gold_crystal"), Color(0.86, 0.62, 0.12), Color(1.00, 0.86, 0.28), 0.20, 0.92, 0.35)
	_reset_prop(_mat_cache.get("marble_rock"), Color(0.86, 0.88, 0.91), Color(0.99, 0.99, 0.98), 0.36, 0.0, 0.0)
	_reset_prop(_mat_cache.get("copper_rock"), Color(0.46, 0.24, 0.16), Color(0.76, 0.44, 0.24), 0.52, 0.35, 0.05)
	_reset_prop(_mat_cache.get("ice_spire"), Color(0.56, 0.78, 0.94), Color(0.94, 0.98, 1.00), 0.16, 0.05, 0.08)
	_reset_prop(_mat_cache.get("lilypad"), Color(0.10, 0.38, 0.14), Color(0.32, 0.62, 0.22), 0.55, 0.0, 0.0)
	_reset_prop(_mat_cache.get("reed"), Color(0.18, 0.34, 0.12), Color(0.46, 0.34, 0.16), 0.78, 0.0, 0.0)
	_reset_prop(_mat_cache.get("fern"), Color(0.06, 0.26, 0.10), Color(0.24, 0.54, 0.18), 0.68, 0.0, 0.0)

	# Restore original photogrammetry/GLB boulder materials cleared by Weg C
	var mm_container := parent.get_node_or_null("MiniatureWorldMultiMeshes")
	if mm_container:
		for child in mm_container.get_children():
			if child is MultiMeshInstance3D:
				var mmi := child as MultiMeshInstance3D
				if mmi.name.begins_with("MM_boulder_") or mmi.name.begins_with("MM_namaqualand"):
					mmi.material_override = null


func update(elapsed_time: float, is_day: bool = true) -> void:
	var dt := 0.0
	if _last_update_time >= 0.0:
		dt = clampf(elapsed_time - _last_update_time, 0.0, 0.06)
	_last_update_time = elapsed_time

	if not _bird_mms.is_empty():
		for i in range(_bird_orbits.size()):
			var b: Dictionary = _bird_orbits[i]
			var ang: float = b["phase"] + elapsed_time * b["speed"]
			var rx: float = b["rx"]
			var rz: float = b["rz"]
			var center: Vector3 = b["center"]
			var x := center.x + cos(ang) * rx
			var z := center.z + sin(ang) * rz
			var y := center.y + sin(ang * 2.0 + b["phase"]) * 0.28
			var vx := -sin(ang) * rx
			var vz := cos(ang) * rz
			var xf := Transform3D(Basis.from_euler(Vector3(0.0, atan2(vx, vz), 0.24)).scaled(Vector3.ONE * float(b["scale"])), Vector3(x, y, z))
			for part in _bird_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	if not _duck_mms.is_empty():
		for i in range(_duck_orbits.size()):
			var d: Dictionary = _duck_orbits[i]
			var ang: float = d["phase"] + elapsed_time * d["speed"]
			var r: float = d["radius"]
			var center: Vector3 = d["center"]
			var x := center.x + cos(ang) * r
			var z := center.z + sin(ang * 1.4) * r * 0.72
			var vx := -sin(ang) * r
			var vz := cos(ang * 1.4) * 1.4 * r * 0.72
			var bob := sin(elapsed_time * 2.6 + d["phase"]) * 0.012
			var xf := Transform3D(Basis.from_euler(Vector3(0.0, atan2(vx, vz), 0.0)).scaled(Vector3.ONE * float(d["scale"])), Vector3(x, WATER_Y + 0.025 + bob, z))
			for part in _duck_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	if not _bunny_mms.is_empty():
		for i in range(_bunny_hops.size()):
			var bn: Dictionary = _bunny_hops[i]
			var ph: float = bn["phase"]
			# Alternate smoothly between cute forward hops (activity=1) and sitting up & twitching ears (activity=0)!
			var activity := _eval_behavior_activity(elapsed_time, ph, float(bn.get("walk_dur", 4.5)), float(bn.get("pause_dur", 3.2)))
			_steer_and_resolve_land_agent(bn, _bunny_hops, i, dt * activity, 0.14, true)
			var pos: Vector2 = bn["pos"]
			var hop_phase := elapsed_time * 4.4 + ph * 2.1
			var hop := absf(sin(hop_phase))
			var hop_y := pow(hop, 1.35) * 0.15 * activity
			var sit_pitch := -0.22 * (1.0 - activity)
			var hop_pitch := (-cos(hop_phase) * 0.12 * signf(sin(hop_phase))) * activity + sit_pitch
			var ear_twitch := sin(elapsed_time * 5.8 + ph * 3.1) * 0.08 * (1.0 - activity)
			var ground_y := _loader_ref.terrain_height(pos.x, pos.y) if _loader_ref else float(bn["center"].y)
			var b_yaw := float(bn["heading"]) + ear_twitch
			var b_slope := _sample_animal_slope(pos.x, pos.y, b_yaw, 0.22, 0.18)
			var xf := Transform3D(Basis.from_euler(Vector3(hop_pitch + b_slope.x, b_yaw, b_slope.y)).scaled(Vector3.ONE * float(bn["scale"])), Vector3(pos.x, maxf(ground_y - 0.02, WATER_Y + 0.02) + hop_y, pos.y))
			for part in _bunny_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	if not _fish_mms.is_empty():
		for i in range(_fish_orbits.size()):
			var f: Dictionary = _fish_orbits[i]
			var ph: float = float(f["phase"])
			var ang: float = ph + elapsed_time * float(f["speed"])
			var rad: float = float(f["radius"])
			var center: Vector3 = f["center"]
			var wobble := sin(elapsed_time * 2.1 + ph * 1.7) * 0.14
			var r_cur := rad + wobble
			var x := center.x + cos(ang) * r_cur
			var z := center.z + sin(ang) * r_cur
			var vx := -sin(ang) * r_cur * float(f["speed"])
			var vz := cos(ang) * r_cur * float(f["speed"])
			# Occasional graceful silver-fish parabolic leap arc above waves (staggered across school!)
			var leap_cycle := fposmod(elapsed_time * 0.22 + ph * 0.37, 1.0)
			var leap_h := 0.0
			var leap_pitch := 0.0
			if leap_cycle < 0.16 and bool(f.get("can_leap", false)):
				var lt := leap_cycle / 0.16
				leap_h = sin(lt * PI) * 0.44
				leap_pitch = -cos(lt * PI) * 0.52
			var depth_off: float = float(f.get("depth_off", -0.06))
			var bob := sin(elapsed_time * 2.4 + ph) * 0.022
			var bank := 0.20 if float(f["speed"]) > 0.0 else -0.20
			var xf := Transform3D(Basis.from_euler(Vector3(leap_pitch, atan2(vx, vz), bank)).scaled(Vector3.ONE * float(f["scale"])), Vector3(x, WATER_Y + depth_off + bob + leap_h, z))
			for part in _fish_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	if not _tuna_mms.is_empty():
		for i in range(_tuna_orbits.size()):
			var tn: Dictionary = _tuna_orbits[i]
			var ph: float = float(tn["phase"])
			var ang: float = ph + elapsed_time * float(tn["speed"])
			var rad: float = float(tn["radius"])
			var center: Vector3 = tn["center"]
			var x := center.x + cos(ang) * rad
			var z := center.z + sin(ang) * rad
			var vx := -sin(ang) * rad * float(tn["speed"])
			var vz := cos(ang) * rad * float(tn["speed"])
			var leap_cycle := fposmod(elapsed_time * 0.18 + ph * 0.41, 1.0)
			var leap_h := 0.0
			var leap_pitch := 0.0
			if leap_cycle < 0.15 and bool(tn.get("can_leap", false)):
				var lt := leap_cycle / 0.15
				leap_h = sin(lt * PI) * 0.56
				leap_pitch = -cos(lt * PI) * 0.58
			var depth_off: float = float(tn.get("depth_off", -0.08))
			var bob := sin(elapsed_time * 1.9 + ph) * 0.020
			var bank := 0.18 if float(tn["speed"]) > 0.0 else -0.18
			var xf := Transform3D(Basis.from_euler(Vector3(leap_pitch, atan2(vx, vz), bank)).scaled(Vector3.ONE * float(tn["scale"])), Vector3(x, WATER_Y + depth_off + bob + leap_h, z))
			for part in _tuna_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	# Civitas #126 — 1. Fluttering Meadow Butterflies (Day only, playful figure-8 arcs!)
	for b_mmi in _butterfly_mmi_nodes:
		if is_instance_valid(b_mmi):
			b_mmi.visible = is_day
	if is_day and not _butterfly_mms.is_empty():
		for i in range(_butterfly_arcs.size()):
			var bf: Dictionary = _butterfly_arcs[i]
			var ph: float = bf["phase"]
			var spd: float = bf["speed"]
			var center: Vector3 = bf["center"]
			var rad: float = bf["radius"]
			var t_b := elapsed_time * spd + ph
			var x := center.x + sin(t_b) * rad
			var z := center.z + sin(t_b * 2.0) * rad * 0.55
			var vx := cos(t_b) * rad * spd
			var vz := cos(t_b * 2.0) * rad * 1.10 * spd
			var gy := _loader_ref.terrain_height(x, z) if _loader_ref else center.y
			var y := maxf(gy, WATER_Y) + 0.42 + sin(elapsed_time * 3.4 + ph * 2.1) * 0.20
			var xf := Transform3D(Basis.from_euler(Vector3(sin(t_b * 2.0) * 0.14, atan2(vx, vz), cos(t_b) * 0.22)).scaled(Vector3.ONE * float(bf["scale"])), Vector3(x, y, z))
			for part in _butterfly_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	# Civitas #126 — 2. Wheeling Coastal Seagulls (wide banking thermals over bays & fjords!)
	if not _seagull_mms.is_empty():
		for i in range(_seagull_orbits.size()):
			var sg: Dictionary = _seagull_orbits[i]
			var ph: float = sg["phase"]
			var ang: float = ph + elapsed_time * float(sg["speed"])
			var rx: float = sg["rx"]
			var rz: float = sg["rz"]
			var center: Vector3 = sg["center"]
			var x := center.x + cos(ang) * rx
			var z := center.z + sin(ang) * rz
			var y := center.y + sin(ang * 1.5 + ph) * 0.55
			var vx := -sin(ang) * rx
			var vz := cos(ang) * rz
			var bank := 0.28 if float(sg["speed"]) > 0.0 else -0.28
			var xf := Transform3D(Basis.from_euler(Vector3(cos(ang * 1.5 + ph) * 0.08, atan2(vx, vz), bank)).scaled(Vector3.ONE * float(sg["scale"])), Vector3(x, y, z))
			for part in _seagull_mms:
				(part["mm"] as MultiMesh).set_instance_transform(i, xf * (part["local_xf"] as Transform3D))

	# Civitas #126 — 3. Expanding Leaping Fish & Breaching Whale Splash Rings (1 MultiMesh!)
	if _splash_ring_mm != null:
		for i in range(_splash_ring_anchors.size()):
			var sr: Dictionary = _splash_ring_anchors[i]
			var cycle := fposmod(elapsed_time * float(sr["rate"]) + float(sr["phase"]), 1.0)
			var c: Vector3 = sr["center"]
			var r_orbit: float = sr["orbit_r"]
			var o_ang: float = float(sr["orbit_phase"]) + elapsed_time * float(sr["orbit_spd"])
			var rx := c.x + cos(o_ang) * r_orbit
			var rz := c.z + sin(o_ang) * r_orbit
			var expand := 0.15 + cycle * float(sr["max_r"])
			var pulse_y := sin(cycle * PI) * 0.16
			var s_vis := expand if cycle < 0.65 else 0.001
			_splash_ring_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3(s_vis, maxf(pulse_y, 0.01), s_vis)), Vector3(rx, WATER_Y + 0.025, rz)))

	# Civitas #126 — 4. Shimmering Thermal Spring Bubbles & Geyser Pulse Rings (1 MultiMesh!)
	if _thermal_ring_mm != null:
		for i in range(_thermal_ring_anchors.size()):
			var tr: Dictionary = _thermal_ring_anchors[i]
			var cycle := fposmod(elapsed_time * 0.42 + float(tr["phase"]), 1.0)
			var c: Vector3 = tr["pos"]
			var expand := 0.18 + cycle * float(tr["max_r"])
			var h_s := sin(cycle * PI) * 0.22
			_thermal_ring_mm.set_instance_transform(i, Transform3D(Basis.IDENTITY.scaled(Vector3(expand, maxf(h_s, 0.01), expand)), Vector3(c.x, c.y + 0.04, c.z)))

	# Civitas #119-Polish + Grand Visual Polish — Multi-Part Behavior Cycles (Walk <-> Graze, Dart <-> Hover, Hop <-> Sit)
	# All sculpted .glb assets face strictly +Z and steer smoothly around all registered obstacles & water!
	for grp in _wildlife_groups:
		var mms: Array = grp["mms"]
		var agents: Array = grp["agents"]
		var motion: String = grp["motion"]
		for i in range(agents.size()):
			var ag: Dictionary = agents[i]
			var ph: float = ag["phase"]
			var sc: float = ag["scale"]
			var x := 0.0
			var z := 0.0
			var yaw := 0.0
			var pitch := 0.0
			var roll := 0.0
			var y := 0.0
			var activity := 1.0

			if motion == "whale":
				var center: Vector3 = ag["center"]
				var spd: float = ag["speed"]
				var rx: float = ag["rx"]
				var rz: float = ag["rz"]
				var ang := ph + elapsed_time * spd
				x = center.x + cos(ang) * rx
				z = center.z + sin(ang) * rz
				var vx := -sin(ang) * rx * spd
				var vz := cos(ang) * rz * spd
				yaw = atan2(vx, vz)
				var breach := sin(elapsed_time * 0.55 + ph)
				y = WATER_Y - 0.28 + breach * 0.10
				pitch = -cos(elapsed_time * 0.55 + ph) * 0.09
			elif motion == "dragonfly":
				# Alternate smoothly between quick curved darts over water (activity=1) and hovering in place (activity=0)!
				activity = _eval_behavior_activity(elapsed_time, ph, float(ag.get("walk_dur", 3.4)), float(ag.get("pause_dur", 2.6)))
				var center: Vector3 = ag["center"]
				var spd: float = ag["speed"]
				var rx: float = ag["rx"]
				var rz: float = ag["rz"]
				var orbit_ang: float = float(ag.get("orbit_ang", ph)) + dt * spd * (0.06 + 0.94 * activity)
				ag["orbit_ang"] = orbit_ang
				var dart := sin(elapsed_time * 3.8 + ph * 1.7)
				x = center.x + cos(orbit_ang) * rx + cos(orbit_ang * 2.0) * 0.16
				z = center.z + sin(orbit_ang) * rz + sin(orbit_ang * 2.0) * 0.16
				var vx := -sin(orbit_ang) * rx * spd
				var vz := cos(orbit_ang) * rz * spd
				yaw = atan2(vx, vz)
				var gy := _loader_ref.terrain_height(x, z) if _loader_ref else WATER_Y
				y = maxf(gy, WATER_Y) + 0.58 + dart * (0.16 * activity + 0.045 * (1.0 - activity))
				roll = sin(elapsed_time * 5.2 + ph) * 0.14 * activity
			else:
				activity = _eval_behavior_activity(elapsed_time, ph, float(ag.get("walk_dur", 4.5)), float(ag.get("pause_dur", 6.5)))
				var min_h := -0.06 if motion == "wade" else 0.12
				var check_riv := (motion != "wade")
				_steer_and_resolve_land_agent(ag, agents, i, dt * activity, min_h, check_riv)
				var pos: Vector2 = ag["pos"]
				x = pos.x
				z = pos.y
				yaw = float(ag["heading"])
				var real_spd: float = float(ag.get("actual_speed", 0.0))
				var move_ratio: float = clampf(real_spd / maxf(float(ag.get("move_speed", 0.3)) * 0.65, 0.06), 0.0, 1.0)
				activity *= move_ratio
				var gy := _loader_ref.terrain_height(x, z) if _loader_ref else float(ag["center"].y)
				var a_slope := _sample_animal_slope(x, z, yaw, 0.28, 0.22)

				if motion == "hop":
					var hp := elapsed_time * 3.8 + ph * 2.3
					var h_abs := absf(sin(hp))
					y = maxf(gy - 0.02, WATER_Y + 0.01) + pow(h_abs, 1.4) * 0.10 * activity
					pitch = (-cos(hp) * 0.10 * signf(sin(hp))) * activity + a_slope.x
					roll = a_slope.y
				elif motion == "slither":
					y = maxf(gy - 0.015, WATER_Y + 0.01)
					yaw += sin(elapsed_time * 3.4 + ph) * 0.08 * activity
					pitch = a_slope.x
					roll = a_slope.y
				elif motion == "wade":
					y = maxf(gy - 0.02, WATER_Y - 0.05)
					pitch = a_slope.x * 0.5
					roll = sin(elapsed_time * 1.4 + ph) * 0.02 * activity + a_slope.y * 0.5
				elif motion == "crab_scuttle":
					y = maxf(gy - 0.01, WATER_Y + 0.01)
					yaw += PI * 0.5
					pitch = a_slope.x * 0.6
					roll = sin(elapsed_time * 6.0 + ph) * 0.03 * activity + a_slope.y * 0.6
				else:
					var gait_f: float = ag.get("gait_freq", 4.2)
					var gait_amp: float = minf(float(ag.get("gait_amp", 0.012)), 0.012)
					y = maxf(gy - 0.02, WATER_Y + 0.01) + absf(sin(elapsed_time * gait_f + ph)) * gait_amp * activity
					pitch = a_slope.x
					roll = sin(elapsed_time * gait_f + ph) * 0.012 * activity + a_slope.y

			var xf := Transform3D(Basis.from_euler(Vector3(pitch, yaw, roll)).scaled(Vector3.ONE * sc), Vector3(x, y, z))
			var cdata := Color(ph, float(ag.get("gait_freq", 5.0)), float(ag.get("custom_amp", 1.0)), activity)
			for part in mms:
				var mm: MultiMesh = part["mm"] as MultiMesh
				mm.set_instance_transform(i, xf * (part["local_xf"] as Transform3D))
				if mm.use_custom_data:
					mm.set_instance_custom_data(i, cdata)


func cleanup() -> void:
	_loader_ref = null
	_tex_cache.clear()
	_mat_cache.clear()
	_glb_parts_cache.clear()
	_batches.clear()
	_obstacle_cells.clear()
	_spawned_land_animals.clear()
	_wildlife_anim_mats.clear()
	_last_update_time = -1.0
	foliage_materials.clear()
	_bird_mms.clear()
	_bird_orbits.clear()
	_duck_mms.clear()
	_duck_orbits.clear()
	_bunny_mms.clear()
	_bunny_hops.clear()
	_fish_mms.clear()
	_fish_orbits.clear()
	_tuna_mms.clear()
	_tuna_orbits.clear()
	_butterfly_mms.clear()
	_butterfly_mmi_nodes.clear()
	_butterfly_arcs.clear()
	_seagull_mms.clear()
	_seagull_orbits.clear()
	_splash_ring_mm = null
	_splash_ring_anchors.clear()
	_thermal_ring_mm = null
	_thermal_ring_anchors.clear()
	_wildlife_groups.clear()
	_shadow_chunks.clear()
	_shadow_update_accum = 0.0
	wheat_material = null


func update_chunk_shadows(cam_pos: Vector3, delta: float = 0.0, force: bool = false) -> void:
	if _shadow_chunks.is_empty():
		return
	if not force:
		_shadow_update_accum += delta
		if _shadow_update_accum < 0.25:
			return
		_shadow_update_accum = 0.0
	var close_enough: bool = cam_pos.y < 78.0
	var max_dist_sq: float = 95.0 * 95.0
	for entry in _shadow_chunks:
		var mmi: MultiMeshInstance3D = entry["mmi"]
		if not is_instance_valid(mmi):
			continue
		var center: Vector3 = entry["center"]
		var should_cast: bool = close_enough and (center.distance_squared_to(cam_pos) < max_dist_sq)
		if should_cast != bool(entry["casting"]):
			entry["casting"] = should_cast
			mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if should_cast else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


func _load_tex(res_path: String) -> ImageTexture:
	if res_path.is_empty():
		return null
	if _tex_cache.has(res_path):
		return _tex_cache[res_path]
	var abs_path := ProjectSettings.globalize_path(res_path)
	var img := Image.new()
	if img.load(abs_path) != OK:
		var msg := "[MiniatureWorldPropsLayer] Failed to load required texture: %s" % res_path
		if _loader_ref != null:
			_loader_ref.record_asset_failure(msg)
		else:
			push_error(msg)
		return null
	if img.get_width() > 256:
		img.generate_mipmaps()
	var tex := ImageTexture.create_from_image(img)
	_tex_cache[res_path] = tex
	return tex


func _make_foliage_mat(leaf_tex_path: String, deep: Color, mid: Color, top: Color, rim: Color) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_foliage.gdshader")
	mat.set_shader_parameter("leaf_tex", _load_tex(leaf_tex_path))
	mat.set_shader_parameter("tint_deep", deep)
	mat.set_shader_parameter("tint_mid", mid)
	mat.set_shader_parameter("tint_top", top)
	mat.set_shader_parameter("rim_color", rim)
	foliage_materials.append(mat)
	return mat


func _reset_foliage(mat: Variant, shader: Shader, deep: Color, mid: Color, top: Color, rim: Color) -> void:
	if not (mat is ShaderMaterial):
		return
	var sm := mat as ShaderMaterial
	sm.shader = shader
	sm.set_shader_parameter("tint_deep", deep)
	sm.set_shader_parameter("tint_mid", mid)
	sm.set_shader_parameter("tint_top", top)
	sm.set_shader_parameter("rim_color", rim)


func _make_bark_mat(bark_path: String, tint: Color) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_bark.gdshader")
	mat.set_shader_parameter("bark_tex", _load_tex(bark_path))
	mat.set_shader_parameter("tint_color", tint)
	return mat


func _reset_bark(mat: Variant, tint: Color) -> void:
	if mat is ShaderMaterial:
		(mat as ShaderMaterial).set_shader_parameter("tint_color", tint)


func _make_prop_mat(base_c: Color, top_c: Color, rough: float = 0.62, metal: float = 0.0, emit: float = 0.0, wind: float = 0.0) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/leckerbissen_prop.gdshader")
	mat.set_shader_parameter("base_tint", base_c)
	mat.set_shader_parameter("top_tint", top_c)
	mat.set_shader_parameter("roughness_val", rough)
	mat.set_shader_parameter("metallic_val", metal)
	mat.set_shader_parameter("emission_strength", emit)
	mat.set_shader_parameter("wind_amp", wind)
	return mat


func _reset_prop(mat: Variant, base_c: Color, top_c: Color, rough: float, metal: float, emit: float) -> void:
	if not (mat is ShaderMaterial):
		return
	var sm := mat as ShaderMaterial
	sm.set_shader_parameter("base_tint", base_c)
	sm.set_shader_parameter("top_tint", top_c)
	sm.set_shader_parameter("roughness_val", rough)
	sm.set_shader_parameter("metallic_val", metal)
	sm.set_shader_parameter("emission_strength", emit)


func _build_materials(loader: BlueprintLoader) -> void:
	var tex_tuft := loader.resolve_asset("texture-foliage-painterly-tuft")
	if tex_tuft.is_empty():
		tex_tuft = "res://assets/textures/foliage_painterly_tuft.png"
	var bark_oak := loader.resolve_asset("texture-bark-oak")
	var bark_birch := loader.resolve_asset("texture-bark-birch")

	_mat_cache["oak_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.118, 0.200, 0.125), Color(0.263, 0.400, 0.192), Color(0.490, 0.580, 0.282), Color(0.96, 0.88, 0.58)
	)
	_mat_cache["birch_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.21, 0.24, 0.11), Color(0.46, 0.48, 0.21), Color(0.76, 0.72, 0.34), Color(0.98, 0.90, 0.58)
	)
	_mat_cache["cherry_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.44, 0.30, 0.33), Color(0.74, 0.58, 0.60), Color(0.93, 0.86, 0.84), Color(1.00, 0.94, 0.92)
	)
	_mat_cache["maple_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.16, 0.21, 0.10), Color(0.36, 0.41, 0.17), Color(0.64, 0.58, 0.27), Color(0.96, 0.88, 0.56)
	)
	_mat_cache["pine_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.075, 0.145, 0.125), Color(0.155, 0.255, 0.195), Color(0.285, 0.395, 0.265), Color(0.78, 0.86, 0.66)
	)
	_mat_cache["jungle_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.085, 0.185, 0.115), Color(0.210, 0.365, 0.175), Color(0.440, 0.545, 0.255), Color(0.92, 0.92, 0.56)
	)
	_mat_cache["swamp_leaf"] = _make_foliage_mat(
		tex_tuft,
		Color(0.095, 0.185, 0.155), Color(0.215, 0.335, 0.235), Color(0.395, 0.485, 0.315), Color(0.82, 0.88, 0.70)
	)
	_mat_cache["bark_oak"] = _make_bark_mat(bark_oak, Color(0.42, 0.28, 0.18))
	_mat_cache["bark_birch"] = _make_bark_mat(bark_birch, Color(0.84, 0.80, 0.74))
	_mat_cache["bark_pine"] = _make_bark_mat(bark_oak, Color(0.32, 0.22, 0.15))

	wheat_material = ShaderMaterial.new()
	wheat_material.shader = load("res://shaders/leckerbissen_wheat.gdshader")
	_mat_cache["wheat"] = wheat_material

	_mat_cache["vine_green"] = _make_prop_mat(Color(0.08, 0.28, 0.08), Color(0.26, 0.54, 0.15), 0.72, 0.0, 0.0, 0.015)
	_mat_cache["vine_burgundy"] = _make_prop_mat(Color(0.22, 0.12, 0.16), Color(0.50, 0.12, 0.28), 0.56, 0.0, 0.0, 0.015)
	_mat_cache["flower_warm"] = _make_prop_mat(Color(0.18, 0.46, 0.14), Color(0.98, 0.80, 0.20), 0.62, 0.0, 0.0, 0.02)
	_mat_cache["flower_pink"] = _make_prop_mat(Color(0.16, 0.44, 0.15), Color(0.92, 0.36, 0.66), 0.62, 0.0, 0.0, 0.02)
	_mat_cache["flower_lavender"] = _make_prop_mat(Color(0.22, 0.38, 0.24), Color(0.58, 0.34, 0.92), 0.68, 0.0, 0.0, 0.02)
	_mat_cache["gold_crystal"] = _make_prop_mat(Color(0.86, 0.62, 0.12), Color(1.00, 0.86, 0.28), 0.20, 0.92, 0.35, 0.0)
	_mat_cache["marble_rock"] = _make_prop_mat(Color(0.86, 0.88, 0.91), Color(0.99, 0.99, 0.98), 0.36, 0.0, 0.0, 0.0)
	_mat_cache["copper_rock"] = _make_prop_mat(Color(0.46, 0.24, 0.16), Color(0.76, 0.44, 0.24), 0.52, 0.35, 0.05, 0.0)
	_mat_cache["ice_spire"] = _make_prop_mat(Color(0.56, 0.78, 0.94), Color(0.94, 0.98, 1.00), 0.16, 0.05, 0.08, 0.0)
	_mat_cache["lilypad"] = _make_prop_mat(Color(0.10, 0.38, 0.14), Color(0.32, 0.62, 0.22), 0.55, 0.0, 0.0, 0.01)
	_mat_cache["reed"] = _make_prop_mat(Color(0.18, 0.34, 0.12), Color(0.46, 0.34, 0.16), 0.78, 0.0, 0.0, 0.03)
	_mat_cache["fern"] = _make_prop_mat(Color(0.06, 0.26, 0.10), Color(0.24, 0.54, 0.18), 0.68, 0.0, 0.0, 0.02)

	var geo_shader: Shader = load("res://shaders/wegC_geology.gdshader")
	var geo_alpine := ShaderMaterial.new()
	geo_alpine.shader = geo_shader
	geo_alpine.set_shader_parameter("geology_mode", 0)
	_mat_cache["geology_alpine"] = geo_alpine

	var geo_mesa := ShaderMaterial.new()
	geo_mesa.shader = geo_shader
	geo_mesa.set_shader_parameter("geology_mode", 1)
	_mat_cache["geology_mesa"] = geo_mesa

	var geo_coast := ShaderMaterial.new()
	geo_coast.shader = geo_shader
	geo_coast.set_shader_parameter("geology_mode", 2)
	_mat_cache["geology_coast"] = geo_coast


func _glb_norm_scale(loader: BlueprintLoader, asset_id: String, target_height_m: float) -> float:
	var parts := _extract_glb_parts(loader, asset_id)
	if parts.is_empty():
		return 1.0
	return target_height_m / maxf(float(parts[0]["total_h"]), 0.05)


func _queue_prop(batch_key: String, asset_id: String, xform: Transform3D, mat_map: Dictionary = {}) -> void:
	if not _batches.has(batch_key):
		_batches[batch_key] = {
			"asset_id": asset_id,
			"mat_map": mat_map,
			"transforms": [] as Array[Transform3D],
		}
	_batches[batch_key]["transforms"].append(xform)
	var obs_r := _get_obstacle_radius_for_batch(batch_key, xform)
	if obs_r > 0.01:
		_register_obstacle(xform.origin.x, xform.origin.z, obs_r)


func _get_obstacle_radius_for_batch(batch_key: String, xform: Transform3D) -> float:
	if NON_BLOCKING_BATCH_KEYS.has(batch_key):
		return 0.0
	if batch_key.begins_with("alpine_massif"):
		return 2.65
	if batch_key.begins_with("mesa_cliff"):
		return 2.15
	if batch_key == "volcanic_caldera":
		return 2.25
	if batch_key == "geyser_vent":
		return 0.72
	if batch_key == "coastal_cliff" or batch_key == "chalk_cliff" or batch_key == "basalt_columns":
		return 0.85
	if batch_key.begins_with("boulder") or batch_key == "namaqualand" or batch_key == "marble_rock" or batch_key == "copper_crag" or batch_key == "coast_rock" or batch_key == "glacier_spire" or batch_key == "gold_outcrop" or batch_key == "gold_crystal":
		return 0.48
	if batch_key.begins_with("res_"):
		return 0.46
	if batch_key.begins_with("vine_"):
		return 0.30
	if batch_key == "sunflower_patch":
		return 0.26
	# Trees & dense trunks (oak, birch, cherry, maple, pine, jungle, palm, acacia, bamboo, mangrove, liana)
	var sx := xform.basis.get_scale().x
	return clampf(0.36 + sx * 0.14, 0.34, 0.62)


func _register_obstacle(px: float, pz: float, radius: float) -> void:
	var min_cx := int(floorf((px - radius) / OBSTACLE_CELL_SIZE))
	var max_cx := int(floorf((px + radius) / OBSTACLE_CELL_SIZE))
	var min_cz := int(floorf((pz - radius) / OBSTACLE_CELL_SIZE))
	var max_cz := int(floorf((pz + radius) / OBSTACLE_CELL_SIZE))
	var entry := Vector3(px, pz, radius)
	for cx in range(min_cx, max_cx + 1):
		for cz in range(min_cz, max_cz + 1):
			var key := Vector2i(cx, cz)
			if not _obstacle_cells.has(key):
				_obstacle_cells[key] = [] as Array[Vector3]
			(_obstacle_cells[key] as Array[Vector3]).append(entry)


func _unregister_obstacle(px: float, pz: float, radius: float) -> void:
	if radius <= 0.01:
		return
	var min_cx := int(floorf((px - radius) / OBSTACLE_CELL_SIZE))
	var max_cx := int(floorf((px + radius) / OBSTACLE_CELL_SIZE))
	var min_cz := int(floorf((pz - radius) / OBSTACLE_CELL_SIZE))
	var max_cz := int(floorf((pz + radius) / OBSTACLE_CELL_SIZE))
	var target := Vector3(px, pz, radius)
	for cx in range(min_cx, max_cx + 1):
		for cz in range(min_cz, max_cz + 1):
			var key := Vector2i(cx, cz)
			if not _obstacle_cells.has(key):
				continue
			var cell := _obstacle_cells[key] as Array[Vector3]
			var idx := cell.rfind(target)
			if idx >= 0:
				cell.remove_at(idx)
			if cell.is_empty():
				_obstacle_cells.erase(key)


func _is_point_clear_of_obstacles(px: float, pz: float, animal_r: float) -> bool:
	var cx := int(floorf(px / OBSTACLE_CELL_SIZE))
	var cz := int(floorf(pz / OBSTACLE_CELL_SIZE))
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			var cell: Variant = _obstacle_cells.get(Vector2i(cx + dx, cz + dz), null)
			if cell == null:
				continue
			for obs in (cell as Array[Vector3]):
				var min_d := obs.z + animal_r
				var ox := px - obs.x
				var oz := pz - obs.y
				if ox * ox + oz * oz < min_d * min_d:
					return false
	return true


func _find_clear_land_point(
	loader: BlueprintLoader,
	cx: float,
	cz: float,
	max_r: float,
	animal_r: float,
	rng: RandomNumberGenerator,
	min_h: float = 0.14,
	check_river: bool = true
) -> Vector3:
	for attempt in range(22):
		var rad := 0.0 if attempt == 0 else rng.randf_range(0.32, max_r)
		var ang := rng.randf_range(0.0, TAU)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if check_river and loader.distance_to_river(px, pz) < 1.48:
			continue
		var py := loader.terrain_height(px, pz)
		if py < min_h or py > 2.35:
			continue
		if not _is_point_clear_of_obstacles(px, pz, animal_r + 0.10):
			continue
		var clear_animals := true
		for other in _spawned_land_animals:
			var min_sep := animal_r + other.z + 5.20
			var dx := px - other.x
			var dz := pz - other.y
			if dx * dx + dz * dz < min_sep * min_sep:
				clear_animals = false
				break
		if clear_animals:
			_spawned_land_animals.append(Vector3(px, pz, animal_r))
			return Vector3(px, py, pz)
	return Vector3(NAN, NAN, NAN)


func _pick_next_land_target(ag: Dictionary, min_h: float, check_river: bool) -> Vector2:
	var home: Vector2 = ag["home"]
	var pos: Vector2 = ag["pos"]
	var patrol_r: float = maxf(float(ag["patrol_r"]) * 1.85, 2.2)
	var animal_r: float = ag["animal_r"]
	var base_ang := float(ag.get("waypoint_seed", 0.0)) + 2.399963
	ag["waypoint_seed"] = base_ang
	for k in range(12):
		var ang := base_ang + float(k) * 0.523598
		var r := patrol_r * (0.55 + 0.45 * float((k * 7) % 5) / 4.0)
		var cand := home + Vector2(cos(ang) * r, sin(ang) * r)
		if cand.distance_to(pos) < 1.35:
			continue
		if _loader_ref != null:
			if check_river and _loader_ref.distance_to_river(cand.x, cand.y) < 0.86:
				continue
			var h := _loader_ref.terrain_height(cand.x, cand.y)
			if h < min_h or h > 2.35:
				continue
		if _is_point_clear_of_obstacles(cand.x, cand.y, animal_r + 0.10):
			return cand
	return home


func _steer_and_resolve_land_agent(ag: Dictionary, peers: Array, self_idx: int, dt: float, min_h: float, check_river: bool) -> void:
	var pos: Vector2 = ag["pos"]
	var heading: float = ag["heading"]
	var target: Vector2 = ag["target"]
	var animal_r: float = ag["animal_r"]
	var move_speed: float = ag["move_speed"]

	if dt <= 0.0001:
		return

	if pos.distance_to(target) < 0.34:
		target = _pick_next_land_target(ag, min_h, check_river)
		ag["target"] = target

	var desired := (target - pos)
	if desired.length_squared() > 1e-5:
		desired = desired.normalized()
	else:
		desired = Vector2(sin(heading), cos(heading))

	var steer := desired * 1.35

	# 1. Smoothly steer around all nearby solid obstacles in 2D spatial grid
	var cx := int(floorf(pos.x / OBSTACLE_CELL_SIZE))
	var cz := int(floorf(pos.y / OBSTACLE_CELL_SIZE))
	var ahead := pos + Vector2(sin(heading), cos(heading)) * 0.45
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			var cell: Variant = _obstacle_cells.get(Vector2i(cx + dx, cz + dz), null)
			if cell == null:
				continue
			for obs in (cell as Array[Vector3]):
				var oc := Vector2(obs.x, obs.y)
				var safe_d := obs.z + animal_r + 0.28
				var diff := pos - oc
				var d := diff.length()
				if d < safe_d and d > 1e-4:
					var push := diff / d
					var strength := (1.0 - d / safe_d) * 3.8
					# Tangential + radial smooth slide around trunk/boulder
					var tang := Vector2(-push.y, push.x)
					if tang.dot(desired) < 0.0:
						tang = -tang
					steer += (push * 1.2 + tang * 0.85) * strength
				else:
					var adiff := ahead - oc
					var ad := adiff.length()
					if ad < safe_d and ad > 1e-4:
						var apush := adiff / ad
						steer += apush * (1.0 - ad / safe_d) * 2.0

	# 2. Avoid stepping into water or steep cliffs
	if _loader_ref != null:
		var ahead_h := _loader_ref.terrain_height(ahead.x, ahead.y)
		var near_river := check_river and _loader_ref.distance_to_river(ahead.x, ahead.y) < 0.82
		if ahead_h < min_h or ahead_h > 2.40 or near_river:
			var to_home := (ag["home"] as Vector2) - pos
			if to_home.length_squared() > 1e-4:
				steer += to_home.normalized() * 4.5
			ag["target"] = _pick_next_land_target(ag, min_h, check_river)

	# 3. Gentle separation from peer animals in the same species group (calm, roomy spacing!)
	for j in range(peers.size()):
		if j == self_idx:
			continue
		var other: Dictionary = peers[j]
		var opos: Vector2 = other["pos"]
		var sep_d := animal_r + float(other["animal_r"]) + 0.65
		var diff := pos - opos
		var d2 := diff.length_squared()
		if d2 < sep_d * sep_d and d2 > 1e-5:
			var d := sqrt(d2)
			steer += (diff / d) * (1.0 - d / sep_d) * 2.4

	if steer.length_squared() > 1e-5:
		var desired_heading := atan2(steer.x, steer.y)
		# Strict gentle turn-rate clamp so animals NEVER spin rapidly in place!
		var angle_diff := wrapf(desired_heading - heading, -PI, PI)
		var max_turn := 1.45 * dt
		heading = wrapf(heading + clampf(angle_diff, -max_turn, max_turn), -PI, PI)

	var prev_pos := pos
	# Natural ground-matched walking speed (1.15x) so stride length matches real ground travel!
	var align_factor := clampf(cos(wrapf(atan2(steer.x, steer.y) - heading, -PI, PI)), 0.0, 1.0)
	var next_pos := pos + Vector2(sin(heading), cos(heading)) * (move_speed * 1.15 * align_factor) * dt

	# 4. Hard post-step collision projection (mathematically guarantees ZERO clipping into trunks/rocks!)
	var ncx := int(floorf(next_pos.x / OBSTACLE_CELL_SIZE))
	var ncz := int(floorf(next_pos.y / OBSTACLE_CELL_SIZE))
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			var cell: Variant = _obstacle_cells.get(Vector2i(ncx + dx, ncz + dz), null)
			if cell == null:
				continue
			for obs in (cell as Array[Vector3]):
				var oc := Vector2(obs.x, obs.y)
				var min_d := obs.z + animal_r + 0.04
				var diff := next_pos - oc
				var d2 := diff.length_squared()
				if d2 < min_d * min_d:
					if d2 > 1e-6:
						next_pos = oc + (diff / sqrt(d2)) * min_d
					else:
						next_pos = prev_pos

	# 5. Hard water boundary guard (mathematically guarantees ZERO land animals stepping into water!)
	if _loader_ref != null:
		var nh := _loader_ref.terrain_height(next_pos.x, next_pos.y)
		var in_riv := check_river and _loader_ref.distance_to_river(next_pos.x, next_pos.y) < 0.76
		if nh < min_h or in_riv:
			next_pos = prev_pos
			heading = atan2((ag["home"] as Vector2).x - pos.x, (ag["home"] as Vector2).y - pos.y)

	ag["pos"] = next_pos
	ag["heading"] = heading
	ag["actual_speed"] = next_pos.distance_to(prev_pos) / maxf(dt, 0.001)


func _validate_deep_water_circle(
	loader: BlueprintLoader,
	cx: float,
	cz: float,
	radius: float,
	max_terrain_h: float,
	min_offshore_sdf: float
) -> bool:
	if loader.terrain_height(cx, cz) >= max_terrain_h:
		return false
	if loader.coast_sdf_offshore(cx, cz) < min_offshore_sdf:
		return false
	for k in range(8):
		var a := (float(k) / 8.0) * TAU
		var sx := cx + cos(a) * radius
		var sz := cz + sin(a) * radius
		if loader.terrain_height(sx, sz) >= max_terrain_h:
			return false
		if loader.coast_sdf_offshore(sx, sz) < min_offshore_sdf:
			return false
	return true


func _resolve_strict_water_orbit(
	loader: BlueprintLoader,
	cx: float,
	cz: float,
	radius: float,
	max_terrain_h: float,
	min_offshore_sdf: float
) -> Dictionary:
	# 1. Check original circle directly
	if _validate_deep_water_circle(loader, cx, cz, radius, max_terrain_h, min_offshore_sdf):
		return {"cx": cx, "cz": cz, "radius": radius}

	# 2. Nudge center offshore into deeper open water (try 8 compass directions at increasing distances)
	var best_cx := cx
	var best_cz := cz
	var best_r := radius
	var best_score := -9999.0
	var radii_to_try: Array[float] = [radius, maxf(radius * 0.70, 0.40), maxf(radius * 0.48, 0.34)]
	var nudge_dists: Array[float] = [0.7, 1.4, 2.2, 3.0, 3.8]
	for try_r in radii_to_try:
		if _validate_deep_water_circle(loader, cx, cz, try_r, max_terrain_h, min_offshore_sdf):
			return {"cx": cx, "cz": cz, "radius": try_r}
		for dist in nudge_dists:
			for dir_i in range(8):
				var a := (float(dir_i) / 8.0) * TAU
				var nx := cx + cos(a) * dist
				var nz := cz + sin(a) * dist
				if nx < loader.min_x + 2.5 or nx > loader.max_x - 2.5 or nz < loader.min_z + 2.5 or nz > loader.max_z - 2.5:
					continue
				if _validate_deep_water_circle(loader, nx, nz, try_r, max_terrain_h, min_offshore_sdf):
					var score := loader.coast_sdf_offshore(nx, nz) - dist * 0.25
					if score > best_score:
						best_score = score
						best_cx = nx
						best_cz = nz
						best_r = try_r
		if best_score > -9000.0:
			return {"cx": best_cx, "cz": best_cz, "radius": best_r}

	# No valid deep-water pocket exists -> skip spawning (ZERO fish/whales on land!)
	return {}


func _slope_sink(loader: BlueprintLoader, px: float, pz: float, radius: float) -> float:
	var h0 := loader.terrain_height(px, pz)
	var drop := 0.0
	drop = maxf(drop, h0 - loader.terrain_height(px + radius, pz))
	drop = maxf(drop, h0 - loader.terrain_height(px - radius, pz))
	drop = maxf(drop, h0 - loader.terrain_height(px, pz + radius))
	drop = maxf(drop, h0 - loader.terrain_height(px, pz - radius))
	return clampf(drop * 0.65, 0.0, 0.35)


func _sample_animal_slope(x: float, z: float, yaw: float, half_len: float = 0.28, half_wid: float = 0.22) -> Vector2:
	if _loader_ref == null:
		return Vector2.ZERO
	var fx := sin(yaw) * half_len
	var fz := cos(yaw) * half_len
	var rx := cos(yaw) * half_wid
	var rz := -sin(yaw) * half_wid
	var h_fwd := _loader_ref.terrain_height(x + fx, z + fz)
	var h_back := _loader_ref.terrain_height(x - fx, z - fz)
	var h_r := _loader_ref.terrain_height(x + rx, z + rz)
	var h_l := _loader_ref.terrain_height(x - rx, z - rz)
	var slope_pitch := clampf(-atan2(h_fwd - h_back, half_len * 2.0) * 0.72, -0.32, 0.32)
	var slope_roll := clampf(atan2(h_r - h_l, half_wid * 2.0) * 0.55, -0.24, 0.24)
	return Vector2(slope_pitch, slope_roll)


func _make_xform(pos: Vector3, yaw: float, scale_v: Vector3, tilt_x: float = 0.0, tilt_z: float = 0.0) -> Transform3D:
	var b := Basis.from_euler(Vector3(tilt_x, yaw, tilt_z)).scaled(scale_v)
	return Transform3D(b, pos)


func _clamp_props_to_local_patch(loader: BlueprintLoader) -> void:
	# Deterministic post-scatter height/water clamp across all active local detail patches (draws ZERO RNG -> 0% drift outside patches!).
	var patches: Array[Dictionary] = loader.get_local_detail_patches()
	if patches.is_empty():
		return
	for patch in patches:
		var pmin_x: float = float(patch["min_x"])
		var pmax_x: float = float(patch["max_x"])
		var pmin_z: float = float(patch["min_z"])
		var pmax_z: float = float(patch["max_z"])
		for k in _batches.keys():
			if k.begins_with("alpine_massif") or k.begins_with("coral_") or k.begins_with("sea_ice") or k.begins_with("iceberg") or k == "res_pearl_oysters" or k == "res_coral_fish":
				continue
			var xforms: Array = _batches[k]["transforms"]
			var kept: Array[Transform3D] = []
			var modified := false
			for xf in xforms:
				var t := xf as Transform3D
				var px := t.origin.x
				var pz := t.origin.z
				if px >= pmin_x and px <= pmax_x and pz >= pmin_z and pz <= pmax_z:
					var old_h := loader.terrain_height_coarse(px, pz)
					var new_h := loader.terrain_height(px, pz)
					if new_h < 0.08:
						var obs_r := _get_obstacle_radius_for_batch(k, t)
						if obs_r > 0.01:
							_unregister_obstacle(px, pz, obs_r)
						modified = true
						continue
					if absf(new_h - old_h) > 1e-5:
						t.origin.y += (new_h - old_h)
						modified = true
				kept.append(t)
			if modified:
				xforms.clear()
				for kt in kept:
					xforms.append(kt)

		# Sync tile metadata ONLY inside this local patch where height actually changed (regular -0.04 ocean threshold & maxf(h, 0.0)!)
		var b_map: Dictionary = loader.BIOME_LABELS if "BIOME_LABELS" in loader else {}
		for tile in loader.tiles:
			var tcx := float(tile.get("cx", 0.0))
			var tcz := float(tile.get("cz", 0.0))
			if tcx < pmin_x or tcx > pmax_x or tcz < pmin_z or tcz > pmax_z:
				continue
			var old_h := loader.terrain_height_coarse(tcx, tcz)
			var new_h := loader.terrain_height(tcx, tcz)
			if absf(new_h - old_h) <= 0.005:
				continue
			tile["height_offset"] = maxf(new_h, 0.0)
			var old_ocean := old_h < -0.04
			var new_ocean := new_h < -0.04
			if old_ocean == new_ocean:
				continue
			if new_ocean:
				tile["biome"] = "ocean"
				tile["elevation"] = "l0Ocean"
				tile["is_forest"] = false
				tile["resource"] = "none"
				tile["res_de"] = "Keine"
				tile["res_en"] = "None"
				var lbl: Array = b_map.get("ocean", ["Ozean", "Ocean"])
				tile["name_de"] = str(lbl[0])
				tile["name_en"] = str(lbl[1])
			else:
				tile["biome"] = "wildflowerMeadow"
				tile["elevation"] = "l1Lowland"
				tile["is_forest"] = false
				tile["resource"] = "none"
				tile["res_de"] = "Keine"
				tile["res_en"] = "None"
				var lbl2: Array = b_map.get("wildflowerMeadow", ["Blumenwiese", "Wildflower Meadow"])
				tile["name_de"] = str(lbl2[0])
				tile["name_en"] = str(lbl2[1])


func _should_strip_golden_wheat_stalks(loader: BlueprintLoader) -> bool:
	if not ProceduralPlanetTerrainScript.is_real_world_earth_loader(loader):
		return false
	var mode: String = ProceduralPlanetTerrainScript.get_painted_wheat_mode()
	return mode == "on" or mode == "stalks-off"


func _strip_golden_wheat_stalks_post_scatter(loader: BlueprintLoader) -> void:
	# Civitas #129 A1 standalone post-scatter filter: strips ONLY goldenWheat-origin wheat_stalk instances!
	# Preserves savanna grass (_populate_acacia_savanna), custom archetypes & res_wheat_sheaf 100% bit-identically.
	if not _should_strip_golden_wheat_stalks(loader):
		return
	if _golden_wheat_stalk_indices.is_empty() or not _batches.has("wheat_stalk"):
		return
	var xforms: Array = _batches["wheat_stalk"].get("transforms", [])
	var kept: Array[Transform3D] = []
	for i in range(xforms.size()):
		var t := xforms[i] as Transform3D
		if _golden_wheat_stalk_indices.has(i):
			var obs_r := _get_obstacle_radius_for_batch("wheat_stalk", t)
			if obs_r > 0.01:
				_unregister_obstacle(t.origin.x, t.origin.z, obs_r)
		else:
			kept.append(t)
	if kept.is_empty():
		_batches.erase("wheat_stalk")
	else:
		xforms.clear()
		for kt in kept:
			xforms.append(kt)


func _snapshot_batch_counts() -> Dictionary:
	var snap: Dictionary = {}
	for k in _batches.keys():
		snap[k] = (_batches[k]["transforms"] as Array).size()
	return snap


func _thin_recent_tile_batches(snap: Dictionary, keep_every_n: int, max_keep_per_batch: int) -> void:
	# Deterministic post-generation thinning (draws ZERO RNG values -> 0% drift on subsequent tiles!).
	# Keeps a small recognizable signature cluster (e.g. 2-3 grapevines, lavender bushes, or sunflowers).
	for k in _batches.keys():
		var xforms: Array = _batches[k]["transforms"]
		var prev_n: int = int(snap.get(k, 0))
		var added: int = xforms.size() - prev_n
		if added <= 2:
			continue
		var kept: Array[Transform3D] = []
		for i in range(added):
			var xf: Transform3D = xforms[prev_n + i]
			if (i % maxi(keep_every_n, 1)) == 0 and kept.size() < max_keep_per_batch:
				kept.append(xf)
			else:
				var obs_r := _get_obstacle_radius_for_batch(k, xf)
				if obs_r > 0.01:
					_unregister_obstacle(xf.origin.x, xf.origin.z, obs_r)
		xforms.resize(prev_n)
		for xf in kept:
			xforms.append(xf)


func _populate_all_tiles(loader: BlueprintLoader) -> void:
	_golden_wheat_stalk_indices.clear()
	var rng := RandomNumberGenerator.new()
	rng.seed = loader.seed_value + 11502
	if loader.is_mars():
		for tile in loader.tiles:
			_populate_mars_tile(rng, loader, tile)
			_populate_tile_resource(rng, loader, tile, false)
		return
	if loader.is_moon():
		for tile in loader.tiles:
			_populate_moon_tile(rng, loader, tile)
			_populate_tile_resource(rng, loader, tile, false)
		return
	# Bypass local detail patch during scatter so RNG consumption & transforms outside patch stay 100% bit-identical!
	var had_local_patch := loader.has_local_detail_patches()
	if had_local_patch:
		loader._bypass_local_patch = true
	var is_mega := loader.tiles.size() >= 10000
	var is_32 := loader.width >= 28
	var is_24 := loader.width >= 20
	var is_large := loader.width >= 10
	var tree_count := 10 if is_mega else (9 if is_32 else (15 if is_24 else (24 if is_large else 30)))
	var wheat_count := 20 if is_mega else (46 if is_32 else (78 if is_24 else (165 if is_large else 340)))
	var is_40 := loader.width >= 36
	var flower_count := 5 if is_40 else (6 if is_32 else (10 if is_24 else (24 if is_large else 48)))

	for tile in loader.tiles:
		var biome: String = tile["biome"]
		if biome == "ocean":
			# Humankind-style floating Arctic Sea-Ice Floes & Icebergs along far-northern polar waters!
			var r_ice: int = int(tile["r"])
			var q_ice: int = int(tile["q"])
			if is_mega and r_ice >= 2 and r_ice <= 10 and ((q_ice * 7 + r_ice * 13) % 11 == 0):
				var ix := float(tile["cx"])
				var iz := float(tile["cz"])
				var s_berg := _glb_norm_scale(loader, "biome-iceberg-sculpted", 1.0)
				var s_ice := _glb_norm_scale(loader, "biome-glacier-spire", 1.0)
				if rng.randf() < 0.45:
					# Wave A: Sculpted floating Arctic Iceberg with submerged turquoise shelf
					var sc_b := rng.randf_range(0.95, 1.65) * s_berg
					_queue_prop("iceberg_sculpted", "biome-iceberg-sculpted", _make_xform(Vector3(ix, WATER_Y - 0.16, iz), rng.randf_range(0.0, TAU), Vector3(sc_b * 1.15, sc_b * 0.90, sc_b * 1.15)))
				else:
					# Wide flat drifting sea-ice floe cluster
					for _fl in range(3):
						var fx := ix + rng.randf_range(-1.8, 1.8)
						var fz := iz + rng.randf_range(-1.8, 1.8)
						var sc_f := rng.randf_range(0.55, 1.05) * s_ice
						_queue_prop("glacier_spire", "biome-glacier-spire", _make_xform(Vector3(fx, WATER_Y - 0.08, fz), rng.randf_range(0.0, TAU), Vector3(sc_f * 1.65, sc_f * 0.12, sc_f * 1.45)))
			# Ensure marine surface resources placed on ocean tiles (e.g. Pearls, CoralFish) are ALWAYS populated!
			_populate_tile_resource(rng, loader, tile, false)
			continue
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])
		var q := int(tile["q"])
		var r := int(tile["r"])
		var prop_rules: Array = tile.get("prop_rules", [])
		if bool(tile.get("is_custom_archetype", false)) and not prop_rules.is_empty():
			_populate_archetype_prop_rules(rng, loader, cx, cz, prop_rules, is_32, is_24)
			# Custom archetypes bypass standard biome builders, so never suppress resource visuals by biome name!
			_populate_tile_resource(rng, loader, tile, true)
			continue

		var tile_has_res: bool = str(tile.get("resource", "none")) != "none"
		var res_clear_r: float = 1.68 if tile_has_res else 0.0
		var eff_tree_count: int = maxi(4, tree_count / 2) if tile_has_res else tree_count
		var apply_thin: bool = (not _force_disable_anti_clump) and (_force_enable_anti_clump or (is_mega and (not tile_has_res) and (((q * 7 + r * 13) & 3) != 0)))
		var thin_snap: Dictionary = {}
		var should_thin_this: bool = apply_thin and (biome == "lavenderMeadow" or biome == "wineHills" or biome == "sunflowerMeadow")
		if should_thin_this:
			thin_snap = _snapshot_batch_counts()

		match biome:
			"oakForest":
				_populate_overlapping_forest(rng, loader, cx, cz, "oak", eff_tree_count, 1.24 if is_mega else 0.96, 2.05 if is_mega else 1.62, true, res_clear_r)
			"birchForest":
				_populate_overlapping_forest(rng, loader, cx, cz, "birch", eff_tree_count, 1.20 if is_mega else 0.94, 1.95 if is_mega else 1.54, true, res_clear_r)
			"cherryBlossomGrove":
				_populate_cherry_blossom_grove(rng, loader, cx, cz, eff_tree_count, res_clear_r)
			"crimsonMapleGrove":
				_populate_crimson_maple_grove(rng, loader, cx, cz, eff_tree_count, res_clear_r)
			"lavenderMeadow":
				_populate_lavender_meadow(rng, loader, cx, cz, flower_count)
			"pineTaiga":
				if (not is_large) and q == 3 and r == 0:
					_populate_alpine_pine_foothills(rng, loader, cx, cz)
				else:
					_populate_overlapping_forest(rng, loader, cx, cz, "pine", eff_tree_count, 1.28 if is_mega else 1.02, 2.12 if is_mega else 1.68, false, res_clear_r)
			"tropicalJungle":
				_populate_tropical_jungle(rng, loader, cx, cz, maxi(3, eff_tree_count - 1), res_clear_r)
			"wineHills":
				_populate_curved_vineyard_terraces(rng, loader, cx, cz)
			"goldenWheat":
				_populate_feathered_wheat(rng, loader, cx, cz, wheat_count)
			"wildflowerMeadow":
				var wf_res := str(tile.get("resource", "none"))
				if wf_res == "wine" or wf_res == "wildWine":
					_populate_curved_vineyard_terraces(rng, loader, cx, cz)
				else:
					_populate_feathered_meadow(rng, loader, cx, cz, flower_count)
			"goldHill":
				_populate_gold_hill(rng, loader, cx, cz)
			"marbleOutcrop":
				_populate_marble_outcrop(rng, loader, cx, cz)
			"copperCrag":
				_populate_copper_crag(rng, loader, cx, cz)
			"rockyMesa":
				_populate_rocky_mesa(rng, loader, cx, cz)
			"snowGlacier":
				_populate_snow_glacier(rng, loader, cx, cz)
			"glacialLake":
				_populate_glacial_lake(rng, loader, cx, cz)
			"alpineMountain":
				_populate_alpine_mountain_accents(rng, loader, cx, cz)
			"crystalPond":
				_populate_crystal_pond(rng, loader, cx, cz)
			"mistySwamp":
				_populate_misty_swamp(rng, loader, cx, cz)
			"desertDunes":
				_populate_desert_dunes(rng, loader, cx, cz)
			"desertOasis":
				_populate_desert_oasis(rng, loader, cx, cz)
			"coralLagoon":
				_populate_coral_lagoon(rng, loader, cx, cz)
			"coastalCove":
				_populate_coastal_cove(rng, loader, cx, cz)
			"acaciaSavanna":
				_populate_acacia_savanna(rng, loader, cx, cz)
			"cottonPlains":
				_populate_cotton_plains(rng, loader, cx, cz)
			"bambooGrove":
				_populate_bamboo_grove(rng, loader, cx, cz)
			"sunflowerMeadow":
				_populate_sunflower_meadow(rng, loader, cx, cz)
			"geyserBasin":
				_populate_geyser_basin(rng, loader, cx, cz)
			"basaltCliffs":
				_populate_basalt_cliffs(rng, loader, cx, cz)
			"coralReefAtoll":
				_populate_coral_reef_atoll(rng, loader, cx, cz)
			"mangroveDelta":
				_populate_mangrove_delta(rng, loader, cx, cz)
			"saltFlats":
				_populate_salt_flats(rng, loader, cx, cz)
			"volcanicCaldera":
				_populate_volcanic_caldera(rng, loader, cx, cz)
			"orchardHillside":
				var tile_res := str(tile.get("resource", "none"))
				if tile_res == "wine" or tile_res == "wildWine":
					_populate_curved_vineyard_terraces(rng, loader, cx, cz)
				else:
					_populate_orchard_hillside(rng, loader, cx, cz)
			"chalkCliffs":
				_populate_chalk_cliffs(rng, loader, cx, cz)
			"mixedForest":
				_populate_mixed_forest(rng, loader, cx, cz, eff_tree_count, res_clear_r)
			"orchidRainforest":
				_populate_orchid_rainforest(rng, loader, cx, cz, maxi(3, eff_tree_count - 2), res_clear_r)
			"fernJungle":
				_populate_fern_jungle(rng, loader, cx, cz, maxi(3, eff_tree_count - 3), res_clear_r)
			"redCanyon":
				_populate_rocky_mesa(rng, loader, cx, cz)
			"fjordCliff":
				_populate_fjord_cliff(rng, loader, cx, cz)
			"mistyMoor":
				_populate_misty_moor(rng, loader, cx, cz)
			"cypressSwamp":
				_populate_cypress_swamp(rng, loader, cx, cz)
			"cedarHighland":
				_populate_overlapping_forest(rng, loader, cx, cz, "pine", eff_tree_count, 1.15, 1.82, true, res_clear_r)
			"heatherMoor":
				_populate_heather_moor(rng, loader, cx, cz, flower_count)
			"terracedHills":
				_populate_terraced_hills(rng, loader, cx, cz)
			"iceCavern":
				_populate_ice_cavern(rng, loader, cx, cz)
			"thermalSprings":
				_populate_geyser_basin(rng, loader, cx, cz)
			"shellLagoon":
				_populate_coral_reef_atoll(rng, loader, cx, cz)
			"craterLake":
				_populate_glacial_lake(rng, loader, cx, cz)
			"edelweissMeadow":
				_populate_edelweiss_meadow(rng, loader, cx, cz)

		if should_thin_this:
			# Keep a small recognizable signature cluster (2-3 grapevines/lavender/sunflowers) with ZERO RNG drift!
			_thin_recent_tile_batches(thin_snap, 4, 3)

		_populate_tile_resource(rng, loader, tile)

	_strip_golden_wheat_stalks_post_scatter(loader)
	if had_local_patch:
		loader._bypass_local_patch = false
		_clamp_props_to_local_patch(loader)


func _resolve_prop_rule_style(asset_id: String) -> Array:
	match asset_id:
		"biome-oak-tree-a":
			return ["oak_0", {"leaf": _mat_cache["oak_leaf"], "bark": _mat_cache["bark_oak"]}, true]
		"biome-oak-tree-b":
			return ["oak_1", {"leaf": _mat_cache["oak_leaf"], "bark": _mat_cache["bark_oak"]}, true]
		"biome-birch-tree":
			return ["birch", {"leaf": _mat_cache["birch_leaf"], "bark": _mat_cache["bark_birch"]}, true]
		"biome-pine-tree":
			return ["pine", {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]}, true]
		"biome-jungle-canopy":
			return ["jungle", {"leaf": _mat_cache["jungle_leaf"], "bark": _mat_cache["bark_oak"]}, true]
		"biome-swamp-willow":
			return ["willow", {"leaf": _mat_cache["swamp_leaf"], "bark": _mat_cache["bark_oak"]}, true]
		"biome-palm-tropical":
			return ["palm", {"leaf": _mat_cache["jungle_leaf"], "bark": _mat_cache["bark_oak"]}, false]
		"biome-wheat-clump":
			return ["wheat_stalk", {"*": wheat_material}, false]
		"biome-wildflower-a":
			return ["flower_warm", {"*": _mat_cache["flower_warm"]}, false]
		"biome-wildflower-b":
			return ["flower_pink", {"*": _mat_cache["flower_pink"]}, false]
		"biome-grapevine":
			return ["vine_trellis", {"*": _mat_cache["vine_green"]}, false]
		"biome-fern-stylized":
			return ["fern", {"*": _mat_cache["fern"]}, false]
		"biome-cattail-reed":
			return ["reed", {"*": _mat_cache["reed"]}, false]
		"biome-lilypad-lotus":
			return ["lilypad", {"*": _mat_cache["lilypad"]}, false]
		"biome-glacier-spire":
			return ["ice_spire", {"*": _mat_cache["ice_spire"]}, false]
		"biome-gold-crystal":
			return ["gold_crystal", {"*": _mat_cache["gold_crystal"]}, false]
		"biome-gold-outcrop":
			return ["gold_outcrop", {}, false]
		"biome-boulder-stylized-a":
			return ["boulder_stylized", {}, false]
		"biome-boulder-mossy":
			return ["boulder_mossy", {}, false]
		"biome-boulder-namaqualand":
			return ["namaqualand", {}, false]
		"biome-coast-rocks-01", "biome-coast-rocks-02":
			return ["coast_rock", {}, false]
		"biome-heather-tuft":
			return ["heather_tuft", {}, false]
		"biome-edelweiss-alpine":
			return ["edelweiss_alpine", {}, false]
		"biome-cypress-swamp":
			return ["cypress_swamp", {}, false]
		"biome-ice-arch":
			return ["ice_arch", {}, false]
		"exo-giant-mushroom":
			return ["exo_giant_mushroom", {}, false]
		"exo-crystal-spire":
			return ["exo_crystal_spire", {}, false]
		"europa-cryo-geyser":
			return ["europa_cryo_geyser", {}, false]
		"titan-ice-crag":
			return ["titan_ice_crag", {}, false]
		_:
			return [asset_id.replace("-", "_"), {}, false]


func _populate_archetype_prop_rules(
	rng: RandomNumberGenerator,
	loader: BlueprintLoader,
	cx: float,
	cz: float,
	prop_rules: Array,
	is_32: bool,
	is_24: bool
) -> void:
	var count_scale := 0.72 if is_32 else (0.85 if is_24 else 1.0)
	var is_europa := loader.is_europa()
	var is_titan := loader.is_titan()
	for rule_var in prop_rules:
		if not (rule_var is Dictionary):
			continue
		var rule: Dictionary = rule_var
		var asset_id := str(rule.get("assetId", "")).strip_edges()
		if asset_id.is_empty():
			continue
		var min_c := int(rule.get("minCount", 1))
		var max_c := maxi(min_c, int(rule.get("maxCount", min_c)))
		var raw_count := rng.randi_range(min_c, max_c)
		var count := 0
		if raw_count > 0:
			# Sprint C: Europa & Titan "Weniger ist mehr" breathing room (~35-40% calmer vistas)
			if is_europa and (asset_id == "europa-cryo-geyser" or asset_id == "biome-ice-arch" or asset_id == "biome-glacier-spire"):
				var scaled := float(raw_count) * 0.58
				count = int(floorf(scaled)) + (1 if rng.randf() < (scaled - floorf(scaled)) else 0)
			elif is_titan and (asset_id == "titan-ice-crag" or asset_id == "biome-boulder-namaqualand"):
				var scaled := float(raw_count) * 0.65
				count = int(floorf(scaled)) + (1 if rng.randf() < (scaled - floorf(scaled)) else 0)
			else:
				count = maxi(1, int(roundf(float(raw_count) * count_scale)))
		if count <= 0:
			continue

		var scale_min := float(rule.get("scaleMin", 0.85))
		var scale_max := maxf(scale_min, float(rule.get("scaleMax", 1.15)))
		var target_h := float(rule.get("targetHeightMeters", 1.2))
		var sink_m := float(rule.get("sinkMeters", 0.08))
		var spread := float(rule.get("spreadRadius", 2.3))
		var allow_water := bool(rule.get("allowOnWater", false))

		var style_info := _resolve_prop_rule_style(asset_id)
		var batch_key: String = style_info[0]
		var mat_map: Dictionary = style_info[1]
		var is_canopy_tree: bool = style_info[2]
		var norm_s := _glb_norm_scale(loader, asset_id, target_h)

		var placed: Array[Vector2] = []
		var min_sep := 0.48 if is_canopy_tree else 0.28
		for _attempt in range(count * 8):
			if placed.size() >= count:
				break
			var ang := rng.randf_range(0.0, TAU)
			var rad := sqrt(rng.randf()) * spread
			var px := cx + cos(ang) * rad
			var pz := cz + sin(ang) * rad
			if not allow_water and loader.distance_to_river(px, pz) < 0.72:
				continue
			var py := loader.terrain_height(px, pz)
			if not allow_water and py < 0.10:
				continue
			var ok := true
			for prev in placed:
				if prev.distance_to(Vector2(px, pz)) < min_sep:
					ok = false
					break
			if not ok:
				continue
			placed.append(Vector2(px, pz))

			var sc := norm_s * rng.randf_range(scale_min, scale_max)
			var yaw := rng.randf_range(0.0, TAU)
			var final_y := (WATER_Y + 0.015) if (allow_water and py < WATER_Y + 0.04) else (py - sink_m - _slope_sink(loader, px, pz, 0.28))
			var scale_vec := Vector3(sc * rng.randf_range(1.12, 1.32), sc, sc * rng.randf_range(1.12, 1.32)) if is_canopy_tree else (Vector3.ONE * sc)
			_queue_prop(batch_key, asset_id, _make_xform(Vector3(px, final_y, pz), yaw, scale_vec), mat_map)


# --- Civitas Grand Visual Polish: Mars "Weniger ist mehr" Sweeping Open Desert (70-75% Breathing Room!) ---
func _populate_moon_tile(rng: RandomNumberGenerator, loader: BlueprintLoader, tile: Dictionary) -> void:
	# Civitas #125 — AAA "Weniger ist mehr" Lunar Surface: sparse lunar regolith boulders only,
	# ZERO foliage, ZERO water, ZERO wildlife, leaving smooth maria & sunken craters crisp!
	var biome: String = tile["biome"]
	var cx := float(tile["cx"])
	var cz := float(tile["cz"])
	var q := int(tile["q"])
	var r := int(tile["r"])
	if q == 0 or q == loader.width - 1 or r == 0 or r == loader.height - 1:
		return

	var count := 0
	if biome == "basaltCliffs" or biome == "rockyMesa":
		count = rng.randi_range(2, 4)
	elif biome == "copperCrag" or biome == "marbleOutcrop":
		count = rng.randi_range(1, 2)
	elif rng.randf() < 0.22:
		count = 1

	var s_boulder := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)
	for _i in range(count):
		var ox := rng.randf_range(-2.1, 2.1)
		var oz := rng.randf_range(-2.1, 2.1)
		var px := cx + ox
		var pz := cz + oz
		var py := loader.terrain_height(px, pz)
		var h_b := rng.randf_range(0.32, 0.78)
		var sc := h_b * s_boulder
		var byaw := rng.randf_range(0.0, TAU)
		_queue_prop(
			"boulder_stylized",
			"biome-boulder-stylized-a",
			_make_xform(Vector3(px, py - h_b * 0.22, pz), byaw, Vector3(sc * rng.randf_range(0.95, 1.45), sc * rng.randf_range(0.55, 0.85), sc * rng.randf_range(0.90, 1.35))),
			{}
		)


func _populate_mars_tile(rng: RandomNumberGenerator, loader: BlueprintLoader, tile: Dictionary) -> void:
	var biome: String = tile["biome"]
	var cx := float(tile["cx"])
	var cz := float(tile["cz"])
	var q := int(tile["q"])
	var r := int(tile["r"])
	var base_y := loader.terrain_height(cx, cz)
	var yaw := deg_to_rad(float(tile.get("rotation_deg", 0.0))) + rng.randf_range(-0.35, 0.35)

	match biome:
		"volcanicCaldera":
			# Olympus Mons & Tharsis shield volcanoes are sculpted organically into the 192x192 terrain mesh
			# (NO pasted plastic blob!). Accent the caldera rim with subtle dark volcanic basalt columns.
			if (q * 3 + r * 5) % 3 == 0:
				var s_basv := _glb_norm_scale(loader, "biome-basalt-columns", 1.0)
				var sc_bv := rng.randf_range(0.85, 1.35) * s_basv
				_queue_prop("basalt_columns", "biome-basalt-columns", _make_xform(Vector3(cx, base_y - 0.18, cz), yaw, Vector3(sc_bv * 1.2, sc_bv * 0.85, sc_bv * 1.2)))
		"rockyMesa":
			# Sculpted Humankind-style stepped terracotta mesas & dramatic Martian sandstone arches along canyon rims!
			if (q + r) % 3 == 0:
				var s_ma := _glb_norm_scale(loader, "biome-sandstone-arch", 1.0)
				var sc_ma := rng.randf_range(1.65, 2.35) * s_ma
				_queue_prop("sandstone_arch", "biome-sandstone-arch", _make_xform(Vector3(cx, base_y - 0.24, cz), yaw, Vector3(sc_ma * 1.15, sc_ma, sc_ma * 1.10)))
			else:
				var use_a := ((q + r) % 2 == 0)
				var mid := "geology-mesa-cliff-a" if use_a else "geology-mesa-cliff-b"
				var mkey := "mesa_cliff_a" if use_a else "mesa_cliff_b"
				var s_butte := _glb_norm_scale(loader, mid, 1.0)
				var h_butte := rng.randf_range(1.8, 2.6)
				var sc_b := h_butte * s_butte
				_queue_prop(
					mkey,
					mid,
					_make_xform(Vector3(cx, base_y - 0.95, cz), yaw, Vector3(sc_b * 1.08, sc_b * 0.80, sc_b * 1.02)),
					{"*": _mat_cache["geology_mesa"]}
				)
		"copperCrag":
			# Impact craters are carved directly into the 300x300 Mars terrain mesh (NO raised donut props!).
			# Scatter 3 small weathered ejecta boulders along the outer crater ejecta lip only.
			var s_eb := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)
			for ei in range(3):
				var e_ang := yaw + float(ei) * 2.15 + rng.randf_range(-0.35, 0.35)
				var e_rad := rng.randf_range(2.85, 3.55)
				var ex := cx + cos(e_ang) * e_rad
				var ez := cz + sin(e_ang) * e_rad
				var ey := loader.terrain_height(ex, ez)
				var sc_eb := rng.randf_range(0.24, 0.44) * s_eb
				_queue_prop(
					"namaqualand",
					"biome-boulder-namaqualand",
					_make_xform(Vector3(ex, ey - 0.08, ez), rng.randf_range(0.0, TAU), Vector3.ONE * sc_eb)
				)
		"snowGlacier":
			# Sparse delicate polar CO2 frost crystals on every 3rd polar tile only (never a dense wall!)
			if (q * 5 + r * 3) % 3 == 0:
				var s_ice := _glb_norm_scale(loader, "mars-ice-spire", 1.0)
				var sc_i := rng.randf_range(0.65, 1.05) * s_ice
				_queue_prop(
					"mars_ice_spire",
					"mars-ice-spire",
					_make_xform(Vector3(cx + rng.randf_range(-0.8, 0.8), base_y - 0.10, cz + rng.randf_range(-0.8, 0.8)), yaw, Vector3(sc_i * 1.25, sc_i * 0.80, sc_i * 1.15)),
					{"*": _mat_cache["ice_spire"]}
				)
		"marbleOutcrop":
			# Subtle polar-margin frost crystal pocket
			var s_ice2 := _glb_norm_scale(loader, "mars-ice-spire", 1.0)
			var sc_i2 := rng.randf_range(0.62, 0.90) * s_ice2
			_queue_prop(
				"mars_ice_spire",
				"mars-ice-spire",
				_make_xform(Vector3(cx, base_y - 0.08, cz), yaw, Vector3(sc_i2 * 1.15, sc_i2 * 0.78, sc_i2 * 1.15)),
				{"*": _mat_cache["ice_spire"]}
			)
		"basaltCliffs":
			# Very sparse low dark basalt volcanic outcrops (only 22% of basalt tiles)
			if (q * 7 + r * 11) % 5 == 0:
				var s_bas := _glb_norm_scale(loader, "biome-basalt-columns", 1.0)
				var sc_bas := rng.randf_range(0.72, 1.05) * s_bas
				_queue_prop(
					"basalt_columns",
					"biome-basalt-columns",
					_make_xform(Vector3(cx, base_y - 0.16, cz), yaw, Vector3(sc_bas * 1.25, sc_bas * 0.72, sc_bas * 1.15)),
					{}
				)
		_:
			# Sweeping open rust-ochre desert plains (88% completely open breathing room, 12% sparse lone boulder!)
			if rng.randf() < 0.12:
				var s_b := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)
				var px := cx + rng.randf_range(-1.5, 1.5)
				var pz := cz + rng.randf_range(-1.5, 1.5)
				var py := loader.terrain_height(px, pz)
				var sc_b := rng.randf_range(0.28, 0.56) * s_b
				_queue_prop(
					"namaqualand",
					"biome-boulder-namaqualand",
					_make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc_b)
				)


# --- Dense Overlapping Forest Canopy Clouds ---
func _populate_overlapping_forest(
	rng: RandomNumberGenerator,
	loader: BlueprintLoader,
	cx: float,
	cz: float,
	kind: String,
	count: int,
	min_h: float,
	max_h: float,
	add_understory: bool,
	clear_center_radius: float = 0.0
) -> void:
	var s_oak_a := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var s_oak_b := _glb_norm_scale(loader, "biome-oak-tree-b", 1.0)
	var s_birch := _glb_norm_scale(loader, "biome-birch-tree", 1.0)
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	var s_fern := _glb_norm_scale(loader, "biome-fern-stylized", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 10):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		var max_r := 2.42 + 0.30 * sin(ang * 3.0 + cx) + 0.18 * cos(ang * 5.0 - cz)
		var rad := lerpf(clear_center_radius, max_r, rng.randf()) if clear_center_radius > 0.01 else sqrt(rng.randf()) * max_r
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.86:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14 or py > 2.45:
			continue
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.44:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))

		var core_t := 1.0 - clampf(rad / 2.65, 0.0, 1.0)
		var target_h := rng.randf_range(min_h, max_h) * lerpf(0.88, 1.22, core_t)
		var yaw := rng.randf_range(0.0, TAU)
		var width_spread := rng.randf_range(1.26, 1.48)

		if kind == "oak":
			var is_a := (placed.size() % 2 == 0)
			var asset_id := "biome-oak-tree-a" if is_a else "biome-oak-tree-b"
			var sc := target_h * (s_oak_a if is_a else s_oak_b)
			var sink := 0.12 + _slope_sink(loader, px, pz, 0.35)
			_queue_prop("oak_%d" % (placed.size() % 2), asset_id, _make_xform(Vector3(px, py - sink, pz), yaw, Vector3(sc * width_spread, sc * rng.randf_range(0.92, 1.12), sc * width_spread)), {"leaf": _mat_cache["oak_leaf"], "bark": _mat_cache["bark_oak"]})
		elif kind == "birch":
			var sc := target_h * s_birch
			var sink := 0.12 + _slope_sink(loader, px, pz, 0.35)
			_queue_prop("birch", "biome-birch-tree", _make_xform(Vector3(px, py - sink, pz), yaw, Vector3(sc * width_spread, sc * rng.randf_range(0.94, 1.12), sc * width_spread)), {"leaf": _mat_cache["birch_leaf"], "bark": _mat_cache["bark_birch"]})
		elif kind == "pine":
			var sc := target_h * s_pine
			var sink := 0.14 + _slope_sink(loader, px, pz, 0.35)
			_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - sink, pz), yaw, Vector3(sc * rng.randf_range(1.04, 1.24), sc * rng.randf_range(0.96, 1.18), sc * rng.randf_range(1.04, 1.24))), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})

	if add_understory:
		var fern_count := 5 if loader.width >= 20 else 10
		for _f in range(fern_count):
			var ang := rng.randf_range(0.0, TAU)
			var rad := rng.randf_range(0.35, 2.25)
			var px := cx + cos(ang) * rad
			var pz := cz + sin(ang) * rad
			if loader.distance_to_river(px, pz) < 0.72:
				continue
			var py := loader.terrain_height(px, pz)
			if py < 0.14:
				continue
			var sc := rng.randf_range(0.14, 0.22) * s_fern
			_queue_prop("fern", "biome-fern-stylized", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"*": _mat_cache["fern"]})


# --- Wild Cherry-Blossom Spring Groves (Pure Tiny Glade Magic!) ---
func _populate_cherry_blossom_grove(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int, clear_center_radius: float = 0.0) -> void:
	var s_oak_a := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var s_fb := _glb_norm_scale(loader, "biome-wildflower-b", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 10):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		var max_r := 2.40 + 0.32 * sin(ang * 3.0 + cx)
		var rad := lerpf(clear_center_radius, max_r, rng.randf()) if clear_center_radius > 0.01 else sqrt(rng.randf()) * max_r
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.48:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))

		var core_t := 1.0 - clampf(rad / 2.55, 0.0, 1.0)
		var target_h := rng.randf_range(0.92, 1.50) * lerpf(0.86, 1.18, core_t)
		var sc := target_h * s_oak_a
		var wsp := rng.randf_range(1.18, 1.38)
		var sink := 0.12 + _slope_sink(loader, px, pz, 0.35)
		_queue_prop(
			"cherry_0",
			"biome-oak-tree-a",
			_make_xform(Vector3(px, py - sink, pz), rng.randf_range(0.0, TAU), Vector3(sc * wsp, sc * rng.randf_range(0.92, 1.08), sc * wsp)),
			{"leaf": _mat_cache["cherry_leaf"], "bark": _mat_cache["bark_birch"]}
		)

	# Blush fallen-petal wildflower carpets beneath the cherry blossoms!
	var petal_count := 14 if loader.width >= 20 else 28
	for _fl in range(petal_count):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.35
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.78:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.15:
			continue
		_queue_prop("flower_pink", "biome-wildflower-b", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.16, 0.26) * s_fb)), {"*": _mat_cache["flower_pink"]})


# --- Crimson Maple Autumn Groves (Civitas #117 Micro-Variation #1) ---
func _populate_crimson_maple_grove(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int, clear_center_radius: float = 0.0) -> void:
	var s_oak_a := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var s_fa := _glb_norm_scale(loader, "biome-wildflower-a", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 10):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		var max_r := 2.40 + 0.30 * sin(ang * 3.0 + cx)
		var rad := lerpf(clear_center_radius, max_r, rng.randf()) if clear_center_radius > 0.01 else sqrt(rng.randf()) * max_r
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14 or py > 2.45:
			continue
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.48:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))

		var core_t := 1.0 - clampf(rad / 2.55, 0.0, 1.0)
		var target_h := rng.randf_range(0.96, 1.56) * lerpf(0.86, 1.18, core_t)
		var sc := target_h * s_oak_a
		var wsp := rng.randf_range(1.20, 1.40)
		var sink := 0.12 + _slope_sink(loader, px, pz, 0.35)
		_queue_prop(
			"maple_0",
			"biome-oak-tree-a",
			_make_xform(Vector3(px, py - sink, pz), rng.randf_range(0.0, TAU), Vector3(sc * wsp, sc * rng.randf_range(0.92, 1.10), sc * wsp)),
			{"leaf": _mat_cache["maple_leaf"], "bark": _mat_cache["bark_oak"]}
		)

	# Warm golden-amber fallen-leaf ground accents
	var maple_fl_count := 9 if loader.width >= 20 else 18
	for _fl in range(maple_fl_count):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.25
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.78:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.15:
			continue
		_queue_prop("flower_warm", "biome-wildflower-a", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.15, 0.24) * s_fa)), {"*": _mat_cache["flower_warm"]})


# --- Fragrant Lavender Meadows (Civitas #117 Micro-Variation #2) ---
func _populate_lavender_meadow(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int) -> void:
	var s_fb := _glb_norm_scale(loader, "biome-wildflower-b", 1.0)
	var s_fa := _glb_norm_scale(loader, "biome-wildflower-a", 1.0)
	var s_oak := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var row_angle := rng.randf_range(-0.6, 0.6)
	var cos_a := cos(row_angle)
	var sin_a := sin(row_angle)
	# Organic Provence lavender & wildflower drift (blends softly into the meadow — NOT a stamped oval!)
	for i in range(count):
		var u := rng.randf_range(-2.35, 2.35)
		var row_idx := float(i % 6) - 2.5
		var v := row_idx * 0.72 + rng.randf_range(-0.34, 0.34)
		if Vector2(u, v).length() > 2.55:
			continue
		var px := cx + u * cos_a - v * sin_a
		var pz := cz + u * sin_a + v * cos_a
		if loader.distance_to_river(px, pz) < 0.80:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.15:
			continue
		var target_h := rng.randf_range(0.18, 0.34)
		if i % 4 == 0:
			_queue_prop("flower_warm", "biome-wildflower-a", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (target_h * 0.85 * s_fa)), {"*": _mat_cache["flower_warm"]})
		elif i % 5 == 0:
			_queue_prop("flower_pink", "biome-wildflower-b", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (target_h * 0.85 * s_fa)), {"*": _mat_cache["flower_pink"]})
		else:
			_queue_prop("flower_lavender", "biome-wildflower-b", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3(target_h * 1.05, target_h * 1.12, target_h * 1.05) * s_fb), {"*": _mat_cache["flower_lavender"]})
	# Frame the lavender meadow with 2 picturesque Tuscan Cypresses along the rim!
	var s_cyp := _glb_norm_scale(loader, "biome-cypress-tuscan", 1.0)
	for _t in range(2):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.65, 2.35)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.18 and loader.distance_to_river(px, pz) >= 0.85:
			var sc := rng.randf_range(1.15, 1.62) * s_cyp
			_queue_prop("cypress_tuscan", "biome-cypress-tuscan", _make_xform(Vector3(px, py - 0.10 - _slope_sink(loader, px, pz, 0.28), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


func _populate_alpine_pine_foothills(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	var placed: Array[Vector2] = []
	for _i in range(260):
		if placed.size() >= 26:
			break
		var ang := rng.randf_range(-0.35, PI + 0.35)
		var rad := rng.randf_range(0.95, 2.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.18 or py > 1.95:
			continue
		var ok := true
		for p in placed:
			if p.distance_to(Vector2(px, pz)) < 0.44:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))
		var sc := rng.randf_range(0.65, 1.02) * s_pine
		_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})


func _populate_tropical_jungle(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int, clear_center_radius: float = 0.0) -> void:
	var s_jungle := _glb_norm_scale(loader, "biome-jungle-canopy", 1.0)
	var s_palm := _glb_norm_scale(loader, "biome-palm-tropical", 1.0)
	var s_fern := _glb_norm_scale(loader, "biome-fern-stylized", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 10):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		var max_r := 2.46 + 0.30 * sin(ang * 3.0)
		var rad := lerpf(clear_center_radius, max_r, rng.randf()) if clear_center_radius > 0.01 else sqrt(rng.randf()) * max_r
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var ok := true
		for p in placed:
			if p.distance_to(Vector2(px, pz)) < 0.48:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))
		if placed.size() % 5 == 0:
			var sc := rng.randf_range(1.05, 1.48) * s_palm
			_queue_prop("palm", "biome-palm-tropical", _make_xform(Vector3(px, py - 0.12 - _slope_sink(loader, px, pz, 0.30), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
		else:
			var sc := rng.randf_range(1.02, 1.56) * s_jungle
			var wsp := rng.randf_range(1.12, 1.36)
			_queue_prop("jungle", "biome-jungle-canopy", _make_xform(Vector3(px, py - 0.14 - _slope_sink(loader, px, pz, 0.38), pz), rng.randf_range(0.0, TAU), Vector3(sc * wsp, sc, sc * wsp)), {"leaf": _mat_cache["jungle_leaf"], "bark": _mat_cache["bark_oak"]})

	for _f in range(12):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.3, 2.35)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.16, 0.26) * s_fern
		_queue_prop("fern", "biome-fern-stylized", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"*": _mat_cache["fern"]})


# --- Mixed Conifer & Deciduous Forest (Mischwald — Civitas #119) ---
func _populate_mixed_forest(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int, clear_center_radius: float = 0.0) -> void:
	var s_oak_a := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var s_birch := _glb_norm_scale(loader, "biome-birch-tree", 1.0)
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	var s_fern := _glb_norm_scale(loader, "biome-fern-stylized", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 10):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		# Keep a gentle wildlife/resource clearing near center so deer/wolves/resources stay unobstructed!
		var min_r := maxf(0.72, clear_center_radius)
		var rad := lerpf(min_r, 2.48, sqrt(rng.randf()))
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.88:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14 or py > 2.45:
			continue
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.52:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))

		var idx := placed.size()
		var target_h := rng.randf_range(0.98, 1.62)
		var yaw := rng.randf_range(0.0, TAU)
		var wsp := rng.randf_range(1.08, 1.26)
		var sink := 0.12 + _slope_sink(loader, px, pz, 0.35)
		if idx % 3 == 0:
			var sc := target_h * 1.06 * s_pine
			_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - sink - 0.02, pz), yaw, Vector3(sc * 1.12, sc, sc * 1.12)), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})
		elif idx % 3 == 1:
			var sc := target_h * s_oak_a
			_queue_prop("oak_0", "biome-oak-tree-a", _make_xform(Vector3(px, py - sink, pz), yaw, Vector3(sc * wsp, sc, sc * wsp)), {"leaf": _mat_cache["oak_leaf"], "bark": _mat_cache["bark_oak"]})
		else:
			var sc := target_h * 0.96 * s_birch
			_queue_prop("birch", "biome-birch-tree", _make_xform(Vector3(px, py - sink, pz), yaw, Vector3(sc * wsp, sc, sc * wsp)), {"leaf": _mat_cache["birch_leaf"], "bark": _mat_cache["bark_birch"]})

	for _f in range(6):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.55, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		_queue_prop("fern", "biome-fern-stylized", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.15, 0.24) * s_fern)), {"*": _mat_cache["fern"]})


# --- Orchid Rainforest (Orchideen-Regenwald — Civitas #119) ---
func _populate_orchid_rainforest(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int, clear_center_radius: float = 0.0) -> void:
	var s_liana := _glb_norm_scale(loader, "flora-liana-canopy", 1.0)
	var s_orchid := _glb_norm_scale(loader, "flora-exotic-orchids", 1.0)
	var s_gfern := _glb_norm_scale(loader, "flora-giant-fern", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 10):
		if placed.size() >= count:
			break
		var ang := rng.randf_range(0.0, TAU)
		var rad := lerpf(maxf(0.82, clear_center_radius), 2.48, sqrt(rng.randf()))
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.62:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))
		var sc := rng.randf_range(1.38, 1.92) * s_liana
		_queue_prop("flora_liana_canopy", "flora-liana-canopy", _make_xform(Vector3(px, py - 0.14 - _slope_sink(loader, px, pz, 0.38), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))

	# Vivid exotic rainforest orchid clusters on the sunlit forest floor & clearing!
	for i in range(11):
		var ang := (float(i) / 11.0) * TAU + rng.randf_range(-0.22, 0.22)
		var rad := rng.randf_range(0.38, 2.20)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.72:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.46, 0.72) * s_orchid
		_queue_prop("flora_exotic_orchids", "flora-exotic-orchids", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.22), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))

	# Lush giant tropical fern understory
	for i in range(8):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.55, 2.30)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.44, 0.68) * s_gfern
		_queue_prop("flora_giant_fern", "flora-giant-fern", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.25), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


# --- Giant Fern Jungle (Riesenfarn-Dschungel — Civitas #119) ---
func _populate_fern_jungle(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int, clear_center_radius: float = 0.0) -> void:
	var s_gfern := _glb_norm_scale(loader, "flora-giant-fern", 1.0)
	var s_palm := _glb_norm_scale(loader, "biome-palm-tropical", 1.0)
	var s_liana := _glb_norm_scale(loader, "flora-liana-canopy", 1.0)
	var s_orchid := _glb_norm_scale(loader, "flora-exotic-orchids", 1.0)

	var placed: Array[Vector2] = []
	for _i in range(count * 8):
		if placed.size() >= max(6, count - 3):
			break
		var ang := rng.randf_range(0.0, TAU)
		var rad := lerpf(maxf(0.95, clear_center_radius), 2.45, sqrt(rng.randf()))
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var ok := true
		for prev in placed:
			if prev.distance_to(Vector2(px, pz)) < 0.68:
				ok = false
				break
		if not ok:
			continue
		placed.append(Vector2(px, pz))
		if placed.size() % 2 == 0:
			var sc := rng.randf_range(1.18, 1.62) * s_palm
			_queue_prop("palm", "biome-palm-tropical", _make_xform(Vector3(px, py - 0.12 - _slope_sink(loader, px, pz, 0.30), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
		else:
			var sc := rng.randf_range(1.30, 1.75) * s_liana
			_queue_prop("flora_liana_canopy", "flora-liana-canopy", _make_xform(Vector3(px, py - 0.14 - _slope_sink(loader, px, pz, 0.38), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))

	# Dense lush spreading tropical giant ferns carpeting the hex!
	for i in range(16):
		var ang := (float(i) / 16.0) * TAU + rng.randf_range(-0.2, 0.2)
		var rad := rng.randf_range(0.32, 2.32)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.72:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.54, 0.86) * s_gfern
		_queue_prop("flora_giant_fern", "flora-giant-fern", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.25), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))

	# Accent exotic orchid blossoms
	for i in range(4):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.45, 1.75)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.14:
			_queue_prop("flora_exotic_orchids", "flora-exotic-orchids", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.22), pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.42, 0.60) * s_orchid)))


func _populate_curved_vineyard_terraces(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_vine := _glb_norm_scale(loader, "biome-grapevine", 1.0)
	var s_boulder := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)

	var pivot := Vector2(cx + 0.55, cz - 2.35)
	var row_radii: Array[float] = [0.96, 1.48, 2.00, 2.52, 3.04]
	for ri in range(row_radii.size()):
		var r_arc := row_radii[ri]
		var steps := 12 + ri * 3
		for si in range(steps):
			var t := float(si) / float(steps - 1)
			var ang := lerpf(0.68, 2.46, t)
			var px := pivot.x + cos(ang) * r_arc + rng.randf_range(-0.04, 0.04)
			var pz := pivot.y + sin(ang) * r_arc + rng.randf_range(-0.04, 0.04)
			if Vector2(px - cx, pz - cz).length() > 2.42:
				continue
			var py := loader.terrain_height(px, pz)
			if py < 0.22:
				continue
			var tangent_yaw := ang + PI * 0.5
			var sc := rng.randf_range(0.32, 0.46) * s_vine
			var v_sink := 0.08 + _slope_sink(loader, px, pz, 0.25)
			var xf := _make_xform(Vector3(px, py - v_sink, pz), tangent_yaw, Vector3(sc * 1.30, sc * 1.08, sc))
			var mat_key := "vine_burgundy" if ((si + ri) % 2 == 0) else "vine_green"
			_queue_prop(mat_key, "biome-grapevine", xf, {"*": _mat_cache[mat_key]})

	var s_cyp := _glb_norm_scale(loader, "biome-cypress-tuscan", 1.0)
	for _c in range(3):
		var c_ang := rng.randf_range(0.0, TAU)
		var c_rad := rng.randf_range(1.75, 2.40)
		var px := cx + cos(c_ang) * c_rad
		var pz := cz + sin(c_ang) * c_rad
		var py := loader.terrain_height(px, pz)
		if py > 0.22 and loader.distance_to_river(px, pz) >= 0.85:
			var sc_c := rng.randf_range(1.22, 1.72) * s_cyp
			_queue_prop("cypress_tuscan", "biome-cypress-tuscan", _make_xform(Vector3(px, py - 0.10 - _slope_sink(loader, px, pz, 0.26), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc_c))

	for _r in range(3):
		var px := cx + rng.randf_range(-1.5, 1.5)
		var pz := cz - rng.randf_range(1.2, 2.0)
		var py := loader.terrain_height(px, pz)
		if py > 0.35:
			var sc := rng.randf_range(0.22, 0.34) * s_boulder
			_queue_prop("boulder_a", "biome-boulder-stylized-a", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


func _populate_feathered_wheat(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int) -> void:
	var s_wheat := _glb_norm_scale(loader, "biome-wheat-clump", 1.0)
	for _i in range(count):
		var ang := rng.randf_range(0.0, TAU)
		var edge_r := 2.42 + 0.44 * sin(ang * 3.0 + 0.8) + 0.26 * cos(ang * 5.0 - 1.1)
		var u := pow(rng.randf(), 0.56)
		var rad := u * edge_r
		if u > 0.78 and rng.randf() > (1.0 - (u - 0.78) / 0.22) * 0.85:
			continue
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.78:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.46, 0.72) * lerpf(1.12, 0.78, u) * s_wheat
		_queue_prop("wheat_stalk", "biome-wheat-clump", _make_xform(Vector3(px, py - 0.02, pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.42, sc, sc * 1.42)), {"*": wheat_material})
		_golden_wheat_stalk_indices[(_batches["wheat_stalk"]["transforms"] as Array).size() - 1] = true


func _populate_feathered_meadow(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int) -> void:
	# Civ 7 / Humankind "Mehr Liebe im Kleinen": living meadows with mossy field boulders, lone character trees & wildflower clusters!
	var s_fa := _glb_norm_scale(loader, "biome-wildflower-a", 1.0)
	var s_fb := _glb_norm_scale(loader, "biome-wildflower-b", 1.0)
	var s_rock := _glb_norm_scale(loader, "biome-coast-rocks-01", 1.0)
	var s_oak := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)

	# 1. Occasional lone character tree on meadow edge (breaks up flat open plains like Civ 7!)
	if rng.randf() < 0.36:
		var t_ang := rng.randf_range(0.0, TAU)
		var t_rad := rng.randf_range(1.25, 2.25)
		var tx := cx + cos(t_ang) * t_rad
		var tz := cz + sin(t_ang) * t_rad
		var ty := loader.terrain_height(tx, tz)
		if ty > 0.18 and loader.distance_to_river(tx, tz) >= 0.85:
			var sc := rng.randf_range(0.88, 1.38) * s_oak
			var is_b := rng.randf() < 0.35
			_queue_prop("birch_0" if is_b else "oak_0", "biome-oak-tree-a", _make_xform(Vector3(tx, ty - 0.12 - _slope_sink(loader, tx, tz, 0.30), tz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["birch_leaf" if is_b else "oak_leaf"], "bark": _mat_cache["bark_birch" if is_b else "bark_oak"]})

	# 2. Tactile mossy field boulders (culled smoothly at distance via 6x3 chunks!)
	if rng.randf() < 0.44:
		var r_ang := rng.randf_range(0.0, TAU)
		var r_rad := rng.randf_range(0.35, 1.85)
		var rx := cx + cos(r_ang) * r_rad
		var rz := cz + sin(r_ang) * r_rad
		var ry := loader.terrain_height(rx, rz)
		if ry > 0.16 and loader.distance_to_river(rx, rz) >= 0.75:
			var rsc := rng.randf_range(0.24, 0.46) * s_rock
			_queue_prop("boulder_meadow", "biome-coast-rocks-01", _make_xform(Vector3(rx, ry - 0.08, rz), rng.randf_range(0.0, TAU), Vector3(rsc * 1.2, rsc * 0.78, rsc)))

	if rng.randf() < 0.28:
		return
	var cluster_ang := rng.randf_range(0.0, TAU)
	var cluster_r := rng.randf_range(0.25, 1.45)
	var cl_x := cx + cos(cluster_ang) * cluster_r
	var cl_z := cz + sin(cluster_ang) * cluster_r
	var use_warm := rng.randf() < 0.58
	var n_flowers := mini(maxi(count, 5), 7)
	for i in range(n_flowers):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.08, 0.58)
		var px := cl_x + cos(ang) * rad
		var pz := cl_z + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.15:
			continue
		var target_h := rng.randf_range(0.14, 0.22)
		if use_warm:
			_queue_prop("flower_warm", "biome-wildflower-a", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (target_h * s_fa)), {"*": _mat_cache["flower_warm"]})
		else:
			_queue_prop("flower_pink", "biome-wildflower-b", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (target_h * s_fb)), {"*": _mat_cache["flower_pink"]})


func _populate_gold_hill(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_gold_out := _glb_norm_scale(loader, "biome-gold-outcrop", 1.0)
	var s_gold_cry := _glb_norm_scale(loader, "biome-gold-crystal", 1.0)
	var s_boulder := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)

	for i in range(7):
		var ang := (float(i) / 7.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := 0.22 if i == 0 else rng.randf_range(0.75, 1.70)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		var th := rng.randf_range(0.55, 0.78) if i == 0 else rng.randf_range(0.36, 0.56)
		var rock_sink := 0.16 + _slope_sink(loader, px, pz, 0.45)
		_queue_prop("gold_outcrop", "biome-gold-outcrop", _make_xform(Vector3(px, py - rock_sink, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (th * s_gold_out)))
		_queue_prop("gold_crystal", "biome-gold-crystal", _make_xform(Vector3(px + 0.16, py - rock_sink * 0.85, pz - 0.10), rng.randf_range(0.0, TAU), Vector3.ONE * (th * 0.68 * s_gold_cry)), {"*": _mat_cache["gold_crystal"]})

	for _r in range(5):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.2, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.25:
			_queue_prop("namaqualand", "biome-boulder-namaqualand", _make_xform(Vector3(px, py - 0.16 - _slope_sink(loader, px, pz, 0.40), pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.46) * s_boulder)))


func _populate_marble_outcrop(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Unmistakable gleaming white Carrara marble quarry cluster (readable from strategic zoom even without labels!)
	var s_ba := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)
	var allow_low := loader.is_mars() or loader.is_moon()
	var base_y := loader.terrain_height(cx, cz)
	if allow_low or base_y >= 0.05:
		_queue_prop("marble_rock", "biome-boulder-stylized-a", _make_xform(Vector3(cx, base_y - 0.12 - _slope_sink(loader, cx, cz, 0.55), cz), rng.randf_range(0.0, TAU), Vector3(1.55, 1.35, 1.25) * s_ba), {"*": _mat_cache["marble_rock"]})
	for i in range(8):
		var ang := (float(i) / 8.0) * TAU + rng.randf_range(-0.22, 0.22)
		var rad := rng.randf_range(0.55, 1.05) if i < 3 else rng.randf_range(1.10, 1.75)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if not allow_low and py < 0.05:
			continue
		var th := rng.randf_range(0.75, 1.08) if i < 3 else rng.randf_range(0.42, 0.68)
		_queue_prop("marble_rock", "biome-boulder-stylized-a", _make_xform(Vector3(px, py - 0.14 - _slope_sink(loader, px, pz, 0.45), pz), rng.randf_range(0.0, TAU), Vector3(th * 1.25, th * 1.15, th * 0.95) * s_ba), {"*": _mat_cache["marble_rock"]})


func _populate_copper_crag(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_b := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)
	var s_cry := _glb_norm_scale(loader, "biome-gold-crystal", 1.0)
	for i in range(8):
		var ang := (float(i) / 8.0) * TAU + rng.randf_range(-0.2, 0.2)
		var rad := 0.30 if i == 0 else rng.randf_range(0.75, 1.90)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.24:
			continue
		var th := rng.randf_range(0.45, 0.78)
		var crag_sink := 0.16 + _slope_sink(loader, px, pz, 0.45)
		_queue_prop("copper_crag", "biome-gold-crystal", _make_xform(Vector3(px, py - crag_sink, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (th * s_cry)), {"*": _mat_cache["copper_rock"]})
		if i % 2 == 0:
			_queue_prop("namaqualand", "biome-boulder-namaqualand", _make_xform(Vector3(px - 0.22, py - crag_sink, pz + 0.18), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.32, 0.54) * s_b)))


func _populate_rocky_mesa(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Dramatic Humankind-style sculpted stepped terracotta mesa cliff centerpiece (rooted deeply into terrain!)
	var use_arch := rng.randf() < 0.30
	if use_arch:
		var s_arch := _glb_norm_scale(loader, "biome-sandstone-arch", 1.0)
		var base_ya := loader.terrain_height(cx, cz)
		var arch_h := rng.randf_range(2.6, 3.6) * s_arch
		_queue_prop("sandstone_arch", "biome-sandstone-arch", _make_xform(Vector3(cx, maxf(base_ya - 0.28, 0.20), cz), rng.randf_range(0.0, TAU), Vector3(arch_h * 1.15, arch_h, arch_h * 1.10)))
	else:
		var use_a := (int(absf(cx + cz)) % 2 == 0)
		var mesa_id := "geology-mesa-cliff-a" if use_a else "geology-mesa-cliff-b"
		var mesa_key := "mesa_cliff_a" if use_a else "mesa_cliff_b"
		var s_mesa := _glb_norm_scale(loader, mesa_id, 1.0)
		var base_y := loader.terrain_height(cx, cz)
		var mesa_h := rng.randf_range(4.2, 5.1)
		var sc_m := mesa_h * s_mesa
		_queue_prop(
			mesa_key,
			mesa_id,
			_make_xform(Vector3(cx, maxf(base_y - 1.95, 0.25), cz), rng.randf_range(0.0, TAU), Vector3(sc_m * 1.15, sc_m, sc_m * 1.10)),
			{"*": _mat_cache["geology_mesa"]}
		)

	var s_b := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)
	var s_ba := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)
	for i in range(6):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.65, 2.55)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.22:
			continue
		if i % 2 == 0:
			_queue_prop("namaqualand", "biome-boulder-namaqualand", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.38, 0.66) * s_b)))
		else:
			_queue_prop("boulder_a", "biome-boulder-stylized-a", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.32, 0.56) * s_ba)))


func _populate_snow_glacier(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Snowy tundra & fjord foothill shelf: glacial ice spires, weathered boulders & hardy sub-alpine pines
	# (NO tall mountain peaks on coastal snow shelves — peaks belong exclusively on inland AlpineMountain ranges!)
	var s_ice := _glb_norm_scale(loader, "biome-glacier-spire", 1.0)
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	var s_boulder := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)
	for i in range(6):
		var ang := (float(i) / 6.0) * TAU + rng.randf_range(-0.28, 0.28)
		var rad := rng.randf_range(0.85, 2.55)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.28:
			continue
		if i < 3:
			_queue_prop("glacier_spire", "biome-glacier-spire", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.42, 0.76) * s_ice)), {"*": _mat_cache["ice_spire"]})
		elif i == 3:
			_queue_prop("boulder_a", "biome-boulder-stylized-a", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.42, 0.68) * s_boulder)))
		else:
			_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.75, 1.15) * s_pine)), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})


func _populate_glacial_lake(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_ice := _glb_norm_scale(loader, "biome-glacier-spire", 1.0)
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	for i in range(7):
		var ang := (float(i) / 7.0) * TAU + rng.randf_range(-0.2, 0.2)
		var rad := rng.randf_range(2.05, 2.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.15:
			continue
		if i % 2 == 0:
			_queue_prop("glacier_spire", "biome-glacier-spire", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.45, 0.78) * s_ice)), {"*": _mat_cache["ice_spire"]})
		else:
			_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.88, 1.32) * s_pine)), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})


func _populate_alpine_mountain_accents(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Cohesive Civ 7 / Humankind interlocking alpine range: well-proportioned central peak (4.4-5.6m)
	# + 2 lower staggered rocky ridges (2.2-3.3m) bridging gaps + lush alpine pine forests climbing every valley!
	var use_a := (int(absf(cx * 0.7 + cz * 0.3)) % 2 == 0)
	var primary_id := "geology-alpine-massif-a" if use_a else "geology-alpine-massif-b"
	var primary_key := "alpine_massif_a" if use_a else "alpine_massif_b"
	var s_primary := _glb_norm_scale(loader, primary_id, 1.0)
	var base_y := loader.terrain_height(cx, cz)
	var peak_h := rng.randf_range(4.4, 5.6)
	var sc_p := peak_h * s_primary
	var spread_x := rng.randf_range(1.08, 1.24)
	var spread_z := rng.randf_range(1.04, 1.18)
	_queue_prop(
		primary_key,
		primary_id,
		_make_xform(Vector3(cx, base_y - 1.05, cz), rng.randf_range(0.0, TAU), Vector3(sc_p * spread_x, sc_p, sc_p * spread_z)),
		{"*": _mat_cache["geology_alpine"]}
	)

	# 2 staggered lower shoulder ridges bridging naturally into neighboring peaks (eliminates isolated cone gaps!)
	var sec_id := "geology-alpine-massif-b" if use_a else "geology-alpine-massif-a"
	var sec_key := "alpine_massif_b" if use_a else "alpine_massif_a"
	var s_sec := _glb_norm_scale(loader, sec_id, 1.0)
	for si in range(2):
		var s_ang := rng.randf_range(0.0, TAU) + float(si) * PI
		var s_rad := rng.randf_range(1.35, 2.15)
		var sx := cx + cos(s_ang) * s_rad
		var sz := cz + sin(s_ang) * s_rad
		var sy := loader.terrain_height(sx, sz)
		if sy > 0.45:
			var sh := rng.randf_range(2.2, 3.3) * s_sec
			_queue_prop(sec_key, sec_id, _make_xform(Vector3(sx, sy - 0.72, sz), rng.randf_range(0.0, TAU), Vector3(sh * 1.15, sh, sh * 1.08)), {"*": _mat_cache["geology_alpine"]})

	# Lush alpine pine forests climbing right up the valleys & foothills between peaks!
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	for _p in range(10):
		var p_ang := rng.randf_range(0.0, TAU)
		var p_rad := rng.randf_range(1.45, 2.95)
		var px := cx + cos(p_ang) * p_rad
		var pz := cz + sin(p_ang) * p_rad
		if loader.distance_to_river(px, pz) < 0.70:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.22 or py > 4.60:
			continue
		var sc_t := rng.randf_range(1.10, 1.72) * s_pine
		_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - 0.14 - _slope_sink(loader, px, pz, 0.30), pz), rng.randf_range(0.0, TAU), Vector3(sc_t * 1.18, sc_t, sc_t * 1.18)), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})

	var s_bm := _glb_norm_scale(loader, "biome-boulder-mossy", 1.0)
	for i in range(4):
		var ang := (float(i) / 4.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := rng.randf_range(1.85, 2.85)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.25 and py < 3.60:
			_queue_prop("boulder_mossy", "biome-boulder-mossy", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.48) * s_bm)))


func _populate_crystal_pond(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_reed := _glb_norm_scale(loader, "biome-cattail-reed", 1.0)

	for _i in range(12):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.55, 1.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.terrain_height(px, pz) > -0.05:
			continue
		_queue_prop("lilypad", "biome-lilypad-lotus", _make_xform(Vector3(px, WATER_Y + 0.015, pz), rng.randf_range(0.0, TAU), Vector3.ONE * rng.randf_range(0.18, 0.28)), {"*": _mat_cache["lilypad"]})

	for _r in range(16):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.85, 2.42)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.72:
			continue
		var py := loader.terrain_height(px, pz)
		if py < -0.04 or py > 0.55:
			continue
		_queue_prop("reed", "biome-cattail-reed", _make_xform(Vector3(px, py - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.30, 0.48) * s_reed)), {"*": _mat_cache["reed"]})


func _populate_misty_swamp(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_birch := _glb_norm_scale(loader, "biome-birch-tree", 1.0)
	var s_reed := _glb_norm_scale(loader, "biome-cattail-reed", 1.0)

	for _w in range(9):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.45, 2.15)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.04:
			continue
		var sc := rng.randf_range(0.62, 0.96) * s_birch
		_queue_prop("swamp_willow", "biome-birch-tree", _make_xform(Vector3(px, py - 0.03, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["swamp_leaf"], "bark": _mat_cache["bark_oak"]})

	for _r in range(20):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.3, 2.2)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < -0.08:
			continue
		_queue_prop("reed", "biome-cattail-reed", _make_xform(Vector3(px, maxf(py, WATER_Y) - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.46) * s_reed)), {"*": _mat_cache["reed"]})


func _populate_desert_dunes(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Americas deserts (Sonora / SW USA / Atacama): Iconic Saguaro Cacti!
	if cx < -40.0 and rng.randf() < 0.42:
		var s_cac := _glb_norm_scale(loader, "biome-cactus-saguaro", 1.0)
		for _c in range(rng.randi_range(2, 4)):
			var c_ang := rng.randf_range(0.0, TAU)
			var c_rad := rng.randf_range(0.35, 1.95)
			var px := cx + cos(c_ang) * c_rad
			var pz := cz + sin(c_ang) * c_rad
			var py := loader.terrain_height(px, pz)
			if py >= 0.18:
				var sc_c := rng.randf_range(0.72, 1.18) * s_cac
				_queue_prop("cactus_saguaro", "biome-cactus-saguaro", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc_c))
		return
	# Clean, sweeping golden Sahara dunes: only occasional sculptural sandstone outcrops (NO peppered dot clutter!)
	if rng.randf() > 0.32:
		return
	var s_b := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)
	var ang := rng.randf_range(0.0, TAU)
	var rad := rng.randf_range(0.4, 1.8)
	var px := cx + cos(ang) * rad
	var pz := cz + sin(ang) * rad
	var py := loader.terrain_height(px, pz)
	if py < 0.22:
		return
	_queue_prop("namaqualand", "biome-boulder-namaqualand", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.36, 0.62) * s_b)))


func _populate_desert_oasis(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Wave A: Glowing Turquoise Oasis Pool ringed by curved coconut palms!
	var s_pool := _glb_norm_scale(loader, "biome-oasis-pool", 1.0)
	var s_palm := _glb_norm_scale(loader, "biome-palm-curved", 1.0)
	var py_c := loader.terrain_height(cx, cz)
	if py_c >= 0.10:
		var sc_p := rng.randf_range(0.32, 0.42) * s_pool
		_queue_prop("oasis_pool", "biome-oasis-pool", _make_xform(Vector3(cx, py_c - 0.05, cz), rng.randf_range(0.0, TAU), Vector3(sc_p * 1.05, sc_p, sc_p * 1.05)))
	for i in range(6):
		var ang := (float(i) / 6.0) * TAU + rng.randf_range(-0.38, 0.38)
		var rad := rng.randf_range(1.05, 1.95)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.08:
			continue
		_queue_prop("palm_curved", "biome-palm-curved", _make_xform(Vector3(px, py - 0.06, pz), ang + PI, Vector3.ONE * (rng.randf_range(1.12, 1.62) * s_palm)))


func _populate_coral_lagoon(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_palm := _glb_norm_scale(loader, "biome-palm-curved", 1.0)
	var s_reef := _glb_norm_scale(loader, "biome-coral-reef-submerged", 1.0)
	var s_c1 := _glb_norm_scale(loader, "biome-coast-rocks-01", 1.0)
	for _p in range(5):
		var ang := rng.randf_range(-PI * 0.9, -PI * 0.1)
		var rad := rng.randf_range(1.60, 2.45)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.90:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		_queue_prop("palm_curved", "biome-palm-curved", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.95, 1.38) * s_palm)))
	for _cr in range(3):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.45, 1.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		_queue_prop("coral_reef", "biome-coral-reef-submerged", _make_xform(Vector3(px, WATER_Y - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.55, 0.88) * s_reef)))

	for _r in range(2):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.2, 2.2)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.04 or py > 0.45:
			continue
		_queue_prop("coast_rock", "biome-coast-rocks-01", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.16, 0.26) * s_c1)))


func _populate_coastal_cove(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_palm := _glb_norm_scale(loader, "biome-palm-tropical", 1.0)
	var s_b := _glb_norm_scale(loader, "biome-boulder-namaqualand", 1.0)

	# Clean, smooth golden sandy beaches! (Jagged giant cliff slabs removed so coastlines stay crisp & natural;
	# actual sea cliffs live exclusively on FjordCliff / ChalkCliffs / BasaltCliffs biomes!)

	# Place graceful coastal palms on warm southern coves (cz > 4.0)
	if cz > 4.0:
		for _p in range(5):
			var ang := rng.randf_range(-PI * 0.85, -PI * 0.15)
			var rad := rng.randf_range(1.45, 2.35)
			var px := cx + cos(ang) * rad
			var pz := cz + sin(ang) * rad
			if loader.distance_to_river(px, pz) < 0.95:
				continue
			var py := loader.terrain_height(px, pz)
			if py < 0.14:
				continue
			_queue_prop("palm", "biome-palm-tropical", _make_xform(Vector3(px, py - 0.03, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.85, 1.25) * s_palm)))

	for _i in range(4):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.5, 2.4)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < -0.15 or py > 0.65:
			continue
		_queue_prop("namaqualand", "biome-boulder-namaqualand", _make_xform(Vector3(px, py - 0.05, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.24, 0.42) * s_b)))


# ---------------------------------------------------------------------------
# Civitas #118 — 12 New Unique Landscape-Field Archetypes & 14 Natural Resources
# ---------------------------------------------------------------------------
func _populate_acacia_savanna(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Wave A: Iconic African Baobabs mixed with botanical umbrella acacias!
	var s_bao := _glb_norm_scale(loader, "biome-baobab-tree", 1.0)
	var s_ac := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var s_wh := _glb_norm_scale(loader, "biome-wheat-clump", 1.0)
	for i in range(5):
		var ang := (float(i) / 5.0) * TAU + rng.randf_range(-0.42, 0.42)
		var rad := 0.35 if i == 0 else rng.randf_range(1.10, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		if i == 0 or (i == 3 and rng.randf() < 0.45):
			var sc_b := rng.randf_range(1.22, 1.75) * s_bao
			_queue_prop("baobab_tree", "biome-baobab-tree", _make_xform(Vector3(px, py - 0.12 - _slope_sink(loader, px, pz, 0.36), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc_b))
		else:
			var sc := rng.randf_range(0.92, 1.32) * s_ac
			var is_gold := (i % 2 == 0)
			var b_key := "savanna_gold" if is_gold else "oak_0"
			var l_mat: Variant = _mat_cache["birch_leaf"] if is_gold else _mat_cache["oak_leaf"]
			_queue_prop(b_key, "biome-oak-tree-a", _make_xform(Vector3(px, py - 0.12 - _slope_sink(loader, px, pz, 0.32), pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.35, sc * 0.82, sc * 1.35)), {"leaf": l_mat, "bark": _mat_cache["bark_oak"]})
	for _g in range(18):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.30
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.78:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.30, 0.48) * s_wh
		_queue_prop("wheat_stalk", "biome-wheat-clump", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.20), pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.3, sc * 0.75, sc * 1.3)), {"*": wheat_material})


func _populate_cotton_plains(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_cot := _glb_norm_scale(loader, "res-cotton-bolls", 1.0)
	for i in range(16):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.25
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.80:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.46, 0.72) * s_cot
		_queue_prop("res_cotton_bolls", "res-cotton-bolls", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.24), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


func _populate_bamboo_grove(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_bam := _glb_norm_scale(loader, "biome-bamboo-grove", 1.0)
	for i in range(11):
		var ang := (float(i) / 11.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := 0.25 if i == 0 else rng.randf_range(0.75, 2.20)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.82:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(1.25, 1.85) * s_bam
		_queue_prop("bamboo_grove", "biome-bamboo-grove", _make_xform(Vector3(px, py - 0.12 - _slope_sink(loader, px, pz, 0.30), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


func _populate_sunflower_meadow(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_sun := _glb_norm_scale(loader, "biome-sunflower-patch", 1.0)
	for _i in range(20):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.30
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.80:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.54, 0.84) * s_sun
		_queue_prop("sunflower_patch", "biome-sunflower-patch", _make_xform(Vector3(px, py - 0.08 - _slope_sink(loader, px, pz, 0.24), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


func _populate_geyser_basin(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_gey := _glb_norm_scale(loader, "biome-geyser-vent", 1.0)
	var s_b := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)
	for i in range(4):
		var ang := (float(i) / 4.0) * TAU + rng.randf_range(-0.3, 0.3)
		var rad := 0.25 if i == 0 else rng.randf_range(1.05, 1.85)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := (rng.randf_range(1.35, 1.70) if i == 0 else rng.randf_range(0.85, 1.15)) * s_gey
		_queue_prop("geyser_vent", "biome-geyser-vent", _make_xform(Vector3(px, py - 0.22 - _slope_sink(loader, px, pz, 0.55), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
	for _r in range(4):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.5, 2.3)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.18:
			_queue_prop("boulder_a", "biome-boulder-stylized-a", _make_xform(Vector3(px, py - 0.16 - _slope_sink(loader, px, pz, 0.35), pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.26, 0.42) * s_b)))


func _populate_basalt_cliffs(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_bas := _glb_norm_scale(loader, "biome-basalt-columns", 1.0)
	for i in range(6):
		var ang := (float(i) / 6.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := 0.25 if i == 0 else rng.randf_range(0.95, 2.05)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.90:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.22:
			continue
		var sc := (rng.randf_range(1.55, 2.05) if i < 2 else rng.randf_range(0.95, 1.40)) * s_bas
		_queue_prop("basalt_columns", "biome-basalt-columns", _make_xform(Vector3(px, py - 0.28 - _slope_sink(loader, px, pz, 0.65), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


func _populate_coral_reef_atoll(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_cor := _glb_norm_scale(loader, "biome-coral-reef-submerged", 1.0)
	var s_palm := _glb_norm_scale(loader, "biome-palm-curved", 1.0)
	for i in range(6):
		var ang := (float(i) / 6.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := rng.randf_range(0.55, 2.05)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var sc := rng.randf_range(0.58, 0.96) * s_cor
		_queue_prop("coral_reef", "biome-coral-reef-submerged", _make_xform(Vector3(px, WATER_Y - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
	for _p in range(3):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.55, 2.35)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.14:
			_queue_prop("palm_curved", "biome-palm-curved", _make_xform(Vector3(px, py - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.95, 1.35) * s_palm)))


func _populate_mangrove_delta(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_man := _glb_norm_scale(loader, "biome-mangrove-roots", 1.0)
	var s_reed := _glb_norm_scale(loader, "biome-cattail-reed", 1.0)
	for i in range(8):
		var ang := (float(i) / 8.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := rng.randf_range(0.45, 2.10)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		var sc := rng.randf_range(0.95, 1.42) * s_man
		_queue_prop("mangrove_roots", "biome-mangrove-roots", _make_xform(Vector3(px, maxf(py, WATER_Y - 0.04), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
	for _r in range(10):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.5, 2.2)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		_queue_prop("reed", "biome-cattail-reed", _make_xform(Vector3(px, maxf(py, WATER_Y) - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.44) * s_reed)), {"*": _mat_cache["reed"]})


func _populate_salt_flats(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_ba := _glb_norm_scale(loader, "biome-boulder-stylized-a", 1.0)
	for i in range(5):
		var ang := (float(i) / 5.0) * TAU + rng.randf_range(-0.3, 0.3)
		var rad := rng.randf_range(1.15, 2.15)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.22, 0.38) * s_ba
		_queue_prop("marble_rock", "biome-boulder-stylized-a", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.4, sc * 0.55, sc * 1.3)), {"*": _mat_cache["marble_rock"]})


func _populate_volcanic_caldera(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_vol := _glb_norm_scale(loader, "biome-volcano-layered", 1.0)
	var base_y := loader.terrain_height(cx, cz)
	var sc := rng.randf_range(3.9, 4.5) * s_vol
	_queue_prop("volcanic_caldera", "biome-volcano-layered", _make_xform(Vector3(cx, base_y - 0.35, cz), rng.randf_range(0.0, TAU), Vector3(sc * 1.28, sc, sc * 1.28)))
	var s_bas := _glb_norm_scale(loader, "biome-basalt-columns", 1.0)
	for i in range(4):
		var ang := (float(i) / 4.0) * TAU + rng.randf_range(-0.2, 0.2)
		var px := cx + cos(ang) * rng.randf_range(1.85, 2.45)
		var pz := cz + sin(ang) * rng.randf_range(1.85, 2.45)
		var py := loader.terrain_height(px, pz)
		if py > 0.24:
			_queue_prop("basalt_columns", "biome-basalt-columns", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.85, 1.25) * s_bas)))


func _populate_orchard_hillside(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	# Wave A: Mediterranean Gnarled Olive Trees mixed with blossom & fruit orchard grove!
	var s_olive := _glb_norm_scale(loader, "biome-olive-tree", 1.0)
	var s_oak := _glb_norm_scale(loader, "biome-oak-tree-a", 1.0)
	var s_fa := _glb_norm_scale(loader, "biome-wildflower-a", 1.0)
	var placed: Array[Vector2] = []
	for attempt in range(28):
		if placed.size() >= 8:
			break
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.35
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var too_close := false
		for p in placed:
			if Vector2(px - p.x, pz - p.y).length() < 0.95:
				too_close = true
				break
		if too_close or loader.distance_to_river(px, pz) < 0.85:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.18:
			continue
		placed.append(Vector2(px, pz))
		if placed.size() % 2 == 1:
			var sc_ol := rng.randf_range(0.95, 1.38) * s_olive
			_queue_prop("olive_tree", "biome-olive-tree", _make_xform(Vector3(px, py - 0.10 - _slope_sink(loader, px, pz, 0.28), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc_ol))
		else:
			var sc := rng.randf_range(0.84, 1.32) * s_oak
			var is_blossom := (placed.size() % 4 == 0)
			var leaf_mat: Variant = _mat_cache["cherry_leaf"] if is_blossom else _mat_cache["oak_leaf"]
			var batch_k := "cherry_0" if is_blossom else "oak_0"
			_queue_prop(batch_k, "biome-oak-tree-a", _make_xform(Vector3(px, py - 0.12 - _slope_sink(loader, px, pz, 0.30), pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": leaf_mat, "bark": _mat_cache["bark_oak"]})
	for _fl in range(14):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.35
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.16:
			_queue_prop("flower_warm", "biome-wildflower-a", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.18, 0.28) * s_fa)), {"*": _mat_cache["flower_warm"]})


func _populate_chalk_cliffs(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_chk := _glb_norm_scale(loader, "biome-chalk-cliff", 1.0)
	for i in range(4):
		var ang := (float(i) / 4.0) * TAU + rng.randf_range(-0.3, 0.3)
		var rad := 0.30 if i == 0 else rng.randf_range(1.10, 1.95)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.90:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.12:
			continue
		var sc := (rng.randf_range(1.55, 2.05) if i == 0 else rng.randf_range(0.95, 1.35)) * s_chk
		_queue_prop("chalk_cliff", "biome-chalk-cliff", _make_xform(Vector3(px, py - 0.30 - _slope_sink(loader, px, pz, 0.65), pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.15, sc, sc)))


# ---------------------------------------------------------------------------
# Civitas #126 — 12 Expanded Landscape-Field Archetypes & 8 New 3D Resources
# ---------------------------------------------------------------------------
func _populate_fjord_cliff(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_cliff := _glb_norm_scale(loader, "geology-coastal-cliff", 1.0)
	var s_pine := _glb_norm_scale(loader, "biome-pine-tree", 1.0)
	for i in range(3):
		var ang := (float(i) / 3.0) * TAU + rng.randf_range(-0.3, 0.3)
		var rad := 0.35 if i == 0 else rng.randf_range(1.15, 1.95)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py < 0.08:
			continue
		var sc := (rng.randf_range(1.75, 2.25) if i == 0 else rng.randf_range(1.10, 1.55)) * s_cliff
		_queue_prop("coastal_cliff", "geology-coastal-cliff", _make_xform(Vector3(px, py - 0.32 - _slope_sink(loader, px, pz, 0.55), pz), rng.randf_range(0.0, TAU), Vector3(sc * 1.15, sc, sc)), {"*": _mat_cache["geology_coast"]})
	for _p in range(5):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(1.0, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.32:
			var sc := rng.randf_range(0.82, 1.25) * s_pine
			_queue_prop("pine", "biome-pine-tree", _make_xform(Vector3(px, py - 0.10, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc), {"leaf": _mat_cache["pine_leaf"], "bark": _mat_cache["bark_pine"]})


func _populate_misty_moor(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_ht := _glb_norm_scale(loader, "biome-heather-tuft", 1.0)
	var s_reed := _glb_norm_scale(loader, "biome-cattail-reed", 1.0)
	var s_bm := _glb_norm_scale(loader, "biome-boulder-mossy", 1.0)
	for _i in range(10):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.35, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		if py > 0.08:
			_queue_prop("heather_tuft", "biome-heather-tuft", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.44) * s_ht)))
	for _r in range(12):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.30, 2.15)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		_queue_prop("reed", "biome-cattail-reed", _make_xform(Vector3(px, maxf(py, WATER_Y) - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.46) * s_reed)), {"*": _mat_cache["reed"]})
	for _b in range(3):
		var ang := rng.randf_range(0.0, TAU)
		var px := cx + cos(ang) * rng.randf_range(0.6, 1.8)
		var pz := cz + sin(ang) * rng.randf_range(0.6, 1.8)
		var py := loader.terrain_height(px, pz)
		if py > 0.06:
			_queue_prop("boulder_mossy", "biome-boulder-mossy", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.26, 0.42) * s_bm)))


func _populate_cypress_swamp(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_cyp := _glb_norm_scale(loader, "biome-cypress-swamp", 1.0)
	var s_reed := _glb_norm_scale(loader, "biome-cattail-reed", 1.0)
	for i in range(9):
		var ang := (float(i) / 9.0) * TAU + rng.randf_range(-0.25, 0.25)
		var rad := 0.30 if i == 0 else rng.randf_range(0.85, 2.25)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.80:
			continue
		var py := loader.terrain_height(px, pz)
		var sc := rng.randf_range(1.15, 1.65) * s_cyp
		_queue_prop("cypress_swamp", "biome-cypress-swamp", _make_xform(Vector3(px, maxf(py, WATER_Y - 0.04) - 0.06, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
	for _r in range(14):
		var ang := rng.randf_range(0.0, TAU)
		var rad := rng.randf_range(0.35, 2.20)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		var py := loader.terrain_height(px, pz)
		_queue_prop("reed", "biome-cattail-reed", _make_xform(Vector3(px, maxf(py, WATER_Y) - 0.02, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.28, 0.44) * s_reed)), {"*": _mat_cache["reed"]})


func _populate_heather_moor(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float, count: int) -> void:
	var s_ht := _glb_norm_scale(loader, "biome-heather-tuft", 1.0)
	var s_bm := _glb_norm_scale(loader, "biome-boulder-mossy", 1.0)
	for _i in range(count):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.35
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.78:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.14:
			continue
		var sc := rng.randf_range(0.30, 0.50) * s_ht
		_queue_prop("heather_tuft", "biome-heather-tuft", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
	for _b in range(2):
		var ang := rng.randf_range(0.0, TAU)
		var px := cx + cos(ang) * rng.randf_range(0.8, 1.9)
		var pz := cz + sin(ang) * rng.randf_range(0.8, 1.9)
		var py := loader.terrain_height(px, pz)
		if py > 0.18:
			_queue_prop("boulder_mossy", "biome-boulder-mossy", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.24, 0.38) * s_bm)))


func _populate_terraced_hills(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_tea := _glb_norm_scale(loader, "res-tea-terraces", 1.0)
	var pivot := Vector2(cx + 0.50, cz - 2.25)
	var row_radii: Array[float] = [1.05, 1.75, 2.45]
	for ri in range(row_radii.size()):
		var r_arc := row_radii[ri]
		var steps := 5 + ri * 2
		for si in range(steps):
			var t := float(si) / float(maxi(steps - 1, 1))
			var ang := lerpf(0.75, 2.38, t)
			var px := pivot.x + cos(ang) * r_arc
			var pz := pivot.y + sin(ang) * r_arc
			if Vector2(px - cx, pz - cz).length() > 2.35 or loader.distance_to_river(px, pz) < 0.80:
				continue
			var py := loader.terrain_height(px, pz)
			if py < 0.18:
				continue
			var sc := rng.randf_range(0.46, 0.62) * s_tea
			_queue_prop("res_tea_terraces", "res-tea-terraces", _make_xform(Vector3(px, py - 0.10 - _slope_sink(loader, px, pz, 0.28), pz), ang + PI * 0.5, Vector3.ONE * sc))


func _populate_ice_cavern(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_arch := _glb_norm_scale(loader, "biome-ice-arch", 1.0)
	var s_ice := _glb_norm_scale(loader, "biome-glacier-spire", 1.0)
	var base_y := loader.terrain_height(cx, cz)
	var sc_a := rng.randf_range(1.65, 2.05) * s_arch
	_queue_prop("ice_arch", "biome-ice-arch", _make_xform(Vector3(cx, base_y - 0.16 - _slope_sink(loader, cx, cz, 0.55), cz), rng.randf_range(0.0, TAU), Vector3.ONE * sc_a))
	for i in range(4):
		var ang := (float(i) / 4.0) * TAU + rng.randf_range(-0.3, 0.3)
		var px := cx + cos(ang) * rng.randf_range(1.35, 2.25)
		var pz := cz + sin(ang) * rng.randf_range(1.35, 2.25)
		var py := loader.terrain_height(px, pz)
		if py > 0.22:
			_queue_prop("glacier_spire", "biome-glacier-spire", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.48, 0.84) * s_ice)), {"*": _mat_cache["ice_spire"]})


func _populate_edelweiss_meadow(rng: RandomNumberGenerator, loader: BlueprintLoader, cx: float, cz: float) -> void:
	var s_ed := _glb_norm_scale(loader, "biome-edelweiss-alpine", 1.0)
	var s_bm := _glb_norm_scale(loader, "biome-boulder-mossy", 1.0)
	for _i in range(18):
		var ang := rng.randf_range(0.0, TAU)
		var rad := sqrt(rng.randf()) * 2.28
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if loader.distance_to_river(px, pz) < 0.78:
			continue
		var py := loader.terrain_height(px, pz)
		if py < 0.18:
			continue
		var sc := rng.randf_range(0.28, 0.44) * s_ed
		_queue_prop("edelweiss_alpine", "biome-edelweiss-alpine", _make_xform(Vector3(px, py - 0.04, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))
	for _b in range(3):
		var ang := rng.randf_range(0.0, TAU)
		var px := cx + cos(ang) * rng.randf_range(0.9, 2.1)
		var pz := cz + sin(ang) * rng.randf_range(0.9, 2.1)
		var py := loader.terrain_height(px, pz)
		if py > 0.22:
			_queue_prop("boulder_mossy", "biome-boulder-mossy", _make_xform(Vector3(px, py - 0.08, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.26, 0.44) * s_bm)))


func _populate_tile_resource(rng: RandomNumberGenerator, loader: BlueprintLoader, tile: Dictionary, skip_biome_dedup: bool = false) -> void:
	var res: String = str(tile.get("resource", "none"))
	if res == "none" or res.is_empty():
		return
	var biome: String = "" if skip_biome_dedup else str(tile.get("biome", ""))
	var cx := float(tile["cx"])
	var cz := float(tile["cz"])

	if res == "fishShoal" or res == "tuna" or res == "crabs":
		# Handled as animated living coastal/marine wildlife in _spawn_living_wildlife()!
		return

	# Dedicated composite resources (skip only if standard biome already drew the exact same visual!)
	if res == "marble":
		if biome != "marbleOutcrop":
			_populate_marble_outcrop(rng, loader, cx, cz)
		return
	if res == "wine" or res == "wildWine":
		if biome != "wineHills" and biome != "wildflowerMeadow" and biome != "orchardHillside":
			_populate_curved_vineyard_terraces(rng, loader, cx, cz)
		return
	if res == "horses":
		var s_horse := _glb_norm_scale(loader, "wildlife-horse", 1.0)
		for hi in range(3):
			var ang_h := (float(hi) / 3.0) * TAU + rng.randf_range(-0.35, 0.35)
			var rad_h := 0.45 if hi == 0 else rng.randf_range(0.85, 1.45)
			var hx := cx + cos(ang_h) * rad_h
			var hz := cz + sin(ang_h) * rad_h
			var hy := loader.terrain_height(hx, hz)
			if hy > 0.08:
				var hs := rng.randf_range(0.78, 0.96) * s_horse
				_queue_prop("res_horses", "wildlife-horse", _make_xform(Vector3(hx, hy - 0.02, hz), rng.randf_range(0.0, TAU), Vector3.ONE * hs))
		return

	var res_asset := ""
	var batch_key := ""
	var target_h := 0.88
	var count := 4
	var is_water_level := false
	match res:
		"wildWheat":
			if biome == "goldenWheat":
				return
			# Dedicated ultra-light single-mesh Golden Wheat Sheaf GLB (220 tris, 49x lighter than wheat_stalk_clump!)
			res_asset = "res-wheat-sheaf"
			batch_key = "res_wheat_sheaf"
			target_h = 0.95
			count = 4
		"gold", "goldOre":
			if biome == "goldHill":
				return
			res_asset = "res-gold-vein"
			batch_key = "res_gold_vein"
			target_h = 0.98
			count = 4
		"silver":
			res_asset = "res-silver-vein"
			batch_key = "res_silver_vein"
			target_h = 0.96
			count = 4
		"copper", "copperIron":
			if biome == "copperCrag":
				return
			res_asset = "res-copper-vein"
			batch_key = "res_copper_vein"
			target_h = 0.94
			count = 4
		"coal":
			res_asset = "res-coal-seam"
			batch_key = "res_coal_seam"
			target_h = 0.90
			count = 4
		"oil":
			res_asset = "res-oil-seep"
			batch_key = "res_oil_seep"
			target_h = 0.56
			count = 4
		"diamonds":
			res_asset = "res-diamond-crystal"
			batch_key = "res_diamond_crystal"
			target_h = 1.02
			count = 4
		"cotton":
			res_asset = "res-cotton-bolls"
			batch_key = "res_cotton_bolls"
			target_h = 0.78
			count = 5
		"pearls":
			res_asset = "res-pearl-oysters"
			batch_key = "res_pearl_oysters"
			target_h = 0.72
			count = 5
			is_water_level = true
		"coralFish":
			# Distinct marine fish-shoal asset (visually distinct from pearls!)
			if biome == "coralLagoon":
				return
			res_asset = "res-fish-shoal"
			batch_key = "res_coral_fish"
			target_h = 0.80
			count = 4
			is_water_level = true
		"amber":
			res_asset = "res-amber-resin"
			batch_key = "res_amber_resin"
			target_h = 0.74
			count = 4
		"spices":
			res_asset = "res-spice-blossoms"
			batch_key = "res_spice_blossoms"
			target_h = 0.82
			count = 5
		"jade":
			res_asset = "res-jade-outcrop"
			batch_key = "res_jade_outcrop"
			target_h = 0.96
			count = 4
		"tea":
			res_asset = "res-tea-terraces"
			batch_key = "res_tea_terraces"
			target_h = 0.72
			count = 4
		"coffee":
			res_asset = "res-coffee-shrubs"
			batch_key = "res_coffee_shrubs"
			target_h = 0.84
			count = 4
		"cocoa":
			res_asset = "res-cocoa-pods"
			batch_key = "res_cocoa_pods"
			target_h = 0.96
			count = 4
		"silk":
			res_asset = "res-silk-cocoons"
			batch_key = "res_silk_cocoons"
			target_h = 0.88
			count = 4
		"ivory":
			res_asset = "res-ivory-tusks"
			batch_key = "res_ivory_tusks"
			target_h = 0.88
			count = 3
		"salt":
			res_asset = "res-salt-crystals"
			batch_key = "res_salt_crystals"
			target_h = 0.86
			count = 5
		"obsidian":
			res_asset = "res-obsidian-spires"
			batch_key = "res_obsidian_spires"
			target_h = 1.06
			count = 4
		"truffles":
			res_asset = "res-truffle-mounds"
			batch_key = "res_truffle_mounds"
			target_h = 0.62
			count = 5
		# Temporary Earth mineral/flora placeholders for exotic exoplanet resources (dedicated exo-GLBs planned in next art wave)
		"exo_cryonite":
			res_asset = "res-diamond-crystal"
			batch_key = "res_diamond_crystal"
			target_h = 1.06
			count = 4
		"exo_aether":
			res_asset = "res-obsidian-spires"
			batch_key = "res_obsidian_spires"
			target_h = 1.08
			count = 4
		"exo_solarite":
			res_asset = "res-amber-resin"
			batch_key = "res_amber_resin"
			target_h = 0.86
			count = 4
		"exo_titanium":
			res_asset = "res-silver-vein"
			batch_key = "res_silver_vein"
			target_h = 0.96
			count = 4
		"exo_xenolith":
			res_asset = "res-jade-outcrop"
			batch_key = "res_jade_outcrop"
			target_h = 0.98
			count = 4
		"exo_biolum":
			res_asset = "res-spice-blossoms"
			batch_key = "res_spice_blossoms"
			target_h = 0.88
			count = 5
		"honey":
			# Warm golden-amber wildflower honey clusters (distinct from res-wheat-sheaf!)
			var s_fa := _glb_norm_scale(loader, "biome-wildflower-a", 1.0)
			for i in range(8):
				var ang := (float(i) / 8.0) * TAU + rng.randf_range(-0.2, 0.2)
				var px := cx + cos(ang) * rng.randf_range(0.30, 1.45)
				var pz := cz + sin(ang) * rng.randf_range(0.30, 1.45)
				var py := loader.terrain_height(px, pz)
				if py > 0.10:
					_queue_prop("flower_warm", "biome-wildflower-a", _make_xform(Vector3(px, py - 0.01, pz), rng.randf_range(0.0, TAU), Vector3.ONE * (rng.randf_range(0.34, 0.46) * s_fa)), {"*": _mat_cache["flower_warm"]})
			return
		_:
			return

	var is_airless_or_dry := loader.is_mars() or loader.is_moon()
	var norm_s := _glb_norm_scale(loader, res_asset, 1.0)
	for i in range(count):
		var ang := (float(i) / float(count)) * TAU + rng.randf_range(-0.35, 0.35)
		var rad := 0.35 if i == 0 else rng.randf_range(0.78, 1.65)
		var px := cx + cos(ang) * rad
		var pz := cz + sin(ang) * rad
		if not is_water_level and not is_airless_or_dry and loader.distance_to_river(px, pz) < 0.75:
			continue
		var py := loader.terrain_height(px, pz)
		var res_sink := (0.09 if (res == "cotton" or res == "spices") else 0.18) + _slope_sink(loader, px, pz, 0.42)
		var y_pos := maxf(py, WATER_Y + 0.02) if is_water_level else (py - res_sink)
		if (not is_water_level) and (not is_airless_or_dry) and py < 0.12:
			continue
		var sc := rng.randf_range(target_h * 0.82, target_h * 1.18) * norm_s
		_queue_prop(batch_key, res_asset, _make_xform(Vector3(px, y_pos, pz), rng.randf_range(0.0, TAU), Vector3.ONE * sc))


# ---------------------------------------------------------------------------
# GPU MultiMeshInstance3D Batching with Exact AABB Height Measurement
# ---------------------------------------------------------------------------
func _extract_glb_parts(loader: BlueprintLoader, asset_id: String) -> Array:
	var res_path := loader.resolve_asset(asset_id)
	if res_path.is_empty():
		return []
	if _glb_parts_cache.has(res_path):
		return _glb_parts_cache[res_path]
	var gltf := GLTFDocument.new()
	var state := GLTFState.new()
	var abs_path := ProjectSettings.globalize_path(res_path)
	var parts: Array = []
	if gltf.append_from_file(abs_path, state) == OK:
		var root := gltf.generate_scene(state)
		_collect_meshes(root, Transform3D.IDENTITY, parts)
		var min_y := 9999.0
		var max_y := -9999.0
		for p in parts:
			var aabb: AABB = p["mesh"].get_aabb()
			var xf: Transform3D = p["local_xf"]
			for ci in range(8):
				var c := xf * aabb.get_endpoint(ci)
				min_y = minf(min_y, c.y)
				max_y = maxf(max_y, c.y)
		var total_h := maxf(max_y - min_y, 0.05)
		for p in parts:
			p["total_h"] = total_h
			p["min_y"] = min_y
		root.free()
		if parts.is_empty():
			loader.record_asset_failure("[MiniatureWorldPropsLayer] Imported GLB '%s' (%s) contained zero meshes." % [asset_id, res_path])
	else:
		loader.record_asset_failure("[MiniatureWorldPropsLayer] Failed to import required GLB for '%s': %s" % [asset_id, res_path])
	_glb_parts_cache[res_path] = parts
	return parts


func _collect_meshes(node: Node, parent_xf: Transform3D, out_parts: Array) -> void:
	var cur_xf := parent_xf
	if node is Node3D:
		cur_xf = parent_xf * (node as Node3D).transform
	if node is MeshInstance3D:
		var mi := node as MeshInstance3D
		if mi.mesh != null:
			out_parts.append({
				"mesh": mi.mesh,
				"name": mi.name.to_lower(),
				"local_xf": cur_xf,
			})
	for child in node.get_children():
		_collect_meshes(child, cur_xf, out_parts)


func _flush_multimeshes(parent: Node3D, loader: BlueprintLoader) -> void:
	var container := Node3D.new()
	container.name = "MiniatureWorldMultiMeshes"
	parent.add_child(container)

	var is_huge_map: bool = loader.tiles.size() >= 1500
	var is_epic_map: bool = loader.tiles.size() >= 6000
	for batch_key in _batches.keys():
		var batch: Dictionary = _batches[batch_key]
		var transforms: Array = batch["transforms"]
		if transforms.is_empty():
			continue
		var parts := _extract_glb_parts(loader, batch["asset_id"])
		var mat_map: Dictionary = batch["mat_map"]
		var bk_low: String = str(batch_key).to_lower()
		var is_subpixel_clutter: bool = bk_low.contains("pebble") or bk_low.contains("fern") or bk_low.contains("reed") or bk_low.contains("mushroom") or bk_low.contains("lily") or bk_low.contains("grass")
		var is_meadow_clutter: bool = bk_low.contains("flower") or bk_low.contains("wheat") or bk_low.contains("bush") or bk_low.contains("shrub") or bk_low.contains("vine")
		var is_mid_clutter: bool = bk_low.contains("rock") or bk_low.contains("boulder") or bk_low.contains("stump") or bk_low.contains("cactus")
		var is_foliage_tree: bool = bk_low.contains("tree") or bk_low.contains("oak") or bk_low.contains("birch") or bk_low.contains("pine") or bk_low.contains("palm") or bk_low.contains("cherry") or bk_low.contains("maple") or bk_low.contains("jungle") or bk_low.contains("bamboo") or bk_low.contains("acacia") or bk_low.contains("cedar") or bk_low.contains("willow") or bk_low.contains("cypress") or bk_low.contains("olive") or bk_low.contains("baobab") or bk_low.contains("savanna")
		var disable_shadow: bool = NO_SHADOW_BATCH_KEYS.has(batch_key) or is_subpixel_clutter or is_meadow_clutter or (is_huge_map and is_mid_clutter) or (is_epic_map and is_foliage_tree)

		# Spatial 4x2 Chunking on epic 192x108 worlds: restores hardware frustum culling &
		# visibility_range_end distance culling while keeping draw calls lean (< 280)!
		var chunk_lists: Array = []
		if is_epic_map and transforms.size() >= 450:
			var span_x: float = maxf(loader.max_x - loader.min_x, 1.0)
			var span_z: float = maxf(loader.max_z - loader.min_z, 1.0)
			var buckets: Dictionary = {}
			for xf in transforms:
				var pos: Vector3 = (xf as Transform3D).origin
				var bx: int = clampi(int(((pos.x - loader.min_x) / span_x) * 4.0), 0, 3)
				var bz: int = clampi(int(((pos.z - loader.min_z) / span_z) * 2.0), 0, 1)
				var bkey: int = bz * 4 + bx
				if not buckets.has(bkey):
					buckets[bkey] = []
				(buckets[bkey] as Array).append(xf)
			for b_arr in buckets.values():
				chunk_lists.append(b_arr)
		else:
			chunk_lists.append(transforms)

		for part_idx in range(parts.size()):
			var part: Dictionary = parts[part_idx]
			var mesh: Mesh = part["mesh"]
			var pname: String = part["name"]
			var local_xf: Transform3D = part["local_xf"]

			var chosen_mat: Material = null
			if mat_map.has("*"):
				chosen_mat = mat_map["*"]
			elif (pname.contains("leaf") or pname.contains("canopy") or pname.contains("crown") or pname.contains("foliage") or pname.contains("needle")) and mat_map.has("leaf"):
				chosen_mat = mat_map["leaf"]
			elif (pname.contains("trunk") or pname.contains("bark") or pname.contains("stem") or pname.contains("wood")) and mat_map.has("bark"):
				chosen_mat = mat_map["bark"]
			else:
				_enable_mesh_vertex_colors(mesh)

			for c_idx in range(chunk_lists.size()):
				var c_xfs: Array = chunk_lists[c_idx]
				var mm := MultiMesh.new()
				mm.transform_format = MultiMesh.TRANSFORM_3D
				mm.mesh = mesh
				mm.instance_count = c_xfs.size()
				for i in range(c_xfs.size()):
					mm.set_instance_transform(i, c_xfs[i] * local_xf)

				var mmi := MultiMeshInstance3D.new()
				mmi.name = "MM_%s_%d_c%d" % [batch_key, part_idx, c_idx]
				mmi.multimesh = mm
				if disable_shadow:
					mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
					# Wave C: Register epic-map foliage chunks for dynamic close-range contact shadows!
					if is_epic_map and is_foliage_tree and not c_xfs.is_empty():
						var sum_p := Vector3.ZERO
						for xf_c in c_xfs:
							sum_p += (xf_c as Transform3D).origin
						_shadow_chunks.append({
							"mmi": mmi,
							"center": sum_p / float(c_xfs.size()),
							"casting": false,
						})

				if is_subpixel_clutter:
					mmi.visibility_range_end = 95.0 if is_epic_map else (110.0 if is_huge_map else 165.0)
					mmi.visibility_range_end_margin = 16.0
					mmi.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
				elif is_meadow_clutter:
					mmi.visibility_range_end = 195.0 if is_epic_map else (265.0 if is_huge_map else 220.0)
					mmi.visibility_range_end_margin = 28.0
					mmi.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
				elif is_mid_clutter:
					mmi.visibility_range_end = 175.0 if is_epic_map else (220.0 if is_huge_map else 260.0)
					mmi.visibility_range_end_margin = 25.0
					mmi.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF

				if chosen_mat != null:
					mmi.material_override = chosen_mat
				container.add_child(mmi)


func _enable_mesh_vertex_colors(mesh: Mesh) -> void:
	if mesh == null:
		return
	for surf_idx in range(mesh.get_surface_count()):
		var arrays := mesh.surface_get_arrays(surf_idx)
		if arrays.size() <= Mesh.ARRAY_COLOR or arrays[Mesh.ARRAY_COLOR] == null:
			continue
		var surf_mat := mesh.surface_get_material(surf_idx)
		if surf_mat is BaseMaterial3D:
			var bm := surf_mat as BaseMaterial3D
			if bm.albedo_texture == null:
				bm.vertex_color_use_as_albedo = true


# ---------------------------------------------------------------------------
# Living Wildlife (GPU MultiMesh-Batched): Articulated GPU Shader + Obstacle Avoidance!
# ---------------------------------------------------------------------------
func _eval_behavior_activity(elapsed_time: float, phase: float, walk_dur: float, pause_dur: float) -> float:
	# Smooth deterministic multi-part behavior cycle: active stride/hop/dart (1.0) <-> calm graze/sit/hover (0.0)
	var period := maxf(walk_dur + pause_dur, 1.0)
	var local_t := fposmod(elapsed_time + phase * 1.9, period)
	var fade := 0.55
	if local_t < walk_dur:
		var ramp_in := smoothstep(0.0, fade, local_t)
		var ramp_out := 1.0 - smoothstep(walk_dur - fade, walk_dur, local_t)
		return clampf(minf(ramp_in, ramp_out), 0.0, 1.0)
	return 0.0


func _make_wildlife_anim_mat(anim_mode: int, roughness: float = 0.60, metallic: float = 0.0, emission: float = 0.0, anim_amp: float = 1.0) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/wegC_wildlife_anim.gdshader")
	mat.set_shader_parameter("anim_mode", anim_mode)
	mat.set_shader_parameter("anim_amp", anim_amp)
	mat.set_shader_parameter("roughness_val", roughness)
	mat.set_shader_parameter("metallic_val", metallic)
	mat.set_shader_parameter("emission_strength", emission)
	_wildlife_anim_mats.append(mat)
	return mat


func _build_wildlife_multimeshes(
	container: Node3D,
	prefix: String,
	parts: Array,
	count: int,
	anim_mat: ShaderMaterial = null,
	custom_data_list: Array[Color] = []
) -> Array[Dictionary]:
	var result: Array[Dictionary] = []
	if count <= 0 or parts.is_empty():
		return result
	var use_custom := (anim_mat != null and custom_data_list.size() >= count)
	for p_idx in range(parts.size()):
		var part: Dictionary = parts[p_idx]
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		if use_custom:
			mm.use_custom_data = true
		mm.mesh = part["mesh"]
		_enable_mesh_vertex_colors(mm.mesh)
		mm.instance_count = count
		if use_custom:
			for ci in range(count):
				mm.set_instance_custom_data(ci, custom_data_list[ci])
		var mmi := MultiMeshInstance3D.new()
		mmi.name = "MM_%s_%d" % [prefix, p_idx]
		mmi.multimesh = mm
		if anim_mat != null:
			mmi.material_override = anim_mat
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		# Keep wildlife clearly visible at close & mid-zoom (240m on huge 192x124 Earth!)
		var pf_low := prefix.to_lower()
		var huge_wildlife_cull: bool = _loader_ref != null and _loader_ref.tiles.size() >= 1500
		if not (pf_low.contains("whale") or pf_low.contains("bird") or pf_low.contains("dolphin")):
			mmi.visibility_range_end = 240.0 if huge_wildlife_cull else 165.0
			mmi.visibility_range_end_margin = 30.0
			mmi.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
		container.add_child(mmi)
		result.append({"mm": mm, "local_xf": part["local_xf"]})
	return result


func _spawn_living_wildlife(parent: Node3D, loader: BlueprintLoader) -> void:
	if loader.is_mars() or loader.is_moon() or loader.is_europa() or loader.is_titan():
		return
	var container := Node3D.new()
	container.name = "LivingWildlife"
	parent.add_child(container)

	# 1. Soaring Alpine Birds over every Alpine Mountain Peak!
	var bird_parts := _extract_glb_parts(loader, "wildlife-alpine-bird")
	var bird_idx := 0
	if not bird_parts.is_empty():
		var bird_stride: int = maxi(1, loader.tiles.size() / 1600)
		var b_tile_seen: int = 0
		for tile in loader.tiles:
			if tile["biome"] != "alpineMountain":
				continue
			b_tile_seen += 1
			if (b_tile_seen % bird_stride) != 0 or _bird_orbits.size() >= 48:
				continue
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			var count_per_peak := 2 if loader.width >= 40 else (3 if loader.width >= 10 else 7)
			for i in range(count_per_peak):
				if _bird_orbits.size() >= 48:
					break
				_bird_orbits.append({
					"center": Vector3(cx + (float(i % 3) - 1.0) * 1.8, 6.2 + float(bird_idx % 3) * 0.95, cz + 0.4),
					"scale": 0.42 + float(bird_idx % 3) * 0.08,
					"rx": 2.8 + float(bird_idx % 4) * 0.85,
					"rz": 2.0 + float(bird_idx % 3) * 0.65,
					"speed": 0.40 + float(bird_idx % 3) * 0.11,
					"phase": float(bird_idx) * 1.15,
				})
				bird_idx += 1
		_bird_mms = _build_wildlife_multimeshes(container, "AlpineBird", bird_parts, _bird_orbits.size())

	# 2. Cute White Ducks on EVERY Crystal Pond (calmly spaced: 2 per pond!)
	var duck_parts := _extract_glb_parts(loader, "wildlife-pond-duck")
	var duck_idx := 0
	if not duck_parts.is_empty():
		for tile in loader.tiles:
			if tile["biome"] != "crystalPond" or _duck_orbits.size() >= 36:
				continue
			var px := float(tile["cx"])
			var pz := float(tile["cz"])
			for i in range(2):
				_duck_orbits.append({
					"center": Vector3(px + (float(i) - 0.5) * 0.92, WATER_Y, pz + (float(i) - 0.5) * 0.62),
					"scale": 0.38 + float(i % 2) * 0.06,
					"radius": 0.48 + float(i) * 0.18,
					"speed": 0.34 + float(i % 2) * 0.10,
					"phase": float(duck_idx) * 1.5,
				})
				duck_idx += 1
		_duck_mms = _build_wildlife_multimeshes(container, "PondDuck", duck_parts, _duck_orbits.size())

	# 3. Hopping Bunnies on Sunlit Wildflower & Lavender Meadows (calmer 1 per hex + hop/sit-up behavior!)
	var tile_animal_counts: Dictionary = {} # Vector2i(q, r) -> int (strict cap <= 2 animals per hex!)
	if loader.width >= 10:
		var bunny_parts := _extract_glb_parts(loader, "wildlife-meadow-bunny")
		var bunny_idx := 0
		var max_bunnies := 22 if loader.width >= 20 else 10
		var rng := RandomNumberGenerator.new()
		rng.seed = 2026115
		if not bunny_parts.is_empty():
			for tile in loader.tiles:
				if bool(tile.get("is_forest", false)):
					continue
				if tile["biome"] != "wildflowerMeadow" and tile["biome"] != "lavenderMeadow":
					continue
				if bunny_idx >= max_bunnies:
					break
				var qr := Vector2i(int(tile["q"]), int(tile["r"]))
				var mx := float(tile["cx"])
				var mz := float(tile["cz"])
				var clear_pt := _find_clear_land_point(loader, mx, mz, 1.55, 0.22, rng, 0.18, true)
				if is_nan(clear_pt.x):
					continue
				var start_pos := Vector2(clear_pt.x, clear_pt.z)
				var hd := rng.randf_range(0.0, TAU)
				var ag := {
					"center": clear_pt,
					"home": start_pos,
					"pos": start_pos,
					"target": start_pos,
					"heading": hd,
					"patrol_r": rng.randf_range(0.65, 1.15),
					"move_speed": rng.randf_range(0.32, 0.50),
					"animal_r": 0.20,
					"scale": rng.randf_range(0.62, 0.80),
					"phase": float(bunny_idx) * 1.37,
					"walk_dur": rng.randf_range(3.6, 5.2),
					"pause_dur": rng.randf_range(2.6, 4.0),
					"waypoint_seed": float(bunny_idx) * 1.91,
				}
				ag["target"] = _pick_next_land_target(ag, 0.14, true)
				_bunny_hops.append(ag)
				tile_animal_counts[qr] = int(tile_animal_counts.get(qr, 0)) + 1
				bunny_idx += 1
			_bunny_mms = _build_wildlife_multimeshes(container, "MeadowBunny", bunny_parts, _bunny_hops.size())

	# 4. Graceful Swirling 12-Fish Schools & Deep-Sea Tuna Schools with GPU Tail-Swim Animation!
	var fish_parts := _extract_glb_parts(loader, "res-fish-shoal")
	var fish_custom: Array[Color] = []
	if not fish_parts.is_empty():
		var s_fish := _glb_norm_scale(loader, "res-fish-shoal", 0.34)
		var f_rng := RandomNumberGenerator.new()
		f_rng.seed = loader.seed_value + 4411
		for tile in loader.tiles:
			if str(tile.get("resource", "")) != "fishShoal" or _fish_orbits.size() >= 180:
				continue
			var fx := float(tile["cx"])
			var fz := float(tile["cz"])
			var valid_orbit := _resolve_strict_water_orbit(loader, fx, fz, 1.35, -0.35, 0.55)
			if valid_orbit.is_empty():
				continue
			var base_c := Vector3(float(valid_orbit["cx"]), WATER_Y, float(valid_orbit["cz"]))
			var base_r := float(valid_orbit["radius"])
			var dir_s := 1.0 if (f_rng.randf() > 0.5) else -1.0
			for i in range(12):
				var ph := (float(i) / 12.0) * TAU + f_rng.randf_range(-0.22, 0.22)
				var r_ind := base_r * f_rng.randf_range(0.45, 1.05)
				var spd := f_rng.randf_range(0.48, 0.66) * dir_s
				_fish_orbits.append({
					"center": base_c + Vector3(f_rng.randf_range(-0.25, 0.25), 0.0, f_rng.randf_range(-0.25, 0.25)),
					"scale": s_fish * f_rng.randf_range(0.75, 1.18),
					"radius": r_ind,
					"speed": spd,
					"phase": ph,
					"depth_off": f_rng.randf_range(-0.14, -0.02),
					"can_leap": (i % 4 == 0),
				})
				fish_custom.append(Color(ph, f_rng.randf_range(7.5, 10.5), 1.0, 1.0))
		if not _fish_orbits.is_empty():
			var fish_mat := _make_wildlife_anim_mat(3, 0.24, 0.18, 0.04, 1.15)
			_fish_mms = _build_wildlife_multimeshes(container, "FishShoal", fish_parts, _fish_orbits.size(), fish_mat, fish_custom)

	var tuna_parts := _extract_glb_parts(loader, "res-tuna-school")
	var tuna_custom: Array[Color] = []
	if not tuna_parts.is_empty():
		var s_tuna := _glb_norm_scale(loader, "res-tuna-school", 0.44)
		var t_rng := RandomNumberGenerator.new()
		t_rng.seed = loader.seed_value + 4499
		for tile in loader.tiles:
			if str(tile.get("resource", "")) != "tuna" or _tuna_orbits.size() >= 120:
				continue
			var tx := float(tile["cx"])
			var tz := float(tile["cz"])
			var valid_orbit := _resolve_strict_water_orbit(loader, tx, tz, 1.55, -0.38, 0.65)
			if valid_orbit.is_empty():
				continue
			var base_c := Vector3(float(valid_orbit["cx"]), WATER_Y, float(valid_orbit["cz"]))
			var base_r := float(valid_orbit["radius"])
			var dir_s := 1.0 if (t_rng.randf() > 0.5) else -1.0
			for i in range(9):
				var ph := (float(i) / 9.0) * TAU + t_rng.randf_range(-0.20, 0.20)
				_tuna_orbits.append({
					"center": base_c + Vector3(t_rng.randf_range(-0.25, 0.25), 0.0, t_rng.randf_range(-0.25, 0.25)),
					"scale": s_tuna * t_rng.randf_range(0.82, 1.18),
					"radius": base_r * t_rng.randf_range(0.55, 1.05),
					"speed": t_rng.randf_range(0.52, 0.70) * dir_s,
					"phase": ph,
					"depth_off": t_rng.randf_range(-0.16, -0.03),
					"can_leap": (i % 3 == 0),
				})
				tuna_custom.append(Color(ph, t_rng.randf_range(6.5, 9.0), 1.0, 1.0))
		if not _tuna_orbits.is_empty():
			var tuna_mat := _make_wildlife_anim_mat(3, 0.22, 0.22, 0.04, 1.10)
			_tuna_mms = _build_wildlife_multimeshes(container, "TunaSchool", tuna_parts, _tuna_orbits.size(), tuna_mat, tuna_custom)

	# 5. Living Animal, Insect & Arachnid Kingdom (Calmer 1-2 per hex + Multi-Part Behavior Cycles!)
	_spawn_kingdom_wildlife(container, loader, tile_animal_counts)

	# 6. Civitas #126 — 4 New Living Micro-Animation Layers (< 4 extra draw calls total!):
	#    a) Fluttering Meadow Butterflies (Day only, figure-8 arcs over wildflower/lavender/heather/edelweiss!)
	#    b) Wheeling Coastal Seagulls (wide banking thermals over coastal bays, fjords & coral/shell lagoons!)
	#    c) Expanding Leaping Fish & Breaching Whale Splash Rings (1 MultiMesh!)
	#    d) Shimmering Thermal Spring Bubbles & Geyser Pulse Rings (1 MultiMesh!)
	_spawn_scaling_126_animations(container, loader)

	# Initialize frame-0 transforms so wildlife is positioned immediately on first render
	update(0.0, true)


func _spawn_kingdom_wildlife(container: Node3D, loader: BlueprintLoader, tile_animal_counts: Dictionary) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = loader.seed_value + 11907
	var is_24 := loader.width >= 20

	# Species table with GPU anim_mode + calmer 1-2 per-hex cap + multi-part behavior cycles:
	# anim_mode: 0=Quadruped, 1=Winged/Dragonfly, 2=Snake, 3=Whale, 4=Spider/Scorpion, 5=Penguin, 6=Frog
	var species_specs := [
		# --- 11 Large & Medium Hero Wildlife ---
		{
			"id": "wildlife-lion", "prefix": "AnimalLion", "motion": "walk", "anim_mode": 0,
			"rough": 0.62, "metal": 0.0, "emit": 0.0, "anim_amp": 1.0, "animal_r": 0.34,
			"biomes": ["acaciaSavanna"], "target_h": 0.78, "per_tile": 1, "max_total": 12 if is_24 else 3,
			"r_min": 0.85, "r_max": 1.45, "spd_min": 0.30, "spd_max": 0.48, "gait_freq": 4.8, "gait_amp": 0.018,
			"walk_min": 4.2, "walk_max": 6.0, "pause_min": 2.8, "pause_max": 4.2,
		},
		{
			"id": "wildlife-elephant", "prefix": "AnimalElephant", "motion": "walk", "anim_mode": 0,
			"rough": 0.68, "metal": 0.0, "emit": 0.0, "anim_amp": 0.82, "animal_r": 0.44,
			"biomes": ["acaciaSavanna"], "target_h": 0.95, "per_tile": 1, "max_total": 10 if is_24 else 3,
			"r_min": 0.65, "r_max": 1.15, "spd_min": 0.18, "spd_max": 0.28, "gait_freq": 3.0, "gait_amp": 0.015,
			"walk_min": 4.5, "walk_max": 6.5, "pause_min": 3.0, "pause_max": 4.5,
		},
		{
			"id": "wildlife-giraffe", "prefix": "AnimalGiraffe", "motion": "walk", "anim_mode": 0,
			"rough": 0.60, "metal": 0.0, "emit": 0.0, "anim_amp": 0.78, "animal_r": 0.36,
			"biomes": ["acaciaSavanna"], "target_h": 1.32, "per_tile": 1, "max_total": 10 if is_24 else 3,
			"r_min": 0.70, "r_max": 1.25, "spd_min": 0.20, "spd_max": 0.32, "gait_freq": 3.2, "gait_amp": 0.014,
			"walk_min": 4.4, "walk_max": 6.4, "pause_min": 3.0, "pause_max": 4.6,
		},
		{
			"id": "wildlife-bison", "prefix": "AnimalBison", "motion": "walk", "anim_mode": 0,
			"rough": 0.72, "metal": 0.0, "emit": 0.0, "anim_amp": 0.88, "animal_r": 0.38,
			"biomes": ["goldenWheat", "sunflowerMeadow", "cottonPlains"], "target_h": 0.86, "per_tile": 1, "max_total": 12 if is_24 else 3,
			"r_min": 0.75, "r_max": 1.35, "spd_min": 0.22, "spd_max": 0.36, "gait_freq": 3.6, "gait_amp": 0.016,
			"walk_min": 4.5, "walk_max": 6.2, "pause_min": 2.8, "pause_max": 4.2,
		},
		{
			"id": "wildlife-polar-bear", "prefix": "AnimalPolarBear", "motion": "walk", "anim_mode": 0,
			"rough": 0.62, "metal": 0.0, "emit": 0.0, "anim_amp": 0.84, "animal_r": 0.38,
			"biomes": ["snowGlacier", "glacialLake"], "target_h": 0.82, "per_tile": 1, "max_total": 10 if is_24 else 3,
			"r_min": 0.65, "r_max": 1.15, "spd_min": 0.20, "spd_max": 0.34, "gait_freq": 3.4, "gait_amp": 0.015,
			"walk_min": 4.4, "walk_max": 6.2, "pause_min": 2.8, "pause_max": 4.4,
		},
		{
			"id": "wildlife-horse", "prefix": "AnimalHorse", "motion": "walk", "anim_mode": 0,
			"rough": 0.56, "metal": 0.0, "emit": 0.0, "anim_amp": 1.15, "animal_r": 0.36,
			"biomes": ["wildflowerMeadow", "sunflowerMeadow", "cottonPlains", "goldenWheat"], "target_h": 0.88, "per_tile": 2, "max_total": 16 if is_24 else 4,
			"r_min": 0.95, "r_max": 1.55, "spd_min": 0.44, "spd_max": 0.66, "gait_freq": 6.2, "gait_amp": 0.024,
			"walk_min": 4.2, "walk_max": 6.0, "pause_min": 2.6, "pause_max": 4.0,
		},
		{
			"id": "wildlife-deer", "prefix": "AnimalDeer", "motion": "walk", "anim_mode": 0,
			"rough": 0.60, "metal": 0.0, "emit": 0.0, "anim_amp": 1.05, "animal_r": 0.30,
			"biomes": ["wildflowerMeadow", "lavenderMeadow", "sunflowerMeadow"], "target_h": 0.84, "per_tile": 1, "max_total": 16 if is_24 else 4,
			"r_min": 0.65, "r_max": 1.15, "spd_min": 0.34, "spd_max": 0.52, "gait_freq": 5.4, "gait_amp": 0.020,
			"walk_min": 4.0, "walk_max": 5.8, "pause_min": 2.6, "pause_max": 4.0,
		},
		{
			"id": "wildlife-bear", "prefix": "AnimalBear", "motion": "walk", "anim_mode": 0,
			"rough": 0.68, "metal": 0.0, "emit": 0.0, "anim_amp": 0.85, "animal_r": 0.38,
			"biomes": ["glacialLake", "snowGlacier", "rockyMesa", "geyserBasin"], "target_h": 0.80, "per_tile": 1, "max_total": 12 if is_24 else 3,
			"r_min": 0.62, "r_max": 1.05, "spd_min": 0.20, "spd_max": 0.34, "gait_freq": 3.6, "gait_amp": 0.016,
			"walk_min": 4.4, "walk_max": 6.2, "pause_min": 2.8, "pause_max": 4.2,
		},
		{
			"id": "wildlife-wolf", "prefix": "AnimalWolf", "motion": "walk", "anim_mode": 0,
			"rough": 0.64, "metal": 0.0, "emit": 0.0, "anim_amp": 1.10, "animal_r": 0.28,
			"biomes": ["snowGlacier", "rockyMesa", "basaltCliffs", "chalkCliffs"], "target_h": 0.68, "per_tile": 1, "max_total": 12 if is_24 else 3,
			"r_min": 0.72, "r_max": 1.25, "spd_min": 0.40, "spd_max": 0.62, "gait_freq": 5.8, "gait_amp": 0.020,
			"walk_min": 4.5, "walk_max": 6.0, "pause_min": 2.4, "pause_max": 3.6,
		},
		{
			"id": "wildlife-camel", "prefix": "AnimalCamel", "motion": "walk", "anim_mode": 0,
			"rough": 0.66, "metal": 0.0, "emit": 0.0, "anim_amp": 0.92, "animal_r": 0.36,
			"biomes": ["desertDunes", "desertOasis"], "target_h": 0.92, "per_tile": 1, "max_total": 12 if is_24 else 3,
			"r_min": 0.85, "r_max": 1.45, "spd_min": 0.22, "spd_max": 0.38, "gait_freq": 3.8, "gait_amp": 0.018,
			"walk_min": 4.6, "walk_max": 6.4, "pause_min": 2.8, "pause_max": 4.0,
		},
		{
			"id": "wildlife-penguin", "prefix": "AnimalPenguin", "motion": "walk", "anim_mode": 5,
			"rough": 0.50, "metal": 0.0, "emit": 0.0, "anim_amp": 1.0, "animal_r": 0.24,
			"biomes": ["snowGlacier", "glacialLake", "chalkCliffs"], "target_h": 0.62, "per_tile": 2, "max_total": 14 if is_24 else 4,
			"r_min": 0.55, "r_max": 1.05, "spd_min": 0.24, "spd_max": 0.38, "gait_freq": 6.4, "gait_amp": 0.012,
			"walk_min": 3.8, "walk_max": 5.4, "pause_min": 2.4, "pause_max": 3.6,
		},
		{
			"id": "wildlife-fox", "prefix": "AnimalFox", "motion": "walk", "anim_mode": 0,
			"rough": 0.58, "metal": 0.0, "emit": 0.0, "anim_amp": 1.12, "animal_r": 0.24,
			"biomes": ["wildflowerMeadow", "lavenderMeadow", "goldenWheat", "cottonPlains"], "target_h": 0.58, "per_tile": 1, "max_total": 14 if is_24 else 4,
			"r_min": 0.65, "r_max": 1.15, "spd_min": 0.42, "spd_max": 0.64, "gait_freq": 6.4, "gait_amp": 0.018,
			"walk_min": 4.0, "walk_max": 5.6, "pause_min": 2.5, "pause_max": 3.8,
		},
		{
			"id": "wildlife-flamingo", "prefix": "AnimalFlamingo", "motion": "wade", "anim_mode": 1,
			"rough": 0.52, "metal": 0.0, "emit": 0.0, "anim_amp": 0.55, "animal_r": 0.24,
			"biomes": ["coralReefAtoll", "coralLagoon", "saltFlats"], "target_h": 0.74, "per_tile": 2, "max_total": 12 if is_24 else 3,
			"r_min": 0.55, "r_max": 1.05, "spd_min": 0.16, "spd_max": 0.28, "gait_freq": 3.4, "gait_amp": 0.010,
			"walk_min": 3.6, "walk_max": 5.2, "pause_min": 3.0, "pause_max": 4.4,
		},
		{
			"id": "wildlife-whale", "prefix": "AnimalWhale", "motion": "whale", "anim_mode": 3,
			"rough": 0.34, "metal": 0.0, "emit": 0.0, "anim_amp": 1.0, "animal_r": 0.85,
			"biomes": ["ocean"], "target_h": 1.35, "per_tile": 1, "max_total": 8 if is_24 else 2,
			"r_min": 1.15, "r_max": 1.95, "spd_min": 0.14, "spd_max": 0.24, "gait_freq": 2.4, "gait_amp": 0.0,
			"walk_min": 6.0, "walk_max": 6.0, "pause_min": 0.0, "pause_max": 0.0,
		},
		# --- 5 Cooler, Cuter 1/4-Scale Diorama Critters (Insects, Arachnids & Small Reptiles — thriving in Tropical Jungle & Mangroves!) ---
		{
			"id": "critter-spider", "prefix": "CritterSpider", "motion": "walk", "anim_mode": 4, "allow_jungle": true,
			"rough": 0.32, "metal": 0.0, "emit": 0.0, "anim_amp": 1.10, "animal_r": 0.18,
			"biomes": ["tropicalJungle", "mangroveDelta", "mistySwamp", "rockyMesa", "basaltCliffs", "rollingHills"], "target_h": 0.30, "per_tile": 1, "max_total": 24 if is_24 else 6,
			"r_min": 0.45, "r_max": 0.90, "spd_min": 0.34, "spd_max": 0.54, "gait_freq": 10.5, "gait_amp": 0.008,
			"walk_min": 3.0, "walk_max": 4.6, "pause_min": 2.2, "pause_max": 3.4,
		},
		{
			"id": "critter-dragonfly", "prefix": "CritterDragonfly", "motion": "dragonfly", "anim_mode": 1, "allow_jungle": true,
			"rough": 0.22, "metal": 0.26, "emit": 0.22, "anim_amp": 1.22, "animal_r": 0.14,
			"biomes": ["tropicalJungle", "mangroveDelta", "crystalPond", "mistySwamp", "wildflowerMeadow", "glacialLake"], "target_h": 0.17, "per_tile": 1, "max_total": 28 if is_24 else 8,
			"r_min": 0.55, "r_max": 1.35, "spd_min": 0.95, "spd_max": 1.50, "gait_freq": 24.0, "gait_amp": 0.0,
			"walk_min": 2.8, "walk_max": 4.2, "pause_min": 2.0, "pause_max": 3.2,
		},
		{
			"id": "critter-snake", "prefix": "CritterSnake", "motion": "slither", "anim_mode": 2, "allow_jungle": true,
			"rough": 0.36, "metal": 0.0, "emit": 0.0, "anim_amp": 1.05, "animal_r": 0.20,
			"biomes": ["tropicalJungle", "mangroveDelta", "acaciaSavanna", "desertDunes", "rockyMesa"], "target_h": 0.19, "per_tile": 1, "max_total": 22 if is_24 else 5,
			"r_min": 0.55, "r_max": 0.95, "spd_min": 0.26, "spd_max": 0.44, "gait_freq": 6.2, "gait_amp": 0.0,
			"walk_min": 4.0, "walk_max": 5.8, "pause_min": 2.6, "pause_max": 3.8,
		},
		{
			"id": "critter-scorpion", "prefix": "CritterScorpion", "motion": "walk", "anim_mode": 4,
			"rough": 0.34, "metal": 0.14, "emit": 0.0, "anim_amp": 1.02, "animal_r": 0.20,
			"biomes": ["desertDunes", "rockyMesa", "saltFlats", "sandstoneCanyon", "acaciaSavanna"], "target_h": 0.30, "per_tile": 1, "max_total": 16 if is_24 else 4,
			"r_min": 0.55, "r_max": 0.95, "spd_min": 0.28, "spd_max": 0.46, "gait_freq": 9.0, "gait_amp": 0.006,
			"walk_min": 3.4, "walk_max": 5.0, "pause_min": 2.4, "pause_max": 3.6,
		},
		{
			"id": "critter-frog", "prefix": "CritterFrog", "motion": "hop", "anim_mode": 6, "allow_jungle": true,
			"rough": 0.30, "metal": 0.0, "emit": 0.0, "anim_amp": 1.08, "animal_r": 0.18,
			"biomes": ["tropicalJungle", "mangroveDelta", "crystalPond", "mistySwamp", "glacialLake"], "target_h": 0.28, "per_tile": 1, "max_total": 24 if is_24 else 6,
			"r_min": 0.50, "r_max": 0.92, "spd_min": 0.32, "spd_max": 0.50, "gait_freq": 4.4, "gait_amp": 0.0,
			"walk_min": 2.8, "walk_max": 4.2, "pause_min": 2.5, "pause_max": 3.8,
		},
		# --- Articulated Coastal Crabs (sideways scuttling + cheerful pincer waving on wet sandy beaches!) ---
		{
			"id": "res-crabs-cluster", "prefix": "ArticulatedCrab", "motion": "crab_scuttle", "anim_mode": 7,
			"rough": 0.26, "metal": 0.05, "emit": 0.0, "anim_amp": 1.12, "animal_r": 0.20,
			"biomes": ["coastalCove", "shellLagoon", "mangroveDelta"], "target_h": 0.30, "per_tile": 1, "max_total": 24 if is_24 else 7,
			"r_min": 0.55, "r_max": 1.15, "spd_min": 0.32, "spd_max": 0.52, "gait_freq": 11.5, "gait_amp": 0.0,
			"walk_min": 2.6, "walk_max": 4.2, "pause_min": 2.2, "pause_max": 3.6,
		},
	]

	for spec in species_specs:
		var asset_id: String = spec["id"]
		var parts := _extract_glb_parts(loader, asset_id)
		if parts.is_empty():
			continue
		var scale_boost: float = 1.25 if loader.tiles.size() >= 6000 else 1.0
		var norm_s := _glb_norm_scale(loader, asset_id, float(spec["target_h"]) * scale_boost)
		var biomes: Array = spec["biomes"]
		var motion: String = spec["motion"]
		var per_tile: int = 1
		var base_max: int = int(spec["max_total"])
		var max_total: int = mini(96, int(roundf(float(base_max) * 4.0))) if loader.tiles.size() >= 6000 else (mini(42, int(roundf(float(base_max) * 1.8))) if loader.tiles.size() >= 1500 else base_max)
		if motion == "crab_scuttle":
			max_total = mini(max_total, 26) # Keep coastal crabs cute & rare (NEVER a crab invasion!)
		var animal_r: float = float(spec["animal_r"])
		var agents: Array[Dictionary] = []
		var custom_data_list: Array[Color] = []

		# Collect all valid biome tiles globally and sample with an even stride across ALL 6 continents
		# (so wildlife NEVER clusters only in the top 5 rows of a huge 192x124 Earth!)
		var cand_tiles: Array[Dictionary] = []
		for tile in loader.tiles:
			if biomes.has(str(tile["biome"])):
				cand_tiles.append(tile)
		var stride: int = maxi(1, cand_tiles.size() / maxi(1, max_total * 2))
		var start_off: int = abs(asset_id.hash()) % stride

		for ci in range(start_off, cand_tiles.size(), stride):
			if agents.size() >= max_total:
				break
			var tile: Dictionary = cand_tiles[ci]
			var q := int(tile["q"])
			var r := int(tile["r"])
			var qr := Vector2i(q, r)
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])

			if motion == "whale":
				if q <= 1 or q >= loader.width - 2 or r <= 1 or r >= loader.height - 2:
					continue
				if (q + r * 3) % 5 != 0:
					continue
				var try_r := rng.randf_range(float(spec["r_min"]), float(spec["r_max"]))
				var valid_w := _resolve_strict_water_orbit(loader, cx, cz, try_r, -0.55, 1.25)
				if valid_w.is_empty():
					continue
				var ph_w := rng.randf_range(0.0, TAU)
				var dir_w := 1.0 if (agents.size() % 2 == 0) else -1.0
				var amp_w := rng.randf_range(0.88, 1.12)
				agents.append({
					"center": Vector3(float(valid_w["cx"]), WATER_Y, float(valid_w["cz"])),
					"scale": norm_s * rng.randf_range(0.92, 1.12),
					"rx": float(valid_w["radius"]),
					"rz": float(valid_w["radius"]) * rng.randf_range(0.80, 1.05),
					"speed": rng.randf_range(float(spec["spd_min"]), float(spec["spd_max"])) * dir_w,
					"phase": ph_w,
					"gait_freq": float(spec["gait_freq"]),
					"gait_amp": 0.0,
					"custom_amp": amp_w,
				})
				custom_data_list.append(Color(ph_w, float(spec["gait_freq"]), amp_w, 1.0))
				continue

			for k in range(per_tile):
				if agents.size() >= max_total:
					break
				# Strict calm spacing: NEVER more than 1 land animal on any single hex!
				if motion != "dragonfly" and int(tile_animal_counts.get(qr, 0)) >= 1:
					break
				var ph := rng.randf_range(0.0, TAU)
				var gait_f := float(spec["gait_freq"]) * 0.68 * rng.randf_range(0.90, 1.12)
				var cust_amp := rng.randf_range(0.88, 1.12)
				var walk_dur := rng.randf_range(float(spec["walk_min"]), float(spec["walk_max"]))
				var pause_dur := rng.randf_range(float(spec["pause_min"]), float(spec["pause_max"]))
				if motion == "dragonfly":
					var off_ang := rng.randf_range(0.0, TAU)
					var off_rad := rng.randf_range(0.25, 0.95)
					var ax := cx + cos(off_ang) * off_rad
					var az := cz + sin(off_ang) * off_rad
					var ay := loader.terrain_height(ax, az)
					var rx := rng.randf_range(float(spec["r_min"]), float(spec["r_max"]))
					var rz := rx * rng.randf_range(0.75, 1.15)
					var dir_sign := 1.0 if (agents.size() % 2 == 0) else -1.0
					agents.append({
						"center": Vector3(ax, ay, az),
						"scale": norm_s * rng.randf_range(0.92, 1.14),
						"rx": rx,
						"rz": rz,
						"speed": rng.randf_range(float(spec["spd_min"]), float(spec["spd_max"])) * dir_sign,
						"phase": ph,
						"orbit_ang": ph,
						"gait_freq": gait_f,
						"gait_amp": 0.0,
						"custom_amp": cust_amp,
						"walk_dur": walk_dur,
						"pause_dur": pause_dur,
					})
					custom_data_list.append(Color(ph, gait_f, cust_amp, 1.0))
					continue

				var min_h := -0.05 if motion == "wade" else (0.04 if motion == "crab_scuttle" else 0.14)
				var check_riv := (motion != "wade" and motion != "crab_scuttle")
				var spawn_pt := _find_clear_land_point(loader, cx, cz, 1.55, animal_r, rng, min_h, check_riv)
				if is_nan(spawn_pt.x):
					continue
				var start_pos := Vector2(spawn_pt.x, spawn_pt.z)
				var patrol_r := rng.randf_range(float(spec["r_min"]), float(spec["r_max"]))
				var ag := {
					"center": spawn_pt,
					"home": Vector2(cx, cz),
					"pos": start_pos,
					"target": start_pos,
					"heading": rng.randf_range(0.0, TAU),
					"patrol_r": patrol_r,
					"move_speed": rng.randf_range(float(spec["spd_min"]), float(spec["spd_max"])),
					"animal_r": animal_r,
					"scale": norm_s * rng.randf_range(0.90, 1.12),
					"phase": ph,
					"gait_freq": gait_f,
					"gait_amp": float(spec["gait_amp"]),
					"custom_amp": cust_amp,
					"walk_dur": walk_dur,
					"pause_dur": pause_dur,
					"waypoint_seed": rng.randf_range(0.0, TAU),
				}
				ag["target"] = _pick_next_land_target(ag, min_h, check_riv)
				agents.append(ag)
				tile_animal_counts[qr] = int(tile_animal_counts.get(qr, 0)) + 1
				custom_data_list.append(Color(ph, gait_f, cust_amp, 1.0))

		if not agents.is_empty():
			var anim_mat := _make_wildlife_anim_mat(
				int(spec["anim_mode"]),
				float(spec["rough"]),
				float(spec["metal"]),
				float(spec["emit"]),
				float(spec["anim_amp"])
			)
			var mms := _build_wildlife_multimeshes(container, spec["prefix"], parts, agents.size(), anim_mat, custom_data_list)
			_wildlife_groups.append({
				"mms": mms,
				"agents": agents,
				"motion": motion,
			})


func _spawn_scaling_126_animations(container: Node3D, loader: BlueprintLoader) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = loader.seed_value + 12601
	var is_32 := loader.width >= 28
	var is_24 := loader.width >= 20

	# 1. Fluttering Meadow Butterflies (Day only, figure-8 arcs over wildflower, lavender, heather, sunflower & meadow!)
	var bf_parts := _extract_glb_parts(loader, "wildlife-butterfly")
	if not bf_parts.is_empty():
		var s_bf := _glb_norm_scale(loader, "wildlife-butterfly", 0.34)
		var max_bf := 38 if is_32 else (24 if is_24 else 10)
		var bf_custom: Array[Color] = []
		for tile in loader.tiles:
			if _butterfly_arcs.size() >= max_bf:
				break
			var b: String = tile["biome"]
			if b != "wildflowerMeadow" and b != "lavenderMeadow" and b != "heatherMoor" and b != "edelweissMeadow" and b != "sunflowerMeadow" and b != "meadow":
				continue
			var cx := float(tile["cx"])
			var cz := float(tile["cz"])
			var cy := loader.terrain_height(cx, cz)
			for k in range(2):
				if _butterfly_arcs.size() >= max_bf:
					break
				var ph := rng.randf_range(0.0, TAU)
				_butterfly_arcs.append({
					"center": Vector3(cx + rng.randf_range(-0.9, 0.9), cy, cz + rng.randf_range(-0.9, 0.9)),
					"radius": rng.randf_range(0.75, 1.45),
					"speed": rng.randf_range(0.72, 1.15),
					"scale": s_bf * rng.randf_range(0.85, 1.25),
					"phase": ph,
				})
				bf_custom.append(Color(ph, 18.0, 1.15, 1.0))
		if not _butterfly_arcs.is_empty():
			var bf_mat := _make_wildlife_anim_mat(1, 0.42, 0.0, 0.14, 1.20)
			_butterfly_mms = _build_wildlife_multimeshes(container, "MeadowButterfly", bf_parts, _butterfly_arcs.size(), bf_mat, bf_custom)
			for child in container.get_children():
				if child is MultiMeshInstance3D and child.name.begins_with("MM_MeadowButterfly_"):
					_butterfly_mmi_nodes.append(child as MultiMeshInstance3D)

	# 2. Coastal birds are now handled by sleek GPU-animated Civitas 1 Soaring Bird Flocks in WegC_StyleApplier.gd
	#    (retiring the bulky legacy wildlife-seagull procedural mesh — cleaner silhouette & 0 CPU orbit cost!).

	# 3. Delicate Water-Ripple Rings ONLY on leaping fish (thin & subtle, NO thick plastic donut rings!)
	for f in _fish_orbits:
		if not bool(f.get("can_leap", false)):
			continue
		_splash_ring_anchors.append({
			"center": f["center"],
			"orbit_r": f["radius"],
			"orbit_spd": f["speed"],
			"orbit_phase": f["phase"],
			"phase": float(f["phase"]) * 0.37,
			"rate": 0.22,
			"max_r": 0.55,
		})
	for tn in _tuna_orbits:
		if not bool(tn.get("can_leap", false)):
			continue
		_splash_ring_anchors.append({
			"center": tn["center"],
			"orbit_r": tn["radius"],
			"orbit_spd": tn["speed"],
			"orbit_phase": tn["phase"],
			"phase": float(tn["phase"]) * 0.41,
			"rate": 0.18,
			"max_r": 0.68,
		})
	if not _splash_ring_anchors.is_empty():
		var splash_torus := TorusMesh.new()
		splash_torus.inner_radius = 0.91
		splash_torus.outer_radius = 1.00
		splash_torus.rings = 16
		splash_torus.ring_segments = 6
		var splash_mat := StandardMaterial3D.new()
		splash_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		splash_mat.albedo_color = Color(0.88, 0.97, 1.00, 0.24)
		splash_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		splash_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
		_splash_ring_mm = MultiMesh.new()
		_splash_ring_mm.transform_format = MultiMesh.TRANSFORM_3D
		_splash_ring_mm.mesh = splash_torus
		_splash_ring_mm.instance_count = _splash_ring_anchors.size()
		var splash_mmi := MultiMeshInstance3D.new()
		splash_mmi.name = "MM_OceanSplashRings"
		splash_mmi.multimesh = _splash_ring_mm
		splash_mmi.material_override = splash_mat
		splash_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		container.add_child(splash_mmi)

	# 4. Shimmering Thermal Spring Bubbles & Geyser Pulse Rings (1 MultiMesh = 1 draw call!)
	for tile in loader.tiles:
		var b: String = tile["biome"]
		if b != "geyserBasin" and b != "thermalSprings":
			continue
		var cx := float(tile["cx"])
		var cz := float(tile["cz"])
		var cy := maxf(loader.terrain_height(cx, cz), 0.14)
		for k in range(3):
			_thermal_ring_anchors.append({
				"pos": Vector3(cx + rng.randf_range(-0.9, 0.9), cy, cz + rng.randf_range(-0.9, 0.9)),
				"phase": float(k) / 3.0 + rng.randf_range(0.0, 0.2),
				"max_r": rng.randf_range(0.65, 1.15),
			})
	if not _thermal_ring_anchors.is_empty():
		var therm_torus := TorusMesh.new()
		therm_torus.inner_radius = 0.68
		therm_torus.outer_radius = 1.00
		therm_torus.rings = 14
		therm_torus.ring_segments = 6
		var therm_mat := StandardMaterial3D.new()
		therm_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		therm_mat.albedo_color = Color(0.42, 0.92, 0.96, 0.56)
		therm_mat.emission_enabled = true
		therm_mat.emission = Color(0.28, 0.86, 0.94)
		therm_mat.emission_energy_multiplier = 1.4
		therm_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		therm_mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
		_thermal_ring_mm = MultiMesh.new()
		_thermal_ring_mm.transform_format = MultiMesh.TRANSFORM_3D
		_thermal_ring_mm.mesh = therm_torus
		_thermal_ring_mm.instance_count = _thermal_ring_anchors.size()
		var therm_mmi := MultiMeshInstance3D.new()
		therm_mmi.name = "MM_ThermalSpringShimmerRings"
		therm_mmi.multimesh = _thermal_ring_mm
		therm_mmi.material_override = therm_mat
		therm_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		container.add_child(therm_mmi)
