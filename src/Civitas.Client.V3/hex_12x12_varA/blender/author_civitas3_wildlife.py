#!/usr/bin/env python3
"""
Blender 5.3.1 Authoring Script — Civitas 3 Micro-Sprint #2 Stylized Wildlife Assets.

Authors 6 cute, charming, smooth-shaded stylized animal .glb models (matte tactile PBR,
metallic = 0.0, zero blocky primitives) into godot/assets/wildlife/*.glb:
  1. animal_bunny.glb      — Plump cream/cinnamon bunny, long tilted ears, dark eyes, pink nose, fluffy white tail
  2. animal_duck.glb       — Cute white/warm-cream duck, bright orange bill, smooth folded wings, tiny tail
  3. animal_sheep.glb      — Fluffy cream woolly sheep, warm dark face & ears, four little legs
  4. animal_butterfly.glb  — Charming 2-pair-wing stylized butterfly (neutral white wings for per-instance pastel tinting)
  5. animal_dragonfly.glb  — Slender turquoise/emerald dragonfly with twin translucent-looking wings
  6. animal_bird.glb       — Graceful stylized songbird/hawk silhouette with swept soaring wings

Coordinate convention:
  - Blender: +X right, -Y forward (becomes +Z forward in Godot glTF), +Z up (becomes +Y up in Godot glTF).
  - Grounded animals (bunny, sheep) rest cleanly at Z = 0.
  - Duck waterline sits at Z = 0 (lower belly slightly below Z = 0 so it sits naturally in water).
  - Flying animals (butterfly, dragonfly, bird) are centered at origin with wings extending along +/-X
    so vertex-shader wing flapping bends cleanly with abs(VERTEX.x).
"""

import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
WILDLIFE_OUT = ROOT / "godot" / "assets" / "wildlife"
WILDLIFE_OUT.mkdir(parents=True, exist_ok=True)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_matte_mat(name: str, rgba: tuple[float, float, float, float], roughness: float = 0.78) -> bpy.types.Material:
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = 0.0
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def add_ellipsoid(
    bm: bmesh.types.BMesh,
    center: tuple[float, float, float],
    radii: tuple[float, float, float],
    mat_idx: int,
    rot_deg: tuple[float, float, float] = (0.0, 0.0, 0.0),
    u_segs: int = 16,
    v_rings: int = 10,
) -> list[bmesh.types.BMFace]:
    ret = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_rings, radius=1.0)
    verts = ret["verts"]
    rot_m = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix().to_4x4()
    scale_m = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    trans_m = Matrix.Translation(Vector(center))
    xf = trans_m @ rot_m @ scale_m
    bmesh.ops.transform(bm, matrix=xf, verts=verts)
    faces = list({f for v in verts for f in v.link_faces})
    for f in faces:
        f.material_index = mat_idx
        f.smooth = True
    return faces


def add_tapered_limb(
    bm: bmesh.types.BMesh,
    p0: tuple[float, float, float],
    p1: tuple[float, float, float],
    r0: float,
    r1: float,
    mat_idx: int,
    segs: int = 12,
) -> None:
    v0 = Vector(p0)
    v1 = Vector(p1)
    axis = v1 - v0
    length = axis.length
    if length < 1e-5:
        return
    ret = bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=r0,
        radius2=r1,
        depth=length,
    )
    verts = ret["verts"]
    q = Vector((0.0, 0.0, 1.0)).rotation_difference(axis.normalized())
    mid = (v0 + v1) * 0.5
    xf = Matrix.Translation(mid) @ q.to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=xf, verts=verts)
    for f in {f for v in verts for f in v.link_faces}:
        f.material_index = mat_idx
        f.smooth = True


