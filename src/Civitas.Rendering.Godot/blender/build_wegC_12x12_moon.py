# Civitas #125 — Official Weg C 12x12 Landable Earth Moon Terrain Builder
# Blender 5.3.1 headless script consuming C# WorldMapBlueprint JSON:
#   Input:  data/moon_12x12_wegC.json
#   Output:
#     - assets/glb/terrain_wegC_12x12_moon.glb (220x220 sculpted lunar maria + sunken craters + crater rays)
#     - data/terrain_heightmap_12x12_moon.bin  (float32 220x220 exact heights for Godot grounding)
#     - data/terrain_heightmap_12x12_moon.json (bounds & hex metadata)
#     - data/coast_sdf_12x12_moon.bin          (float32 512x512 dry-land SDF)
#     - assets/textures/coast_sdf_12x12_moon.png (512x512 RGBA)
#     - assets/textures/splat_a_12x12_moon.png   (512x512 RGBA: R=MareBasalt, G=DustBasin, B=HighlandRock, A=BrightEjectaRays)
#     - assets/textures/splat_b_12x12_moon.png   (512x512 RGBA: R=SilverRegolith, G=CraterFloor, B=RimDust, A=SecondaryBasin)

import bpy
import bmesh
import math
import json
import struct
import os
import time

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
DATA_DIR = os.path.join(PROJECT_DIR, "data")
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
TEX_DIR = os.path.join(PROJECT_DIR, "assets", "textures")
os.makedirs(DATA_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)

BLUEPRINT_PATH = os.path.join(DATA_DIR, "moon_12x12_wegC.json")
with open(BLUEPRINT_PATH, "r", encoding="utf-8-sig") as fp:
    BLUEPRINT = json.load(fp)

HEX_RADIUS = 3.20
SQRT3 = math.sqrt(3.0)
HEX_DX = SQRT3 * HEX_RADIUS
HEX_DZ = 1.5 * HEX_RADIUS

WIDTH = int(BLUEPRINT.get("width", 12))
HEIGHT = int(BLUEPRINT.get("height", 12))
OFFSET_X = ((WIDTH - 1) * 0.5 + 0.25) * HEX_DX
OFFSET_Z = ((HEIGHT - 1) * 0.5) * HEX_DZ

GRID_N = 220
TEX_N = 512
MIN_X, MAX_X = -42.0, 42.0
MIN_Z, MAX_Z = -38.0, 38.0


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    if e1 == e0:
        return 0.0
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def fbm(x, z):
    v = 0.0
    v += 0.50 * math.sin(x * 0.28 + 0.7) * math.cos(z * 0.25 - 0.5)
    v += 0.27 * math.sin(x * 0.68 - z * 0.54 + 1.8)
    v += 0.14 * math.cos(x * 1.42 + z * 1.33 - 0.9)
    v += 0.06 * math.sin(x * 2.91 - z * 2.59 + 2.3)
    v += 0.03 * math.cos(x * 5.83 + z * 5.21 - 1.1)
    return v


def hex_center(q: int, r: int):
    return HEX_DX * (q + 0.5 * (r & 1)) - OFFSET_X, HEX_DZ * r - OFFSET_Z


TILES = []
for t in BLUEPRINT["tiles"]:
    q = int(t["coord"]["q"])
    r = int(t["coord"]["r"])
    cx, cz = hex_center(q, r)
    TILES.append({
        "q": q,
        "r": r,
        "biome": t["biome"],
        "elevation": t["elevation"],
        "cx": round(cx, 5),
        "cz": round(cz, 5),
    })

# Sculpted Sunken Impact Craters (cx, cz, radius, depth, rim_height, has_central_peak, has_rays)
tycho_cx, tycho_cz = hex_center(6, 7)
copern_cx, copern_cz = hex_center(3, 4)
clavius_cx, clavius_cz = hex_center(9, 4)
kepler_cx, kepler_cz = hex_center(3, 9)
arist_cx, arist_cz = hex_center(8, 9)
plato_cx, plato_cz = hex_center(5, 2)

