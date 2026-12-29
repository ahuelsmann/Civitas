"""
Civitas 3 — Reproducible Blender 5.3.1 World & Asset Authoring Pipeline.

Run headless:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python author_civitas3_world.py

Outputs:
  - blender/sources/terrain_12x12_valley.blend
  - blender/sources/civitas3_mountains.blend
  - blender/sources/civitas3_flora.blend
  - blender/sources/civitas3_landscape.blend
  - blender/sources/civitas3_hero_settlement.blend
  - godot/assets/<asset>_lod{0,1,2}.glb (terrain + 19 stylized prop archetypes = 60 GLBs)
  - asset-manifest.json
  - tile-manifest-12x12.json
"""

from __future__ import annotations

import json
import math
import os
import random
import sys
from pathlib import Path
from typing import Dict, List, Tuple

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = Path(__file__).resolve().parent
V3_ROOT = SCRIPT_DIR.parent
SOURCES_DIR = SCRIPT_DIR / "sources"
GODOT_ASSETS_DIR = V3_ROOT / "godot" / "assets"

if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import world_math as wm


def srgb_channel_to_linear(c: float) -> float:
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_linear_rgba(hex_str: str, alpha: float = 1.0) -> Tuple[float, float, float, float]:
    h = hex_str.lstrip("#")
    r = int(h[0:2], 16) / 255.0
    g = int(h[2:4], 16) / 255.0
    b = int(h[4:6], 16) / 255.0
    return (
        srgb_channel_to_linear(r),
        srgb_channel_to_linear(g),
        srgb_channel_to_linear(b),
        alpha,
    )


def reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Ensure a scene & collection exist
    if not bpy.context.scene:
        bpy.data.scenes.new("Scene")


def make_pbr_material(
    name: str,
    hex_color: str,
    roughness: float = 0.84,
    emission_hex: str | None = None,
    emission_strength: float = 0.0,
) -> bpy.types.Material:
    """Creates a strict Art-Bible PBR dielectric material (metallic = 0.0 ALWAYS)."""
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_linear_rgba(hex_color)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = wm.clamp(roughness, 0.70, 0.92)
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.25
    if emission_hex and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_to_linear_rgba(emission_hex)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_vertex_color_material(name: str, roughness: float = 0.86) -> bpy.types.Material:
    """Material reading glTF COLOR_0 vertex color with strict metallic = 0.0."""
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "Col"
    nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = wm.clamp(roughness, 0.70, 0.92)
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.20
    return mat


def build_palette_materials() -> Dict[str, bpy.types.Material]:
    return {
        "meadow_green": make_pbr_material("mat_meadow_green", "#6fa14a", 0.86),
        "meadow_bright": make_pbr_material("mat_meadow_bright", "#82b357", 0.85),
        "meadow_gold": make_pbr_material("mat_meadow_gold", "#a4bd61", 0.84),
        "pine_dark": make_pbr_material("mat_pine_dark", "#2f5d3a", 0.85),
        "pine_mid": make_pbr_material("mat_pine_mid", "#3f7348", 0.83),
        "birch_green": make_pbr_material("mat_birch_green", "#8cb84d", 0.82),
        "birch_gold": make_pbr_material("mat_birch_gold", "#d9c35c", 0.80),
        "birch_bark": make_pbr_material("mat_birch_bark", "#e8e2d5", 0.78),
        "birch_bark_band": make_pbr_material("mat_birch_bark_band", "#756d63", 0.84),
        "larch_gold": make_pbr_material("mat_larch_gold", "#cfa848", 0.82),
        "larch_deep": make_pbr_material("mat_larch_deep", "#b88c38", 0.84),
        "trunk_brown": make_pbr_material("mat_trunk_brown", "#6b4f35", 0.88),
        "oak_timber": make_pbr_material("mat_oak_timber", "#8b6342", 0.82),
        "oak_dark": make_pbr_material("mat_oak_dark", "#6b4a30", 0.86),
        "thatch_gold": make_pbr_material("mat_thatch_gold", "#c9a45c", 0.89),
        "thatch_ridge": make_pbr_material("mat_thatch_ridge", "#b38c46", 0.90),
        "limestone_light": make_pbr_material("mat_limestone_light", "#d6d1c4", 0.84),
        "limestone_mid": make_pbr_material("mat_limestone_mid", "#c9c4b8", 0.86),
        "limestone_shade": make_pbr_material("mat_limestone_shade", "#a6a298", 0.88),
        "snow_cap": make_pbr_material("mat_snow_cap", "#f2f5f7", 0.78),
        "moss_rock": make_pbr_material("mat_moss_rock", "#5c8544", 0.87),
        "linen_cream": make_pbr_material("mat_linen_cream", "#e2d6bc", 0.88),
        "flower_cream": make_pbr_material("mat_flower_cream", "#f5eccd", 0.76),
        "flower_blue": make_pbr_material("mat_flower_blue", "#6c9fd6", 0.76),
        "hearth_glow": make_pbr_material("mat_hearth_glow", "#ffbe55", 0.72, "#ff9e2c", 2.2),
        "ember_glow": make_pbr_material("mat_ember_glow", "#ff8c2e", 0.74, "#ff6f1a", 2.8),
    }


def create_mesh_object(name: str, bm: bmesh.types.BMesh, materials: List[bpy.types.Material],
                       smooth: bool = False) -> bpy.types.Object:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for m in materials:
        mesh.materials.append(m)
    if smooth:
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    else:
        mesh.polygons.foreach_set("use_smooth", [False] * len(mesh.polygons))
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def ground_object_min_z_zero(obj: bpy.types.Object) -> Tuple[List[float], List[float]]:
    """Shifts mesh vertices so min Z == 0.0 (Godot min.Y == 0.0) and returns (bbox_min, bbox_max) in Godot coords."""
    mesh = obj.data
    min_z = min(v.co.z for v in mesh.vertices)
    for v in mesh.vertices:
        v.co.z -= min_z
    mesh.update()
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    # Godot coords: (gx, gy, gz) = (bx, bz, -by)
    gmin = [round(min(xs), 4), round(min(zs), 4), round(-max(ys), 4)]
    gmax = [round(max(xs), 4), round(max(zs), 4), round(-min(ys), 4)]
    return gmin, gmax


def verify_dielectric_materials(obj: bpy.types.Object) -> None:
    for mat in obj.data.materials:
        if mat and mat.use_nodes:
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            if bsdf:
                met = float(bsdf.inputs["Metallic"].default_value)
                assert met == 0.0, f"Material {mat.name} on {obj.name} has metallic={met} != 0.0!"


