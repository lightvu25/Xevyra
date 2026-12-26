"""Strict automated verifier for all 8 published Puzzle 2D Runner Mode art deliverables.

Verifies every Global Constraint and all 5 Review Focus invariants from:
  docs/superpowers/plans/2026-12-22-runner-cyber-breach-art-plan.md
Exits 0 ONLY when 100% of checks pass.
"""
from __future__ import annotations

import statistics
import struct
import sys
from pathlib import Path
from typing import Dict, List, Set, Tuple

import numpy as np
from PIL import Image

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from runner_common import (  # noqa: E402
    BG_H,
    BG_W,
    CENTER_H,
    CENTER_W,
    ICON_H,
    ICON_W,
    NUM_FRAMES,
    STATIC_ICON_PALETTE,
    TEXT_BAND_Y0,
    TEXT_BAND_Y1,
    UNITY_RUNNER_DIR,
    WORLD_PALETTE_7,
)


def _hex_to_rgb(h: str) -> Tuple[int, int, int]:
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


WORLD_RGB_SET: Set[Tuple[int, int, int]] = {_hex_to_rgb(h) for h in WORLD_PALETTE_7}
VOID_RGB = _hex_to_rgb("#111b2b")
BRIGHT_ACCENT_RGBS: Set[Tuple[int, int, int]] = {
    _hex_to_rgb("#a9b8c5"),
    _hex_to_rgb("#42c6d9"),
    _hex_to_rgb("#c77b3e"),
}
WHITE_RGB_SET: Set[Tuple[int, int, int]] = {_hex_to_rgb(h) for h in STATIC_ICON_PALETTE}


def _read_aseprite_header(path: Path) -> Tuple[int, int, int]:
    with path.open("rb") as f:
        hdr = f.read(16)
    _, magic, frames, w, h, _ = struct.unpack("<IHHHHH", hdr[:14])
    if magic != 0xA5E0:
        raise AssertionError(f"{path}: invalid Aseprite magic 0x{magic:04x}")
    return (w, h, frames)


def _max_true_run(mask_1d: np.ndarray) -> int:
    best = 0
    cur = 0
    for val in mask_1d:
        if val:
            cur += 1
            if cur > best:
                best = cur
        else:
            cur = 0
    return best


def _exterior_perimeter_void_ratio(arr: np.ndarray) -> float:
    """Fraction of exterior opaque silhouette pixels (4-adjacent to alpha==0 or canvas edge) that are #111b2b."""
    alpha = arr[:, :, 3] == 255
    if not np.any(alpha):
        return 0.0
    h, w = alpha.shape
    padded = np.zeros((h + 2, w + 2), dtype=bool)
    padded[1:-1, 1:-1] = alpha
    touches_bg = (
        ~padded[0:-2, 1:-1]
        | ~padded[2:, 1:-1]
        | ~padded[1:-1, 0:-2]
        | ~padded[1:-1, 2:]
    )
    perim = alpha & touches_bg
    total_perim = int(np.count_nonzero(perim))
    if total_perim == 0:
        return 0.0
    is_void = (
        (arr[:, :, 0] == VOID_RGB[0])
        & (arr[:, :, 1] == VOID_RGB[1])
        & (arr[:, :, 2] == VOID_RGB[2])
    )
    void_perim = int(np.count_nonzero(perim & is_void))
    return void_perim / float(total_perim)


def _text_band_bright_ratio(arr: np.ndarray) -> float:
    """Ratio of bright accent pixels (#a9b8c5, #42c6d9, #c77b3e) inside y=95..205, x=25..245."""
    roi = arr[TEXT_BAND_Y0 : TEXT_BAND_Y1 + 1, 25 : BG_W - 25]
    opaque = roi[:, :, 3] == 255
    total = roi.shape[0] * roi.shape[1]
    bright = np.zeros(opaque.shape, dtype=bool)
    for r, g, b in BRIGHT_ACCENT_RGBS:
        bright |= opaque & (roi[:, :, 0] == r) & (roi[:, :, 1] == g) & (roi[:, :, 2] == b)
    return int(np.count_nonzero(bright)) / float(total)


def _max_border_opaque_run(arr: np.ndarray) -> int:
    a = arr[:, :, 3] == 255
    return max(
        _max_true_run(a[0, :]),
        _max_true_run(a[-1, :]),
        _max_true_run(a[:, 0]),
        _max_true_run(a[:, -1]),
    )


def _min_transparent_margin(arr: np.ndarray) -> int:
    ys, xs = np.where(arr[:, :, 3] == 255)
    if len(xs) == 0:
        return min(arr.shape[0], arr.shape[1])
    h, w = arr.shape[:2]
    return int(min(xs.min(), w - 1 - xs.max(), ys.min(), h - 1 - ys.max()))