def add_wing_card_loft(
    bm: bmesh.types.BMesh,
    profile_pts: list[tuple[float, float, float]],
    thickness: float,
    mat_idx: int,
    mirror_x: bool = True,
) -> None:
    """Create a smooth thin beveled/pillow-shaped wing from an ordered 2D/3D closed loop."""
    sides = [1.0, -1.0] if mirror_x else [1.0]
    for sx in sides:
        n = len(profile_pts)
        cx = sum(p[0] for p in profile_pts) / n * sx
        cy = sum(p[1] for p in profile_pts) / n
        cz = sum(p[2] for p in profile_pts) / n

        top_center = bm.verts.new((cx, cy, cz + thickness * 0.65))
        bot_center = bm.verts.new((cx, cy, cz - thickness * 0.35))
        rim_verts = []
        for px, py, pz in profile_pts:
            rim_verts.append(bm.verts.new((px * sx, py, pz)))

        for i in range(n):
            a = rim_verts[i]
            b = rim_verts[(i + 1) % n]
            try:
                f_top = bm.faces.new((top_center, a, b) if sx > 0 else (top_center, b, a))
                f_top.material_index = mat_idx
                f_top.smooth = True
            except ValueError:
                pass
            try:
                f_bot = bm.faces.new((bot_center, b, a) if sx > 0 else (bot_center, a, b))
                f_bot.material_index = mat_idx
                f_bot.smooth = True
            except ValueError:
                pass


def finalize_and_export(name: str, bm: bmesh.types.BMesh, mats: list[bpy.types.Material], out_file: Path, subdiv: int = 0) -> None:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    for m in mats:
        mesh.materials.append(m)
    for p in mesh.polygons:
        p.use_smooth = True

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    if subdiv > 0:
        mod = obj.modifiers.new(name="Subsurf", type="SUBSURF")
        mod.levels = subdiv
        mod.render_levels = subdiv
        bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.ops.export_scene.gltf(
        filepath=str(out_file),
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_normals=True,
        export_materials="EXPORT",
    )
    print(f"[WILDLIFE] Exported {out_file.name} ({len(obj.data.polygons)} tris/polys)")


# ---------------------------------------------------------------------------
# 1. Cute Stylized Bunny (animal_bunny.glb)
# ---------------------------------------------------------------------------
def build_bunny() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_BunnyFur", (0.86, 0.72, 0.56, 1.0), 0.86),       # 0 warm cream-cinnamon
        make_matte_mat("Mat_BunnyBelly", (0.97, 0.94, 0.88, 1.0), 0.88),     # 1 fluffy white cotton
        make_matte_mat("Mat_BunnyPink", (0.95, 0.62, 0.66, 1.0), 0.74),      # 2 soft pink nose / inner ear
        make_matte_mat("Mat_BunnyEye", (0.08, 0.06, 0.06, 1.0), 0.22),       # 3 cute dark eye
    ]

    # Plump pear-shaped body & chest
    add_ellipsoid(bm, (0.0, 0.04, 0.145), (0.125, 0.165, 0.125), 0, rot_deg=(12.0, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, -0.06, 0.155), (0.102, 0.105, 0.098), 1)  # soft cream chest puff

    # Cute rounded head + cheeks
    add_ellipsoid(bm, (0.0, -0.145, 0.245), (0.098, 0.108, 0.095), 0, rot_deg=(-6.0, 0.0, 0.0))
    add_ellipsoid(bm, (-0.048, -0.195, 0.222), (0.052, 0.048, 0.044), 1)
    add_ellipsoid(bm, (0.048, -0.195, 0.222), (0.052, 0.048, 0.044), 1)

    # Little pink nose & dark glossy eyes
    add_ellipsoid(bm, (0.0, -0.252, 0.238), (0.022, 0.018, 0.016), 2, u_segs=10, v_rings=8)
    add_ellipsoid(bm, (-0.064, -0.218, 0.268), (0.017, 0.017, 0.019), 3, u_segs=10, v_rings=8)
    add_ellipsoid(bm, (0.064, -0.218, 0.268), (0.017, 0.017, 0.019), 3, u_segs=10, v_rings=8)

    # Long charming slightly tilted ears + pink inner ear
    add_ellipsoid(bm, (-0.056, -0.105, 0.395), (0.032, 0.026, 0.115), 0, rot_deg=(-18.0, -14.0, 8.0))
    add_ellipsoid(bm, (-0.056, -0.118, 0.392), (0.018, 0.012, 0.084), 2, rot_deg=(-18.0, -14.0, 8.0))
    add_ellipsoid(bm, (0.062, -0.100, 0.388), (0.032, 0.026, 0.115), 0, rot_deg=(-22.0, 20.0, -10.0))
    add_ellipsoid(bm, (0.062, -0.113, 0.385), (0.018, 0.012, 0.084), 2, rot_deg=(-22.0, 20.0, -10.0))

    # Rounded haunches + hind feet + tucked front paws (grounded at Z=0)
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.095, 0.105, 0.095), (0.068, 0.082, 0.072), 0)
        add_ellipsoid(bm, (sx * 0.088, 0.045, 0.032), (0.042, 0.078, 0.032), 1)
        add_ellipsoid(bm, (sx * 0.056, -0.118, 0.036), (0.034, 0.048, 0.036), 1)

    # Fluffy white cotton tail!
    add_ellipsoid(bm, (0.0, 0.215, 0.135), (0.066, 0.066, 0.066), 1, u_segs=14, v_rings=10)

    finalize_and_export("AnimalBunny", bm, mats, WILDLIFE_OUT / "animal_bunny.glb")


