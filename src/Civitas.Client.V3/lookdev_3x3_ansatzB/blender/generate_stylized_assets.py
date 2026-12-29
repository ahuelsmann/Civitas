"""
Blender 5.3.1 Headless Stylized Painterly 3D Asset Generator for Civitas 3 Ansatz B.
Builds from scratch (ZERO realistic thin-stick trees, ZERO noisy photo slabs):
  - tree_stylized_oak_a.glb / tree_stylized_oak_b.glb (Ghibli/BotW volumetric leaf billows + SPHERICAL NORMAL TRANSFER)
  - tree_stylized_birch.glb (graceful curved white-bark birch + sunlit golden-copper leaf billows + SPHERICAL NORMAL TRANSFER)
  - tree_stylized_pine.glb (sculpted tiered alpine spruce/pine + SPHERICAL NORMAL TRANSFER)
  - cliff_stylized_crag.glb / cliff_stylized_waterfall.glb / cliff_stylized_ledge.glb (chiseled beveled BotW/CivVI cliffs with RGB Curvature/Moss/AO)
  - boulder_stylized_a.glb / boulder_stylized_b.glb / stepping_stone.glb (chiseled beveled mossy boulders)
  - fallen_log_toadstools.glb (mossy fallen oak log + red-spotted Ghibli toadstools)
  - wild_grapevine.glb (gnarled vine + painted heart leaves + amethyst grape clusters)
  - gold_crystal_rock.glb (dark chiseled rock + glowing faceted honey-gold crystal spires)
  - wildflower_clump_a.glb / wildflower_clump_b.glb / fern_stylized.glb / lilypad_lotus.glb / cattail_reed.glb
"""
import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler, noise

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT_DIR = os.path.dirname(SCRIPT_DIR)
OUT_DIR = os.path.join(ROOT_DIR, "assets", "glb")
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_glb(objs, filename):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    out_path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        use_selection=True,
        export_format="GLB",
        export_apply=True,
        export_normals=True,
        export_tangents=False,
        export_texcoords=True,
        export_attributes=True,
        export_vertex_color="ACTIVE",
        export_materials="EXPORT",
    )
    print(f"Exported {filename} ({os.path.getsize(out_path) // 1024} KB)")


def make_mat(name, base_color=(0.5, 0.5, 0.5, 1.0), roughness=0.75, use_vcol=True):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_color
        bsdf.inputs["Roughness"].default_value = roughness
        if use_vcol:
            vc = mat.node_tree.nodes.new(type="ShaderNodeVertexColor")
            vc.layer_name = "Col"
            mat.node_tree.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def set_smooth(obj):
    mesh = obj.data
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.update()


def set_flat(obj):
    mesh = obj.data
    mesh.polygons.foreach_set("use_smooth", [False] * len(mesh.polygons))
    mesh.update()


def ensure_color_layer(mesh, name="Col"):
    if name in mesh.color_attributes:
        return mesh.color_attributes[name]
    return mesh.color_attributes.new(name=name, type="BYTE_COLOR", domain="CORNER")


def add_tube_branch(bm, uv_layer, points, radii, sides=8, v_scale=1.0):
    """Add a smooth, organically curved tapering branch tube with clean cylindrical UVs."""
    rings = []
    v_acc = 0.0
    for idx, (pt, rad) in enumerate(zip(points, radii)):
        if idx == 0:
            tangent = (points[1] - points[0]).normalized()
        elif idx == len(points) - 1:
            tangent = (points[-1] - points[-2]).normalized()
        else:
            tangent = (points[idx + 1] - points[idx - 1]).normalized()
            v_acc += (pt - points[idx - 1]).length

        up = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        side_x = tangent.cross(up).normalized()
        side_y = tangent.cross(side_x).normalized()

        ring = []
        for s in range(sides):
            ang = (s / sides) * 2.0 * math.pi
            # Subtle organic bark fluting on lower trunk
            flute = 1.0 + (0.14 * math.sin(ang * 5.0) if idx <= 1 else 0.0)
            offset = (side_x * math.cos(ang) + side_y * math.sin(ang)) * (rad * flute)
            v = bm.verts.new(pt + offset)
            ring.append((v, s / sides, v_acc * v_scale))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        r0 = rings[r_i]
        r1 = rings[r_i + 1]
        for s in range(sides):
            s_next = (s + 1) % sides
            v00, u0, v0 = r0[s]
            v01, u1, _ = r0[s_next]
            v11, _, v1 = r1[s_next]
            v10, _, _ = r1[s]
            u1_fix = 1.0 if s_next == 0 else u1
            try:
                f = bm.faces.new((v00, v01, v11, v10))
                f.smooth = True
                for loop, uv in zip(f.loops, ((u0, v0), (u1_fix, v0), (u1_fix, v1), (u0, v1))):
                    loop[uv_layer].uv = uv
            except ValueError:
                pass


