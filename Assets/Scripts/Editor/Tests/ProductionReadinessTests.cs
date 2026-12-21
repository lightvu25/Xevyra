using System.Collections.Generic;
using System.IO;
using System.Reflection;
using GoogleMobileAds.Samples;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

public class ProductionReadinessTests : EconomyTestHarnessBase
{
    private readonly List<Object> createdObjects = new List<Object>();

    [TearDown]
    public override void BaseTearDown()
    {
        BuildDistribution.OverrideIsItchApkForTesting = null;
        SettingUI.OpenUrlActionForTesting = null;
        SettingUI.PrivacyOptionsRequiredOverrideForTesting = null;

        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
                Object.DestroyImmediate(createdObjects[i]);
        }
        createdObjects.Clear();

        base.BaseTearDown();
    }

    [Test]
    public void SafeAreaFitter_AppliesNormalizedAnchors_AndRespectsEdgeToggles()
    {
        var canvasGo = Track(new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)));
        var safeGo = Track(new GameObject("SafeContainer", typeof(RectTransform), typeof(SafeAreaFitter)));
        safeGo.transform.SetParent(canvasGo.transform, false);

        var rect = safeGo.GetComponent<RectTransform>();
        var fitter = safeGo.GetComponent<SafeAreaFitter>();

        // 1080x2400 screen with 120px top camera cutout and 60px bottom gesture bar
        var safeRect = new Rect(0f, 60f, 1080f, 2220f);
        var screenSize = new Vector2Int(1080, 2400);

        fitter.ApplySafeArea(safeRect, screenSize);

        Assert.AreEqual(0f, rect.anchorMin.x, 1e-4f);
        Assert.AreEqual(60f / 2400f, rect.anchorMin.y, 1e-4f);
        Assert.AreEqual(1f, rect.anchorMax.x, 1e-4f);
        Assert.AreEqual(2280f / 2400f, rect.anchorMax.y, 1e-4f);

        // Disable bottom edge: bottom stretches to 0 while top stays inset
        fitter.ConfigureEdges(left: true, right: true, top: true, bottom: false);
        fitter.ApplySafeArea(safeRect, screenSize);

        Assert.AreEqual(0f, rect.anchorMin.y, 1e-4f);
        Assert.AreEqual(2280f / 2400f, rect.anchorMax.y, 1e-4f);
    }

    [Test]
    public void BuildDistribution_ItchApkMode_BlocksAdsIapPlayGames_AndHidesRealMoneyShopItems()
    {
        BuildDistribution.OverrideIsItchApkForTesting = true;

        Assert.IsTrue(BuildDistribution.IsItchApk);
        Assert.IsFalse(BuildDistribution.AdsEnabled);
        Assert.IsFalse(BuildDistribution.IapEnabled);
        Assert.IsFalse(BuildDistribution.PlayGamesEnabled);

        Assert.IsFalse(AdPolicyCoordinator.CanWatchRewardedAd(RewardedAdPlacement.ResultScreenBonus, out string rewardedBlock));
        Assert.AreEqual("DistributionAdsDisabled", rewardedBlock);

        Assert.IsFalse(AdPolicyCoordinator.CanShowInterstitialAtResultExit(out string interstitialBlock));
        Assert.AreEqual("DistributionAdsDisabled", interstitialBlock);

        // PlayGamesService reports unsupported in itch APK mode
        var pgGo = Track(new GameObject("PlayGamesServiceTest"));
        var pg = pgGo.AddComponent<PlayGamesService>();
        Assert.IsFalse(pg.IsSupported);

        // IAPManager blocks purchases & restore in itch APK mode
        var iapGo = Track(new GameObject("IAPManagerTest"));
        var iap = iapGo.AddComponent<IAPManager>();
        var mockIap = iapGo.AddComponent<MockIAPService>();
        iap.SetIAPService(mockIap);

        bool purchaseSucceeded = true;
        iap.Purchase("remove_ads", ok => purchaseSucceeded = ok);
        Assert.IsFalse(purchaseSucceeded);

        bool restoreSucceeded = true;
        int restoredCount = -1;
        iap.RestorePurchases((ok, count) =>
        {
            restoreSucceeded = ok;
            restoredCount = count;
        });
        Assert.IsFalse(restoreSucceeded);
        Assert.AreEqual(0, restoredCount);

        // ShopUI hides RealMoney items while keeping Coin items
        var shopDb = Track(ScriptableObject.CreateInstance<ShopDatabase>());
        var realMoneyItem = CreateShopItem("iap_gem_1", ShopCostType.RealMoney, ShopTabCategory.Currency, "gem_pack_tier_1");
        var coinItem = CreateShopItem("coin_item_1", ShopCostType.Coins, ShopTabCategory.Currency, string.Empty);
        SetPrivateField(shopDb, "items", new List<ShopItemDefinition> { realMoneyItem, coinItem });

        var cardPrefab = CreateShopCardPrefab();
        var shopGo = Track(new GameObject("ShopUI", typeof(RectTransform), typeof(ShopUI)));
        var containerGo = Track(new GameObject("ItemsContainer", typeof(RectTransform)));
        containerGo.transform.SetParent(shopGo.transform, false);

        var shopUI = shopGo.GetComponent<ShopUI>();
        SetPrivateField(shopUI, "shopDatabase", shopDb);
        SetPrivateField(shopUI, "itemsContainer", containerGo.transform);
        SetPrivateField(shopUI, "itemCardPrefab", cardPrefab);

        shopUI.SelectCategory(ShopTabCategory.Currency);
        Assert.AreEqual(1, shopUI.SpawnedWidgets.Count, "RealMoney item must be hidden in ITCH_APK_BUILD mode.");
        Assert.AreEqual("coin_item_1", shopUI.SpawnedWidgets[0].Item.ItemId);

        // Switch back to Google Play mode -> both items display
        BuildDistribution.OverrideIsItchApkForTesting = false;
        shopUI.SelectCategory(ShopTabCategory.Currency);
        Assert.AreEqual(2, shopUI.SpawnedWidgets.Count, "RealMoney items must appear in Google Play mode.");
    }

    [Test]
    public void ShopUI_ItchApkMode_HidesEmptyCurrencyTab_AndDefaultsToFirstAvailableTab()
    {
        var shopDb = Track(ScriptableObject.CreateInstance<ShopDatabase>());
        var iapOnlyCurrency = CreateShopItem("iap_gem_only", ShopCostType.RealMoney, ShopTabCategory.Currency, "gem_pack_tier_1");
        var coinCosmetic = CreateShopItem("skin_cobalt", ShopCostType.Coins, ShopTabCategory.Cosmetic, string.Empty);
        SetPrivateField(shopDb, "items", new List<ShopItemDefinition> { iapOnlyCurrency, coinCosmetic });

        var cardPrefab = CreateShopCardPrefab();
        var shopGo = Track(new GameObject("ShopUI_ItchTabs", typeof(RectTransform), typeof(ShopUI)));
        var containerGo = Track(new GameObject("ItemsContainer", typeof(RectTransform)));
        containerGo.transform.SetParent(shopGo.transform, false);

        var currencyBtn = CreateButton("CurrencyTabBtn", shopGo.transform);
        var cosmeticBtn = CreateButton("CosmeticTabBtn", shopGo.transform);

        var shopUI = shopGo.GetComponent<ShopUI>();
        SetPrivateField(shopUI, "shopDatabase", shopDb);
        SetPrivateField(shopUI, "itemsContainer", containerGo.transform);
        SetPrivateField(shopUI, "itemCardPrefab", cardPrefab);
        SetPrivateField(shopUI, "categoryTabs", new List<ShopUI.ShopCategoryTabBinding>
        {
            new ShopUI.ShopCategoryTabBinding { category = ShopTabCategory.Currency, tabButton = currencyBtn },
            new ShopUI.ShopCategoryTabBinding { category = ShopTabCategory.Cosmetic, tabButton = cosmeticBtn }
        });

        // In ITCH_APK_BUILD mode, Currency tab has 0 visible items -> auto-hide tab & open Cosmetic directly
        BuildDistribution.OverrideIsItchApkForTesting = true;
        shopUI.OpenShop();

        Assert.IsFalse(currencyBtn.gameObject.activeSelf, "Empty IAP-only Currency tab must hide in ITCH_APK_BUILD mode.");
        Assert.IsTrue(cosmeticBtn.gameObject.activeSelf, "Non-empty Cosmetic tab must stay visible in ITCH_APK_BUILD mode.");
        Assert.AreEqual(ShopTabCategory.Cosmetic, shopUI.ActiveCategory, "Opening Shop in ITCH_APK_BUILD must auto-select the first available non-empty tab.");
        Assert.AreEqual(1, shopUI.SpawnedWidgets.Count);
        Assert.AreEqual("skin_cobalt", shopUI.SpawnedWidgets[0].Item.ItemId);

        // In Google Play mode, Currency tab returns and becomes the default initial tab
        BuildDistribution.OverrideIsItchApkForTesting = false;
        shopUI.OpenShop();

        Assert.IsTrue(currencyBtn.gameObject.activeSelf, "Currency tab must stay visible in Google Play mode.");
        Assert.AreEqual(ShopTabCategory.Currency, shopUI.ActiveCategory);
        Assert.AreEqual(1, shopUI.SpawnedWidgets.Count);
        Assert.AreEqual("iap_gem_only", shopUI.SpawnedWidgets[0].Item.ItemId);
    }

    [Test]
    public void SettingUI_ComplianceControls_WorkInGooglePlayMode_AndHideStoreControlsInItchMode()
    {
        BuildDistribution.OverrideIsItchApkForTesting = false;
        SettingUI.PrivacyOptionsRequiredOverrideForTesting = true;

        var iapGo = Track(new GameObject("IAPManagerComplianceTest"));
        var iap = iapGo.AddComponent<IAPManager>();
        var mockIap = iapGo.AddComponent<MockIAPService>();
        mockIap.SeedOwnedStoreProduct("remove_ads");
        iap.SetIAPService(mockIap);

        var settingGo = Track(new GameObject("SettingUI", typeof(RectTransform), typeof(SettingUI)));
        var settingUI = settingGo.GetComponent<SettingUI>();

        var loginBtn = CreateButton("LoginBtn", settingGo.transform);
        var notifyBtn = CreateButton("NotifyBtn", settingGo.transform);
        var privacyBtn = CreateButton("PrivacyBtn", settingGo.transform);
        var adPrivacyBtn = CreateButton("AdPrivacyBtn", settingGo.transform);
        var restoreBtn = CreateButton("RestoreBtn", settingGo.transform);

        BindingFlags allInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Assert.IsNull(typeof(SettingUI).GetField("statusText", allInstance), "statusText should be removed from SettingUI.");
        Assert.IsNull(typeof(SettingUI).GetField("versionText", allInstance), "versionText should be removed from SettingUI.");

        SetPrivateField(settingUI, "loginButton", loginBtn);
        SetPrivateField(settingUI, "notifyButton", notifyBtn);
        SetPrivateField(settingUI, "privacyPolicyButton", privacyBtn);
        SetPrivateField(settingUI, "privacyPolicyUrl", "https://picom.example.com/xevyra/privacy");
        SetPrivateField(settingUI, "adPrivacyButton", adPrivacyBtn);
        SetPrivateField(settingUI, "restorePurchasesButton", restoreBtn);

        InvokePrivate(settingUI, "Awake");
        InvokePrivate(settingUI, "OnEnable");

        Assert.IsFalse(notifyBtn.gameObject.activeSelf, "Unsupported notify toggle should be hidden.");
        Assert.IsTrue(privacyBtn.gameObject.activeSelf && privacyBtn.interactable);
        Assert.IsTrue(adPrivacyBtn.gameObject.activeSelf);
        Assert.IsTrue(restoreBtn.gameObject.activeSelf && restoreBtn.interactable);
        Assert.IsTrue(loginBtn.gameObject.activeSelf);

        string openedUrl = null;
        SettingUI.OpenUrlActionForTesting = url => openedUrl = url;
        privacyBtn.onClick.Invoke();
        Assert.AreEqual("https://picom.example.com/xevyra/privacy", openedUrl);

        restoreBtn.onClick.Invoke();
        Assert.IsTrue(iap.NoAdsPurchased, "RestorePurchases button should reconcile owned remove_ads entitlement.");

        // Switch to ITCH_APK_BUILD mode -> GPGS login, Ad Privacy, and Restore Purchases hide automatically
        BuildDistribution.OverrideIsItchApkForTesting = true;
        InvokePrivate(settingUI, "RefreshAccountButtons");
        settingUI.RefreshComplianceControls();

        Assert.IsFalse(loginBtn.gameObject.activeSelf);
        Assert.IsFalse(adPrivacyBtn.gameObject.activeSelf);
        Assert.IsFalse(restoreBtn.gameObject.activeSelf);
        Assert.IsTrue(privacyBtn.gameObject.activeSelf);
    }

    [Test]
    public void Phase4_Campaign20AndEvent5Levels_PassLevelDataValidatorWithZeroErrors()
    {
        var campaignDb = AssetDatabase.LoadAssetAtPath<CampaignDatabase>("Assets/Data/Campaign/CampaignDatabase.asset");
        Assert.IsNotNull(campaignDb, "Missing CampaignDatabase.asset");
        Assert.IsNotEmpty(campaignDb.Worlds);
        Assert.AreEqual(20, campaignDb.Worlds[0].levels.Length);

        for (int i = 0; i < campaignDb.Worlds[0].levels.Length; i++)
        {
            LevelData level = campaignDb.Worlds[0].levels[i];
            Assert.IsNotNull(level, $"Campaign level index {i} is null.");
            var checks = LevelDataValidator.Validate(level);
            for (int c = 0; c < checks.Count; c++)
            {
                Assert.AreNotEqual(
                    LevelDataValidator.CheckResult.Error,
                    checks[c].Result,
                    $"Campaign Level[{i}] '{level.name}' error [{checks[c].Label}]: {checks[c].Message}");
            }
        }

        string[] eventLevelPaths =
        {
            "Assets/Data/Events/Levels/Event_GravityTower_01.asset",
            "Assets/Data/Events/Levels/Event_GravityTower_02.asset",
            "Assets/Data/Events/Levels/Event_GravityTower_03.asset",
            "Assets/Data/Events/Levels/Event_GravityTower_04.asset",
            "Assets/Data/Events/Levels/Event_GravityTower_05.asset"
        };

        for (int i = 0; i < eventLevelPaths.Length; i++)
        {
            LevelData eventLevel = AssetDatabase.LoadAssetAtPath<LevelData>(eventLevelPaths[i]);
            Assert.IsNotNull(eventLevel, $"Missing event level at {eventLevelPaths[i]}");
            var checks = LevelDataValidator.Validate(eventLevel);
            for (int c = 0; c < checks.Count; c++)
            {
                Assert.AreNotEqual(
                    LevelDataValidator.CheckResult.Error,
                    checks[c].Result,
                    $"Event Level '{eventLevelPaths[i]}' error [{checks[c].Label}]: {checks[c].Message}");
            }
        }
    }

    [Test]
    public void Phase4_MobileAssets_HavePixelArtAtlases_MonoActiveSfx_ItchDefine_AndNativeRenderPass()
    {
        var uiAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(MobileOptimizationTool.UiAtlasPath);
        var gameplayAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(MobileOptimizationTool.GameplayAtlasPath);
        Assert.IsNotNull(uiAtlas, $"Missing UI pixel-art SpriteAtlas at {MobileOptimizationTool.UiAtlasPath}");
        Assert.IsNotNull(gameplayAtlas, $"Missing Gameplay pixel-art SpriteAtlas at {MobileOptimizationTool.GameplayAtlasPath}");

        foreach (string atlasPath in new[] { MobileOptimizationTool.UiAtlasPath, MobileOptimizationTool.GameplayAtlasPath })
        {
            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            Assert.IsNotNull(importer, $"Missing SpriteAtlasImporter at {atlasPath}");
            Assert.IsTrue(importer.includeInBuild, $"{atlasPath} must have includeInBuild=true.");
            Assert.AreEqual(FilterMode.Point, importer.textureSettings.filterMode, $"{atlasPath} must preserve FilterMode.Point for crisp pixel art.");
            Assert.IsFalse(importer.packingSettings.enableRotation, $"{atlasPath} must disable rotation for pixel art.");
            Assert.IsFalse(importer.packingSettings.enableTightPacking, $"{atlasPath} must disable tight packing for pixel art.");
            Assert.AreEqual(4, importer.packingSettings.padding, $"{atlasPath} must use 4px padding.");

            TextureImporterPlatformSettings android = importer.GetPlatformSettings("Android");
            Assert.IsTrue(android.overridden, $"{atlasPath} must override Android platform settings.");
            Assert.AreEqual(TextureImporterFormat.RGBA32, android.format, $"{atlasPath} must use lossless RGBA32 on Android.");
        }

        HashSet<string> activeSfxPaths = MobileOptimizationTool.CollectActiveSfxPaths();
        Assert.GreaterOrEqual(activeSfxPaths.Count, 50, "Expected active SFX clips referenced by SoundConfig.asset.");
        foreach (string sfxPath in activeSfxPaths)
        {
            var importer = AssetImporter.GetAtPath(sfxPath) as AudioImporter;
            Assert.IsNotNull(importer, $"AudioImporter missing for {sfxPath}");
            Assert.IsTrue(importer.forceToMono, $"Active SFX '{sfxPath}' must be ForceToMono=true.");
            Assert.IsTrue(importer.ContainsSampleSettingsOverride("Android"), $"Active SFX '{sfxPath}' must define Android sample settings override.");
        }

        string itchProfileYaml = File.ReadAllText(Path.GetFullPath("Assets/Settings/Build Profiles/Itch.asset"));
        StringAssert.Contains("ITCH_APK_BUILD", itchProfileYaml, "Itch Build Profile must define ITCH_APK_BUILD.");

        string rendererYaml = File.ReadAllText(Path.GetFullPath("Assets/Settings/Renderer2D.asset"));
        StringAssert.Contains("m_UseNativeRenderPass: 1", rendererYaml, "Renderer2D.asset must enable m_UseNativeRenderPass: 1.");

        string qualityYaml = File.ReadAllText(Path.GetFullPath("ProjectSettings/QualitySettings.asset"));
        StringAssert.Contains("Android: 1", qualityYaml, "Android default quality level must be set to 1 (Low — shadows off, AA off, VSync off).");
    }

    [Test]
    public void ProductionDataAssets_AreSynchronizedAndReleaseConfigured()
    {
        var resBalance = AssetDatabase.LoadAssetAtPath<EconomyBalanceConfig>("Assets/Resources/EconomyBalanceConfig.asset");
        var dataBalance = AssetDatabase.LoadAssetAtPath<EconomyBalanceConfig>("Assets/Data/Economy/EconomyBalanceConfig.asset");
        Assert.IsNotNull(resBalance, "Missing Assets/Resources/EconomyBalanceConfig.asset");
        Assert.IsNotNull(dataBalance, "Missing Assets/Data/Economy/EconomyBalanceConfig.asset");

        foreach (var cfg in new[] { resBalance, dataBalance })
        {
            Assert.IsFalse(cfg.BypassPlayerLevelAndExpWorldLocks, $"{cfg.name} must disable BypassPlayerLevelAndExpWorldLocks.");
            Assert.IsFalse(cfg.CountFailedRunsTowardInterstitial, $"{cfg.name} must disable CountFailedRunsTowardInterstitial.");
            Assert.AreEqual(120f, cfg.InterstitialCooldownSeconds, 0.01f, $"{cfg.name} must set InterstitialCooldownSeconds to 120.");
        }

        var ach04 = AssetDatabase.LoadAssetAtPath<AchievementDefinition>("Assets/Data/Achievements/Achievement_04.asset");
        Assert.IsNotNull(ach04, "Missing Achievement_04.asset");
        Assert.AreEqual(20, ach04.Target, "Achievement_04 target must match the 20 Campaign levels in World 1.");

        var pgConfig = AssetDatabase.LoadAssetAtPath<PlayGamesConfig>("Assets/Resources/PlayGamesConfig.asset");
        Assert.IsNotNull(pgConfig, "Missing Assets/Resources/PlayGamesConfig.asset");
        bool hasEventBoard = false;
        for (int i = 0; i < pgConfig.LeaderboardMappings.Count; i++)
        {
            if (pgConfig.LeaderboardMappings[i].leaderboardKey == PlayGamesConfig.LeaderboardEventGravityTower)
            {
                hasEventBoard = true;
                break;
            }
        }
        Assert.IsTrue(hasEventBoard, "PlayGamesConfig must include leaderboard key 'event_gravity_tower'.");
    }

    private ShopItemDefinition CreateShopItem(string itemId, ShopCostType costType, ShopTabCategory tab, string realMoneyProductId)
    {
        var item = Track(ScriptableObject.CreateInstance<ShopItemDefinition>());
        SetPrivateField(item, "itemId", itemId);
        SetPrivateField(item, "displayName", itemId);
        SetPrivateField(item, "costType", costType);
        SetPrivateField(item, "shopTab", tab);
        SetPrivateField(item, "realMoneyProductId", realMoneyProductId);
        SetPrivateField(item, "costAmount", costType == ShopCostType.Coins ? 100 : 0);
        return item;
    }

    private GameObject CreateShopCardPrefab()
    {
        var go = Track(new GameObject("ShopCardPrefab", typeof(RectTransform), typeof(ShopItemCardWidget)));
        var buyBtn = CreateButton("BuyBtn", go.transform);
        var widget = go.GetComponent<ShopItemCardWidget>();
        SetPrivateField(widget, "buyButton", buyBtn);
        return go;
    }

    private Button CreateButton(string name, Transform parent)
    {
        var go = Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
        go.transform.SetParent(parent, false);
        return go.GetComponent<Button>();
    }

    private T Track<T>(T obj) where T : Object
    {
        createdObjects.Add(obj);
        return obj;
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static void InvokePrivate(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(method, $"Method '{methodName}' not found on {target.GetType().Name}.");
        method.Invoke(target, null);
    }
}
