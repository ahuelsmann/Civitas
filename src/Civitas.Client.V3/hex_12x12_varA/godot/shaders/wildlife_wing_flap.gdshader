shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Stylized Wildlife Wing-Flap Shader (Butterflies, Dragonflies, Soaring Birds)
uniform vec3 base_color : source_color = vec3(1.0, 1.0, 1.0);
uniform bool use_instance_color = false;
uniform float flap_speed = 16.0;
uniform float flap_amplitude = 0.55;
uniform float wing_root_x = 0.014;
uniform float roughness_val = 0.55;
uniform float backlight_strength = 0.28;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float phase = origin.x * 2.1 + origin.z * 1.7 + origin.y * 0.9;
	float ax = abs(VERTEX.x);
	if (ax > wing_root_x) {
		float dist = ax - wing_root_x;
		float ang = sin(TIME * flap_speed + phase) * flap_amplitude;
		float s = sin(ang);
		float c = cos(ang);
		float sx = sign(VERTEX.x);
		float local_x = dist;
		float local_y = VERTEX.y;
		VERTEX.x = sx * (wing_root_x + local_x * c - local_y * s);
		VERTEX.y = local_x * s + local_y * c;
	}
}

void fragment() {
	vec3 col = use_instance_color ? (COLOR.rgb * base_color) : base_color;
	ALBEDO = col;
	ROUGHNESS = roughness_val;
	METALLIC = 0.0;
	BACKLIGHT = col * backlight_strength;
}
