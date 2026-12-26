"""Builder for Runner_StaticIcon (32x32, 1 static frame, strictly 1 color #ffffff).

Motif: Bold Double-Chevron Downward Breach Arrow piercing cleanly through a split
cyber-maze firewall bracket frame — unmistakably communicates "infiltrate deeper
into the digital maze" at 32x32 / 40x56 beside RUNNER and <-> BEST DEPTH <->.
"""
from __future__ import annotations

import sys
from pathlib import Path

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from runner_common import (  # noqa: E402
    ICON_H,
    ICON_W,
    ROOT_DIR,
    STATIC_ICON_PALETTE,
    RunnerCanvas,
    write_runner_scene,
    write_runner_visual_plan,
)

# Hand-authored 32x32 monochrome white (#ffffff) icon grid:
# - Crisp notched outer cyber-firewall corner brackets (left & right, split top/bottom!)
# - Bold double downward infiltration chevrons plunging straight through the breach gap
# - >= 3px transparent padding on all 4 borders, bilateral symmetry, bold 3px stroke weight
_ICON_ASCII = [
    "................................",  # 00
    "................................",  # 01
    "................................",  # 02
    ".....######..........######.....",  # 03  <- split cyber-firewall top brackets
    "....########........########....",  # 04
    "...####..###...##...###..####...",  # 05  <- top entry breach node
    "...###........####........###...",  # 06
    "...###..###...####...###..###...",  # 07  <- upper breach chevron wings
    "...###..####...##...####..###...",  # 08
    "...###...####......####...###...",  # 09
    "...#####..####....####..#####...",  # 10  <- maze wall inner clamp teeth
    "...#####...####..####...#####...",  # 11
    "............########............",  # 12  <- clean horizontal maze split gap!
    ".............######.............",  # 13  <- upper chevron apex
    "..............####..............",  # 14
    "...#####..###......###..#####...",  # 15  <- lower matching breach chevron wings
    "...#####..####....####..#####...",  # 16
    "...###.....####..####.....###...",  # 17
    "...###......########......###...",  # 18
    "...###.......######.......###...",  # 19
    "...###........####........###...",  # 20  <- deep plunging chevron apex
    "...###.........##.........###...",  # 21
    "...####..................####...",  # 22
    "....####......####......####....",  # 23  <- deep breach target core pip
    ".....#####...######...#####.....",  # 24  <- lower firewall exit brackets
    "......#####...####...#####......",  # 25
    ".......####....##....####.......",  # 26
    "...............##...............",  # 27  <- final infiltration spike tip
    "................................",  # 28
    "................................",  # 29
    "................................",  # 30
    "................................",  # 31
]


def render_static_icon() -> RunnerCanvas:
    assert len(_ICON_ASCII) == ICON_H
    c = RunnerCanvas(ICON_W, ICON_H, STATIC_ICON_PALETTE)
    for y, row in enumerate(_ICON_ASCII):
        assert len(row) == ICON_W, f"Row {y} len {len(row)} != {ICON_W}"
        for x, ch in enumerate(row):
            if ch == "#":
                c.pset(x, y, 0)
    return c


def build_static_icon(root_dir: Path = ROOT_DIR) -> RunnerCanvas:
    asset_dir = root_dir / "static_icon"
    canvas = render_static_icon()
    canvas.save_pgrid(asset_dir / "frames" / "f00.pgrid")
    canvas.save_png(asset_dir / "master_f0.png", scale=1)

    write_runner_visual_plan(
        asset_dir=asset_dir,
        slug="runner_static_icon",
        width=ICON_W,
        height=ICON_H,
        palette_hex=STATIC_ICON_PALETTE,
        role="ui_static_emblem_icon",
        layer_id="static_icon",
        animated=False,
        silhouette_notes="Crisp 1-color pure white (#ffffff) 32x32 Double Downward Breach Chevron piercing a split-maze outer bracket frame.",
        motion_notes="Static 1-frame monochrome white HUD emblem matching Flame.aseprite weight.",
        surface_class="emissive",
    )
    write_runner_scene(
        asset_dir=asset_dir,
        slug="runner_static_icon",
        width=ICON_W,
        height=ICON_H,
        palette_hex=STATIC_ICON_PALETTE,
        layer_id="static_icon",
        layer_name="StaticIcon",
        semantic_role="props",
        material_id="static_icon_mat",
        num_frames=1,
    )
    return canvas


if __name__ == "__main__":
    build_static_icon()
    print("Built Runner StaticIcon 32x32 (#ffffff) successfully.")
