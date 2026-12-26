# SDD ledger — plan: docs/superpowers/plans/2026-12-23-world-areas-m1-lab-plan.md (v2)

## Pre-flight Interface Scan
- Task 1 (`world_common.py`) -> Task 2 (`build_shared_station_bg.py`): `WorldCanvas`, `STATION_BG_PALETTE_7`, `CANVAS_W`, `CANVAS_H`, `write_world_visual_plan`, `write_world_scene`, `ROOT_DIR` — MATCH.
- Task 1 (`world_common.py`) -> Task 3 (`build_area01_lab.py`): `WorldCanvas`, `LAB_PALETTE_7`, `make_chamfered_mask`, `quantize_concept_to_backwall`, `VIEWPORT_OUTER`, `BEZEL_THICKNESS`, `PARALLAX_BLEED`, `LABEL_BAND_*`, `LOCK_BOX`, `write_world_visual_plan`, `write_world_scene` — MATCH.
- Tasks 1+2+3 -> Task 4 (`build_world_m1.py`): `build_shared_station_bg_assets`, `build_area01_lab_assets`, `render_m1_master_boards` (7 keys: `station_bg_far`, `station_bg_mid`, `lab_backwall`, `lab_fx_back`, `lab_hero`, `lab_fx_front`, `lab_forearch`) — MATCH.
- Tasks 1+4 -> Task 5 (`verify_world_deliverables.py`): `UNITY_WORLD_DIR`, `STATION_BG_PALETTE_7`, `LAB_PALETTE_7`, `make_chamfered_mask`, `VIEWPORT_OUTER`, `BEZEL_THICKNESS`, `PARALLAX_BLEED`, `LABEL_BAND_*`, `LOCK_BOX` — MATCH.
- Pre-flight status: ZERO interface conflicts.
- Task 1: complete (v2 constants, chamfer +-6px occlusion invariant, CIE-Lab BackWall quantizer, v2 4-board renderer; tests: test_world_common.py RED->GREEN 6/6 OK)
- Task 2: complete (World_Station_BG_Far 100% opaque full-bleed wrap-X & World_Station_BG_Mid 0.00% dark perimeter wrap-X; Pixelsmith plan check --strict 2/2 PASS, scene build --qa T1=0 T2=0 T3=0, visually inspected 2x wrap-X seam board)
- Task 3: Ruling: Built-in `image-generator` subagent returned `HTTP 503 UNAVAILABLE` (server capacity exhausted for `gemini-nano-banana-3`; instructions forbid retrying capacity errors and Blender MCP `generate_image` costs paid user credits). Decided to render `ArtSource/WorldAreas/area01_lab/raw_concept/lab_backwall_raw.png` deterministically using local headless Blender 5.3.1 (`D:\Blender 5.1\blender.exe --background`) via `render_lab_backwall_3d.py`, building a high-density 1-point perspective 3D Lab chamber matching `World.png`'s exact lighting & colors, then feeding it through `quantize_concept_to_backwall(...)` identically to Approach A. Cost if wrong: user sees the exact 2x side-by-side comparison vs `World.png` at Checkpoint 1 and can request an AI regeneration later if desired with zero wasted Unity exports.
- Task 3: complete (BackWall 3D-to-pixel + CIE-Lab 7-color lock; FX_Back 1.08% cov 0 dark blobs; Hero + diagonal struts/grounding; FX_Front 0 LOCK_BOX silver; ForeArch 0.00% outer #111b2b, 0 holes/leaks +-6px; Pixelsmith strict plan check 7/7 PASS, scene build --qa T1=0 T2=0)
- Task 4: Checkpoint 1 staged to world_m1_v2_master_previews/ and world_m1_master_frame0_review.md; awaiting mandatory user Master Frame 0 sign-off before rendering Frames 1..7 (Assets/Sprites/UI/World/ untouched)
- Task 4: complete (Checkpoint 1 Master Frame 0 v2 explicitly approved by user; proceeding to Task 5 full 8-frame production)
- Task 5: complete (38 clean files published to Assets/Sprites/UI/World/, 8/8 unit tests OK, 7/7 strict plan check, 7/7 QA T1=0 T2=0 with full QA-5 visual-plan, 7/7 package verify 9/9, verify_world_deliverables.py 100% PASS, all 8 frames visually inspected)
- Final review (fresh pro reviewer fca80bd6-1be7-48f9-b111-cb93baf3fe05): 0 Critical, 4 Important, 5 Minor
- Final: fixed floating overhead scanner-arm carriage sleds in Area01_Lab_Hero — test_hero_scanner_carriages_connected_to_gantry RED->GREEN, suite 8/8 OK
- Final: fixed hard horizontal y=335->336 bright floor reflection cutoff in Area01_Lab_BackWall — test_backwall_no_hard_label_band_cliff_at_y335 RED->GREEN, suite 8/8 OK
- Final: fixed verify_world_deliverables.py missing wrap-X seam MAE & F7->F0 wrap smoothness ratio assertions — verify_world_deliverables.py 7/7 PASS (100%)
- Final: fixed build_world_m1.py missing --visual-plan on scene build --qa & review-pack — confirmed 7/7 review_pack/qa_report.json have limited_no_visual_plan=False
- Final: minor (deferred): Severed-cable spark on FX_Front shifts +-2px relative to static ForeArch tip when horizontal parallax is enabled
- Final: minor (deferred): Pixelsmith Tier-3 heuristic checkerboard notes on diagonal trusses/cables when dither_policy=none (zero T1/T2 errors)
- Final: minor (deferred): Cleaner 3D-derived steel paneling on BackWall vs hand-weathered scuffs in World.png (accepted at Checkpoint 1)
- Final: minor (deferred): Minor unused imports / dead local variables / stale v1 .pyc in ArtSource/WorldAreas/_builders/
- Final: Ruling: Unity runtime UISpriteLoopAnimator wiring & Texture import settings — out of art-only scope per AGENTS.md Rule #1; documented in world_m1_walkthrough.md — cost if wrong: user follows walkthrough steps manually in Unity Inspector
- Final: Ruling: Areas 2..4 (REACTOR, NEXUS, BREACH) — reserved for Milestones 2..4 per approved roadmap — cost if wrong: none, built sequentially next
- Final: Ruling: Unrelated dirty working-tree files (MainMenu.unity, RunnerUI, Event, Tower) — untouched concurrent user work — cost if wrong: none, zero interference
- Final: Ruling: Re-running capacity-blocked AI image-generator for BackWall — Blender 5.3.1 3D-to-pixel output approved by user at Checkpoint 1 — cost if wrong: can drop any future concept PNG into raw_concept/lab_backwall_raw.png and re-run build_world_m1.py
- Final: Ruling: Chebyshev (+-6, +-6) square parallax (r=8.49px) — spec guarantees Euclidean r<=6px (+-6px axis-aligned, +-4px diagonal); documented in world_m1_walkthrough.md — cost if wrong: diagonal parallax beyond +-4px would require UI.Mask
