# Civitas 3 — Quaternius CC0 1.0 Artist Wildlife & Fish GLB Normalizer (Blender 5.3.1 headless)
# Converts genuine Quaternius CC0 1.0 Public Domain artist-modeled GLBs into Civitas 3 MultiMesh-ready GLBs:
#   - Strips armature/skinning cleanly into a single static posed mesh (1 draw call per species in MultiMeshInstance3D!)
#   - Bakes each Quaternius artist material's Base Color (or image texture average/sample) into Vertex Color "Color"
#   - Normalizes orientation (+Z forward, +Y up), grounds min_y = 0.0, normalizes height = 1.0
#   - Bakes smooth spatial UV2 articulation weights (legs, head/neck, tail, whale fluke) for wegC_wildlife_anim.gdshader
#   - Builds graceful 5-fish curved schools from Quaternius Fish1, Tuna & Clownfish for ocean resource shoals

import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

SRC_DIR = r"C:\Users\andre\.gemini\antigravity\brain\24047663-a8b9-4a84-8fac-52eae9f53e82\scratch\quaternius_cc0"
PROJ_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-issue-115-4x-graphics-framework\src\Civitas.Rendering.Godot"
WILDLIFE_DIR = os.path.join(PROJ_DIR, "assets", "wildlife")
RES_DIR = os.path.join(PROJ_DIR, "assets", "glb")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def extract_material_color(mat):
    if mat is None:
        return (0.72, 0.56, 0.42, 1.0)
    if mat.use_nodes and mat.node_tree:
        for node in mat.node_tree.nodes:
            if node.type == "BSDF_PRINCIPLED":
                base_in = node.inputs.get("Base Color")
                if base_in:
                    if base_in.is_linked:
                        from_node = base_in.links[0].from_node
                        if from_node.type == "TEX_IMAGE" and from_node.image:
                            img = from_node.image
                            if img.size[0] > 0 and img.size[1] > 0:
                                return ("TEX", img)
                    val = base_in.default_value
                    return (float(val[0]), float(val[1]), float(val[2]), 1.0)
    c = mat.diffuse_color
    return (float(c[0]), float(c[1]), float(c[2]), 1.0)


def sample_image_uv(img, u, v):
    w, h = img.size[0], img.size[1]
    if w <= 0 or h <= 0:
        return (0.72, 0.56, 0.42, 1.0)
    px = int(max(0, min(w - 1, (u % 1.0) * w)))
    py = int(max(0, min(h - 1, (v % 1.0) * h)))
    idx = (py * w + px) * 4
    pix = img.pixels
    if idx + 2 < len(pix):
        return (float(pix[idx]), float(pix[idx + 1]), float(pix[idx + 2]), 1.0)
    return (0.72, 0.56, 0.42, 1.0)


def import_and_bake_single_mesh(glb_path, rot_z_deg=0.0):
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=glb_path)

    depsgraph = bpy.context.evaluated_depsgraph_get()
    bm_out = bmesh.new()
    col_layer = bm_out.loops.layers.color.new("Color")
    uv_layer = bm_out.loops.layers.uv.new("UVMap")

    # Cache image pixels for fast UV sampling if any Quaternius material uses a texture palette
    img_cache = {}
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.lower().startswith("icosphere")]
    for obj in mesh_objs:
        eval_obj = obj.evaluated_get(depsgraph)
        me = eval_obj.to_mesh()
        world_m = eval_obj.matrix_world.copy()
        if rot_z_deg != 0.0:
            world_m = Matrix.Rotation(math.radians(rot_z_deg), 4, "Z") @ world_m

        mat_colors = [extract_material_color(m) for m in me.materials]
        for mc in mat_colors:
            if isinstance(mc, tuple) and len(mc) == 2 and mc[0] == "TEX":
                img = mc[1]
                if img.name not in img_cache:
                    img_cache[img.name] = (img.size[0], img.size[1], list(img.pixels))

        src_uv = me.uv_layers.active.data if me.uv_layers.active else None

        vert_map = {}
        for v in me.vertices:
            co = world_m @ v.co
            vert_map[v.index] = bm_out.verts.new(co)
        bm_out.verts.ensure_lookup_table()

        for poly in me.polygons:
            m_idx = poly.material_index
            mc = mat_colors[m_idx] if m_idx < len(mat_colors) else (0.72, 0.56, 0.42, 1.0)
            f_verts = [vert_map[vi] for vi in poly.vertices]
            try:
                f = bm_out.faces.new(f_verts)
            except ValueError:
                continue
            f.smooth = True
            for loop, src_li in zip(f.loops, poly.loop_indices):
                u, v_coord = (0.5, 0.5)
                if src_uv is not None:
                    uv = src_uv[src_li].uv
                    u, v_coord = float(uv.x), float(uv.y)
                loop[uv_layer].uv = (u, v_coord)
                if isinstance(mc, tuple) and len(mc) == 2 and mc[0] == "TEX":
                    w, h, pix = img_cache[mc[1].name]
                    if w > 0 and h > 0:
                        px = int(max(0, min(w - 1, (u % 1.0) * w)))
                        py = int(max(0, min(h - 1, (v_coord % 1.0) * h)))
                        idx = (py * w + px) * 4
                        loop[col_layer] = (pix[idx], pix[idx + 1], pix[idx + 2], 1.0)
                    else:
                        loop[col_layer] = (0.72, 0.56, 0.42, 1.0)
                else:
                    loop[col_layer] = mc

        eval_obj.to_mesh_clear()

    return bm_out


