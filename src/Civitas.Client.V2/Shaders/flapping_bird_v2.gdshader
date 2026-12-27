shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform float flap_speed = 9.5;
uniform float flap_amplitude = 0.52;
uniform float glide_bias = 0.0;
uniform float emission_strength = 0.0;

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float speed_mul = max(INSTANCE_CUSTOM.y, 0.5);
	float wing_dist = abs(VERTEX.x);

	// Smooth organic wing-beat cycle with brief soaring glide pauses
	float wave = sin((TIME * flap_speed * speed_mul) + phase);
	float beat = mix(wave, wave * 0.35 + 0.15, glide_bias);
	VERTEX.y += wing_dist * wing_dist * beat * flap_amplitude;
}

void fragment() {
	ALBEDO = COLOR.rgb;
	if (emission_strength > 0.01) {
		EMISSION = COLOR.rgb * emission_strength;
	}
	ROUGHNESS = 0.68;
	METALLIC = 0.0;
}
