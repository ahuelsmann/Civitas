#!/usr/bin/env python3
"""
CC0 1.0 Public Domain PBR Texture Fetcher & Optimizer for Civitas (#72).

Downloads real seamless 1K PBR materials from AmbientCG (CC0 1.0) and Poly Haven (CC0 1.0),
optimizes them into 512x512 seamless WebP maps (Albedo, NormalGL, and packed Props R=Roughness,
G=Sparkle/EmissiveMask, B=AO) under src/Civitas.Client/assets/textures/biomes/, and caches
512x512 unit material textures in %TEMP%/civitas_cc0_cache/unit_pbr/ for GLB embedding.
"""

from __future__ import annotations

from contextlib import contextmanager
import errno
import json
import os
import shutil
import tempfile
import time
import urllib.request
import zipfile
import zlib
from dataclasses import dataclass
from pathlib import Path
import numpy as np
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parents[2]
BIOME_OUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "textures" / "biomes"
PROP_OUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "textures" / "props"
CACHE_DIR = Path(os.environ.get("TEMP", "/tmp")) / "civitas_cc0_cache"
UNIT_CACHE_DIR = CACHE_DIR / "unit_pbr"
TARGET_SIZE = 512
PROP_TEX_SIZE = 512
UNIT_TEX_SIZE = 256
UA_HEADERS = {"User-Agent": "CivitasAssetPipeline/1.0 (+https://github.com/ahuelsmann/Civitas)"}


@dataclass(frozen=True)
class BiomeAssetSpec:
    layer_name: str
    source_kind: str  # "acg" | "ph"
    asset_id: str
    rough_range: tuple[float, float]
    albedo_mean_target: float = 0.54
    albedo_contrast: float = 1.28
    normal_boost: float = 1.30
    sparkle_mode: str = "none"  # "none" | "quartz" | "ice" | "lava" | "crystal" | "bio"
    secondary_acg_id: str | None = None


BIOME_SPECS: list[BiomeAssetSpec] = [
    BiomeAssetSpec("grassland", "acg", "Grass004", rough_range=(0.66, 0.90), albedo_mean_target=0.55, albedo_contrast=1.35, normal_boost=1.40),
    BiomeAssetSpec("plains", "acg", "Ground054", rough_range=(0.74, 0.94), albedo_mean_target=0.56, albedo_contrast=1.30, normal_boost=1.35),
    BiomeAssetSpec("desert", "ph", "aerial_sand", rough_range=(0.76, 0.95), albedo_mean_target=0.58, albedo_contrast=1.42, normal_boost=1.55, sparkle_mode="quartz"),
    BiomeAssetSpec("jungle_floor", "ph", "forrest_ground_01", rough_range=(0.48, 0.84), albedo_mean_target=0.52, albedo_contrast=1.38, normal_boost=1.45),
    BiomeAssetSpec("snow_ice", "acg", "Ice003", rough_range=(0.18, 0.64), albedo_mean_target=0.64, albedo_contrast=1.36, normal_boost=1.50, sparkle_mode="ice"),
    BiomeAssetSpec("rocky", "acg", "Rock051", rough_range=(0.52, 0.90), albedo_mean_target=0.54, albedo_contrast=1.42, normal_boost=1.60),
    BiomeAssetSpec("mars_regolith", "acg", "Rock061", rough_range=(0.72, 0.95), albedo_mean_target=0.55, albedo_contrast=1.36, normal_boost=1.45),
    BiomeAssetSpec("lunar_regolith", "acg", "Gravel043", rough_range=(0.80, 0.97), albedo_mean_target=0.54, albedo_contrast=1.35, normal_boost=1.45),
    BiomeAssetSpec("lunar_mare", "acg", "Rock035", rough_range=(0.58, 0.88), albedo_mean_target=0.50, albedo_contrast=1.42, normal_boost=1.55),
    BiomeAssetSpec("volcanic_lava", "acg", "Lava004", rough_range=(0.40, 0.90), albedo_mean_target=0.52, albedo_contrast=1.45, normal_boost=1.65, sparkle_mode="lava"),
    BiomeAssetSpec("crystal_terrain", "acg", "Onyx006", rough_range=(0.16, 0.56), albedo_mean_target=0.58, albedo_contrast=1.50, normal_boost=1.70, sparkle_mode="crystal", secondary_acg_id="Ice002"),
    BiomeAssetSpec("bio_alien_floor", "ph", "coral_ground_02", rough_range=(0.32, 0.76), albedo_mean_target=0.56, albedo_contrast=1.42, normal_boost=1.55, sparkle_mode="bio"),
]

