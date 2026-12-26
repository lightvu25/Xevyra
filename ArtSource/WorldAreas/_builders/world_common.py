"""Reusable Pixelsmith 1.5.1 authoring core for Puzzle 2D World Map Areas v2 (M1..M4).

Features:
  - Locked 7-color palettes per suite strictly drawn from docs/GDD_DES.md
  - Strictly lineless WorldCanvas (no add_outline method) with binary alpha (0/255)
  - Optional wrap_x=True modulo-width horizontal seamless wrapping for WorldScrollView parallax
  - Exact chamfered viewport octagon geometry (perpendicular inset ceil(d * sqrt(2))) guaranteeing
    maskless +-6px 2D parallax occlusion behind ForeArch (>= 14px uniform bezel)
  - Pure-numpy perceptual CIE-Lab Selective-Hybrid BackWall quantizer + orphan-speckle cleaner
  - Exact 1080x1920 parity compositing over live MainMenuScreen #212938 + Viewport RectMask2D
    supporting both 3.0x (810x1440) and 3.125x (843.75x1500) WorldPrefab scales
"""
from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from pixelsmith.grid import Grid, TRANSPARENT
from pixelsmith.palette import parse_hex

ROOT_DIR = Path(__file__).resolve().parents[1]
REPO_DIR = ROOT_DIR.parents[1]
UNITY_WORLD_DIR = REPO_DIR / "Assets" / "Sprites" / "UI" / "World"
ORIGINAL_WORLD_PNG = REPO_DIR / "Assets" / "Sprites" / "UI" / "Element" / "Background" / "World.png"

# Locked exact 7-color palettes (all strict subsets of docs/GDD_DES.md 10 canonical hexes)
STATION_BG_PALETTE_7: Tuple[str, ...] = (
    "#080c14",  # 0: S_ABYSS - Deepest interior corridor shadow (interior cavities only, NEVER outer outline)
    "#111b2b",  # 1: S_NAVY  - Deep shadowed station hull wall backing
    "#253449",  # 2: S_DARK  - Dark structural steel bulkhead / shaded truss
    "#3c536b",  # 3: S_MID   - Mid-tone station girders, conduits & deck plates
    "#71869a",  # 4: S_LIGHT - Thin top-lit bevel highlights & rivets
    "#174d59",  # 5: S_TEAL  - Distant recessed maintenance light wash
    "#42c6d9",  # 6: S_CYAN  - Sparing distant station corridor indicator slits
)

LAB_PALETTE_7: Tuple[str, ...] = (
    "#111b2b",  # 0: C_VOID   - Deep recessed interior chamber cavities (NEVER outer outline)
    "#253449",  # 1: C_DARK   - Shaded structural steel walls, catwalk floor & armor undersides
    "#3c536b",  # 2: C_MID    - Main weathered laboratory steel panels & conduits
    "#71869a",  # 3: C_LIGHT  - Top-lit armor bevels, pipes & metallic trims
    "#a9b8c5",  # 4: C_SILVER - Crisp corner specular glints, glass streaks & packet heads
    "#42c6d9",  # 5: C_CYAN   - Stasis chamber core, telemetry screens & laser scan sweeps
    "#c77b3e",  # 6: C_AMBER  - Industrial hazard chevrons, clamps & sensor LEDs
)

# Reserved M2-M4 Area palettes (strict 7-color subsets of GDD_DES.md)
REACTOR_PALETTE_7: Tuple[str, ...] = (
    "#111b2b", "#253449", "#3c536b", "#71869a", "#a9b8c5", "#c77b3e", "#ffad52",
)
NEXUS_PALETTE_7: Tuple[str, ...] = (
    "#111b2b", "#253449", "#3c536b", "#a9b8c5", "#174d59", "#42c6d9", "#ffad52",
)
BREACH_PALETTE_7: Tuple[str, ...] = (
    "#080c14", "#253449", "#3c536b", "#71869a", "#a9b8c5", "#42c6d9", "#ffad52",
)

# Station BG indices
S_ABYSS, S_NAVY, S_DARK, S_MID, S_LIGHT, S_TEAL, S_CYAN = 0, 1, 2, 3, 4, 5, 6
# Lab indices
C_VOID, C_DARK, C_MID, C_LIGHT, C_SILVER, C_CYAN, C_AMBER = 0, 1, 2, 3, 4, 5, 6
# Reactor indices (exact REACTOR_PALETTE_7: zero cyan)
R_VOID, R_DARK, R_MID, R_LIGHT, R_SILVER, R_AMBER, R_GOLD = 0, 1, 2, 3, 4, 5, 6
# Nexus indices (exact NEXUS_PALETTE_7: deep teal + cyan + gold)
N_VOID, N_DARK, N_MID, N_SILVER, N_TEAL, N_CYAN, N_GOLD = 0, 1, 2, 3, 4, 5, 6
# Breach indices (exact BREACH_PALETTE_7: pitch-black abyss #080c14 + cyan + gold)
B_ABYSS, B_DARK, B_MID, B_LIGHT, B_SILVER, B_CYAN, B_GOLD = 0, 1, 2, 3, 4, 5, 6

# Exact verified dimensions & MainMenu.unity / WorldPrefab.prefab dual-scale safe zones
CANVAS_W, CANVAS_H = 270, 480
NUM_FRAMES = 8
FRAME_DURATION_MS = 125  # 8 FPS seamless loop
MENU_BG_RGB: Tuple[int, int, int] = (33, 41, 56)  # Live MainMenuScreen solid #212938

# WorldScrollView/Viewport visible vertical band on 1080x1920 screen (top-down y: 360..1632)
VIEWPORT_MASK_Y0_1080, VIEWPORT_MASK_Y1_1080 = 360, 1632
MAP_PANEL_CENTER_X, MAP_PANEL_CENTER_Y = 540, 996

# Dual-scale safe Per-Area Chamfered Viewport Envelope (safe at BOTH 810x1440 3x AND 843.75x1500 3.125x)
VIEWPORT_OUTER: Tuple[int, int, int, int] = (12, 40, 257, 438)  # (x0, y0, x1, y1) inclusive -> 246x399
VIEWPORT_CHAMFER = 24
BEZEL_THICKNESS = 14
PARALLAX_BLEED = 7

# Expanded Dual-Scale Unlocked/Locked Area Label Safe Zone (union of 3.0x and 3.125x footprints)
LABEL_BAND_X0, LABEL_BAND_X1 = 56, 214
LABEL_BAND_Y0, LABEL_BAND_Y1 = 336, 407
LOCK_BOX: Tuple[int, int, int, int] = (121, 224, 149, 256)  # (x0, y0, x1, y1) around (135, 240)


