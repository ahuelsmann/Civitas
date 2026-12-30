shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded;

// Civitas #120 — Nature's Fury: Active Volcano Billowing Smoke Plume with Molten Under-Glow
// Earth & Kepler ONLY on VolcanicCaldera hexes!

uniform vec3 smoke_dark : source_color = vec3(0.18, 0.17, 0.19);
uniform vec3 smoke_light : source_color = vec3(0.56, 0.54, 0.52);
uniform vec3 magma_glow : source_color = vec3(1.00, 0.38, 0.08);
uniform float night_glow_boost : hint_range(0.0, 2.5) = 0.85;
uniform float plume_opacity : hint_range(0.0, 0.9) = 0.62;

varying float v_cycle;
varying vec3 v_obj_nrm;

void vertex() {
	// INSTANCE_CUSTOM.r = normalized rise cycle [0..1], .g = seed
	v_cycle = INSTANCE_CUSTOM.r;
	v_obj_nrm = normalize(NORMAL);
}

void fragment() {
	float ndv = abs(dot(normalize(NORMAL), VIEW));
	float puff_edge = smoothstep(0.12, 0.72, ndv);
	float rise_fade = smoothstep(0.0, 0.14, v_cycle) * (1.0 - smoothstep(0.68, 1.0, v_cycle));

	// Warm sunlight on upper hemisphere, cool charcoal ash on underside
	float top_t = clamp(v_obj_nrm.y * 0.5 + 0.5, 0.0, 1.0);
	vec3 col = mix(smoke_dark, smoke_light, smoothstep(0.20, 0.85, top_t));

	// Pulsing molten-lava under-lighting near the caldera throat (especially dramatic at Sunset/Night!)
	float pulse = 0.82 + 0.18 * sin(TIME * 2.8);
	float under_lit = (1.0 - smoothstep(0.0, 0.42, v_cycle)) * clamp(0.65 - v_obj_nrm.y * 0.65, 0.0, 1.0);
	col += magma_glow * under_lit * pulse * (0.65 + 0.75 * night_glow_boost);

	ALBEDO = col;
	ALPHA = clamp(puff_edge * rise_fade * plume_opacity, 0.0, 0.80);
}
