shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec3 base_tint : source_color = vec3(0.45, 0.62, 0.28);
uniform vec3 top_tint  : source_color = vec3(0.82, 0.88, 0.42);
uniform float roughness_val : hint_range(0.05, 1.0) = 0.62;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform float emission_strength : hint_range(0.0, 2.0) = 0.0;
uniform vec3 emission_tint : source_color = vec3(1.0, 0.82, 0.28);
uniform float wind_amp : hint_range(0.0, 0.2) = 0.0;
uniform float weather_wind_boost : hint_range(0.5, 3.0) = 1.0;
uniform float season_frost_mix : hint_range(0.0, 1.0) = 0.0;

varying float v_height_t;

void vertex() {
	v_height_t = clamp(VERTEX.y * 1.6, 0.0, 1.0);
	if (wind_amp > 0.001) {
		vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		// Coherent travelling 2D Global Wind Wave Field (#124-3)
		float wind_wave = sin(wp.x * 0.14 + wp.z * 0.09 - TIME * 1.65);
		float local_sway = sin(wp.x * 1.15 + wp.z * 0.95 - TIME * 2.15) * 0.45;
		float bend = wind_amp * weather_wind_boost * v_height_t;
		VERTEX.x += (wind_wave * 0.80 + local_sway) * bend;
		VERTEX.z += (wind_wave * 0.48 + local_sway * 0.40) * bend;
	}
}

void fragment() {
	vec3 col = mix(base_tint, top_tint, v_height_t);
	if (season_frost_mix > 0.01 && wind_amp > 0.001) {
		col = mix(col, vec3(0.84, 0.89, 0.96), smoothstep(0.55, 1.0, v_height_t) * season_frost_mix * 0.55);
	}
	ALBEDO = col;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	EMISSION = emission_tint * emission_strength;
}
