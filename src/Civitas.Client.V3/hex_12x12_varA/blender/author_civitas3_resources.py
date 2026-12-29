import bpy
import bmesh
import math
import random
from mathutils import Vector, Euler, Matrix


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_color, roughness=0.75, metallic=0.0, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def box_project_uvs(bm: bmesh.types.BMesh, scale: float = 0.85):
    uv_layer = bm.loops.layers.uv.verify()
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


def fbm3(x: float, y: float, z: float) -> float:
    n = 0.0
    n += 0.50 * math.sin(x * 2.9 + y * 2.1 + 0.5) * math.cos(z * 2.5 - x * 1.3)
    n += 0.30 * math.sin(x * 5.7 - z * 4.9 + y * 3.3 + 1.7)
    n += 0.20 * math.cos(y * 10.1 + x * 8.4 - z * 9.2 - 0.8)
    return n


def add_sculpted_granite_crag(bm, center, radius, subdiv=3, scale=(1.0, 1.0, 1.0),
                              rot_euler=(0.0, 0.0, 0.0), mat_idx=0, seed_off=0.0):
    """
    Sculpt a realistic, angular-yet-smoothly-shaded geological granite crag:
    Uses directional plane-cleavage flattening + ridged fracture lines + smooth shading
    so it reads as authentic sculpted granite rock (ZERO round blobs, ZERO blocky low-poly!).
    """
    res = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    verts = res["verts"]
    rot_m = Euler(rot_euler, 'XYZ').to_matrix()

    # 6 geological cleavage planes to carve crisp natural rock faces
    rng = random.Random(int(seed_off * 1000) + 77)
    planes = []
    for _ in range(6):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.3, 1.0))).normalized()
        cut = radius * rng.uniform(0.72, 0.90)
        planes.append((d, cut))

    for v in verts:
        p = v.co.copy()
        # Smoothly cleave against geological fracture planes
        for d, cut in planes:
            proj = p.dot(d)
            if proj > cut:
                # Smooth bevelled pushback (keeps smooth shading clean without sharp creases!)
                excess = proj - cut
                p -= d * (excess * 0.72)

        # Layered sedimentary/granite micro-detail
        n_dir = p.normalized() if p.length > 1e-6 else Vector((0.0, 0.0, 1.0))
        detail = fbm3(n_dir.x * 2.4 + seed_off, n_dir.y * 2.4 - seed_off, n_dir.z * 2.4 + seed_off)
        strata = 0.07 * math.sin(p.z * 9.0 + p.x * 3.0 + seed_off)
        p *= (1.0 + 0.12 * detail + strata)

        p.x *= scale[0]
        p.y *= scale[1]
        p.z *= scale[2]
        if p.z < -radius * scale[2] * 0.30:
            p.z = -radius * scale[2] * 0.30 + (p.z + radius * scale[2] * 0.30) * 0.20
        v.co = (rot_m @ p) + Vector(center)

    for v in verts:
        for f in v.link_faces:
            f.material_index = mat_idx
            f.smooth = True
    return verts


def add_gold_crystal_prism(bm, base_pos, direction, length, radius, mat_idx=1):
    """
    Build a gleaming hexagonal crystalline gold-ore prism emerging from a granite fissure,
    with bevelled smooth-shaded tip and crisp crystalline silhouette!
    """
    d = Vector(direction).normalized()
    up = Vector((0.0, 0.0, 1.0)) if abs(d.z) < 0.92 else Vector((1.0, 0.0, 0.0))
    s1 = d.cross(up).normalized()
    s2 = d.cross(s1).normalized()
    bp = Vector(base_pos)

    segs = 6
    rings = []
    ring_specs = [
        (0.0, radius * 1.15),
        (length * 0.45, radius * 1.02),
        (length * 0.80, radius * 0.88),
        (length * 0.94, radius * 0.42),
    ]
    for dist_l, rad in ring_specs:
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            pos = bp + d * dist_l + (s1 * math.cos(ang) + s2 * math.sin(ang)) * rad
            ring.append(bm.verts.new(pos))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = mat_idx
            f.smooth = True

    tip = bm.verts.new(bp + d * length)
    last_r = rings[-1]
    for s in range(segs):
        sn = (s + 1) % segs
        f = bm.faces.new((last_r[s], last_r[sn], tip))
        f.material_index = mat_idx
        f.smooth = True


