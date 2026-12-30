# Civitas #115 — Official Weg C (Tiny Glade / Bad North / Dorfromantik) 12x12 Terrain & Wildlife Builder
# Blender 5.3.1 headless script consuming C# WorldMapBlueprint JSON:
#   Input:  data/showcase_12x12_wegC.json
#   Output:
#     - assets/glb/terrain_wegC_12x12.glb (260x260 sculpted organic 12x12 continent + 5 chiseled Alpine peaks)
#     - data/terrain_heightmap_12x12.bin (float32 260x260 exact heights for Godot grounding)
#     - data/terrain_heightmap_12x12.json (bounds, hex centers, main river & tributary splines)
#     - data/coast_sdf_12x12.bin (float32 512x512 continuous signed distance to organic coastline)
#     - assets/textures/coast_sdf_12x12.png (512x512 RGBA: R=coast_sdf, G=water_depth, B=river_mask, A=land_mask)
#     - assets/textures/splat_a_12x12.png (512x512 RGBA: R=Grass, G=ForestHumus, B=GraniteRock, A=SnowIce)
#     - assets/textures/splat_b_12x12.png (512x512 RGBA: R=GoldenSand, G=SwampMud, B=WheatLoam, A=RiverPebble)
#     - assets/wildlife/animal_bunny.glb (stylized miniature meadow bunny GLB, AuthoredOriginal)

