"""Orchestrator for World Map v2 Milestone 1 (Shared Station BG + Area 1 LAB — 7 Independent Assets).

Usage:
  python build_world_m1.py --master-only   # Checkpoint 1: Frame 0 + strict Pixelsmith QA + 4 review boards
  python build_world_m1.py --full          # Stage 2: All 8 frames + QA + package verify + Unity handoff (38 files)
"""
from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict, List, Tuple

from PIL import Image

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

import build_area01_lab as lab_b  # noqa: E402
import build_shared_station_bg as bg_b  # noqa: E402
import world_common as wc  # noqa: E402


def _run(cmd: List[str], label: str) -> str:
    proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
    out = (proc.stdout or "") + (proc.stderr or "")
    if proc.returncode != 0:
        raise RuntimeError(f"[{label}] FAILED (exit {proc.returncode}):\n{out}")
    return out


def _pixelsmith_validate_and_build(asset_dir: Path, slug: str, animated: bool, do_package: bool) -> Path:
    out_dir = asset_dir / "out"
    if out_dir.exists():
        shutil.rmtree(out_dir)

    vp_path = str(asset_dir / "visual_plan.json")
    _run(["pixelsmith", "plan", "check", vp_path, "--strict"], f"plan:{slug}")

    build_cmd = [
        "pixelsmith",
        "scene",
        "build",
        str(asset_dir / "scene.json"),
        "-o",
        str(out_dir),
        "--visual-plan",
        vp_path,
        "--qa",
    ]
    if animated:
        build_cmd.extend(["--sheet", "--apng"])
    qa_out = _run(build_cmd, f"build:{slug}")
    print(qa_out.strip())
    if "T1=PASS(0)" not in qa_out or "T2=PASS(0)" not in qa_out:
        raise RuntimeError(f"[{slug}] QA did not pass T1=0 T2=0:\n{qa_out}")

    if do_package:
        pkg_out = _run(["pixelsmith", "package", "verify", str(out_dir)], f"pkg:{slug}")
        print(pkg_out.strip())
        _run(
            [
                "pixelsmith",
                "scene",
                "review-pack",
                str(asset_dir / "scene.json"),
                "-o",
                str(asset_dir / "review_pack"),
                "--visual-plan",
                vp_path,
            ],
            f"rpack:{slug}",
        )

    return out_dir


def _load_built_f0(out_dir: Path, slug: str, animated: bool) -> Image.Image:
    if animated:
        p = out_dir / "composite_frames" / "000.png"
    else:
        p = out_dir / f"{slug}.png"
    return Image.open(p).convert("RGBA")


