shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 + #124-5 — Sculpted 3D Alpine Meltwater Waterfall Cascade
uniform vec3 water_tint : source_color = vec3(0.20, 0.68, 0.76);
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
	vec2 flow_uv = vec2(UV.x * 4.2, UV.y * 6.5 - TIME * 2.8);
	float streak = vnoise(flow_uv) * 0.60 + vnoise(flow_uv * 2.4 + vec2(1.7, -TIME * 1.8)) * 0.40;
	float edge_fade = smoothstep(0.0, 0.20, UV.x) * smoothstep(1.0, 0.80, UV.x);
	float crest_foam = smoothstep(0.18, 0.0, UV.y) * 0.55;
	float plunge_foam = smoothstep(0.72, 1.0, UV.y) * 0.75;
	float foam = clamp(smoothstep(0.38, 0.76, streak) + crest_foam + plunge_foam, 0.0, 1.0);

	ALBEDO = mix(water_tint, foam_tint, foam * 0.84);
	EMISSION = foam_tint * foam * 0.06;
	ROUGHNESS = mix(0.08, 0.34, foam);
	SPECULAR = 0.86;
	ALPHA = clamp(edge_fade * (0.76 + foam * 0.24), 0.0, 1.0);
}
