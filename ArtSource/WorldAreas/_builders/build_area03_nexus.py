"""Build v2 Area 3: NEXUS (Vector Relay Hall Interior — 5 Separated Layers, 270x480).

Locked strictly to NEXUS_PALETTE_7 (#111b2b, #253449, #3c536b, #a9b8c5, #174d59, #42c6d9, #ffad52):
  1. Area03_Nexus_BackWall (1f static): Blender 5.3.1 3D-to-pixel Vector Relay Hall locked to
     NEXUS_PALETTE_7 (custom calm_remap={3:2, 4:1, 5:1, 6:1}), inset=7 chamfer bleed.
  2. Area03_Nexus_FX_Back (8f loop): Ultra-sparse perforated diagonal 45-deg vector guide grid ticks,
     ascending teal/cyan relay chevrons & gold wall-prism pulse nodes (<= 18% cov, 0 dark blobs).
  3. Area03_Nexus_Hero (8f loop): Open Twin-Pillar Kinetic Relay Frame (distinct open-center silhouette
     letting the Hexagonal Portal Gate shine through!), continuous ceiling gantry beam (x=64..206),
     4 angled 45-deg prism deflectors, suspended counter-rotating Gyro-Prism Core, lower vector launcher
     pad, and twin patrolling Xevyra Sentinel Drones gliding up/down on magnetic side rails!
  4. Area03_Nexus_FX_Front (8f loop): Ricocheting zig-zag 45-deg gold/silver vector laser beams bouncing
     between the 4 prism deflectors & central gyro-core, plus streaking cyan speed chevrons (0 silver in LOCK_BOX).
  5. Area03_Nexus_ForeArch (1f static): Sleek Vector Relay Gate chamfered bulkhead bezel
     (x=12..257, y=40..438, uniform >= 14px thickness) with deep teal channels, cyan/gold directional
     corner chevrons & angled fiber-optic conduit loops.
"""
from __future__ import annotations

import argparse
import math
from pathlib import Path
from typing import Dict

import numpy as np
from PIL import Image

import world_common as wc

N_VOID = wc.N_VOID
N_DARK = wc.N_DARK
N_MID = wc.N_MID
N_SILVER = wc.N_SILVER
N_TEAL = wc.N_TEAL
N_CYAN = wc.N_CYAN
N_GOLD = wc.N_GOLD

RAW_NEXUS_CONCEPT = wc.ROOT_DIR / "area03_nexus" / "raw_concept" / "nexus_backwall_raw.png"

_MASK_OUTER = wc.make_chamfered_mask(inset=0)
_MASK_BLEED = wc.make_chamfered_mask(inset=wc.PARALLAX_BLEED)
_MASK_INNER = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS)


def _clear_label_band(c: wc.WorldCanvas) -> None:
    c.clear_rect(
        wc.LABEL_BAND_X0,
        wc.LABEL_BAND_Y0,
        wc.LABEL_BAND_X1 - wc.LABEL_BAND_X0 + 1,
        wc.LABEL_BAND_Y1 - wc.LABEL_BAND_Y0 + 1,
    )


def _draw_beveled_plate(
    c: wc.WorldCanvas,
    x: int,
    y: int,
    w: int,
    h: int,
    fill_c: int,
    top_c: int,
    bot_c: int,
    rivet_c: int | None = None,
) -> None:
    c.fill_rect(x, y, w, h, fill_c)
    c.hline(x, x + w - 1, y, top_c)
    c.vline(x, y, y + h - 1, top_c)
    c.hline(x, x + w - 1, y + h - 1, bot_c)
    c.vline(x + w - 1, y, y + h - 1, bot_c)
    if rivet_c is not None and w >= 8 and h >= 8:
        for rx in (x + 2, x + w - 3):
            for ry in (y + 2, y + h - 3):
                c.pset(rx, ry, rivet_c)


def _draw_chevron_right(c: wc.WorldCanvas, cx: int, cy: int, size: int, col: int) -> None:
    for d in range(size):
        c.fill_rect(cx - d, cy - d, 2, 1, col)
        c.fill_rect(cx - d, cy + d, 2, 1, col)


def _draw_chevron_left(c: wc.WorldCanvas, cx: int, cy: int, size: int, col: int) -> None:
    for d in range(size):
        c.fill_rect(cx + d - 1, cy - d, 2, 1, col)
        c.fill_rect(cx + d - 1, cy + d, 2, 1, col)


