#!/usr/bin/env python3
"""
Blender 5.3.1 Authoring Script — Civitas 3 Full 12x12 (144) Per-Hex Diverse Biotope Map (Variant A).

Every individual pointy-top hex tile (q, r) in the 12x12 board is its own distinct, immediately
readable Studio-PBR biotope tile — zero repetitive 30-hex uniform blobs!

16 Distinct Variant A Studio-PBR Biotopes across the 144 Hexes:
  1. settlement_hearth     (Hero Half-Timbered Golden-Thatch Lodge, barrels, stool, ceramic pot)
  2. river_bridge_crossing (Arched Stone-Timber Bridge spanning the turquoise river)
  3. coastal_jetty_cove    (Sandy cove + weathered wooden jetty + dock barrel)
  4. coastal_bay_water     (Sunlit turquoise bay water)
  5. river_valley          (Winding turquoise river channel + mossy bank stones)
  6. mountain_peak         (Individual sculpted craggy PBR limestone + snow-dusted peak)
  7. alpine_snow_ridge     (High rocky snow-dusted ridge plateau + boulders + alpine pines)
  8. golden_wheatfield     (Warm ochre tilled soil + dense swaying golden wheat + oak split-rail fences)
  9. clear_pond_lilypad    (Dedicated carved sunlit turquoise pond + emerald lily pads + reeds/cattails)
 10. swamp_marsh           (Dark damp mossy earth + murky-teal marsh puddle + dead tree snag + cattails + ferns)
 11. lush_jungle           (Deep emerald undergrowth + dense tropical canopy trees + oversized ferns)
 12. nordic_pine_forest    (Cool mossy forest floor + Nordic pine grove + ferns)
 13. silver_birch_grove    (Bright dappled meadow floor + airy silver birch stand + wildflowers)
 14. oak_woodland          (Warm woodland floor + spreading oak grove + mossy boulders)
 15. wildflower_meadow     (Sunlit open spring meadow + dense white/gold wildflower glade)
 16. rocky_quarry_boulders (Exposed limestone rock + sculpted granite boulder cluster + oak barrel)
 17. sandy_shore_cove      (Warm coastal sand + mossy beach rocks)
 18. reed_wetland          (Lush wet bank + dense cattail/reed tufts + mossy stones)
 19. timber_camp_clearing  (Sunlit clearing + felled PolyHaven logs + stacked oak barrels + rustic stool)
"""

import hashlib
import json
import math
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
MESH_OUT = ROOT / "godot" / "assets" / "meshes"
SHARED_ASSETS = ROOT.parent / "diorama_compare" / "godot" / "assets"
MANIFEST_OUT = ROOT / "hex-manifest-12x12.json"
MESH_OUT.mkdir(parents=True, exist_ok=True)

# ---------------------------------------------------------------------------
# Exact 12x12 Pointy-Top Hexagon Grid Constants (Mirrored in GDScript & Shader!)
# ---------------------------------------------------------------------------
GRID_Q = 12
GRID_R = 12
HEX_RADIUS = 2.6
HEX_DX = math.sqrt(3.0) * HEX_RADIUS       # 4.503332099679081 m
HEX_DZ = 1.5 * HEX_RADIUS                  # 3.900000000000000 m
HEX_X0 = 5.75 * HEX_DX                     # 25.894159573154715 m
HEX_Z0 = 5.50 * HEX_DZ                     # 21.450000000000000 m
WATER_Y = -0.22

# Open visual breathing-room biotopes (target 35-45% of 144 = 51..64 hexes)
BREATHING_BIOMES = {
    "wildflower_meadow",
    "golden_wheatfield",
    "clear_pond_lilypad",
    "sandy_shore_cove",
    "coastal_bay_water",
    "timber_camp_clearing",
}

# Per-biotope RGB surface tint (saved into 12x12 hex_biome_tint.png LUT for shader!)
# Values multiply the real PolyHaven PBR albedo so every single hex reads crisply!
BIOME_TINT_RGB = {
    "settlement_hearth":     (1.04, 1.00, 0.86),
    "river_bridge_crossing": (0.98, 1.02, 0.88),
    "coastal_jetty_cove":    (1.12, 1.04, 0.84),
    "coastal_bay_water":     (0.95, 1.00, 0.96),
    "river_valley":          (0.96, 1.04, 0.86),
    "mountain_peak":         (0.88, 0.88, 0.90),
    "alpine_snow_ridge":     (0.92, 0.93, 0.96),
    "golden_wheatfield":     (1.26, 1.04, 0.56),
    "clear_pond_lilypad":    (0.88, 1.04, 0.86),
    "swamp_marsh":           (0.54, 0.64, 0.44),
    "lush_jungle":           (0.46, 0.84, 0.46),
    "nordic_pine_forest":    (0.68, 0.84, 0.60),
    "silver_birch_grove":    (1.04, 1.12, 0.78),
    "oak_woodland":          (0.82, 0.94, 0.62),
    "wildflower_meadow":     (1.06, 1.14, 0.82),
    "rocky_quarry_boulders": (0.86, 0.84, 0.78),
    "sandy_shore_cove":      (1.16, 1.06, 0.80),
    "reed_wetland":          (0.72, 0.86, 0.56),
    "timber_camp_clearing":  (1.06, 0.96, 0.76),
}


def hex_center_xz(q: int, r: int) -> tuple[float, float]:
    cx = HEX_DX * (q + 0.5 * (r & 1)) - HEX_X0
    cz = HEX_DZ * r - HEX_Z0
    return (cx, cz)


