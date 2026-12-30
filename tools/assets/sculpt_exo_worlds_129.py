# Civitas Sprint B (#129) — Unique Exoplanet Worlds + Landable Europa & Titan Hero 3D Assets
# Blender 5.3.1 headless sculptor exporting 4 AuthoredOriginal GLB meshes to assets/glb/:
#   1. exo_giant_mushroom.glb  — Luminous bioluminescent-capped giant alien mushroom grove
#   2. exo_crystal_spire.glb   — Tall faceted amethyst/cyan crystalline pillar cluster
#   3. europa_cryo_geyser.glb  — Sculpted turquoise ice-fissure ridge & cryogeyser vent
#   4. titan_ice_crag.glb      — Jagged amber-lit water-ice rock crag for Titan
#
# Run headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python tools/assets/sculpt_exo_worlds_129.py

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(os.path.dirname(SCRIPT_DIR))
GODOT_DIR = os.path.join(REPO_ROOT, "src", "Civitas.Rendering.Godot")
GLB_DIR = os.path.join(GODOT_DIR, "assets", "glb")
os.makedirs(GLB_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_vcol_material(name, roughness=0.52, metallic=0.0, emission_strength=0.0, emission_color=None):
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
        if emission_color is not None:
            # Explicit tinted emissiveFactor so glTF never falls back to pure-white [1,1,1] washout
            bsdf.inputs["Emission Color"].default_value = (
                emission_color[0],
                emission_color[1],
                emission_color[2],
                1.0,
            )
        else:
            nt.links.new(vcol.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def paint_verts(bm, verts, col_layer, color_fn):
    vert_set = set(verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            for loop in f.loops:
                c = color_fn(loop.vert.co)
                loop[col_layer] = (
                    clamp(c[0], 0.0, 1.0),
                    clamp(c[1], 0.0, 1.0),
                    clamp(c[2], 0.0, 1.0),
                    1.0,
                )


def add_curved_tube(bm, points, radii, segs=8, cap_top=True, cap_bot=True):
    rings = []
    n = len(points)
    for i in range(n):
        p = Vector(points[i])
        if i == 0:
            tan = (Vector(points[1]) - p).normalized()
        elif i == n - 1:
            tan = (p - Vector(points[i - 1])).normalized()
        else:
            tan = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        up = Vector((0.0, 0.0, 1.0)) if abs(tan.z) < 0.92 else Vector((1.0, 0.0, 0.0))
        x_ax = up.cross(tan).normalized()
        y_ax = tan.cross(x_ax).normalized()
        ring = []
        r = radii[i]
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            ring.append(bm.verts.new(p + (x_ax * math.cos(ang) + y_ax * math.sin(ang)) * r))
        rings.append(ring)
    for i in range(n - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
    if cap_top:
        bm.faces.new(rings[-1])
    if cap_bot:
        bm.faces.new(list(reversed(rings[0])))
    return [v for r in rings for v in r]


def add_mushroom_cap(bm, center, radius, height, tilt=(0.0, 0.0, 0.0), segs=12, rings=5, seed=0):
    rng = random.Random(seed)
    rm = Euler(tilt, "XYZ").to_matrix()
    c = Vector(center)
    ring_verts = []

    # Under-gill rim + sculpted umbrella dome
    profile = [
        (0.28, -0.18),
        (0.72, -0.12),
        (1.04, 0.00),
        (0.92, 0.36),
        (0.56, 0.78),
    ]
    for r_frac, h_frac in profile[:rings]:
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            wobble = 1.0 + 0.08 * math.sin(ang * 3.0 + seed) + rng.uniform(-0.04, 0.04)
            rr = radius * r_frac * wobble
            zz = height * h_frac + 0.03 * radius * math.cos(ang * 4.0 + seed)
            local = Vector((math.cos(ang) * rr, math.sin(ang) * rr, zz))
            ring.append(bm.verts.new(c + rm @ local))
        ring_verts.append(ring)

    apex = bm.verts.new(c + rm @ Vector((0.0, 0.0, height * 1.02)))
    gill_c = bm.verts.new(c + rm @ Vector((0.0, 0.0, -height * 0.16)))

    for r_idx in range(len(ring_verts) - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((
                ring_verts[r_idx][s],
                ring_verts[r_idx][sn],
                ring_verts[r_idx + 1][sn],
                ring_verts[r_idx + 1][s],
            ))
    for s in range(segs):
        sn = (s + 1) % segs
        bm.faces.new((ring_verts[-1][s], ring_verts[-1][sn], apex))
        bm.faces.new((gill_c, ring_verts[0][sn], ring_verts[0][s]))

    return [v for r in ring_verts for v in r] + [apex, gill_c]


def add_icosphere(bm, center, radii, rot=(0.0, 0.0, 0.0), subdivs=1, jitter=0.0, seed=0):
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivs, radius=1.0)
    rng = random.Random(seed)
    rm = Euler(rot, "XYZ").to_matrix()
    for v in ret["verts"]:
        p = v.co.copy()
        j = 1.0 + (rng.uniform(-jitter, jitter) if jitter > 0.0 else 0.0)
        local = Vector((p.x * radii[0] * j, p.y * radii[1] * j, p.z * radii[2] * j))
        v.co = Vector(center) + rm @ local
    return ret["verts"]


def add_crystal_prism(bm, base_pos, radius, height, rot=(0.0, 0.0, 0.0), sides=6, taper=0.72):
    rm = Euler(rot, "XYZ").to_matrix()
    bp = Vector(base_pos)
    ring_b, ring_m = [], []
    for i in range(sides):
        ang = (i / float(sides)) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        ring_b.append(bm.verts.new(bp + rm @ Vector((ca * radius, sa * radius, 0.0))))
        ring_m.append(bm.verts.new(bp + rm @ Vector((ca * radius * taper, sa * radius * taper, height * 0.72))))
    apex = bm.verts.new(bp + rm @ Vector((0.0, 0.0, height)))
    base_c = bm.verts.new(bp)
    for i in range(sides):
        inext = (i + 1) % sides
        bm.faces.new((ring_b[i], ring_b[inext], ring_m[inext], ring_m[i]))
        bm.faces.new((ring_m[i], ring_m[inext], apex))
        bm.faces.new((base_c, ring_b[inext], ring_b[i]))
    return ring_b + ring_m + [apex, base_c]


def add_craggy_peak(bm, base_pos, rx, ry, height, rot=(0.0, 0.0, 0.0), segs=9, rings=5, seed=0):
    rng = random.Random(seed)
    rm = Euler(rot, "XYZ").to_matrix()
    bp = Vector(base_pos)
    ring_list = []
    for ri in range(rings):
        t = ri / float(rings - 1)
        scale = (1.0 - t * 0.82) ** 0.85
        z = height * t
        ring = []
        for s in range(segs):
            ang = (s / float(segs)) * math.tau
            ridge = 1.0 + 0.24 * math.cos(ang * 3.0 + seed * 0.7) + rng.uniform(-0.14, 0.14)
            x = math.cos(ang) * rx * scale * ridge + 0.14 * rx * math.sin(t * 2.4 + seed)
            y = math.sin(ang) * ry * scale * ridge + 0.12 * ry * math.cos(t * 2.1 + seed)
            ring.append(bm.verts.new(bp + rm @ Vector((x, y, z))))
        ring_list.append(ring)
    apex = bm.verts.new(bp + rm @ Vector((rng.uniform(-0.08, 0.08) * rx, rng.uniform(-0.08, 0.08) * ry, height * 1.06)))
    base_c = bm.verts.new(bp)
    for ri in range(rings - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((ring_list[ri][s], ring_list[ri][sn], ring_list[ri + 1][sn], ring_list[ri + 1][s]))
    for s in range(segs):
        sn = (s + 1) % segs
        bm.faces.new((ring_list[-1][s], ring_list[-1][sn], apex))
        bm.faces.new((base_c, ring_list[0][sn], ring_list[0][s]))
    return [v for r in ring_list for v in r] + [apex, base_c]


def finalize_and_export(bm, obj_name, mat, out_dir, filename, smooth=False):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv1 = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        f.smooth = smooth
        for loop in f.loops:
            v = loop.vert
            loop[uv1].uv = (clamp(v.co.x * 0.35 + 0.5, 0.0, 1.0), clamp(v.co.y * 0.35 + 0.5, 0.0, 1.0))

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
    print(f"[Sculpt129] {filename:<28} ({tris:4d} tris)")


# =============================================================================
# 1. GIANT BIOLUMINESCENT ALIEN MUSHROOM GROVE (exo_giant_mushroom.glb)
# =============================================================================
def build_exo_giant_mushroom():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Rooted mossy spore mound skirt (-0.15 m)
    mound_v = add_icosphere(bm, (0.0, 0.0, -0.04), (0.68, 0.64, 0.22), subdivs=2, jitter=0.14, seed=11)
    paint_verts(bm, mound_v, col, lambda p: (0.14, 0.26, 0.28) if p.z > 0.02 else (0.08, 0.14, 0.18))

    specs = [
        # Main giant mushroom
        {
            "stem": [(0.0, 0.0, -0.15), (0.04, -0.02, 0.42), (0.09, 0.03, 1.05), (0.04, 0.06, 1.58)],
            "radii": [0.22, 0.15, 0.12, 0.16],
            "cap_c": (0.04, 0.06, 1.62),
            "cap_r": 0.92,
            "cap_h": 0.56,
            "tilt": (0.08, -0.06, 0.15),
            "seed": 101,
        },
        # Medium companion mushroom
        {
            "stem": [(-0.34, 0.24, -0.15), (-0.42, 0.30, 0.36), (-0.48, 0.36, 0.92)],
            "radii": [0.15, 0.10, 0.12],
            "cap_c": (-0.49, 0.37, 0.96),
            "cap_r": 0.58,
            "cap_h": 0.38,
            "tilt": (0.18, 0.14, 0.4),
            "seed": 202,
        },
        # Smaller glowing sprout mushroom
        {
            "stem": [(0.36, -0.22, -0.15), (0.44, -0.28, 0.28), (0.50, -0.30, 0.64)],
            "radii": [0.12, 0.08, 0.09],
            "cap_c": (0.51, -0.31, 0.67),
            "cap_r": 0.42,
            "cap_h": 0.28,
            "tilt": (-0.16, -0.14, -0.3),
            "seed": 303,
        },
    ]

    for sp in specs:
        stem_v = add_curved_tube(bm, sp["stem"], sp["radii"], segs=9, cap_top=True, cap_bot=True)
        paint_verts(
            bm,
            stem_v,
            col,
            lambda p: (
                # Warm golden-cream stalks (linear space) with subtle luminous cyan collar below gills
                0.56 + 0.22 * clamp(p.z / 1.55, 0.0, 1.0) - 0.30 * clamp((p.z - 1.32) / 0.32, 0.0, 1.0),
                0.42 + 0.22 * clamp(p.z / 1.55, 0.0, 1.0) + 0.14 * clamp((p.z - 1.32) / 0.32, 0.0, 1.0),
                0.24 + 0.18 * clamp(p.z / 1.55, 0.0, 1.0) + 0.38 * clamp((p.z - 1.32) / 0.32, 0.0, 1.0),
            ),
        )
        cap_c = Vector(sp["cap_c"])
        cap_r = sp["cap_r"]
        cap_v = add_mushroom_cap(bm, cap_c, cap_r, sp["cap_h"], sp["tilt"], segs=12, rings=5, seed=sp["seed"])

        def cap_color(p, cc=cap_c, cr=cap_r, ch=sp["cap_h"]):
            dz = p.z - cc.z
            rad = math.hypot(p.x - cc.x, p.y - cc.y) / max(cr, 0.1)
            if dz < -0.02:
                # Vivid luminous cyan-teal bioluminescent under-gills!
                return (0.01, 0.62, 0.72)
            # Deep saturated royal violet-magenta crown fading to vivid luminous cyan-teal rim!
            h_t = clamp(dz / max(ch, 0.1), 0.0, 1.0)
            crown = clamp(h_t * 0.68 + (1.0 - rad) * 0.48, 0.0, 1.0)
            if crown > 0.36:
                u = clamp((crown - 0.36) / 0.64, 0.0, 1.0)
                # Vibrant orchid-magenta mid-dome -> rich royal violet-magenta crown
                return (
                    0.66 * (1.0 - u) + 0.38 * u,
                    0.05 * (1.0 - u) + 0.03 * u,
                    0.56 * (1.0 - u) + 0.72 * u,
                )
            u = clamp(crown / 0.36, 0.0, 1.0)
            # Luminous cyan-teal rim blending into vibrant orchid-magenta
            return (
                0.04 * (1.0 - u) + 0.66 * u,
                0.76 * (1.0 - u) + 0.05 * u,
                0.86 * (1.0 - u) + 0.56 * u,
            )

        paint_verts(bm, cap_v, col, cap_color)

        # Glowing electric cyan-aqua bioluminescent spore spots popping on the rich violet-magenta cap
        rng = random.Random(sp["seed"] + 55)
        for _ in range(6):
            ang = rng.uniform(0.0, math.tau)
            rr = cap_r * rng.uniform(0.22, 0.70)
            sx = cap_c.x + math.cos(ang) * rr
            sy = cap_c.y + math.sin(ang) * rr
            sz = cap_c.z + sp["cap_h"] * clamp(1.0 - (rr / cap_r) * 0.78, 0.22, 0.92)
            spot_v = add_icosphere(bm, (sx, sy, sz), (cap_r * 0.125, cap_r * 0.125, cap_r * 0.070), subdivs=1, seed=sp["seed"])
            paint_verts(bm, spot_v, col, lambda _p: (0.08, 0.96, 1.00))

    mat = make_vcol_material(
        "ExoGiantMushroomMat",
        roughness=0.42,
        metallic=0.0,
        emission_strength=0.14,
        emission_color=(0.34, 0.10, 0.58),
    )
    finalize_and_export(bm, "ExoGiantMushroom", mat, GLB_DIR, "exo_giant_mushroom.glb", smooth=True)


# =============================================================================
# 2. FACETED AMETHYST / CYAN CRYSTAL SPIRE CLUSTER (exo_crystal_spire.glb)
# =============================================================================
def build_exo_crystal_spire():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Dark basaltic mineral plinth skirt (-0.15 m)
    base_v = add_icosphere(bm, (0.0, 0.0, -0.02), (0.64, 0.58, 0.24), subdivs=1, jitter=0.18, seed=41)
    paint_verts(bm, base_v, col, lambda p: (0.16, 0.14, 0.24) if p.z > 0.0 else (0.09, 0.08, 0.15))

    spires = [
        # Central hero spire
        ((0.0, 0.0, -0.15), 0.28, 2.35, (0.05, -0.04, 0.2), 6, 0.64, (0.36, 0.18, 0.74), (0.48, 0.94, 1.00)),
        # Secondary amethyst spire
        ((0.28, 0.14, -0.14), 0.20, 1.62, (0.18, 0.22, 0.9), 6, 0.68, (0.48, 0.16, 0.78), (0.86, 0.58, 1.00)),
        # Cyan flanking spire
        ((-0.26, 0.18, -0.14), 0.19, 1.48, (-0.22, 0.16, 1.6), 5, 0.70, (0.14, 0.42, 0.76), (0.56, 0.98, 0.98)),
        # Front-left shard
        ((-0.18, -0.26, -0.14), 0.16, 1.12, (-0.26, -0.22, 2.4), 5, 0.68, (0.42, 0.20, 0.76), (0.78, 0.72, 1.00)),
        # Back-right shard
        ((0.20, -0.24, -0.14), 0.14, 0.96, (0.28, -0.24, 3.1), 5, 0.72, (0.18, 0.50, 0.80), (0.64, 1.00, 0.96)),
    ]

    for bp, rad, h, rot, sides, taper, c_bot, c_top in spires:
        sv = add_crystal_prism(bm, bp, rad, h, rot, sides=sides, taper=taper)
        paint_verts(
            bm,
            sv,
            col,
            lambda p, cb=c_bot, ct=c_top, hh=h: (
                cb[0] * (1.0 - clamp(p.z / hh, 0.0, 1.0)) + ct[0] * clamp(p.z / hh, 0.0, 1.0),
                cb[1] * (1.0 - clamp(p.z / hh, 0.0, 1.0)) + ct[1] * clamp(p.z / hh, 0.0, 1.0),
                cb[2] * (1.0 - clamp(p.z / hh, 0.0, 1.0)) + ct[2] * clamp(p.z / hh, 0.0, 1.0),
            ),
        )

    mat = make_vcol_material("ExoCrystalSpireMat", roughness=0.18, metallic=0.16, emission_strength=0.22)
    finalize_and_export(bm, "ExoCrystalSpire", mat, GLB_DIR, "exo_crystal_spire.glb", smooth=False)


# =============================================================================
# 3. EUROPA TURQUOISE ICE-FISSURE & CRYOGEYSER VENT (europa_cryo_geyser.glb)
# =============================================================================
def build_europa_cryo_geyser():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Fractured ice-crust ridge base with reddish-ochre Europa mineral lineae (-0.15 m skirt)
    ridge_a = add_craggy_peak(bm, (-0.36, 0.08, -0.15), 0.56, 0.36, 0.72, (0.04, 0.06, 0.25), segs=8, rings=4, seed=71)
    ridge_b = add_craggy_peak(bm, (0.38, -0.06, -0.15), 0.52, 0.34, 0.66, (-0.05, -0.04, 2.85), segs=8, rings=4, seed=72)

    def europa_ridge_col(p):
        t = clamp((p.z + 0.15) / 0.80, 0.0, 1.0)
        # Reddish-brown hydrated salt lineae in low fractures -> crisp cyan-white ice at ridge crests!
        if t < 0.34:
            return (0.58, 0.34, 0.26)
        u = clamp((t - 0.34) / 0.66, 0.0, 1.0)
        return (
            0.52 * (1.0 - u) + 0.84 * u,
            0.78 * (1.0 - u) + 0.96 * u,
            0.90 * (1.0 - u) + 1.00 * u,
        )

    paint_verts(bm, ridge_a + ridge_b, col, europa_ridge_col)

    # Central cryogeyser ice vent chimney (hollowed rim feel via flared top ring)
    vent_pts = [(0.0, 0.0, -0.15), (0.01, 0.0, 0.34), (-0.01, 0.01, 0.78), (0.0, 0.0, 1.08)]
    vent_r = [0.46, 0.32, 0.22, 0.27]
    vent_v = add_curved_tube(bm, vent_pts, vent_r, segs=10, cap_top=True, cap_bot=True)
    paint_verts(
        bm,
        vent_v,
        col,
        lambda p: (
            0.44 + 0.44 * clamp(p.z / 1.08, 0.0, 1.0),
            0.78 + 0.20 * clamp(p.z / 1.08, 0.0, 1.0),
            0.94 + 0.06 * clamp(p.z / 1.08, 0.0, 1.0),
        ),
    )

    # Flanking sharp turquoise ice crystal shards around the cryogeyser fissure
    shards = [
        ((0.26, 0.24, -0.10), 0.14, 1.05, (0.24, -0.18, 0.5)),
        ((-0.28, -0.22, -0.10), 0.13, 0.92, (-0.26, 0.20, 2.2)),
        ((0.12, -0.32, -0.10), 0.11, 0.78, (0.28, 0.14, 4.1)),
    ]
    for bp, rad, h, rot in shards:
        sh_v = add_crystal_prism(bm, bp, rad, h, rot, sides=5, taper=0.58)
        paint_verts(
            bm,
            sh_v,
            col,
            lambda p, hh=h: (
                0.50 + 0.42 * clamp(p.z / hh, 0.0, 1.0),
                0.84 + 0.14 * clamp(p.z / hh, 0.0, 1.0),
                0.96 + 0.04 * clamp(p.z / hh, 0.0, 1.0),
            ),
        )

    mat = make_vcol_material("EuropaCryoGeyserMat", roughness=0.22, metallic=0.04, emission_strength=0.14)
    finalize_and_export(bm, "EuropaCryoGeyser", mat, GLB_DIR, "europa_cryo_geyser.glb", smooth=False)


# =============================================================================
# 4. TITAN AMBER-LIT WATER-ICE CRAG (titan_ice_crag.glb)
# =============================================================================
def build_titan_ice_crag():
    reset_scene()
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Color")

    # Sculpted jagged hydrocarbon-coated water-ice rock crag massif (-0.15 m skirt)
    main_v = add_craggy_peak(bm, (0.0, 0.0, -0.15), 0.62, 0.52, 1.78, (0.04, -0.05, 0.35), segs=9, rings=5, seed=91)
    side_a = add_craggy_peak(bm, (-0.42, 0.18, -0.15), 0.44, 0.36, 1.18, (-0.10, 0.12, 1.75), segs=8, rings=4, seed=92)
    side_b = add_craggy_peak(bm, (0.40, -0.20, -0.15), 0.40, 0.34, 0.96, (0.12, -0.10, 3.20), segs=8, rings=4, seed=93)

    # Low amber hydrocarbon-silt talus boulders at the base
    b1 = add_icosphere(bm, (-0.54, -0.24, 0.06), (0.24, 0.20, 0.16), subdivs=1, jitter=0.22, seed=94)
    b2 = add_icosphere(bm, (0.48, 0.26, 0.08), (0.22, 0.18, 0.15), subdivs=1, jitter=0.22, seed=95)

    def titan_crag_col(p):
        t = clamp((p.z + 0.15) / 1.95, 0.0, 1.0)
        # Deep burnt-umber hydrocarbon base -> warm golden-amber mid-facets -> sunlit honey-ochre water-ice crest!
        if t < 0.42:
            u = t / 0.42
            return (
                0.26 * (1.0 - u) + 0.58 * u,
                0.15 * (1.0 - u) + 0.34 * u,
                0.08 * (1.0 - u) + 0.12 * u,
            )
        u = (t - 0.42) / 0.58
        return (
            0.58 * (1.0 - u) + 0.94 * u,
            0.34 * (1.0 - u) + 0.68 * u,
            0.12 * (1.0 - u) + 0.28 * u,
        )

    paint_verts(bm, main_v + side_a + side_b + b1 + b2, col, titan_crag_col)

    mat = make_vcol_material("TitanIceCragMat", roughness=0.46, metallic=0.06, emission_strength=0.0)
    finalize_and_export(bm, "TitanIceCrag", mat, GLB_DIR, "titan_ice_crag.glb", smooth=False)


if __name__ == "__main__":
    build_exo_giant_mushroom()
    build_exo_crystal_spire()
    build_europa_cryo_geyser()
    build_titan_ice_crag()
    print("[Sculpt129] All 4 Sprint B Exoplanet/Europa/Titan GLB assets sculpted successfully!")
