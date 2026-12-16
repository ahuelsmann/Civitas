#!/usr/bin/env python3
"""
Sculpting primitives and multi-variant Stone Age & Antiquity 3D prop builders
for Civitas (#73).

Every mesh is asymmetric, noise-displaced, organically grounded (base anchored at
y = -0.04..0.0 so it embeds into undulating terrain with zero flat gray hex bases),
and emits valid UV coordinates + tangents via GlbMeshBuilder.
"""

from __future__ import annotations

import math
import numpy as np

from generate_glb_models import GlbMeshBuilder, orthonormal_basis, rotation_matrix_euler


def _hash_noise3(x: float, y: float, z: float, seed: int) -> float:
    """Deterministic multi-octave ridged pseudo-noise in [-1.0, 1.0] for organic craggy sculpting."""
    s = float((seed % 997) * 0.137)
    n1 = math.sin(x * 7.3 + y * 5.1 + s) * math.cos(z * 6.7 - y * 4.3 + s * 1.7)
    n2 = math.sin(z * 13.1 - x * 11.3 + s * 2.3) * math.cos(y * 10.9 + x * 8.7 - s * 0.9)
    n3 = 1.0 - 2.0 * abs(math.sin((x + z) * 9.7 - y * 7.1 + s * 3.1))
    return 0.50 * n1 + 0.30 * n2 + 0.20 * n3


def add_sculpted_rock(
    b: GlbMeshBuilder,
    mat_name: str,
    center: tuple[float, float, float],
    radii: tuple[float, float, float],
    seed: int,
    noise_amp: float = 0.34,
    lat_seg: int = 7,
    lon_seg: int = 14,
    flatten_bottom: bool = True,
    rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
) -> None:
    """Adds an asymmetric multi-faceted ridged boulder/crag embedded cleanly into ground."""
    c = np.array(center, dtype=np.float64)
    rot = rotation_matrix_euler(*rot_euler)
    rx, ry, rz = radii

    def displace(lx: float, ly: float, lz: float) -> np.ndarray:
        nx = lx / max(rx, 0.01)
        ny = ly / max(ry, 0.01)
        nz = lz / max(rz, 0.01)
        n = _hash_noise3(nx, ny, nz, seed)
        # Subtle fracture cleavage shear for crisp natural rock planes (never a smooth ball or hex prism)
        cleave = 0.14 * math.sin(nx * 2.4 + nz * 1.9 + seed * 0.5)
        scale = max(0.55, 1.0 + noise_amp * n + cleave)
        px, py, pz = lx * scale, ly * max(0.55, 1.0 + noise_amp * 0.78 * n), lz * scale
        if flatten_bottom and py < -ry * 0.32:
            py = -ry * 0.32 + (py + ry * 0.32) * 0.18
        return c + rot @ np.array([px, py, pz], dtype=np.float64)

    rings: list[list[np.ndarray]] = []
    for i in range(lat_seg + 1):
        phi = (math.pi * i) / lat_seg
        y = ry * math.cos(phi)
        sr = math.sin(phi)
        ring: list[np.ndarray] = []
        for j in range(lon_seg):
            theta = 2.0 * math.pi * j / lon_seg
            x = rx * sr * math.cos(theta)
            z = -rz * sr * math.sin(theta)
            ring.append(displace(x, y, z))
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


def add_sculpted_strata_column(
    b: GlbMeshBuilder,
    mat_cliff: str,
    mat_cap: str,
    center_xz: tuple[float, float],
    rx: float,
    rz: float,
    height: float,
    seed: int,
    shelves: int = 6,
    sides: int = 16,
    tilt_xz: tuple[float, float] = (0.0, 0.0),
    y_base: float = -0.045,
) -> None:
    """Builds an asymmetric fluted canyon mesa/butte with stepped overhangs and eroded strata."""
    cx, cz = center_xz
    tx, tz = tilt_xz
    rings: list[list[np.ndarray]] = []
    ring_mats: list[str] = []

    profile = []
    for k in range(shelves + 1):
        t = k / shelves
        y = y_base + t * (height - y_base)
        if k == 0:
            r_mult = 1.32
        elif k == shelves:
            r_mult = 0.54
        else:
            undercut = -0.11 if (k % 2 == 1) else 0.08
            r_mult = (1.04 - t * 0.46) + undercut
        profile.append((t, y, r_mult))

    for k, (t, y_nom, r_mult) in enumerate(profile):
        pts: list[np.ndarray] = []
        for i in range(sides):
            ang = (2.0 * math.pi * i / sides) + (seed % 17) * 0.21
            flute = 1.0 + 0.25 * math.cos(2.0 * ang + seed * 0.37) + 0.16 * math.sin(5.0 * ang - seed * 0.53) + 0.09 * math.cos(7.0 * ang + seed)
            strata_jitter = 0.12 * _hash_noise3(math.cos(ang), t * 3.1, math.sin(ang), seed + k * 31)
            rad_x = rx * r_mult * max(0.45, flute + strata_jitter)
            rad_z = rz * r_mult * max(0.45, flute - strata_jitter * 0.7)
            y_jit = height * 0.048 * math.sin(2.0 * ang + k * 1.4 + seed) if k > 0 else 0.0
            px = cx + tx * t + rad_x * math.cos(ang)
            pz = cz + tz * t - rad_z * math.sin(ang)
            pts.append(np.array([px, y_nom + y_jit, pz], dtype=np.float64))
        rings.append(pts)
        ring_mats.append(mat_cap if k >= shelves - 1 else mat_cliff)

    for k in range(shelves):
        m = ring_mats[k]
        for i in range(sides):
            j = (i + 1) % sides
            b.add_tri_quad(m, rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i])

    # Uneven weathered mesa plateau top
    top_pts = rings[-1]
    top_center = np.mean(np.array(top_pts), axis=0)
    top_center[1] += height * 0.032
    for i in range(sides):
        j = (i + 1) % sides
        b.add_tri(mat_cap, top_center, top_pts[i], top_pts[j])


def add_foliage_lobe(
    b: GlbMeshBuilder,
    mat_name: str,
    center: tuple[float, float, float],
    radii: tuple[float, float, float],
    seed: int,
    droop: float = 0.16,
) -> None:
    """Adds an organic ruffled multi-faceted leaf crown lobe with gentle lower skirt droop."""
    add_sculpted_rock(
        b,
        mat_name,
        center,
        radii,
        seed=seed,
        noise_amp=0.28,
        lat_seg=6,
        lon_seg=12,
        flatten_bottom=False,
        rot_euler=(droop * 0.25, (seed % 11) * 0.3, -droop * 0.2),
    )


def add_pine_bough_tier(
    b: GlbMeshBuilder,
    mat_name: str,
    center_xz: tuple[float, float],
    y_base: float,
    radius: float,
    height: float,
    seed: int,
    sides: int = 11,
) -> None:
    """Adds a scalloped drooping conifer bough tier (never a plain smooth 6-sided cone)."""
    cx, cz = center_xz
    outer_ring: list[np.ndarray] = []
    mid_ring: list[np.ndarray] = []
    for i in range(sides):
        ang = (math.tau * i / sides) + (seed % 7) * 0.19
        bough_wave = 1.0 + 0.28 * math.cos(4.0 * ang + seed * 0.7) + 0.14 * math.sin(7.0 * ang - seed * 0.3)
        droop = -height * (0.14 if i % 2 == 0 else 0.02)
        ro = radius * bough_wave
        rm = radius * 0.56 * (0.94 + 0.12 * math.sin(3.0 * ang + seed))
        outer_ring.append(np.array([cx + ro * math.cos(ang), y_base + droop, cz + ro * math.sin(ang)], dtype=np.float64))
        mid_ring.append(np.array([cx + rm * math.cos(ang), y_base + height * 0.54, cz + rm * math.sin(ang)], dtype=np.float64))

    apex = np.array([cx + 0.012 * math.cos(seed), y_base + height, cz + 0.012 * math.sin(seed)], dtype=np.float64)
    under_hub = np.array([cx, y_base + height * 0.16, cz], dtype=np.float64)
    for i in range(sides):
        j = (i + 1) % sides
        b.add_tri_quad(mat_name, outer_ring[i], outer_ring[j], mid_ring[j], mid_ring[i])
        b.add_tri(mat_name, mid_ring[i], mid_ring[j], apex)
        b.add_tri(mat_name, under_hub, outer_ring[j], outer_ring[i])


