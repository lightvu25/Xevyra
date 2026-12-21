using UnityEngine;

/// <summary>
/// Central distribution-channel feature flags for Xevyra builds.
/// Define <c>ITCH_APK_BUILD</c> in the itch.io Android APK Build Profile to ship a
/// clean standalone APK with AdMob, Google Play Billing (IAP), and Google Play Games disabled.
/// </summary>
public static class BuildDistribution
{
#if ITCH_APK_BUILD
    public const bool DefaultIsItchApkBuild = true;
#else
    public const bool DefaultIsItchApkBuild = false;
#endif

    /// <summary>
    /// Optional EditMode/PlayMode test override so both Google Play and itch.io APK
    /// behaviors can be verified deterministically without changing Scripting Define Symbols.
    /// </summary>
    public static bool? OverrideIsItchApkForTesting { get; set; }

    public static bool IsItchApk => OverrideIsItchApkForTesting ?? DefaultIsItchApkBuild;

    /// <summary>True when AdMob / UMP ads are enabled for this distribution channel.</summary>
    public static bool AdsEnabled => !IsItchApk;

    /// <summary>True when store real-money In-App Purchases are enabled for this distribution channel.</summary>
    public static bool IapEnabled => !IsItchApk;

    /// <summary>True when Google Play Games Services sign-in/cloud sync is enabled for this distribution channel.</summary>
    public static bool PlayGamesEnabled => !IsItchApk;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStaticState()
    {
        OverrideIsItchApkForTesting = null;
    }
}