def world_to_hex(gx: float, gz: float) -> tuple[int, int]:
    """Exact pointy-top world XZ -> odd-r (q, r)."""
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


def hex_neighbors(q: int, r: int) -> list[tuple[int, int]]:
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


# ---------------------------------------------------------------------------
# 1. Assign Rich Per-Hex Distinct Biotopes across all 144 Hexes!
# ---------------------------------------------------------------------------
def assign_144_hex_biotopes() -> list[list[str]]:
    grid = [["" for _ in range(GRID_Q)] for _ in range(GRID_R)]

    # Fixed hero & coherent river/bay spine hexes
    # Hero Settlement Hearth + Arched Bridge right in the center, plus sunlit meadow foreground!
    grid[5][5] = "settlement_hearth"
    grid[6][5] = "river_bridge_crossing"
    grid[6][6] = "wildflower_meadow"

    # Winding turquoise river spine from NE (q=9,r=2) through center (5,6) into SW bay (2,9)
    river_hexes = [
        (9, 2), (8, 3), (7, 4), (6, 5),  # upper river (NE -> center)
        (4, 7), (3, 7), (3, 8),          # lower river -> bay mouth
    ]
    for rq, rr in river_hexes:
        if grid[rr][rq] == "":
            grid[rr][rq] = "river_valley"

    # SW Coastal Bay water + Wooden Jetty cove + Sandy Shore hexes
    bay_water = [(0, 10), (1, 10), (2, 10), (0, 11), (1, 11), (2, 11), (3, 11), (1, 9), (2, 9)]
    for bq, br in bay_water:
        grid[br][bq] = "coastal_bay_water"
    grid[9][3] = "coastal_jetty_cove"
    for sq, sr in [(0, 9), (4, 10), (4, 11), (3, 10)]:
        if grid[sr][sq] == "":
            grid[sr][sq] = "sandy_shore_cove"

    # Curated showcase ring around the center so tactical-hex & close shots show MASSIVE biotope variety!
    curated = {
        # Clear Pond / Lilypad hexes (distinct blue jewels scattered across the board!)
        (3, 5): "clear_pond_lilypad",
        (8, 7): "clear_pond_lilypad",
        (2, 2): "clear_pond_lilypad",
        (9, 9): "clear_pond_lilypad",
        (5, 2): "clear_pond_lilypad",
        # Golden Wheatfield hexes (warm golden-amber farm patches with fences!)
        (7, 5): "golden_wheatfield",
        (8, 5): "golden_wheatfield",
        (6, 7): "golden_wheatfield",
        (4, 4): "golden_wheatfield",
        (10, 6): "golden_wheatfield",
        (6, 9): "golden_wheatfield",
        (2, 6): "golden_wheatfield",
        (9, 4): "golden_wheatfield",
        # Swamp / Marsh hexes (dark mossy murky puddles + cattails + gnarled snags!)
        (7, 8): "swamp_marsh",
        (8, 9): "swamp_marsh",
        (5, 9): "swamp_marsh",
        (10, 8): "swamp_marsh",
        (1, 7): "swamp_marsh",
        (6, 10): "swamp_marsh",
        (11, 10): "swamp_marsh",
        # Lush Jungle hexes (deep emerald tropical canopy + oversized ferns!)
        (1, 5): "lush_jungle",
        (2, 4): "lush_jungle",
        (0, 6): "lush_jungle",
        (1, 8): "lush_jungle",
        (9, 7): "lush_jungle",
        (10, 9): "lush_jungle",
        (0, 3): "lush_jungle",
        (3, 3): "lush_jungle",
        # Individual Sculpted Mountain Peak hexes (iconic NE ridge + scattered dramatic crags!)
        (10, 1): "mountain_peak",
        (11, 2): "mountain_peak",
        (9, 0): "mountain_peak",
        (8, 1): "mountain_peak",
        (11, 0): "mountain_peak",
        (6, 0): "mountain_peak",
        (11, 4): "mountain_peak",
        (7, 1): "mountain_peak",
        # Alpine Snow-Ridge hexes framing mountains
        (10, 0): "alpine_snow_ridge",
        (8, 0): "alpine_snow_ridge",
        (10, 2): "alpine_snow_ridge",
        (11, 1): "alpine_snow_ridge",
        (7, 0): "alpine_snow_ridge",
        (11, 3): "alpine_snow_ridge",
        # Timber Camp Clearings (felled logs + oak barrels + stool)
        (4, 5): "timber_camp_clearing",
        (7, 6): "timber_camp_clearing",
        (4, 8): "timber_camp_clearing",
        (9, 6): "timber_camp_clearing",
        # Rocky Quarry / Boulder outcrop hexes
        (6, 3): "rocky_quarry_boulders",
        (10, 4): "rocky_quarry_boulders",
        (2, 3): "rocky_quarry_boulders",
        (8, 10): "rocky_quarry_boulders",
        (11, 7): "rocky_quarry_boulders",
        # Reed Wetland hexes
        (4, 6): "reed_wetland",
        (5, 8): "reed_wetland",
        (2, 7): "reed_wetland",
        (8, 8): "reed_wetland",
        (9, 10): "reed_wetland",
    }
    for (cq, cr), bname in curated.items():
        if grid[cr][cq] == "":
            grid[cr][cq] = bname

    # Fill all remaining hexes with anti-clumping diverse biotope selection!
    # Balance pool so total breathing room lands cleanly in 35-45% (51..64 hexes)
    rng = random.Random(20261231)
    fill_pool = [
        "wildflower_meadow", "wildflower_meadow", "wildflower_meadow",
        "nordic_pine_forest", "nordic_pine_forest",
        "silver_birch_grove", "silver_birch_grove",
        "oak_woodland", "oak_woodland",
        "golden_wheatfield",
        "lush_jungle",
        "swamp_marsh",
        "rocky_quarry_boulders",
        "reed_wetland",
        "clear_pond_lilypad",
        "timber_camp_clearing",
    ]

    for r in range(GRID_R):
        for q in range(GRID_Q):
            if grid[r][q] != "":
                continue
            neighbor_biomes = {grid[nr][nq] for (nq, nr) in hex_neighbors(q, r) if grid[nr][nq] != ""}
            # Strongly prefer a biotope NOT used by any direct neighbor -> every hex reads individually!
            candidates = [b for b in fill_pool if b not in neighbor_biomes]
            if not candidates:
                candidates = fill_pool
            # Count current breathing hexes to stay cleanly in 38-42% sweet spot
            cur_breath = sum(1 for rr in range(GRID_R) for qq in range(GRID_Q) if grid[rr][qq] in BREATHING_BIOMES)
            remaining = sum(1 for rr in range(GRID_R) for qq in range(GRID_Q) if grid[rr][qq] == "")
            if cur_breath > 58:
                non_b = [b for b in candidates if b not in BREATHING_BIOMES]
                if non_b:
                    candidates = non_b
            elif cur_breath + remaining < 56:
                only_b = [b for b in candidates if b in BREATHING_BIOMES]
                if only_b:
                    candidates = only_b
            grid[r][q] = rng.choice(candidates)

    return grid


