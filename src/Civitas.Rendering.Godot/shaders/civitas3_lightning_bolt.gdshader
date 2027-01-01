shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas 3 — AAA Dual-Layer Fractal Plasma Lightning Shader
// UV.x = 0..1 across ribbon width (0.5 = razor-sharp white-hot core, edges = electric cyan-violet plasma halo!)
// UV.y = 0..1 along bolt from cloud belly (0.0) to ground strike (1.0)

uniform vec3 core_color : source_color = vec3(1.00, 0.99, 1.00);
uniform vec3 halo_color : source_color = vec3(0.32, 0.72, 1.00);
uniform vec3 outer_violet : source_color = vec3(0.46, 0.30, 1.00);
uniform float intensity : hint_range(0.0, 12.0) = 6.5;

void fragment() {
	float d = abs(UV.x - 0.5) * 2.0; // 0 at center, 1 at outer halo edge
	// Crisp incandescent plasma core + wide electric sapphire-violet ionization glow
	float core = exp(-d * d * 28.0);
	float mid_halo = exp(-d * d * 5.2);
	float soft_aura = pow(max(1.0 - d, 0.0), 2.2) * 0.45;

	// Subtle electric crackle flicker along the bolt length
	float crackle = 0.85 + 0.15 * sin(UV.y * 42.0 - TIME * 85.0);
	float tip_fade = smoothstep(0.0, 0.04, UV.y) * smoothstep(1.0, 0.92, UV.y);

	vec3 col = outer_violet * soft_aura + halo_color * mid_halo * 1.45 + core_color * core * 2.6;
	float alpha = clamp((core + mid_halo * 0.75 + soft_aura * 0.4) * tip_fade, 0.0, 1.0);
	if (alpha < 0.01) {
		discard;
	}
	ALBEDO = col * intensity * crackle;
	ALPHA = alpha;
}
