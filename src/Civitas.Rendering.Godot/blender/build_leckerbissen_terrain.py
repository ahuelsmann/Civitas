# Civitas #115 Stage 2 — "Grafischer Leckerbissen" 5x5 Terrain & Coastline SDF Generator
# Blender 5.3.1 headless script consuming C# WorldMapBlueprint JSON:
#   Input:  data/showcase_5x5_leckerbissen.json
#   Output:
#     - assets/glb/terrain_leckerbissen_5x5.glb (220x220 sculpted organic-coastline + river terrain)
#     - data/terrain_heightmap.bin (float32 220x220 exact heights for Godot grounding)
#     - data/terrain_heightmap.json (bounds, hex centers, river spline points)
#     - data/coast_sdf.bin (float32 512x512 continuous signed distance to organic coastline)
#     - assets/textures/coast_sdf.png (512x512 RGBA: R=coast_sdf, G=water_depth, B=river_mask, A=land_mask)
#     - assets/textures/splat_a.png (512x512 RGBA: R=Grass, G=ForestHumus, B=GraniteRock, A=SnowIce)
#     - assets/textures/splat_b.png (512x512 RGBA: R=GoldenSand, G=SwampMud, B=WheatLoam, A=RiverPebble)

import bpy
import bmesh
import math
import json
import struct
import os
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
DATA_DIR = os.path.join(PROJECT_DIR, "data")
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
TEX_DIR = os.path.join(PROJECT_DIR, "assets", "textures")
os.makedirs(DATA_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)

BLUEPRINT_PATH = os.path.join(DATA_DIR, "showcase_5x5_leckerbissen.json")
with open(BLUEPRINT_PATH, "r", encoding="utf-8-sig") as fp:
    BLUEPRINT = json.load(fp)

HEX_RADIUS = 3.20
SQRT3 = math.sqrt(3.0)
HEX_DX = SQRT3 * HEX_RADIUS       # ~5.54256 m
HEX_DZ = 1.5 * HEX_RADIUS         #  4.80000 m

WIDTH = int(BLUEPRINT.get("width", 5))
HEIGHT = int(BLUEPRINT.get("height", 5))
OFFSET_X = ((WIDTH - 1) * 0.5 + 0.25) * HEX_DX
OFFSET_Z = ((HEIGHT - 1) * 0.5) * HEX_DZ

GRID_N = 220
TEX_N = 512
MIN_X, MAX_X = -24.0, 24.0
MIN_Z, MAX_Z = -21.0, 21.0


def hex_center(q: int, r: int):
    wx = HEX_DX * (q + 0.5 * (r & 1)) - OFFSET_X
    wz = HEX_DZ * r - OFFSET_Z
    return wx, wz


TILES = []
TILE_MAP = {}
LAND_TILES = []
for t in BLUEPRINT["tiles"]:
    q = int(t["coord"]["q"])
    r = int(t["coord"]["r"])
    cx, cz = hex_center(q, r)
    entry = {
        "q": q,
        "r": r,
        "biome": t["biome"],
        "elevation": t["elevation"],
        "resource": t["resource"],
        "hasRiver": bool(t["hasRiver"]),
        "heightOffset": float(t.get("heightOffset", 0.0)),
        "rotationDegrees": float(t.get("rotationDegrees", 0.0)),
        "cx": round(cx, 5),
        "cz": round(cz, 5),
    }
    TILES.append(entry)
    TILE_MAP[(q, r)] = entry
    if entry["biome"] != "ocean":
        LAND_TILES.append(entry)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    if e1 == e0:
        return 0.0
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smin(a, b, k):
    """Polynomial smooth minimum for organic blob union."""
    h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0)
    return b * (1.0 - h) + a * h - k * h * (1.0 - h)


def fbm(x, z):
    v = 0.0
    v += 0.50 * math.sin(x * 0.42 + 0.7) * math.cos(z * 0.39 - 0.5)
    v += 0.27 * math.sin(x * 0.91 - z * 0.74 + 1.8)
    v += 0.14 * math.cos(x * 1.87 + z * 1.63 - 0.9)
    v += 0.06 * math.sin(x * 3.71 - z * 3.29 + 2.3)
    v += 0.03 * math.cos(x * 7.13 + z * 6.41 - 1.1)
    return v


