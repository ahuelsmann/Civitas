shader_type spatial;
render_mode cull_disabled, specular_schlick_ggx;

// Original Civitas 1 Soaring Bird Flocks (ported from WildlifeShaderFactory.cs)
// 100% GPU vertex-animated wing-flap bursts + thermal glides + circular soaring orbits (1 draw call, 0 CPU cost!)

varying vec4 v_color;

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float flap_speed = max(INSTANCE_CUSTOM.y, 2.2);
	float glide_amp = INSTANCE_CUSTOM.z;
	float orbit_radius = max(INSTANCE_CUSTOM.w, 1.8);

	// Wing-flap beats outside the fuselage core (|VERTEX.x| > 0.10 in scaled bird space)
	float wing_span = smoothstep(0.08, 0.72, abs(VERTEX.x));
	float t = mod(TIME, 3600.0);

	// Smooth cyclic soaring glide: alternates wing-flapping bursts with stretched thermal glides
	float burst = smoothstep(-0.25, 0.35, sin(t * 0.55 + phase * 1.7));
	float flap = sin(t * flap_speed + phase) * 0.42 * mix(0.22, 1.0, burst);

	vec3 p = VERTEX;
	p.y += flap * wing_span;
	p.z += sin(t * flap_speed + phase) * 0.06 * wing_span;

	// Banking sway into the turn
	float bank = sin(t * 0.75 + phase * 2.1) * 0.16;
	p.y += p.x * bank;

	// Rotate bird to face tangent of its circular thermal orbit
	float orbit_speed = 0.24 + 0.06 * sin(phase);
	float ang = t * orbit_speed + phase;
	float c = cos(-ang);
	float s = sin(-ang);
	vec3 rot_p = vec3(p.x * c - p.z * s, p.y, p.x * s + p.z * c);

	// Apply smooth circular soaring orbit + gentle vertical thermal bob
	rot_p.x += cos(ang) * orbit_radius;
	rot_p.z += sin(ang) * orbit_radius;
	rot_p.y += sin(t * 1.15 + phase) * glide_amp;

	VERTEX = rot_p;
	v_color = COLOR;
}

void fragment() {
	vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
	ALBEDO = base_lin;
	ROUGHNESS = 0.80;
	SPECULAR = 0.14;
}
