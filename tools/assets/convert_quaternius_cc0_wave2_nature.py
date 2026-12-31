# Civitas 3 — Quaternius CC0 1.0 Wave 2 & 3 Artist Wildlife, Nature & Resource GLB Converter (Blender 5.3.1 headless)
# Converts 13 genuine Quaternius CC0 1.0 Public Domain artist-modeled GLBs into Civitas 3 MultiMesh-ready GLBs:
#   - Bakes artist material Base Colors (or texture palette samples) into Vertex Color "Color" (active_color_index = 0!)
#   - Filters out stray armature helper Icosphere meshes
#   - Grounds min_y = 0.0, normalizes height = 1.0, centers XZ
#   - Bakes UV2 quadruped articulation weights for wildlife (Alpaca -> animal_camel.glb)

import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

SRC_DIR = r"C:\Users\andre\.gemini\antigravity\brain\24047663-a8b9-4a84-8fac-52eae9f53e82\scratch\quaternius_cc0"
PROJ_DIR = r"C:\Repo\ahuelsmann\Civitas-wt\feat-issue-115-4x-graphics-framework\src\Civitas.Rendering.Godot"
WILDLIFE_DIR = os.path.join(PROJ_DIR, "assets", "wildlife")
GLB_DIR = os.path.join(PROJ_DIR, "assets", "glb")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def extract_material_color(mat):
    if mat is None:
        return (0.68, 0.58, 0.44, 1.0)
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


def convert_single_asset(src_name, dst_path, is_quadruped=False, tint_mul=(1.0, 1.0, 1.0), rot_z_deg=0.0):
    src_path = os.path.join(SRC_DIR, src_name)
    if not os.path.exists(src_path):
        print(f"[SKIP] Missing {src_path}")
        return False

    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src_path)

    depsgraph = bpy.context.evaluated_depsgraph_get()
    bm_out = bmesh.new()
    col_layer = bm_out.loops.layers.color.new("Color")
    uv_layer = bm_out.loops.layers.uv.new("UVMap")
    uv2_layer = bm_out.loops.layers.uv.new("UVMap2")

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
        bm_out.verts.index_update()

        for poly in me.polygons:
            m_idx = poly.material_index
            mc = mat_colors[m_idx] if m_idx < len(mat_colors) else (0.68, 0.58, 0.44, 1.0)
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
                        r, g, b = pix[idx], pix[idx + 1], pix[idx + 2]
                    else:
                        r, g, b = 0.68, 0.58, 0.44
                else:
                    r, g, b = mc[0], mc[1], mc[2]
                loop[col_layer] = (
                    min(1.0, r * tint_mul[0]),
                    min(1.0, g * tint_mul[1]),
                    min(1.0, b * tint_mul[2]),
                    1.0,
                )
        eval_obj.to_mesh_clear()

    if len(bm_out.verts) == 0:
        print(f"[ERR] Empty mesh for {src_name}")
        bm_out.free()
        return False

    # Normalize: center X/Y (Blender Z-up -> glTF Y-up), ground min_z = 0, scale height = 1.0
    xs = [v.co.x for v in bm_out.verts]
    ys = [v.co.y for v in bm_out.verts]
    zs = [v.co.z for v in bm_out.verts]
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    min_z = min(zs)
    h_span = max(1e-4, max(zs) - min_z)
    inv_h = 1.0 / h_span
    for v in bm_out.verts:
        v.co.x = (v.co.x - cx) * inv_h
        v.co.y = (v.co.y - cy) * inv_h
        v.co.z = (v.co.z - min_z) * inv_h

    # Bake UV2 animation weights (quadruped legs/head/tail OR gentle foliage top-sway)
    for f in bm_out.faces:
        for loop in f.loops:
            co = loop.vert.co
            if is_quadruped:
                # Blender Z is height [0..1], Y is forward/back
                leg_w = max(0.0, min(1.0, (0.45 - co.z) / 0.40))
                head_w = max(0.0, min(1.0, (co.z - 0.52) / 0.42))
                w = max(leg_w, head_w)
                side = 0.25 if co.x < 0.0 else 0.75
                loop[uv2_layer].uv = (side, w)
            else:
                sway_w = max(0.0, min(1.0, co.z))
                loop[uv2_layer].uv = (0.5, sway_w)

    clear_scene()
    mesh_data = bpy.data.meshes.new(os.path.splitext(os.path.basename(dst_path))[0])
    bm_out.to_mesh(mesh_data)
    bm_out.free()

    # CRITICAL Blender 5.3 glTF fix: explicitly set active color attribute index!
    if len(mesh_data.color_attributes) > 0:
        mesh_data.color_attributes.active_color_index = 0

    mat = bpy.data.materials.new("QuaterniusCC0_VColMat")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    vcol_node = mat.node_tree.nodes.new("ShaderNodeVertexColor")
    vcol_node.layer_name = "Color"
    if bsdf:
        mat.node_tree.links.new(vcol_node.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.72
    mesh_data.materials.append(mat)

    out_obj = bpy.data.objects.new(mesh_data.name, mesh_data)
    bpy.context.collection.objects.link(out_obj)
    bpy.context.view_layer.objects.active = out_obj
    out_obj.select_set(True)

    os.makedirs(os.path.dirname(dst_path), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=dst_path,
        export_format="GLB",
        use_selection=True,
        export_all_vertex_colors=True,
        export_normals=True,
        export_texcoords=True,
        export_materials="EXPORT",
    )
    print(f"[OK] {src_name} -> {os.path.basename(dst_path)} ({len(mesh_data.polygons)} polys)")
    return True


TARGETS = [
    # Wave 2: Wildlife
    ("Alpaca.glb", os.path.join(WILDLIFE_DIR, "animal_camel.glb"), True, (1.06, 0.94, 0.76)),
    # Wave 3: Nature & Resource Props
    ("PalmTree_1.glb", os.path.join(GLB_DIR, "palm_tropical.glb"), False, (1.02, 1.06, 0.96)),
    ("Willow_1.glb", os.path.join(GLB_DIR, "swamp_willow.glb"), False, (0.98, 1.05, 0.94)),
    ("Lilypad.glb", os.path.join(GLB_DIR, "lilypad_lotus.glb"), False, (0.96, 1.08, 0.96)),
    ("Rock_Moss_1.glb", os.path.join(GLB_DIR, "boulder_stylized_a.glb"), False, (1.0, 1.0, 1.0)),
    ("Rock_3.glb", os.path.join(GLB_DIR, "boulder_stylized_b.glb"), False, (1.0, 1.0, 1.0)),
    ("BushBerries_1.glb", os.path.join(GLB_DIR, "res_coffee_shrubs.glb"), False, (1.04, 1.00, 0.96)),
    ("Mushroom_Crop.glb", os.path.join(GLB_DIR, "res_truffle_mounds.glb"), False, (0.96, 0.88, 0.78)),
    ("Apple_Crop.glb", os.path.join(GLB_DIR, "res_cocoa_pods.glb"), False, (1.04, 0.94, 0.84)),
    ("Flower_1.glb", os.path.join(GLB_DIR, "wildflower_clump_a.glb"), False, (1.08, 1.04, 0.90)),
    ("Flower_3.glb", os.path.join(GLB_DIR, "wildflower_clump_b.glb"), False, (1.08, 0.96, 1.06)),
]


def main():
    ok = 0
    for src, dst, is_quad, tint in TARGETS:
        if convert_single_asset(src, dst, is_quad, tint):
            ok += 1
    print(f"=== Quaternius CC0 Wave 2 & 3 complete: {ok}/{len(TARGETS)} converted ===")


if __name__ == "__main__":
    main()
