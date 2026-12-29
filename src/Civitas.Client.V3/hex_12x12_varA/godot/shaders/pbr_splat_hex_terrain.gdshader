shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Variant A 4-Layer Real PBR Splatting Terrain Shader + Per-Hex Biotope LUT + Analytical Pointy-Top Hex Overlay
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

// 12x12 Per-Hex Biotope Tint LUT (R,G,B = biome surface tint / 1.5; A = swamp wetness flag)
uniform sampler2D hex_tint_lut : filter_nearest, repeat_disable;

uniform vec3 grass_tint : source_color = vec3(0.84, 0.94, 0.68);
uniform vec3 dirt_tint  : source_color = vec3(0.90, 0.82, 0.66);
uniform vec3 rock_tint  : source_color = vec3(0.80, 0.84, 0.90);
uniform vec3 sand_tint  : source_color = vec3(1.04, 0.94, 0.72);

uniform float uv_scale = 1.25;
uniform float rock_triplanar_scale = 0.34;
uniform float water_level = -0.22;
uniform float normal_strength = 1.32;

// Exact 12x12 Pointy-Top Hexagon Grid Overlay (world XZ)
uniform float hex_grid_opacity : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hex_line_color : source_color = vec3(1.0, 0.93, 0.68);
uniform float hex_radius = 2.6;
uniform float hex_line_width = 0.056;

const float SQRT3 = 1.73205080757;
const float HEX_DX = 4.50333209968;
const float HEX_DZ = 3.90000000000;
const float HEX_X0 = 25.8941595732;
const float HEX_Z0 = 21.4500000000;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

vec3 sample_triplanar_color(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	return texture(tex, wp.zy * sc).rgb * blend.x
		 + texture(tex, wp.xz * sc).rgb * blend.y
		 + texture(tex, wp.xy * sc).rgb * blend.z;
}

float sample_triplanar_r(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	return texture(tex, wp.zy * sc).r * blend.x
		 + texture(tex, wp.xz * sc).r * blend.y
		 + texture(tex, wp.xy * sc).r * blend.z;
}

