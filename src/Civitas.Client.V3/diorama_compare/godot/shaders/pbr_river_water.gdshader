shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Studio Animated River Water Shader: Dual-scrolling ripples, depth absorption, Fresnel & shoreline foam
uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;

uniform vec3 shallow_color : source_color = vec3(0.14, 0.58, 0.56);
uniform vec3 deep_color    : source_color = vec3(0.04, 0.20, 0.26);
uniform vec3 foam_color    : source_color = vec3(0.92, 0.96, 0.98);
uniform float absorption_depth = 0.72;
uniform float foam_width = 0.14;
uniform float water_roughness = 0.06;
uniform float wave_strength = 0.28;
uniform float flow_speed = 0.32;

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
	vec2 p1 = p * 1.45 + vec2(t * flow_speed, t * flow_speed * 0.35);
	vec2 p2 = p * 2.65 + vec2(-t * flow_speed * 0.7, t * flow_speed * 0.55);
	float h = value_noise(p1) * 0.62 + value_noise(p2) * 0.38;
	h += 0.18 * sin(p.x * 3.8 + t * 2.2 + p.y * 1.5);
	return h;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += 0.012 * sin(v_world_pos.x * 2.4 + TIME * 1.8) * cos(v_world_pos.z * 2.8 - TIME * 1.3);
}

void fragment() {
	float t = TIME;
	float eps = 0.06;
	float h0 = water_height(v_world_pos.xz, t);
	float hx = water_height(v_world_pos.xz + vec2(eps, 0.0), t);
	float hz = water_height(v_world_pos.xz + vec2(0.0, eps), t);

	vec3 ripple_nrm = normalize(vec3((h0 - hx) * wave_strength / eps, 1.0, (h0 - hz) * wave_strength / eps));
	NORMAL_MAP = vec3(ripple_nrm.x * 0.5 + 0.5, ripple_nrm.z * 0.5 + 0.5, ripple_nrm.y * 0.5 + 0.5);
	NORMAL_MAP_DEPTH = 0.65;

	// Reconstruct linear water depth from scene depth buffer
	float raw_depth = texture(depth_texture, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	float water_depth = max(0.0, -view_pos.z - (-VERTEX.z));

	float depth_factor = clamp(1.0 - exp(-water_depth / max(absorption_depth, 0.05)), 0.0, 1.0);

	// Subtle refracted riverbed color
	vec2 refract_uv = clamp(SCREEN_UV + ripple_nrm.xz * 0.008 * clamp(water_depth, 0.0, 1.0), vec2(0.002), vec2(0.998));
	vec3 bg_col = texture(screen_texture, refract_uv).rgb;

	vec3 water_tint = mix(shallow_color, deep_color, depth_factor);
	vec3 body_col = mix(bg_col * mix(vec3(1.0), shallow_color * 1.45, 0.45), water_tint, clamp(depth_factor * 0.85 + 0.12, 0.0, 0.94));

	// Fresnel glancing sky reflection
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);

	// Animated delicate shoreline foam
	float foam_noise = value_noise(v_world_pos.xz * 5.2 + vec2(t * 0.55, -t * 0.3));
	float shore_foam = smoothstep(foam_width, 0.015, water_depth) * smoothstep(0.32, 0.72, foam_noise + (1.0 - water_depth / max(foam_width, 0.01)) * 0.45);

	ALBEDO = mix(body_col, foam_color, clamp(shore_foam * 0.82, 0.0, 0.85));
	ROUGHNESS = mix(water_roughness, 0.48, shore_foam);
	METALLIC = 0.0;
	SPECULAR = mix(0.75, 0.95, fresnel);
}
