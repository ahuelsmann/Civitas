"""
Civitas 3 — Ansatz C: Tactile Relief & Cartographic Museum Diorama (5x5 Hexes, ~34x34 m)
PASS 2 POLISH — Blender 5.3.1 Procedural Sculpting & Asset Export Pipeline.

Fixes from Pass 1 Cold-Eye Review:
  1. Properly binds active color attributes (`mesh.color_attributes.active_color_index = 0`)
     AND exports `export_all_vertex_colors=True` + explicit multi-material PBR surfaces
     so ZERO assets ever render untextured/white!
  2. Snaps outer 5x5 hex boundary vertices cleanly onto the analytical hex perimeter
     so the museum cut-edge skirt has razor-sharp hexagonal facets (zero sawtooth!).
  3. Upgrades Stratified Slate Mountains to carved stepped sedimentary monoliths with
     chiseled strata ledges & alabaster snow caps.
  4. Upgrades Wild Grapevine Terrace with sculpted woody stocks, clustered leafy fronds,
     and rich hanging glossy burgundy grape clusters.
  5. Doubles miniature woodland cluster density (~140 trees) and places hero close-up
     elements (mossy log, ferns, wildflowers, pebbles, gold ore, wild grapevines, carved
     contour terraces) in a museum-grade 2-meter macro composition!
"""

import bpy
import bmesh
import math
import random
import json
import os
from mathutils import Vector, Matrix, Euler, noise

ROOT_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-civitas-3-12x12-slice\src\Civitas.Client.V3\lookdev_5x5_ansatzC"
ASSETS_DIR = os.path.join(ROOT_DIR, "godot", "assets")
TEX_DIR = os.path.join(ROOT_DIR, "godot", "textures")
os.makedirs(ASSETS_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)

HEX_R = 3.85
SQRT3 = math.sqrt(3.0)
HEX_DX = SQRT3 * HEX_R        # ~6.6684 m
HEX_DZ = 1.5 * HEX_R          # 5.775 m
STEP_H = 0.45                 # 0.45 m carved topographic contour terraces
SEA_LEVEL = 0.0

HEX_CENTERS = []
for row in range(5):
    for col in range(5):
        cx = (col - 2.0) * HEX_DX + (0.5 * HEX_DX if (row % 2 == 1) else 0.0) - 0.25 * HEX_DX
        cz = (row - 2.0) * HEX_DZ
        HEX_CENTERS.append((col, row, cx, cz))


def dist_to_5x5_hex_union(px, pz):
    """Exact signed distance to union of 25 pointy-top hexes (negative = inside)."""
    best = 1e9
    for _, _, cx, cz in HEX_CENTERS:
        qx = abs(px - cx)
        qz = abs(pz - cz)
        d1 = qx - SQRT3 * 0.5 * HEX_R
        d2 = (0.5 * qx + 0.866025404 * qz) - SQRT3 * 0.5 * HEX_R
        sd = max(d1, d2)
        if sd < best:
            best = sd
    return best


def snap_to_hex_boundary(px, pz):
    """Projects a near-boundary point cleanly onto the zero-level-set of the 5x5 hex union."""
    x, z = px, pz
    eps = 0.02
    for _ in range(4):
        sd = dist_to_5x5_hex_union(x, z)
        if abs(sd) < 0.004:
            break
        gx = (dist_to_5x5_hex_union(x + eps, z) - dist_to_5x5_hex_union(x - eps, z)) / (2.0 * eps)
        gz = (dist_to_5x5_hex_union(x, z + eps) - dist_to_5x5_hex_union(x, z - eps)) / (2.0 * eps)
        gl = math.hypot(gx, gz) + 1e-9
        x -= (sd * gx) / gl
        z -= (sd * gz) / gl
    return x, z


RIVER_POINTS = [
    (-2.0, -11.5, 3.80, 1.35),  # Highland alpine tarn
    (-1.4, -8.5,  3.55, 1.15),  # Upper stream
    (-0.7, -5.8,  3.40, 1.20),  # Waterfall lip
    (-0.4, -4.4,  1.25, 1.40),  # Waterfall cascade
    (-0.1, -3.2,  0.55, 1.65),  # Plunge pool
    ( 0.5, -1.2,  0.52, 1.45),  # Hero valley bend (north)
    ( 0.1,  1.1,  0.50, 1.55),  # Hero valley bend (center, 2m close-up!)
    (-1.2,  3.4,  0.46, 1.75),  # Lower valley curve
    (-2.8,  5.8,  0.12, 2.25),  # Estuary mouth
    (-4.2,  8.5,  0.00, 3.70),  # Coastal cove center
    (-5.5, 11.2,  0.00, 4.90),  # Open cove bay
]


def river_query(x, z):
    best_d = 1e9
    best_wy = 0.0
    best_w = 1.0
    best_t = 0.0
    n = len(RIVER_POINTS)
    for i in range(n - 1):
        ax, az, awy, aw = RIVER_POINTS[i]
        bx, bz, bwy, bw = RIVER_POINTS[i + 1]
        abx, abz = bx - ax, bz - az
        ab2 = abx * abx + abz * abz + 1e-9
        u = max(0.0, min(1.0, ((x - ax) * abx + (z - az) * abz) / ab2))
        px = ax + u * abx
        pz = az + u * abz
        d = math.hypot(x - px, z - pz)
        if d < best_d:
            best_d = d
            best_wy = awy + u * (bwy - awy)
            best_w = aw + u * (bw - aw)
            best_t = (i + u) / (n - 1)
    return best_d, best_wy, best_w, best_t


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0 + 1e-9)))
    return t * t * (3.0 - 2.0 * t)


def fbm2(x, z, octaves=4, lac=2.05, gain=0.5):
    amp = 1.0
    freq = 1.0
    total = 0.0
    norm = 0.0
    for _ in range(octaves):
        total += amp * noise.noise(Vector((x * freq, z * freq, 3.17)))
        norm += amp
        amp *= gain
        freq *= lac
    return total / norm