# -----------------------------------------------------------------------------
# LAYER 1: Area03_Nexus_BackWall (3D-to-Pixel Hybrid, 1f static)
# -----------------------------------------------------------------------------
def build_nexus_backwall(raw_concept_path: Path = RAW_NEXUS_CONCEPT) -> wc.WorldCanvas:
    if not raw_concept_path.exists():
        raise FileNotFoundError(f"Missing Nexus BackWall raw concept: {raw_concept_path}")
    raw_img = Image.open(raw_concept_path).convert("RGB")
    # Custom calm_remap for NEXUS_PALETTE_7: 3(SILVER)->2(MID), 4(TEAL)/5(CYAN)/6(GOLD)->1(DARK)
    c = wc.quantize_concept_to_backwall(
        raw_img,
        palette_hex=wc.NEXUS_PALETTE_7,
        inset=wc.PARALLAX_BLEED,
        despeckle_passes=2,
        calm_label_band=True,
        calm_remap={N_SILVER: N_MID, N_TEAL: N_DARK, N_CYAN: N_DARK, N_GOLD: N_DARK},
    )
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 2: Area03_Nexus_FX_Back (8f loop, sparse perforated <= 18% cov, 0 dark blobs)
# -----------------------------------------------------------------------------
def build_nexus_fx_back(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.NEXUS_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    cx = 135

    # 1. Ascending glowing cyan/teal vector chevron pulses streaming upward behind the twin relay pillars
    # Strictly non-dark tones (N_TEAL, N_CYAN, N_GOLD, N_SILVER) — ZERO #111b2b/#253449 blobs!
    for side in (-1, 1):
        vx = cx + side * 48
        shift = (f * 6) % 48
        for base_y in range(104, 300, 48):
            py = base_y - shift
            if 92 <= py <= 298:
                # Crisp upward kinetic arrow chevron (^^)
                for d in range(5):
                    c.fill_rect(vx - d, py + d, 2, 1, N_CYAN if d < 3 else N_TEAL)
                    c.fill_rect(vx + d - 1, py + d, 2, 1, N_CYAN if d < 3 else N_TEAL)
                c.fill_rect(vx - 1, py, 2, 2, N_SILVER)

    # 2. Diagonal 45-degree dotted kinetic vector field grid guides flanking the open central portal
    diag_shift = (f * 3) % 24
    for d_off in range(-24, 96, 24):
        p = d_off + diag_shift
        for k in range(0, 16, 4):
            lx = 92 + k
            ly = 112 + p + k
            rx = 178 - k
            if 94 <= ly <= 216:
                c.fill_rect(lx, ly, 2, 1, N_TEAL if k % 8 else N_CYAN)
                c.fill_rect(rx, ly, 2, 1, N_TEAL if k % 8 else N_CYAN)

    # 3. Synchronized gold & cyan wall-prism alignment pulses along the receding side relay walls
    wall_nodes = [
        (36, 126, 0), (38, 162, 2), (40, 198, 4), (42, 234, 6),
        (229, 126, 1), (227, 162, 3), (225, 198, 5), (223, 234, 7),
        (56, 144, 3), (58, 180, 5), (210, 144, 2), (208, 180, 4),
    ]
    for wx, wy, p_off in wall_nodes:
        st = (f + p_off) % wc.NUM_FRAMES
        if st in (0, 1):
            c.fill_rect(wx, wy, 5, 2, N_GOLD if st == 0 else N_CYAN)
        elif st in (3, 4):
            c.fill_rect(wx, wy, 4, 2, N_TEAL)

    # 4. Crisp kinetic vector motes zipping vertically along open relay tracks
    motes = [
        (76, 280, 0), (194, 276, 4), (112, 260, 2), (158, 264, 6),
        (84, 152, 5), (186, 156, 1), (120, 124, 3), (150, 128, 7),
    ]
    for mx, my_s, p_off in motes:
        my = my_s - ((f + p_off) % wc.NUM_FRAMES) * 7
        if 80 <= my <= 306:
            c.fill_rect(mx, my, 2, 3, N_CYAN if ((f + p_off) % 2 == 0) else N_GOLD)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 3: Area03_Nexus_Hero (8f loop — Open Kinetic Relay Frame, Gyro-Prism Core & Sentinel Drones)
# -----------------------------------------------------------------------------
def _draw_45_prism_deflector(c: wc.WorldCanvas, px: int, py: int, facing_right: bool, lit: bool) -> None:
    """Draw a signature Xevyra 45-degree triangular kinetic prism deflector block."""
    s = 10
    if facing_right:
        pts = [(px, py - s), (px + s, py), (px, py + s)]
        hyp = ((px, py - s), (px + s, py), (px, py + s))
    else:
        pts = [(px, py - s), (px - s, py), (px, py + s)]
        hyp = ((px, py - s), (px - s, py), (px, py + s))
    c.fill_poly(pts, N_MID)
    # Armored back spine & reflective beveled face
    c.vline(px, py - s, py + s, N_DARK)
    c.line(hyp[0][0], hyp[0][1], hyp[1][0], hyp[1][1], N_SILVER if lit else N_CYAN, 2)
    c.line(hyp[1][0], hyp[1][1], hyp[2][0], hyp[2][1], N_CYAN if lit else N_TEAL, 2)
    # Glowing gold vector emitter node at prism apex
    c.fill_rect(hyp[1][0] - 1, hyp[1][1] - 1, 3, 3, N_GOLD if lit else N_CYAN)


def _draw_sentinel_drone(c: wc.WorldCanvas, dx: int, dy: int, phase_f: int, facing_inward: int) -> None:
    """Draw an iconic Xevyra Sentinel Drone hovering on its magnetic side patrol rail."""
    # Octagonal armored drone chassis
    pts = [
        (dx - 8, dy - 10), (dx + 8, dy - 10),
        (dx + 12, dy - 5), (dx + 12, dy + 5),
        (dx + 8, dy + 10), (dx - 8, dy + 10),
        (dx - 12, dy + 5), (dx - 12, dy - 5),
    ]
    c.fill_poly(pts, N_DARK)
    c.fill_poly([(dx - 6, dy - 8), (dx + 6, dy - 8), (dx + 9, dy - 4), (dx + 9, dy + 4), (dx + 6, dy + 8), (dx - 6, dy + 8), (dx - 9, dy + 4), (dx - 9, dy - 4)], N_MID)
    c.hline(dx - 7, dx + 7, dy - 9, N_SILVER)
    # Recessed visor slit with glowing pulsing gold/cyan optical scanner eye
    c.fill_rect(dx - 7, dy - 3, 14, 6, N_VOID)
    eye_x = dx + facing_inward * (2 if phase_f % 4 in (0, 1) else 0)
    c.fill_rect(eye_x - 3, dy - 2, 6, 4, N_GOLD if phase_f % 2 == 0 else N_CYAN)
    c.fill_rect(eye_x - 1, dy - 1, 2, 2, N_SILVER)
    # Side magnetic stabilizer wings
    c.fill_rect(dx - 14, dy - 4, 3, 8, N_TEAL)
    c.fill_rect(dx + 12, dy - 4, 3, 8, N_TEAL)
    # Crisp cyan hover-thruster flame below drone
    flame_h = 5 + (phase_f % 3) * 2
    c.fill_rect(dx - 4, dy + 10, 8, 2, N_CYAN)
    c.fill_rect(dx - 2, dy + 12, 4, flame_h, N_CYAN)
    c.fill_rect(dx - 1, dy + 11, 2, max(2, flame_h - 2), N_SILVER)


def build_nexus_hero(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.NEXUS_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES
    cx = 135

    # -------------------------------------------------------------------------
    # A. CONTINUOUS OVERHEAD HEX-GANTRY GIRDER (x=64..206, y=53..69 — ZERO floating parts!)
    # -------------------------------------------------------------------------
    _draw_beveled_plate(c, cx - 71, 61, 142, 8, N_DARK, N_MID, N_DARK)
    c.hline(cx - 70, cx + 69, 62, N_SILVER)
    c.hline(cx - 66, cx + 65, 65, N_TEAL)
    for rx in range(cx - 64, cx - 42, 6):
        c.fill_rect(rx, 64, 3, 2, N_CYAN if ((f + rx) % 4 == 0) else N_VOID)
    for rx in range(cx + 43, cx + 65, 6):
        c.fill_rect(rx, 64, 3, 2, N_CYAN if ((f + rx) % 4 == 0) else N_VOID)
    for side in (-1, 1):
        px = cx + side * 56 - 4
        _draw_beveled_plate(c, px, 53, 8, 10, N_MID, N_SILVER, N_DARK)

    # -------------------------------------------------------------------------
    # B. FLANKING MAGNETIC PATROL RAILS & HOVERING XEVYRA SENTINEL DRONES
    # -------------------------------------------------------------------------
    for side in (-1, 1):
        rail_x = 64 if side == -1 else 206
        # Vertical magnetic guide rail anchored cleanly from overhead gantry (y=68) to deck shoe (y=322)!
        c.fill_rect(rail_x - 3, 68, 6, 254, N_DARK)
        c.vline(rail_x - 3, 68, 321, N_MID)
        c.vline(rail_x, 72, 316, N_TEAL)
        # Pulsing rail guide energy ticks traveling smoothly down the rail
        tick_shift = (f * 4) % 32
        for ty in range(80, 312, 32):
            py = ty + tick_shift
            if 74 <= py <= 312:
                c.fill_rect(rail_x - 1, py, 2, 4, N_CYAN)
        # Top gantry rail clamp & lower floor anchor pad (cleanly above y=334!)
        _draw_beveled_plate(c, rail_x - 8, 60, 16, 14, N_MID, N_SILVER, N_DARK)
        c.fill_rect(rail_x - 4, 65, 8, 4, N_GOLD)
        _draw_beveled_plate(c, rail_x - 12, 304, 24, 20, N_DARK, N_MID, N_DARK, rivet_c=N_SILVER)
        c.fill_rect(rail_x - 6, 310, 12, 4, N_TEAL)
        c.hline(rail_x - 10, rail_x + 10, 324, N_VOID)

        # Animated Patrolling Sentinel Drone gliding opposite phases left vs right!
        drone_y = int(round(234 + 34 * math.sin(phase + (0.0 if side == -1 else math.pi))))
        _draw_sentinel_drone(c, rail_x, drone_y, f + (0 if side == -1 else 4), -side)

    # -------------------------------------------------------------------------
    # C. UPPER VECTOR EMITTER ARRAY & OPEN TWIN-PILLAR RELAY FIELD FRAME
    # -------------------------------------------------------------------------
    # Sleek tapered upper emitter crown (y=58..108)
    _draw_beveled_plate(c, cx - 42, 58, 84, 16, N_DARK, N_MID, N_DARK, rivet_c=N_SILVER)
    c.fill_poly([(cx - 42, 74), (cx + 42, 74), (cx + 30, 96), (cx - 30, 96)], N_MID)
    c.hline(cx - 40, cx + 40, 74, N_SILVER)
    c.fill_rect(cx - 24, 78, 48, 12, N_VOID)
    # Recessed pulsing gold/cyan vector emitter lenses
    for lx in range(cx - 18, cx + 19, 12):
        lit = ((f + lx) % 4) in (0, 1)
        c.fill_rect(lx - 3, 80, 6, 8, N_GOLD if lit else N_CYAN)
        c.fill_rect(lx - 1, 82, 2, 4, N_SILVER)
    # Central downward vector emitter tip
    c.fill_poly([(cx - 12, 96), (cx + 12, 96), (cx + 6, 108), (cx - 6, 108)], N_DARK)
    c.fill_rect(cx - 4, 102, 8, 5, N_GOLD)
    c.fill_rect(cx - 2, 104, 4, 2, N_SILVER)

    # OPEN Twin-Pillar Magnetic Relay Field Frame (x=92..103 & x=167..178, y=96..286)
    # Leaves the center OPEN so the hexagonal portal gate & spinning gyro-prism shine cleanly!
    _draw_beveled_plate(c, cx - 43, 96, 11, 190, N_MID, N_SILVER, N_DARK)
    _draw_beveled_plate(c, cx + 32, 96, 11, 190, N_DARK, N_MID, N_DARK)
    # Vertical glowing teal energy channels embedded in both relay pillars
    c.fill_rect(cx - 39, 104, 3, 174, N_TEAL)
    c.fill_rect(cx + 36, 104, 3, 174, N_TEAL)
    for py_n in range(114, 276, 36):
        lit = ((f + py_n // 36) % 4) in (0, 1)
        c.fill_rect(cx - 39, py_n, 3, 10, N_CYAN if lit else N_TEAL)
        c.fill_rect(cx + 36, py_n, 3, 10, N_CYAN if lit else N_TEAL)

    # 4 Angled 45-degree Prism Deflector Nodes mounted on inner pillar faces!
    # Top pair (y=138), Mid-low pair (y=212) — lasers ricochet cleanly between all 4 & the central Gyro-Prism!
    _draw_45_prism_deflector(c, cx - 32, 138, facing_right=True, lit=(f % 4 in (0, 1)))
    _draw_45_prism_deflector(c, cx + 32, 138, facing_right=False, lit=(f % 4 in (1, 2)))
    _draw_45_prism_deflector(c, cx - 32, 212, facing_right=True, lit=(f % 4 in (2, 3)))
    _draw_45_prism_deflector(c, cx + 32, 212, facing_right=False, lit=(f % 4 in (3, 0)))

    # Subtle dark recessed crossbar bridge across LOCK_BOX (y=226..254) so white LockIcon reads super cleanly!
    _draw_beveled_plate(c, cx - 32, 226, 64, 28, N_DARK, N_MID, N_DARK)
    c.fill_rect(cx - 22, 230, 44, 20, N_VOID)
    c.hline(cx - 16, cx + 16, 236, N_TEAL)
    c.hline(cx - 16, cx + 16, 243, N_TEAL)

    # -------------------------------------------------------------------------
    # D. SUSPENDED COUNTER-ROTATING KINETIC GYRO-PRISM CORE (Centered at (135, 175))
    # -------------------------------------------------------------------------
    gy_c = 175 + int(round(2.5 * math.sin(phase)))
    # Outer rotating octagonal cyan/teal gyro ring (breathing ellipse simulates smooth 3D spin!)
    rx_out = int(round(22 + 3 * math.cos(phase * 2.0)))
    ry_out = 22
    for deg in range(0, 360, 6):
        rad = math.radians(deg)
        ox = int(round(cx + rx_out * math.cos(rad)))
        oy = int(round(gy_c + ry_out * math.sin(rad)))
        col = N_CYAN if ((deg + f * 45) % 90 < 45) else N_TEAL
        c.fill_rect(ox - 1, oy - 1, 2, 2, col)
    # 4 orbiting gold vector nodes around the gyro ring
    for ni in range(4):
        ang = phase + ni * (math.pi / 2.0)
        nx = int(round(cx + rx_out * math.cos(ang)))
        ny = int(round(gy_c + ry_out * math.sin(ang)))
        c.fill_rect(nx - 2, ny - 2, 4, 4, N_GOLD)
        c.fill_rect(nx - 1, ny - 1, 2, 2, N_SILVER)

    # Inner blazing gold/silver diamond kinetic core
    in_r = 11 + (1 if f % 2 == 0 else 0)
    c.fill_poly([(cx, gy_c - in_r), (cx + in_r, gy_c), (cx, gy_c + in_r), (cx - in_r, gy_c)], N_VOID)
    c.fill_poly([(cx, gy_c - in_r + 2), (cx + in_r - 2, gy_c), (cx, gy_c + in_r - 2), (cx - in_r + 2, gy_c)], N_GOLD)
    c.fill_poly([(cx, gy_c - 6), (cx + 6, gy_c), (cx, gy_c + 6), (cx - 6, gy_c)], N_SILVER)
    c.fill_rect(cx - 2, gy_c - 2, 4, 4, N_CYAN if f % 2 == 0 else N_GOLD)

    # -------------------------------------------------------------------------
    # E. LOWER KINETIC VECTOR LAUNCHER BASE (y=282..334 — cleanly ABOVE LABEL_BAND y=336!)
    # -------------------------------------------------------------------------
    # Angled diagonal energy stabilizers tying twin relay pillars to launcher deck
    c.fill_poly([(cx - 43, 266), (cx - 35, 266), (cx - 50, 296), (cx - 56, 296)], N_MID)
    c.line(cx - 43, 266, cx - 56, 296, N_SILVER, 1)
    c.fill_poly([(cx + 35, 266), (cx + 43, 266), (cx + 56, 296), (cx + 50, 296)], N_DARK)
    c.line(cx + 35, 266, cx + 50, 296, N_MID, 1)

    _draw_beveled_plate(c, cx - 38, 282, 76, 12, N_MID, N_SILVER, N_DARK)
    _draw_beveled_plate(c, cx - 48, 294, 96, 16, N_DARK, N_MID, N_DARK, rivet_c=N_SILVER)
    _draw_beveled_plate(c, cx - 56, 310, 112, 16, N_DARK, N_TEAL, N_DARK, rivet_c=N_MID)
    # Tapered bottom launcher deck plate & floor contact shadow at y=334
    c.fill_poly([(cx - 56, 326), (cx + 56, 326), (cx + 46, 333), (cx - 46, 333)], N_DARK)
    c.hline(cx - 54, cx + 54, 326, N_MID)
    c.hline(cx - 48, cx + 48, 334, N_VOID)

    # Animated marching cyan/gold kinetic launcher directional chevrons across pedestal!
    c.fill_rect(cx - 34, 298, 68, 9, N_VOID)
    chev_phase = f % 4
    for ci in range(3):
        lx = cx - 26 + ci * 8 + chev_phase
        rx = cx + 26 - ci * 8 - chev_phase
        _draw_chevron_right(c, lx, 302, 3, N_GOLD if ci == 2 else N_CYAN)
        _draw_chevron_left(c, rx, 302, 3, N_GOLD if ci == 2 else N_CYAN)
    # Center glowing vector lock bar
    c.fill_rect(cx - 4, 299, 8, 7, N_GOLD if f % 2 == 0 else N_CYAN)
    c.fill_rect(cx - 2, 301, 4, 3, N_SILVER)

    # Lower teal energy vent slits
    c.fill_rect(cx - 32, 314, 64, 8, N_VOID)
    for vx in range(cx - 28, cx + 28, 8):
        c.fill_rect(vx, 316, 5, 4, N_CYAN if ((f + vx // 8) % 2 == 0) else N_TEAL)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 4: Area03_Nexus_FX_Front (8f loop — Ricocheting 45-Deg Vector Lasers & Speed Chevrons)
# -----------------------------------------------------------------------------
def build_nexus_fx_front(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.NEXUS_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    cx = 135
    gy_c = 175 + int(round(2.5 * math.sin((2.0 * math.pi * f) / wc.NUM_FRAMES)))

    # 1. Ricocheting 45-Degree Gold/Silver Vector Laser Sequence cycling through all 4 Prism Deflectors!
    # All beam paths stay strictly in y=106..214 (cleanly ABOVE LOCK_BOX y=224..256 & LABEL_BAND!)
    p_tl = (cx - 22, 138)
    p_tr = (cx + 22, 138)
    p_bl = (cx - 22, 212)
    p_br = (cx + 22, 212)
    p_top = (cx, 108)
    p_core = (cx, gy_c)

    # Active primary ricochet leg rotates cleanly around the prism circuit across Frames 0..7!
    segments = [
        (p_top, p_tl),
        (p_tl, p_core),
        (p_core, p_tr),
        (p_tr, p_br),
        (p_br, p_core),
        (p_core, p_bl),
        (p_bl, p_tl),
        (p_tl, p_tr),
    ]
    # Draw current active blazing gold/silver beam + trailing cyan echo leg for continuous kinetic motion!
    a0, a1 = segments[f]
    b0, b1 = segments[(f - 1) % 8]
    c0, c1 = segments[(f + 1) % 8]

    # Leading dashed cyan target-lock beam
    c.line_dashed(c0[0], c0[1], c1[0], c1[1], N_CYAN, dash=4, gap=3, phase=f)
    # Trailing fading cyan/teal energy beam
    c.line(b0[0], b0[1], b1[0], b1[1], N_CYAN, 2)
    # Primary active blazing gold + white-hot silver core laser!
    c.line(a0[0], a0[1], a1[0], a1[1], N_GOLD, 3)
    c.line(a0[0], a0[1], a1[0], a1[1], N_SILVER, 1)

    # Crisp deflection spark star-flares at active bounce vertices!
    c.draw_star_glint(a0[0], a0[1], 3, N_SILVER, N_GOLD)
    c.draw_star_glint(a1[0], a1[1], 4, N_SILVER, N_CYAN)

    # 2. Streaking High-Speed Kinetic Data Chevrons drifting flanking the twin patrol lanes
    streaks = [
        (78, 272, 0), (192, 268, 4), (86, 174, 2), (184, 178, 6),
        (74, 132, 5), (196, 136, 1), (106, 118, 3), (164, 120, 7),
    ]
    for sx, sy_base, p_off in streaks:
        sy = sy_base - ((f + p_off) % wc.NUM_FRAMES) * 7
        if 84 <= sy <= 306:
            c.fill_rect(sx, sy, 2, 4, N_CYAN if ((f + p_off) % 2 == 0) else N_GOLD)
            c.pset(sx, sy, N_SILVER)

    # Guarantee zero N_SILVER inside LOCK_BOX (121..149, 224..256)
    lx0, ly0, lx1, ly1 = wc.LOCK_BOX
    lock_sub = c.data[ly0 : ly1 + 1, lx0 : lx1 + 1]
    lock_sub[lock_sub == N_SILVER] = -1
    c.data[ly0 : ly1 + 1, lx0 : lx1 + 1] = lock_sub

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 5: Area03_Nexus_ForeArch (1f static — Sleek Vector Relay Gate Bulkhead Bezel)
# -----------------------------------------------------------------------------
def build_nexus_forearch() -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.NEXUS_PALETTE_7, fill=-1)
    x0, y0, x1, y1 = wc.VIEWPORT_OUTER  # (12, 40, 257, 438)

    bezel = _MASK_OUTER & ~_MASK_INNER
    c.data[bezel] = N_MID

    # Crisp directional lineless outer bevels (ZERO N_VOID on outer perimeter!)
    outer_rim = _MASK_OUTER & ~wc.make_chamfered_mask(inset=2)
    yy, xx = np.indices((wc.CANVAS_H, wc.CANVAS_W))
    lit_outer = outer_rim & ((xx <= 135) | (yy <= 210))
    c.data[lit_outer] = N_SILVER
    c.data[outer_rim & ~lit_outer] = N_DARK

    outer_1px = _MASK_OUTER & ~wc.make_chamfered_mask(inset=1)
    c.data[outer_1px & ((xx >= x1 - 3) | (yy >= y1 - 3)) & ~((yy <= y0 + 44) | (xx <= x0 + 3))] = N_DARK

    # Recessed teal energy trim strip running cleanly inside the mid-bezel!
    teal_channel = wc.make_chamfered_mask(inset=5) & ~wc.make_chamfered_mask(inset=8)
    c.data[teal_channel] = N_TEAL

    # Recessed inner bulkhead lip facing chamber light
    inner_lip = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 3) & ~_MASK_INNER
    c.data[inner_lip] = N_DARK
    c.data[inner_lip & ((yy >= y1 - wc.BEZEL_THICKNESS - 2) | (xx >= x1 - wc.BEZEL_THICKNESS - 2))] = N_MID
    inner_1px = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 1) & ~_MASK_INNER
    c.data[inner_1px & ((yy <= y0 + wc.BEZEL_THICKNESS + 2) | (xx <= x0 + wc.BEZEL_THICKNESS + 2))] = N_VOID

    # Sleek precision panel cuts & glowing cyan/gold vector lock markers along jambs
    for py in range(y0 + 38, y1 - 38, 38):
        c.hline(x0 + 3, x0 + 11, py, N_VOID)
        c.hline(x0 + 3, x0 + 11, py + 1, N_SILVER)
        c.hline(x1 - 11, x1 - 3, py, N_VOID)
        c.hline(x1 - 11, x1 - 3, py + 1, N_MID)

    # Glowing vertical vector-relay cyan & gold status strips embedded cleanly inside side jambs
    for idx, sy in enumerate((92, 168, 244, 326)):
        col = N_GOLD if idx in (1, 2) else N_CYAN
        c.fill_rect(x0 + 5, sy, 4, 16, N_VOID)
        c.fill_rect(x0 + 6, sy + 2, 2, 12, col)
        c.fill_rect(x1 - 8, sy, 4, 16, N_VOID)
        c.fill_rect(x1 - 7, sy + 2, 2, 12, col)

    # Crisp Gold & Cyan Corner Vector Clamp Chevrons on top & bottom shoulders
    for bx in (x0 + 28, x1 - 46):
        c.fill_rect(bx, y0 + 4, 18, 6, N_DARK)
        c.fill_rect(bx + 2, y0 + 5, 6, 4, N_CYAN)
        c.fill_rect(bx + 10, y0 + 5, 6, 4, N_GOLD)
        c.fill_rect(bx, y1 - 9, 18, 6, N_DARK)
        c.fill_rect(bx + 2, y1 - 8, 6, 4, N_CYAN)
        c.fill_rect(bx + 10, y1 - 8, 6, 4, N_GOLD)

    # Top Precision Relay Sensor Header Cowling (y=42..58)
    _draw_beveled_plate(c, 90, y0 + 2, 90, 16, N_MID, N_SILVER, N_DARK, rivet_c=N_DARK)
    c.fill_rect(104, y0 + 6, 62, 7, N_VOID)
    for hx in range(114, 156, 6):
        c.fill_rect(hx, y0 + 7, 3, 5, N_TEAL)
    c.fill_rect(106, y0 + 8, 6, 3, N_CYAN)
    c.fill_rect(131, y0 + 8, 8, 3, N_GOLD)
    c.fill_rect(158, y0 + 8, 6, 3, N_CYAN)

    # Bottom Sleek Threshold Bumper (y=423..436 — cleanly below LABEL_BAND!)
    _draw_beveled_plate(c, 92, y1 - 15, 86, 13, N_DARK, N_MID, N_DARK, rivet_c=N_SILVER)
    c.fill_rect(108, y1 - 11, 54, 5, N_VOID)
    c.fill_rect(114, y1 - 10, 12, 3, N_TEAL)
    c.fill_rect(130, y1 - 10, 10, 3, N_CYAN)
    c.fill_rect(144, y1 - 10, 12, 3, N_TEAL)

    # Sleek Fiber-Optic Conduit Loops draped cleanly across Upper Corners
    c.draw_catenary(44, 53, 25, 108, 8, N_DARK, thickness=3, highlight_color=N_TEAL)
    c.draw_catenary(56, 53, 25, 86, 6, N_CYAN, thickness=1, highlight_color=N_SILVER)
    _draw_beveled_plate(c, 40, 50, 20, 6, N_MID, N_SILVER, N_DARK)

    c.draw_catenary(208, 53, 244, 104, 8, N_DARK, thickness=3, highlight_color=N_TEAL)
    c.draw_catenary(198, 53, 244, 82, 6, N_GOLD, thickness=1, highlight_color=N_SILVER)
    _draw_beveled_plate(c, 206, 50, 20, 6, N_MID, N_SILVER, N_DARK)

    c.apply_mask(_MASK_OUTER)
    c.data[outer_1px & (c.data == N_VOID)] = N_DARK
    return c


def build_area03_nexus_assets(
    out_root: Path = wc.ROOT_DIR / "area03_nexus",
    master_only: bool = False,
    raw_concept_path: Path = RAW_NEXUS_CONCEPT,
) -> Dict[str, Path]:
    """Generate Pixelsmith scene.json, visual_plan.json & frames for all 5 Area 3 NEXUS layers."""
    n_anim = 1 if master_only else wc.NUM_FRAMES
    layer_specs = [
        (
            "backwall",
            "Area03_Nexus_BackWall",
            "nexus_backwall",
            "Area03 Nexus BackWall",
            "background",
            "metal",
            1,
            lambda _i: build_nexus_backwall(raw_concept_path),
            "3D-to-pixel 1-point perspective Vector Relay Hall with angled prism deflectors, teal energy gates, massive hexagonal portal gate, and calm dark kinetic track floor (inset=7 bleed)",
            "Static hyper-detailed vector relay hall sliding +-6px masklessly behind ForeArch",
        ),
        (
            "fx_back",
            "Area03_Nexus_FX_Back",
            "nexus_fx_back",
            "Area03 Nexus FX Back",
            "fx",
            "emissive",
            n_anim,
            build_nexus_fx_back,
            "Ultra-sparse perforated ascending cyan vector chevrons, 45-deg guide grid ticks & gold wall-prism pulses (<= 18% cov, 0 dark blobs)",
            "Seamless 8-frame ascending relay chevrons and diagonal vector grid shimmer",
        ),
        (
            "hero",
            "Area03_Nexus_Hero",
            "nexus_hero",
            "Area03 Nexus Hero",
            "architecture",
            "metal",
            n_anim,
            build_nexus_hero,
            "Open twin-pillar magnetic relay frame with 4 angled 45-deg prism deflectors, suspended counter-rotating Gyro-Prism Core, continuous ceiling gantry, launcher deck & twin patrolling Sentinel Drones",
            "Seamless 8-frame orbiting Gyro-Prism Core, patrolling Sentinel Drones on magnetic side rails & marching launcher chevrons",
        ),
        (
            "fx_front",
            "Area03_Nexus_FX_Front",
            "nexus_fx_front",
            "Area03 Nexus FX Front",
            "fx",
            "emissive",
            n_anim,
            build_nexus_fx_front,
            "Ricocheting 45-deg gold/silver vector laser beams bouncing between prism deflectors & central gyro-core plus streaking speed chevrons (0 silver in LOCK_BOX)",
            "Seamless 8-frame sequential laser ricochet circuit & upward kinetic streaks",
        ),
        (
            "forearch",
            "Area03_Nexus_ForeArch",
            "nexus_forearch",
            "Area03 Nexus ForeArch",
            "foreground",
            "metal",
            1,
            lambda _i: build_nexus_forearch(),
            "Sleek Vector Relay Gate chamfered bulkhead bezel (x=12..257 y=40..438, uniform >= 14px thickness) with deep teal channels, cyan/gold lock clamps & fiber-optic loops",
            "Static foreground relay bulkhead framing +-6px interior parallax without UI.Mask",
        ),
    ]

    dirs: Dict[str, Path] = {}
    for folder, slug, lid, lname, role, surf, n_frames, fn, sil_notes, mot_notes in layer_specs:
        asset_dir = out_root / folder
        frames_dir = asset_dir / "frames"
        if frames_dir.exists():
            for old in frames_dir.glob("f*.pgrid"):
                old.unlink()
        for fi in range(n_frames):
            canvas = fn(fi)
            canvas.save_pgrid(frames_dir / f"f{fi:02d}.pgrid")
            if fi == 0:
                canvas.save_png(asset_dir / "master_f0.png", scale=1)

        wc.write_world_visual_plan(
            asset_dir=asset_dir,
            slug=slug,
            palette_hex=wc.NEXUS_PALETTE_7,
            role=f"world_area_nexus_{folder}",
            layer_id=lid,
            animated=n_frames > 1,
            silhouette_notes=sil_notes,
            motion_notes=mot_notes,
            surface_class=surf,
            wrap_x=False,
        )
        wc.write_world_scene(
            asset_dir=asset_dir,
            slug=slug,
            palette_hex=wc.NEXUS_PALETTE_7,
            layer_id=lid,
            layer_name=lname,
            semantic_role=role,
            material_id=f"{lid}_mat",
            num_frames=n_frames,
        )
        dirs[folder] = asset_dir
    return dirs


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--master-only", action="store_true")
    args = ap.parse_args()
    built = build_area03_nexus_assets(master_only=args.master_only)
    for k, d in built.items():
        print(f"Built {k}: {d}")


if __name__ == "__main__":
    main()