def add_smooth_curved_branch(bm, pts, radii, segments=8, mat_idx=1):
    rings = []
    for idx, (pt, rad) in enumerate(zip(pts, radii)):
        p = Vector(pt)
        if idx == 0:
            tang = (Vector(pts[1]) - p).normalized()
        elif idx == len(pts) - 1:
            tang = (p - Vector(pts[-2])).normalized()
        else:
            tang = (Vector(pts[idx + 1]) - Vector(pts[idx - 1])).normalized()
        up = Vector((0.0, 0.0, 1.0)) if abs(tang.z) < 0.92 else Vector((1.0, 0.0, 0.0))
        side1 = tang.cross(up).normalized()
        side2 = tang.cross(side1).normalized()
        ring = []
        for s in range(segments):
            ang = (s / float(segments)) * math.tau
            wob = 1.0 + 0.09 * math.sin(ang * 3.0 + idx * 1.4)
            vpos = p + (side1 * math.cos(ang) + side2 * math.sin(ang)) * (rad * wob)
            ring.append(bm.verts.new(vpos))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segments):
            sn = (s + 1) % segments
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = mat_idx
            f.smooth = True
    tip = bm.verts.new(Vector(pts[-1]) + (Vector(pts[-1]) - Vector(pts[-2])).normalized() * radii[-1] * 0.5)
    for s in range(segments):
        sn = (s + 1) % segments
        f = bm.faces.new((rings[-1][s], rings[-1][sn], tip))
        f.material_index = mat_idx
        f.smooth = True


def add_vine_leaf_sprig(bm, center, normal_dir, size, mat_idx=2, rng=None):
    """Add an organic cupped 5-lobed grape-leaf cluster (crisp botanical silhouette — ZERO balloons!)."""
    n = Vector(normal_dir).normalized()
    up = Vector((0.0, 0.0, 1.0)) if abs(n.z) < 0.9 else Vector((1.0, 0.0, 0.0))
    t1 = n.cross(up).normalized()
    t2 = n.cross(t1).normalized()
    c = Vector(center)

    # 3 overlapping cupped botanical leaves per sprig
    for k in range(3):
        ang = (k / 3.0) * math.tau + (rng.uniform(-0.3, 0.3) if rng else 0.0)
        ldir = (t1 * math.cos(ang) + t2 * math.sin(ang)).normalized()
        lside = n.cross(ldir).normalized()
        ln = (n + ldir * 0.32).normalized()

        v0 = bm.verts.new(c)
        v1 = bm.verts.new(c + ldir * (size * 0.45) - lside * (size * 0.42) + ln * (size * 0.14))
        v2 = bm.verts.new(c + ldir * (size * 0.92) - lside * (size * 0.28) + ln * (size * 0.06))
        v3 = bm.verts.new(c + ldir * (size * 1.12) - ln * (size * 0.04))
        v4 = bm.verts.new(c + ldir * (size * 0.92) + lside * (size * 0.28) + ln * (size * 0.06))
        v5 = bm.verts.new(c + ldir * (size * 0.45) + lside * (size * 0.42) + ln * (size * 0.14))
        vc = bm.verts.new(c + ldir * (size * 0.55) + ln * (size * 0.18))

        for tri in ((v0, v1, vc), (v1, v2, vc), (v2, v3, vc), (v3, v4, vc), (v4, v5, vc), (v5, v0, vc)):
            f = bm.faces.new(tri)
            f.material_index = mat_idx
            f.smooth = True