# ---------------------------------------------------------------------------
# 2. Cute Floating Duck (animal_duck.glb)
# ---------------------------------------------------------------------------
def build_duck() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_DuckBody", (0.98, 0.96, 0.90, 1.0), 0.72),       # 0 warm creamy white
        make_matte_mat("Mat_DuckWing", (0.90, 0.86, 0.78, 1.0), 0.76),       # 1 soft cream-taupe wing accent
        make_matte_mat("Mat_DuckBill", (0.96, 0.56, 0.12, 1.0), 0.45),       # 2 warm orange bill
        make_matte_mat("Mat_DuckEye", (0.07, 0.06, 0.06, 1.0), 0.18),        # 3 glossy dark eye
    ]

    # Rounded boat-like duck body (lower belly slightly below Z=0 for water immersion)
    add_ellipsoid(bm, (0.0, 0.02, 0.065), (0.145, 0.215, 0.105), 0, rot_deg=(4.0, 0.0, 0.0))
    # Upturned cute tail tuft
    add_ellipsoid(bm, (0.0, 0.235, 0.125), (0.062, 0.095, 0.044), 0, rot_deg=(-28.0, 0.0, 0.0))

    # Folded smooth wings hugging sides
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.128, 0.035, 0.092), (0.045, 0.148, 0.068), 1, rot_deg=(-8.0, sx * 12.0, sx * -6.0))

    # Graceful neck & rounded head
    add_tapered_limb(bm, (0.0, -0.125, 0.105), (0.0, -0.155, 0.235), 0.068, 0.056, 0, segs=14)
    add_ellipsoid(bm, (0.0, -0.165, 0.268), (0.082, 0.090, 0.078), 0)

    # Warm orange rounded duck bill
    add_ellipsoid(bm, (0.0, -0.265, 0.252), (0.048, 0.066, 0.024), 2, rot_deg=(6.0, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, -0.252, 0.262), (0.042, 0.048, 0.018), 2, rot_deg=(4.0, 0.0, 0.0))

    # Cute dark eyes
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.066, -0.212, 0.288), (0.015, 0.015, 0.015), 3, u_segs=10, v_rings=8)

    finalize_and_export("AnimalDuck", bm, mats, WILDLIFE_OUT / "animal_duck.glb")


