shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Soft radial-fade animated waterfall plunge splash foam (ZERO hard cylinder edge!)
uniform vec3 foam_color : source_color = vec3(0.95, 0.98, 1.00);
uniform vec3 aqua_color : source_color = vec3(0.38, 0.84, 0.86);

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
	vec2 centered = UV * 2.0 - 1.0;
	float r = length(centered);
	float ang = atan(centered.y, centered.x);

	// Expanding turbulent whitewater rings
	float ring1 = vnoise(vec2(ang * 3.0, r * 6.0 - TIME * 2.6));
	float ring2 = vnoise(vec2(centered.x * 5.0 + TIME * 0.8, centered.y * 5.0 - TIME * 1.1));
	float froth = smoothstep(0.28, 0.78, ring1 * 0.55 + ring2 * 0.45);

	float radial_fade = 1.0 - smoothstep(0.18, 0.96, r);
	float core = 1.0 - smoothstep(0.0, 0.48, r);
	float alpha = radial_fade * clamp(core * 0.92 + froth * 0.72, 0.0, 0.92);

	ALBEDO = mix(aqua_color, foam_color, clamp(core + froth * 0.65, 0.0, 1.0));
	ALPHA = alpha;
}
