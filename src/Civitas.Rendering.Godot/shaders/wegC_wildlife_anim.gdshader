shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #119-Polish — Articulated GPU Vertex-Shader Wildlife & Critter Animation
// Reads baked UV2 articulation weights from Blender 5.3.1 .glb meshes:
//   UV2.x = limb group phase (-1.0 FL/BR or Left Wing, +1.0 FR/BL or Right Wing, 0.0 Torso, 0.5 Head/Neck/Tail)
//   UV2.y = articulation weight (0.0 at hip/shoulder/root joint -> 1.0 at hoof/paw/wingtip/tailtip)
// Reads per-instance timing & behavior state from MultiMesh INSTANCE_CUSTOM:
//   INSTANCE_CUSTOM.x = phase offset (rad)
//   INSTANCE_CUSTOM.y = gait/flap frequency (rad/s)
//   INSTANCE_CUSTOM.z = per-instance motion amplitude
//   INSTANCE_CUSTOM.w = activity weight (0.0 = paused/grazing/listening/hovering, 1.0 = walking/hopping/darting)

uniform int anim_mode = 0; // 0=Quadruped, 1=Winged/Dragonfly, 2=Snake, 3=Whale, 4=Spider/Scorpion, 5=Penguin, 6=Frog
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
	float inst_amp = max(INSTANCE_CUSTOM.z, 0.35) * anim_amp;
	float activity = clamp(INSTANCE_CUSTOM.w, 0.0, 1.0);
	float idle = 1.0 - activity;

	float t = TIME * freq + phase;
	float limb_group = UV2.x;
	float weight = clamp(UV2.y, 0.0, 1.0);
	v_local_y = VERTEX.y;

	if (anim_mode == 0) {
		// Quadrupeds (Horses, Deer, Camels, Elephants, Lions, Bears, Wolves, Foxes):
		// Smoothly alternate between calm walking stride (activity ~1) and grazing / looking around (activity ~0)!
		if (abs(limb_group) > 0.75) {
			float swing = sin(t) * limb_group * weight * activity;
			VERTEX.z += swing * 0.24 * inst_amp;
			VERTEX.y += max(0.0, swing) * 0.075 * inst_amp;
			VERTEX.y += sin(t * 2.0) * 0.015 * weight * inst_amp * activity;
		} else if (abs(limb_group - 0.5) < 0.25) {
			if (VERTEX.z > 0.0) {
				// Walking rhythmic head nod
				VERTEX.y += sin(t * 2.0 - 0.6) * 0.026 * weight * inst_amp * activity;
				VERTEX.z += cos(t * 2.0 - 0.6) * 0.016 * weight * inst_amp * activity;
				// Grazing / curious look-around when paused (idle ~ 1.0)
				float graze_nibble = sin(TIME * 3.4 + phase * 1.7) * 0.028;
				float look_yaw = sin(TIME * 1.35 + phase * 2.3) * 0.055;
				VERTEX.y -= (0.22 + graze_nibble) * weight * idle * inst_amp;
				VERTEX.z += 0.095 * weight * idle * inst_amp;
				VERTEX.x += look_yaw * weight * idle * inst_amp;
			} else {
				// Lively tail sway (calmer swish even while grazing!)
				float tail_t = TIME * (2.6 + 2.2 * activity) + phase;
				VERTEX.x += sin(tail_t * 1.25 + 0.8) * (0.09 + 0.07 * activity) * weight * inst_amp;
				VERTEX.y += cos(tail_t * 2.0) * 0.024 * weight * inst_amp;
			}
		} else {
			// Subtle torso breathing (gentle rib rise while grazing, stride heave while walking)
			VERTEX.y += sin(t * 2.0) * 0.012 * inst_amp * activity + sin(TIME * 2.2 + phase) * 0.010 * idle;
		}
	} else if (anim_mode == 1) {
		// Birds / Dragonflies: rapid shimmering wingbeats even while hovering (activity=0), stronger banking while darting!
		float wing_boost = mix(1.35, 1.0, activity);
		float wt = TIME * freq * wing_boost + phase;
		if (abs(limb_group) > 0.75) {
			float flap = sin(wt) * weight;
			VERTEX.y += flap * 0.30 * inst_amp;
			VERTEX.x -= sign(limb_group) * abs(flap) * 0.068 * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			if (VERTEX.z > 0.0) {
				VERTEX.y += sin(TIME * 3.0 + phase) * 0.024 * weight * inst_amp;
				VERTEX.x += sin(TIME * 2.1 + phase) * 0.026 * weight * idle * inst_amp;
			} else {
				VERTEX.y += sin(wt * 0.45 - 0.5) * 0.042 * weight * inst_amp;
			}
		}
	} else if (anim_mode == 2) {
		// Snakes: continuous lateral S-wave slither along Z (scales down smoothly when coiled/listening)
		float slither = sin(VERTEX.z * 7.2 - t) * (0.032 + 0.11 * weight) * inst_amp * mix(0.28, 1.0, activity);
		VERTEX.x += slither;
		if (abs(limb_group - 0.5) < 0.25) {
			VERTEX.y += (sin(TIME * 2.6 + phase) * 0.022 + 0.045 * idle) * inst_amp;
			VERTEX.x += sin(TIME * 1.9 + phase) * 0.030 * idle * inst_amp;
		}
	} else if (anim_mode == 3) {
		// Whales: smooth vertical tail-fluke swimming wave + graceful pectoral fin sweep
		if (abs(limb_group) > 0.75) {
			VERTEX.y += sin(t * 0.85) * 0.10 * weight * inst_amp;
			VERTEX.z += cos(t * 0.85) * 0.04 * weight * inst_amp;
		} else {
			float fluke_wave = sin(VERTEX.z * 2.4 + t) * 0.22 * weight * inst_amp;
			VERTEX.y += fluke_wave;
		}
	} else if (anim_mode == 4) {
		// Spiders & Scorpions: alternating 8-leg scuttle when active + cute alert pincer/pedipalp bob when paused!
		if (abs(limb_group) > 0.75) {
			float scuttle = sin(t + VERTEX.z * 5.5) * limb_group * weight * activity;
			VERTEX.z += scuttle * 0.12 * inst_amp;
			VERTEX.y += max(0.0, scuttle) * 0.095 * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			VERTEX.y += sin(TIME * 3.8 + phase) * (0.045 + 0.025 * idle) * weight * inst_amp;
			VERTEX.z += cos(TIME * 3.8 + phase) * 0.032 * weight * inst_amp;
		} else {
			VERTEX.y += sin(TIME * 3.0 + phase) * 0.012 * idle;
		}
	} else if (anim_mode == 5) {
		// Penguins: cute waddle sway + happy flipper flap + webbed-foot step (or cheerful idle flipper wave)
		float waddle = sin(t) * activity;
		VERTEX.x += waddle * clamp(VERTEX.y, 0.0, 1.0) * 0.11 * inst_amp;
		if (abs(limb_group) > 0.75) {
			if (VERTEX.y > 0.14) {
				VERTEX.y += sin(TIME * 5.0 + phase) * (0.055 + 0.025 * idle) * weight * inst_amp;
				VERTEX.x += limb_group * (abs(waddle) * 0.055 + 0.04 * idle * abs(sin(TIME * 4.0 + phase))) * weight * inst_amp;
			} else {
				VERTEX.z += waddle * limb_group * 0.065 * weight * inst_amp;
				VERTEX.y += max(0.0, waddle * limb_group) * 0.035 * weight * inst_amp;
			}
		} else if (abs(limb_group - 0.5) < 0.25) {
			VERTEX.x += sin(TIME * 2.4 + phase) * (0.025 + 0.035 * idle) * weight * inst_amp;
		}
	} else if (anim_mode == 6) {
		// Frogs: energetic hind-leg kick during hop arcs (activity=1) vs plump breathing pulse while resting (activity=0)
		float kick = max(0.0, sin(t)) * weight * activity;
		if (abs(limb_group) > 0.75) {
			VERTEX.z -= kick * 0.22 * inst_amp;
			VERTEX.y -= kick * 0.075 * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			VERTEX.z += kick * 0.05 * inst_amp;
			VERTEX.y += sin(TIME * 3.8 + phase) * 0.018 * idle * inst_amp;
		} else {
			// Cute frog vocal-sac / belly breathing pulse when sitting still
			float breath = sin(TIME * 4.2 + phase) * 0.018 * idle;
			VERTEX.y += breath;
			VERTEX.x *= (1.0 + breath * 1.8);
		}
	} else if (anim_mode == 7) {
		// Articulated Coastal Crabs: lively sideways leg scuttling (activity=1) alternating with
		// cheerful raised pincer waving while paused on wet sandy shores (idle=1)!
		if (abs(limb_group) > 0.75) {
			float scuttle = sin(t + VERTEX.z * 8.0) * limb_group * weight * activity;
			VERTEX.x += scuttle * 0.095 * inst_amp;
			VERTEX.y += max(0.0, scuttle) * 0.075 * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			float wave = sin(TIME * 5.6 + phase * 1.3 + sign(VERTEX.x) * 1.1);
			VERTEX.y += (0.045 * idle + abs(wave) * 0.068 * mix(0.35, 1.0, idle)) * weight * inst_amp;
			VERTEX.z += wave * 0.032 * weight * inst_amp;
		} else {
			VERTEX.y += sin(t * 2.0) * 0.012 * inst_amp * activity;
		}
	}
}

void fragment() {
	// Grounded painterly contact shading + warm sunlit rim + optional Exoplanet alien fauna tint!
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
