shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 — Opaque-Pipeline Forward+ SSR Ocean, Crystal Pond & Flowing River Shader
// NO screen_texture / depth_texture / ALPHA -> stays 100% in the Opaque Forward+ pipeline
// so Screen-Space Reflections (SSR) reflect alpine peaks, trees & golden sun directly!
// Driven by baked 512x512 coast_sdf.png (R=coast_sdf, G=water_depth, B=river_mask, A=land_mask).

uniform sampler2D coast_sdf : filter_linear, repeat_disable;
uniform vec2 terrain_min = vec2(-24.0, -21.0);
uniform vec2 terrain_max = vec2(24.0, 21.0);

// Driven directly by C# WaterStyleProfile & AtmosphereProfile
uniform vec3 shallow_tint : source_color = vec3(0.141, 0.616, 0.600); // #249D99 sparkling turquoise
uniform vec3 mid_ocean    : source_color = vec3(0.055, 0.355, 0.510);
uniform vec3 deep_marine  : source_color = vec3(0.035, 0.173, 0.286); // #092C49 deep marine
uniform vec3 river_tint   : source_color = vec3(0.160, 0.660, 0.680);
uniform vec3 foam_color   : source_color = vec3(0.96, 0.98, 1.00);

uniform float caustics_intensity : hint_range(0.0, 1.5) = 0.55;
uniform float wave_amplitude : hint_range(0.0, 0.4) = 0.14;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.28;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.35;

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

float wave_height(vec2 p, float t, float river_flow) {
	// Flowing river ripples drift southward (+Z) while ocean waves roll gently
	vec2 flow_p = p + vec2(0.0, -t * 1.15 * river_flow);
	float h = vnoise(flow_p * 1.25 + vec2(t * 0.28, -t * 0.20)) * 0.52;
	h += vnoise(flow_p * 2.65 + vec2(-t * 0.24, t * 0.34)) * 0.36;
	h += 0.12 * sin(flow_p.x * 2.8 + flow_p.y * 2.1 - t * 2.1);
	return h;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float amp = 0.008 + wave_amplitude * 0.04;
	VERTEX.y += amp * sin(v_world_pos.x * 1.3 + TIME * 1.5) * cos(v_world_pos.z * 1.4 - TIME * 1.2);
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;
	float t = TIME;

	vec2 uv = (wp_xz - terrain_min) / (terrain_max - terrain_min);
	float edge_d = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
	float in_bounds = smoothstep(0.01, 0.10, edge_d);
	vec4 cs = texture(coast_sdf, clamp(uv, vec2(0.001), vec2(0.999)));

	// Decode signed coastline distance (m) and water depth (m)
	float sdf_m = mix(12.0, cs.r * 16.0 - 6.0, in_bounds);
	float water_depth_m = mix(4.2, cs.g * 4.2, in_bounds);
	float river_mask = cs.b * in_bounds * smoothstep(1.2, -0.3, sdf_m);
	float land_mask = cs.a * in_bounds;

	// Animated multi-octave water normals
	float eps = 0.06;
	float h0 = wave_height(wp_xz, t, river_mask);
	float hx = wave_height(wp_xz + vec2(eps, 0.0), t, river_mask);
	float hz = wave_height(wp_xz + vec2(0.0, eps), t, river_mask);
	vec3 ripple_nrm = normalize(vec3((h0 - hx) * 0.22 / eps, 1.0, (h0 - hz) * 0.22 / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = mix(0.46, 0.62, river_mask);

	// Distance- & depth-driven Turquoise (#249D99) -> Cerulean -> Deep Marine (#092C49) (seamless!)
	float open_sea_t = mix(1.0, smoothstep(2.4, 8.8, sdf_m), in_bounds);
	float depth_t = smoothstep(0.08, 2.35, water_depth_m);
	float coast_shallow = (1.0 - smoothstep(0.0, 3.8, max(sdf_m, 0.0))) * in_bounds;

	vec3 ocean_col = mix(shallow_tint, mid_ocean, clamp(depth_t * 0.78 + (1.0 - coast_shallow) * 0.35, 0.0, 1.0));
	ocean_col = mix(ocean_col, deep_marine, open_sea_t);

	// Sparkling crystal pond & meandering mountain-to-sea river tint
	float inland_water = clamp(river_mask + land_mask * smoothstep(0.02, 0.55, water_depth_m), 0.0, 1.0);
	vec3 water_col = mix(ocean_col, river_tint, inland_water * 0.72);

	// Animated Voronoi underwater caustics in turquoise shallows, crystal pond & river!
	float shallow_caust_zone = max(coast_shallow * smoothstep(1.9, 0.05, water_depth_m), inland_water);
	if (caustics_intensity > 0.01 && shallow_caust_zone > 0.01) {
		vec2 caust_p = wp_xz * 1.95 + vec2(0.0, -t * 0.65 * river_mask) + vec2(t * 0.14, -t * 0.11);
		float caust = voronoi_caustics(caust_p, t);
		water_col += vec3(0.42, 0.92, 0.88) * caust * shallow_caust_zone * caustics_intensity * 0.68;
	}

	// Animated organic shoreline surf waves & lacy white seafoam (ZERO straight hex lines!)
	float foam_n = vnoise(wp_xz * 3.8 + vec2(t * 0.24, -t * 0.30));
	float surf_wave = 0.5 + 0.5 * sin(sdf_m * 7.2 - t * 2.4 + foam_n * 2.2);
	float coast_band = smoothstep(1.35, -0.10, sdf_m) * smoothstep(-0.65, 0.05, sdf_m) * (1.0 - open_sea_t);
	float surf_foam = coast_band * smoothstep(0.46, 0.82, surf_wave * 0.65 + foam_n * 0.55);
	// Direct shore edge crest foam
	float edge_foam = smoothstep(0.32, 0.02, water_depth_m) * smoothstep(0.35, 0.72, foam_n + 0.25) * in_bounds * (1.0 - open_sea_t);
	// Subtle sparkling whitewater streaks along the flowing river!
	float river_foam = river_mask * smoothstep(0.62, 0.88, vnoise(wp_xz * 4.6 + vec2(0.0, -t * 2.1))) * 0.55;
	float total_foam = clamp(max(max(surf_foam * 0.78, edge_foam * 0.82), river_foam), 0.0, 0.92);

	// Pillar 5: Drifting world-space fBM cloud shadows synchronized with Terrain!
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cloud_uv = wp_xz * 0.075 + vec2(t * cloud_drift_speed * 0.18, t * cloud_drift_speed * 0.11);
		float cn = fbm_cloud(cloud_uv);
		cloud_shade = 1.0 - smoothstep(0.46, 0.74, cn) * cloud_shadow_opacity * 0.88;
	}

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	vec3 final_col = mix(water_col * cloud_shade, foam_color * mix(0.85, 1.0, cloud_shade), total_foam);

	ALBEDO = final_col;
	ROUGHNESS = mix(0.045, 0.42, total_foam);
	METALLIC = 0.0;
	SPECULAR = mix(0.86, 1.0, fresnel);
}
