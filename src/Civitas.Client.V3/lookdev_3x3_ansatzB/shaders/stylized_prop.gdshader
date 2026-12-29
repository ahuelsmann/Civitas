shader_type spatial;

// Clean Painterly Stylized Prop Shader (toadstools, wildflowers, grapes, ferns, lily pads, gold crystals)
uniform vec3 albedo_color : source_color = vec3(0.9, 0.8, 0.3);
uniform vec3 shadow_tint  : source_color = vec3(0.34, 0.40, 0.60);
uniform vec3 rim_color    : source_color = vec3(1.0, 0.95, 0.78);
uniform float rim_strength : hint_range(0.0, 1.0) = 0.28;
uniform float emission_strength : hint_range(0.0, 2.0) = 0.0;
uniform float roughness_val : hint_range(0.05, 1.0) = 0.62;

void fragment() {
	ALBEDO = albedo_color;
	ROUGHNESS = roughness_val;
	SPECULAR = mix(0.45, 0.12, roughness_val);
	if (emission_strength > 0.001) {
		EMISSION = albedo_color * emission_strength;
	}
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = smoothstep(-0.08, 0.26, ndl) * ATTENUATION;
	float hi  = smoothstep(0.58, 0.84, ndl) * ATTENUATION;
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	float rim = fresnel * rim_strength * smoothstep(-0.1, 0.5, ndl);

	vec3 shade = mix(shadow_tint * 0.56, vec3(1.08, 1.03, 0.90), lit);
	shade += vec3(0.14, 0.12, 0.04) * hi;
	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * 0.92 + rim_color * rim * LIGHT_COLOR;
}
