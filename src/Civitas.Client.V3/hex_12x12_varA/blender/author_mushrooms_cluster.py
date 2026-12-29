"""
Author `prop_mushrooms_cluster.glb` for Civitas 3 — Handcrafted Woodland Mushroom Cluster.
Combines organic curved-stem red-capped woodland mushrooms (with ivory spots & fluted gills)
and golden-amber chanterelles nestled on a mossy forest-floor tuft.
Cleanly UV-mapped, smooth-shaded, grounded at Z=0, exported as glTF Binary (.glb).
"""
import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

OUT_GLB = os.path.normpath(
    os.path.join(os.path.dirname(__file__), "..", "godot", "assets", "meshes", "prop_mushrooms_cluster.glb")
)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_color, roughness=0.55, metallic=0.0, specular=0.45):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = specular
    return mat


def add_curved_stem(bm, mat_idx, base_xy, height, r_bot, r_top, bend_vec, segs_u=12, segs_v=8):
    rings = []
    for iv in range(segs_v + 1):
        t = iv / float(segs_v)
        # Organic S-curve / graceful lean
        bend = bend_vec * (t * t * 0.85 + 0.15 * math.sin(t * math.pi))
        cx = base_xy[0] + bend.x
        cy = base_xy[1] + bend.y
        cz = t * height
        # Slight bulbous base tapering gently, flaring slightly right under cap
        bulb = 1.0 + 0.24 * math.exp(-t * 6.5) + 0.12 * (t ** 3)
        r = (r_bot * (1.0 - t) + r_top * t) * bulb
        ring = []
        for iu in range(segs_u):
            ang = (iu / float(segs_u)) * math.tau
            vx = cx + math.cos(ang) * r
            vy = cy + math.sin(ang) * r
            vz = cz
            v = bm.verts.new((vx, vy, vz))
            ring.append(v)
        rings.append(ring)

    for iv in range(segs_v):
        for iu in range(segs_u):
            iu_next = (iu + 1) % segs_u
            f = bm.faces.new((rings[iv][iu], rings[iv][iu_next], rings[iv + 1][iu_next], rings[iv + 1][iu]))
            f.material_index = mat_idx
            f.smooth = True

    top_center = Vector((base_xy[0] + bend_vec.x * 0.85, base_xy[1] + bend_vec.y * 0.85, height))
    return top_center


def add_red_mushroom_cap(bm, mat_cap_idx, mat_gill_idx, mat_spot_idx, center, radius, cap_h, tilt_euler, rng):
    """Organic dome/bell cap with wavy fluted rim, underside gills, and raised ivory cap spots."""
    rot_m = tilt_euler.to_matrix().to_4x4()
    segs_u = 18
    segs_v = 7

    # Upper dome + gently curved wavy rim
    rings = []
    for iv in range(segs_v + 1):
        t = iv / float(segs_v)  # 0 = apex, 1 = outer rim
        if iv == 0:
            apex = bm.verts.new(center + (rot_m @ Vector((0.0, 0.0, cap_h))))
            rings.append([apex])
            continue
        ang_profile = t * math.pi * 0.54
        r = radius * math.sin(ang_profile)
        z = cap_h * math.cos(ang_profile)
        ring = []
        for iu in range(segs_u):
            ang = (iu / float(segs_u)) * math.tau
            # Gentle organic waviness near rim
            wave = 1.0 + 0.06 * math.sin(ang * 3.0 + rng.uniform(0, 0.2)) * (t ** 2)
            zwave = 0.012 * radius * math.cos(ang * 5.0) * (t ** 2)
            lp = Vector((math.cos(ang) * r * wave, math.sin(ang) * r * wave, z + zwave))
            ring.append(bm.verts.new(center + (rot_m @ lp)))
        rings.append(ring)

    # Cap apex fan
    apex_v = rings[0][0]
    for iu in range(segs_u):
        iu_next = (iu + 1) % segs_u
        f = bm.faces.new((apex_v, rings[1][iu], rings[1][iu_next]))
        f.material_index = mat_cap_idx
        f.smooth = True

    # Cap dome quads
    for iv in range(1, segs_v):
        for iu in range(segs_u):
            iu_next = (iu + 1) % segs_u
            f = bm.faces.new((rings[iv][iu], rings[iv + 1][iu], rings[iv + 1][iu_next], rings[iv][iu_next]))
            f.material_index = mat_cap_idx
            f.smooth = True

    # Underside fluted gills (subtle radial ridges leading inward to stem top)
    rim_ring = rings[-1]
    inner_ring = []
    for iu in range(segs_u):
        ang = (iu / float(segs_u)) * math.tau
        r_in = radius * 0.26
        gill_z = -0.04 * cap_h + (0.016 * radius if iu % 2 == 0 else -0.010 * radius)
        lp = Vector((math.cos(ang) * r_in, math.sin(ang) * r_in, gill_z))
        inner_ring.append(bm.verts.new(center + (rot_m @ lp)))

    for iu in range(segs_u):
        iu_next = (iu + 1) % segs_u
        f = bm.faces.new((rim_ring[iu], inner_ring[iu], inner_ring[iu_next], rim_ring[iu_next]))
        f.material_index = mat_gill_idx
        f.smooth = True

    # Raised organic ivory spots scattered across upper cap
    spot_specs = [
        (0.28, 0.4, 0.14), (0.34, 2.3, 0.12), (0.30, 4.4, 0.13),
        (0.58, 0.9, 0.11), (0.62, 2.0, 0.10), (0.56, 3.3, 0.12),
        (0.60, 4.7, 0.10), (0.64, 5.7, 0.09), (0.76, 1.4, 0.08), (0.78, 3.9, 0.08),
    ]
    for st, sang, srad_rel in spot_specs:
        ang_p = st * math.pi * 0.50
        sr = radius * math.sin(ang_p)
        sz = cap_h * math.cos(ang_p)
        lpos = Vector((math.cos(sang) * sr, math.sin(sang) * sr, sz))
        lnrm = Vector((math.cos(sang) * math.sin(ang_p), math.sin(sang) * math.sin(ang_p), math.cos(ang_p))).normalized()
        s_center = center + (rot_m @ (lpos + lnrm * (radius * 0.018)))
        s_nrm = (rot_m.to_3x3() @ lnrm).normalized()
        # Local tangent frame
        up_ref = Vector((0.0, 0.0, 1.0)) if abs(s_nrm.z) < 0.9 else Vector((1.0, 0.0, 0.0))
        t1 = s_nrm.cross(up_ref).normalized()
        t2 = s_nrm.cross(t1).normalized()
        spot_r = radius * srad_rel
        s_apex = bm.verts.new(s_center + s_nrm * (spot_r * 0.28))
        s_ring = []
        for k in range(6):
            ka = (k / 6.0) * math.tau
            sv = s_center + (t1 * math.cos(ka) + t2 * math.sin(ka)) * spot_r - s_nrm * (spot_r * 0.06)
            s_ring.append(bm.verts.new(sv))
        for k in range(6):
            kn = (k + 1) % 6
            f = bm.faces.new((s_apex, s_ring[k], s_ring[kn]))
            f.material_index = mat_spot_idx
            f.smooth = True


