shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 Weg C — Serene Glassy Pastel-Turquoise Water (Tiny Glade / Bad North / Dorfromantik)
// Pass 2: Rich jewel-pastel turquoise-cerulean linear colors + crisp animated concentric white wave rings
// + authentic directional sunlit water sparkles (ZERO random white dots!) + clean SSR reflections.

uniform sampler2D coast_sdf : filter_linear, repeat_disable;
uniform vec2 terrain_min = vec2(-24.0, -21.0);
uniform vec2 terrain_max = vec2(24.0, 21.0);

uniform vec3 shallow_tint : source_color = vec3(0.28, 0.80, 0.76); // luminous pastel turquoise
uniform vec3 mid_ocean    : source_color = vec3(0.14, 0.56, 0.72); // serene lagoon teal-blue
uniform vec3 deep_marine  : source_color = vec3(0.10, 0.38, 0.62); // calm rich cerulean
uniform vec3 river_tint   : source_color = vec3(0.32, 0.82, 0.78); // crystal pond & river aqua
uniform vec3 foam_color   : source_color = vec3(0.97, 0.99, 1.00); // crisp ivory-white wave rings
uniform vec3 sky_sheen_color : source_color = vec3(0.45, 0.72, 0.88); // day sky / sunset rose-gold / night moonlight

uniform float caustics_intensity : hint_range(0.0, 1.5) = 0.42;
uniform float wave_amplitude : hint_range(0.0, 0.4) = 0.06;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.12;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.24;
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
	return 0.58 * vnoise(p) + 0.28 * vnoise(p * 2.05 + vec2(4.7, 1.9)) + 0.14 * vnoise(p * 4.10 - vec2(2.3, 6.4));
}

float voronoi_caustics(vec2 p, float t) {
	vec2 p1 = p * 1.30 + vec2(t * 0.32, -t * 0.22);
	vec2 p2 = p * 1.85 + vec2(-t * 0.26, t * 0.35);
	float w1 = abs(sin(p1.x + sin(p1.y * 1.2 + t * 0.68)) + cos(p1.y + cos(p1.x * 1.1 - t * 0.52)));
	float w2 = abs(sin(p2.x - cos(p2.y * 1.15 - t * 0.60)) + cos(p2.y + sin(p2.x * 1.3 + t * 0.45)));
	float c1 = pow(clamp(1.0 - w1 * 0.58, 0.0, 1.0), 2.8);
	float c2 = pow(clamp(1.0 - w2 * 0.58, 0.0, 1.0), 2.6);
	return clamp(c1 * 0.60 + c2 * 0.46, 0.0, 1.0);
}

