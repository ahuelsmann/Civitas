#!/usr/bin/env python3
"""
Multi-Variant Stone Age & Antiquity Landscape GLB Pack Generator for Civitas (#73).

Packages 43 sculpted, asymmetric, UV-mapped, CC0-PBR-textured 3D prop variants into
4 compact glTF 2.0 (.glb) packs under src/Civitas.Client/assets/models/props/:
  - stoneage_trees.glb
  - stoneage_desert.glb
  - stoneage_highlands.glb
  - stoneage_antiquity_sites.glb
"""

from __future__ import annotations

import json
import os
import struct
import sys
from pathlib import Path
import numpy as np

from generate_glb_models import (
    GlbMeshBuilder,
    PbrMaterialSpec,
    _validate_png_bytes,
    hex_to_linear_rgb,
    validate_glb_bytes,
)
from stoneage_prop_builders import (
    build_stoneage_antiquity_sites_pack,
    build_stoneage_desert_pack,
    build_stoneage_highlands_pack,
    build_stoneage_trees_pack,
)
from stoneage_wildlife_builders import build_stoneage_wildlife_pack

REPO_ROOT = Path(__file__).resolve().parents[2]
PROPS_OUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "models" / "props"
PROP_128_CACHE_DIR = Path(os.environ.get("TEMP", "/tmp")) / "civitas_cc0_cache" / "unit_pbr" / "props_128"