def add_chanterelle(bm, mat_idx, base_xy, height, cap_r, bend_vec, tilt_euler, rng):
    """Organic golden-amber chanterelle with fluted wavy funnel cap."""
    rot_m = tilt_euler.to_matrix().to_4x4()
    segs_u = 16
    segs_v = 9
    rings = []
    for iv in range(segs_v + 1):
        t = iv / float(segs_v)
        bend = bend_vec * (t * t)
        cx = base_xy[0] + bend.x
        cy = base_xy[1] + bend.y
        if t < 0.62:
            u = t / 0.62
            r = cap_r * (0.24 + 0.16 * u)
            z = height * (0.72 * u)
        else:
            u = (t - 0.62) / 0.38
            # Flaring wavy funnel rim
            r = cap_r * (0.40 + 0.65 * (u ** 0.72))
            z = height * (0.72 + 0.30 * math.sin(u * math.pi * 0.62))
        ring = []
        for iu in range(segs_u):
            ang = (iu / float(segs_u)) * math.tau
            flute = 1.0 + (0.14 * math.sin(ang * 5.0 + 0.7) + 0.07 * math.cos(ang * 8.0)) * max(0.0, (t - 0.5) * 2.0)
            zw = 0.08 * cap_r * math.sin(ang * 5.0) * max(0.0, (t - 0.6) * 2.5)
            lp = Vector((math.cos(ang) * r * flute, math.sin(ang) * r * flute, zw))
            wp = Vector((cx, cy, z)) + (rot_m @ lp)
            ring.append(bm.verts.new(wp))
        rings.append(ring)

    for iv in range(segs_v):
        for iu in range(segs_u):
            iu_next = (iu + 1) % segs_u
            f = bm.faces.new((rings[iv][iu], rings[iv][iu_next], rings[iv + 1][iu_next], rings[iv + 1][iu]))
            f.material_index = mat_idx
            f.smooth = True

    # Funnel depression center
    top_center = Vector((base_xy[0] + bend_vec.x, base_xy[1] + bend_vec.y, height * 0.80))
    dep_v = bm.verts.new(top_center)
    rim = rings[-1]
    for iu in range(segs_u):
        iu_next = (iu + 1) % segs_u
        f = bm.faces.new((dep_v, rim[iu_next], rim[iu]))
        f.material_index = mat_idx
        f.smooth = True


