#!/usr/bin/env python3
"""
Blender 5.3.1 Authoring Script — Civitas 3 MS5
("25x25 Continent Scale + Civ 7 / Humankind 2 AAA Polish + Cohesive Multi-Hex Formations").

Key Upgrades in MS5:
  1. 25x25 (= 625 Pointy-Top Hexes, HEX_RADIUS = 2.6 m) articulated continent with:
       - Deep sunlit southern bay / gulf + 3 scenic offshore islets
       - 2 meandering rivers (main river dropping off northern L2 cliff as an animated waterfall
         through the lush central valley to the southern bay; eastern tributary joining in central valley)
       - Multiple cohesive multi-hex L2 Elevated Highland Plateaus (+2.10 m) with 65-80 deg cliffs & 4 traversable passes
       - Continuous 12-hex Northern Alpine Massif (+3.80 m -> +7.80 m peaks) with 100% SMOOTH shading!
       - Cohesive multi-hex landscape formations (sweeping 6-10 hex golden plains, continuous forest belts,
         organic irregular ponds, 3x Wine hillsides, 3x Gold overlooks, >= 60% open land, 0 human structures)
  2. Exact Shared Heightmap Export (terrain_heightmap.bin float32, 240x240) for 100% Blender <-> Godot grounding.
"""

import array
import hashlib
import json
import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
MESH_OUT = ROOT / "godot" / "assets" / "meshes"
MANIFEST_OUT = ROOT / "hex-manifest-12x12.json"
HEIGHTMAP_OUT = MESH_OUT / "terrain_heightmap.bin"
COAST_SDF_OUT = MESH_OUT / "coast_sdf.bin"
COAST_SDF_N = 512
MESH_OUT.mkdir(parents=True, exist_ok=True)

# ---------------------------------------------------------------------------
# Exact 25x25 Pointy-Top Hexagon Grid Constants (Mirrored in GDScript & Shaders)
# ---------------------------------------------------------------------------
GRID_Q = 25
GRID_R = 25
HEX_RADIUS = 2.6
HEX_DX = math.sqrt(3.0) * HEX_RADIUS       # 4.503332099679081 m
HEX_DZ = 1.5 * HEX_RADIUS                  # 3.900000000000000 m
HEX_X0 = 12.25 * HEX_DX                    # 55.16581822106874 m
HEX_Z0 = 12.00 * HEX_DZ                    # 46.80000000000000 m
WATER_Y = -0.22

# Smart terrain resolution for 25x25 continent: 240x240 quads (~0.56 m vertex spacing -> fast & crisp!)
TERRAIN_GRID_N = 240
TERRAIN_HALF_X = 68.0
TERRAIN_HALF_Z = 58.0

# Open readable terrain biotopes (target >= 60% of land hexes)
OPEN_LAND_BIOMES = {
    "wildflower_meadow",
    "golden_wheatfield",
    "alpine_meadow",
    "river_valley",
    "sunlit_river_ford",
    "clear_pond_lilypad",
    "sandy_shore_cove",
    "reed_wetland",
    "rocky_crag_outcrop",
    "resource_wine_vines",
    "resource_gold_vein",
}

# Per-biotope RGB surface tint (saved into 25x25 hex_biome_tint LUT for shader)
BIOME_TINT_RGB = {
    "coastal_bay_water":   (0.95, 1.00, 0.98),
    "sandy_shore_cove":    (1.20, 1.08, 0.80),
    "river_valley":        (0.84, 1.05, 0.68),
    "sunlit_river_ford":   (0.92, 1.05, 0.76),
    "clear_pond_lilypad":  (0.80, 1.02, 0.78),
    "reed_wetland":        (0.72, 0.88, 0.54),
    "wildflower_meadow":   (0.92, 1.06, 0.66),
    "golden_wheatfield":   (1.28, 1.04, 0.52),
    "alpine_meadow":       (0.84, 0.98, 0.68),
    "rocky_crag_outcrop":  (0.86, 0.84, 0.80),
    "nordic_pine_forest":  (0.56, 0.74, 0.50),
    "oak_woodland":        (0.70, 0.86, 0.52),
    "autumn_birch_grove":  (1.08, 0.96, 0.58),
    "lush_jungle":         (0.46, 0.80, 0.44),
    "swamp_marsh":         (0.50, 0.62, 0.42),
    "alpine_massif":       (0.80, 0.83, 0.88),
    "resource_wine_vines": (1.06, 1.04, 0.64),
    "resource_gold_vein":  (1.08, 0.98, 0.72),
}


def hex_center_xz(q: int, r: int) -> tuple[float, float]:
    cx = HEX_DX * (q + 0.5 * (r & 1)) - HEX_X0
    cz = HEX_DZ * r - HEX_Z0
    return (cx, cz)


def world_to_hex(gx: float, gz: float) -> tuple[int, int]:
    px = gx + HEX_X0
    pz = gz + HEX_Z0
    qf = (math.sqrt(3.0) / 3.0 * px - (1.0 / 3.0) * pz) / HEX_RADIUS
    rf = (2.0 / 3.0 * pz) / HEX_RADIUS
    sf = -qf - rf
    rq, rr, rs = round(qf), round(rf), round(sf)
    dq, dr, ds = abs(rq - qf), abs(rr - rf), abs(rs - sf)
    if dq > dr and dq > ds:
        rq = -rr - rs
    elif dr > ds:
        rr = -rq - rs
    ro = int(rr)
    qo = int(rq) + (ro >> 1)
    return (qo, ro)


# ---------------------------------------------------------------------------
# 1. Cohesive Multi-Hex 25x25 Continental Layout
# ---------------------------------------------------------------------------
# Continuous 12-hex Northern Alpine Massif Spine!
ALPINE_SPINE_HEXES = [
    (6, 3), (7, 2), (8, 2), (9, 2), (10, 2), (11, 2),
    (12, 2), (13, 2), (14, 2), (15, 2), (16, 3), (17, 3)
]

# Main River: starts on L2 northern highland ledge (12,4)->(12,5), plunges over waterfall
# between (12,5) and (12,6), then meanders south through lush central valley into the sunlit southern bay!
MAIN_RIVER_UPPER_L2 = [(12, 4), (12, 5)]
MAIN_RIVER_LOWER_L1 = [
    (12, 6), (11, 7), (11, 8), (11, 9), (12, 10), (12, 11),
    (11, 12), (11, 13), (11, 14), (11, 15), (11, 16)
]
MAIN_RIVER_ALL = MAIN_RIVER_UPPER_L2 + MAIN_RIVER_LOWER_L1

# Eastern Tributary Stream: flows past East Highland Plateau into central valley river!
EAST_TRIBUTARY_HEXES = [
    (16, 13), (15, 13), (14, 12), (13, 12), (12, 11)
]

