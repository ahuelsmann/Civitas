shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

// Civitas 3 — Painterly PBR Fusion Nature Prop Shader
// For wildflowers, pink lotus lily pads, cattail reeds & mossy stepping stones
// Uses standard PBR lighting + subtle backlight & optional wind sway so props harmonize 100% with 2K PBR terrain!
uniform vec3 albedo_color : source_color = vec3(0.92, 0.82, 0.30);
uniform vec3 backlight_color : source_color = vec3(0.28, 0.24, 0.10);
uniform float roughness_val : hint_range(0.05, 1.0) = 0.62;
uniform float emission_strength : hint_range(0.0, 1.0) = 0.0;
uniform float wind_strength : hint_range(0.0, 0.15) = 0.0;
uniform float wind_speed = 1.65;

varying vec3 v_world_pos;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	if (wind_strength > 0.0001) {
		float h_w = clamp(VERTEX.y * 1.8, 0.0, 1.0);
		float sway = sin(TIME * wind_speed + wp.x * 1.3 + wp.z * 0.9) * wind_strength * (h_w * h_w);
		VERTEX.x += sway;
		VERTEX.z += sway * 0.55;
	}
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Subtle per-world-position hue/value warmth variation so wildflowers feel organic
	float var = sin(v_world_pos.x * 1.9 + v_world_pos.z * 1.4) * 0.05;
	ALBEDO = clamp(albedo_color * (1.0 + var), vec3(0.02), vec3(0.96));
	ROUGHNESS = roughness_val;
	METALLIC = 0.0;
	SPECULAR = mix(0.42, 0.16, roughness_val);
	BACKLIGHT = backlight_color;
	if (emission_strength > 0.001) {
		EMISSION = albedo_color * emission_strength;
	}
}
