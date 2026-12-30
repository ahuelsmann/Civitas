shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas #115 — Radiant Golden-Hour Painterly God-Ray Sunbeam Shafts (Humankind archipelago signature!)
// Subtle, ethereal volumetric light rays illuminating scenic coastal headlands & alpine valleys — NEVER blinding!

uniform vec3 beam_color : source_color = vec3(1.00, 0.93, 0.74);
uniform float beam_opacity : hint_range(0.0, 0.4) = 0.15;

void fragment() {
	// Soft horizontal envelope + fine parallel crepuscular ray shafts
	float horiz = 1.0 - smoothstep(0.0, 0.50, abs(UV.x - 0.5));
	float ray_a = 0.5 + 0.5 * sin(UV.x * 34.0 + TIME * 0.22);
	float ray_b = 0.5 + 0.5 * cos(UV.x * 19.0 - TIME * 0.16 + UV.y * 1.4);
	float streaks = 0.42 + 0.58 * (ray_a * 0.62 + ray_b * 0.38);

	// Soft ground-kiss shimmer near the bottom (UV.y near 1.0 in QuadMesh) + silky fade into upper sky
	float vert = smoothstep(0.0, 0.38, UV.y) * (1.0 - smoothstep(0.76, 1.0, UV.y));
	float ground_glow = exp(-pow((UV.y - 0.78) * 5.2, 2.0)) * 0.42;

	// Smooth viewing-angle fade so intersecting planes never show hard edges (visible from both low panorama & 4X overview!)
	float fresnel = pow(abs(dot(normalize(NORMAL), VIEW)), 0.85);
	float a = horiz * horiz * (vert * streaks + ground_glow * horiz) * fresnel * beam_opacity;
	ALBEDO = beam_color * a;
	ALPHA = clamp(a, 0.0, 0.34);
}
