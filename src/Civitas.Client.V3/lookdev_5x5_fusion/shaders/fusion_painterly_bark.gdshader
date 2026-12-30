shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas 3 — Painterly PBR Fusion Tree Bark Shader
// Uses hand-painted bark & mossy roots inside standard PBR lighting so trunks ground seamlessly onto 2K forest soil!
uniform sampler2D bark_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D brushstroke_norm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 bark_tint  : source_color = vec3(0.86, 0.80, 0.74);
uniform vec3 moss_color : source_color = vec3(0.22, 0.42, 0.16);

varying vec4 v_vcol;

void vertex() {
	v_vcol = COLOR;
}

void fragment() {
	vec3 bark = texture(bark_tex, UV * vec2(1.5, 1.5)).rgb * bark_tint;
	float ao = mix(0.62, 1.04, clamp(v_vcol.r, 0.0, 1.0));
	bark *= ao;

	// Velvety moss crawling up flared roots where trunk meets forest_ground_04
	float moss = smoothstep(0.26, 0.78, v_vcol.g);
	ALBEDO = mix(bark, moss_color, moss * 0.68);
	ROUGHNESS = 0.88;
	SPECULAR = 0.18;
	METALLIC = 0.0;
	AO = mix(0.55, 1.0, clamp(v_vcol.r, 0.0, 1.0));
	NORMAL_MAP = texture(brushstroke_norm, UV * 2.2).rgb;
	NORMAL_MAP_DEPTH = 0.48;
}
