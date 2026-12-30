# Civitas #119-Polish — Organic Non-Wooden Animal, Insect & Arachnid Kingdom + Exotic Jungle Flora
# Blender 5.3.1 headless sculptor exporting 19 smooth, organic, charming low-poly .glb assets
# with clean COLOR_0 vertex colors AND baked UV2 (TEXCOORD_1) articulated limb-animation weights!
#
# Orientation guarantee:
#   Helper pt(x, fwd, up) maps to Blender (x, -fwd, up).
#   With glTF export_yup=True:
#     Blender +X  -> glTF/Godot +X (Right/Left)
#     Blender +Z  -> glTF/Godot +Y (Up, feet rest at y=0)
#     Blender -Y  -> glTF/Godot +Z (FORWARD! Nose/head/eyes strictly face +Z)
#   So Godot locomotion yaw = atan2(vx, vz) ALWAYS moves strictly forward!
#
# UV2 (TEXCOORD_1) Articulation Encoding (read in wegC_wildlife_anim.gdshader):
#   UV2.x = limb group phase:
#     -1.0 = front-left & back-right legs / left wing / left flipper
#     +1.0 = front-right & back-left legs / right wing / right flipper
#      0.0 = torso/spine (anchored)
#      0.5 = head/neck/tail (head/neck has VERTEX.z > 0, tail has VERTEX.z < 0)
#   UV2.y = articulation weight (0.0 at hip/shoulder/root joint -> 1.0 at hoof/paw/wingtip/tailtip)
#   Note: glTF 2.0 flips V (v_gltf = 1.0 - v_blender), so we write (phase, 1.0 - weight) in Blender.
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


def tag_uv2(uv2_map, verts, phase, weight):
    """Assign constant (phase, weight) UV2 articulation to a set of vertices."""
    for v in verts:
        if v.is_valid:
            uv2_map[v] = (float(phase), clamp(float(weight), 0.0, 1.0))


def tag_uv2_fn(uv2_map, verts, fn):
    """Assign per-vertex (phase, weight) from vertex position fn(v.co)."""
    for v in verts:
        if v.is_valid:
            ph, wt = fn(v.co)
            uv2_map[v] = (float(ph), clamp(float(wt), 0.0, 1.0))


def add_ellipsoid(bm, center_xyz, radii_xyz, rot_xyz=(0.0, 0.0, 0.0), subdivs=2):
    """Add a smooth organic ellipsoid at Blender coords center_xyz with radii (rx, ry, rz)."""
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    verts = [v for v in ret["verts"] if v.is_valid]
    rm = Euler(rot_xyz, "XYZ").to_matrix()
    c = Vector(center_xyz)
    for v in verts:
        p = v.co
        local = Vector((p.x * radii_xyz[0], p.y * radii_xyz[1], p.z * radii_xyz[2]))
        v.co = c + rm @ local
    return verts


def add_organic_sweep(
    bm,
    points,
    radii_xy,
    segs=8,
    cap_start=True,
    cap_end=True,
    uv2_map=None,
    uv2_phase=0.0,
    uv2_weights=None,
    dome_start=0.55,
    dome_end=0.55,
):
    """
    Sweep a smooth organic anatomical cross-section along a 3D spine with rounded domed caps.
    radii_xy: list of floats (circular) or (rx, rz) tuples (elliptical) per spine point.
    uv2_weights: optional list of articulation weights [0..1] per spine point.
    """
    n_pts = len(points)
    if n_pts < 2:
        return []

    def _get_r(idx):
        r = radii_xy[idx]
        return (r, r) if isinstance(r, (int, float)) else (r[0], r[1])

    all_verts = []
    rings = []
    ring_weights = []

    for idx, p in enumerate(points):
        pv = Vector(p)
        if idx == 0:
            tan = (Vector(points[1]) - pv).normalized()
        elif idx == n_pts - 1:
            tan = (pv - Vector(points[idx - 1])).normalized()
        else:
            tan = (Vector(points[idx + 1]) - Vector(points[idx - 1])).normalized()
        if tan.length < 1e-5:
            tan = Vector((0.0, 0.0, 1.0))

        # Keep consistent frame orientation (prefer +X right axis when moving along Y/Z)
        ref = Vector((0.0, 0.0, 1.0)) if abs(tan.z) < 0.88 else Vector((0.0, -1.0, 0.0))
        x_ax = ref.cross(tan).normalized()
        if x_ax.length < 1e-5:
            x_ax = Vector((1.0, 0.0, 0.0))
        y_ax = tan.cross(x_ax).normalized()

        rx, ry = _get_r(idx)
        w = uv2_weights[idx] if (uv2_weights is not None) else 0.0
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            d = x_ax * (math.cos(ang) * rx) + y_ax * (math.sin(ang) * ry)
            v = bm.verts.new(pv + d)
            ring.append(v)
            all_verts.append(v)
            if uv2_map is not None:
                uv2_map[v] = (float(uv2_phase), clamp(float(w), 0.0, 1.0))
        rings.append(ring)
        ring_weights.append(w)

    for idx in range(len(rings) - 1):
        r0, r1 = rings[idx], rings[idx + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))

    # Rounded organic domes instead of flat wooden cylinder caps!
    if cap_start:
        tan0 = (Vector(points[1]) - Vector(points[0])).normalized()
        rx0, ry0 = _get_r(0)
        tip0 = bm.verts.new(Vector(points[0]) - tan0 * (min(rx0, ry0) * dome_start))
        all_verts.append(tip0)
        if uv2_map is not None:
            uv2_map[tip0] = (float(uv2_phase), clamp(float(ring_weights[0]), 0.0, 1.0))
        r0 = rings[0]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r0[sn], r0[s], tip0))

    if cap_end:
        tan1 = (Vector(points[-1]) - Vector(points[-2])).normalized()
        rx1, ry1 = _get_r(-1)
        tip1 = bm.verts.new(Vector(points[-1]) + tan1 * (min(rx1, ry1) * dome_end))
        all_verts.append(tip1)
        if uv2_map is not None:
            uv2_map[tip1] = (float(uv2_phase), clamp(float(ring_weights[-1]), 0.0, 1.0))
        r1 = rings[-1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r1[s], r1[sn], tip1))

    return all_verts


def add_organic_leg(
    bm,
    uv2_map,
    x_hip,
    fwd_hip,
    z_hip,
    phase,
    r_thigh,
    r_knee,
    r_ankle,
    r_foot,
    knee_fwd_off=0.03,
    is_front=True,
    segs=7,
):
    """
    Build a sculpted anatomical quadruped leg from hip/shoulder (weight=0.0) down to hoof/paw (weight=1.0).
    No straight pegs! Features muscular upper thigh/shoulder, subtle knee/hock curve, slender ankle, rounded paw/hoof.
    """
    z_knee = z_hip * 0.48
    z_ankle = z_hip * 0.14
    fwd_k = fwd_hip + (knee_fwd_off if is_front else -knee_fwd_off * 1.15)
    fwd_a = fwd_hip + (0.01 if is_front else -0.025)
    pts = [
        pt(x_hip, fwd_hip, z_hip),
        pt(x_hip * 1.02, (fwd_hip + fwd_k) * 0.5, z_hip * 0.74),
        pt(x_hip * 1.00, fwd_k, z_knee),
        pt(x_hip * 0.98, fwd_a, z_ankle),
        pt(x_hip * 0.98, fwd_a + 0.012, 0.025),
    ]
    radii = [
        (r_thigh, r_thigh * 1.12),
        (r_thigh * 0.84, r_thigh * 0.92),
        (r_knee, r_knee * 1.04),
        (r_ankle, r_ankle * 1.04),
        (r_foot, r_foot * 1.16),
    ]
    weights = [0.0, 0.22, 0.52, 0.86, 1.0]
    return add_organic_sweep(
        bm,
        pts,
        radii,
        segs=segs,
        cap_start=True,
        cap_end=True,
        uv2_map=uv2_map,
        uv2_phase=phase,
        uv2_weights=weights,
        dome_start=0.35,
        dome_end=0.40,
    )


def add_limb(bm, p0, p1, r0, r1, segs=6, cap_bottom=True, cap_top=True):
    """Legacy simple limb helper used for flora roots/antlers."""
    return add_organic_sweep(
        bm,
        [p0, p1],
        [r0, r1],
        segs=segs,
        cap_start=cap_bottom,
        cap_end=cap_top,
        dome_start=0.25,
        dome_end=0.25,
    )


