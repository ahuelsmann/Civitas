shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #115 + #124 — Painterly Coastal Ocean & Flow-Map Carved River Water Shader
// - Dual-phase Flow-Map directional river currents & foam streaks (#124-5)
// - Subtle, non-blinding turquoise shallow-water Subsurface Scattering (#124-4)
// - Coherent drifting cloud shadows with Soft Focus & Settlement Clear-Mask (#124-1)
// - Distance-only Painterly Aerial Perspective, zero foreground milkiness (#124-6)

uniform sampler2D coast_sdf : filter_linear, repeat_disable;
uniform vec2 terrain_min = vec2(-76.0, -66.0);
uniform vec2 terrain_max = vec2(76.0, 66.0);

uniform vec3 shallow_tint : source_color = vec3(0.18, 0.56, 0.52);
uniform vec3 shoal_sand   : source_color = vec3(0.68, 0.58, 0.34);
uniform vec3 mid_ocean    : source_color = vec3(0.07, 0.25, 0.36);
uniform vec3 deep_marine  : source_color = vec3(0.04, 0.14, 0.25);
uniform vec3 river_tint   : source_color = vec3(0.14, 0.48, 0.46);
uniform vec3 foam_color   : source_color = vec3(0.92, 0.94, 0.90);
uniform vec3 sky_sheen_color : source_color = vec3(0.46, 0.62, 0.74);

uniform float caustics_intensity : hint_range(0.0, 1.5) = 0.38;
uniform float wave_amplitude : hint_range(0.0, 0.4) = 0.05;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.16;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.22;
uniform vec2 cloud_shadow_offset = vec2(0.0, 0.0);
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4];

uniform vec3 aerial_color : source_color = vec3(0.46, 0.62, 0.82);
uniform float aerial_strength : hint_range(0.0, 0.65) = 0.0;
uniform float night_shimmer : hint_range(0.0, 1.0) = 0.0;

varying vec3 v_world_pos;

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
	vec2 p1 = p * 1.35 + vec2(t * 0.22, -t * 0.16);
	vec2 p2 = p * 1.95 + vec2(-t * 0.18, t * 0.25);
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
			vec2 o1 = 0.5 + 0.38 * sin(t * 0.62 + 6.2831 * vec2(h1, fract(h1 * 17.3)));
			d1 = min(d1, length(g + o1 - f1 - 0.5));
			float h2 = hash21(i2 + g + vec2(19.7, 7.3));
			vec2 o2 = 0.5 + 0.38 * sin(-t * 0.52 + 6.2831 * vec2(h2, fract(h2 * 13.7)));
			d2 = min(d2, length(g + o2 - f2 - 0.5));
		}
	}
	float ridge1 = pow(clamp(d1 * 1.15, 0.0, 1.0), 2.8);
	float ridge2 = pow(clamp(d2 * 1.15, 0.0, 1.0), 2.6);
	return clamp((ridge1 * 0.58 + ridge2 * 0.54) * 1.30, 0.0, 1.0);
}

// Dual-phase Flow-Map advection for seamless downstream river currents (#124-5)
float flow_map_noise(vec2 p, vec2 flow_dir, float t) {
	float p0 = fract(t * 0.35);
	float p1 = fract(t * 0.35 + 0.5);
	float w = abs(2.0 * p0 - 1.0);
	float n0 = vnoise(p - flow_dir * p0 * 3.6);
	float n1 = vnoise(p - flow_dir * p1 * 3.6 + vec2(5.3, -2.7));
	return mix(n0, n1, w);
}

