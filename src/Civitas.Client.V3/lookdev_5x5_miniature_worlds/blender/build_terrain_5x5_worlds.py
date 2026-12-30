# Civitas 3 — Ansatz D: 5x5 Living Miniature-World Hex Tiles Terrain Generator
# Blender 5.3.1 headless script
# Exports:
#   - assets/glb/terrain_5x5_worlds.glb (220x220 sculpted continuous mini-continent)
#   - assets/glb/terrain_heightmap.bin (float32 220x220 exact heights for Godot grounding)
#   - assets/glb/terrain_heightmap.json (metadata + 25 hex centers/biomes)
#   - assets/textures/splat_a.png (512x512 RGBA: R=Grass, G=Forest/Jungle, B=GraniteRock, A=Snow/Ice)
#   - assets/textures/splat_b.png (512x512 RGBA: R=DesertSand, G=SwampMud, B=WheatLoam, A=PebbleShore)

import bpy
import bmesh
import math
import json
import struct
import os
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
TEX_DIR = os.path.join(PROJECT_DIR, "assets", "textures")
os.makedirs(GLB_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)

HEX_RADIUS = 3.20
SQRT3 = math.sqrt(3.0)
HEX_DX = SQRT3 * HEX_RADIUS       # ~5.54256 m
HEX_DZ = 1.5 * HEX_RADIUS         #  4.80000 m
OFFSET_X = 2.25 * HEX_DX          # ~12.47077 m
OFFSET_Z = 2.0 * HEX_DZ           #  9.60000 m

GRID_N = 164
MIN_X, MAX_X = -23.5, 23.5
MIN_Z, MAX_Z = -20.5, 20.5

# 25 Distinct Miniature-World Hexes (q=0..4, r=0..4; r=0 North/-Z, r=4 South/+Z)
HEX_LAYOUT = [
    # Row r = 0 (Northern Highland Arc)
    (0, 0, "snow_glacier",    "Schnee-Gletscher",      "Snow Glacier"),
    (1, 0, "mountain_peak",   "Alpengipfel West",      "Alpine Mountain Peak"),
    (2, 0, "mountain_hero",   "Majestätischer Gipfel", "Towering Alpine Mountain"),
    (3, 0, "mountain_peak",   "Alpengipfel Ost",       "Alpine Mountain Peak"),
    (4, 0, "pine_taiga",      "Tannen-Taiga Nord",     "Pine Taiga Forest"),
    # Row r = 1 (Foothills & Woods)
    (0, 1, "pine_taiga",      "Tannen-Taiga West",     "Pine Taiga Forest"),
    (1, 1, "gold_hill",       "Goldader-Hügel",        "Gold Ore Hill"),
    (2, 1, "oak_forest",      "Smaragd-Eichenwald",    "Emerald Oak Forest"),
    (3, 1, "birch_forest",    "Herbst-Birkenwald",     "Autumn Birch Forest"),
    (4, 1, "rocky_mesa",      "Fels-Canyon",           "Rocky Canyon Mesa"),
    # Row r = 2 (Lush Heartland)
    (0, 2, "birch_forest",    "Goldener Birkenhain",   "Autumn Birch Forest"),
    (1, 2, "flower_meadow",   "Blumenwiese",           "Wildflower Meadow"),
    (2, 2, "pond_lake",       "Kristall-Teich",        "Crystal Pond / Lake"),
    (3, 2, "wheat_field",     "Goldenes Weizenfeld",   "Golden Wheat Field"),
    (4, 2, "oak_forest",      "Tiefer Eichenwald",     "Emerald Oak Forest"),
    # Row r = 3 (Warm South & Wetlands)
    (0, 3, "wine_hills",      "Sonniger Weinberg",     "Sunny Vineyard Slope"),
    (1, 3, "wheat_field",     "Sonnen-Weizenfeld",     "Golden Wheat Field"),
    (2, 3, "swamp_marsh",     "Nebel-Sumpf",           "Misty Swamp / Marsh"),
    (3, 3, "tropical_jungle", "Tropen-Dschungel",      "Tropical Jungle"),
    (4, 3, "pond_lake",       "Smaragd-See",           "Crystal Pond / Lake"),
    # Row r = 4 (Sunlit Coast, Tropics & Desert)
    (0, 4, "coastal_cove",    "Goldene Sandbucht",     "Golden Sand Beach Cove"),
    (1, 4, "flower_meadow",   "Küsten-Blumenwiese",    "Wildflower Meadow"),
    (2, 4, "tropical_jungle", "Palmen-Dschungel",      "Tropical Jungle"),
    (3, 4, "desert_dunes",    "Goldene Sanddünen",     "Golden Desert Dunes"),
    (4, 4, "desert_oasis",    "Palmen-Oase",           "Palm Desert Oasis"),
]


