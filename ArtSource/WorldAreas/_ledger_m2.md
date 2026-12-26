# SDD ledger — plan: docs/superpowers/plans/2026-12-24-world-areas-m2-reactor-plan.md

## Pre-flight Interface Scan
- Task 1 (`world_common.py`) -> Task 2 (`build_area02_reactor.py`): `WorldCanvas`, `REACTOR_PALETTE_7`, `R_VOID..R_GOLD`, `make_chamfered_mask`, `quantize_concept_to_backwall(..., calm_remap=...)`, `VIEWPORT_OUTER`, `BEZEL_THICKNESS`, `PARALLAX_BLEED`, `LABEL_BAND_*`, `LOCK_BOX`, `write_world_visual_plan`, `write_world_scene` — MATCH.
- Tasks 1+2 -> Task 3 (`build_world_m2.py`): `build_area02_reactor_assets`, `render_area_master_boards` (5 area keys: `backwall`, `fx_back`, `hero`, `fx_front`, `forearch` + `station_far`, `station_mid`, `carousel_neighbor`) — MATCH.
- Tasks 1+3 -> Task 4 (`verify_world_m2_deliverables.py`): `UNITY_WORLD_DIR`, `REACTOR_PALETTE_7`, `make_chamfered_mask`, `VIEWPORT_OUTER`, `BEZEL_THICKNESS`, `PARALLAX_BLEED`, `LABEL_BAND_*`, `LOCK_BOX` — MATCH.
- Pre-flight status: ZERO interface conflicts.
- Task 1: complete (world_common.py multi-area R_VOID..R_GOLD, calm_remap, render_area_master_boards + 2-card carousel preview; tests: test_world_common.py RED->GREEN 9/9 OK)
- Task 2: complete (Blender 5.3.1 3D Thermal Corridor BackWall + 4 high-density Reactor layers; continuous ceiling gantry rail; bulbous turbine core + curved pressure return manifolds; tests: test_world_common.py RED->GREEN 10/10 OK; Pixelsmith plan check --strict 5/5 PASS, scene build --visual-plan --qa T1=0 T2=0)
- Task 3: Checkpoint 1 staged to world_m2_master_previews/ and world_m2_master_frame0_review.md; awaiting mandatory user Master Frame 0 sign-off before rendering Frames 1..7 (Assets/Sprites/UI/World/Area02_Reactor/ does not exist yet)
- Task 4 (M2 Reactor): complete (34 clean files published to Assets/Sprites/UI/World/Area02_Reactor/, 5/5 strict plan check, 5/5 QA T1=0 T2=0 with full QA-5, 5/5 package verify 9/9, verify_world_all_deliverables.py 72/72 PASS)
- Milestone 3 (Area 3 NEXUS): complete (34 clean files published to Assets/Sprites/UI/World/Area03_Nexus/, 5/5 strict plan check, 5/5 QA T1=0 T2=0 with full QA-5, 5/5 package verify 9/9, verify_world_all_deliverables.py 106/106 PASS)
- Milestone 4 (Area 4 BREACH): complete (34 clean files published to Assets/Sprites/UI/World/Area04_Breach/, 5/5 strict plan check, 5/5 QA T1=0 T2=0 with full QA-5, 5/5 package verify 9/9, verify_world_all_deliverables.py 140/140 PASS, 11/11 TDD tests OK, all 8 frames + 4-card carousel visually inspected)
- Final review M2-M4 (fresh pro reviewer 1614c5f3-cddb-4e59-bfeb-0325c42e2be8): 0 Critical, 3 Important, 6 Minor
- Final: fixed Area04_Breach_BackWall flat cyan/gold blowouts & low detail density — added bolted jaw ribs, recessed grooves, exposed rebar, clustered snapped pipes with collars & restrained cyan/gold area lights in render_breach_backwall_3d.py; rebuilt & visually verified
- Final: fixed hard unfeathered calm_remap floor cutoff at y=407->408 & y=325->326 — test_backwall_no_y407_or_y325_floor_cliff_on_nexus RED->GREEN, Nexus y=408 silver px 44->0, suite 13/13 OK
- Final: fixed detached floating LOCK_BOX plaque in Area04_Breach_Hero — anchored via twin sheared steel stanchions, central blast spine & coiled conduits; test_breach_lock_plaque_anchored_to_pedestal RED->GREEN, suite 13/13 OK
- Final: also fixed missing em-dash glyph (\u2014 -> -) in world_all4_areas_carousel.png title while rebuilding M4
- Final: minor (deferred): 4-card carousel preview uses compact 46px gap (vs 80px native / 240px at 3x live WorldScrollView shown on individual 2-card carousel boards)
- Final: minor (deferred): Area03_Nexus_FX_Front ricochet laser segment angles vary (53..90 deg) vs comments saying 45-deg, and mid-bridge y=226..254 is intentionally calm dark steel behind LOCK_BOX
- Final: minor (deferred): verify_world_all_deliverables.py checks QA-5 via substring + manifest/bounds rather than parsing JSON tier1/tier2 fields (already independently verified T1=0/T2=0/indet=0 on all 15 M2-M4 reports)
- Final: minor (deferred): Docstring width says x=64..206 vs exact 142px fill x=64..205; _ledger_m2.md references verify_world_m2_deliverables.py consolidated into verify_world_all_deliverables.py
- Final: minor (deferred): Area01_Lab baseline (M1, preserved untouched) has 45.14% bright cyan/silver behind LOCK_BOX when full-brightness unlocked (reads clearly with 0.72x disabled tint)
- Final: Ruling: Live Unity runtime import settings, UISpriteLoopAnimator wiring & ASTC/ETC2 VRAM testing — excluded per AGENTS.md Rule #1 (0% Unity Editor edits); documented in world_all4_walkthrough.md — cost if wrong: user applies settings manually in Inspector
- Final: Ruling: Pre-existing dirty git state (MainMenu.unity, RunnerUI, Event, Tower, UISpriteLoopAnimator.cs) — untouched concurrent user work — cost if wrong: none
- Final: Ruling: Static 4x2 contact-sheet review (plus exported looping GIFs for user preview) — sufficient verification of 8-frame continuity — cost if wrong: user can preview the staged 540x960 GIFs directly in walkthrough
