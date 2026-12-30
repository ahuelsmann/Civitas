shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #115 Weg C — Immaculate Reduced Art Style (Tiny Glade / Bad North / Dorfromantik)
// Pass 2: True linear-space rich matte-velvet pastel-earthy palette!
// - Warm sunlit sage-meadow greens, cozy mossy woodland floors, soft cream-gold dunes
// - Creamy sunlit stone & rich soft lavender-slate mountains with crisp snow caps
// - Warm peach-terracotta mesa, honey-gold wheat loam & serene misty sage-teal swamp
// - Zero noisy PBR mud, zero harsh hex grid by default (toggleable via [G])

uniform sampler2D splat_a   : filter_linear, repeat_disable; // R=Grass, G=ForestHumus, B=GraniteRock, A=SnowIce
uniform sampler2D splat_b   : filter_linear, repeat_disable; // R=GoldenSand, G=SwampMud, B=WheatLoam, A=RiverPebble
uniform sampler2D coast_sdf : filter_linear, repeat_disable; // R=coast_sdf, G=water_depth, B=river_mask, A=land_mask

uniform vec2 terrain_min = vec2(-24.0, -21.0);
uniform vec2 terrain_max = vec2(24.0, 21.0);

uniform float water_level = 0.0;
uniform float hex_grid_alpha : hint_range(0.0, 1.0) = 0.0;
uniform float hex_radius = 3.20;
uniform vec2 hex_offset = vec2(12.470766, 9.60);
uniform vec2 board_size = vec2(12.0, 12.0);
uniform vec2 selected_hex_qr = vec2(-99.0, -99.0);

uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.14;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.24;
uniform float caustics_intensity : hint_range(0.0, 1.5) = 0.45;
uniform float exoplanet_mix : hint_range(0.0, 1.0) = 0.0;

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
	return 0.58 * vnoise(p) + 0.28 * vnoise(p * 2.05 + vec2(4.7, 1.9)) + 0.14 * vnoise(p * 4.10 - vec2(2.3, 6.4));
}

