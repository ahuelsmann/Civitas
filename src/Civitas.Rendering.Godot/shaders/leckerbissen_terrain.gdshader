shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #115 — "Grafischer Leckerbissen" 5x5 Living Miniature-Worlds Terrain Shader
// - Rich saturated emerald/humus/ochre/slate-granite PBR palette (ZERO washed-out beige!)
// - Eroded 2K triplanar granite peaks with vertex ridge highlights & cavity-nested snow fingers
// - World-space drifting fBM cloud shadows synchronized with Ocean & Foliage
// - Animated underwater Voronoi caustics on shallow bays & riverbeds
// - Subtle land-only [G] Hex Grid overlay fading smoothly over water & steep cliffs

uniform sampler2D splat_a   : filter_linear, repeat_disable; // R=Grass, G=ForestHumus, B=GraniteRock, A=SnowIce
uniform sampler2D splat_b   : filter_linear, repeat_disable; // R=GoldenSand, G=SwampMud, B=WheatLoam, A=RiverPebble
uniform sampler2D coast_sdf : filter_linear, repeat_disable; // R=coast_sdf, G=water_depth, B=river_mask, A=land_mask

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

uniform vec2 terrain_min = vec2(-24.0, -21.0);
uniform vec2 terrain_max = vec2(24.0, 21.0);

uniform float water_level = 0.0;
uniform float normal_strength = 1.24;
uniform float hex_grid_alpha : hint_range(0.0, 1.0) = 0.24;
uniform float hex_radius = 3.20;
uniform vec2 hex_offset = vec2(12.470766, 9.60);
uniform vec2 board_size = vec2(12.0, 12.0);
uniform vec2 selected_hex_qr = vec2(-99.0, -99.0);

// Driven by C# AtmosphereProfile & WaterStyleProfile
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.28;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.35;
uniform float caustics_intensity : hint_range(0.0, 1.5) = 0.55;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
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

float fbm_cloud(vec2 p) {
	float v = 0.0;
	v += 0.55 * vnoise(p);
	v += 0.30 * vnoise(p * 2.07 + vec2(5.2, 1.3));
	v += 0.15 * vnoise(p * 4.13 - vec2(2.8, 7.1));
	return v;
}

