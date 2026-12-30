#!/usr/bin/env python3
"""
Hand-Painted Botanical Watercolor/Gouache Foliage Cluster Atlas Generator (512x512 RGBA).
Civitas 3 "Beat Humankind 2" Art & Nature Breakthrough.

Generates:
  src/Civitas.Rendering.Godot/assets/textures/foliage_painterly_tuft.png

Design goals:
  - Organic scalloped cluster of ~75 overlapping painted ovate/lanceolate leaves
  - Rich tonal depth from shaded inner botanical heart to sunlit outer leaf tips
  - Near-neutral warm-sage luminosity so wegC_foliage.gdshader tints cleanly across
    Oak, Birch, Maple, Cherry Blossom, Pine, Jungle, and Swamp palettes
  - Crisp feathery alpha silhouette tuned for ALPHA_SCISSOR_THRESHOLD = 0.42
  - Full RGB color bleed into transparent pixels so mipmaps NEVER get dark fringes
"""

from __future__ import annotations

import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

REPO_ROOT = Path(__file__).resolve().parents[2]
OUT_PATH = REPO_ROOT / "src" / "Civitas.Rendering.Godot" / "assets" / "textures" / "foliage_painterly_tuft.png"

SIZE = 512
SS = 2  # 2x supersampling (1024x1024 -> 512x512)
W = SIZE * SS
H = SIZE * SS


def _leaf_polygon(cx: float, cy: float, length: float, width: float, angle: float, steps: int = 10) -> list[tuple[float, float]]:
    """Construct a graceful botanical ovate-pointed leaf contour."""
    ca = math.cos(angle)
    sa = math.sin(angle)
    pts_top: list[tuple[float, float]] = []
    pts_bot: list[tuple[float, float]] = []
    for i in range(steps + 1):
        t = i / steps  # 0 = stem base, 1 = leaf tip
        # Ovate leaf profile: fuller at 38% length, gently pointed tip
        profile = math.sin(math.pi * (t ** 0.78)) * (1.0 - 0.14 * t)
        lx = (t - 0.42) * length
        ly = profile * width * 0.5
        wx1 = cx + lx * ca - ly * sa
        wy1 = cy + lx * sa + ly * ca
        wx2 = cx + lx * ca + ly * sa
        wy2 = cy + lx * sa - ly * ca
        pts_top.append((wx1, wy1))
        pts_bot.append((wx2, wy2))
    pts_bot.reverse()
    return pts_top + pts_bot[1:-1]


def _paint_leaf(
    draw_rgb: ImageDraw.ImageDraw,
    draw_a: ImageDraw.ImageDraw,
    cx: float,
    cy: float,
    length: float,
    width: float,
    angle: float,
    luma: float,
    warmth: float,
) -> None:
    """Paint one painterly gouache leaf with soft rim stroke and subtle sunlit midrib highlight."""
    # Slightly darker painted border for crisp gouache separation
    rim_l = max(0.32, luma * 0.84)
    r_rim = int(min(255, rim_l * (242 + warmth * 14)))
    g_rim = int(min(255, rim_l * (248 + warmth * 4)))
    b_rim = int(min(255, rim_l * (232 - warmth * 12)))

    r_fill = int(min(255, luma * (246 + warmth * 12)))
    g_fill = int(min(255, luma * (252 + warmth * 2)))
    b_fill = int(min(255, luma * (236 - warmth * 10)))

    hi_l = min(1.0, luma * 1.12 + 0.04)
    r_hi = int(min(255, hi_l * (252 + warmth * 6)))
    g_hi = int(min(255, hi_l * 255))
    b_hi = int(min(255, hi_l * (242 - warmth * 8)))

    outer_poly = _leaf_polygon(cx, cy, length, width, angle, steps=10)
    inner_poly = _leaf_polygon(cx, cy, length * 0.86, width * 0.82, angle, steps=8)
    # Sunlit half-leaf gouache brushstroke shifted slightly toward tip/upper side
    ca = math.cos(angle)
    sa = math.sin(angle)
    hx = cx + ca * length * 0.10 - sa * width * 0.08
    hy = cy + sa * length * 0.10 + ca * width * 0.08
    hi_poly = _leaf_polygon(hx, hy, length * 0.62, width * 0.42, angle, steps=6)

    draw_rgb.polygon(outer_poly, fill=(r_rim, g_rim, b_rim))
    draw_rgb.polygon(inner_poly, fill=(r_fill, g_fill, b_fill))
    draw_rgb.polygon(hi_poly, fill=(r_hi, g_hi, b_hi))

    draw_a.polygon(outer_poly, fill=255)


