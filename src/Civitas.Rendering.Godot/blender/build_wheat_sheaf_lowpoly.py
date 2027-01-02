"""Build an ultra-lightweight, unmistakable single-mesh Golden Wheat Sheaf GLB (< 280 tris)
for Civitas 3 wildWheat resource tiles (avoids 10,848-tri wheat_stalk_clump.glb bloat)."""
import math
import os
import bpy
import bmesh

OUT_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "assets", "glb", "res_wheat_sheaf.glb")
)

bpy.ops.wm.read_factory_settings(use_empty=True)

bm = bmesh.new()
col_layer = bm.loops.layers.color.new("Col")

def add_tapered_ring_stack(rings, color_fn, offset_x=0.0, offset_y=0.0, tilt_x=0.0, tilt_y=0.0, segs=8):
    """Build a closed hourglass/sheaf cylinder from [(z, r), ...]."""
    ring_verts = []
    for z, r in rings:
        verts = []
        for i in range(segs):
            ang = (i / segs) * math.tau
            x = offset_x + math.cos(ang) * r + tilt_x * z
            y = offset_y + math.sin(ang) * r + tilt_y * z
            verts.append(bm.verts.new((x, y, z)))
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

    # Cap top & bottom
    top_z, top_v = ring_verts[-1]
    top_f = bm.faces.new(top_v)
    c_top = color_fn(top_z, 0)
    for loop in top_f.loops:
        loop[col_layer] = c_top

    bot_z, bot_v = ring_verts[0]
    bot_f = bm.faces.new(list(reversed(bot_v)))
    c_bot = color_fn(bot_z, 0)
    for loop in bot_f.loops:
        loop[col_layer] = c_bot

# Main central tied golden wheat sheaf (hourglass silhouette: wide base, cinched waist, flared golden ears)
sheaf_rings = [
    (0.00, 0.30),
    (0.18, 0.24),
    (0.38, 0.14),  # cinched waist
    (0.46, 0.15),  # twine band
    (0.66, 0.27),  # flared stalks
    (0.92, 0.36),  # full golden grain heads
    (1.06, 0.22),  # rounded crown
]

def sheaf_color(z, seg_i):
    # Warm crimson-brown tie band around the cinched waist
    if 0.36 <= z <= 0.48:
        return (0.48, 0.20, 0.10, 1.0)
    # Rich sunlit golden-amber grain heads at the top, warm straw at base
    t = max(0.0, min(1.0, z / 1.06))
    shimmer = 0.04 * math.sin(seg_i * 1.7)
    return (
        min(1.0, 0.72 + 0.24 * t + shimmer),
        min(1.0, 0.52 + 0.26 * t + shimmer * 0.7),
        max(0.0, 0.14 + 0.06 * t),
        1.0,
    )

add_tapered_ring_stack(sheaf_rings, sheaf_color, 0.0, 0.0, 0.0, 0.0, segs=8)

# 2 smaller leaning companion sheaves tucked at the base (unmistakable harvest bundle silhouette!)
small_rings = [
    (0.00, 0.21),
    (0.28, 0.11),
    (0.36, 0.12),
    (0.68, 0.24),
    (0.80, 0.14),
]
add_tapered_ring_stack(small_rings, sheaf_color, 0.30, 0.14, 0.16, 0.08, segs=6)
add_tapered_ring_stack(small_rings, sheaf_color, -0.26, 0.18, -0.14, 0.10, segs=6)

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
print(f"[Civitas3] Exported single-mesh low-poly wheat sheaf: {OUT_PATH} ({tri_count} triangles)")
