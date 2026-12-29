shader_type spatial;
render_mode cull_disabled;

// Lush Ghibli / Breath of the Wild GPU-Instanced Curved Grass Shader — Pass 2 (Harmonized Rich Emerald-Gold)
uniform vec3 meadow_sunlit : source_color = vec3(0.44, 0.68, 0.18);
uniform vec3 meadow_lush   : source_color = vec3(0.18, 0.48, 0.20);
uniform vec3 meadow_clover : source_color = vec3(0.26, 0.58, 0.24);
uniform vec3 tip_sunlit    : source_color = vec3(0.64, 0.82, 0.24);
uniform vec3 shadow_tint   : source_color = vec3(0.22, 0.40, 0.54);

uniform float wind_speed = 1.65;
uniform float wind_strength = 0.20;

varying float v_height_t;
varying float v_wind_wave;
varying vec3 v_world_pos;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y
	);
}

void vertex() {
	v_height_t = clamp(UV.y, 0.0, 1.0);
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;

	float wave1 = sin(wp.x * 0.42 + wp.z * 0.32 - TIME * wind_speed);
	float wave2 = cos(wp.x * 0.85 - wp.z * 0.65 - TIME * wind_speed * 1.35);
	float wave = wave1 * 0.65 + wave2 * 0.35;
	v_wind_wave = wave * 0.5 + 0.5;

	float bend = v_height_t * v_height_t;
	VERTEX.x += wave * wind_strength * bend;
	VERTEX.z += wave * wind_strength * 0.65 * bend;
	VERTEX.y -= abs(wave) * wind_strength * 0.22 * bend;

	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.72));
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float macro_patch = vnoise(v_world_pos.xz * 0.14);
	vec3 ground_col = mix(meadow_lush, meadow_clover, smoothstep(0.25, 0.75, macro_patch));
	ground_col = mix(ground_col, meadow_sunlit, smoothstep(0.35, 0.85, macro_patch * 0.6 + 0.25));

	vec3 col = mix(ground_col * 0.88, tip_sunlit, smoothstep(0.20, 0.96, v_height_t));
	col += vec3(0.07, 0.09, 0.01) * v_wind_wave * v_height_t;

	ALBEDO = col;
	ROUGHNESS = 0.74;
	SPECULAR = 0.08;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = smoothstep(-0.18, 0.32, ndl) * mix(0.36, 1.0, ATTENUATION);
	float sss = pow(clamp(dot(VIEW, -LIGHT), 0.0, 1.0), 2.5) * 0.34 * v_height_t;
	vec3 shade = mix(shadow_tint * 0.50, vec3(1.02, 0.96, 0.82), lit);
	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade * 0.84 + ALBEDO * vec3(1.1, 1.0, 0.42) * sss * LIGHT_COLOR;
}
