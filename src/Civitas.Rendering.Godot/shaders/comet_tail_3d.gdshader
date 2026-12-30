shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas #125 — Glowing Comet Tapered Ion & Dust Tail Shader
// Streams softly away from the central star with animated cyan-gold plasma filaments.

uniform vec3 ion_color : source_color = vec3(0.32, 0.88, 1.0);
uniform vec3 dust_color : source_color = vec3(1.0, 0.82, 0.46);
uniform float tail_intensity : hint_range(0.0, 3.0) = 1.45;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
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
	// UV.x: 0.0 at comet coma head -> 1.0 at far tail tip
	// UV.y: 0.0..1.0 across tail width (0.5 = centerline)
	float along = clamp(UV.x, 0.0, 1.0);
	float across = abs(UV.y - 0.5) * 2.0;

	// Tapered profile: narrow near coma, gently flaring then fading out
	float half_width = mix(0.28, 0.96, pow(along, 0.72));
	float cross_mask = 1.0 - smoothstep(0.0, half_width, across);
	cross_mask = pow(clamp(cross_mask, 0.0, 1.0), 1.65);

	float length_fade = smoothstep(0.0, 0.06, along) * pow(1.0 - along, 1.45);
	float stream_a = vnoise(vec2(along * 6.5 - TIME * 1.8, UV.y * 5.0));
	float stream_b = vnoise(vec2(along * 13.0 - TIME * 2.9, UV.y * 9.5 + 3.1));
	float filaments = 0.58 + 0.42 * (stream_a * 0.65 + stream_b * 0.35);

	// Bright cyan ion core + softer golden dust outer plume
	float core_w = 1.0 - smoothstep(0.0, 0.35, across);
	vec3 col = mix(dust_color, ion_color, clamp(core_w * 0.78 + (1.0 - along) * 0.35, 0.0, 1.0));
	float head_boost = 1.0 + 1.15 * exp(-along * 7.5);
	float alpha = cross_mask * length_fade * filaments * tail_intensity * 0.58;

	ALBEDO = col * alpha * head_boost;
	ALPHA = clamp(alpha, 0.0, 1.0);
}
