"""Orchestrator for Puzzle 2D Runner Mode multi-layer pixel-art suite.

Usage:
  python ArtSource/RunnerUI/_builders/build_all_runner.py --master-only
      Builds Master Frame 0 for all 8 assets + renders visual review boards for Checkpoint 1.

  python ArtSource/RunnerUI/_builders/build_all_runner.py --all
      Builds full 8-frame animations, runs Pixelsmith CLI QA/package verification,
      packs Android-safe 4x2 sheets (<= 2048px), renders composite preview GIFs/sheets,
      publishes clean Art Assets to Assets/Sprites/UI/Runner/, and runs verify_runner_deliverables.py.
"""
from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict, List

from PIL import Image, ImageDraw

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from build_runner_bg import build_bg_layers  # noqa: E402
from build_runner_centerpiece import build_centerpiece  # noqa: E402
from build_runner_icon import build_static_icon  # noqa: E402
from build_runner_rays import build_ray_layers  # noqa: E402
from runner_common import (  # noqa: E402
    FRAME_DURATION_MS,
    MENU_BG_RGB,
    NUM_FRAMES,
    ROOT_DIR,
    UNITY_RUNNER_DIR,
    pack_4x2_sheet,
    render_master_review_boards,
    render_parity_composite,
)


def _run_cmd(cmd: List[str]) -> None:
    print(">>", " ".join(cmd))
    res = subprocess.run(cmd, check=False)
    if res.returncode != 0:
        raise RuntimeError(f"Command failed (exit {res.returncode}): {' '.join(cmd)}")


def _run_pixelsmith_pipeline(folder: str, animated: bool) -> Path:
    asset_dir = ROOT_DIR / folder
    out_dir = asset_dir / "out"
    if out_dir.exists():
        shutil.rmtree(out_dir)

    _run_cmd(["pixelsmith", "plan", "check", str(asset_dir / "visual_plan.json"), "--strict"])

    build_cmd = ["pixelsmith", "scene", "build", str(asset_dir / "scene.json"), "--out", str(out_dir), "--qa"]
    if animated:
        build_cmd += ["--sheet", "--apng"]
    _run_cmd(build_cmd)

    _run_cmd(["pixelsmith", "package", "verify", str(out_dir)])
    if animated:
        _run_cmd(["pixelsmith", "scene", "review-pack", str(asset_dir / "scene.json"), "--out", str(asset_dir / "review_pack")])
    return out_dir


def _save_gif(frames: List[Image.Image], path: Path, duration_ms: int = FRAME_DURATION_MS) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    pal_frames = [f.convert("RGB").quantize(colors=64, dither=Image.Dither.NONE) for f in frames]
    pal_frames[0].save(
        path,
        save_all=True,
        append_images=pal_frames[1:],
        duration=duration_ms,
        loop=0,
        optimize=False,
    )


def _render_8frame_contact_sheet(frames: List[Image.Image], path: Path, title: str, bg_fill: tuple = (*MENU_BG_RGB, 255)) -> None:
    w, h = frames[0].size
    pad = 8
    header = 24
    sheet = Image.new("RGBA", (w * 4 + pad * 5, h * 2 + pad * 3 + header), (10, 13, 20, 255))
    d = ImageDraw.Draw(sheet)
    d.text((pad, 6), title, fill=(215, 228, 240, 255))
    for idx, f in enumerate(frames):
        col, row = idx % 4, idx // 4
        px = pad + col * (w + pad)
        py = header + pad + row * (h + pad)
        cell = Image.alpha_composite(Image.new("RGBA", (w, h), bg_fill), f.convert("RGBA"))
        sheet.paste(cell, (px, py))
        d.text((px + 4, py + 4), f"F{idx}", fill=(255, 255, 255, 220))
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path)


def run_master_only() -> Dict[str, Path]:
    bg = build_bg_layers(ROOT_DIR)
    rays = build_ray_layers(ROOT_DIR, master_only=True)
    cp = build_centerpiece(ROOT_DIR, master_only=True)
    icon = build_static_icon(ROOT_DIR)

    layers_img: Dict[str, Image.Image] = {
        "bg_far": bg["bg_far"].to_grid().to_image(),
        "bg_mid": bg["bg_mid"].to_grid().to_image(),
        "bg_fore": bg["bg_fore"].to_grid().to_image(),
        "rays_back": rays["rays_back"][0].to_grid().to_image(),
        "rays_mid": rays["rays_mid"][0].to_grid().to_image(),
        "rays_front": rays["rays_front"][0].to_grid().to_image(),
        "centerpiece": cp[0].to_grid().to_image(),
        "static_icon": icon.to_grid().to_image(),
    }
    review_dir = ROOT_DIR / "master_previews"
    boards = render_master_review_boards(layers_img, review_dir)
    print("Master Frame 0 review boards written:")
    for k, p in boards.items():
        print(f"  {k}: {p}")
    return boards


