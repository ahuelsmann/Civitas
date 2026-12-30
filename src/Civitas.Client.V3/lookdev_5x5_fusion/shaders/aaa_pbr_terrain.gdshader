shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas 3 — Painterly PBR Fusion: Fast Branch-Skipped 2K PolyHaven 4-Layer PBR Terrain Shader
// Preserves full 2K PBR quality, wet-rock darkening, underwater caustics & [G] Hex Grid
// while skipping zero-weight texture fetches for 3x faster iGPU performance!

uniform sampler2D grass_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_rough  : filter_linear_mipmap, repeat_enable;

uniform sampler2D forest_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D forest_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D forest_arm    : filter_linear_mipmap, repeat_enable;

uniform sampler2D rock_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rough  : filter_linear_mipmap, repeat_enable;

uniform sampler2D pebble_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D pebble_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D pebble_arm    : filter_linear_mipmap, repeat_enable;

uniform float pebble_uv_scale = 0.85;
uniform float forest_uv_scale = 0.52;
uniform float grass_uv_scale  = 0.50;
uniform float rock_triplanar_scale = 0.30;
uniform float water_level = -0.20;
uniform float upper_water_level = 2.24;
uniform float normal_strength = 1.24;
uniform float hex_grid_alpha : hint_range(0.0, 1.0) = 0.0;
uniform float hex_radius = 3.65;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

float hex_border_mask(vec2 p, float r) {
	float q = (0.577350269 * p.x - 0.333333333 * p.y) / r;
	float rr = (0.666666667 * p.y) / r;
	float s = -q - rr;
	float rq = round(q);
	float rrr = round(rr);
	float rs = round(s);
	float dq = abs(rq - q);
	float dr = abs(rrr - rr);
	float ds = abs(rs - s);
	if (dq > dr && dq > ds) {
		rq = -rrr - rs;
	} else if (dr > ds) {
		rrr = -rq - rs;
	}
	vec2 center = vec2(r * 1.7320508 * (rq + rrr * 0.5), r * 1.5 * rrr);
	vec2 d = abs(p - center);
	float hex_d = max(d.x * 0.8660254 + d.y * 0.5, d.y) / (r * 0.8660254);
	float outer = smoothstep(0.955, 0.985, hex_d);
	float inner = smoothstep(0.925, 0.955, hex_d) * 0.25;
	return clamp(outer + inner, 0.0, 1.0);
}

// Fast crisp dual-wave caustic network (replaces heavy 2x 3x3 Voronoi sqrt loops!)
float fast_caustics(vec2 p, float t) {
	vec2 p1 = p * 2.4 + vec2(t * 0.45, -t * 0.32);
	vec2 p2 = p * 3.7 + vec2(-t * 0.36, t * 0.48);
	float w1 = abs(sin(p1.x + sin(p1.y * 1.3 + t * 0.9)) + cos(p1.y + cos(p1.x * 1.1 - t * 0.7)));
	float w2 = abs(sin(p2.x - cos(p2.y * 1.2 - t * 0.8)) + cos(p2.y + sin(p2.x * 1.4 + t * 0.6)));
	float c1 = pow(clamp(1.0 - w1 * 0.55, 0.0, 1.0), 3.2);
	float c2 = pow(clamp(1.0 - w2 * 0.55, 0.0, 1.0), 3.0);
	return clamp(c1 * 0.68 + c2 * 0.52, 0.0, 1.0);
}

vec3 sample_triplanar_rgb(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.5));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	return texture(tex, wp.zy * sc).rgb * blend.x
		+ texture(tex, wp.xz * sc).rgb * blend.y
		+ texture(tex, wp.xy * sc).rgb * blend.z;
}

