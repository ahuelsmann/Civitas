shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

uniform float flame_speed = 3.1;
uniform float phase_offset = 0.0;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.5);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
		f.y
	);
}

void vertex() {
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	float sway = sin(TIME * 5.2 + phase_offset + h * 4.0) * 0.06 * h * h;
	VERTEX.x += sway;
	VERTEX.z += cos(TIME * 4.3 + phase_offset + h * 3.5) * 0.04 * h * h;
}

void fragment() {
	// UV.y = 1.0 at bottom, 0.0 at top; flip so y = 0 at base, 1 at tip
	float y = clamp(1.0 - UV.y, 0.0, 1.0);
	float x = (UV.x - 0.5) * 2.0;

	// Tapered teardrop envelope narrowing toward curling tip
	float width = mix(0.88, 0.08, pow(max(y, 0.001), 0.78));
	float radial = 1.0 - clamp(abs(x) / max(width, 0.01), 0.0, 1.0);

	float t = TIME * flame_speed + phase_offset;
	float n1 = noise(vec2(x * 2.4 + sin(t * 0.6) * 0.4, y * 3.4 - t));
	float n2 = noise(vec2(x * 4.8 - cos(t * 0.8) * 0.3, y * 6.2 - t * 1.45));
	float turb = n1 * 0.65 + n2 * 0.35;

	float base_fade = smoothstep(0.0, 0.14, y);
	float tip_fade = 1.0 - smoothstep(0.55, 1.0, y + (turb - 0.5) * 0.42);
	float shape = radial * base_fade * tip_fade;
	float mask = smoothstep(0.18, 0.64, shape + (turb - 0.42) * 0.45 * radial);

	// Bright white-gold core -> rich amber -> curling deep orange tips
	vec3 core_col = vec3(1.0, 0.95, 0.72) * 3.2;
	vec3 mid_col = vec3(1.0, 0.54, 0.11) * 2.3;
	vec3 tip_col = vec3(0.86, 0.20, 0.03) * 1.4;

	float core_mask = smoothstep(0.45, 0.88, shape * (1.0 - y * 0.65));
	vec3 col = mix(tip_col, mid_col, smoothstep(0.15, 0.65, shape));
	col = mix(col, core_col, core_mask);

	ALBEDO = col;
	ALPHA = clamp(mask * 0.95, 0.0, 0.96);
}