import bpy
import bmesh
import math
import json
import struct
import os
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
DATA_DIR = os.path.join(PROJECT_DIR, "data")
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
TEX_DIR = os.path.join(PROJECT_DIR, "assets", "textures")
WILDLIFE_DIR = os.path.join(PROJECT_DIR, "assets", "wildlife")
os.makedirs(DATA_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(WILDLIFE_DIR, exist_ok=True)

BLUEPRINT_PATH = os.path.join(DATA_DIR, "showcase_12x12_wegC.json")
with open(BLUEPRINT_PATH, "r", encoding="utf-8-sig") as fp:
    BLUEPRINT = json.load(fp)

HEX_RADIUS = 3.20
SQRT3 = math.sqrt(3.0)
HEX_DX = SQRT3 * HEX_RADIUS       # ~5.54256 m
HEX_DZ = 1.5 * HEX_RADIUS         #  4.80000 m

WIDTH = int(BLUEPRINT.get("width", 12))
HEIGHT = int(BLUEPRINT.get("height", 12))
OFFSET_X = ((WIDTH - 1) * 0.5 + 0.25) * HEX_DX
OFFSET_Z = ((HEIGHT - 1) * 0.5) * HEX_DZ

GRID_N = 260
TEX_N = 512
MIN_X, MAX_X = -42.0, 42.0
MIN_Z, MAX_Z = -38.0, 38.0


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
    v += 0.50 * math.sin(x * 0.34 + 0.7) * math.cos(z * 0.31 - 0.5)
    v += 0.27 * math.sin(x * 0.78 - z * 0.64 + 1.8)
    v += 0.14 * math.cos(x * 1.62 + z * 1.43 - 0.9)
    v += 0.06 * math.sin(x * 3.31 - z * 2.99 + 2.3)
    v += 0.03 * math.cos(x * 6.53 + z * 5.81 - 1.1)
    return v


def ridged_noise(x, z):
    n1 = 1.0 - abs(math.sin(x * 0.85 + z * 0.55 + 0.42 * math.cos(z * 1.25)))
    n2 = 1.0 - abs(math.cos(x * 1.72 - z * 1.40 + 0.36 * math.sin(x * 1.55)))
    n3 = 1.0 - abs(math.sin(x * 3.25 + z * 2.85 - 0.6))
    return n1 * 0.52 + n2 * 0.32 + n3 * 0.16


def hex_norm_dist(dx, dz, radius=HEX_RADIUS):
    ax = abs(dx)
    az = abs(dz)
    apothem = radius * 0.86602540378
    return max(ax, ax * 0.5 + az * 0.86602540378) / apothem


# ---------------------------------------------------------------------------
# Build Continuous Meandering Mountain-to-Sea River Splines (Main + Tributary)
# ---------------------------------------------------------------------------
def build_catmull_rom_spline(river_coords, phase_seed: float = 0.6):
    raw_pts = []
    for idx, rc in enumerate(river_coords):
        cx, cz = hex_center(int(rc["q"]), int(rc["r"]))
        if idx == 0:
            raw_pts.append((cx + 0.25, cz + 1.45))
        else:
            meander = 0.72 * math.sin(idx * 1.65 + phase_seed)
            raw_pts.append((cx + meander, cz))
    if len(raw_pts) >= 2:
        lx, lz = raw_pts[-1]
        px, pz = raw_pts[-2]
        dx, dz = lx - px, lz - pz
        mag = max(math.hypot(dx, dz), 0.001)
        raw_pts.append((lx + (dx / mag) * 2.2, lz + (dz / mag) * 2.2 + 0.8))

    pts = [raw_pts[0]] + raw_pts + [raw_pts[-1]]
    dense = []
    steps_per_seg = 14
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


MAIN_RIVER_SPLINE = build_catmull_rom_spline(BLUEPRINT.get("riverPath", []), 0.6)
TRIBUTARY_SPLINES = [
    build_catmull_rom_spline(trib, 2.4 + idx * 1.3)
    for idx, trib in enumerate(BLUEPRINT.get("tributaryRivers") or [])
    if len(trib) >= 2
]


def eval_spline_dist_and_t(spline, x, z):
    if len(spline) < 2:
        return 99.0, 0.0
    best_d2 = 1e9
    best_idx = 0.0
    n = len(spline)
    for i in range(n - 1):
        ax, az = spline[i]
        bx, bz = spline[i + 1]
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
# Organic Rounded Coastline SDF (Bays, Coves, Peninsulas & Offshore Islet!)
# ---------------------------------------------------------------------------
def eval_coast_sdf(x, z):
    wx = x + 1.25 * fbm(x * 0.24 + 1.4, z * 0.24 - 2.1)
    wz = z + 1.25 * fbm(x * 0.24 - 3.2, z * 0.24 + 0.8)

    d = 99.0
    for tile in LAND_TILES:
        dx = wx - tile["cx"]
        dz = wz - tile["cz"]
        biome = tile["biome"]
        if biome == "coralLagoon":
            r_blob = 2.20
        elif biome == "coastalCove":
            # Offshore southern islet at (5,11) stays compact & charming
            r_blob = 2.30 if (tile["q"] == 5 and tile["r"] == 11) else 2.60
        elif biome in ("alpineMountain", "snowGlacier", "rockyMesa"):
            r_blob = 3.35
        else:
            r_blob = 3.18
        dist_circle = math.hypot(dx, dz) - r_blob
        # Tighter smooth-min for offshore islet so it remains a distinct island!
        k_blend = 0.85 if (tile["q"] == 5 and tile["r"] == 11) else 1.85
        d = smin(d, dist_circle, k_blend)

    d += 0.42 * fbm(x * 0.62 + 4.3, z * 0.62 - 1.9)
    return d


def eval_height_and_splats(x, z):
    coast_sdf = eval_coast_sdf(x, z)
    land_mask = 1.0 - smoothstep(-0.90, 0.78, coast_sdf)
    shelf_mask = 1.0 - smoothstep(0.40, 4.40, coast_sdf)

    deep_floor = -4.20 + 0.16 * fbm(x * 0.26, z * 0.26)
    shallow_shelf = -0.68 + 0.12 * fbm(x * 0.48, z * 0.48)
    land_base = 0.52 + 0.15 * fbm(x * 0.45, z * 0.45)

    h = deep_floor + (shallow_shelf - deep_floor) * shelf_mask
    h = h + (land_base - h) * land_mask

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
    mesa_warmth = 0.0
    canopy_ao = 0.0

    bwx = x + 0.48 * fbm(x * 0.55 + 3.1, z * 0.55 - 1.7)
    bwz = z + 0.48 * fbm(x * 0.55 - 2.3, z * 0.55 + 4.1)

    for tile in LAND_TILES:
        cx, cz = tile["cx"], tile["cz"]
        dx = x - cx
        dz = z - cz
        # Fast spatial reject: each tile only influences within ~7.8 m
        if abs(dx) > 7.8 or abs(dz) > 7.8:
            continue

        biome = tile["biome"]
        q, r = tile["q"], tile["r"]
        h_off = tile["heightOffset"]
        dist = math.hypot(dx, dz)
        hd = hex_norm_dist(dx, dz)

        wd = math.hypot(bwx - cx, bwz - cz)
        bw = math.exp(-(wd * wd) / (2.0 * (2.25 * 2.25)))

        # --- UPGRADED MOUNTAINS: 5 Chiseled, Multi-Ridged Fluted Alpine Silhouettes ---
        if biome == "alpineMountain":
            m_env = 1.0 - smoothstep(0.0, 1.06, dist / 3.75)
            if m_env > 0.001:
                seed_ang = (q * 1.37 + r * 2.19) % 6.283
                ang = math.atan2(dz, dx)
                # Sharp branching primary arêtes + secondary spur buttresses
                n_ridges = 5.0 if (q + r) % 2 == 0 else 4.0
                arete_main = math.pow(abs(math.cos(ang * (n_ridges * 0.5) + seed_ang)), 0.42)
                arete_spur = math.pow(abs(math.sin(ang * 1.5 - seed_ang * 0.7 + dist * 0.28)), 0.56)
                flute = math.pow(abs(math.sin(ang * 8.5 + 0.95 * math.sin(dist * 1.5 + seed_ang))), 0.80)
                couloir = (1.0 - arete_main) * smoothstep(0.12, 0.88, m_env)

                ridge_fac = 0.46 + 0.48 * arete_main + 0.16 * arete_spur - 0.12 * (1.0 - flute)
                crag = 0.86 * math.pow(ridged_noise(x * 1.25 + q, z * 1.25 - r), 1.48)

                # Dramatically varied peak heights driven by blueprint heightOffset (1.44..1.85 -> 4.9..7.4m!)
                peak_scale = 3.25 + (h_off - 1.30) * 5.20
                peak = math.pow(m_env, 1.18) * peak_scale * ridge_fac + crag * m_env

                # Asymmetric rocky shoulder buttress (unique orientation per peak!)
                sh_ang = seed_ang + 1.15
                sh_x = cx + math.cos(sh_ang) * 1.35
                sh_z = cz + math.sin(sh_ang) * 1.35
                d_sh = math.hypot(x - sh_x, z - sh_z)
                sh_env = math.exp(-(d_sh * d_sh) / 1.35) * m_env
                shoulder = (peak_scale * 0.62) * sh_env + 0.42 * ridged_noise(x * 1.5, z * 1.5) * sh_env

                h += max(peak, shoulder)
                couloir_accum = max(couloir_accum, couloir)
                ridge_accum = max(ridge_accum, arete_main * m_env)

        elif biome == "snowGlacier":
            m_env = 1.0 - smoothstep(0.0, 1.05, dist / 3.45)
            if m_env > 0.001:
                seed_ang = (q * 0.91 + r * 1.73) % 6.283
                ang = math.atan2(dz, dx)
                arete4 = math.pow(abs(math.cos(ang * 2.0 + seed_ang)), 0.50)
                flute = math.pow(abs(math.cos(ang * 6.5 - 0.4)), 0.85)
                couloir = (1.0 - arete4) * smoothstep(0.15, 0.85, m_env)
                ridge_fac = 0.54 + 0.42 * arete4 - 0.09 * (1.0 - flute)
                crag = 0.52 * math.pow(ridged_noise(x * 1.20 + q, z * 1.20), 1.42)
                glac_scale = 1.85 + (h_off - 0.90) * 3.80
                h += math.pow(m_env, 1.22) * glac_scale * ridge_fac + crag * m_env
                couloir_accum = max(couloir_accum, couloir)
                ridge_accum = max(ridge_accum, arete4 * m_env)

        elif biome == "glacialLake":
            # Sparkling alpine glacial tarn carved down to water level, framed by snowy highland rim!
            basin_r = 2.15 + 0.22 * math.sin(math.atan2(dz, dx) * 3.0 + 0.7)
            basin_t = 1.0 - smoothstep(basin_r * 0.42, basin_r * 1.12, dist)
            rim_t = math.exp(-((dist - basin_r * 1.14) ** 2) / 0.75)
            h = h * (1.0 - basin_t) + (-0.72 + 0.05 * fbm(x * 1.8, z * 1.8)) * basin_t
            h += 0.42 * rim_t

        elif biome == "goldHill":
            gh_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if gh_env > 0.001:
                raw_hill = math.pow(gh_env, 1.12) * 1.65
                terrace = raw_hill + 0.11 * math.sin(raw_hill * 7.2)
                h += terrace + 0.20 * ridged_noise(x * 1.25, z * 1.25) * gh_env
                mesa_warmth = max(mesa_warmth, gh_env * 0.55)

        elif biome == "copperCrag":
            cc_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if cc_env > 0.001:
                crag_h = math.pow(cc_env, 1.08) * 1.85 + 0.34 * ridged_noise(x * 1.55, z * 1.55) * cc_env
                h += crag_h
                mesa_warmth = max(mesa_warmth, cc_env * 0.85)

        elif biome == "marbleOutcrop":
            mo_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if mo_env > 0.001:
                quarry_h = math.pow(mo_env, 1.14) * 1.45
                steps = 0.09 * math.sin(quarry_h * 9.0)
                h += quarry_h + steps + 0.14 * ridged_noise(x * 1.35, z * 1.35) * mo_env

        elif biome == "rockyMesa":
            rm_env = 1.0 - smoothstep(0.22, 0.94, hd)
            if rm_env > 0.001:
                mesa_h = 1.85 * smoothstep(0.0, 0.56, rm_env)
                strata = 0.14 * math.sin(mesa_h * 9.5) * (1.0 - smoothstep(0.54, 0.86, rm_env))
                h += mesa_h + strata + 0.16 * fbm(x * 1.4, z * 1.4) * rm_env
                mesa_warmth = max(mesa_warmth, smoothstep(0.05, 0.55, rm_env))

        elif biome == "wineHills":
            wh_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if wh_env > 0.001:
                slope_s = clamp((-dz + 2.0) / 4.0, 0.0, 1.0)
                base_slope = (0.40 + 0.82 * slope_s) * wh_env
                curved_r = math.hypot(dx - 0.6, dz + 2.2)
                terraces = 0.075 * math.sin(curved_r * 4.4) * wh_env
                h += base_slope + terraces

        elif biome == "crystalPond":
            basin_r = 2.15 + 0.25 * math.sin(math.atan2(dz, dx) * 3.0 + q)
            basin_t = 1.0 - smoothstep(basin_r * 0.44, basin_r * 1.12, dist)
            rim_t = math.exp(-((dist - basin_r * 1.08) ** 2) / 0.55)
            h = h * (1.0 - basin_t) + (-0.68 + 0.06 * fbm(x * 1.8, z * 1.8)) * basin_t
            h += 0.16 * rim_t

        elif biome == "mistySwamp":
            sw_r = 2.20 + 0.26 * math.cos(math.atan2(dz, dx) * 4.0 + q)
            sw_t = 1.0 - smoothstep(sw_r * 0.42, sw_r * 1.12, dist)
            h = h * (1.0 - sw_t) + (-0.28 + 0.04 * fbm(x * 2.0, z * 2.0)) * sw_t
            for hx, hz, hr in [(-0.9, -0.7, 0.65), (0.85, -0.55, 0.60), (-0.55, 0.95, 0.62), (0.95, 0.85, 0.58)]:
                dh = math.hypot(dx - hx, dz - hz)
                h += 0.44 * math.exp(-(dh * dh) / (hr * hr * 0.65))

        elif biome == "desertDunes":
            dd_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if dd_env > 0.001:
                dune = 0.54 * math.sin(dx * 1.32 + dz * 0.82 + 0.55 * math.cos(dz * 1.45)) + 0.22 * math.cos(dx * 2.35 - dz * 1.75)
                h += (0.30 + dune) * dd_env

        elif biome == "desertOasis":
            oo_env = 1.0 - smoothstep(0.0, 0.96, hd)
            pool_r = 1.42 + 0.15 * math.sin(math.atan2(dz, dx) * 3.0 + q)
            pool_t = 1.0 - smoothstep(pool_r * 0.44, pool_r * 1.12, dist)
            dune_rim = 0.38 * math.exp(-((dist - 2.10) ** 2) / 0.85) * oo_env
            h += dune_rim
            h = h * (1.0 - pool_t) + (-0.44 + 0.04 * fbm(x * 2.0, z * 2.0)) * pool_t

        elif biome == "coralLagoon":
            lag_r = 2.25
            lag_t = 1.0 - smoothstep(0.35, lag_r * 1.16, math.hypot(dx, dz - 0.35))
            h = h * (1.0 - lag_t) + (-0.52 + 0.06 * fbm(x * 1.7, z * 1.7)) * lag_t

        elif biome == "coastalCove":
            # Silky open golden beach gently sloping toward the sea (ZERO circular donut holes!)
            cove_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if cove_env > 0.001:
                beach_h = 0.24 + 0.10 * fbm(x * 1.1, z * 1.1)
                h = h * (1.0 - cove_env * 0.65) + min(h, beach_h) * (cove_env * 0.65)

        elif biome in ("oakForest", "birchForest", "pineTaiga", "tropicalJungle", "cherryBlossomGrove"):
            f_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if f_env > 0.001:
                h += (0.18 + 0.20 * fbm(x * 0.88 + q, z * 0.88 + r)) * f_env
                # Soft dappled canopy ground darkening beneath forests!
                canopy_ao = max(canopy_ao, f_env * (0.68 if biome != "cherryBlossomGrove" else 0.42))

        elif biome in ("wildflowerMeadow", "goldenWheat"):
            m_env = 1.0 - smoothstep(0.0, 0.96, hd)
            if m_env > 0.001:
                h += (0.09 + 0.11 * fbm(x * 0.82, z * 0.82)) * m_env

        # --- Splat Material Accumulation ---
        if biome == "alpineMountain":
            w_rock += bw * 1.25
        elif biome == "snowGlacier":
            w_snow += bw * 1.15
            w_rock += bw * 0.32
        elif biome == "glacialLake":
            w_pebble += bw * 0.80
            w_snow += bw * 0.45
        elif biome in ("pineTaiga", "oakForest", "birchForest", "tropicalJungle"):
            w_forest += bw * 1.28
        elif biome == "cherryBlossomGrove":
            w_grass += bw * 0.95
            w_forest += bw * 0.45
        elif biome == "wildflowerMeadow":
            w_grass += bw * 1.22
        elif biome == "wineHills":
            w_grass += bw * 0.78
            w_wheat += bw * 0.34
        elif biome == "goldenWheat":
            w_wheat += bw * 1.22
            w_grass += bw * 0.24
        elif biome == "goldHill":
            w_rock += bw * 0.85
            w_grass += bw * 0.38
        elif biome == "copperCrag":
            w_rock += bw * 1.15
            w_sand += bw * 0.22
        elif biome == "marbleOutcrop":
            w_snow += bw * 0.55
            w_rock += bw * 0.50
            w_grass += bw * 0.30
        elif biome == "rockyMesa":
            w_rock += bw * 1.28
            w_sand += bw * 0.28
        elif biome == "desertDunes":
            w_sand += bw * 1.40
        elif biome == "desertOasis":
            if dist < 1.85:
                w_grass += bw * 0.80
                w_sand += bw * 0.42
            else:
                w_sand += bw * 1.25
        elif biome == "mistySwamp":
            w_swamp += bw * 1.35
        elif biome == "crystalPond":
            w_pebble += bw * 0.85
            w_grass += bw * 0.50
        elif biome in ("coastalCove", "coralLagoon"):
            w_sand += bw * 1.28
            w_pebble += bw * 0.25

    # --- Carve BOTH Continuous Meandering Mountain-to-Sea Rivers ---
    river_carve = 0.0
    river_bank = 0.0

    # Main River (silky gentle banks, zero jagged edge staircasing)
    r_dist, r_t = eval_spline_dist_and_t(MAIN_RIVER_SPLINE, x, z)
    r_half_w = 0.62 + 0.58 * smoothstep(0.06, 0.92, r_t)
    r_active = smoothstep(0.02, 0.10, r_t)
    mc = (1.0 - smoothstep(r_half_w * 0.35, r_half_w * 1.55, r_dist)) * r_active
    mb = (1.0 - smoothstep(r_half_w * 0.90, r_half_w * 2.15, r_dist)) * r_active
    if mc > 0.001:
        bed_y = -0.38 - 0.14 * smoothstep(0.25, 0.90, r_t) + 0.03 * fbm(x * 3.0, z * 3.0)
        h = h * (1.0 - mc) + min(h, bed_y) * mc
    river_carve = max(river_carve, mc)
    river_bank = max(river_bank, mb)

    # Eastern Tributary Stream
    for trib_spline in TRIBUTARY_SPLINES:
        td, tt = eval_spline_dist_and_t(trib_spline, x, z)
        t_half_w = 0.45 + 0.42 * smoothstep(0.08, 0.92, tt)
        t_active = smoothstep(0.03, 0.12, tt)
        tc = (1.0 - smoothstep(t_half_w * 0.35, t_half_w * 1.55, td)) * t_active
        tb = (1.0 - smoothstep(t_half_w * 0.90, t_half_w * 2.10, td)) * t_active
        if tc > 0.001:
            t_bed = -0.32 - 0.12 * smoothstep(0.25, 0.90, tt) + 0.025 * fbm(x * 3.1, z * 3.1)
            h = h * (1.0 - tc) + min(h, t_bed) * tc
        river_carve = max(river_carve, tc)
        river_bank = max(river_bank, tb)

    if river_carve > 0.001:
        w_pebble += river_carve * 2.2
    if river_bank > 0.001:
        w_pebble += river_bank * 0.85
        w_grass += river_bank * 0.35

    # --- Elevation-Driven Alpine Rock & Cavity-Nested Snow Fingers ---
    snow_line = 2.65 - 0.85 * couloir_accum + 0.24 * fbm(x * 1.15, z * 1.15)
    alpine_snow = smoothstep(snow_line, snow_line + 0.85, h) * (1.0 - mesa_warmth * 0.85)
    ridge_rock = smoothstep(1.40, 2.35, h) * (0.48 + 0.65 * ridge_accum) * (1.0 - smoothstep(3.85, 5.10, h))
    w_snow = max(w_snow, alpine_snow * 2.5)
    w_rock = max(w_rock, ridge_rock * 1.9)

    # Golden sandy beaches all around organic shoreline!
    beach_band = (1.0 - smoothstep(-0.38, 0.68, abs(coast_sdf))) * (1.0 - smoothstep(0.55, 1.50, h))
    w_sand += beach_band * 1.20
    if h < 0.06:
        w_pebble += smoothstep(0.06, -0.30, h) * 0.65

    w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 1e-5)
    splat_a = (w_grass / w_sum, w_forest / w_sum, w_rock / w_sum, w_snow / w_sum)
    splat_b = (w_sand / w_sum, w_swamp / w_sum, w_wheat / w_sum, w_pebble / w_sum)
    return h, splat_a, splat_b, coast_sdf, river_carve, land_mask, couloir_accum, ridge_accum, mesa_warmth, canopy_ao


