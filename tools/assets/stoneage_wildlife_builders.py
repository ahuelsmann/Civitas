#!/usr/bin/env python3
"""
Sculpted Organic Multi-Polygon Wildlife GLB Builders for Civitas (#73).

Replaces blocky cube-primitive wildlife (especially Desert Spider, Scorpion, Savanna
predators/herds, Forest fauna, and Stone Age megafauna) with organically curved,
tapered limbs, sculpted ellipsoidal torsos/carapaces, and natural silhouettes
compatible with WildlifeShaderFactory GPU vertex animations.
"""

from __future__ import annotations

import math
import numpy as np

from generate_glb_models import GlbMeshBuilder, PbrMaterialSpec, rotation_matrix_euler


def _wmat(name: str, hex_color: str, roughness: float = 0.80) -> PbrMaterialSpec:
    return PbrMaterialSpec(
        name=name,
        hex_color=hex_color,
        metallic=0.0,
        roughness=roughness,
        texture_key=None,
    )


def add_ellipsoid(
    b: GlbMeshBuilder,
    mat_name: str,
    center: tuple[float, float, float],
    radii: tuple[float, float, float],
    lat_seg: int = 6,
    lon_seg: int = 10,
    rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
    taper_z: float = 0.0,
) -> None:
    """Adds a smooth organic multi-polygon ellipsoid (optionally tapered along Z)."""
    c = np.array(center, dtype=np.float64)
    rot = rotation_matrix_euler(*rot_euler)
    rx, ry, rz = radii

    def pt(lx: float, ly: float, lz: float) -> np.ndarray:
        z_norm = lz / max(rz, 1e-4)
        t_scale = max(0.35, 1.0 + taper_z * z_norm)
        return c + rot @ np.array([lx * t_scale, ly * t_scale, lz], dtype=np.float64)

    rings: list[list[np.ndarray]] = []
    for i in range(lat_seg + 1):
        phi = (math.pi * i) / lat_seg
        y = ry * math.cos(phi)
        sr = math.sin(phi)
        ring: list[np.ndarray] = []
        for j in range(lon_seg):
            theta = math.tau * j / lon_seg
            ring.append(pt(rx * sr * math.cos(theta), y, -rz * sr * math.sin(theta)))
        rings.append(ring)

    top_pole = rings[0][0]
    bot_pole = rings[lat_seg][0]
    for i in range(lat_seg):
        for j in range(lon_seg):
            j2 = (j + 1) % lon_seg
            if i == 0:
                b.add_tri(mat_name, top_pole, rings[1][j], rings[1][j2])
            elif i == lat_seg - 1:
                b.add_tri(mat_name, rings[i][j], bot_pole, rings[i][j2])
            else:
                b.add_tri_quad(mat_name, rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2])


def add_limb_chain(
    b: GlbMeshBuilder,
    mat_name: str,
    points: list[tuple[float, float, float]],
    radii: list[float],
    sides: int = 6,
) -> None:
    """Adds a smooth curved multi-segment tapered limb or tail along a polyline."""
    for idx in range(len(points) - 1):
        b.add_prism(
            mat_name,
            points[idx],
            points[idx + 1],
            radii[idx],
            radii[idx + 1],
            sides=sides,
            rot_offset=idx * 0.25,
            cap0=(idx == 0),
            cap1=(idx == len(points) - 2),
        )


def _add_quadruped_legs(
    b: GlbMeshBuilder,
    mat_upper: str,
    mat_lower: str,
    front_x: float,
    back_x: float,
    front_z: float,
    back_z: float,
    hip_y: float,
    r_hip: float,
    r_paw: float,
) -> None:
    for sx in (-1.0, 1.0):
        # Forelegs (slightly bent forward at knee)
        fx = sx * front_x
        add_limb_chain(
            b,
            mat_upper,
            [(fx, hip_y, front_z), (fx * 1.04, hip_y * 0.52, front_z - 0.005), (fx, 0.0, front_z - 0.002)],
            [r_hip, r_hip * 0.76, r_paw],
            sides=6,
        )
        # Hindlegs (muscular thigh sweeping back at hock)
        bx = sx * back_x
        add_limb_chain(
            b,
            mat_lower,
            [(bx, hip_y, back_z), (bx * 1.05, hip_y * 0.54, back_z + 0.008), (bx, 0.0, back_z + 0.002)],
            [r_hip * 1.10, r_hip * 0.74, r_paw],
            sides=6,
        )


