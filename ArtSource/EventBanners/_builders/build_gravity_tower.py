"""Pixelsmith builder for Event Banner 1: GRAVITY TOWER (Lineless Edition).

Palette (7 colors, locked indexed):
  0 #0d1424  Deep Orbital Void / Deep Recess
  1 #1c2b42  Deep Bulkhead Slate
  2 #314966  Mid Steel Armor
  3 #577894  Soft Steel Bevel / Grav-Mist
  4 #a8551f  Industrial Burnt Amber (Subject shadow)
  5 #f09a2b  Radiant Gravity Gold-Amber (Subject body & sparse floor LEDs)
  6 #eaf9ff  Crisp Ion White-Cyan (Subject core & specular)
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

SLUG = "gravity_tower"
PALETTE = [
    "#0d1424",  # 0 void / deep recess
    "#1c2b42",  # 1 deep slate
    "#314966",  # 2 mid steel
    "#577894",  # 3 light steel / grav-mist
    "#a8551f",  # 4 burnt amber shadow
    "#f09a2b",  # 5 radiant amber-gold
    "#eaf9ff",  # 6 ion white-cyan
]


def _draw_clean_ring(
    c: PixelCanvas,
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    tilt_deg: float,
    base_col: int,
    hi_col: int,
    shadow_col: int | None,
    half: str,
    hi_angle_deg: float,
    hi_span_deg: float = 34.0,
) -> None:
    """Draw a coherent, lineless 2px pixel-art tilted orbital ring."""
    rad = math.radians(tilt_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    pts = []
    steps = 320
    for i in range(steps):
        t = (2.0 * math.pi * i) / steps
        st = math.sin(t)
        ct = math.cos(t)
        if half == "back" and st >= 0.0:
            continue
        if half == "front" and st < 0.0:
            continue
        lx = rx * ct
        ly = ry * st
        px = int(round(cx + lx * ca - ly * sa))
        py = int(round(cy + lx * sa + ly * ca))
        deg = math.degrees(t) % 360.0
        diff = abs(((deg - hi_angle_deg + 180.0) % 360.0) - 180.0)
        is_hi = diff <= hi_span_deg
        pts.append((px, py, is_hi))

    # Soft shaded cast shadow on monolith hull strictly where front arc crosses body
    if shadow_col is not None:
        for px, py, _ in pts:
            if c.pget(px, py + 2) >= 0:
                c.pset(px, py + 2, shadow_col)

    for px, py, is_hi in pts:
        col = hi_col if is_hi else base_col
        c.pset(px, py, col)
        c.pset(px, py + 1, base_col if is_hi else col)


def render_bg(frame_idx: int) -> PixelCanvas:
    """Render 180x100 full-rectangle opaque lineless background: Deep Orbital Thick-Wall Shaft."""
    c = PixelCanvas(BG_W, BG_H, PALETTE, fill=0)

    # --- 1. Far Vertical Orbital Shaft (lineless atmospheric 0/1/2 depth cradle) ---
    c.fill_rect(0, 0, 56, BG_H, 1)
    c.fill_rect(124, 0, 56, BG_H, 1)
    c.fill_rect(56, 0, 7, BG_H, 1)
    c.fill_rect(117, 0, 7, BG_H, 1)
    for y in range(6, BG_H, 14):
        c.hline(56, 61, y + 1, 2)
        c.hline(118, 123, y + 1, 2)

    # Subtle far vertical columns inside shaft void
    c.fill_rect(70, 0, 4, BG_H, 1)
    c.fill_rect(106, 0, 4, BG_H, 1)
    for y in range(0, BG_H, 16):
        c.fill_rect(70, y, 4, 2, 0)
        c.fill_rect(106, y, 4, 2, 0)

    # Distant horizontal bridge trusses at top & bottom of shaft
    for gy in (8, 86):
        c.fill_rect(56, gy, 68, 5, 1)
        c.hline(56, 123, gy, 2)
        for tx in range(60, 118, 10):
            c.fill_rect(tx, gy + 1, 5, 3, 0)

    # Distant twin central gravity guide-rails
    for rx in (83, 95):
        c.fill_rect(rx, 0, 2, BG_H, 1)
    # Micro-animation #3: rising energy carrier waves inside far central conduit rails
    phase_conduit = (frame_idx * 2) % 14
    for base_y in range(-14, BG_H + 14, 14):
        py = base_y - phase_conduit
        c.fill_rect(83, py, 2, 5, 2)
        c.fill_rect(83, py, 2, 2, 3)
        py_r = base_y - ((phase_conduit + 7) % 14)
        c.fill_rect(95, py_r, 2, 5, 2)
        c.fill_rect(95, py_r, 2, 2, 3)

    # --- 2. Midground Stepped Thick-Wall Tower Bulkheads (Lineless volumetric planes) ---
    # Left spine (lit from top-left -> 2 front, 3 crisp inner bevel, 1 outer deep shadow; NO black outlines)
    c.fill_rect(0, 0, 22, BG_H, 2)
    c.fill_rect(0, 0, 6, BG_H, 1)
    c.vline(6, 0, BG_H - 1, 3)
    c.vline(21, 0, BG_H - 1, 3)

    # Subtle shaded panel seams (slate 1 + top highlight 3, no ink outline)
    for sy in (20, 40, 60, 80):
        c.hline(6, 21, sy, 1)
        c.hline(6, 20, sy + 1, 3)
    # Recessed vent grilles in left outer bay
    for vy in (8, 46, 86):
        c.fill_rect(1, vy, 4, 7, 0)
        c.hline(1, 4, vy + 1, 2)
        c.hline(1, 4, vy + 3, 2)
        c.hline(1, 4, vy + 5, 2)

    # Left protruding thick-wall floor decks (lineless bevels + cast shadow under ledge)
    left_ledges = [
        (14, 46, 11),
        (45, 39, 10),
        (76, 48, 12),
    ]
    for ly, reach_x, lh in left_ledges:
        c.line(22, ly + lh + 7, reach_x - 6, ly + lh, 1, thickness=2)
        c.line(22, ly + lh + 6, reach_x - 7, ly + lh - 1, 2, thickness=1)
        c.fill_rect(22, ly + lh, reach_x - 24, 2, 0)
        c.fill_chamfer_rect(20, ly, reach_x - 20, lh, 3, 2, corners=(False, True, True, False))
        c.hline(20, reach_x - 4, ly, 3)
        c.hline(20, reach_x - 3, ly + 1, 3)
        c.hline(20, reach_x - 4, ly + lh - 1, 1)
        c.vline(reach_x - 1, ly + 3, ly + lh - 4, 1)
        c.fill_rect(25, ly + 4, max(4, reach_x - 33), 3, 1)

    # Right spine (lineless volumetric shadow side)
    c.fill_rect(158, 0, 22, BG_H, 2)
    c.fill_rect(173, 0, 7, BG_H, 1)
    c.vline(158, 0, BG_H - 1, 3)
    for sy in (18, 38, 58, 78):
        c.hline(158, 172, sy, 1)
        c.hline(159, 172, sy + 1, 3)
    for vy in (6, 44, 84):
        c.fill_rect(175, vy, 4, 7, 0)
        c.hline(175, 178, vy + 1, 2)
        c.hline(175, 178, vy + 3, 2)
        c.hline(175, 178, vy + 5, 2)

    # Right protruding thick-wall floor decks
    right_ledges = [
        (8, 134, 11),
        (39, 141, 10),
        (70, 132, 12),
    ]
    for ry, start_x, rh in right_ledges:
        rw = 160 - start_x
        c.line(157, ry + rh + 7, start_x + 6, ry + rh, 1, thickness=2)
        c.line(157, ry + rh + 6, start_x + 7, ry + rh - 1, 2, thickness=1)
        c.fill_rect(start_x + 2, ry + rh, rw - 2, 2, 0)
        c.fill_chamfer_rect(start_x, ry, rw, rh, 3, 2, corners=(True, False, False, True))
        c.hline(start_x + 3, 159, ry, 3)
        c.hline(start_x + 2, 159, ry + 1, 2)
        c.hline(start_x + 3, 159, ry + rh - 1, 1)
        c.vline(start_x, ry + 3, ry + rh - 4, 3)
        c.fill_rect(start_x + 6, ry + 4, max(4, rw - 11), 3, 1)

    # --- 3. Micro-Animation #2: 5-Floor Climbing LED Indicator Ladders (lineless housings) ---
    floor_ys = [84, 67, 50, 33, 16]
    for idx, fy in enumerate(floor_ys):
        c.fill_rect(11, fy - 1, 7, 5, 1)
        c.fill_rect(162, fy - 1, 7, 5, 1)
        dist_l = (frame_idx - idx) % NUM_FRAMES
        if dist_l == 0:
            col_l = 6
        elif dist_l == 1:
            col_l = 5
        elif dist_l == 2:
            col_l = 3
        else:
            col_l = 0
        c.fill_rect(12, fy, 5, 3, col_l)

        dist_r = ((frame_idx + 3) - idx) % NUM_FRAMES
        if dist_r == 0:
            col_r = 6
        elif dist_r == 1:
            col_r = 5
        elif dist_r == 2:
            col_r = 3
        else:
            col_r = 0
        c.fill_rect(163, fy, 5, 3, col_r)

    # --- 4. Micro-Animation #1: Rising Anti-Gravity Energy Motes ---
    motes = [
        (51, 14, 84, 12, False),
        (60, 62, 84, 12, True),
        (67, 34, 84, 12, False),
        (112, 22, 84, 12, False),
        (120, 68, 84, 12, True),
        (128, 44, 84, 12, False),
    ]
    for idx, (mx, y0, span_h, step, bright) in enumerate(motes):
        my = 8 + ((y0 - frame_idx * step) % span_h)
        if bright and (frame_idx + idx) % 3 == 0:
            c.fill_rect(mx, my, 2, 2, 6)
            c.fill_rect(mx, my + 2, 2, 1, 3)
        else:
            c.fill_rect(mx, my, 2, 2, 3)
            c.fill_rect(mx, my + 2, 2, 1, 2)

    # --- 5. Micro-Animation #4: Recessed Deck Telemetry & Vent Blips ---
    blips = [
        (30, 19, 0, 5),
        (29, 50, 2, 6),
        (34, 81, 4, 5),
        (145, 13, 1, 5),
        (149, 44, 3, 6),
        (143, 75, 5, 5),
    ]
    for bx, by, phase, hi_col in blips:
        active = ((frame_idx + phase) % NUM_FRAMES) in (0, 1)
        c.fill_rect(bx, by, 3, 2, hi_col if active else 3)

    return c


def render_subject(frame_idx: int) -> PixelCanvas:
    """Render 100x100 transparent cropped LINELESS Subject: Orbital Gravity Monolith Core."""
    c = PixelCanvas(SUB_W, SUB_H, PALETTE, fill=-1)

    bob_body = [0, -1, -2, -2, -1, 0, 1][frame_idx]
    bob_wings = [1, 0, -1, -2, -2, -1, 0][frame_idx]
    bob_ring_top = [0, 0, -1, -2, -1, 0, 1][frame_idx]
    bob_ring_bot = [1, 0, -1, -1, -2, -1, 0][frame_idx]

    cx = 50
    cy = 51 + bob_body

    ang_top = (frame_idx * (360.0 / NUM_FRAMES)) % 360.0
    ang_bot = (360.0 - frame_idx * (360.0 / NUM_FRAMES)) % 360.0

    # --- 1. Back Half of 2 Lineless Tilted 3D Anti-Gravity Rings ---
    _draw_clean_ring(
        c, cx, cy - 13 + (bob_ring_top - bob_body), rx=28, ry=7, tilt_deg=-11.0,
        base_col=4, hi_col=5, shadow_col=None, half="back", hi_angle_deg=ang_top,
    )
    _draw_clean_ring(
        c, cx, cy + 13 + (bob_ring_bot - bob_body), rx=34, ry=8, tilt_deg=9.0,
        base_col=4, hi_col=5, shadow_col=None, half="back", hi_angle_deg=ang_bot,
    )

    # --- 2. Main Lineless Armored Monolith Core Body (NO outer ink outline!) ---
    body = PixelCanvas(SUB_W, SUB_H, PALETTE, fill=-1)

    # 2a. Downward Anti-Gravity Ion Thruster Plume
    plume_h = [4, 5, 6, 5, 4, 3, 4][frame_idx]
    body.fill_poly([
        (cx - 6, cy + 25),
        (cx + 6, cy + 25),
        (cx + 2, cy + 25 + plume_h),
        (cx - 2, cy + 25 + plume_h),
    ], 5)
    body.fill_rect(cx - 2, cy + 25, 5, max(2, plume_h - 1), 6)

    # 2b. Lower tapered thruster bell pedestal
    body.fill_poly([
        (cx - 12, cy + 18),
        (cx + 12, cy + 18),
        (cx + 8, cy + 26),
        (cx - 8, cy + 26),
    ], 4)
    body.fill_poly([
        (cx - 11, cy + 18),
        (cx + 2, cy + 18),
        (cx, cy + 25),
        (cx - 7, cy + 25),
    ], 5)
    body.hline(cx - 6, cx + 6, cy + 25, 6)

    # 2c. Flanking Stabilizer Wing Pods (lineless volumetric shading + 1-frame lag)
    wy = 51 + bob_wings
    # Left pod (lit top-left face)
    body.fill_poly([
        (cx - 25, wy - 7),
        (cx - 14, wy - 13),
        (cx - 14, wy + 13),
        (cx - 25, wy + 8),
    ], 5)
    body.fill_poly([
        (cx - 25, wy + 3),
        (cx - 14, wy + 7),
        (cx - 14, wy + 13),
        (cx - 25, wy + 8),
    ], 4)
    body.line(cx - 25, wy - 7, cx - 15, wy - 13, 6)
    body.vline(cx - 25, wy - 6, wy + 2, 6)
    body.fill_rect(cx - 22, wy - 3, 5, 6, 4)
    body.fill_rect(cx - 21, wy - 2, 3, 4, 6 if frame_idx in (1, 2, 3) else 5)
    body.fill_rect(cx - 15, wy - 4, 5, 8, 4)
    body.hline(cx - 15, cx - 11, wy - 4, 5)

    # Right pod (shadow side)
    body.fill_poly([
        (cx + 14, wy - 13),
        (cx + 25, wy - 7),
        (cx + 25, wy + 8),
        (cx + 14, wy + 13),
    ], 4)
    body.line(cx + 15, wy - 13, cx + 25, wy - 7, 5)
    body.fill_rect(cx + 17, wy - 3, 5, 6, 1)
    body.fill_rect(cx + 18, wy - 2, 3, 4, 5 if frame_idx in (4, 5, 6) else 4)
    body.fill_rect(cx + 10, wy - 4, 5, 8, 4)
    body.hline(cx + 11, cx + 15, wy - 4, 5)

    # 2d. Core Armored Hexagonal Monolith Hull (clean 4-plane lineless volumetric shading)
    body.fill_poly([
        (cx - 12, cy - 22),
        (cx + 12, cy - 22),
        (cx + 16, cy - 12),
        (cx + 16, cy + 14),
        (cx + 11, cy + 19),
        (cx - 11, cy + 19),
        (cx - 16, cy + 14),
        (cx - 16, cy - 12),
    ], 5)
    # Right volumetric shadow plane
    body.fill_poly([
        (cx + 4, cy - 22),
        (cx + 12, cy - 22),
        (cx + 16, cy - 12),
        (cx + 16, cy + 14),
        (cx + 11, cy + 19),
        (cx + 4, cy + 19),
    ], 4)
    # Bottom under-bevel shadow plane
    body.fill_rect(cx - 11, cy + 15, 23, 4, 4)
    # Crisp top-left specular bevel highlights
    body.line(cx - 12, cy - 22, cx + 4, cy - 22, 6)
    body.line(cx - 16, cy - 12, cx - 12, cy - 22, 6)
    body.vline(cx - 16, cy - 11, cy + 8, 6)

    # Lineless stepped armor collar seams (burnt amber shadow 4 + specular lip 6, no black ink)
    for sy in (cy - 11, cy + 4):
        body.hline(cx - 15, cx + 15, sy, 4)
        body.hline(cx - 14, cx + 3, sy + 1, 6)
        body.hline(cx + 4, cx + 14, sy + 1, 5)
    # Recessed side vent accents on lower flanks
    body.fill_rect(cx - 12, cy + 8, 4, 2, 4)
    body.fill_rect(cx + 9, cy + 8, 4, 2, 1)

    # 2e. Recessed Vertical Ion Gravity Reactor Core Channel (lineless shaded recess)
    body.fill_rect(cx - 5, cy - 18, 11, 33, 4)
    body.fill_rect(cx - 4, cy - 17, 9, 31, 1)
    body.fill_rect(cx - 3, cy - 16, 7, 29, 5)
    body.fill_rect(cx - 2, cy - 15, 5, 27, 6)
    # Magnetic containment collar ribs across reactor channel
    for ry in (cy - 9, cy - 1, cy + 7):
        body.hline(cx - 4, cx + 4, ry, 4)
        body.hline(cx - 3, cx + 3, ry - 1, 5)
    pulse_off = (frame_idx * 4) % 24
    shim_y = cy + 10 - pulse_off
    if cy - 15 <= shim_y <= cy + 9:
        body.fill_rect(cx - 3, shim_y, 7, 3, 6)

    # 2f. Bold Twin Bifurcated Spire Prongs + Hovering Ion Beacon Orb
    body.fill_poly([
        (cx - 11, cy - 22),
        (cx - 7, cy - 36),
        (cx - 4, cy - 36),
        (cx - 4, cy - 22),
    ], 5)
    body.line(cx - 11, cy - 22, cx - 7, cy - 36, 6)
    body.fill_poly([
        (cx + 4, cy - 22),
        (cx + 4, cy - 36),
        (cx + 7, cy - 36),
        (cx + 11, cy - 22),
    ], 4)
    body.vline(cx + 4, cy - 35, cy - 22, 5)

    # Hovering Ion Crown Orb between prongs
    orb_dy = [0, -1, -1, 0, 1, 1, 0][frame_idx]
    oy = cy - 31 + orb_dy
    body.fill_circle(cx, oy, 3.8, 5)
    body.fill_circle(cx, oy, 2.3, 6)
    if frame_idx in (0, 2, 3, 5):
        body.draw_star_glint(cx, oy, 5 if frame_idx in (2, 3) else 4, 6, 5)

    # NO outer outline call — pure crisp lineless silhouette!
    c.blit(body, 0, 0)

    # --- 3. Front Half of the 2 Lineless Tilted 3D Anti-Gravity Rings (soft burnt-amber cast shadow on hull) ---
    _draw_clean_ring(
        c, cx, cy - 13 + (bob_ring_top - bob_body), rx=28, ry=7, tilt_deg=-11.0,
        base_col=5, hi_col=6, shadow_col=4, half="front", hi_angle_deg=ang_top,
    )
    _draw_clean_ring(
        c, cx, cy + 13 + (bob_ring_bot - bob_body), rx=34, ry=8, tilt_deg=9.0,
        base_col=5, hi_col=6, shadow_col=4, half="front", hi_angle_deg=ang_bot,
    )

    # --- 4. Two Crisp Orbiting Gravity Glints ---
    g1_a = math.radians(frame_idx * (360.0 / NUM_FRAMES) + 25.0)
    gx1 = int(round(cx + 35 * math.cos(g1_a)))
    gy1 = int(round(cy - 6 + 18 * math.sin(g1_a)))
    c.draw_star_glint(gx1, gy1, 2 if frame_idx % 2 == 0 else 1, 6, 5)

    g2_a = math.radians(frame_idx * (360.0 / NUM_FRAMES) + 205.0)
    gx2 = int(round(cx + 31 * math.cos(g2_a)))
    gy2 = int(round(cy + 8 + 16 * math.sin(g2_a)))
    c.draw_star_glint(gx2, gy2, 1 if frame_idx % 2 == 0 else 2, 6, 5)

    return c


def build(master_only: bool = False) -> None:
    banner_dir = ROOT_DIR / SLUG
    frames_to_build = 1 if master_only else NUM_FRAMES

    write_brief(
        banner_dir,
        description="GRAVITY TOWER lineless event banner: thick-wall orbital tower shaft background (180x100) and hovering amber-gold Gravity Monolith Core subject (100x100), 7 colors, no outline",
        palette_hex=PALETTE,
    )
    write_visual_plan(
        banner_dir,
        subject_name="GRAVITY TOWER Event Banner (Lineless Orbital Gravity Monolith Core + Thick-Wall Shaft)",
        palette_hex=PALETTE,
        bg_role_notes="Calm dark vertical shaft center behind monolith; lineless thick stepped bulkhead walls framing left and right",
        subject_role_notes="Lineless volumetric hexagonal amber-gold monolith spire with twin stabilizer pods, ion crown beacon, and 2 tilted 3D anti-gravity rings",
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
