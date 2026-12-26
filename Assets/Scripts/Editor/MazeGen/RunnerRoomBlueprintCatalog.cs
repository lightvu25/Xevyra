using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Curated, statefully validated 16-room 4-way (<c>Up/Down/Left/Right</c>) <c>17x23</c>
/// Maze Runner room catalog across 4 escalating Difficulty Tiers (4 rooms/tier), covering
/// all 13 existing gameplay/hazard prefabs, unbroken 1-tile Coin GPS trails, optional
/// <c>value = 5</c> vault coins, and 4 disjoint <see cref="RunnerSpawnNode"/> variance anchors per room.
/// </summary>
public static class RunnerRoomBlueprintCatalog
{
    public const string RunnerLevelsFolder = "Assets/Prefabs/Map/Runner Levels";
    public const int ExpectedWidth = 17;
    public const int ExpectedHeight = 23;

    // Verified gameplay prefab paths under Assets/Prefabs/Gameplay/
    public const string PrefabHazard          = "Assets/Prefabs/Gameplay/Hazard/Hazard.prefab";
    public const string PrefabOverloadedFloor = "Assets/Prefabs/Gameplay/Hazard/OverloadedFloor.prefab";
    public const string PrefabPulseLaser      = "Assets/Prefabs/Gameplay/Hazard/PulseLaser.prefab";
    public const string PrefabSentinelDrone   = "Assets/Prefabs/Gameplay/Hazard/SentinelDrone.prefab";
    public const string PrefabBrake           = "Assets/Prefabs/Gameplay/Interactive/Brake.prefab";
    public const string PrefabBrittle         = "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab";
    public const string PrefabCircuitSwitch   = "Assets/Prefabs/Gameplay/Interactive/CircuitSwitch.prefab";
    public const string PrefabCoin            = "Assets/Prefabs/Gameplay/Interactive/Coin.prefab";
    public const string PrefabCracked         = "Assets/Prefabs/Gameplay/Interactive/Cracked.prefab";
    public const string PrefabEnergyGate      = "Assets/Prefabs/Gameplay/Interactive/EnergyGate.prefab";
    public const string PrefabFailingTile     = "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab";
    public const string PrefabGravityBlock    = "Assets/Prefabs/Gameplay/Interactive/GravityBlock.prefab";
    public const string PrefabVectorLauncher  = "Assets/Prefabs/Gameplay/Interactive/VectorLauncher.prefab";
    public const string PrefabVectorPad       = "Assets/Prefabs/Gameplay/Interactive/VectorPad.prefab";
    public const string PrefabWedge           = "Assets/Prefabs/Gameplay/Interactive/Wedge.prefab";

    public struct RunnerDroneSpec
    {
        public Vector2Int Origin;
        public Vector2Int EndOffset;
        public DronePatrolMode PatrolMode;
        public float CellsPerSecond;
        public float StartDelay;
        public float WaitPerWaypoint;
    }

    public struct RunnerLaserSpec
    {
        public Vector2Int Cell;
        public HazardActivationMode Mode;
        public float PhaseOffset;
        public float InactiveDuration;
        public float WarningDuration;
        public float ActiveDuration;
        public bool PoweredByDefault;
        public bool InvertSwitchPower;
        public string LinkId;
    }

    public struct RunnerOverloadSpec
    {
        public Vector2Int Cell;
        public HazardActivationMode Mode;
        public float PhaseOffset;
        public float InactiveDuration;
        public float WarningDuration;
        public float ActiveDuration;
        public VelocityTier MinimumSafeTier;
    }

    public struct RunnerLauncherSpec
    {
        public Vector2Int Cell;
        public Vector2Int LandingCell;
        public VelocityTier LaunchTier;
        public float PhaseSpeedMultiplier;
    }

    public struct RunnerGateSpec
    {
        public Vector2Int Cell;
        public string LinkId;
        public bool DefaultOpen;
        public bool InvertPower;
    }

    public struct RunnerSwitchSpec
    {
        public Vector2Int Cell;
        public SwitchMode Mode;
        public string[] TargetLinkIds;
    }

    public struct RunnerVectorPadSpec
    {
        public Vector2Int Cell;
        public CardinalDirection Direction;
    }

    public struct RunnerSpawnNodeSpec
    {
        public string NodeName;
        public Vector2Int Cell;
        public RunnerSpawnCategory AllowedCategory;
        public float ActivationChance;
        public string[] PrefabPaths;
        public int OverrideCoinValue;
        public bool UseDronePatrolOverride;
        public Vector2Int DronePatrolOffset;
        public float DroneSpeedOverride;
        public float DroneStartDelayOverride;
        public bool UseHazardConfigOverride;
        public HazardActivationMode HazardModeOverride;
        public float HazardPhaseOffsetOverride;
        public VelocityTier HazardMinSafeTierOverride;
        public bool UseVectorPadDirectionOverride;
        public CardinalDirection VectorPadDirectionOverride;
    }

    public struct RunnerRoomSpec
    {
        public int RoomIndex;
        public int Tier;
        public string PrefabFileName;
        public string DisplayName;
        public CardinalDirection EntryDirection;
        public CardinalDirection ExitDirection;
        public float Weight;
        public int MinRoomIndex;
        public int MaxRoomIndex;
        public string[] Rows;
        public RunnerDroneSpec[] Drones;
        public RunnerLaserSpec[] Lasers;
        public RunnerOverloadSpec[] Overloads;
        public RunnerLauncherSpec[] Launchers;
        public RunnerGateSpec[] Gates;
        public RunnerSwitchSpec[] Switches;
        public RunnerVectorPadSpec[] VectorPads;
        public RunnerSpawnNodeSpec[] SpawnNodes;
    }

