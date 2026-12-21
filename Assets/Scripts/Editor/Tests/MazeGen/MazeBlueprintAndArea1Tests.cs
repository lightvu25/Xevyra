using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Verification suite for the upgraded MazeGen v2 pipeline:
/// - Annotated ASCII serialization & revision tracking (<see cref="MazeGrid"/>)
/// - Mechanic-aware <see cref="MazeBlueprintSolver"/> physics parity
/// - Directional <see cref="MazeSpineGenerator"/> (<see cref="MazeGenerationMode.SpineFirst"/>)
/// - Full 20-level Area 1 (Lab) acceptance & <see cref="LevelDataValidator"/> gate
/// - Live Physics2D parity on baked Area 1 prefabs (<c>L01, L05, L08, L13, L20</c>)
/// </summary>
[TestFixture]
public class MazeBlueprintAndArea1Tests
{
    private const float Dt = 0.02f;
    private static readonly Vector3 ArenaOrigin = new Vector3(-500f, 500f, 0f);

    private readonly List<GameObject> spawned = new List<GameObject>();
    private SimulationMode2D previousSimMode;

    [SetUp]
    public void SetUp()
    {
        previousSimMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            if (spawned[i] != null)
                UnityEngine.Object.DestroyImmediate(spawned[i]);
        }
        spawned.Clear();
        Physics2D.simulationMode = previousSimMode;
        Physics2D.SyncTransforms();
    }

    private static MazeDifficultyProfile LoadProfile(string name)
    {
        var p = AssetDatabase.LoadAssetAtPath<MazeDifficultyProfile>(
            $"{MazePatternBootstrap.ProfilesFolder}/Profile_{name}.asset");
        Assert.IsNotNull(p, $"Missing profile '{name}'.");
        return p;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  1. Annotated ASCII & Revision Tests
    // ─────────────────────────────────────────────────────────────────────

    [Test]
    public void AnnotatedAscii_RoundTripsAllMechanicsAndMarkers()
    {
        string[] rows =
        {
            "###########",
            "#E*cXG/\\KB#",
            "#F^v<>....#",
            "#S........#",
            "###########",
        };

        MazeGrid grid = MazeGrid.FromAnnotatedAsciiLines(rows);
        Assert.AreEqual(11, grid.Width);
        Assert.AreEqual(5, grid.Height);
        Assert.AreEqual(new Vector2Int(1, 1), grid.Spawn);
        Assert.AreEqual(new Vector2Int(1, 3), grid.Exit);

        Assert.AreEqual(MazeCellFeature.Star,           grid.GetFeature(2, 3));
        Assert.AreEqual(MazeCellFeature.Coin,           grid.GetFeature(3, 3));
        Assert.AreEqual(MazeCellFeature.Hazard,         grid.GetFeature(4, 3));
        Assert.AreEqual(MazeCellFeature.GravityBlock,   grid.GetFeature(5, 3));
        Assert.AreEqual(MazeCellFeature.WedgeSlash,     grid.GetFeature(6, 3));
        Assert.AreEqual(MazeCellFeature.WedgeBackslash, grid.GetFeature(7, 3));
        Assert.AreEqual(MazeCellFeature.CrackedBlock,   grid.GetFeature(8, 3));
        Assert.AreEqual(MazeCellFeature.BrittleFloor,   grid.GetFeature(9, 3));

        Assert.AreEqual(MazeCellFeature.FailingTile,    grid.GetFeature(1, 2));
        Assert.AreEqual(MazeCellFeature.VectorPadUp,    grid.GetFeature(2, 2));
        Assert.AreEqual(MazeCellFeature.VectorPadDown,  grid.GetFeature(3, 2));
        Assert.AreEqual(MazeCellFeature.VectorPadLeft,  grid.GetFeature(4, 2));
        Assert.AreEqual(MazeCellFeature.VectorPadRight, grid.GetFeature(5, 2));

        string[] roundTrip = grid.ToAnnotatedAsciiLines(includeMarkers: true);
        Assert.AreEqual(rows, roundTrip);

        int revBefore = grid.Revision;
        grid.SetCell(2, 3, MazeCell.Wall);
        Assert.Greater(grid.Revision, revBefore);
        Assert.AreEqual(MazeCellFeature.None, grid.GetFeature(2, 3), "Setting a Wall must clear cell features.");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  2. MazeBlueprintSolver Physics Parity Unit Tests
    // ─────────────────────────────────────────────────────────────────────

    [Test]
    public void Solver_CrackedBlock_RequiresFiveTilesStrictlyPrior_AndPreservesThroughSlashWedge()
    {
        // Row 5 (gy=5): #S....K..E#  Wait: x=1(S),2,3,4,5(4 tiles before x=6) -> K at (6,5) bounces!
        // Lower route: x=1(S)->D(1,1)->R(6,1 /)->U(6,5 K) => D=4 + R=5 = 9? Actually let's test direct 5-tile bank:
        // Direct row: S(1,1)->U(1,5)->R(7,5): x=2,3,4,5,6 = 5 tiles before K(7,5)!
        MazeGrid bounceOnly = MazeGrid.FromAnnotatedAsciiLines(new[]
        {
            "###########",
            "#S...K...E#",
            "###########",
        });
        MazeBlueprintReport bounceReport = MazeBlueprintSolver.Solve(bounceOnly, true, false, false);
        Assert.IsFalse(bounceReport.IsValid, "Only 3 tiles before K (x=2,3,4) must bounce off K and leave E unreachable.");

        // 5 tiles strictly prior through '/' wedge:
        // (1,1) S -> R (4 tiles to x=5) -> U or directly R(2,1) -> U(2,4 /) [1+1+1 = 3], wait:
        // S(1,1) -> R (x=2,3,4 = 3 tiles) -> (5,1) -> no: S(1,1)->U(1,4 /) [3 tiles: (1,2),(1,3),(1,4)] -> R[(2,4),(3,4) = +2 = 5 tiles!] -> K(4,4) -> R(6,4 E)!
        MazeGrid ricochetBreak = MazeGrid.FromAnnotatedAsciiLines(new[]
        {
            "########",
            "#/..K.E#",
            "#..#####",
            "#..#####",
            "#S.#####",
            "########",
        });
        // Check gy: H=6. gy=5 #, gy=4 #/..K.E# [(1,4)=/, (2,4)=., (3,4)=., (4,4)=K, (5,4)=., (6,4)=E]
        // (1,1)->U: (1,2),(1,3),(1,4 '/')[tiles=3, U->R], (2,4)[tiles=4], (3,4)[tiles=5], hits (4,4 'K') with tiles=5 -> SMASH! Stops at (6,4)=E!
        MazeBlueprintReport smashReport = MazeBlueprintSolver.Solve(ricochetBreak, true, true, false);
        Assert.IsTrue(smashReport.IsValid, "S->U through '/' preserving 5 tiles before K must smash K in 1 move: " + string.Join("; ", smashReport.Errors));
        Assert.AreEqual(1, smashReport.ShortestSolutionMoves);
    }

    [Test]
    public void Solver_GravityBlock_HaltsMidCorridorAndHazardBlocksDirectExit()
    {
        // (1,1) S -> R stops at G(4,1) -> U(4,5 E) [with X(7,1) killing blind R overshoot when G isn't stopped? G stops at (4,1)!]
        MazeGrid grid = MazeGrid.FromAnnotatedAsciiLines(new[]
        {
            "#########",
            "####E####",
            "####.####",
            "####.####",
            "#S..G..X#",
            "#########",
        });

        MazeBlueprintReport rep = MazeBlueprintSolver.Solve(grid, true, true, false);
        Assert.IsTrue(rep.IsValid, string.Join("; ", rep.Errors));
        Assert.AreEqual(2, rep.ShortestSolutionMoves);
        Assert.AreEqual(new Vector2Int(4, 1), rep.SolutionStops[1]);
        Assert.AreEqual(MazeDir.East, rep.SolutionDirections[0]);
        Assert.AreEqual(MazeDir.North, rep.SolutionDirections[1]);
    }

    [Test]
    public void Solver_RejectsPassThroughExit_MidMapExit_AndUnreachablePreExitStar()
    {
        // Pass-through E + Mid-map E
        MazeGrid midPassExit = MazeGrid.FromAnnotatedAsciiLines(new[]
        {
            "#######",
            "#.....#",
            "#.#.#.#",
            "#.#.#.#",
            "#.#E#.#",
            "#.#.#.#",
            "#.#.#.#",
            "#S....#",
            "#######",
        });
        MazeBlueprintReport midRep = MazeBlueprintSolver.Solve(midPassExit, true, true, false);
        Assert.IsFalse(midRep.IsValid);
        Assert.IsFalse(midRep.IsExitStopReached);
        Assert.IsFalse(midRep.IsExitAtFarEnd);

        // Star placed past Exit pocket (must touch E to reach '*' -> fails CanCollectAllStarsBeforeExit)
        MazeGrid starOnlyPastE = MazeGrid.FromAnnotatedAsciiLines(new[]
        {
            "#######",
            "#*E...#",
            "###.#.#",
            "#S..#.#",
            "#######",
        });
        // H=5: (1,1) S -> R(3,1)->U(3,3)->L(1,3)* [passes (2,3 E)!] Wait: (1,3) is a stop against (0,3)=#, so touching E first is unavoidable when going L to (1,3)*!
        MazeBlueprintReport starRep = MazeBlueprintSolver.Solve(starOnlyPastE, true, false, true);
        Assert.IsFalse(starRep.IsValid, "Must reject map where collecting '*' requires sliding over E first.");
        Assert.IsFalse(starRep.CanCollectAllStarsBeforeExit);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  3. Spine-First Generator Tests
    // ─────────────────────────────────────────────────────────────────────

    [Test]
    public void SpineGenerator_IsDeterministic_AndValidAcrossProfiles()
    {
        MazeDifficultyProfile[] profiles =
        {
            LoadProfile("Learn"),
            LoadProfile("Navigate"),
            LoadProfile("Master"),
        };

        for (int i = 0; i < profiles.Length; i++)
        {
            var req = new MazeGenerationRequest
            {
                Seed = 7701 + i * 31,
                Profile = profiles[i],
                Mode = MazeGenerationMode.SpineFirst,
                AllowedFeatures = new[] { MazeCellFeature.GravityBlock, MazeCellFeature.Hazard },
            };

            MazeGenerationResult r1 = MazeGenerator.Generate(in req);
            MazeGenerationResult r2 = MazeGenerator.Generate(in req);

            Assert.IsTrue(r1.Success, $"SpineFirst failed for {profiles[i].name}: {r1.FailureReason}");
            Assert.IsTrue(r2.Success);
            Assert.AreEqual(r1.Grid.ToAnnotatedAsciiLines(true), r2.Grid.ToAnnotatedAsciiLines(true),
                $"SpineFirst must be deterministic for seed {req.Seed}.");

            var spineOpts = MazeBlueprintValidationOptions.Default;
            spineOpts.RequireThickWalls = true;
            spineOpts.RequireZeroUntraversedFloor = true;
            spineOpts.RequireSpawnFlushAgainstWall = true;
            spineOpts.RequireAllStarsBeforeExit = false;

            MazeBlueprintReport bp = MazeBlueprintSolver.Solve(r1.Grid, in spineOpts);
            Assert.IsTrue(bp.IsValid, $"{profiles[i].name}: {string.Join("; ", bp.Errors)}");
            Assert.IsTrue(bp.IsExitStopReached);
            Assert.IsTrue(bp.IsExitAtFarEnd, "SpineFirst Exit must be placed in far end-zone.");
            Assert.AreEqual(0, bp.SoftLockedStops.Count);
            Assert.AreEqual(0, bp.ThinWallCellCount, "SpineFirst must have 0 thin 1-tile interior walls.");
            Assert.AreEqual(0, bp.UnmatchedCornerWallCount, "SpineFirst must have 0 unmatched RuleTile top-left corners.");
            Assert.AreEqual(0, bp.UntraversedFloorCells.Count, "SpineFirst must have 0 untraversed dead floor cells.");
            Assert.GreaterOrEqual(bp.SpawnAdjacentWallCount, 1, "SpineFirst Spawn must sit flush against a wall.");
            Assert.LessOrEqual(bp.ReachableStopCount, 48, "SpineFirst must remain readable without spiderweb fragmentation.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  4. Full 20-Level Area 1 Acceptance & Editor Preview Compatibility
    // ─────────────────────────────────────────────────────────────────────

    [Test]
    public void Area1Lab_All20Levels_ValidBlueprintsPrefabsAndValidatorZeroErrors()
    {
        var areaConfig = AssetDatabase.LoadAssetAtPath<MazeAreaConfig>(Area1LabBlueprintCatalog.AreaConfigPath);
        Assert.IsNotNull(areaConfig, $"Missing '{Area1LabBlueprintCatalog.AreaConfigPath}'. Run Bake Area 1 first.");
        Assert.AreEqual(20, areaConfig.targetLevelCount);
        Assert.IsNotNull(areaConfig.blueprints);
        Assert.AreEqual(20, areaConfig.blueprints.Length);

        GameObject handCraftedL1 = AssetDatabase.LoadAssetAtPath<GameObject>(MazeApplyService.ProtectedLevel1LayoutPrefabPath);
        Assert.IsNotNull(handCraftedL1, "Protected hand-crafted Level_001_Layout.prefab must exist.");
        var strictOpts = MazeBlueprintValidationOptions.StrictArea1Standard;

        for (int i = 0; i < 20; i++)
        {
            int num = i + 1;
            MazeLevelBlueprintAsset bp = areaConfig.blueprints[i];
            Assert.IsNotNull(bp, $"Blueprint slot {i} is null.");
            Assert.AreEqual(num, bp.levelNumber);

            string levelDataPath = $"Assets/Data/Levels/Level_{num:D3}.asset";
            var levelData = AssetDatabase.LoadAssetAtPath<LevelData>(levelDataPath);
            Assert.IsNotNull(levelData, $"Missing '{levelDataPath}'.");
            Assert.IsNotNull(levelData.layoutPrefab, $"L{num:D2} layoutPrefab is null.");
            Assert.AreEqual($"Assets/Prefabs/Map/Map Levels/Level_{num:D3}_Layout.prefab",
                AssetDatabase.GetAssetPath(levelData.layoutPrefab));

            // Strict thick-wall / corner-Star / Spawn.prefab / Coin-density checks on all rebuilt levels (L02-L20)
            if (num >= 2)
            {
                MazeGrid grid = bp.ToMazeGrid();
                MazeBlueprintReport report = MazeBlueprintSolver.Solve(grid, in strictOpts);
                Assert.IsTrue(report.IsValid, $"L{num:D2} '{bp.displayName}' strict solver error: {string.Join("; ", report.Errors)}");
                Assert.IsTrue(report.IsExitStopReached, $"L{num:D2} Exit must be a stop cell (Q3).");
                Assert.IsTrue(report.IsExitAtFarEnd, $"L{num:D2} Exit must sit in far top end-zone.");
                Assert.AreEqual(0, report.SoftLockedStops.Count, $"L{num:D2} has soft-locks.");
                Assert.AreEqual(0, report.ThinWallCellCount, $"L{num:D2} has thin 1-tile interior walls.");
                Assert.AreEqual(0, report.UnmatchedCornerWallCount, $"L{num:D2} has unmatched top-left corner RuleTile.");
                Assert.AreEqual(0, report.UntraversedFloorCells.Count, $"L{num:D2} has untraversed dead floor cells.");
                Assert.GreaterOrEqual(report.SpawnAdjacentWallCount, 1, $"L{num:D2} Spawn must be flush against a wall.");
                Assert.AreEqual(3, report.StarCount, $"L{num:D2} must contain 3 Stars.");
                Assert.AreEqual(0, report.NonCornerStarCount, $"L{num:D2} has Stars not in 90-degree corners.");
                Assert.IsTrue(report.CanCollectAllStarsBeforeExit, $"L{num:D2} must allow 3 Stars before touching Exit.");
                Assert.GreaterOrEqual(report.CoinCoverageRatio, 0.35f, $"L{num:D2} coin trail density must be >= 35%.");

                // Verify authentic Spawn.prefab & Exit.prefab instances inside baked prefab
                PlayerSpawnPoint sp = levelData.layoutPrefab.GetComponentInChildren<PlayerSpawnPoint>(true);
                LevelExit ex = levelData.layoutPrefab.GetComponentInChildren<LevelExit>(true);
                Assert.IsNotNull(sp, $"L{num:D2} missing PlayerSpawnPoint.");
                Assert.IsNotNull(ex, $"L{num:D2} missing LevelExit.");
                string spSrc = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(sp.gameObject));
                string exSrc = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(ex.gameObject));
                Assert.AreEqual(MazeGameplayPrefabCatalog.SpawnPath, spSrc, $"L{num:D2} Spawn must be a prefab instance of Spawn.prefab.");
                Assert.AreEqual(MazeGameplayPrefabCatalog.ExitPath, exSrc, $"L{num:D2} Exit must be a prefab instance of Exit.prefab.");

                // Verify zero duplicate overlapping collectibles on the same cell
                Grid lg = levelData.layoutPrefab.GetComponentInChildren<Grid>(true);
                var seenPickupCells = new HashSet<Vector3Int>();
                foreach (Collectible c in levelData.layoutPrefab.GetComponentsInChildren<Collectible>(true))
                {
                    Vector3Int cell = lg.WorldToCell(c.transform.position);
                    Assert.IsTrue(seenPickupCells.Add(cell), $"L{num:D2} has duplicate overlapping collectible at cell {cell} ({c.name}).");
                }
            }
            else
            {
                Assert.AreSame(handCraftedL1, levelData.layoutPrefab, "Level_001.asset must reference user's hand-crafted Level_001_Layout.prefab.");
            }

            List<LevelDataValidator.ValidationCheck> checks = LevelDataValidator.Validate(levelData);
            foreach (LevelDataValidator.ValidationCheck chk in checks)
            {
                Assert.AreNotEqual(LevelDataValidator.CheckResult.Error, chk.Result,
                    $"L{num:D2} LevelDataValidator error [{chk.Label}]: {chk.Message}");
            }
        }
    }

    [Test]
    public void PreviewSession_FeatureGatedBlueprints_L06AndL20_ValidateAndAllowApply()
    {
        MazeDifficultyProfile master = LoadProfile("Master");
        foreach (string bpName in new[] { "Blueprint_L06.asset", "Blueprint_L20.asset" })
        {
            var bp = AssetDatabase.LoadAssetAtPath<MazeLevelBlueprintAsset>($"{Area1LabBlueprintCatalog.AreaFolder}/{bpName}");
            Assert.IsNotNull(bp, $"Missing '{bpName}'.");

            var session = new MazePreviewSession();
            bool loaded = session.LoadFromBlueprintAsset(bp, master, out string err);
            Assert.IsTrue(loaded, err);
            Assert.AreEqual(MazePreviewStatus.Valid, session.Status, $"{bpName} status banner: {session.StatusBannerMessage}");
            Assert.IsTrue(session.CanApply, $"{bpName} must allow Apply when BlueprintReport is valid.");

            MazeMapData mapData = session.CreateValidatedMapData("Area1Test", 1);
            Assert.IsNotNull(mapData);
            Assert.Greater(mapData.solutionMoves, 0);
            UnityEngine.Object.DestroyImmediate(mapData);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  5. Live Physics2D Parity on Representative Baked Area 1 Prefabs
    // ─────────────────────────────────────────────────────────────────────

    [TestCase(2,  "L02 Corner Catch (Thick-Wall Rooms)",         false)]
    [TestCase(5,  "L05 Anchor Drop (GravityBlock)",              false)]
    [TestCase(8,  "L08 Ram Corridor (CrackedBlock >= 5)",        true)]
    [TestCase(13, "L13 Ricochet Ram (G + Wedge / + Cracked K)",  true)]
    [TestCase(20, "L20 Lab Core Siege (G + / + \\ + K + B)",     true)]
    public void PhysicsParity_BakedArea1Prefab_PlayerMatchesSolvedMovesAndBreaksCrackedBlocks(
        int levelNum, string _, bool expectCrackedSmash)
    {
        var bp = AssetDatabase.LoadAssetAtPath<MazeLevelBlueprintAsset>(
            $"{Area1LabBlueprintCatalog.AreaFolder}/Blueprint_L{levelNum:D2}.asset");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            $"Assets/Prefabs/Map/Map Levels/Level_{levelNum:D3}_Layout.prefab");
        Assert.IsNotNull(bp, $"Missing Blueprint_L{levelNum:D2}.asset");
        Assert.IsNotNull(prefab, $"Missing Level_{levelNum:D3}_Layout.prefab");

        MazeGrid grid = bp.ToMazeGrid();
        MazeBlueprintReport report = MazeBlueprintSolver.Solve(grid, true, true, true);
        Assert.IsTrue(report.IsValid, string.Join("; ", report.Errors));

        GameObject root = UnityEngine.Object.Instantiate(prefab, ArenaOrigin, Quaternion.identity);
        spawned.Add(root);

        var spawnPoint = root.GetComponentInChildren<PlayerSpawnPoint>(true);
        Assert.IsNotNull(spawnPoint, "Baked prefab missing PlayerSpawnPoint.");

        Tilemap wallTilemap = FindWallTilemap(root);
        Assert.IsNotNull(wallTilemap, "Baked prefab missing WallTilemap.");
        var tmCollider = wallTilemap.GetComponent<TilemapCollider2D>();
        if (tmCollider != null) tmCollider.ProcessTilemapChanges();
        var composite = wallTilemap.GetComponent<CompositeCollider2D>();
        if (composite != null) composite.GenerateGeometry();
        Physics2D.SyncTransforms();

        Vector3 spawnWorld = spawnPoint.Position;
        Vector3Int spawnTileCell = wallTilemap.WorldToCell(spawnWorld);
        Vector2Int gridOrigin = new Vector2Int(spawnTileCell.x, spawnTileCell.y) - grid.Spawn.Value;

        PlayerMovement player = CreateAuthenticPlayer(spawnWorld);

        IReadOnlyList<MazeDir> dirs = report.SolutionDirections;
        IReadOnlyList<Vector2Int> stops = report.SolutionStops;
        Assert.Greater(dirs.Count, 0);

        for (int step = 0; step < dirs.Count; step++)
        {
            MazeDir dir = dirs[step];
            Vector2Int expectedStop = stops[step + 1];

            player.QueueDirection(MazeDirectionUtil.ToWorldVector(dir));
            RunUntilStopped(player, levelNum, step);

            Vector3Int actualTileCell = wallTilemap.WorldToCell(player.transform.position);
            Vector2Int actualGridCell = new Vector2Int(actualTileCell.x, actualTileCell.y) - gridOrigin;

            Assert.AreEqual(expectedStop, actualGridCell,
                $"L{levelNum:D2} Physics2D mismatch at move #{step + 1} ({dir}): expected {expectedStop}, actual {actualGridCell} (world={player.transform.position}).");
        }

        if (expectCrackedSmash)
        {
            CrackedBlock[] blocks = root.GetComponentsInChildren<CrackedBlock>(true);
            Assert.Greater(blocks.Length, 0, $"L{levelNum:D2} expected CrackedBlock instances in prefab.");
            bool anyBroken = false;
            for (int b = 0; b < blocks.Length; b++)
            {
                if (blocks[b].IsBroken)
                {
                    anyBroken = true;
                    break;
                }
            }
            Assert.IsTrue(anyBroken, $"L{levelNum:D2} shortest path did not trigger CrackedBlock break, testing 3-Star path or checking collider state...");
        }
    }

    private static Tilemap FindWallTilemap(GameObject root)
    {
        Tilemap[] maps = root.GetComponentsInChildren<Tilemap>(true);
        for (int i = 0; i < maps.Length; i++)
        {
            if (maps[i].gameObject.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0)
                return maps[i];
        }
        return maps.Length > 0 ? maps[0] : null;
    }

    private PlayerMovement CreateAuthenticPlayer(Vector3 startWorldPos)
    {
        var go = new GameObject("Area1ParityPlayer");
        spawned.Add(go);
        go.transform.position = startWorldPos;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        var col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.90f, 0.90f);

        var pm = go.AddComponent<PlayerMovement>();
        var so = new SerializedObject(pm);
        so.FindProperty("moveSpeed").floatValue = 30f;
        so.FindProperty("wallLayers").intValue = LayerMask.GetMask("Wall");
        so.FindProperty("turnClearance").floatValue = 0.35f;
        so.FindProperty("moveWithHeldDirection").boolValue = false;
        so.FindProperty("bufferTurnsUntilStop").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        pm.EnsureInitialized();
        pm.TeleportTo(startWorldPos);
        Physics2D.SyncTransforms();
        return pm;
    }

    private static void RunUntilStopped(PlayerMovement pm, int levelNum, int stepIndex, int maxTicks = 300)
    {
        for (int t = 0; t < maxTicks; t++)
        {
            pm.SimulateStep(Dt);
            Physics2D.Simulate(Dt);
            Physics2D.SyncTransforms();
            if (!pm.IsMoving && !pm.HasPendingDirection)
                return;
        }
        Assert.Fail($"L{levelNum:D2} move #{stepIndex + 1}: PlayerMovement failed to stop within {maxTicks} ticks (pos={pm.transform.position}, dir={pm.CurrentDirection}).");
    }
}
