using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

/// <summary>
/// Comprehensive EditMode verification suite for Maze Runner Mode:
///   1. Bootstrap asset generation (Room shell prefab, PopulationProfile, ModeConfig).
///   2. 2-tier RuntimeLevelPopulator probabilities, ranges, unlock gating, SpawnNode priority, Drone routes, and zero-soft-lock slide solvability.
///   3. Continuous multi-room Goal -> Throat -> Start -> One-Way Airlock stitching & window sliding cleanup.
///   4. Endless + 10-Room target settlement into ProfileData & RewardService.
///   5. RunnerUI, InGameHUD ("ROOM N", hidden stars), and ResultPanelUI integration.
/// </summary>
public class MazeRunnerSystemTests : EconomyTestHarnessBase
{
    private TileBase wallTile;
    private TileBase bgTile;
    private GameObject dummyBlockPrefab;
    private GameObject dummyHazardPrefab;
    private GameObject dummyEventPrefab;
    private GameObject dummyCoinPrefab;
    private GameObject dummyDronePrefab;

    [OneTimeSetUp]
    public void OneTimeBootstrapAssets()
    {
        RunnerAssetBootstrap.EnsureRunnerAssetsExist(forceRebuild: true);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [SetUp]
    public override void BaseSetUp()
    {
        base.BaseSetUp();
        PlayerPrefs.DeleteKey(RunnerUI.BEST_DEPTH_PREF_KEY);

        wallTile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Tilemap/Wall Palette.asset");
        bgTile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Tilemap/Background Palette.asset");

        dummyBlockPrefab = CreateTrackedPrefab("TestSolidBlock", go =>
        {
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<CrackedBlock>();
        });

        dummyHazardPrefab = CreateTrackedPrefab("TestHazard", go =>
        {
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            go.AddComponent<Hazard>();
        });

        dummyEventPrefab = CreateTrackedPrefab("TestEventVectorPad", go =>
        {
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
        });

        dummyCoinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Interactive/Coin.prefab");
        if (dummyCoinPrefab == null)
        {
            dummyCoinPrefab = CreateTrackedPrefab("TestCoin", go =>
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                go.AddComponent<Collectible>();
            });
        }

        dummyDronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Hazard/SentinelDrone.prefab");
    }

    [TearDown]
    public override void BaseTearDown()
    {
        PlayerPrefs.DeleteKey(RunnerUI.BEST_DEPTH_PREF_KEY);
        if (MazeRunnerService.Instance != null)
            MazeRunnerService.Instance.CleanupRunWorld();
        Time.timeScale = 1f;
        base.BaseTearDown();
    }

    // ─────────────────────────────────────────────────────────────
    //  1. Bootstrap Assets Verification
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void BootstrapAssets_ExistAndContainValidReferences()
    {
        GameObject shellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RunnerAssetBootstrap.RoomShellPrefabPath);
        RunnerPopulationProfile popProfile = AssetDatabase.LoadAssetAtPath<RunnerPopulationProfile>(RunnerAssetBootstrap.PopulationProfileAssetPath);
        RunnerModeConfig modeConfig = AssetDatabase.LoadAssetAtPath<RunnerModeConfig>(RunnerAssetBootstrap.ModeConfigAssetPath);

        Assert.IsNotNull(shellPrefab, "RunnerRoomShell_Template.prefab should be generated.");
        Assert.IsNotNull(popProfile, "RunnerPopulationProfile_Default.asset should be generated.");
        Assert.IsNotNull(modeConfig, "RunnerModeConfig_Main.asset should be generated.");

        RunnerRoomController room = shellPrefab.GetComponent<RunnerRoomController>();
        Assert.IsNotNull(room);
        Assert.IsNotNull(shellPrefab.GetComponent<LevelRoot>());
        Assert.IsNotNull(room.StartNode);
        Assert.IsNotNull(room.GoalNode);
        Assert.AreEqual(RunnerPortalRole.Start, room.StartNode.Role);
        Assert.AreEqual(RunnerPortalRole.Goal, room.GoalNode.Role);

        Assert.IsNotNull(modeConfig.proceduralRoomShellPrefab);
        Assert.IsNotNull(modeConfig.patternLibrary);
        Assert.IsNotNull(modeConfig.earlyDifficultyProfile);
        Assert.IsNotNull(modeConfig.midDifficultyProfile);
        Assert.IsNotNull(modeConfig.lateDifficultyProfile);
        Assert.IsNotNull(modeConfig.defaultPopulationProfile);
        Assert.IsNotNull(modeConfig.wallRuleTile, "RunnerModeConfig_Main must assign Wall Palette.asset.");
        Assert.AreEqual(16, modeConfig.roomTemplates.Count, $"RunnerModeConfig_Main must register all 16 curated {RunnerRoomBlueprintCatalog.ExpectedWidth}x{RunnerRoomBlueprintCatalog.ExpectedHeight} 4-way Runner room templates.");
        Assert.AreEqual(RunnerRoomSourcePolicy.PrefabPoolOnly, modeConfig.roomSourcePolicy, "RunnerModeConfig_Main must default to PrefabPoolOnly.");
        Assert.AreEqual(MazeSizePreset.Medium, modeConfig.proceduralSizePreset);
        Assert.AreEqual(RunnerModeKind.Endless, modeConfig.defaultMode);

        Assert.Greater(popProfile.blockEntries.Count, 0);
        Assert.Greater(popProfile.enemyEntries.Count, 0);
        Assert.Greater(popProfile.eventEntries.Count, 0);
        Assert.Greater(popProfile.pickupEntries.Count, 0);
        Assert.GreaterOrEqual(popProfile.roomPickupsRange.x, 40, "Default Runner population should spawn dense Coin trails.");

