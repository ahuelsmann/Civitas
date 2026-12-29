shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #108 — Seamless Organic 25x25 Continent PBR Splatting Terrain Shader
// + Domain-Warped 512x512 Coastline SDF + Wet-to-Dry Golden Sand Ramp (ZERO hex stair-stepping!)
// + Bilinear Biome Tint LUT + World-Space Triplanar Cliff Rock + Terrain-Aware [G] Hex Overlay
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

// 25x25 Per-Hex Biotope Tint LUT (filter_linear for organic biome flow — ZERO hex stair-stepping!)
uniform sampler2D hex_tint_lut : filter_linear, repeat_disable;
// 512x512 Continuous Coastline SDF (positive inland, negative in ocean)
uniform sampler2D coast_sdf_tex : filter_linear, repeat_disable;
uniform vec2 terrain_half_extents = vec2(68.0, 58.0);

uniform vec3 grass_tint : source_color = vec3(0.86, 0.94, 0.68);
uniform vec3 dirt_tint  : source_color = vec3(0.88, 0.78, 0.60);
uniform vec3 rock_tint  : source_color = vec3(0.76, 0.78, 0.82);
uniform vec3 sand_tint  : source_color = vec3(1.22, 1.12, 0.84);
uniform vec3 style_grade_tint : source_color = vec3(1.0, 1.0, 1.0);
uniform float micro_detail_strength = 0.28;

uniform float uv_scale = 1.25;
uniform float rock_triplanar_scale = 0.34;
uniform float water_level = -0.22;
uniform float normal_strength = 1.35;
uniform float cloud_shadow_strength = 0.22;

// Subtle Terrain-Aware Pointy-Top Hex Grid Overlay (world XZ)
uniform float hex_grid_opacity : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hex_line_color : source_color = vec3(1.0, 0.94, 0.70);
uniform float hex_radius = 2.6;
uniform float hex_line_width = 0.056;

const float SQRT3 = 1.73205080757;
const float HEX_DX = 4.50333209968;
const float HEX_DZ = 3.90000000000;
const float HEX_X0 = 55.1658182211;
const float HEX_Z0 = 46.8000000000;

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

float sample_coast_sdf(vec2 world_xz) {
	vec2 sdf_uv = (world_xz + terrain_half_extents) / (terrain_half_extents * 2.0);
	return texture(coast_sdf_tex, clamp(sdf_uv, vec2(0.001), vec2(0.999))).r;
}

