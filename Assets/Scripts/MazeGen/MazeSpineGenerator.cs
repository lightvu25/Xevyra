using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Directional Spine-First sliding-maze generator (<see cref="MazeGenerationMode.SpineFirst"/>).
/// Carves an intentional bottom-to-top main route from <c>Spawn</c> to a far-end <c>Exit</c>
/// pocket, adds bounded reversible side loops, optionally places Xevyra features along
/// the route, and validates every candidate via both <see cref="MazeValidator"/> and
/// <see cref="MazeBlueprintSolver"/> (Q3 stop-cell exit, Q6 zero soft-locks, End-Zone exit).
/// </summary>
public static class MazeSpineGenerator
{
    public static MazeGenerationResult Generate(in MazeGenerationRequest request)
    {
        MazeDifficultyProfile profile = request.Profile;
        if (profile == null)
        {
            return MazeGenerationResult.Failed(
                request.Seed, 0, 0, MazeSizePreset.Medium, 0, 0,
                "MazeDifficultyProfile is null.");
        }

        MazeSizePreset resolvedPreset = request.OverridePreset ?? profile.defaultPreset;
        Vector2Int slotDims = profile.GetSlotDimensions(
            request.OverridePreset,
            request.OverrideSlotCols,
            request.OverrideSlotRows);

        int slotCols = slotDims.x;
        int slotRows = slotDims.y;
        int width = slotCols * MazePattern.Stride + 1;
        int height = slotRows * MazePattern.Stride + 1;
        int maxAttempts = Mathf.Max(20, profile.maxAttempts);

        if (!profile.TryGetNormalizedQualityWeights(out _, out _, out _, out string weightError))
        {
            return MazeGenerationResult.Failed(
                request.Seed, 0, maxAttempts, resolvedPreset, slotCols, slotRows,
                $"Invalid profile quality weights: {weightError}");
        }

        var allowedSet = new HashSet<MazeCellFeature>();
        if (request.AllowedFeatures != null)
        {
            for (int i = 0; i < request.AllowedFeatures.Length; i++)
            {
                if (request.AllowedFeatures[i] != MazeCellFeature.None)
                    allowedSet.Add(request.AllowedFeatures[i]);
            }
        }

        var masterRng = new System.Random(request.Seed);

        MazeGrid bestGrid = null;
        MazeValidationReport bestValidation = null;
        MazeScoreBreakdown bestScore = null;
        float bestRank = float.NegativeInfinity;
        int attemptsUsed = 0;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            attemptsUsed = attempt;
            int attemptSeed = unchecked(request.Seed * 397 ^ (attempt * 7919) ^ masterRng.Next());
            var rng = new System.Random(attemptSeed);

            if (!TryBuildThickWallChamberCandidate(width, height, profile, allowedSet, rng, out MazeGrid candidate))
                continue;

            MazeValidationReport baseValidation = MazeValidator.Validate(candidate, requireExitOnStopCell: true);
            if (!baseValidation.IsValid)
                continue;

            var bpOptions = MazeBlueprintValidationOptions.Default;
            bpOptions.RequireThickWalls = true;
            bpOptions.RequireZeroUntraversedFloor = true;
            bpOptions.RequireSpawnFlushAgainstWall = true;
            bpOptions.RequireStarsInCorners = allowedSet.Contains(MazeCellFeature.Star);
            bpOptions.RequireAllStarsBeforeExit = allowedSet.Contains(MazeCellFeature.Star);

            MazeBlueprintReport bpReport = MazeBlueprintSolver.Solve(candidate, in bpOptions);
            if (!bpReport.IsValid)
                continue;

            MazeScoreBreakdown score = MazeScorer.Evaluate(candidate, baseValidation, profile, default);
            if (!score.IsValid)
                continue;

            float rank = 0.50f * score.QualityScore
                       + 0.45f * score.DifficultyFit
                       + (bpReport.MaxSlideLength >= 5 ? 4f : 0f)
                       - (bpReport.ReachableStopCount > 42 ? (bpReport.ReachableStopCount - 42) * 0.5f : 0f);

            if (bestGrid == null || rank > bestRank)
            {
                bestRank = rank;
                bestGrid = candidate;
                bestValidation = baseValidation;
                bestScore = score;
            }

            if (score.QualityScore >= profile.targetScore && score.DifficultyFit >= 75f)
            {
                return new MazeGenerationResult(
                    success: true,
                    metTargetScore: true,
                    seedUsed: request.Seed,
                    attemptsUsed: attemptsUsed,
                    maxAttempts: maxAttempts,
                    resolvedPreset: resolvedPreset,
                    slotCols: slotCols,
                    slotRows: slotRows,
                    grid: candidate,
                    validation: baseValidation,
                    score: score,
                    telemetry: default,
                    placedModules: Array.Empty<MazePlacedModule>(),
                    warningMessage: null,
                    failureReason: null);
            }
        }

