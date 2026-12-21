using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Curated, strictly verified 20-level Area 1 (Lab) campaign catalog following the user's
/// <c>Level_001_Layout.prefab</c> thick-wall open-chamber standard:
/// &gt;= 2-tile interior walls (0 thin-wall RuleTile glitches), 0 untraversed dead floor cells,
/// <c>Spawn.prefab</c> flush against walls, 3 corner-only Stars, 35-50% Coin breadcrumb trails,
/// and Top-Rim <c>Exit.prefab</c> doorways.
/// </summary>
public static class Area1LabBlueprintCatalog
{
    public const string AreaFolder = "Assets/Data/MazeGen/Area1_Lab";
    public const string AreaConfigPath = AreaFolder + "/Area_01_Lab.asset";

    public struct BlueprintSpec
    {
        public int LevelNumber;
        public string LevelId;
        public string DisplayName;
        public LevelDifficulty Difficulty;
        public MazePacingBeat PacingBeat;
        public bool PreserveHandCraftedPrefab;
        public string DesignNotes;
        public string[] AnnotatedRows;
    }

    public static readonly BlueprintSpec[] Specs =
    {
        new BlueprintSpec
        {
            LevelNumber = 1,
            LevelId = "Level_001",
            DisplayName = "First Calibration",
            Difficulty = LevelDifficulty.Tutorial,
            PacingBeat = MazePacingBeat.Tutorial,
            PreserveHandCraftedPrefab = true,
            DesignNotes = "User hand-crafted gold standard (Level_001_Layout.prefab — preserved untouched): thick >=2-tile walls, open rooms, Spawn.prefab flush against bottom wall, 3 corner Stars, rich Coin trails, Top-Rim Exit.",
            AnnotatedRows = new[]
            {
                "########E###",
                "########.###",
                "########c###",
                "###.c...*###",
                "#...########",
                "#c.c########",
                "#c.c########",
                "##*.c..c.*##",
                "#########c##",
                "#########c##",
                "#c...c###c##",
                "#c...c.c.c##",
                "#c...#######",
                "#c.Sc#######",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 2,
            LevelId = "Level_002",
            DisplayName = "Corner Catch",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Easy,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Thick-wall open chambers with alternating entry/exit corridors, 3 corner Stars, and dense Coin leading lines.",
            AnnotatedRows = new[]
            {
                "#########E##",
                "#########.##",
                "#########.##",
                "#########.##",
                "#*...c###.##",
                "#.....ccc*##",
                "#c##########",
                "#c##########",
                "#c####c...c#",
                "#ccccc.....#",
                "##########c#",
                "##########c#",
                "#c...c####c#",
                "#cS...cccc*#",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 3,
            LevelId = "Level_003",
            DisplayName = "Hazard Line",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Introduces static Hazards (X) guarding tight room overshoot edges across spacious thick-wall chambers.",
            AnnotatedRows = new[]
            {
                "###E########",
                "###c########",
                "###c########",
                "###c######X#",
                "###........#",
                "###*......*#",
                "#########c##",
                "#########c##",
                "#cc.c.c.c.##",
                "#c.c.c.c..X#",
                "#c##########",
                "#c##########",
                "#c####c.c.c#",
                "#*cccc.c.Sc#",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 4,
            LevelId = "Level_004",
            DisplayName = "Clean Runway",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Rest,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "High-speed breather runway with wide 2-tall rooms, sweeping Coin trails, and 3 corner Stars.",
            AnnotatedRows = new[]
            {
                "#####E######",
                "#####c######",
                "#####c######",
                "#####c######",
                "##c...######",
                "##....ccc*##",
                "##c#########",
                "##c#########",
                "##........c#",
                "##*c.c.c...#",
                "##########c#",
                "##########c#",
                "#cc.c.c.c.c#",
                "#cSc.c.c.c*#",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 5,
            LevelId = "Level_005",
            DisplayName = "Anchor Drop",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Introduces essential GravityBlock (G) mid-chamber anchor to launch cleanly up the central Lab shaft.",
            AnnotatedRows = new[]
            {
                "########E#####",
                "########c#####",
                "########c#####",
                "########....c#",
                "########c....#",
                "############c#",
                "############c#",
                "#c...c######c#",
                "#.....cccccc*#",
                "#c############",
                "#c############",
                "#c##c.....c###",
                "#*cc......c###",
                "#######c######",
                "#######c######",
                "#cc.c..G....c#",
                "#cSc.c.c.c.c*#",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 6,
            LevelId = "Level_006",
            DisplayName = "Split Relay",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Hard,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Wave 1 mini-peak uniting an essential GravityBlock hub, lateral Hazard traps, and split Star chambers.",
            AnnotatedRows = new[]
            {
                "#########E####",
                "#########c####",
                "#########c####",
                "#*..c####.c###",
                "#....cccc.c###",
                "#c############",
                "#c############",
                "#c###c......X#",
                "#cccc......*##",
                "######c#######",
                "######c#######",
                "#c....G....c##",
                "#c.c........X#",
                "#c############",
                "#c############",
                "#c######c.c.c#",
                "#*cccccc.c.Sc#",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 7,
            LevelId = "Level_007",
            DisplayName = "Kinetic Breather",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Rest,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Safe KineticRam breather where a straight 5+ tile corridor shatters CrackedBlock (K) on the main spine.",
            AnnotatedRows = new[]
            {
                "######E#####",
                "######c#####",
                "######c#####",
                "######c#####",
                "#c.....#####",
                "#c....*#####",
                "###c########",
                "###c########",
                "#c..##c...c#",
                "#*..cc....c#",
                "########c###",
                "########c###",
                "#cc.c###c.c#",
                "#S.c.ccK.c*#",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 8,
            LevelId = "Level_008",
            DisplayName = "Ram Corridor",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Teaches bouncing off CrackedBlock (K) at short range before backing into the left alcove for a 5+ tile smash.",
            AnnotatedRows = new[]
            {
                "#########E####",
                "#########c####",
                "#########c####",
                "#####c....####",
                "#####....c####",
                "#####c########",
                "#####c########",
                "##*...##c...c#",
                "##c...cc.....#",
                "############c#",
                "############c#",
                "#cc.c..Kc....#",
                "#*.c.cc##c.cc#",
                "####c#########",
                "####c#########",
                "####c.c.c.c.c#",
                "####ccSc.c.c*#",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 9,
            LevelId = "Level_009",
            DisplayName = "Dual Impact",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Vertical KineticRam puzzle: anchor on GravityBlock (G) and shoot straight up 5+ tiles through K.",
            AnnotatedRows = new[]
            {
                "########E#####",
                "########c#####",
                "##*......#####",
                "##......c#####",
                "##c###########",
                "##c###########",
                "#c.cc.......c#",
                "#cc##c..c.c.*#",
                "######c#######",
                "######K#######",
                "######c#######",
                "######c#######",
                "######c#######",
                "######c#######",
                "######c#######",
                "#cc.c.G.c.c.c#",
                "#cSc.c.c.c.c*#",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 10,
            LevelId = "Level_010",
            DisplayName = "Vault Breaker",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Hard,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Wave 2 mid-peak combining GravityBlock anchor, CrackedBlock vault breach, and tight Hazard edges.",
            AnnotatedRows = new[]
            {
                "#####E#########",
                "#####c#########",
                "#####c#########",
                "#####c###X#####",
                "#####c###....*#",
                "#####cccc....c#",
                "##########c####",
                "##########c####",
                "#*.....c##...c#",
                "#c......Kc...c#",
                "#######c#######",
                "#######c#######",
                "#######c#######",
                "####c..G..c####",
                "####.......X###",
                "####c##########",
                "####c##########",
                "#cc.c####cc.cc#",
                "#*.c.ccccc.cSc#",
                "###############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 11,
            LevelId = "Level_011",
            DisplayName = "Prism Intro",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Rest,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Clean DeflectionWedge (/ and \\\\) intro turning smoothly between thick-wall chambers.",
            AnnotatedRows = new[]
            {
                "######E#####",
                "######c#####",
                "######c#####",
                "######c#####",
                "#c.....ccc\\#",
                "#*....c###c#",
                "##########c#",
                "##########c#",
                "#/ccccc....#",
                "#c#####c..*#",
                "#c##########",
                "#c##########",
                "#....c######",
                "#cS..*######",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 12,
            LevelId = "Level_012",
            DisplayName = "Bank Shot",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Chained wedges exercising 90-degree deflection AND blunt-face wall stops on the same backslash wedge.",
            AnnotatedRows = new[]
            {
                "##########E###",
                "##########.###",
                "##########c###",
                "#####*.....###",
                "#####c....c###",
                "#########c####",
                "#########c####",
                "#c....cc\\.ccc#",
                "#*...c##c###c#",
                "########c###c#",
                "########c###c#",
                "#/cccccc.....#",
                "#c######c...c#",
                "#c############",
                "#c############",
                "#....c########",
                "#cS..*########",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 13,
            LevelId = "Level_013",
            DisplayName = "Ricochet Ram",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Hard,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Signature Xevyra bank-shot: anchor on G, bank off '/' preserving >= 5 KineticRam tiles, and smash K.",
            AnnotatedRows = new[]
            {
                "###########E####",
                "###########c####",
                "###########c####",
                "###########c####",
                "######X####c####",
                "#*.....####c####",
                "#c.....ccccc####",
                "#####c##########",
                "#####c##########",
                "#####c########X#",
                "#c....###c.....#",
                "#c....ccc.....c#",
                "#########c######",
                "#########c######",
                "#########c######",
                "###/ccKcc.....c#",
                "###c#####c....*#",
                "###c############",
                "###c############",
                "#c.G.c###c....*#",
                "#c.c.ccccc...Sc#",
                "################"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 14,
            LevelId = "Level_014",
            DisplayName = "Glass Step",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Rest,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Relaxed BrittleFloor (B) introduction across bright thick-wall chambers with generous Coin trails.",
            AnnotatedRows = new[]
            {
                "########E###",
                "########c###",
                "########c###",
                "########c###",
                "#c.......###",
                "#c......*###",
                "####c#######",
                "####c#######",
                "#c...##c..c#",
                "#*.c.Bcc..c#",
                "#########c##",
                "#########c##",
                "#cc.c.c##.c#",
                "#cSc.c.Bcc*#",
                "############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 15,
            LevelId = "Level_015",
            DisplayName = "Fragile Spine",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "GravityBlock anchor steadies entry across BrittleFloor bridges guarded by edge Hazards.",
            AnnotatedRows = new[]
            {
                "########E#####",
                "########c#####",
                "#X######c#####",
                "#........#####",
                "#*......c#####",
                "##c###########",
                "##c###########",
                "#c.cc...c##c*#",
                "#cc##c...Bc.c#",
                "######c#######",
                "######B#######",
                "#cc.c...c...X#",
                "#c.c..Gc.c.c##",
                "#####c########",
                "#####c########",
                "#cc.c.##c.c.c#",
                "#*.c.ccc.c.Sc#",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 16,
            LevelId = "Level_016",
            DisplayName = "Double Deflect",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Opposing '/' and '\\\\' wedges threading Hazard-guarded thick-wall chambers on a 15x20 layout.",
            AnnotatedRows = new[]
            {
                "##########E####",
                "##########c####",
                "##########c####",
                "#*....X###c####",
                "#c.....cccc####",
                "#####c#########",
                "#####c#########",
                "#####c#########",
                "#c....cc\\######",
                "#*...c##c######",
                "########c######",
                "########c######",
                "########c####X#",
                "#/cccccc......#",
                "#c######c....c#",
                "#c#############",
                "#c#############",
                "#.....c########",
                "#cS...*########",
                "###############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 17,
            LevelId = "Level_017",
            DisplayName = "Anchor Gauntlet",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Hard,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Central GravityBlock hub feeding opposing DeflectionWedges and deep corner-Star chambers.",
            AnnotatedRows = new[]
            {
                "###########E###",
                "###########.###",
                "######X####.###",
                "#*.....####.###",
                "#c.....c....###",
                "####c##########",
                "####c##########",
                "####c##########",
                "#c...cc\\#######",
                "#c..c##c#######",
                "#######c#######",
                "#######c#######",
                "#######c#####X#",
                "#/cccc.G..cc..#",
                "#c####c..c##c*#",
                "#c#############",
                "#c#############",
                "#ccccccc.....c#",
                "########*...Sc#",
                "###############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 18,
            LevelId = "Level_018",
            DisplayName = "Calibration Flow",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Rest,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Deep Rest calibration flow launching through '/' directly into a KineticRam CrackedBlock shatter.",
            AnnotatedRows = new[]
            {
                "#########E####",
                "#########c####",
                "#####c....####",
                "#####....c####",
                "#####c########",
                "#####c########",
                "#*....##c...c#",
                "#c....cc.....#",
                "############c#",
                "############c#",
                "############c#",
                "#/cccKccc....#",
                "#c######cc.c*#",
                "#c############",
                "#c############",
                "#.c.c.c.c.c.c#",
                "#cSc.c.c.c.c*#",
                "##############"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 19,
            LevelId = "Level_019",
            DisplayName = "Overdrive Lab",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Hard,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Penultimate gauntlet combining GravityBlock, both wedge orientations, KineticRam K, and edge Hazards.",
            AnnotatedRows = new[]
            {
                "###########E####",
                "###########c####",
                "###########c####",
                "###########c####",
                "###########c####",
                "#*..c######...c#",
                "#....ccKccc...c#",
                "#c##############",
                "#c##############",
                "#c##############",
                "#...cc\\#########",
                "#c..##c#########",
                "###X##c#########",
                "######c#########",
                "######c#####X###",
                "#/ccc.G..c##..c#",
                "#c###c....cc..*#",
                "#c##############",
                "#c##############",
                "#......c########",
                "#cSc...*########",
                "################"
            },
        },
        new BlueprintSpec
        {
            LevelNumber = 20,
            LevelId = "Level_020",
            DisplayName = "Lab Core Siege",
            Difficulty = LevelDifficulty.Expert,
            PacingBeat = MazePacingBeat.Boss,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Area 1 Lab Boss: synthesizes GravityBlock, '/' and '\\\\' wedges, KineticRam CrackedBlock, BrittleFloor, and Hazards across thick-wall vaults.",
            AnnotatedRows = new[]
            {
                "##########E#####",
                "##########c#####",
                "##########c#####",
                "##########c#####",
                "####X#####c#####",
                "#*...#####....c#",
                "#....ccKcc....c#",
                "#c##############",
                "#c##############",
                "#c##############",
                "#...Bcc\\########",
                "#c..###c########",
                "###X###c########",
                "#######c########",
                "#######c########",
                "#/ccc..G......c#",
                "#c###c....B...*#",
                "#c##############",
                "#c##############",
                "#cccccccc.c...c#",
                "########*c.c.Sc#",
                "################"
            },
        }
    };

    /// <summary>
    /// Pre-validates Levels 2-20 against <see cref="MazeBlueprintValidationOptions.StrictArea1Standard"/>,
    /// preserves the user's hand-crafted <c>Level_001_Layout.prefab</c> untouched, bakes
    /// <c>Level_002_Layout.prefab..Level_020_Layout.prefab</c> with <c>Spawn.prefab</c> &amp; <c>Exit.prefab</c>,
    /// updates <c>Area_01_Lab.asset</c> and <c>Level_002..Level_020.asset</c>, and gates all 20 via
    /// <see cref="LevelDataValidator"/>.
    /// </summary>
    [MenuItem("Tools/Xevyra/Maze/Bake Area 1 Lab Levels (2-20)")]
    public static void BakeArea1LabLevelsMenu()
    {
        bool ok = BakeArea1LabLevels(out string report);
        if (ok)
            Debug.Log(report);
        else
            Debug.LogError(report);
    }

    public static bool BakeArea1LabLevels(out string report)
    {
        var sb = new StringBuilder();
        var strictOpts = MazeBlueprintValidationOptions.StrictArea1Standard;

        // Phase A: Pre-validate all rebuilt blueprints (L02-L20) strictly before touching any asset.
        for (int i = 0; i < Specs.Length; i++)
        {
            BlueprintSpec spec = Specs[i];
            if (spec.PreserveHandCraftedPrefab)
                continue;

            MazeGrid grid = MazeGrid.FromAnnotatedAsciiLines(spec.AnnotatedRows);
            MazeBlueprintReport bpReport = MazeBlueprintSolver.Solve(grid, in strictOpts);
            if (!bpReport.IsValid)
            {
                report = $"[Area1LabBlueprintCatalog] Aborted before baking: L{spec.LevelNumber:D2} '{spec.DisplayName}' failed strict validation: {string.Join("; ", bpReport.Errors)}";
                return false;
            }
        }

        GameObject templatePrefab = MazeApplyService.LoadDefaultTemplatePrefab();
        if (templatePrefab == null)
        {
            report = $"[Area1LabBlueprintCatalog] Aborted: missing default template prefab at '{MazeApplyService.DefaultTemplatePrefabPath}'.";
            return false;
        }

        MazeGameplayPrefabCatalog catalog = MazeGameplayPrefabCatalog.LoadDefault();
        if (catalog.SpawnPrefab == null || catalog.ExitPrefab == null
            || catalog.StarPrefab == null || catalog.CoinPrefab == null || catalog.HazardPrefab == null
            || catalog.GravityBlockPrefab == null || catalog.CrackedPrefab == null
            || catalog.WedgePrefab == null || catalog.BrittlePrefab == null)
        {
            report = "[Area1LabBlueprintCatalog] Aborted: one or more required gameplay prefabs (including Spawn.prefab / Exit.prefab) could not be loaded by MazeGameplayPrefabCatalog.";
            return false;
        }

        // Close any open Prefab Mode stage for target baked prefabs so Auto-Save cannot overwrite newly baked assets.
        var openStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
        if (openStage != null && openStage.assetPath != null
            && openStage.assetPath.StartsWith("Assets/Prefabs/Map/Map Levels/Level_", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(openStage.assetPath, MazeApplyService.ProtectedLevel1LayoutPrefabPath, StringComparison.OrdinalIgnoreCase))
        {
            UnityEditor.SceneManagement.StageUtility.GoToMainStage();
        }

        MazeApplyService.EnsureFolderRecursive(AreaFolder);

        var blueprintAssets = new MazeLevelBlueprintAsset[Specs.Length];
        var cadence = new LevelDifficulty[Specs.Length];
        var bakedSummaries = new List<string>(Specs.Length);
        int validatorErrors = 0;

        for (int i = 0; i < Specs.Length; i++)
        {
            BlueprintSpec spec = Specs[i];
            string bpPath = $"{AreaFolder}/Blueprint_L{spec.LevelNumber:D2}.asset";
            MazeLevelBlueprintAsset bpAsset = AssetDatabase.LoadAssetAtPath<MazeLevelBlueprintAsset>(bpPath);
            bool createBp = bpAsset == null;
            if (createBp)
                bpAsset = ScriptableObject.CreateInstance<MazeLevelBlueprintAsset>();

            bpAsset.levelNumber = spec.LevelNumber;
            bpAsset.levelId = spec.LevelId;
            bpAsset.displayName = spec.DisplayName;
            bpAsset.worldNumber = 1;
            bpAsset.difficulty = spec.Difficulty;
            bpAsset.pacingBeat = spec.PacingBeat;
            bpAsset.annotatedRows = (string[])spec.AnnotatedRows.Clone();
            bpAsset.designNotes = spec.DesignNotes;

            if (createBp)
                AssetDatabase.CreateAsset(bpAsset, bpPath);
            else
                EditorUtility.SetDirty(bpAsset);

            blueprintAssets[i] = bpAsset;
            cadence[i] = spec.Difficulty;

            if (spec.PreserveHandCraftedPrefab)
            {
                bakedSummaries.Add($"{spec.LevelId} '{spec.DisplayName}' [{spec.Difficulty}] PRESERVED hand-crafted Level_001_Layout.prefab untouched");
                continue;
            }

            string prefabPath = $"Assets/Prefabs/Map/Map Levels/Level_{spec.LevelNumber:D3}_Layout.prefab";
            string levelDataPath = $"Assets/Data/Levels/Level_{spec.LevelNumber:D3}.asset";
            string mapDataPath = $"{AreaFolder}/MapData_L{spec.LevelNumber:D2}.asset";

            if (!MazeApplyService.BakeBlueprintToLevelAssets(
                bpAsset,
                templatePrefab,
                prefabPath,
                levelDataPath,
                mapDataPath,
                in catalog,
                in strictOpts,
                out string summary))
            {
                report = $"[Area1LabBlueprintCatalog] Bake failed at L{spec.LevelNumber:D2}: {summary}";
                return false;
            }

            bakedSummaries.Add(summary);
        }

        MazeAreaConfig areaConfig = AssetDatabase.LoadAssetAtPath<MazeAreaConfig>(AreaConfigPath);
        bool createArea = areaConfig == null;
        if (createArea)
            areaConfig = ScriptableObject.CreateInstance<MazeAreaConfig>();

        areaConfig.worldNumber = 1;
        areaConfig.areaName = "Lab";
        areaConfig.themeDescription = "Station Calibration Sector (Levels 1-20): thick-wall open chambers with Spawn.prefab flush against walls, 3 corner Stars, rich Coin trails, Top-Rim Exit doorways, and progressive Xevyra mechanics.";
        areaConfig.targetLevelCount = 20;
        areaConfig.sawtoothCadence = cadence;
        areaConfig.allowedFeatures = new[]
        {
            MazeCellFeature.Star,
            MazeCellFeature.Coin,
            MazeCellFeature.Hazard,
            MazeCellFeature.GravityBlock,
            MazeCellFeature.CrackedBlock,
            MazeCellFeature.WedgeSlash,
            MazeCellFeature.WedgeBackslash,
            MazeCellFeature.BrittleFloor,
        };
        areaConfig.blueprints = blueprintAssets;

        if (createArea)
            AssetDatabase.CreateAsset(areaConfig, AreaConfigPath);
        else
            EditorUtility.SetDirty(areaConfig);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine($"[Area1LabBlueprintCatalog] Preserved L01 + Baked 19/19 Area 1 (Lab) levels (L02-L20) cleanly:");
        for (int i = 0; i < Specs.Length; i++)
        {
            BlueprintSpec spec = Specs[i];
            string levelDataPath = $"Assets/Data/Levels/Level_{spec.LevelNumber:D3}.asset";
            LevelData levelData = AssetDatabase.LoadAssetAtPath<LevelData>(levelDataPath);
            List<LevelDataValidator.ValidationCheck> checks = LevelDataValidator.Validate(levelData);
            var errMessages = new List<string>();
            for (int c = 0; c < checks.Count; c++)
            {
                if (checks[c].Result == LevelDataValidator.CheckResult.Error)
                    errMessages.Add($"{checks[c].Label}: {checks[c].Message}");
            }

            validatorErrors += errMessages.Count;
            string valTag = errMessages.Count == 0
                ? "Validator=OK"
                : $"Validator=ERR({string.Join(" | ", errMessages)})";
            sb.AppendLine($"  L{spec.LevelNumber:D2} | {bakedSummaries[i]} | {valTag}");
        }

        report = sb.ToString();
        return validatorErrors == 0;
    }
}
