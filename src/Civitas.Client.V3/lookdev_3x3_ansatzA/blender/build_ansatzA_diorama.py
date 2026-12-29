"""
Civitas 3 — Ansatz A: True 4K-Grade Photogrammetry AAA Close-Up Diorama (5x5 Hexes, 34x34m)
Blender 5.3.1 Headless Geometry Builder

Generates:
  1. terrain_5x5_ansatzA.glb    (34x34m, 260x260 grid = ~13cm vertex spacing + solid cliff skirt + splat VC)
  2. waterfall_cascade.glb      (Curved multi-ribbon waterfall cascade from upper brook lip to plunge pool)
  3. upper_brook_water.glb      (Upper highland stream water plane at y=+2.25)
  4. grass_tuft_3d.glb          (18-blade arched 3D meadow/woodland grass tuft for MultiMeshInstance3D)
  5. clover_tuft_3d.glb         (3D clover & forest herb tuft with tiny sunlit blossoms)
  6. river_pebble_cluster.glb   (3D smooth water-worn river cobble cluster for shoreline/shoal silhouettes)
  7. terrain_5x5_meta.json      (Exact parameters mirrored by AnsatzADiorama.gd)
"""

import bpy
import bmesh
import math
import json
import os
import random
from mathutils import Vector

OUT_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-civitas-3-12x12-slice\src\Civitas.Client.V3\lookdev_3x3_ansatzA\godot\assets\meshes"
os.makedirs(OUT_DIR, exist_ok=True)

HALF_SIZE = 17.0        # 34m x 34m (5x5 hexes)
GRID_N = 260            # 260x260 -> ~0.131m vertex spacing (~135k tris)
WATER_Y = -0.20         # Lower river water level (Godot Y)
UPPER_WATER_Y = 2.24    # Upper highland brook water level (Godot Y)


def smoothstep(e0: float, e1: float, x: float) -> float:
    if e1 == e0:
        return 0.0
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3.0 - 2.0 * t)


def fbm(x: float, z: float) -> float:
    v = 0.0
    v += 0.50 * math.sin(x * 0.28 + 0.7) * math.cos(z * 0.25 - 0.4)
    v += 0.27 * math.sin(x * 0.64 - z * 0.51 + 1.9)
    v += 0.14 * math.cos(x * 1.37 + z * 1.19 - 0.8)
    v += 0.06 * math.sin(x * 2.81 - z * 2.43 + 2.4)
    v += 0.03 * math.cos(x * 5.13 + z * 4.71 - 1.2)
    return v


def river_center_x(gz: float) -> float:
    """Lower river S-bend centerline X as a function of Godot Z (for gz >= -5.5)."""
    dz = gz + 3.0
    return 1.6 - 3.4 * math.sin(dz * 0.18) + 0.8 * (math.cos(dz * 0.36) - 1.0)


def upper_brook_x(gz: float) -> float:
    """Upper highland stream centerline X as a function of Godot Z (for gz <= -4.5)."""
    return 1.6 + (-5.2 - gz) * 0.48 + 0.65 * math.sin((gz + 5.2) * 0.34)


def river_half_width(gz: float) -> float:
    """Width of the lower river channel (widening at plunge pool and hero bend)."""
    base = 1.65 + 0.25 * math.sin(gz * 0.28)
    # Plunge pool widening around z = -2.4
    pool_w = 1.05 * math.exp(-((gz + 2.4) ** 2) / 3.8)
    # Hero pebble bend widening around z = +3.8
    bend_w = 0.55 * math.exp(-((gz - 3.8) ** 2) / 10.0)
    return base + pool_w + bend_w