CRATERS = [
    (tycho_cx,   tycho_cz,   6.4, 1.45, 0.72, True,  True),   # Tycho (wide sunken bowl + central rebound peak + rays!)
    (copern_cx,  copern_cz,  5.2, 1.15, 0.56, True,  True),   # Copernicus
    (clavius_cx, clavius_cz, 4.4, 0.92, 0.44, False, False),  # Clavius
    (kepler_cx,  kepler_cz,  3.6, 0.78, 0.36, False, True),   # Kepler
    (arist_cx,   arist_cz,   2.7, 0.58, 0.28, False, False),  # Aristarchus
    (plato_cx,   plato_cz,   3.2, 0.65, 0.30, False, False),  # Plato
    # Small subtle micro-craters for natural lunar surface rhythm
    (tycho_cx - 11.5, tycho_cz - 8.2, 1.85, 0.38, 0.18, False, False),
    (tycho_cx + 12.2, tycho_cz + 5.8, 2.05, 0.42, 0.20, False, False),
    (copern_cx - 8.4, copern_cz + 11.0, 1.65, 0.34, 0.15, False, False),
]

# Montes Apenninus gentle lunar highland ridge in north-east
ridge_a_x, ridge_a_z = hex_center(7, 2)
ridge_b_x, ridge_b_z = hex_center(8, 2)
ridge_c_x, ridge_c_z = hex_center(9, 2)


def eval_lunar_point(x: float, z: float):
    # Smooth base lunar mare plain at y = 0.25 (matches seamless horizon skirt at y = 0.25!)
    edge_x = smoothstep(29.0, 40.5, abs(x))
    edge_z = smoothstep(25.5, 36.5, abs(z))
    edge_taper = 1.0 - max(edge_x, edge_z)

    # Organic rolling lunar highland swells & mare wrinkle ridges (dorsa) in mid/background
    macro = 0.28 * fbm(x * 0.08 + 1.2, z * 0.08 - 0.8) + 0.10 * fbm(x * 0.24 - 2.1, z * 0.24 + 1.5)
    bg_band = smoothstep(-2.0, -22.0, z)
    bg_swells = (0.85 + 0.55 * fbm(x * 0.075 - 1.4, z * 0.095 + 2.2)) * bg_band
    flank_swells = 0.48 * smoothstep(10.0, 26.0, abs(x)) * (0.55 + 0.45 * math.sin(z * 0.16 + x * 0.09))
    dorsa = 0.24 * math.sin(x * 0.19 + z * 0.11 + 1.1 * fbm(x * 0.07, z * 0.07))
    h = 0.25 + (macro + bg_swells + flank_swells + dorsa) * edge_taper

    # Gentle Montes Apenninus & Montes Alpes highland massifs across the mid/background
    for rx, rz, rad, peak_h in [
        (ridge_a_x, ridge_a_z, 5.6, 1.65),
        (ridge_b_x, ridge_b_z, 6.2, 2.05),
        (ridge_c_x, ridge_c_z, 5.0, 1.38),
        (-16.5, -18.5, 7.5, 1.45),
        (-6.0,  -22.0, 8.2, 1.60),
        (19.5,  -15.5, 7.0, 1.35),
        (-22.0,  -5.5, 6.4, 1.05),
    ]:
        d = math.hypot(x - rx, z - rz)
        if d < rad * 1.45:
            t = 1.0 - smoothstep(0.0, rad * 1.35, d)
            ridge_n = 0.72 + 0.28 * fbm(x * 0.52, z * 0.52)
            h += peak_h * (t * t) * ridge_n * edge_taper

    # Sunken impact craters: concave parabolic bowl + smooth beveled outer rim + optional central peak
    crater_floor_w = 0.0
    crater_rim_w = 0.0
    ray_ejecta_w = 0.0

    for cx, cz, cr, depth, rim_h, has_peak, has_rays in CRATERS:
        dx = x - cx
        dz = z - cz
        dist = math.hypot(dx, dz)
        ang = math.atan2(dz, dx)
        # Organic subtle rim irregularity
        r_eff = cr * (1.0 + 0.045 * math.sin(ang * 3.0 + cx) + 0.03 * math.cos(ang * 5.0 - cz))
        rn = dist / max(r_eff, 0.1)

        if rn < 1.85:
            if rn < 1.0:
                # Sunken flat-bottomed parabolic crater bowl
                bowl = (1.0 - (rn * rn)) ** 1.35
                h -= depth * bowl * edge_taper
                crater_floor_w = max(crater_floor_w, (1.0 - smoothstep(0.55, 0.96, rn)) * edge_taper)
                if has_peak and rn < 0.34:
                    pk = (1.0 - rn / 0.34) ** 1.8
                    h += depth * 0.38 * pk * edge_taper
            # Smooth raised beveled crater rim peaking at rn = 1.02
            rim_profile = math.exp(-((rn - 1.02) ** 2) / (0.14 if rn < 1.02 else 0.22))
            h += rim_h * rim_profile * edge_taper
            crater_rim_w = max(crater_rim_w, rim_profile * edge_taper)

        # Subtle radial crater-ray dust streaks radiating far across the maria!
        if has_rays and rn > 0.85 and rn < 4.4:
            ray_fade = smoothstep(0.85, 1.25, rn) * (1.0 - smoothstep(2.2, 4.4, rn))
            ray_pattern = (
                0.55 * (0.5 + 0.5 * math.sin(ang * 7.0 + cx * 0.4)) ** 3.0
                + 0.45 * (0.5 + 0.5 * math.cos(ang * 11.0 - cz * 0.5)) ** 4.0
            )
            ray_ejecta_w = max(ray_ejecta_w, ray_fade * ray_pattern * 0.95 * edge_taper)

    # Splat weights:
    # splat_a: R=MareBasalt(dark smooth), G=MidRegolith, B=HighlandRock, A=BrightEjectaRays
    # splat_b: R=SilverRegolith, G=CraterFloor, B=RimDust, A=Secondary
    mare_mask = smoothstep(-0.18, 0.35, -fbm(x * 0.065 + 2.4, z * 0.065 - 1.1))
    w_mare = 0.62 * mare_mask
    w_regolith = 0.55 * (1.0 - mare_mask * 0.5)
    w_rock = clamp(smoothstep(0.65, 1.55, h) * 1.4 + crater_rim_w * 0.75, 0.0, 1.5)
    w_rays = clamp(ray_ejecta_w * 1.35 + crater_rim_w * 0.28, 0.0, 1.4)
    w_floor = clamp(crater_floor_w * 1.25, 0.0, 1.3)

    # Vertex color channels: R=ridge/rim, G=cavity/bowl, B=0, A=AO
    ao = clamp(1.0 - crater_floor_w * 0.28 - smoothstep(0.9, 1.8, h) * 0.08, 0.52, 1.0)
    return h, w_mare, w_regolith, w_rock, w_rays, w_floor, crater_rim_w, ao