def add_polyline_tube(bm, points, radii, segs=6, cap_ends=True, uv2_map=None, uv2_phase=0.0, uv2_weights=None):
    return add_organic_sweep(
        bm,
        points,
        radii,
        segs=segs,
        cap_start=cap_ends,
        cap_end=cap_ends,
        uv2_map=uv2_map,
        uv2_phase=uv2_phase,
        uv2_weights=uv2_weights,
        dome_start=0.45,
        dome_end=0.45,
    )


def add_cone(bm, base_pos, tip_pos, radius, segs=6, uv2_map=None, uv2_phase=0.0, uv2_w0=0.0, uv2_w1=0.0):
    mid = (Vector(base_pos) + Vector(tip_pos)) * 0.5
    return add_organic_sweep(
        bm,
        [base_pos, mid, tip_pos],
        [radius, radius * 0.54, radius * 0.14],
        segs=segs,
        cap_start=True,
        cap_end=True,
        uv2_map=uv2_map,
        uv2_phase=uv2_phase,
        uv2_weights=[uv2_w0, (uv2_w0 + uv2_w1) * 0.5, uv2_w1],
        dome_start=0.25,
        dome_end=0.55,
    )


def add_eyes(bm, col_layer, uv2_map, x_off, fwd, up, r=0.030, col=(0.06, 0.05, 0.05), phase=0.5, weight=0.85):
    for sx in (-1.0, 1.0):
        ev = add_ellipsoid(bm, pt(sx * x_off, fwd, up), (r, r, r), subdivs=1)
        paint_verts(bm, ev, col_layer, col)
        tag_uv2(uv2_map, ev, phase, weight)


def finalize_and_export(bm, obj_name, mat, out_dir, filename, smooth=True, uv2_map=None):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv1_layer = bm.loops.layers.uv.new("UVMap")
    uv2_layer = bm.loops.layers.uv.new("UV2") if uv2_map is not None else None

    for f in bm.faces:
        f.smooth = smooth
        for loop in f.loops:
            v = loop.vert
            loop[uv1_layer].uv = (
                clamp(v.co.x * 0.4 + 0.5, 0.0, 1.0),
                clamp(v.co.y * 0.4 + 0.5, 0.0, 1.0),
            )
            if uv2_layer is not None:
                ph, wt = uv2_map.get(v, (0.0, 0.0))
                # glTF 2.0 flips V on export (v_gltf = 1.0 - v_blender), so store 1.0 - wt
                loop[uv2_layer].uv = (ph, 1.0 - wt)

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
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    uv_cnt = len(mesh.uv_layers)
    print(
        f"[OK] {filename:28s} | {tris:4d} tris | UVs={uv_cnt} | smooth={smooth} | "
        f"godot_fwd=[{-max(ys):.2f}..{-min(ys):.2f}] h=[{min(zs):.2f}..{max(zs):.2f}]"
    )


# ===========================================================================
# PART 1A — LARGE & MEDIUM WILDLIFE (11 Smooth Organic Animals, ALL facing +Z!)
# ===========================================================================

def build_animal_lion():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Muscular feline torso (broad chest, tucked waist, powerful haunches)
    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.40, 0.56), pt(0.0, -0.22, 0.58), pt(0.0, 0.04, 0.56), pt(0.0, 0.28, 0.60)],
        [(0.18, 0.19), (0.22, 0.22), (0.19, 0.20), (0.24, 0.24)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
        dome_start=0.65,
        dome_end=0.55,
    )
    paint_verts(bm, torso, col, lambda p: (0.87, 0.67, 0.28) if p.z > 0.50 else (0.94, 0.82, 0.48))

    # Rich layered russet mane framing neck & chest
    mane = add_ellipsoid(bm, pt(0.0, 0.34, 0.67), (0.28, 0.25, 0.28), subdivs=2)
    paint_verts(bm, mane, col, lambda p: (0.60, 0.28, 0.10) if p.z > 0.62 else (0.44, 0.18, 0.07))
    tag_uv2(uv2, mane, 0.5, 0.35)

    # Expressive feline head, soft cheeks, muzzle & dark nose
    head = add_ellipsoid(bm, pt(0.0, 0.53, 0.71), (0.165, 0.175, 0.155), subdivs=2)
    paint_verts(bm, head, col, (0.89, 0.70, 0.31))
    tag_uv2(uv2, head, 0.5, 0.72)

    muzzle = add_ellipsoid(bm, pt(0.0, 0.67, 0.65), (0.098, 0.098, 0.078), subdivs=1)
    paint_verts(bm, muzzle, col, (0.95, 0.84, 0.56))
    tag_uv2(uv2, muzzle, 0.5, 0.88)

    nose = add_ellipsoid(bm, pt(0.0, 0.75, 0.68), (0.044, 0.034, 0.030), subdivs=1)
    paint_verts(bm, nose, col, (0.18, 0.11, 0.08))
    tag_uv2(uv2, nose, 0.5, 0.92)
    add_eyes(bm, col, uv2, 0.092, 0.63, 0.75, r=0.026)

    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.125, 0.48, 0.84), (0.052, 0.042, 0.052), subdivs=1)
        paint_verts(bm, ear, col, (0.80, 0.58, 0.22))
        tag_uv2(uv2, ear, 0.5, 0.80)

    # 4 anatomical diagonal-phase legs: FL(-1), FR(+1), BL(+1), BR(-1)
    leg_defs = [
        (-0.145, 0.26, 0.52, -1.0, True),
        (0.145, 0.26, 0.52, +1.0, True),
        (-0.140, -0.28, 0.52, +1.0, False),
        (0.140, -0.28, 0.52, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.088, 0.064, 0.054, 0.068, knee_fwd_off=0.035, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, lambda p: (0.85, 0.65, 0.27) if p.z > 0.12 else (0.92, 0.78, 0.44))

    # Graceful S-curved tail with dark tuft (UV2.x = 0.5, weight 0 -> 1)
    tail = add_organic_sweep(
        bm,
        [pt(0.0, -0.40, 0.56), pt(0.0, -0.56, 0.48), pt(0.0, -0.70, 0.46), pt(0.0, -0.82, 0.54)],
        [0.042, 0.034, 0.028, 0.024],
        segs=6,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.35, 0.72, 1.0],
    )
    paint_verts(bm, tail, col, (0.83, 0.63, 0.25))
    tuft = add_ellipsoid(bm, pt(0.0, -0.85, 0.56), (0.064, 0.084, 0.062), subdivs=1)
    paint_verts(bm, tuft, col, (0.44, 0.18, 0.07))
    tag_uv2(uv2, tuft, 0.5, 1.0)

    mat = make_vcol_material("LionMat", roughness=0.62)
    finalize_and_export(bm, "AnimalLion", mat, WILDLIFE_DIR, "animal_lion.glb", smooth=True, uv2_map=uv2)


def build_animal_wolf():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Sleek agile canine torso
    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.38, 0.50), pt(0.0, -0.18, 0.52), pt(0.0, 0.06, 0.52), pt(0.0, 0.28, 0.56)],
        [(0.15, 0.16), (0.17, 0.18), (0.16, 0.18), (0.19, 0.20)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
    )
    paint_verts(bm, torso, col, lambda p: (0.43, 0.47, 0.53) if p.z > 0.49 else (0.78, 0.80, 0.83))

    # Curved fluffy neck & chest ruff
    neck = add_organic_sweep(
        bm,
        [pt(0.0, 0.26, 0.56), pt(0.0, 0.37, 0.64), pt(0.0, 0.46, 0.72)],
        [(0.16, 0.17), (0.13, 0.14), (0.11, 0.12)],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.35, 0.65],
    )
    paint_verts(bm, neck, col, lambda p: (0.74, 0.77, 0.80) if p.z < 0.63 else (0.48, 0.52, 0.58))

    head = add_ellipsoid(bm, pt(0.0, 0.50, 0.74), (0.135, 0.155, 0.130), subdivs=2)
    paint_verts(bm, head, col, (0.46, 0.50, 0.56))
    tag_uv2(uv2, head, 0.5, 0.75)

    snout = add_organic_sweep(
        bm,
        [pt(0.0, 0.56, 0.71), pt(0.0, 0.68, 0.69), pt(0.0, 0.78, 0.68)],
        [(0.082, 0.070), (0.062, 0.054), (0.038, 0.034)],
        segs=6,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.80, 0.88, 0.94],
    )
    paint_verts(bm, snout, col, (0.70, 0.73, 0.77))
    nose = add_ellipsoid(bm, pt(0.0, 0.79, 0.69), (0.030, 0.026, 0.024), subdivs=1)
    paint_verts(bm, nose, col, (0.10, 0.10, 0.12))
    tag_uv2(uv2, nose, 0.5, 0.95)
    add_eyes(bm, col, uv2, 0.080, 0.59, 0.77, r=0.024, col=(0.95, 0.75, 0.18))

    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.088, 0.46, 0.82), pt(sx * 0.118, 0.49, 0.97), 0.048, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.78, uv2_w1=0.86)
        paint_verts(bm, ear, col, (0.36, 0.40, 0.46))

    leg_defs = [
        (-0.115, 0.25, 0.48, -1.0, True),
        (0.115, 0.25, 0.48, +1.0, True),
        (-0.110, -0.26, 0.48, +1.0, False),
        (0.110, -0.26, 0.48, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.068, 0.048, 0.040, 0.052, knee_fwd_off=0.032, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, lambda p: (0.52, 0.56, 0.61) if p.z > 0.12 else (0.76, 0.78, 0.82))

    tail = add_organic_sweep(
        bm,
        [pt(0.0, -0.36, 0.50), pt(0.0, -0.54, 0.42), pt(0.0, -0.70, 0.34), pt(0.0, -0.82, 0.31)],
        [0.050, 0.074, 0.068, 0.028],
        segs=6,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.35, 0.72, 1.0],
    )
    paint_verts(bm, tail, col, lambda p: (0.38, 0.42, 0.48) if p.y < 0.66 else (0.78, 0.80, 0.83))

    mat = make_vcol_material("WolfMat", roughness=0.64)
    finalize_and_export(bm, "AnimalWolf", mat, WILDLIFE_DIR, "animal_wolf.glb", smooth=True, uv2_map=uv2)


