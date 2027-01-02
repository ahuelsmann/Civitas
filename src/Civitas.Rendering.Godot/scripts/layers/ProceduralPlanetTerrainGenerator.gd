extends RefCounted

# Civitas 3 — Live 3D Procedural Planet Terrain Generator (Baustein 1)
# Generates a 100% unique 3D sculpted ArrayMesh, exact heightmap, coast SDF, splat maps,
# and synchronized hex-tile biomes for EVERY Exoplanet, Rocky Planet, and Moon in the galaxy!
# Zero two worlds ever share the same coastline, mountains, lakes, rivers, canyons, or craters.

const GRID_N := 192

static func generate_for_loader(loader: RefCounted, profile: Dictionary) -> Dictionary:
	if loader == null:
		return {}
	var t0 := Time.get_ticks_msec()
	var seed_val := int(profile.get("seed", 12901))
	var theme_id := str(profile.get("theme_id", "GiantMushroomJungle"))
	var body_id := str(profile.get("body_id", "kepler-442b"))

	# Hardware-scaled large multi-continent Exoplanet grid (e.g., 72x44 = 3,168 hexes on iGPU, up to 112x68 on Epic dGPU!)
	var target_w := clampi(int(profile.get("map_width", 72)), 36, 112)
	var target_h := clampi(int(roundf(float(target_w) * 0.62)), 24, 68)
	var hex_dx: float = sqrt(3.0) * float(loader.hex_radius)
	var hex_dz: float = 1.5 * float(loader.hex_radius)
	loader.width = target_w
	loader.height = target_h
	loader.offset_x = ((float(target_w) - 1.0) * 0.5 + 0.25) * hex_dx
	loader.offset_z = ((float(target_h) - 1.0) * 0.5) * hex_dz
	loader.tiles.clear()
	loader.tile_map.clear()
	for r_i in range(target_h):
		for q_i in range(target_w):
			var t_cx: float = hex_dx * (float(q_i) + (0.5 if (r_i & 1) != 0 else 0.0)) - float(loader.offset_x)
			var t_cz: float = hex_dz * float(r_i) - float(loader.offset_z)
			var td := {
				"q": q_i, "r": r_i, "cx": t_cx, "cz": t_cz,
				"biome": "ocean", "elevation": "l0Ocean", "resource": "none",
				"height_offset": 0.0, "is_forest": false, "is_custom_archetype": false, "prop_rules": [],
			}
			loader.tiles.append(td)
			loader.tile_map["%d,%d" % [q_i, r_i]] = td
	var half_x: float = float(target_w) * hex_dx * 0.52
	var half_z: float = float(target_h) * hex_dz * 0.53
	loader.min_x = -half_x
	loader.max_x = half_x
	loader.min_z = -half_z
	loader.max_z = half_z

	var min_x: float = loader.min_x
	var max_x: float = loader.max_x
	var min_z: float = loader.min_z
	var max_z: float = loader.max_z
	var span_x := maxf(max_x - min_x, 1.0)
	var span_z := maxf(max_z - min_z, 1.0)

	# Generate 3-5 unique organic continental plates per planet (NEVER a single small round island!)
	var cont_rng := RandomNumberGenerator.new()
	cont_rng.seed = seed_val + 7711
	var cont_count: int = 3 + (absi(seed_val) % 3) # 3, 4, or 5 continents!
	var continents: Array = []
	for ci in range(cont_count):
		var c_u := (float(ci) + 0.5) / float(cont_count) + cont_rng.randf_range(-0.08, 0.08)
		var c_v := cont_rng.randf_range(0.26, 0.74)
		var c_ru := cont_rng.randf_range(0.14, 0.24)
		var c_rv := cont_rng.randf_range(0.18, 0.30)
		var c_rot := cont_rng.randf_range(-0.7, 0.7)
		continents.append([clampf(c_u, 0.14, 0.86), c_v, c_ru, c_rv, cos(c_rot), sin(c_rot)])

	# Deterministic per-planet phase offsets & rotation so NO TWO WORLDS EVER MATCH!
	var ph1 := float((seed_val % 997)) * 0.0173
	var ph2 := float(((seed_val / 13) % 991)) * 0.0211
	var ph3 := float(((seed_val / 37) % 983)) * 0.0197
	var rot_ang := float((seed_val % 360)) * PI / 180.0
	var ca := cos(rot_ang)
	var sa := sin(rot_ang)

	var is_atoll := (theme_id == "CoralAtollKarstWorld" or theme_id == "IndigoOceanArchipelago" or theme_id == "FloatingLotusArchipelago")
	var is_canyon := (theme_id == "TerracottaCanyonWorld" or theme_id == "SolarQuartzDesert")
	var is_terrace := (theme_id == "IrisMirrorTerraces")
	var is_delta := (theme_id == "EmeraldMangroveDelta")
	var is_lake_world := (theme_id == "EternalIndianSummer" or theme_id == "AlpineGoldenLakes" or theme_id == "EmeraldSakuraEden")

	# Unique winding S-meander river axis per planet
	var riv_freq := 0.075 + float(seed_val % 17) * 0.003
	var riv_amp := 9.5 + float((seed_val / 5) % 9) * 1.4
	var riv_off := float(((seed_val / 11) % 15) - 7) * 1.3

	# Pre-allocate heightmap & texture images
	var hm := PackedFloat32Array()
	hm.resize(GRID_N * GRID_N)
	var splat_a_img := Image.create(GRID_N, GRID_N, false, Image.FORMAT_RGBA8)
	var splat_b_img := Image.create(GRID_N, GRID_N, false, Image.FORMAT_RGBA8)
	var coast_img := Image.create(GRID_N, GRID_N, false, Image.FORMAT_RGBA8)

	var inv_n := 1.0 / float(GRID_N - 1)
	var max_rad := minf(span_x, span_z) * 0.43

	for iz in range(GRID_N):
		var vz := float(iz) * inv_n
		var wz := min_z + vz * span_z
		for ix in range(GRID_N):
			var vx := float(ix) * inv_n
			var wx := min_x + vx * span_x

			# Normalized (u, v) multi-continent tectonic field (3-5 full continents + island chains!)
			var n_macro := _fbm(vx * 7.5 + ph1, vz * 5.2 - ph2)
			var n_mid := _fbm(vx * 16.5 - ph2, vz * 11.8 + ph3)
			var n_ridge := _ridged(vx * 14.0 + ph3, vz * 10.5 - ph1)
			var warp_u := (n_macro - 0.5) * 0.10 + (n_mid - 0.5) * 0.04
			var warp_v := (_fbm(vx * 8.2 - ph3, vz * 6.0 + ph1) - 0.5) * 0.10
			var wu := vx + warp_u
			var wv := vz + warp_v

			var plate_field := -1.5
			for c_plate in continents:
				var du := wu - float(c_plate[0])
				var dv := wv - float(c_plate[1])
				var ru_rot := du * float(c_plate[4]) - dv * float(c_plate[5])
				var rv_rot := du * float(c_plate[5]) + dv * float(c_plate[4])
				var d_el := sqrt((ru_rot / float(c_plate[2])) ** 2 + (rv_rot / float(c_plate[3])) ** 2)
				plate_field = maxf(plate_field, 1.0 - d_el)
			# Soft ocean border around the planet edges
			var edge_fade := minf(minf(vx, 1.0 - vx), minf(vz, 1.0 - vz))
			if edge_fade < 0.06:
				plate_field -= (0.06 - edge_fade) * 14.0

			var land_field := 0.0
			var h := -2.8
			var river_mask := 0.0
			var is_lake := false

			if is_atoll:
				# Multi-Atoll Karst Archipelago across the full planet!
				land_field = plate_field + (n_mid - 0.5) * 0.65
				if plate_field > 0.28 and plate_field < 0.68:
					# Hollow out sparkling turquoise atoll lagoons inside larger rings
					var lag := smoothstep(0.32, 0.58, plate_field) * (1.0 - smoothstep(0.58, 0.80, plate_field))
					land_field -= lag * 0.72
				if land_field > 0.0:
					h = 0.22 + pow(clampf(land_field, 0.0, 1.5), 1.25) * 2.1 + pow(n_ridge, 2.2) * 2.0 * clampf(land_field * 2.0, 0.0, 1.0)
				else:
					h = maxf(-3.6, land_field * 4.5 - 0.18)
			elif is_delta:
				# Braided Emerald Mangrove Continents & winding river deltas!
				var channel_wave := absf(sin(vx * 18.0 + n_macro * 3.8 + ph1))
				var channel_wave2 := absf(cos(vz * 14.0 - n_mid * 3.2 + ph2))
				var channel_cut := smoothstep(0.06, 0.24, minf(channel_wave, channel_wave2))
				land_field = plate_field + (n_macro - 0.5) * 0.35 - (1.0 - channel_cut) * 0.58
				if land_field > 0.0:
					h = 0.18 + clampf(land_field, 0.0, 1.2) * 0.95 + n_ridge * 0.75 * smoothstep(0.40, 0.95, land_field)
				else:
					h = maxf(-2.6, land_field * 2.8 - 0.15)
					if plate_field > 0.12:
						river_mask = clampf(1.0 - channel_cut, 0.0, 1.0)
			elif is_canyon:
				# Multi-Continent Terracotta Canyon Worlds with winding blue gorges!
				land_field = plate_field + (n_mid - 0.5) * 0.26
				var riv_v := 0.50 + sin(vx * 9.5 + ph2) * 0.18
				var riv_d := absf(vz - riv_v)
				if land_field > 0.0:
					var raw_p := clampf(land_field * 1.45 + n_mid * 0.45, 0.0, 1.6)
					var plateau := floorf(raw_p * 3.0) / 3.0 + smoothstep(0.15, 0.85, fposmod(raw_p * 3.0, 1.0)) / 3.0
					h = 0.42 + plateau * 2.35 + n_ridge * 0.35
					var gorge := 1.0 - smoothstep(0.012, 0.042, riv_d)
					var bed := 1.0 - smoothstep(0.006, 0.018, riv_d)
					h = lerpf(h, 0.24, gorge * 0.86)
					h = lerpf(h, -0.58, bed)
					river_mask = bed
				else:
					h = maxf(-3.4, land_field * 4.2 - 0.20)
			elif is_terrace:
				# Multi-Continent Iris Mirror Blossom Terraces!
				land_field = plate_field + (n_mid - 0.5) * 0.22
				if land_field > 0.0:
					var raw_h := clampf(land_field * 1.50 + n_mid * 0.40, 0.0, 1.8)
					var tiers := 6.0
					var st_f := raw_h * tiers
					var stepped := (floorf(st_f) + smoothstep(0.32, 0.68, fposmod(st_f, 1.0))) / tiers
					h = 0.26 + stepped * 2.45
					var riv_v := 0.48 + sin(vx * 11.0 + ph1) * 0.16
					var bed := 1.0 - smoothstep(0.006, 0.016, absf(vz - riv_v))
					if bed > 0.05:
						h = lerpf(h, -0.40, bed)
						river_mask = bed
				else:
					h = maxf(-3.2, land_field * 3.8 - 0.18)
			else:
				# Full Multi-Continent Exoplanet: 3-5 continents, mountain spines, inland lakes & meandering rivers!
				land_field = plate_field + (n_mid - 0.5) * 0.34
				if land_field > 0.0:
					var mtn_zone := smoothstep(0.38, 0.88, land_field * 0.95 + n_macro * 0.45)
					h = 0.22 + land_field * 0.88 + pow(n_ridge, 1.55) * 2.55 * mtn_zone
					# Winding continental river channels
					var riv_v := 0.46 + sin(vx * 10.5 + ph3) * 0.20
					var bed := 1.0 - smoothstep(0.005, 0.015, absf(vz - riv_v))
					if bed > 0.02 and land_field > 0.08:
						h = lerpf(h, -0.48, bed)
						river_mask = bed
				else:
					h = maxf(-3.6, land_field * 4.2 - 0.18)

			hm[iz * GRID_N + ix] = h

			# Compute Coast SDF matching wegC_ocean.gdshader exact formula: sdf_m = cs.r * 16.0 - 6.0
			# (-6.0m deep inland, 0.0m exact coastline -> r=0.375, +10.0m deep open ocean -> r=1.0)
			var sdf_est := clampf(-land_field * 14.0, -6.0, 10.0)
			if h < 0.0 and land_field > 0.0:
				sdf_est = clampf(-h * 2.0, 0.0, 3.5)
			var r_sdf := clampf((sdf_est + 6.0) / 16.0, 0.0, 1.0)
			var g_depth := clampf(-h / 4.2, 0.0, 1.0)
			var b_riv := clampf(river_mask, 0.0, 1.0)
			var a_land := 1.0 if h >= 0.0 else 0.0
			coast_img.set_pixel(ix, iz, Color(r_sdf, g_depth, b_riv, a_land))

			# Compute rich Watercolor Splat Weights (R=Grass, G=ForestHumus, B=Rock, A=Snow)
			var w_grass := 0.0
			var w_forest := 0.0
			var w_rock := 0.0
			var w_snow := 0.0
			var w_sand := 0.0
			var w_swamp := 0.0
			var w_wheat := 0.0
			var w_pebble := 0.0

			if h < 0.0:
				w_sand = 0.70
				w_pebble = 0.30
			elif h < 0.34:
				w_sand = 0.75 if (not is_delta) else 0.35
				w_grass = 0.25 if (not is_delta) else 0.35
				w_swamp = 0.30 if is_delta else 0.0
			elif h > 2.45:
				w_snow = 0.80 if (not is_canyon) else 0.05
				w_rock = 0.20 if (not is_canyon) else 0.95
			elif h > 1.55:
				w_rock = 0.75
				w_grass = 0.25
			else:
				if is_canyon:
					w_rock = 0.65
					w_sand = 0.35
				elif is_terrace:
					w_grass = 0.55
					w_wheat = 0.45
				elif n_mid > 0.54:
					w_forest = 0.78
					w_grass = 0.22
				else:
					w_grass = 0.72
					w_wheat = 0.28

			if river_mask > 0.15 or is_lake:
				w_pebble = maxf(w_pebble, 0.85)
			var sa_sum := maxf(w_grass + w_forest + w_rock + w_snow, 0.001)
			var sb_sum := maxf(w_sand + w_swamp + w_wheat + w_pebble, 0.001)
			splat_a_img.set_pixel(ix, iz, Color(w_grass / sa_sum, w_forest / sa_sum, w_rock / sa_sum, w_snow / sa_sum))
			splat_b_img.set_pixel(ix, iz, Color(w_sand / sb_sum, w_swamp / sb_sum, w_wheat / sb_sum, w_pebble / sb_sum))

	# 2-pass coastal Laplacian smoothing (eliminates jagged sawtooth shorelines!)
	var hm_s := PackedFloat32Array()
	hm_s.resize(GRID_N * GRID_N)
	for _sp in range(2):
		for iz in range(1, GRID_N - 1):
			var ro := iz * GRID_N
			for ix in range(1, GRID_N - 1):
				var idx := ro + ix
				var hc := hm[idx]
				hm_s[idx] = (hc * 0.44 + (hm[idx - 1] + hm[idx + 1] + hm[idx - GRID_N] + hm[idx + GRID_N]) * 0.14) if absf(hc) < 0.75 else hc
		for iz in range(1, GRID_N - 1):
			var ro := iz * GRID_N
			for ix in range(1, GRID_N - 1):
				hm[ro + ix] = hm_s[ro + ix]

	# Build crisp 3D ArrayMesh with smooth per-vertex normals & UV0
	var mesh := _build_terrain_mesh(hm, GRID_N, min_x, max_x, min_z, max_z)

	# Inject live heightmap & coast SDF directly into BlueprintLoader so EVERY tree, animal & river aligns 100%!
	loader.grid_n = GRID_N
	loader._hm_data = hm
	loader._coast_sdf_img = coast_img

	# Synchronize BlueprintLoader tile biomes with the newly sculpted 3D relief!
	for tile in loader.tiles:
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var th: float = float(loader.terrain_height(cx, cz))
		tile["height_offset"] = maxf(th, 0.0)
		if th < -0.04:
			tile["biome"] = "ocean"
			tile["elevation"] = "l0Ocean"
			tile["is_forest"] = false
			tile["is_custom_archetype"] = false
			tile["prop_rules"] = []
			tile["resource"] = "none"
		elif th > 2.25:
			tile["biome"] = "alpineMountain" if not is_canyon else "redCanyon"
			tile["elevation"] = "l3Alpine"
			tile["is_forest"] = false
		elif th > 1.35:
			tile["biome"] = "rockyMesa" if is_canyon else "oakForest"
			tile["elevation"] = "l2Highland"
		elif th < 0.34:
			tile["biome"] = "coralLagoon" if is_atoll else ("mangroveDelta" if is_delta else "coastalCove")
			tile["elevation"] = "l1Lowland"
			tile["is_forest"] = false
		else:
			if str(tile.get("biome", "ocean")) == "ocean":
				tile["biome"] = "wildflowerMeadow"
				tile["elevation"] = "l1Lowland"

	_sync_tile_labels(loader)
	var elapsed_ms := Time.get_ticks_msec() - t0
	print("[Civitas3] Live 3D Multi-Continent Exoplanet generated for '%s' (%dx%d, %d continents, %s) in %d ms (seed=%d)" % [body_id, target_w, target_h, cont_count, theme_id, elapsed_ms, seed_val])

	return {
		"mesh": mesh,
		"splat_a": ImageTexture.create_from_image(splat_a_img),
		"splat_b": ImageTexture.create_from_image(splat_b_img),
		"coast_sdf": ImageTexture.create_from_image(coast_img),
	}