# 3x Wine Resource Hexes (sunny L1.5 terraced hillsides in Warm South/SW & Central-South)
WINE_HEXES = [(8, 12), (6, 15), (14, 15)]
# 3x Gold Resource Hexes (gleaming on L2 highland plateau overlooks!)
GOLD_HEXES = [(16, 9), (19, 12), (6, 10)]

# Waterfall drop coordinates: cliff lip at south edge of (12,5) -> plunge basin at north edge of (12,6)
WF_TOP_XZ = (
    hex_center_xz(12, 5)[0] * 0.65 + hex_center_xz(12, 6)[0] * 0.35,
    hex_center_xz(12, 5)[1] * 0.65 + hex_center_xz(12, 6)[1] * 0.35,
)
WF_BOT_XZ = (
    hex_center_xz(12, 5)[0] * 0.22 + hex_center_xz(12, 6)[0] * 0.78,
    hex_center_xz(12, 5)[1] * 0.22 + hex_center_xz(12, 6)[1] * 0.78,
)


def _hex_neighbors(q: int, r: int) -> list[tuple[int, int]]:
    if r & 1:
        offs = [(1, 0), (-1, 0), (0, -1), (1, -1), (0, 1), (1, 1)]
    else:
        offs = [(1, 0), (-1, 0), (-1, -1), (0, -1), (-1, 1), (0, 1)]
    out = []
    for dq, dr in offs:
        nq, nr = q + dq, r + dr
        if 0 <= nq < GRID_Q and 0 <= nr < GRID_R:
            out.append((nq, nr))
    return out


def build_macro_world_grid() -> tuple[list[list[str]], list[list[int]]]:
    """
    Build a sweeping, organic 25x25 continent with cohesive multi-hex formations:
      tier 0 = Ocean / Deep Southern Bay (-3.20 m deep -> -0.65 m shelf)
      tier 1 = L1 Coastal Plains / Golden Med Plains / River Valley / Coves (+0.45 m)
      tier 2 = L2 Elevated Highland Plateaus (East, West, North Foothills) (+2.10 m)
      tier 3 = L3 Continuous 12-hex Northern Alpine Massif (+3.80 m -> +7.80 m peaks)
    """
    grid = [["coastal_bay_water" for _ in range(GRID_Q)] for _ in range(GRID_R)]
    tiers = [[0 for _ in range(GRID_Q)] for _ in range(GRID_R)]

    # 1) Sculpt one large organic articulated continent + deep sunlit southern bay/gulf!
    for r in range(GRID_R):
        for q in range(GRID_Q):
            cx, cz = hex_center_xz(q, r)
            # Elliptical continent base with organic peninsulas
            nx = cx / 46.5
            nz = (cz + 3.5) / 39.5
            ang = math.atan2(nz, nx)
            rad = math.hypot(nx, nz)
            coast_wobble = 0.14 * math.sin(ang * 3.0 + 0.5) + 0.08 * math.cos(ang * 5.0 - 0.7)

            # Carve a dramatic deep sunlit southern bay / gulf around q=9..15, r=16..24!
            bay_dx = (q - 11.8) / 3.8
            bay_dz = (r - 20.5) / 5.4
            bay_d = math.hypot(bay_dx, bay_dz)
            in_south_bay = (bay_d < 1.05 and r >= 16)

            # Keep outer ocean frame clean around map edges
            edge_ok = (1 <= q <= 23 and 1 <= r <= 22)
            if edge_ok and (rad < 0.96 + coast_wobble) and not in_south_bay:
                tiers[r][q] = 1
                grid[r][q] = "wildflower_meadow"

    # 2) Add 3 Scenic Offshore Islets in the sunlit southern / SW / SE sea!
    islet_hexes = [
        # SW Islet (3 hexes)
        (4, 21), (5, 21), (5, 22),
        # Central-South Bay Islet (2 hexes)
        (12, 22), (13, 22),
        # SE Islet (3 hexes)
        (19, 21), (20, 21), (20, 22),
    ]
    for (q, r) in islet_hexes:
        tiers[r][q] = 1
        grid[r][q] = "sandy_shore_cove"
    # Give islets cozy micro-biomes
    grid[21][5] = "golden_wheatfield"
    grid[22][12] = "wildflower_meadow"
    grid[21][20] = "autumn_birch_grove"

    # 3) Continuous 12-hex Northern Alpine Massif (L3)
    for (q, r) in ALPINE_SPINE_HEXES:
        tiers[r][q] = 3
        grid[r][q] = "alpine_massif"

    # 4) Northern Foothills Shelf (L2) hugging the alpine massif (r = 3..5, q = 4..19)
    for r in range(3, 6):
        for q in range(4, 20):
            if tiers[r][q] == 1:
                tiers[r][q] = 2
                # Cohesive northern taiga belt on outer flanks, alpine meadow in center
                if q in (4, 5, 6, 7, 16, 17, 18, 19) or (r == 4 and q in (8, 9, 14, 15)):
                    grid[r][q] = "nordic_pine_forest"
                else:
                    grid[r][q] = "alpine_meadow"
    # Keep waterfall headwater hexes (12,4) & (12,5) on L2!
    for (q, r) in MAIN_RIVER_UPPER_L2:
        tiers[r][q] = 2
        grid[r][q] = "river_valley"

    # 5) Multi-Hex East Highland Plateau (L2: q = 15..21, r = 6..14)
    for r in range(6, 15):
        for q in range(15, 22):
            if tiers[r][q] == 1:
                # Carve south-west corner of east plateau cleanly so eastern tributary flows at L1
                if (q == 15 and r >= 12) or (q == 16 and r >= 13):
                    continue
                tiers[r][q] = 2
                # Cohesive sweeping golden highland steppe + crag overlooks
                if r <= 7 and q >= 17:
                    grid[r][q] = "nordic_pine_forest"
                elif q >= 20 and r in (9, 10, 11):
                    grid[r][q] = "autumn_birch_grove"
                elif (q, r) in ((16, 8), (17, 10), (18, 8), (18, 12), (19, 10), (20, 13)):
                    grid[r][q] = "rocky_crag_outcrop"
                elif (q, r) in ((15, 10), (16, 10), (16, 11), (17, 11), (17, 13)):
                    grid[r][q] = "alpine_meadow"
                else:
                    grid[r][q] = "golden_wheatfield"

    # 6) Multi-Hex West Highland Plateau (L2: q = 3..7, r = 6..12)
    for r in range(6, 13):
        for q in range(3, 8):
            if tiers[r][q] == 1:
                if (q == 7 and r >= 11) or (q == 3 and r >= 11):
                    continue
                tiers[r][q] = 2
                if q <= 4 and r <= 8:
                    grid[r][q] = "nordic_pine_forest"
                elif (q, r) in ((5, 9), (6, 9), (5, 11), (4, 10)):
                    grid[r][q] = "rocky_crag_outcrop"
                elif (q, r) in ((6, 7), (7, 8), (7, 9), (7, 10)):
                    grid[r][q] = "alpine_meadow"
                else:
                    grid[r][q] = "golden_wheatfield"

    # 7) Cohesive Macro-Biomes across the L1 Lowlands ("kombiniere gerne felder"!)
    for r in range(GRID_R):
        for q in range(GRID_Q):
            if tiers[r][q] != 1:
                continue
            # Warm South / South-West: sweeping 8-12 hex golden Mediterranean plains!
            if r >= 13 and (q <= 9 or q >= 14):
                grid[r][q] = "golden_wheatfield"
            # Central River Valley (q = 8..14, r = 6..15): lush emerald meadows
            elif 8 <= q <= 14 and 6 <= r <= 15:
                grid[r][q] = "wildflower_meadow"
            # Far West coastal fringe: lush groves & golden plains
            elif q <= 5 and r >= 12:
                grid[r][q] = "golden_wheatfield"
            else:
                grid[r][q] = "wildflower_meadow"

    # 8) Cohesive Multi-Hex Forest Belts (grouped naturally, keeping >= 60% open land!)
    oak_belt = [
        # West-Central Oak Woodland belt (6 hexes)
        (8, 7), (9, 7), (8, 8), (9, 8), (8, 9), (9, 9),
        # South-West Coastal Oak Grove (5 hexes)
        (4, 14), (5, 14), (4, 15), (5, 16), (4, 16),
        # East Valley Foot Grove (4 hexes)
        (14, 7), (14, 8), (13, 8), (14, 9),
    ]
    birch_belt = [
        # Golden Autumn Birch Belt (SW foothills, 5 hexes)
        (7, 11), (8, 11), (7, 12), (6, 12), (6, 13),
        # South-East Birch Belt (5 hexes)
        (17, 15), (18, 15), (18, 16), (19, 15), (19, 16),
    ]
    jungle_cove = [
        # Warm Southern Lush Cove (4 hexes)
        (16, 17), (17, 17), (17, 18), (16, 18),
    ]
    swamp_basin = [
        # Coastal Marsh Pocket near Western Estuary (3 hexes)
        (9, 15), (9, 16), (10, 15),
    ]
    for (q, r) in oak_belt:
        if tiers[r][q] == 1:
            grid[r][q] = "oak_woodland"
    for (q, r) in birch_belt:
        if tiers[r][q] == 1:
            grid[r][q] = "autumn_birch_grove"
    for (q, r) in jungle_cove:
        if tiers[r][q] == 1:
            grid[r][q] = "lush_jungle"
    for (q, r) in swamp_basin:
        if tiers[r][q] == 1:
            grid[r][q] = "swamp_marsh"

    # 9) Continuous Flowing Rivers (Main River + Eastern Tributary)
    for (q, r) in MAIN_RIVER_LOWER_L1:
        if tiers[r][q] != 0:
            tiers[r][q] = 1
            grid[r][q] = "river_valley"
    for (q, r) in EAST_TRIBUTARY_HEXES:
        if tiers[r][q] != 0:
            tiers[r][q] = 1
            grid[r][q] = "river_valley"
    # Natural stepping-stone ford in the heart of the valley!
    grid[10][12] = "sunlit_river_ford"

    # 10) 3 Organic Irregular Ponds in the lush valley & southern lowlands (ZERO circular holes!)
    for (q, r) in [(9, 11), (13, 14), (10, 13)]:
        if tiers[r][q] == 1:
            grid[r][q] = "clear_pond_lilypad"

    # Reed wetlands bordering the southern estuary & ponds
    for (q, r) in [(10, 14), (12, 14), (12, 15), (13, 15)]:
        if tiers[r][q] == 1:
            grid[r][q] = "reed_wetland"

    # 11) Continuous Sandy Beaches along the Southern Bay & Coastal Coves
    for r in range(14, GRID_R):
        for q in range(GRID_Q):
            if tiers[r][q] != 1:
                continue
            if grid[r][q] in ("river_valley", "sunlit_river_ford", "swamp_marsh", "reed_wetland", "lush_jungle"):
                continue
            if any(tiers[nr][nq] == 0 for (nq, nr) in _hex_neighbors(q, r)):
                if (q, r) not in ((5, 21), (12, 22), (20, 21)):
                    grid[r][q] = "sandy_shore_cove"

    # 12) 3x Wine Resource Hexes (sunny L1.5 terraced hillsides!) & 3x Gold Resource Hexes (L2 overlooks!)
    for (q, r) in WINE_HEXES:
        tiers[r][q] = 1
        grid[r][q] = "resource_wine_vines"
    for (q, r) in GOLD_HEXES:
        tiers[r][q] = 2
        grid[r][q] = "resource_gold_vein"

    return grid, tiers