def build_pack_glb_bytes(pack_name: str, builders: dict[str, GlbMeshBuilder], allow_missing_textures: bool = False) -> bytes:
    bin_chunks: list[bytes] = []
    buffer_views: list[dict[str, int]] = []
    accessors: list[dict[str, object]] = []
    gltf_meshes: list[dict[str, object]] = []
    gltf_nodes: list[dict[str, object]] = []
    gltf_materials: list[dict[str, object]] = []
    material_index_by_key: dict[tuple[str, str, float, float, str | None, str | None], int] = {}
    gltf_images: list[dict[str, object]] = []
    gltf_textures: list[dict[str, object]] = []
    embedded_texture_cache: dict[str, tuple[int, int, int]] = {}
    uses_emissive_strength = False
    byte_offset = 0

    def append_buffer_data(raw: bytes, target: int | None) -> int:
        nonlocal byte_offset
        pad = (-len(raw)) % 4
        padded = raw + (b"\x00" * pad)
        bv_index = len(buffer_views)
        bv: dict[str, int] = {
            "buffer": 0,
            "byteOffset": byte_offset,
            "byteLength": len(raw),
        }
        if target is not None:
            bv["target"] = target
        buffer_views.append(bv)
        bin_chunks.append(padded)
        byte_offset += len(padded)
        return bv_index

    def ensure_embedded_pbr_textures(texture_key: str) -> tuple[int, int, int] | None:
        if texture_key in embedded_texture_cache:
            return embedded_texture_cache[texture_key]
        albedo_p = PROP_128_CACHE_DIR / f"{texture_key}_albedo.png"
        normal_p = PROP_128_CACHE_DIR / f"{texture_key}_normal.png"
        orm_p = PROP_128_CACHE_DIR / f"{texture_key}_orm.png"
        if not (albedo_p.exists() and normal_p.exists() and orm_p.exists()):
            if allow_missing_textures:
                return None
            raise FileNotFoundError(
                f"Missing cached CC0 prop PBR textures for '{texture_key}' in {PROP_128_CACHE_DIR}. "
                "Run 'python tools/assets/fetch_cc0_pbr_textures.py' first."
            )

        tex_indices: list[int] = []
        for suffix, path in (("albedo", albedo_p), ("normal", normal_p), ("orm", orm_p)):
            png_bytes = path.read_bytes()
            _validate_png_bytes(f"{texture_key}_{suffix}", png_bytes)
            bv_img = append_buffer_data(png_bytes, None)
            img_idx = len(gltf_images)
            gltf_images.append({
                "name": f"{texture_key}_{suffix}",
                "bufferView": bv_img,
                "mimeType": "image/png",
            })
            tex_idx = len(gltf_textures)
            gltf_textures.append({
                "sampler": 0,
                "source": img_idx,
            })
            tex_indices.append(tex_idx)

        triple = (tex_indices[0], tex_indices[1], tex_indices[2])
        embedded_texture_cache[texture_key] = triple
        return triple

    def get_or_create_material(spec: PbrMaterialSpec) -> int:
        nonlocal uses_emissive_strength
        key = (spec.name, spec.hex_color, round(spec.metallic, 4), round(spec.roughness, 4), spec.texture_key, spec.emissive_hex)
        if key in material_index_by_key:
            return material_index_by_key[key]

        r, g, b = hex_to_linear_rgb(spec.hex_color)
        pbr_mr: dict[str, object] = {
            "baseColorFactor": [r, g, b, spec.alpha],
            "metallicFactor": round(spec.metallic, 4),
            "roughnessFactor": round(spec.roughness, 4),
        }
        mat_dict: dict[str, object] = {
            "name": spec.name,
            "pbrMetallicRoughness": pbr_mr,
        }
        if spec.texture_key is not None and spec.emissive_hex is None:
            triple = ensure_embedded_pbr_textures(spec.texture_key)
            if triple is not None:
                a_tex, n_tex, orm_tex = triple
                pbr_mr["baseColorTexture"] = {"index": a_tex}
                pbr_mr["metallicRoughnessTexture"] = {"index": orm_tex}
                mat_dict["normalTexture"] = {"index": n_tex, "scale": round(spec.normal_scale, 3)}
                mat_dict["occlusionTexture"] = {"index": orm_tex, "strength": 0.65}

        if spec.emissive_hex is not None:
            er, eg, eb = hex_to_linear_rgb(spec.emissive_hex)
            mat_dict["emissiveFactor"] = [er, eg, eb]
            if abs(spec.emissive_strength - 1.0) > 1e-4:
                uses_emissive_strength = True
                mat_dict["extensions"] = {
                    "KHR_materials_emissive_strength": {
                        "emissiveStrength": round(spec.emissive_strength, 4)
                    }
                }

        idx = len(gltf_materials)
        gltf_materials.append(mat_dict)
        material_index_by_key[key] = idx
        return idx

    for node_name, builder in builders.items():
        used_materials = [m for m in builder._materials if len(builder._indices[m]) > 0]
        if not used_materials:
            raise ValueError(f"Prop mesh {node_name!r} has no triangles.")

        primitives: list[dict[str, object]] = []
        for mat_name in used_materials:
            spec = builder._materials[mat_name]
            mat_idx = get_or_create_material(spec)
            pos_arr = np.array(builder._positions[mat_name], dtype="<f4")
            norm_arr = np.array(builder._normals[mat_name], dtype="<f4")
            uv_arr = np.array(builder._uvs[mat_name], dtype="<f4")
            tan_arr = np.array(builder._tangents[mat_name], dtype="<f4")
            idx_list = builder._indices[mat_name]
            v_count = pos_arr.shape[0]

            if v_count <= 65535:
                idx_arr = np.array(idx_list, dtype="<u2")
                comp_type = 5123
            else:
                idx_arr = np.array(idx_list, dtype="<u4")
                comp_type = 5125

            pos_min = [float(x) for x in pos_arr.min(axis=0)]
            pos_max = [float(x) for x in pos_arr.max(axis=0)]

            bv_pos = append_buffer_data(pos_arr.tobytes(), 34962)
            bv_norm = append_buffer_data(norm_arr.tobytes(), 34962)
            bv_uv = append_buffer_data(uv_arr.tobytes(), 34962)
            bv_tan = append_buffer_data(tan_arr.tobytes(), 34962)
            bv_idx = append_buffer_data(idx_arr.tobytes(), 34963)

            acc_pos = len(accessors)
            accessors.append({"bufferView": bv_pos, "byteOffset": 0, "componentType": 5126, "count": v_count, "type": "VEC3", "min": pos_min, "max": pos_max})
            acc_norm = len(accessors)
            accessors.append({"bufferView": bv_norm, "byteOffset": 0, "componentType": 5126, "count": v_count, "type": "VEC3"})
            acc_uv = len(accessors)
            accessors.append({"bufferView": bv_uv, "byteOffset": 0, "componentType": 5126, "count": v_count, "type": "VEC2"})
            acc_tan = len(accessors)
            accessors.append({"bufferView": bv_tan, "byteOffset": 0, "componentType": 5126, "count": v_count, "type": "VEC4"})
            acc_idx = len(accessors)
            accessors.append({"bufferView": bv_idx, "byteOffset": 0, "componentType": comp_type, "count": int(idx_arr.size), "type": "SCALAR"})

            primitives.append({
                "attributes": {
                    "POSITION": acc_pos,
                    "NORMAL": acc_norm,
                    "TEXCOORD_0": acc_uv,
                    "TANGENT": acc_tan,
                },
                "indices": acc_idx,
                "material": mat_idx,
                "mode": 4,
            })

        mesh_idx = len(gltf_meshes)
        gltf_meshes.append({"name": f"{node_name}_mesh", "primitives": primitives})
        gltf_nodes.append({"name": node_name, "mesh": mesh_idx})

    bin_bytes = b"".join(bin_chunks)
    gltf_doc: dict[str, object] = {
        "asset": {
            "version": "2.0",
            "generator": "Civitas Stone Age & Antiquity GLB Pack Generator (#73)",
        },
        "scene": 0,
        "scenes": [{"name": pack_name, "nodes": list(range(len(gltf_nodes)))}],
        "nodes": gltf_nodes,
        "meshes": gltf_meshes,
        "materials": gltf_materials,
        "accessors": accessors,
        "bufferViews": buffer_views,
        "buffers": [{"byteLength": len(bin_bytes)}],
    }
    if gltf_textures:
        gltf_doc["samplers"] = [{
            "magFilter": 9729,
            "minFilter": 9987,
            "wrapS": 10497,
            "wrapT": 10497,
        }]
        gltf_doc["images"] = gltf_images
        gltf_doc["textures"] = gltf_textures
    if uses_emissive_strength:
        gltf_doc["extensionsUsed"] = ["KHR_materials_emissive_strength"]

    json_bytes = json.dumps(gltf_doc, separators=(",", ":"), ensure_ascii=True).encode("utf-8")
    json_bytes += b" " * ((-len(json_bytes)) % 4)
    bin_bytes += b"\x00" * ((-len(bin_bytes)) % 4)

    total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_bytes)
    header = struct.pack("<4sII", b"glTF", 2, total_len)
    json_chunk = struct.pack("<II", len(json_bytes), 0x4E4F534A) + json_bytes
    bin_chunk = struct.pack("<II", len(bin_bytes), 0x004E4942) + bin_bytes
    return header + json_chunk + bin_chunk


