shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas #115 — Subtle Golden-Hour Painterly God-Ray Sunbeam Shafts (Humankind Image 1 signature!)

uniform vec3 beam_color : source_color = vec3(1.00, 0.92, 0.70);
uniform float beam_opacity : hint_range(0.0, 0.4) = 0.12;

void fragment() {
	// Soft horizontal shaft falloff + smooth top/bottom fade
	float horiz = 1.0 - smoothstep(0.0, 0.50, abs(UV.x - 0.5));
	float streaks = 0.55 + 0.45 * sin(UV.x * 26.0 + TIME * 0.35) * cos(UV.x * 13.0 - TIME * 0.22);
	float vert = smoothstep(0.0, 0.28, UV.y) * (1.0 - smoothstep(0.62, 1.0, UV.y));
	float fresnel = pow(abs(dot(NORMAL, VIEW)), 1.2);
	float a = horiz * horiz * vert * streaks * fresnel * beam_opacity;
	ALBEDO = beam_color * a;
	ALPHA = clamp(a, 0.0, 0.32);
}
