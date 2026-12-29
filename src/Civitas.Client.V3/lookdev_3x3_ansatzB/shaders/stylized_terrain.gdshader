shader_type spatial;
render_mode diffuse_toon, specular_toon;

// Hand-Painted Ghibli / BotW / Dorfromantik Terrain Shader — Pass 2 (Rich Contrast & Crisp Brushwork)
uniform sampler2D brushstroke_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D brushstroke_norm : hint_normal, filter_linear_mipmap, repeat_enable;

uniform vec3 meadow_sunlit : source_color = vec3(0.44, 0.68, 0.18);
uniform vec3 meadow_lush   : source_color = vec3(0.18, 0.48, 0.20);
uniform vec3 meadow_clover : source_color = vec3(0.26, 0.58, 0.24);
uniform vec3 path_ochre    : source_color = vec3(0.74, 0.58, 0.36);
uniform vec3 riverbank_sand: source_color = vec3(0.58, 0.48, 0.34);
uniform vec3 cliff_stone   : source_color = vec3(0.42, 0.44, 0.50);
uniform vec3 shadow_tint   : source_color = vec3(0.24, 0.36, 0.56);
uniform vec3 warm_sun_tint : source_color = vec3(1.02, 0.96, 0.82);

varying vec3 v_world_pos;
varying vec3 v_world_norm;
varying vec4 v_vcol;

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
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_norm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_vcol = COLOR;
}

void fragment() {
	vec2 uv_a = v_world_pos.xz * 0.28;
	vec2 uv_b = v_world_pos.xz * 0.78 + vec2(0.37, 0.61);
	float brush_a = texture(brushstroke_tex, uv_a).r;
	float brush_b = texture(brushstroke_tex, uv_b).r;
	float brush = mix(brush_a, brush_b, 0.45);

	float macro_patch = vnoise(v_world_pos.xz * 0.14);
	float micro_patch = vnoise(v_world_pos.xz * 0.55 + vec2(4.2, 1.7));

	vec3 grass_col = mix(meadow_lush, meadow_clover, smoothstep(0.25, 0.75, macro_patch));
	grass_col = mix(grass_col, meadow_sunlit, smoothstep(0.35, 0.85, v_vcol.r * 0.7 + micro_patch * 0.35));
	grass_col *= (0.86 + 0.28 * brush);

	float bank_mask = smoothstep(0.22, 0.75, v_vcol.g + (brush - 0.5) * 0.22);
	vec3 bank_col = mix(riverbank_sand, path_ochre, smoothstep(0.3, 0.8, brush_a)) * (0.88 + 0.24 * brush_b);
	vec3 col = mix(grass_col, bank_col, bank_mask);

	float slope = 1.0 - clamp(v_world_norm.y, 0.0, 1.0);
	float rock_mask = clamp(smoothstep(0.42, 0.68, slope + (brush - 0.5) * 0.14) + v_vcol.b * 0.85, 0.0, 1.0);
	vec3 rock_col = cliff_stone * (0.82 + 0.34 * brush);
	col = mix(col, rock_col, rock_mask);

	col *= (1.0 + v_vcol.a * 0.07);

	ALBEDO = col;
	ROUGHNESS = mix(0.86, 0.78, rock_mask);
	SPECULAR = 0.06;
	NORMAL_MAP = texture(brushstroke_norm, uv_b).rgb;
	NORMAL_MAP_DEPTH = 0.38;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = smoothstep(-0.06, 0.24, ndl) * ATTENUATION;
	float hi_band = smoothstep(0.52, 0.82, ndl) * ATTENUATION;

	vec3 shade_col = mix(shadow_tint * 0.46, warm_sun_tint, lit);
	shade_col += vec3(0.10, 0.08, 0.02) * hi_band;

	DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * shade_col * 0.84;
}
