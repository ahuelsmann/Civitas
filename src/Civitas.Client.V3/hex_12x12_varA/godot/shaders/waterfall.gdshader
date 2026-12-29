shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// MS5 Animated Cliff Waterfall Ribbon Shader
// Scrolling turquoise-to-white foam streaks, crest froth & churning base splash
uniform vec3 water_color : source_color = vec3(0.28, 0.78, 0.78);
uniform vec3 foam_color  : source_color = vec3(0.95, 0.98, 1.00);
uniform float fall_speed = 1.65;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
		f.y
	);
}

void fragment() {
	float t = TIME * fall_speed;
	// UV.x = across ribbon [0..1], UV.y = top (0) -> bottom (1)
	float s1 = vnoise(vec2(UV.x * 11.0, UV.y * 4.5 - t * 2.2));
	float s2 = vnoise(vec2(UV.x * 22.0 + 3.1, UV.y * 8.0 - t * 3.4));
	float streaks = smoothstep(0.32, 0.78, s1 * 0.60 + s2 * 0.40);

	// Bright aerated froth at top lip and churning white splash at plunge base
	float top_lip = 1.0 - smoothstep(0.0, 0.22, UV.y);
	float bot_splash = smoothstep(0.72, 1.0, UV.y);
	float edge_fade = smoothstep(0.0, 0.14, UV.x) * (1.0 - smoothstep(0.86, 1.0, UV.x));

	float foam = clamp(streaks * 0.72 + top_lip * 0.65 + bot_splash * 0.85, 0.0, 1.0);
	vec3 col = mix(water_color, foam_color, foam);

	ALBEDO = col;
	EMISSION = foam_color * (foam * 0.28 + bot_splash * 0.18);
	ALPHA = clamp(edge_fade * mix(0.78, 0.96, foam), 0.0, 0.96);
	ROUGHNESS = mix(0.18, 0.42, foam);
	SPECULAR = 0.45;
}
