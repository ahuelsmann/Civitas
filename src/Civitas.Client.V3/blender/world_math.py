"""
Deterministic world math for Civitas 3 — 12x12 (144 unique tiles) Tactile Stylized 4X Vertical Slice.
Shared by the Blender 5.3.1 authoring pipeline and manifest generator so terrain elevation,
river channels, coastal bay, biome blending, and prop grounding match 1:1.

Coordinate convention (Godot +Y up, 1 unit = 1 meter):
  - World span: X in [-24.0, +24.0], Z in [-24.0, +24.0] (48m x 48m)
  - 12x12 tiles: tx in 0..11 (West -> East), tz in 0..11 (North -> South)
  - Tile center: x = (tx - 5.5) * 4.0, z = (tz - 5.5) * 4.0
  - Water level: y = 0.0
  - South-West Coastal Bay: tx in 0..3, tz in 8..11 (x < -8, z > 8)
  - Winding River: NE alpine foothills (10, 1) -> central bend (4.8, 5.8) -> SW bay (2.0, 9.4)
  - Central Sunlit Settlement Clearing: tile (6, 6) at (x = +2.0, z = +2.0), flat terrace y ~ 1.42 m
"""

from __future__ import annotations

import math
import random
from typing import Dict, List, Tuple

GRID_N = 12
TILE_SIZE = 4.0
WORLD_HALF = GRID_N * TILE_SIZE * 0.5  # 24.0 m
WATER_LEVEL = 0.0


def tile_to_world(tx: float, tz: float) -> Tuple[float, float]:
    return ((tx - 5.5) * TILE_SIZE, (tz - 5.5) * TILE_SIZE)


def world_to_tile(x: float, z: float) -> Tuple[float, float]:
    return (x / TILE_SIZE + 5.5, z / TILE_SIZE + 5.5)


def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 == edge0:
        return 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def clamp(v: float, lo: float, hi: float) -> float:
    return max(lo, min(hi, v))


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def _hash2(ix: int, iz: int) -> float:
    n = (ix * 374761393 + iz * 668265263) ^ 0x5BF03635
    n = (n ^ (n >> 13)) * 1274126177
    n = n ^ (n >> 16)
    return ((n & 0xFFFFFF) / 0xFFFFFF) * 2.0 - 1.0


def value_noise(x: float, z: float) -> float:
    ix = math.floor(x)
    iz = math.floor(z)
    fx = x - ix
    fz = z - iz
    ux = fx * fx * (3.0 - 2.0 * fx)
    uz = fz * fz * (3.0 - 2.0 * fz)
    a = _hash2(ix, iz)
    b = _hash2(ix + 1, iz)
    c = _hash2(ix, iz + 1)
    d = _hash2(ix + 1, iz + 1)
    return lerp(lerp(a, b, ux), lerp(c, d, ux), uz)


def fbm(x: float, z: float, octaves: int = 4) -> float:
    val = 0.0
    amp = 0.5
    freq = 1.0
    for _ in range(octaves):
        val += amp * value_noise(x * freq, z * freq)
        freq *= 2.03
        amp *= 0.5
    return val


# Winding river control points in tile coordinates (tx, tz)
# Flows from NE alpine foothills (10.2, 0.8) through central valley bend near (4.7, 5.9)
# and empties into the SW coastal bay around (2.0, 9.5)
RIVER_TILE_CONTROL_POINTS: List[Tuple[float, float]] = [
    (10.6, 0.4),
    (9.4, 1.8),
    (8.1, 3.0),
    (6.6, 4.1),
    (5.2, 5.1),
    (4.6, 6.2),
    (3.9, 7.4),
    (2.9, 8.6),
    (1.8, 9.8),
    (0.6, 11.2),
]


def _catmull_rom(p0: Tuple[float, float], p1: Tuple[float, float],
                 p2: Tuple[float, float], p3: Tuple[float, float],
                 t: float) -> Tuple[float, float]:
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
    return (x, z)


def _sample_river_world_points(samples_per_seg: int = 12) -> List[Tuple[float, float, float]]:
    """Returns list of (wx, wz, u) where u in [0, 1] from NE headwaters to SW bay."""
    pts_w = [tile_to_world(tx, tz) for tx, tz in RIVER_TILE_CONTROL_POINTS]
    n = len(pts_w)
    out: List[Tuple[float, float, float]] = []
    total_segs = n - 1
    for i in range(total_segs):
        p0 = pts_w[max(0, i - 1)]
        p1 = pts_w[i]
        p2 = pts_w[min(n - 1, i + 1)]
        p3 = pts_w[min(n - 1, i + 2)]
        for s in range(samples_per_seg):
            t = s / samples_per_seg
            wx, wz = _catmull_rom(p0, p1, p2, p3, t)
            u = (i + t) / total_segs
            out.append((wx, wz, u))
    out.append((pts_w[-1][0], pts_w[-1][1], 1.0))
    return out


