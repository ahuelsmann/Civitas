#!/usr/bin/env python3
"""
Fetch curated CC0 1.0 assets from PolyHaven's public API for Civitas 3
Studio-Quality 2 x (3x3) Diorama Comparison.

All downloaded assets are CC0 1.0 Public Domain (https://polyhaven.com/license).
Exact asset IDs, URLs, file sizes, and license metadata are written to:
  diorama_compare/cc0-provenance.json
"""

import json
import os
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT_BASE = ROOT / "godot" / "assets" / "polyhaven"
PROVENANCE_PATH = ROOT / "cc0-provenance.json"

HEADERS = {"User-Agent": "Civitas3-StudioDiorama/1.0 (+https://github.com/ahuelsmann/Civitas)"}

HDRIS = [
    ("hdri_morning_warm", "autumn_field_puresky", "Warm golden sunlit sky for Variant A (Stylized Tactile 4X)"),
    ("hdri_crisp_afternoon", "hilly_terrain_01_puresky", "Crisp natural afternoon sky for Variant B (Photorealistic Miniature)"),
]

TEXTURES = [
    ("meadow_grass", "leafy_grass", "Lush meadow grass albedo + normal + roughness"),
    ("forest_floor", "brown_mud_leaves_01", "Forest floor / dirt path albedo + normal + roughness"),
    ("cliff_rock", "cliff_side", "Craggy limestone/cliff rock for steep slopes"),
    ("river_sand", "coast_sand_rocks_02", "Sandy gravelly riverbed and shoreline"),
    ("timber_oak", "medieval_wood", "Weathered oak timber for beams, door, and rafters"),
    ("bridge_planks", "brown_planks_03", "Beveled timber planks for footbridge deck"),
    ("tree_bark", "bark_brown_02", "Rough organic tree bark for trunks and branches"),
    ("roof_thatch", "reed_roof_03", "Warm golden reed thatch for Variant A lodge roof"),
    ("roof_slate", "grey_roof_tiles_02", "Weathered dark slate tiles for Variant B lodge roof"),
    ("wall_plaster", "beige_wall_001", "Warm textured lime plaster for lodge walls"),
    ("stone_masonry", "mossy_stone_wall", "Dressed mossy stone for foundation, chimney, and bridge abutments"),
]

MODELS = [
    ("boulder_01", "Sculpted mossy granite boulder"),
    ("coast_land_rocks_02", "Sculpted rugged outcrop rock cluster"),
    ("coast_land_rocks_03", "Sculpted low shoreline rock formation"),
    ("fern_02", "Sculpted multi-frond forest fern"),
    ("dead_tree_trunk", "Sculpted fallen weathered tree trunk / log"),
    ("barrel_03", "Rustic oak wooden barrel with iron hoops"),
    ("folding_wooden_stool", "Rustic wooden settlement stool"),
    ("ceramic_pot", "Rustic terracotta/ceramic settlement pot"),
]


def fetch_json(url: str) -> dict:
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=30) as resp:
        return json.loads(resp.read().decode("utf-8"))


def download_file(url: str, dest: Path) -> int:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 0:
        return dest.stat().st_size
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=60) as resp:
        data = resp.read()
    dest.write_bytes(data)
    return len(data)


def pick_format(res_dict: dict, preferred=("jpg", "png", "exr", "hdr")):
    for fmt in preferred:
        if fmt in res_dict and "url" in res_dict[fmt]:
            return fmt, res_dict[fmt]["url"]
    for fmt, val in res_dict.items():
        if isinstance(val, dict) and "url" in val:
            return fmt, val["url"]
    return None, None