UNIT_ACG_SPECS: dict[str, str] = {
    "wood": "Wood099",
    "fabric": "Fabric086",
    "metal": "Metal049A",
    "brass": "Metal055A",
    "stone": "Rock058",
    "roof": "RoofingTiles013A",
    "bark": "Bark012",
    "moss": "Moss002",
}


@dataclass(frozen=True)
class PropAssetSpec:
    layer_name: str
    source_kind: str  # "acg" | "ph"
    asset_id: str
    rough_range: tuple[float, float]
    albedo_mean_target: float = 0.72
    albedo_contrast: float = 1.32
    normal_boost: float = 1.45
    desaturate: float = 0.0  # 0.0 = keep full color, 0.65 = preserve micro-variation while letting vertex/tint color lead


# 9 Stone Age & Antiquity 3D prop PBR material layers (order matches PropPbrLayer enum in C#).
PROP_SPECS: list[PropAssetSpec] = [
    PropAssetSpec("granite_rock", "acg", "Rock051", rough_range=(0.58, 0.92), albedo_mean_target=0.72, albedo_contrast=1.38, normal_boost=1.55, desaturate=0.35),
    PropAssetSpec("red_sandstone", "ph", "rock_boulder_cracked", rough_range=(0.64, 0.94), albedo_mean_target=0.72, albedo_contrast=1.40, normal_boost=1.60, desaturate=0.10),
    PropAssetSpec("tree_bark", "acg", "Bark012", rough_range=(0.72, 0.96), albedo_mean_target=0.70, albedo_contrast=1.35, normal_boost=1.55, desaturate=0.20),
    PropAssetSpec("lush_foliage", "acg", "Moss002", rough_range=(0.56, 0.88), albedo_mean_target=0.74, albedo_contrast=1.34, normal_boost=1.40, desaturate=0.55),
    PropAssetSpec("thatch_straw", "acg", "ThatchedRoof001A", rough_range=(0.72, 0.96), albedo_mean_target=0.72, albedo_contrast=1.36, normal_boost=1.50, desaturate=0.15),
    PropAssetSpec("weathered_wood", "acg", "Wood099", rough_range=(0.62, 0.92), albedo_mean_target=0.72, albedo_contrast=1.32, normal_boost=1.45, desaturate=0.20),
    PropAssetSpec("antique_limestone", "ph", "medieval_blocks_02", rough_range=(0.60, 0.92), albedo_mean_target=0.74, albedo_contrast=1.36, normal_boost=1.55, desaturate=0.25),
    PropAssetSpec("mossy_boulder", "ph", "mossy_rock", rough_range=(0.56, 0.92), albedo_mean_target=0.72, albedo_contrast=1.38, normal_boost=1.55, desaturate=0.15),
    PropAssetSpec("fertile_soil", "acg", "Ground054", rough_range=(0.74, 0.95), albedo_mean_target=0.70, albedo_contrast=1.32, normal_boost=1.45, desaturate=0.20),
]


def _validate_image_file(path: Path) -> bool:
    try:
        with Image.open(path) as img:
            img.load()
        return True
    except Exception:
        return False