def build_stylized_trunk(name, mat, height=3.8, base_rad=0.42, curve_amp=0.35, branch_specs=None, seed=1):
    """Build a gracefully curved stylized trunk with flared buttress roots and sculptural branches."""
    rng = random.Random(seed)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Main trunk spine (S-curve)
    segs = 9
    pts = []
    rads = []
    for i in range(segs):
        t = i / (segs - 1)
        z = -0.18 + t * (height + 0.18)
        x = math.sin(t * math.pi * 1.15 + seed) * curve_amp * t
        y = math.cos(t * math.pi * 0.9 + seed * 0.7) * curve_amp * 0.55 * t
        # Flared base tapering gracefully
        r = base_rad * ((1.0 - t) ** 0.72 * 0.78 + 0.18)
        if i == 0:
            r *= 1.48
        elif i == 1:
            r *= 1.18
        pts.append(Vector((x, y, z)))
        rads.append(r)

    add_tube_branch(bm, uv_layer, pts, rads, sides=10, v_scale=0.55)

    # 5 Flared buttress roots gripping the earth
    for r_i in range(5):
        ang = (r_i / 5.0) * 2.0 * math.pi + rng.uniform(-0.22, 0.22)
        dx, dy = math.cos(ang), math.sin(ang)
        r_len = base_rad * rng.uniform(2.1, 2.8)
        r_pts = [
            Vector((dx * base_rad * 0.45, dy * base_rad * 0.45, 0.55)),
            Vector((dx * r_len * 0.52, dy * r_len * 0.52, 0.16)),
            Vector((dx * r_len, dy * r_len, -0.22)),
        ]
        r_rads = [base_rad * 0.42, base_rad * 0.26, base_rad * 0.09]
        add_tube_branch(bm, uv_layer, r_pts, r_rads, sides=6, v_scale=0.8)

    # Sculptural primary branches reaching into the canopy lobes
    if branch_specs:
        for start_t, target_pos, b_rad in branch_specs:
            # Interpolate start point on trunk
            idx_f = start_t * (len(pts) - 1)
            i0 = min(len(pts) - 2, int(idx_f))
            frac = idx_f - i0
            p0 = pts[i0].lerp(pts[i0 + 1], frac)
            p2 = Vector(target_pos)
            p1 = p0.lerp(p2, 0.52) + Vector((0, 0, 0.35))
            add_tube_branch(bm, uv_layer, [p0, p1, p2], [b_rad, b_rad * 0.65, b_rad * 0.26], sides=7, v_scale=0.7)

    mesh = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(mesh)
    bm.free()

    # Bake vertex-color AO: dark mossy roots -> warm mid-bark -> sunlit upper branches
    col_layer = ensure_color_layer(mesh, "Col")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            v = mesh.vertices[mesh.loops[loop_idx].vertex_index]
            h_t = max(0.0, min(1.0, (v.co.z + 0.1) / max(0.5, height)))
            # R = height/warmth, G = moss at base, B = AO
            moss = max(0.0, 1.0 - max(0.0, v.co.z) / 0.85)
            ao = 0.45 + 0.55 * h_t
            col_layer.data[loop_idx].color = (ao, moss, h_t, 1.0)

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def build_stylized_canopy_with_spherical_normals(name, mat_leaf, mat_core, lobes, card_count=220, card_size=(1.15, 1.55), seed=10):
    """
    THE GHIBLI / ZELDA: BOTW STYLIZED FOLIAGE PIPELINE:
    1. Build an inner puffy sculpted volumetric core (zero see-through gaps).
    2. Scatter 180-260 outward-facing slightly cupped curved leaf-cluster cards around the cloud lobes.
    3. Build a smooth outer enveloping proxy hull (`source_canopy_hull`) from the exact lobe spheres.
    4. Apply Blender's `DATA_TRANSFER` modifier (`CUSTOM_NORMAL`, `POLYINTERP_NEAREST`) from the smooth
       proxy hull onto BOTH the leaf cards and the inner core — giving every leaf soft, luminous,
       painterly spherical shading with ZERO harsh dark triangles!
    5. Bake rich vertex-color height/sunlight gradients (`Col`) into the foliage mesh.
    """
    rng = random.Random(seed)

    # 1. Build smooth enveloping proxy hull for Spherical Normal Transfer
    bm_hull = bmesh.new()
    for center, rx, ry, rz in lobes:
        mat_t = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((rx * 1.18, ry * 1.18, rz * 1.18, 1.0))
        bmesh.ops.create_icosphere(bm_hull, subdivisions=3, radius=1.0, matrix=mat_t)
    hull_mesh = bpy.data.meshes.new(name + "_hull_mesh")
    bm_hull.to_mesh(hull_mesh)
    bm_hull.free()
    hull_obj = bpy.data.objects.new(name + "_hull", hull_mesh)
    bpy.context.collection.objects.link(hull_obj)
    set_smooth(hull_obj)

    # Compute overall canopy bounding box for lush vertical gradient
    all_z = [c[2] - rz for c, rx, ry, rz in lobes] + [c[2] + rz for c, rx, ry, rz in lobes]
    z_min, z_max = min(all_z), max(all_z)

    # 2. Inner volumetric core (slightly smaller than outer cards so silhouettes stay leafy!)
    bm_core = bmesh.new()
    uv_core = bm_core.loops.layers.uv.new("UVMap")
    for center, rx, ry, rz in lobes:
        mat_t = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((rx * 0.72, ry * 0.72, rz * 0.72, 1.0))
        res = bmesh.ops.create_icosphere(bm_core, subdivisions=2, radius=1.0, matrix=mat_t)
        for v in res["verts"]:
            # Organic puffy displacement
            n = noise.noise(v.co * 1.3 + Vector((seed, seed * 0.5, 0)))
            v.co += (v.co - Vector(center)).normalized() * (n * 0.14)
    for f in bm_core.faces:
        f.smooth = True
        for loop in f.loops:
            loop[uv_core].uv = (0.5, 0.5)

    core_mesh = bpy.data.meshes.new(name + "_core_mesh")
    bm_core.to_mesh(core_mesh)
    bm_core.free()
    core_obj = bpy.data.objects.new(name + "_core", core_mesh)
    bpy.context.collection.objects.link(core_obj)
    core_obj.data.materials.append(mat_core)
    set_smooth(core_obj)

    # 3. Outer billowing layer of curved, slightly cupped leaf-cluster cards
    bm_cards = bmesh.new()
    uv_cards = bm_cards.loops.layers.uv.new("UVMap")

    # Distribute cards proportional to lobe surface area
    weights = [rx * ry + ry * rz + rx * rz for _, rx, ry, rz in lobes]
    total_w = sum(weights)

    for l_idx, (center, rx, ry, rz) in enumerate(lobes):
        c_vec = Vector(center)
        n_cards = max(18, int(round(card_count * (weights[l_idx] / total_w))))
        # Golden spiral distribution on ellipsoid for even, lush coverage without bald spots!
        golden_angle = math.pi * (3.0 - math.sqrt(5.0))
        for i in range(n_cards):
            y_u = 1.0 - (i / max(1, n_cards - 1)) * 1.82  # bias slightly away from bottom-most pole
            y_u = max(-0.85, min(0.98, y_u))
            rad_xz = math.sqrt(max(0.0, 1.0 - y_u * y_u))
            theta = golden_angle * i + rng.uniform(-0.35, 0.35) + l_idx * 1.7

            dir_unit = Vector((math.cos(theta) * rad_xz, math.sin(theta) * rad_xz, y_u)).normalized()
            radial_jitter = rng.uniform(0.84, 1.08)
            pos = c_vec + Vector((dir_unit.x * rx * radial_jitter, dir_unit.y * ry * radial_jitter, dir_unit.z * rz * radial_jitter))

            # Build outward-facing tangent frame + gentle organic tilt
            out_n = Vector((dir_unit.x / max(0.2, rx), dir_unit.y / max(0.2, ry), dir_unit.z / max(0.2, rz))).normalized()
            up_ref = Vector((0, 0, 1)) if abs(out_n.z) < 0.92 else Vector((1, 0, 0))
            tan_u = out_n.cross(up_ref).normalized()
            tan_v = out_n.cross(tan_u).normalized()

            # Random spin around outward normal so cards never look aligned
            spin = rng.uniform(0, 2.0 * math.pi)
            cu, su = math.cos(spin), math.sin(spin)
            u_ax = tan_u * cu - tan_v * su
            v_ax = tan_u * su + tan_v * cu

            sz = rng.uniform(card_size[0], card_size[1])
            half = sz * 0.5
            cup = sz * 0.14  # gentle 3D cupping so cards catch light organically from all angles!

            # 3x3 curved card (4 quads) for soft billowing curvature
            grid = []
            for gy in range(3):
                row = []
                vy = (gy - 1)  # -1, 0, 1
                for gx in range(3):
                    vx = (gx - 1)
                    # Center bulges outward, corners cup softly inward
                    bulge = (1.0 - 0.5 * (vx * vx + vy * vy)) * cup
                    p = pos + u_ax * (vx * half) + v_ax * (vy * half) + out_n * bulge
                    row.append(bm_cards.verts.new(p))
                grid.append(row)

            for gy in range(2):
                for gx in range(2):
                    v00 = grid[gy][gx]
                    v10 = grid[gy][gx + 1]
                    v11 = grid[gy + 1][gx + 1]
                    v01 = grid[gy + 1][gx]
                    f = bm_cards.faces.new((v00, v10, v11, v01))
                    f.smooth = True
                    uvs = (
                        (gx * 0.5, gy * 0.5),
                        ((gx + 1) * 0.5, gy * 0.5),
                        ((gx + 1) * 0.5, (gy + 1) * 0.5),
                        (gx * 0.5, (gy + 1) * 0.5),
                    )
                    for loop, uv in zip(f.loops, uvs):
                        loop[uv_cards].uv = uv

    cards_mesh = bpy.data.meshes.new(name + "_cards_mesh")
    bm_cards.to_mesh(cards_mesh)
    bm_cards.free()
    cards_obj = bpy.data.objects.new(name + "_cards", cards_mesh)
    bpy.context.collection.objects.link(cards_obj)
    cards_obj.data.materials.append(mat_leaf)
    set_smooth(cards_obj)

    # 4. Bake lush vertical & sun-facing painterly vertex-color gradient on both core & cards
    # Sun direction in Godot will be warm afternoon from (+X, +Y, +Z) -> in Blender coords (+X, -Y, +Z)
    sun_dir = Vector((0.55, -0.45, 0.70)).normalized()
    for target_obj, is_core in ((cards_obj, False), (core_obj, True)):
        mesh = target_obj.data
        col_layer = ensure_color_layer(mesh, "Col")
        # Compute centroid for radial gradient
        avg_c = sum((Vector(c) for c, _, _, _ in lobes), Vector((0, 0, 0))) / len(lobes)
        for poly in mesh.polygons:
            for loop_idx in poly.loop_indices:
                v = mesh.vertices[mesh.loops[loop_idx].vertex_index]
                h_t = max(0.0, min(1.0, (v.co.z - z_min) / max(0.1, z_max - z_min)))
                out_dir = (v.co - avg_c).normalized()
                sun_bias = max(0.0, min(1.0, out_dir.dot(sun_dir) * 0.5 + 0.5))
                if is_core:
                    # Inner core is slightly deeper cool shadow-emerald for rich painterly depth
                    r = 0.25 + 0.35 * h_t
                    g = 0.35 + 0.35 * sun_bias
                    b = 0.15  # low outer-rim factor
                else:
                    r = h_t  # vertical height gradient (0=cool underside, 1=warm sunlit crown)
                    g = sun_bias  # sun-facing warmth
                    b = 0.85  # outer leaf-card indicator
                col_layer.data[loop_idx].color = (r, g, b, 1.0)

    # 5. APPLY SPHERICAL NORMAL TRANSFER FROM SMOOTH PROXY HULL!
    for target_obj in (cards_obj, core_obj):
        bpy.ops.object.select_all(action="DESELECT")
        target_obj.select_set(True)
        bpy.context.view_layer.objects.active = target_obj
        mod = target_obj.modifiers.new(name="SphericalNormals", type="DATA_TRANSFER")
        mod.object = hull_obj
        mod.use_loop_data = True
        mod.data_types_loops = {"CUSTOM_NORMAL"}
        mod.loop_mapping = "POLYINTERP_NEAREST"
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Remove temporary proxy hull
    bpy.data.objects.remove(hull_obj, do_unlink=True)
    return [core_obj, cards_obj]


