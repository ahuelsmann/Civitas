shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, diffuse_burley;

// Sunlit golden swaying wheat field shader for MultiMeshInstance3D
uniform vec3 base_color : source_color = vec3(0.64, 0.46, 0.12);
uniform vec3 tip_color  : source_color = vec3(0.98, 0.82, 0.28);
uniform float wind_speed = 1.65;
uniform float wind_amp = 0.055;

varying float v_h;
varying vec3 v_wp;

void vertex() {
	v_h = clamp(VERTEX.y / 0.44, 0.0, 1.0);
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float wave = sin(wp.x * 0.95 + wp.z * 0.65 + TIME * wind_speed)
		+ 0.45 * cos(wp.x * 1.9 - wp.z * 1.4 + TIME * wind_speed * 1.3);
	float bend = v_h * v_h;
	VERTEX.x += wave * wind_amp * bend;
	VERTEX.z += wave * wind_amp * 0.45 * bend;
	v_wp = wp;
}

void fragment() {
	float var_patch = 0.5 + 0.5 * sin(v_wp.x * 1.3 + v_wp.z * 1.1);
	vec3 col = mix(base_color, tip_color, smoothstep(0.18, 0.95, v_h));
	col *= mix(0.88, 1.12, var_patch);
	ALBEDO = col;
	ROUGHNESS = 0.62;
	SPECULAR = 0.24;
}
