shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, unshaded;

uniform vec3 core_color : source_color = vec3(1.0, 0.96, 0.78);
uniform vec3 surface_color : source_color = vec3(1.0, 0.68, 0.22);
uniform vec3 rim_color : source_color = vec3(1.0, 0.42, 0.12);

float hash31(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float n000 = hash31(i);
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

varying vec3 v_local_pos;

void vertex() {
	v_local_pos = VERTEX;
}

void fragment() {
	vec3 dir = normalize(v_local_pos);
	float t = TIME * 0.35;
	float n1 = noise3(dir * 5.2 + vec3(t, -t * 0.7, t * 0.5));
	float n2 = noise3(dir * 10.5 - vec3(t * 0.8, t * 0.6, -t * 0.4));
	float plasma = n1 * 0.65 + n2 * 0.35;

	float fresnel = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.2);
	vec3 col = mix(surface_color, core_color, smoothstep(0.32, 0.82, plasma));
	col = mix(col, rim_color, fresnel * 0.58);

	ALBEDO = col * 1.45;
}
