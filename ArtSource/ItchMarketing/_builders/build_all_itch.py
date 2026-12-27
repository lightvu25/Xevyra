"""Orchestrator for Xevyra itch.io Animated Pixel-Art Marketing Assets (32px PPU / 5x Integer Export).

Usage:
  python ArtSource/ItchMarketing/_builders/build_all_itch.py --master-only
      Builds Master Frame 0 for Cover (126x100 -> 5x 630x500) & Banner (192x40 -> 5x 960x200),
      validates both visual_plan.json with `pixelsmith plan check --strict`,
      runs `pixelsmith scene check --visual-plan ...`, and renders Master Frame 0 review boards.

  python ArtSource/ItchMarketing/_builders/build_all_itch.py --all
      Runs full 8-frame Cover + 12-frame Banner production through Pixelsmith
      scene build (--qa, --sheet, --apng), package verify, scene review-pack,
      exports exact 5x nearest-neighbor GIFs & PNGs to Build/Itch/Marketing/,
      generates full contact sheets & frame diffs, and runs strict automated QA.
"""
from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

import numpy as np
from PIL import Image, ImageDraw

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from build_itch_banner import SLUG as BANNER_SLUG, build_banner  # noqa: E402
from build_itch_cover import SLUG as COVER_SLUG, build_cover  # noqa: E402
from itch_common import (  # noqa: E402
    BANNER_DURATION_MS,
    BANNER_FRAMES,
    BANNER_SCALE,
    COVER_DURATION_MS,
    COVER_FRAMES,
    COVER_SCALE,
    EXPORT_DIR,
    ITCH_BG2_RGB,
    ROOT_DIR,
    XEVYRA_PALETTE_11,
    composite_on_color,
    render_master_review_board,
    scale_nn,
)
from pixelsmith.palette import parse_hex  # noqa: E402


def _run_cmd(cmd: List[str], allow_fail: bool = False) -> int:
    print(">>", " ".join(cmd))
    res = subprocess.run(cmd, check=False)
    if res.returncode != 0 and not allow_fail:
        raise RuntimeError(f"Command failed (exit {res.returncode}): {' '.join(cmd)}")
    return res.returncode


def save_exact_indexed_gif(
    frames_rgba: Sequence[Image.Image],
    palette_hex: Sequence[str],
    out_path: Path,
    duration_ms: int,
    transparent: bool = False,
) -> None:
    """Encode exact indexed animated GIF with zero palette drift and crisp binary transparency."""
    rgbs = [parse_hex(h) for h in palette_hex]
    rgb_to_idx: Dict[Tuple[int, int, int], int] = {rgb: idx for idx, rgb in enumerate(rgbs)}
    trans_idx = len(rgbs)

    flat_pal: List[int] = []
    for r, g, b in rgbs:
        flat_pal.extend([r, g, b])
    if transparent:
        flat_pal.extend([255, 0, 255])
    while len(flat_pal) < 256 * 3:
        flat_pal.extend([0, 0, 0])

    p_frames: List[Image.Image] = []
    for fi, im in enumerate(frames_rgba):
        arr = np.asarray(im.convert("RGBA"), dtype=np.uint8)
        h, w = arr.shape[:2]
        idx_arr = np.full((h, w), trans_idx if transparent else 0, dtype=np.uint8)
        alpha = arr[:, :, 3]
        alphas = set(np.unique(alpha).tolist())
        if not alphas.issubset({0, 255}):
            raise ValueError(f"Frame {fi} has non-binary alpha: {sorted(alphas)}")
        if not transparent and 0 in alphas:
            raise ValueError(f"Opaque GIF frame {fi} contains transparent pixels!")

        opaque_mask = alpha == 255
        for rgb, idx in rgb_to_idx.items():
            m = (
                opaque_mask
                & (arr[:, :, 0] == rgb[0])
                & (arr[:, :, 1] == rgb[1])
                & (arr[:, :, 2] == rgb[2])
            )
            idx_arr[m] = idx

        matched = np.zeros((h, w), dtype=bool)
        for idx in range(len(rgbs)):
            matched |= idx_arr == idx
        if np.any(opaque_mask & ~matched):
            raise ValueError(f"Frame {fi} contains off-palette opaque RGB pixels!")

        pim = Image.fromarray(idx_arr, mode="P")
        pim.putpalette(flat_pal)
        p_frames.append(pim)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    save_kwargs = dict(
        save_all=True,
        append_images=p_frames[1:],
        duration=duration_ms,
        loop=0,
        disposal=2,
        optimize=False,
    )
    if transparent:
        save_kwargs["transparency"] = trans_idx
    p_frames[0].save(out_path, **save_kwargs)