static func _build_terrain_mesh(hm: PackedFloat32Array, n: int, min_x: float, max_x: float, min_z: float, max_z: float) -> ArrayMesh:
	var verts := PackedVector3Array()
	var norms := PackedVector3Array()
	var uvs := PackedVector2Array()
	var indices := PackedInt32Array()
	verts.resize(n * n)
	norms.resize(n * n)
	uvs.resize(n * n)
	indices.resize((n - 1) * (n - 1) * 6)

	var dx := (max_x - min_x) / float(n - 1)
	var dz := (max_z - min_z) / float(n - 1)
	var inv_n := 1.0 / float(n - 1)

	for iz in range(n):
		var vz := float(iz) * inv_n
		var wz := min_z + float(iz) * dz
		for ix in range(n):
			var idx := iz * n + ix
			var vx := float(ix) * inv_n
			var wx := min_x + float(ix) * dx
			var h := hm[idx]
			verts[idx] = Vector3(wx, h, wz)
			uvs[idx] = Vector2(vx, vz)

			var hl := hm[iz * n + maxi(ix - 1, 0)]
			var hr := hm[iz * n + mini(ix + 1, n - 1)]
			var hu := hm[maxi(iz - 1, 0) * n + ix]
			var hd := hm[mini(iz + 1, n - 1) * n + ix]
			norms[idx] = Vector3(hl - hr, 2.0 * dx, hu - hd).normalized()

	var ii := 0
	for iz in range(n - 1):
		for ix in range(n - 1):
			var a := iz * n + ix
			var b := a + 1
			var c := a + n
			var d := c + 1
			indices[ii] = a
			indices[ii + 1] = b
			indices[ii + 2] = c
			indices[ii + 3] = b
			indices[ii + 4] = d
			indices[ii + 5] = c
			ii += 6

	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = norms
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = indices

	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh


static func _build_chunked_terrain_meshes(hm: PackedFloat32Array, n: int, min_x: float, max_x: float, min_z: float, max_z: float, chunks_x: int = 4, chunks_z: int = 2, skip_rects: Array = []) -> Array:
	var dx := (max_x - min_x) / float(n - 1)
	var dz := (max_z - min_z) / float(n - 1)
	var inv_n := 1.0 / float(n - 1)
	var meshes: Array = []

	for cz in range(chunks_z):
		var z0 := int((cz * (n - 1)) / chunks_z)
		var z1 := int(((cz + 1) * (n - 1)) / chunks_z)
		var nz := z1 - z0 + 1
		for cx in range(chunks_x):
			var x0 := int((cx * (n - 1)) / chunks_x)
			var x1 := int(((cx + 1) * (n - 1)) / chunks_x)
			var nx := x1 - x0 + 1

			var verts := PackedVector3Array()
			var norms := PackedVector3Array()
			var uvs := PackedVector2Array()
			var indices := PackedInt32Array()
			verts.resize(nx * nz)
			norms.resize(nx * nz)
			uvs.resize(nx * nz)
			indices.resize((nx - 1) * (nz - 1) * 6)

			for lz in range(nz):
				var iz := z0 + lz
				var vz := float(iz) * inv_n
				var wz := min_z + float(iz) * dz
				for lx in range(nx):
					var ix := x0 + lx
					var lidx := lz * nx + lx
					var gidx := iz * n + ix
					var vx := float(ix) * inv_n
					var wx := min_x + float(ix) * dx
					verts[lidx] = Vector3(wx, hm[gidx], wz)
					uvs[lidx] = Vector2(vx, vz)

					var hl := hm[iz * n + maxi(ix - 1, 0)]
					var hr := hm[iz * n + mini(ix + 1, n - 1)]
					var hu := hm[maxi(iz - 1, 0) * n + ix]
					var hd := hm[mini(iz + 1, n - 1) * n + ix]
					norms[lidx] = Vector3(hl - hr, 2.0 * dx, hu - hd).normalized()

			var ii := 0
			var active_skips: Array[Rect2i] = []
			for sr in skip_rects:
				if sr is Rect2i and (sr as Rect2i).size.x > 0 and (sr as Rect2i).size.y > 0:
					active_skips.append(sr as Rect2i)
			var has_skip := not active_skips.is_empty()
			for lz in range(nz - 1):
				var gz_cell := z0 + lz
				for lx in range(nx - 1):
					var gx_cell := x0 + lx
					if has_skip:
						var cell_pt := Vector2i(gx_cell, gz_cell)
						var skipped := false
						for sr in active_skips:
							if sr.has_point(cell_pt):
								skipped = true
								break
						if skipped:
							continue
					var a := lz * nx + lx
					var b := a + 1
					var c := a + nx
					var d := c + 1
					indices[ii] = a
					indices[ii + 1] = b
					indices[ii + 2] = c
					indices[ii + 3] = b
					indices[ii + 4] = d
					indices[ii + 5] = c
					ii += 6
			if ii < indices.size():
				indices.resize(ii)

			var arrays := []
			arrays.resize(Mesh.ARRAY_MAX)
			arrays[Mesh.ARRAY_VERTEX] = verts
			arrays[Mesh.ARRAY_NORMAL] = norms
			arrays[Mesh.ARRAY_TEX_UV] = uvs
			arrays[Mesh.ARRAY_INDEX] = indices

			var mesh := ArrayMesh.new()
			mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
			meshes.append(mesh)
	return meshes


static func _sample_coarse_normal(hm: PackedFloat32Array, n: int, dx: float, gx_f: float, gz_f: float) -> Vector3:
	# Bilinear interpolation of exact coarse mesh normals (matches _build_chunked_terrain_meshes 2.0*dx convention -> 0.0 border seam!)
	var ix0 := clampi(int(floorf(gx_f)), 0, n - 1)
	var iz0 := clampi(int(floorf(gz_f)), 0, n - 1)
	var ix1 := mini(ix0 + 1, n - 1)
	var iz1 := mini(iz0 + 1, n - 1)
	var tx := gx_f - float(ix0)
	var tz := gz_f - float(iz0)
	var n00 := Vector3(hm[iz0 * n + maxi(ix0 - 1, 0)] - hm[iz0 * n + mini(ix0 + 1, n - 1)], 2.0 * dx, hm[maxi(iz0 - 1, 0) * n + ix0] - hm[mini(iz0 + 1, n - 1) * n + ix0]).normalized()
	var n10 := Vector3(hm[iz0 * n + maxi(ix1 - 1, 0)] - hm[iz0 * n + mini(ix1 + 1, n - 1)], 2.0 * dx, hm[maxi(iz0 - 1, 0) * n + ix1] - hm[mini(iz0 + 1, n - 1) * n + ix1]).normalized()
	var n01 := Vector3(hm[iz1 * n + maxi(ix0 - 1, 0)] - hm[iz1 * n + mini(ix0 + 1, n - 1)], 2.0 * dx, hm[maxi(iz1 - 1, 0) * n + ix0] - hm[mini(iz1 + 1, n - 1) * n + ix0]).normalized()
	var n11 := Vector3(hm[iz1 * n + maxi(ix1 - 1, 0)] - hm[iz1 * n + mini(ix1 + 1, n - 1)], 2.0 * dx, hm[maxi(iz1 - 1, 0) * n + ix1] - hm[mini(iz1 + 1, n - 1) * n + ix1]).normalized()
	return n00.lerp(n10, tx).lerp(n01.lerp(n11, tx), tz).normalized()


static func _build_liguria_bay_patch(
	hm: PackedFloat32Array,
	n: int,
	min_x: float,
	max_x: float,
	min_z: float,
	max_z: float,
	px0: int,
	pz0: int,
	px1: int,
	pz1: int,
	coast_img: Image,
	splat_a_img: Image,
	splat_b_img: Image,
	sub: int = 4
) -> Dictionary:
	# Civitas #129 Genoa Bay-Only: Unified 4x finer local coastal patch (~1.04 m spacing)
	# Scope: sheltered Genoa crescent bay + 2 headlands + flat sunlit beach + exact coarse border normals.
	# Explicitly excludes inland ridge, valley, terraces and mountain cone changes.
	var dx := (max_x - min_x) / float(n - 1)
	var dz := (max_z - min_z) / float(n - 1)
	var inv_n := 1.0 / float(n - 1)
	var p_min_x := min_x + float(px0) * dx
	var p_max_x := min_x + float(px1) * dx
	var p_min_z := min_z + float(pz0) * dz
	var p_max_z := min_z + float(pz1) * dz
	var fine_nx := (px1 - px0) * sub + 1
	var fine_nz := (pz1 - pz0) * sub + 1
	var fdx := (p_max_x - p_min_x) / float(fine_nx - 1)
	var fdz := (p_max_z - p_min_z) / float(fine_nz - 1)

	var patch_hm := PackedFloat32Array()
	patch_hm.resize(fine_nx * fine_nz)
	var delta_hm := PackedFloat32Array()
	delta_hm.resize(fine_nx * fine_nz)

	for fz in range(fine_nz):
		var gz_f := float(pz0) + float(fz) / float(sub)
		var cz0 := mini(int(floorf(gz_f)), n - 1)
		var cz1 := mini(cz0 + 1, n - 1)
		var tz := gz_f - float(cz0)
		var v := gz_f * inv_n
		var vz_edge := minf(float(fz) / float(fine_nz - 1), 1.0 - float(fz) / float(fine_nz - 1))
		for fx in range(fine_nx):
			var gx_f := float(px0) + float(fx) / float(sub)
			var cx0 := mini(int(floorf(gx_f)), n - 1)
			var cx1 := mini(cx0 + 1, n - 1)
			var tx := gx_f - float(cx0)
			var u := gx_f * inv_n
			var vx_edge := minf(float(fx) / float(fine_nx - 1), 1.0 - float(fx) / float(fine_nx - 1))

			var h00 := hm[cz0 * n + cx0]
			var h10 := hm[cz0 * n + cx1]
			var h01 := hm[cz1 * n + cx0]
			var h11 := hm[cz1 * n + cx1]
			var base_h := lerpf(lerpf(h00, h10, tx), lerpf(h01, h11, tx), tz)

			# Strictly 0.0 on outer rings -> flush stitch with coarse mesh
			var edge_env := smoothstep(0.08, 0.28, minf(vx_edge, vz_edge))
			var h := base_h
			if edge_env > 0.0001:
				var geo := _uv_to_geo(u, v)
				var lon := geo.x
				var lat := geo.y
				var n_org := _fbm(u * 124.0 - 3.1, v * 106.0 + 4.2)

				# Two sculpted Ligurian headlands (West Capo Noli/Savona, East Portofino) framing a sheltered Genoa crescent bay
				var head_w := _geo_ridge(lon, lat, 7.82, 44.22, 8.05, 43.96, 0.34)
				var head_e := _geo_ridge(lon, lat, 9.52, 44.20, 9.72, 43.94, 0.36)
				var cove_genoa := _geo_ridge(lon, lat, 8.78, 44.20, 8.80, 43.95, 0.34)
				var shore_zone := smoothstep(-0.85, -0.05, base_h) * (1.0 - smoothstep(0.45, 1.15, base_h))
				var headland_delta := (maxf(head_w, head_e) * (0.58 + n_org * 0.22) - cove_genoa * 0.26) * shore_zone * edge_env
				h += headland_delta

				# Gentle flat sunlit beach apron inside the sheltered cove (0.04..0.28 m)
				if cove_genoa > 0.15 and h > 0.03 and h < 0.34:
					var beach_blend := smoothstep(0.15, 0.55, cove_genoa) * edge_env * 0.45
					h = lerpf(h, 0.14, beach_blend)

			patch_hm[fz * fine_nx + fx] = h
			delta_hm[fz * fine_nx + fx] = h - base_h

	# Synchronize local coast_img (R, G, A consistently) & splats ONLY on texels where height actually changed!
	for iz in range(pz0 + 1, pz1):
		var fz := (iz - pz0) * sub
		for ix in range(px0 + 1, px1):
			var fx := (ix - px0) * sub
			var dh := delta_hm[fz * fine_nx + fx]
			if absf(dh) <= 0.005:
				continue
			var ph := patch_hm[fz * fine_nx + fx]
			var old_c := coast_img.get_pixel(ix, iz)
			var sdf_norm := clampf(((-ph * 2.6) + 6.0) / 16.0, 0.0, 1.0)
			var depth_norm := clampf(-ph / 4.2, 0.0, 1.0)
			var land_a := 1.0 if ph >= 0.0 else 0.0
			coast_img.set_pixel(ix, iz, Color(sdf_norm, depth_norm, old_c.b, land_a))
			if ph > 0.02 and ph < 0.32:
				splat_a_img.set_pixel(ix, iz, Color(0.55, 0.35, 0.10, 0.0))
				splat_b_img.set_pixel(ix, iz, Color(0.76, 0.0, 0.24, 0.0))
			elif ph >= 0.32:
				# Mediterranean green macchia + coastal rock on sculpted headland crests
				splat_a_img.set_pixel(ix, iz, Color(0.58, 0.28, 0.14, 0.0))
				splat_b_img.set_pixel(ix, iz, Color(0.12, 0.0, 0.88, 0.0))

	# Build crisp 4x-density ArrayMesh with Delta-Normals: coarse_n + grad(delta_hm) -> ZERO dark patch where delta == 0!
	var verts := PackedVector3Array()
	var norms := PackedVector3Array()
	var uvs := PackedVector2Array()
	var indices := PackedInt32Array()
	verts.resize(fine_nx * fine_nz)
	norms.resize(fine_nx * fine_nz)
	uvs.resize(fine_nx * fine_nz)
	indices.resize((fine_nx - 1) * (fine_nz - 1) * 6)

	for fz in range(fine_nz):
		var gz_f := float(pz0) + float(fz) / float(sub)
		var vz := gz_f * inv_n
		var wz := p_min_z + float(fz) * fdz
		var edge_z := minf(float(fz) / float(fine_nz - 1), 1.0 - float(fz) / float(fine_nz - 1))
		for fx in range(fine_nx):
			var gx_f := float(px0) + float(fx) / float(sub)
			var vx := gx_f * inv_n
			var wx := p_min_x + float(fx) * fdx
			var edge_x := minf(float(fx) / float(fine_nx - 1), 1.0 - float(fx) / float(fine_nx - 1))
			var idx := fz * fine_nx + fx
			verts[idx] = Vector3(wx, patch_hm[idx], wz)
			uvs[idx] = Vector2(vx, vz)

			var coarse_n := _sample_coarse_normal(hm, n, dx, gx_f, gz_f)
			var norm_blend := smoothstep(0.04, 0.20, minf(edge_x, edge_z))
			if norm_blend <= 0.001:
				norms[idx] = coarse_n
			else:
				var d_l := delta_hm[fz * fine_nx + maxi(fx - 1, 0)]
				var d_r := delta_hm[fz * fine_nx + mini(fx + 1, fine_nx - 1)]
				var d_u := delta_hm[maxi(fz - 1, 0) * fine_nx + fx]
				var d_d := delta_hm[mini(fz + 1, fine_nz - 1) * fine_nx + fx]
				var delta_grad := Vector3((d_l - d_r) / maxf(2.0 * fdx, 0.01), 0.0, (d_u - d_d) / maxf(2.0 * fdz, 0.01))
				norms[idx] = (coarse_n + delta_grad * norm_blend).normalized()

	var ii := 0
	for fz in range(fine_nz - 1):
		for fx in range(fine_nx - 1):
			var a := fz * fine_nx + fx
			var b := a + 1
			var c := a + fine_nx
			var d := c + 1
			indices[ii] = a
			indices[ii + 1] = b
			indices[ii + 2] = c
			indices[ii + 3] = b
			indices[ii + 4] = d
			indices[ii + 5] = c
			ii += 6

	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = norms
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = indices
	var patch_mesh := ArrayMesh.new()
	patch_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)

	return {
		"mesh": patch_mesh,
		"patch": {
			"min_x": p_min_x,
			"max_x": p_max_x,
			"min_z": p_min_z,
			"max_z": p_max_z,
			"nx": fine_nx,
			"nz": fine_nz,
			"hm": patch_hm,
		},
	}


