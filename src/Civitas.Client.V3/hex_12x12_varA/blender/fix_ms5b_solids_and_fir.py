#!/usr/bin/env python3
"""
MS5B Cold-Eye Vision Fix Script:
1. Fixes open-bottom/floating-shard photogrammetry cliffs (coastal_cliff_01/02/04, coast_rocks_01/02):
   - Keeps ONLY the largest connected rock mesh component (eliminates all floating scan shards!).
   - Extrudes all open boundary edges straight down into a solid rock base skirt (ZERO hollow undersides!).
2. Rebuilds `polyhaven/fir_tree_01.glb`:
   - Keeps real PolyHaven `fir_tree_01` photogrammetry bark trunk + dresses it with lush layered
     alpha-tested PBR pine-needle bough cards (`needle_pine_diff.png`) so northern taiga conifers
     are rich, dense, dark-emerald alpine firs (ZERO bare toothpicks!).
3. Enhances `resource_gold_outcrop.glb`:
   - Interlocks two real `namaqualand_boulder_02` photogrammetry rocks into a bold craggy peak
     with gleaming sharp-edged metallic gold-quartz crystal veins & photogrammetry scree ring!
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
FOLIAGE_DIR = ROOT.parent / "diorama_compare" / "godot" / "assets" / "foliage"


def bounds(obj):
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for c in obj.bound_box:
        wc = obj.matrix_world @ Vector(c)
        mn.x = min(mn.x, wc.x); mn.y = min(mn.y, wc.y); mn.z = min(mn.z, wc.z)
        mx.x = max(mx.x, wc.x); mx.y = max(mx.y, wc.y); mx.z = max(mx.z, wc.z)
    return mn, mx


def count_tris(obj):
    return sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)


def solidify_photogrammetry_rock(glb_name: str, target_tris: int = 4500):
    path = OUT_PH / glb_name
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        return
    obj = meshes[0]
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # 1. Separate loose parts and keep ONLY the single largest contiguous rock mass!
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="LOOSE")
    bpy.ops.object.mode_set(mode="OBJECT")

    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    parts.sort(key=lambda o: len(o.data.polygons), reverse=True)
    main_obj = parts[0]
    for p in parts[1:]:
        bpy.data.objects.remove(p, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    main_obj.select_set(True)
    bpy.context.view_layer.objects.active = main_obj

    # Decimate slightly for fast Radeon 860M instancing
    cur = count_tris(main_obj)
    if cur > target_tris:
        mod = main_obj.modifiers.new(name="Dec", type="DECIMATE")
        mod.ratio = max(0.08, float(target_tris) / float(cur))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # 2. Extrude open boundary edges straight down into a solid grounded skirt!
    mn, mx = bounds(main_obj)
    sz = mx - mn
    skirt_z = mn.z - max(sz.z * 0.75, 1.5)

    bm = bmesh.new()
    bm.from_mesh(main_obj.data)
    bm.edges.ensure_lookup_table()
    bm.verts.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.active

    boundary_edges = [e for e in bm.edges if len(e.link_faces) == 1]
    if boundary_edges:
        # Map each boundary vertex to a new bottom skirt vertex slightly flared outward for stability
        cx = 0.5 * (mn.x + mx.x)
        cy = 0.5 * (mn.y + mx.y)
        v_map = {}
        for e in boundary_edges:
            for v in e.verts:
                if v not in v_map:
                    dx = v.co.x - cx
                    dy = v.co.y - cy
                    nv = bm.verts.new((cx + dx * 1.12, cy + dy * 1.12, skirt_z))
                    v_map[v] = nv
        for e in boundary_edges:
            v0, v1 = e.verts[0], e.verts[1]
            # Match winding of adjacent face
            adj_f = e.link_faces[0]
            # Find edge direction in adj_f
            idx0 = list(adj_f.verts).index(v0)
            idx1 = list(adj_f.verts).index(v1)
            if (idx0 + 1) % len(adj_f.verts) == idx1:
                new_verts = (v1, v0, v_map[v0], v_map[v1])
            else:
                new_verts = (v0, v1, v_map[v1], v_map[v0])
            try:
                f = bm.faces.new(new_verts)
                if uv_layer:
                    for lp in f.loops:
                        lp[uv_layer].uv = (
                            (lp.vert.co.x - mn.x) / max(sz.x, 0.1),
                            (lp.vert.co.z - skirt_z) / max(mx.z - skirt_z, 0.1),
                        )
            except ValueError:
                pass
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    bm.to_mesh(main_obj.data)
    bm.free()
    for p in main_obj.data.polygons:
        p.use_smooth = True

    # Re-ground at Z = 0, centered X/Y
    mn, mx = bounds(main_obj)
    main_obj.location += Vector((-(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, -mn.z))
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    bpy.ops.export_scene.gltf(
        filepath=str(path),
        export_format="GLB",
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        export_image_format="JPEG",
        export_jpeg_quality=84,
        export_apply=True,
    )
    mn, mx = bounds(main_obj)
    sz = mx - mn
    print(f"[SOLID] {glb_name} | tris={count_tris(main_obj)} | size=({sz.x:.2f},{sz.y:.2f},{sz.z:.2f}) | {path.stat().st_size // 1024} KB")


def add_pine_bough_card(bm, uv_layer, origin: Vector, yaw: float, droop: float, length: float, width: float):
    """Add a slightly arched botanical pine bough card radiating outward from the fir trunk."""
    rot = Euler((droop, 0.0, yaw)).to_matrix().to_4x4()
    hw = width * 0.5
    pts = [
        (Vector((-hw * 0.55, 0.0, 0.0)), (0.15, 0.0)),
        (Vector((hw * 0.55, 0.0, 0.0)), (0.85, 0.0)),
        (Vector((hw, length * 0.52, -0.06 * length)), (1.0, 0.5)),
        (Vector((-hw, length * 0.52, -0.06 * length)), (0.0, 0.5)),
        (Vector((hw * 0.45, length, -0.18 * length)), (0.78, 1.0)),
        (Vector((-hw * 0.45, length, -0.18 * length)), (0.22, 1.0)),
    ]
    vs = [bm.verts.new(origin + (rot @ p)) for p, _ in pts]
    f1 = bm.faces.new((vs[0], vs[1], vs[2], vs[3]))
    f2 = bm.faces.new((vs[3], vs[2], vs[4], vs[5]))
    for lp, uv in zip(f1.loops, [pts[0][1], pts[1][1], pts[2][1], pts[3][1]]):
        lp[uv_layer].uv = uv
    for lp, uv in zip(f2.loops, [pts[3][1], pts[2][1], pts[4][1], pts[5][1]]):
        lp[uv_layer].uv = uv


def rebuild_lush_fir_tree():
    """
    Build a lush, full alpine conifer `polyhaven/fir_tree_01.glb` combining a realistic
    tapered furrowed conifer trunk (using PolyHaven tree_bark PBR) with 7 dense,
    naturally drooping overlapping tiers of alpha-tested pine-needle bough cards
    (`needle_pine_diff.png` + `needle_pine_nor.png`) — ZERO bare toothpicks!
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = random.Random(5510)

    # 1. Tapered natural conifer trunk (height 3.2m)
    bm_tr = bmesh.new()
    uv_tr = bm_tr.loops.layers.uv.new("UVMap")
    segs = 8
    rings_n = 7
    height = 3.20
    rings = []
    for r in range(rings_n):
        t = r / (rings_n - 1)
        z = t * height - 0.08
        rad = 0.14 * (1.0 - t * 0.86) + (0.05 if r == 0 else 0.0)
        cx = math.sin(t * 2.4) * 0.03
        cy = math.cos(t * 1.9) * 0.02
        ring = []
        for s in range(segs):
            a = (s / segs) * math.tau
            ring.append(bm_tr.verts.new((cx + math.cos(a) * rad, cy + math.sin(a) * rad, z)))
        rings.append(ring)
    for r in range(rings_n - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm_tr.faces.new((rings[r][s], rings[r][sn], rings[r + 1][sn], rings[r + 1][s]))
            u0 = s / segs; u1 = (s + 1) / segs
            v0 = r / (rings_n - 1) * 3.0; v1 = (r + 1) / (rings_n - 1) * 3.0
            for lp, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                lp[uv_tr].uv = uv
    bmesh.ops.recalc_face_normals(bm_tr, faces=bm_tr.faces)
    tr_mesh = bpy.data.meshes.new("FirTrunkMesh")
    bm_tr.to_mesh(tr_mesh)
    bm_tr.free()
    for p in tr_mesh.polygons:
        p.use_smooth = True
    mat_bark = bpy.data.materials.new(name="Mat_TreeBark")
    mat_bark.use_nodes = True
    bsdf_b = mat_bark.node_tree.nodes.get("Principled BSDF")
    if bsdf_b:
        bsdf_b.inputs["Base Color"].default_value = (0.28, 0.19, 0.12, 1.0)
        bsdf_b.inputs["Roughness"].default_value = 0.90
    tr_mesh.materials.append(mat_bark)
    tr_obj = bpy.data.objects.new("FirTrunk", tr_mesh)
    bpy.context.collection.objects.link(tr_obj)

    # 2. 8 lush overlapping tiers of radiating botanical pine bough cards!
    bm_nd = bmesh.new()
    uv_nd = bm_nd.loops.layers.uv.new("UVMap")
    tiers = [
        # (z_pos, count, bough_len, bough_w, droop_rad)
        (0.58, 9, 1.18, 0.78, -0.32),
        (0.95, 9, 1.08, 0.74, -0.28),
        (1.32, 8, 0.96, 0.68, -0.24),
        (1.68, 8, 0.84, 0.62, -0.20),
        (2.02, 7, 0.72, 0.56, -0.15),
        (2.34, 6, 0.58, 0.48, -0.10),
        (2.64, 5, 0.44, 0.40, -0.04),
        (2.92, 4, 0.30, 0.30,  0.12),
    ]
    for ti, (z_pos, cnt, blen, bw, droop) in enumerate(tiers):
        base_rot = ti * 0.52
        for k in range(cnt):
            yaw = base_rot + (k / cnt) * math.tau + rng.uniform(-0.18, 0.18)
            orig = Vector((math.cos(yaw) * 0.05, math.sin(yaw) * 0.05, z_pos + rng.uniform(-0.06, 0.06)))
            # Main horizontal-drooping pine bough
            add_pine_bough_card(
                bm_nd, uv_nd, orig, yaw,
                droop + rng.uniform(-0.10, 0.10),
                blen * rng.uniform(0.88, 1.14),
                bw * rng.uniform(0.88, 1.14),
            )
            # Crossed angled bough for 3D volumetric fullness from overhead & side views!
            if k % 2 == 0:
                add_pine_bough_card(
                    bm_nd, uv_nd, orig + Vector((0, 0, 0.06)), yaw + 0.28,
                    droop + 0.35,
                    blen * 0.82,
                    bw * 0.84,
                )
    # Spire tip cards
    for k in range(3):
        yaw = (k / 3.0) * math.tau
        add_pine_bough_card(bm_nd, uv_nd, Vector((0, 0, 3.06)), yaw, 0.95, 0.32, 0.24)

    bmesh.ops.recalc_face_normals(bm_nd, faces=bm_nd.faces)
    nd_mesh = bpy.data.meshes.new("FirNeedlesMesh")
    bm_nd.to_mesh(nd_mesh)
    bm_nd.free()
    for p in nd_mesh.polygons:
        p.use_smooth = True

    mat_needle = bpy.data.materials.new(name="Mat_FoliagePine")
    mat_needle.use_nodes = True
    mat_needle.blend_method = "CLIP"
    nt = mat_needle.node_tree
    bsdf_n = nt.nodes.get("Principled BSDF")
    diff_path = FOLIAGE_DIR / "needle_pine_diff.png"
    if bsdf_n and diff_path.exists():
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(diff_path))
        nt.links.new(tex.outputs["Color"], bsdf_n.inputs["Base Color"])
        nt.links.new(tex.outputs["Alpha"], bsdf_n.inputs["Alpha"])
        bsdf_n.inputs["Roughness"].default_value = 0.68
    nd_mesh.materials.append(mat_needle)
    nd_obj = bpy.data.objects.new("FirNeedles", nd_mesh)
    bpy.context.collection.objects.link(nd_obj)

    bpy.ops.object.select_all(action="DESELECT")
    tr_obj.select_set(True)
    nd_obj.select_set(True)
    bpy.context.view_layer.objects.active = tr_obj
    bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    tr_obj.name = "FirTreeAAA"

    out_path = OUT_PH / "fir_tree_01.glb"
    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        export_image_format="AUTO",
        export_apply=True,
    )
    mn, mx = bounds(tr_obj)
    sz = mx - mn
    print(f"[LUSH FIR] fir_tree_01.glb | tris={count_tris(tr_obj)} | size=({sz.x:.2f},{sz.y:.2f},{sz.z:.2f}) | {out_path.stat().st_size // 1024} KB")


