#!/usr/bin/env python3
"""
Crisp Alpha-Cutout Crossed Foliage & Wildflower Card Generator for Civitas (#73).

Generates 4 painter-detailed 256x256 RGBA PNG textures under
src/Civitas.Client/assets/textures/foliage/ for lush, organic ground tufts,
meadow wildflowers, forest ferns, and desert scrub/reeds (replacing cube/pyramid flora).
"""

from __future__ import annotations

import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

REPO_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "textures" / "foliage"
SIZE = 256


def _draw_blade(
    draw: ImageDraw.ImageDraw,
    x0: float,
    y0: float,
    x_tip: float,
    y_tip: float,
    w_base: float,
    col_base: tuple[int, int, int, int],
    col_tip: tuple[int, int, int, int],
    bend: float = 0.0,
) -> None:
    steps = 7
    xm = (x0 + x_tip) * 0.5 + bend
    ym = (y0 + y_tip) * 0.5
    dx = x_tip - x0
    dy = y_tip - y0
    dlen = max(1e-3, math.hypot(dx, dy))
    nx = -dy / dlen
    ny = dx / dlen
    pts_left = []
    pts_right = []
    for i in range(steps + 1):
        t = i / steps
        inv = 1.0 - t
        px = (inv * inv * x0) + (2.0 * inv * t * xm) + (t * t * x_tip)
        py = (inv * inv * y0) + (2.0 * inv * t * ym) + (t * t * y_tip)
        half_w = w_base * 0.5 * ((1.0 - t) ** 0.78)
        pts_left.append((px - nx * half_w, py - ny * half_w))
        pts_right.append((px + nx * half_w, py + ny * half_w))
    for i in range(steps):
        t = (i + 0.5) / steps
        c = tuple(int(col_base[k] * (1.0 - t) + col_tip[k] * t) for k in range(4))
        poly = [pts_left[i], pts_left[i + 1], pts_right[i + 1], pts_right[i]]
        draw.polygon(poly, fill=c)


def _draw_flower(
    draw: ImageDraw.ImageDraw,
    cx: float,
    cy: float,
    radius: float,
    petal_col: tuple[int, int, int, int],
    petal_hi: tuple[int, int, int, int],
    center_col: tuple[int, int, int, int],
    petals: int = 5,
    rot: float = 0.0,
) -> None:
    for p in range(petals):
        ang = rot + (p * math.tau / petals)
        px = cx + math.cos(ang) * radius * 0.62
        py = cy + math.sin(ang) * radius * 0.62
        r_p = radius * 0.48
        draw.ellipse([px - r_p, py - r_p, px + r_p, py + r_p], fill=petal_col)
        hx = cx + math.cos(ang) * radius * 0.72
        hy = cy + math.sin(ang) * radius * 0.72
        r_h = radius * 0.28
        draw.ellipse([hx - r_h, hy - r_h, hx + r_h, hy + r_h], fill=petal_hi)
    rc = radius * 0.34
    draw.ellipse([cx - rc, cy - rc, cx + rc, cy + rc], fill=center_col)


def build_grass_tuft() -> Image.Image:
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rng = random.Random(101)
    for i in range(26):
        x0 = SIZE * (0.28 + 0.44 * (i / 25.0)) + rng.uniform(-5, 5)
        spread = (x0 - SIZE * 0.5) * rng.uniform(1.3, 2.1)
        x_tip = x0 + spread
        y_tip = SIZE * rng.uniform(0.14, 0.46)
        w = rng.uniform(9.0, 15.0)
        shade = rng.uniform(0.82, 1.12)
        c_base = (int(42 * shade), int(84 * shade), int(34 * shade), 255)
        c_tip = (int(112 * shade), int(166 * shade), int(64 * shade), 255)
        _draw_blade(draw, x0, SIZE - 2, x_tip, y_tip, w, c_base, c_tip, bend=spread * 0.25)
    return img