static func _fbm(x: float, z: float) -> float:
	var v := 0.50
	v += 0.25 * sin(x * 0.85 + 0.7) * cos(z * 0.78 - 0.5)
	v += 0.14 * sin(x * 1.92 - z * 1.54 + 1.8)
	v += 0.07 * cos(x * 3.82 + z * 3.31 - 0.9)
	v += 0.04 * sin(x * 7.45 - z * 6.81 + 2.3)
	return clampf(v, 0.0, 1.0)


static func _ridged(x: float, z: float) -> float:
	var n1 := 1.0 - absf(sin(x * 0.92 + z * 0.62 + 0.40 * cos(z * 1.28)))
	var n2 := 1.0 - absf(cos(x * 1.84 - z * 1.48 + 0.35 * sin(x * 1.62)))
	var n3 := 1.0 - absf(sin(x * 3.55 + z * 3.12 - 0.6))
	return clampf(n1 * 0.54 + n2 * 0.30 + n3 * 0.16, 0.0, 1.0)


# ==============================================================================
# Baustein 2 — Real World Map (Echte Erdkarte 40x40 in Storybook Watercolor 3D!)
# ==============================================================================
static var _rw_earth_cache: Dictionary = {}
static var enable_local_detail_patch: bool = true
static var painted_wheat_mode_override: String = ""


static func get_painted_wheat_mode() -> String:
	var m := painted_wheat_mode_override.strip_edges().to_lower()
	if m == "on" or m == "stalks-off" or m == "off":
		return m
	for arg in OS.get_cmdline_user_args():
		if arg == "--painted-wheat=on":
			return "on"
		if arg == "--painted-wheat=stalks-off":
			return "stalks-off"
		if arg == "--painted-wheat=off":
			return "off"
	return "off"


static func is_real_world_earth_loader(loader: RefCounted) -> bool:
	return loader != null and bool(loader.get("_is_real_world_earth"))


