"""Shared Pixelsmith 1.5.1 authoring core for Puzzle 2D Runner Mode (CYBER-BREACH MATRIX).

Strictly lineless, binary alpha (0/255), exact 7-color World.png palette for all
colored layers, and 1-color pure white (#ffffff) for the static HUD emblem.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np
from PIL import Image, ImageDraw

from pixelsmith.grid import Grid, TRANSPARENT
from pixelsmith.palette import parse_hex

ROOT_DIR = Path(__file__).resolve().parents[1]
REPO_DIR = ROOT_DIR.parents[1]
UNITY_RUNNER_DIR = REPO_DIR / "Assets" / "Sprites" / "UI" / "Runner"

# Locked exact 7-color palette extracted from Assets/Sprites/UI/Element/Background/World.png
WORLD_PALETTE_7: Tuple[str, ...] = (
    "#111b2b",  # 0: C_VOID   - Deep Space Navy (interior cavities, recessed voids, far shadows - NEVER outer outline)
    "#253449",  # 1: C_DARK   - Dark Hull Slate (shaded right/under faces, far silhouettes)
    "#3c536b",  # 2: C_MID    - Mid Steel Blue (main left/front structural armor, cool beam falloff)
    "#71869a",  # 3: C_LIGHT  - Cool Light Steel (top-lit faces, mechanical bevels, distant ticks)
    "#a9b8c5",  # 4: C_SILVER - Bright Metallic Silver (sharp specular corner ridges, fast packet heads)
    "#42c6d9",  # 5: C_CYAN   - Xevyra Station Cyan (virtual core, glowing data grids, primary energy rays)
    "#c77b3e",  # 6: C_AMBER  - Industrial Warning Amber (breach alerts, intrusion chevrons, warning stripes)
)
STATIC_ICON_PALETTE: Tuple[str, ...] = ("#ffffff",)

C_VOID = 0
C_DARK = 1
C_MID = 2
C_LIGHT = 3
C_SILVER = 4
C_CYAN = 5
C_AMBER = 6

# Exact verified dimensions & MainMenu.unity mounting coordinates
BG_W, BG_H = 270, 480
CENTER_W, CENTER_H = 320, 320
ICON_W, ICON_H = 32, 32
FOCAL_X, FOCAL_Y = 135, 286  # Matches MainMenu.unity PortalIcon center (y_topdown ~ 1146 / 4)
NUM_FRAMES = 8
FRAME_DURATION_MS = 125  # 8 FPS seamless loop
MENU_BG_RGB: Tuple[int, int, int] = (23, 29, 43)  # #171d2b (Assets/Sprites/UI/Element/Background.png)

# Safe bands in 270x480 space matching MainMenu.unity
TOP_HUD_Y1 = 90
TEXT_BAND_Y0, TEXT_BAND_Y1 = 95, 205
TAB_BAR_Y0 = 408


class RunnerCanvas:
    """Strictly lineless, binary-alpha indexed 2D pixel canvas producing canonical `.pgrid` files.

    Intentionally omits any outer `add_outline` helper so lineless discipline is structurally enforced.
    """

    def __init__(
        self,
        width: int,
        height: int,
        palette_hex: Sequence[str],
        fill: int = TRANSPARENT,
    ) -> None:
        self.width = int(width)
        self.height = int(height)
        self.palette_hex = [h.lower() for h in palette_hex]
        if not self.palette_hex or len(self.palette_hex) > 16:
            raise ValueError(f"Palette length must be 1..16, got {len(self.palette_hex)}")
        self.palette_rgb = [parse_hex(h) for h in self.palette_hex]
        self.data = np.full((self.height, self.width), int(fill), dtype=np.int16)

    def copy(self) -> "RunnerCanvas":
        c = RunnerCanvas(self.width, self.height, self.palette_hex)
        c.data = self.data.copy()
        return c

    def in_bounds(self, x: int, y: int) -> bool:
        return 0 <= x < self.width and 0 <= y < self.height

    def pset(self, x: int, y: int, color: int) -> None:
        xi, yi = int(x), int(y)
        if 0 <= xi < self.width and 0 <= yi < self.height:
            self.data[yi, xi] = int(color)

    def pget(self, x: int, y: int) -> int:
        xi, yi = int(x), int(y)
        if 0 <= xi < self.width and 0 <= yi < self.height:
            return int(self.data[yi, xi])
        return TRANSPARENT

    def clear_rect(self, x: int, y: int, w: int, h: int) -> None:
        self.fill_rect(x, y, w, h, TRANSPARENT)

    def fill_rect(self, x: int, y: int, w: int, h: int, color: int) -> None:
        x0 = max(0, int(x))
        y0 = max(0, int(y))
        x1 = min(self.width, int(x + w))
        y1 = min(self.height, int(y + h))
        if x1 > x0 and y1 > y0:
            self.data[y0:y1, x0:x1] = int(color)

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
        """Draw a chamfered sci-fi rectangle. corners=(TL, TR, BR, BL)."""
        tl, tr, br, bl = corners
        c = max(0, int(chamfer))
        for dy in range(int(h)):
            left_cut = 0
            right_cut = 0
            if tl and dy < c:
                left_cut = max(left_cut, c - dy)
            if bl and dy >= h - c:
                left_cut = max(left_cut, c - (h - 1 - dy))
            if tr and dy < c:
                right_cut = max(right_cut, c - dy)
            if br and dy >= h - c:
                right_cut = max(right_cut, c - (h - 1 - dy))
            row_x0 = int(x) + left_cut
            row_x1 = int(x) + int(w) - right_cut
            if row_x1 > row_x0:
                self.fill_rect(row_x0, int(y) + dy, row_x1 - row_x0, 1, color)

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

    def line(self, x0: int, y0: int, x1: int, y1: int, color: int, thickness: int = 1) -> None:
        """Crisp Bresenham integer line with optional square thickness."""
        x0, y0, x1, y1 = int(round(x0)), int(round(y0)), int(round(x1)), int(round(y1))
        dx = abs(x1 - x0)
        dy = -abs(y1 - y0)
        sx = 1 if x0 < x1 else -1
        sy = 1 if y0 < y1 else -1
        err = dx + dy
        half = thickness // 2
        while True:
            if thickness <= 1:
                self.pset(x0, y0, color)
            else:
                self.fill_rect(x0 - half, y0 - half, thickness, thickness, color)
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy

    def line_dashed(
        self,
        x0: int,
        y0: int,
        x1: int,
        y1: int,
        color: int,
        dash: int = 4,
        gap: int = 3,
        phase: int = 0,
        thickness: int = 1,
    ) -> None:
        """Stepped pixel-art dashed line (useful for cyber grid & streaming conduits)."""
        x0, y0, x1, y1 = int(round(x0)), int(round(y0)), int(round(x1)), int(round(y1))
        dx = abs(x1 - x0)
        dy = -abs(y1 - y0)
        sx = 1 if x0 < x1 else -1
        sy = 1 if y0 < y1 else -1
        err = dx + dy
        period = max(1, dash + gap)
        step = phase % period
        half = thickness // 2
        while True:
            if step < dash:
                if thickness <= 1:
                    self.pset(x0, y0, color)
                else:
                    self.fill_rect(x0 - half, y0 - half, thickness, thickness, color)
            step = (step + 1) % period
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy

    def fill_poly(self, pts: Sequence[Tuple[float, float]], color: int) -> None:
        """Crisp scanline integer polygon fill (even-odd rule)."""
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

    def fill_ellipse(self, cx: float, cy: float, rx: float, ry: float, color: int) -> None:
        if rx <= 0 or ry <= 0:
            return
        x0 = max(0, int(math.floor(cx - rx - 1)))
        x1 = min(self.width - 1, int(math.ceil(cx + rx + 1)))
        y0 = max(0, int(math.floor(cy - ry - 1)))
        y1 = min(self.height - 1, int(math.ceil(cy + ry + 1)))
        yy, xx = np.ogrid[y0 : y1 + 1, x0 : x1 + 1]
        mask = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1.0
        sub = self.data[y0 : y1 + 1, x0 : x1 + 1]
        sub[mask] = int(color)

    def fill_circle(self, cx: float, cy: float, r: float, color: int) -> None:
        self.fill_ellipse(cx, cy, r, r, color)

    @staticmethod
    def iso_project(
        origin_x: float,
        origin_y: float,
        u: float,
        v: float,
        w: float,
        slope: float = 0.5,
    ) -> Tuple[float, float]:
        """True 2:1 pixel-art isometric projection: +u down-right, +v down-left, +w up."""
        sx = origin_x + (u - v)
        sy = origin_y + (u + v) * slope - w
        return (sx, sy)

    def draw_iso_box_3d(
        self,
        origin_x: float,
        origin_y: float,
        u0: float,
        v0: float,
        w0: float,
        du: float,
        dv: float,
        dw: float,
        top_c: int,
        left_c: int,
        right_c: int,
        ridge_c: Optional[int] = None,
        top_left_edge_c: Optional[int] = None,
        slope: float = 0.5,
    ) -> Dict[str, Tuple[float, float]]:
        """Draw a strictly lineless 3D isometric box from (u0..u0+du, v0..v0+dv, w0..w0+dw).

        Lighting follows World.png (top-left directional key):
        - Top face (w = w1): brightest (`top_c`), optional front-top `ridge_c` and top-left rim `top_left_edge_c`
        - Left-facing front face (u = u0..u1, v = v1): midtone (`left_c`)
        - Right-facing front face (u = u1, v = v0..v1): shaded (`right_c`)
        Zero dark wrapping outline!
        """
        u1, v1, w1 = u0 + du, v0 + dv, w0 + dw
        p = lambda uu, vv, ww: self.iso_project(origin_x, origin_y, uu, vv, ww, slope)

        t_back = p(u0, v0, w1)
        t_right = p(u1, v0, w1)
        t_front = p(u1, v1, w1)
        t_left = p(u0, v1, w1)

        b_right = p(u1, v0, w0)
        b_front = p(u1, v1, w0)
        b_left = p(u0, v1, w0)

        # Draw side faces first, then top face for crisp top-bevel dominance
        if dw > 0:
            self.fill_poly([t_left, t_front, b_front, b_left], left_c)
            self.fill_poly([t_front, t_right, b_right, b_front], right_c)
        self.fill_poly([t_back, t_right, t_front, t_left], top_c)

        if top_left_edge_c is not None:
            self.line(t_back[0], t_back[1], t_left[0], t_left[1], top_left_edge_c, 1)
            self.line(t_back[0], t_back[1], t_right[0], t_right[1], top_left_edge_c, 1)
        if ridge_c is not None:
            self.line(t_left[0], t_left[1], t_front[0], t_front[1], ridge_c, 1)
            if dw > 0:
                self.line(t_front[0], t_front[1], b_front[0], b_front[1], ridge_c, 1)

        return {
            "t_back": t_back,
            "t_right": t_right,
            "t_front": t_front,
            "t_left": t_left,
            "b_right": b_right,
            "b_front": b_front,
            "b_left": b_left,
        }

    def draw_iso_box_lineless(
        self,
        cx: float,
        cy: float,
        rx: float,
        ry: float,
        h: float,
        top_c: int,
        left_c: int,
        right_c: int,
        ridge_c: Optional[int] = None,
    ) -> None:
        """Convenience centered lineless diamond-top isometric block."""
        t_top = (cx, cy - ry)
        t_right = (cx + rx, cy)
        t_bot = (cx, cy + ry)
        t_left = (cx - rx, cy)
        b_right = (cx + rx, cy + h)
        b_bot = (cx, cy + ry + h)
        b_left = (cx - rx, cy + h)

        self.fill_poly([t_left, t_bot, b_bot, b_left], left_c)
        self.fill_poly([t_bot, t_right, b_right, b_bot], right_c)
        self.fill_poly([t_top, t_right, t_bot, t_left], top_c)
        if ridge_c is not None:
            self.line(t_left[0], t_left[1], t_bot[0], t_bot[1], ridge_c, 1)
            self.line(t_top[0], t_top[1], t_left[0], t_left[1], ridge_c, 1)

    def draw_bevel_panel_lineless(
        self,
        x: int,
        y: int,
        w: int,
        h: int,
        face_c: int,
        top_c: int,
        shadow_c: int,
        chamfer: int = 2,
    ) -> None:
        """Strictly lineless beveled sci-fi panel separated purely by plane-value breaks."""
        self.fill_chamfer_rect(x, y, w, h, chamfer, face_c)
        if w > chamfer * 2 + 2:
            self.hline(x + chamfer, x + w - chamfer - 1, y, top_c)
            self.hline(x + chamfer, x + w - chamfer - 1, y + h - 1, shadow_c)
        if h > chamfer * 2 + 2:
            self.vline(x, y + chamfer, y + h - chamfer - 1, top_c)
            self.vline(x + w - 1, y + chamfer, y + h - chamfer - 1, shadow_c)

    def draw_star_glint(self, cx: int, cy: int, arm: int, core_col: int, tip_col: int) -> None:
        """Crisp 4-point pixel sparkle."""
        self.pset(cx, cy, core_col)
        for d in range(1, arm + 1):
            c = core_col if d == 1 and arm >= 3 else tip_col
            self.pset(cx - d, cy, c)
            self.pset(cx + d, cy, c)
            self.pset(cx, cy - d, c)
            self.pset(cx, cy + d, c)

    def blit(self, other: "RunnerCanvas", ox: int = 0, oy: int = 0) -> None:
        """Blit opaque pixels from `other` onto this canvas at (ox, oy)."""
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


def pack_4x2_sheet(frames: Sequence[Image.Image]) -> Image.Image:
    """Pack exactly 8 equal-sized RGBA frames losslessly into a 4x2 grid (<= 2048px Android safe)."""
    if len(frames) != 8:
        raise ValueError(f"Expected 8 frames for 4x2 sheet, got {len(frames)}")
    w, h = frames[0].size
    sheet = Image.new("RGBA", (w * 4, h * 2), (0, 0, 0, 0))
    for idx, frame in enumerate(frames):
        if frame.size != (w, h):
            raise ValueError(f"Frame {idx} size {frame.size} != expected {(w, h)}")
        col = idx % 4
        row = idx // 4
        sheet.paste(frame.convert("RGBA"), (col * w, row * h))
    return sheet


def write_runner_visual_plan(
    asset_dir: Path,
    slug: str,
    width: int,
    height: int,
    palette_hex: Sequence[str],
    role: str,
    layer_id: str,
    animated: bool,
    silhouette_notes: str,
    motion_notes: str,
    surface_class: str = "metal",
) -> None:
    """Write a strict schema-valid `pixelsmith-visual-plan/1` contract."""
    pal = [h.lower() for h in palette_hex]
    is_mono = len(pal) == 1
    if is_mono:
        pal_roles = {"mid": [pal[0]], "highlight": [pal[0]]}
        key_color = pal[0]
        ambient_color = pal[0]
    else:
        pal_roles = {
            "shadow": [pal[0], pal[1]],
            "mid": [pal[2], pal[3]],
            "highlight": [pal[4]],
            "emissive": [pal[5], pal[6]],
        }
        key_color = pal[4]
        ambient_color = pal[1]

    payload = {
        "schema": "pixelsmith-visual-plan/1",
        "intent": {
            "subject": slug,
            "role": role,
            "viewing_scale": "1x",
            "canvas": [int(width), int(height)],
            "perspective": "isometric_3_4_lineless_ui",
            "focal_hierarchy": [layer_id],
            "hard_constraints": [
                f"Locked palette ({len(pal)} color(s)): {', '.join(pal)}",
                "Strictly lineless: zero dark outer wrapping outline",
                "Zero anti-aliasing and strictly binary alpha (0 or 255)",
                f"Canvas exact size {width}x{height}",
            ],
            "acceptance_criteria": [
                "Crisp per-pixel readability matching World.png architectural craft",
                "Zero edge clipping or unintended outline halo",
                "Clean separation for independent Unity parallax & Z-order tuning",
            ],
        },
        "planes": {
            "mode": "flat" if is_mono else "parallax",
            "depth_order": [layer_id],
            "depth_density": {
                layer_id: silhouette_notes,
            },
            "layer_roles": {
                layer_id: "props" if role != "ui_parallax_background" else "architecture",
            },
        },
        "anatomy": {
            "mode": "none",
            "reason": "Sci-fi architectural firewall matrix, digital energy conduits, or monochrome UI emblem",
        },
        "shape": {
            "silhouette_goal": silhouette_notes,
            "proportion_notes": f"Authored natively at {width}x{height} with clean negative space for MainMenu.unity RunnerOverlay",
            "negative_space_cues": "Calm runner text safe band y=95..205 on 270x480 layers; >=8px clean margin on 320x320 centerpiece",
            "key_readability_features": [
                "Strictly lineless plane-break form separation",
                "Harmonizes natively with World.png 7-color sci-fi palette over #171d2b menu backdrop",
            ],
        },
        "form": {
            "mode": "flat_cel" if is_mono else "volumetric_2d",
            "primary_masses": [layer_id],
            "plane_breaks": ["top_lit_face", "left_mid_face", "right_shadow_face", "recessed_core"]
            if not is_mono
            else ["silhouette_cutout"],
        },
        "materials": {
            f"{layer_id}_mat": {
                "surface_class": surface_class,
                "palette_hex": pal,
                "assigned_layers": [layer_id],
                "strict_palette": True,
                "palette_roles": pal_roles,
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "crisp_modular_architectural_clusters",
                    "allow_repetition": True,
                },
                "lighting_response": {
                    "response_type": "monochrome_ui_glyph" if is_mono else "lineless_directional_with_emissive",
                    "emissive": surface_class == "emissive",
                    "specular": not is_mono,
                },
            }
        },
        "palette_light": {
            "palette_source": "world_png_locked_7" if not is_mono else "ui_white_1_color",
            "light_dir": "top-left",
            "outline_mode": "lineless",
            "strict_palette": True,
            "value_hierarchy": "Pure #ffffff silhouette" if is_mono else "5 steel ramps (#111b2b..#a9b8c5) + #42c6d9 cyan data core + #c77b3e breach accents",
            "hue_shift_notes": "Matches Assets/Sprites/UI/Element/Background/World.png exact cool steel ramp",
            "lighting": {
                "sources": [
                    {
                        "id": "key_top_left",
                        "kind": "directional",
                        "role": "primary",
                        "direction": "top-left",
                        "elevation_deg": 45,
                        "intensity": 1.0,
                        "color": key_color,
                        "casts_shadow": False,
                        "affects_layers": [layer_id],
                    }
                ],
                "ambient": {"color": ambient_color, "intensity": 0.35},
                "atmospheric_perspective": {
                    "enabled": not is_mono,
                    "far_tint": ambient_color,
                    "contrast_falloff": "Far layers remain low contrast so centerpiece and HUD typography pop",
                },
            },
        },
        "pixel_grammar": {
            "cluster_strategy": "Form-following 2:1 isometric architectural planes, crisp specular ridges, and deliberate cyber micro-details",
            "dither_policy": "none",
            "no_dither_layers": [layer_id],
            "contour_rules": "Strictly lineless: zero outer wrapping dark ink outline",
            "intentional_clusters": [
                {
                    "label": f"{layer_id}_cyber_micro_details",
                    "layer_id": layer_id,
                    "kind": "particles",
                    "reason": "Deliberate floating debris shards, data packets, telemetry diodes, and energy sparks",
                }
            ],
        },
        "motion": {
            "mode": "animated" if animated else "none",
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
            "pixel_scale": f"1px canonical native resolution ({width}x{height})",
            "perspective": "3/4 isometric sci-fi cyber infiltration UI",
            "focal_hierarchy": [layer_id],
            "depth_structure": "Separated parallax stack: BG_Far -> Rays_Back -> BG_Mid -> Rays_Mid -> Centerpiece -> Rays_Front -> BG_Fore",
            "detail_density_rules": "High craft density on hero centerpiece and mid framing; restrained top text band y=95..205",
        },
    }
    write_json(asset_dir / "visual_plan.json", payload)


def write_runner_scene(
    asset_dir: Path,
    slug: str,
    width: int,
    height: int,
    palette_hex: Sequence[str],
    layer_id: str,
    layer_name: str,
    semantic_role: str,
    material_id: str,
    num_frames: int,
) -> None:
    """Write a strict `pixelsmith-scene/1` file for an independent Runner asset."""
    pal = [h.lower() for h in palette_hex]
    sources = [f"frames/f{i:02d}.pgrid" for i in range(num_frames)]
    scene = {
        "schema": "pixelsmith-scene/1",
        "name": slug,
        "canvas": {"width": int(width), "height": int(height)},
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
                "sources": sources,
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


def _scale_nn(img: Image.Image, factor: int) -> Image.Image:
    if factor == 1:
        return img.convert("RGBA")
    return img.convert("RGBA").resize((img.width * factor, img.height * factor), Image.Resampling.NEAREST)


def render_parity_composite(
    bg_far: Image.Image,
    bg_mid: Image.Image,
    bg_fore: Image.Image,
    rays_back: Image.Image,
    rays_mid: Image.Image,
    rays_fore: Image.Image,
    centerpiece: Image.Image,
    half_res: bool = False,
    show_hud_guides: bool = False,
) -> Image.Image:
    """Render exact in-game screen parity composite over MainMenu's #171d2b backdrop.

    Full-res (1080x1920): 270x480 layers scaled 4x, 320x320 centerpiece scaled 2x at (540, 1144).
    Half-res (540x960):   270x480 layers scaled 2x, 320x320 centerpiece scaled 1x at (270, 572).
    """
    bg_scale = 2 if half_res else 4
    c_scale = 1 if half_res else 2
    out_w, out_h = BG_W * bg_scale, BG_H * bg_scale

    comp = Image.new("RGBA", (out_w, out_h), (*MENU_BG_RGB, 255))

    def over_bg(layer: Image.Image) -> None:
        nonlocal comp
        comp = Image.alpha_composite(comp, _scale_nn(layer, bg_scale))

    # Back -> Front Z-order stack
    over_bg(bg_far)
    over_bg(rays_back)
    over_bg(bg_mid)
    over_bg(rays_mid)

    # Centerpiece centered at (FOCAL_X * bg_scale, FOCAL_Y * bg_scale)
    c_img = _scale_nn(centerpiece, c_scale)
    cx = FOCAL_X * bg_scale - c_img.width // 2
    cy = FOCAL_Y * bg_scale - c_img.height // 2
    c_layer = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    c_layer.paste(c_img, (cx, cy))
    comp = Image.alpha_composite(comp, c_layer)

    over_bg(rays_fore)
    over_bg(bg_fore)

    if show_hud_guides:
        overlay = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
        d = ImageDraw.Draw(overlay)
        s = bg_scale
        # Top HUD (Stats + SideButtons)
        d.rectangle([0, 0, out_w - 1, TOP_HUD_Y1 * s], fill=(0, 0, 0, 75), outline=(169, 184, 197, 150))
        d.text((12, 10), "TOP HUD (Stats / SideButtons)", fill=(220, 230, 240, 210))
        # Runner 4-line text stack (y=95..205)
        d.rectangle(
            [18 * s, TEXT_BAND_Y0 * s, (BG_W - 18) * s, TEXT_BAND_Y1 * s],
            outline=(255, 255, 255, 160),
            width=1,
        )
        d.text((out_w // 2 - 42, (TEXT_BAND_Y0 + 12) * s), "RUNNER", fill=(255, 255, 255, 235))
        d.text((out_w // 2 - 64, (TEXT_BAND_Y0 + 46) * s), "<-> BEST DEPTH <->", fill=(255, 255, 255, 215))
        d.text((out_w // 2 - 46, (TEXT_BAND_Y0 + 68) * s), "== FLOOR 1 ==", fill=(66, 198, 217, 235))
        d.text((out_w // 2 - 22, (TEXT_BAND_Y0 + 88) * s), "1000", fill=(255, 255, 255, 235))
        # PortalIcon 640x640 (2x) target box
        d.rectangle([cx, cy, cx + c_img.width - 1, cy + c_img.height - 1], outline=(66, 198, 217, 130), width=1)
        # Bottom TabBar (y=408..480)
        d.rectangle([0, TAB_BAR_Y0 * s, out_w - 1, out_h - 1], fill=(0, 0, 0, 90), outline=(169, 184, 197, 150))
        d.text((12, TAB_BAR_Y0 * s + 10), "BOTTOM TAB BAR", fill=(220, 230, 240, 210))
        comp = Image.alpha_composite(comp, overlay)

    return comp


def _checkerboard(size: Tuple[int, int], cell: int = 8) -> Image.Image:
    w, h = size
    yy, xx = np.indices((h, w))
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    even = ((xx // cell) + (yy // cell)) % 2 == 0
    arr[even] = (24, 30, 42, 255)
    arr[~even] = (34, 42, 56, 255)
    return Image.fromarray(arr, "RGBA")


def render_master_review_boards(layers: Dict[str, Image.Image], out_dir: Path) -> Dict[str, Path]:
    """Generate comprehensive Master Frame 0 visual review boards for human sign-off."""
    out_dir.mkdir(parents=True, exist_ok=True)
    paths: Dict[str, Path] = {}

    # 1. Clean & HUD-guided 540x960 parity composites side-by-side
    comp_clean = render_parity_composite(
        layers["bg_far"],
        layers["bg_mid"],
        layers["bg_fore"],
        layers["rays_back"],
        layers["rays_mid"],
        layers["rays_front"],
        layers["centerpiece"],
        half_res=True,
        show_hud_guides=False,
    )
    comp_hud = render_parity_composite(
        layers["bg_far"],
        layers["bg_mid"],
        layers["bg_fore"],
        layers["rays_back"],
        layers["rays_mid"],
        layers["rays_front"],
        layers["centerpiece"],
        half_res=True,
        show_hud_guides=True,
    )
    pad = 16
    pair_board = Image.new("RGBA", (comp_clean.width * 2 + pad * 3, comp_clean.height + pad * 2 + 24), (10, 13, 20, 255))
    pair_board.paste(comp_clean, (pad, pad + 24))
    pair_board.paste(comp_hud, (pad * 2 + comp_clean.width, pad + 24))
    d = ImageDraw.Draw(pair_board)
    d.text((pad, 8), "STACKED PARITY COMPOSITE (2x BG/Rays + 1x Centerpiece over #171d2b)", fill=(200, 215, 230, 255))
    d.text((pad * 2 + comp_clean.width, 8), "WITH MAINMENU.UNITY HUD & TEXT SAFE ZONES", fill=(66, 198, 217, 255))
    p_comp = out_dir / "master_composite_parity.png"
    pair_board.save(p_comp)
    paths["composite"] = p_comp

    # 2. Centerpiece 320x320 close-up (1x on #171d2b + 2x on checkerboard)
    cp = layers["centerpiece"].convert("RGBA")
    cp_1x_bg = Image.alpha_composite(Image.new("RGBA", cp.size, (*MENU_BG_RGB, 255)), cp)
    cp_2x = _scale_nn(cp, 2)
    cp_2x_cb = Image.alpha_composite(_checkerboard(cp_2x.size, cell=12), cp_2x)
    cp_board = Image.new("RGBA", (cp_1x_bg.width + cp_2x_cb.width + pad * 3, cp_2x_cb.height + pad * 2 + 24), (10, 13, 20, 255))
    cp_board.paste(cp_1x_bg, (pad, pad + 24 + (cp_2x_cb.height - cp_1x_bg.height) // 2))
    cp_board.paste(cp_2x_cb, (pad * 2 + cp_1x_bg.width, pad + 24))
    dc = ImageDraw.Draw(cp_board)
    dc.text((pad, 8), "CENTERPIECE 320x320 (1x over #171d2b)", fill=(200, 215, 230, 255))
    dc.text((pad * 2 + cp_1x_bg.width, 8), "CENTERPIECE 2x ZOOM (640x640 target parity, lineless alpha check)", fill=(66, 198, 217, 255))
    p_cp = out_dir / "master_centerpiece_closeup.png"
    cp_board.save(p_cp)
    paths["centerpiece"] = p_cp

    # 3. 6-panel separated BG + Rays breakdown (3 cols x 2 rows over #171d2b)
    order = [
        ("bg_far", "1. BG_Far (Static)"),
        ("bg_mid", "2. BG_Mid (Static)"),
        ("bg_fore", "3. BG_Fore (Static)"),
        ("rays_back", "4. Rays_Back (F0)"),
        ("rays_mid", "5. Rays_Mid (F0)"),
        ("rays_front", "6. Rays_Front (F0)"),
    ]
    cw, ch = BG_W, BG_H
    header_h = 22
    grid_w = cw * 3 + pad * 4
    grid_h = (ch + header_h) * 2 + pad * 3
    grid_board = Image.new("RGBA", (grid_w, grid_h), (10, 13, 20, 255))
    dg = ImageDraw.Draw(grid_board)
    for idx, (key, title) in enumerate(order):
        col = idx % 3
        row = idx // 3
        px = pad + col * (cw + pad)
        py = pad + row * (ch + header_h + pad)
        dg.text((px, py + 2), title, fill=(210, 224, 238, 255))
        cell_bg = Image.new("RGBA", (cw, ch), (*MENU_BG_RGB, 255))
        cell_img = Image.alpha_composite(cell_bg, layers[key].convert("RGBA"))
        grid_board.paste(cell_img, (px, py + header_h))
        dg.rectangle([px, py + header_h, px + cw - 1, py + header_h + ch - 1], outline=(60, 83, 107, 160))
    p_grid = out_dir / "master_6layers_breakdown.png"
    grid_board.save(p_grid)
    paths["layers_6panel"] = p_grid

    # 4. StaticIcon 32x32 preview (1x, 4x, 8x)
    ic = layers["static_icon"].convert("RGBA")
    ic_1 = Image.alpha_composite(Image.new("RGBA", ic.size, (*MENU_BG_RGB, 255)), ic)
    ic_4 = Image.alpha_composite(Image.new("RGBA", (128, 128), (*MENU_BG_RGB, 255)), _scale_nn(ic, 4))
    ic_8 = Image.alpha_composite(_checkerboard((256, 256), cell=16), _scale_nn(ic, 8))
    ic_board = Image.new("RGBA", (32 + 128 + 256 + pad * 4, 256 + pad * 2 + 24), (10, 13, 20, 255))
    ic_board.paste(ic_1, (pad, pad + 24 + 112))
    ic_board.paste(ic_4, (pad * 2 + 32, pad + 24 + 64))
    ic_board.paste(ic_8, (pad * 3 + 32 + 128, pad + 24))
    di = ImageDraw.Draw(ic_board)
    di.text((pad, 8), "STATIC ICON 32x32 (#ffffff 1-color): 1x  |  4x on #171d2b  |  8x checkerboard", fill=(255, 255, 255, 240))
    p_icon = out_dir / "master_static_icon.png"
    ic_board.save(p_icon)
    paths["static_icon"] = p_icon

    return paths