def _acg_maps_valid(folder: Path) -> bool:
    found_maps = {
        suffix: find_acg_map(folder, suffix)
        for suffix in ("Color", "NormalGL", "Roughness", "AmbientOcclusion", "Emission")
    }
    if found_maps["Color"] is None or found_maps["NormalGL"] is None:
        return False
    return all(path is None or _validate_image_file(path) for path in found_maps.values())


def _extract_ph_entries(files_json: object) -> list[tuple[str, str, str]]:
    if not isinstance(files_json, dict):
        return []
    entries: list[tuple[str, str, str]] = []
    for key in ("Diffuse", "nor_gl", "Rough", "AO"):
        entry = files_json.get(key)
        if not isinstance(entry, dict):
            continue
        fmt_dict = entry.get("1k")
        if not isinstance(fmt_dict, dict):
            continue
        fmt = "png" if "png" in fmt_dict else "jpg"
        info = fmt_dict.get(fmt)
        if isinstance(info, dict) and isinstance(info.get("url"), str):
            entries.append((key, fmt, info["url"]))
    return entries


def _ph_maps_from_folder(folder: Path) -> dict[str, Path] | None:
    meta_path = folder / "files.json"
    if not (folder / ".complete").exists() or not meta_path.is_file():
        return None
    try:
        files_json = json.loads(meta_path.read_text(encoding="utf-8"))
        out: dict[str, Path] = {}
        for key, fmt, _ in _extract_ph_entries(files_json):
            target = folder / f"{folder.name}_{key}_1k.{fmt}"
            if not target.is_file() or not _validate_image_file(target):
                return None
            out[key] = target
    except (OSError, ValueError, TypeError, KeyError):
        return None
    if "Diffuse" not in out or "nor_gl" not in out:
        return None
    return out


@contextmanager
def _asset_cache_lock(lock_path: Path, timeout_seconds: float = 180.0):
    lock_path.parent.mkdir(parents=True, exist_ok=True)
    with open(lock_path, "a+b") as lock_file:
        if os.name == "nt":
            import msvcrt
            deadline = time.monotonic() + timeout_seconds
            while True:
                lock_file.seek(0)
                try:
                    msvcrt.locking(lock_file.fileno(), msvcrt.LK_NBLCK, 1)
                    break
                except OSError as exc:
                    if exc.errno not in (errno.EACCES, errno.EDEADLK, errno.EAGAIN) or time.monotonic() >= deadline:
                        raise
                    time.sleep(0.25)
            try:
                yield
            finally:
                lock_file.seek(0)
                msvcrt.locking(lock_file.fileno(), msvcrt.LK_UNLCK, 1)
        else:
            import fcntl
            fcntl.flock(lock_file.fileno(), fcntl.LOCK_EX)
            try:
                yield
            finally:
                fcntl.flock(lock_file.fileno(), fcntl.LOCK_UN)


def _promote_staged_dir(tmp_dir: Path, target_dir: Path, is_valid_fn) -> None:
    """Replaces target_dir with tmp_dir while the caller holds the per-asset lock."""
    if is_valid_fn(target_dir):
        shutil.rmtree(tmp_dir, ignore_errors=True)
        return
    if target_dir.exists():
        stale_dir = Path(tempfile.mkdtemp(dir=target_dir.parent, prefix=f".stale_{target_dir.name}."))
        shutil.rmtree(stale_dir, ignore_errors=True)
        try:
            target_dir.rename(stale_dir)
        finally:
            if stale_dir.exists():
                shutil.rmtree(stale_dir, ignore_errors=True)
    tmp_dir.replace(target_dir)


def download_bytes(url: str, dest: Path, force: bool = False) -> Path:
    if not force:
        try:
            if dest.stat().st_size > 0:
                return dest
        except FileNotFoundError:
            pass
    dest.parent.mkdir(parents=True, exist_ok=True)
    req = urllib.request.Request(url, headers=UA_HEADERS)
    with urllib.request.urlopen(req, timeout=90) as resp:
        data = resp.read()
        expected_len = resp.headers.get("Content-Length")
        if expected_len is not None and int(expected_len) != len(data):
            raise RuntimeError(f"Truncated download from {url}: got {len(data)} of {expected_len} bytes")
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
    return dest


