using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class EventDetailPopupUI : MonoBehaviour, IUIPanel
{
    [Header("Header & Rules")]
    [SerializeField] private Button closeButton;
    [Tooltip("Event banner background Image (e.g. MaskBackground/Background). Falls back to child 'Background' under Backdrop Layer if left unassigned.")]
    [SerializeField] private Image eventBannerBackgroundImage;
    [FormerlySerializedAs("heroBannerImage")]
    [SerializeField] private Image eventBannerIconImage;
    [Tooltip("Automatically apply SetNativeSize() whenever the event banner icon sprite/frames update.")]
    [SerializeField] private bool setIconNativeSize = true;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text rulesDescriptionText;
    [SerializeField] private TMP_Text daysLeftText;

    [Header("Summary Progress (ProgressBarWithMilestones Mode)")]
    [Tooltip("Optional container hidden automatically when ProgressMode == ClearAllOnly. Falls back to eventProgressSlider.")]
    [SerializeField] private GameObject progressSectionRoot;
    [SerializeField] private Slider eventProgressSlider;
    [SerializeField] private Image eventProgressFill;
    [SerializeField] private TMP_Text eventProgressText;
    [SerializeField] private Color progressCoveredTextColor = new Color(0.078f, 0.094f, 0.141f, 1f);
    [SerializeField] private Button topRewardChestButton;
    [SerializeField] private Image topRewardChestImage;
    [SerializeField, Range(0.1f, 1f)] private float claimedChestAlpha = 0.55f;
    [SerializeField] private List<MissionMilestoneWidget> milestoneWidgets = new List<MissionMilestoneWidget>();
    [SerializeField] private bool autoPositionMilestonesOnSlider = true;

    [Header("Level Climb Status (Optional)")]
    [SerializeField] private TMP_Text stageStatusText;

    [Header("Event Task List (TaskChecklist Mode)")]
    [SerializeField] private GameObject taskListSectionRoot;
    [SerializeField] private Transform taskRowContainer;
    [SerializeField] private GameObject taskRowPrefab;

    [Header("Call-To-Action")]
    [SerializeField] private Button ctaActionButton;

    [Header("Optional Leaderboard")]
    [SerializeField] private GameObject leaderboardSectionRoot;
    [SerializeField] private Transform leaderboardRowContainer;
    [SerializeField] private GameObject leaderboardRowPrefab;

    [Header("Optional Animation")]
    [SerializeField] private UIPanelAnimator panelAnimator;

    [Header("Card Expand & Content Reveal Animation")]
    [SerializeField] private bool useCardExpandTransition = true;
    [SerializeField] private RectTransform backdropLayer;
    [SerializeField] private RectTransform frameLayer;
    [SerializeField, Min(0.01f)] private float backdropFadeDuration = 0.16f;
    [SerializeField, Min(0.01f)] private float revealItemDuration = 0.24f;
    [SerializeField, Min(0f)] private float revealStaggerInterval = 0.045f;
    [SerializeField, Min(0.01f)] private float hideItemDuration = 0.16f;
    [SerializeField, Min(0f)] private float hideStaggerInterval = 0.02f;
    [SerializeField] private float revealSlideOffsetY = 28f;
    [SerializeField, Range(0.5f, 1f)] private float revealPopFromScale = 0.88f;

    private readonly List<MissionRowWidget> spawnedRows = new List<MissionRowWidget>();
    private readonly List<EventLeaderboardRowWidget> spawnedLeaderboardRows = new List<EventLeaderboardRowWidget>();
    private readonly Dictionary<RectTransform, Vector2> baseAnchoredPositions = new Dictionary<RectTransform, Vector2>();
    private readonly Dictionary<RectTransform, Vector3> baseLocalScales = new Dictionary<RectTransform, Vector3>();
    private readonly List<(RectTransform rect, bool usePop)> revealItemsScratch = new List<(RectTransform rect, bool usePop)>();
    private readonly HashSet<RectTransform> revealItemSetScratch = new HashSet<RectTransform>();
    private readonly List<RectTransform> animatedRowsScratch = new List<RectTransform>();
    private GameEventDefinition boundEvent;
    private bool buttonsBound;
    private bool subscribed;
    private bool isAnimatingRowClaim;
    private int leaderboardRequestVersion;
    private struct BannerImageDefaultVisual
    {
        public bool captured;
        public Image target;
        public Sprite defaultSprite;
        public Color defaultColor;
        public Vector2 defaultSizeDelta;
        public bool hadLoopAnimator;
        public bool hadUnityAnimator;
        public float defaultFps;
        public bool defaultSetNativeSize;
        public List<Sprite> defaultFrames;
    }

    private BannerImageDefaultVisual defaultBackgroundVisual;
    private BannerImageDefaultVisual defaultIconVisual;
    private Sequence contentSequence;
    private bool isClosingTransition;
    private bool suppressExternalHideNotification;

    public GameEventDefinition BoundEvent => boundEvent;
    public Image EventBannerBackgroundImage => ResolveEventBannerBackgroundImage();
    public Image EventBannerIconImage => eventBannerIconImage;
    public Image HeroBannerImage => eventBannerIconImage;
    public IReadOnlyList<MissionRowWidget> SpawnedRows => spawnedRows;
    public GameObject LeaderboardSectionRoot => leaderboardSectionRoot;
    public IReadOnlyList<EventLeaderboardRowWidget> SpawnedLeaderboardRows => spawnedLeaderboardRows;
    public Button TopRewardChestButton => topRewardChestButton;
    public Button CtaActionButton => ctaActionButton;
    public Slider EventProgressSlider => eventProgressSlider;
    public TMP_Text EventProgressText => eventProgressText;
    public TMP_Text StageStatusText => stageStatusText;

    private void Awake()
    {
        SuppressLegacyPanelAnimatorIfNeeded();
        ResolveLayerRefs();
        CaptureDefaultBannerVisual(ResolveEventBannerBackgroundImage(), ref defaultBackgroundVisual);
        CaptureDefaultBannerVisual(eventBannerIconImage, ref defaultIconVisual);
        ConfigureNonBlockingSlider();
        if (topRewardChestButton != null)
            MissionMilestoneWidget.EnsureOpaqueButtonColors(topRewardChestButton);
        BindButtons();
    }

    private void OnEnable()
    {
        SuppressLegacyPanelAnimatorIfNeeded();
        ConfigureNonBlockingSlider();
        BindButtons();
        Subscribe();
        RefreshAll();
    }

    private void OnDisable()
    {
        KillContentSequence();
        RestoreAllAnimatedElementsImmediate();
        isClosingTransition = false;
        isAnimatingRowClaim = false;
        leaderboardRequestVersion++;
        Unsubscribe();
    }

    private void OnDestroy()
    {
        KillContentSequence();
        isClosingTransition = false;
        isAnimatingRowClaim = false;
        leaderboardRequestVersion++;
        ClearSpawnedLeaderboardRows();
        Unsubscribe();
        UnbindButtons();
    }

    public void BindEvent(GameEventDefinition definition)
    {
        boundEvent = definition;
        if (gameObject.activeInHierarchy)
            RefreshAll();
    }

    public void PrepareImmediateCloseFromHeroTransition()
    {
        suppressExternalHideNotification = true;
    }

    public void Show()
    {
        SuppressLegacyPanelAnimatorIfNeeded();
        isClosingTransition = false;
        BindButtons();

        if (useCardExpandTransition)
        {
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
        }
        else if (panelAnimator != null)
        {
            panelAnimator.PlayIn();
        }
        else
        {
            gameObject.SetActive(true);
        }

        RefreshAll();

        if (useCardExpandTransition)
            PlayContentRevealAnimation();
    }

    public void Hide()
    {
        KillContentSequence();
        RestoreAllAnimatedElementsImmediate();
        isClosingTransition = false;

        bool notifyExternal = !suppressExternalHideNotification;
        suppressExternalHideNotification = false;

        if (useCardExpandTransition)
        {
            gameObject.SetActive(false);
        }
        else if (panelAnimator != null && gameObject.activeInHierarchy)
        {
            panelAnimator.PlayOut(() => gameObject.SetActive(false));
        }
        else
        {
            gameObject.SetActive(false);
        }

        if (notifyExternal)
            ResolveEventPanel()?.NotifyDetailPopupHiddenExternally();
    }

    public void RefreshAll()
    {
        if (isAnimatingRowClaim || boundEvent == null)
            return;

        EventService.EnsureInitialized();
        RefreshHeaderAndSummary();
        RefreshMilestonesAndChest();
        RefreshLeaderboardSection();
        RefreshTasksList();
    }

    private void RefreshHeaderAndSummary()
    {
        BindBannerVisual(
            ResolveEventBannerBackgroundImage(),
            boundEvent.DetailBannerFrames,
            boundEvent.DetailBannerSprite,
            boundEvent.BannerAnimationFps,
            useNativeSize: false,
            ref defaultBackgroundVisual);

        BindBannerVisual(
            eventBannerIconImage,
            boundEvent.BannerIconFrames,
            boundEvent.BannerIconSprite,
            boundEvent.BannerAnimationFps,
            useNativeSize: setIconNativeSize,
            ref defaultIconVisual);

        if (titleText != null)
            titleText.text = boundEvent.Title;

        if (rulesDescriptionText != null)
            rulesDescriptionText.text = boundEvent.DetailRulesText;

        if (daysLeftText != null)
            daysLeftText.text = EventService.FormatRemainingTime(boundEvent);

        bool showProgressBar = boundEvent.ProgressMode == EventProgressMode.ProgressBarWithMilestones;
        SetProgressSectionVisible(showProgressBar);

        if (showProgressBar)
        {
            EventService.GetProgressBarValues(boundEvent, out int currentProg, out int maxProg);
            int safeMax = Mathf.Max(1, maxProg);
            int clamped = Mathf.Clamp(currentProg, 0, safeMax);

            if (eventProgressSlider != null)
            {
                eventProgressSlider.minValue = 0f;
                eventProgressSlider.maxValue = safeMax;
                eventProgressSlider.wholeNumbers = false;
                eventProgressSlider.value = clamped;
            }
            else if (eventProgressFill != null)
            {
                eventProgressFill.fillAmount = Mathf.Clamp01((float)clamped / safeMax);
            }

            if (eventProgressText != null)
            {
                eventProgressText.text = $"{currentProg}/{maxProg}";
                UIProgressTextCharacterColorizer.EnsureAndRefresh(
                    eventProgressText,
                    eventProgressSlider,
                    eventProgressFill,
                    progressCoveredTextColor);
            }
        }

        bool isLevelClimb = boundEvent.GameplayMode == EventGameplayMode.LevelClimb;
        if (stageStatusText != null)
        {
            stageStatusText.gameObject.SetActive(isLevelClimb);
            if (isLevelClimb)
            {
                int totalStages = boundEvent.EventLevels != null ? boundEvent.EventLevels.Count : 0;
                int cleared = EventService.GetClearedStageCount(boundEvent);
                if (totalStages <= 0)
                    stageStatusText.text = "NO STAGES CONFIGURED";
                else if (EventService.IsEventAllStagesCleared(boundEvent))
                    stageStatusText.text = $"ALL {totalStages} STAGES CLEARED!";
                else
                    stageStatusText.text = $"STAGE {Mathf.Min(cleared + 1, totalStages)}/{totalStages}";
            }
        }

        if (ctaActionButton != null)
        {
            if (isLevelClimb)
            {
                int nextStage = EventService.GetNextPlayableStageIndex(boundEvent);
                bool hasLevels = boundEvent.EventLevels != null && boundEvent.EventLevels.Count > 0;
                ctaActionButton.gameObject.SetActive(hasLevels);
                ctaActionButton.interactable = hasLevels && EventService.IsEventActive(boundEvent) && nextStage >= 0;
            }
            else
            {
                bool showCta = boundEvent.CtaActionType != EventBannerActionType.OpenEventDetailPopup;
                ctaActionButton.gameObject.SetActive(showCta);
                ctaActionButton.interactable = true;
            }
        }
    }

    private void SetProgressSectionVisible(bool visible)
    {
        if (progressSectionRoot != null)
        {
            progressSectionRoot.SetActive(visible);
        }
        else
        {
            if (eventProgressSlider != null)
                eventProgressSlider.gameObject.SetActive(visible);
            if (topRewardChestButton != null)
                topRewardChestButton.gameObject.SetActive(visible);
        }

        if (milestoneWidgets != null)
        {
            for (int i = 0; i < milestoneWidgets.Count; i++)
            {
                if (milestoneWidgets[i] != null && !visible)
                    milestoneWidgets[i].gameObject.SetActive(false);
            }
        }
    }

    private void RefreshMilestonesAndChest()
    {
        bool showProgress = boundEvent.ProgressMode == EventProgressMode.ProgressBarWithMilestones;
        if (!showProgress)
            return;

        IReadOnlyList<EventMilestoneEntry> milestones = boundEvent.Milestones;
        EventService.GetProgressBarValues(boundEvent, out _, out int maxProgress);
        RectTransform sliderRect = eventProgressSlider != null ? eventProgressSlider.GetComponent<RectTransform>() : null;

        if (milestoneWidgets != null)
        {
            for (int i = 0; i < milestoneWidgets.Count; i++)
            {
                MissionMilestoneWidget widget = milestoneWidgets[i];
                if (widget == null)
                    continue;

                bool hasEntry = milestones != null && i < milestones.Count && !string.IsNullOrEmpty(milestones[i].milestoneId);
                widget.gameObject.SetActive(hasEntry);
                if (!hasEntry)
                    continue;

                EventMilestoneEntry entry = milestones[i];
                bool complete = EventService.IsMilestoneComplete(boundEvent, entry);
                bool claimed = EventService.IsMilestoneClaimed(boundEvent, entry);
                widget.BindEventMilestone(entry, complete, claimed, OnMilestoneWidgetClicked);

                if (autoPositionMilestonesOnSlider && sliderRect != null && widget.transform.parent == sliderRect.parent)
                    PositionMilestoneAlongSlider(widget.GetComponent<RectTransform>(), sliderRect, entry.requiredProgress, maxProgress);
            }
        }

        if (topRewardChestButton == null)
            return;

        MissionMilestoneWidget.EnsureOpaqueButtonColors(topRewardChestButton);

        bool hasMilestones = milestones != null && milestones.Count > 0;
        topRewardChestButton.gameObject.SetActive(hasMilestones);
        if (!hasMilestones)
            return;

        EventMilestoneEntry finalMilestone = milestones[milestones.Count - 1];
        bool anyClaimable = EventService.TryGetFirstClaimableMilestone(boundEvent, out _);

        if (topRewardChestImage != null)
        {
            bool finalClaimed = EventService.IsMilestoneClaimed(boundEvent, finalMilestone);
            bool finalComplete = EventService.IsMilestoneComplete(boundEvent, finalMilestone);
            Sprite chestSprite = finalClaimed && finalMilestone.claimedSprite != null
                ? finalMilestone.claimedSprite
                : ((finalComplete || finalClaimed) && finalMilestone.completeSprite != null
                    ? finalMilestone.completeSprite
                    : finalMilestone.incompleteSprite);

            if (chestSprite != null)
                topRewardChestImage.sprite = chestSprite;

            bool hasClaimedArt = finalClaimed && finalMilestone.claimedSprite != null;
            float targetAlpha = (finalClaimed && !hasClaimedArt) ? claimedChestAlpha : 1f;
            topRewardChestImage.color = new Color(1f, 1f, 1f, targetAlpha);
        }

        topRewardChestButton.interactable = anyClaimable;
        topRewardChestButton.transform.DOKill();
        topRewardChestButton.transform
            .DOScale(anyClaimable ? 1.1f : 1f, 0.2f)
            .SetEase(anyClaimable ? Ease.OutBack : Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(topRewardChestButton.gameObject);
    }

    private static void PositionMilestoneAlongSlider(
        RectTransform widgetRect,
        RectTransform sliderRect,
        int requiredProgress,
        int maxProgress)
    {
        if (widgetRect == null || sliderRect == null || maxProgress <= 0)
            return;

        float width = sliderRect.rect.width > 1f ? sliderRect.rect.width : Mathf.Abs(sliderRect.sizeDelta.x);
        if (width <= 1f)
            return;

        float ratio = Mathf.Clamp01((float)requiredProgress / maxProgress);
        float leftEdgeX = sliderRect.anchoredPosition.x - (width * sliderRect.pivot.x);
        Vector2 pos = widgetRect.anchoredPosition;
        pos.x = leftEdgeX + (width * ratio);
        widgetRect.anchoredPosition = pos;
    }

    private void RefreshLeaderboardSection()
    {
        bool showLeaderboard = boundEvent != null && boundEvent.EnableLeaderboard;
        SetLeaderboardSectionVisible(showLeaderboard);

        if (!showLeaderboard)
        {
            leaderboardRequestVersion++;
            ClearSpawnedLeaderboardRows();
            return;
        }

        // Render cached/local leaderboard score immediately (also works offline or in Editor)
        List<PlayGamesLeaderboardEntry> initialEntries = BuildMergedLeaderboardEntries(boundEvent, null);
        PopulateLeaderboardRows(initialEntries);

        PlayGamesService pg = PlayGamesService.Instance;
        if (pg != null && pg.IsAuthenticated && !string.IsNullOrWhiteSpace(boundEvent.LeaderboardKey))
        {
            int reqVersion = ++leaderboardRequestVersion;
            RefreshLeaderboardOnlineAsync(boundEvent, reqVersion);
        }
    }

    private void SetLeaderboardSectionVisible(bool visible)
    {
        if (leaderboardSectionRoot != null)
        {
            leaderboardSectionRoot.SetActive(visible);
        }
        else if (leaderboardRowContainer != null)
        {
            ScrollRect parentScroll = leaderboardRowContainer.GetComponentInParent<ScrollRect>(true);
            if (parentScroll != null && parentScroll.gameObject != gameObject)
                parentScroll.gameObject.SetActive(visible);
            else if (leaderboardRowContainer.gameObject != gameObject)
                leaderboardRowContainer.gameObject.SetActive(visible);
        }
    }

    private async void RefreshLeaderboardOnlineAsync(GameEventDefinition targetEvent, int reqVersion)
    {
        PlayGamesService pg = PlayGamesService.Instance;
        if (pg == null || targetEvent == null || !pg.IsAuthenticated)
            return;

        IReadOnlyList<PlayGamesLeaderboardEntry> remote =
            await pg.LoadLeaderboardEntriesAsync(targetEvent.LeaderboardKey, 20);

        if (this == null || !isActiveAndEnabled || boundEvent != targetEvent || reqVersion != leaderboardRequestVersion)
            return;

        List<PlayGamesLeaderboardEntry> merged = BuildMergedLeaderboardEntries(targetEvent, remote);
        PopulateLeaderboardRows(merged);
    }

    private static List<PlayGamesLeaderboardEntry> BuildMergedLeaderboardEntries(
        GameEventDefinition targetEvent,
        IReadOnlyList<PlayGamesLeaderboardEntry> remoteEntries)
    {
        var result = new List<PlayGamesLeaderboardEntry>();
        if (targetEvent == null)
            return result;

        bool hasLocal = EventService.TryGetLeaderboardDisplayScore(targetEvent, out long localScore, out bool lowerIsBetter);
        PlayGamesService pg = PlayGamesService.Instance;
        string localUserId = pg != null ? pg.PlayerId : null;
        string localDisplayName = (pg != null && !string.IsNullOrWhiteSpace(pg.DisplayName)) ? pg.DisplayName : "YOU";

        bool localMerged = false;
        if (remoteEntries != null)
        {
            for (int i = 0; i < remoteEntries.Count; i++)
            {
                PlayGamesLeaderboardEntry entry = remoteEntries[i];
                if (entry.score <= 0L && !entry.isLocalPlayer)
                    continue;

                bool isLocal = entry.isLocalPlayer
                    || (!string.IsNullOrEmpty(localUserId) && entry.userId == localUserId);
                if (isLocal)
                {
                    entry.isLocalPlayer = true;
                    if (string.IsNullOrWhiteSpace(entry.displayName))
                        entry.displayName = localDisplayName;
                    if (hasLocal && localScore > 0L)
                    {
                        entry.score = lowerIsBetter
                            ? (entry.score > 0L ? System.Math.Min(entry.score, localScore) : localScore)
                            : System.Math.Max(entry.score, localScore);
                    }
                    localMerged = true;
                }

                result.Add(entry);
            }
        }

        if (hasLocal && localScore > 0L && !localMerged)
        {
            result.Add(new PlayGamesLeaderboardEntry
            {
                userId = !string.IsNullOrEmpty(localUserId) ? localUserId : "local_player",
                displayName = localDisplayName,
                score = localScore,
                isLocalPlayer = true
            });
        }

        result.Sort((a, b) =>
        {
            int cmp = lowerIsBetter ? a.score.CompareTo(b.score) : b.score.CompareTo(a.score);
            return cmp != 0 ? cmp : b.isLocalPlayer.CompareTo(a.isLocalPlayer);
        });

        for (int i = 0; i < result.Count; i++)
        {
            PlayGamesLeaderboardEntry item = result[i];
            item.rank = i + 1;
            result[i] = item;
        }

        return result;
    }

    private void PopulateLeaderboardRows(List<PlayGamesLeaderboardEntry> entries)
    {
        ClearSpawnedLeaderboardRows();

        if (leaderboardRowContainer != null && leaderboardRowPrefab != null && entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                GameObject rowObj = Instantiate(leaderboardRowPrefab, leaderboardRowContainer, false);
                if (!rowObj.TryGetComponent(out EventLeaderboardRowWidget row))
                {
                    Debug.LogError("[EventDetailPopupUI] Assigned leaderboardRowPrefab is missing EventLeaderboardRowWidget component.", this);
                    if (Application.isPlaying)
                        Destroy(rowObj);
                    else
                        DestroyImmediate(rowObj);
                    break;
                }

                rowObj.transform.localScale = Vector3.one;
                rowObj.SetActive(true);
                row.Bind(entries[i]);
                spawnedLeaderboardRows.Add(row);
            }

            if (leaderboardRowContainer is RectTransform containerRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
                ScrollRect scroll = containerRect.GetComponentInParent<ScrollRect>();
                if (scroll != null)
                    scroll.verticalNormalizedPosition = 1f;
            }
        }
    }

    private void ClearSpawnedLeaderboardRows()
    {
        for (int i = 0; i < spawnedLeaderboardRows.Count; i++)
        {
            if (spawnedLeaderboardRows[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(spawnedLeaderboardRows[i].gameObject);
                else
                    DestroyImmediate(spawnedLeaderboardRows[i].gameObject);
            }
        }
        spawnedLeaderboardRows.Clear();
    }

    private void RefreshTasksList()
    {
        bool isTaskMode = boundEvent.GameplayMode == EventGameplayMode.TaskChecklist;

        if (taskListSectionRoot != null)
            taskListSectionRoot.SetActive(isTaskMode);
        else if (taskRowContainer != null)
        {
            ScrollRect parentScroll = taskRowContainer.GetComponentInParent<ScrollRect>(true);
            if (parentScroll != null && parentScroll.gameObject != gameObject)
                parentScroll.gameObject.SetActive(isTaskMode);
            else if (taskRowContainer.gameObject != gameObject)
                taskRowContainer.gameObject.SetActive(isTaskMode);
        }

        if (!isTaskMode)
        {
            ClearSpawnedRows();
            return;
        }

        if (taskRowContainer == null || taskRowPrefab == null)
            return;

        ClearSpawnedRows();

        IReadOnlyList<GameEventTaskEntry> allTasks = boundEvent.Tasks;
        if (allTasks != null)
        {
            var unclaimed = new List<GameEventTaskEntry>();
            var claimed = new List<GameEventTaskEntry>();

            for (int i = 0; i < allTasks.Count; i++)
            {
                GameEventTaskEntry t = allTasks[i];
                if (string.IsNullOrEmpty(t.taskId)) continue;

                if (EventService.IsTaskClaimed(boundEvent, t))
                    claimed.Add(t);
                else
                    unclaimed.Add(t);
            }

            SpawnTaskRows(unclaimed);
            SpawnTaskRows(claimed);
        }

        if (taskRowContainer is RectTransform containerRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
            ScrollRect scroll = containerRect.GetComponentInParent<ScrollRect>();
            if (scroll != null)
                scroll.verticalNormalizedPosition = 1f;
        }
    }

    private void ClearSpawnedRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(spawnedRows[i].gameObject);
                else
                    DestroyImmediate(spawnedRows[i].gameObject);
            }
        }
        spawnedRows.Clear();
    }

    private void SpawnTaskRows(List<GameEventTaskEntry> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            GameObject rowObj = Instantiate(taskRowPrefab, taskRowContainer, false);
            if (!rowObj.TryGetComponent(out MissionRowWidget row))
            {
                Debug.LogError("[EventDetailPopupUI] Assigned taskRowPrefab is missing MissionRowWidget component.", this);
                if (Application.isPlaying)
                    Destroy(rowObj);
                else
                    DestroyImmediate(rowObj);
                return;
            }

            rowObj.transform.localScale = Vector3.one;
            rowObj.SetActive(true);
            row.SetupEventTask(boundEvent, list[i], OnClaimTaskPressed);
            spawnedRows.Add(row);
        }
    }

    private MissionRowWidget FindSpawnedTaskRow(string taskId)
    {
        if (string.IsNullOrEmpty(taskId))
            return null;

        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null && spawnedRows[i].EventTaskId == taskId)
                return spawnedRows[i];
        }
        return null;
    }

    private void OnClaimTaskPressed(GameEventDefinition def, GameEventTaskEntry task)
    {
        MissionRowWidget claimedRow = FindSpawnedTaskRow(task.taskId);
        isAnimatingRowClaim = true;
        bool claimed;
        try
        {
            claimed = EventService.TryClaimTask(def, task);
        }
        finally
        {
            isAnimatingRowClaim = false;
        }

        if (claimed)
        {
            UIAudio.Play(UISoundType.RewardClaim);
            RefreshHeaderAndSummary();
            RefreshMilestonesAndChest();
            RefreshLeaderboardSection();

            if (claimedRow != null)
            {
                spawnedRows.Remove(claimedRow);
                spawnedRows.Add(claimedRow);
                claimedRow.PlayClaimAndMoveToBottomAnimation();
            }
            else
            {
                RefreshTasksList();
            }
        }
        else
        {
            UIAudio.Play(UISoundType.ErrorOrLocked);
        }
    }

    private void OnTopChestClicked()
    {
        if (boundEvent == null)
            return;

        if (!EventService.TryGetFirstClaimableMilestone(boundEvent, out EventMilestoneEntry claimable))
        {
            UIAudio.Play(UISoundType.ErrorOrLocked);
            return;
        }

        OnMilestoneWidgetClicked(claimable);
    }

    private void OnMilestoneWidgetClicked(EventMilestoneEntry milestone)
    {
        if (boundEvent == null)
            return;

        if (EventService.TryClaimMilestone(boundEvent, milestone, out RewardBundle granted))
        {
            UIAudio.Play(UISoundType.RewardClaim);
            RefreshAll();
            if (granted != null && !granted.IsEmpty)
                RewardUI.TryShowRewardPopup(granted, alreadyGrantedBase: true);
        }
        else
        {
            UIAudio.Play(UISoundType.ErrorOrLocked);
        }
    }

    private void OnCtaClicked()
    {
        if (boundEvent == null || SceneLoader.State != SceneTransitionState.Idle)
            return;

        GameHaptics.Play(HapticEvent.UISelect);
        UIAudio.Play(UISoundType.ButtonClick);

        if (boundEvent.GameplayMode == EventGameplayMode.LevelClimb)
        {
            if (!EventService.IsEventActive(boundEvent))
            {
                UIAudio.Play(UISoundType.ErrorOrLocked);
                Debug.LogError($"[EventDetailPopupUI] Cannot launch expired event '{boundEvent.EventId}'.", this);
                RefreshAll();
                return;
            }

            int nextStage = EventService.GetNextPlayableStageIndex(boundEvent);
            if (nextStage < 0)
            {
                UIAudio.Play(UISoundType.ErrorOrLocked);
                Debug.LogError($"[EventDetailPopupUI] Cannot launch event '{boundEvent.EventId}' — invalid stage index ({nextStage}).", this);
                return;
            }

            LevelFlowController flow = SceneLoader.HasCustomBackendForTesting ? null : LevelFlowController.ResolveInstance();
            bool useInSceneLaunch = flow != null
                && (!SceneLoader.CanPerformRuntimeSceneTransition
                    || (!SceneLoader.HasCustomBackendForTesting && !SceneLoader.CanStreamScene(SceneNames.Gameplay))
                    || string.Equals(SceneManager.GetActiveScene().name, SceneNames.Gameplay, StringComparison.Ordinal));

            if (useInSceneLaunch)
            {
                if (flow.StartEventLevel(boundEvent, nextStage))
                {
                    ResolveEventPanel()?.CancelHeroTransitionImmediate();
                    CloseSelf();
                }
                return;
            }

            if (!GameplaySessionContext.TrySetEventStage(boundEvent, nextStage, requireActiveEvent: true))
            {
                UIAudio.Play(UISoundType.ErrorOrLocked);
                return;
            }

            if (!SceneLoader.TransitionTo(
                    SceneNames.Gameplay,
                    useLoadingScene: false,
                    fadeDuration: 0.3f,
                    suppressAutoRevealOnArrival: true))
            {
                GameplaySessionContext.ClearLaunchRequest();
                UIAudio.Play(UISoundType.ErrorOrLocked);
                return;
            }

            ResolveEventPanel()?.CancelHeroTransitionImmediate();
            CloseSelf();
            return;
        }

        EventBannerActionType action = boundEvent.CtaActionType;
        UIPanelType targetPanel = boundEvent.CtaTargetPanel;
        RunnerModeKind runnerMode = boundEvent.CtaRunnerMode;

        if (action == EventBannerActionType.StartRunnerMode)
        {
            if (!EventService.IsEventActive(boundEvent))
            {
                UIAudio.Play(UISoundType.ErrorOrLocked);
                Debug.LogError($"[EventDetailPopupUI] Cannot launch Runner for expired event '{boundEvent.EventId}'.", this);
                RefreshAll();
                return;
            }

            if (ExecuteEventAction(action, targetPanel, runnerMode, originatingEvent: boundEvent))
            {
                ResolveEventPanel()?.CancelHeroTransitionImmediate();
                CloseSelf();
            }
            return;
        }

        ResolveEventPanel()?.CancelHeroTransitionImmediate();
        CloseSelf();
        ExecuteEventAction(action, targetPanel, runnerMode, originatingEvent: boundEvent);
    }

    private void OnCloseClicked()
    {
        if (isClosingTransition)
            return;

        GameHaptics.Play(HapticEvent.UISelect);
        UIAudio.Play(UISoundType.ButtonClick);

        EventPanelUI eventPanel = ResolveEventPanel();
        if (useCardExpandTransition && eventPanel != null && eventPanel.TryCloseDetailWithCardCollapse(this))
            return;

        if (useCardExpandTransition && ShouldAnimateContentNow)
        {
            isClosingTransition = true;
            PlayContentHideAnimation(() =>
            {
                isClosingTransition = false;
                CloseSelf();
                ReturnToEventMainScreen();
            });
            return;
        }

        CloseSelf();
        ReturnToEventMainScreen();
    }

    private void CloseSelf()
    {
        if (UIManager.Instance != null && UIManager.Instance.IsPanelOpen(UIPanelType.EventDetail))
            UIManager.Instance.ClosePanelIfOpen(UIPanelType.EventDetail);
        else
            Hide();
    }

    private bool ShouldAnimateContentNow =>
        Application.isPlaying || EventCardHeroTransition.ForceAnimatedInEditModeForTesting;

    private void SuppressLegacyPanelAnimatorIfNeeded()
    {
        if (!useCardExpandTransition || panelAnimator == null)
            return;

        panelAnimator.SnapShown();
        if (panelAnimator.enabled)
            panelAnimator.enabled = false;

        CanvasGroup rootCg = GetComponent<CanvasGroup>();
        if (rootCg != null)
        {
            rootCg.alpha = 1f;
            rootCg.interactable = true;
            rootCg.blocksRaycasts = true;
        }
    }

    private EventPanelUI ResolveEventPanel()
    {
        if (UIManager.Instance != null)
        {
            EventPanelUI registered = UIManager.Instance.GetPanel<EventPanelUI>(UIPanelType.Event);
            if (registered != null)
                return registered;
        }

        EventPanelUI parentPanel = transform.parent != null
            ? transform.parent.GetComponentInParent<EventPanelUI>(true)
            : null;
        if (parentPanel != null)
            return parentPanel;

        return FindAnyObjectByType<EventPanelUI>(FindObjectsInactive.Include);
    }

    private void ResolveLayerRefs()
    {
        if (backdropLayer == null)
            backdropLayer = transform.Find("Background") as RectTransform;
        if (frameLayer == null)
            frameLayer = transform.Find("Frame") as RectTransform;
    }

    private Image ResolveEventBannerBackgroundImage()
    {
        if (eventBannerBackgroundImage != null)
            return eventBannerBackgroundImage;

        ResolveLayerRefs();
        if (backdropLayer != null)
        {
            Transform nestedBg = backdropLayer.Find("Background");
            if (nestedBg != null && nestedBg.TryGetComponent(out Image nestedBgImage))
                return nestedBgImage;
        }

        Transform maskBg = transform.Find("MaskBackground/Background");
        if (maskBg != null && maskBg.TryGetComponent(out Image maskBgImage))
            return maskBgImage;

        Transform directBg = transform.Find("Background");
        if (directBg != null
            && directBg.GetComponent<Mask>() == null
            && directBg.TryGetComponent(out Image directBgImage))
        {
            return directBgImage;
        }

        return null;
    }

    private static void CaptureDefaultBannerVisual(Image img, ref BannerImageDefaultVisual snapshot)
    {
        if (img == null || (snapshot.captured && snapshot.target == img))
            return;

        snapshot.captured = true;
        snapshot.target = img;
        snapshot.defaultSprite = img.sprite;
        snapshot.defaultColor = img.color;
        snapshot.defaultSizeDelta = img.rectTransform != null ? img.rectTransform.sizeDelta : Vector2.zero;
        snapshot.hadLoopAnimator = false;
        snapshot.hadUnityAnimator = img.TryGetComponent(out Animator unityAnim) && unityAnim.runtimeAnimatorController != null;
        snapshot.defaultFps = 8f;
        snapshot.defaultSetNativeSize = false;
        snapshot.defaultFrames?.Clear();

        if (img.TryGetComponent(out UISpriteLoopAnimator loop))
        {
            snapshot.hadLoopAnimator = true;
            snapshot.defaultFps = loop.FramesPerSecond;
            snapshot.defaultSetNativeSize = loop.SetNativeSizeOnApply;

            IReadOnlyList<Sprite> configured = loop.ConfiguredFrames;
            if (configured != null && configured.Count > 0)
            {
                snapshot.defaultFrames ??= new List<Sprite>(configured.Count);
                for (int i = 0; i < configured.Count; i++)
                {
                    if (configured[i] != null)
                        snapshot.defaultFrames.Add(configured[i]);
                }
            }
        }
    }

    private static void BindBannerVisual(
        Image img,
        IReadOnlyList<Sprite> frames,
        Sprite staticSprite,
        float fps,
        bool useNativeSize,
        ref BannerImageDefaultVisual snapshot)
    {
        if (img == null)
            return;

        CaptureDefaultBannerVisual(img, ref snapshot);

        bool hasVisual = HasAnyValidSprite(frames) || staticSprite != null;
        if (hasVisual)
        {
            UISpriteLoopAnimator.Bind(img, frames, staticSprite, fps, useNativeSize: useNativeSize);
            return;
        }

        if (img.TryGetComponent(out UISpriteLoopAnimator existing))
        {
            if (existing.HasValidAnimator)
            {
                existing.ClearFrames(allowAnimatorResume: true);
                if (existing.IsUsingAnimator)
                    return;
            }
            else if (snapshot.hadLoopAnimator && snapshot.defaultFrames != null && snapshot.defaultFrames.Count >= 2)
            {
                UISpriteLoopAnimator.Bind(
                    img,
                    snapshot.defaultFrames,
                    snapshot.defaultSprite,
                    snapshot.defaultFps,
                    useNativeSize: snapshot.defaultSetNativeSize);
                return;
            }
            else
            {
                existing.ClearFrames();
            }
        }
        else if (snapshot.hadUnityAnimator
                 && img.TryGetComponent(out Animator standaloneAnim)
                 && standaloneAnim.runtimeAnimatorController != null)
        {
            standaloneAnim.enabled = true;
            return;
        }
        else if (snapshot.hadLoopAnimator && snapshot.defaultFrames != null && snapshot.defaultFrames.Count >= 2)
        {
            UISpriteLoopAnimator.Bind(
                img,
                snapshot.defaultFrames,
                snapshot.defaultSprite,
                snapshot.defaultFps,
                useNativeSize: snapshot.defaultSetNativeSize);
            return;
        }

        if (snapshot.defaultSprite != null)
            img.sprite = snapshot.defaultSprite;

        img.color = snapshot.defaultColor;
        if (useNativeSize
            && img.rectTransform != null
            && snapshot.defaultSizeDelta.x > 0f
            && snapshot.defaultSizeDelta.y > 0f)
        {
            img.rectTransform.sizeDelta = snapshot.defaultSizeDelta;
        }
    }

    private static bool HasAnyValidSprite(IReadOnlyList<Sprite> frames)
    {
        if (frames == null)
            return false;

        for (int i = 0; i < frames.Count; i++)
        {
            if (frames[i] != null)
                return true;
        }

        return false;
    }

    private void CollectRevealItems(List<(RectTransform rect, bool usePop)> items)
    {
        items.Clear();
        revealItemSetScratch.Clear();

        void TryAddItem(Component comp, bool usePop)
        {
            if (comp == null)
                return;

            RectTransform directChild = ResolveDirectChild(comp.transform);
            if (directChild == null || !directChild.gameObject.activeSelf)
                return;

            if (directChild == backdropLayer || directChild == frameLayer)
                return;

            if (revealItemSetScratch.Add(directChild))
                items.Add((directChild, usePop));
        }

        TryAddItem(closeButton, usePop: true);
        TryAddItem(eventBannerIconImage, usePop: true);
        TryAddItem(titleText, usePop: false);
        TryAddItem(stageStatusText, usePop: false);
        TryAddItem(rulesDescriptionText, usePop: false);
        TryAddItem(daysLeftText, usePop: false);

        if (progressSectionRoot != null)
        {
            TryAddItem(progressSectionRoot.transform, usePop: false);
        }
        else
        {
            TryAddItem(eventProgressSlider, usePop: false);
            TryAddItem(topRewardChestButton, usePop: false);
        }

        if (taskListSectionRoot != null)
            TryAddItem(taskListSectionRoot.transform, usePop: false);
        else
            TryAddItem(taskRowContainer, usePop: false);

        if (leaderboardSectionRoot != null)
            TryAddItem(leaderboardSectionRoot.transform, usePop: false);
        else
            TryAddItem(leaderboardRowContainer, usePop: false);

        TryAddItem(ctaActionButton, usePop: true);

        for (int i = 0; i < transform.childCount; i++)
        {
            if (transform.GetChild(i) is RectTransform childRect)
                TryAddItem(childRect, usePop: false);
        }
    }

    private RectTransform ResolveDirectChild(Transform target)
    {
        Transform current = target;
        while (current != null && current.parent != transform)
            current = current.parent;

        return current != null && current.parent == transform ? current as RectTransform : null;
    }

    private void CacheAndRestoreElementRestState(RectTransform rect)
    {
        if (rect == null)
            return;

        if (baseAnchoredPositions.TryGetValue(rect, out Vector2 savedPos))
            rect.anchoredPosition = savedPos;
        else
            baseAnchoredPositions[rect] = rect.anchoredPosition;

        if (baseLocalScales.TryGetValue(rect, out Vector3 savedScale))
            rect.localScale = savedScale;
        else
            baseLocalScales[rect] = rect.localScale;
    }

    private static CanvasGroup GetOrAddCanvasGroup(RectTransform rect)
    {
        if (rect == null)
            return null;

        CanvasGroup cg = rect.GetComponent<CanvasGroup>();
        return cg != null ? cg : rect.gameObject.AddComponent<CanvasGroup>();
    }

    private void CollectVisibleRowRectsForReveal(List<RectTransform> results, int maxCount = 6)
    {
        results.Clear();
        if (boundEvent == null)
            return;

        if (boundEvent.GameplayMode == EventGameplayMode.TaskChecklist)
        {
            for (int i = 0; i < spawnedRows.Count && results.Count < maxCount; i++)
            {
                if (spawnedRows[i] != null && spawnedRows[i].gameObject.activeSelf && spawnedRows[i].transform is RectTransform r)
                    results.Add(r);
            }
        }
        else if (boundEvent.EnableLeaderboard)
        {
            for (int i = 0; i < spawnedLeaderboardRows.Count && results.Count < maxCount; i++)
            {
                if (spawnedLeaderboardRows[i] != null && spawnedLeaderboardRows[i].gameObject.activeSelf && spawnedLeaderboardRows[i].transform is RectTransform r)
                    results.Add(r);
            }
        }
    }

    public void PlayContentRevealAnimation()
    {
        KillContentSequence();
        ResolveLayerRefs();
        CollectRevealItems(revealItemsScratch);
        CollectVisibleRowRectsForReveal(animatedRowsScratch);

        CacheAndRestoreElementRestState(backdropLayer);
        CacheAndRestoreElementRestState(frameLayer);
        for (int i = 0; i < revealItemsScratch.Count; i++)
            CacheAndRestoreElementRestState(revealItemsScratch[i].rect);

        if (!ShouldAnimateContentNow)
        {
            RestoreAllAnimatedElementsImmediate();
            return;
        }

        CanvasGroup rootCg = GetComponent<CanvasGroup>();
        if (rootCg != null)
        {
            rootCg.alpha = 1f;
            rootCg.interactable = false;
            rootCg.blocksRaycasts = true;
        }

        float safeBackdropDur = Mathf.Max(0.01f, backdropFadeDuration);
        float safeItemDur = Mathf.Max(0.01f, revealItemDuration);
        float safeStagger = Mathf.Max(0f, revealStaggerInterval);

        contentSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

        if (backdropLayer != null && backdropLayer.gameObject.activeSelf)
        {
            CanvasGroup bgCg = GetOrAddCanvasGroup(backdropLayer);
            bgCg.DOKill();
            bgCg.alpha = 0f;
            contentSequence.Insert(0f, bgCg.DOFade(1f, safeBackdropDur).SetEase(Ease.OutQuad).SetUpdate(true));
        }

        if (frameLayer != null && frameLayer.gameObject.activeSelf)
        {
            CanvasGroup frameCg = GetOrAddCanvasGroup(frameLayer);
            frameCg.DOKill();
            frameCg.alpha = 0f;
            contentSequence.Insert(0f, frameCg.DOFade(1f, safeBackdropDur * 0.75f).SetEase(Ease.OutQuad).SetUpdate(true));
        }

        for (int i = 0; i < revealItemsScratch.Count; i++)
        {
            (RectTransform rect, bool usePop) = revealItemsScratch[i];
            CanvasGroup itemCg = GetOrAddCanvasGroup(rect);
            itemCg.DOKill();
            rect.DOKill();
            itemCg.alpha = 0f;

            float delay = i * safeStagger;
            contentSequence.Insert(delay, itemCg.DOFade(1f, safeItemDur).SetEase(Ease.OutQuad).SetUpdate(true));

            if (usePop)
            {
                Vector3 baseScale = baseLocalScales[rect];
                rect.localScale = baseScale * revealPopFromScale;
                contentSequence.Insert(delay, rect.DOScale(baseScale, safeItemDur).SetEase(Ease.OutBack).SetUpdate(true));
            }
            else
            {
                Vector2 basePos = baseAnchoredPositions[rect];
                rect.anchoredPosition = basePos - new Vector2(0f, revealSlideOffsetY);
                contentSequence.Insert(delay, rect.DOAnchorPos(basePos, safeItemDur).SetEase(Ease.OutCubic).SetUpdate(true));
            }
        }

        // Row children live inside a VerticalLayoutGroup, so animate alpha + localScale only.
        float rowBaseDelay = Mathf.Min(0.18f, revealItemsScratch.Count * safeStagger * 0.5f);
        for (int i = 0; i < animatedRowsScratch.Count; i++)
        {
            RectTransform rowRect = animatedRowsScratch[i];
            CanvasGroup rowCg = GetOrAddCanvasGroup(rowRect);
            rowCg.DOKill();
            rowRect.DOKill();
            rowCg.alpha = 0f;
            rowRect.localScale = Vector3.one * 0.95f;

            float rowDelay = rowBaseDelay + i * 0.03f;
            contentSequence.Insert(rowDelay, rowCg.DOFade(1f, safeItemDur * 0.85f).SetEase(Ease.OutQuad).SetUpdate(true));
            contentSequence.Insert(rowDelay, rowRect.DOScale(Vector3.one, safeItemDur * 0.85f).SetEase(Ease.OutCubic).SetUpdate(true));
        }

        contentSequence.OnComplete(() =>
        {
            contentSequence = null;
            if (rootCg != null)
            {
                rootCg.alpha = 1f;
                rootCg.interactable = true;
                rootCg.blocksRaycasts = true;
            }
        });
    }

    public void PlayContentHideAnimation(Action onComplete)
    {
        KillContentSequence();
        ResolveLayerRefs();
        CollectRevealItems(revealItemsScratch);

        if (!gameObject.activeInHierarchy || !ShouldAnimateContentNow)
        {
            RestoreAllAnimatedElementsImmediate();
            onComplete?.Invoke();
            return;
        }

        CanvasGroup rootCg = GetComponent<CanvasGroup>();
        if (rootCg != null)
        {
            rootCg.interactable = false;
            rootCg.blocksRaycasts = true;
        }

        float safeHideDur = Mathf.Max(0.01f, hideItemDuration);
        float safeStagger = Mathf.Max(0f, hideStaggerInterval);

        contentSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

        int reverseIdx = 0;
        for (int i = revealItemsScratch.Count - 1; i >= 0; i--)
        {
            (RectTransform rect, bool usePop) = revealItemsScratch[i];
            if (rect == null || !rect.gameObject.activeSelf)
                continue;

            CacheAndRestoreElementRestState(rect);
            CanvasGroup itemCg = GetOrAddCanvasGroup(rect);
            itemCg.DOKill();
            rect.DOKill();

            float delay = reverseIdx * safeStagger;
            reverseIdx++;

            contentSequence.Insert(delay, itemCg.DOFade(0f, safeHideDur).SetEase(Ease.InQuad).SetUpdate(true));

            if (usePop)
            {
                Vector3 targetScale = baseLocalScales[rect] * revealPopFromScale;
                contentSequence.Insert(delay, rect.DOScale(targetScale, safeHideDur).SetEase(Ease.InQuad).SetUpdate(true));
            }
            else
            {
                Vector2 targetPos = baseAnchoredPositions[rect] - new Vector2(0f, revealSlideOffsetY * 0.65f);
                contentSequence.Insert(delay, rect.DOAnchorPos(targetPos, safeHideDur).SetEase(Ease.InQuad).SetUpdate(true));
            }
        }

        if (backdropLayer != null && backdropLayer.gameObject.activeSelf)
        {
            CanvasGroup bgCg = GetOrAddCanvasGroup(backdropLayer);
            bgCg.DOKill();
            contentSequence.Insert(0f, bgCg.DOFade(0f, safeHideDur).SetEase(Ease.InQuad).SetUpdate(true));
        }

        if (frameLayer != null && frameLayer.gameObject.activeSelf)
        {
            CanvasGroup frameCg = GetOrAddCanvasGroup(frameLayer);
            frameCg.DOKill();
            contentSequence.Insert(0f, frameCg.DOFade(0f, safeHideDur).SetEase(Ease.InQuad).SetUpdate(true));
        }

        contentSequence.OnComplete(() =>
        {
            contentSequence = null;
            onComplete?.Invoke();
        });
    }

    private void KillContentSequence()
    {
        if (contentSequence != null)
        {
            contentSequence.Kill();
            contentSequence = null;
        }
    }

    private void RestoreAllAnimatedElementsImmediate()
    {
        RestoreLayerImmediate(backdropLayer);
        RestoreLayerImmediate(frameLayer);

        foreach (KeyValuePair<RectTransform, Vector2> kvp in baseAnchoredPositions)
        {
            RectTransform rect = kvp.Key;
            if (rect == null)
                continue;

            rect.DOKill();
            rect.anchoredPosition = kvp.Value;
            if (baseLocalScales.TryGetValue(rect, out Vector3 savedScale))
                rect.localScale = savedScale;

            CanvasGroup cg = rect.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.DOKill();
                cg.alpha = 1f;
            }
        }

        for (int i = 0; i < spawnedRows.Count; i++)
            ResetRowVisualImmediate(spawnedRows[i]);

        for (int i = 0; i < spawnedLeaderboardRows.Count; i++)
            ResetRowVisualImmediate(spawnedLeaderboardRows[i]);

        CanvasGroup rootCg = GetComponent<CanvasGroup>();
        if (rootCg != null)
        {
            rootCg.alpha = 1f;
            rootCg.interactable = true;
            rootCg.blocksRaycasts = true;
        }
    }

    private static void RestoreLayerImmediate(RectTransform layer)
    {
        if (layer == null)
            return;

        layer.DOKill();
        CanvasGroup cg = layer.GetComponent<CanvasGroup>();
        if (cg != null)
        {
            cg.DOKill();
            cg.alpha = 1f;
        }
    }

    private static void ResetRowVisualImmediate(Component row)
    {
        if (row == null)
            return;

        if (row.transform is RectTransform rowRect)
        {
            rowRect.DOKill();
            rowRect.localScale = Vector3.one;
            CanvasGroup cg = rowRect.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.DOKill();
                cg.alpha = 1f;
            }
        }
    }

    private void ReturnToEventMainScreen()
    {
        if (UIManager.Instance != null && UIManager.Instance.IsPanelRegistered(UIPanelType.Event))
        {
            if (UIManager.Instance.CurrentScreen != UIPanelType.Event)
            {
                UIManager.Instance.ShowScreen(UIPanelType.Event);
                return;
            }

            EventPanelUI registeredEventPanel = UIManager.Instance.GetPanel<EventPanelUI>(UIPanelType.Event);
            if (registeredEventPanel != null)
            {
                if (!registeredEventPanel.gameObject.activeSelf)
                    registeredEventPanel.gameObject.SetActive(true);
                registeredEventPanel.RefreshBanners();
                return;
            }
        }

        EventPanelUI parentEventPanel = transform.parent != null
            ? transform.parent.GetComponentInParent<EventPanelUI>(true)
            : null;
        if (parentEventPanel != null)
        {
            if (!parentEventPanel.gameObject.activeSelf)
                parentEventPanel.gameObject.SetActive(true);
            parentEventPanel.RefreshBanners();
        }
    }

    public static void ExecuteEventAction(EventBannerActionType actionType, UIPanelType targetPanel, RunnerModeKind runnerMode)
    {
        ExecuteEventAction(actionType, targetPanel, runnerMode, originatingEvent: null);
    }

    public static bool ExecuteEventAction(
        EventBannerActionType actionType,
        UIPanelType targetPanel,
        RunnerModeKind runnerMode,
        GameEventDefinition originatingEvent)
    {
        switch (actionType)
        {
            case EventBannerActionType.StartRunnerMode:
            {
                if (SceneLoader.State != SceneTransitionState.Idle)
                    return false;

                if (originatingEvent != null && !EventService.IsEventActive(originatingEvent))
                {
                    Debug.LogError($"[EventDetailPopupUI] Rejected Runner launch for inactive event '{originatingEvent.EventId}'.");
                    return false;
                }

                MazeRunnerService runner = SceneLoader.HasCustomBackendForTesting
                    ? null
                    : (MazeRunnerService.Instance != null ? MazeRunnerService.Instance : FindAnyObjectByType<MazeRunnerService>());

                bool useInSceneLaunch = runner != null
                    && (!SceneLoader.CanPerformRuntimeSceneTransition
                        || (!SceneLoader.HasCustomBackendForTesting && !SceneLoader.CanStreamScene(SceneNames.Gameplay))
                        || string.Equals(SceneManager.GetActiveScene().name, SceneNames.Gameplay, StringComparison.Ordinal));

                if (useInSceneLaunch)
                {
                    UIManager.Instance?.CloseAllPopups();
                    LevelFlowController.ResolveInstance()?.SetPendingRunnerOriginatingEvent(originatingEvent);
                    if (runner.StartRun(runnerMode))
                        return true;
                }
                else if (SceneLoader.CanPerformRuntimeSceneTransition)
                {
                    if (!GameplaySessionContext.TrySetMazeRunner(runnerMode, originatingEvent, requireActiveOriginatingEvent: true))
                        return false;

                    if (!SceneLoader.TransitionTo(
                            SceneNames.Gameplay,
                            useLoadingScene: false,
                            fadeDuration: 0.3f,
                            suppressAutoRevealOnArrival: true))
                    {
                        GameplaySessionContext.ClearLaunchRequest();
                        return false;
                    }

                    UIManager.Instance?.CloseAllPopups();
                    return true;
                }

                if (UIManager.Instance != null && UIManager.Instance.IsPanelRegistered(UIPanelType.Runner))
                {
                    UIManager.Instance.OpenPanel(UIPanelType.Runner);
                    return true;
                }

                return false;
            }

            case EventBannerActionType.JumpToPanel:
                if (targetPanel != UIPanelType.None && UIManager.Instance != null && UIManager.Instance.IsPanelRegistered(targetPanel))
                {
                    UIManager.Instance.OpenPanel(targetPanel);
                    return true;
                }
                return false;

            default:
                return false;
        }
    }

    private void ConfigureNonBlockingSlider()
    {
        if (eventProgressSlider == null)
            return;

        eventProgressSlider.interactable = false;
        eventProgressSlider.transition = Selectable.Transition.None;

        Graphic[] graphics = eventProgressSlider.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].raycastTarget = false;
        }
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;

        if (closeButton != null)
            closeButton.onClick.AddListener(OnCloseClicked);
        if (ctaActionButton != null)
            ctaActionButton.onClick.AddListener(OnCtaClicked);
        if (topRewardChestButton != null)
            topRewardChestButton.onClick.AddListener(OnTopChestClicked);
    }

    private void UnbindButtons()
    {
        if (!buttonsBound)
            return;
        buttonsBound = false;

        if (closeButton != null)
            closeButton.onClick.RemoveListener(OnCloseClicked);
        if (ctaActionButton != null)
            ctaActionButton.onClick.RemoveListener(OnCtaClicked);
        if (topRewardChestButton != null)
            topRewardChestButton.onClick.RemoveListener(OnTopChestClicked);
    }

    private void Subscribe()
    {
        if (subscribed)
            return;
        subscribed = true;

        EventService.EnsureInitialized();
        EventService.OnEventStateChanged += RefreshAll;
    }

    private void Unsubscribe()
    {
        if (!subscribed)
            return;
        subscribed = false;

        EventService.OnEventStateChanged -= RefreshAll;
    }
}
