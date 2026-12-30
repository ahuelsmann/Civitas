shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas #114 — Master of Orion Luminous Golden-White Spiral Galactic Core & Indigo-Blue Dust Arms
// Rendered on a wide galactic disc beneath the star-lane web for iconic 4X galaxy depth.

uniform float spin_speed = 0.015;
uniform float core_intensity = 1.65;

varying vec2 v_uv_centered;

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
	float a = 0.54;
	for (int i = 0; i < 5; i++) {
		v += a * vnoise(p);
		p = p * 2.05 + vec2(4.3, -2.7);
		a *= 0.50;
	}
	return v;
}

void vertex() {
	v_uv_centered = (UV - vec2(0.5)) * 2.0;
}

void fragment() {
	// Slight elliptical disc proportion matching classic MoO galaxy framing
	vec2 p = v_uv_centered;
	float rot = -TIME * spin_speed;
	float c = cos(rot);
	float s = sin(rot);
	vec2 rp = vec2(p.x * c - p.y * s, p.x * s + p.y * c);

	float r = length(rp);
	float outer_fade = 1.0 - smoothstep(0.55, 0.98, r);
	if (outer_fade <= 0.001) {
		discard;
	}

	float theta = atan(rp.y, rp.x);

	// 3 logarithmic spiral arms twisting outward from the bright golden core
	float twist = log(max(r, 0.035)) * 3.1;
	float arm_phase = theta * 3.0 - twist;
	float arm_wave = 0.5 + 0.5 * cos(arm_phase);
	float arm_ridge = pow(arm_wave, 1.85);

	// Secondary delicate inter-arm wisps
	float sub_arm = pow(0.5 + 0.5 * cos(theta * 3.0 - twist * 1.15 + 1.8), 2.4) * 0.45;

	// Swirled dust/cloud texture in spiral coordinates
	vec2 swirl_uv = vec2(
		rp.x * cos(r * 2.4) - rp.y * sin(r * 2.4),
		rp.x * sin(r * 2.4) + rp.y * cos(r * 2.4)
	);
	float cloud = fbm(swirl_uv * 5.2 + vec2(1.7, -3.2));
	float dust_lanes = smoothstep(0.46, 0.76, fbm(swirl_uv * 8.5 - vec2(2.1, 4.4)));

	// Luminous golden-white galactic core (tight jewel-like MoO core fading cleanly into indigo-blue arms)
	float core_tight = exp(-r * r * 110.0);
	float core_halo  = exp(-r * r * 28.0);
	float mid_disc   = exp(-r * 2.8);

	vec3 col_core_white = vec3(1.00, 0.97, 0.80);
	vec3 col_core_gold  = vec3(0.98, 0.72, 0.24);
	vec3 col_mid_ivory  = vec3(0.54, 0.56, 0.72);
	vec3 col_arm_indigo = vec3(0.11, 0.22, 0.54);
	vec3 col_arm_cyan   = vec3(0.22, 0.44, 0.80);

	// Spiral arm light
	float arm_density = (arm_ridge + sub_arm) * (0.42 + 0.85 * cloud) * smoothstep(0.08, 0.24, r);
	vec3 arm_col = mix(col_arm_indigo, col_arm_cyan, smoothstep(0.35, 0.78, cloud));
	arm_col = mix(col_mid_ivory, arm_col, smoothstep(0.14, 0.36, r));
	arm_col *= (1.0 - dust_lanes * 0.52);

	// Embedded micro-stars glittering along spiral arms
	vec2 star_cell = floor(rp * 130.0);
	vec2 star_loc = fract(rp * 130.0) - 0.5;
	float sr = hash21(star_cell);
	float micro_star = step(0.945, sr) * exp(-dot(star_loc, star_loc) * 42.0) * (0.35 + 0.65 * arm_ridge) * outer_fade;

	vec3 final_col = vec3(0.0);
	final_col += col_core_white * core_tight * core_intensity * 1.25;
	final_col += col_core_gold * core_halo * core_intensity * 0.68;
	final_col += arm_col * arm_density * mid_disc * 1.28;
	final_col += vec3(0.84, 0.90, 1.00) * micro_star * 0.85;

	ALBEDO = final_col * outer_fade;
	ALPHA = clamp(length(final_col) * outer_fade, 0.0, 1.0);
}
