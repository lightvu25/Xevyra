"""Pixelsmith builder for Event Banner 2: NEON MAZE RUSH (Lineless Edition).

Palette (7 colors, locked indexed):
  0 #0d091c  Deep Neon Abyss / Inner Orb Core
  1 #1e153d  Dark Indigo Maze Floor/Wall
  2 #352366  Mid Violet Bulkhead
  3 #6b398f  Muted Neon Plum-Magenta (wall neon trim, hazard beams, speed streaks)
  4 #147a96  Deep Cyber Teal (Subject outer aura / trail shadow)
  5 #45e6f0  Electric Neon Cyan (Subject orb plasma & sparse BG circuit pulses)
  6 #eaffff  Pure Plasma White-Mint (Subject visor highlights, sparks, bright crest)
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

SLUG = "neon_maze_rush"
PALETTE = [
    "#0d091c",  # 0 neon abyss / dark core
    "#1e153d",  # 1 dark indigo
    "#352366",  # 2 mid violet
    "#6b398f",  # 3 muted neon magenta-plum
    "#147a96",  # 4 deep cyber teal
    "#45e6f0",  # 5 electric neon cyan
    "#eaffff",  # 6 pure plasma white-mint
]


def render_bg(frame_idx: int) -> PixelCanvas:
    """Render 180x100 full-rectangle opaque lineless background: Stitched Neon Maze Corridor."""
    c = PixelCanvas(BG_W, BG_H, PALETTE, fill=0)

    # --- 1. Far Perspective Stitched-Room Tunnel (calm dark cradle behind Subject) ---
    c.fill_rect(0, 0, BG_W, 18, 1)
    c.fill_rect(0, 80, BG_W, 20, 1)
    c.fill_poly([(0, 14), (56, 26), (56, 74), (0, 86)], 1)
    c.fill_poly([(179, 14), (123, 26), (123, 74), (179, 86)], 1)

    # Clean lineless perspective doorway frames receding into depth (no black double-outline)
    rings = [
        (44, 21, 92, 58, 2),
        (58, 28, 64, 44, 1),
        (72, 35, 36, 30, 1),
    ]
    for rx, ry, rw, rh, col in rings:
        c.stroke_rect(rx, ry, rw, rh, col)

    # Subtle glowing magenta corner brackets on inner stitched portal
    for bx, by, sx, sy in [(44, 21, 1, 1), (135, 21, -1, 1), (44, 78, 1, -1), (135, 78, -1, -1)]:
        c.hline(bx, bx + sx * 5, by, 3)
        c.vline(bx, by, by + sy * 5, 3)

    # Perspective floor grid tracks
    c.hline(0, BG_W - 1, 80, 2)
    c.hline(0, BG_W - 1, 88, 2)
    c.hline(0, BG_W - 1, 95, 2)
    for fx_top, fx_bot in [(58, 22), (74, 56), (90, 90), (106, 124), (122, 158)]:
        c.line(fx_top, 74, fx_bot, 99, 2)
    dash_y = 81 + ((frame_idx * 3) % 16)
    if dash_y < 97:
        w = 4 + (dash_y - 80) // 2
        c.hline(90 - w, 90 + w, dash_y, 3)
        c.hline(90 - w + 1, 90 + w - 1, dash_y + 1, 2)

    # Ceiling perspective beams
    c.hline(0, BG_W - 1, 16, 2)
    for cx_top, cx_bot in [(26, 58), (60, 76), (120, 104), (154, 122)]:
        c.line(cx_top, 0, cx_bot, 24, 2)

    # --- 2. Midground Stepped Thick Maze Walls (Lineless violet/indigo planes, NO black ink borders) ---
    left_blocks = [
        (0, 0, 24, 34),
        (0, 34, 38, 30),
        (0, 64, 26, 36),
    ]
    for bx, by, bw, bh in left_blocks:
        c.fill_chamfer_rect(bx, by, bw, bh, 3, 2, corners=(False, True, True, False))
        c.fill_rect(bx, by, max(4, bw - 8), bh, 1)
        c.hline(bx, bx + bw - 4, by, 3)
        c.vline(bx + bw - 1, by + 3, by + bh - 4, 3)
        c.hline(bx, bx + bw - 4, by + bh - 1, 1)

    right_blocks = [
        (154, 0, 26, 36),
        (142, 36, 38, 28),
        (156, 64, 24, 36),
    ]
    for bx, by, bw, bh in right_blocks:
        c.fill_chamfer_rect(bx, by, bw, bh, 3, 2, corners=(True, False, False, True))
        c.fill_rect(bx + 8, by, max(4, bw - 8), bh, 1)
        c.hline(bx + 3, bx + bw - 1, by, 3)
        c.vline(bx, by + 3, by + bh - 4, 3)
        c.hline(bx + 3, bx + bw - 1, by + bh - 1, 1)

    # --- 3. Micro-Animation #1: Continuous Solid Neon Wall Circuit Pulses (lineless) ---
    left_path = (
        [(x, 42) for x in range(4, 31)]
        + [(30, y) for y in range(43, 57)]
        + [(x, 56) for x in range(29, 21, -1)]
    )
    right_path = (
        [(x, 44) for x in range(175, 148, -1)]
        + [(149, y) for y in range(45, 59)]
        + [(x, 58) for x in range(150, 158)]
    )
    for path, offset in ((left_path, 0), (right_path, 3)):
        for px, py in path:
            c.pset(px, py, 3)
        n = len(path)
        head = ((frame_idx + offset) * 7) % n
        for k, col in ((0, 6), (1, 6), (2, 5), (3, 5), (4, 5), (5, 3)):
            px, py = path[(head - k) % n]
            c.pset(px, py, col)

    # --- 4. Micro-Animation #2: Staggered Laser-Trap Gate Emitters ---
    traps = [
        (40, 18, 33, 0),
        (40, 65, 79, 3),
        (139, 18, 33, 2),
        (139, 65, 79, 5),
    ]
    for tx, ty0, ty1, ph in traps:
        c.fill_rect(tx - 2, ty0 - 2, 5, 3, 2)
        c.fill_rect(tx - 2, ty1, 5, 3, 2)
        c.hline(tx - 1, tx + 1, ty0, 3)
        c.hline(tx - 1, tx + 1, ty1, 3)
        state = (frame_idx + ph) % NUM_FRAMES
        if state in (0, 1, 2):
            c.vline(tx - 1, ty0 + 1, ty1 - 1, 3)
            c.vline(tx + 1, ty0 + 1, ty1 - 1, 3)
            c.vline(tx, ty0 + 1, ty1 - 1, 5 if state == 1 else 3)
            if state == 1:
                c.fill_rect(tx, (ty0 + ty1) // 2 - 1, 1, 3, 6)
        elif state == 3:
            c.fill_rect(tx - 1, ty0 + 1, 3, 1, 5)
            c.fill_rect(tx - 1, ty1 - 1, 3, 1, 5)

    # --- 5. Micro-Animation #3: Perspective Speed Streaks in Far Corridor Lanes ---
    streaks = [
        (48, 24, 28, -4, 6, 3),
        (50, 74, 28, -4, 7, 3),
        (104, 24, 28, 4, 6, 3),
        (104, 74, 28, 4, 7, 3),
        (46, 11, 35, -5, 5, 3),
        (100, 11, 35, 5, 5, 3),
    ]
    for idx, (x0, sy, span, step, slen, col) in enumerate(streaks):
        off = (frame_idx * step + idx * 7) % span
        sx = x0 + off
        ex = min(x0 + span - 1, sx + slen - 1)
        if ex - sx >= 2:
            c.hline(sx, ex, sy, col)
            if (frame_idx + idx) % 3 == 0:
                tip = sx if step < 0 else ex
                c.hline(tip, min(ex, tip + 1) if step < 0 else tip, sy, 5)
                if step > 0:
                    c.pset(max(sx, tip - 1), sy, 5)

    # --- 6. Micro-Animation #4: Wall Telemetry Monitor Scanlines ---
    monitors = [
        (4, 10, 14, 10, 0),
        (161, 74, 14, 10, 3),
    ]
    for mx, my, mw, mh, ph in monitors:
        c.fill_rect(mx, my, mw, mh, 0)
        c.stroke_rect(mx, my, mw, mh, 3)
        scan_y = my + 1 + ((frame_idx + ph) % (mh - 2))
        c.hline(mx + 2, mx + mw - 3, scan_y, 3)
        for bi in range(4):
            bh = 1 + ((frame_idx + bi * 2 + ph) % 4)
            bx = mx + 3 + bi * 2
            c.vline(bx, my + mh - 2 - bh, my + mh - 2, 5 if bi == (frame_idx % 4) else 3)

    return c


def render_subject(frame_idx: int) -> PixelCanvas:
    """Render 100x100 transparent cropped LINELESS Subject: Charged Ex01 Speed-Dash Core Orb."""
    c = PixelCanvas(SUB_W, SUB_H, PALETTE, fill=-1)

    bob_y = [0, -1, -1, 0, 1, 1, 0][frame_idx]
    charge_pulse = [0, 1, 2, 1, 0, 0, 1][frame_idx]

    cx = 60
    cy = 50 + bob_y
    phase_global = 2.0 * math.pi * frame_idx / NUM_FRAMES

    body = PixelCanvas(SUB_W, SUB_H, PALETTE, fill=-1)

    # --- 1. Organic Swept Trailing Plasma Speed-Flames (pure lineless glowing energy!) ---
    tongues = [
        (-17, 26, 3.0, 0.2, -0.10),
        (-9, 36, 4.4, 1.3, -0.04),
        (0, 41, 5.4, 2.4, 0.00),
        (9, 35, 4.3, 3.5, 0.05),
        (17, 25, 2.9, 4.7, 0.11),
    ]
    for base_dy, length, thick, ph, curve_slope in tongues:
        for step in range(length):
            t = step / float(length)
            px = int(round(cx - 12 - step))
            wave = math.sin(phase_global - t * 4.5 + ph) * (1.2 + 2.1 * t)
            py = cy + base_dy * (1.0 - 0.12 * t) + curve_slope * step + wave
            r = thick * (1.0 - 0.86 * t)
            if r < 0.6:
                continue
            y0 = int(round(py - r))
            y1 = int(round(py + r))
            for y in range(y0, y1 + 1):
                dist = abs(y - py) / max(0.5, r)
                if t > 0.70 or dist > 0.64:
                    col = 4
                elif t < 0.24 and dist < 0.38:
                    col = 6 if charge_pulse >= 1 else 5
                else:
                    col = 5
                prev = body.pget(px, y)
                if prev < 0 or col > prev:
                    body.pset(px, y, col)

    # --- 2. Outer Jagged/Notched Cyan Plasma Corona (faithful lineless Ex01 glow) ---
    body.fill_circle(cx, cy, 24.5, 4)
    body.fill_circle(cx, cy, 22.8, 5)

    num_spikes = 14
    for s in range(num_spikes):
        ang = (2.0 * math.pi * s / num_spikes) + phase_global * 0.5
        spike_amp = 3.2 + (1.4 if (s + frame_idx) % 2 == 0 else 0.0)
        if math.cos(ang) > 0.55:
            spike_amp = 2.0
        r_tip = 23.0 + spike_amp
        tx = cx + math.cos(ang) * r_tip
        ty = cy + math.sin(ang) * r_tip
        bx1 = cx + math.cos(ang - 0.18) * 20.5
        by1 = cy + math.sin(ang - 0.18) * 20.5
        bx2 = cx + math.cos(ang + 0.18) * 20.5
        by2 = cy + math.sin(ang + 0.18) * 20.5
        body.fill_poly([(bx1, by1), (tx, ty), (bx2, by2)], 5 if s % 2 == 0 else 4)

    # Smooth continuous leading-edge plasma white-mint crest
    for deg in range(-58, 42):
        rad = math.radians(deg)
        for rad_r in (22.0, 21.0):
            hx = int(round(cx + rad_r * math.cos(rad)))
            hy = int(round(cy + rad_r * math.sin(rad)))
            body.pset(hx, hy, 6)

    # --- 3. Deep Obsidian Circular Core with Continuous Inner Bevel & Plasma Teeth ---
    body.fill_circle(cx, cy, 18.2, 0)
    for deg in range(115, 225):
        rad = math.radians(deg)
        body.pset(int(round(cx + 15.3 * math.cos(rad))), int(round(cy + 15.3 * math.sin(rad))), 4)
    for deg in range(-45, 55):
        rad = math.radians(deg)
        body.pset(int(round(cx + 15.3 * math.cos(rad))), int(round(cy + 15.3 * math.sin(rad))), 4)

    for s in range(10):
        ang = (2.0 * math.pi * s / 10) - phase_global * 0.5
        tx = int(round(cx + 16.0 * math.cos(ang)))
        ty = int(round(cy + 16.0 * math.sin(ang)))
        bx = int(round(cx + 18.5 * math.cos(ang)))
        by = int(round(cy + 18.5 * math.sin(ang)))
        body.line(bx, by, tx, ty, 5 if (s + frame_idx) % 2 == 0 else 4, thickness=1)

    # --- 4. Iconic Glowing Square Cyber Visor ---
    vx = cx + 4
    vy = cy
    body.fill_chamfer_rect(vx - 7, vy - 7, 15, 15, 1, 5)
    body.fill_rect(vx - 4, vy - 4, 9, 9, 0)
    body.hline(vx - 6, vx + 4, vy - 7, 6)
    body.vline(vx - 7, vy - 6, vy + 2, 6)
    body.hline(vx - 5, vx + 3, vy - 6, 6)
    body.hline(vx - 3, vx + 6, vy + 7, 4)
    body.vline(vx + 7, vy - 2, vy + 6, 4)

    if charge_pulse == 2:
        body.fill_rect(vx - 2, vy - 2, 5, 5, 5)
        body.fill_rect(vx - 1, vy - 1, 3, 3, 6)
    elif charge_pulse == 1:
        body.fill_rect(vx - 1, vy - 1, 3, 3, 5)
        body.pset(vx, vy, 6)
    else:
        body.fill_rect(vx - 1, vy - 1, 3, 3, 4)
        body.pset(vx, vy, 5)

    # NO outer outline call — clean lineless plasma aura!
    c.blit(body, 0, 0)

    # --- 5. Pure Lineless Curved Kinetic Speed Crescent Ahead of Orb ---
    arc_shift = [0, 1, 2, 1, 0, -1, 0][frame_idx]
    prev_pt = None
    for deg in range(-36, 37, 3):
        rad = math.radians(deg)
        ax = int(round(cx + (28 + arc_shift) * math.cos(rad)))
        ay = int(round(cy + 24 * math.sin(rad)))
        col = 6 if abs(deg) <= 18 else 5
        if prev_pt is not None:
            c.line(prev_pt[0], prev_pt[1], ax, ay, col)
        prev_pt = (ax, ay)

    # --- 6. Two Crisp Detached Trailing Speed Sparks ---
    s1_x = 15 + ((frame_idx * 4) % 24)
    s1_y = 25 + int(round(3 * math.sin(phase_global)))
    c.draw_star_glint(s1_x, s1_y, 2 if frame_idx % 2 == 0 else 1, 6, 5)

    s2_x = 18 + (((frame_idx + 3) * 4) % 24)
    s2_y = 76 + int(round(3 * math.cos(phase_global)))
    c.draw_star_glint(s2_x, s2_y, 1 if frame_idx % 2 == 0 else 2, 6, 5)

    return c


def build(master_only: bool = False) -> None:
    banner_dir = ROOT_DIR / SLUG
    frames_to_build = 1 if master_only else NUM_FRAMES

    write_brief(
        banner_dir,
        description="NEON MAZE RUSH lineless event banner: stitched indigo-violet cyber maze corridor background (180x100) and charged electric-cyan Ex01 Speed-Dash Core Orb subject (100x100), 7 colors, no outline",
        palette_hex=PALETTE,
    )
    write_visual_plan(
        banner_dir,
        subject_name="NEON MAZE RUSH Event Banner (Lineless Charged Ex01 Speed-Dash Orb + Neon Maze Corridor)",
        palette_hex=PALETTE,
        bg_role_notes="Receding dark stitched maze tunnel framing a calm dark center behind the cyan orb; lineless walls, laser traps, and circuit tracks",
        subject_role_notes="Lineless heroic Ex01 dark-cored plasma orb with jagged cyan corona, glowing square visor, and rippling swept trailing speed flames",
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
