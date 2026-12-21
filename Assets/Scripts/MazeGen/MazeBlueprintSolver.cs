using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Configurable validation rules for <see cref="MazeBlueprintSolver.Solve(MazeGrid, in MazeBlueprintValidationOptions)"/>.
/// </summary>
public struct MazeBlueprintValidationOptions
{
    public bool RequireExitOnStopCell;
    public bool RequireExitAtFarEnd;
    public bool RequireAllStarsBeforeExit;
    public bool AllowTopRimExit;
    public bool RequireThickWalls;
    public bool RequireZeroUntraversedFloor;
    public bool RequireSpawnFlushAgainstWall;
    public bool RequireStarsInCorners;
    public float MinCoinCoverageRatio;
    public bool RequireNoStopOnTimedOrCollapsing;

    public static MazeBlueprintValidationOptions Default => new MazeBlueprintValidationOptions
    {
        RequireExitOnStopCell = true,
        RequireExitAtFarEnd = true,
        RequireAllStarsBeforeExit = true,
        AllowTopRimExit = true,
        RequireThickWalls = false,
        RequireZeroUntraversedFloor = false,
        RequireSpawnFlushAgainstWall = false,
        RequireStarsInCorners = false,
        MinCoinCoverageRatio = 0f,
        RequireNoStopOnTimedOrCollapsing = false,
    };

    public static MazeBlueprintValidationOptions StrictArea1Standard => new MazeBlueprintValidationOptions
    {
        RequireExitOnStopCell = true,
        RequireExitAtFarEnd = true,
        RequireAllStarsBeforeExit = true,
        AllowTopRimExit = true,
        RequireThickWalls = true,
        RequireZeroUntraversedFloor = true,
        RequireSpawnFlushAgainstWall = true,
        RequireStarsInCorners = true,
        MinCoinCoverageRatio = 0.35f,
        RequireNoStopOnTimedOrCollapsing = true,
    };
}

/// <summary>
/// Full mechanic-aware validation and stop-state graph report produced by <see cref="MazeBlueprintSolver"/>.
/// </summary>
public sealed class MazeBlueprintReport
{
    public int GridRevision { get; }
    public bool IsValid => Errors.Count == 0;
    public List<string> Errors { get; } = new List<string>();
    public List<string> Warnings { get; } = new List<string>();

    public bool IsSolvable { get; internal set; }
    public bool IsExitPassThroughReached { get; internal set; }
    public bool IsExitStopReached { get; internal set; }
    public bool IsExitAtFarEnd { get; internal set; }

    public int StarCount { get; internal set; }
    public int CoinCount { get; internal set; }
    public int HazardCount { get; internal set; }
    public bool CanCollectAllStarsBeforeExit { get; internal set; }

    public int ReachableStopCount { get; internal set; }
    public int DecisionStopsOnSolution { get; internal set; }
    public int MaxSlideLength { get; internal set; }
    public float FloorCoverage { get; internal set; }
    public float OneCellSlideRatio { get; internal set; }
    public int ActiveHazardEdges { get; internal set; }

    public int ThinWallCellCount { get; internal set; }
    public int UnmatchedCornerWallCount { get; internal set; }
    public int SpawnAdjacentWallCount { get; internal set; }
    public int NonCornerStarCount { get; internal set; }
    public float CoinCoverageRatio { get; internal set; }

    public List<Vector2Int> UntraversedFloorCells { get; } = new List<Vector2Int>();
    public List<Vector2Int> SoftLockedStops { get; } = new List<Vector2Int>();
    public List<Vector2Int> UnreachableCollectibles { get; } = new List<Vector2Int>();
    public List<Vector2Int> SolutionStops { get; } = new List<Vector2Int>();
    public List<MazeDir> SolutionDirections { get; } = new List<MazeDir>();
    public List<Vector2Int> AllStarsSolutionStops { get; } = new List<Vector2Int>();
    public List<MazeDir> AllStarsSolutionDirections { get; } = new List<MazeDir>();

    public int ShortestSolutionMoves => SolutionDirections.Count;
    public int AllStarsSolutionMoves => AllStarsSolutionDirections.Count;

    public MazeBlueprintReport(int gridRevision)
    {
        GridRevision = gridRevision;
    }

