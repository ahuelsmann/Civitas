"""Build an unmistakable, ultra-lightweight single-mesh Golden Wheat Sheaf GLB (< 400 tris)
for Civitas 3 wildWheat resource tiles:
- Wide fanned straw skirt at base
- Narrow cinched waist with crimson-terracotta twine band
- 11 distinct arching golden stalks ending in plump, pointed wheat ears (no mushroom/goblet blob!)
"""
import math
import os
import bpy
import bmesh
from mathutils import Vector

OUT_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "assets", "glb", "res_wheat_sheaf.glb")
)

bpy.ops.wm.read_factory_settings(use_empty=True)

bm = bmesh.new()
col_layer = bm.loops.layers.color.new("Col")


def set_face_color(face, color):
    for loop in face.loops:
        loop[col_layer] = color


def add_ring_stack(rings, color_fn, segs=7):
    """Build a tapered bundle with distinct waist & twine band."""
    ring_verts = []
    for z, r in rings:
        verts = []
        for i in range(segs):
            ang = (i / segs) * math.tau
            # Subtle organic irregularity so straw bundle isn't a sterile machine cone
            jitter = 1.0 + 0.08 * math.sin(i * 2.3 + z * 5.0)
            verts.append(bm.verts.new((math.cos(ang) * r * jitter, math.sin(ang) * r * jitter, z)))
        ring_verts.append((z, verts))

    for ri in range(len(ring_verts) - 1):
        z0, v0 = ring_verts[ri]
        z1, v1 = ring_verts[ri + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            f = bm.faces.new((v0[i], v0[ni], v1[ni], v1[i]))
            c0 = color_fn(z0, i)
            c1 = color_fn(z1, i)
            for loop in f.loops:
                loop[col_layer] = c0 if abs(loop.vert.co.z - z0) < 1e-4 else c1

    # Cap bottom only; top is hidden inside fanning stalks
    bot_z, bot_v = ring_verts[0]
    bot_f = bm.faces.new(list(reversed(bot_v)))
    set_face_color(bot_f, color_fn(bot_z, 0))


def add_wheat_stalk_and_ear(angle, lean_r, height, ear_len, ear_r, twist=0.0):
    """Add one individual arching golden stalk + plump pointed wheat ear (4-sided prism -> ~20 tris)."""
    dir_v = Vector((math.cos(angle), math.sin(angle), 0.0))
    perp_v = Vector((-math.sin(angle), math.cos(angle), 0.0))

    # 4 cross-section stations along the stalk + sharp tip vertex:
    # 0: tucked inside waist, 1: arching mid-stalk, 2: base of ear, 3: plump mid-ear, 4: sharp ear tip
    p0 = dir_v * 0.07 + Vector((0.0, 0.0, 0.42))
    p1 = dir_v * (0.09 + lean_r * 0.42) + perp_v * (twist * 0.03) + Vector((0.0, 0.0, 0.42 + (height - 0.42 - ear_len) * 0.65))
    p2 = dir_v * (0.09 + lean_r * 0.78) + perp_v * (twist * 0.05) + Vector((0.0, 0.0, height - ear_len))
    p3 = dir_v * (0.09 + lean_r * 1.00) + perp_v * (twist * 0.06) + Vector((0.0, 0.0, height - ear_len * 0.45))
    p_tip = dir_v * (0.09 + lean_r * 1.18) + perp_v * (twist * 0.07) + Vector((0.0, 0.0, height + 0.04))

    stations = [
        (p0, 0.022, (0.76, 0.56, 0.16, 1.0)),          # warm straw stem
        (p1, 0.020, (0.82, 0.62, 0.18, 1.0)),          # golden stalk
        (p2, ear_r * 0.72, (0.90, 0.68, 0.16, 1.0)),   # ear base
        (p3, ear_r, (0.96, 0.76, 0.18, 1.0)),          # plump golden grain head
    ]
    tip_col = (0.88, 0.64, 0.12, 1.0)

    ring_list = []
    for idx, (pt, rad, col) in enumerate(stations):
        nxt = stations[idx + 1][0] if idx + 1 < len(stations) else p_tip
        tang = (nxt - pt).normalized()
        side_a = tang.cross(Vector((0.0, 0.0, 1.0)))
        if side_a.length < 1e-4:
            side_a = perp_v
        else:
            side_a.normalize()
        side_b = tang.cross(side_a).normalized()
        rv = [
            bm.verts.new(pt + side_a * rad),
            bm.verts.new(pt + side_b * rad),
            bm.verts.new(pt - side_a * rad),
            bm.verts.new(pt - side_b * rad),
        ]
        ring_list.append((rv, col))

    for ri in range(len(ring_list) - 1):
        v0, c0 = ring_list[ri]
        v1, c1 = ring_list[ri + 1]
        for i in range(4):
            ni = (i + 1) % 4
            f = bm.faces.new((v0[i], v0[ni], v1[ni], v1[i]))
            for loop in f.loops:
                loop[col_layer] = c0 if loop.vert in v0 else c1

    v_tip = bm.verts.new(p_tip)
    last_v, last_c = ring_list[-1]
    for i in range(4):
        ni = (i + 1) % 4
        f = bm.faces.new((last_v[i], last_v[ni], v_tip))
        for loop in f.loops:
            loop[col_layer] = tip_col if loop.vert == v_tip else last_c


def add_base_straw_tuft(angle, out_r, height):
    """Small splayed straw stem fanning out at the foot of the sheaf (4 tris)."""
    dir_v = Vector((math.cos(angle), math.sin(angle), 0.0))
    perp_v = Vector((-math.sin(angle), math.cos(angle), 0.0))
    v_top = bm.verts.new(dir_v * 0.11 + Vector((0.0, 0.0, height)))
    v_b0 = bm.verts.new(dir_v * out_r + perp_v * 0.055)
    v_b1 = bm.verts.new(dir_v * out_r - perp_v * 0.055)
    v_in = bm.verts.new(dir_v * (out_r - 0.08) + Vector((0.0, 0.0, 0.02)))
    c_straw = (0.74, 0.54, 0.16, 1.0)
    for tri in ((v_top, v_b0, v_b1), (v_top, v_b1, v_in), (v_top, v_in, v_b0)):
        f = bm.faces.new(tri)
        set_face_color(f, c_straw)


# 1. Core tied wheat bundle: wide fanned straw base, narrow cinched waist, terracotta twine band
bundle_rings = [
    (0.00, 0.30),  # wide fanned straw foot
    (0.16, 0.21),  # lower tapered stalks
    (0.37, 0.105), # pinched narrow waist
    (0.40, 0.135), # twine band lower ridge
    (0.46, 0.135), # twine band upper ridge
    (0.49, 0.11),  # pinched above band
    (0.62, 0.15),  # tight upper stalk collar (open into fanning ears)
]

def bundle_color(z, seg_i):
    if 0.38 <= z <= 0.48:
        # Unmistakable crimson-terracotta binding ribbon
        return (0.58, 0.16, 0.09, 1.0)
    t = max(0.0, min(1.0, z / 0.65))
    shimmer = 0.04 * math.sin(seg_i * 2.1)
    return (
        min(1.0, 0.68 + 0.16 * t + shimmer),
        min(1.0, 0.48 + 0.16 * t + shimmer * 0.7),
        0.13,
        1.0,
    )

add_ring_stack(bundle_rings, bundle_color, segs=7)

# 2. Outer ring: 6 gracefully arching golden stalks + plump pointed ears
for i in range(6):
    ang = (i / 6.0) * math.tau + 0.18
    lean = 0.28 + 0.04 * math.sin(i * 1.9)
    h = 0.96 + 0.08 * math.cos(i * 2.3)
    add_wheat_stalk_and_ear(ang, lean, h, ear_len=0.28, ear_r=0.056, twist=1.0 if i % 2 == 0 else -1.0)

# 3. Inner crown: 4 taller upright arching stalks + golden ears
for i in range(4):
    ang = (i / 4.0) * math.tau + 0.55
    lean = 0.12 + 0.03 * math.sin(i * 2.7)
    h = 1.12 + 0.06 * math.cos(i * 1.7)
    add_wheat_stalk_and_ear(ang, lean, h, ear_len=0.30, ear_r=0.058, twist=-1.0 if i % 2 == 0 else 1.0)

# 4. Splayed straw skirt tufts around the base
for i in range(6):
    ang = (i / 6.0) * math.tau + 0.25
    add_base_straw_tuft(ang, 0.35 + 0.03 * (i % 2), 0.36)

bmesh.ops.triangulate(bm, faces=bm.faces[:])
tri_count = len(bm.faces)

mesh = bpy.data.meshes.new("ResWheatSheafMesh")
bm.to_mesh(mesh)
bm.free()

obj = bpy.data.objects.new("ResWheatSheaf", mesh)
bpy.context.collection.objects.link(obj)

mat = bpy.data.materials.new("MatWheatSheaf")
mat.use_nodes = True
nodes = mat.node_tree.nodes
links = mat.node_tree.links
bsdf = nodes.get("Principled BSDF")
vcol = nodes.new("ShaderNodeVertexColor")
vcol.layer_name = "Col"
links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.78
obj.data.materials.append(mat)

os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
bpy.ops.export_scene.gltf(
    filepath=OUT_PATH,
    export_format="GLB",
    export_materials="EXPORT",
    export_attributes=True,
)
print(f"[Civitas3] Exported sculpted single-mesh low-poly wheat sheaf: {OUT_PATH} ({tri_count} triangles)")
