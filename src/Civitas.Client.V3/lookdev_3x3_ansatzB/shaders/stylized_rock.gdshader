shader_type spatial;

// Chiseled Beveled Stylized Rock & Cliff Shader (BotW / Genshin / Civ VI craft)
// Reads Blender-baked Vertex Colors:
//   R = Edge Curvature / Convexity -> Warm sunlit chiseled bevel highlights!
//   G = Upward Ledge Mask          -> Lush velvety painterly emerald moss!
//   B = Crevice AO                 -> Cool slate-lavender deep cracks!

uniform sampler2D brushstroke_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D brushstroke_norm : hint_normal, filter_linear_mipmap, repeat_enable;

uniform vec3 stone_base    : source_color = vec3(0.50, 0.51, 0.56);
uniform vec3 stone_warm    : source_color = vec3(0.68, 0.64, 0.56);
uniform vec3 edge_highlight: source_color = vec3(0.86, 0.82, 0.72);
uniform vec3 crevice_col   : source_color = vec3(0.26, 0.29, 0.40);
uniform vec3 moss_rich     : source_color = vec3(0.26, 0.58, 0.24);
uniform vec3 moss_sunlit   : source_color = vec3(0.46, 0.76, 0.28);
uniform vec3 shadow_tint   : source_color = vec3(0.32, 0.38, 0.58);
uniform float moss_amount : hint_range(0.0, 1.5) = 1.0;

varying vec3 v_world_pos;
varying vec3 v_world_norm;
varying vec4 v_vcol;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_norm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_vcol = COLOR;
}

void fragment() {
	// Triplanar-style painterly brushstroke sampling so chiseled rock planes never stretch
	vec3 blend = abs(v_world_norm);
	blend = pow(blend, vec3(4.0));
	blend /= max(0.001, blend.x + blend.y + blend.z);

	float b_x = texture(brushstroke_tex, v_world_pos.zy * 0.55).r;
	float b_y = texture(brushstroke_tex, v_world_pos.xz * 0.55).r;
	float b_z = texture(brushstroke_tex, v_world_pos.xy * 0.55).r;
	float brush = b_x * blend.x + b_y * blend.y + b_z * blend.z;

	// Base warm-cool painterly stone body
	vec3 stone = mix(stone_base, stone_warm, smoothstep(0.30, 0.78, brush));

	// Crevice AO (deep cool slate-lavender in cracks)
	float ao = clamp(v_vcol.b, 0.15, 1.0);
	stone = mix(crevice_col, stone, smoothstep(0.20, 0.85, ao));

	// Crisp chiseled bevel edge highlight!
	float edge = smoothstep(0.22, 0.72, v_vcol.r);
	stone = mix(stone, edge_highlight, edge * 0.58);

	// Velvety painterly moss cap on upward-facing facets (combines baked moss + world normal)
	float up_moss = clamp(max(v_vcol.g, smoothstep(0.56, 0.82, v_world_norm.y)), 0.0, 1.0);
	float moss_mask = smoothstep(0.28, 0.72, up_moss * moss_amount + (brush - 0.5) * 0.25);
	vec3 moss_col = mix(moss_rich, moss_sunlit, smoothstep(0.30, 0.78, brush));

	vec3 col = mix(stone, moss_col, moss_mask);

	ALBEDO = col;
	ROUGHNESS = mix(0.82, 0.90, moss_mask);
	SPECULAR = 0.10;
	NORMAL_MAP = texture(brushstroke_norm, UV * 1.6).rgb;
	NORMAL_MAP_DEPTH = 0.28;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	// Crisp yet painterly 3-band stylized rock shading
	float lit = smoothstep(-0.04, 0.18, ndl) * ATTENUATION;
	float hi  = smoothstep(0.55, 0.80, ndl) * ATTENUATION;
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.4);
	float rim = fresnel * smoothstep(0.0, 0.5, ndl) * 0.22;

	vec3 shade = mix(shadow_tint * 0.56, vec3(1.06, 1.01, 0.90), lit);
	shade += vec3(0.10, 0.08, 0.03) * hi;
	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * 0.90 + vec3(1.0, 0.92, 0.72) * rim * LIGHT_COLOR;
}