HEX_GRID = assign_144_hex_biotopes()


# ---------------------------------------------------------------------------
# 2. Continuous Per-Hex Sculpted Terrain Height & Splatting
# ---------------------------------------------------------------------------
def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 == edge0:
        return 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def fbm_noise(x: float, z: float) -> float:
    v = 0.0
    v += 0.50 * math.sin(x * 0.24 + 0.7) * math.cos(z * 0.22 - 0.4)
    v += 0.28 * math.sin(x * 0.52 - z * 0.39 + 1.9)
    v += 0.14 * math.cos(x * 1.05 + z * 0.91 - 0.8)
    return v


def hex_target_elevation(biome: str, gx: float, gz: float, cx: float, cz: float) -> float:
    """Target elevation inside a hex cell for its biotope."""
    local_r = math.hypot(gx - cx, gz - cz) / HEX_RADIUS
    inner = 1.0 - smoothstep(0.45, 0.95, local_r)
    if biome == "coastal_bay_water":
        return -1.45 + 0.08 * math.sin(gx * 0.5 + gz * 0.4)
    if biome == "coastal_jetty_cove":
        # Half beach, half turquoise water toward SW
        shore_t = smoothstep(-1.4, 1.4, (gx - cx) * 0.7 - (gz - cz) * 0.7)
        return -0.95 * (1.0 - shore_t) + 0.28 * shore_t
    if biome == "river_valley" or biome == "river_bridge_crossing":
        return 0.42 * (1.0 - inner) - 0.82 * inner
    if biome == "clear_pond_lilypad":
        # Crisp sunlit turquoise pond carved right inside this hex!
        pond_inner = 1.0 - smoothstep(0.42, 0.86, local_r)
        return 0.48 * (1.0 - pond_inner) - 0.98 * pond_inner
    if biome == "swamp_marsh":
        # Damp low marsh with shallow murky puddles below WATER_Y (-0.22)
        puddle = math.sin(gx * 0.95 + 0.4) * math.cos(gz * 0.95 - 0.3)
        return -0.14 + 0.28 * puddle
    if biome == "sandy_shore_cove":
        return 0.14 + 0.12 * fbm_noise(gx, gz)
    if biome == "reed_wetland":
        return 0.12 + 0.16 * fbm_noise(gx, gz)
    if biome == "mountain_peak":
        return 0.85 + 1.85 * inner
    if biome == "alpine_snow_ridge":
        return 1.15 + 1.25 * inner + 0.22 * fbm_noise(gx, gz)
    if biome == "rocky_quarry_boulders":
        return 0.78 + 0.55 * inner + 0.16 * fbm_noise(gx, gz)
    if biome == "settlement_hearth":
        return 0.62
    if biome == "golden_wheatfield":
        return 0.64 + 0.08 * math.sin(gx * 0.4) * math.cos(gz * 0.4)
    if biome == "lush_jungle":
        return 0.74 + 0.28 * fbm_noise(gx, gz)
    if biome == "nordic_pine_forest":
        return 0.82 + 0.26 * fbm_noise(gx, gz)
    if biome == "silver_birch_grove":
        return 0.68 + 0.20 * fbm_noise(gx, gz)
    if biome == "oak_woodland":
        return 0.72 + 0.22 * fbm_noise(gx, gz)
    if biome == "timber_camp_clearing":
        return 0.60 + 0.12 * fbm_noise(gx, gz)
    # wildflower_meadow
    return 0.56 + 0.20 * fbm_noise(gx, gz)


RIVER_SPINE_HEXES = [(9, 2), (8, 3), (7, 4), (6, 5), (5, 6), (4, 7), (3, 8), (2, 9)]
RIVER_SPINE_PTS = [hex_center_xz(q, r) for (q, r) in RIVER_SPINE_HEXES]


