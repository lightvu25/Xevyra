using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Curated, strictly verified 5-floor exclusive Event catalog for <c>Event_GravityTowerClimb</c>.
/// Follows the <c>Level_001_Layout.prefab</c> thick-wall open-chamber standard.
/// </summary>
public static class EventGravityTowerBlueprintCatalog
{
    public const string EventPrefabFolder    = "Assets/Prefabs/Map/Event Levels";
    public const string EventLevelDataFolder = "Assets/Data/Events/Levels";
    public const string EventBlueprintFolder = "Assets/Data/MazeGen/Events_GravityTower";

    public static readonly Area1LabBlueprintCatalog.BlueprintSpec[] Specs =
    {
        new Area1LabBlueprintCatalog.BlueprintSpec
        {
            LevelNumber = 1,
            LevelId = "Event_GravityTower_01",
            DisplayName = "Tower Base",
            Difficulty = LevelDifficulty.Easy,
            PacingBeat = MazePacingBeat.Easy,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Floor 1 (12x15): Thick-wall ascent introducing a required mid-chamber Brake Tile (T) directly beneath the Top-Rim Exit doorway.",
            AnnotatedRows = new[]
            {
                "######E#####",
                "######c#####",
                "######c#####",
                "######c#####",
                "##c.c.T.c.c#",
                "##.c.c.c.c*#",
                "##c#########",
                "##c#########",
                "##c.c.c.c.*#",
                "##.c.c.c.c.#",
                "##########c#",
                "##########c#",
                "#*c.c.####c#",
                "#c.S.ccccc.#",
                "############",
            },
        },
        new Area1LabBlueprintCatalog.BlueprintSpec
        {
            LevelNumber = 2,
            LevelId = "Event_GravityTower_02",
            DisplayName = "Thermal Vent",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Floor 2 (13x17): Stepped thick-wall chambers combining Brittle fracture floors (B) and recessed overshoot Hazard bays (X).",
            AnnotatedRows = new[]
            {
                "###E#########",
                "###c#########",
                "###.c.c.c.c*#",
                "##Xc.c.c.c.c#",
                "###########c#",
                "###########c#",
                "##c.c.c*###c#",
                "##.c.c.ccBcc#",
                "##c##########",
                "##c##########",
                "##c.c.cBc.c.#",
                "#X.c.c.c.c.c#",
                "###########c#",
                "###########c#",
                "#*c.c.#####c#",
                "#cSc.ccccccc#",
                "#############",
            },
        },
        new Area1LabBlueprintCatalog.BlueprintSpec
        {
            LevelNumber = 3,
            LevelId = "Event_GravityTower_03",
            DisplayName = "Kinetic Core",
            Difficulty = LevelDifficulty.Medium,
            PacingBeat = MazePacingBeat.Normal,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Floor 3 (14x19): Required Kinetic Ram Cracked bulkhead smash (K, 5-tile runup) paired with timed-cycle OverloadedFloor pulses (O) on pass-through shafts.",
            AnnotatedRows = new[]
            {
                "###E##########",
                "###c##########",
                "###c##########",
                "###c.c.c.c.c*#",
                "###.c.c.c.c.c#",
                "############O#",
                "############c#",
                "#c.c.c.c.c.c.#",
                "#.c.c.cOc.c.c#",
                "#c############",
                "#c############",
                "#c############",
                "#.c.ccKcccccc#",
                "#c.c*#######c#",
                "############O#",
                "############c#",
                "#.c.c.c.c.c.c#",
                "#S.c.c.c.c.c*#",
                "##############",
            },
        },
        new Area1LabBlueprintCatalog.BlueprintSpec
        {
            LevelNumber = 4,
            LevelId = "Event_GravityTower_04",
            DisplayName = "Collapse Shaft",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Hard,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Floor 4 (14x19): High-tempo climb across timed FailingTiles (F), overshoot Hazard bays (X), and a required top-chamber Brake Tile (T) turn into the Exit shaft.",
            AnnotatedRows = new[]
            {
                "#######E######",
                "#######c######",
                "#######c######",
                "#######c######",
                "###*c.cTc.c.c#",
                "##Xc.c.c.c.c.#",
                "############c#",
                "############c#",
                "##c.c.c*####c#",
                "##.c.c.cccFc.#",
                "##F###########",
                "##c###########",
                "##c.c.c.c.c.c#",
                "#X.c.c.c.c.c.#",
                "############c#",
                "############c#",
                "#*c.c.c#####c#",
                "#cSc.c.ccFcc.#",
                "##############",
            },
        },
        new Area1LabBlueprintCatalog.BlueprintSpec
        {
            LevelNumber = 5,
            LevelId = "Event_GravityTower_05",
            DisplayName = "Apex Reactor",
            Difficulty = LevelDifficulty.Hard,
            PacingBeat = MazePacingBeat.Boss,
            PreserveHandCraftedPrefab = false,
            DesignNotes = "Floor 5 Boss (15x21): 5-band tower climax combining required Cracked Kinetic Ram (K), OverloadedFloor (O), FailingTile (F), Brittle (B), overshoot Hazards (X), and Apex Brake Tile (T).",
            AnnotatedRows = new[]
            {
                "########E######",
                "########c######",
                "##c.c.c.T.c.*##",
                "##.c.c.c.c.c.X#",
                "##c############",
                "##c############",
                "##c####.c.c.c##",
                "##.cFccc.c.c.##",
                "############O##",
                "############c##",
                "#.c.c.cBc.c.c##",
                "#c.c.c.c.c.c.X#",
                "#F#############",
                "#c#############",
                "#.c.c.cKccccc.#",
                "#c.c.*#######c#",
                "#############O#",
                "#############c#",
                "#.c.c.c.c.c.c.#",
                "#cSc.c.c.c.c.*#",
                "###############",
            },
        },
    };