def generate_atlas() -> Image.Image:
    rng = random.Random(20261230)

    # Pre-fill RGB background with mid-tone foliage color so transparent border pixels
    # NEVER bleed black during bilinear filtering or mipmap generation!
    rgb_img = Image.new("RGB", (W, H), (178, 186, 168))
    alpha_img = Image.new("L", (W, H), 0)

    draw_rgb = ImageDraw.Draw(rgb_img)
    draw_a = ImageDraw.Draw(alpha_img)

    cx0 = W * 0.50
    cy0 = H * 0.50

    # 1. Soft organic botanical heart (ensures rich continuous foliage mass without pinholes)
    for i in range(18):
        ang = (i / 18.0) * math.tau + rng.uniform(-0.22, 0.22)
        rad = rng.uniform(22.0, 145.0)
        lx = cx0 + math.cos(ang) * rad
        ly = cy0 + math.sin(ang) * rad * rng.uniform(0.88, 1.06)
        length = rng.uniform(145.0, 215.0)
        width = length * rng.uniform(0.58, 0.76)
        luma = rng.uniform(0.56, 0.68)
        _paint_leaf(draw_rgb, draw_a, lx, ly, length, width, ang + rng.uniform(-0.45, 0.45), luma, warmth=-0.2)

    # 2. Mid-ring overlapping scalloped botanical leaves
    for i in range(34):
        ang = (i / 34.0) * math.tau + rng.uniform(-0.15, 0.15)
        # Organic 5-lobed natural cluster silhouette (never a geometric circle!)
        lobe_mod = 1.0 + 0.14 * math.sin(ang * 5.0 + 0.6) + 0.08 * math.cos(ang * 3.0 - 1.1)
        rad = rng.uniform(135.0, 245.0) * lobe_mod
        lx = cx0 + math.cos(ang) * rad
        ly = cy0 + math.sin(ang) * rad * 0.94
        length = rng.uniform(125.0, 185.0)
        width = length * rng.uniform(0.50, 0.68)
        # Subtle upper-left sunlight gradient across the tuft
        sun_t = clamp01(0.5 - (ly - cy0) / (H * 0.75) - (lx - cx0) / (W * 1.1))
        luma = rng.uniform(0.68, 0.80) + sun_t * 0.10
        _paint_leaf(draw_rgb, draw_a, lx, ly, length, width, ang + rng.uniform(-0.35, 0.35), luma, warmth=rng.uniform(-0.1, 0.25))

    # 3. Outer feathery scalloped silhouette leaves (crisp botanical tips, zero detached floaters!)
    for i in range(38):
        ang = (i / 38.0) * math.tau + rng.uniform(-0.10, 0.10)
        lobe_mod = 1.0 + 0.14 * math.sin(ang * 5.0 + 0.6) + 0.08 * math.cos(ang * 7.0 + 1.4)
        rad = rng.uniform(205.0, 286.0) * lobe_mod
        lx = cx0 + math.cos(ang) * rad
        ly = cy0 + math.sin(ang) * rad * 0.95
        # Keep safely inside 36px margin from texture edge so no clipped straight borders!
        dist = math.hypot(lx - cx0, ly - cy0)
        max_dist = W * 0.365
        if dist > max_dist:
            lx = cx0 + (lx - cx0) * (max_dist / dist)
            ly = cy0 + (ly - cy0) * (max_dist / dist)
        length = rng.uniform(104.0, 152.0)
        width = length * rng.uniform(0.50, 0.68)
        sun_t = clamp01(0.52 - (ly - cy0) / (H * 0.70) - (lx - cx0) / (W * 1.05))
        luma = rng.uniform(0.78, 0.90) + sun_t * 0.10
        _paint_leaf(draw_rgb, draw_a, lx, ly, length, width, ang + rng.uniform(-0.28, 0.28), luma, warmth=rng.uniform(0.05, 0.35))

    # 4. Sunlit top-crown accent leaves right in the painterly center-upper dome
    for i in range(18):
        ang = (i / 18.0) * math.tau + rng.uniform(-0.25, 0.25)
        rad = rng.uniform(35.0, 195.0)
        lx = cx0 + math.cos(ang) * rad - 18.0
        ly = cy0 + math.sin(ang) * rad - 22.0
        length = rng.uniform(92.0, 138.0)
        width = length * rng.uniform(0.48, 0.64)
        luma = rng.uniform(0.84, 0.97)
        _paint_leaf(draw_rgb, draw_a, lx, ly, length, width, ang + rng.uniform(-0.4, 0.4), luma, warmth=rng.uniform(0.15, 0.40))

    # Gentle painterly gouache softening on RGB (keeps crisp alpha silhouette!)
    rgb_soft = rgb_img.filter(ImageFilter.GaussianBlur(radius=1.1))
    rgb_img = Image.blend(rgb_img, rgb_soft, 0.38)

    # Slight anti-aliased feather on alpha before 2x Lanczos downsample
    alpha_img = alpha_img.filter(ImageFilter.GaussianBlur(radius=0.8))

    rgba = Image.merge("RGBA", (*rgb_img.split(), alpha_img))
    final = rgba.resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    return final


def clamp01(v: float) -> float:
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def main() -> None:
    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    img = generate_atlas()
    img.save(OUT_PATH, format="PNG", optimize=True)
    print(f"Generated {OUT_PATH} | {img.size[0]}x{img.size[1]} RGBA | {OUT_PATH.stat().st_size} bytes")


if __name__ == "__main__":
    main()