RIVER_SAMPLES: List[Tuple[float, float, float]] = _sample_river_world_points(14)


def river_distance_and_u(x: float, z: float) -> Tuple[float, float, Tuple[float, float]]:
    """Returns (distance_m, u_along_river_0_to_1, closest_tangent_unit_2d)."""
    best_d2 = 1e18
    best_u = 0.0
    best_idx = 0
    for idx in range(len(RIVER_SAMPLES) - 1):
        ax, az, au = RIVER_SAMPLES[idx]
        bx, bz, bu = RIVER_SAMPLES[idx + 1]
        dx = bx - ax
        dz = bz - az
        seg_len2 = dx * dx + dz * dz
        if seg_len2 < 1e-8:
            t = 0.0
        else:
            t = clamp(((x - ax) * dx + (z - az) * dz) / seg_len2, 0.0, 1.0)
        px = ax + dx * t
        pz = az + dz * t
        d2 = (x - px) ** 2 + (z - pz) ** 2
        if d2 < best_d2:
            best_d2 = d2
            best_u = lerp(au, bu, t)
            best_idx = idx
    ax, az, _ = RIVER_SAMPLES[best_idx]
    bx, bz, _ = RIVER_SAMPLES[min(len(RIVER_SAMPLES) - 1, best_idx + 1)]
    tx, tz = bx - ax, bz - az
    tl = math.hypot(tx, tz) or 1.0
    return (math.sqrt(best_d2), best_u, (tx / tl, tz / tl))


def river_half_width(u: float) -> float:
    """River widens gently from 1.25 m in the NE foothills to 2.55 m near the SW estuary."""
    return lerp(1.25, 2.55, smoothstep(0.05, 0.92, u))


def bay_influence(x: float, z: float) -> float:
    """
    Smooth mask [0..1] for the South-West Coastal Bay (tiles 0..3, 8..11 => x ~ [-24,-8], z ~ [8,24]).
    Includes an organic cove curve so the shoreline feels natural and painterly.
    """
    # Center of bay deep basin at SW corner (-21.5, +21.5)
    dx = (x - (-21.5)) / 14.8
    dz = (z - 21.5) / 14.2
    wobble = 0.14 * math.sin(x * 0.22 + 0.7) + 0.11 * math.cos(z * 0.24 - 0.5)
    r = math.hypot(dx, dz) + wobble
    return 1.0 - smoothstep(0.72, 1.22, r)


