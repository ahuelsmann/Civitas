shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Dark-teal misty marsh water strictly inside hex (2,3) Swamp Marsh
uniform vec3 marsh_deep : source_color = vec3(0.04, 0.14, 0.13);
uniform vec3 marsh_moss : source_color = vec3(0.11, 0.23, 0.15);

varying vec3 v_world_pos;

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = v_world_pos.xz;
	float swirl = 0.5 + 0.5 * sin(p.x * 2.8 + sin(p.y * 2.4 + TIME * 0.4)) * cos(p.y * 2.2 - TIME * 0.3);
	vec3 col = mix(marsh_deep, marsh_moss, smoothstep(0.45, 0.85, swirl) * 0.65);

	// Radial soft mask from disc UV center
	float r = length(UV - vec2(0.5)) * 2.0;
	float alpha = (1.0 - smoothstep(0.68, 0.98, r)) * 0.90;

	ALBEDO = col;
	ROUGHNESS = 0.18;
	SPECULAR = 0.72;
	ALPHA = alpha;
}