def _is_acg_dir_ready(folder: Path) -> bool:
    try:
        return (folder / ".complete").exists() and _acg_maps_valid(folder)
    except FileNotFoundError:
        return False


def ensure_acg_extracted(asset_id: str) -> Path:
    extract_dir = CACHE_DIR / "acg" / asset_id
    lock_path = extract_dir.parent / f".{asset_id}.lock"
    zip_path = CACHE_DIR / "zips" / f"{asset_id}_1K-JPG.zip"
    zip_url = f"https://ambientcg.com/get?file={asset_id}_1K-JPG.zip"

    with _asset_cache_lock(lock_path):
        if _is_acg_dir_ready(extract_dir):
            return extract_dir
        extract_dir.parent.mkdir(parents=True, exist_ok=True)
        download_bytes(zip_url, zip_path)
        zip_ok = False
        try:
            with zipfile.ZipFile(zip_path) as zf:
                zip_ok = zf.testzip() is None
        except (zipfile.BadZipFile, zlib.error, EOFError):
            zip_ok = False
        if not zip_ok:
            zip_path.unlink(missing_ok=True)
            download_bytes(zip_url, zip_path, force=True)

        tmp_dir = Path(tempfile.mkdtemp(dir=extract_dir.parent, prefix=f".{asset_id}."))
        try:
            try:
                with zipfile.ZipFile(zip_path) as zf:
                    if zf.testzip() is not None:
                        raise zipfile.BadZipFile("Corrupt zip entry")
                    zf.extractall(tmp_dir)
            except (zipfile.BadZipFile, zlib.error, EOFError):
                zip_path.unlink(missing_ok=True)
                raise
            if not _acg_maps_valid(tmp_dir):
                zip_path.unlink(missing_ok=True)
                raise RuntimeError(f"AmbientCG archive for {asset_id} has missing or corrupt maps.")
            (tmp_dir / ".complete").write_text("ok", encoding="utf-8")
            _promote_staged_dir(tmp_dir, extract_dir, _is_acg_dir_ready)
        except Exception:
            if tmp_dir.exists():
                shutil.rmtree(tmp_dir, ignore_errors=True)
            raise
    return extract_dir


def ensure_ph_maps(asset_id: str) -> dict[str, Path]:
    ph_dir = CACHE_DIR / "ph" / asset_id
    lock_path = ph_dir.parent / f".{asset_id}.lock"
    with _asset_cache_lock(lock_path):
        cached = _ph_maps_from_folder(ph_dir)
        if cached is not None:
            return cached
        ph_dir.parent.mkdir(parents=True, exist_ok=True)

        tmp_dir = Path(tempfile.mkdtemp(dir=ph_dir.parent, prefix=f".{asset_id}."))
        try:
            req = urllib.request.Request(f"https://api.polyhaven.com/files/{asset_id}", headers=UA_HEADERS)
            with urllib.request.urlopen(req, timeout=30) as resp:
                meta_bytes = resp.read()
            files_json = json.loads(meta_bytes.decode("utf-8"))
            if not isinstance(files_json, dict):
                raise RuntimeError(f"Poly Haven {asset_id} metadata is not a JSON object.")
            out: dict[str, Path] = {}
            for key, fmt, url in _extract_ph_entries(files_json):
                target = tmp_dir / f"{asset_id}_{key}_1k.{fmt}"
                download_bytes(url, target, force=True)
                if not _validate_image_file(target):
                    raise RuntimeError(f"Poly Haven {asset_id} {key} image failed validation.")
                out[key] = target
            if "Diffuse" not in out or "nor_gl" not in out:
                raise RuntimeError(f"Poly Haven {asset_id} metadata is missing Diffuse or nor_gl map.")
            (tmp_dir / "files.json").write_bytes(meta_bytes)
            (tmp_dir / ".complete").write_text("ok", encoding="utf-8")
            _promote_staged_dir(tmp_dir, ph_dir, lambda d: _ph_maps_from_folder(d) is not None)
            resolved = _ph_maps_from_folder(ph_dir)
            if resolved is None:
                raise RuntimeError(f"Poly Haven {asset_id} cache directory failed final validation.")
            return resolved
        except Exception:
            if tmp_dir.exists():
                shutil.rmtree(tmp_dir, ignore_errors=True)
            raise