def main():
    provenance = {
        "schema": "civitas3-cc0-provenance/v1",
        "license": "CC0 1.0 Universal (Public Domain Dedication)",
        "license_url": "https://polyhaven.com/license",
        "source": "PolyHaven Public API (https://api.polyhaven.com)",
        "hdris": [],
        "textures": [],
        "models": [],
    }

    total_bytes = 0

    print("=== [1/3] Downloading PolyHaven CC0 HDRIs (1K .hdr) ===")
    for alias, asset_id, role in HDRIS:
        files_data = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
        hdri_1k = files_data.get("hdri", {}).get("1k", {})
        fmt, url = pick_format(hdri_1k, preferred=("hdr", "exr"))
        if not url:
            raise RuntimeError(f"No 1k HDRI found for {asset_id}")
        dest = OUT_BASE / "hdri" / f"{alias}.{fmt}"
        size = download_file(url, dest)
        total_bytes += size
        print(f"  [OK] {alias} ({asset_id}) -> {dest.relative_to(ROOT)} ({size // 1024} KB)")
        provenance["hdris"].append({
            "alias": alias,
            "polyhaven_id": asset_id,
            "role": role,
            "resolution": "1k",
            "url": url,
            "local_path": str(dest.relative_to(ROOT)).replace("\\", "/"),
            "bytes": size,
            "license": "CC0 1.0",
        })

    print("\n=== [2/3] Downloading PolyHaven CC0 PBR Texture Sets (1K diff + nor_gl + rough) ===")
    for alias, asset_id, role in TEXTURES:
        files_data = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
        tex_dir = OUT_BASE / "textures" / alias
        maps_info = {}
        for map_key, out_name in [("Diffuse", "diff"), ("nor_gl", "nor_gl"), ("Rough", "rough")]:
            map_node = files_data.get(map_key, {})
            res_node = map_node.get("1k") or map_node.get("2k")
            if not res_node:
                # Some assets use arm or different casing; skip gracefully if missing
                print(f"  [WARN] {asset_id} missing map {map_key}")
                continue
            fmt, url = pick_format(res_node, preferred=("jpg", "png"))
            dest = tex_dir / f"{out_name}.{fmt}"
            size = download_file(url, dest)
            total_bytes += size
            maps_info[out_name] = {
                "url": url,
                "local_path": str(dest.relative_to(ROOT)).replace("\\", "/"),
                "bytes": size,
            }
        print(f"  [OK] {alias} ({asset_id}) -> {list(maps_info.keys())}")
        provenance["textures"].append({
            "alias": alias,
            "polyhaven_id": asset_id,
            "role": role,
            "resolution": "1k",
            "maps": maps_info,
            "license": "CC0 1.0",
        })

    print("\n=== [3/3] Downloading PolyHaven CC0 3D Models (1K glTF + textures) ===")
    for asset_id, role in MODELS:
        files_data = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
        gltf_node = files_data.get("gltf", {}).get("1k", {}).get("gltf", {})
        if not gltf_node or "url" not in gltf_node:
            print(f"  [WARN] No 1k gltf for {asset_id}, skipping")
            continue
        model_dir = OUT_BASE / "models" / asset_id
        main_url = gltf_node["url"]
        main_name = main_url.split("/")[-1]
        main_dest = model_dir / main_name
        model_bytes = download_file(main_url, main_dest)
        included = []
        for rel_path, inc_info in gltf_node.get("include", {}).items():
            inc_url = inc_info["url"]
            inc_dest = model_dir / rel_path
            sz = download_file(inc_url, inc_dest)
            model_bytes += sz
            included.append(rel_path)
        total_bytes += model_bytes
        print(f"  [OK] {asset_id} -> {main_dest.relative_to(ROOT)} (+{len(included)} files, {model_bytes // 1024} KB)")
        provenance["models"].append({
            "polyhaven_id": asset_id,
            "role": role,
            "resolution": "1k",
            "url": main_url,
            "local_path": str(main_dest.relative_to(ROOT)).replace("\\", "/"),
            "included_files": len(included),
            "bytes": model_bytes,
            "license": "CC0 1.0",
        })

    provenance["total_bytes"] = total_bytes
    PROVENANCE_PATH.write_text(json.dumps(provenance, indent=2), encoding="utf-8")
    print(f"\nDone! Total downloaded: {total_bytes / (1024 * 1024):.2f} MB")
    print(f"Provenance written to: {PROVENANCE_PATH}")


if __name__ == "__main__":
    main()
