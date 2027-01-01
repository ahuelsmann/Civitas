# Civitas 3 — Wave A: Storybook Watercolor Diorama Biome & Landmark Factory v3.0 (Blender 5.3.1)
# Builds 12 unmistakable, high-craft 3D diorama .glb models to surpass Civ 7 & Humankind 2:
#   1. biome_cypress_tuscan.glb      - Slender Tuscan Mediterranean Cypress
#   2. biome_olive_tree.glb          - Gnarled Silver-Sage Olive Tree
#   3. biome_baobab_tree.glb         - Iconic Bottle-Trunk African Baobab
#   4. biome_palm_curved.glb         - Arched Lush Tropical / Date Palm with Coconuts
#   5. biome_cactus_saguaro.glb      - Sculpted Desert Saguaro Cactus with Blossoms
#   6. biome_sandstone_arch.glb      - Terracotta Natural Sandstone Arch (Utah / Sahara / Uluru)
#   7. biome_waterfall_cliff.glb     - Mossy Granite Cliff with Cascading Turquoise Waterfall
#   8. biome_iceberg_sculpted.glb    - Crystalline Multi-Peak Arctic Iceberg
#   9. biome_coral_reef_submerged.glb- Vibrant Underwater Coral Reef Cluster
#  10. biome_volcano_layered.glb     - Stratified Basalt Volcano with Glowing Lava Caldera
#  11. biome_alpine_crag_b.glb       - Asymmetric Twin-Peak Warm Granite Alpine Massif B
#  12. biome_oasis_pool.glb          - Glowing Turquoise Desert Oasis Pool with Palms & Grass

import bpy
import bmesh
import math
import random
import os
from mathutils import Vector, Euler

