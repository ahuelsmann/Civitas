shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Civitas #125 — GalCiv IV 3D Space Resource Luminous Vortex / Nebula Shader
// Drives pulsing violet-magenta Antimatter Cloud vortices and golden Promethion Nebula pockets.

uniform vec3 inner_color : source_color = vec3(1.0, 0.48, 0.96);
uniform vec3 outer_color : source_color = vec3(0.46, 0.14, 0.92);
uniform float swirl_speed = 1.25;
uniform float intensity : hint_range(0.0, 3.0) = 1.65;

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

void fragment() {
	vec2 d = UV - vec2(0.5);
	float r = length(d) * 2.0;
	if (r > 1.0) {
		discard;
	}
	float ang = atan(d.y, d.x);
	float spiral = sin(ang * 3.0 - r * 7.5 + TIME * swirl_speed * 2.2) * 0.5 + 0.5;
	float n = vnoise(vec2(ang * 2.0 + TIME * 0.4, r * 5.0 - TIME * 0.8));
	float core = exp(-r * r * 5.5);
	float arms = (1.0 - smoothstep(0.18, 0.98, r)) * (0.45 + 0.55 * spiral) * (0.65 + 0.35 * n);
	float pulse = 0.86 + 0.14 * sin(TIME * 2.6);

	vec3 col = mix(outer_color, inner_color, clamp(core * 0.85 + spiral * 0.35, 0.0, 1.0));
	float alpha = clamp((core * 1.15 + arms * 0.85) * pulse, 0.0, 1.0);
	ALBEDO = col * alpha * intensity;
	ALPHA = alpha;
}