def build_animal_bear():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Plump cozy sculpted bear body with muscular shoulder hump
    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.44, 0.52), pt(0.0, -0.18, 0.56), pt(0.0, 0.10, 0.60), pt(0.0, 0.34, 0.64)],
        [(0.24, 0.25), (0.31, 0.31), (0.32, 0.33), (0.26, 0.28)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
        dome_start=0.65,
        dome_end=0.55,
    )
    paint_verts(bm, torso, col, lambda p: (0.43, 0.26, 0.13) if p.z > 0.50 else (0.34, 0.20, 0.10))

    head = add_ellipsoid(bm, pt(0.0, 0.53, 0.69), (0.205, 0.205, 0.185), subdivs=2)
    paint_verts(bm, head, col, (0.45, 0.27, 0.14))
    tag_uv2(uv2, head, 0.5, 0.68)

    snout = add_ellipsoid(bm, pt(0.0, 0.71, 0.64), (0.108, 0.118, 0.092), subdivs=1)
    paint_verts(bm, snout, col, (0.68, 0.50, 0.31))
    tag_uv2(uv2, snout, 0.5, 0.85)

    nose = add_ellipsoid(bm, pt(0.0, 0.81, 0.67), (0.044, 0.034, 0.032), subdivs=1)
    paint_verts(bm, nose, col, (0.12, 0.08, 0.06))
    tag_uv2(uv2, nose, 0.5, 0.90)
    add_eyes(bm, col, uv2, 0.112, 0.66, 0.74, r=0.027)

    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.155, 0.48, 0.85), (0.062, 0.044, 0.062), subdivs=1)
        paint_verts(bm, ear, col, (0.36, 0.21, 0.10))
        tag_uv2(uv2, ear, 0.5, 0.78)

    leg_defs = [
        (-0.185, 0.26, 0.46, -1.0, True),
        (0.185, 0.26, 0.46, +1.0, True),
        (-0.180, -0.30, 0.46, +1.0, False),
        (0.180, -0.30, 0.46, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.115, 0.095, 0.086, 0.102, knee_fwd_off=0.022, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, (0.36, 0.21, 0.10))

    tail = add_ellipsoid(bm, pt(0.0, -0.52, 0.54), (0.064, 0.068, 0.064), subdivs=1)
    paint_verts(bm, tail, col, (0.36, 0.21, 0.10))
    tag_uv2(uv2, tail, 0.5, 0.65)

    mat = make_vcol_material("BearMat", roughness=0.68)
    finalize_and_export(bm, "AnimalBear", mat, WILDLIFE_DIR, "animal_bear.glb", smooth=True, uv2_map=uv2)


def build_animal_deer():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Graceful warm-fawn torso
    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.38, 0.60), pt(0.0, -0.16, 0.61), pt(0.0, 0.08, 0.59), pt(0.0, 0.28, 0.62)],
        [(0.15, 0.16), (0.18, 0.19), (0.16, 0.18), (0.17, 0.19)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
    )
    paint_verts(bm, torso, col, lambda p: (0.73, 0.48, 0.25) if p.z > 0.56 else (0.93, 0.87, 0.75))

    # Graceful curved slender neck
    neck = add_organic_sweep(
        bm,
        [pt(0.0, 0.26, 0.64), pt(0.0, 0.36, 0.78), pt(0.0, 0.44, 0.96)],
        [(0.105, 0.115), (0.082, 0.090), (0.068, 0.072)],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.40, 0.78],
    )
    paint_verts(bm, neck, col, (0.75, 0.50, 0.27))

    head = add_ellipsoid(bm, pt(0.0, 0.50, 1.00), (0.100, 0.148, 0.096), subdivs=2)
    paint_verts(bm, head, col, (0.75, 0.50, 0.27))
    tag_uv2(uv2, head, 0.5, 0.85)

    nose = add_ellipsoid(bm, pt(0.0, 0.64, 0.97), (0.036, 0.032, 0.028), subdivs=1)
    paint_verts(bm, nose, col, (0.14, 0.10, 0.08))
    tag_uv2(uv2, nose, 0.5, 0.92)
    add_eyes(bm, col, uv2, 0.072, 0.56, 1.03, r=0.022, weight=0.88)

    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.075, 0.44, 1.05), pt(sx * 0.20, 0.42, 1.15), 0.040, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.84, uv2_w1=0.92)
        paint_verts(bm, ear, col, (0.79, 0.57, 0.35))
        a1 = add_organic_sweep(bm, [pt(sx * 0.05, 0.48, 1.08), pt(sx * 0.11, 0.47, 1.20), pt(sx * 0.16, 0.46, 1.32)], [0.020, 0.016, 0.011], segs=4, uv2_map=uv2, uv2_phase=0.5, uv2_weights=[0.85, 0.92, 1.0])
        a2 = add_organic_sweep(bm, [pt(sx * 0.11, 0.47, 1.20), pt(sx * 0.19, 0.56, 1.30)], [0.014, 0.008], segs=4, uv2_map=uv2, uv2_phase=0.5, uv2_weights=[0.92, 1.0])
        a3 = add_organic_sweep(bm, [pt(sx * 0.13, 0.46, 1.24), pt(sx * 0.09, 0.52, 1.36)], [0.013, 0.008], segs=4, uv2_map=uv2, uv2_phase=0.5, uv2_weights=[0.94, 1.0])
        paint_verts(bm, a1 + a2 + a3, col, (0.88, 0.82, 0.70))

    leg_defs = [
        (-0.105, 0.24, 0.56, -1.0, True),
        (0.105, 0.24, 0.56, +1.0, True),
        (-0.100, -0.26, 0.56, +1.0, False),
        (0.100, -0.26, 0.56, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.056, 0.038, 0.030, 0.038, knee_fwd_off=0.032, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, lambda p: (0.68, 0.44, 0.23) if p.z > 0.09 else (0.20, 0.15, 0.12))

    tail = add_ellipsoid(bm, pt(0.0, -0.42, 0.62), (0.052, 0.072, 0.052), subdivs=1)
    paint_verts(bm, tail, col, (0.96, 0.93, 0.87))
    tag_uv2(uv2, tail, 0.5, 0.80)

    mat = make_vcol_material("DeerMat", roughness=0.60)
    finalize_and_export(bm, "AnimalDeer", mat, WILDLIFE_DIR, "animal_deer.glb", smooth=True, uv2_map=uv2)


def build_animal_horse():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Spirited sculpted chestnut-bay equine torso (broad chest, arched back, rounded croup)
    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.46, 0.66), pt(0.0, -0.20, 0.68), pt(0.0, 0.08, 0.65), pt(0.0, 0.34, 0.69)],
        [(0.20, 0.21), (0.23, 0.24), (0.21, 0.23), (0.23, 0.25)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
        dome_start=0.65,
        dome_end=0.55,
    )
    paint_verts(bm, torso, col, lambda p: (0.59, 0.29, 0.12) if p.z > 0.60 else (0.50, 0.23, 0.10))

    # Elegantly arched equine neck
    neck = add_organic_sweep(
        bm,
        [pt(0.0, 0.32, 0.72), pt(0.0, 0.43, 0.90), pt(0.0, 0.52, 1.08)],
        [(0.145, 0.165), (0.115, 0.135), (0.092, 0.105)],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.42, 0.78],
    )
    paint_verts(bm, neck, col, (0.57, 0.27, 0.12))

    # Flowing dark mane along crest of neck
    mane = add_organic_sweep(
        bm,
        [pt(0.0, 0.24, 0.84), pt(0.0, 0.35, 0.98), pt(0.0, 0.45, 1.13), pt(0.0, 0.52, 1.18)],
        [0.052, 0.060, 0.052, 0.036],
        segs=5,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.25, 0.50, 0.75, 0.85],
    )
    paint_verts(bm, mane, col, (0.14, 0.09, 0.07))

    # Sculpted equine head & tapered muzzle + white forehead blaze
    head = add_ellipsoid(bm, pt(0.0, 0.56, 1.10), (0.112, 0.148, 0.110), subdivs=2)
    paint_verts(bm, head, col, (0.59, 0.30, 0.13))
    tag_uv2(uv2, head, 0.5, 0.82)

    muzzle = add_organic_sweep(
        bm,
        [pt(0.0, 0.62, 1.07), pt(0.0, 0.74, 1.01), pt(0.0, 0.83, 0.95)],
        [(0.088, 0.084), (0.070, 0.068), (0.058, 0.056)],
        segs=6,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.84, 0.90, 0.96],
    )
    paint_verts(bm, muzzle, col, (0.52, 0.26, 0.12))

    blaze = add_ellipsoid(bm, pt(0.0, 0.71, 1.06), (0.030, 0.072, 0.024), subdivs=1)
    paint_verts(bm, blaze, col, (0.95, 0.93, 0.88))
    tag_uv2(uv2, blaze, 0.5, 0.88)
    add_eyes(bm, col, uv2, 0.084, 0.62, 1.13, r=0.024, weight=0.86)

    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.064, 0.52, 1.18), pt(sx * 0.084, 0.55, 1.30), 0.034, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.84, uv2_w1=0.92)
        paint_verts(bm, ear, col, (0.52, 0.25, 0.11))

    # 4 sculpted equine legs with dark hooves & diagonal trot phase!
    leg_defs = [
        (-0.132, 0.30, 0.62, -1.0, True),
        (0.132, 0.30, 0.62, +1.0, True),
        (-0.128, -0.32, 0.62, +1.0, False),
        (0.128, -0.32, 0.62, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.078, 0.052, 0.042, 0.054, knee_fwd_off=0.036, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, lambda p: (0.52, 0.25, 0.11) if p.z > 0.12 else (0.16, 0.13, 0.11))

    # Flowing dark horse tail
    tail = add_organic_sweep(
        bm,
        [pt(0.0, -0.46, 0.68), pt(0.0, -0.58, 0.56), pt(0.0, -0.64, 0.40), pt(0.0, -0.66, 0.22)],
        [0.054, 0.072, 0.066, 0.032],
        segs=6,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.35, 0.72, 1.0],
    )
    paint_verts(bm, tail, col, (0.14, 0.09, 0.07))

    mat = make_vcol_material("HorseMat", roughness=0.56)
    finalize_and_export(bm, "AnimalHorse", mat, WILDLIFE_DIR, "animal_horse.glb", smooth=True, uv2_map=uv2)