def ridged_noise(x, z):
    n1 = 1.0 - abs(math.sin(x * 0.85 + z * 0.55 + 0.4 * math.cos(z * 1.2)))
    n2 = 1.0 - abs(math.cos(x * 1.65 - z * 1.35 + 0.35 * math.sin(x * 1.5)))
    n3 = 1.0 - abs(math.sin(x * 3.10 + z * 2.80 - 0.6))
    return n1 * 0.55 + n2 * 0.30 + n3 * 0.15


def hex_norm_dist(dx, dz, radius=HEX_RADIUS):
    ax = abs(dx)
    az = abs(dz)
    apothem = radius * 0.86602540378
    return max(ax, ax * 0.5 + az * 0.86602540378) / apothem


# ---------------------------------------------------------------------------
# Build Continuous Meandering Mountain-to-Sea River Spline from C# RiverPath
# ---------------------------------------------------------------------------
def build_river_spline():
    raw_pts = []
    river_coords = BLUEPRINT.get("riverPath", [])
    for idx, rc in enumerate(river_coords):
        cx, cz = hex_center(int(rc["q"]), int(rc["r"]))
        # Start on southern flank of (2,0) alpine peak so it cascades down the mountain!
        if idx == 0:
            raw_pts.append((cx + 0.15, cz + 1.35))
        else:
            # Gentle organic meander offset per waypoint
            meander = 0.58 * math.sin(idx * 1.85 + 0.6)
            raw_pts.append((cx + meander, cz))
    # Extend river mouth smoothly out into the southern coastal bay & ocean
    if len(raw_pts) >= 2:
        lx, lz = raw_pts[-1]
        px, pz = raw_pts[-2]
        dx, dz = lx - px, lz - pz
        mag = max(math.hypot(dx, dz), 0.001)
        raw_pts.append((lx + (dx / mag) * 2.8 - 0.6, lz + (dz / mag) * 2.8 + 1.4))
        raw_pts.append((lx + (dx / mag) * 5.2 - 1.0, lz + (dz / mag) * 5.2 + 2.8))

    # Catmull-Rom dense sampling (120 segments)
    pts = [raw_pts[0]] + raw_pts + [raw_pts[-1]]
    dense = []
    steps_per_seg = 18
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for s in range(steps_per_seg):
            t = s / float(steps_per_seg)
            t2 = t * t
            t3 = t2 * t
            x = 0.5 * (
                (2.0 * p1[0])
                + (-p0[0] + p2[0]) * t
                + (2.0 * p0[0] - 5.0 * p1[0] + 4.0 * p2[0] - p3[0]) * t2
                + (-p0[0] + 3.0 * p1[0] - 3.0 * p2[0] + p3[0]) * t3
            )
            z = 0.5 * (
                (2.0 * p1[1])
                + (-p0[1] + p2[1]) * t
                + (2.0 * p0[1] - 5.0 * p1[1] + 4.0 * p2[1] - p3[1]) * t2
                + (-p0[1] + 3.0 * p1[1] - 3.0 * p2[1] + p3[1]) * t3
            )
            dense.append((x, z))
    dense.append(raw_pts[-1])
    return dense


RIVER_SPLINE = build_river_spline()


def eval_river_dist_and_t(x, z):
    """Returns (min_distance_to_river_m, normalized_progress_0_to_1)."""
    best_d2 = 1e9
    best_idx = 0
    n = len(RIVER_SPLINE)
    for i in range(n - 1):
        ax, az = RIVER_SPLINE[i]
        bx, bz = RIVER_SPLINE[i + 1]
        abx, abz = bx - ax, bz - az
        ab2 = abx * abx + abz * abz
        if ab2 < 1e-8:
            t = 0.0
        else:
            t = clamp(((x - ax) * abx + (z - az) * abz) / ab2, 0.0, 1.0)
        px = ax + abx * t
        pz = az + abz * t
        d2 = (x - px) ** 2 + (z - pz) ** 2
        if d2 < best_d2:
            best_d2 = d2
            best_idx = i + t
    return math.sqrt(best_d2), best_idx / max(float(n - 1), 1.0)


