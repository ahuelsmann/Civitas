# Civitas 3 — Wave D: 6 Iconic Regional Storybook Diorama Animals (Blender 5.3.1, +Z Forward!)
# Builds: animal_elephant.glb, animal_giraffe.glb, animal_bison.glb, animal_camel.glb, animal_polar_bear.glb, animal_penguin.glb
# All models are cleanly oriented facing +Y in Blender (-> +Z in Godot glTF!) so 4-leg stride anim walks forward!

import bpy
import bmesh
import math
import os
from mathutils import Vector

WILD_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-issue-115-4x-graphics-framework\src\Civitas.Rendering.Godot\assets\wildlife"
os.makedirs(WILD_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, rough=0.72):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = rough
    return mat


def smooth_obj(obj, subsurf=1):
    if subsurf > 0:
        mod = obj.modifiers.new("Subsurf", 'SUBSURF')
        mod.levels = subsurf
        mod.render_levels = subsurf
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons:
        p.use_smooth = True


def add_ellipsoid(name, loc, scale, mat, rot=(0, 0, 0), subsurf=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    for v in obj.data.vertices:
        v.co.x *= scale[0]
        v.co.y *= scale[1]
        v.co.z *= scale[2]
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    smooth_obj(obj, subsurf)
    return obj


def add_tube(name, pts, radii, mat, sides=8):
    bm = bmesh.new()
    rings = []
    for idx, (pt, rad) in enumerate(zip(pts, radii)):
        p = Vector(pt)
        t = (Vector(pts[idx + 1]) - p).normalized() if idx < len(pts) - 1 else (p - Vector(pts[idx - 1])).normalized()
        up = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
        u = t.cross(up).normalized()
        v = t.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(s * math.tau / sides) + v * math.sin(s * math.tau / sides)) * rad) for s in range(sides)])
    for i in range(len(rings) - 1):
        for s in range(sides):
            sn = (s + 1) % sides
            bm.faces.new([rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]])
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    smooth_obj(obj, 1)
    return obj


def bake_vertex_colors_and_join():
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        return
    for o in meshes:
        col = (0.55, 0.42, 0.30, 1.0)
        if o.data.materials and o.data.materials[0] and o.data.materials[0].use_nodes:
            bsdf = o.data.materials[0].node_tree.nodes.get("Principled BSDF")
            if bsdf:
                bc = bsdf.inputs["Base Color"].default_value
                col = (bc[0], bc[1], bc[2], 1.0)
        me = o.data
        if not me.color_attributes:
            me.color_attributes.new(name="Color", type='BYTE_COLOR', domain='CORNER')
        ca = me.color_attributes.active_color
        # Bake warm storybook vertical AO tint into vertex colors so wegC_wildlife_anim.gdshader renders rich fur/skin!
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                vz = (o.matrix_world @ me.vertices[vi].co).z
                shade = max(0.76, min(1.08, 0.78 + vz * 0.24))
                ca.data[li].color = (min(1.0, col[0] * shade), min(1.0, col[1] * shade), min(1.0, col[2] * shade), 1.0)
    # Join all parts into ONE clean mesh and flip 180° around world Z=(0,0,0) so animal faces +Z in Godot!
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    joined = bpy.context.active_object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for v in joined.data.vertices:
        v.co.x = -v.co.x
        v.co.y = -v.co.y
    joined.data.update()


def export_glb(filename):
    bake_vertex_colors_and_join()
    path = os.path.join(WILD_DIR, filename)
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_apply=True, export_materials='EXPORT', export_vertex_color='ACTIVE')
    print(f"[WaveD] Exported {filename} ({os.path.getsize(path) // 1024} KB)")


def build_elephant():
    clear_scene()
    m_gray = make_mat("ElephGray", (0.42, 0.41, 0.43), rough=0.84)
    m_ivory = make_mat("ElephIvory", (0.95, 0.91, 0.80), rough=0.35)
    # Facing +Y before export flip -> faces +Z in Godot!
    add_ellipsoid("Body", (0, 0.0, 0.62), (0.36, 0.56, 0.38), m_gray)
    add_ellipsoid("Head", (0, 0.54, 0.72), (0.26, 0.25, 0.26), m_gray)
    add_ellipsoid("EarL", (-0.28, 0.46, 0.74), (0.06, 0.22, 0.26), m_gray, rot=(0, 0.25, -0.35))
    add_ellipsoid("EarR", (0.28, 0.46, 0.74), (0.06, 0.22, 0.26), m_gray, rot=(0, -0.25, 0.35))
    add_tube("Trunk", [(0, 0.74, 0.66), (0, 0.92, 0.42), (0, 0.88, 0.16), (0, 0.96, 0.10)], [0.10, 0.07, 0.05, 0.04], m_gray)
    add_tube("TuskL", [(-0.12, 0.70, 0.58), (-0.16, 0.94, 0.52), (-0.14, 1.06, 0.60)], [0.035, 0.025, 0.008], m_ivory, 6)
    add_tube("TuskR", [(0.12, 0.70, 0.58), (0.16, 0.94, 0.52), (0.14, 1.06, 0.60)], [0.035, 0.025, 0.008], m_ivory, 6)
    for lx, ly in [(-0.18, 0.30), (0.18, 0.30), (-0.18, -0.32), (0.18, -0.32)]:
        add_tube(f"Leg_{lx}_{ly}", [(lx, ly, 0.45), (lx, ly, 0.0)], [0.11, 0.09], m_gray, 7)
    export_glb("animal_elephant.glb")


