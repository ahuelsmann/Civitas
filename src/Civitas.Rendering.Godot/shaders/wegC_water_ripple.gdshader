shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #124-7 — Delicate Expanding Concentric Water Ripples around FishShoal / Tuna / Crabs

uniform vec3 ripple_color : source_color = vec3(0.86, 0.96, 0.98);
uniform float ripple_opacity : hint_range(0.0, 0.8) = 0.42;

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 d = (UV - vec2(0.5)) * 2.0;
	float r = length(d);
	if (r > 1.0) {
		discard;
	}
	float phase = fract(v_world_pos.x * 0.13 + v_world_pos.z * 0.17);
	float t1 = fract(TIME * 0.42 + phase);
	float t2 = fract(TIME * 0.42 + phase + 0.5);
	float ring1 = (1.0 - smoothstep(0.02, 0.11, abs(r - t1 * 0.92))) * (1.0 - t1);
	float ring2 = (1.0 - smoothstep(0.02, 0.11, abs(r - t2 * 0.92))) * (1.0 - t2);
	float alpha = clamp((ring1 + ring2) * ripple_opacity * (1.0 - smoothstep(0.75, 1.0, r)), 0.0, 0.72);
	if (alpha < 0.01) {
		discard;
	}
	ALBEDO = ripple_color;
	ALPHA = alpha;
}
