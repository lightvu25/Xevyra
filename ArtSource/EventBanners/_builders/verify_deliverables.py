"""Publish clean Art Assets to Unity (`Assets/Sprites/UI/Events/`) and verify strict pixel invariants.

Checks enforced across all 3 Event Banners:
  - Background frames: 7 PNGs of 180x100, 100% opaque (min alpha == 255), exact locked 7-color palette
  - Background sheet: 1260x100 PNG with exact 0px RGBA parity against individual frames
  - Subject frames: 7 PNGs of 100x100, binary alpha (0 or 255), transparent outer pixels,
    exact locked 7-color palette, safe >=2px margin from all 4 canvas edges (zero clipping)
  - Subject sheet: 700x100 PNG with exact 0px RGBA parity against individual frames
  - Combined unique opaque RGB colors across BG + Subject <= 7 and subset of locked palette
  - Both BG and Subject genuinely animate (non-zero delta on every frame step including wrap 6 -> 0)
  - All 9 native editable `.aseprite` files present and non-empty
  - Zero stray non-art files (.json, .gif, .pgrid) inside `Assets/Sprites/UI/Events/`
"""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_gravity_tower import PALETTE as PAL_GRAVITY  # noqa: E402
from build_neon_maze_rush import PALETTE as PAL_NEON  # noqa: E402
from build_sector_star_hunt import PALETTE as PAL_STAR  # noqa: E402
from common import (  # noqa: E402
    BG_H,
    BG_W,
    NUM_FRAMES,
    ROOT_DIR,
    SUB_H,
    SUB_W,
    UNITY_EVENTS_DIR,
)
from pixelsmith.palette import parse_hex  # noqa: E402

BANNERS: List[Tuple[str, str, Sequence[str]]] = [
    ("gravity_tower", "GravityTower", PAL_GRAVITY),
    ("neon_maze_rush", "NeonMazeRush", PAL_NEON),
    ("sector_star_hunt", "SectorStarHunt", PAL_STAR),
]


def _load_rgba(path: Path) -> np.ndarray:
    return np.asarray(Image.open(path).convert("RGBA"), dtype=np.uint8)


def _unique_opaque_rgb(arr: np.ndarray) -> set[Tuple[int, int, int]]:
    mask = arr[..., 3] > 0
    if not mask.any():
        return set()
    pts = np.unique(arr[mask, :3], axis=0)
    return {(int(r), int(g), int(b)) for r, g, b in pts}


def publish_all() -> None:
    """Copy verified Form A/B/C art deliverables from ArtSource to Assets/Sprites/UI/Events/."""
    UNITY_EVENTS_DIR.mkdir(parents=True, exist_ok=True)
    for slug, unity_name, _ in BANNERS:
        src_banner = ROOT_DIR / slug
        bg_out = src_banner / "background" / "out"
        sub_out = src_banner / "subject" / "out"
        comp_out = src_banner / "composite_out"

        dst_dir = UNITY_EVENTS_DIR / unity_name
        bg_frames_dst = dst_dir / f"{unity_name}_BG_Frames"
        sub_frames_dst = dst_dir / f"{unity_name}_Subject_Frames"
        bg_frames_dst.mkdir(parents=True, exist_ok=True)
        sub_frames_dst.mkdir(parents=True, exist_ok=True)

        # Assemble lossless 1x7 horizontal sprite sheets directly from verified composite_frames
        # (1260x100 for BG, 700x100 for Subject -> zero empty cells when slicing in Unity!)
        bg_frame_imgs = [Image.open(bg_out / "composite_frames" / f"{fi:03d}.png").convert("RGBA") for fi in range(NUM_FRAMES)]
        sub_frame_imgs = [Image.open(sub_out / "composite_frames" / f"{fi:03d}.png").convert("RGBA") for fi in range(NUM_FRAMES)]

        bg_strip = Image.new("RGBA", (BG_W * NUM_FRAMES, BG_H), (0, 0, 0, 0))
        sub_strip = Image.new("RGBA", (SUB_W * NUM_FRAMES, SUB_H), (0, 0, 0, 0))
        for fi in range(NUM_FRAMES):
            bg_strip.paste(bg_frame_imgs[fi], (fi * BG_W, 0))
            sub_strip.paste(sub_frame_imgs[fi], (fi * SUB_W, 0))
        bg_strip.save(dst_dir / f"{unity_name}_BG_Sheet.png")
        sub_strip.save(dst_dir / f"{unity_name}_Subject_Sheet.png")

        # Copy native editable multi-layer .aseprite files
        shutil.copy2(bg_out / f"{slug}_bg.aseprite", dst_dir / f"{unity_name}_BG.aseprite")
        shutil.copy2(sub_out / f"{slug}_subject.aseprite", dst_dir / f"{unity_name}_Subject.aseprite")
        shutil.copy2(comp_out / f"{slug}_composite.aseprite", dst_dir / f"{unity_name}_Composite.aseprite")

        # Copy individual lossless frame PNGs
        for fi in range(NUM_FRAMES):
            shutil.copy2(
                bg_out / "composite_frames" / f"{fi:03d}.png",
                bg_frames_dst / f"{unity_name}_BG_{fi:02d}.png",
            )
            shutil.copy2(
                sub_out / "composite_frames" / f"{fi:03d}.png",
                sub_frames_dst / f"{unity_name}_Subject_{fi:02d}.png",
            )

        print(f"[PUBLISH] {unity_name} -> {dst_dir}")


