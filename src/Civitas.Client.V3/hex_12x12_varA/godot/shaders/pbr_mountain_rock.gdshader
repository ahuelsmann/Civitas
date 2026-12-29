shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Triplanar Sculpted Granite/Limestone Mountain Peak PBR Shader with Crisp Alpine Snow Caps
uniform sampler2D rock_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rough  : filter_linear_mipmap, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.84, 0.88, 0.96);
uniform vec3 warm_ridge_tint : source_color = vec3(0.96, 0.92, 0.84);
uniform vec3 snow_color : source_color = vec3(0.98, 0.99, 1.04);
uniform float triplanar_scale = 0.28;
uniform float snow_start_y = 3.1;
uniform float snow_full_y = 5.4;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

vec3 sample_tri_rgb(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 b = pow(abs(wn), vec3(4.0));
	b /= max(b.x + b.y + b.z, 0.0001);
	return texture(tex, wp.zy * sc).rgb * b.x
		 + texture(tex, wp.xz * sc).rgb * b.y
		 + texture(tex, wp.xy * sc).rgb * b.z;
}

float sample_tri_r(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 b = pow(abs(wn), vec3(4.0));
	b /= max(b.x + b.y + b.z, 0.0001);
	return texture(tex, wp.zy * sc).r * b.x
		 + texture(tex, wp.xz * sc).r * b.y
		 + texture(tex, wp.xy * sc).r * b.z;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 r_raw = sample_tri_rgb(rock_albedo, v_world_pos, v_world_nrm, triplanar_scale);
	vec3 r_nrm = sample_tri_rgb(rock_normal, v_world_pos, v_world_nrm, triplanar_scale);
	float r_rgh = sample_tri_r(rock_rough, v_world_pos, v_world_nrm, triplanar_scale);

	// Convert warm brown cliff texture into dramatic sculpted cool granite/limestone
	float luma = dot(r_raw, vec3(0.299, 0.587, 0.114));
	float strata = 0.84 + 0.24 * sin(v_world_pos.y * 1.65 + v_world_pos.x * 0.25) * cos(v_world_pos.z * 0.28);
	vec3 cool_granite = vec3(luma * 0.72, luma * 0.78, luma * 0.90) * rock_tint;
	vec3 sunlit_limestone = vec3(luma * 0.94, luma * 0.90, luma * 0.84) * warm_ridge_tint;
	// Sunlit faces pick up warm limestone highlights, shaded facets stay cool slate-blue
	float sun_face = smoothstep(-0.2, 0.75, dot(v_world_nrm, normalize(vec3(0.65, 0.58, 0.48))));
	vec3 r_col = mix(cool_granite, sunlit_limestone, sun_face * 0.58) * strata;

	// Subtle mossy alpine foothill tint near the mountain base
	float base_moss = 1.0 - smoothstep(1.2, 2.9, v_world_pos.y);
	float moss_up = smoothstep(0.45, 0.80, v_world_nrm.y);
	r_col = mix(r_col, vec3(0.24, 0.44, 0.22), base_moss * moss_up * 0.52);

	// Crisp alpine snow cap on upper peaks, ridges & ledges (leaving 60% dramatic granite rock below!)
	float ridge_noise = 0.65 * sin(v_world_pos.x * 0.55 + v_world_pos.z * 0.48) + 0.35 * cos(v_world_pos.x * 1.1 - v_world_pos.z * 0.9);
	float elev_mask = smoothstep(snow_start_y, snow_full_y, v_world_pos.y + ridge_noise);
	float up_mask = smoothstep(0.32, 0.68, v_world_nrm.y);
	float summit_cap = smoothstep(snow_full_y - 0.3, snow_full_y + 1.1, v_world_pos.y);
	float snow_w = clamp(max(up_mask * elev_mask, summit_cap * 0.94), 0.0, 0.96);

	ALBEDO = mix(r_col, snow_color, snow_w);
	NORMAL_MAP = mix(r_nrm, vec3(0.5, 0.5, 1.0), snow_w * 0.65);
	NORMAL_MAP_DEPTH = 1.45;
	ROUGHNESS = clamp(mix(r_rgh, 0.48, snow_w), 0.30, 0.96);
	METALLIC = 0.0;
	SPECULAR = mix(0.38, 0.65, snow_w);
}