def hex_center(q: int, r: int):
    wx = HEX_DX * (q + 0.5 * (r & 1)) - OFFSET_X
    wz = HEX_DZ * r - OFFSET_Z
    return wx, wz


HEX_DATA = []
for q, r, biome, name_de, name_en in HEX_LAYOUT:
    cx, cz = hex_center(q, r)
    HEX_DATA.append({
        "q": q, "r": r, "biome": biome,
        "name_de": name_de, "name_en": name_en,
        "cx": round(cx, 5), "cz": round(cz, 5),
    })


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    if e1 == e0:
        return 0.0
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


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
    """Exact pointy-top hex distance normalized so 1.0 is the flat edge."""
    ax = abs(dx)
    az = abs(dz)
    apothem = radius * 0.86602540378
    return max(ax, ax * 0.5 + az * 0.86602540378) / apothem


def eval_continent_mask(x, z):
    """Smooth organic island mask enclosing all 25 hexes."""
    min_hd = 999.0
    for h in HEX_DATA:
        hd = hex_norm_dist(x - h["cx"], z - h["cz"])
        if hd < min_hd:
            min_hd = hd
    # Organic coastline perturbation
    coast_warp = 0.08 * fbm(x * 0.55, z * 0.55)
    d = min_hd + coast_warp
    # Inside hexes (d <= 0.96) -> 1.0; smoothly drops into deep ocean by d = 1.38 (well inside mesh bounds!)
    return 1.0 - smoothstep(0.94, 1.38, d)