def build_stoneage_wildlife_pack() -> dict[str, GlbMeshBuilder]:
    """Pack 5: Sculpted organic multi-polygon wildlife for Stone Age & Antiquity biomes."""
    meshes: dict[str, GlbMeshBuilder] = {}

    # 1. Desert Spider (sculpted prosoma + banded abdomen + pedipalps + 8 multi-jointed curved legs)
    b = GlbMeshBuilder("wildlife_desert_spider")
    b.register_material(_wmat("spider_carapace", "#8B643D", 0.72))
    b.register_material(_wmat("spider_abdomen", "#A67C4E", 0.76))
    b.register_material(_wmat("spider_leg", "#4E3720", 0.74))
    b.register_material(_wmat("spider_fang", "#2A1C10", 0.52))
    # Oval striped abdomen (+Z) & cephalothorax (-Z)
    add_ellipsoid(b, "spider_abdomen", (0.0, 0.025, 0.024), (0.023, 0.018, 0.028), lat_seg=6, lon_seg=10, rot_euler=(0.14, 0.0, 0.0), taper_z=-0.22)
    add_ellipsoid(b, "spider_carapace", (0.0, 0.022, -0.015), (0.016, 0.013, 0.017), lat_seg=5, lon_seg=9)
    # Pedipalps & chelicerae
    for sx in (-1.0, 1.0):
        add_limb_chain(b, "spider_fang", [(sx * 0.008, 0.019, -0.028), (sx * 0.015, 0.015, -0.038), (sx * 0.011, 0.010, -0.042)], [0.0042, 0.0030, 0.0018], sides=5)
    # 8 arched multi-jointed spider legs (elevated femur knee -> steep tibia -> ground tarsus)
    leg_specs = [
        (-0.020, -0.042, 0.038, 0.062),
        (-0.008, -0.016, 0.046, 0.072),
        (0.004, 0.016, 0.044, 0.070),
        (0.016, 0.044, 0.036, 0.060),
    ]
    for z_root, z_tip, x_knee, x_foot in leg_specs:
        for sx in (-1.0, 1.0):
            add_limb_chain(
                b,
                "spider_leg",
                [
                    (sx * 0.013, 0.021, z_root),
                    (sx * x_knee, 0.037, (z_root + z_tip) * 0.5),
                    (sx * (x_knee + x_foot) * 0.52, 0.020, z_tip * 0.88),
                    (sx * x_foot, 0.001, z_tip),
                ],
                [0.0044, 0.0036, 0.0026, 0.0015],
                sides=5,
            )
    meshes["wildlife_desert_spider"] = b

    # 2. Desert Scorpion (segmented prosoma + 6 curved legs + twin pincers + 5-segment arched stinger tail)
    b = GlbMeshBuilder("wildlife_scorpion")
    b.register_material(_wmat("scorp_shell", "#8F5424", 0.64))
    b.register_material(_wmat("scorp_dark", "#5B3212", 0.68))
    b.register_material(_wmat("scorp_stinger", "#C87628", 0.50))
    add_ellipsoid(b, "scorp_shell", (0.0, 0.020, -0.004), (0.025, 0.012, 0.038), lat_seg=5, lon_seg=10, taper_z=0.18)
    for sx in (-1.0, 1.0):
        # Curved pedipalp arm + open pincer chela
        add_limb_chain(b, "scorp_shell", [(sx * 0.018, 0.020, -0.026), (sx * 0.034, 0.022, -0.042), (sx * 0.028, 0.022, -0.056)], [0.006, 0.007, 0.005], sides=6)
        add_ellipsoid(b, "scorp_dark", (sx * 0.027, 0.022, -0.062), (0.009, 0.007, 0.014), lat_seg=4, lon_seg=8)
        for z_off in (-0.016, 0.0, 0.016):
            add_limb_chain(
                b,
                "scorp_dark",
                [(sx * 0.020, 0.018, z_off), (sx * 0.042, 0.024, z_off * 1.15), (sx * 0.056, 0.001, z_off * 1.35)],
                [0.004, 0.003, 0.0018],
                sides=5,
            )
    # Curved 5-segment metasoma tail + venomous telson tip
    add_limb_chain(
        b,
        "scorp_shell",
        [(0.0, 0.022, 0.030), (0.0, 0.038, 0.048), (0.0, 0.060, 0.044), (0.0, 0.075, 0.026), (0.0, 0.072, 0.008)],
        [0.011, 0.009, 0.008, 0.007, 0.005],
        sides=7,
    )
    b.add_prism("scorp_stinger", (0.0, 0.072, 0.008), (0.0, 0.062, -0.008), 0.0055, 0.0012, sides=6)
    meshes["wildlife_scorpion"] = b

    # 3. Lion & 4. Sabertooth Tiger
    for name, coat_hex, dark_hex, is_saber in [
        ("wildlife_lion", "#C99648", "#6B411C", False),
        ("wildlife_sabertooth_tiger", "#BE853E", "#5A381B", True),
    ]:
        b = GlbMeshBuilder(name)
        b.register_material(_wmat("coat", coat_hex, 0.84))
        b.register_material(_wmat("dark", dark_hex, 0.86))
        b.register_material(_wmat("fang", "#F2EAD8", 0.55))
        _add_quadruped_legs(b, "coat", "dark", 0.024, 0.022, -0.034, 0.038, 0.044, 0.011, 0.0075)
        add_ellipsoid(b, "coat", (0.0, 0.060, 0.004), (0.028, 0.024, 0.056), lat_seg=6, lon_seg=10, taper_z=0.14)
        add_limb_chain(b, "dark", [(0.0, 0.064, 0.054), (0.0, 0.054, 0.078), (0.0, 0.062, 0.095)], [0.006, 0.005, 0.007], sides=6)
        if is_saber:
            add_ellipsoid(b, "coat", (0.0, 0.074, -0.058), (0.023, 0.020, 0.026), lat_seg=5, lon_seg=10, taper_z=-0.16)
            add_ellipsoid(b, "dark", (0.0, 0.078, -0.004), (0.029, 0.016, 0.022), lat_seg=4, lon_seg=8)
            for sx in (-1.0, 1.0):
                b.add_prism("fang", (sx * 0.012, 0.064, -0.076), (sx * 0.012, 0.032, -0.080), 0.0045, 0.0012, sides=5)
        else:
            add_ellipsoid(b, "dark", (0.0, 0.073, -0.046), (0.035, 0.032, 0.026), lat_seg=5, lon_seg=10)
            add_ellipsoid(b, "coat", (0.0, 0.074, -0.068), (0.022, 0.019, 0.022), lat_seg=5, lon_seg=9)
        meshes[name] = b

    # 5. Gazelle, 6. Deer, 7. Reindeer
    for name, coat_hex, dark_hex, antler_style in [
        ("wildlife_gazelle", "#C69D63", "#4F3B27", "horns"),
        ("wildlife_deer", "#925E39", "#D8CBB0", "antlers"),
        ("wildlife_reindeer", "#7B5B44", "#DDD3BE", "antlers"),
    ]:
        b = GlbMeshBuilder(name)
        b.register_material(_wmat("coat", coat_hex, 0.84))
        b.register_material(_wmat("accent", dark_hex, 0.78))
        _add_quadruped_legs(b, "coat", "coat", 0.017, 0.017, -0.028, 0.030, 0.046, 0.0085, 0.005)
        add_ellipsoid(b, "coat", (0.0, 0.058, 0.002), (0.023, 0.020, 0.048), lat_seg=5, lon_seg=10)
        add_limb_chain(b, "coat", [(0.0, 0.068, -0.036), (0.0, 0.094, -0.048)], [0.014, 0.011], sides=7)
        add_ellipsoid(b, "coat", (0.0, 0.100, -0.058), (0.014, 0.013, 0.020), lat_seg=5, lon_seg=8, taper_z=-0.22)
        for sx in (-1.0, 1.0):
            if antler_style == "horns":
                add_limb_chain(b, "accent", [(sx * 0.008, 0.110, -0.052), (sx * 0.012, 0.128, -0.038), (sx * 0.011, 0.140, -0.028)], [0.004, 0.003, 0.0014], sides=5)
            else:
                add_limb_chain(b, "accent", [(sx * 0.008, 0.110, -0.052), (sx * 0.020, 0.130, -0.046), (sx * 0.026, 0.148, -0.054)], [0.0045, 0.0032, 0.0016], sides=5)
                add_limb_chain(b, "accent", [(sx * 0.018, 0.128, -0.047), (sx * 0.032, 0.136, -0.040)], [0.003, 0.0014], sides=5)
        meshes[name] = b

    # 8. Mammoth & 9. Elephant
    for name, top_hex, side_hex, is_mammoth in [
        ("wildlife_mammoth", "#6B4832", "#472E1F", True),
        ("wildlife_elephant", "#767C83", "#565C63", False),
    ]:
        b = GlbMeshBuilder(name)
        b.register_material(_wmat("body", top_hex, 0.88))
        b.register_material(_wmat("shade", side_hex, 0.90))
        b.register_material(_wmat("tusk", "#EFE7D2", 0.55))
        _add_quadruped_legs(b, "shade", "shade", 0.038, 0.036, -0.042, 0.044, 0.056, 0.017, 0.014)
        add_ellipsoid(b, "body", (0.0, 0.088, 0.004), (0.054, 0.044, 0.074), lat_seg=6, lon_seg=12)
        if is_mammoth:
            add_ellipsoid(b, "body", (0.0, 0.118, -0.024), (0.044, 0.028, 0.042), lat_seg=5, lon_seg=10)
        else:
            for sx in (-1.0, 1.0):
                add_ellipsoid(b, "shade", (sx * 0.042, 0.104, -0.064), (0.010, 0.028, 0.024), lat_seg=4, lon_seg=8, rot_euler=(0.0, sx * 0.35, 0.0))
        add_ellipsoid(b, "body", (0.0, 0.104, -0.076), (0.036, 0.034, 0.034), lat_seg=5, lon_seg=10)
        # Curved articulated trunk
        add_limb_chain(b, "body", [(0.0, 0.092, -0.104), (0.0, 0.056, -0.116), (0.0, 0.028, -0.128), (0.0, 0.036, -0.142)], [0.014, 0.011, 0.009, 0.007], sides=7)
        # Sweeping ivory tusks
        tusk_len = 1.0 if is_mammoth else 0.72
        for sx in (-1.0, 1.0):
            add_limb_chain(
                b,
                "tusk",
                [(sx * 0.024, 0.076, -0.098), (sx * 0.034, 0.064, -0.098 - 0.035 * tusk_len), (sx * 0.036, 0.086 * tusk_len + 0.01, -0.098 - 0.058 * tusk_len)],
                [0.008, 0.006, 0.002],
                sides=6,
            )
        meshes[name] = b

    # 10. Camel
    b = GlbMeshBuilder("wildlife_camel")
    b.register_material(_wmat("coat", "#C9A36B", 0.86))
    b.register_material(_wmat("shade", "#9C7947", 0.88))
    _add_quadruped_legs(b, "coat", "shade", 0.019, 0.019, -0.034, 0.034, 0.054, 0.0085, 0.006)
    add_ellipsoid(b, "coat", (0.0, 0.068, 0.002), (0.025, 0.023, 0.048), lat_seg=5, lon_seg=10)
    add_ellipsoid(b, "shade", (0.0, 0.098, 0.004), (0.019, 0.020, 0.024), lat_seg=5, lon_seg=8)
    add_limb_chain(b, "coat", [(0.0, 0.068, -0.040), (0.0, 0.090, -0.056), (0.0, 0.112, -0.062)], [0.013, 0.011, 0.010], sides=7)
    add_ellipsoid(b, "coat", (0.0, 0.116, -0.074), (0.014, 0.012, 0.020), lat_seg=4, lon_seg=8, taper_z=-0.2)
    meshes["wildlife_camel"] = b

    # 11. Polar Bear
    b = GlbMeshBuilder("wildlife_polar_bear")
    b.register_material(_wmat("fur", "#E6EDF4", 0.88))
    b.register_material(_wmat("shade", "#C2CCD8", 0.88))
    b.register_material(_wmat("nose", "#232A34", 0.55))
    _add_quadruped_legs(b, "fur", "shade", 0.026, 0.026, -0.036, 0.038, 0.044, 0.014, 0.011)
    add_ellipsoid(b, "fur", (0.0, 0.064, 0.004), (0.038, 0.030, 0.058), lat_seg=5, lon_seg=10)
    add_ellipsoid(b, "fur", (0.0, 0.072, -0.064), (0.024, 0.022, 0.026), lat_seg=5, lon_seg=9, taper_z=-0.2)
    add_ellipsoid(b, "nose", (0.0, 0.068, -0.090), (0.007, 0.006, 0.007), lat_seg=3, lon_seg=6)
    meshes["wildlife_polar_bear"] = b

    # 12. Penguin
    b = GlbMeshBuilder("wildlife_penguin")
    b.register_material(_wmat("back", "#202833", 0.72))
    b.register_material(_wmat("belly", "#E2E8F0", 0.80))
    b.register_material(_wmat("beak", "#DC8432", 0.65))
    add_ellipsoid(b, "back", (0.0, 0.034, 0.004), (0.018, 0.032, 0.016), lat_seg=5, lon_seg=9)
    add_ellipsoid(b, "belly", (0.0, 0.030, -0.006), (0.014, 0.024, 0.010), lat_seg=5, lon_seg=8)
    add_ellipsoid(b, "back", (0.0, 0.064, 0.0), (0.013, 0.012, 0.013), lat_seg=4, lon_seg=8)
    b.add_prism("beak", (0.0, 0.063, -0.010), (0.0, 0.060, -0.026), 0.005, 0.0012, sides=5)
    for sx in (-1.0, 1.0):
        add_ellipsoid(b, "back", (sx * 0.018, 0.032, 0.0), (0.004, 0.018, 0.009), lat_seg=4, lon_seg=6, rot_euler=(0.0, 0.0, -sx * 0.22))
    meshes["wildlife_penguin"] = b

    # 13. Jungle Monkey
    b = GlbMeshBuilder("wildlife_jungle_monkey")
    b.register_material(_wmat("fur", "#7C5231", 0.86))
    b.register_material(_wmat("face", "#C29C74", 0.80))
    add_ellipsoid(b, "fur", (0.0, 0.044, 0.004), (0.018, 0.022, 0.024), lat_seg=5, lon_seg=9)
    add_ellipsoid(b, "fur", (0.0, 0.072, -0.008), (0.014, 0.013, 0.015), lat_seg=5, lon_seg=8)
    add_ellipsoid(b, "face", (0.0, 0.070, -0.018), (0.009, 0.009, 0.008), lat_seg=4, lon_seg=7)
    for sx in (-1.0, 1.0):
        add_limb_chain(b, "fur", [(sx * 0.014, 0.052, -0.002), (sx * 0.020, 0.028, -0.008), (sx * 0.016, 0.002, -0.008)], [0.006, 0.005, 0.004], sides=5)
        add_limb_chain(b, "fur", [(sx * 0.012, 0.028, 0.014), (sx * 0.014, 0.002, 0.018)], [0.006, 0.0045], sides=5)
    add_limb_chain(b, "fur", [(0.0, 0.038, 0.024), (0.004, 0.068, 0.042), (-0.004, 0.096, 0.034), (0.0, 0.112, 0.018)], [0.0045, 0.004, 0.0035, 0.0025], sides=5)
    meshes["wildlife_jungle_monkey"] = b

    # 14. Jungle Snake (smooth sinusoidal S-curve body along Z for slither vertex shader)
    b = GlbMeshBuilder("wildlife_jungle_snake")
    b.register_material(_wmat("scale_a", "#4A7F3E", 0.65))
    b.register_material(_wmat("scale_b", "#8CA844", 0.65))
    pts = []
    rads = []
    segs = 10
    for i in range(segs + 1):
        t = i / segs
        z = -0.068 + t * 0.140
        x = math.sin(t * math.tau * 1.15) * 0.022
        y = 0.010 + (0.006 if i == 0 else 0.0)
        pts.append((x, y, z))
        rads.append(0.011 if i == 0 else max(0.0025, 0.010 * (1.0 - t * 0.72)))
    add_limb_chain(b, "scale_a", pts, rads, sides=7)
    add_ellipsoid(b, "scale_b", (pts[0][0], pts[0][1] + 0.003, pts[0][2] - 0.006), (0.012, 0.008, 0.015), lat_seg=4, lon_seg=8, taper_z=-0.2)
    meshes["wildlife_jungle_snake"] = b

    # 15. Soaring Bird (streamlined fuselage + cambered swept feathered wings along +-X)
    b = GlbMeshBuilder("wildlife_soaring_bird")
    b.register_material(_wmat("bird_body", "#2B3644", 0.76))
    b.register_material(_wmat("bird_wing", "#4B596C", 0.78))
    b.register_material(_wmat("bird_tip", "#94A2B2", 0.78))
    add_ellipsoid(b, "bird_body", (0.0, 0.0, 0.0), (0.017, 0.014, 0.058), lat_seg=5, lon_seg=9, taper_z=-0.24)
    # Tail fan
    b.add_tri("bird_wing", np.array([0.0, 0.002, 0.020]), np.array([-0.032, 0.006, 0.076]), np.array([0.032, 0.006, 0.076]))
    b.add_tri("bird_wing", np.array([0.0, 0.002, 0.020]), np.array([0.032, 0.006, 0.076]), np.array([-0.032, 0.006, 0.076]))
    # Swept cambered left & right wings extending along +-X (matched to SoaringBirdShaderSource)
    for sx in (-1.0, 1.0):
        w0f = np.array([sx * 0.014, 0.004, -0.026])
        w0b = np.array([sx * 0.014, 0.004, 0.028])
        w1f = np.array([sx * 0.095, 0.012, -0.020])
        w1b = np.array([sx * 0.095, 0.010, 0.026])
        w2f = np.array([sx * 0.165, 0.010, -0.004])
        w2b = np.array([sx * 0.175, 0.014, 0.030])
        if sx < 0:
            b.add_tri_quad("bird_wing", w0f, w1f, w1b, w0b)
            b.add_tri_quad("bird_tip", w1f, w2f, w2b, w1b)
            b.add_tri_quad("bird_wing", w0f, w0b, w1b, w1f)
            b.add_tri_quad("bird_tip", w1f, w1b, w2b, w2f)
        else:
            b.add_tri_quad("bird_wing", w0f, w0b, w1b, w1f)
            b.add_tri_quad("bird_tip", w1f, w1b, w2b, w2f)
            b.add_tri_quad("bird_wing", w0f, w1f, w1b, w0b)
            b.add_tri_quad("bird_tip", w1f, w2f, w2b, w1b)
    meshes["wildlife_soaring_bird"] = b

    # --- ResourceLandmarkController (+X facing) sculpted organic animals & marine life ---
    def _add_x_legs(b_m: GlbMeshBuilder, mat_name: str, leg_x: float, leg_z: float, hip_y: float, r_hip: float, r_hoof: float) -> None:
        for sx in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                px = sx * leg_x
                pz = sz * leg_z
                add_limb_chain(
                    b_m,
                    mat_name,
                    [(px, hip_y, pz), (px + (0.005 if sx > 0 else -0.006), hip_y * 0.52, pz), (px, 0.0, pz)],
                    [r_hip, r_hip * 0.72, r_hoof],
                    sides=6,
                )

    # 16. Landmark Pasture Cow (+X forward)
    b = GlbMeshBuilder("landmark_cow")
    b.register_material(_wmat("cow_white", "#ECE5D4", 0.84))
    b.register_material(_wmat("cow_brown", "#6E4228", 0.86))
    b.register_material(_wmat("cow_horn", "#D2C3A3", 0.60))
    _add_x_legs(b, "cow_brown", 0.058, 0.032, 0.052, 0.014, 0.010)
    add_ellipsoid(b, "cow_white", (-0.006, 0.088, 0.0), (0.094, 0.048, 0.050), lat_seg=6, lon_seg=12)
    add_ellipsoid(b, "cow_brown", (-0.022, 0.094, 0.0), (0.042, 0.049, 0.052), lat_seg=5, lon_seg=10)
    add_limb_chain(b, "cow_brown", [(0.068, 0.096, 0.0), (0.098, 0.114, 0.0)], [0.032, 0.026], sides=7)
    add_ellipsoid(b, "cow_brown", (0.116, 0.120, 0.0), (0.034, 0.026, 0.028), lat_seg=5, lon_seg=9)
    for sz in (-1.0, 1.0):
        add_limb_chain(b, "cow_horn", [(0.106, 0.140, sz * 0.022), (0.102, 0.156, sz * 0.038), (0.112, 0.168, sz * 0.034)], [0.006, 0.0045, 0.002], sides=5)
    add_limb_chain(b, "cow_brown", [(-0.094, 0.102, 0.0), (-0.114, 0.072, 0.004), (-0.118, 0.046, 0.0)], [0.006, 0.0045, 0.006], sides=5)
    meshes["landmark_cow"] = b

    # 17. Landmark Pasture Sheep (+X forward)
    b = GlbMeshBuilder("landmark_sheep")
    b.register_material(_wmat("wool_top", "#F4F0E7", 0.90))
    b.register_material(_wmat("wool_shade", "#D9D2C4", 0.90))
    b.register_material(_wmat("face_dark", "#3C342D", 0.78))
    _add_x_legs(b, "face_dark", 0.036, 0.020, 0.038, 0.009, 0.0065)
    add_ellipsoid(b, "wool_top", (-0.004, 0.068, 0.0), (0.064, 0.044, 0.048), lat_seg=6, lon_seg=12)
    add_ellipsoid(b, "wool_shade", (-0.028, 0.066, 0.014), (0.036, 0.032, 0.032), lat_seg=5, lon_seg=9)
    add_ellipsoid(b, "face_dark", (0.068, 0.084, 0.0), (0.026, 0.020, 0.020), lat_seg=5, lon_seg=9)
    for sz in (-1.0, 1.0):
        add_ellipsoid(b, "face_dark", (0.056, 0.090, sz * 0.022), (0.007, 0.007, 0.012), lat_seg=3, lon_seg=6)
    meshes["landmark_sheep"] = b

    # 18. Landmark Pasture Horse (+X forward)
    b = GlbMeshBuilder("landmark_horse")
    b.register_material(_wmat("horse_coat", "#89502E", 0.80))
    b.register_material(_wmat("horse_mane", "#2B2018", 0.84))
    _add_x_legs(b, "horse_coat", 0.060, 0.024, 0.070, 0.011, 0.0075)
    add_ellipsoid(b, "horse_coat", (-0.004, 0.098, 0.0), (0.092, 0.038, 0.036), lat_seg=6, lon_seg=12)
    add_limb_chain(b, "horse_coat", [(0.064, 0.106, 0.0), (0.094, 0.148, 0.0), (0.114, 0.172, 0.0)], [0.024, 0.019, 0.015], sides=7)
    add_ellipsoid(b, "horse_coat", (0.130, 0.174, 0.0), (0.032, 0.018, 0.018), lat_seg=5, lon_seg=9, rot_euler=(0.0, 0.0, -0.35))
    add_limb_chain(b, "horse_mane", [(0.060, 0.126, 0.0), (0.090, 0.168, 0.0), (0.110, 0.190, 0.0)], [0.008, 0.007, 0.005], sides=5)
    add_limb_chain(b, "horse_mane", [(-0.090, 0.112, 0.0), (-0.112, 0.086, 0.0), (-0.118, 0.056, 0.0)], [0.010, 0.012, 0.006], sides=6)
    meshes["landmark_horse"] = b

    # 19. Landmark Resource Deer (+X forward)
    b = GlbMeshBuilder("landmark_deer")
    b.register_material(_wmat("deer_russet", "#9C673E", 0.82))
    b.register_material(_wmat("deer_belly", "#CDB99C", 0.84))
    b.register_material(_wmat("deer_antler", "#DDD0B4", 0.72))
    _add_x_legs(b, "deer_russet", 0.050, 0.020, 0.062, 0.009, 0.0055)
    add_ellipsoid(b, "deer_russet", (-0.004, 0.086, 0.0), (0.078, 0.032, 0.031), lat_seg=5, lon_seg=10)
    add_limb_chain(b, "deer_russet", [(0.056, 0.096, 0.0), (0.082, 0.138, 0.0)], [0.018, 0.013], sides=7)
    add_ellipsoid(b, "deer_russet", (0.102, 0.154, 0.0), (0.026, 0.016, 0.016), lat_seg=5, lon_seg=8, rot_euler=(0.0, 0.0, -0.25))
    for sz in (-1.0, 1.0):
        add_limb_chain(b, "deer_antler", [(0.088, 0.168, sz * 0.010), (0.086, 0.196, sz * 0.026), (0.096, 0.218, sz * 0.034)], [0.005, 0.0035, 0.0018], sides=5)
        add_limb_chain(b, "deer_antler", [(0.088, 0.190, sz * 0.022), (0.104, 0.204, sz * 0.018)], [0.0035, 0.0016], sides=5)
    meshes["landmark_deer"] = b

    # 20. Landmark Coastal Fish (+X forward)
    b = GlbMeshBuilder("landmark_fish")
    b.register_material(_wmat("fish_top", "#3A7CA0", 0.42))
    b.register_material(_wmat("fish_fin", "#D8AA4E", 0.55))
    add_ellipsoid(b, "fish_top", (0.01, 0.0, 0.0), (0.072, 0.028, 0.022), lat_seg=5, lon_seg=10)
    b.add_tri("fish_fin", np.array([-0.055, 0.0, 0.0]), np.array([-0.095, 0.030, 0.0]), np.array([-0.095, -0.026, 0.0]))
    b.add_tri("fish_fin", np.array([-0.055, 0.0, 0.0]), np.array([-0.095, -0.026, 0.0]), np.array([-0.095, 0.030, 0.0]))
    b.add_tri("fish_fin", np.array([0.02, 0.024, 0.0]), np.array([-0.024, 0.048, 0.0]), np.array([-0.028, 0.022, 0.0]))
    b.add_tri("fish_fin", np.array([0.02, 0.024, 0.0]), np.array([-0.028, 0.022, 0.0]), np.array([-0.024, 0.048, 0.0]))
    meshes["landmark_fish"] = b

    # 21. Landmark Coastal Shark (+X forward)
    b = GlbMeshBuilder("landmark_shark")
    b.register_material(_wmat("shark_dark", "#3C4B5A", 0.48))
    b.register_material(_wmat("shark_edge", "#788B9D", 0.52))
    # Swept sculpted dorsal fin + crescent caudal fin
    b.add_tri("shark_dark", np.array([0.09, 0.0, 0.0]), np.array([-0.06, 0.18, 0.0]), np.array([0.0, 0.0, -0.022]))
    b.add_tri("shark_edge", np.array([0.09, 0.0, 0.0]), np.array([0.0, 0.0, 0.022]), np.array([-0.06, 0.18, 0.0]))
    b.add_tri("shark_dark", np.array([0.0, 0.0, -0.022]), np.array([-0.06, 0.18, 0.0]), np.array([-0.08, 0.0, 0.0]))
    b.add_tri("shark_edge", np.array([-0.08, 0.0, 0.0]), np.array([-0.06, 0.18, 0.0]), np.array([0.0, 0.0, 0.022]))
    b.add_prism("shark_dark", (-0.18, 0.0, 0.0), (-0.21, 0.11, 0.0), 0.022, 0.002, sides=6)
    meshes["landmark_shark"] = b

    # 22. Landmark Breaching Whale (+X forward)
    b = GlbMeshBuilder("landmark_whale")
    b.register_material(_wmat("whale_back", "#284B70", 0.38))
    b.register_material(_wmat("whale_mid", "#3F6E98", 0.42))
    b.register_material(_wmat("whale_mist", "#D2E4F0", 0.65))
    add_ellipsoid(b, "whale_back", (0.04, 0.075, 0.0), (0.24, 0.096, 0.11), lat_seg=6, lon_seg=12)
    add_ellipsoid(b, "whale_mid", (0.22, 0.055, 0.0), (0.12, 0.076, 0.092), lat_seg=5, lon_seg=10)
    add_ellipsoid(b, "whale_back", (-0.18, 0.082, 0.0), (0.12, 0.050, 0.052), lat_seg=5, lon_seg=10)
    for sz in (-1.0, 1.0):
        add_ellipsoid(b, "whale_mid", (-0.30, 0.132, sz * 0.062), (0.042, 0.012, 0.065), lat_seg=4, lon_seg=8, rot_euler=(0.0, -sz * 0.30, 0.18))
    add_ellipsoid(b, "whale_mist", (0.18, 0.22, 0.0), (0.042, 0.095, 0.042), lat_seg=5, lon_seg=8)
    meshes["landmark_whale"] = b

    return meshes
