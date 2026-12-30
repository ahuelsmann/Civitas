shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #114 — 3D Procedural PBR Planet Surface Shader
// Supports all 7 PlanetKind archetypes:
//   0 = TerrestrialEarth (oceans, lush continents, snow poles, clouds, blue atmosphere rim)
//   1 = ExoplanetLush    (teal-indigo oceans, amethyst & jade continents, cyan-lavender clouds/rim)
//   2 = DesertWorld      (rust-ochre dunes, canyons, craters, warm amber rim)
//   3 = IceWorld         (glacial cyan-white ice sheets, deep cerulean fissures)
//   4 = GasGiantRinged   (swirling atmospheric storm bands + Great Red/Violet Spot)
//   5 = BarrenRock       (cratered slate regolith)
//   6 = OceanWorld       (deep cobalt-sapphire storm bands + electric blue rim)

uniform int planet_kind = 0;
uniform float seed_offset = 0.0;
uniform float spin_speed = 0.08;
uniform vec3 accent_tint : source_color = vec3(1.0, 1.0, 1.0);

varying vec3 v_obj_pos;

float hash31(vec3 p) {
	p = fract(p * vec3(443.897, 441.423, 437.195));
	p += dot(p, p.yzx + 19.19);
	return fract((p.x + p.y) * p.z);
}