def terrain_height_godot(gx: float, gz: float) -> float:
    """
    Exact terrain elevation in Godot Y-up coordinates (gx, gz in [-17, +17]).
    Mirrored verbatim in AnsatzADiorama.gd for millimeter-accurate grounding!
    """
    # 1. Gentle rolling valley base
    h = 0.46 + 0.28 * fbm(gx, gz)

    # 2. North & North-East Highland Cliff Plateau (behind z = -4.6)
    # Diagonal cliff escarpment running from NW (-14, -7) across waterfall (+1.6, -4.8) to East (+14, -1.5)
    escarp_z = -4.9 + 0.16 * (gx - 1.6) + 1.15 * math.sin(gx * 0.22 + 0.5)
    cliff_t = smoothstep(escarp_z + 2.8, escarp_z - 1.6, gz)
    # Extra elevation in the NE & NW alpine corners
    ne_boost = 1.65 * smoothstep(-2.0, 14.0, gx) * smoothstep(-1.0, -14.0, gz)
    nw_boost = 1.25 * smoothstep(2.0, -15.0, gx) * smoothstep(-3.0, -15.0, gz)
    strata = (0.14 * math.sin(gx * 0.9 + gz * 0.7) + 0.08 * math.cos(gx * 2.1 - gz * 1.8)) * cliff_t
    h += (2.35 + ne_boost + nw_boost) * cliff_t + strata

    # 3. Eastern wooded bluff overlooking the river bend (gx > 5.5, gz in [-2, +11])
    dx_e = (gx - 11.2) / 6.8
    dz_e = (gz - 3.2) / 8.5
    d_e = math.sqrt(dx_e * dx_e + dz_e * dz_e)
    if d_e < 1.35:
        h += 1.75 * (1.0 - smoothstep(0.0, 1.35, d_e)) ** 1.45

    # 4. Sunlit Western Meadow Rise (for Wild Grapevine & golden sunlight framing)
    dx_w = (gx + 10.2) / 7.2
    dz_w = (gz - 1.8) / 7.8
    d_w = math.sqrt(dx_w * dx_w + dz_w * dz_w)
    if d_w < 1.35:
        h += 1.15 * (1.0 - smoothstep(0.0, 1.35, d_w)) ** 1.5

    # 5. South-West foreground mossy knoll
    dx_sw = (gx + 11.5) / 6.0
    dz_sw = (gz - 12.2) / 5.5
    d_sw = math.sqrt(dx_sw * dx_sw + dz_sw * dz_sw)
    if d_sw < 1.3:
        h += 0.95 * (1.0 - smoothstep(0.0, 1.3, d_sw)) ** 1.4

    # 6. Gentle Hero Woodland & Pebble Bank on inside of bend (gx in [-1.5, +4.5], gz in [-0.5, +7.0])
    # Ensures an inviting low bank right next to the crystal-clear pebble shoal for 2m close-up!
    dx_b = (gx - 1.4) / 4.2
    dz_b = (gz - 3.2) / 4.8
    d_b = math.sqrt(dx_b * dx_b + dz_b * dz_b)
    bank_flat = 1.0 - smoothstep(0.35, 1.15, d_b)
    h = h * (1.0 - bank_flat * 0.55) + (0.34 + 0.08 * fbm(gx * 2.0, gz * 2.0)) * (bank_flat * 0.55)

    # 7. Carve Upper Highland Brook (gz < -4.6)
    if gz < -3.6:
        ux = upper_brook_x(gz)
        udist = abs(gx - ux)
        uw = 1.25 + 0.18 * math.sin(gz * 0.45)
        u_mask = smoothstep(-3.8, -5.4, gz)
        u_carve = (1.0 - smoothstep(uw * 0.35, uw * 1.65, udist)) * u_mask
        upper_bed = UPPER_WATER_Y - 0.36 + 0.05 * math.sin(gx * 2.2 + gz * 1.9)
        h = h * (1.0 - u_carve) + upper_bed * u_carve

    # 8. Carve Waterfall Gorge Lip & Plunge Pool (gz from -5.4 to -1.2)
    rx = river_center_x(max(gz, -4.5))
    rw = river_half_width(gz)
    rdist = abs(gx - rx)

    # Plunge pool & lower river channel (gz >= -4.2)
    lower_mask = smoothstep(-5.0, -2.9, gz)
    river_t = (1.0 - smoothstep(rw * 0.30, rw * 1.55, rdist)) * lower_mask

    # Riverbed depth: deeper in plunge pool (-1.05), crystal-clear shallow pebble shoal (-0.58 to -0.44) along bend!
    pool_deep = -0.52 * math.exp(-((gx - 1.6) ** 2 + (gz + 2.4) ** 2) / 4.2)
    # Shallow inner pebble bar on the east side of the hero bend (gx > rx)
    shoal_lift = 0.18 * smoothstep(-0.2, 1.4, gx - rx) * math.exp(-((gz - 3.6) ** 2) / 14.0)
    pebble_micro = 0.045 * math.sin(gx * 1.9 + gz * 2.3) + 0.025 * math.cos(gx * 3.7 - gz * 3.1)
    river_bed_y = -0.66 + pool_deep + shoal_lift + pebble_micro

    h = h * (1.0 - river_t) + river_bed_y * river_t

    # 9. Small notch right at the waterfall lip (gx ≈ 1.6, gz ≈ -5.0)
    wf_lip = math.exp(-((gx - 1.6) ** 2) / 1.45 - ((gz + 4.9) ** 2) / 0.85)
    h = h * (1.0 - wf_lip * 0.45) + 1.92 * (wf_lip * 0.45)

    return h


