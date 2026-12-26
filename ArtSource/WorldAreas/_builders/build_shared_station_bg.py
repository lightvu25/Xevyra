"""Build v2 Full-Bleed wrap-X Shared Station Interior Parallax BG (World_Station_BG_Far & Mid).

Both layers are native 270x480 portrait, seamless wrap-X modulo 270px, strictly lineless,
binary alpha (0/255), locked to STATION_BG_PALETTE_7 (zero #a9b8c5 / #ffad52).
  - World_Station_BG_Far: 100% opaque dark Xevyra Station interior mega-corridor superstructure.
  - World_Station_BG_Mid: Transparent overlay with horizontal pressurized pipe manifolds, ribbed
    cable trays, vertical I-beam trusses, bolted junction boxes, and hanging conduit loops.
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Dict

import world_common as wc

S_ABYSS = wc.S_ABYSS
S_NAVY = wc.S_NAVY
S_DARK = wc.S_DARK
S_MID = wc.S_MID
S_LIGHT = wc.S_LIGHT
S_TEAL = wc.S_TEAL
S_CYAN = wc.S_CYAN


def _draw_riveted_panel(
    c: wc.WorldCanvas,
    x: int,
    y: int,
    w: int,
    h: int,
    fill_c: int,
    top_c: int,
    bot_c: int,
    rivet_c: int,
) -> None:
    c.fill_rect(x, y, w, h, fill_c)
    c.hline(x, x + w - 1, y, top_c)
    c.hline(x, x + w - 1, y + h - 1, bot_c)
    c.vline(x, y, y + h - 1, top_c)
    c.vline(x + w - 1, y, y + h - 1, bot_c)
    if w >= 10 and h >= 8:
        for rx in (x + 2, x + w - 3):
            for ry in (y + 2, y + h - 3):
                c.pset(rx, ry, rivet_c)


def _draw_vent_louver(c: wc.WorldCanvas, x: int, y: int, w: int, h: int, frame_c: int, slit_c: int, rim_c: int) -> None:
    c.fill_rect(x, y, w, h, frame_c)
    c.hline(x, x + w - 1, y, rim_c)
    for sy in range(y + 2, y + h - 1, 3):
        c.hline(x + 2, x + w - 3, sy, slit_c)
        if sy + 1 < y + h - 1:
            c.hline(x + 2, x + w - 3, sy + 1, frame_c)


def _draw_pipe_h(
    c: wc.WorldCanvas,
    x0: int,
    length: int,
    y: int,
    thickness: int,
    body_c: int,
    hi_c: int,
    sh_c: int,
    collar_step: int = 30,
    collar_phase: int = 0,
) -> None:
    """Horizontal seamless pipe with top specular highlight, dark underside, and periodic bolted collars."""
    c.fill_rect(x0, y, length, thickness, body_c)
    c.fill_rect(x0, y, length, 1, hi_c)
    if thickness >= 3:
        c.fill_rect(x0, y + thickness - 1, length, 1, sh_c)
    if thickness >= 5:
        c.fill_rect(x0, y + 1, length, 1, body_c)
        c.fill_rect(x0, y + thickness - 2, length, 1, sh_c)

    if collar_step > 0:
        for cx in range(x0 + collar_phase, x0 + length, collar_step):
            c.fill_rect(cx, y - 1, 4, thickness + 2, body_c)
            c.fill_rect(cx, y - 1, 4, 1, hi_c)
            c.fill_rect(cx, y + thickness, 4, 1, sh_c)
            c.vline(cx, y, y + thickness - 1, hi_c)
            c.vline(cx + 3, y, y + thickness - 1, sh_c)
            if thickness >= 4:
                c.pset(cx + 1, y + 1, hi_c)
                c.pset(cx + 2, y + thickness - 2, sh_c)


def _draw_pipe_v(
    c: wc.WorldCanvas,
    x: int,
    y0: int,
    height: int,
    thickness: int,
    body_c: int,
    hi_c: int,
    sh_c: int,
    collar_step: int = 28,
) -> None:
    c.fill_rect(x, y0, thickness, height, body_c)
    c.fill_rect(x, y0, 1, height, hi_c)
    if thickness >= 3:
        c.fill_rect(x + thickness - 1, y0, 1, height, sh_c)
    if collar_step > 0:
        for cy in range(y0 + 10, y0 + height - 6, collar_step):
            c.fill_rect(x - 1, cy, thickness + 2, 3, body_c)
            c.hline(x - 1, x + thickness, cy, hi_c)
            c.hline(x - 1, x + thickness, cy + 2, sh_c)


def build_station_bg_far() -> wc.WorldCanvas:
    """100% opaque full-bleed (0..480) deep Xevyra Station interior chasm & recessed bulkhead bays (wrap-X)."""
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.STATION_BG_PALETTE_7, fill=S_ABYSS, wrap_x=True)

    # 1. Subtle deep structural wall bands across full height (y=0..480)
    # Recessed back hull panels tiled cleanly on a 45px horizontal module (6 * 45 = 270px exact!)
    deck_bands = [
        (0, 74, S_NAVY, S_ABYSS),
        (74, 176, S_NAVY, S_ABYSS),
        (176, 304, S_ABYSS, S_NAVY),
        (304, 404, S_NAVY, S_ABYSS),
        (404, 480, S_ABYSS, S_NAVY),
    ]
    for y0, y1, base_c, seam_c in deck_bands:
        c.fill_rect(0, y0, wc.CANVAS_W, y1 - y0, base_c)
        # Subtle horizontal steel plate seams every 18px
        for py in range(y0 + 18, y1, 18):
            c.hline(0, wc.CANVAS_W - 1, py, seam_c)
            if py + 1 < y1:
                c.hline(0, wc.CANVAS_W - 1, py + 1, S_DARK if base_c == S_NAVY else S_NAVY)

    # 2. Recessed distant arched corridor bays (2 asymmetric mega-bays spanning 270px: x=14..128 and x=148..258)
    for bx, bw, by0, by1 in [
        (16, 108, 86, 172),
        (150, 104, 86, 172),
        (24, 96, 192, 294),
        (158, 92, 192, 294),
        (18, 104, 316, 396),
        (152, 100, 316, 396),
    ]:
        # Chamfered recessed bay shadow
        pts = [
            (bx + 10, by0),
            (bx + bw - 10, by0),
            (bx + bw, by0 + 10),
            (bx + bw, by1 - 8),
            (bx + bw - 8, by1),
            (bx + 8, by1),
            (bx, by1 - 8),
            (bx, by0 + 10),
        ]
        c.fill_poly(pts, S_ABYSS)
        # Inner depth ribs receding inside bay
        for rx in range(bx + 12, bx + bw - 10, 16):
            c.vline(rx, by0 + 6, by1 - 6, S_NAVY)
            c.vline(rx + 1, by0 + 6, by1 - 6, S_DARK if (rx % 32 == 0) else S_NAVY)
        # Inner recessed louver & distant dim teal maintenance glow strip
        mid_y = (by0 + by1) // 2
        c.fill_rect(bx + 14, mid_y - 6, bw - 28, 12, S_NAVY)
        c.hline(bx + 16, bx + bw - 17, mid_y - 5, S_DARK)
        c.hline(bx + 16, bx + bw - 17, mid_y, S_TEAL)
        # Tiny sparing distant station beacon slits (never noisy)
        for lx in range(bx + 22, bx + bw - 22, 24):
            c.fill_rect(lx, mid_y - 1, 6, 2, S_TEAL)
            c.fill_rect(lx + 1, mid_y, 3, 1, S_CYAN)

    # 3. Upper & lower deep station plenum ventilation shafts (y=8..64 and y=416..472)
    for sx in range(8, wc.CANVAS_W, 54):
        _draw_vent_louver(c, sx, 14, 38, 42, S_DARK, S_ABYSS, S_MID)
        _draw_vent_louver(c, sx + 14, 422, 34, 40, S_DARK, S_ABYSS, S_MID)
        # Subtle teal coolant gauge ticks in plenum (2px wide for clean pixel-cluster QA)
        c.fill_rect(sx + 42, 22, 4, 14, S_NAVY)
        c.fill_rect(sx + 43, 25, 2, 6, S_TEAL)
        c.fill_rect(sx + 43, 27, 2, 2, S_CYAN)

    # 4. Heavy far vertical structural bulkhead piers (3 piers at x=0, 132, 260 -> seamlessly wraps at x=0/270!)
    for px, pw in [(262, 16), (128, 16)]:
        c.fill_rect(px, 0, pw, wc.CANVAS_H, S_DARK)
        c.fill_rect(px, 0, 2, wc.CANVAS_H, S_MID)
        c.fill_rect(px + pw - 2, 0, 2, wc.CANVAS_H, S_NAVY)
        c.fill_rect(px + 5, 0, pw - 10, wc.CANVAS_H, S_NAVY)
        # Horizontal pier ribs & cross-gussets every 24px
        for py in range(8, wc.CANVAS_H, 24):
            c.fill_rect(px - 1, py, pw + 2, 5, S_DARK)
            c.hline(px - 1, px + pw, py, S_MID)
            c.hline(px - 1, px + pw, py + 4, S_NAVY)
            c.pset(px + 2, py + 2, S_MID)
            c.pset(px + pw - 3, py + 2, S_NAVY)
        # Recessed vertical coolant pipe running down center of pier
        c.vline(px + pw // 2, 0, wc.CANVAS_H - 1, S_DARK)
        for py in range(20, wc.CANVAS_H, 72):
            c.fill_rect(px + pw // 2 - 1, py, 3, 8, S_TEAL)
            c.fill_rect(px + pw // 2 - 1, py + 3, 2, 2, S_CYAN)

    # 5. Horizontal deck catwalk divider girders (y=68, 174, 298, 400) spanning seamlessly across 270px
    for gy, gh in [(66, 12), (174, 12), (298, 12), (400, 12)]:
        c.fill_rect(0, gy, wc.CANVAS_W, gh, S_DARK)
        c.hline(0, wc.CANVAS_W - 1, gy, S_MID)
        c.hline(0, wc.CANVAS_W - 1, gy + 1, S_MID)
        c.hline(0, wc.CANVAS_W - 1, gy + gh - 2, S_NAVY)
        c.hline(0, wc.CANVAS_W - 1, gy + gh - 1, S_ABYSS)
        # Truss cutouts along girder every 15px (18 * 15 = 270 exact wrap!)
        for tx in range(3, wc.CANVAS_W, 15):
            c.fill_rect(tx, gy + 3, 9, gh - 6, S_NAVY)
            c.line(tx, gy + gh - 4, tx + 8, gy + 3, S_DARK, 1)
            c.pset(tx + 11, gy + 3, S_MID)
            c.pset(tx + 11, gy + gh - 4, S_NAVY)

    # 6. Far horizontal conduit runs inside deep bays (low-contrast mechanical greebling)
    for py, th in [(112, 3), (150, 4), (218, 3), (266, 4), (342, 3), (376, 4)]:
        _draw_pipe_h(c, 0, wc.CANVAS_W, py, th, S_DARK, S_MID, S_NAVY, collar_step=45, collar_phase=(py % 15))

    # 7. Subtle surface weathering bolts & dark plate seams across recessed background
    for py in range(10, wc.CANVAS_H - 10, 36):
        for px in range(12, wc.CANVAS_W, 30):
            if c.pget(px, py) == S_NAVY:
                c.fill_rect(px, py, 2, 2, S_DARK)

    return c


def build_station_bg_mid() -> wc.WorldCanvas:
    """Transparent wrap-X mid-depth pressurized pipe manifolds, I-beam trusses & bolted cable trays."""
    c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.STATION_BG_PALETTE_7, fill=-1, wrap_x=True)

    # CRITICAL LINELESS RULE: exterior shaded silhouettes use S_DARK (#253449), NEVER S_ABYSS/S_NAVY!
    # Reserve S_NAVY strictly for deep recessed internal screw/vent cavities.

    # 1. Heavy vertical mid-depth I-beam truss columns (recessed contrast so framed Area cards pop!)
    for cx, cw in [(22, 16), (160, 14)]:
        c.fill_rect(cx, 0, 4, wc.CANVAS_H, S_DARK)
        c.vline(cx, 0, wc.CANVAS_H - 1, S_MID)
        c.fill_rect(cx + cw - 4, 0, 4, wc.CANVAS_H, S_DARK)
        c.vline(cx + cw - 4, 0, wc.CANVAS_H - 1, S_MID)

        step = 24
        for y in range(0, wc.CANVAS_H, step):
            c.fill_rect(cx + 3, y, cw - 6, 4, S_DARK)
            c.hline(cx + 3, cx + cw - 4, y, S_MID)
            c.hline(cx + 3, cx + cw - 4, y + 3, S_DARK)
            c.pset(cx + 2, y + 1, S_LIGHT)
            c.pset(cx + cw - 2, y + 1, S_MID)
            c.line(cx + 4, y + 4, cx + cw - 5, y + step - 1, S_DARK, 2)
            c.line(cx + 4, y + 4, cx + cw - 5, y + step - 1, S_MID, 1)
            c.line(cx + cw - 5, y + 4, cx + 4, y + step - 1, S_DARK, 2)

        for jy in (98, 224, 344):
            _draw_riveted_panel(c, cx - 3, jy, cw + 6, 22, S_DARK, S_MID, S_DARK, S_LIGHT)
            c.fill_rect(cx + 1, jy + 5, cw - 2, 10, S_NAVY)
            c.fill_rect(cx + 3, jy + 8, cw - 6, 3, S_TEAL)
            c.fill_rect(cx + 4, jy + 9, 3, 1, S_CYAN)

    # 2. Horizontal pressurized pipe manifold bundles (subtle low-mid contrast behind Area cards!)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 38, 6, S_DARK, S_MID, S_DARK, collar_step=45, collar_phase=8)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 47, 4, S_DARK, S_MID, S_DARK, collar_step=45, collar_phase=24)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 126, 5, S_DARK, S_MID, S_DARK, collar_step=54, collar_phase=12)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 134, 3, S_DARK, S_MID, S_DARK, collar_step=54, collar_phase=38)

    c.fill_rect(0, 246, wc.CANVAS_W, 10, S_DARK)
    c.hline(0, wc.CANVAS_W - 1, 246, S_MID)
    c.hline(0, wc.CANVAS_W - 1, 247, S_MID)
    c.hline(0, wc.CANVAS_W - 1, 255, S_DARK)
    for tx in range(0, wc.CANVAS_W, 15):
        c.fill_rect(tx + 2, 249, 10, 4, S_MID)
        c.hline(tx + 2, tx + 11, 249, S_LIGHT)
        c.fill_rect(tx + 12, 248, 2, 6, S_DARK)

    _draw_pipe_h(c, 0, wc.CANVAS_W, 362, 6, S_DARK, S_MID, S_DARK, collar_step=45, collar_phase=18)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 371, 4, S_DARK, S_MID, S_DARK, collar_step=45, collar_phase=6)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 438, 5, S_DARK, S_MID, S_DARK, collar_step=54, collar_phase=20)
    _draw_pipe_h(c, 0, wc.CANVAS_W, 446, 3, S_DARK, S_MID, S_DARK, collar_step=54, collar_phase=42)

    for vx, vy0, vh in [
        (88, 38, 92),
        (94, 47, 88),
        (216, 126, 124),
        (222, 134, 118),
        (106, 248, 118),
        (236, 362, 82),
    ]:
        _draw_pipe_v(c, vx, vy0, vh, 4, S_DARK, S_MID, S_DARK, collar_step=30)
        my = vy0 + vh // 2
        c.fill_rect(vx - 3, my - 4, 10, 9, S_DARK)
        c.hline(vx - 3, vx + 6, my - 4, S_MID)
        c.hline(vx - 3, vx + 6, my + 4, S_DARK)
        c.fill_rect(vx, my - 2, 4, 5, S_MID)
        c.pset(vx + 1, my, S_TEAL)

    # 4. Hanging catenary cable loops draped cleanly across bays (wrapping seamlessly across x=0/270!)
    catenaries = [
        (36, 44, 160, 44, 18, S_DARK, 2, S_MID),
        (172, 46, 294, 46, 22, S_DARK, 2, S_MID),  # wraps across x=270 -> x=24!
        (36, 132, 160, 132, 15, S_DARK, 2, S_MID),
        (172, 254, 294, 254, 19, S_DARK, 2, S_MID),  # wraps across x=270!
        (36, 368, 160, 368, 16, S_DARK, 2, S_MID),
    ]
    for x0, y0, x1, y1, sag, col, th, hi in catenaries:
        c.draw_catenary(x0, y0, x1, y1, sag, col, thickness=th, highlight_color=hi)

    # 5. Bolted structural corner gusset brackets connecting columns to horizontal manifolds
    for cx, cw in [(22, 16), (160, 14)]:
        for my in (38, 126, 246, 362):
            c.fill_poly([(cx - 10, my), (cx, my), (cx, my + 12)], S_MID)
            c.line(cx - 10, my, cx, my, S_LIGHT, 1)
            c.fill_poly([(cx + cw, my), (cx + cw + 10, my), (cx + cw, my + 12)], S_DARK)
            c.line(cx + cw, my, cx + cw + 10, my, S_MID, 1)

    return c


def build_shared_station_bg_assets(out_root: Path = wc.ROOT_DIR / "shared_station_bg") -> Dict[str, Path]:
    """Generate Pixelsmith scene.json, visual_plan.json, and f00.pgrid for World_Station_BG_{Far,Mid}."""
    specs = [
        (
            "station_bg_far",
            "World_Station_BG_Far",
            "bg_far",
            "World Station BG Far",
            build_station_bg_far,
            "Full-bleed 100% opaque deep interior Xevyra Station bulkhead bays, recessed deck girders, and distant teal status slits (wrap-X)",
        ),
        (
            "station_bg_mid",
            "World_Station_BG_Mid",
            "bg_mid",
            "World Station BG Mid",
            build_station_bg_mid,
            "Full-bleed transparent mid-depth pressurized pipe manifolds, I-beam trusses, bolted cable trays, and draped cables (wrap-X)",
        ),
    ]
    dirs: Dict[str, Path] = {}
    for folder, slug, layer_id, layer_name, builder, notes in specs:
        asset_dir = out_root / folder
        canvas = builder()
        canvas.save_pgrid(asset_dir / "frames" / "f00.pgrid")
        canvas.save_png(asset_dir / "master_f0.png", scale=1)
        wc.write_world_visual_plan(
            asset_dir=asset_dir,
            slug=slug,
            palette_hex=wc.STATION_BG_PALETTE_7,
            role="world_station_parallax_bg",
            layer_id=layer_id,
            animated=False,
            silhouette_notes=notes,
            motion_notes="Static full-bleed wrap-X interior station layer driven by Unity horizontal scroll parallax",
            surface_class="metal",
            wrap_x=True,
        )
        wc.write_world_scene(
            asset_dir=asset_dir,
            slug=slug,
            palette_hex=wc.STATION_BG_PALETTE_7,
            layer_id=layer_id,
            layer_name=layer_name,
            semantic_role="background",
            material_id=f"{layer_id}_mat",
            num_frames=1,
        )
        dirs[folder] = asset_dir
    return dirs


if __name__ == "__main__":
    built = build_shared_station_bg_assets()
    for k, d in built.items():
        print(f"Built {k}: {d}")