# ---------------------------------------------------------------------------
# 3. Cute Fluffy Woolly Sheep (animal_sheep.glb)
# ---------------------------------------------------------------------------
def build_sheep() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_SheepWool", (0.97, 0.94, 0.86, 1.0), 0.92),      # 0 creamy fluffy wool
        make_matte_mat("Mat_SheepFace", (0.24, 0.20, 0.18, 1.0), 0.78),      # 1 warm dark charcoal-brown
        make_matte_mat("Mat_SheepEye", (0.05, 0.04, 0.04, 1.0), 0.18),       # 2 dark eye
    ]

    # Cloud-like woolly body composed of overlapping soft spheres
    add_ellipsoid(bm, (0.0, 0.02, 0.45), (0.26, 0.34, 0.24), 0)
    wool_puffs = [
        (0.0, -0.18, 0.48, 0.20, 0.18, 0.19),
        (0.0, 0.22, 0.47, 0.20, 0.18, 0.19),
        (-0.16, 0.0, 0.48, 0.17, 0.22, 0.18),
        (0.16, 0.0, 0.48, 0.17, 0.22, 0.18),
        (-0.13, -0.14, 0.52, 0.15, 0.15, 0.15),
        (0.13, -0.14, 0.52, 0.15, 0.15, 0.15),
        (-0.13, 0.16, 0.51, 0.15, 0.15, 0.15),
        (0.13, 0.16, 0.51, 0.15, 0.15, 0.15),
        (0.0, 0.03, 0.62, 0.20, 0.26, 0.13),
    ]
    for cx, cy, cz, rx, ry, rz in wool_puffs:
        add_ellipsoid(bm, (cx, cy, cz), (rx, ry, rz), 0, u_segs=14, v_rings=10)

    # Fluffy bob tail
    add_ellipsoid(bm, (0.0, 0.38, 0.43), (0.075, 0.085, 0.075), 0, u_segs=12, v_rings=8)

    # Warm dark face + fluffy forehead wool puff + drooping ears
    add_ellipsoid(bm, (0.0, -0.37, 0.53), (0.115, 0.145, 0.110), 1, rot_deg=(18.0, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, -0.32, 0.625), (0.105, 0.095, 0.072), 0)  # cute wool crown
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.135, -0.32, 0.555), (0.068, 0.034, 0.026), 1, rot_deg=(0.0, sx * -26.0, sx * -15.0))
        add_ellipsoid(bm, (sx * 0.082, -0.435, 0.565), (0.018, 0.018, 0.018), 2, u_segs=10, v_rings=8)

    # Four slender warm-dark legs grounded cleanly at Z=0
    for sx in (-0.13, 0.13):
        for sy in (-0.18, 0.18):
            add_tapered_limb(bm, (sx, sy, 0.0), (sx, sy, 0.30), 0.034, 0.046, 1, segs=10)

    finalize_and_export("AnimalSheep", bm, mats, WILDLIFE_OUT / "animal_sheep.glb")


# ---------------------------------------------------------------------------
# 4. Stylized Butterfly (animal_butterfly.glb)
# ---------------------------------------------------------------------------
def build_butterfly() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_ButterflyWing", (1.0, 1.0, 1.0, 1.0), 0.55),     # 0 neutral white (tinted per-instance!)
        make_matte_mat("Mat_ButterflyBody", (0.16, 0.12, 0.10, 1.0), 0.72),  # 1 dark body
    ]

    # Slender body & tiny head
    add_ellipsoid(bm, (0.0, 0.01, 0.0), (0.013, 0.068, 0.014), 1, u_segs=10, v_rings=8)
    add_ellipsoid(bm, (0.0, -0.065, 0.005), (0.016, 0.016, 0.016), 1, u_segs=10, v_rings=8)
    for sx in (-1.0, 1.0):
        add_tapered_limb(bm, (sx * 0.006, -0.075, 0.012), (sx * 0.028, -0.115, 0.034), 0.003, 0.002, 1, segs=6)

    # Charming forewings (surface 0, extends along +/-X for shader wing-flap)
    forewing_pts = [
        (0.012, -0.035, 0.004),
        (0.055, -0.095, 0.018),
        (0.125, -0.105, 0.028),
        (0.148, -0.048, 0.024),
        (0.118, 0.012, 0.014),
        (0.014, 0.018, 0.003),
    ]
    add_wing_card_loft(bm, forewing_pts, thickness=0.008, mat_idx=0, mirror_x=True)

    # Rounded hindwings
    hindwing_pts = [
        (0.012, 0.010, 0.002),
        (0.095, 0.014, 0.010),
        (0.105, 0.068, 0.008),
        (0.062, 0.098, 0.004),
        (0.016, 0.072, 0.001),
    ]
    add_wing_card_loft(bm, hindwing_pts, thickness=0.007, mat_idx=0, mirror_x=True)

    finalize_and_export("AnimalButterfly", bm, mats, WILDLIFE_OUT / "animal_butterfly.glb")


