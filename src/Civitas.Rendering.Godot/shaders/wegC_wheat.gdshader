shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 + #124 + #120 — Rich Warm Honey-Gold Swaying Wheat with Global Wind Wave Field
uniform vec3 stalk_base : source_color = vec3(0.72, 0.50, 0.16);
uniform vec3 ear_gold   : source_color = vec3(0.98, 0.82, 0.32);
uniform vec3 ear_tip    : source_color = vec3(1.00, 0.94, 0.58);
uniform float wind_amp = 0.095;
uniform float weather_wind_boost : hint_range(0.5, 3.0) = 1.0;

uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.14;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.24;
uniform vec2 cloud_shadow_offset = vec2(0.0, 0.0);
uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 18.0;
uniform vec4 settlement_clear_zones[4];
uniform float season_frost_mix : hint_range(0.0, 1.0) = 0.0;

varying float v_h;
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
	v_h = clamp(VERTEX.y * 1.45, 0.0, 1.0);
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Coherent travelling 2D Global Wind Wave Field (#124-3)
	float wind_wave = sin(wp.x * 0.14 + wp.z * 0.09 - TIME * 1.65);
	float local_gust = sin(wp.x * 0.72 + wp.z * 0.54 - TIME * 2.35) * 0.45;
	float bend = v_h * v_h * wind_amp * weather_wind_boost;
	VERTEX.x += (wind_wave * 0.85 + local_gust) * bend;
	VERTEX.z += (wind_wave * 0.52 + local_gust * 0.45) * bend;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float var = 0.90 + 0.20 * sin(v_world_pos.x * 2.8 + v_world_pos.z * 2.4);
	vec3 col = mix(stalk_base, ear_gold, smoothstep(0.14, 0.76, v_h));
	float tip_mask = smoothstep(0.66, 0.98, v_h);
	col = mix(col, ear_tip, tip_mask * 0.72) * var;

	if (season_frost_mix > 0.01) {
		col = mix(col, vec3(0.84, 0.88, 0.95), tip_mask * season_frost_mix * 0.65);
	}

	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		float clear_mask = eval_clear_mask(v_world_pos.xz);
		vec2 cuv = v_world_pos.xz * 0.045 + cloud_shadow_offset + vec2(TIME * cloud_drift_speed * 0.14, TIME * cloud_drift_speed * 0.08);
		float cn = 0.58 * vnoise(cuv) + 0.28 * vnoise(cuv * 2.05 + vec2(4.7, 1.9)) + 0.14 * vnoise(cuv * 4.10);
		cloud_shade = 1.0 - smoothstep(0.45, 0.78, cn) * cloud_shadow_opacity * clear_mask;
	}

	ALBEDO = clamp(col * cloud_shade, vec3(0.05), vec3(0.99));
	EMISSION = ear_tip * tip_mask * 0.05 * cloud_shade;
	ROUGHNESS = 0.74;
	SPECULAR = 0.18;
}