# ---------------------------------------------------------------------------
# Pillar 1: 100% Organic Rounded Coastline SDF (ZERO 6-Sided Cookie-Cutter!)
# ---------------------------------------------------------------------------
def eval_coast_sdf(x, z):
    """
    Continuous signed distance to the organic island shoreline in meters.
    Negative = inside land, 0 = shoreline, Positive = ocean.
    Uses polynomial smooth-min of circular tile blobs + domain-warped fBM coves!
    """
    # Domain warp creates natural bays, sandy coves & rocky headlands
    wx = x + 1.05 * fbm(x * 0.34 + 1.4, z * 0.34 - 2.1)
    wz = z + 1.05 * fbm(x * 0.34 - 3.2, z * 0.34 + 0.8)

    d = 99.0
    for tile in LAND_TILES:
        dx = wx - tile["cx"]
        dz = wz - tile["cz"]
        # Slightly smaller blob radius on coastalCove to create natural inward curved sandy bays!
        r_blob = 3.15 if tile["biome"] != "coastalCove" else 2.55
        if tile["biome"] in ("alpineMountain", "snowGlacier", "rockyMesa"):
            r_blob = 3.30
        dist_circle = math.hypot(dx, dz) - r_blob
        d = smin(d, dist_circle, 1.75)

    # Fine shoreline detail (small rocky promontories & beach scallops)
    d += 0.36 * fbm(x * 0.72 + 4.3, z * 0.72 - 1.9)
    return d