def find_acg_map(folder: Path, suffix: str) -> Path | None:
    try:
        entries = list(folder.iterdir())
    except FileNotFoundError:
        return None
    for p in entries:
        if p.is_file() and p.name.endswith(f"_{suffix}.jpg"):
            return p
        if p.is_file() and p.name.endswith(f"_{suffix}.png"):
            return p
    return None


def load_resized_rgb(path: Path, size: int) -> np.ndarray:
    with Image.open(path) as img:
        rgb = img.convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
        return np.asarray(rgb, dtype=np.float32) / 255.0


def load_resized_gray(path: Path, size: int) -> np.ndarray:
    with Image.open(path) as img:
        gray = img.convert("L").resize((size, size), Image.Resampling.LANCZOS)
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
    n[..., 2] = np.maximum(n[..., 2], 0.18)
    length = np.sqrt(np.sum(n * n, axis=-1, keepdims=True))
    n = n / np.maximum(length, 1e-5)
    return np.clip((n * 0.5) + 0.5, 0.0, 1.0)


def _save_image_atomically(img: Image.Image, dest: Path, **save_kwargs) -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp_path: Path | None = None
    try:
        with tempfile.NamedTemporaryFile(dir=dest.parent, prefix=f".{dest.name}.", suffix=dest.suffix, delete=False) as tf:
            tmp_path = Path(tf.name)
            img.save(tf, **save_kwargs)
        tmp_path.replace(dest)
    except Exception:
        if tmp_path is not None:
            tmp_path.unlink(missing_ok=True)
        raise


def save_webp(arr: np.ndarray, path: Path, lossless: bool = False, quality: int = 92) -> None:
    u8 = np.clip(np.rint(arr * 255.0), 0, 255).astype(np.uint8)
    img = Image.fromarray(u8, mode="RGB")
    _save_image_atomically(img, path, format="WEBP", lossless=lossless, quality=quality, method=6)


