shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D moss_normal_tex : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;

varying vec3 v_world_pos;
varying vec4 v_col;

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_col = COLOR;
}

void fragment() {
    // Velvety miniature flocked-moss micro-normal
    vec2 uv_m = v_world_pos.xz * 2.6 + vec2(v_world_pos.y * 1.9);
    vec3 n_m = texture(moss_normal_tex, uv_m).rgb;
    NORMAL_MAP = n_m;
    NORMAL_MAP_DEPTH = 0.95;

    // Soft velvety sheen on silhouette edges (like real flocked museum diorama foliage)
    float fresnel = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.5);
    vec3 col = v_col.rgb;
    col = mix(col, col * 1.32 + vec3(0.06, 0.07, 0.04), fresnel * 0.38);

    ALBEDO = clamp(col, vec3(0.0), vec3(1.0));
    ROUGHNESS = 0.88;
    METALLIC = 0.0;
    SPECULAR = 0.18;
    BACKLIGHT = col * 0.28;
}