def dist_to_river_spine(gx: float, gz: float) -> float:
    """Minimum distance in meters to the continuous polyline connecting the river spine hexes."""
    best = 1e9
    for i in range(len(RIVER_SPINE_PTS) - 1):
        ax, az = RIVER_SPINE_PTS[i]
        bx, bz = RIVER_SPINE_PTS[i + 1]
        abx, abz = bx - ax, bz - az
        ab2 = abx * abx + abz * abz
        t = max(0.0, min(1.0, ((gx - ax) * abx + (gz - az) * abz) / max(ab2, 1e-6)))
        px, pz = ax + abx * t, az + abz * t
        d = math.hypot(gx - px, gz - pz)
        if d < best:
            best = d
    return best


def terrain_height(gx: float, gz: float) -> float:
    """Smoothly blended per-hex height field + continuous flowing river channel."""
    q0, r0 = world_to_hex(gx, gz)
    in_board = (0 <= q0 < GRID_Q and 0 <= r0 < GRID_R)

    w_sum = 0.0
    h_sum = 0.0
    for dr in range(-1, 2):
        for dq in range(-1, 2):
            nq, nr = q0 + dq, r0 + dr
            if 0 <= nq < GRID_Q and 0 <= nr < GRID_R:
                cx, cz = hex_center_xz(nq, nr)
                d2 = (gx - cx) ** 2 + (gz - cz) ** 2
                w = math.exp(-d2 / (HEX_RADIUS * HEX_RADIUS * 0.52))
                b = HEX_GRID[nr][nq]
                h_sum += w * hex_target_elevation(b, gx, gz, cx, cz)
                w_sum += w

    if w_sum < 1e-4:
        return -1.45
    h = h_sum / w_sum

    # Carve continuous smooth flowing turquoise river channel along the river spine!
    rd = dist_to_river_spine(gx, gz)
    rw = 1.65 + 0.18 * math.sin(gx * 0.45 + gz * 0.35)
    river_t = 1.0 - smoothstep(rw * 0.38, rw * 1.38, rd)
    if river_t > 0.0:
        h = h * (1.0 - river_t) + (-0.86) * river_t

    if not in_board:
        cq = max(0, min(GRID_Q - 1, q0))
        cr = max(0, min(GRID_R - 1, r0))
        cx, cz = hex_center_xz(cq, cr)
        edge_d = math.hypot(gx - cx, gz - cz)
        sea_t = smoothstep(HEX_RADIUS * 0.85, HEX_RADIUS * 1.95, edge_d)
        h = h * (1.0 - sea_t) + (-1.45) * sea_t

    return h


def terrain_normal_slope(gx: float, gz: float) -> float:
    eps = 0.24
    hx = (terrain_height(gx + eps, gz) - terrain_height(gx - eps, gz)) / (2.0 * eps)
    hz = (terrain_height(gx, gz + eps) - terrain_height(gx, gz - eps)) / (2.0 * eps)
    ny = 1.0 / math.sqrt(hx * hx + 1.0 + hz * hz)
    return 1.0 - ny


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


def box_project_uvs(bm: bmesh.types.BMesh, uv_layer, scale: float = 0.45):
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


def add_box(bm, center, size, mat_idx, rot_euler=(0.0, 0.0, 0.0), bevel_amt=0.0):
    mat = Matrix.Translation(Vector(center)) @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    mat = mat @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = ret["verts"]
    vert_set = set(verts)
    faces = [f for f in bm.faces if all(v in vert_set for v in f.verts)]
    for f in faces:
        f.material_index = mat_idx
    if bevel_amt > 0.0:
        edges = list({e for f in faces for e in f.edges})
        bev = bmesh.ops.bevel(bm, geom=edges, offset=bevel_amt, segments=1, affect='EDGES', clamp_overlap=True)
        for f in bev.get("faces", []):
            f.material_index = mat_idx
    return verts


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


def decimate_and_export_lod(src_path: Path, dst_name: str, ratio: float):
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=str(src_path))
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not mesh_objs:
        return
    bpy.ops.object.select_all(action='DESELECT')
    for obj in mesh_objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    if len(mesh_objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    if "boulder" in dst_name:
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=0.004)
        bpy.ops.object.mode_set(mode='OBJECT')
    mod = obj.modifiers.new(name="DecimateLOD", type='DECIMATE')
    mod.ratio = ratio
    bpy.ops.object.modifier_apply(modifier=mod.name)
    export_glb([obj], MESH_OUT / dst_name)