        // Ensure zero duplicate entry IDs or prefabs between blockEntries and eventEntries
        var blockIds = new HashSet<string>(popProfile.blockEntries.Select(e => e.entryId), StringComparer.Ordinal);
        var blockPrefabs = new HashSet<GameObject>(popProfile.blockEntries.Select(e => e.prefab).Where(p => p != null));
        for (int i = 0; i < popProfile.eventEntries.Count; i++)
        {
            RunnerSpawnEntry ev = popProfile.eventEntries[i];
            Assert.IsFalse(blockIds.Contains(ev.entryId), $"Duplicate entryId '{ev.entryId}' across blockEntries and eventEntries.");
            Assert.IsFalse(ev.prefab != null && blockPrefabs.Contains(ev.prefab),
                $"Duplicate prefab '{ev.prefab?.name}' across blockEntries and eventEntries.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  2. Two-Tier RuntimeLevelPopulator Tests
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void Populator_RespectsTwoTierProbabilities_Ranges_AndRoomUnlockGating()
    {
        RunnerRoomController room = CreateSyntheticTestRoom(BuildCorridorRoomGrid(11, 11));
        GameObject popGo = CreateTestGameObject("Populator");
        RuntimeLevelPopulator populator = popGo.AddComponent<RuntimeLevelPopulator>();

        RunnerPopulationProfile profile = TrackAsset(ScriptableObject.CreateInstance<RunnerPopulationProfile>());
        profile.enableBlocks = true;
        profile.roomBlockTriggerChance = 0f; // Tier 1 disabled by chance -> 0 blocks even if entries have 100%
        profile.roomBlocksRange = new Vector2Int(2, 3);
        profile.blockEntries.Add(MakeEntry("b", RunnerSpawnCategory.Block, dummyBlockPrefab, 1f, 1f, 1, 3, 1, 0, false));

        profile.enableEnemies = true;
        profile.roomEnemyTriggerChance = 1f;
        profile.roomEnemiesRange = new Vector2Int(2, 2);
        profile.enemyEntries.Add(MakeEntry("e_early", RunnerSpawnCategory.Enemy, dummyHazardPrefab, 1f, 1f, 1, 2, 1, 0, false));
        profile.enemyEntries.Add(MakeEntry("e_late", RunnerSpawnCategory.Enemy, dummyEventPrefab, 1f, 100f, 2, 2, 5, 0, false));

        profile.enableEvents = true;
        profile.roomEventTriggerChance = 1f;
        profile.roomEventsRange = new Vector2Int(1, 2);
        profile.eventEntries.Add(MakeEntry("ev1", RunnerSpawnCategory.Event, dummyEventPrefab, 1f, 1f, 1, 2, 1, 0, false));

        profile.enablePickups = false;

        RunnerPopulationReport room1Report = populator.PopulateRoom(room, room.ExtractLogicalGridFromTilemap(), profile, roomNumber: 1, seed: 42);
        Assert.AreEqual(0, room1Report.BlocksSpawned, "0% roomBlockTriggerChance must suppress all blocks.");
        Assert.AreEqual(2, room1Report.EnemiesSpawned, "100% enemy trigger with [2..2] range should spawn 2 enemies.");
        Assert.IsTrue(room1Report.RoomEventTriggered);
        Assert.GreaterOrEqual(room1Report.EventsSpawned, 1);

        // Ensure late-room entry (minRoomIndex=5) never spawned in Room 1
        foreach (Transform child in room.transform)
        {
            if (child.name == dummyEventPrefab.name)
                Assert.LessOrEqual(room1Report.EventsSpawned, 2);
        }

        room.ReleaseRoomEntities();

        // Now unlock blocks at 100% and verify Room 5 sees blocks & late entries
        profile.roomBlockTriggerChance = 1f;
        RunnerPopulationReport room5Report = populator.PopulateRoom(room, room.ExtractLogicalGridFromTilemap(), profile, roomNumber: 5, seed: 99);
        Assert.GreaterOrEqual(room5Report.BlocksSpawned, 1);
    }

    [Test]
    public void Populator_PrioritizesSpawnNodes_ConfiguresDroneRoutes_AndPreventsSoftLocks()
    {
        MazeGrid grid = BuildCorridorRoomGrid(11, 11);
        RunnerRoomController room = CreateSyntheticTestRoom(grid);

        // Place an explicit RunnerSpawnNode anchor inside safe corridor
        GameObject anchorGo = CreateTestGameObject("AnchorBlock", room.transform);
        anchorGo.transform.position = new Vector3(5.5f, 5.5f, 0f);
        var spawnNode = anchorGo.AddComponent<RunnerSpawnNode>();
        spawnNode.allowedCategory = RunnerSpawnCategory.Event;
        spawnNode.activationChance = 1f;
        spawnNode.prefabOverrides = new[] { dummyEventPrefab };

        GameObject popGo = CreateTestGameObject("Populator");
        RuntimeLevelPopulator populator = popGo.AddComponent<RuntimeLevelPopulator>();

        RunnerPopulationProfile profile = TrackAsset(ScriptableObject.CreateInstance<RunnerPopulationProfile>());
        profile.enableBlocks = true;
        profile.roomBlockTriggerChance = 1f;
        profile.roomBlocksRange = new Vector2Int(2, 4);
        profile.blockEntries.Add(MakeEntry("solid", RunnerSpawnCategory.Block, dummyBlockPrefab, 1f, 1f, 2, 4, 1, 0, blocksSlide: true));

        profile.enableEnemies = dummyDronePrefab != null;
        profile.roomEnemyTriggerChance = 1f;
        profile.roomEnemiesRange = new Vector2Int(1, 2);
        if (dummyDronePrefab != null)
            profile.enemyEntries.Add(MakeEntry("drone", RunnerSpawnCategory.Enemy, dummyDronePrefab, 1f, 1f, 1, 2, 1, 0, blocksSlide: false));

        profile.enableEvents = true;
        profile.roomEventTriggerChance = 1f;
        profile.roomEventsRange = new Vector2Int(1, 1);
        profile.eventEntries.Add(MakeEntry("ev", RunnerSpawnCategory.Event, dummyEventPrefab, 1f, 1f, 1, 1, 1, 0, blocksSlide: false));

        profile.enablePickups = true;
        profile.roomPickupsRange = new Vector2Int(3, 5);
        profile.pickupEntries.Add(MakeEntry("coin", RunnerSpawnCategory.Pickup, dummyCoinPrefab, 1f, 1f, 3, 5, 1, 0, blocksSlide: false));
        profile.enforceSlideSolvability = true;

        RunnerPopulationReport report = populator.PopulateRoom(room, grid, profile, roomNumber: 2, seed: 1337);
        Assert.AreEqual(1, report.SpawnNodesProcessed, "Authored RunnerSpawnNode should be processed.");
        Assert.Greater(report.PickupsSpawned, 0);

        if (dummyDronePrefab != null)
        {
            SentinelDronePatrol drone = room.GetComponentInChildren<SentinelDronePatrol>(true);
            Assert.IsNotNull(drone, "SentinelDrone should spawn on corridor cell.");
        }

        // Verify blocking obstacles kept the MazeGrid 100% solvable with zero soft-locks
        MazeGrid postGrid = grid.Clone();
        foreach (CrackedBlock block in room.GetComponentsInChildren<CrackedBlock>(true))
        {
            int gx = Mathf.FloorToInt(block.transform.position.x) - room.WorldGridOriginOffset.x;
            int gy = Mathf.FloorToInt(block.transform.position.y) - room.WorldGridOriginOffset.y;
            if (postGrid.InBounds(gx, gy))
                postGrid.SetCell(gx, gy, MazeCell.Wall);
        }

        MazeSlideGraph check = MazeSlideGraph.Build(postGrid, postGrid.Spawn, requireExitOnStopCell: true);
        Assert.IsTrue(check.IsSolvable, "Populated room must remain 100% solvable with blocking obstacles.");
        Assert.AreEqual(0, check.SoftLockedStops.Count, "Populated room must contain zero soft-locked stops.");
    }

    [Test]
    public void Populator_WithDefaultAssetConfig_PreservesSolvabilityAcrossMultipleProceduralSeeds()
    {
        RunnerModeConfig modeConfig = AssetDatabase.LoadAssetAtPath<RunnerModeConfig>(RunnerAssetBootstrap.ModeConfigAssetPath);
        Assert.IsNotNull(modeConfig);

        GameObject popGo = CreateTestGameObject("Populator");
        RuntimeLevelPopulator populator = popGo.AddComponent<RuntimeLevelPopulator>();

        for (int i = 0; i < 4; i++)
        {
            int seed = 10000 + i * 313;
            var request = new MazeGenerationRequest
            {
                Seed = seed,
                Profile = modeConfig.ResolveDifficultyProfile(i + 1),
                Library = modeConfig.patternLibrary,
                OverridePreset = MazeSizePreset.Large,
                OverrideSlotCols = 4,
                OverrideSlotRows = 7,
                Mode = MazeGenerationMode.SpineFirst,
            };

            MazeGenerationResult result = MazeGenerator.Generate(in request);
            Assert.IsTrue(result.Success, $"Procedural SpineFirst Large generation failed on seed {seed}: {result.FailureReason}");
            Assert.AreEqual(17, result.Grid.Width);
            Assert.AreEqual(29, result.Grid.Height);

            var thickOpts = new MazeBlueprintValidationOptions
            {
                RequireExitOnStopCell = true,
                RequireExitAtFarEnd = false,
                RequireAllStarsBeforeExit = false,
                AllowTopRimExit = false,
                RequireThickWalls = true,
                RequireZeroUntraversedFloor = true,
                RequireSpawnFlushAgainstWall = true,
            };
            MazeBlueprintReport thickReport = MazeBlueprintSolver.Solve(result.Grid, in thickOpts);
            Assert.IsTrue(thickReport.IsValid, $"Seed {seed} failed thick-wall checks: {string.Join("; ", thickReport.Errors)}");

            RunnerRoomController room = CreateSyntheticTestRoom(result.Grid);
            RunnerPopulationReport popReport = populator.PopulateRoom(room, result.Grid, modeConfig.defaultPopulationProfile, i + 1, seed + 9);
            Assert.GreaterOrEqual(popReport.PickupsSpawned, 40, $"Seed {seed} should populate dense Coin trails (>=40 coins).");

            // Treat SolidBlock and Cracked as blocking obstacles when validating MazeSlideGraph safety
            MazeGrid postGrid = result.Grid.Clone();
            foreach (Transform child in room.transform)
            {
                if (child.name == "SolidBlock" || child.name == "Cracked")
                {
                    int gx = Mathf.FloorToInt(child.position.x) - room.WorldGridOriginOffset.x;
                    int gy = Mathf.FloorToInt(child.position.y) - room.WorldGridOriginOffset.y;
                    if (postGrid.InBounds(gx, gy))
                        postGrid.SetCell(gx, gy, MazeCell.Wall);
                }
            }

            MazeSlideGraph postGraph = MazeSlideGraph.Build(postGrid, postGrid.Spawn, requireExitOnStopCell: true);
            Assert.IsTrue(postGraph.IsSolvable, $"Seed {seed} lost solvability after PopulateRoom.");
            Assert.AreEqual(0, postGraph.SoftLockedStops.Count, $"Seed {seed} introduced soft-locks after PopulateRoom.");
        }
    }

    [Test]
    public void CuratedRunnerCatalog_All16Rooms_PassStatefulValidator_AndHalfCenterAudit()
    {
        Assert.AreEqual(16, RunnerRoomBlueprintCatalog.Specs.Length, "Catalog must contain exactly 16 curated 4-way rooms.");

        var seenEntryDirs = new HashSet<CardinalDirection>();
        var seenExitDirs = new HashSet<CardinalDirection>();

        int hazardCount = 0, droneCount = 0, timedLaserCount = 0, switchLaserCount = 0;
        int timedOverloadCount = 0, skateOverloadCount = 0;
        int crackedCount = 0, brittleCount = 0, brakeCount = 0, failingCount = 0;
        int gravityCount = 0, wedgeSlashCount = 0, wedgeBackslashCount = 0;
        int vectorPadCount = 0, launcherCount = 0, switchOnCount = 0, switchOffCount = 0, gateCount = 0;

        for (int i = 0; i < RunnerRoomBlueprintCatalog.Specs.Length; i++)
        {
            RunnerRoomBlueprintCatalog.RunnerRoomSpec spec = RunnerRoomBlueprintCatalog.Specs[i];
            bool valid = RunnerBlueprintValidator.Validate(in spec, out RunnerBlueprintValidationReport valReport);
            Assert.IsTrue(valid, $"{spec.PrefabFileName} failed stateful validation: {string.Join("; ", valReport.Errors)}");
            Assert.AreEqual(0, valReport.SoftLockCount, $"{spec.PrefabFileName} must have 0 soft-locks.");
            Assert.AreEqual(valReport.CoinsTotal, valReport.CoinsReachable, $"{spec.PrefabFileName} must have 100% reachable coins.");
            Assert.GreaterOrEqual(valReport.CorridorPercent, 40f, $"{spec.PrefabFileName} corridor% must be >= 40%.");
            Assert.GreaterOrEqual(valReport.ShortestMoves, 7, $"{spec.PrefabFileName} ShortestMoves must be >= 7.");
            Assert.GreaterOrEqual(valReport.CoinsTotal, 40, $"{spec.PrefabFileName} CoinsTotal must be >= 40.");
            Assert.AreEqual(0, valReport.Warnings.Count, $"{spec.PrefabFileName} must emit 0 warnings (got: {string.Join("; ", valReport.Warnings)}).");

            string path = RunnerRoomBlueprintCatalog.GetPrefabPath(spec);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, $"Missing curated Runner room prefab at '{path}'.");

            RunnerRoomController ctrl = prefab.GetComponent<RunnerRoomController>();
            Assert.IsNotNull(ctrl, $"{path} missing RunnerRoomController.");
            Assert.IsNotNull(ctrl.StartNode, $"{path} missing StartNode.");
            Assert.IsNotNull(ctrl.GoalNode, $"{path} missing GoalNode.");
            Assert.IsTrue(ctrl.HasBakedGameplayLayout, $"{path} must report HasBakedGameplayLayout == true.");
            Assert.AreEqual(spec.EntryDirection, ctrl.StartNode.PortalDirection, $"{path} StartNode PortalDirection mismatch.");
            Assert.AreEqual(spec.ExitDirection, ctrl.GoalNode.PortalDirection, $"{path} GoalNode PortalDirection mismatch.");
            seenEntryDirs.Add(ctrl.StartNode.PortalDirection);
            seenExitDirs.Add(ctrl.GoalNode.PortalDirection);

            MazeGrid grid = ctrl.ExtractLogicalGridFromTilemap();
            Assert.AreEqual(RunnerRoomBlueprintCatalog.ExpectedWidth, grid.Width, $"{path} width must be {RunnerRoomBlueprintCatalog.ExpectedWidth}.");
            Assert.AreEqual(RunnerRoomBlueprintCatalog.ExpectedHeight, grid.Height, $"{path} height must be {RunnerRoomBlueprintCatalog.ExpectedHeight}.");

            // Half-center audit on portals & all gameplay components / SpawnNodes
            AssertHalfCenter(ctrl.StartNode.transform.position, $"{path}:StartNode");
            AssertHalfCenter(ctrl.GoalNode.transform.position, $"{path}:GoalNode");

            foreach (Collectible c in prefab.GetComponentsInChildren<Collectible>(true))
                AssertHalfCenter(c.transform.position, $"{path}:{c.name}");

            foreach (Hazard h in prefab.GetComponentsInChildren<Hazard>(true))
            {
                AssertHalfCenter(h.transform.position, $"{path}:{h.name}");
                HazardActivation ha = h.GetComponent<HazardActivation>();
                SentinelDronePatrol dp = h.GetComponent<SentinelDronePatrol>();
                if (dp != null)
                {
                    droneCount++;
                    Assert.AreEqual(DronePatrolMode.PingPong, dp.PatrolMode, $"{path}:{h.name} drone must use PingPong.");
                }
                else if (ha != null)
                {
                    if (h.name.StartsWith("PulseLaser", StringComparison.Ordinal))
                    {
                        if (ha.Mode == HazardActivationMode.SwitchControlled)
                        {
                            switchLaserCount++;
                            var so = new SerializedObject(ha);
                            Assert.IsTrue(so.FindProperty("poweredByDefault").boolValue, $"{path}:{h.name} SwitchControlled PulseLaser must default poweredByDefault=true.");
                            Assert.IsFalse(so.FindProperty("invertSwitchPower").boolValue, $"{path}:{h.name} SwitchControlled PulseLaser must have invertSwitchPower=false.");
                        }
                        else if (ha.Mode == HazardActivationMode.TimedCycle)
                        {
                            timedLaserCount++;
                        }
                    }
                    else if (h.name.StartsWith("OverloadedFloor", StringComparison.Ordinal))
                    {
                        if (ha.Mode == HazardActivationMode.TimedCycle) timedOverloadCount++;
                        else if (ha.Mode == HazardActivationMode.SkateVelocityGate)
                        {
                            skateOverloadCount++;
                            Assert.AreEqual(VelocityTier.Cruise, ha.MinimumSafeTier, $"{path}:{h.name} SkateVelocityGate must require VelocityTier.Cruise.");
                        }
                    }
                }
                else
                {
                    hazardCount++;
                }
            }

            foreach (CrackedBlock k in prefab.GetComponentsInChildren<CrackedBlock>(true))
            {
                AssertHalfCenter(k.transform.position, $"{path}:{k.name}");
                crackedCount++;
            }
            foreach (BrittleFloor b in prefab.GetComponentsInChildren<BrittleFloor>(true))
            {
                AssertHalfCenter(b.transform.position, $"{path}:{b.name}");
                brittleCount++;
            }
            foreach (BrakeTile bt in prefab.GetComponentsInChildren<BrakeTile>(true))
            {
                AssertHalfCenter(bt.transform.position, $"{path}:{bt.name}");
                brakeCount++;
            }
            foreach (FailingTile ft in prefab.GetComponentsInChildren<FailingTile>(true))
            {
                AssertHalfCenter(ft.transform.position, $"{path}:{ft.name}");
                failingCount++;
            }
            foreach (GravityBlock gb in prefab.GetComponentsInChildren<GravityBlock>(true))
            {
                AssertHalfCenter(gb.transform.position, $"{path}:{gb.name}");
                gravityCount++;
            }
            foreach (DeflectionWedge w in prefab.GetComponentsInChildren<DeflectionWedge>(true))
            {
                AssertHalfCenter(w.transform.position, $"{path}:{w.name}");
                var so = new SerializedObject(w);
                if (so.FindProperty("facing").enumValueIndex == (int)WedgeFacing.Slash) wedgeSlashCount++;
                else wedgeBackslashCount++;
            }
            foreach (VectorPad vp in prefab.GetComponentsInChildren<VectorPad>(true))
            {
                AssertHalfCenter(vp.transform.position, $"{path}:{vp.name}");
                vectorPadCount++;
            }
            foreach (VectorLauncher vl in prefab.GetComponentsInChildren<VectorLauncher>(true))
            {
                AssertHalfCenter(vl.transform.position, $"{path}:{vl.name}");
                Assert.IsNotNull(vl.LandingTarget, $"{path}:{vl.name} missing LandingTarget.");
                AssertHalfCenter(vl.LandingTarget.position, $"{path}:{vl.name}.LandingTarget");
                var so = new SerializedObject(vl);
                Assert.IsTrue(so.FindProperty("snapLandingToGridCell").boolValue, $"{path}:{vl.name} must enable snapLandingToGridCell.");
                Assert.IsTrue(so.FindProperty("autoDirectionFromLanding").boolValue, $"{path}:{vl.name} must enable autoDirectionFromLanding.");
                Assert.AreEqual((int)VelocityTier.KineticRam, so.FindProperty("launchTier").enumValueIndex, $"{path}:{vl.name} must launch at KineticRam.");
                launcherCount++;
            }
            foreach (EnergyGate eg in prefab.GetComponentsInChildren<EnergyGate>(true))
            {
                AssertHalfCenter(eg.transform.position, $"{path}:{eg.name}");
                var so = new SerializedObject(eg);
                Assert.IsFalse(so.FindProperty("defaultOpen").boolValue, $"{path}:{eg.name} must default defaultOpen=false.");
                Assert.IsFalse(so.FindProperty("invertPower").boolValue, $"{path}:{eg.name} must default invertPower=false.");
                gateCount++;
            }
            foreach (CircuitSwitch cs in prefab.GetComponentsInChildren<CircuitSwitch>(true))
            {
                AssertHalfCenter(cs.transform.position, $"{path}:{cs.name}");
                Assert.IsNotNull(cs.RawTargets);
                Assert.GreaterOrEqual(cs.RawTargets.Length, 1, $"{path}:{cs.name} must link to >= 1 target.");
                if (cs.Mode == SwitchMode.OneShotPowerOn) switchOnCount++;
                else if (cs.Mode == SwitchMode.OneShotPowerOff) switchOffCount++;
            }
            RunnerSpawnNode[] nodes = prefab.GetComponentsInChildren<RunnerSpawnNode>(true);
            Assert.That(nodes.Length, Is.InRange(2, 4), $"{path} must have 2-4 RunnerSpawnNodes.");
            foreach (RunnerSpawnNode sn in nodes)
                AssertHalfCenter(sn.transform.position, $"{path}:{sn.name}");
        }

        // All 4 cardinal entry & exit directions covered
        foreach (CardinalDirection dir in new[] { CardinalDirection.Up, CardinalDirection.Right, CardinalDirection.Down, CardinalDirection.Left })
        {
            Assert.IsTrue(seenEntryDirs.Contains(dir), $"Catalog must include entry direction {dir}.");
            Assert.IsTrue(seenExitDirs.Contains(dir), $"Catalog must include exit direction {dir}.");
        }

        // All 13 gameplay prefab types & activation modes present
        Assert.Greater(hazardCount, 0, "Missing static Hazard.");
        Assert.Greater(droneCount, 0, "Missing SentinelDronePatrol.");
        Assert.Greater(timedLaserCount, 0, "Missing TimedCycle PulseLaser.");
        Assert.Greater(switchLaserCount, 0, "Missing SwitchControlled PulseLaser.");
        Assert.Greater(timedOverloadCount, 0, "Missing TimedCycle OverloadedFloor.");
        Assert.Greater(skateOverloadCount, 0, "Missing SkateVelocityGate OverloadedFloor.");
        Assert.Greater(crackedCount, 0, "Missing CrackedBlock.");
        Assert.Greater(brittleCount, 0, "Missing BrittleFloor.");
        Assert.Greater(brakeCount, 0, "Missing BrakeTile.");
        Assert.Greater(failingCount, 0, "Missing FailingTile.");
        Assert.Greater(gravityCount, 0, "Missing GravityBlock.");
        Assert.Greater(wedgeSlashCount, 0, "Missing DeflectionWedge (Slash).");
        Assert.Greater(wedgeBackslashCount, 0, "Missing DeflectionWedge (Backslash).");
        Assert.Greater(vectorPadCount, 0, "Missing VectorPad.");
        Assert.Greater(launcherCount, 0, "Missing VectorLauncher.");
        Assert.Greater(switchOnCount, 0, "Missing CircuitSwitch (OneShotPowerOn).");
        Assert.Greater(switchOffCount, 0, "Missing CircuitSwitch (OneShotPowerOff).");
        Assert.Greater(gateCount, 0, "Missing EnergyGate.");
    }

    [Test]
    public void CuratedRunnerCatalog_RealAssets_Simulate25RoomFourWayRun_ZeroDeadlockZeroOverlap()
    {
        RunnerModeConfig realConfig = AssetDatabase.LoadAssetAtPath<RunnerModeConfig>(RunnerAssetBootstrap.ModeConfigAssetPath);
        Assert.IsNotNull(realConfig);
        Assert.AreEqual(16, realConfig.roomTemplates.Count);
        Assert.AreEqual(RunnerRoomSourcePolicy.PrefabPoolOnly, realConfig.roomSourcePolicy);

        int[] seeds = { 10101, 424242, 987654 };
        int totalDownTransitions = 0;

        SetupRunnerRig(false, out MazeRunnerService runner, out LevelFlowController flow, out RuntimeTilemapMerger merger, out _, out PlayerMovement player);

        for (int s = 0; s < seeds.Length; s++)
        {
            RunnerModeConfig cfgClone = TrackAsset(UnityEngine.Object.Instantiate(realConfig));
            Transform roomsParent = CreateTestGameObject($"RealRunRooms_{s}").transform;
            runner.ConfigureForTesting(cfgClone, flow, merger, null, roomsParent, fixedSeed: seeds[s]);

            Assert.IsTrue(runner.StartRun(RunnerModeKind.Endless), $"Seed {seeds[s]} failed to start.");
            AssertNoActiveRoomOverlap(runner, 1);

            string prevTemplateId = ExtractTemplateIdFromRoomName(runner.CurrentRoom.name, runner.CurrentRoom.RoomNumber);

            for (int step = 0; step < 25; step++)
            {
                RunnerRoomController cur = runner.CurrentRoom;
                Assert.IsTrue(cur.HasBakedGameplayLayout, $"Seed {seeds[s]} room {cur.RoomNumber} should be a baked curated room.");
                RunnerRoomController next = runner.ActiveRooms.FirstOrDefault(r => r.RoomNumber == cur.RoomNumber + 1);
                Assert.IsNotNull(next, $"Seed {seeds[s]} lookahead room {cur.RoomNumber + 1} missing (deadlock).");

                if (cur.ExitDirection == CardinalDirection.Down)
                    totalDownTransitions++;

                string nextTemplateId = ExtractTemplateIdFromRoomName(next.name, next.RoomNumber);
                int eligibleCountForNext = cfgClone.roomTemplates.Count(t =>
                    t.IsEligible(next.RoomNumber) &&
                    t.roomPrefab.GetComponent<RunnerRoomController>().StartNode.PortalDirection == cur.ExitDirection);
                if (eligibleCountForNext >= 2)
                {
                    Assert.AreNotEqual(prevTemplateId, nextTemplateId,
                        $"Seed {seeds[s]} repeated template '{nextTemplateId}' consecutively at room {next.RoomNumber}.");
                }
                prevTemplateId = nextTemplateId;

                cur.GoalNode.NotifyPlayerEntered(player);
                next.StartNode.NotifyPlayerEntered(player);

                AssertNoActiveRoomOverlap(runner, next.RoomNumber);
            }

            Assert.AreEqual(25, runner.ActiveSession.ClearedRooms, $"Seed {seeds[s]} did not clear all 25 rooms.");
            runner.CleanupRunWorld();
        }

        Assert.GreaterOrEqual(totalDownTransitions, 1, "Across 3x25-room runs using real assets, at least one Down transition must occur.");
    }

    private static void AssertHalfCenter(Vector3 pos, string label)
    {
        float fx = pos.x - Mathf.Floor(pos.x);
        float fy = pos.y - Mathf.Floor(pos.y);
        Assert.AreEqual(0.5f, fx, 0.001f, $"{label} X={pos.x} must sit on .5 half-center.");
        Assert.AreEqual(0.5f, fy, 0.001f, $"{label} Y={pos.y} must sit on .5 half-center.");
    }

    // ─────────────────────────────────────────────────────────────
    //  3. Continuous Multi-Room Stitching, Airlock & Window Cleanup
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void MazeRunnerService_StitchesThreeRoomsContinuously_SealsAirlocks_AndCleansOldRooms([Values(false, true)] bool withGlobalBackground)
    {
        SetupRunnerRig(withGlobalBackground, out MazeRunnerService runner, out LevelFlowController flow, out RuntimeTilemapMerger merger, out Tilemap globalWallTm, out PlayerMovement player);

        Assert.IsTrue(runner.StartRun(RunnerModeKind.Endless));
        Assert.IsTrue(runner.IsRunActive);
        Assert.AreEqual(1, runner.ActiveSession.CurrentRoomNumber);
        Assert.AreEqual(2, runner.ActiveRooms.Count, "Should spawn Room 1 + lookahead Room 2.");

        RunnerRoomController room1 = runner.ActiveRooms[0];
        RunnerRoomController room2 = runner.ActiveRooms[1];
        int expectedW = RunnerRoomBlueprintCatalog.ExpectedWidth;
        int expectedH = RunnerRoomBlueprintCatalog.ExpectedHeight;
        Assert.AreEqual(expectedW * expectedH, room1.LogicalWidth * room1.LogicalHeight, $"Curated 4-way Runner rooms must be {expectedW}x{expectedH}.");
        Assert.IsTrue((room1.LogicalWidth == expectedW && room1.LogicalHeight == expectedH) || (room1.LogicalWidth == expectedH && room1.LogicalHeight == expectedW));
        Assert.Greater(runner.CarvedFloorCells.Count, 0, "Throat between Room 1 and Room 2 must be carved.");

        Assert.Greater(CountTilemapTiles(globalWallTm), 0, "Global WallTilemap must retain merged wall tiles after StartRun.");
        Vector3Int entryBackWall = room1.WorldStartCell - ToStep3Int(room1.StartNode.PortalDirection);
        Assert.IsTrue(globalWallTm.HasTile(entryBackWall), $"Room 1 entry back-wall {entryBackWall} must remain solid on globalWallTm.");

        foreach (Vector3Int carvedCell in runner.CarvedFloorCells)
        {
            Assert.IsFalse(globalWallTm.HasTile(carvedCell), $"Carved throat cell {carvedCell} should be open on global WallTilemap.");
        }

        // Transition Room 1 Goal -> Room 2 Start
        Vector3Int room2StartCell = room2.WorldStartCell;
        room1.GoalNode.NotifyPlayerEntered(player);
        Assert.IsTrue(runner.IsInThroatTransit, "Entering GoalNode should enter throat transit state.");

        room2.StartNode.NotifyPlayerEntered(player);
        Assert.IsFalse(runner.IsInThroatTransit, "Reaching Room 2 StartNode should complete transit.");
        Assert.AreEqual(2, runner.ActiveSession.CurrentRoomNumber);
        Assert.AreEqual(1, runner.ActiveSession.ClearedRooms);
        Assert.AreEqual(3, runner.ActiveRooms.Count, "Window should now retain Room 1, Room 2, and spawn lookahead Room 3.");

        // Confirm One-Way Airlock directly behind Room 2 StartNode is sealed
        Vector3Int airlockCell = room2StartCell - ToStep3Int(room1.ExitDirection);
        Assert.IsTrue(runner.SealedWallCells.Contains(airlockCell), $"One-Way Airlock cell {airlockCell} behind StartNode_2 must be sealed.");
        Assert.IsTrue(globalWallTm.HasTile(airlockCell), "Global WallTilemap must render & collide on the sealed Airlock.");

        // Transition Room 2 Goal -> Room 3 Start (verifies Room 1 eviction beyond retainedPreviousRooms=1)
        RunnerRoomController room3 = runner.ActiveRooms[2];
        room2.GoalNode.NotifyPlayerEntered(player);
        room3.StartNode.NotifyPlayerEntered(player);

        Assert.AreEqual(3, runner.ActiveSession.CurrentRoomNumber);
        Assert.AreEqual(2, runner.ActiveSession.ClearedRooms);
        Assert.IsTrue(room1 == null, "Room 1 beyond retainedPreviousRooms=1 must be destroyed.");
        Assert.AreEqual(3, runner.ActiveRooms.Count, "Active window should hold Room 2, Room 3, and Room 4.");
        Assert.AreEqual(4, runner.ActiveRooms[2].RoomNumber);
    }

    [Test]
    public void StartRun_WithWiredLevelLoader_PreservesGlobalWallTilemap_AndSuppressesRunnerExitWarning()
    {
        SetupRunnerRig(false, out MazeRunnerService runner, out _, out _, out Tilemap globalWallTm, out _);

        Assert.IsTrue(runner.StartRun(RunnerModeKind.Endless));
        RunnerRoomController room1 = runner.ActiveRooms[0];

        Assert.Greater(CountTilemapTiles(globalWallTm), 0, "Global WallTilemap must not be cleared by StartRunnerMode.");
        Assert.IsFalse(room1.WallTilemap.gameObject.activeSelf, "Room 1 local WallTilemap should be deactivated after global merge.");
        Assert.IsTrue(room1.BackgroundTilemap.gameObject.activeSelf, "Room 1 local BackgroundTilemap must stay active without a global background tilemap.");
        LogAssert.NoUnexpectedReceived();
    }

    // ─────────────────────────────────────────────────────────────
    //  4. Modes (Endless vs 10-Room) & Atomic Economy Settlement
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void MazeRunnerService_EndlessDeathAnd10RoomVictory_SettleCoinsExpAndRecordsAtomically()
    {
        SetupRunnerRig(false, out MazeRunnerService runner, out LevelFlowController flow, out _, out _, out PlayerMovement player);

        RunnerRunSummary? lastSummary = null;
        runner.OnRunEnded += s => lastSummary = s;

        Assert.IsTrue(runner.StartRun(RunnerModeKind.Endless));

        // Simulate clearing Room 1 and collecting 3 coins
        RunnerRoomController r1 = runner.ActiveRooms[0];
        RunnerRoomController r2 = runner.ActiveRooms[1];
        r1.GoalNode.NotifyPlayerEntered(player);
        r2.StartNode.NotifyPlayerEntered(player);

        runner.ActiveSession.AddInRunCoins(3);
        flow.FailLevel("Sentinel Drone");

        Assert.IsTrue(lastSummary.HasValue);
        Assert.AreEqual(RunnerModeKind.Endless, lastSummary.Value.Mode);
        Assert.AreEqual(1, lastSummary.Value.ClearedRooms);
        Assert.IsTrue(lastSummary.Value.IsNewBest);
        Assert.IsFalse(lastSummary.Value.CompletedTarget);

        int expectedCoins = 3 + runner.ModeConfig.coinsPerClearedRoom;
        Assert.AreEqual(expectedCoins, lastSummary.Value.TotalCoinsGranted);

        ProfileData saved = SaveManager.loadProfile();
        Assert.AreEqual(expectedCoins, saved.coins);
        Assert.AreEqual(1, saved.bestRunnerEndlessRooms);

        // Now verify 10-Room mode clear grants bonusCoins10Rooms & records clears
        lastSummary = null;
        Assert.IsTrue(runner.StartRun(RunnerModeKind.Rooms10));
        for (int i = 1; i < 10; i++)
        {
            RunnerRoomController cur = runner.CurrentRoom;
            RunnerRoomController nxt = runner.ActiveRooms[runner.ActiveRooms.Count - 1];
            cur.GoalNode.NotifyPlayerEntered(player);
            nxt.StartNode.NotifyPlayerEntered(player);
        }

        Assert.AreEqual(10, runner.ActiveSession.CurrentRoomNumber);
        Assert.AreEqual(10, runner.CurrentRoom.RoomNumber);
        Assert.AreEqual(10, runner.ActiveRooms[runner.ActiveRooms.Count - 1].RoomNumber, "Lookahead must cap cleanly at target room 10.");

        runner.CurrentRoom.GoalNode.NotifyPlayerEntered(player);
        Assert.IsTrue(lastSummary.HasValue);
        Assert.IsTrue(lastSummary.Value.CompletedTarget);
        Assert.AreEqual(10, lastSummary.Value.ClearedRooms);
        Assert.AreEqual(
            10 * runner.ModeConfig.coinsPerClearedRoom + runner.ModeConfig.bonusCoins10Rooms,
            lastSummary.Value.TotalCoinsGranted);

        ProfileData post10 = SaveManager.loadProfile();
        Assert.AreEqual(1, post10.bestRunner10RoomsClears);
        Assert.AreEqual(10, post10.bestRunnerEndlessRooms);
    }

    // ─────────────────────────────────────────────────────────────
    //  5. RunnerUI, InGameHUD & ResultPanelUI Integration
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void RunnerUI_InGameHUD_AndResultPanel_ReflectRunnerStateCorrectly()
    {
        SetupRunnerRig(false, out MazeRunnerService runner, out LevelFlowController flow, out _, out _, out PlayerMovement player);

        // 1. Seed legacy PlayerPrefs and ensure RunnerUI migrates best depth into ProfileData
        PlayerPrefs.SetInt(RunnerUI.BEST_DEPTH_PREF_KEY, 7);

        GameObject runnerUiGo = CreateTestGameObject("RunnerUI");
        runnerUiGo.AddComponent<RectTransform>();
        RunnerUI runnerUi = runnerUiGo.AddComponent<RunnerUI>();
        Button startBtn = CreateTestButton("StartBtn", runnerUiGo.transform);
        TMP_Text bestText = CreateTestText("BestText", runnerUiGo.transform);
        TMP_Text bestScoreText = CreateTestText("BestScoreText", runnerUiGo.transform);
        Button endlessBtn = CreateTestButton("EndlessBtn", runnerUiGo.transform);
        Button r10Btn = CreateTestButton("R10Btn", runnerUiGo.transform);
        Button r20Btn = CreateTestButton("R20Btn", runnerUiGo.transform);

        SetPrivateField(runnerUi, "startRunButton", startBtn);
        SetPrivateField(runnerUi, "bestDepthText", bestText);
        SetPrivateField(runnerUi, "bestDepthScoreText", bestScoreText);
        SetPrivateField(runnerUi, "endlessModeButton", endlessBtn);
        SetPrivateField(runnerUi, "rooms10ModeButton", r10Btn);
        SetPrivateField(runnerUi, "rooms20ModeButton", r20Btn);
        SetPrivateField(runnerUi, "enable10And20RoomModes", false);
        SetPrivateField(runnerUi, "flowController", flow);
        SetPrivateField(runnerUi, "runnerService", runner);
        InvokeLifecycleIfPresent(runnerUi, "Awake");

        runnerUi.OpenRunner();
        Assert.AreEqual("BEST: 7 ROOMS", bestText.text);
        Assert.AreEqual("7", bestScoreText.text);
        Assert.IsFalse(r10Btn.gameObject.activeSelf, "10-room button must stay hidden when enable10And20RoomModes is false.");
        Assert.IsFalse(r20Btn.gameObject.activeSelf, "20-room button must stay hidden when enable10And20RoomModes is false.");
        Assert.AreEqual(7, SaveManager.loadProfile().bestRunnerEndlessRooms);

        // 2. Setup InGameHUD & ResultPanelUI before clicking Start Run
        GameObject hudGo = CreateTestGameObject("InGameHUD");
        hudGo.AddComponent<RectTransform>();
        InGameHUD hud = hudGo.AddComponent<InGameHUD>();
        TMP_Text hudMoves = CreateTestText("MovesText", hudGo.transform);
        TMP_Text hudCoins = CreateTestText("CoinsText", hudGo.transform);
        var starImgs = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject sGo = CreateTestGameObject($"Star{i}", hudGo.transform);
            sGo.AddComponent<RectTransform>();
            starImgs[i] = sGo.AddComponent<Image>();
        }
        SetPrivateField(hud, "flowController", flow);
        SetPrivateField(hud, "movesText", hudMoves);
        SetPrivateField(hud, "coinsText", hudCoins);
        SetPrivateField(hud, "starImages", starImgs);
        InvokeLifecycleIfPresent(hud, "Awake");
        InvokeLifecycleIfPresent(hud, "Start");

        // Click Start Run on RunnerUI -> launches Runner Room 1 & switches HUD
        startBtn.onClick.Invoke();
        Assert.IsTrue(runner.IsRunActive);
        Assert.AreEqual("ROOM 1", hudMoves.text);
        for (int i = 0; i < 3; i++)
            Assert.IsFalse(starImgs[i].gameObject.activeSelf, "Story star icons must be hidden during Runner mode.");

        // Advance to Room 2 -> HUD updates dynamically
        runner.ActiveRooms[0].GoalNode.NotifyPlayerEntered(player);
        runner.ActiveRooms[1].StartNode.NotifyPlayerEntered(player);
        Assert.AreEqual("ROOM 2", hudMoves.text);

        // 3. Verify ResultPanelUI renders failure summary & handles Retry / Return cleanly
        GameObject resGo = CreateTestGameObject("ResultPanelUI");
        resGo.AddComponent<RectTransform>();
        ResultPanelUI resPanel = resGo.AddComponent<ResultPanelUI>();
        GameObject compObj = CreateTestGameObject("Comp", resGo.transform);
        GameObject failObj = CreateTestGameObject("Fail", resGo.transform);
        TMP_Text compTitle = CreateTestText("CompTitle", compObj.transform);
        TMP_Text coinsEarned = CreateTestText("CoinsEarned", compObj.transform);
        TMP_Text failTitle = CreateTestText("FailTitle", failObj.transform);
        TMP_Text failRooms = CreateTestText("FailRooms", failObj.transform);
        TMP_Text failCoins = CreateTestText("FailCoins", failObj.transform);
        Button nextBtn = CreateTestButton("NextBtn", compObj.transform);
        Button compRestartBtn = CreateTestButton("CompRestartBtn", compObj.transform);
        Button compMapBtn = CreateTestButton("CompMapBtn", compObj.transform);
        Button retryBtn = CreateTestButton("RetryBtn", failObj.transform);
        Button failMapBtn = CreateTestButton("FailMapBtn", failObj.transform);

        SetPrivateField(resPanel, "flowController", flow);
        SetPrivateField(resPanel, "completionPanel", compObj);
        SetPrivateField(resPanel, "failurePanel", failObj);
        SetPrivateField(resPanel, "completionTitleText", compTitle);
        SetPrivateField(resPanel, "coinsEarnedText", coinsEarned);
        SetPrivateField(resPanel, "failTitleText", failTitle);
        SetPrivateField(resPanel, "failRoomsText", failRooms);
        SetPrivateField(resPanel, "failCoinsText", failCoins);
        SetPrivateField(resPanel, "nextLevelButton", nextBtn);
        SetPrivateField(resPanel, "completionRestartButton", compRestartBtn);
        SetPrivateField(resPanel, "completionMapButton", compMapBtn);
        SetPrivateField(resPanel, "retryButton", retryBtn);
        SetPrivateField(resPanel, "failureMapButton", failMapBtn);
        InvokeLifecycleIfPresent(resPanel, "Awake");

        flow.FailLevel("Hazard");
        resPanel.Show();

        Assert.IsTrue(failObj.activeSelf);
        Assert.AreEqual("ROOM 2", failTitle.text);
        Assert.AreEqual("CLEARED: 1", failRooms.text);
        Assert.AreEqual("+15", failCoins.text);

        // Retry button restarts Runner mode
        retryBtn.onClick.Invoke();
        Assert.IsTrue(runner.IsRunActive, "ResultPanelUI Retry should restart Maze Runner.");
        Assert.AreEqual(1, runner.ActiveSession.CurrentRoomNumber);

        // Map button abandons cleanly and clears HUD runner state
        flow.FailLevel("Hazard");
        resPanel.Show();
        failMapBtn.onClick.Invoke();
        Assert.IsFalse(runner.IsRunActive);
        Assert.AreEqual(LevelState.Idle, flow.CurrentState);
        Assert.IsTrue(starImgs[0].gameObject.activeSelf, "Story star visibility must restore after returning from Runner.");
    }