def eval_height_and_splats(x, z):
    island = eval_continent_mask(x, z)
    # Deep ocean floor well below sea level so ZERO square mesh edge is ever visible!
    base_h = -4.20 + 0.18 * fbm(x * 0.35, z * 0.35)
    land_h = 0.46 + 0.12 * fbm(x * 0.65, z * 0.65)
    h = base_h + (land_h - base_h) * island

    # Biome weights for splat_a (Grass, Forest, Rock, Snow) and splat_b (Sand, Swamp, Wheat, Pebble)
    w_grass = 0.0
    w_forest = 0.0
    w_rock = 0.0
    w_snow = 0.0
    w_sand = 0.0
    w_swamp = 0.0
    w_wheat = 0.0
    w_pebble = 0.0

    # Organic domain warp for soft natural transitions between neighboring hex biomes
    wx = x + 0.32 * fbm(x * 0.7 + 3.1, z * 0.7 - 1.7)
    wz = z + 0.32 * fbm(x * 0.7 - 2.3, z * 0.7 + 4.1)

    total_bw = 0.0
    for item in HEX_DATA:
        cx, cz = item["cx"], item["cz"]
        biome = item["biome"]
        q, r = item["q"], item["r"]

        dx = x - cx
        dz = z - cz
        dist = math.hypot(dx, dz)
        hd = hex_norm_dist(dx, dz)

        # Smooth radial weight for biome ground coloring (overlaps softly across hex borders)
        wd = math.hypot(wx - cx, wz - cz)
        bw = math.exp(-(wd * wd) / (2.0 * (2.05 * 2.05)))
        total_bw += bw

        # --- Sculpt each miniature world strictly inside its hex ---
        if biome == "mountain_hero":
            # Dramatic chiseled, craggy multi-faceted 1-hex alpine peak (+4.75 m) with twin-ridge silhouette
            m_env = (1.0 - smoothstep(0.0, 0.96, hd))
            if m_env > 0.001:
                ang = math.atan2(dz, dx)
                # Sharp star-shaped alpine arêtes (5 chiseled ridges + glacial cirque valleys between)
                arete_main = math.pow(abs(math.cos(ang * 2.5 + 0.42)), 0.65)
                arete_sub = math.pow(abs(math.sin(ang * 4.5 - 0.7)), 0.75)
                ridge_fac = 0.62 + 0.38 * arete_main + 0.16 * arete_sub
                # Craggy rock strata steps + sharp ridged erosion
                crag = 0.68 * math.pow(ridged_noise(x * 1.15, z * 1.15), 1.35)
                peak = math.pow(m_env, 1.25) * 3.85 * ridge_fac + crag * m_env
                # Dramatic asymmetric secondary peak on SW shoulder
                d_sh = math.hypot(dx + 1.05, dz - 0.70)
                sh_env = math.exp(-(d_sh * d_sh) / 1.15) * m_env
                shoulder = 2.45 * sh_env + 0.35 * ridged_noise(x * 1.5, z * 1.5) * sh_env
                h += max(peak, shoulder)

        elif biome == "mountain_peak":
            # Crisp craggy sculpted 1-hex alpine peak (+3.65 to +4.05 m) with sharp faceted arêtes
            m_env = (1.0 - smoothstep(0.0, 0.94, hd))
            if m_env > 0.001:
                ang = math.atan2(dz, dx)
                seed_off = 0.85 if q == 1 else 2.15
                peak_h = 3.25 if q == 1 else 3.45
                arete_main = math.pow(abs(math.cos(ang * 2.0 + seed_off)), 0.65)
                arete_sub = math.pow(abs(math.cos(ang * 3.5 - seed_off)), 0.75)
                ridge_fac = 0.60 + 0.38 * arete_main + 0.15 * arete_sub
                crag = 0.58 * math.pow(ridged_noise(x * 1.2 + seed_off, z * 1.2), 1.35)
                peak = math.pow(m_env, 1.28) * peak_h * ridge_fac + crag * m_env
                # Secondary rocky crag buttress
                d_sh = math.hypot(dx - (0.85 if q == 1 else -0.85), dz - 0.65)
                shoulder = 1.95 * math.exp(-(d_sh * d_sh) / 1.05) * m_env
                h += max(peak, shoulder)

        elif biome == "snow_glacier":
            # Crisp alpine snow plateau & faceted glacier ridge (+1.25 m)
            g_env = (1.0 - smoothstep(0.0, 0.95, hd))
            if g_env > 0.001:
                h += (0.85 + 0.45 * ridged_noise(x * 0.85, z * 0.85)) * math.pow(g_env, 1.2)

        elif biome == "gold_hill":
            # Rugged L2 terraced rocky hill (+1.55 m) with summit saddle for Gold Quartz
            gh_env = (1.0 - smoothstep(0.0, 0.92, hd))
            if gh_env > 0.001:
                raw_hill = math.pow(gh_env, 1.15) * 1.38
                # Subtle stepped rock terrace
                terrace = raw_hill + 0.09 * math.sin(raw_hill * 7.5)
                h += terrace + 0.16 * ridged_noise(x * 1.2, z * 1.2) * gh_env

        elif biome == "rocky_mesa":
            # Crisp flat-topped red/ochre canyon mesa (+1.65 m) with steep stepped walls
            rm_env = (1.0 - smoothstep(0.28, 0.88, hd))
            if rm_env > 0.001:
                mesa_h = 1.45 * smoothstep(0.0, 0.62, rm_env)
                strata = 0.10 * math.sin(mesa_h * 9.0) * (1.0 - smoothstep(0.55, 0.85, rm_env))
                h += mesa_h + strata + 0.12 * fbm(x * 1.4, z * 1.4) * rm_env

        elif biome == "wine_hills":
            # Gentle sunlit south-facing terraced hillside (+0.55..+1.15 m)
            wh_env = (1.0 - smoothstep(0.0, 0.95, hd))
            if wh_env > 0.001:
                slope_north = clamp((-dz + 1.8) / 3.6, 0.0, 1.0)
                base_slope = (0.35 + 0.65 * slope_north) * wh_env
                # Subtle vineyard terrace ripples
                terraces = 0.055 * math.sin(dz * 3.8) * wh_env
                h += base_slope + terraces

        elif biome == "pond_lake":
            # Smooth organic crystal lake basin carved to -0.58 m with gentle rim
            basin_r = 2.05 + 0.22 * math.sin(math.atan2(dz, dx) * 3.0 + q * 1.4)
            basin_t = 1.0 - smoothstep(basin_r * 0.48, basin_r * 1.12, dist)
            rim_t = math.exp(-((dist - basin_r * 1.08) ** 2) / 0.55)
            h = h * (1.0 - basin_t) + (-0.58 + 0.06 * fbm(x * 1.8, z * 1.8)) * basin_t
            h += 0.16 * rim_t

        elif biome == "swamp_marsh":
            # Shallow dark-teal marsh basin (-0.26 m) with mossy hummocks poking above water!
            sw_r = 2.15 + 0.24 * math.cos(math.atan2(dz, dx) * 4.0 + 0.6)
            sw_t = 1.0 - smoothstep(sw_r * 0.45, sw_r * 1.12, dist)
            h = h * (1.0 - sw_t) + (-0.26 + 0.04 * fbm(x * 2.0, z * 2.0)) * sw_t
            # 4 mossy hummocks inside the marsh
            for hx, hz, hr in [(-0.9, -0.7, 0.65), (0.85, -0.55, 0.60), (-0.55, 0.95, 0.62), (0.95, 0.85, 0.58)]:
                dh = math.hypot(dx - hx, dz - hz)
                h += 0.42 * math.exp(-(dh * dh) / (hr * hr * 0.65))

        elif biome == "coastal_cove":
            # Crescent golden sandy beach sloping smoothly into turquoise sea!
            cove_dx = dx + 0.55
            cove_dz = dz - 0.55
            cove_d = math.hypot(cove_dx, cove_dz)
            cove_t = 1.0 - smoothstep(0.85, 2.55, cove_d)
            h = h * (1.0 - cove_t) + (-0.52 + 0.05 * fbm(x * 1.5, z * 1.5)) * cove_t

        elif biome == "desert_dunes":
            # Dramatic wind-swept S-curved golden sand dune ridges with crisp sunlit crests!
            dd_env = (1.0 - smoothstep(0.0, 0.95, hd))
            if dd_env > 0.001:
                dune_phase = dx * 1.55 + dz * 0.85 + 0.95 * math.sin(dz * 0.95)
                wave = 1.0 - abs(math.sin(dune_phase))
                sharp_dune = math.pow(wave, 1.65)
                h += (0.28 + 0.95 * sharp_dune) * dd_env

        elif biome == "desert_oasis":
            # Central turquoise oasis pool (-0.46 m) ringed by warm golden sand berms!
            pool_t = 1.0 - smoothstep(0.65, 1.48, dist)
            berm_t = math.exp(-((dist - 1.85) ** 2) / 0.75) * (1.0 - smoothstep(0.75, 1.05, hd))
            h = h * (1.0 - pool_t) + (-0.48 + 0.03 * fbm(x * 2.0, z * 2.0)) * pool_t
            h += 0.38 * berm_t

        elif biome in ("oak_forest", "birch_forest", "pine_taiga", "tropical_jungle"):
            # Gentle rolling woodland rise so forest hexes sit proudly
            f_env = (1.0 - smoothstep(0.0, 0.96, hd))
            h += (0.22 + 0.14 * fbm(x * 1.1 + q, z * 1.1 + r)) * f_env

        elif biome in ("flower_meadow", "wheat_field"):
            # Gentle sunlit rolling agricultural / meadow hillock
            m_env = (1.0 - smoothstep(0.0, 0.96, hd))
            h += (0.14 + 0.08 * fbm(x * 0.9, z * 0.9)) * m_env

        # --- Accumulate Biome Ground Splat Weights ---
        if biome == "snow_glacier":
            w_snow += bw * 1.25
        elif biome in ("mountain_peak", "mountain_hero"):
            w_rock += bw * 0.85
            w_snow += bw * 0.35
        elif biome == "gold_hill":
            w_rock += bw * 0.80
            w_grass += bw * 0.25
        elif biome == "rocky_mesa":
            w_rock += bw * 0.65
            w_sand += bw * 0.45
        elif biome in ("pine_taiga", "oak_forest", "birch_forest", "tropical_jungle"):
            w_forest += bw * 0.88
            w_grass += bw * 0.18
        elif biome == "flower_meadow":
            w_grass += bw * 1.15
        elif biome == "wine_hills":
            w_grass += bw * 0.72
            w_wheat += bw * 0.35
        elif biome == "wheat_field":
            w_wheat += bw * 1.15
        elif biome == "pond_lake":
            w_pebble += bw * 0.85
            w_grass += bw * 0.25
        elif biome == "swamp_marsh":
            w_swamp += bw * 1.20
        elif biome == "coastal_cove":
            w_sand += bw * 1.15
        elif biome in ("desert_dunes", "desert_oasis"):
            w_sand += bw * 1.25

    # Height-driven alpine snow caps & granite rock exposure on tall peaks!
    if h > 1.85:
        rock_boost = smoothstep(1.65, 2.35, h)
        w_rock += rock_boost * 1.20
    if h > 2.55:
        snow_cap = smoothstep(2.45, 3.25, h + 0.28 * fbm(x * 1.6, z * 1.6))
        w_snow += snow_cap * 2.20

    # Coastal sandy/pebble shore ring around the entire mini-continent!
    if island < 0.72:
        shore_t = 1.0 - smoothstep(0.08, 0.72, island)
        # Southern/eastern coast is warm sand, northern coast is alpine pebble
        if z < -3.0:
            w_pebble += shore_t * 1.4
        else:
            w_sand += shore_t * 1.3
            w_pebble += shore_t * 0.35

    # Submerged pond / oasis beds -> pebble or sand
    if h < 0.08 and island > 0.65:
        bed_t = 1.0 - smoothstep(-0.25, 0.14, h)
        if w_swamp > w_sand and w_swamp > w_pebble:
            w_swamp += bed_t * 1.2
        elif w_sand > w_pebble:
            w_sand += bed_t * 1.0
        else:
            w_pebble += bed_t * 1.5

    # Normalize all 8 splat weights
    w_sum = w_grass + w_forest + w_rock + w_snow + w_sand + w_swamp + w_wheat + w_pebble
    if w_sum < 1e-5:
        w_grass = 1.0
        w_sum = 1.0
    inv = 1.0 / w_sum
    splat_a = (w_grass * inv, w_forest * inv, w_rock * inv, w_snow * inv)
    splat_b = (w_sand * inv, w_swamp * inv, w_wheat * inv, w_pebble * inv)

    return h, splat_a, splat_b


