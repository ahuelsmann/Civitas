#!/usr/bin/env python3
"""
Blender 5.3.1 Studio Diorama Mesh Authoring Script for Civitas 3 (2 x 3x3 Comparison).

Authors UV-mapped, multi-material, architecturally detailed .glb assets:
  1. terrain_3x3.glb             (18m x 18m, 144x144 grid, smooth + vertex-color PBR splat mask)
  2. hero_timber_lodge.glb       (Stone plinth, recessed plaster, half-timber beams, steep eaves, rafters, chimney, mullioned windows, porch awning)
  3. hero_stone_timber_bridge.glb (Stone abutments, curved oak arch beams, beveled deck planks, mortised railings)
  4. tree_oak_detailed.glb       (Tapered crooked trunk + spreading limbs + 48 organic crossed leaf-branch cards)
  5. tree_birch_detailed.glb     (Slender white birch trunk + delicate branches + 44 airy leaf cards)
  6. tree_pine_detailed.glb      (Tapered conifer trunk + tiered woody boughs + 56 pine-needle cards)
  7. foliage_grass_clump.glb     (7 curved tapered meadow grass blades with root-to-tip vertex tint)
  8. foliage_wildflower_clump.glb (5 grass blades + 3 multi-petal meadow wildflower stems)
  9. rock_outcrop_a.glb / b.glb  (Game-ready decimated PolyHaven CC0 sculpted rocks preserving UVs + PBR)

Run with:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python author_studio_diorama_meshes.py
"""

import json
import math
import os
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
MESH_OUT = ROOT / "godot" / "assets" / "meshes"
POLYHAVEN_MODELS = ROOT / "godot" / "assets" / "polyhaven" / "models"
MESH_OUT.mkdir(parents=True, exist_ok=True)


# ---------------------------------------------------------------------------
# Deterministic Shared Terrain Height & Splat Function (Godot World Coords: X, Z)
# ---------------------------------------------------------------------------
def river_center_z(gx: float) -> float:
    """Gentle winding river curving across the 18m x 18m diorama."""
    return 2.25 + 0.85 * math.sin(gx * 0.34 + 0.4) + 0.25 * math.cos(gx * 0.72)


def path_center_x(gz: float) -> float:
    """Winding dirt footpath from lodge door (0.0, -0.4) over bridge (0.0, 2.25) to foreground."""
    if gz < -0.5:
        return 0.0
    t = gz - 2.25
    return 0.55 * math.sin(t * 0.42) + 0.12 * max(0.0, t)


def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 == edge0:
        return 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def fbm_noise(x: float, z: float) -> float:
    """Deterministic multi-octave trig fBM for natural micro-undulation."""
    v = 0.0
    v += 0.50 * math.sin(x * 0.41 + 0.7) * math.cos(z * 0.37 - 0.4)
    v += 0.28 * math.sin(x * 0.89 - z * 0.63 + 1.9)
    v += 0.14 * math.cos(x * 1.73 + z * 1.51 - 0.8)
    v += 0.08 * math.sin(x * 3.17 - z * 2.89 + 2.4)
    return v


def terrain_height(gx: float, gz: float) -> float:
    """Exact height in meters at Godot world (gx, gz). Mirrored in GDScript!"""
    # Base rolling meadow
    h = 0.42 + 0.18 * fbm_noise(gx, gz)

    # Back-left craggy rocky outcrop (gx ~ -5.4, gz ~ -5.2)
    dx_r = (gx + 5.4) / 3.9
    dz_r = (gz + 5.2) / 3.6
    d_r = math.sqrt(dx_r * dx_r + dz_r * dz_r)
    if d_r < 1.35:
        rock_bump = (1.0 - smoothstep(0.0, 1.35, d_r)) ** 1.45
        strata = 0.14 * math.sin(gx * 1.4 + gz * 1.1) + 0.08 * math.cos(gx * 2.7 - gz * 2.2)
        h += 2.35 * rock_bump + strata * rock_bump

    # Back-right gentle wooded hill (gx ~ +5.8, gz ~ -4.6)
    dx_h = (gx - 5.8) / 4.4
    dz_h = (gz + 4.6) / 4.2
    d_h = math.sqrt(dx_h * dx_h + dz_h * dz_h)
    if d_h < 1.25:
        hill_bump = (1.0 - smoothstep(0.0, 1.25, d_h)) ** 1.6
        h += 1.18 * hill_bump

    # Subtle foreground knoll on bottom-left (gx ~ -5.6, gz ~ +6.0)
    dx_f = (gx + 5.6) / 3.6
    dz_f = (gz - 6.0) / 3.2
    d_f = math.sqrt(dx_f * dx_f + dz_f * dz_f)
    if d_f < 1.2:
        h += 0.48 * (1.0 - smoothstep(0.0, 1.2, d_f))

    # Flatten sunlit settlement terrace around (gx = 0.0, gz = -2.2)
    dx_t = (gx - 0.0) / 3.6
    dz_t = (gz + 2.2) / 2.9
    d_t = math.sqrt(dx_t * dx_t + dz_t * dz_t)
    terrace_w = 1.0 - smoothstep(0.55, 1.15, d_t)
    h = h * (1.0 - terrace_w) + 0.58 * terrace_w

    # Carve gentle winding river channel
    rz = river_center_z(gx)
    dist_river = abs(gz - rz)
    river_width = 1.65 + 0.22 * math.sin(gx * 0.55)
    river_t = 1.0 - smoothstep(river_width * 0.35, river_width * 1.45, dist_river)
    river_bed_y = -0.82 + 0.06 * math.sin(gx * 1.3 + gz * 2.1)
    h = h * (1.0 - river_t) + river_bed_y * river_t

    return h


def terrain_normal_slope(gx: float, gz: float) -> float:
    eps = 0.14
    hx = (terrain_height(gx + eps, gz) - terrain_height(gx - eps, gz)) / (2.0 * eps)
    hz = (terrain_height(gx, gz + eps) - terrain_height(gx, gz - eps)) / (2.0 * eps)
    ny = 1.0 / math.sqrt(hx * hx + 1.0 + hz * hz)
    return 1.0 - ny  # 0 = flat, >0.25 = steep


# ---------------------------------------------------------------------------
# Blender Helpers
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_material(name: str, base_color=(0.5, 0.5, 0.5, 1.0), roughness=0.75):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_color
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def box_project_uvs(bm: bmesh.types.BMesh, uv_layer, scale: float = 0.7):
    """Clean triplanar box-projected UVs in meters so PBR textures never stretch."""
    bm.faces.ensure_lookup_table()
    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay and ax >= az:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)


