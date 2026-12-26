"""Build v2 Area 1: LAB (Calibration Chamber Interior — 5 Separated Layers, 270x480).

Selective Hybrid (Approach A) + High-Density Architectural Procedural:
  1. Area01_Lab_BackWall (1f static): 3D/concept interior room shell locked strictly to LAB_PALETTE_7,
     despeckled, calm dark floor across LABEL_BAND (y=336..407), clipped to inset=7 chamfer mask.
  2. Area01_Lab_FX_Back (8f loop): Ultra-sparse perforated animated cyan filaments, rising vapor motes
     & wall-conduit pulses (<= 18% interior coverage, zero dark blobs erasing BackWall on Normal UI.Image).
  3. Area01_Lab_Hero (8f loop): High-density central calibration stasis core, animated holographic
     wireframe prism, flanking telemetry consoles, mini specimen pods & ceiling robotic scanner arms.
  4. Area01_Lab_FX_Front (8f loop): Horizontal laser calibration scan emitted by robotic arms,
     floating data packets, amber lock-ticks & electrical ceiling cable sparks (skips LOCK_BOX & LABEL_BAND).
  5. Area01_Lab_ForeArch (1f static): Heavy weathered lineless chamfered bulkhead doorway bezel
     (x=12..257, y=40..438, uniform >= 14px perpendicular thickness) + hanging catenary cables.
"""
from __future__ import annotations

import argparse
import math
from pathlib import Path
from typing import Dict, Tuple

import numpy as np
from PIL import Image

import world_common as wc

C_VOID = wc.C_VOID
C_DARK = wc.C_DARK
C_MID = wc.C_MID
C_LIGHT = wc.C_LIGHT
C_SILVER = wc.C_SILVER
C_CYAN = wc.C_CYAN
C_AMBER = wc.C_AMBER

RAW_BACKWALL_CONCEPT = wc.ROOT_DIR / "area01_lab" / "raw_concept" / "lab_backwall_raw.png"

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


