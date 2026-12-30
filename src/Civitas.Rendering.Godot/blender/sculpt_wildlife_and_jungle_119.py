# Civitas #119 — Living Animal, Insect & Arachnid Kingdom + Exotic Jungle Flora
# Blender 5.3.1 headless sculptor exporting 19 clean, charming, painterly low-poly .glb assets.
#
# Orientation guarantee:
#   Helper pt(x, fwd, up) maps to Blender (x, -fwd, up).
#   With glTF export_yup=True:
#     Blender +X  -> glTF/Godot +X (Right/Left)
#     Blender +Z  -> glTF/Godot +Y (Up, feet rest at y=0)
#     Blender -Y  -> glTF/Godot +Z (FORWARD! Nose/head/eyes strictly face +Z)
#   So Godot locomotion yaw = atan2(vx, vz) ALWAYS moves strictly forward!
#
# Run headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python sculpt_wildlife_and_jungle_119.py

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
WILDLIFE_DIR = os.path.join(PROJECT_DIR, "assets", "wildlife")
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
os.makedirs(WILDLIFE_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def pt(x, fwd, up):
    """Map (right_x, forward_z_in_godot, height_y_in_godot) -> Blender (x, -fwd, up)."""
    return Vector((x, -fwd, up))


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_vcol_material(name, roughness=0.56, metallic=0.0, emission_strength=0.0):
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


def paint_verts(bm, verts, col_layer, color_or_fn):
    vert_set = set(verts)
    is_fn = callable(color_or_fn)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            for loop in f.loops:
                c = color_or_fn(loop.vert.co) if is_fn else color_or_fn
                loop[col_layer] = (
                    clamp(c[0], 0.0, 1.0),
                    clamp(c[1], 0.0, 1.0),
                    clamp(c[2], 0.0, 1.0),
                    1.0,
                )


def add_ellipsoid(bm, center_xyz, radii_xyz, rot_xyz=(0.0, 0.0, 0.0), subdivs=1):
    """Add an ellipsoid at Blender coords center_xyz with radii (rx, ry, rz)."""
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    rm = Euler(rot_xyz, "XYZ").to_matrix()
    c = Vector(center_xyz)
    for v in ret["verts"]:
        p = v.co
        local = Vector((p.x * radii_xyz[0], p.y * radii_xyz[1], p.z * radii_xyz[2]))
        v.co = c + rm @ local
    return ret["verts"]


def add_limb(bm, p0, p1, r0, r1, segs=5, cap_bottom=True, cap_top=True):
    """Add a clean low-poly tapered limb/tube from p0 to p1 in Blender coordinates."""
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
    if cap_bottom:
        bm.faces.new(list(reversed(ring0)))
    if cap_top:
        bm.faces.new(ring1)
    return ring0 + ring1


def add_polyline_tube(bm, points, radii, segs=5, cap_ends=True):
    """Sweep a low-poly tapered tube along a list of 3D points."""
    if len(points) < 2:
        return []
    all_verts = []
    rings = []
    for idx, p in enumerate(points):
        pv = Vector(p)
        if idx == 0:
            tan = (Vector(points[1]) - pv).normalized()
        elif idx == len(points) - 1:
            tan = (pv - Vector(points[idx - 1])).normalized()
        else:
            tan = (Vector(points[idx + 1]) - Vector(points[idx - 1])).normalized()
        up = Vector((0.0, 0.0, 1.0)) if abs(tan.z) < 0.92 else Vector((1.0, 0.0, 0.0))
        x_ax = up.cross(tan).normalized()
        y_ax = tan.cross(x_ax).normalized()
        r = radii[idx]
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            d = x_ax * math.cos(ang) + y_ax * math.sin(ang)
            v = bm.verts.new(pv + d * r)
            ring.append(v)
            all_verts.append(v)
        rings.append(ring)

    for idx in range(len(rings) - 1):
        r0, r1 = rings[idx], rings[idx + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    if cap_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    return all_verts


def add_cone(bm, base_pos, tip_pos, radius, segs=5):
    v0 = Vector(base_pos)
    v1 = Vector(tip_pos)
    vec = v1 - v0
    if vec.length < 1e-4:
        return []
    z_ax = vec.normalized()
    up = Vector((0.0, 0.0, 1.0)) if abs(z_ax.z) < 0.92 else Vector((1.0, 0.0, 0.0))
    x_ax = up.cross(z_ax).normalized()
    y_ax = z_ax.cross(x_ax).normalized()
    ring = []
    for i in range(segs):
        ang = (i / float(segs)) * math.tau
        d = x_ax * math.cos(ang) + y_ax * math.sin(ang)
        ring.append(bm.verts.new(v0 + d * radius))
    tip = bm.verts.new(v1)
    for i in range(segs):
        inext = (i + 1) % segs
        bm.faces.new((ring[i], ring[inext], tip))
    bm.faces.new(list(reversed(ring)))
    return ring + [tip]


def add_eyes(bm, col_layer, x_off, fwd, up, r=0.032, col=(0.06, 0.05, 0.05)):
    for sx in (-1.0, 1.0):
        ev = add_ellipsoid(bm, pt(sx * x_off, fwd, up), (r, r, r), subdivs=1)
        paint_verts(bm, ev, col_layer, col)


def finalize_and_export(bm, obj_name, mat, out_dir, filename, smooth=False):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.smooth = smooth
        for loop in f.loops:
            v = loop.vert
            loop[uv_layer].uv = (clamp(v.co.x * 0.4 + 0.5, 0.0, 1.0), clamp(v.co.y * 0.4 + 0.5, 0.0, 1.0))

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
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    print(
        f"[OK] {filename:28s} | {tris:4d} tris | "
        f"godot_fwd=[{-max(ys):.2f}..{-min(ys):.2f}] h=[{min(zs):.2f}..{max(zs):.2f}]"
    )


# ===========================================================================
# PART 1A — LARGE & MEDIUM WILDLIFE (11 Animals, ALL facing +Z in Godot!)
# ===========================================================================

def build_animal_lion():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Torso
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.56), (0.24, 0.44, 0.23), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.86, 0.67, 0.28) if p.z > 0.50 else (0.93, 0.80, 0.46))

    # Fluffy russet mane ring around chest/neck
    mane = add_ellipsoid(bm, pt(0.0, 0.34, 0.66), (0.29, 0.26, 0.29), subdivs=2)
    paint_verts(bm, mane, col, lambda p: (0.58, 0.27, 0.10) if p.z > 0.62 else (0.45, 0.19, 0.07))

    # Head & muzzle (+fwd)
    head = add_ellipsoid(bm, pt(0.0, 0.52, 0.70), (0.17, 0.18, 0.16), subdivs=2)
    paint_verts(bm, head, col, (0.88, 0.69, 0.30))
    muzzle = add_ellipsoid(bm, pt(0.0, 0.67, 0.65), (0.10, 0.10, 0.08), subdivs=1)
    paint_verts(bm, muzzle, col, (0.94, 0.82, 0.52))
    nose = add_ellipsoid(bm, pt(0.0, 0.75, 0.68), (0.045, 0.035, 0.032), subdivs=1)
    paint_verts(bm, nose, col, (0.18, 0.11, 0.08))
    add_eyes(bm, col, 0.095, 0.63, 0.74, r=0.028)

    # Round ears
    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.13, 0.47, 0.84), (0.055, 0.045, 0.055), subdivs=1)
        paint_verts(bm, ear, col, (0.80, 0.58, 0.22))

    # 4 sturdy legs
    for sx in (-0.14, 0.14):
        for fy in (0.28, -0.30):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.46), 0.068, 0.085, segs=5)
            paint_verts(bm, leg, col, (0.83, 0.63, 0.25))

    # Sweeping tail with dark russet tuft
    tail = add_polyline_tube(bm, [pt(0.0, -0.40, 0.56), pt(0.0, -0.62, 0.46), pt(0.0, -0.78, 0.54)], [0.042, 0.032, 0.026], segs=5)
    paint_verts(bm, tail, col, (0.82, 0.62, 0.24))
    tuft = add_ellipsoid(bm, pt(0.0, -0.82, 0.56), (0.065, 0.085, 0.065), subdivs=1)
    paint_verts(bm, tuft, col, (0.44, 0.18, 0.07))

    mat = make_vcol_material("LionMat", roughness=0.62)
    finalize_and_export(bm, "AnimalLion", mat, WILDLIFE_DIR, "animal_lion.glb")