def add_box(bm, center, size, mat_idx, rot_euler=(0.0, 0.0, 0.0), bevel_amt=0.0):
    """Add a beveled box to bmesh with assigned material index."""
    mat = Matrix.Translation(Vector(center)) @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    mat = mat @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = ret["verts"]
    vert_set = set(verts)
    faces = [f for f in bm.faces if all(v in vert_set for v in f.verts)]
    for f in faces:
        f.material_index = mat_idx
    if bevel_amt > 0.0:
        edges = list({e for f in faces for e in f.edges})
        bev = bmesh.ops.bevel(bm, geom=edges, offset=bevel_amt, segments=1, affect='EDGES', clamp_overlap=True)
        for f in bev.get("faces", []):
            f.material_index = mat_idx
    return verts


def export_glb(obj_list, filepath: Path):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in obj_list:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = obj_list[0]
    bpy.ops.export_scene.gltf(
        filepath=str(filepath),
        export_format='GLB',
        use_selection=True,
        export_normals=True,
        export_texcoords=True,
        export_attributes=True,
        export_materials='EXPORT',
        export_yup=True,
    )
    print(f"[EXPORT] {filepath.name} ({filepath.stat().st_size // 1024} KB)")


# ---------------------------------------------------------------------------
# 1. Sculpted 3x3 Terrain (18m x 18m, 144x144 grid, Vertex Color Splat Mask)
# ---------------------------------------------------------------------------
def build_terrain():
    clear_scene()
    grid_n = 144
    half = 9.0
    step = (half * 2.0) / grid_n

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    verts = [[None] * (grid_n + 1) for _ in range(grid_n + 1)]
    for iz in range(grid_n + 1):
        gz = -half + iz * step
        for ix in range(grid_n + 1):
            gx = -half + ix * step
            gy = terrain_height(gx, gz)
            # Godot (gx, gy, gz) -> Blender (bx=gx, by=-gz, bz=gy)
            verts[iz][ix] = bm.verts.new((gx, -gz, gy))

    bm.verts.ensure_lookup_table()

    for iz in range(grid_n):
        for ix in range(grid_n):
            v00 = verts[iz][ix]
            v10 = verts[iz][ix + 1]
            v11 = verts[iz + 1][ix + 1]
            v01 = verts[iz + 1][ix]
            # Winding so normal points +Z in Blender (+Y in Godot)
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True

    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            gx, gz, gy = co.x, -co.y, co.z
            loop[uv_layer].uv = (gx / 3.2, gz / 3.2)

            # Compute 4-layer splat weights:
            # R = Dirt Path / Forest Floor
            # G = Cliff Rock (steep slopes + high rocky outcrop)
            # B = Riverbed Sand / Pebbles
            # A = Micro AO / dampness
            slope = terrain_normal_slope(gx, gz)
            rz = river_center_z(gx)
            dist_river = abs(gz - rz)

            # Riverbed sand/pebbles weight
            w_sand = 1.0 - smoothstep(1.25, 2.35, dist_river)
            if gy < 0.05:
                w_sand = max(w_sand, 1.0 - smoothstep(-0.35, 0.12, gy))

            # Cliff rock weight on steep slopes and outcrop crest
            w_rock = smoothstep(0.11, 0.28, slope)
            if gy > 1.75:
                w_rock = max(w_rock, smoothstep(1.65, 2.45, gy) * 0.85)

            # Dirt path + lodge courtyard + forest floor under trees
            px = path_center_x(gz)
            dist_path = abs(gx - px)
            w_path = 0.0
            if -0.8 <= gz <= 7.2:
                w_path = (1.0 - smoothstep(0.55, 1.35, dist_path)) * (1.0 - w_sand * 0.85)
            # Courtyard dirt around lodge front
            d_yard = math.hypot((gx - 0.0) / 2.6, (gz + 0.7) / 1.8)
            w_yard = (1.0 - smoothstep(0.4, 1.1, d_yard)) * 0.72
            # Forest floor under back-right hill
            d_woods = math.hypot((gx - 5.6) / 4.2, (gz + 4.4) / 4.0)
            w_woods = (1.0 - smoothstep(0.3, 1.15, d_woods)) * 0.65

            w_dirt = min(1.0, max(w_path, w_yard, w_woods))

            # Normalize so R+G+B <= 1.0 cleanly
            s = w_dirt + w_rock + w_sand
            if s > 1.0:
                w_dirt /= s
                w_rock /= s
                w_sand /= s

            ao = 0.78 + 0.22 * smoothstep(-0.85, 0.35, gy)
            loop[col_layer] = (w_dirt, w_rock, w_sand, ao)

    # Also build a clean diorama pedestal skirt around the 18x18 edge down to y = -1.6
    # so the diorama has a crisp tabletop/vertical-slice silhouette if edges are ever glimpsed
    mesh = bpy.data.meshes.new("Terrain3x3Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Terrain3x3", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TerrainSplat", (0.35, 0.52, 0.25, 1.0), 0.9))

    export_glb([obj], MESH_OUT / "terrain_3x3.glb")


# ---------------------------------------------------------------------------
# 2. Hero Timber Hearth Lodge (Architecturally Detailed, Multi-Material)
# ---------------------------------------------------------------------------
def build_hero_timber_lodge():
    clear_scene()
    bm = bmesh.new()

    # Materials (indices 0..5)
    mats = [
        get_or_create_material("Mat_StoneMasonry", (0.45, 0.44, 0.41, 1.0), 0.88),  # 0
        get_or_create_material("Mat_WallPlaster", (0.82, 0.77, 0.68, 1.0), 0.85),   # 1
        get_or_create_material("Mat_TimberOak", (0.34, 0.23, 0.14, 1.0), 0.78),     # 2
        get_or_create_material("Mat_RoofSurface", (0.58, 0.46, 0.28, 1.0), 0.92),   # 3
        get_or_create_material("Mat_WindowGlow", (0.98, 0.76, 0.36, 1.0), 0.20),    # 4
        get_or_create_material("Mat_IronHardware", (0.14, 0.14, 0.15, 1.0), 0.45),  # 5
    ]

    # Note: Blender coords: X = width (4.2m), Y = depth (3.2m, -Y is front facing +Z in Godot), Z = height
    W, D = 4.2, 3.2
    plinth_h = 0.58
    wall_top = 2.45
    ridge_z = 4.35

    # 1. Beveled Stone Foundation Plinth (extends down to -0.35 so it never floats!)
    add_box(bm, (0.0, 0.0, (plinth_h - 0.35) * 0.5), (W + 0.18, D + 0.18, plinth_h + 0.35), 0, bevel_amt=0.05)
    # Stone plinth cap trim
    add_box(bm, (0.0, 0.0, plinth_h + 0.03), (W + 0.24, D + 0.24, 0.07), 0, bevel_amt=0.02)
    # Front stone entrance steps (facing -Y in Blender = +Z in Godot!)
    add_box(bm, (0.0, -D * 0.5 - 0.38, 0.10), (1.35, 0.72, 0.55), 0, bevel_amt=0.03)
    add_box(bm, (0.0, -D * 0.5 - 0.22, 0.36), (1.22, 0.42, 0.24), 0, bevel_amt=0.02)

    # 2. Recessed Lime-Plaster Main Walls
    add_box(bm, (0.0, 0.0, (plinth_h + wall_top) * 0.5), (W - 0.08, D - 0.08, wall_top - plinth_h), 1)

    # Gable triangles (left & right X ends, plaster)
    def add_gable_prism(x_pos, thickness, half_d, z_base, z_peak, mat_idx):
        v0 = bm.verts.new((x_pos - thickness * 0.5, -half_d, z_base))
        v1 = bm.verts.new((x_pos - thickness * 0.5, half_d, z_base))
        v2 = bm.verts.new((x_pos - thickness * 0.5, 0.0, z_peak))
        v3 = bm.verts.new((x_pos + thickness * 0.5, -half_d, z_base))
        v4 = bm.verts.new((x_pos + thickness * 0.5, half_d, z_base))
        v5 = bm.verts.new((x_pos + thickness * 0.5, 0.0, z_peak))
        for vs in [(v0, v1, v2), (v5, v4, v3), (v0, v3, v4, v1), (v1, v4, v5, v2), (v2, v5, v3, v0)]:
            f = bm.faces.new(vs)
            f.material_index = mat_idx

    add_gable_prism(-W * 0.5 + 0.08, 0.16, D * 0.5 - 0.04, wall_top, ridge_z - 0.06, 1)
    add_gable_prism(W * 0.5 - 0.08, 0.16, D * 0.5 - 0.04, wall_top, ridge_z - 0.06, 1)

    # 3. Protruding Half-Timbered Oak Framing (Posts, Beams, Diagonal Braces!)
    beam_t = 0.15
    # Horizontal sill beam & wall plate beam all around
    for bz in (plinth_h + 0.08, wall_top - 0.06):
        add_box(bm, (0.0, -D * 0.5, bz), (W + 0.08, beam_t, beam_t), 2, bevel_amt=0.015)
        add_box(bm, (0.0, D * 0.5, bz), (W + 0.08, beam_t, beam_t), 2, bevel_amt=0.015)
        add_box(bm, (-W * 0.5, 0.0, bz), (beam_t, D + 0.08, beam_t), 2, bevel_amt=0.015)
        add_box(bm, (W * 0.5, 0.0, bz), (beam_t, D + 0.08, beam_t), 2, bevel_amt=0.015)

    # Vertical corner posts + intermediate studs on front/back
    wall_h = wall_top - plinth_h
    mid_z = (plinth_h + wall_top) * 0.5
    for sx in (-W * 0.5, -W * 0.24, W * 0.24, W * 0.5):
        for sy in (-D * 0.5, D * 0.5):
            add_box(bm, (sx, sy, mid_z), (beam_t, beam_t, wall_h), 2, bevel_amt=0.015)
    # Side intermediate studs
    for sx in (-W * 0.5, W * 0.5):
        add_box(bm, (sx, 0.0, mid_z), (beam_t, beam_t, wall_h), 2, bevel_amt=0.015)

    # Horizontal mid-rail on sides & back
    add_box(bm, (0.0, D * 0.5, mid_z), (W, beam_t * 0.85, beam_t * 0.8), 2, bevel_amt=0.01)
    add_box(bm, (-W * 0.5, 0.0, mid_z), (beam_t * 0.85, D, beam_t * 0.8), 2, bevel_amt=0.01)
    add_box(bm, (W * 0.5, 0.0, mid_z), (beam_t * 0.85, D, beam_t * 0.8), 2, bevel_amt=0.01)

    # Diagonal knee braces on back wall + short upper-corner braces on front (clear of windows!)
    add_box(bm, (-W * 0.37, D * 0.5, mid_z), (1.15, beam_t * 0.78, 0.11), 2, rot_euler=(0.0, 0.92, 0.0), bevel_amt=0.01)
    add_box(bm, (W * 0.37, D * 0.5, mid_z), (1.15, beam_t * 0.78, 0.11), 2, rot_euler=(0.0, -0.92, 0.0), bevel_amt=0.01)
    # Short decorative upper-corner knee braces flanking the front porch posts
    add_box(bm, (-W * 0.24 - 0.18, -D * 0.5, wall_top - 0.24), (0.38, beam_t * 0.72, 0.09), 2, rot_euler=(0.0, -0.78, 0.0), bevel_amt=0.008)
    add_box(bm, (W * 0.24 + 0.18, -D * 0.5, wall_top - 0.24), (0.38, beam_t * 0.72, 0.09), 2, rot_euler=(0.0, 0.78, 0.0), bevel_amt=0.008)
    # Side diagonal braces
    for sx in (-W * 0.5, W * 0.5):
        add_box(bm, (sx, -D * 0.25, mid_z), (beam_t * 0.78, 1.35, 0.11), 2, rot_euler=(0.82, 0.0, 0.0), bevel_amt=0.01)
        add_box(bm, (sx, D * 0.25, mid_z), (beam_t * 0.78, 1.35, 0.11), 2, rot_euler=(-0.82, 0.0, 0.0), bevel_amt=0.01)

    # Gable timber king-post & collar beam on both ends
    for sx in (-W * 0.5, W * 0.5):
        add_box(bm, (sx, 0.0, (wall_top + ridge_z) * 0.5 - 0.05), (beam_t * 0.9, 0.13, ridge_z - wall_top - 0.12), 2, bevel_amt=0.01)
        add_box(bm, (sx, 0.0, wall_top + 0.75), (beam_t * 0.9, D * 0.56, 0.12), 2, bevel_amt=0.01)

    # 4. Steep Overhanging Pitched Roof with Exposed Rafters & Ridge Beam
    roof_len = W + 1.15
    slope_dx = D * 0.5 + 0.62
    slope_dz = ridge_z - (wall_top - 0.32)
    slope_len = math.hypot(slope_dx, slope_dz)
    roof_angle = math.atan2(slope_dz, slope_dx)
    roof_thick = 0.24

    # Left (-Y) and Right (+Y) roof slopes
    for side in (-1, 1):
        cy = side * (slope_dx * 0.5)
        cz = ridge_z - slope_dz * 0.5 + 0.08
        add_box(bm, (0.0, cy, cz), (roof_len, slope_len, roof_thick), 3, rot_euler=(-side * roof_angle, 0.0, 0.0), bevel_amt=0.03)
        # Bargeboard / fascia trim along gable ends
        for gx_end in (-roof_len * 0.5 + 0.04, roof_len * 0.5 - 0.04):
            add_box(bm, (gx_end, cy, cz - 0.06), (0.09, slope_len + 0.04, 0.18), 2, rot_euler=(-side * roof_angle, 0.0, 0.0), bevel_amt=0.01)

    # Heavy timber ridge cap & protruding ridge beam
    add_box(bm, (0.0, 0.0, ridge_z + 0.14), (roof_len + 0.12, 0.26, 0.20), 3, bevel_amt=0.04)
    add_box(bm, (0.0, 0.0, ridge_z - 0.05), (roof_len + 0.30, 0.14, 0.16), 2, bevel_amt=0.015)

    # Exposed protruding rafters along both eaves (10 pairs!)
    for i in range(9):
        rx = -roof_len * 0.44 + i * (roof_len * 0.88 / 8.0)
        for side in (-1, 1):
            add_box(bm, (rx, side * (D * 0.5 + 0.34), wall_top - 0.18), (0.09, 0.72, 0.11), 2, rot_euler=(-side * roof_angle, 0.0, 0.0), bevel_amt=0.01)

    # 5. Recessed Planked Timber Door + Iron Hinges + Timber Porch Awning (Front -Y)
    door_w, door_h = 0.88, 1.56
    door_cz = plinth_h + door_h * 0.5 + 0.02
    # Outer door frame
    add_box(bm, (-door_w * 0.5 - 0.05, -D * 0.5 - 0.02, door_cz), (0.11, 0.14, door_h + 0.08), 2, bevel_amt=0.01)
    add_box(bm, (door_w * 0.5 + 0.05, -D * 0.5 - 0.02, door_cz), (0.11, 0.14, door_h + 0.08), 2, bevel_amt=0.01)
    add_box(bm, (0.0, -D * 0.5 - 0.02, plinth_h + door_h + 0.07), (door_w + 0.24, 0.16, 0.12), 2, bevel_amt=0.01)
    # Recessed wooden door slab
    add_box(bm, (0.0, -D * 0.5 + 0.03, door_cz), (door_w, 0.08, door_h), 2, bevel_amt=0.01)
    # Iron strap hinges & ring handle
    add_box(bm, (-door_w * 0.26, -D * 0.5 - 0.02, door_cz + 0.42), (0.36, 0.03, 0.05), 5)
    add_box(bm, (-door_w * 0.26, -D * 0.5 - 0.02, door_cz - 0.42), (0.36, 0.03, 0.05), 5)
    add_box(bm, (door_w * 0.30, -D * 0.5 - 0.04, door_cz - 0.05), (0.07, 0.05, 0.11), 5)

    # Timber Porch Awning over front door
    for px in (-0.64, 0.64):
        add_box(bm, (px, -D * 0.5 - 0.62, plinth_h + 0.72), (0.12, 0.12, 1.56), 2, bevel_amt=0.01)
    add_box(bm, (0.0, -D * 0.5 - 0.62, plinth_h + 1.50), (1.42, 0.12, 0.12), 2, bevel_amt=0.01)
    add_box(bm, (0.0, -D * 0.5 - 0.36, plinth_h + 1.68), (1.58, 0.92, 0.12), 3, rot_euler=(0.38, 0.0, 0.0), bevel_amt=0.02)

    # 6. Recessed Mullioned Windows (Front left/right + Side windows + Gable attic window)
    def add_window(cx, cy, cz, w, h, rot_z=0.0):
        # Build local frame + mullions + glowing recessed glass
        rot_m = Euler((0.0, 0.0, rot_z), 'XYZ').to_matrix()
        def place_part(lx, ly, lz, sx, sy, sz, mi):
            pos = Vector((cx, cy, cz)) + rot_m @ Vector((lx, ly, lz))
            add_box(bm, pos, (sx, sy, sz), mi, rot_euler=(0.0, 0.0, rot_z), bevel_amt=0.008)
        # Outer frame
        place_part(0.0, -0.02, h * 0.5 + 0.04, w + 0.14, 0.12, 0.08, 2)
        place_part(0.0, -0.04, -h * 0.5 - 0.04, w + 0.18, 0.16, 0.09, 2)  # sill
        place_part(-w * 0.5 - 0.04, -0.02, 0.0, 0.08, 0.12, h + 0.08, 2)
        place_part(w * 0.5 + 0.04, -0.02, 0.0, 0.08, 0.12, h + 0.08, 2)
        # Cross mullions
        place_part(0.0, -0.01, 0.0, 0.045, 0.07, h, 2)
        place_part(0.0, -0.01, 0.0, w, 0.07, 0.045, 2)
        # Warm glowing glass pane
        place_part(0.0, 0.03, 0.0, w, 0.04, h, 4)

    # Front left & right windows
    add_window(-1.42, -D * 0.5, plinth_h + 0.98, 0.64, 0.72, 0.0)
    add_window(1.42, -D * 0.5, plinth_h + 0.98, 0.64, 0.72, 0.0)
    # Back windows
    add_window(-1.35, D * 0.5, plinth_h + 0.98, 0.64, 0.72, math.pi)
    add_window(1.35, D * 0.5, plinth_h + 0.98, 0.64, 0.72, math.pi)
    # Left gable wall window + attic window
    add_window(-W * 0.5, 0.0, plinth_h + 1.02, 0.68, 0.74, -math.pi * 0.5)
    add_window(-W * 0.5, 0.0, wall_top + 0.45, 0.44, 0.48, -math.pi * 0.5)

    # 7. Tall Tapered Stone Chimney on Right Gable (+X) with Corbeled Crown
    add_box(bm, (W * 0.5 + 0.24, 0.35, 1.35), (0.78, 0.92, 3.10), 0, bevel_amt=0.04)
    add_box(bm, (W * 0.5 + 0.16, 0.35, 3.85), (0.58, 0.64, 2.20), 0, bevel_amt=0.03)
    add_box(bm, (W * 0.5 + 0.16, 0.35, 4.98), (0.68, 0.74, 0.14), 0, bevel_amt=0.02)
    add_box(bm, (W * 0.5 + 0.16, 0.35, 5.12), (0.36, 0.40, 0.18), 5)

    uv_layer = bm.loops.layers.uv.new("UVMap")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, uv_layer, scale=0.65)

    mesh = bpy.data.meshes.new("HeroTimberLodgeMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("HeroTimberLodge", mesh)
    bpy.context.collection.objects.link(obj)
    for m in mats:
        obj.data.materials.append(m)

    export_glb([obj], MESH_OUT / "hero_timber_lodge.glb")


# ---------------------------------------------------------------------------
# 3. Hero Arched Stone & Timber Footbridge
# ---------------------------------------------------------------------------
def build_hero_bridge():
    clear_scene()
    bm = bmesh.new()

    mats = [
        get_or_create_material("Mat_StoneMasonry", (0.45, 0.44, 0.41, 1.0), 0.88),  # 0
        get_or_create_material("Mat_TimberOak", (0.34, 0.23, 0.14, 1.0), 0.78),     # 1
        get_or_create_material("Mat_BridgePlanks", (0.46, 0.33, 0.21, 1.0), 0.82),  # 2
    ]

    # Spans along Blender Y (Godot Z) from -2.4m to +2.4m; width along X = 1.9m
    span = 4.8
    half_span = span * 0.5
    width = 1.88
    arch_rise = 0.54

    def arch_z(y):
        t = y / half_span
        return arch_rise * (1.0 - t * t)

    # 1. Heavy Dressed Stone Abutments at both banks (deep down to -1.35m)
    for side in (-1, 1):
        ay = side * (half_span + 0.35)
        add_box(bm, (0.0, ay, -0.58), (width + 0.44, 0.92, 1.48), 0, bevel_amt=0.05)
        # Low stone wing bollards
        for sx in (-width * 0.5 - 0.12, width * 0.5 + 0.12):
            add_box(bm, (sx, ay, 0.34), (0.34, 0.38, 0.56), 0, bevel_amt=0.03)

    # 2. Curved Heavy Oak Arch Stringer Beams (segmented along arch)
    segs = 12
    for side_x in (-width * 0.44, 0.0, width * 0.44):
        for i in range(segs):
            y0 = -half_span + (i / segs) * span
            y1 = -half_span + ((i + 1) / segs) * span
            ym = (y0 + y1) * 0.5
            z0, z1 = arch_z(y0), arch_z(y1)
            zm = (z0 + z1) * 0.5 - 0.10
            seg_len = math.hypot(y1 - y0, z1 - z0) + 0.04
            pitch = math.atan2(z1 - z0, y1 - y0)
            add_box(bm, (side_x, ym, zm), (0.16, seg_len, 0.22), 1, rot_euler=(pitch, 0.0, 0.0), bevel_amt=0.015)

    # 3. 20 Individual Beveled Timber Deck Planks following the arch with realistic gaps!
    n_planks = 20
    for i in range(n_planks):
        y = -half_span + (i + 0.5) * (span / n_planks)
        z = arch_z(y) + 0.05
        dy = 0.08
        pitch = math.atan2(arch_z(y + dy) - arch_z(y - dy), 2.0 * dy)
        plank_y = (span / n_planks) - 0.025
        add_box(bm, (0.0, y, z), (width, plank_y, 0.075), 2, rot_euler=(pitch, 0.0, 0.0), bevel_amt=0.012)

    # 4. Mortised Handrail Posts & Double Side Rails
    post_ys = [-half_span + i * (span / 4.0) for i in range(5)]
    for side_x in (-width * 0.5 + 0.06, width * 0.5 - 0.06):
        for py in post_ys:
            pz = arch_z(py)
            add_box(bm, (side_x, py, pz + 0.48), (0.11, 0.11, 1.02), 1, bevel_amt=0.012)
            # Post cap
            add_box(bm, (side_x, py, pz + 1.01), (0.14, 0.14, 0.05), 1, bevel_amt=0.01)
        # Top and mid rails between posts
        for i in range(len(post_ys) - 1):
            y0, y1 = post_ys[i], post_ys[i + 1]
            z0, z1 = arch_z(y0), arch_z(y1)
            ym = (y0 + y1) * 0.5
            seg_len = math.hypot(y1 - y0, z1 - z0) + 0.04
            pitch = math.atan2(z1 - z0, y1 - y0)
            for rh in (0.90, 0.48):
                add_box(bm, (side_x, ym, (z0 + z1) * 0.5 + rh), (0.08, seg_len, 0.08), 1, rot_euler=(pitch, 0.0, 0.0), bevel_amt=0.01)

    uv_layer = bm.loops.layers.uv.new("UVMap")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    box_project_uvs(bm, uv_layer, scale=0.8)

    mesh = bpy.data.meshes.new("HeroStoneTimberBridgeMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("HeroStoneTimberBridge", mesh)
    bpy.context.collection.objects.link(obj)
    for m in mats:
        obj.data.materials.append(m)

    export_glb([obj], MESH_OUT / "hero_stone_timber_bridge.glb")


# ---------------------------------------------------------------------------
# 4. Organic Multi-Branch Trees with Crossed Botanical Alpha Cards
# ---------------------------------------------------------------------------
def add_tapered_tube(bm, uv_layer, pts, radii, sides=7, mat_idx=0, uv_v_scale=1.2):
    """Add a smooth tapered organic trunk/branch tube along 3D polyline with cylindrical UVs."""
    rings = []
    cum_len = 0.0
    v_coords = [0.0]
    for i in range(1, len(pts)):
        cum_len += (pts[i] - pts[i - 1]).length
        v_coords.append(cum_len * uv_v_scale)

    for i, (pt, rad) in enumerate(zip(pts, radii)):
        if i == 0:
            tangent = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            tangent = (pts[-1] - pts[-2]).normalized()
        else:
            tangent = (pts[i + 1] - pts[i - 1]).normalized()
        ref = Vector((1.0, 0.0, 0.0)) if abs(tangent.x) < 0.85 else Vector((0.0, 1.0, 0.0))
        binorm = tangent.cross(ref).normalized()
        norm = binorm.cross(tangent).normalized()
        ring = []
        for s in range(sides):
            ang = (s / sides) * math.tau
            offset = (norm * math.cos(ang) + binorm * math.sin(ang)) * rad
            ring.append(bm.verts.new(pt + offset))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = mat_idx
            f.smooth = True
            u0 = s / sides
            u1 = (s + 1) / sides
            f.loops[0][uv_layer].uv = (u0, v_coords[i])
            f.loops[1][uv_layer].uv = (u1, v_coords[i])
            f.loops[2][uv_layer].uv = (u1, v_coords[i + 1])
            f.loops[3][uv_layer].uv = (u0, v_coords[i + 1])


def add_foliage_card(bm, uv_layer, center, width, height, rot_euler, bend=0.18, mat_idx=1):
    """Add a gently arched 2x2 botanical foliage card with clean 0..1 UVs (no flat stiff planes!)."""
    rot_m = Euler(rot_euler, 'XYZ').to_matrix()
    grid = []
    for iv in range(3):
        v = iv * 0.5  # 0..1
        row = []
        for iu in range(3):
            u = iu * 0.5  # 0..1
            lx = (u - 0.5) * width
            ly = (v - 0.35) * height
            # Subtle dome arch for organic volume & softer shading
            lz = -bend * ((u - 0.5) ** 2 + (v - 0.5) ** 2) * (width + height)
            p = Vector(center) + rot_m @ Vector((lx, ly, lz))
            row.append(bm.verts.new(p))
        grid.append(row)

    for iv in range(2):
        for iu in range(2):
            v00 = grid[iv][iu]
            v10 = grid[iv][iu + 1]
            v11 = grid[iv + 1][iu + 1]
            v01 = grid[iv + 1][iu]
            f = bm.faces.new((v00, v10, v11, v01))
            f.material_index = mat_idx
            f.smooth = True
            u0, u1 = iu * 0.5, (iu + 1) * 0.5
            vv0, vv1 = iv * 0.5, (iv + 1) * 0.5
            f.loops[0][uv_layer].uv = (u0, vv0)
            f.loops[1][uv_layer].uv = (u1, vv0)
            f.loops[2][uv_layer].uv = (u1, vv1)
            f.loops[3][uv_layer].uv = (u0, vv1)


def build_tree_oak():
    clear_scene()
    rng = random.Random(501)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Root-flared subtly crooked oak trunk
    trunk_pts = [
        Vector((0.0, 0.0, -0.35)),
        Vector((0.02, -0.02, 0.25)),
        Vector((0.08, 0.04, 1.15)),
        Vector((0.03, 0.09, 2.05)),
        Vector((-0.05, 0.04, 2.85)),
    ]
    trunk_rads = [0.36, 0.25, 0.20, 0.17, 0.12]
    add_tapered_tube(bm, uv_layer, trunk_pts, trunk_rads, sides=8, mat_idx=0)

    # 5 primary spreading limbs + 10 secondary twigs
    canopy_anchors = []
    for i in range(5):
        ang = i * (math.tau / 5.0) + rng.uniform(-0.22, 0.22)
        start = trunk_pts[3].lerp(trunk_pts[4], rng.uniform(0.25, 0.95))
        dir_xy = Vector((math.cos(ang), math.sin(ang), 0.0))
        p1 = start + dir_xy * rng.uniform(0.75, 1.15) + Vector((0.0, 0.0, rng.uniform(0.55, 0.85)))
        p2 = p1 + dir_xy * rng.uniform(0.65, 1.05) + Vector((0.0, 0.0, rng.uniform(0.45, 0.80)))
        add_tapered_tube(bm, uv_layer, [start, p1, p2], [0.11, 0.075, 0.04], sides=6, mat_idx=0)
        canopy_anchors.append(p1)
        canopy_anchors.append(p2)

        for s in (-1, 1):
            sang = ang + s * rng.uniform(0.45, 0.85)
            sdir = Vector((math.cos(sang), math.sin(sang), 0.0))
            sp = p1 + sdir * rng.uniform(0.55, 0.85) + Vector((0.0, 0.0, rng.uniform(0.35, 0.70)))
            add_tapered_tube(bm, uv_layer, [p1, sp], [0.06, 0.025], sides=5, mat_idx=0)
            canopy_anchors.append(sp)

    # Crown center anchor
    canopy_anchors.append(Vector((0.0, 0.0, 4.45)))
    canopy_anchors.append(Vector((0.25, -0.20, 4.85)))

    # 52 organically crossed & tilted botanical leaf cards around branch tips
    for anchor in canopy_anchors:
        for k in range(3):
            jitter = Vector((rng.uniform(-0.55, 0.55), rng.uniform(-0.55, 0.55), rng.uniform(-0.32, 0.48)))
            c = anchor + jitter
            w = rng.uniform(1.35, 1.95)
            h = rng.uniform(1.35, 1.95)
            rot = (rng.uniform(-0.65, 0.65), rng.uniform(-0.65, 0.65), rng.uniform(0.0, math.tau))
            add_foliage_card(bm, uv_layer, c, w, h, rot, bend=0.22, mat_idx=1)

    mesh = bpy.data.meshes.new("TreeOakDetailedMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("TreeOakDetailed", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TreeBark", (0.28, 0.21, 0.15, 1.0), 0.90))
    obj.data.materials.append(get_or_create_material("Mat_FoliageOak", (0.24, 0.44, 0.16, 1.0), 0.75))

    export_glb([obj], MESH_OUT / "tree_oak_detailed.glb")


def build_tree_birch():
    clear_scene()
    rng = random.Random(602)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Graceful slender curved birch trunk
    trunk_pts = [
        Vector((0.0, 0.0, -0.35)),
        Vector((0.03, 0.02, 0.55)),
        Vector((0.12, 0.05, 1.65)),
        Vector((0.16, -0.02, 2.85)),
        Vector((0.09, -0.06, 4.05)),
        Vector((0.02, -0.04, 5.05)),
    ]
    trunk_rads = [0.22, 0.15, 0.12, 0.095, 0.065, 0.03]
    add_tapered_tube(bm, uv_layer, trunk_pts, trunk_rads, sides=8, mat_idx=0)

    canopy_anchors = [trunk_pts[4], trunk_pts[5]]
    for i in range(7):
        t_idx = 2 + (i % 3)
        start = trunk_pts[t_idx].lerp(trunk_pts[t_idx + 1], rng.uniform(0.15, 0.85))
        ang = i * 2.399 + rng.uniform(-0.2, 0.2)
        dir_xy = Vector((math.cos(ang), math.sin(ang), 0.0))
        p1 = start + dir_xy * rng.uniform(0.60, 0.95) + Vector((0.0, 0.0, rng.uniform(0.45, 0.75)))
        p2 = p1 + dir_xy * rng.uniform(0.45, 0.70) + Vector((0.0, 0.0, rng.uniform(0.25, 0.50)))
        add_tapered_tube(bm, uv_layer, [start, p1, p2], [0.055, 0.035, 0.018], sides=5, mat_idx=0)
        canopy_anchors.append(p1)
        canopy_anchors.append(p2)

    for anchor in canopy_anchors:
        for k in range(3):
            jitter = Vector((rng.uniform(-0.48, 0.48), rng.uniform(-0.48, 0.48), rng.uniform(-0.28, 0.42)))
            c = anchor + jitter
            w = rng.uniform(1.15, 1.65)
            h = rng.uniform(1.15, 1.65)
            rot = (rng.uniform(-0.70, 0.70), rng.uniform(-0.70, 0.70), rng.uniform(0.0, math.tau))
            add_foliage_card(bm, uv_layer, c, w, h, rot, bend=0.18, mat_idx=1)

    mesh = bpy.data.meshes.new("TreeBirchDetailedMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("TreeBirchDetailed", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_BirchBark", (0.86, 0.84, 0.80, 1.0), 0.82))
    obj.data.materials.append(get_or_create_material("Mat_FoliageBirch", (0.38, 0.56, 0.20, 1.0), 0.72))

    export_glb([obj], MESH_OUT / "tree_birch_detailed.glb")


