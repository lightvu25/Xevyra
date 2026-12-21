using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Automatically reconciles local saves with Google Play Games Saved Games (<see cref="ICloudSaveProvider"/>)
/// using <see cref="ProfileCloudMerger.SmartMerge"/> on sign-in and debounces local progress uploads.
/// </summary>
public class ProfileCloudSyncService : MonoBehaviour
{
    public const string ProfileSlot = "xevyra_profile";
    private const float UploadDebounceSeconds = 3.0f;

    public static ProfileCloudSyncService Instance { get; private set; }

    public string LastSyncedUserId { get; private set; }
    public bool IsSyncing { get; private set; }

    private bool pendingUpload;
    private float nextUploadTime;
    private bool subscribedHooks;
    private PlayGamesService subscribedPlayGames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStaticState()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SpawnServiceInPlayMode()
    {
        if (!Application.isPlaying || Instance != null)
            return;

        var go = new GameObject(nameof(ProfileCloudSyncService));
        go.AddComponent<ProfileCloudSyncService>();
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        if (Instance != null && !ReferenceEquals(Instance, this))
        {
            PersistentRoot.DestroyDuplicateComponentOrGameObject(this, destroyGameObjectWhenStandalone: true);
            return;
        }

        Instance = this;
        if (Application.isPlaying && transform.parent == null)
            DontDestroyOnLoad(gameObject);

        SubscribeGlobalHooks();
    }

    private void Start()
    {
        if (!Application.isPlaying)
            return;

        TryAttachPlayGamesListener();
        PlayGamesService pg = PlayGamesService.Instance;
        if (pg != null && pg.IsAuthenticated && pg.CloudSave != null && pg.CloudSave.IsAvailable && !string.IsNullOrEmpty(pg.PlayerId))
            _ = ReconcileAndSyncAsync(pg.CloudSave, pg.PlayerId);
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        TryAttachPlayGamesListener();

        if (!pendingUpload || IsSyncing || Time.unscaledTime < nextUploadTime)
            return;

        FlushPendingSync();
    }

    private void OnDestroy()
    {
        UnsubscribeGlobalHooks();
        DetachPlayGamesListener();

        if (ReferenceEquals(Instance, this))
            Instance = null;
    }

