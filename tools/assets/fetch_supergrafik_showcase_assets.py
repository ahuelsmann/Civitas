#!/usr/bin/env python3
"""Fetch and pack 100% CC0 1.0 PolyHaven 2K PBR textures, PolyHaven photogrammetry models,
and Quaternius hero .glb models for the Civitas Super-Grafik Vertical-Slice Showcase.
"""

from __future__ import annotations

import io
import json
import os
import struct
import urllib.request
from pathlib import Path

from PIL import Image

REPO_ROOT = Path(__file__).resolve().parents[2]
TEX_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "textures" / "showcase"
MOD_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "models" / "showcase"

HEADERS = {"User-Agent": "Civitas-SuperGrafik-AssetFetcher/1.0"}

# PolyHaven 2K PBR texture sets (Diffuse + NormalGL + ARM [AO, Roughness, Metal])
POLYHAVEN_TEXTURES = {
    "nordic_moss": ("forest_ground_04", "2k"),
    "nordic_mud": ("brown_mud_leaves_01", "2k"),
    "nordic_cliff": ("rock_face_03", "2k"),
    "nordic_hide": ("brown_leather", "1k"),
    "nordic_wool": ("rough_linen", "1k"),
}

# PolyHaven photogrammetry 3D models (1k gltf packed into self-contained .glb)
POLYHAVEN_MODELS = {
    "ph_tree_stump_01": "tree_stump_01",
    "ph_fern_02": "fern_02",
}

# Verified CC0 1.0 Quaternius .glb models from cc0_hero_assets_catalog.md
QUATERNIUS_GLBS = {
    "settler_man.glb": "https://static.poly.pizza/3746be88-6799-4817-929b-6bc067c47caa.glb",
    "settler_hunter.glb": "https://static.poly.pizza/3186b8e9-afd5-4d48-846c-b2b530cd23e2.glb",
    "settler_woman.glb": "https://static.poly.pizza/a642af96-e239-4c5f-b50d-7661ff51deec.glb",
    "animal_donkey.glb": "https://static.poly.pizza/ca29f94e-0874-41b6-8334-66642af56a61.glb",
    "animal_sheep.glb": "https://static.poly.pizza/d42145b6-ae20-48cd-ba36-63b03f901c32.glb",
    "animal_husky.glb": "https://static.poly.pizza/611d25c7-430f-4bb5-ab2c-d8f5f3cb9712.glb",
    "wildlife_stag.glb": "https://static.poly.pizza/a9c69fbc-bf7c-4585-9a49-a82e0be1ac6b.glb",
    "prop_tent.glb": "https://static.poly.pizza/fc8d560d-91b5-439c-88bf-4cbddb7eadbb.glb",
    "prop_bonfire.glb": "https://static.poly.pizza/e96d5573-fa3a-47ad-bae0-0ef9640026fa.glb",
    "prop_logs_pile.glb": "https://static.poly.pizza/3acb6479-f0af-42cf-a8ad-ba2742e4bde7.glb",
}


def fetch_bytes(url: str) -> bytes:
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=60) as resp:
        return resp.read()


def fetch_json(url: str) -> dict:
    return json.loads(fetch_bytes(url).decode("utf-8"))


def save_optimized_image(raw: bytes, dest: Path, max_dim: int = 2048, quality: int = 90) -> None:
    img = Image.open(io.BytesIO(raw))
    if img.width > max_dim or img.height > max_dim:
        img = img.resize((max_dim, max_dim), Image.Resampling.LANCZOS)
    if dest.suffix.lower() in (".jpg", ".jpeg"):
        if img.mode != "RGB":
            img = img.convert("RGB")
        img.save(dest, format="JPEG", quality=quality, optimize=True)
    else:
        img.save(dest, format="PNG", optimize=True)


def download_polyhaven_textures() -> None:
    TEX_DIR.mkdir(parents=True, exist_ok=True)
    for prefix, (asset_id, res) in POLYHAVEN_TEXTURES.items():
        print(f"[PolyHaven Tex] {prefix} <- {asset_id} ({res})")
        files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
        max_dim = 2048 if res == "2k" else 1024

        # Diffuse / Albedo
        diff_key = "Diffuse" if "Diffuse" in files else "Col"
        diff_info = files[diff_key][res]
        diff_url = (diff_info.get("jpg") or diff_info.get("png"))["url"]
        save_optimized_image(fetch_bytes(diff_url), TEX_DIR / f"{prefix}_albedo.jpg", max_dim, 90)

        # NormalGL
        nor_info = files["nor_gl"][res]
        nor_url = (nor_info.get("png") or nor_info.get("jpg"))["url"]
        save_optimized_image(fetch_bytes(nor_url), TEX_DIR / f"{prefix}_normal.jpg", max_dim, 92)

        # ARM (AO=R, Roughness=G, Metallic=B)
        if "arm" in files:
            arm_info = files["arm"][res]
            arm_url = (arm_info.get("jpg") or arm_info.get("png"))["url"]
            save_optimized_image(fetch_bytes(arm_url), TEX_DIR / f"{prefix}_arm.jpg", max_dim, 88)
        elif "Rough" in files:
            r_info = files["Rough"][res]
            r_url = (r_info.get("jpg") or r_info.get("png"))["url"]
            r_img = Image.open(io.BytesIO(fetch_bytes(r_url))).convert("L")
            if r_img.width > max_dim:
                r_img = r_img.resize((max_dim, max_dim), Image.Resampling.LANCZOS)
            ao = Image.new("L", r_img.size, 255)
            met = Image.new("L", r_img.size, 0)
            Image.merge("RGB", (ao, r_img, met)).save(
                TEX_DIR / f"{prefix}_arm.jpg", format="JPEG", quality=88, optimize=True
            )
        print(f"  -> saved {prefix}_{{albedo,normal,arm}}.jpg")


