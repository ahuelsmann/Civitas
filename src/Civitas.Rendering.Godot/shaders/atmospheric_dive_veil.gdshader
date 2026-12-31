shader_type canvas_item;

// Seamless Atmospheric Cloud-Break Transition (Planetary System <-> Surface)
// Soft painterly sunlit mist that blooms gently during orbital dive/ascent
// and parts radially from the center as the planet or continent emerges — ZERO black cut!

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float parting : hint_range(0.0, 1.0) = 0.0; // 0 = diving in, 1 = parting outward from center
uniform vec4 tint_color : source_color = vec4(0.76, 0.89, 0.99, 1.0);
uniform vec4 highlight_color : source_color = vec4(0.98, 0.99, 1.0, 1.0);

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
	float v = 0.0;
	float a = 0.54;
	for (int i = 0; i < 4; i++) {
		v += a * vnoise(p);
		p = p * 2.08 + vec2(3.1, -1.9);
		a *= 0.50;
	}
	return v;
}

void fragment() {
	if (progress <= 0.001) {
		COLOR = vec4(0.0);
	} else {
		vec2 centered = (UV - vec2(0.5)) * vec2(1.77, 1.0);
		float r = length(centered);

		// Soft billowing cloud wisps rushing past during orbital dive
		float zoom_flow = mix(1.6, 0.65, progress);
		vec2 cloud_uv = centered * (2.6 * zoom_flow) + vec2(TIME * 0.14, -TIME * 0.09);
		float cloud = fbm(cloud_uv);
		float wisps = fbm(cloud_uv * 2.1 + vec2(-TIME * 0.22, TIME * 0.11));
		float mist_pattern = mix(cloud, wisps, 0.42);

		// On Phase 1 (diving in): mist blooms softly from center + clouds fill gently
		// On Phase 2 (parting): center opens first so the continent/planet emerges right in focus!
		float radial_mask = mix(
			smoothstep(1.35 - progress * 1.45, 0.0, r * 0.65),
			smoothstep(0.0, 0.85, r + (progress - 0.55) * 1.4),
			parting
		);

		float alpha = progress * clamp(0.68 + mist_pattern * 0.52, 0.0, 1.0);
		alpha = mix(alpha, alpha * clamp(radial_mask + 0.35 * progress, 0.0, 1.0), parting * 0.65);
		// Ensure seamless peak coverage right at the swap instant (progress ~ 1.0)
		alpha = mix(alpha, 0.96, smoothstep(0.84, 1.0, progress));

		vec3 col = mix(tint_color.rgb, highlight_color.rgb, smoothstep(0.32, 0.82, mist_pattern));
		// Subtle sunlit warm glow in the center
		col += vec3(0.10, 0.11, 0.12) * exp(-r * r * 2.4) * progress;

		COLOR = vec4(col, clamp(alpha, 0.0, 0.98));
	}
}