def build_animal_elephant():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Plump gently sloped elephant torso
    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.48, 0.60), pt(0.0, -0.18, 0.68), pt(0.0, 0.12, 0.72), pt(0.0, 0.36, 0.72)],
        [(0.28, 0.28), (0.36, 0.36), (0.37, 0.38), (0.30, 0.32)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
        dome_start=0.65,
        dome_end=0.55,
    )
    paint_verts(bm, torso, col, lambda p: (0.56, 0.57, 0.59) if p.z > 0.60 else (0.46, 0.47, 0.49))

    head = add_ellipsoid(bm, pt(0.0, 0.47, 0.79), (0.265, 0.255, 0.265), subdivs=2)
    paint_verts(bm, head, col, (0.58, 0.59, 0.61))
    tag_uv2(uv2, head, 0.5, 0.45)
    add_eyes(bm, col, uv2, 0.175, 0.64, 0.84, r=0.030, weight=0.50)

    # Charming big floppy ears
    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.33, 0.38, 0.79), (0.068, 0.22, 0.255), rot_xyz=(0.0, 0.0, sx * 0.35), subdivs=2)
        paint_verts(bm, ear, col, (0.52, 0.53, 0.56))
        tag_uv2(uv2, ear, 0.5, 0.60)

    # Expressive curved swaying trunk (+fwd)
    trunk = add_organic_sweep(
        bm,
        [pt(0.0, 0.66, 0.73), pt(0.0, 0.82, 0.58), pt(0.0, 0.88, 0.36), pt(0.0, 0.96, 0.24)],
        [0.105, 0.082, 0.062, 0.046],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.45, 0.68, 0.88, 1.0],
    )
    paint_verts(bm, trunk, col, (0.54, 0.55, 0.57))

    # Bright curved ivory tusks
    for sx in (-1.0, 1.0):
        tusk = add_organic_sweep(
            bm,
            [pt(sx * 0.12, 0.62, 0.64), pt(sx * 0.16, 0.80, 0.58), pt(sx * 0.18, 0.94, 0.64)],
            [0.036, 0.026, 0.012],
            segs=5,
            uv2_map=uv2,
            uv2_phase=0.5,
            uv2_weights=[0.48, 0.55, 0.62],
        )
        paint_verts(bm, tusk, col, (0.96, 0.93, 0.84))

    leg_defs = [
        (-0.21, 0.26, 0.52, -1.0, True),
        (0.21, 0.26, 0.52, +1.0, True),
        (-0.20, -0.32, 0.52, +1.0, False),
        (0.20, -0.32, 0.52, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.125, 0.112, 0.105, 0.118, knee_fwd_off=0.018, is_front=is_f, segs=7)
        paint_verts(bm, leg, col, (0.49, 0.50, 0.52))

    tail = add_organic_sweep(
        bm,
        [pt(0.0, -0.52, 0.60), pt(0.0, -0.60, 0.48), pt(0.0, -0.66, 0.34)],
        [0.034, 0.026, 0.020],
        segs=5,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.50, 1.0],
    )
    paint_verts(bm, tail, col, (0.44, 0.45, 0.47))

    mat = make_vcol_material("ElephantMat", roughness=0.68)
    finalize_and_export(bm, "AnimalElephant", mat, WILDLIFE_DIR, "animal_elephant.glb", smooth=True, uv2_map=uv2)


def build_animal_camel():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.40, 0.68), pt(0.0, -0.14, 0.70), pt(0.0, 0.12, 0.68), pt(0.0, 0.34, 0.68)],
        [(0.18, 0.19), (0.23, 0.24), (0.22, 0.23), (0.19, 0.20)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
    )
    paint_verts(bm, torso, col, (0.82, 0.66, 0.40))

    hump = add_ellipsoid(bm, pt(0.0, -0.04, 0.96), (0.185, 0.24, 0.22), subdivs=2)
    paint_verts(bm, hump, col, (0.76, 0.58, 0.33))
    tag_uv2(uv2, hump, 0.0, 0.0)

    # Iconic U-curved camel neck
    neck = add_organic_sweep(
        bm,
        [pt(0.0, 0.32, 0.66), pt(0.0, 0.52, 0.62), pt(0.0, 0.63, 0.88), pt(0.0, 0.66, 1.12)],
        [0.118, 0.098, 0.086, 0.078],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.28, 0.62, 0.85],
    )
    paint_verts(bm, neck, col, (0.80, 0.64, 0.38))

    head = add_ellipsoid(bm, pt(0.0, 0.72, 1.14), (0.094, 0.168, 0.092), subdivs=2)
    paint_verts(bm, head, col, (0.84, 0.68, 0.42))
    tag_uv2(uv2, head, 0.5, 0.90)
    add_eyes(bm, col, uv2, 0.070, 0.76, 1.17, r=0.022, weight=0.92)
    for sx in (-1.0, 1.0):
        ear = add_ellipsoid(bm, pt(sx * 0.082, 0.63, 1.21), (0.030, 0.024, 0.036), subdivs=1)
        paint_verts(bm, ear, col, (0.74, 0.56, 0.32))
        tag_uv2(uv2, ear, 0.5, 0.88)

    leg_defs = [
        (-0.125, 0.26, 0.62, -1.0, True),
        (0.125, 0.26, 0.62, +1.0, True),
        (-0.120, -0.28, 0.62, +1.0, False),
        (0.120, -0.28, 0.62, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.068, 0.048, 0.040, 0.056, knee_fwd_off=0.038, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, (0.76, 0.60, 0.36))

    tail = add_organic_sweep(
        bm,
        [pt(0.0, -0.42, 0.68), pt(0.0, -0.50, 0.55), pt(0.0, -0.54, 0.40)],
        [0.032, 0.026, 0.022],
        segs=5,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.50, 1.0],
    )
    paint_verts(bm, tail, col, (0.68, 0.50, 0.28))

    mat = make_vcol_material("CamelMat", roughness=0.66)
    finalize_and_export(bm, "AnimalCamel", mat, WILDLIFE_DIR, "animal_camel.glb", smooth=True, uv2_map=uv2)


