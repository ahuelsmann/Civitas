"""
Generate hand-painted stylized painterly textures (1024x1024) for Civitas 3 Ansatz B.
Style: Studio Ghibli / Zelda: BotW / Dorfromantik / Civ VI — crisp organic painted silhouettes,
rich warm-to-cool color gradients, and subtle gouache brushwork (zero noisy photo static).
"""
import math
import os
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = os.path.dirname(os.path.abspath(__file__))


def lerp(a, b, t):
    return a + (b - a) * t


def lerp_rgb(c1, c2, t):
    return tuple(int(max(0, min(255, round(lerp(a, b, t))))) for a, b in zip(c1, c2))


def draw_painted_leaf(draw, cx, cy, length, width, angle, base_col, tip_col, vein_col, shape="oak"):
    """Draw a single crisp, stylized painted leaf with soft gradient via layered polygons."""
    cos_a = math.cos(angle)
    sin_a = math.sin(angle)

    def to_world(lx, ly):
        return (cx + lx * cos_a - ly * sin_a, cy + lx * sin_a + ly * cos_a)

    pts = []
    steps = 28
    for i in range(steps):
        t = i / steps * 2.0 * math.pi
        if shape == "oak":
            # Broad organic Ghibli/oak lobed leaf silhouette
            u = (1.0 - math.cos(t)) * 0.5  # 0 at base, 1 at tip
            s = math.sin(t)
            lobe = 1.0 + 0.16 * math.sin(u * math.pi * 5.0) * (1.0 - 0.5 * abs(u - 0.55))
            profile = math.sin(u * math.pi) ** 0.72 * lobe
            lx = (u - 0.12) * length
            ly = s * width * 0.5 * profile
        elif shape == "birch":
            # Crisp teardrop/diamond birch leaf
            u = (1.0 - math.cos(t)) * 0.5
            s = math.sin(t)
            profile = (math.sin(u * math.pi) ** 0.85) * (1.15 - 0.45 * u)
            lx = (u - 0.1) * length
            ly = s * width * 0.5 * profile
        else:
            # Stylized spruce/pine needle tuft frond
            u = (1.0 - math.cos(t)) * 0.5
            s = math.sin(t)
            serr = 1.0 + 0.28 * math.sin(u * math.pi * 9.0)
            profile = (math.sin(u * math.pi) ** 0.65) * serr
            lx = (u - 0.08) * length
            ly = s * width * 0.5 * profile
        pts.append(to_world(lx, ly))

    # Base leaf fill
    draw.polygon(pts, fill=base_col + (255,))

    # Inner sunlit painted dab (upper 65% of leaf)
    inner_pts = []
    for i in range(steps):
        t = i / steps * 2.0 * math.pi
        u = (1.0 - math.cos(t)) * 0.5
        s = math.sin(t)
        u_hi = 0.22 + u * 0.74
        profile = (math.sin(u * math.pi) ** 0.8) * 0.72
        lx = (u_hi - 0.12) * length
        ly = s * width * 0.5 * profile
        inner_pts.append(to_world(lx, ly))
    mid_col = lerp_rgb(base_col, tip_col, 0.55)
    draw.polygon(inner_pts, fill=mid_col + (255,))

    # Sunlit gouache tip highlight
    tip_pts = []
    for i in range(steps):
        t = i / steps * 2.0 * math.pi
        u = (1.0 - math.cos(t)) * 0.5
        s = math.sin(t)
        u_hi = 0.50 + u * 0.46
        profile = (math.sin(u * math.pi) ** 0.85) * 0.52
        lx = (u_hi - 0.12) * length
        ly = s * width * 0.5 * profile
        tip_pts.append(to_world(lx, ly))
    draw.polygon(tip_pts, fill=tip_col + (255,))

    # Subtle painted midrib vein
    p0 = to_world(-0.08 * length, 0)
    p1 = to_world(0.76 * length, 0)
    draw.line([p0, p1], fill=vein_col + (200,), width=max(2, int(width * 0.045)))


