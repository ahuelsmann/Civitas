shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

// Original Civitas 1 Fireflies — rich jewel-like bioluminescent colors (warm gold, lime-chartreuse, amber-peach, soft emerald)
// Calibrated for AGX tonemapping so colors stay vivid and saturated instead of blowing out to white!
uniform float glow_boost = 1.95;

varying float v_blink;
varying float v_hue_pick;

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float spd = max(INSTANCE_CUSTOM.y, 0.35);
	float sc = max(INSTANCE_CUSTOM.z, 0.6);
	float drift_r = max(INSTANCE_CUSTOM.w, 0.85);

	float t = mod(TIME, 3600.0);
	float blink = 0.25 + 0.75 * pow(0.5 + 0.5 * sin(t * (2.0 + spd) + phase * 3.1), 2.1);
	v_blink = blink;
	v_hue_pick = fract(phase * 1.6180339);

	vec3 p = VERTEX * (sc * (0.55 + 0.55 * blink));
	p.x += sin(t * spd + phase) * drift_r + cos(t * spd * 0.45 + phase) * (drift_r * 0.42);
	p.y += sin(t * (spd * 1.35) + phase * 1.9) * 0.44;
	p.z += cos(t * (spd * 0.82) + phase * 1.3) * drift_r;
	VERTEX = p;
}

void fragment() {
	// Rich, deeply saturated firefly palette (avoiding AGX white-clipping!)
	vec3 c_gold   = vec3(1.00, 0.66, 0.02); // warm honey-gold
	vec3 c_lime   = vec3(0.68, 0.98, 0.08); // real firefly chartreuse-lime
	vec3 c_amber  = vec3(1.00, 0.42, 0.06); // sunset peach-amber
	vec3 c_mint   = vec3(0.18, 0.92, 0.56); // subtle fairy-emerald

	vec3 col = c_gold;
	if (v_hue_pick < 0.38) {
		col = mix(c_gold, c_lime, v_hue_pick / 0.38);
	} else if (v_hue_pick < 0.76) {
		col = mix(c_lime, c_amber, (v_hue_pick - 0.38) / 0.38);
	} else {
		col = mix(c_amber, c_mint, (v_hue_pick - 0.76) / 0.24);
	}

	ALBEDO = col * glow_boost * (0.45 + 0.70 * v_blink);
}
