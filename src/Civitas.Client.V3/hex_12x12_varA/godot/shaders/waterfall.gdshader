shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx;

// MS5B Refined Translucent AAA Cliff Waterfall Shader
// Layered foaming whitewater streaks over glassy translucent turquoise cascade (ZERO opaque cyan box!)
uniform vec3 water_color : source_color = vec3(0.24, 0.72, 0.74);
uniform vec3 foam_color  : source_color = vec3(0.96, 0.98, 1.00);
uniform float fall_speed = 1.85;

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
	// Organic feathered horizontal edge breakup so silhouette is never a straight rectangle
	float edge_jitter = (vnoise(vec2(UV.x * 6.0, UV.y * 5.0 - t * 1.4)) - 0.5) * 0.18;
	float edge_fade = smoothstep(0.02, 0.24, UV.x + edge_jitter) * (1.0 - smoothstep(0.76, 0.98, UV.x + edge_jitter));

	// Multi-layered falling whitewater foam ribbons
	float s1 = vnoise(vec2(UV.x * 14.0, UV.y * 4.2 - t * 2.4));
	float s2 = vnoise(vec2(UV.x * 28.0 + 4.3, UV.y * 7.5 - t * 3.8));
	float s3 = vnoise(vec2(UV.x * 46.0 - 2.1, UV.y * 12.0 - t * 4.8));
	float ribbons = smoothstep(0.36, 0.78, s1 * 0.50 + s2 * 0.35 + s3 * 0.15);

	float top_lip = (1.0 - smoothstep(0.0, 0.18, UV.y)) * smoothstep(0.25, 0.75, s2);
	float bot_splash = smoothstep(0.68, 1.0, UV.y);

	float foam = clamp(ribbons * 0.85 + top_lip * 0.55 + bot_splash * 0.80, 0.0, 1.0);
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5);

	vec3 col = mix(water_color, foam_color, foam);
	ALBEDO = col;
	EMISSION = foam_color * (foam * 0.18 + bot_splash * 0.14);
	// Translucent glassy cascade (0.22) with crisp white foaming streaks (0.86)
	ALPHA = clamp(edge_fade * mix(0.22 + fresnel * 0.25, 0.88, foam), 0.0, 0.90);
	ROUGHNESS = mix(0.08, 0.36, foam);
	SPECULAR = 0.65;
}