def raw_elevation(x, z):
    north_factor = smoothstep(7.0, -13.5, z)
    h = 0.68 + north_factor * 3.0

    # Northern Alpine Ridge
    alpine_mask = smoothstep(-5.5, -11.5, z)
    ridge_wave = abs(math.sin(x * 0.24 + 0.6)) * 1.35 + (0.5 + 0.5 * fbm2(x * 0.14 + 4.1, z * 0.14, 4)) * 3.4
    tarn_pass = 1.0 - 0.65 * math.exp(-((x + 2.0) ** 2) / 14.0)
    h += alpine_mask * (1.75 + ridge_wave * tarn_pass)

    # Western Highland Plateau
    west_plat = smoothstep(-1.5, -6.0, x) * smoothstep(4.5, -2.5, z) * smoothstep(-12.0, -7.0, z)
    h += west_plat * 2.05

    # Eastern Sunlit Terraced Hills
    east_hill = smoothstep(1.2, 6.5, x) * smoothstep(10.0, 2.0, z) * smoothstep(-10.0, -4.0, z)
    h += east_hill * (1.50 + 0.70 * fbm2(x * 0.12 - 2.0, z * 0.12 + 1.0, 3))

    # Central Waterfall Escarpment Drop
    escarp = smoothstep(-3.3, -5.7, z)
    h += escarp * 2.30

    # Hero South-Facing Grapevine Terrace Knoll near (x=2.7, z=0.2)
    vine_knoll = math.exp(-((x - 2.9) ** 2 / 7.2 + (z - 0.1) ** 2 / 5.5))
    h += vine_knoll * 1.35

    # Hero Gold-Ore Slate Bluff near (x=-2.4, z=-0.6)
    ore_bluff = math.exp(-((x + 2.7) ** 2 / 6.2 + (z + 0.7) ** 2 / 5.2))
    h += ore_bluff * 1.65

    # Rolling South-East Headland
    se_head = smoothstep(1.0, 8.0, x) * smoothstep(2.0, 8.5, z)
    h += se_head * 1.55

    # Southern Coastal Cove Basin
    cove_dist = math.hypot((x + 4.8) * 0.85, (z - 9.8) * 1.05)
    cove_carve = 1.0 - smoothstep(2.2, 7.8, cove_dist)
    h -= cove_carve * 2.65

    # Gentle organic undulations
    h += fbm2(x * 0.09 + 1.3, z * 0.09 - 0.7, 4) * 0.58

    # Carve smooth river channel & waterfall plunge pool
    rd, wy, rw, rt = river_query(x, z)
    if rd < rw * 2.4:
        bank_t = smoothstep(rw * 0.55, rw * 2.15, rd)
        bed_depth = 0.58 if rt < 0.72 else 0.92
        target_bed = wy - bed_depth
        h = target_bed * (1.0 - bank_t) + h * bank_t

    return h


def stepped_contour_elevation(x, z):
    """Precision CNC-carved topographic relief terraces every 0.45 m with smooth micro-bevel."""
    h = raw_elevation(x, z)
    s = h / STEP_H
    fl = math.floor(s)
    frac = s - fl
    # Smooth micro-bevel riser (concentrated in 0.65..0.96 so mesh triangles stay clean!)
    bevel = smoothstep(0.66, 0.96, frac)
    stepped = (fl + bevel * 0.84 + frac * 0.16) * STEP_H
    return stepped, h, bevel


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def finalize_mesh_vcol(mesh):
    """Ensure Blender 5.3.1 marks the vertex color attribute active for glTF export."""
    if len(mesh.color_attributes) > 0:
        mesh.color_attributes.active_color_index = 0
        mesh.color_attributes.render_color_index = 0


def export_glb(filepath, objects):
    for obj in objects:
        if obj.type == 'MESH':
            finalize_mesh_vcol(obj.data)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        export_format='GLB',
        use_selection=True,
        export_apply=True,
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_vertex_color='ACTIVE',
        export_all_vertex_colors=True,
        export_materials='EXPORT',
    )


def make_pbr_mat(name, base_color, roughness=0.75, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


def make_vcol_mat(name, roughness=0.78, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "Col"
    nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


# ---------------------------------------------------------------------------
# 1. Stepped 5x5 Hex Topographic Relief Terrain + Clean Hex-Snapped Museum Plinth
# ---------------------------------------------------------------------------
def build_terrain_and_plinth():
    print("[Ansatz C Pass 2] Building hex-snapped 5x5 topographic relief & museum plinth...")
    clear_scene()

    nx, nz = 340, 310
    min_x, max_x = -18.8, 18.8
    min_z, max_z = -16.8, 16.8

    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")
    uv_layer = bm.loops.layers.uv.new("UVMap")

    grid_verts = [[None] * nx for _ in range(nz)]
    grid_meta = [[None] * nx for _ in range(nz)]

    for iz in range(nz):
        z = min_z + (iz / (nz - 1)) * (max_z - min_z)
        for ix in range(nx):
            x = min_x + (ix / (nx - 1)) * (max_x - min_x)
            sd = dist_to_5x5_hex_union(x, z)
            if sd <= 0.11:
                sx, sz = (snap_to_hex_boundary(x, z) if sd > -0.10 else (x, z))
                y, raw_h, bevel = stepped_contour_elevation(sx, sz)
                v = bm.verts.new((sx, -sz, y))
                grid_verts[iz][ix] = v
                rd, wy, rw, rt = river_query(sx, sz)
                wet = 1.0 - smoothstep(rw * 0.72, rw * 1.55, rd)
                if y < SEA_LEVEL + 0.28:
                    wet = max(wet, 1.0 - smoothstep(-0.2, 0.32, y))
                snow = smoothstep(5.5, 6.7, y)
                grid_meta[iz][ix] = (wet, snow, bevel)

    bm.verts.ensure_lookup_table()

    for iz in range(nz - 1):
        for ix in range(nx - 1):
            v00 = grid_verts[iz][ix]
            v10 = grid_verts[iz][ix + 1]
            v11 = grid_verts[iz + 1][ix + 1]
            v01 = grid_verts[iz + 1][ix]
            if v00 and v10 and v11 and v01:
                f = bm.faces.new((v00, v01, v11, v10))
                f.smooth = True
                corners = [(iz, ix), (iz + 1, ix), (iz + 1, ix + 1), (iz, ix + 1)]
                for loop, (cz_i, cx_i) in zip(f.loops, corners):
                    wet, snow, bevel = grid_meta[cz_i][cx_i]
                    loop[vcol_layer] = (wet, snow, bevel, 1.0)
                    loop[uv_layer].uv = (cx_i / nx * 16.0, cz_i / nz * 16.0)

    # Clean dark-slate museum cut-edge skirt along snapped hex boundary
    SKIRT_BOTTOM = -1.65
    boundary_edges = [e for e in bm.edges if e.is_boundary]
    skirt_bm = bmesh.new()
    skirt_uv = skirt_bm.loops.layers.uv.new("UVMap")
    for e in boundary_edges:
        v1, v2 = e.verts[0].co, e.verts[1].co
        a = skirt_bm.verts.new(v1)
        b = skirt_bm.verts.new(v2)
        c = skirt_bm.verts.new((v2.x, v2.y, SKIRT_BOTTOM))
        d = skirt_bm.verts.new((v1.x, v1.y, SKIRT_BOTTOM))
        f = skirt_bm.faces.new((a, b, c, d))
        f.smooth = True
        for loop in f.loops:
            loop[skirt_uv].uv = (0.5, 0.5)
    bmesh.ops.recalc_face_normals(skirt_bm, faces=skirt_bm.faces)

    mesh = bpy.data.meshes.new("TerrainRelief5x5")
    bm.to_mesh(mesh)
    bm.free()
    terrain_obj = bpy.data.objects.new("TerrainRelief5x5", mesh)
    bpy.context.collection.objects.link(terrain_obj)
    terrain_obj.data.materials.append(make_vcol_mat("Mat_TactileReliefTerrain", roughness=0.86, metallic=0.0))

    skirt_mesh = bpy.data.meshes.new("DioramaCutEdge")
    skirt_bm.to_mesh(skirt_mesh)
    skirt_bm.free()
    skirt_obj = bpy.data.objects.new("DioramaCutEdge", skirt_mesh)
    bpy.context.collection.objects.link(skirt_obj)
    skirt_obj.data.materials.append(make_pbr_mat("Mat_DioramaSlateCutEdge", (0.12, 0.115, 0.11), roughness=0.62, metallic=0.06))

    # Heirloom Chamfered Walnut & Brushed-Brass Museum Display Plinth
    plinth_objs = []
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, SKIRT_BOTTOM - 0.58))
    walnut = bpy.context.active_object
    walnut.name = "MuseumWalnutPlinth"
    walnut.scale = (40.2, 36.2, 1.20)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.bevel(offset=0.30, segments=3, affect='EDGES')
    bpy.ops.object.mode_set(mode='OBJECT')
    walnut.data.materials.append(make_pbr_mat("Mat_MuseumWalnut", (0.15, 0.088, 0.048), roughness=0.34, metallic=0.02))
    plinth_objs.append(walnut)

    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, SKIRT_BOTTOM - 0.04))
    brass = bpy.context.active_object
    brass.name = "MuseumBrassTrim"
    brass.scale = (39.2, 35.2, 0.12)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.bevel(offset=0.04, segments=2, affect='EDGES')
    bpy.ops.object.mode_set(mode='OBJECT')
    brass.data.materials.append(make_pbr_mat("Mat_MuseumBrushedBrass", (0.78, 0.62, 0.28), roughness=0.25, metallic=0.90))
    plinth_objs.append(brass)

    export_glb(os.path.join(ASSETS_DIR, "terrain_relief_5x5.glb"), [terrain_obj, skirt_obj] + plinth_objs)