HEX_GRID, HEX_TIERS = build_macro_world_grid()

# Precompute hex center lists by tier for fast analytical SDFs
LAND_CENTERS = [hex_center_xz(q, r) for r in range(GRID_R) for q in range(GRID_Q) if HEX_TIERS[r][q] >= 1]
PLATEAU_CENTERS = [hex_center_xz(q, r) for r in range(GRID_R) for q in range(GRID_Q) if HEX_TIERS[r][q] >= 2]
ALPINE_CENTERS = [hex_center_xz(q, r) for r in range(GRID_R) for q in range(GRID_Q) if HEX_TIERS[r][q] >= 3]
POND_CENTERS = [hex_center_xz(q, r) for r in range(GRID_R) for q in range(GRID_Q) if HEX_GRID[r][q] == "clear_pond_lilypad"]
SWAMP_CENTERS = [hex_center_xz(q, r) for r in range(GRID_R) for q in range(GRID_Q) if HEX_GRID[r][q] == "swamp_marsh"]
WINE_CENTERS = [hex_center_xz(q, r) for (q, r) in WINE_HEXES]

# 4 Traversable Green Ramp Passes (12-18 deg) connecting L1 valleys to L2 highland plateaus!
RAMP_PASSES = [
    (hex_center_xz(14, 10), hex_center_xz(15, 10), 1.60),  # East Plateau West Pass
    (hex_center_xz(16, 14), hex_center_xz(17, 14), 1.60),  # East Plateau South Pass
    (hex_center_xz(8, 10),  hex_center_xz(7, 10),  1.60),  # West Plateau East Pass
    (hex_center_xz(10, 6),  hex_center_xz(10, 5),  1.60),  # North Foothills Pass
]


