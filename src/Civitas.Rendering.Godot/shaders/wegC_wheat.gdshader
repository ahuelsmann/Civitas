shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 Weg C — Rich Warm Honey-Gold Swaying Wheat (Matte-Velvet Stylized)
uniform vec3 stalk_base : source_color = vec3(0.72, 0.50, 0.16);
uniform vec3 ear_gold   : source_color = vec3(0.98, 0.82, 0.32);
uniform vec3 ear_tip    : source_color = vec3(1.00, 0.94, 0.58);
uniform float wind_amp = 0.075;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.14;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.24;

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

void vertex() {
	v_h = clamp(VERTEX.y * 1.45, 0.0, 1.0);
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float gust = sin(wp.x * 0.85 + wp.z * 0.68 + TIME * 1.85) * 0.65
		+ cos(wp.x * 1.65 - wp.z * 1.35 + TIME * 2.60) * 0.35;
	float bend = v_h * v_h * wind_amp;
	VERTEX.x += gust * bend;
	VERTEX.z += gust * 0.55 * bend;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float var = 0.90 + 0.20 * sin(v_world_pos.x * 2.8 + v_world_pos.z * 2.4);
	vec3 col = mix(stalk_base, ear_gold, smoothstep(0.14, 0.76, v_h));
	float tip_mask = smoothstep(0.66, 0.98, v_h);
	col = mix(col, ear_tip, tip_mask * 0.72) * var;

	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cuv = v_world_pos.xz * 0.068 + vec2(TIME * cloud_drift_speed * 0.15, TIME * cloud_drift_speed * 0.09);
		float cn = 0.58 * vnoise(cuv) + 0.28 * vnoise(cuv * 2.05 + vec2(4.7, 1.9)) + 0.14 * vnoise(cuv * 4.10);
		cloud_shade = 1.0 - smoothstep(0.48, 0.78, cn) * cloud_shadow_opacity;
	}

	ALBEDO = clamp(col * cloud_shade, vec3(0.05), vec3(0.99));
	EMISSION = ear_tip * tip_mask * 0.06 * cloud_shade;
	ROUGHNESS = 0.74;
	SPECULAR = 0.18;
}
