#!/usr/bin/env python3
"""
Civitas 3 — Micro-Sprint #6 Blender 5.3.1 AAA Resource & Biome Prop Authoring.
Reuses real PolyHaven photogrammetry scans (`namaqualand_boulder_02.glb`, `coast_rocks_01.glb`)
to author crisp PBR/photogrammetry 4X resources & biome props (ZERO clay blobs, ZERO buildings!):
  1. resource_marble_outcrop.glb      — Bright veined Carrara white marble outcrop
  2. resource_copper_iron_vein.glb    — Dark basalt rock with oxidized teal-copper & burnished iron veins
  3. resource_coral_reef.glb          — Vibrant staghorn/fan coral cluster on seafloor limestone
  4. prop_ice_floe.glb                — Faceted floating Arctic glacial ice floe
  5. prop_palm_tree.glb               — Curved tropical / desert-oasis palm tree with arching frond cards
"""

import math
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

ROOT = Path(r"C:\Repo\ahuelsmann\Civitas-wt\feat-civitas-3-12x12-slice\src\Civitas.Client.V3\hex_12x12_varA")
OUT_PH = ROOT / "godot" / "assets" / "meshes" / "polyhaven"
OUT_MESHES = ROOT / "godot" / "assets" / "meshes"


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_mesh_objects():
    return [o for o in bpy.context.scene.objects if o.type == "MESH"]


def count_tris(objs):
    total = 0
    for o in objs:
        for p in o.data.polygons:
            total += max(1, len(p.vertices) - 2)
    return total


def compute_world_bounds(objs):
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        for corner in o.bound_box:
            wc = o.matrix_world @ Vector(corner)
            mn.x = min(mn.x, wc.x); mn.y = min(mn.y, wc.y); mn.z = min(mn.z, wc.z)
            mx.x = max(mx.x, wc.x); mx.y = max(mx.y, wc.y); mx.z = max(mx.z, wc.z)
    return mn, mx


