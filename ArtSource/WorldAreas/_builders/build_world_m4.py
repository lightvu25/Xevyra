"""Orchestrator for World Map v2 Milestone 4 (Area 4: BREACH — 5 Independent Assets) + Full 4-Card Carousel.

Usage:
  python build_world_m4.py --master-only
  python build_world_m4.py --full
"""
from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict, List, Tuple

from PIL import Image, ImageDraw

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

import build_area04_breach as br_b  # noqa: E402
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
    p = (out_dir / "composite_frames" / "000.png") if animated else (out_dir / f"{slug}.png")
    return Image.open(p).convert("RGBA")


def _load_shipped_station_bg() -> Tuple[Image.Image, Image.Image]:
    bg_dir = wc.UNITY_WORLD_DIR / "SharedStationBG"
    return (
        Image.open(bg_dir / "World_Station_BG_Far.png").convert("RGBA"),
        Image.open(bg_dir / "World_Station_BG_Mid.png").convert("RGBA"),
    )


def _load_shipped_area_f0(unity_subdir: str, prefix: str) -> Image.Image | None:
    d = wc.UNITY_WORLD_DIR / unity_subdir
    paths = [
        d / f"{prefix}_BackWall.png",
        d / f"{prefix}_FX_Back_Frames" / "00.png",
        d / f"{prefix}_Hero_Frames" / "00.png",
        d / f"{prefix}_FX_Front_Frames" / "00.png",
        d / f"{prefix}_ForeArch.png",
    ]
    if not all(p.exists() for p in paths):
        return None
    comp = Image.new("RGBA", (wc.CANVAS_W, wc.CANVAS_H), (0, 0, 0, 0))
    for p in paths:
        comp = Image.alpha_composite(comp, Image.open(p).convert("RGBA"))
    return comp


def _export_to_unity(br_dirs: Dict[str, Path], unity_root: Path = wc.UNITY_WORLD_DIR) -> List[Path]:
    dst_root = unity_root / "Area04_Breach"
    if dst_root.exists():
        shutil.rmtree(dst_root)
    dst_root.mkdir(parents=True, exist_ok=True)

    written: List[Path] = []
    for folder, slug in [("backwall", "Area04_Breach_BackWall"), ("forearch", "Area04_Breach_ForeArch")]:
        out_dir = br_dirs[folder] / "out"
        for ext in (".png", ".aseprite"):
            dst = dst_root / f"{slug}{ext}"
            shutil.copy2(out_dir / f"{slug}{ext}", dst)
            written.append(dst)

    for folder, slug in [
        ("fx_back", "Area04_Breach_FX_Back"),
        ("hero", "Area04_Breach_Hero"),
        ("fx_front", "Area04_Breach_FX_Front"),
    ]:
        out_dir = br_dirs[folder] / "out"
        frames_dir = dst_root / f"{slug}_Frames"
        frames_dir.mkdir(parents=True, exist_ok=True)
        frame_imgs: List[Image.Image] = []
        for idx in range(wc.NUM_FRAMES):
            dst_f = frames_dir / f"{idx:02d}.png"
            shutil.copy2(out_dir / "composite_frames" / f"{idx:03d}.png", dst_f)
            written.append(dst_f)
            frame_imgs.append(Image.open(dst_f).convert("RGBA"))

        wc.pack_4x2_sheet(frame_imgs).save(dst_root / f"{slug}_Sheet.png")
        written.append(dst_root / f"{slug}_Sheet.png")
        shutil.copy2(out_dir / f"{slug}.aseprite", dst_root / f"{slug}.aseprite")
        written.append(dst_root / f"{slug}.aseprite")
    return written


def render_4card_carousel_showcase(out_path: Path) -> Path:
    """Render all 4 shipped Areas side-by-side over seamlessly tiled full-bleed SharedStationBG!"""
    s_far, s_mid = _load_shipped_station_bg()
    st_bg = Image.alpha_composite(s_far, s_mid)
    cards = [
        ("AREA 1: LAB", _load_shipped_area_f0("Area01_Lab", "Area01_Lab")),
        ("AREA 2: REACTOR", _load_shipped_area_f0("Area02_Reactor", "Area02_Reactor")),
        ("AREA 3: NEXUS", _load_shipped_area_f0("Area03_Nexus", "Area03_Nexus")),
        ("AREA 4: BREACH", _load_shipped_area_f0("Area04_Breach", "Area04_Breach")),
    ]
    gap = 46  # compact visual showcase spacing showing SharedStationBG pillars between all 4 cards
    margin = 28
    strip_w = margin * 2 + wc.CANVAS_W * 4 + gap * 3
    strip_h = wc.CANVAS_H
    strip = Image.new("RGBA", (strip_w, strip_h), (*wc.MENU_BG_RGB, 255))
    for tx in range(0, strip_w, wc.CANVAS_W):
        strip.alpha_composite(st_bg, (tx, 0))
    for idx, (_lbl, cimg) in enumerate(cards):
        if cimg is not None:
            strip.alpha_composite(cimg, (margin + idx * (wc.CANVAS_W + gap), 0))

    pad = 16
    board = Image.new("RGBA", (strip_w + pad * 2, strip_h + pad * 2 + 26), (10, 13, 20, 255))
    board.paste(strip, (pad, pad + 26))
    d = ImageDraw.Draw(board)
    d.text(
        (pad, 6),
        "XEVYRA STATION WORLD MAP v2 - ALL 4 INTERIOR SECTORS (LAB | REACTOR | NEXUS | BREACH) OVER SHARED STATION BG",
        fill=(210, 224, 238, 255),
    )
    out_path.parent.mkdir(parents=True, exist_ok=True)
    board.save(out_path)
    return out_path


