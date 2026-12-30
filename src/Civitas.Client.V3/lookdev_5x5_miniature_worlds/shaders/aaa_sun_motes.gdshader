shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Drifting Golden Sun-Motes / Woodland Pollen
uniform vec3 mote_color : source_color = vec3(1.0, 0.88, 0.55);
uniform float mote_alpha = 0.52;

void vertex() {
	// Camera-facing billboard
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		INV_VIEW_MATRIX[0],
		INV_VIEW_MATRIX[1],
		INV_VIEW_MATRIX[2],
		MODEL_MATRIX[3]
	);
}

void fragment() {
	vec2 d = UV - vec2(0.5);
	float r = length(d) * 2.0;
	float glow = pow(clamp(1.0 - r, 0.0, 1.0), 2.4);
	ALBEDO = mote_color * 1.4;
	ALPHA = glow * mote_alpha;
}