def generate_leaf_cluster(filename, palette, shape="oak", seed=42):
    """Create a lush, dense 1024x1024 RGBA stylized leaf cluster card."""
    rng = random.Random(seed)
    size = 1024
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img, "RGBA")

    cx, cy = size * 0.5, size * 0.5

    # 3 layered rings of painted leaves: deep inner shadow -> rich midtone -> bright sunlit outer tips
    layers = [
        # (count, r_min, r_max, len_range, wid_range, shade_t)
        (10, 40, 140, (240, 310), (150, 210), 0.05),
        (14, 110, 230, (220, 290), (135, 195), 0.48),
        (12, 160, 285, (185, 250), (115, 170), 0.88),
    ]
    if shape == "pine":
        layers = [
            (12, 30, 130, (280, 360), (95, 135), 0.08),
            (16, 95, 220, (240, 320), (85, 120), 0.50),
            (14, 140, 270, (190, 260), (75, 105), 0.90),
        ]

    deep, mid, bright, vein = palette

    for count, r_min, r_max, len_rng, wid_rng, shade_t in layers:
        for i in range(count):
            ang = (i / count) * 2.0 * math.pi + rng.uniform(-0.28, 0.28)
            rad = rng.uniform(r_min, r_max)
            lx = cx + math.cos(ang) * rad
            ly = cy + math.sin(ang) * rad
            # Keep leaves comfortably inside texture bounds
            lx = max(210, min(size - 210, lx))
            ly = max(210, min(size - 210, ly))
            length = rng.uniform(*len_rng)
            width = rng.uniform(*wid_rng)
            # Slight color variation per leaf
            t0 = max(0.0, min(1.0, shade_t + rng.uniform(-0.14, 0.14)))
            t1 = max(0.0, min(1.0, t0 + 0.32))
            if t0 < 0.5:
                base_col = lerp_rgb(deep, mid, t0 * 2.0)
            else:
                base_col = lerp_rgb(mid, bright, (t0 - 0.5) * 2.0)
            if t1 < 0.5:
                tip_col = lerp_rgb(deep, mid, t1 * 2.0)
            else:
                tip_col = lerp_rgb(mid, bright, (t1 - 0.5) * 2.0)

            leaf_ang = ang + rng.uniform(-0.35, 0.35)
            draw_painted_leaf(draw, lx, ly, length, width, leaf_ang, base_col, tip_col, vein, shape=shape)

    # Slight RGB dilation into transparent border to prevent dark mipmap fringes!
    arr = np.array(img, dtype=np.uint8)
    alpha = arr[:, :, 3]
    rgb = Image.fromarray(arr[:, :, :3], "RGB")
    rgb_blur = np.array(rgb.filter(ImageFilter.GaussianBlur(radius=6)), dtype=np.uint8)
    mask = alpha < 16
    arr[mask, :3] = rgb_blur[mask]
    # Keep crisp alpha edge
    out = Image.fromarray(arr, "RGBA")
    out.save(os.path.join(OUT_DIR, filename))
    print(f"Saved {filename}")


