shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Triplanar Hand-Painted Style-B2 Granite Cliff Shader for MegaKit Rock_Medium Cliff Assemblies
uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

uniform float triplanar_scale = 0.16;
uniform vec3 snow_color : source_color = vec3(0.945, 0.965, 0.985);

varying vec3 v_world_pos;
varying vec3 v_world_normal;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 wn = normalize(v_world_normal);
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);

	vec3 cx = texture(cliff_albedo, v_world_pos.zy * triplanar_scale).rgb;
	vec3 cy = texture(cliff_albedo, v_world_pos.xz * triplanar_scale).rgb;
	vec3 cz = texture(cliff_albedo, v_world_pos.xy * triplanar_scale).rgb;
	vec3 col = cx * blend.x + cy * blend.y + cz * blend.z;

	vec3 nx = texture(cliff_normal, v_world_pos.zy * triplanar_scale).rgb;
	vec3 ny = texture(cliff_normal, v_world_pos.xz * triplanar_scale).rgb;
	vec3 nz = texture(cliff_normal, v_world_pos.xy * triplanar_scale).rgb;
	vec3 nrm = nx * blend.x + ny * blend.y + nz * blend.z;

	// Sunlit moss/grass cap on flat upper cliff ledges
	float moss_mask = smoothstep(0.68, 0.88, wn.y) * (1.0 - smoothstep(5.2, 6.8, v_world_pos.y));
	if (moss_mask > 0.01) {
		vec3 moss_col = texture(grass_albedo, v_world_pos.xz * 0.22).rgb;
		col = mix(col, moss_col, moss_mask * 0.78);
	}

	// Crisp alpine snow dusting on high-elevation cliff tops
	float snow_mask = smoothstep(5.6, 8.0, v_world_pos.y) * smoothstep(0.50, 0.82, wn.y);
	col = mix(col, snow_color, snow_mask * 0.88);
	nrm = mix(nrm, vec3(0.5, 0.5, 1.0), snow_mask * 0.75);

	ALBEDO = col;
	NORMAL_MAP = nrm;
	NORMAL_MAP_DEPTH = 0.85;
	ROUGHNESS = 0.84;
	METALLIC = 0.0;
	SPECULAR = 0.20;
}
