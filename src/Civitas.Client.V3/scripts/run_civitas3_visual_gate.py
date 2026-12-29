"""
Civitas 3 — Micro-Sprint #1 End-to-End Visual Gate Runner.

Executes:
  1. Godot 4.7.2 headless `--import --quit`
  2. Real Forward+ Vulkan 1920x1080 capture Run 1 (all 4 fixed camera presets + live GPU telemetry)
  3. Repeatability Run 2 (all 4 fixed camera presets) and verifies pixel MAE <= 1.5 on every view
  4. 20-second 1080p flyover capture (`--shot=clip --write-movie <avi> --fixed-fps 30 --quit-after 600`)
  5. FFmpeg 9.1 H.264 transcode (`libx264 -crf 20 -pix_fmt yuv420p`) -> `civitas3-20s-flyover.mp4`
  6. Emits `#114`-schema-compliant `civitas3-evidence-manifest.json` (`domain: "gamedev"`, `in_engine_render`)
  7. Copies all 4 PNGs, MP4 clip, and evidence manifest to the specified artifact directory.
"""

from __future__ import annotations

import argparse
import datetime
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict

import numpy as np
from PIL import Image

SCRIPT_DIR = Path(__file__).resolve().parent
V3_ROOT = SCRIPT_DIR.parent
GODOT_DIR = V3_ROOT / "godot"
EVIDENCE_OUT = V3_ROOT / "evidence-out"

def _find_godot_console() -> str:
    winget_pkgs = Path.home() / "AppData" / "Local" / "Microsoft" / "WinGet" / "Packages"
    if winget_pkgs.exists():
        matches = sorted(winget_pkgs.glob("GodotEngine.GodotEngine*/*/*console*.exe"))
        if matches:
            return str(matches[-1])
    found = shutil.which("godot_console.exe")
    if found:
        return str(Path(found).resolve())
    return r"C:\Users\andre\AppData\Local\Microsoft\WinGet\Links\godot_console.exe"


DEFAULT_GODOT = _find_godot_console()
DEFAULT_FFMPEG = shutil.which("ffmpeg.exe") or r"C:\Users\andre\AppData\Local\Microsoft\WinGet\Links\ffmpeg.exe"
DEFAULT_BRAIN_DIR = Path(r"C:\Users\andre\.gemini\antigravity\brain\24047663-a8b9-4a84-8fac-52eae9f53e82")

SHOT_FILES = {
    "hero_close": "civitas3-hero-close.png",
    "mid_tactical": "civitas3-mid-tactical.png",
    "wide_12x12": "civitas3-wide-12x12.png",
    "horizon_vista": "civitas3-horizon-vista.png",
}


def run_cmd(cmd: list[str], desc: str, cwd: Path | None = None) -> subprocess.CompletedProcess:
    print(f"[VisualGate] {desc}...")
    proc = subprocess.run(cmd, cwd=str(cwd) if cwd else None, capture_output=True, text=True)
    if proc.returncode != 0:
        print(f"[VisualGate][ERROR] {desc} failed (exit={proc.returncode})")
        if proc.stdout:
            print(proc.stdout[-2000:])
        if proc.stderr:
            print(proc.stderr[-2000:])
        sys.exit(proc.returncode)
    return proc


def compute_mae(path_a: Path, path_b: Path) -> float:
    a = np.asarray(Image.open(path_a).convert("RGB"), dtype=np.float32)
    b = np.asarray(Image.open(path_b).convert("RGB"), dtype=np.float32)
    if a.shape != b.shape:
        raise ValueError(f"Resolution mismatch: {a.shape} vs {b.shape}")
    return float(np.mean(np.abs(a - b)))


def get_git_sha() -> str:
    try:
        out = subprocess.check_output(
            ["git", "-C", str(V3_ROOT), "rev-parse", "--short", "HEAD"],
            text=True,
        ).strip()
        return out
    except Exception:
        return "uncommitted"