def tri_count(obj: bpy.types.Object) -> int:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = obj.evaluated_get(depsgraph)
    mesh = eval_obj.to_mesh()
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    eval_obj.to_mesh_clear()
    return count


def export_glb(obj: bpy.types.Object, filepath: Path) -> int:
    """Exports a single object to glTF binary (.glb) with +Y up and returns file size in bytes."""
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    filepath.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=str(filepath),
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_yup=True,
        export_normals=True,
        export_tangents=False,
        export_materials="EXPORT",
        export_animations=False,
        export_cameras=False,
        export_lights=False,
    )
    return filepath.stat().st_size


def export_prop_3_lods(obj: bpy.types.Object, base_name: str, lod1_ratio: float = 0.55,
                       lod2_ratio: float = 0.28) -> Dict:
    """Exports LOD0, LOD1, LOD2 GLBs for a prop and returns asset-manifest metadata."""
    gmin, gmax = ground_object_min_z_zero(obj)
    verify_dielectric_materials(obj)
    assert abs(gmin[1]) < 1e-3, f"{base_name} not grounded at Y=0: gmin={gmin}"

    lods_meta = {}
    # LOD0
    p0 = GODOT_ASSETS_DIR / f"{base_name}_lod0.glb"
    s0 = export_glb(obj, p0)
    t0 = tri_count(obj)
    lods_meta["LOD0"] = {"file": f"assets/{p0.name}", "tris": t0, "bytes": s0}

    # LOD1 & LOD2 via non-destructive temporary duplicate + Decimate
    for tier, ratio in (("LOD1", lod1_ratio), ("LOD2", lod2_ratio)):
        dup = obj.copy()
        dup.data = obj.data.copy()
        bpy.context.scene.collection.objects.link(dup)
        if t0 > 36:
            mod = dup.modifiers.new(name="Decimate", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
        p_tier = GODOT_ASSETS_DIR / f"{base_name}_{tier.lower()}.glb"
        s_tier = export_glb(dup, p_tier)
        t_tier = tri_count(dup)
        lods_meta[tier] = {"file": f"assets/{p_tier.name}", "tris": t_tier, "bytes": s_tier}
        bpy.data.objects.remove(dup, do_unlink=True)

    return {
        "name": base_name,
        "bbox_min_m": gmin,
        "bbox_max_m": gmax,
        "min_y_grounded": abs(gmin[1]) < 1e-3,
        "dielectric_metallic_zero": True,
        "lods": lods_meta,
    }


# =============================================================================
# 1. CONTINUOUS SCULPTED 12x12 VALLEY TERRAIN
# =============================================================================

def build_terrain_mesh(name: str, res: int, mat: bpy.types.Material) -> bpy.types.Object:
    """
    Builds a smooth continuous 48m x 48m sculpted valley terrain with:
      - res x res grid of vertices matching world_math.get_height(gx, gz)
      - clean vertical diorama skirt down to y = -2.2m around outer rim
      - painterly sRGB->linear vertex colors baked into 'Col' (COLOR_0)
    """
    bm = bmesh.new()
    step = (wm.WORLD_HALF * 2.0) / float(res)
    grid: List[List[bmesh.types.BMVert]] = []
    vert_colors: Dict[int, Tuple[float, float, float, float]] = {}

    for iz in range(res + 1):
        row = []
        gz = -wm.WORLD_HALF + iz * step
        for ix in range(res + 1):
            gx = -wm.WORLD_HALF + ix * step
            gy = wm.get_height(gx, gz)
            # Blender (bx, by, bz) = (gx, -gz, gy) -> Godot (gx, gy, gz)
            v = bm.verts.new((gx, -gz, gy))
            row.append(v)
        grid.append(row)

    bm.verts.ensure_lookup_table()
    # Top surface faces
    for iz in range(res):
        for ix in range(res):
            v00 = grid[iz][ix]
            v10 = grid[iz][ix + 1]
            v11 = grid[iz + 1][ix + 1]
            v01 = grid[iz + 1][ix]
            # Winding so normal points +Z in Blender (+Y in Godot)
            bm.faces.new((v00, v01, v11, v10))

    # Add clean sculpted earthen diorama skirt around outer 4 edges down to y = -2.2m
    skirt_y = -2.2
    skirt_col = hex_to_linear_rgba("#8e877a", 1.0)
    edges_chains = [
        [grid[0][ix] for ix in range(res + 1)],                      # North edge (z = -24)
        [grid[iz][res] for iz in range(res + 1)],                    # East edge (x = +24)
        [grid[res][ix] for ix in range(res, -1, -1)],                # South edge (z = +24)
        [grid[iz][0] for iz in range(res, -1, -1)],                  # West edge (x = -24)
    ]
    skirt_verts = set()
    for chain in edges_chains:
        bottom = [bm.verts.new((v.co.x, v.co.y, skirt_y)) for v in chain]
        for bv in bottom:
            skirt_verts.add(bv)
        for i in range(len(chain) - 1):
            bm.faces.new((chain[i], chain[i + 1], bottom[i + 1], bottom[i]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    mesh.materials.append(mat)
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))

    # Assign vertex colors (BYTE_COLOR on CORNER exports cleanly as glTF COLOR_0)
    col_attr = mesh.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    # Precompute per-vertex color
    v_cols = []
    for v in mesh.vertices:
        if v.co.z <= skirt_y + 0.01:
            v_cols.append(skirt_col)
        else:
            gx = v.co.x
            gz = -v.co.y
            sr, sg, sb = wm.get_terrain_color_srgb(gx, gz)
            v_cols.append((
                srgb_channel_to_linear(sr),
                srgb_channel_to_linear(sg),
                srgb_channel_to_linear(sb),
                1.0,
            ))
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            vi = mesh.loops[li].vertex_index
            col_attr.data[li].color = v_cols[vi]

    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def author_terrain() -> Dict:
    reset_scene()
    mat = make_vertex_color_material("mat_terrain_valley", roughness=0.88)
    lods_meta = {}
    objs = {}
    for tier, res in (("LOD0", 144), ("LOD1", 72), ("LOD2", 36)):
        obj = build_terrain_mesh(f"terrain_12x12_valley_{tier.lower()}", res, mat)
        verify_dielectric_materials(obj)
        p = GODOT_ASSETS_DIR / f"terrain_12x12_valley_{tier.lower()}.glb"
        sz = export_glb(obj, p)
        tc = tri_count(obj)
        lods_meta[tier] = {"file": f"assets/{p.name}", "tris": tc, "bytes": sz}
        objs[tier] = obj

    # Keep LOD0 in editable .blend source (remove LOD1/LOD2 from blend to keep repo compact)
    bpy.data.objects.remove(objs["LOD1"], do_unlink=True)
    bpy.data.objects.remove(objs["LOD2"], do_unlink=True)
    SOURCES_DIR.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES_DIR / "terrain_12x12_valley.blend"), compress=True)
    return {
        "name": "terrain_12x12_valley",
        "dielectric_metallic_zero": True,
        "lods": lods_meta,
    }