def _check_palette_and_alpha(path: Path, allowed_rgbs: Set[Tuple[int, int, int]]) -> np.ndarray:
    im = Image.open(path).convert("RGBA")
    arr = np.array(im)
    alphas = set(np.unique(arr[:, :, 3]).tolist())
    if not alphas.issubset({0, 255}):
        raise AssertionError(f"{path}: non-binary alpha values {sorted(alphas)}")
    opaque_rgb = arr[arr[:, :, 3] == 255][:, :3]
    if len(opaque_rgb) == 0:
        raise AssertionError(f"{path}: completely empty/transparent image!")
    used = {tuple(row.tolist()) for row in np.unique(opaque_rgb, axis=0)}
    illegal = used - allowed_rgbs
    if illegal:
        raise AssertionError(f"{path}: illegal colors outside locked palette: {illegal}")
    return arr


def _check_loop_smoothness(label: str, frames: List[np.ndarray]) -> Tuple[float, float]:
    deltas: List[float] = []
    for i in range(NUM_FRAMES):
        a = frames[i]
        b = frames[(i + 1) % NUM_FRAMES]
        union = int(np.count_nonzero((a[:, :, 3] == 255) | (b[:, :, 3] == 255)))
        diff = int(np.count_nonzero(np.any(a != b, axis=2)))
        ratio = diff / float(max(1, union))
        if ratio <= 0.003:
            raise AssertionError(f"{label}: frame {i}->{(i+1)%NUM_FRAMES} delta too small ({ratio:.4%})")
        deltas.append(ratio)
    med = statistics.median(deltas[:-1])
    wrap = deltas[-1]
    if wrap > med * 1.6:
        raise AssertionError(
            f"{label}: loop seam wrap 7->0 delta ({wrap:.4%}) exceeds 1.6x median ({med:.4%}); deltas={[round(d,4) for d in deltas]}"
        )
    return (med, wrap)


