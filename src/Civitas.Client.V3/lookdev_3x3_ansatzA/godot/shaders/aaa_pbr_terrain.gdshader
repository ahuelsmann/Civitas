shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas 3 Ansatz A — True 2K Photogrammetry 4-Layer PBR Terrain Shader
// Layers:
//   Base (1-R-G-B): meadow_grass
//   R: forest_ground_04 (leaf-litter, twigs, moss & dark humus, with full ARM map)
//   G: cliff_rock (triplanar rock face)
//   B: river_small_rocks (wet river pebble/gravel bed & shoreline, with full ARM map)
// Features:
//   - Wet-rock darkening (roughness = 0.14) within 18cm of river/brook water line
//   - Sparkling underwater Voronoi caustics projected onto submerged river pebbles!

uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_rough  : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D forest_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D forest_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D forest_arm    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_rough  : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D pebble_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D pebble_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D pebble_arm    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform float pebble_uv_scale = 0.68;
uniform float forest_uv_scale = 0.42;
uniform float grass_uv_scale  = 0.48;
uniform float rock_triplanar_scale = 0.30;
uniform float water_level = -0.20;
uniform float upper_water_level = 2.24;
uniform float normal_strength = 1.25;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

vec2 hash22(vec2 p) {
	p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
	return fract(sin(p) * 43758.5453);
}

// Crisp animated Voronoi caustic network for sunlit shallow riverbeds
float voronoi_caustics(vec2 p, float t) {
	vec2 n = floor(p);
	vec2 f = fract(p);
	float md1 = 8.0;
	float md2 = 8.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 o = hash22(n + g);
			o = 0.5 + 0.42 * sin(t * 1.45 + 6.2831 * o);
			vec2 r = g + o - f;
			float d = dot(r, r);
			if (d < md1) {
				md2 = md1;
				md1 = d;
			} else if (d < md2) {
				md2 = d;
			}
		}
	}
	float edge = sqrt(md2) - sqrt(md1);
	return pow(clamp(1.0 - smoothstep(0.0, 0.24, edge), 0.0, 1.0), 2.2);
}

vec3 sample_triplanar_rgb(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.5));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	return texture(tex, wp.zy * sc).rgb * blend.x
		+ texture(tex, wp.xz * sc).rgb * blend.y
		+ texture(tex, wp.xy * sc).rgb * blend.z;
}