# ---------------------------------------------------------------------------
# 2. Analytical Smooth SDF Coastline + 4-Tier Discrete Terrace Height Field
# ---------------------------------------------------------------------------
def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 == edge0:
        return 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def fbm_noise(x: float, z: float) -> float:
    v = 0.0
    v += 0.50 * math.sin(x * 0.16 + 0.7) * math.cos(z * 0.15 - 0.4)
    v += 0.28 * math.sin(x * 0.39 - z * 0.31 + 1.9)
    v += 0.14 * math.cos(x * 0.82 + z * 0.73 - 0.8)
    return v


def smooth_union_sdf(gx: float, gz: float, centers: list[tuple[float, float]], disc_r: float, k: float) -> float:
    """Fast log-sum-exp smooth union of circles -> C-infinity smooth organic SDF!"""
    if not centers:
        return 100.0
    cutoff = disc_r + k * 12.0
    cutoff2 = cutoff * cutoff
    min_d = 1e9
    near_dists = []
    for cx, cz in centers:
        dx = gx - cx
        dz = gz - cz
        d2 = dx * dx + dz * dz
        if d2 < cutoff2:
            d = math.sqrt(d2) - disc_r
            near_dists.append(d)
            if d < min_d:
                min_d = d
    if not near_dists:
        # Fallback to exact nearest distance outside cutoff
        best2 = 1e18
        for cx, cz in centers:
            d2 = (gx - cx) ** 2 + (gz - cz) ** 2
            if d2 < best2:
                best2 = d2
        return math.sqrt(best2) - disc_r
    acc = 0.0
    inv_k = 1.0 / max(k, 1e-4)
    for d in near_dists:
        diff = (d - min_d) * inv_k
        if diff < 12.0:
            acc += math.exp(-diff)
    return min_d - k * math.log(max(acc, 1e-9))


def dist_to_segment(gx: float, gz: float, a: tuple[float, float], b: tuple[float, float]) -> float:
    ax, az = a
    bx, bz = b
    abx, abz = bx - ax, bz - az
    ab2 = abx * abx + abz * abz
    t = max(0.0, min(1.0, ((gx - ax) * abx + (gz - az) * abz) / max(ab2, 1e-6)))
    return math.hypot(gx - (ax + abx * t), gz - (az + abz * t))


def _resample_river_spine(hex_list: list[tuple[int, int]], steps: int, meander_amp: float) -> list[tuple[float, float]]:
    pts = [hex_center_xz(q, r) for (q, r) in hex_list]
    n = len(pts)
    samples = []
    for s in range(steps + 1):
        u = s / float(steps)
        seg_f = max(0.0, min(float(n - 1) - 1e-5, u * (n - 1)))
        i = int(seg_f)
        t = seg_f - i
        p0 = pts[max(0, i - 1)]
        p1 = pts[i]
        p2 = pts[min(n - 1, i + 1)]
        p3 = pts[min(n - 1, i + 2)]
        t2 = t * t
        t3 = t2 * t
        x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
        z = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
        meander = meander_amp * math.sin(u * math.tau * 2.2 + 0.5) * math.sin(u * math.pi)
        samples.append((x + meander, z))
    return samples


UPPER_RIVER_SAMPLES = _resample_river_spine(MAIN_RIVER_UPPER_L2, 16, 0.25)
LOWER_RIVER_SAMPLES = _resample_river_spine(MAIN_RIVER_LOWER_L1, 72, 0.95)
EAST_TRIB_SAMPLES = _resample_river_spine(EAST_TRIBUTARY_HEXES, 36, 0.55)


def dist_to_polyline(gx: float, gz: float, samples: list[tuple[float, float]]) -> float:
    best = 1e9
    for i in range(len(samples) - 1):
        d = dist_to_segment(gx, gz, samples[i], samples[i + 1])
        if d < best:
            best = d
    return best


def compute_terrace_height(gx: float, gz: float) -> float:
    n_org = fbm_noise(gx, gz)

    # 1) Smooth Organic Coastline SDF
    sd_land = smooth_union_sdf(gx, gz, LAND_CENTERS, disc_r=2.36, k=1.65) + 0.42 * n_org

    # 2) Deep Ocean (-3.20) -> Coastal Shelf (-0.65) -> L1 Plains (+0.45)
    shelf_t = 1.0 - smoothstep(1.5, 5.4, sd_land)
    base_sea = -3.20 + (-0.65 - (-3.20)) * shelf_t
    land_t = 1.0 - smoothstep(-0.95, 0.65, sd_land)
    l1_elev = 0.45 + 0.13 * n_org
    h = base_sea * (1.0 - land_t) + l1_elev * land_t

    # 3) Sunny Terraced Wine Hillsides (L1.5 at +1.15 m)
    for wcx, wcz in WINE_CENTERS:
        dw = math.hypot(gx - wcx, gz - wcz)
        if dw < 3.6:
            wt = 1.0 - smoothstep(1.35, 3.25, dw)
            h += (1.15 - 0.45) * wt * land_t

    # 4) L2 Elevated Highland Plateaus (+2.10 m) with crisp 65-80 deg rock cliffs & 4 passes!
    sd_plat = smooth_union_sdf(gx, gz, PLATEAU_CENTERS, disc_r=2.12, k=0.95) + 0.25 * n_org
    ramp_mask = 0.0
    for pa, pb, rwidth in RAMP_PASSES:
        dr = dist_to_segment(gx, gz, pa, pb)
        if dr < rwidth * 1.25:
            rm = 1.0 - smoothstep(rwidth * 0.42, rwidth * 1.18, dr)
            if rm > ramp_mask:
                ramp_mask = rm

    half_w = 0.28 * (1.0 - ramp_mask) + 2.45 * ramp_mask
    plat_t = 1.0 - smoothstep(-half_w, half_w, sd_plat)
    bevel_lip = 0.06 * smoothstep(-0.80, -0.25, sd_plat) * (1.0 - smoothstep(-0.25, 0.10, sd_plat)) * (1.0 - ramp_mask)
    l2_elev = 2.10 + 0.10 * n_org - bevel_lip
    plat_mask = plat_t * smoothstep(0.35, 0.85, land_t)
    h = h * (1.0 - plat_mask) + l2_elev * plat_mask

    # 5) L3 Continuous Northern Alpine Massif Base (+3.80 m)
    sd_alp = smooth_union_sdf(gx, gz, ALPINE_CENTERS, disc_r=2.06, k=1.05) + 0.28 * n_org
    alp_t = 1.0 - smoothstep(-0.95, 1.05, sd_alp)
    l3_elev = 3.80 + 0.24 * n_org
    alp_mask = alp_t * smoothstep(0.35, 0.85, land_t)
    h = h * (1.0 - alp_mask) + l3_elev * alp_mask

    # 6a) Carve Upper L2 River Channel (+1.28 m bed) feeding the Northern Cliff Waterfall!
    rd_up = dist_to_polyline(gx, gz, UPPER_RIVER_SAMPLES)
    if rd_up < 2.4 and plat_mask > 0.35:
        up_t = 1.0 - smoothstep(0.55, 1.65, rd_up)
        h = h * (1.0 - up_t) + 1.28 * up_t

    # 6b) Carve Main Lower L1 River Channel down to -0.58 m + waterfall plunge pool at (WF_BOT_XZ)!
    rd_low = dist_to_polyline(gx, gz, LOWER_RIVER_SAMPLES)
    if rd_low < 3.0:
        rw = 1.52 + 0.18 * math.sin(gx * 0.38 + gz * 0.32)
        river_t = 1.0 - smoothstep(rw * 0.36, rw * 1.32, rd_low)
        if river_t > 0.0:
            river_bed = min(-0.58, h)
            h = h * (1.0 - river_t) + river_bed * river_t

    # Plunge pool right at the foot of the waterfall
    d_wf = math.hypot(gx - WF_BOT_XZ[0], gz - WF_BOT_XZ[1])
    if d_wf < 3.0:
        wf_t = 1.0 - smoothstep(0.85, 2.30, d_wf)
        h = h * (1.0 - wf_t) + (-0.82) * wf_t

    # 6c) Carve Eastern Tributary Stream down to -0.48 m!
    rd_tr = dist_to_polyline(gx, gz, EAST_TRIB_SAMPLES)
    if rd_tr < 2.4:
        rw2 = 1.12 + 0.14 * math.cos(gx * 0.44 - gz * 0.38)
        trib_t = 1.0 - smoothstep(rw2 * 0.35, rw2 * 1.28, rd_tr)
        if trib_t > 0.0:
            trib_bed = min(-0.48, h)
            h = h * (1.0 - trib_t) + trib_bed * trib_t

    # 7) Carve Organic Irregular Ponds (multi-lobe FBM-perturbed outline — ZERO circular cookie-cutter holes!)
    for idx, (pcx, pcz) in enumerate(POND_CENTERS):
        dx = gx - pcx
        dz = gz - pcz
        dp = math.hypot(dx, dz)
        if dp < 3.2:
            ang = math.atan2(dz, dx)
            # Irregular natural kidney/cove shoreline distortion
            lobe = 1.0 + 0.28 * math.sin(ang * 2.0 + idx * 1.7) + 0.18 * math.cos(ang * 3.0 - idx * 2.1) + 0.10 * math.sin(ang * 5.0 + 0.6)
            eff_d = dp / max(lobe, 0.45)
            pond_t = 1.0 - smoothstep(0.68, 1.75, eff_d)
            h = h * (1.0 - pond_t) + (-0.68) * pond_t

    # 8) Damp shallow marsh pockets in swamp hexes
    for scx, scz in SWAMP_CENTERS:
        ds = math.hypot(gx - scx, gz - scz)
        if ds < 2.6:
            swamp_t = 1.0 - smoothstep(0.55, 1.85, ds)
            puddle = -0.14 + 0.24 * math.sin(gx * 0.85 + 0.3) * math.cos(gz * 0.85 - 0.4)
            h = h * (1.0 - swamp_t * 0.72) + puddle * (swamp_t * 0.72)

    return h


