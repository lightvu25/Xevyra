"""Shared Pixelsmith authoring core for Xevyra itch.io marketing assets (32px PPU edition).

Canonical locked Xevyra palette (10 GDD colors + sparing #dce6ee core/title specular):
  0  #080c14  C_VOID         Void Black (deep cavities, interior orb core, NEVER outer outline)
  1  #111b2b  C_NAVY         Deep Navy (station shadows, itch.io BG 2 match)
  2  #253449  C_DARK_STEEL   Dark Steel (shaded bulkhead plating)
  3  #3c536b  C_STEEL        Steel Blue (primary lit bulkheads, bottom metallic bevel)
  4  #71869a  C_LIGHT_STEEL  Light Steel (lit bevel edges, structural trim)
  5  #a9b8c5  C_COLD_GRAY    Cold Gray (metallic wordmark body, bright specular ridges)
  6  #174d59  C_DEEP_TEAL    Deep Teal (cyan falloff, plasma wake, nebula depth)
  7  #42c6d9  C_CYAN         Cyan (Subject G-0 corona, hollow square core, cyber energy)
  8  #c77b3e  C_AMBER        Muted Amber (industrial caution ticks, laser warm edge)
  9  #ffad52  C_ORANGE       Hot Orange (laser cleave, sparks, glitch warm accent)
  10 #dce6ee  C_ICE          Ice Specular (sparing title top-bevel & 1px core/star apex)

Exact shared 5x integer Nearest-Neighbor scale matching Unity 32px PPU:
  - Cover:  126x100 native (exact 32x32 Subject G-0 + 32px maze walls) -> 5x -> 630x500
  - Banner: 192x40  native (cyber-tech-glitch-space XEVYRA wordmark)   -> 5x -> 960x200
"""
from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

import numpy as np
from PIL import Image, ImageDraw

from pixelsmith.grid import Grid, TRANSPARENT
from pixelsmith.palette import parse_hex

ROOT_DIR = Path(__file__).resolve().parents[1]
REPO_DIR = ROOT_DIR.parents[1]
EXPORT_DIR = REPO_DIR / "Build" / "Itch" / "Marketing"

XEVYRA_PALETTE_11: Tuple[str, ...] = (
    "#080c14",  # 0  C_VOID
    "#111b2b",  # 1  C_NAVY
    "#253449",  # 2  C_DARK_STEEL
    "#3c536b",  # 3  C_STEEL
    "#71869a",  # 4  C_LIGHT_STEEL
    "#a9b8c5",  # 5  C_COLD_GRAY
    "#174d59",  # 6  C_DEEP_TEAL
    "#42c6d9",  # 7  C_CYAN
    "#c77b3e",  # 8  C_AMBER
    "#ffad52",  # 9  C_ORANGE
    "#dce6ee",  # 10 C_ICE
)

C_VOID = 0
C_NAVY = 1
C_DARK_STEEL = 2
C_STEEL = 3
C_LIGHT_STEEL = 4
C_COLD_GRAY = 5
C_DEEP_TEAL = 6
C_CYAN = 7
C_AMBER = 8
C_ORANGE = 9
C_ICE = 10

ITCH_BG2_RGB: Tuple[int, int, int] = (17, 27, 43)  # #111B2B

# Shared exact 5x integer upscale for uniform chunky 32px-PPU pixel density across itch.io
COVER_W, COVER_H = 126, 100
COVER_SCALE = 5  # 126*5 = 630, 100*5 = 500
COVER_FRAMES = 8
COVER_DURATION_MS = 80  # 12.5 FPS exact GIF centiseconds, 640ms silky endless-slide loop

BANNER_W, BANNER_H = 192, 40
BANNER_SCALE = 5  # 192*5 = 960, 40*5 = 200
BANNER_FRAMES = 12
BANNER_DURATION_MS = 100  # 10.0 FPS, 1200ms seamless cyber-glitch-space loop


