using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Deterministic Smart Merge resolver reconciling local and cloud <see cref="ProfileData"/> saves.
/// Preserves the primary device's wallet and periodic reset windows without coin duplication while
/// taking the highest campaign/runner progression and unioning all permanent unlocks and ledgers.
/// </summary>
public static class ProfileCloudMerger
{
    public static ProfileData SmartMerge(ProfileData local, ProfileData cloud)
    {
        ProfileData cleanLocal = CloneAndMigrate(local);
        ProfileData cleanCloud = CloneAndMigrate(cloud);

        if (cleanLocal == null && cleanCloud == null)
        {
            var fresh = new ProfileData();
            fresh.MigrateIfNeeded();
            return fresh;
        }

        if (cleanLocal == null) return cleanCloud;
        if (cleanCloud == null) return cleanLocal;

        SelectPrimaryAndSecondary(cleanLocal, cleanCloud, out ProfileData primary, out ProfileData secondary);

        ProfileData merged = CloneAndMigrate(primary);
        MergeMonotonicFields(merged, secondary);
        merged.MigrateIfNeeded();
        merged.Sanitize();
        return merged;
    }

    public static bool IsFreshUntouchedProfile(ProfileData p)
    {
        if (p == null)
            return true;

        return (p.completedLevelIDs == null || p.completedLevelIDs.Count == 0)
            && p.playerExp <= 0
            && p.lifetimeCoinsCollected <= 0
            && (p.claimedRewardIds == null || p.claimedRewardIds.Count == 0)
            && (p.purchasedProductIDs == null || p.purchasedProductIDs.Count == 0)
            && !p.noAdsPurchased
            && p.bestRunnerEndlessRooms <= 0;
    }

    private static void SelectPrimaryAndSecondary(
        ProfileData local,
        ProfileData cloud,
        out ProfileData primary,
        out ProfileData secondary)
    {
        bool localFresh = IsFreshUntouchedProfile(local);
        bool cloudFresh = IsFreshUntouchedProfile(cloud);

        if (localFresh && !cloudFresh)
        {
            primary = cloud;
            secondary = local;
            return;
        }

        if (!localFresh && cloudFresh)
        {
            primary = local;
            secondary = cloud;
            return;
        }

        if (cloud.highWaterLocalTicks != local.highWaterLocalTicks)
        {
            if (cloud.highWaterLocalTicks > local.highWaterLocalTicks)
            {
                primary = cloud;
                secondary = local;
            }
            else
            {
                primary = local;
                secondary = cloud;
            }
            return;
        }

        long cloudScore = ComputeProgressionScore(cloud);
        long localScore = ComputeProgressionScore(local);
        if (cloudScore > localScore)
        {
            primary = cloud;
            secondary = local;
        }
        else
        {
            primary = local;
            secondary = cloud;
        }
    }

    private static long ComputeProgressionScore(ProfileData p)
    {
        if (p == null)
            return 0L;

        int completedCount = p.completedLevelIDs != null ? p.completedLevelIDs.Count : 0;
        int totalStars = 0;
        if (p.levelStarValues != null)
        {
            for (int i = 0; i < p.levelStarValues.Count; i++)
                totalStars += Mathf.Clamp(p.levelStarValues[i], 0, 3);
        }

        int claimedCount = p.claimedRewardIds != null ? p.claimedRewardIds.Count : 0;
        return completedCount * 1000L
            + totalStars * 100L
            + p.bestRunnerEndlessRooms * 25L
            + p.playerExp
            + claimedCount * 50L;
    }