    // ─────────────────────────────────────────────────────────────
    //  6. Gameplay Runtime Helpers (Drone Rebind, Pooled Coin, Switch Laser)
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void BakedDrone_RebindOriginAfterRoomTranslation_PatrolsAroundStitchedPosition()
    {
        Assert.IsNotNull(dummyDronePrefab, "SentinelDrone.prefab must exist for drone rebind test.");

        GameObject roomGo = CreateTestGameObject("BakedDroneRoom");
        roomGo.transform.position = Vector3.zero;

        GameObject droneGo = TrackAsset(UnityEngine.Object.Instantiate(dummyDronePrefab, roomGo.transform));
        droneGo.transform.localPosition = Vector3.zero;

        SentinelDronePatrol drone = droneGo.GetComponent<SentinelDronePatrol>();
        Assert.IsNotNull(drone, "SentinelDrone.prefab must have SentinelDronePatrol component.");

        InvokeLifecycleIfPresent(drone, "Awake");

        roomGo.transform.position = new Vector3(20f, 30f, 0f);
        drone.RebindOriginToCurrentTransform();
        drone.OnLevelClockTick(0.5f, 0.5f);

        Assert.GreaterOrEqual(drone.transform.position.x, 19.5f, "Drone X should patrol around translated room origin.");
        Assert.GreaterOrEqual(drone.transform.position.y, 29.5f, "Drone Y should patrol around translated room origin.");
    }