float noise3d(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float n000 = hash31(i + vec3(0.0, 0.0, 0.0));
	float n100 = hash31(i + vec3(1.0, 0.0, 0.0));
	float n010 = hash31(i + vec3(0.0, 1.0, 0.0));
	float n110 = hash31(i + vec3(1.0, 1.0, 0.0));
	float n001 = hash31(i + vec3(0.0, 0.0, 1.0));
	float n101 = hash31(i + vec3(1.0, 0.0, 1.0));
	float n011 = hash31(i + vec3(0.0, 1.0, 1.0));
	float n111 = hash31(i + vec3(1.0, 1.0, 1.0));
	float nx00 = mix(n000, n100, f.x);
	float nx10 = mix(n010, n110, f.x);
	float nx01 = mix(n001, n101, f.x);
	float nx11 = mix(n011, n111, f.x);
	return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm(vec3 p) {
	float v = 0.0;
	float a = 0.52;
	for (int i = 0; i < 5; i++) {
		v += a * noise3d(p);
		p = p * 2.06 + vec3(7.1, -5.3, 3.9);
		a *= 0.50;
	}
	return v;
}

void vertex() {
	v_obj_pos = normalize(VERTEX);
}

void fragment() {
	vec3 p = normalize(v_obj_pos);
	float ang = TIME * spin_speed + seed_offset;
	float cs = cos(ang);
	float sn = sin(ang);
	vec3 sp = vec3(p.x * cs - p.z * sn, p.y, p.x * sn + p.z * cs);
	float lat = abs(p.y);

	vec3 col = vec3(0.5);
	float rough = 0.78;
	vec3 atmo_col = vec3(0.28, 0.62, 1.0);
	float atmo_strength = 0.0;

	if (planet_kind == 0) {
		// Terrestrial Earth
		float cont = fbm(sp * 2.8 + vec3(seed_offset, 1.4, -2.1));
		float detail = fbm(sp * 7.5 + vec3(-1.2, 3.1, 0.7));
		float land_mask = smoothstep(0.49, 0.54, cont);
		vec3 ocean = mix(vec3(0.025, 0.11, 0.34), vec3(0.07, 0.34, 0.56), smoothstep(0.32, 0.50, cont));
		vec3 forest = mix(vec3(0.08, 0.28, 0.11), vec3(0.22, 0.44, 0.16), detail);
		vec3 desert = vec3(0.58, 0.46, 0.26);
		float arid = smoothstep(0.56, 0.72, detail) * (1.0 - smoothstep(0.35, 0.65, lat));
		vec3 land = mix(forest, desert, arid * 0.72);
		land = mix(land, vec3(0.46, 0.44, 0.42), smoothstep(0.68, 0.82, cont));
		col = mix(ocean, land, land_mask);
		float polar = smoothstep(0.76, 0.88, lat + (detail - 0.5) * 0.12);
		col = mix(col, vec3(0.92, 0.95, 0.98), polar);

		// Drifting atmospheric clouds
		float cloud_ang = TIME * (spin_speed * 1.35) + seed_offset * 1.7;
		vec3 cp = vec3(p.x * cos(cloud_ang) - p.z * sin(cloud_ang), p.y, p.x * sin(cloud_ang) + p.z * cos(cloud_ang));
		float clouds = smoothstep(0.54, 0.76, fbm(cp * 3.8 + vec3(4.2, -2.1, 1.5)));
		col = mix(col, vec3(0.95, 0.97, 1.0), clouds * 0.72);
		rough = mix(0.26, 0.86, max(land_mask, clouds));
		atmo_col = vec3(0.28, 0.68, 1.0);
		atmo_strength = 0.92;
	} else if (planet_kind == 1) {
		// Exoplanet Lush (Kepler-442b): teal-indigo oceans, amethyst & jade continents, cyan poles!
		float cont = fbm(sp * 3.0 + vec3(seed_offset + 3.2, -1.1, 2.4));
		float detail = fbm(sp * 8.0 + vec3(2.1, 0.7, -3.4));
		float land_mask = smoothstep(0.47, 0.52, cont);
		vec3 ocean = mix(vec3(0.03, 0.14, 0.32), vec3(0.08, 0.48, 0.54), smoothstep(0.30, 0.49, cont));
		vec3 jade = vec3(0.10, 0.46, 0.36);
		vec3 amethyst = vec3(0.44, 0.18, 0.52);
		vec3 ochre_rose = vec3(0.64, 0.34, 0.32);
		vec3 land = mix(jade, amethyst, smoothstep(0.38, 0.66, detail));
		land = mix(land, ochre_rose, smoothstep(0.64, 0.80, cont) * 0.65);
		col = mix(ocean, land, land_mask);
		float polar = smoothstep(0.76, 0.89, lat + (detail - 0.5) * 0.10);
		col = mix(col, vec3(0.72, 0.96, 1.0), polar);

		float cloud_ang = TIME * (spin_speed * 1.45) + seed_offset;
		vec3 cp = vec3(p.x * cos(cloud_ang) - p.z * sin(cloud_ang), p.y, p.x * sin(cloud_ang) + p.z * cos(cloud_ang));
		float clouds = smoothstep(0.56, 0.78, fbm(cp * 4.0 + vec3(-2.3, 3.1, 1.2)));
		col = mix(col, vec3(0.84, 0.96, 1.0), clouds * 0.62);
		rough = mix(0.24, 0.84, max(land_mask, clouds));
		atmo_col = vec3(0.22, 0.92, 0.88);
		atmo_strength = 1.05;
	} else if (planet_kind == 2) {
		// Desert World (Mars / Venus)
		float n1 = fbm(sp * 3.6 + vec3(seed_offset, 2.0, -1.5));
		float n2 = fbm(sp * 9.5 + vec3(-2.0, 1.1, 3.3));
		vec3 rust_lo = vec3(0.34, 0.12, 0.06) * accent_tint;
		vec3 rust_hi = vec3(0.72, 0.36, 0.16) * accent_tint;
		col = mix(rust_lo, rust_hi, smoothstep(0.30, 0.74, n1 * 0.7 + n2 * 0.3));
		float polar = smoothstep(0.86, 0.95, lat);
		col = mix(col, vec3(0.88, 0.84, 0.80), polar * 0.75);
		rough = 0.88;
		atmo_col = vec3(0.95, 0.56, 0.28);
		atmo_strength = 0.42;
	} else if (planet_kind == 3) {
		// Ice World (Uranus / Frozen)
		float n1 = fbm(sp * 4.0 + vec3(seed_offset, -1.8, 2.2));
		float cracks = abs(fbm(sp * 9.0) - 0.5);
		vec3 ice_hi = vec3(0.68, 0.90, 0.96);
		vec3 ice_lo = vec3(0.24, 0.54, 0.74);
		col = mix(ice_lo, ice_hi, smoothstep(0.25, 0.75, n1));
		col = mix(vec3(0.14, 0.34, 0.56), col, smoothstep(0.02, 0.09, cracks));
		rough = 0.32;
		atmo_col = vec3(0.46, 0.86, 1.0);
		atmo_strength = 0.72;
	} else if (planet_kind == 4) {
		// Gas Giant (Jupiter / Saturn / Kepler-442c)
		float turb = fbm(sp * vec3(3.2, 7.5, 3.2) + vec3(seed_offset, 0.0, 1.8));
		float bands = sin((p.y * 14.0 + turb * 3.2) + seed_offset) * 0.5 + 0.5;
		float fine_bands = sin(p.y * 30.0 - turb * 4.5) * 0.5 + 0.5;
		vec3 c_cream = vec3(0.86, 0.76, 0.58) * accent_tint;
		vec3 c_ochre = vec3(0.68, 0.42, 0.24) * accent_tint;
		vec3 c_deep  = vec3(0.38, 0.24, 0.18) * accent_tint;
		col = mix(c_deep, c_ochre, smoothstep(0.18, 0.62, bands));
		col = mix(col, c_cream, smoothstep(0.55, 0.88, bands * 0.7 + fine_bands * 0.3));
		rough = 0.62;
		atmo_col = mix(vec3(0.88, 0.74, 0.52), accent_tint, 0.4);
		atmo_strength = 0.55;
	} else if (planet_kind == 5) {
		// Barren Rock (Mercury)
		float n1 = fbm(sp * 5.0 + vec3(seed_offset, 1.1, 2.3));
		float n2 = fbm(sp * 13.0 + vec3(-1.8, 4.2, -0.9));
		col = mix(vec3(0.24, 0.23, 0.24), vec3(0.58, 0.55, 0.52), smoothstep(0.28, 0.76, n1 * 0.65 + n2 * 0.35));
		rough = 0.94;
		atmo_strength = 0.0;
	} else {
		// Ocean / Deep Storm World (Neptune)
		float turb = fbm(sp * vec3(3.5, 6.0, 3.5) + vec3(seed_offset, 1.2, -2.1));
		float bands = sin(p.y * 10.0 + turb * 2.5) * 0.5 + 0.5;
		col = mix(vec3(0.05, 0.14, 0.46), vec3(0.16, 0.40, 0.82), bands);
		float streak = smoothstep(0.72, 0.86, turb);
		col = mix(col, vec3(0.70, 0.88, 1.0), streak * 0.55);
		rough = 0.42;
		atmo_col = vec3(0.24, 0.58, 1.0);
		atmo_strength = 0.88;
	}

	// Subtle surface ambient rim (the primary terminator-coupled atmosphere glow is rendered by planet_atmosphere_rim.gdshader)
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.4);
	vec3 rim_emit = atmo_col * fresnel * atmo_strength * 0.16;

	ALBEDO = col;
	ROUGHNESS = rough;
	METALLIC = 0.0;
	SPECULAR = (planet_kind == 0 || planet_kind == 1) ? 0.42 : 0.22;
	EMISSION = rim_emit + col * 0.035;
}