def build_terrain_mesh():
    print(f"[WegC 12x12] Sculpting {GRID_N}x{GRID_N} organic 12x12 continent terrain...")
    bpy.ops.wm.read_factory_settings(use_empty=True)

    heights = [0.0] * (GRID_N * GRID_N)
    couloirs = [0.0] * (GRID_N * GRID_N)
    ridges = [0.0] * (GRID_N * GRID_N)
    mesa_masks = [0.0] * (GRID_N * GRID_N)
    canopy_aos = [0.0] * (GRID_N * GRID_N)

    dx = (MAX_X - MIN_X) / (GRID_N - 1)
    dz = (MAX_Z - MIN_Z) / (GRID_N - 1)

    for iz in range(GRID_N):
        z = MIN_Z + iz * dz
        for ix in range(GRID_N):
            x = MIN_X + ix * dx
            h, _sa, _sb, _csdf, _rc, _lm, couloir, ridge, mesa_w, c_ao = eval_height_and_splats(x, z)
            idx = iz * GRID_N + ix
            heights[idx] = h
            couloirs[idx] = couloir
            ridges[idx] = ridge
            mesa_masks[idx] = mesa_w
            canopy_aos[idx] = c_ao

    hm_bin = os.path.join(DATA_DIR, "terrain_heightmap_12x12.bin")
    with open(hm_bin, "wb") as f:
        f.write(struct.pack(f"<{len(heights)}f", *heights))

    hm_json = os.path.join(DATA_DIR, "terrain_heightmap_12x12.json")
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
                "river_spline": [[round(p[0], 4), round(p[1], 4)] for p in MAIN_RIVER_SPLINE],
                "tributary_splines": [
                    [[round(p[0], 4), round(p[1], 4)] for p in sp]
                    for sp in TRIBUTARY_SPLINES
                ],
                "tiles": TILES,
            },
            f,
            indent=2,
        )

    mesh = bpy.data.meshes.new("TerrainWegC12x12Mesh")
    obj = bpy.data.objects.new("TerrainWegC12x12", mesh)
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
            curv = h_c - h_avg
            # Curvature AO + soft dappled canopy ground darkening beneath woodlands
            ao = clamp(0.86 + curv * 2.1 - canopy_aos[idx] * 0.22, 0.34, 1.0)
            loop[col_layer] = (
                clamp(ridges[idx], 0.0, 1.0),
                clamp(couloirs[idx], 0.0, 1.0),
                clamp(mesa_masks[idx], 0.0, 1.0),
                ao,
            )

    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new("TerrainWegC12x12Mat")
    mesh.materials.append(mat)

    glb_path = os.path.join(GLB_DIR, "terrain_wegC_12x12.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_vertex_color="ACTIVE",
    )
    print(f"[WegC 12x12] Exported {glb_path} ({len(mesh.vertices)} verts, {len(mesh.polygons)} faces)")