def add_gnarled_trunk(
    b: GlbMeshBuilder,
    mat_bark: str,
    base: tuple[float, float, float],
    height: float,
    r_bot: float,
    r_top: float,
    lean: tuple[float, float],
    seed: int,
    segments: int = 5,
    sides: int = 9,
) -> tuple[float, float, float]:
    """Adds a curved multi-segment 9-sided tree trunk with root buttresses anchored below y=0."""
    bx, by, bz = base
    lx, lz = lean
    prev = (bx, by - 0.045, bz)
    prev_r = r_bot * 1.42
    for s in range(1, segments + 1):
        t = s / segments
        sway = math.sin(t * math.pi + seed * 0.4) * 0.028
        nxt = (
            bx + lx * (t ** 1.28) + sway,
            by + height * t,
            bz + lz * (t ** 1.28) - sway * 0.6,
        )
        nxt_r = r_bot * (1.0 - t) + r_top * t
        b.add_prism(mat_bark, prev, nxt, prev_r, nxt_r, sides=sides, rot_offset=s * 0.24, cap0=(s == 1), cap1=(s == segments))
        prev = nxt
        prev_r = nxt_r
    return prev


def add_sculpted_palm(
    b: GlbMeshBuilder,
    mat_bark: str,
    mat_frond_a: str,
    mat_frond_b: str,
    base: tuple[float, float, float],
    height: float,
    lean: tuple[float, float],
    seed: int,
    frond_count: int = 8,
    frond_len: float = 0.27,
) -> None:
    """Adds a smoothly curved 8-sided textured palm trunk with arched multi-segment sculpted fronds."""
    crown = add_gnarled_trunk(b, mat_bark, base, height, 0.036, 0.020, lean, seed=seed, segments=6, sides=8)
    cx, cy, cz = crown
    base_yaw = (seed % 19) * 0.35
    for f in range(frond_count):
        ang = base_yaw + (f * math.tau / frond_count) + 0.10 * math.sin(f * 2.1 + seed)
        dx, dz = math.cos(ang), math.sin(ang)
        rx, rz = -dz, dx
        pitch_scale = 0.85 if f % 2 == 0 else 1.08
        flen = frond_len * pitch_scale
        w_mid = 0.056
        w_outer = 0.038

        p0 = np.array([cx, cy, cz], dtype=np.float64)
        p1 = np.array([cx + dx * flen * 0.34, cy + 0.068 * pitch_scale, cz + dz * flen * 0.34], dtype=np.float64)
        p2 = np.array([cx + dx * flen * 0.72, cy + 0.024 * pitch_scale, cz + dz * flen * 0.72], dtype=np.float64)
        p3 = np.array([cx + dx * flen, cy - 0.075 * pitch_scale, cz + dz * flen], dtype=np.float64)

        p1_l = p1 + np.array([rx * w_mid, -0.008, rz * w_mid])
        p1_r = p1 - np.array([rx * w_mid, 0.008, rz * w_mid])
        p2_l = p2 + np.array([rx * w_outer, -0.016, rz * w_outer])
        p2_r = p2 - np.array([rx * w_outer, 0.016, rz * w_outer])

        mat = mat_frond_a if f % 2 == 0 else mat_frond_b
        b.add_tri(mat, p0, p1_l, p1)
        b.add_tri(mat, p0, p1, p1_r)
        b.add_tri_quad(mat, p1_l, p2_l, p2, p1)
        b.add_tri_quad(mat, p1, p2, p2_r, p1_r)
        b.add_tri(mat, p2_l, p3, p2)
        b.add_tri(mat, p2, p3, p2_r)
        # Double-sided underside darker foliage face
        b.add_tri(mat_frond_b, p0, p1, p1_l)
        b.add_tri(mat_frond_b, p0, p1_r, p1)
        b.add_tri_quad(mat_frond_b, p1_l, p1, p2, p2_l)
        b.add_tri_quad(mat_frond_b, p1, p1_r, p2_r, p2)
        b.add_tri(mat_frond_b, p2_l, p2, p3)
        b.add_tri(mat_frond_b, p2, p2_r, p3)


