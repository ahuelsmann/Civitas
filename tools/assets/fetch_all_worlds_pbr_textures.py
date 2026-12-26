#!/usr/bin/env python3
"""
Wave 2 — High-Detail 1024x1024 Poly Haven CC0 1.0 Photogrammetry PBR Terrain Texture Fetcher
for ALL Civitas Worlds (Earth, Mars, Moon & Exoplanets).

Downloads real seamless 1K photogrammetry PBR materials from Poly Haven's public API
(https://api.polyhaven.com/files/<id>, 100% CC0 1.0 Universal Public Domain, zero login)
and packs them into crisp 1024x1024 WebP maps under src/Civitas.Client/assets/textures/biomes/:
  - <slug>_albedo.webp  (normalized, contrast-balanced sRGB albedo)
  - <slug>_normal.webp  (boosted, renormalized OpenGL tangent-space normal map)
  - <slug>_props.webp   (R = calibrated roughness, G = sparkle/emissive mask, B = ambient occlusion)
"""

from __future__ import annotations

import json
import os
import tempfile
import urllib.request
from dataclasses import dataclass
from pathlib import Path
import numpy as np
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parents[2]
BIOME_OUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "textures" / "biomes"
CACHE_DIR = Path(os.environ.get("TEMP", "/tmp")) / "civitas_polyhaven_1k_cache"
TARGET_SIZE = 1024
UA_HEADERS = {"User-Agent": "CivitasAssetPipeline/2.0 (+https://github.com/ahuelsmann/Civitas)"}


@dataclass(frozen=True)
class PolyHavenBiomeSpec:
    layer_index: int
    layer_name: str
    asset_id: str
    rough_range: tuple[float, float]
    albedo_mean_target: float = 0.54
    albedo_contrast: float = 1.24
    normal_boost: float = 1.35
    sparkle_mode: str = "none"  # "none" | "quartz" | "ice" | "lava" | "crystal" | "bio"
    worlds_usage: str = ""


# All 12 planetary biome layers (order matches PbrTerrainTextureFactory.LayerFileSlugs & BiomePbrLayer enum).
BIOME_SPECS: list[PolyHavenBiomeSpec] = [
    PolyHavenBiomeSpec(
        0, "grassland", "forest_ground_04",
        rough_range=(0.64, 0.90), albedo_mean_target=0.55, albedo_contrast=1.26, normal_boost=1.35,
        worlds_usage="Earth lush/nordic grassland, moss & temperate meadows",
    ),
    PolyHavenBiomeSpec(
        1, "plains", "dirt_aerial_02",
        rough_range=(0.72, 0.94), albedo_mean_target=0.56, albedo_contrast=1.24, normal_boost=1.32,
        worlds_usage="Earth plains, steppe, savanna & worn paths",
    ),
    PolyHavenBiomeSpec(
        2, "desert", "aerial_sand",
        rough_range=(0.74, 0.95), albedo_mean_target=0.58, albedo_contrast=1.30, normal_boost=1.42,
        sparkle_mode="quartz",
        worlds_usage="Earth & Mars desert sand dunes, beaches & arid basins",
    ),
    PolyHavenBiomeSpec(
        3, "jungle_floor", "brown_mud_leaves_01",
        rough_range=(0.46, 0.84), albedo_mean_target=0.52, albedo_contrast=1.28, normal_boost=1.38,
        worlds_usage="Earth forest floor, boreal woodland, marsh & tropical jungle undergrowth",
    ),
    PolyHavenBiomeSpec(
        4, "snow_ice", "snow_02",
        rough_range=(0.20, 0.64), albedo_mean_target=0.64, albedo_contrast=1.24, normal_boost=1.36,
        sparkle_mode="ice",
        worlds_usage="Earth tundra/alpine snow, glaciers, CryoWorld & IceMoon",
    ),
    PolyHavenBiomeSpec(
        5, "rocky", "rock_face_03",
        rough_range=(0.54, 0.90), albedo_mean_target=0.54, albedo_contrast=1.32, normal_boost=1.48,
        worlds_usage="Earth/Mars/Moon/Exoplanet cliffs, hills, mountain slopes & canyon walls",
    ),
    PolyHavenBiomeSpec(
        6, "mars_regolith", "red_laterite_soil_stones",
        rough_range=(0.72, 0.95), albedo_mean_target=0.55, albedo_contrast=1.26, normal_boost=1.40,
        worlds_usage="Mars iron-oxide laterite regolith plains & stony basins (isotropic, zero zebra stripes)",
    ),
    PolyHavenBiomeSpec(
        7, "lunar_regolith", "gravel_floor_04",
        rough_range=(0.80, 0.97), albedo_mean_target=0.54, albedo_contrast=1.26, normal_boost=1.42,
        worlds_usage="Moon & rocky airless moons cratered highland dust & coarse regolith",
    ),
    PolyHavenBiomeSpec(
        8, "lunar_mare", "dark_rock",
        rough_range=(0.58, 0.88), albedo_mean_target=0.50, albedo_contrast=1.32, normal_boost=1.45,
        worlds_usage="Moon dark basaltic maria & ancient lava floodplains",
    ),
    PolyHavenBiomeSpec(
        9, "volcanic_lava", "dark_rock_02",
        rough_range=(0.42, 0.90), albedo_mean_target=0.50, albedo_contrast=1.36, normal_boost=1.55,
        sparkle_mode="lava",
        worlds_usage="Volcanic/LavaWorld & VolcanicMoon fractured basalt crust with glowing magma fissures",
    ),
    PolyHavenBiomeSpec(
        10, "crystal_terrain", "marble_cliff_02",
        rough_range=(0.18, 0.56), albedo_mean_target=0.58, albedo_contrast=1.38, normal_boost=1.55,
        sparkle_mode="crystal",
        worlds_usage="CrystalWorld faceted mineral & crystalline cliff formations",
    ),
    PolyHavenBiomeSpec(
        11, "bio_alien_floor", "coral_ground_02",
        rough_range=(0.34, 0.76), albedo_mean_target=0.56, albedo_contrast=1.32, normal_boost=1.45,
        sparkle_mode="bio",
        worlds_usage="BioAlienWorld organic porous coral ground with bioluminescent ridge pores",
    ),
]