def build_animal_wolf():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Sleek silver-slate torso
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.52), (0.19, 0.42, 0.20), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.44, 0.48, 0.54) if p.z > 0.50 else (0.76, 0.78, 0.80))

    # Neck & chest fluff
    chest = add_ellipsoid(bm, pt(0.0, 0.32, 0.60), (0.18, 0.18, 0.19), subdivs=1)
    paint_verts(bm, chest, col, (0.74, 0.77, 0.80))

    # Head + pointed snout
    head = add_ellipsoid(bm, pt(0.0, 0.48, 0.72), (0.14, 0.16, 0.14), subdivs=2)
    paint_verts(bm, head, col, (0.46, 0.50, 0.56))
    snout = add_limb(bm, pt(0.0, 0.56, 0.69), pt(0.0, 0.76, 0.66), 0.085, 0.042, segs=5)
    paint_verts(bm, snout, col, (0.68, 0.71, 0.75))
    nose = add_ellipsoid(bm, pt(0.0, 0.77, 0.67), (0.032, 0.028, 0.026), subdivs=1)
    paint_verts(bm, nose, col, (0.10, 0.10, 0.12))
    add_eyes(bm, col, 0.082, 0.58, 0.76, r=0.024, col=(0.95, 0.75, 0.18))

    # Pointed Nordic ears
    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.09, 0.44, 0.81), pt(sx * 0.12, 0.47, 0.96), 0.052, segs=4)
        paint_verts(bm, ear, col, (0.36, 0.40, 0.46))

    # 4 legs
    for sx in (-0.11, 0.11):
        for fy in (0.27, -0.28):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.44), 0.048, 0.065, segs=5)
            paint_verts(bm, leg, col, (0.52, 0.56, 0.61))

    # Bushy silver tail
    tail = add_polyline_tube(bm, [pt(0.0, -0.38, 0.50), pt(0.0, -0.60, 0.36), pt(0.0, -0.76, 0.30)], [0.055, 0.075, 0.035], segs=5)
    paint_verts(bm, tail, col, (0.40, 0.44, 0.50))

    mat = make_vcol_material("WolfMat", roughness=0.64)
    finalize_and_export(bm, "AnimalWolf", mat, WILDLIFE_DIR, "animal_wolf.glb")


def build_animal_bear():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Cozy chunky brown body
    body = add_ellipsoid(bm, pt(0.0, -0.02, 0.56), (0.32, 0.48, 0.31), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.42, 0.25, 0.13) if p.z > 0.50 else (0.34, 0.20, 0.10))

    # Shoulder hump
    hump = add_ellipsoid(bm, pt(0.0, 0.22, 0.72), (0.25, 0.22, 0.20), subdivs=1)
    paint_verts(bm, hump, col, (0.39, 0.23, 0.12))

    # Round head + lighter snout
    head = add_ellipsoid(bm, pt(0.0, 0.52, 0.68), (0.21, 0.21, 0.19), subdivs=2)
    paint_verts(bm, head, col, (0.44, 0.27, 0.14))
    snout = add_ellipsoid(bm, pt(0.0, 0.70, 0.63), (0.11, 0.12, 0.095), subdivs=1)
    paint_verts(bm, snout, col, (0.66, 0.48, 0.30))
    nose = add_ellipsoid(bm, pt(0.0, 0.80, 0.66), (0.045, 0.036, 0.034), subdivs=1)
    paint_verts(bm, nose, col, (0.12, 0.08, 0.06))
    add_eyes(bm, col, 0.115, 0.66, 0.73, r=0.028)

    # Round bear ears
    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.16, 0.47, 0.85), (0.065, 0.045, 0.065), subdivs=1)
        paint_verts(bm, ear, col, (0.36, 0.21, 0.10))

    # 4 thick cozy legs
    for sx in (-0.18, 0.18):
        for fy in (0.28, -0.32):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.44), 0.095, 0.115, segs=5)
            paint_verts(bm, leg, col, (0.36, 0.21, 0.10))

    # Stubby cute tail
    tail = add_ellipsoid(bm, pt(0.0, -0.49, 0.56), (0.065, 0.070, 0.065), subdivs=1)
    paint_verts(bm, tail, col, (0.36, 0.21, 0.10))

    mat = make_vcol_material("BearMat", roughness=0.68)
    finalize_and_export(bm, "AnimalBear", mat, WILDLIFE_DIR, "animal_bear.glb")


