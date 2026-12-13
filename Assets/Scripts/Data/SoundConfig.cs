using System;
using UnityEngine;

/// <summary>
/// Semantic UI sound categories configured in <see cref="SoundConfig"/> and triggered by <see cref="UIAudio"/>.
/// </summary>
public enum UISoundType
{
    None = 0,
    ButtonClick = 1,
    TabSwitch = 2,
    PanelOpen = 3,
    PanelClose = 4,
    RewardClaim = 5,
    PurchaseSuccess = 6,
    ErrorOrLocked = 7,
    BlindBoxOpen = 8,
    VictoryPopup = 9,
    DefeatPopup = 10,
    CurrencyCountTick = 11,
    PowerUpUpgrade = 12,
    EquipItem = 13,
    ResultStarPop = 14,
    GlitchTransition = 15
}

/// <summary>
/// Configurable sound definition supporting multi-clip variation, volume scaling,
/// pitch randomization, and per-entry anti-spam cooldown.
/// </summary>
[Serializable]
public struct SoundEntry
{
    [Tooltip("One or more clips to choose from randomly when this sound is triggered.")]
    public AudioClip[] clips;

    [Range(0f, 1f)]
    [Tooltip("Playback volume multiplier (0..1).")]
    public float volume;

    [Tooltip("If true, applies random pitch variation around 1.0 using pitchVariance.")]
    public bool randomizePitch;

    [Range(0f, 0.5f)]
    [Tooltip("Pitch range offset around 1.0 (e.g., 0.08 -> [0.92, 1.08]).")]
    public float pitchVariance;

    [Min(0f)]
    [Tooltip("Minimum unscaled seconds between consecutive plays to prevent audio spam.")]
    public float minInterval;

    public bool HasClips
    {
        get
        {
            if (clips == null || clips.Length == 0)
                return false;

            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                    return true;
            }

            return false;
        }
    }

    public static SoundEntry CreateDefault(
        float defaultVolume = 0.85f,
        bool defaultRandomPitch = false,
        float defaultPitchVariance = 0.08f,
        float defaultMinInterval = 0.03f)
    {
        return new SoundEntry
        {
            clips = Array.Empty<AudioClip>(),
            volume = Mathf.Clamp01(defaultVolume),
            randomizePitch = defaultRandomPitch,
            pitchVariance = Mathf.Clamp(defaultPitchVariance, 0f, 0.5f),
            minInterval = Mathf.Max(0f, defaultMinInterval)
        };
    }

    public AudioClip GetRandomClip()
    {
        if (clips == null || clips.Length == 0)
            return null;

        if (clips.Length == 1)
            return clips[0];

        int startIndex = UnityEngine.Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip candidate = clips[(startIndex + i) % clips.Length];
            if (candidate != null)
                return candidate;
        }

        return null;
    }

    public float GetResolvedVolume()
    {
        return volume <= 0f ? 0f : Mathf.Clamp01(volume);
    }

    public float GetResolvedPitch()
    {
        if (!randomizePitch || pitchVariance <= 0.001f)
            return 1f;

        return AudioPitchUtility.GetRandomPitch(1f - pitchVariance, 1f + pitchVariance);
    }
}

/// <summary>
/// Data-driven catalog of Gameplay and UI sound entries.
/// Assign this asset to <see cref="SoundManager"/>, <see cref="EntityAudio"/>, and <see cref="UIAudio"/> in the Inspector.
/// </summary>
[CreateAssetMenu(fileName = "SoundConfig", menuName = "Game/Audio/Sound Config")]
public class SoundConfig : ScriptableObject
{
    [Header("Gameplay — Player Movement")]
    [Tooltip("Played when the player begins sliding/dashing.")]
    public SoundEntry moveStart = SoundEntry.CreateDefault(0.65f, true, 0.08f, 0.04f);

    [Tooltip("Played when the player stops against a wall at Drift (low) velocity.")]
    public SoundEntry wallImpactDrift = SoundEntry.CreateDefault(0.60f, true, 0.08f, 0.04f);

    [Tooltip("Played when the player stops against a wall at Cruise (medium) velocity.")]
    public SoundEntry wallImpactCruise = SoundEntry.CreateDefault(0.75f, true, 0.08f, 0.04f);

    [Tooltip("Played when the player slams into a wall at KineticRam (high) velocity.")]
    public SoundEntry wallImpactKinetic = SoundEntry.CreateDefault(0.90f, true, 0.06f, 0.04f);

