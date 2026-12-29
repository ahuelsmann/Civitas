shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #108 — Broad Fluted Photogrammetry Alpine Rock + Cavity-Nested Snow Shader
// Preserves each PolyHaven CC0 scan's real UV-mapped Albedo + Normal + ARM (AO/Roughness)
// with warm bronze-slate granite tint and AO-cavity-nested alpine snow in gullies & crests.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_tex    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.66, 0.61, 0.57);
uniform vec3 snow_color : source_color = vec3(0.95, 0.96, 0.99);
uniform float normal_depth = 1.30;
uniform float snow_enabled : hint_range(0.0, 1.0) = 1.0;
uniform float base_moss_height = 2.0;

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
	v_world_nrm = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec3 wn = normalize(v_world_nrm);
	vec3 raw_alb = texture(albedo_tex, UV).rgb;
	float raw_luma = dot(raw_alb, vec3(0.299, 0.587, 0.114));
	// Shift warm orange coastal sandstone scans toward noble sunlit bronze-slate alpine granite!
	vec3 r_col = mix(raw_alb, vec3(raw_luma), 0.52) * rock_tint;
	vec3 r_nrm = texture(normal_tex, UV).rgb;
	vec3 arm = texture(arm_tex, UV).rgb;
	float r_ao = clamp(arm.r, 0.42, 1.0);
	float r_rgh = clamp(arm.g, 0.68, 0.88);

	// Cool indigo-slate shadow faces vs warm sunlit bronze granite flanks
	float sun_face = smoothstep(-0.2, 0.8, dot(wn, normalize(vec3(0.56, 0.59, 0.58))));
	r_col *= mix(vec3(0.82, 0.86, 0.96), vec3(1.06, 1.00, 0.92), sun_face);

	// Subtle mossy foothill integration near base
	float base_moss = (1.0 - smoothstep(base_moss_height - 1.1, base_moss_height + 0.5, v_world_pos.y))
	                * smoothstep(0.45, 0.80, wn.y);
	r_col = mix(r_col, vec3(0.24, 0.36, 0.20), base_moss * 0.40);

	// Cavity-nested alpine snow driven by ARM AO (arm.r) + height + upward normal + fine noise
	// Note: L3 alpine base terrain is at Y = +3.8 m and peaks rise to Y = +9.4 m,
	// so snow nests naturally into upper gullies, ledges & crests above Y = 5.8 m!
	float n1 = vnoise(v_world_pos.xz * 0.45 + vec2(v_world_pos.y * 0.25, 0.0));
	float n2 = vnoise(v_world_pos.xz * 1.45);
	float snow_noise = (n1 * 0.65 + n2 * 0.35 - 0.5) * 1.15;
	float g = 1.0 - arm.r;
	float snow = smoothstep(5.8, 8.2, v_world_pos.y + snow_noise + g * 1.15)
	           * smoothstep(0.24, 0.68, wn.y + g * 0.28);
	float snow_w = clamp(snow, 0.0, 0.94) * snow_enabled;

	// Matching slowly drifting cloud shadows
	vec2 cuv = v_world_pos.xz * 0.024 + vec2(TIME * 0.012, TIME * 0.006);
	float c_wave = 0.5 + 0.5 * sin(cuv.x * 2.1 + sin(cuv.y * 1.7)) * cos(cuv.y * 1.9 - cos(cuv.x * 1.3));
	float c_mask = smoothstep(0.52, 0.82, c_wave);

	vec3 final_albedo = mix(r_col * r_ao, snow_color * mix(0.86, 1.0, r_ao), snow_w);
	final_albedo *= mix(vec3(1.0), vec3(0.76, 0.82, 0.92), c_mask * 0.20);

	ALBEDO = final_albedo;
	NORMAL_MAP = mix(r_nrm, vec3(0.5, 0.5, 1.0), snow_w * 0.72);
	NORMAL_MAP_DEPTH = mix(normal_depth, 0.42, snow_w);
	ROUGHNESS = mix(r_rgh, 0.50, snow_w);
	AO = mix(r_ao, 1.0, snow_w * 0.5);
	METALLIC = 0.0;
	SPECULAR = mix(0.28, 0.46, snow_w);
}