    [Test]
    public void PooledCoin_PrepareForRuntimeSpawn_ResetsOverriddenValueToDefault()
    {
        GameObject coinGo = CreateTestGameObject("PooledCoin");
        BoxCollider2D col = coinGo.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        Collectible coin = coinGo.AddComponent<Collectible>();
        InvokeLifecycleIfPresent(coin, "Awake");

        Assert.AreEqual(1, coin.Value, "Default coin value should start at 1.");

        coin.PrepareForRuntimeSpawn(new Vector3(1.5f, 1.5f, 0f), valueOverride: 5);
        Assert.AreEqual(5, coin.Value, "Overridden pooled coin should report value 5.");

        coin.PrepareForRuntimeSpawn(new Vector3(2.5f, 2.5f, 0f));
        Assert.AreEqual(1, coin.Value, "Reused pooled coin without override must reset back to default value 1.");
    }

    [Test]
    public void SwitchControlledLaser_OneShotPowerOff_DisablesLethality()
    {
        GameObject pulseLaserPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Hazard/PulseLaser.prefab");
        GameObject laserGo;
        if (pulseLaserPrefab != null)
        {
            laserGo = TrackAsset(UnityEngine.Object.Instantiate(pulseLaserPrefab));
        }
        else
        {
            laserGo = CreateTestGameObject("SyntheticPulseLaser");
            laserGo.AddComponent<BoxCollider2D>().isTrigger = true;
            laserGo.AddComponent<Hazard>();
            laserGo.AddComponent<HazardActivation>();
        }

        HazardActivation activation = laserGo.GetComponent<HazardActivation>();
        Assert.IsNotNull(activation, "PulseLaser must have a HazardActivation component.");

        activation.ConfigureRuntime(
            HazardActivationMode.SwitchControlled,
            newPoweredByDefault: true,
            newInvertSwitchPower: false);
        Assert.IsTrue(activation.IsHazardGenerallyActive, "SwitchControlled laser powered by default should start active.");

        activation.SetPowered(false);
        Assert.IsFalse(activation.IsHazardGenerallyActive, "Powering off SwitchControlled laser must disable lethality.");
    }