float silky_wave(vec2 p, float t, float river_flow) {
	vec2 fp = p + vec2(0.0, -t * 0.85 * river_flow);
	float h = vnoise(fp * 0.62 + vec2(t * 0.16, -t * 0.12)) * 0.60;
	h += vnoise(fp * 1.38 + vec2(-t * 0.14, t * 0.18)) * 0.30;
	h += 0.10 * sin(fp.x * 1.5 + fp.y * 1.2 - t * 1.35);
	return h;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float amp = 0.004 + wave_amplitude * 0.025;
	VERTEX.y += amp * sin(v_world_pos.x * 0.9 + TIME * 1.2) * cos(v_world_pos.z * 0.95 - TIME * 1.0);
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

	// Silky, serene broad water normals for glassy reflections & sun shimmer
	float eps = 0.09;
	float h0 = silky_wave(wp_xz, t, river_mask);
	float hx = silky_wave(wp_xz + vec2(eps, 0.0), t, river_mask);
	float hz = silky_wave(wp_xz + vec2(0.0, eps), t, river_mask);
	vec3 ripple_nrm = normalize(vec3((h0 - hx) * 0.18 / eps, 1.0, (h0 - hz) * 0.18 / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = mix(0.28, 0.40, river_mask);

	// Painterly Watercolor Turquoise -> Lagoon Teal -> Deep Cerulean/Cobalt depth transition
	float open_sea_t = mix(1.0, smoothstep(2.4, 9.2, sdf_m), in_bounds);
	float depth_t = smoothstep(0.06, 2.25, water_depth_m);
	float coast_shallow = (1.0 - smoothstep(0.0, 4.4, max(sdf_m, 0.0))) * in_bounds;
	float watercolor_wash = fbm_soft(wp_xz * 0.095 + vec2(t * 0.02, -t * 0.015));

	vec3 ocean_col = mix(shallow_tint, mid_ocean, clamp(depth_t * 0.72 + (1.0 - coast_shallow) * 0.36, 0.0, 1.0));
	vec3 deep_cobalt = deep_marine * vec3(0.76, 0.86, 1.12);
	ocean_col = mix(ocean_col, mix(deep_marine, deep_cobalt, smoothstep(0.30, 0.78, watercolor_wash)), open_sea_t);

	// Crystal pond & meandering river
	float inland_water = clamp(river_mask + land_mask * smoothstep(0.02, 0.55, water_depth_m), 0.0, 1.0);
	vec3 water_col = mix(ocean_col, river_tint, inland_water * 0.80);

	// Gentle sunlit caustics in shallow turquoise coves, duck pond & river (subtly softened at night)
	float shallow_caust_zone = max(coast_shallow * smoothstep(1.9, 0.05, water_depth_m), inland_water);
	if (caustics_intensity > 0.01 && shallow_caust_zone > 0.01) {
		vec2 caust_p = wp_xz * 1.65 + vec2(0.0, -t * 0.45 * river_mask) + vec2(t * 0.10, -t * 0.08);
		float caust = voronoi_caustics(caust_p, t);
		water_col += vec3(0.32, 0.82, 0.78) * caust * shallow_caust_zone * caustics_intensity * mix(0.42, 0.16, night_shimmer);
	}

	// CRISP STYLIZED CONCENTRIC WHITE WAVE RINGS (Bad North / Dorfromantik signature!)
	float wobble = (vnoise(wp_xz * 1.35 + vec2(t * 0.18, -t * 0.15)) - 0.5) * 0.36;
	float ring_phase = sin((sdf_m + wobble) * 6.8 - t * 1.85);
	float ring_fade = smoothstep(2.25, 0.05, sdf_m) * smoothstep(-0.22, 0.06, sdf_m) * (1.0 - open_sea_t);
	float crisp_rings = smoothstep(0.76, 0.90, ring_phase) * ring_fade * 0.90;

	// Clean crisp white shore-contact foam collar
	float edge_wobble = (vnoise(wp_xz * 3.2 - vec2(t * 0.2, t * 0.16)) - 0.5) * 0.08;
	float shore_collar = smoothstep(0.20, 0.03, water_depth_m + edge_wobble) * in_bounds * (1.0 - open_sea_t) * 0.94;

	// Delicate stylized whitewater ribbons along the flowing river (softened at night to avoid bright white glare!)
	float river_streak = river_mask * smoothstep(0.68, 0.86, vnoise(wp_xz * 3.4 + vec2(0.0, -t * 1.65))) * mix(0.54, 0.22, night_shimmer);

	// Subtle animated concentric pond ripple rings around ducks & lotus lily pads (inland ponds)
	float pond_ripple = 0.0;
	if (inland_water > 0.05) {
		vec2 cell_id = floor(wp_xz * 1.15);
		vec2 cell_f = fract(wp_xz * 1.15) - 0.5;
		float h_seed = hash21(cell_id);
		vec2 center_off = (vec2(h_seed, hash21(cell_id + vec2(17.3, 9.1))) - 0.5) * 0.42;
		float d_rip = length(cell_f - center_off);
		float rip_t = fract(t * 0.34 + h_seed * 4.0);
		float rip_ring = exp(-pow((d_rip - rip_t * 0.46) * 26.0, 2.0)) * (1.0 - rip_t);
		pond_ripple = rip_ring * inland_water * (1.0 - river_mask * 0.55) * 0.52;
	}

	float total_foam = clamp(max(max(max(crisp_rings, shore_collar), river_streak), pond_ripple), 0.0, 0.95);

	// Subtle drifting cloud shadow
	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cloud_uv = wp_xz * 0.068 + vec2(t * cloud_drift_speed * 0.15, t * cloud_drift_speed * 0.09);
		cloud_shade = 1.0 - smoothstep(0.48, 0.78, fbm_soft(cloud_uv)) * cloud_shadow_opacity * 0.78;
	}

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.4);
	// Soften foam color to cool moonlit silver-blue at night so river/shore never blows out to white
	vec3 effective_foam = mix(foam_color, vec3(0.44, 0.62, 0.82), night_shimmer * 0.68);
	vec3 final_col = mix(water_col * cloud_shade, effective_foam, total_foam);
	// Soft sky / sunset rose-gold / serene moonlight reflection sheen at grazing angles
	float sheen_w = mix(0.34, 0.18, night_shimmer * (0.45 + 0.55 * inland_water));
	final_col = mix(final_col, sky_sheen_color, fresnel * sheen_w * (1.0 - total_foam));

	// Serene moonlit river & pond shimmer in Night mode (soft cobalt-silver glow, zero harsh glare!)
	vec3 night_emit = vec3(0.0);
	if (night_shimmer > 0.001) {
		float shimmer_zone = max(inland_water, coast_shallow * 0.36);
		if (shimmer_zone > 0.02) {
			float moon_wave = 0.5 + 0.5 * sin(wp_xz.x * 1.3 + t * 0.65) * cos(wp_xz.y * 1.6 - t * 0.85);
			night_emit = vec3(0.08, 0.28, 0.52) * shimmer_zone * (0.10 + 0.12 * moon_wave) * night_shimmer;
		}
		night_emit += vec3(0.20, 0.40, 0.68) * fresnel * 0.08 * night_shimmer * (1.0 - inland_water * 0.5);
	}

	ALBEDO = final_col;
	EMISSION = effective_foam * total_foam * mix(0.05, 0.008, night_shimmer) + night_emit;
	// Soften night-mode river & water specular so moonlit water looks calm and silky instead of white glare
	float base_rough = mix(0.055, 0.24, night_shimmer * (0.50 + 0.50 * inland_water));
	ROUGHNESS = mix(base_rough, 0.54, total_foam);
	METALLIC = 0.0;
	SPECULAR = mix(mix(0.88, 1.00, fresnel), 0.22, night_shimmer * (0.55 + 0.45 * inland_water));
}