def build_animal_deer():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Graceful warm-fawn torso
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.60), (0.18, 0.40, 0.19), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.72, 0.47, 0.25) if p.z > 0.56 else (0.92, 0.86, 0.74))

    # Slender neck
    neck = add_limb(bm, pt(0.0, 0.28, 0.64), pt(0.0, 0.44, 0.96), 0.105, 0.075, segs=5)
    paint_verts(bm, neck, col, (0.74, 0.49, 0.27))

    # Head & muzzle
    head = add_ellipsoid(bm, pt(0.0, 0.50, 1.00), (0.105, 0.15, 0.10), subdivs=2)
    paint_verts(bm, head, col, (0.74, 0.49, 0.27))
    nose = add_ellipsoid(bm, pt(0.0, 0.64, 0.97), (0.036, 0.032, 0.028), subdivs=1)
    paint_verts(bm, nose, col, (0.14, 0.10, 0.08))
    add_eyes(bm, col, 0.072, 0.56, 1.03, r=0.022)

    # Large ears + cute branching antlers
    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.08, 0.44, 1.05), pt(sx * 0.20, 0.42, 1.15), 0.042, segs=4)
        paint_verts(bm, ear, col, (0.78, 0.56, 0.34))
        a1 = add_limb(bm, pt(sx * 0.05, 0.48, 1.08), pt(sx * 0.16, 0.46, 1.32), 0.022, 0.014, segs=4)
        a2 = add_limb(bm, pt(sx * 0.11, 0.47, 1.20), pt(sx * 0.19, 0.56, 1.30), 0.016, 0.010, segs=4)
        a3 = add_limb(bm, pt(sx * 0.13, 0.46, 1.24), pt(sx * 0.09, 0.52, 1.36), 0.015, 0.009, segs=4)
        paint_verts(bm, a1 + a2 + a3, col, (0.86, 0.80, 0.68))

    # 4 slender legs
    for sx in (-0.10, 0.10):
        for fy in (0.26, -0.26):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.54), 0.036, 0.052, segs=5)
            paint_verts(bm, leg, col, (0.66, 0.42, 0.22))

    # White-tipped tail
    tail = add_ellipsoid(bm, pt(0.0, -0.41, 0.62), (0.055, 0.075, 0.055), subdivs=1)
    paint_verts(bm, tail, col, (0.95, 0.92, 0.86))

    mat = make_vcol_material("DeerMat", roughness=0.60)
    finalize_and_export(bm, "AnimalDeer", mat, WILDLIFE_DIR, "animal_deer.glb")


def build_animal_horse():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Spirited chestnut-bay barrel torso
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.66), (0.23, 0.48, 0.24), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.58, 0.28, 0.12) if p.z > 0.60 else (0.50, 0.23, 0.10))

    # Arched neck
    neck = add_limb(bm, pt(0.0, 0.34, 0.72), pt(0.0, 0.52, 1.08), 0.145, 0.105, segs=5)
    paint_verts(bm, neck, col, (0.56, 0.27, 0.12))

    # Dark flowing mane along back of neck
    mane = add_polyline_tube(bm, [pt(0.0, 0.26, 0.86), pt(0.0, 0.37, 1.00), pt(0.0, 0.47, 1.15)], [0.055, 0.062, 0.048], segs=5)
    paint_verts(bm, mane, col, (0.14, 0.09, 0.07))

    # Sculpted head & snout
    head = add_ellipsoid(bm, pt(0.0, 0.56, 1.10), (0.115, 0.15, 0.115), subdivs=2)
    paint_verts(bm, head, col, (0.58, 0.29, 0.13))
    muzzle = add_limb(bm, pt(0.0, 0.62, 1.07), pt(0.0, 0.82, 0.96), 0.092, 0.062, segs=5)
    paint_verts(bm, muzzle, col, (0.52, 0.26, 0.12))
    blaze = add_ellipsoid(bm, pt(0.0, 0.71, 1.06), (0.032, 0.075, 0.025), subdivs=1)
    paint_verts(bm, blaze, col, (0.95, 0.93, 0.88))
    add_eyes(bm, col, 0.085, 0.62, 1.13, r=0.024)

    # Pointed horse ears
    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.065, 0.52, 1.18), pt(sx * 0.085, 0.55, 1.30), 0.036, segs=4)
        paint_verts(bm, ear, col, (0.52, 0.25, 0.11))

    # 4 legs with dark hooves
    for sx in (-0.13, 0.13):
        for fy in (0.31, -0.32):
            leg = add_limb(bm, pt(sx, fy, 0.10), pt(sx, fy, 0.60), 0.048, 0.072, segs=5)
            paint_verts(bm, leg, col, (0.50, 0.24, 0.10))
            hoof = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.11), 0.052, 0.048, segs=5)
            paint_verts(bm, hoof, col, (0.16, 0.13, 0.11))

    # Flowing dark tail
    tail = add_polyline_tube(bm, [pt(0.0, -0.46, 0.68), pt(0.0, -0.62, 0.52), pt(0.0, -0.66, 0.26)], [0.058, 0.075, 0.038], segs=5)
    paint_verts(bm, tail, col, (0.14, 0.09, 0.07))

    mat = make_vcol_material("HorseMat", roughness=0.56)
    finalize_and_export(bm, "AnimalHorse", mat, WILDLIFE_DIR, "animal_horse.glb")