def build_animal_penguin():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Plump smooth upright teardrop body
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.40), (0.20, 0.19, 0.32), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.95, 0.96, 0.98) if p.y < -0.02 else (0.12, 0.15, 0.20))
    tag_uv2(uv2, body, 0.0, 0.0)

    head = add_ellipsoid(bm, pt(0.0, 0.02, 0.74), (0.15, 0.15, 0.15), subdivs=2)
    paint_verts(bm, head, col, lambda p: (0.96, 0.88, 0.55) if (p.y < -0.03 and p.z < 0.71) else (0.11, 0.14, 0.19))
    tag_uv2(uv2, head, 0.5, 0.55)

    beak = add_cone(bm, pt(0.0, 0.14, 0.72), pt(0.0, 0.29, 0.69), 0.048, segs=6, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.60, uv2_w1=0.75)
    paint_verts(bm, beak, col, (0.96, 0.50, 0.10))
    add_eyes(bm, col, uv2, 0.075, 0.13, 0.77, r=0.022, col=(0.04, 0.04, 0.06), weight=0.65)

    # Smooth flapping flippers (UV2.x = -1.0 left, +1.0 right, weight 0 at shoulder -> 1 at tip)
    for sx in (-1.0, 1.0):
        flip = add_ellipsoid(bm, pt(sx * 0.22, -0.01, 0.42), (0.045, 0.095, 0.21), rot_xyz=(0.0, sx * 0.24, 0.0), subdivs=2)
        paint_verts(bm, flip, col, (0.12, 0.15, 0.20))
        tag_uv2_fn(uv2, flip, lambda p, s=sx: (s, clamp((0.58 - p.z) / 0.38, 0.0, 1.0)))

    # Cute orange webbed feet (alternating waddle step)
    for sx in (-1.0, 1.0):
        foot = add_ellipsoid(bm, pt(sx * 0.085, 0.06, 0.04), (0.065, 0.10, 0.036), subdivs=1)
        paint_verts(bm, foot, col, (0.95, 0.48, 0.10))
        tag_uv2(uv2, foot, sx, 0.85)

    mat = make_vcol_material("PenguinMat", roughness=0.50)
    finalize_and_export(bm, "AnimalPenguin", mat, WILDLIFE_DIR, "animal_penguin.glb", smooth=True, uv2_map=uv2)


def build_animal_fox():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    torso = add_organic_sweep(
        bm,
        [pt(0.0, -0.32, 0.42), pt(0.0, -0.10, 0.43), pt(0.0, 0.12, 0.43), pt(0.0, 0.28, 0.46)],
        [(0.13, 0.14), (0.16, 0.16), (0.15, 0.15), (0.14, 0.15)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
    )
    paint_verts(bm, torso, col, lambda p: (0.87, 0.34, 0.10) if p.z > 0.39 else (0.96, 0.92, 0.85))

    head = add_ellipsoid(bm, pt(0.0, 0.41, 0.58), (0.128, 0.138, 0.118), subdivs=2)
    paint_verts(bm, head, col, (0.88, 0.34, 0.10))
    tag_uv2(uv2, head, 0.5, 0.72)

    snout = add_cone(bm, pt(0.0, 0.48, 0.55), pt(0.0, 0.68, 0.52), 0.066, segs=6, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.78, uv2_w1=0.92)
    paint_verts(bm, snout, col, lambda p: (0.95, 0.90, 0.82) if p.z < 0.54 else (0.88, 0.34, 0.10))
    nose = add_ellipsoid(bm, pt(0.0, 0.68, 0.52), (0.025, 0.023, 0.021), subdivs=1)
    paint_verts(bm, nose, col, (0.08, 0.07, 0.07))
    tag_uv2(uv2, nose, 0.5, 0.94)
    add_eyes(bm, col, uv2, 0.074, 0.49, 0.61, r=0.021, weight=0.80)

    for sx in (-1.0, 1.0):
        ear = add_cone(bm, pt(sx * 0.082, 0.36, 0.66), pt(sx * 0.12, 0.39, 0.82), 0.048, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.78, uv2_w1=0.88)
        paint_verts(bm, ear, col, lambda p: (0.16, 0.12, 0.10) if p.z > 0.76 else (0.86, 0.33, 0.10))

    leg_defs = [
        (-0.092, 0.20, 0.38, -1.0, True),
        (0.092, 0.20, 0.38, +1.0, True),
        (-0.088, -0.22, 0.38, +1.0, False),
        (0.088, -0.22, 0.38, -1.0, False),
    ]
    for lx, lfwd, lz, ph, is_f in leg_defs:
        leg = add_organic_leg(bm, uv2, lx, lfwd, lz, ph, 0.052, 0.038, 0.032, 0.040, knee_fwd_off=0.026, is_front=is_f, segs=6)
        paint_verts(bm, leg, col, lambda p: (0.18, 0.13, 0.11) if p.z < 0.18 else (0.85, 0.33, 0.10))

    tail = add_organic_sweep(
        bm,
        [pt(0.0, -0.30, 0.42), pt(0.0, -0.52, 0.40), pt(0.0, -0.74, 0.36), pt(0.0, -0.88, 0.38)],
        [0.062, 0.112, 0.102, 0.042],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.35, 0.72, 1.0],
    )
    paint_verts(bm, tail, col, lambda p: (0.97, 0.95, 0.90) if p.y > 0.68 else (0.88, 0.34, 0.10))

    mat = make_vcol_material("FoxMat", roughness=0.58)
    finalize_and_export(bm, "AnimalFox", mat, WILDLIFE_DIR, "animal_fox.glb", smooth=True, uv2_map=uv2)


def build_animal_flamingo():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Graceful slender wading legs with subtle ankle knee
    for sx, fy in ((-0.055, 0.02), (0.055, -0.02)):
        leg = add_organic_sweep(
            bm,
            [pt(sx, fy, 0.56), pt(sx, fy - 0.02, 0.28), pt(sx, fy + 0.01, 0.02)],
            [0.022, 0.018, 0.022],
            segs=5,
            uv2_map=uv2,
            uv2_phase=0.0,
            uv2_weights=[0.0, 0.0, 0.0],
        )
        paint_verts(bm, leg, col, (0.94, 0.52, 0.56))

    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.64), (0.15, 0.28, 0.15), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.98, 0.46, 0.56) if p.z > 0.64 else (0.96, 0.64, 0.70))
    tag_uv2(uv2, body, 0.0, 0.0)

    # S-curved slender neck
    neck = add_organic_sweep(
        bm,
        [pt(0.0, 0.22, 0.66), pt(0.0, 0.34, 0.78), pt(0.0, 0.26, 0.96), pt(0.0, 0.30, 1.12)],
        [0.050, 0.036, 0.034, 0.038],
        segs=6,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.35, 0.70, 0.92],
    )
    paint_verts(bm, neck, col, (0.98, 0.54, 0.62))

    head = add_ellipsoid(bm, pt(0.0, 0.33, 1.14), (0.058, 0.072, 0.058), subdivs=2)
    paint_verts(bm, head, col, (0.98, 0.56, 0.64))
    tag_uv2(uv2, head, 0.5, 0.95)

    beak = add_organic_sweep(
        bm,
        [pt(0.0, 0.38, 1.13), pt(0.0, 0.46, 1.11), pt(0.0, 0.48, 1.04)],
        [0.032, 0.026, 0.012],
        segs=5,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.95, 0.98, 1.0],
    )
    paint_verts(bm, beak, col, lambda p: (0.10, 0.10, 0.12) if p.z < 1.08 else (0.96, 0.88, 0.82))
    add_eyes(bm, col, uv2, 0.042, 0.36, 1.16, r=0.015, weight=0.95)

    # Smooth flapping wings (UV2.x = -1/+1, weight 0 at body -> 1 at outer wing edge)
    for sx in (-1.0, 1.0):
        wing = add_ellipsoid(bm, pt(sx * 0.16, -0.02, 0.66), (0.10, 0.24, 0.065), rot_xyz=(0.0, sx * -0.18, 0.0), subdivs=2)
        paint_verts(bm, wing, col, (0.94, 0.34, 0.46))
        tag_uv2_fn(uv2, wing, lambda p, s=sx: (s, clamp((abs(p.x) - 0.09) / 0.18, 0.0, 1.0)))

    mat = make_vcol_material("FlamingoMat", roughness=0.52)
    finalize_and_export(bm, "AnimalFlamingo", mat, WILDLIFE_DIR, "animal_flamingo.glb", smooth=True, uv2_map=uv2)


