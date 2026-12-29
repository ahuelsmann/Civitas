shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D linen_normal_tex : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform float hex_radius = 3.85;
uniform float step_height = 0.45;
uniform float major_contour_step = 1.35; // Warm-gold cartographic inlay every 3rd terrace step

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec4 v_col;

// Exact analytical pointy-top hex boundary distance matching Blender HEX_CENTERS
float hex_edge_dist(vec2 p, float R) {
    float s3 = 1.7320508;
    float dx = s3 * R;
    float dz = 1.5 * R;
    float row_f = round(p.y / dz);
    float best_edge = 1e6;
    for (int dr = -1; dr <= 1; dr++) {
        float row = row_f + float(dr);
        float x_off = (mod(abs(row + 2.0), 2.0) > 0.5) ? (0.5 * dx) : 0.0;
        float col_f = round((p.x + 0.25 * dx - x_off) / dx);
        for (int dc = -1; dc <= 1; dc++) {
            float col = col_f + float(dc);
            vec2 ctr = vec2(col * dx + x_off - 0.25 * dx, row * dz);
            vec2 q = abs(p - ctr);
            float d1 = q.x - 0.5 * s3 * R;
            float d2 = (0.5 * q.x + 0.8660254 * q.y) - 0.5 * s3 * R;
            float sd = max(d1, d2);
            best_edge = min(best_edge, abs(sd));
        }
    }
    return best_edge;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    v_col = COLOR;
}

void fragment() {
    float wy = v_world_pos.y;
    vec3 wn = normalize(v_world_normal);
    float slope = 1.0 - clamp(wn.y, 0.0, 1.0);
    // Analytically safe wetness near water & riverbed
    float wet = clamp(1.0 - smoothstep(0.18, 0.72, wy), 0.0, 1.0);

    // 1. Tactile Matte Mineral & Archival Linen-Paper Micro-Texture
    vec2 uv_top = v_world_pos.xz * 1.25;
    vec2 uv_fine = v_world_pos.xz * 5.2;
    vec3 n_tex1 = texture(linen_normal_tex, uv_top).rgb * 2.0 - 1.0;
    vec3 n_tex2 = texture(linen_normal_tex, uv_fine).rgb * 2.0 - 1.0;
    vec3 micro_n = normalize(vec3((n_tex1.xy * 0.45 + n_tex2.xy * 0.35), 1.0));
    NORMAL_MAP = micro_n * 0.5 + 0.5;
    NORMAL_MAP_DEPTH = 0.72;

    float paper_grain = (n_tex1.x * 0.5 + n_tex2.y * 0.5) * 0.038;

    // 2. Rich Archival Museum Hypsometric Cartographic Palette (True Linear-Space Values!)
    vec3 col_seabed   = vec3(0.14, 0.17, 0.13); // Submerged mineral silt & pebbles
    vec3 col_shore    = vec3(0.42, 0.34, 0.21); // Warm archival parchment limestone sand
    vec3 col_meadow   = vec3(0.13, 0.23, 0.09); // Rich velvety sage-emerald meadow
    vec3 col_upland   = vec3(0.24, 0.24, 0.10); // Warm olive-ochre highland terrace
    vec3 col_plateau  = vec3(0.21, 0.18, 0.13); // Carved warm mineral sandstone plateau
    vec3 col_alpine   = vec3(0.11, 0.12, 0.15); // Deep carved slate escarpment
    vec3 col_snow     = vec3(0.82, 0.80, 0.75); // Matte alabaster snow

    vec3 base_col = col_seabed;
    base_col = mix(base_col, col_shore,   smoothstep(-0.42, 0.32, wy));
    base_col = mix(base_col, col_meadow,  smoothstep( 0.30, 0.92, wy));
    base_col = mix(base_col, col_upland,  smoothstep( 1.75, 2.95, wy));
    base_col = mix(base_col, col_plateau, smoothstep( 3.05, 4.35, wy));
    base_col = mix(base_col, col_alpine,  smoothstep( 4.25, 5.45, wy));

    // Exposed carved stratified mineral rock on steep risers & cliffs
    float rock_mask = smoothstep(0.22, 0.56, slope);
    vec3 col_riser = mix(vec3(0.18, 0.14, 0.095), col_alpine, smoothstep(1.8, 4.6, wy));
    base_col = mix(base_col, col_riser, rock_mask * 0.78);

    // Crisp micro-beveled 0.45 m contour terrace step shading (recessed shadow + beveled lip catchlight)
    float step_phase = fract(wy / step_height);
    float lip_hi = smoothstep(0.84, 0.96, step_phase) * (1.0 - smoothstep(0.96, 1.0, step_phase));
    float riser_ao = smoothstep(0.0, 0.18, step_phase);
    base_col *= mix(0.76, 1.0, riser_ao);
    base_col += vec3(0.045, 0.040, 0.028) * lip_hi * (1.0 - wet);

    // Matte alabaster snow ONLY on high northern alpine crests!
    float snow_mask = smoothstep(5.65, 6.85, wy + wn.y * 0.35) * (1.0 - smoothstep(0.50, 0.82, slope));
    base_col = mix(base_col, col_snow, snow_mask);

    // Riverbank & shoreline wet-mineral darkening
    base_col = mix(base_col, base_col * vec3(0.62, 0.68, 0.62), wet * 0.62);
    base_col += paper_grain;

    // 3. Gleaming Warm-Gold Cartographic Contour Lines on Major Elevation Tiers (every 1.35 m)
    float major_mod = abs(fract((wy + 0.02) / major_contour_step + 0.5) - 0.5) * major_contour_step;
    float fw_y = max(fwidth(wy), 0.008);
    float gold_line = 1.0 - smoothstep(0.020, 0.020 + fw_y * 1.4, major_mod);
    gold_line *= smoothstep(0.45, 0.85, wy) * (1.0 - snow_mask * 0.65);

    // Delicate dark-umber archival ink contour hairline at every 0.45 m step
    float minor_mod = abs(fract((wy + 0.01) / step_height + 0.5) - 0.5) * step_height;
    float minor_line = (1.0 - smoothstep(0.009, 0.009 + fw_y * 1.2, minor_mod)) * 0.32 * (1.0 - gold_line);
    minor_line *= smoothstep(0.20, 0.55, wy);

    // 4. Subtle Engraved Hex Boundaries (Cartographic hairline groove)
    float h_edge = hex_edge_dist(v_world_pos.xz, hex_radius);
    float fw_xz = max(length(fwidth(v_world_pos.xz)), 0.006);
    float hex_groove = 1.0 - smoothstep(0.022, 0.022 + fw_xz * 1.5, h_edge);
    hex_groove *= smoothstep(0.05, 0.35, wy);

    vec3 gold_col = vec3(0.88, 0.70, 0.28);
    vec3 ink_col  = vec3(0.16, 0.13, 0.09);

    base_col = mix(base_col, ink_col, minor_line);
    base_col = mix(base_col, ink_col * 0.80, hex_groove * 0.55);
    base_col = mix(base_col, gold_col, gold_line * 0.92);

    ALBEDO = clamp(base_col, vec3(0.0), vec3(1.0));
    METALLIC = mix(0.0, 0.88, gold_line * 0.92);
    ROUGHNESS = mix(mix(0.86, 0.38, wet * 0.75), 0.22, gold_line * 0.92);
    SPECULAR = mix(0.30, 0.80, gold_line);
}
