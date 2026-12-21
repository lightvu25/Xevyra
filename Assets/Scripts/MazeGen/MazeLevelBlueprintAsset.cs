using System;
using UnityEngine;

/// <summary>
/// Sawtooth pacing role of a level inside an Area.
/// </summary>
public enum MazePacingBeat
{
    Tutorial = 0,
    Easy     = 1,
    Normal   = 2,
    Hard     = 3,
    Rest     = 4,
    Boss     = 5,
}

/// <summary>
/// Hand-authored or curated annotated ASCII sliding-maze blueprint asset for Xevyra campaigns.
/// </summary>
[CreateAssetMenu(menuName = "Xevyra/Maze/Level Blueprint", fileName = "Blueprint_L01")]
public class MazeLevelBlueprintAsset : ScriptableObject
{
    [Header("Identity")]
    [Min(1)] public int levelNumber = 1;
    public string levelId = "Level_001";
    public string displayName = "First Calibration";
    [Min(1)] public int worldNumber = 1;
    public LevelDifficulty difficulty = LevelDifficulty.Easy;
    public MazePacingBeat pacingBeat = MazePacingBeat.Tutorial;

    [Header("Annotated Top-to-Bottom ASCII Grid (# . S E * c X G T / \\ K B F ^ v < >)")]
    public string[] annotatedRows = Array.Empty<string>();

    [Header("Design & Mechanics Notes")]
    [TextArea(3, 8)]
    public string designNotes;

    public MazeGrid ToMazeGrid()
    {
        if (annotatedRows == null || annotatedRows.Length == 0)
            throw new InvalidOperationException($"Blueprint '{name}' has no annotatedRows.");

        return MazeGrid.FromAnnotatedAsciiLines(annotatedRows);
    }

    private void OnValidate()
    {
        levelNumber = Mathf.Max(1, levelNumber);
        worldNumber = Mathf.Max(1, worldNumber);
        if (string.IsNullOrWhiteSpace(levelId))
            levelId = $"Level_{levelNumber:D3}";
        if (annotatedRows == null || annotatedRows.Length < 3)
            return;

        int expectedW = annotatedRows[0] != null ? annotatedRows[0].Length : 0;
        for (int i = 1; i < annotatedRows.Length; i++)
        {
            int len = annotatedRows[i] != null ? annotatedRows[i].Length : 0;
            if (len != expectedW)
            {
                Debug.LogWarning($"[MazeLevelBlueprintAsset] '{name}' row {i} length {len} != {expectedW}.", this);
                break;
            }
        }
    }
}
