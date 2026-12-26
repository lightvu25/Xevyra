using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Detailed validation report emitted by <see cref="RunnerBlueprintValidator.Validate"/>.
/// </summary>
public struct RunnerBlueprintValidationReport
{
    public bool IsValid;
    public List<string> Errors;
    public List<string> Warnings;
    public int Width;
    public int Height;
    public int WalkableCells;
    public int OneWideCorridorCells;
    public float CorridorPercent;
    public int ReachableStates;
    public int WinStates;
    public int SoftLockCount;
    public int ShortestMoves;
    public int CoinsTotal;
    public int CoinsReachable;
    public int VaultCoinsTotal;
    public int SpawnNodeCount;
    public float FloorCoverageRatio;
    public string Summary;
}

/// <summary>
/// Dedicated stateful bake-time validator for curated 4-way <c>17x23</c> Maze Runner rooms.
/// Enforces perpendicular <see cref="SentinelDronePatrol"/> crossings (Gate 7A) and zero resting stops
/// on drone spans (Gate 5B), alongside <see cref="PlayerMovement"/> parity for <see cref="CrackedBlock"/>
/// (<c>KineticRam &gt;= 5</c>), <see cref="BrakeTile"/>, <see cref="GravityBlock"/>, <see cref="DeflectionWedge"/>,
/// <see cref="VectorPad"/>, <see cref="VectorLauncher"/>, <see cref="CircuitSwitch"/> links, and
/// <see cref="HazardActivation"/> modes.
/// </summary>
public static class RunnerBlueprintValidator
{
    private const int MaxRedirectsPerSlide = 8;
    private const int MaxStepsPerSlide = 64;

