shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas 3 — Ansatz D: Serene Turquoise-to-Navy Miniature Continent Ocean & Crystal Ponds Shader
// Works across the vast 800m radial ocean disc AND seamlessly fills the carved inland
// Crystal Ponds (2,2), (4,3), Coastal Cove (0,4), and Palm Oasis (4,4)!

uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;

uniform vec3 shallow_tint : source_color = vec3(0.10, 0.64, 0.66);
uniform vec3 mid_ocean    : source_color = vec3(0.05, 0.34, 0.54);
uniform vec3 deep_navy    : source_color = vec3(0.03, 0.14, 0.32);
uniform vec3 foam_color   : source_color = vec3(0.95, 0.98, 1.00);
uniform float absorption_depth = 0.85;
uniform float foam_width = 0.18;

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

float wave_h(vec2 p, float t) {
	float h = value_noise(p * 1.15 + vec2(t * 0.26, -t * 0.18)) * 0.55;
	h += value_noise(p * 2.40 + vec2(-t * 0.22, t * 0.31)) * 0.45;
	h += 0.10 * sin(p.x * 2.6 + p.y * 1.9 - t * 1.8);
	return h;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += 0.009 * sin(v_world_pos.x * 1.4 + TIME * 1.6) * cos(v_world_pos.z * 1.5 - TIME * 1.3);
}

void fragment() {
	float t = TIME;
	float eps = 0.06;
	float h0 = wave_h(v_world_pos.xz, t);
	float hx = wave_h(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = wave_h(v_world_pos.xz + vec2(0.0, eps), t);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * 0.18 / eps, 1.0, (h0 - hz) * 0.18 / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = 0.45;

	float raw_depth = texture(depth_texture, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	float water_depth = max(0.0, -view_pos.z - (-VERTEX.z));

	// Radial distance from continent center drives outer turquoise -> serene deep navy!
	float radial = length(v_world_pos.xz);
	float open_sea_t = smoothstep(14.5, 26.0, radial);

	float depth_t = clamp(1.0 - exp(-water_depth / max(absorption_depth, 0.08)), 0.0, 1.0);
	vec2 refract_uv = clamp(SCREEN_UV + ripple_nrm.xz * 0.006 * clamp(water_depth * 1.4, 0.0, 1.0), vec2(0.002), vec2(0.998));
	vec3 bg_col = texture(screen_texture, refract_uv).rgb;

	vec3 water_col = mix(shallow_tint, mid_ocean, depth_t);
	water_col = mix(water_col, deep_navy, open_sea_t);

	// Crystal clarity in shallow ponds & shoreline (0..1.3m), 100% opaque deep ocean beyond 1.4m (zero underwater slab!)
	float opaque_depth = smoothstep(0.10, 1.40, water_depth);
	float clarity_mix = clamp(max(opaque_depth, open_sea_t), 0.0, 1.0);
	vec3 body_col = mix(bg_col * vec3(0.84, 0.99, 0.96), water_col, clarity_mix);

	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	float foam_n = value_noise(v_world_pos.xz * 4.5 + vec2(t * 0.25, -t * 0.35));
	float shore_foam = smoothstep(foam_width, 0.015, water_depth) * smoothstep(0.42, 0.78, foam_n + (1.0 - water_depth / foam_width) * 0.38) * (1.0 - open_sea_t);

	float edge_alpha = smoothstep(0.0, 0.04, water_depth);

	ALBEDO = mix(body_col, foam_color, shore_foam * 0.75);
	ROUGHNESS = mix(0.05, 0.38, shore_foam);
	METALLIC = 0.0;
	SPECULAR = mix(0.82, 0.98, fresnel);
	ALPHA = clamp(max(max(edge_alpha, shore_foam), open_sea_t), 0.0, 1.0);
}
