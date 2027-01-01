shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas Grand Visual Polish — Seamless Endless Martian Desert Horizon Skirt
// Matches wegC_terrain.gdshader Mars ochre/terracotta wind-ripple sand + painterly watercolor washes
// + distance-only Martian dusty aerial perspective so the 24x24 Mars terrain fades with ZERO square border!

uniform vec3 aerial_color : source_color = vec3(0.78, 0.50, 0.38);
uniform float aerial_strength : hint_range(0.0, 0.75) = 0.48;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.10;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.28;
uniform float moon_mix : hint_range(0.0, 1.0) = 0.0;
uniform float europa_mix : hint_range(0.0, 1.0) = 0.0;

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

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;

	// Identical isotropic organic watercolor wash math as wegC_terrain.gdshader (mars_mix = 1.0, ZERO weave/grooves!)
	float warp_a = fbm_soft(wp_xz * 0.16 + vec2(1.4, -2.1));
	float warp_b = fbm_soft(wp_xz * 0.16 + vec2(-3.2, 4.7));
	vec2 stroke_warp = vec2(warp_a - 0.5, warp_b - 0.5) * 3.8;
	float stroke_broad = fbm_soft((wp_xz + stroke_warp) * 0.22 + vec2(3.1, -1.7));
	float stroke_med = fbm_soft((wp_xz - stroke_warp * 0.45) * 0.52 + vec2(-1.8, 4.2));
	float cam_dist = length(CAMERA_POSITION_WORLD - v_world_pos);
	// Smoothly fade out high-frequency detail noise with camera distance to eliminate distant Moiré!
	float detail_fade = smoothstep(95.0, 35.0, cam_dist);
	float paper_tooth = mix(1.0, 0.95 + 0.10 * vnoise(wp_xz * 3.6), detail_fade);

	float wash_field = clamp(stroke_broad * 0.66 + stroke_med * 0.34, 0.0, 1.0);
	float wash_edge = 1.0 - abs(wash_field - 0.5) * 2.0;
	float pigment_pool = 1.0 - 0.04 * smoothstep(0.58, 0.95, wash_edge);

	vec3 pig_cool = vec3(0.94, 0.80, 0.88);
	vec3 pig_warm = vec3(1.16, 0.96, 0.78);
	vec3 pigment_wash = mix(pig_cool, pig_warm, smoothstep(0.20, 0.80, wash_field)) * pigment_pool * paper_tooth;

	float dune_drift = fbm_soft(wp_xz * 0.32 + stroke_warp * 0.45 + vec2(4.2, -3.1));
	float macro_dune = fbm_soft(wp_xz * 0.065 + vec2(-1.4, 2.8));
	vec3 sand_a = vec3(0.455, 0.245, 0.115);
	vec3 sand_b = vec3(0.685, 0.395, 0.195);
	float sand_mix = clamp(mix(0.5, dune_drift, detail_fade) * 0.24 + wash_field * 0.46 + macro_dune * 0.30, 0.0, 1.0);
	vec3 albedo = mix(sand_a, sand_b, sand_mix) * pigment_wash;

	// Subtle drifting dust-cloud shadow
	vec2 cloud_uv = wp_xz * 0.045 + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
	float cloud_shade = 1.0 - smoothstep(0.45, 0.78, fbm_soft(cloud_uv)) * cloud_shadow_opacity;
	vec3 final_albedo = albedo * cloud_shade;

	// Smooth far-horizon Martian aerial perspective matching wegC_terrain.gdshader (ZERO seam!)
	float aerial_t = smoothstep(135.0, 320.0, cam_dist) * aerial_strength;
	final_albedo = mix(final_albedo, aerial_color, aerial_t);

	if (moon_mix > 0.5) {
		float macro_fade = smoothstep(260.0, 90.0, cam_dist);
		float rm = mix(0.48, fbm_soft(wp_xz * 0.095 + vec2(-2.4, 3.1)), 0.32 + 0.68 * macro_fade);
		float rf = mix(0.5, vnoise(wp_xz * 3.8 + vec2(1.9, -2.7)), detail_fade);
		vec3 lunar_col = mix(vec3(0.28, 0.30, 0.34), vec3(0.45, 0.47, 0.52), smoothstep(0.22, 0.78, rm * 0.65 + rf * 0.35)) * (0.92 + 0.14 * rf);
		// Horizon darkens smoothly toward the pitch-black lunar sky at extreme distance
		float horizon_fade = smoothstep(135.0, 440.0, cam_dist);
		final_albedo = mix(lunar_col, vec3(0.02, 0.025, 0.045), horizon_fade * 0.85);
	}
	if (europa_mix > 0.5) {
		float macro_fade = smoothstep(260.0, 90.0, cam_dist);
		float ice_m = mix(0.50, fbm_soft(wp_xz * 0.085 + vec2(3.2, -1.8)), 0.35 + 0.65 * macro_fade);
		float crack_a = 1.0 - abs(fbm_soft(wp_xz * 0.14 + vec2(1.1, 2.7)) * 2.0 - 1.0);
		float lineae = smoothstep(0.84, 0.96, crack_a);
		vec3 ice_col = mix(vec3(0.54, 0.76, 0.88), vec3(0.80, 0.92, 0.98), smoothstep(0.25, 0.80, ice_m));
		ice_col = mix(ice_col, vec3(0.52, 0.30, 0.24), lineae * 0.55);
		float horizon_fade = smoothstep(135.0, 430.0, cam_dist);
		final_albedo = mix(ice_col, vec3(0.03, 0.06, 0.12), horizon_fade * 0.84);
	}

	ALBEDO = clamp(final_albedo, vec3(0.02), vec3(0.98));
	ROUGHNESS = mix(0.90, 0.30, europa_mix);
	METALLIC = 0.0;
	SPECULAR = 0.10;
}