def build_animal_elephant():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Plump dusty-grey body
    body = add_ellipsoid(bm, pt(0.0, -0.04, 0.66), (0.36, 0.50, 0.36), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.55, 0.56, 0.58) if p.z > 0.60 else (0.46, 0.47, 0.49))

    # Big round head
    head = add_ellipsoid(bm, pt(0.0, 0.46, 0.78), (0.27, 0.26, 0.27), subdivs=2)
    paint_verts(bm, head, col, (0.57, 0.58, 0.60))
    add_eyes(bm, col, 0.18, 0.64, 0.84, r=0.032)

    # Big charming floppy ears
    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.34, 0.38, 0.78), (0.07, 0.22, 0.26), rot_xyz=(0.0, 0.0, sx * 0.35), subdivs=1)
        paint_verts(bm, ear, col, (0.52, 0.52, 0.55))

    # Curved trunk facing +fwd!
    trunk = add_polyline_tube(
        bm,
        [pt(0.0, 0.66, 0.72), pt(0.0, 0.84, 0.56), pt(0.0, 0.88, 0.32), pt(0.0, 0.96, 0.24)],
        [0.105, 0.082, 0.062, 0.048],
        segs=6,
    )
    paint_verts(bm, trunk, col, (0.54, 0.55, 0.57))

    # Bright ivory tusks
    for sx in (-1.0, 1.0):
        tusk = add_polyline_tube(
            bm,
            [pt(sx * 0.12, 0.62, 0.64), pt(sx * 0.16, 0.80, 0.58), pt(sx * 0.18, 0.94, 0.64)],
            [0.036, 0.028, 0.012],
            segs=5,
        )
        paint_verts(bm, tusk, col, (0.96, 0.93, 0.84))

    # 4 sturdy pillar legs
    for sx in (-0.21, 0.21):
        for fy in (0.28, -0.34):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.48), 0.115, 0.125, segs=6)
            paint_verts(bm, leg, col, (0.49, 0.50, 0.52))

    # Little tail
    tail = add_limb(bm, pt(0.0, -0.52, 0.62), pt(0.0, -0.66, 0.36), 0.032, 0.022, segs=4)
    paint_verts(bm, tail, col, (0.44, 0.45, 0.47))

    mat = make_vcol_material("ElephantMat", roughness=0.68)
    finalize_and_export(bm, "AnimalElephant", mat, WILDLIFE_DIR, "animal_elephant.glb")


def build_animal_camel():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Warm sand-tan body + iconic hump
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.68), (0.22, 0.44, 0.23), subdivs=2)
    paint_verts(bm, body, col, (0.82, 0.66, 0.40))
    hump = add_ellipsoid(bm, pt(0.0, -0.02, 0.96), (0.19, 0.24, 0.22), subdivs=2)
    paint_verts(bm, hump, col, (0.76, 0.58, 0.33))

    # Long sweeping U-curved neck
    neck = add_polyline_tube(
        bm,
        [pt(0.0, 0.34, 0.66), pt(0.0, 0.54, 0.62), pt(0.0, 0.64, 0.88), pt(0.0, 0.66, 1.12)],
        [0.12, 0.10, 0.088, 0.082],
        segs=5,
    )
    paint_verts(bm, neck, col, (0.80, 0.64, 0.38))

    # Head + gentle muzzle
    head = add_ellipsoid(bm, pt(0.0, 0.72, 1.14), (0.095, 0.17, 0.095), subdivs=2)
    paint_verts(bm, head, col, (0.84, 0.68, 0.42))
    add_eyes(bm, col, 0.072, 0.76, 1.17, r=0.022)
    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.085, 0.63, 1.21), (0.032, 0.025, 0.038), subdivs=1)
        paint_verts(bm, ear, col, (0.74, 0.56, 0.32))

    # 4 tall slender legs
    for sx in (-0.12, 0.12):
        for fy in (0.28, -0.28):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.60), 0.044, 0.062, segs=5)
            paint_verts(bm, leg, col, (0.76, 0.60, 0.36))

    # Tufted tail
    tail = add_limb(bm, pt(0.0, -0.43, 0.68), pt(0.0, -0.54, 0.42), 0.030, 0.022, segs=4)
    paint_verts(bm, tail, col, (0.68, 0.50, 0.28))

    mat = make_vcol_material("CamelMat", roughness=0.66)
    finalize_and_export(bm, "AnimalCamel", mat, WILDLIFE_DIR, "animal_camel.glb")


def build_animal_penguin():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Plump upright body (black back, white front belly!)
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.40), (0.20, 0.19, 0.32), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.95, 0.96, 0.98) if p.y < -0.02 else (0.12, 0.15, 0.20))

    # Cute round dark head + white cheeks
    head = add_ellipsoid(bm, pt(0.0, 0.02, 0.74), (0.15, 0.15, 0.15), subdivs=2)
    paint_verts(bm, head, col, lambda p: (0.96, 0.88, 0.55) if (p.y < -0.03 and p.z < 0.71) else (0.11, 0.14, 0.19))

    # Bright orange beak (+fwd)
    beak = add_cone(bm, pt(0.0, 0.14, 0.72), pt(0.0, 0.29, 0.69), 0.050, segs=5)
    paint_verts(bm, beak, col, (0.96, 0.50, 0.10))
    add_eyes(bm, col, 0.075, 0.13, 0.77, r=0.022, col=(0.04, 0.04, 0.06))

    # Flippers
    for sx in (-1.0, 1.0):
        flip = add_ellipsoid(bm, pt(sx * 0.22, -0.01, 0.42), (0.045, 0.095, 0.21), rot_xyz=(0.0, sx * 0.24, 0.0), subdivs=1)
        paint_verts(bm, flip, col, (0.12, 0.15, 0.20))

    # Orange webbed feet
    for sx in (-0.085, 0.085):
        foot = add_ellipsoid(bm, pt(sx, 0.06, 0.04), (0.065, 0.10, 0.036), subdivs=1)
        paint_verts(bm, foot, col, (0.95, 0.48, 0.10))

    mat = make_vcol_material("PenguinMat", roughness=0.50)
    finalize_and_export(bm, "AnimalPenguin", mat, WILDLIFE_DIR, "animal_penguin.glb")


