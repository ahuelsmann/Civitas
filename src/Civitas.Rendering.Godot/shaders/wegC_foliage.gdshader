shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

// Civitas #115 Weg C — Matte-Velvet Stylized Foliage (Tiny Glade / Dorfromantik Cohesion)
// Pass 2: Rich saturated velvety canopies + soft sky-blue/lavender shadow bounce + warm sunlit cream rim!

uniform sampler2D leaf_tex : source_color, filter_linear_mipmap;
uniform bool use_alpha_scissor = true;
uniform float alpha_cutoff : hint_range(0.1, 0.8) = 0.38;

uniform vec3 tint_deep : source_color = vec3(0.16, 0.40, 0.22);
uniform vec3 tint_mid  : source_color = vec3(0.32, 0.60, 0.28);
uniform vec3 tint_top  : source_color = vec3(0.62, 0.78, 0.36);
uniform vec3 rim_color : source_color = vec3(1.00, 0.94, 0.68);
uniform vec3 shadow_cool : source_color = vec3(0.46, 0.56, 0.82);

uniform float light_energy_scale = 0.44;
uniform float sss_strength = 0.24;
uniform float rim_strength = 0.16;
uniform float wind_strength = 0.055;
uniform float wind_speed = 1.15;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.14;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.24;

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
	return 0.58 * vnoise(p) + 0.28 * vnoise(p * 2.05 + vec2(4.7, 1.9)) + 0.14 * vnoise(p * 4.10 - vec2(2.3, 6.4));
}

void vertex() {
	v_vcol = COLOR;
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float phase = wp.x * 0.55 + wp.z * 0.48 + TIME * wind_speed;
	float sway = sin(phase) * 0.65 + cos(phase * 1.55 + wp.y) * 0.35;
	float outer_weight = smoothstep(0.18, 0.80, COLOR.b);
	VERTEX.x += sway * wind_strength * outer_weight;
	VERTEX.y += cos(phase * 1.2) * wind_strength * 0.35 * outer_weight;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 tex = texture(leaf_tex, UV);
	if (use_alpha_scissor && tex.a < alpha_cutoff) {
		discard;
	}

	float h_grad = clamp(v_vcol.r, 0.0, 1.0);
	float sun_bias = clamp(v_vcol.g, 0.0, 1.0);

	vec3 canopy_grad = mix(tint_deep, tint_mid, smoothstep(0.05, 0.52, h_grad));
	canopy_grad = mix(canopy_grad, tint_top, smoothstep(0.38, 0.92, h_grad * 0.62 + sun_bias * 0.46));

	float leaf_luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
	vec3 base_col = canopy_grad * mix(0.84, 1.18, clamp(leaf_luma * 1.20, 0.0, 1.0));

	// Gentle painterly grove variation
	float grove_var = sin(v_world_pos.x * 0.25 + v_world_pos.z * 0.21) * 0.025;
	base_col.r += grove_var;
	base_col.g += grove_var * 0.45;

	// Subtle synchronized drifting cloud shadow
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cuv = v_world_pos.xz * 0.068 + vec2(TIME * cloud_drift_speed * 0.15, TIME * cloud_drift_speed * 0.09);
		cloud_shade = 1.0 - smoothstep(0.48, 0.78, fbm_soft(cuv)) * cloud_shadow_opacity;
	}

	ALBEDO = clamp(base_col * cloud_shade, vec3(0.02), vec3(0.95));
	ROUGHNESS = 0.88;
	SPECULAR = 0.08;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// Soft half-lambert velvet wrap -> sculptural cozy rounded canopy billows!
	float lit = smoothstep(-0.30, 0.48, ndl) * mix(0.32, 1.0, ATTENUATION);
	float sunlit_pop = smoothstep(0.44, 0.88, ndl) * ATTENUATION;

	float back_dot = clamp(dot(VIEW, -LIGHT), 0.0, 1.0);
	float sss = pow(back_dot, 2.4) * sss_strength * (0.40 + 0.60 * v_vcol.r);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	float rim = fresnel * smoothstep(0.0, 0.50, ndl) * rim_strength * v_vcol.b * ATTENUATION;

	// Soft sky-blue/lavender shadow bounce -> warm ivory sunlight!
	vec3 shade = mix(shadow_cool * 0.72, vec3(1.00, 0.96, 0.86), lit);
	shade += vec3(0.12, 0.09, 0.03) * sunlit_pop;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * light_energy_scale;
	DIFFUSE_LIGHT += (ALBEDO * vec3(1.08, 0.96, 0.58) * sss + rim_color * rim) * LIGHT_COLOR * light_energy_scale;
}