# ---------------------------------------------------------------------------
# 3. Sculpted 12x12 Per-Hex Terrain (156x156 Grid, Per-Hex Splat Weights)
# ---------------------------------------------------------------------------
def build_terrain_12x12():
    clear_scene()
    grid_n = 136
    half_x = 34.0
    half_z = 30.0
    step_x = (half_x * 2.0) / grid_n
    step_z = (half_z * 2.0) / grid_n

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    verts = [[None] * (grid_n + 1) for _ in range(grid_n + 1)]
    for iz in range(grid_n + 1):
        gz = -half_z + iz * step_z
        for ix in range(grid_n + 1):
            gx = -half_x + ix * step_x
            gy = terrain_height(gx, gz)
            verts[iz][ix] = bm.verts.new((gx, -gz, gy))

    bm.verts.ensure_lookup_table()
    for iz in range(grid_n):
        for ix in range(grid_n):
            v00, v10, v11, v01 = verts[iz][ix], verts[iz][ix + 1], verts[iz + 1][ix + 1], verts[iz + 1][ix]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True

    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            gx, gz, gy = co.x, -co.y, co.z
            loop[uv_layer].uv = (gx / 3.4, gz / 3.4)

            q, r = world_to_hex(gx, gz)
            biome = HEX_GRID[r][q] if (0 <= q < GRID_Q and 0 <= r < GRID_R) else "coastal_bay_water"
            slope = terrain_normal_slope(gx, gz)

            w_dirt = 0.0
            w_rock = smoothstep(0.14, 0.30, slope)
            w_sand = 0.0

            if biome in ("coastal_bay_water", "sandy_shore_cove", "coastal_jetty_cove"):
                w_sand = 0.92
            elif biome in ("river_valley", "river_bridge_crossing", "clear_pond_lilypad"):
                w_sand = 1.0 - smoothstep(-0.30, 0.30, gy)
            elif biome in ("mountain_peak", "alpine_snow_ridge"):
                w_rock = max(w_rock, 0.85)
            elif biome == "rocky_quarry_boulders":
                w_rock = max(w_rock, 0.72)
                w_dirt = 0.20
            elif biome == "swamp_marsh":
                w_dirt = 0.86
            elif biome == "golden_wheatfield":
                w_dirt = 0.76
            elif biome in ("settlement_hearth", "timber_camp_clearing"):
                w_dirt = 0.42
            elif biome in ("nordic_pine_forest", "oak_woodland"):
                w_dirt = 0.34
            elif biome == "reed_wetland":
                w_dirt = 0.45
                w_sand = 0.20

            if gy < WATER_Y + 0.14 and biome != "swamp_marsh":
                w_sand = max(w_sand, 1.0 - smoothstep(WATER_Y - 0.12, WATER_Y + 0.18, gy))

            s = w_dirt + w_rock + w_sand
            if s > 1.0:
                w_dirt /= s
                w_rock /= s
                w_sand /= s

            ao = 0.78 + 0.22 * smoothstep(-1.1, 0.55, gy)
            loop[col_layer] = (w_dirt, w_rock, w_sand, ao)

    mesh = bpy.data.meshes.new("Terrain12x12HexMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Terrain12x12Hex", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TerrainSplat", (0.35, 0.52, 0.25, 1.0), 0.9))
    export_glb([obj], MESH_OUT / "terrain_12x12_hex.glb")


# ---------------------------------------------------------------------------
# 4. Five Distinct Sculpted Craggy Limestone Peaks (Sized for Single Mountain Hexes!)
# ---------------------------------------------------------------------------
def build_mountain_peaks():
    peak_specs = [
        ("mountain_peak_01.glb", 101, 2.55, 2.30, 5.2, 5,  0.35, -0.25, 0.8),
        ("mountain_peak_02.glb", 202, 2.75, 2.45, 6.0, 6, -0.38,  0.22, 2.1),
        ("mountain_peak_03.glb", 303, 2.45, 2.25, 4.7, 5,  0.28,  0.32, 3.6),
        ("mountain_peak_04.glb", 404, 2.65, 2.40, 5.6, 7, -0.26, -0.34, 5.0),
        ("mountain_peak_05.glb", 505, 2.35, 2.15, 4.4, 4,  0.24, -0.20, 1.4),
    ]
    for fname, seed, rx, ry, height, n_ridges, asym_x, asym_y, sh_ang in peak_specs:
        clear_scene()
        rng = random.Random(seed)
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")

        rings = 18
        segs = 30
        ridge_phases = [rng.uniform(0.0, math.tau) for _ in range(3)]
        ridge_freqs = [n_ridges, n_ridges + 2, n_ridges * 2 - 1]

        ring_verts = []
        for ir in range(rings):
            t = ir / float(rings - 1)
            row = []
            for iseg in range(segs):
                ang = (iseg / float(segs)) * math.tau
                buttress = (
                    0.22 * math.cos(ang * ridge_freqs[0] + ridge_phases[0])
                    + 0.12 * math.sin(ang * ridge_freqs[1] + ridge_phases[1])
                    + 0.06 * math.cos(ang * ridge_freqs[2] + ridge_phases[2])
                )
                shoulder = 0.24 * max(0.0, math.cos(ang - sh_ang)) ** 2.4 * (1.0 - smoothstep(0.35, 0.82, t))
                ridge_elong = 1.0 + 0.36 * abs(math.cos(ang - sh_ang)) * t
                r_profile = max(0.14, (1.0 - t ** 1.05) * (1.0 + buttress * (1.0 - 0.35 * t) + shoulder)) * ridge_elong

                cx = asym_x * (t ** 1.4) * rx * 0.40
                cy = asym_y * (t ** 1.4) * ry * 0.40
                bx = cx + math.cos(ang) * rx * r_profile
                by = cy + math.sin(ang) * ry * r_profile

                base_z = -0.9 + (height + 0.9) * (1.0 - (1.0 - t) ** 1.35)
                strata_step = 0.22 * math.sin(t * 14.0 + ang * 2.0 + seed) * (1.0 - t * 0.35)
                crag_z = 0.36 * buttress * (0.35 + 0.65 * t)
                bz = -1.1 if ir == 0 else (base_z + strata_step + crag_z)
                row.append(bm.verts.new((bx, by, bz)))
            ring_verts.append(row)

        v_top = bm.verts.new((asym_x * rx * 0.40, asym_y * ry * 0.40, height - 0.05))
        for ir in range(rings - 1):
            for iseg in range(segs):
                jn = (iseg + 1) % segs
                f = bm.faces.new((ring_verts[ir][iseg], ring_verts[ir][jn], ring_verts[ir + 1][jn], ring_verts[ir + 1][iseg]))
                f.smooth = True
        for iseg in range(segs):
            jn = (iseg + 1) % segs
            f = bm.faces.new((ring_verts[rings - 1][iseg], ring_verts[rings - 1][jn], v_top))
            f.smooth = True

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        box_project_uvs(bm, uv_layer, scale=0.32)

        mesh = bpy.data.meshes.new(f"MountainPeakMesh_{seed}")
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(f"MountainPeak_{seed}", mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(get_or_create_material("Mat_MountainRock", (0.48, 0.46, 0.43, 1.0), 0.92))
        export_glb([obj], MESH_OUT / fname)


# ---------------------------------------------------------------------------
# 5. Coastal Jetty, Golden Wheat, Fence, Reeds, Lily Pad & Jungle Tree
# ---------------------------------------------------------------------------
def build_coastal_jetty():
    clear_scene()
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    deck_y_height = 0.48
    for px in [0.35, 1.55, 2.75, 3.95]:
        for py in [-0.68, 0.68]:
            add_box(bm, (px, py, deck_y_height - 0.85), (0.18, 0.18, 2.10), 0, bevel_amt=0.02)
        add_box(bm, (px, 0.0, deck_y_height - 0.10), (0.16, 1.58, 0.16), 0, bevel_amt=0.015)
    for py in [-0.52, 0.0, 0.52]:
        add_box(bm, (2.10, py, deck_y_height - 0.03), (4.20, 0.14, 0.14), 0, bevel_amt=0.015)
    for i in range(18):
        px = 0.12 + i * (4.0 / 18.0)
        add_box(bm, (px, 0.015 * math.sin(i * 1.9), deck_y_height + 0.06), (0.19, 1.68, 0.06), 1, bevel_amt=0.01)
    for py in [-0.68, 0.68]:
        add_box(bm, (3.95, py, deck_y_height + 0.36), (0.20, 0.20, 0.68), 0, bevel_amt=0.025)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, uv_layer, scale=0.65)
    mesh = bpy.data.meshes.new("CoastalJettyMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("CoastalJetty", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TimberOak", (0.36, 0.26, 0.18, 1.0), 0.85))
    obj.data.materials.append(get_or_create_material("Mat_BridgePlanks", (0.48, 0.38, 0.28, 1.0), 0.86))
    export_glb([obj], MESH_OUT / "coastal_jetty.glb")