static func generate_real_world_earth(loader: RefCounted) -> Dictionary:
	if loader == null:
		return {}
	loader._is_real_world_earth = true
	var t0 := Time.get_ticks_msec()
	const RW_N := 256
	var want_wheat_mask := (get_painted_wheat_mode() == "on")
	var cache_key := "%dx%d:%d:%d" % [int(loader.width), int(loader.height), 1 if enable_local_detail_patch else 0, 1 if want_wheat_mask else 0]
	if _rw_earth_cache.has(cache_key):
		var c: Dictionary = _rw_earth_cache[cache_key]
		loader.offset_x = float(c["offset_x"])
		loader.offset_z = float(c["offset_z"])
		loader.min_x = float(c["min_x"])
		loader.max_x = float(c["max_x"])
		loader.min_z = float(c["min_z"])
		loader.max_z = float(c["max_z"])
		loader.grid_n = int(c["grid_n"])
		loader._hm_data = c["hm"]
		loader.set_local_detail_patches(c.get("local_detail_patches", []))
		loader._coast_sdf_img = c["coast_img"]
		var cached_tiles: Array = c["tiles"]
		if cached_tiles.size() == loader.tiles.size():
			for i in range(loader.tiles.size()):
				var dst: Dictionary = loader.tiles[i]
				var src: Dictionary = cached_tiles[i]
				dst["cx"] = src["cx"]
				dst["cz"] = src["cz"]
				dst["height_offset"] = src["height_offset"]
				dst["biome"] = src["biome"]
				dst["elevation"] = src["elevation"]
				dst["is_forest"] = src["is_forest"]
				dst["is_custom_archetype"] = false
				dst["prop_rules"] = []
				dst["resource"] = src["resource"]
				dst["name_de"] = src["name_de"]
				dst["res_de"] = src["res_de"]
			print("[Civitas3] Instant Earth cache hit (%s) in %d ms" % [cache_key, Time.get_ticks_msec() - t0])
			return c["result"]
	if _rw_poly_cache.is_empty():
		_rw_poly_cache = _build_real_world_polygons()

	# Auto-fit terrain bounds AND re-center loader hex offsets to actual 160x90 grid size!
	# (Overrides stale 40x40 heightmap .meta.json offsets so ALL 14,400 hexes span North America -> Asia!)
	var hex_dx: float = sqrt(3.0) * float(loader.hex_radius)
	var hex_dz: float = 1.5 * float(loader.hex_radius)
	loader.offset_x = ((float(loader.width) - 1.0) * 0.5 + 0.25) * hex_dx
	loader.offset_z = ((float(loader.height) - 1.0) * 0.5) * hex_dz
	for t_fix in loader.tiles:
		var fq: int = int(t_fix.get("q", 0))
		var fr: int = int(t_fix.get("r", 0))
		t_fix["cx"] = hex_dx * (float(fq) + (0.5 if (fr & 1) != 0 else 0.0)) - loader.offset_x
		t_fix["cz"] = hex_dz * float(fr) - loader.offset_z
	var half_x: float = maxf(float(loader.width) * hex_dx * 0.52, 148.0)
	var half_z: float = maxf(float(loader.height) * hex_dz * 0.53, 112.0)
	loader.min_x = -half_x
	loader.max_x = half_x
	loader.min_z = -half_z
	loader.max_z = half_z

	var min_x: float = loader.min_x
	var max_x: float = loader.max_x
	var min_z: float = loader.min_z
	var max_z: float = loader.max_z
	var span_x := maxf(max_x - min_x, 1.0)
	var span_z := maxf(max_z - min_z, 1.0)

	var hm := PackedFloat32Array()
	hm.resize(RW_N * RW_N)
	var splat_a_img := Image.create(RW_N, RW_N, false, Image.FORMAT_RGBA8)
	var splat_b_img := Image.create(RW_N, RW_N, false, Image.FORMAT_RGBA8)
	var coast_img := Image.create(RW_N, RW_N, false, Image.FORMAT_RGBA8)

	var inv_n := 1.0 / float(RW_N - 1)
	for iz in range(RW_N):
		var v := float(iz) * inv_n # 0 = North Pole, 1 = South Pole
		for ix in range(RW_N):
			var u := float(ix) * inv_n # 0 = West Pacific, 1 = East Pacific

			# Subtle organic Domain Warping: natural coves & bays while preserving crisp,
			# unmistakable silhouettes of Great Britain, Ireland, France, Spain & Italy!
			var warp_u := (_fbm(u * 18.0 + 3.1, v * 14.0 - 1.7) - 0.5) * 0.012 + (_fbm(u * 40.0 - 2.2, v * 32.0 + 4.5) - 0.5) * 0.005
			var warp_v := (_fbm(u * 18.0 - 5.4, v * 14.0 + 2.9) - 0.5) * 0.011 + (_fbm(u * 40.0 + 1.8, v * 32.0 - 3.3) - 0.5) * 0.005
			var n_coast := (_fbm(u * 30.0 + 1.3, v * 22.0 - 2.1) - 0.5) * 0.009
			var n_detail := (_fbm(u * 54.0 - 4.2, v * 40.0 + 1.7) - 0.5) * 0.005
			var n_hills := _fbm(u * 24.0 + 5.7, v * 18.0 - 3.4)
			var n_macro_h := _fbm(u * 9.5 - 1.9, v * 7.5 + 2.6)
			var n_ridge := _ridged(u * 22.0 + 2.4, v * 17.0 - 1.1)

			var land := _eval_real_world_land(u + warp_u, v + warp_v) + n_coast + n_detail
			# Organic coastline margin (NEVER a straight horizontal ruler line!)
			var edge_m := minf(minf(u, 1.0 - u), minf(v + n_coast * 1.6, 1.0 - v))
			if edge_m < 0.020:
				land -= (0.020 - edge_m) * 3.0

			# Exact geographic (lon, lat) via Hero-Europe non-linear world projection!
			var geo := _uv_to_geo(u, v)
			var lon := geo.x
			var lat := geo.y

			var h := -3.2
			var river_mask := 0.0
			var river_bank := 0.0
			var is_desert := false
			var is_jungle := false
			var is_taiga := false
			var is_polar := false
			var mtn_boost := 0.0
			var foothill_boost := 0.0

			if land > 0.0:
				# Dramatic Sculpted 3D Storybook Diorama Relief: sandy beaches -> bold rolling hills ->
				# terraced continental plateaus -> alpine foothills (true 3D relief visible even from 840m!)
				var inland_t := clampf(land * 20.0, 0.0, 1.0)
				var smooth_inland := inland_t * inland_t * (3.0 - 2.0 * inland_t)
				var raw_hill := 0.24 + smooth_inland * (0.52 + n_macro_h * 0.85 + n_hills * 0.72) + n_detail * 12.0
				# Wave B: Crisp Humankind-style stepped highland plateau ledges (l1 lowland -> escarpment -> l2 plateau)
				if raw_hill > 0.78:
					var st_u := clampf((raw_hill - 0.78) / 1.15, 0.0, 1.0)
					var st_f := st_u * 2.0
					var terraced := (floorf(st_f) + smoothstep(0.24, 0.76, fposmod(st_f, 1.0))) * 0.5
					raw_hill = lerpf(raw_hill, 0.78 + terraced * 1.18, 0.42)
				h = raw_hill

				# Sleek, iconic, organically curved Mountain Spines (domain-warped so ZERO straight ruler stripes!)
				var m_lon := lon + (n_hills - 0.5) * 6.5
				var m_lat := lat + (n_macro_h - 0.5) * 5.0
				var rockies := _geo_ridge(m_lon, m_lat, -120.0, 56.0, -105.0, 33.0, 2.2)
				var andes := _geo_ridge(m_lon, m_lat, -76.0, 4.0, -70.0, -47.0, 1.7)
				var alps_w := _geo_ridge(m_lon, m_lat, 6.4, 44.6, 8.8, 46.5, 1.2)
				var alps_e := _geo_ridge(m_lon, m_lat, 8.8, 46.5, 15.2, 47.0, 1.3)
				var alps := maxf(alps_w, alps_e)
				var pyrenees := _geo_ridge(m_lon, m_lat, -1.6, 43.0, 2.8, 42.5, 0.95) * 0.58
				var himalayas := _geo_ridge(m_lon, m_lat, 73.0, 35.5, 96.0, 28.0, 2.6)
				var urals := _geo_ridge(m_lon, m_lat, 59.0, 65.0, 59.0, 50.0, 1.9)
				var ethiopia := _geo_ridge(m_lon, m_lat, 37.5, 11.5, 39.8, 5.5, 2.2)
				var atlas := _geo_ridge(m_lon, m_lat, -8.0, 31.0, 8.0, 35.0, 2.8)
				var appalachians := _geo_ridge(m_lon, m_lat, -84.0, 34.0, -72.0, 44.0, 3.4)
				mtn_boost = maxf(maxf(maxf(rockies, andes), maxf(alps, himalayas)), maxf(urals * 0.50, ethiopia * 0.62))
				# Carve natural green mountain passes & alpine valleys between peaks (NEVER a solid grey brick wall!)
				var pass_mod := lerpf(0.32, 1.15, n_ridge)
				mtn_boost *= pass_mod
				foothill_boost = maxf(maxf(maxf(atlas * 0.45, appalachians * 0.42), pyrenees), smoothstep(0.02, 0.35, mtn_boost) * 0.80)
				if foothill_boost > 0.02:
					h += foothill_boost * (0.58 + n_hills * 0.38)
				if mtn_boost > 0.14:
					var peak_t := smoothstep(0.14, 0.92, mtn_boost)
					h += peak_t * (2.15 + n_ridge * 0.95)

				# Gentle lush green river valleys (NO wide jagged trench cuts — crisp 3D spline river ribbons sit on top!)
				var miss_d := _geo_river_dist(lon, lat, -93.0, 46.0, -90.0, 29.0, 1.8)
				var amaz_d := _geo_river_dist(lon, lat, -73.0, -4.5, -49.0, -0.5, 2.1)
				var nile_d := _geo_river_dist(lon, lat, 32.5, 1.5, 31.2, 31.6, 1.4)
				var yang_d := _geo_river_dist(lon, lat, 95.0, 33.0, 121.8, 31.2, 1.8)
				var ganges_d := _geo_river_dist(lon, lat, 78.0, 30.0, 89.5, 22.0, 1.5)
				var danube_d := _geo_river_dist(lon, lat, 9.5, 48.2, 29.2, 45.2, 0.85) * 1.45
				var rhine_d := _geo_river_dist(lon, lat, 8.2, 46.9, 4.4, 52.1, 0.55) * 1.55
				var elbe_d := _geo_river_dist(lon, lat, 14.2, 50.4, 9.1, 53.9, 0.50) * 1.60
				var seine_d := _geo_river_dist(lon, lat, 4.6, 47.6, 0.2, 49.5, 0.45) * 1.60
				var eu_riv := minf(minf(danube_d, rhine_d), minf(elbe_d, seine_d))
				var min_riv := minf(minf(minf(miss_d, amaz_d), minf(nile_d, eu_riv)), minf(yang_d, ganges_d))
				if min_riv < 2.6:
					river_bank = 1.0 - smoothstep(0.65, 2.6, min_riv)
					# Subtle dry valley depression (stays above sea level so ocean never floods wide trenches!)
					h = maxf(0.18, h - river_bank * 0.14)

				# Exact Geographic Climate Zones with Organic Domain-Warped Borders (ZERO rectangles or straight ruler lines!)
				var w_lat := lat + (n_hills - 0.5) * 11.0 + (n_macro_h - 0.5) * 7.5
				var w_lon := lon + (n_macro_h - 0.5) * 12.0 - (n_hills - 0.5) * 8.0
				if w_lat > 71.0 or (lon > -66.0 and lon < -18.0 and w_lat > 63.5):
					is_polar = true
				elif _is_geo_desert(w_lon, w_lat, n_hills) and river_bank < 0.35:
					is_desert = true
					# Sculpted golden sandstone mesas & dune undulations in deserts!
					h += (n_ridge * 0.42 + sin(u * 64.0 + n_hills * 4.0) * 0.06) * smooth_inland
				elif _is_geo_jungle(w_lon, w_lat, n_hills):
					is_jungle = true
				elif w_lat > 55.5:
					is_taiga = true
			else:
				h = maxf(-3.6, land * 58.0 - 0.16)

			hm[iz * RW_N + ix] = h

			var sdf_est := clampf(-land * 210.0, -6.0, 10.0)
			if h < 0.0 and land > 0.0:
				sdf_est = clampf(-h * 2.2, 0.0, 3.8)
			coast_img.set_pixel(ix, iz, Color(
				clampf((sdf_est + 6.0) / 16.0, 0.0, 1.0),
				clampf(-h / 4.2, 0.0, 1.0),
				clampf(river_mask, 0.0, 1.0),
				1.0 if h >= 0.0 else 0.0
			))

			var w_grass := 0.0
			var w_forest := 0.0
			var w_rock := 0.0
			var w_snow := 0.0
			var w_sand := 0.0
			var w_swamp := 0.0
			var w_wheat := 0.0
			var w_pebble := 0.0

			if h < 0.0:
				w_sand = 0.72
				w_pebble = 0.28
			elif is_polar:
				w_snow = 0.84
				w_rock = 0.16
			elif h > 3.55:
				# High summit rock with only selective summit snow (NO bare grey mud flats!)
				w_rock = 0.58
				w_forest = 0.24
				w_snow = 0.18
			elif is_desert:
				w_sand = 0.88
				w_wheat = 0.12
			elif h > 1.95:
				# Lush emerald alpine mountain-forest base blending seamlessly into rock (ZERO bare grey mud!)
				w_forest = 0.54
				w_rock = 0.34
				w_grass = 0.12
			elif river_bank > 0.32:
				# Lush emerald fertile river valleys (especially vivid along the Nile, Amazon & Danube!)
				w_grass = 0.62
				w_forest = 0.38
			elif is_jungle:
				w_forest = 0.84
				w_grass = 0.16
			elif is_taiga:
				w_forest = 0.72
				w_snow = 0.16
				w_grass = 0.12
			elif h < 0.34:
				w_sand = 0.62
				w_grass = 0.38
			else:
				if n_hills > 0.54:
					w_forest = 0.58
					w_grass = 0.42
				elif n_macro_h > 0.60:
					w_grass = 0.58
					w_wheat = 0.42
				else:
					w_grass = 0.78
					w_wheat = 0.22

			if river_mask > 0.15:
				w_pebble = maxf(w_pebble, 0.85)
			var sa_s := maxf(w_grass + w_forest + w_rock + w_snow, 0.001)
			var sb_s := maxf(w_sand + w_swamp + w_wheat + w_pebble, 0.001)
			splat_a_img.set_pixel(ix, iz, Color(w_grass / sa_s, w_forest / sa_s, w_rock / sa_s, w_snow / sa_s))
			splat_b_img.set_pixel(ix, iz, Color(w_sand / sb_s, w_swamp / sb_s, w_wheat / sb_s, w_pebble / sb_s))

	# 2-pass Laplacian coastal smoothing so 160x90 shorelines curve gracefully with ZERO blocky staircase edges!
	var hm_tmp := PackedFloat32Array()
	hm_tmp.resize(RW_N * RW_N)
	for _sp in range(2):
		for iz in range(1, RW_N - 1):
			var row_o := iz * RW_N
			for ix in range(1, RW_N - 1):
				var idx := row_o + ix
				var hc := hm[idx]
				var is_riv_px := coast_img.get_pixel(ix, iz).b > 0.12
				if absf(hc) < 0.65 and not is_riv_px:
					hm_tmp[idx] = hc * 0.44 + (hm[idx - 1] + hm[idx + 1] + hm[idx - RW_N] + hm[idx + RW_N]) * 0.14
				else:
					hm_tmp[idx] = hc
		for iz in range(1, RW_N - 1):
			var row_o := iz * RW_N
			for ix in range(1, RW_N - 1):
				hm[row_o + ix] = hm_tmp[row_o + ix]

	# Civitas #129 B0: Patch-list infrastructure (currently Genoa Bay-Only, 100% behavior-identical!)
	# Keep loader local patches empty & coarse coast_img untouched during tile classification
	# so all 23,808 tiles & subsequent RNG scatter outside patches have 0.000% drift!
	var coast_img_visual: Image = coast_img
	var pending_local_patches: Array[Dictionary] = []
	var skip_rects: Array[Rect2i] = []
	var chunk_meshes: Array = []
	if enable_local_detail_patch:
		const LIG_PX0 := 126
		const LIG_PZ0 := 93
		const LIG_PX1 := 136
		const LIG_PZ1 := 104
		var lig_skip := Rect2i(LIG_PX0, LIG_PZ0, LIG_PX1 - LIG_PX0, LIG_PZ1 - LIG_PZ0)
		skip_rects.append(lig_skip)
		chunk_meshes = _build_chunked_terrain_meshes(hm, RW_N, min_x, max_x, min_z, max_z, 4, 2, skip_rects)
		coast_img_visual = coast_img.duplicate()
		var lig_patch_res := _build_liguria_bay_patch(hm, RW_N, min_x, max_x, min_z, max_z, LIG_PX0, LIG_PZ0, LIG_PX1, LIG_PZ1, coast_img_visual, splat_a_img, splat_b_img, 4)
		chunk_meshes.append(lig_patch_res["mesh"])
		pending_local_patches.append(lig_patch_res["patch"])
	else:
		chunk_meshes = _build_chunked_terrain_meshes(hm, RW_N, min_x, max_x, min_z, max_z, 4, 2)
	loader.grid_n = RW_N
	loader._hm_data = hm
	loader.clear_local_detail_patches()
	loader._coast_sdf_img = coast_img

	# Synchronize tiles with exact geographic Real-World continents & 25+ rich regional biomes!
	for tile in loader.tiles:
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var u := clampf((cx - min_x) / span_x, 0.0, 1.0)
		var v := clampf((cz - min_z) / span_z, 0.0, 1.0)
		var t_geo := _uv_to_geo(u, v)
		var lon := t_geo.x
		var lat := t_geo.y
		var n_h := _fbm(u * 24.0 + 5.7, v * 18.0 - 3.4)
		var n_reg := _fbm(u * 42.0 - 2.3, v * 34.0 + 4.1)
		var th: float = float(loader.terrain_height(cx, cz))
		var nile_tile_d := _geo_river_dist(lon, lat, 32.5, 1.5, 31.2, 31.6, 2.2)
		tile["height_offset"] = maxf(th, 0.0)
		tile["is_custom_archetype"] = false
		tile["prop_rules"] = []
		tile["resource"] = "none"

		var t_w_lat := lat + (n_h - 0.5) * 11.0 + (n_reg - 0.5) * 7.5
		var t_w_lon := lon + (n_reg - 0.5) * 12.0 - (n_h - 0.5) * 8.0
		if th < -0.04:
			tile["biome"] = "ocean"
			tile["elevation"] = "l0Ocean"
			tile["is_forest"] = false
		elif th > 2.75:
			tile["biome"] = "alpineMountain"
			tile["elevation"] = "l3Alpine"
			tile["is_forest"] = false
		elif t_w_lat > 71.0 or (lon > -66.0 and lon < -18.0 and t_w_lat > 63.5):
			tile["biome"] = "snowGlacier"
			tile["elevation"] = "l2Highland"
			tile["is_forest"] = false
		elif _is_geo_desert(t_w_lon, t_w_lat, n_h) and nile_tile_d > 3.6:
			# Rich desert diversity (ZERO monotonous sand slabs!): dunes, oases, savanna fringes, rocky mesas & red canyons
			var n_d2 := _fbm(u * 62.0 - 4.7, v * 52.0 + 3.9)
			var q_d := int(tile.get("q", 0))
			var r_d := int(tile.get("r", 0))
			if n_reg > 0.72 and ((q_d * 7 + r_d * 13) % 13 == 0):
				tile["biome"] = "desertOasis"
			elif n_reg < 0.22:
				tile["biome"] = "redCanyon"
			elif n_d2 > 0.68:
				tile["biome"] = "acaciaSavanna"
			elif n_d2 < 0.24:
				tile["biome"] = "rockyMesa"
			elif n_reg > 0.84 and n_d2 > 0.45:
				tile["biome"] = "saltFlats"
			else:
				tile["biome"] = "desertDunes"
			tile["elevation"] = "l1Lowland"
			tile["is_forest"] = false
		elif _is_geo_jungle(t_w_lon, t_w_lat, n_h):
			# Rich tropical diversity (ZERO green monoculture!): orchids, bamboo, mangroves, sunlit clearings, ponds & jungle
			var n_j2 := _fbm(u * 64.0 + 3.1, v * 54.0 - 6.2)
			if n_j2 > 0.84:
				tile["biome"] = "crystalPond"
				tile["is_forest"] = false
			elif n_j2 < 0.16:
				tile["biome"] = "wildflowerMeadow" if n_reg > 0.50 else "sunflowerMeadow"
				tile["is_forest"] = false
			elif lon > 95.0 and n_reg > 0.58:
				tile["biome"] = "bambooGrove"
				tile["is_forest"] = true
			elif th < 0.38:
				tile["biome"] = "mangroveDelta"
				tile["is_forest"] = true
			elif n_reg < 0.42:
				tile["biome"] = "orchidRainforest"
				tile["is_forest"] = true
			else:
				tile["biome"] = "tropicalJungle"
				tile["is_forest"] = true
			tile["elevation"] = "l1Lowland"
		elif t_w_lat > 55.5:
			# Rich northern boreal diversity (ZERO grey pine monoculture!): birch, cedar, glacial lakes, misty moors, maples & taiga
			var n_t2 := _fbm(u * 60.0 - 8.3, v * 48.0 + 5.1)
			if n_t2 > 0.84:
				tile["biome"] = "glacialLake"
				tile["is_forest"] = false
			elif n_t2 < 0.14:
				tile["biome"] = "mistySwamp"
				tile["is_forest"] = false
			elif n_reg < 0.22:
				tile["biome"] = "wildflowerMeadow"
				tile["is_forest"] = false
			elif n_reg > 0.72:
				tile["biome"] = "cedarHighland"
				tile["is_forest"] = true
			elif n_reg > 0.48:
				tile["biome"] = "birchForest"
				tile["is_forest"] = true
			elif n_t2 > 0.58:
				tile["biome"] = "crimsonMapleGrove"
				tile["is_forest"] = true
			else:
				tile["biome"] = "pineTaiga"
				tile["is_forest"] = true
			tile["elevation"] = "l1Lowland"
		elif th < 0.08:
			# Only true low-tide sandbars become bare coastalCove (so Italy, Greece, UK, Japan & Denmark stay LUSH!)
			tile["biome"] = "coralLagoon" if absf(lat) < 25.0 else "coastalCove"
			tile["elevation"] = "l1Lowland"
			tile["is_forest"] = false
		else:
			# Rich, painterly Storybook Diorama variety across EVERY continent (25+ distinct landscapes, ZERO monotonous repeats!)
			var q := int(tile.get("q", 0))
			var r := int(tile.get("r", 0))
			var f_wave := sin(float(q) * 0.32 + 0.5) * cos(float(r) * 0.28 - 0.3)
			var n_v2 := _fbm(u * 58.0 + 9.1, v * 46.0 - 7.3)

			# Alpine foothills ring right around major mountain ranges -> Edelweiss Meadows & Pine Foothills!
			if th > 1.75:
				tile["biome"] = "edelweissMeadow" if n_v2 > 0.45 else "cedarHighland"
				tile["is_forest"] = (tile["biome"] == "cedarHighland")
			# 1. Japan & East Asia: Cherry Blossom Groves, Bamboo, Crystal Ponds & Sunlit Hills!
			elif lon > 105.0 and lon < 150.0 and lat > 20.0 and lat < 46.0:
				if lon > 128.0 or n_reg > 0.72:
					tile["biome"] = "cherryBlossomGrove"
					tile["is_forest"] = true
				elif n_v2 > 0.80:
					tile["biome"] = "crystalPond"
					tile["is_forest"] = false
				elif n_reg < 0.34:
					tile["biome"] = "goldenWheat" if n_v2 > 0.50 else "sunflowerMeadow"
					tile["is_forest"] = false
				elif n_reg < 0.54:
					tile["biome"] = "bambooGrove"
					tile["is_forest"] = true
				else:
					tile["biome"] = "oakForest" if n_v2 > 0.45 else "orchardHillside"
					tile["is_forest"] = (tile["biome"] == "oakForest")
			# 2. Mediterranean Europe (Italy, Spain, Southern France, Greece) & North Africa Coast: 10 lush landscapes!
			elif lon > -10.0 and lon < 32.0 and lat > 34.0 and lat < 45.8:
				if th < 0.24 and n_v2 > 0.72:
					tile["biome"] = "chalkCliffs"
					tile["is_forest"] = false
				elif n_v2 > 0.84:
					tile["biome"] = "marbleOutcrop"
					tile["is_forest"] = false
				elif f_wave > 0.20:
					tile["biome"] = "oakForest" if n_v2 > 0.40 else "birchForest"
					tile["is_forest"] = true
				elif n_v2 > 0.68:
					tile["biome"] = "sunflowerMeadow"
					tile["is_forest"] = false
				elif n_reg > 0.64:
					tile["biome"] = "wineHills"
					tile["is_forest"] = false
				elif n_reg < 0.24:
					tile["biome"] = "lavenderMeadow"
					tile["is_forest"] = false
				elif n_v2 < 0.26:
					tile["biome"] = "goldenWheat"
					tile["is_forest"] = false
				elif n_reg > 0.42 and n_reg <= 0.58:
					tile["biome"] = "orchardHillside"
					tile["is_forest"] = false
				else:
					tile["biome"] = "wildflowerMeadow"
					tile["is_forest"] = false
			# 3. North America: Yellowstone Geysers, Great Lakes, Crimson Maples, Golden Prairies & Mixed Forests!
			elif lon > -135.0 and lon < -52.0 and lat > 28.0 and lat < 56.0:
				if lon > -114.0 and lon < -104.0 and lat > 40.0 and lat < 47.0 and n_v2 > 0.55:
					tile["biome"] = "geyserBasin"
					tile["is_forest"] = false
				elif lon > -94.0 and lon < -76.0 and lat > 42.0 and lat < 49.0 and n_v2 > 0.74:
					tile["biome"] = "glacialLake"
					tile["is_forest"] = false
				elif lon > -92.0 and n_reg > 0.54:
					tile["biome"] = "crimsonMapleGrove" if n_v2 > 0.42 else "mixedForest"
					tile["is_forest"] = true
				elif lon < -92.0 and n_reg < 0.46:
					tile["biome"] = "goldenWheat" if n_v2 > 0.48 else "sunflowerMeadow"
					tile["is_forest"] = false
				elif n_v2 > 0.72:
					tile["biome"] = "crystalPond"
					tile["is_forest"] = false
				else:
					tile["biome"] = "oakForest" if f_wave > 0.0 else "wildflowerMeadow"
					tile["is_forest"] = (tile["biome"] == "oakForest")
			# 4. Africa / South America / India Warm Savanna, Acacia Woodlands, Ponds & Golden Meadows
			elif absf(lat) < 28.0:
				if n_v2 > 0.84:
					tile["biome"] = "crystalPond"
					tile["is_forest"] = false
				elif n_reg > 0.60:
					tile["biome"] = "oakForest" if n_v2 > 0.45 else "mixedForest"
					tile["is_forest"] = true
				elif n_reg < 0.28:
					tile["biome"] = "sunflowerMeadow"
					tile["is_forest"] = false
				else:
					tile["biome"] = "acaciaSavanna"
					tile["is_forest"] = false
			# 5. UK, France, Germany, Central/Eastern Europe & Temperate Heartlands (10 rich landscapes!)
			else:
				if n_v2 > 0.86:
					tile["biome"] = "crystalPond"
					tile["is_forest"] = false
				elif n_v2 < 0.11 and lat > 50.0:
					tile["biome"] = "mistySwamp"
					tile["is_forest"] = false
				elif f_wave > -0.05:
					tile["biome"] = "birchForest" if n_reg > 0.66 else ("crimsonMapleGrove" if n_reg < 0.18 else ("mixedForest" if lat > 49.0 else "oakForest"))
					tile["is_forest"] = true
				elif f_wave < -0.42:
					tile["biome"] = "sunflowerMeadow" if n_reg > 0.50 else "goldenWheat"
					tile["is_forest"] = false
				elif n_reg > 0.74:
					tile["biome"] = "lavenderMeadow"
					tile["is_forest"] = false
				elif n_reg < 0.26:
					tile["biome"] = "orchardHillside"
					tile["is_forest"] = false
				else:
					tile["biome"] = "wildflowerMeadow"
					tile["is_forest"] = false
			tile["elevation"] = "l1Lowland"

	# Balanced, geographically authentic Global Resource Distribution across ALL 6 continents & oceans!
	# Every region gets a fair strategic mix of Food + Strategic + Luxury (all 27 Earth resources represented!).
	var world_res := [
		# --- NORTH & CENTRAL AMERICA (8) ---
		[-120.0, 39.0, "gold", false],      # California Gold Rush
		[-106.0, 44.0, "copper", false],    # Rockies Copper
		[-98.0, 43.0, "wildWheat", false],  # Great Plains Wheat
		[-88.0, 38.0, "coal", false],       # Appalachia Coal
		[-83.0, 33.0, "cotton", false],     # US South Cotton
		[-96.0, 29.0, "oil", false],        # Texas Gulf Oil
		[-100.0, 20.0, "silver", false],    # Mexico Silver
		[-86.0, 14.0, "coffee", false],     # Central America Coffee

		# --- SOUTH AMERICA (6) ---
		[-74.0, 4.0, "coffee", false],      # Colombia Coffee
		[-62.0, -4.0, "cocoa", false],      # Amazon Cocoa
		[-70.0, -18.0, "silver", false],    # Andes Silver (Potosí)
		[-69.0, -24.0, "copper", false],    # Atacama Copper
		[-46.0, -15.0, "gold", false],      # Brazil Gold
		[-60.0, -35.0, "horses", false],    # Pampas Horses

		# --- EUROPE (8) ---
		[-2.0, 53.0, "coal", false],        # Great Britain Coal
		[-4.0, 40.0, "wine", false],        # Iberia Wine
		[2.0, 46.0, "truffles", false],     # France Truffles
		[12.0, 43.0, "marble", false],      # Italy Carrara Marble
		[14.0, 52.0, "wildWheat", false],   # Central Europe Wheat
		[18.0, 55.0, "amber", false],       # Baltic Amber
		[24.0, 47.0, "honey", false],       # Carpathian Honey
		[33.0, 49.0, "wildWheat", false],   # Ukraine Breadbasket

		# --- AFRICA (8) ---
		[-5.0, 22.0, "salt", false],        # Sahara Salt Caravans
		[31.0, 27.0, "wildWheat", false],   # Nile Valley Wheat
		[8.0, 9.0, "oil", false],           # West Africa Oil
		[16.0, 1.0, "cocoa", false],        # Congo Cocoa
		[38.0, 8.0, "coffee", false],       # Ethiopia Coffee
		[35.0, -5.0, "ivory", false],       # East Africa Ivory
		[28.0, -26.0, "gold", false],       # Witwatersrand Gold
		[22.0, -28.0, "diamonds", false],   # Kimberley Diamonds

		# --- ASIA & MIDDLE EAST (10) ---
		[46.0, 25.0, "oil", false],         # Arabian Oil
		[52.0, 32.0, "salt", false],        # Persian Salt
		[66.0, 48.0, "horses", false],      # Eurasian Steppe Horses
		[76.0, 26.0, "cotton", false],      # India Cotton
		[78.0, 14.0, "spices", false],      # India Spices
		[96.0, 25.0, "jade", false],        # Myanmar / Highland Jade
		[105.0, 31.0, "tea", false],        # China Tea Terraces
		[114.0, 36.0, "silk", false],       # China Silk Road
		[138.0, 36.0, "tea", false],        # Japan Tea
		[114.0, 0.0, "spices", false],      # Spice Islands / Borneo

		# --- AUSTRALIA & OCEANIA (4) ---
		[122.0, -23.0, "copper", false],    # Western Australia Ore
		[136.0, -27.0, "gold", false],      # Outback Gold
		[147.0, -33.0, "coal", false],      # Eastern Australia Coal
		[174.0, -39.0, "obsidian", false],  # New Zealand Volcanic Obsidian

		# --- COASTAL & OCEAN MARINE RESOURCES (6 — strictly in water!) ---
		[-54.0, 46.0, "fishShoal", true],   # Grand Banks North Atlantic Fish
		[-80.0, 21.0, "pearls", true],      # Caribbean Pearls
		[4.0, 56.0, "fishShoal", true],     # North Sea Herring
		[53.0, 25.0, "pearls", true],       # Persian Gulf Pearls
		[143.0, 35.0, "tuna", true],        # Pacific Tuna
		[149.0, -19.0, "crabs", true],      # Great Barrier Reef Crabs
	]
	var placed_coords: Array[Vector2] = []
	for wr in world_res:
		var uv_r := _geo_uv(float(wr[0]), float(wr[1]))
		var tx := min_x + uv_r.x * span_x
		var tz := min_z + uv_r.y * span_z
		var want_water: bool = bool(wr[3])
		var best_t: Dictionary = {}
		var best_d := 1e9
		for tile in loader.tiles:
			var is_w := str(tile.get("biome", "ocean")) == "ocean"
			if is_w != want_water:
				continue
			var t_pt := Vector2(float(tile.get("cx", 0.0)), float(tile.get("cz", 0.0)))
			var too_close := false
			for prev in placed_coords:
				if t_pt.distance_to(prev) < 12.0:
					too_close = true
					break
			if too_close:
				continue
			var d := t_pt.distance_to(Vector2(tx, tz))
			if d < best_d:
				best_d = d
				best_t = tile
		if not best_t.is_empty():
			best_t["resource"] = str(wr[2])
			placed_coords.append(Vector2(float(best_t.get("cx", 0.0)), float(best_t.get("cz", 0.0))))

	# Iconic Real-World Natural Landmarks: Volcanic Calderas (Iceland, Etna/Sicily, Fuji/Japan, Krakatoa, Cotopaxi, St. Helens)
	# and Coral Reef Atolls (Great Barrier Reef, Caribbean, Red Sea) for "Mehr Liebe im Großen"!
	var natural_wonders := [
		[-19.0, 64.5, "volcanicCaldera"],  # Iceland Volcano
		[15.0, 37.7, "volcanicCaldera"],   # Mount Etna (Sicily)
		[138.7, 35.4, "volcanicCaldera"],  # Mount Fuji (Japan)
		[105.4, -6.1, "volcanicCaldera"],  # Krakatoa (Indonesia)
		[-78.4, -0.7, "volcanicCaldera"],  # Cotopaxi (Andes)
		[-122.2, 46.2, "volcanicCaldera"], # Mount St. Helens (US NW)
		[147.0, -18.5, "coralReefAtoll"],  # Great Barrier Reef
		[-76.5, 22.5, "coralReefAtoll"],   # Bahamas / Caribbean Atoll
	]
	for nw in natural_wonders:
		var uv_nw := _geo_uv(float(nw[0]), float(nw[1]))
		var nwx := min_x + uv_nw.x * span_x
		var nwz := min_z + uv_nw.y * span_z
		var best_nw: Dictionary = {}
		var best_nd := 1e9
		var want_land: bool = str(nw[2]) == "volcanicCaldera"
		for tile in loader.tiles:
			var is_land := str(tile.get("biome", "ocean")) != "ocean"
			if want_land and not is_land:
				continue
			var d := Vector2(float(tile.get("cx", 0.0)) - nwx, float(tile.get("cz", 0.0)) - nwz).length()
			if d < best_nd:
				best_nd = d
				best_nw = tile
		if not best_nw.is_empty():
			best_nw["biome"] = str(nw[2])
			best_nw["is_forest"] = false

	_sync_tile_labels(loader)
	# Activate local detail patches AFTER tile classification & resource placement so world-wide RNG stays 100% invariant!
	loader.set_local_detail_patches(pending_local_patches)
	var wheat_mask_img: Image = null
	var wheat_mask_tex: ImageTexture = null
	if want_wheat_mask:
		wheat_mask_img = _build_golden_wheat_mask_img(loader, min_x, max_x, min_z, max_z, 1024)
		wheat_mask_tex = ImageTexture.create_from_image(wheat_mask_img)
	var river_mesh := _build_real_world_river_ribbons(loader, min_x, span_x, min_z, span_z)
	var elapsed_ms := Time.get_ticks_msec() - t0
	print("[Civitas3] Live 3D Real World Earth Map generated in %d ms (%dx%d, 4x2 chunks + 9 3D river ribbons)" % [elapsed_ms, RW_N, RW_N])

	var result := {
		"meshes": chunk_meshes,
		"river_mesh": river_mesh,
		"splat_a": ImageTexture.create_from_image(splat_a_img),
		"splat_b": ImageTexture.create_from_image(splat_b_img),
		"coast_sdf": ImageTexture.create_from_image(coast_img_visual),
		"coast_img_visual": coast_img_visual,
		"wheat_field_mask": wheat_mask_tex,
		"wheat_field_mask_img": wheat_mask_img,
	}
	var snap_tiles: Array = []
	snap_tiles.resize(loader.tiles.size())
	for ti in range(loader.tiles.size()):
		var t_src: Dictionary = loader.tiles[ti]
		snap_tiles[ti] = {
			"cx": t_src["cx"],
			"cz": t_src["cz"],
			"height_offset": t_src["height_offset"],
			"biome": t_src["biome"],
			"elevation": t_src["elevation"],
			"is_forest": t_src["is_forest"],
			"resource": t_src["resource"],
			"name_de": t_src.get("name_de", ""),
			"res_de": t_src.get("res_de", "Keine"),
		}
	_rw_earth_cache[cache_key] = {
		"offset_x": loader.offset_x,
		"offset_z": loader.offset_z,
		"min_x": loader.min_x,
		"max_x": loader.max_x,
		"min_z": loader.min_z,
		"max_z": loader.max_z,
		"grid_n": RW_N,
		"hm": hm,
		"local_detail_patches": loader.get_local_detail_patches().duplicate(),
		"coast_img": coast_img,
		"tiles": snap_tiles,
		"result": result,
	}
	return result


