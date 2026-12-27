shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 primary_color : source_color = vec3(0.18, 0.52, 0.78);
uniform vec3 secondary_color : source_color = vec3(0.34, 0.68, 0.36);
uniform vec3 polar_color : source_color = vec3(0.94, 0.96, 0.99);
uniform vec3 atmosphere_color : source_color = vec3(0.45, 0.78, 1.0);
uniform float atmosphere_strength = 0.65;
uniform float band_strength = 0.0; // >0 for gas giants (Jupiter, Saturn, Uranus, Neptune)
uniform float polar_cap = 0.25;
uniform float seed_offset = 0.0;

varying vec3 v_local_pos;
varying vec3 v_world_pos;

float hash31(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float nx00 = mix(hash31(i), hash31(i + vec3(1.0, 0.0, 0.0)), f.x);
	float nx10 = mix(hash31(i + vec3(0.0, 1.0, 0.0)), hash31(i + vec3(1.0, 1.0, 0.0)), f.x);
	float nx01 = mix(hash31(i + vec3(0.0, 0.0, 1.0)), hash31(i + vec3(1.0, 0.0, 1.0)), f.x);
	float nx11 = mix(hash31(i + vec3(0.0, 1.0, 1.0)), hash31(i + vec3(1.0, 1.0, 1.0)), f.x);
	return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm3(vec3 p) {
	float v = 0.0;
	v += 0.56 * noise3(p);
	v += 0.28 * noise3(p * 2.1 + vec3(4.3, -2.7, 1.9));
	v += 0.16 * noise3(p * 4.3 - vec3(1.2, 5.1, -3.4));
	return v;
}

void vertex() {
	v_local_pos = VERTEX;
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 dir = normalize(v_local_pos);
	vec3 seed_v = vec3(seed_offset * 3.7, seed_offset * 1.9, -seed_offset * 2.3);

	float n = fbm3(dir * 3.8 + seed_v);
	float bands = sin((dir.y * 14.0) + (n * 2.4)) * 0.5 + 0.5;
	float pattern = mix(smoothstep(0.42, 0.62, n), bands, band_strength);

	vec3 col = mix(primary_color, secondary_color, pattern);

	if (polar_cap > 0.01) {
		float lat = abs(dir.y) + (n - 0.5) * 0.16;
		float cap = smoothstep(1.0 - polar_cap, 1.0 - polar_cap * 0.35, lat);
		col = mix(col, polar_color, cap * 0.92);
	}

	// Crisp stylized atmospheric Fresnel rim-light (brighter on sunlit side facing origin)
	float fresnel = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.6);
	vec3 to_sun = normalize(-v_world_pos);
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	float sun_dot = clamp(dot(wn, to_sun) * 0.5 + 0.55, 0.22, 1.0);

	ALBEDO = col;
	EMISSION = (col * 0.18 * sun_dot) + (atmosphere_color * fresnel * atmosphere_strength * (0.45 + 0.55 * sun_dot));
	ROUGHNESS = mix(0.76, 0.42, 1.0 - pattern);
	METALLIC = 0.0;
}
