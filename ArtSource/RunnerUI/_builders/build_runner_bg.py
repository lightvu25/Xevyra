"""Builder for the 3 static 270x480 parallax background layers of Runner Mode.

Layers (all strictly lineless, exact 7-color World.png palette, binary alpha 0/255):
  1. Runner_BG_Far  - Deep virtual cyberspace lattice & distant monolithic server silhouettes
  2. Runner_BG_Mid  - Atmospheric mid-value World.png-style broken firewall pylons framing (135, 286)
  3. Runner_BG_Fore - Darker high-depth foreground framing shards inside y=90..408

Figure-ground discipline (VR-005): BG layers deliberately stay in darker/mid steel tones
(#111b2b, #253449, #3c536b, sparing #71869a rim edges — ZERO #a9b8c5 silver) so the hero
320x320 Centerpiece dominates the value hierarchy immediately!
"""
from __future__ import annotations

import math
import sys
from pathlib import Path
from typing import Dict, Tuple

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from runner_common import (  # noqa: E402
    BG_H,
    BG_W,
    C_AMBER,
    C_CYAN,
    C_DARK,
    C_LIGHT,
    C_MID,
    C_VOID,
    FOCAL_X,
    FOCAL_Y,
    ROOT_DIR,
    TEXT_BAND_Y0,
    TEXT_BAND_Y1,
    WORLD_PALETTE_7,
    RunnerCanvas,
    write_runner_scene,
    write_runner_visual_plan,
)


def _in_text_safe_zone(x: float, y: float) -> bool:
    return 24 <= x <= (BG_W - 24) and TEXT_BAND_Y0 <= y <= TEXT_BAND_Y1


def _in_center_pocket(x: float, y: float, r: float = 84.0) -> bool:
    return math.hypot(x - FOCAL_X, y - FOCAL_Y) < r


