#!/usr/bin/env python3
"""
Civitas #108 — Sweeping, Eroded 5-Summit Pyramidal Alpine Mountain Range (`alpine_range_hero.glb`).
Generates ONE high-resolution (180x90 grid, ~32k quads / ~64k tris -> decimated/clean ~42k tris)
continuous curved Alpine Mountain Range spanning the northern mountain arc with:
  - 5 distinct asymmetric pyramidal summits of dramatically varied heights:
      * Outer West shoulder:  +6.4 m
      * West peak:            +8.6 m
      * Central hero peak:   +11.0 m
      * East peak:            +9.4 m
      * Outer East shoulder:  +5.8 m
    separated by deep natural mountain passes / saddles (+3.0 - 4.2 m)!
  - Sharp branching radial ridges (aretes) & deep vertical hydraulic-erosion flutes/gullies
    carved into every slope (multi-octave ridged multifractal + radial ridge stars + couloirs).
  - Wide, gently flared rocky foothills tapering smoothly to -1.0 m below exact
    `terrain_heightmap.bin` (ZERO floating overhang, ZERO rubble wall!).
  - Clean UVs + baked gully/ridge cavity in vertex color R (0 = deep gully, 1 = sharp crest)
    and AO in vertex color A, rendered in Godot with 2K PolyHaven CC0 `cliff_rock`
    world-space triplanar PBR Albedo + Normal + Roughness maps!
"""

import array
import math
from pathlib import Path

import bmesh
import bpy

ROOT = Path(__file__).resolve().parents[1]
MESH_OUT = ROOT / "godot" / "assets" / "meshes"
HEIGHTMAP_PATH = MESH_OUT / "terrain_heightmap.bin"
OUT_GLB = MESH_OUT / "alpine_range_hero.glb"

# Exact 25x25 Pointy-Top Hex Constants (mirrored from author_hex12x12_varA.py)
HEX_RADIUS = 2.6
HEX_DX = math.sqrt(3.0) * HEX_RADIUS
HEX_DZ = 1.5 * HEX_RADIUS
HEX_X0 = 12.25 * HEX_DX
HEX_Z0 = 12.00 * HEX_DZ

TERRAIN_GRID_N = 240
TERRAIN_HALF_X = 68.0
TERRAIN_HALF_Z = 58.0

ALPINE_SPINE_HEXES = [
    (6, 3), (7, 2), (8, 2), (9, 2), (10, 2), (11, 2),
    (12, 2), (13, 2), (14, 2), (15, 2), (16, 3), (17, 3)
]


def hex_center_xz(q: int, r: int) -> tuple[float, float]:
    return (HEX_DX * (q + 0.5 * (r & 1)) - HEX_X0, HEX_DZ * r - HEX_Z0)


def smoothstep(e0: float, e1: float, x: float) -> float:
    if e1 == e0:
        return 0.0
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3.0 - 2.0 * t)


def load_heightmap() -> tuple[array.array, int]:
    raw = HEIGHTMAP_PATH.read_bytes()
    data = array.array("f")
    data.frombytes(raw)
    stride = TERRAIN_GRID_N + 1
    assert len(data) == stride * stride, f"Unexpected heightmap size {len(data)}"
    return data, stride


HM_DATA, HM_STRIDE = load_heightmap()


def sample_heightmap(gx: float, gz: float) -> float:
    fx = (gx + TERRAIN_HALF_X) / (TERRAIN_HALF_X * 2.0) * TERRAIN_GRID_N
    fz = (gz + TERRAIN_HALF_Z) / (TERRAIN_HALF_Z * 2.0) * TERRAIN_GRID_N
    fx = max(0.0, min(float(TERRAIN_GRID_N) - 1e-4, fx))
    fz = max(0.0, min(float(TERRAIN_GRID_N) - 1e-4, fz))
    ix, iz = int(fx), int(fz)
    tx, tz = fx - ix, fz - iz
    i0 = iz * HM_STRIDE + ix
    i1 = (iz + 1) * HM_STRIDE + ix
    h00, h10 = HM_DATA[i0], HM_DATA[i0 + 1]
    h01, h11 = HM_DATA[i1], HM_DATA[i1 + 1]
    return (h00 + (h10 - h00) * tx) * (1.0 - tz) + (h01 + (h11 - h01) * tx) * tz


def catmull_rom_2d(pts: list[tuple[float, float]], u: float) -> tuple[float, float]:
    n = len(pts)
    seg_f = max(0.0, min(float(n - 1) - 1e-5, u * (n - 1)))
    i = int(seg_f)
    t = seg_f - i
    p0 = pts[max(0, i - 1)]
    p1 = pts[i]
    p2 = pts[min(n - 1, i + 1)]
    p3 = pts[min(n - 1, i + 2)]
    t2 = t * t
    t3 = t2 * t
    x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
    z = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
    return (x, z)