def build_terrain():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Build 220x220 heightfield & terrain mesh
    print(f"[Terrain5x5] Generating {GRID_N}x{GRID_N} sculpted 5x5 miniature-worlds terrain...")
    heights = [[0.0] * GRID_N for _ in range(GRID_N)]
    dx_step = (MAX_X - MIN_X) / (GRID_N - 1)
    dz_step = (MAX_Z - MIN_Z) / (GRID_N - 1)

    bm = bmesh.new()
    verts = [[None] * GRID_N for _ in range(GRID_N)]
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    for iz in range(GRID_N):
        gz = MIN_Z + iz * dz_step
        for ix in range(GRID_N):
            gx = MIN_X + ix * dx_step
            gy, sa, sb = eval_height_and_splats(gx, gz)
            heights[iz][ix] = gy
            # Blender is Z-up; glTF exporter converts (X, Y, Z)_blender -> (X, Z, -Y)_godot
            # So Godot (gx, gy, gz) maps to Blender (gx, -gz, gy)!
            v = bm.verts.new((gx, -gz, gy))
            verts[iz][ix] = v

    bm.verts.ensure_lookup_table()
    for iz in range(GRID_N - 1):
        for ix in range(GRID_N - 1):
            v00 = verts[iz][ix]
            v10 = verts[iz][ix + 1]
            v11 = verts[iz + 1][ix + 1]
            v01 = verts[iz + 1][ix]
            # Winding so normals point +Z in Blender (+Y in Godot)
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True
            for loop in f.loops:
                co = loop.vert.co
                u = (co.x - MIN_X) / (MAX_X - MIN_X)
                v_coord = (-co.y - MIN_Z) / (MAX_Z - MIN_Z)
                loop[uv_layer].uv = (u, 1.0 - v_coord)
                # Subtle ambient occlusion in vertex color alpha
                ao = clamp(0.75 + 0.25 * smoothstep(-0.6, 1.0, co.z), 0.55, 1.0)
                loop[col_layer] = (1.0, 1.0, 1.0, ao)

    mesh = bpy.data.meshes.new("Terrain5x5WorldsMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Terrain5x5Worlds", mesh)
    bpy.context.collection.objects.link(obj)

    # Export terrain GLB
    glb_path = os.path.join(GLB_DIR, "terrain_5x5_worlds.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format='GLB',
        use_selection=False,
        export_apply=True,
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_attributes=True,
    )
    print(f"[Terrain5x5] Exported {glb_path}")

    # 2. Export exact float32 heightmap binary & metadata JSON for Godot grounding
    bin_path = os.path.join(GLB_DIR, "terrain_heightmap.bin")
    flat = []
    for iz in range(GRID_N):
        flat.extend(heights[iz])
    with open(bin_path, "wb") as f:
        f.write(struct.pack(f"<{len(flat)}f", *flat))

    meta_path = os.path.join(GLB_DIR, "terrain_heightmap.json")
    meta = {
        "grid_n": GRID_N,
        "min_x": MIN_X, "max_x": MAX_X,
        "min_z": MIN_Z, "max_z": MAX_Z,
        "hex_radius": HEX_RADIUS,
        "hex_dx": HEX_DX, "hex_dz": HEX_DZ,
        "offset_x": OFFSET_X, "offset_z": OFFSET_Z,
        "hexes": HEX_DATA,
    }
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2, ensure_ascii=False)
    print(f"[Terrain5x5] Exported {bin_path} & {meta_path}")

    # 3. Bake 512x512 RGBA8 Biome Splat Maps (splat_a.png & splat_b.png)
    SPLAT_RES = 512
    print(f"[Terrain5x5] Baking {SPLAT_RES}x{SPLAT_RES} biome splat maps...")
    img_a = bpy.data.images.new("splat_a", width=SPLAT_RES, height=SPLAT_RES, alpha=True)
    img_b = bpy.data.images.new("splat_b", width=SPLAT_RES, height=SPLAT_RES, alpha=True)
    px_a = [0.0] * (SPLAT_RES * SPLAT_RES * 4)
    px_b = [0.0] * (SPLAT_RES * SPLAT_RES * 4)

    for iy in range(SPLAT_RES):
        # Blender image y=0 is bottom (v=0 -> gz=MAX_Z); UV (u, 1.0 - v_z) means
        # texture v=0 in OpenGL/Godot is top of PNG (iy = SPLAT_RES - 1 in Blender!).
        # Let's map directly so UV = ((x - MIN_X)/(MAX_X - MIN_X), (z - MIN_Z)/(MAX_Z - MIN_Z))
        # In PNG saved by Blender, row 0 of PNG is iy = SPLAT_RES - 1 (top), which Godot samples at v = 0.0!
        v_z = 1.0 - (iy / (SPLAT_RES - 1))
        gz = MIN_Z + v_z * (MAX_Z - MIN_Z)
        row_off = iy * SPLAT_RES * 4
        for ix in range(SPLAT_RES):
            u_x = ix / (SPLAT_RES - 1)
            gx = MIN_X + u_x * (MAX_X - MIN_X)
            _, sa, sb = eval_height_and_splats(gx, gz)
            idx = row_off + ix * 4
            px_a[idx]     = sa[0]
            px_a[idx + 1] = sa[1]
            px_a[idx + 2] = sa[2]
            px_a[idx + 3] = sa[3]
            px_b[idx]     = sb[0]
            px_b[idx + 1] = sb[1]
            px_b[idx + 2] = sb[2]
            px_b[idx + 3] = sb[3]

    img_a.pixels = px_a
    img_b.pixels = px_b
    img_a.filepath_raw = os.path.join(TEX_DIR, "splat_a.png")
    img_b.filepath_raw = os.path.join(TEX_DIR, "splat_b.png")
    img_a.file_format = 'PNG'
    img_b.file_format = 'PNG'
    img_a.save()
    img_b.save()
    print("[Terrain5x5] Saved splat_a.png & splat_b.png successfully!")


if __name__ == "__main__":
    build_terrain()
