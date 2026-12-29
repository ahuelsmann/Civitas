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


def add_faceted_cluster(bm, center, radius, subdiv=1, scale=(1.0, 1.0, 1.0), jitter=0.18, rng=None, mat_idx=0, smooth=False):
    res = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    verts = res["verts"]
    for v in verts:
        p = v.co.copy()
        if jitter > 0.0 and rng is not None:
            p *= (1.0 + rng.uniform(-jitter, jitter))
        p.x *= scale[0]
        p.y *= scale[1]
        p.z *= scale[2]
        v.co = p + Vector(center)
    for v in verts:
        for f in v.link_faces:
            f.material_index = mat_idx
            f.smooth = smooth


def build_grapevine_glb(out_path):
    clear_scene()
    rng = random.Random(20261229)

    mat_bark = make_mat("Mat_VineBark", (0.26, 0.16, 0.10), roughness=0.88)
    mat_leaf = make_mat("Mat_VineLeaf", (0.12, 0.42, 0.14), roughness=0.66)
    mat_grape = make_mat("Mat_GrapeBerry", (0.38, 0.06, 0.54), roughness=0.22, metallic=0.06)

    mesh = bpy.data.meshes.new("ResourceGrapevine")
    obj = bpy.data.objects.new("ResourceGrapevine", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_bark)   # 0
    obj.data.materials.append(mat_leaf)   # 1
    obj.data.materials.append(mat_grape)  # 2

    bm = bmesh.new()

    # 1. Twisted natural woody grapevine branches (ZERO wooden trellises or posts!)
    for i in range(5):
        ang = (i / 5.0) * math.tau + 0.25
        res = bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=6,
            radius1=0.055, radius2=0.022, depth=0.58
        )
        rot = Euler((0.42 * math.cos(ang), 0.42 * math.sin(ang), ang), 'XYZ').to_matrix().to_4x4()
        mat = Matrix.Translation((math.cos(ang) * 0.14, math.sin(ang) * 0.14, 0.25)) @ rot
        bmesh.ops.transform(bm, matrix=mat, verts=res["verts"])
        for v in res["verts"]:
            for f in v.link_faces:
                f.material_index = 0
                f.smooth = False

    # 2. Crisp, stylized multi-tiered faceted vine foliage tufts (NOT blobby spheres!)
    for i in range(14):
        ang = (i / 14.0) * math.tau + rng.uniform(-0.18, 0.18)
        ring = 0.0 if i < 3 else (0.32 if i < 9 else 0.52)
        z_h = 0.62 if i < 3 else (0.46 if i < 9 else 0.30)
        rad = 0.24 if i < 3 else (0.22 if i < 9 else 0.19)
        cx = math.cos(ang) * ring
        cy = math.sin(ang) * ring
        add_faceted_cluster(
            bm, (cx, cy, z_h), rad, subdiv=1,
            scale=(1.15, 1.05, 0.72), jitter=0.22, rng=rng, mat_idx=1, smooth=False
        )

    # 3. Bold, unmistakable hanging deep-purple grape clusters perched on the sunlit exterior!
    bunch_anchors = [
        (0.58, 0.24, 0.50),
        (-0.56, 0.28, 0.48),
        (0.24, -0.58, 0.46),
        (-0.34, -0.50, 0.46),
        (0.06, 0.56, 0.52),
        (0.36, 0.36, 0.66),
        (-0.32, 0.32, 0.68),
        (0.22, -0.26, 0.72),
        (-0.20, -0.18, 0.74),
        (0.02, 0.04, 0.84),
    ]
    for bx, by, bz in bunch_anchors:
        for k in range(10):
            layer = k // 3
            a = (k % 3) * (math.tau / 3.0) + layer * 0.7
            r_ring = 0.088 * (1.0 - layer * 0.22)
            gx = bx + math.cos(a) * r_ring
            gy = by + math.sin(a) * r_ring
            gz = bz - layer * 0.078
            add_faceted_cluster(
                bm, (gx, gy, gz), 0.072 - layer * 0.006, subdiv=1,
                scale=(1.0, 1.0, 1.08), jitter=0.0, rng=rng, mat_idx=2, smooth=True
            )

    bm.to_mesh(mesh)
    bm.free()

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        export_yup=True,
        export_materials='EXPORT',
    )
    print(f"[OK] Exported {out_path}")