# =============================================================================
# 2. SCULPTED GEOMETRY HELPERS (ZERO PRIMITIVE HACKS — REAL BMesh SCULPTING)
# =============================================================================

def _add_sculpted_peak_blob(
    bm: bmesh.types.BMesh,
    center: Tuple[float, float, float],
    radius_x: float,
    radius_y: float,
    height: float,
    seed: int,
    ridge_count: int = 5,
    flat_top: float = 0.0,
    dome_power: float = 0.78,
    rings: int = 9,
    segs: int = 16,
    snow_threshold: float = 0.66,
    mat_rock: int = 0,
    mat_shade: int = 1,
    mat_snow: int = 2,
    mat_moss: int = 3,
) -> None:
    """Sculpts a faceted-stylized alpine peak/crag with ridges, strata, and snow cap."""
    rng = random.Random(seed)
    phase = rng.uniform(0.0, math.tau)
    phase2 = rng.uniform(0.0, math.tau)
    cx, cy, cz = center

    ring_verts: List[List[bmesh.types.BMVert]] = []
    for r_idx in range(rings):
        t = r_idx / float(rings - 1)  # 0 at base -> 1 at peak
        if flat_top > 0.0 and t > (1.0 - flat_top):
            # Mesa flat top plateau
            z_norm = 1.0 - flat_top * 0.35
            rad_scale = max(0.06, (1.0 - t) / flat_top * 0.55)
        else:
            z_norm = t
            rad_scale = max(0.02, (1.0 - t) ** dome_power)

        # Stratified rock ledges
        strata = 1.0 + 0.07 * math.sin(t * math.pi * 5.0 + phase)
        ring = []
        for s_idx in range(segs):
            ang = (s_idx / float(segs)) * math.tau
            ridge = 1.0 + 0.22 * math.cos(ang * ridge_count + phase) + 0.11 * math.sin(ang * (ridge_count - 2) + phase2)
            jitter = 1.0 + rng.uniform(-0.06, 0.06) * (1.0 - t * 0.5)
            rx = radius_x * rad_scale * ridge * strata * jitter
            ry = radius_y * rad_scale * ridge * strata * jitter
            # Slight summit lean for organic asymmetry
            lean_x = 0.14 * radius_x * (t ** 1.4) * math.cos(phase)
            lean_y = 0.14 * radius_y * (t ** 1.4) * math.sin(phase)
            vz = cz + height * z_norm
            if r_idx == 0:
                vz = cz
            v = bm.verts.new((cx + lean_x + math.cos(ang) * rx, cy + lean_y + math.sin(ang) * ry, vz))
            ring.append(v)
        ring_verts.append(ring)

    # Summit cap vertex
    top_z = cz + height * (1.0 - flat_top * 0.32 if flat_top > 0.0 else 1.04)
    top_v = bm.verts.new((cx + 0.14 * radius_x * math.cos(phase), cy + 0.14 * radius_y * math.sin(phase), top_z))

    # Connect rings
    for r_idx in range(rings - 1):
        t_mid = (r_idx + 0.5) / float(rings - 1)
        for s_idx in range(segs):
            s_next = (s_idx + 1) % segs
            f = bm.faces.new((
                ring_verts[r_idx][s_idx],
                ring_verts[r_idx][s_next],
                ring_verts[r_idx + 1][s_next],
                ring_verts[r_idx + 1][s_idx],
            ))
            if t_mid >= snow_threshold:
                f.material_index = mat_snow
            elif t_mid < 0.22:
                f.material_index = mat_moss
            elif (s_idx + r_idx) % 3 == 0:
                f.material_index = mat_shade
            else:
                f.material_index = mat_rock

    # Summit cap faces
    for s_idx in range(segs):
        s_next = (s_idx + 1) % segs
        f = bm.faces.new((ring_verts[-1][s_idx], ring_verts[-1][s_next], top_v))
        f.material_index = mat_snow if snow_threshold <= 0.98 else mat_rock


def author_mountains(mats: Dict[str, bpy.types.Material]) -> List[Dict]:
    reset_scene()
    mats = build_palette_materials()
    m_list = [mats["limestone_mid"], mats["limestone_shade"], mats["snow_cap"], mats["moss_rock"]]
    results = []

    specs = [
        ("mountain_twin_peak", [
            ((-0.65, -0.20, 0.0), 1.85, 1.65, 4.35, 101, 5, 0.0, 0.72, 0.60),
            ((0.95, 0.35, 0.0), 1.50, 1.35, 3.15, 102, 4, 0.0, 0.76, 0.64),
            ((-0.10, 0.95, 0.0), 1.15, 1.05, 1.65, 103, 5, 0.0, 0.85, 1.20),
        ]),
        ("mountain_ridge_spire", [
            ((0.0, 0.0, 0.0), 1.80, 1.45, 4.65, 201, 6, 0.0, 0.68, 0.58),
            ((-1.05, 0.45, 0.0), 1.25, 1.10, 2.25, 202, 5, 0.0, 0.82, 0.75),
            ((1.05, -0.50, 0.0), 1.15, 1.00, 1.85, 203, 4, 0.0, 0.86, 1.20),
        ]),
        ("mountain_mesa_cliff", [
            ((0.0, 0.0, 0.0), 2.10, 1.85, 3.40, 301, 5, 0.28, 0.55, 0.66),
            ((1.10, 0.65, 0.0), 1.15, 1.05, 1.95, 302, 4, 0.20, 0.65, 1.20),
        ]),
        ("mountain_snow_dome", [
            ((0.0, 0.0, 0.0), 2.25, 2.05, 3.85, 401, 4, 0.0, 0.52, 0.48),
            ((-1.15, -0.60, 0.0), 1.20, 1.10, 1.75, 402, 4, 0.0, 0.65, 0.78),
        ]),
        ("hill_limestone_outcrop", [
            ((0.0, 0.0, 0.0), 1.45, 1.25, 1.55, 501, 5, 0.12, 0.72, 1.20),
            ((0.75, 0.35, 0.0), 0.90, 0.80, 0.95, 502, 4, 0.0, 0.78, 1.20),
        ]),
        ("hill_meadow_tor", [
            ((0.0, 0.0, 0.0), 1.55, 1.40, 1.15, 601, 4, 0.0, 0.58, 1.20),
            ((0.25, -0.15, 0.55), 0.72, 0.62, 0.92, 602, 5, 0.0, 0.70, 1.20),
            ((-0.45, 0.25, 0.40), 0.55, 0.50, 0.68, 603, 4, 0.0, 0.74, 1.20),
        ]),
    ]

    for idx, (name, blobs) in enumerate(specs):
        bm = bmesh.new()
        for (c, rx, ry, h, sd, rc, ft, dp, st) in blobs:
            _add_sculpted_peak_blob(bm, c, rx, ry, h, sd, rc, ft, dp, snow_threshold=st)
        obj = create_mesh_object(name, bm, m_list, smooth=False)
        results.append(export_prop_3_lods(obj, name, lod1_ratio=0.52, lod2_ratio=0.28))
        # Arrange nicely for inspection in .blend source
        obj.location = (idx * 6.0, 0.0, 0.0)

    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES_DIR / "civitas3_mountains.blend"), compress=True)
    return results


