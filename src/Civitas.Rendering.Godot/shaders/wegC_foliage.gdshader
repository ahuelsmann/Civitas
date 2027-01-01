shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

// Civitas #115 + #124 + #120 — Humankind 2 Botanical Painterly Leaf-Cluster Foliage Shader
// - Crisp alpha-scissored botanical watercolor leaf tufts (ALPHA_SCISSOR_THRESHOLD = 0.42)
// - Baked spherical dome-normals for seamless sculptural woodland crowns (zero card seams!)
// - Coherent travelling 2D Global Wind Wave Field (#124-3)
// - Coherent drifting cloud shadows with Soft Focus & Settlement Clear-Mask (#124-1)
// - Subtle, strictly clamped non-blinding golden-rim Subsurface Scattering (#124-4)
// - Distance-only Painterly Aerial Perspective, zero foreground milkiness (#124-6)
// - 4-Season winter frost dusting on upper canopy lobes (#120)

uniform sampler2D leaf_tex : source_color, filter_linear_mipmap;
uniform bool use_alpha_scissor = true;
uniform float alpha_cutoff : hint_range(0.1, 0.8) = 0.42;

uniform vec3 tint_deep : source_color = vec3(0.118, 0.200, 0.125); // #1E3320 deep mossy emerald
uniform vec3 tint_mid  : source_color = vec3(0.263, 0.400, 0.192); // #436631 rich sunlit olive
uniform vec3 tint_top  : source_color = vec3(0.490, 0.580, 0.282); // #7D9448 warm sage-gold tips
uniform vec3 rim_color : source_color = vec3(0.96, 0.88, 0.60);
uniform vec3 shadow_cool : source_color = vec3(0.30, 0.39, 0.54);

uniform float light_energy_scale = 0.52;
uniform float sss_strength = 0.24;
uniform float rim_strength = 0.16;
uniform float wind_strength = 0.052;
uniform float wind_speed = 1.10;
uniform float weather_wind_boost : hint_range(0.5, 3.0) = 1.0;

uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;
uniform vec2 cloud_shadow_offset = vec2(0.0, 0.0);
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4];

uniform vec3 aerial_color : source_color = vec3(0.46, 0.62, 0.82);
uniform float aerial_strength : hint_range(0.0, 0.65) = 0.30;
uniform float season_frost_mix : hint_range(0.0, 1.0) = 0.0;

varying vec4 v_vcol;
varying vec3 v_world_pos;
varying float v_dome_up;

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

float fbm_soft(vec2 p) {
	return 0.54 * vnoise(p) + 0.30 * vnoise(p * 2.07 + vec2(4.7, 1.9)) + 0.16 * vnoise(p * 4.18 - vec2(2.3, 6.4));
}

float eval_clear_mask(vec2 wp_xz) {
	float m = smoothstep(clear_radius * 0.55, clear_radius * 1.45, length(wp_xz - clear_focus_xz));
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 4.0);
			float sm = smoothstep(r * 0.55, r * 1.45, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, sm);
		}
	}
	return m;
}

