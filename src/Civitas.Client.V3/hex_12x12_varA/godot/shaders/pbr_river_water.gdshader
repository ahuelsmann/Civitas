shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

// Variant A MS3 — Crystal-Clear Vivid Turquoise-to-Sapphire Game Water with Specular Shimmer & Crisp Foam
uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D hex_tint_lut : filter_nearest, repeat_disable;

uniform vec3 shallow_color : source_color = vec3(0.05, 0.78, 0.76);
uniform vec3 deep_color    : source_color = vec3(0.03, 0.24, 0.56);
uniform vec3 horizon_ocean : source_color = vec3(0.05, 0.30, 0.64);
uniform vec3 foam_color    : source_color = vec3(0.98, 0.99, 1.0);
uniform float absorption_depth = 0.88;
uniform float foam_width = 0.22;
uniform float water_roughness = 0.045;
uniform float wave_strength = 0.32;
uniform float flow_speed = 0.34;

uniform float hex_grid_opacity : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hex_line_color : source_color = vec3(1.0, 0.94, 0.72);
uniform float hex_radius = 2.6;
uniform float hex_line_width = 0.056;

const float SQRT3 = 1.73205080757;
const float HEX_DX = 4.50333209968;
const float HEX_DZ = 3.90000000000;
const float HEX_X0 = 25.8941595732;
const float HEX_Z0 = 21.4500000000;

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
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

float water_height(vec2 p, float t) {
	vec2 p1 = p * 1.15 + vec2(-t * flow_speed, t * flow_speed * 0.45);
	vec2 p2 = p * 2.25 + vec2(-t * flow_speed * 0.65, -t * flow_speed * 0.35);
	return value_noise(p1) * 0.60 + value_noise(p2) * 0.40 + 0.18 * sin(p.x * 2.6 + t * 1.85 + p.y * 1.45);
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
	float in_board = (qo >= 0 && qo < 12 && ro >= 0 && ro < 12) ? 1.0 : 0.0;
	return vec4(float(qo), float(ro), hex_sdf, in_board);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += 0.015 * sin(v_world_pos.x * 1.7 + TIME * 1.6) * cos(v_world_pos.z * 2.0 - TIME * 1.3);
}

void fragment() {
	float t = TIME;
	float eps = 0.065;
	float h0 = water_height(v_world_pos.xz, t);
	float hx = water_height(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = water_height(v_world_pos.xz + vec2(0.0, eps), t);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * wave_strength / eps, 1.0, (h0 - hz) * wave_strength / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = 0.68;

	float raw_depth = texture(depth_texture, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	float water_depth = max(0.0, -view_pos.z - (-VERTEX.z));

	float depth_factor = clamp(1.0 - exp(-water_depth / max(absorption_depth, 0.05)), 0.0, 1.0);

	// Per-Hex Swamp Water Check from 12x12 LUT (A channel = swamp_marsh flag)
	vec4 hinfo = world_to_hex_info(v_world_pos.xz);
	float w_swamp = 0.0;
	if (hinfo.w > 0.5) {
		w_swamp = texelFetch(hex_tint_lut, ivec2(int(hinfo.x), int(hinfo.y)), 0).a;
	}
	// Rich mossy emerald-teal for swamps instead of muddy grey-brown
	vec3 eff_shallow = mix(shallow_color, vec3(0.09, 0.36, 0.26), w_swamp * 0.90);
	vec3 eff_deep = mix(deep_color, vec3(0.03, 0.16, 0.14), w_swamp * 0.90);

	vec3 body_col = mix(eff_shallow, eff_deep, depth_factor);
	// Smooth ocean transition far outside the 12x12 island
	float dist_from_center = length(v_world_pos.xz);
	float outer_ocean = smoothstep(32.0, 88.0, dist_from_center);
	body_col = mix(body_col, horizon_ocean, outer_ocean * 0.65);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2);
	body_col = mix(body_col, vec3(0.46, 0.84, 1.0), fresnel * 0.42);

	// Crisp white coastal & riverbank foam rings
	float foam_noise = value_noise(v_world_pos.xz * 4.8 + vec2(t * 0.50, -t * 0.28));
	float shore_foam = smoothstep(foam_width, 0.015, water_depth) * smoothstep(0.26, 0.68, foam_noise + (1.0 - water_depth / max(foam_width, 0.01)) * 0.52);
	shore_foam *= (1.0 - w_swamp * 0.68) * (1.0 - outer_ocean);

	// Subtle animated sunlight sparkle glints on wave crests
	float shimmer = smoothstep(0.76, 0.94, h0) * (1.0 - w_swamp * 0.85) * 0.22;

	vec3 final_col = mix(body_col, foam_color, clamp(shore_foam * 0.88, 0.0, 0.90));
	vec3 em_col = vec3(0.40, 0.78, 0.95) * shimmer;

	if (hex_grid_opacity > 0.001 && hinfo.w > 0.5) {
		float edge_dist = abs(hinfo.z);
		float aa = max(fwidth(hinfo.z) * 1.15, 0.015);
		float hmask = (1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist)) * hex_grid_opacity * 0.78;
		final_col = mix(final_col, hex_line_color, hmask);
		em_col += hex_line_color * hmask * 0.24;
	}

	ALBEDO = final_col;
	EMISSION = em_col;
	ALPHA = clamp(max(depth_factor * 0.76 + 0.36, max(shore_foam * 0.92, outer_ocean * 0.96)), 0.36, 0.97);
	ROUGHNESS = mix(water_roughness, 0.42, shore_foam);
	METALLIC = 0.0;
	SPECULAR = mix(0.85, 1.0, fresnel);
}