def terrain_splat_rgba(gx: float, gz: float, y: float, ny: float) -> tuple:
    """
    Vertex color splat weights:
      R = forest_ground_04 (leaf-litter, humus, moss, shaded woodland floor)
      G = cliff_rock       (steep rock faces, waterfall gorge, scree slopes)
      B = river_small_rocks (wet river pebble bed, shoreline gravel bar, upper brook bed)
      A = micro AO
    Remaining (1 - R - G - B) = meadow_grass (lush sunlit meadow)
    """
    slope = 1.0 - max(0.0, min(1.0, ny))

    # River & brook pebble bed (B)
    w_pebble = 0.0
    if gz >= -5.2:
        rx = river_center_x(max(gz, -4.5))
        rw = river_half_width(gz)
        rdist = abs(gx - rx)
        # Wide gravel/pebble bar extending slightly above water level
        w_pebble = max(w_pebble, 1.0 - smoothstep(rw * 0.65, rw * 1.48, rdist))
        # Extra pebble beach on the inner east bank at the hero bend (z in [0.5, 6.5])
        if gx > rx - 0.5 and 0.0 < gz < 7.0:
            bar_d = abs(gx - (rx + rw * 0.85))
            w_pebble = max(w_pebble, 0.92 * (1.0 - smoothstep(0.4, 2.2, bar_d)) * smoothstep(0.0, 1.5, gz) * smoothstep(7.2, 5.2, gz))
    if gz < -4.2:
        ux = upper_brook_x(gz)
        udist = abs(gx - ux)
        w_pebble = max(w_pebble, 0.92 * (1.0 - smoothstep(0.7, 1.9, udist)))

    # Height-based shoreline pebble boost
    if gz > -3.5:
        w_pebble = max(w_pebble, 1.0 - smoothstep(WATER_Y - 0.05, WATER_Y + 0.34, y))

    # Cliff rock (G)
    w_rock = smoothstep(0.14, 0.34, slope)
    # Waterfall gorge rock boost
    wf_d = math.sqrt((gx - 1.6) ** 2 + (gz + 4.3) ** 2)
    w_rock = max(w_rock, 0.95 * (1.0 - smoothstep(1.2, 3.2, wf_d)))
    # High cliff terrace rockiness
    if y > 3.2:
        w_rock = max(w_rock, smoothstep(3.1, 4.3, y) * 0.72)

    # Forest floor leaf-litter & dark humus (R)
    # Rich woodland carpet across eastern bank, northern woodland, and shaded riverbanks
    noise_f = 0.5 + 0.5 * fbm(gx * 0.55 + 3.1, gz * 0.55 - 1.7)
    east_wood = smoothstep(-0.5, 5.5, gx) * (1.0 - smoothstep(10.0, 16.0, gz))
    north_wood = smoothstep(-2.0, -8.5, gz)
    sw_wood = smoothstep(-4.0, -10.5, gx) * smoothstep(4.5, 11.5, gz)
    w_forest = max(east_wood * 0.88, max(north_wood * 0.75, sw_wood * 0.85))
    w_forest = min(1.0, max(0.0, w_forest * (0.68 + 0.42 * noise_f)))

    # Keep sunlit western meadow (for grapevine & grass) lush green
    dx_w = (gx + 8.5) / 5.8
    dz_w = (gz - 1.2) / 6.2
    meadow_zone = 1.0 - smoothstep(0.4, 1.15, math.sqrt(dx_w * dx_w + dz_w * dz_w))
    w_forest *= (1.0 - meadow_zone * 0.78)

    # Suppress forest floor underwater
    w_forest *= (1.0 - w_pebble * 0.85)
    w_forest *= (1.0 - w_rock * 0.75)

    # Normalize if sum > 1
    s = w_forest + w_rock + w_pebble
    if s > 1.0:
        w_forest /= s
        w_rock /= s
        w_pebble /= s

    # Micro AO: darker in deep river channel & steep crevices
    ao = 1.0
    if y < WATER_Y:
        ao = 0.72 + 0.28 * smoothstep(-1.1, WATER_Y, y)
    ao *= (1.0 - 0.22 * smoothstep(0.20, 0.55, slope))
    ao = max(0.55, min(1.0, ao))

    return (w_forest, w_rock, w_pebble, ao)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_glb(filepath: str):
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_normals=True,
        export_texcoords=True,
        export_attributes=True,
        export_materials='EXPORT',
    )


