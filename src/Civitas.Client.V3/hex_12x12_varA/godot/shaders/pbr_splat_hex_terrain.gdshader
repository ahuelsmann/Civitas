shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Variant A MS6 — 32x40 North-to-South Climate Continent PBR Splatting Terrain Shader
// + Arctic Snowfields + Sub-North Ochre Steppe + Lush Temperate Emerald + Deep Tropical Green
// + Sun-Baked Golden & Terracotta Desert Dunes / Red-Sandstone Mesas
// + World-Space Triplanar Cliff Rock + Drifting Cloud Shadows + 32x40 Analytical Pointy-Top Hex Overlay
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_rough  : filter_linear_mipmap, repeat_enable;

uniform sampler2D dirt_albedo  : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D dirt_normal  : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D dirt_rough   : filter_linear_mipmap, repeat_enable;

uniform sampler2D rock_albedo  : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal  : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rough   : filter_linear_mipmap, repeat_enable;

uniform sampler2D sand_albedo  : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D sand_normal  : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D sand_rough   : filter_linear_mipmap, repeat_enable;

// 32x40 Per-Hex Biotope Tint LUT (smoothly filtered so ZERO hex-edge ghosting when grid is OFF!)
uniform sampler2D hex_tint_lut    : filter_linear, repeat_disable;
// 32x40 Per-Hex Climate LUT (R = snow, G = desert sand/terracotta, B = swamp/oasis wet, A = accent [steppe/tropic/mesa])
uniform sampler2D hex_climate_lut : filter_linear, repeat_disable;

uniform vec3 grass_tint : source_color = vec3(0.84, 0.96, 0.64);
uniform vec3 dirt_tint  : source_color = vec3(0.88, 0.78, 0.58);
uniform vec3 rock_tint  : source_color = vec3(0.76, 0.80, 0.86);
uniform vec3 sand_tint  : source_color = vec3(1.22, 1.08, 0.78);

uniform float uv_scale = 1.25;
uniform float rock_triplanar_scale = 0.34;
uniform float water_level = -0.22;
uniform float normal_strength = 1.35;
uniform float cloud_shadow_strength = 0.22;

// Exact 32x40 Pointy-Top Hexagon Grid Overlay (world XZ)
uniform float hex_grid_opacity : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hex_line_color : source_color = vec3(1.0, 0.93, 0.68);
uniform float hex_radius = 2.6;
uniform float hex_line_width = 0.062;

const float SQRT3 = 1.73205080757;
const float HEX_DX = 4.50333209968;
const float HEX_DZ = 3.90000000000;
const float HEX_X0 = 70.9274805699;
const float HEX_Z0 = 76.0500000000;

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

float cloud_fbm(vec2 p) {
	float v = 0.0;
	v += 0.54 * vnoise(p);
	v += 0.30 * vnoise(p * 2.03 + vec2(4.2, 1.7));
	v += 0.16 * vnoise(p * 4.11 - vec2(2.3, 5.1));
	return v;
}

vec3 triplanar_weights(vec3 wn) {
	vec3 blend = pow(abs(wn), vec3(4.5));
	return blend / max(blend.x + blend.y + blend.z, 0.0001);
}

vec3 sample_triplanar_color(sampler2D tex, vec3 wp, vec3 blend, float sc) {
	return texture(tex, wp.zy * sc).rgb * blend.x
		 + texture(tex, wp.xz * sc).rgb * blend.y
		 + texture(tex, wp.xy * sc).rgb * blend.z;
}

float sample_triplanar_r(sampler2D tex, vec3 wp, vec3 blend, float sc) {
	return texture(tex, wp.zy * sc).r * blend.x
		 + texture(tex, wp.xz * sc).r * blend.y
		 + texture(tex, wp.xy * sc).r * blend.z;
}

vec3 sample_triplanar_world_normal(sampler2D tex, vec3 wp, vec3 wn, vec3 blend, float sc) {
	vec3 tnx = texture(tex, wp.zy * sc).rgb * 2.0 - 1.0;
	vec3 tny = texture(tex, wp.xz * sc).rgb * 2.0 - 1.0;
	vec3 tnz = texture(tex, wp.xy * sc).rgb * 2.0 - 1.0;

	vec3 nx = vec3(wn.x, tnx.y + wn.y, tnx.x + wn.z);
	vec3 ny = vec3(tny.x + wn.x, wn.y, tny.y + wn.z);
	vec3 nz = vec3(tnz.x + wn.x, tnz.y + wn.y, wn.z);

	return normalize(nx * blend.x + ny * blend.y + nz * blend.z);
}

