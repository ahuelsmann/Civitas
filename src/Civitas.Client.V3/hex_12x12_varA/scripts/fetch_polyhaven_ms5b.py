#!/usr/bin/env python3
"""
Download real PolyHaven CC0 1.0 photogrammetry 3D scans (1K glTF + textures)
for Civitas 3 Micro-Sprint #5B.
"""
import json
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC_DIR = ROOT / "godot" / "assets" / "meshes" / "polyhaven_src"
PROVENANCE_PATH = ROOT / "polyhaven-ms5b-provenance.json"
HEADERS = {"User-Agent": "Civitas3-MS5B/1.0 (+https://github.com/ahuelsmann/Civitas)"}

ASSETS = [
    ("coastal_cliff_01", "Photogrammetry jagged coastal rock cliff formation 01"),
    ("coastal_cliff_02", "Photogrammetry jagged coastal rock cliff formation 02"),
    ("coastal_cliff_04", "Photogrammetry jagged coastal rock cliff formation 04"),
    ("coast_rocks_01", "Photogrammetry craggy rock outcrop 01"),
    ("coast_rocks_02", "Photogrammetry craggy rock outcrop 02"),
    ("namaqualand_boulder_02", "Photogrammetry granite boulder for Gold Ore hero base"),
    ("fir_tree_01", "Photogrammetry alpine conifer fir tree"),
    ("island_tree_01", "Photogrammetry coastal/island broadleaf tree"),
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
    with urllib.request.urlopen(req, timeout=90) as resp:
        data = resp.read()
    dest.write_bytes(data)
    return len(data)


def main():
    provenance = {
        "schema": "civitas3-ms5b-cc0-provenance/v1",
        "license": "CC0 1.0 Universal (Public Domain Dedication)",
        "source": "https://api.polyhaven.com",
        "models": [],
    }
    total_bytes = 0
    for asset_id, role in ASSETS:
        print(f"Fetching metadata for {asset_id}...")
        try:
            files_data = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
        except Exception as e:
            print(f"  [ERROR] Failed to fetch {asset_id}: {e}")
            continue

        gltf_root = files_data.get("gltf", {})
        res_used = None
        gltf_node = None
        for res in ("1k", "2k"):
            node = gltf_root.get(res, {}).get("gltf", {})
            if node and "url" in node:
                res_used = res
                gltf_node = node
                break
        if not gltf_node:
            print(f"  [WARN] No 1k/2k gltf found for {asset_id}")
            continue

        model_dir = SRC_DIR / asset_id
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
        print(f"  [OK] {asset_id} ({res_used}) -> {main_name} (+{len(included)} files, {model_bytes // 1024} KB)")
        provenance["models"].append({
            "polyhaven_id": asset_id,
            "role": role,
            "resolution": res_used,
            "url": main_url,
            "src_gltf": str(main_dest.relative_to(ROOT)).replace("\\", "/"),
            "included_files": included,
            "bytes": model_bytes,
            "license": "CC0 1.0",
        })

    provenance["total_bytes"] = total_bytes
    PROVENANCE_PATH.write_text(json.dumps(provenance, indent=2), encoding="utf-8")
    print(f"\nAll done! Total downloaded: {total_bytes / (1024 * 1024):.2f} MB")


if __name__ == "__main__":
    main()
