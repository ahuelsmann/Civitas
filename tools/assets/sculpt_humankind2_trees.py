#!/usr/bin/env python3
"""
Blender 5.3.1 Headless Botanical Painterly Tree Sculptor for Civitas 3 ("Beat Humankind 2").

Generates 5 ultra-efficient, lush botanical leaf-cluster tree GLBs (~95-140 tris each!):
  - tree_stylized_oak_a.glb   (broad asymmetrical painterly oak crown)
  - tree_stylized_oak_b.glb   (tall twin-lobed woodland oak crown)
  - tree_stylized_birch.glb   (graceful airy birch crown + slender trunk)
  - tree_stylized_pine.glb    (feathery tiered painterly conifer boughs)
  - jungle_canopy_tree.glb    (wide umbrella rainforest canopy + buttressed trunk)

Technique (Humankind 1/2, The Witness, Ghost of Tsushima):
  1. Sculpted rooted low-poly trunk + upper branch forks (~28-36 tris)
  2. 20-26 gently cupped 4-triangle botanical leaf-cluster cards (~80-104 tris)
     arranged in organic overlapping dome/tier clusters
  3. Transferred smooth spherical dome-normals baked directly into vertex normals
     so individual card seams vanish and the crown lights as one plush painted volume
  4. Soft Ambient-Occlusion Vertex Colors (`Col`) matching `wegC_foliage.gdshader`:
     - R: vertical canopy height gradient (0 bottom -> 1 crown top)
     - G: sunlit outer-upper bias (0 interior -> 1 sunlit outer tips)
     - B: wind sway weight (0 near trunk -> 1 outer tips)
     - A: soft canopy ambient occlusion (0.38 dark mossy interior -> 1.0 sunlit exterior)

Run:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python tools/assets/sculpt_humankind2_trees.py
"""

from __future__ import annotations

import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = REPO_ROOT / "src" / "Civitas.Rendering.Godot" / "assets" / "glb"


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name: str, color: tuple[float, float, float, float], double_sided: bool = False, use_vcol: bool = False) -> bpy.types.Material:
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Roughness"].default_value = 0.88
        if use_vcol:
            vcol_node = mat.node_tree.nodes.new("ShaderNodeVertexColor")
            vcol_node.layer_name = "Col"
            mat.node_tree.links.new(vcol_node.outputs["Color"], bsdf.inputs["Base Color"])
    mat.use_backface_culling = not double_sided
    return mat


