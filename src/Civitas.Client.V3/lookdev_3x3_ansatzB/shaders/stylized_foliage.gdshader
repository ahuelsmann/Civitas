shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

// Ghibli / Breath of the Wild Stylized Foliage Shader — Pass 2 (Rich Saturation & Sculpted Volume!)
uniform sampler2D leaf_tex : source_color, filter_linear_mipmap;
uniform bool use_alpha_scissor = true;
uniform float alpha_cutoff : hint_range(0.1, 0.8) = 0.42;

uniform vec3 tint_deep : source_color = vec3(0.08, 0.30, 0.26);
uniform vec3 tint_mid  : source_color = vec3(0.20, 0.56, 0.22);
uniform vec3 tint_top  : source_color = vec3(0.62, 0.80, 0.22);
uniform vec3 rim_color : source_color = vec3(1.00, 0.90, 0.46);
uniform vec3 shadow_cool : source_color = vec3(0.16, 0.34, 0.52);

uniform float wind_strength = 0.065;
uniform float wind_speed = 1.35;

varying vec4 v_vcol;
varying vec3 v_world_pos;

void vertex() {
	v_vcol = COLOR;
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float phase = wp.x * 0.65 + wp.z * 0.55 + TIME * wind_speed;
	float sway = sin(phase) * 0.65 + cos(phase * 1.7 + wp.y) * 0.35;
	float outer_weight = smoothstep(0.2, 0.8, COLOR.b);
	VERTEX.x += sway * wind_strength * outer_weight;
	VERTEX.y += cos(phase * 1.3) * wind_strength * 0.45 * outer_weight;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 tex = texture(leaf_tex, UV);
	if (use_alpha_scissor) {
		if (tex.a < alpha_cutoff) {
			discard;
		}
	}

	float h_grad = clamp(v_vcol.r, 0.0, 1.0);
	float sun_bias = clamp(v_vcol.g, 0.0, 1.0);

	// Rich painterly canopy gradient (deep cool underside -> saturated midtone -> warm sunlit crown)
	vec3 canopy_grad = mix(tint_deep, tint_mid, smoothstep(0.08, 0.56, h_grad));
	canopy_grad = mix(canopy_grad, tint_top, smoothstep(0.46, 0.96, h_grad * 0.65 + sun_bias * 0.45));

	// Keep crisp hand-painted leaf detail modulated cleanly by the rich canopy palette
	float leaf_luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
	vec3 leaf_detail = canopy_grad * mix(0.74, 1.24, clamp(leaf_luma * 1.25, 0.0, 1.0));
	vec3 base_col = use_alpha_scissor ? mix(leaf_detail, tex.rgb * canopy_grad * 1.55, 0.42) : canopy_grad * 0.72;

	// Subtle grove hue variation
	float grove_var = sin(v_world_pos.x * 0.27 + v_world_pos.z * 0.21) * 0.045;
	base_col.r += grove_var;
	base_col.g += grove_var * 0.35;

	ALBEDO = clamp(base_col, vec3(0.02), vec3(0.96));
	ROUGHNESS = 0.78;
	SPECULAR = 0.08;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// Sculpted 3-band Ghibli painterly lighting (distinct cool shadow vs warm sunlit puff!)
	float lit = smoothstep(-0.12, 0.28, ndl) * mix(0.28, 1.0, ATTENUATION);
	float sunlit_pop = smoothstep(0.48, 0.84, ndl) * ATTENUATION;

	float back_dot = clamp(dot(VIEW, -LIGHT), 0.0, 1.0);
	float sss = pow(back_dot, 2.8) * 0.38 * (0.35 + 0.65 * v_vcol.r);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2);
	float rim = fresnel * smoothstep(0.0, 0.45, ndl) * 0.28 * v_vcol.b;

	vec3 shade = mix(shadow_cool * 0.48, vec3(1.02, 0.96, 0.82), lit);
	shade += vec3(0.14, 0.11, 0.02) * sunlit_pop;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * 0.82;
	DIFFUSE_LIGHT += (ALBEDO * vec3(1.12, 0.98, 0.42) * sss + rim_color * rim) * LIGHT_COLOR;
}