float wind_ripple(vec2 p, float t, float river_flow) {
	// Broad, silky painterly watercolor swells (eliminates harsh crinkled aluminum-foil glare!)
	vec2 flow_dir = vec2(0.18 * sin(p.y * 0.16), 1.0);
	vec2 fp = p - flow_dir * (t * 0.85 * river_flow);
	float h = vnoise(fp * 0.42 + vec2(t * 0.11, -t * 0.08)) * 0.58;
	h += vnoise(fp * 1.15 + vec2(-t * 0.14, t * 0.15)) * 0.32;
	h += vnoise(fp * 2.35 + vec2(t * 0.16, t * 0.10)) * 0.10;
	return h;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float amp = 0.003 + wave_amplitude * 0.022;
	VERTEX.y += amp * sin(v_world_pos.x * 0.8 + TIME * 1.1) * cos(v_world_pos.z * 0.85 - TIME * 0.9);
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;
	float t = TIME;

	vec2 uv = (wp_xz - terrain_min) / (terrain_max - terrain_min);
	float edge_d = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
	float in_bounds = smoothstep(0.01, 0.10, edge_d);
	vec4 cs = texture(coast_sdf, clamp(uv, vec2(0.001), vec2(0.999)));

	float sdf_m = mix(12.0, cs.r * 16.0 - 6.0, in_bounds);
	float water_depth_m = mix(4.2, cs.g * 4.2, in_bounds);
	float river_mask = cs.b * in_bounds * smoothstep(1.2, -0.3, sdf_m);
	float land_mask = cs.a * in_bounds;

	// Silky painterly wind-rippled water normals (smooth warm shimmer, ZERO crinkled foil glare!)
	float eps = 0.14;
	float h0 = wind_ripple(wp_xz, t, river_mask);
	float hx = wind_ripple(wp_xz + vec2(eps, 0.0), t, river_mask);
	float hz = wind_ripple(wp_xz + vec2(0.0, eps), t, river_mask);
	vec3 ripple_nrm = normalize(vec3((h0 - hx) * 0.16 / eps, 1.0, (h0 - hz) * 0.16 / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = mix(0.16, 0.28, river_mask);

	// Painterly Watercolor Ocean with subtle underwater bathymetry ridges & jewel turquoise shelves!
	float wash = fbm_soft(wp_xz * 0.065 + vec2(t * 0.012, -t * 0.009));
	float bathy = fbm_soft(wp_xz * 0.018 + vec2(2.4, -1.7));
	float detail_wash = vnoise(wp_xz * 0.34 + vec2(-t * 0.02, t * 0.018));

	float open_sea_t = mix(1.0, smoothstep(1.4, 7.2, sdf_m), in_bounds);
	float depth_t = smoothstep(0.05, 1.95, water_depth_m);
	float coast_shallow = (1.0 - smoothstep(0.0, 2.8, max(sdf_m, 0.0))) * in_bounds;

	float sand_shoal_t = smoothstep(0.65, 0.04, water_depth_m) * coast_shallow * (1.0 - river_mask * 0.85);
	vec3 coastal_col = mix(shallow_tint, shoal_sand, sand_shoal_t * 0.52);

	vec3 ocean_col = mix(coastal_col, mid_ocean, clamp(depth_t * 0.80 + (1.0 - coast_shallow) * 0.36, 0.0, 1.0));
	vec3 abyss_col = deep_marine * mix(vec3(0.68, 0.80, 1.08), vec3(1.12, 1.14, 1.04), smoothstep(0.22, 0.78, bathy * 0.65 + wash * 0.35));
	ocean_col = mix(ocean_col, abyss_col, open_sea_t);
	ocean_col *= mix(0.92, 1.08, detail_wash);

	// Sunken emerald-turquoise meandering river with subtle mossy bank-edge darkening
	float inland_water = clamp(river_mask + land_mask * smoothstep(0.02, 0.55, water_depth_m), 0.0, 1.0);
	float bank_shadow = smoothstep(0.28, 0.03, water_depth_m) * inland_water;
	vec3 r_col = mix(river_tint, river_tint * vec3(0.62, 0.72, 0.64), bank_shadow * 0.55);
	vec3 water_col = mix(ocean_col, r_col, inland_water * 0.88);

	// Subtle, non-blinding Turquoise Shallow-Water Subsurface Scattering (#124-4: strictly clamped <= 0.24!)
	float shallow_sss_zone = coast_shallow * smoothstep(1.35, 0.06, water_depth_m) * (1.0 - river_mask * 0.6);
	float sss_amount = clamp(shallow_sss_zone * (0.16 + 0.08 * detail_wash) * (1.0 - night_shimmer * 0.75), 0.0, 0.24);
	water_col += vec3(0.08, 0.42, 0.40) * sss_amount;

	// Subtle underwater sunlit Voronoi caustics in shallow turquoise coves, ponds & rivers (+12% sunlit lift, depth-attenuated)
	float shallow_caust_zone = max(coast_shallow * smoothstep(1.65, 0.05, water_depth_m), inland_water * smoothstep(1.4, 0.05, water_depth_m));
	if (caustics_intensity > 0.01 && shallow_caust_zone > 0.01) {
		vec2 caust_p = wp_xz * 1.45 + vec2(0.0, -t * 0.38 * river_mask);
		float caust = voronoi_caustics(caust_p, t);
		water_col += vec3(0.24, 0.56, 0.52) * caust * shallow_caust_zone * caustics_intensity * mix(0.32, 0.10, night_shimmer);
	}

	// Crisp dual-band animated storybook shoreline surf foam (guarded so open ocean skips 4 vnoise taps!)
	float delicate_foam = 0.0;
	float subtle_lap = 0.0;
	if (open_sea_t < 0.98 && in_bounds > 0.01) {
		float foam_noise = fbm_soft(wp_xz * 1.45 + vec2(t * 0.14, -t * 0.12));
		float fine_lace = vnoise(wp_xz * 4.2 - vec2(t * 0.20, t * 0.15));
		float shore_contact = smoothstep(0.28, 0.02, water_depth_m + (foam_noise - 0.5) * 0.16) * in_bounds * (1.0 - open_sea_t);
		delicate_foam = shore_contact * smoothstep(0.26, 0.68, foam_noise * 0.65 + fine_lace * 0.45) * 0.85;

		float lap_wave = sin((sdf_m + (foam_noise - 0.5) * 0.85) * 3.8 - t * 1.15);
		float lap_fade = smoothstep(1.35, 0.14, sdf_m) * smoothstep(-0.08, 0.18, sdf_m) * (1.0 - open_sea_t);
		subtle_lap = smoothstep(0.76, 0.94, lap_wave) * smoothstep(0.40, 0.74, fine_lace) * lap_fade * 0.52;
	}

	// Animated Flow-Map River Currents (guarded so open ocean skips 4 vnoise taps!)
	float river_streak = 0.0;
	if (river_mask > 0.01) {
		vec2 river_flow_dir = vec2(0.22 * sin(wp_xz.y * 0.18), 1.0);
		float flow_a = flow_map_noise(wp_xz * vec2(3.6, 1.4), river_flow_dir, t * 1.35);
		float flow_b = flow_map_noise(wp_xz * vec2(6.2, 2.2) + vec2(2.1, -3.4), river_flow_dir, t * 1.85);
		river_streak = river_mask * smoothstep(0.62, 0.88, flow_a * 0.62 + flow_b * 0.38) * mix(0.48, 0.16, night_shimmer);
	}

	float total_foam = clamp(max(max(delicate_foam, subtle_lap), river_streak), 0.0, 0.78);

	// Coherent drifting cloud shadows with Soft Focus & Settlement Clear-Mask (#124-1)
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		float clear_mask = eval_clear_mask(wp_xz);
		vec2 cloud_uv = wp_xz * 0.045 + cloud_shadow_offset + vec2(t * cloud_drift_speed * 0.14, t * cloud_drift_speed * 0.08);
		cloud_shade = 1.0 - smoothstep(0.45, 0.78, fbm_soft(cloud_uv)) * cloud_shadow_opacity * 0.85 * clear_mask;
	}

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	vec3 effective_foam = mix(foam_color, vec3(0.40, 0.56, 0.76), night_shimmer * 0.70);
	vec3 final_col = mix(water_col * cloud_shade, effective_foam, total_foam);
	// #129: Clamp grazing sky sheen near coasts & shallows so shorelines stay crisp & readable when panning into the sun!
	float coast_glare_guard = 1.0 - coast_shallow * 0.58;
	float sheen_w = mix(0.20, 0.12, night_shimmer * (0.45 + 0.55 * inland_water)) * coast_glare_guard;
	final_col = mix(final_col, sky_sheen_color, fresnel * sheen_w * (1.0 - total_foam));

	// Horizon-only Painterly Aerial Perspective (ZERO milky veil even at 840m global overview!)
	float cam_dist = length(CAMERA_POSITION_WORLD - v_world_pos);
	float aerial_t = smoothstep(780.0, 1950.0, cam_dist) * aerial_strength * 0.32;
	final_col = mix(final_col, aerial_color, aerial_t);

	vec3 night_emit = vec3(0.0);
	if (night_shimmer > 0.001) {
		float shimmer_zone = max(inland_water, coast_shallow * 0.32);
		if (shimmer_zone > 0.02) {
			float moon_wave = 0.5 + 0.5 * sin(wp_xz.x * 1.3 + t * 0.65) * cos(wp_xz.y * 1.6 - t * 0.85);
			night_emit = vec3(0.07, 0.24, 0.48) * shimmer_zone * (0.09 + 0.11 * moon_wave) * night_shimmer;
		}
		night_emit += vec3(0.18, 0.36, 0.62) * fresnel * 0.07 * night_shimmer * (1.0 - inland_water * 0.5);
	}

	ALBEDO = final_col;
	EMISSION = effective_foam * total_foam * mix(0.03, 0.005, night_shimmer) + night_emit;
	// #129: Silky painterly water roughness & bounded specular (eliminates blinding white mirror blowout on sunny bays!)
	float shore_rough = mix(0.36, 0.48, coast_shallow);
	float base_rough = mix(shore_rough, 0.46, night_shimmer * (0.50 + 0.50 * inland_water));
	ROUGHNESS = mix(base_rough, 0.72, total_foam);
	METALLIC = 0.0;
	float day_spec = mix(0.24, 0.13, coast_shallow) + fresnel * 0.12 * coast_glare_guard;
	SPECULAR = mix(day_spec, 0.12, night_shimmer * (0.55 + 0.45 * inland_water));
}
