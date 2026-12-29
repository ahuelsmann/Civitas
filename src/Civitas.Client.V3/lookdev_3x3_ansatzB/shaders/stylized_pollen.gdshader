shader_type spatial;
render_mode blend_mix, unshaded, depth_draw_never, cull_disabled;

// Soft glowing circular golden pollen / drifting blossom petal shader (replaces opaque square quads!)
uniform vec3 mote_color : source_color = vec3(1.0, 0.94, 0.62);

void vertex() {
	// Camera-facing billboard preserving instance scale!
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
		vec4(0.0, 1.0, 0.0, 0.0),
		vec4(normalize(INV_VIEW_MATRIX[2].xyz), 0.0),
		MODEL_MATRIX[3]
	);
	float sc = length(MODEL_MATRIX[0].xyz);
	VERTEX *= sc;
}

void fragment() {
	vec2 d = UV - vec2(0.5);
	float r = length(d) * 2.0;
	float soft_dot = smoothstep(1.0, 0.15, r);
	if (soft_dot < 0.02) {
		discard;
	}
	ALBEDO = mote_color;
	ALPHA = soft_dot * 0.85;
}