def eval_height_and_splats(x, z):
    coast_sdf = eval_coast_sdf(x, z)
    # Smooth organic coastal shelf: land plateau (+0.52m) -> gentle golden beach (0.0m) -> shallow turquoise shelf (-0.8m) -> deep ocean (-4.2m)
    land_mask = 1.0 - smoothstep(-0.85, 0.75, coast_sdf)
    shelf_mask = 1.0 - smoothstep(0.35, 3.60, coast_sdf)

    deep_floor = -4.20 + 0.16 * fbm(x * 0.32, z * 0.32)
    shallow_shelf = -0.68 + 0.12 * fbm(x * 0.55, z * 0.55)
    land_base = 0.50 + 0.14 * fbm(x * 0.58, z * 0.58)

    h = deep_floor + (shallow_shelf - deep_floor) * shelf_mask
    h = h + (land_base - h) * land_mask

    # Biome weights
    w_grass = 0.0
    w_forest = 0.0
    w_rock = 0.0
    w_snow = 0.0
    w_sand = 0.0
    w_swamp = 0.0
    w_wheat = 0.0
    w_pebble = 0.0

    couloir_accum = 0.0
    ridge_accum = 0.0

    # Organic domain warp for seamless biome ground blending
    bwx = x + 0.42 * fbm(x * 0.65 + 3.1, z * 0.65 - 1.7)
    bwz = z + 0.42 * fbm(x * 0.65 - 2.3, z * 0.65 + 4.1)

    total_bw = 0.0
    for tile in LAND_TILES:
        cx, cz = tile["cx"], tile["cz"]
        biome = tile["biome"]
        q, r = tile["q"], tile["r"]
        dx = x - cx
        dz = z - cz
        dist = math.hypot(dx, dz)
        hd = hex_norm_dist(dx, dz)

        wd = math.hypot(bwx - cx, bwz - cz)
        bw = math.exp(-(wd * wd) / (2.0 * (2.15 * 2.15)))
        total_bw += bw

        # --- Pillar 3: 3 Distinct Chiseled, Fluted, Eroded 2K-Granite Alpine Peaks ---
        if biome == "alpineMountain":
            # Central Hero Alpine Peak (2,0): +5.35 m chiseled Matterhorn pyramid!
            m_env = 1.0 - smoothstep(0.0, 1.05, dist / 3.35)
            if m_env > 0.001:
                ang = math.atan2(dz, dx)
                # 5 sharp branching arêtes + deep fluted vertical erosion couloirs between them
                arete5 = math.pow(abs(math.cos(ang * 2.5 + 0.35)), 0.52)
                arete3 = math.pow(abs(math.sin(ang * 1.5 - 0.55)), 0.62)
                flute = math.pow(abs(math.sin(ang * 7.5 + 0.8 * math.sin(dist * 1.4))), 0.85)
                couloir = (1.0 - arete5) * smoothstep(0.15, 0.85, m_env)
                ridge_fac = 0.52 + 0.44 * arete5 + 0.14 * arete3 - 0.10 * (1.0 - flute)
                crag = 0.72 * math.pow(ridged_noise(x * 1.35, z * 1.35), 1.45)
                peak = math.pow(m_env, 1.22) * 4.55 * ridge_fac + crag * m_env
                # Dramatic twin crag shoulder on NW flank
                d_sh = math.hypot(dx + 1.15, dz + 0.60)
                sh_env = math.exp(-(d_sh * d_sh) / 1.10) * m_env
                shoulder = 2.95 * sh_env + 0.35 * ridged_noise(x * 1.6, z * 1.6) * sh_env
                h += max(peak, shoulder)
                couloir_accum = max(couloir_accum, couloir)
                ridge_accum = max(ridge_accum, arete5 * m_env)

        elif biome == "snowGlacier":
            # Western Glacial Alpine Peak (1,0): +4.45 m chiseled peak + snowfield cirque!
            m_env = 1.0 - smoothstep(0.0, 1.05, dist / 3.25)
            if m_env > 0.001:
                ang = math.atan2(dz, dx)
                arete4 = math.pow(abs(math.cos(ang * 2.0 + 0.92)), 0.55)
                flute = math.pow(abs(math.cos(ang * 6.0 - 0.4)), 0.85)
                couloir = (1.0 - arete4) * smoothstep(0.15, 0.85, m_env)
                ridge_fac = 0.56 + 0.40 * arete4 - 0.09 * (1.0 - flute)
                crag = 0.58 * math.pow(ridged_noise(x * 1.25 + 1.7, z * 1.25), 1.4)
                peak = math.pow(m_env, 1.24) * 3.75 * ridge_fac + crag * m_env
                h += peak
                couloir_accum = max(couloir_accum, couloir)
                ridge_accum = max(ridge_accum, arete4 * m_env)

        elif biome == "pineTaiga" and q == 3 and r == 0:
            # Eastern Alpine Peak (3,0): +4.25 m chiseled granite crest tapering into pine foothills!
            # Offset peak slightly north so southern slope is lush pine taiga!
            pdx = dx
            pdz = dz + 0.45
            pdist = math.hypot(pdx, pdz)
            m_env = 1.0 - smoothstep(0.0, 1.05, pdist / 3.15)
            if m_env > 0.001:
                ang = math.atan2(pdz, pdx)
                arete4 = math.pow(abs(math.cos(ang * 2.0 + 2.10)), 0.54)
                flute = math.pow(abs(math.sin(ang * 6.5 + 0.5)), 0.85)
                couloir = (1.0 - arete4) * smoothstep(0.15, 0.85, m_env)
                ridge_fac = 0.54 + 0.42 * arete4 - 0.08 * (1.0 - flute)
                crag = 0.62 * math.pow(ridged_noise(x * 1.30 - 1.2, z * 1.30), 1.4)
                peak = math.pow(m_env, 1.26) * 3.55 * ridge_fac + crag * m_env
                h += peak
                couloir_accum = max(couloir_accum, couloir)
                ridge_accum = max(ridge_accum, arete4 * m_env)

        elif biome == "goldHill":
            gh_env = 1.0 - smoothstep(0.0, 0.95, hd)
            if gh_env > 0.001:
                raw_hill = math.pow(gh_env, 1.15) * 1.48
                terrace = raw_hill + 0.10 * math.sin(raw_hill * 7.2)
                h += terrace + 0.18 * ridged_noise(x * 1.25, z * 1.25) * gh_env

        elif biome == "rockyMesa":
            rm_env = 1.0 - smoothstep(0.24, 0.92, hd)
            if rm_env > 0.001:
                mesa_h = 1.55 * smoothstep(0.0, 0.60, rm_env)
                strata = 0.12 * math.sin(mesa_h * 9.5) * (1.0 - smoothstep(0.55, 0.85, rm_env))
                h += mesa_h + strata + 0.14 * fbm(x * 1.4, z * 1.4) * rm_env

        elif biome == "wineHills":
            wh_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if wh_env > 0.001:
                # Curved sunlit terraced vineyard hillside!
                slope_s = clamp((-dz + 2.0) / 4.0, 0.0, 1.0)
                base_slope = (0.38 + 0.78 * slope_s) * wh_env
                curved_r = math.hypot(dx - 0.6, dz + 2.2)
                terraces = 0.065 * math.sin(curved_r * 4.4) * wh_env
                h += base_slope + terraces

        elif biome == "crystalPond":
            basin_r = 2.08 + 0.24 * math.sin(math.atan2(dz, dx) * 3.0 + 1.2)
            basin_t = 1.0 - smoothstep(basin_r * 0.44, basin_r * 1.12, dist)
            rim_t = math.exp(-((dist - basin_r * 1.08) ** 2) / 0.55)
            h = h * (1.0 - basin_t) + (-0.64 + 0.06 * fbm(x * 1.8, z * 1.8)) * basin_t
            h += 0.15 * rim_t

        elif biome == "mistySwamp":
            sw_r = 2.18 + 0.26 * math.cos(math.atan2(dz, dx) * 4.0 + 0.6)
            sw_t = 1.0 - smoothstep(sw_r * 0.42, sw_r * 1.12, dist)
            h = h * (1.0 - sw_t) + (-0.28 + 0.04 * fbm(x * 2.0, z * 2.0)) * sw_t
            for hx, hz, hr in [(-0.9, -0.7, 0.65), (0.85, -0.55, 0.60), (-0.55, 0.95, 0.62), (0.95, 0.85, 0.58)]:
                dh = math.hypot(dx - hx, dz - hz)
                h += 0.44 * math.exp(-(dh * dh) / (hr * hr * 0.65))

        elif biome == "desertDunes":
            dd_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if dd_env > 0.001:
                dune = 0.48 * math.sin(dx * 1.35 + dz * 0.85 + 0.55 * math.cos(dz * 1.5)) + 0.20 * math.cos(dx * 2.4 - dz * 1.8)
                h += (0.28 + dune) * dd_env

        elif biome == "desertOasis":
            oo_env = 1.0 - smoothstep(0.0, 0.96, hd)
            pool_r = 1.38 + 0.14 * math.sin(math.atan2(dz, dx) * 3.0)
            pool_t = 1.0 - smoothstep(pool_r * 0.44, pool_r * 1.12, dist)
            dune_rim = 0.36 * math.exp(-((dist - 2.10) ** 2) / 0.85) * oo_env
            h += dune_rim
            h = h * (1.0 - pool_t) + (-0.42 + 0.04 * fbm(x * 2.0, z * 2.0)) * pool_t

        elif biome == "coastalCove":
            # Gentle curved golden beach bay sloping smoothly into turquoise sea!
            cove_r = 2.05
            cove_t = 1.0 - smoothstep(0.45, cove_r * 1.18, math.hypot(dx, dz - 0.55))
            h = h * (1.0 - cove_t) + (-0.36 + 0.05 * fbm(x * 1.5, z * 1.5)) * cove_t

        elif biome in ("oakForest", "birchForest", "pineTaiga", "tropicalJungle"):
            f_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if f_env > 0.001:
                h += (0.16 + 0.18 * fbm(x * 0.95 + q, z * 0.95 + r)) * f_env

        elif biome in ("wildflowerMeadow", "goldenWheat"):
            m_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if m_env > 0.001:
                h += (0.08 + 0.10 * fbm(x * 0.85, z * 0.85)) * m_env

        # --- Splat Material Accumulation ---
        if biome == "alpineMountain":
            w_rock += bw * 1.15
        elif biome == "snowGlacier":
            w_snow += bw * 1.05
            w_rock += bw * 0.35
        elif biome == "pineTaiga":
            if q == 3 and r == 0:
                w_rock += bw * 0.65
                w_forest += bw * 0.70
            else:
                w_forest += bw * 1.15
        elif biome in ("oakForest", "birchForest", "tropicalJungle"):
            # Rich dark forest humus beneath EVERY woodland!
            w_forest += bw * 1.25
        elif biome == "wildflowerMeadow":
            w_grass += bw * 1.15
        elif biome == "wineHills":
            w_grass += bw * 0.78
            w_wheat += bw * 0.32
        elif biome == "goldenWheat":
            w_wheat += bw * 1.15
            w_grass += bw * 0.25
        elif biome == "goldHill":
            w_rock += bw * 0.85
            w_grass += bw * 0.38
        elif biome == "rockyMesa":
            w_rock += bw * 1.20
            w_sand += bw * 0.25
        elif biome == "desertDunes":
            w_sand += bw * 1.35
        elif biome == "desertOasis":
            if dist < 1.85:
                w_grass += bw * 0.78
                w_sand += bw * 0.45
            else:
                w_sand += bw * 1.20
        elif biome == "mistySwamp":
            w_swamp += bw * 1.30
        elif biome == "crystalPond":
            w_pebble += bw * 0.85
            w_grass += bw * 0.50
        elif biome == "coastalCove":
            w_sand += bw * 1.25
            w_pebble += bw * 0.25

    # --- Carve Continuous Meandering Mountain-to-Sea River ---
    river_dist, river_t = eval_river_dist_and_t(x, z)
    # River width grows from 0.56 m near alpine source to 1.08 m at coastal estuary
    river_half_w = 0.56 + 0.52 * smoothstep(0.08, 0.92, river_t)
    # Smoothly fade out the channel carving right at the very top of the mountain waterfall (river_t < 0.06)
    river_active = smoothstep(0.03, 0.14, river_t)
    river_carve = (1.0 - smoothstep(river_half_w * 0.42, river_half_w * 1.28, river_dist)) * river_active
    river_bank = (1.0 - smoothstep(river_half_w * 0.95, river_half_w * 1.85, river_dist)) * river_active

    if river_carve > 0.001:
        bed_y = -0.38 - 0.14 * smoothstep(0.25, 0.90, river_t) + 0.03 * fbm(x * 3.0, z * 3.0)
        h = h * (1.0 - river_carve) + min(h, bed_y) * river_carve
        w_pebble += river_carve * 2.2
    if river_bank > 0.001:
        w_pebble += river_bank * 0.85
        w_grass += river_bank * 0.35

    # --- Elevation-Driven Alpine Rock & Cavity-Nested Snow Fingers ---
    # Snow clings to high crests (>2.35 m) AND extends lower down inside concave couloirs!
    snow_line = 2.55 - 0.72 * couloir_accum + 0.22 * fbm(x * 1.2, z * 1.2)
    alpine_snow = smoothstep(snow_line, snow_line + 0.78, h)
    # Expose dark chiseled granite on prominent ridges below summit
    ridge_rock = smoothstep(1.35, 2.25, h) * (0.45 + 0.65 * ridge_accum) * (1.0 - smoothstep(3.45, 4.30, h))
    w_snow = max(w_snow, alpine_snow * 2.4)
    w_rock = max(w_rock, ridge_rock * 1.8)

    # Golden sandy beaches & shallow coastal sand all around organic shoreline!
    beach_band = (1.0 - smoothstep(-0.35, 0.62, abs(coast_sdf))) * (1.0 - smoothstep(0.55, 1.45, h))
    w_sand += beach_band * 1.15
    if h < 0.06:
        w_pebble += smoothstep(0.06, -0.30, h) * 0.65

    w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 1e-5)
    splat_a = (w_grass / w_sum, w_forest / w_sum, w_rock / w_sum, w_snow / w_sum)
    splat_b = (w_sand / w_sum, w_swamp / w_sum, w_wheat / w_sum, w_pebble / w_sum)
    return h, splat_a, splat_b, coast_sdf, river_carve, land_mask, couloir_accum, ridge_accum