vec4 sample_biome_lut_smooth(vec2 world_xz) {
	float ro_f = (world_xz.y + HEX_Z0) / HEX_DZ;
	float odd_shift = 0.25 - 0.25 * cos(ro_f * 3.14159265);
	float qo_f = (world_xz.x + HEX_X0) / HEX_DX - odd_shift;
	vec2 lut_uv = (vec2(qo_f, ro_f) + vec2(0.5)) / 25.0;
	return texture(hex_tint_lut, clamp(lut_uv, vec2(0.02), vec2(0.98)));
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
	float in_board = (qo >= 0 && qo < 25 && ro >= 0 && ro < 25) ? 1.0 : 0.0;
	return vec4(float(qo), float(ro), hex_sdf, in_board);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec2 uv = UV * uv_scale;
	vec2 uv_macro = UV * (uv_scale * 0.22);
	vec3 wn = normalize(v_world_nrm);
	vec3 tri_b = triplanar_weights(wn);

	float w_dirt = COLOR.r;
	float w_rock = COLOR.g;
	float v_ao   = COLOR.a;

	// Steep L1->L2 & L2->L3 cliff escarpment rock blend (32-54 degrees)
	float slope_angle = acos(clamp(wn.y, 0.0, 1.0));
	float cliff_rock = smoothstep(radians(32.0), radians(54.0), slope_angle);
	float talus_band = smoothstep(radians(18.0), radians(30.0), slope_angle) * (1.0 - cliff_rock);
	w_rock = clamp(max(w_rock, cliff_rock + talus_band * 0.45), 0.0, 1.0);
	w_dirt *= (1.0 - cliff_rock * 0.92);

	// Smooth bilinear biome LUT (with swamp wetness flag in .a)
	vec4 lut = sample_biome_lut_smooth(v_world_pos.xz);
	float swamp_w = lut.a;

	// Domain-warped fBM continuous Coastline SDF + height-based wet-to-dry golden sand ramp!
	vec2 p = v_world_pos.xz;
	vec2 q = p + 0.65 * (vec2(cloud_fbm(p * 0.32), cloud_fbm(p * 0.32 + 17.0)) - 0.5);
	float d = sample_coast_sdf(q);
	float h = v_world_pos.y - water_level;
	float w_sand_coast = (1.0 - smoothstep(0.35, 1.15, d)) * (1.0 - smoothstep(0.10, 0.52, h)) * (1.0 - cliff_rock);
	// Soft sandy riverbanks & pond margins (suppressed in swamp marsh)
	float w_sand_river = (1.0 - smoothstep(-0.06, 0.24, h)) * (1.0 - cliff_rock) * 0.72;
	float w_sand = clamp(max(w_sand_coast, w_sand_river), 0.0, 1.0) * (1.0 - swamp_w * 0.85);
	w_dirt *= (1.0 - w_sand * 0.80);

	float sum_other = w_dirt + w_rock + w_sand;
	float w_grass = clamp(1.0 - sum_other, 0.0, 1.0);
	float norm_sum = w_grass + w_dirt + w_rock + w_sand;
	w_grass /= norm_sum;
	w_dirt  /= norm_sum;
	w_rock  /= norm_sum;
	w_sand  /= norm_sum;

	// Macro-biome continental ground variation (breaks up uniform green carpet!)
	float macro_n1 = cloud_fbm(v_world_pos.xz * 0.042 + vec2(3.1, 1.7));
	float macro_n2 = vnoise(v_world_pos.xz * 0.14 - vec2(1.4, 2.8));
	float micro_n1 = vnoise(v_world_pos.xz * 0.85 + vec2(7.3, 4.1));
	float micro_n2 = vnoise(v_world_pos.xz * 2.65 - vec2(2.1, 6.4));
	float micro_detail = (micro_n1 * 0.60 + micro_n2 * 0.40) - 0.5;
	float south_warmth = smoothstep(-4.0, 32.0, v_world_pos.z);
	float north_cool = smoothstep(-4.0, -34.0, v_world_pos.z);
	float ridge_warmth = smoothstep(0.85, 2.35, v_world_pos.y) * smoothstep(0.76, 0.98, wn.y);
	float forest_humus = clamp(w_dirt * 1.35 + (1.0 - v_ao) * 0.65, 0.0, 1.0);

	vec3 g_col = vec3(0.0);
	vec3 g_nrm = vec3(0.5, 0.5, 1.0);
	float g_rgh = 0.86;
	if (w_grass > 0.005) {
		vec3 g_raw = texture(grass_albedo, uv).rgb;
		vec3 g_fine = texture(grass_albedo, uv * 3.15).rgb;
		g_raw = mix(g_raw, g_fine, 0.24);
		float g_luma = max(dot(g_raw, vec3(0.299, 0.587, 0.114)), 0.06);
		vec3 g_lush = mix(g_raw, vec3(g_luma * 0.44, g_luma * 0.86, g_luma * 0.28), 0.64);
		float macro_v = texture(grass_albedo, uv_macro).g;
		vec3 patch_tint = mix(vec3(0.74, 0.85, 0.72), vec3(1.18, 1.10, 0.80), macro_n1);
		patch_tint = mix(patch_tint, vec3(1.18, 1.02, 0.72), south_warmth * 0.34);
		patch_tint = mix(patch_tint, vec3(0.82, 0.93, 0.91), north_cool * 0.24);
		// Warm sun-baked highland ridges vs darker rich humus under tree carpets
		patch_tint = mix(patch_tint, vec3(1.16, 1.08, 0.84), ridge_warmth * 0.32);
		patch_tint = mix(patch_tint, vec3(0.66, 0.74, 0.58), forest_humus * 0.28);
		g_col = g_lush * mix(vec3(0.84, 0.88, 0.80), vec3(1.10, 1.12, 0.92), macro_v) * patch_tint * grass_tint;
		g_col *= (1.0 + micro_detail * micro_detail_strength);
		vec3 gn_base = texture(grass_normal, uv).rgb;
		vec3 gn_fine = texture(grass_normal, uv * 3.25).rgb;
		g_nrm = normalize(mix(gn_base, gn_fine, 0.34));
		g_rgh = clamp(texture(grass_rough, uv).r + micro_detail * 0.16, 0.42, 0.98);
	}

	vec3 d_col = vec3(0.0);
	vec3 d_nrm = vec3(0.5, 0.5, 1.0);
	float d_rgh = 0.90;
	if (w_dirt > 0.005) {
		vec3 rich_loam = mix(texture(dirt_albedo, uv).rgb, texture(dirt_albedo, uv * 2.85).rgb, 0.22) * dirt_tint;
		d_col = rich_loam * mix(vec3(0.76, 0.72, 0.66), vec3(1.12, 1.02, 0.84), macro_n2);
		d_col *= (1.0 + micro_detail * (micro_detail_strength * 0.85));
		d_nrm = normalize(mix(texture(dirt_normal, uv).rgb, texture(dirt_normal, uv * 2.85).rgb, 0.30));
		d_rgh = clamp(texture(dirt_rough, uv).r + micro_detail * 0.14, 0.48, 0.98);
	}

	vec3 r_col = vec3(0.0);
	vec3 r_wnrm = wn;
	float r_rgh = 0.88;
	if (w_rock > 0.01) {
		vec3 r_raw = sample_triplanar_color(rock_albedo, v_world_pos, tri_b, rock_triplanar_scale);
		float r_luma = dot(r_raw, vec3(0.299, 0.587, 0.114));
		float strata = 0.84 + 0.18 * sin(v_world_pos.y * 4.4 + v_world_pos.x * 0.30 + v_world_pos.z * 0.24);
		vec3 granite = vec3(r_luma * 0.80, r_luma * 0.81, r_luma * 0.86) * rock_tint;
		vec3 warm_sediment = vec3(r_luma * 0.98, r_luma * 0.88, r_luma * 0.74);
		r_col = mix(granite, warm_sediment, 0.36 * cliff_rock + 0.20 * south_warmth) * strata;
		r_col *= mix(1.0, 0.86, talus_band);
		r_wnrm = sample_triplanar_world_normal(rock_normal, v_world_pos, wn, tri_b, rock_triplanar_scale);
		r_rgh = sample_triplanar_r(rock_rough, v_world_pos, tri_b, rock_triplanar_scale);
	}

	vec3 s_col = vec3(0.0);
	vec3 s_nrm = vec3(0.5, 0.5, 1.0);
	float s_rgh = 0.84;
	if (w_sand > 0.005) {
		vec3 s_raw = texture(sand_albedo, uv * 1.35).rgb;
		vec3 s_warm = mix(s_raw, vec3(0.86, 0.78, 0.56), 0.52);
		s_col = s_warm * sand_tint * mix(0.92, 1.08, macro_n2);
		s_nrm = texture(sand_normal, uv * 1.35).rgb;
		s_rgh = texture(sand_rough, uv * 1.35).r;
	}

	vec3 albedo = g_col * w_grass + d_col * w_dirt + r_col * w_rock + s_col * w_sand;
	float rough = g_rgh * w_grass + d_rgh * w_dirt + r_rgh * w_rock + s_rgh * w_sand;

	// Smooth bilinear biome color tint (ZERO hex stair-stepping!)
	vec3 hex_tint = lut.rgb * 1.5;
	float tint_mask = (1.0 - cliff_rock * 0.85) * (1.0 - w_sand * 0.65);
	albedo *= mix(vec3(1.0), hex_tint, tint_mask * 0.72);
	albedo *= style_grade_tint;

	// Realistic wet-sand shoreline right at the waterline (h < 0.12 m, roughness 0.35)!
	float wet_shore = 1.0 - smoothstep(-0.02, 0.12, h);
	float wet = max(wet_shore, swamp_w * 0.50);
	albedo *= mix(1.0, 0.62, wet);
	rough = mix(rough, 0.35, wet * 0.85);
	albedo *= mix(0.84, 1.04, v_ao);

	// Slowly drifting soft cloud shadows across the continent
	vec2 cloud_uv = v_world_pos.xz * 0.024 + vec2(TIME * 0.012, TIME * 0.006);
	float c_raw = cloud_fbm(cloud_uv);
	float cloud_mask = smoothstep(0.46, 0.72, c_raw);
	albedo *= mix(vec3(1.0), vec3(0.76, 0.82, 0.90), cloud_mask * cloud_shadow_strength);

	// Subtle, terrain-aware pointy-top hex grid overlay (faded over steep cliffs & deep rivers!)
	if (hex_grid_opacity > 0.001) {
		vec4 hinfo = world_to_hex_info(v_world_pos.xz);
		if (hinfo.w > 0.5) {
			float edge_dist = abs(hinfo.z);
			float aa = max(fwidth(hinfo.z) * 1.25, 0.018);
			float hex_mask = 1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist);
			float above_water = smoothstep(water_level - 0.38, water_level + 0.12, v_world_pos.y);
			float cliff_fade = 1.0 - cliff_rock * 0.78;
			float blend_amt = hex_mask * hex_grid_opacity * cliff_fade * mix(0.28, 1.0, above_water);
			albedo = mix(albedo, hex_line_color, blend_amt);
			EMISSION = hex_line_color * blend_amt * 0.16;
		}
	}

	vec3 flat_nrm = normalize(g_nrm * w_grass + d_nrm * w_dirt + vec3(0.5, 0.5, 1.0) * w_rock + s_nrm * w_sand);
	NORMAL_MAP = flat_nrm;
	NORMAL_MAP_DEPTH = normal_strength * (1.0 - w_rock * 0.65);
	if (w_rock > 0.05) {
		vec3 rock_view_nrm = normalize((VIEW_MATRIX * vec4(r_wnrm, 0.0)).xyz);
		NORMAL = normalize(mix(NORMAL, rock_view_nrm, w_rock * 0.85));
	}

	ALBEDO = albedo;
	ROUGHNESS = clamp(rough, 0.28, 0.98);
	METALLIC = 0.0;
	SPECULAR = mix(0.30, 0.52, wet);
}
