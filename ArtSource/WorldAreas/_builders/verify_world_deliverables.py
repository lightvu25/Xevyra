"""End-to-end deliverable verification for World Map v2 Milestone 1 (Assets/Sprites/UI/World/).

Verifies every Global Constraint and Review Focus invariant on the actual exported Unity assets:
  1. Exact 38-file clean manifest (31 PNG + 7 .aseprite), zero stray .json/.pgrid/.gif/raw files.
  2. Exact dimensions (270x480 static/frames, 1080x960 4x2 sheets <= 2048px) & lossless sheet==frames parity.
  3. Exact locked 7-color subset per suite (STATION_BG_PALETTE_7 / LAB_PALETTE_7) & 100% binary alpha (0/255).
  4. Full-bleed World_Station_BG_Far 100% opaque (0 transparent px) + wrap-X seam edge continuity.
  5. Dual-scale safe bounds (ForeArch strictly inside x=12..257 y=40..438; interior layers inside inset=7 mask).
  6. Strictly lineless outer silhouette perimeter (<= 15% darkest tone #111b2b/#080c14 on outer rim).
  7. Runtime +-6px maskless parallax occlusion check across 8 shift vectors on exported BackWall + ForeArch.
  8. Area01_Lab_FX_Back non-occlusion check across all 8 frames (<= 18% interior area, 0 dark blobs).
  9. Dual-scale LABEL_BAND (y=336..407, x=56..214) bright accents < 3.5% per layer & < 6.0% combined (all 8 frames).
 10. LOCK_BOX (121..149, 224..256) zero #a9b8c5 blasts in Area01_Lab_FX_Front across all 8 frames.
 11. Temporal motion continuity across Frames 0..7 (consecutive frames distinct & smooth F7->F0 loop).
"""
from __future__ import annotations

import sys
from pathlib import Path
from typing import Dict, List, Set, Tuple

import numpy as np
from PIL import Image

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

import world_common as wc  # noqa: E402


EXPECTED_FILES: Set[str] = {
    "SharedStationBG/World_Station_BG_Far.png",
    "SharedStationBG/World_Station_BG_Far.aseprite",
    "SharedStationBG/World_Station_BG_Mid.png",
    "SharedStationBG/World_Station_BG_Mid.aseprite",
    "Area01_Lab/Area01_Lab_BackWall.png",
    "Area01_Lab/Area01_Lab_BackWall.aseprite",
    "Area01_Lab/Area01_Lab_ForeArch.png",
    "Area01_Lab/Area01_Lab_ForeArch.aseprite",
    "Area01_Lab/Area01_Lab_FX_Back_Sheet.png",
    "Area01_Lab/Area01_Lab_FX_Back.aseprite",
    "Area01_Lab/Area01_Lab_Hero_Sheet.png",
    "Area01_Lab/Area01_Lab_Hero.aseprite",
    "Area01_Lab/Area01_Lab_FX_Front_Sheet.png",
    "Area01_Lab/Area01_Lab_FX_Front.aseprite",
    *[f"Area01_Lab/Area01_Lab_FX_Back_Frames/{i:02d}.png" for i in range(8)],
    *[f"Area01_Lab/Area01_Lab_Hero_Frames/{i:02d}.png" for i in range(8)],
    *[f"Area01_Lab/Area01_Lab_FX_Front_Frames/{i:02d}.png" for i in range(8)],
}


def _check_palette_and_binary_alpha(arr: np.ndarray, allowed_rgb: Set[Tuple[int, int, int]], label: str) -> None:
    alphas = set(np.unique(arr[:, :, 3]).tolist())
    if not alphas.issubset({0, 255}):
        raise AssertionError(f"[{label}] Non-binary alpha values found: {sorted(alphas)}")
    opaque_rgb = arr[arr[:, :, 3] == 255][:, :3]
    if opaque_rgb.size == 0:
        raise AssertionError(f"[{label}] Image is completely transparent")
    used = {tuple(int(v) for v in row) for row in np.unique(opaque_rgb, axis=0)}
    extra = used - allowed_rgb
    if extra:
        raise AssertionError(f"[{label}] Off-palette RGB colors found: {sorted(extra)}")


def _outer_perimeter_dark_ratio(arr: np.ndarray, darkest_rgbs: Set[Tuple[int, int, int]], only_mask: np.ndarray | None = None) -> float:
    a = arr[:, :, 3] > 0
    pad = np.pad(a, 1, mode="constant", constant_values=False)
    perim = a & (~pad[:-2, 1:-1] | ~pad[2:, 1:-1] | ~pad[1:-1, :-2] | ~pad[1:-1, 2:])
    if only_mask is not None:
        perim = perim & only_mask
    total = int(np.count_nonzero(perim))
    if total == 0:
        return 0.0
    dark_mask = np.zeros(a.shape, dtype=bool)
    for rgb in darkest_rgbs:
        dark_mask |= np.all(arr[:, :, :3] == rgb, axis=-1)
    return 100.0 * int(np.count_nonzero(perim & dark_mask)) / total


