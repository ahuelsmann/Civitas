shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #115 + #124 + #120 — Sculpted Geology Shader (Alpine Massifs, Stepped Mesa Cliffs & Coastal Crags)
// - Coherent drifting cloud shadows with Soft Focus & Settlement Clear-Mask (#124-1)
// - Subtle, non-blinding snow subsurface backlight on alpine snow ridges (#124-4)
// - Distance-only Painterly Aerial Perspective, zero foreground milkiness (#124-6)
// - Dynamic seasonal snowline height (season_snow_shift) & frost dusting (#120)

uniform int geology_mode = 0; // 0 = Alpine Massif, 1 = Terracotta Mesa, 2 = Coastal Cliff
uniform float exoplanet_mix : hint_range(0.0, 1.0) = 0.0;
uniform float mars_mix : hint_range(0.0, 1.0) = 0.0;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;
uniform vec2 cloud_shadow_offset = vec2(0.0, 0.0);
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4];

uniform vec3 aerial_color : source_color = vec3(0.46, 0.62, 0.82);
uniform float aerial_strength : hint_range(0.0, 0.65) = 0.0;

uniform float season_snow_shift : hint_range(-2.5, 2.5) = 0.0;
uniform float season_frost_mix : hint_range(0.0, 1.0) = 0.0;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;
varying vec4 v_vcol;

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

