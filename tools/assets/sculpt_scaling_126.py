# Civitas #126 — Grand Scaling Handcrafted 3D Assets + Maintainer Visual Refinements
# Blender 5.3.1 headless sculptor exporting:
#   - 8 New 3D Resources (assets/glb/):
#       res_tea_terraces.glb, res_coffee_shrubs.glb, res_cocoa_pods.glb, res_silk_cocoons.glb,
#       res_salt_crystals.glb, res_obsidian_spires.glb, res_truffle_mounds.glb, res_ivory_tusks.glb
#   - 4 New Biome Landmarks (assets/glb/):
#       prop_heather_tuft.glb, prop_edelweiss_alpine.glb, prop_cypress_swamp.glb, prop_ice_arch.glb
#   - 2 New Articulated Living Wildlife with UV2 wing-flap weights (assets/wildlife/):
#       wildlife_butterfly.glb, wildlife_seagull.glb
#   - Maintainer Visual Fixes (assets/glb/):
#       res_crabs_cluster.glb     (sleek articulated coastal crab with UV2 leg/claw weights!)
#       prop_volcanic_caldera.glb (jagged asymmetrical craggy dark-basalt volcanic peak — NO frosted donut!)
#
# Run headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python tools/assets/sculpt_scaling_126.py

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(os.path.dirname(SCRIPT_DIR))
GODOT_DIR = os.path.join(REPO_ROOT, "src", "Civitas.Rendering.Godot")
GLB_DIR = os.path.join(GODOT_DIR, "assets", "glb")
WILDLIFE_DIR = os.path.join(GODOT_DIR, "assets", "wildlife")
os.makedirs(GLB_DIR, exist_ok=True)
os.makedirs(WILDLIFE_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_vcol_material(name, roughness=0.58, metallic=0.0, emission_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "Color"
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    if emission_strength > 0.0:
        nt.links.new(vcol.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def paint_verts(bm, verts, col_layer, color_fn, uv2_layer=None, uv2_fn=None):
    vert_set = set(verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            for loop in f.loops:
                c = color_fn(loop.vert.co)
                loop[col_layer] = (clamp(c[0], 0.0, 1.0), clamp(c[1], 0.0, 1.0), clamp(c[2], 0.0, 1.0), 1.0)
                if uv2_layer is not None and uv2_fn is not None:
                    loop[uv2_layer].uv = uv2_fn(loop.vert.co)


def add_icosphere(bm, center, radii, rot=(0.0, 0.0, 0.0), subdivs=1, jitter=0.0, seed=0):
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    rng = random.Random(seed)
    rm = Euler(rot, "XYZ").to_matrix()
    for v in ret["verts"]:
        p = v.co.copy()
        j = 1.0 + (rng.uniform(-jitter, jitter) if jitter > 0.0 else 0.0)
        local = Vector((p.x * radii[0] * j, p.y * radii[1] * j, p.z * radii[2] * j))
        v.co = Vector(center) + rm @ local
    return ret["verts"]


def add_crystal(bm, base_pos, radius, height, rot=(0.0, 0.0, 0.0), sides=5):
    rm = Euler(rot, "XYZ").to_matrix()
    bp = Vector(base_pos)
    ring_b, ring_m = [], []
    for i in range(sides):
        ang = (i / float(sides)) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        ring_b.append(bm.verts.new(bp + rm @ Vector((ca * radius, sa * radius, 0.0))))
        ring_m.append(bm.verts.new(bp + rm @ Vector((ca * radius * 0.78, sa * radius * 0.78, height * 0.68))))
    apex = bm.verts.new(bp + rm @ Vector((0.0, 0.0, height)))
    base_c = bm.verts.new(bp)
    for i in range(sides):
        inext = (i + 1) % sides
        bm.faces.new((ring_b[i], ring_b[inext], ring_m[inext], ring_m[i]))
        bm.faces.new((ring_m[i], ring_m[inext], apex))
        bm.faces.new((base_c, ring_b[inext], ring_b[i]))
    return ring_b + ring_m + [apex, base_c]


def add_tapered_tube(bm, p0, p1, r0, r1, segs=6, cap_top=True, cap_bot=False):
    v0, v1 = Vector(p0), Vector(p1)
    vec = v1 - v0
    if vec.length < 1e-4:
        return []
    z_ax = vec.normalized()
    up = Vector((0.0, 0.0, 1.0)) if abs(z_ax.z) < 0.92 else Vector((1.0, 0.0, 0.0))
    x_ax = up.cross(z_ax).normalized()
    y_ax = z_ax.cross(x_ax).normalized()
    ring0, ring1 = [], []
    for i in range(segs):
        ang = (i / float(segs)) * math.tau
        d = x_ax * math.cos(ang) + y_ax * math.sin(ang)
        ring0.append(bm.verts.new(v0 + d * r0))
        ring1.append(bm.verts.new(v1 + d * r1))
    for i in range(segs):
        inext = (i + 1) % segs
        bm.faces.new((ring0[i], ring0[inext], ring1[inext], ring1[i]))
    if cap_top:
        bm.faces.new(ring1)
    if cap_bot:
        bm.faces.new(list(reversed(ring0)))
    return ring0 + ring1


def add_curved_tube(bm, points, radii, segs=6, cap_top=True):
    rings = []
    n = len(points)
    for i in range(n):
        p = Vector(points[i])
        if i == 0:
            tan = (Vector(points[1]) - p).normalized()
        elif i == n - 1:
            tan = (p - Vector(points[i - 1])).normalized()
        else:
            tan = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        up = Vector((0.0, 0.0, 1.0)) if abs(tan.z) < 0.92 else Vector((1.0, 0.0, 0.0))
        x_ax = up.cross(tan).normalized()
        y_ax = tan.cross(x_ax).normalized()
        ring = []
        r = radii[i]
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            ring.append(bm.verts.new(p + (x_ax * math.cos(ang) + y_ax * math.sin(ang)) * r))
        rings.append(ring)
    for i in range(n - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
    if cap_top:
        bm.faces.new(rings[-1])
    return [v for r in rings for v in r]


def finalize_and_export(bm, obj_name, mat, out_dir, filename, smooth=False, has_uv2=False):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv1 = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        f.smooth = smooth
        for loop in f.loops:
            v = loop.vert
            loop[uv1].uv = (clamp(v.co.x * 0.35 + 0.5, 0.0, 1.0), clamp(v.co.y * 0.35 + 0.5, 0.0, 1.0))

    mesh = bpy.data.meshes.new(f"{obj_name}Mesh")
    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.collection.objects.link(obj)
    bm.to_mesh(mesh)
    bm.free()

    for ca in list(mesh.color_attributes):
        if ca.name != "Color":
            mesh.color_attributes.remove(ca)
    if "Color" in mesh.color_attributes:
        idx = mesh.color_attributes.find("Color")
        mesh.color_attributes.active_color_index = idx
        mesh.color_attributes.render_color_index = idx

    if has_uv2 and len(mesh.uv_layers) >= 2:
        mesh.uv_layers.active_index = 0

    mesh.materials.append(mat)
    path = os.path.join(out_dir, filename)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_vertex_color="MATERIAL",
        export_all_vertex_colors=False,
        export_apply=True,
    )
    tris = sum(max(1, len(p.vertices) - 2) for p in mesh.polygons)
    print(f"[Sculpt126] {filename:<30} ({tris:3d} tris)")


# =============================================================================
# 1. EIGHT NEW HANDCRAFTED 3D NATURAL RESOURCES (rooted -0.15 m skirts!)
# =============================================================================
def build_tea_terraces():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    # Stepped earthy loam terrace base (-0.16 m skirt)
    base_v = add_icosphere(bm, (0.0, 0.0, 0.02), (0.95, 0.78, 0.24), subdivs=1, jitter=0.08, seed=101)
    paint_verts(bm, base_v, col, lambda p: (0.28, 0.21, 0.14))
    # 3 curved rows of lush bright-emerald manicured tea-bush hedges
    bush_v = []
    for row_i, (ry, rz, rad) in enumerate([(-0.36, 0.16, 0.72), (0.02, 0.26, 0.68), (0.38, 0.36, 0.56)]):
        for k in range(5):
            t = (k - 2) / 2.0
            bx = t * rad
            by = ry + 0.12 * (1.0 - t * t)
            bush_v += add_icosphere(bm, (bx, by, rz), (0.24, 0.18, 0.17), (0.0, 0.0, t * 0.35), subdivs=1, jitter=0.12, seed=110 + row_i * 7 + k)
    paint_verts(bm, bush_v, col, lambda p: (
        0.16 + 0.28 * clamp((p.z - 0.10) / 0.45, 0.0, 1.0),
        0.44 + 0.34 * clamp((p.z - 0.10) / 0.45, 0.0, 1.0),
        0.14 + 0.10 * clamp((p.z - 0.10) / 0.45, 0.0, 1.0),
    ))
    finalize_and_export(bm, "TeaTerraces", make_vcol_material("TeaMat", 0.68), GLB_DIR, "res_tea_terraces.glb", smooth=True)


def build_coffee_shrubs():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    base_v = add_icosphere(bm, (0.0, 0.0, -0.02), (0.68, 0.62, 0.18), subdivs=1, jitter=0.10, seed=120)
    paint_verts(bm, base_v, col, lambda p: (0.26, 0.18, 0.12))
    trunk_v, leaf_v, berry_v = [], [], []
    shrubs = [(0.0, 0.0, 0.68), (-0.34, 0.20, 0.50), (0.32, -0.18, 0.54)]
    for si, (sx, sy, sh) in enumerate(shrubs):
        trunk_v += add_tapered_tube(bm, (sx, sy, -0.15), (sx, sy, sh * 0.65), 0.055, 0.032, segs=5)
        leaf_v += add_icosphere(bm, (sx, sy, sh * 0.72), (0.28, 0.26, 0.24), subdivs=1, jitter=0.14, seed=125 + si)
        for bi in range(4):
            ang = bi * 1.57 + si * 0.8
            berry_v += add_icosphere(bm, (sx + math.cos(ang) * 0.24, sy + math.sin(ang) * 0.24, sh * 0.72 + (bi % 2) * 0.07), (0.055, 0.055, 0.055), subdivs=1, seed=130 + bi)
    paint_verts(bm, trunk_v, col, lambda p: (0.32, 0.22, 0.14))
    paint_verts(bm, leaf_v, col, lambda p: (0.10, 0.34 + 0.14 * clamp(p.z, 0.0, 1.0), 0.12))
    paint_verts(bm, berry_v, col, lambda p: (0.78, 0.14, 0.12))
    finalize_and_export(bm, "CoffeeShrubs", make_vcol_material("CoffeeMat", 0.52), GLB_DIR, "res_coffee_shrubs.glb", smooth=True)


def build_cocoa_pods():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    base_v = add_icosphere(bm, (0.0, 0.0, -0.02), (0.58, 0.54, 0.18), subdivs=1, jitter=0.12, seed=140)
    paint_verts(bm, base_v, col, lambda p: (0.24, 0.17, 0.11))
    trunk_v = add_curved_tube(bm, [(0.0, 0.0, -0.16), (0.04, 0.02, 0.32), (-0.02, 0.04, 0.72)], [0.11, 0.085, 0.055], segs=6)
    paint_verts(bm, trunk_v, col, lambda p: (0.30, 0.20, 0.13))
    canopy_v = add_icosphere(bm, (0.0, 0.02, 0.88), (0.46, 0.42, 0.26), subdivs=1, jitter=0.15, seed=141)
    canopy_v += add_icosphere(bm, (0.24, -0.14, 0.76), (0.28, 0.26, 0.18), subdivs=1, jitter=0.14, seed=142)
    paint_verts(bm, canopy_v, col, lambda p: (0.12, 0.36 + 0.16 * clamp(p.z - 0.5, 0.0, 1.0), 0.14))
    pod_v = []
    for pi, (px, py, pz, rot) in enumerate([
        (0.14, 0.06, 0.42, (0.2, 0.4, 0.3)),
        (-0.13, -0.07, 0.34, (-0.3, -0.2, 1.1)),
        (0.05, -0.14, 0.52, (0.4, -0.3, 2.0)),
        (-0.08, 0.13, 0.56, (-0.2, 0.3, 2.8)),
        (0.26, 0.18, 0.10, (1.1, 0.2, 0.6)),
    ]):
        pod_v += add_icosphere(bm, (px, py, pz), (0.075, 0.075, 0.14), rot, subdivs=1, jitter=0.06, seed=145 + pi)
    paint_verts(bm, pod_v, col, lambda p: (0.76, 0.42 + 0.22 * clamp(p.z, 0.0, 1.0), 0.10))
    finalize_and_export(bm, "CocoaPods", make_vcol_material("CocoaMat", 0.54), GLB_DIR, "res_cocoa_pods.glb", smooth=True)


def build_silk_cocoons():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    base_v = add_icosphere(bm, (0.0, 0.0, -0.02), (0.64, 0.58, 0.18), subdivs=1, jitter=0.10, seed=150)
    paint_verts(bm, base_v, col, lambda p: (0.26, 0.22, 0.15))
    branch_v = add_curved_tube(bm, [(0.0, 0.0, -0.16), (-0.06, 0.04, 0.35), (0.14, -0.06, 0.72)], [0.09, 0.065, 0.035], segs=6)
    branch_v += add_curved_tube(bm, [(-0.04, 0.02, 0.38), (-0.32, 0.14, 0.62)], [0.05, 0.025], segs=5)
    paint_verts(bm, branch_v, col, lambda p: (0.36, 0.26, 0.18))
    leaf_v = add_icosphere(bm, (0.16, -0.06, 0.80), (0.34, 0.30, 0.20), subdivs=1, jitter=0.14, seed=151)
    leaf_v += add_icosphere(bm, (-0.32, 0.14, 0.68), (0.26, 0.24, 0.18), subdivs=1, jitter=0.14, seed=152)
    paint_verts(bm, leaf_v, col, lambda p: (0.24, 0.48, 0.20))
    cocoon_v = []
    for ci, (cx, cy, cz) in enumerate([(0.24, 0.08, 0.56), (-0.24, 0.16, 0.46), (0.08, -0.18, 0.54), (-0.12, -0.10, 0.44), (0.18, 0.18, 0.42)]):
        cocoon_v += add_icosphere(bm, (cx, cy, cz), (0.075, 0.075, 0.115), subdivs=1, seed=155 + ci)
    paint_verts(bm, cocoon_v, col, lambda p: (0.96, 0.94, 0.84))
    finalize_and_export(bm, "SilkCocoons", make_vcol_material("SilkMat", 0.36, emission_strength=0.06), GLB_DIR, "res_silk_cocoons.glb", smooth=True)


def build_salt_crystals():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    crust_v = add_icosphere(bm, (0.0, 0.0, -0.02), (0.82, 0.74, 0.18), subdivs=1, jitter=0.14, seed=160)
    paint_verts(bm, crust_v, col, lambda p: (0.82, 0.84, 0.86))
    crys_v = []
    for pos, r, h, rot in [
        ((0.0, 0.0, 0.06), 0.28, 0.62, (0.04, -0.05, 0.2)),
        ((-0.34, 0.18, 0.04), 0.20, 0.44, (-0.12, 0.10, 0.9)),
        ((0.32, -0.16, 0.04), 0.22, 0.48, (0.10, -0.12, 1.7)),
        ((0.10, 0.30, 0.02), 0.16, 0.36, (-0.08, -0.08, 2.4)),
        ((-0.18, -0.28, 0.02), 0.17, 0.38, (0.08, 0.12, 0.5)),
    ]:
        crys_v += add_crystal(bm, pos, r, h, rot, sides=4)
    paint_verts(bm, crys_v, col, lambda p: (
        0.90 + 0.09 * clamp(p.z / 0.65, 0.0, 1.0),
        0.92 + 0.07 * clamp(p.z / 0.65, 0.0, 1.0),
        0.95 + 0.05 * clamp(p.z / 0.65, 0.0, 1.0),
    ))
    finalize_and_export(bm, "SaltCrystals", make_vcol_material("SaltMat", 0.18, metallic=0.04, emission_strength=0.04), GLB_DIR, "res_salt_crystals.glb", smooth=False)


def build_obsidian_spires():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    base_v = add_icosphere(bm, (0.0, 0.0, 0.04), (0.72, 0.64, 0.26), subdivs=1, jitter=0.22, seed=170)
    paint_verts(bm, base_v, col, lambda p: (0.08, 0.08, 0.10))
    spire_v = []
    for pos, r, h, rot in [
        ((0.0, 0.0, 0.08), 0.22, 0.96, (0.08, -0.06, 0.1)),
        ((-0.26, 0.16, 0.04), 0.16, 0.68, (-0.22, -0.18, 0.8)),
        ((0.28, -0.12, 0.04), 0.17, 0.74, (0.20, 0.24, 1.9)),
        ((-0.08, -0.26, 0.02), 0.13, 0.52, (-0.28, 0.14, 2.7)),
        ((0.16, 0.24, 0.02), 0.13, 0.50, (0.24, -0.20, 1.2)),
    ]:
        spire_v += add_crystal(bm, pos, r, h, rot, sides=5)
    paint_verts(bm, spire_v, col, lambda p: (
        0.04 + 0.10 * clamp(p.z / 1.0, 0.0, 1.0),
        0.03 + 0.07 * clamp(p.z / 1.0, 0.0, 1.0),
        0.08 + 0.18 * clamp(p.z / 1.0, 0.0, 1.0),
    ))
    finalize_and_export(bm, "ObsidianSpires", make_vcol_material("ObsidianMat", 0.10, metallic=0.35), GLB_DIR, "res_obsidian_spires.glb", smooth=False)


def build_truffle_mounds():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    mound_v = add_icosphere(bm, (0.0, 0.0, 0.06), (0.76, 0.68, 0.26), subdivs=1, jitter=0.16, seed=180)
    mound_v += add_icosphere(bm, (0.34, -0.18, 0.02), (0.42, 0.36, 0.20), subdivs=1, jitter=0.16, seed=181)
    paint_verts(bm, mound_v, col, lambda p: (
        0.16 + 0.10 * clamp((p.z + 0.10) * 2.5, 0.0, 1.0),
        0.28 + 0.14 * clamp((p.z + 0.10) * 2.5, 0.0, 1.0),
        0.10,
    ))
    truff_v = []
    for ti, (tx, ty, tz, rx) in enumerate([
        (0.06, 0.04, 0.26, 0.14),
        (-0.22, 0.14, 0.20, 0.11),
        (0.26, -0.12, 0.18, 0.10),
        (-0.10, -0.22, 0.19, 0.095),
    ]):
        truff_v += add_icosphere(bm, (tx, ty, tz), (rx, rx * 0.9, rx * 0.82), subdivs=1, jitter=0.20, seed=185 + ti)
    paint_verts(bm, truff_v, col, lambda p: (0.20, 0.14, 0.10))
    finalize_and_export(bm, "TruffleMounds", make_vcol_material("TruffleMat", 0.72), GLB_DIR, "res_truffle_mounds.glb", smooth=True)


def build_ivory_tusks():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    rock_v = add_icosphere(bm, (0.0, 0.0, 0.02), (0.72, 0.60, 0.22), subdivs=1, jitter=0.16, seed=190)
    paint_verts(bm, rock_v, col, lambda p: (0.52, 0.42, 0.28))
    tusk_v = []
    tusk_v += add_curved_tube(bm, [(-0.22, 0.0, 0.06), (-0.36, 0.10, 0.34), (-0.26, 0.22, 0.64), (-0.08, 0.28, 0.82)], [0.09, 0.075, 0.048, 0.014], segs=6)
    tusk_v += add_curved_tube(bm, [(0.20, -0.04, 0.06), (0.34, 0.08, 0.30), (0.24, 0.20, 0.56), (0.08, 0.26, 0.72)], [0.085, 0.070, 0.044, 0.012], segs=6)
    paint_verts(bm, tusk_v, col, lambda p: (
        0.92 + 0.06 * clamp(p.z / 0.85, 0.0, 1.0),
        0.88 + 0.08 * clamp(p.z / 0.85, 0.0, 1.0),
        0.74 + 0.12 * clamp(p.z / 0.85, 0.0, 1.0),
    ))
    finalize_and_export(bm, "IvoryTusks", make_vcol_material("IvoryMat", 0.32), GLB_DIR, "res_ivory_tusks.glb", smooth=True)


# =============================================================================
# 2. FOUR NEW BIOME LANDMARKS (rooted -0.15 m skirts!)
# =============================================================================
def build_heather_tuft():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    base_v = add_icosphere(bm, (0.0, 0.0, 0.02), (0.58, 0.54, 0.20), subdivs=1, jitter=0.16, seed=201)
    paint_verts(bm, base_v, col, lambda p: (0.18, 0.28, 0.14))
    bloom_v = []
    for i in range(7):
        ang = (i / 7.0) * math.tau
        rad = 0.0 if i == 0 else 0.30
        bloom_v += add_icosphere(bm, (math.cos(ang) * rad, math.sin(ang) * rad, 0.20 + (i % 2) * 0.06), (0.20, 0.18, 0.16), subdivs=1, jitter=0.16, seed=205 + i)
    paint_verts(bm, bloom_v, col, lambda p: (
        0.58 + 0.24 * clamp(p.z / 0.38, 0.0, 1.0),
        0.22 + 0.18 * clamp(p.z / 0.38, 0.0, 1.0),
        0.64 + 0.24 * clamp(p.z / 0.38, 0.0, 1.0),
    ))
    finalize_and_export(bm, "HeatherTuft", make_vcol_material("HeatherMat", 0.72), GLB_DIR, "prop_heather_tuft.glb", smooth=True)


def build_edelweiss_alpine():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    base_v = add_icosphere(bm, (0.0, 0.0, 0.02), (0.48, 0.44, 0.18), subdivs=1, jitter=0.14, seed=210)
    paint_verts(bm, base_v, col, lambda p: (0.22, 0.38, 0.20))
    star_v, center_v = [], []
    for fi, (fx, fy, fz) in enumerate([(0.0, 0.0, 0.32), (-0.22, 0.14, 0.24), (0.20, -0.14, 0.26), (-0.12, -0.20, 0.22), (0.18, 0.18, 0.23)]):
        for pi in range(5):
            ang = (pi / 5.0) * math.tau + fi * 0.4
            star_v += add_icosphere(bm, (fx + math.cos(ang) * 0.09, fy + math.sin(ang) * 0.09, fz), (0.06, 0.032, 0.025), (0.0, 0.0, ang), subdivs=1, seed=215 + fi)
        center_v += add_icosphere(bm, (fx, fy, fz + 0.015), (0.042, 0.042, 0.032), subdivs=1, seed=220 + fi)
    paint_verts(bm, star_v, col, lambda p: (0.95, 0.96, 0.94))
    paint_verts(bm, center_v, col, lambda p: (0.92, 0.78, 0.24))
    finalize_and_export(bm, "EdelweissAlpine", make_vcol_material("EdelweissMat", 0.62), GLB_DIR, "prop_edelweiss_alpine.glb", smooth=True)


def build_cypress_swamp():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    # Flared buttress trunk + cypress knees rooted down to -0.18 m
    trunk_v = add_curved_tube(bm, [(0.0, 0.0, -0.18), (0.02, 0.0, 0.22), (-0.02, 0.02, 0.75), (0.0, 0.0, 1.38)], [0.24, 0.13, 0.08, 0.04], segs=7)
    for ki in range(4):
        ang = ki * 1.57 + 0.4
        trunk_v += add_tapered_tube(bm, (math.cos(ang) * 0.36, math.sin(ang) * 0.36, -0.16), (math.cos(ang) * 0.34, math.sin(ang) * 0.34, 0.24), 0.06, 0.025, segs=5)
    paint_verts(bm, trunk_v, col, lambda p: (0.28, 0.22, 0.17))
    canopy_v = []
    for ci, (cx, cy, cz, rx, rz) in enumerate([
        (0.0, 0.0, 1.36, 0.56, 0.26),
        (-0.34, 0.18, 1.12, 0.40, 0.20),
        (0.32, -0.16, 1.18, 0.42, 0.22),
        (0.08, 0.26, 1.24, 0.34, 0.18),
    ]):
        canopy_v += add_icosphere(bm, (cx, cy, cz), (rx, rx * 0.92, rz), subdivs=1, jitter=0.14, seed=230 + ci)
    paint_verts(bm, canopy_v, col, lambda p: (
        0.14 + 0.14 * clamp((p.z - 0.95) / 0.60, 0.0, 1.0),
        0.30 + 0.20 * clamp((p.z - 0.95) / 0.60, 0.0, 1.0),
        0.18 + 0.12 * clamp((p.z - 0.95) / 0.60, 0.0, 1.0),
    ))
    finalize_and_export(bm, "CypressSwamp", make_vcol_material("CypressMat", 0.72), GLB_DIR, "prop_cypress_swamp.glb", smooth=True)


def build_ice_arch():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    arch_pts = [
        (-0.88, 0.0, -0.18), (-0.82, 0.02, 0.36), (-0.56, 0.04, 0.86),
        (0.0, 0.0, 1.08),
        (0.56, -0.04, 0.84), (0.82, -0.02, 0.34), (0.88, 0.0, -0.18),
    ]
    arch_r = [0.34, 0.28, 0.22, 0.20, 0.22, 0.28, 0.34]
    arch_v = add_curved_tube(bm, arch_pts, arch_r, segs=6, cap_top=False)
    arch_v += add_crystal(bm, (-0.78, 0.18, 0.0), 0.16, 0.56, (0.12, -0.14, 0.4), sides=5)
    arch_v += add_crystal(bm, (0.76, -0.16, 0.0), 0.15, 0.50, (-0.14, 0.16, 1.3), sides=5)
    paint_verts(bm, arch_v, col, lambda p: (
        0.48 + 0.44 * clamp((p.z + 0.10) / 1.25, 0.0, 1.0),
        0.76 + 0.22 * clamp((p.z + 0.10) / 1.25, 0.0, 1.0),
        0.92 + 0.08 * clamp((p.z + 0.10) / 1.25, 0.0, 1.0),
    ))
    finalize_and_export(bm, "IceArch", make_vcol_material("IceArchMat", 0.16, metallic=0.05, emission_strength=0.10), GLB_DIR, "prop_ice_arch.glb", smooth=False)


# =============================================================================
# 3. TWO NEW ARTICULATED LIVING WILDLIFE (UV2 wing-flap weights, +Z facing!)
#    Note: Blender +Y exports to Godot -Z, so Blender -Y = Godot +Z!
# =============================================================================
def build_butterfly():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    bm.loops.layers.uv.new("UVMap")
    uv2 = bm.loops.layers.uv.new("UVMap2")

    # Slender dark body along -Y (Godot +Z)
    body_v = add_icosphere(bm, (0.0, 0.0, 0.0), (0.045, 0.22, 0.045), subdivs=1, seed=250)
    paint_verts(bm, body_v, col, lambda p: (0.12, 0.10, 0.10), uv2, lambda p: (0.0, 0.0))

    # Vivid Monarch-orange & golden-azure wings with UV2=(±1.0, dist_from_body)
    for side in (-1.0, 1.0):
        # Upper forewing
        v0 = bm.verts.new((side * 0.04, -0.06, 0.01))
        v1 = bm.verts.new((side * 0.42, -0.24, 0.08))
        v2 = bm.verts.new((side * 0.48, 0.02, 0.06))
        v3 = bm.verts.new((side * 0.04, 0.05, 0.01))
        # Lower hindwing
        v4 = bm.verts.new((side * 0.36, 0.16, 0.03))
        v5 = bm.verts.new((side * 0.18, 0.28, 0.01))
        v6 = bm.verts.new((side * 0.04, 0.16, 0.0))
        if side > 0:
            bm.faces.new((v0, v1, v2, v3))
            bm.faces.new((v3, v2, v4, v5, v6))
        else:
            bm.faces.new((v3, v2, v1, v0))
            bm.faces.new((v6, v5, v4, v2, v3))
        wverts = [v0, v1, v2, v3, v4, v5, v6]
        paint_verts(
            bm, wverts, col,
            lambda p: (
                0.96 if abs(p.x) < 0.34 else 0.14,
                0.56 if abs(p.x) < 0.34 else 0.12,
                0.10 if abs(p.x) < 0.34 else 0.16,
            ),
            uv2,
            lambda p, s=side: (s, clamp(abs(p.x) / 0.48, 0.0, 1.0)),
        )
    finalize_and_export(bm, "Butterfly", make_vcol_material("ButterflyMat", 0.42, emission_strength=0.14), WILDLIFE_DIR, "wildlife_butterfly.glb", smooth=False, has_uv2=True)


def build_seagull():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    bm.loops.layers.uv.new("UVMap")
    uv2 = bm.loops.layers.uv.new("UVMap2")

    # Sleek white fuselage facing -Y (Godot +Z)
    body_v = add_icosphere(bm, (0.0, 0.0, 0.0), (0.11, 0.34, 0.10), subdivs=1, seed=260)
    head_v = add_icosphere(bm, (0.0, -0.32, 0.06), (0.08, 0.10, 0.08), subdivs=1, seed=261)
    beak_v = add_tapered_tube(bm, (0.0, -0.39, 0.05), (0.0, -0.52, 0.03), 0.028, 0.008, segs=5)
    tail_v = add_icosphere(bm, (0.0, 0.34, 0.02), (0.12, 0.14, 0.025), subdivs=1, seed=262)
    paint_verts(bm, body_v + head_v, col, lambda p: (0.96, 0.97, 0.98), uv2, lambda p: (0.0, 0.0))
    paint_verts(bm, beak_v, col, lambda p: (0.94, 0.68, 0.14), uv2, lambda p: (0.5, 0.3))
    paint_verts(bm, tail_v, col, lambda p: (0.92, 0.94, 0.96), uv2, lambda p: (0.5, 0.5))

    # Swept gull wings with dark slate-grey wingtips and UV2=(±1.0, span_weight)
    for side in (-1.0, 1.0):
        w_in = add_icosphere(bm, (side * 0.30, -0.04, 0.05), (0.28, 0.12, 0.028), (0.0, side * -0.14, side * 0.16), subdivs=1, seed=265)
        w_out = add_icosphere(bm, (side * 0.72, 0.04, 0.02), (0.28, 0.085, 0.020), (0.0, side * 0.18, side * -0.22), subdivs=1, seed=266)
        paint_verts(
            bm, w_in, col,
            lambda p: (0.86, 0.89, 0.93),
            uv2,
            lambda p, s=side: (s, clamp(abs(p.x) / 0.95, 0.0, 1.0)),
        )
        paint_verts(
            bm, w_out, col,
            lambda p: (0.24, 0.28, 0.34) if abs(p.x) > 0.72 else (0.76, 0.80, 0.86),
            uv2,
            lambda p, s=side: (s, clamp(abs(p.x) / 0.95, 0.0, 1.0)),
        )
    finalize_and_export(bm, "Seagull", make_vcol_material("SeagullMat", 0.52), WILDLIFE_DIR, "wildlife_seagull.glb", smooth=True, has_uv2=True)


# =============================================================================
# 4. MAINTAINER DETAIL FIX #1 — SLEEK ARTICULATED COASTAL CRAB (res_crabs_cluster.glb)
#    Replaces chunky static blob with an adorable finely proportioned articulated crab
#    with UV2 leg/claw weights for sideways scuttling & pincer waving!
# =============================================================================
def build_articulated_crab():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    bm.loops.layers.uv.new("UVMap")
    uv2 = bm.loops.layers.uv.new("UVMap2")

    # Smooth glossy rounded coral-red carapace (wider in X, sleek profile in Z)
    shell_v = add_icosphere(bm, (0.0, 0.0, 0.15), (0.28, 0.21, 0.10), subdivs=2, jitter=0.02, seed=270)
    paint_verts(bm, shell_v, col, lambda p: (
        0.84 + 0.12 * clamp(p.z / 0.24, 0.0, 1.0),
        0.22 + 0.14 * clamp(p.z / 0.24, 0.0, 1.0),
        0.14 + 0.06 * clamp(p.z / 0.24, 0.0, 1.0),
    ), uv2, lambda p: (0.0, 0.0))

    # Cute tiny eyestalks on front (-Y = Godot +Z)
    for side in (-1.0, 1.0):
        stalk_v = add_tapered_tube(bm, (side * 0.09, -0.17, 0.18), (side * 0.11, -0.22, 0.26), 0.018, 0.014, segs=5)
        eye_v = add_icosphere(bm, (side * 0.11, -0.23, 0.27), (0.026, 0.026, 0.026), subdivs=1, seed=272)
        paint_verts(bm, stalk_v, col, lambda p: (0.88, 0.34, 0.20), uv2, lambda p: (0.0, 0.0))
        paint_verts(bm, eye_v, col, lambda p: (0.06, 0.06, 0.08), uv2, lambda p: (0.0, 0.0))

    # 2 Raised Waving Pincers (UV2.x = 0.5 -> waves cheerfully when crab pauses!)
    for side in (-1.0, 1.0):
        arm_v = add_curved_tube(bm, [
            (side * 0.20, -0.12, 0.14),
            (side * 0.34, -0.24, 0.19),
            (side * 0.30, -0.36, 0.27),
        ], [0.036, 0.032, 0.042], segs=5)
        claw_top = add_icosphere(bm, (side * 0.26, -0.42, 0.31), (0.055, 0.095, 0.045), (0.25, 0.0, side * -0.4), subdivs=1, seed=275)
        claw_bot = add_icosphere(bm, (side * 0.25, -0.41, 0.24), (0.042, 0.078, 0.032), (-0.20, 0.0, side * -0.4), subdivs=1, seed=276)
        paint_verts(bm, arm_v + claw_top + claw_bot, col, lambda p: (
            0.92,
            0.28 + 0.22 * clamp((p.z - 0.15) / 0.20, 0.0, 1.0),
            0.14 + 0.10 * clamp((p.z - 0.15) / 0.20, 0.0, 1.0),
        ), uv2, lambda p: (0.5, clamp((abs(p.y) - 0.12) / 0.35, 0.0, 1.0)))

    # 8 Slender Curved Walking Legs (4 per side, UV2.x = ±1.0 for alternating scuttle!)
    for side in (-1.0, 1.0):
        for li, y_off in enumerate((-0.07, 0.01, 0.09, 0.16)):
            limb_group = side if (li % 2 == 0) else -side
            pts = [
                (side * 0.22, y_off, 0.12),
                (side * 0.38, y_off + 0.02, 0.16),
                (side * 0.48, y_off + 0.04, 0.07),
                (side * 0.52, y_off + 0.05, 0.00),
            ]
            leg_v = add_curved_tube(bm, pts, [0.022, 0.018, 0.013, 0.007], segs=5)
            paint_verts(bm, leg_v, col, lambda p: (0.76, 0.24, 0.14), uv2, lambda p, lg=limb_group: (lg, clamp((abs(p.x) - 0.20) / 0.34, 0.0, 1.0)))

    finalize_and_export(bm, "ArticulatedCrab", make_vcol_material("CrabMat", 0.26, metallic=0.05), GLB_DIR, "res_crabs_cluster.glb", smooth=True, has_uv2=True)


# =============================================================================
# 5. MAINTAINER VISUAL FIX #2 — JAGGED CRAGGY DARK-BASALT VOLCANO (prop_volcanic_caldera.glb)
#    Replaces frosted cinnamon donut with an asymmetrical, sharp-fluted charcoal-obsidian
#    volcanic peak + recessed caldera crater ready for crusted-basalt magma shader!
# =============================================================================
def build_jagged_volcanic_caldera():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    segs = 28
    rings_spec = [
        # (z, base_r, flute_amp, asym_x, asym_y)
        (-0.22, 1.72, 0.24, 0.06, -0.04),
        (0.18,  1.48, 0.22, 0.05, -0.03),
        (0.62,  1.16, 0.19, 0.03, -0.02),
        (1.04,  0.86, 0.15, -0.02, 0.02),
        (1.42,  0.60, 0.12, -0.03, 0.03),  # Jagged outer crater rim!
        (1.16,  0.38, 0.05, 0.0, 0.0),     # Recessed inner caldera throat
        (0.96,  0.14, 0.02, 0.0, 0.0),     # Deep crater floor
    ]

    rings = []
    for ri, (z_base, r_base, f_amp, ax, ay) in enumerate(rings_spec):
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            # Sharp asymmetrical fluted volcanic ridges & eroded gullies (NO smooth donut!)
            ridge1 = abs(math.cos(ang * 3.0 + 0.45))
            ridge2 = abs(math.sin(ang * 5.0 - 0.80))
            flute = (ridge1 * 0.62 + ridge2 * 0.38 - 0.48) * f_amp
            # Asymmetric peak height along crater rim (one side taller, one notched breach!)
            rim_jagged = 0.0
            if ri == 4:
                rim_jagged = 0.24 * math.sin(ang + 0.7) + 0.12 * math.cos(ang * 3.0 - 0.4) - 0.16 * math.exp(-((ang - 4.4) ** 2) / 0.22)
            elif ri == 3:
                rim_jagged = 0.10 * math.sin(ang + 0.7) + 0.06 * math.cos(ang * 5.0)
            r = max(0.08, r_base + flute)
            x = math.cos(ang) * r + ax
            y = math.sin(ang) * r + ay
            z = z_base + rim_jagged
            ring.append(bm.verts.new((x, y, z)))
        rings.append(ring)

    for ri in range(len(rings) - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((rings[ri][s], rings[ri][sn], rings[ri + 1][sn], rings[ri + 1][s]))
    # Cap deep crater floor
    floor_c = bm.verts.new((0.0, 0.0, 0.94))
    for s in range(segs):
        sn = (s + 1) % segs
        bm.faces.new((rings[-1][s], rings[-1][sn], floor_c))

    # Add 3 craggy secondary basalt buttress spires on the lower flanks for strong asymmetrical silhouette
    all_verts = [v for r in rings for v in r] + [floor_c]
    for bi, (bx, by, br, bh, brot) in enumerate([
        (0.95, 0.55, 0.36, 0.82, (0.18, -0.22, 0.5)),
        (-1.02, -0.34, 0.32, 0.74, (-0.16, 0.24, 1.8)),
        (0.28, -1.04, 0.30, 0.66, (0.20, 0.15, 2.7)),
    ]):
        all_verts += add_crystal(bm, (bx, by, -0.18), br, bh, brot, sides=6)

    # Dark charcoal-basalt & obsidian weathered palette (NO white frosting, NO cinnamon stripes!)
    def volcano_color(p):
        r_xy = math.hypot(p.x, p.y)
        # Subtle warm dark-ember tint deep inside the crater throat only
        if r_xy < 0.42 and p.z > 0.88 and p.z < 1.24:
            t_in = clamp((0.42 - r_xy) / 0.30, 0.0, 1.0)
            return (0.16 + 0.36 * t_in, 0.07 + 0.08 * t_in, 0.06)
        h_t = clamp((p.z + 0.20) / 1.85, 0.0, 1.0)
        # Fluted charcoal-obsidian rock with cool slate highlights on sharp ridges
        n = 0.5 + 0.5 * math.sin(p.x * 5.2 + p.y * 4.7 + p.z * 3.1)
        base = 0.07 + 0.08 * h_t + 0.04 * n
        return (base * 1.04, base * 0.98, base * 1.06)

    paint_verts(bm, all_verts, col, volcano_color)
    finalize_and_export(bm, "VolcanicCaldera", make_vcol_material("VolcanicBasaltMat", roughness=0.78, metallic=0.06), GLB_DIR, "prop_volcanic_caldera.glb", smooth=False)


if __name__ == "__main__":
    build_tea_terraces()
    build_coffee_shrubs()
    build_cocoa_pods()
    build_silk_cocoons()
    build_salt_crystals()
    build_obsidian_spires()
    build_truffle_mounds()
    build_ivory_tusks()

    build_heather_tuft()
    build_edelweiss_alpine()
    build_cypress_swamp()
    build_ice_arch()

    build_butterfly()
    build_seagull()

    build_articulated_crab()
    build_jagged_volcanic_caldera()
    print("[Sculpt126] All 16 handcrafted Blender 5.3.1 GLB assets exported successfully!")
