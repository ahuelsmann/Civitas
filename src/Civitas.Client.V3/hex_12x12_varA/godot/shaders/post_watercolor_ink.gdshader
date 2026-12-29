shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_draw_never, depth_test_disabled;

// Civitas 3 — Style 3 ("Watercolor"): Illustrated Ink & Watercolor Cartography
// Signature Civitas 3 living hand-inked watercolor atlas:
//   1. Depth-aware watercolor pigment wash + delicate wet-edge pigment darkening
//   2. Crisp 1-pixel cartographic sepia ink contours (#3E2B1E) via 3x3 Sobel on linearized depth
//      + decoded view-space normals (cleanly suppressing noise on flat meadows & open ocean)
//   3. Multi-frequency procedural cold-press watercolor paper grain (5.5-7% in shaded midtones)
//   4. Luminous warm parchment-ivory harmony
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D depth_tex  : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D norm_tex   : hint_normal_roughness_texture, filter_nearest, repeat_disable;

uniform vec3 ink_color : source_color = vec3(0.243, 0.169, 0.118);   // #3E2B1E warm sepia ink
uniform vec3 paper_tint : source_color = vec3(0.99, 0.96, 0.89);     // luminous warm ivory parchment
uniform float depth_edge_min = 0.024;
uniform float depth_edge_max = 0.062;
uniform float normal_edge_min = 0.44;
uniform float normal_edge_max = 0.78;
uniform float ink_opacity = 0.82;
uniform float paper_grain_strength = 0.068;
uniform float wet_edge_strength = 0.22;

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

float cold_press_paper(vec2 px_pos) {
	// Multi-frequency cotton-rag cold-press watercolor paper tooth
	float n1 = vnoise(px_pos * 0.24);
	float n2 = vnoise(px_pos * 0.62 + vec2(19.3, 7.1));
	float n3 = vnoise(px_pos * 1.45 - vec2(5.7, 13.4));
	float fiber = vnoise(vec2(px_pos.x * 0.08, px_pos.y * 0.48)) * 0.5 +
	              vnoise(vec2(px_pos.x * 0.48, px_pos.y * 0.08)) * 0.5;
	return (n1 * 0.42 + n2 * 0.30 + n3 * 0.16 + fiber * 0.12) - 0.5;
}

float linearize_depth(vec2 uv, mat4 inv_proj) {
	float raw_d = texture(depth_tex, uv).r;
	vec4 vp = inv_proj * vec4(uv * 2.0 - 1.0, raw_d, 1.0);
	return -vp.z / max(vp.w, 0.00001);
}

