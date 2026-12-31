shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

// Original Civitas 1 Warm Glowing Fireflies (100% GPU-animated MultiMesh, 1 draw call, 0 CPU cost!)
uniform float glow_boost = 4.6;

varying float v_blink;

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float spd = max(INSTANCE_CUSTOM.y, 0.35);
	float sc = max(INSTANCE_CUSTOM.z, 0.6);
	float drift_r = max(INSTANCE_CUSTOM.w, 0.85);

	float t = mod(TIME, 3600.0);
	float blink = 0.42 + 0.78 * pow(0.5 + 0.5 * sin(t * (2.2 + spd) + phase * 3.1), 1.7);
	v_blink = blink;

	vec3 p = VERTEX * (sc * (0.65 + 0.55 * blink));
	p.x += sin(t * spd + phase) * drift_r + cos(t * spd * 0.45 + phase) * (drift_r * 0.42);
	p.y += sin(t * (spd * 1.35) + phase * 1.9) * 0.48;
	p.z += cos(t * (spd * 0.82) + phase * 1.3) * drift_r;
	VERTEX = p;
}

void fragment() {
	vec3 warm_core = vec3(1.00, 0.92, 0.44);
	vec3 warm_amber = vec3(1.00, 0.76, 0.18);
	vec3 col = mix(warm_amber, warm_core, clamp(v_blink, 0.0, 1.0));
	ALBEDO = col * glow_boost * (0.65 + 0.55 * v_blink);
}
