using Godot;

namespace Civitas.Client;

/// <summary>
/// Godot 4.7.2 Forward+ Vulkan shaders for the Super-Grafik Vertical-Slice Showcase:
/// 2K PolyHaven CC0 splatted/triplanar PBR valley ground, reflective animated boreal river water,
/// and HDR flickering campfire flames.
/// </summary>
internal static class SuperGrafikShowcaseShaders
{
    public static ShaderMaterial CreateNordicTerrainMaterial(
        Texture2D mossAlbedo,
        Texture2D mossNormal,
        Texture2D mossArm,
        Texture2D mudAlbedo,
        Texture2D mudNormal,
        Texture2D mudArm,
        Texture2D cliffAlbedo,
        Texture2D cliffNormal,
        Texture2D cliffArm)
    {
        var shader = new Shader { Code = NordicTerrainShaderCode };
        var mat = new ShaderMaterial { Shader = shader };

        mat.SetShaderParameter("moss_albedo", mossAlbedo);
        mat.SetShaderParameter("moss_normal", mossNormal);
        mat.SetShaderParameter("moss_arm", mossArm);

        mat.SetShaderParameter("mud_albedo", mudAlbedo);
        mat.SetShaderParameter("mud_normal", mudNormal);
        mat.SetShaderParameter("mud_arm", mudArm);

        mat.SetShaderParameter("cliff_albedo", cliffAlbedo);
        mat.SetShaderParameter("cliff_normal", cliffNormal);
        mat.SetShaderParameter("cliff_arm", cliffArm);
        return mat;
    }

    public static ShaderMaterial CreateMossyGraniteMaterial(
        Texture2D cliffAlbedo,
        Texture2D cliffNormal,
        Texture2D cliffArm,
        Texture2D mossAlbedo,
        Texture2D mossNormal)
    {
        var shader = new Shader { Code = MossyGraniteShaderCode };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("cliff_albedo", cliffAlbedo);
        mat.SetShaderParameter("cliff_normal", cliffNormal);
        mat.SetShaderParameter("cliff_arm", cliffArm);
        mat.SetShaderParameter("moss_albedo", mossAlbedo);
        mat.SetShaderParameter("moss_normal", mossNormal);
        return mat;
    }

    public static ShaderMaterial CreateBorealRiverMaterial()
    {
        var shader = new Shader { Code = BorealRiverShaderCode };
        return new ShaderMaterial { Shader = shader };
    }

    public static ShaderMaterial CreateCampfireFlameMaterial()
    {
        var shader = new Shader { Code = CampfireFlameShaderCode };
        return new ShaderMaterial { Shader = shader };
    }

