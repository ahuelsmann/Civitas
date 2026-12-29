shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// 4-Layer Real PBR Splatting Terrain Shader with Triplanar Cliff Rock & Macro Variation
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_rough  : filter_linear_mipmap, repeat_enable;

uniform sampler2D dirt_albedo  : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D dirt_normal  : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D dirt_rough   : filter_linear_mipmap, repeat_enable;

uniform sampler2D rock_albedo  : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal  : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rough   : filter_linear_mipmap, repeat_enable;

uniform sampler2D sand_albedo  : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D sand_normal  : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D sand_rough   : filter_linear_mipmap, repeat_enable;

uniform vec3 grass_tint : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 dirt_tint  : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 rock_tint  : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 sand_tint  : source_color = vec3(1.0, 1.0, 1.0);

uniform float uv_scale = 1.15;
uniform float rock_triplanar_scale = 0.36;
uniform float water_level = -0.22;
uniform float normal_strength = 1.15;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

vec3 sample_triplanar_color(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	vec3 cx = texture(tex, wp.zy * sc).rgb;
	vec3 cy = texture(tex, wp.xz * sc).rgb;
	vec3 cz = texture(tex, wp.xy * sc).rgb;
	return cx * blend.x + cy * blend.y + cz * blend.z;
}

float sample_triplanar_r(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	float rx = texture(tex, wp.zy * sc).r;
	float ry = texture(tex, wp.xz * sc).r;
	float rz = texture(tex, wp.xy * sc).r;
	return rx * blend.x + ry * blend.y + rz * blend.z;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 uv = UV * uv_scale;
	vec2 uv_macro = UV * (uv_scale * 0.27);

	// Vertex color splat weights: R=dirt/forest, G=cliff rock, B=river sand, A=micro AO
	float w_dirt = COLOR.r;
	float w_rock = COLOR.g;
	float w_sand = COLOR.b;
	float v_ao   = COLOR.a;

	// Boost cliff rock automatically on steep world normals
	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	w_rock = clamp(max(w_rock, smoothstep(0.16, 0.34, slope)), 0.0, 1.0);

	float sum_other = w_dirt + w_rock + w_sand;
	float w_grass = clamp(1.0 - sum_other, 0.0, 1.0);
	float norm_sum = w_grass + w_dirt + w_rock + w_sand;
	w_grass /= norm_sum;
	w_dirt  /= norm_sum;
	w_rock  /= norm_sum;
	w_sand  /= norm_sum;

	// Sample 4 PBR layers (with macro tint break-up on grass & dirt to kill tiling)
	vec3 g_raw = texture(grass_albedo, uv).rgb;
	float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.05);
	// Linear-space lush meadow green preserving full photographic micro-detail of leafy_grass
	vec3 g_lush = mix(g_raw, vec3(g_luma * 0.34, g_luma * 0.96, g_luma * 0.18), 0.78);
	vec3 g_col = g_lush * mix(vec3(0.84), vec3(1.16), texture(grass_albedo, uv_macro).g) * grass_tint;
	vec3 d_col = texture(dirt_albedo, uv).rgb * dirt_tint;
	vec3 r_col = sample_triplanar_color(rock_albedo, v_world_pos, v_world_nrm, rock_triplanar_scale) * rock_tint;
	vec3 s_col = texture(sand_albedo, uv * 1.35).rgb * sand_tint;

	vec3 g_nrm = texture(grass_normal, uv).rgb;
	vec3 d_nrm = texture(dirt_normal, uv).rgb;
	vec3 r_nrm = sample_triplanar_color(rock_normal, v_world_pos, v_world_nrm, rock_triplanar_scale);
	vec3 s_nrm = texture(sand_normal, uv * 1.35).rgb;

	float g_rgh = texture(grass_rough, uv).r;
	float d_rgh = texture(dirt_rough, uv).r;
	float r_rgh = sample_triplanar_r(rock_rough, v_world_pos, v_world_nrm, rock_triplanar_scale);
	float s_rgh = texture(sand_rough, uv * 1.35).r;

	vec3 albedo = g_col * w_grass + d_col * w_dirt + r_col * w_rock + s_col * w_sand;
	vec3 nrm_map = normalize(g_nrm * w_grass + d_nrm * w_dirt + r_nrm * w_rock + s_nrm * w_sand);
	float rough = g_rgh * w_grass + d_rgh * w_dirt + r_rgh * w_rock + s_rgh * w_sand;

	// Wet darkened shoreline band right along the river water line
	float wet = 1.0 - smoothstep(water_level - 0.05, water_level + 0.18, v_world_pos.y);
	albedo *= mix(1.0, 0.56, wet);
	rough = mix(rough, 0.22, wet * 0.85);

	ALBEDO = albedo * mix(0.84, 1.05, v_ao);
	NORMAL_MAP = nrm_map;
	NORMAL_MAP_DEPTH = normal_strength;
	ROUGHNESS = clamp(rough, 0.18, 0.98);
	METALLIC = 0.0;
	SPECULAR = mix(0.35, 0.65, wet);
}