def bake_splats_and_coast_sdf():
    print(f"[WegC 12x12] Baking {TEX_N}x{TEX_N} splat_a_12x12, splat_b_12x12, coast_sdf_12x12...")
    img_a = bpy.data.images.new("splat_a_12x12", width=TEX_N, height=TEX_N, alpha=True)
    img_b = bpy.data.images.new("splat_b_12x12", width=TEX_N, height=TEX_N, alpha=True)
    img_sdf = bpy.data.images.new("coast_sdf_12x12", width=TEX_N, height=TEX_N, alpha=True)

    pix_a = [0.0] * (TEX_N * TEX_N * 4)
    pix_b = [0.0] * (TEX_N * TEX_N * 4)
    pix_sdf = [0.0] * (TEX_N * TEX_N * 4)
    sdf_floats = [0.0] * (TEX_N * TEX_N)

    for iy in range(TEX_N):
        v = 1.0 - (iy / (TEX_N - 1.0))
        z = MIN_Z + v * (MAX_Z - MIN_Z)
        for ix in range(TEX_N):
            u = ix / (TEX_N - 1.0)
            x = MIN_X + u * (MAX_X - MIN_X)
            h, sa, sb, csdf, r_carve, land_mask, _coul, _rid, _mw, _cao = eval_height_and_splats(x, z)

            p = (iy * TEX_N + ix) * 4
            pix_a[p + 0] = sa[0]
            pix_a[p + 1] = sa[1]
            pix_a[p + 2] = sa[2]
            pix_a[p + 3] = sa[3]

            pix_b[p + 0] = sb[0]
            pix_b[p + 1] = sb[1]
            pix_b[p + 2] = sb[2]
            pix_b[p + 3] = sb[3]

            sdf_norm = clamp((csdf + 6.0) / 16.0, 0.0, 1.0)
            water_depth = clamp(max(0.0, -h) / 4.2, 0.0, 1.0)
            pix_sdf[p + 0] = sdf_norm
            pix_sdf[p + 1] = water_depth
            pix_sdf[p + 2] = clamp(r_carve, 0.0, 1.0)
            pix_sdf[p + 3] = clamp(land_mask, 0.0, 1.0)

            row_top = (TEX_N - 1 - iy) * TEX_N + ix
            sdf_floats[row_top] = csdf

    img_a.pixels = pix_a
    img_a.filepath_raw = os.path.join(TEX_DIR, "splat_a_12x12.png")
    img_a.file_format = "PNG"
    img_a.save()

    img_b.pixels = pix_b
    img_b.filepath_raw = os.path.join(TEX_DIR, "splat_b_12x12.png")
    img_b.file_format = "PNG"
    img_b.save()

    img_sdf.pixels = pix_sdf
    img_sdf.filepath_raw = os.path.join(TEX_DIR, "coast_sdf_12x12.png")
    img_sdf.file_format = "PNG"
    img_sdf.save()

    sdf_bin = os.path.join(DATA_DIR, "coast_sdf_12x12.bin")
    with open(sdf_bin, "wb") as f:
        f.write(struct.pack(f"<{len(sdf_floats)}f", *sdf_floats))

    print("[WegC 12x12] Saved splat_a_12x12.png, splat_b_12x12.png, coast_sdf_12x12.png & .bin!")