def build_tree_oak_a():
    """Hero Ghibli Stylized Oak Tree A — wide, lush billowing multi-cloud crown."""
    clear_scene()
    mat_bark = make_mat("Mat_OakBark", (0.42, 0.30, 0.21, 1.0), 0.85)
    mat_leaf = make_mat("Mat_OakLeaf", (0.32, 0.65, 0.30, 1.0), 0.72)
    mat_core = make_mat("Mat_OakCore", (0.16, 0.42, 0.28, 1.0), 0.82)

    lobes = [
        ((0.0, 0.0, 4.45), 1.95, 1.85, 1.38),
        ((-1.45, 0.45, 3.65), 1.48, 1.38, 1.12),
        ((1.35, -0.50, 3.80), 1.52, 1.40, 1.15),
        ((0.25, 1.35, 3.75), 1.35, 1.30, 1.05),
        ((-0.45, -1.20, 3.50), 1.30, 1.25, 1.02),
    ]
    branches = [
        (0.58, (-1.2, 0.38, 3.45), 0.20),
        (0.65, (1.15, -0.42, 3.55), 0.19),
        (0.72, (0.20, 1.15, 3.55), 0.17),
        (0.68, (-0.38, -1.05, 3.35), 0.16),
    ]
    trunk = build_stylized_trunk("OakA_Trunk", mat_bark, height=3.85, base_rad=0.44, curve_amp=0.38, branch_specs=branches, seed=11)
    canopy = build_stylized_canopy_with_spherical_normals(
        "OakA_Canopy", mat_leaf, mat_core, lobes, card_count=260, card_size=(1.18, 1.62), seed=11
    )
    export_glb([trunk] + canopy, "tree_stylized_oak_a.glb")


def build_tree_oak_b():
    """Stylized Oak Tree B — leaning, asymmetric storybook silhouette."""
    clear_scene()
    mat_bark = make_mat("Mat_OakBark", (0.42, 0.30, 0.21, 1.0), 0.85)
    mat_leaf = make_mat("Mat_OakLeaf", (0.34, 0.68, 0.30, 1.0), 0.72)
    mat_core = make_mat("Mat_OakCore", (0.16, 0.44, 0.28, 1.0), 0.82)

    lobes = [
        ((0.45, -0.20, 4.15), 1.78, 1.65, 1.30),
        ((-1.25, -0.35, 3.25), 1.42, 1.32, 1.05),
        ((1.55, 0.55, 3.45), 1.32, 1.25, 0.98),
        ((-0.20, 1.15, 3.55), 1.30, 1.22, 1.02),
    ]
    branches = [
        (0.55, (-1.10, -0.30, 3.10), 0.19),
        (0.68, (1.35, 0.45, 3.30), 0.17),
        (0.74, (-0.15, 1.00, 3.40), 0.16),
    ]
    trunk = build_stylized_trunk("OakB_Trunk", mat_bark, height=3.65, base_rad=0.40, curve_amp=0.52, branch_specs=branches, seed=23)
    canopy = build_stylized_canopy_with_spherical_normals(
        "OakB_Canopy", mat_leaf, mat_core, lobes, card_count=230, card_size=(1.12, 1.52), seed=23
    )
    export_glb([trunk] + canopy, "tree_stylized_oak_b.glb")