def generate_heightmap_grid() -> list[list[float]]:
    step_x = (TERRAIN_HALF_X * 2.0) / TERRAIN_GRID_N
    step_z = (TERRAIN_HALF_Z * 2.0) / TERRAIN_GRID_N
    grid = []
    for iz in range(TERRAIN_GRID_N + 1):
        gz = -TERRAIN_HALF_Z + iz * step_z
        row = []
        for ix in range(TERRAIN_GRID_N + 1):
            gx = -TERRAIN_HALF_X + ix * step_x
            row.append(compute_terrace_height(gx, gz))
        grid.append(row)
    return grid


HEIGHTMAP_GRID = generate_heightmap_grid()


def sample_heightmap(gx: float, gz: float) -> float:
    fx = (gx + TERRAIN_HALF_X) / (TERRAIN_HALF_X * 2.0) * TERRAIN_GRID_N
    fz = (gz + TERRAIN_HALF_Z) / (TERRAIN_HALF_Z * 2.0) * TERRAIN_GRID_N
    fx = max(0.0, min(float(TERRAIN_GRID_N - 1e-4), fx))
    fz = max(0.0, min(float(TERRAIN_GRID_N - 1e-4), fz))
    ix = int(fx)
    iz = int(fz)
    tx = fx - ix
    tz = fz - iz
    h00 = HEIGHTMAP_GRID[iz][ix]
    h10 = HEIGHTMAP_GRID[iz][ix + 1]
    h01 = HEIGHTMAP_GRID[iz + 1][ix]
    h11 = HEIGHTMAP_GRID[iz + 1][ix + 1]
    return (h00 + (h10 - h00) * tx) * (1.0 - tz) + (h01 + (h11 - h01) * tx) * tz


def terrain_normal_slope(gx: float, gz: float) -> float:
    eps = 0.42
    hx = (sample_heightmap(gx + eps, gz) - sample_heightmap(gx - eps, gz)) / (2.0 * eps)
    hz = (sample_heightmap(gx, gz + eps) - sample_heightmap(gx, gz - eps)) / (2.0 * eps)
    ny = 1.0 / math.sqrt(hx * hx + 1.0 + hz * hz)
    return 1.0 - ny


def save_heightmap_bin():
    flat = array.array('f')
    for row in HEIGHTMAP_GRID:
        flat.extend(row)
    HEIGHTMAP_OUT.write_bytes(flat.tobytes())
    print(f"[HEIGHTMAP] Saved {TERRAIN_GRID_N+1}x{TERRAIN_GRID_N+1} float32 -> {HEIGHTMAP_OUT.name} ({HEIGHTMAP_OUT.stat().st_size // 1024} KB)")


