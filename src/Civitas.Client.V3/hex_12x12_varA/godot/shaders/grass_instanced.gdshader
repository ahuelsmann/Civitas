shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// GPU-Instanced Curved Meadow Grass & Wildflower Shader (Variant A)
uniform vec3 root_tint : source_color = vec3(0.28, 0.44, 0.14);
uniform vec3 tip_tint  : source_color = vec3(0.76, 0.94, 0.44);
uniform vec3 backlight_color : source_color = vec3(0.32, 0.48, 0.14);
uniform float wind_strength = 0.055;
uniform float wind_speed = 2.0;
uniform bool is_flower_petal = false;

varying float v_height_t;
varying float v_var;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_height_t = clamp(VERTEX.y * 2.4, 0.0, 1.0);
	v_var = fract(sin(dot(floor(wp.xz * 1.8), vec2(12.9898, 78.233))) * 43758.5453);
	float sway = sin(TIME * wind_speed + wp.x * 0.9 + wp.z * 0.75) * wind_strength * (v_height_t * v_height_t);
	VERTEX.x += sway;
	VERTEX.z += sway * 0.55;
}

void fragment() {
	if (is_flower_petal) {
		ALBEDO = COLOR.rgb * mix(0.92, 1.12, v_var);
		ROUGHNESS = 0.55;
		BACKLIGHT = COLOR.rgb * 0.28;
	} else {
		vec3 grad = mix(root_tint, tip_tint, v_height_t);
		vec3 patch_var = mix(vec3(0.86, 0.90, 0.82), vec3(1.12, 1.08, 0.90), v_var);
		ALBEDO = COLOR.rgb * grad * patch_var;
		ROUGHNESS = 0.72;
		BACKLIGHT = backlight_color;
	}
	METALLIC = 0.0;
}