def normalize_and_bake_uv2(bm, kind="quadruped", target_height=1.0):
    # Note: In Blender Z-up, export_yup=True maps Blender (X, Y, Z) -> glTF/Godot (X, Z, -Y).
    # So Godot +Z (forward) == Blender -Y! Let's inspect bounding box and center X, Y, ground min_Z = 0.
    if len(bm.verts) == 0:
        return
    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)

    cx = 0.5 * (min_x + max_x)
    cy = 0.5 * (min_y + max_y)
    h = max(max_z - min_z, 1e-4)
    scale = target_height / h

    for v in bm.verts:
        v.co.x = (v.co.x - cx) * scale
        v.co.y = (v.co.y - cy) * scale
        v.co.z = (v.co.z - min_z) * scale

    # Recompute normalized bounds in Blender coords (Godot Y = Blender Z, Godot Z = -Blender Y)
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    min_gz = min(-y for y in ys)
    max_gz = max(-y for y in ys)
    span_gz = max(max_gz - min_gz, 1e-4)
    max_gy = max(zs)

    uv2_layer = bm.loops.layers.uv.new("UVMap_Anim")
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            gx = co.x
            gy = co.z
            gz = -co.y
            norm_y = gy / max(max_gy, 1e-4)
            norm_z = (gz - min_gz) / span_gz  # 0.0 = tail/rear, 1.0 = head/front

            limb_group = 0.0
            weight = 0.0
            if kind == "quadruped":
                if norm_y < 0.44:
                    # Legs: diagonal pairing FL/BR (-1.0) vs FR/BL (+1.0)
                    is_front = norm_z >= 0.50
                    is_right = gx >= 0.0
                    limb_group = -1.0 if (is_front != is_right) else 1.0
                    weight = max(0.0, min(1.0, (0.44 - norm_y) / 0.42))
                elif norm_z > 0.72 and norm_y > 0.46:
                    # Head & neck
                    limb_group = 0.5
                    weight = max(0.0, min(1.0, (norm_z - 0.70) / 0.30))
                elif norm_z < 0.20:
                    # Tail
                    limb_group = 0.5
                    weight = max(0.0, min(1.0, (0.20 - norm_z) / 0.20))
            elif kind == "whale":
                if norm_z < 0.42:
                    limb_group = 0.0
                    weight = max(0.0, min(1.0, (0.42 - norm_z) / 0.42))
                elif abs(gx) > 0.32:
                    limb_group = 1.0 if gx > 0.0 else -1.0
                    weight = max(0.0, min(1.0, (abs(gx) - 0.30) / 0.40))

            # Store (limb_group, weight) directly for wegC_wildlife_anim.gdshader
            loop[uv2_layer].uv = (limb_group, weight)


def export_bm_to_glb(bm, name, out_path):
    clear_scene()
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    if len(mesh.color_attributes) > 0:
        mesh.color_attributes.active_color_index = 0
        mesh.color_attributes.render_color_index = 0

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    mat = bpy.data.materials.new(name + "_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "Color"
    if bsdf:
        nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.65
    mesh.materials.append(mat)

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format="GLB",
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_all_vertex_colors=True,
        export_active_vertex_color_when_no_material=True,
    )
    print(f"[Quaternius CC0] Exported {name} ({len(mesh.vertices)} verts, {len(mesh.polygons)} polys) -> {out_path}")