def save_coast_sdf_bin():
    """
    Bake a smooth 512x512 continuous coastline signed-distance field (positive inland,
    negative in ocean) using spatial bucketing for fast exact evaluation.
    """
    cell_size = 8.0
    buckets: dict[tuple[int, int], list[tuple[float, float]]] = {}
    for cx, cz in LAND_CENTERS:
        bx = int(math.floor(cx / cell_size))
        bz = int(math.floor(cz / cell_size))
        buckets.setdefault((bx, bz), []).append((cx, cz))

    disc_r = 2.36
    k = 1.65
    inv_k = 1.0 / k
    cutoff = disc_r + k * 8.0  # ~15.56 m
    cutoff2 = cutoff * cutoff
    search_cells = int(math.ceil(cutoff / cell_size))

    flat = array.array('f')
    step_x = (TERRAIN_HALF_X * 2.0) / float(COAST_SDF_N - 1)
    step_z = (TERRAIN_HALF_Z * 2.0) / float(COAST_SDF_N - 1)

    for iz in range(COAST_SDF_N):
        gz = -TERRAIN_HALF_Z + iz * step_z
        cbz = int(math.floor(gz / cell_size))
        for ix in range(COAST_SDF_N):
            gx = -TERRAIN_HALF_X + ix * step_x
            cbx = int(math.floor(gx / cell_size))

            min_d = 1e9
            near_dists = []
            for dz_c in range(-search_cells, search_cells + 1):
                for dx_c in range(-search_cells, search_cells + 1):
                    pts = buckets.get((cbx + dx_c, cbz + dz_c))
                    if not pts:
                        continue
                    for cx, cz in pts:
                        ddx = gx - cx
                        ddz = gz - cz
                        d2 = ddx * ddx + ddz * ddz
                        if d2 < cutoff2:
                            d = math.sqrt(d2) - disc_r
                            near_dists.append(d)
                            if d < min_d:
                                min_d = d

            if not near_dists:
                sd_land = 16.0
            else:
                acc = 0.0
                for d in near_dists:
                    diff = (d - min_d) * inv_k
                    if diff < 12.0:
                        acc += math.exp(-diff)
                sd_land = min_d - k * math.log(max(acc, 1e-9))

            sd_land += 0.42 * fbm_noise(gx, gz)
            # Positive inland, negative in ocean!
            flat.append(-sd_land)

    COAST_SDF_OUT.write_bytes(flat.tobytes())
    print(f"[COAST_SDF] Saved {COAST_SDF_N}x{COAST_SDF_N} float32 -> {COAST_SDF_OUT.name} ({COAST_SDF_OUT.stat().st_size // 1024} KB)")


# ---------------------------------------------------------------------------
# Blender Helpers
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_material(name: str, base_color=(0.5, 0.5, 0.5, 1.0), roughness=0.75):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_color
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def box_project_uvs(bm: bmesh.types.BMesh, uv_layer, scale: float = 0.35):
    bm.faces.ensure_lookup_table()
    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay and ax >= az:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)


def export_glb(obj_list, filepath: Path):
    for obj in obj_list:
        if obj.type == 'MESH' and obj.data.color_attributes:
            attrs = obj.data.color_attributes
            if "Color" in attrs and len(attrs) > 1:
                for ca in list(attrs):
                    if ca.name != "Color":
                        attrs.remove(ca)
            if "Color" in attrs:
                attrs.active_color = attrs["Color"]
                attrs.render_color_index = attrs.find("Color")
    bpy.ops.object.select_all(action='DESELECT')
    for obj in obj_list:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = obj_list[0]
    bpy.ops.export_scene.gltf(
        filepath=str(filepath),
        export_format='GLB',
        use_selection=True,
        export_normals=True,
        export_texcoords=True,
        export_attributes=True,
        export_vertex_color='ACTIVE',
        export_materials='EXPORT',
        export_yup=True,
    )
    print(f"[EXPORT] {filepath.name} ({filepath.stat().st_size // 1024} KB)")