def build_animal_whale():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Streamlined majestic deep-blue whale body (weight 0 at head -> 1 at tail flukes for vertical swimming wave!)
    body = add_organic_sweep(
        bm,
        [
            pt(0.0, 0.92, 0.28),
            pt(0.0, 0.68, 0.32),
            pt(0.0, 0.25, 0.34),
            pt(0.0, -0.25, 0.30),
            pt(0.0, -0.68, 0.24),
            pt(0.0, -0.98, 0.22),
        ],
        [(0.14, 0.13), (0.30, 0.28), (0.36, 0.34), (0.28, 0.26), (0.16, 0.15), (0.08, 0.07)],
        segs=10,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.05, 0.12, 0.42, 0.78, 1.0],
        dome_start=0.80,
        dome_end=0.50,
    )
    paint_verts(bm, body, col, lambda p: (0.14, 0.28, 0.48) if p.z > 0.26 else (0.76, 0.84, 0.90))

    # Sweeping pectoral flippers (UV2.x = -1/+1, weight 0 -> 1 toward tip)
    for sx in (-1.0, 1.0):
        fin = add_ellipsoid(bm, pt(sx * 0.44, 0.26, 0.18), (0.28, 0.13, 0.042), rot_xyz=(0.0, sx * 0.18, sx * -0.40), subdivs=2)
        paint_verts(bm, fin, col, (0.16, 0.32, 0.52))
        tag_uv2_fn(uv2, fin, lambda p, s=sx: (s, clamp((abs(p.x) - 0.22) / 0.48, 0.0, 1.0)))

    # Horizontal sweeping tail flukes (weight = 1.0 for smooth vertical tail-fluke stroke!)
    for sx in (-1.0, 1.0):
        fluke = add_ellipsoid(bm, pt(sx * 0.26, -1.04, 0.23), (0.24, 0.14, 0.032), rot_xyz=(0.0, 0.0, sx * 0.32), subdivs=2)
        paint_verts(bm, fluke, col, (0.12, 0.25, 0.44))
        tag_uv2(uv2, fluke, 0.0, 1.0)

    dorsal = add_cone(bm, pt(0.0, -0.35, 0.54), pt(0.0, -0.46, 0.70), 0.072, segs=5, uv2_map=uv2, uv2_phase=0.0, uv2_w0=0.45, uv2_w1=0.55)
    paint_verts(bm, dorsal, col, (0.12, 0.24, 0.42))
    add_eyes(bm, col, uv2, 0.24, 0.62, 0.30, r=0.028, col=(0.04, 0.06, 0.10), phase=0.0, weight=0.05)

    mat = make_vcol_material("WhaleMat", roughness=0.34)
    finalize_and_export(bm, "AnimalWhale", mat, WILDLIFE_DIR, "animal_whale.glb", smooth=True, uv2_map=uv2)


# ===========================================================================
# PART 1B — 1/4-SCALE DIORAMA CRITTERS (5 Cooler, Cuter Organic Critters!)
# ===========================================================================

def build_critter_spider():
    """Charming round glossy jumping-spider (Salticidae) silhouette with 2 big cute bright eyes, warm amber-striped abdomen & 8 lively arched legs!"""
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Plump charming round abdomen with warm amber-gold & glossy espresso stripes
    abdomen = add_ellipsoid(bm, pt(0.0, -0.20, 0.28), (0.25, 0.28, 0.23), subdivs=2)
    paint_verts(
        bm,
        abdomen,
        col,
        lambda p: (0.96, 0.70, 0.18) if (math.sin(p.y * 24.0) > 0.05 and p.z > 0.24) else (0.18, 0.13, 0.16),
    )
    tag_uv2(uv2, abdomen, 0.5, 0.30)

    # Cute round glossy jumping-spider head/cephalothorax
    ceph = add_ellipsoid(bm, pt(0.0, 0.16, 0.24), (0.185, 0.175, 0.165), subdivs=2)
    paint_verts(bm, ceph, col, lambda p: (0.24, 0.17, 0.20) if p.z > 0.24 else (0.34, 0.22, 0.16))
    tag_uv2(uv2, ceph, 0.0, 0.0)

    # 2 adorable big bright glossy front eyes (with tiny white sparkle highlights!) + 2 cute side eyes
    for sx in (-1.0, 1.0):
        big_eye = add_ellipsoid(bm, pt(sx * 0.068, 0.31, 0.275), (0.048, 0.040, 0.048), subdivs=2)
        paint_verts(bm, big_eye, col, (0.05, 0.06, 0.09))
        tag_uv2(uv2, big_eye, 0.0, 0.0)
        glint = add_ellipsoid(bm, pt(sx * 0.056, 0.346, 0.295), (0.017, 0.014, 0.017), subdivs=1)
        paint_verts(bm, glint, col, (1.00, 0.98, 0.94))
        tag_uv2(uv2, glint, 0.0, 0.0)
        side_eye = add_ellipsoid(bm, pt(sx * 0.132, 0.27, 0.270), (0.026, 0.024, 0.026), subdivs=1)
        paint_verts(bm, side_eye, col, (0.98, 0.78, 0.20))
        tag_uv2(uv2, side_eye, 0.0, 0.0)

        # Cute fuzzy front pedipalps (bob playfully when idle!)
        palp = add_organic_sweep(
            bm,
            [pt(sx * 0.075, 0.29, 0.19), pt(sx * 0.090, 0.37, 0.16), pt(sx * 0.065, 0.39, 0.12)],
            [0.032, 0.030, 0.024],
            segs=5,
            uv2_map=uv2,
            uv2_phase=0.5,
            uv2_weights=[0.15, 0.60, 1.0],
        )
        paint_verts(bm, palp, col, (0.86, 0.56, 0.20))

    # 8 lively arched amber-banded legs
    leg_angles = (0.64, 0.22, -0.22, -0.64)
    for sx in (-1.0, 1.0):
        for idx, la in enumerate(leg_angles):
            ca, sa = math.cos(la), math.sin(la)
            p0 = pt(sx * 0.14, 0.12 + sa * 0.12, 0.23)
            p1 = pt(sx * (0.38 * ca + 0.12), 0.10 + sa * 0.44, 0.44)
            p2 = pt(sx * (0.56 * ca + 0.13), 0.08 + sa * 0.62, 0.02)
            ph = sx * (1.0 if idx % 2 == 0 else -1.0)
            leg = add_organic_sweep(bm, [p0, p1, p2], [0.034, 0.026, 0.017], segs=5, uv2_map=uv2, uv2_phase=ph, uv2_weights=[0.0, 0.55, 1.0])
            paint_verts(bm, leg, col, lambda p: (0.88, 0.58, 0.18) if (p.z > 0.24 and p.z < 0.36) else (0.20, 0.14, 0.17))

    mat = make_vcol_material("SpiderMat", roughness=0.32)
    finalize_and_export(bm, "CritterSpider", mat, WILDLIFE_DIR, "critter_spider.glb", smooth=True, uv2_map=uv2)