def main() -> None:
    allow_missing_textures = "--allow-missing-textures" in sys.argv[1:]
    PROPS_OUT_DIR.mkdir(parents=True, exist_ok=True)
    packs = [
        ("stoneage_trees.glb", build_stoneage_trees_pack, True),
        ("stoneage_desert.glb", build_stoneage_desert_pack, True),
        ("stoneage_highlands.glb", build_stoneage_highlands_pack, True),
        ("stoneage_antiquity_sites.glb", build_stoneage_antiquity_sites_pack, True),
        ("stoneage_wildlife.glb", build_stoneage_wildlife_pack, False),
    ]

    total_bytes = 0
    total_variants = 0
    for filename, fn, expect_images in packs:
        builders = fn()
        glb_bytes = build_pack_glb_bytes(filename.removesuffix(".glb"), builders, allow_missing_textures=allow_missing_textures)
        size_bytes, tris = validate_glb_bytes(filename, glb_bytes, require_embedded_images=expect_images and (not allow_missing_textures))
        out_path = PROPS_OUT_DIR / filename
        out_path.write_bytes(glb_bytes)
        total_bytes += size_bytes
        total_variants += len(builders)
        print(f"Generated {filename:30s} | {len(builders):2d} variants | {size_bytes:7d} bytes | {tris:5d} tris | valid glTF 2.0")

    print(f"Total prop GLB footprint: {total_bytes / (1024 * 1024):.2f} MB across {len(packs)} packs ({total_variants} variants)")


if __name__ == "__main__":
    main()