# =============================================================================
# 3. TREES & FLORA (SCULPTED SCALLOPED BOUGHS & FACETED CANOPIES)
# =============================================================================

def _add_curved_trunk(
    bm: bmesh.types.BMesh,
    base_r: float,
    top_r: float,
    height: float,
    bend_x: float,
    bend_y: float,
    segs: int = 7,
    rings: int = 6,
    mat_idx: int = 0,
    band_mat_idx: int | None = None,
) -> Tuple[float, float, float]:
    ring_vs = []
    for r_i in range(rings):
        t = r_i / float(rings - 1)
        flare = 1.28 if r_i == 0 else 1.0
        rad = wm.lerp(base_r, top_r, t) * flare
        ox = bend_x * (t ** 1.5)
        oy = bend_y * (t ** 1.5)
        oz = height * t
        ring = []
        for s_i in range(segs):
            ang = (s_i / float(segs)) * math.tau
            v = bm.verts.new((ox + math.cos(ang) * rad, oy + math.sin(ang) * rad, oz))
            ring.append(v)
        ring_vs.append(ring)

    for r_i in range(rings - 1):
        for s_i in range(segs):
            sn = (s_i + 1) % segs
            f = bm.faces.new((ring_vs[r_i][s_i], ring_vs[r_i][sn], ring_vs[r_i + 1][sn], ring_vs[r_i + 1][s_i]))
            if band_mat_idx is not None and r_i in (1, 3) and s_i % 3 == 0:
                f.material_index = band_mat_idx
            else:
                f.material_index = mat_idx

    top_center = (bend_x, bend_y, height)
    return top_center


def _add_scalloped_bough_tier(
    bm: bmesh.types.BMesh,
    center: Tuple[float, float, float],
    outer_r: float,
    height: float,
    lobes: int,
    droop: float,
    seed: int,
    mat_top: int,
    mat_under: int,
) -> None:
    """Creates a lush sculpted scalloped evergreen bough tier (NOT a primitive cone!)."""
    rng = random.Random(seed)
    cx, cy, cz = center
    segs = lobes * 2
    phase = rng.uniform(0.0, math.tau)

    base_ring = []
    mid_ring = []
    for i in range(segs):
        ang = (i / float(segs)) * math.tau + phase
        is_lobe = (i % 2 == 0)
        r_mult = (1.06 + rng.uniform(-0.08, 0.10)) if is_lobe else (0.64 + rng.uniform(-0.05, 0.05))
        z_drop = -droop * (1.0 if is_lobe else 0.35)
        bx = cx + math.cos(ang) * outer_r * r_mult
        by = cy + math.sin(ang) * outer_r * r_mult
        base_ring.append(bm.verts.new((bx, by, cz + z_drop)))

        mx = cx + math.cos(ang) * outer_r * r_mult * 0.56
        my = cy + math.sin(ang) * outer_r * r_mult * 0.56
        mid_ring.append(bm.verts.new((mx, my, cz + height * 0.52)))

    apex = bm.verts.new((cx + rng.uniform(-0.04, 0.04), cy + rng.uniform(-0.04, 0.04), cz + height))
    under_center = bm.verts.new((cx, cy, cz + 0.08))

    for i in range(segs):
        ni = (i + 1) % segs
        f1 = bm.faces.new((base_ring[i], base_ring[ni], mid_ring[ni], mid_ring[i]))
        f1.material_index = mat_top
        f2 = bm.faces.new((mid_ring[i], mid_ring[ni], apex))
        f2.material_index = mat_top
        fu = bm.faces.new((base_ring[ni], base_ring[i], under_center))
        fu.material_index = mat_under


def _add_faceted_foliage_puff(
    bm: bmesh.types.BMesh,
    center: Tuple[float, float, float],
    rx: float,
    ry: float,
    rz: float,
    seed: int,
    mat_idx: int,
) -> None:
    """Sculpted organic icosahedral canopy cluster with directional noise (NOT a raw sphere)."""
    rng = random.Random(seed)
    res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    verts = res["verts"]
    cx, cy, cz = center
    for v in verts:
        n = 1.0 + 0.18 * math.sin(v.co.x * 3.1 + seed) * math.cos(v.co.y * 2.7 - seed) + rng.uniform(-0.07, 0.07)
        # Flatten bottom slightly for stylized canopy massing
        z_squash = 0.72 if v.co.z < 0.0 else 1.05
        v.co = Vector((
            cx + v.co.x * rx * n,
            cy + v.co.y * ry * n,
            cz + v.co.z * rz * z_squash * n,
        ))
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_idx