    public bool IsFreshFor(MazeGrid grid) => grid != null && GridRevision == grid.Revision;
}

/// <summary>
/// Deterministic stop-state BFS and reverse-BFS solver supporting both pure <c># . S E</c> layouts
/// and Xevyra station features (<c>* c X G T / \ K B F ^ v &lt; &gt;</c>) with 1:1 <see cref="PlayerMovement"/> parity.
/// </summary>
public static class MazeBlueprintSolver
{
    public const int MaxConsecutiveRedirects = 8;
    public const int KineticRamTileThreshold = 5;
    private const int MaxTrackedCrackedBlocks = 16;
    private const int MaxTrackedStars = 12;

    private readonly struct SolverState : IEquatable<SolverState>
    {
        public readonly Vector2Int Pos;
        public readonly int BrokenMask;

        public SolverState(Vector2Int pos, int brokenMask)
        {
            Pos = pos;
            BrokenMask = brokenMask;
        }

        public bool Equals(SolverState other) => Pos == other.Pos && BrokenMask == other.BrokenMask;
        public override bool Equals(object obj) => obj is SolverState other && Equals(other);
        public override int GetHashCode() => (Pos.x * 73856093) ^ (Pos.y * 19349663) ^ (BrokenMask * 83492791);
    }

    private readonly struct StarSolverState : IEquatable<StarSolverState>
    {
        public readonly Vector2Int Pos;
        public readonly int BrokenMask;
        public readonly int StarMask;

        public StarSolverState(Vector2Int pos, int brokenMask, int starMask)
        {
            Pos = pos;
            BrokenMask = brokenMask;
            StarMask = starMask;
        }

        public bool Equals(StarSolverState other) =>
            Pos == other.Pos && BrokenMask == other.BrokenMask && StarMask == other.StarMask;
        public override bool Equals(object obj) => obj is StarSolverState other && Equals(other);
        public override int GetHashCode() =>
            (Pos.x * 73856093) ^ (Pos.y * 19349663) ^ (BrokenMask * 83492791) ^ (StarMask * 2654435761u).GetHashCode();
    }

    private struct SlideStepResult
    {
        public Vector2Int EndPos;
        public int NextBrokenMask;
        public int TilesTraveled;
        public bool Moved;
        public bool Died;
        public bool CrossedExit;
        public bool StoppedOnExit;
        public bool EmergencyStop;
        public List<Vector2Int> Traversed;
    }

    public static MazeBlueprintReport Solve(
        MazeGrid grid,
        bool requireExitOnStopCell = true,
        bool requireExitAtFarEnd = true,
        bool requireAllStarsBeforeExit = true)
    {
        var opts = MazeBlueprintValidationOptions.Default;
        opts.RequireExitOnStopCell = requireExitOnStopCell;
        opts.RequireExitAtFarEnd = requireExitAtFarEnd;
        opts.RequireAllStarsBeforeExit = requireAllStarsBeforeExit;
        return Solve(grid, in opts);
    }

