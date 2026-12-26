using UnityEngine;

/// <summary>
/// Optional hand-authored spawn anchor placed inside Maze Runner room prefabs.
/// <see cref="RuntimeLevelPopulator"/> rolls eligible prefabs/events on these nodes first
/// before filling remaining room quotas on valid floor cells.
/// </summary>
public class RunnerSpawnNode : MonoBehaviour
{
    [Tooltip("Restricts which category can spawn here (Any selects across eligible categories).")]
    public RunnerSpawnCategory allowedCategory = RunnerSpawnCategory.Any;

    [Range(0f, 1f)]
    [Tooltip("Independent probability that this specific node attempts a spawn.")]
    public float activationChance = 1f;

    [Tooltip("If true and the room's Event check succeeded, this node skips activationChance roll.")]
    public bool forceWhenRoomEventTriggers = false;

    [Tooltip("Optional custom prefab candidates specific to this anchor (falls back to RunnerPopulationProfile pool when empty).")]
    public GameObject[] prefabOverrides;

    [Header("Optional Typed Parameter Overrides")]
    [Tooltip("When > 0, overrides spawned Collectible value (e.g. 5 for bonus vault coin).")]
    [Min(0)] public int overrideCoinValue = 0;

    [Header("Drone Route Override (SentinelDrone)")]
    public bool useDronePatrolOverride = false;
    public Vector2Int dronePatrolOffset = Vector2Int.zero;
    [Min(0f)] public float droneSpeedOverride = 0f;
    [Min(0f)] public float droneStartDelayOverride = 0f;

    [Header("Hazard Activation Override (PulseLaser / OverloadedFloor)")]
    public bool useHazardConfigOverride = false;
    public HazardActivationMode hazardModeOverride = HazardActivationMode.TimedCycle;
    public float hazardPhaseOffsetOverride = 0f;
    public VelocityTier hazardMinSafeTierOverride = VelocityTier.Cruise;

    [Header("VectorPad Direction Override")]
    public bool useVectorPadDirectionOverride = false;
    public CardinalDirection vectorPadDirectionOverride = CardinalDirection.Up;
}
