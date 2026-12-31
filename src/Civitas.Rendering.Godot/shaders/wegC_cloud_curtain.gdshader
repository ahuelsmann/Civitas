shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #120 — Falling Rain & Snow Curtains Directly Beneath Drifting 3D Diorama Weather Clouds
// Smoothly parts & clears around clear_focus_xz & settlements so gameplay readability stays 100% crisp!

uniform vec3 curtain_color : source_color = vec3(0.76, 0.86, 0.98);
uniform float curtain_opacity : hint_range(0.0, 0.85) = 0.42;
uniform bool is_snow = false;
uniform float fall_speed = 1.65;
uniform float slant = 0.14;

uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 19.0;
uniform float clear_strength : hint_range(0.0, 1.0) = 0.0;
uniform vec4 settlement_clear_zones[4];

varying vec3 v_world_pos;
varying float v_inst_seed;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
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

float eval_clear_mask(vec2 wp_xz) {
	float focus_m = smoothstep(clear_radius * 0.58, clear_radius * 1.48, length(wp_xz - clear_focus_xz));
	float m = mix(1.0, focus_m, clear_strength);
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 6.0);
			float sm = smoothstep(r * 0.58, r * 1.48, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, mix(1.0, sm, max(clear_strength, 0.35)));
		}
	}
	return m;
}

void vertex() {
	v_inst_seed = INSTANCE_CUSTOM.x;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float clear_mask = eval_clear_mask(v_world_pos.xz);
	float cam_fade = smoothstep(14.0, 28.0, length(CAMERA_POSITION_WORLD - v_world_pos));
	// Feather horizontally & vertically (tucked into cloud belly at top, soft mist at ground)
	float edge_x = 1.0 - smoothstep(0.14, 0.50, abs(UV.x - 0.5));
	float edge_y = smoothstep(0.0, 0.22, UV.y) * (1.0 - smoothstep(0.76, 1.0, UV.y));

	float pattern = 0.0;
	if (is_snow) {
		float sway = sin(UV.y * 5.0 + TIME * 1.1 + v_inst_seed * 6.0) * 0.06;
		vec2 suv = vec2((UV.x + sway) * 9.0 + v_inst_seed * 5.1, UV.y * 6.0 - TIME * 0.42);
		float f1 = smoothstep(0.54, 0.84, vnoise(suv));
		float f2 = smoothstep(0.58, 0.88, vnoise(suv * 1.85 + vec2(3.7, -1.9)));
		pattern = clamp(f1 * 0.65 + f2 * 0.55 + 0.14, 0.0, 1.0);
	} else {
		// Slanted falling rain curtain streaks
		float sx = UV.x + UV.y * slant;
		float s1 = smoothstep(0.46, 0.86, vnoise(vec2(sx * 24.0 + v_inst_seed * 9.3, UV.y * 3.8 - TIME * fall_speed)));
		float s2 = smoothstep(0.52, 0.90, vnoise(vec2(sx * 42.0 - v_inst_seed * 4.7, UV.y * 5.2 - TIME * (fall_speed * 1.35))));
		pattern = clamp(s1 * 0.60 + s2 * 0.55 + 0.12, 0.0, 1.0);
	}

	float alpha = edge_x * edge_y * pattern * curtain_opacity * clear_mask * cam_fade;
	if (alpha < 0.012) {
		discard;
	}
	ALBEDO = curtain_color;
	ALPHA = clamp(alpha, 0.0, 0.72);
}