    private const string NordicTerrainShaderCode = """
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D moss_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_arm : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D mud_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mud_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mud_arm : filter_linear_mipmap_anisotropic, repeat_enable;

uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_arm : filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec4 v_splat;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float value_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

vec3 sample_triplanar_color(sampler2D tex, vec3 pos, vec3 blend, float scale) {
    vec3 cx = texture(tex, pos.zy * scale).rgb;
    vec3 cy = texture(tex, pos.xz * scale).rgb;
    vec3 cz = texture(tex, pos.xy * scale).rgb;
    return cx * blend.x + cy * blend.y + cz * blend.z;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    v_splat = COLOR;
}

void fragment() {
    vec2 uv_moss = v_world_pos.xz * 0.24;
    vec2 uv_mud = v_world_pos.xz * 0.30;

    // Macro organic variation to eliminate any visible tiling
    float macro_n = value_noise(v_world_pos.xz * 0.14) * 0.65 + value_noise(v_world_pos.xz * 0.37) * 0.35;
    float micro_n = value_noise(v_world_pos.xz * 1.15);

    vec3 tri_blend = pow(abs(v_world_normal), vec3(4.0));
    tri_blend /= max(tri_blend.x + tri_blend.y + tri_blend.z, 0.0001);

    // 1. Damp Nordic forest floor / moss
    vec3 col_moss = texture(moss_albedo, uv_moss).rgb * vec3(0.58, 0.72, 0.50);
    vec3 nrm_moss = texture(moss_normal, uv_moss).rgb;
    vec3 arm_moss = texture(moss_arm, uv_moss).rgb;

    // 2. Worn camp clearing damp mud & fallen twigs
    vec3 col_mud = texture(mud_albedo, uv_mud).rgb * vec3(0.62, 0.55, 0.47);
    vec3 nrm_mud = texture(mud_normal, uv_mud).rgb;
    vec3 arm_mud = texture(mud_arm, uv_mud).rgb;

    // 3. Steep granite cliff rock (triplanar cool dark Nordic slate-granite)
    vec3 col_cliff = sample_triplanar_color(cliff_albedo, v_world_pos, tri_blend, 0.28) * vec3(0.46, 0.52, 0.58);
    vec3 nrm_cliff = sample_triplanar_color(cliff_normal, v_world_pos, tri_blend, 0.28);
    vec3 arm_cliff = sample_triplanar_color(cliff_arm, v_world_pos, tri_blend, 0.28);

    // Blend mud clearing & footpaths over mossy forest floor
    float mud_mask = clamp(v_splat.r + (macro_n - 0.5) * 0.22, 0.0, 1.0);
    mud_mask = smoothstep(0.18, 0.82, mud_mask);

    vec3 base_col = mix(col_moss, col_mud, mud_mask);
    vec3 base_nrm = mix(nrm_moss, nrm_mud, mud_mask);
    vec3 base_arm = mix(arm_moss, arm_mud, mud_mask);

    // Slope-based granite cliff blending (steep slopes reveal chiseled dark granite)
    float slope = 1.0 - clamp(v_world_normal.y, 0.0, 1.0);
    float cliff_mask = smoothstep(0.16, 0.36, slope + (macro_n - 0.5) * 0.08);
    base_col = mix(base_col, col_cliff, cliff_mask);
    base_nrm = mix(base_nrm, nrm_cliff, cliff_mask);
    base_arm = mix(base_arm, arm_cliff, cliff_mask);

    // Subtle Nordic frost / snow patches on upper cool cliff ledges (v_splat.b)
    float frost_mask = smoothstep(0.35, 0.82, v_splat.b + (micro_n - 0.5) * 0.30) * smoothstep(0.68, 0.90, v_world_normal.y);
    base_col = mix(base_col, vec3(0.76, 0.82, 0.88), frost_mask * 0.72);

    // Macro lighting/moisture tint variation
    base_col *= mix(0.84, 1.12, macro_n);

    // Damp shoreline darkening & low-roughness wet mud near boreal river
    float wet_mask = clamp(v_splat.g, 0.0, 1.0);
    base_col *= mix(1.0, 0.52, wet_mask);

    float rough = clamp(mix(base_arm.g, 0.86, 0.20), 0.35, 0.96);
    rough = mix(rough, 0.22, wet_mask * 0.85);
    rough = mix(rough, 0.48, frost_mask * 0.55);

    ALBEDO = base_col;
    NORMAL_MAP = base_nrm;
    NORMAL_MAP_DEPTH = 1.65;
    AO = mix(0.45, 1.0, base_arm.r);
    AO_LIGHT_AFFECT = 0.75;
    ROUGHNESS = rough;
    METALLIC = 0.0;
    SPECULAR = mix(0.38, 0.65, wet_mask);
}
""";

    private const string MossyGraniteShaderCode = """
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_arm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 v_world_pos;
varying vec3 v_world_normal;

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
    vec3 tb = pow(abs(v_world_normal), vec3(4.0));
    tb /= max(tb.x + tb.y + tb.z, 0.0001);

    float s = 0.42;
    vec3 rock_raw = (texture(cliff_albedo, v_world_pos.zy * s).rgb * tb.x +
                     texture(cliff_albedo, v_world_pos.xz * s).rgb * tb.y +
                     texture(cliff_albedo, v_world_pos.xy * s).rgb * tb.z);
    float rock_luma = dot(rock_raw, vec3(0.299, 0.587, 0.114));
    vec3 rock_col = mix(rock_raw, vec3(rock_luma), 0.72) * vec3(0.46, 0.52, 0.59);
    vec3 rock_nrm = (texture(cliff_normal, v_world_pos.zy * s).rgb * tb.x +
                     texture(cliff_normal, v_world_pos.xz * s).rgb * tb.y +
                     texture(cliff_normal, v_world_pos.xy * s).rgb * tb.z);
    vec3 rock_arm = (texture(cliff_arm, v_world_pos.zy * s).rgb * tb.x +
                     texture(cliff_arm, v_world_pos.xz * s).rgb * tb.y +
                     texture(cliff_arm, v_world_pos.xy * s).rgb * tb.z);

    vec3 moss_col = texture(moss_albedo, v_world_pos.xz * 0.45).rgb * vec3(0.48, 0.66, 0.38);
    vec3 moss_nrm = texture(moss_normal, v_world_pos.xz * 0.45).rgb;

    // Moss grows on upward-facing crevices and monolith caps
    float moss_mask = smoothstep(0.48, 0.84, v_world_normal.y);
    ALBEDO = mix(rock_col, moss_col, moss_mask * 0.88);
    NORMAL_MAP = mix(rock_nrm, moss_nrm, moss_mask * 0.75);
    NORMAL_MAP_DEPTH = 1.75;
    AO = mix(0.40, 1.0, rock_arm.r);
    ROUGHNESS = mix(clamp(rock_arm.g, 0.62, 0.92), 0.94, moss_mask);
    METALLIC = 0.0;
}
""";

