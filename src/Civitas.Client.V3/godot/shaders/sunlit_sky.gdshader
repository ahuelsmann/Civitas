shader_type sky;

uniform vec3 zenith_color : source_color = vec3(0.19, 0.46, 0.80);
uniform vec3 mid_sky_color : source_color = vec3(0.47, 0.72, 0.91);
uniform vec3 horizon_color : source_color = vec3(0.87, 0.93, 0.95);
uniform vec3 sun_warm_haze : source_color = vec3(1.0, 0.91, 0.72);
uniform vec3 ground_bounce : source_color = vec3(0.55, 0.68, 0.64);
uniform vec3 sun_disc_color : source_color = vec3(1.0, 0.96, 0.85);

void sky() {
	vec3 dir = normalize(EYEDIR);
	float y = clamp(dir.y, -1.0, 1.0);

	// Crisp Nordic morning sky gradient
	vec3 sky_col = mix(horizon_color, mid_sky_color, smoothstep(0.0, 0.28, max(y, 0.0)));
	sky_col = mix(sky_col, zenith_color, smoothstep(0.22, 0.85, max(y, 0.0)));

	// Soft warm morning glow around the directional sun
	vec3 sun_dir = normalize(LIGHT0_DIRECTION);
	float sun_dot = max(dot(dir, sun_dir), 0.0);
	float sun_halo = pow(sun_dot, 8.0) * 0.35 + pow(sun_dot, 64.0) * 0.45;
	sky_col = mix(sky_col, sun_warm_haze, clamp(sun_halo, 0.0, 0.75));

	// Soft morning sun disc
	float sun_disc = smoothstep(0.9985, 0.9996, sun_dot);
	sky_col += sun_disc_color * sun_disc * 2.2;

	// Below horizon gentle valley bounce
	if (y < 0.0) {
		sky_col = mix(horizon_color, ground_bounce, smoothstep(0.0, -0.35, y));
	}

	COLOR = sky_col;
}
