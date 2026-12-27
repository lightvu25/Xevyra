"""Pixelsmith builder for Deliverable 2 — Xevyra itch.io Transparent Glitch-Tech Banner (192x40 -> 5x -> 960x200).

Inspired directly by VTX-RENDER_v5.1 geometric typography (`X` closed hourglass, `E` solid monolith,
`V` hollow inverted delta, `Y` solid inverted triangle + stem, `R` closed architectural geometric wireframe,
`A` pure hollow delta triangle), authored at native 192x40 (exact 5x NN -> 960x200, 32px PPU scale).

Per-Character Distinct Color, Creative Style & Unique Effect (strictly canonical 11-color Xevyra palette):
  - X : Hollow Closed Hourglass (Electric Cyan #42C6D9 + Ice #DCE6EE) — pulsing warp-pinch singularity & light beads
  - E : Solid Monolith Block with tight right-cut slots (Hot Orange #FFAD52 + Muted Amber #C77B3E) — glowing data-notch glitch pulses
  - V : Hollow Inverted Closed Delta (Deep Teal #174D59 + Cyan #42C6D9 + Ice #DCE6EE) — hollow prism + suspended cosmic star + apex ion tip
  - Y : Solid Inverted Triangle Head + Razor Stem (Chrome Ice #DCE6EE + Cold Gray #A9B8C5 + Light Steel #71869A) — diagonal chrome sheen sweep + pulsing cyan stem drop
  - R : Closed Architectural Wireframe (Cold Gray / Light Steel / Steel Blue + Hot Orange #FFAD52 diagonal strut) — kinetic laser pulse racing down diagonal leg
  - A : Pure Hollow Equilateral Delta (Electric Cyan #42C6D9 + Ice apex + Warm Amber/Orange #FFAD52 base rail) — rising internal hologram scanline beam

Whole-Word Multi-Layer VTX-RENDER Glitch Pipeline (razor-crisp, zero letter bleed, zero hollow clutter):
  - Layer 0 (`tech_bg`,      z=0)  : Animated transparent cyber-tech circuit matrix, tapered data rails, radar sweep & telemetry pips
  - Layer 1 (`ghosting`,     z=10) : Clean unidirectional CRT phosphor ghost echo (-3px, +1px) preserving open hollow centers
  - Layer 2 (`rgb_shift`,    z=20) : Razor-crisp 1px VTX chromatic aberration split (-1px Amber/Orange, +1px Cyan; 2px on active glitch tear!)
  - Layer 3 (`wordmark_fx`,  z=30) : 6 distinct creative geometric glyphs + surgical whole-word H-Shift tear bands & rhythmic V-Shift pulses
  - Layer 4 (`scanlines`,    z=40) : Crisp CRT horizontal scanline modulation clipped strictly to opaque glyph pixels + rolling scan beam

Strictly 100% lineless, zero dark outer fringe over itch.io BG 2 (#111B2B), binary alpha (0 or 255),
horizontal safe margins >= 14px native (>= 70px final 5x) on both left & right.
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

import numpy as np

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from itch_common import (  # noqa: E402
    BANNER_DURATION_MS,
    BANNER_FRAMES,
    BANNER_H,
    BANNER_SCALE,
    BANNER_W,
    C_AMBER,
    C_COLD_GRAY,
    C_CYAN,
    C_DARK_STEEL,
    C_DEEP_TEAL,
    C_ICE,
    C_LIGHT_STEEL,
    C_NAVY,
    C_ORANGE,
    C_STEEL,
    C_VOID,
    ROOT_DIR,
    XEVYRA_PALETTE_11,
    PixelCanvas,
    write_json,
)

SLUG = "xevyra_itch_banner"

# Generous inter-letter breathing channels (7px gaps!) inside 192x40:
# Core glyphs span x = 19..173 -> leaves >= 15px native (>= 75px final) safe margin even with Ghosting & RGB Shift!
CHAR_Y = 7
CHAR_H = 26

SLOT_X = {
    "X": 19,   # w=21 -> 19..39  (gap 7px)
    "E": 47,   # w=18 -> 47..64  (gap 7px)
    "V": 72,   # w=21 -> 72..92  (gap 7px)
    "Y": 100,  # w=20 -> 100..119 (gap 7px)
    "R": 127,  # w=18 -> 127..144 (gap 7px)
    "A": 152,  # w=21 -> 152..172
}


def _poly_mask(mask: np.ndarray, pts: Sequence[Tuple[float, float]], val: bool = True) -> None:
    h, w = mask.shape
    ys = [p[1] for p in pts]
    min_y = max(0, int(math.floor(min(ys))))
    max_y = min(h - 1, int(math.ceil(max(ys))))
    n = len(pts)
    for y in range(min_y, max_y + 1):
        yf = y + 0.5
        xs: List[float] = []
        for i in range(n):
            x1, y1 = pts[i]
            x2, y2 = pts[(i + 1) % n]
            if (y1 <= yf < y2) or (y2 <= yf < y1):
                t = (yf - y1) / (y2 - y1)
                xs.append(x1 + t * (x2 - x1))
        xs.sort()
        for i in range(0, len(xs) - 1, 2):
            xa = max(0, int(math.floor(xs[i] + 0.5)))
            xb = min(w - 1, int(math.floor(xs[i + 1] - 0.5)))
            if xb >= xa:
                mask[y, xa : xb + 1] = val


def _rect_mask(mask: np.ndarray, x: int, y: int, w: int, h: int, val: bool = True) -> None:
    mh, mw = mask.shape
    x0, y0 = max(0, int(x)), max(0, int(y))
    x1, y1 = min(mw, int(x + w)), min(mh, int(y + h))
    if x1 > x0 and y1 > y0:
        mask[y0:y1, x0:x1] = val


def _line_mask(mask: np.ndarray, x0: float, y0: float, x1: float, y1: float, thickness: int = 2) -> None:
    xi0, yi0 = int(round(x0)), int(round(y0))
    xi1, yi1 = int(round(x1)), int(round(y1))
    dx = abs(xi1 - xi0)
    dy = -abs(yi1 - yi0)
    sx = 1 if xi0 < xi1 else -1
    sy = 1 if yi0 < yi1 else -1
    err = dx + dy
    half = thickness // 2
    while True:
        _rect_mask(mask, xi0 - half, yi0 - half, thickness, thickness, True)
        if xi0 == xi1 and yi0 == yi1:
            break
        e2 = 2 * err
        if e2 >= dy:
            err += dy
            xi0 += sx
        if e2 <= dx:
            err += dx
            yi0 += sy


def _bevel_fill(
    c: PixelCanvas,
    mask: np.ndarray,
    ox: int,
    oy: int,
    hi_c: int,
    body_c: int,
    sh_c: int,
) -> None:
    """Strictly lineless top-left lit shading on a boolean mask."""
    h, w = mask.shape
    pad = np.zeros((h + 2, w + 2), dtype=bool)
    pad[1 : h + 1, 1 : w + 1] = mask
    top1 = mask & ~pad[0:h, 1 : w + 1]
    left1 = mask & ~pad[1 : h + 1, 0:w]
    bot1 = mask & ~pad[2 : h + 2, 1 : w + 1]
    right1 = mask & ~pad[1 : h + 1, 2 : w + 2]

    for y in range(h):
        for x in range(w):
            if not mask[y, x]:
                continue
            if bot1[y, x] or (right1[y, x] and not top1[y, x]):
                col = sh_c
            elif top1[y, x] or left1[y, x]:
                col = hi_c
            else:
                col = body_c
            c.pset(ox + x, oy + y, col)


# =============================================================================
# 6 DISTINCT CREATIVE GEOMETRIC CHARACTERS (Ref #1 DNA + Individual Color/Style/FX!)
# =============================================================================

def _draw_char_X(c: PixelCanvas, fi: int, phase: float) -> None:
    """X — Electric Cyan & Ice CLOSED HOLLOW HOURGLASS (Ref #1) + Pulsing Warp Pinch Core."""
    ox, oy = SLOT_X["X"], CHAR_Y
    W, H = 21, CHAR_H
    m = np.zeros((H, W), dtype=bool)
    _rect_mask(m, 0, 0, W, 3, True)
    _rect_mask(m, 0, H - 3, W, 3, True)
    _line_mask(m, 1, 1, W - 2, H - 2, thickness=3)
    _line_mask(m, W - 2, 1, 1, H - 2, thickness=3)
    # Wide crystal-clear upper & lower hollow triangles!
    _poly_mask(m, [(4, 3), (W - 4, 3), (10.5, 10)], False)
    _poly_mask(m, [(10.5, 16), (W - 4, H - 3), (4, H - 3)], False)

    _bevel_fill(c, m, ox, oy, hi_c=C_ICE, body_c=C_CYAN, sh_c=C_DEEP_TEAL)

    # Unique Effect on X: Pulsing ice-bright warp singularity at hourglass pinch + falling light bead
    pulse = [2, 2, 1, 1, 0, 1, 2, 2, 1, 1, 0, 1][fi]
    px, py = ox + 9, oy + 12
    c.fill_rect(px, py, 3, 2, C_ICE if pulse >= 1 else C_CYAN)
    if pulse >= 2:
        c.fill_rect(px - 1, py, 5, 2, C_CYAN)
        c.fill_rect(px, py, 3, 2, C_ICE)
    # Single crisp light bead dropping cleanly down the hollow centerline
    drop_t = fi % 6
    by = oy + 4 + drop_t if drop_t < 3 else oy + 17 + (drop_t - 3) * 2
    c.fill_rect(ox + 10, by, 1, 2, C_ICE if drop_t in (1, 4) else C_CYAN)


def _draw_char_E(c: PixelCanvas, fi: int, phase: float) -> None:
    """E — Sharp Swept-Chevron Cyber Terminal Neon E (Ref shape) with animated glowing terminal code interior."""
    ox, oy = SLOT_X["E"], CHAR_Y
    W, H = 19, CHAR_H
    m = np.zeros((H, W), dtype=bool)

    # 1. Razor-sharp futuristic E shape matching user ref:
    # Left spine (x=0..4) with subtle inner rounding at corners
    _rect_mask(m, 0, 0, 5, H, True)
    # Top bar (y=0..5) with sharp 45-deg swept inward-slanted right tip (top x=18 -> bot x=13)
    _poly_mask(m, [(0, 0), (19, 0), (14, 6), (0, 6)], True)
    # Bottom bar (y=20..25) with sharp 45-deg swept outward-flaring right tip (top x=13 -> bot x=18)
    _poly_mask(m, [(0, 20), (14, 20), (19, 26), (0, 26)], True)
    # Subtle smooth inner tech fillets connecting spine to top & bottom bars
    m[6, 5] = True
    m[19, 5] = True
    # Detached floating futuristic middle cyber-blade (y=10..15, cleanly separated from left spine!)
    # Chamfered left edge at x=6, sharp 45-deg slanted right tip (top x=16 -> bot x=13)
    _poly_mask(m, [(7, 10), (17, 10), (14, 16), (6, 16), (6, 11)], True)

    # 2. Glowing Hot-Orange & Amber Neon Perimeter Frame (100% bright outer edge -> zero dark fringe!)
    _bevel_fill(c, m, ox, oy, hi_c=C_ICE, body_c=C_ORANGE, sh_c=C_AMBER)

    # 3. Recessed Terminal Screen Cavities INSIDE the bold E strokes (strictly enclosed -> zero outer dark fringe!)
    # Top bar terminal screen window (y=2..3, x=2..13)
    c.fill_rect(ox + 2, oy + 2, 11, 2, C_NAVY)
    # Left spine vertical terminal telemetry channel (x=2, y=4..21)
    c.fill_rect(ox + 2, oy + 4, 2, 18, C_NAVY)
    # Middle floating blade terminal prompt screen (y=12..13, x=8..13)
    c.fill_rect(ox + 8, oy + 12, 6, 2, C_NAVY)
    # Bottom bar terminal screen window (y=22..23, x=2..13)
    c.fill_rect(ox + 2, oy + 22, 11, 2, C_NAVY)

    # 4. Unique Animated Effect on E: Live Glowing Neon Terminal Code-Lines & Blinking Cursor!
    # Top bar: scrolling cyan/orange terminal prompt dashes
    t_off = (fi * 2) % 10
    for k in range(3):
        tx = ox + 3 + ((t_off + k * 4) % 9)
        c.fill_rect(tx, oy + 2, 2, 1, C_CYAN if k % 2 == 0 else C_ICE)
    # Spine: descending glowing amber/cyan terminal data ticks
    sy = oy + 5 + ((fi * 2) % 14)
    c.fill_rect(ox + 2, sy, 2, 2, C_ORANGE)
    c.pset(ox + 2, sy, C_ICE)
    # Middle blade: classic blinking neon terminal block cursor (`_`) + active command line!
    c.hline(ox + 8, oy + 12 if False else ox + 10, oy + 12, C_CYAN)
    if fi % 4 in (0, 1):
        c.fill_rect(ox + 12, oy + 12, 2, 2, C_ICE)
    else:
        c.fill_rect(ox + 12, oy + 12, 2, 2, C_ORANGE)
    # Bottom bar: reverse-scrolling terminal status bar
    b_off = (10 - (fi * 2) % 10) % 10
    for k in range(3):
        bx = ox + 3 + ((b_off + k * 4) % 9)
        c.fill_rect(bx, oy + 23, 2, 1, C_ORANGE if k == 0 else C_CYAN)
    # Sharp neon tip accent glints on the 3 swept blades
    if fi % 6 in (0, 1):
        c.pset(ox + 17, oy + 1, C_ICE)
    elif fi % 6 in (2, 3):
        c.pset(ox + 15, oy + 11, C_ICE)
    else:
        c.pset(ox + 17, oy + 24, C_ICE)


def _draw_char_V(c: PixelCanvas, fi: int, phase: float) -> None:
    """V — Deep-Teal & Cyan CLOSED HOLLOW INVERTED TRIANGLE (Ref #1) + Cosmic Star Core & Apex Ion Flare."""
    ox, oy = SLOT_X["V"], CHAR_Y
    W, H = 21, CHAR_H
    m = np.zeros((H, W), dtype=bool)
    _rect_mask(m, 0, 0, W, 3, True)
    _line_mask(m, 1, 1, 10, H - 2, thickness=3)
    _line_mask(m, W - 2, 1, 10, H - 2, thickness=3)
    # Wide open crystal-clear hollow inverted delta interior!
    _poly_mask(m, [(4, 3), (W - 4, 3), (10.5, H - 6)], False)

    _bevel_fill(c, m, ox, oy, hi_c=C_CYAN, body_c=C_DEEP_TEAL, sh_c=C_STEEL)
    # Luminous cyan inner rim lining the hollow triangle
    c.hline(ox + 3, ox + W - 4, oy + 2, C_CYAN)
    c.line(ox + 3, oy + 3, ox + 10, oy + H - 6, C_CYAN, 1)
    c.line(ox + W - 4, oy + 3, ox + 10, oy + H - 6, C_ICE if fi % 4 < 2 else C_CYAN, 1)

    # Unique Effect on V: Crisp suspended 4-point space star floating in open hollow valley + apex ion spike
    sx, sy = ox + 10, oy + 8
    st = fi % 6
    if st in (0, 1, 2):
        c.pset(sx, sy, C_ICE)
        c.pset(sx - 1, sy, C_CYAN)
        c.pset(sx + 1, sy, C_CYAN)
        c.pset(sx, sy - 1, C_CYAN)
        c.pset(sx, sy + 1, C_CYAN)
    else:
        c.pset(sx, sy, C_CYAN)
        c.pset(sx, sy - 1, C_DEEP_TEAL)
        c.pset(sx, sy + 1, C_DEEP_TEAL)

    tip_h = [2, 3, 4, 3, 2, 2, 3, 4, 3, 2, 2, 3][fi]
    for dy in range(1, tip_h + 1):
        py = oy + H - 1 + dy
        if py < BANNER_H - 1:
            c.fill_rect(ox + 9, py, 3 if dy == 1 else 1, 1, C_ICE if dy == 1 else (C_CYAN if dy == 2 else C_DEEP_TEAL))
            if dy >= 2:
                c.pset(ox + 10, py, C_CYAN if dy == 2 else C_DEEP_TEAL)


def _draw_char_Y(c: PixelCanvas, fi: int, phase: float) -> None:
    """Y — Chrome-Ice Solid Geometric Triangle Head with crisp top V-cut notch + Segmented Energy Stem."""
    ox, oy = SLOT_X["Y"], CHAR_Y
    W, H = 20, CHAR_H
    m = np.zeros((H, W), dtype=bool)
    # Bold inverted triangle head (y=0..16) + crisp stem (y=13..25)
    _poly_mask(m, [(0, 0), (W, 0), (10, 16)], True)
    # Small crisp triangular V-notch carved cleanly at top-center so silhouette reads unmistakably as 'Y'!
    _poly_mask(m, [(5.5, 0), (14.5, 0), (10, 7)], False)
    _rect_mask(m, 8, 13, 4, H - 13, True)

    _bevel_fill(c, m, ox, oy, hi_c=C_ICE, body_c=C_COLD_GRAY, sh_c=C_LIGHT_STEEL)

    # Unique Effect on Y: Diagonal chrome light-sweep across Y head + pulsing cyan drop down stem!
    sweep_pos = int(round(((fi % 12) / 12.0) * 28)) - 4
    for y in range(1, 14):
        for x in range(1, W - 1):
            if m[y, x] and abs((x + y) - sweep_pos) <= 1:
                c.pset(ox + x, oy + y, C_ICE)
    c.vline(ox + 9, oy + 14, oy + H - 2, C_STEEL)
    c.vline(ox + 10, oy + 14, oy + H - 2, C_STEEL)
    drop_y = oy + 14 + ((fi * 2) % 10)
    c.fill_rect(ox + 9, drop_y, 2, 2, C_CYAN)
    c.pset(ox + 9, drop_y, C_ICE)
    c.fill_rect(ox + 8, oy + H - 2, 4, 2, C_LIGHT_STEEL)
    c.hline(ox + 9, ox + 10, oy + H - 2, C_CYAN)


def _draw_char_R(c: PixelCanvas, fi: int, phase: float) -> None:
    """R — Steel-Blue & Cold-Gray Open-Base Architectural Wireframe + Hot-Orange Kinetic Diagonal Strut."""
    ox, oy = SLOT_X["R"], CHAR_Y
    W, H = 18, CHAR_H
    m_frame = np.zeros((H, W), dtype=bool)
    # Left vertical spine + upper closed D-bowl & waist bar (bottom horizontal bar REMOVED for crisp open R!)
    _rect_mask(m_frame, 0, 0, 3, H, True)
    _rect_mask(m_frame, 0, 12, W - 3, 3, True)
    _rect_mask(m_frame, 0, 0, W - 5, 3, True)
    _line_mask(m_frame, W - 6, 1, W - 2, 5, thickness=3)
    _rect_mask(m_frame, W - 3, 4, 3, 6, True)
    _line_mask(m_frame, W - 2, 9, W - 6, 13, thickness=3)
    _rect_mask(m_frame, 3, 3, W - 8, 9, False)

    _bevel_fill(c, m_frame, ox, oy, hi_c=C_ICE, body_c=C_COLD_GRAY, sh_c=C_STEEL)

    # Signature diagonal beam cutting across the wireframe & kicking cleanly to bottom-right in HOT ORANGE!
    c.line(ox + 2, oy + 2, ox + W - 2, oy + H - 2, C_AMBER, 3)
    c.line(ox + 2, oy + 2, ox + W - 3, oy + H - 3, C_ORANGE, 1)

    # Unique Effect on R: White-hot laser packet racing smoothly down the diagonal strut!
    t = (fi % 6) / 6.0
    lx = int(round(ox + 2 + (W - 4) * t))
    ly = int(round(oy + 2 + (H - 4) * t))
    c.fill_rect(lx - 1, ly - 1, 3, 2, C_ORANGE)
    c.pset(lx, ly, C_ICE)
    c.fill_rect(ox + W - 3, oy + 6, 2, 2, C_ORANGE if (fi % 4 < 2) else C_AMBER)


def _draw_char_A(c: PixelCanvas, fi: int, phase: float) -> None:
    """A — Dual-Tone Cyan & Amber PURE HOLLOW EQUILATERAL DELTA (Ref #1) + Rising Hologram Scanline Beam."""
    ox, oy = SLOT_X["A"], CHAR_Y
    W, H = 21, CHAR_H
    m = np.zeros((H, W), dtype=bool)
    _line_mask(m, 10, 1, 1, H - 2, thickness=3)
    _line_mask(m, 10, 1, W - 2, H - 2, thickness=3)
    _rect_mask(m, 0, H - 3, W, 3, True)
    _poly_mask(m, [(10.5, 6), (W - 4, H - 3), (4, H - 3)], False)

    _bevel_fill(c, m, ox, oy, hi_c=C_ICE, body_c=C_CYAN, sh_c=C_DEEP_TEAL)
    # Warm amber/orange foundation rail along bottom of hollow delta
    c.fill_rect(ox + 1, oy + H - 3, W - 2, 3, C_AMBER)
    c.hline(ox + 2, ox + W - 3, oy + H - 3, C_ORANGE)
    c.hline(ox + 5, ox + W - 6, oy + H - 3, C_ICE if (fi % 6 in (0, 1)) else C_ORANGE)

    # Unique Effect on A: Crisp rising internal hologram scanline beam inside open hollow triangle!
    scan_t = (fi % 12) / 12.0
    scan_y = int(round((oy + H - 5) - scan_t * (H - 12)))
    half_w = max(1, int(round(((scan_y - oy - 5) / float(H - 8)) * 6.8)))
    c.hline(ox + 10 - half_w, ox + 10 + half_w, scan_y, C_CYAN)
    if half_w >= 2:
        c.hline(ox + 10 - (half_w - 1), ox + 10 + (half_w - 1), scan_y, C_ICE)

    if fi % 6 in (4, 5):
        c.fill_rect(ox + 9, oy - 1, 3, 2, C_ICE)
        c.pset(ox + 7, oy, C_CYAN)
        c.pset(ox + 13, oy, C_CYAN)


# =============================================================================
# WHOLE-WORD VTX-RENDER GLITCH PIPELINE: H-SHIFT, V-SHIFT, RGB SHIFT, SCAN LINES, GHOSTING
# =============================================================================

def _render_raw_wordmark(fi: int) -> PixelCanvas:
    c = PixelCanvas(BANNER_W, BANNER_H, XEVYRA_PALETTE_11, fill=-1)
    phase = (2.0 * math.pi * fi) / BANNER_FRAMES
    _draw_char_X(c, fi, phase)
    _draw_char_E(c, fi, phase)
    _draw_char_V(c, fi, phase)
    _draw_char_Y(c, fi, phase)
    _draw_char_R(c, fi, phase)
    _draw_char_A(c, fi, phase)
    return c


def _apply_h_and_v_shift(raw: PixelCanvas, fi: int) -> Tuple[PixelCanvas, int, int]:
    """Apply surgical whole-word H-Shift tear bands & rhythmic V-Shift column glitches.

    Returns (shifted_canvas, active_tear_y1, active_tear_y2).
    """
    out = PixelCanvas(BANNER_W, BANNER_H, XEVYRA_PALETTE_11, fill=-1)
    src = raw.data

    # 1. Whole-word V-Shift: aligned cleanly on F00 & rest frames, kicks +/-1px on glitch beats!
    v_shifted = np.full_like(src, -1)
    v_patterns = [
        (16, 44,  [0, 0, -1,  0, 0, 0, 0, 0,  1,  0, 0, 0]),  # X
        (44, 68,  [0, 0,  0, -1, 0, 0, 0, 1,  0, -1, 0, 0]),  # E
        (68, 96,  [0, 0,  0,  1, 0, 0, 0, 0,  0,  1, 0, 0]),  # V
        (96, 123, [0, -1, 0,  0, 0, 1, 0, 0, -1,  0, 0, 0]),  # Y
        (123, 148,[0, 0,  1,  0, 0, 0, 0, -1, 0,  1, 0, 0]),  # R
        (148, 178,[0, 0,  0, -1, 0, 0, 1, 0,  0,  0, -1, 0]), # A
    ]
    for y in range(BANNER_H):
        for x in range(BANNER_W):
            v = src[y, x]
            if v < 0:
                continue
            dy = 0
            for x0, x1, seq in v_patterns:
                if x0 <= x < x1:
                    dy = seq[fi]
                    break
            ny = y + dy
            if 1 <= ny < BANNER_H - 1:
                v_shifted[ny, x] = v

    # 2. Whole-word H-Shift: 2 crisp 2px horizontal tear slices traveling smoothly down the word!
    band1_y = CHAR_Y + ((fi * 2 + 5) % (CHAR_H - 4))
    band2_y = CHAR_Y + ((fi * 2 + 17) % (CHAR_H - 4))
    h_amp1 = 2 if fi in (3, 9) else 1
    h_amp2 = -2 if fi in (3, 9) else -1

    for y in range(BANNER_H):
        dx = 0
        if band1_y <= y < band1_y + 2:
            dx = h_amp1
        elif band2_y <= y < band2_y + 2:
            dx = h_amp2
        if dx == 0:
            out.data[y, :] = v_shifted[y, :]
        else:
            for x in range(BANNER_W):
                nx = x + dx
                if 14 <= nx < BANNER_W - 14 and v_shifted[y, x] >= 0:
                    out.data[y, nx] = v_shifted[y, x]

    return out, band1_y, band2_y


def _render_tech_bg(fi: int) -> PixelCanvas:
    """Layer 0: Recessive animated transparent cyber-tech HUD & circuit matrix behind XEVYRA.

    Strictly uses mid/dark steel & deep teal (#253449, #3C536B, #174D59) with sparse traveling
    cyan (#42C6D9) & muted amber (#C77B3E) signal packets so the bright foreground XEVYRA wordmark
    remains 100% dominant. Zero #080C14 or #111B2B pixels -> zero dark fringe over itch.io BG 2!
    Bounded strictly inside x=12..179 (>=12px native = >=60px final L/R safe margins).
    """
    c = PixelCanvas(BANNER_W, BANNER_H, XEVYRA_PALETTE_11, fill=-1)

    # --- 1. Subtle Recessed Tech Grid / Station Frame Backbone (x=14..177, y=2..37) ---
    # Upper & lower segmented horizontal telemetry bus rails (tapered clean tech ends!)
    c.hline(24, 167, 3, C_DARK_STEEL)
    c.hline(16, 22, 4, C_STEEL)
    c.hline(169, 175, 4, C_STEEL)

    c.hline(24, 167, 36, C_DARK_STEEL)
    c.hline(16, 22, 35, C_STEEL)
    c.hline(169, 175, 35, C_STEEL)

    # Subtle mid-depth horizontal PCB bus lines running softly behind the wordmark (y=12, y=20, y=27)
    for by in (12, 20, 27):
        c.hline(18, 173, by, C_DARK_STEEL)

    # Vertical subtle station telemetry grid columns & crosshair junctions (every 16px across word!)
    grid_xs = [24, 42, 68, 96, 123, 148, 167]
    sweep_idx = (fi * len(grid_xs)) // BANNER_FRAMES
    for idx, gx in enumerate(grid_xs):
        is_swept = (idx == sweep_idx)
        col_col = C_DEEP_TEAL if is_swept else C_DARK_STEEL
        # Broken subtle vertical grid lines (leaves generous breathing transparency!)
        c.vline(gx, 4, 9, col_col)
        c.vline(gx, 14, 18, col_col)
        c.vline(gx, 22, 25, col_col)
        c.vline(gx, 30, 35, col_col)
        # Small tech crosshair junctions at upper & lower rails
        node_c = C_CYAN if is_swept else C_STEEL
        c.fill_rect(gx - 1, 3, 3, 1, node_c)
        c.fill_rect(gx - 1, 36, 3, 1, node_c)

    # --- 2. Tapered Left & Right Chamfered PCB Tech Wings (x=12..21 and x=170..179) ---
    # Left wing: 45-degree circuit traces + subtle equalizer telemetry bars
    c.vline(14, 7, 32, C_DARK_STEEL)
    c.line(14, 7, 18, 3, C_STEEL, 1)
    c.line(14, 32, 18, 36, C_STEEL, 1)
    c.hline(12, 16, 19, C_STEEL)
    c.hline(12, 16, 20, C_DEEP_TEAL)
    # Left wing blinking telemetry status pips (staggered 12f cycle)
    for bi, by in enumerate([9, 13, 25, 29]):
        st = (fi + bi * 3) % BANNER_FRAMES
        col = C_CYAN if st in (0, 1) else (C_AMBER if (bi == 2 and st in (4, 5)) else C_DEEP_TEAL)
        c.fill_rect(12, by, 2, 2, col)

    # Right wing: mirrored 45-degree circuit traces + telemetry bars
    c.vline(177, 7, 32, C_DARK_STEEL)
    c.line(177, 7, 173, 3, C_STEEL, 1)
    c.line(177, 32, 173, 36, C_STEEL, 1)
    c.hline(175, 179, 19, C_STEEL)
    c.hline(175, 179, 20, C_DEEP_TEAL)
    for bi, by in enumerate([9, 13, 25, 29]):
        st = (fi + bi * 3 + 6) % BANNER_FRAMES
        col = C_AMBER if (bi == 1 and st in (0, 1)) else (C_CYAN if st in (2, 3) else C_DEEP_TEAL)
        c.fill_rect(178, by, 2, 2, col)

    # --- 3. Animated 45-Degree Circuit Traces & Seamless Traveling Data Packets ---
    # Top rail: two cyan packets streaming smoothly LEFT -> RIGHT across x=24..167 (144px / 12f = 12px/f!)
    span = 144
    for ph in (0, 6):
        px = 24 + (((fi + ph) * 12) % span)
        c.hline(px, min(167, px + 5), 3, C_DEEP_TEAL)
        c.hline(min(167, px + 3), min(167, px + 5), 3, C_CYAN)
        if ph == 0:
            c.pset(min(167, px + 5), 3, C_LIGHT_STEEL)

    # Bottom rail: two packets streaming smoothly RIGHT -> LEFT across x=24..167 (12px/f exact wrap!)
    for ph, pcol in ((2, C_CYAN), (8, C_AMBER)):
        px = 167 - (((fi + ph) * 12) % span)
        c.hline(max(24, px - 5), px, 36, C_DEEP_TEAL if pcol == C_CYAN else C_STEEL)
        c.hline(max(24, px - 5), max(24, px - 3), 36, pcol)

    # Mid-corridor data streams zipping softly behind the hollow letter windows (y=12, y=20, y=27)
    mid_streams = [
        # (y, direction, phase_off, col_head, col_tail)
        (12, +1, 1, C_CYAN, C_DEEP_TEAL),
        (20, -1, 5, C_AMBER, C_STEEL),
        (27, +1, 9, C_CYAN, C_DEEP_TEAL),
    ]
    for my, direction, ph, hc, tc in mid_streams:
        step_pos = ((fi + ph) * 12) % span
        px = (24 + step_pos) if direction > 0 else (167 - step_pos)
        if direction > 0:
            c.hline(px, min(167, px + 8), my, tc)
            c.hline(min(167, px + 6), min(167, px + 8), my, hc)
        else:
            c.hline(max(24, px - 8), px, my, tc)
            c.hline(max(24, px - 8), max(24, px - 6), my, hc)

    # --- 4. Subtle Animated Radar Sweep & Sparse Floating Data Motes ---
    # Vertical soft radar pulse sweeping smoothly across x=20..171 (12px/f)
    rad_x = 20 + ((fi * 13) % 152)
    for ry in range(5, 35, 3):
        if c.pget(rad_x, ry) < 0:
            c.pset(rad_x, ry, C_DEEP_TEAL)

    # Sparse drifting ambient space/tech pixel motes strictly inside x=14..177
    motes = [
        (30, 6, +1, 0, C_DEEP_TEAL),
        (78, 33, -1, 4, C_STEEL),
        (114, 5, +1, 8, C_DEEP_TEAL),
        (156, 33, -1, 2, C_STEEL),
    ]
    for mx0, my0, mdir, mph, mcol in motes:
        shift = (((fi + mph) % 6) - 3) * mdir
        mx = mx0 + shift
        if 14 <= mx <= 177:
            c.fill_rect(mx, my0, 2, 1, mcol)

    return c


def render_banner_layers(fi: int) -> Dict[str, PixelCanvas]:
    """Produce all 5 synchronized Pixelsmith layers for frame `fi`:
      - `tech_bg`     (z=0)  : Animated transparent cyber-tech circuit matrix & radar sweep
      - `ghosting`    (z=10) : Clean unidirectional CRT phosphor ghost echo (-3px, +1px)
      - `rgb_shift`   (z=20) : Razor-crisp 1px warm/cool VTX chromatic split (2px on tear band!)
      - `wordmark_fx` (z=30) : 6 distinct creative geometric glyphs with H-Shift & V-Shift
      - `scanlines`   (z=40) : Crisp CRT horizontal scanlines clipped to opaque glyphs + rolling scan beam
    """
    tech_bg = _render_tech_bg(fi)
    raw = _render_raw_wordmark(fi)
    shifted, tear1_y, tear2_y = _apply_h_and_v_shift(raw, fi)
    op = shifted.data >= 0

    # --- Layer 0: GHOSTING (Unidirectional -3px, +1px phosphor trail ONLY — keeps hollow interiors crystal-clear!) ---
    ghost = PixelCanvas(BANNER_W, BANNER_H, XEVYRA_PALETTE_11, fill=-1)
    g_dx = 3 if fi not in (3, 9) else 4
    # Precompute a 1px dilated mask around glyphs so ghosting only peeks cleanly at true trailing offset (never fuzzy!)
    for y in range(BANNER_H):
        # Clean subtle 1-of-2 scanline phosphor persistence
        if y % 2 != 0:
            continue
        for x in range(BANNER_W):
            if not op[y, x]:
                continue
            # Only cast ghost from left-facing silhouette pixels so hollow interiors stay crisp & un-cluttered!
            if x > 0 and op[y, x - 1]:
                continue
            lx, ly = x - g_dx, y + 1
            if 13 <= lx < BANNER_W - 13 and 1 <= ly < BANNER_H - 1:
                if not op[ly, lx]:
                    ghost.pset(lx, ly, C_DEEP_TEAL)
                    if lx + 1 < BANNER_W - 13 and not op[ly, lx + 1]:
                        ghost.pset(lx + 1, ly, C_STEEL)

    # --- Layer 1: RGB SHIFT (Razor-crisp 1px VTX-RENDER chromatic split across ENTIRE word!) ---
    rgb = PixelCanvas(BANNER_W, BANNER_H, XEVYRA_PALETTE_11, fill=-1)
    for y in range(BANNER_H):
        on_tear = (tear1_y <= y < tear1_y + 2) or (tear2_y <= y < tear2_y + 2)
        shift_px = 2 if (on_tear and fi in (3, 9)) else 1
        for x in range(BANNER_W):
            if not op[y, x]:
                continue
            # Left-shifted warm channel (VTX Red/Orange analog -> Muted Amber / Hot Orange)
            lx = x - shift_px
            if 13 <= lx < BANNER_W - 13 and not op[y, lx]:
                rgb.pset(lx, y, C_ORANGE if on_tear else C_AMBER)
            # Right-shifted cool channel (VTX Cyan/Blue analog -> Electric Cyan / Deep Teal)
            rx = x + shift_px
            if 13 <= rx < BANNER_W - 13 and not op[y, rx]:
                rgb.pset(rx, y, C_CYAN if on_tear else C_DEEP_TEAL)

    # --- Layer 2: WORDMARK_FX (Main 6 creative glyphs with H-Shift & V-Shift) ---
    wordmark_fx = shifted.copy()

    # --- Layer 3: SCAN LINES (Crisp CRT horizontal scanline modulation clipped strictly to opaque glyph pixels!) ---
    scan = PixelCanvas(BANNER_W, BANNER_H, XEVYRA_PALETTE_11, fill=-1)
    scan_dim_map = {
        C_ICE: C_COLD_GRAY,
        C_COLD_GRAY: C_LIGHT_STEEL,
        C_LIGHT_STEEL: C_STEEL,
        C_STEEL: C_DARK_STEEL,
        C_CYAN: C_DEEP_TEAL,
        C_ORANGE: C_AMBER,
        C_AMBER: C_AMBER,
        C_DEEP_TEAL: C_DEEP_TEAL,
    }
    beam_y = CHAR_Y + int(round((fi / float(BANNER_FRAMES)) * (CHAR_H - 1)))

    for y in range(BANNER_H):
        is_scan_row = (y % 3 == 1)
        is_beam_row = (y == beam_y)
        if not is_scan_row and not is_beam_row:
            continue
        for x in range(BANNER_W):
            if not op[y, x]:
                continue
            base_col = int(wordmark_fx.data[y, x])
            if is_beam_row:
                scan.pset(x, y, C_ICE if base_col not in (C_ORANGE, C_AMBER) else C_ORANGE)
            elif is_scan_row:
                dim_col = scan_dim_map.get(base_col, base_col)
                if dim_col != base_col:
                    scan.pset(x, y, dim_col)

    # Clean micro glitch-tear signal dashes flanking the active tear band (strictly inside x=15..176!)
    pip_x1 = 15 + ((fi * 7) % 10)
    pip_x2 = 174 - ((fi * 7) % 8)
    scan.fill_rect(pip_x1, tear1_y, 3, 1, C_CYAN)
    scan.fill_rect(pip_x2, tear2_y, 3, 1, C_ORANGE)

    return {
        "tech_bg": tech_bg,
        "ghosting": ghost,
        "rgb_shift": rgb,
        "wordmark_fx": wordmark_fx,
        "scanlines": scan,
    }


def write_banner_visual_plan(asset_dir: Path, animated: bool) -> None:
    pal = list(XEVYRA_PALETTE_11)
    payload = {
        "schema": "pixelsmith-visual-plan/1",
        "intent": {
            "subject": "Xevyra itch.io Transparent Cyber-Glitch Wordmark Banner (VTX-RENDER Style, 32px PPU)",
            "role": "marketing_page_banner",
            "viewing_scale": "1x",
            "canvas": [BANNER_W, BANNER_H],
            "perspective": "front_2d_cyber_glitch_wordmark",
            "focal_hierarchy": ["wordmark_fx", "scanlines", "rgb_shift", "ghosting", "tech_bg"],
            "hard_constraints": [
                "Wordmark XEVYRA only (zero subtitle text, zero left emblem/logo)",
                "32px PPU native pixel density: 192x40 canvas exported exact 5x nearest-neighbor to 960x200",
                "Creative Ref #1 geometric design: each letter (X, E, V, Y, R, A) has its own distinct shape, color identity, and animated effect",
                "Whole-word glitch stack across explicit layers: Animated Tech BG, Ghosting, RGB Shift, H-Shift, V-Shift, and Scan Lines",
                "Transparent background (alpha=0) engineered for itch.io BG 2 (#111b2b) with zero dark outer fringe",
                "Horizontal safe margins >= 12px native (>= 60px final 5x) on both left and right",
                "Canonical locked 11-color Xevyra palette, 100% lineless, binary alpha (0 or 255)",
            ],
            "acceptance_criteria": [
                "Each character is visually distinct in geometric form, color ramp, and effect while reading clearly as XEVYRA",
                "Animated recessive cyber-tech background enhances depth without competing with foreground letters",
                "Whole-word Ghosting, RGB Shift, H-Shift, V-Shift, and CRT Scan Lines read sharply without black background artifacts or hollow clutter",
                "Zero dark outer fringe pixels (#080c14 / #111b2b) on transparent outer edges",
            ],
        },
        "planes": {
            "mode": "layered",
            "depth_order": ["tech_bg", "ghosting", "rgb_shift", "wordmark_fx", "scanlines"],
            "depth_density": {
                "tech_bg": "recessive low-contrast cyber circuit traces, segmented data rails, radar sweep, and blinking telemetry wings",
                "ghosting": "clean unidirectional CRT phosphor echo offset (-3px,+1px) preserving open hollow centers",
                "rgb_shift": "razor-crisp 1px warm-amber left / electric-cyan right chromatic split across all 6 characters",
                "wordmark_fx": "six distinct creative geometric letters with individual colors, styles, H-Shift, and V-Shift",
                "scanlines": "horizontal CRT scanline modulation clipped strictly to opaque glyph pixels plus rolling scan beam",
            },
            "layer_roles": {
                "tech_bg": "architecture",
                "ghosting": "vfx",
                "rgb_shift": "vfx",
                "wordmark_fx": "ui",
                "scanlines": "vfx",
            },
        },
        "anatomy": {
            "mode": "none",
            "reason": "Stylized multi-layer cyber-glitch geometric wordmark on transparent canvas",
        },
        "shape": {
            "silhouette_goal": "Iconic alternating hollow-wireframe and solid-monolith geometric XEVYRA letters (X hourglass, E solid slab, V hollow delta, Y solid triangle+stem, R architectural wireframe, A pure hollow delta)",
            "proportion_notes": "Core glyphs span x=19..172 with 7px inter-letter channels inside 192x40; keeps >=15px native (>=75px final) side margins",
            "negative_space_cues": "Generous transparent margins and crisp open hollow triangular cutouts inside X, V, R, and A",
            "key_readability_features": [
                "Bold solid-vs-hollow silhouette contrast across adjacent characters (hollow X -> solid E -> hollow V -> solid Y -> wireframe R -> hollow A)",
                "Distinct per-character color identities locked to the canonical Xevyra palette",
            ],
        },
        "form": {
            "mode": "volumetric_2d",
            "primary_masses": ["X_hourglass", "E_monolith", "V_delta", "Y_chrome_stem", "R_wireframe", "A_delta"],
            "plane_breaks": ["top_left_specular", "main_color_plane", "shaded_bevel", "crt_scanline_groove"],
        },
        "materials": {
            "tech_bg_circuit": {
                "surface_class": "metal",
                "palette_hex": [pal[2], pal[3], pal[4], pal[6], pal[7], pal[8]],
                "assigned_layers": ["tech_bg"],
                "strict_palette": True,
                "palette_roles": {
                    "shadow": [pal[2], pal[6]],
                    "mid": [pal[3], pal[4]],
                    "emissive": [pal[7], pal[8]],
                },
                "texture_conventions": {"dither_allowed": False, "cluster_scale": "recessive_cyber_tech_grid", "allow_repetition": True},
                "lighting_response": {"response_type": "low_contrast_tech_hud_backdrop", "emissive": True},
            },
            "ghost_phosphor": {
                "surface_class": "vfx",
                "palette_hex": [pal[3], pal[6]],
                "assigned_layers": ["ghosting"],
                "strict_palette": True,
                "palette_roles": {"mid": [pal[3], pal[6]]},
                "texture_conventions": {"dither_allowed": False, "cluster_scale": "scanline_phosphor_echo", "allow_repetition": True},
                "lighting_response": {"response_type": "emissive_ghost_trail", "emissive": True},
            },
            "rgb_chromatic": {
                "surface_class": "emissive",
                "palette_hex": [pal[6], pal[7], pal[8], pal[9]],
                "assigned_layers": ["rgb_shift"],
                "strict_palette": True,
                "palette_roles": {"warm_shift": [pal[8], pal[9]], "cool_shift": [pal[6], pal[7]]},
                "texture_conventions": {"dither_allowed": False, "cluster_scale": "1px_chromatic_fringe", "allow_repetition": True},
                "lighting_response": {"response_type": "chromatic_aberration_split", "emissive": True},
            },
            "wordmark_letters": {
                "surface_class": "emissive",
                "palette_hex": [pal[1], pal[3], pal[4], pal[5], pal[6], pal[7], pal[8], pal[9], pal[10]],
                "assigned_layers": ["wordmark_fx"],
                "strict_palette": True,
                "palette_roles": {
                    "terminal_bg": [pal[1]],
                    "steel_chrome": [pal[3], pal[4], pal[5], pal[10]],
                    "cyan_energy": [pal[6], pal[7]],
                    "amber_laser": [pal[8], pal[9]],
                },
                "texture_conventions": {"dither_allowed": False, "cluster_scale": "32ppu_geometric_glyphs", "allow_repetition": True},
                "lighting_response": {"response_type": "per_character_emissive_and_chrome", "emissive": True, "specular": True},
            },
            "crt_scanlines": {
                "surface_class": "vfx",
                "palette_hex": [pal[2], pal[3], pal[4], pal[5], pal[6], pal[7], pal[8], pal[9], pal[10]],
                "assigned_layers": ["scanlines"],
                "strict_palette": True,
                "palette_roles": {"scan_groove": [pal[2], pal[3], pal[4], pal[6], pal[8]], "scan_beam": [pal[7], pal[9], pal[10]]},
                "texture_conventions": {"dither_allowed": False, "cluster_scale": "crt_horizontal_scanlines", "allow_repetition": True},
                "lighting_response": {"response_type": "crt_scanline_modulation", "emissive": True},
            },
        },
        "palette_light": {
            "palette_source": "xevyra_gdd_canonical_10_plus_ice_specular",
            "light_dir": "top-left",
            "outline_mode": "lineless",
            "strict_palette": True,
            "value_hierarchy": "Bright cyan, hot-orange, and chrome-ice glyphs pop over #111b2b with razor 1px RGB Shift edges and clean trailing teal/steel ghosting",
            "hue_shift_notes": "Each letter showcases a distinct color band from Xevyra's canonical palette unified by shared whole-word RGB Shift & Scan Lines",
            "lighting": {
                "sources": [
                    {
                        "id": "key_top_left",
                        "kind": "directional",
                        "role": "primary",
                        "direction": "top-left",
                        "elevation_deg": 45,
                        "intensity": 1.0,
                        "color": pal[10],
                        "casts_shadow": False,
                        "affects_layers": ["wordmark_fx"],
                    },
                    {
                        "id": "crt_hologram_glow",
                        "kind": "emissive",
                        "role": "local",
                        "position": [96, 20],
                        "intensity": 1.3,
                        "color": pal[7],
                        "affects_layers": ["tech_bg", "ghosting", "rgb_shift", "wordmark_fx", "scanlines"],
                    },
                ],
                "ambient": {"color": pal[1], "intensity": 0.35},
            },
        },
        "pixel_grammar": {
            "cluster_strategy": "Crisp 5x-ready geometric wireframes & monoliths over a recessive cyber-tech grid with purposeful 1px RGB chromatic edges, scanline grooves, and clean unidirectional phosphor ghost trails",
            "dither_policy": "none",
            "no_dither_layers": ["tech_bg", "ghosting", "rgb_shift", "wordmark_fx", "scanlines"],
            "contour_rules": "100% lineless with zero #080c14 or #111b2b outer perimeter pixels touching alpha=0",
            "intentional_clusters": [
                {"label": "tech_bg_circuits_and_packets", "layer_id": "tech_bg", "kind": "particles", "reason": "Deliberate recessed tech grid dashes, radar sweep pips, blinking wing indicators, and traveling data packets"},
                {"label": "ghosting_scan_echoes", "layer_id": "ghosting", "kind": "particles", "reason": "Deliberate alternating-row unidirectional CRT phosphor ghosting behind wordmark"},
                {"label": "rgb_chromatic_fringes", "layer_id": "rgb_shift", "kind": "accent", "reason": "Deliberate 1-2px chromatic aberration edges on all 6 letters"},
                {"label": "six_geometric_letters", "layer_id": "wordmark_fx", "kind": "decorative", "reason": "Six distinct geometric X E V Y R A characters and internal micro star/pulse effects"},
                {"label": "crt_scanline_rows", "layer_id": "scanlines", "kind": "decorative", "reason": "Deliberate horizontal CRT scanlines and flanking glitch bits"},
            ],
        },
        "motion": {
            "mode": "animated" if animated else "none",
            "action_intent": "12-frame seamless VTX-RENDER cyber-glitch loop combining an animated recessive cyber-tech circuit/radar background with 6 distinct per-character animations, whole-word H-Shift slices, V-Shift pulses, RGB Shift expansion, Ghosting echo, and rolling CRT Scan Lines",
            "motion_hierarchy": {
                "focal_layers": ["wordmark_fx", "scanlines"],
                "primary_movers": ["wordmark_fx", "rgb_shift"],
                "secondary_movers": ["scanlines"],
                "ambient_movers": ["tech_bg", "ghosting"],
                "quiet_layers": [],
                "exempt_layers": [],
            },
        },
        "scene_coherence": {
            "pixel_scale": "192x40 native 32px-PPU transparent pixel art exported exact 5x nearest-neighbor to 960x200",
            "perspective": "Flat front-facing stylized VTX-RENDER cyber-glitch game wordmark over animated tech grid",
            "focal_hierarchy": ["wordmark_fx", "scanlines", "rgb_shift", "ghosting", "tech_bg"],
            "depth_structure": "Transparent alpha -> Animated Cyber-Tech BG -> Unidirectional Ghosting -> 1px RGB Shift -> 6 creative geometric glyphs (H/V Shift) -> CRT Scan Lines",
            "detail_density_rules": "Recessive low-contrast animated tech grid stays behind bright high-contrast foreground characters",
        },
    }
    write_json(asset_dir / "visual_plan.json", payload)


def write_banner_scene(asset_dir: Path, num_frames: int) -> None:
    pal = list(XEVYRA_PALETTE_11)

    def _layer(lid: str, lname: str, z: int, role: str, mat: str) -> dict:
        d = {
            "id": lid,
            "name": lname,
            "kind": "sprite" if num_frames > 1 else "pgrid",
            "z": z,
            "opacity": 255,
            "blend_mode": "normal",
            "semantic_role": role,
            "material": mat,
            "connectivity_policy": "scatter",
            "allow_holes": True,
            "strict_palette": True,
        }
        if num_frames > 1:
            d["sources"] = [f"frames/{lid}_f{i:02d}.pgrid" for i in range(num_frames)]
            d["allow_manual_continuous_patches"] = True
        else:
            d["source"] = f"frames/{lid}_f00.pgrid"
        return d

    scene = {
        "schema": "pixelsmith-scene/1",
        "name": SLUG,
        "canvas": {"width": BANNER_W, "height": BANNER_H},
        "color_mode": "indexed",
        "palette": pal,
        "frames": int(num_frames),
        "duration_ms": BANNER_DURATION_MS,
        "loop": num_frames > 1,
        "direction": "forward",
        "layers": [
            _layer("tech_bg", "AnimatedTechBG", 0, "architecture", "tech_bg_circuit"),
            _layer("ghosting", "GhostingEcho", 10, "vfx", "ghost_phosphor"),
            _layer("rgb_shift", "RGBShiftSplit", 20, "vfx", "rgb_chromatic"),
            _layer("wordmark_fx", "WordmarkHVGlyphs", 30, "ui", "wordmark_letters"),
            _layer("scanlines", "CRTScanLines", 40, "vfx", "crt_scanlines"),
        ],
    }
    write_json(asset_dir / "scene.json", scene)


def composite_banner_frame(fi: int) -> PixelCanvas:
    layers = render_banner_layers(fi)
    comp = layers["tech_bg"].copy()
    comp.blit(layers["ghosting"], 0, 0)
    comp.blit(layers["rgb_shift"], 0, 0)
    comp.blit(layers["wordmark_fx"], 0, 0)
    comp.blit(layers["scanlines"], 0, 0)
    return comp


def build_banner(root_dir: Path = ROOT_DIR, master_only: bool = False) -> PixelCanvas:
    asset_dir = root_dir / "banner"
    n_frames = 1 if master_only else BANNER_FRAMES

    comp_f0: PixelCanvas | None = None
    for fi in range(n_frames):
        layers = render_banner_layers(fi)
        for lid, canvas in layers.items():
            canvas.save_pgrid(asset_dir / "frames" / f"{lid}_f{fi:02d}.pgrid")
        if fi == 0:
            comp_f0 = layers["tech_bg"].copy()
            comp_f0.blit(layers["ghosting"], 0, 0)
            comp_f0.blit(layers["rgb_shift"], 0, 0)
            comp_f0.blit(layers["wordmark_fx"], 0, 0)
            comp_f0.blit(layers["scanlines"], 0, 0)
            comp_f0.save_png(asset_dir / "master_f0_1x.png", scale=1)
            comp_f0.save_png(asset_dir / "master_f0_5x.png", scale=BANNER_SCALE)

    write_banner_visual_plan(asset_dir, animated=not master_only)
    write_banner_scene(asset_dir, num_frames=n_frames)
    assert comp_f0 is not None
    return comp_f0


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--master-only", action="store_true")
    args = parser.parse_args()
    build_banner(master_only=args.master_only)
    print(f"[OK] Built {SLUG} v3.1 192x40 ({'master F0 only' if args.master_only else f'{BANNER_FRAMES} frames'})")