def build_animal_fox():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Bright russet-red body with cream underside
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.42), (0.16, 0.34, 0.16), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.86, 0.33, 0.10) if p.z > 0.39 else (0.96, 0.92, 0.85))

    # Cream chest
    chest = add_ellipsoid(bm, pt(0.0, 0.26, 0.46), (0.14, 0.13, 0.14), subdivs=1)
    paint_verts(bm, chest, col, (0.96, 0.92, 0.85))

    # Cute triangular head + pointed snout
    head = add_ellipsoid(bm, pt(0.0, 0.40, 0.58), (0.13, 0.14, 0.12), subdivs=2)
    paint_verts(bm, head, col, (0.88, 0.34, 0.10))
    snout = add_cone(bm, pt(0.0, 0.48, 0.55), pt(0.0, 0.68, 0.52), 0.068, segs=5)
    paint_verts(bm, snout, col, lambda p: (0.95, 0.90, 0.82) if p.z < 0.54 else (0.88, 0.34, 0.10))
    nose = add_ellipsoid(bm, pt(0.0, 0.68, 0.52), (0.026, 0.024, 0.022), subdivs=1)
    paint_verts(bm, nose, col, (0.08, 0.07, 0.07))
    add_eyes(bm, col, 0.075, 0.49, 0.61, r=0.022)

    # Big pointed dark-tipped ears
    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.085, 0.36, 0.66), pt(sx * 0.12, 0.39, 0.82), 0.050, segs=4)
        paint_verts(bm, ear, col, lambda p: (0.16, 0.12, 0.10) if p.z > 0.76 else (0.86, 0.33, 0.10))

    # 4 dark-stocking legs
    for sx in (-0.09, 0.09):
        for fy in (0.21, -0.22):
            leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.34), 0.036, 0.050, segs=5)
            paint_verts(bm, leg, col, lambda p: (0.18, 0.13, 0.11) if p.z < 0.18 else (0.84, 0.32, 0.10))

    # Big iconic white-tipped bushy tail
    tail = add_polyline_tube(
        bm,
        [pt(0.0, -0.30, 0.42), pt(0.0, -0.52, 0.40), pt(0.0, -0.74, 0.36), pt(0.0, -0.88, 0.38)],
        [0.065, 0.115, 0.105, 0.045],
        segs=6,
    )
    paint_verts(bm, tail, col, lambda p: (0.97, 0.95, 0.90) if p.y > 0.68 else (0.88, 0.34, 0.10))

    mat = make_vcol_material("FoxMat", roughness=0.58)
    finalize_and_export(bm, "AnimalFox", mat, WILDLIFE_DIR, "animal_fox.glb")


def build_animal_flamingo():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Long slender pink wading legs
    for sx, fy in ((-0.055, 0.02), (0.055, -0.02)):
        leg = add_limb(bm, pt(sx, fy, 0.0), pt(sx, fy, 0.56), 0.020, 0.022, segs=4)
        paint_verts(bm, leg, col, (0.94, 0.52, 0.56))

    # Graceful teardrop coral-pink body
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.64), (0.15, 0.28, 0.15), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.98, 0.46, 0.56) if p.z > 0.64 else (0.96, 0.64, 0.70))

    # S-curved slender neck
    neck = add_polyline_tube(
        bm,
        [pt(0.0, 0.22, 0.66), pt(0.0, 0.34, 0.78), pt(0.0, 0.26, 0.96), pt(0.0, 0.30, 1.12)],
        [0.052, 0.036, 0.034, 0.038],
        segs=5,
    )
    paint_verts(bm, neck, col, (0.98, 0.54, 0.62))

    # Small head + distinctive downward-curved black-tipped beak
    head = add_ellipsoid(bm, pt(0.0, 0.33, 1.14), (0.058, 0.072, 0.058), subdivs=1)
    paint_verts(bm, head, col, (0.98, 0.56, 0.64))
    beak = add_polyline_tube(bm, [pt(0.0, 0.38, 1.13), pt(0.0, 0.46, 1.11), pt(0.0, 0.48, 1.04)], [0.032, 0.026, 0.012], segs=4)
    paint_verts(bm, beak, col, lambda p: (0.10, 0.10, 0.12) if p.z < 1.08 else (0.96, 0.88, 0.82))
    add_eyes(bm, col, 0.042, 0.36, 1.16, r=0.015)

    # Folded wing accents
    for sx in (-1.0, 1.0):
        wing = add_ellipsoid(bm, pt(sx * 0.13, -0.02, 0.65), (0.045, 0.22, 0.10), subdivs=1)
        paint_verts(bm, wing, col, (0.94, 0.34, 0.46))

    mat = make_vcol_material("FlamingoMat", roughness=0.52)
    finalize_and_export(bm, "AnimalFlamingo", mat, WILDLIFE_DIR, "animal_flamingo.glb")


def build_animal_whale():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Majestic deep-blue whale body (streamlined, nose at +fwd, flukes at -fwd)
    body = add_polyline_tube(
        bm,
        [
            pt(0.0, 0.92, 0.28),
            pt(0.0, 0.68, 0.32),
            pt(0.0, 0.25, 0.34),
            pt(0.0, -0.25, 0.30),
            pt(0.0, -0.68, 0.24),
            pt(0.0, -0.95, 0.22),
        ],
        [0.14, 0.30, 0.36, 0.28, 0.16, 0.08],
        segs=8,
    )
    paint_verts(bm, body, col, lambda p: (0.14, 0.28, 0.48) if p.z > 0.26 else (0.76, 0.84, 0.90))

    # Wide sweeping pectoral flippers
    for sx in (-1.0, 1.0):
        fin = add_ellipsoid(bm, pt(sx * 0.44, 0.26, 0.18), (0.28, 0.13, 0.042), rot_xyz=(0.0, sx * 0.18, sx * -0.40), subdivs=1)
        paint_verts(bm, fin, col, (0.16, 0.32, 0.52))

    # Horizontal sweeping tail flukes
    for sx in (-1.0, 1.0):
        fluke = add_ellipsoid(bm, pt(sx * 0.26, -1.04, 0.23), (0.24, 0.14, 0.032), rot_xyz=(0.0, 0.0, sx * 0.32), subdivs=1)
        paint_verts(bm, fluke, col, (0.12, 0.25, 0.44))

    # Small dorsal fin
    dorsal = add_cone(bm, pt(0.0, -0.35, 0.54), pt(0.0, -0.46, 0.70), 0.075, segs=4)
    paint_verts(bm, dorsal, col, (0.12, 0.24, 0.42))

    add_eyes(bm, col, 0.24, 0.62, 0.30, r=0.028, col=(0.04, 0.06, 0.10))

    mat = make_vcol_material("WhaleMat", roughness=0.34)
    finalize_and_export(bm, "AnimalWhale", mat, WILDLIFE_DIR, "animal_whale.glb")