def build_giraffe():
    clear_scene()
    m_gold = make_mat("GiraffeGold", (0.86, 0.64, 0.24), rough=0.76)
    m_spot = make_mat("GiraffeSpot", (0.42, 0.22, 0.09), rough=0.80)
    add_ellipsoid("Body", (0, 0.0, 0.76), (0.20, 0.40, 0.24), m_gold)
    add_tube("Neck", [(0, 0.26, 0.86), (0, 0.44, 1.56)], [0.11, 0.07], m_gold, 8)
    add_ellipsoid("Head", (0, 0.54, 1.62), (0.08, 0.16, 0.08), m_gold)
    add_ellipsoid("Mane", (0, 0.30, 1.24), (0.04, 0.06, 0.34), m_spot, rot=(-0.22, 0, 0), subsurf=0)
    for lx, ly in [(-0.11, 0.22), (0.11, 0.22), (-0.11, -0.24), (0.11, -0.24)]:
        add_tube(f"Leg_{lx}_{ly}", [(lx, ly, 0.68), (lx, ly, 0.0)], [0.055, 0.04], m_gold, 6)
    export_glb("animal_giraffe.glb")


def build_bison():
    clear_scene()
    m_dark = make_mat("BisonFur", (0.24, 0.14, 0.08), rough=0.88)
    m_hind = make_mat("BisonHind", (0.36, 0.22, 0.13), rough=0.86)
    m_horn = make_mat("BisonHorn", (0.86, 0.82, 0.72), rough=0.45)
    add_ellipsoid("ShoulderHump", (0, 0.18, 0.62), (0.30, 0.34, 0.34), m_dark)
    add_ellipsoid("Hind", (0, -0.22, 0.52), (0.24, 0.32, 0.25), m_hind)
    add_ellipsoid("Head", (0, 0.48, 0.54), (0.19, 0.20, 0.22), m_dark)
    add_tube("HornL", [(-0.14, 0.50, 0.68), (-0.26, 0.54, 0.76)], [0.035, 0.01], m_horn, 6)
    add_tube("HornR", [(0.14, 0.50, 0.68), (0.26, 0.54, 0.76)], [0.035, 0.01], m_horn, 6)
    for lx, ly in [(-0.14, 0.24), (0.14, 0.24), (-0.12, -0.28), (0.12, -0.28)]:
        add_tube(f"Leg_{lx}_{ly}", [(lx, ly, 0.42), (lx, ly, 0.0)], [0.07, 0.05], m_dark, 6)
    export_glb("animal_bison.glb")


def build_camel():
    clear_scene()
    m_sand = make_mat("CamelOchre", (0.76, 0.56, 0.32), rough=0.82)
    add_ellipsoid("Body", (0, 0.0, 0.68), (0.22, 0.44, 0.25), m_sand)
    add_ellipsoid("Hump", (0, -0.02, 0.94), (0.16, 0.22, 0.20), m_sand)
    add_tube("Neck", [(0, 0.34, 0.68), (0, 0.52, 0.78), (0, 0.58, 1.06)], [0.10, 0.08, 0.07], m_sand, 7)
    add_ellipsoid("Head", (0, 0.68, 1.08), (0.08, 0.16, 0.08), m_sand)
    for lx, ly in [(-0.12, 0.26), (0.12, 0.26), (-0.12, -0.26), (0.12, -0.26)]:
        add_tube(f"Leg_{lx}_{ly}", [(lx, ly, 0.62), (lx, ly, 0.0)], [0.055, 0.045], m_sand, 6)
    export_glb("animal_camel.glb")


def build_polar_bear():
    clear_scene()
    m_white = make_mat("PolarWhite", (0.94, 0.95, 0.97), rough=0.78)
    m_nose = make_mat("PolarNose", (0.12, 0.12, 0.14), rough=0.40)
    add_ellipsoid("Body", (0, 0.0, 0.46), (0.26, 0.48, 0.28), m_white)
    add_ellipsoid("Head", (0, 0.50, 0.54), (0.16, 0.22, 0.16), m_white)
    add_ellipsoid("Nose", (0, 0.70, 0.54), (0.045, 0.045, 0.04), m_nose, subsurf=0)
    for lx, ly in [(-0.14, 0.26), (0.14, 0.26), (-0.14, -0.28), (0.14, -0.28)]:
        add_tube(f"Leg_{lx}_{ly}", [(lx, ly, 0.36), (lx, ly, 0.0)], [0.09, 0.08], m_white, 7)
    export_glb("animal_polar_bear.glb")


def build_penguin():
    clear_scene()
    m_blk = make_mat("PengBlack", (0.10, 0.12, 0.16), rough=0.55)
    m_wht = make_mat("PengWhite", (0.95, 0.96, 0.98), rough=0.65)
    m_org = make_mat("PengBeak", (0.96, 0.54, 0.10), rough=0.48)
    add_ellipsoid("Back", (0, -0.02, 0.38), (0.18, 0.16, 0.34), m_blk)
    add_ellipsoid("Belly", (0, 0.06, 0.34), (0.14, 0.12, 0.28), m_wht)
    add_ellipsoid("Head", (0, 0.02, 0.72), (0.12, 0.12, 0.12), m_blk)
    add_ellipsoid("Beak", (0, 0.16, 0.70), (0.035, 0.09, 0.03), m_org, subsurf=0)
    add_ellipsoid("WingL", (-0.19, 0.0, 0.42), (0.04, 0.08, 0.20), m_blk, rot=(0, 0.25, 0), subsurf=0)
    add_ellipsoid("WingR", (0.19, 0.0, 0.42), (0.04, 0.08, 0.20), m_blk, rot=(0, -0.25, 0), subsurf=0)
    export_glb("animal_penguin.glb")


if __name__ == "__main__":
    build_elephant()
    build_giraffe()
    build_bison()
    build_camel()
    build_polar_bear()
    build_penguin()
    print("[WaveD] ALL 6 Iconic Regional Wildlife Models built successfully!")