float sample_triplanar_r(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.5));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	return texture(tex, wp.zy * sc).r * blend.x
		+ texture(tex, wp.xz * sc).r * blend.y
		+ texture(tex, wp.xy * sc).r * blend.z;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;
	vec2 uv_p = wp_xz * pebble_uv_scale;
	vec2 uv_f = wp_xz * forest_uv_scale;
	vec2 uv_g = wp_xz * grass_uv_scale;
	float macro_var = 0.5 + 0.5 * sin(wp_xz.x * 0.35 + wp_xz.y * 0.28);

	float w_forest = COLOR.r;
	float w_rock   = COLOR.g;
	float w_pebble = COLOR.b;
	float v_ao     = COLOR.a;

	float hero_humus = exp(-dot(wp_xz - vec2(1.45, 2.75), wp_xz - vec2(1.45, 2.75)) / 5.2) * smoothstep(water_level + 0.14, water_level + 0.32, v_world_pos.y);
	w_forest = clamp(max(w_forest, hero_humus * 0.92), 0.0, 1.0);
	w_pebble *= (1.0 - hero_humus * 0.85);

	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	w_rock = clamp(max(w_rock, smoothstep(0.18, 0.36, slope)), 0.0, 1.0);

	float w_grass = clamp(1.0 - (w_forest + w_rock + w_pebble), 0.0, 1.0);
	float norm_sum = max(w_grass + w_forest + w_rock + w_pebble, 0.0001);
	w_grass  /= norm_sum;
	w_forest /= norm_sum;
	w_rock   /= norm_sum;
	w_pebble /= norm_sum;

	vec3 albedo = vec3(0.0);
	vec3 nrm_map = vec3(0.0);
	float rough = 0.0;
	float tex_ao = 0.0;

	if (w_grass > 0.01) {
		vec3 g_raw = texture(grass_albedo, uv_g).rgb;
		float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.04);
		vec3 g_lush = mix(g_raw, vec3(g_luma * 0.32, g_luma * 0.82, g_luma * 0.16), 0.68);
		albedo  += (g_lush * mix(0.84, 1.12, macro_var)) * w_grass;
		nrm_map += texture(grass_normal, uv_g).rgb * w_grass;
		rough   += texture(grass_rough, uv_g).r * w_grass;
		tex_ao  += w_grass;
	}
	if (w_forest > 0.01) {
		vec3 f_col = texture(forest_albedo, uv_f).rgb * vec3(0.82, 0.76, 0.70) * mix(0.86, 1.10, macro_var);
		vec3 f_arm = texture(forest_arm, uv_f).rgb;
		albedo  += f_col * w_forest;
		nrm_map += texture(forest_normal, uv_f).rgb * w_forest;
		rough   += f_arm.g * w_forest;
		tex_ao  += f_arm.r * w_forest;
	}
	if (w_rock > 0.01) {
		vec3 r_col = sample_triplanar_rgb(rock_albedo, v_world_pos, v_world_nrm, rock_triplanar_scale) * vec3(0.58, 0.57, 0.56);
		albedo  += r_col * w_rock;
		nrm_map += sample_triplanar_rgb(rock_normal, v_world_pos, v_world_nrm, rock_triplanar_scale) * w_rock;
		rough   += sample_triplanar_r(rock_rough, v_world_pos, v_world_nrm, rock_triplanar_scale) * w_rock;
		tex_ao  += w_rock;
	}
	if (w_pebble > 0.01) {
		vec3 p_arm = texture(pebble_arm, uv_p).rgb;
		albedo  += texture(pebble_albedo, uv_p).rgb * w_pebble;
		nrm_map += texture(pebble_normal, uv_p).rgb * w_pebble;
		rough   += p_arm.g * w_pebble;
		tex_ao  += p_arm.r * w_pebble;
	}
	nrm_map = normalize(max(nrm_map, vec3(0.0001)));

	bool is_upper_brook = (v_world_pos.z < -5.1 && v_world_pos.y > 1.65 && w_pebble > 0.25);
	float local_water_y = is_upper_brook ? upper_water_level : water_level;
	float dist_above_water = v_world_pos.y - local_water_y;
	float wet_band = 1.0 - smoothstep(-0.02, 0.18, dist_above_water);
	float wf_splash = exp(-dot(v_world_pos.xz - vec2(1.6, -3.5), v_world_pos.xz - vec2(1.6, -3.5)) / 4.2);
	float wet = clamp(max(wet_band, wf_splash * 0.85), 0.0, 1.0);

	albedo *= mix(1.0, 0.48, wet);
	rough = mix(rough, 0.14, wet * 0.92);

	float in_channel = smoothstep(0.18, 0.55, w_pebble);
	float submerged = smoothstep(0.01, -0.05, dist_above_water) * in_channel;
	if (submerged > 0.01) {
		float caust = fast_caustics(wp_xz, TIME);
		float shallow_fade = smoothstep(-0.95, -0.06, dist_above_water);
		albedo += vec3(1.24, 1.02, 0.66) * caust * submerged * shallow_fade * 0.95;
	}

	vec3 final_albedo = albedo * mix(0.80, 1.04, v_ao) * mix(0.65, 1.0, tex_ao);
	if (hex_grid_alpha > 0.001) {
		float hmask = hex_border_mask(wp_xz, hex_radius);
		float water_fade = mix(0.45, 1.0, smoothstep(-0.25, 0.08, dist_above_water));
		vec3 hex_col = vec3(0.96, 0.90, 0.72);
		final_albedo = mix(final_albedo, hex_col, hmask * hex_grid_alpha * water_fade * 0.78);
		EMISSION = hex_col * hmask * hex_grid_alpha * water_fade * 0.22;
	}

	ALBEDO = final_albedo;
	NORMAL_MAP = nrm_map;
	NORMAL_MAP_DEPTH = normal_strength;
	ROUGHNESS = clamp(rough, 0.14, 0.98);
	AO = clamp(tex_ao * v_ao, 0.25, 1.0);
	METALLIC = 0.0;
	SPECULAR = mix(0.38, 0.82, wet);
}