def _export_to_unity(
    bg_dirs: Dict[str, Path],
    lab_dirs: Dict[str, Path],
    unity_root: Path = wc.UNITY_WORLD_DIR,
) -> List[Path]:
    """Publish strictly clean PNG + .aseprite deliverables (38 files total) into Assets/Sprites/UI/World/."""
    bg_dst = unity_root / "SharedStationBG"
    lab_dst = unity_root / "Area01_Lab"
    for d in (bg_dst, lab_dst):
        if d.exists():
            shutil.rmtree(d)
        d.mkdir(parents=True, exist_ok=True)

    written: List[Path] = []

    # 1. Static Shared Station BG (2 PNG + 2 .aseprite = 4 files)
    for folder, slug in [("station_bg_far", "World_Station_BG_Far"), ("station_bg_mid", "World_Station_BG_Mid")]:
        out_dir = bg_dirs[folder] / "out"
        for ext in (".png", ".aseprite"):
            src = out_dir / f"{slug}{ext}"
            dst = bg_dst / f"{slug}{ext}"
            shutil.copy2(src, dst)
            written.append(dst)

    # 2. Static Area01_Lab layers (2 PNG + 2 .aseprite = 4 files)
    for folder, slug in [("backwall", "Area01_Lab_BackWall"), ("forearch", "Area01_Lab_ForeArch")]:
        out_dir = lab_dirs[folder] / "out"
        for ext in (".png", ".aseprite"):
            src = out_dir / f"{slug}{ext}"
            dst = lab_dst / f"{slug}{ext}"
            shutil.copy2(src, dst)
            written.append(dst)

    # 3. Animated 8-frame Area01_Lab layers (3 * (1 sheet + 1 aseprite + 8 frames) = 30 files)
    for folder, slug in [
        ("fx_back", "Area01_Lab_FX_Back"),
        ("hero", "Area01_Lab_Hero"),
        ("fx_front", "Area01_Lab_FX_Front"),
    ]:
        out_dir = lab_dirs[folder] / "out"
        frames_dir = lab_dst / f"{slug}_Frames"
        frames_dir.mkdir(parents=True, exist_ok=True)
        frame_imgs: List[Image.Image] = []
        for idx in range(wc.NUM_FRAMES):
            src_f = out_dir / "composite_frames" / f"{idx:03d}.png"
            dst_f = frames_dir / f"{idx:02d}.png"
            shutil.copy2(src_f, dst_f)
            written.append(dst_f)
            frame_imgs.append(Image.open(dst_f).convert("RGBA"))

        # Android-safe 4x2 sprite sheet (1080x960 <= 2048px)
        sheet = wc.pack_4x2_sheet(frame_imgs)
        dst_sheet = lab_dst / f"{slug}_Sheet.png"
        sheet.save(dst_sheet)
        written.append(dst_sheet)

        dst_ase = lab_dst / f"{slug}.aseprite"
        shutil.copy2(out_dir / f"{slug}.aseprite", dst_ase)
        written.append(dst_ase)

    return written


def _render_final_previews(bg_dirs: Dict[str, Path], lab_dirs: Dict[str, Path], out_dir: Path) -> List[Path]:
    """Render all-8-frame contact sheets & looping GIF previews outside Assets/ for Stage 2 inspection."""
    out_dir.mkdir(parents=True, exist_ok=True)
    saved: List[Path] = []

    s_far = Image.open(bg_dirs["station_bg_far"] / "out" / "World_Station_BG_Far.png").convert("RGBA")
    s_mid = Image.open(bg_dirs["station_bg_mid"] / "out" / "World_Station_BG_Mid.png").convert("RGBA")
    bw = Image.open(lab_dirs["backwall"] / "out" / "Area01_Lab_BackWall.png").convert("RGBA")
    arch = Image.open(lab_dirs["forearch"] / "out" / "Area01_Lab_ForeArch.png").convert("RGBA")

    anim_frames: Dict[str, List[Image.Image]] = {}
    for folder, slug in [("fx_back", "Area01_Lab_FX_Back"), ("hero", "Area01_Lab_Hero"), ("fx_front", "Area01_Lab_FX_Front")]:
        frames = [
            Image.open(lab_dirs[folder] / "out" / "composite_frames" / f"{i:03d}.png").convert("RGBA")
            for i in range(wc.NUM_FRAMES)
        ]
        anim_frames[folder] = frames
        # 4x2 contact sheet over checkerboard for direct 8-frame inspection
        cb = wc._checkerboard((wc.CANVAS_W, wc.CANVAS_H), cell=8)
        sheet = wc.pack_4x2_sheet([Image.alpha_composite(cb, fr) for fr in frames])
        p_sheet = out_dir / f"contact_{folder}_all8.png"
        sheet.save(p_sheet)
        saved.append(p_sheet)

        # Looping GIF preview of individual layer over dark backdrop
        bg_dark = Image.new("RGBA", (wc.CANVAS_W, wc.CANVAS_H), (*wc.MENU_BG_RGB, 255))
        gif_frames = [Image.alpha_composite(bg_dark, fr).convert("P", palette=Image.Palette.ADAPTIVE) for fr in frames]
        p_gif = out_dir / f"{slug.lower()}_270x480.gif"
        gif_frames[0].save(p_gif, save_all=True, append_images=gif_frames[1:], duration=wc.FRAME_DURATION_MS, loop=0)
        saved.append(p_gif)

    # Full 7-layer composite all 8 frames (4x2 contact sheet + 540x960 looping parity GIF)
    comp_native: List[Image.Image] = []
    comp_parity: List[Image.Image] = []
    for i in range(wc.NUM_FRAMES):
        st = Image.alpha_composite(s_far, s_mid)
        for lyr in (bw, anim_frames["fx_back"][i], anim_frames["hero"][i], anim_frames["fx_front"][i], arch):
            st = Image.alpha_composite(st, lyr)
        comp_native.append(st)

        par = wc.render_world_parity_composite(
            s_far, s_mid, bw, anim_frames["fx_back"][i], anim_frames["hero"][i], anim_frames["fx_front"][i], arch,
            show_hud_guides=False, show_locked_preview=False, area_scale=3.0,
        ).resize((540, 960), Image.Resampling.NEAREST)
        comp_parity.append(par)

    p_comp_sheet = out_dir / "contact_composite_all8.png"
    wc.pack_4x2_sheet(comp_native).save(p_comp_sheet)
    saved.append(p_comp_sheet)

    p_comp_gif = out_dir / "world_m1_composite_540x960.gif"
    gif_par = [fr.convert("P", palette=Image.Palette.ADAPTIVE) for fr in comp_parity]
    gif_par[0].save(p_comp_gif, save_all=True, append_images=gif_par[1:], duration=wc.FRAME_DURATION_MS, loop=0)
    saved.append(p_comp_gif)

    return saved