# ---------------------------------------------------------------------------
# 5. Slender Turquoise/Emerald Dragonfly (animal_dragonfly.glb)
# ---------------------------------------------------------------------------
def build_dragonfly() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_DragonflyWing", (0.76, 0.96, 0.98, 1.0), 0.32),   # 0 shimmering pale-aqua wings
        make_matte_mat("Mat_DragonflyBody", (0.10, 0.72, 0.68, 1.0), 0.42),   # 1 vibrant turquoise-emerald
        make_matte_mat("Mat_DragonflyEye", (0.06, 0.14, 0.16, 1.0), 0.22),    # 2 cute dark bulbous eyes
    ]

    # Thorax + slender tapered abdomen
    add_ellipsoid(bm, (0.0, -0.025, 0.0), (0.022, 0.038, 0.022), 1, u_segs=12, v_rings=8)
    add_tapered_limb(bm, (0.0, 0.005, 0.0), (0.0, 0.165, -0.006), 0.014, 0.006, 1, segs=10)
    add_ellipsoid(bm, (0.0, -0.072, 0.004), (0.022, 0.020, 0.020), 1, u_segs=10, v_rings=8)
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.016, -0.082, 0.008), (0.012, 0.012, 0.012), 2, u_segs=8, v_rings=6)

    # Twin pairs of slender dragonfly wings along +/-X
    front_wing = [
        (0.016, -0.042, 0.008),
        (0.085, -0.062, 0.014),
        (0.148, -0.056, 0.016),
        (0.142, -0.028, 0.014),
        (0.075, -0.022, 0.010),
    ]
    back_wing = [
        (0.016, -0.012, 0.006),
        (0.078, -0.010, 0.010),
        (0.132, 0.008, 0.012),
        (0.122, 0.034, 0.010),
        (0.065, 0.024, 0.008),
    ]
    add_wing_card_loft(bm, front_wing, thickness=0.004, mat_idx=0, mirror_x=True)
    add_wing_card_loft(bm, back_wing, thickness=0.004, mat_idx=0, mirror_x=True)

    finalize_and_export("AnimalDragonfly", bm, mats, WILDLIFE_OUT / "animal_dragonfly.glb")


# ---------------------------------------------------------------------------
# 6. Graceful Soaring Bird (animal_bird.glb)
# ---------------------------------------------------------------------------
def build_bird() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_BirdWing", (0.48, 0.34, 0.22, 1.0), 0.78),       # 0 warm chestnut-brown plumage
        make_matte_mat("Mat_BirdBelly", (0.94, 0.88, 0.74, 1.0), 0.80),      # 1 warm cream breast
        make_matte_mat("Mat_BirdBeak", (0.94, 0.70, 0.18, 1.0), 0.50),       # 2 golden beak
    ]

    # Streamlined bird body & cream breast
    add_ellipsoid(bm, (0.0, 0.0, 0.0), (0.075, 0.215, 0.068), 0)
    add_ellipsoid(bm, (0.0, -0.04, -0.028), (0.062, 0.155, 0.048), 1)
    # Head + golden beak
    add_ellipsoid(bm, (0.0, -0.225, 0.024), (0.056, 0.068, 0.054), 0)
    add_tapered_limb(bm, (0.0, -0.285, 0.020), (0.0, -0.355, 0.012), 0.022, 0.004, 2, segs=8)

    # Fan tail
    tail_pts = [
        (-0.045, 0.185, 0.005),
        (0.045, 0.185, 0.005),
        (0.115, 0.355, 0.012),
        (0.0, 0.385, 0.014),
        (-0.115, 0.355, 0.012),
    ]
    add_wing_card_loft(bm, tail_pts, thickness=0.014, mat_idx=0, mirror_x=False)

    # Graceful swept soaring wings along +/-X
    wing_pts = [
        (0.055, -0.105, 0.018),
        (0.225, -0.125, 0.036),
        (0.425, -0.065, 0.046),
        (0.465, 0.018, 0.038),
        (0.325, 0.078, 0.026),
        (0.165, 0.095, 0.016),
        (0.055, 0.072, 0.010),
    ]
    add_wing_card_loft(bm, wing_pts, thickness=0.022, mat_idx=0, mirror_x=True)

    finalize_and_export("AnimalBird", bm, mats, WILDLIFE_OUT / "animal_bird.glb")


