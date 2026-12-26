using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Instantiates and unloads campaign/event level layouts driven by LevelFlowController.
/// </summary>
public class LevelLoader : MonoBehaviour
{
    [Header("Level To Load")]
    [Tooltip("The LevelData asset to load when the scene starts. Can be overridden at runtime by LevelFlowController.")]
    [SerializeField] private LevelData initialLevelData;

    [Header("Layout Parent")]
    [Tooltip("Optional parent transform for the instantiated layout. Leave null to parent to this GameObject.")]
    [SerializeField] private Transform layoutParent;

    [Header("Tilemap Auto-Merge & Fill")]
    [Tooltip("Optional RuntimeTilemapMerger in scene. Falls back to RuntimeTilemapMerger.Instance or in-place local fill if unassigned.")]
    [SerializeField] private RuntimeTilemapMerger tilemapMerger;
    [SerializeField] private TileBase defaultWallFillTile;
    [SerializeField] private TileBase defaultBackgroundFillTile;
    [SerializeField, Min(0)] private int autoFillPadding = 15;

    private LevelData currentLevelData;
    private GameObject currentLayoutInstance;
    private LevelRoot currentLevelRoot;

    public LevelData CurrentLevelData => currentLevelData;
    public LevelRoot CurrentLevelRoot => currentLevelRoot;
    public bool IsLevelLoaded => currentLayoutInstance != null;

    /// <summary>
    /// Unloads any existing layout and instantiates the layout prefab from the given LevelData.
    /// </summary>
    public LevelRoot LoadLevel(LevelData levelData)
    {
        if (levelData == null)
        {
            Debug.LogError("[LevelLoader] Cannot load level — LevelData is null.", this);
            return null;
        }

        if (levelData.LayoutPrefab == null)
        {
            Debug.LogError($"[LevelLoader] LevelData '{levelData.name}' has no Layout Prefab assigned.", this);
            return null;
        }

        UnloadCurrentLevel();

        Transform parent = layoutParent != null ? layoutParent : transform;
        currentLayoutInstance = Instantiate(levelData.LayoutPrefab, parent);
        currentLayoutInstance.name = $"Layout_{levelData.LevelId}";

        currentLevelRoot = currentLayoutInstance.GetComponent<LevelRoot>();
        if (currentLevelRoot == null)
        {
            Debug.LogError($"[LevelLoader] Layout Prefab '{levelData.LayoutPrefab.name}' is missing a LevelRoot component on its root GameObject.", this);
            if (Application.isPlaying)
                Destroy(currentLayoutInstance);
            else
                DestroyImmediate(currentLayoutInstance);
            currentLayoutInstance = null;
            return null;
        }

        currentLevelData = levelData;

        RuntimeTilemapMerger merger = ResolveTilemapMerger();
        if (merger != null)
        {
            merger.ProcessLevel(currentLayoutInstance);
        }
        else
        {
            RuntimeTilemapMerger.AutoFillLocalLevelTilemaps(
                currentLayoutInstance,
                defaultWallFillTile,
                defaultBackgroundFillTile,
                autoFillPadding);
        }

        Debug.Log($"[LevelLoader] Loaded level '{levelData.LevelId}' — layout '{levelData.LayoutPrefab.name}'.");
        return currentLevelRoot;
    }

    /// <summary>
    /// Destroys the active layout instance and optionally clears the shared global tilemaps.
    /// </summary>
    public void UnloadCurrentLevel(bool clearGlobalTilemaps = true)
    {
        if (clearGlobalTilemaps)
            ResolveTilemapMerger()?.ClearGlobalTilemaps();

        if (currentLayoutInstance == null)
            return;

        if (Application.isPlaying)
            Destroy(currentLayoutInstance);
        else
            DestroyImmediate(currentLayoutInstance);

        currentLayoutInstance = null;
        currentLevelRoot = null;
        currentLevelData = null;
    }

    private RuntimeTilemapMerger ResolveTilemapMerger()
    {
        if (tilemapMerger != null)
            return tilemapMerger;

        return RuntimeTilemapMerger.Instance != null
            ? RuntimeTilemapMerger.Instance
            : FindAnyObjectByType<RuntimeTilemapMerger>();
    }

    private void Start()
    {
        // Skip standalone auto-load when LevelFlowController owns the lifecycle.
        if (LevelFlowController.ResolveInstance() != null)
            return;

        if (initialLevelData != null && !IsLevelLoaded)
            LoadLevel(initialLevelData);
    }
}