# ---------------------------------------------------------------------------
# 2. Crystal Glass-Resin Water
# ---------------------------------------------------------------------------
def build_resin_water():
    print("[Ansatz C Pass 2] Building crystal glass-resin river, waterfall & coastal cove...")
    clear_scene()

    nx, nz = 240, 220
    min_x, max_x = -18.8, 18.8
    min_z, max_z = -16.8, 16.8

    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")
    uv_layer = bm.loops.layers.uv.new("UVMap")

    grid_verts = [[None] * nx for _ in range(nz)]
    grid_meta = [[None] * nx for _ in range(nz)]

    for iz in range(nz):
        z = min_z + (iz / (nz - 1)) * (max_z - min_z)
        for ix in range(nx):
            x = min_x + (ix / (nx - 1)) * (max_x - min_x)
            sd = dist_to_5x5_hex_union(x, z)
            if sd > 0.06:
                continue
            sx, sz = (snap_to_hex_boundary(x, z) if sd > -0.08 else (x, z))
            terr_y, _, _ = stepped_contour_elevation(sx, sz)
            rd, wy, rw, rt = river_query(sx, sz)
            in_river = rd < rw * 1.45
            in_cove = (terr_y < SEA_LEVEL + 0.16) and (sz > 3.0)
            if not (in_river or in_cove):
                continue

            water_y = max(wy, SEA_LEVEL + 0.04) if (in_river and in_cove) else (wy if in_river else SEA_LEVEL + 0.04)
            is_waterfall = (rt > 0.17 and rt < 0.42)
            ripple = 0.012 * math.sin(sx * 4.2 + sz * 5.6) * math.cos(sz * 4.4 - sx * 2.5)
            foam = 0.0
            if is_waterfall:
                ripple += 0.038 * abs(math.sin(sz * 11.0 + sx * 3.5))
                foam = 0.82
            depth = max(0.0, water_y - terr_y)
            if depth < 0.12:
                foam = max(foam, (1.0 - depth / 0.12) * 0.45)

            v = bm.verts.new((sx, -sz, water_y + ripple))
            grid_verts[iz][ix] = v
            grid_meta[iz][ix] = (min(1.0, depth / 1.4), min(1.0, foam), 1.0 if is_waterfall else 0.0)

    for iz in range(nz - 1):
        for ix in range(nx - 1):
            v00 = grid_verts[iz][ix]
            v10 = grid_verts[iz][ix + 1]
            v11 = grid_verts[iz + 1][ix + 1]
            v01 = grid_verts[iz + 1][ix]
            if v00 and v10 and v11 and v01:
                f = bm.faces.new((v00, v01, v11, v10))
                f.smooth = True
                corners = [(iz, ix), (iz + 1, ix), (iz + 1, ix + 1), (iz, ix + 1)]
                for loop, (cz_i, cx_i) in zip(f.loops, corners):
                    d_norm, foam, wf = grid_meta[cz_i][cx_i]
                    loop[vcol_layer] = (d_norm, foam, wf, 1.0)
                    loop[uv_layer].uv = (cx_i / nx * 12.0, cz_i / nz * 12.0)

    mesh = bpy.data.meshes.new("ResinWater5x5")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("ResinWater5x5", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat("Mat_GlassResinWater", roughness=0.055, metallic=0.02))
    export_glb(os.path.join(ASSETS_DIR, "resin_water_5x5.glb"), [obj])


# ---------------------------------------------------------------------------
# 3. Sculpted Carved Stratified Slate Mountains (Dual-Material Slate + Alabaster Snow)
# ---------------------------------------------------------------------------
def build_stratified_mountain(filename, seed=1, peak_h=3.8, base_r=2.3, twin=False):
    clear_scene()
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    layers = 18
    segs = 24
    rings = []
    for li in range(layers + 1):
        t = li / layers
        # Crisp carved horizontal strata terraces!
        z = t * peak_h
        step_ledge = 0.11 * (1.0 if (li % 2 == 0) else -0.35) * (1.0 - t * 0.7)
        r_base = max(0.06, base_r * ((1.0 - t) ** 0.72) + step_ledge)
        if li == layers:
            r_base = 0.10
        ring = []
        for si in range(segs):
            ang = (si / segs) * 2.0 * math.pi
            ridge = 1.0 + 0.22 * math.cos(ang * 5.0 + seed) + 0.14 * math.sin(ang * 3.0 - t * 1.8)
            if twin:
                ridge += 0.20 * math.cos(ang * 2.0 + 0.6)
            nval = noise.noise(Vector((math.cos(ang) * 1.5 + seed, math.sin(ang) * 1.5, t * 2.8)))
            r = max(0.05, r_base * ridge * (0.86 + 0.24 * nval))
            tilt_x = t * 0.30 * math.cos(seed)
            tilt_y = t * 0.22 * math.sin(seed)
            ring.append(bm.verts.new((math.cos(ang) * r + tilt_x, math.sin(ang) * r + tilt_y, z)))
        rings.append(ring)

    for li in range(layers):
        r0, r1 = rings[li], rings[li + 1]
        for si in range(segs):
            sn = (si + 1) % segs
            f = bm.faces.new((r0[si], r0[sn], r1[sn], r1[si]))
            f.smooth = False
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Rich carved slate vertex colors + snow cap
    for f in bm.faces:
        nz_val = f.normal.z
        for loop in f.loops:
            vz = loop.vert.co.z
            t = vz / max(peak_h, 0.01)
            band = 0.5 + 0.5 * math.sin(vz * 11.0)
            slate = Vector((0.20, 0.22, 0.26)) * (0.90 + 0.15 * band)
            if t < 0.42:
                slate = slate.lerp(Vector((0.34, 0.30, 0.24)), 0.48 * (1.0 - t / 0.42))
            snow_w = smoothstep(0.64, 0.84, t + nz_val * 0.14)
            alabaster = Vector((0.88, 0.87, 0.83))
            col = slate.lerp(alabaster, snow_w)
            loop[vcol_layer] = (col.x, col.y, col.z, 1.0)

    mesh = bpy.data.meshes.new(filename)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(filename, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat(f"Mat_{filename}", roughness=0.70, metallic=0.05))
    export_glb(os.path.join(ASSETS_DIR, filename), [obj])


