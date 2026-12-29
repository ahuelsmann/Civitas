#!/usr/bin/env python3
"""
Generate studio-grade 1024x1024 RGBA botanical foliage card textures + normal maps
+ birch bark PBR texture for Civitas 3 Diorama Comparison.

Produces crisp alpha-cutout branch/leaf/needle clusters (NEVER flat blobs):
  - leaf_oak_diff.png / leaf_oak_nor.png
  - leaf_birch_diff.png / leaf_birch_nor.png
  - needle_pine_diff.png / needle_pine_nor.png
  - bark_birch_diff.png / bark_birch_nor.png
"""

import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "godot" / "assets" / "foliage"
OUT_DIR.mkdir(parents=True, exist_ok=True)


def clamp(v, lo=0, hi=255):
    return max(lo, min(hi, int(v)))


def height_to_normal(height_img: Image.Image, strength: float = 2.6) -> Image.Image:
    w, h = height_img.size
    hp = height_img.load()
    nor = Image.new("RGB", (w, h), (128, 128, 255))
    npix = nor.load()
    for y in range(h):
        ym = max(0, y - 1)
        yp = min(h - 1, y + 1)
        for x in range(w):
            xm = max(0, x - 1)
            xp = min(w - 1, x + 1)
            dx = (hp[xp, y] - hp[xm, y]) / 255.0 * strength
            dy = (hp[x, yp] - hp[x, ym]) / 255.0 * strength
            nx, ny, nz = -dx, -dy, 1.0
            inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
            npix[x, y] = (
                clamp((nx * inv * 0.5 + 0.5) * 255),
                clamp((ny * inv * 0.5 + 0.5) * 255),
                clamp((nz * inv * 0.5 + 0.5) * 255),
            )
    return nor


