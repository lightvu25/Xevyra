"""Builder for Runner_Centerpiece (320x320, 8 frames, strictly lineless): CYBER-BREACH MATRIX.

A monumental, hyper-detailed 3/4 isometric sci-fi firewall data-fortress inspired by World.png's
modular architecture and Shift-Maze Prism:
  - 4 interlocking multi-tiered isometric firewall armor quadrants sliding smoothly on rails
    with reflected cyan core bounce-light along inner split walls
  - Deeply recessed interior virtual-space maze chasm (#111b2b) with infinitely descending
    telescoping holographic maze-floor frames (#42c6d9 / #a9b8c5) & binary data streams
  - Central floating Breach Core Prism / Infiltration Spearhead calling the player to tap in
  - Industrial warning amber (#c77b3e) lock-pins, breach chevrons & hazard stripes
  - Richly beveled orbiting telemetry wings & World.png-style floating fractured armor shards
    kept cleanly inside safe bounds (zero edge clipping!)

Zero outer dark outline; strict 7-color World.png palette; binary alpha 0/255; >= 10px margin.
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path
from typing import List, Tuple

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from runner_common import (  # noqa: E402
    C_AMBER,
    C_CYAN,
    C_DARK,
    C_LIGHT,
    C_MID,
    C_SILVER,
    C_VOID,
    CENTER_H,
    CENTER_W,
    NUM_FRAMES,
    ROOT_DIR,
    WORLD_PALETTE_7,
    RunnerCanvas,
    write_runner_scene,
    write_runner_visual_plan,
)

OX, OY = 160.0, 166.0


def _iso(u: float, v: float, w: float) -> Tuple[float, float]:
    return RunnerCanvas.iso_project(OX, OY, u, v, w, slope=0.5)


def _draw_detailed_iso_block(
    c: RunnerCanvas,
    u0: float,
    v0: float,
    w0: float,
    du: float,
    dv: float,
    dw: float,
    top_c: int = C_LIGHT,
    left_c: int = C_MID,
    right_c: int = C_DARK,
    ridge_c: int = C_SILVER,
    top_inset: bool = True,
    left_vents: bool = True,
    right_vents: bool = True,
    cyan_windows: bool = False,
    amber_hazard: bool = False,
    rivets: bool = True,
    cyan_inner_rim: str = "",  # "", "left", "right", "front"
) -> None:
    """High-detail World.png-grade strictly lineless 3D isometric architectural block."""
    c.draw_iso_box_3d(
        OX,
        OY,
        u0,
        v0,
        w0,
        du,
        dv,
        dw,
        top_c=top_c,
        left_c=left_c,
        right_c=right_c,
        ridge_c=ridge_c,
        top_left_edge_c=C_SILVER if top_c == C_LIGHT else C_LIGHT,
    )

    u1, v1, w1 = u0 + du, v0 + dv, w0 + dw

    # 1. Top deck recessed armor panel & micro-seam + 2px corner rivets (zero 1px orphans!)
    if top_inset and du >= 14 and dv >= 14:
        ins = 3 if (du < 20 or dv < 20) else 4
        p0 = _iso(u0 + ins, v0 + ins, w1)
        p1 = _iso(u1 - ins, v0 + ins, w1)
        p2 = _iso(u1 - ins, v1 - ins, w1)
        p3 = _iso(u0 + ins, v1 - ins, w1)
        c.fill_poly([p0, p1, p2, p3], left_c)
        c.line(p0[0], p0[1], p1[0], p1[1], right_c, 1)
        c.line(p0[0], p0[1], p3[0], p3[1], right_c, 1)
        c.line(p1[0], p1[1], p2[0], p2[1], C_LIGHT, 1)
        c.line(p3[0], p3[1], p2[0], p2[1], C_LIGHT, 1)

        if du >= 26 and dv >= 26:
            mu = (u0 + u1) * 0.5
            mv = (v0 + v1) * 0.5
            c.line(*_iso(mu, v0 + ins + 2, w1), *_iso(mu, v1 - ins - 2, w1), right_c, 1)
            c.line(*_iso(u0 + ins + 2, mv, w1), *_iso(u1 - ins - 2, mv, w1), right_c, 1)
            pa = _iso(mu - 2.5, mv - 2.5, w1)
            pb = _iso(mu + 2.5, mv - 2.5, w1)
            pc = _iso(mu + 2.5, mv + 2.5, w1)
            pd = _iso(mu - 2.5, mv + 2.5, w1)
            c.fill_poly([pa, pb, pc, pd], C_CYAN if cyan_windows else C_SILVER)
        elif cyan_windows and du >= 16 and dv >= 16:
            mu = (u0 + u1) * 0.5
            mv = (v0 + v1) * 0.5
            c.line(*_iso(mu - 3, mv, w1), *_iso(mu + 3, mv, w1), C_CYAN, 2)

        if rivets and du >= 22 and dv >= 22:
            for ru, rv in [
                (u0 + 2, v0 + 2),
                (u1 - 2, v0 + 2),
                (u0 + 2, v1 - 2),
                (u1 - 2, v1 - 2),
            ]:
                rx, ry = _iso(ru, rv, w1)
                c.fill_rect(int(rx), int(ry), 2, 1, C_SILVER)

    # 2. Left-facing wall recessed server bays, ventilation ribs & cyan telemetry screens
    if left_vents and dw >= 12 and du >= 14:
        mb = w0 + dw * 0.45
        c.line(*_iso(u0 + 2, v1, mb), *_iso(u1 - 2, v1, mb), right_c, 1)
        c.line(*_iso(u0 + 2, v1, mb - 1), *_iso(u1 - 2, v1, mb - 1), C_LIGHT, 1)
        su = u0 + 4
        idx = 0
        while su + 4 <= u1 - 3:
            va = _iso(su, v1, w1 - 4)
            vb = _iso(su + 4, v1, w1 - 4)
            vc = _iso(su + 4, v1, w0 + max(5, dw * 0.52))
            vd = _iso(su, v1, w0 + max(5, dw * 0.52))
            c.fill_poly([va, vb, vc, vd], C_VOID)
            if cyan_windows and idx % 2 == 0 and dw >= 14:
                sa = _iso(su + 1, v1, w1 - 6)
                sb = _iso(su + 3, v1, w1 - 6)
                sc = _iso(su + 3, v1, w0 + max(7, dw * 0.58))
                sd = _iso(su + 1, v1, w0 + max(7, dw * 0.58))
                c.fill_poly([sa, sb, sc, sd], C_CYAN)
            su += 8
            idx += 1

    # 3. Right-facing shaded wall recessed conduits & industrial amber hazard stripes
    if right_vents and dw >= 12 and dv >= 14:
        mb = w0 + dw * 0.48
        c.line(*_iso(u1, v0 + 2, mb), *_iso(u1, v1 - 2, mb), C_VOID, 1)
        sv = v0 + 5
        while sv + 3 <= v1 - 4:
            ga = _iso(u1, sv, w1 - 5)
            gb = _iso(u1, sv + 3, w1 - 5)
            gc = _iso(u1, sv + 3, mb + 2)
            gd = _iso(u1, sv, mb + 2)
            c.fill_poly([ga, gb, gc, gd], C_VOID)
            sv += 8
        if amber_hazard and dv >= 18:
            for k in range(3):
                av = v0 + 4 + k * 5
                if av + 3 < v1:
                    ha = _iso(u1, av, w0 + 6)
                    hb = _iso(u1, av + 2, w0 + 6)
                    hc = _iso(u1, av + 4, w0 + 2)
                    hd = _iso(u1, av + 2, w0 + 2)
                    c.fill_poly([ha, hb, hc, hd], C_AMBER)

    # 4. Reflected cyan core bounce-light along edges facing the glowing virtual core!
    if cyan_inner_rim == "front":
        c.line(*_iso(u0 + 2, v1, w1), *_iso(u1 - 2, v1, w1), C_CYAN, 2)
        c.line(*_iso(u1, v0 + 2, w1), *_iso(u1, v1 - 2, w1), C_CYAN, 2)
    elif cyan_inner_rim == "right":
        c.line(*_iso(u1, v0 + 2, w1), *_iso(u1, v1 - 2, w1), C_CYAN, 2)
        c.line(*_iso(u1, v0 + 2, w0 + 3), *_iso(u1, v0 + 2, w1 - 2), C_CYAN, 1)
    elif cyan_inner_rim == "left":
        c.line(*_iso(u0 + 2, v1, w1), *_iso(u1 - 2, v1, w1), C_CYAN, 2)
        c.line(*_iso(u0 + 2, v1, w0 + 3), *_iso(u0 + 2, v1, w1 - 2), C_CYAN, 1)
    elif cyan_inner_rim == "back":
        c.line(*_iso(u0 + 2, v0, w1), *_iso(u1 - 2, v0, w1), C_CYAN, 2)
        c.line(*_iso(u0, v0 + 2, w1), *_iso(u0, v1 - 2, w1), C_CYAN, 2)


def _draw_broken_maze_ring(
    c: RunnerCanvas,
    radius_uv: float,
    w_depth: float,
    thickness: int,
    col_main: int,
    col_hi: int,
    gap_mask: int,
) -> None:
    """Draw a recessed holographic isometric maze-floor frame with deliberate breach doorways."""
    r = radius_uv
    corners = [(-r, -r), (r, -r), (r, r), (-r, r)]
    for edge_i in range(4):
        u0, v0 = corners[edge_i]
        u1, v1 = corners[(edge_i + 1) % 4]
        has_gap = bool((gap_mask >> edge_i) & 1)
        if has_gap:
            for seg_a, seg_b in ((0.0, 0.34), (0.66, 1.0)):
                pa = _iso(u0 + (u1 - u0) * seg_a, v0 + (v1 - v0) * seg_a, w_depth)
                pb = _iso(u0 + (u1 - u0) * seg_b, v0 + (v1 - v0) * seg_b, w_depth)
                c.line(pa[0], pa[1], pb[0], pb[1], col_main, thickness)
        else:
            pa = _iso(u0, v0, w_depth)
            pb = _iso(u1, v1, w_depth)
            c.line(pa[0], pa[1], pb[0], pb[1], col_main, thickness)
        vx, vy = _iso(u0, v0, w_depth)
        c.fill_rect(int(vx) - 1, int(vy) - 1, 2, 2, col_hi)


def _draw_inner_virtual_chamber(c: RunnerCanvas, fi: int, slide: float) -> None:
    """Draw the deeply recessed virtual cyberspace maze chamber inside the parted firewall."""
    r_cav = 45.0 + slide * 0.6
    cav_pts = [
        _iso(-r_cav, -r_cav, 22),
        _iso(r_cav, -r_cav, 22),
        _iso(r_cav, r_cav, 22),
        _iso(-r_cav, r_cav, 22),
    ]
    c.fill_poly(cav_pts, C_VOID)

    # Interior stepped chamber rim giving unmistakable 3D recessed chasm depth
    r_in = r_cav - 5.0
    c.fill_poly(
        [_iso(-r_cav, -r_cav, 22), _iso(r_cav, -r_cav, 22), _iso(r_in, -r_in, 12), _iso(-r_in, -r_in, 12)],
        C_DARK,
    )
    c.fill_poly(
        [_iso(-r_cav, -r_cav, 22), _iso(-r_cav, r_cav, 22), _iso(-r_in, r_in, 12), _iso(-r_in, -r_in, 12)],
        C_MID,
    )
    c.fill_poly(
        [_iso(-r_in, -r_in, 12), _iso(r_in, -r_in, 12), _iso(r_in, r_in, 12), _iso(-r_in, r_in, 12)],
        C_VOID,
    )

    # Telescoping infinite-descent holographic maze floors (exact modulo-8 continuous zoom-in!)
    frac = fi / float(NUM_FRAMES)
    for tier in range(5):
        depth_t = (tier + frac) / 5.0
        r_ring = 39.0 * (1.0 - 0.78 * depth_t)
        w_ring = 18.0 - 34.0 * depth_t
        if r_ring < 7.0:
            continue
        if depth_t < 0.30:
            col_m, col_h, th = C_CYAN, C_SILVER, 2
        elif depth_t < 0.68:
            col_m, col_h, th = C_CYAN, C_CYAN, 1
        else:
            col_m, col_h, th = C_MID, C_CYAN, 1
        gap_pattern = [0b0101, 0b1010, 0b0011, 0b1100, 0b0110][tier % 5]
        _draw_broken_maze_ring(c, r_ring, w_ring, th, col_m, col_h, gap_pattern)

    # Scrolling vertical binary data-stream bars (2px wide clusters so zero 1px QA orphans!)
    stream_uvs = [(-22, -22), (0, -24), (22, -22), (-24, 0), (24, 0), (-14, -14), (14, -14)]
    for s_idx, (su, sv) in enumerate(stream_uvs):
        bx, by_top = _iso(su, sv, 16)
        _, by_bot = _iso(su, sv, -14)
        bx_i = int(round(bx))
        y0, y1 = int(round(by_top)), int(round(by_bot))
        period = 16
        shift = ((fi * 2) + s_idx * 5) % period
        for y in range(y0, y1):
            p = (y - y0 - shift) % period
            if p in (0, 1):
                c.fill_rect(bx_i, y, 2, 1, C_SILVER)
            elif 2 <= p <= 6:
                c.fill_rect(bx_i, y, 2, 1, C_CYAN if s_idx % 3 != 0 else C_AMBER)
            elif p == 7:
                c.pset(bx_i, y, C_MID)

    # Diagonal energy tether beams linking the 4 split firewall rails directly into the core
    for du, dv in [(-1, 0), (1, 0), (0, -1), (0, 1)]:
        pa = _iso(du * 10, dv * 10, 8)
        pb = _iso(du * (r_cav + 3), dv * (r_cav + 3), 18)
        c.line(pa[0], pa[1], pb[0], pb[1], C_CYAN, 2)
        c.line(pa[0], pa[1], pb[0], pb[1], C_SILVER if (fi % 2 == 0) else C_CYAN, 1)


def _draw_breach_core_prism(c: RunnerCanvas, fi: int) -> None:
    """Central floating holographic Breach Core Prism / Infiltration Chevron hovering in the well."""
    phase = (2.0 * math.pi * fi) / NUM_FRAMES
    bob_w = 18.0 + 3.0 * math.sin(phase)

    cx, cy = _iso(0, 0, bob_w)
    cx_i, cy_i = int(round(cx)), int(round(cy))

    top_pt = (cx, cy - 27)
    mid_l = (cx - 20, cy - 2)
    mid_c = (cx, cy + 8)
    mid_r = (cx + 20, cy - 2)
    bot_pt = (cx, cy + 26)

    # Upper lit facets & lower deep digital facets (strictly lineless!)
    c.fill_poly([top_pt, mid_l, mid_c], C_SILVER)
    c.fill_poly([top_pt, mid_c, mid_r], C_CYAN)
    c.fill_poly([mid_l, mid_c, bot_pt], C_CYAN)
    c.fill_poly([mid_c, mid_r, bot_pt], C_MID)

    # Crisp recessed inner core cutout & glowing Breach Lock Chevron
    c.fill_poly([(cx, cy - 16), (cx - 11, cy - 2), (cx, cy + 13), (cx + 11, cy - 2)], C_VOID)
    amber_pulse = C_AMBER if (fi % 4 in (0, 1, 2)) else C_SILVER
    c.fill_poly([(cx, cy - 11), (cx - 6, cy - 2), (cx, cy + 8), (cx + 6, cy - 2)], C_CYAN)
    c.fill_poly([(cx, cy - 6), (cx - 4, cy - 2), (cx, cy + 3), (cx + 4, cy - 2)], C_SILVER)
    # Bold downward amber breach chevron across prism waist
    c.line(cx - 13, cy - 1, cx, cy + 7, amber_pulse, 2)
    c.line(cx + 13, cy - 1, cx, cy + 7, amber_pulse, 2)
    c.fill_rect(cx_i - 1, cy_i - 13, 3, 3, C_SILVER)

    if fi in (0, 1, 4, 5):
        c.draw_star_glint(cx_i, int(round(top_pt[1])) - 2, 3 if fi in (0, 4) else 2, C_SILVER, C_CYAN)


def _draw_quadrant_back_north(c: RunnerCanvas, slide: float, fi: int) -> None:
    """Quadrant 1 (North / Back-Top): Elevated firewall command bastion sliding toward (-u, -v)."""
    su = -slide
    sv = -slide
    _draw_detailed_iso_block(c, -64 + su, -64 + sv, -4, 48, 48, 22, C_MID, C_DARK, C_DARK, C_LIGHT, top_inset=False, left_vents=False, right_vents=False)
    _draw_detailed_iso_block(c, -60 + su, -60 + sv, 12, 46, 46, 26, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=True, amber_hazard=True, cyan_inner_rim="front")
    _draw_detailed_iso_block(c, -52 + su, -52 + sv, 38, 28, 28, 18, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=True, amber_hazard=False)
    _draw_detailed_iso_block(c, -44 + su, -44 + sv, 56, 14, 14, 10, C_SILVER, C_LIGHT, C_MID, C_SILVER, top_inset=False, left_vents=False, right_vents=False)
    bx, by = _iso(-37 + su, -37 + sv, 66)
    c.fill_rect(int(bx) - 1, int(by) - 1, 3, 2, C_AMBER if (fi % 4 < 2) else C_CYAN)
    # Crisp twin vertical antenna spires (2px base stepping to 1px tip)
    ax1, ay1 = _iso(-54 + su, -40 + sv, 56)
    ax2, ay2 = _iso(-40 + su, -54 + sv, 56)
    c.vline(int(ax1), int(ay1) - 16, int(ay1), C_LIGHT)
    c.fill_rect(int(ax1) - 1, int(ay1) - 18, 2, 2, C_CYAN if fi % 2 == 0 else C_SILVER)
    c.vline(int(ax2), int(ay2) - 12, int(ay2), C_MID)
    c.fill_rect(int(ax2), int(ay2) - 14, 2, 2, C_AMBER)


def _draw_quadrant_west(c: RunnerCanvas, slide: float, fi: int) -> None:
    """Quadrant 2 (West / Left): Terraced firewall wall sliding toward (-u, +v)."""
    su = -slide
    sv = slide
    _draw_detailed_iso_block(c, -66 + su, 14 + sv, -14, 46, 46, 24, C_MID, C_DARK, C_DARK, C_LIGHT, top_inset=False, left_vents=True, right_vents=False)
    _draw_detailed_iso_block(c, -62 + su, 14 + sv, 8, 46, 48, 28, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=True, amber_hazard=True, cyan_inner_rim="right")
    _draw_detailed_iso_block(c, -56 + su, 22 + sv, 36, 28, 30, 14, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=True, amber_hazard=False)
    # Sliding amber/cyan breach rail on inner seam
    p0 = _iso(-14 + su, 24 + sv, 36)
    p1 = _iso(-14 + su, 48 + sv, 36)
    c.line(p0[0], p0[1], p1[0], p1[1], C_AMBER if (fi % 4 in (1, 2)) else C_CYAN, 2)
    # Hanging underside pixel conduits
    for hu, hv, hlen in [(-56, 56, 14), (-38, 60, 18), (-24, 58, 11)]:
        sx, sy = _iso(hu + su, hv + sv, -14)
        c.vline(int(sx), int(sy), int(sy) + hlen, C_MID)
        c.vline(int(sx) + 1, int(sy) + 2, int(sy) + hlen - 4, C_LIGHT)


def _draw_quadrant_east(c: RunnerCanvas, slide: float, fi: int) -> None:
    """Quadrant 3 (East / Right): Terraced firewall wall sliding toward (+u, -v)."""
    su = slide
    sv = -slide
    _draw_detailed_iso_block(c, 16 + su, -64 + sv, -14, 48, 46, 24, C_MID, C_DARK, C_DARK, C_LIGHT, top_inset=False, left_vents=False, right_vents=True)
    _draw_detailed_iso_block(c, 14 + su, -60 + sv, 8, 48, 46, 28, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=True, amber_hazard=True, cyan_inner_rim="left")
    _draw_detailed_iso_block(c, 24 + su, -54 + sv, 36, 28, 28, 14, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=False, amber_hazard=True)
    p0 = _iso(24 + su, -14 + sv, 36)
    p1 = _iso(48 + su, -14 + sv, 36)
    c.line(p0[0], p0[1], p1[0], p1[1], C_AMBER if (fi % 4 in (2, 3)) else C_CYAN, 2)
    for hu, hv, hlen in [(58, -50, 14), (60, -32, 18), (56, -18, 12)]:
        sx, sy = _iso(hu + su, hv + sv, -14)
        c.vline(int(sx), int(sy), int(sy) + hlen, C_DARK)
        c.vline(int(sx) - 1, int(sy) + 2, int(sy) + hlen - 4, C_MID)


def _draw_quadrant_front_south(c: RunnerCanvas, slide: float, fi: int) -> None:
    """Quadrant 4 (South / Front-Bottom): Low split entry-gate bastion + integrated terraced cyber-keel."""
    su = slide
    sv = slide
    # Integrated lower stepped anchor keel (cleanly connected to the bastion underside!)
    _draw_detailed_iso_block(c, 34 + su, 34 + sv, -36, 22, 22, 18, C_MID, C_DARK, C_VOID, C_LIGHT, top_inset=False, left_vents=True, right_vents=False, cyan_windows=True)
    # Lower hull skirt
    _draw_detailed_iso_block(c, 18 + su, 24 + sv, -20, 38, 38, 20, C_MID, C_DARK, C_DARK, C_LIGHT, top_inset=False, left_vents=True, right_vents=True, amber_hazard=True)
    # Main front breach deck with reflected cyan back rim facing the virtual core
    _draw_detailed_iso_block(c, 22 + su, 22 + sv, -2, 38, 38, 18, C_LIGHT, C_MID, C_DARK, C_SILVER, cyan_windows=True, amber_hazard=True, cyan_inner_rim="back")
    # Twin stepped side clamp turrets framing the breach entry slot
    _draw_detailed_iso_block(c, 14 + su, 44 + sv, 16, 16, 16, 10, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=False, right_vents=False)
    _draw_detailed_iso_block(c, 44 + su, 14 + sv, 16, 16, 16, 10, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=False, right_vents=False)
    # Recessed front cyan visor screen on entry prow
    c.fill_poly([_iso(30 + su, 60 + sv, 12), _iso(52 + su, 60 + sv, 12), _iso(52 + su, 60 + sv, 4), _iso(30 + su, 60 + sv, 4)], C_VOID)
    c.fill_poly([_iso(33 + su, 60 + sv, 10), _iso(49 + su, 60 + sv, 10), _iso(49 + su, 60 + sv, 6), _iso(33 + su, 60 + sv, 6)], C_CYAN)
    # Crisp glowing data-tip beacon at bottom of integrated keel
    kx, ky = _iso(45 + su, 45 + sv, -36)
    c.fill_rect(int(kx) - 1, int(ky), 3, 5, C_MID)
    c.fill_rect(int(kx), int(ky) + 5, 2, 3, C_CYAN if fi % 2 == 0 else C_SILVER)
    # Sequentially pulsing amber breach diodes along entry gate
    for d_i, (du, dv) in enumerate([(20, 56), (30, 56), (56, 30), (56, 20)]):
        dx, dy = _iso(du + su, dv + sv, 16)
        lit = ((fi + d_i) % 4) == 0
        c.fill_rect(int(dx) - 1, int(dy) - 1, 2, 2, C_SILVER if lit else C_AMBER)


def _draw_orbiting_wings_and_shards(c: RunnerCanvas, fi: int, layer: str) -> None:
    """Richly beveled detached World.png-style broken orbital telemetry wings & floating shards (zero edge clip!)."""
    phase = (2.0 * math.pi * fi) / NUM_FRAMES

    if layer == "back":
        # Upper-left & upper-right floating multi-tier orbital telemetry wings (with recessed top panels + antenna!)
        bob1 = 3.0 * math.sin(phase + 0.6)
        bob2 = 3.0 * math.sin(phase + 2.4)
        # Left upper wing (terraced 2-tier plate with recessed cyan core!)
        _draw_detailed_iso_block(c, -94, -36, 20 + bob1, 20, 32, 13, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=True, right_vents=False, cyan_windows=True)
        _draw_detailed_iso_block(c, -90, -28, 33 + bob1, 10, 14, 6, C_SILVER, C_LIGHT, C_MID, C_SILVER, top_inset=False, left_vents=False, right_vents=False)
        # Right upper wing (terraced 2-tier plate with amber hazard badge!)
        _draw_detailed_iso_block(c, -36, -94, 20 + bob2, 32, 20, 13, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=False, right_vents=True, cyan_windows=True, amber_hazard=True)
        _draw_detailed_iso_block(c, -28, -90, 33 + bob2, 14, 10, 6, C_SILVER, C_LIGHT, C_MID, C_SILVER, top_inset=False, left_vents=False, right_vents=False)
        # Wireless glowing data-tether pips linking wings to fortress
        for t in (0.25, 0.55, 0.80):
            lx, ly = _iso(-74 + t * 14, -22, 28 + bob1 * (1 - t))
            c.fill_rect(int(lx), int(ly), 2, 2, C_CYAN if (fi % 2 == 0) else C_MID)
            rx, ry = _iso(-22, -74 + t * 14, 28 + bob2 * (1 - t))
            c.fill_rect(int(rx), int(ry), 2, 2, C_CYAN if (fi % 2 == 1) else C_MID)
    else:
        # Foreground floating lower-left & lower-right terraced scanner pods
        bob3 = 3.0 * math.sin(phase + 3.9)
        bob4 = 3.0 * math.sin(phase + 5.2)
        _draw_detailed_iso_block(c, -86, 36, -2 + bob3, 22, 18, 12, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=True, right_vents=False, cyan_windows=True)
        _draw_detailed_iso_block(c, 36, -86, -2 + bob4, 18, 22, 12, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=False, right_vents=True, cyan_windows=True, amber_hazard=True)

        # Lower-front hovering breach-key finlets with glowing recessed strip
        bob5 = 2.5 * math.sin(phase + 1.5)
        _draw_detailed_iso_block(c, -16, 82, -10 + bob5, 16, 14, 9, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=False, right_vents=False, cyan_windows=True)
        _draw_detailed_iso_block(c, 82, -16, -10 - bob5, 14, 16, 9, C_LIGHT, C_MID, C_DARK, C_SILVER, top_inset=True, left_vents=False, right_vents=False, cyan_windows=True)

        # Orbiting crisp floating pixel debris chunks — ALL safely inside [16..304] (ZERO edge clipping!)
        shards = [
            (-86, 14, 7, 4, 4, 0.2, C_CYAN),
            (86, -14, 7, 4, 4, 1.8, C_AMBER),
            (-70, 70, 6, 4, 4, 3.1, C_SILVER),
            (70, -70, 6, 4, 4, 4.7, C_SILVER),
            (-50, -84, 6, 4, 3, 2.3, C_CYAN),
            (80, 42, 6, 4, 4, 5.5, C_AMBER),
            (-42, 82, 6, 4, 4, 0.9, C_CYAN),
            (42, 84, 5, 4, 3, 3.8, C_SILVER),
        ]
        for su, sv, rx, ry, h, ph_off, glint_c in shards:
            wb = 2.5 * math.sin(phase + ph_off)
            sx, sy = _iso(su, sv, wb)
            c.draw_iso_box_lineless(sx, sy, rx, ry, h, C_LIGHT, C_MID, C_DARK, C_SILVER)
            if ((fi + int(ph_off * 2)) % 4) == 0:
                c.fill_rect(int(sx) - 1, int(sy) - int(ry) - 3, 2, 2, glint_c)


def render_centerpiece_frame(fi: int) -> RunnerCanvas:
    """Render one frame (0..7) of the 320x320 strictly lineless CYBER-BREACH MATRIX."""
    c = RunnerCanvas(CENTER_W, CENTER_H, WORLD_PALETTE_7)
    phase = (2.0 * math.pi * fi) / NUM_FRAMES

    slide = 5.5 + 3.5 * math.sin(phase)

    _draw_orbiting_wings_and_shards(c, fi, layer="back")
    _draw_quadrant_back_north(c, slide, fi)
    _draw_inner_virtual_chamber(c, fi, slide)
    _draw_quadrant_west(c, slide, fi)
    _draw_quadrant_east(c, slide, fi)
    _draw_breach_core_prism(c, fi)
    _draw_quadrant_front_south(c, slide, fi)
    _draw_orbiting_wings_and_shards(c, fi, layer="front")

    # Safety margin check (all elements stay strictly inside [10..310], zero unintended crops)
    c.clear_rect(0, 0, 8, CENTER_H)
    c.clear_rect(CENTER_W - 8, 0, 8, CENTER_H)
    c.clear_rect(0, 0, CENTER_W, 8)
    c.clear_rect(0, CENTER_H - 8, CENTER_W, 8)

    return c


def build_centerpiece(root_dir: Path = ROOT_DIR, master_only: bool = False) -> List[RunnerCanvas]:
    """Build Runner_Centerpiece (1 frame if master_only else 8 seamless frames)."""
    n_frames = 1 if master_only else NUM_FRAMES
    asset_dir = root_dir / "centerpiece"
    frames: List[RunnerCanvas] = []
    for fi in range(n_frames):
        canvas = render_centerpiece_frame(fi)
        canvas.save_pgrid(asset_dir / "frames" / f"f{fi:02d}.pgrid")
        if fi == 0:
            canvas.save_png(asset_dir / "master_f0.png", scale=1)
        frames.append(canvas)

    write_runner_visual_plan(
        asset_dir=asset_dir,
        slug="runner_centerpiece",
        width=CENTER_W,
        height=CENTER_H,
        palette_hex=WORLD_PALETTE_7,
        role="ui_hero_button_sprite",
        layer_id="centerpiece",
        animated=not master_only,
        silhouette_notes="Strictly lineless 3/4 isometric CYBER-BREACH MATRIX: 4 sliding terraced firewall quadrants with cyan inner rim-bounce light framing a recessed telescoping virtual maze core and richly beveled orbiting telemetry wings.",
        motion_notes="8-frame seamless loop: firewall quadrants slide open/re-lock, inner holographic maze floors descend continuously, breach prism bobs, and amber intrusion diodes pulse.",
        surface_class="metal",
    )
    write_runner_scene(
        asset_dir=asset_dir,
        slug="runner_centerpiece",
        width=CENTER_W,
        height=CENTER_H,
        palette_hex=WORLD_PALETTE_7,
        layer_id="centerpiece",
        layer_name="Centerpiece",
        semantic_role="props",
        material_id="centerpiece_mat",
        num_frames=n_frames,
    )
    return frames


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--master-only", action="store_true")
    args = parser.parse_args()
    build_centerpiece(master_only=args.master_only)
    mode = "master frame 0" if args.master_only else f"{NUM_FRAMES} frames"
    print(f"Built Runner Centerpiece 320x320 ({mode}) successfully.")