# ===========================================================================
# PART 1B — 1/4-SCALE DIORAMA CRITTERS (5 Insects, Arachnids & Small Reptiles)
# ===========================================================================

def build_critter_spider():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Striped golden-obsidian orb-weaver abdomen (rear, -fwd)
    abdomen = add_ellipsoid(bm, pt(0.0, -0.22, 0.30), (0.24, 0.30, 0.22), subdivs=2)
    paint_verts(
        bm,
        abdomen,
        col,
        lambda p: (0.94, 0.72, 0.14) if (math.sin(p.y * 28.0) > 0.15 and p.z > 0.28) else (0.14, 0.12, 0.16),
    )

    # Round cephalothorax (front, +fwd)
    ceph = add_ellipsoid(bm, pt(0.0, 0.18, 0.24), (0.16, 0.17, 0.14), subdivs=2)
    paint_verts(bm, ceph, col, (0.18, 0.15, 0.20))

    # Cute bright spider eyes facing +fwd
    add_eyes(bm, col, 0.065, 0.32, 0.27, r=0.028, col=(0.98, 0.85, 0.25))
    add_eyes(bm, col, 0.115, 0.29, 0.26, r=0.018, col=(0.95, 0.78, 0.22))

    # 8 arched spider legs (4 per side)
    leg_angles = (0.62, 0.22, -0.22, -0.62)
    for sx in (-1.0, 1.0):
        for idx, la in enumerate(leg_angles):
            ca, sa = math.cos(la), math.sin(la)
            p0 = pt(sx * 0.12, 0.14 + sa * 0.12, 0.24)
            p1 = pt(sx * (0.38 * ca + 0.10), 0.12 + sa * 0.44, 0.42)
            p2 = pt(sx * (0.58 * ca + 0.12), 0.10 + sa * 0.64, 0.02)
            leg = add_polyline_tube(bm, [p0, p1, p2], [0.032, 0.026, 0.016], segs=4)
            paint_verts(bm, leg, col, (0.18, 0.14, 0.18) if idx % 2 == 0 else (0.28, 0.22, 0.16))

    mat = make_vcol_material("SpiderMat", roughness=0.45)
    finalize_and_export(bm, "CritterSpider", mat, WILDLIFE_DIR, "critter_spider.glb")


def build_critter_dragonfly():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Iridescent teal-amber thorax
    thorax = add_ellipsoid(bm, pt(0.0, 0.14, 0.22), (0.11, 0.16, 0.11), subdivs=2)
    paint_verts(bm, thorax, col, (0.10, 0.72, 0.68))

    # Head with big iridescent amber compound eyes
    head = add_ellipsoid(bm, pt(0.0, 0.34, 0.23), (0.095, 0.085, 0.090), subdivs=1)
    paint_verts(bm, head, col, (0.14, 0.78, 0.72))
    add_eyes(bm, col, 0.072, 0.37, 0.25, r=0.048, col=(0.96, 0.68, 0.14))

    # Long slender segmented abdomen tail (-fwd)
    tail = add_polyline_tube(
        bm,
        [pt(0.0, 0.0, 0.22), pt(0.0, -0.28, 0.21), pt(0.0, -0.58, 0.20), pt(0.0, -0.84, 0.19)],
        [0.068, 0.052, 0.042, 0.026],
        segs=5,
    )
    paint_verts(
        bm,
        tail,
        col,
        lambda p: (0.12, 0.80, 0.74) if math.sin(p.y * 26.0) > 0.0 else (0.18, 0.42, 0.62),
    )

    # 4 outstretched translucent-tinted shimmering wings
    for sx in (-1.0, 1.0):
        w_front = add_ellipsoid(bm, pt(sx * 0.42, 0.18, 0.27), (0.38, 0.085, 0.014), rot_xyz=(0.0, sx * -0.08, sx * 0.12), subdivs=1)
        w_back = add_ellipsoid(bm, pt(sx * 0.36, 0.02, 0.26), (0.32, 0.075, 0.014), rot_xyz=(0.0, sx * -0.06, sx * -0.14), subdivs=1)
        paint_verts(bm, w_front + w_back, col, (0.76, 0.94, 0.98))

    mat = make_vcol_material("DragonflyMat", roughness=0.25, metallic=0.22, emission_strength=0.12)
    finalize_and_export(bm, "CritterDragonfly", mat, WILDLIFE_DIR, "critter_dragonfly.glb")


def build_critter_snake():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # S-curved emerald-gold snake resting on ground, raised head facing +fwd!
    spine = [
        pt(0.00, 0.48, 0.22),
        pt(0.02, 0.34, 0.16),
        pt(0.14, 0.18, 0.09),
        pt(0.04, 0.00, 0.09),
        pt(-0.16, -0.16, 0.08),
        pt(-0.08, -0.34, 0.07),
        pt(0.10, -0.48, 0.05),
        pt(0.18, -0.60, 0.03),
    ]
    radii = [0.065, 0.072, 0.082, 0.084, 0.076, 0.062, 0.042, 0.018]
    body = add_polyline_tube(bm, spine, radii, segs=6)
    paint_verts(
        bm,
        body,
        col,
        lambda p: (0.94, 0.78, 0.18) if (math.sin((p.y + p.x) * 20.0) > 0.45 and p.z > 0.08) else (0.14, 0.62, 0.24),
    )

    # Raised wedge head facing +fwd
    head = add_ellipsoid(bm, pt(0.0, 0.56, 0.24), (0.095, 0.12, 0.065), subdivs=2)
    paint_verts(bm, head, col, (0.12, 0.56, 0.20))
    add_eyes(bm, col, 0.062, 0.61, 0.27, r=0.022, col=(0.98, 0.80, 0.10))

    mat = make_vcol_material("SnakeMat", roughness=0.40)
    finalize_and_export(bm, "CritterSnake", mat, WILDLIFE_DIR, "critter_snake.glb")


