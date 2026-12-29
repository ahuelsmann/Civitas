shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Triplanar Sculpted Limestone Mountain Peak PBR Shader with Warm Alpine Snow-Dusting
uniform sampler2D rock_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rough  : filter_linear_mipmap, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(1.06, 1.00, 0.92);
uniform vec3 snow_color : source_color = vec3(0.96, 0.95, 0.92);
uniform float triplanar_scale = 0.26;
uniform float snow_start_y = 6.2;
uniform float snow_full_y = 9.4;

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
	vec3 r_col = sample_tri_rgb(rock_albedo, v_world_pos, v_world_nrm, triplanar_scale) * rock_tint;
	vec3 r_nrm = sample_tri_rgb(rock_normal, v_world_pos, v_world_nrm, triplanar_scale);
	float r_rgh = sample_tri_r(rock_rough, v_world_pos, v_world_nrm, triplanar_scale);

	// Subtle macro geological color variation
	float macro = 0.88 + 0.22 * sin(v_world_pos.x * 0.28 + v_world_pos.y * 0.55) * cos(v_world_pos.z * 0.24);
	r_col *= macro;

	// Natural alpine snow-dusting on upward-facing high ridges
	float up_mask = smoothstep(0.46, 0.78, v_world_nrm.y);
	float elev_mask = smoothstep(snow_start_y, snow_full_y, v_world_pos.y + 0.55 * sin(v_world_pos.x * 0.5 + v_world_pos.z * 0.4));
	float snow_w = clamp(up_mask * elev_mask, 0.0, 0.92);

	ALBEDO = mix(r_col, snow_color, snow_w);
	NORMAL_MAP = mix(r_nrm, vec3(0.5, 0.5, 1.0), snow_w * 0.55);
	NORMAL_MAP_DEPTH = 1.35;
	ROUGHNESS = clamp(mix(r_rgh, 0.72, snow_w), 0.35, 0.98);
	METALLIC = 0.0;
	SPECULAR = mix(0.32, 0.48, snow_w);
}