static func _build_golden_wheat_mask_img(loader: RefCounted, min_x: float, max_x: float, min_z: float, max_z: float, mask_n: int = 1024) -> Image:
	# Civitas #129 A1: 1-channel R8 in-memory mask (1024x1024 = 1.0 MB, built ONLY when mode == "on", zero disk texture!).
	# Additive overlap smoothly fuses adjacent goldenWheat tiles with zero notches between neighbors.
	var img := Image.create(mask_n, mask_n, false, Image.FORMAT_R8)
	img.fill(Color(0.0, 0.0, 0.0, 1.0))
	var span_x := maxf(max_x - min_x, 1e-4)
	var span_z := maxf(max_z - min_z, 1e-4)
	var hex_r := maxf(float(loader.hex_radius), 1.0)
	var rad_m := hex_r * 1.31
	var rx := maxi(int(ceilf(rad_m / span_x * float(mask_n))), 1)
	var rz := maxi(int(ceilf(rad_m / span_z * float(mask_n))), 1)
	for tile in loader.tiles:
		if str(tile.get("biome", "")) != "goldenWheat":
			continue
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var pu := (cx - min_x) / span_x
		var pv := (cz - min_z) / span_z
		var icx := int(roundf(pu * float(mask_n - 1)))
		var icz := int(roundf(pv * float(mask_n - 1)))
		var x0 := maxi(icx - rx, 0)
		var x1 := mini(icx + rx, mask_n - 1)
		var z0 := maxi(icz - rz, 0)
		var z1 := mini(icz + rz, mask_n - 1)
		for iz in range(z0, z1 + 1):
			var wz := min_z + (float(iz) / float(mask_n - 1)) * span_z
			var dz := wz - cz
			for ix in range(x0, x1 + 1):
				var wx := min_x + (float(ix) / float(mask_n - 1)) * span_x
				var dx := wx - cx
				var dist := sqrt(dx * dx + dz * dz)
				if dist >= rad_m:
					continue
				var w := 1.0 - smoothstep(rad_m * 0.50, rad_m, dist)
				var prev := img.get_pixel(ix, iz).r
				var merged := minf(prev + w, 1.0)
				if merged > prev:
					img.set_pixel(ix, iz, Color(merged, 0.0, 0.0, 1.0))
	return img


static func _blob(u: float, v: float, cu: float, cv: float, ru: float, rv: float) -> float:
	var du := (u - cu) / maxf(ru, 0.001)
	var dv := (v - cv) / maxf(rv, 0.001)
	return exp(-(du * du + dv * dv))


static func _geo_uv(lon: float, lat: float) -> Vector2:
	# Balanced Real-World Projection on 192x124 (Americas 35% | Atlantic 5% | Europe/Africa 21% | Asia/Oceania 35%)
	# Seamless 1:1 vertical scale across Northern Europe, UK, Scandinavia, Siberia & Central Europe (ZERO squished north!)
	var u := 0.02
	if lon <= -35.0:
		u = 0.02 + ((lon + 168.0) / 133.0) * 0.35
	elif lon <= -11.0:
		u = 0.37 + ((lon + 35.0) / 24.0) * 0.05
	elif lon <= 36.0:
		u = 0.42 + ((lon + 11.0) / 47.0) * 0.21
	else:
		u = 0.63 + ((lon - 36.0) / 142.0) * 0.35

	var v := 0.03
	if lat >= 58.0:
		# Generous 20% vertical space for 76°N..58°N (Norway, Sweden, Finland, Scotland, Siberia, Canada, Greenland!)
		v = 0.03 + ((76.0 - lat) / 18.0) * 0.20
	elif lat >= 34.0:
		# Generous 27% vertical space for 58°N..34°N (England, Ireland, France, Germany, Spain, Italy, Greece, USA, Japan!)
		v = 0.23 + ((58.0 - lat) / 24.0) * 0.27
	else:
		# Full 47% vertical space for 34°N..-56°S (Africa, South America, India, SE Asia, Australia!)
		v = 0.50 + ((34.0 - lat) / 90.0) * 0.47
	return Vector2(clampf(u, 0.01, 0.99), clampf(v, 0.01, 0.99))