def build_terrain():
    print("[AnsatzA] Sculpting 5x5 high-density terrain (34x34m, 260x260 grid)...")
    clear_scene()

    mesh = bpy.data.meshes.new("Terrain5x5Mesh")
    obj = bpy.data.objects.new("Terrain5x5", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("Col")

    step = (HALF_SIZE * 2.0) / GRID_N
    verts = [[None] * (GRID_N + 1) for _ in range(GRID_N + 1)]

    # Blender Z-up -> glTF Y-up mapping:
    # Godot (gx, gy, gz) <-> Blender (bx = gx, by = -gz, bz = gy)
    for iz in range(GRID_N + 1):
        gz = -HALF_SIZE + iz * step
        for ix in range(GRID_N + 1):
            gx = -HALF_SIZE + ix * step
            gy = terrain_height_godot(gx, gz)
            v = bm.verts.new((gx, -gz, gy))
            verts[iz][ix] = v

    bm.verts.ensure_lookup_table()

    # Create top terrain quads (winding for upward +Z normal in Blender)
    for iz in range(GRID_N):
        for ix in range(GRID_N):
            v00 = verts[iz][ix]
            v10 = verts[iz][ix + 1]
            v11 = verts[iz + 1][ix + 1]
            v01 = verts[iz + 1][ix]
            # Note: since by = -gz, iz+1 has smaller by. So (v00, v01, v11, v10) faces +Z!
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True

    bm.normal_update()

    # Assign UVs (world-meter scaled) and vertex color splat weights
    for f in bm.faces:
        for loop in f.loops:
            v = loop.vert
            gx = v.co.x
            gz = -v.co.y
            gy = v.co.z
            ny = v.normal.z  # Blender +Z is Godot +Y
            # World-scale UVs: 1 UV unit = 1.0 meter
            loop[uv_layer].uv = (gx, gz)
            loop[col_layer] = terrain_splat_rgba(gx, gz, gy, ny)

    # Add solid rocky diorama pedestal skirt down to y = -2.4m around all 4 edges
    SKIRT_BOTTOM = -2.4
    skirt_edges = [
        # North edge (iz = 0, ix = 0..GRID_N)
        [(verts[0][ix], False) for ix in range(GRID_N + 1)],
        # South edge (iz = GRID_N, ix = GRID_N..0)
        [(verts[GRID_N][ix], False) for ix in range(GRID_N, -1, -1)],
        # West edge (ix = 0, iz = GRID_N..0)
        [(verts[iz][0], False) for iz in range(GRID_N, -1, -1)],
        # East edge (ix = GRID_N, iz = 0..GRID_N)
        [(verts[iz][GRID_N], False) for iz in range(GRID_N + 1)],
    ]

    for edge_list in skirt_edges:
        bottom_verts = []
        for top_v, _ in edge_list:
            bv = bm.verts.new((top_v.co.x, top_v.co.y, SKIRT_BOTTOM))
            bottom_verts.append(bv)
        for i in range(len(edge_list) - 1):
            t0 = edge_list[i][0]
            t1 = edge_list[i + 1][0]
            b0 = bottom_verts[i]
            b1 = bottom_verts[i + 1]
            f = bm.faces.new((t0, t1, b1, b0))
            f.smooth = False
            for loop in f.loops:
                v = loop.vert
                loop[uv_layer].uv = (v.co.x + v.co.y, v.co.z)
                loop[col_layer] = (0.0, 1.0, 0.0, 0.65)  # Pure rock skirt with dark AO

    bm.to_mesh(mesh)
    bm.free()

    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, "terrain_5x5_ansatzA.glb")
    export_glb(out_path)
    print(f"  -> Exported {out_path} ({len(mesh.polygons)} faces)")


