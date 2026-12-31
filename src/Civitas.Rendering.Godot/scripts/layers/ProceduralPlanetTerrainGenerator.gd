extends RefCounted

# Civitas 3 — Live 3D Procedural Planet Terrain Generator (Baustein 1)
# Generates a 100% unique 3D sculpted ArrayMesh, exact heightmap, coast SDF, splat maps,
# and synchronized hex-tile biomes for EVERY Exoplanet, Rocky Planet, and Moon in the galaxy!
# Zero two worlds ever share the same coastline, mountains, lakes, rivers, canyons, or craters.

const GRID_N := 128

static func generate_for_loader(loader: RefCounted, profile: Dictionary) -> Dictionary:
	if loader == null:
		return {}
	var t0 := Time.get_ticks_msec()
	var seed_val := int(profile.get("seed", 12901))
	var theme_id := str(profile.get("theme_id", "GiantMushroomJungle"))
	var body_id := str(profile.get("body_id", "kepler-442b"))

	var min_x: float = loader.min_x
	var max_x: float = loader.max_x
	var min_z: float = loader.min_z
	var max_z: float = loader.max_z
	var span_x := maxf(max_x - min_x, 1.0)
	var span_z := maxf(max_z - min_z, 1.0)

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

			# Rotated planet-local coordinates for unique macro continent orientation
			var rx := wx * ca - wz * sa
			var rz := wx * sa + wz * ca
			var rad := sqrt((rx / (max_rad * 1.08)) * (rx / (max_rad * 1.08)) + (rz / (max_rad * 0.94)) * (rz / (max_rad * 0.94)))

			var n_macro := _fbm(rx * 0.048 + ph1, rz * 0.048 - ph2)
			var n_mid := _fbm(rx * 0.115 - ph2, rz * 0.115 + ph3)
			var n_ridge := _ridged(rx * 0.095 + ph3, rz * 0.095 - ph1)

			var land_field := 0.0
			var h := -2.8
			var river_mask := 0.0
			var is_lake := false

			if is_atoll:
				# Ring-shaped Coral Atoll & Karst Archipelago with deep central sapphire lagoon!
				var ring_d := absf(rad - 0.62)
				var gap := clampf(absf(atan2(rz, rx) - (ph1 - 3.14)) * 0.9, 0.0, 1.0)
				land_field = (0.28 - ring_d) * 2.4 + (n_macro - 0.5) * 0.72 + (n_mid - 0.5) * 0.30
				if gap < 0.25:
					land_field -= (0.25 - gap) * 1.8
				# Outer satellite islets
				var outer_islet := 0.24 - absf(rad - 1.02) + (n_mid - 0.5) * 0.62
				land_field = maxf(land_field, outer_islet * 1.15)
				if land_field > 0.0:
					h = 0.22 + pow(clampf(land_field, 0.0, 1.5), 1.35) * 2.4 + pow(n_ridge, 2.2) * 2.2 * clampf(land_field * 2.0, 0.0, 1.0)
				else:
					h = maxf(-3.6, land_field * 4.5 - 0.18)
			elif is_delta:
				# Braided Emerald Mangrove Delta: lush fragmented river islands & winding lagoon channels!
				var env := clampf(1.12 - rad, -1.0, 1.0)
				var channel_wave := absf(sin(rx * 0.14 + n_macro * 3.8 + ph1))
				var channel_wave2 := absf(cos(rz * 0.13 - n_mid * 3.2 + ph2))
				var channel_cut := smoothstep(0.08, 0.28, minf(channel_wave, channel_wave2))
				land_field = env + (n_macro - 0.5) * 0.55 - (1.0 - channel_cut) * 0.78
				if land_field > 0.0:
					h = 0.16 + clampf(land_field, 0.0, 1.2) * 0.85 + n_ridge * 0.65 * smoothstep(0.45, 0.95, land_field)
				else:
					h = maxf(-2.6, land_field * 2.8 - 0.15)
					if env > 0.15:
						river_mask = clampf(1.0 - channel_cut, 0.0, 1.0)
			elif is_canyon:
				# Horseshoe-Bend Terracotta Canyon: high flat-topped red mesas carved by deep winding blue gorge!
				land_field = (1.06 - rad) + (n_macro - 0.5) * 0.52 + (n_mid - 0.5) * 0.18
				var riv_x := sin(rz * riv_freq + ph2) * riv_amp + riv_off
				var riv_d := absf(rx - riv_x)
				if land_field > 0.0:
					# Stratified flat-topped mesa plateau
					var raw_p := clampf(land_field * 1.45 + n_mid * 0.45, 0.0, 1.6)
					var plateau := floorf(raw_p * 3.0) / 3.0 + smoothstep(0.15, 0.85, fposmod(raw_p * 3.0, 1.0)) / 3.0
					h = 0.45 + plateau * 2.45 + n_ridge * 0.35
					# Deep steep-walled canyon gorge along the river curve!
					var gorge := 1.0 - smoothstep(1.6, 5.2, riv_d)
					var bed := 1.0 - smoothstep(0.9, 2.2, riv_d)
					h = lerpf(h, 0.25, gorge * 0.88)
					h = lerpf(h, -0.65, bed)
					river_mask = bed
				else:
					h = maxf(-3.4, land_field * 4.2 - 0.20)
			elif is_terrace:
				# Iris Mirror Blossom Terraces: genuine 3D stepped terraces + shimmering shallow pools!
				land_field = (1.08 - rad) + (n_macro - 0.5) * 0.56 + (n_mid - 0.5) * 0.16
				if land_field > 0.0:
					var raw_h := clampf(land_field * 1.55 + n_mid * 0.42, 0.0, 1.8)
					# Crisp 6-tier smooth diorama terraces!
					var tiers := 6.0
					var st_f := raw_h * tiers
					var stepped := (floorf(st_f) + smoothstep(0.32, 0.68, fposmod(st_f, 1.0))) / tiers
					h = 0.26 + stepped * 2.65
					# Shimmering mirror terrace stream
					var riv_x := sin(rz * riv_freq + ph1) * (riv_amp * 0.75) + riv_off
					var bed := 1.0 - smoothstep(0.75, 1.85, absf(rx - riv_x))
					if bed > 0.05:
						h = lerpf(h, -0.42, bed)
						river_mask = bed
				else:
					h = maxf(-3.2, land_field * 3.8 - 0.18)
			else:
				# Unique Organic Continent + Secondary Island + Central Alpine Lake + Meandering S-River!
				var secondary_rad := sqrt(((rx - max_rad * 0.78) / (max_rad * 0.36)) ** 2 + ((rz - max_rad * 0.24) / (max_rad * 0.48)) ** 2)
				var main_l := (1.02 - rad) + (n_macro - 0.5) * 0.64 + (n_mid - 0.5) * 0.22
				var sec_l := (0.88 - secondary_rad) + (n_mid - 0.5) * 0.48
				land_field = maxf(main_l, sec_l)

				if land_field > 0.0:
					var mtn_zone := smoothstep(0.42, 0.92, n_macro * 0.7 + (1.0 - rad) * 0.45)
					h = 0.24 + land_field * 0.82 + pow(n_ridge, 1.45) * 2.85 * mtn_zone
					# Grand Central Inland Lake on lake worlds & lush worlds
					var lake_rad := sqrt(((rx + max_rad * 0.12) / (max_rad * 0.24)) ** 2 + ((rz + max_rad * 0.18) / (max_rad * 0.19)) ** 2)
					if is_lake_world or (seed_val % 3 == 0):
						var lk := 1.0 - smoothstep(0.55, 1.02, lake_rad + (n_mid - 0.5) * 0.32)
						if lk > 0.05:
							h = lerpf(h, -0.78, lk)
							if lk > 0.45:
								is_lake = true
					# Winding S-meander river
					var riv_x := sin(rz * riv_freq + ph3) * riv_amp + riv_off
					var bed := 1.0 - smoothstep(0.70, 1.95, absf(rx - riv_x))
					if bed > 0.02 and land_field > 0.08:
						h = lerpf(h, -0.58, bed)
						river_mask = bed
				else:
					h = maxf(-3.6, land_field * 4.2 - 0.18)

			hm[iz * GRID_N + ix] = h

			# Compute Coast SDF & Water Depth for crisp turquoise ocean shore & surf foam
			var sdf_est := clampf(-land_field * 6.0, -8.0, 10.0)
			if h < 0.0 and land_field > 0.0:
				sdf_est = clampf(-h * 2.5, 0.0, 4.0)
			var r_sdf := clampf((sdf_est + 8.0) / 18.0, 0.0, 1.0)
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

	var elapsed_ms := Time.get_ticks_msec() - t0
	print("[Civitas3] Live 3D Procedural Terrain generated for '%s' (%s) in %d ms (100%% unique seed=%d)" % [body_id, theme_id, elapsed_ms, seed_val])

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