def process_biome(spec: BiomeAssetSpec) -> None:
    if spec.source_kind == "acg":
        folder = ensure_acg_extracted(spec.asset_id)
        color_p = find_acg_map(folder, "Color")
        normal_p = find_acg_map(folder, "NormalGL")
        rough_p = find_acg_map(folder, "Roughness")
        ao_p = find_acg_map(folder, "AmbientOcclusion")
        emissive_p = find_acg_map(folder, "Emission")
    else:
        maps = ensure_ph_maps(spec.asset_id)
        color_p = maps["Diffuse"]
        normal_p = maps["nor_gl"]
        rough_p = maps.get("Rough")
        ao_p = maps.get("AO")
        emissive_p = None

    assert color_p is not None and normal_p is not None
    albedo = normalize_and_contrast_albedo(
        load_resized_rgb(color_p, TARGET_SIZE),
        spec.albedo_mean_target,
        spec.albedo_contrast,
    )
    normal = boost_and_renormalize_normal(load_resized_rgb(normal_p, TARGET_SIZE), spec.normal_boost)

    if rough_p is not None:
        rough_raw = load_resized_gray(rough_p, TARGET_SIZE)
        r_min, r_max = float(np.percentile(rough_raw, 5)), float(np.percentile(rough_raw, 95))
        span = max(r_max - r_min, 0.05)
        rough_norm = np.clip((rough_raw - r_min) / span, 0.0, 1.0)
        rough = spec.rough_range[0] + rough_norm * (spec.rough_range[1] - spec.rough_range[0])
    else:
        rough = np.full((TARGET_SIZE, TARGET_SIZE), sum(spec.rough_range) * 0.5, dtype=np.float32)

    if ao_p is not None:
        ao = np.clip(load_resized_gray(ao_p, TARGET_SIZE), 0.30, 1.0)
    else:
        luma = 0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2]
        ao = np.clip(0.55 + luma * 0.65, 0.35, 1.0)

    sparkle = np.zeros((TARGET_SIZE, TARGET_SIZE), dtype=np.float32)
    if spec.sparkle_mode == "lava" and emissive_p is not None:
        em = load_resized_rgb(emissive_p, TARGET_SIZE)
        em_luma = np.max(em, axis=-1)
        sparkle = np.clip((em_luma - 0.12) / 0.65, 0.0, 1.0)
        # Keep basalt crust dark and let magma seams pop cleanly
        albedo = np.clip(albedo * (1.0 - sparkle[..., None] * 0.35) + em * 0.45, 0.04, 0.96)
    elif spec.sparkle_mode == "crystal" and spec.secondary_acg_id:
        sec_folder = ensure_acg_extracted(spec.secondary_acg_id)
        sec_norm_p = find_acg_map(sec_folder, "NormalGL")
        sec_rough_p = find_acg_map(sec_folder, "Roughness")
        if sec_norm_p is not None:
            sec_norm = boost_and_renormalize_normal(load_resized_rgb(sec_norm_p, TARGET_SIZE), 1.65)
            n_blend = np.clip(0.55 * ((normal * 2.0) - 1.0) + 0.45 * ((sec_norm * 2.0) - 1.0), -1.0, 1.0)
            n_len = np.sqrt(np.sum(n_blend * n_blend, axis=-1, keepdims=True))
            normal = np.clip((n_blend / np.maximum(n_len, 1e-5)) * 0.5 + 0.5, 0.0, 1.0)
        luma = 0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2]
        tilt = np.sqrt(((normal[..., 0] * 2.0 - 1.0) ** 2) + ((normal[..., 1] * 2.0 - 1.0) ** 2))
        facet_gleam = np.clip((tilt - 0.28) * 1.8, 0.0, 1.0)
        if sec_rough_p is not None:
            sr = load_resized_gray(sec_rough_p, TARGET_SIZE)
            rough = np.clip(0.6 * rough + 0.4 * (0.14 + sr * 0.40), 0.14, 0.65)
        sparkle = np.clip(np.maximum(facet_gleam, np.clip((luma - 0.62) * 2.4, 0.0, 1.0)), 0.0, 1.0)
    elif spec.sparkle_mode == "bio":
        # Highlight coral ridges / bioluminescent pores from high-value AO + raised normal ridges
        luma = 0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2]
        sparkle = np.clip((luma - 0.56) * 2.6, 0.0, 1.0) * ao
    elif spec.sparkle_mode == "quartz":
        rng = np.random.default_rng(1337)
        mask = rng.random((TARGET_SIZE, TARGET_SIZE)) > 0.968
        sparkle[mask] = rng.uniform(0.55, 1.0, size=int(np.sum(mask)))
    elif spec.sparkle_mode == "ice":
        tilt = np.sqrt(((normal[..., 0] * 2.0 - 1.0) ** 2) + ((normal[..., 1] * 2.0 - 1.0) ** 2))
        rng = np.random.default_rng(4242)
        glints = rng.random((TARGET_SIZE, TARGET_SIZE)) > 0.960
        sparkle = np.clip(tilt * 0.55, 0.0, 0.65)
        sparkle[glints] = 1.0

    props = np.stack([rough, sparkle, ao], axis=-1)

    save_webp(albedo, BIOME_OUT_DIR / f"{spec.layer_name}_albedo.webp", lossless=False, quality=90)
    save_webp(normal, BIOME_OUT_DIR / f"{spec.layer_name}_normal.webp", lossless=True)
    save_webp(props, BIOME_OUT_DIR / f"{spec.layer_name}_props.webp", lossless=False, quality=92)
    print(f"Processed biome {spec.layer_name:16s} from {spec.source_kind}:{spec.asset_id}")