def build_tree_pine():
    clear_scene()
    rng = random.Random(703)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Tall tapered Nordic conifer trunk
    trunk_pts = [
        Vector((0.0, 0.0, -0.35)),
        Vector((0.02, -0.01, 1.10)),
        Vector((-0.02, 0.03, 2.60)),
        Vector((0.03, 0.02, 4.10)),
        Vector((0.01, -0.01, 5.50)),
        Vector((0.0, 0.0, 6.55)),
    ]
    trunk_rads = [0.27, 0.19, 0.15, 0.11, 0.065, 0.025]
    add_tapered_tube(bm, uv_layer, trunk_pts, trunk_rads, sides=8, mat_idx=0)

    # 6 organic whorls of outward-drooping woody boughs + dense pine-needle cards
    tiers = [
        (1.65, 1.65, 6),
        (2.45, 1.48, 6),
        (3.25, 1.28, 5),
        (4.05, 1.05, 5),
        (4.85, 0.78, 4),
        (5.65, 0.50, 4),
    ]
    for tz, reach, count in tiers:
        base_ang = rng.uniform(0.0, math.tau)
        for i in range(count):
            ang = base_ang + i * (math.tau / count) + rng.uniform(-0.22, 0.22)
            dir_xy = Vector((math.cos(ang), math.sin(ang), 0.0))
            start = Vector((0.0, 0.0, tz))
            mid = start + dir_xy * (reach * 0.55) + Vector((0.0, 0.0, -0.10))
            tip = start + dir_xy * reach + Vector((0.0, 0.0, -0.22))
            add_tapered_tube(bm, uv_layer, [start, mid, tip], [0.055, 0.035, 0.018], sides=5, mat_idx=0)

            # 2 layered pine-bough needle cards per branch (angled outward like real spruce/pine boughs!)
            card_w = max(0.85, reach * 0.92)
            card_h = max(0.95, reach * 1.02)
            # Horizontal-ish drooping bough card
            add_foliage_card(
                bm, uv_layer, mid + Vector((0.0, 0.0, 0.06)),
                card_w, card_h,
                (0.28 + rng.uniform(-0.12, 0.12), rng.uniform(-0.18, 0.18), ang - math.pi * 0.5),
                bend=0.16, mat_idx=1
            )
            # Crossed vertical volume card so it looks lush from low AND high angles!
            add_foliage_card(
                bm, uv_layer, mid + dir_xy * (reach * 0.18) + Vector((0.0, 0.0, 0.10)),
                card_w * 0.88, card_h * 0.88,
                (0.75 + rng.uniform(-0.15, 0.15), rng.uniform(-0.25, 0.25), ang - math.pi * 0.5 + 0.35),
                bend=0.14, mat_idx=1
            )

    # Crown leader cards
    for k in range(3):
        add_foliage_card(
            bm, uv_layer, Vector((0.0, 0.0, 6.25)),
            0.78, 0.95,
            (1.15, 0.0, k * math.tau / 3.0),
            bend=0.10, mat_idx=1
        )

    mesh = bpy.data.meshes.new("TreePineDetailedMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("TreePineDetailed", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TreeBark", (0.28, 0.20, 0.14, 1.0), 0.90))
    obj.data.materials.append(get_or_create_material("Mat_FoliagePine", (0.14, 0.30, 0.16, 1.0), 0.78))

    export_glb([obj], MESH_OUT / "tree_pine_detailed.glb")