def _draw_bg_iso_structure(
    c: RunnerCanvas,
    ox: float,
    oy: float,
    du: float,
    dv: float,
    dw: float,
    top_c: int = C_LIGHT,
    left_c: int = C_MID,
    right_c: int = C_DARK,
    ridge_c: int = C_LIGHT,
    cyan_slits: bool = False,
    amber_stripe: bool = False,
    vents: bool = True,
) -> Dict[str, Tuple[float, float]]:
    """Draw a recessed atmospheric lineless isometric architectural block (no C_SILVER, no exterior C_VOID)."""
    pts = c.draw_iso_box_3d(
        ox,
        oy,
        0,
        0,
        0,
        du,
        dv,
        dw,
        top_c=top_c,
        left_c=left_c,
        right_c=right_c,
        ridge_c=ridge_c,
        top_left_edge_c=ridge_c,
    )

    # Large recessed top deck in C_MID/C_DARK keeps overall top luminance subdued while keeping crisp lineless planes
    if du >= 12 and dv >= 12:
        inset = 2
        p0 = c.iso_project(ox, oy, inset, inset, dw)
        p1 = c.iso_project(ox, oy, du - inset, inset, dw)
        p2 = c.iso_project(ox, oy, du - inset, dv - inset, dw)
        p3 = c.iso_project(ox, oy, inset, dv - inset, dw)
        c.fill_poly([p0, p1, p2, p3], C_DARK)
        c.line(p0[0], p0[1], p1[0], p1[1], C_VOID, 1)
        c.line(p0[0], p0[1], p3[0], p3[1], C_VOID, 1)

    # Side face recessed vertical bays & restrained cyan telemetry slits
    if vents and dw >= 12 and du >= 12:
        steps = max(1, int(du // 8))
        for i in range(steps):
            su = 3 + i * 7
            if su + 4 >= du:
                break
            va = c.iso_project(ox, oy, su, dv, dw - 3)
            vb = c.iso_project(ox, oy, su + 3, dv, dw - 3)
            vc = c.iso_project(ox, oy, su + 3, dv, 4)
            vd = c.iso_project(ox, oy, su, dv, 4)
            c.fill_poly([va, vb, vc, vd], C_VOID)
            if cyan_slits and i == 0 and dw >= 16:
                sa = c.iso_project(ox, oy, su + 1, dv, dw - 6)
                sb = c.iso_project(ox, oy, su + 2, dv, dw - 6)
                sc = c.iso_project(ox, oy, su + 2, dv, max(6, dw - 10))
                sd = c.iso_project(ox, oy, su + 1, dv, max(6, dw - 10))
                c.fill_poly([sa, sb, sc, sd], C_CYAN)

    # Right shadow face horizontal panel divider + clean 2px-wide amber hazard dash (zero 1px orphans!)
    if dw >= 12 and dv >= 12:
        mid_w = dw * 0.5
        s0 = c.iso_project(ox, oy, du, 2, mid_w)
        s1 = c.iso_project(ox, oy, du, dv - 2, mid_w)
        c.line(s0[0], s0[1], s1[0], s1[1], C_VOID, 1)
        if amber_stripe and dv >= 16:
            ha = c.iso_project(ox, oy, du, 4, 5)
            hb = c.iso_project(ox, oy, du, 9, 5)
            hc = c.iso_project(ox, oy, du, 9, 3)
            hd = c.iso_project(ox, oy, du, 4, 3)
            c.fill_poly([ha, hb, hc, hd], C_AMBER)

    return pts


def build_bg_far() -> RunnerCanvas:
    """Layer 1: Deep virtual cyberspace horizon lattice & receding monolith columns (ultra-low contrast)."""
    c = RunnerCanvas(BG_W, BG_H, WORLD_PALETTE_7)

    # 1. Perspective cyber-grid spokes radiating subtly from (FOCAL_X, FOCAL_Y)
    spoke_angles_deg = [
        -158, -142, -124, -106, -74, -56, -38, -22,
        16, 32, 50, 68, 86, 94, 112, 130, 148, 164,
    ]
    for deg in spoke_angles_deg:
        rad = math.radians(deg)
        dx, dy = math.cos(rad), math.sin(rad)
        for r in range(40, 255):
            px = int(round(FOCAL_X + dx * r))
            py = int(round(FOCAL_Y + dy * r))
            if px < 8 or px >= BG_W - 8 or py < 10 or py >= BG_H - 10:
                break
            if r > 188 and (r % 5 >= 2):
                continue
            if _in_text_safe_zone(px, py):
                if r % 7 != 0:
                    continue
                c.pset(px, py, C_VOID)
                continue
            if r % 2 == 0 or r < 142:
                c.pset(px, py, C_DARK)

    # 2. Concentric octagonal/isometric cyberspace depth rings behind the focal altar
    for ring_idx, (rx, ry) in enumerate([(48, 26), (78, 46), (110, 66), (138, 88)]):
        col = C_MID if ring_idx == 0 else C_DARK
        pts = [
            (FOCAL_X, FOCAL_Y - ry),
            (FOCAL_X + rx * 0.72, FOCAL_Y - ry * 0.55),
            (FOCAL_X + rx, FOCAL_Y),
            (FOCAL_X + rx * 0.72, FOCAL_Y + ry * 0.55),
            (FOCAL_X, FOCAL_Y + ry),
            (FOCAL_X - rx * 0.72, FOCAL_Y + ry * 0.55),
            (FOCAL_X - rx, FOCAL_Y),
            (FOCAL_X - rx * 0.72, FOCAL_Y - ry * 0.55),
        ]
        for i in range(len(pts)):
            a = pts[i]
            b = pts[(i + 1) % len(pts)]
            if a[1] < TEXT_BAND_Y1 + 2 and b[1] < TEXT_BAND_Y1 + 2:
                c.line_dashed(a[0], a[1], b[0], b[1], C_DARK, dash=2, gap=5)
            else:
                c.line_dashed(a[0], a[1], b[0], b[1], col, dash=5 if ring_idx < 2 else 3, gap=3)

    # 3. Distant shadowed monolithic server towers framing the left/right edges & deep abyss
    far_towers = [
        (10, 48, 22, 130, "right"),
        (36, 72, 14, 96, "right"),
        (238, 42, 22, 136, "left"),
        (218, 78, 15, 88, "left"),
        (10, 212, 26, 178, "right"),
        (40, 238, 16, 142, "right"),
        (234, 218, 26, 174, "left"),
        (212, 244, 17, 136, "left"),
        (68, 368, 14, 84, "right"),
        (188, 370, 14, 82, "left"),
        (104, 396, 12, 62, "right"),
        (154, 396, 12, 62, "left"),
    ]
    for tx, ty, tw, th, lit_side in far_towers:
        c.fill_chamfer_rect(tx, ty, tw, th, 3, C_DARK)
        if lit_side == "right":
            c.vline(tx + tw - 1, ty + 4, ty + th - 6, C_MID)
        else:
            c.vline(tx, ty + 4, ty + th - 6, C_MID)
        for sy in range(ty + 10, ty + th - 10, 14):
            c.hline(tx + 2, tx + tw - 3, sy, C_VOID)
            if not _in_text_safe_zone(tx + tw // 2, sy):
                c.fill_rect(tx + 4, sy + 3, max(2, tw - 8), 5, C_VOID)
        cx = tx + tw // 2
        c.line_dashed(cx, max(10, ty - 18), cx, ty - 1, C_DARK, dash=3, gap=2)
        c.line_dashed(cx, ty + th, cx, min(BG_H - 12, ty + th + 16), C_DARK, dash=3, gap=3)

    # 4. Distant subtle virtual coordinate crosshairs (outside text band)
    ticks = [
        (56, 54), (212, 56), (92, 42), (178, 44),
        (62, 232), (208, 230), (54, 344), (216, 342),
        (94, 386), (176, 386), (135, 422), (135, 34),
    ]
    for tx, ty in ticks:
        if _in_text_safe_zone(tx, ty):
            continue
        col = C_MID
        c.hline(tx - 2, tx + 2, ty, col)
        c.vline(tx, ty - 2, ty + 2, col)
        c.pset(tx, ty, C_DARK)

    for hy in (380, 400, 422, 444):
        span = 76 if hy < 425 else 54
        c.line_dashed(FOCAL_X - span, hy, FOCAL_X + span, hy, C_DARK, dash=6, gap=4)

    return c


def build_bg_mid() -> RunnerCanvas:
    """Layer 2: Atmospheric recessed World.png-style cantilevered firewall pylons framing (135, 286).

    Uses subdued C_MID/C_DARK planes with C_LIGHT thin rim bevels (NO C_SILVER, NO exterior C_VOID)
    so the bright 320x320 Centerpiece pops sharply off the mid-ground while staying 100% lineless!
    """
    c = RunnerCanvas(BG_W, BG_H, WORLD_PALETTE_7)

    # 1. Left-flank sculptural cantilevered firewall megastructure (broken vertical spire + twin decks)
    _draw_bg_iso_structure(c, 22, 212, 22, 16, 26, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, vents=True)
    _draw_bg_iso_structure(c, 18, 250, 26, 20, 34, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, amber_stripe=True)
    _draw_bg_iso_structure(c, 42, 236, 18, 9, 8, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=False, vents=False)
    _draw_bg_iso_structure(c, 22, 298, 24, 18, 30, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, vents=True)
    _draw_bg_iso_structure(c, 36, 338, 28, 18, 22, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=False, amber_stripe=True)
    for sx, sy0, sy1 in [(18, 286, 314), (26, 330, 352), (48, 248, 264), (54, 362, 386), (40, 364, 380)]:
        c.vline(sx, sy0, sy1, C_MID)
        c.vline(sx + 1, sy0 + 2, sy1 - 4, C_DARK)

    # 2. Right-flank asymmetric cantilevered firewall megastructure
    _draw_bg_iso_structure(c, 246, 206, 16, 22, 26, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, vents=True)
    _draw_bg_iso_structure(c, 248, 246, 20, 26, 34, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, amber_stripe=True)
    _draw_bg_iso_structure(c, 222, 256, 9, 16, 8, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=False, vents=False)
    _draw_bg_iso_structure(c, 242, 294, 18, 24, 30, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, vents=True)
    _draw_bg_iso_structure(c, 226, 336, 18, 28, 22, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=False, amber_stripe=True)
    for sx, sy0, sy1 in [(248, 282, 310), (238, 326, 348), (218, 268, 284), (216, 360, 384), (234, 362, 378)]:
        c.vline(sx, sy0, sy1, C_DARK)
        c.vline(sx - 1, sy0 + 2, sy1 - 4, C_MID)

    # 3. Bold twin broken lower descent anchor piers flanking the bottom vertical breach shaft (above TabBar y=408)
    _draw_bg_iso_structure(c, 74, 370, 26, 16, 20, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, vents=True)
    _draw_bg_iso_structure(c, 196, 370, 16, 26, 20, C_MID, C_MID, C_DARK, C_LIGHT, cyan_slits=True, vents=True)
    for sx in (76, 90, 180, 194):
        c.vline(sx, 392, 404, C_DARK)

    # 4. Asymmetric mid-depth floating architectural debris near left/right flanks (calm pocket clear)
    mid_shards = [
        (54, 210, 7, 4, 5),
        (216, 208, 7, 4, 5),
        (52, 318, 7, 4, 5),
        (218, 316, 7, 4, 5),
        (16, 186, 6, 4, 5),
        (254, 184, 6, 4, 5),
    ]
    for sx, sy, rx, ry, h in mid_shards:
        if _in_center_pocket(sx, sy, 86.0) or _in_text_safe_zone(sx, sy):
            continue
        c.draw_iso_box_lineless(sx, sy, rx, ry, h, C_LIGHT, C_MID, C_DARK, C_LIGHT)

    # Guarantee parallax border safety (>= 6px clean outer margin)
    c.clear_rect(0, 0, 6, BG_H)
    c.clear_rect(BG_W - 6, 0, 6, BG_H)
    c.clear_rect(0, 0, BG_W, 6)
    c.clear_rect(0, BG_H - 6, BG_W, 6)
    return c


def build_bg_fore() -> RunnerCanvas:
    """Layer 3: High-depth darker foreground framing shards inside visible Runner band (y=90..408)."""
    c = RunnerCanvas(BG_W, BG_H, WORLD_PALETTE_7)

    # Foreground framing slabs kept in darker foreground silhouette contrast (C_MID top / C_DARK body / C_LIGHT catchlight)
    # so they frame the depth cleanly without stealing silver highlights from the hero Centerpiece!
    fore_chunks = [
        # Upper-left framing cluster
        (20, 212, 12, 7, 9, True, False),
        (26, 178, 7, 4, 5, False, False),
        (15, 238, 6, 3, 5, False, True),
        # Upper-right framing cluster
        (250, 204, 12, 7, 9, True, False),
        (244, 172, 7, 4, 5, False, False),
        (255, 232, 6, 3, 5, False, True),
        # Lower-left foreground anchor (above TabBar y=408)
        (26, 366, 16, 9, 12, True, True),
        (52, 390, 10, 6, 7, False, False),
        (16, 336, 8, 5, 6, False, False),
        # Lower-right foreground anchor (above TabBar y=408)
        (244, 368, 16, 9, 12, True, True),
        (218, 390, 10, 6, 7, False, False),
        (254, 338, 8, 5, 6, False, False),
    ]
    for cx, cy, rx, ry, h, has_cyan, has_amber in fore_chunks:
        c.draw_iso_box_lineless(cx, cy, rx, ry, h, C_LIGHT, C_MID, C_DARK, C_LIGHT)
        # Subtle recessed top inset keeps foreground shards grounded in mid-dark range without exterior C_VOID
        if rx >= 10:
            c.fill_poly([(cx, cy - ry + 2), (cx + rx - 3, cy), (cx, cy + ry - 2), (cx - rx + 3, cy)], C_MID)
        if has_cyan:
            c.fill_rect(cx - 3, cy + ry // 2 + 2, 6, 2, C_CYAN)
        if has_amber:
            c.fill_rect(cx + rx // 2 - 2, cy + 2, 3, 2, C_AMBER)

    # Crisp floating peripheral data chips (2x2+ clusters so zero 1px orphans!)
    micro_bits = [
        (14, 132, 3, 2, C_MID), (20, 156, 3, 2, C_LIGHT), (12, 268, 4, 2, C_MID),
        (20, 296, 3, 2, C_DARK), (14, 316, 3, 3, C_LIGHT), (36, 348, 4, 2, C_MID),
        (72, 396, 4, 2, C_MID), (88, 398, 4, 2, C_CYAN),
        (252, 128, 3, 2, C_MID), (246, 152, 3, 2, C_LIGHT), (252, 272, 4, 2, C_MID),
        (244, 300, 3, 2, C_DARK), (252, 320, 3, 3, C_LIGHT), (230, 350, 4, 2, C_MID),
        (194, 396, 4, 2, C_MID), (178, 398, 4, 2, C_AMBER),
    ]
    for bx, by, bw, bh, col in micro_bits:
        if _in_text_safe_zone(bx, by) or _in_center_pocket(bx, by, 88.0):
            continue
        c.fill_rect(bx, by, bw, bh, col)

    c.clear_rect(0, 0, 6, BG_H)
    c.clear_rect(BG_W - 6, 0, 6, BG_H)
    c.clear_rect(0, 0, BG_W, 88)
    c.clear_rect(0, 406, BG_W, BG_H - 406)
    return c


def build_bg_layers(root_dir: Path = ROOT_DIR) -> Dict[str, RunnerCanvas]:
    """Build all 3 static parallax BG layers and write their Pixelsmith contracts."""
    specs = [
        (
            "bg_far",
            "runner_bg_far",
            "BG_Far",
            build_bg_far(),
            "Deep low-contrast isometric virtual cyberspace horizon lattice and distant shadowed server monoliths.",
        ),
        (
            "bg_mid",
            "runner_bg_mid",
            "BG_Mid",
            build_bg_mid(),
            "Atmospheric recessed World.png-inspired lineless fractured firewall pylons framing a calm central pocket at (135, 286).",
        ),
        (
            "bg_fore",
            "runner_bg_fore",
            "BG_Fore",
            build_bg_fore(),
            "Crisp foreground lineless floating armor shards and circuit debris placed inside visible Runner band y=90..408.",
        ),
    ]
    out: Dict[str, RunnerCanvas] = {}
    for folder, slug, layer_name, canvas, notes in specs:
        asset_dir = root_dir / folder
        canvas.save_pgrid(asset_dir / "frames" / "f00.pgrid")
        canvas.save_png(asset_dir / "master_f0.png", scale=1)
        write_runner_visual_plan(
            asset_dir=asset_dir,
            slug=slug,
            width=BG_W,
            height=BG_H,
            palette_hex=WORLD_PALETTE_7,
            role="ui_parallax_background",
            layer_id=folder,
            animated=False,
            silhouette_notes=notes,
            motion_notes="Static 1-frame parallax depth layer driven smoothly at 60 FPS by Unity RectTransform parallax.",
            surface_class="metal",
        )
        write_runner_scene(
            asset_dir=asset_dir,
            slug=slug,
            width=BG_W,
            height=BG_H,
            palette_hex=WORLD_PALETTE_7,
            layer_id=folder,
            layer_name=layer_name,
            semantic_role="architecture",
            material_id=f"{folder}_mat",
            num_frames=1,
        )
        out[folder] = canvas
    return out


if __name__ == "__main__":
    build_bg_layers()
    print("Built Runner BG_Far, BG_Mid, BG_Fore successfully.")