def build_gold_outcrop_glb(out_path):
    clear_scene()
    rng = random.Random(20261230)

    # Dark cool slate rock for unmistakable contrast with gleaming metallic gold ore!
    mat_rock = make_mat("Mat_OreRock", (0.18, 0.22, 0.28), roughness=0.86, metallic=0.05)
    mat_gold = make_mat(
        "Mat_GoldVein", (1.00, 0.82, 0.26),
        roughness=0.22, metallic=0.88,
        emission=(1.00, 0.78, 0.18), emission_strength=0.32
    )

    mesh = bpy.data.meshes.new("ResourceGoldOutcrop")
    obj = bpy.data.objects.new("ResourceGoldOutcrop", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_rock)  # 0
    obj.data.materials.append(mat_gold)  # 1

    bm = bmesh.new()

    # 1. Sculpted faceted craggy dark-slate granite outcrop
    rocks = [
        ((0.0, 0.0, 0.62), 0.82, (1.12, 0.96, 1.18), 0.22),
        ((0.68, 0.22, 0.38), 0.50, (1.10, 0.92, 0.92), 0.20),
        ((-0.62, -0.20, 0.42), 0.54, (1.05, 1.08, 0.96), 0.22),
        ((0.16, -0.58, 0.34), 0.46, (1.12, 0.95, 0.84), 0.18),
        ((-0.22, 0.54, 0.36), 0.44, (1.06, 1.02, 0.88), 0.18),
    ]
    for center, rad, sc, jit in rocks:
        res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=rad)
        for v in res["verts"]:
            p = v.co.copy()
            p *= (1.0 + rng.uniform(-jit, jit))
            p.x *= sc[0]
            p.y *= sc[1]
            p.z *= sc[2]
            if p.z < -center[2] * 0.6:
                p.z *= 0.55
            v.co = p + Vector(center)
        for v in res["verts"]:
            for f in v.link_faces:
                f.material_index = 0
                f.smooth = False

    # 2. BOLD protruding gleaming metallic gold ore veins & chunky crystal nuggets on ALL visible sunlit sides!
    gold_veins = [
        # Crown & upper spire gold veins (unmistakable from tactical & wide top-down cameras!)
        ((0.00, 0.00, 1.48), 0.34, (1.35, 1.10, 0.92), (0.2, 0.3, 0.4)),
        ((0.46, 0.36, 1.08), 0.30, (1.55, 0.72, 0.78), (0.3, 0.5, 0.4)),
        ((-0.48, 0.38, 1.02), 0.28, (1.50, 0.70, 0.75), (-0.4, 0.4, -0.5)),
        ((0.18, -0.56, 1.06), 0.30, (1.55, 0.75, 0.78), (0.4, -0.3, 0.7)),
        ((-0.44, -0.42, 0.98), 0.28, (1.45, 0.68, 0.72), (-0.3, -0.4, 0.3)),
        # Chunky protruding gold nuggets bursting out of the flanking boulders
        ((0.88, 0.32, 0.66), 0.28, (1.22, 0.95, 0.92), (0.1, 0.4, 0.2)),
        ((-0.82, -0.28, 0.72), 0.28, (1.25, 0.92, 0.95), (-0.2, 0.3, 0.6)),
        ((0.28, -0.78, 0.58), 0.26, (1.25, 0.88, 0.86), (0.3, -0.2, 0.4)),
        ((-0.30, 0.74, 0.62), 0.26, (1.22, 0.92, 0.88), (-0.3, 0.2, -0.3)),
        # Scattered natural gold ore chunks nestled around the base
        ((0.55, -0.62, 0.28), 0.22, (1.20, 0.95, 0.80), (0.2, 0.1, 0.5)),
        ((-0.58, 0.48, 0.26), 0.22, (1.15, 1.00, 0.82), (-0.2, 0.2, -0.4)),
    ]
    for center, rad, sc, rot_e in gold_veins:
        res = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rad)
        rot_m = Euler(rot_e, 'XYZ').to_matrix()
        for v in res["verts"]:
            p = v.co.copy()
            p *= (1.0 + rng.uniform(-0.12, 0.14))
            p.x *= sc[0]
            p.y *= sc[1]
            p.z *= sc[2]
            v.co = (rot_m @ p) + Vector(center)
        for v in res["verts"]:
            for f in v.link_faces:
                f.material_index = 1
                f.smooth = False

    bm.to_mesh(mesh)
    bm.free()

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format='GLB',
        export_yup=True,
        export_materials='EXPORT',
    )
    print(f"[OK] Exported {out_path}")


if __name__ == "__main__":
    base = r"C:\Repo\ahuelsmann\Civitas-wt\feat-civitas-3-12x12-slice\src\Civitas.Client.V3\hex_12x12_varA\godot\assets\meshes"
    build_grapevine_glb(base + r"\resource_grapevine.glb")
    build_gold_outcrop_glb(base + r"\resource_gold_outcrop.glb")
