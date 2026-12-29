shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #108 — True Opaque-Pipeline Forward+ SSR Ocean & River Shader
// ZERO hint_screen_texture / ZERO hint_depth_texture -> stays in Godot 4.7 Forward+ OPAQUE pass
// so Screen-Space Reflections (SSR) genuinely reflect alpine massifs, cliffs, forests & sky!
// Uses exact baked 241x241 float32 terrain_heightmap_tex for bathymetry depth:
// Deep teal (#249D99) shallows -> rich deep navy (#092C49) ocean + dual-layer animated wave normals
// + warm golden sun-glint + delicate soft shoreline foam (width = 0.11 m).
uniform sampler2D terrain_heightmap_tex : filter_linear, repeat_disable;
uniform sampler2D hex_tint_lut          : filter_linear, repeat_disable;
uniform vec2 terrain_half_extents = vec2(68.0, 58.0);
uniform float water_level = -0.22;

uniform vec3 shallow_color : source_color = vec3(0.141, 0.616, 0.600); // #249D99
uniform vec3 deep_color    : source_color = vec3(0.035, 0.173, 0.286); // #092C49
uniform vec3 horizon_ocean : source_color = vec3(0.025, 0.135, 0.245);
uniform vec3 fresnel_sky_color : source_color = vec3(0.46, 0.68, 0.86);
uniform vec3 glint_color   : source_color = vec3(1.0, 0.93, 0.76);
uniform float glint_intensity = 1.0;
uniform vec3 foam_color    : source_color = vec3(0.92, 0.96, 0.98);
uniform float depth_min = 0.14;
uniform float depth_max = 2.45;
uniform float foam_width = 0.11;
uniform float water_roughness = 0.14;
uniform float wave_strength = 0.20;
uniform float flow_speed = 0.30;
uniform vec3 sun_dir = vec3(0.56, 0.59, 0.58);
uniform float cloud_shadow_strength = 0.22;
uniform float caustics_strength = 0.52;
uniform float stylized_foam = 0.0;
uniform int stone_ripple_count = 0;
uniform vec4 stone_ripples[16]; // xy = world XZ, z = stone radius, w = enabled

uniform float hex_grid_opacity : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hex_line_color : source_color = vec3(1.0, 0.94, 0.72);
uniform float hex_radius = 2.6;
uniform float hex_line_width = 0.056;

const float SQRT3 = 1.73205080757;
const float HEX_DX = 4.50333209968;
const float HEX_DZ = 3.90000000000;
const float HEX_X0 = 55.1658182211;
const float HEX_Z0 = 46.8000000000;

varying vec3 v_world_pos;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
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
	return 0.65 * value_noise(p) + 0.35 * value_noise(p * 2.05 + vec2(4.2, 1.7));
}

// Fast 2D Voronoi cell-edge distance for crisp underwater sunlight caustics
float voronoi_caustic_layer(vec2 p) {
	vec2 n = floor(p);
	vec2 f = fract(p);
	float md1 = 8.0;
	float md2 = 8.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 cell = n + g;
			vec2 o = vec2(hash21(cell), hash21(cell + vec2(37.2, 17.9)));
			vec2 r = g + (0.2 + 0.6 * o) - f;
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
	return 1.0 - smoothstep(0.0, 0.28, edge);
}

float underwater_caustics(vec2 xz, float t) {
	vec2 p1 = xz * 1.35 + vec2(t * 0.20, t * 0.30);
	vec2 p2 = xz * 1.90 + vec2(-t * 0.24, t * 0.22) + vec2(11.3, 5.7);
	float c1 = voronoi_caustic_layer(p1);
	float c2 = voronoi_caustic_layer(p2);
	return clamp(pow(c1 * 0.55 + c2 * 0.55, 1.35) + c1 * c2 * 0.35, 0.0, 1.0);
}

float water_height(vec2 p, float t) {
	vec2 p1 = p * 0.72 + vec2(-t * flow_speed, t * flow_speed * 0.44);
	vec2 p2 = p * 2.25 + vec2(t * flow_speed * 0.56, -t * flow_speed * 0.68);
	return value_noise(p1) * 0.58 + value_noise(p2) * 0.42 + 0.10 * sin(p.x * 2.4 + t * 1.9 + p.y * 1.6);
}

float sample_bed_height(vec2 world_xz) {
	vec2 hm_uv = (world_xz + terrain_half_extents) / (terrain_half_extents * 2.0);
	if (hm_uv.x < 0.0 || hm_uv.x > 1.0 || hm_uv.y < 0.0 || hm_uv.y > 1.0) {
		return -3.20;
	}
	return texture(terrain_heightmap_tex, hm_uv).r;
}

