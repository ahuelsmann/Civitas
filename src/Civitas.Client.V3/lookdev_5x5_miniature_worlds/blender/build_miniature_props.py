# Civitas 3 — Ansatz D: Miniature Botanical & Geological Props Generator
# Blender 5.3.1 headless script
# Builds 5 bespoke miniature-world GLBs (zero crude plastic cones!):
#   1. palm_tropical.glb       (curved ringed palm trunk + 9 arched pinnate fronds + coconuts)
#   2. jungle_canopy_tree.glb  (flared buttress trunk + broad multi-tier tropical umbrella canopy)
#   3. swamp_willow.glb        (gnarled wetland trunk + drooping willow-moss foliage boughs)
#   4. wheat_stalk_clump.glb   (9 graceful arched golden wheat stalks with plump grain ears)
#   5. glacier_ice_spire.glb   (faceted crystalline alpine glacier ice & frost rock)

import bpy
import bmesh
import math
import random
import os
from mathutils import Vector, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
os.makedirs(GLB_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_glb(filename):
    path = os.path.join(GLB_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format='GLB',
        use_selection=False,
        export_apply=True,
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_attributes=True,
    )
    print(f"[MiniProps] Exported {path}")


def make_mat(name, color, roughness=0.75, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    return mat


def add_curved_tube(bm, points, radii, segs=7, uv_layer=None, col_layer=None, color_fn=None):
    rings = []
    n_pts = len(points)
    for i, pt in enumerate(points):
        if i == 0:
            tangent = (points[1] - points[0]).normalized()
        elif i == n_pts - 1:
            tangent = (points[-1] - points[-2]).normalized()
        else:
            tangent = (points[i + 1] - points[i - 1]).normalized()
        up = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        side = tangent.cross(up).normalized()
        binorm = tangent.cross(side).normalized()
        r = radii[i]
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            offset = (side * math.cos(ang) + binorm * math.sin(ang)) * r
            ring.append(bm.verts.new(pt + offset))
        rings.append(ring)

    for i in range(n_pts - 1):
        r0, r1 = rings[i], rings[i + 1]
        v0 = i / max(n_pts - 1, 1)
        v1 = (i + 1) / max(n_pts - 1, 1)
        for s in range(segs):
            s_next = (s + 1) % segs
            f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
            f.smooth = True
            for loop in f.loops:
                if uv_layer:
                    u = s / segs
                    vv = v0 if loop.vert in r0 else v1
                    loop[uv_layer].uv = (u, vv)
                if col_layer and color_fn:
                    loop[col_layer] = color_fn(loop.vert.co, v0 if loop.vert in r0 else v1)
    # Cap top
    f_top = bm.faces.new(rings[-1])
    f_top.smooth = True
    if col_layer and color_fn:
        for loop in f_top.loops:
            loop[col_layer] = color_fn(loop.vert.co, 1.0)


# ---------------------------------------------------------------------------
# 1. Miniature Tropical Palm (height ~1.05 m)
# ---------------------------------------------------------------------------
def build_palm_tropical():
    clear_scene()
    rng = random.Random(401)

    # Curved ringed trunk
    bm_trunk = bmesh.new()
    uv_t = bm_trunk.loops.layers.uv.new("UVMap")
    col_t = bm_trunk.loops.layers.color.new("Col")

    pts = []
    rads = []
    steps = 11
    for i in range(steps):
        t = i / (steps - 1)
        # Graceful tropical lean
        x = 0.16 * math.sin(t * math.pi * 0.85) + 0.08 * t * t
        y = 0.05 * math.sin(t * math.pi)
        z = t * 0.92
        # Subtle coconut palm bark ring ridges
        ring_bump = 1.0 + 0.10 * math.sin(i * math.pi)
        r = (0.068 * (1.0 - 0.52 * t) + 0.012 * math.exp(-t * 6.0)) * ring_bump
        pts.append(Vector((x, y, z)))
        rads.append(r)

    add_curved_tube(
        bm_trunk, pts, rads, segs=8, uv_layer=uv_t, col_layer=col_t,
        color_fn=lambda co, t: (0.45 + 0.15 * t, 0.36 + 0.10 * t, 0.25 + 0.08 * t, 1.0)
    )

    # 3 tiny coconuts nestled under crown
    crown = pts[-1]
    for ci in range(3):
        ang = ci * 2.094 + 0.4
        c_pos = crown + Vector((math.cos(ang) * 0.055, math.sin(ang) * 0.055, -0.045))
        bmesh.ops.create_icosphere(bm_trunk, subdivisions=1, radius=0.036, matrix=Matrix.Translation(c_pos))

    m_trunk = bpy.data.meshes.new("PalmTrunkMesh")
    bm_trunk.to_mesh(m_trunk)
    bm_trunk.free()
    o_trunk = bpy.data.objects.new("palm_trunk", m_trunk)
    o_trunk.data.materials.append(make_mat("PalmBark", (0.38, 0.28, 0.19), roughness=0.86))
    bpy.context.collection.objects.link(o_trunk)

    # 9 Arched Pinnate Palm Fronds with feathered leaflet silhouette
    bm_fronds = bmesh.new()
    uv_f = bm_fronds.loops.layers.uv.new("UVMap")
    col_f = bm_fronds.loops.layers.color.new("Col")

    frond_configs = [
        # (angle_deg, length, arch_up, droop_down, tilt_roll)
        (0,   0.62, 0.22, 0.26,  0.08),
        (52,  0.58, 0.25, 0.22, -0.10),
        (106, 0.64, 0.20, 0.28,  0.06),
        (162, 0.56, 0.26, 0.20, -0.08),
        (216, 0.63, 0.21, 0.27,  0.10),
        (272, 0.59, 0.24, 0.24, -0.06),
        (320, 0.60, 0.22, 0.25,  0.05),
        # 2 upper younger fronds shooting higher
        (35,  0.44, 0.34, 0.10,  0.04),
        (205, 0.42, 0.32, 0.12, -0.05),
    ]

    for ang_deg, flen, arch_up, droop, roll in frond_configs:
        ang = math.radians(ang_deg + rng.uniform(-6, 6))
        dir_xy = Vector((math.cos(ang), math.sin(ang), 0.0))
        side_xy = Vector((-math.sin(ang), math.cos(ang), 0.0))
        segs = 8
        prev_l = prev_c = prev_r = None
        for si in range(segs + 1):
            t = si / segs
            # Graceful parabolic frond arch
            r_dist = t * flen
            z_off = arch_up * math.sin(t * math.pi * 0.78) - droop * (t * t)
            center = crown + dir_xy * r_dist + Vector((0, 0, z_off))
            # Pinnate width envelope with slight jagged leaflet notches
            width = flen * 0.26 * math.sin(t * math.pi) * (0.85 + 0.15 * math.sin(t * 20.0))
            v_droop = -0.045 * math.sin(t * math.pi)  # V-shaped frond cross-section
            v_c = bm_fronds.verts.new(center + Vector((0, 0, 0.015)))
            v_l = bm_fronds.verts.new(center + side_xy * width + Vector((0, 0, v_droop + roll * width)))
            v_r = bm_fronds.verts.new(center - side_xy * width + Vector((0, 0, v_droop - roll * width)))
            if prev_c is not None:
                for quad in [(prev_l, prev_c, v_c, v_l), (prev_c, prev_r, v_r, v_c)]:
                    f = bm_fronds.faces.new(quad)
                    f.smooth = True
                    for loop in f.loops:
                        # Vertex color: R=height/sunlit crown, G=tip brightness, B=wind outer weight
                        h_val = clamp(0.35 + 0.60 * t, 0.0, 1.0)
                        sun_val = clamp(0.45 + 0.50 * (1.0 - abs(t - 0.45)), 0.0, 1.0)
                        loop[col_f] = (h_val, sun_val, clamp(t, 0.0, 1.0), 1.0)
                        loop[uv_f].uv = (0.5, t)
            prev_l, prev_c, prev_r = v_l, v_c, v_r

    m_fronds = bpy.data.meshes.new("PalmFrondsMesh")
    bm_fronds.to_mesh(m_fronds)
    bm_fronds.free()
    o_fronds = bpy.data.objects.new("palm_fronds", m_fronds)
    o_fronds.data.materials.append(make_mat("PalmFrondMat", (0.20, 0.46, 0.14), roughness=0.68))
    bpy.context.collection.objects.link(o_fronds)

    export_glb("palm_tropical.glb")


# ---------------------------------------------------------------------------
# 2. Miniature Tropical Jungle Umbrella Tree (height ~1.0 m)
# ---------------------------------------------------------------------------
def build_jungle_canopy_tree():
    clear_scene()
    rng = random.Random(502)

    # Flared buttress trunk + 3 spreading upper limbs
    bm_t = bmesh.new()
    uv_t = bm_t.loops.layers.uv.new("UVMap")
    col_t = bm_t.loops.layers.color.new("Col")

    pts = [
        Vector((0.0, 0.0, 0.0)),
        Vector((0.02, 0.01, 0.22)),
        Vector((0.04, -0.02, 0.48)),
        Vector((0.02, -0.01, 0.72)),
    ]
    rads = [0.11, 0.068, 0.052, 0.036]
    add_curved_tube(bm_t, pts, rads, segs=7, uv_layer=uv_t, col_layer=col_t)

    # 3 spreading limbs
    limb_tips = []
    for li in range(3):
        ang = li * 2.094 + 0.35
        tip = Vector((math.cos(ang) * 0.28, math.sin(ang) * 0.28, 0.86 + rng.uniform(-0.04, 0.06)))
        mid = Vector((math.cos(ang) * 0.13, math.sin(ang) * 0.13, 0.72))
        add_curved_tube(bm_t, [pts[2], mid, tip], [0.038, 0.028, 0.018], segs=6, uv_layer=uv_t, col_layer=col_t)
        limb_tips.append(tip)

    m_t = bpy.data.meshes.new("JungleTrunkMesh")
    bm_t.to_mesh(m_t)
    bm_t.free()
    o_t = bpy.data.objects.new("jungle_trunk", m_t)
    o_t.data.materials.append(make_mat("JungleBark", (0.28, 0.22, 0.15), roughness=0.88))
    bpy.context.collection.objects.link(o_t)

    # Broad multi-tiered lush rainforest umbrella canopy billows (sculpted & organically ruffled)
    bm_c = bmesh.new()
    uv_c = bm_c.loops.layers.uv.new("UVMap")
    col_c = bm_c.loops.layers.color.new("Col")

    billows = [
        (Vector((0.0, 0.0, 0.94)),       Vector((0.46, 0.44, 0.22))),
        (limb_tips[0] + Vector((0, 0, 0.05)), Vector((0.36, 0.34, 0.19))),
        (limb_tips[1] + Vector((0, 0, 0.03)), Vector((0.35, 0.36, 0.18))),
        (limb_tips[2] + Vector((0, 0, 0.06)), Vector((0.34, 0.33, 0.19))),
        (Vector((0.12, -0.14, 0.78)),    Vector((0.28, 0.26, 0.16))),
    ]
    for center, scale in billows:
        ret = bmesh.ops.create_icosphere(bm_c, subdivisions=2, radius=1.0)
        for v in ret["verts"]:
            p = v.co
            # Organic leafy cluster ruffling
            ruffle = 1.0 + 0.16 * math.sin(p.x * 5.2 + p.y * 4.1) * math.cos(p.z * 4.8)
            v.co = Vector((p.x * scale.x * ruffle, p.y * scale.y * ruffle, p.z * scale.z * ruffle)) + center

    for f in bm_c.faces:
        f.smooth = True
        for loop in f.loops:
            co = loop.vert.co
            h_val = clamp((co.z - 0.62) / 0.56, 0.0, 1.0)
            r_out = clamp(math.hypot(co.x, co.y) / 0.62, 0.0, 1.0)
            loop[col_c] = (h_val, clamp(h_val * 0.8 + 0.2, 0.0, 1.0), r_out, 1.0)
            loop[uv_c].uv = (co.x * 1.5 + 0.5, co.y * 1.5 + 0.5)

    m_c = bpy.data.meshes.new("JungleCanopyMesh")
    bm_c.to_mesh(m_c)
    bm_c.free()
    o_c = bpy.data.objects.new("jungle_core", m_c)
    o_c.data.materials.append(make_mat("JungleCanopyMat", (0.10, 0.34, 0.12), roughness=0.78))
    bpy.context.collection.objects.link(o_c)

    export_glb("jungle_canopy_tree.glb")


# ---------------------------------------------------------------------------
# 3. Miniature Swamp Willow (gnarled wetland tree, height ~0.95 m)
# ---------------------------------------------------------------------------
def build_swamp_willow():
    clear_scene()
    bm_t = bmesh.new()
    uv_t = bm_t.loops.layers.uv.new("UVMap")
    col_t = bm_t.loops.layers.color.new("Col")

    pts = [
        Vector((0.0, 0.0, -0.05)),
        Vector((0.06, 0.03, 0.18)),
        Vector((0.12, -0.04, 0.42)),
        Vector((0.08, -0.06, 0.64)),
    ]
    rads = [0.10, 0.062, 0.048, 0.030]
    add_curved_tube(bm_t, pts, rads, segs=7, uv_layer=uv_t, col_layer=col_t)

    # Twisted swamp root knees
    for ri in range(3):
        ang = ri * 2.1 + 0.5
        r_pts = [
            Vector((math.cos(ang) * 0.05, math.sin(ang) * 0.05, 0.12)),
            Vector((math.cos(ang) * 0.16, math.sin(ang) * 0.16, 0.04)),
            Vector((math.cos(ang) * 0.24, math.sin(ang) * 0.24, -0.08)),
        ]
        add_curved_tube(bm_t, r_pts, [0.032, 0.024, 0.014], segs=5, uv_layer=uv_t, col_layer=col_t)

    m_t = bpy.data.meshes.new("SwampTrunkMesh")
    bm_t.to_mesh(m_t)
    bm_t.free()
    o_t = bpy.data.objects.new("swamp_trunk", m_t)
    o_t.data.materials.append(make_mat("SwampBark", (0.20, 0.19, 0.14), roughness=0.90))
    bpy.context.collection.objects.link(o_t)

    # Drooping mossy wetland boughs
    bm_c = bmesh.new()
    uv_c = bm_c.loops.layers.uv.new("UVMap")
    col_c = bm_c.loops.layers.color.new("Col")

    boughs = [
        (Vector((0.08, -0.05, 0.72)), Vector((0.34, 0.32, 0.24))),
        (Vector((-0.14, 0.10, 0.60)), Vector((0.24, 0.22, 0.28))),
        (Vector((0.24, 0.08, 0.58)),  Vector((0.25, 0.23, 0.30))),
        (Vector((0.06, -0.24, 0.56)), Vector((0.24, 0.22, 0.28))),
    ]
    for center, scale in boughs:
        ret = bmesh.ops.create_icosphere(bm_c, subdivisions=2, radius=1.0)
        for v in ret["verts"]:
            p = v.co
            droop = -0.14 * max(0.0, -p.z) * (1.0 + 0.35 * math.sin(p.x * 7.0 + p.y * 7.0))
            v.co = Vector((p.x * scale.x, p.y * scale.y, p.z * scale.z + droop)) + center

    for f in bm_c.faces:
        f.smooth = True
        for loop in f.loops:
            co = loop.vert.co
            h_val = clamp((co.z - 0.32) / 0.65, 0.0, 1.0)
            loop[col_c] = (h_val, h_val, clamp(math.hypot(co.x, co.y) / 0.45, 0.0, 1.0), 1.0)
            loop[uv_c].uv = (co.x * 1.5 + 0.5, co.y * 1.5 + 0.5)

    m_c = bpy.data.meshes.new("SwampCanopyMesh")
    bm_c.to_mesh(m_c)
    bm_c.free()
    o_c = bpy.data.objects.new("swamp_core", m_c)
    o_c.data.materials.append(make_mat("SwampFoliage", (0.14, 0.26, 0.16), roughness=0.82))
    bpy.context.collection.objects.link(o_c)

    export_glb("swamp_willow.glb")


# ---------------------------------------------------------------------------
# 4. Golden Wheat Stalk Clump (9 arched stalks + plump golden seed heads)
# ---------------------------------------------------------------------------
def build_wheat_stalk_clump():
    clear_scene()
    rng = random.Random(603)
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.new("UVMap")
    col_l = bm.loops.layers.color.new("Col")

    for si in range(9):
        ang = (si / 9.0) * 2.0 * math.pi + rng.uniform(-0.22, 0.22)
        base_r = rng.uniform(0.02, 0.13)
        bx, by = math.cos(ang) * base_r, math.sin(ang) * base_r
        lean = rng.uniform(0.06, 0.14)
        h = rng.uniform(0.34, 0.45)

        # Curved golden stalk + plump grain ear at top
        pts = [
            Vector((bx, by, 0.0)),
            Vector((bx + math.cos(ang) * lean * 0.25, by + math.sin(ang) * lean * 0.25, h * 0.45)),
            Vector((bx + math.cos(ang) * lean * 0.65, by + math.sin(ang) * lean * 0.65, h * 0.78)),
            Vector((bx + math.cos(ang) * lean * 0.95, by + math.sin(ang) * lean * 0.95, h * 0.94)),
            Vector((bx + math.cos(ang) * lean * 1.15, by + math.sin(ang) * lean * 1.15, h * 1.00)),
        ]
        # Thin stalk -> plump wheat ear -> pointed tip
        rads = [0.009, 0.007, 0.020, 0.022, 0.005]
        add_curved_tube(
            bm, pts, rads, segs=5, uv_layer=uv_l, col_layer=col_l,
            color_fn=lambda co, t: (
                0.76 + 0.22 * t,
                0.56 + 0.26 * t,
                0.16 + 0.14 * t,
                1.0
            )
        )

    m = bpy.data.meshes.new("WheatClumpMesh")
    bm.to_mesh(m)
    bm.free()
    o = bpy.data.objects.new("wheat_clump", m)
    o.data.materials.append(make_mat("GoldenWheatMat", (0.86, 0.68, 0.20), roughness=0.62))
    bpy.context.collection.objects.link(o)

    export_glb("wheat_stalk_clump.glb")


# ---------------------------------------------------------------------------
# 5. Alpine Glacier Ice Spire (faceted crystalline snow/ice formation)
# ---------------------------------------------------------------------------
def build_glacier_ice_spire():
    clear_scene()
    bm = bmesh.new()
    uv_l = bm.loops.layers.uv.new("UVMap")
    col_l = bm.loops.layers.color.new("Col")

    spires = [
        (Vector((0.0, 0.0, 0.0)),      0.42, 0.92, 0.0),
        (Vector((0.28, 0.16, -0.04)),  0.28, 0.62, 0.9),
        (Vector((-0.24, -0.18, -0.04)),0.30, 0.56, 2.1),
    ]
    for base, rad, h, rot in spires:
        segs = 6
        ring_bot = []
        ring_mid = []
        for s in range(segs):
            a = rot + 2.0 * math.pi * s / segs
            r_var = 0.85 + 0.25 * math.sin(s * 2.3 + rot)
            ring_bot.append(bm.verts.new(base + Vector((math.cos(a) * rad * r_var, math.sin(a) * rad * r_var, -0.08))))
            ring_mid.append(bm.verts.new(base + Vector((math.cos(a + 0.15) * rad * 0.55 * r_var, math.sin(a + 0.15) * rad * 0.55 * r_var, h * 0.58))))
        v_top = bm.verts.new(base + Vector((0.05 * math.cos(rot), 0.05 * math.sin(rot), h)))
        for s in range(segs):
            sn = (s + 1) % segs
            f1 = bm.faces.new((ring_bot[s], ring_bot[sn], ring_mid[sn], ring_mid[s]))
            f2 = bm.faces.new((ring_mid[s], ring_mid[sn], v_top))
            f1.smooth = False
            f2.smooth = False

    for f in bm.faces:
        for loop in f.loops:
            t = clamp(loop.vert.co.z / 0.92, 0.0, 1.0)
            loop[col_l] = (0.74 + 0.24 * t, 0.86 + 0.13 * t, 0.96 + 0.04 * t, 1.0)
            loop[uv_l].uv = (loop.vert.co.x + 0.5, loop.vert.co.z)

    m = bpy.data.meshes.new("GlacierSpireMesh")
    bm.to_mesh(m)
    bm.free()
    o = bpy.data.objects.new("glacier_spire", m)
    o.data.materials.append(make_mat("GlacierIceMat", (0.76, 0.90, 0.98), roughness=0.28))
    bpy.context.collection.objects.link(o)

    export_glb("glacier_ice_spire.glb")


if __name__ == "__main__":
    build_palm_tropical()
    build_jungle_canopy_tree()
    build_swamp_willow()
    build_wheat_stalk_clump()
    build_glacier_ice_spire()
    print("[MiniProps] All 5 miniature props exported successfully!")