    [Tooltip("Played when the player is deflected by an angled wedge.")]
    public SoundEntry wedgeRedirect = SoundEntry.CreateDefault(0.75f, true, 0.08f, 0.03f);

    [Tooltip("Played when the player is redirected by a VectorPad.")]
    public SoundEntry vectorPadRedirect = SoundEntry.CreateDefault(0.75f, true, 0.06f, 0.03f);

    [Tooltip("Played when a VectorLauncher fires the player in phase-launch transit.")]
    public SoundEntry vectorLauncherFire = SoundEntry.CreateDefault(0.85f, true, 0.05f, 0.05f);

    [Header("Gameplay — Kinetic Runway & Overclock")]
    [Tooltip("Short harmonic tick played on each crossed grid tile while sliding (minInterval = 0.01s for 30 u/s).")]
    public SoundEntry tileTick = SoundEntry.CreateDefault(0.35f, false, 0f, 0.01f);

    [Tooltip("Played when player speed crosses into Cruise tier.")]
    public SoundEntry tierUpCruise = SoundEntry.CreateDefault(0.55f, false, 0f, 0.08f);

    [Tooltip("Played when player speed crosses into KineticRam tier.")]
    public SoundEntry tierUpKinetic = SoundEntry.CreateDefault(0.70f, false, 0f, 0.08f);

    [Tooltip("Played when a BrakeTile or GravityBlock magnetically anchors the player.")]
    public SoundEntry brakeAnchor = SoundEntry.CreateDefault(0.55f, true, 0.05f, 0.04f);

    [Tooltip("Played when CloseCallDetector triggers a razor-thin hazard escape.")]
    public SoundEntry closeCallChime = SoundEntry.CreateDefault(0.75f, false, 0f, 0.08f);

    [Header("Gameplay — World & Level Flow")]
    [Tooltip("Played when a CrackedBlock is smashed.")]
    public SoundEntry crackedWallBreak = SoundEntry.CreateDefault(0.90f, true, 0.08f, 0.03f);

    [Tooltip("Played when a BrittleFloor cracks under Drift velocity.")]
    public SoundEntry brittleCrack = SoundEntry.CreateDefault(0.65f, true, 0.08f, 0.04f);

    [Tooltip("Played when a BrittleFloor or FailingTile shatters/collapses.")]
    public SoundEntry brittleShatter = SoundEntry.CreateDefault(0.80f, true, 0.08f, 0.03f);

    [Tooltip("Played when a FailingTile arms its collapse timer.")]
    public SoundEntry failingTileArm = SoundEntry.CreateDefault(0.65f, true, 0.05f, 0.05f);

    [Tooltip("Played when a CircuitSwitch toggles state.")]
    public SoundEntry circuitSwitchToggle = SoundEntry.CreateDefault(0.80f, true, 0.05f, 0.04f);

    [Tooltip("Played when an EnergyGate opens.")]
    public SoundEntry energyGateOpen = SoundEntry.CreateDefault(0.75f, true, 0.04f, 0.06f);

    [Tooltip("Played when an EnergyGate closes.")]
    public SoundEntry energyGateClose = SoundEntry.CreateDefault(0.75f, true, 0.04f, 0.06f);

    [Tooltip("Played when a PulseLaser or OverloadedFloor enters its Active phase.")]
    public SoundEntry hazardPulseActivate = SoundEntry.CreateDefault(0.45f, true, 0.06f, 0.12f);

    [Tooltip("Played when a BreachSequencer timeline event fires.")]
    public SoundEntry breachAlarm = SoundEntry.CreateDefault(0.75f, false, 0f, 0.25f);

    [Tooltip("Played when entering a new room in Maze Runner mode.")]
    public SoundEntry runnerRoomClear = SoundEntry.CreateDefault(0.80f, false, 0f, 0.15f);

    [Tooltip("Played when the player revives mid-run.")]
    public SoundEntry playerRevive = SoundEntry.CreateDefault(0.85f, false, 0f, 0.15f);

    [Tooltip("Played when a level starts / player enters the level.")]
    public SoundEntry levelStart = SoundEntry.CreateDefault(0.75f, false, 0f, 0.10f);

    [Tooltip("Played when the player reaches the goal / completes the level.")]
    public SoundEntry goalReached = SoundEntry.CreateDefault(0.90f, false, 0f, 0.10f);

