# Civitas 3 — Wave 4 & 5: Quaternius CC0 Ocean/Flora Converter + Smooth Organic Wildlife Polish (Blender 5.3.1)
import bpy
import bmesh
import math
import os
from mathutils import Matrix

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


def convert_quaternius(src_name, dst_path, is_swimmer=False, tint_mul=(1.0, 1.0, 1.0)):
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
        mat_colors = [extract_material_color(m) for m in me.materials]
        for mc in mat_colors:
            if isinstance(mc, tuple) and len(mc) == 2 and mc[0] == "TEX":
                img = mc[1]
                if img.name not in img_cache:
                    img_cache[img.name] = (img.size[0], img.size[1], list(img.pixels))
        src_uv = me.uv_layers.active.data if me.uv_layers.active else None
        vert_map = {}
        for v in me.vertices:
            vert_map[v.index] = bm_out.verts.new(world_m @ v.co)
        bm_out.verts.ensure_lookup_table()
        bm_out.verts.index_update()
        for poly in me.polygons:
            m_idx = poly.material_index
            mc = mat_colors[m_idx] if m_idx < len(mat_colors) else (0.68, 0.58, 0.44, 1.0)
            try:
                f = bm_out.faces.new([vert_map[vi] for vi in poly.vertices])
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
                loop[col_layer] = (min(1.0, r * tint_mul[0]), min(1.0, g * tint_mul[1]), min(1.0, b * tint_mul[2]), 1.0)
        eval_obj.to_mesh_clear()

    if len(bm_out.verts) == 0:
        bm_out.free()
        return False

    xs = [v.co.x for v in bm_out.verts]
    ys = [v.co.y for v in bm_out.verts]
    zs = [v.co.z for v in bm_out.verts]
    cx, cy, min_z = 0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys)), min(zs)
    span = max(1e-4, (max(ys) - min(ys)) if is_swimmer else (max(zs) - min_z))
    inv_s = 1.0 / span
    for v in bm_out.verts:
        v.co.x = (v.co.x - cx) * inv_s
        v.co.y = (v.co.y - cy) * inv_s
        v.co.z = (v.co.z - min_z) * inv_s

    for f in bm_out.faces:
        for loop in f.loops:
            co = loop.vert.co
            if is_swimmer:
                # Tail/wing undulation weight
                w = max(0.0, min(1.0, abs(co.y) * 1.4 + abs(co.x) * 0.8))
                loop[uv2_layer].uv = (0.5, w)
            else:
                loop[uv2_layer].uv = (0.5, max(0.0, min(1.0, co.z)))

    clear_scene()
    mesh_data = bpy.data.meshes.new(os.path.splitext(os.path.basename(dst_path))[0])
    bm_out.to_mesh(mesh_data)
    bm_out.free()
    if len(mesh_data.color_attributes) > 0:
        mesh_data.color_attributes.active_color_index = 0

    mat = bpy.data.materials.new("QuaterniusCC0_VColMat")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    vcol_node = mat.node_tree.nodes.new("ShaderNodeVertexColor")
    vcol_node.layer_name = "Color"
    if bsdf:
        mat.node_tree.links.new(vcol_node.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.45 if is_swimmer else 0.72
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


def subsurf_polish_wildlife(glb_name):
    path = os.path.join(WILDLIFE_DIR, glb_name)
    if not os.path.exists(path):
        return False
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=path)
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not mesh_objs:
        return False
    total_polys = 0
    for obj in mesh_objs:
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        # Apply gentle Catmull-Clark Subdivision level 1 for silky organic storybook forms!
        if len(obj.data.polygons) < 1200:
            mod = obj.modifiers.new(name="OrganicSubsurf", type="SUBSURF")
            mod.levels = 1
            mod.render_levels = 1
            bpy.ops.object.modifier_apply(modifier=mod.name)
        for p in obj.data.polygons:
            p.use_smooth = True
        if len(obj.data.color_attributes) > 0:
            obj.data.color_attributes.active_color_index = 0
        total_polys += len(obj.data.polygons)
        obj.select_set(False)
    for obj in mesh_objs:
        obj.select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_all_vertex_colors=True,
        export_normals=True,
        export_texcoords=True,
        export_materials="EXPORT",
    )
    print(f"[POLISHED] {glb_name} ({total_polys} smooth organic polys)")
    return True


def main():
    quaternius_targets = [
        ("Dolphin.glb", os.path.join(WILDLIFE_DIR, "animal_dolphin.glb"), True, (0.94, 1.02, 1.12)),
        ("Manta_ray.glb", os.path.join(WILDLIFE_DIR, "animal_manta.glb"), True, (0.86, 0.98, 1.12)),
        ("BushBerries_2.glb", os.path.join(GLB_DIR, "res_tea_terraces.glb"), False, (0.92, 1.12, 0.88)),
        ("Plant_1.glb", os.path.join(GLB_DIR, "res_spice_blossoms.glb"), False, (1.14, 0.92, 0.86)),
        ("Plant_3.glb", os.path.join(GLB_DIR, "flora_giant_fern.glb"), False, (0.94, 1.10, 0.92)),
        ("Flowers_Crop.glb", os.path.join(GLB_DIR, "res_cotton_bolls.glb"), False, (1.12, 1.10, 1.06)),
    ]
    for src, dst, is_swim, tint in quaternius_targets:
        convert_quaternius(src, dst, is_swim, tint)

    # Wave 4 & 5 smooth Catmull-Clark organic polish on remaining wildlife & critters
    for w_glb in [
        "animal_bear.glb", "animal_lion.glb", "animal_elephant.glb",
        "animal_penguin.glb", "animal_duck.glb", "animal_flamingo.glb",
        "critter_spider.glb", "critter_scorpion.glb", "critter_frog.glb",
        "critter_snake.glb", "critter_dragonfly.glb",
    ]:
        subsurf_polish_wildlife(w_glb)


if __name__ == "__main__":
    main()