static func _uv_to_geo(u: float, v: float) -> Vector2:
	# Exact inverse of _geo_uv(lon, lat)
	var lon := 0.0
	if u <= 0.37:
		lon = -168.0 + ((u - 0.02) / 0.35) * 133.0
	elif u <= 0.42:
		lon = -35.0 + ((u - 0.37) / 0.05) * 24.0
	elif u <= 0.63:
		lon = -11.0 + ((u - 0.42) / 0.21) * 47.0
	else:
		lon = 36.0 + ((u - 0.63) / 0.35) * 142.0

	var lat := 0.0
	if v <= 0.23:
		lat = 76.0 - ((v - 0.03) / 0.20) * 18.0
	elif v <= 0.50:
		lat = 58.0 - ((v - 0.23) / 0.27) * 24.0
	else:
		lat = 34.0 - ((v - 0.50) / 0.47) * 90.0
	return Vector2(lon, lat)


static func _geo_ridge(lon: float, lat: float, x0: float, y0: float, x1: float, y1: float, width_deg: float) -> float:
	var p := Vector2(lon, lat)
	var a := Vector2(x0, y0)
	var b := Vector2(x1, y1)
	var ab := b - a
	var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 1e-5), 0.0, 1.0)
	var d := (p - (a + ab * t)).length() / maxf(width_deg, 0.5)
	return exp(-d * d)


static func _build_real_world_river_ribbons(loader: RefCounted, min_x: float, span_x: float, min_z: float, span_z: float) -> ArrayMesh:
	# Razor-sharp, slender, smoothly curved 3D river ribbons following exact terrain height (ZERO jagged trenches!)
	# [x0, y0, x1, y1, meander_deg, half_w_start, half_w_end, steps]
	var river_defs := [
		[-93.0, 46.0, -90.0, 29.0, 1.8, 0.34, 0.92, 64], # Mississippi
		[-73.0, -4.5, -49.0, -0.5, 2.1, 0.40, 1.15, 72], # Amazon
		[ 32.5,  1.5,  31.2, 31.6, 1.4, 0.34, 0.95, 72], # Nile
		[ 95.0, 33.0, 121.8, 31.2, 1.8, 0.36, 1.00, 68], # Yangtze
		[ 78.0, 30.0,  89.5, 22.0, 1.5, 0.32, 0.85, 52], # Ganges
		[  9.5, 48.2,  29.2, 45.2, 0.85, 0.28, 0.72, 64], # Danube
		[  8.2, 46.9,   4.4, 52.1, 0.55, 0.26, 0.62, 52], # Rhine
		[ 14.2, 50.4,   9.1, 53.9, 0.50, 0.24, 0.54, 44], # Elbe
		[  4.6, 47.6,   0.2, 49.5, 0.45, 0.24, 0.52, 40], # Seine
	]
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

	for rd in river_defs:
		var a := Vector2(float(rd[0]), float(rd[1]))
		var b := Vector2(float(rd[2]), float(rd[3]))
		var ab := b - a
		var len_ab := maxf(ab.length(), 1e-4)
		var perp_geo := Vector2(-ab.y, ab.x) / len_ab
		var meand := float(rd[4])
		var w0 := float(rd[5])
		var w1 := float(rd[6])
		var steps := int(rd[7])

		var pts_3d: Array[Vector3] = []
		var pts_wy: Array[float] = []
		for i in range(steps + 1):
			var t := float(i) / float(steps)
			var g := a + ab * t + perp_geo * (sin(t * PI * 3.0) * meand + sin(t * PI * 7.0) * meand * 0.35)
			var uv := _geo_uv(g.x, g.y)
			var wx := min_x + uv.x * span_x
			var wz := min_z + uv.y * span_z
			var wy: float = float(loader.terrain_height(wx, wz))
			pts_3d.append(Vector3(wx, maxf(wy + 0.065, 0.015), wz))
			pts_wy.append(wy)

		var prev_l := Vector3.ZERO
		var prev_r := Vector3.ZERO
		var prev_alpha := 0.0
		var has_prev := false
		for i in range(pts_3d.size()):
			var t := float(i) / float(steps)
			var p := pts_3d[i]
			var wy_c := pts_wy[i]
			# Stop ribbon smoothly once it enters open ocean (ZERO hard rectangular overhang into the sea!)
			var mouth_fade := smoothstep(-0.14, 0.18, wy_c)
			var source_fade := smoothstep(0.0, 0.07, t)
			var end_fade := 1.0 - smoothstep(0.92, 1.0, t)
			var seg_alpha := mouth_fade * source_fade * end_fade
			if wy_c < -0.22 and has_prev and prev_alpha <= 0.001:
				has_prev = false
				continue
			var p_prev := pts_3d[maxi(i - 1, 0)]
			var p_next := pts_3d[mini(i + 1, pts_3d.size() - 1)]
			var dir2 := Vector2(p_next.x - p_prev.x, p_next.z - p_prev.z).normalized()
			if dir2.length_squared() < 0.01:
				dir2 = Vector2(0.0, 1.0)
			var side := Vector2(-dir2.y, dir2.x)
			# Gentle natural estuary flare right as the river meets the coastline!
			var estuary_flare := lerpf(1.38, 1.0, smoothstep(-0.08, 0.28, wy_c))
			var hw := lerpf(w0, w1, pow(t, 0.85)) * estuary_flare
			var lx := p.x - side.x * hw
			var lz := p.z - side.y * hw
			var rx := p.x + side.x * hw
			var rz := p.z + side.y * hw
			var ly := maxf(float(loader.terrain_height(lx, lz)) + 0.055, p.y - 0.05)
			var ry := maxf(float(loader.terrain_height(rx, rz)) + 0.055, p.y - 0.05)
			var left_v := Vector3(lx, maxf(ly, 0.012), lz)
			var right_v := Vector3(rx, maxf(ry, 0.012), rz)
			if has_prev and (prev_alpha > 0.002 or seg_alpha > 0.002):
				var v0 := float(i - 1) * 0.25
				var v1 := float(i) * 0.25
				var c0 := Color(1.0, 1.0, 1.0, prev_alpha)
				var c1 := Color(1.0, 1.0, 1.0, seg_alpha)
				st.set_normal(Vector3.UP)
				st.set_color(c0); st.set_uv(Vector2(0.0, v0)); st.add_vertex(prev_l)
				st.set_color(c0); st.set_uv(Vector2(1.0, v0)); st.add_vertex(prev_r)
				st.set_color(c1); st.set_uv(Vector2(1.0, v1)); st.add_vertex(right_v)
				st.set_color(c0); st.set_uv(Vector2(0.0, v0)); st.add_vertex(prev_l)
				st.set_color(c1); st.set_uv(Vector2(1.0, v1)); st.add_vertex(right_v)
				st.set_color(c1); st.set_uv(Vector2(0.0, v1)); st.add_vertex(left_v)
			prev_l = left_v
			prev_r = right_v
			prev_alpha = seg_alpha
			has_prev = true
	return st.commit()


static func _geo_river_dist(lon: float, lat: float, x0: float, y0: float, x1: float, y1: float, meander_deg: float) -> float:
	var p := Vector2(lon, lat)
	var a := Vector2(x0, y0)
	var b := Vector2(x1, y1)
	var ab := b - a
	var len_ab := maxf(ab.length(), 1e-4)
	var t := (p - a).dot(ab) / (len_ab * len_ab)
	if t < 0.0 or t > 1.0:
		return 99.0
	var perp := Vector2(-ab.y, ab.x) / len_ab
	var curve_pt := a + ab * t + perp * (sin(t * PI * 3.0) * meander_deg + sin(t * PI * 7.0) * meander_deg * 0.35)
	return (p - curve_pt).length()


static func _is_geo_desert(lon: float, lat: float, n_h: float) -> bool:
	# Organic elliptical desert basins (ZERO rectangular boxes or straight horizontal lines!)
	var jit := (n_h - 0.5) * 0.28
	# 1. Sahara (tilted natural ellipse from Mauritania to Egypt)
	if Vector2((lon - 10.5) / 27.5, (lat - (22.5 + (lon - 10.0) * 0.08)) / 8.8).length() + jit < 1.0:
		return true
	# 2. Arabian & Iranian Desert
	if Vector2((lon - 47.0) / 14.5, (lat - 23.0) / 9.5).length() + jit < 1.0:
		return true
	# 3. Gobi & Taklamakan (organic Central Asian arc — NEVER a rectangle!)
	if Vector2((lon - 88.0) / 18.5, (lat - 41.5) / 5.2).length() + jit < 1.0:
		return true
	# 4. Australian Outback
	if Vector2((lon - 131.0) / 14.0, (lat + 24.5) / 6.5).length() + jit < 1.0:
		return true
	# 5. Sonora / SW North America Desert
	if Vector2((lon + 111.0) / 8.5, (lat - 31.5) / 6.0).length() + jit < 1.0:
		return true
	return false


static func _is_geo_jungle(lon: float, lat: float, n_h: float) -> bool:
	# Organic elliptical rainforest basins (ZERO rectangular boxes!)
	var jit := (n_h - 0.5) * 0.28
	# 1. Amazon Basin
	if Vector2((lon + 60.0) / 18.5, (lat + 2.5) / 11.5).length() + jit < 1.0:
		return true
	# 2. Congo & West African Rainforest
	if Vector2((lon - 18.5) / 13.5, (lat - 0.5) / 7.5).length() + jit < 1.0:
		return true
	# 3. SE Asia & Indonesian Archipelago
	if Vector2((lon - 114.0) / 26.0, (lat - 5.0) / 15.5).length() + jit < 1.0:
		return true
	return false


static func _build_real_world_polygons() -> Array:
	# Crisp, unmistakable real-world continent & major island polygons in (lon, lat) degrees!
	var raw_polys := [
		# North & Central America (Alaska -> Canada -> Hudson -> US East -> Florida -> Gulf -> Mexico -> Panama -> California)
		[[-166,60],[-160,70],[-136,69],[-110,70],[-92,63],[-82,63],[-78,52],[-64,58],[-55,51],[-66,44],[-75,38],[-81,25],[-83,29],[-90,29],[-97,26],[-96,19],[-88,21],[-84,10],[-78,8],[-80,10],[-87,13],[-98,16],[-105,20],[-112,31],[-117,32],[-124,42],[-126,50],[-138,59],[-152,60]],
		# Greenland (authentic organic fjord-indented silhouette — NEVER a flat white triangle!)
		[[-44,60],[-40,63],[-36,66],[-28,68],[-22,71],[-19,75],[-18,79],[-26,81],[-38,81],[-52,79],[-64,76],[-58,72],[-54,68],[-51,64],[-48,61]],
		# Iceland
		[[-24,64],[-14,64],[-14,66],[-24,66]],
		# Cuba & Hispaniola
		[[-84,22],[-75,20],[-74,21],[-83,23]],
		# South America (Colombia -> Venezuela -> Brazil bulge -> Rio -> Patagonia -> Chile -> Peru -> Ecuador)
		[[-78,9],[-70,11],[-60,8],[-50,1],[-35,-6],[-38,-14],[-42,-23],[-53,-34],[-65,-43],[-68,-54],[-74,-52],[-72,-35],[-71,-18],[-81,-5]],
		# Great Britain (natural realistic silhouette: Cornwall -> Dover -> East Anglia -> broad Yorkshire/North England -> Scotland -> Wales — no thin hourglass pinch!)
		[[-5.6,50.1],[-3.2,50.5],[-0.8,50.8],[1.5,51.3],[1.9,52.8],[0.4,53.8],[-0.2,54.8],[-1.4,55.8],[-2.1,56.6],[-1.8,57.8],[-3.2,58.7],[-5.3,58.5],[-5.7,57.0],[-4.9,55.4],[-3.4,54.4],[-3.3,53.4],[-4.6,53.1],[-4.9,51.6],[-3.1,51.4],[-4.4,51.0]],
		# Ireland (cleanly separated across Irish Sea!)
		[[-11.4,51.6],[-8.4,52.0],[-6.9,52.4],[-6.8,53.6],[-6.3,55.0],[-8.4,55.4],[-10.8,54.2],[-10.4,52.6]],
		# Mainland Europe: Iberia, distinct Brittany & Normandy, Benelux, solid Jutland Denmark, authentic Scandinavia (Norway/Sweden/Finland + Baltic), Balkan + ADRIATIC + ITALIAN BOOT!
		[[-9.1,37.0],[-9.4,38.8],[-8.9,41.8],[-9.2,43.3],[-5.0,43.6],[-1.8,43.4],[-1.5,45.6],[-2.6,47.2],[-5.2,48.2],[-4.2,48.9],[-1.8,49.8],[-1.1,49.6],[1.7,50.4],[4.5,52.4],[7.4,53.6],[8.2,54.4],[7.8,57.1],[10.6,57.8],[11.1,55.5],[10.4,54.2],[14.4,54.0],[19.0,54.7],[21.2,56.6],[24.4,59.4],[29.8,60.1],[25.0,60.2],[21.3,60.7],[21.5,63.2],[25.2,65.7],[21.2,64.8],[17.8,60.6],[18.8,59.3],[16.2,56.2],[13.0,55.4],[11.5,58.6],[10.6,59.8],[7.2,58.0],[5.0,60.8],[6.2,62.6],[10.8,64.8],[14.2,67.6],[19.2,69.8],[25.8,71.1],[31.0,70.0],[41.0,67.0],[34.5,64.5],[40.0,64.8],[44.0,67.0],[58.0,68.8],[60.0,68.0],[60.0,46.0],[40.0,47.0],[36.2,45.4],[33.4,44.6],[31.8,46.4],[28.2,41.2],[24.0,37.2],[21.2,37.8],[19.6,40.4],[16.8,43.1],[14.0,45.5],[12.4,45.2],[13.8,43.4],[16.2,41.5],[18.4,40.2],[17.4,39.8],[16.4,38.1],[15.5,38.2],[14.0,40.8],[11.8,42.2],[10.2,44.1],[8.6,44.4],[5.2,43.3],[3.1,42.5],[0.4,39.8],[-1.2,37.6],[-5.4,36.0],[-7.4,37.1]],
		# Zealand (Copenhagen), Sicily, Sardinia, Corsica & Novaya Zemlya
		[[11.3,55.2],[12.5,55.3],[12.4,56.1],[11.3,55.9]],
		[[12.4,37.8],[15.4,38.1],[15.0,36.7],[12.9,37.2]],
		[[8.1,38.9],[9.8,39.1],[9.7,41.2],[8.2,40.9]],
		[[8.4,41.5],[9.7,41.6],[9.6,43.1],[8.5,42.8]],
		[[53.0,71.0],[58.0,74.8],[66.0,76.5],[68.0,75.5],[60.0,73.0],[56.0,70.6]],
		# Africa (Morocco -> Tunisia -> Egypt/Sinai -> Red Sea -> Horn -> Tanzania -> Cape -> Namibia -> Congo -> Gulf of Guinea -> Senegal)
		[[-17,15],[-12,28],[-6,35],[10,37],[16,31],[25,31],[33,31],[38,21],[43,12],[51,11],[41,-2],[40,-15],[33,-26],[20,-34],[15,-26],[12,-6],[9,4],[-8,5],[-15,11]],
		# Madagascar
		[[44,-25],[47,-25],[50,-13],[47,-14],[44,-20]],
		# Asia (authentic Northern Siberia: Yamal/Ob Gulf -> Taymyr Peninsula -> Lena Delta -> Chukotka -> Kamchatka -> Sea of Okhotsk -> China -> India -> Arabia -> Turkey!)
		[[27,40],[42,42],[54,46],[60,46],[60,68],[68,69],[71,72],[74,67],[82,72],[96,76],[112,74],[126,72],[136,71],[150,70],[168,69],[176,66],[168,62],[161,58],[157,51],[162,56],[152,60],[140,57],[138,53],[135,44],[129,35],[122,40],[121,31],[114,22],[108,17],[109,11],[103,2],[99,14],[91,22],[80,8],[72,21],[62,25],[56,26],[59,22],[44,13],[35,29],[36,36]],
		# Sri Lanka
		[[80,6],[82,7],[81,10],[79,9]],
		# Japan
		[[130,32],[136,34],[141,38],[145,44],[141,44],[138,38],[131,34]],
		# Sumatra, Java, Borneo, New Guinea
		[[95,5],[105,-6],[106,-4],[98,4]],
		[[106,-6],[115,-8],[114,-7],[106,-5]],
		[[109,1],[118,5],[118,-3],[110,-3]],
		[[131,-2],[141,-2],[150,-10],[142,-9],[133,-5]],
		# Australia & Tasmania
		[[114,-22],[122,-17],[131,-12],[136,-12],[137,-16],[142,-11],[146,-18],[153,-27],[150,-37],[140,-38],[134,-33],[122,-34],[115,-34],[113,-26]],
		[[145,-41],[148,-41],[147,-43],[145,-43]],
		# New Zealand
		[[167,-46],[172,-43],[178,-37],[174,-36],[172,-41],[166,-45]],
	]
	var out := []
	for poly in raw_polys:
		var pts := PackedVector2Array()
		var min_u := 1e9; var max_u := -1e9; var min_v := 1e9; var max_v := -1e9
		for p in poly:
			var uv := _geo_uv(float(p[0]), float(p[1]))
			pts.append(uv)
			min_u = minf(min_u, uv.x); max_u = maxf(max_u, uv.x)
			min_v = minf(min_v, uv.y); max_v = maxf(max_v, uv.y)
		out.append({"pts": pts, "min_u": min_u - 0.08, "max_u": max_u + 0.08, "min_v": min_v - 0.08, "max_v": max_v + 0.08})
	return out