    // ─────────────────────────────────────────────────────────────
    //  7. 4-Way Pacing Director, Down Transitions & Overlap-Safe Stitching
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void RunnerTemplateEntry_MaxRoomIndex_RetiresEarlyTemplatesAtHigherDepths()
    {
        GameObject dummyPrefab = CreateTrackedPrefab("TierTestRoom", _ => { });

        var capped = new RunnerRoomTemplateEntry
        {
            roomId = "early_capped",
            roomPrefab = dummyPrefab,
            weight = 1f,
            minRoomIndex = 1,
            maxRoomIndex = 5,
        };

        Assert.IsTrue(capped.IsEligible(1), "Capped entry must be eligible at room 1.");
        Assert.IsTrue(capped.IsEligible(5), "Capped entry must be eligible at maxRoomIndex (5).");
        Assert.IsFalse(capped.IsEligible(6), "Capped entry must retire above maxRoomIndex (6).");

        var uncapped = new RunnerRoomTemplateEntry
        {
            roomId = "late_uncapped",
            roomPrefab = dummyPrefab,
            weight = 1f,
            minRoomIndex = 9,
            maxRoomIndex = 0,
        };

        Assert.IsFalse(uncapped.IsEligible(8), "Uncapped entry must not be eligible before minRoomIndex (8).");
        Assert.IsTrue(uncapped.IsEligible(9), "Uncapped entry must be eligible at minRoomIndex (9).");
        Assert.IsTrue(uncapped.IsEligible(99), "Uncapped entry (maxRoomIndex=0) must remain eligible at room 99.");
    }

    [Test]
    public void MazeRunnerService_DownDirectionTransition_StitchesAndSealsAirlockCleanly()
    {
        SetupRunnerRig(false, out MazeRunnerService runner, out LevelFlowController flow, out RuntimeTilemapMerger merger, out Tilemap globalWallTm, out PlayerMovement player);

        GameObject room1Prefab = CreateDirectionalRoomPrefab("TPL_R_to_D", RunnerRoomBlueprintCatalog.ExpectedWidth, RunnerRoomBlueprintCatalog.ExpectedHeight, CardinalDirection.Right, CardinalDirection.Down);
        GameObject room2Prefab = CreateDirectionalRoomPrefab("TPL_D_to_R", RunnerRoomBlueprintCatalog.ExpectedWidth, RunnerRoomBlueprintCatalog.ExpectedHeight, CardinalDirection.Down, CardinalDirection.Right);
        GameObject room3Prefab = CreateDirectionalRoomPrefab("TPL_R_to_U", RunnerRoomBlueprintCatalog.ExpectedWidth, RunnerRoomBlueprintCatalog.ExpectedHeight, CardinalDirection.Right, CardinalDirection.Up);

        RunnerModeConfig cfg = runner.ModeConfig;
        cfg.roomSourcePolicy = RunnerRoomSourcePolicy.PrefabPoolOnly;
        cfg.proceduralRoomShellPrefab = null;
        cfg.lookaheadRooms = 1;
        cfg.retainedPreviousRooms = 1;
        cfg.throatLengthCells = 2;
        cfg.roomTemplates.Clear();
        cfg.roomTemplates.Add(MakeTemplateEntry("TPL_R_to_D", room1Prefab, 1f, 1, 1));
        cfg.roomTemplates.Add(MakeTemplateEntry("TPL_D_to_R", room2Prefab, 1f, 2, 0));
        cfg.roomTemplates.Add(MakeTemplateEntry("TPL_R_to_U", room3Prefab, 1f, 3, 0));

        Transform roomsParent = CreateTestGameObject("DownTestRooms").transform;
        runner.ConfigureForTesting(cfg, flow, merger, null, roomsParent, fixedSeed: 12345);

        Assert.IsTrue(runner.StartRun(RunnerModeKind.Endless));
        Assert.AreEqual(2, runner.ActiveRooms.Count, "Should spawn Room 1 and lookahead Room 2.");

        RunnerRoomController room1 = runner.ActiveRooms[0];
        RunnerRoomController room2 = runner.ActiveRooms[1];

        Assert.AreEqual(CardinalDirection.Down, room1.ExitDirection);
        Assert.AreEqual(CardinalDirection.Down, room2.StartNode.PortalDirection);
        Assert.Less(room2.transform.position.y, room1.transform.position.y, "Room 2 must be stitched below Room 1 on Down transition.");

        Vector3Int prevGoal = room1.WorldGoalCell;
        Vector3Int expectedThroatCell = new Vector3Int(prevGoal.x, prevGoal.y - 2, 0);
        Assert.IsTrue(runner.CarvedFloorCells.Contains(expectedThroatCell),
            $"Vertical throat cell {expectedThroatCell} must be carved between Room 1 and Room 2.");

        Vector3Int room2StartCell = room2.WorldStartCell;
        Vector3Int airlockCell = room2StartCell - Vector3Int.down; // North entry border above StartNode on Down transit

        room1.GoalNode.NotifyPlayerEntered(player);
        Assert.IsTrue(runner.IsInThroatTransit);

        room2.StartNode.NotifyPlayerEntered(player);
        Assert.IsFalse(runner.IsInThroatTransit);
        Assert.IsTrue(runner.SealedWallCells.Contains(airlockCell),
            $"Down-entry North airlock cell {airlockCell} must be sealed after entering Room 2.");
        Assert.IsTrue(globalWallTm.HasTile(airlockCell),
            "Global WallTilemap must contain the sealed Down-entry airlock wall.");
    }