def author_flora() -> List[Dict]:
    reset_scene()
    mats = build_palette_materials()
    results = []

    # 1. tree_nordic_pine_tall
    bm = bmesh.new()
    _add_curved_trunk(bm, 0.14, 0.05, 1.85, 0.06, -0.04, mat_idx=0)
    tiers = [
        (0.85, 1.02, 0.85, 7, 0.18, 11, 1, 2),
        (1.38, 0.84, 0.78, 7, 0.15, 12, 2, 1),
        (1.88, 0.66, 0.70, 6, 0.12, 13, 1, 2),
        (2.34, 0.48, 0.62, 6, 0.09, 14, 2, 1),
        (2.74, 0.30, 0.56, 5, 0.06, 15, 2, 1),
    ]
    for z, r, h, lb, dr, sd, mt, mu in tiers:
        _add_scalloped_bough_tier(bm, (0.04 * (z / 3.0), -0.03 * (z / 3.0), z), r, h, lb, dr, sd, mt, mu)
    obj1 = create_mesh_object("tree_nordic_pine_tall", bm, [mats["trunk_brown"], mats["pine_dark"], mats["pine_mid"]])
    results.append(export_prop_3_lods(obj1, "tree_nordic_pine_tall", 0.58, 0.32))

    # 2. tree_nordic_pine_broad
    bm = bmesh.new()
    _add_curved_trunk(bm, 0.18, 0.06, 1.55, -0.05, 0.05, mat_idx=0)
    tiers_b = [
        (0.68, 1.24, 0.82, 8, 0.22, 21, 1, 2),
        (1.18, 1.00, 0.76, 7, 0.18, 22, 2, 1),
        (1.66, 0.74, 0.68, 6, 0.14, 23, 1, 2),
        (2.08, 0.46, 0.60, 5, 0.09, 24, 2, 1),
    ]
    for z, r, h, lb, dr, sd, mt, mu in tiers_b:
        _add_scalloped_bough_tier(bm, (-0.03, 0.03, z), r, h, lb, dr, sd, mt, mu)
    obj2 = create_mesh_object("tree_nordic_pine_broad", bm, [mats["trunk_brown"], mats["pine_dark"], mats["pine_mid"]])
    results.append(export_prop_3_lods(obj2, "tree_nordic_pine_broad", 0.58, 0.32))
    obj2.location = (4.0, 0.0, 0.0)

    # 3. tree_silver_birch (crisp cream bark + golden-green sunlit canopy puffs)
    bm = bmesh.new()
    _add_curved_trunk(bm, 0.11, 0.045, 2.05, 0.14, -0.08, segs=7, rings=7, mat_idx=0, band_mat_idx=1)
    # Secondary fork branch
    b_res = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=6, radius1=0.05, radius2=0.025, depth=0.95,
        matrix=Matrix.Translation((-0.18, 0.14, 1.72)) @ Euler((0.35, -0.45, 0.2)).to_matrix().to_4x4(),
    )
    for f in bm.faces:
        if all(v in b_res["verts"] for v in f.verts):
            f.material_index = 0
    puffs = [
        ((0.15, -0.05, 2.38), 0.78, 0.72, 0.62, 31, 2),
        ((-0.38, 0.22, 2.15), 0.62, 0.58, 0.50, 32, 3),
        ((0.52, 0.25, 1.98), 0.55, 0.50, 0.45, 33, 2),
        ((-0.10, -0.45, 1.92), 0.52, 0.48, 0.42, 34, 3),
        ((0.05, 0.12, 2.82), 0.52, 0.48, 0.44, 35, 3),
    ]
    for c, rx, ry, rz, sd, mi in puffs:
        _add_faceted_foliage_puff(bm, c, rx, ry, rz, sd, mi)
    obj3 = create_mesh_object(
        "tree_silver_birch", bm,
        [mats["birch_bark"], mats["birch_bark_band"], mats["birch_green"], mats["birch_gold"]],
    )
    results.append(export_prop_3_lods(obj3, "tree_silver_birch", 0.55, 0.30))
    obj3.location = (8.0, 0.0, 0.0)

    # 4. tree_golden_larch (warm autumn-gold alpine accent)
    bm = bmesh.new()
    _add_curved_trunk(bm, 0.12, 0.04, 1.75, -0.05, -0.05, mat_idx=0)
    tiers_l = [
        (0.75, 0.96, 0.72, 7, 0.16, 41, 1, 2),
        (1.24, 0.78, 0.68, 7, 0.14, 42, 2, 1),
        (1.70, 0.58, 0.62, 6, 0.11, 43, 1, 2),
        (2.12, 0.38, 0.54, 5, 0.08, 44, 1, 2),
    ]
    for z, r, h, lb, dr, sd, mt, mu in tiers_l:
        _add_scalloped_bough_tier(bm, (-0.03, -0.03, z), r, h, lb, dr, sd, mt, mu)
    obj4 = create_mesh_object("tree_golden_larch", bm, [mats["trunk_brown"], mats["larch_gold"], mats["larch_deep"]])
    results.append(export_prop_3_lods(obj4, "tree_golden_larch", 0.58, 0.32))
    obj4.location = (12.0, 0.0, 0.0)

    # 5. flora_meadow_tuft (curved grass blades + tiny Nordic wildflowers)
    bm = bmesh.new()
    rng = random.Random(55)
    for i in range(11):
        ang = (i / 11.0) * math.tau + rng.uniform(-0.2, 0.2)
        dist = rng.uniform(0.03, 0.22)
        h = rng.uniform(0.28, 0.46)
        lean = rng.uniform(0.10, 0.22)
        bx, by = math.cos(ang) * dist, math.sin(ang) * dist
        nx, ny = -math.sin(ang) * 0.035, math.cos(ang) * 0.035
        v0 = bm.verts.new((bx - nx, by - ny, 0.0))
        v1 = bm.verts.new((bx + nx, by + ny, 0.0))
        v2 = bm.verts.new((bx + math.cos(ang) * lean * 0.45 + nx * 0.6, by + math.sin(ang) * lean * 0.45 + ny * 0.6, h * 0.55))
        v3 = bm.verts.new((bx + math.cos(ang) * lean * 0.45 - nx * 0.6, by + math.sin(ang) * lean * 0.45 - ny * 0.6, h * 0.55))
        vt = bm.verts.new((bx + math.cos(ang) * lean, by + math.sin(ang) * lean, h))
        f1 = bm.faces.new((v0, v1, v2, v3))
        f2 = bm.faces.new((v3, v2, vt))
        mi = 0 if i % 2 == 0 else 1
        f1.material_index = mi
        f2.material_index = mi
    # 4 tiny wildflower blooms
    for i in range(4):
        ang = i * 1.55 + 0.4
        fx, fy, fz = math.cos(ang) * 0.19, math.sin(ang) * 0.19, rng.uniform(0.32, 0.44)
        res = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.055, matrix=Matrix.Translation((fx, fy, fz)))
        fmi = 2 if i % 2 == 0 else 3
        for f in bm.faces:
            if all(v in res["verts"] for v in f.verts):
                f.material_index = fmi
    obj5 = create_mesh_object(
        "flora_meadow_tuft", bm,
        [mats["meadow_bright"], mats["meadow_gold"], mats["flower_cream"], mats["flower_blue"]],
    )
    results.append(export_prop_3_lods(obj5, "flora_meadow_tuft", 0.65, 0.40))
    obj5.location = (16.0, 0.0, 0.0)

    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES_DIR / "civitas3_flora.blend"), compress=True)
    return results


