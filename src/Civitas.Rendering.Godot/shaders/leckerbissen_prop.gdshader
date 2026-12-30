shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec3 base_tint : source_color = vec3(0.45, 0.62, 0.28);
uniform vec3 top_tint  : source_color = vec3(0.82, 0.88, 0.42);
uniform float roughness_val : hint_range(0.05, 1.0) = 0.62;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform float emission_strength : hint_range(0.0, 2.0) = 0.0;
uniform vec3 emission_tint : source_color = vec3(1.0, 0.82, 0.28);
uniform float wind_amp : hint_range(0.0, 0.2) = 0.0;

varying float v_height_t;

void vertex() {
	v_height_t = clamp(VERTEX.y * 1.6, 0.0, 1.0);
	if (wind_amp > 0.001) {
		vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		float w = sin(wp.x * 1.6 + wp.z * 1.3 + TIME * 2.2) * wind_amp * v_height_t;
		VERTEX.x += w;
	}
}

void fragment() {
	vec3 col = mix(base_tint, top_tint, v_height_t);
	ALBEDO = col;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	EMISSION = emission_tint * emission_strength;
}
