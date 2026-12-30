shader_type sky;

// Civitas #114 — Volumetric Crimson-Copper & Deep-Cobalt Space Nebula Skybox
// Inspired by the maintainer's crimson-copper / deep-cobalt space nebula reference.

uniform float nebula_intensity : hint_range(0.0, 2.0) = 1.05;
uniform float warm_nebula_weight : hint_range(0.0, 1.5) = 1.0;
uniform float star_density : hint_range(0.0, 2.0) = 1.0;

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
	float nxy0 = mix(nx00, nx10, f.y);
	float nxy1 = mix(nx01, nx11, f.y);
	return mix(nxy0, nxy1, f.z);
}

float fbm(vec3 p) {
	float v = 0.0;
	float a = 0.52;
	for (int i = 0; i < 5; i++) {
		v += a * noise3d(p);
		p = p * 2.04 + vec3(13.7, -7.3, 5.1);
		a *= 0.50;
	}
	return v;
}

float star_layer(vec3 dir, float scale, float threshold) {
	vec3 p = dir * scale;
	vec3 cell = floor(p);
	vec3 local = fract(p) - 0.5;
	float rnd = hash31(cell);
	if (rnd < threshold) {
		return 0.0;
	}
	vec3 jitter = vec3(
		hash31(cell + 17.3) - 0.5,
		hash31(cell + 31.7) - 0.5,
		hash31(cell + 53.1) - 0.5
	) * 0.62;
	float d = length(local - jitter);
	float sparkle = 0.85 + 0.15 * sin(TIME * (1.5 + rnd * 3.0) + rnd * 40.0);
	float brightness = smoothstep(threshold, 1.0, rnd);
	return exp(-d * d * 58.0) * brightness * sparkle;
}

void sky() {
	vec3 dir = normalize(EYEDIR);

	// Deep cosmic base
	vec3 col = vec3(0.008, 0.012, 0.028);

	// Domain-warped volumetric nebulae
	vec3 warp = vec3(
		fbm(dir * 2.2 + vec3(1.2, 4.5, -2.1)),
		fbm(dir * 2.2 + vec3(-3.8, 1.7, 6.2)),
		fbm(dir * 2.2 + vec3(5.1, -4.2, 2.9))
	);
	float n_warm = fbm(dir * 2.6 + warp * 1.45 + vec3(2.4, -1.1, 0.8));
	float n_cool = fbm(dir * 2.4 - warp * 1.25 + vec3(-4.2, 2.8, -3.1));
	float n_dust = fbm(dir * 4.8 + warp * 1.80);

	// Diagonal crimson-copper nebula sweep vs deep cobalt-indigo expanse
	float diag = dot(dir, normalize(vec3(-0.75, 0.25, -0.60)));
	float warm_mask = smoothstep(0.38, 0.78, n_warm) * smoothstep(-0.55, 0.65, diag + 0.18);
	float cool_mask = smoothstep(0.36, 0.76, n_cool) * smoothstep(-0.55, 0.65, -diag + 0.25);

	vec3 crimson_deep = vec3(0.24, 0.032, 0.022);
	vec3 copper_glow  = vec3(0.62, 0.175, 0.055);
	vec3 cobalt_deep  = vec3(0.022, 0.055, 0.185);
	vec3 azure_wisp   = vec3(0.065, 0.195, 0.420);

	vec3 warm_col = mix(crimson_deep, copper_glow, smoothstep(0.45, 0.82, n_warm * 0.7 + n_dust * 0.3));
	vec3 cool_col = mix(cobalt_deep, azure_wisp, smoothstep(0.42, 0.80, n_cool * 0.65 + (1.0 - n_dust) * 0.35));

	// Dark cosmic dust veins for authentic depth
	float dust_absorb = smoothstep(0.54, 0.78, n_dust) * 0.55;
	col += warm_col * warm_mask * warm_nebula_weight * nebula_intensity * (1.0 - dust_absorb);
	col += cool_col * cool_mask * nebula_intensity * (1.0 - dust_absorb * 0.6);

	// Subtle galactic band haze
	float band = exp(-abs(dir.y + dir.x * 0.22) * 3.8);
	col += vec3(0.025, 0.042, 0.095) * band * nebula_intensity;

	// Multi-depth crisp starfield (fine distant stars + bright tinted foreground stars)
	float s1 = star_layer(dir, 95.0, 0.968);
	float s2 = star_layer(dir + vec3(0.13, -0.21, 0.07), 165.0, 0.976);
	float s3 = star_layer(dir + vec3(-0.31, 0.19, -0.11), 55.0, 0.988);
	float tint_seed = hash31(floor(dir * 55.0));
	vec3 star_tint = mix(vec3(0.74, 0.86, 1.0), vec3(1.0, 0.84, 0.66), tint_seed);

	col += vec3(0.82, 0.90, 1.0) * s1 * 1.15 * star_density;
	col += vec3(0.72, 0.80, 0.96) * s2 * 0.72 * star_density;
	col += star_tint * s3 * 2.10 * star_density;

	COLOR = col;
}
