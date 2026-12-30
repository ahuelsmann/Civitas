# Civitas #113 — Official Weg C 24x24 (576 Miniature Worlds) Terrain, 512x512 Heightmap & Coastline SDF Builder
# Blender 5.3 headless script consuming C# WorldMapBlueprint JSON packages for Earth & Kepler-442b:
#   Inputs:
#     - data/showcase_24x24_wegC.json   (suffix: earth)
#     - data/exoplanet_24x24_wegC.json  (suffix: kepler)
#   Outputs (per planet suffix):
#     - assets/glb/terrain_wegC_24x24_<suffix>.glb (300x300 sculpted organic 24x24 continent + alpine massifs)
#     - data/terrain_heightmap_24x24_<suffix>.bin  (float32 512x512 exact heights for bilinear Godot grounding)
#     - data/terrain_heightmap_24x24_<suffix>.json (bounds, hex params, main river & tributary splines)
#     - data/coast_sdf_24x24_<suffix>.bin          (float32 512x512 continuous signed distance to organic coastline)
#     - assets/textures/coast_sdf_24x24_<suffix>.png (512x512 RGBA: R=coast_sdf, G=water_depth, B=river_mask, A=land_mask)
#     - assets/textures/splat_a_24x24_<suffix>.png   (512x512 RGBA: R=Grass, G=ForestHumus, B=GraniteRock, A=SnowIce)
#     - assets/textures/splat_b_24x24_<suffix>.png   (512x512 RGBA: R=GoldenSand, G=SwampMud, B=WheatLoam, A=RiverPebble)

import bpy
import bmesh
import math
import json
import struct
import os
import sys
import time

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
DATA_DIR = os.path.join(PROJECT_DIR, "data")
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
TEX_DIR = os.path.join(PROJECT_DIR, "assets", "textures")
os.makedirs(DATA_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)

HEX_RADIUS = 3.20
SQRT3 = math.sqrt(3.0)
HEX_DX = SQRT3 * HEX_RADIUS       # ~5.54256 m
HEX_DZ = 1.5 * HEX_RADIUS         #  4.80000 m

MESH_N = 300
TEX_N = 512
MIN_X, MAX_X = -76.0, 76.0
MIN_Z, MAX_Z = -66.0, 66.0
BUCKET_SIZE = 8.0


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    if e1 == e0:
        return 0.0
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smin(a, b, k):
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


def build_catmull_rom_spline(river_coords, hex_center_fn, phase_seed: float = 0.6):
    raw_pts = []
    for idx, rc in enumerate(river_coords):
        cx, cz = hex_center_fn(int(rc["q"]), int(rc["r"]))
        if idx == 0:
            raw_pts.append((cx + 0.25, cz + 1.45))
        else:
            meander = 0.82 * math.sin(idx * 1.42 + phase_seed)
            raw_pts.append((cx + meander, cz))
    if len(raw_pts) >= 2:
        lx, lz = raw_pts[-1]
        px, pz = raw_pts[-2]
        dx, dz = lx - px, lz - pz
        mag = max(math.hypot(dx, dz), 0.001)
        raw_pts.append((lx + (dx / mag) * 2.4, lz + (dz / mag) * 2.4 + 0.9))

    pts = [raw_pts[0]] + raw_pts + [raw_pts[-1]]
    dense = []
    steps_per_seg = 10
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


def precompute_spline_segments(spline):
    segs = []
    n = len(spline)
    if n < 2:
        return segs, 0.0, 0.0, 0.0, 0.0
    xs = [p[0] for p in spline]
    zs = [p[1] for p in spline]
    inv_n = 1.0 / max(float(n - 1), 1.0)
    for i in range(n - 1):
        ax, az = spline[i]
        bx, bz = spline[i + 1]
        abx, abz = bx - ax, bz - az
        ab2 = abx * abx + abz * abz
        segs.append((ax, az, abx, abz, ab2, i, inv_n))
    return segs, min(xs) - 4.0, max(xs) + 4.0, min(zs) - 4.0, max(zs) + 4.0


def eval_spline_fast(seg_pack, x, z):
    segs, min_sx, max_sx, min_sz, max_sz = seg_pack
    if not segs or x < min_sx or x > max_sx or z < min_sz or z > max_sz:
        return 99.0, 0.0
    best_d2 = 1e9
    best_t = 0.0
    for ax, az, abx, abz, ab2, i, inv_n in segs:
        if ab2 < 1e-8:
            t = 0.0
        else:
            t = ((x - ax) * abx + (z - az) * abz) / ab2
            if t < 0.0:
                t = 0.0
            elif t > 1.0:
                t = 1.0
        dx = x - (ax + abx * t)
        dz = z - (az + abz * t)
        d2 = dx * dx + dz * dz
        if d2 < best_d2:
            best_d2 = d2
            best_t = (i + t) * inv_n
    return math.sqrt(best_d2), best_t