def build_waterfall_cascade():
    print("[AnsatzA] Building curved waterfall cascade mesh...")
    clear_scene()
    mesh = bpy.data.meshes.new("WaterfallMesh")
    obj = bpy.data.objects.new("WaterfallCascade", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Flows from lip (gx=1.6, gz=-5.15, gy=2.24) down to plunge pool (gx=1.6, gz=-2.85, gy=-0.24)
    u_steps = 22
    v_steps = 28
    grid = []
    for iv in range(v_steps + 1):
        t = iv / v_steps  # 0 = top lip, 1 = bottom plunge
        gz = -5.18 + t * 2.38
        # Parabolic gravity arc
        gy = UPPER_WATER_Y - (UPPER_WATER_Y - (WATER_Y - 0.08)) * (t ** 1.78)
        # Slightly wider at bottom spray
        half_w = 1.05 + 0.38 * t
        row = []
        for iu in range(u_steps + 1):
            u = iu / u_steps  # 0..1 across width
            s = (u - 0.5) * 2.0  # -1..+1
            gx = 1.62 + s * half_w
            # Organic forward belly & ribbed stream curtains
            rib = 0.07 * math.sin(s * 7.5) * math.sin(t * math.pi)
            belly = 0.14 * (1.0 - s * s) * math.sin(t * math.pi)
            v = bm.verts.new((gx, -(gz + belly + rib), gy))
            row.append((v, u, t))
        grid.append(row)

    for iv in range(v_steps):
        for iu in range(u_steps):
            v00, u00, t00 = grid[iv][iu]
            v10, u10, t10 = grid[iv][iu + 1]
            v11, u11, t11 = grid[iv + 1][iu + 1]
            v01, u01, t01 = grid[iv + 1][iu]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True
            uvs = [(u00, t00), (u01, t01), (u11, t11), (u10, t10)]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_layer].uv = uv

    bm.to_mesh(mesh)
    bm.free()

    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, "waterfall_cascade.glb")
    export_glb(out_path)
    print(f"  -> Exported {out_path}")


def build_upper_brook_water():
    print("[AnsatzA] Building upper highland brook water mesh...")
    clear_scene()
    mesh = bpy.data.meshes.new("UpperBrookMesh")
    obj = bpy.data.objects.new("UpperBrookWater", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    v_steps = 40
    u_steps = 10
    grid = []
    for iv in range(v_steps + 1):
        t = iv / v_steps
        gz = -17.0 + t * (-5.12 - (-17.0))
        cx = upper_brook_x(gz)
        half_w = 1.45 + 0.15 * math.sin(gz * 0.45)
        row = []
        for iu in range(u_steps + 1):
            u = iu / u_steps
            gx = cx + (u - 0.5) * 2.0 * half_w
            v = bm.verts.new((gx, -gz, UPPER_WATER_Y))
            row.append((v, u, t * 6.0))
        grid.append(row)

    for iv in range(v_steps):
        for iu in range(u_steps):
            v00, u00, t00 = grid[iv][iu]
            v10, u10, t10 = grid[iv][iu + 1]
            v11, u11, t11 = grid[iv + 1][iu + 1]
            v01, u01, t01 = grid[iv + 1][iu]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True
            for loop, uv in zip(f.loops, [(u00, t00), (u01, t01), (u11, t11), (u10, t10)]):
                loop[uv_layer].uv = uv

    bm.to_mesh(mesh)
    bm.free()

    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, "upper_brook_water.glb")
    export_glb(out_path)
    print(f"  -> Exported {out_path}")


