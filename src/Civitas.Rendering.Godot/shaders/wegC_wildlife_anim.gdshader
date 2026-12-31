shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #119-Polish — Clean, Anatomically Grounded GPU Wildlife & Critter Animation
// Preserves 100% solid sculpted Quaternius CC0 & organic silhouettes (ZERO rubbery torso/head shearing!).

uniform int anim_mode = 0; // 0=Quadruped, 1=Winged/Dragonfly, 2=Snake, 3=Whale, 4=Spider/Scorpion, 5=Penguin, 6=Frog, 7=Crab
uniform float anim_amp : hint_range(0.0, 2.5) = 1.0;
uniform float roughness_val : hint_range(0.15, 1.0) = 0.62;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform float emission_strength : hint_range(0.0, 1.5) = 0.0;
uniform vec3 rim_color : source_color = vec3(1.0, 0.92, 0.76);
uniform float rim_strength : hint_range(0.0, 0.8) = 0.22;
uniform vec3 albedo_tint = vec3(1.0, 1.0, 1.0);

varying float v_local_y;

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float freq = max(INSTANCE_CUSTOM.y, 1.5);
	float inst_amp = clamp(INSTANCE_CUSTOM.z, 0.35, 1.2) * anim_amp;
	float activity = clamp(INSTANCE_CUSTOM.w, 0.0, 1.0);
	float idle = 1.0 - activity;

	float t = TIME * freq + phase;
	v_local_y = VERTEX.y;

	if (anim_mode == 0) {
		// Quadrupeds (Horses, Deer, Wolves, Foxes, Camels, Bears, Lions, Elephants):
		// 100% solid torso! Clear, lively, natural 4-leg diagonal stride while walking + calm breathing & grazing nod while paused.
		float leg_mask = smoothstep(0.45, 0.05, VERTEX.y);
		float diag_phase = (VERTEX.x * VERTEX.z >= 0.0) ? 1.0 : -1.0;
		float stride = sin(t * 1.15) * diag_phase * leg_mask * activity;
		VERTEX.z += stride * 0.175 * inst_amp;
		VERTEX.y += max(0.0, stride) * 0.072 * inst_amp;

		// Natural subtle walking gait bob & calm chest breathing (zero torso shearing!)
		float walk_bob = abs(sin(t * 1.15)) * 0.018 * activity * smoothstep(0.28, 0.55, VERTEX.y);
		VERTEX.y += walk_bob + sin(TIME * 1.8 + phase) * 0.006 * smoothstep(0.25, 0.60, VERTEX.y);

		// Gentle, realistic head-dip while grazing (strictly front muzzle only, facing +Z!)
		float head_mask = smoothstep(0.18, 0.48, VERTEX.z) * smoothstep(0.42, 0.72, VERTEX.y);
		float nibble = sin(TIME * 2.4 + phase * 1.7) * 0.014;
		VERTEX.y -= (0.048 + nibble) * head_mask * idle * inst_amp;
		VERTEX.x += sin(TIME * 1.1 + phase * 2.1) * 0.016 * head_mask * idle * inst_amp;
	} else if (anim_mode == 1) {
		// Butterflies / Dragonflies: crisp shimmering wingbeats
		float wing_boost = mix(1.25, 1.0, activity);
		float wt = TIME * freq * wing_boost + phase;
		float wing_mask = smoothstep(0.06, 0.28, abs(VERTEX.x));
		VERTEX.y += sin(wt) * wing_mask * 0.14 * inst_amp;
	} else if (anim_mode == 2) {
		// Snakes: calm lateral S-wave slither along Z
		VERTEX.x += sin(VERTEX.z * 5.8 - t * 0.75) * 0.042 * inst_amp * mix(0.15, 1.0, activity);
	} else if (anim_mode == 3) {
		// Whales: smooth, serene vertical tail-fluke undulation
		float tail_mask = smoothstep(0.05, 0.55, abs(VERTEX.z));
		VERTEX.y += sin(VERTEX.z * 2.2 + t * 0.65) * 0.075 * tail_mask * inst_amp;
	} else if (anim_mode == 4) {
		// Spiders & Scorpions: subtle alternating leg scuttle (zero body distortion!)
		float leg_mask = smoothstep(0.08, 0.32, abs(VERTEX.x)) * smoothstep(0.45, 0.05, VERTEX.y);
		float scuttle = sin(t + VERTEX.z * 6.0) * sign(VERTEX.x) * leg_mask * activity;
		VERTEX.z += scuttle * 0.036 * inst_amp;
		VERTEX.y += max(0.0, scuttle) * 0.022 * inst_amp;
	} else if (anim_mode == 5) {
		// Penguins: gentle waddle sway when walking
		VERTEX.x += sin(t * 0.82) * activity * clamp(VERTEX.y, 0.0, 1.0) * 0.040 * inst_amp;
	} else if (anim_mode == 6) {
		// Frogs: gentle breathing puff when sitting
		VERTEX.y += sin(TIME * 2.2 + phase) * 0.010 * idle * smoothstep(0.10, 0.50, VERTEX.y);
	} else if (anim_mode == 7) {
		// Coastal Crabs: subtle sideways leg scuttle
		float leg_mask = smoothstep(0.10, 0.35, abs(VERTEX.x)) * smoothstep(0.45, 0.05, VERTEX.y);
		float scuttle = sin(t + VERTEX.z * 6.0) * sign(VERTEX.x) * leg_mask * activity;
		VERTEX.x += scuttle * 0.032 * inst_amp;
		VERTEX.y += max(0.0, scuttle) * 0.018 * inst_amp;
	}
}

void fragment() {
	float ground_ao = mix(0.84, 1.04, smoothstep(0.0, 0.45, v_local_y));
	vec3 base_col = COLOR.rgb * albedo_tint * ground_ao;

	float ndotv = max(dot(normalize(NORMAL), normalize(VIEW)), 0.0);
	float rim = pow(1.0 - ndotv, 2.8) * rim_strength * smoothstep(0.08, 0.55, v_local_y);

	ALBEDO = base_col;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	SPECULAR = 0.22;
	EMISSION = base_col * emission_strength + rim_color * rim * 0.45;
}
