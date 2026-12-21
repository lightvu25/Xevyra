using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Curated, strictly verified 6-room thick-wall (<c>&gt;= 2</c>-tile interior walls) 17x29
/// Maze Runner room template catalog covering every portal transition in <see cref="MazeRunnerService"/>:
///   - Level_01: Up -&gt; Up (Classic Spacious Zigzag)
///   - Level_02: Up -&gt; Up (Stepped Chamber &amp; Sprint Lanes)
///   - Level_03: Up -&gt; Right
///   - Level_04: Up -&gt; Left
///   - Level_05: Right -&gt; Up
///   - Level_06: Left -&gt; Up
/// </summary>
public static class RunnerRoomBlueprintCatalog
{
    public const string RunnerLevelsFolder = "Assets/Prefabs/Map/Runner Levels";

    public struct RunnerRoomSpec
    {
        public int RoomIndex;
        public string PrefabFileName;
        public string DisplayName;
        public CardinalDirection EntryDirection;
        public CardinalDirection ExitDirection;
        public float Weight;
        public int MinRoomIndex;
        public string[] Rows;
    }

    public static readonly RunnerRoomSpec[] Specs =
    {
        new RunnerRoomSpec
        {
            RoomIndex = 1,
            PrefabFileName = "Level_01.prefab",
            DisplayName = "Thick-Wall Zigzag Ascent (Up -> Up)",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.2f,
            MinRoomIndex = 1,
            Rows = new[]
            {
                "#################",
                "##############E##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "#..............##",
                "#..............##",
                "#.###############",
                "#.###############",
                "#...............#",
                "#...............#",
                "###############.#",
                "###############.#",
                "##..............#",
                "##..............#",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##S............##",
                "#################",
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 2,
            PrefabFileName = "Level_02.prefab",
            DisplayName = "Stepped Sprint Chambers (Up -> Up)",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.2f,
            MinRoomIndex = 1,
            Rows = new[]
            {
                "#################",
                "#############E###",
                "##............###",
                "##............###",
                "##.##############",
                "##.##############",
                "##..............#",
                "##..............#",
                "###############.#",
                "###############.#",
                "##.......######.#",
                "##..............#",
                "##.##############",
                "##.##############",
                "##.######.......#",
                "##..............#",
                "###############.#",
                "###############.#",
                "#...............#",
                "#...............#",
                "#.###############",
                "#.###############",
                "#.#######.......#",
                "#...............#",
                "###############.#",
                "###############.#",
                "##.......######.#",
                "##..S...........#",
                "#################",
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 3,
            PrefabFileName = "Level_03.prefab",
            DisplayName = "Right Conduit Shift (Up -> Right)",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Right,
            Weight = 1.0f,
            MinRoomIndex = 1,
            Rows = new[]
            {
                "#################",
                "#################",
                "##............###",
                "##.............E#",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.......#####.##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.#####.......##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##..S..........##",
                "#################",
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 4,
            PrefabFileName = "Level_04.prefab",
            DisplayName = "Left Conduit Shift (Up -> Left)",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Left,
            Weight = 1.0f,
            MinRoomIndex = 1,
            Rows = new[]
            {
                "#################",
                "#################",
                "###............##",
                "#E.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.#####.......##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.......#####.##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##..........S..##",
                "#################",
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 5,
            PrefabFileName = "Level_05.prefab",
            DisplayName = "West Airlock Climb (Right -> Up)",
            EntryDirection = CardinalDirection.Right,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.0f,
            MinRoomIndex = 2,
            Rows = new[]
            {
                "#################",
                "#############E###",
                "##............###",
                "##............###",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.#####.......##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "#S.............##",
                "###............##",
                "#################",
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 6,
            PrefabFileName = "Level_06.prefab",
            DisplayName = "East Airlock Climb (Left -> Up)",
            EntryDirection = CardinalDirection.Left,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.0f,
            MinRoomIndex = 2,
            Rows = new[]
            {
                "#################",
                "###E#############",
                "###............##",
                "###............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.......#####.##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............##",
                "##.............##",
                "##############.##",
                "##############.##",
                "##.............##",
                "##.............##",
                "##.##############",
                "##.##############",
                "##.............S#",
                "##............###",
                "#################",
            },
        },
    };

    public static string GetPrefabPath(RunnerRoomSpec spec) => $"{RunnerLevelsFolder}/{spec.PrefabFileName}";

    [MenuItem("Tools/Xevyra/Runner/Bake 6 Thick-Wall Runner Rooms")]
    public static void BakeMenuCommand()
    {
        if (BakeCuratedRunnerRooms(out string report))
            Debug.Log(report);
        else
            Debug.LogError(report);
    }

    public static bool AreAllCuratedRoomsPresent()
    {
        for (int i = 0; i < Specs.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GetPrefabPath(Specs[i]));
            if (prefab == null) return false;
            RunnerRoomController ctrl = prefab.GetComponent<RunnerRoomController>();
            if (ctrl == null || ctrl.StartNode == null || ctrl.GoalNode == null) return false;
        }
        return true;
    }

    public static bool BakeCuratedRunnerRooms(out string report)
    {
        var sb = new StringBuilder(1024);

        var runnerOpts = new MazeBlueprintValidationOptions
        {
            RequireExitOnStopCell = true,
            RequireExitAtFarEnd = false,
            RequireAllStarsBeforeExit = false,
            AllowTopRimExit = false,
            RequireThickWalls = true,
            RequireZeroUntraversedFloor = true,
            RequireSpawnFlushAgainstWall = true,
            RequireStarsInCorners = false,
            MinCoinCoverageRatio = 0f,
            RequireNoStopOnTimedOrCollapsing = true,
        };

        var grids = new MazeGrid[Specs.Length];
        for (int i = 0; i < Specs.Length; i++)
        {
            RunnerRoomSpec spec = Specs[i];
            MazeGrid grid = MazeGrid.FromAnnotatedAsciiLines(spec.Rows);
            if (grid.Width != 17 || grid.Height != 29)
            {
                report = $"[RunnerRoomBlueprintCatalog] Aborted: {spec.PrefabFileName} is {grid.Width}x{grid.Height}, expected 17x29.";
                return false;
            }

            MazeBlueprintReport bp = MazeBlueprintSolver.Solve(grid, in runnerOpts);
            if (!bp.IsValid)
            {
                report = $"[RunnerRoomBlueprintCatalog] Aborted: {spec.PrefabFileName} failed validation: {string.Join("; ", bp.Errors)}";
                return false;
            }

            grids[i] = grid;
        }

        GameObject shellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RunnerAssetBootstrap.RoomShellPrefabPath);
        if (shellPrefab == null)
        {
            RunnerAssetBootstrap.EnsureRoomShellOnly(forceRebuild: true);
            shellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RunnerAssetBootstrap.RoomShellPrefabPath);
        }

        TileBase wallTile = MazeApplyService.LoadDefaultWallTile();
        TileBase bgTile = MazeApplyService.LoadDefaultBackgroundTile();
        if (shellPrefab == null || wallTile == null || bgTile == null)
        {
            report = "[RunnerRoomBlueprintCatalog] Aborted: missing RunnerRoomShell_Template, Wall Palette.asset, or Background Palette.asset.";
            return false;
        }

        var openStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (openStage != null && openStage.assetPath != null
            && openStage.assetPath.StartsWith(RunnerLevelsFolder, StringComparison.OrdinalIgnoreCase))
        {
            StageUtility.GoToMainStage();
        }

        MazeApplyService.EnsureFolderRecursive(RunnerLevelsFolder);

        sb.AppendLine($"[RunnerRoomBlueprintCatalog] Baked {Specs.Length}/{Specs.Length} Thick-Wall 17x29 Runner Rooms cleanly:");
        for (int i = 0; i < Specs.Length; i++)
        {
            RunnerRoomSpec spec = Specs[i];
            MazeGrid grid = grids[i];
            string outPath = GetPrefabPath(spec);

            GameObject tempRoot = PrefabUtility.LoadPrefabContents(RunnerAssetBootstrap.RoomShellPrefabPath);
            try
            {
                if (tempRoot == null)
                {
                    report = $"[RunnerRoomBlueprintCatalog] Failed to load shell prefab at '{RunnerAssetBootstrap.RoomShellPrefabPath}'.";
                    return false;
                }

                tempRoot.name = System.IO.Path.GetFileNameWithoutExtension(spec.PrefabFileName);
                tempRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                tempRoot.transform.localScale = Vector3.one;

                RunnerRoomController ctrl = tempRoot.GetComponent<RunnerRoomController>();
                ctrl.StampProceduralGrid(grid, wallTile, bgTile, spec.EntryDirection, spec.ExitDirection);
                ctrl.DisableStoryExitInsideRunner();
                MazeApplyService.RefreshTilemapPhysics(ctrl.WallTilemap);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, outPath, out bool ok);
                if (!ok || saved == null)
                {
                    report = $"[RunnerRoomBlueprintCatalog] SaveAsPrefabAsset failed for '{outPath}'.";
                    return false;
                }

                sb.AppendLine($"  {spec.PrefabFileName} | {spec.EntryDirection}->{spec.ExitDirection} | {grid.Width}x{grid.Height} | S={grid.Spawn} E={grid.Exit} | floor={grid.CountFloorCells()}");
            }
            finally
            {
                if (tempRoot != null)
                    PrefabUtility.UnloadPrefabContents(tempRoot);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        report = sb.ToString();
        return true;
    }
}