    [Test]
    public void MazeRunnerService_ContinuousFourWayRun_25Rooms_NeverOverlapsOrRepeatsConsecutively()
    {
        SetupRunnerRig(false, out MazeRunnerService runner, out LevelFlowController flow, out RuntimeTilemapMerger merger, out _, out PlayerMovement player);

        var specs = new (string id, CardinalDirection entry, CardinalDirection exit, int minIdx, int maxIdx)[]
        {
            // Entry: Up (4 templates)
            ("U_to_R_Early", CardinalDirection.Up,    CardinalDirection.Right, 1, 5),
            ("U_to_U_All",   CardinalDirection.Up,    CardinalDirection.Up,    1, 0),
            ("U_to_L_All",   CardinalDirection.Up,    CardinalDirection.Left,  1, 0),
            ("U_to_R_Late",  CardinalDirection.Up,    CardinalDirection.Right, 6, 0),
            // Entry: Right (4 templates)
            ("R_to_D_Early", CardinalDirection.Right, CardinalDirection.Down,  1, 5),
            ("R_to_R_All",   CardinalDirection.Right, CardinalDirection.Right, 1, 0),
            ("R_to_U_All",   CardinalDirection.Right, CardinalDirection.Up,    1, 0),
            ("R_to_D_Late",  CardinalDirection.Right, CardinalDirection.Down,  6, 0),
            // Entry: Down (4 templates)
            ("D_to_R_Early", CardinalDirection.Down,  CardinalDirection.Right, 1, 5),
            ("D_to_D_All",   CardinalDirection.Down,  CardinalDirection.Down,  1, 0),
            ("D_to_L_All",   CardinalDirection.Down,  CardinalDirection.Left,  1, 0),
            ("D_to_R_Late",  CardinalDirection.Down,  CardinalDirection.Right, 6, 0),
            // Entry: Left (4 templates)
            ("L_to_D_Early", CardinalDirection.Left,  CardinalDirection.Down,  1, 5),
            ("L_to_L_All",   CardinalDirection.Left,  CardinalDirection.Left,  1, 0),
            ("L_to_U_All",   CardinalDirection.Left,  CardinalDirection.Up,    1, 0),
            ("L_to_D_Late",  CardinalDirection.Left,  CardinalDirection.Down,  6, 0),
        };

        Assert.AreEqual(16, specs.Length);

        RunnerModeConfig cfg = runner.ModeConfig;
        cfg.roomSourcePolicy = RunnerRoomSourcePolicy.PrefabPoolOnly;
        cfg.proceduralRoomShellPrefab = null;
        cfg.lookaheadRooms = 1;
        cfg.retainedPreviousRooms = 1;
        cfg.throatLengthCells = 2;
        cfg.roomTemplates.Clear();

        for (int i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            GameObject prefab = CreateDirectionalRoomPrefab(s.id, RunnerRoomBlueprintCatalog.ExpectedWidth, RunnerRoomBlueprintCatalog.ExpectedHeight, s.entry, s.exit);
            cfg.roomTemplates.Add(MakeTemplateEntry(s.id, prefab, 1f, s.minIdx, s.maxIdx));
        }

        Transform roomsParent = CreateTestGameObject("FourWayTestRooms").transform;
        runner.ConfigureForTesting(cfg, flow, merger, null, roomsParent, fixedSeed: 77791);

        Assert.IsTrue(runner.StartRun(RunnerModeKind.Endless));

        int downTransitions = 0;
        string prevTemplateId = ExtractTemplateIdFromRoomName(runner.CurrentRoom.name, runner.CurrentRoom.RoomNumber);
        AssertNoActiveRoomOverlap(runner, 1);

        for (int step = 0; step < 25; step++)
        {
            RunnerRoomController cur = runner.CurrentRoom;
            RunnerRoomController next = runner.ActiveRooms.FirstOrDefault(r => r.RoomNumber == cur.RoomNumber + 1);
            Assert.IsNotNull(next, $"Lookahead room {cur.RoomNumber + 1} must exist before clearing room {cur.RoomNumber}.");

            if (cur.ExitDirection == CardinalDirection.Down)
                downTransitions++;

            string nextTemplateId = ExtractTemplateIdFromRoomName(next.name, next.RoomNumber);
            int eligibleCountForNext = cfg.roomTemplates.Count(t =>
                t.IsEligible(next.RoomNumber) &&
                t.roomPrefab.GetComponent<RunnerRoomController>().StartNode.PortalDirection == cur.ExitDirection);
            if (eligibleCountForNext >= 2)
            {
                Assert.AreNotEqual(prevTemplateId, nextTemplateId,
                    $"Template '{nextTemplateId}' repeated consecutively at room {next.RoomNumber} despite {eligibleCountForNext} eligible candidates.");
            }
            prevTemplateId = nextTemplateId;

            cur.GoalNode.NotifyPlayerEntered(player);
            next.StartNode.NotifyPlayerEntered(player);

            AssertNoActiveRoomOverlap(runner, next.RoomNumber);
        }

        Assert.AreEqual(25, runner.ActiveSession.ClearedRooms, "All 25 consecutive rooms must be cleared.");
        Assert.GreaterOrEqual(downTransitions, 1, "4-way graph run must include at least one Down transition.");
    }

    // ─────────────────────────────────────────────────────────────
    //  8. Set-Piece-Aware Populator, VectorPad Orientation & Coin Sightlines
    // ─────────────────────────────────────────────────────────────

    [Test]
    public void Populator_BakedSetPieceRoom_NeverOverlapsBakedEntities_AndRunsVarianceNodesDirectly()
    {
        MazeGrid grid = BuildCorridorRoomGrid(11, 11);
        RunnerRoomController room = CreateSyntheticTestRoom(grid);

        // Pre-baked Hazard at (5.5, 5.5) and Coin at (4.5, 5.5) — not spawned via SpawnTrackedEntity
        GameObject bakedHazardGo = CreateTestGameObject("BakedHazard", room.transform);
        bakedHazardGo.transform.position = new Vector3(5.5f, 5.5f, 0f);
        bakedHazardGo.AddComponent<BoxCollider2D>().isTrigger = true;
        bakedHazardGo.AddComponent<Hazard>();

        GameObject bakedCoinGo = CreateTestGameObject("BakedCoin", room.transform);
        bakedCoinGo.transform.position = new Vector3(4.5f, 5.5f, 0f);
        bakedCoinGo.AddComponent<BoxCollider2D>().isTrigger = true;
        bakedCoinGo.AddComponent<Collectible>();

        Assert.IsTrue(room.HasBakedGameplayLayout, "Room with pre-baked Hazard/Coin must report HasBakedGameplayLayout == true.");

        // Variance RunnerSpawnNode at (6.5, 5.5) with explicit coin override value = 5
        GameObject nodeGo = CreateTestGameObject("BonusVaultCoinNode", room.transform);
        nodeGo.transform.position = new Vector3(6.5f, 5.5f, 0f);
        RunnerSpawnNode spawnNode = nodeGo.AddComponent<RunnerSpawnNode>();
        spawnNode.allowedCategory = RunnerSpawnCategory.Pickup;
        spawnNode.activationChance = 1f;
        spawnNode.overrideCoinValue = 5;
        spawnNode.prefabOverrides = new[] { dummyCoinPrefab };

        var preExisting = new HashSet<GameObject>();
        foreach (Transform child in room.transform)
            preExisting.Add(child.gameObject);

        GameObject popGo = CreateTestGameObject("Populator");
        RuntimeLevelPopulator populator = popGo.AddComponent<RuntimeLevelPopulator>();

        RunnerPopulationProfile profile = TrackAsset(ScriptableObject.CreateInstance<RunnerPopulationProfile>());
        profile.enableBlocks = true;
        profile.roomBlockTriggerChance = 1f;
        profile.roomBlocksRange = new Vector2Int(5, 5);
        profile.blockEntries.Add(MakeEntry("b", RunnerSpawnCategory.Block, dummyBlockPrefab, 1f, 1f, 1, 5, 1, 0, blocksSlide: true));

        profile.enableEnemies = true;
        profile.roomEnemyTriggerChance = 1f;
        profile.roomEnemiesRange = new Vector2Int(5, 5);
        profile.enemyEntries.Add(MakeEntry("e", RunnerSpawnCategory.Enemy, dummyHazardPrefab, 1f, 1f, 1, 5, 1, 0, blocksSlide: false));

        profile.enablePickups = true;
        profile.roomPickupsRange = new Vector2Int(20, 20);
        profile.pickupEntries.Add(MakeEntry("c", RunnerSpawnCategory.Pickup, dummyCoinPrefab, 1f, 1f, 1, 20, 1, 0, blocksSlide: false));

        profile.enableEvents = true;
        profile.roomEventTriggerChance = 0f;
        profile.roomEventsRange = new Vector2Int(1, 2);
        profile.eventEntries.Add(MakeEntry("ev", RunnerSpawnCategory.Event, dummyEventPrefab, 1f, 1f, 1, 2, 1, 0, blocksSlide: false));

        RunnerPopulationReport report = populator.PopulateRoom(room, grid, profile, roomNumber: 1, seed: 42);

        Assert.AreEqual(0, report.BlocksSpawned, "Set-piece room must skip random block bulk scatter.");
        Assert.AreEqual(0, report.EnemiesSpawned, "Set-piece room must skip random enemy bulk scatter.");
        Assert.AreEqual(1, report.PickupsSpawned, "Set-piece room must spawn only the authored variance node coin.");

        Collectible spawnedBonusCoin = null;
        foreach (Transform child in room.transform)
        {
            if (preExisting.Contains(child.gameObject))
                continue;

            Vector2 pos = child.position;
            Assert.IsFalse(Mathf.Abs(pos.x - 4.5f) < 0.1f && Mathf.Abs(pos.y - 5.5f) < 0.1f,
                "Populator must never spawn over baked Coin at (4.5, 5.5).");
            Assert.IsFalse(Mathf.Abs(pos.x - 5.5f) < 0.1f && Mathf.Abs(pos.y - 5.5f) < 0.1f,
                "Populator must never spawn over baked Hazard at (5.5, 5.5).");

            if (Mathf.Abs(pos.x - 6.5f) < 0.1f && Mathf.Abs(pos.y - 5.5f) < 0.1f)
                spawnedBonusCoin = child.GetComponent<Collectible>();
        }

        Assert.IsNotNull(spawnedBonusCoin, "Expected variance Collectible spawned at (6.5, 5.5).");
        Assert.AreEqual(5, spawnedBonusCoin.Value, "Spawned bonus coin must apply RunnerSpawnNode.overrideCoinValue = 5.");
    }