class PixelCanvas:
    """Strictly lineless, binary-alpha indexed pixel canvas emitting `.pgrid` files."""

    def __init__(
        self,
        width: int,
        height: int,
        palette_hex: Sequence[str] = XEVYRA_PALETTE_11,
        fill: int = TRANSPARENT,
    ) -> None:
        self.width = int(width)
        self.height = int(height)
        self.palette_hex = [h.lower() for h in palette_hex]
        self.palette_rgb = [parse_hex(h) for h in self.palette_hex]
        self.data = np.full((self.height, self.width), int(fill), dtype=np.int16)

    def copy(self) -> "PixelCanvas":
        c = PixelCanvas(self.width, self.height, self.palette_hex)
        c.data = self.data.copy()
        return c

    def pset(self, x: int, y: int, color: int) -> None:
        xi, yi = int(x), int(y)
        if 0 <= xi < self.width and 0 <= yi < self.height:
            self.data[yi, xi] = int(color)

    def pget(self, x: int, y: int) -> int:
        xi, yi = int(x), int(y)
        if 0 <= xi < self.width and 0 <= yi < self.height:
            return int(self.data[yi, xi])
        return TRANSPARENT

    def fill_rect(self, x: int, y: int, w: int, h: int, color: int) -> None:
        x0 = max(0, int(x))
        y0 = max(0, int(y))
        x1 = min(self.width, int(x + w))
        y1 = min(self.height, int(y + h))
        if x1 > x0 and y1 > y0:
            self.data[y0:y1, x0:x1] = int(color)

    def clear_rect(self, x: int, y: int, w: int, h: int) -> None:
        self.fill_rect(x, y, w, h, TRANSPARENT)

    def hline(self, x0: int, x1: int, y: int, color: int) -> None:
        x0, x1 = int(x0), int(x1)
        if x0 > x1:
            x0, x1 = x1, x0
        self.fill_rect(x0, int(y), x1 - x0 + 1, 1, color)

    def vline(self, x: int, y0: int, y1: int, color: int) -> None:
        y0, y1 = int(y0), int(y1)
        if y0 > y1:
            y0, y1 = y1, y0
        self.fill_rect(int(x), y0, 1, y1 - y0 + 1, color)

    def fill_chamfer_rect(
        self,
        x: int,
        y: int,
        w: int,
        h: int,
        chamfer: int,
        color: int,
        corners: Tuple[bool, bool, bool, bool] = (True, True, True, True),
    ) -> None:
        tl, tr, br, bl = corners
        c = max(0, int(chamfer))
        xi, yi, wi, hi = int(x), int(y), int(w), int(h)
        for dy in range(hi):
            left_cut = 0
            right_cut = 0
            if tl and dy < c:
                left_cut = max(left_cut, c - dy)
            if bl and dy >= hi - c:
                left_cut = max(left_cut, c - (hi - 1 - dy))
            if tr and dy < c:
                right_cut = max(right_cut, c - dy)
            if br and dy >= hi - c:
                right_cut = max(right_cut, c - (hi - 1 - dy))
            rx0 = xi + left_cut
            rx1 = xi + wi - right_cut
            if rx1 > rx0:
                self.fill_rect(rx0, yi + dy, rx1 - rx0, 1, color)

    def draw_bevel_plate(
        self,
        x: int,
        y: int,
        w: int,
        h: int,
        face_c: int,
        hi_c: int,
        sh_c: int,
        chamfer: int = 1,
        corners: Tuple[bool, bool, bool, bool] = (True, True, True, True),
    ) -> None:
        self.fill_chamfer_rect(x, y, w, h, chamfer, face_c, corners=corners)
        tl, tr, br, bl = corners
        c = max(0, int(chamfer))
        tx0 = x + (c if tl else 0)
        tx1 = x + w - 1 - (c if tr else 0)
        if tx1 >= tx0:
            self.hline(tx0, tx1, y, hi_c)
        ly0 = y + (c if tl else 0)
        ly1 = y + h - 1 - (c if bl else 0)
        if ly1 >= ly0:
            self.vline(x, ly0, ly1, hi_c)
        bx0 = x + (c if bl else 0)
        bx1 = x + w - 1 - (c if br else 0)
        if bx1 >= bx0:
            self.hline(bx0, bx1, y + h - 1, sh_c)
        ry0 = y + (c if tr else 0)
        ry1 = y + h - 1 - (c if br else 0)
        if ry1 >= ry0:
            self.vline(x + w - 1, ry0, ry1, sh_c)

    def line(self, x0: float, y0: float, x1: float, y1: float, color: int, thickness: int = 1) -> None:
        xi0, yi0 = int(round(x0)), int(round(y0))
        xi1, yi1 = int(round(x1)), int(round(y1))
        dx = abs(xi1 - xi0)
        dy = -abs(yi1 - yi0)
        sx = 1 if xi0 < xi1 else -1
        sy = 1 if yi0 < yi1 else -1
        err = dx + dy
        half = thickness // 2
        while True:
            if thickness <= 1:
                self.pset(xi0, yi0, color)
            else:
                self.fill_rect(xi0 - half, yi0 - half, thickness, thickness, color)
            if xi0 == xi1 and yi0 == yi1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                xi0 += sx
            if e2 <= dx:
                err += dx
                yi0 += sy

    def fill_poly(self, pts: Sequence[Tuple[float, float]], color: int) -> None:
        if len(pts) < 3:
            return
        ys = [p[1] for p in pts]
        min_y = max(0, int(math.floor(min(ys))))
        max_y = min(self.height - 1, int(math.ceil(max(ys))))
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
                xb = min(self.width - 1, int(math.floor(xs[i + 1] - 0.5)))
                if xb >= xa:
                    self.data[y, xa : xb + 1] = int(color)

    def blit(self, other: "PixelCanvas", ox: int = 0, oy: int = 0) -> None:
        x0 = max(0, -ox)
        y0 = max(0, -oy)
        x1 = min(other.width, self.width - ox)
        y1 = min(other.height, self.height - oy)
        if x1 <= x0 or y1 <= y0:
            return
        src = other.data[y0:y1, x0:x1]
        dst = self.data[y0 + oy : y1 + oy, x0 + ox : x1 + ox]
        mask = src >= 0
        dst[mask] = src[mask]

    def blit_wrap_x(self, tile: "PixelCanvas", scroll_x: int, oy: int = 0) -> None:
        """Tile a horizontally seamless strip across the full width of this canvas with integer scroll_x."""
        tw = tile.width
        th = tile.height
        sx = int(scroll_x) % tw
        for y in range(th):
            dy = oy + y
            if dy < 0 or dy >= self.height:
                continue
            row = tile.data[y]
            for x in range(self.width):
                px = row[(x + sx) % tw]
                if px >= 0:
                    self.data[dy, x] = px

    def to_grid(self) -> Grid:
        return Grid(self.data.copy(), list(self.palette_rgb))

    def save_pgrid(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(self.to_grid().to_text(), encoding="utf-8")

    def save_png(self, path: Path, scale: int = 1) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        self.to_grid().to_image(scale=scale).save(path)


def write_json(path: Path, payload: Dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")


# =============================================================================
# AUTHENTIC 32x32 SUBJECT G-0 SPRITE (True 1:1 Scale from Assets/Sprites/Entities/Ex01.png Frame 1!)
# =============================================================================

# Canonical 32x32 sliding sprite directly derived from Ex01.png Frame 1 (moving-right pose):
#   '.' = transparent
#   '0' = C_VOID (#080C14, dark bio-orb interior)
#   '1' = C_NAVY (#111B2B, deep orb inner shading)
#   '6' = C_DEEP_TEAL (#174D59, trailing outer plasma falloff)
#   '7' = C_CYAN (#42C6D9, primary bio-corona & 7x7 hollow square cyber-core)
#   'a' = C_ICE (#DCE6EE, crisp leading prow & top-left square core specular)
EX01_SLIDE_BASE_32: List[str] = [
    "................................",
    "................................",
    "................................",
    "...........6677.................",
    "............67777...............",
    "......66..6777777776............",
    "....67777777777007777...........",
    "......6777770700000707a.........",
    ".....677776707000070007a........",
    "...677777670000000000777a.......",
    "......6777770000000000077a......",
    "....6777770000000aaaaa007a......",
    "......6777700000a000007007a.....",
    "......6770000000a0000070707.....",
    ".....67777700000a0000070007a....",
    "...6777770000000a0000070077a....",
    "......677770000070000070000a....",
    ".....6767070700007777700077a....",
    ".......670000000000000000777....",
    "....677777770000000000000776....",
    ".....6777770000000000077007.....",
    "...67777777777000000000777......",
    "....6777777770000000007076......",
    "....677777777777000777776.......",
    ".......6..67767777000776........",
    "...........6777777776...........",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
    "................................",
]

_EX01_CHAR_MAP = {
    "0": C_VOID,
    "1": C_NAVY,
    "6": C_DEEP_TEAL,
    "7": C_CYAN,
    "a": C_ICE,
}


def draw_ex01_sliding_32x32(canvas: PixelCanvas, ox: int, oy: int, fi: int, num_frames: int = COVER_FRAMES) -> None:
    """Blit the authentic 32x32 Ex01 sliding Subject G-0 with animated rippling tail & core pulse."""
    # Draw base 32x32 Ex01 sprite faithfully
    for y, row in enumerate(EX01_SLIDE_BASE_32):
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            col = _EX01_CHAR_MAP[ch]
            # Subtle organic ripple on trailing flame tips (x <= 9) so flames dance seamlessly!
            if x <= 9:
                wave = int(round(math.sin((2.0 * math.pi * fi / num_frames) + y * 0.65)))
                nx = x + (wave if x <= 7 else 0)
                if 0 <= nx <= 10:
                    canvas.pset(ox + nx, oy + y, col)
                continue
            canvas.pset(ox + x, oy + y, col)

    # Animate inner cyber-core pulse inside the exact 7x7 hollow square (rows 11..17, cols 16..22 -> center 19,14)
    cx, cy = ox + 19, oy + 14
    pulse = [1, 2, 2, 1, 0, 1, 2, 1][fi % 8]
    if pulse == 2:
        canvas.fill_rect(cx - 1, cy - 1, 3, 3, C_DEEP_TEAL)
        canvas.pset(cx, cy, C_ICE)
    elif pulse == 1:
        canvas.pset(cx, cy, C_CYAN)
    else:
        canvas.pset(cx, cy, C_DEEP_TEAL)

    # Delicate curved kinetic air-compression bow-wave 2px ahead of Ex01's round nose (never flattens prow!)
    if fi % 2 == 0:
        canvas.pset(ox + 28, oy + 10, C_DEEP_TEAL)
        canvas.pset(ox + 29, oy + 11, C_CYAN)
        canvas.vline(ox + 29, oy + 12, oy + 15, C_ICE)
        canvas.pset(ox + 29, oy + 16, C_CYAN)
        canvas.pset(ox + 28, oy + 17, C_DEEP_TEAL)
    else:
        canvas.pset(ox + 28, oy + 11, C_DEEP_TEAL)
        canvas.vline(ox + 29, oy + 12, oy + 15, C_CYAN)
        canvas.pset(ox + 29, oy + 13, C_ICE)
        canvas.pset(ox + 28, oy + 16, C_DEEP_TEAL)


# =============================================================================
# REVIEW BOARD & COMPOSITING HELPERS
# =============================================================================

def scale_nn(img: Image.Image, factor: int) -> Image.Image:
    if factor == 1:
        return img.convert("RGBA")
    return img.convert("RGBA").resize((img.width * factor, img.height * factor), Image.Resampling.NEAREST)


def checkerboard(size: Tuple[int, int], cell: int = 10) -> Image.Image:
    w, h = size
    yy, xx = np.indices((h, w))
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    even = ((xx // cell) + (yy // cell)) % 2 == 0
    arr[even] = (22, 28, 38, 255)
    arr[~even] = (32, 40, 54, 255)
    return Image.fromarray(arr, "RGBA")


def composite_on_color(img: Image.Image, rgb: Tuple[int, int, int]) -> Image.Image:
    bg = Image.new("RGBA", img.size, (*rgb, 255))
    return Image.alpha_composite(bg, img.convert("RGBA"))


def render_master_review_board(
    cover_1x: Image.Image,
    banner_1x: Image.Image,
    out_dir: Path,
) -> Dict[str, Path]:
    """Export 1x native, 5x final, #111B2B navy preview, and unified Master Frame 0 board."""
    out_dir.mkdir(parents=True, exist_ok=True)
    paths: Dict[str, Path] = {}

    cover_5x = scale_nn(cover_1x, COVER_SCALE)
    banner_5x = scale_nn(banner_1x, BANNER_SCALE)
    banner_5x_navy = composite_on_color(banner_5x, ITCH_BG2_RGB)
    banner_5x_cb = Image.alpha_composite(checkerboard(banner_5x.size, cell=10), banner_5x)

    p_c1 = out_dir / "cover_f0_1x.png"
    p_c5 = out_dir / "cover_f0_5x_630x500.png"
    p_b1 = out_dir / "banner_f0_1x.png"
    p_b5 = out_dir / "banner_f0_5x_960x200_transparent.png"
    p_bn = out_dir / "banner_f0_5x_960x200_on_navy.png"

    cover_1x.save(p_c1)
    cover_5x.save(p_c5)
    banner_1x.save(p_b1)
    banner_5x.save(p_b5)
    banner_5x_navy.save(p_bn)

    paths.update({
        "cover_1x": p_c1,
        "cover_5x": p_c5,
        "banner_1x": p_b1,
        "banner_5x": p_b5,
        "banner_5x_navy": p_bn,
    })

    pad = 20
    lbl_h = 22
    board_w = 960 + pad * 2
    row1_h = 500 + lbl_h
    row2_h = 200 + lbl_h
    row3_h = 200 + lbl_h
    board_h = pad * 4 + row1_h + row2_h + row3_h

    board = Image.new("RGBA", (board_w, board_h), (8, 12, 20, 255))
    d = ImageDraw.Draw(board)

    # Row 1: Cover 5x (630x500) + 1x native (126x100) + 2x (252x200) + itch thumb (189x150)
    d.text((pad, pad), "COVER MASTER F0 - 5x EXPORT (630x500, 126x100 NATIVE, 32x32 EX01)", fill=(220, 230, 238, 255))
    board.paste(cover_5x, (pad, pad + lbl_h))

    rx = pad + 630 + 20
    d.text((rx, pad), "COVER 1x NATIVE (126x100)", fill=(169, 184, 197, 255))
    board.paste(cover_1x, (rx, pad + lbl_h))

    y_mid = pad + lbl_h + 100 + 24
    d.text((rx, y_mid), "COVER 2x (252x200)", fill=(169, 184, 197, 255))
    board.paste(scale_nn(cover_1x, 2), (rx, y_mid + lbl_h))

    y_bot = y_mid + lbl_h + 200 + 22
    d.text((rx, y_bot), "ITCH BROWSE THUMB (~30%)", fill=(66, 198, 217, 255))
    board.paste(cover_5x.resize((189, 150), Image.Resampling.NEAREST), (rx, y_bot + lbl_h))

    # Row 2: Banner 5x (960x200) over itch.io BG 2 (#111B2B)
    r2_y = pad * 2 + row1_h
    d.text((pad, r2_y), "BANNER MASTER F0 - 5x EXPORT (960x200, 192x40 NATIVE) OVER ITCH.IO BG 2 (#111B2B)", fill=(66, 198, 217, 255))
    board.paste(banner_5x_navy, (pad, r2_y + lbl_h))

    # Row 3: Banner 5x on transparency checkerboard + 1x native inset + >=60px margin markers
    r3_y = pad * 3 + row1_h + row2_h
    d.text((pad, r3_y), "BANNER MASTER F0 - TRANSPARENCY & >=60px SAFE MARGIN CHECK (AMBER LINES = 60px)", fill=(255, 173, 82, 255))
    cb_marked = banner_5x_cb.copy()
    dm = ImageDraw.Draw(cb_marked)
    dm.line([(60, 0), (60, 199)], fill=(199, 123, 62, 210), width=1)
    dm.line([(900, 0), (900, 199)], fill=(199, 123, 62, 210), width=1)
    board.paste(cb_marked, (pad, r3_y + lbl_h))

    p_board = out_dir / "master_review_board.png"
    board.save(p_board)
    paths["board"] = p_board
    return paths
