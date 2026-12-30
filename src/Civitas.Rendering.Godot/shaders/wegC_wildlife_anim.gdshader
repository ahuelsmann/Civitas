shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Civitas #119-Polish — Articulated GPU Vertex-Shader Wildlife & Critter Animation
// Reads baked UV2 articulation weights from Blender 5.3.1 .glb meshes:
//   UV2.x = limb group phase (-1.0 FL/BR or Left Wing, +1.0 FR/BL or Right Wing, 0.0 Torso, 0.5 Head/Neck/Tail)
//   UV2.y = articulation weight (0.0 at hip/shoulder/root joint -> 1.0 at hoof/paw/wingtip/tailtip)
// Reads per-instance timing from MultiMesh INSTANCE_CUSTOM:
//   INSTANCE_CUSTOM.x = phase offset (rad)
//   INSTANCE_CUSTOM.y = gait/flap frequency (rad/s)
//   INSTANCE_CUSTOM.z = per-instance motion amplitude
//   INSTANCE_CUSTOM.w = sub-mode (0.0 = default / penguin, 1.0 = frog hop kick)

uniform int anim_mode = 0; // 0=Quadruped, 1=Winged, 2=Snake, 3=Whale, 4=Spider/Scorpion, 5=Penguin/Frog
uniform float anim_amp : hint_range(0.0, 2.5) = 1.0;
uniform float roughness_val : hint_range(0.15, 1.0) = 0.62;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform float emission_strength : hint_range(0.0, 1.5) = 0.0;
uniform vec3 rim_color : source_color = vec3(1.0, 0.92, 0.76);
uniform float rim_strength : hint_range(0.0, 0.8) = 0.22;

varying float v_local_y;

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float freq = max(INSTANCE_CUSTOM.y, 1.5);
	float inst_amp = max(INSTANCE_CUSTOM.z, 0.35) * anim_amp;
	float sub_mode = INSTANCE_CUSTOM.w;

	float t = TIME * freq + phase;
	float limb_group = UV2.x;
	float weight = clamp(UV2.y, 0.0, 1.0);
	v_local_y = VERTEX.y;

	if (anim_mode == 0) {
		// Quadrupeds: diagonal opposite legs swing smoothly from hip/shoulder pivot, plus neck nod & tail sway
		if (abs(limb_group) > 0.75) {
			float swing = sin(t) * limb_group * weight;
			VERTEX.z += swing * 0.24 * inst_amp;
			VERTEX.y += max(0.0, swing) * 0.075 * inst_amp;
			// Slight knee tuck during forward swing
			VERTEX.y += sin(t * 2.0) * 0.015 * weight * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			if (VERTEX.z > 0.0) {
				// Gentle rhythmic head/neck nod
				VERTEX.y += sin(t * 2.0 - 0.6) * 0.026 * weight * inst_amp;
				VERTEX.z += cos(t * 2.0 - 0.6) * 0.016 * weight * inst_amp;
			} else {
				// Lively tail sway
				VERTEX.x += sin(t * 1.25 + 0.8) * 0.14 * weight * inst_amp;
				VERTEX.y += cos(t * 2.0) * 0.028 * weight * inst_amp;
			}
		} else {
			// Subtle torso breathing / stride heave
			VERTEX.y += sin(t * 2.0) * 0.012 * inst_amp;
		}
	} else if (anim_mode == 1) {
		// Birds / Dragonflies: crisp wing flapping around spine + subtle neck/tail balance
		if (abs(limb_group) > 0.75) {
			float flap = sin(t) * weight;
			VERTEX.y += flap * 0.28 * inst_amp;
			VERTEX.x -= sign(limb_group) * abs(flap) * 0.065 * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			if (VERTEX.z > 0.0) {
				VERTEX.y += sin(t * 0.5) * 0.028 * weight * inst_amp;
				VERTEX.z += cos(t * 0.5) * 0.022 * weight * inst_amp;
			} else {
				VERTEX.y += sin(t - 0.5) * 0.04 * weight * inst_amp;
			}
		}
	} else if (anim_mode == 2) {
		// Snakes: continuous lateral S-wave slither along Z
		float slither = sin(VERTEX.z * 7.2 - t) * (0.035 + 0.11 * weight) * inst_amp;
		VERTEX.x += slither;
		if (abs(limb_group - 0.5) < 0.25) {
			VERTEX.y += sin(t * 0.8) * 0.018 * inst_amp;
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
		// Spiders & Scorpions: alternating 8-leg scuttle wave + pincer/stinger-tail bob
		if (abs(limb_group) > 0.75) {
			float scuttle = sin(t + VERTEX.z * 5.5) * limb_group * weight;
			VERTEX.z += scuttle * 0.12 * inst_amp;
			VERTEX.y += max(0.0, scuttle) * 0.095 * inst_amp;
		} else if (abs(limb_group - 0.5) < 0.25) {
			VERTEX.y += sin(t * 0.55) * 0.048 * weight * inst_amp;
			VERTEX.z += cos(t * 0.55) * 0.036 * weight * inst_amp;
		}
	} else if (anim_mode == 5) {
		if (sub_mode < 0.5) {
			// Penguins: cute waddle sway + happy flipper flap + webbed-foot step
			float waddle = sin(t);
			VERTEX.x += waddle * clamp(VERTEX.y, 0.0, 1.0) * 0.11 * inst_amp;
			if (abs(limb_group) > 0.75) {
				if (VERTEX.y > 0.14) {
					// Flippers
					VERTEX.y += sin(t * 2.0) * 0.055 * weight * inst_amp;
					VERTEX.x += limb_group * abs(waddle) * 0.055 * weight * inst_amp;
				} else {
					// Webbed feet alternating step
					VERTEX.z += waddle * limb_group * 0.065 * weight * inst_amp;
					VERTEX.y += max(0.0, waddle * limb_group) * 0.035 * weight * inst_amp;
				}
			} else if (abs(limb_group - 0.5) < 0.25) {
				VERTEX.x += cos(t) * 0.025 * weight * inst_amp;
			}
		} else {
			// Frogs: energetic hind-leg kick during hop arcs
			float kick = max(0.0, sin(t)) * weight;
			if (abs(limb_group) > 0.75) {
				VERTEX.z -= kick * 0.20 * inst_amp;
				VERTEX.y -= kick * 0.07 * inst_amp;
			} else if (abs(limb_group - 0.5) < 0.25) {
				VERTEX.z += kick * 0.05 * inst_amp;
			}
		}
	}
}

void fragment() {
	// Grounded painterly contact shading + warm sunlit rim (zero harsh plastic specular!)
	float ground_ao = mix(0.84, 1.04, smoothstep(0.0, 0.45, v_local_y));
	vec3 base_col = COLOR.rgb * ground_ao;

	float ndotv = max(dot(normalize(NORMAL), normalize(VIEW)), 0.0);
	float rim = pow(1.0 - ndotv, 2.8) * rim_strength * smoothstep(0.08, 0.55, v_local_y);

	ALBEDO = base_col;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	SPECULAR = 0.22;
	EMISSION = base_col * emission_strength + rim_color * rim * 0.45;
}