def build_fish_school_glb(src_glb, name, out_path, fish_scale=0.38, rot_z_deg=0.0):
    bm_single = import_and_bake_single_mesh(src_glb, rot_z_deg=rot_z_deg)
    normalize_and_bake_uv2(bm_single, kind="whale", target_height=fish_scale)
    bm_single.verts.ensure_lookup_table()
    bm_single.verts.index_update()

    # Compose a graceful curved 5-fish school from the single artist-modeled fish
    bm_school = bmesh.new()
    col_layer = bm_school.loops.layers.color.new("Color")
    uv_layer = bm_school.loops.layers.uv.new("UVMap")
    uv2_layer = bm_school.loops.layers.uv.new("UVMap_Anim")

    src_col = bm_single.loops.layers.color.get("Color")
    src_uv = bm_single.loops.layers.uv.get("UVMap")
    src_uv2 = bm_single.loops.layers.uv.get("UVMap_Anim")

    offsets = [
        (0.00,  0.00, 0.06, 0.0, 1.05),
        (-0.34, 0.24, 0.02, 0.18, 0.90),
        (0.32,  0.28, 0.08, -0.15, 0.92),
        (-0.18, -0.32, 0.04, 0.25, 0.85),
        (0.28,  -0.26, 0.01, -0.22, 0.88),
    ]
    for ox, oy, oz, yaw, sc in offsets:
        mat_t = Matrix.Translation((ox, oy, oz)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Scale(sc, 4)
        vmap = {}
        for v in bm_single.verts:
            vmap[v.index] = bm_school.verts.new(mat_t @ v.co)
        for f in bm_single.faces:
            try:
                nf = bm_school.faces.new([vmap[v.index] for v in f.verts])
            except ValueError:
                continue
            nf.smooth = True
            for nl, ol in zip(nf.loops, f.loops):
                if src_col:
                    nl[col_layer] = ol[src_col]
                if src_uv:
                    nl[uv_layer].uv = ol[src_uv].uv
                if src_uv2:
                    nl[uv2_layer].uv = ol[src_uv2].uv

    bm_single.free()
    export_bm_to_glb(bm_school, name, out_path)


def main():
    # 1. Artist-modeled Quaternius CC0 1.0 Wildlife (Quadrupeds & Whale)
    wildlife_jobs = [
        ("Horse.glb", "animal_horse.glb", "Quaternius_Horse", "quadruped", 1.0, 180.0),
        ("Stag.glb",  "animal_deer.glb",  "Quaternius_Stag",  "quadruped", 1.0, 180.0),
        ("Wolf.glb",  "animal_wolf.glb",  "Quaternius_Wolf",  "quadruped", 1.0, 180.0),
        ("Fox.glb",   "animal_fox.glb",   "Quaternius_Fox",   "quadruped", 1.0, 180.0),
        ("Whale.glb", "animal_whale.glb", "Quaternius_Whale", "whale",     1.0, 180.0),
    ]
    for src_name, dst_name, label, kind, h, rot_z in wildlife_jobs:
        src_p = os.path.join(SRC_DIR, src_name)
        dst_p = os.path.join(WILDLIFE_DIR, dst_name)
        bm = import_and_bake_single_mesh(src_p, rot_z_deg=rot_z)
        normalize_and_bake_uv2(bm, kind=kind, target_height=h)
        export_bm_to_glb(bm, label, dst_p)

    # 2. Artist-modeled Quaternius CC0 1.0 Fish Schools (Fish & Tuna in assets/glb/)
    fish_jobs = [
        ("Fish1.glb", "res_fish_shoal.glb",  "Quaternius_FishShoal",  0.34, 180.0),
        ("Tuna.glb",  "res_tuna_school.glb", "Quaternius_TunaSchool", 0.42, 180.0),
    ]
    for src_name, dst_name, label, f_sc, rot_z in fish_jobs:
        build_fish_school_glb(os.path.join(SRC_DIR, src_name), label, os.path.join(RES_DIR, dst_name), f_sc, rot_z)


if __name__ == "__main__":
    main()