def build_inspection_contact_sheets(dest_dir: Path) -> None:
    """Create zoomed 2x/3x 7-frame vertical contact sheets for visual inspection of EVERY frame."""
    dest_dir.mkdir(parents=True, exist_ok=True)
    for slug, unity_name, _ in BANNERS:
        src_banner = ROOT_DIR / slug
        bg_frames = [Image.open(src_banner / "background" / "out" / "composite_frames" / f"{i:03d}.png").convert("RGBA") for i in range(NUM_FRAMES)]
        sub_frames = [Image.open(src_banner / "subject" / "out" / "composite_frames" / f"{i:03d}.png").convert("RGBA") for i in range(NUM_FRAMES)]
        comp_frames = [Image.open(src_banner / "composite_out" / "composite_frames" / f"{i:03d}.png").convert("RGBA") for i in range(NUM_FRAMES)]

        # Copy animated GIFs (both 1x and 3x upscaled nearest-neighbor for crisp viewing)
        for kind, frames in (("bg", bg_frames), ("subject", sub_frames), ("composite", comp_frames)):
            src_gif = (
                src_banner / "background" / "out" / f"{slug}_bg.gif"
                if kind == "bg"
                else (
                    src_banner / "subject" / "out" / f"{slug}_subject.gif"
                    if kind == "subject"
                    else src_banner / "composite_out" / f"{slug}_composite.gif"
                )
            )
            shutil.copy2(src_gif, dest_dir / f"{slug}_{kind}_1x.gif")

        # Build a crisp 3x vertical 7-row strip: [BG | Subject(on dark checker) | Composite]
        scale = 3
        pad = 6
        row_w = (BG_W + SUB_W + BG_W) * scale + pad * 4
        row_h = BG_H * scale
        sheet = Image.new("RGBA", (row_w, row_h * NUM_FRAMES + pad * (NUM_FRAMES + 1)), (12, 14, 18, 255))

        for fi in range(NUM_FRAMES):
            y_off = pad + fi * (row_h + pad)
            bg_s = bg_frames[fi].resize((BG_W * scale, BG_H * scale), Image.Resampling.NEAREST)
            sub_s = sub_frames[fi].resize((SUB_W * scale, SUB_H * scale), Image.Resampling.NEAREST)
            comp_s = comp_frames[fi].resize((BG_W * scale, BG_H * scale), Image.Resampling.NEAREST)

            # Checkerboard behind transparent Subject for inspection clarity
            cb = np.full((SUB_H * scale, SUB_W * scale, 4), (24, 28, 36, 255), dtype=np.uint8)
            yy, xx = np.indices((SUB_H * scale, SUB_W * scale))
            cb[((xx // 12) + (yy // 12)) % 2 == 1] = (36, 42, 52, 255)
            sub_cb = Image.alpha_composite(Image.fromarray(cb, "RGBA"), sub_s)

            sheet.paste(bg_s, (pad, y_off))
            sheet.paste(sub_cb, (pad * 2 + BG_W * scale, y_off))
            sheet.paste(comp_s, (pad * 3 + (BG_W + SUB_W) * scale, y_off))

        sheet.save(dest_dir / f"{slug}_all7_3x.png")
        # Also save 1x horizontal composite sheet & upscaled 3x animated composite GIF
        shutil.copy2(src_banner / "composite_out" / f"{slug}_composite_sheet.png", dest_dir / f"{slug}_composite_sheet_1x.png")
        comp_3x = [im.resize((BG_W * 3, BG_H * 3), Image.Resampling.NEAREST) for im in comp_frames]
        comp_3x[0].save(
            dest_dir / f"{slug}_composite_3x.gif",
            save_all=True,
            append_images=comp_3x[1:],
            duration=130,
            loop=0,
            disposal=2,
        )
        print(f"[CONTACT] Built 7-frame inspection visuals for {slug}")


def verify_all() -> bool:
    errors: List[str] = []
    allowed_exts = {".png", ".aseprite", ".meta"}

    for slug, unity_name, pal_hex in BANNERS:
        pal_set = {parse_hex(h) for h in pal_hex}
        dst_dir = UNITY_EVENTS_DIR / unity_name
        if not dst_dir.exists():
            errors.append(f"{unity_name}: destination directory missing ({dst_dir})")
            continue

        # Check no stray non-art files in Unity folder
        for p in dst_dir.rglob("*"):
            if p.is_file() and p.suffix.lower() not in allowed_exts:
                errors.append(f"{unity_name}: disallowed file in Unity Assets: {p}")

        # Verify all 3 .aseprite files exist and are non-empty
        for suffix in ("BG", "Subject", "Composite"):
            ase = dst_dir / f"{unity_name}_{suffix}.aseprite"
            if not ase.exists() or ase.stat().st_size < 128:
                errors.append(f"{unity_name}: missing or invalid {ase.name}")

        # Load & check BG frames + sheet
        bg_arrs: List[np.ndarray] = []
        combined_rgb: set[Tuple[int, int, int]] = set()
        for fi in range(NUM_FRAMES):
            fp = dst_dir / f"{unity_name}_BG_Frames" / f"{unity_name}_BG_{fi:02d}.png"
            if not fp.exists():
                errors.append(f"{unity_name}: missing BG frame {fp.name}")
                continue
            arr = _load_rgba(fp)
            if arr.shape != (BG_H, BG_W, 4):
                errors.append(f"{unity_name}: BG f{fi:02d} shape {arr.shape} != {(BG_H, BG_W, 4)}")
            if int(arr[..., 3].min()) != 255:
                errors.append(f"{unity_name}: BG f{fi:02d} has transparent/partial-alpha pixels (min alpha {arr[...,3].min()})")
            cols = _unique_opaque_rgb(arr)
            if not cols.issubset(pal_set):
                errors.append(f"{unity_name}: BG f{fi:02d} off-palette colors: {cols - pal_set}")
            combined_rgb |= cols
            bg_arrs.append(arr)

        bg_sheet_path = dst_dir / f"{unity_name}_BG_Sheet.png"
        if not bg_sheet_path.exists():
            errors.append(f"{unity_name}: missing BG sheet")
        else:
            sh = _load_rgba(bg_sheet_path)
            expected_sh = np.concatenate(bg_arrs, axis=1)
            if sh.shape != (BG_H, BG_W * NUM_FRAMES, 4) or not np.array_equal(sh, expected_sh):
                errors.append(f"{unity_name}: BG sheet parity mismatch (shape {sh.shape})")

        # Load & check Subject frames + sheet
        sub_arrs: List[np.ndarray] = []
        for fi in range(NUM_FRAMES):
            fp = dst_dir / f"{unity_name}_Subject_Frames" / f"{unity_name}_Subject_{fi:02d}.png"
            if not fp.exists():
                errors.append(f"{unity_name}: missing Subject frame {fp.name}")
                continue
            arr = _load_rgba(fp)
            if arr.shape != (SUB_H, SUB_W, 4):
                errors.append(f"{unity_name}: Subject f{fi:02d} shape {arr.shape} != {(SUB_H, SUB_W, 4)}")
            alphas = set(np.unique(arr[..., 3]).tolist())
            if not alphas.issubset({0, 255}):
                errors.append(f"{unity_name}: Subject f{fi:02d} has partial alpha: {alphas}")
            if 0 not in alphas or 255 not in alphas:
                errors.append(f"{unity_name}: Subject f{fi:02d} must have both opaque subject and transparent BG")
            # Margin / zero-clipping check (no opaque pixel touching outer 2px border)
            op = arr[..., 3] == 255
            ys, xs = np.where(op)
            if xs.min() < 2 or xs.max() > SUB_W - 3 or ys.min() < 2 or ys.max() > SUB_H - 3:
                errors.append(
                    f"{unity_name}: Subject f{fi:02d} clips near edge (bbox x={xs.min()}..{xs.max()}, y={ys.min()}..{ys.max()})"
                )
            cols = _unique_opaque_rgb(arr)
            if not cols.issubset(pal_set):
                errors.append(f"{unity_name}: Subject f{fi:02d} off-palette colors: {cols - pal_set}")
            combined_rgb |= cols
            sub_arrs.append(arr)

        sub_sheet_path = dst_dir / f"{unity_name}_Subject_Sheet.png"
        if not sub_sheet_path.exists():
            errors.append(f"{unity_name}: missing Subject sheet")
        else:
            sh = _load_rgba(sub_sheet_path)
            expected_sh = np.concatenate(sub_arrs, axis=1)
            if sh.shape != (SUB_H, SUB_W * NUM_FRAMES, 4) or not np.array_equal(sh, expected_sh):
                errors.append(f"{unity_name}: Subject sheet parity mismatch (shape {sh.shape})")

        # Color budget check (strictly <= 7 colors total across BG + Subject combined!)
        if len(combined_rgb) > 7:
            errors.append(f"{unity_name}: combined unique colors = {len(combined_rgb)} > 7")

        # Motion verification: every consecutive frame step (including 6 -> 0) must animate
        for label, frames in (("BG", bg_arrs), ("Subject", sub_arrs)):
            if len(frames) != NUM_FRAMES:
                continue
            deltas = []
            for fi in range(NUM_FRAMES):
                nxt = (fi + 1) % NUM_FRAMES
                changed = int(np.any(frames[fi] != frames[nxt], axis=-1).sum())
                deltas.append(changed)
                if changed == 0:
                    errors.append(f"{unity_name} {label}: static duplicate frames f{fi:02d} -> f{nxt:02d}")
            print(
                f"[VERIFY] {unity_name:14s} {label:7s}: 7 frames OK | "
                f"step pixel deltas = {deltas} | combined colors = {len(combined_rgb)}/7"
            )

    if errors:
        print("\n[FAIL] Deliverable verification found errors:")
        for e in errors:
            print("  -", e)
        return False
    print("\n[PASS] All 3 Event Banners passed 100% of pixel, palette, alpha, margin, parity & animation invariants!")
    return True


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--publish", action="store_true", help="Publish clean PNG/Aseprite files into Assets/Sprites/UI/Events/")
    parser.add_argument("--contacts", type=str, default="", help="Output dir for 7-frame visual inspection contact sheets & GIFs")
    args = parser.parse_args()
    if args.publish:
        publish_all()
    if args.contacts:
        build_inspection_contact_sheets(Path(args.contacts))
    ok = verify_all() if (args.publish or not args.contacts) else True
    sys.exit(0 if ok else 1)