def build_trunk_object(
    name: str,
    height: float,
    base_r: float,
    top_r: float,
    lean_x: float = 0.0,
    lean_y: float = 0.0,
    sides: int = 6,
    fork_specs: list[tuple[float, float, float, float]] | None = None,
    mat: bpy.types.Material | None = None,
) -> bpy.types.Object:
    """Build a rooted, gently tapered low-poly trunk with optional upper bough stubs (~28-40 tris)."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # 3 vertical rings: flared root base (z=-0.08), mid-trunk, crown entry
    ring_specs = [
        (-0.08, base_r * 1.38, 0.0, 0.0),
        (height * 0.44, (base_r + top_r) * 0.56, lean_x * 0.42, lean_y * 0.42),
        (height, top_r, lean_x, lean_y),
    ]
    rings = []
    for rz, rr, ox, oy in ring_specs:
        ring = []
        for i in range(sides):
            a = (i / sides) * math.tau
            flare = 1.0 + (0.14 * math.sin(a * 3.0) if rz < 0.0 else 0.0)
            v = bm.verts.new((ox + math.cos(a) * rr * flare, oy + math.sin(a) * rr * flare, rz))
            ring.append(v)
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        v0_uv = r_idx / (len(rings) - 1)
        v1_uv = (r_idx + 1) / (len(rings) - 1)
        for i in range(sides):
            ni = (i + 1) % sides
            face = bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
            face.smooth = True
            u0 = i / sides
            u1 = (i + 1) / sides
            uvs = [(u0, v0_uv), (u1, v0_uv), (u1, v1_uv), (u0, v1_uv)]
            for loop, uv in zip(face.loops, uvs):
                loop[uv_layer].uv = uv

    # Optional 2-3 short upper bough stubs (4-sided tapered prisms)
    if fork_specs:
        for z_start, az, tilt, blen in fork_specs:
            t_s = max(0.0, min(1.0, z_start / max(height, 0.1)))
            bx = lean_x * t_s
            by = lean_y * t_s
            br0 = top_r * 0.85
            br1 = top_r * 0.36
            bdir = Vector((math.cos(az) * math.sin(tilt), math.sin(az) * math.sin(tilt), math.cos(tilt))).normalized()
            up_ref = Vector((0.0, 0.0, 1.0)) if abs(bdir.z) < 0.92 else Vector((1.0, 0.0, 0.0))
            t1 = bdir.cross(up_ref).normalized()
            t2 = bdir.cross(t1).normalized()
            p0 = Vector((bx, by, z_start))
            p1 = p0 + bdir * blen
            b_r0 = []
            b_r1 = []
            for k in range(4):
                ka = (k / 4.0) * math.tau
                off = t1 * math.cos(ka) + t2 * math.sin(ka)
                b_r0.append(bm.verts.new(p0 + off * br0))
                b_r1.append(bm.verts.new(p1 + off * br1))
            for k in range(4):
                nk = (k + 1) % 4
                face = bm.faces.new((b_r0[k], b_r0[nk], b_r1[nk], b_r1[k]))
                face.smooth = True
                for loop, uv in zip(face.loops, [(0.0, 0.0), (0.5, 0.0), (0.5, 1.0), (0.0, 1.0)]):
                    loop[uv_layer].uv = uv

    bmesh.ops.triangulate(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if mat:
        mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def _add_cupped_leaf_card(
    bm: bmesh.types.BMesh,
    uv_layer: bmesh.types.BMLayerItem,
    center: Vector,
    normal_dir: Vector,
    card_size: float,
    roll_angle: float,
    cup_depth: float = 0.20,
    aspect: float = 1.0,
) -> None:
    """
    Add one gently cupped 5-vertex, 4-triangle botanical leaf-cluster card.
    - 4 corner vertices at UV (0,0), (1,0), (1,1), (0,1)
    - 1 raised center vertex at UV (0.5, 0.5) pushed outward along normal_dir
    Gives plush 3D volume from every angle with only 4 triangles per card!
    """
    n = normal_dir.normalized()
    up_ref = Vector((0.0, 0.0, 1.0)) if abs(n.z) < 0.92 else Vector((1.0, 0.0, 0.0))
    right = up_ref.cross(n).normalized()
    up = n.cross(right).normalized()

    cr = math.cos(roll_angle)
    sr = math.sin(roll_angle)
    u_axis = (right * cr + up * sr) * (card_size * 0.5)
    v_axis = (-right * sr + up * cr) * (card_size * 0.5 * aspect)

    # Pull corners slightly inward and push center outward for soft pillowed dome cupping
    back_off = -n * (card_size * cup_depth * 0.35)
    front_off = n * (card_size * cup_depth * 0.65)

    v0 = bm.verts.new(center - u_axis - v_axis + back_off)
    v1 = bm.verts.new(center + u_axis - v_axis + back_off)
    v2 = bm.verts.new(center + u_axis + v_axis + back_off)
    v3 = bm.verts.new(center - u_axis + v_axis + back_off)
    vc = bm.verts.new(center + front_off)

    tris = [
        ((v0, v1, vc), ((0.0, 0.0), (1.0, 0.0), (0.5, 0.5))),
        ((v1, v2, vc), ((1.0, 0.0), (1.0, 1.0), (0.5, 0.5))),
        ((v2, v3, vc), ((1.0, 1.0), (0.0, 1.0), (0.5, 0.5))),
        ((v3, v0, vc), ((0.0, 1.0), (0.0, 0.0), (0.5, 0.5))),
    ]
    for verts, uvs in tris:
        f = bm.faces.new(verts)
        f.smooth = True
        for loop, uv in zip(f.loops, uvs):
            loop[uv_layer].uv = uv


def finalize_canopy_object(
    name: str,
    bm: bmesh.types.BMesh,
    dome_center: Vector,
    mat: bpy.types.Material,
    zenith_bias: float = 0.24,
) -> bpy.types.Object:
    """
    Convert canopy BMesh to Object with:
      - Transferred smooth spherical dome normals (zero card-seam creases!)
      - Soft AO + height + wind vertex colors in `Col`
    """
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    verts = mesh.vertices
    min_z = min(v.co.z for v in verts)
    max_z = max(v.co.z for v in verts)
    span_z = max(max_z - min_z, 0.1)
    max_r = max((v.co - dome_center).length for v in verts)
    max_r = max(max_r, 0.1)

    # 1. Bake soft AO + height + sunlit + wind vertex colors into `Col`
    col_attr = mesh.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            v_co = verts[mesh.loops[loop_idx].vertex_index].co
            rel = v_co - dome_center
            dist = rel.length
            r_norm = min(1.0, dist / max_r)
            h_norm = max(0.0, min(1.0, (v_co.z - min_z) / span_z))
            dir_v = rel.normalized() if dist > 1e-4 else Vector((0.0, 0.0, 1.0))

            # R = vertical canopy gradient, G = sunlit upper-outer bias, B = wind weight, A = soft canopy AO
            r_ch = h_norm
            g_ch = max(0.0, min(1.0, (dir_v.z * 0.52 + 0.48) * (0.45 + 0.55 * r_norm)))
            b_ch = max(0.15, min(1.0, r_norm * (0.38 + 0.62 * h_norm)))
            a_ch = max(0.36, min(1.0, 0.40 + 0.60 * (r_norm ** 0.85) * (0.72 + 0.28 * h_norm)))
            col_attr.data[loop_idx].color = (r_ch, g_ch, b_ch, a_ch)

    # 2. Transfer smooth spherical dome-normals into custom split normals
    split_normals = []
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            v_co = verts[mesh.loops[loop_idx].vertex_index].co
            rel = v_co - dome_center
            if rel.length < 1e-4:
                n = Vector((0.0, 0.0, 1.0))
            else:
                n = (rel.normalized() + Vector((0.0, 0.0, zenith_bias))).normalized()
            split_normals.append(n)
    mesh.normals_split_custom_set(split_normals)

    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def _populate_dome_lobe(
    bm: bmesh.types.BMesh,
    uv_layer: bmesh.types.BMLayerItem,
    rng: random.Random,
    lobe_center: Vector,
    rx: float,
    ry: float,
    rz: float,
    card_count: int,
    card_size_range: tuple[float, float],
    cup_depth: float = 0.20,
) -> None:
    """Distribute cupped botanical leaf-cluster cards using a Fibonacci-like hemisphere/ellipsoid lattice."""
    golden_angle = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(card_count):
        # Bias slightly toward upper 82% of ellipsoid so undersides are soft & natural
        t = (i + 0.5) / card_count
        z_u = 1.0 - t * 1.58  # +1.0 down to -0.58
        z_u = max(-0.62, min(0.98, z_u))
        r_xy = math.sqrt(max(0.0, 1.0 - z_u * z_u))
        theta = i * golden_angle + rng.uniform(-0.28, 0.28)

        radial_jitter = rng.uniform(0.76, 1.06)
        local = Vector((
            math.cos(theta) * r_xy * rx * radial_jitter,
            math.sin(theta) * r_xy * ry * radial_jitter,
            z_u * rz * radial_jitter,
        ))
        pos = lobe_center + local
        out_dir = Vector((local.x / max(rx, 0.1), local.y / max(ry, 0.1), local.z / max(rz, 0.1) + 0.15)).normalized()
        c_size = rng.uniform(card_size_range[0], card_size_range[1])
        roll = rng.uniform(0.0, math.tau)
        _add_cupped_leaf_card(bm, uv_layer, pos, out_dir, c_size, roll, cup_depth=cup_depth, aspect=rng.uniform(0.90, 1.12))


def export_tree(filename: str) -> tuple[int, int]:
    out_path = OUT_DIR / filename
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    total_tris = sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type == "MESH")
    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        export_texcoords=True,
        export_normals=True,
        export_attributes=True,
        export_yup=True,
        export_apply=True,
    )
    return total_tris, out_path.stat().st_size


def build_oak_a() -> None:
    clear_scene()
    rng = random.Random(1001)
    bark_mat = make_material("BarkOak", (0.35, 0.24, 0.16, 1.0))
    leaf_mat = make_material("CanopyOak", (0.32, 0.48, 0.22, 1.0), double_sided=True, use_vcol=True)

    build_trunk_object(
        "Trunk",
        height=1.18,
        base_r=0.17,
        top_r=0.095,
        lean_x=0.04,
        lean_y=-0.03,
        sides=6,
        fork_specs=[(0.86, 0.4, 0.65, 0.36), (0.94, 2.5, 0.60, 0.34), (0.90, 4.6, 0.62, 0.32)],
        mat=bark_mat,
    )

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    # Lush broad asymmetrical oak crown: main dome + 2 organic side sub-lobes (24 cards = 96 tris)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.02, -0.02, 1.62)), 0.72, 0.68, 0.56, 14, (0.76, 1.02), cup_depth=0.22)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.36, 0.18, 1.44)), 0.42, 0.40, 0.34, 5, (0.64, 0.84), cup_depth=0.20)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((-0.34, -0.16, 1.48)), 0.44, 0.40, 0.35, 5, (0.64, 0.86), cup_depth=0.20)

    finalize_canopy_object("CanopyLeaf", bm, Vector((0.02, 0.0, 1.42)), leaf_mat, zenith_bias=0.24)
    tris, sz = export_tree("tree_stylized_oak_a.glb")
    print(f"Exported tree_stylized_oak_a.glb  | {tris:3d} tris | {sz:6d} bytes")


def build_oak_b() -> None:
    clear_scene()
    rng = random.Random(1002)
    bark_mat = make_material("BarkOakB", (0.34, 0.23, 0.15, 1.0))
    leaf_mat = make_material("CanopyOakB", (0.28, 0.44, 0.20, 1.0), double_sided=True, use_vcol=True)

    build_trunk_object(
        "Trunk",
        height=1.30,
        base_r=0.16,
        top_r=0.088,
        lean_x=-0.05,
        lean_y=0.04,
        sides=6,
        fork_specs=[(0.96, 1.1, 0.58, 0.36), (1.04, 3.8, 0.62, 0.35)],
        mat=bark_mat,
    )

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    # Taller stately twin-lobed woodland oak (24 cards = 96 tris)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((-0.08, 0.04, 1.84)), 0.64, 0.62, 0.58, 13, (0.72, 0.96), cup_depth=0.22)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.30, -0.18, 1.54)), 0.46, 0.44, 0.38, 6, (0.64, 0.86), cup_depth=0.20)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((-0.26, -0.22, 1.56)), 0.40, 0.38, 0.34, 5, (0.60, 0.80), cup_depth=0.20)

    finalize_canopy_object("CanopyLeaf", bm, Vector((0.0, -0.04, 1.58)), leaf_mat, zenith_bias=0.26)
    tris, sz = export_tree("tree_stylized_oak_b.glb")
    print(f"Exported tree_stylized_oak_b.glb  | {tris:3d} tris | {sz:6d} bytes")


def build_birch() -> None:
    clear_scene()
    rng = random.Random(1003)
    bark_mat = make_material("BarkBirch", (0.86, 0.83, 0.78, 1.0))
    leaf_mat = make_material("CanopyBirch", (0.52, 0.56, 0.24, 1.0), double_sided=True, use_vcol=True)

    build_trunk_object(
        "Trunk",
        height=1.42,
        base_r=0.115,
        top_r=0.055,
        lean_x=0.06,
        lean_y=0.03,
        sides=6,
        fork_specs=[(0.98, 0.8, 0.52, 0.32), (1.14, 3.6, 0.48, 0.30)],
        mat=bark_mat,
    )

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    # Airy, graceful oval birch crown (22 cards = 88 tris)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.06, 0.03, 1.88)), 0.54, 0.52, 0.66, 14, (0.66, 0.90), cup_depth=0.20)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((-0.18, -0.14, 1.52)), 0.38, 0.36, 0.36, 4, (0.58, 0.78), cup_depth=0.18)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.24, 0.16, 1.58)), 0.36, 0.34, 0.34, 4, (0.56, 0.76), cup_depth=0.18)

    finalize_canopy_object("CanopyLeaf", bm, Vector((0.05, 0.02, 1.66)), leaf_mat, zenith_bias=0.28)
    tris, sz = export_tree("tree_stylized_birch.glb")
    print(f"Exported tree_stylized_birch.glb  | {tris:3d} tris | {sz:6d} bytes")


def build_pine() -> None:
    clear_scene()
    rng = random.Random(1004)
    bark_mat = make_material("BarkPine", (0.28, 0.20, 0.14, 1.0))
    leaf_mat = make_material("CanopyPine", (0.16, 0.28, 0.20, 1.0), double_sided=True, use_vcol=True)

    build_trunk_object(
        "Trunk",
        height=1.75,
        base_r=0.13,
        top_r=0.04,
        lean_x=0.02,
        lean_y=-0.01,
        sides=6,
        fork_specs=None,
        mat=bark_mat,
    )

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    # Feathery tiered painterly spruce/pine boughs (23 cards = 92 tris) — soft layered clusters, ZERO hard cone!
    tiers = [
        # (z_center, ring_radius, count, card_size, droop_z)
        (0.76, 0.56, 7, (0.68, 0.84), -0.18),
        (1.18, 0.44, 6, (0.60, 0.76), -0.12),
        (1.56, 0.31, 5, (0.52, 0.66), -0.04),
        (1.88, 0.18, 3, (0.44, 0.54), 0.12),
    ]
    for t_idx, (tz, rad, cnt, sz_rng, droop) in enumerate(tiers):
        ang_off = t_idx * 0.52
        for k in range(cnt):
            ang = ang_off + (k / cnt) * math.tau + rng.uniform(-0.22, 0.22)
            r_now = rad * rng.uniform(0.86, 1.12)
            px = math.cos(ang) * r_now
            py = math.sin(ang) * r_now
            pz = tz + rng.uniform(-0.07, 0.08)
            out_dir = Vector((math.cos(ang), math.sin(ang), 0.42 + droop)).normalized()
            _add_cupped_leaf_card(
                bm, uv_layer, Vector((px, py, pz)), out_dir,
                rng.uniform(sz_rng[0], sz_rng[1]),
                rng.uniform(0.0, math.tau),
                cup_depth=0.22,
                aspect=rng.uniform(0.85, 1.08),
            )
    # Soft spire crown cap (2 crossed cards at top)
    for k in range(2):
        _add_cupped_leaf_card(
            bm, uv_layer, Vector((0.0, 0.0, 2.12)),
            Vector((math.cos(k * 1.57) * 0.25, math.sin(k * 1.57) * 0.25, 1.0)).normalized(),
            0.46, k * 1.57 + 0.3, cup_depth=0.20, aspect=1.05,
        )

    finalize_canopy_object("CanopyLeaf", bm, Vector((0.0, 0.0, 1.24)), leaf_mat, zenith_bias=0.30)
    tris, sz = export_tree("tree_stylized_pine.glb")
    print(f"Exported tree_stylized_pine.glb   | {tris:3d} tris | {sz:6d} bytes")


def build_jungle() -> None:
    clear_scene()
    rng = random.Random(1005)
    bark_mat = make_material("BarkJungle", (0.30, 0.24, 0.17, 1.0))
    leaf_mat = make_material("CanopyJungle", (0.20, 0.38, 0.18, 1.0), double_sided=True, use_vcol=True)

    build_trunk_object(
        "Trunk",
        height=1.52,
        base_r=0.20,
        top_r=0.10,
        lean_x=0.05,
        lean_y=-0.04,
        sides=6,
        fork_specs=[(1.12, 0.2, 0.78, 0.48), (1.18, 2.3, 0.76, 0.46), (1.14, 4.4, 0.80, 0.45)],
        mat=bark_mat,
    )

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    # Wide multi-layered rainforest umbrella crown (26 cards = 104 tris)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.04, -0.02, 1.92)), 0.94, 0.88, 0.44, 16, (0.80, 1.08), cup_depth=0.22)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((0.46, 0.26, 1.66)), 0.52, 0.48, 0.30, 5, (0.68, 0.90), cup_depth=0.20)
    _populate_dome_lobe(bm, uv_layer, rng, Vector((-0.44, -0.24, 1.68)), 0.52, 0.48, 0.30, 5, (0.68, 0.90), cup_depth=0.20)

    finalize_canopy_object("CanopyLeaf", bm, Vector((0.02, 0.0, 1.62)), leaf_mat, zenith_bias=0.26)
    tris, sz = export_tree("jungle_canopy_tree.glb")
    print(f"Exported jungle_canopy_tree.glb   | {tris:3d} tris | {sz:6d} bytes")


def main() -> None:
    build_oak_a()
    build_oak_b()
    build_birch()
    build_pine()
    build_jungle()


if __name__ == "__main__":
    main()
