shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Submerged & Shoreline River Pebble Shoal Shader
// Preserves real PolyHaven photogrammetry albedo/normal/roughness and applies
// physically plausible wet-edge darkening (28% darker, roughness = 0.16) within 15 cm of water.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_tex    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 rock_tint : source_color = vec3(0.84, 0.80, 0.74);
uniform float water_level = -0.22;
uniform float normal_depth = 1.15;

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 alb = texture(albedo_tex, UV).rgb * rock_tint;
	vec3 nrm = texture(normal_tex, UV).rgb;
	float rgh = clamp(texture(arm_tex, UV).g, 0.55, 0.94);
	float ao  = clamp(texture(arm_tex, UV).r, 0.45, 1.0);

	// Wet-edge darkening: 28% darker + glossy roughness = 0.16 within 15 cm of water_level
	float h_above = v_world_pos.y - water_level;
	float wet = 1.0 - smoothstep(-0.02, 0.15, h_above);

	alb *= mix(1.0, 0.72, wet);
	float final_rgh = mix(rgh, 0.16, wet * 0.92);

	ALBEDO = alb;
	NORMAL_MAP = nrm;
	NORMAL_MAP_DEPTH = normal_depth;
	ROUGHNESS = final_rgh;
	AO = ao;
	METALLIC = 0.0;
	SPECULAR = mix(0.32, 0.68, wet);
}
