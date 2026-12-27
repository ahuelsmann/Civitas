shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 shallow_color : source_color = vec3(0.08, 0.16, 0.21);
uniform vec3 deep_color : source_color = vec3(0.03, 0.07, 0.11);
uniform vec3 sky_reflect_color : source_color = vec3(0.43, 0.50, 0.57);
uniform vec3 foam_color : source_color = vec3(0.74, 0.82, 0.86);
uniform float flow_speed = 0.45;

varying vec3 v_world_pos;
varying float v_depth;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_depth = COLOR.r;
}

void fragment() {
	vec2 p = v_world_pos.xz;
	float t = TIME * flow_speed;

	// Lightweight analytic dual-wave ripples (zero texture/hash loops for 60+ FPS Strategic)
	float w1 = sin(p.x * 2.1 + p.y * 1.4 + t * 2.8);
	float w2 = cos(p.x * 1.5 - p.y * 2.6 + t * 2.1);
	float w3 = sin(p.x * 4.3 + p.y * 3.7 - t * 3.4) * 0.5;
	float wave = (w1 + w2 + w3) * 0.25 + 0.5;

	vec3 perturbed = normalize(vec3((w1 - w2) * 0.14, 1.0, (w2 + w3) * 0.14));
	NORMAL = normalize(mix(NORMAL, perturbed, 0.42));

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.4);
	vec3 water_base = mix(shallow_color, deep_color, smoothstep(0.06, 0.72, v_depth));
	vec3 water_col = mix(water_base, sky_reflect_color, clamp(fresnel * 0.78, 0.0, 0.78));

	float shore_foam = (1.0 - smoothstep(0.0, 0.24, v_depth)) * smoothstep(0.44, 0.74, wave);
	water_col = mix(water_col, foam_color, shore_foam * 0.70);

	ALBEDO = water_col;
	ROUGHNESS = mix(0.08, 0.28, shore_foam);
	METALLIC = 0.04;
	SPECULAR = 0.62;
	ALPHA = clamp(smoothstep(0.0, 0.16, v_depth) * 0.90 + shore_foam * 0.35, 0.24, 0.94);
}