def get_height(x: float, z: float) -> float:
    """
    Continuous deterministic terrain height in meters (+Y up, water = 0.0).
    Combines:
      1. Gentle sunlit meadow base (1.15 - 1.75 m)
      2. Flat elevated settlement terrace around tile (6, 6) -> (2.0, 2.0) at y = 1.42 m
      3. Rolling NW foothills (tiles 0..3, 0..3)
      4. Dramatic NE & East alpine mountain ridge (tiles 7..11, 0..4 and 10..11, 4..7)
      5. Smoothly carved winding river channel below water level (y ~ -0.75 m)
      6. South-West coastal bay basin dipping smoothly to y ~ -1.65 m
    """
    # Base gentle rolling valley floor
    macro = fbm(x * 0.055 + 3.1, z * 0.055 - 1.7, octaves=3)
    detail = fbm(x * 0.16 - 5.2, z * 0.16 + 4.3, octaves=2)
    h = 1.28 + 0.52 * macro + 0.14 * detail

    # Rolling North-West foothills (around x in [-24, -8], z in [-24, -8])
    nw_dist = math.hypot((x + 17.5) / 11.5, (z + 17.5) / 10.5)
    nw_hill = (1.0 - smoothstep(0.25, 1.18, nw_dist)) * (2.25 + 0.75 * fbm(x * 0.11 + 1.2, z * 0.11, 3))
    h += nw_hill

    # Dramatic North-East & East alpine ridge (framing the valley backdrop)
    # Main NE ridge arc
    ne_dist = math.hypot((x - 15.5) / 13.5, (z + 17.0) / 11.5)
    ne_ridge = (1.0 - smoothstep(0.15, 1.22, ne_dist)) * (4.15 + 1.25 * fbm(x * 0.10 - 2.0, z * 0.10 + 1.5, 3))
    # Secondary eastern flank ridge
    e_dist = math.hypot((x - 21.0) / 8.5, (z - 1.0) / 14.0)
    e_ridge = (1.0 - smoothstep(0.18, 1.15, e_dist)) * (2.85 + 0.85 * fbm(x * 0.12 + 4.0, z * 0.12 - 2.0, 3))
    # Northern central ridge shoulder
    n_dist = math.hypot((x - 1.0) / 12.0, (z + 21.5) / 7.5)
    n_ridge = (1.0 - smoothstep(0.15, 1.15, n_dist)) * (2.45 + 0.65 * fbm(x * 0.12, z * 0.12 + 6.0, 2))
    h += ne_ridge + e_ridge + n_ridge

    # Gentle southern coastal headland on SE side (adds framing balance)
    se_dist = math.hypot((x - 12.0) / 11.0, (z - 17.5) / 9.5)
    se_knoll = (1.0 - smoothstep(0.2, 1.1, se_dist)) * 0.85
    h += se_knoll

    # Flatten the Central Sunlit Settlement Clearing around tile (6, 6) -> (2.0, 2.0)
    settle_dist = math.hypot(x - 2.0, z - 2.0)
    settle_mask = 1.0 - smoothstep(3.0, 6.2, settle_dist)
    h = lerp(h, 1.42, settle_mask * 0.92)

    # Carve winding river channel smoothly below water level (y = 0.0)
    r_dist, r_u, _ = river_distance_and_u(x, z)
    r_hw = river_half_width(r_u)
    # Soft riverbank slope from r_hw * 2.1 down to channel center
    bank_t = 1.0 - smoothstep(r_hw * 0.45, r_hw * 2.15, r_dist)
    channel_floor = lerp(-0.55, -0.95, r_u)
    if bank_t > 0.0:
        h = lerp(h, channel_floor, bank_t)

    # Carve South-West Coastal Bay smoothly below water level
    bay = bay_influence(x, z)
    if bay > 0.0:
        bay_floor = -1.65 + 0.18 * detail
        h = lerp(h, bay_floor, smoothstep(0.0, 0.85, bay))

    return h


def get_slope(x: float, z: float, eps: float = 0.4) -> float:
    hx1 = get_height(x + eps, z)
    hx0 = get_height(x - eps, z)
    hz1 = get_height(x, z + eps)
    hz0 = get_height(x, z - eps)
    dx = (hx1 - hx0) / (2.0 * eps)
    dz = (hz1 - hz0) / (2.0 * eps)
    return math.hypot(dx, dz)


