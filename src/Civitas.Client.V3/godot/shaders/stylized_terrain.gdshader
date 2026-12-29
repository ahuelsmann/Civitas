shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec3 v_col;

float hash21(vec2 p) {
	p = fract(p * vec2(234.34, 435.345));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float noise2(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_col = COLOR.rgb;
}

void fragment() {
	// Subtle painterly tactile micro-grain so meadows, sand, and stone feel handcrafted
	float grain_macro = noise2(v_world_pos.xz * 0.65) * 0.07 - 0.035;
	float grain_micro = noise2(v_world_pos.xz * 2.80) * 0.04 - 0.020;

	// Gentle sunlit ridge uplift on upward-facing meadows & snow
	float up_factor = clamp(v_world_normal.y, 0.0, 1.0);
	vec3 col = v_col * (1.0 + grain_macro + grain_micro);
	col *= mix(0.92, 1.04, up_factor);

	ALBEDO = clamp(col, vec3(0.04), vec3(0.98));
	METALLIC = 0.0;
	ROUGHNESS = clamp(0.86 - grain_micro * 0.4, 0.78, 0.91);
	SPECULAR = 0.18;
}
