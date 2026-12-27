shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back;

// Unified Sunlit Style-B2 Material Shader for Bright B2 Hero GLBs (hut, runestone, father, mother, sheep, donkey)
// Preserves bright painted albedo with clean calibrated PBR + soft wrapped sunlit diffuse + crisp sky rim-light.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool has_albedo_tex = false;
uniform vec4 albedo_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float roughness_val : hint_range(0.1, 1.0) = 0.85;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform float saturation_boost : hint_range(0.4, 1.6) = 1.05;
uniform float brightness_lift : hint_range(0.6, 2.4) = 1.04;
uniform vec3 sky_shadow_tint : source_color = vec3(0.40, 0.54, 0.72);
uniform vec3 rim_color : source_color = vec3(0.76, 0.89, 1.0);
uniform float rim_strength : hint_range(0.0, 0.6) = 0.18;
uniform bool use_instance_color = false;

void fragment() {
	vec3 base_col = albedo_tint.rgb;
	if (use_instance_color) {
		base_col *= COLOR.rgb;
	}
	if (has_albedo_tex) {
		base_col *= texture(albedo_tex, UV).rgb;
	}

	float luma = dot(base_col, vec3(0.299, 0.587, 0.114));
	base_col = mix(vec3(luma), base_col, saturation_boost) * brightness_lift;

	float ndotv = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float rim = pow(1.0 - ndotv, 3.2) * rim_strength;

	ALBEDO = clamp(base_col, vec3(0.0), vec3(1.0));
	EMISSION = rim_color * rim * 0.35;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	SPECULAR = 0.22;
}

void light() {
	float ndotl = dot(NORMAL, LIGHT);
	float wrap = clamp((ndotl + 0.34) / 1.34, 0.0, 1.0);
	float lit = smoothstep(0.0, 0.92, wrap) * ATTENUATION;

	// Warm sunlit side + soft ambient fill on shaded side (never crushes dark interiors/eaves)
	vec3 direct = ALBEDO * LIGHT_COLOR * lit;
	vec3 shadow_fill = ALBEDO * sky_shadow_tint * (1.0 - lit) * 0.42;
	DIFFUSE_LIGHT += (direct + shadow_fill) / PI;
}
