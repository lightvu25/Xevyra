"""Pixelsmith builder for Deliverable 1 — Xevyra itch.io Animated Cover Icon (126x100 -> 5x -> 630x500).

Pure 32px-PPU Animated Icon (ZERO text!):
  - Native canvas: 126x100 (exact 5x nearest-neighbor -> 630x500).
  - Layer 0 (`far_bg`, animated 8f): Recessed Xevyra lab corridor backwall (32px tile period,
    echoing Background Lab.png) parallax-scrolling smoothly left at -4px/frame (32px seamless loop).
  - Layer 1 (`walls`, animated 8f): Top (y=0..31, exact 32px) & bottom (y=68..99, exact 32px)
    beveled Xevyra station maze walls (64px modular 2-tile period, echoing WallTile.png &
    Area01_Lab_BackWall.png) scrolling smoothly left at -8px/frame (64px seamless loop), plus
    corridor cyan reflection glow under the sliding hero.
  - Layer 2 (`hero`, animated 8f): Authentic 32x32 Subject G-0 (true 1:1 scale & silhouette from
    Assets/Sprites/Entities/Ex01.png Frame 1) perpetually sliding rightwards with blazing
    cyan/teal kinetic speed trail & rippling plasma flames.

Strictly 100% lineless, top-left directional light, canonical Xevyra palette, binary alpha.
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from itch_common import (  # noqa: E402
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
    COVER_DURATION_MS,
    COVER_FRAMES,
    COVER_H,
    COVER_SCALE,
    COVER_W,
    ROOT_DIR,
    XEVYRA_PALETTE_11,
    PixelCanvas,
    draw_ex01_sliding_32x32,
    write_json,
)

SLUG = "xevyra_itch_cover"


def _build_far_lab_tile_32x36() -> PixelCanvas:
    """Build one seamlessly tileable 32x36 recessed lab backwall module (Background Lab.png DNA)."""
    t = PixelCanvas(32, 36, XEVYRA_PALETTE_11, fill=C_VOID)

    # Recessed deep navy backwall armor panels (low-contrast so 32x32 hero pops!)
    t.fill_rect(1, 2, 14, 15, C_NAVY)
    t.fill_rect(17, 2, 14, 15, C_NAVY)
    t.fill_rect(1, 19, 14, 15, C_NAVY)
    t.fill_rect(17, 19, 14, 15, C_NAVY)

    # Subtle top-left bevel catchlights on recessed panels (very quiet value: C_DARK_STEEL)
    for px, py in [(1, 2), (17, 2), (1, 19), (17, 19)]:
        t.hline(px, px + 13, py, C_DARK_STEEL)
        t.vline(px, py, py + 14, C_DARK_STEEL)

    # Vertical industrial conduit pipe running cleanly down seam x=15..16
    t.fill_rect(15, 0, 2, 36, C_DARK_STEEL)
    t.fill_rect(14, 15, 4, 6, C_STEEL)
    t.hline(14, 17, 15, C_LIGHT_STEEL)
    t.hline(14, 17, 20, C_NAVY)

    # Cooling louver vent recessed into upper-left panel (x=4..11, y=5..13)
    t.fill_rect(4, 5, 8, 9, C_VOID)
    for ly in (6, 8, 10, 12):
        t.hline(5, 10, ly, C_DARK_STEEL)

    # Horizontal subtle lab light strip inside lower-right panel (echoing Background Lab.png!)
    t.fill_rect(20, 24, 8, 4, C_VOID)
    t.fill_rect(21, 25, 6, 2, C_DEEP_TEAL)
    t.fill_rect(22, 25, 4, 2, C_CYAN)

    # Tiny recessed telemetry pip in upper-right panel
    t.fill_rect(22, 8, 4, 2, C_DARK_STEEL)
    t.fill_rect(23, 8, 2, 2, C_DEEP_TEAL)

    return t


def _build_maze_wall_strip_64x32(is_top: bool) -> PixelCanvas:
    """Build a 64x32 seamlessly tileable Xevyra station maze wall strip (2x 32px PPU tiles!).

    Directly echoes WallTile.png & Area01_Lab_BackWall.png:
      - Deep #080C14 / #111B2B interior wall mass
      - Thick modular beveled steel rim plating facing into the playable corridor
      - Alternating 32px modules: Module A (cyan energy conduit bay) + Module B (industrial amber bulkhead)
    """
    w = PixelCanvas(64, 32, XEVYRA_PALETTE_11, fill=C_VOID)

    # Interior dark wall cavity with subtle structural ribs (WallTile.png dark navy interior!)
    if is_top:
        cav_y0, cav_y1 = 0, 23
        rim_y = 24
    else:
        cav_y0, cav_y1 = 8, 31
        rim_y = 0

    w.fill_rect(0, cav_y0, 64, cav_y1 - cav_y0 + 1, C_VOID)
    for tx in (0, 32):
        # Recessed inner steel bulkhead panel inside each 32px wall tile
        py = cav_y0 + 2 if is_top else cav_y0 + 3
        ph = 18
        w.fill_chamfer_rect(tx + 2, py, 28, ph, 2, C_NAVY)
        w.hline(tx + 4, tx + 27, py, C_DARK_STEEL)
        w.vline(tx + 2, py + 2, py + ph - 3, C_DARK_STEEL)

        # Vertical girder between 32px tiles
        w.fill_rect(tx, cav_y0, 2, cav_y1 - cav_y0 + 1, C_DARK_STEEL)

    # Tile A (x=0..31): Recessed subtle teal power conduit & cooling ribs (keeps hero as brightest cyan star!)
    ay = cav_y0 + 6 if is_top else cav_y0 + 7
    w.fill_rect(6, ay, 20, 10, C_VOID)
    for gx in (8, 12, 16, 20, 24):
        w.fill_rect(gx, ay + 1, 2, 8, C_DARK_STEEL)
    w.fill_rect(8, ay + 4, 16, 2, C_DEEP_TEAL)
    w.fill_rect(13, ay + 4, 6, 2, C_CYAN)

    # Tile B (x=32..63): Industrial armor hatch with recessed bolts & muted amber caution ticks
    by = cav_y0 + 5 if is_top else cav_y0 + 6
    w.draw_bevel_plate(38, by, 20, 12, C_DARK_STEEL, C_STEEL, C_VOID, chamfer=2)
    w.fill_rect(41, by + 3, 14, 6, C_NAVY)
    w.fill_rect(43, by + 5, 4, 2, C_AMBER)
    w.fill_rect(49, by + 5, 4, 2, C_AMBER)

    # --- Corridor-Facing Modular Steel Wall Rim (8px thick, WallTile.png signature!) ---
    # Built as 4 crisp 16px modular plates per 64px strip with recessed bolt seams
    for px in range(0, 64, 16):
        if is_top:
            # Top wall bottom rim (y=24..31) facing downward into corridor
            w.fill_rect(px, rim_y, 16, 8, C_STEEL)
            w.fill_rect(px, rim_y, 16, 2, C_DARK_STEEL)      # Inner weld seam
            w.fill_rect(px + 1, rim_y + 2, 14, 4, C_STEEL)
            w.hline(px + 1, px + 14, rim_y + 2, C_LIGHT_STEEL)
            w.hline(px + 1, px + 14, rim_y + 6, C_COLD_GRAY)  # Crisp corridor lip
            w.hline(px, px + 15, rim_y + 7, C_LIGHT_STEEL)
            # Modular plate seam & rivets
            w.vline(px, rim_y, rim_y + 7, C_DARK_STEEL)
            w.fill_rect(px + 3, rim_y + 4, 2, 2, C_NAVY)
            w.fill_rect(px + 11, rim_y + 4, 2, 2, C_NAVY)
        else:
            # Bottom wall top rim (y=0..7) facing upward into corridor (catches top-left key light!)
            w.fill_rect(px, rim_y, 16, 8, C_STEEL)
            w.hline(px + 1, px + 14, rim_y, C_COLD_GRAY)      # Bright top-lit floor lip
            w.hline(px + 1, px + 14, rim_y + 1, C_LIGHT_STEEL)
            w.fill_rect(px + 1, rim_y + 2, 14, 4, C_STEEL)
            w.fill_rect(px, rim_y + 6, 16, 2, C_DARK_STEEL)   # Under-rim shadow
            w.vline(px, rim_y, rim_y + 7, C_DARK_STEEL)
            w.fill_rect(px + 3, rim_y + 3, 2, 2, C_NAVY)
            w.fill_rect(px + 11, rim_y + 3, 2, 2, C_NAVY)

    # Embedded cyan guide-rail emitter slots every 32px along the corridor lip
    if is_top:
        w.fill_rect(10, 30, 12, 2, C_DEEP_TEAL)
        w.fill_rect(12, 31, 8, 1, C_CYAN)
        w.fill_rect(44, 30, 8, 2, C_AMBER)
    else:
        w.fill_rect(10, 0, 12, 2, C_DEEP_TEAL)
        w.fill_rect(12, 0, 8, 1, C_CYAN)
        w.fill_rect(44, 0, 8, 2, C_AMBER)

    return w


FAR_TILE_32 = _build_far_lab_tile_32x36()
TOP_WALL_64 = _build_maze_wall_strip_64x32(is_top=True)
BOT_WALL_64 = _build_maze_wall_strip_64x32(is_top=False)


def render_far_bg(fi: int) -> PixelCanvas:
    """Layer 0: Opaque 126x100 far lab corridor scrolling seamlessly left at 4px/frame (32px loop)."""
    c = PixelCanvas(COVER_W, COVER_H, XEVYRA_PALETTE_11, fill=C_VOID)
    scroll_far = (fi * 4) % 32
    # Tile seamlessly across full height so far_bg has consistent detail density under walls too
    c.blit_wrap_x(FAR_TILE_32, scroll_x=scroll_far, oy=-4)
    c.blit_wrap_x(FAR_TILE_32, scroll_x=scroll_far, oy=32)
    c.blit_wrap_x(FAR_TILE_32, scroll_x=scroll_far, oy=68)
    return c


def render_walls(fi: int) -> PixelCanvas:
    """Layer 1: Transparent 126x100 top & bottom 32px maze walls scrolling left at 8px/frame (64px loop)."""
    c = PixelCanvas(COVER_W, COVER_H, XEVYRA_PALETTE_11, fill=-1)
    scroll_near = (fi * 8) % 64
    c.blit_wrap_x(TOP_WALL_64, scroll_x=scroll_near, oy=0)
    c.blit_wrap_x(BOT_WALL_64, scroll_x=(scroll_near + 32) % 64, oy=68)

    # Subtle dynamic cyan bounce-light ONLY on steel corridor lip pixels above/below Subject G-0!
    for y_lip in (31, 68):
        for x in range(52, 93):
            if c.pget(x, y_lip) in (C_STEEL, C_LIGHT_STEEL, C_COLD_GRAY):
                c.pset(x, y_lip, C_CYAN if 64 <= x <= 88 else C_DEEP_TEAL)
    return c


def render_hero(fi: int) -> PixelCanvas:
    """Layer 2: Transparent 126x100 sliding 32x32 Subject G-0 + kinetic cyan speed wake."""
    c = PixelCanvas(COVER_W, COVER_H, XEVYRA_PALETTE_11, fill=-1)

    # Hero 32x32 Subject G-0 anchored cleanly in corridor lane (x=66..97, y=34..65 -> exact 32x32!)
    hero_x = 66
    hero_y = 34
    hero_cy = hero_y + 14  # visual orb center y = 48

    # --- 1. Blazing Kinetic Slide Plasma Wake Behind Subject G-0 (x=0..72) ---
    # Tapered horizontal plasma ribbons that ripple smoothly across 8 frames
    phase = (2.0 * math.pi * fi) / COVER_FRAMES
    ribbons = [
        # (dy, length, half_h, ph)
        (-7, 46, 1.3, 0.5),
        (-3, 58, 2.0, 1.8),
        (0, 66, 2.4, 3.1),
        (3, 56, 1.9, 4.4),
        (7, 44, 1.3, 5.5),
    ]
    for dy, length, hh, ph in ribbons:
        for step in range(length):
            t = step / float(length)
            px = hero_x + 5 - step
            if px < 0:
                continue
            wave = math.sin(phase - t * 6.28 + ph) * (0.4 + 0.7 * t)
            py = hero_cy + dy * (1.0 - 0.10 * t) + wave
            r = hh * (1.0 - 0.85 * t)
            if r < 0.45:
                continue
            y0 = int(round(py - r))
            y1 = int(round(py + r))
            for y in range(y0, y1 + 1):
                if y < 33 or y > 66:
                    continue
                col = C_DEEP_TEAL if (t > 0.52 or abs(y - py) > r * 0.55) else C_CYAN
                prev = c.pget(px, y)
                if prev < 0 or col == C_CYAN:
                    c.pset(px, y, col)

    # --- 2. Fast-Streaming Horizontal Kinetic Speed Lines (seamless modulo-8 wrap across lane!) ---
    # Moving leftward at -10..-14px/frame so the sliding sensation feels exhilarating!
    streaks = [
        # (y, length, period_px, step_px, phase_idx, col)
        (36, 12, 80, 10, 0, C_CYAN),
        (41, 16, 96, 12, 2, C_ICE),
        (48, 18, 96, 12, 4, C_ICE),
        (55, 14, 80, 10, 1, C_CYAN),
        (61, 12, 80, 10, 5, C_DEEP_TEAL),
        # Subtle speed line rushing past ahead of Subject G-0 on upper/lower edge
        (35, 10, 128, 16, 3, C_DEEP_TEAL),
        (63, 10, 128, 16, 6, C_DEEP_TEAL),
    ]
    for sy, slen, period, step_px, ph, col in streaks:
        # Leftward motion
        x_head = (period - (((fi + ph) * step_px) % period)) - 10
        # Keep main bright streaks behind or clearing the hero cleanly
        x0 = max(0, x_head)
        x1 = min(COVER_W - 1, x_head + slen)
        if sy in (41, 48, 55):
            x1 = min(x1, hero_x + 4)
        if x1 > x0 + 2:
            c.hline(x0, x1, sy, C_DEEP_TEAL)
            c.hline(x0 + 2, x1, sy, col)

    # --- 3. Authentic 32x32 Ex01 Sliding Hero Sprite (true game size!) ---
    draw_ex01_sliding_32x32(c, hero_x, hero_y, fi=fi, num_frames=COVER_FRAMES)

    return c


def write_cover_visual_plan(asset_dir: Path, animated: bool) -> None:
    pal = list(XEVYRA_PALETTE_11)
    payload = {
        "schema": "pixelsmith-visual-plan/1",
        "intent": {
            "subject": "Xevyra itch.io Animated Cover Icon (32px PPU Endless Kinetic Slide)",
            "role": "marketing_cover_icon",
            "viewing_scale": "1x",
            "canvas": [COVER_W, COVER_H],
            "perspective": "side_2d_scrolling_corridor",
            "focal_hierarchy": ["hero", "walls", "far_bg"],
            "hard_constraints": [
                "Zero text or words anywhere on the cover (animated icon only)",
                "32px PPU native pixel density: 126x100 canvas exported exact 5x nearest-neighbor to 630x500",
                "Main character Subject G-0 authored at exact 32x32 true game sprite scale matching Ex01.png",
                "Canonical locked 11-color Xevyra palette (10 GDD colors + sparing #dce6ee specular)",
                "100% lineless pixel art, top-left directional light, binary alpha (255 opaque composite)",
            ],
            "acceptance_criteria": [
                "32x32 Subject G-0 silhouette matches Ex01.png Frame 1 sliding pose and reads immediately at thumbnail size",
                "2:1 parallax scrolling corridor (far 32px lab wall + near 64px top/bottom maze walls) loops seamlessly across 8 frames",
                "Crisp chunky 5x pixel aesthetic matching Unity 32px PPU gameplay",
            ],
        },
        "planes": {
            "mode": "parallax",
            "depth_order": ["far_bg", "walls", "hero"],
            "depth_density": {
                "far_bg": "low-contrast recessed 32px lab backwall tiles scrolling at half speed",
                "walls": "medium-high contrast top and bottom 32px beveled Xevyra maze walls scrolling at full speed",
                "hero": "focal high-contrast 32x32 Subject G-0 sliding with glowing cyan momentum trail",
            },
            "layer_roles": {
                "far_bg": "architecture",
                "walls": "architecture",
                "hero": "props",
            },
        },
        "anatomy": {
            "mode": "none",
            "reason": "32x32 bio-orb game protagonist sliding inside modular sci-fi maze corridor",
        },
        "shape": {
            "silhouette_goal": "Instant gameplay icon read: glowing cyan 32x32 Ex01 bio-orb with hollow square core streaking endlessly through a dark steel Xevyra station slide corridor",
            "proportion_notes": "32px top wall + 36px slide corridor housing 32x32 hero + 32px bottom wall = 100px native height",
            "negative_space_cues": "Recessive dark navy far corridor keeps high contrast behind Subject G-0 and its cyan wake",
            "key_readability_features": [
                "True 32x32 in-game Ex01 silhouette centered in horizontal corridor lane",
                "Bright cyan core & wake pop unmistakably against deep navy/steel walls even at 30% thumb",
            ],
        },
        "form": {
            "mode": "volumetric_2d",
            "primary_masses": ["top_maze_wall", "bottom_maze_wall", "recessed_lab_corridor", "subject_g0_32x32"],
            "plane_breaks": ["top_left_lit_bevel", "corridor_lip", "recessed_panel_cavity"],
        },
        "materials": {
            "far_lab_steel": {
                "surface_class": "metal",
                "palette_hex": [pal[0], pal[1], pal[2], pal[3], pal[4], pal[6], pal[7]],
                "assigned_layers": ["far_bg"],
                "strict_palette": True,
                "palette_roles": {
                    "shadow": [pal[0], pal[1]],
                    "mid": [pal[2], pal[3]],
                    "highlight": [pal[4]],
                    "emissive": [pal[6], pal[7]],
                },
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "32px_modular_lab_tiles",
                    "allow_repetition": True,
                },
                "lighting_response": {
                    "response_type": "recessed_low_contrast_steel",
                    "emissive": False,
                    "specular": False,
                },
            },
            "maze_wall_steel": {
                "surface_class": "metal",
                "palette_hex": [pal[0], pal[1], pal[2], pal[3], pal[4], pal[5], pal[6], pal[7], pal[8], pal[9]],
                "assigned_layers": ["walls"],
                "strict_palette": True,
                "palette_roles": {
                    "shadow": [pal[0], pal[1], pal[2]],
                    "mid": [pal[3], pal[4]],
                    "highlight": [pal[5]],
                    "emissive": [pal[6], pal[7], pal[8], pal[9]],
                },
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "32px_station_maze_walls",
                    "allow_repetition": True,
                },
                "lighting_response": {
                    "response_type": "beveled_industrial_wall_tiles",
                    "emissive": False,
                    "specular": True,
                },
            },
            "hero_bio_plasma": {
                "surface_class": "emissive",
                "palette_hex": [pal[0], pal[1], pal[6], pal[7], pal[10]],
                "assigned_layers": ["hero"],
                "strict_palette": True,
                "palette_roles": {
                    "shadow": [pal[0], pal[1], pal[6]],
                    "mid": [pal[7]],
                    "highlight": [pal[10]],
                },
                "texture_conventions": {
                    "dither_allowed": False,
                    "cluster_scale": "authentic_32x32_ex01_sprite",
                    "allow_repetition": False,
                },
                "lighting_response": {
                    "response_type": "self_lit_kinetic_bio_orb",
                    "emissive": True,
                    "specular": True,
                },
            },
        },
        "palette_light": {
            "palette_source": "xevyra_gdd_canonical_10_plus_ice_specular",
            "light_dir": "top-left",
            "outline_mode": "lineless",
            "strict_palette": True,
            "value_hierarchy": "Dark recessed lab corridor (0..2) frames beveled walls (3..5) while glowing 32x32 Subject G-0 (7,10) dominates center lane",
            "hue_shift_notes": "Cool station steel palette with vivid cyan player plasma and sparing amber industrial wall accents",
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
                        "affects_layers": ["far_bg", "walls", "hero"],
                    },
                    {
                        "id": "g0_plasma_glow",
                        "kind": "emissive",
                        "role": "local",
                        "position": [84, 48],
                        "intensity": 1.3,
                        "color": pal[7],
                        "affects_layers": ["walls", "hero"],
                    },
                ],
                "ambient": {"color": pal[1], "intensity": 0.35},
                "atmospheric_perspective": {
                    "enabled": True,
                    "far_tint": pal[1],
                    "contrast_falloff": "Far corridor backwall uses darker steel/navy tones than foreground maze walls",
                },
            },
        },
        "pixel_grammar": {
            "cluster_strategy": "Crisp 32px-PPU tile clusters matching in-game Ex01.png, WallTile.png, and Background Lab.png",
            "dither_policy": "none",
            "no_dither_layers": ["far_bg", "walls", "hero"],
            "contour_rules": "100% lineless: zero outer black outlines",
            "intentional_clusters": [
                {
                    "label": "kinetic_speed_streaks",
                    "layer_id": "hero",
                    "kind": "sparks",
                    "reason": "Deliberate detached horizontal cyan kinetic speed lines rushing past Subject G-0",
                }
            ],
        },
        "motion": {
            "mode": "animated" if animated else "none",
            "action_intent": "8-frame seamless endless kinetic slide: 32x32 Subject G-0 ripples flames and pulses core while 32px far lab wall (-4px/f) and 64px near maze walls (-8px/f) scroll continuously left",
            "motion_hierarchy": {
                "focal_layers": ["hero"],
                "primary_movers": ["walls", "hero"],
                "ambient_movers": ["far_bg"],
                "quiet_layers": [],
                "exempt_layers": [],
            },
        },
        "scene_coherence": {
            "pixel_scale": "126x100 native 32px-PPU sprite exported exact 5x nearest-neighbor to 630x500",
            "perspective": "2D side-view game corridor matching Puzzle 2D Xevyra gameplay",
            "focal_hierarchy": ["hero", "walls", "far_bg"],
            "depth_structure": "Far scrolling lab backwall -> Scrolling top/bottom 32px maze walls -> Sliding 32x32 Subject G-0",
            "detail_density_rules": "Authentic 32px tile detail density matching in-game sprites; clean corridor lane around hero",
        },
    }
    write_json(asset_dir / "visual_plan.json", payload)


def write_cover_scene(asset_dir: Path, num_frames: int) -> None:
    pal = list(XEVYRA_PALETTE_11)

    def _layer(lid: str, lname: str, z: int, prefix: str, role: str, mat: str) -> dict:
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
            d["sources"] = [f"frames/{prefix}_f{i:02d}.pgrid" for i in range(num_frames)]
            d["allow_manual_continuous_patches"] = True
        else:
            d["source"] = f"frames/{prefix}_f00.pgrid"
        return d

    scene = {
        "schema": "pixelsmith-scene/1",
        "name": SLUG,
        "canvas": {"width": COVER_W, "height": COVER_H},
        "color_mode": "indexed",
        "palette": pal,
        "frames": int(num_frames),
        "duration_ms": COVER_DURATION_MS,
        "loop": num_frames > 1,
        "direction": "forward",
        "layers": [
            _layer("far_bg", "FarLabCorridor", 0, "far_bg", "architecture", "far_lab_steel"),
            _layer("walls", "MazeWalls", 10, "walls", "architecture", "maze_wall_steel"),
            _layer("hero", "SlidingSubjectG0", 20, "hero", "props", "hero_bio_plasma"),
        ],
    }
    write_json(asset_dir / "scene.json", scene)


def build_cover(root_dir: Path = ROOT_DIR, master_only: bool = False) -> PixelCanvas:
    asset_dir = root_dir / "cover"
    n_frames = 1 if master_only else COVER_FRAMES

    comp_f0: PixelCanvas | None = None
    for fi in range(n_frames):
        bg_c = render_far_bg(fi)
        wl_c = render_walls(fi)
        hr_c = render_hero(fi)
        bg_c.save_pgrid(asset_dir / "frames" / f"far_bg_f{fi:02d}.pgrid")
        wl_c.save_pgrid(asset_dir / "frames" / f"walls_f{fi:02d}.pgrid")
        hr_c.save_pgrid(asset_dir / "frames" / f"hero_f{fi:02d}.pgrid")
        if fi == 0:
            comp_f0 = bg_c.copy()
            comp_f0.blit(wl_c, 0, 0)
            comp_f0.blit(hr_c, 0, 0)
            comp_f0.save_png(asset_dir / "master_f0_1x.png", scale=1)
            comp_f0.save_png(asset_dir / "master_f0_5x.png", scale=COVER_SCALE)

    write_cover_visual_plan(asset_dir, animated=not master_only)
    write_cover_scene(asset_dir, num_frames=n_frames)
    assert comp_f0 is not None
    return comp_f0


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--master-only", action="store_true")
    args = parser.parse_args()
    build_cover(master_only=args.master_only)
    print(f"[OK] Built {SLUG} 126x100 ({'master F0 only' if args.master_only else f'{COVER_FRAMES} frames'})")