def verify_all(unity_root: Path = wc.UNITY_WORLD_DIR) -> None:
    if not unity_root.exists():
        raise AssertionError(f"Unity output root missing: {unity_root}")

    # 1. Exact 38-file hygiene check (ignore .meta if Unity later generates them, though none expected now)
    actual_rel = {
        p.relative_to(unity_root).as_posix()
        for p in unity_root.rglob("*")
        if p.is_file() and p.suffix.lower() != ".meta"
    }
    missing = EXPECTED_FILES - actual_rel
    extra = actual_rel - EXPECTED_FILES
    if missing or extra:
        raise AssertionError(f"Manifest mismatch! Missing={sorted(missing)}, Extra={sorted(extra)}")
    assert len(actual_rel) == 38, f"Expected 38 files, found {len(actual_rel)}"
    print(f"[PASS] 1. Exact clean 38-file manifest (31 PNG + 7 .aseprite) in {unity_root}")

    # Verify non-empty .aseprite binary headers (magic bytes 0xA5E0 at offset 4..6)
    for rel in sorted(p for p in EXPECTED_FILES if p.endswith(".aseprite")):
        raw = (unity_root / rel).read_bytes()
        if len(raw) < 128 or raw[4:6] != b"\xe0\xa5":
            raise AssertionError(f"[{rel}] Invalid Aseprite magic header or truncated file ({len(raw)} bytes)")
    print("[PASS] 2. All 7 native .aseprite files carry valid 0xA5E0 binary headers")

    bg_allowed = {wc.parse_hex(h) for h in wc.STATION_BG_PALETTE_7}
    lab_allowed = {wc.parse_hex(h) for h in wc.LAB_PALETTE_7}
    outer_mask = wc.make_chamfered_mask(inset=0)
    bleed_mask = wc.make_chamfered_mask(inset=wc.PARALLAX_BLEED)
    inner_mask = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS)
    outer_rim_2px = outer_mask & ~wc.make_chamfered_mask(inset=2)

    # 3. Shared Station BG checks
    bg_far = Image.open(unity_root / "SharedStationBG/World_Station_BG_Far.png").convert("RGBA")
    bg_mid = Image.open(unity_root / "SharedStationBG/World_Station_BG_Mid.png").convert("RGBA")
    for name, img in [("World_Station_BG_Far", bg_far), ("World_Station_BG_Mid", bg_mid)]:
        assert img.size == (wc.CANVAS_W, wc.CANVAS_H), f"{name} wrong size {img.size}"
        _check_palette_and_binary_alpha(np.array(img), bg_allowed, name)
    arr_far = np.array(bg_far)
    arr_mid = np.array(bg_mid)
    assert int(np.count_nonzero(arr_far[:, :, 3] != 255)) == 0, "World_Station_BG_Far has transparent pixels!"
    mid_dark_perim = _outer_perimeter_dark_ratio(arr_mid, {(8, 12, 20), (17, 27, 43)})
    assert mid_dark_perim <= 15.0, f"World_Station_BG_Mid outer darkest perimeter {mid_dark_perim:.2f}% > 15%"

    # Real wrap-X seam continuity check (col 269 -> col 0 vs interior horizontal transitions)
    far_seam_mae = float(np.mean(np.abs(arr_far[:, -1, :3].astype(np.float32) - arr_far[:, 0, :3].astype(np.float32))))
    far_ref_mae = float(np.mean(np.abs(arr_far[:, 135, :3].astype(np.float32) - arr_far[:, 136, :3].astype(np.float32))))
    assert far_seam_mae <= max(far_ref_mae * 1.35, 25.0), f"BG_Far wrap-X seam MAE {far_seam_mae:.2f} >> interior pier {far_ref_mae:.2f}"
    mid_col_diffs = np.mean(np.abs(arr_mid[:, 1:, :].astype(np.float32) - arr_mid[:, :-1, :].astype(np.float32)), axis=(0, 2))
    mid_seam_mae = float(np.mean(np.abs(arr_mid[:, -1, :].astype(np.float32) - arr_mid[:, 0, :].astype(np.float32))))
    mid_med_mae = float(np.median(mid_col_diffs))
    assert mid_seam_mae <= max(mid_med_mae * 2.5, 5.0), f"BG_Mid wrap-X seam MAE {mid_seam_mae:.2f} >> median {mid_med_mae:.2f}"
    print(
        f"[PASS] 3. Shared Station BG (full-bleed 100% opaque BG_Far, BG_Mid outer dark perim={mid_dark_perim:.2f}%, "
        f"wrap-X seam MAE far={far_seam_mae:.2f} mid={mid_seam_mae:.2f})"
    )

    # 4. Static Area01_Lab layers
    bw = Image.open(unity_root / "Area01_Lab/Area01_Lab_BackWall.png").convert("RGBA")
    arch = Image.open(unity_root / "Area01_Lab/Area01_Lab_ForeArch.png").convert("RGBA")
    for name, img in [("Area01_Lab_BackWall", bw), ("Area01_Lab_ForeArch", arch)]:
        assert img.size == (wc.CANVAS_W, wc.CANVAS_H), f"{name} wrong size {img.size}"
        _check_palette_and_binary_alpha(np.array(img), lab_allowed, name)

    arr_bw = np.array(bw)
    arr_arch = np.array(arch)
    assert int(np.count_nonzero((arr_bw[:, :, 3] > 0) != bleed_mask)) == 0, "BackWall mask != inset=7 chamfer bleed"
    assert int(np.count_nonzero((arr_arch[:, :, 3] > 0) & ~outer_mask)) == 0, "ForeArch exceeds VIEWPORT_OUTER!"
    arch_dark_perim = _outer_perimeter_dark_ratio(arr_arch, {(17, 27, 43)}, only_mask=outer_rim_2px)
    assert arch_dark_perim <= 15.0, f"ForeArch outer perimeter #111b2b {arch_dark_perim:.2f}% > 15%"
    print(f"[PASS] 4. Static Area01_Lab BackWall & ForeArch (strict bounds, outer #111b2b={arch_dark_perim:.2f}%)")

    # 5. Runtime +-6px maskless parallax occlusion test on exported BackWall + ForeArch
    bw_a = arr_bw[:, :, 3] > 0
    arch_a = arr_arch[:, :, 3] > 0
    for dx, dy in [(-6, 0), (6, 0), (0, -6), (0, 6), (-4, -4), (4, 4), (-4, 4), (4, -4)]:
        sh = np.zeros_like(bw_a)
        sy0, sy1 = max(0, -dy), min(wc.CANVAS_H, wc.CANVAS_H - dy)
        sx0, sx1 = max(0, -dx), min(wc.CANVAS_W, wc.CANVAS_W - dx)
        sh[sy0 + dy : sy1 + dy, sx0 + dx : sx1 + dx] = bw_a[sy0:sy1, sx0:sx1]
        overhang = int(np.count_nonzero(sh & ~outer_mask))
        hole = int(np.count_nonzero(inner_mask & ~(sh | arch_a)))
        assert overhang == 0 and hole == 0, f"Maskless shift ({dx},{dy}) failed: overhang={overhang}, hole={hole}"
    print("[PASS] 5. Runtime +-6px maskless parallax occlusion (0 holes, 0 overhang across all 8 vectors)")

    # 6. Animated 8-frame Area01_Lab layers (sheets, frames, lossless parity, bounds, FX & UI safety, temporal motion)
    anim_arrays: Dict[str, List[np.ndarray]] = {}
    max_fxb_cov = 0.0
    for slug in ("Area01_Lab_FX_Back", "Area01_Lab_Hero", "Area01_Lab_FX_Front"):
        sheet = Image.open(unity_root / f"Area01_Lab/{slug}_Sheet.png").convert("RGBA")
        assert sheet.size == (1080, 960) and max(sheet.size) <= 2048, f"{slug}_Sheet size {sheet.size}"
        _check_palette_and_binary_alpha(np.array(sheet), lab_allowed, f"{slug}_Sheet")

        frames_arr: List[np.ndarray] = []
        for fi in range(8):
            fimg = Image.open(unity_root / f"Area01_Lab/{slug}_Frames/{fi:02d}.png").convert("RGBA")
            assert fimg.size == (wc.CANVAS_W, wc.CANVAS_H), f"{slug} f{fi:02d} wrong size {fimg.size}"
            farr = np.array(fimg)
            _check_palette_and_binary_alpha(farr, lab_allowed, f"{slug}_f{fi:02d}")

            # Lossless 4x2 sheet parity check
            col, row = fi % 4, fi // 4
            crop = np.array(sheet.crop((col * wc.CANVAS_W, row * wc.CANVAS_H, (col + 1) * wc.CANVAS_W, (row + 1) * wc.CANVAS_H)))
            if np.count_nonzero(crop != farr) != 0:
                raise AssertionError(f"{slug}_Sheet cell {fi} does not match frame {fi:02d}.png losslessly!")

            # Interior bounds check (must stay inside inset=7 mask)
            leak = int(np.count_nonzero((farr[:, :, 3] > 0) & ~bleed_mask))
            assert leak == 0, f"{slug} f{fi:02d} has {leak}px outside inset=7 mask!"

            # FX_Back non-occlusion check
            if slug == "Area01_Lab_FX_Back":
                cov = 100.0 * int(np.count_nonzero((farr[:, :, 3] > 0) & inner_mask)) / int(np.count_nonzero(inner_mask))
                max_fxb_cov = max(max_fxb_cov, cov)
                assert cov <= 18.0, f"FX_Back f{fi:02d} coverage {cov:.2f}% > 18%"
                dark_blobs = int(
                    np.count_nonzero(
                        (farr[:, :, 3] > 0)
                        & (np.all(farr[:, :, :3] == (17, 27, 43), axis=-1) | np.all(farr[:, :, :3] == (37, 52, 73), axis=-1))
                    )
                )
                assert dark_blobs == 0, f"FX_Back f{fi:02d} has {dark_blobs} dark blob pixels!"

            # FX_Front LOCK_BOX silver check
            if slug == "Area01_Lab_FX_Front":
                lx0, ly0, lx1, ly1 = wc.LOCK_BOX
                lk = farr[ly0 : ly1 + 1, lx0 : lx1 + 1]
                silv = int(np.count_nonzero((lk[:, :, 3] > 0) & np.all(lk[:, :, :3] == (169, 184, 197), axis=-1)))
                assert silv == 0, f"FX_Front f{fi:02d} has {silv} #a9b8c5 pixels in LOCK_BOX!"

            # Hero lineless outer perimeter check
            if slug == "Area01_Lab_Hero":
                h_dark = _outer_perimeter_dark_ratio(farr, {(17, 27, 43)})
                assert h_dark <= 15.0, f"Hero f{fi:02d} outer perimeter #111b2b {h_dark:.2f}% > 15%"

            frames_arr.append(farr)

        # Temporal motion check: consecutive frames distinct AND smooth F7->F0 wrap continuity
        deltas: List[int] = []
        for fi in range(8):
            nxt = (fi + 1) % 8
            diff_px = int(np.count_nonzero(np.any(frames_arr[fi] != frames_arr[nxt], axis=-1)))
            assert diff_px > 0, f"{slug} frames {fi} and {nxt} are identical!"
            deltas.append(diff_px)
        med_step = float(np.median(deltas[:7]))
        wrap_ratio = deltas[7] / max(1.0, med_step)
        assert 0.4 <= wrap_ratio <= 1.8, f"{slug} abrupt F7->F0 wrap ratio {wrap_ratio:.2f} (deltas={deltas})"

        anim_arrays[slug] = frames_arr
    print(f"[PASS] 6. All 3 animated 8f layers (4x2 1080x960 lossless parity, FX_Back max cov={max_fxb_cov:.2f}%, 0 dark blobs, 0 LOCK_BOX silver, smooth F7->F0 wrap)")

    # 7. Dual-scale LABEL_BAND (y=336..407, x=56..214) check across ALL 8 frames
    max_comb_pct = 0.0
    for fi in range(8):
        comb = np.zeros((wc.LABEL_BAND_Y1 - wc.LABEL_BAND_Y0 + 1, wc.LABEL_BAND_X1 - wc.LABEL_BAND_X0 + 1), dtype=bool)
        for name, arr in [
            ("BackWall", arr_bw),
            ("ForeArch", arr_arch),
            ("FX_Back", anim_arrays["Area01_Lab_FX_Back"][fi]),
            ("Hero", anim_arrays["Area01_Lab_Hero"][fi]),
            ("FX_Front", anim_arrays["Area01_Lab_FX_Front"][fi]),
        ]:
            sub = arr[wc.LABEL_BAND_Y0 : wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
            bmask = (sub[:, :, 3] > 0) & (
                np.all(sub[:, :, :3] == (169, 184, 197), axis=-1)
                | np.all(sub[:, :, :3] == (66, 198, 217), axis=-1)
                | np.all(sub[:, :, :3] == (199, 123, 62), axis=-1)
            )
            pct = 100.0 * int(np.count_nonzero(bmask)) / bmask.size
            assert pct < 3.5, f"LABEL_BAND bright {name} f{fi:02d} = {pct:.2f}% >= 3.5%"
            comb |= bmask
        comb_pct = 100.0 * int(np.count_nonzero(comb)) / comb.size
        max_comb_pct = max(max_comb_pct, comb_pct)
        assert comb_pct < 6.0, f"LABEL_BAND bright COMBINED f{fi:02d} = {comb_pct:.2f}% >= 6.0%"
    print(f"[PASS] 7. Dual-scale LABEL_BAND calm across all 8 frames (max combined bright={max_comb_pct:.2f}% < 6.0%)")

    print("\nALL CHECKS PASSED (100%)")


if __name__ == "__main__":
    verify_all()