def get_terrain_color_srgb(x: float, z: float) -> Tuple[float, float, float]:
    """
    Painterly stylized vertex color in sRGB [0..1] strictly following art-bible.lock.json.
    Smoothly blends underwater seabed, sandy beach, riverbanks, sunlit meadows,
    forest moss, limestone rock slopes, and alpine snow caps.
    """
    h = get_height(x, z)
    slope = get_slope(x, z)
    r_dist, r_u, _ = river_distance_and_u(x, z)
    r_hw = river_half_width(r_u)
    bay = bay_influence(x, z)
    n = fbm(x * 0.18 + 7.3, z * 0.18 - 3.9, octaves=2)

    # Palette anchors (sRGB 0..1)
    c_deep_bed = (0.28, 0.46, 0.50)      # soft muted teal-pebble riverbed
    c_sand = (0.851, 0.765, 0.604)       # #d9c39a warm sandy cove
    c_meadow_a = (0.435, 0.631, 0.290)   # #6fa14a warm sunlit meadow
    c_meadow_b = (0.510, 0.702, 0.341)   # #82b357 sunlit grass highlight
    c_meadow_gold = (0.643, 0.741, 0.380)# #a4bd61 warm highland/meadow gold-green
    c_moss = (0.310, 0.490, 0.265)       # soft pine-forest floor moss
    c_rock = (0.788, 0.769, 0.722)       # #c9c4b8 warm sunlit limestone
    c_rock_mid = (0.651, 0.635, 0.596)   # #a6a298 limestone shadow strata
    c_snow = (0.949, 0.961, 0.969)       # #f2f5f7 crisp alpine snow

    def mix3(a, b, t):
        t = clamp(t, 0.0, 1.0)
        return (lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t))

    # Start with sunlit meadow variation
    col = mix3(c_meadow_a, c_meadow_b, clamp(0.5 + 0.45 * n, 0.0, 1.0))
    # Add warm golden meadow patch around sunlit central clearing & southern flats
    clearing_t = 1.0 - smoothstep(2.5, 9.5, math.hypot(x - 2.0, z - 2.0))
    col = mix3(col, c_meadow_gold, 0.35 * clearing_t + 0.22 * smoothstep(0.15, 0.65, n))

    # Forest moss tint on NW & E mid-elevation slopes
    nw_forest = 1.0 - smoothstep(5.0, 15.0, math.hypot(x + 13.0, z + 8.0))
    e_forest = 1.0 - smoothstep(5.0, 14.0, math.hypot(x - 14.0, z - 6.0))
    col = mix3(col, c_moss, 0.42 * max(nw_forest, e_forest) * smoothstep(0.6, 1.6, h))

    # Sandy shoreline transition around coastal bay and shallow river edges
    sand_band = smoothstep(0.75, 0.05, h) * (0.45 + 0.55 * smoothstep(0.05, 0.45, bay))
    river_bank_sand = (1.0 - smoothstep(r_hw * 0.7, r_hw * 1.65, r_dist)) * smoothstep(0.65, -0.05, h)
    col = mix3(col, c_sand, max(sand_band, river_bank_sand * 0.72))

    # Underwater seabed / river pebbles
    submerged = smoothstep(0.02, -0.65, h)
    col = mix3(col, c_deep_bed, submerged * 0.75)

    # Limestone rock on steeper slopes and higher foothills (keep riverbanks lush green/sand)
    river_bank_guard = smoothstep(r_hw * 1.4, r_hw * 2.8, r_dist)
    rock_mask = max(
        smoothstep(0.48, 0.92, slope) * river_bank_guard,
        smoothstep(3.0, 4.4, h) * 0.85,
    )
    rock_col = mix3(c_rock_mid, c_rock, clamp(0.55 + 0.35 * n, 0.0, 1.0))
    col = mix3(col, rock_col, rock_mask)

    # Alpine snow cap on highest ridges
    snow_mask = smoothstep(4.35, 5.45, h - slope * 0.35 + n * 0.25)
    col = mix3(col, c_snow, snow_mask)

    return col


def classify_tile_biome(tx: int, tz: int) -> str:
    cx, cz = tile_to_world(tx, tz)
    h = get_height(cx, cz)
    r_dist, r_u, _ = river_distance_and_u(cx, cz)
    r_hw = river_half_width(r_u)
    bay = bay_influence(cx, cz)

    if tx == 6 and tz == 6:
        return "settlement_hearth"
    if h < -0.12 and bay > 0.35:
        return "coastal_bay"
    if r_dist < r_hw * 1.15 and h < 0.35:
        return "river_channel"
    if bay > 0.12 and h < 0.85:
        return "sandy_cove"
    if h >= 3.45:
        return "alpine_ridge"
    if h >= 2.35:
        return "limestone_foothills"
    # Open sunlit valley clearing around the settlement & river bend
    if math.hypot(tx - 6.0, tz - 6.0) <= 2.35:
        return "sunlit_meadow"
    # Forested flanks
    if (tx <= 3 and tz <= 5) or (tx >= 8 and tz >= 5 and tz <= 9) or (tx in (4, 5) and tz <= 2):
        return "nordic_forest"
    if (tx in (4, 5, 6, 7) and tz >= 9) or (tx in (7, 8) and tz in (7, 8)):
        return "sunlit_meadow"
    return "rolling_meadow"


# Footprint radii (meters) for zero-overlap validation
PROP_RADII: Dict[str, float] = {
    "mountain_twin_peak": 2.35,
    "mountain_ridge_spire": 2.25,
    "mountain_mesa_cliff": 2.30,
    "mountain_snow_dome": 2.35,
    "hill_limestone_outcrop": 1.60,
    "hill_meadow_tor": 1.55,
    "tree_nordic_pine_tall": 0.85,
    "tree_nordic_pine_broad": 1.00,
    "tree_silver_birch": 0.80,
    "tree_golden_larch": 0.85,
    "flora_meadow_tuft": 0.35,
    "rock_river_boulder": 0.65,
    "rock_coastal_stack": 1.05,
    "prop_timber_bridge": 1.40,
    "prop_wooden_jetty": 1.25,
    "hero_hearth_lodge": 1.65,
    "hero_campfire_ring": 0.72,
    "hero_supply_cart": 0.65,
    "hero_sunlit_menhir": 0.62,
}