float sample_triplanar_r(sampler2D tex, vec3 wp, vec3 wn, float sc) {
	vec3 blend = pow(abs(wn), vec3(4.5));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	return texture(tex, wp.zy * sc).r * blend.x
		+ texture(tex, wp.xz * sc).r * blend.y
		+ texture(tex, wp.xy * sc).r * blend.z;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 wp_xz = v_world_pos.xz;
	vec2 uv_p = wp_xz * pebble_uv_scale;
	vec2 uv_f = wp_xz * forest_uv_scale;
	vec2 uv_g = wp_xz * grass_uv_scale;
	vec2 uv_macro = wp_xz * 0.11;

	// Vertex color splat weights: R=forest_ground_04, G=cliff_rock, B=river_small_rocks, A=micro AO
	float w_forest = COLOR.r;
	float w_rock   = COLOR.g;
	float w_pebble = COLOR.b;
	float v_ao     = COLOR.a;

	// Boost rich dark forest_ground_04 humus on the shaded hero riverbank (above wet pebble waterline!)
	float hero_humus = exp(-dot(wp_xz - vec2(1.45, 2.75), wp_xz - vec2(1.45, 2.75)) / 5.2) * smoothstep(water_level + 0.14, water_level + 0.32, v_world_pos.y);
	w_forest = clamp(max(w_forest, hero_humus * 0.92), 0.0, 1.0);
	w_pebble *= (1.0 - hero_humus * 0.85);

	// Automatic triplanar cliff rock boost on steep slopes
	float slope = 1.0 - clamp(v_world_nrm.y, 0.0, 1.0);
	w_rock = clamp(max(w_rock, smoothstep(0.18, 0.36, slope)), 0.0, 1.0);

	float w_grass = clamp(1.0 - (w_forest + w_rock + w_pebble), 0.0, 1.0);
	float norm_sum = max(w_grass + w_forest + w_rock + w_pebble, 0.0001);
	w_grass  /= norm_sum;
	w_forest /= norm_sum;
	w_rock   /= norm_sum;
	w_pebble /= norm_sum;

	// 1. Lush Meadow Grass (preserving micro detail while enriching natural moss-meadow hue)
	vec3 g_raw = texture(grass_albedo, uv_g).rgb;
	float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.04);
	vec3 g_lush = mix(g_raw, vec3(g_luma * 0.32, g_luma * 0.82, g_luma * 0.16), 0.68);
	float macro_var = texture(grass_albedo, uv_macro).g;
	vec3 g_col = g_lush * mix(0.82, 1.14, macro_var);
	vec3 g_nrm = texture(grass_normal, uv_g).rgb;
	float g_rgh = texture(grass_rough, uv_g).r;
	float g_ao  = 1.0;

	// 2. Real 2K PolyHaven forest_ground_04 (rich dark leaf-litter, twigs, moss & humus)
	vec3 f_col = texture(forest_albedo, uv_f).rgb * vec3(0.82, 0.76, 0.70) * mix(0.85, 1.12, macro_var);
	vec3 f_nrm = texture(forest_normal, uv_f).rgb;
	vec3 f_arm = texture(forest_arm, uv_f).rgb;
	float f_ao  = f_arm.r;
	float f_rgh = f_arm.g;

	// 3. Real 2K Triplanar Cliff Rock (cool weathered alpine granite matching PolyHaven cliffs)
	vec3 r_col = sample_triplanar_rgb(rock_albedo, v_world_pos, v_world_nrm, rock_triplanar_scale) * vec3(0.58, 0.57, 0.56);
	vec3 r_nrm = sample_triplanar_rgb(rock_normal, v_world_pos, v_world_nrm, rock_triplanar_scale);
	float r_rgh = sample_triplanar_r(rock_rough, v_world_pos, v_world_nrm, rock_triplanar_scale);
	float r_ao  = 1.0;

	// 4. Real 2K PolyHaven river_small_rocks (wet river pebble/gravel bed)
	vec3 p_col = texture(pebble_albedo, uv_p).rgb;
	vec3 p_nrm = texture(pebble_normal, uv_p).rgb;
	vec3 p_arm = texture(pebble_arm, uv_p).rgb;
	float p_ao  = p_arm.r;
	float p_rgh = p_arm.g;

	// Blend all 4 PBR layers
	vec3 albedo = g_col * w_grass + f_col * w_forest + r_col * w_rock + p_col * w_pebble;
	vec3 nrm_map = normalize(g_nrm * w_grass + f_nrm * w_forest + r_nrm * w_rock + p_nrm * w_pebble);
	float rough = g_rgh * w_grass + f_rgh * w_forest + r_rgh * w_rock + p_rgh * w_pebble;
	float tex_ao = g_ao * w_grass + f_ao * w_forest + r_ao * w_rock + p_ao * w_pebble;

	// Wet-rock / wet-pebble darkening within 18cm of water level (roughness -> 0.14!)
	// Strictly gate upper brook water level to the carved upper channel (w_pebble > 0.25) so dry cliffs NEVER get wet/caustics!
	bool is_upper_brook = (v_world_pos.z < -5.1 && v_world_pos.y > 1.65 && w_pebble > 0.25);
	float local_water_y = is_upper_brook ? upper_water_level : water_level;
	float dist_above_water = v_world_pos.y - local_water_y;
	float wet_band = 1.0 - smoothstep(-0.02, 0.18, dist_above_water);
	// Also keep waterfall splash zone wet!
	float wf_splash = exp(-dot(v_world_pos.xz - vec2(1.6, -3.5), v_world_pos.xz - vec2(1.6, -3.5)) / 4.2);
	float wet = clamp(max(wet_band, wf_splash * 0.85), 0.0, 1.0);

	albedo *= mix(1.0, 0.48, wet);
	rough = mix(rough, 0.14, wet * 0.92);

	// Sparkling underwater Voronoi caustics projected ONLY onto the submerged river pebble bed!
	float in_channel = smoothstep(0.18, 0.55, w_pebble);
	float submerged = smoothstep(0.01, -0.05, dist_above_water) * in_channel;
	if (submerged > 0.01) {
		float c1 = voronoi_caustics(wp_xz * 1.9 + vec2(TIME * 0.18, TIME * 0.12), TIME);
		float c2 = voronoi_caustics(wp_xz * 3.1 - vec2(TIME * 0.11, -TIME * 0.16), TIME * 1.15);
		float caust = clamp(c1 * 0.65 + c2 * 0.45, 0.0, 1.0);
		float shallow_fade = smoothstep(-0.95, -0.06, dist_above_water);
		vec3 caustic_light = vec3(1.22, 1.00, 0.66) * caust * submerged * shallow_fade * 0.92;
		albedo += caustic_light;
	}

	ALBEDO = albedo * mix(0.80, 1.04, v_ao) * mix(0.65, 1.0, tex_ao);
	NORMAL_MAP = nrm_map;
	NORMAL_MAP_DEPTH = normal_strength;
	ROUGHNESS = clamp(rough, 0.14, 0.98);
	AO = clamp(tex_ao * v_ao, 0.25, 1.0);
	METALLIC = 0.0;
	SPECULAR = mix(0.38, 0.82, wet);
}