    public static MazeBlueprintReport Solve(
        MazeGrid grid,
        in MazeBlueprintValidationOptions options)
    {
        bool requireExitOnStopCell = options.RequireExitOnStopCell;
        bool requireExitAtFarEnd = options.RequireExitAtFarEnd;
        bool requireAllStarsBeforeExit = options.RequireAllStarsBeforeExit;

        if (grid == null)
        {
            var r = new MazeBlueprintReport(-1);
            r.Errors.Add("MazeGrid is null.");
            return r;
        }

        var report = new MazeBlueprintReport(grid.Revision);

        if (grid.Width < 3 || grid.Height < 3)
        {
            report.Errors.Add($"Grid dimensions ({grid.Width}x{grid.Height}) must be at least 3x3.");
            return report;
        }

        if (!grid.Spawn.HasValue || !grid.IsFloor(grid.Spawn.Value))
            report.Errors.Add("Spawn ('S') is missing or placed on a Wall.");
        if (!grid.Exit.HasValue || !grid.IsFloor(grid.Exit.Value))
            report.Errors.Add("Exit ('E') is missing or placed on a Wall.");
        if (grid.Spawn.HasValue && grid.Exit.HasValue && grid.Spawn.Value == grid.Exit.Value)
            report.Errors.Add("Spawn and Exit cannot share the same cell.");

        // 1. Outer perimeter check (optionally permits a Top-Rim Exit Doorway like Level_001_Layout)
        for (int x = 0; x < grid.Width; x++)
        {
            if (!grid.IsWall(new Vector2Int(x, 0)))
            {
                report.Errors.Add("Outer horizontal bottom border must be completely closed Wall ('#').");
                break;
            }
        }
        for (int x = 0; x < grid.Width; x++)
        {
            var topCell = new Vector2Int(x, grid.Height - 1);
            if (!grid.IsWall(topCell))
            {
                bool validTopRimExit = options.AllowTopRimExit
                    && grid.Exit.HasValue
                    && grid.Exit.Value == topCell
                    && x >= 2 && x <= grid.Width - 3
                    && grid.IsWall(new Vector2Int(x - 1, grid.Height - 1))
                    && grid.IsWall(new Vector2Int(x + 1, grid.Height - 1))
                    && grid.IsFloor(new Vector2Int(x, grid.Height - 2));
                if (!validTopRimExit)
                {
                    report.Errors.Add("Outer horizontal top border must be closed Wall ('#') except an optional flanked Top-Rim Exit.");
                    break;
                }
            }
        }
        for (int y = 0; y < grid.Height; y++)
        {
            if (!grid.IsWall(new Vector2Int(0, y)) || !grid.IsWall(new Vector2Int(grid.Width - 1, y)))
            {
                report.Errors.Add("Outer vertical border must be completely closed Wall ('#').");
                break;
            }
        }

        if (report.Errors.Count > 0)
            return report;

        Vector2Int spawn = grid.Spawn.Value;
        Vector2Int exit = grid.Exit.Value;

        // 1b. Thick-wall RuleTile quality metrics (Wall Palette.asset parity)
        int thinWalls = 0;
        int unmatchedCorners = 0;
        for (int gy = 0; gy < grid.Height; gy++)
        {
            for (int gx = 0; gx < grid.Width; gx++)
            {
                var p = new Vector2Int(gx, gy);
                if (!grid.IsWall(p)) continue;

                bool nFloor = grid.InBounds(gx, gy + 1) && grid.IsFloor(new Vector2Int(gx, gy + 1));
                bool sFloor = grid.InBounds(gx, gy - 1) && grid.IsFloor(new Vector2Int(gx, gy - 1));
                bool eFloor = grid.InBounds(gx + 1, gy) && grid.IsFloor(new Vector2Int(gx + 1, gy));
                bool wFloor = grid.InBounds(gx - 1, gy) && grid.IsFloor(new Vector2Int(gx - 1, gy));
                if ((nFloor && sFloor) || (eFloor && wFloor))
                    thinWalls++;

                // Top-left convex outer corner Rule 0 in Wall Palette requires (gx+1, gy-1) to be Wall
                bool nWall = grid.InBounds(gx, gy + 1) && grid.IsWall(new Vector2Int(gx, gy + 1));
                bool wWall = grid.InBounds(gx - 1, gy) && grid.IsWall(new Vector2Int(gx - 1, gy));
                bool eWall = grid.InBounds(gx + 1, gy) && grid.IsWall(new Vector2Int(gx + 1, gy));
                bool sWall = grid.InBounds(gx, gy - 1) && grid.IsWall(new Vector2Int(gx, gy - 1));
                bool seWall = grid.InBounds(gx + 1, gy - 1) && grid.IsWall(new Vector2Int(gx + 1, gy - 1));
                if (!nWall && !wWall && eWall && sWall && !seWall)
                    unmatchedCorners++;
            }
        }
        report.ThinWallCellCount = thinWalls;
        report.UnmatchedCornerWallCount = unmatchedCorners;

        if (options.RequireThickWalls)
        {
            if (thinWalls > 0)
                report.Errors.Add($"Thin 1-tile interior walls detected ({thinWalls} cell(s)); interior walls must be >= 2 tiles thick for clean RuleTile rendering.");
            if (unmatchedCorners > 0)
                report.Errors.Add($"Unmatched top-left outer corner RuleTile wall detected ({unmatchedCorners} cell(s)).");
        }

        // 1c. Spawn flush against wall check
        report.SpawnAdjacentWallCount = CountAdjacentWalls(grid, spawn);
        if (options.RequireSpawnFlushAgainstWall && report.SpawnAdjacentWallCount < 1)
            report.Errors.Add($"Spawn {spawn} is floating in open space (adjacentWalls=0); must sit flush against a solid wall.");

        if (grid.GetFeature(spawn) == MazeCellFeature.Hazard)
            report.Errors.Add($"Spawn {spawn} overlaps a Hazard.");
        if (grid.GetFeature(exit) == MazeCellFeature.Hazard)
            report.Errors.Add($"Exit {exit} overlaps a Hazard.");

        // Index CrackedBlocks, Stars, Coins, Hazards deterministically (bottom-up scan)
        var crackedIndex = new Dictionary<Vector2Int, int>();
        var starIndex = new Dictionary<Vector2Int, int>();
        var allCollectibles = new List<Vector2Int>();
        int walkableNonHazardCount = 0;

        for (int gy = 0; gy < grid.Height; gy++)
        {
            for (int gx = 0; gx < grid.Width; gx++)
            {
                var p = new Vector2Int(gx, gy);
                if (!grid.IsFloor(p)) continue;

                MazeCellFeature f = grid.GetFeature(p);
                if (f != MazeCellFeature.Hazard)
                    walkableNonHazardCount++;

                switch (f)
                {
                    case MazeCellFeature.CrackedBlock:
                        if (crackedIndex.Count < MaxTrackedCrackedBlocks)
                            crackedIndex[p] = crackedIndex.Count;
                        break;
                    case MazeCellFeature.Star:
                        report.StarCount++;
                        allCollectibles.Add(p);
                        if (!IsNinetyDegreeCorner(grid, p))
                            report.NonCornerStarCount++;
                        if (starIndex.Count < MaxTrackedStars)
                            starIndex[p] = starIndex.Count;
                        break;
                    case MazeCellFeature.Coin:
                        report.CoinCount++;
                        allCollectibles.Add(p);
                        break;
                    case MazeCellFeature.Hazard:
                        report.HazardCount++;
                        break;
                }
            }
        }

        // End-Zone Exit check: Exit sits at far end opposite Spawn (or >= 65% vertical span) in a pocket (>= 2 walls)
        int exitWalls = CountAdjacentWalls(grid, exit);
        bool startBottomExitTop = spawn.y <= 3 && exit.y >= grid.Height - 3;
        bool startTopExitBottom = spawn.y >= grid.Height - 4 && exit.y <= 2;
        bool largeVerticalSpan = Mathf.Abs(exit.y - spawn.y) >= Mathf.CeilToInt((grid.Height - 1) * 0.65f);
        report.IsExitAtFarEnd = (startBottomExitTop || startTopExitBottom || largeVerticalSpan) && exitWalls >= 2;

        if (requireExitAtFarEnd && !report.IsExitAtFarEnd)
        {
            report.Errors.Add(
                $"Exit {exit} is not positioned at the far end-zone pocket opposite Spawn {spawn} (adjacentWalls={exitWalls}).");
        }

        if (options.RequireStarsInCorners && report.NonCornerStarCount > 0)
            report.Errors.Add($"{report.NonCornerStarCount} Star(s) are placed mid-corridor instead of a 90-degree wall corner.");

        // 2. Forward BFS over (Pos, BrokenMask)
        var initState = new SolverState(spawn, 0);
        var visited = new HashSet<SolverState> { initState };
        var uniqueStops = new HashSet<Vector2Int> { spawn };
        var traversedCells = new HashSet<Vector2Int> { spawn };
        var parent = new Dictionary<SolverState, (SolverState Prev, MazeDir Dir)>();
        var incoming = new Dictionary<SolverState, List<SolverState>> { [initState] = new List<SolverState>(4) };
        var queue = new Queue<SolverState>();
        queue.Enqueue(initState);

        var exitStopStates = new List<SolverState>();
        var firstPassThroughParent = default((SolverState Prev, MazeDir Dir));
        bool foundPassThrough = false;
        int totalEdges = 0;
        int oneCellEdges = 0;

        while (queue.Count > 0)
        {
            SolverState cur = queue.Dequeue();
            if (cur.Pos == exit)
                continue;
            for (int d = 0; d < MazeDirectionUtil.AllDirections.Length; d++)
            {
                MazeDir dir = MazeDirectionUtil.AllDirections[d];
                SlideStepResult step = SimulateSlide(grid, cur.Pos, cur.BrokenMask, dir, exit, crackedIndex);
                if (!step.Moved)
                    continue;

                if (step.Died)
                {
                    report.ActiveHazardEdges++;
                    continue;
                }

                if (step.EmergencyStop)
                    report.Warnings.Add($"Redirect loop cap (> {MaxConsecutiveRedirects}) hit from {cur.Pos} going {dir}.");

                totalEdges++;
                if (step.TilesTraveled == 1)
                    oneCellEdges++;
                if (step.TilesTraveled > report.MaxSlideLength)
                    report.MaxSlideLength = step.TilesTraveled;

                for (int t = 0; t < step.Traversed.Count; t++)
                    traversedCells.Add(step.Traversed[t]);

                if (step.CrossedExit)
                {
                    report.IsExitPassThroughReached = true;
                    if (!foundPassThrough)
                    {
                        foundPassThrough = true;
                        firstPassThroughParent = (cur, dir);
                    }
                }

                var next = new SolverState(step.EndPos, step.NextBrokenMask);
                if (!incoming.TryGetValue(next, out List<SolverState> inList))
                {
                    inList = new List<SolverState>(4);
                    incoming[next] = inList;
                }
                inList.Add(cur);

                if (visited.Add(next))
                {
                    uniqueStops.Add(next.Pos);
                    parent[next] = (cur, dir);
                    queue.Enqueue(next);
                    if (next.Pos == exit)
                    {
                        report.IsExitStopReached = true;
                        exitStopStates.Add(next);
                    }
                }
            }
        }

        report.ReachableStopCount = uniqueStops.Count;
        report.IsSolvable = requireExitOnStopCell ? report.IsExitStopReached : report.IsExitPassThroughReached;

        if (options.RequireNoStopOnTimedOrCollapsing)
        {
            foreach (Vector2Int stopPos in uniqueStops)
            {
                MazeCellFeature sf = grid.GetFeature(stopPos);
                if (sf == MazeCellFeature.OverloadedFloor || sf == MazeCellFeature.FailingTile)
                {
                    report.Errors.Add($"Unsafe stop cell on timed/collapsing tile '{sf}' at {stopPos}; timed/collapsing hazards must sit on pass-through legs.");
                }
            }
        }

        if (!report.IsExitPassThroughReached)
        {
            report.Errors.Add($"Unsolvable: no legal non-lethal slide path reaches Exit {exit} from Spawn {spawn}.");
        }
        else if (requireExitOnStopCell && !report.IsExitStopReached)
        {
            report.Errors.Add($"Q3 FAIL: Exit {exit} is only passed through mid-slide and is never a resting stop cell.");
        }

        // Reconstruct shortest solution path
        if (report.IsExitStopReached && exitStopStates.Count > 0)
        {
            ReconstructPath(exitStopStates[0], parent, report.SolutionStops, report.SolutionDirections);
        }
        else if (!requireExitOnStopCell && foundPassThrough)
        {
            ReconstructPath(firstPassThroughParent.Prev, parent, report.SolutionStops, report.SolutionDirections);
            report.SolutionDirections.Add(firstPassThroughParent.Dir);
            report.SolutionStops.Add(exit);
        }

        // Decision stops along shortest solution
        if (report.SolutionStops.Count > 1)
        {
            int dec = 0;
            for (int i = 0; i < report.SolutionStops.Count - 1; i++)
            {
                Vector2Int stop = report.SolutionStops[i];
                int validDirs = 0;
                for (int d = 0; d < MazeDirectionUtil.AllDirections.Length; d++)
                {
                    SlideStepResult test = SimulateSlide(grid, stop, 0, MazeDirectionUtil.AllDirections[d], exit, crackedIndex);
                    if (test.Moved && !test.Died)
                        validDirs++;
                }
                if (i == 0 ? validDirs >= 2 : validDirs >= 3)
                    dec++;
            }
            report.DecisionStopsOnSolution = dec;
        }

        // 3. Q6 Reverse-BFS soft-lock check over ALL reachable (Pos, BrokenMask) states
        if (report.IsSolvable)
        {
            var canReachExit = new HashSet<SolverState>();
            var revQueue = new Queue<SolverState>();
            if (requireExitOnStopCell)
            {
                for (int i = 0; i < exitStopStates.Count; i++)
                {
                    if (canReachExit.Add(exitStopStates[i]))
                        revQueue.Enqueue(exitStopStates[i]);
                }
            }
            else
            {
                foreach (SolverState st in visited)
                {
                    if (st.Pos == exit && canReachExit.Add(st))
                        revQueue.Enqueue(st);
                }
            }

            while (revQueue.Count > 0)
            {
                SolverState st = revQueue.Dequeue();
                if (!incoming.TryGetValue(st, out List<SolverState> preds)) continue;
                for (int i = 0; i < preds.Count; i++)
                {
                    if (canReachExit.Add(preds[i]))
                        revQueue.Enqueue(preds[i]);
                }
            }

            var softSet = new HashSet<Vector2Int>();
            foreach (SolverState st in visited)
            {
                if (!canReachExit.Contains(st) && softSet.Add(st.Pos))
                    report.SoftLockedStops.Add(st.Pos);
            }

            if (report.SoftLockedStops.Count > 0)
            {
                report.Errors.Add(
                    $"Q6 Soft-Lock FAIL: {report.SoftLockedStops.Count} reachable stop cell(s) have no return path to Exit (first: {report.SoftLockedStops[0]}).");
            }
        }

        // 4. Collectible traversal & All-Stars-Before-Exit check
        for (int i = 0; i < allCollectibles.Count; i++)
        {
            if (!traversedCells.Contains(allCollectibles[i]))
                report.UnreachableCollectibles.Add(allCollectibles[i]);
        }
        if (report.UnreachableCollectibles.Count > 0)
        {
            report.Errors.Add(
                $"Unreachable collectible(s): {report.UnreachableCollectibles.Count} (first at {report.UnreachableCollectibles[0]}).");
        }

        if (starIndex.Count > 0 && report.IsExitStopReached)
        {
            int fullStarMask = (1 << starIndex.Count) - 1;
            int initStarMask = starIndex.TryGetValue(spawn, out int sIdx) ? (1 << sIdx) : 0;
            var sInit = new StarSolverState(spawn, 0, initStarMask);
            var sVisited = new HashSet<StarSolverState> { sInit };
            var sParent = new Dictionary<StarSolverState, (StarSolverState Prev, MazeDir Dir)>();
            var sQueue = new Queue<StarSolverState>();
            sQueue.Enqueue(sInit);

            StarSolverState? goalState = null;
            while (sQueue.Count > 0)
            {
                StarSolverState cur = sQueue.Dequeue();
                if (cur.Pos == exit && cur.StarMask == fullStarMask)
                {
                    goalState = cur;
                    break;
                }

                for (int d = 0; d < MazeDirectionUtil.AllDirections.Length; d++)
                {
                    MazeDir dir = MazeDirectionUtil.AllDirections[d];
                    SlideStepResult step = SimulateSlide(grid, cur.Pos, cur.BrokenMask, dir, exit, crackedIndex);
                    if (!step.Moved || step.Died) continue;

                    int nextStarMask = cur.StarMask;
                    for (int t = 0; t < step.Traversed.Count; t++)
                    {
                        if (starIndex.TryGetValue(step.Traversed[t], out int idx))
                            nextStarMask |= (1 << idx);
                    }

                    // LevelExit ends the level immediately on contact: forbid crossing E early unless all Stars are collected!
                    if (step.CrossedExit && nextStarMask != fullStarMask)
                        continue;

                    var next = new StarSolverState(step.EndPos, step.NextBrokenMask, nextStarMask);
                    if (sVisited.Add(next))
                    {
                        sParent[next] = (cur, dir);
                        sQueue.Enqueue(next);
                    }
                }
            }

            report.CanCollectAllStarsBeforeExit = goalState.HasValue;
            if (goalState.HasValue)
            {
                var st = goalState.Value;
                while (!st.Equals(sInit) && sParent.TryGetValue(st, out var edge))
                {
                    report.AllStarsSolutionStops.Add(st.Pos);
                    report.AllStarsSolutionDirections.Add(edge.Dir);
                    st = edge.Prev;
                }
                report.AllStarsSolutionStops.Add(sInit.Pos);
                report.AllStarsSolutionStops.Reverse();
                report.AllStarsSolutionDirections.Reverse();
            }
            else if (requireAllStarsBeforeExit)
            {
                report.Errors.Add("No legal route collects all Stars before entering Exit.");
            }
        }
        else if (starIndex.Count == 0 && report.IsSolvable)
        {
            report.CanCollectAllStarsBeforeExit = true;
            report.AllStarsSolutionStops.AddRange(report.SolutionStops);
            report.AllStarsSolutionDirections.AddRange(report.SolutionDirections);
        }

        // 5. Coverage, untraversed floor gaps, coin density & stutter metrics
        for (int gy = 0; gy < grid.Height; gy++)
        {
            for (int gx = 0; gx < grid.Width; gx++)
            {
                var p = new Vector2Int(gx, gy);
                if (!grid.IsFloor(p) || grid.GetFeature(p) == MazeCellFeature.Hazard)
                    continue;
                if (!traversedCells.Contains(p))
                    report.UntraversedFloorCells.Add(p);
            }
        }

        report.FloorCoverage = walkableNonHazardCount > 0
            ? (float)traversedCells.Count / walkableNonHazardCount
            : 0f;
        report.CoinCoverageRatio = walkableNonHazardCount > 0
            ? (float)report.CoinCount / walkableNonHazardCount
            : 0f;
        report.OneCellSlideRatio = totalEdges > 0
            ? (float)oneCellEdges / totalEdges
            : 0f;

        if (options.RequireZeroUntraversedFloor && report.UntraversedFloorCells.Count > 0)
        {
            report.Errors.Add(
                $"Broken/unreachable floor gap(s): {report.UntraversedFloorCells.Count} cell(s) are never traversed (first: {report.UntraversedFloorCells[0]}).");
        }
        if (options.MinCoinCoverageRatio > 0f && report.CoinCoverageRatio < options.MinCoinCoverageRatio)
        {
            report.Errors.Add(
                $"Insufficient coin trail density ({report.CoinCoverageRatio:P0} < {options.MinCoinCoverageRatio:P0}).");
        }

        if (walkableNonHazardCount > 0 && report.FloorCoverage < 0.65f)
            report.Warnings.Add($"Low floor coverage ({report.FloorCoverage:P0} < 65%).");
        if (totalEdges >= 4 && report.OneCellSlideRatio > 0.65f)
            report.Warnings.Add($"High 1-cell stutter ratio ({report.OneCellSlideRatio:P0} > 65%).");

        return report;
    }

