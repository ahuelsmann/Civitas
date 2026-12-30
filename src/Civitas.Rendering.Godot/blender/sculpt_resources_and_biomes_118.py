# Civitas #118 — Expanded Unique Landscape-Field Library & 14 Handcrafted 3D Natural Resources
# Blender 5.3.1 headless sculptor exporting 23 clean low-poly painterly .glb assets
# (zero procedural placeholders, rich vertex colors wired to Principled BSDF, ~120-350 tris each).
#
# Run headless:
#   blender.exe --background --python sculpt_resources_and_biomes_118.py

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Euler, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
os.makedirs(GLB_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_vcol_material(name, roughness=0.58, metallic=0.0, emission_strength=0.0, emission_color=None):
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
        if emission_color is not None:
            bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
        else:
            nt.links.new(vcol.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def paint_verts(bm, verts, col_layer, color_fn):
    col_layer = bm.loops.layers.color.get("Color") or col_layer
    vert_set = set(verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            for loop in f.loops:
                c = color_fn(loop.vert.co)
                loop[col_layer] = (clamp(c[0], 0.0, 1.0), clamp(c[1], 0.0, 1.0), clamp(c[2], 0.0, 1.0), 1.0)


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
    ring_b = []
    ring_m = []
    for i in range(sides):
        ang = (i / float(sides)) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        ring_b.append(bm.verts.new(bp + rm @ Vector((ca * radius, sa * radius, 0.0))))
        ring_m.append(bm.verts.new(bp + rm @ Vector((ca * radius * 0.82, sa * radius * 0.82, height * 0.70))))
    apex = bm.verts.new(bp + rm @ Vector((0.0, 0.0, height)))
    base_c = bm.verts.new(bp)

    for i in range(sides):
        inext = (i + 1) % sides
        bm.faces.new((ring_b[i], ring_b[inext], ring_m[inext], ring_m[i]))
        bm.faces.new((ring_m[i], ring_m[inext], apex))
        bm.faces.new((base_c, ring_b[inext], ring_b[i]))
    return ring_b + ring_m + [apex, base_c]


def add_tapered_tube(bm, p0, p1, r0, r1, segs=6, cap_top=True):
    v0 = Vector(p0)
    v1 = Vector(p1)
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
    return ring0 + ring1


def finalize_and_export(bm, obj_name, mat, filename, smooth=False):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.smooth = smooth
        for loop in f.loops:
            v = loop.vert
            loop[uv_layer].uv = (clamp(v.co.x * 0.35 + 0.5, 0.0, 1.0), clamp(v.co.y * 0.35 + 0.5, 0.0, 1.0))

    mesh = bpy.data.meshes.new(f"{obj_name}Mesh")
    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.collection.objects.link(obj)
    bm.to_mesh(mesh)
    bm.free()

    # Ensure ONLY our painted "Color" attribute exists and is active so glTF exports it as COLOR_0!
    for ca in list(mesh.color_attributes):
        if ca.name != "Color":
            mesh.color_attributes.remove(ca)
    if "Color" in mesh.color_attributes:
        idx = mesh.color_attributes.find("Color")
        mesh.color_attributes.active_color_index = idx
        mesh.color_attributes.render_color_index = idx

    mesh.materials.append(mat)

    path = os.path.join(GLB_DIR, filename)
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
    print(f"[Sculpt118] {filename:<28} ({tris:3d} tris)")


# =============================================================================
# PART A — 14 HANDCRAFTED 3D NATURAL RESOURCES
# =============================================================================
def build_ore_vein(filename, name, rock_col, ore_col, ore_hi, roughness, metallic, seed, emission=0.0):
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Rooted rock skirt down to z=-0.18 so zero bottom gap is ever visible on steep slopes at 28 deg panorama!
    v_rock = add_icosphere(bm, (0.0, 0.0, 0.16), (0.76, 0.64, 0.40), (0.05, 0.1, 0.2), subdivs=1, jitter=0.22, seed=seed)
    v_rock += add_icosphere(bm, (0.36, -0.22, 0.10), (0.48, 0.42, 0.30), (0.1, -0.1, 0.8), subdivs=1, jitter=0.20, seed=seed + 1)
    v_rock += add_icosphere(bm, (-0.34, 0.18, 0.08), (0.44, 0.38, 0.28), (-0.08, 0.12, 1.5), subdivs=1, jitter=0.18, seed=seed + 2)
    paint_verts(bm, v_rock, col, lambda p: (
        rock_col[0] * (0.72 + 0.40 * clamp((p.z + 0.15) / 0.75, 0.0, 1.0)),
        rock_col[1] * (0.72 + 0.40 * clamp((p.z + 0.15) / 0.75, 0.0, 1.0)),
        rock_col[2] * (0.72 + 0.40 * clamp((p.z + 0.15) / 0.75, 0.0, 1.0)),
    ))

    # Richer 7-spire vertical silhouette for gleaming low-angle side-profile readability
    crystals = [
        ((0.02, 0.04, 0.26), 0.18, 0.78, (0.14, -0.10, 0.3)),
        ((-0.24, 0.14, 0.20), 0.14, 0.58, (-0.28, -0.32, 1.1)),
        ((0.26, -0.06, 0.18), 0.15, 0.62, (0.24, 0.36, 2.2)),
        ((-0.08, -0.26, 0.16), 0.12, 0.48, (-0.36, 0.15, 0.6)),
        ((0.18, 0.24, 0.16), 0.12, 0.46, (0.30, -0.22, 1.9)),
        ((-0.36, -0.10, 0.12), 0.10, 0.38, (-0.42, -0.20, 2.7)),
        ((0.36, 0.12, 0.12), 0.10, 0.36, (0.38, 0.26, 0.9)),
    ]
    ore_verts = []
    for pos, r, h, rot in crystals:
        ore_verts += add_crystal(bm, pos, r, h, rot, sides=6)
    paint_verts(bm, ore_verts, col, lambda p: (
        ore_col[0] + (ore_hi[0] - ore_col[0]) * clamp(p.z / 0.98, 0.0, 1.0),
        ore_col[1] + (ore_hi[1] - ore_col[1]) * clamp(p.z / 0.98, 0.0, 1.0),
        ore_col[2] + (ore_hi[2] - ore_col[2]) * clamp(p.z / 0.98, 0.0, 1.0),
    ))

    mat = make_vcol_material(f"{name}Mat", roughness=roughness, metallic=metallic, emission_strength=emission)
    finalize_and_export(bm, name, mat, filename, smooth=False)


def build_coal_seam():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    blocks = [
        ((0.0, 0.0, 0.22), (0.62, 0.48, 0.30), (0.05, 0.12, 0.2)),
        ((-0.34, 0.16, 0.18), (0.38, 0.34, 0.24), (-0.1, 0.2, 0.9)),
        ((0.36, -0.14, 0.15), (0.36, 0.30, 0.20), (0.14, -0.15, 1.8)),
        ((0.06, 0.26, 0.36), (0.34, 0.28, 0.22), (0.08, 0.06, 0.5)),
    ]
    all_v = []
    for i, (pos, rad, rot) in enumerate(blocks):
        all_v += add_icosphere(bm, pos, rad, rot, subdivs=1, jitter=0.22, seed=200 + i)
    paint_verts(bm, all_v, col, lambda p: (
        0.04 + 0.08 * clamp(p.z * 1.4, 0.0, 1.0),
        0.05 + 0.09 * clamp(p.z * 1.4, 0.0, 1.0),
        0.07 + 0.12 * clamp(p.z * 1.4, 0.0, 1.0),
    ))
    mat = make_vcol_material("CoalSeamMat", roughness=0.22, metallic=0.18)
    finalize_and_export(bm, "CoalSeam", mat, "res_coal_seam.glb", smooth=False)


def build_oil_seep():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Rooted dark-shale rim mounds (down to z=-0.16) for rich low-angle side silhouette with zero gaps
    rim_v = add_icosphere(bm, (0.0, 0.0, 0.02), (0.86, 0.78, 0.22), subdivs=1, jitter=0.14, seed=299)
    for i in range(9):
        ang = (i / 9.0) * math.tau
        h_mound = 0.18 + 0.08 * math.sin(i * 2.1)
        rim_v += add_icosphere(
            bm,
            (math.cos(ang) * 0.64, math.sin(ang) * 0.58, h_mound * 0.55),
            (0.32, 0.26, h_mound),
            (0.0, 0.0, ang),
            subdivs=1,
            jitter=0.18,
            seed=300 + i,
        )
    paint_verts(bm, rim_v, col, lambda p: (
        0.15 + 0.06 * clamp((p.z + 0.10) * 2.0, 0.0, 1.0),
        0.14 + 0.05 * clamp((p.z + 0.10) * 2.0, 0.0, 1.0),
        0.15 + 0.05 * clamp((p.z + 0.10) * 2.0, 0.0, 1.0),
    ))

    # Glossy bubbling obsidian oil pool + 5 rising oil bubbles with iridescent highlights
    pool_v = add_icosphere(bm, (0.0, 0.0, 0.12), (0.64, 0.58, 0.08), subdivs=2, jitter=0.03, seed=310)
    pool_v += add_icosphere(bm, (-0.16, 0.10, 0.20), (0.15, 0.15, 0.13), subdivs=1, seed=311)
    pool_v += add_icosphere(bm, (0.20, -0.08, 0.18), (0.12, 0.12, 0.11), subdivs=1, seed=312)
    pool_v += add_icosphere(bm, (0.02, -0.22, 0.17), (0.10, 0.10, 0.09), subdivs=1, seed=313)
    pool_v += add_icosphere(bm, (0.10, 0.20, 0.16), (0.09, 0.09, 0.08), subdivs=1, seed=314)
    pool_v += add_icosphere(bm, (-0.28, -0.14, 0.16), (0.08, 0.08, 0.07), subdivs=1, seed=315)
    paint_verts(bm, pool_v, col, lambda p: (
        0.03 + 0.08 * clamp(p.z * 3.4, 0.0, 1.0),
        0.04 + 0.09 * clamp(p.z * 3.4, 0.0, 1.0),
        0.08 + 0.18 * clamp(p.z * 3.4, 0.0, 1.0),
    ))
    mat = make_vcol_material("OilSeepMat", roughness=0.06, metallic=0.42)
    finalize_and_export(bm, "OilSeep", mat, "res_oil_seep.glb", smooth=True)


def build_cotton_bolls():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Rooted warm olive-green multi-tiered leafy shrub (down to z=-0.12 so it never floats on hills!)
    bush_v = add_icosphere(bm, (0.0, 0.0, 0.18), (0.64, 0.60, 0.34), subdivs=2, jitter=0.14, seed=400)
    bush_v += add_icosphere(bm, (0.30, -0.18, 0.16), (0.42, 0.38, 0.28), subdivs=1, jitter=0.15, seed=401)
    bush_v += add_icosphere(bm, (-0.28, 0.20, 0.18), (0.40, 0.38, 0.26), subdivs=1, jitter=0.15, seed=402)
    bush_v += add_icosphere(bm, (0.04, 0.06, 0.38), (0.38, 0.36, 0.22), subdivs=1, jitter=0.14, seed=403)
    paint_verts(bm, bush_v, col, lambda p: (
        0.16 + 0.10 * clamp((p.z + 0.10) / 0.65, 0.0, 1.0),
        0.30 + 0.24 * clamp((p.z + 0.10) / 0.65, 0.0, 1.0),
        0.12 + 0.06 * clamp((p.z + 0.10) / 0.65, 0.0, 1.0),
    ))

    # 12 plump creamy-white cotton bolls perched in a rounded dome silhouette
    boll_pos = [
        (0.0, 0.02, 0.60), (-0.22, 0.14, 0.52), (0.24, 0.16, 0.54),
        (-0.24, -0.22, 0.44), (0.30, -0.16, 0.46), (0.04, -0.34, 0.40),
        (-0.44, -0.02, 0.34), (0.46, 0.04, 0.36), (0.0, 0.38, 0.42),
        (-0.14, 0.28, 0.48), (0.36, -0.28, 0.32), (-0.34, 0.24, 0.36),
    ]
    boll_v = []
    for i, bp in enumerate(boll_pos):
        r_b = 0.145 if i < 5 else 0.125
        boll_v += add_icosphere(bm, bp, (r_b, r_b, r_b * 0.90), subdivs=1, jitter=0.10, seed=410 + i)
    paint_verts(bm, boll_v, col, lambda p: (
        0.96 + 0.04 * clamp(p.z, 0.0, 1.0),
        0.95 + 0.04 * clamp(p.z, 0.0, 1.0),
        0.90 + 0.06 * clamp(p.z, 0.0, 1.0),
    ))

    mat = make_vcol_material("CottonBollsMat", roughness=0.84, metallic=0.0)
    finalize_and_export(bm, "CottonBolls", mat, "res_cotton_bolls.glb", smooth=True)


def build_pearl_oysters():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    clams = [
        ((0.0, 0.0, 0.10), 0.44, 0.2),
        ((-0.44, -0.24, 0.08), 0.34, 1.8),
        ((0.40, 0.22, 0.08), 0.32, 3.6),
    ]
    shell_v = []
    pearl_v = []
    for i, (pos, sc, yaw) in enumerate(clams):
        # Bottom shell + tilted open top shell
        shell_v += add_icosphere(bm, pos, (sc, sc * 0.85, sc * 0.24), (0.0, 0.0, yaw), subdivs=1, jitter=0.06, seed=500 + i)
        top_pos = (pos[0] - math.sin(yaw) * sc * 0.28, pos[1] + math.cos(yaw) * sc * 0.28, pos[2] + sc * 0.42)
        shell_v += add_icosphere(bm, top_pos, (sc * 0.95, sc * 0.82, sc * 0.22), (0.68, 0.0, yaw), subdivs=1, jitter=0.06, seed=510 + i)
        pearl_v += add_icosphere(bm, (pos[0], pos[1], pos[2] + sc * 0.28), (sc * 0.32, sc * 0.32, sc * 0.32), subdivs=1, seed=520 + i)

    paint_verts(bm, shell_v, col, lambda p: (0.58, 0.48, 0.64) if p.z < 0.22 else (0.76, 0.66, 0.78))
    paint_verts(bm, pearl_v, col, lambda p: (0.98, 0.97, 0.94))

    mat = make_vcol_material("PearlOystersMat", roughness=0.22, metallic=0.18, emission_strength=0.10)
    finalize_and_export(bm, "PearlOysters", mat, "res_pearl_oysters.glb", smooth=True)


def build_crabs_cluster():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    crabs = [
        ((0.0, 0.0, 0.14), 0.34, 0.4),
        ((-0.46, 0.24, 0.12), 0.26, 2.2),
        ((0.42, -0.26, 0.12), 0.28, -1.1),
    ]
    all_v = []
    for i, (pos, sc, yaw) in enumerate(crabs):
        rm = Euler((0.0, 0.0, yaw), "XYZ").to_matrix()
        bp = Vector(pos)
        # Carapace
        all_v += add_icosphere(bm, bp, (sc * 1.15, sc * 0.85, sc * 0.42), (0.0, 0.0, yaw), subdivs=1, seed=600 + i)
        # Two raised pincers
        for side in (-1.0, 1.0):
            p_cl = bp + rm @ Vector((side * sc * 0.95, sc * 0.92, sc * 0.22))
            all_v += add_icosphere(bm, p_cl, (sc * 0.34, sc * 0.44, sc * 0.22), (0.2, 0.0, yaw - side * 0.4), subdivs=1, seed=610 + i)
            # 3 little legs per side
            for li in (-1, 0, 1):
                p_start = bp + rm @ Vector((side * sc * 0.8, li * sc * 0.42, 0.0))
                p_end = bp + rm @ Vector((side * sc * 1.55, li * sc * 0.56, -sc * 0.28))
                all_v += add_tapered_tube(bm, p_start, p_end, sc * 0.08, sc * 0.04, segs=4)

    paint_verts(bm, all_v, col, lambda p: (0.94, 0.30 + 0.16 * clamp(p.z * 3.0, 0.0, 1.0), 0.18))
    mat = make_vcol_material("CrabsClusterMat", roughness=0.38, metallic=0.05)
    finalize_and_export(bm, "CrabsCluster", mat, "res_crabs_cluster.glb", smooth=True)


def build_fish_group(filename, name, fish_specs, body_lo, body_hi, roughness, metallic):
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    all_v = []
    for i, (pos, length, yaw) in enumerate(fish_specs):
        rm = Euler((0.0, 0.0, yaw), "XYZ").to_matrix()
        bp = Vector(pos)
        # Sleek fusiform fish body
        all_v += add_icosphere(bm, bp, (length * 0.55, length * 0.18, length * 0.24), (0.0, 0.0, yaw), subdivs=1, seed=700 + i)
        # Forked tail fin
        t0 = bp + rm @ Vector((-length * 0.50, 0.0, 0.0))
        t1 = bp + rm @ Vector((-length * 0.88, 0.0, length * 0.26))
        t2 = bp + rm @ Vector((-length * 0.88, 0.0, -length * 0.26))
        vt0 = bm.verts.new(t0)
        vt1 = bm.verts.new(t1)
        vt2 = bm.verts.new(t2)
        bm.faces.new((vt0, vt1, vt2))
        all_v += [vt0, vt1, vt2]

    paint_verts(bm, all_v, col, lambda p: (
        body_lo[0] + (body_hi[0] - body_lo[0]) * clamp(p.z * 3.0 + 0.5, 0.0, 1.0),
        body_lo[1] + (body_hi[1] - body_lo[1]) * clamp(p.z * 3.0 + 0.5, 0.0, 1.0),
        body_lo[2] + (body_hi[2] - body_lo[2]) * clamp(p.z * 3.0 + 0.5, 0.0, 1.0),
    ))
    mat = make_vcol_material(f"{name}Mat", roughness=roughness, metallic=metallic)
    finalize_and_export(bm, name, mat, filename, smooth=True)


def build_amber_resin():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    nuggets = [
        ((0.0, 0.0, 0.22), (0.40, 0.32, 0.28), (0.1, 0.2, 0.4)),
        ((-0.36, 0.18, 0.16), (0.28, 0.24, 0.22), (-0.2, 0.1, 1.3)),
        ((0.34, -0.16, 0.18), (0.30, 0.26, 0.22), (0.2, -0.2, 2.1)),
        ((0.06, 0.32, 0.14), (0.22, 0.20, 0.18), (0.0, 0.3, 0.8)),
    ]
    all_v = []
    for i, (pos, rad, rot) in enumerate(nuggets):
        all_v += add_icosphere(bm, pos, rad, rot, subdivs=1, jitter=0.18, seed=800 + i)
    paint_verts(bm, all_v, col, lambda p: (
        0.92,
        0.48 + 0.30 * clamp(p.z * 2.2, 0.0, 1.0),
        0.08 + 0.10 * clamp(p.z * 2.2, 0.0, 1.0),
    ))
    mat = make_vcol_material("AmberResinMat", roughness=0.16, metallic=0.05, emission_strength=0.16)
    finalize_and_export(bm, "AmberResin", mat, "res_amber_resin.glb", smooth=False)


def build_spice_blossoms():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    bush_v = add_icosphere(bm, (0.0, 0.0, 0.20), (0.56, 0.52, 0.26), subdivs=1, jitter=0.18, seed=820)
    paint_verts(bm, bush_v, col, lambda p: (0.14, 0.38, 0.16))

    plumes = [
        ((0.0, 0.0, 0.36), 0.13, 0.42, (0.08, -0.08, 0.2)),
        ((-0.26, 0.14, 0.30), 0.11, 0.36, (-0.18, -0.14, 1.1)),
        ((0.26, -0.12, 0.30), 0.11, 0.36, (0.16, 0.14, 2.0)),
        ((0.12, 0.28, 0.28), 0.10, 0.32, (0.12, -0.18, 2.8)),
        ((-0.14, -0.26, 0.28), 0.10, 0.32, (-0.14, 0.16, 0.7)),
    ]
    plume_v = []
    for pos, r, h, rot in plumes:
        plume_v += add_crystal(bm, pos, r, h, rot, sides=5)
    paint_verts(bm, plume_v, col, lambda p: (
        0.96,
        0.28 + 0.48 * clamp((p.z - 0.30) / 0.48, 0.0, 1.0),
        0.08,
    ))
    mat = make_vcol_material("SpiceBlossomsMat", roughness=0.65, metallic=0.0)
    finalize_and_export(bm, "SpiceBlossoms", mat, "res_spice_blossoms.glb", smooth=False)


# =============================================================================
# PART B — 9 NEW BIOME HERO PROPS
# =============================================================================
def build_acacia_savanna():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Iconic slender African umbrella acacia trunk + 4 wide angled limbs
    trunk_v = add_tapered_tube(bm, (0.0, 0.0, -0.06), (0.06, -0.04, 1.05), 0.13, 0.08, segs=6, cap_top=False)
    limbs = [
        (Vector((-0.95, 0.32, 1.72)), 1.05),
        (Vector((0.92, -0.28, 1.68)), 0.98),
        (Vector((0.14, 0.88, 1.78)), 0.95),
        (Vector((-0.18, -0.82, 1.64)), 0.90),
    ]
    for tip, _ in limbs:
        trunk_v += add_tapered_tube(bm, (0.06, -0.04, 1.00), tip * 0.88, 0.065, 0.03, segs=5, cap_top=False)
    paint_verts(bm, trunk_v, col, lambda p: (0.28, 0.20, 0.14))

    # Wide, flat-topped layered umbrella canopy!
    canopy_v = add_icosphere(bm, (0.0, 0.0, 1.88), (1.55, 1.42, 0.24), subdivs=1, jitter=0.14, seed=900)
    for i, (tip, rad) in enumerate(limbs):
        canopy_v += add_icosphere(bm, (tip.x * 0.95, tip.y * 0.95, tip.z + 0.08), (rad, rad * 0.88, 0.20), subdivs=1, jitter=0.14, seed=901 + i)
    paint_verts(bm, canopy_v, col, lambda p: (
        0.24 + 0.24 * clamp((p.z - 1.55) / 0.55, 0.0, 1.0),
        0.38 + 0.22 * clamp((p.z - 1.55) / 0.55, 0.0, 1.0),
        0.14 + 0.06 * clamp((p.z - 1.55) / 0.55, 0.0, 1.0),
    ))
    mat = make_vcol_material("AcaciaSavannaMat", roughness=0.78, metallic=0.0)
    finalize_and_export(bm, "AcaciaSavanna", mat, "tree_acacia_savanna.glb", smooth=False)


def build_bamboo_grove():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    stalks = [
        (0.0, 0.0, 2.35, 0.06, 0.04),
        (-0.34, 0.22, 2.05, -0.05, 0.06),
        (0.32, 0.18, 2.18, 0.07, -0.04),
        (-0.26, -0.30, 1.85, -0.06, -0.05),
        (0.28, -0.26, 1.95, 0.05, 0.06),
        (0.04, 0.40, 1.72, -0.04, 0.07),
        (-0.46, -0.06, 1.60, -0.08, 0.02),
    ]
    stalk_v = []
    leaf_v = []
    for i, (x, y, h, lean_x, lean_y) in enumerate(stalks):
        p0 = Vector((x, y, -0.05))
        pm = Vector((x + lean_x * 0.5, y + lean_y * 0.5, h * 0.52))
        p1 = Vector((x + lean_x, y + lean_y, h))
        stalk_v += add_tapered_tube(bm, p0, pm, 0.055, 0.045, segs=5, cap_top=False)
        stalk_v += add_tapered_tube(bm, pm, p1, 0.045, 0.028, segs=5, cap_top=True)
        leaf_v += add_icosphere(bm, p1 + Vector((lean_x * 0.4, lean_y * 0.4, 0.06)), (0.34, 0.28, 0.18), subdivs=1, jitter=0.18, seed=920 + i)

    paint_verts(bm, stalk_v, col, lambda p: (0.28, 0.56 + 0.16 * math.sin(p.z * 9.0), 0.18))
    paint_verts(bm, leaf_v, col, lambda p: (0.14, 0.52 + 0.18 * clamp(p.z / 2.4, 0.0, 1.0), 0.20))
    mat = make_vcol_material("BambooGroveMat", roughness=0.62, metallic=0.0)
    finalize_and_export(bm, "BambooGrove", mat, "prop_bamboo_grove.glb", smooth=False)


def build_sunflower_patch():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Lush leafy ground collar so the sunflower clump is grounded organically in 28 deg side profile!
    collar_v = add_icosphere(bm, (0.0, 0.0, 0.08), (0.56, 0.52, 0.18), subdivs=1, jitter=0.14, seed=938)
    paint_verts(bm, collar_v, col, lambda p: (
        0.14 + 0.08 * clamp((p.z + 0.10) * 3.0, 0.0, 1.0),
        0.34 + 0.16 * clamp((p.z + 0.10) * 3.0, 0.0, 1.0),
        0.11 + 0.05 * clamp((p.z + 0.10) * 3.0, 0.0, 1.0),
    ))
    collar_v2 = add_icosphere(bm, (0.20, -0.16, 0.06), (0.36, 0.34, 0.14), subdivs=1, jitter=0.14, seed=939)
    paint_verts(bm, collar_v2, col, lambda p: (
        0.14 + 0.08 * clamp((p.z + 0.10) * 3.0, 0.0, 1.0),
        0.34 + 0.16 * clamp((p.z + 0.10) * 3.0, 0.0, 1.0),
        0.11 + 0.05 * clamp((p.z + 0.10) * 3.0, 0.0, 1.0),
    ))

    # 7 organically curved stems with heart-shaped broad side leaves & fuller golden-amber petal crowns!
    # Paint each primitive IMMEDIATELY after creation so bmesh.ops never invalidates BMVert refs!
    flowers = [
        (0.00, 0.00, 0.86, 0.04, 0.05, 1.12),
        (-0.28, 0.16, 0.74, -0.10, 0.07, 1.00),
        (0.28, 0.14, 0.78, 0.11, 0.06, 1.04),
        (-0.22, -0.24, 0.66, -0.09, -0.08, 0.94),
        (0.24, -0.22, 0.70, 0.09, -0.09, 0.96),
        (0.02, 0.32, 0.64, 0.02, 0.11, 0.92),
        (-0.04, -0.34, 0.60, -0.04, -0.10, 0.88),
    ]
    stem_col = lambda p: (0.14, 0.38 + 0.16 * clamp(p.z / 0.9, 0.0, 1.0), 0.10)
    leaf_col = lambda p: (0.16 + 0.08 * clamp(p.z / 0.85, 0.0, 1.0), 0.46 + 0.18 * clamp(p.z / 0.85, 0.0, 1.0), 0.12)
    petal_col = lambda p: (1.00, 0.76 + 0.14 * clamp(p.z / 0.95, 0.0, 1.0), 0.05 + 0.05 * clamp(p.z / 0.95, 0.0, 1.0))
    disc_col = lambda p: (0.24, 0.12, 0.05)

    for i, (x, y, h, lx, ly, hs) in enumerate(flowers):
        p0 = Vector((x, y, -0.14))
        pm = Vector((x + lx * 0.42, y + ly * 0.42, h * 0.54))
        p1 = Vector((x + lx, y + ly, h))
        sv = add_tapered_tube(bm, p0, pm, 0.044, 0.036, segs=6, cap_top=False)
        sv += add_tapered_tube(bm, pm, p1, 0.036, 0.028, segs=6, cap_top=False)
        paint_verts(bm, sv, col, stem_col)

        # Two lush angled broad leaves along each curved stem
        for li in range(2):
            ang = i * 1.9 + li * 2.8
            lz = h * (0.34 + li * 0.26)
            lbase = p0.lerp(p1, (lz + 0.14) / (h + 0.14))
            loff = Vector((math.cos(ang) * 0.13, math.sin(ang) * 0.13, 0.02))
            lv = add_icosphere(
                bm,
                lbase + loff,
                (0.15 * hs, 0.09 * hs, 0.035),
                (0.32, -0.22, ang),
                subdivs=1,
                jitter=0.06,
                seed=940 + i * 5 + li,
            )
            paint_verts(bm, lv, col, leaf_col)

        # Calyx cup behind the flower head + fuller golden petal crown tilted gently toward sun
        head_rot = (0.48 + 0.10 * math.sin(i * 1.7), -0.18 + 0.12 * math.cos(i * 1.3), i * 0.9)
        rm = Euler(head_rot, "XYZ").to_matrix()
        cv = add_icosphere(bm, p1 - rm @ Vector((0.0, 0.0, 0.03)), (0.14 * hs, 0.14 * hs, 0.06 * hs), head_rot, subdivs=1, seed=960 + i)
        paint_verts(bm, cv, col, leaf_col)
        pv = add_icosphere(bm, p1 + rm @ Vector((0.0, 0.0, 0.03)), (0.24 * hs, 0.24 * hs, 0.072 * hs), head_rot, subdivs=2, jitter=0.09, seed=970 + i)
        paint_verts(bm, pv, col, petal_col)
        dv = add_icosphere(bm, p1 + rm @ Vector((0.0, 0.0, 0.075)), (0.125 * hs, 0.125 * hs, 0.055 * hs), head_rot, subdivs=1, jitter=0.04, seed=980 + i)
        paint_verts(bm, dv, col, disc_col)
    mat = make_vcol_material("SunflowerPatchMat", roughness=0.68, metallic=0.0)
    finalize_and_export(bm, "SunflowerPatch", mat, "prop_sunflower_patch.glb", smooth=True)


def build_geyser_vent():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Mineral travertine terrace rim
    rim_v = add_icosphere(bm, (0.0, 0.0, 0.16), (0.95, 0.88, 0.24), subdivs=1, jitter=0.12, seed=960)
    for i in range(6):
        ang = (i / 6.0) * math.tau
        rim_v += add_icosphere(bm, (math.cos(ang) * 0.54, math.sin(ang) * 0.50, 0.28), (0.34, 0.30, 0.22), subdivs=1, jitter=0.15, seed=961 + i)
    paint_verts(bm, rim_v, col, lambda p: (
        0.86 - 0.12 * clamp(p.z, 0.0, 1.0),
        0.78 - 0.16 * clamp(p.z, 0.0, 1.0),
        0.58 - 0.14 * clamp(p.z, 0.0, 1.0),
    ))

    # Glowing turquoise geothermal pool + wispy pale-blue steam column
    pool_v = add_icosphere(bm, (0.0, 0.0, 0.30), (0.52, 0.48, 0.08), subdivs=1, seed=970)
    paint_verts(bm, pool_v, col, lambda p: (0.12, 0.84, 0.90))

    steam_v = add_icosphere(bm, (0.0, 0.0, 0.72), (0.18, 0.18, 0.36), subdivs=1, jitter=0.14, seed=971)
    steam_v += add_icosphere(bm, (0.08, -0.06, 1.18), (0.28, 0.26, 0.30), subdivs=1, jitter=0.16, seed=972)
    paint_verts(bm, steam_v, col, lambda p: (0.88, 0.96, 1.00))

    mat = make_vcol_material("GeyserVentMat", roughness=0.45, metallic=0.0, emission_strength=0.18)
    finalize_and_export(bm, "GeyserVent", mat, "prop_geyser_vent.glb", smooth=True)


def build_basalt_columns():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    cols = [
        (0.0, 0.0, 1.65, 0.28),
        (0.44, 0.0, 1.32, 0.26), (-0.44, 0.0, 1.40, 0.26),
        (0.22, 0.38, 1.18, 0.25), (-0.22, 0.38, 1.05, 0.25),
        (0.22, -0.38, 1.12, 0.25), (-0.22, -0.38, 0.96, 0.25),
        (0.66, 0.36, 0.78, 0.24), (-0.66, -0.34, 0.82, 0.24),
    ]
    all_v = []
    for x, y, h, r in cols:
        all_v += add_tapered_tube(bm, (x, y, -0.15), (x, y, h), r, r * 0.96, segs=6, cap_top=True)
    paint_verts(bm, all_v, col, lambda p: (
        0.16 + 0.14 * clamp(p.z / 1.7, 0.0, 1.0),
        0.18 + 0.15 * clamp(p.z / 1.7, 0.0, 1.0),
        0.22 + 0.16 * clamp(p.z / 1.7, 0.0, 1.0),
    ))
    mat = make_vcol_material("BasaltColumnsMat", roughness=0.68, metallic=0.05)
    finalize_and_export(bm, "BasaltColumns", mat, "prop_basalt_columns.glb", smooth=False)


def build_coral_reef():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Brain coral mound (warm golden-amber)
    brain_v = add_icosphere(bm, (-0.18, -0.12, 0.20), (0.48, 0.44, 0.30), subdivs=1, jitter=0.14, seed=980)
    paint_verts(bm, brain_v, col, lambda p: (0.94, 0.64, 0.22))

    # Pink/coral staghorn branches
    stag_v = []
    branches = [
        ((0.22, 0.10, 0.08), (0.44, 0.24, 0.72)),
        ((0.22, 0.10, 0.08), (0.12, 0.42, 0.68)),
        ((0.22, 0.10, 0.08), (0.52, -0.14, 0.56)),
        ((-0.34, 0.28, 0.08), (-0.52, 0.46, 0.58)),
    ]
    for p0, p1 in branches:
        stag_v += add_tapered_tube(bm, p0, p1, 0.09, 0.04, segs=5, cap_top=True)
    paint_verts(bm, stag_v, col, lambda p: (0.96, 0.34, 0.48))

    # Turquoise sea-anemone tuft
    anem_v = add_icosphere(bm, (0.04, -0.40, 0.18), (0.28, 0.26, 0.20), subdivs=1, jitter=0.18, seed=985)
    paint_verts(bm, anem_v, col, lambda p: (0.18, 0.78, 0.74))

    mat = make_vcol_material("CoralReefMat", roughness=0.58, metallic=0.0)
    finalize_and_export(bm, "CoralReef", mat, "prop_coral_reef.glb", smooth=False)


def build_mangrove_roots():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Arched stilt roots plunging into shallow water
    root_v = add_tapered_tube(bm, (0.0, 0.0, 0.55), (0.0, 0.0, 1.35), 0.15, 0.10, segs=6, cap_top=False)
    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.3
        mid = Vector((math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.42))
        foot = Vector((math.cos(ang) * 0.78, math.sin(ang) * 0.78, -0.22))
        root_v += add_tapered_tube(bm, (0.0, 0.0, 0.72), mid, 0.06, 0.05, segs=4, cap_top=False)
        root_v += add_tapered_tube(bm, mid, foot, 0.05, 0.035, segs=4, cap_top=False)
    paint_verts(bm, root_v, col, lambda p: (0.30, 0.23, 0.16))

    # Lush emerald-teal coastal canopy
    can_v = add_icosphere(bm, (0.0, 0.0, 1.56), (0.98, 0.90, 0.48), subdivs=1, jitter=0.16, seed=990)
    can_v += add_icosphere(bm, (0.48, -0.28, 1.42), (0.58, 0.54, 0.36), subdivs=1, jitter=0.16, seed=991)
    can_v += add_icosphere(bm, (-0.46, 0.32, 1.46), (0.56, 0.52, 0.36), subdivs=1, jitter=0.16, seed=992)
    paint_verts(bm, can_v, col, lambda p: (
        0.10 + 0.16 * clamp((p.z - 1.1) / 0.9, 0.0, 1.0),
        0.34 + 0.24 * clamp((p.z - 1.1) / 0.9, 0.0, 1.0),
        0.18 + 0.08 * clamp((p.z - 1.1) / 0.9, 0.0, 1.0),
    ))
    mat = make_vcol_material("MangroveRootsMat", roughness=0.74, metallic=0.0)
    finalize_and_export(bm, "MangroveRoots", mat, "prop_mangrove_roots.glb", smooth=False)


def build_volcanic_caldera():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Ring of jagged volcanic crater peaks
    rim_v = []
    n_peaks = 8
    for i in range(n_peaks):
        ang = (i / float(n_peaks)) * math.tau
        h_var = 1.45 + 0.35 * math.sin(i * 2.3)
        rim_v += add_icosphere(
            bm,
            (math.cos(ang) * 1.15, math.sin(ang) * 1.08, h_var * 0.48),
            (0.82, 0.72, h_var * 0.68),
            (0.0, 0.0, ang),
            subdivs=1,
            jitter=0.20,
            seed=1000 + i,
        )
    paint_verts(bm, rim_v, col, lambda p: (
        0.14 + 0.10 * clamp(p.z / 1.8, 0.0, 1.0),
        0.13 + 0.08 * clamp(p.z / 1.8, 0.0, 1.0),
        0.15 + 0.08 * clamp(p.z / 1.8, 0.0, 1.0),
    ))

    # Warm glowing magma vent pool inside the caldera bowl
    lava_v = add_icosphere(bm, (0.0, 0.0, 0.68), (0.76, 0.70, 0.16), subdivs=1, jitter=0.06, seed=1020)
    paint_verts(bm, lava_v, col, lambda p: (1.00, 0.34, 0.06))

    mat = make_vcol_material("VolcanicCalderaMat", roughness=0.62, metallic=0.05, emission_strength=0.14)
    finalize_and_export(bm, "VolcanicCaldera", mat, "prop_volcanic_caldera.glb", smooth=False)


def build_chalk_cliff():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Bright pale-ivory coastal chalk cliff slabs
    cliff_v = add_icosphere(bm, (0.0, 0.0, 0.52), (1.15, 0.72, 0.76), (0.0, 0.14, 0.2), subdivs=1, jitter=0.16, seed=1050)
    cliff_v += add_icosphere(bm, (0.76, -0.26, 0.38), (0.68, 0.52, 0.56), (0.0, -0.10, 0.8), subdivs=1, jitter=0.16, seed=1051)
    paint_verts(bm, cliff_v, col, lambda p: (
        0.92 - 0.06 * math.sin(p.z * 8.0),
        0.90 - 0.06 * math.sin(p.z * 8.0),
        0.84 - 0.05 * math.sin(p.z * 8.0),
    ))

    # Emerald green coastal grass cap on top of the chalk cliff
    cap_v = add_icosphere(bm, (-0.08, 0.04, 1.16), (0.94, 0.58, 0.18), (0.0, 0.08, 0.2), subdivs=1, jitter=0.08, seed=1055)
    paint_verts(bm, cap_v, col, lambda p: (0.24, 0.54, 0.20))

    mat = make_vcol_material("ChalkCliffMat", roughness=0.76, metallic=0.0)
    finalize_and_export(bm, "ChalkCliff", mat, "prop_chalk_cliff.glb", smooth=False)


if __name__ == "__main__":
    # 14 Handcrafted Natural Resources
    build_ore_vein("res_gold_vein.glb", "GoldVein", (0.34, 0.32, 0.30), (0.86, 0.62, 0.10), (1.00, 0.88, 0.28), 0.22, 0.88, 101, emission=0.16)
    build_ore_vein("res_silver_vein.glb", "SilverVein", (0.28, 0.32, 0.38), (0.76, 0.80, 0.86), (0.96, 0.98, 1.00), 0.18, 0.92, 102, emission=0.12)
    build_ore_vein("res_copper_vein.glb", "CopperVein", (0.38, 0.28, 0.22), (0.76, 0.40, 0.18), (0.92, 0.58, 0.30), 0.30, 0.74, 103, emission=0.06)
    build_coal_seam()
    build_oil_seep()
    build_ore_vein("res_diamond_crystal.glb", "DiamondCrystal", (0.20, 0.22, 0.28), (0.48, 0.88, 0.98), (0.92, 0.99, 1.00), 0.08, 0.28, 106, emission=0.32)
    build_cotton_bolls()
    build_pearl_oysters()
    build_crabs_cluster()
    build_fish_group(
        "res_fish_shoal.glb", "FishShoal",
        [
            ((0.0, 0.0, 0.0), 0.46, 0.1), ((0.38, 0.22, 0.04), 0.40, 0.35),
            ((-0.34, 0.26, -0.02), 0.38, -0.15), ((0.22, -0.30, 0.02), 0.42, 0.25),
            ((-0.28, -0.24, 0.05), 0.36, -0.05), ((0.58, -0.08, -0.02), 0.36, 0.45),
        ],
        (0.22, 0.56, 0.82), (0.86, 0.94, 1.00), 0.24, 0.48,
    )
    build_fish_group(
        "res_tuna_school.glb", "TunaSchool",
        [
            ((0.0, 0.0, 0.02), 0.68, 0.0), ((-0.46, 0.36, -0.02), 0.60, 0.15),
            ((-0.44, -0.36, 0.04), 0.60, -0.15), ((-0.92, 0.14, 0.0), 0.54, 0.08),
        ],
        (0.10, 0.24, 0.54), (0.84, 0.90, 0.98), 0.20, 0.58,
    )
    build_amber_resin()
    build_spice_blossoms()
    build_ore_vein("res_jade_outcrop.glb", "JadeOutcrop", (0.28, 0.32, 0.26), (0.12, 0.62, 0.38), (0.44, 0.92, 0.62), 0.22, 0.12, 114, emission=0.14)

    # 9 New Biome Hero Props
    build_acacia_savanna()
    build_bamboo_grove()
    build_sunflower_patch()
    build_geyser_vent()
    build_basalt_columns()
    build_coral_reef()
    build_mangrove_roots()
    build_volcanic_caldera()
    build_chalk_cliff()
    print("[Sculpt118] ALL 23 handcrafted Biome & Resource GLBs exported successfully!")