def generate_brushstroke_tile():
    """Seamless 1024x1024 painterly gouache brushstroke value map + matching impasto normal map."""
    rng = random.Random(108)
    size = 1024
    # Neutral mid-grey canvas
    canvas = Image.new("L", (size, size), 128)
    draw = ImageDraw.Draw(canvas)

    # Draw 1800 wrapped directional painterly brush dabs
    for _ in range(1800):
        x = rng.uniform(0, size)
        y = rng.uniform(0, size)
        ang = rng.uniform(-0.35, 0.35) + math.sin(x / size * math.pi * 2.0) * 0.25
        length = rng.uniform(36, 95)
        width = rng.uniform(12, 32)
        val = int(rng.gauss(128, 22))
        val = max(72, min(188, val))

        cos_a, sin_a = math.cos(ang), math.sin(ang)
        pts = []
        for k in range(12):
            th = k / 12.0 * 2.0 * math.pi
            lx = math.cos(th) * length * 0.5
            ly = math.sin(th) * width * 0.5
            pts.append((lx * cos_a - ly * sin_a, lx * sin_a + ly * cos_a))

        # Tile wrap across edges
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                px = x + ox
                py = y + oy
                if -100 <= px <= size + 100 and -100 <= py <= size + 100:
                    wpts = [(px + dx, py + dy) for dx, dy in pts]
                    draw.polygon(wpts, fill=val)

    canvas = canvas.filter(ImageFilter.GaussianBlur(radius=1.6))
    arr = np.array(canvas, dtype=np.float32) / 255.0

    # Save RGB grayscale brushstroke value tile
    val_u8 = np.clip(arr * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(np.stack([val_u8, val_u8, val_u8], axis=-1), "RGB").save(
        os.path.join(OUT_DIR, "brushstroke_tile.png")
    )
    print("Saved brushstroke_tile.png")

    # Derive subtle seamless impasto normal map from brushstroke height
    gx = (np.roll(arr, -1, axis=1) - np.roll(arr, 1, axis=1)) * 2.2
    gy = (np.roll(arr, -1, axis=0) - np.roll(arr, 1, axis=0)) * 2.2
    nz = np.ones_like(arr)
    norm = np.sqrt(gx * gx + gy * gy + nz * nz)
    nx = (-gx / norm) * 0.5 + 0.5
    ny = (-gy / norm) * 0.5 + 0.5
    nz = (nz / norm) * 0.5 + 0.5
    nmap = np.clip(np.stack([nx, ny, nz], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(nmap, "RGB").save(os.path.join(OUT_DIR, "brushstroke_normal.png"))
    print("Saved brushstroke_normal.png")


def generate_bark_textures():
    """Generate warm painterly oak bark and creamy-ivory birch bark."""
    size = 1024
    # 1. Warm Stylized Oak Bark
    rng = random.Random(77)
    img = Image.new("RGB", (size, size), (112, 82, 58))
    draw = ImageDraw.Draw(img)
    for _ in range(950):
        x = rng.uniform(0, size)
        y = rng.uniform(0, size)
        w = rng.uniform(10, 34)
        h = rng.uniform(90, 280)
        tone = rng.random()
        if tone < 0.35:
            col = lerp_rgb((74, 52, 38), (96, 68, 48), rng.random())
        elif tone < 0.80:
            col = lerp_rgb((105, 77, 54), (138, 102, 72), rng.random())
        else:
            col = lerp_rgb((148, 114, 82), (172, 138, 100), rng.random())
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                if -60 <= x + ox <= size + 60 and -300 <= y + oy <= size + 300:
                    draw.rounded_rectangle(
                        [x + ox - w * 0.5, y + oy - h * 0.5, x + ox + w * 0.5, y + oy + h * 0.5],
                        radius=w * 0.45,
                        fill=col,
                    )
    img = img.filter(ImageFilter.GaussianBlur(radius=1.2))
    img.save(os.path.join(OUT_DIR, "bark_stylized.png"))
    print("Saved bark_stylized.png")

    # 2. Creamy Stylized Birch Bark
    rng = random.Random(88)
    img = Image.new("RGB", (size, size), (235, 226, 208))
    draw = ImageDraw.Draw(img)
    # Soft vertical painterly ivory strokes
    for _ in range(320):
        x = rng.uniform(0, size)
        y = rng.uniform(0, size)
        w = rng.uniform(24, 70)
        h = rng.uniform(120, 320)
        col = lerp_rgb((218, 206, 186), (246, 240, 228), rng.random())
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                if -80 <= x + ox <= size + 80 and -340 <= y + oy <= size + 340:
                    draw.rounded_rectangle(
                        [x + ox - w * 0.5, y + oy - h * 0.5, x + ox + w * 0.5, y + oy + h * 0.5],
                        radius=w * 0.4,
                        fill=col,
                    )
    # Horizontal charcoal/warm-umber lenticel dashes
    for _ in range(280):
        x = rng.uniform(0, size)
        y = rng.uniform(0, size)
        w = rng.uniform(28, 120)
        h = rng.uniform(4, 14)
        col = lerp_rgb((58, 52, 48), (112, 96, 82), rng.random())
        for ox in (-size, 0, size):
            if -140 <= x + ox <= size + 140:
                draw.rounded_rectangle(
                    [x + ox - w * 0.5, y - h * 0.5, x + ox + w * 0.5, y + h * 0.5],
                    radius=h * 0.45,
                    fill=col,
                )
    img = img.filter(ImageFilter.GaussianBlur(radius=0.8))
    img.save(os.path.join(OUT_DIR, "bark_birch_stylized.png"))
    print("Saved bark_birch_stylized.png")


def generate_foam_painterly():
    """Seamless 512x512 stylized swirling Ghibli water foam & caustic mask."""
    size = 512
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size * 2.0 * math.pi
    # Layered organic cellular/wave rings
    v = (
        0.42 * np.sin(x * 3.0 + np.sin(y * 2.0) * 1.4)
        + 0.32 * np.cos(y * 4.0 - np.cos(x * 3.0) * 1.2)
        + 0.26 * np.sin((x + y) * 5.0 + np.sin((x - y) * 3.0))
    )
    # Convert to bright foam web ridges
    ridge = 1.0 - np.abs(v)
    ridge = np.clip((ridge - 0.52) / 0.42, 0.0, 1.0) ** 1.6
    u8 = np.clip(ridge * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(np.stack([u8, u8, u8], axis=-1), "RGB").save(
        os.path.join(OUT_DIR, "foam_painterly.png")
    )
    print("Saved foam_painterly.png")


if __name__ == "__main__":
    # Vibrant Ghibli emerald oak (deep teal-green -> lush spring emerald -> warm sunlit lime-gold)
    generate_leaf_cluster(
        "leaf_cluster_oak.png",
        palette=((34, 102, 74), (72, 162, 78), (168, 212, 92), (195, 224, 118)),
        shape="oak",
        seed=42,
    )
    # Sunlit copper-gold autumn birch (warm burnt-amber -> radiant gold -> creamy sunlit yellow)
    generate_leaf_cluster(
        "leaf_cluster_birch.png",
        palette=((186, 94, 34), (234, 166, 46), (252, 226, 106), (255, 240, 152)),
        shape="birch",
        seed=101,
    )
    # Lush alpine spruce/pine (deep cool pine-teal -> rich forest-spruce -> sunlit sage-emerald)
    generate_leaf_cluster(
        "leaf_cluster_pine.png",
        palette=((26, 74, 68), (52, 126, 92), (112, 178, 116), (144, 198, 138)),
        shape="pine",
        seed=202,
    )
    generate_brushstroke_tile()
    generate_bark_textures()
    generate_foam_painterly()
    print("All painterly textures generated successfully.")
