shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, unshaded;

// Civitas #114 — Translucent Concentric Planetary Rings (Saturn / Uranus / Kepler-442c)

uniform vec3 inner_color : source_color = vec3(0.88, 0.78, 0.60);
uniform vec3 outer_color : source_color = vec3(0.62, 0.54, 0.44);
uniform float ring_opacity : hint_range(0.0, 1.0) = 0.82;

varying vec2 v_local_xz;

void vertex() {
	v_local_xz = VERTEX.xz;
}

void fragment() {
	float r = length(v_local_xz);
	// Ring mesh spans normalized radius 0.54..1.0
	float t = clamp((r - 0.54) / 0.46, 0.0, 1.0);
	float edge_fade = smoothstep(0.0, 0.09, t) * (1.0 - smoothstep(0.90, 1.0, t));

	// Concentric fine ice/dust ringlets + Cassini division gap
	float bands = 0.62 + 0.24 * sin(t * 48.0) + 0.14 * cos(t * 112.0);
	float cassini = 1.0 - smoothstep(0.56, 0.60, t) * (1.0 - smoothstep(0.63, 0.68, t)) * 0.82;

	vec3 col = mix(inner_color, outer_color, t) * (0.78 + 0.34 * bands);
	ALBEDO = col;
	ALPHA = clamp(edge_fade * bands * cassini * ring_opacity, 0.0, 1.0);
}