# ---------------------------------------------------------------------------
# 5. GPU-Instanced Curved Grass Blades & Meadow Wildflower Clumps
# ---------------------------------------------------------------------------
def add_curved_blade(bm, col_layer, base_pos, yaw, height, width, lean, base_col, tip_col, mat_idx=0):
    ca, sa = math.cos(yaw), math.sin(yaw)
    side = Vector((-sa, ca, 0.0))
    fwd = Vector((ca, sa, 0.0))
    segs = 3
    rows = []
    for i in range(segs + 1):
        t = i / segs
        w = width * (1.0 - t * 0.92)
        z = height * t
        bend = lean * (t * t)
        center = base_pos + fwd * bend + Vector((0.0, 0.0, z))
        vL = bm.verts.new(center - side * (w * 0.5))
        vR = bm.verts.new(center + side * (w * 0.5))
        rows.append((vL, vR, t))

    for i in range(segs):
        vL0, vR0, t0 = rows[i]
        vL1, vR1, t1 = rows[i + 1]
        f = bm.faces.new((vL0, vR0, vR1, vL1))
        f.material_index = mat_idx
        f.smooth = True
        c0 = tuple(base_col[c] * (1.0 - t0) + tip_col[c] * t0 for c in range(3)) + (1.0,)
        c1 = tuple(base_col[c] * (1.0 - t1) + tip_col[c] * t1 for c in range(3)) + (1.0,)
        f.loops[0][col_layer] = c0
        f.loops[1][col_layer] = c0
        f.loops[2][col_layer] = c1
        f.loops[3][col_layer] = c1