def build_stoneage_trees_pack() -> dict[str, GlbMeshBuilder]:
    """Pack 1: Multi-variant Stone Age & Antiquity forest/grassland trees and undergrowth."""
    meshes: dict[str, GlbMeshBuilder] = {}

    def register_tree_mats(b: GlbMeshBuilder) -> None:
        b.register_material(_mat("prop_bark", "#6E4D33", "tree_bark", roughness=0.90, uv_scale=2.6))
        b.register_material(_mat("prop_bark_birch", "#D6CFC0", "tree_bark", roughness=0.86, uv_scale=2.8))
        b.register_material(_mat("prop_foliage_deep", "#3A6E2E", "lush_foliage", roughness=0.82, uv_scale=2.4))
        b.register_material(_mat("prop_foliage_mid", "#508A38", "lush_foliage", roughness=0.80, uv_scale=2.4))
        b.register_material(_mat("prop_foliage_bright", "#6BA342", "lush_foliage", roughness=0.78, uv_scale=2.4))
        b.register_material(_mat("prop_foliage_blossom", "#DF96AC", "lush_foliage", roughness=0.76, uv_scale=2.6))
        b.register_material(_mat("prop_moss_rock", "#6D766D", "mossy_boulder", roughness=0.88, uv_scale=2.0))

    # 1. Broadleaf Oak v1 (gnarled spreading crown + 3 limbs)
    b = GlbMeshBuilder("oak_broad_v1")
    register_tree_mats(b)
    crown_base = add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.30, 0.048, 0.026, (0.03, -0.02), seed=11)
    b.add_prism("prop_bark", (0.01, 0.18, 0.0), (-0.09, 0.33, 0.06), 0.024, 0.012, sides=5)
    b.add_prism("prop_bark", (0.02, 0.21, -0.01), (0.10, 0.34, -0.06), 0.022, 0.011, sides=5)
    add_foliage_lobe(b, "prop_foliage_deep", (-0.09, 0.37, 0.07), (0.15, 0.11, 0.14), seed=101)
    add_foliage_lobe(b, "prop_foliage_mid", (0.10, 0.39, -0.06), (0.14, 0.11, 0.14), seed=102)
    add_foliage_lobe(b, "prop_foliage_bright", (crown_base[0], 0.47, crown_base[2]), (0.16, 0.12, 0.15), seed=103)
    add_foliage_lobe(b, "prop_foliage_bright", (-0.03, 0.54, -0.03), (0.10, 0.08, 0.10), seed=104)
    meshes["oak_broad_v1"] = b

    # 2. Broadleaf Oak v2 (wide ancient asymmetrical crown + exposed root)
    b = GlbMeshBuilder("oak_broad_v2")
    register_tree_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.26, 0.056, 0.030, (-0.04, 0.03), seed=22)
    b.add_prism("prop_bark", (-0.02, 0.17, 0.01), (0.11, 0.30, 0.07), 0.024, 0.012, sides=5)
    b.add_prism("prop_bark", (-0.02, 0.19, 0.01), (-0.11, 0.31, -0.08), 0.024, 0.012, sides=5)
    add_foliage_lobe(b, "prop_foliage_mid", (0.12, 0.35, 0.08), (0.16, 0.10, 0.15), seed=201)
    add_foliage_lobe(b, "prop_foliage_deep", (-0.11, 0.36, -0.07), (0.15, 0.11, 0.14), seed=202)
    add_foliage_lobe(b, "prop_foliage_bright", (0.01, 0.45, 0.02), (0.17, 0.11, 0.16), seed=203)
    meshes["oak_broad_v2"] = b

    # 3. Tall Pine v1 (scalloped organic drooping spruce boughs — never smooth cones!)
    b = GlbMeshBuilder("pine_tall_v1")
    register_tree_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.28, 0.038, 0.018, (0.02, 0.01), seed=31)
    for tier, (ty, r, h, mat, sd) in enumerate([
        (0.14, 0.19, 0.22, "prop_foliage_deep", 301),
        (0.27, 0.155, 0.21, "prop_foliage_mid", 302),
        (0.41, 0.115, 0.21, "prop_foliage_mid", 303),
        (0.55, 0.078, 0.20, "prop_foliage_bright", 304),
    ]):
        add_pine_bough_tier(b, mat, (0.01 * (tier % 2), -0.01 * (tier % 2)), ty, r, h, seed=sd)
    meshes["pine_tall_v1"] = b

    # 4. Tall Pine v2 (wind-leaned boreal spruce with offset upper boughs)
    b = GlbMeshBuilder("pine_tall_v2")
    register_tree_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.30, 0.034, 0.016, (-0.04, 0.02), seed=41)
    for tier, (ox, oz, ty, r, h, mat, sd) in enumerate([
        (-0.01, 0.01, 0.15, 0.17, 0.21, "prop_foliage_deep", 401),
        (-0.02, 0.01, 0.29, 0.135, 0.21, "prop_foliage_mid", 402),
        (-0.03, 0.02, 0.43, 0.098, 0.20, "prop_foliage_bright", 403),
        (-0.04, 0.02, 0.57, 0.062, 0.18, "prop_foliage_bright", 404),
    ]):
        add_pine_bough_tier(b, mat, (ox, oz), ty, r, h, seed=sd)
    meshes["pine_tall_v2"] = b

    # 5. Slender Cypress v1 (Mediterranean/antiquity spire)
    b = GlbMeshBuilder("cypress_slender_v1")
    register_tree_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.22, 0.030, 0.016, (0.015, -0.01), seed=51)
    add_foliage_lobe(b, "prop_foliage_deep", (0.0, 0.26, 0.0), (0.095, 0.16, 0.092), seed=501)
    add_foliage_lobe(b, "prop_foliage_mid", (0.01, 0.44, -0.005), (0.078, 0.16, 0.075), seed=502)
    add_foliage_lobe(b, "prop_foliage_bright", (0.015, 0.62, -0.005), (0.052, 0.15, 0.052), seed=503)
    meshes["cypress_slender_v1"] = b

    # 6. Birch / Olive v1 (twin pale-barked stems + airy blossoms/olive crown)
    b = GlbMeshBuilder("birch_olive_v1")
    register_tree_mats(b)
    t1 = add_gnarled_trunk(b, "prop_bark_birch", (-0.02, 0.0, -0.01), 0.34, 0.028, 0.014, (-0.06, -0.04), seed=61)
    t2 = add_gnarled_trunk(b, "prop_bark_birch", (0.02, 0.0, 0.01), 0.30, 0.024, 0.012, (0.07, 0.04), seed=62)
    add_foliage_lobe(b, "prop_foliage_bright", (t1[0], t1[1] + 0.07, t1[2]), (0.12, 0.095, 0.115), seed=601)
    add_foliage_lobe(b, "prop_foliage_mid", (t2[0], t2[1] + 0.06, t2[2]), (0.11, 0.088, 0.11), seed=602)
    add_foliage_lobe(b, "prop_foliage_bright", (0.0, 0.45, 0.0), (0.095, 0.075, 0.095), seed=603)
    meshes["birch_olive_v1"] = b

    # 7. Savanna Acacia v1 (gnarled twisted limbs + 5 organic irregular flat-topped foliage tiers)
    b = GlbMeshBuilder("savanna_acacia_v1")
    register_tree_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.28, 0.042, 0.022, (0.04, 0.02), seed=71)
    b.add_prism("prop_bark", (0.02, 0.17, 0.01), (-0.12, 0.30, 0.06), 0.020, 0.010, sides=7)
    b.add_prism("prop_bark", (0.03, 0.19, 0.01), (0.14, 0.31, -0.07), 0.020, 0.010, sides=7)
    b.add_prism("prop_bark", (0.02, 0.22, 0.0), (-0.03, 0.33, -0.10), 0.016, 0.009, sides=7)
    add_foliage_lobe(b, "prop_foliage_deep", (-0.11, 0.32, 0.07), (0.16, 0.055, 0.15), seed=702)
    add_foliage_lobe(b, "prop_foliage_mid", (0.12, 0.33, -0.06), (0.15, 0.052, 0.14), seed=703)
    add_foliage_lobe(b, "prop_foliage_mid", (-0.03, 0.35, -0.09), (0.13, 0.048, 0.12), seed=704)
    add_foliage_lobe(b, "prop_foliage_bright", (0.02, 0.37, 0.02), (0.18, 0.058, 0.16), seed=701)
    meshes["savanna_acacia_v1"] = b

    # 7b. Jungle Broad Umbrella Tree v1 (buttressed trunk + layered rainforest foliage)
    b = GlbMeshBuilder("jungle_umbrella_v1")
    register_tree_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.30, 0.054, 0.026, (0.03, -0.02), seed=721)
    b.add_prism("prop_bark", (0.01, 0.16, 0.0), (-0.10, 0.28, 0.06), 0.024, 0.012, sides=7)
    b.add_prism("prop_bark", (0.02, 0.18, -0.01), (0.11, 0.30, -0.05), 0.022, 0.011, sides=7)
    add_foliage_lobe(b, "prop_foliage_deep", (-0.09, 0.30, 0.07), (0.18, 0.085, 0.17), seed=722)
    add_foliage_lobe(b, "prop_foliage_mid", (0.10, 0.32, -0.06), (0.17, 0.082, 0.16), seed=723)
    add_foliage_lobe(b, "prop_foliage_bright", (0.0, 0.39, 0.0), (0.19, 0.092, 0.18), seed=724)
    add_foliage_lobe(b, "prop_foliage_bright", (0.04, 0.46, -0.02), (0.12, 0.068, 0.12), seed=725)
    meshes["jungle_umbrella_v1"] = b

    # 7c. Jungle Emergent Kapok v1 (towering buttressed giant rising above canopy)
    b = GlbMeshBuilder("jungle_kapok_v1")
    register_tree_mats(b)
    top_k = add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.62, 0.072, 0.030, (-0.03, 0.02), seed=741)
    b.add_prism("prop_bark", (-0.02, 0.38, 0.01), (-0.13, 0.56, 0.08), 0.024, 0.012, sides=7)
    b.add_prism("prop_bark", (-0.02, 0.42, 0.01), (0.14, 0.58, -0.07), 0.024, 0.012, sides=7)
    add_foliage_lobe(b, "prop_foliage_deep", (-0.12, 0.58, 0.08), (0.18, 0.080, 0.17), seed=742)
    add_foliage_lobe(b, "prop_foliage_mid", (0.12, 0.60, -0.06), (0.19, 0.085, 0.18), seed=743)
    add_foliage_lobe(b, "prop_foliage_bright", (top_k[0], 0.72, top_k[2]), (0.21, 0.095, 0.19), seed=744)
    add_foliage_lobe(b, "prop_foliage_bright", (-0.04, 0.80, -0.02), (0.14, 0.072, 0.14), seed=745)
    meshes["jungle_kapok_v1"] = b

    # 7d. Jungle Palm v1 (curved textured bark trunk + sculpted arched palm fronds)
    b = GlbMeshBuilder("jungle_palm_v1")
    register_tree_mats(b)
    add_sculpted_palm(b, "prop_bark", "prop_foliage_bright", "prop_foliage_deep", (0.0, 0.0, 0.0), 0.46, (0.06, 0.03), seed=761, frond_count=8, frond_len=0.26)
    meshes["jungle_palm_v1"] = b

    # 8. Bush cluster v1 & v2
    for v_idx, (name, sd) in enumerate([("bush_cluster_v1", 801), ("bush_cluster_v2", 802)]):
        b = GlbMeshBuilder(name)
        register_tree_mats(b)
        add_foliage_lobe(b, "prop_foliage_deep", (0.0, 0.055, 0.0), (0.125, 0.085, 0.115), seed=sd)
        add_foliage_lobe(b, "prop_foliage_mid", (0.07, 0.045, 0.05), (0.085, 0.068, 0.085), seed=sd + 10)
        add_foliage_lobe(b, "prop_foliage_bright", (-0.06, 0.050, -0.04), (0.080, 0.062, 0.082), seed=sd + 20)
        if v_idx == 1:
            add_sculpted_rock(b, "prop_moss_rock", (0.09, 0.015, -0.06), (0.065, 0.042, 0.055), seed=sd + 30)
        meshes[name] = b

    # 9. Fern clump v1 (organic arching fronds)
    b = GlbMeshBuilder("fern_clump_v1")
    register_tree_mats(b)
    for f in range(6):
        ang = f * (math.tau / 6.0) + 0.18 * (f % 2)
        dx, dz = math.cos(ang), math.sin(ang)
        rx, rz = -dz, dx
        root = np.array([0.0, -0.01, 0.0])
        mid = np.array([dx * 0.075, 0.065 + (f % 2) * 0.015, dz * 0.075])
        tip = np.array([dx * 0.155, 0.015, dz * 0.155])
        side_l = mid + np.array([rx * 0.038, 0.0, rz * 0.038])
        side_r = mid - np.array([rx * 0.038, 0.0, rz * 0.038])
        mat = "prop_foliage_bright" if f % 2 == 0 else "prop_foliage_mid"
        b.add_tri(mat, root, side_l, tip)
        b.add_tri(mat, root, tip, side_r)
        b.add_tri("prop_foliage_deep", root, tip, side_l)
        b.add_tri("prop_foliage_deep", root, side_r, tip)
    meshes["fern_clump_v1"] = b

    # 10. Grass tuft & wildflower patch
    for name, has_flowers in [("grass_tuft_v1", False), ("wildflower_patch_v1", True)]:
        b = GlbMeshBuilder(name)
        register_tree_mats(b)
        for i in range(6):
            ang = i * (math.tau / 6.0) + (i % 2) * 0.22
            ox, oz = math.cos(ang) * 0.035, math.sin(ang) * 0.035
            tx, tz = math.cos(ang) * 0.085, math.sin(ang) * 0.085
            h = 0.085 + (i % 3) * 0.022
            rx, rz = -math.sin(ang) * 0.016, math.cos(ang) * 0.016
            p0 = np.array([ox - rx, -0.015, oz - rz])
            p1 = np.array([ox + rx, -0.015, oz + rz])
            pt = np.array([tx, h, tz])
            mat = "prop_foliage_bright" if i % 2 == 0 else "prop_foliage_mid"
            b.add_tri(mat, p0, p1, pt)
            b.add_tri(mat, p1, p0, pt)
            if has_flowers and i % 2 == 0:
                add_foliage_lobe(b, "prop_foliage_blossom", (tx * 0.92, h + 0.008, tz * 0.92), (0.028, 0.020, 0.028), seed=900 + i)
        meshes[name] = b

    # 11. Fallen mossy log v1
    b = GlbMeshBuilder("fallen_log_v1")
    register_tree_mats(b)
    b.add_prism("prop_bark", (-0.17, 0.022, -0.03), (0.17, 0.028, 0.04), 0.046, 0.038, sides=7, rot_offset=0.2)
    b.add_prism("prop_bark", (0.04, 0.038, 0.01), (0.12, 0.085, -0.06), 0.022, 0.012, sides=5)
    add_foliage_lobe(b, "prop_foliage_deep", (-0.04, 0.055, 0.0), (0.065, 0.032, 0.055), seed=951)
    add_sculpted_rock(b, "prop_moss_rock", (-0.11, 0.012, 0.05), (0.052, 0.035, 0.048), seed=952)
    meshes["fallen_log_v1"] = b

    return meshes


