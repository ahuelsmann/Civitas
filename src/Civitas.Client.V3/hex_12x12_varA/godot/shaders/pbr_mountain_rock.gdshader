shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// MS6 Humankind-2 Photogrammetry Alpine & Canyon Rock Shader:
// - Dramatic vertical erosion flutes/striations on steep mountain & canyon faces
// - Dark bronze-slate alpine granite + snow-filled erosion gullies & sharp snow-capped ridges
// - Warm striated copper-terracotta sandstone option for Desert Mesas & Steppe Cliffs
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_tex    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.68, 0.64, 0.62);
uniform vec3 snow_color : source_color = vec3(0.96, 0.98, 1.00);
uniform float normal_depth = 1.35;
uniform float snow_start_y = 3.2;
uniform float snow_full_y = 5.0;
uniform float snow_enabled : hint_range(0.0, 1.0) = 1.0;
uniform float base_moss_height = 1.8;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.23);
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
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 wn = normalize(v_world_nrm);
	vec3 r_col = texture(albedo_tex, UV).rgb * rock_tint;
	vec3 r_nrm = texture(normal_tex, UV).rgb;
	vec3 arm = texture(arm_tex, UV).rgb;
	float r_ao = clamp(arm.r, 0.42, 1.0);
	float r_rgh = clamp(arm.g, 0.42, 0.98);

	// Dramatic Humankind-2 vertical erosion flutes / couloir striations!
	float steep = 1.0 - smoothstep(0.45, 0.90, wn.y);
	float az = atan(wn.z, wn.x);
	float flute_a = sin(v_world_pos.x * 1.45 + v_world_pos.z * 1.15 + az * 3.0);
	float flute_b = sin(v_world_pos.x * 3.20 - v_world_pos.z * 2.65 + v_world_pos.y * 0.25);
	float flute = flute_a * 0.62 + flute_b * 0.38;
	float strata = 0.92 + 0.10 * sin(v_world_pos.y * 5.2 + v_world_pos.x * 0.22);
	r_col *= mix(1.0, 0.80 + 0.26 * (flute * 0.5 + 0.5), steep * 0.85) * strata;

	// Crisp cool-blue shaded faces vs warm sunlit bronze/sandstone faces!
	float sun_face = smoothstep(-0.25, 0.78, dot(wn, normalize(vec3(0.56, 0.59, 0.58))));
	r_col *= mix(vec3(0.66, 0.76, 0.94), vec3(1.10, 1.02, 0.90), sun_face);

	// Subtle foothill integration near base (snow-kissed in Arctic, earthy/mossy in temperate)
	float base_blend = (1.0 - smoothstep(base_moss_height - 1.0, base_moss_height + 0.7, v_world_pos.y)) * smoothstep(0.42, 0.78, wn.y);
	vec3 base_tint = mix(vec3(0.28, 0.38, 0.22), vec3(0.88, 0.93, 0.99), snow_enabled * 0.85);
	r_col = mix(r_col, base_tint, base_blend * 0.45);

	// Humankind-2 sharp snow-capped ridges + snow-filled vertical erosion gullies!
	float n1 = vnoise(v_world_pos.xz * 0.42 + vec2(v_world_pos.y * 0.22, 0.0));
	float n2 = vnoise(v_world_pos.xz * 1.45);
	float snow_noise = (n1 * 0.65 + n2 * 0.35 - 0.5) * 1.15;
	float elev_mask = smoothstep(snow_start_y, snow_full_y, v_world_pos.y + snow_noise);
	float gully_snow = smoothstep(-0.15, -0.75, flute) * smoothstep(snow_start_y - 0.8, snow_full_y - 0.4, v_world_pos.y) * 0.82;
	float ledge_mask = smoothstep(0.36, 0.70, wn.y + (n2 - 0.5) * 0.16);
	float summit_cap = smoothstep(snow_full_y + 0.1, snow_full_y + 1.2, v_world_pos.y) * smoothstep(0.22, 0.54, wn.y);
	float snow_w = clamp(max(max(elev_mask * ledge_mask, summit_cap * 0.94), gully_snow), 0.0, 0.97) * snow_enabled;

	// Matching slowly drifting cloud shadows
	vec2 cuv = v_world_pos.xz * 0.020 + vec2(TIME * 0.011, TIME * 0.005);
	float c_wave = 0.5 + 0.5 * sin(cuv.x * 2.1 + sin(cuv.y * 1.7)) * cos(cuv.y * 1.9 - cos(cuv.x * 1.3));
	float c_mask = smoothstep(0.52, 0.82, c_wave);

	// Cool-blue shadow tint on snow vs sparkling sunlit snow highlights
	vec3 lit_snow = snow_color * mix(vec3(0.74, 0.84, 0.98), vec3(1.04, 1.03, 1.00), sun_face);
	vec3 final_albedo = mix(r_col * r_ao, lit_snow * mix(0.88, 1.0, r_ao), snow_w);
	final_albedo *= mix(vec3(1.0), vec3(0.76, 0.82, 0.92), c_mask * 0.20);

	ALBEDO = final_albedo;
	NORMAL_MAP = mix(r_nrm, vec3(0.5, 0.5, 1.0), snow_w * 0.70);
	NORMAL_MAP_DEPTH = mix(normal_depth, 0.45, snow_w);
	ROUGHNESS = mix(r_rgh, 0.46, snow_w);
	AO = mix(r_ao, 1.0, snow_w * 0.5);
	METALLIC = 0.0;
	SPECULAR = mix(0.32, 0.52, snow_w);
}