def build_terrain_mesh():
    print(f"[Leckerbissen] Sculpting {GRID_N}x{GRID_N} organic-coastline + river terrain...")
    bpy.ops.wm.read_factory_settings(use_empty=True)

    heights = [0.0] * (GRID_N * GRID_N)
    couloirs = [0.0] * (GRID_N * GRID_N)
    ridges = [0.0] * (GRID_N * GRID_N)
    river_masks = [0.0] * (GRID_N * GRID_N)

    dx = (MAX_X - MIN_X) / (GRID_N - 1)
    dz = (MAX_Z - MIN_Z) / (GRID_N - 1)

    for iz in range(GRID_N):
        z = MIN_Z + iz * dz
        for ix in range(GRID_N):
            x = MIN_X + ix * dx
            h, _sa, _sb, _csdf, r_carve, _lm, couloir, ridge = eval_height_and_splats(x, z)
            idx = iz * GRID_N + ix
            heights[idx] = h
            couloirs[idx] = couloir
            ridges[idx] = ridge
            river_masks[idx] = r_carve

    # Save exact float32 heightmap for Godot grounding
    hm_bin = os.path.join(DATA_DIR, "terrain_heightmap.bin")
    with open(hm_bin, "wb") as f:
        f.write(struct.pack(f"<{len(heights)}f", *heights))

    hm_json = os.path.join(DATA_DIR, "terrain_heightmap.json")
    with open(hm_json, "w", encoding="utf-8") as f:
        json.dump(
            {
                "grid_n": GRID_N,
                "min_x": MIN_X,
                "max_x": MAX_X,
                "min_z": MIN_Z,
                "max_z": MAX_Z,
                "hex_radius": HEX_RADIUS,
                "offset_x": round(OFFSET_X, 6),
                "offset_z": round(OFFSET_Z, 6),
                "river_spline": [[round(p[0], 4), round(p[1], 4)] for p in RIVER_SPLINE],
                "tiles": TILES,
            },
            f,
            indent=2,
        )

    # Create Blender mesh (Blender Z-up -> glTF Y-up: bx=x, by=-z, bz=h)
    mesh = bpy.data.meshes.new("TerrainLeckerbissen5x5Mesh")
    obj = bpy.data.objects.new("TerrainLeckerbissen5x5", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    verts = []
    for iz in range(GRID_N):
        z = MIN_Z + iz * dz
        for ix in range(GRID_N):
            x = MIN_X + ix * dx
            h = heights[iz * GRID_N + ix]
            verts.append(bm.verts.new((x, -z, h)))
    bm.verts.ensure_lookup_table()

    for iz in range(GRID_N - 1):
        for ix in range(GRID_N - 1):
            v00 = verts[iz * GRID_N + ix]
            v10 = verts[iz * GRID_N + (ix + 1)]
            v11 = verts[(iz + 1) * GRID_N + (ix + 1)]
            v01 = verts[(iz + 1) * GRID_N + ix]
            # Guarantee upward (+Z in Blender -> +Y in Godot) face normals!
            f = bm.faces.new((v00, v01, v11, v10))
            f.normal_update()
            if f.normal.z < 0.0:
                f.normal_flip()

    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    for face in bm.faces:
        face.smooth = True
        for loop in face.loops:
            v = loop.vert
            u = clamp((v.co.x - MIN_X) / (MAX_X - MIN_X), 0.0, 1.0)
            vv = clamp((-v.co.y - MIN_Z) / (MAX_Z - MIN_Z), 0.0, 1.0)
            loop[uv_layer].uv = (u, vv)

            ix = int(clamp(round(u * (GRID_N - 1)), 1, GRID_N - 2))
            iz = int(clamp(round(vv * (GRID_N - 1)), 1, GRID_N - 2))
            idx = iz * GRID_N + ix
            h_c = heights[idx]
            h_avg = 0.25 * (
                heights[idx - 1]
                + heights[idx + 1]
                + heights[idx - GRID_N]
                + heights[idx + GRID_N]
            )
            # Curvature AO: concave crevices & riverbeds darken cleanly, sharp ridges brighten
            curv = h_c - h_avg
            ao = clamp(0.84 + curv * 2.1, 0.36, 1.0)
            loop[col_layer] = (
                clamp(ridges[idx], 0.0, 1.0),
                clamp(couloirs[idx], 0.0, 1.0),
                clamp(river_masks[idx], 0.0, 1.0),
                ao,
            )

    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new("TerrainLeckerbissenMat")
    mesh.materials.append(mat)

    glb_path = os.path.join(GLB_DIR, "terrain_leckerbissen_5x5.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_vertex_color="ACTIVE",
    )
    print(f"[Leckerbissen] Exported {glb_path} ({len(mesh.vertices)} verts, {len(mesh.polygons)} faces)")


def bake_splats_and_coast_sdf():
    print(f"[Leckerbissen] Baking {TEX_N}x{TEX_N} splat_a, splat_b, coast_sdf.png & coast_sdf.bin...")
    img_a = bpy.data.images.new("splat_a", width=TEX_N, height=TEX_N, alpha=True)
    img_b = bpy.data.images.new("splat_b", width=TEX_N, height=TEX_N, alpha=True)
    img_sdf = bpy.data.images.new("coast_sdf", width=TEX_N, height=TEX_N, alpha=True)

    pix_a = [0.0] * (TEX_N * TEX_N * 4)
    pix_b = [0.0] * (TEX_N * TEX_N * 4)
    pix_sdf = [0.0] * (TEX_N * TEX_N * 4)
    sdf_floats = [0.0] * (TEX_N * TEX_N)

    for iy in range(TEX_N):
        # Blender image y=0 is bottom; Godot UV v=0 is top -> flip iy so UV matches world Z!
        v = 1.0 - (iy / (TEX_N - 1.0))
        z = MIN_Z + v * (MAX_Z - MIN_Z)
        for ix in range(TEX_N):
            u = ix / (TEX_N - 1.0)
            x = MIN_X + u * (MAX_X - MIN_X)
            h, sa, sb, csdf, r_carve, land_mask, _coul, _rid = eval_height_and_splats(x, z)

            p = (iy * TEX_N + ix) * 4
            pix_a[p + 0] = sa[0]
            pix_a[p + 1] = sa[1]
            pix_a[p + 2] = sa[2]
            pix_a[p + 3] = sa[3]

            pix_b[p + 0] = sb[0]
            pix_b[p + 1] = sb[1]
            pix_b[p + 2] = sb[2]
            pix_b[p + 3] = sb[3]

            # Encode coast_sdf (-6..+10 m -> 0..1), water_depth (0..4.2 m -> 0..1), river_mask, land_mask
            sdf_norm = clamp((csdf + 6.0) / 16.0, 0.0, 1.0)
            water_depth = clamp(max(0.0, -h) / 4.2, 0.0, 1.0)
            pix_sdf[p + 0] = sdf_norm
            pix_sdf[p + 1] = water_depth
            pix_sdf[p + 2] = clamp(r_carve, 0.0, 1.0)
            pix_sdf[p + 3] = clamp(land_mask, 0.0, 1.0)

            # Row-major top-to-bottom float32 coast SDF binary
            row_top = (TEX_N - 1 - iy) * TEX_N + ix
            sdf_floats[row_top] = csdf

    img_a.pixels = pix_a
    img_a.filepath_raw = os.path.join(TEX_DIR, "splat_a.png")
    img_a.file_format = "PNG"
    img_a.save()

    img_b.pixels = pix_b
    img_b.filepath_raw = os.path.join(TEX_DIR, "splat_b.png")
    img_b.file_format = "PNG"
    img_b.save()

    img_sdf.pixels = pix_sdf
    img_sdf.filepath_raw = os.path.join(TEX_DIR, "coast_sdf.png")
    img_sdf.file_format = "PNG"
    img_sdf.save()

    sdf_bin = os.path.join(DATA_DIR, "coast_sdf.bin")
    with open(sdf_bin, "wb") as f:
        f.write(struct.pack(f"<{len(sdf_floats)}f", *sdf_floats))

    print("[Leckerbissen] Saved splat_a.png, splat_b.png, coast_sdf.png & coast_sdf.bin successfully!")


if __name__ == "__main__":
    build_terrain_mesh()
    bake_splats_and_coast_sdf()
    print("[Leckerbissen] Terrain & Coastline SDF generation complete.")