def render_contact_and_diff_sheets(
    frames_1x: Sequence[Image.Image],
    out_dir: Path,
    slug: str,
    cols: int,
    display_scale: int = 2,
    bg_rgb: Tuple[int, int, int] | None = None,
) -> Tuple[Path, Path]:
    """Render full all-frame contact sheet and consecutive frame-diff sheet (including loop wrap)."""
    out_dir.mkdir(parents=True, exist_ok=True)
    n = len(frames_1x)
    w, h = frames_1x[0].size
    dw, dh = w * display_scale, h * display_scale
    rows = (n + cols - 1) // cols
    pad = 8
    header = 24

    sheet = Image.new("RGBA", (dw * cols + pad * (cols + 1), dh * rows + pad * (rows + 1) + header), (10, 14, 22, 255))
    ds = ImageDraw.Draw(sheet)
    ds.text((pad, 6), f"{slug.upper()} - ALL {n} FRAMES ({w}x{h} NATIVE SHOWN AT {display_scale}x)", fill=(220, 230, 238, 255))
    for i, im in enumerate(frames_1x):
        col, row = i % cols, i // cols
        px = pad + col * (dw + pad)
        py = header + pad + row * (dh + pad)
        cell_1x = composite_on_color(im, bg_rgb) if bg_rgb is not None else im.convert("RGBA")
        sheet.paste(scale_nn(cell_1x, display_scale), (px, py))
        ds.text((px + 3, py + 2), f"F{i:02d}", fill=(66, 198, 217, 235))
    p_contact = out_dir / f"{slug}_contact.png"
    sheet.save(p_contact)

    diff_sheet = Image.new("RGBA", (dw * cols + pad * (cols + 1), dh * rows + pad * (rows + 1) + header), (10, 14, 22, 255))
    dd = ImageDraw.Draw(diff_sheet)
    dd.text((pad, 6), f"{slug.upper()} - CONSECUTIVE FRAME DIFFS (INCLUDING WRAP F{n-1:02d}->F00)", fill=(255, 173, 82, 255))
    for i in range(n):
        nxt = (i + 1) % n
        a = np.asarray(frames_1x[i].convert("RGBA"), dtype=np.uint8)
        b = np.asarray(frames_1x[nxt].convert("RGBA"), dtype=np.uint8)
        changed = np.any(a != b, axis=-1)
        vis = np.zeros((h, w, 4), dtype=np.uint8)
        vis[:, :, :3] = (b[:, :, :3].astype(np.float32) * 0.25).astype(np.uint8)
        vis[:, :, 3] = 255
        vis[changed] = (255, 64, 200, 255)
        dim = scale_nn(Image.fromarray(vis, "RGBA"), display_scale)
        col, row = i % cols, i // cols
        px = pad + col * (dw + pad)
        py = header + pad + row * (dh + pad)
        diff_sheet.paste(dim, (px, py))
        cnt = int(np.count_nonzero(changed))
        dd.text((px + 3, py + 2), f"F{i:02d}->F{nxt:02d} ({cnt}px)", fill=(220, 230, 238, 240))
    p_diff = out_dir / f"{slug}_diff.png"
    diff_sheet.save(p_diff)
    return p_contact, p_diff


