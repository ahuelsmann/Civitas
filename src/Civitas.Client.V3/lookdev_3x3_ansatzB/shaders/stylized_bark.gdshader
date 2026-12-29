shader_type spatial;

// Hand-Painted Stylized Tree Bark Shader (with velvety mossy root blend)
uniform sampler2D bark_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D brushstroke_norm : hint_normal, filter_linear_mipmap, repeat_enable;

uniform vec3 bark_tint  : source_color = vec3(1.0, 0.96, 0.92);
uniform vec3 moss_color : source_color = vec3(0.28, 0.60, 0.26);
uniform vec3 shadow_tint: source_color = vec3(0.32, 0.36, 0.54);

varying vec4 v_vcol;

void vertex() {
	v_vcol = COLOR;
}

void fragment() {
	vec3 bark = texture(bark_tex, UV * vec2(1.5, 1.5)).rgb * bark_tint;
	float ao = mix(0.65, 1.08, clamp(v_vcol.r, 0.0, 1.0));
	bark *= ao;

	// Soft moss crawling up flared roots
	float moss = smoothstep(0.28, 0.80, v_vcol.g);
	ALBEDO = mix(bark, moss_color, moss * 0.72);
	ROUGHNESS = 0.86;
	SPECULAR = 0.06;
	NORMAL_MAP = texture(brushstroke_norm, UV * 2.2).rgb;
	NORMAL_MAP_DEPTH = 0.30;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = smoothstep(-0.08, 0.24, ndl) * ATTENUATION;
	vec3 shade = mix(shadow_tint * 0.55, vec3(1.05, 1.00, 0.88), lit);
	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * 0.88;
}
