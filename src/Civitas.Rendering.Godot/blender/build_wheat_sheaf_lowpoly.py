"""Build an unmistakable, dense single-mesh Golden Wheat Sheaf GLB (< 600 tris)
for Civitas 3 wildWheat resource tiles (Lotse #1568 art direction):
- Wide fanned straw skirt at base, narrow cinched waist with crimson-terracotta twine band
- CLOSED top straw collar (zero hollow funnel when viewed from above!)
- Dense tuft of 15 staggered wheat stalks: thin pale-straw stems topped with plumper,
  rich amber-gold notched/segmented wheat ears that nearly touch in a tight sheaf head
  (only 3-4 outer ears gently nodding outward — zero agave/crown look!)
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
    """Build a closed straw bundle with cinched waist, twine band & closed top cap."""
    ring_verts = []
    for z, r in rings:
        verts = []
        for i in range(segs):
            ang = (i / segs) * math.tau
            jitter = 1.0 + 0.06 * math.sin(i * 2.3 + z * 5.0)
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

    # Close BOTH bottom AND top cleanly (zero hollow funnel!)
    bot_z, bot_v = ring_verts[0]
    bot_f = bm.faces.new(list(reversed(bot_v)))
    set_face_color(bot_f, color_fn(bot_z, 0))

    top_z, top_v = ring_verts[-1]
    top_f = bm.faces.new(top_v)
    set_face_color(top_f, (0.86, 0.72, 0.30, 1.0))


def add_segmented_wheat_stalk(angle, base_r, top_r, height, ear_len, ear_r, nod=0.0):
    """Add one thin pale-straw stalk + plumper notched golden wheat ear (3-sided prism -> ~27 tris).
    Clearly separates pale thin stalk from segmented amber-gold grain head (2 distinct kernel bulges!)."""
    dir_v = Vector((math.cos(angle), math.sin(angle), 0.0))
    perp_v = Vector((-math.sin(angle), math.cos(angle), 0.0))

    ear_start_z = height - ear_len
    # Stations:
    # 0: inside closed collar (pale thin stalk)
    # 1: just below ear (pale thin stalk)
    # 2: ear lower kernel bulge (rich gold, plump)
    # 3: ear mid-notch pinch (warm amber, narrow -> segmented wheat grain contour!)
    # 4: ear upper kernel bulge (bright sunlit gold, plump)
    # tip: pointed awn tip
    p0 = dir_v * base_r + Vector((0.0, 0.0, 0.48))
    p1 = dir_v * (base_r + (top_r - base_r) * 0.62) + Vector((0.0, 0.0, ear_start_z))
    p2 = dir_v * (base_r + (top_r - base_r) * 0.78) + Vector((0.0, 0.0, ear_start_z + ear_len * 0.28))
    p3 = dir_v * (base_r + (top_r - base_r) * 0.90) + Vector((0.0, 0.0, ear_start_z + ear_len * 0.54))
    p4 = dir_v * (base_r + (top_r - base_r) * 1.00 + nod * 0.04) + Vector((0.0, 0.0, ear_start_z + ear_len * 0.78))
    p_tip = dir_v * (base_r + (top_r - base_r) * 1.06 + nod * 0.11) + Vector((0.0, 0.0, height - nod * 0.05))

    c_stalk = (0.85, 0.74, 0.36, 1.0)      # pale dry straw stem
    c_bulge1 = (0.95, 0.73, 0.16, 1.0)     # rich golden lower kernels
    c_notch = (0.76, 0.52, 0.10, 1.0)      # darker warm amber groove between grain rows
    c_bulge2 = (0.98, 0.79, 0.20, 1.0)     # bright sunlit upper kernels
    c_tip = (0.86, 0.62, 0.12, 1.0)

    stations = [
        (p0, 0.014, c_stalk),
        (p1, 0.013, c_stalk),
        (p2, ear_r, c_bulge1),
        (p3, ear_r * 0.56, c_notch),
        (p4, ear_r * 0.88, c_bulge2),
    ]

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
        # 3-sided prism keeps tri count ~27 per ear so 15 full segmented ears fit cleanly under 600 tris!
        rv = []
        for s in range(3):
            sa = (s / 3.0) * math.tau + angle
            rv.append(bm.verts.new(pt + (side_a * math.cos(sa) + side_b * math.sin(sa)) * rad))
        ring_list.append((rv, col))

    for ri in range(len(ring_list) - 1):
        v0, c0 = ring_list[ri]
        v1, c1 = ring_list[ri + 1]
        for i in range(3):
            ni = (i + 1) % 3
            f = bm.faces.new((v0[i], v0[ni], v1[ni], v1[i]))
            for loop in f.loops:
                loop[col_layer] = c0 if loop.vert in v0 else c1

    v_tip = bm.verts.new(p_tip)
    last_v, last_c = ring_list[-1]
    for i in range(3):
        ni = (i + 1) % 3
        f = bm.faces.new((last_v[i], last_v[ni], v_tip))
        for loop in f.loops:
            loop[col_layer] = c_tip if loop.vert == v_tip else last_c


def add_base_straw_tuft(angle, out_r, height):
    """Small splayed straw stem fanning out at the foot of the sheaf (3 tris)."""
    dir_v = Vector((math.cos(angle), math.sin(angle), 0.0))
    perp_v = Vector((-math.sin(angle), math.cos(angle), 0.0))
    v_top = bm.verts.new(dir_v * 0.11 + Vector((0.0, 0.0, height)))
    v_b0 = bm.verts.new(dir_v * out_r + perp_v * 0.05)
    v_b1 = bm.verts.new(dir_v * out_r - perp_v * 0.05)
    v_in = bm.verts.new(dir_v * (out_r - 0.07) + Vector((0.0, 0.0, 0.02)))
    c_straw = (0.78, 0.62, 0.24, 1.0)
    for tri in ((v_top, v_b0, v_b1), (v_top, v_b1, v_in), (v_top, v_in, v_b0)):
        f = bm.faces.new(tri)
        set_face_color(f, c_straw)


# 1. Closed tied straw bundle: wide fanned straw base, narrow cinched waist, crimson-terracotta band, CLOSED top collar
bundle_rings = [
    (0.00, 0.28),  # wide fanned straw foot
    (0.16, 0.19),  # lower tapered stalks
    (0.36, 0.095), # pinched narrow waist
    (0.39, 0.125), # twine band lower ridge
    (0.45, 0.125), # twine band upper ridge
    (0.48, 0.105), # pinched above band
    (0.57, 0.135), # closed golden straw collar (top-capped!)
]

def bundle_color(z, seg_i):
    if 0.37 <= z <= 0.47:
        return (0.58, 0.16, 0.09, 1.0)
    t = max(0.0, min(1.0, z / 0.57))
    shimmer = 0.04 * math.sin(seg_i * 2.1)
    return (
        min(1.0, 0.72 + 0.14 * t + shimmer),
        min(1.0, 0.56 + 0.16 * t + shimmer * 0.7),
        0.20 + 0.08 * t,
        1.0,
    )

add_ring_stack(bundle_rings, bundle_color, segs=7)

# 2. Dense wheat-ear crown (15 staggered stalks & notched ears, tight spread so ears nearly touch!)
# Center core (3 tall upright ears)
for i in range(3):
    ang = (i / 3.0) * math.tau + 0.35
    h = 1.12 + 0.05 * (i % 2)
    add_segmented_wheat_stalk(ang, base_r=0.025, top_r=0.055, height=h, ear_len=0.25, ear_r=0.046, nod=0.0)

# Middle dense ring (6 upright-tilted ears at staggered heights)
for i in range(6):
    ang = (i / 6.0) * math.tau + 0.15
    h = 0.96 + 0.09 * ((i * 2) % 3) / 2.0
    add_segmented_wheat_stalk(ang, base_r=0.055, top_r=0.125, height=h, ear_len=0.24, ear_r=0.045, nod=0.05)

# Outer ring (6 tighter ears; only 3 gently nodding outward)
for i in range(6):
    ang = (i / 6.0) * math.tau + 0.65
    is_nod = (i % 2 == 0)
    h = 0.84 + 0.08 * (i % 3) / 2.0
    top_r = 0.195 if is_nod else 0.160
    add_segmented_wheat_stalk(ang, base_r=0.085, top_r=top_r, height=h, ear_len=0.23, ear_r=0.044, nod=0.55 if is_nod else 0.10)

# 3. Splayed straw skirt tufts around the foot (5 tufts)
for i in range(5):
    ang = (i / 5.0) * math.tau + 0.25
    add_base_straw_tuft(ang, 0.33 + 0.02 * (i % 2), 0.34)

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
print(f"[Civitas3] Exported dense 15-ear single-mesh wheat sheaf: {OUT_PATH} ({tri_count} triangles)")
