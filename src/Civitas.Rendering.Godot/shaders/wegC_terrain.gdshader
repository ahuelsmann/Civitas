shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #115 + #124 + #120 — Painterly Watercolor / Gouache Terrain Shader
// - Multi-octave domain-warped painterly brush strokes + gouache pigment edge-darkening
// - Coherent drifting cloud shadows with Soft Focus & Settlement Clear-Mask (#124-1)
// - Subtle non-blinding snow subsurface backlight (#124-4)
// - Distance-only Painterly Aerial Perspective, zero foreground milkiness (#124-6)
// - 4 Seasons terrain grass tint, frost dusting & dynamic alpine snowline (#120)

uniform sampler2D splat_a   : filter_linear, repeat_disable; // R=Grass, G=ForestHumus, B=GraniteRock, A=SnowIce
uniform sampler2D splat_b   : filter_linear, repeat_disable; // R=GoldenSand, G=SwampMud, B=WheatLoam, A=RiverPebble
uniform sampler2D coast_sdf : filter_linear, repeat_disable; // R=coast_sdf, G=water_depth, B=river_mask, A=land_mask

uniform vec2 terrain_min = vec2(-76.0, -66.0);
uniform vec2 terrain_max = vec2(76.0, 66.0);

uniform float water_level = 0.0;
uniform float hex_grid_alpha : hint_range(0.0, 1.0) = 0.0;
uniform float hex_radius = 3.20;
uniform vec2 hex_offset = vec2(65.125113, 55.20);
uniform vec2 board_size = vec2(24.0, 24.0);
uniform vec2 selected_hex_qr = vec2(-99.0, -99.0);

uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;
uniform vec2 cloud_shadow_offset = vec2(0.0, 0.0);
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4]; // xy=world xz, z=radius, w=enabled (>0.5)

uniform vec3 aerial_color : source_color = vec3(0.46, 0.62, 0.82);
uniform float aerial_strength : hint_range(0.0, 0.65) = 0.0;

uniform vec3 season_grass_tint : source_color = vec3(1.0, 1.0, 1.0);
uniform float season_snow_shift : hint_range(-2.5, 2.5) = 0.0;
uniform float season_frost_mix : hint_range(0.0, 1.0) = 0.0;

uniform float caustics_intensity : hint_range(0.0, 1.5) = 0.42;
uniform float exoplanet_mix : hint_range(0.0, 1.0) = 0.0;
uniform float painted_wheat_enabled : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D wheat_field_mask : filter_linear, repeat_disable, hint_default_black;
uniform float mars_mix : hint_range(0.0, 1.0) = 0.0;
uniform float moon_mix : hint_range(0.0, 1.0) = 0.0;
uniform float europa_mix : hint_range(0.0, 1.0) = 0.0;
uniform float titan_mix : hint_range(0.0, 1.0) = 0.0;
uniform vec3 exo_tint_a : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 exo_tint_b : source_color = vec3(1.0, 1.0, 1.0);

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

float fbm_soft(vec2 p) {
	return 0.54 * vnoise(p) + 0.30 * vnoise(p * 2.07 + vec2(4.7, 1.9)) + 0.16 * vnoise(p * 4.18 - vec2(2.3, 6.4));
}

float eval_clear_mask(vec2 wp_xz) {
	float m = smoothstep(clear_radius * 0.55, clear_radius * 1.45, length(wp_xz - clear_focus_xz));
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 4.0);
			float sm = smoothstep(r * 0.55, r * 1.45, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, sm);
		}
	}
	return m;
}

