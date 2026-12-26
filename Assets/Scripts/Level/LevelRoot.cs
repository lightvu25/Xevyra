using System;
using UnityEngine;

/// <summary>
/// Owns a layout's LevelClock, caches gameplay elements, and forwards level-wide resets/events.
/// </summary>
public class LevelRoot : MonoBehaviour
{
    public event Action<Collectible> OnCollectibleCollected;
    public event Action<LevelExit> OnExitReached;
    public event Action<Hazard> OnHazardTriggered;

    private readonly LevelClock clock = new LevelClock();

    private Collectible[] collectibles;
    private Hazard[] hazards;
    private LevelExit[] exits;
    private MazeTile[] mazeTiles;
    private CrackedBlock[] crackedBlocks;
    private ICellInteraction[] cellInteractions;
    private ISwitchable[] switchables;
    private ILevelClockListener[] clockListeners;
    private PlayerSpawnPoint spawnPoint;
    private Grid layoutGrid;

    private int collectedCount;
    private int collectedStarCount;
    private int totalStarCount;
    private int collectedCoinCount;
    private int totalCoinCount;

    public LevelClock Clock => clock;
    public Collectible[] Collectibles => collectibles;
    public Hazard[] Hazards => hazards;
    public LevelExit[] Exits => exits;
    public MazeTile[] MazeTiles => mazeTiles;
    public CrackedBlock[] CrackedBlocks => crackedBlocks;
    public ICellInteraction[] CellInteractions => cellInteractions;
    public ISwitchable[] Switchables => switchables;
    public Grid LayoutGrid => layoutGrid;

    public Vector3 PlayerSpawnPosition => spawnPoint != null ? spawnPoint.Position : transform.position;
    public int TotalCollectibles => collectibles != null ? collectibles.Length : 0;
    public int CollectedCount => collectedCount;
    public int CollectedStarCount => collectedStarCount;
    public int TotalStarCount => totalStarCount;
    public int CollectedCoinCount => collectedCoinCount;
    public int TotalCoinCount => totalCoinCount;

    private void Awake()
    {
        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        if (collectibles != null) return;
        RebuildCachedElements();

        if (spawnPoint == null)
            Debug.LogWarning($"[LevelRoot] '{name}': No PlayerSpawnPoint found — the player will not be repositioned.", this);

        bool isRunnerRoom = GetComponent<RunnerRoomController>() != null;
        if (!isRunnerRoom && (exits == null || exits.Length == 0))
            Debug.LogWarning($"[LevelRoot] '{name}': No LevelExit found — ReachExit objectives can never complete.", this);
    }

    /// <summary>Re-scans child gameplay elements after runtime population.</summary>
    public void RebuildCachedElements()
    {
        collectibles = GetComponentsInChildren<Collectible>(includeInactive: true);
        totalStarCount = 0;
        totalCoinCount = 0;
        for (int i = 0; i < collectibles.Length; i++)
        {
            Collectible c = collectibles[i];
            if (c == null) continue;

            if (c.IsStar)
                totalStarCount += c.Value;
            else if (c.IsCoin)
                totalCoinCount++;
        }

        hazards = GetComponentsInChildren<Hazard>(includeInactive: true);
        exits = GetComponentsInChildren<LevelExit>(includeInactive: true);
        mazeTiles = GetComponentsInChildren<MazeTile>(includeInactive: true);
        crackedBlocks = GetComponentsInChildren<CrackedBlock>(includeInactive: true);
        cellInteractions = GetComponentsInChildren<ICellInteraction>(includeInactive: true);
        switchables = GetComponentsInChildren<ISwitchable>(includeInactive: true);
        clockListeners = GetComponentsInChildren<ILevelClockListener>(includeInactive: true);
        spawnPoint = GetComponentInChildren<PlayerSpawnPoint>(includeInactive: true);
        layoutGrid = GetComponentInChildren<Grid>(includeInactive: true);
    }

    public float ClockTimeScale { get; set; } = 1f;

    /// <summary>Advances the deterministic LevelClock and notifies active listeners.</summary>
    public void TickClock(float deltaTime)
    {
        if (deltaTime <= 0f) return;
        EnsureInitialized();

        float scaledDelta = deltaTime * Mathf.Max(0.01f, ClockTimeScale);
        clock.Tick(scaledDelta);

        if (clockListeners == null) return;
        float t = clock.Time;
        for (int i = 0; i < clockListeners.Length; i++)
        {
            ILevelClockListener listener = clockListeners[i];
            if (listener == null) continue;
            if (listener is Behaviour b && !b.isActiveAndEnabled) continue;
            listener.OnLevelClockTick(t, scaledDelta);
        }
    }

    public void HaltHazardsOnPlayerDeath()
    {
        EnsureInitialized();
        ClockTimeScale = 1f;

        if (hazards != null)
        {
            for (int i = 0; i < hazards.Length; i++)
            {
                if (hazards[i] != null)
                    hazards[i].EnterPlayerDeathIdleState();
            }
        }

        if (mazeTiles != null)
        {
            for (int i = 0; i < mazeTiles.Length; i++)
            {
                if (mazeTiles[i] is FailingTile failingTile)
                    failingTile.HaltForPlayerDeath();
            }
        }
    }

    public void RestoreHazardsAfterRevive()
    {
        EnsureInitialized();
        ClockTimeScale = 1f;

        if (hazards != null)
        {
            for (int i = 0; i < hazards.Length; i++)
            {
                if (hazards[i] != null)
                    hazards[i].RestoreFromPlayerDeathIdleState();
            }
        }

        if (mazeTiles != null)
        {
            for (int i = 0; i < mazeTiles.Length; i++)
            {
                if (mazeTiles[i] is FailingTile failingTile)
                    failingTile.RestoreAfterRevive();
            }
        }
    }

    public void NotifyCollectibleCollected(Collectible collectible)
    {
        collectedCount++;
        if (collectible != null)
        {
            if (collectible.IsStar)
                collectedStarCount += collectible.Value;
            else if (collectible.IsCoin)
                collectedCoinCount++;
        }
        OnCollectibleCollected?.Invoke(collectible);
    }

    public void NotifyExitReached(LevelExit exit)
    {
        OnExitReached?.Invoke(exit);
    }

    public void NotifyHazardTriggered(Hazard hazard)
    {
        OnHazardTriggered?.Invoke(hazard);
    }

    /// <summary>Resets all cached gameplay elements in this layout to their initial state.</summary>
    public void ResetAll()
    {
        EnsureInitialized();
        ClockTimeScale = 1f;
        clock.Reset();

        collectedCount = 0;
        collectedStarCount = 0;
        collectedCoinCount = 0;

        foreach (var collectible in collectibles)
        {
            if (collectible != null)
                collectible.ResetCollectible();
        }

        if (switchables != null)
        {
            for (int i = 0; i < switchables.Length; i++)
                switchables[i]?.ResetSwitchState();
        }

        if (hazards != null)
        {
            foreach (var hazard in hazards)
            {
                if (hazard != null)
                    hazard.ResetHazard();
            }
        }

        foreach (var exit in exits)
        {
            if (exit != null)
                exit.ResetExit();
        }

        foreach (var tile in mazeTiles)
        {
            if (tile != null)
                tile.ResetTile();
        }

        foreach (var block in crackedBlocks)
        {
            if (block != null)
                block.ResetBlock();
        }

        if (clockListeners != null)
        {
            for (int i = 0; i < clockListeners.Length; i++)
                clockListeners[i]?.OnLevelClockReset();
        }

        Physics2D.SyncTransforms();
    }
}