    private readonly struct SolverState : IEquatable<SolverState>
    {
        public readonly Vector2Int Pos;
        public readonly int CrackedMask;
        public readonly int SwitchMask;

        public SolverState(Vector2Int pos, int crackedMask, int switchMask)
        {
            Pos = pos;
            CrackedMask = crackedMask;
            SwitchMask = switchMask;
        }

        public bool Equals(SolverState other) =>
            Pos == other.Pos && CrackedMask == other.CrackedMask && SwitchMask == other.SwitchMask;

        public override bool Equals(object obj) => obj is SolverState other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Pos.x * 73856093 ^ Pos.y * 19349663;
                hash = (hash * 397) ^ CrackedMask;
                hash = (hash * 397) ^ SwitchMask;
                return hash;
            }
        }
    }

    private struct SlideOutcome
    {
        public SolverState NextState;
        public bool IsLethal;
        public bool HitError;
    }

    private readonly struct TraversedStep
    {
        public readonly Vector2Int Cell;
        public readonly CardinalDirection Dir;

        public TraversedStep(Vector2Int cell, CardinalDirection dir)
        {
            Cell = cell;
            Dir = dir;
        }
    }

    private readonly struct DroneSpanInfo
    {
        public readonly int Index;
        public readonly string Label;
        public readonly HashSet<Vector2Int> SpanCells;
        public readonly List<Vector2Int> OrderedCells;
        public readonly bool IsHorizontal;

        public DroneSpanInfo(
            int index,
            string label,
            HashSet<Vector2Int> spanCells,
            List<Vector2Int> orderedCells,
            bool isHorizontal)
        {
            Index = index;
            Label = label;
            SpanCells = spanCells;
            OrderedCells = orderedCells;
            IsHorizontal = isHorizontal;
        }
    }

    public static bool Validate(
        in RunnerRoomBlueprintCatalog.RunnerRoomSpec spec,
        out RunnerBlueprintValidationReport report)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        report = new RunnerBlueprintValidationReport
        {
            Errors = errors,
            Warnings = warnings,
            ShortestMoves = -1,
        };

        // Gate 1: Dimensions & rows sanity
        if (spec.Rows == null || spec.Rows.Length != RunnerRoomBlueprintCatalog.ExpectedHeight)
        {
            report.Errors.Add($"Gate 1: Expected height {RunnerRoomBlueprintCatalog.ExpectedHeight}, got {spec.Rows?.Length ?? 0}.");
            FinalizeSummary(in spec, ref report);
            return false;
        }

        int height = spec.Rows.Length;
        int width = spec.Rows[0] != null ? spec.Rows[0].Length : 0;
        report.Width = width;
        report.Height = height;

        if (width != RunnerRoomBlueprintCatalog.ExpectedWidth || height != RunnerRoomBlueprintCatalog.ExpectedHeight)
        {
            report.Errors.Add($"Gate 1: Expected {RunnerRoomBlueprintCatalog.ExpectedWidth}x{RunnerRoomBlueprintCatalog.ExpectedHeight}, got {width}x{height}.");
            FinalizeSummary(in spec, ref report);
            return false;
        }

        var walls = new bool[width, height];
        Vector2Int? spawn = null;
        Vector2Int? exit = null;

        var coins = new HashSet<Vector2Int>();
        var vaultCoins = new HashSet<Vector2Int>();
        var hazards = new HashSet<Vector2Int>();
        var crackedIndex = new Dictionary<Vector2Int, int>();
        var brakes = new HashSet<Vector2Int>();
        var gravities = new HashSet<Vector2Int>();
        var wedges = new Dictionary<Vector2Int, WedgeFacing>();
        var brittles = new HashSet<Vector2Int>();
        var failings = new HashSet<Vector2Int>();
        var vectorPads = new Dictionary<Vector2Int, CardinalDirection>();

        var occupied = new Dictionary<Vector2Int, string>();

        bool TryClaim(Vector2Int cell, string label)
        {
            if (cell.x < 0 || cell.x >= width || cell.y < 0 || cell.y >= height || walls[cell.x, cell.y])
            {
                errors.Add($"Entity '{label}' at {cell} is not on an in-bounds Floor cell.");
                return false;
            }
            if (occupied.TryGetValue(cell, out string existing))
            {
                errors.Add($"Overlap at {cell}: '{existing}' and '{label}'.");
                return false;
            }
            occupied[cell] = label;
            return true;
        }

        for (int r = 0; r < height; r++)
        {
            string line = spec.Rows[r];
            if (line == null || line.Length != width)
            {
                report.Errors.Add($"Gate 1: Row {r} has length {line?.Length ?? 0}, expected {width}.");
                FinalizeSummary(in spec, ref report);
                return false;
            }

            int gy = height - 1 - r;
            for (int gx = 0; gx < width; gx++)
            {
                char ch = line[gx];
                var cell = new Vector2Int(gx, gy);
                if (ch == '#')
                {
                    walls[gx, gy] = true;
                    continue;
                }

                switch (ch)
                {
                    case '.': break;
                    case 'S':
                        if (spawn.HasValue) report.Errors.Add($"Multiple StartNode 'S' markers ({spawn.Value} and {cell}).");
                        spawn = cell;
                        TryClaim(cell, "StartNode");
                        break;
                    case 'E':
                        if (exit.HasValue) report.Errors.Add($"Multiple GoalNode 'E' markers ({exit.Value} and {cell}).");
                        exit = cell;
                        TryClaim(cell, "GoalNode");
                        break;
                    case 'c':
                        coins.Add(cell);
                        TryClaim(cell, "Coin");
                        break;
                    case 'V':
                        vaultCoins.Add(cell);
                        TryClaim(cell, "VaultCoin");
                        break;
                    case 'X':
                        hazards.Add(cell);
                        TryClaim(cell, "Hazard");
                        break;
                    case 'K':
                        if (crackedIndex.Count >= 31)
                            report.Errors.Add("Validator supports at most 31 CrackedBlocks per room.");
                        else
                            crackedIndex[cell] = crackedIndex.Count;
                        TryClaim(cell, "CrackedBlock");
                        break;
                    case 'B':
                        brakes.Add(cell);
                        TryClaim(cell, "BrakeTile");
                        break;
                    case 'b':
                        brittles.Add(cell);
                        TryClaim(cell, "BrittleFloor");
                        break;
                    case 'f':
                        failings.Add(cell);
                        TryClaim(cell, "FailingTile");
                        break;
                    case 'G':
                        gravities.Add(cell);
                        TryClaim(cell, "GravityBlock");
                        break;
                    case '/':
                        wedges[cell] = WedgeFacing.Slash;
                        TryClaim(cell, "WedgeSlash");
                        break;
                    case '\\':
                        wedges[cell] = WedgeFacing.Backslash;
                        TryClaim(cell, "WedgeBackslash");
                        break;
                    case '^':
                        vectorPads[cell] = CardinalDirection.Up;
                        TryClaim(cell, "VectorPadUp");
                        break;
                    case 'v':
                        vectorPads[cell] = CardinalDirection.Down;
                        TryClaim(cell, "VectorPadDown");
                        break;
                    case '<':
                        vectorPads[cell] = CardinalDirection.Left;
                        TryClaim(cell, "VectorPadLeft");
                        break;
                    case '>':
                        vectorPads[cell] = CardinalDirection.Right;
                        TryClaim(cell, "VectorPadRight");
                        break;
                    default:
                        report.Errors.Add($"Unsupported ASCII token '{ch}' at {cell}.");
                        break;
                }
            }
        }

        // Gate 1 (outer border closed '#')
        for (int x = 0; x < width; x++)
        {
            if (!walls[x, 0] || !walls[x, height - 1])
            {
                report.Errors.Add($"Gate 1: Outer horizontal border is open at x={x}.");
                break;
            }
        }
        for (int y = 0; y < height; y++)
        {
            if (!walls[0, y] || !walls[width - 1, y])
            {
                report.Errors.Add($"Gate 1: Outer vertical border is open at y={y}.");
                break;
            }
        }

        // Gate 2: Clean border portals
        if (!spawn.HasValue || !exit.HasValue || spawn.Value == exit.Value)
        {
            report.Errors.Add("Gate 2: Room must contain distinct StartNode 'S' and GoalNode 'E'.");
            FinalizeSummary(in spec, ref report);
            return false;
        }

        CardinalDirection entryOutward = Opposite(spec.EntryDirection);
        CardinalDirection exitOutward = spec.ExitDirection;
        if (!IsCleanBorderPortal(walls, width, height, spawn.Value, entryOutward))
            report.Errors.Add($"Gate 2: StartNode {spawn.Value} is not a clean wallDepth=1 flanked border portal for entry={spec.EntryDirection} (out={entryOutward}).");
        if (!IsCleanBorderPortal(walls, width, height, exit.Value, exitOutward))
            report.Errors.Add($"Gate 2: GoalNode {exit.Value} is not a clean wallDepth=1 flanked border portal for exit={spec.ExitDirection} (out={exitOutward}).");

        // Collect array-declared entities
        var vectorPadSpecs = spec.VectorPads ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerVectorPadSpec>();
        var drones = spec.Drones ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerDroneSpec>();
        var lasers = spec.Lasers ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerLaserSpec>();
        var overloads = spec.Overloads ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerOverloadSpec>();
        var launchers = spec.Launchers ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerLauncherSpec>();
        var gates = spec.Gates ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerGateSpec>();
        var switches = spec.Switches ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerSwitchSpec>();
        var spawnNodes = spec.SpawnNodes ?? Array.Empty<RunnerRoomBlueprintCatalog.RunnerSpawnNodeSpec>();

        for (int i = 0; i < vectorPadSpecs.Length; i++)
        {
            var vp = vectorPadSpecs[i];
            vectorPads[vp.Cell] = vp.Direction;
            TryClaim(vp.Cell, $"VectorPadSpec[{i}]");
        }

        var laserByCell = new Dictionary<Vector2Int, int>();
        var laserById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < lasers.Length; i++)
        {
            TryClaim(lasers[i].Cell, $"PulseLaser[{i}]");
            laserByCell[lasers[i].Cell] = i;
            string lid = lasers[i].LinkId;
            if (!string.IsNullOrEmpty(lid) && !laserById.TryAdd(lid, i))
                report.Errors.Add($"Gate 8: Duplicate PulseLaser LinkId '{lid}'.");
        }

        var overloadByCell = new Dictionary<Vector2Int, int>();
        for (int i = 0; i < overloads.Length; i++)
        {
            TryClaim(overloads[i].Cell, $"OverloadedFloor[{i}]");
            overloadByCell[overloads[i].Cell] = i;
        }

        var launcherByCell = new Dictionary<Vector2Int, int>();
        for (int i = 0; i < launchers.Length; i++)
        {
            TryClaim(launchers[i].Cell, $"VectorLauncher[{i}]");
            launcherByCell[launchers[i].Cell] = i;
        }

        var gateByCell = new Dictionary<Vector2Int, int>();
        var gateById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < gates.Length; i++)
        {
            TryClaim(gates[i].Cell, $"EnergyGate[{i}]");
            gateByCell[gates[i].Cell] = i;
            string lid = gates[i].LinkId;
            if (!string.IsNullOrEmpty(lid))
            {
                if (laserById.ContainsKey(lid))
                    report.Errors.Add($"Gate 8: LinkId '{lid}' cannot be shared between EnergyGate and PulseLaser.");
                if (!gateById.TryAdd(lid, i))
                    report.Errors.Add($"Gate 8: Duplicate EnergyGate LinkId '{lid}'.");
            }
        }

        var switchByCell = new Dictionary<Vector2Int, int>();
        for (int i = 0; i < switches.Length; i++)
        {
            if (i >= 31)
            {
                report.Errors.Add("Validator supports at most 31 CircuitSwitches per room.");
                continue;
            }
            TryClaim(switches[i].Cell, $"CircuitSwitch[{i}]");
            switchByCell[switches[i].Cell] = i;
        }

        // VectorPad direction sanity (Gate 8 extension)
        foreach (var kvp in vectorPads)
        {
            Vector2Int nxt = kvp.Key + ToStep(kvp.Value);
            if (!InBounds(nxt, width, height) || walls[nxt.x, nxt.y])
                report.Errors.Add($"Gate 8: VectorPad at {kvp.Key} pointing {kvp.Value} faces wall/OOB {nxt}.");
        }

        // Gate 8: Launchers & Switches polarity
        for (int i = 0; i < launchers.Length; i++)
        {
            var lc = launchers[i];
            if (!InBounds(lc.LandingCell, width, height) || walls[lc.LandingCell.x, lc.LandingCell.y])
                report.Errors.Add($"Gate 8: VectorLauncher[{i}] landing {lc.LandingCell} is wall or out-of-bounds.");
            if (lc.LandingCell == lc.Cell || lc.LandingCell == spawn.Value)
                report.Errors.Add($"Gate 8: VectorLauncher[{i}] landing {lc.LandingCell} cannot equal launcher cell or StartNode.");
            int ldx = lc.LandingCell.x - lc.Cell.x;
            int ldy = lc.LandingCell.y - lc.Cell.y;
            if (ldx != 0 && ldy != 0)
                report.Errors.Add($"Gate 8: VectorLauncher[{i}] landing offset ({ldx},{ldy}) cannot be diagonal.");
        }

        for (int i = 0; i < switches.Length; i++)
        {
            var sw = switches[i];
            if (sw.TargetLinkIds == null || sw.TargetLinkIds.Length == 0)
            {
                report.Errors.Add($"Gate 8: CircuitSwitch[{i}] at {sw.Cell} has zero targets.");
                continue;
            }
            for (int t = 0; t < sw.TargetLinkIds.Length; t++)
            {
                string tid = sw.TargetLinkIds[t];
                if (!string.IsNullOrEmpty(tid) && gateById.TryGetValue(tid, out int gi))
                {
                    var gt = gates[gi];
                    if (sw.Mode == SwitchMode.OneShotPowerOn && (gt.DefaultOpen || gt.InvertPower))
                        report.Errors.Add($"Gate 8: Polarity mismatch — OneShotPowerOn switch '{sw.Cell}' targets EnergyGate '{tid}' with defaultOpen={gt.DefaultOpen}, invertPower={gt.InvertPower}.");
                    else if (sw.Mode == SwitchMode.OneShotPowerOff && (!gt.DefaultOpen || gt.InvertPower))
                        report.Errors.Add($"Gate 8: No-op pairing — OneShotPowerOff switch '{sw.Cell}' targets EnergyGate '{tid}' with defaultOpen={gt.DefaultOpen}, invertPower={gt.InvertPower}.");
                }
                else if (!string.IsNullOrEmpty(tid) && laserById.TryGetValue(tid, out int li))
                {
                    var las = lasers[li];
                    if (las.Mode != HazardActivationMode.SwitchControlled)
                        report.Errors.Add($"Gate 8: CircuitSwitch '{sw.Cell}' targets non-SwitchControlled PulseLaser '{tid}'.");
                    if (sw.Mode == SwitchMode.OneShotPowerOff && (!las.PoweredByDefault || las.InvertSwitchPower))
                        report.Errors.Add($"Gate 8: Polarity mismatch — OneShotPowerOff switch '{sw.Cell}' targets PulseLaser '{tid}' with poweredByDefault={las.PoweredByDefault}, invertSwitchPower={las.InvertSwitchPower}.");
                    else if (sw.Mode == SwitchMode.OneShotPowerOn && (las.PoweredByDefault || las.InvertSwitchPower))
                        report.Errors.Add($"Gate 8: No-op pairing — OneShotPowerOn switch '{sw.Cell}' targets PulseLaser '{tid}' with poweredByDefault={las.PoweredByDefault}, invertSwitchPower={las.InvertSwitchPower}.");
                }
                else
                {
                    report.Errors.Add($"Gate 8: CircuitSwitch '{sw.Cell}' references unknown target LinkId '{tid}'.");
                }
            }
        }

        // Gate 7: Drone unobstructed spans (baked + variance, minimum length 3 cells)
        var bakedDroneSpanCells = new HashSet<Vector2Int>();
        var bakedDrones = new List<DroneSpanInfo>(drones.Length);
        void ValidateDroneSpan(int index, Vector2Int origin, Vector2Int endOffset, string label, bool recordBaked)
        {
            if ((endOffset.x == 0 && endOffset.y == 0) || (endOffset.x != 0 && endOffset.y != 0))
            {
                errors.Add($"Gate 7: {label} requires non-zero cardinal EndOffset, got {endOffset}.");
                return;
            }
            int steps = Math.Max(Math.Abs(endOffset.x), Math.Abs(endOffset.y));
            if (steps < 2)
            {
                errors.Add($"Gate 7: {label} requires steps >= 2 (span length >= 3 cells), got steps={steps}.");
                return;
            }

            int sx = endOffset.x == 0 ? 0 : (endOffset.x > 0 ? 1 : -1);
            int sy = endOffset.y == 0 ? 0 : (endOffset.y > 0 ? 1 : -1);
            var spanCells = new HashSet<Vector2Int>();
            var orderedCells = new List<Vector2Int>(steps + 1);
            for (int k = 0; k <= steps; k++)
            {
                var c = new Vector2Int(origin.x + sx * k, origin.y + sy * k);
                if (!InBounds(c, width, height) || walls[c.x, c.y])
                    errors.Add($"Gate 7: {label} span hits wall/OOB at {c}.");
                else if (crackedIndex.ContainsKey(c) || gateByCell.ContainsKey(c) || wedges.ContainsKey(c))
                    errors.Add($"Gate 7: {label} span hits solid/wedge blocker at {c}.");
                else if (brakes.Contains(c) || gravities.Contains(c) || switchByCell.ContainsKey(c)
                    || vectorPads.ContainsKey(c) || launcherByCell.ContainsKey(c)
                    || hazards.Contains(c) || laserByCell.ContainsKey(c) || overloadByCell.ContainsKey(c))
                    errors.Add($"Gate 7: {label} span overlaps stop/switch/redirect/hazard tile at {c}.");

                if (c == spawn.Value || c == exit.Value)
                    errors.Add($"Gate 7: {label} span covers portal {c}.");

                spanCells.Add(c);
                orderedCells.Add(c);
                if (recordBaked)
                    bakedDroneSpanCells.Add(c);
            }

            if (recordBaked)
                bakedDrones.Add(new DroneSpanInfo(index, label, spanCells, orderedCells, isHorizontal: endOffset.x != 0));
        }

        for (int i = 0; i < drones.Length; i++)
        {
            TryClaim(drones[i].Origin, $"SentinelDrone[{i}]");
            ValidateDroneSpan(i, drones[i].Origin, drones[i].EndOffset, $"SentinelDrone[{i}]", recordBaked: true);
        }

        // Gate 9: SpawnNode hygiene
        report.SpawnNodeCount = spawnNodes.Length;
        if (spawnNodes.Length < 2 || spawnNodes.Length > 4)
            report.Errors.Add($"Gate 9: Expected 2-4 RunnerSpawnNodes, got {spawnNodes.Length}.");

        var spawnNodeCells = new HashSet<Vector2Int>();
        for (int i = 0; i < spawnNodes.Length; i++)
        {
            var sn = spawnNodes[i];
            if (!InBounds(sn.Cell, width, height) || walls[sn.Cell.x, sn.Cell.y])
                report.Errors.Add($"Gate 9: SpawnNode '{sn.NodeName}' at {sn.Cell} is not in-bounds Floor.");
            if (sn.Cell == spawn.Value || sn.Cell == exit.Value)
                report.Errors.Add($"Gate 9: SpawnNode '{sn.NodeName}' sits on portal {sn.Cell}.");
            if (occupied.TryGetValue(sn.Cell, out string occ))
                report.Errors.Add($"Gate 9: SpawnNode '{sn.NodeName}' overlaps baked entity '{occ}' at {sn.Cell}.");
            if (bakedDroneSpanCells.Contains(sn.Cell))
                report.Errors.Add($"Gate 9: SpawnNode '{sn.NodeName}' overlaps baked SentinelDrone patrol span at {sn.Cell}.");
            if (!spawnNodeCells.Add(sn.Cell))
                report.Errors.Add($"Gate 9: Duplicate SpawnNode cell {sn.Cell}.");
            if (sn.ActivationChance < 0.45f || sn.ActivationChance > 0.65f)
                report.Errors.Add($"Gate 9: SpawnNode '{sn.NodeName}' activationChance {sn.ActivationChance:F2} outside [0.45, 0.65].");

            if (sn.UseDronePatrolOverride && sn.DronePatrolOffset != Vector2Int.zero)
                ValidateDroneSpan(-1, sn.Cell, sn.DronePatrolOffset, $"SpawnNodeDrone('{sn.NodeName}')", recordBaked: false);

            if (sn.UseVectorPadDirectionOverride)
            {
                Vector2Int nxt = sn.Cell + ToStep(sn.VectorPadDirectionOverride);
                if (!InBounds(nxt, width, height) || walls[nxt.x, nxt.y])
                    report.Errors.Add($"Gate 9: SpawnNode '{sn.NodeName}' VectorPad override points into wall/OOB {nxt}.");
            }
        }

        // Helpers for stateful gate/laser evaluation
        bool IsGateOpen(int gateIdx, int switchMask)
        {
            var gt = gates[gateIdx];
            bool powered = gt.InvertPower ? !gt.DefaultOpen : gt.DefaultOpen;
            if (!string.IsNullOrEmpty(gt.LinkId))
            {
                for (int s = 0; s < Math.Min(switches.Length, 31); s++)
                {
                    if ((switchMask & (1 << s)) == 0 || switches[s].TargetLinkIds == null)
                        continue;
                    if (Array.IndexOf(switches[s].TargetLinkIds, gt.LinkId) >= 0)
                    {
                        if (switches[s].Mode == SwitchMode.OneShotPowerOn) powered = true;
                        else if (switches[s].Mode == SwitchMode.OneShotPowerOff) powered = false;
                    }
                }
            }
            return gt.InvertPower ? !powered : powered;
        }

        bool IsSwitchLaserLethal(int laserIdx, int switchMask)
        {
            var las = lasers[laserIdx];
            if (las.Mode != HazardActivationMode.SwitchControlled)
                return false; // TimedCycle passable mid-slide (forbidden as resting stop)
            bool powered = las.PoweredByDefault;
            if (!string.IsNullOrEmpty(las.LinkId))
            {
                for (int s = 0; s < Math.Min(switches.Length, 31); s++)
                {
                    if ((switchMask & (1 << s)) == 0 || switches[s].TargetLinkIds == null)
                        continue;
                    if (Array.IndexOf(switches[s].TargetLinkIds, las.LinkId) >= 0)
                    {
                        if (switches[s].Mode == SwitchMode.OneShotPowerOff) powered = false;
                        else if (switches[s].Mode == SwitchMode.OneShotPowerOn) powered = true;
                    }
                }
            }
            return las.InvertSwitchPower ? !powered : powered;
        }

        SlideOutcome SimulateSlide(SolverState state, CardinalDirection startDir, List<TraversedStep> traversedBuffer)
        {
            traversedBuffer.Clear();
            Vector2Int cur = state.Pos;
            int crackedMask = state.CrackedMask;
            int switchMask = state.SwitchMask;
            CardinalDirection curDir = startDir;
            int tiles = 0;
            int redirects = 0;

            for (int step = 0; step < MaxStepsPerSlide; step++)
            {
                Vector2Int nxt = cur + ToStep(curDir);
                if (!InBounds(nxt, width, height) || walls[nxt.x, nxt.y])
                    break;
                if (gateByCell.TryGetValue(nxt, out int gi) && !IsGateOpen(gi, switchMask))
                    break;
                if (crackedIndex.TryGetValue(nxt, out int ki) && (crackedMask & (1 << ki)) == 0)
                {
                    if (tiles >= VelocityTierUtil.MinTilesForTier(VelocityTier.KineticRam))
                        crackedMask |= 1 << ki;
                    else
                        break;
                }
                if (wedges.TryGetValue(nxt, out WedgeFacing nxtWedge) && !TryDeflect(nxtWedge, curDir, out _))
                    break;

                cur = nxt;
                tiles++;

                if (hazards.Contains(cur))
                    return new SlideOutcome { IsLethal = true };
                if (laserByCell.TryGetValue(cur, out int li) && IsSwitchLaserLethal(li, switchMask))
                    return new SlideOutcome { IsLethal = true };
                if (overloadByCell.TryGetValue(cur, out int oi))
                {
                    var ov = overloads[oi];
                    if (ov.Mode == HazardActivationMode.SkateVelocityGate)
                    {
                        int minTiles = VelocityTierUtil.MinTilesForTier(ov.MinimumSafeTier);
                        if (tiles < minTiles)
                            return new SlideOutcome { IsLethal = true };
                    }
                }

                traversedBuffer.Add(new TraversedStep(cur, curDir));

                if (switchByCell.TryGetValue(cur, out int si))
                    switchMask |= 1 << si;

                if (brakes.Contains(cur) || gravities.Contains(cur))
                    return new SlideOutcome { NextState = new SolverState(cur, crackedMask, switchMask) };

                if (wedges.TryGetValue(cur, out WedgeFacing curWedge))
                {
                    if (!TryDeflect(curWedge, curDir, out CardinalDirection deflected))
                        return new SlideOutcome { NextState = new SolverState(cur, crackedMask, switchMask) };
                    curDir = deflected;
                    redirects++;
                    if (redirects > MaxRedirectsPerSlide)
                    {
                        errors.Add($"Slide from {state.Pos} dir={startDir} exceeded redirect cap ({MaxRedirectsPerSlide}).");
                        return new SlideOutcome { IsLethal = true, HitError = true };
                    }
                    continue;
                }

                if (vectorPads.TryGetValue(cur, out CardinalDirection padDir))
                {
                    if (padDir != curDir)
                    {
                        curDir = padDir;
                        redirects++;
                        if (redirects > MaxRedirectsPerSlide)
                        {
                            errors.Add($"Slide from {state.Pos} dir={startDir} exceeded redirect cap ({MaxRedirectsPerSlide}).");
                            return new SlideOutcome { IsLethal = true, HitError = true };
                        }
                    }
                    continue;
                }

                if (launcherByCell.TryGetValue(cur, out int lci))
                {
                    var lc = launchers[lci];
                    if (gateByCell.TryGetValue(lc.LandingCell, out int lgi) && !IsGateOpen(lgi, switchMask))
                    {
                        errors.Add($"Gate 8: VectorLauncher at {cur} lands inside closed EnergyGate {lc.LandingCell}.");
                        return new SlideOutcome { IsLethal = true, HitError = true };
                    }
                    if (crackedIndex.TryGetValue(lc.LandingCell, out int lki) && (crackedMask & (1 << lki)) == 0)
                    {
                        if (lc.LaunchTier < VelocityTier.KineticRam)
                        {
                            errors.Add($"Gate 8: VectorLauncher at {cur} lands on unbroken CrackedBlock {lc.LandingCell} with LaunchTier={lc.LaunchTier} < KineticRam.");
                            return new SlideOutcome { IsLethal = true, HitError = true };
                        }
                        crackedMask |= 1 << lki;
                    }

                    Vector2 delta = (Vector2)(lc.LandingCell - cur);
                    curDir = CardinalDirectionUtil.FromVector2(delta);
                    cur = lc.LandingCell;
                    tiles = Math.Max(tiles, VelocityTierUtil.MinTilesForTier(lc.LaunchTier));
                    redirects++;
                    if (redirects > MaxRedirectsPerSlide)
                    {
                        errors.Add($"Slide from {state.Pos} dir={startDir} exceeded redirect cap ({MaxRedirectsPerSlide}).");
                        return new SlideOutcome { IsLethal = true, HitError = true };
                    }
                    // Match PlayerMovement.StepPhaseLaunch: record landing and resume sliding without ResolveAtCenter on landing cell.
                    traversedBuffer.Add(new TraversedStep(cur, curDir));
                }
            }

            return new SlideOutcome { NextState = new SolverState(cur, crackedMask, switchMask) };
        }

        // Stateful BFS
        var startState = new SolverState(spawn.Value, 0, 0);
        var dist = new Dictionary<SolverState, int> { [startState] = 0 };
        var reverseAdj = new Dictionary<SolverState, List<SolverState>>();
        var winStates = new HashSet<SolverState>();
        var queue = new Queue<SolverState>();
        queue.Enqueue(startState);

        var nonLethalTraversed = new HashSet<Vector2Int> { spawn.Value };
        var traversedBuffer = new List<TraversedStep>(32);
        var touchedDroneCells = new HashSet<Vector2Int>();
        var gate7AErrors = new HashSet<string>(StringComparer.Ordinal);
        var forbiddenStops = new HashSet<Vector2Int>();
        CardinalDirection[] allDirs = { CardinalDirection.Up, CardinalDirection.Right, CardinalDirection.Down, CardinalDirection.Left };

        while (queue.Count > 0)
        {
            SolverState st = queue.Dequeue();
            if (st.Pos == exit.Value)
            {
                winStates.Add(st);
                continue; // Win-state outgoing-edge exclusion rule
            }

            for (int d = 0; d < allDirs.Length; d++)
            {
                SlideOutcome res = SimulateSlide(st, allDirs[d], traversedBuffer);
                if (res.IsLethal || res.HitError)
                    continue;
                if (res.NextState.Equals(st))
                    continue;

                for (int k = 0; k < traversedBuffer.Count; k++)
                    nonLethalTraversed.Add(traversedBuffer[k].Cell);

                // Gate 7A: Perpendicular crossing + >= 2 contiguous untouched runaway cells
                for (int di = 0; di < bakedDrones.Count; di++)
                {
                    DroneSpanInfo drone = bakedDrones[di];
                    touchedDroneCells.Clear();
                    bool hitParallel = false;

                    for (int k = 0; k < traversedBuffer.Count; k++)
                    {
                        TraversedStep step = traversedBuffer[k];
                        if (!drone.SpanCells.Contains(step.Cell))
                            continue;

                        touchedDroneCells.Add(step.Cell);
                        bool isHorizontalStep = step.Dir == CardinalDirection.Left || step.Dir == CardinalDirection.Right;
                        if (isHorizontalStep == drone.IsHorizontal)
                            hitParallel = true;
                    }

                    if (touchedDroneCells.Count == 0)
                        continue;

                    if (hitParallel)
                    {
                        gate7AErrors.Add(
                            $"Gate 7A: {drone.Label} crossed coaxially/parallel on slide {st.Pos}->{allDirs[d]} (expected {(drone.IsHorizontal ? "Up/Down" : "Left/Right")}).");
                    }

                    int longestRunaway = 0;
                    int currentRun = 0;
                    for (int cIdx = 0; cIdx < drone.OrderedCells.Count; cIdx++)
                    {
                        if (touchedDroneCells.Contains(drone.OrderedCells[cIdx]))
                        {
                            currentRun = 0;
                        }
                        else
                        {
                            currentRun++;
                            if (currentRun > longestRunaway)
                                longestRunaway = currentRun;
                        }
                    }

                    if (longestRunaway < 2)
                    {
                        gate7AErrors.Add(
                            $"Gate 7A: {drone.Label} leaves only {longestRunaway} contiguous runaway cell(s) (< 2) on slide {st.Pos}->{allDirs[d]}.");
                    }
                }

                Vector2Int stopPos = res.NextState.Pos;
                if (hazards.Contains(stopPos) || overloadByCell.ContainsKey(stopPos) || laserByCell.ContainsKey(stopPos))
                    forbiddenStops.Add(stopPos);

                if (!reverseAdj.TryGetValue(res.NextState, out List<SolverState> preds))
                {
                    preds = new List<SolverState>(4);
                    reverseAdj[res.NextState] = preds;
                }
                preds.Add(st);

                if (!dist.ContainsKey(res.NextState))
                {
                    dist[res.NextState] = dist[st] + 1;
                    queue.Enqueue(res.NextState);
                }
            }
        }

        report.ReachableStates = dist.Count;
        report.WinStates = winStates.Count;

        // Gate 3: E is a reachable resting stop cell
        if (winStates.Count == 0)
        {
            report.Errors.Add($"Gate 3: GoalNode E{exit.Value} is NOT a reachable resting stop cell.");
        }
        else
        {
            int best = int.MaxValue;
            foreach (SolverState w in winStates)
            {
                if (dist[w] < best) best = dist[w];
            }
            report.ShortestMoves = best;
        }

        // Gate 4: Zero reachable soft-locks (reverse-BFS from all win states)
        var canWin = new HashSet<SolverState>(winStates);
        var revQueue = new Queue<SolverState>(winStates);
        while (revQueue.Count > 0)
        {
            SolverState cur = revQueue.Dequeue();
            if (!reverseAdj.TryGetValue(cur, out List<SolverState> preds))
                continue;
            for (int i = 0; i < preds.Count; i++)
            {
                if (canWin.Add(preds[i]))
                    revQueue.Enqueue(preds[i]);
            }
        }

        int softLocks = 0;
        var sampleSoftLocks = new List<string>(4);
        foreach (SolverState st in dist.Keys)
        {
            if (!canWin.Contains(st))
            {
                softLocks++;
                if (sampleSoftLocks.Count < 4)
                    sampleSoftLocks.Add($"{st.Pos}(k={st.CrackedMask},s={st.SwitchMask})");
            }
        }
        report.SoftLockCount = softLocks;
        if (softLocks > 0)
            report.Errors.Add($"Gate 4: Found {softLocks} reachable soft-locked state(s): {string.Join(", ", sampleSoftLocks)}.");

        // Gate 5: Zero resting stops on Hazard, OverloadedFloor, or PulseLaser
        if (forbiddenStops.Count > 0)
            report.Errors.Add($"Gate 5: Reachable resting stop(s) on Hazard/OverloadedFloor/PulseLaser: {string.Join(", ", forbiddenStops)}.");

        // Gate 5B: Zero resting stops on any baked SentinelDrone patrol span (including startState)
        var droneSpanStops = new HashSet<Vector2Int>();
        foreach (SolverState st in dist.Keys)
        {
            if (bakedDroneSpanCells.Contains(st.Pos))
                droneSpanStops.Add(st.Pos);
        }
        if (droneSpanStops.Count > 0)
            report.Errors.Add($"Gate 5B: Reachable resting stop(s) on SentinelDrone patrol span: {string.Join(", ", droneSpanStops)}.");

        // Gate 7A: Emit perpendicular crossing & runaway errors
        foreach (string err in gate7AErrors)
            report.Errors.Add(err);

        // Gate 6: Every Coin & VaultCoin reachable via >= 1 non-lethal edge
        int reachedCoins = 0;
        var missedCoins = new List<Vector2Int>();
        foreach (Vector2Int c in coins)
        {
            if (nonLethalTraversed.Contains(c)) reachedCoins++;
            else missedCoins.Add(c);
        }
        foreach (Vector2Int v in vaultCoins)
        {
            if (nonLethalTraversed.Contains(v)) reachedCoins++;
            else missedCoins.Add(v);
        }
        report.CoinsTotal = coins.Count + vaultCoins.Count;
        report.VaultCoinsTotal = vaultCoins.Count;
        report.CoinsReachable = reachedCoins;
        if (missedCoins.Count > 0)
            report.Errors.Add($"Gate 6: {missedCoins.Count} unreachable coin(s): {string.Join(", ", missedCoins)}.");

        // Gate 10: Corridor contrast >= 40% & zero empty 2x6 / 6x2 floor rectangles
        int walkableNonPortal = 0;
        int oneWideCount = 0;
        int totalWalkable = 0;

        for (int x = 1; x < width - 1; x++)
        {
            for (int y = 1; y < height - 1; y++)
            {
                if (walls[x, y]) continue;
                totalWalkable++;
                var cell = new Vector2Int(x, y);
                if (cell == spawn.Value || cell == exit.Value) continue;
                walkableNonPortal++;

                bool hPinch = walls[x - 1, y] && walls[x + 1, y];
                bool vPinch = walls[x, y - 1] && walls[x, y + 1];
                if (hPinch || vPinch)
                    oneWideCount++;
            }
        }

        report.WalkableCells = totalWalkable;
        report.OneWideCorridorCells = oneWideCount;
        report.CorridorPercent = walkableNonPortal > 0 ? (100f * oneWideCount / walkableNonPortal) : 0f;
        report.FloorCoverageRatio = totalWalkable > 0 ? ((float)nonLethalTraversed.Count / totalWalkable) : 0f;

        if (report.CorridorPercent < 40f)
            report.Errors.Add($"Gate 10: 1-tile corridor ratio {report.CorridorPercent:F1}% is below 40% minimum.");

        bool IsEmptyOpenCell(int x, int y)
        {
            if (walls[x, y]) return false;
            var c = new Vector2Int(x, y);
            if (crackedIndex.ContainsKey(c) || brakes.Contains(c) || gravities.Contains(c)
                || wedges.ContainsKey(c) || vectorPads.ContainsKey(c) || hazards.Contains(c)
                || laserByCell.ContainsKey(c) || overloadByCell.ContainsKey(c)
                || launcherByCell.ContainsKey(c) || gateByCell.ContainsKey(c)
                || switchByCell.ContainsKey(c) || bakedDroneSpanCells.Contains(c))
            {
                return false;
            }
            return true;
        }

        for (int rx = 1; rx < width - 1; rx++)
        {
            for (int ry = 1; ry < height - 1; ry++)
            {
                CheckEmptyRect(rx, ry, 2, 6, width, height, IsEmptyOpenCell, report.Errors);
                CheckEmptyRect(rx, ry, 6, 2, width, height, IsEmptyOpenCell, report.Errors);
            }
        }

        // Advisory warnings (non-fatal)
        for (int i = 0; i < spawnNodes.Length; i++)
        {
            if (!nonLethalTraversed.Contains(spawnNodes[i].Cell))
                report.Warnings.Add($"SpawnNode '{spawnNodes[i].NodeName}' at {spawnNodes[i].Cell} is not traversed by any reachable edge.");
        }

        report.IsValid = report.Errors.Count == 0;
        FinalizeSummary(in spec, ref report);
        return report.IsValid;
    }

    private static void CheckEmptyRect(
        int rx,
        int ry,
        int rw,
        int rh,
        int width,
        int height,
        Func<int, int, bool> isEmptyOpen,
        List<string> errors)
    {
        if (rx + rw > width - 1 || ry + rh > height - 1)
            return;

        for (int dx = 0; dx < rw; dx++)
        {
            for (int dy = 0; dy < rh; dy++)
            {
                if (!isEmptyOpen(rx + dx, ry + dy))
                    return;
            }
        }
        errors.Add($"Gate 10: Empty {rw}x{rh} open floor rectangle at ({rx},{ry}) with zero walls/pillars/mechanics.");
    }

    private static bool IsCleanBorderPortal(bool[,] walls, int width, int height, Vector2Int cell, CardinalDirection outwardDir)
    {
        if (!InBounds(cell, width, height) || walls[cell.x, cell.y])
            return false;

        Vector2Int step = ToStep(outwardDir);
        Vector2Int perp = new Vector2Int(-step.y, step.x);
        Vector2Int cur = cell + step;
        int depth = 0;

        while (InBounds(cur, width, height))
        {
            if (!walls[cur.x, cur.y])
                return false;

            Vector2Int flankA = cur + perp;
            Vector2Int flankB = cur - perp;
            if ((InBounds(flankA, width, height) && !walls[flankA.x, flankA.y])
                || (InBounds(flankB, width, height) && !walls[flankB.x, flankB.y]))
            {
                return false;
            }

            depth++;
            cur += step;
        }

        return depth == 1;
    }

    private static bool TryDeflect(WedgeFacing facing, CardinalDirection incoming, out CardinalDirection outgoing)
    {
        if (facing == WedgeFacing.Slash)
        {
            if (incoming == CardinalDirection.Up)   { outgoing = CardinalDirection.Right; return true; }
            if (incoming == CardinalDirection.Left) { outgoing = CardinalDirection.Down;  return true; }
        }
        else
        {
            if (incoming == CardinalDirection.Up)    { outgoing = CardinalDirection.Left; return true; }
            if (incoming == CardinalDirection.Right) { outgoing = CardinalDirection.Down; return true; }
        }
        outgoing = incoming;
        return false;
    }

    private static Vector2Int ToStep(CardinalDirection dir) => dir switch
    {
        CardinalDirection.Up    => Vector2Int.up,
        CardinalDirection.Right => Vector2Int.right,
        CardinalDirection.Down  => Vector2Int.down,
        _                       => Vector2Int.left,
    };

    private static CardinalDirection Opposite(CardinalDirection dir) => dir switch
    {
        CardinalDirection.Up    => CardinalDirection.Down,
        CardinalDirection.Down  => CardinalDirection.Up,
        CardinalDirection.Left  => CardinalDirection.Right,
        _                       => CardinalDirection.Left,
    };

    private static bool InBounds(Vector2Int c, int width, int height) =>
        c.x >= 0 && c.x < width && c.y >= 0 && c.y < height;

    private static void FinalizeSummary(in RunnerRoomBlueprintCatalog.RunnerRoomSpec spec, ref RunnerBlueprintValidationReport report)
    {
        string status = report.IsValid ? "PASS" : "FAIL";
        report.Summary = $"{status} | {report.Width}x{report.Height} | corr={report.CorridorPercent:F1}% | cov={report.FloorCoverageRatio * 100f:F1}% | moves={report.ShortestMoves} | states={report.ReachableStates} | coins={report.CoinsReachable}/{report.CoinsTotal} (V={report.VaultCoinsTotal}) | nodes={report.SpawnNodeCount}";
    }
}
