shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 shallow_color : source_color = vec3(0.09, 0.20, 0.24);
uniform vec3 deep_color : source_color = vec3(0.03, 0.08, 0.13);
uniform vec3 sky_reflect_color : source_color = vec3(0.55, 0.68, 0.80);
uniform vec3 foam_color : source_color = vec3(0.78, 0.86, 0.90);
uniform float flow_speed = 0.42;

varying vec3 v_world_pos;
varying float v_depth;

float hash21(vec2 p) {
	p = fract(p * vec2(234.34, 435.345));
	p += dot(p, p + 34.23);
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

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Vertex color R carries precomputed riverbed depth (0 at bank, 1 at center channel)
	v_depth = COLOR.r;
	float ripple = sin(v_world_pos.x * 2.4 + TIME * 1.9) * cos(v_world_pos.z * 2.1 - TIME * 1.4) * 0.018;
	VERTEX.y += ripple * clamp(v_depth * 2.0, 0.0, 1.0);
}

void fragment() {
	vec2 flow_uv1 = v_world_pos.xz * 0.85 + vec2(TIME * flow_speed * 0.45, TIME * flow_speed * 0.75);
	vec2 flow_uv2 = v_world_pos.xz * 1.45 + vec2(-TIME * flow_speed * 0.25, TIME * flow_speed * 0.55);

	float n1 = noise(flow_uv1 * 2.6);
	float n2 = noise(flow_uv2 * 3.8);
	float wave = n1 * 0.6 + n2 * 0.4;

	float eps = 0.08;
	float nx = noise((flow_uv1 + vec2(eps, 0.0)) * 2.6) - n1;
	float nz = noise((flow_uv1 + vec2(0.0, eps)) * 2.6) - n1;
	vec3 perturbed = normalize(vec3(-nx * 1.8, 1.0, -nz * 1.8));
	NORMAL = normalize(mix(NORMAL, perturbed, 0.35));

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.6);
	vec3 water_base = mix(shallow_color, deep_color, smoothstep(0.05, 0.72, v_depth));
	vec3 water_col = mix(water_base, sky_reflect_color, clamp(fresnel * 0.72, 0.0, 0.75));

	float shore_foam = (1.0 - smoothstep(0.0, 0.26, v_depth)) * smoothstep(0.38, 0.68, wave);
	water_col = mix(water_col, foam_color, shore_foam * 0.75);

	ALBEDO = water_col;
	ROUGHNESS = mix(0.07, 0.26, shore_foam);
	METALLIC = 0.04;
	SPECULAR = 0.65;
	ALPHA = clamp(smoothstep(0.0, 0.14, v_depth) * 0.90 + shore_foam * 0.35, 0.22, 0.94);
}