# ---------------------------------------------------------------------------
# 4. Heirloom Miniature Trees (Walnut Trunks + Velvety Flocked-Moss Crowns)
# ---------------------------------------------------------------------------
def add_sculpted_foliage_puff(bm, vcol_layer, center, radius, base_col, dark_col, hi_col, seed):
    ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=radius)
    verts = ret["verts"]
    for v in verts:
        p = v.co
        d1 = noise.noise(Vector((p.x * 3.1 + seed, p.y * 3.1, p.z * 3.1)))
        d2 = noise.noise(Vector((p.x * 7.2 - seed, p.y * 7.2, p.z * 7.2)))
        scale = 1.0 + 0.26 * d1 + 0.14 * d2
        v.co = Vector((p.x * scale, p.y * scale, p.z * scale * (0.76 if p.z < 0 else 0.90))) + center
    vert_set = set(verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            f.smooth = True
            for loop in f.loops:
                rel = loop.vert.co - center
                up_t = max(0.0, min(1.0, (rel.z / max(radius, 0.01)) * 0.5 + 0.5))
                n_var = 0.5 + 0.5 * noise.noise(loop.vert.co * 4.0 + Vector((seed, 0, 0)))
                col = dark_col.lerp(base_col, smoothstep(0.12, 0.65, up_t))
                col = col.lerp(hi_col, smoothstep(0.55, 1.0, up_t) * (0.42 + 0.58 * n_var))
                loop[vcol_layer] = (col.x, col.y, col.z, 1.0)


def build_miniature_oak(filename, base_col, dark_col, hi_col, seed=10):
    clear_scene()
    rng = random.Random(seed)
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    trunk_h = 1.02
    segs = 8
    rings = []
    for i in range(7):
        t = i / 6.0
        z = t * trunk_h
        r = 0.15 * (1.0 - 0.55 * t) + (0.09 if i == 0 else 0.0)
        cx = 0.07 * math.sin(t * 3.1 + seed)
        cy = 0.06 * math.cos(t * 2.5 - seed)
        ring = []
        for si in range(segs):
            ang = (si / segs) * 2.0 * math.pi
            flute = 1.0 + (0.28 * math.cos(ang * 4.0) if i == 0 else 0.06 * math.sin(ang * 3.0))
            ring.append(bm.verts.new((cx + math.cos(ang) * r * flute, cy + math.sin(ang) * r * flute, z)))
        rings.append(ring)

    trunk_faces = []
    for i in range(6):
        r0, r1 = rings[i], rings[i + 1]
        for si in range(segs):
            sn = (si + 1) % segs
            f = bm.faces.new((r0[si], r0[sn], r1[sn], r1[si]))
            f.smooth = True
            trunk_faces.append(f)

    for bi in range(3):
        bang = (bi / 3.0) * 2.0 * math.pi + rng.uniform(-0.3, 0.3)
        tip = Vector((math.cos(bang) * 0.42, math.sin(bang) * 0.42, trunk_h + 0.36))
        p0 = Vector((0.0, 0.0, trunk_h * 0.78))
        for k in range(3):
            u0, u1 = k / 3.0, (k + 1) / 3.0
            c0 = p0.lerp(tip, u0)
            c1 = p0.lerp(tip, u1)
            rr0, rr1 = 0.062 * (1.0 - 0.55 * u0), 0.062 * (1.0 - 0.55 * u1)
            lr0 = [bm.verts.new(c0 + Vector((math.cos(a / 6.0 * 6.28318) * rr0, math.sin(a / 6.0 * 6.28318) * rr0, 0))) for a in range(6)]
            lr1 = [bm.verts.new(c1 + Vector((math.cos(a / 6.0 * 6.28318) * rr1, math.sin(a / 6.0 * 6.28318) * rr1, 0))) for a in range(6)]
            for si in range(6):
                sn = (si + 1) % 6
                f = bm.faces.new((lr0[si], lr0[sn], lr1[sn], lr1[si]))
                f.smooth = True
                trunk_faces.append(f)

    walnut_dark = Vector((0.15, 0.09, 0.05))
    walnut_light = Vector((0.28, 0.17, 0.10))
    for f in trunk_faces:
        for loop in f.loops:
            c = walnut_dark.lerp(walnut_light, min(1.0, loop.vert.co.z / 1.35))
            loop[vcol_layer] = (c.x, c.y, c.z, 1.0)

    # Richer 10-cluster miniature moss/foliage crown
    puff_specs = [
        (Vector((0.0, 0.0, trunk_h + 0.62)), 0.56),
        (Vector((0.38, 0.18, trunk_h + 0.42)), 0.42),
        (Vector((-0.36, 0.24, trunk_h + 0.44)), 0.41),
        (Vector((0.08, -0.38, trunk_h + 0.38)), 0.40),
        (Vector((-0.26, -0.26, trunk_h + 0.56)), 0.35),
        (Vector((0.28, -0.15, trunk_h + 0.72)), 0.33),
        (Vector((-0.12, 0.30, trunk_h + 0.76)), 0.31),
        (Vector((0.46, -0.10, trunk_h + 0.52)), 0.28),
        (Vector((-0.44, -0.05, trunk_h + 0.52)), 0.28),
        (Vector((0.02, 0.05, trunk_h + 0.92)), 0.26),
    ]
    for pi, (ctr, rad) in enumerate(puff_specs):
        add_sculpted_foliage_puff(bm, vcol_layer, ctr, rad, base_col, dark_col, hi_col, seed + pi * 7.3)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(filename)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(filename, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat(f"Mat_{filename}", roughness=0.88, metallic=0.0))
    export_glb(os.path.join(ASSETS_DIR, filename), [obj])


def build_miniature_pine(filename, seed=31):
    clear_scene()
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    segs = 7
    r_bot = [bm.verts.new((math.cos(i / segs * 6.28318) * 0.11, math.sin(i / segs * 6.28318) * 0.11, 0.0)) for i in range(segs)]
    r_top = [bm.verts.new((math.cos(i / segs * 6.28318) * 0.05, math.sin(i / segs * 6.28318) * 0.05, 0.72)) for i in range(segs)]
    for i in range(segs):
        inext = (i + 1) % segs
        f = bm.faces.new((r_bot[i], r_bot[inext], r_top[inext], r_top[i]))
        f.smooth = True
        for loop in f.loops:
            loop[vcol_layer] = (0.18, 0.11, 0.065, 1.0)

    dark_c = Vector((0.04, 0.13, 0.09))
    mid_c = Vector((0.08, 0.24, 0.14))
    tip_c = Vector((0.16, 0.35, 0.19))
    tiers = [
        (0.52, 0.70, 0.54),
        (0.92, 0.58, 0.50),
        (1.28, 0.46, 0.44),
        (1.62, 0.34, 0.38),
        (1.92, 0.21, 0.36),
    ]
    for ti, (z0, rad, h) in enumerate(tiers):
        bsegs = 14
        ring_base = []
        for si in range(bsegs):
            ang = (si / bsegs) * 2.0 * math.pi + ti * 0.45
            scallop = 1.0 + 0.24 * math.cos(ang * 7.0 + ti)
            droop = -0.09 * (0.5 + 0.5 * math.cos(ang * 7.0 + ti))
            ring_base.append(bm.verts.new((math.cos(ang) * rad * scallop, math.sin(ang) * rad * scallop, z0 + droop)))
        apex = bm.verts.new((0.0, 0.0, z0 + h))
        center_bot = bm.verts.new((0.0, 0.0, z0 + 0.06))
        for si in range(bsegs):
            sn = (si + 1) % bsegs
            f1 = bm.faces.new((ring_base[si], ring_base[sn], apex))
            f1.smooth = True
            for loop in f1.loops:
                c = tip_c if loop.vert == apex else mid_c
                loop[vcol_layer] = (c.x, c.y, c.z, 1.0)
            f2 = bm.faces.new((ring_base[sn], ring_base[si], center_bot))
            f2.smooth = True
            for loop in f2.loops:
                loop[vcol_layer] = (dark_c.x, dark_c.y, dark_c.z, 1.0)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(filename)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(filename, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat(f"Mat_{filename}", roughness=0.86, metallic=0.0))
    export_glb(os.path.join(ASSETS_DIR, filename), [obj])


# ---------------------------------------------------------------------------
# 5. Hero Close-up Props
# ---------------------------------------------------------------------------
def build_mossy_fallen_log():
    clear_scene()
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    length = 1.65
    segs_l = 12
    segs_r = 10
    rings = []
    for li in range(segs_l + 1):
        t = li / segs_l
        x = (t - 0.5) * length
        bend_y = 0.08 * math.sin(t * 4.0)
        r = 0.16 * (1.0 - 0.28 * t)
        ring = []
        for si in range(segs_r):
            ang = (si / segs_r) * 2.0 * math.pi
            bark = 1.0 + 0.13 * math.sin(ang * 5.0 + t * 8.0)
            ring.append(bm.verts.new((x, bend_y + math.cos(ang) * r * bark, 0.13 + math.sin(ang) * r * bark)))
        rings.append(ring)

    log_faces = []
    for li in range(segs_l):
        for si in range(segs_r):
            sn = (si + 1) % segs_r
            f = bm.faces.new((rings[li][si], rings[li + 1][si], rings[li + 1][sn], rings[li][sn]))
            f.smooth = True
            log_faces.append(f)
    log_faces.append(bm.faces.new(list(reversed(rings[0]))))
    log_faces.append(bm.faces.new(rings[-1]))

    bark_c = Vector((0.20, 0.13, 0.08))
    moss_c = Vector((0.16, 0.36, 0.14))
    for f in log_faces:
        up = max(0.0, f.normal.z)
        for loop in f.loops:
            c = bark_c.lerp(moss_c, smoothstep(0.42, 0.85, up) * 0.65)
            loop[vcol_layer] = (c.x, c.y, c.z, 1.0)

    for mx, mr in [(-0.42, 0.15), (-0.05, 0.18), (0.36, 0.13)]:
        add_sculpted_foliage_puff(
            bm, vcol_layer,
            Vector((mx, 0.03, 0.25)), mr,
            Vector((0.18, 0.42, 0.15)),
            Vector((0.08, 0.22, 0.08)),
            Vector((0.34, 0.56, 0.20)),
            seed=mx * 20.0
        )

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("MossyFallenLog")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("MossyFallenLog", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat("Mat_MossyLog", roughness=0.88, metallic=0.0))
    export_glb(os.path.join(ASSETS_DIR, "mossy_fallen_log.glb"), [obj])


def build_fern_clump():
    clear_scene()
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    fronds = 9
    c_base = Vector((0.08, 0.24, 0.09))
    c_tip = Vector((0.24, 0.48, 0.16))
    for fi in range(fronds):
        ang = (fi / fronds) * 2.0 * math.pi + (0.2 if fi % 2 else 0.0)
        flen = 0.42 if fi % 2 == 0 else 0.30
        arch_h = 0.22 if fi % 2 == 0 else 0.16
        dx, dy = math.cos(ang), math.sin(ang)
        px, py = -dy, dx
        prev_l, prev_r = None, None
        steps = 6
        for s in range(steps + 1):
            u = s / steps
            r_dist = u * flen
            z = math.sin(u * math.pi * 0.82) * arch_h + 0.02
            w = 0.095 * math.sin(u * math.pi) + 0.008
            vl = bm.verts.new((dx * r_dist + px * w, dy * r_dist + py * w, z))
            vr = bm.verts.new((dx * r_dist - px * w, dy * r_dist - py * w, z))
            if prev_l is not None:
                f = bm.faces.new((prev_l, prev_r, vr, vl))
                f.smooth = True
                col = c_base.lerp(c_tip, u)
                for loop in f.loops:
                    loop[vcol_layer] = (col.x, col.y, col.z, 1.0)
            prev_l, prev_r = vl, vr

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("FernClump")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("FernClump", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat("Mat_FernClump", roughness=0.78, metallic=0.0))
    export_glb(os.path.join(ASSETS_DIR, "fern_clump.glb"), [obj])


def build_wildflower_tuft():
    clear_scene()
    rng = random.Random(77)
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    blossom_colors = [
        Vector((0.96, 0.91, 0.72)),  # Warm ivory
        Vector((0.94, 0.68, 0.18)),  # Golden marigold
        Vector((0.68, 0.46, 0.78)),  # Wild lavender
    ]
    for i in range(11):
        ang = rng.uniform(0, 6.28318)
        dist = rng.uniform(0.03, 0.24)
        h = rng.uniform(0.14, 0.28)
        bx, by = math.cos(ang) * dist, math.sin(ang) * dist
        v0 = bm.verts.new((bx - 0.015, by, 0.0))
        v1 = bm.verts.new((bx + 0.015, by, 0.0))
        v2 = bm.verts.new((bx * 1.15, by * 1.15, h))
        f = bm.faces.new((v0, v1, v2))
        for loop in f.loops:
            loop[vcol_layer] = (0.14, 0.34, 0.11, 1.0)
        bc = blossom_colors[i % len(blossom_colors)]
        ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.042)
        for v in ret["verts"]:
            v.co += Vector((bx * 1.15, by * 1.15, h + 0.02))
        vset = set(ret["verts"])
        for bf in bm.faces:
            if all(v in vset for v in bf.verts):
                bf.smooth = True
                for loop in bf.loops:
                    loop[vcol_layer] = (bc.x, bc.y, bc.z, 1.0)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("WildflowerTuft")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("WildflowerTuft", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat("Mat_WildflowerTuft", roughness=0.72, metallic=0.0))
    export_glb(os.path.join(ASSETS_DIR, "wildflower_tuft.glb"), [obj])