# =============================================================================
# 4. RIVER / COAST / LANDSCAPE PROPS
# =============================================================================

def _add_box_part(bm: bmesh.types.BMesh, size: Tuple[float, float, float],
                  loc: Tuple[float, float, float], rot: Tuple[float, float, float] = (0, 0, 0),
                  mat_idx: int = 0) -> None:
    mat = (
        Matrix.Translation(loc)
        @ Euler(rot).to_matrix().to_4x4()
        @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    )
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = set(res["verts"])
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_idx


def _add_sculpted_boulder(bm: bmesh.types.BMesh, center: Tuple[float, float, float],
                          rx: float, ry: float, rz: float, seed: int,
                          mat_rock: int = 0, mat_moss: int = 1) -> None:
    rng = random.Random(seed)
    res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    verts = res["verts"]
    cx, cy, cz = center
    for v in verts:
        n = 1.0 + 0.22 * math.sin(v.co.x * 2.5 + seed) * math.cos(v.co.y * 2.8 - seed) + rng.uniform(-0.08, 0.08)
        z_flat = 0.55 if v.co.z < -0.2 else 1.0
        v.co = Vector((cx + v.co.x * rx * n, cy + v.co.y * ry * n, cz + v.co.z * rz * z_flat * n))
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            nz = f.calc_center_median().z - cz
            f.material_index = mat_moss if (nz > rz * 0.42 and mat_moss >= 0) else mat_rock


def author_landscape() -> List[Dict]:
    reset_scene()
    mats = build_palette_materials()
    results = []

    # 1. rock_river_boulder
    bm = bmesh.new()
    _add_sculpted_boulder(bm, (0.0, 0.0, 0.28), 0.52, 0.44, 0.36, 701, 0, 2)
    _add_sculpted_boulder(bm, (0.42, 0.22, 0.18), 0.32, 0.28, 0.24, 702, 1, 2)
    _add_sculpted_boulder(bm, (-0.36, -0.18, 0.14), 0.26, 0.24, 0.20, 703, 0, -1)
    obj1 = create_mesh_object("rock_river_boulder", bm, [mats["limestone_mid"], mats["limestone_shade"], mats["moss_rock"]])
    results.append(export_prop_3_lods(obj1, "rock_river_boulder", 0.55, 0.30))

    # 2. rock_coastal_stack
    bm = bmesh.new()
    _add_sculpted_peak_blob(bm, (0.0, 0.0, 0.0), 0.92, 0.78, 1.85, 801, 5, flat_top=0.18, dome_power=0.62, snow_threshold=1.5, mat_rock=0, mat_shade=1, mat_snow=0, mat_moss=1)
    _add_sculpted_boulder(bm, (0.78, -0.32, 0.28), 0.48, 0.42, 0.38, 802, 1, -1)
    _add_sculpted_boulder(bm, (-0.65, 0.40, 0.22), 0.38, 0.34, 0.28, 803, 0, -1)
    obj2 = create_mesh_object("rock_coastal_stack", bm, [mats["limestone_mid"], mats["limestone_shade"], mats["limestone_light"], mats["moss_rock"]])
    results.append(export_prop_3_lods(obj2, "rock_coastal_stack", 0.52, 0.28))
    obj2.location = (5.0, 0.0, 0.0)

    # 3. prop_timber_bridge (4.6m arched Nordic oak bridge spanning cleanly across river banks)
    bm = bmesh.new()
    span = 4.6
    width = 1.45
    num_planks = 15
    # Stone abutments on both banks
    for side in (-1.0, 1.0):
        _add_box_part(bm, (0.72, width + 0.32, 0.65), (side * (span * 0.5 - 0.12), 0.0, 0.32), mat_idx=2)
    # Arched timber planks
    for i in range(num_planks):
        u = (i + 0.5) / float(num_planks)
        x = (u - 0.5) * span
        arch_z = 0.52 + 0.42 * math.sin(u * math.pi)
        slope_ang = math.atan2(0.42 * math.pi * math.cos(u * math.pi), span)
        _add_box_part(bm, (span / num_planks * 0.84, width, 0.09), (x, 0.0, arch_z), (0.0, -slope_ang, 0.0), mat_idx=0)
    # Side stringers & vertical railing posts + handrails
    for sy in (-width * 0.48, width * 0.48):
        for p_i in range(5):
            u = p_i / 4.0
            x = (u - 0.5) * (span - 0.4)
            arch_z = 0.52 + 0.42 * math.sin(u * math.pi)
            _add_box_part(bm, (0.11, 0.11, 0.72), (x, sy, arch_z + 0.32), mat_idx=1)
        # Curved handrail segments
        for s_i in range(4):
            u0 = s_i / 4.0
            u1 = (s_i + 1) / 4.0
            x0, x1 = (u0 - 0.5) * (span - 0.4), (u1 - 0.5) * (span - 0.4)
            z0, z1 = 0.52 + 0.42 * math.sin(u0 * math.pi) + 0.64, 0.52 + 0.42 * math.sin(u1 * math.pi) + 0.64
            seg_len = math.hypot(x1 - x0, z1 - z0) + 0.05
            ang = math.atan2(z1 - z0, x1 - x0)
            _add_box_part(bm, (seg_len, 0.09, 0.08), ((x0 + x1) * 0.5, sy, (z0 + z1) * 0.5), (0.0, -ang, 0.0), mat_idx=0)
            # Lower arch beam
            _add_box_part(bm, (seg_len, 0.12, 0.16), ((x0 + x1) * 0.5, sy * 0.90, (z0 + z1) * 0.5 - 0.74), (0.0, -ang, 0.0), mat_idx=1)
    obj3 = create_mesh_object("prop_timber_bridge", bm, [mats["oak_timber"], mats["oak_dark"], mats["limestone_mid"]])
    results.append(export_prop_3_lods(obj3, "prop_timber_bridge", 0.62, 0.38))
    obj3.location = (11.0, 0.0, 0.0)

    # 4. prop_wooden_jetty (4.2m coastal oak pier extending into turquoise bay)
    bm = bmesh.new()
    length = 4.2
    width = 1.35
    # Pilings extending down into water
    for ix in range(4):
        x = -length * 0.45 + ix * (length * 0.30)
        for sy in (-width * 0.44, width * 0.44):
            h = 1.15 if ix < 3 else 1.32  # taller mooring bollards at pier end
            _add_box_part(bm, (0.14, 0.14, h), (x, sy, h * 0.5), mat_idx=1)
    # Longitudinal stringers
    for sy in (-width * 0.38, width * 0.38):
        _add_box_part(bm, (length, 0.12, 0.14), (0.0, sy, 0.88), mat_idx=1)
    # Deck planks
    for i in range(14):
        x = -length * 0.48 + (i + 0.5) * (length * 0.96 / 14.0)
        _add_box_part(bm, (0.24, width, 0.07), (x, 0.0, 0.98), mat_idx=0)
    # Small supply crate on pier
    _add_box_part(bm, (0.42, 0.42, 0.38), (-0.85, 0.28, 1.20), (0.0, 0.0, 0.25), mat_idx=2)
    obj4 = create_mesh_object("prop_wooden_jetty", bm, [mats["oak_timber"], mats["oak_dark"], mats["linen_cream"]])
    results.append(export_prop_3_lods(obj4, "prop_wooden_jetty", 0.65, 0.42))
    obj4.location = (18.0, 0.0, 0.0)

    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES_DIR / "civitas3_landscape.blend"), compress=True)
    return results


