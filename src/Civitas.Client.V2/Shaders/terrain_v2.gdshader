shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2DArray albedo_array : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray normal_array : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D splat_map : filter_linear, repeat_disable;

uniform float uv_scale = 0.24;
uniform float cliff_uv_scale = 0.22;
uniform float water_level = 0.25;
uniform float world_min_x = -38.0;
uniform float world_max_x = 38.0;
uniform float world_min_z = -36.0;
uniform float world_max_z = 36.0;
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

	// Dual-scale macro noise eliminates visible tiling and drives micro-AO variation
	float macro_a = value_noise(v_world_pos.xz * 0.11);
	float macro_b = value_noise(v_world_pos.xz * 0.35 + vec2(17.3, 9.1));
	float macro_mix = macro_a * 0.65 + macro_b * 0.35;
	float macro_tint = mix(0.82, 1.12, macro_mix);

	// Sample RGBA biome splatmap: R=damp Nordic moss, G=pine forest floor, B=damp Nordic earth, A=frost/snow
	vec4 splat = texture(splat_map, v_splat_uv);
	vec4 w = splat / max(splat.r + splat.g + splat.b + splat.a, 0.0001);

	vec3 ground_albedo = vec3(0.0);
	vec3 ground_normal = vec3(0.0);
	float used_w = 0.0;

	// Strict sparse branch-gating (> 0.06) cuts fragment bandwidth for 60+ FPS Strategic on Radeon 860M
	if (w.r > 0.06) {
		ground_albedo += texture(albedo_array, vec3(base_uv, 0.0)).rgb * vec3(0.45, 0.58, 0.36) * w.r;
		ground_normal += texture(normal_array, vec3(base_uv, 0.0)).rgb * w.r;
		used_w += w.r;
	}
	if (w.g > 0.06) {
		vec2 uv1 = base_uv * 1.12;
		ground_albedo += texture(albedo_array, vec3(uv1, 1.0)).rgb * vec3(0.35, 0.39, 0.34) * w.g;
		ground_normal += texture(normal_array, vec3(uv1, 1.0)).rgb * w.g;
		used_w += w.g;
	}
	if (w.b > 0.06) {
		vec2 uv2 = base_uv * 1.25;
		// Cool damp Nordic earth (desaturated slate-umber, zero terracotta)
		ground_albedo += texture(albedo_array, vec3(uv2, 2.0)).rgb * vec3(0.39, 0.37, 0.34) * w.b;
		ground_normal += texture(normal_array, vec3(uv2, 2.0)).rgb * w.b;
		used_w += w.b;
	}
	if (w.a > 0.06) {
		vec2 uv3 = base_uv * 0.90;
		ground_albedo += texture(albedo_array, vec3(uv3, 3.0)).rgb * vec3(0.84, 0.90, 0.96) * w.a;
		ground_normal += texture(normal_array, vec3(uv3, 3.0)).rgb * w.a;
		used_w += w.a;
	}

	float inv_w = 1.0 / max(used_w, 0.0001);
	vec3 final_albedo = ground_albedo * inv_w * macro_tint;
	vec3 final_normal = ground_normal * inv_w;

	// Biplanar slate-granite cliff projection on slopes > 35 degrees
	float slope = 1.0 - clamp(wn.y, 0.0, 1.0);
	float cliff_mask = smoothstep(0.17, 0.36, slope);

	if (cliff_mask > 0.04) {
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

		cliff_albedo *= vec3(0.50, 0.56, 0.64) * macro_tint;
		final_albedo = mix(final_albedo, cliff_albedo, cliff_mask);
		final_normal = mix(final_normal, cliff_normal, cliff_mask);
	}

	// Wet darkened riverbanks near water level
	float bank_wet = 1.0 - smoothstep(water_level - 0.12, water_level + 0.45, v_world_pos.y);
	final_albedo *= mix(1.0, 0.52, bank_wet);
	float roughness = mix(0.88, 0.80, cliff_mask);
	roughness = mix(roughness, 0.24, bank_wet * 0.85);

	// Subtle frost/snow dusting on high cliff ledges
	float high_frost = smoothstep(4.2, 6.8, v_world_pos.y) * smoothstep(0.62, 0.90, wn.y) * smoothstep(0.32, 0.70, macro_a);
	if (high_frost > 0.02) {
		final_albedo = mix(final_albedo, vec3(0.76, 0.82, 0.89), high_frost * 0.72);
		roughness = mix(roughness, 0.74, high_frost * 0.5);
	}

	// Opt-in hairline hex grid (G key toggles 0.0 <-> 0.15)
	if (hex_grid_alpha > 0.001) {
		float edge = hex_edge_factor(v_world_pos.xz, hex_radius);
		final_albedo = mix(final_albedo, vec3(0.80, 0.86, 0.92), edge * hex_grid_alpha);
	}

	ALBEDO = final_albedo;
	NORMAL_MAP = final_normal;
	NORMAL_MAP_DEPTH = mix(0.85, 1.25, cliff_mask);
	AO = mix(0.76, 1.0, macro_mix);
	ROUGHNESS = roughness;
	METALLIC = 0.0;
}
