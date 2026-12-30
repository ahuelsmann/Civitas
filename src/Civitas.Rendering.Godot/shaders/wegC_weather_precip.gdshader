shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #120 — Peripheral Dynamic Weather Precipitation (Rain Streaks & Gentle Snow Flurries)
// Strictly obeys Andreas's UX rule: precipitation smoothly parts & clears around clear_focus_xz & settlements!

uniform vec3 precip_color : source_color = vec3(0.82, 0.90, 0.98);
uniform float precip_opacity : hint_range(0.0, 1.0) = 0.55;
uniform bool is_snow = false;
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 20.0;
uniform vec4 settlement_clear_zones[4];

varying vec3 v_world_pos;

float eval_clear_mask(vec2 wp_xz) {
	float m = smoothstep(clear_radius * 0.60, clear_radius * 1.45, length(wp_xz - clear_focus_xz));
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 6.0);
			float sm = smoothstep(r * 0.60, r * 1.45, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, sm);
		}
	}
	return m;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float clear_mask = eval_clear_mask(v_world_pos.xz);
	float shape = 0.0;
	if (is_snow) {
		float d = length(UV - vec2(0.5));
		shape = 1.0 - smoothstep(0.12, 0.48, d);
	} else {
		// Fine tapered rain streak
		float x_fade = 1.0 - smoothstep(0.08, 0.48, abs(UV.x - 0.5));
		float y_fade = smoothstep(0.0, 0.25, UV.y) * (1.0 - smoothstep(0.65, 1.0, UV.y));
		shape = x_fade * y_fade;
	}
	float alpha = shape * precip_opacity * clear_mask;
	if (alpha < 0.01) {
		discard;
	}
	ALBEDO = precip_color;
	ALPHA = clamp(alpha, 0.0, 0.85);
}
