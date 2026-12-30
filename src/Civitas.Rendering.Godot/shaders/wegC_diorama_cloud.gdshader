shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded;

// Civitas #120 — Low-Hanging Drifting 3D Diorama Weather Clouds (Earth & Kepler-442b ONLY!)
// Soft volumetric puff-spheres drifting at 8-14 m over coastlines, valleys & mountains during Rain, Snow & Storm,
// smoothly parting & fading around the active focus / selected hex & settlements (clear-mask).

uniform vec3 cloud_base_color : source_color = vec3(0.40, 0.46, 0.56);
uniform vec3 cloud_top_color : source_color = vec3(0.92, 0.94, 0.98);
uniform vec3 lightning_color : source_color = vec3(0.88, 0.86, 1.00);
uniform float cloud_opacity : hint_range(0.0, 0.95) = 0.78;
uniform float lightning_intensity : hint_range(0.0, 2.0) = 0.0;

uniform vec2 clear_focus_xz = vec2(0.0, -14.0);
uniform float clear_radius = 19.0;
uniform vec4 settlement_clear_zones[4];

varying vec3 v_world_pos;
varying vec3 v_local_normal;
varying float v_inst_seed;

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
	float m = smoothstep(clear_radius * 0.58, clear_radius * 1.48, length(wp_xz - clear_focus_xz));
	for (int i = 0; i < 4; i++) {
		if (settlement_clear_zones[i].w > 0.5) {
			float r = max(settlement_clear_zones[i].z, 6.0);
			float sm = smoothstep(r * 0.58, r * 1.48, length(wp_xz - settlement_clear_zones[i].xy));
			m = min(m, sm);
		}
	}
	return m;
}

void vertex() {
	v_local_normal = normalize(NORMAL);
	v_inst_seed = INSTANCE_CUSTOM.x;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float clear_mask = eval_clear_mask(v_world_pos.xz);
	float cam_fade = smoothstep(16.0, 32.0, length(CAMERA_POSITION_WORLD - v_world_pos));
	// Soft rim-feathering so overlapping puff-spheres blend like painterly cotton clouds
	float ndv = clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0);
	float soft_edge = smoothstep(0.06, 0.58, ndv);

	float n = vnoise(v_world_pos.xz * 0.36 + vec2(TIME * 0.14 + v_inst_seed * 7.3, v_world_pos.y * 0.4));
	float up_grad = clamp(v_local_normal.y * 0.52 + 0.50 + (n - 0.5) * 0.24, 0.0, 1.0);

	vec3 mid_col = mix(cloud_base_color, cloud_top_color, 0.48);
	vec3 col = mix(cloud_base_color, mid_col, smoothstep(0.12, 0.55, up_grad));
	col = mix(col, cloud_top_color, smoothstep(0.48, 0.90, up_grad));

	// Subtle inner sheet-lightning glow during Storm
	if (lightning_intensity > 0.01) {
		float cyc = fract(TIME * 0.26 + v_inst_seed * 5.71);
		float flash = exp(-pow((cyc - 0.28) * 32.0, 2.0)) + 0.65 * exp(-pow((cyc - 0.35) * 42.0, 2.0));
		float belly = smoothstep(0.65, 0.10, up_grad);
		col += lightning_color * flash * lightning_intensity * (0.45 + 0.55 * belly);
	}

	float alpha = soft_edge * cloud_opacity * clear_mask * cam_fade * mix(0.84, 1.0, n);
	if (alpha < 0.012) {
		discard;
	}
	ALBEDO = clamp(col, vec3(0.02), vec3(1.6));
	ALPHA = clamp(alpha, 0.0, 0.88);
}
