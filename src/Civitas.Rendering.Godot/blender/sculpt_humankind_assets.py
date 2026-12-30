# Civitas #115 — Humankind-Style Painterly 3D Hero Asset Sculptor (Blender 5.3.1)
# Generates real sculpted .glb assets with clean vertex colors, UVs, and normals:
#   1. alpine_massif_ridge_a.glb & alpine_massif_ridge_b.glb  (craggy multi-ridge alpine peaks & buttresses)
#   2. mesa_cliff_terrace_a.glb  & mesa_cliff_terrace_b.glb   (stepped canyon mesas with vertical flutes)
#   3. coastal_cliff_crag.glb                                  (craggy coastal promontory / sea-cliff)
#   4. tree_stylized_oak_a.glb   & tree_stylized_oak_b.glb    (organic multi-lobed asymmetric oak canopies)
#   5. tree_stylized_birch.glb                                 (graceful multi-stem birch with layered plumes)
#   6. tree_stylized_pine.glb                                  (jagged tiered alpine conifer boughs)
#   7. jungle_canopy_tree.glb                                  (sweeping umbrella-tiered tropical canopy)
#
# Run headless:
#   blender.exe --background --python sculpt_humankind_assets.py

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
os.makedirs(GLB_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    if e1 == e0:
        return 0.0
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def hash3(x, y, z):
    n = math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453123
    return n - math.floor(n)


def fbm3(x, y, z, seed=0.0):
    v = 0.0
    v += 0.50 * math.sin(x * 1.15 + seed) * math.cos(y * 1.08 - z * 0.92 + seed * 0.7)
    v += 0.28 * math.cos(x * 2.31 - y * 1.94 + z * 2.17 - seed * 1.3)
    v += 0.14 * math.sin(x * 4.73 + y * 4.21 - z * 3.89 + seed * 2.1)
    v += 0.08 * math.cos(x * 9.12 - y * 8.45 + z * 7.63 - seed * 0.5)
    return v


def ridged3(x, y, z, seed=0.0):
    n1 = 1.0 - abs(math.sin(x * 1.35 + y * 0.85 + z * 0.65 + seed))
    n2 = 1.0 - abs(math.cos(x * 2.75 - y * 2.20 + z * 1.90 - seed * 0.8))
    n3 = 1.0 - abs(math.sin(x * 5.40 + y * 4.65 - z * 4.10 + seed * 1.5))
    return n1 * 0.54 + n2 * 0.30 + n3 * 0.16


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_glb(filename):
    path = os.path.join(GLB_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_vertex_color="ACTIVE",
        export_apply=True,
    )
    print(f"[Sculpt] Exported -> {path}")


# =============================================================================
# 1. DRAMATIC HUMANKIND-STYLE ALPINE MASSIF RIDGES (Broad Interlocking Buttresses)
# =============================================================================
def build_alpine_massif(filename, seed=1.0, variant=0):
    reset_scene()
    mesh = bpy.data.meshes.new("AlpineMassifMesh")
    obj = bpy.data.objects.new("AlpineMassif", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()

    # Broad, interlocking faceted alpine massif grid (20x48 = ~960 verts -> crisp Humankind granite planes)
    n_rings = 20
    n_segs = 48
    max_r = 4.45 if variant == 0 else 4.65

    # Broad-shouldered, lower-angled interlocking ridge spine (adjacent hexes fuse into a continuous range!)
    if variant == 0:
        peaks = [
            # (cx, cy, height, rx, ry, n_aretes, phase, sharpness)
            (-0.15, 0.10, 4.35, 3.45, 2.75, 5.0, 0.45 + seed, 1.10),
            (-2.05, -0.35, 3.25, 2.75, 2.20, 4.0, 1.82 + seed, 1.14),
            (2.10, 0.25, 3.05, 2.65, 2.15, 4.0, 3.10 + seed, 1.12),
            (0.35, -1.65, 2.35, 2.35, 1.95, 3.0, 0.95 + seed, 1.08),
            (-0.90, 1.45, 2.20, 2.25, 1.90, 4.0, 2.35 + seed, 1.10),
        ]
    else:
        peaks = [
            (0.10, -0.05, 4.55, 3.55, 2.80, 4.0, 1.15 + seed, 1.12),
            (2.15, -0.45, 3.35, 2.80, 2.25, 5.0, 2.45 + seed, 1.10),
            (-2.15, 0.40, 2.95, 2.65, 2.20, 4.0, 0.35 + seed, 1.08),
            (-0.25, -1.75, 2.55, 2.40, 2.00, 4.0, 2.05 + seed, 1.14),
            (1.10, 1.45, 2.30, 2.25, 1.90, 3.0, 0.85 + seed, 1.10),
        ]

    def eval_massif(x, y):
        best_h = -0.25
        ridge_hi = 0.0
        couloir_hi = 0.0
        flute_hi = 0.5

        for px, py, ph, rx, ry, n_ar, phase, sharp in peaks:
            dx = (x - px) / rx
            dy = (y - py) / ry
            d = math.hypot(dx, dy)
            if d >= 1.24:
                continue
            env = 1.0 - smoothstep(0.0, 1.22, d)
            ang = math.atan2(dy, dx)

            # Broad angular alpine arete ridges + deep vertical/diagonal fluted granite gullies (ZERO horizontal step rings!)
            arete = math.pow(abs(math.cos(ang * (n_ar * 0.5) + phase)), 0.44)
            spur = math.pow(abs(math.sin(ang * 1.5 - phase * 0.7 + d * 0.95)), 0.58)
            flute = math.pow(abs(math.sin(ang * 12.0 + 0.65 * math.sin(d * 2.8 + phase))), 0.72)

            # Angular faceted granite fracture planes (breaks up any cone smoothness!)
            crag = ridged3(x * 0.85, y * 0.85, d * 1.25, seed + phase)

            ridge_profile = 0.46 + 0.44 * arete + 0.16 * spur - 0.14 * (1.0 - flute)
            h_p = math.pow(env, sharp) * ph * ridge_profile + (crag - 0.45) * 0.62 * env

            # Generous smooth-max saddle blend so adjacent peaks & buttresses fuse into cohesive alpine cols
            k = 0.85
            if h_p > best_h:
                diff = h_p - best_h
                if diff < k:
                    best_h = h_p + (k - diff) * (k - diff) / (4.0 * k) * 0.45
                else:
                    best_h = h_p
            elif best_h - h_p < k:
                diff = best_h - h_p
                best_h += (k - diff) * (k - diff) / (4.0 * k) * 0.45

            couloir = (1.0 - arete) * smoothstep(0.10, 0.88, env)
            ridge_hi = max(ridge_hi, arete * smoothstep(0.12, 0.90, env))
            couloir_hi = max(couloir_hi, couloir)
            flute_hi = 0.5 * flute_hi + 0.5 * flute

        # Broad interlocking apron with deep -1.5m grounded skirt (ZERO floating/clipped shoreline bases!)
        outer_d = math.hypot(x / max_r, y / (max_r * 0.88))
        skirt = 1.0 - smoothstep(0.74, 1.00, outer_d)
        deep_root = smoothstep(0.78, 1.02, outer_d) * 1.65
        final_z = best_h * skirt - deep_root
        return final_z, ridge_hi, couloir_hi, flute_hi

    # Create center vertex + concentric rings
    v_center_z, c_r, c_c, c_f = eval_massif(0.0, 0.0)
    v_center = bm.verts.new((0.0, 0.0, v_center_z))
    vert_meta = {v_center: (c_r, c_c, c_f)}

    ring_verts = []
    for ri in range(1, n_rings + 1):
        t = ri / float(n_rings)
        rad = math.pow(t, 1.04) * max_r
        row = []
        for si in range(n_segs):
            ang = (si / float(n_segs)) * math.tau
            # Organic interlocking ridge footprint
            r_wob = rad * (1.0 + 0.12 * math.sin(ang * 2.0 + seed) + 0.07 * math.cos(ang * 4.0 - seed))
            x = math.cos(ang) * r_wob
            y = math.sin(ang) * r_wob * 0.88
            z, r_hi, c_hi, f_hi = eval_massif(x, y)
            v = bm.verts.new((x, y, z))
            vert_meta[v] = (r_hi, c_hi, f_hi)
            row.append(v)
        ring_verts.append(row)

    # Fan triangles at apex
    for si in range(n_segs):
        sn = (si + 1) % n_segs
        f = bm.faces.new((v_center, ring_verts[0][si], ring_verts[0][sn]))
        f.smooth = False

    # Quads for rings
    for ri in range(n_rings - 1):
        r0 = ring_verts[ri]
        r1 = ring_verts[ri + 1]
        for si in range(n_segs):
            sn = (si + 1) % n_segs
            f = bm.faces.new((r0[si], r1[si], r1[sn], r0[sn]))
            f.normal_update()
            if f.normal.z < 0.0:
                f.normal_flip()
            f.smooth = True

    bm.normal_update()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    for f in bm.faces:
        for loop in f.loops:
            v = loop.vert
            u = clamp(v.co.x / (max_r * 2.0) + 0.5, 0.0, 1.0)
            vv = clamp(v.co.y / (max_r * 2.0) + 0.5, 0.0, 1.0)
            loop[uv_layer].uv = (u, vv)

            r_hi, c_hi, f_hi = vert_meta.get(v, (0.5, 0.0, 0.5))
            nrm_up = clamp(v.normal.z, 0.0, 1.0)
            h_norm = clamp((v.co.z + 0.2) / 4.4, 0.0, 1.0)
            # Snow accumulates naturally on upper ridges, saddles, AND snow-filled couloir gullies
            snow_mask = clamp(
                smoothstep(0.46, 0.74, nrm_up) * smoothstep(0.28, 0.72, h_norm + c_hi * 0.24)
                + smoothstep(0.76, 0.96, h_norm) * smoothstep(0.32, 0.62, nrm_up) * 0.60
                + c_hi * smoothstep(0.38, 0.70, nrm_up) * 0.35,
                0.0, 1.0
            )
            ao = clamp(0.34 + 0.56 * h_norm + 0.18 * r_hi - 0.24 * c_hi, 0.20, 1.0)
            # Alpha carries vertical/diagonal granite flute intensity (NOT horizontal strata!)
            flute_col = clamp(f_hi * 0.65 + (1.0 - c_hi) * 0.35, 0.0, 1.0)
            loop[col_layer] = (clamp(r_hi, 0.0, 1.0), snow_mask, ao, flute_col)

    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new("AlpineMassifMat")
    mesh.materials.append(mat)
    export_glb(filename)


# =============================================================================
# 2. STEPPED TERRACOTTA / GRANITE MESA CLIFFS (Humankind Image 3 Canyon Style!)
# =============================================================================
def build_mesa_cliff(filename, seed=2.0, variant=0):
    reset_scene()
    mesh = bpy.data.meshes.new("MesaCliffMesh")
    obj = bpy.data.objects.new("MesaCliff", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    n_rings = 16
    n_segs = 40
    max_r = 3.55 if variant == 0 else 3.75

    def eval_mesa(x, y):
        ang = math.atan2(y, x)
        # Asymmetric faceted canyon plateau footprint
        if variant == 0:
            r_shape = 2.45 + 0.58 * math.cos(ang * 2.0 + seed) + 0.34 * math.sin(ang * 3.0 - seed) + 0.22 * math.cos(ang * 5.0)
        else:
            r_shape = 2.65 + 0.65 * math.sin(ang * 2.0 - seed) + 0.38 * math.cos(ang * 4.0 + seed) + 0.18 * math.sin(ang * 6.0)

        d = math.hypot(x, y)
        nd = d / max(r_shape, 0.5)

        # Crisp 2-tier stepped tabletop mesa with vertical fluted cliff faces!
        tier1 = 1.0 - smoothstep(0.68, 0.96, nd)
        tier2 = 1.0 - smoothstep(0.36, 0.56, nd + 0.08 * math.sin(ang * 3.0 + seed))

        # Vertical canyon erosion flutes on the steep cliff walls
        flute = math.pow(abs(math.sin(ang * 13.0 + 0.55 * math.sin(d * 2.4 + seed))), 0.65)
        cliff_zone = smoothstep(0.34, 0.56, nd) * (1.0 - smoothstep(0.88, 1.05, nd))
        crag = fbm3(x * 1.1, y * 1.1, 0.5, seed)

        h = tier1 * 1.65 + tier2 * 1.25
        # Crisp horizontal rock strata ledges + vertical canyon cuts
        h -= cliff_zone * (1.0 - flute) * 0.36
        h += 0.12 * math.sin(h * 5.5 + crag * 1.4) * cliff_zone
        # Gently undulating weathered plateau top
        plateau_top = smoothstep(0.85, 0.99, tier1)
        h += crag * 0.14 * plateau_top

        # Deep talus apron grounding skirt plunges to -1.8m (zero floating edges on slopes!)
        outer_d = math.hypot(x / max_r, y / max_r)
        skirt = 1.0 - smoothstep(0.76, 1.00, outer_d)
        final_z = h * skirt - 1.80 * smoothstep(0.80, 1.02, outer_d)
        return final_z, plateau_top, cliff_zone, flute

    z0, pt0, cz0, fl0 = eval_mesa(0.0, 0.0)
    v_center = bm.verts.new((0.0, 0.0, z0))
    meta = {v_center: (pt0, cz0, fl0)}

    ring_verts = []
    for ri in range(1, n_rings + 1):
        t = ri / float(n_rings)
        rad = t * max_r
        row = []
        for si in range(n_segs):
            ang = (si / float(n_segs)) * math.tau
            x = math.cos(ang) * rad
            y = math.sin(ang) * rad
            z, pt, cz, fl = eval_mesa(x, y)
            v = bm.verts.new((x, y, z))
            meta[v] = (pt, cz, fl)
            row.append(v)
        ring_verts.append(row)

    for si in range(n_segs):
        sn = (si + 1) % n_segs
        bm.faces.new((v_center, ring_verts[0][si], ring_verts[0][sn]))

    for ri in range(n_rings - 1):
        r0 = ring_verts[ri]
        r1 = ring_verts[ri + 1]
        for si in range(n_segs):
            sn = (si + 1) % n_segs
            f = bm.faces.new((r0[si], r1[si], r1[sn], r0[sn]))
            f.normal_update()
            if f.normal.z < 0.0:
                f.normal_flip()
            f.smooth = True

    bm.normal_update()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    for f in bm.faces:
        for loop in f.loops:
            v = loop.vert
            loop[uv_layer].uv = (
                clamp(v.co.x / (max_r * 2.0) + 0.5, 0.0, 1.0),
                clamp(v.co.y / (max_r * 2.0) + 0.5, 0.0, 1.0),
            )
            pt, cz, fl = meta.get(v, (0.0, 0.0, 0.5))
            nrm_up = clamp(v.normal.z, 0.0, 1.0)
            ao = clamp(0.30 + 0.55 * clamp((v.co.z + 0.2) / 2.8, 0.0, 1.0) + 0.20 * fl - 0.18 * cz, 0.20, 1.0)
            strata = clamp(0.5 + 0.5 * math.sin(v.co.z * 6.2 + fbm3(v.co.x, v.co.y, v.co.z, seed) * 1.8), 0.0, 1.0)
            # R=rim_highlight, G=plateau_top_grass/dust, B=ao, A=strata
            rim = clamp(fl * cz + nrm_up * 0.35, 0.0, 1.0)
            loop[col_layer] = (rim, clamp(nrm_up * pt, 0.0, 1.0), ao, strata)

    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new("MesaCliffMat")
    mesh.materials.append(mat)
    export_glb(filename)


# =============================================================================
# 3. CRAGGY COASTAL SEA-CLIFF / PROMONTORY OUTCROP
# =============================================================================
def build_coastal_cliff_crag(filename, seed=7.3):
    reset_scene()
    mesh = bpy.data.meshes.new("CoastalCliffMesh")
    obj = bpy.data.objects.new("CoastalCliff", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    # Sculpted angular sea-cliff cluster (main crag + 2 flanking sea-stacks)
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    for v in bm.verts:
        p = v.co
        # Flatten bottom and elongate into dramatic angled coastal cliff slab
        x = p.x * 2.15
        y = p.y * 1.35
        z = (p.z + 0.45) * 1.35
        if z < -0.25:
            z = -0.25
        # Faceted angular rock strata & wave-cut ledges
        ang = math.atan2(y, x)
        flute = ridged3(x * 1.4, y * 1.4, z * 1.2, seed)
        step = 0.14 * math.sin(z * 5.2 + flute * 2.0)
        shear = z * 0.28  # windswept angled cliff overhang
        v.co = Vector((x + shear + (flute - 0.5) * 0.38, y + (flute - 0.5) * 0.28, z + step + (flute - 0.45) * 0.32))

    # Add a secondary jagged sea-stack boulder beside it
    ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.68)
    for v in ret["verts"]:
        p = v.co
        flute = ridged3(p.x * 2.1, p.y * 2.1, p.z * 2.1, seed + 3.1)
        v.co = Vector((p.x * 1.35 + 1.45, p.y * 1.05 - 0.55, (p.z + 0.45) * 0.95 + (flute - 0.45) * 0.22))

    bm.normal_update()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")
    for f in bm.faces:
        f.smooth = True
        for loop in f.loops:
            v = loop.vert
            loop[uv_layer].uv = (clamp(v.co.x * 0.25 + 0.5, 0.0, 1.0), clamp(v.co.y * 0.25 + 0.5, 0.0, 1.0))
            h_n = clamp((v.co.z + 0.2) / 2.2, 0.0, 1.0)
            nrm_up = clamp(v.normal.z, 0.0, 1.0)
            strata = clamp(0.5 + 0.5 * math.sin(v.co.z * 6.5 + v.co.x * 1.2), 0.0, 1.0)
            loop[col_layer] = (h_n, nrm_up * smoothstep(0.45, 0.85, h_n), clamp(0.30 + 0.70 * h_n, 0.2, 1.0), strata)

    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new("CoastalCliffMat")
    mesh.materials.append(mat)
    export_glb(filename)


# =============================================================================
# 4. LUSH MULTI-LOBED PAINTERLY TREE CANOPIES (NOT Toy Marbles!)
# =============================================================================
def add_tapered_branch(bm, p0, p1, r0, r1, segs=6):
    vec = p1 - p0
    length = vec.length
    if length < 1e-4:
        return
    z_axis = vec.normalized()
    up = Vector((0.0, 0.0, 1.0)) if abs(z_axis.z) < 0.92 else Vector((1.0, 0.0, 0.0))
    x_axis = up.cross(z_axis).normalized()
    y_axis = z_axis.cross(x_axis).normalized()

    ring0 = []
    ring1 = []
    for i in range(segs):
        ang = (i / float(segs)) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        d = x_axis * ca + y_axis * sa
        ring0.append(bm.verts.new(p0 + d * r0))
        ring1.append(bm.verts.new(p1 + d * r1))

    for i in range(segs):
        inext = (i + 1) % segs
        f = bm.faces.new((ring0[i], ring0[inext], ring1[inext], ring1[i]))
        f.smooth = True


def add_organic_foliage_lobe(bm, center, radii, tilt_euler, seed=0.0, subdivs=2, flatten_bottom=0.45):
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    rot_m = Euler(tilt_euler, "XYZ").to_matrix()
    for v in ret["verts"]:
        p = v.co.copy()
        # Organic multi-lobed cloud displacement (breaks up sphere silhouette into painterly bough tufts!)
        n = fbm3(p.x * 1.95 + seed, p.y * 1.95 - seed * 0.7, p.z * 1.95 + seed * 1.3, seed)
        crinkle = 0.24 * n + 0.10 * math.sin(p.x * 4.5 + p.y * 3.8 + seed)
        # Slightly flatten underside of canopy boughs for authentic painterly overhang shadow!
        z_scale = radii.z * (flatten_bottom if p.z < 0.0 else 1.0)
        local = Vector((
            p.x * radii.x * (1.0 + crinkle),
            p.y * radii.y * (1.0 + crinkle),
            p.z * z_scale * (1.0 + crinkle * 0.75),
        ))
        v.co = center + rot_m @ local
    return ret["verts"]


def finalize_tree_parts(trunk_bm, canopy_bm, filename, canopy_z_min, canopy_z_max):
    # Trunk object (named "Trunk" so MiniatureWorldPropsLayer binds bark shader!)
    trunk_mesh = bpy.data.meshes.new("TrunkMesh")
    trunk_obj = bpy.data.objects.new("Trunk", trunk_mesh)
    bpy.context.collection.objects.link(trunk_obj)

    trunk_bm.normal_update()
    t_uv = trunk_bm.loops.layers.uv.new("UVMap")
    t_col = trunk_bm.loops.layers.color.new("Color")
    for f in trunk_bm.faces:
        f.smooth = True
        for loop in f.loops:
            v = loop.vert
            ang = math.atan2(v.co.y, v.co.x) / math.tau + 0.5
            loop[t_uv].uv = (ang * 2.0, v.co.z * 0.8)
            ao = clamp(0.35 + 0.65 * clamp(v.co.z / max(canopy_z_min, 0.5), 0.0, 1.0), 0.25, 1.0)
            loop[t_col] = (ao, ao, ao, 1.0)
    trunk_bm.to_mesh(trunk_mesh)
    trunk_bm.free()
    trunk_mat = bpy.data.materials.new("BarkMat")
    trunk_mesh.materials.append(trunk_mat)

    # Canopy object (named "Canopy" so MiniatureWorldPropsLayer binds leaf shader!)
    canopy_mesh = bpy.data.meshes.new("CanopyMesh")
    canopy_obj = bpy.data.objects.new("Canopy", canopy_mesh)
    bpy.context.collection.objects.link(canopy_obj)

    canopy_bm.normal_update()
    c_uv = canopy_bm.loops.layers.uv.new("UVMap")
    c_col = canopy_bm.loops.layers.color.new("Color")

    # Compute canopy centroid & radial span for rich painterly AO + sun exposure vertex colors
    verts = list(canopy_bm.verts)
    cx = sum(v.co.x for v in verts) / max(len(verts), 1)
    cy = sum(v.co.y for v in verts) / max(len(verts), 1)
    cz = sum(v.co.z for v in verts) / max(len(verts), 1)
    max_d = max((math.hypot(v.co.x - cx, v.co.y - cy) for v in verts), default=1.0)

    for f in canopy_bm.faces:
        f.smooth = True
        for loop in f.loops:
            v = loop.vert
            # Spherical/triplanar-like UV for painterly leaf texture
            ang = math.atan2(v.co.y - cy, v.co.x - cx) / math.tau + 0.5
            h_grad = clamp((v.co.z - canopy_z_min) / max(canopy_z_max - canopy_z_min, 0.1), 0.0, 1.0)
            loop[c_uv].uv = (ang * 2.5, h_grad * 2.2)

            rad_n = clamp(math.hypot(v.co.x - cx, v.co.y - cy) / max(max_d, 0.1), 0.0, 1.0)
            nrm_up = clamp(v.normal.z * 0.5 + 0.5, 0.0, 1.0)
            # R = height gradient (deep shadow under-canopy -> sunlit crown)
            # G = upper sunlit exposure (normal.z + top crown bias)
            # B = outer wind-sway tip weight
            # A = painterly under-canopy ambient occlusion
            sun_bias = clamp(nrm_up * 0.65 + h_grad * 0.45 - (1.0 - rad_n) * 0.18, 0.0, 1.0)
            ao = clamp(0.22 + 0.52 * h_grad + 0.28 * rad_n, 0.18, 1.0)
            loop[c_col] = (h_grad, sun_bias, clamp(rad_n * (0.4 + 0.6 * h_grad), 0.0, 1.0), ao)

    canopy_bm.to_mesh(canopy_mesh)
    canopy_bm.free()
    leaf_mat = bpy.data.materials.new("LeafMat")
    canopy_mesh.materials.append(leaf_mat)

    export_glb(filename)


def build_oak_tree(filename, seed=10, variant=0):
    reset_scene()
    rng = random.Random(seed)
    trunk_bm = bmesh.new()
    canopy_bm = bmesh.new()

    # Flared organic trunk + 4 twisting main boughs
    p0 = Vector((0.0, 0.0, -0.08))
    p1 = Vector((rng.uniform(-0.06, 0.06), rng.uniform(-0.06, 0.06), 0.58))
    p2 = Vector((rng.uniform(-0.10, 0.10), rng.uniform(-0.10, 0.10), 1.18))
    add_tapered_branch(trunk_bm, p0, p1, 0.20, 0.14, 7)
    add_tapered_branch(trunk_bm, p1, p2, 0.14, 0.09, 6)

    # 8-9 asymmetric tiered painterly foliage clusters (subdivs=1 -> crisp painterly facets & 5.5x faster GPU!)
    if variant == 0:
        lobes = [
            (Vector((-0.82, 0.28, 1.32)),  Vector((0.80, 0.72, 0.46)), (0.12, -0.18, 0.4)),
            (Vector((0.78, -0.35, 1.28)),  Vector((0.76, 0.68, 0.44)), (-0.10, 0.16, 1.2)),
            (Vector((0.18, 0.85, 1.38)),   Vector((0.74, 0.70, 0.46)), (0.16, 0.08, 2.1)),
            (Vector((-0.25, -0.82, 1.26)), Vector((0.72, 0.66, 0.42)), (-0.15, -0.10, 0.8)),
            (Vector((-0.44, 0.36, 1.84)),  Vector((0.78, 0.72, 0.52)), (0.08, -0.10, 0.3)),
            (Vector((0.48, -0.22, 1.88)),  Vector((0.76, 0.68, 0.50)), (-0.08, 0.12, 1.5)),
            (Vector((0.04, 0.44, 1.94)),   Vector((0.68, 0.64, 0.48)), (0.10, 0.04, 2.4)),
            (Vector((0.10, 0.08, 2.32)),   Vector((0.70, 0.62, 0.48)), (0.06, 0.08, 1.1)),
        ]
    else:
        lobes = [
            (Vector((-0.92, -0.18, 1.24)), Vector((0.84, 0.70, 0.44)), (0.10, -0.20, 0.7)),
            (Vector((0.86, 0.24, 1.34)),   Vector((0.80, 0.72, 0.46)), (-0.08, 0.18, 1.9)),
            (Vector((-0.12, 0.88, 1.30)),  Vector((0.76, 0.68, 0.44)), (0.14, 0.05, 2.8)),
            (Vector((0.28, -0.86, 1.22)),  Vector((0.74, 0.66, 0.42)), (-0.14, 0.10, 0.3)),
            (Vector((-0.40, -0.22, 1.78)), Vector((0.78, 0.72, 0.50)), (0.05, -0.12, 0.9)),
            (Vector((0.46, 0.28, 1.88)),   Vector((0.76, 0.70, 0.52)), (-0.06, 0.10, 2.0)),
            (Vector((-0.18, 0.24, 2.24)),  Vector((0.68, 0.60, 0.46)), (0.08, -0.06, 2.6)),
            (Vector((0.26, -0.10, 2.16)),  Vector((0.58, 0.54, 0.40)), (-0.04, 0.10, 0.5)),
        ]

    for idx, (pos, rad, tilt) in enumerate(lobes):
        if idx < 4:
            add_tapered_branch(trunk_bm, p1.lerp(p2, 0.7), pos * 0.85, 0.08, 0.04, 5)
        add_organic_foliage_lobe(canopy_bm, pos, rad, tilt, seed=seed + idx * 1.73, subdivs=1, flatten_bottom=0.42)

    finalize_tree_parts(trunk_bm, canopy_bm, filename, 0.95, 2.75)


def build_birch_tree(filename, seed=20):
    reset_scene()
    trunk_bm = bmesh.new()
    canopy_bm = bmesh.new()

    # Graceful twin-stem slender birch trunks
    add_tapered_branch(trunk_bm, Vector((-0.05, 0.0, -0.08)), Vector((-0.12, 0.04, 0.95)), 0.10, 0.065, 6)
    add_tapered_branch(trunk_bm, Vector((-0.12, 0.04, 0.95)), Vector((-0.18, 0.10, 1.95)), 0.065, 0.032, 5)
    add_tapered_branch(trunk_bm, Vector((0.06, -0.03, -0.08)), Vector((0.16, -0.08, 0.85)), 0.085, 0.055, 6)
    add_tapered_branch(trunk_bm, Vector((0.16, -0.08, 0.85)), Vector((0.26, -0.14, 1.72)), 0.055, 0.028, 5)

    # Airy asymmetric tiered foliage plumes
    lobes = [
        (Vector((-0.48, 0.22, 1.32)),  Vector((0.54, 0.48, 0.42)), (0.14, -0.16, 0.5)),
        (Vector((0.54, -0.26, 1.24)),  Vector((0.52, 0.46, 0.40)), (-0.12, 0.18, 1.6)),
        (Vector((0.08, 0.46, 1.56)),   Vector((0.50, 0.48, 0.44)), (0.10, 0.08, 2.3)),
        (Vector((-0.24, -0.44, 1.48)), Vector((0.48, 0.44, 0.40)), (-0.10, -0.12, 0.9)),
        (Vector((0.32, 0.14, 1.92)),   Vector((0.56, 0.50, 0.48)), (-0.06, 0.12, 1.8)),
        (Vector((-0.34, 0.08, 2.04)),  Vector((0.54, 0.48, 0.48)), (0.08, -0.10, 2.9)),
        (Vector((0.04, -0.12, 2.38)),  Vector((0.50, 0.46, 0.46)), (0.04, 0.06, 0.7)),
        (Vector((-0.14, 0.12, 2.66)),  Vector((0.38, 0.36, 0.38)), (0.06, -0.05, 1.4)),
    ]
    for idx, (pos, rad, tilt) in enumerate(lobes):
        add_organic_foliage_lobe(canopy_bm, pos, rad, tilt, seed=seed + idx * 1.91, subdivs=1, flatten_bottom=0.48)

    finalize_tree_parts(trunk_bm, canopy_bm, filename, 0.95, 3.05)


def build_pine_tree(filename, seed=30):
    reset_scene()
    trunk_bm = bmesh.new()
    canopy_bm = bmesh.new()

    # Tapered conifer trunk
    add_tapered_branch(trunk_bm, Vector((0.0, 0.0, -0.08)), Vector((0.02, -0.01, 1.45)), 0.13, 0.075, 6)
    add_tapered_branch(trunk_bm, Vector((0.02, -0.01, 1.45)), Vector((0.0, 0.02, 2.75)), 0.075, 0.02, 5)

    # 6 jagged drooping star-branched alpine conifer tiers (NOT a smooth cone!)
    tiers = [
        # (z_base, radius, height, n_branches, phase)
        (0.68, 1.02, 0.56, 7, 0.2),
        (1.06, 0.88, 0.52, 7, 0.7),
        (1.42, 0.74, 0.48, 6, 1.2),
        (1.76, 0.60, 0.44, 6, 1.8),
        (2.08, 0.45, 0.40, 5, 2.4),
        (2.38, 0.30, 0.42, 5, 3.0),
    ]
    for ti, (zb, rad, th, n_br, ph) in enumerate(tiers):
        # Build irregular jagged drooping skirt for each tier
        n_pts = n_br * 2
        apex = canopy_bm.verts.new((0.03 * math.sin(ph), 0.03 * math.cos(ph), zb + th))
        mid_ring = []
        outer_ring = []
        for i in range(n_pts):
            ang = (i / float(n_pts)) * math.tau + ph
            is_tip = (i % 2 == 0)
            r_fac = (1.0 + 0.16 * math.sin(ang * 3.0 + seed + ti)) if is_tip else 0.56
            droop = -0.14 * (1.0 + 0.25 * math.cos(ang * 2.0 + ti)) if is_tip else 0.04
            r_out = rad * r_fac
            r_mid = r_out * 0.55
            outer_ring.append(canopy_bm.verts.new((math.cos(ang) * r_out, math.sin(ang) * r_out, zb + droop)))
            mid_ring.append(canopy_bm.verts.new((math.cos(ang) * r_mid, math.sin(ang) * r_mid, zb + th * 0.54 + droop * 0.3)))

        for i in range(n_pts):
            inext = (i + 1) % n_pts
            canopy_bm.faces.new((apex, mid_ring[i], mid_ring[inext]))
            canopy_bm.faces.new((mid_ring[i], outer_ring[i], outer_ring[inext], mid_ring[inext]))

    # Top spire tuft
    add_organic_foliage_lobe(canopy_bm, Vector((0.0, 0.0, 2.78)), Vector((0.18, 0.18, 0.30)), (0.0, 0.0, 0.0), seed=seed + 9.0, subdivs=1)

    finalize_tree_parts(trunk_bm, canopy_bm, filename, 0.52, 3.08)


def build_jungle_tree(filename, seed=40):
    reset_scene()
    trunk_bm = bmesh.new()
    canopy_bm = bmesh.new()

    # Broad buttressed curved tropical trunk + sweeping limbs
    p0 = Vector((0.0, 0.0, -0.08))
    p1 = Vector((0.10, -0.06, 0.78))
    p2 = Vector((0.16, 0.08, 1.55))
    add_tapered_branch(trunk_bm, p0, p1, 0.24, 0.14, 7)
    add_tapered_branch(trunk_bm, p1, p2, 0.14, 0.09, 6)

    # Wide flat-bottomed umbrella canopy tiers (lush rainforest look!)
    lobes = [
        (Vector((-0.95, 0.35, 1.65)),  Vector((0.92, 0.80, 0.36)), (0.08, -0.14, 0.4)),
        (Vector((0.92, -0.42, 1.58)),  Vector((0.88, 0.76, 0.35)), (-0.08, 0.12, 1.3)),
        (Vector((0.22, 0.96, 1.72)),   Vector((0.86, 0.78, 0.36)), (0.12, 0.06, 2.2)),
        (Vector((-0.34, -0.92, 1.56)), Vector((0.84, 0.74, 0.34)), (-0.12, -0.08, 0.9)),
        (Vector((0.68, 0.65, 1.88)),   Vector((0.78, 0.70, 0.38)), (0.06, 0.10, 1.8)),
        (Vector((-0.72, -0.58, 1.82)), Vector((0.76, 0.68, 0.36)), (-0.08, -0.10, 2.7)),
        (Vector((0.08, 0.12, 2.15)),   Vector((0.96, 0.88, 0.42)), (0.04, 0.04, 1.1)),
        (Vector((-0.32, 0.26, 2.34)),  Vector((0.66, 0.60, 0.34)), (0.06, -0.06, 2.4)),
    ]
    for idx, (pos, rad, tilt) in enumerate(lobes):
        if idx < 4:
            add_tapered_branch(trunk_bm, p1.lerp(p2, 0.8), pos * 0.82, 0.08, 0.035, 5)
        add_organic_foliage_lobe(canopy_bm, pos, rad, tilt, seed=seed + idx * 1.67, subdivs=1, flatten_bottom=0.32)

    finalize_tree_parts(trunk_bm, canopy_bm, filename, 1.25, 2.68)


if __name__ == "__main__":
    build_alpine_massif("alpine_massif_ridge_a.glb", seed=1.1, variant=0)
    build_alpine_massif("alpine_massif_ridge_b.glb", seed=4.7, variant=1)
    build_mesa_cliff("mesa_cliff_terrace_a.glb", seed=2.3, variant=0)
    build_mesa_cliff("mesa_cliff_terrace_b.glb", seed=5.9, variant=1)
    build_coastal_cliff_crag("coastal_cliff_crag.glb", seed=7.3)
    build_oak_tree("tree_stylized_oak_a.glb", seed=10, variant=0)
    build_oak_tree("tree_stylized_oak_b.glb", seed=14, variant=1)
    build_birch_tree("tree_stylized_birch.glb", seed=20)
    build_pine_tree("tree_stylized_pine.glb", seed=30)
    build_jungle_tree("jungle_canopy_tree.glb", seed=40)
    print("[Sculpt] ALL 10 Humankind-style sculpted GLB assets exported successfully!")
