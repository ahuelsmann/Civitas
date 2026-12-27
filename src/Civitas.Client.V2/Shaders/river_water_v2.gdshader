shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// B2 Civ VI Crystal Azure-Teal Alpine River
uniform vec3 shallow_color : source_color = vec3(0.353, 0.761, 0.839);   // #5ac2d6
uniform vec3 deep_color : source_color = vec3(0.153, 0.475, 0.612);      // #27799c
uniform vec3 sky_reflect_color : source_color = vec3(0.74, 0.89, 0.97);  // sunlit alpine sky
uniform vec3 foam_color : source_color = vec3(0.95, 0.98, 1.00);         // crisp white foam
uniform float flow_speed = 0.68;

// World XZ center of the whitewater riffle/cascade downstream of the plank ford
uniform vec2 riffle_center = vec2(9.4, 2.3);
uniform vec2 ford_center = vec2(6.2, -1.8);

varying vec3 v_world_pos;
varying float v_depth;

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
}

void fragment() {
	vec2 p = v_world_pos.xz;
	float t = TIME * flow_speed;

	// Flowing stylized water ripples moving downstream (+Z, +X diagonal)
	vec2 flow_uv = vec2(p.x * 0.65 - p.y * 0.35, p.y * 0.65 + p.x * 0.35);
	float n1 = noise(flow_uv * 1.65 - vec2(0.0, t * 2.1));
	float n2 = noise(flow_uv * 3.40 - vec2(t * 0.4, t * 3.1));
	float ripple = n1 * 0.62 + n2 * 0.38;

	// Gentle stylized normal perturbation for sunlit water sheen
	float w1 = sin(flow_uv.x * 3.2 + flow_uv.y * 2.4 - t * 3.6);
	float w2 = cos(flow_uv.x * 2.4 - flow_uv.y * 3.8 + t * 2.8);
	vec3 perturbed = normalize(vec3((w1 - w2) * 0.11, 1.0, (w1 + w2) * 0.11));
	NORMAL = normalize(mix(NORMAL, perturbed, 0.36));

	// Vibrant turquoise-azure shallows -> rich cerulean-teal center
	float depth_t = smoothstep(0.04, 0.52, v_depth);
	vec3 water_base = mix(shallow_color, deep_color, depth_t);

	// Subtle sunlit current streaks along center channel
	float streak = smoothstep(0.58, 0.82, ripple) * (1.0 - depth_t * 0.35);
	water_base = mix(water_base, shallow_color * 1.22, streak * 0.36);

	// Soft fresnel sky reflection
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2);
	vec3 water_col = mix(water_base, sky_reflect_color, clamp(fresnel * 0.38, 0.0, 0.38));

	// Crisp animated white stylized shoreline foam hugging both banks
	float bank_band = 1.0 - smoothstep(0.01, 0.22, v_depth);
	float shore_foam = smoothstep(0.24, 0.54, bank_band + (ripple - 0.45) * 0.48) * bank_band;

	// Whitewater foam around the wooden plank ford stepping stones
	float ford_dist = length(p - ford_center);
	float ford_foam = (1.0 - smoothstep(0.5, 2.2, ford_dist)) * smoothstep(0.46, 0.74, n2);

	// Bright whitewater cascade / rapids riffle downstream of the ford
	float riffle_dist = length((p - riffle_center) * vec2(0.85, 1.15));
	float riffle_band = 1.0 - smoothstep(0.45, 2.15, riffle_dist);
	float riffle_foam = riffle_band * smoothstep(0.24, 0.66, ripple * 0.85 + riffle_band * 0.45);

	float total_foam = clamp(shore_foam * 0.92 + ford_foam * 0.68 + riffle_foam * 0.95, 0.0, 1.0);
	water_col = mix(water_col, foam_color, total_foam);

	// Gentle sunlit water sparkles
	float sparkle = pow(smoothstep(0.76, 0.94, n2 * (0.5 + 0.5 * w1)), 3.0);
	water_col += vec3(0.45, 0.50, 0.52) * sparkle * 0.55;

	ALBEDO = water_col;
	ROUGHNESS = mix(0.10, 0.42, total_foam);
	METALLIC = 0.02;
	SPECULAR = 0.68;
	ALPHA = clamp(smoothstep(0.0, 0.14, v_depth) * 0.86 + total_foam * 0.45, 0.32, 0.96);
}