    private static void ReconstructPath(
        SolverState goal,
        Dictionary<SolverState, (SolverState Prev, MazeDir Dir)> parent,
        List<Vector2Int> stopsOut,
        List<MazeDir> dirsOut)
    {
        stopsOut.Clear();
        dirsOut.Clear();
        SolverState cur = goal;
        while (parent.TryGetValue(cur, out var edge))
        {
            stopsOut.Add(cur.Pos);
            dirsOut.Add(edge.Dir);
            cur = edge.Prev;
        }
        stopsOut.Add(cur.Pos);
        stopsOut.Reverse();
        dirsOut.Reverse();
    }

    private static SlideStepResult SimulateSlide(
        MazeGrid grid,
        Vector2Int startPos,
        int brokenMask,
        MazeDir initialDir,
        Vector2Int exitPos,
        Dictionary<Vector2Int, int> crackedIndex)
    {
        var result = new SlideStepResult
        {
            EndPos = startPos,
            NextBrokenMask = brokenMask,
            TilesTraveled = 0,
            Traversed = new List<Vector2Int>(8),
        };

        Vector2Int curPos = startPos;
        MazeDir curDir = initialDir;
        int curMask = brokenMask;
        int tiles = 0;
        int redirects = 0;
        int safety = grid.Width * grid.Height * 2 + 12;

        while (safety-- > 0)
        {
            Vector2Int nxt = curPos + MazeDirectionUtil.ToStep(curDir);
            if (!grid.InBounds(nxt) || grid.IsWall(nxt))
                break;

            MazeCellFeature feat = grid.GetFeature(nxt);

            // Check blunt Wedge face or intact CrackedBlock before entering nxt
            if (feat == MazeCellFeature.WedgeSlash && !TryDeflectSlash(curDir, out _))
                break;
            if (feat == MazeCellFeature.WedgeBackslash && !TryDeflectBackslash(curDir, out _))
                break;
            if (feat == MazeCellFeature.CrackedBlock)
            {
                bool alreadyBroken = crackedIndex.TryGetValue(nxt, out int kIdx) && ((curMask & (1 << kIdx)) != 0);
                if (!alreadyBroken && tiles < KineticRamTileThreshold)
                    break;
            }

            // Enter nxt
            curPos = nxt;
            tiles++;
            result.Moved = true;
            result.Traversed.Add(curPos);

            if (feat == MazeCellFeature.CrackedBlock && crackedIndex.TryGetValue(curPos, out int smashIdx))
                curMask |= (1 << smashIdx);

            if (feat == MazeCellFeature.Hazard)
            {
                result.Died = true;
                break;
            }

            if (curPos == exitPos)
                result.CrossedExit = true;

            if (feat == MazeCellFeature.GravityBlock || feat == MazeCellFeature.BrakeTile)
                break;

            if (feat == MazeCellFeature.WedgeSlash && TryDeflectSlash(curDir, out MazeDir slashOut))
            {
                curDir = slashOut;
                redirects++;
                if (redirects > MaxConsecutiveRedirects)
                {
                    result.EmergencyStop = true;
                    break;
                }
                continue;
            }

            if (feat == MazeCellFeature.WedgeBackslash && TryDeflectBackslash(curDir, out MazeDir backslashOut))
            {
                curDir = backslashOut;
                redirects++;
                if (redirects > MaxConsecutiveRedirects)
                {
                    result.EmergencyStop = true;
                    break;
                }
                continue;
            }

            if (TryGetVectorPadDir(feat, out MazeDir padDir))
            {
                if (curDir != padDir)
                {
                    curDir = padDir;
                    redirects++;
                    if (redirects > MaxConsecutiveRedirects)
                    {
                        result.EmergencyStop = true;
                        break;
                    }
                }
                continue;
            }
        }

        result.EndPos = curPos;
        result.NextBrokenMask = curMask;
        result.TilesTraveled = tiles;
        result.StoppedOnExit = !result.Died && curPos == exitPos;
        return result;
    }