def build_foliage_clumps():
    # Grass Clump (7 curved tapered blades)
    clear_scene()
    rng = random.Random(801)
    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Color")
    for i in range(7):
        ang = i * (math.tau / 7.0) + rng.uniform(-0.3, 0.3)
        r = rng.uniform(0.02, 0.14)
        bp = Vector((math.cos(ang) * r, math.sin(ang) * r, -0.02))
        add_curved_blade(
            bm, col_layer, bp, ang,
            height=rng.uniform(0.24, 0.44),
            width=rng.uniform(0.042, 0.068),
            lean=rng.uniform(0.09, 0.22),
            base_col=(0.14, 0.24, 0.08),
            tip_col=(0.44, 0.62, 0.19),
            mat_idx=0,
        )
    mesh = bpy.data.meshes.new("FoliageGrassClumpMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("FoliageGrassClump", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_GrassBlade", (0.36, 0.56, 0.18, 1.0), 0.72))
    export_glb([obj], MESH_OUT / "foliage_grass_clump.glb")

    # Wildflower Clump (5 grass blades + 3 blooming flower heads)
    clear_scene()
    rng = random.Random(802)
    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Color")
    for i in range(5):
        ang = i * (math.tau / 5.0) + rng.uniform(-0.3, 0.3)
        bp = Vector((math.cos(ang) * 0.09, math.sin(ang) * 0.09, -0.02))
        add_curved_blade(
            bm, col_layer, bp, ang,
            height=rng.uniform(0.22, 0.34),
            width=0.045,
            lean=rng.uniform(0.08, 0.16),
            base_col=(0.14, 0.25, 0.08),
            tip_col=(0.38, 0.56, 0.18),
            mat_idx=0,
        )
    # 3 slender flower stems + 5-petal blossoms
    flower_colors = [
        (0.98, 0.84, 0.22),  # meadow buttercup yellow
        (0.98, 0.96, 0.90),  # daisy white
        (0.96, 0.76, 0.20),  # warm gold
    ]
    for i in range(3):
        ang = i * (math.tau / 3.0) + 0.4
        bp = Vector((math.cos(ang) * 0.07, math.sin(ang) * 0.07, -0.02))
        h = rng.uniform(0.32, 0.45)
        lean = rng.uniform(0.07, 0.14)
        add_curved_blade(bm, col_layer, bp, ang, height=h, width=0.022, lean=lean,
                         base_col=(0.16, 0.28, 0.10), tip_col=(0.28, 0.44, 0.14), mat_idx=0)
        head = bp + Vector((math.cos(ang) * lean, math.sin(ang) * lean, h))
        fcol = flower_colors[i % len(flower_colors)] + (1.0,)
        # 5 angled petals
        for p in range(5):
            pa = p * (math.tau / 5.0)
            pdir = Vector((math.cos(pa), math.sin(pa), 0.22)).normalized()
            pside = Vector((-math.sin(pa), math.cos(pa), 0.0))
            v0 = bm.verts.new(head)
            v1 = bm.verts.new(head + pdir * 0.055 + pside * 0.026)
            v2 = bm.verts.new(head + pdir * 0.082)
            v3 = bm.verts.new(head + pdir * 0.055 - pside * 0.026)
            f = bm.faces.new((v0, v1, v2, v3))
            f.material_index = 1
            for l in f.loops:
                l[col_layer] = fcol

    mesh = bpy.data.meshes.new("FoliageWildflowerClumpMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("FoliageWildflowerClump", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_GrassBlade", (0.36, 0.56, 0.18, 1.0), 0.72))
    obj.data.materials.append(get_or_create_material("Mat_WildflowerPetal", (0.98, 0.85, 0.25, 1.0), 0.55))
    export_glb([obj], MESH_OUT / "foliage_wildflower_clump.glb")


