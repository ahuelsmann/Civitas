shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back;

// Unified Stylized B2 Material Shader for TRELLIS Hero GLBs (hut, family, donkey, sheep, stag, wolf)
// Adds soft wrapped painterly diffuse lighting, warm sunlit lift, cool sky shadow tint, and subtle crisp sky rim-light.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool has_albedo_tex = false;
uniform vec4 albedo_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float roughness_val : hint_range(0.1, 1.0) = 0.84;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform float saturation_boost : hint_range(0.8, 1.4) = 1.14;
uniform float brightness_lift : hint_range(0.8, 1.4) = 1.12;
uniform vec3 sky_shadow_tint : source_color = vec3(0.36, 0.50, 0.68);
uniform vec3 rim_color : source_color = vec3(0.74, 0.88, 1.0);
uniform float rim_strength : hint_range(0.0, 0.6) = 0.22;

void fragment() {
	vec3 base_col = albedo_tint.rgb;
	if (has_albedo_tex) {
		base_col *= texture(albedo_tex, UV).rgb;
	}

	// Clean sunlit vibrancy lift so photorealistic scans match Civ VI painterly warmth
	float luma = dot(base_col, vec3(0.299, 0.587, 0.114));
	base_col = mix(vec3(luma), base_col, saturation_boost) * brightness_lift;

	// Subtle cool sky rim-light on grazing silhouettes
	float ndotv = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float rim = pow(1.0 - ndotv, 3.2) * rim_strength;

	ALBEDO = clamp(base_col, vec3(0.0), vec3(1.0));
	EMISSION = rim_color * rim * 0.45;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	SPECULAR = 0.24;
}

void light() {
	// Soft wrapped painterly diffuse lighting (Civ VI tactile readability)
	float ndotl = dot(NORMAL, LIGHT);
	float wrap = clamp((ndotl + 0.38) / 1.38, 0.0, 1.0);
	float lit = smoothstep(0.0, 0.92, wrap) * ATTENUATION;

	// Warm sunlit side + cool sky-blue shadow tint on unlit side
	vec3 direct = ALBEDO * LIGHT_COLOR * lit;
	vec3 shadow_fill = ALBEDO * sky_shadow_tint * (1.0 - lit) * 0.18;
	DIFFUSE_LIGHT += (direct + shadow_fill) / PI;
}