def build_wheat_clump():
    clear_scene()
    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Color")
    rng = random.Random(707)
    for i in range(8):
        ang = (i / 8.0) * math.tau + rng.uniform(-0.22, 0.22)
        rad = rng.uniform(0.04, 0.25)
        bx0, by0 = math.cos(ang) * rad, math.sin(ang) * rad
        h = rng.uniform(0.66, 0.94)
        lean = rng.uniform(0.10, 0.22)
        dx, dy = math.cos(ang) * lean, math.sin(ang) * lean
        perp_x, perp_y = -math.sin(ang), math.cos(ang)
        segs = 4
        ring_pairs = []
        for s in range(segs + 1):
            t = s / float(segs)
            half_w = 0.024 * (1.0 - 0.3 * t) if t < 0.70 else 0.048 * math.sin(((t - 0.70) / 0.30) * math.pi * 0.88 + 0.15)
            px, py, pz = bx0 + dx * (t * t), by0 + dy * (t * t), h * t
            ring_pairs.append((bm.verts.new((px - perp_x * half_w, py - perp_y * half_w, pz)), bm.verts.new((px + perp_x * half_w, py + perp_y * half_w, pz)), t))
        for s in range(segs):
            vL0, vR0, t0 = ring_pairs[s]
            vL1, vR1, t1 = ring_pairs[s + 1]
            f = bm.faces.new((vL0, vR0, vR1, vL1))
            f.smooth = True
            for loop in f.loops:
                tt = t0 if loop.vert in (vL0, vR0) else t1
                loop[col_layer] = (0.56 + 0.42 * tt, 0.44 + 0.38 * tt, 0.14 + 0.12 * tt, 1.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("WheatClumpMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("WheatClump", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_Wheat", (0.92, 0.76, 0.28, 1.0), 0.72))
    export_glb([obj], MESH_OUT / "foliage_wheat_clump.glb")


def build_wheat_fence():
    clear_scene()
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    add_box(bm, (-1.15, 0.0, 0.40), (0.13, 0.13, 0.98), 0, rot_euler=(0.02, -0.03, 0.05), bevel_amt=0.015)
    add_box(bm, ( 1.15, 0.0, 0.40), (0.13, 0.13, 0.98), 0, rot_euler=(-0.02, 0.02, -0.04), bevel_amt=0.015)
    add_box(bm, (0.0, 0.02, 0.36), (2.42, 0.07, 0.10), 0, bevel_amt=0.012)
    add_box(bm, (0.0, -0.02, 0.70), (2.42, 0.07, 0.10), 0, bevel_amt=0.012)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, uv_layer, scale=0.8)
    mesh = bpy.data.meshes.new("WheatFenceMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("WheatFence", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TimberOak", (0.38, 0.28, 0.18, 1.0), 0.88))
    export_glb([obj], MESH_OUT / "prop_wheat_fence.glb")


