shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, unshaded;

// Civitas #114 — Radiant Animated Central Star Corona Shader

uniform vec3 core_color : source_color = vec3(1.0, 0.96, 0.82);
uniform vec3 plasma_color : source_color = vec3(1.0, 0.64, 0.18);
uniform float emission_boost = 2.4;
uniform float pulse_phase = 0.0;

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
	return mix(
		mix(mix(n000, n100, f.x), mix(n010, n110, f.x), f.y),
		mix(mix(n001, n101, f.x), mix(n011, n111, f.x), f.y),
		f.z
	);
}

void vertex() {
	v_obj_pos = normalize(VERTEX);
}

void fragment() {
	vec3 p = normalize(v_obj_pos);
	float t = TIME * 0.24;
	float n1 = noise3d(p * 5.2 + vec3(t, -t * 0.7, t * 0.5));
	float n2 = noise3d(p * 11.5 - vec3(t * 1.1, t * 0.8, -t * 0.6));
	float gran = clamp(n1 * 0.62 + n2 * 0.38, 0.0, 1.0);

	float view_dot = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float limb = pow(view_dot, 0.55);
	float pulse = 1.0 + 0.10 * sin(TIME * 1.35 + pulse_phase) + 0.04 * sin(TIME * 2.85 + pulse_phase * 1.9);
	vec3 col = mix(plasma_color, core_color, clamp(limb * 0.72 + gran * 0.38, 0.0, 1.0));
	ALBEDO = col * emission_boost * pulse;
}