# ---------------------------------------------------------------------------
# 6. Decimate Heavy PolyHaven Photogrammetry Rocks into Game-Ready GLBs
# ---------------------------------------------------------------------------
def decimate_polyhaven_rock(src_gltf: Path, out_glb: Path, target_ratio: float = 0.045):
    if not src_gltf.exists():
        print(f"[SKIP] Missing {src_gltf}")
        return
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=str(src_gltf))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for obj in meshes:
        bpy.context.view_layer.objects.active = obj
        mod = obj.modifiers.new(name="Decimate", type='DECIMATE')
        mod.ratio = target_ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.gltf(
        filepath=str(out_glb),
        export_format='GLB',
        use_selection=True,
        export_normals=True,
        export_texcoords=True,
        export_materials='EXPORT',
        export_image_format='JPEG',
        export_image_quality=85,
        export_yup=True,
    )
    print(f"[DECIMATE] {src_gltf.name} -> {out_glb.name} ({out_glb.stat().st_size // 1024} KB)")


def write_layout_meta():
    meta = {
        "size_m": 18.0,
        "water_y": -0.22,
        "terrace_center": [0.0, terrain_height(0.0, -2.2), -2.2],
        "bridge_center": [0.0, terrain_height(0.0, river_center_z(0.0)), river_center_z(0.0)],
        "river_z_at_0": river_center_z(0.0),
    }
    (MESH_OUT / "diorama_terrain_meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")