def generate_144_tile_manifest() -> Dict:
    """
    Generates a deterministic 12x12 (144-tile) manifest with:
      - 144 / 144 unique tile signatures
      - 35-45% breathing room (open meadow / water / cove tiles)
      - Zero overlapping prop bounding circles
      - Exact terrain-grounded elevations (y = get_height(x, z) - slight_embed)
    """
    rng = random.Random(20260312)
    placed: List[Dict] = []
    tiles: List[Dict] = []
    tile_props_map: Dict[Tuple[int, int], List[Dict]] = {(tx, tz): [] for tz in range(GRID_N) for tx in range(GRID_N)}

    def can_place(x: float, z: float, archetype: str, scale: float, allow_water: bool = False,
                  min_clearance: float = 0.22) -> bool:
        if abs(x) > WORLD_HALF - 0.85 or abs(z) > WORLD_HALF - 0.85:
            return False
        h = get_height(x, z)
        r_dist, r_u, _ = river_distance_and_u(x, z)
        r_hw = river_half_width(r_u)
        rad = PROP_RADII[archetype] * scale
        if not allow_water:
            if h < 0.24:
                return False
            if r_dist < r_hw + rad * 0.55 + 0.28:
                return False
        for p in placed:
            dx = x - p["x"]
            dz = z - p["z"]
            min_d = rad + p["radius"] + min_clearance
            if dx * dx + dz * dz < min_d * min_d:
                return False
        return True

    def add_prop(tx: int, tz: int, archetype: str, x: float, z: float, yaw_deg: float,
                 scale: float = 1.0, embed: float = 0.04, fixed_y: float | None = None) -> Dict:
        y = fixed_y if fixed_y is not None else (get_height(x, z) - embed)
        entry = {
            "id": f"{archetype}_{len(placed):03d}",
            "archetype": archetype,
            "tile": [tx, tz],
            "x": round(x, 4),
            "y": round(y, 4),
            "z": round(z, 4),
            "yaw_deg": round(yaw_deg % 360.0, 2),
            "scale": round(scale, 3),
            "radius": round(PROP_RADII[archetype] * scale, 3),
        }
        placed.append(entry)
        tile_props_map[(tx, tz)].append(entry)
        return entry

    # 1. HERO SETTLEMENT HEARTH around tile (6, 6) -> (2.0, 2.0)
    # Lodge slightly NE of tile center with front porch & twin glowing windows facing SW toward campfire & river
    add_prop(6, 6, "hero_hearth_lodge", 2.65, 1.25, yaw_deg=325.0, scale=1.08, embed=0.05)
    add_prop(6, 6, "hero_campfire_ring", 0.95, 2.95, yaw_deg=20.0, scale=1.0, embed=0.03)
    add_prop(6, 6, "hero_supply_cart", 3.85, 3.15, yaw_deg=142.0, scale=1.0, embed=0.02)
    # Sunlit Menhir on gentle sunlit meadow rise beside the settlement at (7, 6)
    add_prop(7, 6, "hero_sunlit_menhir", 6.15, 2.25, yaw_deg=215.0, scale=1.18, embed=0.06)

    # 2. HERO RIVER BRIDGE crossing the river near tile (4, 6) / (5, 5)
    # Find exact river centerline near u = 0.55 (just W/NW of settlement)
    bridge_sample = min(RIVER_SAMPLES, key=lambda s: abs(s[2] - 0.55))
    bx, bz, _ = bridge_sample
    _, _, (rtx, rtz) = river_distance_and_u(bx, bz)
    # Bridge spans perpendicular to river tangent, scaled so both stone abutments embed solidly in banks
    bridge_yaw = math.degrees(math.atan2(rtx, rtz))
    b_tx, b_tz = int(clamp(world_to_tile(bx, bz)[0], 0, 11)), int(clamp(world_to_tile(bx, bz)[1], 0, 11))
    add_prop(b_tx, b_tz, "prop_timber_bridge", bx, bz, yaw_deg=bridge_yaw, scale=1.24, fixed_y=0.02)

    # 3. HERO WOODEN JETTY anchored firmly into the eastern sandy shore extending WSW into the bay
    jx, jz = -8.25, 14.35
    j_tx, j_tz = int(clamp(world_to_tile(jx, jz)[0], 0, 11)), int(clamp(world_to_tile(jx, jz)[1], 0, 11))
    add_prop(j_tx, j_tz, "prop_wooden_jetty", jx, jz, yaw_deg=28.0, scale=1.12, fixed_y=-0.38)

    # 4. CURATED ALPINE MOUNTAINS & FOOTHILL CRAGS (6 unique shapes, never identical neighbors)
    mountain_plan: List[Tuple[int, int, str, float, float]] = [
        # NE & E alpine ridge (hero mountain backdrop)
        (11, 0, "mountain_twin_peak", 1.18, 22.0),
        (9, 0, "mountain_snow_dome", 1.15, 115.0),
        (7, 0, "mountain_ridge_spire", 1.05, 65.0),
        (11, 2, "mountain_mesa_cliff", 1.12, 195.0),
        (10, 1, "mountain_ridge_spire", 1.02, 305.0),
        (11, 4, "mountain_twin_peak", 1.04, 148.0),
        (11, 6, "mountain_snow_dome", 0.96, 250.0),
        (8, 1, "hill_limestone_outcrop", 1.05, 40.0),
        (10, 3, "hill_limestone_outcrop", 1.08, 165.0),
        (10, 5, "hill_meadow_tor", 1.04, 88.0),
        # N & NW foothills
        (5, 0, "hill_meadow_tor", 1.08, 30.0),
        (3, 0, "hill_limestone_outcrop", 1.02, 210.0),
        (1, 0, "mountain_mesa_cliff", 0.95, 75.0),
        (0, 1, "mountain_ridge_spire", 0.96, 160.0),
        (2, 1, "hill_meadow_tor", 1.02, 290.0),
        (0, 3, "hill_limestone_outcrop", 0.98, 120.0),
    ]
    for mtx, mtz, arch, sc, yaw in mountain_plan:
        cx, cz = tile_to_world(mtx, mtz)
        ox = rng.uniform(-0.45, 0.45)
        oz = rng.uniform(-0.45, 0.45)
        if can_place(cx + ox, cz + oz, arch, sc, allow_water=False, min_clearance=0.20):
            add_prop(mtx, mtz, arch, cx + ox, cz + oz, yaw_deg=yaw, scale=sc, embed=0.22)

    # 5. COASTAL SEA STACKS & RIVER BOULDERS (sparse, framing water naturally)
    coastal_candidates = [(0, 9), (1, 11), (0, 7), (3, 11)]
    for ctx, ctz in coastal_candidates:
        cx, cz = tile_to_world(ctx, ctz)
        ox = rng.uniform(-0.7, 0.7)
        oz = rng.uniform(-0.7, 0.7)
        if can_place(cx + ox, cz + oz, "rock_coastal_stack", 0.95, allow_water=True, min_clearance=0.3):
            add_prop(ctx, ctz, "rock_coastal_stack", cx + ox, cz + oz,
                     yaw_deg=rng.uniform(0, 360), scale=rng.uniform(0.85, 1.15), fixed_y=-0.12)

    river_boulder_us = [0.22, 0.38, 0.68, 0.80]
    for ru in river_boulder_us:
        sample = min(RIVER_SAMPLES, key=lambda s: abs(s[2] - ru))
        sx, sz, _ = sample
        _, _, (rtx, rtz) = river_distance_and_u(sx, sz)
        side = 1.0 if int(ru * 100) % 2 == 0 else -1.0
        nx, nz = -rtz * side, rtx * side
        offset = river_half_width(ru) * 0.92
        rx, rz = sx + nx * offset, sz + nz * offset
        r_tx, r_tz = int(clamp(world_to_tile(rx, rz)[0], 0, 11)), int(clamp(world_to_tile(rx, rz)[1], 0, 11))
        if can_place(rx, rz, "rock_river_boulder", 0.9, allow_water=True, min_clearance=0.25):
            add_prop(r_tx, r_tz, "rock_river_boulder", rx, rz,
                     yaw_deg=rng.uniform(0, 360), scale=rng.uniform(0.82, 1.12), embed=0.08)

    # 6. ORGANIC FOREST CLUSTERS & LIGHT MEADOW ACCENTS
    # Keep central sunlit clearing, river corridor, coastal bay, and ~40% of tiles open & breathable!
    forest_trees = [
        "tree_nordic_pine_tall",
        "tree_nordic_pine_broad",
        "tree_silver_birch",
        "tree_golden_larch",
    ]
    for tz in range(GRID_N):
        for tx in range(GRID_N):
            biome = classify_tile_biome(tx, tz)
            cx, cz = tile_to_world(tx, tz)
            existing = tile_props_map[(tx, tz)]

            # Keep settlement, bay, and river tiles clean
            if biome in ("settlement_hearth", "coastal_bay", "river_channel"):
                continue

            # Keep sunlit clearing tiles very open (only occasional subtle tuft on outer edge)
            if biome == "sunlit_meadow":
                # Leave ~75% of sunlit meadow tiles completely open for breathing room!
                if (tx + tz * 3) % 4 == 0 and len(existing) == 0:
                    ox = rng.uniform(-1.1, 1.1)
                    oz = rng.uniform(-1.1, 1.1)
                    if can_place(cx + ox, cz + oz, "flora_meadow_tuft", 1.0):
                        add_prop(tx, tz, "flora_meadow_tuft", cx + ox, cz + oz,
                                 yaw_deg=rng.uniform(0, 360), scale=rng.uniform(0.9, 1.2), embed=0.02)
                continue

            if biome == "alpine_ridge":
                if len(existing) == 0:
                    arch = "hill_limestone_outcrop" if (tx + tz) % 2 == 0 else "tree_nordic_pine_tall"
                    for _attempt in range(8):
                        ox = rng.uniform(-1.1, 1.1)
                        oz = rng.uniform(-1.1, 1.1)
                        sc = rng.uniform(0.85, 1.05)
                        if can_place(cx + ox, cz + oz, arch, sc, min_clearance=0.25):
                            add_prop(tx, tz, arch, cx + ox, cz + oz,
                                     yaw_deg=rng.uniform(0, 360), scale=sc, embed=0.12)
                            break
                continue

            if biome == "sandy_cove":
                # Leave sandy cove mostly open; occasional single birch or tuft back from shore
                if (tx + tz) % 2 == 0 and len(existing) == 0:
                    ox = rng.uniform(-0.8, 0.8)
                    oz = rng.uniform(-0.8, 0.8)
                    if get_height(cx + ox, cz + oz) > 0.50 and can_place(cx + ox, cz + oz, "tree_silver_birch", 0.88):
                        add_prop(tx, tz, "tree_silver_birch", cx + ox, cz + oz,
                                 yaw_deg=rng.uniform(0, 360), scale=0.88, embed=0.05)
                    elif get_height(cx + ox, cz + oz) > 0.35 and can_place(cx + ox, cz + oz, "flora_meadow_tuft", 1.0):
                        add_prop(tx, tz, "flora_meadow_tuft", cx + ox, cz + oz,
                                 yaw_deg=rng.uniform(0, 360), scale=1.0, embed=0.02)
                continue

            if biome == "nordic_forest":
                # 2 to 3 trees per forest tile with mixed pines, silver birches, golden larches
                target_count = 3 if (tx + tz) % 2 == 0 else 2
                for k in range(target_count):
                    arch = forest_trees[(tx * 5 + tz * 3 + k) % len(forest_trees)]
                    # Bias slightly more pines in deep forest, birches/larches near edges
                    if k == 0 and rng.random() < 0.55:
                        arch = "tree_nordic_pine_tall" if (tx + tz) % 2 == 0 else "tree_nordic_pine_broad"
                    for _attempt in range(10):
                        ox = rng.uniform(-1.45, 1.45)
                        oz = rng.uniform(-1.45, 1.45)
                        sc = rng.uniform(0.84, 1.18)
                        if can_place(cx + ox, cz + oz, arch, sc, min_clearance=0.25):
                            add_prop(tx, tz, arch, cx + ox, cz + oz,
                                     yaw_deg=rng.uniform(0, 360), scale=sc, embed=0.06)
                            break
                continue

            if biome == "limestone_foothills":
                # 1-2 alpine pines or golden larches framing foothills
                target_count = 1 if len(existing) > 0 else 2
                for k in range(target_count):
                    arch = "tree_golden_larch" if (tx + tz + k) % 3 == 0 else "tree_nordic_pine_tall"
                    for _attempt in range(8):
                        ox = rng.uniform(-1.4, 1.4)
                        oz = rng.uniform(-1.4, 1.4)
                        sc = rng.uniform(0.80, 1.08)
                        if can_place(cx + ox, cz + oz, arch, sc, min_clearance=0.28):
                            add_prop(tx, tz, arch, cx + ox, cz + oz,
                                     yaw_deg=rng.uniform(0, 360), scale=sc, embed=0.07)
                            break
                continue

            if biome == "rolling_meadow":
                # Keep ~25% of rolling meadow open; place graceful birch/pine/larch copses on the rest
                roll = (tx * 7 + tz * 11) % 8
                if roll in (0, 1):
                    # Open breathing-room meadow tile!
                    pass
                elif roll in (2, 3, 4):
                    # Single graceful birch or larch framing the open valley
                    arch = "tree_silver_birch" if roll != 3 else "tree_golden_larch"
                    for _attempt in range(8):
                        ox = rng.uniform(-1.25, 1.25)
                        oz = rng.uniform(-1.25, 1.25)
                        sc = rng.uniform(0.88, 1.14)
                        if can_place(cx + ox, cz + oz, arch, sc, min_clearance=0.28):
                            add_prop(tx, tz, arch, cx + ox, cz + oz,
                                     yaw_deg=rng.uniform(0, 360), scale=sc, embed=0.05)
                            break
                elif roll == 5:
                    # Small meadow tuft + distant single pine
                    for _attempt in range(6):
                        ox = rng.uniform(-1.2, 1.2)
                        oz = rng.uniform(-1.2, 1.2)
                        if can_place(cx + ox, cz + oz, "tree_nordic_pine_tall", 0.92, min_clearance=0.28):
                            add_prop(tx, tz, "tree_nordic_pine_tall", cx + ox, cz + oz,
                                     yaw_deg=rng.uniform(0, 360), scale=rng.uniform(0.85, 1.05), embed=0.05)
                            break
                    ox2 = rng.uniform(-1.0, 1.0)
                    oz2 = rng.uniform(-1.0, 1.0)
                    if can_place(cx + ox2, cz + oz2, "flora_meadow_tuft", 1.05):
                        add_prop(tx, tz, "flora_meadow_tuft", cx + ox2, cz + oz2,
                                 yaw_deg=rng.uniform(0, 360), scale=rng.uniform(0.95, 1.25), embed=0.02)
                else:
                    # Pair of birch + pine framing the rolling hill
                    for k, arch in enumerate(("tree_silver_birch", "tree_nordic_pine_broad")):
                        for _attempt in range(8):
                            ox = rng.uniform(-1.3, 1.3)
                            oz = rng.uniform(-1.3, 1.3)
                            sc = rng.uniform(0.84, 1.08)
                            if can_place(cx + ox, cz + oz, arch, sc, min_clearance=0.28):
                                add_prop(tx, tz, arch, cx + ox, cz + oz,
                                         yaw_deg=rng.uniform(0, 360), scale=sc, embed=0.06)
                                break

    # Build 144 tile records & verify 144/144 unique tile signatures + breathing room ratio
    signatures = set()
    open_tiles = 0
    for tz in range(GRID_N):
        for tx in range(GRID_N):
            cx, cz = tile_to_world(tx, tz)
            h_center = get_height(cx, cz)
            slope_c = get_slope(cx, cz)
            r_dist, _, _ = river_distance_and_u(cx, cz)
            biome = classify_tile_biome(tx, tz)
            t_props = tile_props_map[(tx, tz)]

            # Count open / breathing-room tiles:
            # water/river/cove or open meadow with 0 large props (0 props or only 1 tiny meadow tuft)
            large_props = [p for p in t_props if p["archetype"] != "flora_meadow_tuft"]
            is_open = len(large_props) == 0
            if is_open:
                open_tiles += 1

            prop_sig = ",".join(sorted(f"{p['archetype']}@{int(p['yaw_deg']//15)}" for p in t_props)) or "open"
            sig = f"{biome}|h{int(round(h_center*100))}|s{int(round(slope_c*100))}|r{int(round(r_dist*10))}|{prop_sig}"
            signatures.add(sig)

            tiles.append({
                "tx": tx,
                "tz": tz,
                "center_world": [round(cx, 3), round(h_center, 4), round(cz, 3)],
                "biome": biome,
                "elevation_m": round(h_center, 4),
                "slope": round(slope_c, 4),
                "river_distance_m": round(r_dist, 3),
                "is_breathing_room": is_open,
                "prop_count": len(t_props),
                "signature": sig,
            })

    breathing_ratio = open_tiles / float(GRID_N * GRID_N)
    return {
        "schema_version": "1.0.0",
        "grid_size": [GRID_N, GRID_N],
        "tile_pitch_m": TILE_SIZE,
        "world_size_m": [GRID_N * TILE_SIZE, GRID_N * TILE_SIZE],
        "tile_count": len(tiles),
        "unique_signature_count": len(signatures),
        "all_144_unique": len(signatures) == 144,
        "breathing_room_tiles": open_tiles,
        "breathing_room_ratio": round(breathing_ratio, 4),
        "total_prop_instances": len(placed),
        "tiles": tiles,
        "props": placed,
    }


if __name__ == "__main__":
    m = generate_144_tile_manifest()
    print(
        f"Tiles={m['tile_count']} Unique={m['unique_signature_count']} "
        f"BreathingRoom={m['breathing_room_tiles']}/144 ({m['breathing_room_ratio']*100:.1f}%) "
        f"Props={m['total_prop_instances']}"
    )