def build_grass_tuft_3d():
    """18-blade arched 3D grass tuft with natural droop, twist, and rich root-to-tip vertex colors."""
    print("[AnsatzA] Building 3D multi-blade grass tuft...")
    clear_scene()
    rng = random.Random(4201)

    mesh = bpy.data.meshes.new("GrassTuft3D")
    obj = bpy.data.objects.new("GrassTuft3D", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Col")

    num_blades = 18
    segs = 4
    for i in range(num_blades):
        angle = (i / num_blades) * math.tau + rng.uniform(-0.22, 0.22)
        dist = rng.uniform(0.01, 0.14)
        bx0 = math.cos(angle) * dist
        by0 = math.sin(angle) * dist
        height = rng.uniform(0.22, 0.44)
        base_w = rng.uniform(0.016, 0.026)
        lean = rng.uniform(0.08, 0.20)
        lean_ang = angle + rng.uniform(-0.45, 0.45)

        dx = math.cos(lean_ang)
        dy = math.sin(lean_ang)
        # Blade side vector perpendicular to lean
        px = -dy
        py = dx

        # Subtle blade color variation
        g_shift = rng.uniform(-0.06, 0.07)
        root_col = (0.14 + g_shift * 0.4, 0.26 + g_shift, 0.07, 1.0)
        tip_col = (0.38 + g_shift, 0.56 + g_shift, 0.16, 1.0)

        ring_verts = []
        for s in range(segs + 1):
            t = s / segs
            w = base_w * (1.0 - t ** 1.35)
            arch = lean * (t ** 1.85)
            z = height * (t - 0.12 * (t ** 3.0))
            cx = bx0 + dx * arch
            cy = by0 + dy * arch
            if s == segs:
                v_tip = bm.verts.new((cx, cy, z))
                ring_verts.append((v_tip,))
            else:
                vl = bm.verts.new((cx - px * w, cy - py * w, z))
                vr = bm.verts.new((cx + px * w, cy + py * w, z))
                ring_verts.append((vl, vr))

        for s in range(segs):
            t0 = s / segs
            t1 = (s + 1) / segs
            c0 = tuple(root_col[k] * (1.0 - t0) + tip_col[k] * t0 for k in range(4))
            c1 = tuple(root_col[k] * (1.0 - t1) + tip_col[k] * t1 for k in range(4))
            if s < segs - 1:
                vl0, vr0 = ring_verts[s]
                vl1, vr1 = ring_verts[s + 1]
                f = bm.faces.new((vl0, vr0, vr1, vl1))
                f.smooth = True
                for lp, c in zip(f.loops, [c0, c0, c1, c1]):
                    lp[col_layer] = c
            else:
                vl0, vr0 = ring_verts[s]
                (vt,) = ring_verts[s + 1]
                f = bm.faces.new((vl0, vr0, vt))
                f.smooth = True
                for lp, c in zip(f.loops, [c0, c0, c1]):
                    lp[col_layer] = c

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, "grass_tuft_3d.glb")
    export_glb(out_path)
    print(f"  -> Exported {out_path} ({len(mesh.polygons)} faces)")


def build_clover_tuft_3d():
    """3D meadow clover & woodland wild-herb tuft with trefoil leaves and subtle blossoms."""
    print("[AnsatzA] Building 3D clover & meadow herb tuft...")
    clear_scene()
    rng = random.Random(7331)

    mesh = bpy.data.meshes.new("CloverTuft3D")
    obj = bpy.data.objects.new("CloverTuft3D", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Col")

    # 10 low clover clusters (each with 3 rounded diamond leaflets)
    for i in range(10):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(0.02, 0.17)
        cx = math.cos(ang) * dist
        cy = math.sin(ang) * dist
        cz = rng.uniform(0.05, 0.14)
        base_yaw = rng.uniform(0, math.tau)

        for lf in range(3):
            la = base_yaw + lf * (math.tau / 3.0) + rng.uniform(-0.15, 0.15)
            lx = math.cos(la)
            ly = math.sin(la)
            px = -ly
            py = lx
            l_len = rng.uniform(0.055, 0.085)
            l_wid = l_len * 0.52
            tilt = rng.uniform(-0.015, 0.02)

            v0 = bm.verts.new((cx, cy, cz))
            v1 = bm.verts.new((cx + lx * l_len * 0.55 - px * l_wid, cy + ly * l_len * 0.55 - py * l_wid, cz + tilt))
            v2 = bm.verts.new((cx + lx * l_len, cy + ly * l_len, cz + tilt * 0.6))
            v3 = bm.verts.new((cx + lx * l_len * 0.55 + px * l_wid, cy + ly * l_len * 0.55 + py * l_wid, cz + tilt))
            f = bm.faces.new((v0, v1, v2, v3))
            f.smooth = True
            c_in = (0.14, 0.34, 0.09, 1.0)
            c_out = (0.24, 0.48, 0.13, 1.0)
            for lp, c in zip(f.loops, [c_in, c_out, c_out, c_out]):
                lp[col_layer] = c

    # 3 tiny warm-white / pale-yellow clover blossoms rising slightly above
    for b in range(3):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(0.03, 0.13)
        bx = math.cos(ang) * dist
        by = math.sin(ang) * dist
        bz = rng.uniform(0.16, 0.24)
        petal_col = (0.94, 0.90, 0.72, 1.0) if b < 2 else (0.95, 0.80, 0.35, 1.0)
        for p in range(4):
            pa = p * (math.tau / 4.0) + b * 0.5
            r = 0.024
            v0 = bm.verts.new((bx, by, bz - 0.008))
            v1 = bm.verts.new((bx + math.cos(pa - 0.45) * r, by + math.sin(pa - 0.45) * r, bz + 0.006))
            v2 = bm.verts.new((bx + math.cos(pa) * r * 1.35, by + math.sin(pa) * r * 1.35, bz + 0.002))
            v3 = bm.verts.new((bx + math.cos(pa + 0.45) * r, by + math.sin(pa + 0.45) * r, bz + 0.006))
            f = bm.faces.new((v0, v1, v2, v3))
            for lp in f.loops:
                lp[col_layer] = petal_col

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, "clover_tuft_3d.glb")
    export_glb(out_path)
    print(f"  -> Exported {out_path} ({len(mesh.polygons)} faces)")