def build_critter_dragonfly():
    """Vibrant iridescent cyan-emerald dragonfly with 4 delicate golden-teal translucent-tinted gossamer wings & cute big compound eyes!"""
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Sculpted iridescent cyan-emerald thorax with golden dorsal highlight
    thorax = add_ellipsoid(bm, pt(0.0, 0.14, 0.23), (0.125, 0.175, 0.125), subdivs=2)
    paint_verts(bm, thorax, col, lambda p: (0.14, 0.90, 0.80) if p.z > 0.24 else (0.06, 0.58, 0.66))
    tag_uv2(uv2, thorax, 0.0, 0.0)

    # Cute head with oversized glossy golden-emerald compound eyes + tiny sparkle highlights
    head = add_ellipsoid(bm, pt(0.0, 0.35, 0.24), (0.095, 0.088, 0.092), subdivs=2)
    paint_verts(bm, head, col, (0.12, 0.84, 0.78))
    tag_uv2(uv2, head, 0.5, 0.20)
    for sx in (-1.0, 1.0):
        ceye = add_ellipsoid(bm, pt(sx * 0.082, 0.37, 0.265), (0.064, 0.060, 0.064), subdivs=2)
        paint_verts(bm, ceye, col, lambda p: (0.98, 0.82, 0.24) if p.z > 0.28 else (0.14, 0.88, 0.76))
        tag_uv2(uv2, ceye, 0.5, 0.22)
        glint = add_ellipsoid(bm, pt(sx * 0.098, 0.415, 0.295), (0.018, 0.016, 0.018), subdivs=1)
        paint_verts(bm, glint, col, (1.00, 0.99, 0.95))
        tag_uv2(uv2, glint, 0.5, 0.22)

    # Iridescent turquoise-sapphire banded tail with cute flared tail tip
    tail = add_organic_sweep(
        bm,
        [pt(0.0, 0.0, 0.23), pt(0.0, -0.28, 0.22), pt(0.0, -0.60, 0.21), pt(0.0, -0.90, 0.20)],
        [0.074, 0.056, 0.044, 0.032],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.30, 0.65, 1.0],
    )
    paint_verts(
        bm,
        tail,
        col,
        lambda p: (0.16, 0.92, 0.82) if math.sin(p.y * 28.0) > -0.1 else (0.14, 0.46, 0.78),
    )

    # 4 delicate elongated golden-teal gossamer wings with shimmering golden tips!
    for sx in (-1.0, 1.0):
        w_front = add_ellipsoid(bm, pt(sx * 0.48, 0.19, 0.28), (0.44, 0.095, 0.014), rot_xyz=(0.0, sx * -0.08, sx * 0.14), subdivs=2)
        paint_verts(
            bm,
            w_front,
            col,
            lambda p: (1.00, 0.92, 0.58) if abs(p.x) > 0.68 else (0.74, 0.98, 0.96),
        )
        tag_uv2_fn(uv2, w_front, lambda p, s=sx: (s, clamp((abs(p.x) - 0.08) / 0.78, 0.0, 1.0)))
        w_back = add_ellipsoid(bm, pt(sx * 0.40, 0.01, 0.27), (0.37, 0.086, 0.014), rot_xyz=(0.0, sx * -0.06, sx * -0.15), subdivs=2)
        paint_verts(
            bm,
            w_back,
            col,
            lambda p: (1.00, 0.90, 0.56) if abs(p.x) > 0.58 else (0.72, 0.96, 0.98),
        )
        tag_uv2_fn(uv2, w_back, lambda p, s=sx: (s, clamp((abs(p.x) - 0.08) / 0.70, 0.0, 1.0)))

    mat = make_vcol_material("DragonflyMat", roughness=0.22, metallic=0.26, emission_strength=0.18)
    finalize_and_export(bm, "CritterDragonfly", mat, WILDLIFE_DIR, "critter_dragonfly.glb", smooth=True, uv2_map=uv2)


def build_critter_snake():
    """Graceful emerald-gold banded serpent with cute raised head, bright golden eyes & tiny forked crimson tongue!"""
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    spine = [
        pt(0.00, 0.48, 0.24),
        pt(0.02, 0.34, 0.17),
        pt(0.13, 0.18, 0.10),
        pt(0.04, 0.00, 0.09),
        pt(-0.14, -0.16, 0.08),
        pt(-0.08, -0.34, 0.07),
        pt(0.08, -0.48, 0.05),
        pt(0.16, -0.64, 0.03),
    ]
    radii = [0.068, 0.076, 0.086, 0.088, 0.078, 0.064, 0.044, 0.018]
    weights = [0.22, 0.40, 0.60, 0.78, 0.88, 0.95, 1.0, 1.0]
    body = add_organic_sweep(bm, spine, radii, segs=8, uv2_map=uv2, uv2_phase=0.0, uv2_weights=weights)
    paint_verts(
        bm,
        body,
        col,
        lambda p: (0.98, 0.84, 0.24) if (math.sin((p.y + p.x) * 20.0) > 0.38 and p.z > 0.07) else (0.12, 0.68, 0.28),
    )

    # Cute friendly rounded head with raised cheeks
    head = add_ellipsoid(bm, pt(0.0, 0.57, 0.26), (0.102, 0.130, 0.070), subdivs=2)
    paint_verts(bm, head, col, (0.14, 0.70, 0.28))
    tag_uv2(uv2, head, 0.5, 0.26)
    for sx in (-1.0, 1.0):
        ey = add_ellipsoid(bm, pt(sx * 0.066, 0.61, 0.295), (0.030, 0.028, 0.030), subdivs=1)
        paint_verts(bm, ey, col, (1.00, 0.86, 0.16))
        tag_uv2(uv2, ey, 0.5, 0.26)
        pup = add_ellipsoid(bm, pt(sx * 0.074, 0.630, 0.300), (0.014, 0.014, 0.018), subdivs=1)
        paint_verts(bm, pup, col, (0.06, 0.06, 0.08))
        tag_uv2(uv2, pup, 0.5, 0.26)

    # Cute tiny forked crimson tongue peeking out!
    tongue = add_organic_sweep(
        bm,
        [pt(0.0, 0.68, 0.24), pt(0.0, 0.76, 0.23)],
        [0.014, 0.008],
        segs=4,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.30, 0.40],
    )
    paint_verts(bm, tongue, col, (0.94, 0.18, 0.24))

    mat = make_vcol_material("SnakeMat", roughness=0.36)
    finalize_and_export(bm, "CritterSnake", mat, WILDLIFE_DIR, "critter_snake.glb", smooth=True, uv2_map=uv2)


def build_critter_scorpion():
    """Sleek bronze-amber armored desert scorpion with dramatic curved stinger, bold twin pincers & glossy bead eyes!"""
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Segmented bronze-amber armored carapace
    body = add_organic_sweep(
        bm,
        [pt(0.0, -0.24, 0.14), pt(0.0, -0.06, 0.16), pt(0.0, 0.12, 0.15), pt(0.0, 0.26, 0.14)],
        [(0.13, 0.08), (0.19, 0.11), (0.18, 0.11), (0.13, 0.08)],
        segs=8,
        uv2_map=uv2,
        uv2_phase=0.0,
        uv2_weights=[0.0, 0.0, 0.0, 0.0],
    )
    paint_verts(
        bm,
        body,
        col,
        lambda p: (0.84, 0.48, 0.14) if (math.sin(p.y * 32.0) > 0.0 and p.z > 0.14) else (0.34, 0.16, 0.08),
    )
    add_eyes(bm, col, uv2, 0.048, 0.27, 0.19, r=0.022, col=(0.98, 0.86, 0.24), phase=0.0, weight=0.0)

    # Bold sculpted bronze-gold twin pincers (UV2.x = 0.5 for expressive pincer bob!)
    for sx in (-1.0, 1.0):
        arm = add_organic_sweep(
            bm,
            [pt(sx * 0.15, 0.20, 0.14), pt(sx * 0.32, 0.35, 0.19), pt(sx * 0.25, 0.52, 0.21)],
            [0.044, 0.048, 0.070],
            segs=6,
            uv2_map=uv2,
            uv2_phase=0.5,
            uv2_weights=[0.0, 0.45, 0.85],
        )
        claw_a = add_cone(bm, pt(sx * 0.25, 0.52, 0.21), pt(sx * 0.15, 0.68, 0.23), 0.040, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.85, uv2_w1=1.0)
        claw_b = add_cone(bm, pt(sx * 0.25, 0.52, 0.21), pt(sx * 0.33, 0.66, 0.21), 0.034, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.85, uv2_w1=1.0)
        paint_verts(bm, arm + claw_a + claw_b, col, (0.86, 0.48, 0.14))

    # 8 alternating desert legs
    for sx in (-1.0, 1.0):
        for idx, fy in enumerate((0.14, 0.04, -0.06, -0.16)):
            ph = sx * (1.0 if idx % 2 == 0 else -1.0)
            leg = add_organic_sweep(
                bm,
                [pt(sx * 0.15, fy, 0.12), pt(sx * 0.34, fy, 0.19), pt(sx * 0.42, fy, 0.02)],
                [0.026, 0.022, 0.014],
                segs=5,
                uv2_map=uv2,
                uv2_phase=ph,
                uv2_weights=[0.0, 0.55, 1.0],
            )
            paint_verts(bm, leg, col, (0.48, 0.24, 0.09))

    # Dramatic high-arched segmented stinging tail curving forward over back!
    tail = add_organic_sweep(
        bm,
        [
            pt(0.0, -0.24, 0.14),
            pt(0.0, -0.42, 0.25),
            pt(0.0, -0.38, 0.49),
            pt(0.0, -0.16, 0.62),
            pt(0.0, 0.06, 0.56),
        ],
        [0.072, 0.060, 0.052, 0.046, 0.042],
        segs=7,
        uv2_map=uv2,
        uv2_phase=0.5,
        uv2_weights=[0.0, 0.25, 0.55, 0.82, 0.96],
    )
    paint_verts(bm, tail, col, (0.82, 0.44, 0.12))
    stinger = add_cone(bm, pt(0.0, 0.06, 0.56), pt(0.0, 0.21, 0.49), 0.036, segs=5, uv2_map=uv2, uv2_phase=0.5, uv2_w0=0.96, uv2_w1=1.0)
    paint_verts(bm, stinger, col, (0.16, 0.09, 0.08))

    mat = make_vcol_material("ScorpionMat", roughness=0.34, metallic=0.14)
    finalize_and_export(bm, "CritterScorpion", mat, WILDLIFE_DIR, "critter_scorpion.glb", smooth=True, uv2_map=uv2)


