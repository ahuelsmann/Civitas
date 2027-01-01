# Civitas 3 — Sleek Animated Single Fish GLB for Living 12-Fish Swirling Schools (Blender 5.3.1, +Z Forward!)
import bpy
import bmesh
import math
import os
from mathutils import Vector

RES_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-issue-115-4x-graphics-framework\src\Civitas.Rendering.Godot\assets\resources"
os.makedirs(RES_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_single_fish(filename, top_col, belly_col, fin_col, length=1.0):
    clear_scene()
    bm = bmesh.new()
    # Streamlined fish body along Blender -Y -> Godot +Z (nose at y = -0.5, tail at y = +0.5)
    segs = 10
    sides = 10
    rings = []
    for i in range(segs + 1):
        t = i / segs # 0 = nose, 1 = tail peduncle
        y = (-0.48 + t * 0.86) * length
        # Fusiform hydrodynamic fish profile
        rx = math.sin(math.pow(t, 0.72) * math.pi) * 0.125 * length
        rz = math.sin(math.pow(t, 0.68) * math.pi) * 0.205 * length
        if t > 0.82:
            rx = max(rx, 0.022 * length)
            rz = max(rz, 0.036 * length)
        ring = []
        for s in range(sides):
            ang = s * math.tau / sides
            vx = math.cos(ang) * rx
            vz = math.sin(ang) * rz
            ring.append(bm.verts.new((vx, y, vz)))
        rings.append(ring)

    for i in range(segs):
        for s in range(sides):
            sn = (s + 1) % sides
            bm.faces.new([rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]])
    # Cap nose & tail
    nose = bm.verts.new((0.0, -0.52 * length, 0.0))
    for s in range(sides):
        sn = (s + 1) % sides
        bm.faces.new([nose, rings[0][sn], rings[0][s]])
    tail_c = bm.verts.new((0.0, 0.40 * length, 0.0))
    for s in range(sides):
        sn = (s + 1) % sides
        bm.faces.new([tail_c, rings[-1][s], rings[-1][sn]])

    # Graceful forked crescent tail fin
    tf0 = bm.verts.new((0.0, 0.36 * length, 0.03 * length))
    tf1 = bm.verts.new((0.0, 0.36 * length, -0.03 * length))
    tf_top = bm.verts.new((0.0, 0.62 * length, 0.20 * length))
    tf_mid = bm.verts.new((0.0, 0.48 * length, 0.0))
    tf_bot = bm.verts.new((0.0, 0.62 * length, -0.20 * length))
    bm.faces.new([tf0, tf_top, tf_mid])
    bm.faces.new([tf1, tf_mid, tf_bot])
    bm.faces.new([tf0, tf_mid, tf1])

    # Sleek dorsal fin
    d0 = bm.verts.new((0.0, -0.10 * length, 0.17 * length))
    d1 = bm.verts.new((0.0, 0.18 * length, 0.12 * length))
    d2 = bm.verts.new((0.0, 0.10 * length, 0.30 * length))
    bm.faces.new([d0, d2, d1])

    # Pectoral side fins (left & right)
    for sign in (-1.0, 1.0):
        p0 = bm.verts.new((sign * 0.10 * length, -0.16 * length, -0.03 * length))
        p1 = bm.verts.new((sign * 0.10 * length, -0.02 * length, -0.06 * length))
        p2 = bm.verts.new((sign * 0.26 * length, 0.04 * length, -0.10 * length))
        if sign > 0:
            bm.faces.new([p0, p2, p1])
        else:
            bm.faces.new([p0, p1, p2])

    mesh = bpy.data.meshes.new("FishMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Fish", mesh)
    bpy.context.collection.objects.link(obj)
    for p in mesh.polygons:
        p.use_smooth = True

    # Bake iridescent silver-teal-blue dorsal-to-belly vertex colors!
    ca = mesh.color_attributes.new(name="Color", type='BYTE_COLOR', domain='CORNER')
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = mesh.vertices[mesh.loops[li].vertex_index].co
            if v.y > 0.35 * length or abs(v.x) > 0.14 * length or v.z > 0.20 * length:
                col = fin_col
            else:
                h_t = max(0.0, min(1.0, (v.z / (0.20 * length)) * 0.5 + 0.5))
                col = (
                    belly_col[0] + (top_col[0] - belly_col[0]) * h_t,
                    belly_col[1] + (top_col[1] - belly_col[1]) * h_t,
                    belly_col[2] + (top_col[2] - belly_col[2]) * h_t,
                )
            ca.data[li].color = (col[0], col[1], col[2], 1.0)

    path = os.path.join(RES_DIR, filename)
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_apply=True, export_materials='EXPORT', export_vertex_color='ACTIVE')
    print(f"[Fish] Exported {filename} ({os.path.getsize(path) // 1024} KB)")


if __name__ == "__main__":
    # Shimmering Silver-Azure Coastal Fish & Deep-Blue Golden-Fin Tuna!
    build_single_fish("res_fish_shoal.glb", (0.14, 0.52, 0.78), (0.86, 0.94, 0.98), (0.48, 0.80, 0.94), 1.0)
    build_single_fish("res_tuna_school.glb", (0.08, 0.28, 0.58), (0.82, 0.90, 0.96), (0.94, 0.76, 0.24), 1.35)