def make_chamfered_mask(
    inset: int = 0,
    width: int = CANVAS_W,
    height: int = CANVAS_H,
) -> np.ndarray:
    """Return boolean (height, width) mask of the chamfered Area viewport inset perpendicularly by `inset` px.

    Using perpendicular diagonal offset ceil(inset * sqrt(2)) guarantees uniform bezel thickness
    across all four 45-degree corners as well as horizontal and vertical edges.
    """
    x0, y0, x1, y1 = VIEWPORT_OUTER
    d = int(inset)
    diag_shift = int(math.ceil(d * math.sqrt(2.0))) if d > 0 else 0
    c_eff = VIEWPORT_CHAMFER + diag_shift

    yy, xx = np.indices((height, width))
    mask = (
        (xx >= x0 + d)
        & (xx <= x1 - d)
        & (yy >= y0 + d)
        & (yy <= y1 - d)
        & ((xx - x0) + (yy - y0) >= c_eff)
        & ((x1 - xx) + (yy - y0) >= c_eff)
        & ((xx - x0) + (y1 - yy) >= c_eff)
        & ((x1 - xx) + (y1 - yy) >= c_eff)
    )
    return mask


class WorldCanvas:
    """Strictly lineless, binary-alpha indexed pixel canvas with optional wrap_x=True horizontal tiling.

    Intentionally omits any outer `add_outline` helper so lineless discipline is structurally enforced.
    """

    def __init__(
        self,
        width: int,
        height: int,
        palette_hex: Sequence[str],
        fill: int = TRANSPARENT,
        wrap_x: bool = False,
    ) -> None:
        self.width = int(width)
        self.height = int(height)
        self.wrap_x = bool(wrap_x)
        self.palette_hex = [h.lower() for h in palette_hex]
        if not self.palette_hex or len(self.palette_hex) > 16:
            raise ValueError(f"Palette length must be 1..16, got {len(self.palette_hex)}")
        self.palette_rgb = [parse_hex(h) for h in self.palette_hex]
        self.data = np.full((self.height, self.width), int(fill), dtype=np.int16)

    def copy(self) -> "WorldCanvas":
        c = WorldCanvas(self.width, self.height, self.palette_hex, wrap_x=self.wrap_x)
        c.data = self.data.copy()
        return c

    def _norm_x(self, x: int) -> Optional[int]:
        xi = int(x)
        if self.wrap_x:
            return xi % self.width
        return xi if 0 <= xi < self.width else None

    def pset(self, x: int, y: int, color: int) -> None:
        yi = int(y)
        if yi < 0 or yi >= self.height:
            return
        xi = self._norm_x(x)
        if xi is not None:
            self.data[yi, xi] = int(color)

    def pget(self, x: int, y: int) -> int:
        yi = int(y)
        if yi < 0 or yi >= self.height:
            return TRANSPARENT
        xi = self._norm_x(x)
        if xi is None:
            return TRANSPARENT
        return int(self.data[yi, xi])

    def apply_mask(self, keep_mask: np.ndarray) -> None:
        """Clear all pixels where keep_mask is False."""
        self.data[~keep_mask] = TRANSPARENT

    def clear_rect(self, x: int, y: int, w: int, h: int) -> None:
        self.fill_rect(x, y, w, h, TRANSPARENT)

    def fill_rect(self, x: int, y: int, w: int, h: int, color: int) -> None:
        wi, hi = int(w), int(h)
        if wi <= 0 or hi <= 0:
            return
        y0 = max(0, int(y))
        y1 = min(self.height, int(y) + hi)
        if y1 <= y0:
            return
        xi = int(x)
        if not self.wrap_x:
            x0 = max(0, xi)
            x1 = min(self.width, xi + wi)
            if x1 > x0:
                self.data[y0:y1, x0:x1] = int(color)
        else:
            if wi >= self.width:
                self.data[y0:y1, :] = int(color)
            else:
                xs = np.arange(xi, xi + wi) % self.width
                self.data[y0:y1, xs] = int(color)

    def hline(self, x0: int, x1: int, y: int, color: int) -> None:
        x0, x1 = int(round(x0)), int(round(x1))
        if x0 > x1:
            x0, x1 = x1, x0
        self.fill_rect(x0, int(round(y)), x1 - x0 + 1, 1, color)

    def vline(self, x: int, y0: int, y1: int, color: int) -> None:
        y0, y1 = int(round(y0)), int(round(y1))
        if y0 > y1:
            y0, y1 = y1, y0
        self.fill_rect(int(round(x)), y0, 1, y1 - y0 + 1, color)

    def line(self, x0: float, y0: float, x1: float, y1: float, color: int, thickness: int = 1) -> None:
        x0_i, y0_i = int(round(x0)), int(round(y0))
        x1_i, y1_i = int(round(x1)), int(round(y1))
        dx = abs(x1_i - x0_i)
        dy = -abs(y1_i - y0_i)
        sx = 1 if x0_i < x1_i else -1
        sy = 1 if y0_i < y1_i else -1
        err = dx + dy
        half = thickness // 2
        while True:
            if thickness <= 1:
                self.pset(x0_i, y0_i, color)
            else:
                self.fill_rect(x0_i - half, y0_i - half, thickness, thickness, color)
            if x0_i == x1_i and y0_i == y1_i:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0_i += sx
            if e2 <= dx:
                err += dx
                y0_i += sy

    def line_dashed(
        self,
        x0: float,
        y0: float,
        x1: float,
        y1: float,
        color: int,
        dash: int = 4,
        gap: int = 3,
        phase: int = 0,
        thickness: int = 1,
    ) -> None:
        x0_i, y0_i = int(round(x0)), int(round(y0))
        x1_i, y1_i = int(round(x1)), int(round(y1))
        dx = abs(x1_i - x0_i)
        dy = -abs(y1_i - y0_i)
        sx = 1 if x0_i < x1_i else -1
        sy = 1 if y0_i < y1_i else -1
        err = dx + dy
        period = max(1, dash + gap)
        step = phase % period
        half = thickness // 2
        while True:
            if step < dash:
                if thickness <= 1:
                    self.pset(x0_i, y0_i, color)
                else:
                    self.fill_rect(x0_i - half, y0_i - half, thickness, thickness, color)
            step = (step + 1) % period
            if x0_i == x1_i and y0_i == y1_i:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0_i += sx
            if e2 <= dx:
                err += dx
                y0_i += sy

    def draw_catenary(
        self,
        x0: float,
        y0: float,
        x1: float,
        y1: float,
        sag: float,
        color: int,
        thickness: int = 2,
        highlight_color: Optional[int] = None,
    ) -> None:
        """Draw a smooth hanging cable curve with optional top rim catchlight."""
        steps = max(16, int(math.hypot(x1 - x0, y1 - y0) * 1.5))
        pts: List[Tuple[int, int]] = []
        for i in range(steps + 1):
            t = i / steps
            x = x0 + (x1 - x0) * t
            y = y0 + (y1 - y0) * t + 4.0 * sag * t * (1.0 - t)
            pts.append((int(round(x)), int(round(y))))
        for i in range(len(pts) - 1):
            self.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], color, thickness)
        if highlight_color is not None:
            for i in range(0, len(pts) - 1, 2):
                px, py = pts[i]
                self.pset(px, py - max(1, thickness // 2), highlight_color)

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
                xa = int(math.floor(xs[i] + 0.5))
                xb = int(math.floor(xs[i + 1] - 0.5))
                if xb >= xa:
                    self.fill_rect(xa, y, xb - xa + 1, 1, color)

    def fill_ellipse(self, cx: float, cy: float, rx: float, ry: float, color: int) -> None:
        if rx <= 0 or ry <= 0:
            return
        y0 = max(0, int(math.floor(cy - ry - 1)))
        y1 = min(self.height - 1, int(math.ceil(cy + ry + 1)))
        for y in range(y0, y1 + 1):
            dy = (y - cy) / ry
            if abs(dy) > 1.0:
                continue
            span = rx * math.sqrt(max(0.0, 1.0 - dy * dy))
            xa = int(math.ceil(cx - span))
            xb = int(math.floor(cx + span))
            if xb >= xa:
                self.fill_rect(xa, y, xb - xa + 1, 1, color)

    def draw_star_glint(self, cx: int, cy: int, arm: int, core_col: int, tip_col: int) -> None:
        self.pset(cx, cy, core_col)
        for d in range(1, arm + 1):
            c = core_col if d == 1 and arm >= 3 else tip_col
            self.pset(cx - d, cy, c)
            self.pset(cx + d, cy, c)
            self.pset(cx, cy - d, c)
            self.pset(cx, cy + d, c)

    def blit(self, other: "WorldCanvas", ox: int = 0, oy: int = 0) -> None:
        for y in range(other.height):
            dy = y + oy
            if dy < 0 or dy >= self.height:
                continue
            row = other.data[y]
            for x in range(other.width):
                val = int(row[x])
                if val >= 0:
                    self.pset(x + ox, dy, val)

    def to_grid(self) -> Grid:
        return Grid(self.data.copy(), list(self.palette_rgb))

    def save_pgrid(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(self.to_grid().to_text(), encoding="utf-8")

    def save_png(self, path: Path, scale: int = 1) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        self.to_grid().to_image(scale=scale).save(path)


def _rgb_to_lab(rgb: np.ndarray) -> np.ndarray:
    """Convert uint8/float RGB array (..., 3) in [0..255] to CIE-Lab D65."""
    srgb = np.asarray(rgb, dtype=np.float32) / 255.0
    lin = np.where(srgb <= 0.04045, srgb / 12.92, ((srgb + 0.055) / 1.055) ** 2.4)

    x = (lin[..., 0] * 0.4124564 + lin[..., 1] * 0.3575761 + lin[..., 2] * 0.1804375) / 0.95047
    y = (lin[..., 0] * 0.2126729 + lin[..., 1] * 0.7151522 + lin[..., 2] * 0.0721750) / 1.00000
    z = (lin[..., 0] * 0.0193339 + lin[..., 1] * 0.1191920 + lin[..., 2] * 0.9503041) / 1.08883

    eps = 0.008856
    kappa = 903.3
    fx = np.where(x > eps, np.cbrt(np.maximum(x, 0.0)), (kappa * x + 16.0) / 116.0)
    fy = np.where(y > eps, np.cbrt(np.maximum(y, 0.0)), (kappa * y + 16.0) / 116.0)
    fz = np.where(z > eps, np.cbrt(np.maximum(z, 0.0)), (kappa * z + 16.0) / 116.0)

    L = 116.0 * fy - 16.0
    a = 500.0 * (fx - fy)
    b = 200.0 * (fy - fz)
    return np.stack([L, a, b], axis=-1)


def _despeckle_isolated_pixels(grid: np.ndarray, mask: np.ndarray, passes: int = 1) -> np.ndarray:
    """Remove isolated 1px salt-and-pepper noise (<= 1 matching 8-neighbor) while keeping 2px details."""
    out = grid.copy()
    h, w = out.shape
    for _ in range(max(0, int(passes))):
        nxt = out.copy()
        padded = np.pad(out, 1, mode="edge")
        neighbors = [
            padded[0:h, 0:w],
            padded[0:h, 1 : w + 1],
            padded[0:h, 2 : w + 2],
            padded[1 : h + 1, 0:w],
            padded[1 : h + 1, 2 : w + 2],
            padded[2 : h + 2, 0:w],
            padded[2 : h + 2, 1 : w + 1],
            padded[2 : h + 2, 2 : w + 2],
        ]
        same_count = np.zeros((h, w), dtype=np.int32)
        for nb in neighbors:
            same_count += (nb == out)
        isolated = mask & (same_count <= 1)
        if not np.any(isolated):
            break
        ys, xs = np.where(isolated)
        for y, x in zip(ys, xs):
            vals = [int(nb[y, x]) for nb in neighbors if int(nb[y, x]) >= 0]
            if vals:
                # Pick majority neighbor color
                best_col = max(set(vals), key=vals.count)
                nxt[y, x] = best_col
        out = nxt
    return out


def quantize_concept_to_backwall(
    src_img: Image.Image,
    palette_hex: Sequence[str] = LAB_PALETTE_7,
    inset: int = PARALLAX_BLEED,
    despeckle_passes: int = 1,
    calm_label_band: bool = True,
    calm_remap: Optional[Dict[int, int]] = None,
) -> WorldCanvas:
    """Deterministically convert a high-res concept PNG into a locked 7-color BackWall WorldCanvas.

    Steps:
      1) Aspect-preserving center-crop & Lanczos resize into the inset chamfer bounding box.
      2) Perceptual CIE-Lab nearest-color quantization strictly onto `palette_hex`.
      3) Orphan 1px salt-and-pepper despeckle preserving 2px+ rivets, pipes & edge glints.
      4) Optional darkening of bright accents inside dual-scale LABEL_BAND (y=336..407, x=56..214).
      5) Strict clipping to make_chamfered_mask(inset=inset).
    """
    mask = make_chamfered_mask(inset=inset)
    ys, xs = np.where(mask)
    bx0, bx1 = int(xs.min()), int(xs.max())
    by0, by1 = int(ys.min()), int(ys.max())
    bw, bh = bx1 - bx0 + 1, by1 - by0 + 1

    rgb_src = src_img.convert("RGB")
    sw, sh = rgb_src.size
    target_ratio = bw / float(bh)
    src_ratio = sw / float(sh)
    if src_ratio > target_ratio:
        crop_w = int(round(sh * target_ratio))
        left = (sw - crop_w) // 2
        rgb_src = rgb_src.crop((left, 0, left + crop_w, sh))
    elif src_ratio < target_ratio:
        crop_h = int(round(sw / target_ratio))
        top = (sh - crop_h) // 2
        rgb_src = rgb_src.crop((0, top, sw, top + crop_h))

    resized = rgb_src.resize((bw, bh), Image.Resampling.LANCZOS)
    arr_rgb = np.array(resized, dtype=np.float32)

    pal_rgb = np.array([parse_hex(h) for h in palette_hex], dtype=np.float32)
    pix_lab = _rgb_to_lab(arr_rgb)
    pal_lab = _rgb_to_lab(pal_rgb)

    # Slightly favor luminance matching so weathered steel values stay faithful to World.png
    diff = pix_lab[:, :, None, :] - pal_lab[None, None, :, :]
    dist2 = (diff[..., 0] * 1.15) ** 2 + (diff[..., 1] ** 2) + (diff[..., 2] ** 2)
    nearest = np.argmin(dist2, axis=-1).astype(np.int16)

    canvas = WorldCanvas(CANVAS_W, CANVAS_H, palette_hex, fill=TRANSPARENT)
    canvas.data[by0 : by1 + 1, bx0 : bx1 + 1] = nearest
    canvas.apply_mask(mask)

    if despeckle_passes > 0:
        canvas.data = _despeckle_isolated_pixels(canvas.data, mask, passes=despeckle_passes)
        canvas.apply_mask(mask)

    if calm_label_band:
        # Keep the entire lower foreground catwalk floor calm & continuous from under Hero's pedestal
        # (y=320) all the way down to the bottom inner sill (by1=431), eliminating any abrupt horizontal
        # cutoff cliff at y=325->326 or y=407->408 across all 4 Area palettes.
        remap = calm_remap if calm_remap is not None else {3: 2, 4: 2, 5: 1, 6: 1}
        y_upper = max(0, LABEL_BAND_Y0 - 16)  # 320, smoothly tucked under Hero's pedestal & side deck
        for y_a, y_b, x_a, x_b in [
            (y_upper, LABEL_BAND_Y0 - 1, LABEL_BAND_X0, LABEL_BAND_X1),
            (LABEL_BAND_Y0, by1, max(bx0, 34), min(bx1, 235)),
        ]:
            sub = canvas.data[y_a : y_b + 1, x_a : x_b + 1].copy()
            orig_sub = sub.copy()
            for src_idx, dst_idx in remap.items():
                sub[orig_sub == src_idx] = dst_idx
            canvas.data[y_a : y_b + 1, x_a : x_b + 1] = sub
        canvas.apply_mask(mask)

    return canvas


def write_json(path: Path, payload: Dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")


def pack_4x2_sheet(frames: Sequence[Image.Image]) -> Image.Image:
    """Losslessly pack 8 frames into a 4x2 grid (1080x960 <= 2048px Android safe)."""
    if len(frames) != 8:
        raise ValueError(f"Expected 8 frames for 4x2 sheet, got {len(frames)}")
    w, h = frames[0].size
    sheet = Image.new("RGBA", (w * 4, h * 2), (0, 0, 0, 0))
    for idx, frame in enumerate(frames):
        if frame.size != (w, h):
            raise ValueError(f"Frame {idx} size {frame.size} != {(w, h)}")
        col, row = idx % 4, idx // 4
        sheet.paste(frame.convert("RGBA"), (col * w, row * h))
    return sheet


def write_world_visual_plan(
    asset_dir: Path,
    slug: str,
    palette_hex: Sequence[str],
    role: str,
    layer_id: str,
    animated: bool,
    silhouette_notes: str,
    motion_notes: str,
    surface_class: str = "metal",
    wrap_x: bool = False,
) -> None:
    pal = [h.lower() for h in palette_hex]
    payload = {
        "schema": "pixelsmith-visual-plan/1",
        "intent": {
            "subject": slug,
            "role": role,
            "viewing_scale": "1x",
            "canvas": [CANVAS_W, CANVAS_H],
            "perspective": "one_point_interior_chamber_lineless_world_map",
            "focal_hierarchy": [layer_id],
            "hard_constraints": [
                f"Locked 7-color GDD_DES palette: {', '.join(pal)}",
                "Strictly lineless: zero dark outer wrapping outline",
                "Zero anti-aliasing and strictly binary alpha (0 or 255)",
                "Full-bleed 270x480 seamless horizontal wrap-X interior station corridor"
                if wrap_x
                else "Dual-scale safe chamfered viewport x=12..257 y=40..438, calm label band y=336..407",
            ],
            "acceptance_criteria": [
                "Crisp 1x1 pixel craft matching or exceeding World.png weathered steel density",
                "Zero unintended edge clipping, parallax holes, or dark outline halos",
                "Clean multi-layer separation for Unity horizontal parallax and Normal UI.Image blending",
            ],
        },
        "planes": {
            "mode": "parallax" if wrap_x else "layered",
            "depth_order": [layer_id],
            "depth_density": {layer_id: silhouette_notes},
            "layer_roles": {layer_id: "architecture" if "bg" in layer_id or "wall" in layer_id or "arch" in layer_id or "hero" in layer_id else "props"},
        },
        "anatomy": {
            "mode": "none",
            "reason": "Sci-fi interior laboratory chamber, station corridor bulkhead, machinery, or calibration VFX",
        },
        "shape": {
            "silhouette_goal": silhouette_notes,
            "proportion_notes": "Native 270x480 dual-scale safe for 810x1440 (3x) and 843.75x1500 (3.125x) WorldPrefab",
            "negative_space_cues": "Quiet lower catwalk floor deck y=336..407 x=56..214; full-bleed wrap-X Station BG",
            "key_readability_features": [
                "Strictly lineless value-plane separation",
                "Harmonizes with live MainMenuScreen #212938 backdrop and World.png 7-color palette",
            ],
        },
        "form": {
            "mode": "volumetric_2d",
            "primary_masses": [layer_id],
            "plane_breaks": ["receding_side_walls", "overhead_girders", "grated_catwalk_floor", "beveled_bulkhead"],
        },
        "materials": {
            f"{layer_id}_mat": {
                "surface_class": surface_class,
                "palette_hex": pal,
                "assigned_layers": [layer_id],
                "strict_palette": True,
                "palette_roles": {
                    "shadow": [pal[0], pal[1]],
                    "mid": [pal[2], pal[3]],
                    "highlight": [pal[4]],
                    "emissive": [pal[5], pal[6]],
                },
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "high_density_industrial_interior",
                    "allow_repetition": True,
                },
                "lighting_response": {
                    "response_type": "lineless_directional_with_emissive",
                    "emissive": surface_class == "emissive",
                    "specular": True,
                },
            }
        },
        "palette_light": {
            "palette_source": "gdd_des_locked_7",
            "light_dir": "top-left",
            "outline_mode": "lineless",
            "strict_palette": True,
            "value_hierarchy": "Weathered cool steel interior ramp with bright silver bevel highlights and cyan/amber energy accents",
            "hue_shift_notes": "Follows docs/GDD_DES.md Xevyra Station master palette",
            "lighting": {
                "sources": [
                    {
                        "id": "key_chamber_top",
                        "kind": "directional",
                        "role": "primary",
                        "direction": "top-left",
                        "elevation_deg": 45,
                        "intensity": 1.0,
                        "color": pal[4],
                        "casts_shadow": False,
                        "affects_layers": [layer_id],
                    }
                ],
                "ambient": {"color": pal[1], "intensity": 0.35},
                "atmospheric_perspective": {
                    "enabled": True,
                    "far_tint": pal[1],
                    "contrast_falloff": "Shared Station BG stays low-contrast so chamfered Area interiors dominate",
                },
            },
        },
        "pixel_grammar": {
            "cluster_strategy": "High-density bolted steel paneling, riveted joints, pipes, cables, and crisp 1-point interior bevels",
            "dither_policy": "none",
            "no_dither_layers": [layer_id],
            "contour_rules": "Strictly lineless: zero outer wrapping dark outline",
            "intentional_clusters": [
                {
                    "label": f"{layer_id}_industrial_micro_details",
                    "layer_id": layer_id,
                    "kind": "particles",
                    "reason": "Deliberate rivets, LEDs, rising energy motes, data packets, and electrical cable sparks",
                }
            ],
        },
        "motion": {
            "mode": "animated" if animated else "static_anim_ready",
            "action_intent": motion_notes,
            "motion_hierarchy": {
                "focal_layers": [layer_id] if animated else [],
                "primary_movers": [layer_id] if animated else [],
                "ambient_movers": [],
                "quiet_layers": [] if animated else [layer_id],
                "exempt_layers": [],
            },
        },
        "scene_coherence": {
            "pixel_scale": "1px canonical native 270x480 portrait resolution",
            "perspective": "Front-facing 1-point perspective interior sector chamber inside Xevyra Station",
            "focal_hierarchy": [layer_id],
            "depth_structure": "Station BG (Far->Mid) -> Area BackWall -> Area FX_Back -> Area Hero -> Area FX_Front -> Area ForeArch",
            "detail_density_rules": "Matches or exceeds World.png density; calm floor y=336..407; maskless +-6px parallax behind ForeArch",
        },
    }
    write_json(asset_dir / "visual_plan.json", payload)


def write_world_scene(
    asset_dir: Path,
    slug: str,
    palette_hex: Sequence[str],
    layer_id: str,
    layer_name: str,
    semantic_role: str,
    material_id: str,
    num_frames: int,
) -> None:
    pal = [h.lower() for h in palette_hex]
    scene = {
        "schema": "pixelsmith-scene/1",
        "name": slug,
        "canvas": {"width": CANVAS_W, "height": CANVAS_H},
        "color_mode": "indexed",
        "palette": pal,
        "frames": int(num_frames),
        "duration_ms": FRAME_DURATION_MS,
        "loop": num_frames > 1,
        "direction": "forward",
        "layers": [
            {
                "id": layer_id,
                "name": layer_name,
                "kind": "sprite",
                "z": 0,
                "opacity": 255,
                "blend_mode": "normal",
                "sources": [f"frames/f{i:02d}.pgrid" for i in range(num_frames)],
                "semantic_role": semantic_role,
                "material": material_id,
                "connectivity_policy": "scatter",
                "allow_holes": True,
                "allow_manual_continuous_patches": True,
                "strict_palette": True,
            }
        ],
    }
    write_json(asset_dir / "scene.json", scene)


def _scale_nn(img: Image.Image, factor: float) -> Image.Image:
    if abs(factor - 1.0) < 1e-6:
        return img.convert("RGBA")
    tw = int(round(img.width * factor))
    th = int(round(img.height * factor))
    return img.convert("RGBA").resize((tw, th), Image.Resampling.NEAREST)


def _checkerboard(size: Tuple[int, int], cell: int = 8) -> Image.Image:
    w, h = size
    yy, xx = np.indices((h, w))
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    even = ((xx // cell) + (yy // cell)) % 2 == 0
    arr[even] = (24, 30, 42, 255)
    arr[~even] = (34, 42, 56, 255)
    return Image.fromarray(arr, "RGBA")


def render_world_parity_composite(
    station_far: Image.Image,
    station_mid: Image.Image,
    lab_backwall: Image.Image,
    lab_fx_back: Image.Image,
    lab_hero: Image.Image,
    lab_fx_front: Image.Image,
    lab_forearch: Image.Image,
    show_hud_guides: bool = False,
    show_locked_preview: bool = False,
    area_scale: float = 3.0,
    area_label: str = "Lab",
    locked_sublabel: str = "Clear Sector 0",
) -> Image.Image:
    """Exact 1080x1920 parity composite over live MainMenuScreen #212938 + WorldScrollView/Viewport RectMask2D."""
    out_w, out_h = 1080, 1920
    comp = Image.new("RGBA", (out_w, out_h), (*MENU_BG_RGB, 255))

    # Full-bleed Station BG mounted inside WorldScrollView/Viewport (clipped by RectMask2D y=360..1632)
    vp_layer = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    for bg_layer in (station_far, station_mid):
        vp_layer = Image.alpha_composite(vp_layer, _scale_nn(bg_layer, 4.0))

    # Area 270x480 scaled by area_scale (3.0 -> 810x1440 or 3.125 -> 844x1500) centered at (540, 996)
    aw = int(round(CANVAS_W * area_scale))
    ah = int(round(CANVAS_H * area_scale))
    ax = MAP_PANEL_CENTER_X - aw // 2
    ay = MAP_PANEL_CENTER_Y - ah // 2

    area_stack = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    for area_layer in (lab_backwall, lab_fx_back, lab_hero, lab_fx_front, lab_forearch):
        area_stack = Image.alpha_composite(area_stack, area_layer.convert("RGBA"))
    scaled_area = _scale_nn(area_stack, area_scale)
    if show_locked_preview:
        arr = np.array(scaled_area, dtype=np.float32)
        arr[:, :, :3] *= 0.72
        scaled_area = Image.fromarray(arr.astype(np.uint8), "RGBA")

    holder = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    holder.paste(scaled_area, (ax, ay))
    vp_layer = Image.alpha_composite(vp_layer, holder)

    # Apply WorldScrollView/Viewport RectMask2D clip (y = 360..1632)
    vp_arr = np.array(vp_layer)
    vp_arr[:VIEWPORT_MASK_Y0_1080, :, :] = 0
    vp_arr[VIEWPORT_MASK_Y1_1080:, :, :] = 0
    comp = Image.alpha_composite(comp, Image.fromarray(vp_arr, "RGBA"))

    if show_hud_guides:
        ov = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
        d = ImageDraw.Draw(ov)
        try:
            font_lg = ImageFont.load_default(size=72)
            font_sm = ImageFont.load_default(size=44)
            font_hud = ImageFont.load_default(size=24)
        except TypeError:
            font_lg = font_sm = font_hud = ImageFont.load_default()

        d.rectangle([0, 0, out_w - 1, VIEWPORT_MASK_Y0_1080], fill=(0, 0, 0, 65), outline=(169, 184, 197, 150), width=2)
        d.text((24, 24), "TOP HUD (Stats / SideButtons: clipped by Viewport RectMask2D)", fill=(220, 232, 244, 220), font=font_hud)
        d.rectangle([0, VIEWPORT_MASK_Y1_1080, out_w - 1, out_h - 1], fill=(0, 0, 0, 75), outline=(169, 184, 197, 150), width=2)
        d.text((24, VIEWPORT_MASK_Y1_1080 + 24), "BOTTOM TAB BAR (clipped by Viewport RectMask2D)", fill=(220, 232, 244, 220), font=font_hud)

        # WorldPrefab bounding box & union LABEL_BAND
        d.rectangle([ax, ay, ax + aw - 1, ay + ah - 1], outline=(66, 198, 217, 110), width=2)
        lx0 = ax + int(round(LABEL_BAND_X0 * area_scale))
        ly0 = ay + int(round(LABEL_BAND_Y0 * area_scale))
        lx1 = ax + int(round(LABEL_BAND_X1 * area_scale))
        ly1 = ay + int(round(LABEL_BAND_Y1 * area_scale))
        d.rectangle([lx0, ly0, lx1, ly1], outline=(255, 255, 255, 165), width=2)
        if show_locked_preview:
            d.text((MAP_PANEL_CENTER_X, ly0 + 58), area_label, fill=(255, 255, 255, 245), font=font_lg, anchor="mm")
            d.text((MAP_PANEL_CENTER_X, ly0 + 136), locked_sublabel, fill=(215, 228, 242, 235), font=font_sm, anchor="mm")
            lkx0 = ax + int(round(LOCK_BOX[0] * area_scale))
            lky0 = ay + int(round(LOCK_BOX[1] * area_scale))
            lkx1 = ax + int(round(LOCK_BOX[2] * area_scale))
            lky1 = ay + int(round(LOCK_BOX[3] * area_scale))
            d.rectangle([lkx0 + 10, lky0 + 38, lkx1 - 10, lky1 - 6], fill=(255, 255, 255, 235))
            d.arc([lkx0 + 20, lky0 + 6, lkx1 - 20, lky0 + 62], 180, 360, fill=(255, 255, 255, 235), width=10)
        else:
            d.text((MAP_PANEL_CENTER_X, (ly0 + ly1) // 2), area_label, fill=(255, 255, 255, 245), font=font_lg, anchor="mm")
        comp = Image.alpha_composite(comp, ov)

    return comp


def render_station_wrap_x_board(
    station_far: Image.Image,
    station_mid: Image.Image,
    out_path: Path,
) -> Path:
    """Tile full-bleed Station BG layers 2x horizontally (540x480) to prove zero wrap-X seams."""
    combined = Image.alpha_composite(station_far.convert("RGBA"), station_mid.convert("RGBA"))
    rows = [
        ("1. World_Station_BG_Far (2x full-bleed wrap-X)", station_far),
        ("2. World_Station_BG_Mid (2x full-bleed wrap-X on checkerboard)", station_mid),
        ("3. Combined Station BG (Far + Mid, 2x wrap-X)", combined),
    ]
    pad = 16
    hdr = 22
    cell_w, cell_h = CANVAS_W * 2, CANVAS_H
    board_w = cell_w * 3 + pad * 4
    board_h = cell_h + hdr + pad * 2
    board = Image.new("RGBA", (board_w, board_h), (10, 13, 20, 255))
    d = ImageDraw.Draw(board)
    cb = _checkerboard((cell_w, cell_h), cell=12)

    for idx, (title, img) in enumerate(rows):
        px = pad + idx * (cell_w + pad)
        py = pad
        d.text((px, py + 2), title, fill=(210, 224, 238, 255))
        tiled = cb.copy() if idx == 1 else Image.new("RGBA", (cell_w, cell_h), (*MENU_BG_RGB, 255))
        im_rgba = img.convert("RGBA")
        tiled.alpha_composite(im_rgba, (0, 0))
        tiled.alpha_composite(im_rgba, (CANVAS_W, 0))
        board.paste(tiled, (px, py + hdr))
        # Subtle cyan seam tick marks outside/at very top & bottom edge
        seam_x = px + CANVAS_W
        d.line([seam_x, py + hdr, seam_x, py + hdr + 12], fill=(66, 198, 217, 230), width=1)
        d.line([seam_x, py + hdr + cell_h - 12, seam_x, py + hdr + cell_h], fill=(66, 198, 217, 230), width=1)
        d.rectangle([px, py + hdr, px + cell_w - 1, py + hdr + cell_h - 1], outline=(60, 83, 107, 160))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    board.save(out_path)
    return out_path


def _composite_shifted_area(
    lab_backwall: Image.Image,
    lab_fx_back: Image.Image,
    lab_hero: Image.Image,
    lab_fx_front: Image.Image,
    lab_forearch: Image.Image,
    dx_back: int,
) -> Image.Image:
    """Compose Area 1 Lab with interior layers shifted horizontally by dx_back behind static ForeArch."""
    out = Image.new("RGBA", (CANVAS_W, CANVAS_H), (*MENU_BG_RGB, 255))
    for lyr, mult in ((lab_backwall, 1.0), (lab_fx_back, 0.85), (lab_hero, 0.6), (lab_fx_front, 0.4)):
        dx = int(round(dx_back * mult))
        tmp = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
        tmp.paste(lyr.convert("RGBA"), (dx, 0))
        out = Image.alpha_composite(out, tmp)
    out = Image.alpha_composite(out, lab_forearch.convert("RGBA"))
    return out


def render_m1_master_boards(layers: Dict[str, Image.Image], out_dir: Path) -> Dict[str, Path]:
    """Generate all 4 Checkpoint 1 v2 Master Frame 0 visual review boards for Milestone 1."""
    out_dir.mkdir(parents=True, exist_ok=True)
    paths: Dict[str, Path] = {}
    pad = 16

    s_far = layers["station_bg_far"]
    s_mid = layers["station_bg_mid"]
    bw = layers["lab_backwall"]
    fxb = layers["lab_fx_back"]
    hero = layers["lab_hero"]
    fxf = layers["lab_fx_front"]
    arch = layers["lab_forearch"]

    # 1. Parity composite board (Clean 3x | Unlocked HUD 3x | Locked 2-Line + LockIcon at 3.125x 843.75x1500)
    c_clean = render_world_parity_composite(
        s_far, s_mid, bw, fxb, hero, fxf, arch, show_hud_guides=False, show_locked_preview=False, area_scale=3.0
    ).resize((540, 960), Image.Resampling.NEAREST)
    c_hud = render_world_parity_composite(
        s_far, s_mid, bw, fxb, hero, fxf, arch, show_hud_guides=True, show_locked_preview=False, area_scale=3.0
    ).resize((540, 960), Image.Resampling.NEAREST)
    c_lock = render_world_parity_composite(
        s_far, s_mid, bw, fxb, hero, fxf, arch, show_hud_guides=True, show_locked_preview=True, area_scale=3.125
    ).resize((540, 960), Image.Resampling.NEAREST)

    b_comp = Image.new("RGBA", (540 * 3 + pad * 4, 960 + pad * 2 + 24), (10, 13, 20, 255))
    b_comp.paste(c_clean, (pad, pad + 24))
    b_comp.paste(c_hud, (pad * 2 + 540, pad + 24))
    b_comp.paste(c_lock, (pad * 3 + 1080, pad + 24))
    d = ImageDraw.Draw(b_comp)
    d.text((pad, 8), "1. CLEAN PARITY (Station BG + Area 1 LAB @ 3x)", fill=(210, 224, 238, 255))
    d.text((pad * 2 + 540, 8), "2. HUD + UNLOCKED 'Lab' (@ 3x 810x1440)", fill=(66, 198, 217, 255))
    d.text((pad * 3 + 1080, 8), "3. LOCKED 2-LINE + LOCKICON (@ 3.125x 844x1500)", fill=(199, 123, 62, 255))
    p_comp = out_dir / "master_world_parity_composite.png"
    b_comp.save(p_comp)
    paths["composite"] = p_comp

    # 2. Wrap-X 2x horizontal full-bleed seam verification board
    paths["wrap_x"] = render_station_wrap_x_board(s_far, s_mid, out_dir / "master_station_bg_wrap_x.png")

    # 3. Side-by-side 2x zoom: Original World.png | Hybrid Area01_Lab_BackWall | Full 5-Layer Area01_Lab Stack
    orig = Image.open(ORIGINAL_WORLD_PNG).convert("RGBA")
    orig_padded = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    orig_padded.paste(orig, (0, 0))
    lab_stack = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    for lyr in (bw, fxb, hero, fxf, arch):
        lab_stack = Image.alpha_composite(lab_stack, lyr.convert("RGBA"))

    sc = 2
    cw, ch = CANVAS_W * sc, CANVAS_H * sc
    b_cmp = Image.new("RGBA", (cw * 3 + pad * 4, ch + pad * 2 + 24), (10, 13, 20, 255))
    cb = _checkerboard((cw, ch), cell=12)
    b_cmp.paste(Image.alpha_composite(Image.new("RGBA", (cw, ch), (*MENU_BG_RGB, 255)), _scale_nn(orig_padded, sc)), (pad, pad + 24))
    b_cmp.paste(Image.alpha_composite(cb, _scale_nn(bw, sc)), (pad * 2 + cw, pad + 24))
    b_cmp.paste(Image.alpha_composite(Image.new("RGBA", (cw, ch), (*MENU_BG_RGB, 255)), _scale_nn(lab_stack, sc)), (pad * 3 + cw * 2, pad + 24))
    dc = ImageDraw.Draw(b_cmp)
    dc.text((pad, 8), "ORIGINAL World.png (Entire Orbital Station - Macro)", fill=(180, 195, 210, 255))
    dc.text((pad * 2 + cw, 8), "NEW Area01_Lab_BackWall (Hybrid 7-Color Interior 2x)", fill=(66, 198, 217, 255))
    dc.text((pad * 3 + cw * 2, 8), "NEW Area01_Lab FULL 5-LAYER INTERIOR STACK (F0)", fill=(255, 255, 255, 240))
    p_cmp = out_dir / "master_lab_vs_world_png.png"
    b_cmp.save(p_cmp)
    paths["vs_world"] = p_cmp

    # 4. All 7 layers breakdown (top 4 + bottom 3) + +-6px parallax stress test (3 panels)
    items = [
        ("1. Station_BG_Far (1f)", s_far),
        ("2. Station_BG_Mid (1f)", s_mid),
        ("3. Lab_BackWall (1f Hybrid)", bw),
        ("4. Lab_FX_Back (8f F0)", fxb),
        ("5. Lab_Hero (8f F0)", hero),
        ("6. Lab_FX_Front (8f F0)", fxf),
        ("7. Lab_ForeArch (1f)", arch),
        ("8. Shift -6px (Maskless Test)", _composite_shifted_area(bw, fxb, hero, fxf, arch, -6)),
        ("9. Shift +6px (Maskless Test)", _composite_shifted_area(bw, fxb, hero, fxf, arch, +6)),
        ("10. Station + Lab Combined", Image.alpha_composite(Image.alpha_composite(s_far.convert("RGBA"), s_mid.convert("RGBA")), lab_stack)),
    ]
    cols, rows_n = 5, 2
    hdr = 20
    b_brk = Image.new("RGBA", (CANVAS_W * cols + pad * (cols + 1), (CANVAS_H + hdr) * rows_n + pad * (rows_n + 1)), (10, 13, 20, 255))
    db = ImageDraw.Draw(b_brk)
    cb1 = _checkerboard((CANVAS_W, CANVAS_H), cell=8)
    for idx, (label, img) in enumerate(items):
        c, r = idx % cols, idx // cols
        px = pad + c * (CANVAS_W + pad)
        py = pad + r * (CANVAS_H + hdr + pad)
        db.text((px, py + 2), label, fill=(210, 224, 238, 255))
        cell_bg = Image.alpha_composite(cb1, img.convert("RGBA"))
        b_brk.paste(cell_bg, (px, py + hdr))
        db.rectangle([px, py + hdr, px + CANVAS_W - 1, py + hdr + CANVAS_H - 1], outline=(60, 83, 107, 160))
    p_brk = out_dir / "master_7layers_breakdown.png"
    b_brk.save(p_brk)
    paths["breakdown"] = p_brk

    return paths


def render_area_master_boards(
    area_slug: str,
    area_label: str,
    locked_sublabel: str,
    station_far: Image.Image,
    station_mid: Image.Image,
    layers: Dict[str, Image.Image],
    out_dir: Path,
    carousel_neighbor: Optional[Image.Image] = None,
    neighbor_label: str = "Area 1: LAB",
) -> Dict[str, Path]:
    """Generate all 4 Checkpoint 1 visual review boards for Areas 2..4 (including 2-card carousel preview)."""
    out_dir.mkdir(parents=True, exist_ok=True)
    paths: Dict[str, Path] = {}
    pad = 16

    bw = layers["backwall"]
    fxb = layers["fx_back"]
    hero = layers["hero"]
    fxf = layers["fx_front"]
    arch = layers["forearch"]

    # 1. Parity composite board (Clean 3x | Unlocked 3x | Locked 2-line + LockIcon 3.125x)
    c_clean = render_world_parity_composite(
        station_far, station_mid, bw, fxb, hero, fxf, arch,
        show_hud_guides=False, show_locked_preview=False, area_scale=3.0,
        area_label=area_label, locked_sublabel=locked_sublabel,
    ).resize((540, 960), Image.Resampling.NEAREST)
    c_hud = render_world_parity_composite(
        station_far, station_mid, bw, fxb, hero, fxf, arch,
        show_hud_guides=True, show_locked_preview=False, area_scale=3.0,
        area_label=area_label, locked_sublabel=locked_sublabel,
    ).resize((540, 960), Image.Resampling.NEAREST)
    c_lock = render_world_parity_composite(
        station_far, station_mid, bw, fxb, hero, fxf, arch,
        show_hud_guides=True, show_locked_preview=True, area_scale=3.125,
        area_label=area_label, locked_sublabel=locked_sublabel,
    ).resize((540, 960), Image.Resampling.NEAREST)

    b_comp = Image.new("RGBA", (540 * 3 + pad * 4, 960 + pad * 2 + 24), (10, 13, 20, 255))
    b_comp.paste(c_clean, (pad, pad + 24))
    b_comp.paste(c_hud, (pad * 2 + 540, pad + 24))
    b_comp.paste(c_lock, (pad * 3 + 1080, pad + 24))
    d = ImageDraw.Draw(b_comp)
    d.text((pad, 8), f"1. CLEAN PARITY (Station BG + {area_label.upper()} @ 3x)", fill=(210, 224, 238, 255))
    d.text((pad * 2 + 540, 8), f"2. HUD + UNLOCKED '{area_label}' (@ 3x 810x1440)", fill=(255, 173, 82, 255))
    d.text((pad * 3 + 1080, 8), "3. LOCKED 2-LINE + LOCKICON (@ 3.125x 844x1500)", fill=(199, 123, 62, 255))
    p_comp = out_dir / f"master_{area_slug}_parity_composite.png"
    b_comp.save(p_comp)
    paths["composite"] = p_comp

    # 2. Side-by-side 2x zoom: Original World.png | Hybrid BackWall | Full 5-Layer Area Stack
    orig = Image.open(ORIGINAL_WORLD_PNG).convert("RGBA")
    orig_padded = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    orig_padded.paste(orig, (0, 0))
    area_stack = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    for lyr in (bw, fxb, hero, fxf, arch):
        area_stack = Image.alpha_composite(area_stack, lyr.convert("RGBA"))

    sc = 2
    cw, ch = CANVAS_W * sc, CANVAS_H * sc
    b_cmp = Image.new("RGBA", (cw * 3 + pad * 4, ch + pad * 2 + 24), (10, 13, 20, 255))
    cb = _checkerboard((cw, ch), cell=12)
    b_cmp.paste(Image.alpha_composite(Image.new("RGBA", (cw, ch), (*MENU_BG_RGB, 255)), _scale_nn(orig_padded, sc)), (pad, pad + 24))
    b_cmp.paste(Image.alpha_composite(cb, _scale_nn(bw, sc)), (pad * 2 + cw, pad + 24))
    b_cmp.paste(Image.alpha_composite(Image.new("RGBA", (cw, ch), (*MENU_BG_RGB, 255)), _scale_nn(area_stack, sc)), (pad * 3 + cw * 2, pad + 24))
    dc = ImageDraw.Draw(b_cmp)
    dc.text((pad, 8), "ORIGINAL World.png (Entire Orbital Station - Macro)", fill=(180, 195, 210, 255))
    dc.text((pad * 2 + cw, 8), f"NEW {area_label}_BackWall (3D-to-Pixel 7-Color Interior 2x)", fill=(255, 173, 82, 255))
    dc.text((pad * 3 + cw * 2, 8), f"NEW {area_label} FULL 5-LAYER INTERIOR STACK (F0)", fill=(255, 255, 255, 240))
    p_cmp = out_dir / f"master_{area_slug}_vs_world_png.png"
    b_cmp.save(p_cmp)
    paths["vs_world"] = p_cmp

    # 3. All 5 Area layers breakdown + +-6px maskless parallax stress test + Combined over Station BG (4x2 grid)
    st_bg = Image.alpha_composite(station_far.convert("RGBA"), station_mid.convert("RGBA"))
    items = [
        (f"1. {area_label}_BackWall (1f)", bw),
        (f"2. {area_label}_FX_Back (8f F0)", fxb),
        (f"3. {area_label}_Hero (8f F0)", hero),
        (f"4. {area_label}_FX_Front (8f F0)", fxf),
        (f"5. {area_label}_ForeArch (1f)", arch),
        ("6. Shift -6px (Maskless Test)", _composite_shifted_area(bw, fxb, hero, fxf, arch, -6)),
        ("7. Shift +6px (Maskless Test)", _composite_shifted_area(bw, fxb, hero, fxf, arch, +6)),
        ("8. Station + Area Combined", Image.alpha_composite(st_bg, area_stack)),
    ]
    cols, rows_n = 4, 2
    hdr = 20
    b_brk = Image.new("RGBA", (CANVAS_W * cols + pad * (cols + 1), (CANVAS_H + hdr) * rows_n + pad * (rows_n + 1)), (10, 13, 20, 255))
    db = ImageDraw.Draw(b_brk)
    cb1 = _checkerboard((CANVAS_W, CANVAS_H), cell=8)
    for idx, (label, img) in enumerate(items):
        c_i, r_i = idx % cols, idx // cols
        px = pad + c_i * (CANVAS_W + pad)
        py = pad + r_i * (CANVAS_H + hdr + pad)
        db.text((px, py + 2), label, fill=(210, 224, 238, 255))
        b_brk.paste(Image.alpha_composite(cb1, img.convert("RGBA")), (px, py + hdr))
        db.rectangle([px, py + hdr, px + CANVAS_W - 1, py + hdr + CANVAS_H - 1], outline=(60, 83, 107, 160))
    p_brk = out_dir / f"master_{area_slug}_5layers_breakdown.png"
    b_brk.save(p_brk)
    paths["breakdown"] = p_brk

    # 4. WorldScrollView 2-Card Horizontal Carousel Comparison (Neighbor Area | 240px gap | Current Area over SharedStationBG)
    if carousel_neighbor is not None:
        # Native scale 2x preview: two 270x480 cards separated by 80px native gap (= 240px at 3x WorldScrollView!)
        gap_nat = 80
        margin_nat = 40
        strip_w = margin_nat * 2 + CANVAS_W * 2 + gap_nat  # 700 native -> 1400 at 2x
        strip_h = CANVAS_H
        bg_strip = Image.new("RGBA", (strip_w, strip_h), (*MENU_BG_RGB, 255))
        # Tile full-bleed SharedStationBG seamlessly across entire horizontal strip
        for tx in range(0, strip_w, CANVAS_W):
            bg_strip.alpha_composite(st_bg, (tx, 0))
        bg_strip.alpha_composite(carousel_neighbor.convert("RGBA"), (margin_nat, 0))
        bg_strip.alpha_composite(area_stack, (margin_nat + CANVAS_W + gap_nat, 0))
        scaled_strip = _scale_nn(bg_strip, 2.0)

        b_car = Image.new("RGBA", (scaled_strip.width + pad * 2, scaled_strip.height + pad * 2 + 24), (10, 13, 20, 255))
        b_car.paste(scaled_strip, (pad, pad + 24))
        dcar = ImageDraw.Draw(b_car)
        dcar.text(
            (pad, 6),
            f"WORLDSCROLLVIEW HORIZONTAL CAROUSEL (2x): {neighbor_label}  <-- 240px Gap -->  {area_label.upper()} OVER SHARED STATION BG",
            fill=(255, 173, 82, 255),
        )
        p_car = out_dir / f"master_{area_slug}_carousel.png"
        b_car.save(p_car)
        paths["carousel"] = p_car

    return paths