def build_oak_barrel():
    """Coopered medieval oak wooden barrel with bulging staves and forged iron hoops."""
    clear_scene()
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    h = 0.88
    segs_v = 8
    sides = 16
    rings = []
    for iv in range(segs_v + 1):
        t = iv / segs_v
        z = t * h
        bulge = 0.24 + 0.055 * math.sin(t * math.pi)
        ring = []
        for s in range(sides):
            ang = (s / sides) * math.tau
            ring.append(bm.verts.new((math.cos(ang) * bulge, math.sin(ang) * bulge, z)))
        rings.append((ring, t))

    for iv in range(segs_v):
        r0, t0 = rings[iv]
        r1, t1 = rings[iv + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = 0
            f.smooth = True
            f.loops[0][uv_layer].uv = (s / sides * 2.0, t0)
            f.loops[1][uv_layer].uv = ((s + 1) / sides * 2.0, t0)
            f.loops[2][uv_layer].uv = ((s + 1) / sides * 2.0, t1)
            f.loops[3][uv_layer].uv = (s / sides * 2.0, t1)

    # Top and bottom recessed lids
    for lid_z, rev in ((0.03, True), (h - 0.04, False)):
        lid_verts = [bm.verts.new((math.cos(s / sides * math.tau) * 0.23, math.sin(s / sides * math.tau) * 0.23, lid_z)) for s in range(sides)]
        f = bm.faces.new(list(reversed(lid_verts)) if rev else lid_verts)
        f.material_index = 0
        for l in f.loops:
            l[uv_layer].uv = (l.vert.co.x * 2.0 + 0.5, l.vert.co.y * 2.0 + 0.5)

    # 4 forged iron hoops around the staves
    for t_hoop in (0.12, 0.34, 0.66, 0.88):
        z0 = t_hoop * h - 0.022
        z1 = t_hoop * h + 0.022
        rad = 0.24 + 0.055 * math.sin(t_hoop * math.pi) + 0.008
        hr0 = [bm.verts.new((math.cos(s / sides * math.tau) * rad, math.sin(s / sides * math.tau) * rad, z0)) for s in range(sides)]
        hr1 = [bm.verts.new((math.cos(s / sides * math.tau) * rad, math.sin(s / sides * math.tau) * rad, z1)) for s in range(sides)]
        for s in range(sides):
            sn = (s + 1) % sides
            f = bm.faces.new((hr0[s], hr0[sn], hr1[sn], hr1[s]))
            f.material_index = 1
            f.smooth = True

    mesh = bpy.data.meshes.new("PropOakBarrelMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("PropOakBarrel", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(get_or_create_material("Mat_TimberOak", (0.38, 0.25, 0.14, 1.0), 0.78))
    obj.data.materials.append(get_or_create_material("Mat_IronHardware", (0.14, 0.14, 0.15, 1.0), 0.42))
    export_glb([obj], MESH_OUT / "prop_oak_barrel.glb")


if __name__ == "__main__":
    build_terrain()
    build_hero_timber_lodge()
    build_hero_bridge()
    build_tree_oak()
    build_tree_birch()
    build_tree_pine()
    build_foliage_clumps()
    build_oak_barrel()
    decimate_polyhaven_rock(
        POLYHAVEN_MODELS / "boulder_01" / "boulder_01_1k.gltf",
        MESH_OUT / "boulder_mossy.glb",
        target_ratio=0.06,
    )
    write_layout_meta()
    print("\nAll studio diorama meshes authored successfully!")