float voronoi_caustics(vec2 p, float t) {
	// Fast dual-layer counter-scrolling cellular Voronoi ridge caustics (iGPU-friendly)
	vec2 p1 = p * 1.45 + vec2(t * 0.24, -t * 0.18);
	vec2 p2 = p * 2.05 + vec2(-t * 0.20, t * 0.27);
	vec2 i1 = floor(p1);
	vec2 f1 = fract(p1);
	vec2 i2 = floor(p2);
	vec2 f2 = fract(p2);
	float d1 = 1.0;
	float d2 = 1.0;
	for (int y = 0; y <= 1; y++) {
		for (int x = 0; x <= 1; x++) {
			vec2 g = vec2(float(x), float(y));
			float h1 = hash21(i1 + g);
			vec2 o1 = 0.5 + 0.38 * sin(t * 0.65 + 6.2831 * vec2(h1, fract(h1 * 17.3)));
			d1 = min(d1, length(g + o1 - f1 - 0.5));
			float h2 = hash21(i2 + g + vec2(19.7, 7.3));
			vec2 o2 = 0.5 + 0.38 * sin(-t * 0.55 + 6.2831 * vec2(h2, fract(h2 * 13.7)));
			d2 = min(d2, length(g + o2 - f2 - 0.5));
		}
	}
	float ridge1 = pow(clamp(d1 * 1.15, 0.0, 1.0), 2.8);
	float ridge2 = pow(clamp(d2 * 1.15, 0.0, 1.0), 2.6);
	return clamp((ridge1 * 0.58 + ridge2 * 0.54) * 1.30, 0.0, 1.0);
}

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
	float border = smoothstep(0.974, 0.995, hex_d);
	float sel = (abs(q_oddr - selected_hex_qr.x) < 0.25 && abs(rrr - selected_hex_qr.y) < 0.25) ? 1.0 : 0.0;
	float sel_ring = sel * smoothstep(0.915, 0.974, hex_d);
	return vec3(border, in_board, sel_ring);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;
	vec3 wn = normalize(v_world_nrm);
	vec2 splat_uv = clamp((wp_xz - terrain_min) / (terrain_max - terrain_min), vec2(0.001), vec2(0.999));

	// Crisp domain-warped watercolor bleed across biome boundaries (stays sharp even on 160x90 worlds!)
	float warp_a = fbm_soft(wp_xz * 0.22 + vec2(1.4, -2.1));
	float warp_b = fbm_soft(wp_xz * 0.22 + vec2(-3.2, 4.7));
	vec2 bleed_uv = clamp(splat_uv + (vec2(warp_a, warp_b) - 0.5) * 0.0045, vec2(0.001), vec2(0.999));

	vec4 sa = texture(splat_a, bleed_uv);
	vec4 sb = texture(splat_b, bleed_uv);
	vec4 cs = texture(coast_sdf, splat_uv);

	float w_grass  = sa.r;
	float w_forest = sa.g;
	float w_rock   = sa.b;
	float w_snow   = sa.a;
	float w_sand   = sb.r;
	float w_swamp  = sb.g;
	float w_wheat  = sb.b;
	float w_pebble = sb.a;

	// Strong slope-driven stratified cliff exposure (> 28 deg -> slope > 0.12)
	float slope = 1.0 - clamp(wn.y, 0.0, 1.0);
	float couloir_snow_hold = clamp(COLOR.g * 0.85, 0.0, 0.72);
	float cliff_rock = smoothstep(0.12, 0.34, slope) * (1.0 - smoothstep(2.90, 4.20, v_world_pos.y) * 0.45) * (1.0 - couloir_snow_hold * 0.45);
	w_rock = max(w_rock, cliff_rock * 2.15);

	float w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 0.0001);
	w_grass  /= w_sum; w_forest /= w_sum; w_rock   /= w_sum; w_snow   /= w_sum;
	w_sand   /= w_sum; w_swamp  /= w_sum; w_wheat  /= w_sum; w_pebble /= w_sum;

	// Soft, isotropic organic watercolor/gouache washes (zero parallel weave or groove stripes!)
	vec2 stroke_warp = vec2(warp_a - 0.5, warp_b - 0.5) * 3.8;
	float stroke_broad = fbm_soft((wp_xz + stroke_warp) * 0.22 + vec2(3.1, -1.7));
	float stroke_med = fbm_soft((wp_xz - stroke_warp * 0.45) * 0.52 + vec2(-1.8, 4.2));
	float granulation = vnoise(wp_xz * 3.6 + stroke_warp * 0.45) * 0.65 + vnoise(wp_xz * 8.2 - stroke_warp * 0.25) * 0.35;
	float ao_v = clamp(COLOR.a, 0.24, 1.0);
	// Expressive isotropic cold-pressed watercolor paper grain (clean in sunlit highlights, tactile in shadows)
	float shadow_grain_w = clamp(1.0 - smoothstep(0.45, 0.92, wn.y * ao_v), 0.16, 0.82);
	float paper_tooth = mix(1.0, 0.90 + 0.20 * granulation, shadow_grain_w);

	float wash_field = clamp(stroke_broad * 0.66 + stroke_med * 0.34, 0.0, 1.0);
	float wash_edge = 1.0 - abs(wash_field - 0.5) * 2.0;

	// Bold wet-on-wet watercolor pigment edge bloom & ink-like contour pooling along biome & ridge transitions
	float max_w = max(max(max(w_grass, w_forest), max(w_rock, w_snow)), max(max(w_sand, w_swamp), max(w_wheat, w_pebble)));
	float biome_border = clamp(4.0 * max_w * (1.0 - max_w), 0.0, 1.0) * (1.0 - mars_mix);
	float ridge_contour = smoothstep(0.18, 0.44, slope) * (1.0 - smoothstep(0.52, 0.78, slope)) * (1.0 - mars_mix);
	float pigment_pool = (1.0 - mix(0.13, 0.04, mars_mix) * smoothstep(0.50, 0.92, wash_edge))
		* (1.0 - 0.24 * biome_border * (0.48 + 0.52 * wash_edge))
		* (1.0 - 0.18 * ridge_contour);

	// Bolder, more luminous warm-gamboge vs cool-cerulean painterly watercolor wash separation!
	vec3 pig_cool = mix(vec3(0.68, 0.84, 1.20), vec3(0.72, 0.84, 1.22), exoplanet_mix);
	vec3 pig_warm = mix(vec3(1.26, 1.10, 0.78), vec3(1.20, 0.94, 1.10), exoplanet_mix);
	pig_cool = mix(pig_cool, vec3(0.92, 0.78, 0.90), mars_mix);
	pig_warm = mix(pig_warm, vec3(1.17, 0.96, 0.78), mars_mix);
	vec3 pigment_wash = mix(pig_cool, pig_warm, smoothstep(0.14, 0.86, wash_field)) * pigment_pool * paper_tooth;

	vec3 albedo = vec3(0.0);
	float rough = 0.0;

	// 1. Meadows (VIVID Humankind 2 / Civ 7 storybook emerald -> sunlit golden-chartreuse watercolor harmony!)
	if (w_grass > 0.005) {
		vec3 grass_cool = mix(vec3(0.082, 0.315, 0.125), vec3(0.048, 0.235, 0.245), exoplanet_mix);
		vec3 grass_mid  = mix(vec3(0.240, 0.485, 0.125), vec3(0.125, 0.375, 0.335), exoplanet_mix);
		vec3 grass_warm = mix(vec3(0.560, 0.575, 0.140), vec3(0.285, 0.415, 0.395), exoplanet_mix);
		float close_tuft = vnoise(wp_xz * 2.15 + stroke_warp * 0.30) * 0.60 + vnoise(wp_xz * 5.40 - stroke_warp * 0.20) * 0.40;
		float meadow_dapple = smoothstep(0.18, 0.84, close_tuft);
		vec3 g_col = mix(grass_cool, grass_mid, smoothstep(0.14, 0.52, wash_field));
		g_col = mix(g_col, grass_warm, smoothstep(0.48, 0.86, stroke_broad * 0.55 + warp_a * 0.25 + meadow_dapple * 0.20));
		g_col *= mix(0.82, 1.15, meadow_dapple);
		// Warm golden-sand shoreline rim right along sea level (0.0..0.34m)
		float shore_sand = smoothstep(0.34, 0.04, v_world_pos.y) * (1.0 - smoothstep(0.16, 0.35, slope)) * (1.0 - mars_mix);
		vec3 warm_beach = vec3(0.86, 0.74, 0.48) * (0.92 + 0.16 * granulation);
		g_col = mix(g_col, warm_beach, shore_sand * 0.76);
		albedo += g_col * season_grass_tint * pigment_wash * w_grass;
		rough  += 0.86 * w_grass;
	}
	// 2. Forest floor (rich velvety deep-emerald woodland blanket anchoring bold canopies!)
	if (w_forest > 0.005) {
		vec3 for_deep = mix(vec3(0.028, 0.115, 0.062), vec3(0.075, 0.052, 0.165), exoplanet_mix);
		vec3 for_moss = mix(vec3(0.075, 0.225, 0.082), vec3(0.145, 0.115, 0.255), exoplanet_mix);
		vec3 for_dapple = mix(vec3(0.185, 0.345, 0.105), vec3(0.215, 0.195, 0.340), exoplanet_mix);
		float canopy_dapple = vnoise(wp_xz * 1.35 + stroke_warp * 0.35);
		vec3 f_col = mix(for_deep, for_moss, smoothstep(0.18, 0.62, wash_field));
		f_col = mix(f_col, for_dapple, smoothstep(0.58, 0.88, stroke_med * 0.6 + canopy_dapple * 0.4));
		f_col *= mix(0.76, 1.06, smoothstep(0.22, 0.78, canopy_dapple));
		albedo += f_col * mix(vec3(1.0), season_grass_tint, 0.68) * pigment_wash * w_forest;
		rough  += 0.92 * w_forest;
	}
	// 3. Stratified Cliff Geology
	if (w_rock > 0.005) {
		float mesa_t = clamp(COLOR.b, 0.0, 1.0);
		vec2 side_uv = (abs(wn.x) > abs(wn.z)) ? v_world_pos.zy : v_world_pos.xy;
		float flute = vnoise(vec2(side_uv.x * 2.6 + warp_a * 1.6, side_uv.y * 0.55));
		float crack = abs(vnoise(side_uv * vec2(3.8, 1.15) + vec2(warp_b * 1.8, 0.0)) - 0.5) * 2.0;
		float strata_major = 0.5 + 0.5 * sin(v_world_pos.y * 5.4 + warp_a * 3.0 + flute * 1.3);
		float strata_fine  = 0.5 + 0.5 * sin(v_world_pos.y * 13.5 + flute * 2.0);
		float steep_cliff = smoothstep(0.14, 0.44, slope);

		vec3 slate_dark = mix(vec3(0.072, 0.074, 0.118), vec3(0.085, 0.068, 0.195), exoplanet_mix);
		vec3 slate_mid  = mix(vec3(0.235, 0.210, 0.215), vec3(0.225, 0.195, 0.345), exoplanet_mix);
		vec3 ochre_band = mix(vec3(0.425, 0.295, 0.190), vec3(0.390, 0.235, 0.380), exoplanet_mix);
		vec3 alpine_stone = mix(slate_dark, slate_mid, clamp(flute * 0.48 + strata_major * 0.32 + COLOR.r * 0.28 - (1.0 - crack) * 0.18, 0.0, 1.0));
		alpine_stone = mix(alpine_stone, ochre_band, smoothstep(0.56, 0.84, strata_fine) * steep_cliff * 0.44);
		float snow_ledge = smoothstep(1.35 + season_snow_shift, 2.85 + season_snow_shift, v_world_pos.y) * smoothstep(0.46, 0.76, wn.y) * (0.50 + 0.50 * strata_major) * (1.0 - mars_mix);
		vec3 frost_col = mix(vec3(0.86, 0.90, 0.98), vec3(0.60, 0.90, 0.99), exoplanet_mix);
		alpine_stone = mix(alpine_stone, frost_col, clamp(snow_ledge * 0.72, 0.0, 0.80));

		vec3 mesa_dark  = mix(vec3(0.255, 0.082, 0.044), vec3(0.260, 0.088, 0.180), exoplanet_mix);
		vec3 mesa_mid   = mix(vec3(0.525, 0.215, 0.102), vec3(0.520, 0.210, 0.315), exoplanet_mix);
		vec3 mesa_ochre = mix(vec3(0.745, 0.455, 0.205), vec3(0.720, 0.395, 0.420), exoplanet_mix);
		vec3 mesa_stone = mix(mesa_dark, mesa_mid, clamp(strata_major * 0.52 + flute * 0.34 - (1.0 - crack) * 0.16, 0.0, 1.0));
		mesa_stone = mix(mesa_stone, mesa_ochre, smoothstep(0.58, 0.86, strata_fine) * steep_cliff * 0.50);

		vec3 mars_basalt = mix(vec3(0.18, 0.09, 0.07), vec3(0.38, 0.16, 0.10), clamp(flute * 0.5 + strata_major * 0.5, 0.0, 1.0));
		vec3 mars_rock = mix(mars_basalt, mesa_stone, clamp(mesa_t * 0.85 + 0.30, 0.0, 1.0));
		vec3 final_rock = mix(mix(alpine_stone, mesa_stone, mesa_t), mars_rock, mars_mix);
		albedo += final_rock * pigment_wash * w_rock;
		rough  += 0.88 * w_rock;
	}
	// 4. Crisp Luminous Snow with wind-sculpted snowdrifts & alpine granite ridge detail (ZERO blurry white sheet!)
	if (w_snow > 0.005) {
		vec3 snow_shadow = mix(vec3(0.40, 0.54, 0.80), vec3(0.22, 0.58, 0.86), exoplanet_mix);
		vec3 snow_sun    = mix(vec3(0.95, 0.96, 1.00), vec3(0.76, 0.96, 1.00), exoplanet_mix);
		snow_shadow = mix(snow_shadow, vec3(0.64, 0.46, 0.48), mars_mix);
		snow_sun = mix(snow_sun, vec3(0.93, 0.87, 0.84), mars_mix);
		float drift_n = fbm_soft(wp_xz * 0.85 + stroke_warp * 0.35) * 0.62 + vnoise(wp_xz * 2.85 - stroke_warp * 0.20) * 0.38;
		vec3 s_col = mix(snow_shadow, snow_sun, smoothstep(0.22, 0.74, wn.y + (drift_n - 0.5) * 0.24)) * (0.91 + 0.14 * drift_n);
		if (mars_mix > 0.5) {
			float crust_n = fbm_soft(wp_xz * 0.42 + vec2(2.7, -1.9)) * 0.62 + vnoise(wp_xz * 1.45 - vec2(1.1, 3.3)) * 0.38;
			float rock_poke = smoothstep(0.48, 0.78, crust_n + slope * 1.15);
			vec3 polar_basalt = mix(vec3(0.32, 0.14, 0.09), vec3(0.54, 0.27, 0.15), wash_field) * pigment_wash;
			s_col = mix(s_col, polar_basalt, rock_poke * 0.72);
		} else {
			// Crisp exposed granite ridges on steep snowy slopes so Rockies/Andes/Alps stay sharp up close!
			float alpine_poke = smoothstep(0.54, 0.82, drift_n * 0.55 + slope * 1.45);
			vec3 granite_ridge = mix(vec3(0.18, 0.21, 0.28), vec3(0.36, 0.38, 0.44), drift_n) * pigment_wash;
			s_col = mix(s_col, granite_ridge, alpine_poke * 0.62);
		}
		albedo += s_col * w_snow;
		rough  += mix(0.48, 0.74, mars_mix) * w_snow;
	}
	// 5. Warm Peachy-Terracotta Sahara & Arabia Dunes (Civ 7 / Humankind sunlit desert glow!)
	if (w_sand > 0.005) {
		float dune_drift = fbm_soft(wp_xz * 0.28 + stroke_warp * 0.45 + vec2(4.2, -3.1));
		float sand_ripple = 0.5 + 0.5 * sin(wp_xz.x * 2.1 + wp_xz.y * 1.2 + dune_drift * 5.2);
		vec3 sand_a = mix(vec3(0.765, 0.465, 0.225), vec3(0.520, 0.245, 0.265), exoplanet_mix);
		vec3 sand_b = mix(vec3(0.965, 0.775, 0.455), vec3(0.785, 0.465, 0.415), exoplanet_mix);
		sand_a = mix(sand_a, vec3(0.465, 0.185, 0.092), mars_mix);
		sand_b = mix(sand_b, vec3(0.765, 0.385, 0.195), mars_mix);
		vec3 sand_col = mix(sand_a, sand_b, dune_drift * 0.32 + wash_field * 0.52 + sand_ripple * 0.16) * (0.93 + 0.14 * granulation) * pigment_wash;
		albedo += sand_col * w_sand;
		rough  += 0.84 * w_sand;
	}
	// 6. Marsh (Humankind marshy teal-green wetland pools)
	if (w_swamp > 0.005) {
		vec3 sw_a = mix(vec3(0.062, 0.162, 0.162), vec3(0.082, 0.072, 0.215), exoplanet_mix);
		vec3 sw_b = mix(vec3(0.118, 0.258, 0.232), vec3(0.145, 0.165, 0.325), exoplanet_mix);
		albedo += mix(sw_a, sw_b, wash_field) * pigment_wash * w_swamp;
		rough  += 0.62 * w_swamp;
	}
	// 7. Wheat Loam
	if (w_wheat > 0.005) {
		vec3 wh_a = mix(vec3(0.465, 0.285, 0.072), vec3(0.420, 0.195, 0.265), exoplanet_mix);
		vec3 wh_b = mix(vec3(0.665, 0.455, 0.145), vec3(0.640, 0.355, 0.405), exoplanet_mix);
		albedo += mix(wh_a, wh_b, wash_field) * pigment_wash * w_wheat;
		rough  += 0.88 * w_wheat;
	}
	// 8. Riverbank Pebbles / Martian Dry Riverbed Gravel
	if (w_pebble > 0.005) {
		vec3 peb_a = mix(vec3(0.320, 0.280, 0.215), vec3(0.285, 0.265, 0.375), exoplanet_mix);
		vec3 peb_b = mix(vec3(0.545, 0.480, 0.365), vec3(0.495, 0.475, 0.595), exoplanet_mix);
		peb_a = mix(peb_a, vec3(0.320, 0.135, 0.075), mars_mix);
		peb_b = mix(peb_b, vec3(0.560, 0.265, 0.145), mars_mix);
		albedo += mix(peb_a, peb_b, wash_field) * pigment_wash * w_pebble;
		rough  += 0.84 * w_pebble;
	}

	// Civitas #129 A1: Switchable painterly golden-wheat terrain surface (Earth goldenWheat only; 0% effect when OFF or off-Earth!)
	if (painted_wheat_enabled > 0.5 && mars_mix < 0.1 && moon_mix < 0.1 && exoplanet_mix < 0.1) {
		float raw_wm = texture(wheat_field_mask, bleed_uv).r;
		if (raw_wm > 0.02) {
			// Respect height above water (>= 0.14 m), land mask, river mask & slope so wheat never bleeds into coast or rivers!
			float land_guard = smoothstep(0.14, 0.34, v_world_pos.y - water_level)
				* smoothstep(0.35, 0.72, cs.a)
				* (1.0 - smoothstep(0.04, 0.22, cs.b))
				* (1.0 - smoothstep(0.22, 0.46, slope));
			float edge_n = fbm_soft(wp_xz * 0.65 + vec2(5.1, -2.9)) * 0.65 + vnoise(wp_xz * 2.2 - vec2(1.7, 3.3)) * 0.35;
			float wm = smoothstep(0.24, 0.62, raw_wm + (edge_n - 0.5) * 0.34) * land_guard;
			if (wm > 0.005) {
				// Multi-scale domain-warped wind clouds + irregular close-up stalk/ear stipple (ZERO parallel zebra stripes!)
				vec2 wind_dir = vec2(0.86, 0.51);
				vec2 wind_perp = vec2(-0.51, 0.86);
				vec2 wind_uv = vec2(dot(wp_xz, wind_dir) * 0.18, dot(wp_xz, wind_perp) * 0.44);
				vec2 w_warp = vec2(
					fbm_soft(wp_xz * 0.14 + vec2(2.3, -4.1)) - 0.5,
					fbm_soft(wp_xz * 0.16 + vec2(-3.7, 1.9)) - 0.5
				) * 1.65;
				float macro_wave = fbm_soft(wind_uv + w_warp);
				float mid_swirl = fbm_soft(wind_uv * 2.6 - w_warp * 0.85);
				// Close-up fine wind-stretched golden grain brushstrokes (softer contrast, ZERO camo blobs, ZERO parallel zebra stripes!)
				float cam_dist = length(CAMERA_POSITION_WORLD - v_world_pos);
				float close_w = 1.0 - smoothstep(14.0, 40.0, cam_dist);
				vec2 grain_uv = vec2(dot(wp_xz, wind_dir) * 2.4, dot(wp_xz, wind_perp) * 6.4) + w_warp * 1.45;
				float stroke_fine_a = vnoise(grain_uv * 2.2 + vec2(1.9, -3.1));
				float stroke_fine_b = vnoise(grain_uv * 4.7 - vec2(4.3, 2.7) + vec2(mid_swirl * 1.8, -macro_wave * 1.4));
				float ear_glint = smoothstep(0.40, 0.82, stroke_fine_a * 0.48 + stroke_fine_b * 0.52);
				float fine_grain = mix(0.50 + 0.50 * stroke_fine_a, 0.38 + 0.62 * ear_glint, close_w);
				// Rich sunlit harvest gold -> warm honey ochre -> soft warm straw shadow (painterly watercolor diorama!)
				vec3 wheat_trough = vec3(0.440, 0.295, 0.055);
				vec3 wheat_ochre  = vec3(0.715, 0.495, 0.075);
				vec3 wheat_gold   = vec3(0.910, 0.705, 0.120);
				float wave_mix = clamp(macro_wave * 0.58 + mid_swirl * 0.42, 0.0, 1.0);
				vec3 pw_col = mix(wheat_trough, wheat_ochre, smoothstep(0.16, 0.56, wave_mix));
				pw_col = mix(pw_col, wheat_gold, smoothstep(0.38, 0.84, wave_mix * 0.72 + fine_grain * 0.28));
				// Subtle directional grain depth up close (gentle 0.86..1.08 range -> fine windswept ears, no camo spots)
				float gap_ao = mix(1.0, 0.86 + 0.22 * ear_glint, close_w);
				vec3 wheat_season = mix(vec3(1.0), season_grass_tint, 0.34);
				pw_col *= wheat_season * gap_ao * paper_tooth;
				albedo = mix(albedo, pw_col, wm * 0.95);
				rough  = mix(rough, 0.89, wm * 0.95);
			}
		}
	}

	// Seasonal Winter snow dusting across valleys & lowered alpine snowline (#120)
	float dist_above_water = v_world_pos.y - water_level;
	float seasonal_snow_cover = 0.0;
	if (season_frost_mix > 0.01) {
		float land_ok = smoothstep(0.10, 0.36, dist_above_water) * (1.0 - w_sand * 0.72);
		float snow_noise = fbm_soft(wp_xz * 0.18 + vec2(3.4, -2.2));
		float north_bias = smoothstep(38.0, -34.0, wp_xz.y);
		float elev_snow = smoothstep(0.45 + season_snow_shift, 2.20 + season_snow_shift, v_world_pos.y);
		float slope_ok = smoothstep(0.42, 0.74, wn.y);
		seasonal_snow_cover = clamp(
			(elev_snow * 0.85 + north_bias * 0.52 + (snow_noise - 0.38) * 0.65) * slope_ok * land_ok * season_frost_mix,
			0.0,
			0.88
		);
		vec3 winter_shadow = mix(vec3(0.52, 0.64, 0.84), vec3(0.32, 0.62, 0.88), exoplanet_mix);
		vec3 winter_sun = mix(vec3(0.90, 0.93, 0.98), vec3(0.76, 0.95, 1.00), exoplanet_mix);
		vec3 frost_snow = mix(winter_shadow, winter_sun, smoothstep(0.30, 0.78, wn.y));
		albedo = mix(albedo, frost_snow, seasonal_snow_cover);
		rough = mix(rough, 0.52, seasonal_snow_cover);
	}

	// Curvature Dry-Brush Convex Cliff Edges & Warm-Tinted Contact Cavities (Earth cliffs & Mars canyons!)
	float cliff_curv_mask = clamp(w_rock * 0.85 + smoothstep(0.10, 0.36, slope) * 0.85, 0.0, 1.0);
	if (cliff_curv_mask > 0.02) {
		vec3 dndx = dFdx(wn);
		vec3 dndy = dFdy(wn);
		vec3 dpdx = dFdx(v_world_pos);
		vec3 dpdy = dFdy(v_world_pos);
		float denom = max(dot(dpdx, dpdx) + dot(dpdy, dpdy), 1e-5);
		float curv_raw = (dot(dndx, dpdx) + dot(dndy, dpdy)) / denom;
		float convex_edge = smoothstep(0.16, 0.95, curv_raw);
		float concave_crev = smoothstep(0.16, 0.95, -curv_raw);
		// +9% sun-bleached dry-brush accent on convex ridges/cliff rims
		vec3 dry_brush_tint = mix(vec3(1.09, 1.07, 1.02), vec3(1.11, 1.05, 0.95), mars_mix);
		albedo = mix(albedo, albedo * dry_brush_tint + vec3(0.035, 0.028, 0.018), convex_edge * cliff_curv_mask * 0.82);
		// Warm umber/ochre contact cavities (never muddy grey!)
		vec3 warm_cavity = mix(vec3(0.72, 0.58, 0.44), vec3(0.66, 0.42, 0.32), mars_mix);
		albedo = mix(albedo, albedo * warm_cavity, concave_crev * cliff_curv_mask * 0.52);
	}

	// Carved riverbank moss/sand edge darkening + Porous Wet-Sand Darkening (0.0m to +0.42m, disabled on Mars, Moon & Europa!)
	float dry_factor = (1.0 - mars_mix) * (1.0 - moon_mix) * (1.0 - europa_mix);

	// Per-exoplanet unique painterly watercolor ground tint!
	if (exoplanet_mix > 0.01) {
		vec3 exo_pigment = mix(exo_tint_a, exo_tint_b, smoothstep(0.18, 0.82, wash_field));
		albedo = mix(albedo, albedo * exo_pigment, exoplanet_mix * 0.88);
	}

	// Lunar regolith, maria, sunken craters & bright ejecta rays override when moon_mix > 0.5!
	float cam_dist = length(CAMERA_POSITION_WORLD - v_world_pos);
	float moon_detail_fade = smoothstep(95.0, 35.0, cam_dist);
	if (moon_mix > 0.01) {
		float reg_fine_raw = vnoise(wp_xz * 3.8 + vec2(1.9, -2.7)) * 0.65 + vnoise(wp_xz * 10.4) * 0.35;
		float reg_fine = mix(0.5, reg_fine_raw, moon_detail_fade);
		float reg_macro = fbm_soft(wp_xz * 0.095 + vec2(-2.4, 3.1));
		// Smooth dark basalt mare vs crisp sunlit silver-grey highlands vs luminous crater-ray dust streaks
		vec3 mare_dark = vec3(0.18, 0.195, 0.235);
		vec3 mare_mid = vec3(0.32, 0.34, 0.385);
		vec3 highland_silver = vec3(0.56, 0.585, 0.635);
		vec3 ray_bright = vec3(0.78, 0.80, 0.85);
		vec3 rim_silver = vec3(0.68, 0.70, 0.75);

		vec3 lunar_col = mix(mare_dark, mare_mid, smoothstep(0.22, 0.78, reg_macro * 0.65 + reg_fine * 0.35));
		lunar_col = mix(lunar_col, highland_silver, clamp(w_sand * 0.55 + w_rock * 0.90 + smoothstep(0.20, 0.55, slope) * 0.50, 0.0, 1.0));
		// Crater floor subtly darker basalt dust; crater rim & ejecta rays bright silver-white
		lunar_col = mix(lunar_col, mare_dark * 0.82, clamp(w_swamp * 0.85 + COLOR.g * 0.45, 0.0, 0.85));
		lunar_col = mix(lunar_col, rim_silver, clamp(COLOR.r * 0.65 + w_wheat * 0.45, 0.0, 0.80));
		lunar_col = mix(lunar_col, ray_bright, clamp(w_snow * 0.95, 0.0, 0.88));
		lunar_col *= (0.90 + 0.18 * reg_fine);

		albedo = mix(albedo, lunar_col, moon_mix);
		rough = mix(rough, 0.92, moon_mix);
	}

	// Europa fractured pale-cyan ice crust + reddish-brown tectonic lineae ridges!
	if (europa_mix > 0.01) {
		float ice_macro = fbm_soft(wp_xz * 0.09 + vec2(3.2, -1.8));
		float ice_fine = mix(0.5, vnoise(wp_xz * 3.4 + vec2(-2.1, 4.3)), moon_detail_fade);
		float crack_a = 1.0 - abs(fbm_soft(wp_xz * 0.145 + vec2(1.1, 2.7)) * 2.0 - 1.0);
		float crack_b = 1.0 - abs(fbm_soft(wp_xz * 0.28 + vec2(-4.2, 1.9)) * 2.0 - 1.0);
		float lineae = clamp(smoothstep(0.82, 0.96, crack_a) + smoothstep(0.86, 0.97, crack_b) * 0.65, 0.0, 1.0);
		vec3 ice_cyan = vec3(0.50, 0.78, 0.92);
		vec3 ice_white = vec3(0.84, 0.95, 1.00);
		vec3 lineae_rust = vec3(0.54, 0.28, 0.22);
		vec3 deep_crack = vec3(0.16, 0.44, 0.66);

		vec3 europa_col = mix(ice_cyan, ice_white, smoothstep(0.22, 0.80, ice_macro * 0.7 + ice_fine * 0.3));
		europa_col = mix(europa_col, deep_crack, smoothstep(0.74, 0.88, crack_a) * 0.45);
		europa_col = mix(europa_col, lineae_rust, clamp(lineae * 0.78 + smoothstep(0.24, 0.58, slope) * 0.42, 0.0, 0.88));
		albedo = mix(albedo, europa_col, europa_mix);
		rough = mix(rough, mix(0.24, 0.62, lineae), europa_mix);
	}

	// Titan golden-amber hydrocarbon dunes, water-ice crags & dark organic methane shorelines!
	if (titan_mix > 0.01) {
		float dune_n = fbm_soft(wp_xz * 0.18 + vec2(2.6, -1.9));
		float ripple = sin(wp_xz.x * 1.15 + wp_xz.y * 0.65 + dune_n * 5.0) * 0.5 + 0.5;
		vec3 amber_silt = vec3(0.38, 0.22, 0.09);
		vec3 ochre_dune = vec3(0.74, 0.46, 0.16);
		vec3 honey_crest = vec3(0.92, 0.66, 0.26);
		vec3 ice_crag = vec3(0.54, 0.34, 0.18);

		vec3 titan_col = mix(amber_silt, ochre_dune, smoothstep(0.18, 0.75, dune_n * 0.72 + ripple * 0.28));
		titan_col = mix(titan_col, honey_crest, smoothstep(0.62, 0.92, dune_n + ripple * 0.18) * 0.55);
		titan_col = mix(titan_col, ice_crag, clamp(w_rock * 0.85 + smoothstep(0.22, 0.55, slope) * 0.65, 0.0, 0.90));
		albedo = mix(albedo, titan_col, titan_mix);
		rough = mix(rough, 0.76, titan_mix);
	}
	float river_bank_band = cs.b * smoothstep(-0.10, 0.25, dist_above_water) * (1.0 - smoothstep(0.28, 0.85, dist_above_water)) * dry_factor;
	vec3 bank_tint = mix(vec3(0.36, 0.32, 0.20), vec3(0.24, 0.30, 0.34), exoplanet_mix);
	albedo = mix(albedo, mix(albedo * 0.72, bank_tint, 0.38), river_bank_band * 0.78);

	// Civitas #129: Scope matte-beach & narrow-wet-rim strictly to habitable coastlines (Earth + habitable exoplanets),
	// gated by BOTH elevation AND true coastal SDF distance (cs.r) so low inland exoplanet plains, Sahara & Mars/Moon/Europa/Titan stay 100% 6c03912!
	float is_habitable_world = (1.0 - mars_mix) * (1.0 - moon_mix) * (1.0 - europa_mix) * (1.0 - titan_mix);
	float shore_sdf = cs.r * 16.0 - 6.0; // 0 = shoreline, -6 = deep inland (same convention as wegC_ocean.gdshader)
	float near_shore = smoothstep(-4.5, -2.0, shore_sdf);
	float coast_band = (1.0 - smoothstep(0.08, 0.55, dist_above_water)) * smoothstep(-0.22, 0.02, dist_above_water) * near_shore * is_habitable_world;
	coast_band *= 1.0 - smoothstep(0.0, 0.05, cs.b); // Inland rivers keep legacy material output

	float wet_legacy = (1.0 - smoothstep(0.0, 0.42, dist_above_water)) * dry_factor;
	float wet_hab = (1.0 - smoothstep(0.0, 0.14, dist_above_water)) * dry_factor;

	vec3 albedo_legacy = mix(albedo, albedo * vec3(0.61, 0.62, 0.64), wet_legacy * 0.88);
	vec3 albedo_hab = mix(albedo, albedo * vec3(0.64, 0.65, 0.67), wet_hab * 0.82);
	albedo = mix(albedo_legacy, albedo_hab, coast_band);

	float rough_legacy = mix(rough, 0.16, wet_legacy * 0.86);
	float rough_hab = mix(rough, max(rough, 0.86), w_sand * (1.0 - wet_hab));
	rough_hab = mix(rough_hab, 0.64, wet_hab * 0.85);
	rough = mix(rough_legacy, rough_hab, coast_band);

	// Animated shallow-water Voronoi caustics (+12% sunlit lift, depth-attenuated, disabled on Mars)
	float submerged = smoothstep(0.02, -0.05, dist_above_water) * (1.0 - w_swamp * 0.85) * dry_factor;
	if (submerged > 0.01 && caustics_intensity > 0.01) {
		float caust = voronoi_caustics(wp_xz * 1.45, TIME);
		float shallow_fade = smoothstep(-1.55, -0.04, dist_above_water);
		albedo += vec3(0.34, 0.68, 0.64) * caust * submerged * shallow_fade * caustics_intensity * 0.34;
	}

	// Coherent Drifting Cloud Shadows with Soft Focus & Settlement Clear-Mask (#124-1)
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		float clear_mask = eval_clear_mask(wp_xz);
		vec2 cloud_uv = wp_xz * 0.045 + cloud_shadow_offset + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
		float cn = fbm_soft(cloud_uv);
		float shadow_mask = smoothstep(0.45, 0.78, cn) * clear_mask;
		cloud_shade = 1.0 - shadow_mask * cloud_shadow_opacity;
	}

	// Rich valley & forest-floor AO with luminous cerulean-lavender (or plum-violet on Mars, deep ink-indigo on Moon/Europa!)
	vec3 ao_shadow_col = mix(vec3(0.54, 0.65, 0.90), vec3(0.56, 0.36, 0.56), mars_mix);
	ao_shadow_col = mix(ao_shadow_col, vec3(0.16, 0.20, 0.36), clamp(moon_mix + europa_mix * 0.85, 0.0, 1.0));
	ao_shadow_col = mix(ao_shadow_col, vec3(0.36, 0.20, 0.10), titan_mix);
	vec3 ao_tint = mix(ao_shadow_col, vec3(1.06, 1.03, 0.98), ao_v);
	vec3 final_albedo = albedo * ao_tint * mix(cloud_shade, 1.0, clamp(moon_mix + europa_mix, 0.0, 1.0));
	vec3 emit = vec3(0.0);

	// Sculpted Storybook Relief Hillshading (warm golden sunlit slopes vs cool cobalt shaded slopes — pops from 840m!)
	float airless = clamp(moon_mix + europa_mix, 0.0, 1.0);
	vec3 relief_sun = normalize(vec3(0.62, 0.52, -0.58));
	float slope_lit = clamp(dot(wn, relief_sun) * 0.5 + 0.5, 0.0, 1.0);
	vec3 relief_tint = mix(vec3(0.76, 0.82, 0.98), vec3(1.18, 1.11, 0.96), smoothstep(0.28, 0.82, slope_lit));
	final_albedo *= mix(vec3(1.0), relief_tint, smoothstep(0.03, 0.22, slope) * (1.0 - airless * 0.5));

	// Horizon-only Painterly Aerial Perspective (ZERO milky veil even at 840m global overview!)
	float aerial_t = smoothstep(780.0, 1950.0, cam_dist) * aerial_strength * 0.32 * (1.0 - airless);
	final_albedo = mix(final_albedo, aerial_color, aerial_t);

	// Seamless Moon / Europa outer-perimeter blend matching wegC_mars_horizon.gdshader (ZERO seam!)
	float moon_edge_blend = 0.0;
	if (moon_mix > 0.5 || europa_mix > 0.5) {
		float ed_m = min(min(wp_xz.x - terrain_min.x, terrain_max.x - wp_xz.x), min(wp_xz.y - terrain_min.y, terrain_max.y - wp_xz.y));
		moon_edge_blend = (1.0 - smoothstep(2.0, 14.0, ed_m)) * max(moon_mix, europa_mix);
		if (moon_edge_blend > 0.001) {
			float m_macro_fade = smoothstep(260.0, 90.0, cam_dist);
			if (europa_mix > 0.5) {
				float ice_m = mix(0.50, fbm_soft(wp_xz * 0.085 + vec2(3.2, -1.8)), 0.35 + 0.65 * m_macro_fade);
				float crack_a = 1.0 - abs(fbm_soft(wp_xz * 0.14 + vec2(1.1, 2.7)) * 2.0 - 1.0);
				float lineae = smoothstep(0.84, 0.96, crack_a);
				vec3 e_skirt_col = mix(vec3(0.54, 0.76, 0.88), vec3(0.80, 0.92, 0.98), smoothstep(0.25, 0.80, ice_m));
				e_skirt_col = mix(e_skirt_col, vec3(0.52, 0.30, 0.24), lineae * 0.55);
				final_albedo = mix(final_albedo, e_skirt_col, moon_edge_blend);
				rough = mix(rough, 0.30, moon_edge_blend);
			} else {
				float rm = mix(0.48, fbm_soft(wp_xz * 0.095 + vec2(-2.4, 3.1)), 0.32 + 0.68 * m_macro_fade);
				float rf = mix(0.5, vnoise(wp_xz * 3.8 + vec2(1.9, -2.7)), moon_detail_fade);
				vec3 m_skirt_col = mix(vec3(0.28, 0.30, 0.34), vec3(0.45, 0.47, 0.52), smoothstep(0.22, 0.78, rm * 0.65 + rf * 0.35)) * (0.92 + 0.14 * rf);
				final_albedo = mix(final_albedo, m_skirt_col, moon_edge_blend);
				rough = mix(rough, 0.90, moon_edge_blend);
			}
		}
	}

	// Seamless Mars outer-perimeter blend: mathematically matches wegC_mars_horizon.gdshader at edge_d = 0 (ZERO border!)
	float mars_edge_blend = 0.0;
	if (mars_mix > 0.5) {
		float ed = min(min(wp_xz.x - terrain_min.x, terrain_max.x - wp_xz.x), min(wp_xz.y - terrain_min.y, terrain_max.y - wp_xz.y));
		mars_edge_blend = (1.0 - smoothstep(3.0, 22.0, ed)) * mars_mix;
		if (mars_edge_blend > 0.001) {
			float m_drift = fbm_soft(wp_xz * 0.32 + stroke_warp * 0.45 + vec2(4.2, -3.1));
			float m_mac = fbm_soft(wp_xz * 0.065 + vec2(-1.4, 2.8));
			float m_smix = clamp(mix(0.5, m_drift, moon_detail_fade) * 0.24 + wash_field * 0.46 + m_mac * 0.30, 0.0, 1.0);
			float m_paper = mix(1.0, 0.95 + 0.10 * vnoise(wp_xz * 3.6), moon_detail_fade);
			float m_pool = 1.0 - 0.04 * smoothstep(0.58, 0.95, wash_edge);
			vec3 m_wash = mix(vec3(0.94, 0.80, 0.88), vec3(1.16, 0.96, 0.78), smoothstep(0.20, 0.80, wash_field)) * m_pool * m_paper;
			vec3 m_skirt = mix(vec3(0.465, 0.185, 0.092), vec3(0.765, 0.385, 0.195), m_smix) * m_wash * cloud_shade;
			m_skirt = mix(m_skirt, aerial_color, aerial_t);
			final_albedo = mix(final_albedo, m_skirt, mars_edge_blend);
			rough = mix(rough, 0.90, mars_edge_blend);
		}
	}

	// Crisp subtle [G] Hex Grid overlay on land only (default OFF = 0.0)
	if (hex_grid_alpha > 0.001 || selected_hex_qr.x > -10.0) {
		vec3 hg = eval_hex_grid(wp_xz);
		if (hg.y > 0.5) {
			float land_fade = smoothstep(0.06, 0.28, dist_above_water) * smoothstep(0.32, 0.65, cs.a);
			float cliff_fade = 1.0 - smoothstep(0.28, 0.54, slope);
			float grid_vis = land_fade * cliff_fade;
			if (hex_grid_alpha > 0.001 && hg.x > 0.01 && grid_vis > 0.01) {
				vec3 grid_col = vec3(0.96, 0.90, 0.72);
				final_albedo = mix(final_albedo, grid_col, hg.x * hex_grid_alpha * grid_vis * 0.75);
				emit += grid_col * hg.x * hex_grid_alpha * grid_vis * 0.12;
			}
			if (hg.z > 0.01) {
				vec3 sel_col = vec3(1.00, 0.86, 0.35);
				final_albedo = mix(final_albedo, sel_col, hg.z * 0.85 * max(land_fade, 0.35));
				emit += sel_col * hg.z * 0.70 * max(land_fade, 0.35);
			}
		}
	}

	// Analytical World-Space Micro-Bump Relief (dampened ONLY inside habitable coast_band so inland dunes & other worlds stay 100% unchanged!)
	float beach_calm = clamp(wet_hab + w_sand * (1.0 - smoothstep(0.06, 0.45, dist_above_water)), 0.0, 1.0) * coast_band;
	float bump_fade = smoothstep(220.0, 48.0, cam_dist);
	if (bump_fade > 0.02) {
		float b_freq = mix(1.6, 3.2, clamp(w_rock + w_sand * 0.6, 0.0, 1.0));
		float b_h0 = vnoise(wp_xz * b_freq + stroke_warp * 0.25);
		float b_hx = vnoise((wp_xz + vec2(0.18, 0.0)) * b_freq + stroke_warp * 0.25);
		float b_hz = vnoise((wp_xz + vec2(0.0, 0.18)) * b_freq + stroke_warp * 0.25);
		float b_amp = mix(0.28, 0.68, clamp(w_rock * 0.9 + w_sand * 0.55 + w_snow * 0.45, 0.0, 1.0)) * bump_fade * (1.0 - beach_calm * 0.78);
		vec3 micro_n = normalize(vec3((b_h0 - b_hx) * b_amp, 1.0, (b_h0 - b_hz) * b_amp));
		NORMAL_MAP = vec3(micro_n.x * 0.5 + 0.5, micro_n.z * 0.5 + 0.5, micro_n.y * 0.5 + 0.5);
		NORMAL_MAP_DEPTH = 0.55 * bump_fade * (1.0 - beach_calm * 0.65);
	}
	// Narrow wet-sand coastal darkening (habitable coast_band: satin-matte >= 0.64; elsewhere: exact 6c03912 behavior)
	float wet_rim_legacy = smoothstep(0.26, 0.02, dist_above_water) * smoothstep(-0.15, 0.03, dist_above_water) * (1.0 - mars_mix) * (1.0 - airless);
	float wet_rim_hab = smoothstep(0.14, 0.01, dist_above_water) * smoothstep(-0.10, 0.02, dist_above_water) * is_habitable_world;
	final_albedo *= mix(mix(1.0, 0.78, wet_rim_legacy * 0.85), mix(1.0, 0.82, wet_rim_hab * 0.80), coast_band);
	rough = mix(mix(rough, 0.26, wet_rim_legacy * 0.82), max(rough, mix(0.15, 0.64, wet_rim_hab)), coast_band);

	float dry_edge_blend = max(mars_edge_blend, moon_edge_blend);
	ALBEDO = clamp(final_albedo, vec3(0.02), vec3(0.98));
	EMISSION = emit;
	ROUGHNESS = clamp(rough, 0.15, 0.95);
	AO = mix(clamp(mix(0.45, 1.0, ao_v), 0.38, 1.0), 1.0, dry_edge_blend);
	METALLIC = 0.0;
	float spec_legacy = mix(0.16, 0.58, wet_legacy);
	float spec_hab = mix(0.16, 0.24, wet_hab);
	SPECULAR = mix(mix(spec_legacy, spec_hab, coast_band), 0.10, dry_edge_blend);
	// Subtle non-blinding snow subsurface glow (#124-4)
	float snow_total = clamp(w_snow + seasonal_snow_cover * 0.75, 0.0, 1.0);
	BACKLIGHT = vec3(0.14, 0.18, 0.22) * snow_total;
}