def build_river_pebble_cluster():
    """3D cluster of smooth water-worn river cobbles for shoreline & shallow-water close-up relief."""
    print("[AnsatzA] Building 3D river pebble cluster...")
    clear_scene()
    rng = random.Random(9001)

    mesh = bpy.data.meshes.new("RiverPebbleCluster")
    obj = bpy.data.objects.new("RiverPebbleCluster", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    col_layer = bm.loops.layers.color.new("Col")

    # 9 varied smooth river cobbles in a natural cluster
    for i in range(9):
        ang = rng.uniform(0, math.tau)
        dist = 0.0 if i == 0 else rng.uniform(0.10, 0.34)
        cx = math.cos(ang) * dist
        cy = math.sin(ang) * dist
        rx = rng.uniform(0.065, 0.145)
        ry = rx * rng.uniform(0.65, 0.92)
        rz = rx * rng.uniform(0.38, 0.58)
        cz = rz * 0.35  # partially embedded
        yaw = rng.uniform(0, math.tau)
        cyaw, syaw = math.cos(yaw), math.sin(yaw)

        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
        p_verts = ret["verts"]
        # Natural wet river-stone tint variation (slate grey, warm ochre, mossy charcoal)
        palette = [
            (0.28, 0.27, 0.25, 1.0),
            (0.35, 0.32, 0.28, 1.0),
            (0.23, 0.25, 0.23, 1.0),
            (0.39, 0.35, 0.30, 1.0),
        ]
        pcol = palette[i % len(palette)]
        for v in p_verts:
            # Smooth water-worn deformation
            x0, y0, z0 = v.co.x, v.co.y, v.co.z
            n = 1.0 + 0.12 * math.sin(x0 * 3.1 + i) * math.cos(y0 * 2.7 - i)
            lx = x0 * rx * n
            ly = y0 * ry * n
            lz = z0 * rz * n
            v.co.x = cx + lx * cyaw - ly * syaw
            v.co.y = cy + lx * syaw + ly * cyaw
            v.co.z = cz + lz

        for f in bm.faces:
            if all(v in p_verts for v in f.verts):
                f.smooth = True
                for lp in f.loops:
                    lp[col_layer] = pcol

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    out_path = os.path.join(OUT_DIR, "river_pebble_cluster.glb")
    export_glb(out_path)
    print(f"  -> Exported {out_path} ({len(mesh.polygons)} faces)")


def write_meta():
    meta = {
        "footprint_m": [HALF_SIZE * 2.0, HALF_SIZE * 2.0],
        "hex_grid": "5x5",
        "grid_n": GRID_N,
        "water_y": WATER_Y,
        "upper_water_y": UPPER_WATER_Y,
    }
    meta_path = os.path.join(OUT_DIR, "terrain_5x5_meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2)
    print(f"  -> Wrote {meta_path}")


if __name__ == "__main__":
    build_terrain()
    build_waterfall_cascade()
    build_upper_brook_water()
    build_grass_tuft_3d()
    build_clover_tuft_3d()
    build_river_pebble_cluster()
    write_meta()
    print("[AnsatzA] Blender 5.3.1 asset build COMPLETE.")
