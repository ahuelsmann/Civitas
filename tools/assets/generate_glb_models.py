#!/usr/bin/env python3
"""
High-Craft PBR Low-Poly glTF 2.0 (.glb) Generator for Civitas (#21).

Generates 9 stylized, flat-shaded PBR .glb models matching docs/art-bible/README.md
into src/Civitas.Client/assets/models/ using pure Python + numpy (no extra pip deps).
"""

from __future__ import annotations

import json
import math
import os
import struct
import zlib
from dataclasses import dataclass
from pathlib import Path
import numpy as np


REPO_ROOT = Path(__file__).resolve().parents[2]
OUTPUT_DIR = REPO_ROOT / "src" / "Civitas.Client" / "assets" / "models"
UNIT_PBR_CACHE_DIR = Path(os.environ.get("TEMP", "/tmp")) / "civitas_cc0_cache" / "unit_pbr"


def _validate_png_bytes(label: str, raw: bytes) -> None:
    """Verifies PNG signature, chunk bounds/CRC32, IHDR dimensions, IDAT zlib scanlines, and IEND."""
    if len(raw) < 33 or raw[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{label}: invalid or truncated PNG signature")
    offset = 8
    seen_ihdr = False
    seen_iend = False
    width = 0
    height = 0
    bit_depth = 0
    color_type = 0
    compression_method = -1
    filter_method = -1
    interlace = -1
    idat_chunks: list[bytes] = []
    while offset < len(raw):
        if offset + 12 > len(raw):
            raise ValueError(f"{label}: truncated PNG chunk header")
        length, ctype = struct.unpack_from(">I4s", raw, offset)
        data_start = offset + 8
        data_end = data_start + length
        if data_end + 4 > len(raw):
            raise ValueError(f"{label}: truncated PNG chunk payload ({ctype!r})")
        chunk_data = raw[data_start:data_end]
        (crc_stored,) = struct.unpack_from(">I", raw, data_end)
        if (zlib.crc32(ctype + chunk_data) & 0xFFFFFFFF) != crc_stored:
            raise ValueError(f"{label}: corrupted PNG chunk CRC ({ctype!r})")
        if ctype == b"IHDR":
            if length != 13:
                raise ValueError(f"{label}: invalid IHDR length {length}")
            width, height, bit_depth, color_type, compression_method, filter_method, interlace = struct.unpack_from(">IIBBBBB", chunk_data, 0)
            if width <= 0 or height <= 0:
                raise ValueError(f"{label}: invalid PNG dimensions {width}x{height}")
            if compression_method != 0 or filter_method != 0:
                raise ValueError(f"{label}: unsupported PNG compression/filter ({compression_method}/{filter_method})")
            if interlace not in (0, 1):
                raise ValueError(f"{label}: unsupported PNG interlace method {interlace}")
            seen_ihdr = True
        elif ctype == b"IDAT":
            idat_chunks.append(chunk_data)
        elif ctype == b"IEND":
            seen_iend = True
            offset = data_end + 4
            break
        offset = data_end + 4

    if not seen_ihdr or not seen_iend or not idat_chunks:
        raise ValueError(f"{label}: missing required PNG IHDR/IDAT/IEND chunks")

    channels_by_type = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}
    allowed_depths = {
        0: {1, 2, 4, 8, 16},
        2: {8, 16},
        3: {1, 2, 4, 8},
        4: {8, 16},
        6: {8, 16},
    }
    channels = channels_by_type.get(color_type)
    if channels is None or bit_depth not in allowed_depths[color_type]:
        raise ValueError(f"{label}: unsupported PNG format (bit_depth={bit_depth}, color_type={color_type})")
    if interlace == 0:
        row_bytes = 1 + ((width * channels * bit_depth + 7) // 8)
        expected_len = height * row_bytes
        scanline_passes: list[tuple[int, int]] = [(row_bytes, height)]
    else:
        adam7 = (
            (0, 0, 8, 8),
            (4, 0, 8, 8),
            (0, 4, 4, 8),
            (2, 0, 4, 4),
            (0, 2, 2, 4),
            (1, 0, 2, 2),
            (0, 1, 1, 2),
        )
        expected_len = 0
        scanline_passes = []
        for x0, y0, dx, dy in adam7:
            pw = (width - x0 + dx - 1) // dx if width > x0 else 0
            ph = (height - y0 + dy - 1) // dy if height > y0 else 0
            if pw > 0 and ph > 0:
                row_bytes = 1 + ((pw * channels * bit_depth + 7) // 8)
                expected_len += ph * row_bytes
                scanline_passes.append((row_bytes, ph))

    max_png_raw_bytes = 64 * 1024 * 1024
    if expected_len > max_png_raw_bytes:
        raise ValueError(f"{label}: PNG uncompressed pixel stream {expected_len} exceeds limit {max_png_raw_bytes}")

    try:
        decomp = zlib.decompressobj()
        raw_pixels = decomp.decompress(b"".join(idat_chunks), expected_len + 1)
    except zlib.error as exc:
        raise ValueError(f"{label}: corrupt PNG IDAT stream: {exc}") from exc

    if not decomp.eof or decomp.unconsumed_tail:
        raise ValueError(f"{label}: PNG pixel stream exceeds expected {expected_len} bytes")
    if len(raw_pixels) != expected_len:
        raise ValueError(f"{label}: PNG pixel stream length {len(raw_pixels)} != expected {expected_len}")
    scan_pos = 0
    for row_bytes, row_count in scanline_passes:
        for _ in range(row_count):
            if raw_pixels[scan_pos] > 4:
                raise ValueError(f"{label}: invalid PNG scanline filter byte {raw_pixels[scan_pos]}")
            scan_pos += row_bytes


def srgb_channel_to_linear(c: float) -> float:
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_linear_rgb(hex_color: str) -> tuple[float, float, float]:
    h = hex_color.lstrip("#")
    if len(h) != 6:
        raise ValueError(f"Expected 6-char hex color, got {hex_color!r}")
    r = srgb_channel_to_linear(int(h[0:2], 16) / 255.0)
    g = srgb_channel_to_linear(int(h[2:4], 16) / 255.0)
    b = srgb_channel_to_linear(int(h[4:6], 16) / 255.0)
    return (round(r, 6), round(g, 6), round(b, 6))


@dataclass(frozen=True)
class PbrMaterialSpec:
    name: str
    hex_color: str
    metallic: float = 0.0
    roughness: float = 0.78
    emissive_hex: str | None = None
    emissive_strength: float = 1.0
    double_sided: bool = False
    alpha: float = 1.0
    texture_key: str | None = None
    uv_scale: float = 2.4
    normal_scale: float = 0.85


def rotation_matrix_euler(rx: float = 0.0, ry: float = 0.0, rz: float = 0.0) -> np.ndarray:
    """Builds a 3x3 rotation matrix (radians) applied in X -> Y -> Z order."""
    cx, sx = math.cos(rx), math.sin(rx)
    cy, sy = math.cos(ry), math.sin(ry)
    cz, sz = math.cos(rz), math.sin(rz)

    rx_m = np.array([[1.0, 0.0, 0.0], [0.0, cx, -sx], [0.0, sx, cx]], dtype=np.float64)
    ry_m = np.array([[cy, 0.0, sy], [0.0, 1.0, 0.0], [-sy, 0.0, cy]], dtype=np.float64)
    rz_m = np.array([[cz, -sz, 0.0], [sz, cz, 0.0], [0.0, 0.0, 1.0]], dtype=np.float64)
    return rz_m @ ry_m @ rx_m


def orthonormal_basis(axis: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Returns right-handed (u, v, w) where w is normalized axis."""
    w = axis / np.linalg.norm(axis)
    ref = np.array([0.0, 1.0, 0.0]) if abs(w[1]) < 0.92 else np.array([1.0, 0.0, 0.0])
    u = np.cross(ref, w)
    u = u / np.linalg.norm(u)
    v = np.cross(w, u)
    return u, v, w


class GlbMeshBuilder:
    """Accumulates flat-shaded CCW low-poly geometry with triplanar UVs & tangents grouped by PBR material."""

    def __init__(self, name: str) -> None:
        self.name = name
        self._materials: dict[str, PbrMaterialSpec] = {}
        self._positions: dict[str, list[list[float]]] = {}
        self._normals: dict[str, list[list[float]]] = {}
        self._uvs: dict[str, list[list[float]]] = {}
        self._tangents: dict[str, list[list[float]]] = {}
        self._indices: dict[str, list[int]] = {}

    def register_material(self, spec: PbrMaterialSpec) -> None:
        if spec.name not in self._materials:
            self._materials[spec.name] = spec
            self._positions[spec.name] = []
            self._normals[spec.name] = []
            self._uvs[spec.name] = []
            self._tangents[spec.name] = []
            self._indices[spec.name] = []

    @staticmethod
    def _box_uv_and_tangent(p: np.ndarray, n: np.ndarray, uv_scale: float) -> tuple[list[float], list[float]]:
        ax, ay, az = abs(float(n[0])), abs(float(n[1])), abs(float(n[2]))
        if ay >= ax and ay >= az:
            u, v = float(p[0]) * uv_scale, float(p[2]) * uv_scale
            t_raw = np.array([1.0, 0.0, 0.0], dtype=np.float64)
            b_raw = np.array([0.0, 0.0, 1.0], dtype=np.float64)
        elif ax >= ay and ax >= az:
            u, v = float(p[2]) * uv_scale, float(p[1]) * uv_scale
            t_raw = np.array([0.0, 0.0, 1.0], dtype=np.float64)
            b_raw = np.array([0.0, 1.0, 0.0], dtype=np.float64)
        else:
            u, v = float(p[0]) * uv_scale, float(p[1]) * uv_scale
            t_raw = np.array([1.0, 0.0, 0.0], dtype=np.float64)
            b_raw = np.array([0.0, 1.0, 0.0], dtype=np.float64)

        t_ortho = t_raw - (n * float(np.dot(n, t_raw)))
        t_len = float(np.linalg.norm(t_ortho))
        if t_len < 1e-6:
            t_ortho = np.array([0.0, 0.0, 1.0], dtype=np.float64)
        else:
            t_ortho = t_ortho / t_len

        b_ortho = b_raw - (n * float(np.dot(n, b_raw))) - (t_ortho * float(np.dot(t_ortho, b_raw)))
        b_len = float(np.linalg.norm(b_ortho))
        if b_len < 1e-6:
            w = 1.0
        else:
            b_ortho = b_ortho / b_len
            # glTF 2.0 spec: bitangent = cross(normal, tangent.xyz) * tangent.w
            w = 1.0 if float(np.dot(np.cross(n, t_ortho), b_ortho)) >= 0.0 else -1.0
        return [u, v], [float(t_ortho[0]), float(t_ortho[1]), float(t_ortho[2]), w]

    @classmethod
    def _compute_poly_uvs_and_tangents(
        cls,
        pts: tuple[np.ndarray, ...],
        n: np.ndarray,
        uv_scale: float,
    ) -> tuple[list[list[float]], list[list[float]]]:
        uvs: list[list[float]] = []
        fallback_tans: list[list[float]] = []
        for pt in pts:
            uv, fallback_tan = cls._box_uv_and_tangent(pt, n, uv_scale)
            uvs.append(uv)
            fallback_tans.append(fallback_tan)

        exact_tan: list[float] | None = None
        tri_candidates = ((0, 1, 2),) if len(pts) == 3 else ((0, 1, 2), (0, 2, 3))
        for i0, i1, i2 in tri_candidates:
            e1 = pts[i1] - pts[i0]
            e2 = pts[i2] - pts[i0]
            du1 = uvs[i1][0] - uvs[i0][0]
            dv1 = uvs[i1][1] - uvs[i0][1]
            du2 = uvs[i2][0] - uvs[i0][0]
            dv2 = uvs[i2][1] - uvs[i0][1]
            det = (du1 * dv2) - (du2 * dv1)
            if abs(det) <= 1e-12:
                continue
            inv_det = 1.0 / det
            t_dir = ((e1 * dv2) - (e2 * dv1)) * inv_det
            b_dir = ((e2 * du1) - (e1 * du2)) * inv_det
            t_ortho = t_dir - (n * float(np.dot(n, t_dir)))
            t_len = float(np.linalg.norm(t_ortho))
            if t_len > 1e-9:
                t_ortho = t_ortho / t_len
                w = 1.0 if float(np.dot(np.cross(n, t_ortho), b_dir)) >= 0.0 else -1.0
                exact_tan = [float(t_ortho[0]), float(t_ortho[1]), float(t_ortho[2]), w]
                break

        tans = [exact_tan] * len(pts) if exact_tan is not None else fallback_tans
        return uvs, tans

    def add_tri(self, mat_name: str, v0: np.ndarray, v1: np.ndarray, v2: np.ndarray) -> None:
        if mat_name not in self._materials:
            raise KeyError(f"Unregistered material: {mat_name}")
        p0 = np.asarray(v0, dtype=np.float64)
        p1 = np.asarray(v1, dtype=np.float64)
        p2 = np.asarray(v2, dtype=np.float64)
        n = np.cross(p1 - p0, p2 - p0)
        norm_len = float(np.linalg.norm(n))
        if norm_len < 1e-9:
            return
        n = n / norm_len

        uv_scale = self._materials[mat_name].uv_scale
        pos_list = self._positions[mat_name]
        norm_list = self._normals[mat_name]
        uv_list = self._uvs[mat_name]
        tan_list = self._tangents[mat_name]
        idx_list = self._indices[mat_name]
        base = len(pos_list)

        n_list = [float(n[0]), float(n[1]), float(n[2])]
        pts = (p0, p1, p2)
        uvs, tans = self._compute_poly_uvs_and_tangents(pts, n, uv_scale)
        for idx, pt in enumerate(pts):
            pos_list.append([float(pt[0]), float(pt[1]), float(pt[2])])
            norm_list.append(n_list)
            uv_list.append(uvs[idx])
            tan_list.append(tans[idx])
        idx_list.extend([base, base + 1, base + 2])

    def add_quad(
        self,
        mat_name: str,
        v0: np.ndarray,
        v1: np.ndarray,
        v2: np.ndarray,
        v3: np.ndarray,
    ) -> None:
        """Adds a flat-shaded CCW quad (v0 -> v1 -> v2 -> v3)."""
        if mat_name not in self._materials:
            raise KeyError(f"Unregistered material: {mat_name}")
        p0 = np.asarray(v0, dtype=np.float64)
        p1 = np.asarray(v1, dtype=np.float64)
        p2 = np.asarray(v2, dtype=np.float64)
        p3 = np.asarray(v3, dtype=np.float64)

        n0 = np.cross(p1 - p0, p2 - p0)
        n0_len = float(np.linalg.norm(n0))
        n1 = np.cross(p2 - p0, p3 - p0)
        n1_len = float(np.linalg.norm(n1))
        if n0_len >= 1e-9 and n1_len >= 1e-9:
            if float(np.dot(n0 / n0_len, n1 / n1_len)) < 0.999999:
                self.add_tri_quad(mat_name, p0, p1, p2, p3)
                return
            n = n0 / n0_len
        elif n0_len >= 1e-9:
            n = n0 / n0_len
        elif n1_len >= 1e-9:
            n = n1 / n1_len
        else:
            return

        uv_scale = self._materials[mat_name].uv_scale
        pos_list = self._positions[mat_name]
        norm_list = self._normals[mat_name]
        uv_list = self._uvs[mat_name]
        tan_list = self._tangents[mat_name]
        idx_list = self._indices[mat_name]
        base = len(pos_list)
        n_list = [float(n[0]), float(n[1]), float(n[2])]
        pts = (p0, p1, p2, p3)
        uvs, tans = self._compute_poly_uvs_and_tangents(pts, n, uv_scale)
        for idx, pt in enumerate(pts):
            pos_list.append([float(pt[0]), float(pt[1]), float(pt[2])])
            norm_list.append(n_list)
            uv_list.append(uvs[idx])
            tan_list.append(tans[idx])
        idx_list.extend([base, base + 1, base + 2, base, base + 2, base + 3])

    def add_tri_quad(
        self,
        mat_name: str,
        v0: np.ndarray,
        v1: np.ndarray,
        v2: np.ndarray,
        v3: np.ndarray,
    ) -> None:
        """Adds a quad split into two independently flat-shaded triangles (for nonplanar low-poly surfaces)."""
        self.add_tri(mat_name, v0, v1, v2)
        self.add_tri(mat_name, v0, v2, v3)

    def add_box(
        self,
        mat_name: str,
        center: tuple[float, float, float],
        size: tuple[float, float, float],
        rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
    ) -> None:
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        c = np.array(center, dtype=np.float64)
        rot = rotation_matrix_euler(*rot_euler)

        def pt(x: float, y: float, z: float) -> np.ndarray:
            return c + rot @ np.array([x, y, z], dtype=np.float64)

        p000 = pt(-hx, -hy, -hz)
        p100 = pt(hx, -hy, -hz)
        p101 = pt(hx, -hy, hz)
        p001 = pt(-hx, -hy, hz)
        p010 = pt(-hx, hy, -hz)
        p110 = pt(hx, hy, -hz)
        p111 = pt(hx, hy, hz)
        p011 = pt(-hx, hy, hz)

        # CCW outward faces
        self.add_quad(mat_name, p010, p011, p111, p110)  # +Y
        self.add_quad(mat_name, p000, p100, p101, p001)  # -Y
        self.add_quad(mat_name, p001, p101, p111, p011)  # +Z
        self.add_quad(mat_name, p100, p000, p010, p110)  # -Z
        self.add_quad(mat_name, p101, p100, p110, p111)  # +X
        self.add_quad(mat_name, p000, p001, p011, p010)  # -X

    def add_chamfered_box(
        self,
        mat_name: str,
        center: tuple[float, float, float],
        size: tuple[float, float, float],
        bevel: float = 0.012,
        rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
    ) -> None:
        """Builds an octagonal-plan chamfered top/bottom prism block for crisp edge highlights."""
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        b = min(bevel, hx * 0.45, hy * 0.45, hz * 0.45)
        if b <= 1e-5:
            self.add_box(mat_name, center, size, rot_euler)
            return

        c = np.array(center, dtype=np.float64)
        rot = rotation_matrix_euler(*rot_euler)

        def pt(x: float, y: float, z: float) -> np.ndarray:
            return c + rot @ np.array([x, y, z], dtype=np.float64)

        # Top inset ring (y = +hy), mid outer ring (y = +hy - b and -hy + b), bottom inset ring (y = -hy)
        ihx, ihz = hx - b, hz - b
        top_ring = [pt(-ihx, hy, ihz), pt(ihx, hy, ihz), pt(ihx, hy, -ihz), pt(-ihx, hy, -ihz)]
        up_ring = [pt(-hx, hy - b, hz), pt(hx, hy - b, hz), pt(hx, hy - b, -hz), pt(-hx, hy - b, -hz)]
        lo_ring = [pt(-hx, -hy + b, hz), pt(hx, -hy + b, hz), pt(hx, -hy + b, -hz), pt(-hx, -hy + b, -hz)]
        bot_ring = [pt(-ihx, -hy, ihz), pt(ihx, -hy, ihz), pt(ihx, -hy, -ihz), pt(-ihx, -hy, -ihz)]

        # Top & bottom faces (CCW outward)
        self.add_quad(mat_name, top_ring[0], top_ring[1], top_ring[2], top_ring[3])
        self.add_quad(mat_name, bot_ring[3], bot_ring[2], bot_ring[1], bot_ring[0])

        for i in range(4):
            j = (i + 1) % 4
            # Upper bevel
            self.add_quad(mat_name, up_ring[i], up_ring[j], top_ring[j], top_ring[i])
            # Side wall
            self.add_quad(mat_name, lo_ring[i], lo_ring[j], up_ring[j], up_ring[i])
            # Lower bevel
            self.add_quad(mat_name, bot_ring[i], bot_ring[j], lo_ring[j], lo_ring[i])

    def add_prism(
        self,
        mat_name: str,
        p0: tuple[float, float, float],
        p1: tuple[float, float, float],
        r0: float,
        r1: float,
        sides: int = 8,
        rot_offset: float = 0.0,
        cap0: bool = True,
        cap1: bool = True,
        ellipse_scale: tuple[float, float] = (1.0, 1.0),
    ) -> None:
        """Adds an oriented tapered prism/cylinder/cone from p0 (radius r0) to p1 (radius r1)."""
        a = np.array(p0, dtype=np.float64)
        b = np.array(p1, dtype=np.float64)
        axis = b - a
        if float(np.linalg.norm(axis)) < 1e-8:
            return
        u, v, _ = orthonormal_basis(axis)

        ring0: list[np.ndarray] = []
        ring1: list[np.ndarray] = []
        sx, sy = ellipse_scale
        for i in range(sides):
            ang = rot_offset + (2.0 * math.pi * i / sides)
            ca, sa = math.cos(ang) * sx, math.sin(ang) * sy
            offset_dir = (ca * u) + (sa * v)
            ring0.append(a + r0 * offset_dir)
            ring1.append(b + r1 * offset_dir)

        for i in range(sides):
            j = (i + 1) % sides
            if r0 > 1e-6 and r1 > 1e-6:
                self.add_quad(mat_name, ring0[i], ring0[j], ring1[j], ring1[i])
            elif r1 <= 1e-6 and r0 > 1e-6:
                self.add_tri(mat_name, ring0[i], ring0[j], b)
            elif r0 <= 1e-6 and r1 > 1e-6:
                self.add_tri(mat_name, ring1[j], ring1[i], a)

        if cap0 and r0 > 1e-6:
            for i in range(sides):
                j = (i + 1) % sides
                self.add_tri(mat_name, a, ring0[j], ring0[i])
        if cap1 and r1 > 1e-6:
            for i in range(sides):
                j = (i + 1) % sides
                self.add_tri(mat_name, b, ring1[i], ring1[j])

    def add_flat_beveled_ring(
        self,
        mat_top: str,
        mat_rim: str | None,
        center: tuple[float, float, float],
        r_inner: float,
        r_outer: float,
        y_bottom: float,
        y_top: float,
        segments: int = 24,
        rim_width: float = 0.0,
    ) -> None:
        """Builds a crisp 3D annular ring (with optional inner/outer chamfered dark rim)."""
        cx, cy, cz = center
        yb = cy + y_bottom
        yt = cy + y_top
        rim_mat = mat_rim if mat_rim is not None else mat_top

        if rim_width > 1e-5 and (r_outer - r_inner) > (2.5 * rim_width):
            r_glow_in = r_inner + rim_width
            r_glow_out = r_outer - rim_width * 0.45
        else:
            r_glow_in = r_inner
            r_glow_out = r_outer

        def circle_pts(rad: float, y: float) -> list[np.ndarray]:
            pts = []
            for i in range(segments):
                ang = 2.0 * math.pi * i / segments
                # Use -sin on Z or standard +cos/+sin and ensure CCW from +Y:
                # Looking from +Y: (x=cos(a), z=-sin(a)) increases CCW!
                pts.append(np.array([cx + rad * math.cos(ang), y, cz - rad * math.sin(ang)], dtype=np.float64))
            return pts

        in_bot = circle_pts(r_inner, yb)
        out_bot = circle_pts(r_outer, yb)
        in_top = circle_pts(r_inner, yt)
        out_top = circle_pts(r_outer, yt)
        g_in_top = circle_pts(r_glow_in, yt + 0.002)
        g_out_top = circle_pts(r_glow_out, yt + 0.002)

        for i in range(segments):
            j = (i + 1) % segments
            # Outer wall (facing outward)
            self.add_quad(rim_mat, out_bot[i], out_bot[j], out_top[j], out_top[i])
            # Inner wall (facing inward)
            self.add_quad(rim_mat, in_bot[j], in_bot[i], in_top[i], in_top[j])
            # Bottom face
            self.add_quad(rim_mat, out_bot[j], out_bot[i], in_bot[i], in_bot[j])

            if r_glow_in > r_inner + 1e-5:
                self.add_quad(rim_mat, in_top[i], g_in_top[i], g_in_top[j], in_top[j])
                self.add_quad(mat_top, g_in_top[i], g_out_top[i], g_out_top[j], g_in_top[j])
                self.add_quad(rim_mat, g_out_top[i], out_top[i], out_top[j], g_out_top[j])
            else:
                self.add_quad(mat_top, in_top[i], out_top[i], out_top[j], in_top[j])

    def add_torus(
        self,
        mat_name: str,
        center: tuple[float, float, float],
        axis: tuple[float, float, float],
        major_r: float,
        minor_r: float,
        major_seg: int = 20,
        minor_seg: int = 8,
        minor_squash: float = 1.0,
    ) -> None:
        c = np.array(center, dtype=np.float64)
        u, v, w = orthonormal_basis(np.array(axis, dtype=np.float64))

        grid: list[list[np.ndarray]] = []
        for i in range(major_seg):
            theta = 2.0 * math.pi * i / major_seg
            radial = (math.cos(theta) * u) + (math.sin(theta) * v)
            ring_center = c + major_r * radial
            ring: list[np.ndarray] = []
            for k in range(minor_seg):
                phi = 2.0 * math.pi * k / minor_seg
                pt = ring_center + (minor_r * math.cos(phi)) * radial + (minor_r * minor_squash * math.sin(phi)) * w
                ring.append(pt)
            grid.append(ring)

        for i in range(major_seg):
            i2 = (i + 1) % major_seg
            for k in range(minor_seg):
                k2 = (k + 1) % minor_seg
                # Outward normal along radial/w
                self.add_quad(mat_name, grid[i][k], grid[i2][k], grid[i2][k2], grid[i][k2])

    def add_ellipsoid(
        self,
        mat_name: str,
        center: tuple[float, float, float],
        radii: tuple[float, float, float],
        lat_seg: int = 6,
        lon_seg: int = 10,
        hemisphere: bool = False,
        rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
        cap_base: bool = True,
    ) -> None:
        c = np.array(center, dtype=np.float64)
        rot = rotation_matrix_euler(*rot_euler)
        rx, ry, rz = radii

        lat_max = math.pi * 0.5 if hemisphere else math.pi
        rings: list[list[np.ndarray]] = []
        for i in range(lat_seg + 1):
            phi = (lat_max * i) / lat_seg  # 0 at top (+Y), pi/2 at equator, pi at bottom
            y = ry * math.cos(phi)
            sr = math.sin(phi)
            ring: list[np.ndarray] = []
            for j in range(lon_seg):
                theta = 2.0 * math.pi * j / lon_seg
                x = rx * sr * math.cos(theta)
                z = -rz * sr * math.sin(theta)  # CCW looking from +Y
                ring.append(c + rot @ np.array([x, y, z], dtype=np.float64))
            rings.append(ring)

        for i in range(lat_seg):
            for j in range(lon_seg):
                j2 = (j + 1) % lon_seg
                if i == 0:
                    self.add_tri(mat_name, rings[0][0], rings[1][j], rings[1][j2])
                elif not hemisphere and i == lat_seg - 1:
                    self.add_tri(mat_name, rings[i][j], rings[lat_seg][0], rings[i][j2])
                else:
                    self.add_quad(mat_name, rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2])

        if hemisphere and cap_base:
            base_center = c + rot @ np.array([0.0, 0.0, 0.0], dtype=np.float64)
            eq = rings[-1]
            for j in range(lon_seg):
                j2 = (j + 1) % lon_seg
                self.add_tri(mat_name, base_center, eq[j2], eq[j])

    def build_glb_bytes(self, allow_missing_textures: bool = False) -> bytes:
        used_materials = [m for m in self._materials if len(self._indices[m]) > 0]
        if not used_materials:
            raise ValueError(f"Model {self.name!r} has no triangles.")

        bin_chunks: list[bytes] = []
        buffer_views: list[dict[str, int]] = []
        accessors: list[dict[str, object]] = []
        primitives: list[dict[str, object]] = []
        gltf_materials: list[dict[str, object]] = []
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
            albedo_p = UNIT_PBR_CACHE_DIR / f"{texture_key}_albedo.png"
            normal_p = UNIT_PBR_CACHE_DIR / f"{texture_key}_normal.png"
            orm_p = UNIT_PBR_CACHE_DIR / f"{texture_key}_orm.png"
            if not (albedo_p.exists() and normal_p.exists() and orm_p.exists()):
                if allow_missing_textures:
                    return None
                raise FileNotFoundError(
                    f"Missing cached CC0 unit PBR textures for '{texture_key}' in {UNIT_PBR_CACHE_DIR}. "
                    "Run 'python tools/assets/fetch_cc0_pbr_textures.py' first (or pass --allow-missing-textures for debug)."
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

        for mat_idx, mat_name in enumerate(used_materials):
            spec = self._materials[mat_name]
            pos_arr = np.array(self._positions[mat_name], dtype="<f4")
            norm_arr = np.array(self._normals[mat_name], dtype="<f4")
            uv_arr = np.array(self._uvs[mat_name], dtype="<f4")
            tan_arr = np.array(self._tangents[mat_name], dtype="<f4")
            idx_list = self._indices[mat_name]
            v_count = pos_arr.shape[0]

            if not (np.all(np.isfinite(pos_arr)) and np.all(np.isfinite(norm_arr)) and
                    np.all(np.isfinite(uv_arr)) and np.all(np.isfinite(tan_arr))):
                raise ValueError(f"Non-finite vertex data in {self.name}:{mat_name}")

            if v_count <= 65535:
                idx_arr = np.array(idx_list, dtype="<u2")
                comp_type = 5123  # UNSIGNED_SHORT
            else:
                idx_arr = np.array(idx_list, dtype="<u4")
                comp_type = 5125  # UNSIGNED_INT

            pos_min = [float(x) for x in pos_arr.min(axis=0)]
            pos_max = [float(x) for x in pos_arr.max(axis=0)]

            bv_pos = append_buffer_data(pos_arr.tobytes(), 34962)
            bv_norm = append_buffer_data(norm_arr.tobytes(), 34962)
            bv_uv = append_buffer_data(uv_arr.tobytes(), 34962)
            bv_tan = append_buffer_data(tan_arr.tobytes(), 34962)
            bv_idx = append_buffer_data(idx_arr.tobytes(), 34963)

            acc_pos = len(accessors)
            accessors.append({
                "bufferView": bv_pos,
                "byteOffset": 0,
                "componentType": 5126,  # FLOAT
                "count": v_count,
                "type": "VEC3",
                "min": pos_min,
                "max": pos_max,
            })

            acc_norm = len(accessors)
            accessors.append({
                "bufferView": bv_norm,
                "byteOffset": 0,
                "componentType": 5126,
                "count": v_count,
                "type": "VEC3",
            })

            acc_uv = len(accessors)
            accessors.append({
                "bufferView": bv_uv,
                "byteOffset": 0,
                "componentType": 5126,
                "count": v_count,
                "type": "VEC2",
            })

            acc_tan = len(accessors)
            accessors.append({
                "bufferView": bv_tan,
                "byteOffset": 0,
                "componentType": 5126,
                "count": v_count,
                "type": "VEC4",
            })

            acc_idx = len(accessors)
            accessors.append({
                "bufferView": bv_idx,
                "byteOffset": 0,
                "componentType": comp_type,
                "count": int(idx_arr.size),
                "type": "SCALAR",
            })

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

            if spec.alpha < 1.0:
                mat_dict["alphaMode"] = "BLEND"
            if spec.double_sided:
                mat_dict["doubleSided"] = True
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

            gltf_materials.append(mat_dict)
            primitives.append({
                "attributes": {
                    "POSITION": acc_pos,
                    "NORMAL": acc_norm,
                    "TEXCOORD_0": acc_uv,
                    "TANGENT": acc_tan,
                },
                "indices": acc_idx,
                "material": mat_idx,
                "mode": 4,  # TRIANGLES
            })

        bin_bytes = b"".join(bin_chunks)
        gltf_doc: dict[str, object] = {
            "asset": {
                "version": "2.0",
                "generator": "Civitas Hybrid CC0 PBR GLB Generator (#72)",
            },
            "scene": 0,
            "scenes": [{"name": self.name, "nodes": [0]}],
            "nodes": [{"name": self.name, "mesh": 0}],
            "meshes": [{"name": f"{self.name}_mesh", "primitives": primitives}],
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
        json_pad = (-len(json_bytes)) % 4
        json_bytes += b" " * json_pad

        bin_pad = (-len(bin_bytes)) % 4
        bin_bytes += b"\x00" * bin_pad

        total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_bytes)
        header = struct.pack("<4sII", b"glTF", 2, total_len)
        json_chunk = struct.pack("<II", len(json_bytes), 0x4E4F534A) + json_bytes
        bin_chunk = struct.pack("<II", len(bin_bytes), 0x004E4942) + bin_bytes
        return header + json_chunk + bin_chunk


def register_common_faction_materials(b: GlbMeshBuilder) -> None:
    b.register_material(PbrMaterialSpec("cyan_glow", "#22E8FF", metallic=0.10, roughness=0.22, emissive_hex="#1FE6FF", emissive_strength=1.95))
    b.register_material(PbrMaterialSpec("cyan_rim", "#0F5B70", metallic=0.35, roughness=0.45, texture_key="metal", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("wood_warm", "#965B30", metallic=0.0, roughness=0.78, texture_key="wood", uv_scale=2.6))
    b.register_material(PbrMaterialSpec("wood_dark", "#5B3419", metallic=0.0, roughness=0.84, texture_key="wood", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("wood_cut", "#D4AE7A", metallic=0.0, roughness=0.80, texture_key="wood", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("cream_light", "#F5EEDB", metallic=0.0, roughness=0.84, texture_key="fabric", uv_scale=3.5))
    b.register_material(PbrMaterialSpec("cream_shade", "#DFD4BC", metallic=0.0, roughness=0.88, texture_key="fabric", uv_scale=3.5))
    b.register_material(PbrMaterialSpec("iron_dark", "#30363F", metallic=0.78, roughness=0.42, texture_key="metal", uv_scale=3.2))


def build_settler_wagon() -> GlbMeshBuilder:
    b = GlbMeshBuilder("settler_wagon")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("ox_hide", "#92522D", metallic=0.0, roughness=0.76, texture_key="fabric", uv_scale=4.0))
    b.register_material(PbrMaterialSpec("ox_dark", "#4F2712", metallic=0.0, roughness=0.84, texture_key="fabric", uv_scale=4.0))
    b.register_material(PbrMaterialSpec("ox_muzzle", "#E2C8A8", metallic=0.0, roughness=0.78, texture_key="fabric", uv_scale=4.0))
    b.register_material(PbrMaterialSpec("ox_horn", "#F5ECD4", metallic=0.0, roughness=0.45, texture_key="brass", uv_scale=3.5))
    b.register_material(PbrMaterialSpec("wagon_dark", "#251910", metallic=0.0, roughness=0.92, texture_key="wood", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("crate_wood", "#C48A4D", metallic=0.0, roughness=0.80, texture_key="wood", uv_scale=3.2))

    def add_braced_crate(center: tuple[float, float, float], size: tuple[float, float, float], yaw: float = 0.0) -> None:
        b.add_chamfered_box("crate_wood", center, size, bevel=0.006, rot_euler=(0.0, yaw, 0.0))
        sx, sy, sz = size
        # Raised dark timber frame borders + diagonal cross-brace on crate faces
        b.add_box("wood_dark", (center[0], center[1] + sy * 0.46, center[2]), (sx * 1.04, sy * 0.10, sz * 1.04), rot_euler=(0.0, yaw, 0.0))
        b.add_box("wood_dark", (center[0], center[1] - sy * 0.46, center[2]), (sx * 1.04, sy * 0.10, sz * 1.04), rot_euler=(0.0, yaw, 0.0))
        b.add_box("wood_dark", center, (sx * 1.04, sy * 0.12, sz * 0.22), rot_euler=(0.65, yaw, 0.0))
        b.add_box("wood_dark", center, (sx * 0.22, sy * 0.12, sz * 1.04), rot_euler=(0.0, yaw, 0.65))

    # Glowing cyan faction base ring encircling the wagon + oxen team
    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.02, 0.0, 0.0), 0.36, 0.45, 0.008, 0.028, segments=32, rim_width=0.016)

    wx_center = -0.15  # Wagon bed shifted slightly West so oxen + yoke sit cleanly inside ring
    bed_y = 0.148

    # 4 spoked wooden wheels (8 spokes, wooden felloe, iron tire, prominent glowing cyan hub caps)
    wheel_specs = [
        (wx_center - 0.135, -0.158, 0.114),
        (wx_center - 0.135, 0.158, 0.114),
        (wx_center + 0.135, -0.158, 0.098),
        (wx_center + 0.135, 0.158, 0.098),
    ]
    for wx, wz, wr in wheel_specs:
        b.add_torus("iron_dark", (wx, wr, wz), (0.0, 0.0, 1.0), wr - 0.013, 0.013, major_seg=16, minor_seg=6, minor_squash=1.45)
        b.add_torus("wood_warm", (wx, wr, wz), (0.0, 0.0, 1.0), wr - 0.026, 0.012, major_seg=16, minor_seg=6, minor_squash=1.35)
        for s in range(8):
            ang = s * math.pi / 4.0
            sx = wx + (wr - 0.028) * math.cos(ang)
            sy = wr + (wr - 0.028) * math.sin(ang)
            b.add_prism("wood_dark", (wx, wr, wz), (sx, sy, wz), 0.008, 0.007, sides=5)
        # Inner wooden hub collar + glowing cyan hub cap on outside face
        z_sign = 1.0 if wz > 0 else -1.0
        b.add_prism("wood_dark", (wx, wr, wz - z_sign * 0.016), (wx, wr, wz + z_sign * 0.020), 0.032, 0.028, sides=10)
        b.add_prism("cyan_glow", (wx, wr, wz + z_sign * 0.018), (wx, wr, wz + z_sign * 0.028), 0.024, 0.020, sides=10)

    # Axles + wooden wagon bed & flared side rails
    b.add_prism("wood_dark", (wx_center - 0.135, 0.108, -0.165), (wx_center - 0.135, 0.108, 0.165), 0.014, 0.014, sides=6)
    b.add_prism("wood_dark", (wx_center + 0.135, 0.094, -0.165), (wx_center + 0.135, 0.094, 0.165), 0.014, 0.014, sides=6)
    b.add_chamfered_box("wood_dark", (wx_center, bed_y - 0.02, 0.0), (0.44, 0.036, 0.25), bevel=0.006)
    b.add_chamfered_box("wood_warm", (wx_center, bed_y + 0.02, 0.0), (0.46, 0.042, 0.27), bevel=0.008)

    # Flared side rails, vertical posts, cyan tech-trim inlays, front corner cyan braces & side storage chest
    for side in (-1.0, 1.0):
        b.add_chamfered_box("wood_warm", (wx_center, bed_y + 0.072, side * 0.130), (0.46, 0.078, 0.022), bevel=0.005)
        b.add_box("cyan_glow", (wx_center - 0.01, bed_y + 0.074, side * 0.143), (0.38, 0.016, 0.007))
        # Front vertical cyan corner accent & rear lantern bezel
        b.add_box("cyan_glow", (wx_center + 0.225, bed_y + 0.068, side * 0.105), (0.014, 0.065, 0.018))
        b.add_prism("cyan_glow", (wx_center - 0.235, bed_y + 0.088, side * 0.125), (wx_center - 0.255, bed_y + 0.088, side * 0.125), 0.018, 0.014, sides=8)
        for px in (-0.20, -0.07, 0.06, 0.19):
            b.add_box("wood_dark", (wx_center + px, bed_y + 0.075, side * 0.136), (0.022, 0.096, 0.024))

    # Side-mounted tool/supply chest with cyan trim stripe on starboard (+Z) & port (-Z)
    for side in (-1.0, 1.0):
        b.add_chamfered_box("wood_warm", (wx_center - 0.03, bed_y + 0.055, side * 0.162), (0.11, 0.055, 0.044), bevel=0.005)
        b.add_box("cyan_glow", (wx_center - 0.03, bed_y + 0.055, side * 0.185), (0.095, 0.012, 0.005))

    # Front dashboard & footboard
    b.add_chamfered_box("wood_warm", (wx_center + 0.225, bed_y + 0.068, 0.0), (0.022, 0.076, 0.25), bevel=0.005)

    # Stacked braced cargo crates inside front bay & visible under front canopy arch
    add_braced_crate((wx_center + 0.155, bed_y + 0.078, -0.055), (0.085, 0.078, 0.085), yaw=0.06)
    add_braced_crate((wx_center + 0.150, bed_y + 0.074, 0.055), (0.082, 0.072, 0.082), yaw=-0.10)
    add_braced_crate((wx_center + 0.055, bed_y + 0.082, -0.015), (0.092, 0.084, 0.096), yaw=0.04)
    add_braced_crate((wx_center + 0.050, bed_y + 0.164, 0.005), (0.076, 0.070, 0.080), yaw=-0.08)

    # Multi-segment curved arched cream canvas canopy (7 segments, organic faceted low-poly cloth)
    x_ribs = np.linspace(wx_center - 0.22, wx_center + 0.125, 7)
    arch_samples = 9
    arch_angles = np.linspace(-0.47 * math.pi, 0.47 * math.pi, arch_samples)
    canopy_rings: list[list[np.ndarray]] = []
    for r_idx, rx in enumerate(x_ribs):
        flare = 0.020 if r_idx in (0, len(x_ribs) - 1) else 0.0
        ring: list[np.ndarray] = []
        for a_idx, ang in enumerate(arch_angles):
            scallop = -0.012 * abs(math.sin(r_idx * 1.15)) if a_idx in (0, arch_samples - 1) else 0.0
            rad_z = 0.150 + flare
            rad_y = 0.232 + flare * 0.85 + scallop
            z = rad_z * math.sin(ang)
            y = (bed_y + 0.092) + rad_y * math.cos(ang)
            # Subtle organic cloth facet ripple matching hero reference
            if 0 < a_idx < arch_samples - 1 and 0 < r_idx < len(x_ribs) - 1:
                y += 0.008 * math.cos(r_idx * 2.1 + a_idx * 1.7)
            ring.append(np.array([rx, y, z], dtype=np.float64))
        canopy_rings.append(ring)

    for i in range(len(canopy_rings) - 1):
        r0 = canopy_rings[i]
        r1 = canopy_rings[i + 1]
        for k in range(len(arch_angles) - 1):
            mat = "cream_light" if 2 <= k <= 5 else "cream_shade"
            b.add_tri_quad(mat, r0[k], r0[k + 1], r1[k + 1], r1[k])
            in_off = np.array([0.0, -0.010, 0.0])
            b.add_tri_quad("cream_shade", r1[k] + in_off, r1[k + 1] + in_off, r0[k + 1] + in_off, r0[k] + in_off)

    # Raised wooden/canvas rib bands over canopy
    for r_idx in (0, 2, 4, 6):
        ring = canopy_rings[r_idx]
        for k in range(len(ring) - 1):
            b.add_prism("cream_shade", tuple(ring[k]), tuple(ring[k + 1]), 0.009, 0.009, sides=5, cap0=False, cap1=False)

    # Dark interior backing inside rear of canopy
    b.add_box("wagon_dark", (wx_center - 0.10, bed_y + 0.17, 0.0), (0.04, 0.16, 0.19))

    # Hitch tongue + wooden double yoke
    b.add_prism("wood_dark", (wx_center + 0.21, 0.135, 0.0), (0.31, 0.175, 0.0), 0.015, 0.012, sides=6)
    b.add_chamfered_box("wood_warm", (0.295, 0.215, 0.0), (0.036, 0.036, 0.29), bevel=0.006)
    for oz in (-0.105, 0.105):
        b.add_box("wood_dark", (0.295, 0.175, oz - 0.036), (0.014, 0.075, 0.014))
        b.add_box("wood_dark", (0.295, 0.175, oz + 0.036), (0.014, 0.075, 0.014))

    # 2 sculpted low-poly oxen pulling East (+X) with pale muzzles & curved horns
    for idx, oz in enumerate((-0.105, 0.105)):
        ox_x = 0.235
        b.add_ellipsoid("ox_hide", (ox_x, 0.145, oz), (0.118, 0.074, 0.058), lat_seg=5, lon_seg=8, hemisphere=False)
        b.add_ellipsoid("ox_hide", (ox_x + 0.055, 0.170, oz), (0.054, 0.054, 0.052), lat_seg=4, lon_seg=8, hemisphere=False)
        b.add_prism("ox_hide", (ox_x + 0.08, 0.165, oz), (ox_x + 0.145, 0.185, oz), 0.048, 0.038, sides=7)
        b.add_chamfered_box("ox_hide", (ox_x + 0.162, 0.172, oz), (0.072, 0.062, 0.054), bevel=0.012, rot_euler=(0.0, 0.0, -0.35))
        # Pale tan muzzle matching Andreas's hero reference
        b.add_chamfered_box("ox_muzzle", (ox_x + 0.204, 0.153, oz), (0.036, 0.036, 0.040), bevel=0.008, rot_euler=(0.0, 0.0, -0.35))
        # Ears & curved ivory horns
        for side in (-1.0, 1.0):
            b.add_box("ox_dark", (ox_x + 0.146, 0.184, oz + side * 0.034), (0.016, 0.012, 0.022), rot_euler=(side * 0.3, 0.0, 0.0))
            h_base = (ox_x + 0.155, 0.202, oz + side * 0.026)
            h_mid = (ox_x + 0.162, 0.228, oz + side * 0.056)
            h_tip = (ox_x + 0.185, 0.248, oz + side * 0.046)
            b.add_prism("ox_horn", h_base, h_mid, 0.011, 0.007, sides=5)
            b.add_prism("ox_horn", h_mid, h_tip, 0.007, 0.002, sides=5)
        stride = 0.014 if idx == 0 else -0.014
        for lx, lz, s in [
            (ox_x + 0.065 + stride, oz - 0.030, 1),
            (ox_x + 0.065 - stride, oz + 0.030, -1),
            (ox_x - 0.065 - stride, oz - 0.030, -1),
            (ox_x - 0.065 + stride, oz + 0.030, 1),
        ]:
            b.add_prism("ox_dark", (lx, 0.0, lz), (lx - 0.008 * s, 0.105, lz), 0.013, 0.019, sides=5)
        b.add_prism("ox_dark", (ox_x - 0.105, 0.165, oz), (ox_x - 0.138, 0.092, oz), 0.007, 0.004, sides=4)

    return b


def build_pioneer_camp() -> GlbMeshBuilder:
    b = GlbMeshBuilder("pioneer_camp")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("tent_interior", "#1E1612", metallic=0.0, roughness=0.95, texture_key="fabric", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("stone_hearth", "#6F7883", metallic=0.0, roughness=0.88, texture_key="stone", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("ember_glow", "#FF7F1F", metallic=0.0, roughness=0.40, emissive_hex="#FF6A14", emissive_strength=1.80))
    b.register_material(PbrMaterialSpec("gold_trim", "#E6B43A", metallic=0.75, roughness=0.35, texture_key="brass", uv_scale=3.4))

    # Glowing cyan camp perimeter ring
    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.39, 0.48, 0.008, 0.028, segments=28, rim_width=0.018)

    # Pitched A-frame cream canvas tent (-X, -Z quadrant)
    tx, tz = -0.10, -0.05
    b.add_chamfered_box("wood_dark", (tx, 0.015, tz), (0.44, 0.028, 0.38), bevel=0.006)
    x0, x1 = tx - 0.21, tx + 0.21
    z0, z1 = tz - 0.18, tz + 0.18
    yb, yp = 0.025, 0.345
    t = 0.014  # canvas shell thickness

    n0 = np.array([x0, yb, z0])
    n1 = np.array([x1, yb, z0])
    s0 = np.array([x0, yb, z1])
    s1 = np.array([x1, yb, z1])
    r0 = np.array([x0, yp, tz])
    r1 = np.array([x1, yp, tz])

    # Outer tent slopes
    b.add_quad("cream_light", n0, r0, r1, n1)
    b.add_quad("cream_shade", s1, r1, r0, s0)
    # Inner slopes
    b.add_quad("cream_shade", n1 + [0, -t, t], r1 + [0, -t, 0], r0 + [0, -t, 0], n0 + [0, -t, t])
    b.add_quad("cream_shade", s0 + [0, -t, -t], r0 + [0, -t, 0], r1 + [0, -t, 0], s1 + [0, -t, -t])
    # Back gable closed, front (+X) open with interior dark backdrop & rolled flaps
    b.add_tri("cream_shade", n0, s0, r0)
    b.add_tri("tent_interior", np.array([tx + 0.04, yb, z0 + 0.04]), np.array([tx + 0.04, yp - 0.05, tz]), np.array([tx + 0.04, yb, z1 - 0.04]))
    b.add_prism("cream_light", tuple(s1), tuple(r1), 0.016, 0.010, sides=5)
    b.add_prism("cream_light", tuple(n1), tuple(r1), 0.016, 0.010, sides=5)
    # Wooden ridge pole & upright poles + corner stakes
    b.add_prism("wood_warm", (x0 - 0.04, yp + 0.01, tz), (x1 + 0.04, yp + 0.01, tz), 0.016, 0.016, sides=6)
    b.add_prism("wood_dark", (x0, yb, tz), (x0, yp + 0.02, tz), 0.014, 0.012, sides=6)
    b.add_prism("wood_dark", (x1, yb, tz), (x1, yp + 0.02, tz), 0.014, 0.012, sides=6)
    for sx, sz in [(x0 - 0.03, z0 - 0.03), (x1 + 0.03, z0 - 0.03), (x0 - 0.03, z1 + 0.03), (x1 + 0.03, z1 + 0.03)]:
        b.add_prism("wood_dark", (sx, 0.0, sz), (sx, 0.055, sz), 0.008, 0.004, sides=5)

    # Tall flagpole with fluttering glowing cyan banner & spear finial
    px, pz = 0.22, -0.17
    b.add_prism("wood_warm", (px, 0.0, pz), (px, 0.72, pz), 0.019, 0.013, sides=7)
    # Crossbar & gold end-knobs
    b.add_prism("wood_dark", (px - 0.01, 0.65, pz - 0.085), (px - 0.01, 0.65, pz + 0.085), 0.010, 0.010, sides=6)
    b.add_ellipsoid("gold_trim", (px - 0.01, 0.65, pz - 0.09), (0.016, 0.016, 0.016), lat_seg=4, lon_seg=6, hemisphere=False)
    b.add_ellipsoid("gold_trim", (px - 0.01, 0.65, pz + 0.09), (0.016, 0.016, 0.016), lat_seg=4, lon_seg=6, hemisphere=False)
    # Glowing cyan spear finial
    b.add_prism("cyan_glow", (px, 0.71, pz), (px, 0.80, pz), 0.020, 0.0, sides=4)
    b.add_prism("cyan_glow", (px, 0.71, pz), (px, 0.68, pz), 0.020, 0.0, sides=4)

    # 3D sculpted fluttering swallowtail banner (hangs along Z from crossbar with wave in X)
    z_vals = [-0.072, 0.0, 0.072]
    y_rows = [0.64, 0.54, 0.45, 0.38]
    front_grid = []
    back_grid = []
    for r_i, yy in enumerate(y_rows):
        fg_row = []
        bg_row = []
        wave = 0.026 * math.sin(r_i * 1.15)
        for c_i, zz in enumerate(z_vals):
            y_cur = yy - (0.035 if (r_i == 3 and c_i == 1) else 0.0)
            if r_i == 3 and c_i != 1:
                y_cur -= 0.045  # swallowtail fork tips
            fg_row.append(np.array([px + 0.018 + wave, y_cur, pz + zz]))
            bg_row.append(np.array([px + 0.004 + wave, y_cur, pz + zz]))
        front_grid.append(fg_row)
        back_grid.append(bg_row)

    for r_i in range(3):
        for c_i in range(2):
            b.add_quad("cyan_glow", front_grid[r_i][c_i], front_grid[r_i][c_i + 1], front_grid[r_i + 1][c_i + 1], front_grid[r_i + 1][c_i])
            b.add_quad("cyan_glow", back_grid[r_i][c_i + 1], back_grid[r_i][c_i], back_grid[r_i + 1][c_i], back_grid[r_i + 1][c_i + 1])

    # Stacked chamfered cylindrical timber logs (+X, +Z)
    lx, lz = 0.16, 0.16
    log_positions = [
        (0.028, -0.055), (0.028, 0.0), (0.028, 0.055),
        (0.076, -0.027), (0.076, 0.027),
        (0.122, 0.0),
    ]
    for ly, dz in log_positions:
        p_a = (lx - 0.11, ly, lz + dz)
        p_b = (lx + 0.11, ly, lz + dz)
        b.add_prism("wood_warm", p_a, p_b, 0.027, 0.027, sides=7, cap0=False, cap1=False)
        b.add_prism("wood_cut", (lx - 0.112, ly, lz + dz), (lx - 0.105, ly, lz + dz), 0.023, 0.027, sides=7, cap1=False)
        b.add_prism("wood_cut", (lx + 0.105, ly, lz + dz), (lx + 0.112, ly, lz + dz), 0.027, 0.023, sides=7, cap0=False)

    # Supply crate + stone campfire hearth
    b.add_chamfered_box("wood_warm", (-0.22, 0.055, 0.19), (0.11, 0.095, 0.11), bevel=0.008, rot_euler=(0.0, 0.25, 0.0))
    b.add_box("wood_dark", (-0.22, 0.055, 0.19), (0.116, 0.018, 0.116), rot_euler=(0.0, 0.25, 0.0))

    fx, fz = 0.19, 0.01
    for i in range(6):
        ang = i * math.pi / 3.0
        b.add_chamfered_box("stone_hearth", (fx + 0.052 * math.cos(ang), 0.020, fz + 0.052 * math.sin(ang)), (0.034, 0.028, 0.034), bevel=0.007, rot_euler=(0.0, ang, 0.0))
    b.add_prism("ember_glow", (fx, 0.015, fz), (fx, 0.085, fz), 0.036, 0.004, sides=5)

    # Warm glowing camp lantern suspended from front ridge pole
    b.add_box("wood_dark", (x1 + 0.02, yp - 0.02, tz), (0.012, 0.045, 0.012))
    b.add_ellipsoid("ember_glow", (x1 + 0.02, yp - 0.055, tz), (0.022, 0.026, 0.022), lat_seg=4, lon_seg=6, hemisphere=False)

    return b


def build_ancient_city() -> GlbMeshBuilder:
    b = GlbMeshBuilder("ancient_city")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("stone_light", "#C5CBD4", metallic=0.0, roughness=0.82, texture_key="stone", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("stone_mid", "#9EA6B2", metallic=0.0, roughness=0.86, texture_key="stone", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("stone_dark", "#6E7682", metallic=0.0, roughness=0.88, texture_key="stone", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("plaza_sand", "#D9C7A3", metallic=0.0, roughness=0.90, texture_key="stone", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("roof_terra", "#CC4A30", metallic=0.0, roughness=0.72, texture_key="roof", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("roof_orange", "#E06D2B", metallic=0.0, roughness=0.72, texture_key="roof", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("roof_ochre", "#DFA02A", metallic=0.0, roughness=0.72, texture_key="roof", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("roof_plum", "#804A6E", metallic=0.0, roughness=0.74, texture_key="roof", uv_scale=4.2))
    b.register_material(PbrMaterialSpec("foliage_green", "#368E32", metallic=0.0, roughness=0.82, texture_key="moss", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("window_warm", "#FFE28A", metallic=0.05, roughness=0.25, emissive_hex="#FFD166", emissive_strength=1.55))

    # Glowing cyan city ring
    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.46, 0.55, 0.008, 0.028, segments=32, rim_width=0.018)

    # Courtyard cobblestone base pad
    b.add_prism("plaza_sand", (0.0, 0.0, 0.0), (0.0, 0.022, 0.0), 0.41, 0.40, sides=8, rot_offset=math.pi / 8.0)

    # Octagonal fortified stone wall + 8 corner watchtowers + crenellations
    wall_r = 0.39
    corners: list[tuple[float, float]] = []
    for i in range(8):
        ang = (2.0 * math.pi * i / 8.0) + (math.pi / 8.0)
        cx, cz = wall_r * math.cos(ang), wall_r * math.sin(ang)
        corners.append((cx, cz))

    # Wall segments (leave segment 1->2 at +Z south-front as arched city gate!)
    for i in range(8):
        j = (i + 1) % 8
        x0, z0 = corners[i]
        x1, z1 = corners[j]
        mx, mz = (x0 + x1) * 0.5, (z0 + z1) * 0.5
        dx, dz = x1 - x0, z1 - z0
        seg_len = math.hypot(dx, dz)
        yaw = -math.atan2(dz, dx)

        if i == 1:
            # City Gatehouse facing +Z
            b.add_chamfered_box("stone_mid", (mx - 0.095, 0.08, mz), (0.08, 0.16, 0.068), bevel=0.007)
            b.add_chamfered_box("stone_mid", (mx + 0.095, 0.08, mz), (0.08, 0.16, 0.068), bevel=0.007)
            b.add_chamfered_box("stone_light", (mx, 0.155, mz), (0.24, 0.045, 0.072), bevel=0.006)
            b.add_box("wood_dark", (mx, 0.065, mz), (0.095, 0.11, 0.026))
            b.add_box("cyan_glow", (mx - 0.095, 0.155, mz + 0.036), (0.022, 0.022, 0.012))
            b.add_box("cyan_glow", (mx + 0.095, 0.155, mz + 0.036), (0.022, 0.022, 0.012))
            for m_off in (-0.09, -0.03, 0.03, 0.09):
                b.add_box("stone_light", (mx + m_off, 0.19, mz), (0.032, 0.028, 0.056))
            continue

        b.add_chamfered_box("stone_mid", (mx, 0.068, mz), (seg_len - 0.03, 0.135, 0.048), bevel=0.005, rot_euler=(0.0, yaw, 0.0))
        # Battlement merlons along parapet
        for t_s in (-0.09, 0.0, 0.09):
            ux, uz = dx / seg_len, dz / seg_len
            b.add_box("stone_light", (mx + ux * t_s, 0.148, mz + uz * t_s), (0.034, 0.026, 0.042), rot_euler=(0.0, yaw, 0.0))

    # Corner watchtowers with crenellations
    for i, (cx, cz) in enumerate(corners):
        th = 0.21 if i in (1, 2) else 0.18
        b.add_chamfered_box("stone_light", (cx, th * 0.5, cz), (0.076, th, 0.076), bevel=0.008)
        b.add_chamfered_box("stone_mid", (cx, th + 0.015, cz), (0.088, 0.028, 0.088), bevel=0.005)
        for mx in (-0.028, 0.028):
            for mz in (-0.028, 0.028):
                b.add_box("stone_light", (cx + mx, th + 0.038, cz + mz), (0.020, 0.022, 0.020))

    # Central elevated Keep / Citadel (shifted slightly North -Z)
    kx, kz = 0.0, -0.13
    b.add_chamfered_box("stone_dark", (kx, 0.07, kz), (0.28, 0.14, 0.22), bevel=0.010)
    b.add_chamfered_box("stone_mid", (kx, 0.22, kz), (0.22, 0.18, 0.18), bevel=0.010)
    b.add_chamfered_box("stone_light", (kx, 0.38, kz), (0.14, 0.18, 0.14), bevel=0.008)
    b.add_chamfered_box("stone_light", (kx, 0.485, kz), (0.17, 0.035, 0.17), bevel=0.006)
    for mx in (-0.062, 0.0, 0.062):
        for mz in (-0.062, 0.062):
            b.add_box("stone_light", (kx + mx, 0.515, kz + mz), (0.028, 0.028, 0.028))
    for mx in (-0.062, 0.062):
        b.add_box("stone_light", (kx + mx, 0.515, kz), (0.028, 0.028, 0.028))
    # Citadel spire & cyan banner + warm illuminated keep windows
    b.add_box("window_warm", (kx, 0.25, kz + 0.094), (0.095, 0.032, 0.010))
    b.add_box("window_warm", (kx, 0.39, kz + 0.074), (0.065, 0.030, 0.010))
    b.add_prism("roof_terra", (kx, 0.495, kz), (kx, 0.61, kz), 0.075, 0.005, sides=4, rot_offset=math.pi / 4.0)
    b.add_prism("wood_warm", (kx, 0.60, kz), (kx, 0.77, kz), 0.009, 0.006, sides=5)
    b.add_box("cyan_glow", (kx + 0.065, 0.72, kz), (0.12, 0.065, 0.012))

    # 7 colorful terracotta-roofed low-poly houses around central plaza
    houses = [
        (-0.20, 0.06, 0.11, 0.085, 0.09, 0.15, "roof_terra"),
        (0.20, 0.05, 0.10, 0.090, 0.085, -0.22, "roof_orange"),
        (-0.16, 0.21, 0.105, 0.080, 0.085, -0.10, "roof_ochre"),
        (0.16, 0.20, 0.105, 0.082, 0.085, 0.14, "roof_terra"),
        (-0.23, -0.09, 0.095, 0.078, 0.082, 0.35, "roof_plum"),
        (0.23, -0.09, 0.095, 0.084, 0.082, -0.35, "roof_ochre"),
        (-0.04, 0.16, 0.090, 0.072, 0.075, 0.05, "roof_orange"),
    ]
    for hx, hz, w, h, d, yaw, rmat in houses:
        b.add_chamfered_box("cream_light", (hx, 0.022 + h * 0.5, hz), (w, h, d), bevel=0.005, rot_euler=(0.0, yaw, 0.0))
        # Pitched gable roof via tapered prism
        b.add_prism(rmat, (hx, 0.022 + h, hz), (hx, 0.022 + h + 0.070, hz), max(w, d) * 0.72, 0.008, sides=4, rot_offset=yaw + math.pi / 4.0)
        b.add_box("window_warm", (hx, 0.022 + h * 0.55, hz), (w * 1.03, 0.018, d * 0.45), rot_euler=(0.0, yaw, 0.0))

    # Miniature lush green shrubs outside/inside walls
    for sx, sz, sr in [(-0.43, 0.22, 0.036), (0.43, -0.18, 0.034), (0.04, 0.05, 0.028)]:
        b.add_prism("wood_dark", (sx, 0.0, sz), (sx, 0.03, sz), 0.008, 0.006, sides=5)
        b.add_ellipsoid("foliage_green", (sx, 0.05, sz), (sr, sr * 1.15, sr), lat_seg=4, lon_seg=7, hemisphere=False)

    return b


def build_border_crossing() -> GlbMeshBuilder:
    b = GlbMeshBuilder("border_crossing")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("stone_pier", "#939DA8", metallic=0.0, roughness=0.82, texture_key="stone", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("steel_slate", "#2E3C4F", metallic=0.68, roughness=0.38, texture_key="metal", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("road_cobble", "#8D826E", metallic=0.0, roughness=0.88, texture_key="stone", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("barrier_red", "#DB3B30", metallic=0.10, roughness=0.45, texture_key="metal", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("barrier_white", "#F4EFE6", metallic=0.05, roughness=0.50, texture_key="metal", uv_scale=3.6))
    b.register_material(PbrMaterialSpec("beacon_teal", "#26F7D0", metallic=0.10, roughness=0.18, emissive_hex="#22F5CD", emissive_strength=2.55))

    # Cobbled road pad spanning X (-0.48..+0.48)
    b.add_chamfered_box("road_cobble", (0.0, 0.015, 0.0), (0.96, 0.030, 0.38), bevel=0.010)
    # Stone curb borders along road edges
    b.add_chamfered_box("stone_pier", (0.0, 0.028, -0.20), (0.92, 0.036, 0.045), bevel=0.007)
    b.add_chamfered_box("stone_pier", (0.0, 0.028, 0.20), (0.92, 0.036, 0.045), bevel=0.007)
    # Glowing cyan transit threshold strip across road center
    b.add_box("beacon_teal", (0.0, 0.032, 0.0), (0.065, 0.008, 0.34))

    # Flanking stone & steel watch-pylons on North (-Z) and South (+Z) matching 1a/1b glowing gate
    for sz in (-0.31, 0.31):
        # Stepped stone base plinth
        b.add_chamfered_box("stone_pier", (0.0, 0.055, sz), (0.24, 0.11, 0.22), bevel=0.012)
        # Main fortified stone & steel tower pier
        b.add_chamfered_box("stone_pier", (0.0, 0.23, sz), (0.16, 0.26, 0.16), bevel=0.010)
        b.add_chamfered_box("steel_slate", (0.0, 0.25, sz), (0.175, 0.09, 0.175), bevel=0.008)
        # Upper steel watch cap + glowing cyan beacon lantern
        b.add_chamfered_box("steel_slate", (0.0, 0.40, sz), (0.19, 0.055, 0.19), bevel=0.008)
        b.add_prism("beacon_teal", (0.0, 0.43, sz), (0.0, 0.51, sz), 0.054, 0.040, sides=6)
        b.add_prism("steel_slate", (0.0, 0.51, sz), (0.0, 0.555, sz), 0.058, 0.012, sides=6)
        # Cyan vertical portal ribs facing road & outer faces
        b.add_box("cyan_glow", (0.0, 0.24, sz + (-0.090 if sz > 0 else 0.090)), (0.032, 0.24, 0.014))
        b.add_box("cyan_glow", (0.088, 0.24, sz), (0.012, 0.22, 0.026))
        b.add_box("cyan_glow", (-0.088, 0.24, sz), (0.012, 0.22, 0.026))

    # Overhead steel & stone gatehouse arch spanning across the road with bright glowing cyan trim
    b.add_chamfered_box("steel_slate", (0.0, 0.455, 0.0), (0.14, 0.075, 0.68), bevel=0.010)
    b.add_chamfered_box("stone_pier", (0.0, 0.505, 0.0), (0.11, 0.040, 0.50), bevel=0.007)
    b.add_box("beacon_teal", (0.0, 0.430, 0.0), (0.152, 0.020, 0.50))
    b.add_box("cyan_glow", (0.0, 0.526, 0.0), (0.045, 0.014, 0.44))
    # Angled knee-braces supporting arch
    for sz in (-0.21, 0.21):
        sign = 1.0 if sz > 0 else -1.0
        b.add_prism("steel_slate", (0.0, 0.32, sz + sign * 0.06), (0.0, 0.44, sz - sign * 0.06), 0.026, 0.022, sides=4)

    # Striped checkpoint barrier arms on hinge posts (one slightly raised, one lowering)
    for bx, bz, pitch in [(-0.14, -0.17, 0.18), (0.14, 0.17, -0.05)]:
        side = 1.0 if bz < 0 else -1.0
        b.add_chamfered_box("steel_slate", (bx, 0.085, bz), (0.055, 0.13, 0.055), bevel=0.007)
        # Boom segments alternating red & white
        for seg in range(5):
            t0 = seg * 0.065
            t1 = (seg + 1) * 0.065
            p0 = (bx, 0.13 + t0 * math.sin(abs(pitch)), bz + side * t0 * math.cos(abs(pitch)))
            p1 = (bx, 0.13 + t1 * math.sin(abs(pitch)), bz + side * t1 * math.cos(abs(pitch)))
            mat = "barrier_red" if seg % 2 == 0 else "barrier_white"
            b.add_prism(mat, p0, p1, 0.013, 0.011, sides=6)

    return b


def build_pine_cluster() -> GlbMeshBuilder:
    b = GlbMeshBuilder("pine_cluster")
    b.register_material(PbrMaterialSpec("trunk_brown", "#5C3A21", metallic=0.0, roughness=0.88, texture_key="bark", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("pine_deep", "#1B5E20", metallic=0.0, roughness=0.80, texture_key="moss", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("pine_mid", "#257029", metallic=0.0, roughness=0.78, texture_key="moss", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("pine_bright", "#2E8533", metallic=0.0, roughness=0.75, texture_key="moss", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("moss_stone", "#6A757E", metallic=0.0, roughness=0.86, texture_key="stone", uv_scale=2.4))

    # 4 varied multi-tiered faceted pine trees (3 stacked rotated cones per tree)
    trees = [
        (-0.22, -0.15, 0.56, 0.19, 0.15, ("pine_deep", "pine_mid", "pine_bright")),
        (0.21, -0.17, 0.46, 0.16, 0.55, ("pine_mid", "pine_bright", "pine_bright")),
        (0.02, 0.21, 0.61, 0.21, 0.90, ("pine_deep", "pine_mid", "pine_bright")),
        (-0.21, 0.19, 0.39, 0.14, 1.35, ("pine_mid", "pine_mid", "pine_bright")),
    ]
    for tx, tz, height, radius, base_rot, mats in trees:
        trunk_h = height * 0.24
        b.add_prism("trunk_brown", (tx, 0.0, tz), (tx, trunk_h, tz), radius * 0.20, radius * 0.14, sides=6, rot_offset=base_rot)

        tiers = [
            (trunk_h * 0.78, height * 0.44, radius, base_rot, mats[0]),
            (trunk_h * 0.78 + height * 0.24, height * 0.38, radius * 0.78, base_rot + 0.38, mats[1]),
            (trunk_h * 0.78 + height * 0.46, height * 0.34, radius * 0.54, base_rot + 0.76, mats[2]),
        ]
        for y0, th, tr, rot, mat in tiers:
            b.add_prism(mat, (tx, y0, tz), (tx, y0 + th, tz), tr, 0.002, sides=6, rot_offset=rot)

    # Small mossy ground stones
    b.add_chamfered_box("moss_stone", (0.24, 0.022, 0.15), (0.09, 0.045, 0.08), bevel=0.014, rot_euler=(0.1, 0.4, 0.05))
    b.add_chamfered_box("moss_stone", (-0.04, 0.018, -0.24), (0.07, 0.036, 0.07), bevel=0.012, rot_euler=(-0.05, 0.9, 0.08))
    return b


def build_mountain_peak() -> GlbMeshBuilder:
    b = GlbMeshBuilder("mountain_peak")
    b.register_material(PbrMaterialSpec("slate_dark", "#4C5663", metallic=0.02, roughness=0.88, texture_key="stone", uv_scale=1.8))
    b.register_material(PbrMaterialSpec("slate_mid", "#616D7D", metallic=0.02, roughness=0.84, texture_key="stone", uv_scale=1.8))
    b.register_material(PbrMaterialSpec("snow_cap", "#E4ECF5", metallic=0.0, roughness=0.68, texture_key="fabric", uv_scale=2.2, normal_scale=0.35))

    def build_sculpted_peak(
        cx: float,
        cz: float,
        base_r: float,
        height: float,
        snow_ratio: float,
        phase: float,
        sides: int = 9,
    ) -> None:
        """Builds an organic jagged low-poly mountain massif with irregular ridges and angled snowline."""
        # Rings: base (y=0), lower-buttress, mid-ridge, snowline, upper-snow, apex
        ring_defs = [
            (0.0, 1.00, 0.14),
            (0.28 * height, 0.76, 0.18),
            (snow_ratio * height, 0.46, 0.16),
            ((snow_ratio + (1.0 - snow_ratio) * 0.48) * height, 0.22, 0.10),
        ]
        rings: list[list[np.ndarray]] = []
        for r_idx, (ry, r_scale, jitter_amp) in enumerate(ring_defs):
            pts: list[np.ndarray] = []
            for i in range(sides):
                ang = (2.0 * math.pi * i / sides) + phase
                # Jagged ridge lobes (3-fold & 5-fold harmonics)
                ridge = 1.0 + jitter_amp * math.cos(3.0 * ang + phase) + (jitter_amp * 0.55) * math.sin(5.0 * ang - phase)
                rad = base_r * r_scale * ridge
                # Natural jagged snowline variation
                y_var = 0.0
                if r_idx == 2:
                    y_var = height * 0.07 * math.sin(3.0 * ang + phase * 1.7)
                elif r_idx == 1:
                    y_var = height * 0.05 * math.cos(4.0 * ang - phase)
                pts.append(np.array([cx + rad * math.cos(ang), max(0.0, ry + y_var), cz - rad * math.sin(ang)], dtype=np.float64))
            rings.append(pts)

        apex = np.array([cx + 0.03 * base_r * math.cos(phase), height, cz - 0.03 * base_r * math.sin(phase)], dtype=np.float64)

        for i in range(sides):
            j = (i + 1) % sides
            # Lower rock skirt
            b.add_tri_quad("slate_dark", rings[0][i], rings[0][j], rings[1][j], rings[1][i])
            # Mid rock cliff (alternate mid/dark slate facets for chiseled look)
            mid_mat = "slate_mid" if i % 2 == 0 else "slate_dark"
            b.add_tri_quad(mid_mat, rings[1][i], rings[1][j], rings[2][j], rings[2][i])
            # Snow collar + peak cap
            b.add_tri_quad("snow_cap", rings[2][i], rings[2][j], rings[3][j], rings[3][i])
            b.add_tri("snow_cap", rings[3][i], rings[3][j], apex)

    # Twin-peak massif + two rocky foothill spurs
    build_sculpted_peak(-0.10, -0.06, 0.54, 0.86, 0.58, phase=0.25, sides=9)
    build_sculpted_peak(0.24, 0.16, 0.37, 0.56, 0.64, phase=1.40, sides=8)
    build_sculpted_peak(-0.27, 0.24, 0.25, 0.30, 0.88, phase=2.30, sides=7)
    build_sculpted_peak(0.22, -0.26, 0.24, 0.28, 0.90, phase=0.85, sides=7)
    return b


def build_spaceport() -> GlbMeshBuilder:
    b = GlbMeshBuilder("spaceport")
    register_common_faction_materials(b)
    b.register_material(PbrMaterialSpec("concrete_light", "#AAB4C0", metallic=0.05, roughness=0.78, texture_key="stone", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("concrete_dark", "#5B6674", metallic=0.10, roughness=0.82, texture_key="stone", uv_scale=2.8))
    b.register_material(PbrMaterialSpec("steel_truss", "#738192", metallic=0.68, roughness=0.40, texture_key="metal", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("shuttle_white", "#F0F4F8", metallic=0.12, roughness=0.36, texture_key="metal", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("tank_orange", "#DF6B24", metallic=0.10, roughness=0.52, texture_key="metal", uv_scale=3.2))
    b.register_material(PbrMaterialSpec("heatshield_dark", "#252D38", metallic=0.20, roughness=0.60, texture_key="metal", uv_scale=3.2))

    # Glowing cyan launchpad perimeter ring
    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.0, 0.0, 0.0), 0.47, 0.56, 0.008, 0.026, segments=30, rim_width=0.016)

    # Chamfered hex concrete launchpad + ramp apron
    b.add_prism("concrete_dark", (0.0, 0.0, 0.0), (0.0, 0.042, 0.0), 0.46, 0.43, sides=6, rot_offset=math.pi / 6.0)
    b.add_prism("concrete_light", (0.02, 0.040, -0.02), (0.02, 0.062, -0.02), 0.30, 0.28, sides=6, rot_offset=math.pi / 6.0)
    b.add_flat_beveled_ring("cyan_glow", "cyan_rim", (0.08, 0.062, -0.03), 0.11, 0.145, 0.0, 0.010, segments=20, rim_width=0.008)

    # Lattice gantry tower (-X, -Z beside launchpad)
    gx, gz = -0.16, -0.11
    gw = 0.055
    gh = 0.64
    corners_g = [(-gw, -gw), (gw, -gw), (gw, gw), (-gw, gw)]
    for cx, cz in corners_g:
        b.add_prism("steel_truss", (gx + cx, 0.05, gz + cz), (gx + cx, 0.05 + gh, gz + cz), 0.010, 0.009, sides=5)
    # Truss cross-braces & platforms
    for lvl in range(4):
        y0 = 0.07 + lvl * 0.15
        y1 = y0 + 0.15
        for i in range(4):
            cx0, cz0 = corners_g[i]
            cx1, cz1 = corners_g[(i + 1) % 4]
            b.add_prism("steel_truss", (gx + cx0, y1, gz + cz0), (gx + cx1, y1, gz + cz1), 0.007, 0.007, sides=4)
            b.add_prism("steel_truss", (gx + cx0, y0, gz + cz0), (gx + cx1, y1, gz + cz1), 0.006, 0.006, sides=4)
    # Gantry crown + service arm + glowing beacon
    b.add_chamfered_box("shuttle_white", (gx, 0.05 + gh + 0.025, gz), (0.14, 0.045, 0.14), bevel=0.006)
    b.add_prism("steel_truss", (gx, 0.05 + gh + 0.05, gz), (gx, 0.05 + gh + 0.16, gz), 0.009, 0.004, sides=5)
    b.add_ellipsoid("cyan_glow", (gx, 0.05 + gh + 0.165, gz), (0.016, 0.016, 0.016), lat_seg=4, lon_seg=6, hemisphere=False)
    b.add_box("steel_truss", (gx + 0.11, 0.48, gz + 0.03), (0.16, 0.026, 0.045))

    # Orbital shuttle / rocket assembly (+0.09, -0.02)
    rx, rz = 0.09, -0.02
    # Orange external tank
    b.add_prism("tank_orange", (rx - 0.03, 0.11, rz), (rx - 0.03, 0.58, rz), 0.052, 0.052, sides=10)
    b.add_prism("tank_orange", (rx - 0.03, 0.58, rz), (rx - 0.03, 0.70, rz), 0.052, 0.005, sides=10)
    # Twin flanking solid rocket boosters
    for bz in (-0.068, 0.068):
        b.add_prism("shuttle_white", (rx - 0.03, 0.09, rz + bz), (rx - 0.03, 0.50, rz + bz), 0.024, 0.024, sides=8)
        b.add_prism("shuttle_white", (rx - 0.03, 0.50, rz + bz), (rx - 0.03, 0.56, rz + bz), 0.024, 0.003, sides=8)
        b.add_prism("heatshield_dark", (rx - 0.03, 0.065, rz + bz), (rx - 0.03, 0.095, rz + bz), 0.028, 0.018, sides=8)
    # White winged orbiter on front (+X) side of tank
    ox = rx + 0.038
    b.add_prism("shuttle_white", (ox, 0.12, rz), (ox, 0.48, rz), 0.040, 0.032, sides=8)
    b.add_prism("shuttle_white", (ox, 0.48, rz), (ox, 0.57, rz), 0.032, 0.008, sides=8)
    b.add_box("heatshield_dark", (ox + 0.026, 0.47, rz), (0.018, 0.035, 0.038))
    # Delta wings & tail fin
    for side in (-1.0, 1.0):
        b.add_chamfered_box("shuttle_white", (ox - 0.005, 0.21, rz + side * 0.065), (0.020, 0.16, 0.095), bevel=0.004, rot_euler=(side * 0.35, 0.0, 0.0))
    b.add_box("shuttle_white", (ox + 0.045, 0.19, rz), (0.065, 0.11, 0.014))

    # 2 geodesic habitat domes flanking the pad
    for dx, dz, dr in [(-0.27, 0.20, 0.078), (0.28, 0.21, 0.066)]:
        b.add_prism("concrete_dark", (dx, 0.0, dz), (dx, 0.024, dz), dr * 1.08, dr * 1.02, sides=10)
        b.add_ellipsoid("shuttle_white", (dx, 0.022, dz), (dr, dr * 0.85, dr), lat_seg=4, lon_seg=10, hemisphere=True)
        b.add_box("cyan_glow", (dx, 0.030, dz - dr * 0.85), (0.026, 0.016, 0.028))

    return b


def build_space_probe() -> GlbMeshBuilder:
    b = GlbMeshBuilder("space_probe")
    b.register_material(PbrMaterialSpec("gold_foil", "#E8AE28", metallic=0.86, roughness=0.28, texture_key="brass", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("gold_dark", "#B87E14", metallic=0.82, roughness=0.38, texture_key="brass", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("silver_strut", "#C2CCD6", metallic=0.76, roughness=0.34, texture_key="metal", uv_scale=3.4))
    b.register_material(PbrMaterialSpec("solar_blue", "#1B4E9E", metallic=0.32, roughness=0.22, texture_key="metal", uv_scale=4.0))
    b.register_material(PbrMaterialSpec("dish_white", "#EBF0F5", metallic=0.12, roughness=0.40, texture_key="metal", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("cyan_receiver", "#28ECFF", metallic=0.10, roughness=0.16, emissive_hex="#1FE8FF", emissive_strength=2.30))

    # Faceted golden-foil octagonal spacecraft bus centered at y=0.24
    cy = 0.24
    b.add_prism("gold_foil", (0.0, cy - 0.10, 0.0), (0.0, cy + 0.10, 0.0), 0.155, 0.145, sides=8, rot_offset=math.pi / 8.0)
    b.add_prism("gold_dark", (0.0, cy - 0.14, 0.0), (0.0, cy - 0.10, 0.0), 0.115, 0.155, sides=8, rot_offset=math.pi / 8.0)
    b.add_prism("gold_foil", (0.0, cy + 0.10, 0.0), (0.0, cy + 0.14, 0.0), 0.145, 0.110, sides=8, rot_offset=math.pi / 8.0)
    # Faceted gold thermal collar panels
    for i in range(8):
        ang = i * math.pi / 4.0
        b.add_chamfered_box(
            "gold_foil" if i % 2 == 0 else "gold_dark",
            (0.15 * math.cos(ang), cy, -0.15 * math.sin(ang)),
            (0.025, 0.14, 0.085),
            bevel=0.005,
            rot_euler=(0.0, ang, 0.0),
        )

    # 2 angled blue-grid solar panel wings on metallic struts (+X and -X)
    for side in (-1.0, 1.0):
        # Strut arm
        b.add_prism("silver_strut", (side * 0.14, cy, 0.0), (side * 0.24, cy, 0.0), 0.016, 0.014, sides=6)
        b.add_prism("silver_strut", (side * 0.24, cy, -0.08), (side * 0.24, cy, 0.08), 0.010, 0.010, sides=6)
        # Solar wing frame & photovoltaic blue cell surface tilted 22 deg
        tilt = side * 0.34
        rot = (tilt, 0.0, 0.0)
        wing_x = side * 0.41
        b.add_chamfered_box("silver_strut", (wing_x, cy, 0.0), (0.34, 0.014, 0.20), bevel=0.004, rot_euler=rot)
        b.add_box("solar_blue", (wing_x, cy + 0.002, 0.0), (0.315, 0.016, 0.175), rot_euler=rot)
        # Crisp silver grid ribs across solar cells
        for gx in (-0.10, 0.0, 0.10):
            b.add_box("silver_strut", (wing_x + gx, cy + 0.003, 0.0), (0.008, 0.018, 0.176), rot_euler=rot)
        b.add_box("silver_strut", (wing_x, cy + 0.003, 0.0), (0.316, 0.018, 0.008), rot_euler=rot)

    # High-gain parabolic dish (+Z front-angled) with glowing cyan receiver feed
    d_base = np.array([0.0, cy + 0.02, 0.14])
    d_rim = np.array([0.0, cy + 0.07, 0.21])
    b.add_prism("silver_strut", (0.0, cy, 0.11), tuple(d_base), 0.024, 0.020, sides=6)
    b.add_prism("dish_white", tuple(d_base), tuple(d_rim), 0.036, 0.145, sides=14)
    # Dish inner hollow accent + tripod feed struts + glowing cyan receiver
    feed_tip = (0.0, cy + 0.125, 0.315)
    for k in range(3):
        ang = k * (2.0 * math.pi / 3.0) + math.pi / 6.0
        p_rim = (
            d_rim[0] + 0.125 * math.cos(ang),
            d_rim[1] + 0.115 * math.sin(ang) * 0.9,
            d_rim[2] - 0.01,
        )
        b.add_prism("silver_strut", p_rim, feed_tip, 0.005, 0.004, sides=4)
    b.add_ellipsoid("cyan_receiver", feed_tip, (0.024, 0.024, 0.024), lat_seg=4, lon_seg=8, hemisphere=False)

    # Dipole & magnetometer sensor antennas
    b.add_prism("silver_strut", (0.0, cy + 0.13, 0.0), (0.0, cy + 0.35, 0.0), 0.006, 0.002, sides=5)
    b.add_prism("silver_strut", (-0.06, cy + 0.11, -0.05), (-0.18, cy + 0.24, -0.14), 0.005, 0.002, sides=5)
    b.add_prism("silver_strut", (0.06, cy + 0.11, -0.05), (0.18, cy + 0.24, -0.14), 0.005, 0.002, sides=5)
    b.add_prism("silver_strut", (0.0, cy - 0.04, -0.12), (0.0, cy - 0.12, -0.34), 0.008, 0.003, sides=5)
    b.add_ellipsoid("cyan_receiver", (0.0, cy - 0.12, -0.34), (0.012, 0.012, 0.012), lat_seg=3, lon_seg=6, hemisphere=False)

    return b


def build_colony_ship() -> GlbMeshBuilder:
    b = GlbMeshBuilder("colony_ship")
    b.register_material(PbrMaterialSpec("hull_white", "#EEF3F8", metallic=0.18, roughness=0.36, texture_key="metal", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("hull_slate", "#3A4759", metallic=0.45, roughness=0.44, texture_key="metal", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("hull_mid", "#7E8C9E", metallic=0.38, roughness=0.40, texture_key="metal", uv_scale=3.0))
    b.register_material(PbrMaterialSpec("plasma_cyan", "#2CF0FF", metallic=0.05, roughness=0.15, emissive_hex="#20E6FF", emissive_strength=2.55))
    b.register_material(PbrMaterialSpec("plasma_blue", "#3399FF", metallic=0.05, roughness=0.20, emissive_hex="#2685FF", emissive_strength=2.10))

    cy = 0.26  # Elevated slightly above hex plane for orbital presence

    # Sleek interstellar central hull pointing +X
    b.add_chamfered_box("hull_white", (0.02, cy, 0.0), (0.64, 0.11, 0.14), bevel=0.022)
    b.add_chamfered_box("hull_slate", (-0.02, cy - 0.01, 0.0), (0.68, 0.055, 0.165), bevel=0.012)
    # Tapered command prow (+X)
    b.add_prism("hull_white", (0.33, cy, 0.0), (0.54, cy - 0.01, 0.0), 0.075, 0.024, sides=6, ellipse_scale=(0.8, 1.15))
    b.add_box("plasma_cyan", (0.48, cy + 0.012, 0.0), (0.055, 0.018, 0.055))

    # Bridge spire & dorsal spine
    b.add_chamfered_box("hull_white", (0.14, cy + 0.085, 0.0), (0.16, 0.068, 0.075), bevel=0.010)
    b.add_box("plasma_cyan", (0.215, cy + 0.095, 0.0), (0.014, 0.022, 0.052))
    b.add_chamfered_box("hull_mid", (-0.14, cy + 0.068, 0.0), (0.24, 0.042, 0.085), bevel=0.008)

    # Transverse hub axle + 2 large habitat centrifuge torus rings (port -Z and starboard +Z)
    b.add_prism("hull_slate", (-0.05, cy, -0.25), (-0.05, cy, 0.25), 0.042, 0.042, sides=8)
    for side in (-1.0, 1.0):
        rz = side * 0.23
        rx = -0.05
        # Large habitat torus ring (slightly canted for dynamic silhouette)
        b.add_torus("hull_white", (rx, cy, rz), (0.0, 0.0, 1.0), 0.21, 0.036, major_seg=22, minor_seg=8, minor_squash=1.1)
        b.add_torus("hull_slate", (rx, cy, rz), (0.0, 0.0, 1.0), 0.232, 0.014, major_seg=22, minor_seg=6, minor_squash=1.2)
        # 4 radial spokes connecting hub to habitat ring
        for s in range(4):
            ang = s * (math.pi * 0.5) + (math.pi * 0.25)
            p_end = (rx + 0.20 * math.cos(ang), cy + 0.20 * math.sin(ang), rz)
            b.add_prism("hull_mid", (rx, cy, rz), p_end, 0.015, 0.012, sides=6)
        # Glowing cyan centrifuge hub caps + glowing ring viewport accent
        b.add_prism("plasma_cyan", (rx, cy, rz - 0.025), (rx, cy, rz + 0.025), 0.052, 0.052, sides=10)
        b.add_torus("plasma_cyan", (rx, cy, rz), (0.0, 0.0, 1.0), 0.212, 0.008, major_seg=22, minor_seg=4)

    # Aft engine block & 3 glowing cyan-blue plasma thruster bells + flame plumes (-X)
    b.add_chamfered_box("hull_slate", (-0.34, cy, 0.0), (0.12, 0.13, 0.18), bevel=0.014)
    thrusters = [
        (-0.40, cy + 0.042, 0.0, 0.042),
        (-0.40, cy - 0.026, -0.062, 0.036),
        (-0.40, cy - 0.026, 0.062, 0.036),
    ]
    for tx, ty, tz, tr in thrusters:
        # Engine nacelle & dark thruster bell
        b.add_prism("hull_mid", (tx + 0.10, ty, tz), (tx, ty, tz), tr * 0.85, tr, sides=8)
        b.add_prism("hull_slate", (tx, ty, tz), (tx - 0.045, ty, tz), tr * 0.78, tr * 1.15, sides=8)
        # Glowing inner plasma nozzle + outer blue plume cone
        b.add_prism("plasma_cyan", (tx - 0.040, ty, tz), (tx - 0.175, ty, tz), tr * 0.88, 0.002, sides=8)
        b.add_prism("plasma_blue", (tx - 0.045, ty, tz), (tx - 0.245, ty, tz), tr * 0.52, 0.001, sides=8)

    return b


def validate_glb(path: Path, require_embedded_images: bool = True) -> tuple[int, int]:
    """Validates GLB header, chunks, accessor bounds, unit normals, and material ranges."""
    return validate_glb_bytes(path.name, path.read_bytes(), require_embedded_images=require_embedded_images)


def validate_glb_bytes(name: str, data: bytes, require_embedded_images: bool = True) -> tuple[int, int]:
    """Validates in-memory GLB bytes before writing to disk."""
    if len(data) < 28:
        raise ValueError(f"{name}: file too short ({len(data)} bytes)")
    magic, version, total_len = struct.unpack_from("<4sII", data, 0)
    if magic != b"glTF":
        raise ValueError(f"{name}: bad magic {magic!r}")
    if version != 2:
        raise ValueError(f"{name}: bad glTF version {version}")
    if total_len != len(data):
        raise ValueError(f"{name}: length mismatch ({total_len} != {len(data)})")

    j_len, j_type = struct.unpack_from("<II", data, 12)
    if j_type != 0x4E4F534A:
        raise ValueError(f"{name}: expected JSON chunk")
    json_raw = data[20 : 20 + j_len]
    doc = json.loads(json_raw.decode("utf-8"))

    b_offset = 20 + j_len
    b_len, b_type = struct.unpack_from("<II", data, b_offset)
    if b_type != 0x004E4942:
        raise ValueError(f"{name}: expected BIN chunk")
    if b_offset + 8 + b_len != total_len:
        raise ValueError(f"{name}: BIN chunk length mismatch")

    bin_data = data[b_offset + 8 : b_offset + 8 + b_len]
    for mat in doc.get("materials", []):
        pbr = mat.get("pbrMetallicRoughness", {})
        for c in pbr.get("baseColorFactor", []):
            if not (0.0 <= c <= 1.0):
                raise ValueError(f"{name}: baseColorFactor out of [0,1]: {c}")
        for c in mat.get("emissiveFactor", []):
            if not (0.0 <= c <= 1.0):
                raise ValueError(f"{name}: emissiveFactor out of [0,1]: {c}")

    total_tris = 0
    buffer_views = doc["bufferViews"]
    accessors = doc["accessors"]
    for mesh in doc["meshes"]:
        for prim in mesh["primitives"]:
            pos_acc = accessors[prim["attributes"]["POSITION"]]
            norm_acc = accessors[prim["attributes"]["NORMAL"]]
            uv_acc = accessors[prim["attributes"]["TEXCOORD_0"]]
            tan_acc = accessors[prim["attributes"]["TANGENT"]]
            idx_acc = accessors[prim["indices"]]

            pos_bv = buffer_views[pos_acc["bufferView"]]
            norm_bv = buffer_views[norm_acc["bufferView"]]
            uv_bv = buffer_views[uv_acc["bufferView"]]
            tan_bv = buffer_views[tan_acc["bufferView"]]
            idx_bv = buffer_views[idx_acc["bufferView"]]
            for bv in (pos_bv, norm_bv, uv_bv, tan_bv, idx_bv):
                if bv["byteOffset"] % 4 != 0 or bv["byteOffset"] + bv["byteLength"] > len(bin_data):
                    raise ValueError(f"{name}: invalid bufferView bounds {bv}")

            pos_arr = np.frombuffer(bin_data, dtype="<f4", count=pos_acc["count"] * 3, offset=pos_bv["byteOffset"]).reshape(-1, 3)
            norm_arr = np.frombuffer(bin_data, dtype="<f4", count=norm_acc["count"] * 3, offset=norm_bv["byteOffset"]).reshape(-1, 3)
            uv_arr = np.frombuffer(bin_data, dtype="<f4", count=uv_acc["count"] * 2, offset=uv_bv["byteOffset"]).reshape(-1, 2)
            tan_arr = np.frombuffer(bin_data, dtype="<f4", count=tan_acc["count"] * 4, offset=tan_bv["byteOffset"]).reshape(-1, 4)
            idx_dtype = "<u2" if idx_acc["componentType"] == 5123 else "<u4"
            idx_arr = np.frombuffer(bin_data, dtype=idx_dtype, count=idx_acc["count"], offset=idx_bv["byteOffset"])

            if not (np.all(np.isfinite(pos_arr)) and np.all(np.isfinite(norm_arr)) and
                    np.all(np.isfinite(uv_arr)) and np.all(np.isfinite(tan_arr))):
                raise ValueError(f"{name}: non-finite positions, normals, uvs, or tangents")
            norm_lens = np.linalg.norm(norm_arr, axis=1)
            if not np.allclose(norm_lens, 1.0, atol=1e-4):
                raise ValueError(f"{name}: non-unit normals detected")
            if not np.all(np.isin(tan_arr[:, 3], (-1.0, 1.0))):
                raise ValueError(f"{name}: invalid tangent handedness values")
            if idx_arr.size == 0 or int(idx_arr.max()) >= pos_acc["count"]:
                raise ValueError(f"{name}: index out of bounds")

            total_tris += idx_acc["count"] // 3
    images = doc.get("images", [])
    if require_embedded_images and not images:
        raise ValueError(f"{name}: expected embedded CC0 PBR PNG textures")
    for img_idx, img in enumerate(images):
        bv = buffer_views[img["bufferView"]]
        start = bv["byteOffset"]
        end = start + bv["byteLength"]
        if end > len(bin_data):
            raise ValueError(f"{name}: image {img_idx} bufferView out of bounds")
        _validate_png_bytes(f"{name}:{img.get('name', img_idx)}", bin_data[start:end])
    return len(data), total_tris


def main() -> None:
    import sys
    from glb_unit_figures import (
        build_border_guard,
        build_road_builder,
        build_secret_agent,
        build_secret_police,
        build_warrior,
    )

    allow_missing_textures = "--allow-missing-textures" in sys.argv[1:]
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    builders = [
        ("settler_wagon.glb", build_settler_wagon),
        ("warrior.glb", build_warrior),
        ("secret_agent.glb", build_secret_agent),
        ("secret_police.glb", build_secret_police),
        ("border_guard.glb", build_border_guard),
        ("road_builder.glb", build_road_builder),
        ("pioneer_camp.glb", build_pioneer_camp),
        ("ancient_city.glb", build_ancient_city),
        ("border_crossing.glb", build_border_crossing),
        ("pine_cluster.glb", build_pine_cluster),
        ("mountain_peak.glb", build_mountain_peak),
        ("spaceport.glb", build_spaceport),
        ("space_probe.glb", build_space_probe),
        ("colony_ship.glb", build_colony_ship),
    ]

    staged: list[tuple[str, Path, bytes, int, int]] = []
    for filename, fn in builders:
        builder = fn()
        glb_bytes = builder.build_glb_bytes(allow_missing_textures=allow_missing_textures)
        size_bytes, tris = validate_glb_bytes(
            filename,
            glb_bytes,
            require_embedded_images=not allow_missing_textures,
        )
        staged.append((filename, OUTPUT_DIR / filename, glb_bytes, size_bytes, tris))

    total_bytes = 0
    for filename, out_path, glb_bytes, size_bytes, tris in staged:
        out_path.write_bytes(glb_bytes)
        total_bytes += size_bytes
        print(f"Generated {filename:20s} | {size_bytes:7d} bytes | {tris:4d} tris | valid glTF 2.0")
    print(f"Total GLB footprint: {total_bytes / (1024 * 1024):.2f} MB across {len(builders)} models")


if __name__ == "__main__":
    main()