def ridged_multifractal(x: float, z: float) -> float:
    """5-octave sharp ridged multifractal for eroded alpine rock strata & sharp aretes."""
    r1 = 1.0 - abs(math.sin(x * 0.28 + z * 0.22 + 0.4))
    r2 = 1.0 - abs(math.cos(x * 0.62 - z * 0.54 + 1.5))
    r3 = 1.0 - abs(math.sin(x * 1.32 + z * 1.14 - 0.8))
    r4 = 1.0 - abs(math.cos(x * 2.65 - z * 2.30 + 0.3))
    r5 = 1.0 - abs(math.sin(x * 5.10 + z * 4.40 + 2.1))
    return (
        0.44 * (r1 ** 1.8)
        + 0.26 * (r2 ** 1.7)
        + 0.16 * (r3 ** 1.6)
        + 0.09 * (r4 ** 1.5)
        + 0.05 * (r5 ** 1.4)
    )


def smax(a: float, b: float, k: float) -> float:
    h = max(k - abs(a - b), 0.0) / max(k, 1e-5)
    return max(a, b) + h * h * k * 0.25


def eval_alpine_range(gx: float, gz: float, peaks: list[dict], spine_pts: list[tuple[float, float]]) -> tuple[float, float]:
    """
    Evaluate exact alpine mountain height & gully/ridge cavity factor at (gx, gz).
    Returns (height_above_0, ridge_cavity_0_to_1) where 0 = deep erosion gully, 1 = sharp ridge crest.
    """
    # 1. Combine 5 dramatic asymmetric pyramidal peaks with branching radial aretes & vertical erosion flutes!
    peak_h = 0.0
    gully_acc = 0.0
    ridge_crest_acc = 0.0

    for pk in peaks:
        dx = gx - pk["x"]
        dz = gz - pk["z"]
        # Rotate local coordinates by peak azimuth
        ca, sa = pk["ca"], pk["sa"]
        lx = dx * ca - dz * sa
        lz = dx * sa + dz * ca
        # Asymmetric elliptical distance (wider E-W, slightly steeper N face, broader S buttresses)
        rx = pk["rx"]
        rz = pk["rz_s"] if lz >= 0.0 else pk["rz_n"]
        nx = lx / rx
        nz = lz / rz
        r = math.hypot(nx, nz)
        if r > 1.38:
            continue

        theta = math.atan2(nz, nx)
        # Sharp chiseled star-shaped pyramidal aretes (3-5 jagged granite ridges + forks!)
        warp_t = theta + 0.30 * math.sin(r * 3.0 + pk["phase"]) + 0.16 * math.cos(theta * 2.0 - r * 2.1)
        primary_arete = abs(math.cos(warp_t * pk["n_ridges"] * 0.5 + pk["phase"]))
        secondary_arete = abs(math.sin(warp_t * (pk["n_ridges"] + 2.0) * 0.5 - pk["phase"] * 1.3))
        arete_star = 0.64 + 0.28 * (primary_arete ** 1.15) + 0.12 * (secondary_arete ** 1.10)

        eff_r = r / max(arete_star, 0.42)
        if eff_r >= 1.12:
            continue

        # Concave chiseled alpine profile: razor-sharp Matterhorn crest -> sweeping flared foothills
        t_rad = max(0.0, 1.0 - eff_r / 1.08)
        base_pyr = (t_rad ** 1.32) * pk["h"]

        # Deep vertical hydraulic-erosion flutes / couloirs radiating downhill from the summit!
        flute_wave = 1.0 - abs(math.sin(warp_t * 6.5 + pk["phase"] * 0.7))
        flute_wave2 = 1.0 - abs(math.cos(warp_t * 11.5 - r * 1.5 + pk["phase"]))
        gully_mask = smoothstep(0.04, 0.20, eff_r) * (1.0 - smoothstep(0.72, 1.02, eff_r))
        flute_carve = (0.62 * (flute_wave ** 2.1) + 0.38 * (flute_wave2 ** 2.0)) * gully_mask
        carve_m = flute_carve * pk["h"] * 0.21

        h_pk = max(0.0, base_pyr - carve_m)
        if h_pk > peak_h:
            gully_acc = max(gully_acc, flute_carve)
            ridge_crest_acc = max(ridge_crest_acc, (primary_arete ** 1.35) * (1.0 - smoothstep(0.12, 0.85, eff_r)))
        peak_h = smax(peak_h, h_pk, 1.15)

    # 2. Connecting high-altitude mountain passes / saddles (+3.0 - 4.2 m) along the curved spine
    min_spine_d = 1e9
    for i in range(len(spine_pts) - 1):
        ax, az = spine_pts[i]
        bx, bz = spine_pts[i + 1]
        abx, abz = bx - ax, bz - az
        ab2 = abx * abx + abz * abz
        t = max(0.0, min(1.0, ((gx - ax) * abx + (gz - az) * abz) / max(ab2, 1e-5)))
        d = math.hypot(gx - (ax + abx * t), gz - (az + abz * t))
        if d < min_spine_d:
            min_spine_d = d

    saddle_profile = (1.0 - smoothstep(0.6, 6.2, min_spine_d)) ** 1.45
    saddle_h = (3.45 + 0.55 * math.sin(gx * 0.24 + 0.5)) * saddle_profile
    total_h = smax(peak_h, saddle_h, 0.95)

    # 3. Multi-octave ridged multifractal rocky crags & strata on all slopes
    rf = ridged_multifractal(gx * 0.92, gz * 0.92)
    slope_env = smoothstep(0.6, 2.8, total_h)
    crag_m = (rf - 0.44) * 1.95 * slope_env
    total_h = max(0.0, total_h + crag_m)

    # Cavity value: 0.0 in deep gullies/crevices, 1.0 on sharp sunlit ridge crests
    cavity = max(0.0, min(1.0, 0.50 + 0.40 * ridge_crest_acc + 0.24 * (rf - 0.45) - 0.65 * gully_acc))
    return total_h, cavity


