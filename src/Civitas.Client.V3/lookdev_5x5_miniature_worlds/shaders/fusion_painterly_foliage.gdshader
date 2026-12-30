shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

// Civitas 3 — Painterly PBR Fusion Foliage Shader
// Volumetric spherical-normal-transfer painted leaf billows harmonized with 2K PBR terrain & AgX sun!
uniform sampler2D leaf_tex : source_color, filter_linear_mipmap;
uniform bool use_alpha_scissor = true;
uniform float alpha_cutoff : hint_range(0.1, 0.8) = 0.42;

uniform vec3 tint_deep : source_color = vec3(0.06, 0.19, 0.11);
uniform vec3 tint_mid  : source_color = vec3(0.18, 0.41, 0.14);
uniform vec3 tint_top  : source_color = vec3(0.45, 0.60, 0.16);
uniform vec3 rim_color : source_color = vec3(0.96, 0.86, 0.44);
uniform vec3 shadow_cool : source_color = vec3(0.18, 0.28, 0.42);

// Calibrated for PBR directional sun energy (~2.65) under AgX exposure 0.96
uniform float light_energy_scale = 0.34;
uniform float sss_strength = 0.15;
uniform float rim_strength = 0.11;
uniform float wind_strength = 0.055;
uniform float wind_speed = 1.25;

varying vec4 v_vcol;
varying vec3 v_world_pos;

void vertex() {
	v_vcol = COLOR;
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float phase = wp.x * 0.62 + wp.z * 0.52 + TIME * wind_speed;
	float sway = sin(phase) * 0.65 + cos(phase * 1.65 + wp.y) * 0.35;
	float outer_weight = smoothstep(0.2, 0.8, COLOR.b);
	VERTEX.x += sway * wind_strength * outer_weight;
	VERTEX.y += cos(phase * 1.25) * wind_strength * 0.40 * outer_weight;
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

	// Painterly volumetric canopy gradient (deep cool underside -> rich midtone -> warm sunlit crown)
	vec3 canopy_grad = mix(tint_deep, tint_mid, smoothstep(0.08, 0.55, h_grad));
	canopy_grad = mix(canopy_grad, tint_top, smoothstep(0.45, 0.95, h_grad * 0.64 + sun_bias * 0.44));

	// Crisp hand-painted leaf detail modulated cleanly by the harmonized canopy palette
	// Keep raw texture color blend low (0.10) so birch/oak palettes stay pure golden-amber & emerald!
	float leaf_luma = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
	vec3 leaf_detail = canopy_grad * mix(0.76, 1.24, clamp(leaf_luma * 1.25, 0.0, 1.0));
	vec3 base_col = use_alpha_scissor ? mix(leaf_detail, tex.rgb * canopy_grad * 1.35, 0.10) : canopy_grad * 0.78;

	// Subtle organic grove hue variation across the 5x5 valley
	float grove_var = sin(v_world_pos.x * 0.25 + v_world_pos.z * 0.19) * 0.035;
	base_col.r += grove_var;
	base_col.g += grove_var * 0.4;

	ALBEDO = clamp(base_col, vec3(0.02), vec3(0.92));
	ROUGHNESS = 0.80;
	SPECULAR = 0.10;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// Soft sculpted painterly shading harmonized with PBR directional shadows & cool sky fill
	float lit = smoothstep(-0.18, 0.34, ndl) * mix(0.22, 1.0, ATTENUATION);
	float sunlit_pop = smoothstep(0.50, 0.88, ndl) * ATTENUATION;

	// Warm sunlight filtering through outer leaf billows
	float back_dot = clamp(dot(VIEW, -LIGHT), 0.0, 1.0);
	float sss = pow(back_dot, 2.8) * sss_strength * (0.35 + 0.65 * v_vcol.r);

	// Subtle golden grazing rim on sunlit crown edges
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.4);
	float rim = fresnel * smoothstep(0.05, 0.50, ndl) * rim_strength * v_vcol.b * ATTENUATION;

	vec3 shade = mix(shadow_cool * 0.68, vec3(1.00, 0.96, 0.86), lit);
	shade += vec3(0.12, 0.09, 0.02) * sunlit_pop;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * light_energy_scale;
	DIFFUSE_LIGHT += (ALBEDO * vec3(1.08, 0.96, 0.45) * sss + rim_color * rim) * LIGHT_COLOR * light_energy_scale;
}