    private const string BorealRiverShaderCode = """
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

varying vec3 v_world_pos;

float hash21(vec2 p) {
    p = fract(p * vec2(127.1, 311.7));
    p += dot(p, p + 34.5);
    return fract(p.x * p.y);
}

float noise2(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(
        mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
        mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
        f.y
    );
}

float fbm_ripple(vec2 p) {
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 4; i++) {
        v += a * noise2(p);
        p = p * 2.07 + vec2(13.1, 7.7);
        a *= 0.5;
    }
    return v;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float wave = sin(v_world_pos.x * 1.4 + TIME * 1.3) * 0.015 + cos(v_world_pos.z * 2.1 - TIME * 1.0) * 0.012;
    VERTEX.y += wave;
}

void fragment() {
    vec2 flow1 = v_world_pos.xz * 1.35 + vec2(TIME * 0.28, TIME * 0.08);
    vec2 flow2 = v_world_pos.xz * 2.45 + vec2(-TIME * 0.16, TIME * 0.22);

    float eps = 0.08;
    float h0 = fbm_ripple(flow1) * 0.62 + fbm_ripple(flow2) * 0.38;
    float hx = fbm_ripple(flow1 + vec2(eps, 0.0)) * 0.62 + fbm_ripple(flow2 + vec2(eps, 0.0)) * 0.38;
    float hz = fbm_ripple(flow1 + vec2(0.0, eps)) * 0.62 + fbm_ripple(flow2 + vec2(0.0, eps)) * 0.38;

    vec3 ripple_n = normalize(vec3((h0 - hx) * 1.15, 1.0, (h0 - hz) * 1.15));
    NORMAL = normalize((VIEW_MATRIX * vec4(ripple_n, 0.0)).xyz);

    float ndotv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
    float fresnel = pow(1.0 - ndotv, 3.2);

    vec3 deep_water = vec3(0.028, 0.055, 0.082);
    vec3 sky_reflect = vec3(0.24, 0.35, 0.46);
    vec3 shore_foam = vec3(0.42, 0.52, 0.58);

    float crest = smoothstep(0.72, 0.88, h0) * 0.09;
    ALBEDO = mix(deep_water, sky_reflect, clamp(fresnel * 0.76 + 0.08, 0.0, 0.88)) + shore_foam * crest;
    ROUGHNESS = mix(0.14, 0.26, h0);
    METALLIC = 0.04;
    SPECULAR = 0.65;
    ALPHA = mix(0.90, 0.98, fresnel);
}
""";

    private const string CampfireFlameShaderCode = """
shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

float hash21(vec2 p) {
    p = fract(p * vec2(234.34, 435.345));
    p += dot(p, p + 34.23);
    return fract(p.x * p.y);
}

float noise2(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(
        mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
        mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
        f.y
    );
}

void vertex() {
    float sway = sin(TIME * 7.5 + VERTEX.y * 5.0 + VERTEX.x * 3.0) * 0.06 * max(0.0, VERTEX.y);
    VERTEX.x += sway;
    VERTEX.z += cos(TIME * 6.2 + VERTEX.y * 4.0) * 0.04 * max(0.0, VERTEX.y);
}

void fragment() {
    vec2 uv = UV;
    float y_grad = 1.0 - uv.y;
    float n1 = noise2(vec2(uv.x * 4.5, uv.y * 4.0 + TIME * 3.4));
    float n2 = noise2(vec2(uv.x * 9.0 - 1.3, uv.y * 8.0 + TIME * 5.8));
    float turb = n1 * 0.65 + n2 * 0.35;

    float radial = abs(uv.x - 0.5) * 2.0;
    float taper = mix(0.85, 0.10, clamp(y_grad, 0.0, 1.0));
    float shape = smoothstep(taper, taper * 0.18, radial + (turb - 0.5) * 0.38);
    float vertical_fade = smoothstep(0.0, 0.14, y_grad) * smoothstep(1.0, 0.22, y_grad + (turb - 0.5) * 0.28);
    float mask = clamp(shape * vertical_fade, 0.0, 1.0);

    vec3 outer_orange = vec3(1.8, 0.42, 0.04);
    vec3 mid_gold = vec3(3.4, 1.45, 0.22);
    vec3 core_white = vec3(5.2, 3.8, 1.6);

    float core_factor = smoothstep(0.35, 0.85, mask * (1.0 - y_grad * 0.65));
    vec3 col = mix(outer_orange, mid_gold, smoothstep(0.10, 0.65, mask));
    col = mix(col, core_white, core_factor);

    ALBEDO = col;
    ALPHA = mask * 0.92;
}
""";
}