def build_stoneage_desert_pack() -> dict[str, GlbMeshBuilder]:
    """Pack 2: Multi-variant sculpted Desert mesas, spires, arches, ruins, cacti & oasis reeds."""
    meshes: dict[str, GlbMeshBuilder] = {}

    def register_desert_mats(b: GlbMeshBuilder) -> None:
        b.register_material(_mat("prop_sandstone_cliff", "#C86B42", "red_sandstone", roughness=0.90, uv_scale=1.6))
        b.register_material(_mat("prop_sandstone_cap", "#DF9662", "red_sandstone", roughness=0.86, uv_scale=1.8))
        b.register_material(_mat("prop_sandstone_dark", "#9B4E2E", "red_sandstone", roughness=0.92, uv_scale=1.6))
        b.register_material(_mat("prop_limestone", "#DFC694", "antique_limestone", roughness=0.86, uv_scale=2.2))
        b.register_material(_mat("prop_foliage_cactus", "#4B8640", "lush_foliage", roughness=0.82, uv_scale=2.6))
        b.register_material(_mat("prop_foliage_reed", "#6A8E48", "lush_foliage", roughness=0.84, uv_scale=2.6))
        b.register_material(_mat("prop_granite", "#8F8578", "granite_rock", roughness=0.88, uv_scale=2.0))
        b.register_material(_mat("prop_gold_glow", "#FFD252", None, roughness=0.28, emissive_hex="#FFB830", emissive_strength=1.55))

    # 1. Mesa Butte v1 (broad eroded canyon mesa + flanking talus shoulder)
    b = GlbMeshBuilder("mesa_butte_v1")
    register_desert_mats(b)
    add_sculpted_strata_column(b, "prop_sandstone_cliff", "prop_sandstone_cap", (-0.04, 0.0), 0.38, 0.29, 0.66, seed=101, shelves=4, sides=11, tilt_xz=(0.03, -0.02))
    add_sculpted_strata_column(b, "prop_sandstone_dark", "prop_sandstone_cliff", (0.24, 0.14), 0.14, 0.12, 0.42, seed=102, shelves=3, sides=8)
    add_sculpted_rock(b, "prop_sandstone_dark", (-0.26, 0.02, -0.18), (0.14, 0.08, 0.11), seed=103)
    meshes["mesa_butte_v1"] = b

    # 2. Mesa Twin Spire v2 (eroded twin hoodoo spires with stratified capstones)
    b = GlbMeshBuilder("mesa_twin_spire_v2")
    register_desert_mats(b)
    add_sculpted_strata_column(b, "prop_sandstone_cliff", "prop_sandstone_cap", (-0.13, -0.06), 0.18, 0.15, 0.78, seed=201, shelves=5, sides=9, tilt_xz=(-0.03, 0.02))
    add_sculpted_strata_column(b, "prop_sandstone_dark", "prop_sandstone_cap", (0.16, 0.10), 0.14, 0.12, 0.56, seed=202, shelves=4, sides=8, tilt_xz=(0.04, -0.02))
    add_sculpted_rock(b, "prop_sandstone_dark", (0.02, 0.02, -0.16), (0.13, 0.065, 0.11), seed=203)
    add_sculpted_rock(b, "prop_sandstone_cliff", (-0.22, 0.01, 0.14), (0.10, 0.055, 0.09), seed=204)
    meshes["mesa_twin_spire_v2"] = b

    # 3. Mesa Hogback Ridge v3 (asymmetric slanted canyon ridge)
    b = GlbMeshBuilder("mesa_hogback_v3")
    register_desert_mats(b)
    add_sculpted_strata_column(b, "prop_sandstone_cliff", "prop_sandstone_cap", (0.0, 0.0), 0.42, 0.19, 0.58, seed=301, shelves=4, sides=10, tilt_xz=(0.08, 0.02))
    add_sculpted_strata_column(b, "prop_sandstone_dark", "prop_sandstone_cliff", (-0.22, 0.08), 0.18, 0.14, 0.34, seed=302, shelves=3, sides=8)
    add_sculpted_rock(b, "prop_sandstone_cap", (0.26, 0.02, -0.12), (0.11, 0.06, 0.10), seed=303)
    meshes["mesa_hogback_v3"] = b

    # 4. Sculpted Rock Arch v4 (eroded canyon arch + scree)
    b = GlbMeshBuilder("mesa_arch_v4")
    register_desert_mats(b)
    add_sculpted_strata_column(b, "prop_sandstone_cliff", "prop_sandstone_cap", (-0.28, 0.02), 0.16, 0.14, 0.52, seed=401, shelves=3, sides=8, tilt_xz=(0.12, 0.0))
    add_sculpted_strata_column(b, "prop_sandstone_cliff", "prop_sandstone_cap", (0.28, -0.02), 0.15, 0.13, 0.50, seed=402, shelves=3, sides=8, tilt_xz=(-0.12, 0.0))
    # Irregular arch bridge span
    b.add_prism("prop_sandstone_cap", (-0.20, 0.48, 0.01), (0.0, 0.64, 0.0), 0.11, 0.095, sides=7, rot_offset=0.3)
    b.add_prism("prop_sandstone_cap", (0.20, 0.46, -0.01), (0.0, 0.64, 0.0), 0.105, 0.095, sides=7, rot_offset=0.6)
    add_sculpted_rock(b, "prop_sandstone_dark", (-0.30, 0.02, 0.15), (0.12, 0.075, 0.10), seed=403)
    add_sculpted_rock(b, "prop_sandstone_dark", (0.28, 0.02, -0.15), (0.11, 0.068, 0.10), seed=404)
    meshes["mesa_arch_v4"] = b

    # 5. Desert Pillar Obelisk v1 (half-buried antique obelisk + broken sandstone drum, NO hex pedestal!)
    b = GlbMeshBuilder("desert_pillar_v1")
    register_desert_mats(b)
    b.add_prism("prop_limestone", (0.0, -0.04, 0.0), (0.02, 0.72, -0.01), 0.105, 0.062, sides=4, rot_offset=0.45)
    b.add_prism("prop_gold_glow", (0.02, 0.72, -0.01), (0.02, 0.84, -0.01), 0.062, 0.002, sides=4, rot_offset=0.45)
    b.add_prism("prop_limestone", (-0.18, -0.03, 0.12), (-0.16, 0.24, 0.10), 0.058, 0.050, sides=7)
    b.add_prism("prop_limestone", (0.16, 0.02, -0.10), (0.24, 0.04, -0.02), 0.048, 0.048, sides=7)
    add_sculpted_rock(b, "prop_sandstone_dark", (-0.14, 0.01, -0.14), (0.11, 0.055, 0.09), seed=501)
    meshes["desert_pillar_v1"] = b

    # 6. Desert Ruin Columns v2 (weathered antique colonnade embedded in desert sand)
    b = GlbMeshBuilder("desert_ruins_v2")
    register_desert_mats(b)
    b.add_prism("prop_limestone", (-0.14, -0.04, -0.06), (-0.14, 0.44, -0.06), 0.056, 0.048, sides=8)
    b.add_prism("prop_limestone", (0.14, -0.04, -0.06), (0.14, 0.44, -0.06), 0.056, 0.048, sides=8)
    b.add_chamfered_box("prop_limestone", (0.0, 0.46, -0.06), (0.40, 0.070, 0.13), bevel=0.010, rot_euler=(0.04, 0.0, -0.04))
    b.add_prism("prop_limestone", (-0.10, -0.03, 0.15), (-0.07, 0.22, 0.16), 0.052, 0.048, sides=8)
    add_sculpted_rock(b, "prop_sandstone_dark", (0.18, 0.01, 0.14), (0.10, 0.055, 0.09), seed=521)
    meshes["desert_ruins_v2"] = b

    # 7 & 8. Desert Cactus variants (10-sided ribbed saguaros + rounded crowns)
    b = GlbMeshBuilder("desert_cactus_v1")
    register_desert_mats(b)
    b.add_prism("prop_foliage_cactus", (0.0, -0.03, 0.0), (0.01, 0.56, 0.0), 0.054, 0.042, sides=10)
    add_foliage_lobe(b, "prop_foliage_cactus", (0.01, 0.56, 0.0), (0.042, 0.038, 0.042), seed=605, droop=0.0)
    b.add_prism("prop_foliage_cactus", (0.01, 0.28, 0.0), (0.12, 0.30, 0.01), 0.034, 0.028, sides=8)
    b.add_prism("prop_foliage_cactus", (0.12, 0.29, 0.01), (0.12, 0.46, 0.01), 0.030, 0.024, sides=8)
    b.add_prism("prop_foliage_cactus", (0.0, 0.20, 0.0), (-0.10, 0.22, -0.01), 0.032, 0.026, sides=8)
    b.add_prism("prop_foliage_cactus", (-0.10, 0.21, -0.01), (-0.10, 0.36, -0.01), 0.028, 0.022, sides=8)
    add_sculpted_rock(b, "prop_sandstone_dark", (-0.11, 0.01, 0.08), (0.095, 0.052, 0.080), seed=601)
    meshes["desert_cactus_v1"] = b

    b = GlbMeshBuilder("desert_cactus_v2")
    register_desert_mats(b)
    for ox, oz, h, r in [(0.0, 0.0, 0.42, 0.044), (-0.12, 0.08, 0.30, 0.036), (0.11, -0.09, 0.35, 0.038)]:
        b.add_prism("prop_foliage_cactus", (ox, -0.03, oz), (ox * 1.05, h, oz * 1.05), r, r * 0.80, sides=10)
    add_sculpted_rock(b, "prop_sandstone_cliff", (0.09, 0.01, 0.11), (0.085, 0.045, 0.072), seed=602)
    meshes["desert_cactus_v2"] = b

    # 9. Desert scrub & boulder
    b = GlbMeshBuilder("desert_scrub_v1")
    register_desert_mats(b)
    add_sculpted_rock(b, "prop_sandstone_dark", (-0.05, 0.01, 0.02), (0.095, 0.055, 0.080), seed=701)
    add_foliage_lobe(b, "prop_foliage_reed", (0.07, 0.035, -0.04), (0.075, 0.055, 0.070), seed=702)
    meshes["desert_scrub_v1"] = b

    # 10. Oasis reeds & smooth shoreline boulders
    b = GlbMeshBuilder("oasis_reeds_v1")
    register_desert_mats(b)
    for i in range(6):
        ang = i * (math.tau / 6.0)
        ox, oz = math.cos(ang) * 0.04, math.sin(ang) * 0.04
        b.add_prism("prop_foliage_reed", (ox, -0.02, oz), (ox * 1.7, 0.16 + (i % 2) * 0.05, oz * 1.7), 0.014, 0.004, sides=5)
    add_sculpted_rock(b, "prop_granite", (-0.09, 0.01, 0.06), (0.075, 0.042, 0.062), seed=710)
    meshes["oasis_reeds_v1"] = b

    # 11. Oasis Date Palm Grove v1 (twin curved sculpted date palms + desert rim boulders)
    b = GlbMeshBuilder("oasis_palm_v1")
    register_desert_mats(b)
    b.register_material(_mat("prop_bark", "#7A583B", "tree_bark", roughness=0.90, uv_scale=2.6))
    b.register_material(_mat("prop_frond_bright", "#5B8E44", "lush_foliage", roughness=0.80, uv_scale=2.4))
    add_sculpted_palm(b, "prop_bark", "prop_frond_bright", "prop_foliage_reed", (-0.12, 0.0, 0.05), 0.56, (-0.09, 0.04), seed=781, frond_count=8, frond_len=0.29)
    add_sculpted_palm(b, "prop_bark", "prop_frond_bright", "prop_foliage_cactus", (0.14, 0.0, -0.08), 0.42, (0.08, -0.05), seed=782, frond_count=7, frond_len=0.24)
    add_sculpted_rock(b, "prop_sandstone_dark", (0.04, 0.01, 0.14), (0.10, 0.052, 0.085), seed=783)
    add_sculpted_rock(b, "prop_granite", (-0.16, 0.01, -0.10), (0.08, 0.044, 0.070), seed=784)
    meshes["oasis_palm_v1"] = b

    return meshes