def process_prop(spec: PropAssetSpec) -> None:
    if spec.source_kind == "acg":
        folder = ensure_acg_extracted(spec.asset_id)
        color_p = find_acg_map(folder, "Color")
        normal_p = find_acg_map(folder, "NormalGL")
        rough_p = find_acg_map(folder, "Roughness")
        ao_p = find_acg_map(folder, "AmbientOcclusion")
    else:
        maps = ensure_ph_maps(spec.asset_id)
        color_p = maps["Diffuse"]
        normal_p = maps["nor_gl"]
        rough_p = maps.get("Rough")
        ao_p = maps.get("AO")

    assert color_p is not None and normal_p is not None
    albedo = normalize_and_contrast_albedo(
        load_resized_rgb(color_p, PROP_TEX_SIZE),
        spec.albedo_mean_target,
        spec.albedo_contrast,
    )
    if spec.desaturate > 0.0:
        luma = (0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2])[..., None]
        albedo = np.clip(albedo * (1.0 - spec.desaturate) + luma * spec.desaturate, 0.04, 0.96)

    normal = boost_and_renormalize_normal(load_resized_rgb(normal_p, PROP_TEX_SIZE), spec.normal_boost)

    if rough_p is not None:
        rough_raw = load_resized_gray(rough_p, PROP_TEX_SIZE)
        r_min, r_max = float(np.percentile(rough_raw, 5)), float(np.percentile(rough_raw, 95))
        span = max(r_max - r_min, 0.05)
        rough_norm = np.clip((rough_raw - r_min) / span, 0.0, 1.0)
        rough = spec.rough_range[0] + rough_norm * (spec.rough_range[1] - spec.rough_range[0])
    else:
        rough = np.full((PROP_TEX_SIZE, PROP_TEX_SIZE), sum(spec.rough_range) * 0.5, dtype=np.float32)

    if ao_p is not None:
        ao = np.clip(load_resized_gray(ao_p, PROP_TEX_SIZE), 0.30, 1.0)
    else:
        luma = 0.299 * albedo[..., 0] + 0.587 * albedo[..., 1] + 0.114 * albedo[..., 2]
        ao = np.clip(0.55 + luma * 0.65, 0.35, 1.0)

    spec_hint = np.clip((1.0 - rough) * 0.45, 0.05, 0.45)
    props = np.stack([rough, spec_hint, ao], axis=-1)

    save_webp(albedo, PROP_OUT_DIR / f"{spec.layer_name}_albedo.webp", lossless=False, quality=88)
    save_webp(normal, PROP_OUT_DIR / f"{spec.layer_name}_normal.webp", lossless=False, quality=92)
    save_webp(props, PROP_OUT_DIR / f"{spec.layer_name}_props.webp", lossless=False, quality=88)

    # Also cache 128x128 PNGs for compact GLB embedding.
    glb_cache = UNIT_CACHE_DIR / "props_128"
    glb_cache.mkdir(parents=True, exist_ok=True)
    for suffix, arr in [
        ("albedo", np.asarray(Image.fromarray(np.clip(np.rint(albedo * 255.0), 0, 255).astype(np.uint8)).resize((128, 128), Image.Resampling.LANCZOS), dtype=np.uint8)),
        ("normal", np.asarray(Image.fromarray(np.clip(np.rint(normal * 255.0), 0, 255).astype(np.uint8)).resize((128, 128), Image.Resampling.LANCZOS), dtype=np.uint8)),
        ("orm", np.asarray(Image.fromarray(np.clip(np.rint(np.stack([ao, rough, np.zeros_like(rough)], axis=-1) * 255.0), 0, 255).astype(np.uint8)).resize((128, 128), Image.Resampling.LANCZOS), dtype=np.uint8)),
    ]:
        _save_image_atomically(
            Image.fromarray(arr, "RGB"),
            glb_cache / f"{spec.layer_name}_{suffix}.png",
            format="PNG",
            optimize=True,
        )
    print(f"Processed prop   {spec.layer_name:18s} from {spec.source_kind}:{spec.asset_id}")