// Compute exact odd-r (qo, ro) + signed distance to pointy-top hex border
vec4 world_to_hex_info(vec2 world_xz) {
	vec2 p_rel = world_xz + vec2(HEX_X0, HEX_Z0);
	float qf = (SQRT3 / 3.0 * p_rel.x - (1.0 / 3.0) * p_rel.y) / hex_radius;
	float rf = (2.0 / 3.0 * p_rel.y) / hex_radius;
	float sf = -qf - rf;

	float rq = round(qf);
	float rr = round(rf);
	float rs = round(sf);

	float dq = abs(rq - qf);
	float dr = abs(rr - rf);
	float ds = abs(rs - sf);

	if (dq > dr && dq > ds) {
		rq = -rr - rs;
	} else if (dr > ds) {
		rr = -rq - rs;
	}

	int ra = int(rr);
	int qa = int(rq);
	int ro = ra;
	int qo = qa + int(floor(float(ra) * 0.5));

	float odd_shift = float(ro & 1) * 0.5;
	vec2 center = vec2(HEX_DX * (float(qo) + odd_shift) - HEX_X0, HEX_DZ * float(ro) - HEX_Z0);
	vec2 d = abs(world_xz - center);
	float ri = hex_radius * 0.86602540378;
	float hex_sdf = max(d.x, dot(d, vec2(0.5, 0.86602540378))) - ri;
	float in_board = (qo >= 0 && qo < 12 && ro >= 0 && ro < 12) ? 1.0 : 0.0;
	return vec4(float(qo), float(ro), hex_sdf, in_board);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 uv = UV * uv_scale;
	vec2 uv_macro = UV * (uv_scale * 0.24);

	float w_dirt = COLOR.r;
	float w_rock = COLOR.g;
	float w_sand = COLOR.b;
	float v_ao   = COLOR.a;

	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	w_rock = clamp(max(w_rock, smoothstep(0.16, 0.34, slope)), 0.0, 1.0);

	float sum_other = w_dirt + w_rock + w_sand;
	float w_grass = clamp(1.0 - sum_other, 0.0, 1.0);
	float norm_sum = w_grass + w_dirt + w_rock + w_sand;
	w_grass /= norm_sum;
	w_dirt  /= norm_sum;
	w_rock  /= norm_sum;
	w_sand  /= norm_sum;

	vec3 g_col = vec3(0.0);
	vec3 g_nrm = vec3(0.5, 0.5, 1.0);
	float g_rgh = 0.85;
	if (w_grass > 0.005) {
		vec3 g_raw = texture(grass_albedo, uv).rgb;
		float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.06);
		// Soft, harmonious painterly sage/spring meadow green (zero acidic lime glare!)
		vec3 g_lush = mix(g_raw, vec3(g_luma * 0.42, g_luma * 0.86, g_luma * 0.26), 0.72);
		float macro_v = texture(grass_albedo, uv_macro).g;
		g_col = g_lush * mix(vec3(0.82, 0.88, 0.80), vec3(1.10, 1.12, 0.92), macro_v) * grass_tint;
		g_nrm = texture(grass_normal, uv).rgb;
		g_rgh = texture(grass_rough, uv).r;
	}

	vec3 d_col = vec3(0.0);
	vec3 d_nrm = vec3(0.5, 0.5, 1.0);
	float d_rgh = 0.90;
	if (w_dirt > 0.005) {
		d_col = texture(dirt_albedo, uv).rgb * dirt_tint;
		d_nrm = texture(dirt_normal, uv).rgb;
		d_rgh = texture(dirt_rough, uv).r;
	}

	vec3 r_col = vec3(0.0);
	vec3 r_nrm = vec3(0.5, 0.5, 1.0);
	float r_rgh = 0.88;
	if (w_rock > 0.01) {
		vec3 r_raw = sample_triplanar_color(rock_albedo, v_world_pos, v_world_nrm, rock_triplanar_scale);
		float r_luma = dot(r_raw, vec3(0.299, 0.587, 0.114));
		// Shift warm clay cliff texture toward cool sculpted limestone/granite
		r_col = mix(r_raw, vec3(r_luma * 0.86, r_luma * 0.90, r_luma * 0.98), 0.62) * rock_tint;
		r_nrm = sample_triplanar_color(rock_normal, v_world_pos, v_world_nrm, rock_triplanar_scale);
		r_rgh = sample_triplanar_r(rock_rough, v_world_pos, v_world_nrm, rock_triplanar_scale);
	}

	vec3 s_col = vec3(0.0);
	vec3 s_nrm = vec3(0.5, 0.5, 1.0);
	float s_rgh = 0.85;
	if (w_sand > 0.005) {
		s_col = texture(sand_albedo, uv * 1.35).rgb * sand_tint;
		s_nrm = texture(sand_normal, uv * 1.35).rgb;
		s_rgh = texture(sand_rough, uv * 1.35).r;
	}

	vec3 albedo = g_col * w_grass + d_col * w_dirt + r_col * w_rock + s_col * w_sand;
	vec3 nrm_map = normalize(g_nrm * w_grass + d_nrm * w_dirt + r_nrm * w_rock + s_nrm * w_sand);
	float rough = g_rgh * w_grass + d_rgh * w_dirt + r_rgh * w_rock + s_rgh * w_sand;

	// Per-Hex Exact Biotope Surface Tint from 12x12 LUT!
	vec4 hinfo = world_to_hex_info(v_world_pos.xz);
	float wet = 1.0 - smoothstep(water_level - 0.05, water_level + 0.22, v_world_pos.y);
	if (hinfo.w > 0.5) {
		vec4 lut = texelFetch(hex_tint_lut, ivec2(int(hinfo.x), int(hinfo.y)), 0);
		vec3 hex_tint = lut.rgb * 1.5;
		// Crisp interior biome color that softens gently right at hex seam
		float interior_w = smoothstep(0.0, -0.35, hinfo.z);
		albedo *= mix(vec3(1.0), hex_tint, interior_w * 0.85);
		wet = max(wet, lut.a * interior_w * 0.55);
	}

	albedo *= mix(1.0, 0.56, wet);
	rough = mix(rough, 0.22, wet * 0.85);
	albedo *= mix(0.84, 1.05, v_ao);

	// Optional crisp subtle pointy-top hex grid overlay (0.0 = seamless organic nature)
	if (hex_grid_opacity > 0.001 && hinfo.w > 0.5) {
		float edge_dist = abs(hinfo.z);
		float aa = max(fwidth(hinfo.z) * 1.15, 0.015);
		float hex_mask = 1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist);
		float above_water = smoothstep(water_level - 0.35, water_level + 0.08, v_world_pos.y);
		float blend_amt = hex_mask * hex_grid_opacity * mix(0.55, 1.0, above_water);
		albedo = mix(albedo, hex_line_color, blend_amt);
		EMISSION = hex_line_color * blend_amt * 0.22;
	}

	ALBEDO = albedo;
	NORMAL_MAP = nrm_map;
	NORMAL_MAP_DEPTH = normal_strength;
	ROUGHNESS = clamp(rough, 0.18, 0.98);
	METALLIC = 0.0;
	SPECULAR = mix(0.35, 0.65, wet);
}