# ---------------------------------------------------------------------------
# 3. Sculpted 25x25 Humankind-2 Terraced Continent Terrain Mesh (240x240)
# ---------------------------------------------------------------------------
def build_terrain_25x25():
    clear_scene()
    grid_n = TERRAIN_GRID_N
    step_x = (TERRAIN_HALF_X * 2.0) / grid_n
    step_z = (TERRAIN_HALF_Z * 2.0) / grid_n

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    verts = [[None] * (grid_n + 1) for _ in range(grid_n + 1)]
    for iz in range(grid_n + 1):
        gz = -TERRAIN_HALF_Z + iz * step_z
        for ix in range(grid_n + 1):
            gx = -TERRAIN_HALF_X + ix * step_x
            gy = HEIGHTMAP_GRID[iz][ix]
            verts[iz][ix] = bm.verts.new((gx, -gz, gy))

    bm.verts.ensure_lookup_table()
    for iz in range(grid_n):
        for ix in range(grid_n):
            v00, v10, v11, v01 = verts[iz][ix], verts[iz][ix + 1], verts[iz + 1][ix + 1], verts[iz + 1][ix]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True

    # Precompute smooth biome centers for continuous vertex-color splat weights (ZERO discrete world_to_hex edges!)
    dirt_hex_weights = []
    rock_hex_centers = []
    for rr in range(GRID_R):
        for qq in range(GRID_Q):
            b = HEX_GRID[rr][qq]
            hcx, hcz = hex_center_xz(qq, rr)
            if b == "swamp_marsh":
                dirt_hex_weights.append((hcx, hcz, 0.80))
            elif b in ("golden_wheatfield", "reed_wetland"):
                dirt_hex_weights.append((hcx, hcz, 0.36))
            elif b in ("nordic_pine_forest", "oak_woodland", "lush_jungle"):
                dirt_hex_weights.append((hcx, hcz, 0.32))
            elif b in ("rocky_crag_outcrop", "resource_gold_vein"):
                rock_hex_centers.append((hcx, hcz, 0.56))
                dirt_hex_weights.append((hcx, hcz, 0.20))

    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            gx, gz, gy = co.x, -co.y, co.z
            loop[uv_layer].uv = (gx / 3.6, gz / 3.6)

            slope = terrain_normal_slope(gx, gz)

            # Smooth continuous rock weight: slope + smooth alpine SDF + soft radial crag proximity
            w_rock = smoothstep(0.15, 0.32, slope)
            sd_alp = smooth_union_sdf(gx, gz, ALPINE_CENTERS, disc_r=2.15, k=1.25)
            w_rock = max(w_rock, (1.0 - smoothstep(-0.6, 1.4, sd_alp)) * 0.90)
            for rcx, rcz, rw in rock_hex_centers:
                dd = math.hypot(gx - rcx, gz - rcz)
                if dd < 3.6:
                    w_rock = max(w_rock, rw * (1.0 - smoothstep(1.2, 3.5, dd)))

            # Smooth continuous dirt weight: Gaussian-like radial blend across biome centers (ZERO hex stair-steps!)
            w_dirt_acc = 0.0
            w_dirt_norm = 0.0
            for dcx, dcz, dw in dirt_hex_weights:
                dd = math.hypot(gx - dcx, gz - dcz)
                if dd < 4.2:
                    t = 1.0 - smoothstep(0.8, 4.1, dd)
                    w_dirt_acc += dw * t
                    w_dirt_norm += t
            w_dirt = (w_dirt_acc / max(w_dirt_norm, 1.0)) if w_dirt_norm > 0.0 else 0.0

            # Smooth continuous sand weight (fallback; shader refines with domain-warped 512x512 coast_sdf!)
            w_sand = 1.0 - smoothstep(WATER_Y - 0.08, WATER_Y + 0.30, gy)

            s = w_dirt + w_rock + w_sand
            if s > 1.0:
                w_dirt /= s
                w_rock /= s
                w_sand /= s

            ao = 0.78 + 0.22 * smoothstep(-1.2, 0.90, gy)
            loop[col_layer] = (w_dirt, w_rock, w_sand, ao)

    mesh = bpy.data.meshes.new("Terrain25x25HexMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Terrain25x25Hex", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TerrainSplat", (0.35, 0.52, 0.25, 1.0), 0.9))
    export_glb([obj], MESH_OUT / "terrain_12x12_hex.glb")


# ---------------------------------------------------------------------------
# 4. High-Detail SMOOTH-SHADED 12-Hex Connected Alpine Massif Ridge
#    (ZERO flat triangular facets! Eroded ridged-multifractal couloirs!)
# ---------------------------------------------------------------------------
def catmull_rom_2d(pts: list[tuple[float, float]], u: float) -> tuple[float, float]:
    n = len(pts)
    if n < 2:
        return pts[0]
    seg_f = max(0.0, min(float(n - 1) - 1e-5, u * (n - 1)))
    i = int(seg_f)
    t = seg_f - i
    p0 = pts[max(0, i - 1)]
    p1 = pts[i]
    p2 = pts[min(n - 1, i + 1)]
    p3 = pts[min(n - 1, i + 2)]
    t2 = t * t
    t3 = t2 * t
    x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
    z = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
    return (x, z)


def ridged_multifractal(x: float, z: float) -> float:
    r1 = 1.0 - abs(math.sin(x * 0.34 + z * 0.27 + 0.5))
    r2 = 1.0 - abs(math.cos(x * 0.72 - z * 0.61 + 1.4))
    r3 = 1.0 - abs(math.sin(x * 1.48 + z * 1.28 - 0.9))
    r4 = 1.0 - abs(math.cos(x * 2.85 - z * 2.40 + 0.3))
    return 0.48 * (r1 ** 1.7) + 0.28 * (r2 ** 1.6) + 0.15 * (r3 ** 1.5) + 0.09 * (r4 ** 1.4)


def build_alpine_massif_ridge():
    """
    Loft ONE continuous 12-hex connected alpine mountain range with:
      - 100% SMOOTH shading (f.smooth = True on EVERY face — ZERO flat triangles!)
      - High-detail 160x40 grid with ridged-multifractal erosion creases & snow couloirs
      - 7 dramatic alternating peaks (+5.9 m to +7.8 m) + lateral rocky spurs
      - Skirt welded cleanly below terrain (ZERO floating gaps!)
    """
    clear_scene()
    spine_pts = [hex_center_xz(q, r) for (q, r) in ALPINE_SPINE_HEXES]
    p_start = (spine_pts[0][0] - (spine_pts[1][0] - spine_pts[0][0]) * 0.48,
               spine_pts[0][1] - (spine_pts[1][1] - spine_pts[0][1]) * 0.48)
    p_end = (spine_pts[-1][0] + (spine_pts[-1][0] - spine_pts[-2][0]) * 0.48,
             spine_pts[-1][1] + (spine_pts[-1][1] - spine_pts[-2][1]) * 0.48)
    ctrl_pts = [p_start] + spine_pts + [p_end]

    n_u = 160
    n_v = 40

    summits = [
        (0.11, 5.95, 0.060),
        (0.24, 6.90, 0.065),
        (0.38, 7.65, 0.072),
        (0.51, 7.80, 0.075),
        (0.65, 7.20, 0.068),
        (0.78, 6.65, 0.064),
        (0.89, 5.85, 0.058),
    ]
    spurs = [
        (0.17,  1.0, 3.2, 0.055),
        (0.30, -1.0, 2.8, 0.060),
        (0.43,  1.0, 3.8, 0.062),
        (0.57,  1.0, 3.5, 0.060),
        (0.71, -1.0, 2.9, 0.058),
        (0.83,  1.0, 3.0, 0.055),
    ]

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    grid_verts = []
    for iu in range(n_u):
        u = iu / float(n_u - 1)
        cx, cz = catmull_rom_2d(ctrl_pts, u)
        u_prev = max(0.0, u - 0.005)
        u_next = min(1.0, u + 0.005)
        px0, pz0 = catmull_rom_2d(ctrl_pts, u_prev)
        px1, pz1 = catmull_rom_2d(ctrl_pts, u_next)
        tx, tz = px1 - px0, pz1 - pz0
        tlen = max(math.hypot(tx, tz), 1e-5)
        tx /= tlen
        tz /= tlen
        nx, nz = -tz, tx
        if nz < 0.0:
            nx, nz = -nx, -nz

        end_env = smoothstep(0.0, 0.10, u) * (1.0 - smoothstep(0.90, 1.0, u))

        crest_y = 4.60 + 0.28 * math.sin(u * 29.0 + 0.6)
        for su, sh, sw in summits:
            g = math.exp(-((u - su) / sw) ** 2)
            crest_y = max(crest_y, 4.55 + (sh - 4.55) * g)
        crest_y = 2.15 + (crest_y - 2.15) * end_env

        base_half_w = (4.6 + 1.5 * end_env) * (0.55 + 0.45 * end_env)
        spur_south = 0.0
        spur_north = 0.0
        for sp_u, side, sp_ext, sp_w in spurs:
            sg = math.exp(-((u - sp_u) / sp_w) ** 2)
            if side > 0.0:
                spur_south = max(spur_south, sp_ext * sg)
            else:
                spur_north = max(spur_north, sp_ext * sg)

        crest_shift = 0.58 * math.sin(u * 18.0 + 0.4) * end_env

        row = []
        for iv in range(n_v):
            v = iv / float(n_v - 1)
            s = (v - 0.5) * 2.0
            abs_s = abs(s)

            half_w = (base_half_w + spur_south) if s >= 0.0 else (base_half_w + spur_north)
            lat_off = s * half_w + crest_shift * (1.0 - abs_s)
            gx = cx + nx * lat_off
            gz = cz + nz * lat_off
            ground_y = sample_heightmap(gx, gz)

            ridge_prof = (1.0 - abs_s) ** 1.58
            buttress = 0.0
            if s > 0.0 and spur_south > 0.1:
                buttress = 0.90 * (spur_south / 3.8) * math.exp(-((abs_s - 0.42) / 0.24) ** 2)
            elif s < 0.0 and spur_north > 0.1:
                buttress = 0.72 * (spur_north / 2.9) * math.exp(-((abs_s - 0.42) / 0.24) ** 2)

            # High-detail ridged-multifractal erosion creases & couloirs
            rf = ridged_multifractal(gx * 0.95, gz * 0.95)
            couloir = -0.42 * (1.0 - abs(math.sin(u * 38.0 + abs_s * 2.4))) ** 2.5 * smoothstep(0.10, 0.45, abs_s) * (1.0 - smoothstep(0.65, 0.92, abs_s))
            edge_fade = smoothstep(0.0, 0.16, 1.0 - abs_s) * end_env
            crag = ((rf - 0.42) * 1.85 + couloir) * edge_fade

            if iu == 0 or iu == n_u - 1 or iv == 0 or iv == n_v - 1:
                gy = ground_y - 0.90
            else:
                target_y = (ground_y - 0.25) + max(0.0, crest_y - ground_y + 0.25) * ridge_prof + buttress + crag
                rim_blend = smoothstep(0.84, 1.0, abs_s)
                gy = target_y * (1.0 - rim_blend) + (ground_y - 0.55) * rim_blend

            row.append(bm.verts.new((gx, -gz, gy)))
        grid_verts.append(row)

    for iu in range(n_u - 1):
        for iv in range(n_v - 1):
            v00 = grid_verts[iu][iv]
            v10 = grid_verts[iu + 1][iv]
            v11 = grid_verts[iu + 1][iv + 1]
            v01 = grid_verts[iu][iv + 1]
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = True  # 100% SMOOTH SHADING — ZERO visible flat triangles!

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, uv_layer, scale=0.26)

    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            gy = co.z
            ny = max(0.0, loop.vert.normal.z)
            snow_v = smoothstep(4.7, 6.2, gy) * smoothstep(0.30, 0.72, ny)
            ao_v = 0.72 + 0.28 * smoothstep(2.0, 5.8, gy)
            loop[col_layer] = (snow_v, 0.0, 0.0, ao_v)

    mesh = bpy.data.meshes.new("AlpineMassifRidgeMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("AlpineMassifRidge", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_MountainRock", (0.42, 0.44, 0.48, 1.0), 0.92))
    export_glb([obj], MESH_OUT / "alpine_massif_ridge.glb")


