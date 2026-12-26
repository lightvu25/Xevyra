using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// EditMode functional verification suite for:
///   1. Bootstrapped Live-Ops Event ScriptableObject assets (`Assets/Data/Events/`).
///   2. MainMenuUI bottom tab swap (`EventTabBtn` -> `UIPanelType.Event` Screen layer without GlitchBackdrop).
///   3. EventPanelUI Banner feed (`Image`, `Title`, `Description`, `Days Left` via `LocalClock`) and Banner click opening `EventDetailPopupUI`.
///   4. EventDetailPopupUI task claims via `RewardService`, idempotency, slider progress, and CTA navigation.
///   5. Merged `MissionCategory.Achievement` tab inside `MissionPanelUI` switching top header progress cleanly and claiming lifetime achievements.
/// </summary>
public class EventAndAchievementMergeTests : EconomyTestHarnessBase
{
    [OneTimeSetUp]
    public void OneTimeBootstrapEvents()
    {
        EventAssetBootstrap.EnsureEventAssetsExist(forceRebuild: false);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [TearDown]
    public override void BaseTearDown()
    {
        EventCardHeroTransition.ForceAnimatedInEditModeForTesting = false;
        Time.timeScale = 1f;
        PlayGamesConfig.SetActiveConfig(null);
        base.BaseTearDown();
    }

    [Test]
    public void BootstrapEventAssets_ExistAndValidateCleanly()
    {
        EventDatabase db = AssetDatabase.LoadAssetAtPath<EventDatabase>(EventAssetBootstrap.EventDatabaseAssetPath);
        GameEventDefinition neonRush = AssetDatabase.LoadAssetAtPath<GameEventDefinition>(EventAssetBootstrap.NeonMazeRushAssetPath);
        GameEventDefinition starHunt = AssetDatabase.LoadAssetAtPath<GameEventDefinition>(EventAssetBootstrap.SectorStarHuntAssetPath);
        GameEventDefinition gravityTower = AssetDatabase.LoadAssetAtPath<GameEventDefinition>(EventAssetBootstrap.GravityTowerClimbAssetPath);

        Assert.IsNotNull(db, "EventDatabase_Main.asset should be generated.");
        Assert.IsNotNull(neonRush, "Event_NeonMazeRush.asset should be generated.");
        Assert.IsNotNull(starHunt, "Event_SectorStarHunt.asset should be generated.");
        Assert.IsNotNull(gravityTower, "Event_GravityTowerClimb.asset should be generated.");
        Assert.GreaterOrEqual(db.Events.Count, 3);
        Assert.GreaterOrEqual(neonRush.Tasks.Count, 3);
        Assert.GreaterOrEqual(starHunt.Tasks.Count, 3);
        Assert.AreEqual(EventGameplayMode.LevelClimb, gravityTower.GameplayMode);
        Assert.AreEqual(EventProgressMode.ProgressBarWithMilestones, gravityTower.ProgressMode);
        Assert.IsTrue(gravityTower.EnableLeaderboard);
        Assert.AreEqual(PlayGamesConfig.LeaderboardEventGravityTower, gravityTower.LeaderboardKey);
        Assert.AreEqual(3, gravityTower.Milestones.Count, "Gravity Tower should define 3 milestone chests (Floors 1, 3, 5).");
        Assert.AreEqual(5, gravityTower.EventLevels.Count, "Gravity Tower should define 5 exclusive Event floors.");

        for (int i = 0; i < gravityTower.EventLevels.Count; i++)
        {
            LevelData stage = gravityTower.EventLevels[i];
            Assert.IsNotNull(stage, $"Gravity Tower stage {i + 1} is null.");
            string stagePath = AssetDatabase.GetAssetPath(stage);
            StringAssert.StartsWith("Assets/Data/Events/Levels/Event_GravityTower_", stagePath,
                $"Gravity Tower stage {i + 1} must be an exclusive Event LevelData (not Campaign Level_001..003).");

            List<LevelDataValidator.ValidationCheck> checks = LevelDataValidator.Validate(stage);
            for (int c = 0; c < checks.Count; c++)
            {
                Assert.AreNotEqual(LevelDataValidator.CheckResult.Error, checks[c].Result,
                    $"Gravity Tower stage {stage.levelId} failed LevelDataValidator ({checks[c].Label}): {checks[c].Message}");
            }
        }
    }

    [Test]
    public void GravityTowerExclusiveEventLevels_AllFivePassStrictThickWallAndSolverValidation()
    {
        var strictOpts = MazeBlueprintValidationOptions.StrictArea1Standard;
        Assert.AreEqual(5, EventGravityTowerBlueprintCatalog.Specs.Length);

        for (int i = 0; i < EventGravityTowerBlueprintCatalog.Specs.Length; i++)
        {
            Area1LabBlueprintCatalog.BlueprintSpec spec = EventGravityTowerBlueprintCatalog.Specs[i];
            MazeGrid grid = MazeGrid.FromAnnotatedAsciiLines(spec.AnnotatedRows);
            MazeBlueprintReport report = MazeBlueprintSolver.Solve(grid, in strictOpts);

            Assert.IsTrue(report.IsValid, $"{spec.LevelId} failed StrictArea1Standard: {string.Join("; ", report.Errors)}");
            Assert.AreEqual(0, report.ThinWallCellCount, $"{spec.LevelId} has thin interior walls.");
            Assert.AreEqual(0, report.UnmatchedCornerWallCount, $"{spec.LevelId} has unmatched RuleTile corners.");
            Assert.AreEqual(0, report.UntraversedFloorCells.Count, $"{spec.LevelId} has untraversed dead floor cells.");
            Assert.AreEqual(0, report.SoftLockedStops.Count, $"{spec.LevelId} has soft-locked stops.");
            Assert.AreEqual(3, report.StarCount, $"{spec.LevelId} must have 3 Stars.");
            Assert.AreEqual(0, report.NonCornerStarCount, $"{spec.LevelId} Stars must sit strictly in 90-degree wall corners.");
            Assert.IsTrue(report.CanCollectAllStarsBeforeExit, $"{spec.LevelId} must allow collecting all 3 Stars before Exit.");
            Assert.GreaterOrEqual(report.CoinCoverageRatio, 0.35f, $"{spec.LevelId} must have dense Coin breadcrumb trails (>=35%).");
        }
    }

    [Test]
    public void MainMenuEventTab_OpensEventOverlay_RendersBannersAndDaysLeft_AndOpensEventDetailPopup()
    {
        var clock = new FixedLocalClockProvider(new DateTime(2026, 11, 16, 0, 0, 0));
        LocalClock.Provider = clock;

        // UIManager + GlitchBackdrop + Panels
        GameObject uiMgrGo = CreateTestGameObject("UIManager");
        UIManager uiMgr = uiMgrGo.AddComponent<UIManager>();
        GameObject backdropGo = CreateTestGameObject("GlitchBackdrop");
        backdropGo.AddComponent<RectTransform>();
        backdropGo.SetActive(false);
        SetPrivateField(uiMgr, "glitchBackdrop", backdropGo.GetComponent<RectTransform>());

        GameObject mapGo = CreateTestGameObject("CampaignMapOverlay");
        mapGo.AddComponent<RectTransform>();
        mapGo.AddComponent<CampaignMapUI>();

        GameObject mainMenuGo = CreateTestGameObject("MainMenuScreen");
        mainMenuGo.AddComponent<RectTransform>();
        MainMenuUI mainMenu = mainMenuGo.AddComponent<MainMenuUI>();
        Button mapTabBtn = CreateTestButton("MapTabBtn", mainMenuGo.transform);
        Button eventTabBtn = CreateTestButton("EventTabBtn", mainMenuGo.transform);
        SetPrivateField(mainMenu, "mapTabButton", mapTabBtn);
        SetPrivateField(mainMenu, "eventsTabButton", eventTabBtn);

        // EventOverlay (EventPanelUI) + BannerCard Prefab
        GameObject eventGo = CreateTestGameObject("EventOverlay");
        eventGo.AddComponent<RectTransform>();
        EventPanelUI eventPanel = eventGo.AddComponent<EventPanelUI>();
        GameObject bannerContainer = CreateTestGameObject("BannerContainer", eventGo.transform);
        bannerContainer.AddComponent<RectTransform>();

        EventBannerCardWidget bannerTemplate = CreateBannerTemplate("BannerTemplate", null);

        Sprite bgSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        Sprite iconSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        Sprite rewardSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        TrackAsset(bgSprite);
        TrackAsset(iconSprite);
        TrackAsset(rewardSprite);

        EventDatabase db = TrackAsset(ScriptableObject.CreateInstance<EventDatabase>());
        GameEventDefinition ev1 = TrackAsset(ScriptableObject.CreateInstance<GameEventDefinition>());
        ev1.Configure(
            id: "ev_rolling_7d",
            displayTitle: "NEON RUSH",
            rulesText: "Clear stitched runner rooms to earn event coins.",
            fixedDateSchedule: false,
            isoStartDate: string.Empty,
            daysDuration: 7,
            hideExpired: false,
            bannerClickAction: EventBannerActionType.OpenEventDetailPopup,
            detailCtaLabel: "GO TO MAP",
            detailCtaAction: EventBannerActionType.JumpToPanel,
            detailCtaPanel: UIPanelType.Map,
            detailCtaRunnerMode: RunnerModeKind.Endless,
            eventTasks: new[]
            {
                new GameEventTaskEntry
                {
                    taskId = "t_coins",
                    title = "Collect 50 Coins",
                    objectiveKind = EventObjectiveKind.MissionTypeStat,
                    missionType = MissionService.MissionType.CollectCoins,
                    target = 50,
                    rewardType = MissionRewardType.Coins,
                    rewardAmount = 150,
                },
                new GameEventTaskEntry
                {
                    taskId = "t_runner",
                    title = "Best Room 4",
                    objectiveKind = EventObjectiveKind.RunnerBestRooms,
                    missionType = MissionService.MissionType.CompleteLevels,
                    target = 4,
                    rewardType = MissionRewardType.Coins,
                    rewardAmount = 200,
                }
            },
            highlightRewardAmount: 350,
            highlightRewardIcon: rewardSprite,
            cardBackground: bgSprite,
            cardIcon: iconSprite);

        GameEventDefinition ev2ExpiredHidden = TrackAsset(ScriptableObject.CreateInstance<GameEventDefinition>());
        ev2ExpiredHidden.Configure(
            id: "ev_expired_hidden",
            displayTitle: "OLD EVENT",
            rulesText: "Expired",
            fixedDateSchedule: true,
            isoStartDate: "2026-10-01",
            daysDuration: 5,
            hideExpired: true,
            bannerClickAction: EventBannerActionType.OpenEventDetailPopup,
            detailCtaLabel: "PLAY",
            detailCtaAction: EventBannerActionType.JumpToPanel,
            detailCtaPanel: UIPanelType.Map,
            detailCtaRunnerMode: RunnerModeKind.Endless,
            eventTasks: null);

        db.SetEvents(new[] { ev1, ev2ExpiredHidden });

        // EventDetailPopupUI (nested under EventOverlay just like GameScene.unity)
        GameObject detailGo = CreateTestGameObject("EventDetailPopup", eventGo.transform);
        detailGo.AddComponent<RectTransform>();
        EventDetailPopupUI detailPopup = detailGo.AddComponent<EventDetailPopupUI>();
        TMP_Text detailTitle = CreateTestText("DetailTitle", detailGo.transform);
        TMP_Text detailRules = CreateTestText("DetailRules", detailGo.transform);
        TMP_Text detailDaysLeft = CreateTestText("DetailDaysLeft", detailGo.transform);
        Slider detailSlider = CreateTestSlider("DetailSlider", detailGo.transform);
        TMP_Text detailProgText = CreateTestText("DetailProgText", detailGo.transform);
        GameObject taskContainer = CreateTestGameObject("TaskContainer", detailGo.transform);
        taskContainer.AddComponent<RectTransform>();
        MissionRowWidget taskRowPrefab = CreateRowPrefab("EventTaskRowPrefab", null, out _);
        Button ctaBtn = CreateTestButton("CtaBtn", detailGo.transform);
        Button detailCloseBtn = CreateTestButton("DetailCloseBtn", detailGo.transform);

        SetPrivateField(detailPopup, "titleText", detailTitle);
        SetPrivateField(detailPopup, "rulesDescriptionText", detailRules);
        SetPrivateField(detailPopup, "daysLeftText", detailDaysLeft);
        SetPrivateField(detailPopup, "eventProgressSlider", detailSlider);
        SetPrivateField(detailPopup, "eventProgressText", detailProgText);
        SetPrivateField(detailPopup, "taskRowContainer", taskContainer.transform);
        SetPrivateField(detailPopup, "taskRowPrefab", taskRowPrefab.gameObject);
        SetPrivateField(detailPopup, "ctaActionButton", ctaBtn);
        SetPrivateField(detailPopup, "closeButton", detailCloseBtn);
        InvokeLifecycleIfPresent(detailPopup, "Awake");

        SetPrivateField(eventPanel, "eventDatabase", db);
        SetPrivateField(eventPanel, "bannerContainer", bannerContainer.transform);
        SetPrivateField(eventPanel, "bannerCardPrefab", bannerTemplate.gameObject);
        SetPrivateField(eventPanel, "eventDetailPopup", detailPopup);
        SetPrivateField(eventPanel, "closeButton", detailCloseBtn);
        InvokeLifecycleIfPresent(eventPanel, "Awake");

        var mappings = new List<UIManager.UIPanelMapping>
        {
            new UIManager.UIPanelMapping { panelType = UIPanelType.MainMenu, panelObject = mainMenuGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.Map, panelObject = mapGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.Event, panelObject = eventGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.EventDetail, panelObject = detailGo, layer = UILayer.Popup },
        };
        SetPrivateField(uiMgr, "panelMappings", mappings);
        InvokeLifecycleIfPresent(uiMgr, "Awake");

        InvokeLifecycleIfPresent(mainMenu, "Awake");
        InvokeLifecycleIfPresent(mainMenu, "Start");

        // Verify unneeded fields are removed from EventBannerCardWidget
        BindingFlags allInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Assert.IsNull(typeof(EventBannerCardWidget).GetField("descriptionText", allInstance));
        Assert.IsNull(typeof(EventBannerCardWidget).GetField("claimableBadge", allInstance));
        Assert.IsNull(typeof(EventBannerCardWidget).GetField("optionalCustomTargetPanel", allInstance));

        // Grant enough coins stat so t_coins is ready to claim
        ProfileData profile = SaveManager.loadProfile();
        profile.lifetimeCoinsCollected = 75;
        SaveManager.TrySaveProfile(profile);

        // 1. Click Event tab on MainMenu bottom bar
        eventTabBtn.onClick.Invoke();
        Assert.AreEqual(UIPanelType.Event, uiMgr.CurrentScreen);
        Assert.IsTrue(eventGo.activeSelf);
        Assert.IsFalse(backdropGo.activeSelf, "Event tab is a Screen overlay and must not trigger GlitchBackdrop.");
        Assert.AreEqual(1, eventPanel.SpawnedCards.Count, "Expired hidden events must be filtered out.");

        EventBannerCardWidget card = eventPanel.SpawnedCards[0];
        Image cardBg = GetPrivateField<Image>(card, "backgroundImage");
        Image cardIcon = GetPrivateField<Image>(card, "iconImage");
        TMP_Text cardTitle = GetPrivateField<TMP_Text>(card, "titleText");
        TMP_Text cardDate = GetPrivateField<TMP_Text>(card, "dateText");
        TMP_Text cardRewardNumber = GetPrivateField<TMP_Text>(card, "rewardNumberText");
        Image cardRewardIcon = GetPrivateField<Image>(card, "rewardIconImage");

        Assert.AreSame(bgSprite, cardBg.sprite);
        Assert.AreSame(iconSprite, cardIcon.sprite);
        Assert.AreEqual("NEON RUSH", cardTitle.text);
        Assert.AreEqual("7d 0h 0m", cardDate.text);
        Assert.AreEqual("350", cardRewardNumber.text);
        Assert.AreSame(rewardSprite, cardRewardIcon.sprite);

        // 2. Advance clock by 4d 12h 25m and verify live countdown updates cleanly
        clock.Current = clock.Current.AddDays(4).AddHours(12).AddMinutes(25);
        eventPanel.RefreshBanners();
        card = eventPanel.SpawnedCards[0];
        cardDate = GetPrivateField<TMP_Text>(card, "dateText");
        Assert.AreEqual("2d 11h 35m", cardDate.text);

        // 3. Click banner -> pushes EventDetailPopup & binds tasks
        card.BannerButton.onClick.Invoke();
        Assert.IsTrue(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.IsTrue(detailGo.activeSelf);
        Assert.IsFalse(backdropGo.activeSelf, "EventDetailPopup uses the card-stretch hero transition and must not activate GlitchBackdrop.");
        Assert.AreEqual("NEON RUSH", detailTitle.text);
        Assert.AreEqual("2D 11H LEFT", detailDaysLeft.text);
        Assert.AreEqual("0/2", detailProgText.text);
        Assert.AreEqual(2, detailPopup.SpawnedRows.Count);
        Assert.IsTrue(ctaBtn.gameObject.activeSelf && ctaBtn.interactable);

        // 4. Claim completed task row atomically via RewardService
        MissionRowWidget coinRow = detailPopup.SpawnedRows[0];
        Assert.AreEqual("t_coins", coinRow.EventTaskId);
        Assert.IsTrue(coinRow.ClaimButton.interactable);

        coinRow.ClaimButton.onClick.Invoke();
        Assert.AreEqual(150, SaveManager.loadProfile().coins, "Event claim must grant 150 coins atomically.");
        Assert.IsTrue(EventService.IsTaskClaimed(ev1, ev1.Tasks[0]));
        Assert.AreEqual("1/2", detailProgText.text);
        Assert.AreEqual(1f, detailSlider.value, 0.01f);
        Assert.IsFalse(EventService.TryClaimTask(ev1, ev1.Tasks[0]), "Duplicate claim must fail idempotently.");

        // 4.5 Clicking X on EventDetailPopup closes only the detail popup and stays on the Event main screen
        detailCloseBtn.onClick.Invoke();
        Assert.IsFalse(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.IsFalse(detailGo.activeSelf);
        Assert.AreEqual(UIPanelType.Event, uiMgr.CurrentScreen, "Closing EventDetailPopup must return to the main Event screen, not MainMenu/Map.");
        Assert.IsTrue(eventGo.activeSelf);

        // Re-open detail popup to verify primary CTA navigation
        eventPanel.SpawnedCards[0].BannerButton.onClick.Invoke();
        Assert.IsTrue(uiMgr.IsPanelOpen(UIPanelType.EventDetail));

        // 5. Clicking CTA jumps cleanly to target panel (UIPanelType.Map)
        ctaBtn.onClick.Invoke();
        Assert.IsFalse(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.AreEqual(UIPanelType.Map, uiMgr.CurrentScreen);

        // 6. Advancing clock past 7 days marks event ENDED / 0d 0h 0m and blocks late claims
        clock.Current = new DateTime(2026, 11, 25, 0, 0, 0);
        Assert.IsFalse(EventService.IsEventActive(ev1));
        Assert.AreEqual("ENDED", EventService.FormatRemainingTime(ev1));
        Assert.AreEqual("0d 0h 0m", EventService.FormatBannerCountdown(ev1));
        profile = SaveManager.loadProfile();
        profile.bestRunnerEndlessRooms = 10;
        SaveManager.TrySaveProfile(profile);
        Assert.IsFalse(EventService.TryClaimTask(ev1, ev1.Tasks[1]), "Expired events must block late task claims.");
    }

    [Test]
    public void StandaloneAchievementPanel_UpdatesSummaryHeader_ClaimsSkillUnlock_AndMissionPanelStaysDedicated()
    {
        AchievementDatabase achDb = AssetDatabase.LoadAssetAtPath<AchievementDatabase>("Assets/Data/Achievements/AchievementDatabase_Main.asset");
        MissionDatabase missionDb = AssetDatabase.LoadAssetAtPath<MissionDatabase>("Assets/Data/Missions/MissionDatabase_Main.asset");
        Assert.IsNotNull(achDb);
        Assert.IsNotNull(missionDb);

        // Standalone AchievementPanelUI setup
        GameObject achGo = CreateTestGameObject("AchievementOverlay");
        achGo.AddComponent<RectTransform>();
        AchievementPanelUI achPanel = achGo.AddComponent<AchievementPanelUI>();

        Slider topSlider = CreateTestSlider("AchSlider", achGo.transform);
        TMP_Text topProgressText = CreateTestText("AchProgressText", achGo.transform);
        GameObject achContainer = CreateTestGameObject("AchRowContainer", achGo.transform);
        achContainer.AddComponent<RectTransform>();
        achContainer.AddComponent<VerticalLayoutGroup>();

        AchievementRowWidget achRowPrefab = CreateAchievementRowPrefab("AchRowPrefab", null);

        SetPrivateField(achPanel, "achievementDatabase", achDb);
        SetPrivateField(achPanel, "totalCompletionSlider", topSlider);
        SetPrivateField(achPanel, "totalCompletionText", topProgressText);
        SetPrivateField(achPanel, "rowContainer", achContainer.transform);
        SetPrivateField(achPanel, "rowPrefab", achRowPrefab.gameObject);

        // Dedicated MissionPanelUI keeps Weekly & Daily without Achievement merging
        GameObject panelGo = CreateTestGameObject("MissionOverlay");
        panelGo.AddComponent<RectTransform>();
        MissionPanelUI missionPanel = panelGo.AddComponent<MissionPanelUI>();

        Slider missionSlider = CreateTestSlider("WeeklySlider", panelGo.transform);
        TMP_Text missionProgressText = CreateTestText("WeeklyProgressText", panelGo.transform);
        TMP_Text resetTimeText = CreateTestText("TimeText", panelGo.transform);
        Button chestBtn = CreateTestButton("ChestBtn", panelGo.transform);
        GameObject milestoneGo = CreateTestGameObject("Milestone1", panelGo.transform);
        milestoneGo.AddComponent<RectTransform>();
        MissionMilestoneWidget milestoneWidget = milestoneGo.AddComponent<MissionMilestoneWidget>();

        Button weeklyTabBtn = CreateTestButton("Tab_Weekly", panelGo.transform);
        TMP_Text weeklyTabLabel = CreateTestText("WeeklyLabel", weeklyTabBtn.transform);
        Button dailyTabBtn = CreateTestButton("Tab_Daily", panelGo.transform);
        TMP_Text dailyTabLabel = CreateTestText("DailyLabel", dailyTabBtn.transform);

        var tabs = new List<MissionCategoryTabUI>
        {
            new MissionCategoryTabUI { category = MissionCategory.Weekly, button = weeklyTabBtn, categoryLabel = weeklyTabLabel },
            new MissionCategoryTabUI { category = MissionCategory.Daily, button = dailyTabBtn, categoryLabel = dailyTabLabel },
        };

        GameObject rowContainer = CreateTestGameObject("RowContainer", panelGo.transform);
        rowContainer.AddComponent<RectTransform>();
        rowContainer.AddComponent<VerticalLayoutGroup>();
        MissionRowWidget rowPrefab = CreateRowPrefab("MissionRowPrefab", null, out _);

        SetPrivateField(missionPanel, "missionDatabase", missionDb);
        SetPrivateField(missionPanel, "categoryTabs", tabs);
        SetPrivateField(missionPanel, "weeklyProgressSlider", missionSlider);
        SetPrivateField(missionPanel, "weeklyProgressText", missionProgressText);
        SetPrivateField(missionPanel, "weeklyResetTimeText", resetTimeText);
        SetPrivateField(missionPanel, "topRewardChestButton", chestBtn);
        SetPrivateField(missionPanel, "milestoneWidgets", new List<MissionMilestoneWidget> { milestoneWidget });
        SetPrivateField(missionPanel, "rowContainer", rowContainer.transform);
        SetPrivateField(missionPanel, "rowPrefab", rowPrefab.gameObject);

        // Make Sector-1 achievements complete (15 valid clears -> Achievement_03 unlocks Shield!)
        ProfileData profile = SaveManager.loadProfile();
        profile.coins = 0;
        profile.completedLevelIDs.Add("Level_001");
        profile.lifetimeValidLevelClears = 15;
        SaveManager.TrySaveProfile(profile);

        InvokeLifecycleIfPresent(achPanel, "Awake");
        achPanel.Show();

        int eligibleTotal = 0;
        for (int i = 0; i < achDb.Achievements.Count; i++)
        {
            if (AchievementService.IsEligibleForCurrentProgression(achDb.Achievements[i]))
                eligibleTotal++;
        }
        Assert.Greater(eligibleTotal, 0);
        Assert.AreEqual($"0/{eligibleTotal}", topProgressText.text);

        AchievementRowWidget ach03Row = null;
        for (int i = 0; i < achPanel.SpawnedRows.Count; i++)
        {
            AchievementRowWidget r = achPanel.SpawnedRows[i];
            if (r == null || r.AchievementDefinition == null)
                continue;

            TMP_Text rowRewardText = GetPrivateField<TMP_Text>(r, "rewardText");
            Assert.AreEqual(r.AchievementDefinition.RewardAmount.ToString(), rowRewardText.text, "Achievement row reward text must display numeric amount only.");

            if (r.AchievementDefinition.AchievementId == "ach_03")
                ach03Row = r;
        }
        Assert.IsNotNull(ach03Row, "Expected Achievement_03 row in standalone AchievementPanelUI.");
        Assert.IsTrue(ach03Row.ClaimButton.interactable);
        ach03Row.ClaimButton.onClick.Invoke();

        Assert.IsTrue(AchievementService.IsClaimed(ach03Row.AchievementDefinition));
        Assert.IsTrue(SaveManager.loadProfile().HasSkill(PowerUpIds.Shield), "Claiming Achievement_03 must unlock Inertia Core ('shield').");
        Assert.AreEqual($"1/{eligibleTotal}", topProgressText.text);
        Assert.AreEqual(1f, topSlider.value, 0.01f);

        // Verify MissionPanelUI stays Weekly/Daily dedicated with top bar decorations intact
        InvokeLifecycleIfPresent(missionPanel, "Awake");
        missionPanel.Show();
        Assert.AreEqual(MissionCategory.Weekly, missionPanel.SelectedCategory);
        Assert.IsTrue(resetTimeText.gameObject.activeSelf);
        Assert.IsTrue(chestBtn.gameObject.activeSelf);
        Assert.IsTrue(milestoneWidget.gameObject.activeSelf);
    }

    [Test]
    public void LevelClimbEvent_WithProgressBarMilestones_AndLeaderboard_AdvancesStagesIsolatedFromCampaign_ClaimsMilestones_AndReportsToPlayGames()
    {
        LocalClock.Provider = new FixedLocalClockProvider(new DateTime(2026, 11, 16, 0, 0, 0));

        EconomyManager economy = SpawnSingleton<EconomyManager>("Economy");
        SpawnSingleton<RewardService>("RewardService");
        SpawnSingleton<ProgressionManager>("Progression");
        PlayGamesService pgService = SpawnSingleton<PlayGamesService>("PlayGames");

        PlayGamesConfig pgConfig = TrackAsset(ScriptableObject.CreateInstance<PlayGamesConfig>());
        pgConfig.ConfigureForTesting(
            enabled: true,
            autoSignIn: false,
            enableCloudSync: false,
            syncAchs: false,
            syncBoards: true,
            achievements: null,
            leaderboards: new[]
            {
                new PlayGamesLeaderboardMap
                {
                    leaderboardKey = PlayGamesConfig.LeaderboardEventGravityTower,
                    gpgsLeaderboardId = "CgkI_event_tower_test"
                }
            });
        PlayGamesConfig.SetActiveConfig(pgConfig);

        var fakeBackend = new TestEventPlayGamesBackend();
        pgService.SetBackendForTesting(fakeBackend);
        AuthResult authResult = pgService.SignInAsync(interactive: false).GetAwaiter().GetResult();
        Assert.IsTrue(authResult.Success);

        LevelData stage0 = CreateSyntheticEventStage("ev_tower_s1", "Tower Floor 1");
        LevelData stage1 = CreateSyntheticEventStage("ev_tower_s2", "Tower Floor 2");

        Sprite incompleteSprite = CreateDummySprite();
        Sprite completeSprite = CreateDummySprite();
        Sprite claimedSprite = CreateDummySprite();
        Sprite rivalSprite = CreateDummySprite();

        fakeBackend.MockLeaderboardEntries.Add(new PlayGamesLeaderboardEntry
        {
            userId = "rival_1",
            displayName = "RivalBot",
            score = 1,
            rank = 1,
            avatarSprite = rivalSprite
        });

        GameEventDefinition climbEvent = TrackAsset(ScriptableObject.CreateInstance<GameEventDefinition>());
        climbEvent.ConfigureLevelClimb(
            id: "ev_tower_test",
            displayTitle: "GRAVITY TOWER",
            rulesText: "Climb isolated event floors!",
            fixedDateSchedule: false,
            isoStartDate: string.Empty,
            daysDuration: 7,
            hideExpired: false,
            eventProgressMode: EventProgressMode.ProgressBarWithMilestones,
            stageLevels: new[] { stage0, stage1 },
            firstClearCoinsPerStage: 25,
            allowReplay: true,
            milestoneEntries: new[]
            {
                new EventMilestoneEntry
                {
                    milestoneId = "m1",
                    requiredProgress = 1,
                    reward = new EventRewardSpec { rewardType = MissionRewardType.Coins, rewardAmount = 100 },
                    incompleteSprite = incompleteSprite,
                    completeSprite = completeSprite,
                    claimedSprite = claimedSprite
                },
                new EventMilestoneEntry
                {
                    milestoneId = "m2",
                    requiredProgress = 2,
                    reward = new EventRewardSpec { rewardType = MissionRewardType.Gems, rewardAmount = 20 },
                    incompleteSprite = incompleteSprite,
                    completeSprite = completeSprite,
                    claimedSprite = claimedSprite
                }
            },
            finalCompletionReward: default,
            withLeaderboard: true,
            metric: EventLeaderboardMetric.HighestStageCleared,
            pgLeaderboardKey: PlayGamesConfig.LeaderboardEventGravityTower,
            detailCtaLabel: "CLIMB TOWER");

        EventDatabase db = TrackAsset(ScriptableObject.CreateInstance<EventDatabase>());
        db.SetEvents(new[] { climbEvent });

        GameObject flowGo = CreateTestGameObject("LevelFlow");
        LevelFlowController flow = flowGo.AddComponent<LevelFlowController>();
        SetPrivateField(flow, "levelLoader", flowGo.AddComponent<LevelLoader>());
        SetPrivateField(flow, "objectiveSystem", flowGo.AddComponent<ObjectiveSystem>());
        InvokeLifecycleIfPresent(flow, "Awake");

        GameObject uiMgrGo = CreateTestGameObject("UIManager");
        UIManager uiMgr = uiMgrGo.AddComponent<UIManager>();

        GameObject mainMenuGo = CreateTestGameObject("MainMenuScreen");
        mainMenuGo.SetActive(false);
        mainMenuGo.AddComponent<RectTransform>();
        MainMenuUI mainMenu = mainMenuGo.AddComponent<MainMenuUI>();
        SetPrivateField(mainMenu, "flowController", flow);
        InvokeLifecycleIfPresent(mainMenu, "Awake");

        GameObject hudGo = CreateTestGameObject("GameplayScreen");
        hudGo.SetActive(false);
        hudGo.AddComponent<RectTransform>();
        InGameHUD hudUI = hudGo.AddComponent<InGameHUD>();
        SetPrivateField(hudUI, "flowController", flow);
        InvokeLifecycleIfPresent(hudUI, "Awake");

        GameObject mapGo = CreateTestGameObject("CampaignMapOverlay");
        mapGo.SetActive(false);
        mapGo.AddComponent<RectTransform>();
        CampaignMapUI mapUI = mapGo.AddComponent<CampaignMapUI>();
        GameObject worldMapPanel = CreateTestGameObject("WorldMapPanel", mapGo.transform);
        GameObject levelSelectPanel = CreateTestGameObject("LevelSelectPanel", mapGo.transform);
        SetPrivateField(mapUI, "worldMapPanel", worldMapPanel);
        SetPrivateField(mapUI, "levelSelectPanel", levelSelectPanel);
        SetPrivateField(mapUI, "flowController", flow);
        InvokeLifecycleIfPresent(mapUI, "Awake");

        GameObject eventGo = CreateTestGameObject("EventOverlay");
        eventGo.SetActive(false);
        eventGo.AddComponent<RectTransform>();
        EventPanelUI eventPanel = eventGo.AddComponent<EventPanelUI>();
        GameObject bannerContainer = CreateTestGameObject("BannerContainer", eventGo.transform);
        bannerContainer.AddComponent<RectTransform>();
        EventBannerCardWidget bannerTemplate = CreateBannerTemplate("BannerTemplate", null);

        GameObject detailGo = CreateTestGameObject("EventDetailPopup", eventGo.transform);
        detailGo.SetActive(false);
        detailGo.AddComponent<RectTransform>();
        EventDetailPopupUI detailPopup = detailGo.AddComponent<EventDetailPopupUI>();
        TMP_Text detailTitle = CreateTestText("DetailTitle", detailGo.transform);
        TMP_Text detailRules = CreateTestText("DetailRules", detailGo.transform);
        TMP_Text detailDaysLeft = CreateTestText("DetailDaysLeft", detailGo.transform);
        GameObject progressSection = CreateTestGameObject("ProgressSection", detailGo.transform);
        progressSection.AddComponent<RectTransform>();
        Slider detailSlider = CreateTestSlider("DetailSlider", progressSection.transform);
        TMP_Text detailProgText = CreateTestText("DetailProgText", progressSection.transform);
        Button topChestBtn = CreateTestButton("TopChestBtn", progressSection.transform);
        Image topChestImg = topChestBtn.GetComponent<Image>();
        MissionMilestoneWidget milestone1Widget = CreateMilestoneWidget("Milestone1", progressSection.transform, out Button m1Btn);
        MissionMilestoneWidget milestone2Widget = CreateMilestoneWidget("Milestone2", progressSection.transform, out Button _);
        TMP_Text stageStatus = CreateTestText("StageStatus", detailGo.transform);
        GameObject taskListSection = CreateTestGameObject("TaskListSection", detailGo.transform);
        taskListSection.AddComponent<RectTransform>();
        GameObject taskContainer = CreateTestGameObject("TaskContainer", taskListSection.transform);
        taskContainer.AddComponent<RectTransform>();
        MissionRowWidget taskRowPrefab = CreateRowPrefab("EventTaskRowPrefab", null, out _);
        Button ctaBtn = CreateTestButton("CtaBtn", detailGo.transform);
        GameObject leaderboardSection = CreateTestGameObject("LeaderboardSection", detailGo.transform);
        leaderboardSection.AddComponent<RectTransform>();
        GameObject leaderboardContainer = CreateTestGameObject("LeaderboardContainer", leaderboardSection.transform);
        leaderboardContainer.AddComponent<RectTransform>();
        EventLeaderboardRowWidget leaderboardRowPrefab = CreateLeaderboardRowPrefab("EventLeaderboardRowPrefab", null);
        Button detailCloseBtn = CreateTestButton("DetailCloseBtn", detailGo.transform);

        SetPrivateField(detailPopup, "titleText", detailTitle);
        SetPrivateField(detailPopup, "rulesDescriptionText", detailRules);
        SetPrivateField(detailPopup, "daysLeftText", detailDaysLeft);
        SetPrivateField(detailPopup, "progressSectionRoot", progressSection);
        SetPrivateField(detailPopup, "eventProgressSlider", detailSlider);
        SetPrivateField(detailPopup, "eventProgressText", detailProgText);
        SetPrivateField(detailPopup, "topRewardChestButton", topChestBtn);
        SetPrivateField(detailPopup, "topRewardChestImage", topChestImg);
        SetPrivateField(detailPopup, "milestoneWidgets", new List<MissionMilestoneWidget> { milestone1Widget, milestone2Widget });
        SetPrivateField(detailPopup, "stageStatusText", stageStatus);
        SetPrivateField(detailPopup, "taskListSectionRoot", taskListSection);
        SetPrivateField(detailPopup, "taskRowContainer", taskContainer.transform);
        SetPrivateField(detailPopup, "taskRowPrefab", taskRowPrefab.gameObject);
        SetPrivateField(detailPopup, "ctaActionButton", ctaBtn);
        SetPrivateField(detailPopup, "leaderboardSectionRoot", leaderboardSection);
        SetPrivateField(detailPopup, "leaderboardRowContainer", leaderboardContainer.transform);
        SetPrivateField(detailPopup, "leaderboardRowPrefab", leaderboardRowPrefab.gameObject);
        SetPrivateField(detailPopup, "closeButton", detailCloseBtn);
        InvokeLifecycleIfPresent(detailPopup, "Awake");

        SetPrivateField(eventPanel, "eventDatabase", db);
        SetPrivateField(eventPanel, "bannerContainer", bannerContainer.transform);
        SetPrivateField(eventPanel, "bannerCardPrefab", bannerTemplate.gameObject);
        SetPrivateField(eventPanel, "eventDetailPopup", detailPopup);
        InvokeLifecycleIfPresent(eventPanel, "Awake");

        GameObject resultGo = CreateTestGameObject("ResultOverlay");
        resultGo.SetActive(false);
        resultGo.AddComponent<RectTransform>();
        ResultPanelUI resultUI = resultGo.AddComponent<ResultPanelUI>();
        GameObject compPanel = CreateTestGameObject("LevelCompletedPanel", resultGo.transform);
        compPanel.AddComponent<RectTransform>();
        TMP_Text compTitle = CreateTestText("CompletionTitle", compPanel.transform);
        TMP_Text compCoins = CreateTestText("CoinsEarned", compPanel.transform);
        Button nextBtn = CreateTestButton("NextBtn", compPanel.transform);
        Button compMapBtn = CreateTestButton("CompMapBtn", compPanel.transform);
        GameObject failPanel = CreateTestGameObject("LevelFailedPanel", resultGo.transform);
        failPanel.AddComponent<RectTransform>();
        Button failMapBtn = CreateTestButton("FailMapBtn", failPanel.transform);

        SetPrivateField(resultUI, "flowController", flow);
        SetPrivateField(resultUI, "completionPanel", compPanel);
        SetPrivateField(resultUI, "completionTitleText", compTitle);
        SetPrivateField(resultUI, "coinsEarnedText", compCoins);
        SetPrivateField(resultUI, "nextLevelButton", nextBtn);
        SetPrivateField(resultUI, "completionMapButton", compMapBtn);
        SetPrivateField(resultUI, "failurePanel", failPanel);
        SetPrivateField(resultUI, "failureMapButton", failMapBtn);
        InvokeLifecycleIfPresent(resultUI, "Awake");

        SetPrivateField(uiMgr, "panelMappings", new List<UIManager.UIPanelMapping>
        {
            new UIManager.UIPanelMapping { panelType = UIPanelType.MainMenu, panelObject = mainMenuGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.GameplayHUD, panelObject = hudGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.Map, panelObject = mapGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.Event, panelObject = eventGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.EventDetail, panelObject = detailGo, layer = UILayer.Popup },
            new UIManager.UIPanelMapping { panelType = UIPanelType.Result, panelObject = resultGo, layer = UILayer.Popup, freezeTime = true },
        });
        InvokeLifecycleIfPresent(uiMgr, "Awake");

        // Verify old external button / single-text fields were replaced cleanly with the embedded Leaderboard section
        BindingFlags allInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Assert.IsNull(typeof(EventDetailPopupUI).GetField("leaderboardButton", allInstance));
        Assert.IsNull(typeof(EventDetailPopupUI).GetField("leaderboardBestText", allInstance));

        // 1. Open Event screen & click Event banner
        uiMgr.ShowScreen(UIPanelType.Event);
        Assert.AreEqual(1, eventPanel.SpawnedCards.Count);
        eventPanel.SpawnedCards[0].BannerButton.onClick.Invoke();

        Assert.IsTrue(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.IsFalse(taskListSection.activeSelf, "LevelClimb events must hide the TaskChecklist section.");
        Assert.IsTrue(progressSection.activeSelf);
        Assert.AreEqual("0/2", detailProgText.text);
        Assert.AreEqual("STAGE 1/2", stageStatus.text);
        Assert.IsTrue(ctaBtn.gameObject.activeSelf && ctaBtn.interactable);
        Assert.IsTrue(leaderboardSection.activeSelf);
        Assert.AreEqual("CgkI_event_tower_test", fakeBackend.LastLoadedLeaderboardId);
        Assert.AreEqual(1, detailPopup.SpawnedLeaderboardRows.Count);
        Assert.AreEqual("1", detailPopup.SpawnedLeaderboardRows[0].RankText.text);
        Assert.AreEqual("RivalBot", detailPopup.SpawnedLeaderboardRows[0].NameText.text);
        Assert.AreEqual("1", detailPopup.SpawnedLeaderboardRows[0].ScoreText.text);
        Assert.AreSame(rivalSprite, detailPopup.SpawnedLeaderboardRows[0].IconImage.sprite);

        // 2. Click CTA to launch isolated Event Stage 0
        ctaBtn.onClick.Invoke();
        Assert.IsTrue(flow.IsEventLevelRunActive);
        Assert.AreEqual(0, flow.ActiveEventStageIndex);
        Assert.IsTrue(flow.HasNextEventLevel);

        MethodInfo handleObjectiveCompleted = typeof(LevelFlowController).GetMethod(
            "HandleObjectiveCompleted",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(handleObjectiveCompleted);

        // 3. Complete Stage 0 -> Event clears isolated from Campaign + leaderboard upload
        handleObjectiveCompleted.Invoke(flow, null);
        Assert.IsFalse(SaveManager.loadProfile().completedLevelIDs.Contains("ev_tower_s1"), "Event stage clears must NOT pollute Campaign completedLevelIDs.");
        Assert.AreEqual(1, EventService.GetClearedStageCount(climbEvent));
        Assert.AreEqual(25, economy.Coins);
        Assert.IsTrue(uiMgr.IsPanelOpen(UIPanelType.Result));
        Assert.AreEqual("EVENT STAGE 1/2", compTitle.text);
        Assert.IsTrue(nextBtn.gameObject.activeSelf);
        Assert.AreEqual("CgkI_event_tower_test", fakeBackend.LastReportedLeaderboardId);
        Assert.AreEqual(1L, fakeBackend.LastReportedScore);

        // 4. Advance via Next button -> Event Stage 1
        nextBtn.onClick.Invoke();
        Assert.AreEqual(1, flow.ActiveEventStageIndex);
        Assert.IsFalse(flow.HasNextEventLevel);

        // 5. Complete Stage 1
        handleObjectiveCompleted.Invoke(flow, null);
        Assert.IsTrue(EventService.IsEventAllStagesCleared(climbEvent));
        Assert.AreEqual(50, economy.Coins);
        Assert.AreEqual("EVENT COMPLETE!", compTitle.text);
        Assert.IsFalse(nextBtn.gameObject.activeSelf);
        Assert.AreEqual(2L, fakeBackend.LastReportedScore);

        // 6. Return to Map button from Event Result routes back directly to Event + EventDetail
        compMapBtn.onClick.Invoke();
        Assert.AreEqual(UIPanelType.Event, uiMgr.CurrentScreen);
        Assert.IsTrue(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.AreEqual("2/2", detailProgText.text);
        Assert.AreEqual("ALL 2 STAGES CLEARED!", stageStatus.text);
        Assert.IsTrue(ctaBtn.gameObject.activeSelf && ctaBtn.interactable);
        Assert.AreEqual(2, detailPopup.SpawnedLeaderboardRows.Count);
        Assert.AreEqual("1", detailPopup.SpawnedLeaderboardRows[0].RankText.text);
        Assert.AreEqual("EventTestPlayer", detailPopup.SpawnedLeaderboardRows[0].NameText.text);
        Assert.AreEqual("2", detailPopup.SpawnedLeaderboardRows[0].ScoreText.text);
        Assert.AreEqual("2", detailPopup.SpawnedLeaderboardRows[1].RankText.text);
        Assert.AreEqual("RivalBot", detailPopup.SpawnedLeaderboardRows[1].NameText.text);
        Assert.AreEqual("1", detailPopup.SpawnedLeaderboardRows[1].ScoreText.text);

        // 7. Claim milestone 1 via milestone widget button and milestone 2 via chest button
        m1Btn.onClick.Invoke();
        Assert.AreEqual(150, economy.Coins);
        Assert.IsTrue(EventService.IsMilestoneClaimed(climbEvent, climbEvent.Milestones[0]));

        topChestBtn.onClick.Invoke();
        Assert.AreEqual(20, economy.Gems);
        Assert.IsTrue(EventService.IsMilestoneClaimed(climbEvent, climbEvent.Milestones[1]));
        Assert.IsFalse(EventService.TryClaimMilestone(climbEvent, climbEvent.Milestones[1]), "Duplicate milestone claim must fail.");
    }

    [Test]
    public void LevelClimbEvent_ClearAllOnlyMode_HidesProgressBarAndLeaderboard_AndAutoGrantsCompletionRewardOnFinalStage()
    {
        LocalClock.Provider = new FixedLocalClockProvider(new DateTime(2026, 11, 16, 0, 0, 0));

        EconomyManager economy = SpawnSingleton<EconomyManager>("Economy");
        SpawnSingleton<RewardService>("RewardService");

        LevelData stage0 = CreateSyntheticEventStage("ev_clear_s1", "Clear Stage 1");
        LevelData stage1 = CreateSyntheticEventStage("ev_clear_s2", "Clear Stage 2");

        GameEventDefinition clearAllEvent = TrackAsset(ScriptableObject.CreateInstance<GameEventDefinition>());
        clearAllEvent.ConfigureLevelClimb(
            id: "ev_clear_all_only",
            displayTitle: "BOSS RUSH",
            rulesText: "Clear both floors to earn Gems!",
            fixedDateSchedule: false,
            isoStartDate: string.Empty,
            daysDuration: 7,
            hideExpired: false,
            eventProgressMode: EventProgressMode.ClearAllOnly,
            stageLevels: new[] { stage0, stage1 },
            firstClearCoinsPerStage: 10,
            allowReplay: true,
            milestoneEntries: null,
            finalCompletionReward: new EventRewardSpec
            {
                rewardType = MissionRewardType.Gems,
                rewardAmount = 15
            },
            withLeaderboard: false);

        GameObject detailGo = CreateTestGameObject("EventDetailClearAll");
        detailGo.SetActive(false);
        detailGo.AddComponent<RectTransform>();
        EventDetailPopupUI detailPopup = detailGo.AddComponent<EventDetailPopupUI>();
        Slider detailSlider = CreateTestSlider("DetailSlider", detailGo.transform);
        Button topChestBtn = CreateTestButton("TopChestBtn", detailGo.transform);
        GameObject lbContainer = CreateTestGameObject("LeaderboardContainer", detailGo.transform);
        lbContainer.AddComponent<RectTransform>();
        EventLeaderboardRowWidget lbRowPrefab = CreateLeaderboardRowPrefab("ClearAllLbRowPrefab", null);
        TMP_Text stageStatus = CreateTestText("StageStatus", detailGo.transform);
        GameObject taskListSection = CreateTestGameObject("TaskListSection", detailGo.transform);
        Button ctaBtn = CreateTestButton("CtaBtn", detailGo.transform);

        // Leave progressSectionRoot & leaderboardSectionRoot null to verify fallback hiding
        SetPrivateField(detailPopup, "eventProgressSlider", detailSlider);
        SetPrivateField(detailPopup, "topRewardChestButton", topChestBtn);
        SetPrivateField(detailPopup, "leaderboardRowContainer", lbContainer.transform);
        SetPrivateField(detailPopup, "leaderboardRowPrefab", lbRowPrefab.gameObject);
        SetPrivateField(detailPopup, "stageStatusText", stageStatus);
        SetPrivateField(detailPopup, "taskListSectionRoot", taskListSection);
        SetPrivateField(detailPopup, "ctaActionButton", ctaBtn);
        InvokeLifecycleIfPresent(detailPopup, "Awake");

        detailGo.SetActive(true);
        detailPopup.BindEvent(clearAllEvent);
        detailPopup.Show();

        Assert.IsFalse(detailSlider.gameObject.activeSelf);
        Assert.IsFalse(topChestBtn.gameObject.activeSelf);
        Assert.IsFalse(lbContainer.activeSelf);
        Assert.AreEqual(0, detailPopup.SpawnedLeaderboardRows.Count);
        Assert.IsFalse(taskListSection.activeSelf);
        Assert.AreEqual("STAGE 1/2", stageStatus.text);
        Assert.IsTrue(ctaBtn.gameObject.activeSelf && ctaBtn.interactable);

        EventService.SettleEventStageCompletion(clearAllEvent, 0, 3, 8);
        Assert.AreEqual(10, economy.Coins);
        Assert.AreEqual(0, economy.Gems);
        Assert.IsFalse(EventService.IsEventCompletionRewardClaimed(clearAllEvent));

        EventService.SettleEventStageCompletion(clearAllEvent, 1, 3, 9);
        Assert.AreEqual(20, economy.Coins);
        Assert.AreEqual(15, economy.Gems);
        Assert.IsTrue(EventService.IsEventCompletionRewardClaimed(clearAllEvent));
        Assert.IsTrue(EventService.IsEventAllStagesCleared(clearAllEvent));

        // Replay must not duplicate coins or completion Gems
        EventService.SettleEventStageCompletion(clearAllEvent, 1, 3, 7);
        Assert.AreEqual(20, economy.Coins);
        Assert.AreEqual(15, economy.Gems);
    }

    [Test]
    public void EventCardHeroTransition_ExpandsCardBackgroundFullScreen_HidesEventPanelUI_AndCollapsesBackOnExit()
    {
        LocalClock.Provider = new FixedLocalClockProvider(new DateTime(2026, 11, 16, 0, 0, 0));

        GameObject canvasGo = CreateTestGameObject("HeroTestCanvas");
        RectTransform canvasRect = canvasGo.AddComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(1080f, 1920f);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();

        GameObject overlaysGo = CreateTestGameObject("Overlays", canvasGo.transform);
        RectTransform overlaysRect = overlaysGo.AddComponent<RectTransform>();
        overlaysRect.anchorMin = Vector2.zero;
        overlaysRect.anchorMax = Vector2.one;
        overlaysRect.sizeDelta = Vector2.zero;

        GameObject popupsGo = CreateTestGameObject("Popups", canvasGo.transform);
        RectTransform popupsRect = popupsGo.AddComponent<RectTransform>();
        popupsRect.anchorMin = Vector2.zero;
        popupsRect.anchorMax = Vector2.one;
        popupsRect.sizeDelta = Vector2.zero;

        GameObject uiMgrGo = CreateTestGameObject("UIManager", canvasGo.transform);
        UIManager uiMgr = uiMgrGo.AddComponent<UIManager>();
        GameObject backdropGo = CreateTestGameObject("GlitchBackdrop", popupsGo.transform);
        backdropGo.AddComponent<RectTransform>();
        backdropGo.SetActive(false);
        SetPrivateField(uiMgr, "glitchBackdrop", backdropGo.GetComponent<RectTransform>());

        // EventOverlay mirroring MainMenu.unity hierarchy
        GameObject eventGo = CreateTestGameObject("EventOverlay", overlaysGo.transform);
        RectTransform eventRect = eventGo.AddComponent<RectTransform>();
        eventRect.anchorMin = Vector2.zero;
        eventRect.anchorMax = Vector2.one;
        eventRect.sizeDelta = new Vector2(0f, -600f);
        EventPanelUI eventPanel = eventGo.AddComponent<EventPanelUI>();

        TMP_Text panelTitle = CreateTestText("Title", eventGo.transform);
        panelTitle.text = "EVENTS";

        GameObject scrollGo = CreateTestGameObject("EventScrollView", eventGo.transform);
        RectTransform scrollRectTransform = scrollGo.AddComponent<RectTransform>();
        scrollRectTransform.anchorMin = Vector2.zero;
        scrollRectTransform.anchorMax = Vector2.one;
        scrollRectTransform.sizeDelta = Vector2.zero;
        ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();

        GameObject viewportGo = CreateTestGameObject("Viewport", scrollGo.transform);
        RectTransform viewportRect = viewportGo.AddComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.sizeDelta = Vector2.zero;
        viewportGo.AddComponent<RectMask2D>();

        GameObject bannerContainerGo = CreateTestGameObject("BannerContainer", viewportGo.transform);
        RectTransform bannerContainerRect = bannerContainerGo.AddComponent<RectTransform>();
        bannerContainerRect.anchorMin = new Vector2(0f, 1f);
        bannerContainerRect.anchorMax = new Vector2(1f, 1f);
        bannerContainerRect.pivot = new Vector2(0.5f, 1f);
        bannerContainerRect.sizeDelta = new Vector2(0f, 900f);
        bannerContainerGo.AddComponent<VerticalLayoutGroup>();

        scrollRect.viewport = viewportRect;
        scrollRect.content = bannerContainerRect;

        // Card prefab matching EventRow.prefab (Background is child GameObject of card)
        GameObject prefabGo = CreateTestGameObject("EventRowHeroPrefab");
        RectTransform prefabRect = prefabGo.AddComponent<RectTransform>();
        prefabRect.sizeDelta = new Vector2(1080f, 400f);
        Button prefabBtn = prefabGo.AddComponent<Button>();

        GameObject prefabBgGo = CreateTestGameObject("Background", prefabGo.transform);
        RectTransform prefabBgRect = prefabBgGo.AddComponent<RectTransform>();
        prefabBgRect.anchorMin = Vector2.zero;
        prefabBgRect.anchorMax = Vector2.one;
        prefabBgRect.offsetMin = Vector2.zero;
        prefabBgRect.offsetMax = Vector2.zero;
        Image prefabBgImg = prefabBgGo.AddComponent<Image>();
        prefabBtn.targetGraphic = prefabBgImg;

        GameObject prefabIconGo = CreateTestGameObject("EventBanner", prefabGo.transform);
        prefabIconGo.AddComponent<RectTransform>();
        Image prefabIconImg = prefabIconGo.AddComponent<Image>();
        TMP_Text prefabTitle = CreateTestText("TitleText", prefabGo.transform);
        TMP_Text prefabDate = CreateTestText("Date", prefabGo.transform);
        TMP_Text prefabRewardNum = CreateTestText("RewardNumber", prefabGo.transform);
        GameObject prefabRewardIconGo = CreateTestGameObject("RewardIcon", prefabGo.transform);
        prefabRewardIconGo.AddComponent<RectTransform>();
        Image prefabRewardIcon = prefabRewardIconGo.AddComponent<Image>();

        EventBannerCardWidget prefabWidget = prefabGo.AddComponent<EventBannerCardWidget>();
        SetPrivateField(prefabWidget, "backgroundImage", prefabBgImg);
        SetPrivateField(prefabWidget, "iconImage", prefabIconImg);
        SetPrivateField(prefabWidget, "titleText", prefabTitle);
        SetPrivateField(prefabWidget, "dateText", prefabDate);
        SetPrivateField(prefabWidget, "rewardNumberText", prefabRewardNum);
        SetPrivateField(prefabWidget, "rewardIconImage", prefabRewardIcon);
        SetPrivateField(prefabWidget, "bannerButton", prefabBtn);
        prefabGo.SetActive(false);

        // EventPopup mirroring MainMenu.unity with UIPanelAnimator (FadeAndZoom, playOnEnable = true)
        GameObject detailGo = CreateTestGameObject("EventPopup", popupsGo.transform);
        RectTransform detailRect = detailGo.AddComponent<RectTransform>();
        detailRect.anchorMin = Vector2.zero;
        detailRect.anchorMax = Vector2.one;
        detailRect.sizeDelta = Vector2.zero;
        CanvasGroup detailCg = detailGo.AddComponent<CanvasGroup>();
        UIPanelAnimator legacyAnimator = detailGo.AddComponent<UIPanelAnimator>();
        SetPrivateField(legacyAnimator, "mode", UIPanelAnimator.AnimationMode.FadeAndZoom);
        SetPrivateField(legacyAnimator, "playOnEnable", true);
        SetPrivateField(legacyAnimator, "canvasGroup", detailCg);

        EventDetailPopupUI detailPopup = detailGo.AddComponent<EventDetailPopupUI>();
        GameObject detailBgGo = CreateTestGameObject("Background", detailGo.transform);
        detailBgGo.AddComponent<RectTransform>();
        detailBgGo.AddComponent<Image>();
        GameObject detailFrameGo = CreateTestGameObject("Frame", detailGo.transform);
        detailFrameGo.AddComponent<RectTransform>();
        detailFrameGo.AddComponent<Image>();
        Button exitBtn = CreateTestButton("ExitBtn", detailGo.transform);
        GameObject heroGo = CreateTestGameObject("HeroBanner", detailGo.transform);
        heroGo.AddComponent<RectTransform>();
        Image heroImg = heroGo.AddComponent<Image>();
        TMP_Text detailTitle = CreateTestText("Title", detailGo.transform);
        TMP_Text detailRules = CreateTestText("Description", detailGo.transform);
        TMP_Text detailDaysLeft = CreateTestText("DayLeft", detailGo.transform);
        Button ctaBtn = CreateTestButton("Play", detailGo.transform);

        SetPrivateField(detailPopup, "closeButton", exitBtn);
        SetPrivateField(detailPopup, "eventBannerIconImage", heroImg);
        SetPrivateField(detailPopup, "titleText", detailTitle);
        SetPrivateField(detailPopup, "rulesDescriptionText", detailRules);
        SetPrivateField(detailPopup, "daysLeftText", detailDaysLeft);
        SetPrivateField(detailPopup, "ctaActionButton", ctaBtn);
        SetPrivateField(detailPopup, "panelAnimator", legacyAnimator);
        InvokeLifecycleIfPresent(detailPopup, "Awake");

        // Database with 2 events
        EventDatabase db = TrackAsset(ScriptableObject.CreateInstance<EventDatabase>());
        GameEventDefinition ev1 = TrackAsset(ScriptableObject.CreateInstance<GameEventDefinition>());
        ev1.Configure("ev_hero_1", "HERO ONE", "Rules 1", false, string.Empty, 7, false,
            EventBannerActionType.OpenEventDetailPopup, "PLAY", EventBannerActionType.JumpToPanel, UIPanelType.Map, RunnerModeKind.Endless, null);
        GameEventDefinition ev2 = TrackAsset(ScriptableObject.CreateInstance<GameEventDefinition>());
        ev2.Configure("ev_hero_2", "HERO TWO", "Rules 2", false, string.Empty, 7, false,
            EventBannerActionType.OpenEventDetailPopup, "PLAY", EventBannerActionType.JumpToPanel, UIPanelType.Map, RunnerModeKind.Endless, null);
        db.SetEvents(new[] { ev1, ev2 });

        SetPrivateField(eventPanel, "eventDatabase", db);
        SetPrivateField(eventPanel, "bannerContainer", bannerContainerGo.transform);
        SetPrivateField(eventPanel, "bannerCardPrefab", prefabGo);
        SetPrivateField(eventPanel, "eventDetailPopup", detailPopup);
        InvokeLifecycleIfPresent(eventPanel, "Awake");

        SetPrivateField(uiMgr, "panelMappings", new List<UIManager.UIPanelMapping>
        {
            new UIManager.UIPanelMapping { panelType = UIPanelType.Event, panelObject = eventGo, layer = UILayer.Screen },
            new UIManager.UIPanelMapping { panelType = UIPanelType.EventDetail, panelObject = detailGo, layer = UILayer.Popup },
        });
        InvokeLifecycleIfPresent(uiMgr, "Awake");

        uiMgr.ShowScreen(UIPanelType.Event);
        Assert.AreEqual(2, eventPanel.SpawnedCards.Count);

        EventBannerCardWidget card0 = eventPanel.SpawnedCards[0];
        EventBannerCardWidget card1 = eventPanel.SpawnedCards[1];
        RectTransform card0BgRect = card0.BackgroundImage.rectTransform;
        Transform originalBgParent = card0BgRect.parent;
        int originalBgSibling = card0BgRect.GetSiblingIndex();

        // 1. Click Card 0 -> Background detaches to Popups, stretches full screen, hides EventPanelUI & Card 0 children
        card0.BannerButton.onClick.Invoke();

        Assert.AreEqual(EventCardHeroTransition.TransitionState.Expanded, eventPanel.HeroTransition.State);
        Assert.AreSame(popupsGo.transform, card0BgRect.parent, "Selected Background must reparent out of RectMask2D into Popups.");
        Assert.GreaterOrEqual(card0BgRect.sizeDelta.x, popupsRect.rect.width - 1f);
        Assert.GreaterOrEqual(card0BgRect.sizeDelta.y, popupsRect.rect.height - 1f);
        Assert.IsFalse(scrollRect.enabled, "ScrollRect must be locked while expanded.");
        Assert.IsFalse(backdropGo.activeSelf, "GlitchBackdrop must stay disabled for EventDetail.");

        Assert.AreEqual(0f, panelTitle.GetComponent<CanvasGroup>().alpha, 0.001f, "EventPanelUI Title must hide.");
        Assert.AreEqual(0f, card1.GetComponent<CanvasGroup>().alpha, 0.001f, "Other event cards must hide.");
        Assert.AreEqual(0f, card0.TitleText.GetComponent<CanvasGroup>().alpha, 0.001f, "Selected card inner text must hide.");
        Assert.AreEqual(0f, card0.IconImage.GetComponent<CanvasGroup>().alpha, 0.001f, "Selected card inner icon must hide.");

        Assert.IsTrue(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.IsTrue(detailGo.activeSelf);
        Assert.IsFalse(legacyAnimator.enabled, "Legacy UIPanelAnimator must be suppressed to avoid FadeAndZoom conflict.");
        Assert.IsTrue(detailTitle.gameObject.activeInHierarchy);
        Assert.IsTrue(heroImg.gameObject.activeInHierarchy);
        Assert.AreEqual(1f, detailCg.alpha, 0.001f);

        // 2. RefreshBanners while expanded must preserve the card & detached hero Background in-place
        eventPanel.RefreshBanners();
        Assert.AreSame(card0, eventPanel.SpawnedCards[0]);
        Assert.AreSame(popupsGo.transform, card0BgRect.parent);

        // 3. Click ExitBtn on EventDetailPopup -> closes popup, collapses Background back to Card 0, restores EventPanelUI
        exitBtn.onClick.Invoke();

        Assert.IsFalse(uiMgr.IsPanelOpen(UIPanelType.EventDetail));
        Assert.IsFalse(detailGo.activeSelf);
        Assert.AreEqual(EventCardHeroTransition.TransitionState.Idle, eventPanel.HeroTransition.State);
        Assert.AreSame(originalBgParent, card0BgRect.parent, "Card 0 Background must return to its original card parent.");
        Assert.AreEqual(originalBgSibling, card0BgRect.GetSiblingIndex());
        Assert.AreEqual(Vector2.zero, card0BgRect.anchorMin);
        Assert.AreEqual(Vector2.one, card0BgRect.anchorMax);
        Assert.AreEqual(Vector2.zero, card0BgRect.sizeDelta);
        Assert.IsTrue(scrollRect.enabled, "ScrollRect must re-enable after collapse.");

        Assert.AreEqual(1f, panelTitle.GetComponent<CanvasGroup>().alpha, 0.001f, "EventPanelUI Title must restore.");
        Assert.AreEqual(1f, card1.GetComponent<CanvasGroup>().alpha, 0.001f, "Other event cards must restore.");
        Assert.AreEqual(1f, card0.TitleText.GetComponent<CanvasGroup>().alpha, 0.001f, "Selected card inner text must restore.");
        Assert.AreEqual(1f, card0.IconImage.GetComponent<CanvasGroup>().alpha, 0.001f, "Selected card inner icon must restore.");
        Assert.IsTrue(card0.BannerButton.interactable);

        // 4. Re-open and close externally (simulating CTA navigation / external popup close) -> cleanly restores everything
        card0.BannerButton.onClick.Invoke();
        Assert.AreEqual(EventCardHeroTransition.TransitionState.Expanded, eventPanel.HeroTransition.State);
        uiMgr.ClosePanelIfOpen(UIPanelType.EventDetail);
        Assert.IsFalse(detailGo.activeSelf);
        Assert.AreEqual(EventCardHeroTransition.TransitionState.Idle, eventPanel.HeroTransition.State);
        Assert.AreSame(originalBgParent, card0BgRect.parent);
        Assert.AreEqual(1f, panelTitle.GetComponent<CanvasGroup>().alpha, 0.001f);
        Assert.AreEqual(1f, card1.GetComponent<CanvasGroup>().alpha, 0.001f);
        Assert.AreEqual(1f, card0.TitleText.GetComponent<CanvasGroup>().alpha, 0.001f);

        // 5. Verify full animated DOTween sequence stages in EditMode via ForceAnimatedInEditModeForTesting
        EventCardHeroTransition.ForceAnimatedInEditModeForTesting = true;
        try
        {
            card0.BannerButton.onClick.Invoke();
            Assert.AreEqual(EventCardHeroTransition.TransitionState.Expanding, eventPanel.HeroTransition.State);
            Assert.IsFalse(detailGo.activeSelf, "Detail popup waits until Background finishes expanding.");

            // Complete expand sequence -> transitions to Expanded and triggers PlayContentRevealAnimation
            DG.Tweening.DOTween.CompleteAll(true);

            Assert.AreEqual(EventCardHeroTransition.TransitionState.Expanded, eventPanel.HeroTransition.State);
            Assert.IsTrue(detailGo.activeSelf);
            CanvasGroup titleCg = detailTitle.GetComponent<CanvasGroup>();
            CanvasGroup heroCg = heroImg.GetComponent<CanvasGroup>();
            Assert.IsNotNull(titleCg);
            Assert.IsNotNull(heroCg);
            Assert.AreEqual(0f, titleCg.alpha, 0.001f, "Staggered reveal should start detail elements hidden.");
            Assert.AreEqual(0f, heroCg.alpha, 0.001f, "Staggered reveal should start detail hero banner hidden.");

            // Complete staggered reveal sequence -> detail elements settle at alpha == 1
            DG.Tweening.DOTween.CompleteAll(true);

            Assert.AreEqual(1f, titleCg.alpha, 0.001f);
            Assert.AreEqual(1f, heroCg.alpha, 0.001f);

            exitBtn.onClick.Invoke();
            Assert.AreEqual(EventCardHeroTransition.TransitionState.Collapsing, eventPanel.HeroTransition.State);
            Assert.IsTrue(detailGo.activeSelf, "Detail popup plays hide animation before closing.");

            // Complete detail content hide -> closes popup and starts card collapse + EventPanelUI restore
            DG.Tweening.DOTween.CompleteAll(true);
            Assert.IsFalse(detailGo.activeSelf);

            // Complete card collapse + EventPanelUI restore -> settles back to Idle
            DG.Tweening.DOTween.CompleteAll(true);

            Assert.AreEqual(EventCardHeroTransition.TransitionState.Idle, eventPanel.HeroTransition.State);
            Assert.IsFalse(detailGo.activeSelf);
            Assert.AreSame(originalBgParent, card0BgRect.parent);
            Assert.AreEqual(1f, panelTitle.GetComponent<CanvasGroup>().alpha, 0.001f);
            Assert.AreEqual(1f, card1.GetComponent<CanvasGroup>().alpha, 0.001f);
            Assert.AreEqual(1f, card0.TitleText.GetComponent<CanvasGroup>().alpha, 0.001f);
        }
        finally
        {
            EventCardHeroTransition.ForceAnimatedInEditModeForTesting = false;
            DG.Tweening.DOTween.KillAll();
        }
    }

    private sealed class TestEventPlayGamesBackend : IPlayGamesBackend
    {
        public bool IsSupported => true;
        public bool IsAuthenticated { get; private set; }
        public string UserId => "event_test_player";
        public string DisplayName => "EventTestPlayer";
        public string LastReportedLeaderboardId { get; private set; }
        public long LastReportedScore { get; private set; }
        public int ShowLeaderboardCallCount { get; private set; }
        public string LastShownLeaderboardId { get; private set; }
        public string LastLoadedLeaderboardId { get; private set; }
        public readonly List<PlayGamesLeaderboardEntry> MockLeaderboardEntries = new List<PlayGamesLeaderboardEntry>();

        public void Initialize() { }

        public Task<bool> AuthenticateAsync(bool interactive)
        {
            IsAuthenticated = true;
            return Task.FromResult(true);
        }

        public Task<string> ReadSavedGameJsonAsync(string slotName) => Task.FromResult(string.Empty);
        public Task<bool> WriteSavedGameJsonAsync(string slotName, string json) => Task.FromResult(true);
        public Task<bool> UnlockAchievementAsync(string gpgsId) => Task.FromResult(true);

        public Task<bool> ReportScoreAsync(string gpgsLeaderboardId, long score)
        {
            LastReportedLeaderboardId = gpgsLeaderboardId;
            LastReportedScore = score;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<PlayGamesLeaderboardEntry>> LoadLeaderboardEntriesAsync(string gpgsLeaderboardId, int maxCount = 20)
        {
            LastLoadedLeaderboardId = gpgsLeaderboardId;
            return Task.FromResult<IReadOnlyList<PlayGamesLeaderboardEntry>>(MockLeaderboardEntries.ToArray());
        }

        public void ShowAchievementsUI() { }

        public void ShowLeaderboardsUI(string gpgsLeaderboardId = null)
        {
            ShowLeaderboardCallCount++;
            LastShownLeaderboardId = gpgsLeaderboardId;
        }
    }

    private EventLeaderboardRowWidget CreateLeaderboardRowPrefab(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        go.SetActive(false);

        TMP_Text rankText = CreateTestText("RankText", go.transform);
        GameObject iconGo = CreateTestGameObject("Icon", go.transform);
        iconGo.AddComponent<RectTransform>();
        Image iconImg = iconGo.AddComponent<Image>();
        TMP_Text playerNameText = CreateTestText("NameText", go.transform);
        TMP_Text playerScoreText = CreateTestText("ScoreText", go.transform);

        EventLeaderboardRowWidget row = go.AddComponent<EventLeaderboardRowWidget>();
        SetPrivateField(row, "rankText", rankText);
        SetPrivateField(row, "iconImage", iconImg);
        SetPrivateField(row, "nameText", playerNameText);
        SetPrivateField(row, "scoreText", playerScoreText);
        return row;
    }

    private LevelData CreateSyntheticEventStage(string levelId, string displayName)
    {
        GameObject layoutGo = CreateTestGameObject($"LayoutPrefab_{levelId}");
        layoutGo.AddComponent<LevelRoot>();

        LevelData lvl = TrackAsset(ScriptableObject.CreateInstance<LevelData>());
        lvl.levelId = levelId;
        lvl.displayName = displayName;
        lvl.layoutPrefab = layoutGo;
        lvl.primaryObjective = new ObjectiveDefinition
        {
            objectiveType = ObjectiveType.ReachExit,
            requiredCount = 0,
            description = "Reach Exit"
        };
        return lvl;
    }

    private Sprite CreateDummySprite()
    {
        Sprite sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        TrackAsset(sprite);
        return sprite;
    }

    private MissionMilestoneWidget CreateMilestoneWidget(string name, Transform parent, out Button button)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.SetActive(false);
        go.AddComponent<RectTransform>();
        Image img = go.AddComponent<Image>();
        button = go.AddComponent<Button>();
        button.targetGraphic = img;
        TMP_Text thresholdText = CreateTestText("Threshold", go.transform);

        MissionMilestoneWidget widget = go.AddComponent<MissionMilestoneWidget>();
        SetPrivateField(widget, "button", button);
        SetPrivateField(widget, "milestoneIconImage", img);
        SetPrivateField(widget, "thresholdText", thresholdText);
        InvokeLifecycleIfPresent(widget, "Awake");
        go.SetActive(true);
        return widget;
    }

    private AchievementRowWidget CreateAchievementRowPrefab(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        var rect = go.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(800f, 180f);
        go.SetActive(false);

        TMP_Text title = CreateTestText("Title", go.transform);
        TMP_Text desc = CreateTestText("Description", go.transform);
        TMP_Text progText = CreateTestText("ProgressText", go.transform);
        TMP_Text rewText = CreateTestText("RewardText", go.transform);
        Slider slider = CreateTestSlider("Slider", go.transform);
        Button claimBtn = CreateTestButton("ClaimBtn", go.transform);
        TMP_Text claimLabel = CreateTestText("ClaimLabel", claimBtn.transform);
        claimLabel.text = "CLAIM";

        GameObject tickGo = CreateTestGameObject("Tick", go.transform);
        tickGo.AddComponent<RectTransform>();
        Image tickImg = tickGo.AddComponent<Image>();

        AchievementRowWidget row = go.AddComponent<AchievementRowWidget>();
        SetPrivateField(row, "titleText", title);
        SetPrivateField(row, "descriptionText", desc);
        SetPrivateField(row, "progressSlider", slider);
        SetPrivateField(row, "progressText", progText);
        SetPrivateField(row, "rewardText", rewText);
        SetPrivateField(row, "claimButton", claimBtn);
        SetPrivateField(row, "claimButtonLabel", claimLabel);
        SetPrivateField(row, "claimedTickImage", tickImg);
        return row;
    }

    [Test]
    public void UISpriteLoopAnimator_AutoPlaysAndLoopsSevenFramesCleanly()
    {
        var tex = new Texture2D(4, 4);
        var frames = new List<Sprite>(7);
        try
        {
            for (int i = 0; i < 7; i++)
                frames.Add(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

            GameObject go = CreateTestGameObject("LoopBanner");
            go.SetActive(false);
            go.AddComponent<RectTransform>();
            Image img = go.AddComponent<Image>();
            UISpriteLoopAnimator animator = go.AddComponent<UISpriteLoopAnimator>();
            SetPrivateField(animator, "frames", new List<Sprite>(frames));
            SetPrivateField(animator, "framesPerSecond", 8f);

            go.SetActive(true);
            InvokeLifecycleIfPresent(animator, "Awake");
            InvokeLifecycleIfPresent(animator, "OnEnable");
            Assert.IsTrue(animator.IsPlaying);
            Assert.AreEqual(0, animator.CurrentFrameIndex);
            Assert.AreSame(frames[0], img.sprite);

            for (int expected = 1; expected <= 7; expected++)
            {
                animator.Advance(0.125f);
                int wrapped = expected % 7;
                Assert.AreEqual(wrapped, animator.CurrentFrameIndex);
                Assert.AreSame(frames[wrapped], img.sprite);
            }

            // Re-binding the exact same sequence must not stutter/reset frame index
            animator.Advance(0.125f);
            Assert.AreEqual(1, animator.CurrentFrameIndex);
            animator.SetFrames(frames, 8f);
            Assert.AreEqual(1, animator.CurrentFrameIndex);

            // Disabling pauses; re-enabling resets cleanly to frame 0
            go.SetActive(false);
            InvokeLifecycleIfPresent(animator, "OnDisable");
            Assert.IsFalse(animator.IsPlaying);
            go.SetActive(true);
            InvokeLifecycleIfPresent(animator, "OnEnable");
            Assert.IsTrue(animator.IsPlaying);
            Assert.AreEqual(0, animator.CurrentFrameIndex);
        }
        finally
        {
            for (int i = 0; i < frames.Count; i++)
            {
                if (frames[i] != null) UnityEngine.Object.DestroyImmediate(frames[i]);
            }
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    [Test]
    public void UISpriteLoopAnimator_ReusesExistingUnityAnimator_SuspendsOnRuntimeFrames_AndResumesOnClearFrames()
    {
        var tex = new Texture2D(4, 4);
        var frames3 = new List<Sprite>(3);
        Sprite staticSprite = null;
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Animation/UI/CutsceneBlackBackground.controller");
        bool createdTempController = false;
        try
        {
            if (controller == null)
            {
                var tempCtrl = new UnityEditor.Animations.AnimatorController();
                tempCtrl.AddLayer("Base Layer");
                controller = tempCtrl;
                createdTempController = true;
            }

            for (int i = 0; i < 3; i++)
                frames3.Add(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));
            staticSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

            GameObject go = CreateTestGameObject("ReuseUnityAnimatorTest");
            go.SetActive(false);
            go.AddComponent<RectTransform>();
            Image img = go.AddComponent<Image>();
            Animator unityAnim = go.AddComponent<Animator>();
            unityAnim.runtimeAnimatorController = controller;
            UISpriteLoopAnimator loop = go.AddComponent<UISpriteLoopAnimator>();
            SetPrivateField(loop, "useUnscaledTime", true);

            go.SetActive(true);
            InvokeLifecycleIfPresent(loop, "Awake");
            InvokeLifecycleIfPresent(loop, "OnEnable");

            Assert.IsTrue(loop.HasValidAnimator);
            Assert.IsTrue(loop.IsUsingAnimator);
            Assert.IsTrue(loop.IsPlaying);
            Assert.IsTrue(unityAnim.enabled);
            Assert.AreEqual(AnimatorUpdateMode.UnscaledTime, unityAnim.updateMode);
            Assert.Greater(unityAnim.speed, 0f);

            loop.Stop();
            Assert.IsFalse(loop.IsPlaying);
            Assert.AreEqual(0f, unityAnim.speed, 0.0001f);

            loop.Play(resetFrame: true);
            Assert.IsTrue(loop.IsPlaying);
            Assert.Greater(unityAnim.speed, 0f);

            // Runtime 2+ frames suspend the existing Animator and play sprite-frame loop
            UISpriteLoopAnimator.Bind(img, frames3, null, fps: 10f);
            Assert.IsFalse(loop.IsUsingAnimator);
            Assert.IsFalse(unityAnim.enabled);
            Assert.IsTrue(loop.IsPlaying);
            Assert.AreSame(frames3[0], img.sprite);
            loop.Advance(0.1f);
            Assert.AreSame(frames3[1], img.sprite);

            // Static fallback keeps the existing Animator suspended
            UISpriteLoopAnimator.Bind(img, null, staticSprite, fps: 10f);
            Assert.IsFalse(loop.IsUsingAnimator);
            Assert.IsFalse(unityAnim.enabled);
            Assert.AreSame(staticSprite, img.sprite);

            // ClearFrames resumes the original Animator cleanly
            loop.ClearFrames();
            Assert.IsTrue(loop.IsUsingAnimator);
            Assert.IsTrue(unityAnim.enabled);
            Assert.IsTrue(loop.IsPlaying);
        }
        finally
        {
            for (int i = 0; i < frames3.Count; i++)
            {
                if (frames3[i] != null) UnityEngine.Object.DestroyImmediate(frames3[i]);
            }
            if (staticSprite != null) UnityEngine.Object.DestroyImmediate(staticSprite);
            if (createdTempController && controller != null) UnityEngine.Object.DestroyImmediate(controller);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    [Test]
    public void EventBannerCardAndDetailPopup_BindAnimatedFrames_AndFallbackToStaticSprite()
    {
        var tex = new Texture2D(4, 4);
        var bgFrames = new List<Sprite>(3);
        var iconFrames = new List<Sprite>(3);
        var defaultBgFrames = new List<Sprite>(2);
        Sprite staticBg = null;
        Sprite defaultIconSprite = null;
        GameEventDefinition animatedDef = null;
        GameEventDefinition staticDef = null;
        GameEventDefinition emptyVisualDef = null;
        GameEventDefinition iconOnlyDef = null;
        try
        {
            for (int i = 0; i < 3; i++)
            {
                bgFrames.Add(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));
                iconFrames.Add(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));
            }
            for (int i = 0; i < 2; i++)
                defaultBgFrames.Add(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));
            staticBg = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            defaultIconSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

            animatedDef = ScriptableObject.CreateInstance<GameEventDefinition>();
            SetPrivateField(animatedDef, "eventId", "test_animated_banner");
            SetPrivateField(animatedDef, "title", "ANIMATED EVENT");
            SetPrivateField(animatedDef, "bannerBackgroundFrames", new List<Sprite>(bgFrames));
            SetPrivateField(animatedDef, "bannerIconFrames", new List<Sprite>(iconFrames));
            SetPrivateField(animatedDef, "bannerAnimationFps", 10f);

            staticDef = ScriptableObject.CreateInstance<GameEventDefinition>();
            SetPrivateField(staticDef, "eventId", "test_static_banner");
            SetPrivateField(staticDef, "title", "STATIC EVENT");
            SetPrivateField(staticDef, "bannerBackgroundSprite", staticBg);

            emptyVisualDef = ScriptableObject.CreateInstance<GameEventDefinition>();
            SetPrivateField(emptyVisualDef, "eventId", "test_empty_visual_banner");
            SetPrivateField(emptyVisualDef, "title", "EMPTY VISUAL EVENT");

            iconOnlyDef = ScriptableObject.CreateInstance<GameEventDefinition>();
            SetPrivateField(iconOnlyDef, "eventId", "test_icon_only_banner");
            SetPrivateField(iconOnlyDef, "title", "ICON ONLY EVENT");
            SetPrivateField(iconOnlyDef, "bannerIconSprite", iconFrames[0]);

            EventBannerCardWidget card = CreateBannerTemplate("AnimatedEventCard", null);
            card.IconImage.rectTransform.sizeDelta = new Vector2(12f, 34f);
            card.gameObject.SetActive(true);
            card.Setup(animatedDef, null);

            UISpriteLoopAnimator bgAnim = card.BackgroundImage.GetComponent<UISpriteLoopAnimator>();
            UISpriteLoopAnimator iconAnim = card.IconImage.GetComponent<UISpriteLoopAnimator>();
            Assert.IsNotNull(bgAnim, "BackgroundImage should auto-bind UISpriteLoopAnimator when 2+ frames exist.");
            Assert.IsNotNull(iconAnim, "IconImage should auto-bind UISpriteLoopAnimator when 2+ frames exist.");
            Assert.IsTrue(bgAnim.IsPlaying);
            Assert.IsTrue(iconAnim.IsPlaying);
            Assert.IsTrue(iconAnim.SetNativeSizeOnApply, "Banner icon should default to native size.");
            Assert.AreEqual(new Vector2(4f, 4f), card.IconImage.rectTransform.sizeDelta,
                "Banner icon should automatically resize to native sprite dimensions.");
            Assert.AreSame(bgFrames[0], card.BackgroundImage.sprite);
            Assert.AreSame(iconFrames[0], card.IconImage.sprite);

            bgAnim.Advance(0.1f);
            iconAnim.Advance(0.2f);
            Assert.AreSame(bgFrames[1], card.BackgroundImage.sprite);
            Assert.AreSame(iconFrames[2], card.IconImage.sprite);

            // Detail banner falls back cleanly to BannerBackgroundFrames when DetailBannerFrames is empty
            Assert.AreEqual(3, animatedDef.DetailBannerFrames.Count);
            Assert.AreSame(bgFrames[0], animatedDef.DetailBannerSprite);
            // Icon-only events must NOT leak their icon sprite into DetailBannerSprite (background)
            Assert.IsNull(iconOnlyDef.DetailBannerSprite, "DetailBannerSprite must not fall back to BannerIconSprite.");

            // Switching the same card to a static-only event stops the loop cleanly and applies static fallback
            card.Setup(staticDef, null);
            Assert.IsFalse(bgAnim.IsPlaying);
            Assert.AreSame(staticBg, card.BackgroundImage.sprite);

            // EventDetailPopupUI sync: auto-resolves MaskBackground/Background (never Mask Image itself),
            // binds both animated background + icon, and restores default scene animation when event has no custom art.
            GameObject popupGo = CreateTestGameObject("DetailPopupBannerSyncTest");
            popupGo.SetActive(false);
            popupGo.AddComponent<RectTransform>();
            EventDetailPopupUI popup = popupGo.AddComponent<EventDetailPopupUI>();

            GameObject maskBgGo = CreateTestGameObject("MaskBackground", popupGo.transform);
            RectTransform maskBgRect = maskBgGo.AddComponent<RectTransform>();
            Image maskImg = maskBgGo.AddComponent<Image>();
            maskBgGo.AddComponent<Mask>();

            GameObject nestedBgGo = CreateTestGameObject("Background", maskBgGo.transform);
            nestedBgGo.AddComponent<RectTransform>();
            Image nestedBgImg = nestedBgGo.AddComponent<Image>();
            nestedBgImg.sprite = defaultBgFrames[0];
            UISpriteLoopAnimator defaultBgLoop = nestedBgGo.AddComponent<UISpriteLoopAnimator>();
            SetPrivateField(defaultBgLoop, "frames", new List<Sprite>(defaultBgFrames));
            SetPrivateField(defaultBgLoop, "framesPerSecond", 6f);

            GameObject iconGo = CreateTestGameObject("HeroBanner", popupGo.transform);
            RectTransform iconRect = iconGo.AddComponent<RectTransform>();
            iconRect.sizeDelta = new Vector2(12f, 34f);
            Image detailIconImg = iconGo.AddComponent<Image>();
            detailIconImg.sprite = defaultIconSprite;

            SetPrivateField(popup, "backdropLayer", maskBgRect);
            SetPrivateField(popup, "eventBannerIconImage", detailIconImg);

            Assert.AreSame(nestedBgImg, popup.EventBannerBackgroundImage,
                "EventDetailPopupUI should resolve MaskBackground/Background rather than the Mask stencil Image.");
            Assert.AreNotSame(maskImg, popup.EventBannerBackgroundImage);

            InvokeLifecycleIfPresent(popup, "Awake");
            popupGo.SetActive(true);
            popup.BindEvent(animatedDef);

            Assert.IsTrue(defaultBgLoop.IsPlaying);
            Assert.AreEqual(3, defaultBgLoop.FrameCount);
            Assert.AreEqual(10f, defaultBgLoop.FramesPerSecond, 0.001f);
            Assert.AreSame(bgFrames[0], nestedBgImg.sprite);
            defaultBgLoop.Advance(0.1f);
            Assert.AreSame(bgFrames[1], nestedBgImg.sprite);

            UISpriteLoopAnimator detailIconLoop = detailIconImg.GetComponent<UISpriteLoopAnimator>();
            Assert.IsNotNull(detailIconLoop, "eventBannerIconImage should auto-bind UISpriteLoopAnimator.");
            Assert.IsTrue(detailIconLoop.IsPlaying);
            Assert.IsTrue(detailIconLoop.SetNativeSizeOnApply);
            Assert.AreEqual(new Vector2(4f, 4f), iconRect.sizeDelta);
            Assert.AreSame(iconFrames[0], detailIconImg.sprite);
            detailIconLoop.Advance(0.2f);
            Assert.AreSame(iconFrames[2], detailIconImg.sprite);

            // Switch to static background only -> background updates to staticBg, icon restores default
            popup.BindEvent(staticDef);
            Assert.IsFalse(defaultBgLoop.IsPlaying);
            Assert.AreSame(staticBg, nestedBgImg.sprite);
            Assert.IsFalse(detailIconLoop.IsPlaying);
            Assert.AreSame(defaultIconSprite, detailIconImg.sprite);
            Assert.AreEqual(new Vector2(12f, 34f), iconRect.sizeDelta);

            // Switch to empty-visual event -> restores default 2-frame Terminal Back loop at 6 FPS
            popup.BindEvent(emptyVisualDef);
            Assert.IsTrue(defaultBgLoop.IsPlaying);
            Assert.AreEqual(2, defaultBgLoop.FrameCount);
            Assert.AreEqual(6f, defaultBgLoop.FramesPerSecond, 0.001f);
            Assert.AreSame(defaultBgFrames[0], nestedBgImg.sprite);
            defaultBgLoop.Advance(0.17f);
            Assert.AreSame(defaultBgFrames[1], nestedBgImg.sprite);
        }
        finally
        {
            if (animatedDef != null) UnityEngine.Object.DestroyImmediate(animatedDef);
            if (staticDef != null) UnityEngine.Object.DestroyImmediate(staticDef);
            if (emptyVisualDef != null) UnityEngine.Object.DestroyImmediate(emptyVisualDef);
            if (iconOnlyDef != null) UnityEngine.Object.DestroyImmediate(iconOnlyDef);
            if (staticBg != null) UnityEngine.Object.DestroyImmediate(staticBg);
            if (defaultIconSprite != null) UnityEngine.Object.DestroyImmediate(defaultIconSprite);
            for (int i = 0; i < bgFrames.Count; i++)
                if (bgFrames[i] != null) UnityEngine.Object.DestroyImmediate(bgFrames[i]);
            for (int i = 0; i < iconFrames.Count; i++)
                if (iconFrames[i] != null) UnityEngine.Object.DestroyImmediate(iconFrames[i]);
            for (int i = 0; i < defaultBgFrames.Count; i++)
                if (defaultBgFrames[i] != null) UnityEngine.Object.DestroyImmediate(defaultBgFrames[i]);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    [Test]
    public void EventCardHeroTransition_PrefersHeroTransitionFrameImageOverBackground()
    {
        GameObject rootCanvasGo = CreateTestGameObject("HeroFrameCanvas");
        RectTransform rootRect = rootCanvasGo.AddComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(1080f, 1920f);
        rootCanvasGo.AddComponent<Canvas>();

        GameObject panelGo = CreateTestGameObject("EventPanel", rootRect);
        panelGo.AddComponent<RectTransform>();
        EventPanelUI panel = panelGo.AddComponent<EventPanelUI>();

        GameObject popupGo = CreateTestGameObject("EventDetailPopup", rootRect);
        RectTransform popupRect = popupGo.AddComponent<RectTransform>();
        popupRect.sizeDelta = new Vector2(1080f, 1920f);
        EventDetailPopupUI popup = popupGo.AddComponent<EventDetailPopupUI>();
        popupGo.SetActive(false);

        GameObject cardGo = CreateTestGameObject("EventRow", panelGo.transform);
        RectTransform cardRect = cardGo.AddComponent<RectTransform>();
        cardRect.sizeDelta = new Vector2(1080f, 400f);

        GameObject bgMaskGo = CreateTestGameObject("BackgroundMask", cardGo.transform);
        RectTransform bgMaskRect = bgMaskGo.AddComponent<RectTransform>();
        GameObject bgGo = CreateTestGameObject("Background", bgMaskGo.transform);
        bgGo.AddComponent<RectTransform>();
        Image bgImg = bgGo.AddComponent<Image>();

        GameObject frameGo = CreateTestGameObject("FrameBackground", cardGo.transform);
        RectTransform frameRect = frameGo.AddComponent<RectTransform>();
        Image frameImg = frameGo.AddComponent<Image>();

        EventBannerCardWidget card = cardGo.AddComponent<EventBannerCardWidget>();
        SetPrivateField(card, "backgroundImage", bgImg);
        SetPrivateField(card, "heroTransitionFrameImage", frameImg);

        var nonHeroChildren = new List<RectTransform>();
        card.CollectNonBackgroundVisualChildren(nonHeroChildren);
        Assert.Contains(bgMaskRect, nonHeroChildren, "BackgroundMask should fade with card content when FrameBackground expands.");
        Assert.IsFalse(nonHeroChildren.Contains(frameRect), "FrameBackground should be excluded because it is the expanding hero element.");

        var transition = new EventCardHeroTransition();
        bool completed = false;
        transition.BeginExpand(
            panel,
            panelGo.transform,
            new[] { card },
            card,
            popup,
            EventCardHeroTransition.Settings.Default,
            () => completed = true);

        Assert.IsTrue(completed);
        Assert.AreSame(frameRect, transition.ActiveMovingRect, "Hero transition should expand FrameBackground instead of Background.");
        Assert.AreSame(bgMaskRect, bgImg.transform.parent, "Background should stay inside BackgroundMask.");

        transition.ForceResetImmediate();
        Assert.AreSame(cardRect, frameRect.parent, "FrameBackground should restore cleanly under EventRow.");
    }

    // ─────────────────────────────────────────────────────────────
    //  Local Test UI Builders
    // ─────────────────────────────────────────────────────────────

    private EventBannerCardWidget CreateBannerTemplate(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        go.SetActive(false);
        Image bg = go.AddComponent<Image>();
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;

        GameObject iconGo = CreateTestGameObject("Icon", go.transform);
        iconGo.AddComponent<RectTransform>();
        Image icon = iconGo.AddComponent<Image>();

        TMP_Text title = CreateTestText("TitleText", go.transform);
        TMP_Text date = CreateTestText("Date", go.transform);
        TMP_Text rewardNumber = CreateTestText("RewardNumber", go.transform);

        GameObject rewardIconGo = CreateTestGameObject("RewardIcon", go.transform);
        rewardIconGo.AddComponent<RectTransform>();
        Image rewardIcon = rewardIconGo.AddComponent<Image>();

        EventBannerCardWidget widget = go.AddComponent<EventBannerCardWidget>();
        SetPrivateField(widget, "backgroundImage", bg);
        SetPrivateField(widget, "iconImage", icon);
        SetPrivateField(widget, "titleText", title);
        SetPrivateField(widget, "dateText", date);
        SetPrivateField(widget, "rewardNumberText", rewardNumber);
        SetPrivateField(widget, "rewardIconImage", rewardIcon);
        SetPrivateField(widget, "bannerButton", btn);
        return widget;
    }

    private MissionRowWidget CreateRowPrefab(string name, Transform parent, out Button claimBtn)
    {
        GameObject go = CreateTestGameObject(name, parent);
        var rect = go.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(800f, 180f);
        go.SetActive(false);

        TMP_Text title = CreateTestText("Title", go.transform);
        TMP_Text progText = CreateTestText("ProgressText", go.transform);
        TMP_Text rewText = CreateTestText("RewardText", go.transform);
        Slider slider = CreateTestSlider("Slider", go.transform);
        claimBtn = CreateTestButton("ClaimBtn", go.transform);
        TMP_Text claimLabel = CreateTestText("ClaimLabel", claimBtn.transform);
        claimLabel.text = "CLAIM";

        GameObject tickGo = CreateTestGameObject("Tick", go.transform);
        tickGo.AddComponent<RectTransform>();
        Image tickImg = tickGo.AddComponent<Image>();

        MissionRowWidget row = go.AddComponent<MissionRowWidget>();
        SetPrivateField(row, "titleText", title);
        SetPrivateField(row, "progressSlider", slider);
        SetPrivateField(row, "progressText", progText);
        SetPrivateField(row, "rewardText", rewText);
        SetPrivateField(row, "claimButton", claimBtn);
        SetPrivateField(row, "claimButtonLabel", claimLabel);
        SetPrivateField(row, "claimedTickImage", tickImg);
        return row;
    }

    private GameObject CreateTestGameObject(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);
        return go;
    }

    private Button CreateTestButton(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        Image img = go.AddComponent<Image>();
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        return btn;
    }

    private TMP_Text CreateTestText(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        return go.AddComponent<TextMeshProUGUI>();
    }

    private Slider CreateTestSlider(string name, Transform parent)
    {
        GameObject go = CreateTestGameObject(name, parent);
        go.AddComponent<RectTransform>();
        return go.AddComponent<Slider>();
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static T GetPrivateField<T>(object target, string fieldName) where T : class
    {
        FieldInfo field = target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        return field.GetValue(target) as T;
    }
}