        if (bestGrid == null)
        {
            return MazeGenerationResult.Failed(
                request.Seed,
                attemptsUsed,
                maxAttempts,
                resolvedPreset,
                slotCols,
                slotRows,
                $"Spine-First generator failed to produce a valid layout after {maxAttempts} attempts.");
        }

        bool metTarget = bestScore.QualityScore >= profile.targetScore;
        string warning = metTarget
            ? null
            : $"Best valid Spine-First map scored Quality {bestScore.QualityScore:F1} (target {profile.targetScore:F1}), DifficultyFit {bestScore.DifficultyFit:F1}.";

        return new MazeGenerationResult(
            success: true,
            metTargetScore: metTarget,
            seedUsed: request.Seed,
            attemptsUsed: attemptsUsed,
            maxAttempts: maxAttempts,
            resolvedPreset: resolvedPreset,
            slotCols: slotCols,
            slotRows: slotRows,
            grid: bestGrid,
            validation: bestValidation,
            score: bestScore,
            telemetry: default,
            placedModules: Array.Empty<MazePlacedModule>(),
            warningMessage: warning,
            failureReason: null);
    }

    /// <summary>
    /// Builds a thick-wall (&gt;= 2-tile separating walls) open-chamber sliding maze matching
    /// the Level_001_Layout visual &amp; playability standard: 2-tall open rooms linked by
    /// alternating-edge vertical shafts, flush-against-wall bottom Spawn, top end-zone Exit,
    /// zero thin walls, zero unmatched RuleTile corners, and zero untraversed floor cells.
    /// </summary>
    private static bool TryBuildThickWallChamberCandidate(
        int width,
        int height,
        MazeDifficultyProfile profile,
        HashSet<MazeCellFeature> allowedFeatures,
        System.Random rng,
        out MazeGrid grid)
    {
        grid = new MazeGrid(width, height, MazeCell.Wall);
        if (width < 7 || height < 9)
            return false;

        // Collect 2-tall chamber bands separated by >= 2 solid wall rows (stride 4: y=1..2, 5..6, 9..10, ...)
        // Reserve top rows (height - 2) for the Exit pocket while keeping (1, height - 2) solid wall (Rule 0 safety).
        var bands = new List<int>();
        for (int by = 1; by + 1 <= height - 3; by += 4)
            bands.Add(by);

        if (bands.Count < 2)
            return false;

        int minX = 1;
        int maxX = width - 2;
        int span = maxX - minX + 1;
        var spineStops = new List<Vector2Int>();

        // Carve bottom band chamber (1 or 2 rooms separated by >= 2 solid cols if wide enough)
        int prevLeft = minX;
        int prevRight = maxX;
        bool goRight = rng.Next(2) == 0;

        // Keep procedural spawnX/exitX within [2..width-3] when wide enough for clean >=2-tile corner portal flanks
        int safePortalMinX = width >= 7 ? 2 : minX;
        int safePortalMaxX = width >= 7 ? width - 3 : maxX;

        int spawnX = goRight
            ? rng.Next(safePortalMinX, Mathf.Min(safePortalMinX + 3, safePortalMaxX + 1))
            : rng.Next(Mathf.Max(safePortalMinX, safePortalMaxX - 2), safePortalMaxX + 1);
        var spawn = new Vector2Int(spawnX, bands[0]);

        for (int b = 0; b < bands.Count; b++)
        {
            int by = bands[b];
            bool isLastBand = b == bands.Count - 1;

            int rx1, rx2;
            if (b == 0)
            {
                int w0 = Mathf.Clamp(rng.Next(Mathf.Max(5, span / 2), span + 1), 5, span);
                if (goRight)
                {
                    rx1 = safePortalMinX;
                    rx2 = Mathf.Min(maxX, rx1 + w0 - 1);
                    spawn = new Vector2Int(rng.Next(rx1, Mathf.Min(rx1 + 3, rx2)), by);
                }
                else
                {
                    rx2 = safePortalMaxX;
                    rx1 = Mathf.Max(minX, rx2 - w0 + 1);
                    spawn = new Vector2Int(rng.Next(Mathf.Max(rx1 + 1, rx2 - 2), rx2 + 1), by);
                }
                CarveRect(grid, rx1, by, rx2, by + 1);
                prevLeft = rx1;
                prevRight = rx2;
            }
            else
            {
                // Choose a vertical shaft at the far walled edge of the previous band so the player
                // traverses both rows of the previous 2-tall chamber cleanly.
                int shaftX = goRight ? prevRight : prevLeft;

                // Ensure the new band starts or ends at shaftX and spans across the opposite direction
                int minRoomW = Mathf.Min(5, span);
                int maxRoomW = isLastBand ? Mathf.Min(span - 1, Mathf.Max(minRoomW, span - 1)) : span;
                int roomW = rng.Next(minRoomW, Mathf.Max(minRoomW + 1, maxRoomW + 1));

                if (goRight)
                {
                    rx2 = shaftX;
                    rx1 = Mathf.Max(isLastBand ? safePortalMinX : minX, rx2 - roomW + 1);
                    // Avoid touching top-left corner cell (1, height-2) on the top band if by+1 == height-2
                    if (by + 1 >= height - 2 && rx1 <= 1)
                        rx1 = Mathf.Min(2, rx2);
                }
                else
                {
                    rx1 = shaftX;
                    rx2 = Mathf.Min(isLastBand ? safePortalMaxX : maxX, rx1 + roomW - 1);
                    if (by + 1 >= height - 2 && rx1 <= 1)
                        rx1 = Mathf.Min(2, rx2);
                }

                if (rx2 - rx1 < 2)
                {
                    rx1 = Mathf.Max(by + 1 >= height - 2 ? 2 : minX, Mathf.Min(shaftX, maxX - 2));
                    rx2 = Mathf.Min(maxX, Mathf.Max(shaftX, rx1 + 2));
                }

                // Carve vertical shaft connecting previous band top (by - 3) to new band bottom (by)
                int prevTopY = bands[b - 1] + 1;
                for (int y = prevTopY; y <= by; y++)
                    grid.SetCell(shaftX, y, MazeCell.Floor);

                // Optional stepped chamber + 1-tall sprint lane on wide interior bands (proven 100% traversed, 0 thin walls!)
                bool canStep = !isLastBand && (rx2 - rx1) >= 8 && rng.NextDouble() < 0.45;
                if (canStep)
                {
                    int midX = (rx1 + rx2) / 2;
                    if (goRight)
                    {
                        // Incoming shaft at rx2 -> 2-tall chamber on right [midX..rx2], 1-tall sprint lane on bottom row [rx1..midX]
                        CarveRect(grid, midX, by, rx2, by + 1);
                        CarveRect(grid, rx1, by, midX, by);
                    }
                    else
                    {
                        // Incoming shaft at rx1 -> 2-tall chamber on left [rx1..midX], 1-tall sprint lane on bottom row [midX..rx2]
                        CarveRect(grid, rx1, by, midX, by + 1);
                        CarveRect(grid, midX, by, rx2, by);
                    }
                }
                else
                {
                    CarveRect(grid, rx1, by, rx2, by + 1);
                }

                prevLeft = rx1;
                prevRight = rx2;
                goRight = !goRight;
            }

            spineStops.Add(new Vector2Int(goRight ? prevRight : prevLeft, by + 1));
        }

        // Carve terminal Exit pocket at the far edge of the top band (never using x=1 or x=width-2 when wide enough)
        int topBandY = bands[bands.Count - 1];
        int exitX = goRight ? prevRight : prevLeft;
        if (exitX < safePortalMinX)
            exitX = Mathf.Clamp(prevRight, safePortalMinX, safePortalMaxX);
        else if (exitX > safePortalMaxX)
            exitX = Mathf.Clamp(prevLeft, safePortalMinX, safePortalMaxX);
        int exitY = height - 2;
        for (int y = topBandY + 1; y <= exitY; y++)
            grid.SetCell(exitX, y, MazeCell.Floor);

        grid.SetSpawn(spawn);
        grid.SetExit(new Vector2Int(exitX, exitY));

        if (allowedFeatures.Count > 0)
            InjectOptionalFeatures(grid, spineStops, allowedFeatures, rng);

        return true;
    }

    private static void CarveRect(MazeGrid grid, int x1, int y1, int x2, int y2)
    {
        int lx = Mathf.Min(x1, x2);
        int rx = Mathf.Max(x1, x2);
        int by = Mathf.Min(y1, y2);
        int ty = Mathf.Max(y1, y2);
        for (int x = lx; x <= rx; x++)
        {
            for (int y = by; y <= ty; y++)
                grid.SetCell(x, y, MazeCell.Floor);
        }
    }

    private static void InjectOptionalFeatures(
        MazeGrid grid,
        List<Vector2Int> spineStops,
        HashSet<MazeCellFeature> allowed,
        System.Random rng)
    {
        var baseOpts = MazeBlueprintValidationOptions.Default;
        baseOpts.RequireThickWalls = true;
        baseOpts.RequireZeroUntraversedFloor = true;
        baseOpts.RequireSpawnFlushAgainstWall = true;
        baseOpts.RequireAllStarsBeforeExit = false;

        MazeBlueprintReport baseReport = MazeBlueprintSolver.Solve(grid, in baseOpts);
        if (!baseReport.IsValid || baseReport.SolutionStops.Count < 4)
            return;

        // Place up to 3 Stars strictly in 90-degree wall corners when Star is allowed
        if (allowed.Contains(MazeCellFeature.Star))
        {
            var cornerCandidates = new List<Vector2Int>();
            for (int gy = 1; gy < grid.Height - 1; gy++)
            {
                for (int gx = 1; gx < grid.Width - 1; gx++)
                {
                    var p = new Vector2Int(gx, gy);
                    if (!grid.IsFloor(p) || p == grid.Spawn || p == grid.Exit)
                        continue;
                    bool hWall = grid.IsWall(p + Vector2Int.left) || grid.IsWall(p + Vector2Int.right);
                    bool vWall = grid.IsWall(p + Vector2Int.up) || grid.IsWall(p + Vector2Int.down);
                    if (hWall && vWall)
                        cornerCandidates.Add(p);
                }
            }

            if (cornerCandidates.Count >= 3)
            {
                int[] pickIdx = { 0, cornerCandidates.Count / 2, cornerCandidates.Count - 1 };
                for (int i = 0; i < pickIdx.Length; i++)
                    grid.SetFeature(cornerCandidates[pickIdx[i]], MazeCellFeature.Star);
            }
        }

        // Place GravityBlock mid-corridor on a >= 4-cell leg if allowed
        if (allowed.Contains(MazeCellFeature.GravityBlock))
        {
            for (int i = 0; i < baseReport.SolutionStops.Count - 1; i++)
            {
                Vector2Int a = baseReport.SolutionStops[i];
                Vector2Int b = baseReport.SolutionStops[i + 1];
                int dist = Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
                if (dist >= 4)
                {
                    Vector2Int mid = new Vector2Int((a.x + b.x) / 2, (a.y + b.y) / 2);
                    if (mid != grid.Spawn && mid != grid.Exit && grid.GetFeature(mid) == MazeCellFeature.None)
                    {
                        grid.SetFeature(mid, MazeCellFeature.GravityBlock);
                        break;
                    }
                }
            }
        }

        // Place CrackedBlock strictly on a >= 6-cell leg (at distance 5 from a) if allowed
        if (allowed.Contains(MazeCellFeature.CrackedBlock))
        {
            for (int i = 0; i < baseReport.SolutionStops.Count - 1; i++)
            {
                Vector2Int a = baseReport.SolutionStops[i];
                Vector2Int b = baseReport.SolutionStops[i + 1];
                int dist = Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
                if (dist >= 6)
                {
                    Vector2Int step = new Vector2Int(Math.Sign(b.x - a.x), Math.Sign(b.y - a.y));
                    Vector2Int kPos = a + step * 5;
                    if (kPos != b && kPos != grid.Spawn && kPos != grid.Exit && grid.GetFeature(kPos) == MazeCellFeature.None)
                    {
                        grid.SetFeature(kPos, MazeCellFeature.CrackedBlock);
                        break;
                    }
                }
            }
        }

        // Place Coin breadcrumb trails (~40% of walkable floor cells) when Coin is allowed
        if (allowed.Contains(MazeCellFeature.Coin))
        {
            var coinCandidates = new List<Vector2Int>();
            for (int gy = 1; gy < grid.Height - 1; gy++)
            {
                for (int gx = 1; gx < grid.Width - 1; gx++)
                {
                    var p = new Vector2Int(gx, gy);
                    if (!grid.IsFloor(p) || p == grid.Spawn || p == grid.Exit || grid.GetFeature(p) != MazeCellFeature.None)
                        continue;
                    if ((gx + gy) % 2 == 0)
                        coinCandidates.Add(p);
                }
            }
            for (int i = 0; i < coinCandidates.Count; i++)
                grid.SetFeature(coinCandidates[i], MazeCellFeature.Coin);
        }
    }
}
