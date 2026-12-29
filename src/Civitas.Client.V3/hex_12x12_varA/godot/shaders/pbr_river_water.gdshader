shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

// Variant A MS4 — Humankind-2 Painterly Turquoise (#39BCB4) -> Deep Sapphire (#174B78) Water
// Depth gradient over 0.25-2.80 m, roughness=0.26, specular=0.32, soft crisp shoreline foam (~0.14 m)
uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D hex_tint_lut : filter_nearest, repeat_disable;

// #39BCB4 -> (0.224, 0.737, 0.706) ; #174B78 -> (0.090, 0.294, 0.471)
uniform vec3 shallow_color : source_color = vec3(0.224, 0.737, 0.706);
uniform vec3 deep_color    : source_color = vec3(0.090, 0.294, 0.471);
uniform vec3 horizon_ocean : source_color = vec3(0.082, 0.275, 0.448);
uniform vec3 foam_color    : source_color = vec3(0.93, 0.96, 0.97);
uniform float depth_min = 0.25;
uniform float depth_max = 2.80;
uniform float foam_width = 0.14;
uniform float water_roughness = 0.26;
uniform float wave_strength = 0.22;
uniform float flow_speed = 0.28;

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
	vec2 p1 = p * 0.95 + vec2(-t * flow_speed, t * flow_speed * 0.40);
	vec2 p2 = p * 1.95 + vec2(-t * flow_speed * 0.55, -t * flow_speed * 0.30);
	return value_noise(p1) * 0.62 + value_noise(p2) * 0.38 + 0.14 * sin(p.x * 2.1 + t * 1.5 + p.y * 1.3);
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
	VERTEX.y += 0.012 * sin(v_world_pos.x * 1.4 + TIME * 1.4) * cos(v_world_pos.z * 1.6 - TIME * 1.1);
}

void fragment() {
	float t = TIME;
	float eps = 0.075;
	float h0 = water_height(v_world_pos.xz, t);
	float hx = water_height(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = water_height(v_world_pos.xz + vec2(0.0, eps), t);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * wave_strength / eps, 1.0, (h0 - hz) * wave_strength / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = 0.52;

	// Reconstruct vertical water depth in world meters cleanly from depth buffer
	float raw_depth = texture(depth_texture, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	vec4 world_bed = INV_VIEW_MATRIX * vec4(view_pos.xyz, 1.0);
	float vertical_depth = max(0.0, v_world_pos.y - world_bed.y);

	// Turquoise (#39BCB4) -> Deep Sapphire (#174B78) over 0.25-2.80 m depth!
	float depth_factor = smoothstep(depth_min, depth_max, vertical_depth);

	// Per-Hex Swamp Water Check from 12x12 LUT (A channel = swamp_marsh flag)
	vec4 hinfo = world_to_hex_info(v_world_pos.xz);
	float w_swamp = 0.0;
	if (hinfo.w > 0.5) {
		w_swamp = texelFetch(hex_tint_lut, ivec2(int(hinfo.x), int(hinfo.y)), 0).a;
	}
	vec3 eff_shallow = mix(shallow_color, vec3(0.11, 0.36, 0.26), w_swamp * 0.88);
	vec3 eff_deep = mix(deep_color, vec3(0.04, 0.16, 0.14), w_swamp * 0.88);

	vec3 body_col = mix(eff_shallow, eff_deep, depth_factor);

	// Smooth deep sapphire ocean beyond the 12x12 coastal shelf
	float dist_from_center = length(v_world_pos.xz);
	float outer_ocean = smoothstep(33.0, 78.0, dist_from_center);
	body_col = mix(body_col, horizon_ocean, outer_ocean * 0.85);

	// Gentle painterly fresnel sky reflection (zero harsh glare)
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.6);
	body_col = mix(body_col, vec3(0.46, 0.72, 0.86), fresnel * 0.22);

	// Soft crisp shoreline foam (~0.14 m width, smooth along SDF coastline, ZERO sawtooth corners!)
	float foam_noise = value_noise(v_world_pos.xz * 3.8 + vec2(t * 0.35, -t * 0.22));
	float foam_edge = 1.0 - smoothstep(0.01, foam_width, vertical_depth);
	float shore_foam = foam_edge * smoothstep(0.32, 0.72, foam_noise + foam_edge * 0.45);
	shore_foam *= (1.0 - w_swamp * 0.75) * (1.0 - outer_ocean);

	vec3 final_col = mix(body_col, foam_color, clamp(shore_foam * 0.72, 0.0, 0.75));
	vec3 em_col = vec3(0.0);

	if (hex_grid_opacity > 0.001 && hinfo.w > 0.5) {
		float edge_dist = abs(hinfo.z);
		float aa = max(fwidth(hinfo.z) * 1.15, 0.015);
		float hmask = (1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist)) * hex_grid_opacity * 0.76;
		final_col = mix(final_col, hex_line_color, hmask);
		em_col += hex_line_color * hmask * 0.20;
	}

	ALBEDO = final_col;
	EMISSION = em_col;
	ALPHA = clamp(max(mix(0.62, 0.96, depth_factor), max(shore_foam * 0.88, outer_ocean * 0.97)), 0.58, 0.98);
	ROUGHNESS = mix(water_roughness, 0.46, shore_foam);
	METALLIC = 0.0;
	SPECULAR = 0.32;
}
