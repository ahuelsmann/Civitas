shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

// Civitas #115 + #124 + #120 — Painterly Gouache Woodland Foliage Shader
// - Coherent travelling 2D Global Wind Wave Field (#124-3)
// - Coherent drifting cloud shadows with Soft Focus & Settlement Clear-Mask (#124-1)
// - Subtle, strictly clamped non-blinding Subsurface Scattering (#124-4)
// - Distance-only Painterly Aerial Perspective, zero foreground milkiness (#124-6)
// - 4-Season winter frost dusting on upper canopy lobes (#120)

uniform sampler2D leaf_tex : source_color, filter_linear_mipmap;
uniform bool use_alpha_scissor = false;
uniform float alpha_cutoff : hint_range(0.1, 0.8) = 0.35;

uniform vec3 tint_deep : source_color = vec3(0.06, 0.17, 0.11);
uniform vec3 tint_mid  : source_color = vec3(0.18, 0.36, 0.14);
uniform vec3 tint_top  : source_color = vec3(0.44, 0.56, 0.20);
uniform vec3 rim_color : source_color = vec3(0.98, 0.90, 0.60);
uniform vec3 shadow_cool : source_color = vec3(0.28, 0.38, 0.58);

uniform float light_energy_scale = 0.46;
uniform float sss_strength = 0.24;
uniform float rim_strength = 0.16;
uniform float wind_strength = 0.056;
uniform float wind_speed = 1.10;
uniform float weather_wind_boost : hint_range(0.5, 3.0) = 1.0;

uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;
uniform vec2 cloud_shadow_offset = vec2(0.0, 0.0);
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4];

uniform vec3 aerial_color : source_color = vec3(0.46, 0.62, 0.82);
uniform float aerial_strength : hint_range(0.0, 0.65) = 0.32;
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
	// Normal-Transferred "Fluffy Ghibli" Canopy-Dome Normals (75% smooth dome / 25% mesh normal)
	// Eliminates harsh polygonal leaf facets so every tree crown reads like a plush hand-painted brushstroke cloud!
	float r_xz = length(VERTEX.xz);
	vec3 dome_n = normalize(vec3(VERTEX.x, (COLOR.r - 0.32) * max(r_xz * 1.45, 0.85) + 0.28, VERTEX.z));
	v_dome_up = clamp(dome_n.y * 0.5 + 0.5, 0.0, 1.0);
	NORMAL = normalize(mix(NORMAL, dome_n, 0.75));

	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Coherent travelling 2D Global Wind Wave Field (#124-3)
	float gust_wave = sin(wp.x * 0.14 + wp.z * 0.09 - TIME * 1.65);
	float gust_env = 0.55 + 0.45 * gust_wave;
	float phase = wp.x * 0.45 + wp.z * 0.38 - TIME * (wind_speed * 1.25);
	float sway = sin(phase) * 0.60 + cos(phase * 1.55 + wp.y) * 0.40;
	float outer_weight = smoothstep(0.16, 0.85, COLOR.b);
	float amp = wind_strength * weather_wind_boost * gust_env;
	VERTEX.x += (sway * 0.65 + gust_wave * 0.55) * amp * outer_weight;
	VERTEX.z += (gust_wave * 0.38 + cos(phase * 0.9) * 0.30) * amp * outer_weight;
	VERTEX.y += cos(phase * 1.2) * amp * 0.28 * outer_weight;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 tex = texture(leaf_tex, UV);
	if (use_alpha_scissor && tex.a < alpha_cutoff) {
		discard;
	}

	float h_grad = clamp(mix(v_vcol.r, v_dome_up, 0.42), 0.0, 1.0);
	float sun_bias = clamp(v_vcol.g, 0.0, 1.0);
	float canopy_ao = clamp(v_vcol.a, 0.18, 1.0);
	// Stronger vertical base-to-crown AO & mossy-indigo under-bough shadow for stacked Ghibli panorama depth
	float under_bough_ao = mix(0.62, 1.06, smoothstep(0.08, 0.78, h_grad));

	vec3 deep_bough = mix(tint_deep, tint_deep * vec3(0.76, 0.84, 1.18), 0.34);
	vec3 canopy_grad = mix(deep_bough, tint_mid, smoothstep(0.10, 0.56, h_grad));
	canopy_grad = mix(canopy_grad, tint_top, smoothstep(0.44, 0.90, h_grad * 0.62 + sun_bias * 0.44));

	float grove_n = fbm_soft(v_world_pos.xz * 0.19 + vec2(1.7, -2.3));
	vec3 grove_shift = mix(vec3(0.82, 0.92, 1.10), vec3(1.18, 1.04, 0.84), smoothstep(0.22, 0.78, grove_n));
	float leaf_dapple = 0.84 + 0.30 * vnoise(v_world_pos.xz * 2.8 + vec2(v_world_pos.y * 1.9, 0.0));
	float paper_tooth = 0.92 + 0.16 * vnoise(v_world_pos.xz * 6.4 + vec2(v_world_pos.y * 4.2, 0.0));
	float leaf_luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));

	// Subtle wet-on-wet watercolor pigment pooling along canopy value transitions
	float edge_pool = 1.0 - 0.12 * smoothstep(0.32, 0.62, 1.0 - abs(h_grad - 0.48) * 2.0);
	vec3 base_col = canopy_grad * grove_shift * leaf_dapple * paper_tooth * edge_pool * mix(0.85, 1.15, clamp(leaf_luma * 1.15, 0.0, 1.0));
	base_col *= mix(0.46, 1.08, canopy_ao) * under_bough_ao;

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
	float aerial_t = smoothstep(85.0, 290.0, cam_dist) * aerial_strength;
	col = mix(col, aerial_color, aerial_t);

	ALBEDO = clamp(col, vec3(0.015), vec3(0.95));
	ROUGHNESS = 0.90;
	SPECULAR = 0.07;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = smoothstep(-0.22, 0.52, ndl) * mix(0.26, 1.0, ATTENUATION);
	float sunlit_pop = smoothstep(0.48, 0.88, ndl) * ATTENUATION;

	// Subtle, strictly clamped non-blinding Subsurface Scattering (#124-4: max 0.28!)
	float back_dot = clamp(dot(VIEW, -LIGHT), 0.0, 1.0);
	float wrap_trans = clamp((0.35 + 0.65 * ndl) * 0.14, 0.0, 0.14) * ATTENUATION;
	float sss = clamp(pow(back_dot, 2.4) * sss_strength * (0.35 + 0.65 * v_vcol.r) + wrap_trans, 0.0, 0.28);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.6);
	float rim = clamp(fresnel * smoothstep(-0.08, 0.50, ndl) * (rim_strength * 1.28) * (0.35 + 0.65 * v_vcol.b) * ATTENUATION, 0.0, 0.24);

	// Rich warm-sunlit vs cool-cerulean/lavender painterly shadow color separation
	vec3 cool_shadow = mix(shadow_cool * 0.62, vec3(0.34, 0.46, 0.78), 0.35);
	vec3 shade = mix(cool_shadow, vec3(1.05, 0.97, 0.83), lit);
	shade += vec3(0.14, 0.10, 0.03) * sunlit_pop;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * light_energy_scale;
	DIFFUSE_LIGHT += (ALBEDO * vec3(1.04, 0.92, 0.56) * sss + rim_color * rim) * LIGHT_COLOR * light_energy_scale;
}