def run_full_production() -> None:
    print("=== Step 1: Generating all 8 Runner assets (full frames) ===")
    bg = build_bg_layers(ROOT_DIR)
    rays = build_ray_layers(ROOT_DIR, master_only=False)
    cp = build_centerpiece(ROOT_DIR, master_only=False)
    icon = build_static_icon(ROOT_DIR)

    print("=== Step 2: Running Pixelsmith CLI strict plan check, build, QA & package verify ===")
    asset_meta = [
        ("bg_far", False),
        ("bg_mid", False),
        ("bg_fore", False),
        ("rays_back", True),
        ("rays_mid", True),
        ("rays_front", True),
        ("centerpiece", True),
        ("static_icon", False),
    ]
    out_dirs: Dict[str, Path] = {}
    for folder, animated in asset_meta:
        out_dirs[folder] = _run_pixelsmith_pipeline(folder, animated)

    print("=== Step 3: Publishing clean Unity Art Assets into Assets/Sprites/UI/Runner/ ===")
    if UNITY_RUNNER_DIR.exists():
        # Preserve any existing Unity .meta files? Clean only art asset folders cleanly while leaving unknown files untouched
        for sub in ("Background", "Rays", "Centerpiece", "Icon"):
            sub_dir = UNITY_RUNNER_DIR / sub
            if sub_dir.exists():
                for item in sub_dir.rglob("*"):
                    if item.is_file() and item.suffix.lower() != ".meta":
                        item.unlink()

    # 3a. Static Backgrounds
    bg_pub = UNITY_RUNNER_DIR / "Background"
    bg_pub.mkdir(parents=True, exist_ok=True)
    for folder, unity_name in [("bg_far", "Runner_BG_Far"), ("bg_mid", "Runner_BG_Mid"), ("bg_fore", "Runner_BG_Fore")]:
        src_out = out_dirs[folder]
        shutil.copy2(src_out / f"runner_{folder}.png", bg_pub / f"{unity_name}.png")
        shutil.copy2(src_out / f"runner_{folder}.aseprite", bg_pub / f"{unity_name}.aseprite")

    # 3b. Animated Energy Rays (4x2 sheets <= 2048px + individual 00..07 PNGs + .aseprite)
    rays_pub = UNITY_RUNNER_DIR / "Rays"
    rays_pub.mkdir(parents=True, exist_ok=True)
    ray_frame_imgs: Dict[str, List[Image.Image]] = {}
    for folder, unity_name in [
        ("rays_back", "Runner_Rays_Back"),
        ("rays_mid", "Runner_Rays_Mid"),
        ("rays_front", "Runner_Rays_Front"),
    ]:
        src_out = out_dirs[folder]
        frames_dir = rays_pub / f"{unity_name}_Frames"
        frames_dir.mkdir(parents=True, exist_ok=True)
        imgs: List[Image.Image] = []
        for fi in range(NUM_FRAMES):
            src_png = src_out / "composite_frames" / f"{fi:03d}.png"
            dst_png = frames_dir / f"{unity_name}_{fi:02d}.png"
            shutil.copy2(src_png, dst_png)
            imgs.append(Image.open(dst_png).convert("RGBA"))
        sheet = pack_4x2_sheet(imgs)
        sheet.save(rays_pub / f"{unity_name}_Sheet.png")
        shutil.copy2(src_out / f"runner_{folder}.aseprite", rays_pub / f"{unity_name}.aseprite")
        ray_frame_imgs[folder] = imgs

    # 3c. Hero Centerpiece 320x320 (4x2 sheet 1280x640 + 00..07 PNGs + .aseprite)
    cp_pub = UNITY_RUNNER_DIR / "Centerpiece"
    cp_pub.mkdir(parents=True, exist_ok=True)
    cp_frames_dir = cp_pub / "Runner_Centerpiece_Frames"
    cp_frames_dir.mkdir(parents=True, exist_ok=True)
    cp_out = out_dirs["centerpiece"]
    cp_imgs: List[Image.Image] = []
    for fi in range(NUM_FRAMES):
        src_png = cp_out / "composite_frames" / f"{fi:03d}.png"
        dst_png = cp_frames_dir / f"Runner_Centerpiece_{fi:02d}.png"
        shutil.copy2(src_png, dst_png)
        cp_imgs.append(Image.open(dst_png).convert("RGBA"))
    pack_4x2_sheet(cp_imgs).save(cp_pub / "Runner_Centerpiece_Sheet.png")
    shutil.copy2(cp_out / "runner_centerpiece.aseprite", cp_pub / "Runner_Centerpiece.aseprite")

    # 3d. Static Monochrome White Icon 32x32
    ic_pub = UNITY_RUNNER_DIR / "Icon"
    ic_pub.mkdir(parents=True, exist_ok=True)
    ic_out = out_dirs["static_icon"]
    shutil.copy2(ic_out / "runner_static_icon.png", ic_pub / "Runner_StaticIcon.png")
    shutil.copy2(ic_out / "runner_static_icon.aseprite", ic_pub / "Runner_StaticIcon.aseprite")

    print("=== Step 4: Rendering final composite GIFs & all-8-frame visual inspection contact sheets ===")
    comp_dir = ROOT_DIR / "composite_out"
    comp_dir.mkdir(parents=True, exist_ok=True)

    bg_far_i = Image.open(bg_pub / "Runner_BG_Far.png").convert("RGBA")
    bg_mid_i = Image.open(bg_pub / "Runner_BG_Mid.png").convert("RGBA")
    bg_fore_i = Image.open(bg_pub / "Runner_BG_Fore.png").convert("RGBA")

    comp_frames_half: List[Image.Image] = []
    comp_frames_hud: List[Image.Image] = []
    for fi in range(NUM_FRAMES):
        comp_frames_half.append(
            render_parity_composite(
                bg_far_i,
                bg_mid_i,
                bg_fore_i,
                ray_frame_imgs["rays_back"][fi],
                ray_frame_imgs["rays_mid"][fi],
                ray_frame_imgs["rays_front"][fi],
                cp_imgs[fi],
                half_res=True,
                show_hud_guides=False,
            )
        )
        comp_frames_hud.append(
            render_parity_composite(
                bg_far_i,
                bg_mid_i,
                bg_fore_i,
                ray_frame_imgs["rays_back"][fi],
                ray_frame_imgs["rays_mid"][fi],
                ray_frame_imgs["rays_front"][fi],
                cp_imgs[fi],
                half_res=True,
                show_hud_guides=True,
            )
        )

    _save_gif(comp_frames_half, comp_dir / "runner_composite_540x960.gif")
    _save_gif(comp_frames_hud, comp_dir / "runner_composite_hud_540x960.gif")
    cp_on_bg = [Image.alpha_composite(Image.new("RGBA", cp_imgs[0].size, (*MENU_BG_RGB, 255)), f) for f in cp_imgs]
    _save_gif(cp_on_bg, comp_dir / "runner_centerpiece_320x320.gif")
    for key in ("rays_back", "rays_mid", "rays_front"):
        r_on_bg = [Image.alpha_composite(Image.new("RGBA", ray_frame_imgs[key][0].size, (*MENU_BG_RGB, 255)), f) for f in ray_frame_imgs[key]]
        _save_gif(r_on_bg, comp_dir / f"runner_{key}_270x480.gif")
        _render_8frame_contact_sheet(ray_frame_imgs[key], comp_dir / f"contact_{key}_all8.png", f"ALL 8 FRAMES: {key.upper()} (270x480 over #171d2b)")

    _render_8frame_contact_sheet(cp_imgs, comp_dir / "contact_centerpiece_all8.png", "ALL 8 FRAMES: RUNNER CENTERPIECE (320x320 over #171d2b)")
    # Downscale composite frames slightly for compact 4x2 overview sheet (270x480 each)
    comp_thumbs = [f.resize((270, 480), Image.Resampling.NEAREST) for f in comp_frames_half]
    _render_8frame_contact_sheet(comp_thumbs, comp_dir / "contact_composite_all8.png", "ALL 8 FRAMES: FULL PARITY COMPOSITE STACK")

    print("=== Step 5: Running strict automated verifier ===")
    verifier = BUILDERS_DIR / "verify_runner_deliverables.py"
    if verifier.exists():
        _run_cmd([sys.executable, str(verifier)])
    else:
        print("NOTE: verify_runner_deliverables.py not yet present.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--master-only", action="store_true")
    group.add_argument("--all", action="store_true")
    args = parser.parse_args()
    if args.master_only:
        run_master_only()
    else:
        run_full_production()
