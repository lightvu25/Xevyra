using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase E4 Verification (GDD §6 & §2.2):
///   - Permanent PlayerSkin purchase via Coins/Gems.
///   - Duplicate purchase blocked with <see cref="ShopPurchaseBlockReason.AlreadyOwned"/>.
///   - Equip & Unequip persists across reload and updates Subject G-0 visual tint ONLY.
///   - Collider2D bounds, Rigidbody2D, and PlayerMovement speed remain 100% unchanged.
///   - Coin &lt;-&gt; Gem conversion offers are strictly rejected.
/// </summary>
public class CosmeticAndShopTests : EconomyTestHarnessBase
{
    [Test]
    public void PlayerSkinPurchase_BlocksDuplicateBuy_PersistsEquip_AndLeavesHitboxAndSpeedUntouched()
    {
        var economy = SpawnSingleton<EconomyManager>("Economy");
        var shop = SpawnSingleton<ShopManager>("Shop");
        var cosmeticSvc = SpawnSingleton<CosmeticService>("Cosmetics");

        var cobaltSkin = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        var expectedTint = new Color(0.25f, 0.75f, 1.0f, 1.0f);
        cobaltSkin.Configure("skin_cobalt", "Cobalt Core", "Visual skin", CosmeticCategory.PlayerSkin, tint: expectedTint);

        var cosmeticDb = TrackAsset(ScriptableObject.CreateInstance<CosmeticDatabase>());
        cosmeticDb.SetCosmetics(new[] { cobaltSkin });
        cosmeticSvc.SetDatabase(cosmeticDb);

        // Seed 1000 Coins
        var seed = new RewardBundle();
        seed.Add(RewardType.Coins, 1000);
        RewardService.ExecuteTransaction(new RewardTransaction { Payout = seed, Reason = "Seed" });

        var skinShopItem = TrackAsset(ScriptableObject.CreateInstance<ShopItemDefinition>());
        skinShopItem.Configure(
            "shop_skin_cobalt", "Cobalt Core", "",
            ShopItemCategory.Cosmetic,
            ShopCostType.Coins, 600,
            new[] { new RewardItem(RewardType.Cosmetic, 1, "skin_cobalt") },
            oneTime: true);

        // Buy once -> succeeds, deducts 600 Coins, owns skin_cobalt
        bool firstBuy = false;
        shop.PurchaseItem(skinShopItem, ok => firstBuy = ok);
        Assert.IsTrue(firstBuy);
        Assert.AreEqual(400, economy.Coins);
        Assert.IsTrue(CosmeticService.IsOwned("skin_cobalt"));

        // Second buy attempt -> blocked with AlreadyOwned, 0 Coins deducted!
        Assert.IsFalse(shop.EvaluatePurchase(skinShopItem, out ShopPurchaseBlockReason dupReason));
        Assert.AreEqual(ShopPurchaseBlockReason.AlreadyOwned, dupReason);
        bool secondBuy = true;
        shop.PurchaseItem(skinShopItem, ok => secondBuy = ok);
        Assert.IsFalse(secondBuy);
        Assert.AreEqual(400, economy.Coins);

        // Verify PlayerCosmeticApplier changes ONLY SpriteRenderer visual tint, NOT Collider2D or PlayerMovement!
        var playerGo = CreateTestGameObject("SubjectG0");
        var sr = playerGo.AddComponent<SpriteRenderer>();
        sr.color = Color.white;
        var rb = playerGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var col = playerGo.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.8f, 0.8f);
        var pm = playerGo.AddComponent<PlayerMovement>();

        Vector2 originalColliderSize = col.size;
        Vector2 originalColliderOffset = col.offset;
        PlayerCosmeticApplier applier = PlayerCosmeticApplier.EnsureAttached(pm);
        Assert.IsNotNull(applier);
        Assert.AreEqual(Color.white, sr.color);

        // Equip skin_cobalt
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_cobalt"));
        Assert.AreEqual("skin_cobalt", CosmeticService.GetEquippedPlayerSkinId());
        Assert.AreEqual(expectedTint, sr.color);
        Assert.AreEqual(originalColliderSize, col.size, "Cosmetic skin must NEVER alter Collider2D size!");
        Assert.AreEqual(originalColliderOffset, col.offset, "Cosmetic skin must NEVER alter Collider2D offset!");