def build_planet_package(blueprint_filename: str, suffix: str):
    t0 = time.time()
    is_mars = (suffix == "mars")
    bp_path = os.path.join(DATA_DIR, blueprint_filename)
    with open(bp_path, "r", encoding="utf-8-sig") as fp:
        blueprint = json.load(fp)

    width = int(blueprint.get("width", 24))
    height = int(blueprint.get("height", 24))
    offset_x = ((width - 1) * 0.5 + 0.25) * HEX_DX
    offset_z = ((height - 1) * 0.5) * HEX_DZ

    def hex_center(q: int, r: int):
        return HEX_DX * (q + 0.5 * (r & 1)) - offset_x, HEX_DZ * r - offset_z

    tiles = []
    land_tiles = []
    buckets = {}

    for t in blueprint["tiles"]:
        q = int(t["coord"]["q"])
        r = int(t["coord"]["r"])
        cx, cz = hex_center(q, r)
        biome = t["biome"]
        entry = {
            "q": q,
            "r": r,
            "biome": biome,
            "elevation": t["elevation"],
            "resource": t["resource"],
            "hasRiver": bool(t["hasRiver"]),
            "heightOffset": float(t.get("heightOffset", 0.0)),
            "rotationDegrees": float(t.get("rotationDegrees", 0.0)),
            "cx": round(cx, 5),
            "cz": round(cz, 5),
        }
        tiles.append(entry)
        if biome != "ocean":
            if biome in ("coralLagoon", "coralReefAtoll"):
                entry["r_blob"] = 2.25
            elif biome in ("coastalCove", "mangroveDelta"):
                entry["r_blob"] = 2.65
            elif biome in ("alpineMountain", "snowGlacier", "rockyMesa", "volcanicCaldera", "basaltCliffs", "chalkCliffs"):
                entry["r_blob"] = 3.35
            else:
                entry["r_blob"] = 3.18
            land_tiles.append(entry)
            bx = int(math.floor(cx / BUCKET_SIZE))
            bz = int(math.floor(cz / BUCKET_SIZE))
            for ox in (-1, 0, 1):
                for oz in (-1, 0, 1):
                    buckets.setdefault((bx + ox, bz + oz), []).append(entry)

    main_spline = build_catmull_rom_spline(blueprint.get("riverPath", []), hex_center, 0.6)
    trib_splines = [
        build_catmull_rom_spline(trib, hex_center, 2.2 + idx * 1.4)
        for idx, trib in enumerate(blueprint.get("tributaryRivers") or [])
        if len(trib) >= 2
    ]
    main_seg_pack = precompute_spline_segments(main_spline)
    trib_seg_packs = [precompute_spline_segments(sp) for sp in trib_splines]

    def get_nearby_tiles(x, z):
        bx = int(math.floor(x / BUCKET_SIZE))
        bz = int(math.floor(z / BUCKET_SIZE))
        return buckets.get((bx, bz), ())

    def eval_coast_sdf(x, z, nearby):
        if not nearby:
            return 14.0
        wx = x + 1.25 * fbm(x * 0.24 + 1.4, z * 0.24 - 2.1)
        wz = z + 1.25 * fbm(x * 0.24 - 3.2, z * 0.24 + 0.8)
        d = 99.0
        for tile in nearby:
            dx = wx - tile["cx"]
            dz = wz - tile["cz"]
            dist_circle = math.hypot(dx, dz) - tile["r_blob"]
            d = smin(d, dist_circle, 1.75)
        d += 0.42 * fbm(x * 0.62 + 4.3, z * 0.62 - 1.9)
        return d

    def eval_height_and_splats(x, z):
        nearby = get_nearby_tiles(x, z)
        if is_mars:
            coast_sdf = -8.0
            land_mask = 1.0
            # Continuous sweeping world-space Martian wind-sculpted desert dunes (ZERO hex bubble-wrap bumps!)
            macro_dune = 0.42 * math.sin(x * 0.14 + z * 0.09 + 1.35 * fbm(x * 0.06, z * 0.06))
            med_dune = 0.18 * math.sin(x * 0.32 - z * 0.21 + 0.8 * fbm(x * 0.12 + 2.1, z * 0.12 - 1.4))
            h = 0.48 + macro_dune + med_dune + 0.14 * fbm(x * 0.22, z * 0.22)
        else:
            coast_sdf = eval_coast_sdf(x, z, nearby)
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

        if nearby:
            bwx = x + 0.48 * fbm(x * 0.55 + 3.1, z * 0.55 - 1.7)
            bwz = z + 0.48 * fbm(x * 0.55 - 2.3, z * 0.55 + 4.1)

            for tile in nearby:
                cx, cz = tile["cx"], tile["cz"]
                dx = x - cx
                dz = z - cz
                if abs(dx) > 7.8 or abs(dz) > 7.8:
                    continue

                biome = tile["biome"]
                q, r = tile["q"], tile["r"]
                h_off = tile["heightOffset"]
                dist = math.hypot(dx, dz)
                hd = hex_norm_dist(dx, dz)

                wd = math.hypot(bwx - cx, bwz - cz)
                bw = math.exp(-(wd * wd) / (2.0 * (2.25 * 2.25)))

                if biome == "alpineMountain":
                    # Smooth continuous alpine ridge highland underneath adjacent mountain hexes!
                    # Broad radius (5.45m) ensures neighboring mountain hexes merge into a single elevated spine.
                    m_env = 1.0 - smoothstep(0.0, 1.15, dist / 5.45)
                    if m_env > 0.001:
                        seed_ang = (q * 1.37 + r * 2.19) % 6.283
                        ang = math.atan2(dz, dx)
                        n_ridges = 4.0 if (q + r) % 2 == 0 else 5.0
                        arete_main = math.pow(abs(math.cos(ang * (n_ridges * 0.5) + seed_ang)), 0.45)
                        couloir = (1.0 - arete_main) * smoothstep(0.12, 0.88, m_env)

                        ridge_fac = 0.68 + 0.32 * arete_main
                        crag = 0.55 * math.pow(ridged_noise(x * 1.05 + q, z * 1.05 - r), 1.30)
                        highland_scale = 2.10 + (h_off - 1.40) * 1.85
                        # Smooth-crowned highland pedestal so sculpted alpine_massif_ridge_*.glb massifs fuse seamlessly!
                        highland = math.pow(m_env, 0.82) * highland_scale * ridge_fac + crag * m_env
                        h += highland
                        couloir_accum = max(couloir_accum, couloir)
                        ridge_accum = max(ridge_accum, arete_main * m_env)

                elif biome == "snowGlacier":
                    # Gentle snowy tundra / fjord foothill shelf (or crusty cratered rocky polar highland on Mars!)
                    m_env = 1.0 - smoothstep(0.0, 1.12, dist / 4.25)
                    if m_env > 0.001:
                        if is_mars:
                            ridge_p = ridged_noise(x * 0.72 + q * 0.9, z * 0.72 - r * 0.7)
                            crater_dip = smoothstep(0.68, 0.92, fbm(x * 0.45 - 1.3, z * 0.45 + 2.1)) * 0.48
                            glac_scale = 0.85 + max(0.0, h_off - 0.45) * 1.20
                            h += (math.pow(m_env, 0.90) * glac_scale * (0.62 + 0.52 * ridge_p) - crater_dip) * m_env
                            mesa_warmth = max(mesa_warmth, 0.45 * m_env)
                        else:
                            drift = 0.34 * fbm(x * 0.65 + q * 0.7, z * 0.65 - r * 0.5)
                            glac_scale = 0.72 + max(0.0, h_off - 0.45) * 1.35
                            h += math.pow(m_env, 0.95) * glac_scale + drift * m_env
                        couloir_accum = max(couloir_accum, 0.35 * m_env)

                elif biome == "glacialLake":
                    basin_r = 2.15 + 0.22 * math.sin(math.atan2(dz, dx) * 3.0 + 0.7)
                    basin_t = 1.0 - smoothstep(basin_r * 0.42, basin_r * 1.12, dist)
                    rim_t = math.exp(-((dist - basin_r * 1.14) ** 2) / 0.75)
                    h = h * (1.0 - basin_t) + (-0.72 + 0.05 * fbm(x * 1.8, z * 1.8)) * basin_t
                    h += 0.42 * rim_t

                elif biome == "goldHill":
                    gh_env = 1.0 - smoothstep(0.0, 0.96, hd)
                    if gh_env > 0.001:
                        if is_mars:
                            # Ultra-gentle sweeping Martian regolith rise (no isolated per-hex domes!)
                            h += math.pow(gh_env, 1.4) * 0.18
                            mesa_warmth = max(mesa_warmth, gh_env * 0.35)
                        else:
                            raw_hill = math.pow(gh_env, 1.12) * 1.65
                            terrace = raw_hill + 0.11 * math.sin(raw_hill * 7.2)
                            h += terrace + 0.20 * ridged_noise(x * 1.25, z * 1.25) * gh_env
                            mesa_warmth = max(mesa_warmth, gh_env * 0.55)

                elif biome == "copperCrag":
                    if is_mars:
                        # Authentic wide terrain-carved sunken impact crater: gentle outer ejecta lip + wide flat sunken bowl floor!
                        cr_r = 3.25 + 0.25 * math.sin(math.atan2(dz, dx) * 3.0 + q * 1.1)
                        outer_lip = math.exp(-((dist - cr_r * 0.86) ** 2) / 0.85) * 0.62
                        inner_bowl = (1.0 - smoothstep(cr_r * 0.56, cr_r * 0.82, dist)) * 1.25
                        flat_floor = (1.0 - smoothstep(0.0, cr_r * 0.52, dist))
                        inner_wall = smoothstep(cr_r * 0.48, cr_r * 0.66, dist) * (1.0 - smoothstep(cr_r * 0.78, cr_r * 0.96, dist))
                        h += outer_lip - inner_bowl + 0.06 * fbm(x * 1.6, z * 1.6) * flat_floor + 0.14 * ridged_noise(x * 1.8, z * 1.8) * inner_wall
                        mesa_warmth = max(mesa_warmth, clamp(inner_wall * 1.15 + outer_lip * 0.8, 0.0, 1.0))
                        w_rock += inner_wall * 2.2
                        w_pebble += flat_floor * 1.35
                    else:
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
                    # Crisp Humankind-style flat-top stepped plateau base for mesa_cliff_terrace_*.glb!
                    rm_env = 1.0 - smoothstep(0.18, 0.98, hd)
                    if rm_env > 0.001:
                        step1 = 1.25 * smoothstep(0.0, 0.34, rm_env)
                        step2 = 0.95 * smoothstep(0.42, 0.68, rm_env)
                        h += step1 + step2 + 0.14 * fbm(x * 1.3, z * 1.3) * rm_env
                        mesa_warmth = max(mesa_warmth, smoothstep(0.04, 0.48, rm_env))

                elif biome == "wineHills":
                    wh_env = 1.0 - smoothstep(0.0, 0.98, hd)
                    if wh_env > 0.001:
                        slope_s = clamp((-dz + 2.0) / 4.0, 0.0, 1.0)
                        base_slope = (0.55 + 1.05 * slope_s) * wh_env
                        curved_r = math.hypot(dx - 0.6, dz + 2.2)
                        terraces = 0.14 * math.sin(curved_r * 4.4) * wh_env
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
                    if not is_mars:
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

                elif biome in ("coralLagoon", "coralReefAtoll"):
                    lag_r = 2.25
                    lag_t = 1.0 - smoothstep(0.35, lag_r * 1.16, math.hypot(dx, dz - 0.35))
                    h = h * (1.0 - lag_t) + (-0.48 + 0.06 * fbm(x * 1.7, z * 1.7)) * lag_t

                elif biome == "mangroveDelta":
                    md_r = 2.25 + 0.24 * math.sin(math.atan2(dz, dx) * 3.0 + q)
                    md_t = 1.0 - smoothstep(md_r * 0.40, md_r * 1.14, dist)
                    h = h * (1.0 - md_t) + (-0.18 + 0.05 * fbm(x * 2.1, z * 2.1)) * md_t

                elif biome == "volcanicCaldera":
                    vc_env = 1.0 - smoothstep(0.0, 1.05, dist / (6.4 if is_mars else 4.25))
                    if vc_env > 0.001:
                        if is_mars:
                            # Broad smooth Tharsis volcanic apron so craggy Olympus Mons GLB grounds seamlessly!
                            h += math.pow(vc_env, 1.15) * 1.05
                            mesa_warmth = max(mesa_warmth, vc_env * 0.75)
                        else:
                            rim = math.exp(-((dist - 1.75) ** 2) / 1.15) * 2.10
                            bowl = (1.0 - smoothstep(0.4, 1.45, dist)) * 0.95
                            h += math.pow(vc_env, 0.90) * 1.45 + rim - bowl * 0.65

                elif biome in ("basaltCliffs", "chalkCliffs"):
                    cl_env = 1.0 - smoothstep(0.0, 0.98, hd)
                    if cl_env > 0.001:
                        if is_mars:
                            # Low smooth basalt lava plain (no per-hex bumps!)
                            h += 0.16 * smoothstep(0.0, 0.65, cl_env)
                        else:
                            cliff_h = 1.35 * smoothstep(0.0, 0.45, cl_env) + 0.18 * ridged_noise(x * 1.4, z * 1.4) * cl_env
                            h += cliff_h

                elif biome == "geyserBasin":
                    gb_env = 1.0 - smoothstep(0.0, 0.96, hd)
                    if gb_env > 0.001:
                        if is_mars:
                            # Dramatic Humankind-style stepped-terrace Valles Marineris rift canyon!
                            # Raise surrounding rim shoulder slightly, then plunge down 2 crisp stratified canyon steps!
                            rim_lift = (1.0 - smoothstep(2.4, 4.6, dist)) * smoothstep(1.3, 2.5, dist) * 1.35
                            step_outer = 1.0 - smoothstep(1.55, 2.45, dist)
                            step_inner = 1.0 - smoothstep(0.75, 1.40, dist)
                            canyon_drop = step_outer * 1.15 + step_inner * 1.10
                            h += rim_lift - canyon_drop + 0.12 * ridged_noise(x * 1.6, z * 1.6) * step_outer
                            mesa_warmth = max(mesa_warmth, clamp(step_outer * 1.15 + rim_lift * 0.6, 0.0, 1.0))
                            canyon_wall = clamp((step_outer - step_inner * 0.85) + (1.0 - step_outer) * rim_lift * 0.7, 0.0, 1.0)
                            w_rock += canyon_wall * 2.4
                            w_pebble += step_inner * 1.35
                        else:
                            h += 0.36 * gb_env + 0.14 * fbm(x * 1.2, z * 1.2) * gb_env

                elif biome == "saltFlats":
                    sf_env = 1.0 - smoothstep(0.0, 0.96, hd)
                    if sf_env > 0.001:
                        h = h * (1.0 - sf_env * 0.72) + 0.24 * (sf_env * 0.72)

                elif biome == "coastalCove":
                    cove_env = 1.0 - smoothstep(0.0, 0.96, hd)
                    if cove_env > 0.001:
                        beach_h = 0.24 + 0.10 * fbm(x * 1.1, z * 1.1)
                        h = h * (1.0 - cove_env * 0.65) + min(h, beach_h) * (cove_env * 0.65)

                elif biome in ("oakForest", "birchForest", "pineTaiga", "mixedForest", "tropicalJungle", "orchidRainforest", "fernJungle", "cherryBlossomGrove", "crimsonMapleGrove", "bambooGrove", "orchardHillside"):
                    f_env = 1.0 - smoothstep(0.0, 0.98, hd)
                    if f_env > 0.001:
                        # Subtle terraced woodland hills + rich dappled forest-floor shadow AO!
                        hill_lift = (0.34 + 0.28 * fbm(x * 0.78 + q, z * 0.78 + r)) * f_env
                        if biome == "orchardHillside":
                            hill_lift += 0.42 * f_env
                        h += hill_lift
                        canopy_ao = max(canopy_ao, f_env * (0.58 if biome in ("cherryBlossomGrove", "crimsonMapleGrove", "orchardHillside") else 0.85))

                elif biome in ("wildflowerMeadow", "lavenderMeadow", "goldenWheat", "cottonPlains", "sunflowerMeadow", "acaciaSavanna"):
                    m_env = 1.0 - smoothstep(0.0, 0.98, hd)
                    if m_env > 0.001:
                        # Gentle rolling valley terraces so plains have geological contour!
                        h += (0.22 + 0.16 * fbm(x * 0.68, z * 0.68)) * m_env

                # Splat Material Accumulation (all 36 biomes!)
                if biome in ("alpineMountain", "volcanicCaldera", "basaltCliffs"):
                    w_rock += bw * 1.30
                elif biome == "chalkCliffs":
                    w_snow += bw * 0.85
                    w_grass += bw * 0.45
                elif biome == "saltFlats":
                    if is_mars:
                        # Smooth warm ochre Martian dust flats (NEVER white snow!)
                        w_sand += bw * 1.28
                        w_pebble += bw * 0.22
                    else:
                        w_snow += bw * 0.95
                        w_sand += bw * 0.45
                elif biome == "geyserBasin":
                    w_pebble += bw * 0.85
                    w_sand += bw * 0.45
                elif biome == "snowGlacier":
                    if is_mars:
                        # Organic crusty Martian polar frost broken up by exposed dark rocky ridges & dust!
                        frost_break = 0.5 + 0.5 * fbm(x * 0.34 + 1.8, z * 0.34 - 2.3)
                        ridge_cut = ridged_noise(x * 0.65 - 0.9, z * 0.65 + 1.4)
                        frost_mask = smoothstep(0.32, 0.74, frost_break - ridge_cut * 0.36)
                        w_snow += bw * (0.28 + 0.92 * frost_mask)
                        w_rock += bw * (0.58 + 0.65 * ridge_cut)
                        w_sand += bw * (0.32 * (1.0 - frost_mask))
                    else:
                        w_snow += bw * 1.15
                        w_rock += bw * 0.32
                elif biome == "glacialLake":
                    w_pebble += bw * 0.80
                    w_snow += bw * 0.45
                elif biome in ("pineTaiga", "oakForest", "birchForest", "mixedForest", "tropicalJungle", "orchidRainforest", "fernJungle", "bambooGrove"):
                    w_forest += bw * 1.28
                elif biome in ("cherryBlossomGrove", "crimsonMapleGrove", "orchardHillside"):
                    w_grass += bw * 0.90
                    w_forest += bw * 0.50
                elif biome in ("wildflowerMeadow", "lavenderMeadow", "sunflowerMeadow", "cottonPlains"):
                    w_grass += bw * 1.22
                elif biome == "acaciaSavanna":
                    w_wheat += bw * 0.95
                    w_sand += bw * 0.38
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
                elif biome in ("mistySwamp", "mangroveDelta"):
                    w_swamp += bw * 1.35
                elif biome == "crystalPond":
                    w_pebble += bw * 0.85
                    w_grass += bw * 0.50
                elif biome in ("coastalCove", "coralLagoon", "coralReefAtoll"):
                    w_sand += bw * 1.28
                    w_pebble += bw * 0.25

        # Carve Continuous Multi-Branch Sunken River Valleys (Main + 2 Tributaries)
        # Rivers carve deeply into sculpted valleys with distinct mossy/sandy banks & bank-wall shadow!
        river_carve = 0.0
        river_bank = 0.0

        r_dist, r_t = eval_spline_fast(main_seg_pack, x, z)
        if r_dist < (6.8 if is_mars else 4.8):
            if is_mars:
                # Continuous deep stepped-terrace Valles Marineris main rift gorge along the Martian highland!
                r_active = smoothstep(0.0, 0.08, r_t) * (1.0 - smoothstep(0.92, 1.0, r_t))
                meander_w = 1.55 + 0.45 * math.sin(r_t * 14.0) + 0.25 * fbm(x * 0.55, z * 0.55)
                plateau_shoulder = (1.0 - smoothstep(meander_w * 1.5, meander_w * 3.6, r_dist)) * smoothstep(meander_w * 0.85, meander_w * 1.65, r_dist) * r_active
                bench_outer = (1.0 - smoothstep(meander_w * 0.95, meander_w * 1.55, r_dist)) * r_active
                bench_inner = (1.0 - smoothstep(meander_w * 0.42, meander_w * 0.88, r_dist)) * r_active
                h += plateau_shoulder * 1.45 - bench_outer * 1.30 - bench_inner * 1.15
                c_wall = clamp((bench_outer - bench_inner * 0.85) + plateau_shoulder * 0.65, 0.0, 1.0)
                w_rock += c_wall * 3.2
                w_pebble += bench_inner * 1.8
                mesa_warmth = max(mesa_warmth, clamp(bench_outer + plateau_shoulder * 0.85, 0.0, 1.0))
                canopy_ao = max(canopy_ao, bench_inner * 0.42)
            else:
                r_half_w = 0.68 + 0.65 * smoothstep(0.06, 0.92, r_t)
                r_active = smoothstep(0.02, 0.10, r_t)
                # Broad sunken valley trough surrounding the river channel
                val_t = (1.0 - smoothstep(r_half_w * 0.95, r_half_w * 3.10, r_dist)) * r_active
                if val_t > 0.001 and h > 0.35:
                    h = h * (1.0 - val_t * 0.58) + (0.32 + 0.08 * fbm(x * 1.4, z * 1.4)) * (val_t * 0.58)
                mc = (1.0 - smoothstep(r_half_w * 0.30, r_half_w * 1.42, r_dist)) * r_active
                mb = (1.0 - smoothstep(r_half_w * 0.78, r_half_w * 2.25, r_dist)) * r_active
                if mc > 0.001:
                    bed_y = -0.56 - 0.18 * smoothstep(0.20, 0.90, r_t) + 0.03 * fbm(x * 3.0, z * 3.0)
                    h = h * (1.0 - mc) + min(h, bed_y) * mc
                river_carve = max(river_carve, mc)
                river_bank = max(river_bank, mb)
                canopy_ao = max(canopy_ao, (mb - mc * 0.5) * 0.45)

        # Extra 6th natural sunken impact crater on the broad SW Martian plain!
        if is_mars:
            ex_dx = x - (-24.5)
            ex_dz = z - 20.5
            ex_dist = math.hypot(ex_dx, ex_dz)
            if ex_dist < 6.5:
                ex_r = 3.85 + 0.28 * math.sin(math.atan2(ex_dz, ex_dx) * 3.0 + 1.2)
                ex_lip = math.exp(-((ex_dist - ex_r * 0.86) ** 2) / 0.95) * 0.65
                ex_bowl = (1.0 - smoothstep(ex_r * 0.56, ex_r * 0.82, ex_dist)) * 1.32
                ex_wall = smoothstep(ex_r * 0.48, ex_r * 0.66, ex_dist) * (1.0 - smoothstep(ex_r * 0.78, ex_r * 0.96, ex_dist))
                h += ex_lip - ex_bowl + 0.14 * ridged_noise(x * 1.8, z * 1.8) * ex_wall
                mesa_warmth = max(mesa_warmth, clamp(ex_wall * 1.15 + ex_lip * 0.8, 0.0, 1.0))
                w_rock += ex_wall * 2.2
                w_pebble += (1.0 - smoothstep(0.0, ex_r * 0.52, ex_dist)) * 1.35

        for seg_pack in trib_seg_packs:
            td, tt = eval_spline_fast(seg_pack, x, z)
            if td < 4.0:
                t_half_w = 0.50 + 0.48 * smoothstep(0.08, 0.92, tt)
                t_active = smoothstep(0.03, 0.12, tt)
                t_val = (1.0 - smoothstep(t_half_w * 0.95, t_half_w * 2.90, td)) * t_active
                if t_val > 0.001 and h > 0.35:
                    h = h * (1.0 - t_val * 0.52) + (0.30 + 0.07 * fbm(x * 1.5, z * 1.5)) * (t_val * 0.52)
                tc = (1.0 - smoothstep(t_half_w * 0.30, t_half_w * 1.42, td)) * t_active
                tb = (1.0 - smoothstep(t_half_w * 0.78, t_half_w * 2.15, td)) * t_active
                if tc > 0.001:
                    t_bed = -0.48 - 0.16 * smoothstep(0.20, 0.90, tt) + 0.025 * fbm(x * 3.1, z * 3.1)
                    h = h * (1.0 - tc) + min(h, t_bed) * tc
                river_carve = max(river_carve, tc)
                river_bank = max(river_bank, tb)
                canopy_ao = max(canopy_ao, (tb - tc * 0.5) * 0.40)

        if river_carve > 0.001:
            w_pebble += river_carve * 2.6
        if river_bank > 0.001:
            w_sand += river_bank * 0.75
            w_pebble += river_bank * 0.95
            w_forest += river_bank * 0.45

        # Elevation-Driven Alpine Rock & Cavity-Nested Snow Fingers
        snow_line = 2.65 - 0.85 * couloir_accum + 0.24 * fbm(x * 1.15, z * 1.15)
        alpine_snow = smoothstep(snow_line, snow_line + 0.85, h) * (1.0 - mesa_warmth * 0.85)
        ridge_rock = smoothstep(1.40, 2.35, h) * (0.48 + 0.65 * ridge_accum) * (1.0 - smoothstep(3.85, 5.10, h))
        w_snow = max(w_snow, alpine_snow * 2.5)
        w_rock = max(w_rock, ridge_rock * 1.9)

        beach_band = (1.0 - smoothstep(-0.38, 0.68, abs(coast_sdf))) * (1.0 - smoothstep(0.55, 1.50, h))
        w_sand += beach_band * 1.20
        if h < 0.06:
            w_pebble += smoothstep(0.06, -0.30, h) * 0.65

        # Seamless Mars outer-edge horizon taper: organically warp & blend terrain down to y=0.25 & pure ochre sand
        # so the 24x24 Mars terrain melts invisibly into the endless MarsDryHorizonSkirt (ZERO baking-tray edge!)
        if is_mars:
            edge_dx = min(x - MIN_X, MAX_X - x)
            edge_dz = min(z - MIN_Z, MAX_Z - z)
            edge_d = min(edge_dx, edge_dz) + 4.5 * fbm(x * 0.07 + 1.3, z * 0.07 - 2.1)
            edge_fade = smoothstep(7.0, 26.0, edge_d)
            h = 0.25 + (h - 0.25) * edge_fade
            sand_blend = 1.0 - smoothstep(5.0, 26.0, edge_d)
            w_sand = w_sand * (1.0 - sand_blend) + 2.5 * sand_blend
            w_rock *= (1.0 - sand_blend * 0.95)
            w_snow *= (1.0 - sand_blend * 0.95)
            w_pebble *= (1.0 - sand_blend * 0.95)

        w_sum = max(w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble, 1e-5)
        splat_a = (w_grass / w_sum, w_forest / w_sum, w_rock / w_sum, w_snow / w_sum)
        splat_b = (w_sand / w_sum, w_swamp / w_sum, w_wheat / w_sum, w_pebble / w_sum)
        return h, splat_a, splat_b, coast_sdf, river_carve, land_mask, couloir_accum, ridge_accum, mesa_warmth, canopy_ao

    # 1. Bake 512x512 Heightmap, Coast SDF, and Splat Maps in one unified pass!
    print(f"[WegC 24x24 {suffix}] Baking {TEX_N}x{TEX_N} heightmap, coast SDF & splats...")
    bpy.ops.wm.read_factory_settings(use_empty=True)

    hm_512 = [0.0] * (TEX_N * TEX_N)
    sdf_512 = [0.0] * (TEX_N * TEX_N)
    pix_a = [0.0] * (TEX_N * TEX_N * 4)
    pix_b = [0.0] * (TEX_N * TEX_N * 4)
    pix_sdf = [0.0] * (TEX_N * TEX_N * 4)

    for iz in range(TEX_N):
        v = iz / (TEX_N - 1.0)
        z = MIN_Z + v * (MAX_Z - MIN_Z)
        iy_img = TEX_N - 1 - iz
        for ix in range(TEX_N):
            u = ix / (TEX_N - 1.0)
            x = MIN_X + u * (MAX_X - MIN_X)
            h, sa, sb, csdf, r_carve, land_mask, _coul, _rid, _mw, _cao = eval_height_and_splats(x, z)

            idx = iz * TEX_N + ix
            hm_512[idx] = h
            sdf_512[idx] = csdf

            p = (iy_img * TEX_N + ix) * 4
            pix_a[p + 0] = sa[0]
            pix_a[p + 1] = sa[1]
            pix_a[p + 2] = sa[2]
            pix_a[p + 3] = sa[3]

            pix_b[p + 0] = sb[0]
            pix_b[p + 1] = sb[1]
            pix_b[p + 2] = sb[2]
            pix_b[p + 3] = sb[3]

            pix_sdf[p + 0] = clamp((csdf + 6.0) / 16.0, 0.0, 1.0)
            pix_sdf[p + 1] = clamp(max(0.0, -h) / 4.2, 0.0, 1.0)
            pix_sdf[p + 2] = clamp(r_carve, 0.0, 1.0)
            pix_sdf[p + 3] = clamp(land_mask, 0.0, 1.0)

    hm_bin = os.path.join(DATA_DIR, f"terrain_heightmap_24x24_{suffix}.bin")
    with open(hm_bin, "wb") as f:
        f.write(struct.pack(f"<{len(hm_512)}f", *hm_512))

    sdf_bin = os.path.join(DATA_DIR, f"coast_sdf_24x24_{suffix}.bin")
    with open(sdf_bin, "wb") as f:
        f.write(struct.pack(f"<{len(sdf_512)}f", *sdf_512))

    hm_json = os.path.join(DATA_DIR, f"terrain_heightmap_24x24_{suffix}.json")
    with open(hm_json, "w", encoding="utf-8") as f:
        json.dump(
            {
                "grid_n": TEX_N,
                "min_x": MIN_X,
                "max_x": MAX_X,
                "min_z": MIN_Z,
                "max_z": MAX_Z,
                "hex_radius": HEX_RADIUS,
                "offset_x": round(offset_x, 6),
                "offset_z": round(offset_z, 6),
                "river_spline": [[round(p[0], 4), round(p[1], 4)] for p in main_spline],
                "tributary_splines": [
                    [[round(p[0], 4), round(p[1], 4)] for p in sp]
                    for sp in trib_splines
                ],
            },
            f,
            indent=2,
        )

    for name, pix in (
        (f"splat_a_24x24_{suffix}", pix_a),
        (f"splat_b_24x24_{suffix}", pix_b),
        (f"coast_sdf_24x24_{suffix}", pix_sdf),
    ):
        img = bpy.data.images.new(name, width=TEX_N, height=TEX_N, alpha=True)
        img.pixels = pix
        img.filepath_raw = os.path.join(TEX_DIR, f"{name}.png")
        img.file_format = "PNG"
        img.save()

    # 2. Build 300x300 Sculpted Organic Terrain Mesh GLB
    print(f"[WegC 24x24 {suffix}] Sculpting {MESH_N}x{MESH_N} terrain GLB...")
    heights = [0.0] * (MESH_N * MESH_N)
    couloirs = [0.0] * (MESH_N * MESH_N)
    ridges = [0.0] * (MESH_N * MESH_N)
    mesa_masks = [0.0] * (MESH_N * MESH_N)
    canopy_aos = [0.0] * (MESH_N * MESH_N)

    dx = (MAX_X - MIN_X) / (MESH_N - 1)
    dz = (MAX_Z - MIN_Z) / (MESH_N - 1)

    for iz in range(MESH_N):
        z = MIN_Z + iz * dz
        for ix in range(MESH_N):
            x = MIN_X + ix * dx
            h, _sa, _sb, _csdf, _rc, _lm, couloir, ridge, mesa_w, c_ao = eval_height_and_splats(x, z)
            idx = iz * MESH_N + ix
            heights[idx] = h
            couloirs[idx] = couloir
            ridges[idx] = ridge
            mesa_masks[idx] = mesa_w
            canopy_aos[idx] = c_ao

    mesh = bpy.data.meshes.new(f"TerrainWegC24x24_{suffix}_Mesh")
    obj = bpy.data.objects.new(f"TerrainWegC24x24_{suffix}", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    verts = []
    for iz in range(MESH_N):
        z = MIN_Z + iz * dz
        for ix in range(MESH_N):
            x = MIN_X + ix * dx
            verts.append(bm.verts.new((x, -z, heights[iz * MESH_N + ix])))
    bm.verts.ensure_lookup_table()

    for iz in range(MESH_N - 1):
        for ix in range(MESH_N - 1):
            v00 = verts[iz * MESH_N + ix]
            v10 = verts[iz * MESH_N + (ix + 1)]
            v11 = verts[(iz + 1) * MESH_N + (ix + 1)]
            v01 = verts[(iz + 1) * MESH_N + ix]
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

            ix = int(clamp(round(u * (MESH_N - 1)), 1, MESH_N - 2))
            iz = int(clamp(round(vv * (MESH_N - 1)), 1, MESH_N - 2))
            idx = iz * MESH_N + ix
            h_c = heights[idx]
            h_avg = 0.25 * (
                heights[idx - 1]
                + heights[idx + 1]
                + heights[idx - MESH_N]
                + heights[idx + MESH_N]
            )
            curv = h_c - h_avg
            ao = clamp(0.88 + curv * 2.4 - canopy_aos[idx] * 0.36, 0.24, 1.0)
            loop[col_layer] = (
                clamp(ridges[idx], 0.0, 1.0),
                clamp(couloirs[idx], 0.0, 1.0),
                clamp(mesa_masks[idx], 0.0, 1.0),
                ao,
            )

    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new(f"TerrainWegC24x24_{suffix}_Mat")
    mesh.materials.append(mat)

    glb_path = os.path.join(GLB_DIR, f"terrain_wegC_24x24_{suffix}.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_vertex_color="ACTIVE",
    )
    elapsed = time.time() - t0
    print(f"[WegC 24x24 {suffix}] Done in {elapsed:.1f}s -> {glb_path} ({len(mesh.vertices)} verts)")


if __name__ == "__main__":
    only_arg = ""
    for arg in sys.argv:
        if arg.startswith("--only="):
            only_arg = arg.split("=", 1)[1].strip().lower()

    if not only_arg or only_arg == "earth":
        build_planet_package("showcase_24x24_wegC.json", "earth")
    if not only_arg or only_arg == "kepler":
        build_planet_package("exoplanet_24x24_wegC.json", "kepler")
    if not only_arg or only_arg == "mars":
        build_planet_package("mars_24x24_wegC.json", "mars")
    print("[WegC 24x24] Requested 24x24 planetary terrain assets generated successfully.")