def build_critter_scorpion():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Segmented amber-obsidian carapace
    body = add_ellipsoid(bm, pt(0.0, 0.02, 0.14), (0.18, 0.28, 0.10), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.68, 0.36, 0.10) if p.z > 0.14 else (0.24, 0.14, 0.08))

    # Two raised front pincers (chelae) reaching +fwd!
    for sx in (-1.0, 1.0):
        arm = add_polyline_tube(
            bm,
            [pt(sx * 0.14, 0.20, 0.14), pt(sx * 0.30, 0.34, 0.18), pt(sx * 0.24, 0.50, 0.20)],
            [0.042, 0.046, 0.064],
            segs=5,
        )
        claw_a = add_cone(bm, pt(sx * 0.24, 0.50, 0.20), pt(sx * 0.16, 0.64, 0.22), 0.036, segs=4)
        claw_b = add_cone(bm, pt(sx * 0.24, 0.50, 0.20), pt(sx * 0.30, 0.62, 0.20), 0.030, segs=4)
        paint_verts(bm, arm + claw_a + claw_b, col, (0.76, 0.42, 0.12))

    # 8 desert legs
    for sx in (-1.0, 1.0):
        for fy in (0.14, 0.04, -0.06, -0.16):
            leg = add_polyline_tube(
                bm,
                [pt(sx * 0.15, fy, 0.12), pt(sx * 0.32, fy, 0.18), pt(sx * 0.40, fy, 0.02)],
                [0.024, 0.020, 0.014],
                segs=4,
            )
            paint_verts(bm, leg, col, (0.42, 0.22, 0.08))

    # High arched stinging tail curving forward over back!
    tail = add_polyline_tube(
        bm,
        [
            pt(0.0, -0.24, 0.14),
            pt(0.0, -0.40, 0.24),
            pt(0.0, -0.36, 0.46),
            pt(0.0, -0.16, 0.58),
            pt(0.0, 0.04, 0.54),
        ],
        [0.068, 0.056, 0.048, 0.042, 0.038],
        segs=5,
    )
    paint_verts(bm, tail, col, (0.72, 0.38, 0.10))
    stinger = add_cone(bm, pt(0.0, 0.04, 0.54), pt(0.0, 0.18, 0.48), 0.032, segs=4)
    paint_verts(bm, stinger, col, (0.14, 0.09, 0.08))

    mat = make_vcol_material("ScorpionMat", roughness=0.38)
    finalize_and_export(bm, "CritterScorpion", mat, WILDLIFE_DIR, "critter_scorpion.glb")


def build_critter_frog():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Plump cute emerald frog body
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.18), (0.20, 0.24, 0.14), rot_xyz=(-0.22, 0.0, 0.0), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.18, 0.72, 0.22) if p.z > 0.15 else (0.86, 0.92, 0.62))

    # Big cute golden-amber bulging frog eyes facing +fwd!
    for sx in (-1.0, 1.0):
        socket = add_ellipsoid(bm, pt(sx * 0.11, 0.16, 0.30), (0.065, 0.065, 0.065), subdivs=1)
        paint_verts(bm, socket, col, (0.20, 0.76, 0.24))
        pupil = add_ellipsoid(bm, pt(sx * 0.12, 0.21, 0.31), (0.036, 0.036, 0.036), subdivs=1)
        paint_verts(bm, pupil, col, (0.96, 0.74, 0.10))

    # Front legs
    for sx in (-1.0, 1.0):
        fleg = add_limb(bm, pt(sx * 0.14, 0.16, 0.02), pt(sx * 0.13, 0.12, 0.16), 0.036, 0.032, segs=4)
        paint_verts(bm, fleg, col, (0.16, 0.66, 0.20))

    # Folded jumping hind legs
    for sx in (-1.0, 1.0):
        thigh = add_ellipsoid(bm, pt(sx * 0.21, -0.10, 0.14), (0.075, 0.13, 0.075), rot_xyz=(0.0, 0.0, sx * -0.35), subdivs=1)
        foot = add_ellipsoid(bm, pt(sx * 0.24, -0.04, 0.03), (0.065, 0.11, 0.028), subdivs=1)
        paint_verts(bm, thigh + foot, col, (0.14, 0.60, 0.18))

    mat = make_vcol_material("FrogMat", roughness=0.35)
    finalize_and_export(bm, "CritterFrog", mat, WILDLIFE_DIR, "critter_frog.glb")


# ===========================================================================
# PART 1C — DIVERSE EXOTIC JUNGLE FLORA (3 Assets in assets/glb/)
# ===========================================================================

def build_flora_giant_fern():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Mossy basal crown
    base = add_ellipsoid(bm, (0.0, 0.0, 0.10), (0.18, 0.18, 0.12), subdivs=1)
    paint_verts(bm, base, col, (0.18, 0.28, 0.10))

    # 9 lush spreading arched tropical giant fern fronds
    rng = random.Random(11901)
    for i in range(9):
        ang = (i / 9.0) * math.tau + rng.uniform(-0.15, 0.15)
        ca, sa = math.cos(ang), math.sin(ang)
        reach = rng.uniform(0.95, 1.25)
        peak_h = rng.uniform(0.62, 0.92)
        # Build flat arched frond blade from 5 cross-segments
        segs = [
            (0.08, 0.08, 0.06),
            (0.32, peak_h * 0.68, 0.22),
            (0.62, peak_h, 0.26),
            (0.86, peak_h * 0.80, 0.16),
            (1.00, peak_h * 0.42, 0.02),
        ]
        px, py = -sa, ca
        rings = []
        frond_verts = []
        for t, h, w in segs:
            r = t * reach
            c = Vector((ca * r, sa * r, h))
            vl = bm.verts.new(c - Vector((px * w, py * w, 0.03)))
            vm = bm.verts.new(c + Vector((0.0, 0.0, 0.03)))
            vr = bm.verts.new(c + Vector((px * w, py * w, -0.03)))
            rings.append((vl, vm, vr))
            frond_verts.extend([vl, vm, vr])
        for k in range(len(rings) - 1):
            a0, a1, a2 = rings[k]
            b0, b1, b2 = rings[k + 1]
            bm.faces.new((a0, a1, b1, b0))
            bm.faces.new((a1, a2, b2, b1))

        paint_verts(
            bm,
            frond_verts,
            col,
            lambda p, ph=peak_h: (
                0.08 + 0.26 * clamp(p.z / max(ph, 0.1), 0.0, 1.0),
                0.38 + 0.36 * clamp(p.z / max(ph, 0.1), 0.0, 1.0),
                0.10 + 0.10 * clamp(p.z / max(ph, 0.1), 0.0, 1.0),
            ),
        )

    mat = make_vcol_material("GiantFernMat", roughness=0.58)
    finalize_and_export(bm, "FloraGiantFern", mat, GLB_DIR, "flora_giant_fern.glb")


