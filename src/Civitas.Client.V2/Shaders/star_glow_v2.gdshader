shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

uniform vec3 glow_tint : source_color = vec3(1.0, 0.85, 0.45);
uniform float intensity = 1.35;
uniform bool use_instance_color = false;

void vertex() {
	// Camera-facing billboard for smooth radial star/sun glow
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
		vec4(0.0, 1.0, 0.0, 0.0),
		vec4(normalize(INV_VIEW_MATRIX[2].xyz), 0.0),
		MODEL_MATRIX[3]
	);
	// Preserve uniform scale from MODEL_MATRIX
	float sx = length(MODEL_MATRIX[0].xyz);
	float sy = length(MODEL_MATRIX[1].xyz);
	VERTEX.x *= sx;
	VERTEX.y *= sy;
}

void fragment() {
	vec2 p = (UV - vec2(0.5)) * 2.0;
	float r = length(p);
	float glow = exp(-r * r * 5.2) * (1.0 - smoothstep(0.55, 1.0, r));
	float core = exp(-r * r * 24.0);
	vec3 col = use_instance_color ? COLOR.rgb : glow_tint;
	ALBEDO = col * (glow * intensity + core * 0.9);
	ALPHA = clamp(glow * 0.95 + core, 0.0, 1.0);
}