def _validate_image(path: Path) -> bool:
    try:
        with Image.open(path) as img:
            img.load()
        return True
    except Exception:
        return False


def _download_bytes(url: str, dest: Path) -> Path:
    if dest.is_file() and dest.stat().st_size > 0 and _validate_image(dest):
        return dest
    dest.parent.mkdir(parents=True, exist_ok=True)
    req = urllib.request.Request(url, headers=UA_HEADERS)
    with urllib.request.urlopen(req, timeout=90) as resp:
        data = resp.read()
        expected = resp.headers.get("Content-Length")
        if expected is not None and int(expected) != len(data):
            raise RuntimeError(f"Truncated download from {url}: got {len(data)} of {expected}")
    tmp_path: Path | None = None
    try:
        with tempfile.NamedTemporaryFile(dir=dest.parent, prefix=f".{dest.name}.", suffix=".tmp", delete=False) as tf:
            tmp_path = Path(tf.name)
            tf.write(data)
        tmp_path.replace(dest)
    except Exception:
        if tmp_path is not None:
            tmp_path.unlink(missing_ok=True)
        raise
    if not _validate_image(dest):
        dest.unlink(missing_ok=True)
        raise RuntimeError(f"Downloaded image failed validation: {dest}")
    return dest


def fetch_polyhaven_1k_maps(asset_id: str) -> dict[str, Path]:
    asset_dir = CACHE_DIR / asset_id
    asset_dir.mkdir(parents=True, exist_ok=True)
    meta_path = asset_dir / "files.json"

    if meta_path.is_file() and meta_path.stat().st_size > 0:
        files_json = json.loads(meta_path.read_text(encoding="utf-8"))
    else:
        req = urllib.request.Request(f"https://api.polyhaven.com/files/{asset_id}", headers=UA_HEADERS)
        with urllib.request.urlopen(req, timeout=30) as resp:
            meta_bytes = resp.read()
        files_json = json.loads(meta_bytes.decode("utf-8"))
        meta_path.write_bytes(meta_bytes)

    out: dict[str, Path] = {}
    for key in ("Diffuse", "nor_gl", "Rough", "AO", "arm"):
        entry = files_json.get(key)
        if not isinstance(entry, dict):
            continue
        res_dict = entry.get("1k")
        if not isinstance(res_dict, dict):
            continue
        # Prefer PNG for lossless normal/roughness/AO input, fallback to JPG.
        fmt = "png" if "png" in res_dict else ("jpg" if "jpg" in res_dict else None)
        if fmt is None:
            continue
        info = res_dict.get(fmt)
        if not isinstance(info, dict) or not isinstance(info.get("url"), str):
            continue
        target = asset_dir / f"{asset_id}_{key}_1k.{fmt}"
        out[key] = _download_bytes(info["url"], target)

    if "Diffuse" not in out or "nor_gl" not in out:
        raise RuntimeError(f"Poly Haven asset '{asset_id}' missing required 1K Diffuse or nor_gl map.")
    return out