    private static void MergeMonotonicFields(ProfileData merged, ProfileData secondary)
    {
        merged.saveSchemaVersion = Mathf.Max(merged.saveSchemaVersion, secondary.saveSchemaVersion);
        merged.playerLevel = Mathf.Max(merged.playerLevel, secondary.playerLevel);
        merged.playerExp = Mathf.Max(merged.playerExp, secondary.playerExp);
        merged.highWaterLocalTicks = Math.Max(merged.highWaterLocalTicks, secondary.highWaterLocalTicks);
        merged.totalGold = Mathf.Max(merged.totalGold, secondary.totalGold);
        merged.deaths = Mathf.Max(merged.deaths, secondary.deaths);

        merged.noAdsPurchased |= secondary.noAdsPurchased;
        merged.tutorialCompleted |= secondary.tutorialCompleted;
        merged.hasCompletedFirstLogin |= secondary.hasCompletedFirstLogin;
        merged.hasWatchedAnyAdInCampaign |= secondary.hasWatchedAnyAdInCampaign;
        merged.hasMadeAnyIapInCampaign |= secondary.hasMadeAnyIapInCampaign;
        merged.campaignAllLevelsCompletedReported |= secondary.campaignAllLevelsCompletedReported;

        UnionStringList(merged.unlockedLevelIDs, secondary.unlockedLevelIDs, ignoreCase: false);
        UnionStringList(merged.completedLevelIDs, secondary.completedLevelIDs, ignoreCase: false);
        UnionStringList(merged.unlockedSkillIDs, secondary.unlockedSkillIDs, ignoreCase: true);
        UnionStringList(merged.ownedCosmeticIds, secondary.ownedCosmeticIds, ignoreCase: false);
        UnionStringList(merged.purchasedProductIDs, secondary.purchasedProductIDs, ignoreCase: false);
        UnionStringList(merged.purchasedShopItemIDs, secondary.purchasedShopItemIDs, ignoreCase: false);
        UnionStringList(merged.claimedRewardIds, secondary.claimedRewardIds, ignoreCase: false);
        UnionStringList(merged.processedIapTransactionIds, secondary.processedIapTransactionIds, ignoreCase: false);
        UnionStringList(merged.claimedAchievementIds, secondary.claimedAchievementIds, ignoreCase: false);
        UnionStringList(merged.claimedSectorMissionIds, secondary.claimedSectorMissionIds, ignoreCase: false);
        UnionStringList(merged.claimedNewPlayerMissionIds, secondary.claimedNewPlayerMissionIds, ignoreCase: false);
        UnionStringList(merged.claimedEventTaskIds, secondary.claimedEventTaskIds, ignoreCase: false);
        UnionStringList(merged.claimedEventMilestoneIds, secondary.claimedEventMilestoneIds, ignoreCase: false);
        UnionStringList(merged.completedEventIds, secondary.completedEventIds, ignoreCase: false);
        UnionStringList(merged.usedPowerUpTypeIds, secondary.usedPowerUpTypeIds, ignoreCase: true);

        if (secondary.eventClimbIds != null && secondary.eventClimbClearedCounts != null)
        {
            int n = Mathf.Min(secondary.eventClimbIds.Count, secondary.eventClimbClearedCounts.Count);
            for (int i = 0; i < n; i++)
                merged.SetEventClearedStageCountMax(secondary.eventClimbIds[i], secondary.eventClimbClearedCounts[i]);
        }

        MergeEventStageMap(merged.eventStageStarKeys, merged.eventStageStarValues, secondary.eventStageStarKeys, secondary.eventStageStarValues, keepMinPositive: false, 0, 3);
        MergeEventStageMap(merged.eventStageMoveKeys, merged.eventStageMoveValues, secondary.eventStageMoveKeys, secondary.eventStageMoveValues, keepMinPositive: true, 1, int.MaxValue);

        if (secondary.eventLeaderboardBestKeys != null && secondary.eventLeaderboardBestScores != null)
        {
            int n = Mathf.Min(secondary.eventLeaderboardBestKeys.Count, secondary.eventLeaderboardBestScores.Count);
            for (int i = 0; i < n; i++)
            {
                bool lowerIsBetter = secondary.eventLeaderboardLowerIsBetter != null
                    && i < secondary.eventLeaderboardLowerIsBetter.Count
                    && secondary.eventLeaderboardLowerIsBetter[i];
                merged.UpdateEventLeaderboardBest(secondary.eventLeaderboardBestKeys[i], secondary.eventLeaderboardBestScores[i], lowerIsBetter);
            }
        }

        if (secondary.levelStarKeys != null)
        {
            for (int i = 0; i < secondary.levelStarKeys.Count; i++)
            {
                string levelId = secondary.levelStarKeys[i];
                if (!string.IsNullOrEmpty(levelId))
                    merged.SetLevelStarsBest(levelId, secondary.GetLevelStars(levelId));
            }
        }

        if (secondary.levelBestMoveKeys != null)
        {
            for (int i = 0; i < secondary.levelBestMoveKeys.Count; i++)
            {
                string levelId = secondary.levelBestMoveKeys[i];
                int moves = secondary.GetBestMoves(levelId);
                if (!string.IsNullOrEmpty(levelId) && moves > 0)
                    merged.SetLevelBestMoves(levelId, moves);
            }
        }

        if (secondary.powerUpLevelIds != null)
        {
            for (int i = 0; i < secondary.powerUpLevelIds.Count; i++)
            {
                string skillId = secondary.powerUpLevelIds[i];
                if (string.IsNullOrEmpty(skillId))
                    continue;

                int maxLevel = Mathf.Max(merged.GetPowerUpLevel(skillId), secondary.GetPowerUpLevel(skillId));
                merged.SetPowerUpLevel(skillId, maxLevel);
            }
        }

        merged.bestRunnerEndlessRooms = Mathf.Max(merged.bestRunnerEndlessRooms, secondary.bestRunnerEndlessRooms);
        merged.bestRunner10RoomsClears = Mathf.Max(merged.bestRunner10RoomsClears, secondary.bestRunner10RoomsClears);
        merged.bestRunner20RoomsClears = Mathf.Max(merged.bestRunner20RoomsClears, secondary.bestRunner20RoomsClears);
        merged.lifetimeRunnerRoomsCleared = Mathf.Max(merged.lifetimeRunnerRoomsCleared, secondary.lifetimeRunnerRoomsCleared);

        merged.lifetimeCoinsCollected = Mathf.Max(merged.lifetimeCoinsCollected, secondary.lifetimeCoinsCollected);
        merged.lifetimeStarsCollected = Mathf.Max(merged.lifetimeStarsCollected, secondary.lifetimeStarsCollected);
        merged.lifetimeValidLevelClears = Mathf.Max(merged.lifetimeValidLevelClears, secondary.lifetimeValidLevelClears);
        merged.lifetimeNoDeathLevelClears = Mathf.Max(merged.lifetimeNoDeathLevelClears, secondary.lifetimeNoDeathLevelClears);
        merged.lifetimeNoSkillLevelClears = Mathf.Max(merged.lifetimeNoSkillLevelClears, secondary.lifetimeNoSkillLevelClears);
        merged.lifetimeWallsBroken = Mathf.Max(merged.lifetimeWallsBroken, secondary.lifetimeWallsBroken);
        merged.lifetimePowerUpsUsed = Mathf.Max(merged.lifetimePowerUpsUsed, secondary.lifetimePowerUpsUsed);

        if (string.IsNullOrEmpty(merged.equippedPlayerSkinId) && !string.IsNullOrEmpty(secondary.equippedPlayerSkinId))
            merged.equippedPlayerSkinId = secondary.equippedPlayerSkinId;
    }