def build_wildflower_tuft() -> Image.Image:
    img = build_grass_tuft()
    draw = ImageDraw.Draw(img)
    rng = random.Random(202)
    blossom_specs = [
        (56, 86, 20, (242, 238, 224, 255), (255, 255, 250, 255), (228, 174, 42, 255), 6),
        (114, 54, 22, (238, 192, 52, 255), (255, 224, 92, 255), (146, 86, 22, 255), 5),
        (178, 76, 21, (218, 74, 62, 255), (244, 114, 96, 255), (48, 34, 24, 255), 5),
        (88, 118, 17, (164, 122, 214, 255), (206, 172, 244, 255), (235, 204, 78, 255), 5),
        (152, 112, 18, (245, 240, 228, 255), (255, 255, 255, 255), (230, 170, 40, 255), 6),
        (206, 124, 16, (236, 184, 58, 255), (255, 218, 96, 255), (132, 74, 22, 255), 5),
    ]
    for fx, fy, rad, pc, ph, cc, n_petals in blossom_specs:
        _draw_blade(draw, fx + rng.uniform(-8, 8), SIZE - 2, fx, fy + 4, 7.5, (40, 78, 32, 255), (96, 148, 56, 255), bend=rng.uniform(-6, 6))
        _draw_flower(draw, fx, fy, rad, pc, ph, cc, petals=n_petals, rot=rng.uniform(0, math.tau))
    return img


def build_fern_frond() -> Image.Image:
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    for frond_idx, (x0, x_tip, y_tip, bend) in enumerate([
        (128, 44, 52, -18),
        (128, 212, 56, 18),
        (128, 128, 24, 4),
    ]):
        _draw_blade(draw, x0, SIZE - 2, x_tip, y_tip, 9.0, (34, 74, 30, 255), (86, 144, 54, 255), bend=bend)
        steps = 11
        xm = (x0 + x_tip) * 0.5 + bend
        ym = (SIZE - 2 + y_tip) * 0.5
        for s in range(2, steps):
            t = s / steps
            inv = 1.0 - t
            px = (inv * inv * x0) + (2.0 * inv * t * xm) + (t * t * x_tip)
            py = (inv * inv * (SIZE - 2)) + (2.0 * inv * t * ym) + (t * t * y_tip)
            pinna_len = (1.0 - t * 0.68) * (42.0 if frond_idx == 2 else 34.0)
            for side in (-1.0, 1.0):
                _draw_blade(
                    draw,
                    px,
                    py,
                    px + side * pinna_len,
                    py - pinna_len * 0.28,
                    15.0 * (1.0 - t * 0.35),
                    (36, 84, 32, 255),
                    (110, 168, 62, 255),
                    bend=-side * 2.0,
                )
    return img


def build_desert_scrub() -> Image.Image:
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rng = random.Random(404)
    # Dry sagebrush & reed stalks with olive-ochre foliage tufts
    for i in range(18):
        x0 = SIZE * (0.34 + 0.32 * (i / 17.0)) + rng.uniform(-4, 4)
        spread = (x0 - SIZE * 0.5) * rng.uniform(1.4, 2.4)
        x_tip = x0 + spread
        y_tip = SIZE * rng.uniform(0.18, 0.54)
        w = rng.uniform(7.0, 12.0)
        shade = rng.uniform(0.84, 1.12)
        c_base = (int(96 * shade), int(84 * shade), int(50 * shade), 255)
        c_tip = (int(156 * shade), int(148 * shade), int(88 * shade), 255)
        _draw_blade(draw, x0, SIZE - 2, x_tip, y_tip, w, c_base, c_tip, bend=spread * 0.3)
    for k in range(12):
        lx = SIZE * rng.uniform(0.24, 0.76)
        ly = SIZE * rng.uniform(0.32, 0.78)
        r = rng.uniform(9.0, 15.0)
        draw.ellipse([lx - r, ly - r * 0.7, lx + r, ly + r * 0.7], fill=(122, 134, 82, 255))
    return img


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    cards = [
        ("grass_tuft_card.png", build_grass_tuft),
        ("wildflower_card.png", build_wildflower_tuft),
        ("fern_frond_card.png", build_fern_frond),
        ("desert_scrub_card.png", build_desert_scrub),
    ]
    total = 0
    for filename, fn in cards:
        img = fn()
        # Crisp edge alpha smoothing while keeping cut-out sharp
        out_path = OUT_DIR / filename
        img.save(out_path, format="PNG", optimize=True)
        sz = out_path.stat().st_size
        total += sz
        print(f"Generated {filename:24s} | {sz:6d} bytes")
    print(f"Total foliage card PNG size: {total / 1024:.1f} KB")


if __name__ == "__main__":
    main()
