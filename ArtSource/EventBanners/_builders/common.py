"""Shared Pixelsmith authoring utilities for Xevyra Event Banners.

All outputs are strictly indexed (exact 7-color locked palette, binary alpha)
and written in canonical `pixelsmith-grid v1` (.pgrid) plus declarative
`pixelsmith-scene/1` and `pixelsmith-visual-plan/1` JSON contracts.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Sequence, Tuple

import numpy as np
from PIL import Image

from pixelsmith.grid import Grid, TRANSPARENT
from pixelsmith.palette import parse_hex

ROOT_DIR = Path(__file__).resolve().parents[1]
REPO_DIR = ROOT_DIR.parents[1]
UNITY_EVENTS_DIR = REPO_DIR / "Assets" / "Sprites" / "UI" / "Events"

BG_W, BG_H = 180, 100
SUB_W, SUB_H = 100, 100
SUB_OFFSET_X = (BG_W - SUB_W) // 2  # 40
SUB_OFFSET_Y = (BG_H - SUB_H) // 2  # 0
NUM_FRAMES = 7
FRAME_DURATION_MS = 130  # ~7.7 FPS, 910ms seamless loop


class PixelCanvas:
    """Integer-indexed 2D pixel canvas producing exact `.pgrid` files."""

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
        self.palette_rgb = [parse_hex(h) for h in self.palette_hex]
        if len(self.palette_hex) != 7:
            raise ValueError(f"Expected exactly 7 colors, got {len(self.palette_hex)}")
        self.data = np.full((self.height, self.width), int(fill), dtype=np.int16)

    def copy(self) -> "PixelCanvas":
        c = PixelCanvas(self.width, self.height, self.palette_hex)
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

    def fill_rect(self, x: int, y: int, w: int, h: int, color: int) -> None:
        x0 = max(0, int(x))
        y0 = max(0, int(y))
        x1 = min(self.width, int(x + w))
        y1 = min(self.height, int(y + h))
        if x1 > x0 and y1 > y0:
            self.data[y0:y1, x0:x1] = int(color)

    def stroke_rect(self, x: int, y: int, w: int, h: int, color: int) -> None:
        if w <= 0 or h <= 0:
            return
        self.fill_rect(x, y, w, 1, color)
        self.fill_rect(x, y + h - 1, w, 1, color)
        self.fill_rect(x, y, 1, h, color)
        self.fill_rect(x + w - 1, y, 1, h, color)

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
        for dy in range(h):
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
            row_x0 = x + left_cut
            row_x1 = x + w - right_cut
            if row_x1 > row_x0:
                self.fill_rect(row_x0, y + dy, row_x1 - row_x0, 1, color)

    def hline(self, x0: int, x1: int, y: int, color: int) -> None:
        if x0 > x1:
            x0, x1 = x1, x0
        self.fill_rect(x0, y, x1 - x0 + 1, 1, color)

    def vline(self, x: int, y0: int, y1: int, color: int) -> None:
        if y0 > y1:
            y0, y1 = y1, y0
        self.fill_rect(x, y0, 1, y1 - y0 + 1, color)

    def line(self, x0: int, y0: int, x1: int, y1: int, color: int, thickness: int = 1) -> None:
        """Bresenham integer line with optional square brush thickness."""
        x0, y0, x1, y1 = int(x0), int(y0), int(x1), int(y1)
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

    def fill_poly(self, pts: Sequence[Tuple[float, float]], color: int) -> None:
        """Crisp integer scanline polygon fill (even-odd rule)."""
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
        for y in range(y0, y1 + 1):
            dy = (y - cy) / ry
            for x in range(x0, x1 + 1):
                dx = (x - cx) / rx
                if dx * dx + dy * dy <= 1.0:
                    self.data[y, x] = int(color)

    def fill_circle(self, cx: float, cy: float, r: float, color: int) -> None:
        self.fill_ellipse(cx, cy, r, r, color)

    def draw_tilted_ring(
        self,
        cx: float,
        cy: float,
        rx: float,
        ry: float,
        tilt_deg: float,
        color_outer: int,
        color_inner: Optional[int] = None,
        half: str = "both",
        thickness: float = 1.6,
        highlight_angles: Sequence[Tuple[float, float, int]] = (),
        steps: int = 240,
    ) -> None:
        """Draw a crisp 3D tilted elliptical energy ring.

        half: 'back' (sin(t) < 0), 'front' (sin(t) >= 0), or 'both'.
        highlight_angles: list of (start_deg, end_deg, color_index) along param t.
        """
        rad = math.radians(tilt_deg)
        ca, sa = math.cos(rad), math.sin(rad)
        for i in range(steps):
            t = (2.0 * math.pi * i) / steps
            st = math.sin(t)
            ct = math.cos(t)
            if half == "back" and st >= 0.0:
                continue
            if half == "front" and st < 0.0:
                continue
            lx = rx * ct
            ly = ry * st
            px = int(round(cx + lx * ca - ly * sa))
            py = int(round(cy + lx * sa + ly * ca))
            deg = (math.degrees(t)) % 360.0
            col = color_outer
            for a0, a1, hc in highlight_angles:
                if a0 <= a1:
                    hit = a0 <= deg <= a1
                else:
                    hit = deg >= a0 or deg <= a1
                if hit:
                    col = hc
                    break
            if thickness >= 2.0:
                self.pset(px, py, col)
                self.pset(px, py + 1, color_inner if color_inner is not None else col)
            else:
                self.pset(px, py, col)
                if color_inner is not None and st >= 0.0:
                    self.pset(px, py + 1, color_inner)

    def draw_star_glint(self, cx: int, cy: int, arm: int, core_col: int, tip_col: int) -> None:
        """Crisp pixel-art 4-point sparkle/glint."""
        self.pset(cx, cy, core_col)
        for d in range(1, arm + 1):
            c = core_col if d == 1 and arm >= 3 else tip_col
            self.pset(cx - d, cy, c)
            self.pset(cx + d, cy, c)
            self.pset(cx, cy - d, c)
            self.pset(cx, cy + d, c)

    def add_outline(
        self,
        outline_color: int,
        connectivity: int = 4,
        ignore_colors: Sequence[int] = (),
    ) -> None:
        """Add a crisp 1px outline around opaque pixels into transparent pixels."""
        src = self.data.copy()
        opaque = src >= 0
        if ignore_colors:
            for ic in ignore_colors:
                opaque &= src != ic
        offsets = [(-1, 0), (1, 0), (0, -1), (0, 1)]
        if connectivity == 8:
            offsets += [(-1, -1), (1, -1), (-1, 1), (1, 1)]
        outline_mask = np.zeros_like(opaque)
        for dx, dy in offsets:
            shifted = np.zeros_like(opaque)
            x_src0 = max(0, -dx)
            x_src1 = self.width - max(0, dx)
            y_src0 = max(0, -dy)
            y_src1 = self.height - max(0, dy)
            x_dst0 = max(0, dx)
            x_dst1 = self.width - max(0, -dx)
            y_dst0 = max(0, dy)
            y_dst1 = self.height - max(0, -dy)
            shifted[y_dst0:y_dst1, x_dst0:x_dst1] = opaque[y_src0:y_src1, x_src0:x_src1]
            outline_mask |= shifted
        outline_mask &= src < 0
        self.data[outline_mask] = int(outline_color)

    def blit(self, other: "PixelCanvas", ox: int = 0, oy: int = 0) -> None:
        """Blit opaque pixels from `other` onto this canvas at (ox, oy)."""
        for y in range(other.height):
            dy = y + oy
            if dy < 0 or dy >= self.height:
                continue
            row = other.data[y]
            for x in range(other.width):
                dx = x + ox
                if 0 <= dx < self.width and row[x] >= 0:
                    self.data[dy, dx] = row[x]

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


def write_brief(
    banner_dir: Path,
    description: str,
    palette_hex: Sequence[str],
    size: str = "180x100",
) -> None:
    payload = {
        "description": description,
        "guidance": {
            "camera_view": "front",
            "direction": "south",
            "outline": "lineless",
            "detail": "high",
        },
        "init_image": "none",
        "general": {
            "output": "new_file",
            "remove_background": "no",
            "size": size,
            "palette": ",".join(palette_hex),
            "ppu": 100,
        },
        "animation": {
            "type": "idle",
            "style": "limited",
            "playback": "loop",
            "frames": NUM_FRAMES,
            "fps": 8,
            "inbetweens": 0,
        },
    }
    write_json(banner_dir / "brief.json", payload)


def write_visual_plan(
    banner_dir: Path,
    subject_name: str,
    palette_hex: Sequence[str],
    bg_role_notes: str,
    subject_role_notes: str,
    light_dir: str = "top-left",
) -> None:
    """Write a strict schema-valid pixelsmith-visual-plan/1 contract."""
    pal = [h.lower() for h in palette_hex]
    payload = {
        "schema": "pixelsmith-visual-plan/1",
        "intent": {
            "subject": subject_name,
            "role": "ui_event_banner",
            "viewing_scale": "1x",
            "canvas": [BG_W, BG_H],
            "perspective": "front_2d_parallax_banner",
            "focal_hierarchy": ["subject", "background"],
            "hard_constraints": [
                "Exact 7-color indexed palette across background and subject combined",
                "Zero anti-aliasing and zero partial alpha (alpha strictly 0 or 255)",
                "Background 180x100 full opaque rectangle; Subject cropped 100x100 transparent",
                "7-frame closed seamless loop at 130ms per frame",
            ],
            "acceptance_criteria": [
                "Subject silhouette reads cleanly at 1x zoom over background",
                "Background micro-animations feel varied and alive without competing with subject",
                "Zero loop-seam snap-back between frame 6 and frame 0",
            ],
        },
        "planes": {
            "mode": "layered",
            "depth_order": ["background", "subject"],
            "depth_density": {
                "background": "low-to-medium atmospheric contrast, calmer center cradle behind subject",
                "subject": "focal high-contrast volumetric clusters and crisp specular highlights",
            },
            "layer_roles": {
                "background": "architecture",
                "subject": "props",
            },
        },
        "anatomy": {
            "mode": "none",
            "reason": "Iconic sci-fi banner centerpiece prop/orb rather than skeletal humanoid",
        },
        "shape": {
            "silhouette_goal": subject_role_notes,
            "proportion_notes": "Subject occupies ~70-80px inside 100x100 transparent frame with >=6px safe motion margin",
            "negative_space_cues": bg_role_notes,
            "key_readability_features": [
                "Lineless high-contrast silhouette separated cleanly by value and warm-vs-cool hue contrast",
                "Warm or neon emissive subject focal palette contrasting cool low-contrast background",
            ],
        },
        "form": {
            "mode": "volumetric_2d",
            "primary_masses": ["background_architecture_frame", "centered_hero_subject"],
            "plane_breaks": ["top_lit_bevel", "front_face", "side_shadow", "under_core_shadow"],
        },
        "materials": {
            "bg_environment": {
                "surface_class": "metal",
                "palette_hex": pal,
                "assigned_layers": ["background"],
                "strict_palette": False,
                "palette_roles": {
                    "shadow": [pal[0], pal[1]],
                    "mid": [pal[2]],
                    "highlight": [pal[3]],
                    "micro_emissive": [pal[5], pal[6]],
                },
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "medium_structural_plates",
                    "allow_repetition": True,
                },
                "lighting_response": {
                    "response_type": "matte_metallic_low_contrast",
                    "emissive": False,
                    "notes": "Keeps background atmospheric and recessive per VR-005",
                },
            },
            "subject_hero": {
                "surface_class": "emissive",
                "palette_hex": pal,
                "assigned_layers": ["subject"],
                "strict_palette": False,
                "palette_roles": {
                    "outline": [pal[0]],
                    "shadow": [pal[4]],
                    "mid": [pal[5]],
                    "highlight": [pal[6]],
                },
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "crisp_volumetric_clusters",
                    "allow_repetition": False,
                },
                "lighting_response": {
                    "response_type": "volumetric_with_emissive_core",
                    "emissive": True,
                    "specular": True,
                },
            },
        },
        "palette_light": {
            "palette_source": "locked_7_color_banner_palette",
            "light_dir": light_dir,
            "outline_mode": "lineless",
            "strict_palette": True,
            "value_hierarchy": "BG uses cool low-mid values (0..3) + sparse micro-LEDs; Subject dominates vivid focal ramp (4..6) anchored by ink (0)",
            "hue_shift_notes": "Cool shifted dark shadows into vibrant warm/neon lit faces and crisp near-white specular apex",
            "lighting": {
                "sources": [
                    {
                        "id": "key_top_left",
                        "kind": "directional",
                        "role": "primary",
                        "direction": light_dir,
                        "elevation_deg": 45,
                        "intensity": 1.0,
                        "color": pal[6],
                        "casts_shadow": False,
                        "affects_layers": ["background", "subject"],
                    },
                    {
                        "id": "subject_emissive_core",
                        "kind": "emissive",
                        "role": "local",
                        "position": [90, 50],
                        "intensity": 1.2,
                        "color": pal[5],
                        "affects_layers": ["subject"],
                    },
                ],
                "ambient": {"color": pal[1], "intensity": 0.35},
                "atmospheric_perspective": {
                    "enabled": True,
                    "far_tint": pal[1],
                    "contrast_falloff": "far background planes remain low contrast so foreground subject pops",
                },
            },
        },
        "pixel_grammar": {
            "cluster_strategy": "Form-following volumetric pixel clusters with crisp bevel highlights and purposeful 1px glints/stars",
            "dither_policy": "none",
            "no_dither_layers": ["background", "subject"],
            "contour_rules": "Lineless pixel art: clean value/hue plane edges with zero dark ink outer outlines on both subject and background",
            "intentional_clusters": [
                {
                    "label": "bg_micro_particles_and_leds",
                    "layer_id": "background",
                    "kind": "particles",
                    "reason": "Deliberate 1-3px ambient motes, stars, indicator LEDs, and speed streaks",
                },
                {
                    "label": "subject_orbiting_sparks_and_shards",
                    "layer_id": "subject",
                    "kind": "sparks",
                    "reason": "Deliberate orbiting glints, plasma sparks, and floating cracked shards around subject",
                },
            ],
        },
        "motion": {
            "mode": "animated",
            "action_intent": "Hero subject performs calm idle levitation/pulse while background plays varied low-contrast ambient micro-animations across 7 seamless frames",
            "motion_hierarchy": {
                "focal_layers": ["subject"],
                "primary_movers": ["subject"],
                "ambient_movers": ["background"],
                "quiet_layers": [],
                "exempt_layers": [],
            },
        },
        "scene_coherence": {
            "pixel_scale": "1px canonical native UI banner resolution (180x100 BG, 100x100 Subject)",
            "perspective": "Front-facing symmetrical sci-fi showcase card",
            "focal_hierarchy": ["subject", "background"],
            "depth_structure": "Far cosmic/shaft void -> Mid bulkhead structures -> Centered foreground subject",
            "detail_density_rules": "Medium structural detail on outer BG walls; calm cradle behind center subject; rich focal craft on subject",
        },
    }
    write_json(banner_dir / "visual_plan.json", payload)


def write_banner_scenes(
    banner_dir: Path,
    slug: str,
    palette_hex: Sequence[str],
    num_frames: int = NUM_FRAMES,
) -> None:
    """Write independent background, subject, and composite `scene.json` files."""
    pal = [h.lower() for h in palette_hex]
    bg_sources = [f"frames/f{i:02d}.pgrid" for i in range(num_frames)]
    sub_sources = [f"frames/f{i:02d}.pgrid" for i in range(num_frames)]

    bg_scene = {
        "schema": "pixelsmith-scene/1",
        "name": f"{slug}_bg",
        "canvas": {"width": BG_W, "height": BG_H},
        "color_mode": "indexed",
        "palette": pal,
        "frames": num_frames,
        "duration_ms": FRAME_DURATION_MS,
        "loop": True,
        "direction": "forward",
        "layers": [
            {
                "id": "background",
                "name": "Background",
                "kind": "sprite",
                "z": 0,
                "opacity": 255,
                "blend_mode": "normal",
                "sources": bg_sources,
                "semantic_role": "architecture",
                "material": "bg_environment",
                "connectivity_policy": "scatter",
                "allow_holes": True,
                "allow_manual_continuous_patches": True,
                "strict_palette": True,
            }
        ],
    }

    sub_scene = {
        "schema": "pixelsmith-scene/1",
        "name": f"{slug}_subject",
        "canvas": {"width": SUB_W, "height": SUB_H},
        "color_mode": "indexed",
        "palette": pal,
        "frames": num_frames,
        "duration_ms": FRAME_DURATION_MS,
        "loop": True,
        "direction": "forward",
        "layers": [
            {
                "id": "subject",
                "name": "Subject",
                "kind": "sprite",
                "z": 0,
                "opacity": 255,
                "blend_mode": "normal",
                "sources": sub_sources,
                "semantic_role": "props",
                "material": "subject_hero",
                "connectivity_policy": "scatter",
                "allow_holes": True,
                "allow_manual_continuous_patches": True,
                "strict_palette": True,
            }
        ],
    }

    comp_scene = {
        "schema": "pixelsmith-scene/1",
        "name": f"{slug}_composite",
        "canvas": {"width": BG_W, "height": BG_H},
        "color_mode": "indexed",
        "palette": pal,
        "frames": num_frames,
        "duration_ms": FRAME_DURATION_MS,
        "loop": True,
        "direction": "forward",
        "layers": [
            {
                "id": "background",
                "name": "Background",
                "kind": "sprite",
                "z": 0,
                "opacity": 255,
                "blend_mode": "normal",
                "offset": [0, 0],
                "sources": [f"background/frames/f{i:02d}.pgrid" for i in range(num_frames)],
                "semantic_role": "architecture",
                "material": "bg_environment",
                "connectivity_policy": "scatter",
                "allow_holes": True,
                "allow_manual_continuous_patches": True,
                "strict_palette": True,
            },
            {
                "id": "subject",
                "name": "Subject",
                "kind": "sprite",
                "z": 10,
                "opacity": 255,
                "blend_mode": "normal",
                "offset": [SUB_OFFSET_X, SUB_OFFSET_Y],
                "sources": [f"subject/frames/f{i:02d}.pgrid" for i in range(num_frames)],
                "semantic_role": "props",
                "material": "subject_hero",
                "connectivity_policy": "scatter",
                "allow_holes": True,
                "allow_manual_continuous_patches": True,
                "strict_palette": True,
            },
        ],
    }

    write_json(banner_dir / "background" / "scene.json", bg_scene)
    write_json(banner_dir / "subject" / "scene.json", sub_scene)
    write_json(banner_dir / "composite_scene.json", comp_scene)


def render_master_review_board(
    bg_canvas: PixelCanvas,
    sub_canvas: PixelCanvas,
    out_path: Path,
    scale: int = 4,
) -> None:
    """Create a clean zoomed inspection board: [Background 180x100 | Subject 100x100 | Composite 180x100]."""
    comp = bg_canvas.copy()
    comp.blit(sub_canvas, SUB_OFFSET_X, SUB_OFFSET_Y)

    bg_img = bg_canvas.to_grid().to_image(scale)
    sub_img = sub_canvas.to_grid().to_image(scale)
    comp_img = comp.to_grid().to_image(scale)

    # Checkerboard backdrop behind transparent Subject preview ONLY for human inspection board
    cb = Image.new("RGBA", sub_img.size, (26, 30, 38, 255))
    cb_arr = np.array(cb)
    cell = max(4, scale * 4)
    yy, xx = np.indices((sub_img.height, sub_img.width))
    mask = ((xx // cell) + (yy // cell)) % 2 == 1
    cb_arr[mask] = (38, 43, 54, 255)
    sub_on_cb = Image.alpha_composite(Image.fromarray(cb_arr, "RGBA"), sub_img)

    pad = 16
    total_w = bg_img.width + sub_img.width + comp_img.width + pad * 4
    total_h = max(bg_img.height, sub_img.height, comp_img.height) + pad * 2
    board = Image.new("RGBA", (total_w, total_h), (12, 14, 18, 255))
    board.paste(bg_img, (pad, pad))
    board.paste(sub_on_cb, (pad * 2 + bg_img.width, pad))
    board.paste(comp_img, (pad * 3 + bg_img.width + sub_img.width, pad))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    board.save(out_path)
