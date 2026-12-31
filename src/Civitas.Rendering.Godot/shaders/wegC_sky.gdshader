shader_type sky;

// Civitas 3 — Painterly Panorama Watercolor Sky Dome (Earth & Kepler-442b)
// - Warm golden-cream Rayleigh horizon glow -> soft cerulean mid-sky -> rich cobalt zenith (Day)
// - Radiant rose-apricot-violet horizon glow (Sunset)
// - Deep velvety midnight-indigo with subtle Milky Way dust ribbon & twinkling stars (Night)
// - Subtle Mie sun aureole aligned to LIGHT0_DIRECTION + delicate painterly cirrus wisps

uniform vec3 sky_top_color : source_color = vec3(0.18, 0.42, 0.78);
uniform vec3 sky_mid_color : source_color = vec3(0.46, 0.70, 0.90);
uniform vec3 sky_horizon_color : source_color = vec3(0.96, 0.90, 0.78);
uniform vec3 ground_bottom_color : source_color = vec3(0.08, 0.22, 0.36);
uniform vec3 ground_horizon_color : source_color = vec3(0.58, 0.74, 0.82);

uniform vec3 sun_halo_color : source_color = vec3(1.00, 0.92, 0.72);
uniform float sun_halo_strength : hint_range(0.0, 2.0) = 0.72;
uniform float horizon_glow_curve : hint_range(0.5, 6.0) = 3.2;

uniform float cloud_wisp_strength : hint_range(0.0, 0.5) = 0.14;
uniform vec3 cloud_wisp_color : source_color = vec3(1.00, 0.96, 0.90);

uniform float night_mix : hint_range(0.0, 1.0) = 0.0;
uniform float storm_mix : hint_range(0.0, 1.0) = 0.0;
uniform float storm_flash : hint_range(0.0, 1.5) = 0.0;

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

float fbm(vec2 p) {
	float v = 0.54 * vnoise(p);
	v += 0.30 * vnoise(p * 2.07 + vec2(3.1, 7.4));
	v += 0.16 * vnoise(p * 4.19 - vec2(5.2, 2.8));
	return v;
}

void sky() {
	vec3 dir = normalize(EYEDIR);
	float y = dir.y;

	vec3 col;
	if (y >= 0.0) {
		// Smooth 3-stop Rayleigh vertical sky gradient: luminous horizon -> cerulean mid -> cobalt zenith
		float horizon_band = pow(1.0 - clamp(y, 0.0, 1.0), horizon_glow_curve);
		float mid_t = smoothstep(0.0, 0.42, y);
		float top_t = smoothstep(0.24, 0.88, y);

		col = mix(sky_horizon_color, sky_mid_color, mid_t);
		col = mix(col, sky_top_color, top_t);
		col = mix(col, sky_horizon_color * 1.05, horizon_band * 0.42);

		// Dramatic storm-black / brooding ink-indigo tempest sky with moody rolling cloud-deck contrast
		if (storm_mix > 0.01) {
			vec3 st_hor = vec3(0.18, 0.22, 0.32);
			vec3 st_mid = vec3(0.07, 0.10, 0.18);
			vec3 st_top = vec3(0.03, 0.04, 0.09);
			vec3 st_col = mix(st_hor, st_mid, mid_t);
			st_col = mix(st_col, st_top, top_t);
			vec2 st_uv = dir.xz / (y + 0.24);
			float st_deck = fbm(st_uv * 1.15 + vec2(TIME * 0.008, -TIME * 0.005));
			st_col *= mix(0.68, 1.22, smoothstep(0.28, 0.78, st_deck));
			// Subtle dramatic golden-amber sunbreak slit low on the horizon
			st_col += vec3(0.32, 0.22, 0.12) * pow(horizon_band, 2.2) * (1.0 - night_mix * 0.85) * 0.45;
			// Electric sheet-lightning glint across the brooding storm sky
			st_col += vec3(0.52, 0.62, 0.92) * storm_flash * smoothstep(0.02, 0.45, y) * (0.45 + 0.55 * st_deck);
			col = mix(col, st_col, storm_mix);
		}

		// Subtle Mie solar aureole & soft painterly sun disc
		if (LIGHT0_ENABLED) {
			vec3 sun_dir = normalize(LIGHT0_DIRECTION);
			float sun_cos = max(dot(dir, sun_dir), 0.0);
			float mie_wide = pow(sun_cos, 6.0) * 0.32;
			float mie_core = pow(sun_cos, 48.0) * 0.65;
			float sun_disc = smoothstep(0.9985, 0.9996, sun_cos) * 1.45;
			float horizon_boost = 0.65 + 0.55 * horizon_band;
			col += sun_halo_color * (mie_wide + mie_core + sun_disc) * sun_halo_strength * horizon_boost * (1.0 - night_mix * 0.72);
		}

		// Delicate painterly watercolor high-altitude cirrus wisps
		if (cloud_wisp_strength > 0.005) {
			vec2 sky_uv = dir.xz / (y + 0.18);
			float wisp_a = fbm(sky_uv * vec2(0.85, 1.65) + vec2(TIME * 0.006, 0.0));
			float wisp_b = fbm(sky_uv * vec2(1.90, 3.10) - vec2(TIME * 0.004, 1.7));
			float wisp = smoothstep(0.46, 0.80, wisp_a * 0.68 + wisp_b * 0.32);
			float alt_mask = smoothstep(0.02, 0.16, y) * (1.0 - smoothstep(0.48, 0.86, y));
			col = mix(col, cloud_wisp_color, wisp * alt_mask * cloud_wisp_strength);
		}

		// Night Milky Way dust ribbon & fine background starlight
		if (night_mix > 0.02) {
			float gal_coord = dir.x * 0.62 + dir.y * 0.52 - dir.z * 0.58;
			float mw_band = exp(-gal_coord * gal_coord * 14.0);
			vec2 mw_uv = vec2(atan(dir.z, dir.x) * 3.2, y * 5.0);
			float mw_dust = fbm(mw_uv * 2.4);
			vec3 mw_col = vec3(0.24, 0.32, 0.56) * mw_band * smoothstep(0.32, 0.78, mw_dust) * smoothstep(0.04, 0.22, y);
			col += mw_col * night_mix * 0.75;

			vec2 star_cell = floor(vec2(atan(dir.z, dir.x) * 95.0, asin(clamp(y, 0.0, 1.0)) * 95.0));
			float star_rnd = hash21(star_cell);
			if (star_rnd > 0.992) {
				float twinkle = 0.72 + 0.28 * sin(TIME * 2.4 + star_rnd * 140.0);
				col += vec3(0.86, 0.92, 1.00) * twinkle * smoothstep(0.06, 0.20, y) * night_mix * 0.95;
			}
		}
	} else {
		// Smooth ground/ocean reflection below horizon
		float g_t = pow(clamp(-y, 0.0, 1.0), 0.58);
		vec3 gh = mix(ground_horizon_color, vec3(0.14, 0.18, 0.28), storm_mix * 0.85);
		vec3 gb = mix(ground_bottom_color, vec3(0.04, 0.07, 0.14), storm_mix * 0.85);
		vec3 sh = mix(sky_horizon_color, vec3(0.18, 0.22, 0.32), storm_mix * 0.85);
		col = mix(gh, gb, g_t);
		float seam_glow = exp(y * 18.0);
		col = mix(col, sh, seam_glow * 0.45);
	}

	COLOR = col;
}
