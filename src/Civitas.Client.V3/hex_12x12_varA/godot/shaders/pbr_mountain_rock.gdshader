shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #108 — Sweeping Eroded Alpine Mountain Range Shader
// World-space triplanar sampling of real 2K PolyHaven CC0 `cliff_rock` PBR
// Albedo + Normal + Roughness maps tinted cool dark slate-bronze vec3(0.58, 0.54, 0.52),
// with crisp alpine snow driven by height + upward normal + baked gully cavity (COLOR.r).
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_tex    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.58, 0.54, 0.52);
uniform vec3 snow_color : source_color = vec3(0.95, 0.97, 1.00);
uniform vec3 sun_dir = vec3(0.56, 0.59, 0.58);
uniform vec3 shadow_face_tint : source_color = vec3(0.76, 0.84, 0.98);
uniform vec3 sun_face_tint : source_color = vec3(1.06, 1.02, 0.95);
uniform float snow_line_offset = 0.0;
uniform float triplanar_scale = 0.24;
uniform float normal_depth = 1.35;
uniform float snow_enabled : hint_range(0.0, 1.0) = 1.0;
uniform float base_moss_height = 3.2;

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

vec3 triplanar_weights(vec3 wn) {
	vec3 b = pow(abs(wn), vec3(4.5));
	return b / max(b.x + b.y + b.z, 0.0001);
}

vec3 sample_triplanar_rgb(sampler2D tex, vec3 wp, vec3 b, float sc) {
	return texture(tex, wp.zy * sc).rgb * b.x
	     + texture(tex, wp.xz * sc).rgb * b.y
	     + texture(tex, wp.xy * sc).rgb * b.z;
}

float sample_triplanar_r(sampler2D tex, vec3 wp, vec3 b, float sc) {
	return texture(tex, wp.zy * sc).r * b.x
	     + texture(tex, wp.xz * sc).r * b.y
	     + texture(tex, wp.xy * sc).r * b.z;
}

vec3 sample_triplanar_world_normal(sampler2D tex, vec3 wp, vec3 wn, vec3 b, float sc) {
	vec3 tnx = texture(tex, wp.zy * sc).rgb * 2.0 - 1.0;
	vec3 tny = texture(tex, wp.xz * sc).rgb * 2.0 - 1.0;
	vec3 tnz = texture(tex, wp.xy * sc).rgb * 2.0 - 1.0;
	vec3 nx = vec3(wn.x, tnx.y + wn.y, tnx.x + wn.z);
	vec3 ny = vec3(tny.x + wn.x, wn.y, tny.y + wn.z);
	vec3 nz = vec3(tnz.x + wn.x, tnz.y + wn.y, wn.z);
	return normalize(nx * b.x + ny * b.y + nz * b.z);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec3 wn = normalize(v_world_nrm);
	vec3 tri_b = triplanar_weights(wn);

	// Real 2K PolyHaven cliff_rock PBR sampled via world-space triplanar (zero UV stretching!)
	float eff_sc = triplanar_scale * 1.45;
	vec3 raw_alb = sample_triplanar_rgb(albedo_tex, v_world_pos, tri_b, eff_sc);
	float raw_luma = dot(raw_alb, vec3(0.299, 0.587, 0.114));
	// Cool chiseled dark alpine slate-bronze granite (dramatic contrast against crisp white snow!)
	vec3 cool_slate = vec3(raw_luma * 0.88, raw_luma * 0.90, raw_luma * 0.96);
	vec3 granite_base = mix(raw_alb, cool_slate, 0.78) * rock_tint * 1.15;
	// Subtle geological strata banding + crevice darkening
	float strata = 0.86 + 0.16 * sin(v_world_pos.y * 4.2 + v_world_pos.x * 0.28 + v_world_pos.z * 0.22);
	float ridge_cav = COLOR.r;   // 0 = deep erosion gully, 1 = sharp ridge crest
	float v_ao = clamp(COLOR.a, 0.48, 1.0);
	vec3 r_col = granite_base * strata * mix(0.70, 1.12, ridge_cav);

	float raw_rgh = sample_triplanar_r(arm_tex, v_world_pos, tri_b, eff_sc);
	float r_rgh = clamp(raw_rgh, 0.68, 0.88);
	vec3 tri_wnrm = sample_triplanar_world_normal(normal_tex, v_world_pos, wn, tri_b, eff_sc);

	// Cool shadow faces vs sunlit alpine granite faces (driven by active style sun_dir & tints!)
	float sun_face = smoothstep(-0.2, 0.8, dot(wn, normalize(sun_dir)));
	r_col *= mix(shadow_face_tint, sun_face_tint, sun_face);

	// Mossy alpine foothill transition at base (blends seamlessly into L2/L3 highland grass!)
	float base_moss = (1.0 - smoothstep(base_moss_height - 1.1, base_moss_height + 0.8, v_world_pos.y))
	                * smoothstep(0.45, 0.82, wn.y);
	r_col = mix(r_col, vec3(0.22, 0.35, 0.18), base_moss * 0.54);

	// Crisp, chiseled alpine snow hugging summits, ridge crests & vertical erosion couloirs/gullies
	// while steep dark slate-granite ribs stay razor-sharp & exposed!
	float n1 = vnoise(v_world_pos.xz * 0.48 + vec2(v_world_pos.y * 0.32, 0.0));
	float n2 = vnoise(v_world_pos.xz * 1.65);
	float snow_noise = (n1 * 0.62 + n2 * 0.38 - 0.5) * 1.55;
	float gully = 1.0 - ridge_cav;
	float eff_y = v_world_pos.y - snow_line_offset;
	float snow_gully = smoothstep(5.4, 7.2, eff_y + snow_noise + gully * 1.85)
	                 * smoothstep(0.40, 0.64, wn.y + gully * 0.34);
	float snow_crest = smoothstep(7.2, 8.8, eff_y + snow_noise * 0.85)
	                 * smoothstep(0.32, 0.56, wn.y + gully * 0.22);
	float snow_w = clamp(max(snow_gully, snow_crest), 0.0, 0.96) * snow_enabled;

	// Matching slowly drifting cloud shadows
	vec2 cuv = v_world_pos.xz * 0.024 + vec2(TIME * 0.012, TIME * 0.006);
	float c_wave = 0.5 + 0.5 * sin(cuv.x * 2.1 + sin(cuv.y * 1.7)) * cos(cuv.y * 1.9 - cos(cuv.x * 1.3));
	float c_mask = smoothstep(0.52, 0.82, c_wave);

	vec3 final_albedo = mix(r_col * v_ao, snow_color * mix(0.84, 1.0, v_ao), snow_w);
	final_albedo *= mix(vec3(1.0), vec3(0.76, 0.82, 0.92), c_mask * 0.20);

	// Apply triplanar granite normal perturbation cleanly in view space
	vec3 granite_view_nrm = normalize((VIEW_MATRIX * vec4(tri_wnrm, 0.0)).xyz);
	NORMAL = normalize(mix(NORMAL, granite_view_nrm, (1.0 - snow_w * 0.78) * 0.82));

	ALBEDO = final_albedo;
	ROUGHNESS = mix(r_rgh, 0.46, snow_w);
	AO = mix(v_ao, 1.0, snow_w * 0.5);
	METALLIC = 0.0;
	SPECULAR = mix(0.30, 0.48, snow_w);
}
