shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D splat_map : filter_linear, repeat_disable;

// 3 Seamless 1024x1024 Hand-Painted B2 Terrain Texture Pairs (Albedo + Normal)
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

uniform float water_level = 0.48;
uniform float world_min_x = -42.0;
uniform float world_max_x = 42.0;
uniform float world_min_z = -42.0;
uniform float world_max_z = 34.0;
uniform float hex_radius = 1.65;
uniform float hex_grid_alpha = 0.0;

uniform vec3 snow_color : source_color = vec3(0.945, 0.965, 0.985);
uniform vec3 snow_shadow : source_color = vec3(0.795, 0.865, 0.935);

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
	v += 0.58 * value_noise(p);
	v += 0.28 * value_noise(p * 2.07 + vec2(13.4, 7.1));
	v += 0.14 * value_noise(p * 4.13 - vec2(5.2, 19.8));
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

vec3 sample_triplanar_albedo(sampler2D tex, vec3 wp, vec3 wn, float scale) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	vec3 cx = texture(tex, wp.zy * scale).rgb;
	vec3 cy = texture(tex, wp.xz * scale).rgb;
	vec3 cz = texture(tex, wp.xy * scale).rgb;
	return cx * blend.x + cy * blend.y + cz * blend.z;
}

vec3 sample_triplanar_normal(sampler2D tex, vec3 wp, vec3 wn, float scale) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	vec3 nx = texture(tex, wp.zy * scale).rgb;
	vec3 ny = texture(tex, wp.xz * scale).rgb;
	vec3 nz = texture(tex, wp.xy * scale).rgb;
	return nx * blend.x + ny * blend.y + nz * blend.z;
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

	// Macro painterly variation to break any long-range UV tiling
	float macro_var = painterly_fbm(xz * 0.11);
	float med_var = painterly_fbm(xz * 0.31 + vec2(17.3, -8.5));

	// World-space UV tiling for hand-painted B2 grass & dirt
	vec2 grass_uv = xz * 0.19;
	vec2 grass_uv2 = xz * 0.085 + vec2(0.37, 0.61);
	vec3 grass_tex = mix(texture(grass_albedo, grass_uv).rgb, texture(grass_albedo, grass_uv2).rgb, 0.30);
	vec3 grass_nrm = texture(grass_normal, grass_uv).rgb;

	// Warm sunlit meadow vs deeper cool pine-forest meadow tint
	vec3 meadow_col = grass_tex * mix(vec3(0.94, 0.98, 0.90), vec3(1.09, 1.08, 0.94), smoothstep(0.25, 0.78, macro_var));
	vec3 forest_col = grass_tex * mix(vec3(0.72, 0.82, 0.72), vec3(0.84, 0.92, 0.78), smoothstep(0.25, 0.75, med_var));

	vec2 dirt_uv = xz * 0.24;
	vec3 dirt_tex = texture(dirt_albedo, dirt_uv).rgb;
	vec3 dirt_nrm = texture(dirt_normal, dirt_uv).rgb;
	vec3 dirt_col = dirt_tex * mix(0.92, 1.07, smoothstep(0.22, 0.80, med_var));

	// Crisp sunlit alpine snow
	vec3 snow_col = mix(snow_shadow, snow_color, smoothstep(0.25, 0.75, macro_var));
	vec3 flat_nrm = vec3(0.5, 0.5, 1.0);

	// Splatmap: R = sunlit meadow grass, G = pine forest meadow, B = golden-ochre dirt path/clearing, A = alpine snow
	vec4 splat = texture(splat_map, v_splat_uv);
	vec4 w = splat / max(splat.r + splat.g + splat.b + splat.a, 0.0001);

	vec3 ground_col =
		meadow_col * w.r +
		forest_col * w.g +
		dirt_col * w.b +
		snow_col * w.a;

	vec3 ground_nrm =
		grass_nrm * (w.r + w.g) +
		dirt_nrm * w.b +
		flat_nrm * w.a;

	// Triplanar hand-painted granite cliff projection on slopes > 28 degrees (cos(28 deg) ~= 0.883)
	float cliff_mask = smoothstep(0.89, 0.76, wn.y);
	if (cliff_mask > 0.005) {
		vec3 rock_col = sample_triplanar_albedo(cliff_albedo, v_world_pos, wn, 0.14);
		vec3 rock_nrm = sample_triplanar_normal(cliff_normal, v_world_pos, wn, 0.14);

		// Snow clings cleanly to high alpine cliff ledges
		float cliff_snow = smoothstep(5.4, 8.2, v_world_pos.y) * smoothstep(0.48, 0.80, wn.y + (macro_var - 0.5) * 0.35);
		rock_col = mix(rock_col, snow_col, cliff_snow * 0.90);
		rock_nrm = mix(rock_nrm, flat_nrm, cliff_snow * 0.80);

		ground_col = mix(ground_col, rock_col, cliff_mask);
		ground_nrm = mix(ground_nrm, rock_nrm, cliff_mask);
	}

	// Warm sandy-pebble riverbank transition near water level
	float bank_mask = 1.0 - smoothstep(water_level - 0.06, water_level + 0.36, v_world_pos.y);
	vec3 bank_col = mix(dirt_tex * vec3(0.95, 0.92, 0.86), vec3(0.60, 0.57, 0.51), 0.35);
	ground_col = mix(ground_col, bank_col, bank_mask * 0.65 * (1.0 - cliff_mask * 0.7));

	// Crisp alpine snow cap on high peaks
	float peak_snow = smoothstep(6.0, 8.8, v_world_pos.y + (macro_var - 0.5) * 1.8) * smoothstep(0.42, 0.78, wn.y);
	ground_col = mix(ground_col, snow_col, peak_snow * 0.92);
	ground_nrm = mix(ground_nrm, flat_nrm, peak_snow * 0.75);

	// Opt-in hairline hex grid (G key toggles 0.0 <-> 0.16)
	if (hex_grid_alpha > 0.001) {
		float edge = hex_edge_factor(xz, hex_radius);
		ground_col = mix(ground_col, vec3(0.95, 0.97, 0.99), edge * hex_grid_alpha);
	}

	ALBEDO = ground_col;
	NORMAL_MAP = ground_nrm;
	NORMAL_MAP_DEPTH = 0.82;
	ROUGHNESS = mix(0.86, 0.78, cliff_mask);
	ROUGHNESS = mix(ROUGHNESS, 0.54, bank_mask * 0.52);
	METALLIC = 0.0;
	SPECULAR = 0.22;
	AO = mix(0.88, 1.0, macro_var);
}
