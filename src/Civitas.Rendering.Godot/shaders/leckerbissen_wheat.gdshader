shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas #115 — Golden Swaying Wheat Shader with Rolling Wind Gusts & Cloud Shadows
uniform vec3 stalk_base : source_color = vec3(0.62, 0.44, 0.11);
uniform vec3 ear_gold   : source_color = vec3(1.00, 0.82, 0.24);
uniform float wind_amp = 0.085;
uniform float cloud_shadow_opacity : hint_range(0.0, 0.7) = 0.28;
uniform float cloud_drift_speed : hint_range(0.0, 2.0) = 0.35;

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
	float gust = sin(wp.x * 0.95 + wp.z * 0.75 + TIME * 2.15) * 0.65
		+ cos(wp.x * 1.85 - wp.z * 1.45 + TIME * 3.10) * 0.35;
	float bend = v_h * v_h * wind_amp;
	VERTEX.x += gust * bend;
	VERTEX.z += gust * 0.55 * bend;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float var = 0.88 + 0.22 * sin(v_world_pos.x * 3.2 + v_world_pos.z * 2.8);
	vec3 col = mix(stalk_base, ear_gold, smoothstep(0.18, 0.88, v_h)) * var;

	float cloud_shade = 1.0;
	if (cloud_shadow_opacity > 0.001) {
		vec2 cuv = v_world_pos.xz * 0.075 + vec2(TIME * cloud_drift_speed * 0.18, TIME * cloud_drift_speed * 0.11);
		float cn = 0.55 * vnoise(cuv) + 0.30 * vnoise(cuv * 2.07 + vec2(5.2, 1.3)) + 0.15 * vnoise(cuv * 4.13);
		cloud_shade = 1.0 - smoothstep(0.46, 0.74, cn) * cloud_shadow_opacity;
	}

	ALBEDO = col * cloud_shade;
	ROUGHNESS = 0.66;
	SPECULAR = 0.24;
}
