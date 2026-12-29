shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_opaque;

// Animated Ghibli Painterly Waterfall Shader with cascading white gouache foam streaks!
uniform sampler2D foam_tex : source_color, filter_linear_mipmap, repeat_enable;

uniform vec3 water_col : source_color = vec3(0.28, 0.84, 0.90);
uniform vec3 foam_col  : source_color = vec3(0.98, 0.99, 1.00);
uniform float fall_speed = 1.65;

void fragment() {
	vec2 uv_fast = vec2(UV.x * 2.2, UV.y * 1.4 - TIME * fall_speed);
	vec2 uv_slow = vec2(UV.x * 3.8 + 0.3, UV.y * 2.0 - TIME * fall_speed * 0.72);
	float s1 = texture(foam_tex, uv_fast).r;
	float s2 = texture(foam_tex, uv_slow).r;

	// Bright foam at top lip and plunging base + vertical cascading streaks
	float top_lip = smoothstep(0.22, 0.0, UV.y);
	float bottom_splash = smoothstep(0.72, 1.0, UV.y);
	float streaks = smoothstep(0.32, 0.72, s1 * 0.65 + s2 * 0.55);

	float foam = clamp(max(streaks, max(top_lip * 0.92, bottom_splash * 0.96)), 0.0, 1.0);
	vec3 col = mix(water_col, foam_col, foam);

	ALBEDO = col;
	EMISSION = col * (0.14 + 0.16 * foam);
	ALPHA = mix(0.84, 0.98, foam);
	ROUGHNESS = 0.28;
}
