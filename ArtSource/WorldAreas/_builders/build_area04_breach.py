"""Build v2 Area 4: BREACH (Ruptured Core Deck Interior — 5 Separated Layers, 270x480).

Locked strictly to BREACH_PALETTE_7 (#080c14, #253449, #3c536b, #71869a, #a9b8c5, #42c6d9, #ffad52):
  1. Area04_Breach_BackWall (1f static): Blender 5.3.1 3D-to-pixel Ruptured Core Deck exposing
     pitch-black #080c14 singularity abyss framed by torn hull jaws & floating debris (inset=7 bleed).
  2. Area04_Breach_FX_Back (8f loop): Ultra-sparse perforated jagged cyan/gold rift fractures,
     weightless drifting plasma motes & broken wall alarm strobes (<= 18% cov, 0 dark blobs).
  3. Area04_Breach_Hero (8f loop): Shattered Singularity Containment Core — continuous damaged
     ceiling gantry truss (x=64..206, zero floating gap), pitch-black #080c14 hovering void vortex
     surrounded by 4 orbiting fractured armored shell quadrants, levitating torn steel deck slabs &
     broken conduit chunks bobbing in zero gravity, and a cracked emergency pedestal (above y=336).
  4. Area04_Breach_FX_Front (8f loop): Crackling jagged cyan & gold electrical arc lightning bolts
     snapping between shattered containment clamps (strictly above LOCK_BOX) + flying breach sparks.
  5. Area04_Breach_ForeArch (1f static): Battle-scarred emergency breach chamfered bulkhead bezel
     (x=12..257, y=40..438, uniform >= 14px thickness, 0% #080c14 outer rim) with critical alternating
     gold/cyan alarm strobes, cracked hazard clamps & heavy snapped hanging cable bundles.
"""
from __future__ import annotations

import argparse
import math
from pathlib import Path
from typing import Dict, List, Tuple

import numpy as np
from PIL import Image

import world_common as wc

B_ABYSS = wc.B_ABYSS
B_DARK = wc.B_DARK
B_MID = wc.B_MID
B_LIGHT = wc.B_LIGHT
B_SILVER = wc.B_SILVER
B_CYAN = wc.B_CYAN
B_GOLD = wc.B_GOLD

RAW_BREACH_CONCEPT = wc.ROOT_DIR / "area04_breach" / "raw_concept" / "breach_backwall_raw.png"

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


def _draw_hazard_stripe(c: wc.WorldCanvas, x: int, y: int, w: int, h: int) -> None:
    for dy in range(h):
        for dx in range(w):
            c.pset(x + dx, y + dy, B_GOLD if ((dx + dy) // 3) % 2 == 0 else B_DARK)


def _draw_lightning_polyline(
    c: wc.WorldCanvas,
    pts: List[Tuple[int, int]],
    outer_col: int,
    core_col: int,
) -> None:
    for i in range(len(pts) - 1):
        c.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], outer_col, 2)
    for i in range(len(pts) - 1):
        c.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], core_col, 1)


