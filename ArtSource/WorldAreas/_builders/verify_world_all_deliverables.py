"""Unified end-to-end deliverable verifier for World Map v2 (SharedStationBG + Areas 1..4).

Usage:
  python verify_world_all_deliverables.py --areas lab reactor
  python verify_world_all_deliverables.py --areas all
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path
from typing import Dict, List, Sequence, Set, Tuple

import numpy as np
from PIL import Image

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

import world_common as wc  # noqa: E402

AREA_CONFIGS: Dict[str, Dict] = {
    "lab": {
        "unity_dir": "Area01_Lab",
        "prefix": "Area01_Lab",
        "artsource_dir": "area01_lab",
        "palette": wc.LAB_PALETTE_7,
        "bright_hex": ("#a9b8c5", "#42c6d9", "#c77b3e"),
        "dark_blob_hex": ("#080c14", "#111b2b", "#253449"),
        "darkest_hex": ("#111b2b",),
    },
    "reactor": {
        "unity_dir": "Area02_Reactor",
        "prefix": "Area02_Reactor",
        "artsource_dir": "area02_reactor",
        "palette": wc.REACTOR_PALETTE_7,
        "bright_hex": ("#a9b8c5", "#c77b3e", "#ffad52"),
        "dark_blob_hex": ("#080c14", "#111b2b", "#253449"),
        "darkest_hex": ("#111b2b",),
    },
    "nexus": {
        "unity_dir": "Area03_Nexus",
        "prefix": "Area03_Nexus",
        "artsource_dir": "area03_nexus",
        "palette": wc.NEXUS_PALETTE_7,
        "bright_hex": ("#a9b8c5", "#42c6d9", "#ffad52"),
        "dark_blob_hex": ("#080c14", "#111b2b", "#253449"),
        "darkest_hex": ("#111b2b",),
    },
    "breach": {
        "unity_dir": "Area04_Breach",
        "prefix": "Area04_Breach",
        "artsource_dir": "area04_breach",
        "palette": wc.BREACH_PALETTE_7,
        "bright_hex": ("#a9b8c5", "#42c6d9", "#ffad52"),
        "dark_blob_hex": ("#080c14", "#111b2b", "#253449"),
        "darkest_hex": ("#080c14",),
    },
}


def _expected_area_files(unity_dir: str, prefix: str) -> Set[str]:
    return {
        f"{unity_dir}/{prefix}_BackWall.png",
        f"{unity_dir}/{prefix}_BackWall.aseprite",
        f"{unity_dir}/{prefix}_ForeArch.png",
        f"{unity_dir}/{prefix}_ForeArch.aseprite",
        f"{unity_dir}/{prefix}_FX_Back_Sheet.png",
        f"{unity_dir}/{prefix}_FX_Back.aseprite",
        f"{unity_dir}/{prefix}_Hero_Sheet.png",
        f"{unity_dir}/{prefix}_Hero.aseprite",
        f"{unity_dir}/{prefix}_FX_Front_Sheet.png",
        f"{unity_dir}/{prefix}_FX_Front.aseprite",
        *[f"{unity_dir}/{prefix}_FX_Back_Frames/{i:02d}.png" for i in range(8)],
        *[f"{unity_dir}/{prefix}_Hero_Frames/{i:02d}.png" for i in range(8)],
        *[f"{unity_dir}/{prefix}_FX_Front_Frames/{i:02d}.png" for i in range(8)],
    }


def _check_palette_and_binary_alpha(arr: np.ndarray, allowed_rgb: Set[Tuple[int, int, int]], label: str) -> None:
    alphas = set(np.unique(arr[:, :, 3]).tolist())
    if not alphas.issubset({0, 255}):
        raise AssertionError(f"[{label}] Non-binary alpha values: {sorted(alphas)}")
    opaque_rgb = arr[arr[:, :, 3] == 255][:, :3]
    if opaque_rgb.size == 0:
        raise AssertionError(f"[{label}] Image is completely transparent")
    used = {tuple(int(v) for v in row) for row in np.unique(opaque_rgb, axis=0)}
    extra = used - allowed_rgb
    if extra:
        raise AssertionError(f"[{label}] Off-palette RGB colors found: {sorted(extra)}")


def _outer_perimeter_dark_ratio(
    arr: np.ndarray,
    darkest_rgbs: Set[Tuple[int, int, int]],
    only_mask: np.ndarray | None = None,
) -> float:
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


def _verify_station_bg(unity_root: Path) -> None:
    expected = {
        "SharedStationBG/World_Station_BG_Far.png",
        "SharedStationBG/World_Station_BG_Far.aseprite",
        "SharedStationBG/World_Station_BG_Mid.png",
        "SharedStationBG/World_Station_BG_Mid.aseprite",
    }
    bg_root = unity_root / "SharedStationBG"
    actual = {
        f"SharedStationBG/{p.relative_to(bg_root).as_posix()}"
        for p in bg_root.rglob("*")
        if p.is_file() and p.suffix.lower() != ".meta"
    }
    assert actual == expected, f"SharedStationBG mismatch! missing={expected - actual} extra={actual - expected}"
    for rel in sorted(p for p in expected if p.endswith(".aseprite")):
        raw = (unity_root / rel).read_bytes()
        assert len(raw) >= 128 and raw[4:6] == b"\xe0\xa5", f"[{rel}] Invalid Aseprite magic header"

    bg_allowed = {wc.parse_hex(h) for h in wc.STATION_BG_PALETTE_7}
    bg_far = Image.open(unity_root / "SharedStationBG/World_Station_BG_Far.png").convert("RGBA")
    bg_mid = Image.open(unity_root / "SharedStationBG/World_Station_BG_Mid.png").convert("RGBA")
    for name, img in [("World_Station_BG_Far", bg_far), ("World_Station_BG_Mid", bg_mid)]:
        assert img.size == (wc.CANVAS_W, wc.CANVAS_H), f"{name} wrong size {img.size}"
        _check_palette_and_binary_alpha(np.array(img), bg_allowed, name)

    arr_far, arr_mid = np.array(bg_far), np.array(bg_mid)
    assert int(np.count_nonzero(arr_far[:, :, 3] != 255)) == 0, "BG_Far has transparent pixels"
    mid_dark = _outer_perimeter_dark_ratio(arr_mid, {(8, 12, 20), (17, 27, 43)})
    assert mid_dark <= 15.0, f"BG_Mid outer darkest perim {mid_dark:.2f}% > 15%"
    far_seam = float(np.mean(np.abs(arr_far[:, -1, :3].astype(np.float32) - arr_far[:, 0, :3].astype(np.float32))))
    far_ref = float(np.mean(np.abs(arr_far[:, 135, :3].astype(np.float32) - arr_far[:, 136, :3].astype(np.float32))))
    assert far_seam <= max(far_ref * 1.35, 25.0), f"BG_Far wrap-X seam MAE {far_seam:.2f} > ref {far_ref:.2f}"
    mid_diffs = np.mean(np.abs(arr_mid[:, 1:, :].astype(np.float32) - arr_mid[:, :-1, :].astype(np.float32)), axis=(0, 2))
    mid_seam = float(np.mean(np.abs(arr_mid[:, -1, :].astype(np.float32) - arr_mid[:, 0, :].astype(np.float32))))
    assert mid_seam <= max(float(np.median(mid_diffs)) * 2.5, 5.0), f"BG_Mid wrap-X seam MAE {mid_seam:.2f}"
    print(f"[PASS] SharedStationBG (4 files, 100% opaque BG_Far, BG_Mid perim={mid_dark:.2f}%, wrap-X MAE far={far_seam:.2f} mid={mid_seam:.2f})")


def _verify_area(area_key: str, unity_root: Path) -> None:
    cfg = AREA_CONFIGS[area_key]
    udir = cfg["unity_dir"]
    prefix = cfg["prefix"]
    area_root = unity_root / udir
    assert area_root.exists(), f"Missing Unity directory: {area_root}"

    expected = _expected_area_files(udir, prefix)
    actual = {
        f"{udir}/{p.relative_to(area_root).as_posix()}"
        for p in area_root.rglob("*")
        if p.is_file() and p.suffix.lower() != ".meta"
    }
    assert actual == expected, f"[{prefix}] Manifest mismatch! missing={sorted(expected - actual)} extra={sorted(actual - expected)}"

    for rel in sorted(p for p in expected if p.endswith(".aseprite")):
        raw = (unity_root / rel).read_bytes()
        assert len(raw) >= 128 and raw[4:6] == b"\xe0\xa5", f"[{rel}] Invalid Aseprite magic header"

    allowed = {wc.parse_hex(h) for h in cfg["palette"]}
    bright_rgbs = [wc.parse_hex(h) for h in cfg["bright_hex"]]
    dark_blob_rgbs = [wc.parse_hex(h) for h in cfg["dark_blob_hex"]]
    darkest_rgbs = {wc.parse_hex(h) for h in cfg["darkest_hex"]}

    outer_mask = wc.make_chamfered_mask(inset=0)
    bleed_mask = wc.make_chamfered_mask(inset=wc.PARALLAX_BLEED)
    inner_mask = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS)
    outer_rim_2px = outer_mask & ~wc.make_chamfered_mask(inset=2)

    bw = Image.open(area_root / f"{prefix}_BackWall.png").convert("RGBA")
    arch = Image.open(area_root / f"{prefix}_ForeArch.png").convert("RGBA")
    for name, img in [(f"{prefix}_BackWall", bw), (f"{prefix}_ForeArch", arch)]:
        assert img.size == (wc.CANVAS_W, wc.CANVAS_H), f"{name} wrong size {img.size}"
        _check_palette_and_binary_alpha(np.array(img), allowed, name)

    arr_bw, arr_arch = np.array(bw), np.array(arch)
    assert int(np.count_nonzero((arr_bw[:, :, 3] > 0) != bleed_mask)) == 0, f"[{prefix}] BackWall != inset=7 mask"
    assert int(np.count_nonzero((arr_arch[:, :, 3] > 0) & ~outer_mask)) == 0, f"[{prefix}] ForeArch exceeds VIEWPORT_OUTER"
    arch_dark = _outer_perimeter_dark_ratio(arr_arch, darkest_rgbs, only_mask=outer_rim_2px)
    assert arch_dark <= 15.0, f"[{prefix}] ForeArch outer darkest perim {arch_dark:.2f}% > 15%"

    # Runtime +-6px Euclidean maskless occlusion check across all 8 vectors
    bw_a, arch_a = arr_bw[:, :, 3] > 0, arr_arch[:, :, 3] > 0
    for dx, dy in [(-6, 0), (6, 0), (0, -6), (0, 6), (-4, -4), (4, 4), (-4, 4), (4, -4)]:
        sh = np.zeros_like(bw_a)
        sy0, sy1 = max(0, -dy), min(wc.CANVAS_H, wc.CANVAS_H - dy)
        sx0, sx1 = max(0, -dx), min(wc.CANVAS_W, wc.CANVAS_W - dx)
        sh[sy0 + dy : sy1 + dy, sx0 + dx : sx1 + dx] = bw_a[sy0:sy1, sx0:sx1]
        assert int(np.count_nonzero(sh & ~outer_mask)) == 0, f"[{prefix}] Overhang at ({dx},{dy})"
        assert int(np.count_nonzero(inner_mask & ~(sh | arch_a))) == 0, f"[{prefix}] Hole at ({dx},{dy})"

    # Animated 8-frame layers
    anim_arrays: Dict[str, List[np.ndarray]] = {}
    max_fxb_cov = 0.0
    wrap_ratios: Dict[str, float] = {}
    for layer_tag in ("FX_Back", "Hero", "FX_Front"):
        slug = f"{prefix}_{layer_tag}"
        sheet = Image.open(area_root / f"{slug}_Sheet.png").convert("RGBA")
        assert sheet.size == (1080, 960) and max(sheet.size) <= 2048, f"{slug}_Sheet size {sheet.size}"
        _check_palette_and_binary_alpha(np.array(sheet), allowed, f"{slug}_Sheet")

        frames_arr: List[np.ndarray] = []
        for fi in range(8):
            fimg = Image.open(area_root / f"{slug}_Frames/{fi:02d}.png").convert("RGBA")
            assert fimg.size == (wc.CANVAS_W, wc.CANVAS_H), f"{slug} f{fi:02d} wrong size"
            farr = np.array(fimg)
            _check_palette_and_binary_alpha(farr, allowed, f"{slug}_f{fi:02d}")
            col, row = fi % 4, fi // 4
            crop = np.array(sheet.crop((col * wc.CANVAS_W, row * wc.CANVAS_H, (col + 1) * wc.CANVAS_W, (row + 1) * wc.CANVAS_H)))
            assert int(np.count_nonzero(crop != farr)) == 0, f"{slug}_Sheet cell {fi} mismatch"
            assert int(np.count_nonzero((farr[:, :, 3] > 0) & ~bleed_mask)) == 0, f"{slug} f{fi:02d} outside inset=7 mask"

            if layer_tag == "FX_Back":
                cov = 100.0 * int(np.count_nonzero((farr[:, :, 3] > 0) & inner_mask)) / int(np.count_nonzero(inner_mask))
                max_fxb_cov = max(max_fxb_cov, cov)
                assert cov <= 18.0, f"{slug} f{fi:02d} cov {cov:.2f}% > 18%"
                db_mask = np.zeros(farr.shape[:2], dtype=bool)
                for drgb in dark_blob_rgbs:
                    db_mask |= np.all(farr[:, :, :3] == drgb, axis=-1)
                assert int(np.count_nonzero((farr[:, :, 3] > 0) & db_mask)) == 0, f"{slug} f{fi:02d} contains dark blobs!"

            if layer_tag == "FX_Front":
                lx0, ly0, lx1, ly1 = wc.LOCK_BOX
                lk = farr[ly0 : ly1 + 1, lx0 : lx1 + 1]
                silv = int(np.count_nonzero((lk[:, :, 3] > 0) & np.all(lk[:, :, :3] == (169, 184, 197), axis=-1)))
                assert silv == 0, f"{slug} f{fi:02d} has {silv} #a9b8c5 px in LOCK_BOX!"

            if layer_tag == "Hero":
                h_dark = _outer_perimeter_dark_ratio(farr, darkest_rgbs)
                assert h_dark <= 15.0, f"{slug} f{fi:02d} outer darkest perim {h_dark:.2f}% > 15%"

            frames_arr.append(farr)

        deltas = [
            int(np.count_nonzero(np.any(frames_arr[fi] != frames_arr[(fi + 1) % 8], axis=-1)))
            for fi in range(8)
        ]
        for fi, dpx in enumerate(deltas):
            assert dpx > 0, f"{slug} frames {fi}->{(fi + 1) % 8} identical!"
        wr = deltas[7] / max(1.0, float(np.median(deltas[:7])))
        wrap_ratios[layer_tag] = wr
        assert 0.4 <= wr <= 1.8, f"{slug} abrupt F7->F0 wrap ratio {wr:.2f} (deltas={deltas})"
        anim_arrays[layer_tag] = frames_arr

    # Dual-scale LABEL_BAND check across ALL 8 frames
    max_comb = 0.0
    for fi in range(8):
        comb = np.zeros((wc.LABEL_BAND_Y1 - wc.LABEL_BAND_Y0 + 1, wc.LABEL_BAND_X1 - wc.LABEL_BAND_X0 + 1), dtype=bool)
        for lname, arr in [
            ("BackWall", arr_bw),
            ("ForeArch", arr_arch),
            ("FX_Back", anim_arrays["FX_Back"][fi]),
            ("Hero", anim_arrays["Hero"][fi]),
            ("FX_Front", anim_arrays["FX_Front"][fi]),
        ]:
            sub = arr[wc.LABEL_BAND_Y0 : wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
            bmask = np.zeros(sub.shape[:2], dtype=bool)
            for brgb in bright_rgbs:
                bmask |= np.all(sub[:, :, :3] == brgb, axis=-1)
            bmask &= (sub[:, :, 3] > 0)
            pct = 100.0 * int(np.count_nonzero(bmask)) / bmask.size
            assert pct < 3.5, f"[{prefix}] LABEL_BAND bright {lname} f{fi:02d} = {pct:.2f}% >= 3.5%"
            comb |= bmask
        comb_pct = 100.0 * int(np.count_nonzero(comb)) / comb.size
        max_comb = max(max_comb, comb_pct)
        assert comb_pct < 6.0, f"[{prefix}] LABEL_BAND combined f{fi:02d} = {comb_pct:.2f}% >= 6.0%"

    # Check QA-5 full visual-plan coverage in ArtSource review_pack/qa_report.json
    qa_reports = sorted((wc.ROOT_DIR / cfg["artsource_dir"]).rglob("*qa_report*.json"))
    assert len(qa_reports) == 5, f"[{prefix}] Expected 5 QA reports, found {len(qa_reports)}"
    for rp in qa_reports:
        assert "limited_no_visual_plan" not in rp.read_text(encoding="utf-8"), f"[{prefix}] QA-5 limited in {rp}"

    print(
        f"[PASS] {prefix} (34 files, exact 7 colors, 0 holes/overhang +-6px, FX_Back max={max_fxb_cov:.2f}%, "
        f"LABEL max={max_comb:.2f}%, wrap={wrap_ratios['FX_Back']:.2f}/{wrap_ratios['Hero']:.2f}/{wrap_ratios['FX_Front']:.2f}, QA-5 5/5)"
    )


def verify_areas(area_keys: Sequence[str], unity_root: Path = wc.UNITY_WORLD_DIR) -> None:
    _verify_station_bg(unity_root)
    for k in area_keys:
        _verify_area(k, unity_root)

    # Confirm zero extra top-level folders/stray files in Assets/Sprites/UI/World/
    allowed_dirs = {"SharedStationBG"} | {AREA_CONFIGS[k]["unity_dir"] for k in area_keys}
    actual_dirs = {p.name for p in unity_root.iterdir() if p.is_dir()}
    stray_top = [p.name for p in unity_root.iterdir() if p.is_file() and p.suffix.lower() != ".meta"]
    assert not stray_top, f"Stray top-level files in {unity_root}: {stray_top}"
    if set(area_keys) == set(AREA_CONFIGS.keys()):
        assert actual_dirs == allowed_dirs, f"Top-level dir mismatch: actual={actual_dirs}, expected={allowed_dirs}"

    total_files = 4 + 34 * len(area_keys)
    print(f"\nALL CHECKS PASSED (100% — {total_files} clean Unity files verified across SharedStationBG + {list(area_keys)})")


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--areas", nargs="+", default=["all"], help="Subset of: lab reactor nexus breach, or 'all'")
    args = ap.parse_args()
    keys = ["lab", "reactor", "nexus", "breach"] if "all" in args.areas else args.areas
    verify_areas(keys)


if __name__ == "__main__":
    main()