    public static readonly RunnerRoomSpec[] Specs =
    {
        new RunnerRoomSpec
        {
            RoomIndex = 1,
            Tier = 1,
            PrefabFileName = "Level_01.prefab",
            DisplayName = "Neon Switchback",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.2f,
            MinRoomIndex = 1,
            MaxRoomIndex = 5,
            Rows = new[]
            {
                "#################",
                "##########E######",
                "#...######c######",
                "#.#.ccccccc######",
                "#...c############",
                "####c############",
                "####ccccccccccX##",
                "#############c###",
                "#############c###",
                "#############c###",
                "##Xccccccccccc###",
                "###c#############",
                "###c#############",
                "###c#############",
                "###cccccccccccX##",
                "#############c###",
                "#############c###",
                "#############c###",
                "#XcccccccccBcc###",
                "##c########..c###",
                "##c########.#c###",
                "##S########ccc###",
                "#################",
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_P1W", Cell = new Vector2Int(11, 2), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_P1NW", Cell = new Vector2Int(11, 3), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_P2NW", Cell = new Vector2Int(1, 20), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_P2SW", Cell = new Vector2Int(1, 18), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 2,
            Tier = 1,
            PrefabFileName = "Level_02.prefab",
            DisplayName = "Island Orbit",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Right,
            Weight = 1.2f,
            MinRoomIndex = 1,
            MaxRoomIndex = 5,
            Rows = new[]
            {
                "#################",
                "#################",
                "#########ccccccE#",
                "####cccc#c#######",
                "####c##c#c#######",
                "####c##ccBccc####",
                "####c####c##.####",
                "####c####c##.####",
                "###XBcccccccc####",
                "####c############",
                "####c############",
                "####Bccc#########",
                "####c##.#########",
                "####c##.#########",
                "####ccccccccccX##",
                "#############c###",
                "#############c###",
                "#############c###",
                "##XcccccBccccc###",
                "###c#########X###",
                "###c#############",
                "###S#############",
                "#################",
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_Orb1A", Cell = new Vector2Int(7, 9), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_Orb1B", Cell = new Vector2Int(7, 10), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_Orb2A", Cell = new Vector2Int(12, 15), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_Orb2B", Cell = new Vector2Int(12, 16), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 3,
            Tier = 1,
            PrefabFileName = "Level_03.prefab",
            DisplayName = "Wall-Nub Runway",
            EntryDirection = CardinalDirection.Right,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.2f,
            MinRoomIndex = 1,
            MaxRoomIndex = 5,
            Rows = new[]
            {
                "#################",
                "########E########",
                "########c########",
                "########ccccc####",
                "############c####",
                "############c####",
                "##ccccccccccc####",
                "##c#########X####",
                "##c##############",
                "##c##############",
                "##ccccccKcbbcccX#",
                "##############c##",
                "##############c##",
                "##############c##",
                "#####cc..cccccB##",
                "#####c###c####c##",
                "#####ccccc####c##",
                "##############c##",
                "#SccbbcccKccccc##",
                "##########.#.#c##",
                "##########cc..cX#",
                "##########X######",
                "#################",
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_NubE", Cell = new Vector2Int(13, 2), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_NubM", Cell = new Vector2Int(12, 2), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_MidRun", Cell = new Vector2Int(7, 8), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_MidEnd", Cell = new Vector2Int(8, 8), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 4,
            Tier = 1,
            PrefabFileName = "Level_04.prefab",
            DisplayName = "T-Bar Junction",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Left,
            Weight = 1.2f,
            MinRoomIndex = 1,
            MaxRoomIndex = 5,
            Rows = new[]
            {
                "#################",
                "#################",
                "####cc.c.cc######",
                "#Eccc..#..c######",
                "###cc.###.c######",
                "###ccccccccX#####",
                "###c#############",
                "###c#############",
                "###ccccccc..KcV##",
                "########c########",
                "########c########",
                "########c########",
                "###cccccBccccc###",
                "###c#########c###",
                "###c#########c###",
                "##XB#########BX##",
                "###c#########c###",
                "###c#########c###",
                "###cccccBccccc###",
                "########c########",
                "########c########",
                "########S########",
                "#################",
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_VaultPreA", Cell = new Vector2Int(10, 14), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_VaultPreB", Cell = new Vector2Int(11, 14), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_TopWest", Cell = new Vector2Int(6, 20), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_TopEast", Cell = new Vector2Int(8, 20), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 5,
            Tier = 2,
            PrefabFileName = "Level_05.prefab",
            DisplayName = "Drone Crossing",
            EntryDirection = CardinalDirection.Left,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.1f,
            MinRoomIndex = 2,
            MaxRoomIndex = 10,
            Rows = new[]
            {
                "#################",
                "####E############",
                "####ccccccccc####",
                "#####c######X####",
                "##.......########",
                "#####c#####.#####",
                "#####G#####.#####",
                "##X##c#####.#####",
                "##cccGccGcc.ccc##",
                "##c##c#####.##c##",
                "##.##c#####.##c##",
                "##c.cBX####.##c##",
                "########Gcccccc##",
                "########c#####X##",
                "#####.......#####",
                "########c########",
                "###cccccGccccc###",
                "###c#####c###c###",
                "###c#####cc..c###",
                "###c#############",
                "###ccccccccccccS#",
                "###X#############",
                "#################",
            },
            Drones = new[]
            {
                new RunnerDroneSpec { Origin = new Vector2Int(5, 8), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.4f, StartDelay = 0.0f, WaitPerWaypoint = 0.2f },
                new RunnerDroneSpec { Origin = new Vector2Int(11, 11), EndOffset = new Vector2Int(0, 6), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.4f, StartDelay = 0.35f, WaitPerWaypoint = 0.2f },
                new RunnerDroneSpec { Origin = new Vector2Int(2, 18), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.6f, StartDelay = 0.6f, WaitPerWaypoint = 0.2f },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_SELoopA", Cell = new Vector2Int(11, 4), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_SELoopB", Cell = new Vector2Int(12, 4), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_WLoopA", Cell = new Vector2Int(3, 11), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_WLoopB", Cell = new Vector2Int(2, 12), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 6,
            Tier = 2,
            PrefabFileName = "Level_06.prefab",
            DisplayName = "Laser Step-Down",
            EntryDirection = CardinalDirection.Right,
            ExitDirection = CardinalDirection.Down,
            Weight = 1.1f,
            MinRoomIndex = 2,
            MaxRoomIndex = 10,
            Rows = new[]
            {
                "#################",
                "##############X##",
                "#Sccc.c.ccBcccc##",
                "##############c##",
                "##############c##",
                "##X###########c##",
                "##cccc.cBc.c.cc##",
                "##c##############",
                "##c##############",
                "##c###########X##",
                "##cccBcc.ccc.cc##",
                "##############c##",
                "##############c##",
                "###X##########c##",
                "###ccccBcc.cccc##",
                "###c#############",
                "###c#############",
                "###c#######X#####",
                "###cc.c.cccc#####",
                "###########c#####",
                "###########c#####",
                "###########E#####",
                "#################",
            },
            Lasers = new[]
            {
                new RunnerLaserSpec { Cell = new Vector2Int(7, 20), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(10, 16), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.5f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(6, 16), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 1.0f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(8, 12), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.4f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(10, 8), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.9f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(7, 4), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 1.3f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_L1Pre", Cell = new Vector2Int(5, 20), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_L2Pre", Cell = new Vector2Int(12, 16), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_L4Pre", Cell = new Vector2Int(12, 12), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_ExitRun", Cell = new Vector2Int(5, 4), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 7,
            Tier = 2,
            PrefabFileName = "Level_07.prefab",
            DisplayName = "Overload Wave Shaft",
            EntryDirection = CardinalDirection.Down,
            ExitDirection = CardinalDirection.Right,
            Weight = 1.1f,
            MinRoomIndex = 2,
            MaxRoomIndex = 10,
            Rows = new[]
            {
                "#################",
                "###S#####ccccc###",
                "###c#####c..cc###",
                "###c#########c###",
                "##Xcccc...cccc###",
                "#############c###",
                "#############c###",
                "#############c###",
                "###cccc...ccccX##",
                "###c#############",
                "###c#############",
                "###c#############",
                "###cccccccGX#####",
                "##########c######",
                "#######.......###",
                "##########c######",
                "###cccccccccccc##",
                "###c#######c..c##",
                "###c#############",
                "##Xcccc...cccccE#",
                "#################",
                "#################",
                "#################",
            },
            Drones = new[]
            {
                new RunnerDroneSpec { Origin = new Vector2Int(7, 8), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.4f, StartDelay = 0.2f, WaitPerWaypoint = 0.2f },
            },
            Overloads = new[]
            {
                new RunnerOverloadSpec { Cell = new Vector2Int(7, 18), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 18), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.45f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(9, 18), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.9f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(9, 14), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 14), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.45f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(7, 14), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.9f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(7, 3), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.9f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 3), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.45f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(9, 3), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_SEAlcoveA", Cell = new Vector2Int(12, 5), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_SEAlcoveB", Cell = new Vector2Int(13, 5), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_NEAlcoveA", Cell = new Vector2Int(10, 20), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_NEAlcoveB", Cell = new Vector2Int(11, 20), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 8,
            Tier = 2,
            PrefabFileName = "Level_08.prefab",
            DisplayName = "Twin-Pillar Arena",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Right,
            Weight = 1.1f,
            MinRoomIndex = 2,
            MaxRoomIndex = 10,
            Rows = new[]
            {
                "#################",
                "#############V###",
                "#########.###c###",
                "#########.###.###",
                "######X##.###c###",
                "###cccGcc.c.cGcE#",
                "###c##X##.#######",
                "###c#####.#######",
                "###c####X.#######",
                "###cccccG########",
                "########c########",
                "#####.......#####",
                "########c########",
                "###cccccGccccc###",
                "###c#########c###",
                "###c...###...c###",
                "###c.#.###.#.c###",
                "###c...###...c###",
                "###cBcBcGcBcBc###",
                "####X###c###X####",
                "########c########",
                "########S########",
                "#################",
            },
            Drones = new[]
            {
                new RunnerDroneSpec { Origin = new Vector2Int(5, 11), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.6f, StartDelay = 0.0f, WaitPerWaypoint = 0.2f },
                new RunnerDroneSpec { Origin = new Vector2Int(9, 14), EndOffset = new Vector2Int(0, 6), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.4f, StartDelay = 0.45f, WaitPerWaypoint = 0.2f },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_WestPillar", Cell = new Vector2Int(4, 6), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_EastPillar", Cell = new Vector2Int(12, 6), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Brittle.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_VaultLane", Cell = new Vector2Int(13, 19), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_ExitPre", Cell = new Vector2Int(11, 17), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 9,
            Tier = 3,
            PrefabFileName = "Level_09.prefab",
            DisplayName = "Prism Pinball",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Left,
            Weight = 1.0f,
            MinRoomIndex = 5,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "#################",
                "#################",
                "##/cccccBcccc\\###",
                "##c##########c###",
                "##c##########c###",
                "#EccccccccccccX##",
                "##c##############",
                "##c##############",
                "##ccccccKccccc\\##",
                "##X######Bcccc.##",
                "#########.###cc##",
                "#########.###cc##",
                "#########c..cBB##",
                "##############c##",
                "########/ccBccc##",
                "###cccccc#####X##",
                "###c###.c########",
                "###.###.c########",
                "###.###.B########",
                "###cccccc########",
                "########S########",
                "#################",
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_WestIslA", Cell = new Vector2Int(3, 3), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_WestIslB", Cell = new Vector2Int(3, 4), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_EastIslA", Cell = new Vector2Int(10, 9), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_EastIslB", Cell = new Vector2Int(11, 9), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 10,
            Tier = 3,
            PrefabFileName = "Level_10.prefab",
            DisplayName = "Vector Conduit",
            EntryDirection = CardinalDirection.Left,
            ExitDirection = CardinalDirection.Down,
            Weight = 1.0f,
            MinRoomIndex = 5,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "#################",
                "##########vc.ccS#",
                "##########c######",
                "##########c######",
                "##########c#c.cX#",
                "##vc.ffcBcccc#c##",
                "##c#########c#c##",
                "##c#########c#c##",
                "##c#########c#c##",
                "#XcccBc#####c.c##",
                "######c#######c##",
                "######c#######c##",
                "######>cf.fBccc##",
                "##############c##",
                "##############c##",
                "##############c##",
                "##############c##",
                "###vccB.ffcccc<##",
                "###c#############",
                "###>cccB..cc#####",
                "###########E#####",
                "#################",
            },
            Lasers = new[]
            {
                new RunnerLaserSpec { Cell = new Vector2Int(12, 20), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(4, 16), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.6f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(9, 9), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 1.1f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(7, 4), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.3f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_EastDetA", Cell = new Vector2Int(13, 17), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_EastDetB", Cell = new Vector2Int(13, 12), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_BotRunA", Cell = new Vector2Int(8, 2), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_BotRunB", Cell = new Vector2Int(9, 2), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 11,
            Tier = 3,
            PrefabFileName = "Level_11.prefab",
            DisplayName = "Skate Reactor",
            EntryDirection = CardinalDirection.Down,
            ExitDirection = CardinalDirection.Left,
            Weight = 1.0f,
            MinRoomIndex = 5,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "############S####",
                "############c####",
                "############c####",
                "############c####",
                "##cccKcb..cccX###",
                "##c##############",
                "##c##############",
                "##b##############",
                "##b#cccK..ccccc##",
                "##.#c#########c##",
                "##.#c#########c##",
                "##.#c#########c##",
                "#EcccX########.##",
                "##c###########.##",
                "##c###########c##",
                "##c###########c##",
                "##ccBcbc..cKccc##",
                "####c#########c##",
                "####c#########c##",
                "####cccccc..cccX#",
                "####X############",
                "#################",
            },
            Overloads = new[]
            {
                new RunnerOverloadSpec { Cell = new Vector2Int(9, 17), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 17), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(2, 12), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(2, 11), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(2, 10), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 5), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(9, 5), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(9, 13), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 13), Mode = HazardActivationMode.SkateVelocityGate, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_CoreBotA", Cell = new Vector2Int(11, 2), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_CoreBotB", Cell = new Vector2Int(10, 2), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_CoreEastA", Cell = new Vector2Int(14, 8), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_CoreEastB", Cell = new Vector2Int(14, 9), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 12,
            Tier = 3,
            PrefabFileName = "Level_12.prefab",
            DisplayName = "Crossfire Spire",
            EntryDirection = CardinalDirection.Right,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.0f,
            MinRoomIndex = 5,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "##########E######",
                "##########ccccc##",
                "##########X###c##",
                "##############c##",
                "########Bcc.ccc##",
                "########c#####X##",
                "#####.......#####",
                "########c########",
                "##cc..ccGccc..c##",
                "##c###########c##",
                "##c###########c##",
                "##c###########c##",
                "##cc.ffcBcc.ccc##",
                "##X#####c#####X##",
                "#####.......#####",
                "########c########",
                "########Gcccccc##",
                "##############c##",
                "##############c##",
                "#Sccccffcc.cccc##",
                "##############X##",
                "#################",
            },
            Drones = new[]
            {
                new RunnerDroneSpec { Origin = new Vector2Int(5, 7), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.6f, StartDelay = 0.0f, WaitPerWaypoint = 0.2f },
                new RunnerDroneSpec { Origin = new Vector2Int(5, 15), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.8f, StartDelay = 0.5f, WaitPerWaypoint = 0.15f },
            },
            Lasers = new[]
            {
                new RunnerLaserSpec { Cell = new Vector2Int(10, 2), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(4, 9), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.6f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(11, 9), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 1.2f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(11, 17), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.4f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_SpireEA", Cell = new Vector2Int(12, 13), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_SpireEB", Cell = new Vector2Int(13, 13), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_SpireWA", Cell = new Vector2Int(4, 13), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_SpireWB", Cell = new Vector2Int(5, 13), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 13,
            Tier = 4,
            PrefabFileName = "Level_13.prefab",
            DisplayName = "Circuit Vault",
            EntryDirection = CardinalDirection.Up,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.6f,
            MinRoomIndex = 9,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "####E############",
                "####c############",
                "####c############",
                "##VcBcccKccccccX#",
                "##############c##",
                "##############c##",
                "##############c##",
                "########X#####c##",
                "########Gcccccc##",
                "########c########",
                "########c########",
                "#Xccc.##c#####V##",
                "##c##c##c#####c##",
                "##c##c##.#####c##",
                "##c..c##c#####.##",
                "##c#####c#####.##",
                "##ccccccGcc.ccc##",
                "########c########",
                "########c########",
                "########c########",
                "########S########",
                "#################",
            },
            Gates = new[]
            {
                new RunnerGateSpec { Cell = new Vector2Int(8, 8), LinkId = "gate_main", DefaultOpen = false, InvertPower = false },
                new RunnerGateSpec { Cell = new Vector2Int(11, 5), LinkId = "gate_vault", DefaultOpen = false, InvertPower = false },
            },
            Switches = new[]
            {
                new RunnerSwitchSpec { Cell = new Vector2Int(5, 10), Mode = SwitchMode.OneShotPowerOn, TargetLinkIds = new[] { "gate_main", "gate_vault" } },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_SwitchA", Cell = new Vector2Int(3, 7), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_SwitchB", Cell = new Vector2Int(4, 7), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_VaultEA", Cell = new Vector2Int(14, 6), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_VaultEB", Cell = new Vector2Int(14, 7), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 14,
            Tier = 4,
            PrefabFileName = "Level_14.prefab",
            DisplayName = "Phase Breach",
            EntryDirection = CardinalDirection.Right,
            ExitDirection = CardinalDirection.Down,
            Weight = 1.6f,
            MinRoomIndex = 9,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "#################",
                "#################",
                "#Scc.###ccc.cc\\##",
                "##############c##",
                "##############c##",
                "##############.##",
                "#########Xc..#c##",
                "##########c#c#c##",
                "##Xcccc###cccccX#",
                "###c##c###c######",
                "###c..c###.######",
                "###c#############",
                "###c#############",
                "###Gcc.cc#c######",
                "###c####c#c######",
                "###c####c#c######",
                "###c####c#c######",
                "###cccBccccX#####",
                "########c########",
                "########c########",
                "########E########",
                "#################",
            },
            Lasers = new[]
            {
                new RunnerLaserSpec { Cell = new Vector2Int(11, 19), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(14, 16), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.6f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
                new RunnerLaserSpec { Cell = new Vector2Int(6, 8), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 1.1f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.0f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = null },
            },
            Launchers = new[]
            {
                new RunnerLauncherSpec { Cell = new Vector2Int(4, 19), LandingCell = new Vector2Int(8, 19), LaunchTier = VelocityTier.KineticRam, PhaseSpeedMultiplier = 1.6f },
                new RunnerLauncherSpec { Cell = new Vector2Int(10, 11), LandingCell = new Vector2Int(10, 8), LaunchTier = VelocityTier.KineticRam, PhaseSpeedMultiplier = 1.6f },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_NWAlcoveA", Cell = new Vector2Int(4, 11), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_NWAlcoveB", Cell = new Vector2Int(5, 11), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_NEAlcoveA", Cell = new Vector2Int(11, 15), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_NEAlcoveB", Cell = new Vector2Int(12, 15), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 15,
            Tier = 4,
            PrefabFileName = "Level_15.prefab",
            DisplayName = "Security Core",
            EntryDirection = CardinalDirection.Down,
            ExitDirection = CardinalDirection.Right,
            Weight = 1.6f,
            MinRoomIndex = 9,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "###S#############",
                "###c####cc..ccc##",
                "###c####c#####c##",
                "###c####c#####c##",
                "###GccccGcccccc##",
                "########c#####X##",
                "#####.......#####",
                "##X#####c########",
                "##ccccccG###XccE#",
                "##c##########c###",
                "##.##########c###",
                "##.##########c###",
                "##Bccc.######.###",
                "##c###c######.###",
                "##c###c######c###",
                "##c###c######c###",
                "##cccccccccccB###",
                "#############X###",
                "#################",
                "#################",
                "#################",
                "#################",
            },
            Drones = new[]
            {
                new RunnerDroneSpec { Origin = new Vector2Int(5, 15), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.6f, StartDelay = 0.0f, WaitPerWaypoint = 0.2f },
            },
            Lasers = new[]
            {
                new RunnerLaserSpec { Cell = new Vector2Int(13, 9), Mode = HazardActivationMode.SwitchControlled, PhaseOffset = 0.0f, InactiveDuration = 1.4f, WarningDuration = 0.5f, ActiveDuration = 1.1f, PoweredByDefault = true, InvertSwitchPower = false, LinkId = "laser_core" },
            },
            Switches = new[]
            {
                new RunnerSwitchSpec { Cell = new Vector2Int(6, 9), Mode = SwitchMode.OneShotPowerOff, TargetLinkIds = new[] { "laser_core" } },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_NEBonusA", Cell = new Vector2Int(10, 20), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_NEBonusB", Cell = new Vector2Int(11, 20), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_WestRunA", Cell = new Vector2Int(2, 11), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_WestRunB", Cell = new Vector2Int(2, 10), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
        new RunnerRoomSpec
        {
            RoomIndex = 16,
            Tier = 4,
            PrefabFileName = "Level_16.prefab",
            DisplayName = "Apex Gauntlet",
            EntryDirection = CardinalDirection.Left,
            ExitDirection = CardinalDirection.Up,
            Weight = 1.6f,
            MinRoomIndex = 9,
            MaxRoomIndex = 0,
            Rows = new[]
            {
                "#################",
                "###E#############",
                "###c#############",
                "###ccccffccccc###",
                "#############c###",
                "########X####c###",
                "###cccccGccccc###",
                "###c####c########",
                "###c#.......#####",
                "###c####c########",
                "##Xcc..cGccccc###",
                "########X####c###",
                "#############c###",
                "#############c###",
                "##/ccc...cffcc###",
                "##c##########c###",
                "##c##########c###",
                "##c######Vc..c###",
                "##c######X#######",
                "##c##############",
                "##^cccccc###.ccS#",
                "#################",
                "#################",
            },
            Drones = new[]
            {
                new RunnerDroneSpec { Origin = new Vector2Int(5, 14), EndOffset = new Vector2Int(6, 0), PatrolMode = DronePatrolMode.PingPong, CellsPerSecond = 2.8f, StartDelay = 0.2f, WaitPerWaypoint = 0.15f },
            },
            Overloads = new[]
            {
                new RunnerOverloadSpec { Cell = new Vector2Int(6, 8), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.0f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(7, 8), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.45f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
                new RunnerOverloadSpec { Cell = new Vector2Int(8, 8), Mode = HazardActivationMode.TimedCycle, PhaseOffset = 0.9f, InactiveDuration = 1.2f, WarningDuration = 0.4f, ActiveDuration = 0.9f, MinimumSafeTier = VelocityTier.Cruise },
            },
            Launchers = new[]
            {
                new RunnerLauncherSpec { Cell = new Vector2Int(12, 2), LandingCell = new Vector2Int(8, 2), LaunchTier = VelocityTier.KineticRam, PhaseSpeedMultiplier = 1.6f },
            },
            SpawnNodes = new[]
            {
                new RunnerSpawnNodeSpec { NodeName = "N1_WestRunA", Cell = new Vector2Int(5, 12), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.6f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N2_WestRunB", Cell = new Vector2Int(6, 12), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N3_VaultPreA", Cell = new Vector2Int(11, 5), AllowedCategory = RunnerSpawnCategory.Pickup, ActivationChance = 0.55f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/Coin.prefab" }, OverrideCoinValue = 0 },
                new RunnerSpawnNodeSpec { NodeName = "N4_VaultPreB", Cell = new Vector2Int(12, 5), AllowedCategory = RunnerSpawnCategory.Block, ActivationChance = 0.5f, PrefabPaths = new[] { "Assets/Prefabs/Gameplay/Interactive/FailingTile.prefab" }, OverrideCoinValue = 0 },
            },
        },
    };

    public static string GetPrefabPath(RunnerRoomSpec spec) => $"{RunnerLevelsFolder}/{spec.PrefabFileName}";

    /// <summary>
    /// Converts a room spec's annotated ASCII (<c># . S E c V X K B b f G / \ ^ v &lt; &gt;</c>)
    /// into a clean base <see cref="MazeGrid"/> containing only walls, floor, Spawn, and Exit.
    /// </summary>
    public static MazeGrid ParseBaseGrid(in RunnerRoomSpec spec)
    {
        if (spec.Rows == null || spec.Rows.Length == 0)
            throw new ArgumentException($"Spec '{spec.PrefabFileName}' has empty Rows.");

        int height = spec.Rows.Length;
        int width = spec.Rows[0] != null ? spec.Rows[0].Length : 0;
        var grid = new MazeGrid(width, height, MazeCell.Wall);

        for (int r = 0; r < height; r++)
        {
            string line = spec.Rows[r] ?? string.Empty;
            if (line.Length != width)
                throw new ArgumentException($"Spec '{spec.PrefabFileName}' row {r} has length {line.Length}, expected {width}.");

            int gy = height - 1 - r;
            for (int gx = 0; gx < width; gx++)
            {
                char ch = line[gx];
                if (ch == '#')
                {
                    grid.SetCell(gx, gy, MazeCell.Wall);
                }
                else
                {
                    grid.SetCell(gx, gy, MazeCell.Floor);
                    if (ch == 'S')
                        grid.SetSpawn(new Vector2Int(gx, gy));
                    else if (ch == 'E')
                        grid.SetExit(new Vector2Int(gx, gy));
                }
            }
        }

        return grid;
    }

    [MenuItem("Tools/Xevyra/Runner/Bake 16 Four-Way Runner Rooms")]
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
            if (ctrl == null || ctrl.StartNode == null || ctrl.GoalNode == null || !ctrl.HasBakedGameplayLayout)
                return false;
        }
        return true;
    }

    public static bool BakeCuratedRunnerRooms(out string report)
    {
        var sb = new StringBuilder(4096);
        var validationReports = new RunnerBlueprintValidationReport[Specs.Length];

        // Phase A: Strictly validate ALL 16 specs via RunnerBlueprintValidator before writing any prefab.
        for (int i = 0; i < Specs.Length; i++)
        {
            if (!RunnerBlueprintValidator.Validate(in Specs[i], out RunnerBlueprintValidationReport valReport))
            {
                report = $"[RunnerRoomBlueprintCatalog] Aborted before baking: {Specs[i].PrefabFileName} failed validation:\n  - {string.Join("\n  - ", valReport.Errors)}";
                return false;
            }
            validationReports[i] = valReport;
        }

        // Phase B: Load shell prefab, tiles, and all 15 gameplay prefabs.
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

        var prefabs = LoadRequiredGameplayPrefabs(out string missingPrefab);
        if (!string.IsNullOrEmpty(missingPrefab))
        {
            report = $"[RunnerRoomBlueprintCatalog] Aborted: missing gameplay prefab '{missingPrefab}'.";
            return false;
        }

        var openStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (openStage != null && openStage.assetPath != null
            && openStage.assetPath.StartsWith(RunnerLevelsFolder, StringComparison.OrdinalIgnoreCase))
        {
            StageUtility.GoToMainStage();
        }

        MazeApplyService.EnsureFolderRecursive(RunnerLevelsFolder);

        int wallLayer = LayerMask.NameToLayer("Wall");
        sb.AppendLine($"[RunnerRoomBlueprintCatalog] Baked {Specs.Length}/{Specs.Length} Four-Way {ExpectedWidth}x{ExpectedHeight} Runner Rooms cleanly:");

        // Phase C: Stamp geometry and instantiate authored gameplay entities + SpawnNodes.
        for (int i = 0; i < Specs.Length; i++)
        {
            RunnerRoomSpec spec = Specs[i];
            RunnerBlueprintValidationReport vr = validationReports[i];
            MazeGrid baseGrid = ParseBaseGrid(in spec);
            string outPath = GetPrefabPath(spec);

            GameObject tempRoot = PrefabUtility.LoadPrefabContents(RunnerAssetBootstrap.RoomShellPrefabPath);
            try
            {
                if (tempRoot == null)
                {
                    report = $"[RunnerRoomBlueprintCatalog] Failed to load shell prefab at '{RunnerAssetBootstrap.RoomShellPrefabPath}'.";
                    return false;
                }

                tempRoot.name = Path.GetFileNameWithoutExtension(spec.PrefabFileName);
                tempRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                tempRoot.transform.localScale = Vector3.one;

                RunnerRoomController ctrl = tempRoot.GetComponent<RunnerRoomController>();
                ctrl.StampProceduralGrid(baseGrid, wallTile, bgTile, spec.EntryDirection, spec.ExitDirection);
                ctrl.DisableStoryExitInsideRunner();
                MazeApplyService.RefreshTilemapPhysics(ctrl.WallTilemap);

                if (!BakeEntitiesUnderRoom(tempRoot, in spec, in prefabs, wallLayer, out string bakeErr))
                {
                    report = $"[RunnerRoomBlueprintCatalog] Failed baking entities for '{spec.PrefabFileName}': {bakeErr}";
                    return false;
                }

                ctrl.RefreshLevelRootCaches();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, outPath, out bool ok);
                if (!ok || saved == null)
                {
                    report = $"[RunnerRoomBlueprintCatalog] SaveAsPrefabAsset failed for '{outPath}'.";
                    return false;
                }

                sb.AppendLine($"  L{spec.RoomIndex:D2} {spec.PrefabFileName} (T{spec.Tier} {spec.EntryDirection}->{spec.ExitDirection}) | {vr.Summary}");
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

    private struct GameplayPrefabRefs
    {
        public GameObject Hazard;
        public GameObject OverloadedFloor;
        public GameObject PulseLaser;
        public GameObject SentinelDrone;
        public GameObject Brake;
        public GameObject Brittle;
        public GameObject CircuitSwitch;
        public GameObject Coin;
        public GameObject Cracked;
        public GameObject EnergyGate;
        public GameObject FailingTile;
        public GameObject GravityBlock;
        public GameObject VectorLauncher;
        public GameObject VectorPad;
        public GameObject Wedge;
    }

    private static GameplayPrefabRefs LoadRequiredGameplayPrefabs(out string missingPath)
    {
        missingPath = null;
        GameObject Load(string p, ref string missing)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null && string.IsNullOrEmpty(missing))
                missing = p;
            return go;
        }

        return new GameplayPrefabRefs
        {
            Hazard          = Load(PrefabHazard, ref missingPath),
            OverloadedFloor = Load(PrefabOverloadedFloor, ref missingPath),
            PulseLaser      = Load(PrefabPulseLaser, ref missingPath),
            SentinelDrone   = Load(PrefabSentinelDrone, ref missingPath),
            Brake           = Load(PrefabBrake, ref missingPath),
            Brittle         = Load(PrefabBrittle, ref missingPath),
            CircuitSwitch   = Load(PrefabCircuitSwitch, ref missingPath),
            Coin            = Load(PrefabCoin, ref missingPath),
            Cracked         = Load(PrefabCracked, ref missingPath),
            EnergyGate      = Load(PrefabEnergyGate, ref missingPath),
            FailingTile     = Load(PrefabFailingTile, ref missingPath),
            GravityBlock    = Load(PrefabGravityBlock, ref missingPath),
            VectorLauncher  = Load(PrefabVectorLauncher, ref missingPath),
            VectorPad       = Load(PrefabVectorPad, ref missingPath),
            Wedge           = Load(PrefabWedge, ref missingPath),
        };
    }

    private static bool BakeEntitiesUnderRoom(
        GameObject roomRoot,
        in RunnerRoomSpec spec,
        in GameplayPrefabRefs prefabs,
        int wallLayer,
        out string error)
    {
        error = null;

        // Clean any leftover containers if shell ever had them
        RemoveChildIfExists(roomRoot.transform, "Collectibles");
        RemoveChildIfExists(roomRoot.transform, "Hazards");
        RemoveChildIfExists(roomRoot.transform, "Mechanics");
        RemoveChildIfExists(roomRoot.transform, "SpawnNodes");

        Transform collectiblesParent = CreateContainer(roomRoot.transform, "Collectibles");
        Transform hazardsParent      = CreateContainer(roomRoot.transform, "Hazards");
        Transform mechanicsParent    = CreateContainer(roomRoot.transform, "Mechanics");
        Transform spawnNodesParent   = CreateContainer(roomRoot.transform, "SpawnNodes");

        var linkTargets = new Dictionary<string, MonoBehaviour>(StringComparer.Ordinal);
        int coinIdx = 0, vaultIdx = 0, hazardIdx = 0, laserIdx = 0, overloadIdx = 0, droneIdx = 0;
        int mechIdx = 0, gateIdx = 0, switchIdx = 0, launcherIdx = 0;

        int height = spec.Rows.Length;
        int width = spec.Rows[0].Length;

        // 1. ASCII tokens (bottom-up gy)
        for (int gy = 0; gy < height; gy++)
        {
            string line = spec.Rows[height - 1 - gy];
            for (int gx = 0; gx < width; gx++)
            {
                char ch = line[gx];
                if (ch == '#' || ch == '.' || ch == 'S' || ch == 'E')
                    continue;

                Vector3 worldPos = CellCenter(gx, gy);
                switch (ch)
                {
                    case 'c':
                    {
                        GameObject go = SpawnPrefab(prefabs.Coin, collectiblesParent, $"Coin_{++coinIdx:D2}", worldPos);
                        SetCoinValue(go, 1);
                        break;
                    }
                    case 'V':
                    {
                        GameObject go = SpawnPrefab(prefabs.Coin, collectiblesParent, $"VaultCoin_{++vaultIdx:D2}", worldPos);
                        SetCoinValue(go, 5);
                        break;
                    }
                    case 'X':
                        SpawnPrefab(prefabs.Hazard, hazardsParent, $"Hazard_{++hazardIdx:D2}", worldPos);
                        break;
                    case 'K':
                    {
                        GameObject go = SpawnPrefab(prefabs.Cracked, mechanicsParent, $"CrackedBlock_{++mechIdx:D2}", worldPos);
                        if (wallLayer >= 0) go.layer = wallLayer;
                        BoxCollider2D box = go.GetComponent<BoxCollider2D>();
                        if (box != null)
                        {
                            box.isTrigger = false;
                            box.size = new Vector2(0.97f, 0.97f);
                        }
                        break;
                    }
                    case 'B':
                        SpawnPrefab(prefabs.Brake, mechanicsParent, $"BrakeTile_{++mechIdx:D2}", worldPos);
                        break;
                    case 'b':
                        SpawnPrefab(prefabs.Brittle, mechanicsParent, $"BrittleFloor_{++mechIdx:D2}", worldPos);
                        break;
                    case 'f':
                        SpawnPrefab(prefabs.FailingTile, mechanicsParent, $"FailingTile_{++mechIdx:D2}", worldPos);
                        break;
                    case 'G':
                        SpawnPrefab(prefabs.GravityBlock, mechanicsParent, $"GravityBlock_{++mechIdx:D2}", worldPos);
                        break;
                    case '/':
                    case '\\':
                    {
                        bool isBackslash = ch == '\\';
                        GameObject go = SpawnPrefab(prefabs.Wedge, mechanicsParent,
                            isBackslash ? $"Wedge_Backslash_{++mechIdx:D2}" : $"Wedge_Slash_{++mechIdx:D2}",
                            worldPos);
                        DeflectionWedge wedge = go.GetComponent<DeflectionWedge>();
                        if (wedge != null)
                        {
                            var so = new SerializedObject(wedge);
                            SerializedProperty facingProp = so.FindProperty("facing");
                            if (facingProp != null)
                            {
                                facingProp.enumValueIndex = (int)(isBackslash ? WedgeFacing.Backslash : WedgeFacing.Slash);
                                so.ApplyModifiedPropertiesWithoutUndo();
                            }
                        }
                        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>(true);
                        if (sr != null)
                            sr.flipX = isBackslash;
                        break;
                    }
                    case '^':
                    case 'v':
                    case '<':
                    case '>':
                    {
                        CardinalDirection dir = ch switch
                        {
                            '^' => CardinalDirection.Up,
                            'v' => CardinalDirection.Down,
                            '<' => CardinalDirection.Left,
                            _   => CardinalDirection.Right,
                        };
                        GameObject go = SpawnPrefab(prefabs.VectorPad, mechanicsParent, $"VectorPad_{++mechIdx:D2}", worldPos);
                        ConfigureVectorPad(go, dir);
                        break;
                    }
                    default:
                        error = $"Unknown ASCII token '{ch}' at ({gx},{gy}).";
                        return false;
                }
            }
        }

        // Optional explicit VectorPad specs
        if (spec.VectorPads != null)
        {
            for (int i = 0; i < spec.VectorPads.Length; i++)
            {
                RunnerVectorPadSpec vp = spec.VectorPads[i];
                GameObject go = SpawnPrefab(prefabs.VectorPad, mechanicsParent, $"VectorPad_{++mechIdx:D2}", CellCenter(vp.Cell.x, vp.Cell.y));
                ConfigureVectorPad(go, vp.Direction);
            }
        }

        // 2. Drones (SentinelDronePatrol)
        if (spec.Drones != null)
        {
            for (int i = 0; i < spec.Drones.Length; i++)
            {
                RunnerDroneSpec d = spec.Drones[i];
                GameObject go = SpawnPrefab(prefabs.SentinelDrone, hazardsParent, $"SentinelDrone_{++droneIdx:D2}", CellCenter(d.Origin.x, d.Origin.y));
                SentinelDronePatrol patrol = go.GetComponent<SentinelDronePatrol>();
                if (patrol == null)
                {
                    error = $"SentinelDrone.prefab missing SentinelDronePatrol component.";
                    return false;
                }
                var so = new SerializedObject(patrol);
                so.FindProperty("patrolMode").enumValueIndex = (int)d.PatrolMode;
                SerializedProperty wtProp = so.FindProperty("waypointTransforms");
                if (wtProp != null) wtProp.arraySize = 0;
                SerializedProperty offsetsProp = so.FindProperty("waypointCellOffsets");
                offsetsProp.arraySize = 2;
                offsetsProp.GetArrayElementAtIndex(0).vector2IntValue = Vector2Int.zero;
                offsetsProp.GetArrayElementAtIndex(1).vector2IntValue = d.EndOffset;
                so.FindProperty("cellsPerSecond").floatValue = Mathf.Max(0.1f, d.CellsPerSecond);
                so.FindProperty("waitPerWaypoint").floatValue = Mathf.Max(0f, d.WaitPerWaypoint);
                so.FindProperty("startDelay").floatValue = Mathf.Max(0f, d.StartDelay);
                so.FindProperty("cellSize").floatValue = 1f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 3. PulseLasers (HazardActivation: TimedCycle or SwitchControlled)
        if (spec.Lasers != null)
        {
            for (int i = 0; i < spec.Lasers.Length; i++)
            {
                RunnerLaserSpec l = spec.Lasers[i];
                GameObject go = SpawnPrefab(prefabs.PulseLaser, hazardsParent, $"PulseLaser_{++laserIdx:D2}", CellCenter(l.Cell.x, l.Cell.y));
                HazardActivation ha = go.GetComponent<HazardActivation>();
                if (ha == null)
                {
                    error = "PulseLaser.prefab missing HazardActivation component.";
                    return false;
                }
                var so = new SerializedObject(ha);
                so.FindProperty("mode").enumValueIndex = (int)l.Mode;
                so.FindProperty("poweredByDefault").boolValue = l.PoweredByDefault;
                so.FindProperty("invertSwitchPower").boolValue = l.InvertSwitchPower;
                so.FindProperty("phaseOffset").floatValue = l.PhaseOffset;
                if (l.InactiveDuration > 0f) so.FindProperty("inactiveDuration").floatValue = l.InactiveDuration;
                if (l.WarningDuration >= 0f) so.FindProperty("warningDuration").floatValue = l.WarningDuration;
                if (l.ActiveDuration > 0f) so.FindProperty("activeDuration").floatValue = l.ActiveDuration;
                so.ApplyModifiedPropertiesWithoutUndo();

                if (!string.IsNullOrEmpty(l.LinkId))
                    linkTargets[l.LinkId] = ha;
            }
        }

        // 4. OverloadedFloors (HazardActivation: TimedCycle or SkateVelocityGate)
        if (spec.Overloads != null)
        {
            for (int i = 0; i < spec.Overloads.Length; i++)
            {
                RunnerOverloadSpec o = spec.Overloads[i];
                GameObject go = SpawnPrefab(prefabs.OverloadedFloor, hazardsParent, $"OverloadedFloor_{++overloadIdx:D2}", CellCenter(o.Cell.x, o.Cell.y));
                HazardActivation ha = go.GetComponent<HazardActivation>();
                if (ha == null)
                {
                    error = "OverloadedFloor.prefab missing HazardActivation component.";
                    return false;
                }
                var so = new SerializedObject(ha);
                so.FindProperty("mode").enumValueIndex = (int)o.Mode;
                so.FindProperty("poweredByDefault").boolValue = true;
                so.FindProperty("invertSwitchPower").boolValue = false;
                so.FindProperty("phaseOffset").floatValue = o.PhaseOffset;
                if (o.InactiveDuration > 0f) so.FindProperty("inactiveDuration").floatValue = o.InactiveDuration;
                if (o.WarningDuration >= 0f) so.FindProperty("warningDuration").floatValue = o.WarningDuration;
                if (o.ActiveDuration > 0f) so.FindProperty("activeDuration").floatValue = o.ActiveDuration;
                so.FindProperty("minimumSafeTier").enumValueIndex = (int)o.MinimumSafeTier;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 5. EnergyGates (registered into linkTargets before Switches)
        if (spec.Gates != null)
        {
            for (int i = 0; i < spec.Gates.Length; i++)
            {
                RunnerGateSpec gt = spec.Gates[i];
                GameObject go = SpawnPrefab(prefabs.EnergyGate, mechanicsParent, $"EnergyGate_{++gateIdx:D2}", CellCenter(gt.Cell.x, gt.Cell.y));
                EnergyGate gate = go.GetComponent<EnergyGate>();
                if (gate == null)
                {
                    error = "EnergyGate.prefab missing EnergyGate component.";
                    return false;
                }
                var so = new SerializedObject(gate);
                so.FindProperty("defaultOpen").boolValue = gt.DefaultOpen;
                so.FindProperty("invertPower").boolValue = gt.InvertPower;
                so.ApplyModifiedPropertiesWithoutUndo();

                if (!string.IsNullOrEmpty(gt.LinkId))
                    linkTargets[gt.LinkId] = gate;
            }
        }

        // 6. VectorLaunchers (snapLandingToGridCell = true, autoDirectionFromLanding = true, exact LandingTarget world pos)
        if (spec.Launchers != null)
        {
            for (int i = 0; i < spec.Launchers.Length; i++)
            {
                RunnerLauncherSpec lc = spec.Launchers[i];
                Vector3 originPos = CellCenter(lc.Cell.x, lc.Cell.y);
                Vector3 expectedLanding = CellCenter(lc.LandingCell.x, lc.LandingCell.y);
                GameObject go = SpawnPrefab(prefabs.VectorLauncher, mechanicsParent, $"VectorLauncher_{++launcherIdx:D2}", originPos);
                VectorLauncher launcher = go.GetComponent<VectorLauncher>();
                if (launcher == null || launcher.LandingTarget == null)
                {
                    error = "VectorLauncher.prefab missing VectorLauncher component or LandingTarget child.";
                    return false;
                }

                var so = new SerializedObject(launcher);
                so.FindProperty("snapLandingToGridCell").boolValue = true;
                so.FindProperty("autoDirectionFromLanding").boolValue = true;
                so.FindProperty("launchTier").enumValueIndex = (int)lc.LaunchTier;
                so.FindProperty("phaseSpeedMultiplier").floatValue = lc.PhaseSpeedMultiplier > 0f ? lc.PhaseSpeedMultiplier : 1.6f;
                so.ApplyModifiedPropertiesWithoutUndo();

                launcher.LandingTarget.position = expectedLanding;
                launcher.ApplyVisualRotation();

                // Verify ApplyVisualRotation() preserved world position of LandingTarget
                if ((launcher.LandingTarget.position - expectedLanding).sqrMagnitude > 0.0001f)
                {
                    launcher.LandingTarget.position = expectedLanding;
                    error = $"VectorLauncher at {lc.Cell} drifted LandingTarget after ApplyVisualRotation (got {launcher.LandingTarget.position}, expected {expectedLanding}).";
                    return false;
                }
            }
        }

        // 7. CircuitSwitches (wired to EnergyGate / SwitchControlled PulseLaser targets)
        if (spec.Switches != null)
        {
            for (int i = 0; i < spec.Switches.Length; i++)
            {
                RunnerSwitchSpec sw = spec.Switches[i];
                GameObject go = SpawnPrefab(prefabs.CircuitSwitch, mechanicsParent, $"CircuitSwitch_{++switchIdx:D2}", CellCenter(sw.Cell.x, sw.Cell.y));
                CircuitSwitch circuitSwitch = go.GetComponent<CircuitSwitch>();
                if (circuitSwitch == null)
                {
                    error = "CircuitSwitch.prefab missing CircuitSwitch component.";
                    return false;
                }

                var so = new SerializedObject(circuitSwitch);
                so.FindProperty("mode").enumValueIndex = (int)sw.Mode;
                SerializedProperty targetsProp = so.FindProperty("targets");
                int targetCount = sw.TargetLinkIds != null ? sw.TargetLinkIds.Length : 0;
                targetsProp.arraySize = targetCount;
                for (int t = 0; t < targetCount; t++)
                {
                    string tid = sw.TargetLinkIds[t];
                    if (string.IsNullOrEmpty(tid) || !linkTargets.TryGetValue(tid, out MonoBehaviour targetMb) || targetMb == null)
                    {
                        error = $"CircuitSwitch at {sw.Cell} references missing link target '{tid}'.";
                        return false;
                    }
                    targetsProp.GetArrayElementAtIndex(t).objectReferenceValue = targetMb;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 8. RunnerSpawnNode variance anchors
        if (spec.SpawnNodes != null)
        {
            for (int i = 0; i < spec.SpawnNodes.Length; i++)
            {
                RunnerSpawnNodeSpec sn = spec.SpawnNodes[i];
                var nodeGo = new GameObject(string.IsNullOrWhiteSpace(sn.NodeName) ? $"SpawnNode_{i + 1:D2}" : sn.NodeName);
                nodeGo.transform.SetParent(spawnNodesParent, false);
                nodeGo.transform.position = CellCenter(sn.Cell.x, sn.Cell.y);

                RunnerSpawnNode node = nodeGo.AddComponent<RunnerSpawnNode>();
                node.allowedCategory = sn.AllowedCategory;
                node.activationChance = Mathf.Clamp01(sn.ActivationChance);
                node.forceWhenRoomEventTriggers = false;
                node.overrideCoinValue = sn.OverrideCoinValue;
                node.useDronePatrolOverride = sn.UseDronePatrolOverride;
                node.dronePatrolOffset = sn.DronePatrolOffset;
                node.droneSpeedOverride = sn.DroneSpeedOverride;
                node.droneStartDelayOverride = sn.DroneStartDelayOverride;
                node.useHazardConfigOverride = sn.UseHazardConfigOverride;
                node.hazardModeOverride = sn.HazardModeOverride;
                node.hazardPhaseOffsetOverride = sn.HazardPhaseOffsetOverride;
                node.hazardMinSafeTierOverride = sn.HazardMinSafeTierOverride;
                node.useVectorPadDirectionOverride = sn.UseVectorPadDirectionOverride;
                node.vectorPadDirectionOverride = sn.VectorPadDirectionOverride;

                if (sn.PrefabPaths != null && sn.PrefabPaths.Length > 0)
                {
                    var loaded = new List<GameObject>(sn.PrefabPaths.Length);
                    for (int p = 0; p < sn.PrefabPaths.Length; p++)
                    {
                        GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(sn.PrefabPaths[p]);
                        if (pf != null) loaded.Add(pf);
                    }
                    node.prefabOverrides = loaded.ToArray();
                }
            }
        }

        if (collectiblesParent.childCount == 0) UnityEngine.Object.DestroyImmediate(collectiblesParent.gameObject);
        if (hazardsParent.childCount == 0) UnityEngine.Object.DestroyImmediate(hazardsParent.gameObject);
        if (mechanicsParent.childCount == 0) UnityEngine.Object.DestroyImmediate(mechanicsParent.gameObject);
        if (spawnNodesParent.childCount == 0) UnityEngine.Object.DestroyImmediate(spawnNodesParent.gameObject);

        return true;
    }

    private static Vector3 CellCenter(int gx, int gy) => new Vector3(gx + 0.5f, gy + 0.5f, 0f);

    private static Transform CreateContainer(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        return go.transform;
    }

    private static void RemoveChildIfExists(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);
    }

    private static GameObject SpawnPrefab(GameObject prefab, Transform parent, string name, Vector3 worldPos)
    {
        GameObject go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (go != null)
        {
            go.name = name;
            go.transform.position = worldPos;
        }
        return go;
    }

    private static void SetCoinValue(GameObject coinGo, int value)
    {
        if (coinGo == null) return;
        Collectible c = coinGo.GetComponent<Collectible>();
        if (c == null) return;
        var so = new SerializedObject(c);
        SerializedProperty valProp = so.FindProperty("value");
        if (valProp != null)
        {
            valProp.intValue = Mathf.Max(1, value);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        c.SetValue(value);
    }

    private static void ConfigureVectorPad(GameObject padGo, CardinalDirection dir)
    {
        if (padGo == null) return;
        VectorPad pad = padGo.GetComponent<VectorPad>();
        if (pad == null) return;
        var so = new SerializedObject(pad);
        SerializedProperty dirProp = so.FindProperty("direction");
        if (dirProp != null)
        {
            dirProp.enumValueIndex = (int)dir;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        pad.SetDirection(dir);
    }
}