# -----------------------------------------------------------------------------
# LAYER 1: Area04_Breach_BackWall (3D-to-Pixel Hybrid, 1f static)
# -----------------------------------------------------------------------------
def build_breach_backwall(raw_concept_path: Path = RAW_BREACH_CONCEPT) -> wc.WorldCanvas:
    if not raw_concept_path.exists():
        raise FileNotFoundError(f"Missing Breach BackWall raw concept: {raw_concept_path}")
    raw_img = Image.open(raw_concept_path).convert("RGB")
    c = wc.quantize_concept_to_backwall(
        raw_img,
        palette_hex=wc.BREACH_PALETTE_7,
        inset=wc.PARALLAX_BLEED,
        despeckle_passes=2,
        calm_label_band=True,
    )
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 2: Area04_Breach_FX_Back (8f loop, sparse perforated <= 18% cov, 0 dark blobs)
# -----------------------------------------------------------------------------
def build_breach_fx_back(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.BREACH_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES
    cx, cy = 135, 180

    # 1. Orbiting fractured cyan/gold gravitational rift shimmer filaments around the rear abyss
    # Strictly luminous/light tones (B_CYAN, B_GOLD, B_SILVER, B_LIGHT) — ZERO dark #080c14/#253449 blobs!
    for ai in range(10):
        ang = phase + ai * (2.0 * math.pi / 10.0)
        r0 = 42 + (ai % 3) * 8
        r1 = r0 + 14
        x0, y0 = int(round(cx + r0 * math.cos(ang))), int(round(cy + r0 * 1.15 * math.sin(ang)))
        x1, y1 = int(round(cx + r1 * math.cos(ang + 0.18))), int(round(cy + r1 * 1.15 * math.sin(ang + 0.18)))
        col = B_CYAN if (ai + f) % 2 == 0 else B_GOLD
        c.line_dashed(x0, y0, x1, y1, col, dash=3, gap=2, phase=f)
        if ai % 3 == 0:
            c.fill_rect(x0, y0, 2, 2, B_SILVER)

    # 2. Weightless zero-G energy sparks & breach embers drifting slowly outward & upward
    sparks = [
        (68, 260, 0), (84, 212, 2), (102, 134, 5), (168, 138, 1),
        (190, 224, 3), (202, 266, 6), (62, 164, 4), (208, 158, 7),
        (78, 114, 2), (192, 118, 6), (92, 294, 3), (178, 290, 7),
        (58, 222, 1), (212, 218, 5),
    ]
    for sx, sy_s, p_off in sparks:
        st = (f + p_off) % wc.NUM_FRAMES
        sy = sy_s - st * 6
        dx = int(round(3.0 * math.sin(phase + p_off)))
        if 78 <= sy <= 312:
            col = B_CYAN if (st % 2 == 0) else B_GOLD
            c.fill_rect(sx + dx, sy, 2, 2, col)
            if st == 0:
                c.pset(sx + dx, sy, B_SILVER)

    # 3. Broken flickering emergency warning beacons along the torn left/right hull walls
    beacons = [
        (38, 128, 0), (40, 174, 3), (42, 226, 6),
        (228, 128, 2), (226, 174, 5), (224, 226, 1),
    ]
    for bx, by, p_off in beacons:
        st = (f + p_off) % wc.NUM_FRAMES
        if st in (0, 1):
            c.fill_rect(bx, by, 5, 2, B_GOLD if st == 0 else B_SILVER)
        elif st == 4:
            c.fill_rect(bx, by, 4, 2, B_CYAN)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 3: Area04_Breach_Hero (8f loop — Shattered Singularity Core & Zero-G Levitating Slabs)
# -----------------------------------------------------------------------------
def _draw_levitating_debris_slab(c: wc.WorldCanvas, x: int, y: int, w: int, h: int, tilt: int, has_hazard: bool = False) -> None:
    """Draw a torn armored steel hull slab bobbing weightlessly in zero gravity (lineless!)."""
    pts = [
        (x, y + tilt),
        (x + w, y - tilt),
        (x + w - 2, y + h - tilt),
        (x + 2, y + h + tilt),
    ]
    c.fill_poly(pts, B_DARK)
    c.fill_poly([(x + 1, y + tilt + 1), (x + w - 1, y - tilt + 1), (x + w - 3, y + h - 3 - tilt), (x + 2, y + h - 3 + tilt)], B_MID)
    c.line(x, y + tilt, x + w, y - tilt, B_SILVER, 1)
    c.line(x, y + tilt + 1, x + w, y - tilt + 1, B_LIGHT, 1)
    if has_hazard and w >= 16 and h >= 10:
        _draw_hazard_stripe(c, x + 4, y + 3, min(12, w - 8), 4)
    # Small protruding snapped conduit stub on slab underside
    c.fill_rect(x + w // 2 - 1, y + h - 1, 3, 5, B_LIGHT)


def build_breach_hero(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.BREACH_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    phase = (2.0 * math.pi * f) / wc.NUM_FRAMES
    cx = 135

    # -------------------------------------------------------------------------
    # A. CONTINUOUS DAMAGED OVERHEAD CONTAINMENT TRUSS (x=64..206, y=53..69 — ZERO floating gap!)
    # -------------------------------------------------------------------------
    _draw_beveled_plate(c, cx - 71, 61, 142, 8, B_DARK, B_MID, B_DARK)
    c.hline(cx - 70, cx + 69, 62, B_LIGHT)
    for rx in range(cx - 64, cx + 64, 12):
        c.fill_rect(rx, 64, 4, 2, B_GOLD if ((f + rx // 12) % 4 == 0) else B_DARK)
    for side in (-1, 1):
        px = cx + side * 56 - 4
        _draw_beveled_plate(c, px, 53, 8, 10, B_MID, B_SILVER, B_DARK)

    # Damaged upper ceiling containment clamps (asymmetric sheared right clamp + sparking conduits!)
    _draw_beveled_plate(c, cx - 42, 58, 84, 16, B_DARK, B_MID, B_DARK, rivet_c=B_LIGHT)
    # Left heavy intact plasma containment prong pointing down toward the ruptured singularity
    c.fill_poly([(cx - 38, 74), (cx - 18, 74), (cx - 24, 108), (cx - 34, 108)], B_MID)
    c.line(cx - 38, 74, cx - 34, 108, B_SILVER, 1)
    c.fill_rect(cx - 31, 104, 6, 5, B_CYAN)
    # Right bent/sheared containment prong twisted outward with blinking gold breach light!
    c.fill_poly([(cx + 16, 74), (cx + 38, 74), (cx + 46, 104), (cx + 32, 106)], B_DARK)
    c.line(cx + 16, 74, cx + 32, 106, B_LIGHT, 1)
    c.fill_rect(cx + 36, 98, 6, 5, B_GOLD if f % 2 == 0 else B_CYAN)
    # Snapped hanging ceiling hydraulic cable stub beside left clamp
    c.draw_catenary(cx - 56, 68, cx - 46, 104, 6, B_DARK, thickness=3, highlight_color=B_LIGHT)
    c.draw_catenary(cx + 56, 68, cx + 52, 98, 5, B_MID, thickness=2, highlight_color=B_SILVER)

    # -------------------------------------------------------------------------
    # B. LEVITATING ZERO-G SHATTERED STEEL DECK SLABS & BROKEN CONDUIT CHUNKS
    # -------------------------------------------------------------------------
    bob_a = int(round(4.0 * math.sin(phase)))
    bob_b = int(round(4.0 * math.sin(phase + math.pi * 0.65)))
    bob_c = int(round(3.5 * math.sin(phase + math.pi * 1.3)))

    # Left side levitating fractured floor slabs & broken warning block
    _draw_levitating_debris_slab(c, 50, 128 + bob_a, 24, 14, tilt=2, has_hazard=True)
    _draw_levitating_debris_slab(c, 54, 206 + bob_b, 20, 12, tilt=-2, has_hazard=False)
    _draw_levitating_debris_slab(c, 48, 266 + bob_c, 34, 18, tilt=2, has_hazard=True)
    # Right side levitating broken hull chunks & snapped pipe collar
    _draw_levitating_debris_slab(c, 196, 136 + bob_b, 24, 14, tilt=-2, has_hazard=False)
    _draw_levitating_debris_slab(c, 192, 212 + bob_c, 22, 13, tilt=2, has_hazard=True)
    _draw_levitating_debris_slab(c, 188, 262 + bob_a, 34, 18, tilt=-2, has_hazard=False)

    # -------------------------------------------------------------------------
    # C. CENTRAL RUPTURED SINGULARITY CORE & 4 ORBITING SHATTERED CONTAINMENT QUADRANTS!
    # -------------------------------------------------------------------------
    cy = 176 + int(round(2.0 * math.sin(phase)))
    # 4 heavy broken containment shell arcs floating/breathing outward around the pitch-black vortex!
    spread = 28 + int(round(3.0 * math.cos(phase * 2.0)))
    quads = [
        (cx - spread, cy - 26, 22, 16, -2, True),
        (cx + spread - 22, cy - 26, 22, 16, 2, False),
        (cx - spread, cy + 12, 22, 16, 2, False),
        (cx + spread - 22, cy + 12, 22, 16, -2, True),
    ]
    for qx, qy, qw, qh, qtilt, glow_cyan in quads:
        _draw_levitating_debris_slab(c, qx, qy, qw, qh, tilt=qtilt, has_hazard=False)
        # Inner glowing fractured containment plasma edge facing the singularity!
        inner_x = qx + qw - 3 if qx < cx else qx
        c.fill_rect(inner_x, qy + 3, 3, qh - 6, B_CYAN if glow_cyan else B_GOLD)

    # Glowing unstable cyan/gold jagged accretion corona framing the pitch-black singularity!
    for deg in range(0, 360, 8):
        rad = math.radians(deg)
        jitter = 3 if ((deg // 8 + f) % 3 == 0) else 0
        rx = 22 + jitter
        ry = 24 + jitter
        px = int(round(cx + rx * math.cos(rad)))
        py = int(round(cy + ry * math.sin(rad)))
        col = B_CYAN if ((deg + f * 45) % 90 < 45) else B_GOLD
        c.fill_rect(px - 1, py - 1, 3, 3, col)
        if ((deg + f * 45) % 90) in (0, 8):
            c.fill_rect(px, py, 2, 2, B_SILVER)

    # Pitch-black #080c14 Void Singularity Core (centered at (135, 176) — completely unmistakable!)
    c.fill_ellipse(cx, cy, 18, 20, B_ABYSS)
    # Swirling inner event-horizon cyan/silver crescent spiral inside the black hole
    for si in range(2):
        start_deg = f * 45 + si * 180
        for step_d in range(0, 84, 10):
            ang = math.radians(start_deg + step_d)
            r_in = 14 - step_d * 0.09
            sx = int(round(cx + r_in * math.cos(ang)))
            sy = int(round(cy + r_in * 1.1 * math.sin(ang)))
            c.fill_rect(sx, sy, 2, 2, B_SILVER if step_d < 20 else (B_CYAN if si == 0 else B_GOLD))

    # -------------------------------------------------------------------------
    # D. ANCHORED RUPTURED CONTAINMENT BRIDGE (LOCK_BOX) & SHATTERED LOWER PEDESTAL (y=226..334)
    # -------------------------------------------------------------------------
    # Heavy sheared twin steel containment stanchions anchoring the dark LOCK_BOX shield solidly to the pedestal!
    c.fill_poly([(cx - 34, 246), (cx - 20, 246), (cx - 38, 286), (cx - 48, 286)], B_MID)
    c.line(cx - 34, 246, cx - 48, 286, B_SILVER, 1)
    c.fill_poly([(cx + 20, 246), (cx + 34, 246), (cx + 48, 286), (cx + 38, 286)], B_DARK)
    c.line(cx + 20, 246, cx + 38, 286, B_LIGHT, 1)
    # Central reinforced vertical blast spine & coiled armored conduits tying shield directly into pedestal top!
    c.fill_rect(cx - 10, 250, 20, 34, B_DARK)
    c.vline(cx - 10, 250, 283, B_MID)
    c.vline(cx + 9, 250, 283, B_DARK)
    c.draw_catenary(cx - 24, 250, cx - 14, 282, 4, B_MID, thickness=2, highlight_color=B_LIGHT)
    c.draw_catenary(cx + 24, 250, cx + 14, 282, 4, B_DARK, thickness=2, highlight_color=B_MID)

    # Battle-scarred anchored containment blast shield across LOCK_BOX (y=226..254 — dark behind white LockIcon!)
    _draw_beveled_plate(c, cx - 30, 227, 60, 25, B_DARK, B_MID, B_DARK, rivet_c=B_LIGHT)
    # Asymmetric battle-damage corner bevel notch & scorch seam so it reads as ruptured station hardware!
    c.fill_poly([(cx + 20, 227), (cx + 30, 227), (cx + 30, 236)], B_MID)
    c.fill_rect(cx - 20, 231, 40, 17, B_ABYSS)
    c.hline(cx - 15, cx + 15, 236, B_MID)
    c.hline(cx - 12, cx + 10, 242, B_DARK)
    # Jagged sheared upper containment tooth tips rising slightly from shield shoulders (below singularity)
    c.fill_poly([(cx - 30, 227), (cx - 21, 227), (cx - 25, 219)], B_LIGHT)
    c.fill_poly([(cx + 19, 227), (cx + 28, 227), (cx + 24, 221)], B_MID)

    # Shattered lower reactor containment pedestal (above y=336!)
    _draw_beveled_plate(c, cx - 34, 282, 68, 12, B_MID, B_LIGHT, B_DARK)
    _draw_beveled_plate(c, cx - 46, 294, 92, 16, B_DARK, B_MID, B_DARK, rivet_c=B_LIGHT)
    _draw_beveled_plate(c, cx - 54, 310, 108, 16, B_DARK, B_MID, B_DARK, rivet_c=B_SILVER)
    c.fill_poly([(cx - 54, 326), (cx + 54, 326), (cx + 44, 333), (cx - 44, 333)], B_DARK)
    c.hline(cx - 52, cx + 52, 326, B_MID)
    c.hline(cx - 46, cx + 46, 334, B_DARK)  # lineless dark slate footing (zero #080c14 outer perimeter!)

    # Cracked emergency gold hazard stripes & unstable pulsing cyan/gold fault bar
    _draw_hazard_stripe(c, cx - 50, 313, 16, 8)
    _draw_hazard_stripe(c, cx + 35, 313, 16, 8)
    c.fill_rect(cx - 24, 298, 48, 10, B_ABYSS)
    for vx in range(cx - 20, cx + 20, 6):
        col = B_CYAN if ((f + vx // 6) % 3 == 0) else (B_GOLD if ((f + vx // 6) % 3 == 1) else B_MID)
        c.fill_rect(vx, 300, 4, 6, col)
    # Snapped power cable whipping out from left pedestal wing
    c.draw_catenary(cx - 50, 304, 64, 312 + (bob_a // 2), 6, B_DARK, thickness=2, highlight_color=B_LIGHT)
    c.draw_catenary(cx + 50, 304, 206, 310 - (bob_b // 2), 6, B_DARK, thickness=2, highlight_color=B_MID)

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 4: Area04_Breach_FX_Front (8f loop — Jagged Cyan/Gold Electrical Arc Lightning & Sparks)
# -----------------------------------------------------------------------------
def build_breach_fx_front(frame_idx: int) -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.BREACH_PALETTE_7, fill=-1)
    f = frame_idx % wc.NUM_FRAMES
    cx = 135
    cy = 176 + int(round(2.0 * math.sin((2.0 * math.pi * f) / wc.NUM_FRAMES)))

    # 1. Crackling Jagged Cyan & Gold Electrical Arc Lightning Bolts snapping between clamps & singularity!
    # All bolt paths stay strictly in y=98..214 (cleanly ABOVE LOCK_BOX y=224..256 & LABEL_BAND!)
    if f in (0, 1, 4, 5):
        j1 = 4 if f in (0, 4) else -4
        # Upper-left cyan arc: ceiling clamp -> singularity edge
        _draw_lightning_polyline(
            c,
            [(cx - 28, 108), (cx - 22 + j1, 128), (cx - 32 - j1, 146), (cx - 18, cy - 14)],
            B_CYAN,
            B_SILVER,
        )
        c.draw_star_glint(cx - 28, 108, 3, B_SILVER, B_CYAN)
        # Right gold overload arc: singularity -> right floating shell
        _draw_lightning_polyline(
            c,
            [(cx + 18, cy - 6), (cx + 34, cy - 12 + j1), (cx + 48, cy - 2 - j1), (cx + 58, cy + 10)],
            B_GOLD,
            B_SILVER,
        )
        c.draw_star_glint(cx + 58, cy + 10, 3, B_SILVER, B_GOLD)
    else:
        j2 = 5 if f in (2, 6) else -5
        # Upper-right gold arc: bent right clamp -> singularity edge
        _draw_lightning_polyline(
            c,
            [(cx + 38, 102), (cx + 30 + j2, 124), (cx + 40 - j2, 144), (cx + 18, cy - 14)],
            B_GOLD,
            B_SILVER,
        )
        c.draw_star_glint(cx + 38, 102, 3, B_SILVER, B_GOLD)
        # Left cyan containment arc: singularity -> left floating shell
        _draw_lightning_polyline(
            c,
            [(cx - 18, cy + 4), (cx - 34, cy - 4 + j2), (cx - 48, cy + 8 - j2), (cx - 58, cy - 2)],
            B_CYAN,
            B_SILVER,
        )
        c.draw_star_glint(cx - 58, cy - 2, 3, B_SILVER, B_CYAN)

    # 2. Flying Weightless Breach Sparks & Micro-Arcs drifting across the chamber
    flyers = [
        (74, 266, 0, True), (92, 222, 3, False), (178, 228, 5, True), (196, 270, 2, False),
        (68, 148, 6, True), (202, 154, 1, True), (104, 120, 4, False), (166, 124, 7, False),
    ]
    for px, py_b, p_off, is_cyan in flyers:
        py = py_b - ((f + p_off) % wc.NUM_FRAMES) * 7
        if 86 <= py <= 308:
            c.fill_rect(px, py, 3, 2, B_CYAN if is_cyan else B_GOLD)
            if (f + p_off) % 3 == 0:
                c.pset(px + 1, py, B_SILVER)

    # 3. Intermittent Snapped-Cable Discharge Sparks at BOTH upper-left (42, 114) and upper-right (228, 88)!
    if f in (1, 2, 5, 6):
        c.draw_star_glint(228, 88, 3 if f in (1, 5) else 2, B_SILVER, B_GOLD)
        c.line(228, 88, 222, 96, B_GOLD if f in (1, 5) else B_CYAN, 1)
    if f in (3, 4, 7, 0):
        c.draw_star_glint(42, 112, 2, B_SILVER, B_CYAN)
        c.line(42, 112, 48, 118, B_CYAN, 1)

    # Strictly zero B_SILVER inside LOCK_BOX (121..149, 224..256)
    lx0, ly0, lx1, ly1 = wc.LOCK_BOX
    lock_sub = c.data[ly0 : ly1 + 1, lx0 : lx1 + 1]
    lock_sub[lock_sub == B_SILVER] = -1
    c.data[ly0 : ly1 + 1, lx0 : lx1 + 1] = lock_sub

    _clear_label_band(c)
    c.apply_mask(_MASK_BLEED)
    return c


# -----------------------------------------------------------------------------
# LAYER 5: Area04_Breach_ForeArch (1f static — Battle-Scarred Emergency Breach Bulkhead Bezel)
# -----------------------------------------------------------------------------
def build_breach_forearch() -> wc.WorldCanvas:
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.BREACH_PALETTE_7, fill=-1)
    x0, y0, x1, y1 = wc.VIEWPORT_OUTER  # (12, 40, 257, 438)

    bezel = _MASK_OUTER & ~_MASK_INNER
    c.data[bezel] = B_DARK

    # Weathered steel mid-band with directional outer bevels (ZERO B_ABYSS #080c14 on outer rim!)
    mid_ring = wc.make_chamfered_mask(inset=2) & ~wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 2)
    c.data[mid_ring] = B_MID

    outer_rim = _MASK_OUTER & ~wc.make_chamfered_mask(inset=2)
    yy, xx = np.indices((wc.CANVAS_H, wc.CANVAS_W))
    lit_outer = outer_rim & ((xx <= 135) | (yy <= 210))
    c.data[lit_outer] = B_LIGHT
    c.data[outer_rim & ~lit_outer] = B_DARK

    outer_1px = _MASK_OUTER & ~wc.make_chamfered_mask(inset=1)
    c.data[outer_1px & ((yy <= y0 + 44) | (xx <= x0 + 3))] = B_SILVER
    c.data[outer_1px & ((xx >= x1 - 3) | (yy >= y1 - 3)) & ~((yy <= y0 + 44) | (xx <= x0 + 3))] = B_DARK

    # Recessed inner bulkhead lip facing chamber breach glow
    inner_lip = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 3) & ~_MASK_INNER
    c.data[inner_lip] = B_DARK
    c.data[inner_lip & ((yy >= y1 - wc.BEZEL_THICKNESS - 2) | (xx >= x1 - wc.BEZEL_THICKNESS - 2))] = B_LIGHT
    inner_1px = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS - 1) & ~_MASK_INNER
    c.data[inner_1px & ((yy <= y0 + wc.BEZEL_THICKNESS + 2) | (xx <= x0 + wc.BEZEL_THICKNESS + 2))] = B_ABYSS

    # Battle-scarred fractured armor seams & scorched plate notches along side jambs
    for py in range(y0 + 34, y1 - 34, 32):
        c.hline(x0 + 3, x0 + 11, py, B_ABYSS)
        c.hline(x0 + 3, x0 + 11, py + 1, B_SILVER)
        c.hline(x1 - 11, x1 - 3, py, B_ABYSS)
        c.hline(x1 - 11, x1 - 3, py + 1, B_LIGHT)

    # Diagonal fracture gouge scars across bezel plates (authentic hull damage!)
    c.line(x0 + 4, 152, x0 + 11, 164, B_ABYSS, 2)
    c.line(x0 + 5, 153, x0 + 11, 163, B_CYAN, 1)
    c.line(x1 - 11, 294, x1 - 4, 306, B_ABYSS, 2)
    c.line(x1 - 10, 295, x1 - 5, 305, B_GOLD, 1)

    # Alternating Critical Breach-Alarm Strobes (Cyan + Gold) on side jambs
    for idx, sy in enumerate((94, 198, 268, 336)):
        col_l = B_GOLD if idx % 2 == 0 else B_CYAN
        col_r = B_CYAN if idx % 2 == 0 else B_GOLD
        c.fill_rect(x0 + 5, sy, 4, 14, B_ABYSS)
        c.fill_rect(x0 + 6, sy + 2, 2, 10, col_l)
        c.fill_rect(x1 - 8, sy, 4, 14, B_ABYSS)
        c.fill_rect(x1 - 7, sy + 2, 2, 10, col_r)

    # Bold Emergency Breach Hazard Chevrons on all 4 corners
    _draw_hazard_stripe(c, x0 + 26, y0 + 4, 20, 6)
    _draw_hazard_stripe(c, x1 - 45, y0 + 4, 20, 6)
    _draw_hazard_stripe(c, x0 + 26, y1 - 9, 20, 6)
    _draw_hazard_stripe(c, x1 - 45, y1 - 9, 20, 6)

    # Top Emergency Quarantine Header Cowling (y=42..58)
    _draw_beveled_plate(c, 90, y0 + 2, 90, 16, B_MID, B_SILVER, B_DARK, rivet_c=B_DARK)
    c.fill_rect(102, y0 + 6, 66, 7, B_ABYSS)
    c.fill_rect(105, y0 + 8, 8, 3, B_GOLD)
    c.fill_rect(118, y0 + 8, 8, 3, B_CYAN)
    c.fill_rect(131, y0 + 8, 8, 3, B_GOLD)
    c.fill_rect(144, y0 + 8, 8, 3, B_CYAN)
    c.fill_rect(157, y0 + 8, 8, 3, B_GOLD)

    # Bottom Reinforced Quarantine Threshold (y=423..436 — cleanly below LABEL_BAND!)
    _draw_beveled_plate(c, 92, y1 - 15, 86, 13, B_DARK, B_LIGHT, B_DARK, rivet_c=B_MID)
    c.fill_rect(108, y1 - 11, 54, 5, B_ABYSS)
    c.fill_rect(114, y1 - 10, 14, 3, B_CYAN)
    c.fill_rect(132, y1 - 10, 8, 3, B_GOLD)
    c.fill_rect(144, y1 - 10, 14, 3, B_CYAN)

    # Heavy Snapped & Whipping Asymmetric Cable Bundles draped from Upper Corners & Lower Jambs!
    c.draw_catenary(44, 53, 25, 122, 12, B_DARK, thickness=4, highlight_color=B_LIGHT)
    # Severed sparking cable stub on upper-left pointing right at FX_Front spark (42, 112)!
    c.draw_catenary(54, 54, 42, 110, 5, B_MID, thickness=3, highlight_color=B_SILVER)
    c.fill_rect(40, 108, 4, 4, B_SILVER)
    c.fill_rect(41, 110, 2, 2, B_CYAN)
    _draw_beveled_plate(c, 38, 50, 24, 6, B_LIGHT, B_SILVER, B_DARK)

    c.draw_catenary(208, 53, 244, 114, 11, B_DARK, thickness=4, highlight_color=B_MID)
    c.draw_catenary(224, 54, 228, 85, 3, B_DARK, thickness=3, highlight_color=B_LIGHT)
    c.fill_rect(226, 83, 4, 4, B_SILVER)
    c.fill_rect(227, 85, 2, 2, B_GOLD)
    _draw_beveled_plate(c, 204, 50, 24, 6, B_MID, B_LIGHT, B_DARK)

    # Broken lower-left & lower-right framing cable loops tucked strictly outside LABEL_BAND!
    c.draw_catenary(26, 388, 48, 424, 6, B_DARK, thickness=3, highlight_color=B_MID)
    c.draw_catenary(244, 392, 222, 424, 5, B_DARK, thickness=2, highlight_color=B_LIGHT)

    c.apply_mask(_MASK_OUTER)
    c.data[outer_1px & (c.data == B_ABYSS)] = B_DARK
    return c


def build_area04_breach_assets(
    out_root: Path = wc.ROOT_DIR / "area04_breach",
    master_only: bool = False,
    raw_concept_path: Path = RAW_BREACH_CONCEPT,
) -> Dict[str, Path]:
    """Generate Pixelsmith scene.json, visual_plan.json & frames for all 5 Area 4 BREACH layers."""
    n_anim = 1 if master_only else wc.NUM_FRAMES
    layer_specs = [
        (
            "backwall",
            "Area04_Breach_BackWall",
            "breach_backwall",
            "Area04 Breach BackWall",
            "background",
            "metal",
            1,
            lambda _i: build_breach_backwall(raw_concept_path),
            "3D-to-pixel 1-point perspective Ruptured Core Deck exposing pitch-black #080c14 singularity abyss, torn hull jaws, snapped pipes & calm dark fractured floor (inset=7 bleed)",
            "Static ruptured core deck sliding +-6px masklessly behind ForeArch",
        ),
        (
            "fx_back",
            "Area04_Breach_FX_Back",
            "breach_fx_back",
            "Area04 Breach FX Back",
            "fx",
            "emissive",
            n_anim,
            build_breach_fx_back,
            "Ultra-sparse perforated orbiting cyan/gold singularity rift fracture dashes, zero-G plasma sparks & broken emergency wall strobes (<= 18% cov, 0 dark blobs)",
            "Seamless 8-frame orbiting rift fractures, zero-G drifting sparks & wall alarm flickers",
        ),
        (
            "hero",
            "Area04_Breach_Hero",
            "breach_hero",
            "Area04 Breach Hero",
            "architecture",
            "metal",
            n_anim,
            build_breach_hero,
            "Shattered Singularity Containment Core with pitch-black #080c14 void vortex, 4 orbiting broken armor shell quadrants, continuous damaged ceiling truss, zero-G levitating floor slabs & cracked pedestal",
            "Seamless 8-frame swirling singularity event horizon, breathing shattered containment shells & staggered zero-G levitating hull debris",
        ),
        (
            "fx_front",
            "Area04_Breach_FX_Front",
            "breach_fx_front",
            "Area04 Breach FX Front",
            "fx",
            "emissive",
            n_anim,
            build_breach_fx_front,
            "Crackling jagged cyan & gold electrical arc lightning bolts snapping across ruptured containment clamps plus zero-G sparks & cable discharges (0 silver in LOCK_BOX)",
            "Seamless 8-frame alternating cyan/gold lightning arcs & cable short-circuit bursts",
        ),
        (
            "forearch",
            "Area04_Breach_ForeArch",
            "breach_forearch",
            "Area04 Breach ForeArch",
            "foreground",
            "metal",
            1,
            lambda _i: build_breach_forearch(),
            "Battle-scarred emergency quarantine chamfered bulkhead bezel (x=12..257 y=40..438, uniform >= 14px thickness) with scorch gouges, cyan/gold alarm strobes & snapped hanging cables",
            "Static foreground breached bulkhead framing +-6px interior parallax without UI.Mask",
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
            palette_hex=wc.BREACH_PALETTE_7,
            role=f"world_area_breach_{folder}",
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
            palette_hex=wc.BREACH_PALETTE_7,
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
    built = build_area04_breach_assets(master_only=args.master_only)
    for k, d in built.items():
        print(f"Built {k}: {d}")


if __name__ == "__main__":
    main()