def build_moon_package():
    t0 = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Build 220x220 lunar terrain mesh + heightmap binary
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    verts = []
    hm_floats = []
    v_meta = []

    for iz in range(GRID_N):
        vz = MIN_Z + (MAX_Z - MIN_Z) * (iz / float(GRID_N - 1))
        row_v = []
        row_m = []
        for ix in range(GRID_N):
            vx = MIN_X + (MAX_X - MIN_X) * (ix / float(GRID_N - 1))
            h, w_mare, w_reg, w_rock, w_rays, w_floor, rim_w, ao = eval_lunar_point(vx, vz)
            hm_floats.append(h)
            # Blender Z-up -> glTF Y-up: Blender (x, -z, y) exports to glTF (x, y, z)
            v = bm.verts.new((vx, -vz, h))
            row_v.append(v)
            row_m.append((clamp(rim_w, 0.0, 1.0), clamp(w_floor, 0.0, 1.0), 0.0, ao))
        verts.append(row_v)
        v_meta.append(row_m)

    bm.verts.ensure_lookup_table()
    for iz in range(GRID_N - 1):
        for ix in range(GRID_N - 1):
            v00 = verts[iz][ix]
            v10 = verts[iz][ix + 1]
            v11 = verts[iz + 1][ix + 1]
            v01 = verts[iz + 1][ix]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True
            m00 = v_meta[iz][ix]
            m01 = v_meta[iz + 1][ix]
            m11 = v_meta[iz + 1][ix + 1]
            m10 = v_meta[iz][ix + 1]
            metas = (m00, m01, m11, m10)
            for loop, meta in zip(f.loops, metas):
                loop[vcol_layer] = meta

    mesh = bpy.data.meshes.new("MoonTerrain12x12")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("MoonTerrain12x12", mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    glb_path = os.path.join(GLB_DIR, "terrain_wegC_12x12_moon.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_normals=True,
        export_vertex_color="ACTIVE",
    )

    # 2. Write float32 heightmap binary + JSON metadata
    hm_bin_path = os.path.join(DATA_DIR, "terrain_heightmap_12x12_moon.bin")
    with open(hm_bin_path, "wb") as fp:
        fp.write(struct.pack("<%df" % len(hm_floats), *hm_floats))

    hm_json_path = os.path.join(DATA_DIR, "terrain_heightmap_12x12_moon.json")
    with open(hm_json_path, "w", encoding="utf-8") as fp:
        json.dump({
            "grid_n": GRID_N,
            "min_x": MIN_X,
            "max_x": MAX_X,
            "min_z": MIN_Z,
            "max_z": MAX_Z,
            "hex_radius": HEX_RADIUS,
            "offset_x": round(OFFSET_X, 6),
            "offset_z": round(OFFSET_Z, 6),
            "river_spline": [],
            "tributary_splines": [],
        }, fp, indent=2)

    # 3. Bake 512x512 splat_a, splat_b, coast_sdf PNG + coast_sdf bin
    splat_a_img = bpy.data.images.new("splat_a_moon", width=TEX_N, height=TEX_N, alpha=True)
    splat_b_img = bpy.data.images.new("splat_b_moon", width=TEX_N, height=TEX_N, alpha=True)
    coast_img = bpy.data.images.new("coast_sdf_moon", width=TEX_N, height=TEX_N, alpha=True)

    pa = [0.0] * (TEX_N * TEX_N * 4)
    pb = [0.0] * (TEX_N * TEX_N * 4)
    pc = [0.0] * (TEX_N * TEX_N * 4)
    sdf_floats = []

    for py in range(TEX_N):
        # Note: Godot Image UV (0,0) top-left corresponds to Blender PNG top row -> py = TEX_N - 1 - iz
        vz = MIN_Z + (MAX_Z - MIN_Z) * ((TEX_N - 1 - py) / float(TEX_N - 1))
        row_off = py * TEX_N * 4
        for px in range(TEX_N):
            vx = MIN_X + (MAX_X - MIN_X) * (px / float(TEX_N - 1))
            h, w_mare, w_reg, w_rock, w_rays, w_floor, rim_w, _ao = eval_lunar_point(vx, vz)
            s_sum = max(w_mare + w_reg + w_rock + w_rays + w_floor, 0.001)
            idx4 = row_off + px * 4
            pa[idx4 + 0] = clamp(w_mare / s_sum, 0.0, 1.0)
            pa[idx4 + 1] = clamp((w_reg * 0.5) / s_sum, 0.0, 1.0)
            pa[idx4 + 2] = clamp(w_rock / s_sum, 0.0, 1.0)
            pa[idx4 + 3] = clamp(w_rays / s_sum, 0.0, 1.0)

            pb[idx4 + 0] = clamp(w_reg / s_sum, 0.0, 1.0)
            pb[idx4 + 1] = clamp(w_floor / s_sum, 0.0, 1.0)
            pb[idx4 + 2] = clamp(rim_w / s_sum, 0.0, 1.0)
            pb[idx4 + 3] = 0.0

            # All dry lunar surface (no water): R=0.0 (deep inland), G=0, B=0, A=1.0 (land)
            pc[idx4 + 0] = 0.0
            pc[idx4 + 1] = 0.0
            pc[idx4 + 2] = 0.0
            pc[idx4 + 3] = 1.0
            sdf_floats.append(-6.0)

    splat_a_img.pixels.foreach_set(pa)
    splat_b_img.pixels.foreach_set(pb)
    coast_img.pixels.foreach_set(pc)

    for img, fname in [
        (splat_a_img, "splat_a_12x12_moon.png"),
        (splat_b_img, "splat_b_12x12_moon.png"),
        (coast_img, "coast_sdf_12x12_moon.png"),
    ]:
        img.filepath_raw = os.path.join(TEX_DIR, fname)
        img.file_format = "PNG"
        img.save()

    sdf_bin_path = os.path.join(DATA_DIR, "coast_sdf_12x12_moon.bin")
    with open(sdf_bin_path, "wb") as fp:
        fp.write(struct.pack("<%df" % len(sdf_floats), *sdf_floats))

    print(f"[Moon12x12] Built terrain GLB + heightmap + splats in {time.time() - t0:.2f}s -> {glb_path}")


if __name__ == "__main__":
    build_moon_package()
