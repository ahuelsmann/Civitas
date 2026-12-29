shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// MS5B True Photogrammetry Alpine Rock + World-Space Wind-Swept Snow Cap Shader
// Preserves each PolyHaven photogrammetry scan's real UV-mapped Albedo + Normal + ARM (AO/Roughness)
// while blending crisp wind-swept snow onto upward-facing rock ledges above snow_start_y (4.2 m).
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_tex    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.86, 0.88, 0.94);
uniform vec3 snow_color : source_color = vec3(0.95, 0.96, 0.99);
uniform float normal_depth = 1.25;
uniform float snow_start_y = 4.2;
uniform float snow_full_y = 6.2;
uniform float snow_enabled : hint_range(0.0, 1.0) = 1.0;
uniform float base_moss_height = 2.1;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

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

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 wn = normalize(v_world_nrm);
	vec3 r_col = texture(albedo_tex, UV).rgb * rock_tint;
	vec3 r_nrm = texture(normal_tex, UV).rgb;
	vec3 arm = texture(arm_tex, UV).rgb;
	float r_ao = clamp(arm.r, 0.45, 1.0);
	float r_rgh = clamp(arm.g, 0.42, 0.98);

	// Subtle cool-slate granite shift on shaded faces, warm golden bounce on sunlit faces
	float sun_face = smoothstep(-0.2, 0.8, dot(wn, normalize(vec3(0.56, 0.59, 0.58))));
	r_col *= mix(vec3(0.84, 0.88, 0.96), vec3(1.04, 1.00, 0.94), sun_face);

	// Subtle mossy foothill integration near base
	float base_moss = (1.0 - smoothstep(base_moss_height - 1.2, base_moss_height + 0.6, v_world_pos.y)) * smoothstep(0.45, 0.80, wn.y);
	r_col = mix(r_col, vec3(0.24, 0.36, 0.20), base_moss * 0.42);

	// Wind-swept snow cap on upward-facing rock ledges above Y = 4.2 m
	float n1 = vnoise(v_world_pos.xz * 0.45 + vec2(v_world_pos.y * 0.25, 0.0));
	float n2 = vnoise(v_world_pos.xz * 1.45);
	float snow_noise = (n1 * 0.65 + n2 * 0.35 - 0.5) * 1.25;
	float elev_mask = smoothstep(snow_start_y, snow_full_y, v_world_pos.y + snow_noise);
	// Steep vertical crag faces shed snow so jagged dark granite ribs stay exposed!
	float ledge_mask = smoothstep(0.38, 0.72, wn.y + (n2 - 0.5) * 0.16);
	float summit_cap = smoothstep(snow_full_y + 0.2, snow_full_y + 1.4, v_world_pos.y) * smoothstep(0.24, 0.56, wn.y);
	float snow_w = clamp(max(elev_mask * ledge_mask, summit_cap * 0.92), 0.0, 0.96) * snow_enabled;

	// Matching slowly drifting cloud shadows
	vec2 cuv = v_world_pos.xz * 0.024 + vec2(TIME * 0.012, TIME * 0.006);
	float c_wave = 0.5 + 0.5 * sin(cuv.x * 2.1 + sin(cuv.y * 1.7)) * cos(cuv.y * 1.9 - cos(cuv.x * 1.3));
	float c_mask = smoothstep(0.52, 0.82, c_wave);

	vec3 final_albedo = mix(r_col * r_ao, snow_color * mix(0.88, 1.0, r_ao), snow_w);
	final_albedo *= mix(vec3(1.0), vec3(0.78, 0.84, 0.92), c_mask * 0.22);

	ALBEDO = final_albedo;
	NORMAL_MAP = mix(r_nrm, vec3(0.5, 0.5, 1.0), snow_w * 0.72);
	NORMAL_MAP_DEPTH = mix(normal_depth, 0.45, snow_w);
	ROUGHNESS = mix(r_rgh, 0.52, snow_w);
	AO = mix(r_ao, 1.0, snow_w * 0.5);
	METALLIC = 0.0;
	SPECULAR = mix(0.32, 0.48, snow_w);
}
