shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #120 — Nature's Fury: Rotating Spiral Ocean Hurricane Eye (Orkan)
// Earth & Kepler ONLY during Sturm! Drifts slowly over peripheral open ocean.

uniform vec3 storm_outer : source_color = vec3(0.32, 0.38, 0.48);
uniform vec3 storm_ridge : source_color = vec3(0.84, 0.87, 0.92);
uniform vec3 storm_eye_wall : source_color = vec3(0.18, 0.24, 0.34);
uniform vec3 lightning_col : source_color = vec3(0.88, 0.92, 1.00);
uniform float hurricane_opacity : hint_range(0.0, 0.95) = 0.78;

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
	return 0.54 * vnoise(p) + 0.30 * vnoise(p * 2.08 + vec2(3.7, -1.9)) + 0.16 * vnoise(p * 4.15 - vec2(2.1, 5.2));
}

void fragment() {
	vec2 p = (UV - vec2(0.5)) * 2.0;
	float r = length(p);
	if (r > 1.0) {
		discard;
	}

	float ang = atan(p.y, p.x);
	// Counter-clockwise rotating logarithmic hurricane spiral arms
	float rot_ang = ang + TIME * 0.55 + log(max(r, 0.04)) * 3.8;
	vec2 sp = vec2(cos(rot_ang), sin(rot_ang)) * (r * 3.6);
	float n_cloud = fbm(sp + vec2(TIME * 0.12, -TIME * 0.09));
	float arms = 0.5 + 0.5 * sin(rot_ang * 3.0 + n_cloud * 3.2);
	float fine_arms = 0.5 + 0.5 * sin(rot_ang * 5.0 - r * 7.0 + n_cloud * 2.4);

	// Crisp calm dark eye in the center + dense bright eyewall + soft feathered outer spiral bands
	float eye_hole = smoothstep(0.08, 0.20, r);
	float eyewall = exp(-pow((r - 0.23) * 7.5, 2.0));
	float outer_fade = 1.0 - smoothstep(0.45, 0.98, r);

	float density = (arms * 0.58 + fine_arms * 0.24 + n_cloud * 0.36);
	density = clamp(density + eyewall * 0.52, 0.0, 1.0);

	vec3 col = mix(storm_outer, storm_ridge, smoothstep(0.32, 0.85, density));
	col = mix(col, storm_eye_wall, smoothstep(0.28, 0.12, r) * 0.45);

	// Subtle sheet lightning pulse in the eyewall
	float pulse = pow(max(0.0, sin(TIME * 2.7 + 1.1) * sin(TIME * 6.3 - 0.7)), 6.0);
	float flash_spot = eyewall * smoothstep(0.45, 0.88, n_cloud) * pulse;
	col += lightning_col * flash_spot * 0.85;

	float alpha = eye_hole * outer_fade * smoothstep(0.22, 0.74, density) * hurricane_opacity;
	ALBEDO = col;
	ALPHA = clamp(alpha, 0.0, 0.88);
}