def apply_all_transforms_and_ground(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    if objs:
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mn, mx = compute_world_bounds(objs)
    shift = Vector((-0.5 * (mn.x + mx.x), -0.5 * (mn.y + mx.y), -mn.z))
    for o in objs:
        o.location += shift
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    if objs:
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return compute_world_bounds(objs)


def make_mat(name: str, rgba, roughness=0.5, metallic=0.0, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if emission is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_sharp_crystal_mesh(name: str, height: float, radius: float, sides: int = 6):
    bm = bmesh.new()
    base_verts = []
    mid_verts = []
    shoulder_z = height * 0.72
    for i in range(sides):
        a = (i / sides) * math.tau
        rj = radius * (0.86 + 0.28 * ((i * 5) % 3) / 2.0)
        base_verts.append(bm.verts.new((math.cos(a) * rj * 1.15, math.sin(a) * rj * 1.15, 0.0)))
        mid_verts.append(bm.verts.new((math.cos(a) * rj * 0.90, math.sin(a) * rj * 0.90, shoulder_z)))
    tip = bm.verts.new((0.0, 0.0, height))
    bm.verts.ensure_lookup_table()
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((base_verts[i], base_verts[j], mid_verts[j], mid_verts[i]))
        bm.faces.new((mid_verts[i], mid_verts[j], tip))
    bm.faces.new(list(reversed(base_verts)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = False
    return mesh


def export_clean_glb(obj, out_path: Path, jpeg_ok=True):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        use_selection=True,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        export_image_format="JPEG" if jpeg_ok else "AUTO",
        export_jpeg_quality=84,
        export_apply=True,
    )
    print(f"[MS6-ASSET] {out_path.name} | tris={count_tris([obj])} | {out_path.stat().st_size // 1024} KB")


# ---------------------------------------------------------------------------
# 1. White Carrara Marble Outcrop (resource_marble_outcrop.glb)
# ---------------------------------------------------------------------------
def build_marble_outcrop():
    clear_scene()
    boulder_glb = OUT_PH / "namaqualand_boulder_02.glb"
    bpy.ops.import_scene.gltf(filepath=str(boulder_glb))
    base_rock = get_mesh_objects()[0]
    mn, mx = compute_world_bounds([base_rock])
    sz = mx - mn
    sc = 1.45 / max(sz.x, sz.y, 0.01)

    mat_marble = make_mat("Mat_MarbleCarrara", (0.94, 0.94, 0.96, 1.0), roughness=0.32, metallic=0.04)
    mat_vein = make_mat("Mat_MarbleVein", (0.62, 0.66, 0.72, 1.0), roughness=0.40, metallic=0.02)

    objs = []
    # Main fractured Carrara marble slab cluster (3 stepped overlapping photogrammetry crags!)
    specs = [
        ((0.00, 0.00, -0.05), (sc * 1.05, sc * 0.88, sc * 1.25), (0.04, -0.08, 0.25)),
        ((0.58, 0.26, -0.06), (sc * 0.72, sc * 0.68, sc * 0.82), (-0.10, 0.12, 1.35)),
        ((-0.54, -0.20, -0.06), (sc * 0.78, sc * 0.64, sc * 0.90), (0.08, -0.10, 2.40)),
        ((0.12, -0.58, -0.05), (sc * 0.56, sc * 0.52, sc * 0.58), (-0.06, -0.08, 0.90)),
    ]
    for idx, (loc, scl, rot) in enumerate(specs):
        o = base_rock.copy()
        o.data = base_rock.data.copy()
        o.data.materials.clear()
        o.data.materials.append(mat_marble)
        bpy.context.collection.objects.link(o)
        o.location = Vector(loc)
        o.scale = scl
        o.rotation_euler = Euler(rot)
        objs.append(o)

    # Crisp angular cleaved marble fracture blocks & pale grey-blue calcite veins
    rng = random.Random(6001)
    for i in range(9):
        ang = (i / 9.0) * math.tau + rng.uniform(-0.2, 0.2)
        dist = rng.uniform(0.15, 0.65)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co.x *= rng.uniform(0.18, 0.36)
            v.co.y *= rng.uniform(0.05, 0.10)
            v.co.z *= rng.uniform(0.24, 0.52)
            # Slight angular geological cleave
            v.co.x += v.co.z * 0.18
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        m = bpy.data.meshes.new(f"MarbleVein_{i}")
        bm.to_mesh(m)
        bm.free()
        m.materials.append(mat_vein if i % 2 == 0 else mat_marble)
        vo = bpy.data.objects.new(f"MarbleVein_{i}", m)
        bpy.context.collection.objects.link(vo)
        vo.location = Vector((math.cos(ang) * dist, math.sin(ang) * dist, rng.uniform(0.25, 0.72)))
        vo.rotation_euler = Euler((rng.uniform(-0.35, 0.35), rng.uniform(-0.35, 0.35), ang + 0.4))
        objs.append(vo)

    # Ring of bright white marble scree chips around base
    for i in range(6):
        ang = (i / 6.0) * math.tau + rng.uniform(-0.25, 0.25)
        dist = rng.uniform(0.82, 1.15)
        o = base_rock.copy()
        o.data = base_rock.data.copy()
        o.data.materials.clear()
        o.data.materials.append(mat_marble)
        bpy.context.collection.objects.link(o)
        ssc = sc * rng.uniform(0.18, 0.28)
        o.scale = (ssc * 1.15, ssc * 0.92, ssc * 0.55)
        o.rotation_euler = Euler((0.0, 0.0, rng.uniform(0, math.tau)))
        o.location = Vector((math.cos(ang) * dist, math.sin(ang) * dist, -0.02))
        objs.append(o)

    bpy.data.objects.remove(base_rock, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    hero = bpy.context.view_layer.objects.active
    hero.name = "ResourceMarbleOutcrop"
    apply_all_transforms_and_ground([hero])
    mod = hero.modifiers.new(name="DecimateOpt", type="DECIMATE")
    mod.ratio = 0.18
    bpy.context.view_layer.objects.active = hero
    bpy.ops.object.modifier_apply(modifier=mod.name)
    export_clean_glb(hero, OUT_MESHES / "resource_marble_outcrop.glb")


# ---------------------------------------------------------------------------
# 2. Copper / Iron Ore Vein (resource_copper_iron_vein.glb)
# ---------------------------------------------------------------------------
def build_copper_iron_vein():
    clear_scene()
    boulder_glb = OUT_PH / "namaqualand_boulder_02.glb"
    bpy.ops.import_scene.gltf(filepath=str(boulder_glb))
    hero_rock = get_mesh_objects()[0]
    hero_rock.name = "OreBasaltHost"
    mn, mx = compute_world_bounds([hero_rock])
    sz = mx - mn
    sc = 1.50 / max(sz.x, sz.y, 0.01)
    hero_rock.scale = (sc, sc * 0.95, sc * 1.15)
    apply_all_transforms_and_ground([hero_rock])
    mn, mx = compute_world_bounds([hero_rock])
    sz = mx - mn

    # Dark basalt host tint material (Godot will preserve photogrammetry normal/roughness or override tint)
    mat_copper_patina = make_mat("Mat_CopperPatina", (0.16, 0.72, 0.58, 1.0), roughness=0.38, metallic=0.45,
                                 emission=(0.10, 0.55, 0.45), emission_strength=0.10)
    mat_copper_metal = make_mat("Mat_CopperBurnished", (0.86, 0.46, 0.22, 1.0), roughness=0.20, metallic=0.92,
                                emission=(0.80, 0.38, 0.16), emission_strength=0.12)
    mat_iron_metal = make_mat("Mat_IronOre", (0.48, 0.54, 0.62, 1.0), roughness=0.26, metallic=0.88)

    rng = random.Random(6002)
    objs = [hero_rock]

    # Sharp crystalline copper + iron ore clusters bursting from fissures
    clusters = [
        (0.06, 0.04, sz.z * 0.76, 0.10, -0.16, 0.3, 7, 1.02),
        (-0.36, 0.22, sz.z * 0.54, 0.46, 0.32, 1.1, 6, 0.86),
        (0.38, -0.20, sz.z * 0.50, -0.44, -0.42, 2.3, 6, 0.88),
        (0.20, 0.34, sz.z * 0.40, 0.56, -0.28, 0.8, 5, 0.74),
        (-0.24, -0.36, sz.z * 0.42, -0.50, 0.40, 3.6, 5, 0.78),
    ]
    for ci, (vx, vy, vz, tx, ty, rz, cnt, csc) in enumerate(clusters):
        for k in range(cnt):
            h = rng.uniform(0.22, 0.46) * csc * (1.15 if k == 0 else 0.78)
            rad = rng.uniform(0.036, 0.072) * csc
            cmesh = make_sharp_crystal_mesh(f"OreCrystal_{ci}_{k}", h, rad, sides=5 if k % 2 == 0 else 6)
            pick = (ci + k) % 3
            cmesh.materials.append(mat_copper_metal if pick == 0 else (mat_copper_patina if pick == 1 else mat_iron_metal))
            cobj = bpy.data.objects.new(f"OreCrystal_{ci}_{k}", cmesh)
            bpy.context.collection.objects.link(cobj)
            cobj.location = Vector((vx + rng.uniform(-0.12, 0.12), vy + rng.uniform(-0.12, 0.12), vz - 0.08))
            cobj.rotation_euler = Euler((tx + rng.uniform(-0.32, 0.32), ty + rng.uniform(-0.32, 0.32), rz + rng.uniform(0, math.tau)))
            objs.append(cobj)

    # Ring of 6 dark basalt scree rocks around base
    for i in range(6):
        ang = (i / 6.0) * math.tau + rng.uniform(-0.2, 0.2)
        dist = rng.uniform(0.76, 1.12)
        dup = hero_rock.copy()
        dup.data = hero_rock.data.copy()
        bpy.context.collection.objects.link(dup)
        ssc = rng.uniform(0.16, 0.28)
        dup.scale = (ssc * 1.1, ssc * 0.95, ssc * 0.65)
        dup.rotation_euler = Euler((0.0, 0.0, rng.uniform(0, math.tau)))
        dup.location = Vector((math.cos(ang) * dist, math.sin(ang) * dist, -0.04))
        objs.append(dup)

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = hero_rock
    bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    hero_rock.name = "ResourceCopperIronVein"
    mod = hero_rock.modifiers.new(name="DecimateOpt", type="DECIMATE")
    mod.ratio = 0.24
    bpy.context.view_layer.objects.active = hero_rock
    bpy.ops.object.modifier_apply(modifier=mod.name)
    export_clean_glb(hero_rock, OUT_MESHES / "resource_copper_iron_vein.glb")


# ---------------------------------------------------------------------------
# 3. Vibrant Coral Reef Cluster (resource_coral_reef.glb)
# ---------------------------------------------------------------------------
def add_branch_tube(bm, pts, r0, r1, mat_idx, segs=6):
    rings = []
    n = len(pts)
    for idx, p in enumerate(pts):
        t = idx / max(1, n - 1)
        r = r0 * (1.0 - t) + r1 * t
        tang = (pts[idx + 1] - p).normalized() if idx < n - 1 else (p - pts[idx - 1]).normalized()
        up = Vector((0, 0, 1)) if abs(tang.z) < 0.92 else Vector((1, 0, 0))
        s1 = tang.cross(up).normalized()
        s2 = tang.cross(s1).normalized()
        ring = [bm.verts.new(p + (s1 * math.cos(a) + s2 * math.sin(a)) * r) for a in [(k / segs) * math.tau for k in range(segs)]]
        rings.append(ring)
    for i in range(n - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
            f.material_index = mat_idx
            f.smooth = True
    tip = bm.verts.new(pts[-1] + (pts[-1] - pts[-2]).normalized() * r1 * 0.6)
    for s in range(segs):
        sn = (s + 1) % segs
        f = bm.faces.new((rings[-1][s], rings[-1][sn], tip))
        f.material_index = mat_idx
        f.smooth = True


def build_coral_reef():
    clear_scene()
    rng = random.Random(6003)

    mat_limestone = make_mat("Mat_ReefLimestone", (0.76, 0.72, 0.60, 1.0), roughness=0.88)
    mat_coral_pink = make_mat("Mat_CoralPink", (0.98, 0.34, 0.46, 1.0), roughness=0.62,
                              emission=(0.85, 0.24, 0.36), emission_strength=0.12)
    mat_coral_orange = make_mat("Mat_CoralOrange", (0.98, 0.56, 0.18, 1.0), roughness=0.60,
                                emission=(0.88, 0.46, 0.12), emission_strength=0.12)
    mat_coral_violet = make_mat("Mat_CoralViolet", (0.72, 0.32, 0.88, 1.0), roughness=0.62,
                                emission=(0.58, 0.22, 0.74), emission_strength=0.10)

    bm = bmesh.new()

    # Low irregular reef rock mound at base
    res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.82)
    for v in res["verts"]:
        ang = math.atan2(v.co.y, v.co.x)
        v.co.x *= 1.15 + 0.18 * math.sin(ang * 3.0)
        v.co.y *= 1.05 + 0.15 * math.cos(ang * 4.0)
        v.co.z = max(-0.08, v.co.z * 0.28 + 0.14)
        for f in v.link_faces:
            f.material_index = 0
            f.smooth = True

    # 16 branching staghorn coral clusters in vivid pink, tangerine & violet!
    for i in range(16):
        ang = (i / 16.0) * math.tau + rng.uniform(-0.18, 0.18)
        rad = rng.uniform(0.10, 0.68)
        bx, by = math.cos(ang) * rad, math.sin(ang) * rad
        h = rng.uniform(0.32, 0.64)
        dx, dy = math.cos(ang + rng.uniform(-0.4, 0.4)), math.sin(ang + rng.uniform(-0.4, 0.4))
        mat_idx = 1 + (i % 3)
        p0 = Vector((bx, by, 0.12))
        p1 = Vector((bx + dx * 0.14, by + dy * 0.14, 0.12 + h * 0.55))
        p2 = Vector((bx + dx * 0.26, by + dy * 0.26, 0.12 + h))
        add_branch_tube(bm, [p0, p1, p2], 0.055, 0.026, mat_idx, segs=6)
        # Forked secondary tips
        for side in (-0.6, 0.6):
            fa = ang + side
            p3 = p1 + Vector((math.cos(fa) * 0.18, math.sin(fa) * 0.18, h * 0.38))
            add_branch_tube(bm, [p1, p3], 0.036, 0.018, mat_idx, segs=5)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("ResourceCoralReef")
    bm.to_mesh(mesh)
    bm.free()
    for m in (mat_limestone, mat_coral_pink, mat_coral_orange, mat_coral_violet):
        mesh.materials.append(m)
    obj = bpy.data.objects.new("ResourceCoralReef", mesh)
    bpy.context.collection.objects.link(obj)
    export_clean_glb(obj, OUT_MESHES / "resource_coral_reef.glb")


# ---------------------------------------------------------------------------
# 4. Floating Arctic Glacial Ice Floe (prop_ice_floe.glb)
# ---------------------------------------------------------------------------
def build_ice_floe():
    clear_scene()
    rng = random.Random(6004)
    mat_snow_top = make_mat("Mat_IceFloeTop", (0.94, 0.98, 1.00, 1.0), roughness=0.42, metallic=0.02)
    mat_ice_rim = make_mat("Mat_IceFloeRim", (0.64, 0.88, 0.98, 1.0), roughness=0.18, metallic=0.06)

    bm = bmesh.new()
    sides = 11
    top_ring = []
    mid_ring = []
    bot_ring = []
    for i in range(sides):
        a = (i / sides) * math.tau
        r = 1.0 + 0.24 * math.sin(a * 2.0 + 0.6) + 0.16 * math.cos(a * 3.0 - 0.8) + rng.uniform(-0.08, 0.08)
        cx, cy = math.cos(a) * r, math.sin(a) * r
        top_ring.append(bm.verts.new((cx * 0.92, cy * 0.92, 0.22 + rng.uniform(-0.02, 0.03))))
        mid_ring.append(bm.verts.new((cx * 1.04, cy * 1.04, 0.04)))
        bot_ring.append(bm.verts.new((cx * 0.78, cy * 0.78, -0.32)))

    top_c = bm.verts.new((0.0, 0.0, 0.26))
    bot_c = bm.verts.new((0.0, 0.0, -0.38))
    for i in range(sides):
        j = (i + 1) % sides
        ft = bm.faces.new((top_c, top_ring[i], top_ring[j]))
        ft.material_index = 0
        ft.smooth = False
        fs1 = bm.faces.new((top_ring[i], mid_ring[i], mid_ring[j], top_ring[j]))
        fs1.material_index = 1
        fs1.smooth = False
        fs2 = bm.faces.new((mid_ring[i], bot_ring[i], bot_ring[j], mid_ring[j]))
        fs2.material_index = 1
        fs2.smooth = False
        fb = bm.faces.new((bot_c, bot_ring[j], bot_ring[i]))
        fb.material_index = 1
        fb.smooth = False

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("PropIceFloe")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat_snow_top)
    mesh.materials.append(mat_ice_rim)
    obj = bpy.data.objects.new("PropIceFloe", mesh)
    bpy.context.collection.objects.link(obj)
    export_clean_glb(obj, OUT_MESHES / "prop_ice_floe.glb")


# ---------------------------------------------------------------------------
# 4b. Towering Glacial Iceberg with Glowing Cyan-Turquoise Base (prop_iceberg.glb)
# ---------------------------------------------------------------------------
def build_iceberg():
    clear_scene()
    rng = random.Random(6044)
    mat_berg_snow = make_mat("Mat_IcebergSnow", (0.95, 0.98, 1.00, 1.0), roughness=0.38, metallic=0.02)
    mat_berg_cyan = make_mat(
        "Mat_IcebergCyan", (0.20, 0.84, 0.94, 1.0),
        roughness=0.14, metallic=0.06,
        emission=(0.14, 0.72, 0.88), emission_strength=0.34
    )

    bm = bmesh.new()
    sides = 9
    # Underwater glowing cyan skirt -> waterline bevel -> jagged sunlit alpine ice spire!
    ring_specs = [
        (-0.85, 1.65, 1),  # submerged glowing cyan base
        (-0.10, 1.48, 1),  # glowing cyan waterline
        (0.45,  1.22, 0),  # lower ice cliff
        (1.35,  0.76, 0),  # mid angular shoulder
        (2.15,  0.34, 0),  # upper jagged ridge
    ]
    rings = []
    for rz, rrad, _ in ring_specs:
        ring = []
        for i in range(sides):
            a = (i / sides) * math.tau
            wob = 1.0 + 0.28 * math.sin(a * 2.0 + rz * 0.8) + 0.18 * math.cos(a * 3.0 - 0.5)
            # Asymmetric jagged spire lean
            sx = math.cos(a) * rrad * wob + (0.22 * max(0.0, rz))
            sy = math.sin(a) * rrad * wob * 0.86
            sz = rz + (rng.uniform(-0.12, 0.18) if rz > 0.2 else 0.0)
            ring.append(bm.verts.new((sx, sy, sz)))
        rings.append(ring)

    peak = bm.verts.new((0.42, -0.06, 2.75))
    bot_c = bm.verts.new((0.0, 0.0, -0.95))

    for ri in range(len(rings) - 1):
        mat_i = ring_specs[ri][2]
        for i in range(sides):
            j = (i + 1) % sides
            f = bm.faces.new((rings[ri][i], rings[ri][j], rings[ri + 1][j], rings[ri + 1][i]))
            f.material_index = mat_i
            f.smooth = False
    for i in range(sides):
        j = (i + 1) % sides
        ft = bm.faces.new((rings[-1][i], rings[-1][j], peak))
        ft.material_index = 0
        ft.smooth = False
        fb = bm.faces.new((bot_c, rings[0][j], rings[0][i]))
        fb.material_index = 1
        fb.smooth = False

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("PropIceberg")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat_berg_snow)
    mesh.materials.append(mat_berg_cyan)
    obj = bpy.data.objects.new("PropIceberg", mesh)
    bpy.context.collection.objects.link(obj)
    export_clean_glb(obj, OUT_MESHES / "prop_iceberg.glb")


# ---------------------------------------------------------------------------
# 5. Lush Curved Tropical / Oasis Palm Tree (prop_palm_tree.glb)
# ---------------------------------------------------------------------------
def build_palm_tree():
    clear_scene()
    rng = random.Random(6005)

    mat_trunk = make_mat("Mat_PalmTrunk", (0.50, 0.36, 0.22, 1.0), roughness=0.88)
    mat_frond = make_mat("Mat_PalmFrond", (0.18, 0.56, 0.18, 1.0), roughness=0.52)
    mat_coconut = make_mat("Mat_PalmCoconut", (0.34, 0.20, 0.10, 1.0), roughness=0.72)

    bm = bmesh.new()

    # Gracefully curving ringed palm trunk (~2.7m tall)
    trunk_pts = []
    segs_t = 10
    lean_x = 0.42
    lean_y = 0.16
    h_tot = 2.65
    for i in range(segs_t + 1):
        t = i / float(segs_t)
        curve = math.sin(t * math.pi * 0.72)
        trunk_pts.append(Vector((lean_x * curve, lean_y * curve, h_tot * t)))
    add_branch_tube(bm, trunk_pts, 0.15, 0.068, mat_idx=0, segs=8)

    crown = trunk_pts[-1]

    # Small cluster of 3 coconuts tucked under the crown
    for k in range(3):
        a = k * (math.tau / 3.0) + 0.4
        res = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.075)
        for v in res["verts"]:
            v.co += crown + Vector((math.cos(a) * 0.11, math.sin(a) * 0.11, -0.09))
            for f in v.link_faces:
                f.material_index = 2
                f.smooth = True

    # 11 lush arching feathered botanical palm fronds!
    for idx in range(11):
        tier = 0 if idx < 6 else 1
        ang = ((idx % 6) / 6.0 if tier == 0 else ((idx - 6) / 5.0 + 0.1)) * math.tau + rng.uniform(-0.12, 0.12)
        ca, sa = math.cos(ang), math.sin(ang)
        sx, sy = -sa, ca
        f_len = rng.uniform(1.18, 1.48) if tier == 0 else rng.uniform(0.92, 1.15)
        rise = 0.36 if tier == 0 else 0.56
        droop = -0.44 if tier == 0 else -0.14

        # Build arched spine with feathered V-shaped leaflet pairs along its length
        steps = 7
        prev_c = None
        prev_l = None
        prev_r = None
        for s in range(steps + 1):
            u = s / float(steps)
            dist = f_len * u
            z_off = rise * math.sin(u * math.pi * 0.85) + droop * (u * u)
            width = 0.28 * math.sin(u * math.pi) * (1.0 - 0.18 * u) + 0.015
            v_droop = -width * 0.32
            c_pt = crown + Vector((ca * dist, sa * dist, z_off))
            l_pt = c_pt + Vector((-sx * width, -sy * width, v_droop))
            r_pt = c_pt + Vector((sx * width, sy * width, v_droop))
            vc = bm.verts.new(c_pt)
            vl = bm.verts.new(l_pt)
            vr = bm.verts.new(r_pt)
            if prev_c is not None:
                f1 = bm.faces.new((prev_l, prev_c, vc, vl))
                f2 = bm.faces.new((prev_c, prev_r, vr, vc))
                f1.material_index = 1
                f2.material_index = 1
                f1.smooth = True
                f2.smooth = True
            prev_c, prev_l, prev_r = vc, vl, vr

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("PropPalmTree")
    bm.to_mesh(mesh)
    bm.free()
    for m in (mat_trunk, mat_frond, mat_coconut):
        mesh.materials.append(m)
    obj = bpy.data.objects.new("PropPalmTree", mesh)
    bpy.context.collection.objects.link(obj)
    export_clean_glb(obj, OUT_MESHES / "prop_palm_tree.glb")


if __name__ == "__main__":
    build_marble_outcrop()
    build_copper_iron_vein()
    build_coral_reef()
    build_ice_floe()
    build_iceberg()
    build_palm_tree()
    print("[MS6-ASSETS] All 6 MS6 resource & biome prop GLBs authored successfully!")
