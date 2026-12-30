shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #115 — Delicate Painterly Valley & Coastal Mist Wisps (replaces chunky toy pillow-clouds!)

uniform vec3 mist_color : source_color = vec3(0.86, 0.92, 0.96);
uniform float mist_opacity : hint_range(0.0, 0.6) = 0.24;
uniform float drift_speed = 0.06;

varying vec3 v_world_pos;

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
	return 0.55 * vnoise(p) + 0.30 * vnoise(p * 2.1 + vec2(3.4, -1.2)) + 0.15 * vnoise(p * 4.3 - vec2(1.9, 4.7));
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 d = UV - vec2(0.5);
	float radial = 1.0 - smoothstep(0.08, 0.50, length(d));
	float wisp = fbm(v_world_pos.xz * 0.22 + vec2(TIME * drift_speed, -TIME * drift_speed * 0.6));
	float wisp2 = vnoise(UV * 3.8 + vec2(-TIME * drift_speed * 0.9, TIME * drift_speed * 0.5));
	float alpha = radial * smoothstep(0.34, 0.78, wisp * 0.68 + wisp2 * 0.32) * mist_opacity;
	ALBEDO = mist_color;
	ALPHA = clamp(alpha, 0.0, 0.55);
}
