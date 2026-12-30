shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #120 Addendum — Painterly Distant Horizon Anvil Thunderclouds & Subtle Sheet Lightning
// Positioned far out on the horizon (dist ~160-215m, NEVER covering the playable island!)
// on Earth & Kepler-442b ONLY during Storm or Rain weather.

uniform vec3 cloud_base_color : source_color = vec3(0.17, 0.22, 0.34);
uniform vec3 cloud_top_color : source_color = vec3(0.84, 0.87, 0.94);
uniform vec3 lightning_color : source_color = vec3(0.88, 0.85, 1.00);
uniform float cloud_opacity : hint_range(0.0, 0.95) = 0.82;
uniform float lightning_intensity : hint_range(0.0, 2.0) = 1.25;

varying vec3 v_world_pos;
varying float v_inst_seed;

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
	return 0.50 * vnoise(p) + 0.28 * vnoise(p * 2.18 + vec2(3.1, -1.7)) + 0.14 * vnoise(p * 4.45 - vec2(1.4, 5.2)) + 0.08 * vnoise(p * 8.9 + vec2(2.7, 1.3));
}

float puff(vec2 p, vec2 c, vec2 r) {
	vec2 d = (p - c) / r;
	return 1.0 - smoothstep(0.35, 1.0, length(d));
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_inst_seed = INSTANCE_CUSTOM.x;
}

void fragment() {
	// UV.x: 0..1 horizontal; h: 0 = flat dark thundercloud base, 1 = billowing anvil top
	float h = 1.0 - UV.y;
	vec2 p = vec2(UV.x, h);

	float n_main = fbm(vec2(UV.x * 5.2 + TIME * 0.014 + v_inst_seed * 9.3, h * 4.0));
	float n_detail = fbm(vec2(UV.x * 11.5 - TIME * 0.02 + v_inst_seed * 17.1, h * 8.5));
	vec2 pw = p + (vec2(n_main, n_detail) - 0.5) * vec2(0.085, 0.065);

	// Sculpted multi-puff painterly cumulonimbus tower + wide anvil head
	float s = 0.0;
	s = max(s, puff(pw, vec2(0.50, 0.24), vec2(0.42, 0.22)));
	s = max(s, puff(pw, vec2(0.28, 0.26), vec2(0.24, 0.19)));
	s = max(s, puff(pw, vec2(0.72, 0.25), vec2(0.24, 0.18)));
	s = max(s, puff(pw, vec2(0.48, 0.46), vec2(0.26, 0.24)));
	s = max(s, puff(pw, vec2(0.38, 0.52), vec2(0.20, 0.20)));
	s = max(s, puff(pw, vec2(0.60, 0.54), vec2(0.21, 0.20)));
	// Spreading anvil crown
	s = max(s, puff(pw, vec2(0.50, 0.72), vec2(0.38, 0.16)));
	s = max(s, puff(pw, vec2(0.30, 0.74), vec2(0.22, 0.12)));
	s = max(s, puff(pw, vec2(0.70, 0.73), vec2(0.22, 0.12)));

	float cloud_mask = smoothstep(0.16, 0.44, s + (n_detail - 0.48) * 0.24);
	float base_soft = smoothstep(0.03, 0.15, h);
	float alpha = cloud_mask * base_soft * cloud_opacity;
	if (alpha < 0.01) {
		discard;
	}

	// Crisp painterly gouache shading: dark slate-indigo storm belly -> sunlit silver-cream anvil tops
	float lit = clamp(smoothstep(0.14, 0.80, h) * 0.78 + (n_main - 0.38) * 0.55 + (n_detail - 0.5) * 0.25, 0.0, 1.0);
	vec3 mid_slate = mix(cloud_base_color, cloud_top_color, 0.42);
	vec3 col = mix(cloud_base_color, mid_slate, smoothstep(0.15, 0.52, lit));
	col = mix(col, cloud_top_color, smoothstep(0.50, 0.86, lit));

	// Subtle distant sheet-lightning flashes illuminating inner cloud folds in soft lavender-white!
	float cycle = fract(TIME * 0.20 + v_inst_seed * 4.31);
	float flash_a = exp(-pow((cycle - 0.24) * 28.0, 2.0));
	float flash_b = 0.70 * exp(-pow((cycle - 0.31) * 38.0, 2.0));
	float flash_pulse = (flash_a + flash_b) * lightning_intensity;
	vec2 pocket_c = vec2(0.46 + sin(v_inst_seed * 11.0) * 0.12, 0.42);
	float inner_glow = exp(-dot((p - pocket_c) * vec2(4.2, 5.2), (p - pocket_c) * vec2(4.2, 5.2)));
	float fold_rim = smoothstep(0.32, 0.74, n_detail) * inner_glow;
	col += lightning_color * (flash_pulse * 1.45 + 0.32 * lightning_intensity) * fold_rim;

	ALBEDO = clamp(col, vec3(0.02), vec3(1.8));
	ALPHA = clamp(alpha, 0.0, 0.90);
}