def build_critter_frog():
    """Adorable plump emerald tree-frog with big golden eyes, rosy cheeks & webbed orange-amber feet!"""
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")
    uv2 = {}

    # Plump rounded emerald tree-frog body with warm cream belly
    body = add_ellipsoid(bm, pt(0.0, 0.0, 0.19), (0.22, 0.25, 0.155), rot_xyz=(-0.22, 0.0, 0.0), subdivs=2)
    paint_verts(bm, body, col, lambda p: (0.16, 0.78, 0.26) if p.z > 0.15 else (0.94, 0.95, 0.70))
    tag_uv2(uv2, body, 0.0, 0.0)

    # Big expressive golden tree-frog eyes with dark pupils & cute white sparkle
    for sx in (-1.0, 1.0):
        socket = add_ellipsoid(bm, pt(sx * 0.115, 0.16, 0.32), (0.074, 0.074, 0.074), subdivs=2)
        paint_verts(bm, socket, col, (0.18, 0.82, 0.28))
        tag_uv2(uv2, socket, 0.5, 0.25)
        iris = add_ellipsoid(bm, pt(sx * 0.128, 0.215, 0.33), (0.048, 0.044, 0.048), subdivs=2)
        paint_verts(bm, iris, col, (1.00, 0.78, 0.14))
        tag_uv2(uv2, iris, 0.5, 0.25)
        pupil = add_ellipsoid(bm, pt(sx * 0.132, 0.252, 0.332), (0.022, 0.018, 0.026), subdivs=1)
        paint_verts(bm, pupil, col, (0.05, 0.05, 0.07))
        tag_uv2(uv2, pupil, 0.5, 0.25)

        # Cute rosy-gold cheek spot
        cheek = add_ellipsoid(bm, pt(sx * 0.16, 0.17, 0.21), (0.042, 0.036, 0.032), subdivs=1)
        paint_verts(bm, cheek, col, (0.98, 0.68, 0.42))
        tag_uv2(uv2, cheek, 0.0, 0.0)

    # Front legs with cute orange-amber webbed toes
    for sx in (-1.0, 1.0):
        fleg = add_organic_sweep(
            bm,
            [pt(sx * 0.13, 0.12, 0.16), pt(sx * 0.16, 0.16, 0.09), pt(sx * 0.15, 0.19, 0.025)],
            [0.034, 0.030, 0.038],
            segs=5,
            uv2_map=uv2,
            uv2_phase=0.5,
            uv2_weights=[0.0, 0.35, 0.65],
        )
        paint_verts(bm, fleg, col, lambda p: (0.16, 0.74, 0.24) if p.z > 0.05 else (0.98, 0.58, 0.14))

    # Plump folded jumping hind legs with wide webbed orange-amber feet!
    for sx in (-1.0, 1.0):
        thigh = add_ellipsoid(bm, pt(sx * 0.22, -0.10, 0.14), (0.082, 0.135, 0.080), rot_xyz=(0.0, 0.0, sx * -0.35), subdivs=2)
        foot = add_ellipsoid(bm, pt(sx * 0.26, -0.03, 0.03), (0.082, 0.125, 0.026), subdivs=1)
        paint_verts(bm, thigh, col, (0.14, 0.68, 0.22))
        paint_verts(bm, foot, col, (0.98, 0.56, 0.14))
        tag_uv2(uv2, thigh, sx, 0.55)
        tag_uv2(uv2, foot, sx, 1.0)

    mat = make_vcol_material("FrogMat", roughness=0.30)
    finalize_and_export(bm, "CritterFrog", mat, WILDLIFE_DIR, "critter_frog.glb", smooth=True, uv2_map=uv2)


# ===========================================================================
# PART 1C — DIVERSE EXOTIC JUNGLE FLORA (3 Assets in assets/glb/)
# ===========================================================================

def build_flora_giant_fern():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    base = add_ellipsoid(bm, (0.0, 0.0, 0.10), (0.18, 0.18, 0.12), subdivs=1)
    paint_verts(bm, base, col, (0.18, 0.28, 0.10))

    rng = random.Random(11901)
    for i in range(9):
        ang = (i / 9.0) * math.tau + rng.uniform(-0.15, 0.15)
        ca, sa = math.cos(ang), math.sin(ang)
        reach = rng.uniform(0.95, 1.25)
        peak_h = rng.uniform(0.62, 0.92)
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
    finalize_and_export(bm, "FloraGiantFern", mat, GLB_DIR, "flora_giant_fern.glb", smooth=True)


def build_flora_exotic_orchids():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        leaf = add_ellipsoid(bm, (ca * 0.32, sa * 0.32, 0.14), (0.34, 0.16, 0.045), rot_xyz=(0.0, -0.32, ang), subdivs=1)
        paint_verts(bm, leaf, col, (0.06, 0.36, 0.14))

    palette = [
        (0.94, 0.18, 0.62),
        (0.66, 0.22, 0.92),
        (0.98, 0.72, 0.14),
        (0.96, 0.32, 0.54),
        (0.78, 0.24, 0.88),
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
        for t, rad in ((0.62, 0.13), (0.82, 0.15)):
            bx = ca * (0.20 + t * 0.22)
            by = sa * (0.20 + t * 0.22)
            bz = 0.22 + t * 0.66
            blossom = add_ellipsoid(bm, (bx, by, bz), (rad, rad, rad * 0.78), subdivs=1)
            paint_verts(bm, blossom, col, petal_col)
            core = add_ellipsoid(bm, (bx + ca * 0.04, by + sa * 0.04, bz + 0.03), (0.055, 0.055, 0.055), subdivs=1)
            paint_verts(bm, core, col, (0.99, 0.86, 0.20))

    mat = make_vcol_material("ExoticOrchidsMat", roughness=0.48, emission_strength=0.06)
    finalize_and_export(bm, "FloraExoticOrchids", mat, GLB_DIR, "flora_exotic_orchids.glb", smooth=True)


def build_flora_liana_canopy():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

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
    finalize_and_export(bm, "FloraLianaCanopy", mat, GLB_DIR, "flora_liana_canopy.glb", smooth=True)


def main():
    print("=== Civitas #119-Polish Blender 5.3.1 Organic Wildlife, Critters & Jungle Sculptor ===")
    # 11 Smooth Organic Large & Medium Wildlife (with UV2 limb weights)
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

    # 5 Smooth Organic 1/4-Scale Diorama Critters (with UV2 limb weights)
    build_critter_spider()
    build_critter_dragonfly()
    build_critter_snake()
    build_critter_scorpion()
    build_critter_frog()

    # 3 Diverse Exotic Jungle Plants
    build_flora_giant_fern()
    build_flora_exotic_orchids()
    build_flora_liana_canopy()
    print("=== Done! All 19 Civitas #119-Polish .glb assets exported cleanly. ===")


if __name__ == "__main__":
    main()
