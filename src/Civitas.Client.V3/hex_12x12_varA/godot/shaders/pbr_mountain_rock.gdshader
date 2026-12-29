shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Triplanar Sculpted Dark Granite-Slate Alpine Massif Shader (MS4)
// Snow accumulation starts above 4.8 m, strongest above 6.2 m on upward-facing surfaces
uniform sampler2D rock_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rough  : filter_linear_mipmap, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.68, 0.72, 0.80);
uniform vec3 warm_ridge_tint : source_color = vec3(0.84, 0.80, 0.74);
uniform vec3 snow_color : source_color = vec3(0.92, 0.93, 0.95);
uniform float triplanar_scale = 0.30;
uniform float snow_start_y = 4.8;
uniform float snow_full_y = 6.2;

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
	vec3 wn = normalize(v_world_nrm);
	vec3 r_raw = sample_tri_rgb(rock_albedo, v_world_pos, wn, triplanar_scale);
	vec3 r_nrm = sample_tri_rgb(rock_normal, v_world_pos, wn, triplanar_scale);
	float r_rgh = sample_tri_r(rock_rough, v_world_pos, wn, triplanar_scale);

	// Dramatic dark granite-slate crags with subtle stratified geological ledges
	float luma = dot(r_raw, vec3(0.299, 0.587, 0.114));
	float strata = 0.82 + 0.22 * sin(v_world_pos.y * 2.1 + v_world_pos.x * 0.28) * cos(v_world_pos.z * 0.26);
	vec3 dark_granite = vec3(luma * 0.62, luma * 0.66, luma * 0.76) * rock_tint;
	vec3 sunlit_crag = vec3(luma * 0.86, luma * 0.82, luma * 0.76) * warm_ridge_tint;
	float sun_face = smoothstep(-0.2, 0.75, dot(wn, normalize(vec3(0.62, 0.58, 0.48))));
	vec3 r_col = mix(dark_granite, sunlit_crag, sun_face * 0.48) * strata;

	// Mossy alpine scree blend at the L2 foothill seam (below 3.5 m)
	float base_moss = 1.0 - smoothstep(2.0, 3.6, v_world_pos.y);
	float moss_up = smoothstep(0.45, 0.78, wn.y);
	r_col = mix(r_col, vec3(0.24, 0.40, 0.22), base_moss * moss_up * 0.55);

	// Snow accumulation starting above 4.8 m, strongest above 6.2 m on upward-facing surfaces
	float ridge_noise = 0.35 * sin(v_world_pos.x * 0.62 + v_world_pos.z * 0.54) + 0.20 * cos(v_world_pos.x * 1.25 - v_world_pos.z * 1.05);
	float elev_mask = smoothstep(snow_start_y, snow_full_y, v_world_pos.y + ridge_noise);
	float up_mask = smoothstep(0.34, 0.70, wn.y);
	float summit_cap = smoothstep(snow_full_y - 0.15, snow_full_y + 0.75, v_world_pos.y) * smoothstep(0.22, 0.52, wn.y);
	float snow_w = clamp(max(max(up_mask * elev_mask, summit_cap * 0.94), COLOR.r * 0.65), 0.0, 0.95);

	float ao = mix(0.80, 1.02, COLOR.a);
	// Subtle drifting cloud shadow over alpine massif matching terrain & water
	vec2 cuv = v_world_pos.xz * 0.024 + vec2(TIME * 0.012, TIME * 0.006);
	float c_wave = 0.5 + 0.5 * sin(cuv.x * 2.1 + sin(cuv.y * 1.7)) * cos(cuv.y * 1.9 - cos(cuv.x * 1.3));
	float c_mask = smoothstep(0.52, 0.82, c_wave);
	vec3 final_albedo = mix(r_col, snow_color, snow_w) * ao;
	final_albedo *= mix(vec3(1.0), vec3(0.80, 0.85, 0.93), c_mask * 0.20);

	ALBEDO = final_albedo;
	NORMAL_MAP = mix(r_nrm, vec3(0.5, 0.5, 1.0), snow_w * 0.65);
	NORMAL_MAP_DEPTH = 1.40;
	ROUGHNESS = clamp(mix(r_rgh, 0.58, snow_w), 0.36, 0.96);
	METALLIC = 0.0;
	SPECULAR = mix(0.30, 0.42, snow_w);
}