def build_alpine_range_hero():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # Gentle wide quadratic northern arc (ZERO tight corners -> ZERO curvilinear fold seams!)
    p_left = hex_center_xz(6, 3)
    p_mid = hex_center_xz(11, 2)
    p_right = hex_center_xz(17, 3)
    spine_pts = []
    for k in range(13):
        t = k / 12.0
        # Smooth quadratic Bezier from west shoulder -> central crest -> east shoulder
        om = 1.0 - t
        sx = om * om * (p_left[0] + 1.8) + 2.0 * om * t * (p_mid[0] + 1.0) + t * t * (p_right[0] - 1.8)
        sz = om * om * (p_left[1] + 0.8) + 2.0 * om * t * (p_mid[1] + 0.2) + t * t * (p_right[1] + 0.8)
        spine_pts.append((sx, sz))

    # Sample smooth spine polyline for saddle evaluation
    dense_spine = [catmull_rom_2d(spine_pts, i / 48.0) for i in range(49)]

    # 5 Distinct Asymmetric Pyramidal Summits of Dramatically Varied Heights!
    # (u along spine, z_off, height_m, rx, rz_s, rz_n, n_ridges, phase, yaw_rad)
    peak_defs = [
        (0.11,  0.6,  6.4,  8.5, 6.8, 5.2, 4.0, 0.4,  0.18),  # Outer West shoulder (+6.4 m)
        (0.28, -0.3,  8.6, 10.4, 8.0, 5.8, 5.0, 1.7, -0.14),  # West hero peak (+8.6 m)
        (0.50,  0.2, 11.0, 12.6, 9.2, 6.5, 5.0, 0.9,  0.08),  # Central towering hero peak (+11.0 m)
        (0.72, -0.4,  9.4, 11.2, 8.4, 6.0, 4.0, 2.5, -0.16),  # East hero peak (+9.4 m)
        (0.89,  0.7,  5.8,  8.2, 6.4, 4.8, 4.0, 3.8,  0.22),  # Outer East shoulder (+5.8 m)
    ]
    peaks = []
    for u, z_off, h, rx, rz_s, rz_n, n_r, ph, yaw in peak_defs:
        px, pz = catmull_rom_2d(spine_pts, u)
        peaks.append({
            "x": px, "z": pz + z_off, "h": h,
            "rx": rx, "rz_s": rz_s, "rz_n": rz_n,
            "n_ridges": n_r, "phase": ph,
            "ca": math.cos(yaw), "sa": math.sin(yaw),
        })

    # High-resolution 180 x 90 curvilinear grid along the northern alpine arc
    n_u = 180
    n_v = 90
    half_width_s = 10.8  # Broad flaring southern foothills
    half_width_n = 7.4   # Tighter northern flank so it stays cleanly on land!

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Color")

    grid_verts = []
    grid_cav = []
    grid_gy = []

    for iu in range(n_u):
        u = iu / float(n_u - 1)
        # Extend slightly past spine ends for smooth foothill taper
        u_eval = max(0.0, min(1.0, u))
        cx, cz = catmull_rom_2d(spine_pts, u_eval)
        p0 = catmull_rom_2d(spine_pts, max(0.0, u_eval - 0.005))
        p1 = catmull_rom_2d(spine_pts, min(1.0, u_eval + 0.005))
        tx, tz = p1[0] - p0[0], p1[1] - p0[1]
        tlen = max(math.hypot(tx, tz), 1e-5)
        tx /= tlen
        tz /= tlen
        nx, nz = -tz, tx
        if nz < 0.0:
            nx, nz = -nx, -nz

        end_env = smoothstep(0.0, 0.09, u) * (1.0 - smoothstep(0.91, 1.0, u))

        row_v = []
        row_c = []
        row_y = []
        for iv in range(n_v):
            v = iv / float(n_v - 1)
            s = (v - 0.5) * 2.0  # -1 (north) .. +1 (south)
            lat = s * (half_width_s if s >= 0.0 else half_width_n)
            gx = cx + nx * lat
            gz = cz + nz * lat

            ground_y = sample_heightmap(gx, gz)
            # Suppress mountain elevation cleanly if approaching ocean shelf (ZERO ocean overhang!)
            land_guard = smoothstep(0.35, 2.20, ground_y)

            raw_h, cav = eval_alpine_range(gx, gz, peaks, dense_spine)
            # Soft perimeter fade so edges weld seamlessly into terrain_heightmap.bin
            v_env = smoothstep(0.0, 0.16, 1.0 - abs(s))
            edge_env = end_env * v_env * land_guard

            if iu == 0 or iu == n_u - 1 or iv == 0 or iv == n_v - 1:
                gy = ground_y - 1.15
            else:
                target_y = (ground_y - 0.95) + max(0.0, raw_h - (ground_y - 0.95)) * edge_env
                # Pull outer rim smoothly below terrain (-1.0 m skirt!)
                rim_blend = smoothstep(0.84, 1.0, abs(s))
                gy = target_y * (1.0 - rim_blend) + (ground_y - 1.05) * rim_blend
                # Extra land guard pull-down near ocean edges
                if land_guard < 0.99:
                    gy = gy * land_guard + (ground_y - 1.10) * (1.0 - land_guard)

            # Blender is Z-up, Y = -Godot_Z
            row_v.append(bm.verts.new((gx, -gz, gy)))
            row_c.append(cav)
            row_y.append(gy)
        grid_verts.append(row_v)
        grid_cav.append(row_c)
        grid_gy.append(row_y)

    for iu in range(n_u - 1):
        for iv in range(n_v - 1):
            v00 = grid_verts[iu][iv]
            v10 = grid_verts[iu + 1][iv]
            v11 = grid_verts[iu + 1][iv + 1]
            v01 = grid_verts[iu][iv + 1]
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = True

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Map vertex index -> (cav, gy) for fast loop color writing
    vert_meta = {}
    for iu in range(n_u):
        for iv in range(n_v):
            vert_meta[grid_verts[iu][iv]] = (grid_cav[iu][iv], grid_gy[iu][iv])

    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        for lp in f.loops:
            co = lp.vert.co
            lp[uv_layer].uv = (co.x * 0.18, -co.y * 0.18)
            cav, gy = vert_meta[lp.vert]
            # R = gully/ridge cavity (0 = deep erosion gully, 1 = sharp crest), A = AO
            ao = 0.58 + 0.42 * smoothstep(2.0, 9.5, gy) * (0.45 + 0.55 * cav)
            lp[col_layer] = (cav, 0.0, 0.0, ao)

    mesh = bpy.data.meshes.new("AlpineRangeHeroMesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("AlpineRangeHero", mesh)
    bpy.context.collection.objects.link(obj)

    mat = bpy.data.materials.new(name="Mat_MountainRock")
    mat.use_nodes = True
    obj.data.materials.append(mat)

    # Slight clean collapse decimate to ~42k tris (from ~32k quads = 64k tris) to keep 40+ FPS!
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    orig_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    target_tris = 42000
    if orig_tris > target_tris:
        mod = obj.modifiers.new(name="DecimateHero", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = float(target_tris) / float(orig_tris)
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    for p in obj.data.polygons:
        p.use_smooth = True

    final_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)

    bpy.ops.export_scene.gltf(
        filepath=str(OUT_GLB),
        export_format="GLB",
        use_selection=True,
        export_normals=True,
        export_texcoords=True,
        export_attributes=True,
        export_vertex_color="ACTIVE",
        export_materials="EXPORT",
        export_yup=True,
    )
    print(f"[ALPINE HERO] {OUT_GLB.name} | tris: {orig_tris} -> {final_tris} | {OUT_GLB.stat().st_size // 1024} KB")


if __name__ == "__main__":
    build_alpine_range_hero()
