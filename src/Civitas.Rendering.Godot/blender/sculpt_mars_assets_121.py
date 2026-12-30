# Civitas #121 — Blender 5.3.1 Sculpted Martian Hero Geology Assets (Authored Original, Zero Placeholders)
# Generates 4 dedicated Martian hero geology GLB meshes:
#   1. assets/glb/mars_olympus_volcano.glb  (Broad terraced shield volcano summit with caldera rim)
#   2. assets/glb/mars_crater_rim.glb       (Organic weathered impact crater ring with ejecta boulders)
#   3. assets/glb/mars_canyon_butte.glb     (Layered stratified terracotta mesa/butte for Valles Marineris)
#   4. assets/glb/mars_ice_spire.glb        (Sculpted polar CO2 dry-ice & frost ridge formation)
#
# Run headless via Blender 5.3.1:
#   blender --background --python src/Civitas.Rendering.Godot/blender/sculpt_mars_assets_121.py

import bpy
import bmesh
import math
import os

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
GLB_DIR = os.path.join(PROJECT_DIR, "assets", "glb")
os.makedirs(GLB_DIR, exist_ok=True)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_vcol_material(name: str, roughness: float = 0.86, metallic: float = 0.0):
    mat = bpy.data.materials.new(name=name)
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
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def export_glb(filename: str):
    out_path = os.path.join(GLB_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_vertex_color="ACTIVE",
    )
    print(f"[Mars121] Exported -> {out_path}")


def noise2(x, y, seed=0.0):
    return (
        0.52 * math.sin(x * 1.7 + seed) * math.cos(y * 1.5 - seed * 0.7)
        + 0.30 * math.sin(x * 3.6 - y * 2.9 + seed * 1.3)
        + 0.18 * math.cos(x * 7.1 + y * 6.4 - seed * 2.1)
    )