def build_tree_birch():
    """Stylized Sunlit Autumn Birch — slender curved creamy trunk + radiant golden-amber leaf clouds."""
    clear_scene()
    mat_bark = make_mat("Mat_BirchBark", (0.90, 0.86, 0.78, 1.0), 0.78)
    mat_leaf = make_mat("Mat_BirchLeaf", (0.94, 0.68, 0.18, 1.0), 0.68)
    mat_core = make_mat("Mat_BirchCore", (0.72, 0.36, 0.12, 1.0), 0.80)

    lobes = [
        ((0.25, 0.15, 4.95), 1.35, 1.28, 1.22),
        ((-0.95, 0.45, 4.05), 1.18, 1.12, 1.02),
        ((1.05, -0.40, 4.20), 1.15, 1.08, 1.00),
        ((0.05, -0.85, 3.55), 1.05, 1.00, 0.92),
    ]
    branches = [
        (0.56, (-0.82, 0.38, 3.85), 0.13),
        (0.64, (0.92, -0.35, 4.00), 0.12),
        (0.52, (0.04, -0.75, 3.45), 0.11),
    ]
    trunk = build_stylized_trunk("Birch_Trunk", mat_bark, height=4.45, base_rad=0.26, curve_amp=0.48, branch_specs=branches, seed=37)
    canopy = build_stylized_canopy_with_spherical_normals(
        "Birch_Canopy", mat_leaf, mat_core, lobes, card_count=220, card_size=(0.98, 1.38), seed=37
    )
    export_glb([trunk] + canopy, "tree_stylized_birch.glb")


def build_tree_pine():
    """Stylized Alpine Spruce/Pine — tiered sculpted painterly foliage skirts + Spherical Normal Transfer."""
    clear_scene()
    mat_bark = make_mat("Mat_PineBark", (0.36, 0.25, 0.18, 1.0), 0.88)
    mat_leaf = make_mat("Mat_PineLeaf", (0.20, 0.48, 0.36, 1.0), 0.74)
    mat_core = make_mat("Mat_PineCore", (0.10, 0.28, 0.26, 1.0), 0.84)

    # Tiered conical-cloud lobes
    lobes = [
        ((0.0, 0.0, 2.25), 1.65, 1.65, 0.85),
        ((0.08, -0.05, 3.40), 1.35, 1.35, 0.82),
        ((-0.05, 0.06, 4.45), 1.02, 1.02, 0.78),
        ((0.02, 0.0, 5.35), 0.65, 0.65, 0.72),
    ]
    trunk = build_stylized_trunk("Pine_Trunk", mat_bark, height=4.85, base_rad=0.30, curve_amp=0.16, branch_specs=None, seed=53)
    canopy = build_stylized_canopy_with_spherical_normals(
        "Pine_Canopy", mat_leaf, mat_core, lobes, card_count=240, card_size=(0.92, 1.28), seed=53
    )
    export_glb([trunk] + canopy, "tree_stylized_pine.glb")


def build_chiseled_rock(name, mat, scale_xyz=(2.0, 1.6, 1.5), subdiv=3, decimate_ratio=0.22, bevel_width=0.06, seed=100, flat_top=False):
    """
    Hand-Sculpted Chiseled Beveled Stylized Rock/Cliff (Zelda: BotW / Genshin / Civ VI craft):
    - Displaces with layered angular Voronoi-like ridges + flat strata planes
    - Decimates into bold, readable planar facets
    - Bevels every chiseled edge cleanly
    - Bakes RGB Vertex Colors:
        R = Edge Curvature / Convexity (for warm sunlit chiseled edge highlights!)
        G = Upward Moss Mask (for velvety stylized emerald moss caps!)
        B = Crevice AO (for cool slate-lavender shadow crevices!)
    """
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)

    # Random plane-slicing normals for crisp geological strata & chiseled faces
    planes = []
    for _ in range(9):
        n = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.7, 1.0))).normalized()
        d = rng.uniform(0.62, 0.92)
        planes.append((n, d))

    offset_n = Vector((seed * 1.7, seed * 0.9, seed * 2.3))
    for v in bm.verts:
        p = v.co.copy()
        # Apply chiseled planar flattening
        for n, d in planes:
            proj = p.dot(n)
            if proj > d:
                p -= n * (proj - d) * 0.78
        # Subtle layered strata ridge noise
        strata = math.sin(p.z * 7.5 + noise.noise(p * 1.8 + offset_n) * 1.8) * 0.06
        crag = noise.noise(p * 2.2 + offset_n) * 0.16
        p += p.normalized() * (strata + crag)
        if flat_top and p.z > 0.45:
            p.z = 0.45 + (p.z - 0.45) * 0.25
        v.co = Vector((p.x * scale_xyz[0], p.y * scale_xyz[1], p.z * scale_xyz[2]))

    mesh = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    # Decimate into bold sculptural planar facets
    mod_dec = obj.modifiers.new(name="FacetDecimate", type="DECIMATE")
    mod_dec.ratio = decimate_ratio
    bpy.ops.object.modifier_apply(modifier=mod_dec.name)

    # Clean stylized chamfer bevel on sharp edges
    mod_bev = obj.modifiers.new(name="ChiselBevel", type="BEVEL")
    mod_bev.width = bevel_width
    mod_bev.segments = 1
    mod_bev.limit_method = "ANGLE"
    mod_bev.angle_limit = math.radians(22.0)
    bpy.ops.object.modifier_apply(modifier=mod_bev.name)

    # Recalculate normals & compute RGB Curvature / Moss / AO vertex colors
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    bm.verts.ensure_lookup_table()

    # Compute per-vertex convexity (R) and crevice AO (B)
    vert_curv = {}
    vert_ao = {}
    for v in bm.verts:
        if not v.link_edges:
            vert_curv[v.index] = 0.0
            vert_ao[v.index] = 1.0
            continue
        convex_sum = 0.0
        concave_sum = 0.0
        for e in v.link_edges:
            if len(e.link_faces) == 2:
                f0, f1 = e.link_faces
                ang = f0.normal.angle(f1.normal, 0.0)
                other = e.other_vert(v)
                # Check convex vs concave
                mid = (f0.calc_center_median() + f1.calc_center_median()) * 0.5
                edge_mid = (v.co + other.co) * 0.5
                if (edge_mid - mid).dot(v.normal) > 0:
                    convex_sum += ang
                else:
                    concave_sum += ang
        deg = max(1, len(v.link_edges))
        vert_curv[v.index] = min(1.0, (convex_sum / deg) * 1.45)
        vert_ao[v.index] = max(0.15, 1.0 - min(0.85, (concave_sum / deg) * 1.6))

    # Generate box-projected UVs
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co * 0.35
            if az >= ax and az >= ay:
                loop[uv_layer].uv = (co.x, co.y)
            elif ax >= ay:
                loop[uv_layer].uv = (co.y, co.z)
            else:
                loop[uv_layer].uv = (co.x, co.z)

    bm.to_mesh(obj.data)
    bm.free()

    mesh = obj.data
    col_layer = ensure_color_layer(mesh, "Col")
    z_coords = [v.co.z for v in mesh.vertices]
    z_min, z_max = min(z_coords), max(z_coords)
    for poly in mesh.polygons:
        fn = poly.normal
        for loop_idx in poly.loop_indices:
            v_idx = mesh.loops[loop_idx].vertex_index
            v = mesh.vertices[v_idx]
            h_t = (v.co.z - z_min) / max(0.1, z_max - z_min)
            # Moss grows on upward-facing ledges
            moss = max(0.0, min(1.0, (fn.z - 0.52) / 0.38)) * (0.45 + 0.55 * h_t)
            curv = vert_curv.get(v_idx, 0.0)
            ao = vert_ao.get(v_idx, 1.0) * (0.55 + 0.45 * h_t)
            col_layer.data[loop_idx].color = (curv, moss, ao, 1.0)

    # Keep crisp planar facet shading with smooth-beveled edges via weighted/flat normals
    set_flat(obj)
    return obj