float voronoi_caustics(vec2 p, float t) {
	vec2 p1 = p * 1.35 + vec2(t * 0.34, -t * 0.24);
	vec2 p2 = p * 1.95 + vec2(-t * 0.28, t * 0.38);
	float w1 = abs(sin(p1.x + sin(p1.y * 1.2 + t * 0.72)) + cos(p1.y + cos(p1.x * 1.1 - t * 0.58)));
	float w2 = abs(sin(p2.x - cos(p2.y * 1.15 - t * 0.64)) + cos(p2.y + sin(p2.x * 1.3 + t * 0.48)));
	float c1 = pow(clamp(1.0 - w1 * 0.58, 0.0, 1.0), 2.8);
	float c2 = pow(clamp(1.0 - w2 * 0.58, 0.0, 1.0), 2.6);
	return clamp(c1 * 0.62 + c2 * 0.48, 0.0, 1.0);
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

	// Crisp stylized alpine granite vs snow cap separation
	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	float couloir_snow_hold = clamp(COLOR.g * 0.85, 0.0, 0.72);
	float cliff_rock = smoothstep(0.20, 0.42, slope) * (1.0 - smoothstep(2.90, 3.75, v_world_pos.y) * 0.52) * (1.0 - couloir_snow_hold * 0.48);
	w_rock = max(w_rock, cliff_rock * 1.60);

	float w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 0.0001);
	w_grass  /= w_sum; w_forest /= w_sum; w_rock   /= w_sum; w_snow   /= w_sum;
	w_sand   /= w_sum; w_swamp  /= w_sum; w_wheat  /= w_sum; w_pebble /= w_sum;

	// Multi-scale watercolor/gouache painterly brush-stroke & cold-pressed paper-grain modulation
	// (inspired by Humankind 1/2 & Civ VI on top of Weg C — zero black comic outlines!)
	float macro_p = fbm_soft(wp_xz * 0.24 + vec2(1.4, -2.1));
	float medium_p = vnoise(wp_xz * 1.15);
	// Anisotropic directional brush strokes gently warped by macro terrain flow (fast 2-tap watercolor grain)
	vec2 brush_warp = vec2(macro_p - 0.5, medium_p - 0.5) * 1.35;
	float brush_broad = vnoise((wp_xz + brush_warp) * vec2(0.58, 0.26) + vec2(3.1, -1.7));
	float paper_grain = 0.955 + 0.090 * vnoise(wp_xz * 8.4);
	float velvet = (0.93 + 0.10 * medium_p) * paper_grain;
	float gouache_stroke = clamp(brush_broad * 0.65 + medium_p * 0.35, 0.0, 1.0);
	// Subtle warm/cool watercolor pigment temperature shift across meadows, steppes, deserts & biome borders
	vec3 pigment_cool = mix(vec3(0.92, 0.95, 1.05), vec3(0.88, 0.92, 1.08), exoplanet_mix);
	vec3 pigment_warm = mix(vec3(1.06, 1.01, 0.93), vec3(1.06, 0.96, 1.02), exoplanet_mix);
	vec3 pigment_shift = mix(pigment_cool, pigment_warm, smoothstep(0.24, 0.78, gouache_stroke));

	vec3 albedo = vec3(0.0);
	float rough = 0.0;

	// ALL colors below are TRUE LINEAR RGB (sRGB^2.2) for rich, tactile Tiny Glade / Dorfromantik saturation!

	// 1. Warm Sunlit Sage / Meadow Green (Earth) <-> Luminous Jade-Teal & Amethyst Moss (Exoplanet)
	if (w_grass > 0.005) {
		vec3 grass_a = mix(vec3(0.155, 0.340, 0.072), vec3(0.055, 0.265, 0.245), exoplanet_mix);
		vec3 grass_b = mix(vec3(0.310, 0.505, 0.095), vec3(0.165, 0.430, 0.365), exoplanet_mix);
		vec3 g_col = mix(grass_a, grass_b, smoothstep(0.20, 0.80, macro_p * 0.56 + gouache_stroke * 0.44)) * velvet * pigment_shift;
		albedo += g_col * w_grass;
		rough  += 0.88 * w_grass;
	}
	// 2. Cozy Mossy Woodland Floor (Earth) <-> Deep Indigo-Amethyst & Jade Humus (Exoplanet)
	if (w_forest > 0.005) {
		vec3 for_a = mix(vec3(0.048, 0.165, 0.058), vec3(0.115, 0.072, 0.215), exoplanet_mix);
		vec3 for_b = mix(vec3(0.105, 0.265, 0.076), vec3(0.195, 0.145, 0.320), exoplanet_mix);
		vec3 f_col = mix(for_a, for_b, macro_p * 0.55 + gouache_stroke * 0.45) * velvet * pigment_shift;
		albedo += f_col * w_forest;
		rough  += 0.90 * w_forest;
	}
	// 3. Stratified Rock & Cliff Geology (Humankind 1/2 inspired ochre/slate strata + crisp snow-ledge contrast!)
	if (w_rock > 0.005) {
		float legacy_mesa = smoothstep(7.2, 11.0, wp_xz.x) * smoothstep(-8.4, -5.0, wp_xz.y) * smoothstep(-0.6, -3.5, wp_xz.y);
		float mesa_t = (board_size.x > 6.0) ? clamp(COLOR.b, 0.0, 1.0) : legacy_mesa;
		float strata_warp = macro_p * 2.6 + brush_broad * 1.1;
		float strata_major = 0.5 + 0.5 * sin(v_world_pos.y * 5.8 + strata_warp);
		float strata_fine = 0.5 + 0.5 * sin(v_world_pos.y * 14.5 + strata_warp * 1.4);
		float strata_band = clamp(strata_major * 0.68 + strata_fine * 0.32, 0.0, 1.0);
		float steep_cliff = smoothstep(0.24, 0.56, slope);
		float ridge_crest = smoothstep(0.40, 0.78, COLOR.r) * smoothstep(1.2, 3.8, v_world_pos.y);

		vec3 slate_lo = mix(vec3(0.088, 0.105, 0.198), vec3(0.105, 0.082, 0.240), exoplanet_mix);
		vec3 slate_hi = mix(vec3(0.365, 0.352, 0.435), vec3(0.355, 0.310, 0.495), exoplanet_mix);
		vec3 ochre_band = mix(vec3(0.440, 0.315, 0.215), vec3(0.420, 0.245, 0.380), exoplanet_mix);
		vec3 alpine_stone = mix(slate_lo, slate_hi, clamp(COLOR.r * 0.52 + strata_band * 0.30 + v_world_nrm.y * 0.24, 0.0, 1.0));
		// Horizontal ochre/slate geological strata revealed cleanly on steep alpine cliff walls
		alpine_stone = mix(alpine_stone, ochre_band, smoothstep(0.58, 0.86, strata_major) * steep_cliff * 0.42);
		// Crisp snow-ledge contrast: flat ledges & upper crests catch bright frost/snow while vertical cliffs stay dark slate!
		float snow_ledge = smoothstep(1.65, 3.10, v_world_pos.y) * smoothstep(0.42, 0.74, v_world_nrm.y) * (0.55 + 0.45 * strata_major);
		vec3 frost_rim = mix(vec3(0.88, 0.91, 0.98), vec3(0.62, 0.92, 0.99), exoplanet_mix);
		alpine_stone = mix(alpine_stone, frost_rim, clamp(max(ridge_crest * 0.34, snow_ledge * 0.58), 0.0, 0.75));

		vec3 mesa_lo = mix(vec3(0.365, 0.108, 0.052), vec3(0.405, 0.125, 0.195), exoplanet_mix);
		vec3 mesa_hi = mix(vec3(0.690, 0.300, 0.145), vec3(0.730, 0.345, 0.355), exoplanet_mix);
		vec3 mesa_ochre = mix(vec3(0.785, 0.495, 0.235), vec3(0.810, 0.460, 0.440), exoplanet_mix);
		vec3 mesa_stone = mix(mesa_lo, mesa_hi, clamp(strata_band * 0.62 + macro_p * 0.38, 0.0, 1.0));
		mesa_stone = mix(mesa_stone, mesa_ochre, smoothstep(0.62, 0.88, strata_fine) * steep_cliff * 0.46);

		albedo += mix(alpine_stone, mesa_stone, mesa_t) * velvet * pigment_shift * w_rock;
		rough  += 0.86 * w_rock;
	}
	// 4. Crisp Luminous Snow Caps (Earth) <-> Glowing Ice-Cyan Crystalline Peaks (Exoplanet)
	if (w_snow > 0.005) {
		vec3 snow_shadow = mix(vec3(0.46, 0.59, 0.84), vec3(0.24, 0.62, 0.86), exoplanet_mix);
		vec3 snow_sun = mix(vec3(0.98, 0.98, 1.00), vec3(0.78, 0.98, 1.00), exoplanet_mix);
		vec3 s_col = mix(snow_shadow, snow_sun, smoothstep(0.30, 0.72, v_world_nrm.y)) * (0.96 + 0.04 * gouache_stroke);
		albedo += s_col * w_snow;
		rough  += 0.44 * w_snow;
	}
	// 5. Soft Cream-Gold Dunes (Earth) <-> Warm Ochre-Rose Dunes (Exoplanet)
	if (w_sand > 0.005) {
		float ripple = 0.5 + 0.5 * sin(wp_xz.x * 4.8 + wp_xz.y * 3.1 + 0.75 * sin(wp_xz.y * 2.0));
		vec3 sand_a = mix(vec3(0.620, 0.405, 0.165), vec3(0.580, 0.255, 0.265), exoplanet_mix);
		vec3 sand_b = mix(vec3(0.840, 0.645, 0.345), vec3(0.840, 0.485, 0.420), exoplanet_mix);
		vec3 sand_col = mix(sand_a, sand_b, ripple * 0.40 + gouache_stroke * 0.30 + macro_p * 0.30) * velvet * pigment_shift;
		albedo += sand_col * w_sand;
		rough  += 0.84 * w_sand;
	}
	// 6. Serene Misty Sage-Teal Swamp (Earth) <-> Luminous Indigo-Violet Marsh (Exoplanet)
	if (w_swamp > 0.005) {
		vec3 sw_a = mix(vec3(0.052, 0.155, 0.128), vec3(0.095, 0.085, 0.245), exoplanet_mix);
		vec3 sw_b = mix(vec3(0.095, 0.245, 0.190), vec3(0.165, 0.185, 0.365), exoplanet_mix);
		albedo += mix(sw_a, sw_b, macro_p * 0.6 + gouache_stroke * 0.4) * velvet * pigment_shift * w_swamp;
		rough  += 0.68 * w_swamp;
	}
	// 7. Warm Honey-Ochre Wheat Soil (Earth) <-> Coral-Amber Exotic Flora Soil (Exoplanet)
	if (w_wheat > 0.005) {
		vec3 wh_a = mix(vec3(0.520, 0.305, 0.058), vec3(0.460, 0.210, 0.280), exoplanet_mix);
		vec3 wh_b = mix(vec3(0.720, 0.485, 0.122), vec3(0.680, 0.380, 0.420), exoplanet_mix);
		albedo += mix(wh_a, wh_b, macro_p * 0.52 + gouache_stroke * 0.48) * velvet * pigment_shift * w_wheat;
		rough  += 0.86 * w_wheat;
	}
	// 8. Soft Creamy Pebbles (Earth) <-> Pale Lavender-Quartz Pebbles (Exoplanet)
	if (w_pebble > 0.005) {
		vec3 peb_a = mix(vec3(0.380, 0.335, 0.270), vec3(0.340, 0.310, 0.420), exoplanet_mix);
		vec3 peb_b = mix(vec3(0.590, 0.530, 0.430), vec3(0.540, 0.520, 0.640), exoplanet_mix);
		albedo += mix(peb_a, peb_b, medium_p * 0.60 + gouache_stroke * 0.40) * velvet * w_pebble;
		rough  += 0.82 * w_pebble;
	}

	// Clean gentle shoreline dampness (warm turquoise-sand edge, NEVER dark muddy brown!)
	float dist_above_water = v_world_pos.y - water_level;
	float wet = 1.0 - smoothstep(-0.02, 0.16, dist_above_water);
	albedo = mix(albedo, albedo * vec3(0.74, 0.82, 0.80), wet * 0.62);
	rough = mix(rough, 0.34, wet * 0.60);

	// Soft underwater sunlit caustics on shallow turquoise beds
	float submerged = smoothstep(0.02, -0.05, dist_above_water) * (1.0 - w_swamp);
	if (submerged > 0.01 && caustics_intensity > 0.01) {
		float caust = voronoi_caustics(wp_xz * 1.65 + vec2(TIME * 0.12, -TIME * 0.09), TIME);
		float shallow_fade = smoothstep(-1.40, -0.04, dist_above_water);
		albedo += vec3(0.45, 0.85, 0.80) * caust * submerged * shallow_fade * caustics_intensity * 0.55;
	}

	// Subtle drifting cloud shadows
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cloud_uv = wp_xz * 0.068 + vec2(TIME * cloud_drift_speed * 0.15, TIME * cloud_drift_speed * 0.09);
		float cn = fbm_soft(cloud_uv);
		float shadow_mask = smoothstep(0.48, 0.78, cn);
		cloud_shade = 1.0 - shadow_mask * cloud_shadow_opacity;
	}

	float soft_ao = mix(0.84, 1.04, COLOR.a);
	vec3 final_albedo = albedo * soft_ao * cloud_shade;
	vec3 emit = vec3(0.0);

	// Crisp subtle [G] Hex Grid overlay on land only (default OFF = 0.0!)
	if (hex_grid_alpha > 0.001 || selected_hex_qr.x > -10.0) {
		vec3 hg = eval_hex_grid(wp_xz);
		if (hg.y > 0.5) {
			float land_fade = smoothstep(0.06, 0.28, dist_above_water) * smoothstep(0.32, 0.65, cs.a);
			float cliff_fade = 1.0 - smoothstep(0.30, 0.56, slope);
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

	ALBEDO = clamp(final_albedo, vec3(0.02), vec3(0.98));
	EMISSION = emit;
	ROUGHNESS = clamp(rough, 0.34, 0.94);
	AO = clamp(mix(0.62, 1.0, COLOR.a), 0.50, 1.0);
	METALLIC = 0.0;
	SPECULAR = mix(0.18, 0.45, wet);
}