def build_mars_olympus_volcano():
    """Broad, jagged, craggy volcanic shield massif (Olympus Mons) with radial basalt ridges & stepped caldera rim."""
    clear_scene()
    mesh = bpy.data.meshes.new("MarsOlympusVolcanoMesh")
    obj = bpy.data.objects.new("MarsOlympusVolcano", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    rings = 38
    segs = 68
    max_r = 3.65

    def ridged2(x, y, seed=0.0):
        n1 = 1.0 - abs(math.sin(x * 1.45 + y * 0.85 + seed))
        n2 = 1.0 - abs(math.cos(x * 2.85 - y * 2.25 - seed * 1.3))
        n3 = 1.0 - abs(math.sin(x * 5.20 + y * 4.65 + seed * 0.7))
        return n1 * 0.52 + n2 * 0.32 + n3 * 0.16

    ring_verts = []
    # Jagged sunken caldera floor center
    center_v = bm.verts.new((0.0, 0.0, 1.42))

    # 7 asymmetric major radial basalt ridge directions
    ridge_angles = [0.22, 1.18, 2.05, 2.94, 3.88, 4.72, 5.58]

    for ri in range(1, rings + 1):
        t = ri / float(rings)  # 0 at center -> 1 at outer skirt
        row = []
        for si in range(segs):
            ang = (si / float(segs)) * math.tau
            # Irregular, craggy volcanic massif footprint (NOT a circular cake-tin!)
            wobble = (
                1.0
                + 0.16 * math.sin(ang * 3.0 + 0.5)
                + 0.11 * math.cos(ang * 5.0 - 1.3)
                + 0.06 * math.sin(ang * 7.0 + 2.1)
            )
            r = t * max_r * wobble
            x = math.cos(ang) * r
            y = math.sin(ang) * r

            # Sharp radial basalt buttresses & eroded lava gullies
            buttress = 0.0
            for ra in ridge_angles:
                da = abs(math.atan2(math.sin(ang - ra), math.cos(ang - ra)))
                buttress = max(buttress, math.exp(-(da * da) / 0.085))
            gully = 1.0 - buttress

            crag = ridged2(x * 0.92, y * 0.92, 1.4)
            fine_crag = ridged2(x * 2.1, y * 2.1, 3.7)

            if t < 0.25:
                # Stepped nested collapse caldera floor & jagged inner caldera wall
                u = t / 0.25
                bench = 0.34 * smoothstep(0.32, 0.52, u) + 0.72 * smoothstep(0.68, 0.96, u)
                rim_jag = 0.18 * (crag - 0.45) * smoothstep(0.55, 1.0, u)
                z = 1.42 + bench + rim_jag
            else:
                u = (t - 0.25) / 0.75
                # Broad rugged shield profile with stepped basalt scarps & sharp radiating ridges
                base_h = 2.46 * math.pow(1.0 - u, 0.92)
                # 3 distinct geological lava-flow cliff terraces
                step1 = 0.20 * (1.0 - smoothstep(0.24, 0.34, u))
                step2 = 0.16 * (1.0 - smoothstep(0.54, 0.65, u))
                scarp = -0.26 * smoothstep(0.76, 0.92, u)
                ridge_boost = (buttress * 0.52 - gully * 0.18) * smoothstep(0.02, 0.28, u) * (1.0 - smoothstep(0.78, 1.0, u))
                crag_disp = (crag * 0.32 + fine_crag * 0.14 - 0.20) * (1.0 - smoothstep(0.84, 1.0, u))
                z = base_h + step1 + step2 + scarp + ridge_boost + crag_disp

            if ri == rings:
                z = -0.38  # Deep grounding skirt into NW Tharsis highland
            row.append(bm.verts.new((x, y, z)))
        ring_verts.append(row)

    bm.verts.ensure_lookup_table()
    # Center fan
    for si in range(segs):
        sn = (si + 1) % segs
        bm.faces.new((center_v, ring_verts[0][si], ring_verts[0][sn]))
    # Concentric quads
    for ri in range(rings - 1):
        for si in range(segs):
            sn = (si + 1) % segs
            bm.faces.new((ring_verts[ri][si], ring_verts[ri + 1][si], ring_verts[ri + 1][sn], ring_verts[ri][sn]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    col_layer = bm.loops.layers.color.new("Color")
    for face in bm.faces:
        # Flat-faceted craggy rock look on steep basalt cliffs, smooth on gentle aprons
        face.smooth = (face.normal.z > 0.72)
        for loop in face.loops:
            v = loop.vert
            r_norm = clamp(math.hypot(v.co.x, v.co.y) / max_r, 0.0, 1.0)
            h_norm = clamp((v.co.z + 0.1) / 2.8, 0.0, 1.0)
            is_caldera = 1.0 - smoothstep(0.18, 0.30, r_norm)
            n_val = ridged2(v.co.x * 1.3, v.co.y * 1.3, 2.1)
            # Encode geological channels expected by wegC_geology.gdshader:
            # R = ridge highlight, G = snow/ledge, B = AO, A = facet contrast
            r_ch = clamp(h_norm * 0.65 + n_val * 0.35, 0.0, 1.0)
            g_ch = clamp(0.12 * (1.0 - is_caldera), 0.0, 1.0)
            b_ch = clamp(0.42 + 0.56 * (1.0 - is_caldera * 0.55) * (0.55 + 0.45 * h_norm), 0.30, 1.0)
            a_ch = clamp(n_val, 0.0, 1.0)
            loop[col_layer] = (r_ch, g_ch, b_ch, a_ch)

    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(make_vcol_material("MarsOlympusVolcanoMat", roughness=0.90))
    export_glb("mars_olympus_volcano.glb")


def build_mars_crater_rim():
    """Organic weathered impact crater ring with raised terraced rim, central peak & ejecta boulders."""
    clear_scene()
    mesh = bpy.data.meshes.new("MarsCraterRimMesh")
    obj = bpy.data.objects.new("MarsCraterRim", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    rings = 22
    segs = 44
    max_r = 2.65

    ring_verts = []
    center_v = bm.verts.new((0.0, 0.0, 0.34))  # Central rebound peak

    for ri in range(1, rings + 1):
        t = ri / float(rings)
        row = []
        for si in range(segs):
            ang = (si / float(segs)) * math.tau
            wobble = 1.0 + 0.08 * math.sin(ang * 3.0 - 0.4) + 0.05 * math.cos(ang * 6.0 + 1.2)
            r = t * max_r * wobble
            x = math.cos(ang) * r
            y = math.sin(ang) * r

            # Impact crater profile: central peak -> flat sunken bowl -> steep inner wall -> sharp rim -> ejecta skirt
            peak = 0.34 * math.exp(-((t / 0.16) ** 2))
            bowl = -0.14 * smoothstep(0.12, 0.34, t) * (1.0 - smoothstep(0.46, 0.62, t))
            rim = 0.86 * math.exp(-(((t - 0.64) / 0.15) ** 2))
            ejecta = 0.22 * (1.0 - smoothstep(0.66, 0.98, t)) * smoothstep(0.55, 0.72, t)
            # Breached notch on one side for organic realism
            notch = 1.0 - 0.24 * math.exp(-((math.sin((ang - 0.9) * 0.5)) ** 2) * 14.0)
            z = (peak + bowl + rim * notch + ejecta) + 0.07 * noise2(x * 1.3, y * 1.3, 4.2) * (1.0 - smoothstep(0.86, 1.0, t))
            if ri == rings:
                z = -0.22
            row.append(bm.verts.new((x, y, z)))
        ring_verts.append(row)

    bm.verts.ensure_lookup_table()
    for si in range(segs):
        sn = (si + 1) % segs
        bm.faces.new((center_v, ring_verts[0][si], ring_verts[0][sn]))
    for ri in range(rings - 1):
        for si in range(segs):
            sn = (si + 1) % segs
            bm.faces.new((ring_verts[ri][si], ring_verts[ri + 1][si], ring_verts[ri + 1][sn], ring_verts[ri][sn]))

    # Add 7 sculpted ejecta boulders around the crater rim
    for bi in range(7):
        ang = (bi / 7.0) * math.tau + 0.35
        br = max_r * (0.70 + 0.14 * math.sin(bi * 2.1))
        bx = math.cos(ang) * br
        by = math.sin(ang) * br
        bz = 0.22 + 0.18 * (bi % 2)
        b_rad = 0.18 + (bi % 3) * 0.07
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=b_rad)
        for v in ret["verts"]:
            # Faceted boulder deformation
            d = 1.0 + 0.24 * noise2(v.co.x * 5.0 + bi, v.co.y * 5.0 - bi, bi * 1.7)
            v.co.x = v.co.x * d * 1.25 + bx
            v.co.y = v.co.y * d * 0.95 + by
            v.co.z = v.co.z * d * 0.72 + bz

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    col_layer = bm.loops.layers.color.new("Color")
    for face in bm.faces:
        face.smooth = True
        for loop in face.loops:
            v = loop.vert
            h_n = clamp((v.co.z + 0.2) / 1.1, 0.0, 1.0)
            n_val = 0.5 + 0.5 * noise2(v.co.x * 1.8, v.co.y * 1.8, 5.5)
            cr = clamp(0.42 + 0.30 * h_n + 0.08 * n_val, 0.15, 0.88)
            cg = clamp(0.19 + 0.18 * h_n + 0.05 * n_val, 0.07, 0.58)
            cb = clamp(0.10 + 0.10 * h_n + 0.04 * n_val, 0.05, 0.36)
            loop[col_layer] = (cr, cg, cb, 1.0)

    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(make_vcol_material("MarsCraterRimMat", roughness=0.92))
    export_glb("mars_crater_rim.glb")


def build_mars_canyon_butte():
    """Layered stratified terracotta mesa/butte for Valles Marineris with flat eroded caprock & fluted cliffs."""
    clear_scene()
    mesh = bpy.data.meshes.new("MarsCanyonButteMesh")
    obj = bpy.data.objects.new("MarsCanyonButte", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    # Sculpt a dramatic stepped twin-tier Martian mesa / canyon butte
    tiers = 22
    segs = 36
    base_rx, base_ry = 2.45, 1.85
    total_h = 2.25

    ring_verts = []
    for ti in range(tiers):
        u = ti / float(tiers - 1)  # 0=bottom skirt -> 1=flat caprock
        # Stepped talus apron -> vertical fluted cliff -> mid ledge -> upper caprock cliff
        if u < 0.32:
            rad_scale = 1.0 - 0.34 * (u / 0.32)
        elif u < 0.58:
            rad_scale = 0.66 - 0.10 * ((u - 0.32) / 0.26)
        elif u < 0.68:
            rad_scale = 0.56 - 0.12 * ((u - 0.58) / 0.10)  # Horizontal sandstone bench
        else:
            rad_scale = 0.44 - 0.06 * ((u - 0.68) / 0.32)

        strata_step = 0.032 * math.sin(u * math.pi * 12.0) * smoothstep(0.15, 0.9, u)
        z = -0.22 + u * (total_h + 0.22)
        row = []
        for si in range(segs):
            ang = (si / float(segs)) * math.tau
            # Organic canyon block silhouette with fluted vertical gullies
            block = 1.0 + 0.16 * math.cos(ang * 2.0 + 0.3) + 0.10 * math.sin(ang * 3.0 - 0.8)
            flute = 0.06 * math.sin(ang * 13.0 + u * 1.4) * smoothstep(0.15, 0.85, u)
            r_fac = max(0.15, rad_scale * block + strata_step + flute)
            x = math.cos(ang) * base_rx * r_fac
            y = math.sin(ang) * base_ry * r_fac
            row.append(bm.verts.new((x, y, z)))
        ring_verts.append(row)

    top_center = bm.verts.new((0.0, 0.0, total_h + 0.06))
    bm.verts.ensure_lookup_table()

    for ti in range(tiers - 1):
        for si in range(segs):
            sn = (si + 1) % segs
            bm.faces.new((ring_verts[ti][si], ring_verts[ti][sn], ring_verts[ti + 1][sn], ring_verts[ti + 1][si]))
    for si in range(segs):
        sn = (si + 1) % segs
        bm.faces.new((ring_verts[-1][si], ring_verts[-1][sn], top_center))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    col_layer = bm.loops.layers.color.new("Color")
    for face in bm.faces:
        face.smooth = True
        for loop in face.loops:
            v = loop.vert
            u = clamp((v.co.z + 0.2) / (total_h + 0.25), 0.0, 1.0)
            strata = 0.5 + 0.5 * math.sin(v.co.z * 7.8 + 0.5 * math.sin(v.co.x * 1.5))
            # Rich horizontal terracotta / sienna / ochre cliff banding
            cr = clamp(0.38 + 0.34 * strata + 0.14 * u, 0.18, 0.90)
            cg = clamp(0.14 + 0.18 * strata + 0.12 * u, 0.07, 0.58)
            cb = clamp(0.08 + 0.09 * strata + 0.06 * u, 0.04, 0.34)
            loop[col_layer] = (cr, cg, cb, 1.0)

    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(make_vcol_material("MarsCanyonButteMat", roughness=0.88))
    export_glb("mars_canyon_butte.glb")


def build_mars_ice_spire():
    """Sculpted polar CO2 dry-ice & frost ridge formation with wind-carved sastrugi crests."""
    clear_scene()
    mesh = bpy.data.meshes.new("MarsIceSpireMesh")
    obj = bpy.data.objects.new("MarsIceSpire", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    # 3 overlapping wind-carved polar ice ridges / sastrugi blades
    blades = [
        (0.0, 0.0, 1.75, 1.05, 0.62, 0.15),
        (-0.78, 0.42, 1.25, 0.80, 0.50, -0.35),
        (0.84, -0.34, 1.12, 0.74, 0.46, 0.48),
    ]
    for b_idx, (ox, oy, h_max, rx, ry, yaw) in enumerate(blades):
        tiers = 14
        segs = 20
        ring_verts = []
        cy, sy = math.cos(yaw), math.sin(yaw)
        for ti in range(tiers):
            u = ti / float(tiers - 1)
            # Swept wind-sculpted ridge profile leaning slightly along +X
            taper = math.pow(1.0 - u, 0.65)
            lean_x = 0.28 * math.pow(u, 1.4)
            z = -0.18 + u * (h_max + 0.18)
            row = []
            for si in range(segs):
                ang = (si / float(segs)) * math.tau
                flute = 1.0 + 0.14 * math.sin(ang * 4.0 + u * 3.0 + b_idx)
                lx = math.cos(ang) * rx * taper * flute + lean_x
                ly = math.sin(ang) * ry * taper * flute
                wx = ox + lx * cy - ly * sy
                wy = oy + lx * sy + ly * cy
                row.append(bm.verts.new((wx, wy, z)))
            ring_verts.append(row)

        tip = bm.verts.new((ox + 0.30 * cy, oy + 0.30 * sy, h_max + 0.08))
        for ti in range(tiers - 1):
            for si in range(segs):
                sn = (si + 1) % segs
                bm.faces.new((ring_verts[ti][si], ring_verts[ti][sn], ring_verts[ti + 1][sn], ring_verts[ti + 1][si]))
        for si in range(segs):
            sn = (si + 1) % segs
            bm.faces.new((ring_verts[-1][si], ring_verts[-1][sn], tip))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    col_layer = bm.loops.layers.color.new("Color")
    for face in bm.faces:
        face.smooth = True
        for loop in face.loops:
            v = loop.vert
            u = clamp((v.co.z + 0.15) / 1.9, 0.0, 1.0)
            # Crisp rose-tinted white Martian CO2 polar frost with dusty salmon base
            cr = clamp(0.68 + 0.28 * u, 0.50, 0.98)
            cg = clamp(0.56 + 0.38 * u, 0.42, 0.96)
            cb = clamp(0.58 + 0.38 * u, 0.45, 0.98)
            loop[col_layer] = (cr, cg, cb, 1.0)

    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(make_vcol_material("MarsIceSpireMat", roughness=0.38))
    export_glb("mars_ice_spire.glb")


if __name__ == "__main__":
    build_mars_olympus_volcano()
    build_mars_crater_rim()
    build_mars_canyon_butte()
    build_mars_ice_spire()
    print("[Mars121] All 4 sculpted Martian hero geology GLBs built successfully.")