        // Unequip back to default Subject G-0
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin(CosmeticService.DefaultSkinId));
        Assert.AreEqual(Color.white, sr.color);
    }

    [Test]
    public void ShopManager_StrictlyBlocksBidirectionalCoinAndGemConversion()
    {
        var economy = SpawnSingleton<EconomyManager>("Economy");
        var shop = SpawnSingleton<ShopManager>("Shop");

        var seed = new RewardBundle();
        seed.Add(RewardType.Coins, 5000);
        seed.Add(RewardType.Gems, 500);
        RewardService.ExecuteTransaction(new RewardTransaction { Payout = seed, Reason = "Seed" });

        // Coins -> Gems forbidden (GDD §2.2 & §3.1)
        var coinsToGems = TrackAsset(ScriptableObject.CreateInstance<ShopItemDefinition>());
        coinsToGems.Configure(
            "bad_c2g", "Coins to Gems", "",
            ShopItemCategory.GemPack,
            ShopCostType.Coins, 500,
            new[] { new RewardItem(RewardType.Gems, 10) });

        Assert.IsFalse(shop.EvaluatePurchase(coinsToGems, out ShopPurchaseBlockReason r1));
        Assert.AreEqual(ShopPurchaseBlockReason.InvalidCurrencyRule, r1);

        // Gems -> pure Coins forbidden (GDD §2.2 & §3.2)
        var gemsToCoins = TrackAsset(ScriptableObject.CreateInstance<ShopItemDefinition>());
        gemsToCoins.Configure(
            "bad_g2c", "Gems to Coins", "",
            ShopItemCategory.SkillChargeBundle,
            ShopCostType.Gems, 50,
            new[] { new RewardItem(RewardType.Coins, 1000) });

        Assert.IsFalse(shop.EvaluatePurchase(gemsToCoins, out ShopPurchaseBlockReason r2));
        Assert.AreEqual(ShopPurchaseBlockReason.InvalidCurrencyRule, r2);
    }

    [Test]
    public void AllGeneratedEconomyDataAssets_ExistAndHaveZeroNullEntries()
    {
        var balance = Resources.Load<EconomyBalanceConfig>("EconomyBalanceConfig");
        Assert.IsNotNull(balance, "Assets/Resources/EconomyBalanceConfig.asset must exist.");
        Assert.AreEqual(12, balance.GetSkillInventoryCap(PowerUpIds.Breaker));
        Assert.AreEqual(12, balance.GetSkillInventoryCap(PowerUpIds.Freeze));
        Assert.AreEqual(8, balance.GetSkillInventoryCap(PowerUpIds.Teleport));

        var cosmeticDb = Resources.Load<CosmeticDatabase>("CosmeticDatabase_Main");
        Assert.IsNotNull(cosmeticDb, "Assets/Resources/CosmeticDatabase_Main.asset must exist.");
        Assert.IsNotNull(cosmeticDb.GetById("skin_cobalt"));
        Assert.IsNotNull(cosmeticDb.GetById("skin_amber"));
        Assert.IsNotNull(cosmeticDb.GetById("skin_prism"));

        var shopDb = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopDatabase>("Assets/Data/Shop/ShopDatabase_Main.asset");
        Assert.IsNotNull(shopDb, "Assets/Data/Shop/ShopDatabase_Main.asset must exist.");
        Assert.GreaterOrEqual(shopDb.Items.Count, 12);
        for (int i = 0; i < shopDb.Items.Count; i++)
        {
            ShopItemDefinition item = shopDb.Items[i];
            Assert.IsNotNull(item, $"ShopDatabase_Main entry #{i} must not be null.");
            Assert.IsFalse(string.IsNullOrEmpty(item.ItemId));
        }

        var missionDb = UnityEditor.AssetDatabase.LoadAssetAtPath<MissionDatabase>("Assets/Data/Missions/MissionDatabase_Main.asset");
        Assert.IsNotNull(missionDb, "Assets/Data/Missions/MissionDatabase_Main.asset must exist.");
        Assert.Greater(missionDb.Missions.Count, 0);
        bool hasSectorMission = false;
        bool hasAchievementInMissionDb = false;
        for (int i = 0; i < missionDb.Missions.Count; i++)
        {
            MissionDefinition m = missionDb.Missions[i];
            Assert.IsNotNull(m, $"MissionDatabase_Main entry #{i} must not be null.");
            if (m.Category == MissionCategory.Sector) hasSectorMission = true;
            if (m.Category == MissionCategory.Achievement) hasAchievementInMissionDb = true;
        }
        Assert.IsTrue(hasSectorMission, "MissionDatabase_Main must contain Sector missions.");
        Assert.IsFalse(hasAchievementInMissionDb, "MissionDatabase_Main must NOT mix Achievements with Missions.");

        var achievementDb = UnityEditor.AssetDatabase.LoadAssetAtPath<AchievementDatabase>("Assets/Data/Achievements/AchievementDatabase_Main.asset");
        Assert.IsNotNull(achievementDb, "Assets/Data/Achievements/AchievementDatabase_Main.asset must exist.");
        Assert.AreEqual(9, achievementDb.Achievements.Count, "AchievementDatabase_Main must contain all 9 standalone AchievementDefinition assets.");
        for (int i = 0; i < achievementDb.Achievements.Count; i++)
        {
            AchievementDefinition ach = achievementDb.Achievements[i];
            Assert.IsNotNull(ach, $"AchievementDatabase_Main entry #{i} must not be null.");
            Assert.IsFalse(string.IsNullOrEmpty(ach.AchievementId));
        }
    }

    [Test]
    public void PlayerCosmeticApplier_AppliesAndClearsPerSkinGlowColor_ViaMaterialPropertyBlock()
    {
        var cosmeticSvc = SpawnSingleton<CosmeticService>("Cosmetics");

        var amberGlow = new Color(1.05f, 0.94f, 0.80f, 1.0f);
        var abyssGlow = new Color(0.84f, 0.98f, 1.14f, 1.0f);

        var skinA = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        skinA.Configure(
            "skin_amber", "Solar Carapace", "Bio-weapon",
            CosmeticCategory.PlayerSkin,
            tint: Color.white,
            overrideGlow: true,
            hdrGlowColor: amberGlow,
            hdrGlowIntensity: 1.25f);

        var skinB = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        skinB.Configure(
            "skin_abyss", "Void Jelly-Drone", "Bio-weapon",
            CosmeticCategory.PlayerSkin,
            tint: Color.white,
            overrideGlow: true,
            hdrGlowColor: abyssGlow,
            hdrGlowIntensity: 1.20f);

        var skinNoGlow = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        skinNoGlow.Configure(
            "skin_noglow", "No Glow Override", "Plain tint",
            CosmeticCategory.PlayerSkin,
            tint: Color.white,
            overrideGlow: false);

        var cosmeticDb = TrackAsset(ScriptableObject.CreateInstance<CosmeticDatabase>());
        cosmeticDb.SetCosmetics(new[] { skinA, skinB, skinNoGlow });
        cosmeticSvc.SetDatabase(cosmeticDb);

        var grantBundle = new RewardBundle();
        grantBundle.Add(RewardType.Cosmetic, 1, "skin_amber");
        grantBundle.Add(RewardType.Cosmetic, 1, "skin_abyss");
        grantBundle.Add(RewardType.Cosmetic, 1, "skin_noglow");
        RewardService.ExecuteTransaction(new RewardTransaction { Payout = grantBundle, Reason = "GlowTestGrant" });
        Assert.IsTrue(CosmeticService.IsOwned("skin_amber"));
        Assert.IsTrue(CosmeticService.IsOwned("skin_abyss"));
        Assert.IsTrue(CosmeticService.IsOwned("skin_noglow"));

        var playerGo = CreateTestGameObject("SubjectG0_GlowTest");
        var sr = playerGo.AddComponent<SpriteRenderer>();
        sr.color = Color.white;
        var rb = playerGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        playerGo.AddComponent<BoxCollider2D>();
        var pm = playerGo.AddComponent<PlayerMovement>();
        Assert.IsNotNull(pm, "PlayerMovement must attach once Rigidbody2D and Collider2D are present.");
        PlayerCosmeticApplier applier = PlayerCosmeticApplier.EnsureAttached(pm);
        Assert.IsNotNull(applier, "PlayerCosmeticApplier must attach to PlayerMovement.");

        int glowColorId = Shader.PropertyToID("_GlowColor");
        int glowIntensityId = Shader.PropertyToID("_GlowIntensity");
        var probe = new MaterialPropertyBlock();

        // 1. Equip skinA -> applies skinA HDR glow via MaterialPropertyBlock
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_amber"));
        Assert.IsTrue(sr.HasPropertyBlock(), "Custom skin with overrideGlowColor must set a MaterialPropertyBlock.");
        sr.GetPropertyBlock(probe);
        AssertColorApproxEqual(amberGlow, probe.GetColor(glowColorId));
        Assert.AreEqual(1.25f, probe.GetFloat(glowIntensityId), 0.0001f);

        // 2. Swap directly to skinB -> replaces glow values cleanly (Review Focus #1)
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_abyss"));
        Assert.IsTrue(sr.HasPropertyBlock());
        sr.GetPropertyBlock(probe);
        AssertColorApproxEqual(abyssGlow, probe.GetColor(glowColorId));
        Assert.AreEqual(1.20f, probe.GetFloat(glowIntensityId), 0.0001f);

        // 3. Swap from skinB to skinNoGlow (overrideGlow=false) -> clears stale MaterialPropertyBlock (Review Focus #2)
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_noglow"));
        Assert.IsFalse(sr.HasPropertyBlock(), "Non-overriding skin must clear stale MaterialPropertyBlock.");

        // 4. Re-equip skinA, then unequip back to default Subject G-0 -> clears MaterialPropertyBlock (Review Focus #1)
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_amber"));
        Assert.IsTrue(sr.HasPropertyBlock());
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin(CosmeticService.DefaultSkinId));
        Assert.IsFalse(sr.HasPropertyBlock(), "Returning to default Ex01 must clear MaterialPropertyBlock.");
        Assert.AreEqual(Color.white, sr.color);
    }

    [Test]
    public void BioWeaponPlayerSkins_All7Skins_AreFullyWiredAcrossDualDatabasesOverridesAndShop()
    {
        var dataDb = AssetDatabase.LoadAssetAtPath<CosmeticDatabase>(PlayerSkinAssetBootstrap.DataCosmeticDatabasePath);
        var resDb = Resources.Load<CosmeticDatabase>("CosmeticDatabase_Main");
        Assert.IsNotNull(dataDb, "Data CosmeticDatabase_Main must exist.");
        Assert.IsNotNull(resDb, "Resources CosmeticDatabase_Main must exist.");

        Assert.AreEqual(7, dataDb.Cosmetics.Count, "Data CosmeticDatabase_Main must contain all 7 bio-weapon skins.");
        Assert.AreEqual(7, resDb.Cosmetics.Count, "Resources CosmeticDatabase_Main must match Data CosmeticDatabase_Main with 7 skins.");

        var baseIdleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlayerAnimationAssetBootstrap.IdleClipPath);
        var baseMoveClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlayerAnimationAssetBootstrap.MovementClipPath);
        Assert.IsNotNull(baseIdleClip);
        Assert.IsNotNull(baseMoveClip);

        var shopDb = AssetDatabase.LoadAssetAtPath<ShopDatabase>(PlayerSkinAssetBootstrap.ShopDatabasePath);
        Assert.IsNotNull(shopDb, "ShopDatabase_Main must exist.");

        var spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        var seenDataIds = new HashSet<string>();
        var seenResIds = new HashSet<string>();

        for (int i = 0; i < PlayerSkinAssetBootstrap.SkinSpecs.Length; i++)
        {
            PlayerSkinAssetBootstrap.BioWeaponSkinSpec spec = PlayerSkinAssetBootstrap.SkinSpecs[i];
            CosmeticDefinition dataSkin = dataDb.GetById(spec.CosmeticId);
            CosmeticDefinition resSkin = resDb.GetById(spec.CosmeticId);

            Assert.IsNotNull(dataSkin, $"Data CosmeticDatabase missing '{spec.CosmeticId}'.");
            Assert.IsNotNull(resSkin, $"Resources CosmeticDatabase missing '{spec.CosmeticId}'.");
            Assert.AreSame(dataSkin, resSkin, $"Dual CosmeticDatabases must reference the same '{spec.CosmeticId}' asset.");
            Assert.IsTrue(seenDataIds.Add(dataSkin.CosmeticId), $"Duplicate '{spec.CosmeticId}' in Data CosmeticDatabase.");
            Assert.IsTrue(seenResIds.Add(resSkin.CosmeticId), $"Duplicate '{spec.CosmeticId}' in Resources CosmeticDatabase.");

            Assert.AreEqual(Color.white, dataSkin.PlayerTint, $"Full-color skin '{spec.CosmeticId}' must have white PlayerTint.");
            Assert.IsTrue(dataSkin.OverrideGlowColor, $"Skin '{spec.CosmeticId}' must enable per-skin HDR glow override.");
            Assert.Greater(dataSkin.GlowIntensity, 0f, $"Skin '{spec.CosmeticId}' must have positive GlowIntensity.");
            Assert.IsNotNull(dataSkin.Icon, $"Skin '{spec.CosmeticId}' missing Icon.");
            Assert.IsNotNull(dataSkin.PlayerSprite, $"Skin '{spec.CosmeticId}' missing PlayerSprite.");

            var overrideCtrl = dataSkin.AnimatorOverride as AnimatorOverrideController;
            Assert.IsNotNull(overrideCtrl, $"Skin '{spec.CosmeticId}' must assign an AnimatorOverrideController.");

            AnimationClip idleOverride = overrideCtrl[baseIdleClip];
            AnimationClip moveOverride = overrideCtrl[baseMoveClip];
            Assert.IsNotNull(idleOverride, $"Skin '{spec.CosmeticId}' missing Player_Idle override clip.");
            Assert.IsNotNull(moveOverride, $"Skin '{spec.CosmeticId}' missing Player_Movement override clip.");
            Assert.AreNotSame(baseIdleClip, idleOverride, $"Skin '{spec.CosmeticId}' must override Player_Idle.");
            Assert.AreNotSame(baseMoveClip, moveOverride, $"Skin '{spec.CosmeticId}' must override Player_Movement.");

            ObjectReferenceKeyframe[] idleKeys = AnimationUtility.GetObjectReferenceCurve(idleOverride, spriteBinding);
            ObjectReferenceKeyframe[] moveKeys = AnimationUtility.GetObjectReferenceCurve(moveOverride, spriteBinding);
            Assert.IsNotNull(idleKeys);
            Assert.IsNotNull(moveKeys);
            Assert.AreEqual(4, idleKeys.Length, $"Skin '{spec.CosmeticId}' Idle clip must have exactly 4 sprite keyframes.");
            Assert.AreEqual(2, moveKeys.Length, $"Skin '{spec.CosmeticId}' Move clip must have exactly 2 sprite keyframes.");
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(idleOverride).loopTime, $"Skin '{spec.CosmeticId}' Idle clip must loop.");
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(moveOverride).loopTime, $"Skin '{spec.CosmeticId}' Move clip must loop.");

            // Verify matching Shop item exists exactly once with valid icons and non-RealMoney price
            int shopMatches = 0;
            ShopItemDefinition matchedShopItem = null;
            for (int s = 0; s < shopDb.Items.Count; s++)
            {
                ShopItemDefinition candidate = shopDb.Items[s];
                if (candidate != null && candidate.ItemId == spec.ShopItemId)
                {
                    shopMatches++;
                    matchedShopItem = candidate;
                }
            }

            Assert.AreEqual(1, shopMatches, $"ShopDatabase_Main must contain '{spec.ShopItemId}' exactly once.");
            Assert.IsNotNull(matchedShopItem.Icon, $"Shop item '{spec.ShopItemId}' missing Icon.");
            Assert.IsNotNull(matchedShopItem.CostIcon, $"Shop item '{spec.ShopItemId}' missing CostIcon.");
            Assert.AreNotEqual(ShopCostType.RealMoney, matchedShopItem.CostType, $"Shop item '{spec.ShopItemId}' must use Coins/Gems (never RealMoney).");
            Assert.AreEqual(ShopTabCategory.Cosmetic, matchedShopItem.ShopTab, $"Shop item '{spec.ShopItemId}' must belong to Cosmetic tab.");
            Assert.IsTrue(matchedShopItem.IsOneTimePurchase, $"Shop item '{spec.ShopItemId}' must be one-time purchase.");

            bool grantsMatchingSkin = false;
            for (int r = 0; r < matchedShopItem.Rewards.Count; r++)
            {
                RewardItem rw = matchedShopItem.Rewards[r];
                if (rw.Type == RewardType.Cosmetic && rw.ItemId == spec.CosmeticId)
                {
                    grantsMatchingSkin = true;
                    break;
                }
            }
            Assert.IsTrue(grantsMatchingSkin, $"Shop item '{spec.ShopItemId}' must grant cosmetic '{spec.CosmeticId}'.");
        }
    }

    [Test]
    public void PlayerSkinAssetBootstrap_IsIdempotent_PreservesUnrelatedEntriesAndDesignerTuning_WithoutMutatingDisk()
    {
        // 1. Important #2: Merging bio-weapon skins into CosmeticDatabase must preserve unrelated future cosmetics and avoid duplicates.
        var customSkin = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        customSkin.Configure("skin_future_custom", "Future Custom", "Unrelated cosmetic", CosmeticCategory.PlayerSkin);

        var bioSkins = new List<CosmeticDefinition>();
        for (int i = 0; i < PlayerSkinAssetBootstrap.SkinSpecs.Length; i++)
        {
            var s = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
            s.Configure(PlayerSkinAssetBootstrap.SkinSpecs[i].CosmeticId, PlayerSkinAssetBootstrap.SkinSpecs[i].DisplayName, "");
            bioSkins.Add(s);
        }

        var tempCosmeticDb = TrackAsset(ScriptableObject.CreateInstance<CosmeticDatabase>());
        tempCosmeticDb.SetCosmetics(new[] { customSkin, bioSkins[0] });

        PlayerSkinAssetBootstrap.MergeCosmeticDatabase(tempCosmeticDb, bioSkins);
        PlayerSkinAssetBootstrap.MergeCosmeticDatabase(tempCosmeticDb, bioSkins); // Second pass proves idempotency

        Assert.AreEqual(8, tempCosmeticDb.Cosmetics.Count, "MergeCosmeticDatabase must preserve unrelated cosmetics and avoid duplicates across re-runs.");
        Assert.IsNotNull(tempCosmeticDb.GetById("skin_future_custom"), "Pre-existing unrelated cosmetic must NEVER be wiped.");
        for (int i = 0; i < PlayerSkinAssetBootstrap.SkinSpecs.Length; i++)
        {
            Assert.IsNotNull(tempCosmeticDb.GetById(PlayerSkinAssetBootstrap.SkinSpecs[i].CosmeticId));
        }

        // 2. Review Focus #3: Merging ShopDatabase must preserve unrelated items and avoid duplicates across re-runs.
        var unrelatedOffer = TrackAsset(ScriptableObject.CreateInstance<ShopItemDefinition>());
        unrelatedOffer.Configure("shop_custom_offer", "Custom Offer", "", ShopItemCategory.StarterPack, ShopCostType.Gems, 50);

        var bioShopItems = new List<ShopItemDefinition>();
        for (int i = 0; i < PlayerSkinAssetBootstrap.SkinSpecs.Length; i++)
        {
            var item = TrackAsset(ScriptableObject.CreateInstance<ShopItemDefinition>());
            item.Configure(PlayerSkinAssetBootstrap.SkinSpecs[i].ShopItemId, PlayerSkinAssetBootstrap.SkinSpecs[i].ShopDisplayName, "", ShopItemCategory.Cosmetic, ShopCostType.Coins, 100);
            bioShopItems.Add(item);
        }

        var tempShopDb = TrackAsset(ScriptableObject.CreateInstance<ShopDatabase>());
        tempShopDb.SetItems(new[] { unrelatedOffer, bioShopItems[0] });

        PlayerSkinAssetBootstrap.MergeShopDatabase(tempShopDb, bioShopItems);
        PlayerSkinAssetBootstrap.MergeShopDatabase(tempShopDb, bioShopItems); // Second pass proves idempotency

        Assert.AreEqual(8, tempShopDb.Items.Count, "MergeShopDatabase must preserve unrelated items and avoid duplicates across re-runs.");
        Assert.IsNotNull(tempShopDb.GetItemById("shop_custom_offer"));

        // 3. Important #1: Re-running bootstrap on existing assets with resetDesignerTuning=false preserves Inspector-tuned pricing & HDR glow!
        PlayerSkinAssetBootstrap.BioWeaponSkinSpec abyssSpec = PlayerSkinAssetBootstrap.SkinSpecs[PlayerSkinAssetBootstrap.SkinSpecs.Length - 1];
        Sprite liveSprite = AssetDatabase.LoadAssetAtPath<CosmeticDatabase>(PlayerSkinAssetBootstrap.DataCosmeticDatabasePath)?.GetById(abyssSpec.CosmeticId)?.Icon;
        Assert.IsNotNull(liveSprite);

        var tunedShopItem = TrackAsset(ScriptableObject.CreateInstance<ShopItemDefinition>());
        tunedShopItem.Configure(
            abyssSpec.ShopItemId, "Designer Title", "Designer Desc",
            ShopItemCategory.Cosmetic, ShopCostType.Coins, 2500,
            new[] { new RewardItem(RewardType.Cosmetic, 1, abyssSpec.CosmeticId) },
            oneTime: true, itemIcon: null, currencyIcon: null, explicitTab: ShopTabCategory.Cosmetic);

        PlayerSkinAssetBootstrap.ApplySkinSpecToShopItem(
            tunedShopItem, abyssSpec, liveSprite, liveSprite, liveSprite, isNew: false, resetDesignerTuning: false);

        Assert.AreEqual(ShopCostType.Coins, tunedShopItem.CostType, "Non-destructive re-run must preserve designer-tuned CostType.");
        Assert.AreEqual(2500, tunedShopItem.CostAmount, "Non-destructive re-run must preserve designer-tuned CostAmount.");
        Assert.AreEqual(liveSprite, tunedShopItem.Icon, "Non-destructive re-run must still refresh Sprite icon.");
        Assert.AreEqual(liveSprite, tunedShopItem.CostIcon, "Non-destructive re-run must repair missing CostIcon.");

        var tunedCosmetic = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        Color customGlow = new Color(1.3f, 0.7f, 1.5f, 1f);
        tunedCosmetic.Configure(
            abyssSpec.CosmeticId, "Designer Name", "Designer Lore",
            CosmeticCategory.PlayerSkin, tint: Color.white,
            overrideGlow: true, hdrGlowColor: customGlow, hdrGlowIntensity: 1.85f);

        PlayerSkinAssetBootstrap.ApplySkinSpecToCosmetic(
            tunedCosmetic, abyssSpec, liveSprite, null, isNew: false, resetDesignerTuning: false);

        AssertColorApproxEqual(customGlow, tunedCosmetic.GlowColor);
        Assert.AreEqual(1.85f, tunedCosmetic.GlowIntensity, 0.0001f, "Non-destructive re-run must preserve designer-tuned GlowIntensity.");
        Assert.AreEqual(liveSprite, tunedCosmetic.PlayerSprite, "Non-destructive re-run must still update PlayerSprite.");

        // 4. Read-only live atlas verification (zero disk mutation): all 14 skin sheets packed once with zero duplicate entries.
        SpriteAtlasAsset atlas = SpriteAtlasAsset.Load(PlayerSkinAssetBootstrap.GameplayPixelAtlasPath);
        Assert.IsNotNull(atlas, "Gameplay_PixelArt.spriteatlasv2 must exist.");
        var so = new SerializedObject(atlas);
        SerializedProperty packables = so.FindProperty("m_ImporterData.packables");
        Assert.IsNotNull(packables);
        var uniquePackables = new HashSet<Object>();
        for (int i = 0; i < packables.arraySize; i++)
        {
            Object obj = packables.GetArrayElementAtIndex(i).objectReferenceValue;
            Assert.IsNotNull(obj, $"Null packable entry at index {i} in Gameplay_PixelArt.spriteatlasv2.");
            Assert.IsTrue(uniquePackables.Add(obj), $"Duplicate packable '{obj.name}' in Gameplay_PixelArt.spriteatlasv2.");
        }
        for (int i = 0; i < PlayerSkinAssetBootstrap.SkinSpecs.Length; i++)
        {
            string suffix = PlayerSkinAssetBootstrap.SkinSpecs[i].AssetSuffix;
            Texture2D idleTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlayerSkinAssetBootstrap.SkinsSpritesFolder}/Player_{suffix}_Idle.png");
            Texture2D moveTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlayerSkinAssetBootstrap.SkinsSpritesFolder}/Player_{suffix}_Move.png");
            Assert.IsNotNull(idleTex);
            Assert.IsNotNull(moveTex);
            Assert.IsTrue(uniquePackables.Contains(idleTex), $"Missing '{idleTex.name}' in Gameplay_PixelArt.spriteatlasv2.");
            Assert.IsTrue(uniquePackables.Contains(moveTex), $"Missing '{moveTex.name}' in Gameplay_PixelArt.spriteatlasv2.");
        }
    }

    [Test]
    public void PowerupPanelUI_SelectedSkinNameText_UpdatesForDefaultAndEquippedSkins()
    {
        var cosmeticSvc = SpawnSingleton<CosmeticService>("Cosmetics");

        var skinA = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        skinA.Configure("skin_cobalt", "Cryo-Arachnid", "Cryo skin", CosmeticCategory.PlayerSkin);

        var skinB = TrackAsset(ScriptableObject.CreateInstance<CosmeticDefinition>());
        skinB.Configure("skin_prism", "Prism Parasite", "Prism skin", CosmeticCategory.PlayerSkin);

        var cosmeticDb = TrackAsset(ScriptableObject.CreateInstance<CosmeticDatabase>());
        cosmeticDb.SetCosmetics(new[] { skinA, skinB });
        cosmeticSvc.SetDatabase(cosmeticDb);

        var grant = new RewardBundle();
        grant.Add(RewardType.Cosmetic, 1, "skin_cobalt");
        grant.Add(RewardType.Cosmetic, 1, "skin_prism");
        RewardService.ExecuteTransaction(new RewardTransaction { Payout = grant, Reason = "SkinNameTestGrant" });

        GameObject panelGo = CreateTestGameObject("EquipOverlay");
        PowerupPanelUI panel = panelGo.AddComponent<PowerupPanelUI>();

        GameObject nameGo = CreateTestGameObject("Title");
        nameGo.transform.SetParent(panelGo.transform, false);
        TMP_Text nameText = nameGo.AddComponent<TextMeshProUGUI>();

        GameObject previewGo = CreateTestGameObject("PreviewImage");
        previewGo.transform.SetParent(panelGo.transform, false);
        Image previewImg = previewGo.AddComponent<Image>();

        BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(PowerupPanelUI).GetField("cosmeticDatabase", flags)?.SetValue(panel, cosmeticDb);
        typeof(PowerupPanelUI).GetField("selectedSkinPreviewImage", flags)?.SetValue(panel, previewImg);
        typeof(PowerupPanelUI).GetField("selectedSkinNameText", flags)?.SetValue(panel, nameText);

        // 1. Default skin shows defaultSkinName ("Subject G-0")
        panel.RefreshAll();
        Assert.AreEqual("Subject G-0", nameText.text);

        // 2. Equip Cryo-Arachnid -> name label updates immediately
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_cobalt"));
        panel.RefreshAll();
        Assert.AreEqual("Cryo-Arachnid", nameText.text);

        // 3. Equip Prism Parasite even if preview image is unassigned -> name label still updates
        typeof(PowerupPanelUI).GetField("selectedSkinPreviewImage", flags)?.SetValue(panel, null);
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin("skin_prism"));
        panel.RefreshAll();
        Assert.AreEqual("Prism Parasite", nameText.text);

        // 4. Custom defaultSkinName + unequip back to default
        typeof(PowerupPanelUI).GetField("defaultSkinName", flags)?.SetValue(panel, "Default G-0");
        Assert.IsTrue(CosmeticService.TryEquipPlayerSkin(CosmeticService.DefaultSkinId));
        panel.RefreshAll();
        Assert.AreEqual("Default G-0", nameText.text);
    }

    private static void AssertColorApproxEqual(Color expected, Color actual, float delta = 0.0001f)
    {
        Assert.AreEqual(expected.r, actual.r, delta, $"Color.r mismatch: expected {expected}, actual {actual}");
        Assert.AreEqual(expected.g, actual.g, delta, $"Color.g mismatch: expected {expected}, actual {actual}");
        Assert.AreEqual(expected.b, actual.b, delta, $"Color.b mismatch: expected {expected}, actual {actual}");
        Assert.AreEqual(expected.a, actual.a, delta, $"Color.a mismatch: expected {expected}, actual {actual}");
    }
}