def verify_all() -> None:
    errors: List[str] = []

    def check(desc: str, fn) -> None:
        try:
            msg = fn()
            print(f"[PASS] {desc}" + (f" ({msg})" if msg else ""))
        except Exception as exc:  # noqa: BLE001
            print(f"[FAIL] {desc}: {exc}")
            errors.append(f"{desc}: {exc}")

    # 1. Hygiene check inside Assets/Sprites/UI/Runner/
    def check_hygiene() -> str:
        if not UNITY_RUNNER_DIR.exists():
            raise AssertionError(f"Missing directory {UNITY_RUNNER_DIR}")
        bad = [
            p
            for p in UNITY_RUNNER_DIR.rglob("*")
            if p.is_file() and p.suffix.lower() not in {".png", ".aseprite", ".meta"}
        ]
        if bad:
            raise AssertionError(f"Forbidden intermediate files inside Assets: {bad}")
        pngs = list(UNITY_RUNNER_DIR.rglob("*.png"))
        ases = list(UNITY_RUNNER_DIR.rglob("*.aseprite"))
        return f"{len(pngs)} PNGs, {len(ases)} .aseprite files, 0 forbidden files"

    check("Unity folder hygiene", check_hygiene)

    # 2. Static Backgrounds (3 x 270x480)
    bg_arrays: Dict[str, np.ndarray] = {}
    for name in ("Runner_BG_Far", "Runner_BG_Mid", "Runner_BG_Fore"):
        png_p = UNITY_RUNNER_DIR / "Background" / f"{name}.png"
        ase_p = UNITY_RUNNER_DIR / "Background" / f"{name}.aseprite"

        def _chk_bg(p=png_p, ap=ase_p, n=name) -> str:
            arr = _check_palette_and_alpha(p, WORLD_RGB_SET)
            if (arr.shape[1], arr.shape[0]) != (BG_W, BG_H):
                raise AssertionError(f"size {(arr.shape[1], arr.shape[0])} != {(BG_W, BG_H)}")
            hdr = _read_aseprite_header(ap)
            if hdr != (BG_W, BG_H, 1):
                raise AssertionError(f".aseprite header {hdr} != {(BG_W, BG_H, 1)}")
            tb = _text_band_bright_ratio(arr)
            if tb >= 0.035:
                raise AssertionError(f"text-band bright ratio {tb:.3%} >= 3.5%")
            if n in ("Runner_BG_Mid", "Runner_BG_Fore"):
                vr = _exterior_perimeter_void_ratio(arr)
                if vr > 0.15:
                    raise AssertionError(f"lineless perimeter #111b2b ratio {vr:.3%} > 15%")
                br = _max_border_opaque_run(arr)
                if br > 12:
                    raise AssertionError(f"parallax border opaque run {br}px > 12px")
                bg_arrays[n] = arr
                return f"270x480, text_bright={tb:.2%}, perim_void={vr:.2%}, border_run={br}px"
            bg_arrays[n] = arr
            return f"270x480, text_bright={tb:.2%}"

        check(f"Static BG {name}", _chk_bg)

    # 3. Animated Energy Rays (3 x 270x480 x 8 frames, 4x2 sheet 1080x960)
    ray_arrays: Dict[str, List[np.ndarray]] = {}
    for name in ("Runner_Rays_Back", "Runner_Rays_Mid", "Runner_Rays_Front"):
        sheet_p = UNITY_RUNNER_DIR / "Rays" / f"{name}_Sheet.png"
        ase_p = UNITY_RUNNER_DIR / "Rays" / f"{name}.aseprite"
        fdir = UNITY_RUNNER_DIR / "Rays" / f"{name}_Frames"

        def _chk_ray(sp=sheet_p, ap=ase_p, fd=fdir, n=name) -> str:
            sheet_arr = _check_palette_and_alpha(sp, WORLD_RGB_SET)
            sh_w, sh_h = sheet_arr.shape[1], sheet_arr.shape[0]
            if (sh_w, sh_h) != (BG_W * 4, BG_H * 2) or max(sh_w, sh_h) > 2048:
                raise AssertionError(f"sheet size {(sh_w, sh_h)} invalid (expected 1080x960 <= 2048)")
            hdr = _read_aseprite_header(ap)
            if hdr != (BG_W, BG_H, NUM_FRAMES):
                raise AssertionError(f".aseprite header {hdr} != {(BG_W, BG_H, NUM_FRAMES)}")

            frames: List[np.ndarray] = []
            max_tb = 0.0
            max_vr = 0.0
            max_br = 0
            for fi in range(NUM_FRAMES):
                fp = fd / f"{n}_{fi:02d}.png"
                farr = _check_palette_and_alpha(fp, WORLD_RGB_SET)
                if (farr.shape[1], farr.shape[0]) != (BG_W, BG_H):
                    raise AssertionError(f"frame {fi} size mismatch")
                col, row = fi % 4, fi // 4
                cell = sheet_arr[row * BG_H : (row + 1) * BG_H, col * BG_W : (col + 1) * BG_W]
                if np.count_nonzero(cell != farr) != 0:
                    raise AssertionError(f"sheet cell ({col},{row}) differs from frame {fi}")
                tb = _text_band_bright_ratio(farr)
                max_tb = max(max_tb, tb)
                if tb >= 0.035:
                    raise AssertionError(f"frame {fi} text-band bright ratio {tb:.3%} >= 3.5%")
                vr = _exterior_perimeter_void_ratio(farr)
                max_vr = max(max_vr, vr)
                if n in ("Runner_Rays_Back", "Runner_Rays_Mid") and vr > 0.0:
                    raise AssertionError(f"frame {fi} has #111b2b perimeter pixels ({vr:.3%})")
                if n == "Runner_Rays_Front":
                    if vr > 0.15:
                        raise AssertionError(f"frame {fi} lineless perimeter #111b2b ratio {vr:.3%} > 15%")
                    br = _max_border_opaque_run(farr)
                    max_br = max(max_br, br)
                    if br > 12:
                        raise AssertionError(f"frame {fi} parallax border run {br}px > 12px")
                frames.append(farr)
            med_d, wrap_d = _check_loop_smoothness(n, frames)
            ray_arrays[n] = frames
            return f"1080x960 (4x2), text_bright={max_tb:.2%}, perim_void={max_vr:.2%}, med_delta={med_d:.2%}, wrap={wrap_d:.2%}"

        check(f"Animated Rays {name}", _chk_ray)

    # 4. Combined 6-layer text-band contrast check (Review Focus #2)
    def check_combined_text_band() -> str:
        worst = 0.0
        for fi in range(NUM_FRAMES):
            roi_bright = np.zeros((TEXT_BAND_Y1 - TEXT_BAND_Y0 + 1, BG_W - 50), dtype=bool)
            layers_f = [
                bg_arrays["Runner_BG_Far"],
                bg_arrays["Runner_BG_Mid"],
                bg_arrays["Runner_BG_Fore"],
                ray_arrays["Runner_Rays_Back"][fi],
                ray_arrays["Runner_Rays_Mid"][fi],
                ray_arrays["Runner_Rays_Front"][fi],
            ]
            for arr in layers_f:
                roi = arr[TEXT_BAND_Y0 : TEXT_BAND_Y1 + 1, 25 : BG_W - 25]
                op = roi[:, :, 3] == 255
                for r, g, b in BRIGHT_ACCENT_RGBS:
                    roi_bright |= op & (roi[:, :, 0] == r) & (roi[:, :, 1] == g) & (roi[:, :, 2] == b)
            ratio = int(np.count_nonzero(roi_bright)) / float(roi_bright.size)
            worst = max(worst, ratio)
            if ratio >= 0.06:
                raise AssertionError(f"frame {fi} combined text-band bright ratio {ratio:.3%} >= 6.0%")
        return f"max combined bright ratio across all 8 frames = {worst:.2%} (< 6.0%)"

    if len(bg_arrays) == 3 and len(ray_arrays) == 3:
        check("Combined 6-layer Runner text-band readability", check_combined_text_band)

    # 5. Hero Centerpiece 320x320 (8 frames, 4x2 sheet 1280x640)
    def check_centerpiece() -> str:
        sp = UNITY_RUNNER_DIR / "Centerpiece" / "Runner_Centerpiece_Sheet.png"
        ap = UNITY_RUNNER_DIR / "Centerpiece" / "Runner_Centerpiece.aseprite"
        fd = UNITY_RUNNER_DIR / "Centerpiece" / "Runner_Centerpiece_Frames"
        sheet_arr = _check_palette_and_alpha(sp, WORLD_RGB_SET)
        sh_w, sh_h = sheet_arr.shape[1], sheet_arr.shape[0]
        if (sh_w, sh_h) != (CENTER_W * 4, CENTER_H * 2) or max(sh_w, sh_h) > 2048:
            raise AssertionError(f"sheet size {(sh_w, sh_h)} != (1280, 640)")
        hdr = _read_aseprite_header(ap)
        if hdr != (CENTER_W, CENTER_H, NUM_FRAMES):
            raise AssertionError(f".aseprite header {hdr} != {(CENTER_W, CENTER_H, NUM_FRAMES)}")
        frames: List[np.ndarray] = []
        max_vr = 0.0
        min_margin = 999
        for fi in range(NUM_FRAMES):
            fp = fd / f"Runner_Centerpiece_{fi:02d}.png"
            farr = _check_palette_and_alpha(fp, WORLD_RGB_SET)
            if (farr.shape[1], farr.shape[0]) != (CENTER_W, CENTER_H):
                raise AssertionError(f"frame {fi} size mismatch")
            col, row = fi % 4, fi // 4
            cell = sheet_arr[row * CENTER_H : (row + 1) * CENTER_H, col * CENTER_W : (col + 1) * CENTER_W]
            if np.count_nonzero(cell != farr) != 0:
                raise AssertionError(f"sheet cell ({col},{row}) differs from frame {fi}")
            vr = _exterior_perimeter_void_ratio(farr)
            max_vr = max(max_vr, vr)
            if vr > 0.15:
                raise AssertionError(f"frame {fi} lineless perimeter #111b2b ratio {vr:.3%} > 15%")
            m = _min_transparent_margin(farr)
            min_margin = min(min_margin, m)
            if m < 8:
                raise AssertionError(f"frame {fi} transparent margin {m}px < 8px")
            frames.append(farr)
        med_d, wrap_d = _check_loop_smoothness("Runner_Centerpiece", frames)
        return f"1280x640 (4x2), min_margin={min_margin}px, perim_void={max_vr:.2%}, med_delta={med_d:.2%}, wrap={wrap_d:.2%}"

    check("Hero Centerpiece Runner_Centerpiece (320x320)", check_centerpiece)

    # 6. Static Monochrome White Icon 32x32
    def check_static_icon() -> str:
        ip = UNITY_RUNNER_DIR / "Icon" / "Runner_StaticIcon.png"
        ap = UNITY_RUNNER_DIR / "Icon" / "Runner_StaticIcon.aseprite"
        arr = _check_palette_and_alpha(ip, WHITE_RGB_SET)
        if (arr.shape[1], arr.shape[0]) != (ICON_W, ICON_H):
            raise AssertionError(f"size {(arr.shape[1], arr.shape[0])} != {(ICON_W, ICON_H)}")
        hdr = _read_aseprite_header(ap)
        if hdr != (ICON_W, ICON_H, 1):
            raise AssertionError(f".aseprite header {hdr} != {(ICON_W, ICON_H, 1)}")
        m = _min_transparent_margin(arr)
        if m < 2:
            raise AssertionError(f"margin {m}px < 2px")
        return f"32x32 strictly #ffffff 1-color, binary alpha, margin={m}px"

    check("Static Icon Runner_StaticIcon (32x32 #ffffff)", check_static_icon)

    if errors:
        print(f"\nVERIFICATION FAILED ({len(errors)} error(s))!")
        sys.exit(1)
    print("\nALL CHECKS PASSED (100% VERIFIED)!")


if __name__ == "__main__":
    verify_all()
