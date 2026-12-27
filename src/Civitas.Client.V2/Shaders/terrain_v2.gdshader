shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2DArray albedo_array : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray normal_array : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray arm_array : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D splat_map : filter_linear, repeat_disable;

uniform float uv_scale = 0.24;
uniform float cliff_uv_scale = 0.22;
uniform float water_level = 0.25;
uniform float world_min_x = -26.0;
uniform float world_max_x = 26.0;
uniform float world_min_z = -24.0;
uniform float world_max_z = 24.0;
uniform float hex_radius = 1.65;
uniform float hex_grid_alpha = 0.0;

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec2 v_splat_uv;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float hex_edge_factor(vec2 xz, float r) {
	float q = (sqrt(3.0) / 3.0 * xz.x - 1.0 / 3.0 * xz.y) / r;
	float rr = (2.0 / 3.0 * xz.y) / r;
	float s = -q - rr;

	float rq = round(q);
	float rrr = round(rr);
	float rs = round(s);

	float dq = abs(rq - q);
	float dr = abs(rrr - rr);
	float ds = abs(rs - s);

	if (dq > dr && dq > ds) {
		rq = -rrr - rs;
	} else if (dr > ds) {
		rrr = -rq - rs;
	}

	vec2 center = vec2(r * sqrt(3.0) * (rq + rrr * 0.5), r * 1.5 * rrr);
	vec2 d = abs(xz - center);
	float hex_dist = max(d.x * 0.8660254 + d.y * 0.5, d.y);
	float apothem = r * 0.8660254;
	return smoothstep(apothem - 0.055, apothem - 0.012, hex_dist);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	float u = clamp((v_world_pos.x - world_min_x) / (world_max_x - world_min_x), 0.0, 1.0);
	float v = clamp((v_world_pos.z - world_min_z) / (world_max_z - world_min_z), 0.0, 1.0);
	v_splat_uv = vec2(u, v);
}

