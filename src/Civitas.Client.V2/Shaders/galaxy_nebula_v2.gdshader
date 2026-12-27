shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

uniform vec3 core_gold : source_color = vec3(1.0, 0.82, 0.46);
uniform vec3 arm_teal : source_color = vec3(0.24, 0.78, 0.92);
uniform vec3 arm_violet : source_color = vec3(0.64, 0.36, 0.94);

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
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
	v += 0.55 * noise(p);
	v += 0.28 * noise(p * 2.08 + vec2(7.3, -4.1));
	v += 0.17 * noise(p * 4.17 - vec2(3.9, 9.2));
	return v;
}

void fragment() {
	vec2 p = (UV - vec2(0.5)) * 2.0;
	float r = length(p);
	float angle = atan(p.y, p.x);

	// 4-arm logarithmic spiral galaxy with gentle rotation
	float spin = angle + r * 4.6 - TIME * 0.035;
	float arms = pow(sin(spin * 2.0) * 0.5 + 0.5, 1.85);
	float sub_arms = pow(sin((spin + 0.75) * 4.0) * 0.5 + 0.5, 2.4) * 0.45;

	float dust = fbm(p * 4.2 + vec2(r * 1.4, -r * 1.1));
	float fine_dust = fbm(p * 10.5 - vec2(TIME * 0.01, -TIME * 0.01));

	float radial_mask = (1.0 - smoothstep(0.18, 0.96, r)) * smoothstep(0.03, 0.11, r);
	float core_glow = exp(-r * r * 14.0);

	vec3 arm_col = mix(arm_violet, arm_teal, smoothstep(0.28, 0.74, dust));
	vec3 nebula = arm_col * (arms * 0.75 + sub_arms) * (0.55 + 0.65 * fine_dust) * radial_mask;
	nebula += core_gold * core_glow * 0.95;

	// Crisp round twinkling stardust pinpoints embedded in the spiral arms (zero squares!)
	vec2 star_grid = UV * 150.0;
	vec2 cell_id = floor(star_grid);
	vec2 cell_uv = fract(star_grid) - vec2(0.5);
	float star_rand = hash21(cell_id);
	vec2 jitter = (vec2(hash21(cell_id + 13.7), hash21(cell_id + 29.3)) - vec2(0.5)) * 0.45;
	float star_dist = length(cell_uv - jitter);
	float star_dot = smoothstep(0.24, 0.02, star_dist) * smoothstep(0.955, 0.995, star_rand) * radial_mask * (0.45 + 0.55 * arms);
	nebula += mix(vec3(0.85, 0.95, 1.0), core_gold, fract(star_rand * 17.3)) * star_dot * 1.85;

	float alpha = clamp(length(nebula) * 0.72, 0.0, 0.92) * (1.0 - smoothstep(0.76, 0.98, r));
	ALBEDO = nebula;
	ALPHA = alpha;
}