float fbm(vec2 p) {
	return 0.56 * vnoise(p) + 0.29 * vnoise(p * 2.08 + vec2(3.7, 1.9)) + 0.15 * vnoise(p * 4.21 - vec2(2.1, 5.4));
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

void vertex() {
	v_vcol = COLOR;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 wp = v_world_pos;
	vec3 wn = normalize(v_world_nrm);
	float up = clamp(wn.y, 0.0, 1.0);
	float steep = 1.0 - up;

	vec2 side_uv = (abs(wn.x) > abs(wn.z)) ? wp.zy : wp.xy;
	float macro_wash = fbm(wp.xz * 0.18 + vec2(2.1, -1.4));
	float flute_n = vnoise(vec2(side_uv.x * 2.8 + macro_wash * 1.4, side_uv.y * 0.55));
	float crack_n = abs(vnoise(side_uv * vec2(3.6, 1.2) + vec2(macro_wash * 2.0, 0.0)) - 0.5) * 2.0;
	float strata = 0.5 + 0.5 * sin(wp.y * 4.8 + macro_wash * 3.4 + flute_n * 1.4);

	vec2 warp = vec2(macro_wash - 0.5, flute_n - 0.5) * 1.2;
	float brush = fbm((wp.xz + warp) * 0.72 + vec2(0.0, wp.y * 0.35));
	float edge_pool = 1.0 - 0.14 * smoothstep(0.18, 0.42, abs(brush - 0.5) * 2.0);
	// Shadow-locked watercolor paper grain & granulation (keeps sunlit rock highlights clean & crisp!)
	float granulation = vnoise(side_uv * 5.2 + warp * 0.5) * 0.62 + vnoise(side_uv * 13.0) * 0.38;
	float shadow_grain_w = clamp(1.0 - smoothstep(0.45, 0.88, up * v_vcol.b), 0.18, 1.0);
	float paper_tooth = mix(1.0, 0.89 + 0.20 * granulation, shadow_grain_w);
	vec3 pigment_temp = mix(vec3(0.90, 0.94, 1.08), vec3(1.10, 1.02, 0.90), smoothstep(0.22, 0.78, brush)) * paper_tooth;

	vec3 albedo = vec3(0.25);
	float rough = 0.86;
	float snow_mask = 0.0;

	if (geology_mode == 0) {
		// Civ 7 / Humankind warm earthy granite & sunlit ochre crags (selective snowcaps ONLY on upper summits!)
		vec3 rock_crevice = mix(vec3(0.115, 0.098, 0.088), vec3(0.095, 0.078, 0.175), exoplanet_mix);
		vec3 rock_mid     = mix(vec3(0.365, 0.305, 0.245), vec3(0.225, 0.195, 0.320), exoplanet_mix);
		vec3 rock_sunlit  = mix(vec3(0.625, 0.525, 0.405), vec3(0.385, 0.345, 0.485), exoplanet_mix);
		vec3 rock_umber   = mix(vec3(0.475, 0.335, 0.215), vec3(0.285, 0.215, 0.355), exoplanet_mix);
		rock_crevice = mix(rock_crevice, vec3(0.16, 0.07, 0.05), mars_mix);
		rock_mid     = mix(rock_mid, vec3(0.42, 0.18, 0.10), mars_mix);
		rock_sunlit  = mix(rock_sunlit, vec3(0.68, 0.36, 0.19), mars_mix);
		rock_umber   = mix(rock_umber, vec3(0.50, 0.22, 0.11), mars_mix);

		float diag_flute_a = vnoise(vec2(side_uv.x * 3.4 + side_uv.y * 0.72 + macro_wash * 1.6, side_uv.y * 0.38));
		float diag_flute_b = vnoise(vec2(side_uv.x * 5.8 - side_uv.y * 0.95 - macro_wash * 1.1, side_uv.y * 0.62));
		float vert_gully = abs(vnoise(vec2(side_uv.x * 4.6 + macro_wash * 1.8, side_uv.y * 0.32)) - 0.5) * 2.0;
		float granite_grain = fbm(side_uv * vec2(2.6, 1.4) + vec2(macro_wash * 2.1, -macro_wash * 1.3));
		float facet_contrast = clamp(diag_flute_a * 0.38 + diag_flute_b * 0.26 + v_vcol.a * 0.22 + v_vcol.r * 0.24 - (1.0 - vert_gully) * 0.22, 0.0, 1.0);

		vec3 rock_col = mix(rock_crevice, rock_mid, smoothstep(0.12, 0.54, facet_contrast));
		rock_col = mix(rock_col, rock_sunlit, smoothstep(0.52, 0.88, facet_contrast));
		rock_col = mix(rock_col, rock_umber, smoothstep(0.40, 0.76, granite_grain) * steep * 0.46);
		rock_col *= mix(0.82, 1.06, smoothstep(0.08, 0.72, vert_gully));

		// Organic mossy/grassy alpine foothill blend at the lower base (NO hard grey cone stabbing into grass!)
		float base_moss = (1.0 - smoothstep(1.4, 3.1, wp.y)) * smoothstep(0.28, 0.72, up + macro_wash * 0.28) * (1.0 - mars_mix) * (1.0 - exoplanet_mix);
		vec3 moss_col = mix(vec3(0.22, 0.34, 0.15), vec3(0.36, 0.44, 0.19), brush);
		rock_col = mix(rock_col, moss_col, base_moss * 0.72);

		float snow_lo = max(1.2, 3.15 + season_snow_shift);
		float snow_hi = max(snow_lo + 1.4, 5.20 + season_snow_shift);
		float gully_snow = (1.0 - v_vcol.r) * smoothstep(0.42, 0.72, up) * smoothstep(snow_lo, snow_hi, wp.y) * 0.38;
		float snow_ledge = clamp(
			smoothstep(0.52, 0.78, up) * smoothstep(snow_lo, snow_hi, wp.y) * 1.05
			+ v_vcol.g * smoothstep(0.45, 0.74, up) * smoothstep(snow_lo - 0.4, snow_hi, wp.y) * 0.52
			+ gully_snow
			+ season_frost_mix * smoothstep(0.42, 0.76, up) * 0.40
			- steep * 0.52,
			0.0, 1.0
		);
		snow_mask = smoothstep(0.38, 0.60, snow_ledge + (brush - 0.5) * 0.18) * (1.0 - mars_mix);

		vec3 snow_shadow = mix(vec3(0.44, 0.58, 0.82), vec3(0.26, 0.60, 0.88), exoplanet_mix);
		vec3 snow_sun    = mix(vec3(0.95, 0.97, 1.00), vec3(0.78, 0.96, 1.00), exoplanet_mix);
		vec3 snow_col = mix(snow_shadow, snow_sun, smoothstep(0.24, 0.76, up * 0.72 + v_vcol.r * 0.32));

		albedo = mix(rock_col * pigment_temp * edge_pool, snow_col, snow_mask);
		rough = mix(0.88, 0.46, snow_mask);
	} else if (geology_mode == 1) {
		vec3 cliff_dark  = mix(vec3(0.240, 0.085, 0.048), vec3(0.245, 0.082, 0.185), exoplanet_mix);
		vec3 cliff_terra = mix(vec3(0.515, 0.210, 0.105), vec3(0.495, 0.185, 0.305), exoplanet_mix);
		vec3 cliff_ochre = mix(vec3(0.715, 0.415, 0.185), vec3(0.680, 0.345, 0.405), exoplanet_mix);
		vec3 plateau_top = mix(vec3(0.545, 0.445, 0.210), vec3(0.395, 0.355, 0.460), exoplanet_mix);
		vec3 plateau_olive = mix(vec3(0.315, 0.385, 0.145), vec3(0.185, 0.365, 0.345), exoplanet_mix);
		plateau_top = mix(plateau_top, vec3(0.68, 0.36, 0.18), mars_mix);
		plateau_olive = mix(plateau_olive, vec3(0.52, 0.24, 0.12), mars_mix);

		float cliff_val = clamp(strata * 0.50 + flute_n * 0.34 + v_vcol.r * 0.24 - (1.0 - crack_n) * 0.18, 0.0, 1.0);
		vec3 cliff_col = mix(cliff_dark, cliff_terra, smoothstep(0.15, 0.55, cliff_val));
		cliff_col = mix(cliff_col, cliff_ochre, smoothstep(0.52, 0.90, cliff_val));
		cliff_col *= mix(0.72, 1.08, clamp(flute_n * 0.7 + 0.3, 0.0, 1.0));

		float top_mask = smoothstep(0.54, 0.80, up * 0.85 + v_vcol.g * 0.35);
		vec3 top_col = mix(plateau_top, plateau_olive, smoothstep(0.35, 0.78, macro_wash));

		albedo = mix(cliff_col, top_col, top_mask) * pigment_temp * edge_pool;
		if (season_frost_mix > 0.01) {
			snow_mask = smoothstep(0.60, 0.86, up) * season_frost_mix * 0.55;
			albedo = mix(albedo, vec3(0.86, 0.90, 0.96), snow_mask);
		}
		rough = 0.88;
	} else {
		vec3 wet_base  = mix(vec3(0.085, 0.105, 0.125), vec3(0.095, 0.085, 0.185), exoplanet_mix);
		vec3 granite   = mix(vec3(0.245, 0.240, 0.245), vec3(0.235, 0.215, 0.335), exoplanet_mix);
		vec3 warm_rim  = mix(vec3(0.420, 0.370, 0.305), vec3(0.380, 0.330, 0.460), exoplanet_mix);
		vec3 moss_cap  = mix(vec3(0.175, 0.285, 0.105), vec3(0.115, 0.285, 0.265), exoplanet_mix);

		vec3 rock = mix(wet_base, granite, smoothstep(-0.15, 0.85, wp.y));
		rock = mix(rock, warm_rim, smoothstep(0.45, 0.88, strata * 0.6 + flute_n * 0.4));
		float moss_mask = smoothstep(0.58, 0.82, up) * smoothstep(0.45, 1.25, wp.y);
		albedo = mix(rock, moss_cap, moss_mask * 0.72) * pigment_temp * edge_pool;
		if (season_frost_mix > 0.01) {
			snow_mask = smoothstep(0.62, 0.88, up) * season_frost_mix * 0.52;
			albedo = mix(albedo, vec3(0.86, 0.90, 0.96), snow_mask);
		}
		rough = mix(0.45, 0.88, smoothstep(-0.05, 0.55, wp.y));
	}

	// Curvature Dry-Brush Convex Cliff Edges & Warm-Tinted Contact Cavities!
	vec3 dndx = dFdx(wn);
	vec3 dndy = dFdy(wn);
	vec3 dpdx = dFdx(wp);
	vec3 dpdy = dFdy(wp);
	float denom = max(dot(dpdx, dpdx) + dot(dpdy, dpdy), 1e-5);
	float curv_raw = (dot(dndx, dpdx) + dot(dndy, dpdy)) / denom;
	float convex_edge = smoothstep(0.16, 0.92, curv_raw) * (1.0 - snow_mask * 0.75);
	float concave_crev = smoothstep(0.16, 0.92, -curv_raw) * (1.0 - snow_mask * 0.70);
	vec3 dry_brush_tint = mix(vec3(1.09, 1.07, 1.02), vec3(1.11, 1.05, 0.95), mars_mix);
	albedo = mix(albedo, albedo * dry_brush_tint + vec3(0.036, 0.028, 0.018), convex_edge * 0.85);
	vec3 warm_cavity = mix(vec3(0.72, 0.56, 0.42), vec3(0.64, 0.40, 0.30), mars_mix);
	albedo = mix(albedo, albedo * warm_cavity, concave_crev * 0.52);

	// Drifting high-altitude cloud shadow wash with Soft Focus & Settlement Clear-Mask (#124-1)
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		float clear_mask = eval_clear_mask(wp.xz);
		vec2 cuv = wp.xz * 0.045 + cloud_shadow_offset + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
		cloud_shade = 1.0 - smoothstep(0.45, 0.78, fbm(cuv)) * cloud_shadow_opacity * clear_mask;
	}

	float ao = clamp(mix(0.42, 1.04, v_vcol.b), 0.38, 1.04);
	vec3 col = albedo * ao * cloud_shade;

	// Distance-only Painterly Aerial Perspective (Far horizon only on Mars!)
	float cam_dist = length(CAMERA_POSITION_WORLD - wp);
	float aerial_t = smoothstep(mix(260.0, 280.0, mars_mix), mix(720.0, 760.0, mars_mix), cam_dist) * aerial_strength * 0.55;
	col = mix(col, aerial_color, aerial_t);

	ALBEDO = clamp(col, vec3(0.02), vec3(0.98));
	ROUGHNESS = rough;
	AO = clamp(v_vcol.b, 0.42, 1.0);
	METALLIC = 0.0;
	SPECULAR = 0.22;
	// Subtle, non-blinding alpine snow subsurface scattering (#124-4: strictly <= 0.22!)
	BACKLIGHT = vec3(0.15, 0.20, 0.24) * clamp(snow_mask, 0.0, 1.0);
}