def load_resized_rgb(path: Path, size: int) -> np.ndarray:
    with Image.open(path) as img:
        rgb = img.convert("RGB")
        if rgb.size != (size, size):
            rgb = rgb.resize((size, size), Image.Resampling.LANCZOS)
        return np.asarray(rgb, dtype=np.float32) / 255.0


def load_resized_gray(path: Path, size: int) -> np.ndarray:
    with Image.open(path) as img:
        if img.mode.startswith("I;16") or img.mode == "I":
            arr = np.asarray(img, dtype=np.float32)
            max_val = 65535.0 if float(np.max(arr)) > 255.0 else 255.0
            norm_u8 = np.clip(np.rint((arr / max_val) * 255.0), 0, 255).astype(np.uint8)
            gray = Image.fromarray(norm_u8, mode="L")
        else:
            gray = img.convert("L")
        if gray.size != (size, size):
            gray = gray.resize((size, size), Image.Resampling.LANCZOS)
        return np.asarray(gray, dtype=np.float32) / 255.0


def normalize_and_contrast_albedo(arr: np.ndarray, target_mean: float, contrast: float) -> np.ndarray:
    luma = 0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]
    mean_luma = max(float(np.mean(luma)), 0.08)
    scaled = arr * (target_mean / mean_luma)
    centered = target_mean + (scaled - target_mean) * contrast
    return np.clip(centered, 0.04, 0.96)


def boost_and_renormalize_normal(arr: np.ndarray, boost: float) -> np.ndarray:
    n = (arr * 2.0) - 1.0
    n[..., 0] *= boost
    n[..., 1] *= boost
    n[..., 2] = np.maximum(n[..., 2], 0.20)
    length = np.sqrt(np.sum(n * n, axis=-1, keepdims=True))
    n = n / np.maximum(length, 1e-5)
    return np.clip((n * 0.5) + 0.5, 0.0, 1.0)


def save_webp_atomic(arr: np.ndarray, dest: Path, quality: int = 90) -> int:
    dest.parent.mkdir(parents=True, exist_ok=True)
    u8 = np.clip(np.rint(arr * 255.0), 0, 255).astype(np.uint8)
    img = Image.fromarray(u8, mode="RGB")
    tmp_path: Path | None = None
    try:
        with tempfile.NamedTemporaryFile(dir=dest.parent, prefix=f".{dest.name}.", suffix=".webp", delete=False) as tf:
            tmp_path = Path(tf.name)
            img.save(tf, format="WEBP", lossless=False, quality=quality, method=6)
        tmp_path.replace(dest)
    except Exception:
        if tmp_path is not None:
            tmp_path.unlink(missing_ok=True)
        raise
    return dest.stat().st_size