# =============================================================================
# 5. SUNLIT HERO SETTLEMENT HEARTH ASSETS
# =============================================================================

def author_hero_settlement() -> List[Dict]:
    reset_scene()
    mats = build_palette_materials()
    results = []

    # 1. hero_hearth_lodge (Nordic timber + pitched golden thatch + stone chimney + warm glowing windows)
    bm = bmesh.new()
    # Materials: 0=oak_timber, 1=oak_dark, 2=thatch_gold, 3=thatch_ridge, 4=limestone_light, 5=hearth_glow
    # Sunlit limestone foundation plinth
    _add_box_part(bm, (3.20, 2.35, 0.34), (0.0, 0.0, 0.17), mat_idx=4)
    # Main timber walls
    _add_box_part(bm, (2.92, 2.08, 1.22), (0.0, 0.0, 0.95), mat_idx=0)
    # Corner timber posts & horizontal beams
    for sx in (-1.48, 1.48):
        for sy in (-1.06, 1.06):
            _add_box_part(bm, (0.16, 0.16, 1.32), (sx, sy, 0.96), mat_idx=1)
    # Front porch overhang & oak door (facing -Y in Blender => +Z in Godot)
    _add_box_part(bm, (0.64, 0.10, 0.96), (0.0, -1.06, 0.82), mat_idx=1)
    _add_box_part(bm, (1.10, 0.62, 0.18), (0.0, -1.36, 0.09), mat_idx=4)  # stone entry step
    for sx in (-0.48, 0.48):
        _add_box_part(bm, (0.11, 0.11, 1.18), (sx, -1.52, 0.77), mat_idx=1)
    # Warm glowing hearth windows (front + sides)
    for sx in (-0.86, 0.86):
        _add_box_part(bm, (0.42, 0.08, 0.42), (sx, -1.05, 1.02), mat_idx=5)
        _add_box_part(bm, (0.48, 0.09, 0.06), (sx, -1.06, 0.80), mat_idx=1)
    for sx in (-1.47, 1.47):
        _add_box_part(bm, (0.08, 0.46, 0.42), (sx, 0.0, 1.02), mat_idx=5)
    # Steep pitched golden thatch roof (extruded triangular prism with thick overhanging eaves)
    roof_len = 3.56
    roof_w = 1.48
    eave_z = 1.42
    ridge_z = 2.74
    v_fl = bm.verts.new((-roof_len * 0.5, -roof_w, eave_z))
    v_fr = bm.verts.new((roof_len * 0.5, -roof_w, eave_z))
    v_bl = bm.verts.new((-roof_len * 0.5, roof_w, eave_z))
    v_br = bm.verts.new((roof_len * 0.5, roof_w, eave_z))
    v_rl = bm.verts.new((-roof_len * 0.5, 0.0, ridge_z))
    v_rr = bm.verts.new((roof_len * 0.5, 0.0, ridge_z))
    for verts, mi in (
        ((v_fl, v_fr, v_rr, v_rl), 2),
        ((v_br, v_bl, v_rl, v_rr), 2),
        ((v_bl, v_fl, v_rl), 0),
        ((v_fr, v_br, v_rr), 0),
        ((v_fl, v_bl, v_br, v_fr), 1),
    ):
        f = bm.faces.new(verts)
        f.material_index = mi
    # Thatch ridge cap & Nordic crossed gable beams
    _add_box_part(bm, (roof_len + 0.14, 0.24, 0.20), (0.0, 0.0, ridge_z + 0.04), mat_idx=3)
    # Porch mini-gable roof
    _add_box_part(bm, (1.18, 0.72, 0.14), (0.0, -1.34, 1.38), (0.24, 0.0, 0.0), mat_idx=2)
    # Sunlit limestone hearth chimney rising through roof
    _add_box_part(bm, (0.56, 0.56, 2.25), (0.88, 0.42, 2.08), mat_idx=4)
    _add_box_part(bm, (0.68, 0.68, 0.12), (0.88, 0.42, 3.22), mat_idx=4)

    obj1 = create_mesh_object(
        "hero_hearth_lodge", bm,
        [mats["oak_timber"], mats["oak_dark"], mats["thatch_gold"], mats["thatch_ridge"], mats["limestone_light"], mats["hearth_glow"]],
    )
    results.append(export_prop_3_lods(obj1, "hero_hearth_lodge", 0.65, 0.42))

    # 2. hero_campfire_ring (sunlit river stone ring + split oak logs + glowing ember heart)
    bm = bmesh.new()
    for i in range(10):
        ang = (i / 10.0) * math.tau
        _add_sculpted_boulder(bm, (math.cos(ang) * 0.54, math.sin(ang) * 0.54, 0.10), 0.16, 0.14, 0.12, 900 + i, 0, -1)
    # Stacked split oak logs
    for i in range(5):
        ang = (i / 5.0) * math.tau + 0.25
        _add_box_part(bm, (0.58, 0.09, 0.09), (math.cos(ang) * 0.12, math.sin(ang) * 0.12, 0.20), (0.0, 0.48, ang), mat_idx=1)
    # Glowing ember mound
    _add_sculpted_boulder(bm, (0.0, 0.0, 0.14), 0.24, 0.24, 0.16, 950, 2, -1)
    obj2 = create_mesh_object("hero_campfire_ring", bm, [mats["limestone_light"], mats["oak_dark"], mats["ember_glow"]])
    results.append(export_prop_3_lods(obj2, "hero_campfire_ring", 0.55, 0.32))
    obj2.location = (5.0, 0.0, 0.0)

    # 3. hero_supply_cart (two-wheeled Nordic oak handcart with crate & cream linen sacks)
    bm = bmesh.new()
    # Cart bed & side rails
    _add_box_part(bm, (1.15, 0.72, 0.08), (0.0, 0.0, 0.42), mat_idx=0)
    for sy in (-0.34, 0.34):
        _add_box_part(bm, (1.15, 0.06, 0.30), (0.0, sy, 0.58), mat_idx=0)
    _add_box_part(bm, (0.06, 0.72, 0.30), (-0.55, 0.0, 0.58), mat_idx=0)
    # Handles extending forward
    for sy in (-0.28, 0.28):
        _add_box_part(bm, (0.72, 0.06, 0.06), (0.85, sy, 0.40), (0.0, 0.06, 0.0), mat_idx=1)
    # Two spoked oak wheels (octagonal sculpted rims + axle)
    _add_box_part(bm, (0.08, 0.92, 0.08), (-0.05, 0.0, 0.34), mat_idx=1)
    for sy in (-0.44, 0.44):
        w_res = bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=10, radius1=0.34, radius2=0.34, depth=0.07,
            matrix=Matrix.Translation((-0.05, sy, 0.34)) @ Euler((math.pi * 0.5, 0.0, 0.0)).to_matrix().to_4x4(),
        )
        for f in bm.faces:
            if all(v in w_res["verts"] for v in f.verts):
                f.material_index = 1
    # Wooden supply crate + cream linen sack
    _add_box_part(bm, (0.44, 0.42, 0.36), (-0.22, 0.04, 0.64), (0.0, 0.0, 0.12), mat_idx=0)
    _add_sculpted_boulder(bm, (0.28, -0.04, 0.62), 0.24, 0.20, 0.18, 960, 2, -1)
    obj3 = create_mesh_object("hero_supply_cart", bm, [mats["oak_timber"], mats["oak_dark"], mats["linen_cream"]])
    results.append(export_prop_3_lods(obj3, "hero_supply_cart", 0.60, 0.36))
    obj3.location = (9.0, 0.0, 0.0)

    # 4. hero_sunlit_menhir (bright sunlit limestone monolith with subtle relief band & mossy base stones)
    bm = bmesh.new()
    _add_sculpted_peak_blob(
        bm, (0.0, 0.0, 0.0), 0.50, 0.34, 2.35, 991,
        ridge_count=4, flat_top=0.14, dome_power=0.36, rings=8, segs=10,
        snow_threshold=1.5, mat_rock=0, mat_shade=1, mat_snow=0, mat_moss=2,
    )
    # Base ring stones in sunlit limestone
    _add_sculpted_boulder(bm, (0.45, 0.22, 0.14), 0.24, 0.20, 0.16, 992, 0, 2)
    _add_sculpted_boulder(bm, (-0.42, -0.18, 0.12), 0.20, 0.18, 0.14, 993, 1, 2)
    obj4 = create_mesh_object("hero_sunlit_menhir", bm, [mats["limestone_light"], mats["limestone_mid"], mats["moss_rock"]])
    results.append(export_prop_3_lods(obj4, "hero_sunlit_menhir", 0.55, 0.30))
    obj4.location = (13.0, 0.0, 0.0)

    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES_DIR / "civitas3_hero_settlement.blend"), compress=True)
    return results