def build_river_pebble_cluster():
    clear_scene()
    rng = random.Random(99)
    bm = bmesh.new()
    vcol_layer = bm.loops.layers.color.new("Col")

    pebble_pal = [
        Vector((0.26, 0.29, 0.33)),  # Wet blue-slate
        Vector((0.52, 0.47, 0.39)),  # Warm river limestone
        Vector((0.68, 0.64, 0.56)),  # Quartz pebble
        Vector((0.44, 0.34, 0.25)),  # Ochre sandstone
    ]
    for i in range(9):
        ang = (i / 9.0) * 6.28318 + rng.uniform(-0.2, 0.2)
        dist = rng.uniform(0.0, 0.38) if i > 0 else 0.0
        rx = rng.uniform(0.08, 0.17)
        ry = rng.uniform(0.07, 0.14)
        rz = rng.uniform(0.04, 0.08)
        ctr = Vector((math.cos(ang) * dist, math.sin(ang) * dist, rz * 0.65))
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
        col = pebble_pal[i % len(pebble_pal)] * rng.uniform(0.88, 1.10)
        rot = Euler((0, 0, rng.uniform(0, 6.28))).to_matrix()
        for v in ret["verts"]:
            p = Vector((v.co.x * rx, v.co.y * ry, v.co.z * rz))
            v.co = (rot @ p) + ctr
        vset = set(ret["verts"])
        for f in bm.faces:
            if all(v in vset for v in f.verts):
                f.smooth = True
                for loop in f.loops:
                    loop[vcol_layer] = (min(1.0, col.x), min(1.0, col.y), min(1.0, col.z), 1.0)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("RiverPebbleCluster")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("RiverPebbleCluster", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_vcol_mat("Mat_RiverPebbles", roughness=0.24, metallic=0.04))
    export_glb(os.path.join(ASSETS_DIR, "river_pebble_cluster.glb"), [obj])