void vertex() {
	v_vcol = COLOR;
	// Preserve baked spherical dome-normals from sculpt_humankind2_trees.py with a gentle 14% stabilization blend
	float r_xz = length(VERTEX.xz);
	vec3 dome_n = normalize(vec3(VERTEX.x, (COLOR.r - 0.30) * max(r_xz * 1.35, 0.85) + 0.28, VERTEX.z));
	NORMAL = normalize(mix(NORMAL, dome_n, 0.14));
	v_dome_up = clamp(NORMAL.y * 0.5 + 0.5, 0.0, 1.0);

	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Coherent travelling 2D Global Wind Wave Field (#124-3) + subtle leaf-tuft flutter
	float gust_wave = sin(wp.x * 0.14 + wp.z * 0.09 - TIME * 1.65);
	float gust_env = 0.55 + 0.45 * gust_wave;
	float phase = wp.x * 0.45 + wp.z * 0.38 - TIME * (wind_speed * 1.25);
	float sway = sin(phase) * 0.58 + cos(phase * 1.6 + wp.y * 1.2) * 0.42;
	float flutter = sin(TIME * 3.2 + wp.x * 2.4 + wp.z * 2.1 + UV.x * 3.1) * 0.14;
	float outer_weight = smoothstep(0.14, 0.85, COLOR.b);
	float amp = wind_strength * weather_wind_boost * gust_env;
	VERTEX.x += (sway * 0.62 + gust_wave * 0.50 + flutter) * amp * outer_weight;
	VERTEX.z += (gust_wave * 0.35 + cos(phase * 0.9) * 0.28) * amp * outer_weight;
	VERTEX.y += cos(phase * 1.2) * amp * 0.24 * outer_weight;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 tex = texture(leaf_tex, UV);
	if (use_alpha_scissor) {
		ALPHA = tex.a;
		ALPHA_SCISSOR_THRESHOLD = alpha_cutoff;
	}

	float h_grad = clamp(mix(v_vcol.r, v_dome_up, 0.24), 0.0, 1.0);
	float sun_bias = clamp(v_vcol.g, 0.0, 1.0);
	float canopy_ao = clamp(v_vcol.a, 0.32, 1.0);
	// Grounded Humankind 2 mossy interior depth -> luminous sunlit outer crown tips
	float under_bough_ao = mix(0.66, 1.06, smoothstep(0.05, 0.72, h_grad));

	vec3 deep_bough = mix(tint_deep, tint_deep * vec3(0.76, 0.88, 1.14), 0.30);
	vec3 canopy_grad = mix(deep_bough, tint_mid * 1.08, smoothstep(0.10, 0.54, h_grad));
	canopy_grad = mix(canopy_grad, tint_top * 1.12, smoothstep(0.40, 0.88, h_grad * 0.58 + sun_bias * 0.48));

	// Bolder per-grove hand-painted watercolor hue variation (cool emerald-teal <-> warm sunlit gold-olive)
	float grove_n = fbm_soft(v_world_pos.xz * 0.14 + vec2(1.7, -2.3));
	vec3 grove_shift = mix(vec3(0.82, 0.96, 1.12), vec3(1.18, 1.06, 0.82), smoothstep(0.18, 0.82, grove_n));
	float leaf_dapple = 0.89 + 0.22 * vnoise(v_world_pos.xz * 2.5 + vec2(v_world_pos.y * 1.8, 0.0));

	// Crisp hand-painted leaf-cluster tonal relief + sunlit watercolor rim highlight
	float leaf_luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
	float tuft_relief = mix(0.64, 1.28, smoothstep(0.32, 0.94, leaf_luma));

	// Cozy Storybook Watercolor Ink Contour (delicate warm-indigo pigment rim around canopy lobes!)
	float fresnel_edge = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.2);
	float ink_rim = smoothstep(0.42, 0.86, fresnel_edge);
	// Soft cold-press watercolor paper tooth inside shaded canopy undersides
	float paper_tex = 0.92 + 0.16 * vnoise(v_world_pos.xz * 4.2 + vec2(v_world_pos.y * 3.1, -1.4));

	vec3 base_col = canopy_grad * grove_shift * leaf_dapple * tuft_relief * paper_tex;
	base_col *= mix(0.54, 1.12, canopy_ao) * under_bough_ao;
	// Apply subtle painterly ink/pigment contour along outer canopy silhouettes (storybook diorama pop!)
	vec3 ink_tint = mix(tint_deep * vec3(0.36, 0.44, 0.62), vec3(0.06, 0.12, 0.18), 0.45);
	base_col = mix(base_col, ink_tint, ink_rim * 0.42);

	// Winter snow dusting on upper sunlit canopy lobes (#120)
	if (season_frost_mix > 0.01) {
		float crown_frost = smoothstep(0.46, 0.86, h_grad * 0.72 + sun_bias * 0.38) * season_frost_mix * 0.68;
		base_col = mix(base_col, vec3(0.84, 0.89, 0.96), crown_frost);
	}

	// Synchronized drifting cloud shadow with Soft Focus & Settlement Clear-Mask (#124-1)
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		float clear_mask = eval_clear_mask(v_world_pos.xz);
		vec2 cuv = v_world_pos.xz * 0.045 + cloud_shadow_offset + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
		cloud_shade = 1.0 - smoothstep(0.45, 0.78, fbm_soft(cuv)) * cloud_shadow_opacity * clear_mask;
	}

	vec3 col = base_col * cloud_shade;

	// Distance-only Painterly Aerial Perspective (#124-6)
	float cam_dist = length(CAMERA_POSITION_WORLD - v_world_pos);
	float aerial_t = smoothstep(260.0, 720.0, cam_dist) * aerial_strength * 0.55;
	col = mix(col, aerial_color, aerial_t);

	ALBEDO = clamp(col, vec3(0.015), vec3(0.95));
	ROUGHNESS = 0.88;
	SPECULAR = 0.06;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// Soft botanical painterly lighting wrap with grounded shadowed undersides
	float lit = smoothstep(-0.28, 0.50, ndl) * mix(0.32, 1.0, ATTENUATION);
	float sunlit_pop = smoothstep(0.45, 0.88, ndl) * ATTENUATION;

	// Subtle, strictly clamped non-blinding Subsurface Scattering (#124-4: max 0.26!)
	float back_dot = clamp(dot(VIEW, -LIGHT), 0.0, 1.0);
	float wrap_trans = clamp((0.35 + 0.65 * ndl) * 0.13, 0.0, 0.13) * ATTENUATION;
	float sss = clamp(pow(back_dot, 2.4) * sss_strength * (0.36 + 0.64 * v_vcol.r) + wrap_trans, 0.0, 0.26);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.8);
	float rim = clamp(fresnel * smoothstep(-0.04, 0.52, ndl) * (rim_strength * 1.18) * (0.35 + 0.65 * v_vcol.b) * ATTENUATION, 0.0, 0.22);

	vec3 cool_shadow = mix(shadow_cool * 0.72, vec3(0.40, 0.52, 0.74), 0.28);
	vec3 shade = mix(cool_shadow, vec3(1.04, 0.98, 0.88), lit);
	shade += vec3(0.12, 0.10, 0.03) * sunlit_pop;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * light_energy_scale;
	DIFFUSE_LIGHT += (ALBEDO * vec3(1.04, 0.92, 0.56) * sss + rim_color * rim) * LIGHT_COLOR * light_energy_scale;
}