def process_unit_textures() -> None:
    UNIT_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    for key, asset_id in UNIT_ACG_SPECS.items():
        folder = ensure_acg_extracted(asset_id)
        color_p = find_acg_map(folder, "Color")
        normal_p = find_acg_map(folder, "NormalGL")
        rough_p = find_acg_map(folder, "Roughness")
        ao_p = find_acg_map(folder, "AmbientOcclusion")
        assert color_p is not None and normal_p is not None

        albedo = normalize_and_contrast_albedo(load_resized_rgb(color_p, UNIT_TEX_SIZE), 0.86, 1.18)
        normal = boost_and_renormalize_normal(load_resized_rgb(normal_p, UNIT_TEX_SIZE), 1.15)
        rough = load_resized_gray(rough_p, UNIT_TEX_SIZE) if rough_p else np.full((UNIT_TEX_SIZE, UNIT_TEX_SIZE), 0.65, dtype=np.float32)
        ao = load_resized_gray(ao_p, UNIT_TEX_SIZE) if ao_p else np.ones((UNIT_TEX_SIZE, UNIT_TEX_SIZE), dtype=np.float32)
        # glTF 2.0 metallicRoughnessTexture uses G=Roughness, B=Metallic; R can hold AO.
        metallic = np.full_like(rough, 0.85 if key in ("metal", "brass") else 0.0)
        orm = np.stack([np.clip(ao, 0.35, 1.0), np.clip(rough, 0.18, 0.96), metallic], axis=-1)

        _save_image_atomically(
            Image.fromarray(np.clip(np.rint(albedo * 255.0), 0, 255).astype(np.uint8), "RGB"),
            UNIT_CACHE_DIR / f"{key}_albedo.png",
            format="PNG",
            optimize=True,
        )
        _save_image_atomically(
            Image.fromarray(np.clip(np.rint(normal * 255.0), 0, 255).astype(np.uint8), "RGB"),
            UNIT_CACHE_DIR / f"{key}_normal.png",
            format="PNG",
            optimize=True,
        )
        _save_image_atomically(
            Image.fromarray(np.clip(np.rint(orm * 255.0), 0, 255).astype(np.uint8), "RGB"),
            UNIT_CACHE_DIR / f"{key}_orm.png",
            format="PNG",
            optimize=True,
        )
        print(f"Cached unit PBR {key:10s} from acg:{asset_id}")


def main() -> None:
    BIOME_OUT_DIR.mkdir(parents=True, exist_ok=True)
    PROP_OUT_DIR.mkdir(parents=True, exist_ok=True)
    for spec in BIOME_SPECS:
        process_biome(spec)
    for prop_spec in PROP_SPECS:
        process_prop(prop_spec)
    process_unit_textures()
    total_biome_bytes = sum(p.stat().st_size for p in BIOME_OUT_DIR.glob("*.webp"))
    total_prop_bytes = sum(p.stat().st_size for p in PROP_OUT_DIR.glob("*.webp"))
    print(f"Total biome texture footprint: {total_biome_bytes / (1024 * 1024):.2f} MB across {len(list(BIOME_OUT_DIR.glob('*.webp')))} files")
    print(f"Total prop texture footprint:  {total_prop_bytes / (1024 * 1024):.2f} MB across {len(list(PROP_OUT_DIR.glob('*.webp')))} files")


if __name__ == "__main__":
    main()