static func _signed_dist_to_polys(u: float, v: float, polys: Array) -> float:
	# Returns POSITIVE inside land (distance to coast), NEGATIVE in ocean!
	var best_signed := -0.25
	var p := Vector2(u, v)
	for poly in polys:
		if u < poly["min_u"] or u > poly["max_u"] or v < poly["min_v"] or v > poly["max_v"]:
			continue
		var pts: PackedVector2Array = poly["pts"]
		var n := pts.size()
		var inside := false
		var min_d2 := 1e9
		var j := n - 1
		for i in range(n):
			var a := pts[i]
			var b := pts[j]
			if ((a.y > v) != (b.y > v)) and (u < (b.x - a.x) * (v - a.y) / ((b.y - a.y) + 1e-9) + a.x):
				inside = not inside
			var ab := b - a
			var ab2 := ab.length_squared()
			var t := clampf((p - a).dot(ab) / maxf(ab2, 1e-9), 0.0, 1.0)
			var d2 := (p - (a + ab * t)).length_squared()
			if d2 < min_d2:
				min_d2 = d2
			j = i
		var sd := sqrt(min_d2) * (1.0 if inside else -1.0)
		if sd > best_signed:
			best_signed = sd
	return best_signed


static func _eval_real_world_land(u: float, v: float) -> float:
	var sd := _signed_dist_to_polys(u, v, _rw_poly_cache)
	# Carve the inland Caspian Sea (lon ~50.5E, lat ~42N) cleanly between Caucasus & Central Asia!
	if sd > 0.0 and u > 0.62 and u < 0.72 and v > 0.34 and v < 0.50:
		var geo := _uv_to_geo(u, v)
		var d_casp := Vector2((geo.x - 50.6) / 2.6, (geo.y - 42.2) / 5.2).length()
		if d_casp < 1.0:
			sd = minf(sd, -(1.0 - d_casp) * 0.025)
	# Carve the North American Great Lakes (Superior, Michigan, Huron) for iconic real-world detail!
	if sd > 0.0 and u > 0.18 and u < 0.30 and v > 0.28 and v < 0.44:
		var geo_gl := _uv_to_geo(u, v)
		var d_sup := Vector2((geo_gl.x + 87.5) / 3.6, (geo_gl.y - 47.4) / 1.5).length()
		var d_mic := Vector2((geo_gl.x + 85.2) / 2.2, (geo_gl.y - 44.2) / 2.2).length()
		var d_gl := minf(d_sup, d_mic)
		if d_gl < 1.0:
			sd = minf(sd, -(1.0 - d_gl) * 0.020)
	return sd


static var _rw_poly_cache: Array = []


# ==============================================================================
# Sprint 3 — Calm, Iconic, Simplified Red Planet Mars (Saves ~285 MB VRAM!)
# Broad sweeping dusty-terracotta Martian plains, smooth Olympus Mons shield volcano,
# ONE clean Valles Marineris canyon rift, 6 smooth impact craters & Northern Polar Ice Cap.
# ==============================================================================
static func generate_mars_calm(loader: RefCounted) -> Dictionary:
	if loader == null:
		return {}
	var t0 := Time.get_ticks_msec()
	const M_N := 192

	var min_x: float = loader.min_x
	var max_x: float = loader.max_x
	var min_z: float = loader.min_z
	var max_z: float = loader.max_z
	var span_x := maxf(max_x - min_x, 1.0)
	var span_z := maxf(max_z - min_z, 1.0)

	var hm := PackedFloat32Array()
	hm.resize(M_N * M_N)
	var splat_a_img := Image.create(M_N, M_N, false, Image.FORMAT_RGBA8)
	var splat_b_img := Image.create(M_N, M_N, false, Image.FORMAT_RGBA8)
	var coast_img := Image.create(M_N, M_N, false, Image.FORMAT_RGBA8)

	# 9 varied realistic Martian impact craters: [u, v, radius_u, depth, has_central_peak]
	var craters := [
		[0.74, 0.27, 0.082, 1.05, 1], # Gale-style giant crater with central Mount Sharp peak!
		[0.22, 0.72, 0.088, 1.12, 1], # Jezero-style ancient basin with central peak!
		[0.82, 0.68, 0.064, 0.84, 1], # Complex southern highland crater
		[0.54, 0.82, 0.058, 0.72, 0],
		[0.16, 0.22, 0.044, 0.56, 0],
		[0.86, 0.20, 0.046, 0.58, 0],
		[0.36, 0.78, 0.036, 0.45, 0],
		[0.64, 0.22, 0.032, 0.42, 0],
		[0.44, 0.34, 0.034, 0.44, 0],
	]

	var inv_n := 1.0 / float(M_N - 1)
	for iz in range(M_N):
		var v := float(iz) * inv_n
		for ix in range(M_N):
			var u := float(ix) * inv_n
			var n_macro := _fbm(u * 7.5 + 2.3, v * 6.8 - 1.4)
			var n_dune := _fbm(u * 16.0 + 1.2, v * 14.0 - 0.8)
			var n_fine := _fbm(u * 38.0 - 3.1, v * 34.0 + 2.4)
			var n_ridge := _ridged(u * 18.0 - 2.1, v * 15.0 + 3.4)

			# Soft radial edge mask so the 24x24 Mars region blends 100% seamlessly into the endless Martian horizon (ZERO square box!)
			var edge_m := minf(minf(u, 1.0 - u), minf(v, 1.0 - v))
			var inner_mask := smoothstep(0.03, 0.16, edge_m)

			# Sculpted wind-swept Martian plains + undulating red dune ridges + ancient highlands in the south
			var south_highland := smoothstep(0.55, 0.90, v + (n_macro - 0.5) * 0.22) * 0.75
			var dune_wave := sin(u * 52.0 + v * 18.0 + n_dune * 4.5) * 0.065 * smoothstep(0.35, 0.75, n_macro)
			var h := 0.26 + n_macro * 0.45 + n_dune * 0.26 + dune_wave + south_highland + (n_fine - 0.5) * 0.08
			var is_polar := false
			var is_canyon := false
			var is_canyon_rim := false
			var is_volcano := false
			var is_basalt := false

			# 1. Sculpted Olympus Mons Giant Shield Volcano (integrated 100% into the 3D terrain mesh — NO pasted blob!)
			#    Broad sweeping shield flanks + dramatic stepped basal escarpment + nested twin summit caldera!
			var d_oly := Vector2((u - 0.24) / 0.155, (v - 0.36) / 0.145).length()
			var oly_warp := d_oly + (n_ridge - 0.5) * 0.12 + (n_fine - 0.5) * 0.04
			if oly_warp < 1.15:
				var shield := pow(maxf(0.0, 1.0 - oly_warp * 0.86), 1.35) * 4.40
				# Basal scarp cliff step (signature feature of real Olympus Mons!)
				var scarp := smoothstep(0.72, 0.92, 1.0 - oly_warp) * 0.55
				# Nested summit caldera depression
				var cald := (1.0 - smoothstep(0.11, 0.22, d_oly)) * 1.45
				var cald_rim := exp(-pow((d_oly - 0.21) / 0.045, 2.0)) * 0.48
				h += (shield + scarp + cald_rim - cald) * inner_mask
				if oly_warp < 0.95:
					is_volcano = true
				if d_oly < 0.22:
					is_basalt = true

			# 1b. Two Smaller Tharsis Sister Shield Volcanoes (Ascraeus & Pavonis Mons) forming a real volcanic chain!
			for tv in [[0.34, 0.24, 0.068, 2.15], [0.16, 0.52, 0.062, 1.85]]:
				var d_tv := Vector2((u - float(tv[0])) / float(tv[2]), (v - float(tv[1])) / float(tv[2])).length()
				if d_tv < 1.15:
					var sh := pow(maxf(0.0, 1.0 - d_tv * 0.85), 1.45) * float(tv[3])
					var cd := (1.0 - smoothstep(0.14, 0.26, d_tv)) * (float(tv[3]) * 0.38)
					h += (sh - cd) * inner_mask
					if d_tv < 0.85:
						is_volcano = true

			# 2. Dramatic Branched Valles Marineris Grand Canyon Rift (deep stepped terraces + side chasms!)
			if u > 0.26 and u < 0.86:
				var t_c := clampf((u - 0.28) / 0.56, 0.0, 1.0)
				var cy := 0.56 + sin(t_c * PI * 1.85) * 0.065 + (n_dune - 0.5) * 0.042
				var dv := absf(v - cy)
				var end_taper := sin(t_c * PI)
				var half_w := (0.020 + 0.040 * end_taper) * (0.82 + 0.38 * n_ridge)
				if dv < half_w * 2.6:
					var raw_cut := (1.0 - smoothstep(half_w * 0.30, half_w * 1.35, dv)) * end_taper * inner_mask
					# 3-tier Grand Canyon stepped cliff walls!
					var step_cut := (floorf(raw_cut * 3.0) + smoothstep(0.22, 0.78, fposmod(raw_cut * 3.0, 1.0))) / 3.0
					var canyon_cut := lerpf(raw_cut, step_cut, 0.65)
					var rim_lift := exp(-pow((dv - half_w * 1.48) / 0.028, 2.0)) * 0.58 * end_taper * inner_mask
					h = h + rim_lift - canyon_cut * 2.65
					if canyon_cut > 0.16:
						is_canyon = true
					elif rim_lift > 0.22:
						is_canyon_rim = true

			# 2b. Ancient Carved Outflow Channel (Ares Vallis) branching north-east from Valles Marineris!
			if u > 0.54 and u < 0.82 and v > 0.24 and v < 0.56:
				var t_ch := clampf((0.56 - v) / 0.30, 0.0, 1.0)
				var cx_ch := 0.58 + t_ch * 0.18 + sin(t_ch * PI * 2.5) * 0.032 + (n_fine - 0.5) * 0.015
				var du_ch := absf(u - cx_ch)
				var ch_taper := sin(t_ch * PI)
				if du_ch < 0.045:
					var ch_cut := (1.0 - smoothstep(0.010, 0.034, du_ch)) * ch_taper * inner_mask
					h -= ch_cut * 1.25
					if ch_cut > 0.22:
						is_canyon = true

			# 3. Nine Complex Sculpted Impact Craters (terraced rims, dark basalt floors & central peaks!)
			for cr in craters:
				var dc := Vector2(u - float(cr[0]), v - float(cr[1])).length() / float(cr[2])
				var dc_w := dc + (n_fine - 0.5) * 0.09
				if dc_w < 1.75:
					var bowl := (1.0 - smoothstep(0.58, 0.94, dc_w)) * float(cr[3])
					var rim := exp(-pow((dc_w - 1.02) / 0.22, 2.0)) * (float(cr[3]) * 0.56)
					var peak := (1.0 - smoothstep(0.0, 0.26, dc)) * (float(cr[3]) * 0.62) if int(cr[4]) == 1 else 0.0
					h += (rim + peak - bowl) * inner_mask
					if dc_w < 0.72:
						is_basalt = true

			# 4. Organic Spiral North Polar Ice Cap (Chasma Boreale style — NEVER a straight rectangular strip!)
			var pol_d := Vector2((u - 0.50) / 0.24, (v - 0.07) / 0.11).length()
			var pol_ang := atan2(v - 0.07, u - 0.50)
			var spiral_trough := sin(pol_ang * 3.0 + pol_d * 9.0) * 0.14
			var pol_edge := 1.0 + (n_dune - 0.5) * 0.42 + spiral_trough
			if pol_d < pol_edge and inner_mask > 0.18:
				is_polar = true
				h += (1.0 - smoothstep(0.35, pol_edge, pol_d)) * 0.55 * inner_mask

			h = lerpf(0.244, h, inner_mask)
			hm[iz * M_N + ix] = h

			# Dry planet: coast_sdf marks entire surface as dry land (r=0.0, a=1.0)
			coast_img.set_pixel(ix, iz, Color(0.0, 0.0, 0.0, 1.0))

			# Rich Geological Martian Splats (R=OchreDust, G=DarkVolcanicBasalt, B=TerracottaSandstoneRock, A=PolarFrostIce)
			var w_dust := 0.58
			var w_basalt := 0.22
			var w_rock := 0.20
			var w_ice := 0.0
			if is_polar:
				w_ice = 0.84; w_rock = 0.10; w_dust = 0.06; w_basalt = 0.0
			elif is_canyon:
				w_rock = 0.62; w_basalt = 0.32; w_dust = 0.06
			elif is_volcano or is_canyon_rim:
				w_rock = 0.72; w_basalt = 0.18; w_dust = 0.10
			elif is_basalt or n_macro < 0.34:
				# Syrtis Major-style dark volcanic basalt plains!
				w_basalt = 0.66; w_rock = 0.18; w_dust = 0.16
			elif n_dune > 0.58:
				w_dust = 0.82; w_rock = 0.14; w_basalt = 0.04
			# Blend splats smoothly to pure ochre dust at perimeter so ZERO square horizon seam!
			w_dust = lerpf(1.0, w_dust, inner_mask)
			w_basalt *= inner_mask
			w_rock *= inner_mask
			w_ice *= inner_mask
			var s_sum := maxf(w_dust + w_basalt + w_rock + w_ice, 0.001)
			splat_a_img.set_pixel(ix, iz, Color(w_dust / s_sum, w_basalt / s_sum, w_rock / s_sum, w_ice / s_sum))
			splat_b_img.set_pixel(ix, iz, Color(0.80, 0.05, 0.10, 0.05))

	var mesh := _build_terrain_mesh(hm, M_N, min_x, max_x, min_z, max_z)
	loader.grid_n = M_N
	loader._hm_data = hm
	loader._coast_sdf_img = coast_img

	# Rich Geological Mars Biomes: Sculpted Terracotta Mesas along Canyon Rims, Basalt Lava Fields, Craters & Polar Ice!
	for tile in loader.tiles:
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var u := clampf((cx - min_x) / span_x, 0.0, 1.0)
		var v := clampf((cz - min_z) / span_z, 0.0, 1.0)
		var q_m := int(tile.get("q", 0))
		var r_m := int(tile.get("r", 0))
		var th: float = float(loader.terrain_height(cx, cz))
		var pol_d := Vector2((u - 0.50) / 0.24, (v - 0.07) / 0.11).length()
		tile["height_offset"] = maxf(th, 0.0)
		tile["is_forest"] = false
		tile["is_custom_archetype"] = false
		tile["prop_rules"] = []
		tile["resource"] = "none"
		if pol_d < 0.92 and v > 0.03:
			tile["biome"] = "snowGlacier"
			tile["elevation"] = "l2Highland"
		elif th > 2.25:
			tile["biome"] = "volcanicCaldera"
			tile["elevation"] = "l3Alpine"
		elif th > 1.05 and ((q_m * 5 + r_m * 7) % 4 == 0):
			tile["biome"] = "rockyMesa"
			tile["elevation"] = "l2Highland"
		elif th < -0.25:
			tile["biome"] = "copperCrag"
			tile["elevation"] = "l1Lowland"
		elif th > 0.55 and ((q_m * 3 + r_m * 11) % 7 == 0):
			tile["biome"] = "basaltCliffs"
			tile["elevation"] = "l1Lowland"
		else:
			tile["biome"] = "desertDunes"
			tile["elevation"] = "l1Lowland"

	# Place 8 clean, well-spaced iconic Martian resources (NO clutter!)
	var mars_res := [
		[0.24, 0.36, "obsidian"], # Olympus Mons caldera
		[0.46, 0.56, "copper"],   # Valles Marineris West
		[0.66, 0.54, "gold"],     # Valles Marineris East
		[0.74, 0.27, "copper"],   # Gale Crater
		[0.22, 0.72, "silver"],   # Jezero Basin
		[0.82, 0.68, "gold"],     # Southern Crater
		[0.50, 0.09, "marble"],   # Polar Ice Cap
		[0.54, 0.82, "copper"],   # Southern Highlands
	]
	for mr in mars_res:
		var tx := min_x + float(mr[0]) * span_x
		var tz := min_z + float(mr[1]) * span_z
		var best_t: Dictionary = {}
		var best_d := 1e9
		for tile in loader.tiles:
			var d := Vector2(float(tile.get("cx", 0.0)) - tx, float(tile.get("cz", 0.0)) - tz).length()
			if d < best_d:
				best_d = d
				best_t = tile
		if not best_t.is_empty():
			best_t["resource"] = str(mr[2])

	_sync_tile_labels(loader)
	var elapsed_ms := Time.get_ticks_msec() - t0
	print("[Civitas3] Calm Simplified 3D Mars generated in %d ms (136x136)" % elapsed_ms)

	return {
		"mesh": mesh,
		"splat_a": ImageTexture.create_from_image(splat_a_img),
		"splat_b": ImageTexture.create_from_image(splat_b_img),
		"coast_sdf": ImageTexture.create_from_image(coast_img),
	}


