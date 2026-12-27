shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

uniform vec3 ripple_color : source_color = vec3(0.58, 0.96, 0.98);
uniform vec3 glint_color : source_color = vec3(1.0, 0.98, 0.88);

void fragment() {
	vec2 p = (UV - vec2(0.5)) * 2.0;
	float r = length(p);
	float angle = atan(p.y, p.x);

	float t = TIME * 2.2;
	float ring1 = smoothstep(0.18, 0.0, abs(fract(r * 1.4 - t * 0.28) - 0.5));
	float ring2 = smoothstep(0.16, 0.0, abs(fract(r * 2.2 - t * 0.36 + 0.35) - 0.5));

	// Sparkling leaping fish silhouettes / glints circling in the shoal
	float shoal_arc = smoothstep(0.72, 0.96, sin(angle * 5.0 + t * 1.8) * 0.5 + 0.5) * smoothstep(0.15, 0.45, r) * (1.0 - smoothstep(0.55, 0.85, r));
	float fade = 1.0 - smoothstep(0.45, 0.96, r);
	float alpha = clamp((ring1 * 0.55 + ring2 * 0.42 + shoal_arc * 0.85) * fade, 0.0, 0.92);

	ALBEDO = mix(ripple_color, glint_color, clamp(shoal_arc * 0.85 + ring2 * 0.30, 0.0, 1.0));
	ALPHA = alpha;
}