def build_stylized_bunny_glb():
    """Author a cute stylized miniature meadow bunny GLB (AuthoredOriginal, zero runtime primitives!)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)

    mat_fur = bpy.data.materials.new("BunnyWarmCream")
    mat_fur.use_nodes = True
    bsdf = mat_fur.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.92, 0.85, 0.76, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.86

    mat_tail = bpy.data.materials.new("BunnyCottonTail")
    mat_tail.use_nodes = True
    bsdf_t = mat_tail.node_tree.nodes.get("Principled BSDF")
    if bsdf_t:
        bsdf_t.inputs["Base Color"].default_value = (0.99, 0.98, 0.96, 1.0)
        bsdf_t.inputs["Roughness"].default_value = 0.90

    parts = [
        ("BunnyBody", (0.0, 0.0, 0.16), (0.15, 0.22, 0.15), (0.0, 0.0, 0.0), mat_fur),
        ("BunnyHead", (0.0, 0.20, 0.26), (0.11, 0.12, 0.11), (0.0, 0.0, 0.0), mat_fur),
        ("BunnyEarL", (-0.055, 0.18, 0.42), (0.032, 0.038, 0.13), (-0.18, 0.12, 0.0), mat_fur),
        ("BunnyEarR", (0.055, 0.18, 0.42), (0.032, 0.038, 0.13), (-0.18, -0.12, 0.0), mat_fur),
        ("BunnyTail", (0.0, -0.22, 0.14), (0.07, 0.07, 0.07), (0.0, 0.0, 0.0), mat_tail),
    ]

    for name, loc, scale, rot, mat in parts:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=1.0, location=loc)
        obj = bpy.context.active_object
        obj.name = name
        obj.scale = scale
        obj.rotation_euler = rot
        obj.data.materials.append(mat)
        for poly in obj.data.polygons:
            poly.use_smooth = True

    bunny_path = os.path.join(WILDLIFE_DIR, "animal_bunny.glb")
    bpy.ops.export_scene.gltf(
        filepath=bunny_path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
    )
    print(f"[WegC 12x12] Exported stylized wildlife bunny -> {bunny_path}")


if __name__ == "__main__":
    build_terrain_mesh()
    bake_splats_and_coast_sdf()
    build_stylized_bunny_glb()
    print("[WegC 12x12] All Blender assets generated successfully.")