def build_grapevine_glb(out_path):
    """
    MS5 Polish — High-Detail Botanical Grapevine Shrub:
      - Subtle terraced soil mound (box-projected UVs)
      - Gnarled dark-wood curving vine branches (smooth-shaded)
      - Crisp layered botanical grape-leaf sprigs (ZERO smooth balloon blobs!)
      - Rich burgundy smooth-shaded grape clusters hanging beneath the sunlit leaves
    """
    clear_scene()
    rng = random.Random(20261229)

    mat_soil = make_mat("Mat_VineSoil", (0.42, 0.32, 0.20), roughness=0.92)
    mat_bark = make_mat("Mat_VineBark", (0.28, 0.18, 0.10), roughness=0.88)
    mat_leaf = make_mat("Mat_VineLeaf", (0.20, 0.46, 0.16), roughness=0.58)
    mat_grape = make_mat("Mat_GrapeBerry", (0.36, 0.05, 0.28), roughness=0.24, metallic=0.05)

    mesh = bpy.data.meshes.new("ResourceGrapevine")
    obj = bpy.data.objects.new("ResourceGrapevine", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_soil)   # 0
    obj.data.materials.append(mat_bark)   # 1
    obj.data.materials.append(mat_leaf)   # 2
    obj.data.materials.append(mat_grape)  # 3

    bm = bmesh.new()

    # 1. Subtle low terraced hillside soil cushion
    add_sculpted_granite_crag(
        bm, (0.0, 0.0, 0.01), 0.56, subdiv=2,
        scale=(1.15, 1.05, 0.18), mat_idx=0, seed_off=1.3
    )

    # 2. Gnarled dark-wood curving vine trunks & arching branches
    branch_tips = []
    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.22
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (ca * 0.05, sa * 0.05, 0.05),
            (ca * 0.16 - sa * 0.06, sa * 0.16 + ca * 0.06, 0.28),
            (ca * 0.34 + sa * 0.05, sa * 0.34 - ca * 0.05, 0.50),
            (ca * 0.50, sa * 0.50, 0.56),
        ]
        radii = [0.055, 0.044, 0.032, 0.018]
        add_smooth_curved_branch(bm, pts, radii, segments=8, mat_idx=1)
        branch_tips.append((pts[2], Vector((ca, sa, 0.7))))
        branch_tips.append((pts[3], Vector((ca, sa, 0.45))))

    # 3. Layered botanical grape-leaf sprigs (28 multi-leaf sprigs -> airy, natural vine canopy!)
    for idx in range(28):
        if idx < len(branch_tips):
            base_p, ndir = branch_tips[idx]
            ctr = Vector(base_p) + Vector((rng.uniform(-0.08, 0.08), rng.uniform(-0.08, 0.08), rng.uniform(-0.04, 0.08)))
        else:
            ang = rng.uniform(0.0, math.tau)
            r = rng.uniform(0.05, 0.48)
            z = rng.uniform(0.32, 0.72) * (1.0 - r * 0.45)
            ctr = Vector((math.cos(ang) * r, math.sin(ang) * r, z))
            ndir = Vector((math.cos(ang) * 0.6, math.sin(ang) * 0.6, 0.85))
        add_vine_leaf_sprig(bm, ctr, ndir, rng.uniform(0.24, 0.34), mat_idx=2, rng=rng)

    # 4. Rich burgundy smooth-shaded grape clusters hanging beneath & around the sunlit exterior!
    bunch_anchors = [
        (0.54, 0.22, 0.44),
        (-0.52, 0.26, 0.43),
        (0.24, -0.52, 0.42),
        (-0.32, -0.46, 0.42),
        (0.06, 0.52, 0.46),
        (0.34, 0.32, 0.60),
        (-0.30, 0.30, 0.61),
        (0.22, -0.24, 0.64),
        (-0.20, -0.18, 0.66),
    ]
    for bx, by, bz in bunch_anchors:
        for k in range(9):
            layer = k // 3
            a = (k % 3) * (math.tau / 3.0) + layer * 0.72
            r_ring = 0.072 * max(0.25, 1.0 - layer * 0.25)
            gx = bx + math.cos(a) * r_ring
            gy = by + math.sin(a) * r_ring
            gz = bz - layer * 0.062
            res = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.056 - layer * 0.005)
            for v in res["verts"]:
                v.co.z *= 1.12
                v.co += Vector((gx, gy, gz))
                for f in v.link_faces:
                    f.material_index = 3
                    f.smooth = True

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, scale=1.25)
    bm.to_mesh(mesh)
    bm.free()

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_materials='EXPORT',
    )
    print(f"[OK] Exported botanical UV-mapped {out_path}")


