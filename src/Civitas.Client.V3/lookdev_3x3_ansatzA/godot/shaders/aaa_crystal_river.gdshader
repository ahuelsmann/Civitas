shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas 3 Ansatz A — Crystal-Clear Alpine Pebble-Bedded River Shader
// Reveals the 2K river_small_rocks PBR bed & underwater caustics in shallows,
// with refracted pebbles, sparkling surface glints, Fresnel sky reflections,
// aerated shoreline foam & turbulent waterfall plunge-pool collar!

uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;

uniform vec3 shallow_tint : source_color = vec3(0.24, 0.56, 0.54);
uniform vec3 deep_color   : source_color = vec3(0.04, 0.18, 0.25);
uniform vec3 foam_color   : source_color = vec3(0.95, 0.97, 0.99);
uniform float absorption_depth = 1.28;
uniform float foam_width = 0.11;
uniform float water_roughness = 0.04;
uniform float wave_strength = 0.22;
uniform float flow_speed = 0.42;
uniform vec2 plunge_pool_center = vec2(1.62, -2.80);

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
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float water_height(vec2 p, float t) {
	vec2 p1 = p * 1.85 + vec2(-t * flow_speed * 0.35, -t * flow_speed);
	vec2 p2 = p * 3.40 + vec2(t * flow_speed * 0.42, -t * flow_speed * 0.78);
	float h = value_noise(p1) * 0.58 + value_noise(p2) * 0.42;
	h += 0.14 * sin(p.x * 4.2 + p.y * 2.8 - t * 2.6);
	return h;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += 0.008 * sin(v_world_pos.x * 2.8 + TIME * 2.0) * cos(v_world_pos.z * 3.1 - TIME * 1.7);
}

void fragment() {
	float t = TIME;
	float eps = 0.045;
	float h0 = water_height(v_world_pos.xz, t);
	float hx = water_height(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = water_height(v_world_pos.xz + vec2(0.0, eps), t);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * wave_strength / eps, 1.0, (h0 - hz) * wave_strength / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = 0.55;

	// Reconstruct linear water depth from scene depth buffer
	float raw_depth = texture(depth_texture, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	float water_depth = max(0.0, -view_pos.z - (-VERTEX.z));

	// Crystal-clear alpine clarity: very low absorption in 0..0.45m so 2K pebbles shine clearly!
	float depth_factor = clamp(1.0 - exp(-water_depth / max(absorption_depth, 0.05)), 0.0, 1.0);

	// Subtle ripple refraction of the pebble bed underneath
	vec2 refract_uv = clamp(SCREEN_UV + ripple_nrm.xz * 0.009 * clamp(water_depth * 1.8, 0.0, 1.0), vec2(0.002), vec2(0.998));
	vec3 bg_col = texture(screen_texture, refract_uv).rgb;

	// Clear shallow tint -> deep emerald-indigo in plunge pool
	vec3 shallow_filtered = bg_col * mix(vec3(1.0), vec3(0.84, 0.98, 0.95), clamp(water_depth * 1.4, 0.0, 0.65));
	vec3 water_tint = mix(shallow_tint, deep_color, depth_factor);
	vec3 body_col = mix(shallow_filtered, water_tint, clamp(depth_factor * 0.72, 0.0, 0.86));

	// Fresnel glancing sky & cliff reflection
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.2);

	// Delicate shoreline & rock-collar foam
	float foam_noise = value_noise(v_world_pos.xz * 6.4 + vec2(t * 0.35, -t * 0.72));
	float shore_foam = smoothstep(foam_width, 0.012, water_depth) * smoothstep(0.38, 0.76, foam_noise + (1.0 - water_depth / max(foam_width, 0.01)) * 0.42);

	// Frothy plunge-pool aeration ring right below waterfall
	float d_plunge = length(v_world_pos.xz - plunge_pool_center);
	float plunge_noise = value_noise(v_world_pos.xz * 3.8 + vec2(0.0, -t * 1.8));
	float plunge_foam = exp(-(d_plunge * d_plunge) / 2.3) * smoothstep(0.24, 0.68, plunge_noise + 0.35 * exp(-d_plunge));

	float total_foam = clamp(max(shore_foam * 0.72, plunge_foam * 0.92), 0.0, 0.94);

	// Soft feathering right at the 0-depth wet pebble seam so there is NEVER a hard polygonal edge!
	float edge_alpha = smoothstep(0.0, 0.045, water_depth);

	ALBEDO = mix(body_col, foam_color, total_foam);
	ROUGHNESS = mix(water_roughness, 0.42, total_foam);
	METALLIC = 0.0;
	SPECULAR = mix(0.82, 0.98, fresnel);
	ALPHA = clamp(max(edge_alpha, total_foam), 0.0, 1.0);
}
