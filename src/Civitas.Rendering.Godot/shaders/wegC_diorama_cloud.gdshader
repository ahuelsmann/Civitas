shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded;

// Civitas #120 — Low-Hanging Drifting 3D Diorama Weather Clouds (Earth & Kepler-442b ONLY!)
// Soft volumetric puff-spheres drifting at 8-14 m over coastlines, valleys & mountains during Rain, Snow & Storm,
// smoothly parting & fading around the active focus / selected hex & settlements (clear-mask).

uniform vec3 bright_base_color : source_color = vec3(0.76, 0.82, 0.90);
uniform vec3 bright_top_color : source_color = vec3(0.99, 0.98, 0.96);
uniform vec3 cloud_base_color : source_color = vec3(0.16, 0.20, 0.30);
uniform vec3 cloud_top_color : source_color = vec3(0.56, 0.62, 0.74);
uniform vec3 lightning_color : source_color = vec3(0.88, 0.92, 1.00);
uniform float cloud_opacity : hint_range(0.0, 0.95) = 0.82;
uniform float lightning_intensity : hint_range(0.0, 2.5) = 0.0;

uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 19.0;
uniform float clear_strength : hint_range(0.0, 1.0) = 0.0;
uniform vec4 settlement_clear_zones[4];

varying vec3 v_world_pos;
varying vec3 v_local_normal;
varying float v_inst_seed;
varying float v_inst_darkness;
varying float v_inst_flash;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.53);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
		f.y
	);
}

float eval_clear_mask(vec2 wp_xz) {
	float focus_m = smoothstep(clear_radius * 0.45, clear_radius * 1.15, length(wp_xz - clear_focus_xz));
	float m = mix(1.0, focus_m, clear_strength);
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 6.0);
			float sm = smoothstep(r * 0.58, r * 1.48, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, mix(1.0, sm, max(clear_strength, 0.35)));
		}
	}
	return m;
}

void vertex() {
	v_local_normal = normalize(NORMAL);
	v_inst_seed = INSTANCE_CUSTOM.x;
	v_inst_darkness = clamp(INSTANCE_CUSTOM.y, 0.0, 1.0);
	v_inst_flash = clamp(INSTANCE_CUSTOM.z, 0.0, 2.0);
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float clear_mask = eval_clear_mask(v_world_pos.xz);
	float cam_fade = smoothstep(12.0, 24.0, length(CAMERA_POSITION_WORLD - v_world_pos));
	// Ultra-soft volumetric cotton edge feathering so overlapping puffs fuse seamlessly (ZERO sphere seams!)
	float ndv = clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0);
	float soft_edge = pow(smoothstep(0.08, 0.78, ndv), 1.45);

	// 2-octave world-space billowing FBM cloud turbulence (shared across ALL puffs -> unified supercell mass!)
	vec2 w_uv = v_world_pos.xz * 0.14 + vec2(TIME * 0.045, TIME * 0.022);
	float n1 = vnoise(w_uv + vec2(v_world_pos.y * 0.18, 0.0));
	float n2 = vnoise(w_uv * 2.35 - vec2(TIME * 0.06, v_world_pos.y * 0.35));
	float fbm = n1 * 0.65 + n2 * 0.35;

	// Unified world-space altitude gradient (instead of per-sphere normal!) so spheres melt into ONE anvil cloud
	float world_h = clamp((v_world_pos.y - 7.4) / 5.4, 0.0, 1.0);
	float up_grad = clamp(world_h * 0.72 + v_local_normal.y * 0.18 + (fbm - 0.5) * 0.34, 0.0, 1.0);

	// Blend between bright sunlit coastal cumulus (v_inst_darkness=0) and brooding black-indigo storm fronts (v_inst_darkness=1)
	vec3 base_c = mix(bright_base_color, cloud_base_color, v_inst_darkness);
	vec3 top_c = mix(bright_top_color, cloud_top_color, v_inst_darkness);
	vec3 mid_col = mix(base_c, top_c, 0.42);
	vec3 col = mix(base_c, mid_col, smoothstep(0.08, 0.48, up_grad));
	col = mix(col, top_c, smoothstep(0.45, 0.90, up_grad));

	// Subtle painterly silver-lining rim highlight on upper anvil crests only
	float rim = pow(1.0 - ndv, 2.4) * smoothstep(0.48, 0.92, up_grad);
	vec3 rim_col = mix(vec3(1.00, 0.96, 0.88), vec3(0.68, 0.78, 0.96), v_inst_darkness);
	col += rim_col * rim * mix(0.18, 0.36, v_inst_darkness);

	// Dramatic internal storm-lantern lightning glow synced with 3D branching lightning forks
	float live_flash = v_inst_flash * (0.45 + 0.55 * smoothstep(0.75, 0.05, up_grad)) * (0.65 + 0.55 * fbm);
	if (lightning_intensity > 0.01 && v_inst_darkness > 0.45) {
		float cyc = fract(TIME * 0.22 + v_inst_seed * 5.71);
		float ambient_flash = exp(-pow((cyc - 0.28) * 24.0, 2.0)) * 0.65;
		float belly = smoothstep(0.68, 0.08, up_grad);
		live_flash += ambient_flash * lightning_intensity * (0.35 + 0.65 * belly);
	}
	col += lightning_color * live_flash;

	// Wispy FBM alpha erosion breaks up any geometric silhouette into soft watercolor storm mist
	float wisp = smoothstep(0.18, 0.76, fbm * 0.65 + soft_edge * 0.65);
	float alpha = soft_edge * wisp * cloud_opacity * clear_mask * cam_fade;
	if (alpha < 0.012) {
		discard;
	}
	ALBEDO = clamp(col, vec3(0.01), vec3(2.6));
	ALPHA = clamp(alpha, 0.0, 0.86);
}