float sample_swamp_smooth(vec2 world_xz) {
	float ro_f = (world_xz.y + HEX_Z0) / HEX_DZ;
	float odd_shift = 0.25 - 0.25 * cos(ro_f * 3.14159265);
	float qo_f = (world_xz.x + HEX_X0) / HEX_DX - odd_shift;
	vec2 lut_uv = (vec2(qo_f, ro_f) + vec2(0.5)) / 25.0;
	if (lut_uv.x < 0.0 || lut_uv.x > 1.0 || lut_uv.y < 0.0 || lut_uv.y > 1.0) {
		return 0.0;
	}
	return texture(hex_tint_lut, lut_uv).a;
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
	VERTEX.y += 0.014 * sin(v_world_pos.x * 1.15 + TIME * 1.45) * cos(v_world_pos.z * 1.35 - TIME * 1.15);
}

void fragment() {
	float t = TIME;
	float eps = 0.070;
	float h0 = water_height(v_world_pos.xz, t);
	float hx = water_height(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = water_height(v_world_pos.xz + vec2(0.0, eps), t);

	float dist_from_center = length(v_world_pos.xz);
	float outer_ocean = smoothstep(64.0, 165.0, dist_from_center);
	float far_calm = 1.0 - smoothstep(140.0, 380.0, dist_from_center);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * wave_strength * mix(0.28, 1.0, far_calm) / eps, 1.0, (h0 - hz) * wave_strength * mix(0.28, 1.0, far_calm) / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = mix(0.16, 0.52, far_calm);

	// Exact baked heightmap bathymetry depth (100% opaque -> Forward+ SSR enabled!)
	float bed_y = sample_bed_height(v_world_pos.xz);
	float vertical_depth = max(0.0, water_level - bed_y);
	float depth_factor = smoothstep(depth_min, depth_max, vertical_depth);

	float w_swamp = sample_swamp_smooth(v_world_pos.xz);
	vec3 eff_shallow = mix(shallow_color, vec3(0.09, 0.28, 0.22), w_swamp * 0.85);
	vec3 eff_deep = mix(deep_color, vec3(0.03, 0.12, 0.10), w_swamp * 0.85);

	// Warm sunlit sandy-bed tint peeking softly through very shallow water (< 0.35 m)
	vec3 shallow_bed = vec3(0.56, 0.58, 0.44);
	float shallow_clarity = (1.0 - smoothstep(0.02, 0.42, vertical_depth)) * (1.0 - w_swamp * 0.85);
	vec3 water_tint = mix(eff_shallow, eff_deep, depth_factor);
	water_tint = mix(water_tint, shallow_bed * 0.55 + eff_shallow * 0.55, shallow_clarity * 0.45);

	// Dual-scrolling animated Voronoi underwater caustics on shallow riverbeds & coastal shallows (0.0 - 1.5 m)
	float cam_dist = length(CAMERA_POSITION_WORLD - v_world_pos);
	float caustic_dist_fade = 1.0 - smoothstep(38.0, 115.0, cam_dist);
	float caustic_depth_mask = smoothstep(0.02, 0.16, vertical_depth) * (1.0 - smoothstep(0.55, 1.45, vertical_depth));
	float caustic_vis = caustic_depth_mask * (1.0 - w_swamp * 0.90) * (1.0 - outer_ocean) * mix(0.28, 1.0, caustic_dist_fade);
	float caust_pat = 0.0;
	if (caustic_vis > 0.01 && caustics_strength > 0.01) {
		caust_pat = underwater_caustics(v_world_pos.xz, t) * caustic_vis * caustics_strength;
	}

	vec3 body_col = mix(water_tint, horizon_ocean, outer_ocean * 0.88);
	// Project sunlit golden-aqua caustic filigree onto shallow riverbed
	vec3 caustic_tint = mix(vec3(0.55, 0.96, 0.92), vec3(1.0, 0.95, 0.72), 0.52);
	body_col += caustic_tint * caust_pat * 0.30;

	// Subtle Fresnel sky sheen complementing true Forward+ SSR reflections
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	body_col = mix(body_col, fresnel_sky_color, fresnel * 0.30);

	// Drifting soft cloud shadows matching terrain
	vec2 cloud_uv = v_world_pos.xz * 0.024 + vec2(t * 0.012, t * 0.006);
	float cloud_mask = smoothstep(0.46, 0.72, cloud_fbm(cloud_uv));
	body_col *= mix(vec3(1.0), vec3(0.76, 0.83, 0.92), cloud_mask * cloud_shadow_strength * far_calm);

	// Sun-glint specular sparkles across wave crests (attenuated gently at extreme horizon)
	vec3 world_view = normalize(CAMERA_POSITION_WORLD - v_world_pos);
	vec3 half_vec = normalize(normalize(sun_dir) + world_view);
	float spec_broad = pow(max(dot(ripple_nrm, half_vec), 0.0), 52.0);
	float sparkle_noise = value_noise(v_world_pos.xz * 3.8 + vec2(t * 0.9, -t * 0.7));
	float spec_glint = pow(max(dot(ripple_nrm, half_vec), 0.0), 155.0) * smoothstep(0.48, 0.86, sparkle_noise);
	float sun_vis = 1.0 - cloud_mask * 0.65;
	vec3 glint_col = glint_color * glint_intensity * (spec_broad * 0.28 + spec_glint * 0.95) * sun_vis * (1.0 - w_swamp * 0.85) * mix(0.25, 1.0, far_calm);

	// Delicate soft shoreline foam (width 0.11 m, zero synthetic harsh white ring!)
	float foam_noise = value_noise(v_world_pos.xz * 4.2 + vec2(t * 0.35, -t * 0.22));
	float wave_lap = sin(vertical_depth * 26.0 - t * 2.4) * 0.5 + 0.5;
	float foam_edge = (1.0 - smoothstep(0.005, foam_width, vertical_depth)) * smoothstep(0.0, 0.02, vertical_depth);
	float shore_foam = foam_edge * smoothstep(0.42, 0.84, foam_noise + wave_lap * 0.22);
	shore_foam *= (1.0 - w_swamp * 0.80) * (1.0 - outer_ocean);

	// Stepping-stone & emergent river-boulder animated concentric foam rings + downstream wake!
	float stone_foam = 0.0;
	for (int si = 0; si < 16; si++) {
		if (si >= stone_ripple_count) break;
		vec4 sr = stone_ripples[si];
		if (sr.w < 0.5) continue;
		vec2 rel = v_world_pos.xz - sr.xy;
		float dist = length(rel);
		if (dist < sr.z + 1.45) {
			float d_edge = dist - sr.z;
			// Organic frothy collar hugging the stone rim + delicate ripple
			float collar = smoothstep(-0.08, 0.02, d_edge) * (1.0 - smoothstep(0.03, 0.24, d_edge));
			float outer_ring = smoothstep(0.14, 0.22, d_edge) * (1.0 - smoothstep(0.24, 0.48, d_edge));
			float ring_wave = 0.5 + 0.5 * sin(d_edge * 22.0 - t * 3.4 + float(si) * 1.1);
			float lace = smoothstep(0.32, 0.82, foam_noise * 0.68 + ring_wave * 0.48);
			float ring_f = (collar * 0.85 + outer_ring * 0.45 * ring_wave) * lace;
			// Subtle downstream V-wake trailing south (+Z) behind stepping stones
			float wake_z = rel.y - sr.z * 0.25;
			if (wake_z > 0.0 && wake_z < 1.35) {
				float wake_half_w = sr.z * 0.52 + wake_z * 0.28;
				float lat = abs(rel.x);
				float v_arm = 1.0 - smoothstep(0.0, 0.16, abs(lat - wake_half_w * 0.62));
				float wake_fade = (1.0 - smoothstep(0.0, 1.35, wake_z)) * smoothstep(0.0, 0.15, wake_z);
				float wake_rip = 0.5 + 0.5 * sin(wake_z * 16.0 - t * 4.2);
				stone_foam = max(stone_foam, v_arm * wake_fade * (0.35 + 0.65 * wake_rip) * foam_noise * 0.52);
			}
			stone_foam = max(stone_foam, ring_f);
		}
	}

	// Stylized crisp ivory foam accent in Painterly style
	float total_foam = clamp(max(shore_foam * 0.58, stone_foam * mix(0.68, 0.88, stylized_foam)), 0.0, 0.84);
	if (stylized_foam > 0.1) {
		total_foam = mix(total_foam, smoothstep(0.24, 0.48, total_foam) * 0.82, stylized_foam * 0.55);
	}

	vec3 final_col = mix(body_col, foam_color, total_foam);
	vec3 em_col = glint_col + caustic_tint * caust_pat * 0.12 * sun_vis;

	// Subtle terrain-aware hex grid faded gently over deeper water
	if (hex_grid_opacity > 0.001) {
		vec4 hinfo = world_to_hex_info(v_world_pos.xz);
		if (hinfo.w > 0.5) {
			float edge_dist = abs(hinfo.z);
			float aa = max(fwidth(hinfo.z) * 1.25, 0.018);
			float deep_fade = mix(0.58, 0.26, depth_factor);
			float hmask = (1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist)) * hex_grid_opacity * deep_fade;
			final_col = mix(final_col, hex_line_color, hmask);
			em_col += hex_line_color * hmask * 0.14;
		}
	}

	ALBEDO = final_col;
	EMISSION = em_col;
	ROUGHNESS = mix(water_roughness, 0.42, shore_foam);
	METALLIC = 0.08;
	SPECULAR = mix(0.86, 0.35, shore_foam);
}
