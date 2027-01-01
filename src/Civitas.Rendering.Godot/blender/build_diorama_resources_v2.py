# Civitas 3 — Storybook Watercolor Diorama Resource Sculptor v2.0 (Blender 5.3.1)
# Rebuilds ALL 23 resource .glb assets as rich, handcrafted, unmistakable miniature diorama vignettes!
# Every resource has its own unique silhouette, storytelling details, smooth organic geometry & watercolor palette.

import bpy
import bmesh
import math
import random
import os
from mathutils import Vector, Matrix, Euler

GLB_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-issue-115-4x-graphics-framework\src\Civitas.Rendering.Godot\assets\glb"
os.makedirs(GLB_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, rough=0.68, metal=0.0, emit_col=None, emit_str=0.0):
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


def add_rock(name, loc, scale, rot, mat, seed=1, subsurf=1, jag=0.16):
    rng = random.Random(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    for v in obj.data.vertices:
        n = 1.0 + rng.uniform(-jag, jag)
        v.co.x *= scale[0] * n
        v.co.y *= scale[1] * n
        v.co.z *= scale[2] * (0.72 if v.co.z < 0 else n)
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    smooth_obj(obj, subsurf)
    return obj


def add_crystal(name, loc, rad, h, rot, mat, sides=6):
    bm = bmesh.new()
    ring0 = [bm.verts.new((math.cos(i * math.tau / sides) * rad, math.sin(i * math.tau / sides) * rad, 0.0)) for i in range(sides)]
    ring1 = [bm.verts.new((math.cos(i * math.tau / sides) * rad * 0.78, math.sin(i * math.tau / sides) * rad * 0.78, h * 0.74)) for i in range(sides)]
    tip = bm.verts.new((0.0, 0.0, h))
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        bm.faces.new((ring1[i], ring1[j], tip))
    bm.faces.new(list(reversed(ring0)))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    return obj


def add_puff(name, loc, scale, mat, subsurf=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    obj.data.materials.append(mat)
    smooth_obj(obj, subsurf)
    return obj


def add_cyl(name, loc, rad_bot, rad_top, depth, rot, mat, verts=10):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=rad_bot, radius2=rad_top, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_box(name, loc, scale, rot, mat, bevel=0.05):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    obj.data.materials.append(mat)
    if bevel > 0:
        mod = obj.modifiers.new("Bevel", 'BEVEL')
        mod.width = bevel
        mod.segments = 2
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def export_glb(filename):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # Ground lowest Z to 0.0
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if meshes:
        min_z = min((o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices)
        for o in meshes:
            o.location.z -= min_z
    out = os.path.join(GLB_DIR, filename)
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', export_materials='EXPORT', export_yup=True)
    print(f"BUILT_V2 | {filename}")


# 1. GOLD — Warm ochre quartz outcrop cracked open with gleaming liquid-gold nuggets & wooden gold-panning sluice!
def build_gold():
    clear_scene()
    m_quartz = make_mat("QuartzRock", (0.68, 0.58, 0.44), 0.78)
    m_gold   = make_mat("LiquidGold", (1.00, 0.78, 0.14), 0.22, 0.92, (1.0, 0.74, 0.12), 0.35)
    m_wood   = make_mat("SluiceWood", (0.48, 0.30, 0.16), 0.82)
    m_sand   = make_mat("GoldSand",   (0.84, 0.72, 0.40), 0.85)
    add_rock("BaseQuartz1", (-0.18, 0.12, 0.32), (0.68, 0.52, 0.44), (0, 0, 0.4), m_quartz, 11)
    add_rock("BaseQuartz2", (0.28, -0.14, 0.24), (0.48, 0.42, 0.32), (0, 0, -0.5), m_quartz, 12)
    # Gleaming gold veins & chunky nuggets erupting from the rock
    for i, (x, y, z, r) in enumerate([(-0.12, 0.18, 0.62, 0.22), (0.06, 0.04, 0.56, 0.25), (0.24, -0.06, 0.42, 0.19), (-0.30, -0.04, 0.40, 0.18), (0.14, 0.24, 0.48, 0.16), (-0.02, -0.22, 0.22, 0.15)]):
        add_rock(f"GoldNugget_{i}", (x, y, z), (r*1.1, r*0.95, r*1.15), (i*0.5, i*0.3, i*0.8), m_gold, 20+i, subsurf=1, jag=0.22)
    # Charming miniature wooden mining/panning trough beside the vein
    add_box("SluiceBase", (-0.08, -0.55, 0.14), (0.72, 0.24, 0.08), (0.18, 0.0, 0.25), m_wood, 0.015)
    add_box("SluiceSideL", (-0.10, -0.65, 0.20), (0.72, 0.04, 0.14), (0.18, 0.0, 0.25), m_wood, 0.01)
    add_box("SluiceSideR", (-0.06, -0.45, 0.20), (0.72, 0.04, 0.14), (0.18, 0.0, 0.25), m_wood, 0.01)
    add_puff("GoldDustMound", (0.34, -0.44, 0.06), (0.26, 0.22, 0.10), m_sand, 1)
    export_glb("res_gold_vein.glb")


# 2. SILVER — Cool slate-blue alpine ridge with shimmering metallic silver crystal blades & snow ledges!
def build_silver():
    clear_scene()
    m_slate  = make_mat("AlpineSlate", (0.34, 0.40, 0.48), 0.74)
    m_silver = make_mat("PureSilver",  (0.90, 0.94, 0.99), 0.18, 0.95, (0.72, 0.84, 1.0), 0.30)
    m_snow   = make_mat("SnowCap",     (0.95, 0.97, 1.00), 0.80)
    add_rock("SlateRidge1", (-0.10, 0.08, 0.34), (0.64, 0.46, 0.52), (0, 0, 0.3), m_slate, 31)
    add_rock("SlateRidge2", (0.30, -0.18, 0.22), (0.44, 0.38, 0.32), (0, 0, -0.4), m_slate, 32)
    add_puff("SnowDrift", (-0.28, 0.22, 0.52), (0.32, 0.24, 0.12), m_snow, 1)
    for i, (x, y, z, rad, h, rx, ry) in enumerate([(0.0, 0.06, 0.48, 0.18, 0.72, 0.12, -0.15), (0.22, 0.14, 0.38, 0.14, 0.56, -0.18, 0.25), (-0.18, -0.12, 0.36, 0.15, 0.52, 0.22, 0.18), (0.32, -0.12, 0.26, 0.12, 0.44, -0.25, -0.20)]):
        add_crystal(f"SilverBlade_{i}", (x, y, z), rad, h, (rx, ry, i*0.9), m_silver, 5)
    export_glb("res_silver_vein.glb")


# 3. DIAMONDS — Split volcanic kimberlite geode overflowing with dazzling ice-cyan & prism-white diamond crystals!
def build_diamonds():
    clear_scene()
    m_geode = make_mat("KimberliteRim", (0.22, 0.24, 0.32), 0.78)
    m_diam  = make_mat("DiamondCore",   (0.76, 0.96, 1.00), 0.06, 0.15, (0.58, 0.92, 1.0), 0.75)
    m_prism = make_mat("DiamondPrism",  (0.92, 0.98, 1.00), 0.04, 0.20, (0.84, 0.94, 1.0), 0.90)
    for i in range(6):
        ang = i * math.tau / 6.0
        add_rock(f"GeodeRim_{i}", (math.cos(ang)*0.48, math.sin(ang)*0.48, 0.22), (0.32, 0.26, 0.26), (0, 0, ang), m_geode, 40+i, 1, 0.18)
    add_crystal("DiamCenter", (0, 0, 0.18), 0.28, 0.98, (0.05, -0.06, 0.2), m_prism, 8)
    for i in range(6):
        ang = i * math.tau / 6.0 + 0.3
        add_crystal(f"DiamCrown_{i}", (math.cos(ang)*0.24, math.sin(ang)*0.24, 0.16), 0.15, 0.62 + (i%2)*0.16, (math.sin(ang)*0.38, -math.cos(ang)*0.38, ang), m_diam, 6)
    export_glb("res_diamond_crystal.glb")


# 4. WINE — 3 neat parallel wooden-post vineyard trellis rows draped in lush vine leaves & royal-purple grape clusters!
def build_wine():
    clear_scene()
    m_post  = make_mat("VinePost",   (0.46, 0.31, 0.18), 0.84)
    m_leaf  = make_mat("VineLeaf",   (0.24, 0.56, 0.20), 0.68)
    m_leaf2 = make_mat("VineLeafHi", (0.42, 0.68, 0.24), 0.66)
    m_grape = make_mat("RoyalGrape", (0.44, 0.10, 0.48), 0.36, 0.0, (0.36, 0.06, 0.42), 0.14)
    for row_i, ry in enumerate([-0.46, 0.0, 0.46]):
        for px in [-0.62, 0.0, 0.62]:
            add_cyl(f"Post_{row_i}_{px}", (px, ry, 0.28), 0.045, 0.038, 0.56, (0, 0, 0), m_post, 6)
        add_box(f"Rail_{row_i}", (0.0, ry, 0.44), (1.30, 0.035, 0.035), (0, 0, 0), m_post, 0.008)
        for bx in [-0.48, -0.24, 0.0, 0.24, 0.48]:
            m_l = m_leaf if (int((bx+1)*10) + row_i) % 2 == 0 else m_leaf2
            add_puff(f"Foliage_{row_i}_{bx}", (bx, ry, 0.40 + (abs(bx)%0.08)), (0.20, 0.15, 0.18), m_l, 1)
            add_puff(f"Grape_{row_i}_{bx}", (bx + 0.05, ry + 0.12, 0.28), (0.075, 0.075, 0.11), m_grape, 1)
    export_glb("resource_grapevine.glb")


# 5. MARBLE — Stepped creamy-ivory Carrara marble quarry blocks with warm gold-grey veining!
def build_marble():
    clear_scene()
    m_ivory = make_mat("CarraraIvory", (0.94, 0.92, 0.87), 0.38)
    m_vein  = make_mat("MarbleVein",   (0.82, 0.80, 0.76), 0.42)
    m_gold  = make_mat("MarbleTrim",   (0.86, 0.78, 0.62), 0.46)
    add_box("Terrace1", (0.0, 0.0, 0.16), (1.18, 0.92, 0.32), (0, 0, 0.15), m_vein, 0.04)
    add_box("Terrace2", (-0.12, 0.10, 0.44), (0.86, 0.66, 0.34), (0, 0, 0.18), m_ivory, 0.035)
    add_box("Terrace3", (-0.24, 0.18, 0.72), (0.52, 0.44, 0.32), (0, 0, 0.20), m_ivory, 0.03)
    # Neatly cut quarry block & classic fluted marble column drum
    add_box("CutBlock", (0.42, -0.22, 0.38), (0.34, 0.28, 0.26), (0, 0, -0.35), m_gold, 0.025)
    add_cyl("ColumnDrum", (0.26, 0.24, 0.46), 0.16, 0.16, 0.42, (0, 0, 0), m_ivory, 12)
    export_glb("gold_crystal_rock.glb")


# 6. PEARLS — Open sculpted mother-of-pearl giant clams with luminous glowing ivory-rose pearls & warm coral!
def build_pearls():
    clear_scene()
    m_shell = make_mat("MotherOfPearl", (0.88, 0.82, 0.86), 0.34, 0.10)
    m_inner = make_mat("ShellPink",     (0.96, 0.78, 0.82), 0.28)
    m_pearl = make_mat("LuminousPearl", (1.00, 0.97, 0.92), 0.08, 0.15, (1.0, 0.94, 0.86), 0.65)
    m_coral = make_mat("WarmCoral",     (0.96, 0.44, 0.36), 0.65)
    for idx, (cx, cy, sc, yaw) in enumerate([(0.0, 0.0, 1.0, 0.3), (-0.52, 0.28, 0.72, -0.8), (0.48, -0.22, 0.68, 1.4)]):
        # Lower shell valve
        add_puff(f"ShellBot_{idx}", (cx, cy, 0.10*sc), (0.36*sc, 0.32*sc, 0.10*sc), m_shell, 1)
        # Upper open shell lid tilted back
        lid = add_puff(f"ShellTop_{idx}", (cx - math.sin(yaw)*0.16*sc, cy + math.cos(yaw)*0.16*sc, 0.32*sc), (0.34*sc, 0.28*sc, 0.08*sc), m_inner, 1)
        lid.rotation_euler = (0.95, 0.0, yaw)
        # Glowing luminous pearl nestled right inside!
        add_puff(f"Pearl_{idx}", (cx, cy, 0.20*sc), (0.14*sc, 0.14*sc, 0.14*sc), m_pearl, 2)
    # Coral accents framing the oyster bed
    for i, (x, y, h) in enumerate([(-0.46, -0.34, 0.38), (0.52, 0.32, 0.32), (0.14, 0.50, 0.28)]):
        add_cyl(f"Coral_{i}", (x, y, h*0.5), 0.08, 0.03, h, (0.2, -0.15, i), m_coral, 7)
    export_glb("res_pearl_oysters.glb")


# 7. SILK — Graceful blossoming mulberry tree with pastel-jade canopy & glowing golden-ivory hanging silk cocoons!
def build_silk():
    clear_scene()
    m_trunk  = make_mat("MulberryBark", (0.40, 0.28, 0.20), 0.84)
    m_canopy = make_mat("MulberryLeaf", (0.30, 0.66, 0.38), 0.64)
    m_bloss  = make_mat("SilkBlossom",  (0.98, 0.86, 0.90), 0.60)
    m_cocoon = make_mat("SilkCocoon",   (1.00, 0.96, 0.82), 0.26, 0.0, (1.0, 0.94, 0.72), 0.45)
    add_cyl("Trunk", (0, 0, 0.36), 0.13, 0.08, 0.72, (0.06, -0.05, 0), m_trunk, 8)
    for i, (x, y, z, r) in enumerate([(0, 0, 0.82, 0.46), (-0.32, 0.18, 0.74, 0.34), (0.34, -0.14, 0.72, 0.34), (0.08, 0.32, 0.78, 0.30), (-0.18, -0.28, 0.70, 0.30)]):
        add_puff(f"Canopy_{i}", (x, y, z), (r, r*0.92, r*0.76), m_canopy if i % 2 == 0 else m_bloss, 1)
    # Glowing hanging silk cocoons clearly visible below the branches!
    for i in range(7):
        ang = i * math.tau / 7.0
        add_puff(f"Cocoon_{i}", (math.cos(ang)*0.34, math.sin(ang)*0.34, 0.46 - (i%2)*0.08), (0.085, 0.085, 0.135), m_cocoon, 1)
    export_glb("res_silk_cocoons.glb")


# 8. AMBER — Coastal pine stump dripping with glowing honey-orange translucent amber boulders & resin drops!
def build_amber():
    clear_scene()
    m_wood  = make_mat("PineStump",   (0.42, 0.26, 0.16), 0.86)
    m_amber = make_mat("GlowAmber",   (0.98, 0.56, 0.08), 0.12, 0.05, (1.0, 0.52, 0.06), 0.55)
    m_gold  = make_mat("HoneyAmber",  (1.00, 0.76, 0.20), 0.10, 0.05, (1.0, 0.70, 0.14), 0.65)
    add_cyl("Stump", (-0.18, 0.10, 0.24), 0.38, 0.28, 0.48, (0.08, -0.06, 0.4), m_wood, 9)
    for i, (x, y, z, r) in enumerate([(0.22, -0.14, 0.24, 0.26), (0.06, -0.34, 0.18, 0.20), (-0.32, -0.22, 0.16, 0.19), (0.34, 0.18, 0.18, 0.22), (-0.08, 0.26, 0.44, 0.17)]):
        add_rock(f"AmberGem_{i}", (x, y, z), (r*1.15, r, r*1.05), (i*0.4, i*0.6, i), m_amber if i % 2 == 0 else m_gold, 60+i, 1, 0.18)
    export_glb("res_amber_resin.glb")


# 9. JADE — Mossy dark-basalt river rocks cradling glowing imperial-emerald carved jade monoliths!
def build_jade():
    clear_scene()
    m_basalt = make_mat("RiverBasalt", (0.24, 0.28, 0.28), 0.76)
    m_jade   = make_mat("ImperialJade",(0.10, 0.76, 0.44), 0.18, 0.05, (0.10, 0.72, 0.40), 0.45)
    m_jadehi = make_mat("JadeGlow",    (0.28, 0.92, 0.58), 0.14, 0.05, (0.24, 0.88, 0.52), 0.55)
    add_rock("BasaltBase1", (-0.28, 0.16, 0.22), (0.48, 0.38, 0.28), (0, 0, 0.5), m_basalt, 71)
    add_rock("BasaltBase2", (0.32, -0.18, 0.18), (0.42, 0.34, 0.24), (0, 0, -0.4), m_basalt, 72)
    add_crystal("JadeMonolith1", (0.0, 0.0, 0.14), 0.26, 0.96, (0.08, -0.10, 0.4), m_jade, 6)
    add_crystal("JadeMonolith2", (-0.24, -0.16, 0.12), 0.19, 0.68, (0.24, 0.16, 1.2), m_jadehi, 6)
    add_crystal("JadeMonolith3", (0.24, 0.18, 0.12), 0.18, 0.64, (-0.22, -0.14, -0.8), m_jade, 6)
    export_glb("res_jade_outcrop.glb")


# 10. TRUFFLES — Mossy gnarled oak roots, vibrant golden chanterelle mushrooms & chunky dark gourmet truffles!
def build_truffles():
    clear_scene()
    m_soil  = make_mat("ForestHumus", (0.30, 0.20, 0.12), 0.88)
    m_moss  = make_mat("VelvetMoss",  (0.22, 0.52, 0.18), 0.78)
    m_truf  = make_mat("BlackTruffle",(0.18, 0.11, 0.07), 0.64)
    m_mush  = make_mat("Chanterelle", (0.96, 0.68, 0.18), 0.52)
    m_stem  = make_mat("MushStem",    (0.95, 0.88, 0.74), 0.66)
    add_puff("SoilMound", (0, 0, 0.08), (0.72, 0.64, 0.18), m_soil, 1)
    add_puff("MossCap", (-0.18, 0.14, 0.20), (0.44, 0.36, 0.16), m_moss, 1)
    # Chunky textured truffles nestled in the forest floor
    for i, (x, y, r) in enumerate([(0.18, -0.16, 0.18), (0.38, 0.04, 0.15), (-0.06, -0.32, 0.16), (0.04, 0.18, 0.14)]):
        add_rock(f"Truffle_{i}", (x, y, 0.18), (r*1.1, r, r*0.85), (0, 0, i), m_truf, 80+i, 1, 0.20)
    # Bright golden-amber woodland mushrooms so the tile pops unmistakably from aerial view!
    for i, (x, y, h) in enumerate([(-0.32, -0.12, 0.34), (-0.18, 0.28, 0.42), (0.28, 0.28, 0.30), (-0.42, 0.14, 0.26)]):
        add_cyl(f"MStem_{i}", (x, y, h*0.5 + 0.08), 0.05, 0.035, h, (0, 0, 0), m_stem, 7)
        add_puff(f"MCap_{i}", (x, y, h + 0.10), (0.16, 0.16, 0.08), m_mush, 1)
    export_glb("res_truffle_mounds.glb")


# 11. COAL — Layered warm-ochre hillside cut exposing gleaming jet-black anthracite coal blocks!
def build_coal():
    clear_scene()
    m_clay = make_mat("HillsideClay", (0.52, 0.42, 0.30), 0.84)
    m_coal = make_mat("Anthracite",   (0.06, 0.07, 0.09), 0.26, 0.35)
    add_rock("ClayBank", (-0.16, 0.14, 0.26), (0.68, 0.52, 0.36), (0, 0, 0.3), m_clay, 91)
    for i, (x, y, z, s) in enumerate([(0.16, -0.12, 0.28, 0.32), (-0.08, -0.26, 0.22, 0.26), (0.36, 0.08, 0.22, 0.24), (0.04, 0.06, 0.46, 0.28), (-0.28, -0.14, 0.18, 0.20)]):
        add_box(f"CoalChunk_{i}", (x, y, z), (s*1.2, s*0.95, s*0.85), (i*0.4, i*0.25, i*0.7), m_coal, 0.03)
    export_glb("res_coal_seam.glb")


# 12. OIL — Sun-baked sandstone rimrocks surrounding a glossy iridescent black oil-spring pool with bubbling droplets!
def build_oil():
    clear_scene()
    m_sand = make_mat("RimSandstone", (0.76, 0.60, 0.40), 0.82)
    m_oil  = make_mat("CrudeOil",     (0.03, 0.04, 0.07), 0.06, 0.40, (0.08, 0.14, 0.26), 0.18)
    add_cyl("OilPool", (0, 0, 0.06), 0.68, 0.66, 0.12, (0, 0, 0), m_oil, 16)
    for i in range(7):
        ang = i * math.tau / 7.0
        add_rock(f"OilRim_{i}", (math.cos(ang)*0.66, math.sin(ang)*0.66, 0.16), (0.26, 0.22, 0.18), (0, 0, ang), m_sand, 100+i, 1, 0.18)
    for i, (x, y, r) in enumerate([(0.0, 0.0, 0.22), (0.24, -0.18, 0.14), (-0.22, 0.16, 0.16)]):
        add_puff(f"OilBubble_{i}", (x, y, 0.16), (r, r, r*0.7), m_oil, 1)
    export_glb("res_oil_seep.glb")


# 13. COPPER — Warm terracotta rock formation streaked with bright verdigris-turquoise malachite & burnished copper veins!
def build_copper():
    clear_scene()
    m_terra = make_mat("TerraRock",    (0.60, 0.34, 0.24), 0.78)
    m_copp  = make_mat("BurnishCopper",(0.94, 0.46, 0.20), 0.24, 0.88, (0.90, 0.38, 0.12), 0.22)
    m_verd  = make_mat("Verdigris",    (0.14, 0.78, 0.66), 0.42, 0.10, (0.10, 0.68, 0.58), 0.25)
    add_rock("CopperBase", (0, 0, 0.30), (0.68, 0.56, 0.46), (0, 0, 0.2), m_terra, 110)
    for i, (x, y, z, r, h, rx, ry) in enumerate([(-0.14, 0.08, 0.48, 0.16, 0.56, 0.18, -0.2), (0.20, -0.06, 0.42, 0.18, 0.62, -0.20, 0.15), (0.04, 0.22, 0.40, 0.14, 0.48, 0.25, 0.22)]):
        add_crystal(f"CopperVein_{i}", (x, y, z), r, h, (rx, ry, i), m_copp, 5)
    for i, (x, y, z, r) in enumerate([(-0.32, -0.18, 0.32, 0.20), (0.28, 0.22, 0.30, 0.18), (-0.04, -0.32, 0.24, 0.17)]):
        add_rock(f"Malachite_{i}", (x, y, z), (r*1.1, r, r*0.9), (0, 0, i), m_verd, 115+i, 1, 0.18)
    export_glb("res_copper_vein.glb")


# 14. OBSIDIAN — Dramatic curved volcanic glass spires rising from a glowing molten-ember basalt ring!
def build_obsidian():
    clear_scene()
    m_glass = make_mat("ObsidianGlass", (0.08, 0.06, 0.14), 0.08, 0.45, (0.22, 0.12, 0.42), 0.22)
    m_lava  = make_mat("EmberCore",     (1.00, 0.34, 0.06), 0.40, 0.0, (1.0, 0.32, 0.05), 1.40)
    add_cyl("EmberBase", (0, 0, 0.06), 0.52, 0.48, 0.12, (0, 0, 0), m_lava, 10)
    add_crystal("ObsMain", (0, 0, 0.08), 0.24, 1.15, (0.08, -0.06, 0.2), m_glass, 5)
    for i in range(5):
        ang = i * math.tau / 5.0
        add_crystal(f"ObsSpire_{i}", (math.cos(ang)*0.32, math.sin(ang)*0.32, 0.08), 0.15, 0.65 + (i%2)*0.22, (math.sin(ang)*0.32, -math.cos(ang)*0.32, ang), m_glass, 5)
    export_glb("res_obsidian_spires.glb")


# 15. SALT — Terraced turquoise-white salt evaporation pools (Salinas) framed by crisp snowy salt-crystal rims!
def build_salt():
    clear_scene()
    m_crust = make_mat("SaltCrust",  (0.97, 0.96, 0.94), 0.48)
    m_brine = make_mat("SaltBrine",  (0.46, 0.88, 0.92), 0.12, 0.0, (0.36, 0.82, 0.88), 0.28)
    m_cryst = make_mat("SaltCube",   (1.00, 1.00, 1.00), 0.22, 0.0, (0.92, 0.96, 1.0), 0.20)
    for i, (x, y, z, r) in enumerate([(-0.22, 0.16, 0.12, 0.52), (0.28, -0.18, 0.08, 0.46), (0.18, 0.28, 0.06, 0.34)]):
        add_cyl(f"PoolRim_{i}", (x, y, z), r, r*0.95, 0.12, (0, 0, i), m_crust, 8)
        add_cyl(f"PoolWater_{i}", (x, y, z + 0.04), r*0.76, r*0.76, 0.06, (0, 0, i), m_brine, 8)
    for i, (x, y, z, s) in enumerate([(-0.46, -0.22, 0.18, 0.20), (-0.30, -0.34, 0.14, 0.15), (0.48, 0.08, 0.16, 0.18)]):
        add_box(f"SaltBlock_{i}", (x, y, z), (s, s, s*1.15), (0.1, -0.1, i*0.6), m_cryst, 0.02)
    export_glb("res_salt_crystals.glb")


# 16. IVORY — Warm savanna earth with graceful single-piece smoothly curved creamy-ivory tusks & golden grass tufts!
def build_ivory():
    clear_scene()
    m_earth = make_mat("SavannaEarth", (0.76, 0.56, 0.32), 0.86)
    m_ivory = make_mat("CreamIvory",   (0.98, 0.94, 0.82), 0.30)
    m_grass = make_mat("SavannaGrass", (0.82, 0.72, 0.28), 0.74)
    add_puff("EarthMound", (0, 0, 0.08), (0.76, 0.62, 0.18), m_earth, 1)
    for side in [-1, 1]:
        bm = bmesh.new()
        segs = 10
        sides = 10
        rings = []
        for s in range(segs + 1):
            t = s / float(segs)
            # Smooth continuous elephant tusk arc curving outward & upward!
            cx = side * (0.18 + 0.24 * math.sin(t * math.pi * 0.68))
            cy = -0.18 + 0.62 * (t ** 1.35)
            cz = 0.14 + 0.76 * math.sin(t * math.pi * 0.56)
            rad = 0.095 * (1.0 - t * 0.88)
            ring = []
            for k in range(sides):
                a = k * math.tau / sides
                ring.append(bm.verts.new((cx + math.cos(a) * rad, cy + math.sin(a) * rad * 0.7, cz + math.sin(a) * rad * 0.7)))
            rings.append(ring)
        for s in range(segs):
            for k in range(sides):
                kn = (k + 1) % sides
                bm.faces.new((rings[s][k], rings[s][kn], rings[s+1][kn], rings[s+1][k]))
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
        mesh = bpy.data.meshes.new(f"Tusk_{side}")
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(f"Tusk_{side}", mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.data.materials.append(m_ivory)
        for p in obj.data.polygons:
            p.use_smooth = True
    for i, (x, y) in enumerate([(-0.46, -0.26), (0.48, -0.22), (0.0, -0.44)]):
        add_cyl(f"Tuft_{i}", (x, y, 0.16), 0.08, 0.02, 0.28, (0.2, -0.15, i), m_grass, 5)
    export_glb("res_ivory_tusks.glb")


# 17. WHEAT — Lush golden-amber swaying wheat sheaves studded with bright red field poppies & blue cornflowers!
def build_wheat():
    clear_scene()
    m_stalk = make_mat("GoldenWheat", (0.96, 0.76, 0.22), 0.62)
    m_ear   = make_mat("SunlitEar",   (1.00, 0.86, 0.34), 0.54)
    m_poppy = make_mat("FieldPoppy",  (0.92, 0.18, 0.14), 0.56)
    m_corn  = make_mat("Cornflower",  (0.24, 0.48, 0.94), 0.56)
    rng = random.Random(170)
    for i in range(18):
        ang = rng.uniform(0, math.tau)
        rad = rng.uniform(0.05, 0.58)
        x, y = math.cos(ang)*rad, math.sin(ang)*rad
        h = rng.uniform(0.62, 0.98)
        tilt_x = rng.uniform(-0.22, 0.22)
        tilt_y = rng.uniform(-0.22, 0.22)
        add_cyl(f"Stalk_{i}", (x, y, h*0.42), 0.032, 0.018, h*0.85, (tilt_x, tilt_y, 0), m_stalk, 5)
        add_puff(f"Ear_{i}", (x + tilt_y*0.25, y - tilt_x*0.25, h*0.86), (0.055, 0.055, 0.16), m_ear, 1)
    for i, (x, y, mat) in enumerate([(-0.36, -0.32, m_poppy), (0.40, -0.24, m_poppy), (-0.18, 0.42, m_corn), (0.32, 0.36, m_corn)]):
        add_puff(f"Flower_{i}", (x, y, 0.22), (0.09, 0.09, 0.06), mat, 1)
    export_glb("wheat_stalk_clump.glb")


# 18. COTTON — Lush olive-green cotton shrubs bursting with BIG, FLUFFY, SNOW-WHITE cotton bolls!
def build_cotton():
    clear_scene()
    m_bush   = make_mat("CottonLeaf", (0.24, 0.52, 0.22), 0.72)
    m_cotton = make_mat("FluffyCotton",(0.99, 0.98, 0.95), 0.88, 0.0, (0.98, 0.97, 0.94), 0.18)
    for i, (x, y, r) in enumerate([(0.0, 0.0, 0.46), (-0.40, 0.24, 0.34), (0.38, -0.20, 0.36), (-0.22, -0.34, 0.30)]):
        add_puff(f"Bush_{i}", (x, y, r*0.65), (r, r*0.95, r*0.72), m_bush, 1)
    # Big unmistakable snow-white cotton bolls crowning the shrubs!
    for i, (x, y, z, r) in enumerate([(0.0, 0.04, 0.62, 0.19), (-0.28, 0.18, 0.50, 0.16), (0.26, -0.14, 0.52, 0.17), (-0.18, -0.24, 0.44, 0.15), (0.20, 0.26, 0.48, 0.15), (-0.44, 0.22, 0.38, 0.14), (0.44, -0.24, 0.38, 0.14), (0.02, -0.36, 0.38, 0.14)]):
        add_puff(f"Boll_{i}", (x, y, z), (r, r*0.92, r*0.88), m_cotton, 1)
    export_glb("res_cotton_bolls.glb")


# 19. TEA — 3 sculpted sweeping bright-emerald hillside tea-plantation terrace hedges!
def build_tea():
    clear_scene()
    m_soil  = make_mat("TeaSoil",    (0.42, 0.30, 0.18), 0.86)
    m_tea1  = make_mat("TeaEmerald", (0.22, 0.66, 0.24), 0.62)
    m_tea2  = make_mat("TeaShoot",   (0.46, 0.82, 0.26), 0.58)
    for tier, (y_off, z_off, rad_x) in enumerate([(-0.42, 0.14, 0.72), (0.0, 0.34, 0.64), (0.40, 0.54, 0.52)]):
        add_box(f"TerraceSoil_{tier}", (0.0, y_off, z_off - 0.06), (rad_x*2.0, 0.30, 0.16), (0, 0, 0), m_soil, 0.03)
        for sx in range(-3, 4):
            px = sx * (rad_x * 0.29)
            curve_y = y_off - (px * px) * 0.28
            add_puff(f"TeaHedge_{tier}_{sx}", (px, curve_y, z_off + 0.08), (0.20, 0.16, 0.15), m_tea2 if tier == 2 or sx % 2 == 0 else m_tea1, 1)
    export_glb("res_tea_terraces.glb")


# 20. COFFEE — Lush glossy dark-emerald coffee bushes heavy with bright ruby-red coffee cherries & white blossoms!
def build_coffee():
    clear_scene()
    m_wood  = make_mat("CoffeeStem",   (0.34, 0.22, 0.14), 0.84)
    m_leaf  = make_mat("CoffeeFoliage",(0.12, 0.42, 0.18), 0.48)
    m_berry = make_mat("CoffeeCherry", (0.94, 0.14, 0.12), 0.24, 0.0, (0.85, 0.10, 0.08), 0.20)
    m_bloss = make_mat("CoffeeFlower", (1.00, 0.98, 0.92), 0.52)
    for idx, (cx, cy, sc) in enumerate([(0.0, 0.0, 1.0), (-0.44, 0.22, 0.78), (0.42, -0.22, 0.76)]):
        add_cyl(f"CStem_{idx}", (cx, cy, 0.18*sc), 0.06*sc, 0.04*sc, 0.36*sc, (0, 0, 0), m_wood, 6)
        add_puff(f"CBush_{idx}", (cx, cy, 0.44*sc), (0.36*sc, 0.34*sc, 0.32*sc), m_leaf, 1)
        for bi in range(8):
            ang = bi * math.tau / 8.0 + idx
            bx = cx + math.cos(ang) * 0.30 * sc
            by = cy + math.sin(ang) * 0.30 * sc
            bz = (0.36 + (bi % 3) * 0.12) * sc
            add_puff(f"Cherry_{idx}_{bi}", (bx, by, bz), (0.075*sc, 0.075*sc, 0.085*sc), m_berry if bi % 3 != 0 else m_bloss, 1)
    export_glb("res_coffee_shrubs.glb")


# 21. COCOA — Graceful tropical cacao tree with vibrant golden-amber & sunset-orange cacao pods along trunk & boughs!
def build_cocoa():
    clear_scene()
    m_bark = make_mat("CacaoBark",   (0.38, 0.24, 0.14), 0.82)
    m_leaf = make_mat("CacaoCanopy", (0.16, 0.52, 0.20), 0.62)
    m_pod1 = make_mat("CacaoGold",   (0.98, 0.68, 0.12), 0.38)
    m_pod2 = make_mat("CacaoOrange", (0.90, 0.32, 0.10), 0.38)
    add_cyl("CacaoTrunk", (0, 0, 0.42), 0.14, 0.09, 0.84, (0.05, -0.04, 0), m_bark, 8)
    for i, (x, y, z, r) in enumerate([(0, 0, 0.90, 0.46), (-0.34, 0.18, 0.82, 0.32), (0.32, -0.16, 0.80, 0.32), (0.06, 0.32, 0.84, 0.28)]):
        add_puff(f"CacaoLeaf_{i}", (x, y, z), (r, r*0.92, r*0.66), m_leaf, 1)
    # Bright unmistakable golden & sunset-orange cacao pods hanging cleanly along trunk & beneath canopy!
    for i in range(6):
        ang = i * math.tau / 6.0
        add_puff(f"Pod_{i}", (math.cos(ang)*0.22, math.sin(ang)*0.22, 0.46 + (i%2)*0.16), (0.09, 0.09, 0.17), m_pod1 if i % 2 == 0 else m_pod2, 1)
    export_glb("res_cocoa_pods.glb")


# 22. SPICES — Vibrant saffron-gold, crimson-paprika & royal-violet blooming Mediterranean/Oriental spice garden!
def build_spices():
    clear_scene()
    m_herb   = make_mat("SpiceHerb",    (0.20, 0.50, 0.22), 0.72)
    m_saff   = make_mat("SaffronGold",  (1.00, 0.74, 0.08), 0.46, 0.0, (1.0, 0.68, 0.06), 0.24)
    m_crim   = make_mat("PaprikaRed",   (0.94, 0.20, 0.16), 0.48, 0.0, (0.90, 0.16, 0.12), 0.20)
    m_violet = make_mat("SaffronViolet",(0.68, 0.24, 0.88), 0.48, 0.0, (0.62, 0.20, 0.84), 0.20)
    mats = [m_saff, m_crim, m_violet]
    for i, (cx, cy, sc) in enumerate([(-0.34, 0.20, 0.95), (0.34, 0.14, 0.90), (0.0, -0.32, 0.95), (0.02, 0.26, 0.80)]):
        add_puff(f"HerbBase_{i}", (cx, cy, 0.18*sc), (0.32*sc, 0.30*sc, 0.20*sc), m_herb, 1)
        for bi in range(5):
            ang = bi * math.tau / 5.0 + i
            add_puff(f"SpiceBloom_{i}_{bi}", (cx + math.cos(ang)*0.18*sc, cy + math.sin(ang)*0.18*sc, (0.34 + (bi%2)*0.08)*sc), (0.11*sc, 0.11*sc, 0.14*sc), mats[(i + bi) % 3], 1)
    export_glb("res_spice_blossoms.glb")


# 23. EXO CRYSTAL — Sculpted iridescent prism-crystal cluster rising from a glowing bioluminescent alien mycelium ring!
def build_exo_crystal():
    clear_scene()
    m_ring = make_mat("AlienMycelium", (0.28, 0.14, 0.48), 0.56, 0.0, (0.48, 0.20, 0.86), 0.55)
    m_c1   = make_mat("AetherCyan",    (0.32, 0.94, 1.00), 0.08, 0.15, (0.26, 0.88, 1.00), 0.85)
    m_c2   = make_mat("AetherViolet",  (0.84, 0.44, 1.00), 0.10, 0.15, (0.78, 0.36, 1.00), 0.75)
    add_cyl("MyceliumRing", (0, 0, 0.06), 0.58, 0.52, 0.12, (0, 0, 0), m_ring, 12)
    add_crystal("ExoMain", (0, 0, 0.10), 0.24, 1.18, (0.06, -0.05, 0.3), m_c1, 6)
    for i in range(6):
        ang = i * math.tau / 6.0
        add_crystal(f"ExoShard_{i}", (math.cos(ang)*0.28, math.sin(ang)*0.28, 0.10), 0.13, 0.58 + (i%2)*0.24, (math.sin(ang)*0.34, -math.cos(ang)*0.34, ang), m_c2 if i % 2 == 0 else m_c1, 6)
    export_glb("exo_crystal_spire.glb")


if __name__ == "__main__":
    build_gold()
    build_silver()
    build_diamonds()
    build_wine()
    build_marble()
    build_pearls()
    build_silk()
    build_amber()
    build_jade()
    build_truffles()
    build_coal()
    build_oil()
    build_copper()
    build_obsidian()
    build_salt()
    build_ivory()
    build_wheat()
    build_cotton()
    build_tea()
    build_coffee()
    build_cocoa()
    build_spices()
    build_exo_crystal()
    print("ALL_23_DIORAMA_RESOURCES_V2_DONE")