def add_moss_tuft_base(bm, mat_idx, radius=0.22, height=0.055):
    """Low organic mossy cushion grounding the mushroom cluster."""
    segs_u = 16
    segs_v = 4
    rings = []
    for iv in range(segs_v + 1):
        t = iv / float(segs_v)
        if iv == 0:
            rings.append([bm.verts.new((0.0, 0.0, height))])
            continue
        r = radius * math.sin(t * math.pi * 0.5)
        z = height * math.cos(t * math.pi * 0.5)
        ring = []
        for iu in range(segs_u):
            ang = (iu / float(segs_u)) * math.tau
            wob = 1.0 + 0.16 * math.sin(ang * 3.0 + 0.4) + 0.10 * math.cos(ang * 5.0 - 0.8)
            vx = math.cos(ang) * r * wob
            vy = math.sin(ang) * r * wob
            vz = max(0.0, z * (0.88 + 0.18 * math.sin(ang * 4.0)))
            ring.append(bm.verts.new((vx, vy, vz)))
        rings.append(ring)

    apex = rings[0][0]
    for iu in range(segs_u):
        iu_next = (iu + 1) % segs_u
        f = bm.faces.new((apex, rings[1][iu], rings[1][iu_next]))
        f.material_index = mat_idx
        f.smooth = True
    for iv in range(1, segs_v):
        for iu in range(segs_u):
            iu_next = (iu + 1) % segs_u
            f = bm.faces.new((rings[iv][iu], rings[iv + 1][iu], rings[iv + 1][iu_next], rings[iv][iu_next]))
            f.material_index = mat_idx
            f.smooth = True


def build_mushroom_cluster():
    clear_scene()
    rng = random.Random(20261299)

    mesh = bpy.data.meshes.new("WoodlandMushroomCluster")
    obj = bpy.data.objects.new("WoodlandMushroomCluster", mesh)
    bpy.context.collection.objects.link(obj)

    mat_red_cap = make_mat("Mat_MushroomRedCap", (0.76, 0.11, 0.07), roughness=0.38, specular=0.58)
    mat_spot = make_mat("Mat_MushroomSpot", (0.96, 0.92, 0.82), roughness=0.72, specular=0.25)
    mat_gill = make_mat("Mat_MushroomGill", (0.86, 0.78, 0.64), roughness=0.82, specular=0.20)
    mat_stem = make_mat("Mat_MushroomStem", (0.92, 0.86, 0.74), roughness=0.74, specular=0.28)
    mat_chant = make_mat("Mat_Chanterelle", (0.90, 0.56, 0.10), roughness=0.52, specular=0.45)
    mat_moss = make_mat("Mat_MossBase", (0.16, 0.34, 0.11), roughness=0.92, specular=0.15)

    for m in [mat_red_cap, mat_spot, mat_gill, mat_stem, mat_chant, mat_moss]:
        mesh.materials.append(m)

    bm = bmesh.new()

    # 1. Soft mossy forest-floor tuft base
    add_moss_tuft_base(bm, 5, radius=0.24, height=0.052)

    # 2. 4 Red-capped woodland mushrooms (hero tall + 3 organic companions)
    red_specs = [
        ((0.02, 0.01), 0.28, 0.115, 0.078, Vector((0.03, 0.02, 0.0)), Euler((0.12, -0.15, 0.2))),
        ((-0.09, 0.06), 0.20, 0.088, 0.062, Vector((-0.04, 0.03, 0.0)), Euler((-0.18, 0.22, 1.1))),
        ((0.10, -0.06), 0.15, 0.068, 0.052, Vector((0.04, -0.03, 0.0)), Euler((0.20, 0.16, 2.4))),
        ((-0.04, -0.10), 0.11, 0.050, 0.042, Vector((-0.02, -0.03, 0.0)), Euler((-0.15, -0.20, 3.8))),
    ]
    for base_xy, h, cap_r, cap_h, bend, tilt in red_specs:
        top_c = add_curved_stem(bm, 3, base_xy, h, cap_r * 0.28, cap_r * 0.19, bend)
        add_red_mushroom_cap(bm, 0, 2, 1, top_c, cap_r, cap_h, tilt, rng)

    # 3. 3 Golden-amber chanterelles nestled alongside
    chant_specs = [
        ((0.13, 0.08), 0.16, 0.068, Vector((0.04, 0.03, 0.0)), Euler((0.10, -0.14, 0.4))),
        ((0.07, 0.13), 0.12, 0.052, Vector((0.02, 0.04, 0.0)), Euler((-0.12, -0.10, 1.7))),
        ((-0.13, -0.04), 0.13, 0.056, Vector((-0.04, -0.02, 0.0)), Euler((0.14, 0.18, 2.9))),
    ]
    for base_xy, h, cap_r, bend, tilt in chant_specs:
        add_chanterelle(bm, 4, base_xy, h, cap_r, bend, tilt, rng)

    # Simple planar/box UV projection so any shader sampling UV works cleanly
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv_layer].uv = (co.x * 2.5 + 0.5, co.y * 2.5 + 0.5)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    # Export GLB
    os.makedirs(os.path.dirname(OUT_GLB), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=OUT_GLB,
        export_format="GLB",
        use_selection=False,
        export_materials="EXPORT",
        export_normals=True,
        export_texcoords=True,
    )
    print(f"[MushroomCluster] Exported {OUT_GLB} | verts={len(mesh.vertices)} polys={len(mesh.polygons)}")


if __name__ == "__main__":
    build_mushroom_cluster()
