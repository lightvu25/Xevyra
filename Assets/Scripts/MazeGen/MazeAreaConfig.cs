using System;
using UnityEngine;

/// <summary>
/// Defines a campaign Area (Sector) with its target level count, sawtooth pacing cadence,
/// signature Xevyra mechanics, and curated blueprint assets.
/// </summary>
[CreateAssetMenu(menuName = "Xevyra/Maze/Area Config", fileName = "Area_01_Lab")]
public class MazeAreaConfig : ScriptableObject
{
    [Header("Area Identity")]
    [Min(1)] public int worldNumber = 1;
    public string areaName = "Lab";
    [TextArea(2, 4)] public string themeDescription;

    [Header("Progression & Sawtooth Pacing")]
    [Min(1)] public int targetLevelCount = 20;
    public LevelDifficulty[] sawtoothCadence = Array.Empty<LevelDifficulty>();
    public MazeCellFeature[] allowedFeatures = Array.Empty<MazeCellFeature>();

    [Header("Blueprints")]
    public MazeLevelBlueprintAsset[] blueprints = Array.Empty<MazeLevelBlueprintAsset>();

    private void OnValidate()
    {
        worldNumber = Mathf.Max(1, worldNumber);
        targetLevelCount = Mathf.Max(1, targetLevelCount);
    }
}
