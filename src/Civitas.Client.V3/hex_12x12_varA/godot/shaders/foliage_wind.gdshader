shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Botanical Alpha-Cutout Foliage Shader with Normal Map, Subsurface Backlight & Traveling Wind Gusts
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap;
uniform vec3 foliage_tint : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 backlight_color : source_color = vec3(0.32, 0.46, 0.12);
uniform float alpha_scissor = 0.42;
uniform float wind_strength = 0.045;
uniform float wind_speed = 1.65;
uniform float roughness_val = 0.72;

varying float v_world_var;
varying vec3 v_inst_col;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_var = sin(wp.x * 0.55 + wp.z * 0.45) * 0.5 + 0.5;
	v_inst_col = COLOR.rgb;
	float gust = 0.70 + 0.45 * sin(TIME * 1.15 - wp.x * 0.20 - wp.z * 0.15);
	float sway = sin(TIME * wind_speed + wp.x * 0.65 + wp.z * 0.55 + VERTEX.y * 0.6) * wind_strength * gust;
	float h_w = clamp(VERTEX.y * 0.25, 0.0, 1.25);
	VERTEX.x += sway * h_w;
	VERTEX.z += sway * 0.65 * h_w;
}

void fragment() {
	vec4 tex = texture(albedo_tex, UV);
	if (tex.a < alpha_scissor) {
		discard;
	}
	vec3 tint_var = mix(vec3(0.84, 0.90, 0.80), vec3(1.18, 1.12, 0.94), v_world_var);
	ALBEDO = tex.rgb * foliage_tint * tint_var * v_inst_col;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	NORMAL_MAP_DEPTH = 0.95;
	ROUGHNESS = roughness_val;
	METALLIC = 0.0;
	BACKLIGHT = backlight_color;
}