def build_stoneage_highlands_pack() -> dict[str, GlbMeshBuilder]:
    """Pack 3: Multi-variant Hills, Mountains, Megalithic Stone Circles/Dolmens & Scree."""
    meshes: dict[str, GlbMeshBuilder] = {}

    def register_highland_mats(b: GlbMeshBuilder) -> None:
        b.register_material(_mat("prop_granite_mid", "#7F868F", "granite_rock", roughness=0.88, uv_scale=1.6))
        b.register_material(_mat("prop_granite_dark", "#545B64", "granite_rock", roughness=0.92, uv_scale=1.6))
        b.register_material(_mat("prop_moss_boulder", "#6E776B", "mossy_boulder", roughness=0.88, uv_scale=1.8))
        b.register_material(_mat("prop_snow_cap", "#EAEFF5", "granite_rock", roughness=0.72, uv_scale=2.0))
        b.register_material(_mat("prop_bark", "#5D422C", "tree_bark", roughness=0.90, uv_scale=2.6))
        b.register_material(_mat("prop_pine", "#2E663C", "lush_foliage", roughness=0.82, uv_scale=2.4))

    def add_jagged_peak(b: GlbMeshBuilder, cx: float, cz: float, base_r: float, h: float, snow_ratio: float, seed: int, sides: int = 14) -> None:
        ring_defs = [
            (-0.045, 1.06, 0.16),
            (0.28 * h, 0.78, 0.20),
            (snow_ratio * h, 0.46, 0.18),
            ((snow_ratio + (1.0 - snow_ratio) * 0.48) * h, 0.22, 0.12),
        ]
        rings: list[list[np.ndarray]] = []
        for r_idx, (ry, r_scale, amp) in enumerate(ring_defs):
            pts: list[np.ndarray] = []
            for i in range(sides):
                ang = (2.0 * math.pi * i / sides) + seed * 0.31
                ridge = 1.0 + amp * math.cos(3.0 * ang + seed) + (amp * 0.55) * math.sin(5.0 * ang - seed * 0.7)
                rad = base_r * r_scale * ridge
                y_var = h * 0.06 * math.sin(3.0 * ang + seed * 1.3) if r_idx in (1, 2) else 0.0
                pts.append(np.array([cx + rad * math.cos(ang), ry + y_var, cz - rad * math.sin(ang)], dtype=np.float64))
            rings.append(pts)
        apex = np.array([cx + 0.03 * base_r * math.cos(seed), h, cz - 0.03 * base_r * math.sin(seed)], dtype=np.float64)
        for i in range(sides):
            j = (i + 1) % sides
            b.add_tri_quad("prop_granite_dark", rings[0][i], rings[0][j], rings[1][j], rings[1][i])
            mid_mat = "prop_granite_mid" if i % 2 == 0 else "prop_granite_dark"
            b.add_tri_quad(mid_mat, rings[1][i], rings[1][j], rings[2][j], rings[2][i])
            b.add_tri_quad("prop_snow_cap", rings[2][i], rings[2][j], rings[3][j], rings[3][i])
            b.add_tri("prop_snow_cap", rings[3][i], rings[3][j], apex)

    # 1..4: Four distinct sculpted mountain crag variants
    b = GlbMeshBuilder("crag_massif_v1")
    register_highland_mats(b)
    add_jagged_peak(b, -0.04, -0.02, 0.40, 0.96, 0.58, seed=11)
    add_jagged_peak(b, 0.22, 0.16, 0.26, 0.58, 0.68, seed=12)
    add_jagged_peak(b, -0.24, 0.18, 0.20, 0.40, 0.85, seed=13)
    meshes["crag_massif_v1"] = b

    b = GlbMeshBuilder("crag_twin_peak_v2")
    register_highland_mats(b)
    add_jagged_peak(b, -0.18, -0.06, 0.32, 0.88, 0.56, seed=21)
    add_jagged_peak(b, 0.19, 0.08, 0.28, 0.74, 0.62, seed=22)
    add_sculpted_rock(b, "prop_granite_dark", (0.0, 0.16, 0.0), (0.18, 0.18, 0.14), seed=23)
    meshes["crag_twin_peak_v2"] = b

    b = GlbMeshBuilder("crag_spire_v3")
    register_highland_mats(b)
    add_jagged_peak(b, 0.0, 0.0, 0.34, 1.08, 0.60, seed=31, sides=8)
    add_jagged_peak(b, -0.20, 0.14, 0.18, 0.48, 0.78, seed=32, sides=7)
    add_sculpted_rock(b, "prop_moss_boulder", (0.24, 0.03, -0.14), (0.14, 0.09, 0.12), seed=33)
    meshes["crag_spire_v3"] = b

    b = GlbMeshBuilder("crag_ridge_v4")
    register_highland_mats(b)
    add_jagged_peak(b, -0.16, -0.10, 0.30, 0.76, 0.62, seed=41)
    add_jagged_peak(b, 0.06, 0.02, 0.28, 0.68, 0.66, seed=42)
    add_jagged_peak(b, 0.24, 0.14, 0.22, 0.46, 0.80, seed=43)
    meshes["crag_ridge_v4"] = b

    # 5..7: Three distinct asymmetric mossy boulder outcrops
    for idx, (name, specs) in enumerate([
        ("boulder_outcrop_v1", [(-0.04, 0.08, 0.0, 0.18, 0.14, 0.16, 101), (0.14, 0.04, 0.09, 0.11, 0.08, 0.10, 102), (-0.15, 0.03, -0.10, 0.09, 0.07, 0.08, 103)]),
        ("boulder_outcrop_v2", [(0.02, 0.10, -0.02, 0.16, 0.18, 0.12, 201), (-0.14, 0.05, 0.08, 0.12, 0.09, 0.11, 202), (0.14, 0.03, -0.12, 0.08, 0.06, 0.08, 203)]),
        ("boulder_outcrop_v3", [(0.0, 0.07, 0.0, 0.21, 0.11, 0.17, 301), (0.15, 0.04, 0.12, 0.09, 0.07, 0.09, 302), (-0.12, 0.05, -0.11, 0.10, 0.08, 0.09, 303)]),
    ]):
        b = GlbMeshBuilder(name)
        register_highland_mats(b)
        for k, (px, py, pz, rx, ry, rz, sd) in enumerate(specs):
            mat = "prop_moss_boulder" if k % 2 == 0 else "prop_granite_mid"
            add_sculpted_rock(b, mat, (px, py, pz), (rx, ry, rz), seed=sd, rot_euler=(0.08 * idx, k * 0.7, -0.06 * k))
        meshes[name] = b

    # 8. Stone Age Megalithic Standing Stone Circle (NO base disc!)
    b = GlbMeshBuilder("stone_circle_v1")
    register_highland_mats(b)
    for i in range(5):
        ang = i * (math.tau / 5.0) + 0.12
        sx, sz = math.cos(ang) * 0.21, math.sin(ang) * 0.21
        h = 0.20 + (i % 3) * 0.065
        tilt_x = 0.08 * math.sin(i * 2.1)
        tilt_z = 0.08 * math.cos(i * 1.7)
        add_sculpted_rock(b, "prop_moss_boulder" if i % 2 == 0 else "prop_granite_mid", (sx, h * 0.45, sz), (0.052, h * 0.65, 0.040), seed=410 + i, noise_amp=0.18, flatten_bottom=False, rot_euler=(tilt_x, ang, tilt_z))
    add_sculpted_rock(b, "prop_granite_dark", (0.01, 0.01, -0.02), (0.085, 0.036, 0.070), seed=419)
    meshes["stone_circle_v1"] = b

    # 9. Stone Age Dolmen Portal (trilithon megalith + scree stones)
    b = GlbMeshBuilder("dolmen_portal_v2")
    register_highland_mats(b)
    add_sculpted_rock(b, "prop_moss_boulder", (-0.11, 0.14, 0.0), (0.065, 0.20, 0.072), seed=431, noise_amp=0.16, flatten_bottom=False)
    add_sculpted_rock(b, "prop_granite_mid", (0.11, 0.14, 0.01), (0.065, 0.20, 0.070), seed=432, noise_amp=0.16, flatten_bottom=False)
    add_sculpted_rock(b, "prop_moss_boulder", (0.0, 0.33, 0.0), (0.21, 0.062, 0.125), seed=433, noise_amp=0.16, flatten_bottom=False, rot_euler=(0.04, 0.08, -0.03))
    add_sculpted_rock(b, "prop_granite_dark", (-0.18, 0.01, 0.10), (0.065, 0.040, 0.058), seed=434)
    add_sculpted_rock(b, "prop_granite_dark", (0.17, 0.01, -0.09), (0.060, 0.036, 0.054), seed=435)
    meshes["dolmen_portal_v2"] = b

    # 10. Alpine Pine v1, Tundra Pine v1 & Scree Pebbles v1
    b = GlbMeshBuilder("alpine_pine_v1")
    register_highland_mats(b)
    add_gnarled_trunk(b, "prop_bark", (0.0, 0.0, 0.0), 0.24, 0.036, 0.016, (0.02, -0.01), seed=511)
    for ty, r, h, mat, sd in [(0.14, 0.16, 0.21, "prop_pine", 521), (0.28, 0.125, 0.21, "prop_pine", 522), (0.43, 0.086, 0.20, "prop_snow_cap", 523)]:
        add_pine_bough_tier(b, mat, (0.0, 0.0), ty, r, h, seed=sd)
    meshes["alpine_pine_v1"] = b

    b = GlbMeshBuilder("tundra_pine_v1")
    register_highland_mats(b)
    add_gnarled_trunk(b, "prop_bark", (-0.08, 0.0, -0.04), 0.24, 0.034, 0.015, (0.02, 0.01), seed=531)
    for ty, r, h, mat, sd in [(0.13, 0.15, 0.20, "prop_pine", 541), (0.27, 0.115, 0.19, "prop_snow_cap", 542), (0.41, 0.075, 0.18, "prop_snow_cap", 543)]:
        add_pine_bough_tier(b, mat, (-0.08, -0.04), ty, r, h, seed=sd)
    add_gnarled_trunk(b, "prop_bark", (0.12, 0.0, 0.08), 0.19, 0.028, 0.013, (-0.02, 0.02), seed=532)
    for ty, r, h, mat, sd in [(0.11, 0.12, 0.17, "prop_pine", 551), (0.23, 0.085, 0.16, "prop_snow_cap", 552)]:
        add_pine_bough_tier(b, mat, (0.12, 0.08), ty, r, h, seed=sd)
    add_sculpted_rock(b, "prop_moss_boulder", (0.04, 0.01, -0.14), (0.095, 0.055, 0.082), seed=561)
    meshes["tundra_pine_v1"] = b

    b = GlbMeshBuilder("scree_pebbles_v1")
    register_highland_mats(b)
    for k, (px, pz, rx, ry, rz, sd) in enumerate([(-0.07, 0.04, 0.062, 0.036, 0.055, 611), (0.06, -0.05, 0.052, 0.032, 0.048, 612), (0.02, 0.08, 0.038, 0.024, 0.036, 613)]):
        add_sculpted_rock(b, "prop_granite_mid" if k % 2 == 0 else "prop_granite_dark", (px, 0.008, pz), (rx, ry, rz), seed=sd)
    meshes["scree_pebbles_v1"] = b

    return meshes