def process_biome(spec: PolyHavenBiomeSpec) -> tuple[int, int, int]:
    maps = fetch_polyhaven_1k_maps(spec.asset_id)
    albedo = normalize_and_contrast_albedo(
        load_resized_rgb(maps["Diffuse"], TARGET_SIZE),
        spec.albedo_mean_target,
        spec.albedo_contrast,
    )
    normal = boost_and_renormalize_normal(load_resized_rgb(maps["nor_gl"], TARGET_SIZE), spec.normal_boost)

    arm_rgb = load_resized_rgb(maps["arm"], TARGET_SIZE) if "arm" in maps else None

    if "Rough" in maps:
        rough_raw = load_resized_gray(maps["Rough"], TARGET_SIZE)
    elif arm_rgb is not None:
        rough_raw = arm_rgb[..., 1]
    else:
        rough_raw = None

    if rough_raw is not None:
        r_min, r_max = float(np.percentile(rough_raw, 5)), float(np.percentile(rough_raw, 95))
        span = max(r_max - r_min, 0.05)
        rough_norm = np.clip((rough_raw - r_min) / span, 0.0, 1.0)
        rough = spec.rough_range[0] + rough_norm * (spec.rough_range[1] - spec.rough_range[0])
    else:
        rough = np.full((TARGET_SIZE, TARGET_SIZE), sum(spec.rough_range) * 0.5, dtype=np.float32)

    if "AO" in maps:
        ao = np.clip(load_resized_gray(maps["AO"], TARGET_SIZE), 0.30, 1.0)
    elif arm_rgb is not None:
        ao = np.clip(arm_rgb[..., 0], 0.30, 1.0)
    else:
        luma = 0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2]
        ao = np.clip(0.55 + luma * 0.65, 0.35, 1.0)

    sparkle = np.zeros((TARGET_SIZE, TARGET_SIZE), dtype=np.float32)
    luma = 0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2]
    tilt = np.sqrt(((normal[..., 0] * 2.0 - 1.0) ** 2) + ((normal[..., 1] * 2.0 - 1.0) ** 2))

    if spec.sparkle_mode == "lava":
        # Derive glowing magma fissures from the deepest AO crevices & dark fractured rock seams.
        crevice = np.clip((0.52 - ao) * 3.8, 0.0, 1.0) * np.clip((0.52 - luma) * 3.0, 0.0, 1.0)
        sparkle = np.clip(crevice * 1.65, 0.0, 1.0)
        # Keep cooled basalt crust dark and warm up fissure edges.
        magma_tint = np.stack([np.ones_like(sparkle), np.full_like(sparkle, 0.36), np.full_like(sparkle, 0.06)], axis=-1)
        albedo = np.clip(albedo * (1.0 - sparkle[..., None] * 0.45) + magma_tint * (sparkle[..., None] * 0.55), 0.04, 0.96)
    elif spec.sparkle_mode == "crystal":
        facet_gleam = np.clip((tilt - 0.26) * 1.9, 0.0, 1.0)
        sparkle = np.clip(np.maximum(facet_gleam, np.clip((luma - 0.62) * 2.4, 0.0, 1.0)), 0.0, 1.0)
    elif spec.sparkle_mode == "bio":
        sparkle = np.clip((luma - 0.56) * 2.6, 0.0, 1.0) * ao
    elif spec.sparkle_mode == "quartz":
        rng = np.random.default_rng(1337)
        mask = rng.random((TARGET_SIZE, TARGET_SIZE)) > 0.972
        sparkle[mask] = rng.uniform(0.50, 1.0, size=int(np.sum(mask)))
    elif spec.sparkle_mode == "ice":
        rng = np.random.default_rng(4242)
        glints = rng.random((TARGET_SIZE, TARGET_SIZE)) > 0.966
        sparkle = np.clip(tilt * 0.50, 0.0, 0.62)
        sparkle[glints] = 1.0

    props = np.stack([rough, sparkle, ao], axis=-1)

    sz_a = save_webp_atomic(albedo, BIOME_OUT_DIR / f"{spec.layer_name}_albedo.webp", quality=88)
    sz_n = save_webp_atomic(normal, BIOME_OUT_DIR / f"{spec.layer_name}_normal.webp", quality=94)
    sz_p = save_webp_atomic(props, BIOME_OUT_DIR / f"{spec.layer_name}_props.webp", quality=90)
    print(
        f"[{spec.layer_index:02d}] {spec.layer_name:16s} <- polyhaven:{spec.asset_id:26s} "
        f"| 1024x1024 WebP: albedo={sz_a/1024:6.1f}KB normal={sz_n/1024:6.1f}KB props={sz_p/1024:6.1f}KB"
    )
    return sz_a, sz_n, sz_p


def main() -> None:
    BIOME_OUT_DIR.mkdir(parents=True, exist_ok=True)
    total_bytes = 0
    for spec in BIOME_SPECS:
        sz_a, sz_n, sz_p = process_biome(spec)
        total_bytes += sz_a + sz_n + sz_p
    print(
        f"\nDone! Upgraded all {len(BIOME_SPECS)} biome PBR sets to {TARGET_SIZE}x{TARGET_SIZE} Poly Haven CC0 1.0 WebP.\n"
        f"Total biome texture footprint: {total_bytes / (1024 * 1024):.2f} MB across {len(BIOME_SPECS) * 3} files."
    )


if __name__ == "__main__":
    main()
