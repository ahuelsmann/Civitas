shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #124-1 + #120 — Soft Atmospheric Peripheral Cloud-Bank Wisps
// Hovering high above map edges & oceans, smoothly parting around the active gameplay focus & settlements!

uniform vec3 cloud_color : source_color = vec3(0.95, 0.96, 0.98);
uniform float cloud_opacity : hint_range(0.0, 0.85) = 0.28;
uniform float drift_speed = 0.045;
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 22.0;
uniform vec4 settlement_clear_zones[4];

varying vec3 v_world_pos;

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

float fbm(vec2 p) {
	return 0.54 * vnoise(p) + 0.30 * vnoise(p * 2.12 + vec2(3.4, -1.2)) + 0.16 * vnoise(p * 4.30 - vec2(1.9, 4.7));
}

float eval_clear_mask(vec2 wp_xz) {
	float m = smoothstep(clear_radius * 0.65, clear_radius * 1.65, length(wp_xz - clear_focus_xz));
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 6.0);
			float sm = smoothstep(r * 0.65, r * 1.65, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, sm);
		}
	}
	return m;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 d = UV - vec2(0.5);
	float radial = 1.0 - smoothstep(0.08, 0.50, length(d));
	float wisp = fbm(v_world_pos.xz * 0.075 + vec2(TIME * drift_speed, TIME * drift_speed * 0.55));
	float detail = vnoise(UV * 4.2 + vec2(-TIME * drift_speed * 0.8, TIME * drift_speed * 0.4));
	float clear_mask = eval_clear_mask(v_world_pos.xz);
	float shape = smoothstep(0.32, 0.78, wisp * 0.72 + detail * 0.28);
	float alpha = radial * shape * cloud_opacity * clear_mask;
	// Subtle warm sunlit top edge vs cooler underside
	vec3 col = mix(cloud_color * vec3(0.84, 0.89, 0.98), cloud_color, smoothstep(0.35, 0.75, wisp));
	ALBEDO = col;
	ALPHA = clamp(alpha, 0.0, 0.62);
}