# ---------------------------------------------------------------------------
# 5. Emit 625-Hex Manifest (with exact elevations, tiers, resources & waterfall!)
# ---------------------------------------------------------------------------
def build_hex_manifest():
    hexes = []
    signatures = set()
    open_land_count = 0
    land_count = 0
    biome_counts: dict[str, int] = {}

    for r in range(GRID_R):
        for q in range(GRID_Q):
            cx, cz = hex_center_xz(q, r)
            biome = HEX_GRID[r][q]
            tier = HEX_TIERS[r][q]
            elev = sample_heightmap(cx, cz)
            slope = terrain_normal_slope(cx, cz)
            has_river = biome in ("river_valley", "sunlit_river_ford")
            has_coast = biome in ("coastal_bay_water", "sandy_shore_cove")

            if tier >= 1:
                land_count += 1
                if biome in OPEN_LAND_BIOMES:
                    open_land_count += 1
            biome_counts[biome] = biome_counts.get(biome, 0) + 1

            tint = BIOME_TINT_RGB.get(biome, (1.0, 1.0, 1.0))
            sig_payload = f"{q}:{r}:{biome}:{tier}:{elev:.4f}:{slope:.4f}:{cx:.3f}:{cz:.3f}"
            sig_hash = hashlib.sha256(sig_payload.encode("utf-8")).hexdigest()[:16]
            signatures.add(sig_hash)

            hexes.append({
                "q": q,
                "r": r,
                "biome": biome,
                "tier": tier,
                "elevation": round(elev, 4),
                "slope": round(slope, 4),
                "center_xz": [round(cx, 4), round(cz, 4)],
                "has_river": bool(has_river),
                "has_coast": bool(has_coast),
                "tint_rgb": [round(tint[0], 3), round(tint[1], 3), round(tint[2], 3)],
                "signature_hash": sig_hash,
            })

    open_land_ratio = open_land_count / float(max(land_count, 1))
    manifest = {
        "schema": "civitas3-hex-manifest-25x25/v5-continent-aaa",
        "style": "Variant A MS5 — 25x25 Continent Scale, Cohesive Multi-Hex Formations, AAA Smooth Sculpts & GPU Instancing (100% Pure Nature)",
        "grid_orientation": "pointy_top_odd_r",
        "grid_dimensions": [GRID_Q, GRID_R],
        "hex_count": len(hexes),
        "unique_hex_count": len(signatures),
        "all_625_unique": len(signatures) == 625,
        "distinct_biotope_count": len(biome_counts),
        "hex_radius_m": HEX_RADIUS,
        "hex_dx_m": round(HEX_DX, 4),
        "hex_dz_m": round(HEX_DZ, 4),
        "heightmap": {
            "file": "terrain_heightmap.bin",
            "grid_n": TERRAIN_GRID_N,
            "half_x": TERRAIN_HALF_X,
            "half_z": TERRAIN_HALF_Z,
            "format": "float32_le",
        },
        "coast_sdf": {
            "file": "coast_sdf.bin",
            "width": COAST_SDF_N,
            "height": COAST_SDF_N,
            "half_x": TERRAIN_HALF_X,
            "half_z": TERRAIN_HALF_Z,
            "format": "float32_le",
        },
        "land_hex_count": land_count,
        "open_land_hex_count": open_land_count,
        "open_land_ratio": round(open_land_ratio, 4),
        "open_land_target_min": 0.60,
        "open_land_pass": open_land_ratio >= 0.60,
        "human_structures": 0,
        "resources": {
            "wine": [list(h) for h in WINE_HEXES],
            "gold": [list(h) for h in GOLD_HEXES],
        },
        "waterfall": {
            "top_xz": [round(WF_TOP_XZ[0], 3), round(WF_TOP_XZ[1], 3)],
            "bot_xz": [round(WF_BOT_XZ[0], 3), round(WF_BOT_XZ[1], 3)],
            "top_y": 1.62,
            "bot_y": WATER_Y,
        },
        "alpine_massif_hexes": [list(h) for h in ALPINE_SPINE_HEXES],
        "river_spine_hexes": [list(h) for h in MAIN_RIVER_ALL],
        "east_tributary_hexes": [list(h) for h in EAST_TRIBUTARY_HEXES],
        "biome_counts": biome_counts,
        "hexes": hexes,
    }

    MANIFEST_OUT.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(
        f"[MANIFEST] {len(hexes)} hexes written -> {MANIFEST_OUT.name} | "
        f"land={land_count} | open_land={open_land_count} ({open_land_ratio*100:.1f}%, pass={open_land_ratio >= 0.60}) | "
        f"biotopes={len(biome_counts)}"
    )
    print(f"[BIOMES] {json.dumps(biome_counts)}")


if __name__ == "__main__":
    save_heightmap_bin()
    save_coast_sdf_bin()
    build_terrain_25x25()
    build_hex_manifest()
    print("[DONE] Civitas #108 25x25 terrain, heightmap, 512x512 coast_sdf, and manifest generated.")
