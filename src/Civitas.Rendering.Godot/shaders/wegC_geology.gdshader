shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #115 — Humankind 1/2 Sculpted Geology Shader (Alpine Massifs, Stepped Mesa Cliffs & Coastal Crags)
// - Vertical fluted rock striations + horizontal sedimentary strata
// - Crisp snow-draped ledges & cool azure-slate crevices on Alpine Peaks (mode = 0)
// - Warm terracotta/ochre/sienna stratified cliff walls & sunlit plateau dust on Mesas (mode = 1)
// - Weathered sea-granite & mossy cap on Coastal Cliffs (mode = 2)
// - Bold domain-warped gouache/watercolor pigment washes (zero black comic outlines!)

uniform int geology_mode = 0; // 0 = Alpine Massif, 1 = Terracotta Mesa, 2 = Coastal Cliff
uniform float exoplanet_mix : hint_range(0.0, 1.0) = 0.0;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;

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

	// Triplanar-style vertical flutes & horizontal rock strata
	vec2 side_uv = (abs(wn.x) > abs(wn.z)) ? wp.zy : wp.xy;
	float macro_wash = fbm(wp.xz * 0.18 + vec2(2.1, -1.4));
	float flute_n = vnoise(vec2(side_uv.x * 2.8 + macro_wash * 1.4, side_uv.y * 0.55));
	float crack_n = abs(vnoise(side_uv * vec2(3.6, 1.2) + vec2(macro_wash * 2.0, 0.0)) - 0.5) * 2.0;
	float strata = 0.5 + 0.5 * sin(wp.y * 4.8 + macro_wash * 3.4 + flute_n * 1.4);
	float strata_fine = 0.5 + 0.5 * sin(wp.y * 12.5 + flute_n * 2.2);

	// Painterly gouache brush-stroke texture & subtle warm/cool pigment pooling
	vec2 warp = vec2(macro_wash - 0.5, flute_n - 0.5) * 1.2;
	float brush = fbm((wp.xz + warp) * 0.72 + vec2(0.0, wp.y * 0.35));
	float edge_pool = 1.0 - 0.14 * smoothstep(0.18, 0.42, abs(brush - 0.5) * 2.0);
	vec3 pigment_temp = mix(vec3(0.90, 0.94, 1.08), vec3(1.10, 1.02, 0.90), smoothstep(0.22, 0.78, brush));

	vec3 albedo = vec3(0.25);
	float rough = 0.86;

	if (geology_mode == 0) {
		// ALPINE MASSIF (Humankind Image 2: dark umber-granite fluted cliffs + crisp snow-draped ledges + cool azure shadows!)
		vec3 rock_crevice = mix(vec3(0.075, 0.068, 0.092), vec3(0.090, 0.068, 0.175), exoplanet_mix);
		vec3 rock_mid     = mix(vec3(0.225, 0.188, 0.168), vec3(0.215, 0.180, 0.315), exoplanet_mix);
		vec3 rock_sunlit  = mix(vec3(0.415, 0.340, 0.275), vec3(0.365, 0.315, 0.465), exoplanet_mix);

		float rock_val = clamp(flute_n * 0.45 + strata * 0.32 + v_vcol.r * 0.35 - (1.0 - crack_n) * 0.18, 0.0, 1.0);
		vec3 rock_col = mix(rock_crevice, rock_mid, smoothstep(0.12, 0.58, rock_val));
		rock_col = mix(rock_col, rock_sunlit, smoothstep(0.54, 0.92, rock_val));
		// Warm ochre mineral veins along horizontal strata
		vec3 ochre_vein = mix(vec3(0.44, 0.30, 0.19), vec3(0.38, 0.25, 0.42), exoplanet_mix);
		rock_col = mix(rock_col, ochre_vein, smoothstep(0.64, 0.88, strata_fine) * steep * 0.34);

		// Crisp snow-draped upper ledges & ridges ONLY — steep vertical cliffs stay dramatic dark fluted granite (Humankind Image 2!)
		float snow_ledge = clamp(
			smoothstep(0.56, 0.78, up) * smoothstep(2.4, 5.2, wp.y) * 1.15
			+ v_vcol.g * smoothstep(0.46, 0.72, up) * 0.55
			- steep * 0.65,
			0.0, 1.0
		);
		float snow_mask = smoothstep(0.42, 0.64, snow_ledge + (brush - 0.5) * 0.16);

		vec3 snow_shadow = mix(vec3(0.40, 0.54, 0.82), vec3(0.22, 0.58, 0.88), exoplanet_mix);
		vec3 snow_sun    = mix(vec3(0.96, 0.97, 1.00), vec3(0.76, 0.96, 1.00), exoplanet_mix);
		vec3 snow_col = mix(snow_shadow, snow_sun, smoothstep(0.28, 0.78, up * 0.75 + v_vcol.r * 0.30));

		albedo = mix(rock_col * pigment_temp * edge_pool, snow_col, snow_mask);
		rough = mix(0.88, 0.46, snow_mask);
	} else if (geology_mode == 1) {
		// STEPPED TERRACOTTA / OCHRE MESA CLIFFS (Humankind Image 3!)
		vec3 cliff_dark  = mix(vec3(0.240, 0.085, 0.048), vec3(0.245, 0.082, 0.185), exoplanet_mix);
		vec3 cliff_terra = mix(vec3(0.515, 0.210, 0.105), vec3(0.495, 0.185, 0.305), exoplanet_mix);
		vec3 cliff_ochre = mix(vec3(0.715, 0.415, 0.185), vec3(0.680, 0.345, 0.405), exoplanet_mix);
		vec3 plateau_top = mix(vec3(0.545, 0.445, 0.210), vec3(0.395, 0.355, 0.460), exoplanet_mix);
		vec3 plateau_olive = mix(vec3(0.315, 0.385, 0.145), vec3(0.185, 0.365, 0.345), exoplanet_mix);

		float cliff_val = clamp(strata * 0.50 + flute_n * 0.34 + v_vcol.r * 0.24 - (1.0 - crack_n) * 0.18, 0.0, 1.0);
		vec3 cliff_col = mix(cliff_dark, cliff_terra, smoothstep(0.15, 0.55, cliff_val));
		cliff_col = mix(cliff_col, cliff_ochre, smoothstep(0.52, 0.90, cliff_val));
		// Vertical fluted shadow grooves on steep canyon walls
		cliff_col *= mix(0.72, 1.08, clamp(flute_n * 0.7 + 0.3, 0.0, 1.0));

		float top_mask = smoothstep(0.54, 0.80, up * 0.85 + v_vcol.g * 0.35);
		vec3 top_col = mix(plateau_top, plateau_olive, smoothstep(0.35, 0.78, macro_wash));

		albedo = mix(cliff_col, top_col, top_mask) * pigment_temp * edge_pool;
		rough = 0.88;
	} else {
		// CRAGGY COASTAL SEA-CLIFFS & ROCKY OUTCROPS
		vec3 wet_base  = mix(vec3(0.085, 0.105, 0.125), vec3(0.095, 0.085, 0.185), exoplanet_mix);
		vec3 granite   = mix(vec3(0.245, 0.240, 0.245), vec3(0.235, 0.215, 0.335), exoplanet_mix);
		vec3 warm_rim  = mix(vec3(0.420, 0.370, 0.305), vec3(0.380, 0.330, 0.460), exoplanet_mix);
		vec3 moss_cap  = mix(vec3(0.175, 0.285, 0.105), vec3(0.115, 0.285, 0.265), exoplanet_mix);

		vec3 rock = mix(wet_base, granite, smoothstep(-0.15, 0.85, wp.y));
		rock = mix(rock, warm_rim, smoothstep(0.45, 0.88, strata * 0.6 + flute_n * 0.4));
		float moss_mask = smoothstep(0.58, 0.82, up) * smoothstep(0.45, 1.25, wp.y);
		albedo = mix(rock, moss_cap, moss_mask * 0.72) * pigment_temp * edge_pool;
		rough = mix(0.45, 0.88, smoothstep(-0.05, 0.55, wp.y));
	}

	// Drifting high-altitude cloud shadow wash
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cuv = wp.xz * 0.048 + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
		cloud_shade = 1.0 - smoothstep(0.46, 0.78, fbm(cuv)) * cloud_shadow_opacity;
	}

	float ao = clamp(mix(0.42, 1.04, v_vcol.b), 0.38, 1.04);
	ALBEDO = clamp(albedo * ao * cloud_shade, vec3(0.02), vec3(0.98));
	ROUGHNESS = rough;
	AO = clamp(v_vcol.b, 0.42, 1.0);
	METALLIC = 0.0;
	SPECULAR = 0.22;
}