def build_all_rocks():
    # 1. Tall Alpine Crag
    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    c1 = build_chiseled_rock("Cliff_Crag_Main", mat_rock, scale_xyz=(2.6, 2.2, 3.6), subdiv=3, decimate_ratio=0.18, bevel_width=0.09, seed=101)
    c2 = build_chiseled_rock("Cliff_Crag_Buttress", mat_rock, scale_xyz=(1.9, 1.8, 2.2), subdiv=3, decimate_ratio=0.20, bevel_width=0.08, seed=102)
    c2.location = (1.6, 0.7, -0.5)
    export_glb([c1, c2], "cliff_stylized_crag.glb")

    # 2. Waterfall Cliff Twin Framing Pillars (leaves a dramatic center channel for the waterfall!)
    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    left = build_chiseled_rock("Waterfall_LeftWall", mat_rock, scale_xyz=(2.3, 2.1, 3.4), subdiv=3, decimate_ratio=0.19, bevel_width=0.09, seed=201, flat_top=True)
    left.location = (-2.25, 0.0, 0.2)
    right = build_chiseled_rock("Waterfall_RightWall", mat_rock, scale_xyz=(2.3, 2.0, 3.2), subdiv=3, decimate_ratio=0.19, bevel_width=0.09, seed=202, flat_top=True)
    right.location = (2.25, 0.1, 0.1)
    back = build_chiseled_rock("Waterfall_BackSpill", mat_rock, scale_xyz=(1.9, 1.3, 2.75), subdiv=3, decimate_ratio=0.22, bevel_width=0.08, seed=203, flat_top=True)
    back.location = (0.0, -0.85, -0.05)
    export_glb([left, right, back], "cliff_stylized_waterfall.glb")

    # 3. Broad Terraced Ledge
    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    ledge = build_chiseled_rock("Cliff_Ledge", mat_rock, scale_xyz=(2.8, 1.9, 1.45), subdiv=3, decimate_ratio=0.20, bevel_width=0.07, seed=301, flat_top=True)
    export_glb([ledge], "cliff_stylized_ledge.glb")

    # 4. Mossy Boulders A & B + Stepping Stone
    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    ba = build_chiseled_rock("Boulder_A", mat_rock, scale_xyz=(0.95, 0.80, 0.68), subdiv=3, decimate_ratio=0.24, bevel_width=0.045, seed=401)
    export_glb([ba], "boulder_stylized_a.glb")

    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    bb = build_chiseled_rock("Boulder_B", mat_rock, scale_xyz=(1.25, 0.85, 0.78), subdiv=3, decimate_ratio=0.22, bevel_width=0.05, seed=402)
    export_glb([bb], "boulder_stylized_b.glb")

    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    ss = build_chiseled_rock("Stepping_Stone", mat_rock, scale_xyz=(0.68, 0.56, 0.24), subdiv=3, decimate_ratio=0.26, bevel_width=0.035, seed=403, flat_top=True)
    export_glb([ss], "stepping_stone.glb")


