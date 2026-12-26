"""Build v2 Area 2: REACTOR (Thermal Corridor Interior — 5 Separated Layers, 270x480).

Locked strictly to REACTOR_PALETTE_7 (#111b2b, #253449, #3c536b, #71869a, #a9b8c5, #c77b3e, #ffad52 — ZERO cyan):
  1. Area02_Reactor_BackWall (1f static): Blender 5.3.1 3D-to-pixel Thermal Corridor locked to
     REACTOR_PALETTE_7, despeckled, calm continuous floor y=326..407, clipped to inset=7 chamfer mask.
  2. Area02_Reactor_FX_Back (8f loop): Ultra-sparse perforated rising thermal convection ribbons,
     ascending ember cinders & wall radiator glow pulses (<= 18% interior cov, 0 dark blobs on Normal UI.Image).
  3. Area02_Reactor_Hero (8f loop): Heavy central plasma containment furnace column with surging molten
     waves & rotating turbine collar, continuous overhead gantry girder (x=64..206, zero floating parts),
     flanking reciprocating-piston radiator towers, bubbling pressure gauges & articulated thermal vent arms.
  4. Area02_Reactor_FX_Front (8f loop): Twin synchronized superheated steam/plasma exhaust plumes above
     LOCK_BOX, foreground rising embers & pressure-relief spark bursts (0 silver in LOCK_BOX, 0 in LABEL_BAND).
  5. Area02_Reactor_ForeArch (1f static): Heavy thermal blast-door chamfered bulkhead bezel
     (x=12..257, y=40..438, uniform >= 14px thickness, 0% #111b2b outer rim) + draped insulated conduit hoses.
"""
from __future__ import annotations

import argparse
import math
from pathlib import Path
from typing import Dict

import numpy as np
from PIL import Image

import world_common as wc

R_VOID = wc.R_VOID
R_DARK = wc.R_DARK
R_MID = wc.R_MID
R_LIGHT = wc.R_LIGHT
R_SILVER = wc.R_SILVER
R_AMBER = wc.R_AMBER
R_GOLD = wc.R_GOLD

RAW_REACTOR_CONCEPT = wc.ROOT_DIR / "area02_reactor" / "raw_concept" / "reactor_backwall_raw.png"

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


