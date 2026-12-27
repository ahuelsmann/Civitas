shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D splat_map : filter_linear, repeat_disable;

uniform float water_level = 0.25;
uniform float world_min_x = -38.0;
uniform float world_max_x = 38.0;
uniform float world_min_z = -36.0;
uniform float world_max_z = 36.0;
uniform float hex_radius = 1.65;
uniform float hex_grid_alpha = 0.0;

// B2 Civ VI Sunlit Palette
uniform vec3 grass_sunlit : source_color = vec3(0.463, 0.631, 0.227);   // #76a13a
uniform vec3 grass_deep : source_color = vec3(0.310, 0.482, 0.200);     // #4f7b33
uniform vec3 grass_warm : source_color = vec3(0.565, 0.678, 0.255);     // sunlit chartreuse
uniform vec3 forest_floor : source_color = vec3(0.245, 0.405, 0.185);   // cool pine meadow
uniform vec3 dirt_light : source_color = vec3(0.761, 0.612, 0.420);     // #c29c6b
uniform vec3 dirt_deep : source_color = vec3(0.639, 0.482, 0.294);      // #a37b4b
uniform vec3 cliff_light : source_color = vec3(0.651, 0.671, 0.690);    // #a6abb0
uniform vec3 cliff_shadow : source_color = vec3(0.404, 0.459, 0.518);   // #677584
uniform vec3 snow_color : source_color = vec3(0.933, 0.957, 0.980);     // #eef4fa
uniform vec3 snow_shadow : source_color = vec3(0.780, 0.855, 0.930);    // cool alpine snow tint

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

float painterly_fbm(vec2 p) {
	float v = 0.0;
	v += 0.55 * value_noise(p);
	v += 0.30 * value_noise(p * 2.07 + vec2(13.4, 7.1));
	v += 0.15 * value_noise(p * 4.13 - vec2(5.2, 19.8));
	return v;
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
	vec2 xz = v_world_pos.xz;

	// Smooth multi-scale painterly brushwork (zero noisy speckle)
	float brush_large = painterly_fbm(xz * 0.14);
	float brush_med = painterly_fbm(xz * 0.42 + vec2(21.7, -9.3));
	float brush_soft = value_noise(xz * 1.15 + vec2(4.1, 11.6));

	// Splatmap: R = sunlit meadow grass, G = pine forest meadow, B = golden-ochre dirt path/clearing, A = alpine snow
	vec4 splat = texture(splat_map, v_splat_uv);
	vec4 w = splat / max(splat.r + splat.g + splat.b + splat.a, 0.0001);

	// 1. Sunlit emerald / warm-olive meadow grass with painterly variation
	vec3 grass_col = mix(grass_deep, grass_sunlit, smoothstep(0.24, 0.78, brush_large));
	grass_col = mix(grass_col, grass_warm, smoothstep(0.54, 0.88, brush_med) * 0.48);
	grass_col *= mix(0.93, 1.06, brush_soft);

	// 2. Deeper lush pine-slope meadow
	vec3 forest_col = mix(forest_floor, grass_deep, smoothstep(0.30, 0.76, brush_med));

	// 3. Warm golden-ochre winding dirt path & camp clearing with soft worn center
	float dirt_var = smoothstep(0.22, 0.82, brush_med * 0.7 + brush_soft * 0.3);
	vec3 dirt_col = mix(dirt_deep, dirt_light, dirt_var);

	// 4. Crisp sunlit alpine snow with cool blue-tint variation
	vec3 snow_col = mix(snow_shadow, snow_color, smoothstep(0.25, 0.75, brush_large));

	vec3 ground_col =
		grass_col * w.r +
		forest_col * w.g +
		dirt_col * w.b +
		snow_col * w.a;

	// Clean faceted stylized granite cliff transition on steeper slopes
	float slope = 1.0 - clamp(wn.y, 0.0, 1.0);
	float cliff_mask = smoothstep(0.18, 0.38, slope);
	if (cliff_mask > 0.01) {
		float strata = value_noise(vec2(xz.x * 0.25 + xz.y * 0.25, v_world_pos.y * 0.85));
		vec3 rock_col = mix(cliff_shadow, cliff_light, smoothstep(0.22, 0.78, strata * 0.65 + brush_med * 0.35));
		// Snow clings to high cliff ledges
		float cliff_snow = smoothstep(5.4, 8.2, v_world_pos.y) * smoothstep(0.50, 0.82, wn.y + (brush_large - 0.5) * 0.35);
		rock_col = mix(rock_col, snow_col, cliff_snow * 0.88);
		ground_col = mix(ground_col, rock_col, cliff_mask);
	}

	// Soft sandy-pebble riverbank edge near water level (clean, warm, never muddy black)
	float bank_mask = 1.0 - smoothstep(water_level - 0.06, water_level + 0.36, v_world_pos.y);
	vec3 bank_sand = mix(vec3(0.68, 0.62, 0.49), vec3(0.55, 0.53, 0.48), brush_med);
	ground_col = mix(ground_col, bank_sand, bank_mask * 0.62 * (1.0 - cliff_mask * 0.7));

	// Extra crisp snow cap on high peaks
	float peak_snow = smoothstep(6.2, 9.0, v_world_pos.y + (brush_large - 0.5) * 1.8) * smoothstep(0.42, 0.78, wn.y);
	ground_col = mix(ground_col, snow_col, peak_snow * 0.92);

	// Opt-in hairline hex grid (G key toggles 0.0 <-> 0.16)
	if (hex_grid_alpha > 0.001) {
		float edge = hex_edge_factor(xz, hex_radius);
		ground_col = mix(ground_col, vec3(0.95, 0.97, 0.99), edge * hex_grid_alpha);
	}

	ALBEDO = ground_col;
	ROUGHNESS = mix(0.86, 0.78, cliff_mask);
	ROUGHNESS = mix(ROUGHNESS, 0.52, bank_mask * 0.55);
	METALLIC = 0.0;
	SPECULAR = 0.22;
	AO = mix(0.88, 1.0, brush_large);
}