def build_fallen_log_toadstools():
    """Charming mossy fallen oak log with cute hand-painted red-spotted Ghibli toadstools."""
    clear_scene()
    mat_bark = make_mat("Mat_LogBark", (0.40, 0.28, 0.19, 1.0), 0.86)
    mat_moss = make_mat("Mat_LogMoss", (0.28, 0.62, 0.24, 1.0), 0.88)
    mat_stem = make_mat("Mat_ShroomStem", (0.95, 0.90, 0.78, 1.0), 0.72)
    mat_cap = make_mat("Mat_ShroomCap", (0.86, 0.18, 0.16, 1.0), 0.55)
    mat_spot = make_mat("Mat_ShroomSpot", (0.98, 0.96, 0.88, 1.0), 0.60)

    # Curved fallen log lying along X
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    pts = [
        Vector((-1.35, -0.10, 0.24)),
        Vector((-0.55, 0.04, 0.26)),
        Vector((0.35, 0.08, 0.24)),
        Vector((1.25, -0.06, 0.22)),
    ]
    rads = [0.34, 0.29, 0.26, 0.22]
    add_tube_branch(bm, uv, pts, rads, sides=12, v_scale=0.8)
    # Stubby broken side branch
    add_tube_branch(bm, uv, [Vector((0.25, 0.06, 0.30)), Vector((0.55, 0.38, 0.56))], [0.12, 0.07], sides=8, v_scale=0.9)
    log_mesh = bpy.data.meshes.new("FallenLog_mesh")
    bm.to_mesh(log_mesh)
    bm.free()
    # Vertex colors for moss on top of log
    col_layer = ensure_color_layer(log_mesh, "Col")
    for poly in log_mesh.polygons:
        moss = max(0.0, min(1.0, (poly.normal.z - 0.35) / 0.55))
        for li in poly.loop_indices:
            col_layer.data[li].color = (0.7, moss, 0.8, 1.0)
    log_obj = bpy.data.objects.new("FallenLog", log_mesh)
    bpy.context.collection.objects.link(log_obj)
    log_obj.data.materials.append(mat_bark)
    set_smooth(log_obj)

    # Soft mossy cushion blanket draped over center of log
    bm_m = bmesh.new()
    for mx, my, mz, sx, sy, sz in [
        (-0.35, 0.03, 0.48, 0.48, 0.26, 0.10),
        (0.18, 0.06, 0.46, 0.42, 0.24, 0.09),
        (-0.85, -0.05, 0.48, 0.32, 0.22, 0.09),
    ]:
        mat_t = Matrix.Translation((mx, my, mz)) @ Matrix.Diagonal((sx, sy, sz, 1.0))
        bmesh.ops.create_icosphere(bm_m, subdivisions=2, radius=1.0, matrix=mat_t)
    moss_mesh = bpy.data.meshes.new("LogMoss_mesh")
    bm_m.to_mesh(moss_mesh)
    bm_m.free()
    moss_obj = bpy.data.objects.new("LogMoss", moss_mesh)
    bpy.context.collection.objects.link(moss_obj)
    moss_obj.data.materials.append(mat_moss)
    set_smooth(moss_obj)

    # 7 cute red-capped toadstools with cream spots!
    shroom_specs = [
        (-0.22, 0.08, 0.50, 0.18, 0.15, (0.08, -0.10, 0)),
        (-0.04, 0.16, 0.46, 0.13, 0.11, (-0.12, 0.15, 0.4)),
        (-0.40, -0.04, 0.48, 0.12, 0.10, (0.14, 0.08, 1.1)),
        (0.45, -0.22, 0.04, 0.22, 0.18, (0.05, 0.10, 0.8)),
        (0.64, -0.16, 0.03, 0.15, 0.12, (-0.10, -0.08, 1.8)),
        (0.32, -0.34, 0.03, 0.11, 0.09, (0.15, -0.12, 2.5)),
        (-0.92, 0.24, 0.04, 0.16, 0.13, (-0.08, 0.12, 0.3)),
    ]
    bm_stems = bmesh.new()
    bm_caps = bmesh.new()
    bm_spots = bmesh.new()
    rng = random.Random(707)

    for sx, sy, sz, height, cap_r, rot in shroom_specs:
        rot_m = Euler(rot).to_matrix().to_4x4()
        base_m = Matrix.Translation((sx, sy, sz)) @ rot_m

        # Curved plump stem
        bmesh.ops.create_cone(
            bm_stems,
            cap_ends=True,
            cap_tris=False,
            segments=10,
            radius1=cap_r * 0.36,
            radius2=cap_r * 0.24,
            depth=height,
            matrix=base_m @ Matrix.Translation((0, 0, height * 0.5)),
        )
        # Cute domed toadstool cap
        cap_res = bmesh.ops.create_icosphere(
            bm_caps,
            subdivisions=2,
            radius=1.0,
            matrix=Matrix.Identity(4),
        )
        for v in cap_res["verts"]:
            if v.co.z < 0:
                v.co.z *= 0.22
            else:
                v.co.z *= 0.72
            v.co.x *= cap_r
            v.co.y *= cap_r
            v.co.z *= cap_r
            v.co = base_m @ (v.co + Vector((0, 0, height * 0.96)))

        # 5 cream spots per cap
        for sp_i in range(5):
            ang = (sp_i / 5.0) * 2.0 * math.pi + rng.uniform(-0.3, 0.3)
            elev = rng.uniform(0.32, 0.65)
            sp_pos = Vector((
                math.cos(ang) * cap_r * (1.0 - elev * 0.55),
                math.sin(ang) * cap_r * (1.0 - elev * 0.55),
                height * 0.96 + cap_r * elev * 0.72,
            ))
            bmesh.ops.create_icosphere(
                bm_spots,
                subdivisions=1,
                radius=cap_r * 0.16,
                matrix=base_m @ Matrix.Translation(sp_pos),
            )

    objs = [log_obj, moss_obj]
    for oname, bm_part, mat_p in (
        ("Toadstool_Stems", bm_stems, mat_stem),
        ("Toadstool_Caps", bm_caps, mat_cap),
        ("Toadstool_Spots", bm_spots, mat_spot),
    ):
        m = bpy.data.meshes.new(oname + "_mesh")
        bm_part.to_mesh(m)
        bm_part.free()
        o = bpy.data.objects.new(oname, m)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat_p)
        set_smooth(o)
        objs.append(o)

    export_glb(objs, "fallen_log_toadstools.glb")


def build_wild_grapevine():
    """Stylized Wild Grapevine (100% natural — creeping gnarled vine over mossy rock + lush leaves + jewel amethyst grapes!)."""
    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.52, 0.51, 0.54, 1.0), 0.84)
    mat_vine = make_mat("Mat_VineWood", (0.38, 0.26, 0.18, 1.0), 0.85)
    mat_leaf = make_mat("Mat_VineLeaf", (0.28, 0.62, 0.26, 1.0), 0.70)
    mat_grape = make_mat("Mat_WildGrape", (0.36, 0.12, 0.52, 1.0), 0.32)

    # Mossy support boulder
    rock = build_chiseled_rock("Vine_Rock", mat_rock, scale_xyz=(1.05, 0.78, 0.88), subdiv=3, decimate_ratio=0.22, bevel_width=0.05, seed=555)
    rock.location = (0.0, 0.0, 0.42)

    # Gnarled twisted vines climbing over the boulder
    bm_v = bmesh.new()
    uv_v = bm_v.loops.layers.uv.new("UVMap")
    vine_paths = [
        [Vector((-0.95, 0.25, 0.0)), Vector((-0.65, 0.48, 0.68)), Vector((0.0, 0.35, 1.25)), Vector((0.68, 0.20, 1.05)), Vector((0.95, -0.15, 0.48))],
        [Vector((0.85, -0.35, 0.0)), Vector((0.55, -0.45, 0.72)), Vector((-0.10, -0.25, 1.22)), Vector((-0.72, -0.10, 0.88))],
    ]
    for path in vine_paths:
        add_tube_branch(bm_v, uv_v, path, [0.075, 0.062, 0.052, 0.042, 0.030][:len(path)], sides=7, v_scale=1.2)
    vm = bpy.data.meshes.new("Vine_Stems_mesh")
    bm_v.to_mesh(vm)
    bm_v.free()
    v_obj = bpy.data.objects.new("Vine_Stems", vm)
    bpy.context.collection.objects.link(v_obj)
    v_obj.data.materials.append(mat_vine)
    set_smooth(v_obj)

    # Lush sculpted vine leaf cushions along the top
    bm_l = bmesh.new()
    rng = random.Random(556)
    for _ in range(34):
        ang = rng.uniform(0, 2.0 * math.pi)
        rad = rng.uniform(0.15, 0.95)
        z = rng.uniform(0.65, 1.38)
        pos = Vector((math.cos(ang) * rad, math.sin(ang) * rad * 0.75, z))
        rot_m = Euler((rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6), rng.uniform(0, 6.28))).to_matrix().to_4x4()
        sc = rng.uniform(0.18, 0.30)
        bmesh.ops.create_icosphere(
            bm_l, subdivisions=1, radius=1.0,
            matrix=Matrix.Translation(pos) @ rot_m @ Matrix.Diagonal((sc, sc * 0.82, sc * 0.24, 1.0))
        )
    lm = bpy.data.meshes.new("Vine_Leaves_mesh")
    bm_l.to_mesh(lm)
    bm_l.free()
    l_obj = bpy.data.objects.new("Vine_Leaves", lm)
    bpy.context.collection.objects.link(l_obj)
    l_obj.data.materials.append(mat_leaf)
    set_smooth(l_obj)

    # 6 Hanging clusters of jewel-like amethyst wild grapes!
    bm_g = bmesh.new()
    cluster_anchors = [
        Vector((-0.52, 0.56, 0.92)),
        Vector((0.15, 0.54, 1.08)),
        Vector((0.68, 0.38, 0.90)),
        Vector((-0.38, -0.48, 0.96)),
        Vector((0.35, -0.52, 0.88)),
        Vector((0.88, -0.10, 0.65)),
    ]
    for anc in cluster_anchors:
        for row in range(4):
            n_berries = 4 - row
            for b in range(n_berries):
                ba = (b / max(1, n_berries)) * 2.0 * math.pi + row * 0.8
                br = 0.055 * (1.0 - row * 0.22)
                bp = anc + Vector((math.cos(ba) * br, math.sin(ba) * br, -row * 0.068))
                bmesh.ops.create_icosphere(bm_g, subdivisions=1, radius=0.048, matrix=Matrix.Translation(bp))
    gm = bpy.data.meshes.new("Vine_Grapes_mesh")
    bm_g.to_mesh(gm)
    bm_g.free()
    g_obj = bpy.data.objects.new("Vine_Grapes", gm)
    bpy.context.collection.objects.link(g_obj)
    g_obj.data.materials.append(mat_grape)
    set_smooth(g_obj)

    export_glb([rock, v_obj, l_obj, g_obj], "wild_grapevine.glb")