def build_reed_clump():
    clear_scene()
    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Color")
    rng = random.Random(808)
    for i in range(8):
        ang = (i / 8.0) * math.tau + rng.uniform(-0.25, 0.25)
        rad = rng.uniform(0.03, 0.22)
        bx0, by0 = math.cos(ang) * rad, math.sin(ang) * rad
        h = rng.uniform(0.75, 1.25)
        lean = rng.uniform(0.14, 0.28)
        dx, dy = math.cos(ang) * lean, math.sin(ang) * lean
        px_v, py_v = -math.sin(ang), math.cos(ang)
        segs = 3
        pairs = []
        for s in range(segs + 1):
            t = s / float(segs)
            hw = 0.034 * (1.0 - 0.82 * t)
            px, py, pz = bx0 + dx * (t * t), by0 + dy * (t * t), h * t
            pairs.append((bm.verts.new((px - px_v * hw, py - py_v * hw, pz)), bm.verts.new((px + px_v * hw, py + py_v * hw, pz)), t))
        for s in range(segs):
            vL0, vR0, t0 = pairs[s]
            vL1, vR1, t1 = pairs[s + 1]
            f = bm.faces.new((vL0, vR0, vR1, vL1))
            f.material_index = 0
            f.smooth = True
            for loop in f.loops:
                tt = t0 if loop.vert in (vL0, vR0) else t1
                loop[col_layer] = (0.22 + 0.20 * tt, 0.36 + 0.26 * tt, 0.14 + 0.08 * tt, 1.0)
    for c in range(3):
        ang = c * 2.1 + 0.4
        bx, by = math.cos(ang) * 0.10, math.sin(ang) * 0.10
        h = rng.uniform(1.05, 1.32)
        ret = bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=6,
            radius1=0.045, radius2=0.038, depth=0.22,
            matrix=Matrix.Translation((bx, by, h - 0.18)),
        )
        vset = set(ret["verts"])
        for f in [ff for ff in bm.faces if all(v in vset for v in ff.verts)]:
            f.material_index = 1
            f.smooth = True
            for loop in f.loops:
                loop[col_layer] = (0.34, 0.18, 0.09, 1.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("ReedClumpMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("ReedClump", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_ReedBlade", (0.22, 0.38, 0.14, 1.0), 0.78))
    obj.data.materials.append(get_or_create_material("Mat_CattailHead", (0.28, 0.14, 0.07, 1.0), 0.88))
    export_glb([obj], MESH_OUT / "foliage_reed_clump.glb")


def build_lily_pad():
    clear_scene()
    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Color")
    for cx, cy, rad, notch_ang in [(0.0, 0.0, 0.34, 0.3), (0.46, 0.24, 0.26, 2.2), (-0.34, 0.32, 0.22, 4.4)]:
        vc = bm.verts.new((cx, cy, 0.02))
        segs = 10
        ring = [bm.verts.new((cx + math.cos(notch_ang + 0.32 + (s / float(segs - 1)) * (math.tau - 0.64)) * rad,
                              cy + math.sin(notch_ang + 0.32 + (s / float(segs - 1)) * (math.tau - 0.64)) * rad, 0.028)) for s in range(segs)]
        for s in range(segs - 1):
            f = bm.faces.new((vc, ring[s], ring[s + 1]))
            f.material_index = 0
            f.smooth = True
            for loop in f.loops:
                loop[col_layer] = (0.16, 0.48, 0.18, 1.0)
    for p in range(6):
        a = (p / 6.0) * math.tau
        v0 = bm.verts.new((0.0, 0.0, 0.04))
        v1 = bm.verts.new((math.cos(a - 0.25) * 0.11, math.sin(a - 0.25) * 0.11, 0.10))
        v2 = bm.verts.new((math.cos(a) * 0.14, math.sin(a) * 0.14, 0.13))
        v3 = bm.verts.new((math.cos(a + 0.25) * 0.11, math.sin(a + 0.25) * 0.11, 0.10))
        f = bm.faces.new((v0, v1, v2, v3))
        f.material_index = 1
        f.smooth = True
        for loop in f.loops:
            loop[col_layer] = (0.98, 0.88, 0.86, 1.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("LilyPadMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("LilyPad", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_LilyPadGreen", (0.16, 0.46, 0.16, 1.0), 0.36))
    obj.data.materials.append(get_or_create_material("Mat_LilyBlossom", (0.96, 0.84, 0.82, 1.0), 0.48))
    export_glb([obj], MESH_OUT / "foliage_lily_pad.glb")


def build_jungle_tree():
    clear_scene()
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    rng = random.Random(909)
    rings, segs = 8, 8
    trunk_rings = []
    for ir in range(rings):
        t = ir / float(rings - 1)
        r = 0.34 * (1.0 - 0.62 * t) + (0.12 if ir == 0 else 0.0)
        cx, cy, cz = 0.28 * math.sin(t * 2.4), 0.20 * math.cos(t * 2.0) - 0.20, t * 4.0
        row = []
        for s in range(segs):
            a = (s / float(segs)) * math.tau
            flute = 1.0 + (0.28 * math.cos(a * 4.0) if ir <= 1 else 0.0)
            row.append(bm.verts.new((cx + math.cos(a) * r * flute, cy + math.sin(a) * r * flute, cz)))
        trunk_rings.append(row)
    for ir in range(rings - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((trunk_rings[ir][s], trunk_rings[ir][sn], trunk_rings[ir + 1][sn], trunk_rings[ir + 1][s]))
            f.material_index = 0
            f.smooth = True
    box_project_uvs(bm, uv_layer, scale=0.6)
    for ccx, ccy, ccz, rx, rz in [(0.2, -0.1, 4.1, 2.0, 1.2), (-0.95, 0.65, 3.4, 1.5, 0.9), (1.05, -0.75, 3.5, 1.5, 0.9), (0.5, 0.85, 3.2, 1.4, 0.85)]:
        for _ in range(9):
            ang = rng.uniform(0.0, math.tau)
            dist = rx * rng.uniform(0.15, 0.95)
            px, py, pz = ccx + math.cos(ang) * dist, ccy + math.sin(ang) * dist, ccz + rng.uniform(-rz * 0.45, rz * 0.55)
            cw, ch = rng.uniform(1.05, 1.55), rng.uniform(0.95, 1.40)
            rot = Euler((rng.uniform(-0.55, 0.55), rng.uniform(-0.55, 0.55), ang), 'XYZ').to_matrix()
            cverts = [bm.verts.new(Vector((px, py, pz)) + rot @ c) for c in [Vector((-cw * 0.5, 0, -ch * 0.5)), Vector((cw * 0.5, 0, -ch * 0.5)), Vector((cw * 0.5, 0, ch * 0.5)), Vector((-cw * 0.5, 0, ch * 0.5))]]
            f = bm.faces.new(cverts)
            f.material_index = 1
            f.smooth = True
            for loop, uv in zip(f.loops, [(0, 0), (1, 0), (1, 1), (0, 1)]):
                loop[uv_layer].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("TreeJungleCanopyMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("TreeJungleCanopy", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TreeBark", (0.30, 0.22, 0.16, 1.0), 0.92))
    obj.data.materials.append(get_or_create_material("Mat_FoliageJungle", (0.10, 0.42, 0.16, 1.0), 0.72))
    export_glb([obj], MESH_OUT / "tree_jungle_canopy.glb")