    private static void MergeEventStageMap(
        List<string> targetKeys,
        List<int> targetValues,
        List<string> sourceKeys,
        List<int> sourceValues,
        bool keepMinPositive,
        int minValue,
        int maxValue)
    {
        if (targetKeys == null || targetValues == null || sourceKeys == null || sourceValues == null)
            return;

        int n = Mathf.Min(sourceKeys.Count, sourceValues.Count);
        for (int i = 0; i < n; i++)
        {
            string key = sourceKeys[i];
            int val = sourceValues[i];
            if (string.IsNullOrEmpty(key) || (keepMinPositive && val <= 0))
                continue;

            int clamped = Mathf.Clamp(val, minValue, maxValue);
            int idx = targetKeys.IndexOf(key);
            if (idx >= 0 && idx < targetValues.Count)
            {
                int prev = Mathf.Clamp(targetValues[idx], minValue, maxValue);
                targetValues[idx] = keepMinPositive ? Mathf.Min(prev, clamped) : Mathf.Max(prev, clamped);
            }
            else
            {
                targetKeys.Add(key);
                targetValues.Add(clamped);
            }
        }
    }

    private static void UnionStringList(List<string> target, List<string> addition, bool ignoreCase)
    {
        if (target == null || addition == null || addition.Count == 0)
            return;

        StringComparer comparer = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var existing = new HashSet<string>(comparer);
        for (int i = 0; i < target.Count; i++)
        {
            if (!string.IsNullOrEmpty(target[i]))
                existing.Add(target[i]);
        }

        for (int i = 0; i < addition.Count; i++)
        {
            string entry = addition[i];
            if (!string.IsNullOrEmpty(entry) && existing.Add(entry))
                target.Add(entry);
        }
    }

    private static ProfileData CloneAndMigrate(ProfileData source)
    {
        if (source == null)
            return null;

        string json = JsonUtility.ToJson(source, false);
        ProfileData clone = SaveManager.DeserializeAndMigrateJson(json);
        if (clone == null)
        {
            clone = new ProfileData();
            clone.MigrateIfNeeded();
        }
        return clone;
    }
}
