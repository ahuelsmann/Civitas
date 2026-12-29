shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// MS5B True AAA Forward+ Ocean & River Shader
// OPAQUE pipeline with screen_texture refraction so Godot 4.7 Forward+ SSR (Screen-Space Reflections)
// reflects the photogrammetry alpine peaks, cliffs, trees, and sky directly on the ocean & river!
// Turquoise (#2CA6A4) shallows -> Deep Marine (#123A5E) ocean + Dual-Layer Animated Wave Normals
// + Fresnel Sky Reflection + Sun Specular Glint + Animated Shoreline Foam + Drifting Cloud Shadows
uniform sampler2D depth_texture  : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
uniform sampler2D hex_tint_lut   : filter_nearest, repeat_disable;

uniform vec3 shallow_color : source_color = vec3(0.173, 0.651, 0.643); // #2CA6A4
uniform vec3 deep_color    : source_color = vec3(0.071, 0.227, 0.369); // #123A5E
uniform vec3 horizon_ocean : source_color = vec3(0.055, 0.195, 0.335);
uniform vec3 foam_color    : source_color = vec3(0.95, 0.98, 0.99);
uniform float depth_min = 0.18;
uniform float depth_max = 2.65;
uniform float foam_width = 0.18;
uniform float water_roughness = 0.08;
uniform float wave_strength = 0.22;
uniform float flow_speed = 0.32;
uniform vec3 sun_dir = vec3(0.56, 0.59, 0.58);
uniform float cloud_shadow_strength = 0.22;

uniform float hex_grid_opacity : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hex_line_color : source_color = vec3(1.0, 0.94, 0.72);
uniform float hex_radius = 2.6;
uniform float hex_line_width = 0.062;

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

// Dual-layer animated wave heightfield (broad swells + crisp sunlit ripples)
float water_height(vec2 p, float t) {
	vec2 p1 = p * 0.72 + vec2(-t * flow_speed, t * flow_speed * 0.44);
	vec2 p2 = p * 2.25 + vec2(t * flow_speed * 0.56, -t * flow_speed * 0.68);
	return value_noise(p1) * 0.58 + value_noise(p2) * 0.42 + 0.10 * sin(p.x * 2.4 + t * 1.9 + p.y * 1.6);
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
	VERTEX.y += 0.015 * sin(v_world_pos.x * 1.15 + TIME * 1.45) * cos(v_world_pos.z * 1.35 - TIME * 1.15);
}

void fragment() {
	float t = TIME;
	float eps = 0.068;
	float h0 = water_height(v_world_pos.xz, t);
	float hx = water_height(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = water_height(v_world_pos.xz + vec2(0.0, eps), t);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * wave_strength / eps, 1.0, (h0 - hz) * wave_strength / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = 0.55;

	// Reconstruct vertical water depth from depth buffer
	float raw_depth = texture(depth_texture, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	vec4 world_bed = INV_VIEW_MATRIX * vec4(view_pos.xyz, 1.0);
	float vertical_depth = max(0.0, v_world_pos.y - world_bed.y);

	float depth_factor = smoothstep(depth_min, depth_max, vertical_depth);

	vec4 hinfo = world_to_hex_info(v_world_pos.xz);
	float w_swamp = 0.0;
	if (hinfo.w > 0.5) {
		w_swamp = texelFetch(hex_tint_lut, ivec2(int(hinfo.x), int(hinfo.y)), 0).a;
	}
	vec3 eff_shallow = mix(shallow_color, vec3(0.10, 0.32, 0.24), w_swamp * 0.88);
	vec3 eff_deep = mix(deep_color, vec3(0.04, 0.14, 0.12), w_swamp * 0.88);

	// Physical Beer-Lambert absorption + refracted shallow riverbed via screen_texture (keeps shader OPAQUE for SSR!)
	vec2 refract_uv = clamp(SCREEN_UV + ripple_nrm.xz * 0.008 * (1.0 - depth_factor), vec2(0.002), vec2(0.998));
	vec3 bed_col = texture(screen_texture, refract_uv).rgb;
	float opacity = clamp(mix(0.42, 0.96, depth_factor), 0.35, 0.98);
	vec3 water_tint = mix(eff_shallow, eff_deep, depth_factor);

	float dist_from_center = length(v_world_pos.xz);
	float outer_ocean = smoothstep(66.0, 145.0, dist_from_center);
	water_tint = mix(water_tint, horizon_ocean, outer_ocean * 0.85);
	opacity = max(opacity, outer_ocean * 0.98);

	vec3 body_col = mix(bed_col * mix(vec3(1.0), eff_shallow * 1.45, 0.55), water_tint, opacity);

	// Crisp Fresnel sky sheen complementing Forward+ SSR reflections
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	body_col = mix(body_col, vec3(0.56, 0.78, 0.92), fresnel * 0.34);

	// Drifting soft cloud shadows matching terrain
	vec2 cloud_uv = v_world_pos.xz * 0.024 + vec2(t * 0.012, t * 0.006);
	float cloud_mask = smoothstep(0.46, 0.72, cloud_fbm(cloud_uv));
	body_col *= mix(vec3(1.0), vec3(0.76, 0.83, 0.92), cloud_mask * cloud_shadow_strength);

	// Warm sun-glint specular sparkles across dual-layer wave crests
	vec3 world_view = normalize(CAMERA_POSITION_WORLD - v_world_pos);
	vec3 half_vec = normalize(normalize(sun_dir) + world_view);
	float spec_broad = pow(max(dot(ripple_nrm, half_vec), 0.0), 56.0);
	float sparkle_noise = value_noise(v_world_pos.xz * 3.8 + vec2(t * 0.9, -t * 0.7));
	float spec_glint = pow(max(dot(ripple_nrm, half_vec), 0.0), 160.0) * smoothstep(0.45, 0.85, sparkle_noise);
	float sun_vis = 1.0 - cloud_mask * 0.65;
	vec3 glint_col = vec3(1.0, 0.94, 0.78) * (spec_broad * 0.30 + spec_glint * 1.10) * sun_vis * (1.0 - w_swamp * 0.85);

	// Animated shoreline foam hugging coast and riverbanks
	float foam_noise = value_noise(v_world_pos.xz * 3.8 + vec2(t * 0.38, -t * 0.24));
	float wave_lap = sin(vertical_depth * 22.0 - t * 2.6) * 0.5 + 0.5;
	float foam_edge = 1.0 - smoothstep(0.01, foam_width, vertical_depth);
	float shore_foam = foam_edge * smoothstep(0.28, 0.72, foam_noise + foam_edge * 0.42 + wave_lap * 0.16);
	shore_foam *= (1.0 - w_swamp * 0.75) * (1.0 - outer_ocean);

	vec3 final_col = mix(body_col, foam_color, clamp(shore_foam * 0.82, 0.0, 0.84));
	vec3 em_col = glint_col;

	if (hex_grid_opacity > 0.001 && hinfo.w > 0.5) {
		float edge_dist = abs(hinfo.z);
		float aa = max(fwidth(hinfo.z) * 1.15, 0.018);
		float hmask = (1.0 - smoothstep(hex_line_width - aa, hex_line_width + aa, edge_dist)) * hex_grid_opacity * 0.76;
		final_col = mix(final_col, hex_line_color, hmask);
		em_col += hex_line_color * hmask * 0.20;
	}

	ALBEDO = final_col;
	EMISSION = em_col;
	ROUGHNESS = mix(water_roughness, 0.46, shore_foam);
	METALLIC = 0.04;
	SPECULAR = mix(0.72, 0.35, shore_foam);
}
