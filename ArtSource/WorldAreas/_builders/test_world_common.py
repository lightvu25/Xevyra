"""Unit tests for world_common.py (v2 Milestone 1 Task 1 TDD contract)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

import world_common as wc  # noqa: E402


class TestWorldCommonV2(unittest.TestCase):
    def test_v2_constants_and_locked_palettes(self) -> None:
        gdd_master = {
            "#080c14", "#111b2b", "#253449", "#3c536b", "#71869a",
            "#a9b8c5", "#174d59", "#42c6d9", "#c77b3e", "#ffad52",
        }
        self.assertEqual(
            wc.STATION_BG_PALETTE_7,
            ("#080c14", "#111b2b", "#253449", "#3c536b", "#71869a", "#174d59", "#42c6d9"),
        )
        self.assertEqual(
            wc.LAB_PALETTE_7,
            ("#111b2b", "#253449", "#3c536b", "#71869a", "#a9b8c5", "#42c6d9", "#c77b3e"),
        )
        for pal in (
            wc.STATION_BG_PALETTE_7,
            wc.LAB_PALETTE_7,
            wc.REACTOR_PALETTE_7,
            wc.NEXUS_PALETTE_7,
            wc.BREACH_PALETTE_7,
        ):
            self.assertEqual(len(pal), 7)
            self.assertTrue(set(pal).issubset(gdd_master))

        self.assertEqual((wc.CANVAS_W, wc.CANVAS_H), (270, 480))
        self.assertEqual(wc.MENU_BG_RGB, (33, 41, 56))  # Live MainMenuScreen #212938
        self.assertEqual(wc.VIEWPORT_OUTER, (12, 40, 257, 438))
        self.assertEqual((wc.VIEWPORT_CHAMFER, wc.BEZEL_THICKNESS, wc.PARALLAX_BLEED), (24, 14, 7))
        self.assertEqual((wc.LABEL_BAND_X0, wc.LABEL_BAND_X1), (56, 214))
        self.assertEqual((wc.LABEL_BAND_Y0, wc.LABEL_BAND_Y1), (336, 407))
        self.assertEqual(wc.LOCK_BOX, (121, 224, 149, 256))

    def test_lineless_canvas_and_wrap_x_wrapping(self) -> None:
        self.assertFalse(hasattr(wc.WorldCanvas, "add_outline"))
        c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.STATION_BG_PALETTE_7, wrap_x=True)
        c.fill_rect(265, 150, 12, 4, 2)
        for x in range(265, 270):
            self.assertEqual(c.pget(x, 151), 2)
        for x in range(0, 7):
            self.assertEqual(c.pget(x, 151), 2)
        self.assertEqual(c.pget(7, 151), -1)

        c.line(266, 200, 274, 200, 3)
        for x in (266, 269, 0, 4):
            self.assertEqual(c.pget(x, 200), 3)

        c.fill_poly([(264, 220), (276, 220), (276, 226), (264, 226)], 4)
        self.assertEqual(c.pget(268, 223), 4)
        self.assertEqual(c.pget(3, 223), 4)

        arr = np.array(c.to_grid().to_image())
        self.assertTrue(set(np.unique(arr[:, :, 3]).tolist()).issubset({0, 255}))

    def test_chamfer_parallax_occlusion_invariant(self) -> None:
        outer = wc.make_chamfered_mask(inset=0)
        bleed = wc.make_chamfered_mask(inset=wc.PARALLAX_BLEED)
        inner = wc.make_chamfered_mask(inset=wc.BEZEL_THICKNESS)

        self.assertEqual(outer.shape, (wc.CANVAS_H, wc.CANVAS_W))
        self.assertEqual(outer.dtype, np.bool_)

        # Outer mask must never exceed VIEWPORT_OUTER bounds
        ys, xs = np.where(outer)
        x0, y0, x1, y1 = wc.VIEWPORT_OUTER
        self.assertEqual((int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())), (x0, y0, x1, y1))

        # Maskless +-6px 2D circular parallax guarantee: zero overhang AND zero interior holes
        for dx, dy in [(-6, 0), (6, 0), (0, -6), (0, 6), (-4, -4), (4, 4), (-4, 4), (4, -4)]:
            shifted = np.zeros_like(bleed)
            src_y0 = max(0, -dy)
            src_y1 = min(wc.CANVAS_H, wc.CANVAS_H - dy)
            src_x0 = max(0, -dx)
            src_x1 = min(wc.CANVAS_W, wc.CANVAS_W - dx)
            shifted[src_y0 + dy : src_y1 + dy, src_x0 + dx : src_x1 + dx] = bleed[src_y0:src_y1, src_x0:src_x1]

            overhang = int(np.count_nonzero(shifted & ~outer))
            hole = int(np.count_nonzero(inner & ~shifted))
            self.assertEqual(overhang, 0, f"Overhang {overhang}px at shift ({dx},{dy})")
            self.assertEqual(hole, 0, f"Interior hole {hole}px at shift ({dx},{dy})")

    def test_quantize_concept_to_backwall_palette_clean_and_calm_label_band(self) -> None:
        # Synthetic high-res noisy RGB concept with bright cyan/white band across the lower floor
        h, w = 960, 540
        yy, xx = np.indices((h, w))
        rgb = np.zeros((h, w, 3), dtype=np.uint8)
        rgb[:, :, 0] = np.clip((xx * 180) // w + 20, 0, 255)
        rgb[:, :, 1] = np.clip((yy * 210) // h + 15, 0, 255)
        rgb[:, :, 2] = np.clip(((xx + yy) * 190) // (w + h) + 40, 0, 255)
        # Blast bright white/cyan noise directly across lower floor zone
        rgb[640:840, 90:450] = (180, 240, 255)
        src_img = Image.fromarray(rgb, "RGB")

        canvas = wc.quantize_concept_to_backwall(src_img, wc.LAB_PALETTE_7, inset=wc.PARALLAX_BLEED)
        self.assertEqual((canvas.width, canvas.height), (wc.CANVAS_W, wc.CANVAS_H))

        bleed_mask = wc.make_chamfered_mask(inset=wc.PARALLAX_BLEED)
        opaque = canvas.data >= 0
        # 1) Strictly matches inset=7 chamfered octagon
        self.assertEqual(int(np.count_nonzero(opaque != bleed_mask)), 0)

        # 2) Exact 7-color subset & binary alpha
        img = canvas.to_grid().to_image()
        arr = np.array(img)
        self.assertTrue(set(np.unique(arr[:, :, 3]).tolist()).issubset({0, 255}))
        allowed = {wc.parse_hex(h) for h in wc.LAB_PALETTE_7}
        used = {tuple(int(v) for v in px) for px in np.unique(arr[arr[:, :, 3] == 255][:, :3], axis=0)}
        self.assertTrue(used.issubset(allowed))

        # 3) Calm dual-scale LABEL_BAND: bright accents (C_SILVER=4, C_CYAN=5, C_AMBER=6) < 3.5%
        band = canvas.data[wc.LABEL_BAND_Y0 : wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        bright_ratio = float(np.count_nonzero(np.isin(band, [wc.C_SILVER, wc.C_CYAN, wc.C_AMBER]))) / band.size
        self.assertLess(bright_ratio, 0.035)

    def test_pack_4x2_sheet_exact_parity(self) -> None:
        frames = []
        for idx in range(8):
            c = wc.WorldCanvas(wc.CANVAS_W, wc.CANVAS_H, wc.LAB_PALETTE_7)
            c.fill_rect(20 + idx * 12, 80 + idx * 15, 10, 10, idx % 7)
            frames.append(c.to_grid().to_image())
        sheet = wc.pack_4x2_sheet(frames)
        self.assertEqual(sheet.size, (1080, 960))
        self.assertLessEqual(max(sheet.size), 2048)
        for idx, fimg in enumerate(frames):
            col, row = idx % 4, idx // 4
            crop = sheet.crop((col * wc.CANVAS_W, row * wc.CANVAS_H, (col + 1) * wc.CANVAS_W, (row + 1) * wc.CANVAS_H))
            self.assertEqual(np.count_nonzero(np.array(crop) != np.array(fimg)), 0)

    def test_v2_parity_composite_both_scales(self) -> None:
        blank = Image.new("RGBA", (wc.CANVAS_W, wc.CANVAS_H), (0, 0, 0, 0))
        hero = Image.new("RGBA", (wc.CANVAS_W, wc.CANVAS_H), (0, 0, 0, 0))
        hero.putpixel((135, 240), (66, 198, 217, 255))

        comp_3x = wc.render_world_parity_composite(
            blank, blank, blank, blank, hero, blank, blank, area_scale=3.0
        )
        self.assertEqual(comp_3x.size, (1080, 1920))
        self.assertEqual(comp_3x.getpixel((0, 0)), (33, 41, 56, 255))  # Live #212938 backdrop
        self.assertEqual(comp_3x.getpixel((540, 996)), (66, 198, 217, 255))

        comp_3125x = wc.render_world_parity_composite(
            blank, blank, blank, blank, hero, blank, blank, area_scale=3.125
        )
        self.assertEqual(comp_3125x.size, (1080, 1920))
        self.assertEqual(comp_3125x.getpixel((540, 996)), (66, 198, 217, 255))

    def test_backwall_no_hard_label_band_cliff_at_y335(self) -> None:
        # Bright cyan floor reflection crossing y=328..345 must smoothly step down before y=336
        # so zero abrupt bright cyan/silver cliff peeks out right below Hero's y=334 contact shadow.
        h, w = 960, 540
        rgb = np.full((h, w, 3), (37, 52, 73), dtype=np.uint8)
        # Blast bright cyan across the floor band spanning y=320..360 in native coords
        rgb[580:760, 80:460] = (66, 198, 217)
        canvas = wc.quantize_concept_to_backwall(Image.fromarray(rgb, "RGB"), wc.LAB_PALETTE_7, inset=wc.PARALLAX_BLEED)
        row_335 = canvas.data[wc.LABEL_BAND_Y0 - 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        bright_335 = float(np.count_nonzero(np.isin(row_335, [wc.C_LIGHT, wc.C_SILVER, wc.C_CYAN, wc.C_AMBER]))) / row_335.size
        self.assertLess(bright_335, 0.05, f"Row y=335 still has hard bright cliff ({bright_335*100:.1f}%) into LABEL_BAND")

    def test_hero_scanner_carriages_connected_to_gantry(self) -> None:
        import build_area01_lab as lab_b

        hero = lab_b.build_lab_hero(0)
        # Overhead gantry rail must connect left sled (x=79) through central coupler to right sled (x=191)
        # with zero completely transparent column across x=74..196 within ceiling gantry rows y=60..70
        band = hero.data[60:71, 74:197]
        col_has_pixel = np.any(band >= 0, axis=0)
        gaps = int(np.count_nonzero(~col_has_pixel))
        self.assertEqual(gaps, 0, f"Found {gaps} transparent gap columns between scanner carriages and central coupler")

    def test_quantize_reactor_backwall_calm_floor_and_no_y335_cliff(self) -> None:
        # Verify REACTOR_PALETTE_7 index constants and multi-palette calm floor darkening (y=326..407)
        self.assertEqual(
            (wc.R_VOID, wc.R_DARK, wc.R_MID, wc.R_LIGHT, wc.R_SILVER, wc.R_AMBER, wc.R_GOLD),
            (0, 1, 2, 3, 4, 5, 6),
        )
        self.assertTrue(callable(getattr(wc, "render_area_master_boards", None)))

        h, w = 960, 540
        rgb = np.full((h, w, 3), (37, 52, 73), dtype=np.uint8)
        # Blast intense molten orange-gold (#ffad52) & industrial amber (#c77b3e) glare across y=318..412
        rgb[570:850, 80:460] = (255, 173, 82)
        rgb[620:760, 120:420] = (199, 123, 62)

        canvas = wc.quantize_concept_to_backwall(
            Image.fromarray(rgb, "RGB"),
            palette_hex=wc.REACTOR_PALETTE_7,
            inset=wc.PARALLAX_BLEED,
            calm_label_band=True,
        )
        bleed_mask = wc.make_chamfered_mask(inset=wc.PARALLAX_BLEED)
        self.assertEqual(int(np.count_nonzero((canvas.data >= 0) != bleed_mask)), 0)

        arr = np.array(canvas.to_grid().to_image())
        allowed = {wc.parse_hex(hx) for hx in wc.REACTOR_PALETTE_7}
        used = {tuple(int(v) for v in px) for px in np.unique(arr[arr[:, :, 3] == 255][:, :3], axis=0)}
        self.assertTrue(used.issubset(allowed))
        # Strictly zero cyan (#42c6d9)
        self.assertNotIn((66, 198, 217), used)

        # Bright accents (R_SILVER=4, R_AMBER=5, R_GOLD=6) must be < 3.5% in LABEL_BAND & < 5% at y=335
        band = canvas.data[wc.LABEL_BAND_Y0 : wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        bright_ratio = float(np.count_nonzero(np.isin(band, [wc.R_SILVER, wc.R_AMBER, wc.R_GOLD]))) / band.size
        self.assertLess(bright_ratio, 0.035)

        row_335 = canvas.data[wc.LABEL_BAND_Y0 - 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        bright_335 = float(np.count_nonzero(np.isin(row_335, [wc.R_LIGHT, wc.R_SILVER, wc.R_AMBER, wc.R_GOLD]))) / row_335.size
        self.assertLess(bright_335, 0.05)

    def test_reactor_hero_ceiling_gantry_connected(self) -> None:
        import build_area02_reactor as rx_b

        hero = rx_b.build_reactor_hero(0)
        # Continuous riveted overhead gantry girder must connect left & right thermal shutter rigs
        # into the central exhaust hood with zero transparent gap columns across x=72..198 in y=60..70
        band = hero.data[60:71, 72:199]
        col_has_pixel = np.any(band >= 0, axis=0)
        gaps = int(np.count_nonzero(~col_has_pixel))
        self.assertEqual(gaps, 0, f"Found {gaps} transparent gap columns on Reactor_Hero overhead gantry")

    def test_nexus_and_breach_hero_gantry_and_calm_floors(self) -> None:
        import build_area03_nexus as nx_b
        import build_area04_breach as br_b

        # Verify continuous ceiling gantry across x=72..198 in y=60..70 for BOTH Nexus & Breach Heroes
        for name, hero in [("Nexus", nx_b.build_nexus_hero(0)), ("Breach", br_b.build_breach_hero(0))]:
            band = hero.data[60:71, 72:199]
            gaps = int(np.count_nonzero(~np.any(band >= 0, axis=0)))
            self.assertEqual(gaps, 0, f"Found {gaps} transparent gap columns on {name}_Hero overhead gantry")

        # Verify NEXUS_PALETTE_7 & BREACH_PALETTE_7 calm floor quantization & zero y=335 bright cliff
        h, w = 960, 540
        rgb = np.full((h, w, 3), (37, 52, 73), dtype=np.uint8)
        rgb[570:850, 80:460] = (255, 173, 82)
        rgb[620:760, 120:420] = (66, 198, 217)
        src = Image.fromarray(rgb, "RGB")

        nx_c = wc.quantize_concept_to_backwall(
            src,
            palette_hex=wc.NEXUS_PALETTE_7,
            inset=wc.PARALLAX_BLEED,
            calm_label_band=True,
            calm_remap={wc.N_SILVER: wc.N_MID, wc.N_TEAL: wc.N_DARK, wc.N_CYAN: wc.N_DARK, wc.N_GOLD: wc.N_DARK},
        )
        nx_band = nx_c.data[wc.LABEL_BAND_Y0 - 1 : wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        self.assertEqual(int(np.count_nonzero(np.isin(nx_band, [wc.N_SILVER, wc.N_CYAN, wc.N_GOLD]))), 0)

        br_c = wc.quantize_concept_to_backwall(src, palette_hex=wc.BREACH_PALETTE_7, inset=wc.PARALLAX_BLEED, calm_label_band=True)
        br_band = br_c.data[wc.LABEL_BAND_Y0 - 1 : wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        self.assertEqual(int(np.count_nonzero(np.isin(br_band, [wc.B_SILVER, wc.B_CYAN, wc.B_GOLD]))), 0)

    def test_backwall_no_y407_or_y325_floor_cliff_on_nexus(self) -> None:
        # Bright floor glare spanning y=320..425 must stay calm across y=408 (no 27.7% silver stripe below LABEL_BAND)
        # and y=325 (no hard bright cliff outside pedestal flanks).
        h, w = 960, 540
        rgb = np.full((h, w, 3), (37, 52, 73), dtype=np.uint8)
        rgb[560:900, 60:480] = (169, 184, 197)  # bright silver across entire lower floor
        src = Image.fromarray(rgb, "RGB")
        nx_c = wc.quantize_concept_to_backwall(
            src,
            palette_hex=wc.NEXUS_PALETTE_7,
            inset=wc.PARALLAX_BLEED,
            calm_label_band=True,
            calm_remap={wc.N_SILVER: wc.N_MID, wc.N_TEAL: wc.N_DARK, wc.N_CYAN: wc.N_DARK, wc.N_GOLD: wc.N_DARK},
        )
        row_408 = nx_c.data[wc.LABEL_BAND_Y1 + 1, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        bright_408 = float(np.count_nonzero(np.isin(row_408, [wc.N_SILVER, wc.N_CYAN, wc.N_GOLD]))) / row_408.size
        self.assertLess(bright_408, 0.05, f"Row y=408 has bright horizontal cliff ({bright_408*100:.1f}%) below LABEL_BAND")

        row_325 = nx_c.data[wc.LABEL_BAND_Y0 - 11, wc.LABEL_BAND_X0 : wc.LABEL_BAND_X1 + 1]
        bright_325 = float(np.count_nonzero(np.isin(row_325, [wc.N_SILVER, wc.N_CYAN, wc.N_GOLD]))) / row_325.size
        self.assertLess(bright_325, 0.05, f"Row y=325 has bright horizontal cliff ({bright_325*100:.1f}%)")

    def test_breach_lock_plaque_anchored_to_pedestal(self) -> None:
        from collections import deque
        import build_area04_breach as br_b

        hero = br_b.build_breach_hero(0)
        opaque = hero.data >= 0
        # Start BFS from center of LOCK_BOX containment shield (x=135, y=238) and prove it connects to pedestal (y=315)
        start = (238, 135)
        self.assertTrue(bool(opaque[start]), "Expected opaque shield at (135, 238)")
        visited = {start}
        q = deque([start])
        reached_pedestal = False
        while q:
            y, x = q.popleft()
            if y >= 315:
                reached_pedestal = True
                break
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    if dy == 0 and dx == 0:
                        continue
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < hero.height and 0 <= nx < hero.width and opaque[ny, nx] and (ny, nx) not in visited:
                        visited.add((ny, nx))
                        q.append((ny, nx))
        self.assertTrue(reached_pedestal, "LOCK_BOX containment shield in Breach_Hero is detached/floating above pedestal!")


if __name__ == "__main__":
    unittest.main()