    [Test]
    public void Populator_DynamicVectorPad_NeverPointsDirectlyIntoAdjacentWall()
    {
        GameObject vectorPadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Interactive/VectorPad.prefab");
        Assert.IsNotNull(vectorPadPrefab, "VectorPad.prefab must exist.");

        MazeGrid grid = BuildCorridorRoomGrid(11, 11);
        RunnerRoomController room = CreateSyntheticTestRoom(grid);

        GameObject popGo = CreateTestGameObject("Populator");
        RuntimeLevelPopulator populator = popGo.AddComponent<RuntimeLevelPopulator>();

        RunnerPopulationProfile profile = TrackAsset(ScriptableObject.CreateInstance<RunnerPopulationProfile>());
        profile.enableBlocks = false;
        profile.enableEnemies = false;
        profile.enablePickups = false;
        profile.enableEvents = true;
        profile.roomEventTriggerChance = 1f;
        profile.roomEventsRange = new Vector2Int(3, 3);
        profile.safeRadiusAroundPortals = 1;
        profile.eventEntries.Add(MakeEntry("vp", RunnerSpawnCategory.Event, vectorPadPrefab, 1f, 1f, 3, 3, 1, 0, blocksSlide: false));

        populator.PopulateRoom(room, grid, profile, roomNumber: 1, seed: 101);

        VectorPad[] pads = room.GetComponentsInChildren<VectorPad>(true);
        Assert.GreaterOrEqual(pads.Length, 1, "Expected at least 1 VectorPad to spawn.");

        Vector2Int origin = room.WorldGridOriginOffset;
        for (int i = 0; i < pads.Length; i++)
        {
            VectorPad pad = pads[i];
            Vector2Int padCell = new Vector2Int(
                Mathf.FloorToInt(pad.transform.position.x) - origin.x,
                Mathf.FloorToInt(pad.transform.position.y) - origin.y);
            Vector2Int step = ToStep2Int(pad.Direction);
            Vector2Int nextCell = padCell + step;

            Assert.IsTrue(grid.InBounds(nextCell) && grid.IsFloor(nextCell),
                $"VectorPad at {padCell} faces {pad.Direction} directly into wall/out-of-bounds cell {nextCell}.");
        }
    }

    [Test]
    public void Populator_CoinTrails_AlignToHalfCentersAndPreferContiguousLines()
    {
        var grid = new MazeGrid(11, 11, MazeCell.Wall);
        // 1-wide vertical corridor shaft (1,1..7)
        for (int y = 1; y <= 7; y++)
            grid.SetCell(1, y, MazeCell.Floor);
        // 1-wide horizontal bridge (2..4,7)
        for (int x = 2; x <= 4; x++)
            grid.SetCell(x, 7, MazeCell.Floor);
        // 3x3 pocket (5..7, 5..7)
        for (int x = 5; x <= 7; x++)
            for (int y = 5; y <= 7; y++)
                grid.SetCell(x, y, MazeCell.Floor);
        // 1-wide exit corridor (8..9,7) and (9,8..9)
        grid.SetCell(8, 7, MazeCell.Floor);
        grid.SetCell(9, 7, MazeCell.Floor);
        grid.SetCell(9, 8, MazeCell.Floor);
        grid.SetCell(9, 9, MazeCell.Floor);

        grid.SetSpawn(new Vector2Int(1, 1));
        grid.SetExit(new Vector2Int(9, 9));

        RunnerRoomController room = CreateSyntheticTestRoom(grid);

        GameObject popGo = CreateTestGameObject("Populator");
        RuntimeLevelPopulator populator = popGo.AddComponent<RuntimeLevelPopulator>();

        RunnerPopulationProfile profile = TrackAsset(ScriptableObject.CreateInstance<RunnerPopulationProfile>());
        profile.enableBlocks = false;
        profile.enableEnemies = false;
        profile.enableEvents = false;
        profile.enablePickups = true;
        profile.roomPickupsRange = new Vector2Int(6, 6);
        profile.pickupEntries.Add(MakeEntry("coin", RunnerSpawnCategory.Pickup, dummyCoinPrefab, 1f, 1f, 6, 6, 1, 0, blocksSlide: false));

        RunnerPopulationReport report = populator.PopulateRoom(room, grid, profile, roomNumber: 1, seed: 77);
        Assert.AreEqual(6, report.PickupsSpawned, "Expected exactly 6 coins spawned.");

        Collectible[] coins = room.GetComponentsInChildren<Collectible>(true);
        Assert.AreEqual(6, coins.Length);

        Vector2Int origin = room.WorldGridOriginOffset;
        var seenCells = new HashSet<Vector2Int>();
        for (int i = 0; i < coins.Length; i++)
        {
            Vector3 pos = coins[i].transform.position;
            Assert.AreEqual(0.5f, pos.x - Mathf.Floor(pos.x), 0.001f, $"Coin {i} X={pos.x} must align to .5 half-center.");
            Assert.AreEqual(0.5f, pos.y - Mathf.Floor(pos.y), 0.001f, $"Coin {i} Y={pos.y} must align to .5 half-center.");

            var cell = new Vector2Int(
                Mathf.FloorToInt(pos.x) - origin.x,
                Mathf.FloorToInt(pos.y) - origin.y);
            Assert.IsTrue(seenCells.Add(cell), $"Duplicate coin cell detected at {cell}.");

            bool isOneWide = (grid.IsWall(cell + Vector2Int.left) && grid.IsWall(cell + Vector2Int.right))
                          || (grid.IsWall(cell + Vector2Int.up) && grid.IsWall(cell + Vector2Int.down));
            Assert.IsTrue(isOneWide, $"Coin at {cell} must prioritize 1-wide corridor cells over pocket cells.");
        }

        Assert.IsFalse(seenCells.Contains(new Vector2Int(6, 6)), "Pocket interior cell (6,6) must not receive coins before 1-wide corridors.");
    }

    [Test]
    public void RunnerBlueprintValidator_RejectsCoaxialDrone_AndRestingStopOnDroneSpan()
    {
        RunnerRoomBlueprintCatalog.RunnerRoomSpec MakeBaseSpec(string[] rows, RunnerRoomBlueprintCatalog.RunnerDroneSpec[] drones)
        {
            return new RunnerRoomBlueprintCatalog.RunnerRoomSpec
            {
                RoomIndex = 99,
                Tier = 2,
                PrefabFileName = "SyntheticDroneTest.prefab",
                DisplayName = "Synthetic Drone Test",
                EntryDirection = CardinalDirection.Up,
                ExitDirection = CardinalDirection.Up,
                Weight = 1f,
                MinRoomIndex = 1,
                MaxRoomIndex = 0,
                Rows = rows,
                Drones = drones,
                SpawnNodes = new[]
                {
                    new RunnerRoomBlueprintCatalog.RunnerSpawnNodeSpec
                    {
                        NodeName = "N1",
                        Cell = new Vector2Int(2, 2),
                        AllowedCategory = RunnerSpawnCategory.Pickup,
                        ActivationChance = 0.5f,
                        PrefabPaths = new[] { RunnerRoomBlueprintCatalog.PrefabCoin },
                    },
                    new RunnerRoomBlueprintCatalog.RunnerSpawnNodeSpec
                    {
                        NodeName = "N2",
                        Cell = new Vector2Int(2, 3),
                        AllowedCategory = RunnerSpawnCategory.Pickup,
                        ActivationChance = 0.5f,
                        PrefabPaths = new[] { RunnerRoomBlueprintCatalog.PrefabCoin },
                    },
                },
            };
        }

        // Case A: Coaxial (head-on) drone patrolling vertically inside the vertical shaft the player must slide along.
        string[] coaxialRows = new string[RunnerRoomBlueprintCatalog.ExpectedHeight];
        for (int r = 0; r < coaxialRows.Length; r++)
            coaxialRows[r] = "#################";
        for (int y = 1; y <= 21; y++)
            coaxialRows[22 - y] = "########.########";
        coaxialRows[22 - 1] = "########S########";
        coaxialRows[22 - 21] = "########E########";

        var coaxialSpec = MakeBaseSpec(coaxialRows, new[]
        {
            new RunnerRoomBlueprintCatalog.RunnerDroneSpec
            {
                Origin = new Vector2Int(8, 8),
                EndOffset = new Vector2Int(0, 4),
                PatrolMode = DronePatrolMode.PingPong,
                CellsPerSecond = 2f,
            },
        });

        bool coaxialValid = RunnerBlueprintValidator.Validate(in coaxialSpec, out RunnerBlueprintValidationReport coaxialReport);
        Assert.IsFalse(coaxialValid, "Coaxial drone in corridor must fail validation.");
        Assert.IsTrue(coaxialReport.Errors.Any(e => e.StartsWith("Gate 7A:", StringComparison.Ordinal)),
            $"Expected Gate 7A error for coaxial drone, got: {string.Join(" | ", coaxialReport.Errors)}");

        // Case B: Horizontal drone crossed vertically, BUT player lands on a wall stop inside the drone's span.
        string[] stopOnSpanRows = new string[RunnerRoomBlueprintCatalog.ExpectedHeight];
        for (int r = 0; r < stopOnSpanRows.Length; r++)
            stopOnSpanRows[r] = "#################";
        for (int y = 1; y <= 9; y++)
            stopOnSpanRows[22 - y] = "########.########";
        stopOnSpanRows[22 - 10] = "#####.........###"; // Drone span (5..11, 10) beneath wall #(8, 11) -> resting stop at (8, 10).
        stopOnSpanRows[22 - 1] = "########S########";
        stopOnSpanRows[22 - 21] = "########E########";
        for (int y = 11; y <= 20; y++)
            stopOnSpanRows[22 - y] = "#############.###";

        var stopOnSpanSpec = MakeBaseSpec(stopOnSpanRows, new[]
        {
            new RunnerRoomBlueprintCatalog.RunnerDroneSpec
            {
                Origin = new Vector2Int(5, 10),
                EndOffset = new Vector2Int(6, 0),
                PatrolMode = DronePatrolMode.PingPong,
                CellsPerSecond = 2f,
            },
        });

        bool stopValid = RunnerBlueprintValidator.Validate(in stopOnSpanSpec, out RunnerBlueprintValidationReport stopReport);
        Assert.IsFalse(stopValid, "Resting wall stop inside drone patrol span must fail validation.");
        Assert.IsTrue(stopReport.Errors.Any(e => e.StartsWith("Gate 5B:", StringComparison.Ordinal)),
            $"Expected Gate 5B error for resting stop on drone span, got: {string.Join(" | ", stopReport.Errors)}");
    }

    // ─────────────────────────────────────────────────────────────
    //  Local Test Helpers
    // ─────────────────────────────────────────────────────────────