def run_pipeline(master_only: bool) -> None:
    print(f"=== World Map v2 Milestone 1 Build ({'MASTER FRAME 0 ONLY' if master_only else 'FULL 8-FRAME PRODUCTION'}) ===")
    bg_dirs = bg_b.build_shared_station_bg_assets()
    lab_dirs = lab_b.build_area01_lab_assets(master_only=master_only)

    manifest: List[Tuple[str, Path, str, bool]] = [
        ("station_bg_far", bg_dirs["station_bg_far"], "World_Station_BG_Far", False),
        ("station_bg_mid", bg_dirs["station_bg_mid"], "World_Station_BG_Mid", False),
        ("lab_backwall", lab_dirs["backwall"], "Area01_Lab_BackWall", False),
        ("lab_fx_back", lab_dirs["fx_back"], "Area01_Lab_FX_Back", not master_only),
        ("lab_hero", lab_dirs["hero"], "Area01_Lab_Hero", not master_only),
        ("lab_fx_front", lab_dirs["fx_front"], "Area01_Lab_FX_Front", not master_only),
        ("lab_forearch", lab_dirs["forearch"], "Area01_Lab_ForeArch", False),
    ]

    f0_layers: Dict[str, Image.Image] = {}
    for key, asset_dir, slug, is_anim in manifest:
        out_dir = _pixelsmith_validate_and_build(asset_dir, slug, animated=is_anim, do_package=not master_only)
        f0_layers[key] = _load_built_f0(out_dir, slug, animated=is_anim)

    board_paths = wc.render_m1_master_boards(f0_layers, wc.ROOT_DIR / "master_previews")
    print("Master review boards:")
    for k, p in board_paths.items():
        print(f"  {k}: {p}")

    if not master_only:
        written = _export_to_unity(bg_dirs, lab_dirs)
        print(f"Published {len(written)} clean Unity deliverable files into {wc.UNITY_WORLD_DIR}")
        previews = _render_final_previews(bg_dirs, lab_dirs, wc.ROOT_DIR / "final_previews")
        print(f"Rendered {len(previews)} Stage-2 verification previews into {wc.ROOT_DIR / 'final_previews'}")


def main() -> None:
    ap = argparse.ArgumentParser()
    mode = ap.add_mutually_exclusive_group(required=True)
    mode.add_argument("--master-only", action="store_true")
    mode.add_argument("--full", action="store_true")
    args = ap.parse_args()
    run_pipeline(master_only=args.master_only)


if __name__ == "__main__":
    main()
