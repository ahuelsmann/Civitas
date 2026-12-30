shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas 3 Ansatz A — GPU-Instanced 3D Multi-Blade Grass & Meadow Clover Shader
uniform vec3 root_tint : source_color = vec3(0.34, 0.48, 0.22);
uniform vec3 tip_tint  : source_color = vec3(1.06, 1.12, 0.82);
uniform vec3 backlight_color : source_color = vec3(0.38, 0.52, 0.15);
uniform float wind_strength = 0.045;
uniform float wind_speed = 1.9;
uniform bool preserve_blossom_color = false;

varying float v_height_t;
varying float v_var;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_height_t = clamp(VERTEX.y * 2.5, 0.0, 1.0);
	v_var = fract(sin(dot(floor(wp.xz * 2.1), vec2(12.9898, 78.233))) * 43758.5453);
	float sway = sin(TIME * wind_speed + wp.x * 1.15 + wp.z * 0.85) * wind_strength * (v_height_t * v_height_t);
	VERTEX.x += sway;
	VERTEX.z += sway * 0.52;
}

void fragment() {
	// Detect blossom petals by bright yellow/white vertex color if preserve_blossom_color is true
	float is_petal = preserve_blossom_color ? step(0.75, COLOR.r) : 0.0;
	vec3 grad = mix(root_tint, tip_tint, v_height_t);
	vec3 patch_var = mix(vec3(0.84, 0.90, 0.80), vec3(1.14, 1.08, 0.88), v_var);
	// Root ambient grounding shadow for photorealistic 2m close-up depth
	float root_ao = mix(0.58, 1.04, smoothstep(0.0, 0.42, v_height_t));

	vec3 blade_col = COLOR.rgb * grad * patch_var * root_ao;
	vec3 petal_col = COLOR.rgb * mix(0.92, 1.08, v_var);

	ALBEDO = mix(blade_col, petal_col, is_petal);
	ROUGHNESS = mix(0.68, 0.48, is_petal);
	BACKLIGHT = mix(backlight_color * (0.4 + 0.6 * v_height_t), petal_col * 0.35, is_petal);
	METALLIC = 0.0;
	SPECULAR = 0.32;
}