def run_master_only() -> None:
    print("=== Step 1: Cleaning old frames & building Master Frame 0 (32px PPU) ===")
    for folder in ("cover", "banner"):
        fdir = ROOT_DIR / folder / "frames"
        if fdir.exists():
            shutil.rmtree(fdir)
    cover_c = build_cover(ROOT_DIR, master_only=True)
    banner_c = build_banner(ROOT_DIR, master_only=True)

    print("\n=== Step 2: Validating visual_plan.json (--strict) & Master Frame 0 Scene QA ===")
    for folder in ("cover", "banner"):
        adir = ROOT_DIR / folder
        _run_cmd(["pixelsmith", "plan", "check", str(adir / "visual_plan.json"), "--strict"])
        _run_cmd([
            "pixelsmith",
            "scene",
            "check",
            str(adir / "scene.json"),
            "--visual-plan",
            str(adir / "visual_plan.json"),
        ])

    print("\n=== Step 3: Rendering Master Frame 0 Review Boards (1x, 5x, #111B2B preview) ===")
    boards = render_master_review_board(
        cover_c.to_grid().to_image(scale=1),
        banner_c.to_grid().to_image(scale=1),
        ROOT_DIR / "master_previews",
    )
    for k, p in boards.items():
        print(f"  [{k}] {p}")


def run_full_production() -> None:
    print("=== Step 1: Generating Full Animation Frames (Cover 8f + Banner 12f) ===")
    for folder in ("cover", "banner"):
        fdir = ROOT_DIR / folder / "frames"
        if fdir.exists():
            shutil.rmtree(fdir)
    build_cover(ROOT_DIR, master_only=False)
    build_banner(ROOT_DIR, master_only=False)

    print("\n=== Step 2: Running Pixelsmith Plan Check, Scene Build (--qa), Package Verify & Review Pack ===")
    for folder in ("cover", "banner"):
        adir = ROOT_DIR / folder
        out_dir = adir / "out"
        if out_dir.exists():
            shutil.rmtree(out_dir)
        _run_cmd(["pixelsmith", "plan", "check", str(adir / "visual_plan.json"), "--strict"])
        _run_cmd([
            "pixelsmith",
            "scene",
            "build",
            str(adir / "scene.json"),
            "--out",
            str(out_dir),
            "--visual-plan",
            str(adir / "visual_plan.json"),
            "--qa",
            "--sheet",
            "--apng",
        ])
        _run_cmd(["pixelsmith", "package", "verify", str(out_dir)])
        _run_cmd([
            "pixelsmith",
            "scene",
            "review-pack",
            str(adir / "scene.json"),
            "--out",
            str(adir / "review_pack"),
            "--visual-plan",
            str(adir / "visual_plan.json"),
        ])

    print("\n=== Step 3: Exporting Exact 5x Nearest-Neighbor GIFs & PNGs to Build/Itch/Marketing/ ===")
    EXPORT_DIR.mkdir(parents=True, exist_ok=True)
    final_previews = ROOT_DIR / "final_previews"
    final_previews.mkdir(parents=True, exist_ok=True)

    # Cover (126x100 -> 5x -> 630x500, opaque)
    cov_1x = [
        Image.open(ROOT_DIR / "cover" / "out" / "composite_frames" / f"{fi:03d}.png").convert("RGBA")
        for fi in range(COVER_FRAMES)
    ]
    cov_5x = [scale_nn(im, COVER_SCALE) for im in cov_1x]
    cov_5x[0].save(EXPORT_DIR / "xevyra_itch_cover_630x500.png")
    save_exact_indexed_gif(
        cov_5x,
        XEVYRA_PALETTE_11,
        EXPORT_DIR / "xevyra_itch_cover_630x500.gif",
        duration_ms=COVER_DURATION_MS,
        transparent=False,
    )
    render_contact_and_diff_sheets(cov_1x, final_previews, COVER_SLUG, cols=4, display_scale=2, bg_rgb=None)

    # Banner (192x40 -> 5x -> 960x200, transparent!)
    ban_1x = [
        Image.open(ROOT_DIR / "banner" / "out" / "composite_frames" / f"{fi:03d}.png").convert("RGBA")
        for fi in range(BANNER_FRAMES)
    ]
    ban_5x = [scale_nn(im, BANNER_SCALE) for im in ban_1x]
    ban_5x[0].save(EXPORT_DIR / "xevyra_itch_banner_960x200.png")
    save_exact_indexed_gif(
        ban_5x,
        XEVYRA_PALETTE_11,
        EXPORT_DIR / "xevyra_itch_banner_960x200.gif",
        duration_ms=BANNER_DURATION_MS,
        transparent=True,
    )
    render_contact_and_diff_sheets(ban_1x, final_previews, BANNER_SLUG, cols=3, display_scale=2, bg_rgb=ITCH_BG2_RGB)

    # Inspection GIF of Banner composited over #111B2B inside final_previews/
    ban_5x_navy = [composite_on_color(im, ITCH_BG2_RGB) for im in ban_5x]
    save_exact_indexed_gif(
        ban_5x_navy,
        XEVYRA_PALETTE_11,
        final_previews / "banner_preview_on_navy_960x200.gif",
        duration_ms=BANNER_DURATION_MS,
        transparent=False,
    )

    print("\n=== Step 4: Running Strict Deliverable Verification ===")
    verifier = BUILDERS_DIR / "verify_itch_deliverables.py"
    if verifier.exists():
        _run_cmd([sys.executable, str(verifier)])