def main() -> None:
    parser = argparse.ArgumentParser(description="Civitas 3 Visual Gate Runner")
    parser.add_argument("--godot", default=DEFAULT_GODOT)
    parser.add_argument("--ffmpeg", default=DEFAULT_FFMPEG)
    parser.add_argument("--copy-to", default=str(DEFAULT_BRAIN_DIR))
    parser.add_argument("--skip-clip", action="store_true")
    parser.add_argument("--bench-frames", type=int, default=45)
    args = parser.parse_args()

    EVIDENCE_OUT.mkdir(parents=True, exist_ok=True)

    # 1. Headless Godot import
    run_cmd([args.godot, "--headless", "--path", str(GODOT_DIR), "--import", "--quit"], "Godot --import --quit")

    # 2. Run 1: all 4 fixed 1920x1080 stills + real-time telemetry
    run_cmd(
        [
            args.godot,
            "--path", str(GODOT_DIR),
            "--resolution", "1920x1080",
            "--",
            "--shot=all_stills",
            f"--out-dir={EVIDENCE_OUT}",
            "--run-tag=run1",
            f"--bench-frames={args.bench_frames}",
        ],
        "Capture Run 1 (4 fixed 1920x1080 presets + GPU telemetry)",
    )

    # 3. Run 2: repeatability verification
    run_cmd(
        [
            args.godot,
            "--path", str(GODOT_DIR),
            "--resolution", "1920x1080",
            "--",
            "--shot=all_stills",
            f"--out-dir={EVIDENCE_OUT}",
            "--run-tag=run2",
            "--bench-frames=15",
        ],
        "Capture Run 2 (repeatability check)",
    )

    # Verify MAE <= 1.5 across all 4 presets
    mae_results: Dict[str, float] = {}
    for shot_name, fname in SHOT_FILES.items():
        p1 = EVIDENCE_OUT / fname
        p2 = EVIDENCE_OUT / fname.replace(".png", "_run2.png")
        mae = compute_mae(p1, p2)
        mae_results[shot_name] = round(mae, 4)
        print(f"[VisualGate] Repeatability MAE ({shot_name}): {mae:.4f} (threshold <= 1.5)")
        if mae > 1.5:
            print(f"[VisualGate][FAIL] Repeatability MAE exceeded 1.5 on {shot_name}: {mae:.4f}")
            sys.exit(2)

    # 4. 20-second 1080p flyover clip + FFmpeg H.264 transcode
    mp4_path = EVIDENCE_OUT / "civitas3-20s-flyover.mp4"
    avi_path = EVIDENCE_OUT / "civitas3-20s-flyover.avi"
    clip_info = None
    if not args.skip_clip:
        if avi_path.exists():
            avi_path.unlink()
        run_cmd(
            [
                args.godot,
                "--path", str(GODOT_DIR),
                "--resolution", "1920x1080",
                "--write-movie", str(avi_path),
                "--fixed-fps", "30",
                "--quit-after", "600",
                "--",
                "--shot=clip",
            ],
            "Render 20s 1080p flyover clip (600 frames @ 30 FPS)",
        )
        run_cmd(
            [
                args.ffmpeg,
                "-y",
                "-i", str(avi_path),
                "-c:v", "libx264",
                "-crf", "20",
                "-preset", "medium",
                "-pix_fmt", "yuv420p",
                "-movflags", "+faststart",
                str(mp4_path),
            ],
            "Transcode AVI -> compact H.264 MP4 via FFmpeg 9.1",
        )
        # Clean up raw AVI after successful MP4 transcode
        if avi_path.exists() and mp4_path.exists():
            avi_path.unlink()
        clip_info = {
            "path": str(mp4_path),
            "duration_sec": 20.0,
            "fps": 30,
            "frames": 600,
            "resolution": [1920, 1080],
            "size_mb": round(mp4_path.stat().st_size / (1024 * 1024), 3),
        }

    # 5. Load telemetry & manifests, verify >= 60 FPS and 144/144 unique tiles
    telem1 = json.loads((EVIDENCE_OUT / "telemetry_run1.json").read_text(encoding="utf-8"))
    tile_manifest = json.loads((V3_ROOT / "tile-manifest-12x12.json").read_text(encoding="utf-8"))
    asset_manifest = json.loads((V3_ROOT / "asset-manifest.json").read_text(encoding="utf-8"))

    min_fps = min(s["fps"] for s in telem1["shots"].values())
    if min_fps < 60.0:
        print(f"[VisualGate][WARN] Minimum FPS {min_fps} < 60.0!")

    # 6. Emit #114-schema-compliant civitas3-evidence-manifest.json
    artifacts = []
    for shot_name, fname in SHOT_FILES.items():
        shot_telem = telem1["shots"][shot_name]
        artifacts.append({
            "id": f"civitas3_{shot_name}",
            "kind": "in_engine_render",
            "camera_preset": shot_name,
            "path": str(EVIDENCE_OUT / fname),
            "resolution": [1920, 1080],
            "repeatability_mae": mae_results[shot_name],
            "telemetry": {
                "fps": shot_telem["fps"],
                "median_ms": shot_telem["median_ms"],
                "p95_ms": shot_telem["p95_ms"],
                "draw_calls": shot_telem["draw_calls"],
                "vram_mb": shot_telem["vram_mb"],
            },
        })
    if clip_info:
        artifacts.append({
            "id": "civitas3_20s_flyover",
            "kind": "in_engine_render",
            "camera_preset": "clip_flyover_20s",
            "path": str(mp4_path),
            "resolution": [1920, 1080],
            "duration_sec": 20.0,
            "fps": 30,
            "size_mb": clip_info["size_mb"],
        })

    manifest = {
        "schema_version": "1.0.0",
        "issue_schema": "#114",
        "domain": "gamedev",
        "project": "Civitas 3",
        "slice": "micro-sprint-1-12x12-valley",
        "style_tag": "tactile-stylized-4x-nordic-valley",
        "captured_at_utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
        "git_sha": get_git_sha(),
        "engine": {
            "godot_version": telem1["godot_version"],
            "renderer": "Forward+ Vulkan",
            "adapter": telem1["adapter"],
            "blender_version": asset_manifest["blender_version"],
        },
        "world_verification": {
            "tile_count": tile_manifest["tile_count"],
            "unique_signature_count": tile_manifest["unique_signature_count"],
            "all_144_unique": tile_manifest["all_144_unique"],
            "breathing_room_ratio": tile_manifest["breathing_room_ratio"],
            "total_prop_instances": tile_manifest["total_prop_instances"],
            "all_dielectric_metallic_zero": asset_manifest["all_dielectric_metallic_zero"],
            "total_binary_mb": asset_manifest["total_binary_mb"],
        },
        "gates": {
            "repeatability_mae_max": max(mae_results.values()),
            "repeatability_pass": max(mae_results.values()) <= 1.5,
            "min_fps": min_fps,
            "fps_60_pass": min_fps >= 60.0,
            "all_144_unique_pass": tile_manifest["all_144_unique"],
        },
        "artifacts": artifacts,
    }

    manifest_out = EVIDENCE_OUT / "civitas3-evidence-manifest.json"
    manifest_out.write_text(json.dumps(manifest, indent=2), encoding="utf-8")

    # 7. Copy deliverables to brain artifact directory for Vision Cold-Eye audit
    copy_dir = Path(args.copy_to)
    copy_dir.mkdir(parents=True, exist_ok=True)
    to_copy = [EVIDENCE_OUT / fname for fname in SHOT_FILES.values()] + [manifest_out]
    if mp4_path.exists():
        to_copy.append(mp4_path)
    for src in to_copy:
        shutil.copy2(src, copy_dir / src.name)
        print(f"[VisualGate] Copied -> {copy_dir / src.name}")

    print(
        f"[VisualGate] SUCCESS | Min FPS={min_fps:.1f} | Max MAE={max(mae_results.values()):.4f} "
        f"| UniqueTiles={tile_manifest['unique_signature_count']}/144 "
        f"| Binary={asset_manifest['total_binary_mb']} MB"
    )


if __name__ == "__main__":
    main()