def build_gold_crystal_rock():
    """Dramatic chiseled slate rock embedded with faceted, luminous warm-gold hexagonal crystal clusters."""
    clear_scene()
    mat_rock = make_mat("Mat_StylizedRock", (0.36, 0.37, 0.42, 1.0), 0.82)
    mat_gold = make_mat("Mat_GoldCrystal", (1.0, 0.78, 0.18, 1.0), 0.20)

    rock = build_chiseled_rock("Gold_HostRock", mat_rock, scale_xyz=(1.35, 1.15, 0.92), subdiv=3, decimate_ratio=0.20, bevel_width=0.05, seed=666)
    rock.location = (0.0, 0.0, 0.35)

    bm_c = bmesh.new()
    crystal_specs = [
        ((0.0, 0.0, 0.72), 0.24, 1.25, (0.08, -0.10, 0.2)),
        ((-0.42, 0.22, 0.60), 0.18, 0.92, (0.28, -0.25, 1.0)),
        ((0.45, -0.18, 0.58), 0.19, 0.98, (-0.22, 0.30, 2.1)),
        ((0.18, 0.44, 0.54), 0.15, 0.76, (-0.32, -0.15, 0.7)),
        ((-0.35, -0.36, 0.52), 0.14, 0.70, (0.25, 0.28, 3.0)),
        ((0.68, 0.26, 0.42), 0.13, 0.62, (-0.35, 0.38, 1.5)),
        ((-0.65, -0.05, 0.44), 0.12, 0.58, (0.38, -0.20, 4.2)),
    ]
    for pos, rad, h, rot in crystal_specs:
        m = Matrix.Translation(pos) @ Euler(rot).to_matrix().to_4x4()
        # Hexagonal prism body + pyramidal tip
        verts_bot = []
        verts_mid = []
        for s in range(6):
            ang = (s / 6.0) * 2.0 * math.pi
            vb = bm_c.verts.new(m @ Vector((math.cos(ang) * rad, math.sin(ang) * rad, -0.15)))
            vm = bm_c.verts.new(m @ Vector((math.cos(ang) * rad * 0.86, math.sin(ang) * rad * 0.86, h * 0.72)))
            verts_bot.append(vb)
            verts_mid.append(vm)
        v_tip = bm_c.verts.new(m @ Vector((0, 0, h)))
        for s in range(6):
            sn = (s + 1) % 6
            bm_c.faces.new((verts_bot[s], verts_bot[sn], verts_mid[sn], verts_mid[s]))
            bm_c.faces.new((verts_mid[s], verts_mid[sn], v_tip))

    cm = bpy.data.meshes.new("Gold_Crystals_mesh")
    bm_c.to_mesh(cm)
    bm_c.free()
    c_obj = bpy.data.objects.new("Gold_Crystals", cm)
    bpy.context.collection.objects.link(c_obj)
    c_obj.data.materials.append(mat_gold)
    set_flat(c_obj)

    export_glb([rock, c_obj], "gold_crystal_rock.glb")


def build_wildflower_clump(filename, petal_color_a, petal_color_b, seed=800):
    """Charming stylized wildflower clump with arched stems, leaves, and colorful blossoms."""
    clear_scene()
    rng = random.Random(seed)
    mat_stem = make_mat("Mat_FlowerStem", (0.28, 0.58, 0.22, 1.0), 0.78)
    mat_p1 = make_mat("Mat_PetalA", petal_color_a, 0.62)
    mat_p2 = make_mat("Mat_PetalB", petal_color_b, 0.62)
    mat_ctr = make_mat("Mat_FlowerCenter", (1.0, 0.84, 0.22, 1.0), 0.55)

    bm_s = bmesh.new()
    bm_pa = bmesh.new()
    bm_pb = bmesh.new()
    bm_c = bmesh.new()
    uv_s = bm_s.loops.layers.uv.new("UVMap")

    for i in range(9):
        ang = (i / 9.0) * 2.0 * math.pi + rng.uniform(-0.3, 0.3)
        rad = rng.uniform(0.06, 0.32)
        h = rng.uniform(0.24, 0.48)
        bx, by = math.cos(ang) * rad * 0.45, math.sin(ang) * rad * 0.45
        tx, ty = math.cos(ang) * rad, math.sin(ang) * rad
        add_tube_branch(
            bm_s, uv_s,
            [Vector((bx, by, -0.02)), Vector(((bx + tx) * 0.5, (by + ty) * 0.5, h * 0.58)), Vector((tx, ty, h))],
            [0.014, 0.011, 0.008], sides=5
        )
        bm_p = bm_pa if (i % 2 == 0) else bm_pb
        tip = Vector((tx, ty, h))
        # 5 stylized rounded petals
        p_sz = rng.uniform(0.055, 0.085)
        for p in range(5):
            pa = (p / 5.0) * 2.0 * math.pi + rng.uniform(-0.15, 0.15)
            pm = Matrix.Translation(tip + Vector((math.cos(pa) * p_sz * 0.85, math.sin(pa) * p_sz * 0.85, 0.01))) @ \
                 Euler((0.18, 0, pa)).to_matrix().to_4x4() @ Matrix.Diagonal((p_sz, p_sz * 0.68, p_sz * 0.25, 1.0))
            bmesh.ops.create_icosphere(bm_p, subdivisions=1, radius=1.0, matrix=pm)
        bmesh.ops.create_icosphere(bm_c, subdivisions=1, radius=p_sz * 0.45, matrix=Matrix.Translation(tip + Vector((0, 0, 0.02))))

    objs = []
    for oname, bm_x, mat_x in (
        ("Flower_Stems", bm_s, mat_stem),
        ("Flower_PetalsA", bm_pa, mat_p1),
        ("Flower_PetalsB", bm_pb, mat_p2),
        ("Flower_Centers", bm_c, mat_ctr),
    ):
        m = bpy.data.meshes.new(oname + "_mesh")
        bm_x.to_mesh(m)
        bm_x.free()
        o = bpy.data.objects.new(oname, m)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat_x)
        set_smooth(o)
        objs.append(o)
    export_glb(objs, filename)