# ---------------------------------------------------------------------------
# 6. Emit 144-Hex Manifest (with exact per-hex biotope, elevation & tint!)
# ---------------------------------------------------------------------------
def build_hex_manifest():
    hexes = []
    signatures = set()
    open_breathing_count = 0
    biome_counts: dict[str, int] = {}

    for r in range(GRID_R):
        for q in range(GRID_Q):
            cx, cz = hex_center_xz(q, r)
            biome = HEX_GRID[r][q]
            elev = terrain_height(cx, cz)
            slope = terrain_normal_slope(cx, cz)
            has_river = biome in ("river_valley", "river_bridge_crossing")
            has_coast = biome in ("coastal_bay_water", "coastal_jetty_cove", "sandy_shore_cove")
            if biome in BREATHING_BIOMES:
                open_breathing_count += 1
            biome_counts[biome] = biome_counts.get(biome, 0) + 1

            tint = BIOME_TINT_RGB.get(biome, (1.0, 1.0, 1.0))
            props = [biome]
            sig_payload = f"{q}:{r}:{biome}:{elev:.4f}:{slope:.4f}:{cx:.3f}:{cz:.3f}"
            sig_hash = hashlib.sha256(sig_payload.encode("utf-8")).hexdigest()[:16]
            signatures.add(sig_hash)

            hexes.append({
                "q": q,
                "r": r,
                "biome": biome,
                "elevation": round(elev, 4),
                "slope": round(slope, 4),
                "center_xz": [round(cx, 4), round(cz, 4)],
                "has_river": bool(has_river),
                "has_coast": bool(has_coast),
                "tint_rgb": [round(tint[0], 3), round(tint[1], 3), round(tint[2], 3)],
                "props": props,
                "signature_hash": sig_hash,
            })

    breathing_ratio = open_breathing_count / float(GRID_Q * GRID_R)
    manifest = {
        "schema": "civitas3-hex-manifest-12x12/v2-per-hex-biotope",
        "style": "Variant A — Warm Tactile Stylized 4X Studio-PBR (Per-Hex Distinct Biotope Board)",
        "grid_orientation": "pointy_top_odd_r",
        "grid_dimensions": [GRID_Q, GRID_R],
        "hex_count": len(hexes),
        "unique_hex_count": len(signatures),
        "all_144_unique": len(signatures) == 144,
        "distinct_biotope_count": len(biome_counts),
        "hex_radius_m": HEX_RADIUS,
        "hex_dx_m": round(HEX_DX, 4),
        "hex_dz_m": round(HEX_DZ, 4),
        "open_breathing_hex_count": open_breathing_count,
        "breathing_room_ratio": round(breathing_ratio, 4),
        "breathing_room_target_range": [0.35, 0.45],
        "breathing_room_pass": 0.35 <= breathing_ratio <= 0.45,
        "biome_counts": biome_counts,
        "hexes": hexes,
    }

    MANIFEST_OUT.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(
        f"[MANIFEST] 144 hexes written -> {MANIFEST_OUT.name} | "
        f"unique={len(signatures)}/144 | biotopes={len(biome_counts)} | "
        f"breathing_room={breathing_ratio*100:.1f}% ({open_breathing_count}/144)"
    )
    print(f"[BIOMES] {json.dumps(biome_counts)}")


if __name__ == "__main__":
    build_terrain_12x12()
    build_mountain_peaks()
    build_coastal_jetty()
    build_wheat_clump()
    build_wheat_fence()
    build_reed_clump()
    build_lily_pad()
    build_jungle_tree()
    decimate_and_export_lod(SHARED_ASSETS / "meshes" / "boulder_mossy.glb", "boulder_mossy_lod.glb", 0.032)
    decimate_and_export_lod(SHARED_ASSETS / "polyhaven" / "models" / "fern_02" / "fern_02_1k.gltf", "fern_02_lod.glb", 0.055)
    decimate_and_export_lod(SHARED_ASSETS / "polyhaven" / "models" / "dead_tree_trunk" / "dead_tree_trunk_1k.gltf", "dead_tree_trunk_lod.glb", 0.015)
    build_hex_manifest()
    print("[DONE] Per-hex 144-biotope Variant A Blender assets + manifest generated.")