def _render_final_previews(br_dirs: Dict[str, Path], out_dir: Path) -> List[Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    saved: List[Path] = []

    s_far, s_mid = _load_shipped_station_bg()
    bw = Image.open(br_dirs["backwall"] / "out" / "Area04_Breach_BackWall.png").convert("RGBA")
    arch = Image.open(br_dirs["forearch"] / "out" / "Area04_Breach_ForeArch.png").convert("RGBA")

    anim_frames: Dict[str, List[Image.Image]] = {}
    for folder, slug in [
        ("fx_back", "Area04_Breach_FX_Back"),
        ("hero", "Area04_Breach_Hero"),
        ("fx_front", "Area04_Breach_FX_Front"),
    ]:
        frames = [
            Image.open(br_dirs[folder] / "out" / "composite_frames" / f"{i:03d}.png").convert("RGBA")
            for i in range(wc.NUM_FRAMES)
        ]
        anim_frames[folder] = frames
        cb = wc._checkerboard((wc.CANVAS_W, wc.CANVAS_H), cell=8)
        p_sheet = out_dir / f"contact_{folder}_all8.png"
        wc.pack_4x2_sheet([Image.alpha_composite(cb, fr) for fr in frames]).save(p_sheet)
        saved.append(p_sheet)

        bg_dark = Image.new("RGBA", (wc.CANVAS_W, wc.CANVAS_H), (*wc.MENU_BG_RGB, 255))
        gif_frames = [Image.alpha_composite(bg_dark, fr).convert("P", palette=Image.Palette.ADAPTIVE) for fr in frames]
        p_gif = out_dir / f"{slug.lower()}_270x480.gif"
        gif_frames[0].save(p_gif, save_all=True, append_images=gif_frames[1:], duration=wc.FRAME_DURATION_MS, loop=0)
        saved.append(p_gif)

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
            area_label="Breach", locked_sublabel="Clear Sector 3",
        ).resize((540, 960), Image.Resampling.NEAREST)
        comp_parity.append(par)

    p_comp_sheet = out_dir / "contact_composite_all8.png"
    wc.pack_4x2_sheet(comp_native).save(p_comp_sheet)
    saved.append(p_comp_sheet)

    p_comp_gif = out_dir / "world_m4_breach_composite_540x960.gif"
    gif_par = [fr.convert("P", palette=Image.Palette.ADAPTIVE) for fr in comp_parity]
    gif_par[0].save(p_comp_gif, save_all=True, append_images=gif_par[1:], duration=wc.FRAME_DURATION_MS, loop=0)
    saved.append(p_comp_gif)

    # Full 4-Card Carousel Showcase!
    saved.append(render_4card_carousel_showcase(out_dir / "world_all4_areas_carousel.png"))
    return saved


def run_pipeline(master_only: bool) -> None:
    print(f"=== World Map v2 Milestone 4: Area 4 BREACH ({'MASTER FRAME 0 ONLY' if master_only else 'FULL 8-FRAME PRODUCTION'}) ===")
    br_dirs = br_b.build_area04_breach_assets(master_only=master_only)

    manifest: List[Tuple[str, Path, str, bool]] = [
        ("backwall", br_dirs["backwall"], "Area04_Breach_BackWall", False),
        ("fx_back", br_dirs["fx_back"], "Area04_Breach_FX_Back", not master_only),
        ("hero", br_dirs["hero"], "Area04_Breach_Hero", not master_only),
        ("fx_front", br_dirs["fx_front"], "Area04_Breach_FX_Front", not master_only),
        ("forearch", br_dirs["forearch"], "Area04_Breach_ForeArch", False),
    ]

    f0_layers: Dict[str, Image.Image] = {}
    for key, asset_dir, slug, is_anim in manifest:
        out_dir = _pixelsmith_validate_and_build(asset_dir, slug, animated=is_anim, do_package=not master_only)
        f0_layers[key] = _load_built_f0(out_dir, slug, animated=is_anim)

    s_far, s_mid = _load_shipped_station_bg()
    nexus_neighbor = _load_shipped_area_f0("Area03_Nexus", "Area03_Nexus")
    board_paths = wc.render_area_master_boards(
        area_slug="breach",
        area_label="Breach",
        locked_sublabel="Clear Sector 3",
        station_far=s_far,
        station_mid=s_mid,
        layers=f0_layers,
        out_dir=wc.ROOT_DIR / "m4_master_previews",
        carousel_neighbor=nexus_neighbor,
        neighbor_label="Area 3: NEXUS",
    )
    print("Master review boards:")
    for k, p in board_paths.items():
        print(f"  {k}: {p}")

    if not master_only:
        written = _export_to_unity(br_dirs)
        print(f"Published {len(written)} clean Unity deliverable files into {wc.UNITY_WORLD_DIR / 'Area04_Breach'}")
        previews = _render_final_previews(br_dirs, wc.ROOT_DIR / "m4_final_previews")
        print(f"Rendered {len(previews)} Stage-2 verification previews into {wc.ROOT_DIR / 'm4_final_previews'}")


def main() -> None:
    ap = argparse.ArgumentParser()
    mode = ap.add_mutually_exclusive_group(required=True)
    mode.add_argument("--master-only", action="store_true")
    mode.add_argument("--full", action="store_true")
    args = ap.parse_args()
    run_pipeline(master_only=args.master_only)


if __name__ == "__main__":
    main()