# =============================================================================
# MAIN ENTRYPOINT
# =============================================================================

def main() -> None:
    GODOT_ASSETS_DIR.mkdir(parents=True, exist_ok=True)
    SOURCES_DIR.mkdir(parents=True, exist_ok=True)

    print("[Civitas3 Blender] 1/5 Authoring continuous 12x12 valley terrain...")
    terrain_meta = author_terrain()

    print("[Civitas3 Blender] 2/5 Authoring 6 unique mountain/hill archetypes...")
    mountains_meta = author_mountains({})

    print("[Civitas3 Blender] 3/5 Authoring 5 unique tree/flora archetypes...")
    flora_meta = author_flora()

    print("[Civitas3 Blender] 4/5 Authoring 4 river/coast/landscape props...")
    landscape_meta = author_landscape()

    print("[Civitas3 Blender] 5/5 Authoring 4 sunlit hero settlement hearth assets...")
    hero_meta = author_hero_settlement()

    all_assets = [terrain_meta] + mountains_meta + flora_meta + landscape_meta + hero_meta
    glb_bytes = sum(p.stat().st_size for p in GODOT_ASSETS_DIR.glob("*.glb"))
    blend_bytes = sum(p.stat().st_size for p in SOURCES_DIR.glob("*.blend"))

    asset_manifest = {
        "schema_version": "1.0.0",
        "blender_version": bpy.app.version_string,
        "style_tag": "tactile-stylized-4x-nordic-valley",
        "asset_count": len(all_assets),
        "glb_file_count": len(list(GODOT_ASSETS_DIR.glob("*.glb"))),
        "blend_file_count": len(list(SOURCES_DIR.glob("*.blend"))),
        "total_glb_bytes": glb_bytes,
        "total_blend_bytes": blend_bytes,
        "total_binary_mb": round((glb_bytes + blend_bytes) / (1024 * 1024), 3),
        "all_dielectric_metallic_zero": all(a["dielectric_metallic_zero"] for a in all_assets),
        "assets": all_assets,
    }
    (V3_ROOT / "asset-manifest.json").write_text(json.dumps(asset_manifest, indent=2), encoding="utf-8")

    tile_manifest = wm.generate_144_tile_manifest()
    (V3_ROOT / "tile-manifest-12x12.json").write_text(json.dumps(tile_manifest, indent=2), encoding="utf-8")

    print(
        f"[Civitas3 Blender] DONE: {asset_manifest['asset_count']} assets "
        f"({asset_manifest['glb_file_count']} GLBs + {asset_manifest['blend_file_count']} .blend = "
        f"{asset_manifest['total_binary_mb']} MB), "
        f"Tiles={tile_manifest['tile_count']} Unique={tile_manifest['unique_signature_count']} "
        f"BreathingRoom={tile_manifest['breathing_room_ratio']*100:.1f}%"
    )


if __name__ == "__main__":
    main()
