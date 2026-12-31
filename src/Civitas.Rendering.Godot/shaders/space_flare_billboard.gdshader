shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas #114 — Soft Additive Star Flare & Swirling Wormhole Billboard Shader

uniform vec3 flare_color : source_color = vec3(1.0, 0.90, 0.62);
uniform float intensity = 1.8;
uniform bool is_wormhole = false;
uniform float pulse_phase = 0.0;
uniform float pulse_speed = 1.35;

varying vec2 v_uv;

void vertex() {
	// Camera-facing billboard preserving instance scale
	vec3 cam_right = vec3(VIEW_MATRIX[0][0], VIEW_MATRIX[1][0], VIEW_MATRIX[2][0]);
	vec3 cam_up    = vec3(VIEW_MATRIX[0][1], VIEW_MATRIX[1][1], VIEW_MATRIX[2][1]);
	vec3 cam_fwd   = vec3(VIEW_MATRIX[0][2], VIEW_MATRIX[1][2], VIEW_MATRIX[2][2]);
	float sx = length(MODEL_MATRIX[0].xyz);
	float sy = length(MODEL_MATRIX[1].xyz);
	float sz = length(MODEL_MATRIX[2].xyz);
	vec3 world_pos = MODEL_MATRIX[3].xyz + cam_right * VERTEX.x * sx + cam_up * VERTEX.y * sy + cam_fwd * VERTEX.z * sz;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world_pos, 1.0);
	v_uv = (UV - vec2(0.5)) * 2.0;
}

void fragment() {
	vec2 p = v_uv;
	float r = length(p);
	if (r > 1.0) {
		discard;
	}

	if (is_wormhole) {
		// Swirling glowing orange-amber vortex (Master of Orion Wormhole)
		float ang = atan(p.y, p.x);
		float swirl = 0.5 + 0.5 * sin(ang * 4.0 - r * 14.0 + TIME * 2.8);
		float ring = exp(-pow((r - 0.34) * 5.2, 2.0));
		float outer_halo = exp(-r * r * 4.2);
		float core_dark = smoothstep(0.06, 0.22, r);
		vec3 col = mix(vec3(1.0, 0.42, 0.08), vec3(1.0, 0.84, 0.36), swirl * 0.65 + ring * 0.35);
		float glow = (ring * (0.72 + 0.48 * swirl) + outer_halo * 0.55) * core_dark;
		ALBEDO = col * glow * intensity;
		ALPHA = clamp(glow, 0.0, 1.0);
	} else {
		// Gently pulsing radiant star glow + subtly breathing 4-point diffraction cross
		float pulse = 1.0 + 0.16 * sin(TIME * pulse_speed + pulse_phase) + 0.06 * sin(TIME * pulse_speed * 2.13 + pulse_phase * 1.7);
		float spike_len = 3.4 / clamp(pulse, 0.82, 1.24);
		float core = exp(-r * r * (26.0 / pulse));
		float halo = exp(-r * r * (4.8 / pulse));
		float spike_x = exp(-abs(p.y) * 28.0) * exp(-abs(p.x) * spike_len);
		float spike_y = exp(-abs(p.x) * 28.0) * exp(-abs(p.y) * spike_len);
		float flare = (core * 1.45 + halo * 0.64 + (spike_x + spike_y) * (0.48 * pulse)) * pulse;
		vec3 col = mix(flare_color, vec3(1.0, 0.99, 0.96), clamp(core, 0.0, 1.0));
		ALBEDO = col * flare * intensity;
		ALPHA = clamp(flare, 0.0, 1.0);
	}
}