float voronoi_caustics(vec2 p, float t) {
	vec2 p1 = p * 1.45 + vec2(t * 0.42, -t * 0.30);
	vec2 p2 = p * 2.15 + vec2(-t * 0.34, t * 0.46);
	float w1 = abs(sin(p1.x + sin(p1.y * 1.3 + t * 0.85)) + cos(p1.y + cos(p1.x * 1.1 - t * 0.65)));
	float w2 = abs(sin(p2.x - cos(p2.y * 1.2 - t * 0.75)) + cos(p2.y + sin(p2.x * 1.4 + t * 0.55)));
	float c1 = pow(clamp(1.0 - w1 * 0.58, 0.0, 1.0), 3.0);
	float c2 = pow(clamp(1.0 - w2 * 0.58, 0.0, 1.0), 2.8);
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
	float q_oddr = rq + floor(rrr * 0.5);
	float in_board = (q_oddr >= -0.1 && q_oddr <= board_size.x - 0.9 && rrr >= -0.1 && rrr <= board_size.y - 0.9) ? 1.0 : 0.0;
	if (in_board < 0.5) {
		return vec3(0.0);
	}
	vec2 center = vec2(r * 1.7320508 * (rq + rrr * 0.5), r * 1.5 * rrr);
	vec2 d = abs(p - center);
	float hex_d = max(d.x, d.x * 0.5 + d.y * 0.8660254) / (r * 0.8660254);
	float border = smoothstep(0.972, 0.994, hex_d);
	float sel = (abs(q_oddr - selected_hex_qr.x) < 0.25 && abs(rrr - selected_hex_qr.y) < 0.25) ? 1.0 : 0.0;
	float sel_ring = sel * smoothstep(0.915, 0.972, hex_d);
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
	vec4 cs = texture(coast_sdf, splat_uv);

	float w_grass  = sa.r;
	float w_forest = sa.g;
	float w_rock   = sa.b;
	float w_snow   = sa.a;
	float w_sand   = sb.r;
	float w_swamp  = sb.g;
	float w_wheat  = sb.b;
	float w_pebble = sb.a;

	// Steep alpine slopes expose 2K chiseled dark granite, while cavity couloirs (COLOR.g) hold snow fingers!
	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	float couloir_snow_hold = clamp(COLOR.g * 0.85, 0.0, 0.72);
	float cliff_rock = smoothstep(0.20, 0.42, slope) * (1.0 - smoothstep(3.10, 4.10, v_world_pos.y) * 0.45) * (1.0 - couloir_snow_hold * 0.45);
	w_rock = max(w_rock, cliff_rock * 1.65);

	float w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 0.0001);
	w_grass  /= w_sum; w_forest /= w_sum; w_rock   /= w_sum; w_snow   /= w_sum;
	w_sand   /= w_sum; w_swamp  /= w_sum; w_wheat  /= w_sum; w_pebble /= w_sum;

	float macro_var = 0.5 + 0.5 * sin(wp_xz.x * 0.38 + wp_xz.y * 0.33);
	vec2 uv_g = wp_xz * 0.68;
	vec2 uv_f = wp_xz * 0.72;
	vec2 uv_p = wp_xz * 1.15;

	vec3 albedo = vec3(0.0);
	vec3 nrm_map = vec3(0.0);
	float rough = 0.0;
	float tex_ao = 0.0;

	// 1. Deep Lush Emerald Meadow Grass
	if (w_grass > 0.01) {
		vec3 g_raw = texture(grass_albedo, uv_g).rgb;
		float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.08);
		vec3 g_emerald = mix(g_raw, vec3(g_luma * 0.22, g_luma * 0.94, g_luma * 0.15), 0.86);
		albedo  += g_emerald * mix(0.84, 1.14, macro_var) * w_grass;
		nrm_map += texture(grass_normal, uv_g).rgb * w_grass;
		rough   += texture(grass_rough, uv_g).r * w_grass;
		tex_ao  += w_grass;
	}
	// 2. Rich Dark Woodland / Jungle Humus & Moss
	if (w_forest > 0.01) {
		vec3 f_col = texture(forest_albedo, uv_f).rgb * vec3(0.32, 0.52, 0.24) * mix(0.80, 1.10, macro_var);
		vec3 f_arm = texture(forest_arm, uv_f).rgb;
		albedo  += f_col * w_forest;
		nrm_map += texture(forest_normal, uv_f).rgb * w_forest;
		rough   += f_arm.g * w_forest;
		tex_ao  += f_arm.r * w_forest;
	}
	// 3. 2K Triplanar Dark Slate-Bronze Alpine Granite (warm terracotta on eastern Rocky Mesa!)
	if (w_rock > 0.01) {
		vec3 r_raw = sample_triplanar_rgb(rock_albedo, v_world_pos, v_world_nrm, 0.48);
		float mesa_t = smoothstep(7.5, 11.2, wp_xz.x) * smoothstep(-8.2, -5.2, wp_xz.y) * smoothstep(-0.8, -3.6, wp_xz.y);
		vec3 alpine_granite = vec3(0.30, 0.33, 0.38) * mix(0.86, 1.18, COLOR.r);
		vec3 mesa_terracotta = vec3(0.84, 0.46, 0.25);
		vec3 rock_tint = mix(alpine_granite, mesa_terracotta, mesa_t);
		albedo  += r_raw * rock_tint * w_rock;
		nrm_map += sample_triplanar_rgb(rock_normal, v_world_pos, v_world_nrm, 0.48) * w_rock;
		rough   += sample_triplanar_r(rock_rough, v_world_pos, v_world_nrm, 0.48) * w_rock;
		tex_ao  += w_rock;
	}
	// 4. Crisp Sparkling Alpine Snow & Glacier Ice
	if (w_snow > 0.01) {
		float snow_grain = 0.94 + 0.06 * sin(wp_xz.x * 11.5 + wp_xz.y * 9.5);
		vec3 snow_col = mix(vec3(0.72, 0.84, 0.96), vec3(0.95, 0.97, 1.00), smoothstep(0.52, 0.92, v_world_nrm.y)) * snow_grain;
		albedo  += snow_col * w_snow;
		nrm_map += vec3(0.5, 0.5, 1.0) * w_snow;
		rough   += 0.32 * w_snow;
		tex_ao  += w_snow;
	}
	// 5. Warm Sunlit Golden-Ochre Desert Dunes & Beaches (NOT pale washed-out cream!)
	if (w_sand > 0.01) {
		float ripple = 0.5 + 0.5 * sin(wp_xz.x * 6.8 + wp_xz.y * 4.1 + 0.85 * sin(wp_xz.y * 2.4));
		vec3 sand_col = mix(vec3(0.68, 0.47, 0.20), vec3(0.86, 0.66, 0.32), ripple * 0.55 + macro_var * 0.45);
		albedo  += sand_col * w_sand;
		nrm_map += normalize(vec3(0.5 + (ripple - 0.5) * 0.16, 0.5 + (ripple - 0.5) * 0.10, 1.0)) * w_sand;
		rough   += 0.74 * w_sand;
		tex_ao  += w_sand;
	}
	// 6. Dark-Teal Misty Swamp Mud & Moss
	if (w_swamp > 0.01) {
		vec3 sw_raw = texture(forest_albedo, uv_f * 1.15).rgb;
		vec3 sw_col = sw_raw * vec3(0.22, 0.33, 0.28) * mix(0.82, 1.12, macro_var);
		albedo  += sw_col * w_swamp;
		nrm_map += texture(forest_normal, uv_f * 1.15).rgb * w_swamp;
		rough   += 0.32 * w_swamp;
		tex_ao  += 0.80 * w_swamp;
	}
	// 7. Rich Warm Golden Wheat Farmland Loam
	if (w_wheat > 0.01) {
		vec3 wh_raw = texture(grass_albedo, uv_g).rgb;
		float wh_l = max(dot(wh_raw, vec3(0.3, 0.59, 0.11)), 0.08);
		vec3 wh_col = vec3(wh_l * 1.08, wh_l * 0.78, wh_l * 0.28) * mix(0.88, 1.10, macro_var);
		albedo  += wh_col * w_wheat;
		nrm_map += texture(grass_normal, uv_g).rgb * w_wheat;
		rough   += 0.82 * w_wheat;
		tex_ao  += w_wheat;
	}
	// 8. 2K Wet River & Coastal Pebbles
	if (w_pebble > 0.01) {
		vec3 p_arm = texture(pebble_arm, uv_p).rgb;
		albedo  += texture(pebble_albedo, uv_p).rgb * vec3(0.86, 0.82, 0.76) * w_pebble;
		nrm_map += texture(pebble_normal, uv_p).rgb * w_pebble;
		rough   += p_arm.g * w_pebble;
		tex_ao  += p_arm.r * w_pebble;
	}
	nrm_map = normalize(max(nrm_map, vec3(0.0001)));

	// Wet shoreline & riverbank darkening + animated Voronoi underwater caustics
	float dist_above_water = v_world_pos.y - water_level;
	float wet = 1.0 - smoothstep(-0.02, 0.22, dist_above_water);
	albedo *= mix(1.0, 0.48, wet);
	rough = mix(rough, 0.14, wet * 0.90);

	float submerged = smoothstep(0.02, -0.05, dist_above_water) * (1.0 - w_swamp);
	if (submerged > 0.01 && caustics_intensity > 0.01) {
		float caust = voronoi_caustics(wp_xz * 1.85 + vec2(TIME * 0.16, -TIME * 0.12), TIME);
		float shallow_fade = smoothstep(-1.45, -0.04, dist_above_water);
		albedo += vec3(0.88, 0.94, 0.74) * caust * submerged * shallow_fade * caustics_intensity * 0.90;
	}

	// Pillar 5: Drifting world-space fBM cloud shadows!
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cloud_uv = wp_xz * 0.075 + vec2(TIME * cloud_drift_speed * 0.18, TIME * cloud_drift_speed * 0.11);
		float cn = fbm_cloud(cloud_uv);
		float shadow_mask = smoothstep(0.46, 0.74, cn);
		cloud_shade = 1.0 - shadow_mask * cloud_shadow_opacity;
	}

	vec3 final_albedo = albedo * mix(0.76, 1.06, COLOR.a) * mix(0.70, 1.0, tex_ao) * cloud_shade;
	vec3 emit = vec3(0.0);

	// Pillar 1: Crisp, subtle [G] Hex Grid overlay on LAND ONLY (fades smoothly over water & steep cliffs!)
	if (hex_grid_alpha > 0.001 || selected_hex_qr.x > -10.0) {
		vec3 hg = eval_hex_grid(wp_xz);
		if (hg.y > 0.5) {
			float land_fade = smoothstep(0.06, 0.30, dist_above_water) * smoothstep(0.32, 0.65, cs.a);
			float cliff_fade = 1.0 - smoothstep(0.30, 0.56, slope);
			float grid_vis = land_fade * cliff_fade;
			if (hex_grid_alpha > 0.001 && hg.x > 0.01 && grid_vis > 0.01) {
				vec3 grid_col = vec3(0.98, 0.94, 0.80);
				final_albedo = mix(final_albedo, grid_col, hg.x * hex_grid_alpha * grid_vis * 0.82);
				emit += grid_col * hg.x * hex_grid_alpha * grid_vis * 0.18;
			}
			if (hg.z > 0.01) {
				vec3 sel_col = vec3(1.00, 0.86, 0.32);
				final_albedo = mix(final_albedo, sel_col, hg.z * 0.90 * max(land_fade, 0.35));
				emit += sel_col * hg.z * 0.85 * max(land_fade, 0.35);
			}
		}
	}

	ALBEDO = final_albedo;
	EMISSION = emit;
	NORMAL_MAP = nrm_map;
	NORMAL_MAP_DEPTH = normal_strength;
	ROUGHNESS = clamp(rough, 0.14, 0.96);
	AO = clamp(tex_ao * COLOR.a, 0.28, 1.0);
	METALLIC = 0.0;
	SPECULAR = mix(0.38, 0.84, wet);
}
