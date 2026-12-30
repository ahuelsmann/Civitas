shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D bark_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform vec3 tint_color : source_color = vec3(0.42, 0.30, 0.22);
uniform float uv_scale = 2.0;

void fragment() {
	vec3 tex = texture(bark_tex, UV * uv_scale).rgb;
	ALBEDO = clamp(tex * tint_color * 1.45, vec3(0.03), vec3(0.92));
	ROUGHNESS = 0.86;
	SPECULAR = 0.14;
}