def draw_oak_leaf(draw_c, draw_h, cx, cy, length, width, angle, base_col):
    # Lobed oak leaf polygon with 4 lobes per side
    pts = []
    steps = 28
    for i in range(steps + 1):
        t = i / steps  # 0 at stem, 1 at tip
        # Silhouette envelope
        env = math.sin(math.pi * (t ** 0.82))
        lobe = 0.72 + 0.28 * math.sin(t * math.pi * 7.5) ** 2
        if t < 0.12:
            lobe *= t / 0.12
        w = width * 0.5 * env * lobe
        lx = (t - 0.15) * length
        ly = w
        pts.append((lx, ly))
    for i in range(steps, -1, -1):
        t = i / steps
        env = math.sin(math.pi * (t ** 0.82))
        lobe = 0.72 + 0.28 * math.sin(t * math.pi * 7.5) ** 2
        if t < 0.12:
            lobe *= t / 0.12
        w = width * 0.5 * env * lobe
        lx = (t - 0.15) * length
        ly = -w
        pts.append((lx, ly))

    ca, sa = math.cos(angle), math.sin(angle)
    rpts = [(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts]

    # Slight dark outline for crisp leaf separation
    edge_col = (clamp(base_col[0] * 0.76), clamp(base_col[1] * 0.78), clamp(base_col[2] * 0.74), 255)
    draw_c.polygon(rpts, fill=base_col + (255,), outline=edge_col)
    draw_h.polygon(rpts, fill=190)

    # Central midrib vein + lateral veins
    x0 = cx + (-0.15 * length) * ca
    y0 = cy + (-0.15 * length) * sa
    x1 = cx + (0.80 * length) * ca
    y1 = cy + (0.80 * length) * sa
    vein_col = (clamp(base_col[0] * 1.18), clamp(base_col[1] * 1.16), clamp(base_col[2] * 0.92), 255)
    draw_c.line([(x0, y0), (x1, y1)], fill=vein_col, width=max(2, int(width * 0.045)))
    draw_h.line([(x0, y0), (x1, y1)], fill=235, width=max(2, int(width * 0.06)))


def draw_birch_leaf(draw_c, draw_h, cx, cy, length, width, angle, base_col):
    # Diamond/ovate serrated birch leaf
    pts = []
    steps = 22
    for i in range(steps + 1):
        t = i / steps
        env = math.sin(math.pi * (t ** 0.72)) * (1.0 - 0.25 * t)
        serr = 0.88 + 0.12 * (1 if i % 2 == 0 else 0)
        w = width * 0.5 * env * serr
        pts.append(((t - 0.1) * length, w))
    for i in range(steps, -1, -1):
        t = i / steps
        env = math.sin(math.pi * (t ** 0.72)) * (1.0 - 0.25 * t)
        serr = 0.88 + 0.12 * (1 if i % 2 == 0 else 0)
        w = width * 0.5 * env * serr
        pts.append(((t - 0.1) * length, -w))

    ca, sa = math.cos(angle), math.sin(angle)
    rpts = [(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts]
    edge_col = (clamp(base_col[0] * 0.80), clamp(base_col[1] * 0.82), clamp(base_col[2] * 0.76), 255)
    draw_c.polygon(rpts, fill=base_col + (255,), outline=edge_col)
    draw_h.polygon(rpts, fill=185)

    x0 = cx + (-0.1 * length) * ca
    y0 = cy + (-0.1 * length) * sa
    x1 = cx + (0.85 * length) * ca
    y1 = cy + (0.85 * length) * sa
    vein_col = (clamp(base_col[0] * 1.15), clamp(base_col[1] * 1.14), clamp(base_col[2] * 0.90), 255)
    draw_c.line([(x0, y0), (x1, y1)], fill=vein_col, width=max(1, int(width * 0.04)))
    draw_h.line([(x0, y0), (x1, y1)], fill=230, width=max(2, int(width * 0.05)))


def generate_oak_card():
    rng = random.Random(101)
    size = 1024
    col = Image.new("RGBA", (size, size), (52, 82, 34, 0))
    hgt = Image.new("L", (size, size), 0)
    dc = ImageDraw.Draw(col)
    dh = ImageDraw.Draw(hgt)

    # Central woody twig + 4 side twigs
    twigs = [
        [(512, 980), (508, 720), (520, 440), (506, 150)],
        [(510, 760), (350, 620), (210, 520)],
        [(514, 710), (690, 580), (830, 480)],
        [(518, 490), (340, 360), (200, 260)],
        [(516, 450), (700, 330), (820, 240)],
    ]
    for tw in twigs:
        for i in range(len(tw) - 1):
            w = max(5, 16 - i * 4)
            dc.line([tw[i], tw[i + 1]], fill=(88, 66, 44, 255), width=w)
            dh.line([tw[i], tw[i + 1]], fill=120, width=w)

    # Dense layered oak leaves along twigs (back-to-front for natural depth)
    leaves = []
    for tw in twigs:
        for i in range(len(tw) - 1):
            x0, y0 = tw[i]
            x1, y1 = tw[i + 1]
            seg_ang = math.atan2(y1 - y0, x1 - x0)
            for s in range(9):
                t = (s + 0.3) / 9.0
                px = x0 + (x1 - x0) * t + rng.uniform(-22, 22)
                py = y0 + (y1 - y0) * t + rng.uniform(-22, 22)
                side = -1 if s % 2 == 0 else 1
                ang = seg_ang + side * rng.uniform(0.45, 1.25) + rng.uniform(-0.2, 0.2)
                length = rng.uniform(130, 195)
                width = length * rng.uniform(0.50, 0.62)
                # Natural oak foliage palette (deep forest green to warm sunlit olive-green)
                shade = rng.uniform(0.76, 1.18)
                r = clamp(66 * shade + rng.uniform(-8, 14))
                g = clamp(108 * shade + rng.uniform(-10, 14))
                b = clamp(42 * shade + rng.uniform(-6, 8))
                leaves.append((px, py, length, width, ang, (r, g, b)))

    rng.shuffle(leaves)
    for px, py, length, width, ang, c in leaves:
        draw_oak_leaf(dc, dh, px, py, length, width, ang, c)

    nor = height_to_normal(hgt.filter(ImageFilter.GaussianBlur(1.2)), strength=2.8)
    col.save(OUT_DIR / "leaf_oak_diff.png")
    nor.save(OUT_DIR / "leaf_oak_nor.png")
    print("[OK] leaf_oak_diff.png + leaf_oak_nor.png")


def generate_birch_card():
    rng = random.Random(202)
    size = 1024
    col = Image.new("RGBA", (size, size), (84, 118, 46, 0))
    hgt = Image.new("L", (size, size), 0)
    dc = ImageDraw.Draw(col)
    dh = ImageDraw.Draw(hgt)

    twigs = [
        [(512, 980), (502, 680), (522, 380), (500, 120)],
        [(506, 760), (310, 620), (170, 500)],
        [(508, 720), (710, 570), (850, 440)],
        [(516, 480), (320, 340), (190, 220)],
        [(518, 430), (720, 300), (840, 190)],
    ]
    for tw in twigs:
        for i in range(len(tw) - 1):
            w = max(3, 10 - i * 3)
            dc.line([tw[i], tw[i + 1]], fill=(96, 78, 60, 255), width=w)
            dh.line([tw[i], tw[i + 1]], fill=115, width=w)

    leaves = []
    for tw in twigs:
        for i in range(len(tw) - 1):
            x0, y0 = tw[i]
            x1, y1 = tw[i + 1]
            seg_ang = math.atan2(y1 - y0, x1 - x0)
            for s in range(11):
                t = (s + 0.25) / 11.0
                px = x0 + (x1 - x0) * t + rng.uniform(-28, 28)
                py = y0 + (y1 - y0) * t + rng.uniform(-28, 28)
                side = -1 if s % 2 == 0 else 1
                ang = seg_ang + side * rng.uniform(0.35, 1.35)
                length = rng.uniform(95, 145)
                width = length * rng.uniform(0.60, 0.74)
                shade = rng.uniform(0.80, 1.18)
                # Bright spring birch green with subtle golden-yellow sunlit tips
                r = clamp(96 * shade + rng.uniform(-8, 18))
                g = clamp(134 * shade + rng.uniform(-10, 14))
                b = clamp(48 * shade + rng.uniform(-6, 8))
                leaves.append((px, py, length, width, ang, (r, g, b)))

    rng.shuffle(leaves)
    for px, py, length, width, ang, c in leaves:
        draw_birch_leaf(dc, dh, px, py, length, width, ang, c)

    nor = height_to_normal(hgt.filter(ImageFilter.GaussianBlur(1.1)), strength=2.4)
    col.save(OUT_DIR / "leaf_birch_diff.png")
    nor.save(OUT_DIR / "leaf_birch_nor.png")
    print("[OK] leaf_birch_diff.png + leaf_birch_nor.png")


def generate_pine_card():
    rng = random.Random(303)
    size = 1024
    col = Image.new("RGBA", (size, size), (36, 62, 34, 0))
    hgt = Image.new("L", (size, size), 0)
    dc = ImageDraw.Draw(col)
    dh = ImageDraw.Draw(hgt)

    # Pine bough radiating from bottom center outward in a natural fan
    boughs = [
        [(512, 970), (512, 650), (512, 330), (512, 110)],
        [(512, 820), (350, 680), (200, 560)],
        [(512, 820), (674, 680), (824, 560)],
        [(512, 620), (320, 480), (170, 360)],
        [(512, 620), (704, 480), (854, 360)],
        [(512, 420), (360, 290), (240, 200)],
        [(512, 420), (664, 290), (784, 200)],
    ]
    for bg in boughs:
        for i in range(len(bg) - 1):
            w = max(5, 14 - i * 3)
            dc.line([bg[i], bg[i + 1]], fill=(92, 62, 40, 255), width=w)
            dh.line([bg[i], bg[i + 1]], fill=125, width=w)

    # Dense radiating conifer needles along every bough
    for bg in boughs:
        for i in range(len(bg) - 1):
            x0, y0 = bg[i]
            x1, y1 = bg[i + 1]
            seg_ang = math.atan2(y1 - y0, x1 - x0)
            steps = 46
            for s in range(steps):
                t = s / float(steps)
                px = x0 + (x1 - x0) * t + rng.uniform(-6, 6)
                py = y0 + (y1 - y0) * t + rng.uniform(-6, 6)
                for side in (-1, 1):
                    for k in range(3):
                        ang = seg_ang + side * rng.uniform(0.35, 1.18) + rng.uniform(-0.12, 0.12)
                        nlen = rng.uniform(55, 118) * (1.0 - 0.25 * t)
                        ex = px + math.cos(ang) * nlen
                        ey = py + math.sin(ang) * nlen
                        shade = rng.uniform(0.72, 1.24)
                        r = clamp(34 * shade + rng.uniform(-4, 10))
                        g = clamp(74 * shade + rng.uniform(-8, 16))
                        b = clamp(38 * shade + rng.uniform(-5, 8))
                        dc.line([(px, py), (ex, ey)], fill=(r, g, b, 255), width=rng.randint(4, 7))
                        dh.line([(px, py), (ex, ey)], fill=rng.randint(170, 230), width=rng.randint(4, 6))

    nor = height_to_normal(hgt.filter(ImageFilter.GaussianBlur(1.0)), strength=3.0)
    col.save(OUT_DIR / "needle_pine_diff.png")
    nor.save(OUT_DIR / "needle_pine_nor.png")
    print("[OK] needle_pine_diff.png + needle_pine_nor.png")


def generate_birch_bark():
    rng = random.Random(404)
    w, h = 512, 1024
    col = Image.new("RGB", (w, h), (222, 218, 208))
    hgt = Image.new("L", (w, h), 185)
    dc = ImageDraw.Draw(col)
    dh = ImageDraw.Draw(hgt)

    # Subtle vertical paper-bark tonal bands
    for y in range(0, h, 4):
        shade = 216 + int(10 * math.sin(y * 0.035) + rng.uniform(-6, 6))
        dc.line([(0, y), (w, y)], fill=(clamp(shade), clamp(shade - 4), clamp(shade - 12)), width=4)

    # Characteristic dark horizontal birch lenticels and fissures
    for _ in range(260):
        x = rng.randint(0, w - 1)
        y = rng.randint(0, h - 1)
        lw = rng.randint(18, 95)
        lh = rng.randint(2, 7)
        dark = rng.randint(36, 78)
        dc.ellipse([x - lw // 2, y - lh // 2, x + lw // 2, y + lh // 2], fill=(dark + 8, dark + 4, dark))
        dh.ellipse([x - lw // 2, y - lh // 2, x + lw // 2, y + lh // 2], fill=80)

    # Dark rough base bark near bottom of trunk
    for _ in range(90):
        x = rng.randint(0, w - 1)
        y = rng.randint(int(h * 0.78), h - 1)
        rw = rng.randint(14, 48)
        rh = rng.randint(20, 65)
        dark = rng.randint(42, 72)
        dc.ellipse([x - rw // 2, y - rh // 2, x + rw // 2, y + rh // 2], fill=(dark + 6, dark + 2, dark - 4))
        dh.ellipse([x - rw // 2, y - rh // 2, x + rw // 2, y + rh // 2], fill=65)

    nor = height_to_normal(hgt.filter(ImageFilter.GaussianBlur(1.2)), strength=2.6)
    col.save(OUT_DIR / "bark_birch_diff.png")
    nor.save(OUT_DIR / "bark_birch_nor.png")
    print("[OK] bark_birch_diff.png + bark_birch_nor.png")


if __name__ == "__main__":
    generate_oak_card()
    generate_birch_card()
    generate_pine_card()
    generate_birch_bark()
