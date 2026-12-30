shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas 3 — Ansatz D: 5x5 Living Miniature-World Hex Terrain Shader
// 8-Biome PBR Splatting (Grass, Forest/Jungle, 2K Triplanar Granite, Snow/Ice,
// Golden Wind-Rippled Sand, Dark Swamp Mud, Warm Wheat Loam, 2K River Pebbles)
// + Exact 5x5 Pointy-Top Hex Grid Overlay ([G]) & Click-Selection Gold Ring!

uniform sampler2D splat_a : filter_linear, repeat_disable; // R=Grass, G=Forest, B=Rock, A=Snow
uniform sampler2D splat_b : filter_linear, repeat_disable; // R=Sand, G=Swamp, B=Wheat, A=Pebble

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

uniform vec2 terrain_min = vec2(-22.5, -19.5);
uniform vec2 terrain_max = vec2(22.5, 19.5);

uniform float water_level = 0.0;
uniform float normal_strength = 1.18;
uniform float hex_grid_alpha : hint_range(0.0, 1.0) = 0.32;
uniform float hex_radius = 3.20;
uniform vec2 hex_offset = vec2(12.470766, 9.60);
uniform vec2 selected_hex_qr = vec2(-99.0, -99.0);

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

float fast_caustics(vec2 p, float t) {
	vec2 p1 = p * 2.5 + vec2(t * 0.42, -t * 0.30);
	vec2 p2 = p * 3.8 + vec2(-t * 0.34, t * 0.46);
	float w1 = abs(sin(p1.x + sin(p1.y * 1.3 + t * 0.85)) + cos(p1.y + cos(p1.x * 1.1 - t * 0.65)));
	float w2 = abs(sin(p2.x - cos(p2.y * 1.2 - t * 0.75)) + cos(p2.y + sin(p2.x * 1.4 + t * 0.55)));
	float c1 = pow(clamp(1.0 - w1 * 0.55, 0.0, 1.0), 3.0);
	float c2 = pow(clamp(1.0 - w2 * 0.55, 0.0, 1.0), 2.8);
	return clamp(c1 * 0.65 + c2 * 0.50, 0.0, 1.0);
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

// Returns vec3(border_mask, is_in_5x5, is_selected)
vec3 eval_hex_grid(vec2 wp_xz) {
	vec2 p = wp_xz + hex_offset;
	float r = hex_radius;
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
	// Convert axial (rq, rrr) to odd-r (q_oddr, r_oddr)
	float q_oddr = rq + floor(rrr * 0.5);
	float in_board = (q_oddr >= -0.1 && q_oddr <= 4.1 && rrr >= -0.1 && rrr <= 4.1) ? 1.0 : 0.0;
	if (in_board < 0.5) {
		return vec3(0.0);
	}
	vec2 center = vec2(r * 1.7320508 * (rq + rrr * 0.5), r * 1.5 * rrr);
	vec2 d = abs(p - center);
	float hex_d = max(d.x, d.x * 0.5 + d.y * 0.8660254) / (r * 0.8660254);
	float border = smoothstep(0.968, 0.992, hex_d);
	float sel = (abs(q_oddr - selected_hex_qr.x) < 0.25 && abs(rrr - selected_hex_qr.y) < 0.25) ? 1.0 : 0.0;
	float sel_ring = sel * smoothstep(0.91, 0.97, hex_d);
	return vec3(border, in_board, sel_ring);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;
	vec2 splat_uv = clamp((wp_xz - terrain_min) / (terrain_max - terrain_min), vec2(0.001), vec2(0.999));

	vec4 sa = texture(splat_a, splat_uv);
	vec4 sb = texture(splat_b, splat_uv);

	float w_grass  = sa.r;
	float w_forest = sa.g;
	float w_rock   = sa.b;
	float w_snow   = sa.a;
	float w_sand   = sb.r;
	float w_swamp  = sb.g;
	float w_wheat  = sb.b;
	float w_pebble = sb.a;

	// Steep alpine slopes expose 2K triplanar granite rock (while preserving snow caps on high ridges!)
	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	float cliff_rock = smoothstep(0.24, 0.46, slope) * (1.0 - smoothstep(2.95, 3.65, v_world_pos.y) * 0.65);
	w_rock = max(w_rock, cliff_rock * 1.35);

	float w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 0.0001);
	w_grass  /= w_sum; w_forest /= w_sum; w_rock   /= w_sum; w_snow   /= w_sum;
	w_sand   /= w_sum; w_swamp  /= w_sum; w_wheat  /= w_sum; w_pebble /= w_sum;

	float macro_var = 0.5 + 0.5 * sin(wp_xz.x * 0.42 + wp_xz.y * 0.35);
	vec2 uv_g = wp_xz * 0.65;
	vec2 uv_f = wp_xz * 0.68;
	vec2 uv_p = wp_xz * 1.05;

	vec3 albedo = vec3(0.0);
	vec3 nrm_map = vec3(0.0);
	float rough = 0.0;
	float tex_ao = 0.0;

	// 1. Lush Sunlit Meadow Grass (vibrant emerald-meadow green!)
	if (w_grass > 0.01) {
		vec3 g_raw = texture(grass_albedo, uv_g).rgb;
		float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.08);
		vec3 g_lush = mix(g_raw, vec3(g_luma * 0.30, g_luma * 0.96, g_luma * 0.18), 0.82);
		albedo  += g_lush * mix(0.86, 1.16, macro_var) * w_grass;
		nrm_map += texture(grass_normal, uv_g).rgb * w_grass;
		rough   += texture(grass_rough, uv_g).r * w_grass;
		tex_ao  += w_grass;
	}
	// 2. Deep Woodland / Jungle Moss & Humus (rich mossy forest floor!)
	if (w_forest > 0.01) {
		vec3 f_col = texture(forest_albedo, uv_f).rgb * vec3(0.46, 0.72, 0.36) * mix(0.84, 1.12, macro_var);
		vec3 f_arm = texture(forest_arm, uv_f).rgb;
		albedo  += f_col * w_forest;
		nrm_map += texture(forest_normal, uv_f).rgb * w_forest;
		rough   += f_arm.g * w_forest;
		tex_ao  += f_arm.r * w_forest;
	}
	// 3. 2K Triplanar Alpine Granite / Canyon Rock (crisp dark-slate granite contrast!)
	if (w_rock > 0.01) {
		vec3 r_raw = sample_triplanar_rgb(rock_albedo, v_world_pos, v_world_nrm, 0.42);
		float mesa_t = smoothstep(5.5, 9.5, wp_xz.x) * smoothstep(-7.8, -5.2, wp_xz.y) * smoothstep(-0.2, -3.2, wp_xz.y);
		vec3 rock_tint = mix(vec3(0.42, 0.45, 0.50), vec3(0.86, 0.52, 0.32), mesa_t);
		albedo  += r_raw * rock_tint * w_rock;
		nrm_map += sample_triplanar_rgb(rock_normal, v_world_pos, v_world_nrm, 0.42) * w_rock;
		rough   += sample_triplanar_r(rock_rough, v_world_pos, v_world_nrm, 0.42) * w_rock;
		tex_ao  += w_rock;
	}
	// 4. Crisp Sparkling Alpine Snow & Glacier Ice
	if (w_snow > 0.01) {
		float snow_grain = 0.94 + 0.06 * sin(wp_xz.x * 11.0 + wp_xz.y * 9.5);
		vec3 snow_col = mix(vec3(0.76, 0.87, 0.98), vec3(0.95, 0.97, 1.00), smoothstep(0.55, 0.95, v_world_nrm.y)) * snow_grain;
		albedo  += snow_col * w_snow;
		nrm_map += vec3(0.5, 0.5, 1.0) * w_snow;
		rough   += 0.34 * w_snow;
		tex_ao  += w_snow;
	}
	// 5. Golden Wind-Rippled Desert & Beach Sand
	if (w_sand > 0.01) {
		float ripple = 0.5 + 0.5 * sin(wp_xz.x * 6.5 + wp_xz.y * 3.8 + 0.8 * sin(wp_xz.y * 2.2));
		vec3 sand_col = mix(vec3(0.76, 0.60, 0.34), vec3(0.92, 0.78, 0.48), ripple * 0.55 + macro_var * 0.45);
		albedo  += sand_col * w_sand;
		nrm_map += normalize(vec3(0.5 + (ripple - 0.5) * 0.14, 0.5 + (ripple - 0.5) * 0.08, 1.0)) * w_sand;
		rough   += 0.76 * w_sand;
		tex_ao  += w_sand;
	}
	// 6. Dark-Teal Misty Swamp Mud & Moss
	if (w_swamp > 0.01) {
		vec3 sw_raw = texture(forest_albedo, uv_f * 1.15).rgb;
		vec3 sw_col = sw_raw * vec3(0.28, 0.38, 0.32) * mix(0.82, 1.12, macro_var);
		albedo  += sw_col * w_swamp;
		nrm_map += texture(forest_normal, uv_f * 1.15).rgb * w_swamp;
		rough   += 0.36 * w_swamp;
		tex_ao  += 0.82 * w_swamp;
	}
	// 7. Sunlit Golden Wheat Farmland Soil
	if (w_wheat > 0.01) {
		vec3 wh_raw = texture(grass_albedo, uv_g).rgb;
		float wh_l = max(dot(wh_raw, vec3(0.3, 0.59, 0.11)), 0.08);
		vec3 wh_col = vec3(wh_l * 1.15, wh_l * 0.90, wh_l * 0.38) * mix(0.90, 1.10, macro_var);
		albedo  += wh_col * w_wheat;
		nrm_map += texture(grass_normal, uv_g).rgb * w_wheat;
		rough   += 0.84 * w_wheat;
		tex_ao  += w_wheat;
	}
	// 8. 2K Crystal Pond / Coastal Pebbles
	if (w_pebble > 0.01) {
		vec3 p_arm = texture(pebble_arm, uv_p).rgb;
		albedo  += texture(pebble_albedo, uv_p).rgb * vec3(0.94, 0.92, 0.88) * w_pebble;
		nrm_map += texture(pebble_normal, uv_p).rgb * w_pebble;
		rough   += p_arm.g * w_pebble;
		tex_ao  += p_arm.r * w_pebble;
	}
	nrm_map = normalize(max(nrm_map, vec3(0.0001)));

	// Wet shoreline darkening & crystal underwater caustics!
	float dist_above_water = v_world_pos.y - water_level;
	float wet = 1.0 - smoothstep(-0.02, 0.18, dist_above_water);
	albedo *= mix(1.0, 0.54, wet);
	rough = mix(rough, 0.16, wet * 0.88);

	float submerged = smoothstep(0.02, -0.06, dist_above_water) * (1.0 - w_swamp);
	if (submerged > 0.01) {
		float caust = fast_caustics(wp_xz, TIME);
		float shallow_fade = smoothstep(-1.35, -0.05, dist_above_water);
		albedo += vec3(0.95, 0.92, 0.68) * caust * submerged * shallow_fade * 0.72;
	}

	vec3 final_albedo = albedo * mix(0.84, 1.04, COLOR.a) * mix(0.72, 1.0, tex_ao);
	vec3 emit = vec3(0.0);

	// 5x5 Hex Grid & Click-Selected Hex Highlight
	if (hex_grid_alpha > 0.001 || selected_hex_qr.x > -10.0) {
		vec3 hg = eval_hex_grid(wp_xz);
		if (hg.y > 0.5) {
			if (hex_grid_alpha > 0.001 && hg.x > 0.01) {
				vec3 grid_col = vec3(0.98, 0.93, 0.76);
				final_albedo = mix(final_albedo, grid_col, hg.x * hex_grid_alpha * 0.85);
				emit += grid_col * hg.x * hex_grid_alpha * 0.25;
			}
			if (hg.z > 0.01) {
				vec3 sel_col = vec3(1.00, 0.86, 0.34);
				final_albedo = mix(final_albedo, sel_col, hg.z * 0.90);
				emit += sel_col * hg.z * 0.85;
			}
		}
	}

	ALBEDO = final_albedo;
	EMISSION = emit;
	NORMAL_MAP = nrm_map;
	NORMAL_MAP_DEPTH = normal_strength;
	ROUGHNESS = clamp(rough, 0.14, 0.96);
	AO = clamp(tex_ao * COLOR.a, 0.30, 1.0);
	METALLIC = 0.0;
	SPECULAR = mix(0.38, 0.82, wet);
}
