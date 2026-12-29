shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Botanical Alpha-Cutout Foliage Shader with Normal Map, Subsurface Backlight & Organic Wind Sway
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap;
uniform vec3 foliage_tint : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 backlight_color : source_color = vec3(0.32, 0.46, 0.12);
uniform float alpha_scissor = 0.42;
uniform float wind_strength = 0.042;
uniform float wind_speed = 1.5;
uniform float roughness_val = 0.72;

varying float v_world_var;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_var = sin(wp.x * 0.55 + wp.z * 0.45) * 0.5 + 0.5;
	float sway = sin(TIME * wind_speed + wp.x * 0.65 + wp.z * 0.55 + VERTEX.y * 0.6) * wind_strength;
	VERTEX.x += sway * clamp(VERTEX.y * 0.25, 0.0, 1.2);
	VERTEX.z += sway * 0.65 * clamp(VERTEX.y * 0.25, 0.0, 1.2);
}

void fragment() {
	vec4 tex = texture(albedo_tex, UV);
	if (tex.a < alpha_scissor) {
		discard;
	}
	vec3 tint_var = mix(vec3(0.88, 0.92, 0.85), vec3(1.10, 1.08, 0.96), v_world_var);
	ALBEDO = tex.rgb * foliage_tint * tint_var;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	NORMAL_MAP_DEPTH = 0.85;
	ROUGHNESS = roughness_val;
	METALLIC = 0.0;
	BACKLIGHT = backlight_color;
}
