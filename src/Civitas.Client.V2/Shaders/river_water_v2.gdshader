shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// B2 Civ VI Crystal Azure-Teal Ocean & Alpine River
uniform vec3 shallow_color : source_color = vec3(0.28, 0.75, 0.84);      // vibrant coastal turquoise
uniform vec3 deep_color : source_color = vec3(0.11, 0.39, 0.58);         // rich sunlit cerulean ocean
uniform vec3 sky_reflect_color : source_color = vec3(0.74, 0.89, 0.97);  // sunlit alpine sky
uniform vec3 foam_color : source_color = vec3(0.96, 0.99, 1.00);         // crisp white shoreline foam
uniform float flow_speed = 0.52;
uniform float biolum_glow = 0.0;

uniform vec2 riffle_center = vec2(9999.0, 9999.0);
uniform vec2 ford_center = vec2(9999.0, 9999.0);

uniform sampler2D fog_map : filter_linear, repeat_disable;
uniform bool use_fog_of_war = false;
uniform bool use_edge_fade = false;
uniform vec3 horizon_fade_color : source_color = vec3(0.796, 0.878, 0.941);
uniform float world_min_x = -98.0;
uniform float world_max_x = 98.0;
uniform float world_min_z = -44.0;
uniform float world_max_z = 44.0;

varying vec3 v_world_pos;
varying float v_depth;
varying vec2 v_fog_uv;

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
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_depth = COLOR.r;
	float u = clamp((v_world_pos.x - world_min_x) / (world_max_x - world_min_x), 0.0, 1.0);
	float v = clamp((v_world_pos.z - world_min_z) / (world_max_z - world_min_z), 0.0, 1.0);
	v_fog_uv = vec2(u, v);
}

void fragment() {
	vec2 p = v_world_pos.xz;
	float t = TIME * flow_speed;

	vec2 flow_uv = vec2(p.x * 0.48 - p.y * 0.26, p.y * 0.48 + p.x * 0.26);
	float n1 = noise(flow_uv * 1.45 - vec2(0.0, t * 1.65));
	float n2 = noise(flow_uv * 3.10 - vec2(t * 0.35, t * 2.45));
	float ripple = n1 * 0.62 + n2 * 0.38;

	// Gentle stylized ocean swells & sunlit shimmer
	float w1 = sin(flow_uv.x * 2.6 + flow_uv.y * 2.0 - t * 3.0);
	float w2 = cos(flow_uv.x * 2.0 - flow_uv.y * 3.1 + t * 2.4);
	vec3 perturbed = normalize(vec3((w1 - w2) * 0.09, 1.0, (w1 + w2) * 0.09));
	NORMAL = normalize(mix(NORMAL, perturbed, 0.34));

	// Vibrant turquoise-azure shallows -> rich cerulean-teal ocean
	float depth_t = smoothstep(0.04, 0.58, v_depth);
	vec3 water_base = mix(shallow_color, deep_color, depth_t);

	// Subtle sunlit wave streaks
	float streak = smoothstep(0.58, 0.84, ripple) * (1.0 - depth_t * 0.35);
	water_base = mix(water_base, shallow_color * 1.22, streak * 0.32);

	// Soft fresnel sky reflection
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2);
	vec3 water_col = mix(water_base, sky_reflect_color, clamp(fresnel * 0.38, 0.0, 0.38));

	// Crisp animated white stylized shoreline foam hugging continents, islands & riverbanks
	float wave_pulse = sin(t * 2.8 - v_depth * 24.0) * 0.5 + 0.5;
	float bank_band = 1.0 - smoothstep(0.01, 0.24, v_depth);
	float shore_foam = smoothstep(0.22, 0.52, bank_band + (ripple - 0.42) * 0.45 + wave_pulse * 0.14) * bank_band;

	// Optional ford & riffle foam (used in Nordic Valley demo)
	float ford_dist = length(p - ford_center);
	float ford_foam = (1.0 - smoothstep(0.5, 2.2, ford_dist)) * smoothstep(0.46, 0.74, n2);

	float riffle_dist = length((p - riffle_center) * vec2(0.85, 1.15));
	float riffle_band = 1.0 - smoothstep(0.45, 2.15, riffle_dist);
	float riffle_foam = riffle_band * smoothstep(0.24, 0.66, ripple * 0.85 + riffle_band * 0.45);

	float total_foam = clamp(shore_foam * 0.95 + ford_foam * 0.68 + riffle_foam * 0.95, 0.0, 1.0);
	water_col = mix(water_col, foam_color, total_foam);

	// Gentle sunlit water sparkles
	float sparkle = pow(smoothstep(0.76, 0.94, n2 * (0.5 + 0.5 * w1)), 3.0);
	water_col += vec3(0.42, 0.48, 0.52) * sparkle * 0.48;

	if (use_fog_of_war) {
		float vis = texture(fog_map, v_fog_uv).r;
		float explored_mask = smoothstep(0.12, 0.45, vis);
		float visible_mask = smoothstep(0.48, 0.82, vis);

		vec3 explored_col = mix(water_col * vec3(0.82, 0.86, 0.90), vec3(0.76, 0.84, 0.90), 0.10);
		float cloud_n = noise(p * 0.065 + vec2(t * 0.05, -t * 0.03));
		vec3 mist_haze = mix(vec3(0.72, 0.84, 0.92), vec3(0.86, 0.91, 0.95), cloud_n);
		vec3 unexplored_col = mix(water_col * 0.82, mist_haze, 0.20 + cloud_n * 0.06);

		vec3 fogged = mix(unexplored_col, explored_col, explored_mask);
		water_col = mix(fogged, water_col, visible_mask);
	}

	float alpha = clamp(smoothstep(0.0, 0.12, v_depth) * 0.88 + total_foam * 0.48, 0.34, 0.96);
	vec3 emis = mix(shallow_color, foam_color, total_foam * 0.65) * biolum_glow * (0.45 + total_foam * 0.75);
	if (use_edge_fade) {
		float ex = min(v_fog_uv.x, 1.0 - v_fog_uv.x);
		float ez = min(v_fog_uv.y, 1.0 - v_fog_uv.y);
		float edge_t = 1.0 - smoothstep(0.01, 0.09, min(ex, ez));
		water_col = mix(water_col, horizon_fade_color, edge_t * 0.88);
		emis *= (1.0 - edge_t * 0.75);
		alpha *= (1.0 - edge_t * 0.85);
	}

	ALBEDO = water_col;
	EMISSION = emis;
	ROUGHNESS = mix(0.10, 0.42, total_foam);
	METALLIC = 0.02;
	SPECULAR = 0.66;
	ALPHA = alpha;
}
