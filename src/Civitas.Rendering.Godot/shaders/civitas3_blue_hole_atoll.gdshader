shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded;

// Civitas 3 — Great Blue Hole & Coral Atoll Landmark (inspired by Andreas's Belize Blue Hole aerial photo!)
// Renders a deep sapphire-abyssal circular sinkhole encircled by luminous turquoise coral reef rings
// and warm ivory-ochre sandbanks, blending seamlessly into the surrounding ocean surface.

uniform vec3 abyss_color : source_color = vec3(0.015, 0.065, 0.195);
uniform vec3 turquoise_color : source_color = vec3(0.06, 0.82, 0.78);
uniform vec3 reef_sand_color : source_color = vec3(0.76, 0.72, 0.56);
uniform vec3 reef_coral_color : source_color = vec3(0.34, 0.28, 0.18);

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
		f.y
	);
}

float fbm(vec2 p) {
	float v = 0.0;
	float a = 0.5;
	for (int i = 0; i < 4; i++) {
		v += a * vnoise(p);
		p = p * 2.08 + vec2(11.3, 7.7);
		a *= 0.5;
	}
	return v;
}

void fragment() {
	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	float ang = atan(uv.y, uv.x);

	float n1 = fbm(uv * 3.8 + vec2(2.1, 4.7));
	float n2 = fbm(uv * 8.5 - vec2(TIME * 0.015, 0.0));
	float r_warp = r + (n1 - 0.5) * 0.12;

	// Outer soft ocean fade
	float outer_mask = 1.0 - smoothstep(0.68, 0.98, r_warp);
	if (outer_mask < 0.01) {
		discard;
	}

	// 1. Deep circular sapphire Blue Hole in center (r < 0.34)
	float hole_mask = 1.0 - smoothstep(0.28, 0.37, r + (n1 - 0.5) * 0.035);

	// 2. Organic horseshoe coral reef ring around the sinkhole (0.37 < r < 0.56, with subtle natural channel gap)
	float gap = smoothstep(0.25, 0.85, abs(ang + 1.15));
	float reef_ring = smoothstep(0.34, 0.41, r_warp) * (1.0 - smoothstep(0.50, 0.62, r_warp)) * (0.30 + 0.70 * gap);
	float reef_detail = smoothstep(0.36, 0.72, n1 * 0.6 + n2 * 0.4);

	// 3. Luminous turquoise shallow lagoon halo surrounding the coral ring
	float lagoon_ring = smoothstep(0.30, 0.42, r_warp) * (1.0 - smoothstep(0.62, 0.94, r_warp));

	vec3 col = turquoise_color * (0.78 + 0.30 * n2);
	vec3 reef_col = mix(reef_sand_color, reef_coral_color, reef_detail);
	col = mix(col, reef_col, clamp(reef_ring * 0.92, 0.0, 1.0));
	col = mix(col, abyss_color * (0.85 + 0.25 * n2), hole_mask);

	// Gentle sunlit water caustics on the turquoise shallows
	float caust = pow(vnoise(uv * 16.0 + vec2(TIME * 0.18, -TIME * 0.12)), 3.0) * lagoon_ring * (1.0 - reef_ring) * 0.28;
	col += vec3(0.45, 0.95, 1.0) * caust;

	float alpha = max(hole_mask * 0.94, max(reef_ring * 0.90, lagoon_ring * 0.74)) * outer_mask;
	ALBEDO = col;
	ALPHA = clamp(alpha, 0.0, 0.95);
}
