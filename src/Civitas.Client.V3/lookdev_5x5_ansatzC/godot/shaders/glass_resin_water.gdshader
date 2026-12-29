shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D depth_tex : hint_depth_texture, repeat_disable, filter_linear_mipmap;
uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform vec3 shallow_emerald : source_color = vec3(0.04, 0.44, 0.40);
uniform vec3 deep_turquoise  : source_color = vec3(0.008, 0.13, 0.19);
uniform vec3 foam_alabaster  : source_color = vec3(0.92, 0.94, 0.92);

varying vec3 v_world_pos;
varying vec3 v_world_normal;

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
    // True optical thickness of crystal poured glass-resin water
    float scene_depth_raw = texture(depth_tex, SCREEN_UV).r;
    vec3 ndc_scene = vec3(SCREEN_UV * 2.0 - 1.0, scene_depth_raw);
    vec4 view_scene = INV_PROJECTION_MATRIX * vec4(ndc_scene, 1.0);
    view_scene.xyz /= view_scene.w;
    float linear_scene_depth = -view_scene.z;
    float linear_frag_depth = -VERTEX.z;
    float optical_depth = max(0.0, linear_scene_depth - linear_frag_depth);

    // Detect waterfall cascade purely from surface slope!
    vec3 wn = normalize(v_world_normal);
    float slope = 1.0 - clamp(wn.y, 0.0, 1.0);
    float wf_mask = smoothstep(0.08, 0.28, slope);

    // Delicate carved epoxy-resin surface micro-ripples
    vec2 p = v_world_pos.xz;
    float r1 = sin(p.x * 4.8 + p.y * 6.2) * 0.015;
    float r2 = cos(p.y * 7.6 - p.x * 4.1) * 0.012;
    vec2 refract_off = vec2(r1, r2) * (0.016 + 0.028 * wf_mask);

    // Refracted riverbed & submerged smooth river pebbles!
    vec3 refracted = texture(screen_tex, clamp(SCREEN_UV + refract_off, vec2(0.002), vec2(0.998))).rgb;

    // Beer-Lambert emerald-turquoise glass-resin absorption
    float depth_blend = clamp(optical_depth * 0.95, 0.0, 1.0);
    vec3 resin_tint = mix(shallow_emerald, deep_turquoise, smoothstep(0.08, 0.95, depth_blend));
    float transmit = exp(-optical_depth * 1.45);
    vec3 water_col = mix(resin_tint, refracted * mix(vec3(1.0), shallow_emerald * 1.40, 0.36), clamp(transmit, 0.14, 0.86));

    // Carved whitewater foam ridges ONLY on waterfall cascade & delicate shoreline meniscus
    float shore_foam = (1.0 - smoothstep(0.015, 0.11, optical_depth)) * 0.45;
    float wave_ridge = smoothstep(0.45, 0.90, 0.5 + 0.5 * sin(p.y * 12.0 + p.x * 3.8)) * wf_mask;
    float foam = clamp(max(shore_foam, wf_mask * 0.65 + wave_ridge * 0.55), 0.0, 1.0);
    water_col = mix(water_col, foam_alabaster, foam * 0.85);

    // Crisp museum glass-resin Fresnel reflection
    float fresnel = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.8);
    water_col = mix(water_col, vec3(0.76, 0.88, 0.92), fresnel * 0.45);

    ALBEDO = water_col;
    ROUGHNESS = mix(0.05, 0.38, foam);
    METALLIC = 0.02;
    SPECULAR = 0.92;
    CLEARCOAT = 0.90;
    CLEARCOAT_ROUGHNESS = 0.035;
    ALPHA = clamp(mix(0.78, 0.97, depth_blend * 0.85 + foam * 0.8 + fresnel * 0.35), 0.74, 0.98);
}
