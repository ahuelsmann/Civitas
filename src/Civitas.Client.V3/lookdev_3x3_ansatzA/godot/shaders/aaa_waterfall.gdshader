shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas 3 Ansatz A — Cascading Mountain Waterfall Shader
uniform vec3 water_col : source_color = vec3(0.46, 0.72, 0.76);
uniform vec3 foam_col  : source_color = vec3(0.95, 0.97, 0.99);
uniform float flow_speed = 2.3;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.5);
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
	vec2 uv1 = vec2(UV.x * 7.5, UV.y * 3.8 - TIME * flow_speed);
	vec2 uv2 = vec2(UV.x * 14.0 + 1.7, UV.y * 7.2 - TIME * flow_speed * 1.45);
	float s1 = vnoise(uv1);
	float s2 = vnoise(uv2);
	float streaks = s1 * 0.62 + s2 * 0.38;

	// More aerated white foam at top lip crest & bottom plunge impact
	float lip_foam = smoothstep(0.22, 0.0, UV.y);
	float splash_foam = smoothstep(0.72, 1.0, UV.y);
	float edge_fade = smoothstep(0.0, 0.14, UV.x) * smoothstep(1.0, 0.86, UV.x);

	float whitewater = clamp(smoothstep(0.32, 0.76, streaks) + lip_foam * 0.55 + splash_foam * 0.65, 0.0, 1.0);
	ALBEDO = mix(water_col, foam_col, whitewater);
	ROUGHNESS = mix(0.12, 0.52, whitewater);
	SPECULAR = 0.85;
	ALPHA = clamp((0.68 + 0.32 * whitewater) * edge_fade, 0.0, 0.96);
}
