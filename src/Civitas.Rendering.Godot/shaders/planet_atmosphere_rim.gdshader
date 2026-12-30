shader_type spatial;
render_mode blend_add, depth_draw_never, cull_back, unshaded;

// Civitas #125 — Terminator-Coupled Planetary Atmosphere Fresnel Shell
// Glows brightly on the sunlit crescent limb (dot(world_normal, star_dir))
// and fades realistically into deep space on the night side!

uniform vec3 atmo_color : source_color = vec3(0.28, 0.72, 1.0);
uniform vec3 terminator_tint : source_color = vec3(0.95, 0.52, 0.28);
uniform vec3 star_world_pos = vec3(0.0, 0.0, 0.0);
uniform float atmo_intensity : hint_range(0.0, 3.0) = 1.45;
uniform float rim_power : hint_range(1.2, 6.0) = 2.6;
uniform float terminator_warmth : hint_range(0.0, 1.0) = 0.28;

varying vec3 v_world_pos;
varying vec3 v_world_normal;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 wn = normalize(v_world_normal);
	vec3 star_dir = normalize(star_world_pos - v_world_pos);
	float ndotl = dot(wn, star_dir);

	// Sunlit hemisphere mask coupled strictly to the exact starlight terminator!
	float day_lit = smoothstep(-0.20, 0.42, ndotl);
	float twilight_band = exp(-pow((ndotl - 0.02) * 3.8, 2.0)) * terminator_warmth;

	float view_dot = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float fresnel = pow(1.0 - view_dot, rim_power);
	// Soft outer edge falloff so the shell never shows a hard polygon silhouette
	float outer_soft = smoothstep(0.02, 0.22, view_dot);

	vec3 col = mix(atmo_color, terminator_tint, clamp(twilight_band, 0.0, 0.65));
	float alpha = fresnel * outer_soft * day_lit * atmo_intensity;
	ALBEDO = col * alpha;
	ALPHA = clamp(alpha, 0.0, 1.0);
}
