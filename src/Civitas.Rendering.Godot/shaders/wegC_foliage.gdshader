shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

// Civitas #115 — Humankind 1/2 Painterly Gouache Woodland Foliage Shader
// - Rich vertex-color gradient from deep mossy-indigo under-canopy shadows to sunlit olive/emerald/gold/crimson tips
// - World-space painterly grove color variation & subtle gouache brush strokes
// - Soft sky-blue/indigo shadow bounce + warm sunlit rim translucency (NOT plastic toy balls!)

uniform sampler2D leaf_tex : source_color, filter_linear_mipmap;
uniform bool use_alpha_scissor = false;
uniform float alpha_cutoff : hint_range(0.1, 0.8) = 0.35;

uniform vec3 tint_deep : source_color = vec3(0.06, 0.17, 0.11);
uniform vec3 tint_mid  : source_color = vec3(0.18, 0.36, 0.14);
uniform vec3 tint_top  : source_color = vec3(0.44, 0.56, 0.20);
uniform vec3 rim_color : source_color = vec3(0.98, 0.90, 0.60);
uniform vec3 shadow_cool : source_color = vec3(0.28, 0.38, 0.58);

uniform float light_energy_scale = 0.46;
uniform float sss_strength = 0.22;
uniform float rim_strength = 0.18;
uniform float wind_strength = 0.048;
uniform float wind_speed = 1.10;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;

varying vec4 v_vcol;
varying vec3 v_world_pos;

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

void vertex() {
	v_vcol = COLOR;
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float phase = wp.x * 0.55 + wp.z * 0.48 + TIME * wind_speed;
	float sway = sin(phase) * 0.65 + cos(phase * 1.55 + wp.y) * 0.35;
	float outer_weight = smoothstep(0.18, 0.85, COLOR.b);
	VERTEX.x += sway * wind_strength * outer_weight;
	VERTEX.y += cos(phase * 1.2) * wind_strength * 0.30 * outer_weight;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 tex = texture(leaf_tex, UV);
	if (use_alpha_scissor && tex.a < alpha_cutoff) {
		discard;
	}

	float h_grad = clamp(v_vcol.r, 0.0, 1.0);
	float sun_bias = clamp(v_vcol.g, 0.0, 1.0);
	float canopy_ao = clamp(v_vcol.a, 0.18, 1.0);

	// Rich 3-tone painterly canopy gradient (deep mossy-indigo underside -> lush mid -> sunlit tips!)
	vec3 canopy_grad = mix(tint_deep, tint_mid, smoothstep(0.08, 0.54, h_grad));
	canopy_grad = mix(canopy_grad, tint_top, smoothstep(0.42, 0.90, h_grad * 0.55 + sun_bias * 0.52));

	// World-space painterly grove variation (some trees warmer ochre-olive, others cooler emerald-teal!)
	float grove_n = fbm_soft(v_world_pos.xz * 0.19 + vec2(1.7, -2.3));
	vec3 grove_shift = mix(vec3(0.86, 0.94, 1.06), vec3(1.14, 1.03, 0.86), smoothstep(0.24, 0.78, grove_n));
	// Gouache dapple brush texture across foliage lobes
	float leaf_dapple = 0.86 + 0.28 * vnoise(v_world_pos.xz * 2.8 + vec2(v_world_pos.y * 1.9, 0.0));
	float leaf_luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));

	vec3 base_col = canopy_grad * grove_shift * leaf_dapple * mix(0.86, 1.14, clamp(leaf_luma * 1.15, 0.0, 1.0));
	// Deepen interior under-canopy shadows for authentic layered woodland depth!
	base_col *= mix(0.48, 1.06, canopy_ao);

	// Synchronized drifting cloud shadow
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cuv = v_world_pos.xz * 0.048 + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
		cloud_shade = 1.0 - smoothstep(0.46, 0.78, fbm_soft(cuv)) * cloud_shadow_opacity;
	}

	ALBEDO = clamp(base_col * cloud_shade, vec3(0.015), vec3(0.95));
	ROUGHNESS = 0.90;
	SPECULAR = 0.07;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// Sculptural painterly light-to-shadow wrap (stronger chiaroscuro than flat toy balls!)
	float lit = smoothstep(-0.22, 0.52, ndl) * mix(0.26, 1.0, ATTENUATION);
	float sunlit_pop = smoothstep(0.48, 0.88, ndl) * ATTENUATION;

	float back_dot = clamp(dot(VIEW, -LIGHT), 0.0, 1.0);
	float sss = pow(back_dot, 2.6) * sss_strength * (0.35 + 0.65 * v_vcol.r);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	float rim = fresnel * smoothstep(0.0, 0.52, ndl) * rim_strength * v_vcol.b * ATTENUATION;

	// Cool mossy-indigo shadow troughs -> warm golden-hour sunlight!
	vec3 shade = mix(shadow_cool * 0.58, vec3(1.02, 0.96, 0.84), lit);
	shade += vec3(0.14, 0.10, 0.03) * sunlit_pop;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * light_energy_scale;
	DIFFUSE_LIGHT += (ALBEDO * vec3(1.06, 0.94, 0.54) * sss + rim_color * rim) * LIGHT_COLOR * light_energy_scale;
}
