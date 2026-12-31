shader_type spatial;
render_mode cull_disabled, specular_schlick_ggx;

// 100% GPU-animated Tropical & Marsh Mosquito Swarms (1 draw call, 0 CPU cost!)
// Buzzing figure-8 erratic swarm motion over tropicalJungle, mangroveDelta, mistySwamp & crystalPond!

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float spd = max(INSTANCE_CUSTOM.y, 2.5);
	float sc = max(INSTANCE_CUSTOM.z, 0.7);
	float radius = max(INSTANCE_CUSTOM.w, 0.55);

	float t = mod(TIME, 3600.0);
	// Rapid subtle wing-buzz vibration + erratic figure-8 hovering dart
	float buzz = sin(t * 28.0 + phase * 7.0) * 0.015;
	vec3 p = VERTEX * sc;
	p.x += sin(t * spd + phase) * radius + cos(t * (spd * 1.7) + phase * 2.3) * (radius * 0.45);
	p.y += sin(t * (spd * 2.1) + phase * 1.9) * 0.24 + buzz;
	p.z += cos(t * (spd * 1.15) + phase * 1.4) * radius;
	VERTEX = p;
}

void fragment() {
	ALBEDO = vec3(0.16, 0.14, 0.12);
	ROUGHNESS = 0.55;
	SPECULAR = 0.35;
}