def build_gold_outcrop_glb(out_path):
    """
    MS5 Polish — Sculpted Angular Granite Crags + Crystalline Metallic Gold Veins:
      - Geological cleavage-sculpted granite crags with box-projected UVs (real PBR cliff_rock normal/albedo!)
      - Scattered angular scree pebbles around the base
      - Sharp crystalline hexagonal gold-ore prisms & gleaming metallic seams (metallic=0.90, roughness=0.22)
    """
    clear_scene()
    rng = random.Random(20261230)

    mat_rock = make_mat("Mat_OreRock", (0.52, 0.54, 0.58), roughness=0.84, metallic=0.04)
    mat_gold = make_mat(
        "Mat_GoldVein", (0.98, 0.80, 0.26),
        roughness=0.22, metallic=0.90,
        emission=(0.95, 0.74, 0.18), emission_strength=0.16
    )

    mesh = bpy.data.meshes.new("ResourceGoldOutcrop")
    obj = bpy.data.objects.new("ResourceGoldOutcrop", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_rock)  # 0
    obj.data.materials.append(mat_gold)  # 1

    bm = bmesh.new()

    # 1. Geological cleavage-sculpted granite rock crags (smooth-shaded + crisp rock planes + UVs!)
    crags = [
        ((0.00, 0.00, 0.54), 0.76, (1.12, 0.94, 1.24), (0.06, -0.08, 0.25)),
        ((0.62, 0.22, 0.32), 0.48, (1.16, 0.92, 0.92), (-0.10, 0.14, 0.85)),
        ((-0.56, -0.18, 0.36), 0.52, (1.04, 1.12, 0.98), (0.12, -0.10, 1.65)),
        ((0.14, -0.54, 0.28), 0.44, (1.18, 0.92, 0.84), (-0.08, -0.12, 2.35)),
        ((-0.20, 0.50, 0.30), 0.42, (1.06, 1.04, 0.88), (0.10, 0.08, 3.15)),
    ]
    for idx, (ctr, rad, sc, rot_e) in enumerate(crags):
        add_sculpted_granite_crag(
            bm, ctr, rad, subdiv=3, scale=sc, rot_euler=rot_e,
            mat_idx=0, seed_off=idx * 2.3 + 0.9
        )

    # 2. Angular scree pebbles around the base
    for i in range(12):
        ang = (i / 12.0) * math.tau + rng.uniform(-0.18, 0.18)
        dist = rng.uniform(0.74, 1.22)
        px = math.cos(ang) * dist
        py = math.sin(ang) * dist
        prad = rng.uniform(0.11, 0.20)
        add_sculpted_granite_crag(
            bm, (px, py, prad * 0.35), prad, subdiv=2,
            scale=(rng.uniform(1.0, 1.35), rng.uniform(0.85, 1.15), rng.uniform(0.50, 0.78)),
            rot_euler=(0.0, 0.0, rng.uniform(0, math.tau)),
            mat_idx=0, seed_off=25.0 + i * 1.4
        )

    # 3. Gleaming crystalline hexagonal gold-ore crystal clusters emerging from the granite fissures!
    crystal_specs = [
        # Crown crystalline cluster
        ((0.00, 0.00, 0.95), (0.10, 0.06, 1.00), 0.58, 0.15),
        ((0.12, -0.06, 0.92), (0.38, -0.22, 0.90), 0.46, 0.12),
        ((-0.12, 0.08, 0.90), (-0.34, 0.28, 0.88), 0.44, 0.11),
        # Flank crystalline veins
        ((0.36, 0.26, 0.62), (0.72, 0.48, 0.55), 0.46, 0.12),
        ((0.46, 0.18, 0.52), (0.82, 0.28, 0.42), 0.38, 0.10),
        ((-0.38, 0.28, 0.60), (-0.70, 0.50, 0.52), 0.44, 0.12),
        ((0.14, -0.44, 0.58), (0.28, -0.76, 0.56), 0.46, 0.12),
        ((-0.36, -0.32, 0.56), (-0.64, -0.58, 0.52), 0.42, 0.11),
        # Lower boulder gold seams
        ((0.70, 0.24, 0.34), (0.78, 0.30, 0.52), 0.36, 0.10),
        ((-0.66, -0.20, 0.38), (-0.76, -0.24, 0.55), 0.38, 0.11),
        ((0.22, -0.66, 0.30), (0.35, -0.78, 0.52), 0.34, 0.10),
        ((-0.24, 0.62, 0.32), (-0.36, 0.74, 0.54), 0.34, 0.10),
    ]
    for bpos, bdir, blen, brad in crystal_specs:
        add_gold_crystal_prism(bm, bpos, bdir, blen * 1.28, brad * 1.24, mat_idx=1)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, scale=0.95)
    bm.to_mesh(mesh)
    bm.free()

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_materials='EXPORT',
    )
    print(f"[OK] Exported crystalline UV-mapped {out_path}")


