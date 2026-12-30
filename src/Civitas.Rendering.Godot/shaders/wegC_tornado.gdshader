shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

// Civitas #120 — Nature's Fury: Twisting 3D Painterly Funnel Cloud Tornado (Windhose)
// Earth & Kepler ONLY during Sturm! Respects Soft Focus & Settlement Clear-Mask.

uniform vec3 funnel_dark : source_color = vec3(0.24, 0.28, 0.34);
uniform vec3 funnel_light : source_color = vec3(0.66, 0.71, 0.77);
uniform vec3 dust_tint : source_color = vec3(0.58, 0.50, 0.38);
uniform float funnel_opacity : hint_range(0.0, 0.9) = 0.68;

uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4];

varying vec3 v_world_pos;
varying float v_height_t;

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
	float m = smoothstep(clear_radius * 0.48, clear_radius * 1.25, length(wp_xz - clear_focus_xz));
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 4.0);
			float sm = smoothstep(r * 0.55, r * 1.35, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, sm);
		}
	}
	return m;
}

void vertex() {
	// CylinderMesh has y in [-0.5, +0.5] -> normalize to [0.0 bottom, 1.0 cloud-base top]
	float h = clamp(VERTEX.y + 0.5, 0.0, 1.0);
	v_height_t = h;

	// Tapered funnel profile: narrow base vortex flaring smoothly into storm cloud bell at top
	float taper = mix(0.20, 1.65, pow(h, 1.55)) + 0.07 * sin(h * 12.0 - TIME * 4.2);
	float twist_ang = h * 4.2 - TIME * 3.8;
	float ct = cos(twist_ang);
	float st = sin(twist_ang);
	vec2 xz = VERTEX.xz * taper;
	vec2 rot_xz = vec2(xz.x * ct - xz.y * st, xz.x * st + xz.y * ct);

	// Graceful S-curve swaying funnel bend
	float sway_x = sin(h * 3.4 - TIME * 1.35) * 0.58 * sin(h * 3.14159);
	float sway_z = cos(h * 2.9 - TIME * 1.15) * 0.46 * sin(h * 3.14159);
	VERTEX.x = rot_xz.x + sway_x;
	VERTEX.z = rot_xz.y + sway_z;

	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Swirling helical vortex cloud bands
	float swirl_u = UV.x * 6.0 + v_height_t * 3.2 - TIME * 2.6;
	float swirl_v = v_height_t * 5.0 - TIME * 1.2;
	float n1 = vnoise(vec2(swirl_u, swirl_v));
	float n2 = vnoise(vec2(swirl_u * 2.1 + 3.4, swirl_v * 1.9 - TIME * 0.9));
	float band = n1 * 0.62 + n2 * 0.38;

	// Soft edge fresnel so the funnel reads as a volumetric cloud column
	float ndv = abs(dot(normalize(NORMAL), VIEW));
	float edge_soft = smoothstep(0.06, 0.58, ndv);
	float vert_fade = smoothstep(0.0, 0.08, v_height_t) * (1.0 - smoothstep(0.84, 1.0, v_height_t));

	vec3 col = mix(funnel_dark, funnel_light, smoothstep(0.28, 0.82, band * 0.72 + v_height_t * 0.36));
	// Warm swirling dust/debris collar near the ground touch-down
	float dust_zone = 1.0 - smoothstep(0.02, 0.28, v_height_t);
	col = mix(col, dust_tint, dust_zone * 0.52);

	float clear_m = eval_clear_mask(v_world_pos.xz);
	float alpha = edge_soft * vert_fade * (0.48 + 0.52 * band) * funnel_opacity * clear_m;

	ALBEDO = col;
	ALPHA = clamp(alpha, 0.0, 0.82);
}