# ---------------------------------------------------------------------------
# 7. Graceful Stylized Deer / Stag (animal_deer.glb)
# ---------------------------------------------------------------------------
def build_deer() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_DeerCoat", (0.62, 0.38, 0.20, 1.0), 0.84),       # 0 warm chestnut coat
        make_matte_mat("Mat_DeerBelly", (0.94, 0.89, 0.78, 1.0), 0.86),      # 1 soft cream belly/tail
        make_matte_mat("Mat_DeerAntler", (0.86, 0.78, 0.62, 1.0), 0.68),     # 2 pale ivory-bone antlers
        make_matte_mat("Mat_DeerDark", (0.14, 0.11, 0.09, 1.0), 0.35),       # 3 dark hooves, nose & eyes
    ]

    # Slender torso & cream underbelly
    add_ellipsoid(bm, (0.0, 0.02, 0.56), (0.17, 0.34, 0.16), 0)
    add_ellipsoid(bm, (0.0, 0.02, 0.48), (0.13, 0.25, 0.09), 1)
    # Cute white rump & upturned tail
    add_ellipsoid(bm, (0.0, 0.35, 0.58), (0.065, 0.075, 0.09), 1, rot_deg=(-22.0, 0.0, 0.0))

    # Graceful arched neck & alert deer head
    add_tapered_limb(bm, (0.0, -0.24, 0.60), (0.0, -0.34, 0.90), 0.095, 0.062, 0, segs=12)
    add_ellipsoid(bm, (0.0, -0.38, 0.94), (0.082, 0.125, 0.078), 0, rot_deg=(12.0, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, -0.49, 0.91), (0.048, 0.065, 0.044), 1, rot_deg=(8.0, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, -0.55, 0.92), (0.022, 0.018, 0.018), 3, u_segs=8, v_rings=6)

    # Alert ears, dark eyes & branching stag antlers
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.095, -0.32, 1.01), (0.028, 0.022, 0.072), 0, rot_deg=(-18.0, sx * 36.0, 0.0))
        add_ellipsoid(bm, (sx * 0.064, -0.43, 0.96), (0.016, 0.016, 0.016), 3, u_segs=8, v_rings=6)
        # Main antler beam + two crown tines
        p_base = (sx * 0.045, -0.35, 1.01)
        p_mid = (sx * 0.135, -0.33, 1.15)
        p_top = (sx * 0.215, -0.30, 1.29)
        add_tapered_limb(bm, p_base, p_mid, 0.016, 0.012, 2, segs=7)
        add_tapered_limb(bm, p_mid, p_top, 0.012, 0.006, 2, segs=7)
        add_tapered_limb(bm, p_mid, (sx * 0.145, -0.43, 1.25), 0.010, 0.005, 2, segs=6)
        add_tapered_limb(bm, (sx * 0.18, -0.31, 1.22), (sx * 0.12, -0.25, 1.32), 0.009, 0.004, 2, segs=6)

    # Four slender legs grounded cleanly at Z=0 with dark hooves
    for sx in (-0.105, 0.105):
        for sy in (-0.21, 0.23):
            add_tapered_limb(bm, (sx, sy, 0.05), (sx, sy, 0.48), 0.028, 0.044, 0, segs=10)
            add_tapered_limb(bm, (sx, sy, 0.0), (sx, sy, 0.06), 0.030, 0.026, 3, segs=8)

    finalize_and_export("AnimalDeer", bm, mats, WILDLIFE_OUT / "animal_deer.glb")


# ---------------------------------------------------------------------------
# 8. Charming Red Fox (animal_fox.glb)
# ---------------------------------------------------------------------------
def build_fox() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_FoxFur", (0.86, 0.36, 0.12, 1.0), 0.84),         # 0 vivid burnt-orange fox coat
        make_matte_mat("Mat_FoxWhite", (0.97, 0.95, 0.90, 1.0), 0.86),       # 1 snowy white chest, cheeks & tail tip
        make_matte_mat("Mat_FoxDark", (0.14, 0.11, 0.10, 1.0), 0.55),        # 2 dark paws, ear tips & nose
    ]

    # Sleek agile body & white chest
    add_ellipsoid(bm, (0.0, 0.02, 0.24), (0.115, 0.225, 0.105), 0)
    add_ellipsoid(bm, (0.0, -0.14, 0.24), (0.092, 0.095, 0.090), 1)

    # Pointed fox head + white cheeks + dark nose
    add_ellipsoid(bm, (0.0, -0.24, 0.34), (0.088, 0.102, 0.080), 0)
    add_ellipsoid(bm, (0.0, -0.34, 0.31), (0.044, 0.068, 0.038), 1)
    add_ellipsoid(bm, (0.0, -0.405, 0.315), (0.018, 0.016, 0.015), 2, u_segs=8, v_rings=6)

    # Pointed triangular fox ears & eyes
    for sx in (-1.0, 1.0):
        add_tapered_limb(bm, (sx * 0.056, -0.21, 0.40), (sx * 0.082, -0.22, 0.50), 0.034, 0.008, 0, segs=8)
        add_tapered_limb(bm, (sx * 0.072, -0.215, 0.46), (sx * 0.084, -0.22, 0.51), 0.016, 0.005, 2, segs=6)
        add_ellipsoid(bm, (sx * 0.056, -0.31, 0.355), (0.014, 0.014, 0.014), 2, u_segs=8, v_rings=6)

    # Fluffy sweeping tail with crisp white tip!
    add_ellipsoid(bm, (0.0, 0.33, 0.24), (0.072, 0.165, 0.072), 0, rot_deg=(-12.0, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, 0.47, 0.26), (0.052, 0.082, 0.052), 1, rot_deg=(-12.0, 0.0, 0.0))

    # Four slender legs with dark socks grounded at Z=0
    for sx in (-0.075, 0.075):
        for sy in (-0.13, 0.15):
            add_tapered_limb(bm, (sx, sy, 0.08), (sx, sy, 0.20), 0.024, 0.032, 0, segs=8)
            add_tapered_limb(bm, (sx, sy, 0.0), (sx, sy, 0.09), 0.024, 0.022, 2, segs=8)

    finalize_and_export("AnimalFox", bm, mats, WILDLIFE_OUT / "animal_fox.glb")