def build_boulder_scree_aaa_glb(out_path):
    """
    Ultra-fast, high-craft sculpted granite boulder (~320 tris vs 80,000 tris photogrammetry!)
    with smooth-shaded geological cleavage planes & box-projected UVs for PolyHaven cliff_rock PBR maps!
    """
    clear_scene()
    mat_rock = make_mat("Mat_BoulderRock", (0.72, 0.74, 0.76), roughness=0.86, metallic=0.02)
    mesh = bpy.data.meshes.new("BoulderScreeAAA")
    obj = bpy.data.objects.new("BoulderScreeAAA", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_rock)

    bm = bmesh.new()
    add_sculpted_granite_crag(
        bm, (0.0, 0.0, 0.42), 0.68, subdiv=2,
        scale=(1.22, 0.96, 0.82), rot_euler=(0.05, -0.04, 0.3),
        mat_idx=0, seed_off=4.7
    )
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, scale=0.85)
    bm.to_mesh(mesh)
    bm.free()

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_materials='EXPORT',
    )
    print(f"[OK] Exported lightweight AAA boulder {out_path}")


def build_fern_aaa_glb(out_path):
    """Ultra-fast arching botanical fern (~96 tris vs 35,000 tris photogrammetry!)."""
    clear_scene()
    mat_fern = make_mat("Mat_FernLeaf", (0.18, 0.46, 0.16), roughness=0.65)
    mesh = bpy.data.meshes.new("FernAAA")
    obj = bpy.data.objects.new("FernAAA", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_fern)

    bm = bmesh.new()
    for i in range(8):
        ang = (i / 8.0) * math.tau + (0.2 if i % 2 else 0.0)
        ca, sa = math.cos(ang), math.sin(ang)
        sx, sy = -sa, ca
        l_scale = 0.72 if i % 2 == 0 else 0.56
        h_scale = 0.38 if i % 2 == 0 else 0.48
        pts = [
            (0.0, 0.0, 0.02, 0.03),
            (ca * 0.28 * l_scale, sa * 0.28 * l_scale, 0.22 * h_scale, 0.12),
            (ca * 0.62 * l_scale, sa * 0.62 * l_scale, 0.32 * h_scale, 0.14),
            (ca * 0.94 * l_scale, sa * 0.94 * l_scale, 0.20 * h_scale, 0.06),
            (ca * 1.12 * l_scale, sa * 1.12 * l_scale, 0.08 * h_scale, 0.005),
        ]
        prev_l, prev_r = None, None
        for px, py, pz, w in pts:
            vl = bm.verts.new((px - sx * w, py - sy * w, pz))
            vr = bm.verts.new((px + sx * w, py + sy * w, pz))
            if prev_l is not None:
                f = bm.faces.new((prev_l, prev_r, vr, vl))
                f.material_index = 0
                f.smooth = True
            prev_l, prev_r = vl, vr

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, scale=1.5)
    bm.to_mesh(mesh)
    bm.free()

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_materials='EXPORT',
    )
    print(f"[OK] Exported lightweight AAA fern {out_path}")


if __name__ == "__main__":
    base = r"C:\Repo\ahuelsmann\Civitas-wt\feat-civitas-3-12x12-slice\src\Civitas.Client.V3\hex_12x12_varA\godot\assets\meshes"
    build_grapevine_glb(base + r"\resource_grapevine.glb")
    build_gold_outcrop_glb(base + r"\resource_gold_outcrop.glb")
    build_boulder_scree_aaa_glb(base + r"\boulder_scree_aaa.glb")
    build_fern_aaa_glb(base + r"\fern_aaa.glb")