    public static string GetLayoutPrefabPath(int floorNumber) =>
        $"{EventPrefabFolder}/Event_GravityTower_{floorNumber:D2}_Layout.prefab";

    public static string GetLevelDataPath(int floorNumber) =>
        $"{EventLevelDataFolder}/Event_GravityTower_{floorNumber:D2}.asset";

    public static string GetBlueprintPath(int floorNumber) =>
        $"{EventBlueprintFolder}/Blueprint_GT{floorNumber:D2}.asset";

    public static string GetMapDataPath(int floorNumber) =>
        $"{EventBlueprintFolder}/MapData_GT{floorNumber:D2}.asset";

    [MenuItem("Tools/Xevyra/Events/Bake Gravity Tower Event Levels (5 Floors)")]
    public static void BakeMenuCommand()
    {
        if (BakeGravityTowerEventLevels(out string report))
            Debug.Log(report);
        else
            Debug.LogError(report);
    }

    public static bool AreAllEventLevelsPresent()
    {
        for (int i = 0; i < Specs.Length; i++)
        {
            LevelData ld = AssetDatabase.LoadAssetAtPath<LevelData>(GetLevelDataPath(Specs[i].LevelNumber));
            if (ld == null || ld.layoutPrefab == null)
                return false;
        }
        return true;
    }