def _draw_hazard_stripe(c: wc.WorldCanvas, x: int, y: int, w: int, h: int, hot_c: int = R_GOLD, dark_c: int = R_DARK) -> None:
    for dy in range(h):
        for dx in range(w):
            band = ((dx + dy) // 3) % 2 == 0
            c.pset(x + dx, y + dy, (hot_c if (dx + dy) % 6 < 2 else R_AMBER) if band else dark_c)


def _vent_arm_nozzle_y(frame_idx: int) -> int:
    phase = (2.0 * math.pi * (frame_idx % wc.NUM_FRAMES)) / wc.NUM_FRAMES
    # Smoothly sweeps upper thermal exhaust vents y=150..186 (strictly above LOCK_BOX y=224..256)
    return int(round(168 - 16 * math.cos(phase)))


# -----------------------------------------------------------------------------
# LAYER 1: Area02_Reactor_BackWall (3D-to-Pixel Hybrid, 1f static)
# -----------------------------------------------------------------------------
def build_reactor_backwall(raw_concept_path: Path = RAW_REACTOR_CONCEPT) -> wc.WorldCanvas:
    if not raw_concept_path.exists():
        raise FileNotFoundError(f"Missing Reactor BackWall raw concept: {raw_concept_path}")
    raw_img = Image.open(raw_concept_path).convert("RGB")
    c = wc.quantize_concept_to_backwall(
        raw_img,
        palette_hex=wc.REACTOR_PALETTE_7,
        inset=wc.PARALLAX_BLEED,
        despeckle_passes=2,
        calm_label_band=True,
    )
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 2: Area02_Reactor_FX_Back (8f loop, sparse perforated <= 18% cov, 0 dark blobs)
# -----------------------------------------------------------------------------
def build_reactor_fx_back(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.REACTOR_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES

    # 1. Thin rising thermal convection heat ribbons flanking behind the central plasma column
    # Strictly luminous warm/light tones (R_AMBER, R_GOLD, R_SILVER, R_LIGHT) — ZERO dark blobs!
    ribbon_xs = [84, 90, 96, 174, 180, 186]
    for idx, rx in enumerate(ribbon_xs):
        speed_px = 10
        y_base = 286 - ((f * speed_px + idx * 23) % 160)
        seg_len = 22 + (idx % 3) * 7
        for k in range(seg_len):
            py = y_base - k
            if 90 <= py <= 294:
                wobble = int(round(math.sin(phase + py * 0.14 + idx)))
                col = R_SILVER if k < 2 else (R_GOLD if k < seg_len - 8 else R_AMBER)
                c.fill_rect(rx + wobble, py, 2 if idx in (1, 4) else 1, 1, col)

        y_base2 = 286 - ((f * speed_px + idx * 23 + 80) % 160)
        for k in range(14):
            py = y_base2 - k
            if 90 <= py <= 294:
                wobble = int(round(math.sin(phase + py * 0.14 + idx + 2.0)))
                c.pset(rx + wobble, py, R_GOLD if k < 8 else R_AMBER)

    # 2. Perforated expanding thermal heat-wave chevron ticks behind furnace core flanks
    wave_spread = 2 + (f % 4) * 3
    for wy in (132, 168, 204, 240, 272):
        for side in (-1, 1):
            wx0 = 135 + side * (36 + wave_spread)
            for k in range(0, 12, 3):
                c.fill_rect(wx0 + side * k, wy - 1 + (k % 2), 2, 2, R_GOLD if k < 6 else R_AMBER)

    # 3. Ascending glowing ember sparks drifting smoothly upward through the furnace corridor depth
    embers = [
        (68, 274, 0), (80, 220, 2), (104, 174, 5), (166, 182, 1),
        (188, 248, 3), (200, 198, 6), (62, 168, 4), (208, 158, 7),
        (112, 118, 2), (158, 124, 6), (76, 136, 1), (194, 130, 5),
        (88, 302, 3), (182, 296, 7), (64, 236, 5), (206, 230, 1),
        (72, 108, 4), (198, 110, 0),
    ]
    for ex, ey_start, p_off in embers:
        step = (f + p_off) % wc.NUM_FRAMES
        ey = ey_start - step * 8
        drift_x = int(round(2.0 * math.sin(phase + p_off)))
        if 76 <= ey <= 316:
            hot = (step % 3) == 0
            c.fill_rect(ex + drift_x, ey, 2, 2, R_GOLD if hot else R_AMBER)
            if hot and (step % 6 == 0):
                c.pset(ex + drift_x, ey, R_SILVER)

    # 4. Synchronized pulsing ember glow ticks inside left & right recessed radiator wall bays
    wall_vents = [
        (36, 122, 0), (38, 154, 2), (40, 188, 4), (42, 222, 6), (44, 254, 1),
        (229, 122, 1), (227, 154, 3), (225, 188, 5), (223, 222, 7), (221, 254, 2),
        (56, 140, 3), (58, 176, 5), (210, 140, 2), (208, 176, 4),
    ]
    for wx, wy, p_off in wall_vents:
        st = (f + p_off) % wc.NUM_FRAMES
        if st in (0, 1, 2):
            c.fill_rect(wx, wy, 5, 2, R_GOLD if st == 0 else R_AMBER)
        elif st == 4:
            c.fill_rect(wx, wy, 3, 2, R_SILVER)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 3: Area02_Reactor_Hero (8f loop — Furnace Column, Reciprocating Pistons & Gantry Shutters)
# -----------------------------------------------------------------------------
def build_reactor_hero(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.REACTOR_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES
    cx = 135

    # -------------------------------------------------------------------------
    # A. HEAVY ARMORED MAGMA CONDUIT HOSES LINKING SIDE RADIATORS -> CENTRAL HEARTH
    # -------------------------------------------------------------------------
    c.draw_catenary(74, 304, 100, 312, 7, R_DARK, thickness=4, highlight_color=R_MID)
    c.draw_catenary(76, 312, 98, 322, 5, R_AMBER, thickness=2, highlight_color=R_GOLD)
    c.draw_catenary(196, 304, 170, 312, 7, R_DARK, thickness=4, highlight_color=R_MID)
    c.draw_catenary(194, 312, 172, 322, 5, R_AMBER, thickness=2, highlight_color=R_GOLD)

    # -------------------------------------------------------------------------
    # B. FLANKING TWIN THERMAL RADIATOR TOWERS WITH ANIMATED RECIPROCATING PISTONS
    # -------------------------------------------------------------------------
    for side in (-1, 1):
        tx0 = 48 if side == -1 else 178
        tw = 44

        # Outer Molten Pressure Gauge Tube (x=50..62 / x=208..220, y=224..286)
        gx = 50 if side == -1 else 208
        _draw_beveled_plate(c, gx, 220, 14, 6, R_MID, R_LIGHT, R_DARK)
        _draw_beveled_plate(c, gx, 276, 14, 6, R_MID, R_LIGHT, R_DARK)
        c.fill_rect(gx + 2, 226, 10, 50, R_VOID)
        # Surging incandescent magma fluid level (opposite phase left vs right!)
        lvl_h = 30 + int(round(5 * math.sin(phase + (0.0 if side == -1 else math.pi))))
        c.fill_rect(gx + 4, 276 - lvl_h, 6, lvl_h, R_AMBER)
        c.fill_rect(gx + 5, 276 - lvl_h + 2, 4, max(4, lvl_h - 4), R_GOLD)
        c.vline(gx + 5, 228, 274, R_SILVER)  # crisp vertical glass specular catchlight
        # Rising incandescent bubble inside gauge tube
        bub_y = 270 - ((f * 5 + (0 if side == -1 else 20)) % 36)
        c.fill_rect(gx + 7, bub_y, 2, 2, R_SILVER)
        # Horizontal dark pressure clamp rings around gauge
        for gy_c in (238, 256):
            c.hline(gx + 1, gx + 12, gy_c, R_MID)
            c.hline(gx + 1, gx + 12, gy_c + 1, R_DARK)

        # Inner Reciprocating Hydraulic Cooling Piston Assembly (x=66..90 / x=180..204)
        px = 68 if side == -1 else 182
        piston_shift = int(round(7.0 * math.sin(phase + (0.0 if side == -1 else math.pi))))
        head_y = 216 + piston_shift

        # Bright polished steel piston rod sliding vertically into the radiator sleeve!
        c.fill_rect(px + 6, head_y + 10, 8, 260 - (head_y + 10), R_LIGHT)
        c.vline(px + 7, head_y + 10, 260, R_SILVER)
        c.vline(px + 13, head_y + 10, 260, R_MID)
        # Heavy piston compression head with glowing amber heat-ring
        _draw_beveled_plate(c, px + 1, head_y, 18, 12, R_MID, R_SILVER, R_DARK, rivet_c=R_DARK)
        c.fill_rect(px + 4, head_y + 4, 12, 4, R_AMBER if piston_shift >= 0 else R_GOLD)
        c.hline(px + 5, px + 14, head_y + 5, R_GOLD if piston_shift >= 0 else R_SILVER)

        # Lower Finned Armored Radiator Block & Hearth Base (y=260..324, planted firmly above y=334!)
        _draw_beveled_plate(c, tx0, 260, tw, 64, R_DARK, R_MID, R_DARK, rivet_c=R_LIGHT)
        # Stacked horizontal armored cooling fins glowing warm ember inside
        c.fill_rect(tx0 + 6, 266, tw - 12, 24, R_VOID)
        for fi_i in range(4):
            fy = 268 + fi_i * 6
            lit_fin = ((f + fi_i + (0 if side == -1 else 2)) % 4) in (0, 1)
            c.hline(tx0 + 8, tx0 + tw - 9, fy, R_GOLD if lit_fin else R_AMBER)
            c.hline(tx0 + 8, tx0 + tw - 9, fy + 2, R_MID)
            c.hline(tx0 + 8, tx0 + tw - 9, fy + 3, R_DARK)
        # Heavy stepped footing shoes & hazard bar
        _draw_hazard_stripe(c, tx0 + 6, 295, tw - 12, 6, R_GOLD, R_DARK)
        _draw_beveled_plate(c, tx0 + 3, 306, 14, 18, R_MID, R_LIGHT, R_DARK)
        _draw_beveled_plate(c, tx0 + tw - 17, 306, 14, 18, R_MID, R_LIGHT, R_DARK)
        # Ground contact shadow band
        c.hline(tx0 + 2, tx0 + tw - 3, 324, R_VOID)

    # -------------------------------------------------------------------------
    # C. CONTINUOUS CEILING GANTRY GIRDER, OVERHEAD EXHAUST HOOD & CENTRAL FURNACE COLUMN
    # -------------------------------------------------------------------------
    # 1. Continuous Riveted Steel Overhead Gantry Crossbeam (x=64..206, y=60..69) + Twin Mounting Pylons (y=53..62)
    # Guarantees ZERO floating ceiling parts even under +-6px parallax!
    _draw_beveled_plate(c, cx - 71, 61, 142, 8, R_DARK, R_MID, R_DARK)
    c.hline(cx - 70, cx + 69, 62, R_LIGHT)
    c.hline(cx - 68, cx + 67, 65, R_MID)
    for rx in range(cx - 64, cx - 42, 6):
        c.fill_rect(rx, 64, 3, 2, R_VOID)
    for rx in range(cx + 43, cx + 65, 6):
        c.fill_rect(rx, 64, 3, 2, R_VOID)
    for side in (-1, 1):
        px = cx + side * 56 - 4
        _draw_beveled_plate(c, px, 53, 8, 10, R_MID, R_LIGHT, R_DARK)

    # 2. Heavy Ribbed Overhead Furnace Exhaust Hood & Upper Clamp Ring (y=58..118)
    _draw_beveled_plate(c, cx - 40, 58, 80, 18, R_DARK, R_MID, R_DARK, rivet_c=R_LIGHT)
    _draw_beveled_plate(c, cx - 32, 74, 64, 22, R_MID, R_LIGHT, R_DARK, rivet_c=R_DARK)
    # Recessed glowing thermal exhaust louver grille on hood
    for fx in range(cx - 26, cx + 26, 6):
        c.fill_rect(fx, 78, 3, 14, R_VOID)
        c.fill_rect(fx + 1, 82, 2, 7, R_AMBER if ((f + fx) % 4 != 0) else R_GOLD)
        c.vline(fx + 3, 78, 91, R_LIGHT)
    # Heavy twin upper hydraulic pressure cylinders clamping hood to core collar
    for side in (-1, 1):
        hx = cx + side * 36 - 5
        _draw_beveled_plate(c, hx, 68, 10, 36, R_MID, R_LIGHT, R_DARK)
        c.fill_rect(hx + 3, 75, 4, 20, R_LIGHT if side == -1 else R_DARK)
        c.fill_rect(hx + 2, 96, 6, 4, R_GOLD)

    # Heavy Octagonal Upper Containment Collar Ring (y=96..118, x=97..173)
    _draw_beveled_plate(c, cx - 38, 96, 76, 12, R_MID, R_SILVER, R_DARK, rivet_c=R_DARK)
    _draw_beveled_plate(c, cx - 33, 108, 66, 10, R_DARK, R_LIGHT, R_DARK)
    # Pulsing amber/gold thermal pressure load bar segments
    for seg_i in range(5):
        sx = cx - 24 + seg_i * 10
        lit = ((f + seg_i) % 4) in (0, 1)
        c.fill_rect(sx, 111, 7, 4, R_GOLD if lit else R_VOID)
        if lit and ((f + seg_i) % 4 == 0):
            c.hline(sx + 1, sx + 5, 111, R_SILVER)

    # 3. Heavy Armored Tiered Blast-Hearth Pedestal (y=280..334 — cleanly ABOVE LABEL_BAND y=336!)
    # Thick angled structural knee buttresses bracing the plasma column down to the hearth
    c.fill_poly([(cx - 34, 256), (cx - 26, 256), (cx - 46, 294), (cx - 53, 294)], R_MID)
    c.line(cx - 34, 256, cx - 53, 294, R_LIGHT, 1)
    c.fill_poly([(cx + 26, 256), (cx + 34, 256), (cx + 53, 294), (cx + 46, 294)], R_DARK)
    c.line(cx + 26, 256, cx + 46, 294, R_MID, 1)

    _draw_beveled_plate(c, cx - 34, 280, 68, 14, R_MID, R_SILVER, R_DARK)
    _draw_beveled_plate(c, cx - 44, 294, 88, 16, R_MID, R_LIGHT, R_DARK, rivet_c=R_DARK)
    _draw_beveled_plate(c, cx - 52, 310, 104, 16, R_DARK, R_MID, R_DARK, rivet_c=R_LIGHT)
    # Tapered bottom base plate & crisp contact shadow at y=334
    c.fill_poly([(cx - 52, 326), (cx + 52, 326), (cx + 44, 333), (cx - 44, 333)], R_DARK)
    c.hline(cx - 50, cx + 50, 326, R_MID)
    c.hline(cx - 46, cx + 46, 334, R_VOID)
    # Bold amber/gold industrial blast-hazard bumper plates on pedestal wings
    _draw_hazard_stripe(c, cx - 48, 313, 16, 8, R_GOLD, R_DARK)
    _draw_hazard_stripe(c, cx + 33, 313, 16, 8, R_GOLD, R_DARK)
    # Recessed glowing molten furnace intake vents in center of pedestal
    c.fill_rect(cx - 24, 298, 48, 10, R_VOID)
    for vx in range(cx - 20, cx + 20, 6):
        hot = ((f + vx // 6) % 2) == 0
        c.fill_rect(vx, 300, 4, 6, R_GOLD if hot else R_AMBER)
    c.fill_rect(cx - 28, 314, 56, 8, R_VOID)
    for vx in range(cx - 24, cx + 24, 8):
        c.fill_rect(vx, 316, 5, 4, R_AMBER)
        c.hline(vx, vx + 4, 316, R_GOLD if ((f // 2) % 2 == 0) else R_AMBER)

    # 4. Tall Incandescent Plasma Containment Furnace Column (y=118..280, x=104..166)
    c.fill_rect(cx - 28, 118, 56, 162, R_VOID)
    c.fill_rect(cx - 23, 118, 46, 162, R_DARK)
    c.fill_rect(cx - 18, 118, 36, 162, R_VOID)

    # Surging molten plasma column (#c77b3e outer sheath -> #ffad52 blazing plasma -> #a9b8c5 white-hot undulating core)
    col_hw = 13 + (1 if f in (1, 2, 5, 6) else 0)
    c.fill_rect(cx - col_hw, 120, col_hw * 2, 158, R_AMBER)
    c.fill_rect(cx - col_hw + 4, 120, (col_hw - 4) * 2, 158, R_GOLD)

    # Undulating white-hot molten plasma filament climbing smoothly inside column
    for py in range(120, 278):
        if 224 <= py <= 256:
            continue  # keep LOCK_BOX dark & calm
        sway = int(round(2.5 * math.sin(phase - py * 0.12)))
        c.fill_rect(cx + sway - 2, py, 4, 1, R_SILVER)

    # Rising incandescent plasma surge wave rings (8f * 3px = 24px exact seamless closed loop!)
    ring_period = 24
    ring_shift = (f * 3) % ring_period
    for ry in range(122, 276):
        if (ry + ring_shift) % ring_period in (0, 1):
            if not (224 <= ry <= 256):
                c.hline(cx - 21, cx + 21, ry, R_GOLD)
                c.hline(cx - 15, cx + 15, ry, R_SILVER)

    # 5. Central Bulbous Armored Thermal Turbine Drum & Twin Curved Pressure Return Loops (y=152..212)
    # Gives Area 2 REACTOR a muscular, unmistakable industrial reactor silhouette distinct from Area 1 LAB!
    for side in (-1, 1):
        # Curved heavy steel + glowing sight-glass pressure bypass manifolds arching out to cx +- 44
        loop_x_in = cx + side * 31
        loop_x_out = cx + side * 44
        c.line(loop_x_in, 154, loop_x_out, 162, R_DARK, 5)
        c.line(loop_x_in, 153, loop_x_out, 161, R_MID, 3)
        c.fill_rect(loop_x_out - 3, 161, 7, 44, R_DARK)
        c.fill_rect(loop_x_out - 2, 162, 5, 42, R_MID if side == -1 else R_DARK)
        c.vline(loop_x_out - 2, 162, 203, R_LIGHT if side == -1 else R_MID)
        # Glowing molten sight-glass slit inside bypass manifold
        c.fill_rect(loop_x_out - 1, 170, 3, 24, R_VOID)
        c.fill_rect(loop_x_out, 172, 2, 20, R_GOLD if ((f + side) % 2 == 0) else R_AMBER)
        # Bolted elbow flanges
        _draw_beveled_plate(c, loop_x_out - 4, 164, 9, 5, R_LIGHT, R_SILVER, R_DARK)
        _draw_beveled_plate(c, loop_x_out - 4, 196, 9, 5, R_LIGHT, R_SILVER, R_DARK)
        c.line(loop_x_out, 204, loop_x_in, 212, R_DARK, 5)
        c.line(loop_x_out, 203, loop_x_in, 211, R_MID, 3)

    _draw_beveled_plate(c, cx - 35, 162, 70, 9, R_MID, R_SILVER, R_DARK, rivet_c=R_DARK)
    _draw_beveled_plate(c, cx - 35, 195, 70, 9, R_MID, R_LIGHT, R_DARK, rivet_c=R_DARK)
    # Recessed glowing drum viewport with horizontally rotating heavy armored turbine teeth!
    c.fill_rect(cx - 26, 171, 52, 24, R_VOID)
    c.fill_rect(cx - 22, 173, 44, 20, R_AMBER)
    c.fill_rect(cx - 16, 175, 32, 16, R_GOLD)
    c.fill_rect(cx - 6, 177, 12, 12, R_SILVER)
    # 4 heavy steel turbine vanes marching seamlessly left-to-right across the 52px drum width (period 16px, 2px/frame * 8 = 16px!)
    vane_shift = (f * 2) % 16
    for vx_rel in range(-16, 60, 16):
        vx = cx - 26 + vx_rel + vane_shift
        if cx - 26 <= vx <= cx + 22:
            vw = min(6, cx + 26 - vx)
            if vw >= 3:
                _draw_beveled_plate(c, vx, 172, vw, 22, R_DARK, R_LIGHT, R_DARK)
                c.fill_rect(vx + 1, 181, max(1, vw - 2), 4, R_MID)

    # 6. Heavy Dark Armored Blast Collar across LOCK_BOX (y=224..256) so white LockIcon pops cleanly!
    _draw_beveled_plate(c, cx - 29, 224, 58, 32, R_DARK, R_MID, R_DARK)
    c.fill_rect(cx - 20, 228, 40, 24, R_VOID)
    # Subtle subdued amber horizontal heat slits behind padlock (0 silver, low contrast)
    for ly in (232, 239, 246):
        c.hline(cx - 14, cx + 14, ly, R_AMBER)
        c.hline(cx - 10, cx + 10, ly + 1, R_DARK)

    # 7. External Armored Heat-Shield Vertical Pillars & Horizontal Clamping Ribs
    for band_y in (140, 212, 260):
        c.fill_rect(cx - 31, band_y, 62, 6, R_MID)
        c.hline(cx - 31, cx + 30, band_y, R_LIGHT)
        c.hline(cx - 31, cx + 30, band_y + 5, R_DARK)
        c.fill_rect(cx - 6, band_y + 1, 12, 4, R_DARK)
        c.fill_rect(cx - 4, band_y + 2, 8, 2, R_GOLD)

    _draw_beveled_plate(c, cx - 34, 116, 9, 166, R_MID, R_SILVER, R_DARK)
    _draw_beveled_plate(c, cx + 25, 116, 9, 166, R_DARK, R_LIGHT, R_DARK)
    for cy_b in range(126, 274, 28):
        _draw_beveled_plate(c, cx - 36, cy_b, 11, 8, R_LIGHT, R_SILVER, R_DARK)
        _draw_beveled_plate(c, cx + 25, cy_b, 11, 8, R_MID, R_LIGHT, R_DARK)
        c.fill_rect(cx - 33, cy_b + 3, 2, 2, R_DARK)
        c.fill_rect(cx + 31, cy_b + 3, 2, 2, R_DARK)

    # Crisp glass specular highlights along chamber edges
    for gy0, gy1 in [(122, 136), (148, 160), (204, 210), (268, 276)]:
        c.vline(cx - 21, gy0, gy1, R_SILVER)
        c.vline(cx + 20, gy0 + 2, gy1 - 1, R_LIGHT)

    # -------------------------------------------------------------------------
    # D. OVERHEAD ARTICULATED THERMAL EXHAUST VENT ARMS (Bolted solidly onto ceiling gantry!)
    # -------------------------------------------------------------------------
    noz_y = _vent_arm_nozzle_y(f)
    for side in (-1, 1):
        car_x = cx + side * 56
        # Heavy ceiling carriage clamped onto continuous overhead gantry crossbeam (y=60..74)
        _draw_beveled_plate(c, car_x - 8, 60, 16, 14, R_MID, R_LIGHT, R_DARK)
        c.fill_rect(car_x - 4, 65, 8, 4, R_GOLD)

        sh_x, sh_y = car_x, 74
        el_x = cx + side * int(round(68 + 5 * math.sin(phase)))
        el_y = int(round(74 + (noz_y - 74) * 0.54))
        hd_x = cx + side * 44
        hd_y = noz_y

        # Heavy armored thermal exhaust conduit boom (2-tone lineless)
        c.line(sh_x, sh_y, el_x, el_y, R_DARK, 6)
        c.line(sh_x - side, sh_y, el_x - side, el_y, R_MID, 3)
        c.line(sh_x - side * 2, sh_y, el_x - side * 2, el_y, R_LIGHT, 1)

        c.line(el_x, el_y, hd_x, hd_y, R_DARK, 5)
        c.line(el_x, el_y - 1, hd_x, hd_y - 1, R_MID, 2)
        c.line(el_x, el_y - 2, hd_x, hd_y - 2, R_LIGHT, 1)

        # Rotary pressure valve elbow with blazing amber cap
        c.fill_ellipse(el_x, el_y, 5, 5, R_MID)
        c.fill_ellipse(el_x - 1, el_y - 1, 3, 3, R_LIGHT)
        c.fill_rect(el_x - 1, el_y - 1, 3, 3, R_GOLD)

        # Heavy thermal pressure-vent nozzle housing
        _draw_beveled_plate(c, hd_x - 6, hd_y - 6, 12, 12, R_MID, R_SILVER, R_DARK)
        tip_x = hd_x + 5 if side == -1 else hd_x - 7
        c.fill_rect(tip_x, hd_y - 4, 3, 8, R_AMBER)
        c.fill_rect(tip_x + (1 if side == -1 else 0), hd_y - 2, 2, 4, R_GOLD)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 4: Area02_Reactor_FX_Front (8f loop — Exhaust Steam Plumes, Embers & Relief Sparks)
# -----------------------------------------------------------------------------
def build_reactor_fx_front(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.REACTOR_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    cx = 135
    noz_y = _vent_arm_nozzle_y(f)

    # 1. Twin Synchronized Superheated Plasma/Steam Vent Jets (y=150..186 — cleanly ABOVE LOCK_BOX & LABEL_BAND!)
    # Start F0 on active full-jet burst_cycle=1 so Master Frame 0 poster showcases the dramatic thermal plumes!
    burst_cycle = (f + 1) % 4  # F0: full jet, F1: dissipate puff, F2: residual spark, F3: ignite
    for side in (-1, 1):
        # Shoot inward toward the central turbine core from both exhaust nozzles!
        nx = cx + side * 37
        inward = -side
        if burst_cycle == 0:
            c.draw_star_glint(nx, noz_y, 3, R_SILVER, R_GOLD)
            c.hline(nx, nx + inward * 12, noz_y, R_GOLD)
            c.hline(nx, nx + inward * 7, noz_y, R_SILVER)
        elif burst_cycle == 1:
            c.hline(nx, nx + inward * 24, noz_y, R_SILVER)
            c.hline(nx, nx + inward * 28, noz_y - 1, R_GOLD)
            c.hline(nx, nx + inward * 28, noz_y + 1, R_GOLD)
            c.line_dashed(nx + inward * 4, noz_y - 2, nx + inward * 26, noz_y - 2, R_AMBER, dash=4, gap=2, phase=f)
            c.line_dashed(nx + inward * 4, noz_y + 2, nx + inward * 26, noz_y + 2, R_AMBER, dash=4, gap=2, phase=f + 1)
            c.draw_star_glint(nx, noz_y, 3, R_SILVER, R_GOLD)
        elif burst_cycle == 2:
            c.line_dashed(nx + inward * 6, noz_y, nx + inward * 30, noz_y, R_GOLD, dash=5, gap=3, phase=f)
            c.fill_rect(nx + inward * 22, noz_y - 3, 3, 2, R_AMBER)
            c.fill_rect(nx + inward * 26, noz_y + 2, 3, 2, R_GOLD)
            c.draw_star_glint(nx, noz_y, 2, R_GOLD, R_AMBER)
        else:
            c.fill_rect(nx + inward * 14, noz_y - 2, 2, 2, R_AMBER)
            c.fill_rect(nx + inward * 24, noz_y + 1, 2, 2, R_GOLD)

    # 2. Industrial Thermal Pressure-Warning Brackets flanking the exhaust plane
    tick_off = f % 4
    for side in (-1, 1):
        tx = cx + side * 40
        ty_a, ty_b = noz_y - 13, noz_y + 13
        c.hline(tx, tx + side * 5, ty_a, R_GOLD)
        c.vline(tx, ty_a, ty_a + 4, R_AMBER)
        c.hline(tx, tx + side * 5, ty_b, R_GOLD)
        c.vline(tx, ty_b - 4, ty_b, R_AMBER)
        c.fill_rect(cx + side * 48, noz_y - 6 + tick_off * 3, 2, 2, R_GOLD)

    # 3. Glowing Foreground Rising Ember Cinders flanking the central furnace (strictly clear of LOCK_BOX silver!)
    cinders = [
        (78, 270, 0, True),
        (94, 226, 3, False),
        (176, 234, 5, True),
        (192, 274, 2, False),
        (72, 152, 6, True),
        (198, 160, 1, True),
        (108, 124, 4, False),
        (162, 128, 7, False),
        (86, 304, 1, False),
        (184, 302, 5, False),
    ]
    for px, py_base, p_off, hot_core in cinders:
        dy = ((f + p_off) % wc.NUM_FRAMES) * 8
        py = py_base - dy
        if 86 <= py <= 312:
            c.fill_rect(px, py, 3, 2, R_GOLD if hot_core else R_AMBER)
            if hot_core:
                c.pset(px + 1, py, R_SILVER)
            c.fill_rect(px + 1, py + 3, 2, 1, R_AMBER)

    # 4. Intermittent Thermal Pressure-Relief Spark Burst off Upper-Right Vent Pipe (228, 88)
    sx, sy = 228, 88
    if f in (1, 2, 5, 6):
        c.draw_star_glint(sx, sy, 3 if f in (1, 5) else 2, R_SILVER, R_GOLD)
        if f in (1, 5):
            c.line(sx, sy, sx - 6, sy + 7, R_GOLD, 1)
            c.fill_rect(sx - 7, sy + 8, 2, 2, R_AMBER)
            c.fill_rect(sx + 4, sy + 5, 2, 2, R_GOLD)
        else:
            c.line(sx, sy, sx - 4, sy + 9, R_AMBER, 1)
            c.fill_rect(sx - 5, sy + 11, 2, 2, R_GOLD)
            c.fill_rect(sx - 9, sy + 4, 2, 2, R_AMBER)

    # Strictly zero R_SILVER inside LOCK_BOX (121..149, 224..256)
    lx0, ly0, lx1, ly1 = wc.LOCK_BOX
    lock_sub = c.data[ly0 : ly1 + 1, lx0 : lx1 + 1]
    lock_sub[lock_sub == R_SILVER] = -1
    c.data[ly0 : ly1 + 1, lx0 : lx1 + 1] = lock_sub

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 5: Area02_Reactor_ForeArch (1f static — Heavy Thermal Blast-Door Bulkhead Bezel)
# -----------------------------------------------------------------------------
def build_reactor_forearch() -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.REACTOR_PALETTE_7, fill=-1)
    x0, y0, x1, y1 = wc.VIEWPORT_OUTER  # (12, 40, 257, 438)

    bezel = _MASK_OUTER & ~_MASK_INNER
    c.data[bezel] = R_MID

    # Directional lineless outer bevels (ZERO R_VOID on outer perimeter!)
    outer_rim = _MASK_OUTER & ~wc.make_chamfered_mask(inset=2)
    yy, xx = np.indices((wc.CANVAS_H, wc.CANVAS_W))
    lit_outer = outer_rim & ((xx <= 135) | (yy <= 210))
    c.data[lit_outer] = R_LIGHT
    c.data[outer_rim & ~lit_outer] = R_DARK

    outer_1px = _MASK_OUTER & ~wc.make_chamfered_mask(inset=1)
    c.data[outer_1px & ((yy <= y0 + 44) | (xx <= x0 + 3))] = R_SILVER
    c.data[outer_1px & ((xx >= x1 - 3) | (yy >= y1 - 3)) & ~((yy <= y0 + 44) | (xx <= x0 + 3))] = R_DARK

    # Heavy chamfered corner armor bumper highlights
    chamf_ring = _MASK_OUTER & ~wc.make_chamfered_mask(inset=3)
    c.data[chamf_ring & ((xx - x0) + (yy - y0) <= wc.VIEWPORT_CHAMFER + 5)] = R_SILVER
    c.data[chamf_ring & ((x1 - xx) + (yy - y0) <= wc.VIEWPORT_CHAMFER + 5)] = R_LIGHT

    # Recessed inner bulkhead lip catching warm amber chamber bounce light on lower/right sills!
    inner_lip = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 3) & ~_MASK_INNER
    c.data[inner_lip] = R_DARK
    c.data[inner_lip & ((yy >= y1 - wc.BEZEL_THICKNESS - 2) | (xx >= x1 - wc.BEZEL_THICKNESS - 2))] = R_LIGHT
    inner_1px = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 1) & ~_MASK_INNER
    c.data[inner_1px & ((yy <= y0 + wc.BEZEL_THICKNESS + 2) | (xx <= x0 + wc.BEZEL_THICKNESS + 2))] = R_VOID

    # Heavy Blast-Shield Ribbed Armor Segments along Side Jambs (tighter 30px industrial armor plates than Lab!)
    for py in range(y0 + 34, y1 - 34, 30):
        c.hline(x0 + 3, x0 + 11, py, R_VOID)
        c.hline(x0 + 3, x0 + 11, py + 1, R_SILVER)
        c.fill_rect(x0 + 4, py + 4, 2, 2, R_DARK)
        c.fill_rect(x0 + 9, py + 4, 2, 2, R_DARK)
        c.hline(x1 - 11, x1 - 3, py, R_VOID)
        c.hline(x1 - 11, x1 - 3, py + 1, R_LIGHT)
        c.fill_rect(x1 - 10, py + 4, 2, 2, R_DARK)
        c.fill_rect(x1 - 5, py + 4, 2, 2, R_DARK)

    # Louvered Heat-Exhaust Side Vent Grilles (with faint amber internal thermal glow!)
    for vy_start in (130, 260):
        for gx in (x0 + 4, x1 - 10):
            c.fill_rect(gx, vy_start, 7, 26, R_VOID)
            c.vline(gx, vy_start, vy_start + 25, R_DARK)
            for sy in range(vy_start + 2, vy_start + 24, 3):
                c.hline(gx + 1, gx + 5, sy, R_LIGHT if gx < 135 else R_MID)
                if sy in (vy_start + 11, vy_start + 14):
                    c.hline(gx + 2, gx + 4, sy + 1, R_AMBER)

    # Top & Bottom Horizontal Armored Blast Beams
    for px in range(x0 + 44, x1 - 44, 34):
        c.vline(px, y0 + 3, y0 + 11, R_VOID)
        c.vline(px + 1, y0 + 3, y0 + 11, R_SILVER)
        c.vline(px, y1 - 11, y1 - 3, R_VOID)
        c.vline(px + 1, y1 - 11, y1 - 3, R_LIGHT)

    # Bold Double Industrial Blast-Hazard Chevrons (#c77b3e / #ffad52) on all 4 corner clamps!
    _draw_hazard_stripe(c, x0 + 26, y0 + 4, 20, 6, R_GOLD, R_DARK)
    _draw_hazard_stripe(c, x1 - 45, y0 + 4, 20, 6, R_GOLD, R_DARK)
    _draw_hazard_stripe(c, x0 + 26, y1 - 9, 20, 6, R_GOLD, R_DARK)
    _draw_hazard_stripe(c, x1 - 45, y1 - 9, 20, 6, R_GOLD, R_DARK)

    # Glowing Thermal Warning Indicator Bars along side jambs (Amber + Gold core — ZERO cyan!)
    for sy in (96, 204, 334):
        c.fill_rect(x0 + 5, sy, 4, 12, R_VOID)
        c.fill_rect(x0 + 6, sy + 2, 2, 8, R_AMBER)
        c.fill_rect(x0 + 6, sy + 4, 2, 4, R_GOLD)
        c.fill_rect(x1 - 8, sy, 4, 12, R_VOID)
        c.fill_rect(x1 - 7, sy + 2, 2, 8, R_AMBER)
        c.fill_rect(x1 - 7, sy + 4, 2, 4, R_GOLD)

    # Heavy Top Thermal Exhaust Blast Hood Cowling (y=42..58)
    _draw_beveled_plate(c, 90, y0 + 2, 90, 16, R_MID, R_SILVER, R_DARK, rivet_c=R_DARK)
    c.fill_rect(102, y0 + 6, 66, 7, R_VOID)
    for hx in range(114, 156, 6):
        c.fill_rect(hx, y0 + 7, 3, 5, R_AMBER)
    c.fill_rect(104, y0 + 8, 6, 3, R_GOLD)
    c.fill_rect(160, y0 + 8, 6, 3, R_GOLD)

    # Heavy Bottom Armored Thermal Threshold Bumper (y=423..436 — cleanly below LABEL_BAND!)
    _draw_beveled_plate(c, 92, y1 - 15, 86, 13, R_DARK, R_LIGHT, R_DARK, rivet_c=R_MID)
    c.fill_rect(106, y1 - 11, 58, 5, R_VOID)
    for bx in range(110, 160, 8):
        c.fill_rect(bx, y1 - 10, 5, 3, R_MID)
    c.fill_rect(130, y1 - 10, 10, 3, R_GOLD)

    # Asymmetric Heavy Insulated Armored Conduit Hoses draped across Upper Corners (matching World.png organic edges!)
    c.draw_catenary(42, 53, 25, 118, 11, R_DARK, thickness=4, highlight_color=R_LIGHT)
    c.draw_catenary(58, 53, 25, 92, 8, R_AMBER, thickness=2, highlight_color=R_GOLD)
    _draw_beveled_plate(c, 38, 50, 24, 6, R_LIGHT, R_SILVER, R_DARK)

    c.draw_catenary(210, 53, 244, 108, 10, R_DARK, thickness=4, highlight_color=R_MID)
    c.draw_catenary(196, 53, 244, 84, 7, R_MID, thickness=2, highlight_color=R_LIGHT)
    # Short upper-right insulated pressure-relief vent nozzle at (228, 86) aligned to FX_Front spark!
    c.draw_catenary(224, 54, 228, 85, 3, R_DARK, thickness=3, highlight_color=R_LIGHT)
    c.fill_rect(226, 83, 4, 4, R_SILVER)
    c.fill_rect(227, 85, 2, 2, R_GOLD)
    _draw_beveled_plate(c, 204, 50, 24, 6, R_MID, R_LIGHT, R_DARK)

    # Lower-right tiny insulated floor pipe tucking into bottom-right chamfer (opposite side from Lab for variety!)
    c.draw_catenary(244, 392, 222, 424, 5, R_DARK, thickness=2, highlight_color=R_MID)

    # Strictly enforce outer viewport envelope & zero R_VOID along outer 1px silhouette perimeter
    c.apply_mask(_MASK_OUTER)
    c.data[outer_1px & (c.data == R_VOID)] = R_DARK
    return c


def build_area02_reactor_assets(
    out_root: Path = wc.ROOT_DIR / "area02_reactor",
    master_only: bool = False,
    raw_concept_path: Path = RAW_REACTOR_CONCEPT,
) -> Dict[str, Path]:
    """Generate Pixelsmith scene.json, visual_plan.json & frames for all 5 Area 2 REACTOR layers."""
    n_anim = 1 if master_only else wc.NUM_FRAMES
    layer_specs = [
        (
            "backwall",
            "Area02_Reactor_BackWall",
            "reactor_backwall",
            "Area02 Reactor BackWall",
            "background",
            "metal",
            1,
            lambda _i: build_reactor_backwall(raw_concept_path),
            "3D-to-pixel 1-point perspective Thermal Smelting Corridor with glowing plasma conduits, radiator louver bays, massive circular hydraulic furnace hatch, and dark catwalk floor (inset=7 bleed)",
            "Static hyper-detailed thermal corridor sliding +-6px masklessly behind ForeArch",
        ),
        (
            "fx_back",
            "Area02_Reactor_FX_Back",
            "reactor_fx_back",
            "Area02 Reactor FX Back",
            "fx",
            "emissive",
            n_anim,
            build_reactor_fx_back,
            "Ultra-sparse perforated rising thermal convection ribbons, ascending glowing embers & side-wall radiator vent ticks (<= 18% coverage, Normal UI.Image safe)",
            "Seamless 8-frame rising thermal heat ribbons, drifting cinders & synchronized radiator vent glow",
        ),
        (
            "hero",
            "Area02_Reactor_Hero",
            "reactor_hero",
            "Area02 Reactor Hero",
            "architecture",
            "metal",
            n_anim,
            build_reactor_hero,
            "High-density central incandescent plasma furnace column with rotating turbine drum, continuous ceiling gantry girder, flanking reciprocating-piston radiator towers, magma gauges & articulated exhaust arms",
            "Seamless 8-frame rising molten plasma surges, rotating turbine drum, reciprocating vertical pistons & articulated exhaust shutter arms",
        ),
        (
            "fx_front",
            "Area02_Reactor_FX_Front",
            "reactor_fx_front",
            "Area02 Reactor FX Front",
            "fx",
            "emissive",
            n_anim,
            build_reactor_fx_front,
            "Twin synchronized superheated plasma/steam exhaust plumes, ascending foreground embers & pressure-relief vent sparks (0 silver in LOCK_BOX, 0 in LABEL_BAND)",
            "Seamless 8-frame rhythmic steam/plasma vent bursts, rising embers & intermittent relief sparks",
        ),
        (
            "forearch",
            "Area02_Reactor_ForeArch",
            "reactor_forearch",
            "Area02 Reactor ForeArch",
            "foreground",
            "metal",
            1,
            lambda _i: build_reactor_forearch(),
            "Heavy thermal blast-door chamfered bulkhead bezel (x=12..257 y=40..438, uniform >= 14px thickness) with rivets, amber/gold hazard clamps, heat vents & insulated conduit hoses",
            "Static foreground thermal blast bulkhead framing +-6px interior parallax without UI.Mask",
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
            palette_hex=wc.REACTOR_PALETTE_7,
            role=f"world_area_reactor_{folder}",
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
            palette_hex=wc.REACTOR_PALETTE_7,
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
    built = build_area02_reactor_assets(master_only=args.master_only)
    for k, d in built.items():
        print(f"Built {k}: {d}")


if __name__ == "__main__":
    main()