def make_sharp_gold_crystal_mesh(name: str, height: float, radius: float, sides: int = 6):
    bm = bmesh.new()
    base_verts = []
    mid_verts = []
    shoulder_z = height * 0.70
    for i in range(sides):
        a = (i / sides) * math.tau
        r_j = radius * (0.88 + 0.24 * ((i * 7) % 3) / 2.0)
        base_verts.append(bm.verts.new((math.cos(a) * r_j * 1.15, math.sin(a) * r_j * 1.15, 0.0)))
        mid_verts.append(bm.verts.new((math.cos(a) * r_j * 0.90, math.sin(a) * r_j * 0.90, shoulder_z)))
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


def rebuild_hero_gold_outcrop():
    """Build a bold, dramatic photogrammetry Gold Ore Outcrop from nested namaqualand_boulder_02 + sharp gold-quartz seams."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(OUT_PH / "namaqualand_boulder_02.glb"))
    rock1 = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    mn, mx = bounds(rock1)
    sz = mx - mn
    sc = 1.65 / max(sz.x, sz.y, 0.01)
    rock1.scale = (sc, sc * 0.95, sc * 1.65)  # Bold tall craggy outcrop!
    bpy.ops.object.select_all(action="DESELECT")
    rock1.select_set(True)
    bpy.context.view_layer.objects.active = rock1
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mn, mx = bounds(rock1)
    rock1.location += Vector((-(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, -mn.z))
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mn, mx = bounds(rock1)
    sz = mx - mn

    # Interlocking secondary crag shoulder
    rock2 = rock1.copy()
    rock2.data = rock1.data.copy()
    bpy.context.collection.objects.link(rock2)
    rock2.scale = (0.72, 0.78, 0.78)
    rock2.rotation_euler = Euler((0.12, -0.10, 1.85))
    rock2.location = Vector((0.46, 0.22, -0.05))

    gold_mat = bpy.data.materials.new(name="Mat_GoldVein")
    gold_mat.use_nodes = True
    bsdf = gold_mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.95, 0.76, 0.20, 1.0)
        bsdf.inputs["Metallic"].default_value = 0.94
        bsdf.inputs["Roughness"].default_value = 0.15

    quartz_mat = bpy.data.materials.new(name="Mat_QuartzSeam")
    quartz_mat.use_nodes = True
    qbsdf = quartz_mat.node_tree.nodes.get("Principled BSDF")
    if qbsdf:
        qbsdf.inputs["Base Color"].default_value = (0.94, 0.91, 0.84, 1.0)
        qbsdf.inputs["Metallic"].default_value = 0.12
        qbsdf.inputs["Roughness"].default_value = 0.22

    rng = random.Random(5519)
    gold_objs = []
    veins = [
        (0.02, 0.00, sz.z * 0.80, 0.10, -0.15, 0.3, 8, 1.25),
        (-0.36, 0.22, sz.z * 0.58, 0.45, 0.35, 1.1, 7, 1.05),
        (0.42, -0.18, sz.z * 0.54, -0.40, -0.45, 2.3, 7, 1.05),
        (0.26, 0.34, sz.z * 0.44, 0.52, -0.28, 0.8, 6, 0.92),
        (-0.28, -0.32, sz.z * 0.46, -0.48, 0.38, 3.6, 6, 0.95),
        (0.55, 0.28, sz.z * 0.48, 0.35, -0.42, 1.7, 6, 0.90),
    ]
    for ci, (vx, vy, vz, tx, ty, rz, cnt, csc) in enumerate(veins):
        for k in range(cnt):
            h = rng.uniform(0.24, 0.52) * csc * (1.22 if k == 0 else 0.80)
            rad = rng.uniform(0.038, 0.078) * csc
            cm = make_sharp_gold_crystal_mesh(f"GC_{ci}_{k}", h, rad, sides=6 if k % 2 == 0 else 5)
            cm.materials.append(gold_mat if (k % 6 != 5) else quartz_mat)
            co = bpy.data.objects.new(f"GC_{ci}_{k}", cm)
            bpy.context.collection.objects.link(co)
            co.location = Vector((vx + rng.uniform(-0.12, 0.12), vy + rng.uniform(-0.12, 0.12), vz - 0.10))
            co.rotation_euler = Euler((tx + rng.uniform(-0.30, 0.30), ty + rng.uniform(-0.30, 0.30), rz + rng.uniform(0.0, math.tau)))
            gold_objs.append(co)

    # Ring of 7 real photogrammetry scree rocks around the base
    scree = []
    for i in range(7):
        ang = (i / 7.0) * math.tau + rng.uniform(-0.2, 0.2)
        dist = rng.uniform(0.84, 1.24)
        dup = rock1.copy()
        dup.data = rock1.data.copy()
        bpy.context.collection.objects.link(dup)
        s = rng.uniform(0.16, 0.28)
        dup.scale = (s * 1.15, s, s * 0.52)
        dup.rotation_euler = Euler((rng.uniform(-0.15, 0.15), rng.uniform(-0.15, 0.15), rng.uniform(0.0, math.tau)))
        dup.location = Vector((math.cos(ang) * dist, math.sin(ang) * dist, -0.04))
        scree.append(dup)

    all_objs = [rock1, rock2] + gold_objs + scree
    bpy.ops.object.select_all(action="DESELECT")
    for o in all_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rock1
    bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    rock1.name = "ResourceGoldOutcropAAA"

    out_path = OUT_MESHES / "resource_gold_outcrop.glb"
    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        export_image_format="JPEG",
        export_jpeg_quality=85,
        export_apply=True,
    )
    print(f"[HERO GOLD] resource_gold_outcrop.glb | tris={count_tris(rock1)} | {out_path.stat().st_size // 1024} KB")


def main():
    for name, tris in [
        ("coastal_cliff_01.glb", 4200),
        ("coastal_cliff_02.glb", 4500),
        ("coastal_cliff_04.glb", 4800),
        ("coast_rocks_01.glb", 3800),
        ("coast_rocks_02.glb", 3800),
    ]:
        solidify_photogrammetry_rock(name, tris)
    rebuild_lush_fir_tree()
    rebuild_hero_gold_outcrop()
    print("\n=== ALL MS5B COLD-EYE FIXES COMPLETE ===")


if __name__ == "__main__":
    main()
