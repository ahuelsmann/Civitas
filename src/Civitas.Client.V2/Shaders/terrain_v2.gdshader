shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D splat_map : filter_linear, repeat_disable;
uniform sampler2D splat_map_extra : filter_linear, repeat_disable;
uniform sampler2D fog_map : filter_linear, repeat_disable;

// 9-Layer Seamless 1024x1024 Hand-Painted B2 Biome Texture2DArray:
// 0=Grass, 1=Plains, 2=Desert, 3=Snow, 4=Dirt, 5=Cliff, 6=Mars, 7=Lunar, 8=ExoBiolum
uniform sampler2DArray biome_albedos : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray biome_normals : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

uniform int world_theme = 0; // 0=Earth, 1=Mars, 2=Moon, 3=Exoplanet
uniform bool use_earth_biomes = true;
uniform bool use_fog_of_war = true;
uniform float water_level = 0.48;
uniform float world_min_x = -98.0;
uniform float world_max_x = 98.0;
uniform float world_min_z = -44.0;
uniform float world_max_z = 44.0;
uniform float hex_radius = 1.65;
uniform float hex_grid_alpha = 0.0;
uniform vec2 hex_grid_origin = vec2(0.0, 0.0);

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
	vec2 p = xz - hex_grid_origin;
	float q = (sqrt(3.0) / 3.0 * p.x - 1.0 / 3.0 * p.y) / r;
	float rr = (2.0 / 3.0 * p.y) / r;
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
	vec2 d = abs(p - center);
	float hex_dist = max(d.x * 0.8660254 + d.y * 0.5, d.y);
	float apothem = r * 0.8660254;
	return smoothstep(apothem - 0.055, apothem - 0.012, hex_dist);
}