GLB_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-issue-115-4x-graphics-framework\src\Civitas.Rendering.Godot\assets\glb"
os.makedirs(GLB_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, rough=0.72, metal=0.0, emit_col=None, emit_str=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        if emit_col and emit_str > 0.0:
            bsdf.inputs["Emission Color"].default_value = (*emit_col, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emit_str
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


def add_curved_tube(name, pts, radii, mat, sides=8):
    bm = bmesh.new()
    rings = []
    for idx, (pt, rad) in enumerate(zip(pts, radii)):
        p = Vector(pt)
        if idx < len(pts) - 1:
            t = (Vector(pts[idx + 1]) - p).normalized()
        else:
            t = (p - Vector(pts[idx - 1])).normalized()
        up = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
        u = t.cross(up).normalized()
        v = t.cross(u).normalized()
        ring = []
        for s in range(sides):
            ang = s * math.tau / sides
            vpos = p + (u * math.cos(ang) + v * math.sin(ang)) * rad
            ring.append(bm.verts.new(vpos))
        rings.append(ring)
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


def add_puff(name, loc, scale, mat, seed=1, jag=0.14, subsurf=1):
    rng = random.Random(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    for v in obj.data.vertices:
        n = 1.0 + rng.uniform(-jag, jag)
        v.co.x *= scale[0] * n
        v.co.y *= scale[1] * n
        v.co.z *= scale[2] * (0.78 if v.co.z < 0 else n)
    obj.data.materials.append(mat)
    smooth_obj(obj, subsurf)
    return obj


def export_glb(filename):
    path = os.path.join(GLB_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format='GLB',
        export_apply=True,
        export_materials='EXPORT',
    )
    print(f"[WaveA] Exported {filename} ({os.path.getsize(path) // 1024} KB)")


# 1. Tuscan Cypress (Italy, Greece, Provence, Spain)
def build_cypress():
    clear_scene()
    m_bark = make_mat("BarkCypress", (0.28, 0.18, 0.12), rough=0.88)
    m_dark = make_mat("CypressDeep", (0.07, 0.20, 0.11), rough=0.78)
    m_mid = make_mat("CypressMid", (0.12, 0.30, 0.14), rough=0.74)
    m_tip = make_mat("CypressTip", (0.22, 0.42, 0.18), rough=0.72)
    add_curved_tube("Trunk", [(0, 0, -0.08), (0.02, 0, 0.45), (0, 0.01, 0.85)], [0.10, 0.07, 0.04], m_bark, 7)
    tiers = [
        ((0, 0, 0.62), (0.32, 0.32, 0.42), m_dark, 11),
        ((0.03, -0.02, 1.02), (0.29, 0.28, 0.44), m_mid, 12),
        ((-0.02, 0.02, 1.44), (0.23, 0.23, 0.42), m_mid, 13),
        ((0.01, 0.01, 1.84), (0.16, 0.16, 0.38), m_tip, 14),
        ((0.0, 0.0, 2.20), (0.09, 0.09, 0.28), m_tip, 15),
    ]
    for idx, (loc, sc, mat, sd) in enumerate(tiers):
        add_puff(f"Foliage_{idx}", loc, sc, mat, seed=sd, jag=0.16, subsurf=1)
    export_glb("biome_cypress_tuscan.glb")


# 2. Gnarled Mediterranean Olive Tree
def build_olive():
    clear_scene()
    m_bark = make_mat("OliveBark", (0.38, 0.33, 0.27), rough=0.90)
    m_sage = make_mat("OliveSage", (0.34, 0.44, 0.26), rough=0.76)
    m_silv = make_mat("OliveSilver", (0.48, 0.56, 0.36), rough=0.72)
    add_curved_tube("Trunk", [(0, 0, -0.08), (0.08, 0.04, 0.35), (-0.04, 0.06, 0.72)], [0.18, 0.14, 0.10], m_bark, 8)
    add_curved_tube("BranchA", [(-0.02, 0.04, 0.58), (-0.34, 0.18, 0.92)], [0.09, 0.05], m_bark, 6)
    add_curved_tube("BranchB", [(0.02, 0.02, 0.62), (0.36, -0.14, 0.96)], [0.08, 0.05], m_bark, 6)
    blobs = [
        ((-0.38, 0.18, 1.04), (0.46, 0.42, 0.32), m_sage, 21),
        ((0.38, -0.12, 1.08), (0.44, 0.40, 0.30), m_silv, 22),
        ((0.02, 0.26, 1.18), (0.48, 0.42, 0.34), m_silv, 23),
        ((0.0, -0.24, 1.10), (0.42, 0.38, 0.30), m_sage, 24),
        ((0.0, 0.02, 1.32), (0.40, 0.38, 0.28), m_silv, 25),
    ]
    for i, (loc, sc, mat, sd) in enumerate(blobs):
        add_puff(f"Canopy_{i}", loc, sc, mat, seed=sd, jag=0.15)
    export_glb("biome_olive_tree.glb")


# 3. Iconic African Baobab Tree
def build_baobab():
    clear_scene()
    m_bark = make_mat("BaobabBark", (0.48, 0.36, 0.27), rough=0.88)
    m_leaf1 = make_mat("BaobabLeaf1", (0.24, 0.42, 0.14), rough=0.74)
    m_leaf2 = make_mat("BaobabLeaf2", (0.42, 0.56, 0.18), rough=0.72)
    add_curved_tube("BottleTrunk", [(0, 0, -0.10), (0.04, 0.02, 0.45), (0.02, -0.02, 0.98), (0, 0, 1.38)], [0.46, 0.42, 0.34, 0.26], m_bark, 10)
    branches = [
        [(0, 0, 1.28), (-0.52, 0.22, 1.62), (-0.82, 0.34, 1.72)],
        [(0, 0, 1.28), (0.54, 0.18, 1.60), (0.86, 0.24, 1.70)],
        [(0, 0, 1.30), (0.12, -0.54, 1.64), (0.18, -0.84, 1.74)],
        [(0, 0, 1.30), (-0.18, 0.52, 1.66), (-0.24, 0.80, 1.76)],
        [(0, 0, 1.32), (0.04, 0.04, 1.82)],
    ]
    for i, pts in enumerate(branches):
        add_curved_tube(f"Limb_{i}", pts, [0.14, 0.09, 0.05][:len(pts)], m_bark, 6)
        end = pts[-1]
        add_puff(f"Crown_{i}", (end[0], end[1], end[2] + 0.12), (0.52, 0.48, 0.22), m_leaf2 if i % 2 == 0 else m_leaf1, seed=30 + i, jag=0.14)
    export_glb("biome_baobab_tree.glb")


# 4. Arched Lush Tropical / Date Palm with Coconuts
def build_palm_curved():
    clear_scene()
    m_trunk = make_mat("PalmTrunk", (0.48, 0.34, 0.20), rough=0.86)
    m_frond = make_mat("PalmFrond", (0.18, 0.50, 0.18), rough=0.68)
    m_frond2 = make_mat("PalmFrondSun", (0.34, 0.64, 0.22), rough=0.66)
    m_coco = make_mat("Coconut", (0.34, 0.20, 0.10), rough=0.60)
    trunk_pts = [(0, 0, -0.10), (0.12, 0.04, 0.45), (0.30, 0.08, 1.05), (0.42, 0.10, 1.68), (0.46, 0.10, 2.15)]
    add_curved_tube("Trunk", trunk_pts, [0.16, 0.13, 0.11, 0.09, 0.07], m_trunk, 8)
    top = Vector(trunk_pts[-1])
    for i in range(9):
        ang = i * math.tau / 9.0 + (0.2 if i % 2 else 0.0)
        dx, dy = math.cos(ang), math.sin(ang)
        z_lift = 0.28 if i % 2 == 0 else 0.12
        f_pts = [
            top,
            top + Vector((dx * 0.38, dy * 0.38, z_lift)),
            top + Vector((dx * 0.82, dy * 0.82, z_lift - 0.16)),
            top + Vector((dx * 1.18, dy * 1.18, z_lift - 0.52)),
        ]
        add_curved_tube(f"Frond_{i}", f_pts, [0.06, 0.15, 0.11, 0.02], m_frond2 if i % 2 == 0 else m_frond, 5)
    for c in range(3):
        ang = c * math.tau / 3.0
        add_puff(f"Coco_{c}", (top.x + math.cos(ang) * 0.10, top.y + math.sin(ang) * 0.10, top.z - 0.08), (0.08, 0.08, 0.09), m_coco, seed=40 + c, jag=0.05, subsurf=0)
    export_glb("biome_palm_curved.glb")


# 5. Sculpted Desert Saguaro Cactus with Blossoms
def build_cactus():
    clear_scene()
    m_cac = make_mat("CactusGreen", (0.22, 0.48, 0.22), rough=0.72)
    m_flw = make_mat("CactusBloom", (0.96, 0.32, 0.24), rough=0.50, emit_col=(0.96, 0.32, 0.24), emit_str=0.15)
    add_curved_tube("MainStem", [(0, 0, -0.08), (0, 0, 0.70), (0, 0, 1.55), (0, 0, 1.85)], [0.18, 0.19, 0.17, 0.11], m_cac, 10)
    add_curved_tube("ArmL", [(0, 0, 0.68), (-0.42, 0.05, 0.76), (-0.48, 0.05, 1.32), (-0.48, 0.05, 1.50)], [0.12, 0.13, 0.12, 0.08], m_cac, 8)
    add_curved_tube("ArmR", [(0, 0, 0.88), (0.38, -0.04, 0.96), (0.44, -0.04, 1.44), (0.44, -0.04, 1.60)], [0.11, 0.12, 0.11, 0.07], m_cac, 8)
    add_puff("BloomTop", (0, 0, 1.90), (0.09, 0.09, 0.08), m_flw, seed=51, jag=0.10, subsurf=0)
    add_puff("BloomL", (-0.48, 0.05, 1.54), (0.07, 0.07, 0.06), m_flw, seed=52, jag=0.10, subsurf=0)
    export_glb("biome_cactus_saguaro.glb")


# 6. Terracotta Natural Sandstone Arch (Utah / Sahara / Uluru)
def build_sandstone_arch():
    clear_scene()
    m_red = make_mat("SandstoneRed", (0.74, 0.36, 0.19), rough=0.86)
    m_och = make_mat("SandstoneOchre", (0.86, 0.56, 0.30), rough=0.84)
    arch_pts = [
        (-1.15, 0.0, -0.10), (-1.05, 0.05, 0.55), (-0.72, 0.08, 1.15),
        (0.0, 0.04, 1.42), (0.74, -0.06, 1.12), (1.08, -0.04, 0.52), (1.18, 0.0, -0.10)
    ]
    add_curved_tube("Arch", arch_pts, [0.44, 0.34, 0.28, 0.24, 0.28, 0.36, 0.46], m_red, 9)
    add_puff("BaseL", (-1.15, 0.0, 0.12), (0.68, 0.55, 0.34), m_och, seed=61, jag=0.18)
    add_puff("BaseR", (1.16, 0.0, 0.12), (0.72, 0.58, 0.36), m_och, seed=62, jag=0.18)
    add_puff("CapRock", (0.12, 0.06, 1.48), (0.48, 0.30, 0.18), m_och, seed=63, jag=0.16)
    export_glb("biome_sandstone_arch.glb")


# 7. Mossy Granite Cliff with Cascading Turquoise Waterfall
def build_waterfall_cliff():
    clear_scene()
    m_rock = make_mat("CliffGranite", (0.42, 0.38, 0.34), rough=0.88)
    m_moss = make_mat("CliffMoss", (0.18, 0.44, 0.16), rough=0.80)
    m_water = make_mat("WaterfallTurq", (0.36, 0.84, 0.92), rough=0.18, emit_col=(0.30, 0.78, 0.88), emit_str=0.28)
    m_foam = make_mat("WaterfallFoam", (0.94, 0.98, 1.00), rough=0.35, emit_col=(0.88, 0.96, 1.00), emit_str=0.32)
    add_puff("CliffL", (-0.65, -0.25, 0.78), (0.75, 0.68, 0.95), m_rock, seed=71, jag=0.22)
    add_puff("CliffR", (0.68, -0.20, 0.72), (0.72, 0.64, 0.88), m_rock, seed=72, jag=0.22)
    add_puff("CliffBack", (0.0, -0.45, 0.95), (0.92, 0.58, 1.05), m_rock, seed=73, jag=0.18)
    add_puff("MossTop", (0.0, -0.35, 1.62), (0.85, 0.48, 0.22), m_moss, seed=74, jag=0.14)
    # Cascading waterfall ribbon
    add_curved_tube("Cascade", [(0, -0.15, 1.52), (0, 0.18, 1.38), (0, 0.36, 0.80), (0, 0.44, 0.10)], [0.22, 0.26, 0.30, 0.36], m_water, 8)
    add_puff("SplashPool", (0.0, 0.58, 0.06), (0.76, 0.52, 0.12), m_water, seed=75, jag=0.10)
    add_puff("FoamCloud", (0.0, 0.46, 0.16), (0.48, 0.34, 0.18), m_foam, seed=76, jag=0.16)
    export_glb("biome_waterfall_cliff.glb")


# 8. Crystalline Multi-Peak Arctic Iceberg
def build_iceberg():
    clear_scene()
    m_ice = make_mat("IceWhite", (0.88, 0.95, 1.00), rough=0.26)
    m_turq = make_mat("IceTurq", (0.44, 0.82, 0.94), rough=0.22, emit_col=(0.24, 0.62, 0.82), emit_str=0.12)
    add_puff("BaseShelf", (0, 0, 0.08), (1.35, 1.05, 0.22), m_turq, seed=81, jag=0.20, subsurf=0)
    add_puff("PeakMain", (-0.18, 0.08, 0.68), (0.62, 0.52, 0.82), m_ice, seed=82, jag=0.26, subsurf=0)
    add_puff("PeakSide", (0.46, -0.18, 0.44), (0.48, 0.42, 0.54), m_ice, seed=83, jag=0.24, subsurf=0)
    export_glb("biome_iceberg_sculpted.glb")


# 9. Vibrant Underwater Coral Reef Cluster
def build_coral_reef():
    clear_scene()
    m_turq = make_mat("ReefTurq", (0.14, 0.72, 0.68), rough=0.55, emit_col=(0.10, 0.58, 0.56), emit_str=0.22)
    m_pink = make_mat("ReefCoral", (0.94, 0.42, 0.48), rough=0.58, emit_col=(0.88, 0.36, 0.42), emit_str=0.18)
    m_gold = make_mat("ReefAmber", (0.94, 0.72, 0.26), rough=0.58, emit_col=(0.86, 0.62, 0.20), emit_str=0.16)
    add_puff("ReefMound", (0, 0, 0.04), (1.30, 1.10, 0.16), m_turq, seed=91, jag=0.22)
    for i in range(6):
        ang = i * math.tau / 6.0
        add_puff(f"Coral_{i}", (math.cos(ang) * 0.62, math.sin(ang) * 0.52, 0.16), (0.28, 0.26, 0.22), m_pink if i % 2 == 0 else m_gold, seed=92 + i, jag=0.24)
    export_glb("biome_coral_reef_submerged.glb")


# 10. Stratified Basalt Volcano with Glowing Lava Caldera
def build_volcano_layered():
    clear_scene()
    m_basalt = make_mat("VolcanoBasalt", (0.16, 0.14, 0.15), rough=0.90)
    m_ash = make_mat("VolcanoAsh", (0.26, 0.22, 0.21), rough=0.88)
    m_lava = make_mat("VolcanoLava", (1.00, 0.32, 0.04), rough=0.35, emit_col=(1.00, 0.34, 0.04), emit_str=2.6)
    bm = bmesh.new()
    segs = 18
    rings = [
        (1.65, -0.10, 0.14), (1.28, 0.38, 0.12), (0.92, 0.88, 0.10),
        (0.58, 1.38, 0.08), (0.38, 1.72, 0.05), (0.22, 1.48, 0.03)
    ]
    rng = random.Random(101)
    v_rings = []
    for r, z, jg in rings:
        ring = []
        for s in range(segs):
            ang = s * math.tau / segs
            rr = r * (1.0 + rng.uniform(-jg, jg))
            ring.append(bm.verts.new((math.cos(ang) * rr, math.sin(ang) * rr, z)))
        v_rings.append(ring)
    for i in range(len(v_rings) - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new([v_rings[i][s], v_rings[i][sn], v_rings[i + 1][sn], v_rings[i + 1][s]])
    mesh = bpy.data.meshes.new("VolcanoCone")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("VolcanoCone", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(m_basalt)
    smooth_obj(obj, 1)
    add_puff("LavaPool", (0, 0, 1.54), (0.30, 0.30, 0.08), m_lava, seed=102, jag=0.06, subsurf=0)
    # 2 glowing magma veins cascading down the slopes
    add_curved_tube("LavaVein1", [(0.24, 0.05, 1.66), (0.52, 0.18, 1.15), (0.88, 0.32, 0.52)], [0.06, 0.05, 0.04], m_lava, 5)
    add_curved_tube("LavaVein2", [(-0.20, -0.14, 1.64), (-0.48, -0.34, 1.08), (-0.82, -0.50, 0.48)], [0.05, 0.04, 0.03], m_lava, 5)
    # Secondary rocky shoulder
    add_puff("Shoulder", (0.95, -0.45, 0.42), (0.68, 0.58, 0.52), m_ash, seed=103, jag=0.22)
    export_glb("biome_volcano_layered.glb")


# 11. Asymmetric Twin-Peak Warm Granite Alpine Massif B
def build_alpine_crag_b():
    clear_scene()
    m_granite = make_mat("AlpineWarmGranite", (0.44, 0.38, 0.32), rough=0.86)
    m_snow = make_mat("AlpineSnowCap", (0.94, 0.96, 1.00), rough=0.45)
    add_puff("CragMain", (-0.25, 0.05, 0.92), (0.88, 0.72, 1.28), m_granite, seed=111, jag=0.28, subsurf=0)
    add_puff("CragTwin", (0.58, -0.16, 0.72), (0.72, 0.62, 0.98), m_granite, seed=112, jag=0.26, subsurf=0)
    add_puff("SnowCap1", (-0.25, 0.05, 1.82), (0.44, 0.38, 0.38), m_snow, seed=113, jag=0.18, subsurf=1)
    add_puff("SnowCap2", (0.58, -0.16, 1.38), (0.34, 0.30, 0.30), m_snow, seed=114, jag=0.18, subsurf=1)
    export_glb("biome_alpine_crag_b.glb")


# 12. Glowing Turquoise Desert Oasis Pool with Lush Grass Ring
def build_oasis_pool():
    clear_scene()
    m_grass = make_mat("OasisGrass", (0.18, 0.52, 0.18), rough=0.78)
    m_water = make_mat("OasisWater", (0.14, 0.78, 0.80), rough=0.14, emit_col=(0.10, 0.62, 0.66), emit_str=0.24)
    m_sand = make_mat("OasisRim", (0.82, 0.68, 0.44), rough=0.86)
    add_puff("GrassRing", (0, 0, 0.02), (1.42, 1.18, 0.08), m_grass, seed=121, jag=0.10)
    add_puff("WaterPool", (0, 0, 0.07), (0.98, 0.78, 0.06), m_water, seed=122, jag=0.08)
    add_puff("SandRock", (-0.95, 0.42, 0.12), (0.32, 0.26, 0.18), m_sand, seed=123, jag=0.18)
    export_glb("biome_oasis_pool.glb")


if __name__ == "__main__":
    build_cypress()
    build_olive()
    build_baobab()
    build_palm_curved()
    build_cactus()
    build_sandstone_arch()
    build_waterfall_cliff()
    build_iceberg()
    build_coral_reef()
    build_volcano_layered()
    build_alpine_crag_b()
    build_oasis_pool()
    print("[WaveA] ALL 12 Storybook Watercolor Diorama Biome Models built successfully!")
