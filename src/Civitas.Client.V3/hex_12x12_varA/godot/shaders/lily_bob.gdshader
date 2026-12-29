shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Gentle Bobbing Pond Lily Pad & Blossom Shader
uniform vec3 base_color : source_color = vec3(0.14, 0.44, 0.17);
uniform float roughness_val = 0.32;
uniform float bob_amp = 0.018;
uniform float bob_speed = 1.9;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float phase = origin.x * 1.7 + origin.z * 1.3;
	float bob = sin(TIME * bob_speed + phase) * bob_amp;
	float tilt = cos(TIME * bob_speed * 0.85 + phase) * 0.045;
	VERTEX.y += bob + VERTEX.x * tilt;
}

void fragment() {
	ALBEDO = base_color;
	ROUGHNESS = roughness_val;
	METALLIC = 0.0;
	BACKLIGHT = base_color * 0.22;
}
