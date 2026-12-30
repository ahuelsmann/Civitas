shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #126 — Textured Crusted-Basalt Volcano Magma Shader
// Dark cooled volcanic basalt plates separated by pulsing incandescent orange-red magma fissures
// (NO flat solid orange circle!).

uniform float pulse_speed : hint_range(0.2, 4.0) = 1.15;
uniform float glow_intensity : hint_range(0.4, 5.0) = 2.6;

vec2 hash22(vec2 p) {
	p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
	return fract(sin(p) * 43758.5453);
}

// Returns vec2(f1, edge_dist = f2 - f1) for Voronoi basalt crust plates
vec2 voronoi_cracks(vec2 x) {
	vec2 n = floor(x);
	vec2 f = fract(x);
	float f1 = 8.0;
	float f2 = 8.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 o = hash22(n + g);
			o = 0.5 + 0.36 * sin(TIME * 0.25 + 6.2831 * o);
			vec2 r = g + o - f;
			float d = dot(r, r);
			if (d < f1) {
				f2 = f1;
				f1 = d;
			} else if (d < f2) {
				f2 = d;
			}
		}
	}
	return vec2(sqrt(f1), sqrt(f2) - sqrt(f1));
}

void fragment() {
	vec2 centered = UV * 2.0 - 1.0;
	float radial = length(centered);
	float rim_fade = 1.0 - smoothstep(0.62, 0.98, radial);

	vec2 flow_uv = centered * 3.4 + vec2(sin(TIME * 0.14) * 0.18, cos(TIME * 0.11) * 0.16);
	vec2 v1 = voronoi_cracks(flow_uv);
	vec2 v2 = voronoi_cracks(flow_uv * 2.1 + vec2(3.7, -2.1));

	// Primary wide fissures + secondary hairline cracks between cooled dark basalt crust plates
	float primary_crack = 1.0 - smoothstep(0.03, 0.16, v1.y);
	float fine_crack = (1.0 - smoothstep(0.02, 0.11, v2.y)) * 0.55;
	float magma_mask = clamp((primary_crack + fine_crack) * (0.45 + 0.55 * rim_fade), 0.0, 1.0);

	float pulse = 0.78 + 0.22 * sin(TIME * pulse_speed + v1.x * 4.5);
	vec3 basalt_crust = mix(vec3(0.055, 0.050, 0.058), vec3(0.12, 0.10, 0.10), clamp(v1.x * 0.9, 0.0, 1.0));
	vec3 magma_core = mix(vec3(0.86, 0.18, 0.02), vec3(1.00, 0.68, 0.14), clamp(primary_crack * 1.15, 0.0, 1.0));

	ALBEDO = mix(basalt_crust, magma_core, magma_mask * 0.85);
	ROUGHNESS = mix(0.88, 0.28, magma_mask);
	METALLIC = 0.04;
	EMISSION = magma_core * magma_mask * pulse * glow_intensity;
}