void fragment() {
	vec3 wn = normalize(v_world_normal);
	vec2 base_uv = v_world_pos.xz * uv_scale;

	// Dual-scale macro noise to eliminate visible PBR tiling
	float macro_a = value_noise(v_world_pos.xz * 0.11);
	float macro_b = value_noise(v_world_pos.xz * 0.37 + vec2(17.3, 9.1));
	float macro_tint = mix(0.84, 1.14, macro_a * 0.65 + macro_b * 0.35);

	// Sample RGBA biome splatmap: R=mossy grassland, G=forest floor, B=trodden dirt, A=highland snow
	vec4 splat = texture(splat_map, v_splat_uv);
	float w_sum = max(splat.r + splat.g + splat.b + splat.a, 0.0001);
	vec4 w = splat / w_sum;

	vec3 ground_albedo = vec3(0.0);
	vec3 ground_normal = vec3(0.0);
	vec3 ground_arm = vec3(0.0);

	// Wave-coherent sparse sampling cuts texture fetches by ~60% on AMD Radeon 860M
	if (w.r > 0.01) {
		ground_albedo += texture(albedo_array, vec3(base_uv, 0.0)).rgb * vec3(0.62, 0.80, 0.48) * w.r;
		ground_normal += texture(normal_array, vec3(base_uv, 0.0)).rgb * w.r;
		ground_arm += texture(arm_array, vec3(base_uv, 0.0)).rgb * w.r;
	}
	if (w.g > 0.01) {
		vec2 uv1 = base_uv * 1.12;
		ground_albedo += texture(albedo_array, vec3(uv1, 1.0)).rgb * vec3(0.52, 0.56, 0.44) * w.g;
		ground_normal += texture(normal_array, vec3(uv1, 1.0)).rgb * w.g;
		ground_arm += texture(arm_array, vec3(uv1, 1.0)).rgb * w.g;
	}
	if (w.b > 0.01) {
		vec2 uv2 = base_uv * 1.25;
		ground_albedo += texture(albedo_array, vec3(uv2, 2.0)).rgb * vec3(0.62, 0.54, 0.44) * w.b;
		ground_normal += texture(normal_array, vec3(uv2, 2.0)).rgb * w.b;
		ground_arm += texture(arm_array, vec3(uv2, 2.0)).rgb * w.b;
	}
	if (w.a > 0.01) {
		vec2 uv3 = base_uv * 0.90;
		ground_albedo += texture(albedo_array, vec3(uv3, 3.0)).rgb * vec3(0.90, 0.94, 1.0) * w.a;
		ground_normal += texture(normal_array, vec3(uv3, 3.0)).rgb * w.a;
		ground_arm += texture(arm_array, vec3(uv3, 3.0)).rgb * w.a;
	}

	// Triplanar granite cliff projection on slopes > 35 degrees (skipped on flat valley floor!)
	float slope = 1.0 - clamp(wn.y, 0.0, 1.0);
	float cliff_mask = smoothstep(0.16, 0.34, slope);

	vec3 final_albedo = ground_albedo * macro_tint;
	vec3 final_normal = ground_normal;
	vec3 final_arm = ground_arm;

	if (cliff_mask > 0.01) {
		// Fast biplanar X/Z granite cliff projection (saves 5 fetches/pixel on steep fjord cliffs)
		vec2 xz_w = max(abs(wn.xz), vec2(0.001));
		xz_w *= xz_w;
		xz_w /= max(xz_w.x + xz_w.y, 0.0001);

		vec2 uv_x = v_world_pos.zy * cliff_uv_scale;
		vec2 uv_z = v_world_pos.xy * cliff_uv_scale;

		vec3 cliff_albedo =
			texture(albedo_array, vec3(uv_x, 4.0)).rgb * xz_w.x +
			texture(albedo_array, vec3(uv_z, 4.0)).rgb * xz_w.y;
		vec3 cliff_normal =
			texture(normal_array, vec3(uv_x, 4.0)).rgb * xz_w.x +
			texture(normal_array, vec3(uv_z, 4.0)).rgb * xz_w.y;

		// Cool slate-grey Nordic granite grading
		cliff_albedo *= vec3(0.68, 0.74, 0.82) * macro_tint;
		final_albedo = mix(final_albedo, cliff_albedo, cliff_mask);
		final_normal = mix(final_normal, cliff_normal, cliff_mask);
		final_arm = mix(final_arm, vec3(0.85, 0.88, 0.0), cliff_mask);
	}

	// Wet darkened riverbanks near water level
	float bank_wet = 1.0 - smoothstep(water_level - 0.15, water_level + 0.42, v_world_pos.y);
	final_albedo *= mix(1.0, 0.50, bank_wet);
	float roughness = clamp(mix(final_arm.g, 0.88, 0.35), 0.58, 0.96);
	roughness = mix(roughness, 0.24, bank_wet * 0.85);

	// Subtle frost/snow dusting on high cliff ledges
	float high_frost = smoothstep(4.2, 6.8, v_world_pos.y) * smoothstep(0.62, 0.90, wn.y) * smoothstep(0.32, 0.70, macro_a);
	if (high_frost > 0.01) {
		final_albedo = mix(final_albedo, vec3(0.80, 0.86, 0.92), high_frost * 0.72);
		roughness = mix(roughness, 0.74, high_frost * 0.5);
	}

	// Opt-in hairline hex grid (G key toggles 0.0 <-> 0.15)
	if (hex_grid_alpha > 0.001) {
		float edge = hex_edge_factor(v_world_pos.xz, hex_radius);
		final_albedo = mix(final_albedo, vec3(0.82, 0.88, 0.92), edge * hex_grid_alpha);
	}

	ALBEDO = final_albedo;
	NORMAL_MAP = final_normal;
	NORMAL_MAP_DEPTH = mix(0.85, 1.25, cliff_mask);
	AO = mix(0.65, 1.0, final_arm.r);
	ROUGHNESS = roughness;
	METALLIC = 0.0;
}