def build_stoneage_antiquity_sites_pack() -> dict[str, GlbMeshBuilder]:
    """Pack 4: Stone Age & Antiquity Landmarks & Organic Resource Nodes (ZERO flat gray hex bases!)."""
    meshes: dict[str, GlbMeshBuilder] = {}

    def register_site_mats(b: GlbMeshBuilder) -> None:
        b.register_material(_mat("prop_granite", "#747B84", "granite_rock", roughness=0.88, uv_scale=2.0))
        b.register_material(_mat("prop_moss_rock", "#6D766D", "mossy_boulder", roughness=0.88, uv_scale=2.0))
        b.register_material(_mat("prop_limestone", "#D5C5A3", "antique_limestone", roughness=0.84, uv_scale=2.2))
        b.register_material(_mat("prop_limestone_dark", "#9E8F72", "antique_limestone", roughness=0.88, uv_scale=2.2))
        b.register_material(_mat("prop_wood", "#7C5636", "weathered_wood", roughness=0.84, uv_scale=2.6))
        b.register_material(_mat("prop_bark", "#5C3D26", "tree_bark", roughness=0.90, uv_scale=2.8))
        b.register_material(_mat("prop_thatch", "#C9A55A", "thatch_straw", roughness=0.90, uv_scale=2.8))
        b.register_material(_mat("prop_soil", "#7B5B37", "fertile_soil", roughness=0.92, uv_scale=2.2))
        b.register_material(_mat("prop_ember", "#FF7E24", None, roughness=0.35, emissive_hex="#FF6A14", emissive_strength=1.85))
        b.register_material(_mat("prop_ore_gold", "#F2C344", None, roughness=0.25, metallic=0.82, emissive_hex="#E6AF2E", emissive_strength=1.40))
        b.register_material(_mat("prop_crystal_gem", "#D86A98", None, roughness=0.22, emissive_hex="#C85888", emissive_strength=1.45))
        b.register_material(_mat("prop_rune_cyan", "#52D0DE", None, roughness=0.25, emissive_hex="#40C8D8", emissive_strength=1.60))

    # 1. Campfire hearth v1
    b = GlbMeshBuilder("campfire_hearth_v1")
    register_site_mats(b)
    for i in range(7):
        ang = i * (math.tau / 7.0)
        add_sculpted_rock(b, "prop_granite", (0.075 * math.cos(ang), 0.012, 0.075 * math.sin(ang)), (0.032, 0.022, 0.028), seed=700 + i)
    b.add_prism("prop_bark", (-0.06, 0.015, -0.02), (0.06, 0.038, 0.02), 0.016, 0.014, sides=6)
    b.add_prism("prop_bark", (0.02, 0.015, -0.06), (-0.02, 0.038, 0.06), 0.016, 0.014, sides=6)
    b.add_prism("prop_ember", (0.0, 0.015, 0.0), (0.0, 0.115, 0.0), 0.038, 0.004, sides=5)
    b.add_prism("prop_bark", (-0.14, 0.026, 0.11), (0.05, 0.026, 0.16), 0.028, 0.026, sides=6)
    meshes["campfire_hearth_v1"] = b

    # 2. Stone Age Thatched Round Hut v1
    b = GlbMeshBuilder("primitive_hut_v1")
    register_site_mats(b)
    b.add_prism("prop_soil", (0.0, -0.03, 0.0), (0.0, 0.13, 0.0), 0.165, 0.155, sides=9)
    b.add_prism("prop_thatch", (0.0, 0.115, 0.0), (0.01, 0.34, 0.0), 0.215, 0.015, sides=10, rot_offset=0.2)
    b.add_chamfered_box("prop_wood", (0.0, 0.065, 0.155), (0.070, 0.115, 0.045), bevel=0.008)
    add_sculpted_rock(b, "prop_moss_rock", (-0.17, 0.015, -0.10), (0.060, 0.036, 0.052), seed=731)
    meshes["primitive_hut_v1"] = b

    # 3. Stone Age Hide/Timber Tent v2
    b = GlbMeshBuilder("primitive_tent_v2")
    register_site_mats(b)
    b.add_prism("prop_thatch", (0.0, -0.02, 0.0), (0.01, 0.30, 0.0), 0.185, 0.018, sides=6, rot_offset=0.35)
    for i in range(3):
        ang = i * (math.tau / 3.0) + 0.4
        b.add_prism("prop_wood", (0.16 * math.cos(ang), -0.02, 0.16 * math.sin(ang)), (-0.03 * math.cos(ang), 0.36, -0.03 * math.sin(ang)), 0.014, 0.008, sides=5)
    meshes["primitive_tent_v2"] = b

    # 4. Antique Temple Ruins v1 (fluted columns + architrave + fallen drum, NO hex pedestal!)
    b = GlbMeshBuilder("antique_temple_ruins_v1")
    register_site_mats(b)
    for px, pz, h in [(-0.15, -0.10, 0.36), (0.15, -0.10, 0.36), (-0.15, 0.12, 0.22)]:
        b.add_prism("prop_limestone", (px, -0.04, pz), (px, h, pz), 0.048, 0.042, sides=10)
        b.add_chamfered_box("prop_limestone_dark", (px, 0.01, pz), (0.11, 0.035, 0.11), bevel=0.006)
    b.add_chamfered_box("prop_limestone", (0.0, 0.38, -0.10), (0.40, 0.070, 0.12), bevel=0.008)
    b.add_prism("prop_limestone_dark", (0.06, 0.028, 0.13), (0.22, 0.032, 0.16), 0.042, 0.042, sides=9)
    b.add_box("prop_rune_cyan", (0.13, 0.12, 0.05), (0.055, 0.18, 0.055))
    add_sculpted_rock(b, "prop_moss_rock", (-0.20, 0.01, 0.02), (0.075, 0.042, 0.065), seed=741)
    meshes["antique_temple_ruins_v1"] = b

    # 5. Antique Broken Columns v2 (NO hex pedestal!)
    b = GlbMeshBuilder("antique_columns_v2")
    register_site_mats(b)
    b.add_prism("prop_limestone", (-0.12, -0.04, -0.04), (-0.10, 0.32, -0.04), 0.050, 0.044, sides=10)
    b.add_prism("prop_limestone", (0.12, -0.04, 0.06), (0.12, 0.19, 0.06), 0.048, 0.045, sides=10)
    b.add_chamfered_box("prop_limestone_dark", (0.0, 0.02, -0.14), (0.18, 0.065, 0.11), bevel=0.008, rot_euler=(0.05, 0.35, -0.04))
    add_sculpted_rock(b, "prop_moss_rock", (0.14, 0.01, -0.11), (0.070, 0.038, 0.060), seed=751)
    meshes["antique_columns_v2"] = b

    # 6. Stone Quarry Blocks v1 (hewn blocks + timber hoist, NO flat disc!)
    b = GlbMeshBuilder("quarry_blocks_v1")
    register_site_mats(b)
    b.add_chamfered_box("prop_limestone", (-0.09, 0.065, 0.0), (0.20, 0.16, 0.19), bevel=0.012, rot_euler=(0.0, 0.12, 0.0))
    b.add_chamfered_box("prop_limestone_dark", (0.12, 0.055, 0.07), (0.15, 0.13, 0.15), bevel=0.010, rot_euler=(0.0, -0.24, 0.0))
    b.add_chamfered_box("prop_limestone", (-0.03, 0.19, 0.02), (0.14, 0.11, 0.13), bevel=0.010)
    b.add_prism("prop_wood", (0.15, -0.02, -0.10), (0.15, 0.32, -0.10), 0.022, 0.018, sides=6)
    b.add_prism("prop_wood", (0.16, 0.31, -0.10), (-0.02, 0.28, -0.08), 0.016, 0.014, sides=6)
    add_sculpted_rock(b, "prop_granite", (-0.21, 0.01, 0.12), (0.085, 0.046, 0.072), seed=761)
    meshes["quarry_blocks_v1"] = b

    # 7. Timber Camp v1 (bark-clad logs + chopping block)
    b = GlbMeshBuilder("timber_camp_v1")
    register_site_mats(b)
    for ly, lz in [(0.035, -0.05), (0.035, 0.04), (0.105, -0.005)]:
        b.add_prism("prop_bark", (-0.16, ly, lz), (0.16, ly, lz), 0.040, 0.038, sides=7)
    b.add_prism("prop_bark", (0.14, -0.02, 0.14), (0.14, 0.08, 0.14), 0.052, 0.048, sides=7)
    b.add_prism("prop_wood", (0.14, 0.078, 0.14), (0.14, 0.084, 0.14), 0.046, 0.044, sides=7)
    meshes["timber_camp_v1"] = b

    # 8. Fenced Wheat Sheaves & Hay Bales v1 (NO flat disc!)
    b = GlbMeshBuilder("wheat_sheaves_v1")
    register_site_mats(b)
    for fx, fz in [(-0.24, -0.18), (0.0, -0.22), (0.24, -0.18)]:
        b.add_prism("prop_wood", (fx, -0.02, fz), (fx, 0.14, fz), 0.018, 0.015, sides=5)
    b.add_prism("prop_wood", (-0.25, 0.10, -0.18), (0.0, 0.10, -0.22), 0.012, 0.012, sides=4)
    b.add_prism("prop_wood", (0.0, 0.10, -0.22), (0.25, 0.10, -0.18), 0.012, 0.012, sides=4)
    for sx, sz in [(-0.14, 0.12), (0.16, 0.10)]:
        b.add_prism("prop_thatch", (sx, -0.02, sz), (sx, 0.14, sz), 0.068, 0.050, sides=7)
        b.add_prism("prop_thatch", (sx, 0.13, sz), (sx, 0.24, sz), 0.095, 0.006, sides=7)
    b.add_chamfered_box("prop_thatch", (0.02, 0.050, -0.06), (0.13, 0.085, 0.09), bevel=0.014, rot_euler=(0.0, 0.25, 0.0))
    meshes["wheat_sheaves_v1"] = b

    # 9..11. Three Organic Sculpted Ore Outcrops (NO flat gray hex pedestals!)
    for idx, (name, crags, veins) in enumerate([
        ("ore_outcrop_v1",
         [(-0.04, 0.09, -0.03, 0.19, 0.17, 0.16, 801), (0.13, 0.05, 0.08, 0.12, 0.10, 0.11, 802), (-0.14, 0.04, 0.10, 0.10, 0.08, 0.09, 803)],
         [(0.02, 0.16, 0.06, 0.075), (0.12, 0.11, 0.04, 0.055), (-0.09, 0.12, -0.05, 0.060)]),
        ("ore_outcrop_v2",
         [(0.03, 0.10, 0.02, 0.16, 0.20, 0.14, 811), (-0.14, 0.06, -0.06, 0.13, 0.11, 0.12, 812), (0.15, 0.03, -0.10, 0.09, 0.06, 0.08, 813)],
         [(-0.02, 0.19, 0.05, 0.072), (-0.12, 0.13, -0.02, 0.058), (0.09, 0.13, -0.04, 0.052)]),
        ("ore_outcrop_v3",
         [(-0.08, 0.08, 0.04, 0.15, 0.15, 0.14, 821), (0.10, 0.09, -0.05, 0.15, 0.16, 0.13, 822), (0.0, 0.03, 0.14, 0.09, 0.06, 0.08, 823)],
         [(-0.06, 0.16, 0.02, 0.068), (0.09, 0.16, -0.03, 0.068), (0.02, 0.11, 0.06, 0.050)]),
    ]):
        b = GlbMeshBuilder(name)
        register_site_mats(b)
        for px, py, pz, rx, ry, rz, sd in crags:
            add_sculpted_rock(b, "prop_granite", (px, py, pz), (rx, ry, rz), seed=sd, noise_amp=0.30)
        for vx, vy, vz, vr in veins:
            b.add_chamfered_box("prop_ore_gold", (vx, vy, vz), (vr, vr * 1.1, vr), bevel=vr * 0.22, rot_euler=(0.3 * idx, 0.5 + idx, 0.2))
        meshes[name] = b

    # 12..13. Two Organic Crystal/Gem Outcrops growing directly out of fractured rock (NO hex pedestal!)
    for idx, (name, base_sd, shards) in enumerate([
        ("crystal_outcrop_v1", 840, [(-0.04, 0.06, -0.02, -0.02, 0.34, 0.065), (0.09, 0.05, 0.06, 0.08, 0.25, 0.052), (-0.11, 0.04, 0.08, -0.07, 0.21, 0.046), (0.04, 0.05, -0.10, 0.05, 0.23, 0.044)]),
        ("crystal_outcrop_v2", 850, [(0.02, 0.06, 0.01, 0.03, 0.36, 0.062), (-0.10, 0.05, -0.05, -0.09, 0.26, 0.050), (0.11, 0.04, 0.07, 0.08, 0.20, 0.045)]),
    ]):
        b = GlbMeshBuilder(name)
        register_site_mats(b)
        add_sculpted_rock(b, "prop_granite", (0.0, 0.04, 0.0), (0.20, 0.095, 0.18), seed=base_sd, noise_amp=0.32)
        add_sculpted_rock(b, "prop_moss_rock", (-0.14, 0.02, 0.11), (0.09, 0.055, 0.08), seed=base_sd + 1)
        for sx, sy, sz, tilt, sh, sr in shards:
            b.add_prism("prop_crystal_gem", (sx, sy, sz), (sx + tilt, sy + sh * 0.72, sz + tilt * 0.5), sr, sr * 0.78, sides=5)
            b.add_prism("prop_crystal_gem", (sx + tilt, sy + sh * 0.72, sz + tilt * 0.5), (sx + tilt * 1.35, sy + sh, sz + tilt * 0.7), sr * 0.78, 0.002, sides=5)
        meshes[name] = b

    return meshes


def _mat(name: str, hex_color: str, texture_key: str | None, roughness: float = 0.85, metallic: float = 0.0, uv_scale: float = 2.0, emissive_hex: str | None = None, emissive_strength: float = 1.0):
    from generate_glb_models import PbrMaterialSpec
    return PbrMaterialSpec(
        name=name,
        hex_color=hex_color,
        metallic=metallic,
        roughness=roughness,
        emissive_hex=emissive_hex,
        emissive_strength=emissive_strength,
        texture_key=texture_key,
        uv_scale=uv_scale,
    )