def run_cover_only_production() -> None:
    """Full 8-frame production & 5x export for approved Deliverable 1 (Cover) only."""
    print("=== Cover Full Production (8f, 126x100 -> 5x -> 630x500) ===")
    adir = ROOT_DIR / "cover"
    fdir = adir / "frames"
    if fdir.exists():
        shutil.rmtree(fdir)
    build_cover(ROOT_DIR, master_only=False)

    out_dir = adir / "out"
    if out_dir.exists():
        shutil.rmtree(out_dir)
    _run_cmd(["pixelsmith", "plan", "check", str(adir / "visual_plan.json"), "--strict"])
    _run_cmd([
        "pixelsmith",
        "scene",
        "build",
        str(adir / "scene.json"),
        "--out",
        str(out_dir),
        "--visual-plan",
        str(adir / "visual_plan.json"),
        "--qa",
        "--sheet",
        "--apng",
    ])
    _run_cmd(["pixelsmith", "package", "verify", str(out_dir)])
    _run_cmd([
        "pixelsmith",
        "scene",
        "review-pack",
        str(adir / "scene.json"),
        "--out",
        str(adir / "review_pack"),
        "--visual-plan",
        str(adir / "visual_plan.json"),
    ])

    EXPORT_DIR.mkdir(parents=True, exist_ok=True)
    final_previews = ROOT_DIR / "final_previews"
    final_previews.mkdir(parents=True, exist_ok=True)

    cov_1x = [
        Image.open(out_dir / "composite_frames" / f"{fi:03d}.png").convert("RGBA")
        for fi in range(COVER_FRAMES)
    ]
    cov_5x = [scale_nn(im, COVER_SCALE) for im in cov_1x]
    cov_5x[0].save(EXPORT_DIR / "xevyra_itch_cover_630x500.png")
    save_exact_indexed_gif(
        cov_5x,
        XEVYRA_PALETTE_11,
        EXPORT_DIR / "xevyra_itch_cover_630x500.gif",
        duration_ms=COVER_DURATION_MS,
        transparent=False,
    )
    render_contact_and_diff_sheets(cov_1x, final_previews, COVER_SLUG, cols=4, display_scale=2, bg_rgb=None)
    print(f"[EXPORT] Cover PNG + GIF -> {EXPORT_DIR}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--master-only", action="store_true")
    group.add_argument("--cover-prod", action="store_true")
    group.add_argument("--all", action="store_true")
    args = parser.parse_args()
    if args.master_only:
        run_master_only()
    elif args.cover_prod:
        run_cover_only_production()
    else:
        run_full_production()