    [Tooltip("Played when the player contacts a hazard or trap.")]
    public SoundEntry hazardHit = SoundEntry.CreateDefault(0.85f, true, 0.06f, 0.05f);

    [Tooltip("Played when the level fails.")]
    public SoundEntry levelFailed = SoundEntry.CreateDefault(0.80f, false, 0f, 0.10f);

    [Header("Gameplay — Power-Ups & Pickups")]
    [Tooltip("Fallback sound when any power-up is activated without a dedicated entry.")]
    public SoundEntry powerUpActivated = SoundEntry.CreateDefault(0.85f, true, 0.06f, 0.04f);

    [Tooltip("Played when Shield (Inertia Core) activates.")]
    public SoundEntry powerUpShield = SoundEntry.CreateDefault(0.85f, true, 0.05f, 0.05f);

    [Tooltip("Played when Shield absorbs a hazard impact.")]
    public SoundEntry powerUpShieldBlock = SoundEntry.CreateDefault(0.85f, true, 0.06f, 0.05f);

    [Tooltip("Played when Magnet (Gravity Lens) activates.")]
    public SoundEntry powerUpMagnet = SoundEntry.CreateDefault(0.80f, true, 0.05f, 0.05f);

    [Tooltip("Played when Breaker (Kinetic Surge) activates.")]
    public SoundEntry powerUpBreaker = SoundEntry.CreateDefault(0.90f, true, 0.05f, 0.05f);

    [Tooltip("Played when Echo (Temporal Anchor) places an anchor.")]
    public SoundEntry powerUpEchoPlace = SoundEntry.CreateDefault(0.80f, true, 0.05f, 0.05f);

    [Tooltip("Played when Echo returns/rescues the player to the anchor.")]
    public SoundEntry powerUpEchoReturn = SoundEntry.CreateDefault(0.85f, true, 0.04f, 0.05f);

    [Tooltip("Played when Teleport (Phase Blink) warps the player.")]
    public SoundEntry powerUpTeleport = SoundEntry.CreateDefault(0.85f, true, 0.05f, 0.05f);

    [Tooltip("Played when Freeze (Time Dilation) activates.")]
    public SoundEntry powerUpFreeze = SoundEntry.CreateDefault(0.85f, false, 0f, 0.05f);

    [Tooltip("Fallback sound when a Coin collectible has no custom collectSfx assigned.")]
    public SoundEntry coinCollect = SoundEntry.CreateDefault(0.85f, true, 0.08f, 0.02f);

    [Tooltip("Fallback sound when a Star collectible has no custom collectSfx assigned.")]
    public SoundEntry starCollect = SoundEntry.CreateDefault(0.85f, true, 0.08f, 0.02f);

    [Header("UI — Interactive & Feedback")]
    public SoundEntry buttonClick = SoundEntry.CreateDefault(0.75f, true, 0.05f, 0.03f);
    public SoundEntry tabSwitch = SoundEntry.CreateDefault(0.75f, true, 0.05f, 0.03f);
    public SoundEntry panelOpen = SoundEntry.CreateDefault(0.70f, false, 0f, 0.05f);
    public SoundEntry panelClose = SoundEntry.CreateDefault(0.65f, false, 0f, 0.05f);
    public SoundEntry rewardClaim = SoundEntry.CreateDefault(0.85f, false, 0f, 0.05f);
    public SoundEntry purchaseSuccess = SoundEntry.CreateDefault(0.85f, false, 0f, 0.05f);
    public SoundEntry errorOrLocked = SoundEntry.CreateDefault(0.80f, false, 0f, 0.05f);
    public SoundEntry blindBoxOpen = SoundEntry.CreateDefault(0.85f, false, 0f, 0.05f);
    public SoundEntry victoryPopup = SoundEntry.CreateDefault(0.85f, false, 0f, 0.10f);
    public SoundEntry defeatPopup = SoundEntry.CreateDefault(0.85f, false, 0f, 0.10f);
    [Tooltip("Tick sound played repeatedly while Coin/Gem counters animate from current value to the new total.")]
    public SoundEntry currencyCountTick = SoundEntry.CreateDefault(0.65f, true, 0.06f, 0.045f);
    public SoundEntry powerUpUpgrade = SoundEntry.CreateDefault(0.85f, false, 0f, 0.05f);
    public SoundEntry equipItem = SoundEntry.CreateDefault(0.75f, true, 0.04f, 0.04f);
    public SoundEntry resultStarPop = SoundEntry.CreateDefault(0.80f, false, 0f, 0.04f);
    public SoundEntry glitchTransition = SoundEntry.CreateDefault(0.55f, true, 0.06f, 0.08f);

