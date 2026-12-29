shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_draw_never, depth_test_disabled;

// Civitas 3 — Style 2 ("Painterly"): Hand-Painted Oil-Brush Stylized (Arcane / Civ VI / Dorfromantik)
// Genuine 4-Quadrant Generalized Kuwahara Oil-Paint Brushwork Filter with:
//   - Smooth Boltzmann-weighted variance selection across 4 overlapping quadrants (zero muddy blur!)
//   - Subtle directional canvas/impasto brushstroke texture
//   - Sky depth attenuation so horizon mist & sky stay silky smooth
//   - Warm-lit painterly shadow/highlight color richness
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D depth_tex  : hint_depth_texture, filter_nearest, repeat_disable;

uniform int kuwahara_radius = 4;
uniform float kuwahara_blend : hint_range(0.0, 1.0) = 0.88;
uniform float sharpness_boost : hint_range(0.0, 1.0) = 0.14;
uniform float canvas_strength : hint_range(0.0, 0.15) = 0.048;
uniform float warmth_boost : hint_range(0.0, 0.35) = 0.13;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.23);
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

float linearize_depth(vec2 uv, mat4 inv_proj) {
	float raw_d = texture(depth_tex, uv).r;
	vec4 view_pos = inv_proj * vec4(uv * 2.0 - 1.0, raw_d, 1.0);
	return -view_pos.z / max(view_pos.w, 0.00001);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 px = 1.0 / VIEWPORT_SIZE;
	vec3 orig = texture(screen_tex, uv).rgb;

	// Reversed-Z safe sky detection via linearized view-space depth
	float lin_d = linearize_depth(uv, INV_PROJECTION_MATRIX);
	float sky_mask = smoothstep(320.0, 560.0, lin_d);
	if (sky_mask > 0.995) {
		ALBEDO = orig;
	} else {
		int r = clamp(kuwahara_radius, 1, 4);
		float n_samples = float((r + 1) * (r + 1));

		vec3 m[4];
		vec3 s[4];
		for (int k = 0; k < 4; k++) {
			m[k] = vec3(0.0);
			s[k] = vec3(0.0);
		}

		// Quadrant 0: [-r..0, -r..0]
		for (int j = -r; j <= 0; j++) {
			for (int i = -r; i <= 0; i++) {
				vec3 c = texture(screen_tex, uv + vec2(float(i), float(j)) * px).rgb;
				m[0] += c;
				s[0] += c * c;
			}
		}
		// Quadrant 1: [0..r, -r..0]
		for (int j = -r; j <= 0; j++) {
			for (int i = 0; i <= r; i++) {
				vec3 c = texture(screen_tex, uv + vec2(float(i), float(j)) * px).rgb;
				m[1] += c;
				s[1] += c * c;
			}
		}
		// Quadrant 2: [0..r, 0..r]
		for (int j = 0; j <= r; j++) {
			for (int i = 0; i <= r; i++) {
				vec3 c = texture(screen_tex, uv + vec2(float(i), float(j)) * px).rgb;
				m[2] += c;
				s[2] += c * c;
			}
		}
		// Quadrant 3: [-r..0, 0..r]
		for (int j = 0; j <= r; j++) {
			for (int i = -r; i <= 0; i++) {
				vec3 c = texture(screen_tex, uv + vec2(float(i), float(j)) * px).rgb;
				m[3] += c;
				s[3] += c * c;
			}
		}

		// Smooth Generalized Kuwahara weighting (crisp oil-paint facets without harsh pixel popping)
		float q_sharp = 14.0;
		vec3 weighted_col = vec3(0.0);
		float weight_sum = 0.0;
		float min_var = 1000.0;
		vec3 best_mean = orig;

		for (int k = 0; k < 4; k++) {
			vec3 mean_c = m[k] / n_samples;
			vec3 var_c = abs(s[k] / n_samples - mean_c * mean_c);
			float sigma2 = var_c.r + var_c.g + var_c.b;
			if (sigma2 < min_var) {
				min_var = sigma2;
				best_mean = mean_c;
			}
			float w = 1.0 / (1.0 + pow(sigma2 * 45.0, q_sharp * 0.25));
			weighted_col += mean_c * w;
			weight_sum += w;
		}

		vec3 kuwahara_col = mix(weighted_col / max(weight_sum, 0.0001), best_mean, 0.55);

		// Subtle unsharp detail accent so micro-details (mushrooms, stepping stones, bunnies) remain readable
		vec3 blur_cross = 0.25 * (
			texture(screen_tex, uv + vec2(px.x, 0.0)).rgb +
			texture(screen_tex, uv - vec2(px.x, 0.0)).rgb +
			texture(screen_tex, uv + vec2(0.0, px.y)).rgb +
			texture(screen_tex, uv - vec2(0.0, px.y)).rgb
		);
		vec3 detail_edge = clamp(orig - blur_cross, vec3(-0.18), vec3(0.18));
		vec3 painted = mix(orig, kuwahara_col, kuwahara_blend * (1.0 - sky_mask));
		painted += detail_edge * sharpness_boost * (1.0 - sky_mask);

		// Directional oil-paint bristle / canvas weave texture (subtle, weighted to midtones)
		vec2 screen_px = uv * VIEWPORT_SIZE;
		float bristle = vnoise(vec2(screen_px.x * 0.14 + screen_px.y * 0.06, screen_px.y * 0.36 - screen_px.x * 0.08));
		float weave = sin(screen_px.x * 0.85) * sin(screen_px.y * 0.85) * 0.25 + 0.5;
		float canvas = ((bristle * 0.72 + weave * 0.28) - 0.5) * 2.0;
		float l = luma(painted);
		float midtone_mask = smoothstep(0.05, 0.30, l) * (1.0 - smoothstep(0.75, 0.98, l));
		painted *= (1.0 + canvas * canvas_strength * midtone_mask * (1.0 - sky_mask * 0.7));

		// Subtle warm sunlit highlights & rich cool cerulean shadows (Arcane / Oil Painting harmony)
		vec3 warm_hi = vec3(1.0 + warmth_boost * 0.55, 1.0 + warmth_boost * 0.22, 1.0 - warmth_boost * 0.30);
		vec3 cool_sh = vec3(1.0 - warmth_boost * 0.32, 1.0 + warmth_boost * 0.08, 1.0 + warmth_boost * 0.42);
		painted *= mix(cool_sh, warm_hi, smoothstep(0.15, 0.78, l));

		ALBEDO = clamp(painted, vec3(0.0), vec3(1.0));
	}
}
