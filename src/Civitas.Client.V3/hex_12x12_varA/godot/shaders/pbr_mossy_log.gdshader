shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Mossy Fallen Log Shader (PolyHaven `dead_tree_trunk_lod.glb`)
// Preserves scanned bark PBR textures and grows velvet forest moss across upward-facing surfaces.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_tex    : filter_linear_mipmap_anisotropic, repeat_enable;

uniform vec3 bark_tint : source_color = vec3(0.88, 0.82, 0.74);
uniform vec3 moss_color : source_color = vec3(0.22, 0.44, 0.14);
uniform float moss_strength = 0.82;
uniform float normal_depth = 1.25;

varying vec3 v_world_pos;
varying vec3 v_world_nrm;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
		f.y
	);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_nrm = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec3 bark = texture(albedo_tex, UV).rgb * bark_tint;
	vec3 nrm = texture(normal_tex, UV).rgb;
	vec3 arm = texture(arm_tex, UV).rgb;
	float ao = clamp(arm.r, 0.45, 1.0);
	float rgh = clamp(arm.g, 0.65, 0.96);

	float n1 = vnoise(v_world_pos.xz * 3.8 + vec2(v_world_pos.y * 2.1, 0.0));
	float n2 = vnoise(v_world_pos.xz * 11.5);
	float moss_n = n1 * 0.65 + n2 * 0.35;

	vec3 wn = normalize(v_world_nrm);
	float up_mask = smoothstep(0.32, 0.78, wn.y + (moss_n - 0.5) * 0.45);
	float moss_w = clamp(up_mask * moss_strength, 0.0, 0.92);

	vec3 moss_alb = moss_color * mix(0.74, 1.24, moss_n);
	vec3 final_col = mix(bark, moss_alb, moss_w);

	ALBEDO = final_col;
	NORMAL_MAP = nrm;
	NORMAL_MAP_DEPTH = mix(normal_depth, 0.65, moss_w);
	ROUGHNESS = mix(rgh, 0.92, moss_w);
	AO = ao;
	METALLIC = 0.0;
	SPECULAR = mix(0.28, 0.14, moss_w);
}