def pad4(data: bytes, pad_byte: bytes = b"\x00") -> bytes:
    rem = len(data) % 4
    return data if rem == 0 else data + pad_byte * (4 - rem)


def download_and_pack_polyhaven_models() -> None:
    MOD_DIR.mkdir(parents=True, exist_ok=True)
    for local_name, asset_id in POLYHAVEN_MODELS.items():
        print(f"[PolyHaven Model] {local_name}.glb <- {asset_id} (1k gltf)")
        files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
        gltf_entry = files["gltf"]["1k"]["gltf"]
        gltf_url = gltf_entry["url"]
        includes: dict = gltf_entry.get("include", {})

        gltf = json.loads(fetch_bytes(gltf_url).decode("utf-8"))

        # Assemble single binary buffer: first the geometry buffers, then embedded images
        bin_chunks = bytearray()
        buffer_views = gltf.get("bufferViews", [])

        # Replace external buffers with offsets into single GLB bin chunk
        orig_buffers = gltf.get("buffers", [])
        buf_offsets = []
        for buf in orig_buffers:
            uri = buf["uri"]
            inc_url = includes[uri]["url"]
            raw_bin = fetch_bytes(inc_url)
            offset = len(bin_chunks)
            bin_chunks.extend(pad4(raw_bin))
            buf_offsets.append(offset)

        for bv in buffer_views:
            b_idx = bv.get("buffer", 0)
            bv["buffer"] = 0
            bv["byteOffset"] = bv.get("byteOffset", 0) + buf_offsets[b_idx]

        # Embed images (resized to 512x512 JPEG Q85 or PNG if RGBA alpha)
        for img_obj in gltf.get("images", []):
            uri = img_obj.get("uri")
            if not uri or uri not in includes:
                continue
            raw_img = fetch_bytes(includes[uri]["url"])
            pil = Image.open(io.BytesIO(raw_img))
            if pil.width > 512 or pil.height > 512:
                pil = pil.resize((512, 512), Image.Resampling.LANCZOS)
            out_buf = io.BytesIO()
            has_alpha = pil.mode in ("RGBA", "LA") or (pil.mode == "P" and "transparency" in pil.info)
            if has_alpha:
                pil.convert("RGBA").save(out_buf, format="PNG", optimize=True)
                mime = "image/png"
            else:
                pil.convert("RGB").save(out_buf, format="JPEG", quality=85, optimize=True)
                mime = "image/jpeg"
            img_bytes = out_buf.getvalue()
            bv_offset = len(bin_chunks)
            bin_chunks.extend(pad4(img_bytes))
            bv_index = len(buffer_views)
            buffer_views.append({
                "buffer": 0,
                "byteOffset": bv_offset,
                "byteLength": len(img_bytes),
            })
            img_obj.pop("uri", None)
            img_obj["bufferView"] = bv_index
            img_obj["mimeType"] = mime

        gltf["bufferViews"] = buffer_views
        gltf["buffers"] = [{"byteLength": len(bin_chunks)}]

        # Count triangles for logging
        tri_count = 0
        accessors = gltf.get("accessors", [])
        for mesh in gltf.get("meshes", []):
            for prim in mesh.get("primitives", []):
                if "indices" in prim:
                    tri_count += accessors[prim["indices"]]["count"] // 3

        json_bytes = pad4(json.dumps(gltf, separators=(",", ":")).encode("utf-8"), b" ")
        bin_bytes = pad4(bytes(bin_chunks), b"\x00")
        total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_bytes)

        out_path = MOD_DIR / f"{local_name}.glb"
        with open(out_path, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, total_len))
            f.write(struct.pack("<II", len(json_bytes), 0x4E4F534A))
            f.write(json_bytes)
            f.write(struct.pack("<II", len(bin_bytes), 0x004E4942))
            f.write(bin_bytes)
        print(f"  -> packed {out_path.name}: {out_path.stat().st_size / 1024:.1f} KB, ~{tri_count} tris")


def download_quaternius_glbs() -> None:
    MOD_DIR.mkdir(parents=True, exist_ok=True)
    for filename, url in QUATERNIUS_GLBS.items():
        dest = MOD_DIR / filename
        raw = fetch_bytes(url)
        if raw[:4] != b"glTF":
            raise ValueError(f"{filename} did not return valid glTF binary magic!")
        dest.write_bytes(raw)
        print(f"[Quaternius GLB] {filename}: {len(raw) / 1024:.1f} KB")


if __name__ == "__main__":
    download_polyhaven_textures()
    download_and_pack_polyhaven_models()
    download_quaternius_glbs()
    print("ALL SUPER-GRAFIK SHOWCASE CC0 ASSETS READY!")