    /// <summary>
    /// Resolves the dedicated activation <see cref="SoundEntry"/> for <paramref name="type"/>,
    /// falling back to <see cref="powerUpActivated"/> if unassigned.
    /// </summary>
    public SoundEntry GetPowerUpActivateEntry(PowerUpType type)
    {
        SoundEntry dedicated = type switch
        {
            PowerUpType.Shield => powerUpShield,
            PowerUpType.Magnet => powerUpMagnet,
            PowerUpType.Breaker => powerUpBreaker,
            PowerUpType.Echo => powerUpEchoPlace,
            PowerUpType.Teleport => powerUpTeleport,
            PowerUpType.Freeze => powerUpFreeze,
            _ => powerUpActivated
        };

        return dedicated.HasClips ? dedicated : powerUpActivated;
    }

    /// <summary>
    /// Resolves the appropriate wall impact <see cref="SoundEntry"/> for the given <see cref="VelocityTier"/>,
    /// falling back to adjacent tiers if a tier has no clips assigned.
    /// </summary>
    public SoundEntry GetWallImpactByTier(VelocityTier tier)
    {
        switch (tier)
        {
            case VelocityTier.KineticRam:
                if (wallImpactKinetic.HasClips) return wallImpactKinetic;
                if (wallImpactCruise.HasClips) return wallImpactCruise;
                return wallImpactDrift;

            case VelocityTier.Cruise:
                if (wallImpactCruise.HasClips) return wallImpactCruise;
                if (wallImpactDrift.HasClips) return wallImpactDrift;
                return wallImpactKinetic;

            default:
                if (wallImpactDrift.HasClips) return wallImpactDrift;
                if (wallImpactCruise.HasClips) return wallImpactCruise;
                return wallImpactKinetic;
        }
    }

    /// <summary>
    /// Resolves a semantic <see cref="UISoundType"/> to its configured <see cref="SoundEntry"/>.
    /// </summary>
    public bool TryGetUISound(UISoundType soundType, out SoundEntry entry)
    {
        switch (soundType)
        {
            case UISoundType.ButtonClick:
                entry = buttonClick;
                return entry.HasClips;

            case UISoundType.TabSwitch:
                entry = tabSwitch.HasClips ? tabSwitch : buttonClick;
                return entry.HasClips;

            case UISoundType.PanelOpen:
                entry = panelOpen;
                return entry.HasClips;

            case UISoundType.PanelClose:
                entry = panelClose;
                return entry.HasClips;

            case UISoundType.RewardClaim:
                entry = rewardClaim;
                return entry.HasClips;

            case UISoundType.PurchaseSuccess:
                entry = purchaseSuccess.HasClips ? purchaseSuccess : rewardClaim;
                return entry.HasClips;

            case UISoundType.ErrorOrLocked:
                entry = errorOrLocked;
                return entry.HasClips;

            case UISoundType.BlindBoxOpen:
                entry = blindBoxOpen.HasClips ? blindBoxOpen : rewardClaim;
                return entry.HasClips;

            case UISoundType.VictoryPopup:
                entry = victoryPopup.HasClips ? victoryPopup : rewardClaim;
                return entry.HasClips;

            case UISoundType.DefeatPopup:
                entry = defeatPopup.HasClips ? defeatPopup : errorOrLocked;
                return entry.HasClips;

            case UISoundType.CurrencyCountTick:
                entry = currencyCountTick.HasClips ? currencyCountTick : coinCollect;
                return entry.HasClips;

            case UISoundType.PowerUpUpgrade:
                entry = powerUpUpgrade.HasClips
                    ? powerUpUpgrade
                    : (purchaseSuccess.HasClips ? purchaseSuccess : rewardClaim);
                return entry.HasClips;

            case UISoundType.EquipItem:
                entry = equipItem.HasClips ? equipItem : buttonClick;
                return entry.HasClips;

            case UISoundType.ResultStarPop:
                entry = resultStarPop.HasClips ? resultStarPop : starCollect;
                return entry.HasClips;

            case UISoundType.GlitchTransition:
                entry = glitchTransition;
                return entry.HasClips;

            default:
                entry = default;
                return false;
        }
    }
}