def build_ore_gold_slate():
    clear_scene()
    rng = random.Random(2026)

    bm_rock = bmesh.new()
    vcol_r = bm_rock.loops.layers.color.new("Col")
    for idx, (ox, oy, oz, sx, sy, sz) in enumerate([
        (0.0, 0.0, 0.36, 0.72, 0.58, 0.54),
        (-0.42, 0.25, 0.22, 0.48, 0.42, 0.34),
        (0.38, -0.22, 0.26, 0.44, 0.48, 0.38),
    ]):
        ret = bmesh.ops.create_icosphere(bm_rock, subdivisions=2, radius=1.0)
        for v in ret["verts"]:
            p = v.co
            n = noise.noise(p * 2.2 + Vector((idx * 3.1, 0, 0)))
            v.co = Vector((p.x * sx * (1.0 + 0.22 * n) + ox, p.y * sy * (1.0 + 0.22 * n) + oy, max(0.0, p.z * sz * (1.0 + 0.2 * n) + oz)))
    for f in bm_rock.faces:
        f.smooth = False
        for loop in f.loops:
            c = 0.12 + 0.06 * (loop.vert.co.z / 0.9)
            loop[vcol_r] = (c * 0.90, c * 0.96, c * 1.08, 1.0)
    bmesh.ops.recalc_face_normals(bm_rock, faces=bm_rock.faces)
    m_rock = bpy.data.meshes.new("SlateHostRock")
    bm_rock.to_mesh(m_rock)
    bm_rock.free()
    obj_rock = bpy.data.objects.new("SlateHostRock", m_rock)
    bpy.context.collection.objects.link(obj_rock)
    obj_rock.data.materials.append(make_pbr_mat("Mat_DarkSlateOreHost", (0.14, 0.155, 0.185), roughness=0.52, metallic=0.10))

    bm_gold = bmesh.new()
    for i in range(28):
        ang = rng.uniform(0, 6.28318)
        dist = rng.uniform(0.28, 0.66)
        gx = math.cos(ang) * dist
        gy = math.sin(ang) * dist
        gz = rng.uniform(0.34, 0.78)
        c_rad = rng.uniform(0.075, 0.145)
        c_h = rng.uniform(0.24, 0.46)
        # Tilt crystals boldly outward from rock surface so they gleam across the front dark-slate facets!
        out_pitch = rng.uniform(0.45, 1.15)
        rot = Euler((out_pitch * math.sin(ang), out_pitch * math.cos(ang), ang)).to_matrix()
        r0 = [bm_gold.verts.new((rot @ Vector((math.cos(k / 6.0 * 6.28318) * c_rad, math.sin(k / 6.0 * 6.28318) * c_rad, -0.06))) + Vector((gx, gy, gz))) for k in range(6)]
        r1 = [bm_gold.verts.new((rot @ Vector((math.cos(k / 6.0 * 6.28318) * c_rad * 0.82, math.sin(k / 6.0 * 6.28318) * c_rad * 0.82, c_h * 0.70))) + Vector((gx, gy, gz))) for k in range(6)]
        tip = bm_gold.verts.new((rot @ Vector((0, 0, c_h))) + Vector((gx, gy, gz)))
        for k in range(6):
            kn = (k + 1) % 6
            bm_gold.faces.new((r0[k], r0[kn], r1[kn], r1[k])).smooth = False
            bm_gold.faces.new((r1[k], r1[kn], tip)).smooth = False

    bmesh.ops.recalc_face_normals(bm_gold, faces=bm_gold.faces)
    m_gold = bpy.data.meshes.new("BrushedGoldCrystals")
    bm_gold.to_mesh(m_gold)
    bm_gold.free()
    obj_gold = bpy.data.objects.new("BrushedGoldCrystals", m_gold)
    bpy.context.collection.objects.link(obj_gold)
    obj_gold.data.materials.append(make_pbr_mat("Mat_BrushedGoldOre", (0.96, 0.74, 0.18), roughness=0.16, metallic=0.98))

    export_glb(os.path.join(ASSETS_DIR, "ore_gold_slate.glb"), [obj_rock, obj_gold])


