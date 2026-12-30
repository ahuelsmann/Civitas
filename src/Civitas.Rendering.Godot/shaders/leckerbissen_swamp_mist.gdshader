shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #115 — Translucent Drifting Low Swamp Mist Wisps
uniform vec3 mist_color : source_color = vec3(0.76, 0.88, 0.84);
uniform float mist_opacity : hint_range(0.0, 0.8) = 0.34;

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

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += 0.03 * sin(TIME * 0.9 + v_world_pos.x * 1.3 + v_world_pos.z);
}

void fragment() {
	vec2 c = UV * 2.0 - 1.0;
	float radial = clamp(1.0 - dot(c, c), 0.0, 1.0);
	float wisp1 = vnoise(v_world_pos.xz * 1.35 + vec2(TIME * 0.16, -TIME * 0.10));
	float wisp2 = vnoise(v_world_pos.xz * 2.60 + vec2(-TIME * 0.12, TIME * 0.14));
	float wisp = smoothstep(0.30, 0.82, wisp1 * 0.65 + wisp2 * 0.35);

	ALBEDO = mist_color;
	ALPHA = radial * radial * wisp * mist_opacity;
}