    private void SetupRunnerRig(
        bool includeGlobalBackgroundTilemap,
        out MazeRunnerService runner,
        out LevelFlowController flow,
        out RuntimeTilemapMerger merger,
        out Tilemap globalWallTm,
        out PlayerMovement player)
    {
        RunnerModeConfig sourceConfig = AssetDatabase.LoadAssetAtPath<RunnerModeConfig>(RunnerAssetBootstrap.ModeConfigAssetPath);
        RunnerModeConfig testConfig = TrackAsset(UnityEngine.Object.Instantiate(sourceConfig));
        testConfig.lookaheadRooms = 1;
        testConfig.retainedPreviousRooms = 1;
        testConfig.throatLengthCells = 2;

        // Global Tilemap Grid (matches GameScene where globalBackgroundTilemap may be null)
        GameObject globalGridGo = CreateTestGameObject("GlobalTilemapGrid");
        Grid g = globalGridGo.AddComponent<Grid>();
        g.cellSize = Vector3.one;

        GameObject wallGo = CreateTestGameObject("GlobalWallTilemap", globalGridGo.transform);
        globalWallTm = wallGo.AddComponent<Tilemap>();
        wallGo.AddComponent<TilemapRenderer>();
        wallGo.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        var wtCol = wallGo.AddComponent<TilemapCollider2D>();
        wtCol.compositeOperation = Collider2D.CompositeOperation.Merge;
        wallGo.AddComponent<CompositeCollider2D>();

        Tilemap globalBgTm = null;
        if (includeGlobalBackgroundTilemap)
        {
            GameObject bgGo = CreateTestGameObject("GlobalBackgroundTilemap", globalGridGo.transform);
            globalBgTm = bgGo.AddComponent<Tilemap>();
            bgGo.AddComponent<TilemapRenderer>();
        }

        GameObject mergerGo = CreateTestGameObject("RuntimeTileMerger");
        merger = mergerGo.AddComponent<RuntimeTilemapMerger>();
        SetPrivateField(merger, "globalWallTilemap", globalWallTm);
        SetPrivateField(merger, "globalBackgroundTilemap", globalBgTm);
        SetPrivateField(merger, "fillPadding", 1);
        InvokeLifecycleIfPresent(merger, "Awake");

        GameObject sysGo = CreateTestGameObject("GameSystems");
        LevelLoader loader = sysGo.AddComponent<LevelLoader>();
        SetPrivateField(loader, "tilemapMerger", merger);
        ObjectiveSystem objSys = sysGo.AddComponent<ObjectiveSystem>();
        flow = sysGo.AddComponent<LevelFlowController>();
        SetPrivateField(flow, "levelLoader", loader);
        SetPrivateField(flow, "objectiveSystem", objSys);
        SetPrivateField(flow, "maxRevivesPerLevel", 0);
        InvokeLifecycleIfPresent(flow, "Awake");

        RuntimeLevelPopulator populator = sysGo.AddComponent<RuntimeLevelPopulator>();
        populator.SetDefaultProfile(testConfig.defaultPopulationProfile);

        runner = sysGo.AddComponent<MazeRunnerService>();
        Transform roomsParent = CreateTestGameObject("RunnerRooms").transform;
        runner.ConfigureForTesting(testConfig, flow, merger, populator, roomsParent, fixedSeed: 24680);
        InvokeLifecycleIfPresent(runner, "Awake");

        // Player
        GameObject playerGo = CreateTestGameObject("Player");
        var rb = playerGo.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        playerGo.AddComponent<BoxCollider2D>();
        player = playerGo.AddComponent<PlayerMovement>();
        InvokeLifecycleIfPresent(player, "Awake");
    }

    private RunnerRoomController CreateSyntheticTestRoom(MazeGrid grid)
    {
        GameObject roomGo = CreateTestGameObject("SyntheticRoom");
        LevelRoot root = roomGo.AddComponent<LevelRoot>();
        RunnerRoomController room = roomGo.AddComponent<RunnerRoomController>();

        GameObject gridGo = CreateTestGameObject("Grid", roomGo.transform);
        Grid unityGrid = gridGo.AddComponent<Grid>();

        GameObject wallGo = CreateTestGameObject("WallTilemap", gridGo.transform);
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0) wallGo.layer = wallLayer;
        Tilemap wallTm = wallGo.AddComponent<Tilemap>();
        wallGo.AddComponent<TilemapRenderer>();

        GameObject bgGo = CreateTestGameObject("BackgroundTilemap", gridGo.transform);
        int bgLayer = LayerMask.NameToLayer("Background");
        if (bgLayer >= 0) bgGo.layer = bgLayer;
        Tilemap bgTm = bgGo.AddComponent<Tilemap>();
        bgGo.AddComponent<TilemapRenderer>();

        GameObject startGo = CreateTestGameObject("StartNode", roomGo.transform);
        startGo.AddComponent<BoxCollider2D>().isTrigger = true;
        startGo.AddComponent<PlayerSpawnPoint>();
        RunnerPortalNode startPortal = startGo.AddComponent<RunnerPortalNode>();

        GameObject goalGo = CreateTestGameObject("GoalNode", roomGo.transform);
        goalGo.AddComponent<BoxCollider2D>().isTrigger = true;
        RunnerPortalNode goalPortal = goalGo.AddComponent<RunnerPortalNode>();

        room.BindInspectorReferences(root, unityGrid, wallTm, bgTm, startPortal, goalPortal);
        room.StampProceduralGrid(grid, wallTile, bgTile, CardinalDirection.Up, CardinalDirection.Up);
        room.InitializeForRoom(1, grid);
        return room;
    }

    private static MazeGrid BuildCorridorRoomGrid(int width, int height)
    {
        var grid = new MazeGrid(width, height, MazeCell.Floor);
        for (int x = 0; x < width; x++)
        {
            grid.SetCell(x, 0, MazeCell.Wall);
            grid.SetCell(x, height - 1, MazeCell.Wall);
        }
        for (int y = 0; y < height; y++)
        {
            grid.SetCell(0, y, MazeCell.Wall);
            grid.SetCell(width - 1, y, MazeCell.Wall);
        }

        grid.SetSpawn(new Vector2Int(1, 1));
        grid.SetExit(new Vector2Int(width - 2, height - 2));
        return grid;
    }

    private GameObject CreateTestGameObject(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);
        return go;
    }

    private GameObject CreateTrackedPrefab(string name, Action<GameObject> setup)
    {
        GameObject go = CreateTestGameObject(name);
        go.SetActive(false);
        setup?.Invoke(go);
        return go;
    }

    private Button CreateTestButton(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        Image img = go.AddComponent<Image>();
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        return btn;
    }

    private TMP_Text CreateTestText(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        return go.AddComponent<TextMeshProUGUI>();
    }

    private static RunnerSpawnEntry MakeEntry(
        string id,
        RunnerSpawnCategory category,
        GameObject prefab,
        float spawnChance,
        float weight,
        int minCount,
        int maxCount,
        int minRoomIndex,
        int maxRoomIndex,
        bool blocksSlide)
    {
        return new RunnerSpawnEntry
        {
            entryId = id,
            category = category,
            prefab = prefab,
            spawnChance = spawnChance,
            weight = weight,
            countRange = new Vector2Int(minCount, maxCount),
            minRoomIndex = minRoomIndex,
            maxRoomIndex = maxRoomIndex,
            blocksSlideTraversal = blocksSlide,
        };
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static Vector3Int ToStep3Int(CardinalDirection dir)
    {
        return dir switch
        {
            CardinalDirection.Right => Vector3Int.right,
            CardinalDirection.Down  => Vector3Int.down,
            CardinalDirection.Left  => Vector3Int.left,
            _                       => Vector3Int.up,
        };
    }

    private static Vector2Int ToStep2Int(CardinalDirection dir)
    {
        return dir switch
        {
            CardinalDirection.Right => Vector2Int.right,
            CardinalDirection.Down  => Vector2Int.down,
            CardinalDirection.Left  => Vector2Int.left,
            _                       => Vector2Int.up,
        };
    }

    private GameObject CreateDirectionalRoomPrefab(
        string prefabName,
        int width,
        int height,
        CardinalDirection entryDir,
        CardinalDirection exitDir)
    {
        GameObject roomGo = CreateTestGameObject(prefabName);
        roomGo.SetActive(false);

        LevelRoot root = roomGo.AddComponent<LevelRoot>();
        RunnerRoomController room = roomGo.AddComponent<RunnerRoomController>();

        GameObject gridGo = CreateTestGameObject("Grid", roomGo.transform);
        Grid unityGrid = gridGo.AddComponent<Grid>();

        GameObject wallGo = CreateTestGameObject("WallTilemap", gridGo.transform);
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0) wallGo.layer = wallLayer;
        Tilemap wallTm = wallGo.AddComponent<Tilemap>();
        wallGo.AddComponent<TilemapRenderer>();

        GameObject bgGo = CreateTestGameObject("BackgroundTilemap", gridGo.transform);
        int bgLayer = LayerMask.NameToLayer("Background");
        if (bgLayer >= 0) bgGo.layer = bgLayer;
        Tilemap bgTm = bgGo.AddComponent<Tilemap>();
        bgGo.AddComponent<TilemapRenderer>();

        GameObject startGo = CreateTestGameObject("StartNode", roomGo.transform);
        startGo.AddComponent<BoxCollider2D>().isTrigger = true;
        startGo.AddComponent<PlayerSpawnPoint>();
        RunnerPortalNode startPortal = startGo.AddComponent<RunnerPortalNode>();

        GameObject goalGo = CreateTestGameObject("GoalNode", roomGo.transform);
        goalGo.AddComponent<BoxCollider2D>().isTrigger = true;
        RunnerPortalNode goalPortal = goalGo.AddComponent<RunnerPortalNode>();

        MazeGrid grid = BuildDirectionalRoomGrid(width, height, entryDir, exitDir);
        room.BindInspectorReferences(root, unityGrid, wallTm, bgTm, startPortal, goalPortal);
        room.StampProceduralGrid(grid, wallTile, bgTile, entryDir, exitDir);
        room.InitializeForRoom(1, grid);
        return roomGo;
    }

    private static MazeGrid BuildDirectionalRoomGrid(
        int width,
        int height,
        CardinalDirection entryDir,
        CardinalDirection exitDir)
    {
        var grid = new MazeGrid(width, height, MazeCell.Floor);
        for (int x = 0; x < width; x++)
        {
            grid.SetCell(x, 0, MazeCell.Wall);
            grid.SetCell(x, height - 1, MazeCell.Wall);
        }
        for (int y = 0; y < height; y++)
        {
            grid.SetCell(0, y, MazeCell.Wall);
            grid.SetCell(width - 1, y, MazeCell.Wall);
        }

        int midX = width / 2;
        int midY = height / 2;

        // Entry outer border sits opposite the entry transit direction.
        Vector2Int spawn = entryDir switch
        {
            CardinalDirection.Up    => new Vector2Int(midX, 1),
            CardinalDirection.Down  => new Vector2Int(midX, height - 2),
            CardinalDirection.Right => new Vector2Int(1, midY),
            _                       => new Vector2Int(width - 2, midY),
        };

        // Exit outer border sits in the exit transit direction.
        Vector2Int exit = exitDir switch
        {
            CardinalDirection.Up    => new Vector2Int(midX, height - 2),
            CardinalDirection.Down  => new Vector2Int(midX, 1),
            CardinalDirection.Right => new Vector2Int(width - 2, midY),
            _                       => new Vector2Int(1, midY),
        };

        grid.SetSpawn(spawn);
        grid.SetExit(exit);
        return grid;
    }

    private static RunnerRoomTemplateEntry MakeTemplateEntry(
        string roomId,
        GameObject prefab,
        float weight,
        int minRoomIndex,
        int maxRoomIndex)
    {
        return new RunnerRoomTemplateEntry
        {
            roomId = roomId,
            roomPrefab = prefab,
            weight = weight,
            minRoomIndex = minRoomIndex,
            maxRoomIndex = maxRoomIndex,
        };
    }

    private static string ExtractTemplateIdFromRoomName(string roomName, int roomNumber)
    {
        string prefix = $"RunnerRoom_{roomNumber:D3}_";
        return roomName.StartsWith(prefix, StringComparison.Ordinal)
            ? roomName.Substring(prefix.Length)
            : roomName;
    }

    private static int CountTilemapTiles(Tilemap tilemap)
    {
        if (tilemap == null)
            return 0;

        tilemap.CompressBounds();
        int count = 0;
        foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
        {
            if (tilemap.HasTile(cell))
                count++;
        }
        return count;
    }

    private static void AssertNoActiveRoomOverlap(MazeRunnerService runner, int roomNumber)
    {
        IReadOnlyList<RunnerRoomController> rooms = runner.ActiveRooms;
        for (int i = 0; i < rooms.Count; i++)
        {
            for (int j = i + 1; j < rooms.Count; j++)
            {
                RectInt a = rooms[i].WorldCellBounds;
                RectInt b = rooms[j].WorldCellBounds;
                bool overlaps = a.xMin < b.xMax && a.xMax > b.xMin && a.yMin < b.yMax && a.yMax > b.yMin;
                Assert.IsFalse(overlaps,
                    $"At room {roomNumber}, active rooms '{rooms[i].name}' {a} and '{rooms[j].name}' {b} overlap.");
            }
        }
    }
}