def build_wild_grapevine_terrace():
    """Signature 4X Resource #2: Gnarled woody wild vines, layered olive leaf rosettes & burgundy grape clusters!"""
    clear_scene()
    rng = random.Random(1884)

    bm_wood = bmesh.new()
    bm_leaves = bmesh.new()
    bm_grapes = bmesh.new()

    stock_positions = [
        Vector((-0.55, 0.08, 0.0)),
        Vector(( 0.00, -0.06, 0.0)),
        Vector(( 0.55, 0.10, 0.0)),
    ]
    for si, sp in enumerate(stock_positions):
        # Gnarled woody vine stock + arched runner branches
        segs = 6
        prev = None
        for k in range(6):
            u = k / 5.0
            r = 0.062 * (1.0 - 0.52 * u)
            cx = sp.x + 0.09 * math.sin(u * 4.5 + si)
            cy = sp.y + 0.07 * math.cos(u * 3.8)
            cz = u * 0.56
            ring = [bm_wood.verts.new((cx + math.cos(a / segs * 6.28318) * r, cy + math.sin(a / segs * 6.28318) * r, cz)) for a in range(segs)]
            if prev:
                for a in range(segs):
                    an = (a + 1) % segs
                    bm_wood.faces.new((prev[a], prev[an], ring[an], ring[a])).smooth = True
            prev = ring

        # Sculpted faceted olive-green vine leaf rosettes (26 lush leaves per stock)
        for li in range(26):
            ang = (li / 26.0) * 6.28318 + si * 0.7
            rad = rng.uniform(0.08, 0.36)
            lz = rng.uniform(0.32, 0.68)
            lctr = sp + Vector((math.cos(ang) * rad, math.sin(ang) * rad, lz))
            rot = Euler((rng.uniform(-0.7, 0.7), rng.uniform(-0.7, 0.7), ang)).to_matrix()
            lw = rng.uniform(0.08, 0.14)
            ll = rng.uniform(0.11, 0.18)
            v0 = bm_leaves.verts.new(lctr + rot @ Vector((0, -ll * 0.5, 0)))
            v1 = bm_leaves.verts.new(lctr + rot @ Vector((lw, 0, 0.02)))
            v2 = bm_leaves.verts.new(lctr + rot @ Vector((0, ll * 0.7, -0.02)))
            v3 = bm_leaves.verts.new(lctr + rot @ Vector((-lw, 0, 0.02)))
            bm_leaves.faces.new((v0, v1, v2, v3)).smooth = False

        # Hanging clusters of glossy deep-burgundy wild grapes
        for gi in range(5):
            ang = (gi / 5.0) * 6.28318 + 0.3 + si
            gbase = sp + Vector((math.cos(ang) * 0.22, math.sin(ang) * 0.20, 0.38))
            for bi in range(8):
                t = bi / 7.0
                spread = 0.048 * (1.0 - 0.55 * t)
                boff = Vector((rng.uniform(-spread, spread), rng.uniform(-spread, spread), -bi * 0.020))
                ret = bmesh.ops.create_icosphere(bm_grapes, subdivisions=1, radius=0.030)
                for v in ret["verts"]:
                    v.co += gbase + boff

    bmesh.ops.recalc_face_normals(bm_wood, faces=bm_wood.faces)
    m_wood = bpy.data.meshes.new("GrapevineWood")
    bm_wood.to_mesh(m_wood)
    bm_wood.free()
    obj_wood = bpy.data.objects.new("GrapevineWood", m_wood)
    bpy.context.collection.objects.link(obj_wood)
    obj_wood.data.materials.append(make_pbr_mat("Mat_GrapevineWood", (0.14, 0.08, 0.045), roughness=0.84, metallic=0.0))

    bmesh.ops.recalc_face_normals(bm_leaves, faces=bm_leaves.faces)
    m_leaves = bpy.data.meshes.new("GrapevineOliveLeaves")
    bm_leaves.to_mesh(m_leaves)
    bm_leaves.free()
    obj_leaves = bpy.data.objects.new("GrapevineOliveLeaves", m_leaves)
    bpy.context.collection.objects.link(obj_leaves)
    obj_leaves.data.materials.append(make_pbr_mat("Mat_OliveVineLeaves", (0.12, 0.21, 0.055), roughness=0.68, metallic=0.0))

    bmesh.ops.recalc_face_normals(bm_grapes, faces=bm_grapes.faces)
    for f in bm_grapes.faces:
        f.smooth = True
    m_grapes = bpy.data.meshes.new("BurgundyGrapeClusters")
    bm_grapes.to_mesh(m_grapes)
    bm_grapes.free()
    obj_grapes = bpy.data.objects.new("BurgundyGrapeClusters", m_grapes)
    bpy.context.collection.objects.link(obj_grapes)
    obj_grapes.data.materials.append(make_pbr_mat("Mat_BurgundyGrapes", (0.28, 0.025, 0.085), roughness=0.18, metallic=0.04))

    export_glb(os.path.join(ASSETS_DIR, "wild_grapevine_terrace.glb"), [obj_wood, obj_leaves, obj_grapes])


