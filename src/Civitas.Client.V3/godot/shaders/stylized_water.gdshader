shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 shallow_color : source_color = vec3(0.294, 0.706, 0.769); // #4bb4c4
uniform vec3 deep_color : source_color = vec3(0.141, 0.435, 0.549);    // #246f8c
uniform vec3 foam_color : source_color = vec3(0.93, 0.98, 0.99);
uniform float water_time = 2.4;
uniform float depth_fade = 1.60;
uniform float foam_width = 0.30;

uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;

varying vec3 world_pos;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise2(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float w = sin(world_pos.x * 0.9 + water_time * 1.4) * cos(world_pos.z * 0.85 - water_time * 1.1) * 0.016;
	VERTEX.y += w;
}

void fragment() {
	// Linear depth behind water surface (no full-screen screen_tex copy -> 2x faster on iGPU!)
	float raw_depth = texture(depth_tex, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	float linear_scene_depth = -view_pos.z;
	float linear_water_depth = -VERTEX.z;
	float water_thickness = max(linear_scene_depth - linear_water_depth, 0.0);

	float depth_t = 1.0 - exp(-water_thickness * depth_fade);
	vec3 water_col = mix(shallow_color, deep_color, clamp(depth_t, 0.0, 1.0));

	vec2 uv1 = world_pos.xz * 0.55 + vec2(water_time * 0.16, water_time * 0.11);
	vec2 uv2 = world_pos.xz * 0.95 - vec2(water_time * 0.12, -water_time * 0.14);
	float r1 = noise2(uv1);
	float r2 = noise2(uv2);
	float ripple = (r1 + r2) * 0.5;

	float foam_edge = 1.0 - smoothstep(0.03, foam_width + ripple * 0.14, water_thickness);
	float foam_shimmer = smoothstep(0.56, 0.72, ripple) * 0.20;

	vec3 final_col = mix(water_col, foam_color, clamp(foam_edge * 0.82 + foam_shimmer * (1.0 - depth_t), 0.0, 0.94));

	float nx = (noise2(uv1 + vec2(0.08, 0.0)) - r1) * 0.35;
	float nz = (noise2(uv2 + vec2(0.0, 0.08)) - r2) * 0.35;
	NORMAL = normalize(NORMAL + vec3(nx, 0.0, nz));

	ALBEDO = final_col;
	ALPHA = clamp(mix(0.68, 0.94, depth_t) + foam_edge * 0.28, 0.0, 0.97);
	METALLIC = 0.0;
	ROUGHNESS = mix(0.11, 0.17, foam_edge);
	SPECULAR = 0.58;
}
