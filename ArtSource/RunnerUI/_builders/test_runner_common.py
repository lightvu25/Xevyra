"""Unit tests for runner_common.py (Task 1 TDD contract)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

BUILDERS_DIR = Path(__file__).resolve().parent
if str(BUILDERS_DIR) not in sys.path:
    sys.path.insert(0, str(BUILDERS_DIR))

import runner_common as rc  # noqa: E402


class TestRunnerCommon(unittest.TestCase):
    def test_locked_palettes_and_dimensions(self) -> None:
        self.assertEqual(
            rc.WORLD_PALETTE_7,
            ("#111b2b", "#253449", "#3c536b", "#71869a", "#a9b8c5", "#42c6d9", "#c77b3e"),
        )
        self.assertEqual(rc.STATIC_ICON_PALETTE, ("#ffffff",))
        self.assertEqual((rc.BG_W, rc.BG_H), (270, 480))
        self.assertEqual((rc.CENTER_W, rc.CENTER_H), (320, 320))
        self.assertEqual((rc.ICON_W, rc.ICON_H), (32, 32))
        self.assertEqual((rc.FOCAL_X, rc.FOCAL_Y), (135, 286))
        self.assertEqual(rc.NUM_FRAMES, 8)
        self.assertEqual(rc.FRAME_DURATION_MS, 125)

    def test_lineless_canvas_forbids_add_outline_and_keeps_binary_alpha(self) -> None:
        self.assertFalse(hasattr(rc.RunnerCanvas, "add_outline"))
        c7 = rc.RunnerCanvas(32, 32, rc.WORLD_PALETTE_7)
        c7.draw_iso_box_lineless(16, 16, 8, 5, 6, rc.C_LIGHT, rc.C_MID, rc.C_DARK, rc.C_SILVER)
        img = c7.to_grid().to_image()
        arr = np.array(img)
        alphas = set(np.unique(arr[:, :, 3]).tolist())
        self.assertTrue(alphas.issubset({0, 255}), f"Non-binary alpha: {alphas}")

        c1 = rc.RunnerCanvas(32, 32, rc.STATIC_ICON_PALETTE)
        c1.fill_rect(10, 10, 8, 8, 0)
        img1 = c1.to_grid().to_image()
        arr1 = np.array(img1)
        opaque = arr1[arr1[:, :, 3] == 255][:, :3]
        uniq = {tuple(row.tolist()) for row in np.unique(opaque, axis=0)}
        self.assertEqual(uniq, {(255, 255, 255)})

    def test_pack_4x2_sheet_exact_dimensions_and_pixel_parity(self) -> None:
        frames_bg = []
        for idx in range(8):
            c = rc.RunnerCanvas(rc.BG_W, rc.BG_H, rc.WORLD_PALETTE_7)
            c.fill_rect(idx * 10, idx * 20, 12, 12, idx % 7)
            frames_bg.append(c.to_grid().to_image())
        sheet_bg = rc.pack_4x2_sheet(frames_bg)
        self.assertEqual(sheet_bg.size, (1080, 960))
        self.assertLessEqual(max(sheet_bg.size), 2048)
        for idx, fimg in enumerate(frames_bg):
            col, row = idx % 4, idx // 4
            crop = sheet_bg.crop((col * rc.BG_W, row * rc.BG_H, (col + 1) * rc.BG_W, (row + 1) * rc.BG_H))
            self.assertEqual(np.count_nonzero(np.array(crop) != np.array(fimg)), 0)

        frames_c = [
            rc.RunnerCanvas(rc.CENTER_W, rc.CENTER_H, rc.WORLD_PALETTE_7, fill=i % 7).to_grid().to_image()
            for i in range(8)
        ]
        sheet_c = rc.pack_4x2_sheet(frames_c)
        self.assertEqual(sheet_c.size, (1280, 640))
        self.assertLessEqual(max(sheet_c.size), 2048)

    def test_render_parity_composite_alignment_and_sizes(self) -> None:
        blank_bg = Image.new("RGBA", (rc.BG_W, rc.BG_H), (0, 0, 0, 0))
        center = Image.new("RGBA", (rc.CENTER_W, rc.CENTER_H), (0, 0, 0, 0))
        # Paint exact center pixel of 320x320 centerpiece with cyan
        center.putpixel((160, 160), (66, 198, 217, 255))

        half = rc.render_parity_composite(
            blank_bg, blank_bg, blank_bg, blank_bg, blank_bg, blank_bg, center, half_res=True
        )
        self.assertEqual(half.size, (540, 960))
        # Backdrop pixel at top-left must be #171d2b
        self.assertEqual(half.getpixel((0, 0)), (23, 29, 43, 255))
        # Center pixel (160,160) of centerpiece maps to (FOCAL_X*2, FOCAL_Y*2) = (270, 572)
        self.assertEqual(half.getpixel((270, 572)), (66, 198, 217, 255))

        full = rc.render_parity_composite(
            blank_bg, blank_bg, blank_bg, blank_bg, blank_bg, blank_bg, center, half_res=False
        )
        self.assertEqual(full.size, (1080, 1920))
        # At full 1080x1920, centerpiece is 2x -> pixel (160,160) maps to (540, 1144)..(541, 1145)
        self.assertEqual(full.getpixel((540, 1144)), (66, 198, 217, 255))


if __name__ == "__main__":
    unittest.main()
