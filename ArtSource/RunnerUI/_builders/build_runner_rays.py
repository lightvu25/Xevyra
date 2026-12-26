"""Builder for the 3 separated animated 270x480 energy ray layers of Runner Mode.

All 3 layers are strictly lineless, binary alpha (0/255), locked to World.png's 7 colors,
converging around MainMenu.unity's PortalIcon center (135, 286), and preserving a quiet
text safe band (y=95..205) for RUNNER / BEST DEPTH / FLOOR 1 / 1000.

Layers:
  1. Runner_Rays_Back  - Sleek longitudinal stepped digital breach shafts behind BG_Mid (no barcode stripes)
  2. Runner_Rays_Mid   - Crisp 90°/45° cyber-circuit data conduits with streaming silver/cyan packets
  3. Runner_Rays_Front - High-urgency glowing amber/cyan breach lances, arc brackets & perimeter sparks
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

from runner_common import (  # noqa: E402
    BG_H,
    BG_W,
    C_AMBER,
    C_CYAN,
    C_DARK,
    C_MID,
    C_SILVER,
    FOCAL_X,
    FOCAL_Y,
    NUM_FRAMES,
    ROOT_DIR,
    TAB_BAR_Y0,
    TEXT_BAND_Y0,
    TEXT_BAND_Y1,
    WORLD_PALETTE_7,
    RunnerCanvas,
    write_runner_scene,
    write_runner_visual_plan,
)


def _sample_polyline(pts: Sequence[Tuple[float, float]]) -> List[Tuple[int, int]]:
    out: List[Tuple[int, int]] = []
    for i in range(len(pts) - 1):
        x0, y0 = int(round(pts[i][0])), int(round(pts[i][1]))
        x1, y1 = int(round(pts[i + 1][0])), int(round(pts[i + 1][1]))
        dx = abs(x1 - x0)
        dy = -abs(y1 - y0)
        sx = 1 if x0 < x1 else -1
        sy = 1 if y0 < y1 else -1
        err = dx + dy
        while True:
            if not out or out[-1] != (x0, y0):
                out.append((x0, y0))
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy
    return out


def _in_text_band(x: int, y: int) -> bool:
    return 24 <= x <= BG_W - 24 and TEXT_BAND_Y0 <= y <= TEXT_BAND_Y1


def render_rays_back_frame(fi: int) -> RunnerCanvas:
    """Layer 4: Sleek longitudinal digital energy shafts pulsing cleanly behind BG_Mid & Centerpiece."""
    c = RunnerCanvas(BG_W, BG_H, WORLD_PALETTE_7)
    phase = (2.0 * math.pi * fi) / NUM_FRAMES

    # 1. Core ambient diamond aura tucked directly behind centerpiece at (135, 286)
    pulse_r = int(round(3.0 * math.sin(phase)))
    for rx, ry, col in [
        (76 + pulse_r, 54 + pulse_r // 2, C_DARK),
        (58 + pulse_r, 40 + pulse_r // 2, C_MID),
        (38 + (pulse_r // 2), 26 + (pulse_r // 2), C_CYAN),
    ]:
        pts = [
            (FOCAL_X, FOCAL_Y - ry),
            (FOCAL_X + rx * 0.72, FOCAL_Y - ry * 0.56),
            (FOCAL_X + rx, FOCAL_Y),
            (FOCAL_X + rx * 0.72, FOCAL_Y + ry * 0.56),
            (FOCAL_X, FOCAL_Y + ry),
            (FOCAL_X - rx * 0.72, FOCAL_Y + ry * 0.56),
            (FOCAL_X - rx, FOCAL_Y),
            (FOCAL_X - rx * 0.72, FOCAL_Y - ry * 0.56),
        ]
        c.fill_poly(pts, col)

    # 2. Sleek longitudinal tapered digital breach shafts (tapering smoothly in width -> sleek laser filaments!)
    # Kept completely clear of the top Runner text stack y=95..205!
    shafts = [
        # (angle_deg, r_start, r_end, hw_near, hw_peak, hw_tip, cyan_ok, w_off)
        (90.0, 28, 178, 9.0, 16.0, 2.0, True, 0),    # Hero bottom vertical descent beam
        (60.0, 32, 168, 6.5, 13.0, 1.5, True, 2),    # Lower-right diagonal
        (120.0, 32, 168, 6.5, 13.0, 1.5, True, 2),   # Lower-left diagonal
        (26.0, 34, 136, 5.5, 11.0, 1.5, True, 4),    # Mid-lower right
        (154.0, 34, 136, 5.5, 11.0, 1.5, True, 4),   # Mid-lower left
        (-16.0, 36, 134, 5.0, 10.0, 1.5, True, 6),   # Upper-flank right
        (-164.0, 36, 134, 5.0, 10.0, 1.5, True, 6),  # Upper-flank left
        # Subtle muted upper side diagonals stopping cleanly outside text center
        (-46.0, 42, 118, 4.0, 7.5, 1.0, False, 1),
        (-134.0, 42, 118, 4.0, 7.5, 1.0, False, 1),
    ]

    rank = {-1: 0, C_DARK: 1, C_MID: 2, C_CYAN: 3}
    for deg, r0, r1, hw0, hw_pk, hw_tip, cyan_ok, w_off in shafts:
        rad = math.radians(deg)
        dx, dy = math.cos(rad), math.sin(rad)
        nx, ny = -dy, dx
        breath = 1.0 + 0.13 * math.sin(phase + w_off * 0.78)
        span = float(max(1, r1 - r0))
        max_hw = max(hw0, hw_pk, hw_tip) * breath + 2.0

        # Tight bounding box around the shaft for zero-pinhole inverse rasterization!
        xs = [FOCAL_X + dx * r0, FOCAL_X + dx * r1]
        ys = [FOCAL_Y + dy * r0, FOCAL_Y + dy * r1]
        bx0 = max(6, int(math.floor(min(xs) - max_hw)))
        bx1 = min(BG_W - 7, int(math.ceil(max(xs) + max_hw)))
        by0 = max(8, int(math.floor(min(ys) - max_hw)))
        by1 = min(BG_H - 9, int(math.ceil(max(ys) + max_hw)))

        for py in range(by0, by1 + 1):
            ry = py - FOCAL_Y
            for px in range(bx0, bx1 + 1):
                if _in_text_band(px, py):
                    continue
                rx = px - FOCAL_X
                r = rx * dx + ry * dy
                if r < r0 or r > r1:
                    continue
                s = abs(rx * nx + ry * ny)
                t = (r - r0) / span
                if t < 0.45:
                    hw = hw0 + (hw_pk - hw0) * (t / 0.45)
                else:
                    hw = hw_pk + (hw_tip - hw_pk) * ((t - 0.45) / 0.55)
                hw *= breath
                if s > hw:
                    continue
                norm = s / max(1.0, hw)
                # Continuous outward-traveling surge pulse (period 32px -> exact 4px/frame over 8 frames)
                wave_p = (int(r) - fi * 4 + w_off * 5) % 32
                pulse_boost = 1.0 if wave_p < 14 else 0.0
                if cyan_ok and norm < (0.28 + 0.10 * pulse_boost) and t < 0.80:
                    col = C_CYAN
                elif norm < (0.64 + 0.08 * pulse_boost) and t < 0.92:
                    col = C_MID
                else:
                    col = C_DARK
                cur = c.pget(px, py)
                if rank.get(col, 0) > rank.get(cur, 0):
                    c.pset(px, py, col)

    return c


def render_rays_mid_frame(fi: int) -> RunnerCanvas:
    """Layer 5: Crisp 90°/45° digital circuit-conduit energy streams flowing into (135, 286)."""
    c = RunnerCanvas(BG_W, BG_H, WORLD_PALETTE_7)

    routes: List[Tuple[List[Tuple[int, int]], int, int]] = [
        # Left conduits
        ([(10, 212), (46, 212), (76, 242), (104, 266)], 24, 0),
        ([(8, 250), (38, 250), (62, 274), (96, 274)], 24, 3),
        ([(10, 286), (54, 286), (92, 286)], 24, 6),
        ([(8, 326), (42, 326), (72, 296), (98, 296)], 24, 2),
        ([(14, 372), (56, 372), (96, 332), (114, 314)], 24, 5),
        # Right conduits
        ([(260, 208), (224, 208), (194, 238), (166, 264)], 24, 1),
        ([(262, 248), (230, 248), (206, 272), (174, 272)], 24, 4),
        ([(260, 286), (216, 286), (178, 286)], 24, 7),
        ([(262, 324), (226, 324), (196, 294), (172, 294)], 24, 3),
        ([(256, 370), (214, 370), (174, 330), (156, 312)], 24, 6),
        # Lower vertical twin data trunks
        ([(118, 462), (118, 392), (126, 384), (126, 332)], 24, 2),
        ([(152, 462), (152, 392), (144, 384), (144, 332)], 24, 5),
        # Outer flank vertical buses (strictly outside x=24..246 text band)
        ([(16, 66), (16, 174), (44, 202), (98, 248)], 32, 0),
        ([(254, 66), (254, 174), (226, 202), (172, 248)], 32, 4),
    ]

    for pts, period, p_off in routes:
        samples = _sample_polyline(pts)
        if len(samples) < 4:
            continue
        step_per_frame = period // NUM_FRAMES
        shift = (fi * step_per_frame + p_off * step_per_frame) % period

        # Base conduit trace
        for idx, (px, py) in enumerate(samples):
            if px < 8 or px >= BG_W - 8 or py < 10 or py >= BG_H - 10 or _in_text_band(px, py):
                continue
            if idx < 10 and (idx % 2 == 1):
                continue
            c.pset(px, py, C_MID)

        # Flowing glowing cyan pulse trains + crisp silver packet heads
        is_vert = pts[0][0] == pts[1][0]
        for idx, (px, py) in enumerate(samples):
            if px < 8 or px >= BG_W - 8 or py < 10 or py >= BG_H - 10 or _in_text_band(px, py):
                continue
            pos = (idx - shift) % period
            if pos in (9, 10):
                c.pset(px, py, C_SILVER)
                c.pset(px + (1 if is_vert else 0), py + (0 if is_vert else -1), C_CYAN)
            elif 2 <= pos <= 8:
                c.pset(px, py, C_CYAN)
                if 5 <= pos <= 8:
                    c.pset(px + (1 if is_vert else 0), py + (0 if is_vert else 1), C_CYAN)
            elif pos in (0, 1):
                c.pset(px, py, C_MID)

        # Glowing diamond junction nodes at circuit bends
        for corner_i in range(1, len(pts) - 1):
            jx, jy = pts[corner_i]
            if _in_text_band(jx, jy) or jx < 10 or jx >= BG_W - 10:
                continue
            lit = ((fi + corner_i + p_off) % 4) == 0
            node_c = C_SILVER if lit else C_CYAN
            c.hline(jx - 1, jx + 1, jy, node_c)
            c.vline(jx, jy - 1, jy + 1, node_c)
            c.pset(jx, jy, C_SILVER if lit else C_MID)

    return c


def render_rays_front_frame(fi: int) -> RunnerCanvas:
    """Layer 6: Punchy foreground breach lances, holo corner brackets & perimeter energy streaks."""
    c = RunnerCanvas(BG_W, BG_H, WORLD_PALETTE_7)
    phase = (2.0 * math.pi * fi) / NUM_FRAMES

    # 1. Crisp animated holographic target/breach corner brackets pulsing tightly around the 640x640 centerpiece!
    # Radius ~ 84..88px in 270x480 space -> sits right along the outer corners of the centerpiece button!
    expand = int(round(2.5 * math.sin(phase)))
    bx = 82 + expand
    by_top = 74 + expand
    by_bot = 78 + expand
    arm = 16
    bracket_c = C_CYAN if (fi % 4 in (0, 1, 2)) else C_SILVER
    accent_c = C_AMBER if (fi % 4 in (1, 2)) else C_CYAN

    # 4 corner cyber-lock brackets (top-left, top-right, bottom-left, bottom-right)
    corners = [
        (FOCAL_X - bx, FOCAL_Y - by_top, 1, 1),
        (FOCAL_X + bx, FOCAL_Y - by_top, -1, 1),
        (FOCAL_X - bx, FOCAL_Y + by_bot, 1, -1),
        (FOCAL_X + bx, FOCAL_Y + by_bot, -1, -1),
    ]
    for cx, cy, sx, sy in corners:
        if cy <= TEXT_BAND_Y1 + 2 or cy >= TAB_BAR_Y0 - 4:
            continue
        # Outer 2px cyan corner L-frame
        c.line(cx, cy, cx + sx * arm, cy, bracket_c, 2)
        c.line(cx, cy, cx, cy + sy * arm, bracket_c, 2)
        # Inner crisp amber breach tick nested inside corner
        c.line(cx + sx * 4, cy + sy * 4, cx + sx * 10, cy + sy * 4, accent_c, 1)
        c.line(cx + sx * 4, cy + sy * 4, cx + sx * 4, cy + sy * 10, accent_c, 1)
        # Bright silver corner vertex pip
        c.fill_rect(cx - 1, cy - 1, 2, 2, C_SILVER)

    # 2. 12 sleek high-velocity diagonal breach lances (2px energetic core + crisp tapered tail!)
    streaks = [
        # Urgent amber breach lances shooting toward/around the centerpiece perimeter
        ((24, 228), (82, 257), C_AMBER, C_SILVER, 0, 24),
        ((246, 228), (188, 257), C_AMBER, C_SILVER, 4, 24),
        ((22, 344), (82, 314), C_AMBER, C_SILVER, 2, 26),
        ((248, 344), (188, 314), C_AMBER, C_SILVER, 6, 26),
        ((135, 398), (135, 346), C_AMBER, C_SILVER, 1, 20),
        # High-velocity cyan foreground perimeter darts
        ((42, 212), (96, 239), C_CYAN, C_SILVER, 3, 22),
        ((228, 212), (174, 239), C_CYAN, C_SILVER, 7, 22),
        ((38, 368), (94, 340), C_CYAN, C_SILVER, 5, 22),
        ((232, 368), (176, 340), C_CYAN, C_SILVER, 1, 22),
        ((90, 392), (116, 346), C_CYAN, C_SILVER, 4, 18),
        ((180, 392), (154, 346), C_CYAN, C_SILVER, 0, 18),
        ((16, 286), (62, 286), C_CYAN, C_SILVER, 2, 18),
        ((254, 286), (208, 286), C_CYAN, C_SILVER, 6, 18),
    ]

    for p0, p1, body_c, tip_c, p_off, slen in streaks:
        samples = _sample_polyline([p0, p1])
        n = len(samples)
        if n < 6:
            continue
        # Continuous wrap position using modulo on extended travel range so streaks smoothly enter & exit
        travel = n + slen
        head = int(round(((fi + p_off) % NUM_FRAMES) * (travel / float(NUM_FRAMES))))
        for k in range(slen):
            idx = head - k
            if idx < 0 or idx >= n:
                continue
            px, py = samples[idx]
            if px < 8 or px >= BG_W - 8 or py <= TEXT_BAND_Y1 + 2 or py >= TAB_BAR_Y0 - 4:
                continue
            if k <= 2:
                col = tip_c
            elif k <= slen - 6:
                col = body_c
            else:
                col = C_MID if body_c == C_CYAN else C_AMBER
            c.pset(px, py, col)
            if k <= 7:
                c.pset(px, py + 1, body_c)

    # 3. Crisp horizontal foreground digital glitch bars flickering symmetrically around flanks
    glitches = [
        (36, 266, 18, C_CYAN, (0, 1, 4, 5)),
        (214, 272, 18, C_CYAN, (2, 3, 6, 7)),
        (46, 306, 16, C_AMBER, (1, 2, 5, 6)),
        (206, 300, 16, C_AMBER, (3, 4, 7, 0)),
        (28, 290, 12, C_SILVER, (0, 4)),
        (230, 284, 12, C_SILVER, (2, 6)),
        (64, 356, 16, C_CYAN, (1, 5, 6)),
        (190, 354, 16, C_CYAN, (3, 7, 0)),
    ]
    for gx, gy, gw, col, active in glitches:
        if fi in active:
            jitter = ((fi * 3) % 5) - 2
            x0 = max(10, gx + jitter)
            x1 = min(BG_W - 10, x0 + gw)
            c.hline(x0, x1, gy, col)
            c.hline(x0 + 2, x1 - 2, gy + 1, col if col == C_AMBER else C_MID)

    # 4. Staggered 4-point pixel sparks twinkling around perimeter
    sparks = [
        (58, 246, C_SILVER, C_CYAN, 0),
        (212, 246, C_SILVER, C_CYAN, 2),
        (52, 326, C_SILVER, C_AMBER, 4),
        (218, 326, C_SILVER, C_AMBER, 6),
        (98, 368, C_SILVER, C_CYAN, 1),
        (172, 368, C_SILVER, C_CYAN, 5),
        (74, 218, C_SILVER, C_AMBER, 3),
        (196, 218, C_SILVER, C_AMBER, 7),
    ]
    for sx, sy, core_c, tip_c, s_off in sparks:
        phase_s = (fi - s_off) % NUM_FRAMES
        if phase_s == 0:
            c.draw_star_glint(sx, sy, 3, core_c, tip_c)
        elif phase_s in (1, 7):
            c.draw_star_glint(sx, sy, 2, core_c, tip_c)
        elif phase_s in (2, 6):
            c.fill_rect(sx, sy, 2, 2, tip_c)

    return c


def build_ray_layers(root_dir: Path = ROOT_DIR, master_only: bool = False) -> Dict[str, List[RunnerCanvas]]:
    """Build all 3 separated energy ray layers (1 frame if master_only else 8 seamless frames)."""
    n_frames = 1 if master_only else NUM_FRAMES
    specs = [
        (
            "rays_back",
            "runner_rays_back",
            "Rays_Back",
            render_rays_back_frame,
            "Sleek longitudinal stepped lineless digital breach shafts pulsing cleanly behind BG_Mid and Centerpiece.",
            "8-frame closed-loop breathing light shafts and continuous outward cyan surge waves.",
        ),
        (
            "rays_mid",
            "runner_rays_mid",
            "Rays_Mid",
            render_rays_mid_frame,
            "Crisp 90-degree and 45-degree digital circuit-conduit energy rays converging on (135, 286).",
            "8-frame seamless streaming cyan/silver data packets flowing along orthogonal conduits into centerpiece.",
        ),
        (
            "rays_front",
            "runner_rays_front",
            "Rays_Front",
            render_rays_front_frame,
            "Foreground amber intrusion lances, pulsing cyber-lock corner brackets, glitch dashes, and sparks around centerpiece.",
            "8-frame high-urgency foreground breach streaks, pulsing lock brackets, and staggered twinkling perimeter sparks.",
        ),
    ]

    result: Dict[str, List[RunnerCanvas]] = {}
    for folder, slug, layer_name, fn, sil_notes, mot_notes in specs:
        asset_dir = root_dir / folder
        frames: List[RunnerCanvas] = []
        for fi in range(n_frames):
            canvas = fn(fi)
            canvas.save_pgrid(asset_dir / "frames" / f"f{fi:02d}.pgrid")
            if fi == 0:
                canvas.save_png(asset_dir / "master_f0.png", scale=1)
            frames.append(canvas)
        write_runner_visual_plan(
            asset_dir=asset_dir,
            slug=slug,
            width=BG_W,
            height=BG_H,
            palette_hex=WORLD_PALETTE_7,
            role="ui_fx_energy_rays",
            layer_id=folder,
            animated=not master_only,
            silhouette_notes=sil_notes,
            motion_notes=mot_notes,
            surface_class="emissive",
        )
        write_runner_scene(
            asset_dir=asset_dir,
            slug=slug,
            width=BG_W,
            height=BG_H,
            palette_hex=WORLD_PALETTE_7,
            layer_id=folder,
            layer_name=layer_name,
            semantic_role="vfx",
            material_id=f"{folder}_mat",
            num_frames=n_frames,
        )
        result[folder] = frames
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--master-only", action="store_true")
    args = parser.parse_args()
    build_ray_layers(master_only=args.master_only)
    mode = "master frame 0" if args.master_only else f"{NUM_FRAMES} frames"
    print(f"Built Runner Rays_Back, Rays_Mid, Rays_Front ({mode}) successfully.")