# ---------------------------------------------------------------------------
# 9. Iridescent Swimming Fish (animal_fish.glb)
# ---------------------------------------------------------------------------
def build_fish() -> None:
    clear_scene()
    bm = bmesh.new()
    mats = [
        make_matte_mat("Mat_FishBody", (0.28, 0.78, 0.90, 1.0), 0.26),       # 0 shimmering silvery-teal body
        make_matte_mat("Mat_FishFin", (0.96, 0.62, 0.26, 1.0), 0.38),        # 1 warm coral-gold fins
        make_matte_mat("Mat_FishEye", (0.06, 0.06, 0.08, 1.0), 0.16),        # 2 dark eye
    ]

    # Streamlined fish body
    add_ellipsoid(bm, (0.0, 0.0, 0.0), (0.055, 0.195, 0.085), 0)
    # Eyes
    for sx in (-1.0, 1.0):
        add_ellipsoid(bm, (sx * 0.044, -0.115, 0.022), (0.014, 0.014, 0.014), 2, u_segs=8, v_rings=6)

    # Forked tail fin (extends toward +Y)
    tail_pts = [
        (0.0, 0.165, 0.015),
        (0.0, 0.295, 0.095),
        (0.0, 0.245, 0.0),
        (0.0, 0.295, -0.095),
        (0.0, 0.165, -0.015),
    ]
    # Build thin vertical tail & dorsal fins
    for fin_pts in (
        tail_pts,
        [(0.0, -0.06, 0.075), (0.0, 0.03, 0.145), (0.0, 0.11, 0.065)],
    ):
        n = len(fin_pts)
        cy = sum(p[1] for p in fin_pts) / n
        cz = sum(p[2] for p in fin_pts) / n
        v_r = bm.verts.new((0.012, cy, cz))
        v_l = bm.verts.new((-0.012, cy, cz))
        rim = [bm.verts.new(p) for p in fin_pts]
        for i in range(n):
            a = rim[i]
            b = rim[(i + 1) % n]
            f1 = bm.faces.new((v_r, a, b))
            f2 = bm.faces.new((v_l, b, a))
            f1.material_index = 1
            f2.material_index = 1
            f1.smooth = True
            f2.smooth = True

    # Pectoral side fins
    pec_pts = [(0.045, -0.04, -0.01), (0.125, 0.02, -0.03), (0.095, 0.06, -0.04), (0.045, 0.02, -0.02)]
    add_wing_card_loft(bm, pec_pts, thickness=0.008, mat_idx=1, mirror_x=True)

    finalize_and_export("AnimalFish", bm, mats, WILDLIFE_OUT / "animal_fish.glb")


if __name__ == "__main__":
    build_bunny()
    build_duck()
    build_sheep()
    build_butterfly()
    build_dragonfly()
    build_bird()
    build_deer()
    build_fox()
    build_fish()
    print("[WILDLIFE] All 9 stylized animal GLBs authored successfully!")
