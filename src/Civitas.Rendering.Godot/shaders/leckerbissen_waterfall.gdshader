shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 — Shimmering Alpine Meltwater Cascade (feeds the Mountain-to-Sea River!)
uniform vec3 water_tint : source_color = vec3(0.24, 0.72, 0.78);
uniform vec3 foam_tint  : source_color = vec3(0.94, 0.98, 1.00);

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

void fragment() {
	vec2 flow_uv = vec2(UV.x * 3.5, UV.y * 5.0 - TIME * 2.4);
	float streak = vnoise(flow_uv) * 0.65 + vnoise(flow_uv * 2.3 + vec2(1.7, -TIME * 1.4)) * 0.35;
	float edge_fade = smoothstep(0.0, 0.22, UV.x) * smoothstep(1.0, 0.78, UV.x);
	float foam = smoothstep(0.42, 0.78, streak) + smoothstep(0.75, 1.0, UV.y) * 0.65;
	foam = clamp(foam, 0.0, 1.0);

	ALBEDO = mix(water_tint, foam_tint, foam * 0.82);
	ROUGHNESS = mix(0.08, 0.35, foam);
	SPECULAR = 0.90;
	ALPHA = clamp(edge_fade * (0.72 + foam * 0.28), 0.0, 1.0);
}