def build_fern_and_water_plants():
    """Stylized woodland fern, lily pads with lotus blossoms, and waterside cattail reeds."""
    # 1. Woodland Fern
    clear_scene()
    mat_fern = make_mat("Mat_Fern", (0.24, 0.60, 0.26, 1.0), 0.72)
    bm = bmesh.new()
    for i in range(9):
        ang = (i / 9.0) * 2.0 * math.pi + (i % 2) * 0.15
        length = 0.65 + (i % 3) * 0.14
        dx, dy = math.cos(ang), math.sin(ang)
        sx, sy = -dy, dx
        prev_l = prev_r = None
        segs = 6
        for s in range(segs + 1):
            t = s / segs
            r = t * length
            z = math.sin(t * math.pi * 0.78) * 0.34 + 0.03
            w = math.sin(t * math.pi) * 0.16 * (1.0 - 0.2 * t)
            vl = bm.verts.new(Vector((dx * r + sx * w, dy * r + sy * w, z)))
            vr = bm.verts.new(Vector((dx * r - sx * w, dy * r - sy * w, z)))
            if prev_l is not None:
                f = bm.faces.new((prev_l, prev_r, vr, vl))
                f.smooth = True
            prev_l, prev_r = vl, vr
    fm = bpy.data.meshes.new("Fern_mesh")
    bm.to_mesh(fm)
    bm.free()
    fo = bpy.data.objects.new("Fern", fm)
    bpy.context.collection.objects.link(fo)
    fo.data.materials.append(mat_fern)
    set_smooth(fo)
    export_glb([fo], "fern_stylized.glb")

    # 2. Lily Pad + Lotus Blossom
    clear_scene()
    mat_pad = make_mat("Mat_LilyPad", (0.24, 0.58, 0.30, 1.0), 0.65)
    mat_lotus = make_mat("Mat_Lotus", (0.98, 0.80, 0.86, 1.0), 0.52)
    bm_p = bmesh.new()
    for px, py, rad, rot_z in [(0.0, 0.0, 0.32, 0.2), (0.42, 0.24, 0.24, 2.1), (-0.34, 0.30, 0.20, 4.0)]:
        # Notched circular lily pad
        ctr = bm_p.verts.new(Vector((px, py, 0.015)))
        ring = []
        steps = 14
        for s in range(steps):
            a = rot_z + 0.22 + (s / (steps - 1)) * (2.0 * math.pi - 0.44)
            ring.append(bm_p.verts.new(Vector((px + math.cos(a) * rad, py + math.sin(a) * rad, 0.022))))
        for s in range(steps - 1):
            bm_p.faces.new((ctr, ring[s], ring[s + 1]))
    pm = bpy.data.meshes.new("LilyPads_mesh")
    bm_p.to_mesh(pm)
    bm_p.free()
    po = bpy.data.objects.new("LilyPads", pm)
    bpy.context.collection.objects.link(po)
    po.data.materials.append(mat_pad)
    set_smooth(po)

    bm_l = bmesh.new()
    for p in range(7):
        pa = (p / 7.0) * 2.0 * math.pi
        m = Matrix.Translation((math.cos(pa) * 0.07, math.sin(pa) * 0.07, 0.06)) @ \
            Euler((0.45, 0, pa)).to_matrix().to_4x4() @ Matrix.Diagonal((0.08, 0.045, 0.02, 1.0))
        bmesh.ops.create_icosphere(bm_l, subdivisions=1, radius=1.0, matrix=m)
    lm = bpy.data.meshes.new("Lotus_mesh")
    bm_l.to_mesh(lm)
    bm_l.free()
    lo = bpy.data.objects.new("Lotus", lm)
    bpy.context.collection.objects.link(lo)
    lo.data.materials.append(mat_lotus)
    set_smooth(lo)
    export_glb([po, lo], "lilypad_lotus.glb")

    # 3. Cattail Reeds
    clear_scene()
    mat_reed = make_mat("Mat_Reed", (0.30, 0.56, 0.24, 1.0), 0.78)
    mat_head = make_mat("Mat_Cattail", (0.38, 0.22, 0.14, 1.0), 0.88)
    bm_r = bmesh.new()
    bm_h = bmesh.new()
    uv_r = bm_r.loops.layers.uv.new("UVMap")
    rng = random.Random(901)
    for i in range(7):
        ang = (i / 7.0) * 2.0 * math.pi
        ox, oy = math.cos(ang) * rng.uniform(0.04, 0.18), math.sin(ang) * rng.uniform(0.04, 0.18)
        h = rng.uniform(0.75, 1.25)
        lean_x, lean_y = ox * 1.4, oy * 1.4
        add_tube_branch(
            bm_r, uv_r,
            [Vector((ox, oy, -0.05)), Vector((ox + lean_x * 0.4, oy + lean_y * 0.4, h * 0.55)), Vector((ox + lean_x, oy + lean_y, h))],
            [0.018, 0.014, 0.008], sides=5
        )
        if i < 4:
            bmesh.ops.create_cone(
                bm_h, cap_ends=True, segments=8, radius1=0.028, radius2=0.026, depth=0.18,
                matrix=Matrix.Translation((ox + lean_x * 0.82, oy + lean_y * 0.82, h * 0.82))
            )
    rm = bpy.data.meshes.new("Reeds_mesh")
    bm_r.to_mesh(rm)
    bm_r.free()
    ro = bpy.data.objects.new("Reeds", rm)
    bpy.context.collection.objects.link(ro)
    ro.data.materials.append(mat_reed)
    set_smooth(ro)

    hm = bpy.data.meshes.new("Cattails_mesh")
    bm_h.to_mesh(hm)
    bm_h.free()
    ho = bpy.data.objects.new("Cattails", hm)
    bpy.context.collection.objects.link(ho)
    ho.data.materials.append(mat_head)
    set_smooth(ho)
    export_glb([ro, ho], "cattail_reed.glb")


if __name__ == "__main__":
    print("=== Building Civitas 3 Ansatz B Stylized Painterly 3D Assets ===")
    build_tree_oak_a()
    build_tree_oak_b()
    build_tree_birch()
    build_tree_pine()
    build_all_rocks()
    build_fallen_log_toadstools()
    build_wild_grapevine()
    build_gold_crystal_rock()
    build_wildflower_clump("wildflower_clump_a.glb", (1.0, 0.88, 0.24, 1.0), (0.98, 0.96, 0.90, 1.0), seed=801)
    build_wildflower_clump("wildflower_clump_b.glb", (0.68, 0.56, 0.98, 1.0), (0.98, 0.56, 0.68, 1.0), seed=802)
    build_fern_and_water_plants()
    print("=== ALL STYLIZED ASSETS GENERATED SUCCESSFULLY ===")
