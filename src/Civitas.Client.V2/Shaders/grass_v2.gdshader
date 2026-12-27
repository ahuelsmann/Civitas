shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.06, 0.10, 0.05);
uniform vec3 tip_color : source_color = vec3(0.20, 0.29, 0.14);
uniform float wind_strength = 0.08;
uniform float wind_speed = 1.55;

varying float v_height;
varying float v_tint;

void vertex() {
	v_height = clamp(UV.y, 0.0, 1.0);
	vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_tint = fract(sin(dot(world_pos.xz, vec2(12.9898, 78.233))) * 43758.5453);

	float gust = sin(TIME * wind_speed + world_pos.x * 0.55 + world_pos.z * 0.42);
	float sway = gust * wind_strength * (v_height * v_height);
	VERTEX.x += sway;
	VERTEX.z += sway * 0.45;
}

void fragment() {
	vec3 dry_tip = vec3(0.28, 0.27, 0.16);
	vec3 chosen_tip = mix(tip_color, dry_tip, v_tint * 0.44);
	float h_curve = sqrt(max(v_height, 0.0001));
	vec3 col = mix(base_color, chosen_tip, h_curve);
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	ALBEDO = col;
	BACKLIGHT = col * 0.55;
	ROUGHNESS = 0.92;
	METALLIC = 0.0;
	SPECULAR = 0.06;
	AO = mix(0.42, 1.0, v_height);
}