    public async Task<bool> ReconcileAndSyncAsync(ICloudSaveProvider cloudProvider, string userId)
    {
        if (IsSyncing || cloudProvider == null || !cloudProvider.IsAvailable || string.IsNullOrEmpty(userId))
            return false;

        IsSyncing = true;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            string cloudJson = await cloudProvider.DownloadAsync(ProfileSlot);
            ProfileData local = SaveManager.loadProfile() ?? new ProfileData();
            local.MigrateIfNeeded();

            if (string.IsNullOrWhiteSpace(cloudJson))
            {
                string localJson = JsonUtility.ToJson(local, false);
                bool created = await cloudProvider.UploadAsync(ProfileSlot, localJson);
                if (created)
                {
                    LastSyncedUserId = userId;
                    pendingUpload = false;
                }
                sw.Stop();
                BootMetricsRecorder.RecordMilestoneOnce(BootMetricsRecorder.SDK_CloudSync_InitialReconcile, sw.Elapsed.TotalMilliseconds, created ? "SeededCloud" : "UploadFailed");
                return created;
            }

            ProfileData cloud = SaveManager.DeserializeAndMigrateJson(cloudJson);
            if (cloud == null)
            {
                Debug.LogWarning("[ProfileCloudSyncService] Remote payload invalid — preserving local profile.");
                string fallbackLocalJson = JsonUtility.ToJson(local, false);
                bool repaired = await cloudProvider.UploadAsync(ProfileSlot, fallbackLocalJson);
                if (repaired)
                {
                    LastSyncedUserId = userId;
                    pendingUpload = false;
                }
                sw.Stop();
                BootMetricsRecorder.RecordMilestoneOnce(BootMetricsRecorder.SDK_CloudSync_InitialReconcile, sw.Elapsed.TotalMilliseconds, repaired ? "RepairedCloud" : "RepairFailed");
                return repaired;
            }

            ProfileData merged = ProfileCloudMerger.SmartMerge(local, cloud);
            SaveManager.TrySaveMergedCloudProfile(merged);

            EconomyManager.Instance?.SyncFromCloudMergedProfile();
            ProgressionManager.Instance?.ReloadProgression();
            CosmeticService.Instance?.ReloadFromProfile();
            IAPManager.Instance?.ReloadFromProfile();
            ShopManager.Instance?.ReloadFromProfile();
            MissionService.EnsureProfileMigratedAndUpdated();

            string mergedJson = JsonUtility.ToJson(merged, false);
            bool uploaded = true;
            if (!string.Equals(mergedJson, cloudJson.Trim(), StringComparison.Ordinal))
                uploaded = await cloudProvider.UploadAsync(ProfileSlot, mergedJson);

            if (uploaded)
            {
                LastSyncedUserId = userId;
                pendingUpload = false;
            }
            sw.Stop();
            BootMetricsRecorder.RecordMilestoneOnce(BootMetricsRecorder.SDK_CloudSync_InitialReconcile, sw.Elapsed.TotalMilliseconds, uploaded ? "Merged" : "MergeUploadFailed");
            return uploaded;
        }
        catch (Exception ex)
        {
            sw.Stop();
            Debug.LogWarning($"[ProfileCloudSyncService] ReconcileAndSync failed: {ex.Message}");
            BootMetricsRecorder.RecordMilestoneOnce(BootMetricsRecorder.SDK_CloudSync_InitialReconcile, sw.Elapsed.TotalMilliseconds, "Error");
            return false;
        }
        finally
        {
            IsSyncing = false;
        }
    }

    private void SubscribeGlobalHooks()
    {
        if (subscribedHooks)
            return;

        subscribedHooks = true;
        SaveManager.OnProfileSaved += HandleLocalProfileSaved;
        Application.focusChanged += HandleApplicationFocusChanged;
        Application.quitting += HandleApplicationQuitting;
    }

    private void UnsubscribeGlobalHooks()
    {
        if (!subscribedHooks)
            return;

        subscribedHooks = false;
        SaveManager.OnProfileSaved -= HandleLocalProfileSaved;
        Application.focusChanged -= HandleApplicationFocusChanged;
        Application.quitting -= HandleApplicationQuitting;
    }

    private void TryAttachPlayGamesListener()
    {
        PlayGamesService pg = PlayGamesService.Instance;
        if (pg == null || ReferenceEquals(subscribedPlayGames, pg))
            return;

        DetachPlayGamesListener();
        subscribedPlayGames = pg;
        subscribedPlayGames.OnAuthenticationChanged += HandlePlayGamesAuthChanged;

        if (pg.IsAuthenticated && pg.CloudSave != null && pg.CloudSave.IsAvailable && !string.IsNullOrEmpty(pg.PlayerId))
            _ = ReconcileAndSyncAsync(pg.CloudSave, pg.PlayerId);
    }

    private void DetachPlayGamesListener()
    {
        if (subscribedPlayGames == null)
            return;

        subscribedPlayGames.OnAuthenticationChanged -= HandlePlayGamesAuthChanged;
        subscribedPlayGames = null;
    }

    private void HandlePlayGamesAuthChanged(bool isAuthenticated)
    {
        if (!isAuthenticated)
            return;

        PlayGamesService pg = PlayGamesService.Instance;
        if (pg != null && pg.CloudSave != null && pg.CloudSave.IsAvailable && !string.IsNullOrEmpty(pg.PlayerId))
            _ = ReconcileAndSyncAsync(pg.CloudSave, pg.PlayerId);
    }

    private void HandleLocalProfileSaved(ProfileData unusedProfile)
    {
        pendingUpload = true;
        nextUploadTime = Time.unscaledTime + UploadDebounceSeconds;
    }

    private void HandleApplicationFocusChanged(bool hasFocus)
    {
        if (!hasFocus && pendingUpload)
            FlushPendingSync();
    }

    private void HandleApplicationQuitting()
    {
        if (pendingUpload)
            FlushPendingSync();
    }

    private void FlushPendingSync()
    {
        PlayGamesService pg = PlayGamesService.Instance;
        if (pg == null || !pg.IsAuthenticated || pg.CloudSave == null || !pg.CloudSave.IsAvailable || string.IsNullOrEmpty(pg.PlayerId))
            return;

        pendingUpload = false;
        _ = ReconcileAndSyncAsync(pg.CloudSave, pg.PlayerId);
    }
}