    private static bool TryDeflectSlash(MazeDir incoming, out MazeDir outgoing)
    {
        switch (incoming)
        {
            case MazeDir.North: outgoing = MazeDir.East; return true;
            case MazeDir.West:  outgoing = MazeDir.South; return true;
            default:            outgoing = incoming; return false;
        }
    }

    private static bool TryDeflectBackslash(MazeDir incoming, out MazeDir outgoing)
    {
        switch (incoming)
        {
            case MazeDir.North: outgoing = MazeDir.West; return true;
            case MazeDir.East:  outgoing = MazeDir.South; return true;
            default:            outgoing = incoming; return false;
        }
    }

    private static bool TryGetVectorPadDir(MazeCellFeature feat, out MazeDir dir)
    {
        switch (feat)
        {
            case MazeCellFeature.VectorPadUp:    dir = MazeDir.North; return true;
            case MazeCellFeature.VectorPadDown:  dir = MazeDir.South; return true;
            case MazeCellFeature.VectorPadLeft:  dir = MazeDir.West;  return true;
            case MazeCellFeature.VectorPadRight: dir = MazeDir.East;  return true;
            default:                             dir = MazeDir.North; return false;
        }
    }

    private static bool IsNinetyDegreeCorner(MazeGrid grid, Vector2Int cell)
    {
        bool hasHorizontal = grid.IsWall(cell + Vector2Int.left) || grid.IsWall(cell + Vector2Int.right);
        bool hasVertical = grid.IsWall(cell + Vector2Int.up) || grid.IsWall(cell + Vector2Int.down);
        return hasHorizontal && hasVertical;
    }

    private static int CountAdjacentWalls(MazeGrid grid, Vector2Int cell)
    {
        int w = 0;
        if (grid.IsWall(cell + Vector2Int.up)) w++;
        if (grid.IsWall(cell + Vector2Int.down)) w++;
        if (grid.IsWall(cell + Vector2Int.left)) w++;
        if (grid.IsWall(cell + Vector2Int.right)) w++;
        return w;
    }
}