    public static bool BakeGravityTowerEventLevels(out string report)
    {
        var sb = new StringBuilder(1024);
        var strictOpts = MazeBlueprintValidationOptions.StrictArea1Standard;

        for (int i = 0; i < Specs.Length; i++)
        {
            Area1LabBlueprintCatalog.BlueprintSpec spec = Specs[i];
            MazeGrid grid = MazeGrid.FromAnnotatedAsciiLines(spec.AnnotatedRows);
            MazeBlueprintReport bp = MazeBlueprintSolver.Solve(grid, in strictOpts);
            if (!bp.IsValid)
            {
                report = $"[EventGravityTowerBlueprintCatalog] Aborted before baking: Floor {spec.LevelNumber:D2} '{spec.DisplayName}' failed validation: {string.Join("; ", bp.Errors)}";
                return false;
            }
        }

        GameObject templatePrefab = MazeApplyService.LoadDefaultTemplatePrefab();
        if (templatePrefab == null)
        {
            report = $"[EventGravityTowerBlueprintCatalog] Aborted: missing default template prefab at '{MazeApplyService.DefaultTemplatePrefabPath}'.";
            return false;
        }

        MazeGameplayPrefabCatalog catalog = MazeGameplayPrefabCatalog.LoadDefault();
        if (catalog.SpawnPrefab == null || catalog.ExitPrefab == null
            || catalog.StarPrefab == null || catalog.CoinPrefab == null
            || catalog.HazardPrefab == null || catalog.OverloadedFloorPrefab == null
            || catalog.CrackedPrefab == null || catalog.BrakePrefab == null
            || catalog.BrittlePrefab == null || catalog.FailingTilePrefab == null)
        {
            report = "[EventGravityTowerBlueprintCatalog] Aborted: one or more required gameplay prefabs could not be loaded.";
            return false;
        }

        var openStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (openStage != null && openStage.assetPath != null
            && openStage.assetPath.StartsWith(EventPrefabFolder, StringComparison.OrdinalIgnoreCase))
        {
            StageUtility.GoToMainStage();
        }

        MazeApplyService.EnsureFolderRecursive(EventPrefabFolder);
        MazeApplyService.EnsureFolderRecursive(EventLevelDataFolder);
        MazeApplyService.EnsureFolderRecursive(EventBlueprintFolder);

        var summaries = new List<string>(Specs.Length);
        int validatorErrors = 0;

        for (int i = 0; i < Specs.Length; i++)
        {
            Area1LabBlueprintCatalog.BlueprintSpec spec = Specs[i];
            string bpPath = GetBlueprintPath(spec.LevelNumber);
            MazeLevelBlueprintAsset bpAsset = AssetDatabase.LoadAssetAtPath<MazeLevelBlueprintAsset>(bpPath);
            bool createBp = bpAsset == null;
            if (createBp)
                bpAsset = ScriptableObject.CreateInstance<MazeLevelBlueprintAsset>();

            bpAsset.levelNumber = spec.LevelNumber;
            bpAsset.levelId = spec.LevelId;
            bpAsset.displayName = spec.DisplayName;
            bpAsset.worldNumber = 99;
            bpAsset.difficulty = spec.Difficulty;
            bpAsset.pacingBeat = spec.PacingBeat;
            bpAsset.annotatedRows = (string[])spec.AnnotatedRows.Clone();
            bpAsset.designNotes = spec.DesignNotes;

            if (createBp)
                AssetDatabase.CreateAsset(bpAsset, bpPath);
            else
                EditorUtility.SetDirty(bpAsset);

            string prefabPath = GetLayoutPrefabPath(spec.LevelNumber);
            string levelDataPath = GetLevelDataPath(spec.LevelNumber);
            string mapDataPath = GetMapDataPath(spec.LevelNumber);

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
                report = $"[EventGravityTowerBlueprintCatalog] Bake failed at Floor {spec.LevelNumber:D2}: {summary}";
                return false;
            }

            summaries.Add(summary);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine($"[EventGravityTowerBlueprintCatalog] Baked {Specs.Length}/{Specs.Length} Exclusive Gravity Tower Event Floors cleanly:");
        for (int i = 0; i < Specs.Length; i++)
        {
            Area1LabBlueprintCatalog.BlueprintSpec spec = Specs[i];
            LevelData levelData = AssetDatabase.LoadAssetAtPath<LevelData>(GetLevelDataPath(spec.LevelNumber));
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
            sb.AppendLine($"  GT{spec.LevelNumber:D2} | {summaries[i]} | {valTag}");
        }

        report = sb.ToString();
        return validatorErrors == 0;
    }
}