vec3 sample_triplanar_layer(sampler2DArray arr, float layer, vec3 wp, vec3 wn, float scale) {
	vec3 blend = pow(abs(wn), vec3(4.0));
	blend /= max(blend.x + blend.y + blend.z, 0.0001);
	vec3 cx = texture(arr, vec3(wp.zy * scale, layer)).rgb;
	vec3 cy = texture(arr, vec3(wp.xz * scale, layer)).rgb;
	vec3 cz = texture(arr, vec3(wp.xy * scale, layer)).rgb;
	return cx * blend.x + cy * blend.y + cz * blend.z;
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

	float macro_var = painterly_fbm(xz * 0.095);
	float med_var = painterly_fbm(xz * 0.27 + vec2(17.3, -8.5));
	vec2 uv_main = xz * 0.19;
	vec2 uv_macro = xz * 0.085 + vec2(0.37, 0.61);

	vec3 ground_col;
	vec3 ground_nrm;
	vec3 emission_col = vec3(0.0);
	float cliff_mask = smoothstep(0.89, 0.74, wn.y);
	float bank_mask = 0.0;

	if (world_theme == 1) {
		// MARS: Sunlit terracotta dunes & rust-red triplanar granite canyon ridges
		vec3 mars_a = mix(
			texture(biome_albedos, vec3(uv_main, 6.0)).rgb,
			texture(biome_albedos, vec3(uv_macro, 6.0)).rgb,
			0.35);
		vec3 mars_n = texture(biome_normals, vec3(uv_main, 6.0)).rgb;
		vec3 dune_a = texture(biome_albedos, vec3(xz * 0.16, 2.0)).rgb * vec3(1.12, 0.74, 0.56);
		ground_col = mix(mars_a, dune_a, smoothstep(0.38, 0.78, macro_var) * 0.42);
		ground_col *= mix(vec3(0.92, 0.88, 0.86), vec3(1.12, 1.02, 0.94), smoothstep(0.20, 0.82, med_var));
		ground_nrm = mars_n;

		if (cliff_mask > 0.005) {
			vec3 rock_col = sample_triplanar_layer(biome_albedos, 5.0, v_world_pos, wn, 0.14) * vec3(1.18, 0.70, 0.50);
			vec3 rock_nrm = sample_triplanar_layer(biome_normals, 5.0, v_world_pos, wn, 0.14);
			ground_col = mix(ground_col, rock_col, cliff_mask);
			ground_nrm = mix(ground_nrm, rock_nrm, cliff_mask);
		}
	} else if (world_theme == 2) {
		// MOON: Silver-slate cratered regolith & dark basaltic basins
		vec3 lunar_a = mix(
			texture(biome_albedos, vec3(uv_main, 7.0)).rgb,
			texture(biome_albedos, vec3(uv_macro, 7.0)).rgb,
			0.32);
		vec3 lunar_n = texture(biome_normals, vec3(uv_main, 7.0)).rgb;
		float maria = 1.0 - smoothstep(0.55, 1.85, v_world_pos.y);
		ground_col = lunar_a * mix(vec3(1.02, 1.03, 1.06), vec3(0.68, 0.71, 0.77), maria * 0.65);
		ground_nrm = lunar_n;

		if (cliff_mask > 0.005) {
			vec3 rock_col = sample_triplanar_layer(biome_albedos, 5.0, v_world_pos, wn, 0.15) * vec3(0.86, 0.88, 0.92);
			vec3 rock_nrm = sample_triplanar_layer(biome_normals, 5.0, v_world_pos, wn, 0.15);
			ground_col = mix(ground_col, rock_col, cliff_mask);
			ground_nrm = mix(ground_nrm, rock_nrm, cliff_mask);
		}
	} else if (world_theme == 3) {
		// EXOPLANET: Bioluminescent turquoise-indigo moss, amethyst cliffs & glowing veins
		vec3 exo_a = mix(
			texture(biome_albedos, vec3(uv_main, 8.0)).rgb,
			texture(biome_albedos, vec3(uv_macro, 8.0)).rgb,
			0.34);
		vec3 exo_n = texture(biome_normals, vec3(uv_main, 8.0)).rgb;
		vec3 deep_indigo = exo_a * vec3(0.66, 0.74, 1.08);
		vec3 lush_teal = exo_a * vec3(0.92, 1.14, 1.06);
		ground_col = mix(deep_indigo, lush_teal, smoothstep(0.28, 0.76, macro_var));
		ground_nrm = exo_n;

		// Soft pulsing bioluminescent veins across moss & shorelines
		float vein_n = painterly_fbm(xz * 0.22 + vec2(3.1, -4.7));
		float vein = smoothstep(0.62, 0.80, vein_n) * (1.0 - cliff_mask);
		float shore_glow = (1.0 - smoothstep(water_level - 0.05, water_level + 0.55, v_world_pos.y)) * (1.0 - cliff_mask);
		float pulse = 0.82 + 0.18 * sin(TIME * 1.8 + xz.x * 0.35 + xz.y * 0.28);
		emission_col = vec3(0.10, 0.78, 0.82) * (vein * 0.26 + shore_glow * 0.28) * pulse;

		if (cliff_mask > 0.005) {
			vec3 rock_col = sample_triplanar_layer(biome_albedos, 5.0, v_world_pos, wn, 0.14) * vec3(0.62, 0.56, 0.88);
			vec3 rock_nrm = sample_triplanar_layer(biome_normals, 5.0, v_world_pos, wn, 0.14);
			ground_col = mix(ground_col, rock_col, cliff_mask);
			ground_nrm = mix(ground_nrm, rock_nrm, cliff_mask);
		}
	} else {
		// EARTH / NORDIC VALLEY / CITY CLEARING
		vec3 grass_tex = mix(
			texture(biome_albedos, vec3(uv_main, 0.0)).rgb,
			texture(biome_albedos, vec3(uv_macro, 0.0)).rgb,
			0.30);
		vec3 grass_nrm = texture(biome_normals, vec3(uv_main, 0.0)).rgb;

		vec3 dirt_tex = texture(biome_albedos, vec3(xz * 0.24, 4.0)).rgb;
		vec3 dirt_nrm = texture(biome_normals, vec3(xz * 0.24, 4.0)).rgb;
		vec3 dirt_col = dirt_tex * mix(0.92, 1.07, smoothstep(0.22, 0.80, med_var));

		vec3 snow_tex = texture(biome_albedos, vec3(xz * 0.16, 3.0)).rgb;
		vec3 snow_nrm = texture(biome_normals, vec3(xz * 0.16, 3.0)).rgb;
		vec3 snow_col = mix(snow_tex * snow_shadow, snow_tex * snow_color, smoothstep(0.25, 0.78, macro_var));
		vec3 flat_nrm = vec3(0.5, 0.5, 1.0);

		vec4 splat = texture(splat_map, v_splat_uv);
		vec4 w = splat / max(splat.r + splat.g + splat.b + splat.a, 0.0001);

		if (use_earth_biomes) {
			vec4 extra = texture(splat_map_extra, v_splat_uv);
			float dirt_w = clamp(extra.r, 0.0, 1.0);
			float forest_tint = clamp(extra.g, 0.0, 1.0);

			vec3 meadow_col = grass_tex * mix(vec3(0.94, 0.99, 0.90), vec3(1.08, 1.07, 0.93), smoothstep(0.25, 0.78, macro_var));
			vec3 forest_col = grass_tex * mix(vec3(0.70, 0.82, 0.69), vec3(0.83, 0.92, 0.76), smoothstep(0.25, 0.75, med_var));
			vec3 final_grass = mix(meadow_col, forest_col, forest_tint);

			vec3 plains_tex = mix(
				texture(biome_albedos, vec3(uv_main, 1.0)).rgb,
				texture(biome_albedos, vec3(uv_macro, 1.0)).rgb,
				0.28);
			vec3 plains_nrm = texture(biome_normals, vec3(uv_main, 1.0)).rgb;
			vec3 plains_col = plains_tex * mix(vec3(0.96, 0.96, 0.90), vec3(1.08, 1.04, 0.92), smoothstep(0.22, 0.78, macro_var));

			vec3 desert_tex = mix(
				texture(biome_albedos, vec3(xz * 0.18, 2.0)).rgb,
				texture(biome_albedos, vec3(xz * 0.075 + vec2(0.19, 0.53), 2.0)).rgb,
				0.35);
			vec3 desert_nrm = texture(biome_normals, vec3(xz * 0.18, 2.0)).rgb;
			vec3 desert_col = desert_tex * mix(0.93, 1.08, smoothstep(0.20, 0.80, med_var));

			ground_col = final_grass * w.r + plains_col * w.g + desert_col * w.b + snow_col * w.a;
			ground_nrm = grass_nrm * w.r + plains_nrm * w.g + desert_nrm * w.b + snow_nrm * w.a;
			ground_col = mix(ground_col, dirt_col, dirt_w * 0.78);
			ground_nrm = mix(ground_nrm, dirt_nrm, dirt_w * 0.72);
		} else {
			vec3 meadow_col = grass_tex * mix(vec3(0.94, 0.98, 0.90), vec3(1.09, 1.08, 0.94), smoothstep(0.25, 0.78, macro_var));
			vec3 forest_col = grass_tex * mix(vec3(0.72, 0.82, 0.72), vec3(0.84, 0.92, 0.78), smoothstep(0.25, 0.75, med_var));
			ground_col = meadow_col * w.r + forest_col * w.g + dirt_col * w.b + snow_col * w.a;
			ground_nrm = grass_nrm * (w.r + w.g) + dirt_nrm * w.b + flat_nrm * w.a;
		}

		if (cliff_mask > 0.005) {
			vec3 rock_col = sample_triplanar_layer(biome_albedos, 5.0, v_world_pos, wn, 0.14);
			vec3 rock_nrm = sample_triplanar_layer(biome_normals, 5.0, v_world_pos, wn, 0.14);
			float cliff_snow = smoothstep(4.8, 7.6, v_world_pos.y) * smoothstep(0.48, 0.80, wn.y + (macro_var - 0.5) * 0.35);
			rock_col = mix(rock_col, snow_col, cliff_snow * 0.90);
			rock_nrm = mix(rock_nrm, flat_nrm, cliff_snow * 0.80);
			ground_col = mix(ground_col, rock_col, cliff_mask);
			ground_nrm = mix(ground_nrm, rock_nrm, cliff_mask);
		}

		bank_mask = 1.0 - smoothstep(water_level - 0.06, water_level + 0.42, v_world_pos.y);
		vec3 beach_col = mix(dirt_tex * vec3(1.06, 1.00, 0.88), vec3(0.86, 0.80, 0.66), 0.42);
		ground_col = mix(ground_col, beach_col, bank_mask * 0.72 * (1.0 - cliff_mask * 0.7));

		float peak_snow = smoothstep(5.4, 8.2, v_world_pos.y + (macro_var - 0.5) * 1.6) * smoothstep(0.42, 0.78, wn.y);
		ground_col = mix(ground_col, snow_col, peak_snow * 0.92);
		ground_nrm = mix(ground_nrm, flat_nrm, peak_snow * 0.75);
	}

	if (hex_grid_alpha > 0.001) {
		float edge = hex_edge_factor(xz, hex_radius);
		ground_col = mix(ground_col, vec3(0.95, 0.97, 0.99), edge * hex_grid_alpha);
	}

	float fog_rough_boost = 0.0;
	if (use_fog_of_war) {
		float vis = texture(fog_map, v_splat_uv).r;
		float explored_mask = smoothstep(0.12, 0.45, vis);
		float visible_mask = smoothstep(0.48, 0.82, vis);

		vec3 explored_col = mix(ground_col * vec3(0.82, 0.84, 0.88), vec3(0.84, 0.81, 0.74), 0.10);
		float cloud_n = painterly_fbm(xz * 0.065 + vec2(TIME * 0.015, -TIME * 0.010));
		vec3 mist_haze = mix(vec3(0.84, 0.87, 0.90), vec3(0.94, 0.92, 0.88), cloud_n);
		vec3 unexplored_col = mix(ground_col * 0.78, mist_haze, 0.24 + cloud_n * 0.08);

		vec3 fogged = mix(unexplored_col, explored_col, explored_mask);
		ground_col = mix(fogged, ground_col, visible_mask);
		fog_rough_boost = (1.0 - visible_mask) * 0.08;
	}

	ALBEDO = ground_col;
	EMISSION = emission_col;
	NORMAL_MAP = ground_nrm;
	NORMAL_MAP_DEPTH = 0.82;
	ROUGHNESS = clamp(mix(0.86, 0.78, cliff_mask) + fog_rough_boost, 0.0, 1.0);
	ROUGHNESS = mix(ROUGHNESS, 0.58, bank_mask * 0.45);
	METALLIC = 0.0;
	SPECULAR = 0.22;
	AO = mix(0.88, 1.0, macro_var);
}