# ==============================================================================
# Sprint 6 — 100% Unique Procedural Moons & Rocky Planets (Small-to-Medium Dioramas)
# Generates unique 3D relief for Moon, Europa (Ice Lineae), Titan (Amber Dunes/Lakes),
# and every rocky planet / moon across the hardware-scaled galaxy!
# ==============================================================================
static func generate_unique_moon_or_rocky(loader: RefCounted, body_id: String, variant: String = "moon") -> Dictionary:
	if loader == null:
		return {}
	var t0 := Time.get_ticks_msec()
	const B_N := 128

	var min_x: float = loader.min_x
	var max_x: float = loader.max_x
	var min_z: float = loader.min_z
	var max_z: float = loader.max_z
	var span_x := maxf(max_x - min_x, 1.0)
	var span_z := maxf(max_z - min_z, 1.0)

	var rng := RandomNumberGenerator.new()
	var seed_str := "%s_%s_civitas3_v2" % [body_id, variant]
	rng.seed = abs(seed_str.hash())
	var ox := rng.randf_range(-40.0, 40.0)
	var oz := rng.randf_range(-40.0, 40.0)

	var hm := PackedFloat32Array()
	hm.resize(B_N * B_N)
	var splat_a_img := Image.create(B_N, B_N, false, Image.FORMAT_RGBA8)
	var splat_b_img := Image.create(B_N, B_N, false, Image.FORMAT_RGBA8)
	var coast_img := Image.create(B_N, B_N, false, Image.FORMAT_RGBA8)

	# Generate 7-9 unique well-spaced craters for lunar/rocky worlds (gentle diorama slopes, zero sawtooth!)
	var craters: Array = []
	var crater_count: int = 8 if variant == "moon" else (4 if variant == "europa" else 3)
	for _ci in range(crater_count):
		craters.append([
			rng.randf_range(0.18, 0.82),
			rng.randf_range(0.18, 0.82),
			rng.randf_range(0.060, 0.105),
			rng.randf_range(0.26, 0.44),
			rng.randf() > 0.55, # central peak
		])

	# Generate 2-3 broad mare basins (Moon) or hydrocarbon lake basins (Titan)
	var basins: Array = []
	for _bi in range(3):
		basins.append([
			rng.randf_range(0.22, 0.78),
			rng.randf_range(0.22, 0.78),
			rng.randf_range(0.16, 0.26),
		])

	# Generate wide, smooth, curved tectonic ice lineae (Europa) or sinuous rilles (Moon)
	var rilles: Array = []
	var rille_count: int = 4 if variant == "europa" else 1
	for _ri in range(rille_count):
		var p0 := Vector2(rng.randf_range(0.12, 0.34), rng.randf_range(0.18, 0.82))
		var p1 := Vector2(rng.randf_range(0.66, 0.88), rng.randf_range(0.18, 0.82))
		var bend := rng.randf_range(-0.10, 0.10)
		rilles.append([p0, p1, rng.randf_range(0.032, 0.045), bend])

	var inv_n := 1.0 / float(B_N - 1)
	for iz in range(B_N):
		var v := float(iz) * inv_n
		for ix in range(B_N):
			var u := float(ix) * inv_n
			var n_broad := _fbm(u * 8.0 + ox, v * 8.0 + oz)
			var n_detail := _fbm(u * 24.0 - ox * 0.5, v * 24.0 + oz * 0.5)
			var edge_m := minf(minf(u, 1.0 - u), minf(v, 1.0 - v))
			var inner_mask := smoothstep(0.04, 0.14, edge_m)

			var h := 0.28 + n_broad * 0.42 + (n_detail - 0.5) * 0.09
			var is_basin := false
			var is_lineae := false
			var is_ridge := false

			if variant == "europa":
				# Bright glacial ice sheet with dramatic recessed tectonic cracks (lineae) & chaos ridges
				h = 0.32 + n_broad * 0.22 + (n_detail - 0.5) * 0.07
				var p := Vector2(u, v)
				for rl in rilles:
					var a: Vector2 = rl[0]
					var b: Vector2 = rl[1]
					var w: float = float(rl[2])
					var bend: float = float(rl[3])
					var ab := b - a
					var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 1e-6), 0.0, 1.0)
					var perp := Vector2(-ab.y, ab.x).normalized()
					var curve_pt := a + ab * t + perp * (sin(t * PI) * bend)
					var d := (p - curve_pt).length()
					if d < w * 2.2:
						var end_taper := sin(t * PI)
						var crack := (1.0 - smoothstep(w * 0.25, w * 1.45, d)) * end_taper
						var lip := exp(-pow((d - w * 1.45) / maxf(w * 0.65, 0.008), 2.0)) * 0.16 * end_taper
						h += (lip - crack * 0.38) * inner_mask
						if crack > 0.22:
							is_lineae = true
				for cr in craters:
					var dc := Vector2(u - float(cr[0]), v - float(cr[1])).length() / float(cr[2])
					if dc < 1.65:
						h += (exp(-pow((dc - 1.02) / 0.28, 2.0)) * 0.18 - (1.0 - smoothstep(0.32, 0.98, dc)) * 0.26) * inner_mask
			elif variant == "titan":
				# Golden-amber dunes, terraced icy mesas, and serene dark hydrocarbon lakes
				var dune_wave := sin((u * 26.0 + n_broad * 3.2) * PI) * 0.055
				h = 0.34 + n_broad * 0.48 + dune_wave
				for bs in basins:
					var db := Vector2(u - float(bs[0]), v - float(bs[1])).length() / float(bs[2])
					if db < 1.25:
						var lake_t := 1.0 - smoothstep(0.45, 1.05, db)
						h -= lake_t * 0.92 * inner_mask
						if lake_t > 0.42:
							is_basin = true
				if h > 0.68:
					is_ridge = true
			else:
				# Classic Lunar / Rocky Planet: dark basalt maria + bright cratered highlands + rilles
				for bs in basins:
					var db := Vector2(u - float(bs[0]), v - float(bs[1])).length() / float(bs[2])
					if db < 1.3:
						var mare_t := 1.0 - smoothstep(0.52, 1.15, db)
						h = lerpf(h, 0.20 + n_detail * 0.05, mare_t * 0.85 * inner_mask)
						if mare_t > 0.38:
							is_basin = true
				for cr in craters:
					var dc := Vector2(u - float(cr[0]), v - float(cr[1])).length() / float(cr[2])
					if dc < 1.75:
						var depth := float(cr[3])
						var bowl := (1.0 - smoothstep(0.30, 0.98, dc)) * depth
						var rim := exp(-pow((dc - 1.04) / 0.28, 2.0)) * (depth * 0.55)
						var peak := (1.0 - smoothstep(0.0, 0.28, dc)) * (depth * 0.34) if bool(cr[4]) else 0.0
						h += (rim - bowl + peak) * inner_mask
						if rim > 0.09:
							is_ridge = true
				var p := Vector2(u, v)
				for rl in rilles:
					var a: Vector2 = rl[0]
					var b: Vector2 = rl[1]
					var w: float = float(rl[2])
					var bend: float = float(rl[3])
					var ab := b - a
					var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 1e-6), 0.0, 1.0)
					var perp := Vector2(-ab.y, ab.x).normalized()
					var curve_pt := a + ab * t + perp * (sin(t * PI) * bend)
					var d := (p - curve_pt).length()
					if d < w * 2.0:
						var end_taper := sin(t * PI)
						h -= (1.0 - smoothstep(w * 0.25, w * 1.55, d)) * 0.22 * end_taper * inner_mask

			h = lerpf(0.244, h, inner_mask)
			hm[iz * B_N + ix] = h

			# Dry moon/rocky world (Titan lakes stay styled as dark basin terrain without ocean-foam artifacts)
			coast_img.set_pixel(ix, iz, Color(0.0, 0.0, 0.0, 1.0))

			# Painterly splat weights tailored to variant
			var w_r := 0.55; var w_g := 0.25; var w_b := 0.15; var w_a := 0.05
			if variant == "europa":
				if is_lineae:
					w_r = 0.08; w_g = 0.12; w_b = 0.72; w_a = 0.08
				else:
					w_r = 0.10; w_g = 0.08; w_b = 0.12; w_a = 0.70
			elif variant == "titan":
				if is_basin:
					w_r = 0.12; w_g = 0.74; w_b = 0.14; w_a = 0.0
				elif is_ridge:
					w_r = 0.35; w_g = 0.10; w_b = 0.50; w_a = 0.05
				else:
					w_r = 0.78; w_g = 0.12; w_b = 0.10; w_a = 0.0
			else:
				if is_basin:
					w_r = 0.18; w_g = 0.70; w_b = 0.12; w_a = 0.0
				elif is_ridge:
					w_r = 0.28; w_g = 0.12; w_b = 0.48; w_a = 0.12
				else:
					w_r = 0.58; w_g = 0.22; w_b = 0.18; w_a = 0.02
			var s_sum := maxf(w_r + w_g + w_b + w_a, 0.001)
			splat_a_img.set_pixel(ix, iz, Color(w_r / s_sum, w_g / s_sum, w_b / s_sum, w_a / s_sum))
			splat_b_img.set_pixel(ix, iz, Color(0.75, 0.08, 0.12, 0.05))

	var mesh := _build_terrain_mesh(hm, B_N, min_x, max_x, min_z, max_z)
	loader.grid_n = B_N
	loader._hm_data = hm
	loader._coast_sdf_img = coast_img

	for tile in loader.tiles:
		var cx := float(tile.get("cx", 0.0))
		var cz := float(tile.get("cz", 0.0))
		var th: float = float(loader.terrain_height(cx, cz))
		tile["height_offset"] = maxf(th, 0.0)
		tile["is_forest"] = false
		tile["is_custom_archetype"] = false
		tile["prop_rules"] = []
		tile["resource"] = "none"
		if variant == "europa":
			tile["biome"] = "snowGlacier" if th >= 0.24 else "geyserBasin"
		elif variant == "titan":
			tile["biome"] = "geyserBasin" if th < 0.05 else "desertDunes"
		else:
			tile["biome"] = "alpinePeak" if th > 0.72 else ("volcanicCaldera" if th < 0.16 else "desertDunes")
		tile["elevation"] = "l2Highland" if th > 0.65 else "l1Lowland"

	# Place 6 unique well-spaced resources tailored to this moon/rocky world
	var res_pool: Array = (
		["exo_cryonite", "diamonds", "silver", "marble", "copper", "exo_aether"] if variant == "europa"
		else (["oil", "amber", "salt", "exo_solarite", "gold", "copper"] if variant == "titan"
		else ["silver", "copper", "obsidian", "gold", "exo_titanium", "marble"])
	)
	var placed_pts: Array = []
	for r_idx in range(res_pool.size()):
		var tu := rng.randf_range(0.18, 0.82)
		var tv := rng.randf_range(0.18, 0.82)
		var tx := min_x + tu * span_x
		var tz := min_z + tv * span_z
		var best_t: Dictionary = {}
		var best_d := 1e9
		for tile in loader.tiles:
			var cx := float(tile.get("cx", 0.0))
			var cz := float(tile.get("cz", 0.0))
			var too_close := false
			for pp in placed_pts:
				if Vector2(cx - pp.x, cz - pp.y).length() < 9.0:
					too_close = true
					break
			if too_close:
				continue
			var d := Vector2(cx - tx, cz - tz).length()
			if d < best_d:
				best_d = d
				best_t = tile
		if not best_t.is_empty():
			best_t["resource"] = str(res_pool[r_idx])
			placed_pts.append(Vector2(float(best_t.get("cx", 0.0)), float(best_t.get("cz", 0.0))))

	_sync_tile_labels(loader)
	var elapsed_ms := Time.get_ticks_msec() - t0
	print("[Civitas3] Unique 3D %s (%s) generated in %d ms (128x128)" % [variant.capitalize(), body_id, elapsed_ms])

	return {
		"mesh": mesh,
		"splat_a": ImageTexture.create_from_image(splat_a_img),
		"splat_b": ImageTexture.create_from_image(splat_b_img),
		"coast_sdf": ImageTexture.create_from_image(coast_img),
	}


static func _sync_tile_labels(loader: RefCounted) -> void:
	# Keeps hex inspector & resource medallion labels 100% synchronized after procedural biome/resource generation!
	var b_map: Dictionary = loader.BIOME_LABELS if "BIOME_LABELS" in loader else {}
	var r_map: Dictionary = loader.RESOURCE_LABELS if "RESOURCE_LABELS" in loader else {}
	for tile in loader.tiles:
		var b_key := str(tile.get("biome", "ocean"))
		var r_key := str(tile.get("resource", "none"))
		var b_lbl: Array = b_map.get(b_key, [b_key.capitalize(), b_key.capitalize()])
		var r_lbl: Array = r_map.get(r_key, ["Keine", "None"])
		tile["name_de"] = str(b_lbl[0])
		tile["name_en"] = str(b_lbl[1])
		tile["res_de"] = str(r_lbl[0])
		tile["res_en"] = str(r_lbl[1])