# ---------------------------------------------------------------------------
# 6. Height-Sampled Placement Manifest (Denser Miniature Woods + Perfect 2m Close-Up!)
# ---------------------------------------------------------------------------
def build_placement_manifest():
    print("[Ansatz C Pass 2] Computing dense placement manifest...")
    rng = random.Random(314159)
    manifest = {
        "hex_radius": HEX_R,
        "step_height": STEP_H,
        "mountains_a": [],
        "mountains_b": [],
        "cliffs": [],
        "trees_oak_emerald": [],
        "trees_oak_olive": [],
        "trees_autumn_copper": [],
        "trees_pine_alpine": [],
        "ferns": [],
        "wildflowers": [],
        "pebbles": [],
        "hero_props": [],
    }

    def sample_y(x, z):
        y, _, _ = stepped_contour_elevation(x, z)
        return y

    mtn_a_coords = [
        (-11.8, -11.6, 1.35), (-6.8, -12.4, 1.52), (2.4, -12.0, 1.45),
        (8.6, -11.4, 1.40), (12.6, -9.8, 1.12), (-13.0, -7.2, 1.02),
    ]
    for mx, mz, ms in mtn_a_coords:
        manifest["mountains_a"].append({"pos": [mx, sample_y(mx, mz) - 0.35, mz], "rot_y": rng.uniform(0, 6.283), "scale": ms})

    mtn_b_coords = [
        (-9.4, -10.0, 1.15), (-4.2, -10.6, 1.10), (5.5, -10.3, 1.25),
        (10.4, -8.0, 1.06), (-11.0, -4.5, 0.90),
    ]
    for mx, mz, ms in mtn_b_coords:
        manifest["mountains_b"].append({"pos": [mx, sample_y(mx, mz) - 0.35, mz], "rot_y": rng.uniform(0, 6.283), "scale": ms})

    cliff_coords = [
        (-2.6, -5.2, 0.84), (1.8, -4.8, 0.80), (-5.8, -4.6, 0.76),
        (5.4, -4.4, 0.74), (-8.5, -1.8, 0.72), (9.8, 7.6, 0.74),
    ]
    for cx, cz, cs in cliff_coords:
        manifest["cliffs"].append({"pos": [cx, sample_y(cx, cz) - 0.25, cz], "rot_y": rng.uniform(0, 6.283), "scale": cs})

    # Hero Props — Precisely seated on carved terraces for Wide, Mid, and 2-Meter Macro Close-Up!
    hero_specs = [
        # Upper cliff terrace Brushed-Gold & Dark-Slate Ore Outcrop
        ("ore_gold_slate.glb", -6.2, -3.1, 0.4, 1.45, -0.14),
        # Hero river-bend Brushed-Gold & Dark-Slate Ore Outcrop (firmly embedded on left bluff!)
        ("ore_gold_slate.glb", -1.65, -0.35, 0.85, 0.96, -0.22),
        # Hero Wild Grapevine Terrace on sunlit east bank contour terrace
        ("wild_grapevine_terrace.glb", 1.95, -0.20, -0.35, 0.95, -0.08),
        ("wild_grapevine_terrace.glb", 2.95,  0.45, -0.55, 1.02, -0.08),
        ("wild_grapevine_terrace.glb", 2.45,  1.25, -0.25, 0.90, -0.08),
        # Hero Mossy Fallen Log cleanly seated on foreground-right sunlit meadow terrace!
        ("mossy_fallen_log.glb", 1.65, 1.45, 0.52, 0.72, -0.04),
        ("mossy_fallen_log.glb", -2.4, 2.3, -0.45, 0.85, -0.04),
    ]
    for asset, hx, hz, hrot, hs, y_off in hero_specs:
        manifest["hero_props"].append({
            "asset": asset,
            "pos": [hx, sample_y(hx, hz) + y_off, hz],
            "rot_y": hrot,
            "scale": hs
        })

    # Hero-framing miniature trees around the 2m close-up valley
    hero_trees = [
        ("trees_oak_emerald",   2.35, -1.65, 0.86),
        ("trees_autumn_copper", 3.10, -1.25, 0.82),
        ("trees_oak_olive",    -2.25,  0.75, 0.84),
        ("trees_oak_emerald",  -2.65, -1.85, 0.90),
        ("trees_autumn_copper", 2.95,  2.30, 0.84),
    ]
    for cat, tx, tz, ts in hero_trees:
        manifest[cat].append({"pos": [tx, sample_y(tx, tz) - 0.05, tz], "rot_y": rng.uniform(0, 6.283), "scale": ts})

    # Lush heirloom miniature woodland clusters (~140 trees)
    placed_trees = [(tx, tz) for _, tx, tz, _ in hero_trees]
    for _ in range(2200):
        tx = rng.uniform(-16.2, 16.2)
        tz = rng.uniform(-12.5, 12.2)
        if dist_to_5x5_hex_union(tx, tz) > -0.65:
            continue
        ty = sample_y(tx, tz)
        if ty < 0.55 or ty > 5.2:
            continue
        rd, wy, rw, _ = river_query(tx, tz)
        if rd < rw * 1.40:
            continue
        # Keep 2m hero camera sightline & hero gold/grapevines open
        if math.hypot(tx - 0.8, tz - 0.8) < 2.2:
            continue
        if math.hypot(tx + 1.45, tz + 0.35) < 1.25:
            continue
        if math.hypot(tx - 2.4, tz - 0.3) < 1.50:
            continue
        grove = fbm2(tx * 0.16 + 7.2, tz * 0.16 - 3.1, 2)
        if grove < -0.18:
            continue
        if any(math.hypot(tx - ox, tz - oz) < 0.95 for ox, oz in placed_trees):
            continue
        placed_trees.append((tx, tz))

        if ty > 3.05 or tz < -5.8:
            cat = "trees_pine_alpine"
            sc = rng.uniform(0.72, 1.16)
        else:
            roll = rng.random()
            if roll < 0.44:
                cat = "trees_oak_emerald"
            elif roll < 0.74:
                cat = "trees_oak_olive"
            else:
                cat = "trees_autumn_copper"
            sc = rng.uniform(0.65, 1.08)

        manifest[cat].append({"pos": [tx, ty - 0.05, tz], "rot_y": rng.uniform(0, 6.283), "scale": sc})

    # Ferns & Wildflowers
    for _ in range(520):
        if rng.random() < 0.38:
            fx = rng.uniform(-3.0, 4.0)
            fz = rng.uniform(-2.0, 3.0)
        else:
            fx = rng.uniform(-14.5, 14.5)
            fz = rng.uniform(-6.5, 11.0)
        if dist_to_5x5_hex_union(fx, fz) > -0.5:
            continue
        fy = sample_y(fx, fz)
        if fy < 0.55 or fy > 3.6:
            continue
        rd, wy, rw, _ = river_query(fx, fz)
        if rd < rw * 0.92:
            continue
        cat = "ferns" if rng.random() < 0.56 else "wildflowers"
        manifest[cat].append({"pos": [fx, fy - 0.02, fz], "rot_y": rng.uniform(0, 6.283), "scale": rng.uniform(0.55, 1.02)})

    # Smooth River Pebbles (submerged in riverbed & along banks)
    for _ in range(300):
        seg_i = rng.randint(2, len(RIVER_POINTS) - 2)
        ax, az, awy, aw = RIVER_POINTS[seg_i]
        bx, bz, bwy, bw = RIVER_POINTS[seg_i + 1]
        u = rng.random()
        px = ax + u * (bx - ax) + rng.uniform(-1.0, 1.0) * (aw * 1.10)
        pz = az + u * (bz - az) + rng.uniform(-1.0, 1.0) * (aw * 1.10)
        if dist_to_5x5_hex_union(px, pz) > -0.4:
            continue
        py = sample_y(px, pz)
        manifest["pebbles"].append({"pos": [px, py - 0.02, pz], "rot_y": rng.uniform(0, 6.283), "scale": rng.uniform(0.45, 0.95)})

    # Extra hero pebbles right in the 2-meter close-up river bend!
    for px, pz, ps in [
        (0.35, 0.45, 0.92), (0.75, 0.20, 0.80), (-0.15, 0.85, 0.96),
        (0.20, -0.25, 0.84), (0.95, 0.90, 0.76), (-0.50, 0.25, 0.88),
        (0.55, 1.25, 0.82), (0.05, 1.45, 0.78), (-0.25, -0.55, 0.85),
    ]:
        manifest["pebbles"].append({"pos": [px, sample_y(px, pz) - 0.02, pz], "rot_y": rng.uniform(0, 6.283), "scale": ps})

    manifest_path = os.path.join(ASSETS_DIR, "placement_manifest.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    for k, v in manifest.items():
        if isinstance(v, list):
            print(f"   - {k}: {len(v)} instances")


def main():
    build_terrain_and_plinth()
    build_resin_water()
    build_stratified_mountain("mountain_slate_peak_a.glb", seed=11, peak_h=4.1, base_r=2.35, twin=False)
    build_stratified_mountain("mountain_slate_peak_b.glb", seed=23, peak_h=3.5, base_r=2.05, twin=True)
    build_stratified_mountain("cliff_escarpment.glb", seed=37, peak_h=2.0, base_r=1.80, twin=False)
    build_miniature_oak(
        "tree_oak_emerald.glb",
        base_col=Vector((0.10, 0.32, 0.14)),
        dark_col=Vector((0.04, 0.14, 0.07)),
        hi_col=Vector((0.22, 0.46, 0.19)),
        seed=101,
    )
    build_miniature_oak(
        "tree_oak_olive.glb",
        base_col=Vector((0.26, 0.36, 0.13)),
        dark_col=Vector((0.12, 0.18, 0.07)),
        hi_col=Vector((0.42, 0.50, 0.20)),
        seed=202,
    )
    build_miniature_oak(
        "tree_autumn_copper.glb",
        base_col=Vector((0.62, 0.28, 0.09)),
        dark_col=Vector((0.30, 0.12, 0.05)),
        hi_col=Vector((0.86, 0.50, 0.14)),
        seed=303,
    )
    build_miniature_pine("tree_pine_alpine.glb", seed=404)
    build_mossy_fallen_log()
    build_fern_clump()
    build_wildflower_tuft()
    build_river_pebble_cluster()
    build_ore_gold_slate()
    build_wild_grapevine_terrace()
    build_placement_manifest()
    print("[Ansatz C Pass 2] ALL assets exported cleanly!")


if __name__ == "__main__":
    main()