vec4 world_to_hex_info(vec2 world_xz) {
	vec2 p_rel = world_xz + vec2(HEX_X0, HEX_Z0);
	float qf = (SQRT3 / 3.0 * p_rel.x - (1.0 / 3.0) * p_rel.y) / hex_radius;
	float rf = (2.0 / 3.0 * p_rel.y) / hex_radius;
	float sf = -qf - rf;

	float rq = round(qf);
	float rr = round(rf);
	float rs = round(sf);

	float dq = abs(rq - qf);
	float dr = abs(rr - rf);
	float ds = abs(rs - sf);

	if (dq > dr && dq > ds) {
		rq = -rr - rs;
	} else if (dr > ds) {
		rr = -rq - rs;
	}

	int ra = int(rr);
	int qa = int(rq);
	int ro = ra;
	int qo = qa + int(floor(float(ra) * 0.5));

	float odd_shift = float(ro & 1) * 0.5;
	vec2 center = vec2(HEX_DX * (float(qo) + odd_shift) - HEX_X0, HEX_DZ * float(ro) - HEX_Z0);
	vec2 d = abs(world_xz - center);
	float ri = hex_radius * 0.86602540378;
	float hex_sdf = max(d.x, dot(d, vec2(0.5, 0.86602540378))) - ri;
	float in_board = (qo >= 0 && qo < 32 && ro >= 0 && ro < 40) ? 1.0 : 0.0;
	return vec4(float(qo), float(ro), hex_sdf, in_board);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 uv = UV * uv_scale;
	vec2 uv_macro = UV * (uv_scale * 0.22);
	vec3 wn = normalize(v_world_nrm);
	vec3 tri_b = triplanar_weights(wn);

	float w_dirt = COLOR.r;
	float w_rock = COLOR.g;
	float w_sand = COLOR.b;
	float v_ao   = COLOR.a;

	float slope_angle = acos(clamp(wn.y, 0.0, 1.0));
	float cliff_rock = smoothstep(radians(30.0), radians(52.0), slope_angle);
	float talus_band = smoothstep(radians(18.0), radians(30.0), slope_angle) * (1.0 - cliff_rock);
	w_rock = clamp(max(w_rock, cliff_rock + talus_band * 0.45), 0.0, 1.0);
	w_dirt *= (1.0 - cliff_rock * 0.92);
	w_sand *= (1.0 - cliff_rock * 0.95);

	float sum_other = w_dirt + w_rock + w_sand;
	float w_grass = clamp(1.0 - sum_other, 0.0, 1.0);
	float norm_sum = w_grass + w_dirt + w_rock + w_sand;
	w_grass /= norm_sum;
	w_dirt  /= norm_sum;
	w_rock  /= norm_sum;
	w_sand  /= norm_sum;

	float macro_n1 = cloud_fbm(v_world_pos.xz * 0.038 + vec2(3.1, 1.7));
	float macro_n2 = vnoise(v_world_pos.xz * 0.14 - vec2(1.4, 2.8));

	// Smooth North-to-South continental climate sampling via 32x40 hex_climate_lut
	vec2 clim_uv = vec2((v_world_pos.x + HEX_X0) / (32.0 * HEX_DX), (v_world_pos.z + HEX_Z0) / (40.0 * HEX_DZ));
	vec4 clim = texture(hex_climate_lut, clamp(clim_uv, vec2(0.005), vec2(0.995)));
	float c_snow   = clim.r;
	float c_desert = clim.g;
	float c_wet    = clim.b;
	float c_accent = clim.a;
	float is_mesa   = smoothstep(0.82, 0.98, c_accent);
	float is_tropic = smoothstep(0.55, 0.78, c_accent) * (1.0 - is_mesa);
	float is_steppe = smoothstep(0.22, 0.45, c_accent) * (1.0 - is_tropic) * (1.0 - is_mesa);

	vec3 g_col = vec3(0.0);
	vec3 g_nrm = vec3(0.5, 0.5, 1.0);
	float g_rgh = 0.86;
	if (w_grass > 0.005) {
		vec3 g_raw = texture(grass_albedo, uv).rgb;
		float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.06);
		vec3 g_lush = mix(g_raw, vec3(g_luma * 0.40, g_luma * 0.88, g_luma * 0.24), 0.70);
		float macro_v = texture(grass_albedo, uv_macro).g;
		vec3 patch_tint = mix(vec3(0.80, 0.90, 0.74), vec3(1.12, 1.08, 0.82), macro_n1);
		// Sub-North warm ochre/rust steppe shift
		patch_tint = mix(patch_tint, vec3(1.26, 0.94, 0.52), is_steppe * 0.68);
		// Deep saturated tropical emerald shift
		patch_tint = mix(patch_tint, vec3(0.58, 1.06, 0.56), is_tropic * 0.62);
		g_col = g_lush * mix(vec3(0.86, 0.90, 0.82), vec3(1.08, 1.12, 0.90), macro_v) * patch_tint * grass_tint;
		g_nrm = texture(grass_normal, uv).rgb;
		g_rgh = texture(grass_rough, uv).r;
	}

	vec3 d_col = vec3(0.0);
	vec3 d_nrm = vec3(0.5, 0.5, 1.0);
	float d_rgh = 0.90;
	if (w_dirt > 0.005) {
		vec3 rich_loam = texture(dirt_albedo, uv).rgb * dirt_tint;
		rich_loam = mix(rich_loam, vec3(0.76, 0.52, 0.28), is_steppe * 0.45);
		d_col = rich_loam * mix(vec3(0.82, 0.78, 0.72), vec3(1.14, 1.02, 0.82), macro_n2);
		d_nrm = texture(dirt_normal, uv).rgb;
		d_rgh = texture(dirt_rough, uv).r;
	}

	vec3 r_col = vec3(0.0);
	vec3 r_wnrm = wn;
	float r_rgh = 0.88;
	if (w_rock > 0.01) {
		vec3 r_raw = sample_triplanar_color(rock_albedo, v_world_pos, tri_b, rock_triplanar_scale);
		float r_luma = dot(r_raw, vec3(0.299, 0.587, 0.114));
		float strata = 0.82 + 0.20 * sin(v_world_pos.y * 4.6 + v_world_pos.x * 0.28 + v_world_pos.z * 0.22);
		vec3 granite = vec3(r_luma * 0.80, r_luma * 0.83, r_luma * 0.90) * rock_tint;
		vec3 warm_sediment = vec3(r_luma * 1.04, r_luma * 0.84, r_luma * 0.62);
		vec3 red_sandstone = vec3(r_luma * 1.24, r_luma * 0.64, r_luma * 0.36);
		r_col = mix(granite, warm_sediment, 0.36 * cliff_rock + 0.40 * is_steppe);
		r_col = mix(r_col, red_sandstone, max(is_mesa, c_desert * 0.85)) * strata;
		r_col *= mix(1.0, 0.86, talus_band);
		r_wnrm = sample_triplanar_world_normal(rock_normal, v_world_pos, wn, tri_b, rock_triplanar_scale);
		r_rgh = sample_triplanar_r(rock_rough, v_world_pos, tri_b, rock_triplanar_scale);
	}

	vec3 s_col = vec3(0.0);
	vec3 s_nrm = vec3(0.5, 0.5, 1.0);
	float s_rgh = 0.84;
	if (w_sand > 0.005) {
		vec3 s_raw = texture(sand_albedo, uv * 1.35).rgb;
		vec3 s_beach = mix(s_raw, vec3(0.86, 0.78, 0.58), 0.48) * sand_tint;
		// Rich sun-baked golden & terracotta wind-rippled desert dunes!
		float dune_ripple = 0.92 + 0.14 * sin(v_world_pos.x * 1.65 + v_world_pos.z * 0.95 + macro_n1 * 3.0);
		vec3 s_dune = mix(vec3(0.94, 0.72, 0.36), vec3(0.86, 0.48, 0.24), smoothstep(0.32, 0.76, macro_n1)) * dune_ripple;
		s_col = mix(s_beach, s_dune, c_desert) * mix(0.92, 1.08, macro_n2);
		s_nrm = texture(sand_normal, uv * 1.35).rgb;
		s_rgh = mix(texture(sand_rough, uv * 1.35).r, 0.76, c_desert * 0.6);
	}

	vec3 albedo = g_col * w_grass + d_col * w_dirt + r_col * w_rock + s_col * w_sand;
	float rough = g_rgh * w_grass + d_rgh * w_dirt + r_rgh * w_rock + s_rgh * w_sand;

	// Smoothly blended Per-Hex Biotope Surface Tint from 32x40 LUT (ZERO hex-edge seams when grid is OFF!)
	vec4 hinfo = world_to_hex_info(v_world_pos.xz);
	float wet = 1.0 - smoothstep(water_level - 0.04, water_level + 0.12, v_world_pos.y);
	if (hinfo.w > 0.5) {
		vec4 lut = texture(hex_tint_lut, clamp(clim_uv, vec2(0.005), vec2(0.995)));
		vec3 hex_tint = lut.rgb * 1.5;
		albedo *= mix(vec3(1.0), hex_tint, (1.0 - cliff_rock * 0.85) * 0.62);
		wet = max(wet, lut.a * 0.55);
	}

	// Crisp Arctic Snow Blanket in Belt 1 (leaves steep dark granite cliffs exposed!)
	float snow_noise = (macro_n1 * 0.6 + macro_n2 * 0.4 - 0.5) * 0.32;
	float snow_mask = smoothstep(0.28, 0.72, c_snow + snow_noise) * (1.0 - cliff_rock * 0.82) * smoothstep(water_level - 0.08, water_level + 0.18, v_world_pos.y);
	vec3 snow_alb = mix(vec3(0.84, 0.90, 0.98), vec3(0.97, 0.98, 1.00), smoothstep(0.25, 0.85, macro_n2));
	albedo = mix(albedo, snow_alb, snow_mask * 0.94);
	rough = mix(rough, 0.46, snow_mask * 0.80);

	// Wet shoreline / marsh darkening (reduced on arctic snow)
	wet *= (1.0 - snow_mask * 0.75);
	albedo *= mix(1.0, 0.58, wet);
	rough = mix(rough, 0.28, wet * 0.82);
	albedo *= mix(0.84, 1.04, v_ao);

	// Slowly drifting soft cloud shadows sweeping across the 32x40 continent!
	vec2 cloud_uv = v_world_pos.xz * 0.020 + vec2(TIME * 0.011, TIME * 0.005);
	float c_raw = cloud_fbm(cloud_uv);
	float cloud_mask = smoothstep(0.47, 0.73, c_raw);
	albedo *= mix(vec3(1.0), vec3(0.76, 0.82, 0.90), cloud_mask * cloud_shadow_strength);

	// Optional crisp pointy-top hex grid overlay (0.0 = seamless organic nature)
	if (hex_grid_opacity > 0.001 && hinfo.w > 0.5) {
		float edge_dist = abs(hinfo.z);
		float aa = max(fwidth(hinfo.z) * 1.15, 0.018);
		float hex_mask = 1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist);
		float above_water = smoothstep(water_level - 0.35, water_level + 0.08, v_world_pos.y);
		float blend_amt = hex_mask * hex_grid_opacity * mix(0.55, 1.0, above_water);
		albedo = mix(albedo, hex_line_color, blend_amt);
		EMISSION = hex_line_color * blend_amt * 0.20;
	}

	vec3 flat_nrm = normalize(g_nrm * w_grass + d_nrm * w_dirt + vec3(0.5, 0.5, 1.0) * w_rock + s_nrm * w_sand);
	NORMAL_MAP = mix(flat_nrm, vec3(0.5, 0.5, 1.0), snow_mask * 0.65);
	NORMAL_MAP_DEPTH = normal_strength * (1.0 - w_rock * 0.65) * (1.0 - snow_mask * 0.55);
	if (w_rock > 0.05) {
		vec3 rock_view_nrm = normalize((VIEW_MATRIX * vec4(r_wnrm, 0.0)).xyz);
		NORMAL = normalize(mix(NORMAL, rock_view_nrm, w_rock * 0.85));
	}

	ALBEDO = albedo;
	ROUGHNESS = clamp(rough, 0.24, 0.98);
	METALLIC = 0.0;
	SPECULAR = mix(0.32, 0.52, max(wet, snow_mask * 0.6));
}