vec3 decode_normal(vec2 uv) {
	vec3 enc = texture(norm_tex, uv).rgb;
	return normalize(enc * 2.0 - 1.0);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 px = 1.0 / VIEWPORT_SIZE;
	vec3 center_col = texture(screen_tex, uv).rgb;
	float d_c = linearize_depth(uv, INV_PROJECTION_MATRIX);
	float sky_mask = smoothstep(340.0, 560.0, d_c);

	// 1. Soft Depth-Aware Watercolor Pigment Wash (radius 2 px, respects object silhouettes)
	vec3 wash_sum = center_col * 1.6;
	float wash_w = 1.6;
	float l_min = luma(center_col);
	float l_max = l_min;

	for (int j = -2; j <= 2; j++) {
		for (int i = -2; i <= 2; i++) {
			if (i == 0 && j == 0) continue;
			if (abs(i) == 2 && abs(j) == 2) continue; // rounded 21-tap watercolor disc
			vec2 suv = uv + vec2(float(i), float(j)) * px;
			float sd = linearize_depth(suv, INV_PROJECTION_MATRIX);
			float rel_d = abs(sd - d_c) / max(d_c, 0.5);
			float w_depth = exp(-rel_d * 38.0);
			float w_spat = exp(-float(i * i + j * j) * 0.28);
			vec3 sc = texture(screen_tex, suv).rgb;
			float sl = luma(sc);
			l_min = min(l_min, sl);
			l_max = max(l_max, sl);
			float w = w_depth * w_spat;
			wash_sum += sc * w;
			wash_w += w;
		}
	}
	vec3 wash_col = wash_sum / max(wash_w, 0.0001);

	// Subtle watercolor wet-edge pigment pooling along tonal transitions
	float tone_grad = clamp((l_max - l_min) * 1.85, 0.0, 1.0);
	float pool = smoothstep(0.14, 0.52, tone_grad) * (1.0 - sky_mask);
	// Pigment darkens & slightly enriches chroma at drying wash rims
	float wl = luma(wash_col);
	vec3 richer = mix(vec3(wl), wash_col, 1.18);
	vec3 watercolor = mix(wash_col, richer * (1.0 - wet_edge_strength * 0.42), pool * 0.72);

	// Gently lift deepest shadows toward translucent watercolor washes (no heavy crushed blacks)
	watercolor = mix(watercolor, watercolor * 0.88 + paper_tint * 0.14, 0.24);
	// Slight warm ivory parchment harmony
	watercolor *= mix(vec3(1.0), paper_tint, 0.45);

	// 2. Crisp Cartographic Sepia Ink Contours (3x3 Sobel on Linearized Depth + View-Space Normals)
	float ink_edge = 0.0;
	if (sky_mask < 0.95) {
		float d_tl = linearize_depth(uv + vec2(-px.x, -px.y), INV_PROJECTION_MATRIX);
		float d_t  = linearize_depth(uv + vec2(  0.0, -px.y), INV_PROJECTION_MATRIX);
		float d_tr = linearize_depth(uv + vec2( px.x, -px.y), INV_PROJECTION_MATRIX);
		float d_l  = linearize_depth(uv + vec2(-px.x,   0.0), INV_PROJECTION_MATRIX);
		float d_r  = linearize_depth(uv + vec2( px.x,   0.0), INV_PROJECTION_MATRIX);
		float d_bl = linearize_depth(uv + vec2(-px.x,  px.y), INV_PROJECTION_MATRIX);
		float d_b  = linearize_depth(uv + vec2(  0.0,  px.y), INV_PROJECTION_MATRIX);
		float d_br = linearize_depth(uv + vec2( px.x,  px.y), INV_PROJECTION_MATRIX);

		float gx_d = -d_tl - 2.0 * d_l - d_bl + d_tr + 2.0 * d_r + d_br;
		float gy_d = -d_tl - 2.0 * d_t - d_tr + d_bl + 2.0 * d_b + d_br;
		float depth_grad = length(vec2(gx_d, gy_d)) / max(d_c * 4.0, 0.8);
		float depth_ink = smoothstep(depth_edge_min, depth_edge_max, depth_grad);

		vec3 n_tl = decode_normal(uv + vec2(-px.x, -px.y));
		vec3 n_t  = decode_normal(uv + vec2(  0.0, -px.y));
		vec3 n_tr = decode_normal(uv + vec2( px.x, -px.y));
		vec3 n_l  = decode_normal(uv + vec2(-px.x,   0.0));
		vec3 n_c  = decode_normal(uv);
		vec3 n_r  = decode_normal(uv + vec2( px.x,   0.0));
		vec3 n_bl = decode_normal(uv + vec2(-px.x,  px.y));
		vec3 n_b  = decode_normal(uv + vec2(  0.0,  px.y));
		vec3 n_br = decode_normal(uv + vec2( px.x,  px.y));

		vec3 gx_n = -n_tl - 2.0 * n_l - n_bl + n_tr + 2.0 * n_r + n_br;
		vec3 gy_n = -n_tl - 2.0 * n_t - n_tr + n_bl + 2.0 * n_b + n_br;
		float norm_grad = (length(gx_n) + length(gy_n)) * 0.22;

		// Suppress normal-map micro-static on distant flat meadows & open ocean ripples!
		float near_norm_fade = 1.0 - smoothstep(42.0, 115.0, d_c);
		// Grazing-angle attenuation so flat horizontal water waves don't turn into ink static
		float rough_val = texture(norm_tex, uv).a;
		float water_suppress = smoothstep(0.14, 0.30, rough_val); // glossy water (roughness ~0.12) suppressed
		float norm_ink = smoothstep(normal_edge_min, normal_edge_max, norm_grad) * near_norm_fade * water_suppress * 0.72;

		// Distance fade so distant ocean horizon dissolves gracefully into warm parchment mist
		float dist_fade = 1.0 - smoothstep(165.0, 340.0, d_c);
		ink_edge = clamp(max(depth_ink, norm_ink), 0.0, 1.0) * dist_fade * (1.0 - sky_mask);

		// Organic nib variation so ink feels hand-drawn with a fountain pen rather than sterile CAD
		float nib_var = 0.82 + 0.32 * vnoise(uv * VIEWPORT_SIZE * 0.16);
		ink_edge = clamp(ink_edge * nib_var, 0.0, 1.0);
	}

	// 3. Cold-Press Watercolor Paper Grain (weighted into shaded midtones; keeps snow & sunlit highlights luminous!)
	float paper = cold_press_paper(uv * VIEWPORT_SIZE);
	float col_luma = luma(watercolor);
	float paper_weight = smoothstep(0.06, 0.28, col_luma) * (1.0 - smoothstep(0.76, 0.96, col_luma) * 0.65);
	watercolor *= (1.0 + paper * paper_grain_strength * 2.0 * mix(0.45, 1.0, paper_weight));

	// Composite crisp sepia ink contours over watercolor wash
	vec3 final_col = mix(watercolor, ink_color, ink_edge * ink_opacity);

	ALBEDO = clamp(final_col, vec3(0.0), vec3(1.0));
}
