"""Pixelsmith builder for Event Banner 3: SECTOR STAR HUNT (Lineless Edition).

Palette (7 colors, locked indexed):
  0 #08131d  Deep Space Void / Fracture Cracks
  1 #132a3a  Deep Cosmic Slate
  2 #24485c  Mid Sector Hull Teal
  3 #467b8f  Soft Astral Mist-Cyan
  4 #b86416  Rich Solar Amber-Bronze (Subject shadow facets)
  5 #f7cb2d  Radiant Star Gold (Subject primary star crystal)
  6 #fffce0  Starlight Cream-White (Subject core glint & highlights)
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from common import (  # noqa: E402
    BG_H,
    BG_W,
    NUM_FRAMES,
    ROOT_DIR,
    SUB_H,
    SUB_W,
    PixelCanvas,
    render_master_review_board,
    write_banner_scenes,
    write_brief,
    write_visual_plan,
)

SLUG = "sector_star_hunt"
PALETTE = [
    "#08131d",  # 0 space void / crack fissures
    "#132a3a",  # 1 cosmic slate
    "#24485c",  # 2 sector hull teal
    "#467b8f",  # 3 astral mist-cyan
    "#b86416",  # 4 solar amber-bronze
    "#f7cb2d",  # 5 radiant star gold
    "#fffce0",  # 6 starlight cream-white
]


def _draw_cracked_slab(
    c: PixelCanvas,
    x: int,
    y: int,
    w: int,
    h: int,
    chamfer: int = 3,
    corners: tuple[bool, bool, bool, bool] = (True, True, True, True),
    crack_variant: int = 0,
    warm_side: str = "none",
) -> None:
    """Draw a lineless chunky sci-fi Cracked Bulkhead slab with volumetric top-left shading."""
    c.fill_chamfer_rect(x, y, w, h, chamfer, 2, corners=corners)
    c.fill_chamfer_rect(x + 2, y + 3, max(1, w - 2), max(1, h - 3), max(1, chamfer - 1), 1, corners=corners)
    if w > 6 and h > 6:
        c.fill_chamfer_rect(x + 1, y + 1, w - 3, h - 3, max(1, chamfer - 1), 2, corners=corners)
    tl_cut = chamfer if corners[0] else 0
    tr_cut = chamfer if corners[1] else 0
    bl_cut = chamfer if corners[3] else 0
    c.hline(x + tl_cut, x + w - tr_cut - 1, y, 3)
    c.vline(x, y + tl_cut, y + h - bl_cut - 1, 3)

    if warm_side == "right":
        c.vline(x + w - 1, y + max(1, tr_cut), y + h - 2, 4)
        c.vline(x + w - 2, y + max(2, tr_cut + 1), y + h - 3, 5)
    elif warm_side == "left":
        c.vline(x, y + max(1, tl_cut), y + h - 2, 5)
        c.vline(x + 1, y + max(2, tl_cut + 1), y + h - 3, 4)

    # Distinct internal jagged fracture cracks (recessed fissures, not outer outline)
    if w >= 8 and h >= 7:
        mx = x + w // 2
        my = y + h // 2
        if crack_variant == 0:
            c.line(x + 2, y + 2, mx - 1, my, 0)
            c.line(mx - 1, my, x + w - 3, my + 2, 0)
            c.line(mx - 1, my, mx - 3, y + h - 2, 0)
            c.hline(mx - 2, mx, my - 1, 3)
        elif crack_variant == 1:
            c.line(x + w - 3, y + 2, mx + 1, my - 1, 0)
            c.line(mx + 1, my - 1, x + 2, my + 2, 0)
            c.line(mx + 1, my - 1, mx + 3, y + h - 2, 0)
            c.hline(mx, mx + 2, my - 2, 3)
        else:
            c.line(x + 2, my - 1, mx, my + 1, 0)
            c.line(mx, my + 1, x + w - 2, my - 2, 0)
            c.line(mx, my + 1, mx, y + h - 2, 0)
            c.hline(mx - 1, mx + 1, my, 3)


def _draw_nebula_clouds(c: PixelCanvas) -> None:
    """Organic 16-bit layered horizontal cosmic nebula ribbons (calm dark center)."""
    left_puffs_1 = [
        (16, 18, 28, 12), (44, 14, 24, 9), (26, 30, 32, 11),
        (18, 72, 34, 14), (48, 86, 28, 10), (14, 92, 30, 10),
    ]
    left_puffs_2 = [
        (12, 16, 16, 6), (36, 13, 12, 4), (16, 76, 18, 7), (40, 88, 14, 5),
    ]
    right_puffs_1 = [
        (158, 14, 34, 13), (132, 12, 24, 9), (154, 32, 30, 12),
        (160, 76, 32, 14), (134, 86, 26, 10), (166, 92, 24, 9),
    ]
    right_puffs_2 = [
        (164, 15, 18, 6), (142, 13, 12, 4), (164, 79, 17, 7), (142, 87, 13, 4),
    ]
    for cx, cy, rx, ry in left_puffs_1 + right_puffs_1:
        c.fill_ellipse(cx, cy, rx, ry, 1)
    for cx, cy, rx, ry in left_puffs_2 + right_puffs_2:
        c.fill_ellipse(cx, cy, rx, ry, 2)


def render_bg(frame_idx: int) -> PixelCanvas:
    """Render 180x100 full-rectangle opaque lineless background: Deep Space Campaign Sector."""
    c = PixelCanvas(BG_W, BG_H, PALETTE, fill=0)

    # --- 1. Organic Layered Cosmic Nebula Banks ---
    _draw_nebula_clouds(c)

    # --- 2. Framing Lineless Cracked Bulkhead Station Slabs (Left & Right Edges) ---
    c.fill_rect(6, 32, 6, 18, 1)
    c.vline(6, 32, 49, 2)
    _draw_cracked_slab(c, -4, 48, 30, 36, chamfer=4, corners=(False, True, True, False), crack_variant=0)
    _draw_cracked_slab(c, -4, 10, 22, 24, chamfer=3, corners=(False, True, True, False), crack_variant=1)
    c.fill_rect(4, 60, 8, 3, 1)
    c.fill_rect(5, 61, 6, 1, 3 if frame_idx in (0, 1, 2) else 2)

    c.fill_rect(167, 46, 6, 12, 1)
    c.vline(167, 46, 57, 2)
    _draw_cracked_slab(c, 152, 14, 32, 34, chamfer=4, corners=(True, False, False, True), crack_variant=1)
    _draw_cracked_slab(c, 158, 56, 26, 34, chamfer=4, corners=(True, False, False, True), crack_variant=2)
    c.fill_rect(162, 26, 8, 3, 1)
    c.fill_rect(163, 27, 6, 1, 3 if frame_idx in (3, 4, 5) else 2)

    # --- 3. Micro-Animation #2: Floating Detached Cracked-Block Debris (NO outer ink halo!) ---
    debris_specs = [
        (28, 25, 11, 9, (True, True, False, True), 2, 0),
        (29, 77, 13, 9, (True, False, True, True), 1, 2),
        (138, 37, 11, 10, (True, True, True, False), 0, 4),
        (140, 77, 10, 8, (False, True, True, True), 2, 5),
    ]
    bob_table = [0, -1, -1, 0, 1, 1, 0]
    for dx, dy, dw, dh, corners, variant, ph in debris_specs:
        off_y = bob_table[(frame_idx + ph) % NUM_FRAMES]
        _draw_cracked_slab(c, dx, dy + off_y, dw, dh, chamfer=2, corners=corners, crack_variant=variant)

    # --- 4. Micro-Animation #1: Multi-Phase Twinkling Starfield ---
    stars = [
        (15, 5, 0, False), (42, 11, 2, True), (58, 8, 5, False), (74, 15, 1, False),
        (108, 10, 4, False), (126, 15, 6, True), (144, 7, 3, False), (48, 38, 1, False),
        (132, 24, 5, False), (46, 65, 3, False), (132, 62, 0, False), (44, 92, 4, True),
        (66, 90, 2, False), (114, 88, 6, False), (134, 92, 1, True), (16, 91, 5, False),
    ]
    for sx, sy, ph, bright_cap in stars:
        st = (frame_idx + ph) % NUM_FRAMES
        if st == 0 and bright_cap:
            c.draw_star_glint(sx, sy, 2, 6, 3)
        elif st in (0, 1):
            c.draw_star_glint(sx, sy, 1, 3, 2)
        elif st in (2, 6):
            c.fill_rect(sx, sy, 2, 1, 3)
        elif st in (3, 5):
            c.pset(sx, sy, 2)
        else:
            c.pset(sx, sy, 1)

    # --- 5. Micro-Animation #3: Slow Cosmic Dust Motes ---
    dust = [
        (44, 50, 0),
        (56, 82, 2),
        (124, 34, 4),
        (134, 68, 1),
        (76, 7, 3),
        (104, 92, 5),
    ]
    for ux, uy, ph in dust:
        step = (frame_idx + ph) % NUM_FRAMES
        mx = ux + (step - 3) * 2
        my = uy - (step - 3)
        if 4 <= mx <= BG_W - 5 and 4 <= my <= BG_H - 5:
            c.fill_rect(mx, my, 2, 1, 3 if step in (2, 3, 4) else 2)

    # --- 6. Micro-Animation #4: Distant Orbital Sector Beacon / Radar Ping ---
    ax, ay = 164, 14
    c.vline(ax, ay - 7, ay, 2)
    c.fill_rect(ax - 1, ay - 2, 3, 2, 3)
    if frame_idx in (0, 1):
        c.fill_rect(ax, ay - 8, 1, 2, 6)
    elif frame_idx == 2:
        c.draw_star_glint(ax, ay - 8, 2, 6, 3)
    elif frame_idx == 3:
        for rx, ry in [(0, -3), (2, -2), (3, 0), (2, 2), (0, 3), (-2, 2), (-3, 0), (-2, -2)]:
            c.pset(ax + rx, ay - 8 + ry, 3)
        c.pset(ax, ay - 8, 5)
    elif frame_idx == 4:
        for rx, ry in [(0, -5), (4, -3), (5, 0), (4, 3), (0, 5), (-4, 3), (-5, 0), (-4, -3)]:
            c.pset(ax + rx, ay - 8 + ry, 2)
        c.pset(ax, ay - 8, 3)
    else:
        c.fill_rect(ax, ay - 8, 1, 2, 3)

    return c


def render_subject(frame_idx: int) -> PixelCanvas:
    """Render 100x100 transparent cropped LINELESS Subject: Radiant Sector Mega Star Relic + Shards."""
    c = PixelCanvas(SUB_W, SUB_H, PALETTE, fill=-1)

    bob_star = [0, -1, -2, -1, 0, 1, 0][frame_idx]
    bob_shard = [0, 0, -1, -2, -1, 0, 1][frame_idx]
    tip_pulse = [0, 1, 2, 1, 0, 0, 1][frame_idx]

    cx = 50
    cy = 50 + bob_star

    # --- 1. Main Lineless Faceted 8-Point Golden Star Crystal (NO dark outer outline!) ---
    star = PixelCanvas(SUB_W, SUB_H, PALETTE, fill=-1)

    # 1a. Four Secondary Diagonal Crystal Rays
    diag_r = 19 + (1 if tip_pulse >= 1 else 0)
    diag_w = 6
    for dx, dy in [(-1, -1), (1, -1), (1, 1), (-1, 1)]:
        tx = cx + dx * diag_r
        ty = cy + dy * diag_r
        px, py = -dy * diag_w, dx * diag_w
        lit_col = 5 if (dx < 0 or dy < 0) else 4
        star.fill_poly([(cx, cy), (tx, ty), (cx + px, cy + py)], lit_col)
        star.fill_poly([(cx, cy), (tx, ty), (cx - px, cy - py)], 4)
        if dx == -1 and dy == -1:
            star.line(cx, cy, tx, ty, 6)
        elif dx == 1 and dy == -1:
            star.line(cx, cy, tx, ty, 5)

    # 1b. Four Symmetrical Primary Cardinal Star Arms
    arm_r = 30 + tip_pulse
    arm_w = 10

    # Top arm
    star.fill_poly([(cx, cy), (cx, cy - arm_r), (cx - arm_w, cy - arm_w)], 5)
    star.fill_poly([(cx, cy), (cx, cy - arm_r), (cx + arm_w, cy - arm_w)], 4)
    star.line(cx - arm_w + 1, cy - arm_w, cx, cy - arm_r, 6)
    star.vline(cx, cy - arm_r, cy - 6, 6)

    # Left arm
    star.fill_poly([(cx, cy), (cx - arm_r, cy), (cx - arm_w, cy - arm_w)], 5)
    star.fill_poly([(cx, cy), (cx - arm_r, cy), (cx - arm_w, cy + arm_w)], 4)
    star.line(cx - arm_r, cy, cx - arm_w, cy - arm_w + 1, 6)
    star.hline(cx - arm_r, cx - 6, cy, 6)

    # Right arm
    star.fill_poly([(cx, cy), (cx + arm_r, cy), (cx + arm_w, cy - arm_w)], 5)
    star.fill_poly([(cx, cy), (cx + arm_r, cy), (cx + arm_w, cy + arm_w)], 4)
    star.line(cx + arm_w, cy - arm_w + 1, cx + arm_r, cy, 6)
    star.hline(cx + 6, cx + arm_r, cy, 5)

    # Bottom arm
    star.fill_poly([(cx, cy), (cx, cy + arm_r), (cx - arm_w, cy + arm_w)], 5)
    star.fill_poly([(cx, cy), (cx, cy + arm_r), (cx + arm_w, cy + arm_w)], 4)
    star.vline(cx, cy + 6, cy + arm_r, 5)

    # 1c. Diagonal Specular Sheen Sweeping Across Lit Facets
    sheen_pos = -24 + frame_idx * 8
    for y in range(cy - arm_r + 2, cy + arm_r - 1):
        for x in range(cx - arm_r + 2, cx + arm_r - 1):
            if star.pget(x, y) == 5:
                d = (x - cx) + (y - cy) - sheen_pos
                if -2 <= d <= 1:
                    star.pset(x, y, 6)

    # 1d. Incandescent Pulsing Starlight Diamond Core
    core_r = 7 + (1 if tip_pulse >= 2 else 0)
    star.fill_poly([
        (cx, cy - core_r - 2),
        (cx + core_r + 2, cy),
        (cx, cy + core_r + 2),
        (cx - core_r - 2, cy),
    ], 5)
    star.fill_poly([
        (cx, cy - core_r),
        (cx + core_r, cy),
        (cx, cy + core_r),
        (cx - core_r, cy),
    ], 6)
    star.line(cx + 1, cy + core_r - 1, cx + core_r - 1, cy + 1, 5)

    # NO outer outline call — radiant lineless crystal star!
    c.blit(star, 0, 0)

    # --- 2. Three Distinct Lineless Shattered Cracked-Block Hull Shards ---
    phase_orb = 2.0 * math.pi * frame_idx / NUM_FRAMES
    shards = [
        (14, 21, 13, 9, (True, False, True, True), 0, "right", 0.0),
        (73, 19, 10, 11, (False, True, True, True), 1, "left", 2.1),
        (72, 70, 12, 9, (True, True, False, True), 2, "left", 4.2),
    ]
    for sx, sy, sw, sh, corners, variant, warm_side, ph in shards:
        ox = int(round(math.cos(phase_orb + ph) * 1.5))
        oy = int(round(math.sin(phase_orb + ph) * 2.0)) + bob_shard
        _draw_cracked_slab(
            c, sx + ox, sy + oy, sw, sh,
            chamfer=2, corners=corners, crack_variant=variant, warm_side=warm_side,
        )

    # --- 3. Two Alternating Crisp Starlight Sparkles ---
    sp1_arm = [3, 2, 1, 0, 1, 2, 3][frame_idx]
    if sp1_arm > 0:
        c.draw_star_glint(22, 74 + bob_shard, sp1_arm, 6, 5)

    sp2_arm = [1, 2, 3, 2, 1, 0, 1][frame_idx]
    if sp2_arm > 0:
        c.draw_star_glint(84, 38 + bob_star, sp2_arm, 6, 5)

    return c


def build(master_only: bool = False) -> None:
    banner_dir = ROOT_DIR / SLUG
    frames_to_build = 1 if master_only else NUM_FRAMES

    write_brief(
        banner_dir,
        description="SECTOR STAR HUNT lineless event banner: deep cosmic teal sector space with cracked bulkheads background (180x100) and radiant golden faceted Star Relic with orbiting cracked shards subject (100x100), 7 colors, no outline",
        palette_hex=PALETTE,
    )
    write_visual_plan(
        banner_dir,
        subject_name="SECTOR STAR HUNT Event Banner (Lineless Radiant Sector Star Relic + Cosmic Cracked Bulkheads)",
        palette_hex=PALETTE,
        bg_role_notes="Dark cosmic nebula cradle behind center star relic; lineless floating cracked bulkhead wreckage and twinkling starfield along outer edges",
        subject_role_notes="Lineless bold 8-point faceted golden crystal star relic with sweeping specular sheen and 3 orbiting cracked-block hull shards catching golden rim light",
        light_dir="top-left",
    )

    for fi in range(frames_to_build):
        bg = render_bg(fi)
        sub = render_subject(fi)
        bg.save_pgrid(banner_dir / "background" / "frames" / f"f{fi:02d}.pgrid")
        sub.save_pgrid(banner_dir / "subject" / "frames" / f"f{fi:02d}.pgrid")
        if fi == 0:
            bg.save_png(banner_dir / "master_previews" / "bg_1x.png", scale=1)
            sub.save_png(banner_dir / "master_previews" / "subject_1x.png", scale=1)
            comp = bg.copy()
            comp.blit(sub, 40, 0)
            comp.save_png(banner_dir / "master_previews" / "composite_1x.png", scale=1)
            render_master_review_board(bg, sub, banner_dir / "master_previews" / "master_board_4x.png", scale=4)

    if not master_only:
        write_banner_scenes(banner_dir, SLUG, PALETTE, num_frames=NUM_FRAMES)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--master-only", action="store_true")
    args = parser.parse_args()
    build(master_only=args.master_only)
    print(f"[OK] Built {SLUG} lineless ({'master-only' if args.master_only else f'{NUM_FRAMES} frames'})")
