shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled;

// Ghibli / Breath of the Wild Stylized Painterly Crystal-Turquoise Water Shader — Pass 2
// Crisp white animated shoreline & rock-contact foam ribbons + vibrant turquoise-cerulean depth!
uniform sampler2D foam_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;

uniform vec3 shallow_col : source_color = vec3(0.18, 0.84, 0.82);
uniform vec3 deep_col    : source_color = vec3(0.05, 0.38, 0.66);
uniform vec3 foam_col    : source_color = vec3(0.99, 0.99, 1.00);
uniform vec3 sparkle_col : source_color = vec3(1.00, 0.98, 0.82);

uniform float flow_speed = 0.38;
uniform float foam_edge_depth = 0.82;

varying vec3 v_world_pos;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += sin(wp.x * 1.4 + TIME * 1.8) * 0.016 + cos(wp.z * 1.7 - TIME * 1.4) * 0.012;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float raw_depth = texture(depth_tex, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	float linear_depth = -view_pos.z;
	float surface_depth = -VERTEX.z;
	float water_depth = max(0.0, linear_depth - surface_depth);

	vec2 uv1 = v_world_pos.xz * 0.28 + vec2(-TIME * flow_speed * 0.55, -TIME * flow_speed * 0.48);
	vec2 uv2 = v_world_pos.xz * 0.48 + vec2(-TIME * flow_speed * 0.30, TIME * flow_speed * 0.22);
	float f1 = texture(foam_tex, uv1).r;
	float f2 = texture(foam_tex, uv2).r;
	float foam_pattern = (f1 * 0.6 + f2 * 0.4);

	float depth_t = clamp(water_depth / 1.55, 0.0, 1.0);
	vec3 water_col = mix(shallow_col, deep_col, smoothstep(0.0, 1.0, depth_t));

	// Sunlit turquoise caustics
	float caustics = smoothstep(0.42, 0.76, f1 * f2 * 2.2) * (1.0 - depth_t * 0.65);
	water_col += vec3(0.16, 0.36, 0.32) * caustics;

	// Crisp Ghibli white shoreline & stepping-stone foam ribbon!
	float edge_factor = 1.0 - clamp(water_depth / foam_edge_depth, 0.0, 1.0);
	float foam_ring = smoothstep(0.28, 0.48, edge_factor + (foam_pattern - 0.35) * 0.55);
	float ripple_line = smoothstep(0.80, 0.92, sin(water_depth * 15.0 - TIME * 2.8) * 0.5 + 0.5) * smoothstep(0.08, 0.65, edge_factor) * 0.85;
	float stream_foam = smoothstep(0.64, 0.84, f1 * 0.75 + f2 * 0.50) * 0.55;
	float total_foam = clamp(max(foam_ring, max(ripple_line, stream_foam)), 0.0, 1.0);

	vec3 bg = texture(screen_tex, SCREEN_UV + vec2(f1 - 0.5, f2 - 0.5) * 0.008).rgb;
	float opacity = mix(0.72, 0.96, smoothstep(0.0, 0.75, depth_t));
	vec3 final_col = mix(bg, water_col, opacity);
	final_col = mix(final_col, foam_col, total_foam);

	float sparkle = smoothstep(0.80, 0.95, sin(v_world_pos.x * 5.2 + TIME * 2.5) * cos(v_world_pos.z * 4.8 - TIME * 1.9) * f2);
	final_col += sparkle_col * sparkle * 0.75;

	ALBEDO = final_col;
	EMISSION = foam_col * total_foam * 0.14 + sparkle_col * sparkle * 0.25;
	ROUGHNESS = mix(0.12, 0.58, total_foam);
	SPECULAR = mix(0.72, 0.15, total_foam);
}