def build_flora_exotic_orchids():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Broad glossy dark-green tropical basal leaves
    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        leaf = add_ellipsoid(bm, (ca * 0.32, sa * 0.32, 0.14), (0.34, 0.16, 0.045), rot_xyz=(0.0, -0.32, ang), subdivs=1)
        paint_verts(bm, leaf, col, (0.06, 0.36, 0.14))

    # 5 arching orchid stems with vivid magenta, violet & gold blossom clusters!
    palette = [
        (0.94, 0.18, 0.62),  # vivid magenta
        (0.66, 0.22, 0.92),  # royal violet
        (0.98, 0.72, 0.14),  # tropical gold
        (0.96, 0.32, 0.54),  # coral-rose
        (0.78, 0.24, 0.88),  # orchid purple
    ]
    for i in range(5):
        ang = (i / 5.0) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        stem = add_polyline_tube(
            bm,
            [(ca * 0.06, sa * 0.06, 0.05), (ca * 0.22, sa * 0.22, 0.52), (ca * 0.36, sa * 0.36, 0.82)],
            [0.028, 0.022, 0.016],
            segs=4,
        )
        paint_verts(bm, stem, col, (0.14, 0.44, 0.16))

        petal_col = palette[i % len(palette)]
        for b_idx, (t, rad) in enumerate(((0.62, 0.13), (0.82, 0.15))):
            bx = ca * (0.20 + t * 0.22)
            by = sa * (0.20 + t * 0.22)
            bz = 0.22 + t * 0.66
            blossom = add_ellipsoid(bm, (bx, by, bz), (rad, rad, rad * 0.78), subdivs=1)
            paint_verts(bm, blossom, col, petal_col)
            core = add_ellipsoid(bm, (bx + ca * 0.04, by + sa * 0.04, bz + 0.03), (0.055, 0.055, 0.055), subdivs=1)
            paint_verts(bm, core, col, (0.99, 0.86, 0.20))

    mat = make_vcol_material("ExoticOrchidsMat", roughness=0.48, emission_strength=0.06)
    finalize_and_export(bm, "FloraExoticOrchids", mat, GLB_DIR, "flora_exotic_orchids.glb")


def build_flora_liana_canopy():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Sculpted rainforest trunk with flared buttress roots
    trunk = add_polyline_tube(
        bm,
        [(0.0, 0.0, 0.0), (0.06, -0.04, 0.65), (-0.05, 0.05, 1.35), (0.0, 0.0, 1.95)],
        [0.24, 0.16, 0.13, 0.10],
        segs=6,
    )
    paint_verts(bm, trunk, col, (0.34, 0.24, 0.15))

    for i in range(4):
        ang = (i / 4.0) * math.tau + 0.4
        root = add_limb(bm, (math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.0), (math.cos(ang) * 0.12, math.sin(ang) * 0.12, 0.55), 0.08, 0.06, segs=4)
        paint_verts(bm, root, col, (0.30, 0.22, 0.14))

    # Broad layered tropical rainforest canopy puffs
    canopy_puffs = [
        ((0.0, 0.0, 2.22), (0.92, 0.88, 0.46)),
        ((0.58, 0.32, 1.98), (0.64, 0.60, 0.38)),
        ((-0.55, 0.38, 2.02), (0.62, 0.58, 0.36)),
        ((0.18, -0.60, 1.96), (0.66, 0.60, 0.38)),
        ((-0.44, -0.42, 1.92), (0.58, 0.56, 0.34)),
    ]
    for pos, rad in canopy_puffs:
        puff = add_ellipsoid(bm, pos, rad, subdivs=2)
        paint_verts(
            bm,
            puff,
            col,
            lambda p: (
                0.06 + 0.16 * clamp((p.z - 1.65) / 0.95, 0.0, 1.0),
                0.34 + 0.30 * clamp((p.z - 1.65) / 0.95, 0.0, 1.0),
                0.12 + 0.08 * clamp((p.z - 1.65) / 0.95, 0.0, 1.0),
            ),
        )

    # Draping mossy hanging liana vines from canopy rim!
    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.3
        r = 0.72 + (i % 2) * 0.16
        vx, vy = math.cos(ang) * r, math.sin(ang) * r
        drop = 0.52 + (i % 3) * 0.22
        vine = add_polyline_tube(
            bm,
            [(vx, vy, 1.85), (vx * 1.04, vy * 1.04, 1.25), (vx * 0.98, vy * 0.98, drop)],
            [0.032, 0.026, 0.016],
            segs=4,
        )
        paint_verts(bm, vine, col, (0.20, 0.52, 0.18))

    mat = make_vcol_material("LianaCanopyMat", roughness=0.62)
    finalize_and_export(bm, "FloraLianaCanopy", mat, GLB_DIR, "flora_liana_canopy.glb")


def main():
    print("=== Civitas #119 Blender 5.3.1 Wildlife, Critters & Exotic Jungle Sculptor ===")
    # 11 Large & Medium Wildlife
    build_animal_lion()
    build_animal_wolf()
    build_animal_bear()
    build_animal_deer()
    build_animal_horse()
    build_animal_elephant()
    build_animal_camel()
    build_animal_penguin()
    build_animal_fox()
    build_animal_flamingo()
    build_animal_whale()

    # 5 1/4-Scale Diorama Critters
    build_critter_spider()
    build_critter_dragonfly()
    build_critter_snake()
    build_critter_scorpion()
    build_critter_frog()

    # 3 Diverse Exotic Jungle Plants
    build_flora_giant_fern()
    build_flora_exotic_orchids()
    build_flora_liana_canopy()
    print("=== Done! All 19 Civitas #119 .glb assets exported cleanly. ===")


if __name__ == "__main__":
    main()