def _draw_hazard_stripe(c: wc.WorldCanvas, x: int, y: int, w: int, h: int, dark_c: int = C_DARK) -> None:
    for dy in range(h):
        for dx in range(w):
            stripe = ((dx + dy) // 3) % 2 == 0
            c.pset(x + dx, y + dy, C_AMBER if stripe else dark_c)


# -----------------------------------------------------------------------------
# LAYER 1: Area01_Lab_BackWall (Selective Hybrid, 1f static)
# -----------------------------------------------------------------------------
def build_lab_backwall(raw_concept_path: Path = RAW_BACKWALL_CONCEPT) -> wc.WorldCanvas:
    if not raw_concept_path.exists():
        raise FileNotFoundError(f"Missing BackWall raw concept: {raw_concept_path}")
    raw_img = Image.open(raw_concept_path).convert("RGB")
    c = wc.quantize_concept_to_backwall(
        raw_img,
        palette_hex=wc.LAB_PALETTE_7,
        inset=wc.PARALLAX_BLEED,
        despeckle_passes=2,
        calm_label_band=True,
    )
    # Preserve authentic continuous 3D perspective floor grating cleanly inside inset=7 mask
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 2: Area01_Lab_FX_Back (8f loop, sparse perforated <= 18% coverage)
# -----------------------------------------------------------------------------
def build_lab_fx_back(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.LAB_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES

    # 1. Thin rising cyan calibration energy ribbons & perforated aura beams behind the stasis tank
    # Strictly luminous tones (C_CYAN, C_LIGHT, C_SILVER, C_AMBER) — ZERO dark blobs erasing BackWall!
    filament_xs = [86, 91, 96, 101, 169, 174, 179, 184]
    for idx, fx in enumerate(filament_xs):
        speed_px = 10
        y_base = 286 - ((f * speed_px + idx * 21) % 160)
        seg_len = 22 + (idx % 3) * 8
        for k in range(seg_len):
            py = y_base - k
            if 92 <= py <= 294:
                col = C_SILVER if k < 3 else (C_CYAN if k < seg_len - 5 else C_LIGHT)
                c.fill_rect(fx, py, 2 if idx in (1, 2, 5, 6) else 1, 1, col)

        y_base2 = 286 - ((f * speed_px + idx * 21 + 80) % 160)
        for k in range(14):
            py = y_base2 - k
            if 92 <= py <= 294:
                c.pset(fx, py, C_CYAN if k < 10 else C_LIGHT)

    # 2. Perforated cyan calibration field chevron waves expanding gently behind cylinder flanks
    wave_spread = 2 + (f % 4) * 3
    for wy in (132, 168, 204, 240, 272):
        for side in (-1, 1):
            wx0 = 135 + side * (34 + wave_spread)
            for k in range(0, 12, 3):
                c.fill_rect(wx0 + side * k, wy - 1 + (k % 2), 2, 2, C_CYAN if k < 6 else C_LIGHT)

    # 3. Sparse rising 2x2 glowing cyan vapor motes drifting cleanly up the lab chamber depth
    motes = [
        (72, 266, 0), (84, 212, 2), (106, 170, 5), (164, 180, 1),
        (186, 242, 3), (198, 196, 6), (64, 166, 4), (206, 156, 7),
        (114, 118, 2), (156, 122, 6), (78, 134, 1), (192, 128, 5),
        (90, 298, 3), (180, 294, 7), (66, 232, 5), (204, 228, 1),
    ]
    for mx, my_start, p_off in motes:
        dy = ((f + p_off) % wc.NUM_FRAMES) * 7
        my = my_start - dy
        if 76 <= my <= 316:
            bright = ((f + p_off) % 4) in (0, 1)
            c.fill_rect(mx, my, 2, 2, C_CYAN if bright else C_LIGHT)
            if bright:
                c.pset(mx, my, C_SILVER)

    # 4. Synchronized side-wall server rack diagnostic indicator pulses (aligned to receding walls)
    wall_nodes = [
        (36, 118, 0), (38, 148, 2), (40, 182, 4), (42, 216, 6), (44, 248, 1),
        (230, 118, 1), (228, 148, 3), (226, 182, 5), (224, 216, 7), (222, 248, 2),
        (56, 134, 3), (58, 170, 5), (212, 134, 2), (210, 170, 4),
    ]
    for wx, wy, p_off in wall_nodes:
        step = (f + p_off) % wc.NUM_FRAMES
        if step in (0, 1, 2):
            col = C_CYAN if step != 0 else C_SILVER
            c.fill_rect(wx, wy, 5, 2, col)
        elif step == 4:
            c.fill_rect(wx, wy, 4, 2, C_AMBER)

    # 5. Perforated horizontal energy shimmer ticks behind upper stasis manifold
    pulse_w = 18 + int(round(4 * math.sin(phase)))
    for sy in (102, 138, 174, 208):
        for sx in range(135 - pulse_w - 26, 135 - pulse_w, 4):
            c.fill_rect(sx, sy, 2, 1, C_CYAN)
        for sx in range(135 + pulse_w, 135 + pulse_w + 26, 4):
            c.fill_rect(sx, sy, 2, 1, C_CYAN)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 3: Area01_Lab_Hero (8f loop, High-Density Central Stasis Core, Consoles & Robotic Arms)
# -----------------------------------------------------------------------------
def _scanner_arm_target_y(frame_idx: int) -> int:
    phase = (2.0 * math.pi * (frame_idx % wc.NUM_FRAMES)) / wc.NUM_FRAMES
    # Smoothly sweeps upper-middle stasis core y=144..198 (cleanly above LOCK_BOX y=224..256)
    return int(round(170 - 24 * math.cos(phase)))


def build_lab_hero(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.LAB_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES
    cx = 135

    # -------------------------------------------------------------------------
    # A. HEAVY POWER CONDUITS LINKING SIDE CONSOLES -> CENTRAL PEDESTAL
    # -------------------------------------------------------------------------
    c.draw_catenary(74, 306, 102, 314, 7, C_DARK, thickness=3, highlight_color=C_MID)
    c.draw_catenary(76, 313, 100, 322, 5, C_MID, thickness=2, highlight_color=C_LIGHT)
    c.draw_catenary(196, 306, 168, 314, 7, C_DARK, thickness=3, highlight_color=C_MID)
    c.draw_catenary(194, 313, 170, 322, 5, C_MID, thickness=2, highlight_color=C_LIGHT)

    # -------------------------------------------------------------------------
    # B. FLANKING LAB CONSOLES & MINI SPECIMEN PODS (Left x=48..94, Right x=176..222)
    # -------------------------------------------------------------------------
    for side in (-1, 1):
        # Desk base coordinates
        dx0 = 50 if side == -1 else 178
        dw = 42
        dy0 = 266
        dh = 56

        # Mini specimen cylinder mounted behind outer console wing (y=218..268)
        pod_x = 54 if side == -1 else 202
        # Lower & upper metal caps
        _draw_beveled_plate(c, pod_x, 218, 14, 6, C_MID, C_LIGHT, C_DARK)
        _draw_beveled_plate(c, pod_x, 260, 14, 6, C_MID, C_LIGHT, C_DARK)
        # Glass interior
        c.fill_rect(pod_x + 2, 224, 10, 36, C_VOID)
        c.fill_rect(pod_x + 4, 228, 6, 28, C_DARK)
        # Glowing cyan fluid level + rising calibration bubbles
        fluid_h = 22 + int(round(2 * math.sin(phase + side)))
        c.fill_rect(pod_x + 4, 258 - fluid_h, 6, fluid_h, C_CYAN)
        c.vline(pod_x + 5, 226, 256, C_SILVER)  # crisp glass specular highlight
        # Rising bubble inside specimen pod
        bub_y = 254 - ((f * 4 + (0 if side == -1 else 12)) % 24)
        c.fill_rect(pod_x + 7, bub_y, 2, 2, C_SILVER)
        # Side clamping bars
        c.vline(pod_x + 1, 224, 259, C_LIGHT if side == -1 else C_MID)
        c.vline(pod_x + 12, 224, 259, C_DARK)

        # Angled laboratory diagnostic workbench body
        _draw_beveled_plate(c, dx0, dy0 + 18, dw, dh - 18, C_DARK, C_MID, C_DARK, rivet_c=C_MID)
        # Stepped steel leg & foot pads (cleanly above y=334!)
        _draw_beveled_plate(c, dx0 + 3, dy0 + 44, 12, 12, C_MID, C_LIGHT, C_DARK)
        _draw_beveled_plate(c, dx0 + dw - 15, dy0 + 44, 12, 12, C_MID, C_LIGHT, C_DARK)
        # Recessed front access vent panel on desk chassis
        c.fill_rect(dx0 + 8, dy0 + 26, dw - 16, 14, C_VOID)
        for vy in range(dy0 + 28, dy0 + 39, 3):
            c.hline(dx0 + 10, dx0 + dw - 11, vy, C_MID)
        # Slanted monitor bezel & keyboard deck
        _draw_beveled_plate(c, dx0 + 2, dy0, dw - 4, 20, C_MID, C_LIGHT, C_DARK)
        c.hline(dx0 + 3, dx0 + dw - 4, dy0, C_SILVER)
        # Recessed glowing telemetry screen
        scr_x, scr_y, scr_w, scr_h = dx0 + 5, dy0 + 3, dw - 10, 12
        c.fill_rect(scr_x, scr_y, scr_w, scr_h, C_VOID)
        # Animated scrolling cyan telemetry bar-graph & waveform across Frames 0..7
        for col_i in range(0, scr_w - 2, 3):
            bar_v = int(round(4.5 + 3.5 * math.sin(phase + col_i * 0.55 + side)))
            bar_v = max(2, min(scr_h - 2, bar_v))
            c.fill_rect(scr_x + 1 + col_i, scr_y + scr_h - 1 - bar_v, 2, bar_v, C_CYAN)
            if bar_v >= scr_h - 3:
                c.fill_rect(scr_x + 1 + col_i, scr_y + scr_h - 1 - bar_v, 2, 1, C_SILVER)
        # Sequentially blinking amber/cyan status LEDs on desk lip
        for li in range(4):
            lx = dx0 + 6 + li * 7
            active = ((f + li + (0 if side == -1 else 2)) % 4) == 0
            c.fill_rect(lx, dy0 + 16, 3, 2, C_AMBER if active else C_DARK)

    # -------------------------------------------------------------------------
    # C. OVERHEAD CEILING COUPLER & CENTRAL CONTAINMENT STASIS CYLINDER
    # -------------------------------------------------------------------------
    # 1. Upper Ceiling Gantry Coupler Manifold (y=60..112)
    _draw_beveled_plate(c, cx - 38, 60, 76, 16, C_DARK, C_MID, C_DARK, rivet_c=C_LIGHT)
    _draw_beveled_plate(c, cx - 30, 74, 60, 20, C_MID, C_LIGHT, C_DARK, rivet_c=C_DARK)
    # Recessed cooling fins on ceiling coupler
    for fx in range(cx - 24, cx + 24, 6):
        c.fill_rect(fx, 78, 3, 12, C_VOID)
        c.vline(fx + 3, 78, 89, C_LIGHT)
    # Twin upper hydraulic stabilizer clamps + amber clamp indicators
    for side in (-1, 1):
        hx = cx + side * 34 - 5
        _draw_beveled_plate(c, hx, 70, 10, 32, C_MID, C_LIGHT, C_DARK)
        c.fill_rect(hx + 3, 76, 4, 18, C_LIGHT if side == -1 else C_DARK)
        c.fill_rect(hx + 2, 95, 6, 3, C_AMBER)

    # Heavy Upper Containment Collar Ring (y=96..118, x=98..172)
    _draw_beveled_plate(c, cx - 36, 96, 72, 12, C_MID, C_SILVER, C_DARK, rivet_c=C_DARK)
    _draw_beveled_plate(c, cx - 31, 108, 62, 10, C_DARK, C_LIGHT, C_DARK)
    # Cyan collar charge segments pulsing sequentially
    for seg_i in range(5):
        sx = cx - 24 + seg_i * 10
        lit = ((f + seg_i) % 4) in (0, 1)
        c.fill_rect(sx, 111, 7, 4, C_CYAN if lit else C_VOID)
        if lit and ((f + seg_i) % 4 == 0):
            c.hline(sx + 1, sx + 5, 111, C_SILVER)

    # Heavy Tiered Floor Pedestal Base (y=282..333, with angled hydraulic diagonal struts & floor contact shadow!)
    # Diagonal heavy steel buttress struts bracing stasis pillars down onto outer pedestal wings
    c.fill_poly([(cx - 32, 260), (cx - 26, 260), (cx - 42, 294), (cx - 48, 294)], C_MID)
    c.line(cx - 32, 260, cx - 48, 294, C_LIGHT, 1)
    c.fill_poly([(cx + 26, 260), (cx + 32, 260), (cx + 48, 294), (cx + 42, 294)], C_DARK)
    c.line(cx + 26, 260, cx + 42, 294, C_MID, 1)

    _draw_beveled_plate(c, cx - 32, 282, 64, 12, C_MID, C_SILVER, C_DARK)
    _draw_beveled_plate(c, cx - 42, 294, 84, 16, C_MID, C_LIGHT, C_DARK, rivet_c=C_DARK)
    _draw_beveled_plate(c, cx - 50, 310, 100, 16, C_DARK, C_MID, C_DARK, rivet_c=C_LIGHT)
    # Tapered bottom base plate & crisp contact shadow band planting Hero firmly onto the 3D catwalk deck!
    c.fill_poly([(cx - 50, 326), (cx + 50, 326), (cx + 42, 333), (cx - 42, 333)], C_DARK)
    c.hline(cx - 48, cx + 48, 326, C_MID)
    c.hline(cx - 44, cx + 44, 334, C_VOID)
    c.hline(52, 92, 323, C_VOID)
    c.hline(178, 218, 323, C_VOID)
    # Industrial amber hazard bumpers flanking pedestal wings
    _draw_hazard_stripe(c, cx - 46, 313, 14, 8, C_DARK)
    _draw_hazard_stripe(c, cx + 33, 313, 14, 8, C_DARK)
    # Recessed pulsing cyan cooling core vent in center of pedestal
    c.fill_rect(cx - 22, 298, 44, 10, C_VOID)
    for vx in range(cx - 18, cx + 18, 6):
        c.fill_rect(vx, 300, 4, 6, C_CYAN if ((f + vx) % 2 == 0) else C_LIGHT)
    c.fill_rect(cx - 26, 314, 52, 8, C_VOID)
    for vx in range(cx - 22, cx + 22, 8):
        c.fill_rect(vx, 316, 5, 4, C_MID)
        c.hline(vx, vx + 4, 316, C_CYAN if ((f // 2) % 2 == 0) else C_LIGHT)

    # 3. Tall Glass Containment Stasis Chamber (y=118..282, x=106..164)
    # Deep recessed tank interior
    c.fill_rect(cx - 26, 118, 52, 164, C_VOID)
    # Dark interior vertical structural shadow bands giving cylindrical curvature
    c.fill_rect(cx - 22, 118, 44, 164, C_DARK)
    c.fill_rect(cx - 17, 118, 34, 164, C_VOID)

    # Central glowing cyan stasis energy column with animated rising calibration wave rings!
    col_hw = 10 + (1 if f in (1, 2, 5, 6) else 0)
    c.fill_rect(cx - col_hw, 120, col_hw * 2, 160, C_DARK)
    c.fill_rect(cx - col_hw + 3, 120, (col_hw - 3) * 2, 160, C_CYAN)
    # Bright vertical core filament inside cyan beam
    core_w = 4 if f % 2 == 0 else 6
    c.fill_rect(cx - core_w // 2, 120, core_w, 160, C_SILVER)
    # Break core softly in LOCK_BOX (y=224..256) with darker cyan containment collar so white LockIcon reads super cleanly!
    c.fill_rect(cx - 16, 224, 32, 32, C_DARK)
    c.fill_rect(cx - 10, 226, 20, 28, C_VOID)
    c.fill_rect(cx - 6, 226, 12, 28, C_CYAN)

    # Rising horizontal energy calibration wave rings gliding seamlessly upward across 8 frames
    ring_period = 24
    ring_shift = (f * 3) % ring_period  # 8 * 3 = 24 -> exact seamless closed loop!
    for ry in range(122, 278):
        if (ry + ring_shift) % ring_period in (0, 1):
            # Keep LOCK_BOX band slightly calmer
            in_lock = 224 <= ry <= 256
            r_col = C_CYAN if in_lock else C_SILVER
            c.hline(cx - 20, cx + 20, ry, C_CYAN)
            if not in_lock:
                c.hline(cx - 14, cx + 14, ry, r_col)

    # 4. Suspended Holographic Polyhedral Calibration Core inside Upper-Mid Tank (y=146..210)
    bob_y = int(round(3.0 * math.sin(phase)))
    py_c = 178 + bob_y
    # Outer rotating crystal diamond hull (subtle width breathing simulates 3D Y-axis rotation!)
    rot_w = int(round(14 + 3 * math.cos(phase * 2.0)))
    inner_w = max(4, int(round(6 + 5 * abs(math.sin(phase)))))
    diamond_pts = [(cx, py_c - 24), (cx + rot_w, py_c), (cx, py_c + 24), (cx - rot_w, py_c)]
    c.fill_poly(diamond_pts, C_VOID)
    c.fill_poly([(cx, py_c - 20), (cx + rot_w - 2, py_c), (cx, py_c + 20), (cx - rot_w + 2, py_c)], C_CYAN)
    # Lit top-left & bright inner wireframe crystal facets
    c.fill_poly([(cx, py_c - 20), (cx - rot_w + 2, py_c), (cx - inner_w, py_c)], C_SILVER)
    c.fill_poly([(cx, py_c - 20), (cx + inner_w, py_c), (cx, py_c + 20), (cx - inner_w, py_c)], C_SILVER if f % 4 in (0, 1) else C_CYAN)
    c.fill_poly([(cx, py_c - 10), (cx + max(2, inner_w - 2), py_c), (cx, py_c + 10), (cx - max(2, inner_w - 2), py_c)], C_VOID)
    c.fill_rect(cx - 2, py_c - 3, 4, 6, C_SILVER)
    # Rotating equator & vertical wireframe meridians
    c.hline(cx - rot_w + 2, cx + rot_w - 2, py_c, C_SILVER)
    c.line(cx, py_c - 22, cx + inner_w, py_c, C_SILVER, 1)
    c.line(cx + inner_w, py_c, cx, py_c + 22, C_LIGHT, 1)

    # 5. External Armored Containment Struts, Horizontal Steel Ribs & Glass Specular Streaks
    # Horizontal segmented armored clamping bands around cylinder (y=142, 214, 258)
    for band_y in (142, 214, 258):
        c.fill_rect(cx - 29, band_y, 58, 5, C_MID)
        c.hline(cx - 29, cx + 28, band_y, C_LIGHT)
        c.hline(cx - 29, cx + 28, band_y + 4, C_DARK)
        # Small cyan tension node in center of clamp band
        c.fill_rect(cx - 5, band_y + 1, 10, 3, C_DARK)
        c.fill_rect(cx - 3, band_y + 2, 6, 1, C_CYAN)

    # Heavy left & right vertical armored containment pillars framing glass cylinder
    # Left pillar (lit from top-left)
    _draw_beveled_plate(c, cx - 32, 116, 8, 168, C_MID, C_SILVER, C_DARK)
    # Right pillar (shaded side)
    _draw_beveled_plate(c, cx + 24, 116, 8, 168, C_DARK, C_LIGHT, C_DARK)
    # Bolted clamps along vertical pillars every 28px (2x2 bolts for zero T3 orphan-pixel warnings!)
    for cy_b in range(126, 276, 28):
        _draw_beveled_plate(c, cx - 34, cy_b, 10, 8, C_LIGHT, C_SILVER, C_DARK)
        _draw_beveled_plate(c, cx + 24, cy_b, 10, 8, C_MID, C_LIGHT, C_DARK)
        c.fill_rect(cx - 32, cy_b + 3, 2, 2, C_DARK)
        c.fill_rect(cx + 29, cy_b + 3, 2, 2, C_DARK)

    # Crisp curved glass specular reflection streaks on left & right cylinder walls
    for gy0, gy1 in [(122, 138), (150, 206), (266, 278)]:
        c.vline(cx - 21, gy0, gy1, C_SILVER)
        c.vline(cx - 20, gy0 + 2, gy1 - 2, C_LIGHT)
        c.vline(cx + 20, gy0 + 4, gy1 - 2, C_LIGHT)

    # -------------------------------------------------------------------------
    # D. OVERHEAD GANTRY RAIL BEAM & ARTICULATED ROBOTIC SCANNER ARMS (Synchronized 8-Frame Sweep!)
    # -------------------------------------------------------------------------
    # Continuous horizontal steel gantry crossbeam anchoring both scanner sleds directly into central coupler
    _draw_beveled_plate(c, cx - 71, 61, 142, 8, C_DARK, C_MID, C_DARK)
    c.hline(cx - 70, cx + 69, 62, C_LIGHT)
    c.hline(cx - 68, cx + 67, 65, C_MID)
    # Recessed rail track slot & bolts along gantry wings
    for rx in range(cx - 64, cx - 40, 6):
        c.fill_rect(rx, 64, 3, 2, C_VOID)
    for rx in range(cx + 41, cx + 65, 6):
        c.fill_rect(rx, 64, 3, 2, C_VOID)
    # Short vertical mounting struts tucking upward into ForeArch's top bulkhead header (y=53..62)
    for side in (-1, 1):
        px = cx + side * 56 - 4
        _draw_beveled_plate(c, px, 53, 8, 10, C_MID, C_LIGHT, C_DARK)

    scan_y = _scanner_arm_target_y(f)
    for side in (-1, 1):
        # Ceiling rail carriage sled clamped solidly onto overhead gantry crossbeam
        car_x = cx + side * 56
        _draw_beveled_plate(c, car_x - 8, 60, 16, 14, C_MID, C_LIGHT, C_DARK)
        c.fill_rect(car_x - 3, 66, 6, 4, C_AMBER)

        # Articulated elbow joint glides smoothly with scan_y
        sh_x, sh_y = car_x, 74
        el_x = cx + side * int(round(68 + 6 * math.sin(phase)))
        el_y = int(round(74 + (scan_y - 74) * 0.52))
        hd_x = cx + side * 42
        hd_y = scan_y

        # Upper hydraulic shoulder boom (2-tone lineless thick strut)
        c.line(sh_x, sh_y, el_x, el_y, C_DARK, 5)
        c.line(sh_x - side, sh_y, el_x - side, el_y, C_MID, 3)
        c.line(sh_x - side * 2, sh_y, el_x - side * 2, el_y, C_LIGHT, 1)

        # Lower forearm actuator strut
        c.line(el_x, el_y, hd_x, hd_y, C_DARK, 4)
        c.line(el_x, el_y - 1, hd_x, hd_y - 1, C_MID, 2)
        c.line(el_x, el_y - 2, hd_x, hd_y - 2, C_LIGHT, 1)

        # Rotary elbow servo housing with industrial amber cap
        c.fill_ellipse(el_x, el_y, 5, 5, C_MID)
        c.fill_ellipse(el_x - 1, el_y - 1, 3, 3, C_LIGHT)
        c.fill_rect(el_x - 1, el_y - 1, 3, 3, C_AMBER)

        # Precision optical laser emitter head aiming horizontally at stasis cylinder
        em_x0 = hd_x - 6 if side == -1 else hd_x - 6
        _draw_beveled_plate(c, em_x0, hd_y - 5, 12, 10, C_MID, C_SILVER, C_DARK)
        nozzle_x = hd_x + 5 if side == -1 else hd_x - 7
        c.fill_rect(nozzle_x, hd_y - 3, 3, 6, C_CYAN)
        c.fill_rect(nozzle_x + (1 if side == -1 else 0), hd_y - 1, 2, 2, C_SILVER)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 4: Area01_Lab_FX_Front (8f loop, Laser Scan, Data Packets & Cable Sparks)
# -----------------------------------------------------------------------------
def build_lab_fx_front(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.LAB_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    cx = 135
    scan_y = _scanner_arm_target_y(f)

    # 1. Crisp Horizontal Laser Calibration Scan Beam emitted between twin robotic arm heads
    # Stays in y=144..198 — strictly ABOVE LOCK_BOX (y=224..256) and LABEL_BAND (y=336..407)!
    c.hline(cx - 35, cx + 35, scan_y, C_CYAN)
    if f % 2 == 0:
        c.hline(cx - 26, cx + 26, scan_y, C_SILVER)
        c.hline(cx - 20, cx + 20, scan_y - 1, C_CYAN)
        c.hline(cx - 20, cx + 20, scan_y + 1, C_CYAN)
    else:
        c.hline(cx - 18, cx + 18, scan_y, C_SILVER)
        c.line_dashed(cx - 34, scan_y - 1, cx + 34, scan_y - 1, C_CYAN, dash=5, gap=3, phase=f)

    # Scanner focal lens glints at arm emitter tips
    c.draw_star_glint(cx - 35, scan_y, 3 if f % 2 == 0 else 2, C_SILVER, C_CYAN)
    c.draw_star_glint(cx + 35, scan_y, 3 if f % 2 == 1 else 2, C_SILVER, C_CYAN)

    # 2. Industrial Amber Calibration Reticle Lock-Ticks flanking the stasis cylinder
    tick_off = (f % 4)
    for side in (-1, 1):
        tx = cx + side * 38
        ty_a = scan_y - 12
        ty_b = scan_y + 12
        c.hline(tx, tx + side * 5, ty_a, C_AMBER)
        c.vline(tx, ty_a, ty_a + 4, C_AMBER)
        c.hline(tx, tx + side * 5, ty_b, C_AMBER)
        c.vline(tx, ty_b - 4, ty_b, C_AMBER)
        # Small moving measurement pips
        c.fill_rect(cx + side * 46, scan_y - 6 + tick_off * 3, 2, 2, C_AMBER)

    # 3. Drifting Holographic Pixel Data Packets flanking the core (skip LOCK_BOX completely!)
    packets = [
        (82, 266, 0, True),
        (96, 224, 3, False),
        (174, 232, 5, True),
        (188, 272, 2, False),
        (74, 154, 6, True),
        (196, 162, 1, True),
        (110, 126, 4, False),
        (160, 130, 7, False),
    ]
    for px, py_base, p_off, bright_head in packets:
        dy = ((f + p_off) % wc.NUM_FRAMES) * 7
        py = py_base - dy
        if 86 <= py <= 310:
            c.fill_rect(px, py, 3, 2, C_CYAN)
            if bright_head:
                c.pset(px + 1, py, C_SILVER)
            # Subtle 2px tail below packet
            c.pset(px + 1, py + 3, C_CYAN if ((f + p_off) % 2 == 0) else C_LIGHT)

    # 4. Electrical Ceiling Cable Sparks off ForeArch's severed upper-right conduit (226, 86)
    sx, sy = 228, 88
    if f in (1, 2, 5, 6):
        c.draw_star_glint(sx, sy, 3 if f in (1, 5) else 2, C_SILVER, C_CYAN)
        if f in (1, 5):
            c.line(sx, sy, sx - 6, sy + 7, C_CYAN, 1)
            c.fill_rect(sx - 7, sy + 8, 2, 2, C_AMBER)
            c.fill_rect(sx + 4, sy + 5, 2, 2, C_SILVER)
        else:
            c.line(sx, sy, sx - 4, sy + 9, C_AMBER, 1)
            c.fill_rect(sx - 5, sy + 11, 2, 2, C_CYAN)
            c.fill_rect(sx - 9, sy + 4, 2, 2, C_CYAN)

    # Guarantee zero C_SILVER inside LOCK_BOX (121..149, 224..256)
    lx0, ly0, lx1, ly1 = wc.LOCK_BOX
    lock_sub = c.data[ly0 : ly1 + 1, lx0 : lx1 + 1]
    lock_sub[lock_sub == C_SILVER] = -1
    c.data[ly0 : ly1 + 1, lx0 : lx1 + 1] = lock_sub

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 5: Area01_Lab_ForeArch (1f static — Armored Chamfered Bulkhead Viewport & Cables)
# -----------------------------------------------------------------------------
def build_lab_forearch() -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.LAB_PALETTE_7, fill=-1)
    x0, y0, x1, y1 = wc.VIEWPORT_OUTER  # (12, 40, 257, 438)

    # Exact bezel ring = outer mask MINUS inner aperture mask (uniform >= 14px thick everywhere!)
    bezel = _MASK_OUTER & ~_MASK_INNER
    bezel_inner_rim = _MASK_OUTER & ~wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 2)
    bezel_mid = wc.make_chamfered_mask(inset=2) & ~wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 2)

    # 1. Base Lineless Multi-Faceted Steel Armor Frame (ZERO C_VOID on outer perimeter!)
    c.data[bezel] = C_MID

    # Directional top-left lighting on outer 2px chamfered bevel vs bottom-right shaded bevel
    outer_rim = _MASK_OUTER & ~wc.make_chamfered_mask(inset=2)
    yy, xx = np.indices((wc.CANVAS_H, wc.CANVAS_W))
    # Top-left lit outer rim -> C_LIGHT / C_SILVER; bottom-right shaded outer rim -> C_DARK (NEVER C_VOID!)
    lit_outer = outer_rim & ((xx <= 135) | (yy <= 210))
    sh_outer = outer_rim & ~lit_outer
    c.data[lit_outer] = C_LIGHT
    c.data[sh_outer] = C_DARK

    # Crisp 2px outer silver/light armor corner brackets on all four 45-deg chamfers for strong pop off Station BG!
    outer_1px = _MASK_OUTER & ~wc.make_chamfered_mask(inset=1)
    c.data[outer_1px & ((yy <= y0 + 44) | (xx <= x0 + 3))] = C_SILVER
    c.data[outer_1px & ((xx >= x1 - 3) | (yy >= y1 - 3)) & ~((yy <= y0 + 44) | (xx <= x0 + 3))] = C_DARK
    # Corner armored chamfer bumper highlights
    chamf_ring = _MASK_OUTER & ~wc.make_chamfered_mask(inset=3)
    c.data[chamf_ring & ((xx - x0) + (yy - y0) <= wc.VIEWPORT_CHAMFER + 5)] = C_SILVER
    c.data[chamf_ring & ((x1 - xx) + (yy - y0) <= wc.VIEWPORT_CHAMFER + 5)] = C_LIGHT

    # Recessed inner bulkhead lip facing into the room (inset 11..14)
    inner_lip = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 3) & ~_MASK_INNER
    c.data[inner_lip] = C_DARK
    # Subtle silver/light bounce catchlight on lower & right inner sill facing chamber light
    c.data[inner_lip & ((yy >= y1 - wc.BEZEL_THICKNESS - 2) | (xx >= x1 - wc.BEZEL_THICKNESS - 2))] = C_LIGHT
    inner_1px = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 1) & ~_MASK_INNER
    c.data[inner_1px & ((yy <= y0 + wc.BEZEL_THICKNESS + 2) | (xx <= x0 + wc.BEZEL_THICKNESS + 2))] = C_VOID

    # 2. Segmented Armored Plating Seams, Rivets & Side Vent Grilles around Bezel Mid-Band
    # Vertical side jamb armor panel cuts (left x=14..24, right x=245..255)
    for py in range(y0 + 36, y1 - 36, 36):
        # Left jamb seam & rivets
        c.hline(x0 + 3, x0 + 11, py, C_VOID)
        c.hline(x0 + 3, x0 + 11, py + 1, C_SILVER)
        c.pset(x0 + 4, py + 4, C_DARK)
        c.pset(x0 + 9, py + 4, C_DARK)
        c.pset(x0 + 4, py - 4, C_DARK)
        c.pset(x0 + 9, py - 4, C_DARK)
        # Right jamb seam & rivets
        c.hline(x1 - 11, x1 - 3, py, C_VOID)
        c.hline(x1 - 11, x1 - 3, py + 1, C_LIGHT)
        c.pset(x1 - 10, py + 4, C_DARK)
        c.pset(x1 - 5, py + 4, C_DARK)
        c.pset(x1 - 10, py - 4, C_DARK)
        c.pset(x1 - 5, py - 4, C_DARK)

    # Recessed vertical ventilation grilles embedded cleanly inside left & right mid-jambs
    for vy_start in (128, 256):
        for gx in (x0 + 4, x1 - 10):
            c.fill_rect(gx, vy_start, 7, 26, C_VOID)
            c.vline(gx, vy_start, vy_start + 25, C_DARK)
            for sy in range(vy_start + 2, vy_start + 24, 3):
                c.hline(gx + 1, gx + 5, sy, C_LIGHT if gx < 135 else C_MID)

    # Top & Bottom horizontal header armor segments & bolts
    for px in range(x0 + 44, x1 - 44, 36):
        # Top header seam
        c.vline(px, y0 + 3, y0 + 11, C_VOID)
        c.vline(px + 1, y0 + 3, y0 + 11, C_SILVER)
        c.pset(px + 4, y0 + 5, C_DARK)
        c.pset(px + 4, y0 + 9, C_DARK)
        # Bottom sill seam
        c.vline(px, y1 - 11, y1 - 3, C_VOID)
        c.vline(px + 1, y1 - 11, y1 - 3, C_LIGHT)
        c.pset(px + 4, y1 - 9, C_DARK)
        c.pset(px + 4, y1 - 5, C_DARK)

    # 3. Heavy Clamped Corner Lock Blocks + #c77b3e Industrial Hazard Chevrons & Cyan Slits
    # Top-left & Top-right corner clamp plates (aligned along chamfer flanks)
    _draw_hazard_stripe(c, x0 + 28, y0 + 4, 16, 6, C_DARK)
    _draw_hazard_stripe(c, x1 - 43, y0 + 4, 16, 6, C_DARK)
    _draw_hazard_stripe(c, x0 + 28, y1 - 9, 16, 6, C_DARK)
    _draw_hazard_stripe(c, x1 - 43, y1 - 9, 16, 6, C_DARK)

    # Glowing cyan bulkhead lock status slits on upper-mid & lower-mid side jambs
    for sy in (98, 206, 336):
        c.fill_rect(x0 + 5, sy, 4, 10, C_VOID)
        c.fill_rect(x0 + 6, sy + 2, 2, 6, C_CYAN)
        c.fill_rect(x1 - 8, sy, 4, 10, C_VOID)
        c.fill_rect(x1 - 7, sy + 2, 2, 6, C_CYAN)

    # Central Top Bulkhead Sensor Header Cowling (cantilevered slightly into upper aperture y=52..64)
    _draw_beveled_plate(c, 92, y0 + 2, 86, 16, C_MID, C_SILVER, C_DARK, rivet_c=C_DARK)
    c.fill_rect(104, y0 + 6, 62, 7, C_VOID)
    # Recessed header ventilation & twin diagnostic beacons
    for hx in range(114, 156, 6):
        c.fill_rect(hx, y0 + 7, 3, 5, C_MID)
    c.fill_rect(106, y0 + 8, 5, 3, C_CYAN)
    c.fill_rect(159, y0 + 8, 5, 3, C_AMBER)

    # Central Bottom Armored Threshold Bumper (y=424..436 — cleanly BELOW LABEL_BAND y=336..407!)
    _draw_beveled_plate(c, 94, y1 - 15, 82, 13, C_DARK, C_LIGHT, C_DARK, rivet_c=C_MID)
    c.fill_rect(108, y1 - 11, 54, 5, C_VOID)
    for bx in range(112, 158, 8):
        c.fill_rect(bx, y1 - 10, 5, 3, C_MID)
    c.fill_rect(131, y1 - 10, 8, 3, C_CYAN)

    # 4. Asymmetric Draped Catenary Cable Bundles inside Upper Corners & Upper Jambs
    # Breaks geometric symmetry organically like World.png while staying strictly away from Hero & LABEL_BAND!
    # Left upper hanging conduit bundle (draped cleanly from top header to left jamb)
    c.draw_catenary(44, 53, 25, 114, 10, C_DARK, thickness=3, highlight_color=C_LIGHT)
    c.draw_catenary(58, 53, 25, 92, 8, C_MID, thickness=2, highlight_color=C_SILVER)
    c.draw_catenary(36, 56, 25, 134, 6, C_DARK, thickness=2, highlight_color=C_MID)
    # Clamped cable collar on left header
    _draw_beveled_plate(c, 40, 50, 22, 6, C_LIGHT, C_SILVER, C_DARK)

    # Right upper hanging conduit bundle + severed sparking hydraulic tube (aimed at FX_Front spark (228,88)!)
    c.draw_catenary(208, 53, 244, 106, 9, C_DARK, thickness=3, highlight_color=C_MID)
    c.draw_catenary(196, 53, 244, 84, 7, C_MID, thickness=2, highlight_color=C_LIGHT)
    # Short severed dangling conduit ending at (228, 86) with metal clamp ferrule
    c.draw_catenary(224, 54, 228, 85, 3, C_DARK, thickness=3, highlight_color=C_LIGHT)
    c.fill_rect(226, 83, 4, 4, C_SILVER)
    c.fill_rect(227, 85, 2, 2, C_AMBER)
    _draw_beveled_plate(c, 204, 50, 24, 6, C_MID, C_LIGHT, C_DARK)

    # Lower-left tiny floor corner cable loop tucking into bottom-left chamfer (cleanly outside LABEL_BAND!)
    c.draw_catenary(26, 392, 48, 424, 5, C_DARK, thickness=2, highlight_color=C_MID)

    # Strictly enforce outer viewport envelope (0 pixels outside VIEWPORT_OUTER)
    c.apply_mask(_MASK_OUTER)
    # Re-guarantee zero C_VOID along absolute outer 1px silhouette perimeter
    c.data[outer_1px & (c.data == C_VOID)] = C_DARK
    return c


def build_area01_lab_assets(
    out_root: Path = wc.ROOT_DIR / "area01_lab",
    master_only: bool = False,
    raw_concept_path: Path = RAW_BACKWALL_CONCEPT,
) -> Dict[str, Path]:
    """Generate Pixelsmith scene.json, visual_plan.json & frames for all 5 Area 1 LAB layers."""
    n_anim = 1 if master_only else wc.NUM_FRAMES
    layer_specs = [
        (
            "backwall",
            "Area01_Lab_BackWall",
            "lab_backwall",
            "Area01 Lab BackWall",
            "background",
            "metal",
            1,
            lambda _i: build_lab_backwall(raw_concept_path),
            "Selective-Hybrid 1-point perspective Calibration Lab interior shell with bolted steel ribs, server racks, pipes, recessed blast door, and dark grated floor (inset=7 chamfer bleed)",
            "Static hyper-detailed room shell sliding +-6px masklessly behind ForeArch",
        ),
        (
            "fx_back",
            "Area01_Lab_FX_Back",
            "lab_fx_back",
            "Area01 Lab FX Back",
            "fx",
            "emissive",
            n_anim,
            build_lab_fx_back,
            "Ultra-sparse perforated animated cyan calibration filaments, drifting vapor motes & server wall indicator pulses (<= 18% coverage, Normal UI.Image safe)",
            "Seamless 8-frame rising energy filaments and staggered wall indicator pulses",
        ),
        (
            "hero",
            "Area01_Lab_Hero",
            "lab_hero",
            "Area01 Lab Hero",
            "architecture",
            "metal",
            n_anim,
            build_lab_hero,
            "High-density central glass stasis calibration cylinder with rotating wireframe core, flanking animated telemetry consoles, mini specimen pods & articulated overhead robotic scanner arms",
            "Seamless 8-frame rising core waves, holographic core pulse, scrolling console graphs & synchronized overhead scanner arm sweep",
        ),
        (
            "fx_front",
            "Area01_Lab_FX_Front",
            "lab_fx_front",
            "Area01 Lab FX Front",
            "fx",
            "emissive",
            n_anim,
            build_lab_fx_front,
            "Foreground horizontal laser calibration scan beam, amber lock-ticks, rising data packets & ceiling cable sparks (skips LOCK_BOX silver & LABEL_BAND)",
            "Seamless 8-frame synchronized laser scan sweep, ascending data packets & intermittent severed-cable sparks",
        ),
        (
            "forearch",
            "Area01_Lab_ForeArch",
            "lab_forearch",
            "Area01 Lab ForeArch",
            "foreground",
            "metal",
            1,
            lambda _i: build_lab_forearch(),
            "Heavy weathered lineless chamfered armored bulkhead doorway bezel (x=12..257 y=40..438, uniform >= 14px thickness) with rivets, vents, amber hazard clamps & hanging catenary cables",
            "Static foreground bulkhead framing +-6px interior parallax without requiring UI.Mask",
        ),
    ]

    dirs: Dict[str, Path] = {}
    for folder, slug, lid, lname, role, surf, n_frames, fn, sil_notes, mot_notes in layer_specs:
        asset_dir = out_root / folder
        # Clean stale extra frame files when switching between --full and --master-only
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
            palette_hex=wc.LAB_PALETTE_7,
            role=f"world_area_lab_{folder}",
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
            palette_hex=wc.LAB_PALETTE_7,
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
    built = build_area01_lab_assets(master_only=args.master_only)
    for k, d in built.items():
        print(f"Built {k}: {d}")


if __name__ == "__main__":
    main()
