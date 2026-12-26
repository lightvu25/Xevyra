using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Strictly asset-only Editor bootstrapper for Subject G-0's 7 bio-weapon cosmetic skins.
/// Configures the 14 pixelsmith sprite sheets under <c>Assets/Sprites/Entities/Skins/</c>,
/// generates looping <c>Idle</c>/<c>Move</c> <see cref="AnimationClip"/>s and
/// <see cref="AnimatorOverrideController"/>s targeting <c>PlayerAnimator.controller</c>,
/// updates/creates all 7 <see cref="CosmeticDefinition"/> and <see cref="ShopItemDefinition"/>
/// ScriptableObjects, syncs both <c>CosmeticDatabase_Main</c> assets, registers Shop items
/// without disturbing existing catalog entries, and packs all 14 sheets into
/// <c>Gameplay_PixelArt.spriteatlasv2</c>.
///
/// NEVER modifies any Scene or UI/Player Prefab (<c>AGENTS.md §1.1</c>).
/// </summary>
public static class PlayerSkinAssetBootstrap
{
    public const string SkinsSpritesFolder = "Assets/Sprites/Entities/Skins";
    public const string SkinsAnimationFolder = "Assets/Animation/Player/Skins";
    public const string CosmeticsDataFolder = "Assets/Data/Cosmetics";
    public const string DataCosmeticDatabasePath = CosmeticsDataFolder + "/CosmeticDatabase_Main.asset";
    public const string ResourcesCosmeticDatabasePath = "Assets/Resources/CosmeticDatabase_Main.asset";
    public const string ShopItemsFolder = "Assets/Data/Shop/Items";
    public const string ShopDatabasePath = "Assets/Data/Shop/ShopDatabase_Main.asset";
    public const string GameplayPixelAtlasPath = "Assets/Sprites/Atlases/Gameplay_PixelArt.spriteatlasv2";
    public const string CoinIconAssetPath = "Assets/Sprites/UI/Icon/Coin.aseprite";
    public const string GemIconAssetPath = "Assets/Sprites/UI/Icon/Shard.aseprite";

    private const int CellSizePx = 32;
    private const int PixelsPerUnit = 32;
    private const float ClipSampleRate = 60f;

    public readonly struct BioWeaponSkinSpec
    {
        public readonly string CosmeticId;
        public readonly string AssetSuffix;
        public readonly string DisplayName;
        public readonly string Description;
        public readonly string ShopItemId;
        public readonly string ShopDisplayName;
        public readonly ShopCostType CostType;
        public readonly int CostAmount;
        public readonly Color GlowColor;
        public readonly float GlowIntensity;

        public BioWeaponSkinSpec(
            string cosmeticId,
            string assetSuffix,
            string displayName,
            string description,
            string shopItemId,
            string shopDisplayName,
            ShopCostType costType,
            int costAmount,
            Color glowColor,
            float glowIntensity)
        {
            CosmeticId = cosmeticId;
            AssetSuffix = assetSuffix;
            DisplayName = displayName;
            Description = description;
            ShopItemId = shopItemId;
            ShopDisplayName = shopDisplayName;
            CostType = costType;
            CostAmount = costAmount;
            GlowColor = glowColor;
            GlowIntensity = glowIntensity;
        }
    }

    public static readonly BioWeaponSkinSpec[] SkinSpecs =
    {
        new BioWeaponSkinSpec(
            cosmeticId: "skin_cobalt",
            assetSuffix: "Cobalt",
            displayName: "Cryo-Arachnid",
            description: "Angular cryo-ceramic spider carapace with four magnetic grapple claws and a pulsing cyan optic.",
            shopItemId: "shop_skin_cobalt",
            shopDisplayName: "Cryo-Arachnid",
            costType: ShopCostType.Coins,
            costAmount: 600,
            glowColor: new Color(0.86f, 0.98f, 1.12f, 1f),
            glowIntensity: 1.25f),

        new BioWeaponSkinSpec(
            cosmeticId: "skin_venom",
            assetSuffix: "Venom",
            displayName: "Hazmat Spore",
            description: "Breached containment bio-pod bursting with bubbling neon-acid fungal mass and three mutant ocelli.",
            shopItemId: "shop_skin_venom",
            shopDisplayName: "Hazmat Spore",
            costType: ShopCostType.Coins,
            costAmount: 900,
            glowColor: new Color(0.92f, 1.10f, 0.84f, 1f),
            glowIntensity: 1.25f),

        new BioWeaponSkinSpec(
            cosmeticId: "skin_chrome",
            assetSuffix: "Chrome",
            displayName: "Prototype Zero",
            description: "Sterile lab-ceramic gyroscope chassis housing a laser-red optical scanner.",
            shopItemId: "shop_skin_chrome",
            shopDisplayName: "Prototype Zero",
            costType: ShopCostType.Coins,
            costAmount: 1200,
            glowColor: new Color(1.02f, 1.00f, 1.00f, 1f),
            glowIntensity: 1.20f),

        new BioWeaponSkinSpec(
            cosmeticId: "skin_amber",
            assetSuffix: "Amber",
            displayName: "Solar Carapace",
            description: "Thermal scarab bio-armor with overlapping amber plates, wall-clamping mandibles, and a blazing furnace core.",
            shopItemId: "shop_skin_amber",
            shopDisplayName: "Solar Carapace",
            costType: ShopCostType.Gems,
            costAmount: 80,
            glowColor: new Color(1.05f, 0.94f, 0.80f, 1f),
            glowIntensity: 1.25f),

        new BioWeaponSkinSpec(
            cosmeticId: "skin_crimson",
            assetSuffix: "Crimson",
            displayName: "Apex Bio-Blade",
            description: "Predatory bio-bone cranial blades sheathing exposed arterial muscle and a razor crimson V-visor.",
            shopItemId: "shop_skin_crimson",
            shopDisplayName: "Apex Bio-Blade",
            costType: ShopCostType.Gems,
            costAmount: 100,
            glowColor: new Color(1.10f, 0.90f, 0.94f, 1f),
            glowIntensity: 1.25f),

        new BioWeaponSkinSpec(
            cosmeticId: "skin_prism",
            assetSuffix: "Prism",
            displayName: "Prism Parasite",
            description: "Mutated violet-magenta crystal symbiote orbited by floating quantum refraction shards.",
            shopItemId: "shop_skin_prism",
            shopDisplayName: "Prism Parasite",
            costType: ShopCostType.Gems,
            costAmount: 120,
            glowColor: new Color(1.04f, 0.88f, 1.14f, 1f),
            glowIntensity: 1.25f),

        new BioWeaponSkinSpec(
            cosmeticId: "skin_abyss",
            assetSuffix: "Abyss",
            displayName: "Void Jelly-Drone",
            description: "Translucent deep-sea recon bell etched with cyan bio-circuits and a pale-gold bioluminescent nucleus.",
            shopItemId: "shop_skin_abyss",
            shopDisplayName: "Void Jelly-Drone",
            costType: ShopCostType.Gems,
            costAmount: 150,
            glowColor: new Color(0.84f, 0.98f, 1.14f, 1f),
            glowIntensity: 1.25f),
    };

    [Serializable]
    private class PixelsmithFrameDto
    {
        public string filename;
        public int duration;
    }

    [Serializable]
    private class PixelsmithSheetDto
    {
        public PixelsmithFrameDto[] frames;
    }

    [MenuItem("Tools/Xevyra/Bootstrap Bio-Weapon Player Skins")]
    public static void BootstrapAllBioWeaponSkins()
    {
        BootstrapAllBioWeaponSkins(resetDesignerTuning: false);
    }

    [MenuItem("Tools/Xevyra/Bootstrap Bio-Weapon Player Skins (Reset Spec Defaults)")]
    public static void BootstrapAllBioWeaponSkinsResetDefaults()
    {
        BootstrapAllBioWeaponSkins(resetDesignerTuning: true);
    }

    public static void BootstrapAllBioWeaponSkins(bool resetDesignerTuning)
    {
        EnsureFolderHierarchy(SkinsSpritesFolder);
        EnsureFolderHierarchy(SkinsAnimationFolder);
        EnsureFolderHierarchy(CosmeticsDataFolder);
        EnsureFolderHierarchy("Assets/Resources");
        EnsureFolderHierarchy(ShopItemsFolder);

        // Ensure PlayerAnimator.controller and its base clips exist first (asset-only).
        AnimatorController baseController = PlayerAnimationAssetBootstrap.EnsurePlayerAnimationAssetsExist(forceRebuildController: false);
        AnimationClip baseIdleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlayerAnimationAssetBootstrap.IdleClipPath);
        AnimationClip baseMoveClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlayerAnimationAssetBootstrap.MovementClipPath);
        if (baseController == null || baseIdleClip == null || baseMoveClip == null)
        {
            throw new InvalidOperationException("[PlayerSkinAssetBootstrap] Base PlayerAnimator.controller or base Idle/Movement clips could not be loaded.");
        }

        Sprite coinSprite = LoadFirstSpriteAtPath(CoinIconAssetPath);
        Sprite gemSprite = LoadFirstSpriteAtPath(GemIconAssetPath);
        if (coinSprite == null || gemSprite == null)
        {
            throw new InvalidOperationException($"[PlayerSkinAssetBootstrap] Currency icons missing (Coin={coinSprite != null}, Gem={gemSprite != null}).");
        }

        // Make sure Unity has discovered any newly exported PNGs under Assets/Sprites/Entities/Skins/.
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var atlasTextures = new List<Texture2D>(SkinSpecs.Length * 2);
        var cosmeticDefinitions = new List<CosmeticDefinition>(SkinSpecs.Length);
        var shopItems = new List<ShopItemDefinition>(SkinSpecs.Length);

        for (int i = 0; i < SkinSpecs.Length; i++)
        {
            BioWeaponSkinSpec spec = SkinSpecs[i];
            string idleSheetPath = $"{SkinsSpritesFolder}/Player_{spec.AssetSuffix}_Idle.png";
            string moveSheetPath = $"{SkinsSpritesFolder}/Player_{spec.AssetSuffix}_Move.png";

            Sprite[] idleSprites = ConfigureAndLoadSlicedSheet(idleSheetPath, expectedFrameCount: 4);
            Sprite[] moveSprites = ConfigureAndLoadSlicedSheet(moveSheetPath, expectedFrameCount: 2);

            Texture2D idleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(idleSheetPath);
            Texture2D moveTex = AssetDatabase.LoadAssetAtPath<Texture2D>(moveSheetPath);
            if (idleTex != null) atlasTextures.Add(idleTex);
            if (moveTex != null) atlasTextures.Add(moveTex);

            int[] idleDurationsMs = ReadPixelsmithDurationsMs(Path.ChangeExtension(idleSheetPath, ".json"), new[] { 180, 140, 160, 140 });
            int[] moveDurationsMs = ReadPixelsmithDurationsMs(Path.ChangeExtension(moveSheetPath, ".json"), new[] { 80, 80 });

            string idleClipPath = $"{SkinsAnimationFolder}/Player_{spec.AssetSuffix}_Idle.anim";
            string moveClipPath = $"{SkinsAnimationFolder}/Player_{spec.AssetSuffix}_Move.anim";
            string overridePath = $"{SkinsAnimationFolder}/Player_{spec.AssetSuffix}_Override.overrideController";

            AnimationClip idleClip = CreateOrUpdateSpriteClip(idleClipPath, idleSprites, idleDurationsMs);
            AnimationClip moveClip = CreateOrUpdateSpriteClip(moveClipPath, moveSprites, moveDurationsMs);
            AnimatorOverrideController overrideController = CreateOrUpdateOverrideController(
                overridePath,
                baseController,
                baseIdleClip,
                idleClip,
                baseMoveClip,
                moveClip);

            string cosmeticAssetPath = $"{CosmeticsDataFolder}/Skin_{spec.AssetSuffix}.asset";
            CosmeticDefinition cosmetic = CreateOrUpdateCosmeticDefinition(
                cosmeticAssetPath,
                spec,
                idleSprites[0],
                overrideController,
                resetDesignerTuning);
            cosmeticDefinitions.Add(cosmetic);

            string shopAssetPath = $"{ShopItemsFolder}/ShopItem_Skin_{spec.AssetSuffix}.asset";
            ShopItemDefinition shopItem = CreateOrUpdateShopItem(
                shopAssetPath,
                spec,
                idleSprites[0],
                coinSprite,
                gemSprite,
                resetDesignerTuning);
            shopItems.Add(shopItem);
        }

        // Sync BOTH CosmeticDatabase_Main assets identically (Data & Resources).
        SyncCosmeticDatabase(DataCosmeticDatabasePath, cosmeticDefinitions);
        SyncCosmeticDatabase(ResourcesCosmeticDatabasePath, cosmeticDefinitions);

        // Register/preserve all 7 skin items inside ShopDatabase_Main without removing non-skin entries.
        SyncShopDatabase(ShopDatabasePath, shopItems);

        // Pack all 14 skin sheets into Gameplay_PixelArt.spriteatlasv2 idempotently.
        SyncGameplayPixelArtAtlas(GameplayPixelAtlasPath, atlasTextures);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Debug.Log($"[PlayerSkinAssetBootstrap] Successfully bootstrapped {cosmeticDefinitions.Count} bio-weapon skins, {atlasTextures.Count} sprite sheets & clips, {cosmeticDefinitions.Count} AnimatorOverrideControllers, dual CosmeticDatabases, ShopDatabase_Main, and Gameplay_PixelArt atlas.");
    }

    private static Sprite[] ConfigureAndLoadSlicedSheet(string textureAssetPath, int expectedFrameCount)
    {
        TextureImporter importer = AssetImporter.GetAtPath(textureAssetPath) as TextureImporter;
        if (importer == null)
        {
            throw new FileNotFoundException($"[PlayerSkinAssetBootstrap] TextureImporter not found for '{textureAssetPath}'.");
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        dataProvider.InitSpriteEditorDataProvider();

        SpriteRect[] existingRects = dataProvider.GetSpriteRects();
        var existingIdsByName = new Dictionary<string, GUID>(StringComparer.Ordinal);
        if (existingRects != null)
        {
            for (int i = 0; i < existingRects.Length; i++)
            {
                if (!string.IsNullOrEmpty(existingRects[i].name))
                {
                    existingIdsByName[existingRects[i].name] = existingRects[i].spriteID;
                }
            }
        }

        string baseName = Path.GetFileNameWithoutExtension(textureAssetPath);
        var rects = new SpriteRect[expectedFrameCount];
        for (int i = 0; i < expectedFrameCount; i++)
        {
            string sliceName = $"{baseName}_{i}";
            GUID spriteId = existingIdsByName.TryGetValue(sliceName, out GUID existingId) && !existingId.Empty()
                ? existingId
                : GUID.Generate();

            rects[i] = new SpriteRect
            {
                name = sliceName,
                spriteID = spriteId,
                rect = new Rect(i * CellSizePx, 0, CellSizePx, CellSizePx),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }

        dataProvider.SetSpriteRects(rects);
        dataProvider.Apply();
        importer.SaveAndReimport();

        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(textureAssetPath);
        var spriteByName = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is Sprite sprite)
            {
                spriteByName[sprite.name] = sprite;
            }
        }

        var orderedSprites = new Sprite[expectedFrameCount];
        for (int i = 0; i < expectedFrameCount; i++)
        {
            string sliceName = $"{baseName}_{i}";
            if (!spriteByName.TryGetValue(sliceName, out Sprite found) || found == null)
            {
                throw new InvalidOperationException($"[PlayerSkinAssetBootstrap] Expected sliced sprite '{sliceName}' missing in '{textureAssetPath}'.");
            }
            orderedSprites[i] = found;
        }

        return orderedSprites;
    }

    private static int[] ReadPixelsmithDurationsMs(string jsonAssetPath, int[] fallbackDurationsMs)
    {
        try
        {
            if (!File.Exists(jsonAssetPath))
                return fallbackDurationsMs;

            string raw = File.ReadAllText(jsonAssetPath);
            PixelsmithSheetDto dto = JsonUtility.FromJson<PixelsmithSheetDto>(raw);
            if (dto?.frames == null || dto.frames.Length != fallbackDurationsMs.Length)
                return fallbackDurationsMs;

            int[] result = new int[dto.frames.Length];
            for (int i = 0; i < dto.frames.Length; i++)
            {
                result[i] = dto.frames[i].duration > 0 ? dto.frames[i].duration : fallbackDurationsMs[i];
            }
            return result;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PlayerSkinAssetBootstrap] Falling back to default frame timings for '{jsonAssetPath}': {ex.Message}");
            return fallbackDurationsMs;
        }
    }

    private static AnimationClip CreateOrUpdateSpriteClip(string clipAssetPath, Sprite[] frames, int[] durationsMs)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipAssetPath);
        bool isNew = clip == null;
        if (isNew)
        {
            clip = new AnimationClip
            {
                name = Path.GetFileNameWithoutExtension(clipAssetPath)
            };
        }

        clip.frameRate = ClipSampleRate;

        // Clear any prior curves so repeated runs remain deterministic.
        clip.ClearCurves();

        var spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        var keyframes = new ObjectReferenceKeyframe[frames.Length];
        float cursorSeconds = 0f;
        for (int i = 0; i < frames.Length; i++)
        {
            keyframes[i] = new ObjectReferenceKeyframe
            {
                time = cursorSeconds,
                value = frames[i]
            };
            cursorSeconds += Mathf.Max(16, durationsMs[i]) * 0.001f;
        }

        AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keyframes);

        // Hold final frame duration cleanly across the full loop without duplicating m_Sprite keys.
        var enabledBinding = EditorCurveBinding.FloatCurve(string.Empty, typeof(SpriteRenderer), "m_Enabled");
        var holdCurve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(cursorSeconds, 1f));
        AnimationUtility.SetEditorCurve(clip, enabledBinding, holdCurve);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.stopTime = cursorSeconds;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew)
            AssetDatabase.CreateAsset(clip, clipAssetPath);
        else
            EditorUtility.SetDirty(clip);

        return clip;
    }

    private static AnimatorOverrideController CreateOrUpdateOverrideController(
        string overrideAssetPath,
        RuntimeAnimatorController baseController,
        AnimationClip baseIdleClip,
        AnimationClip skinIdleClip,
        AnimationClip baseMoveClip,
        AnimationClip skinMoveClip)
    {
        AnimatorOverrideController overrideCtrl = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overrideAssetPath);
        bool isNew = overrideCtrl == null;
        if (isNew)
        {
            overrideCtrl = new AnimatorOverrideController(baseController)
            {
                name = Path.GetFileNameWithoutExtension(overrideAssetPath)
            };
        }
        else
        {
            overrideCtrl.runtimeAnimatorController = baseController;
        }

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrideCtrl.GetOverrides(overrides);
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original == baseIdleClip)
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, skinIdleClip);
            }
            else if (original == baseMoveClip)
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, skinMoveClip);
            }
        }
        overrideCtrl.ApplyOverrides(overrides);

        if (isNew)
            AssetDatabase.CreateAsset(overrideCtrl, overrideAssetPath);
        else
            EditorUtility.SetDirty(overrideCtrl);

        return overrideCtrl;
    }

    private static CosmeticDefinition CreateOrUpdateCosmeticDefinition(
        string assetPath,
        BioWeaponSkinSpec spec,
        Sprite idlePreviewSprite,
        AnimatorOverrideController overrideController,
        bool resetDesignerTuning)
    {
        CosmeticDefinition def = AssetDatabase.LoadAssetAtPath<CosmeticDefinition>(assetPath);
        bool isNew = def == null;
        if (isNew)
        {
            def = ScriptableObject.CreateInstance<CosmeticDefinition>();
            def.name = Path.GetFileNameWithoutExtension(assetPath);
        }

        ApplySkinSpecToCosmetic(def, spec, idlePreviewSprite, overrideController, isNew, resetDesignerTuning);

        if (isNew)
            AssetDatabase.CreateAsset(def, assetPath);
        else
            EditorUtility.SetDirty(def);

        return def;
    }

    public static void ApplySkinSpecToCosmetic(
        CosmeticDefinition def,
        BioWeaponSkinSpec spec,
        Sprite idlePreviewSprite,
        AnimatorOverrideController overrideController,
        bool isNew,
        bool resetDesignerTuning)
    {
        if (def == null)
            throw new ArgumentNullException(nameof(def));

        bool applyDefaults = isNew || resetDesignerTuning;
        string displayName = applyDefaults || string.IsNullOrWhiteSpace(def.DisplayName) ? spec.DisplayName : def.DisplayName;
        string description = applyDefaults || string.IsNullOrWhiteSpace(def.Description) ? spec.Description : def.Description;
        bool overrideGlow = applyDefaults ? true : def.OverrideGlowColor;
        Color hdrGlowColor = applyDefaults ? spec.GlowColor : def.GlowColor;
        float hdrGlowIntensity = applyDefaults ? spec.GlowIntensity : def.GlowIntensity;

        def.Configure(
            id: spec.CosmeticId,
            nameLabel: displayName,
            desc: description,
            cosmeticCategory: CosmeticCategory.PlayerSkin,
            defaultUnlocked: applyDefaults ? false : def.IsDefaultUnlocked,
            previewIcon: idlePreviewSprite,
            skinSprite: idlePreviewSprite,
            tint: Color.white,
            animOverride: overrideController,
            overrideGlow: overrideGlow,
            hdrGlowColor: hdrGlowColor,
            hdrGlowIntensity: hdrGlowIntensity);
    }

    private static ShopItemDefinition CreateOrUpdateShopItem(
        string assetPath,
        BioWeaponSkinSpec spec,
        Sprite idlePreviewSprite,
        Sprite coinSprite,
        Sprite gemSprite,
        bool resetDesignerTuning)
    {
        ShopItemDefinition item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(assetPath);
        bool isNew = item == null;
        if (isNew)
        {
            item = ScriptableObject.CreateInstance<ShopItemDefinition>();
            item.name = Path.GetFileNameWithoutExtension(assetPath);
        }

        ApplySkinSpecToShopItem(item, spec, idlePreviewSprite, coinSprite, gemSprite, isNew, resetDesignerTuning);

        if (isNew)
            AssetDatabase.CreateAsset(item, assetPath);
        else
            EditorUtility.SetDirty(item);

        return item;
    }

    public static void ApplySkinSpecToShopItem(
        ShopItemDefinition item,
        BioWeaponSkinSpec spec,
        Sprite idlePreviewSprite,
        Sprite coinSprite,
        Sprite gemSprite,
        bool isNew,
        bool resetDesignerTuning)
    {
        if (item == null)
            throw new ArgumentNullException(nameof(item));

        bool applyDefaults = isNew || resetDesignerTuning;
        string title = applyDefaults || string.IsNullOrWhiteSpace(item.DisplayName) ? spec.ShopDisplayName : item.DisplayName;
        string description = applyDefaults || string.IsNullOrWhiteSpace(item.Description) ? spec.Description : item.Description;
        ShopCostType costType = applyDefaults ? spec.CostType : item.CostType;
        int costAmount = applyDefaults ? spec.CostAmount : item.CostAmount;
        string customPriceLabel = applyDefaults ? string.Empty : item.CustomCostText;
        Sprite defaultCurrencyIcon = costType == ShopCostType.Gems ? gemSprite : coinSprite;
        Sprite currencyIcon = applyDefaults || item.CostIcon == null ? defaultCurrencyIcon : item.CostIcon;

        item.Configure(
            id: spec.ShopItemId,
            title: title,
            desc: description,
            itemCategory: ShopItemCategory.Cosmetic,
            priceType: costType,
            priceAmount: costAmount,
            rewardItems: new[] { new RewardItem(RewardType.Cosmetic, 1, spec.CosmeticId) },
            oneTime: true,
            customPriceLabel: customPriceLabel,
            itemIcon: idlePreviewSprite,
            currencyIcon: currencyIcon,
            explicitTab: ShopTabCategory.Cosmetic);
    }

    private static void SyncCosmeticDatabase(string databaseAssetPath, List<CosmeticDefinition> skins)
    {
        CosmeticDatabase db = AssetDatabase.LoadAssetAtPath<CosmeticDatabase>(databaseAssetPath);
        bool isNew = db == null;
        if (isNew)
        {
            db = ScriptableObject.CreateInstance<CosmeticDatabase>();
            db.name = Path.GetFileNameWithoutExtension(databaseAssetPath);
        }

        MergeCosmeticDatabase(db, skins);

        if (isNew)
            AssetDatabase.CreateAsset(db, databaseAssetPath);
        else
            EditorUtility.SetDirty(db);
    }

    public static void MergeCosmeticDatabase(CosmeticDatabase db, IEnumerable<CosmeticDefinition> skins)
    {
        if (db == null)
            throw new ArgumentNullException(nameof(db));

        var merged = new List<CosmeticDefinition>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        if (db.Cosmetics != null)
        {
            for (int i = 0; i < db.Cosmetics.Count; i++)
            {
                CosmeticDefinition existing = db.Cosmetics[i];
                if (existing == null) continue;
                if (seenIds.Add(existing.CosmeticId))
                {
                    merged.Add(existing);
                }
            }
        }

        if (skins != null)
        {
            foreach (CosmeticDefinition skin in skins)
            {
                if (skin == null) continue;
                if (seenIds.Add(skin.CosmeticId))
                {
                    merged.Add(skin);
                }
            }
        }

        db.SetCosmetics(merged);
    }

    private static void SyncShopDatabase(string shopDatabasePath, List<ShopItemDefinition> skinShopItems)
    {
        ShopDatabase shopDb = AssetDatabase.LoadAssetAtPath<ShopDatabase>(shopDatabasePath);
        if (shopDb == null)
        {
            throw new FileNotFoundException($"[PlayerSkinAssetBootstrap] ShopDatabase_Main not found at '{shopDatabasePath}'.");
        }

        MergeShopDatabase(shopDb, skinShopItems);
        EditorUtility.SetDirty(shopDb);
    }

    public static void MergeShopDatabase(ShopDatabase shopDb, IEnumerable<ShopItemDefinition> skinShopItems)
    {
        if (shopDb == null)
            throw new ArgumentNullException(nameof(shopDb));

        var merged = new List<ShopItemDefinition>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        if (shopDb.Items != null)
        {
            for (int i = 0; i < shopDb.Items.Count; i++)
            {
                ShopItemDefinition existing = shopDb.Items[i];
                if (existing == null) continue;
                if (seenIds.Add(existing.ItemId))
                {
                    merged.Add(existing);
                }
            }
        }

        if (skinShopItems != null)
        {
            foreach (ShopItemDefinition skinItem in skinShopItems)
            {
                if (skinItem == null) continue;
                if (seenIds.Add(skinItem.ItemId))
                {
                    merged.Add(skinItem);
                }
            }
        }

        shopDb.SetItems(merged);
    }

    private static void SyncGameplayPixelArtAtlas(string atlasAssetPath, List<Texture2D> skinTextures)
    {
        SpriteAtlasAsset atlas = SpriteAtlasAsset.Load(atlasAssetPath);
        if (atlas == null)
        {
            Debug.LogWarning($"[PlayerSkinAssetBootstrap] SpriteAtlasAsset not found at '{atlasAssetPath}'; skipping atlas packing.");
            return;
        }

        var existingPackables = new HashSet<UnityEngine.Object>();
        var serializedAtlas = new SerializedObject(atlas);
        SerializedProperty packablesProp = serializedAtlas.FindProperty("m_ImporterData.packables");
        if (packablesProp != null && packablesProp.isArray)
        {
            for (int i = 0; i < packablesProp.arraySize; i++)
            {
                UnityEngine.Object obj = packablesProp.GetArrayElementAtIndex(i).objectReferenceValue;
                if (obj != null)
                {
                    existingPackables.Add(obj);
                }
            }
        }

        var toAdd = new List<UnityEngine.Object>();
        for (int i = 0; i < skinTextures.Count; i++)
        {
            Texture2D tex = skinTextures[i];
            if (tex != null && !existingPackables.Contains(tex))
            {
                toAdd.Add(tex);
                existingPackables.Add(tex);
            }
        }

        if (toAdd.Count > 0)
        {
            atlas.Add(toAdd.ToArray());
            SpriteAtlasAsset.Save(atlas, atlasAssetPath);
            AssetDatabase.ImportAsset(atlasAssetPath, ImportAssetOptions.ForceSynchronousImport);
        }
    }

    private static Sprite LoadFirstSpriteAtPath(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null)
            return direct;

        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is Sprite sprite)
                return sprite;
        }
        return null;
    }

    private static void EnsureFolderHierarchy(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string[] parts = folderPath.Replace('\\', '/').Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
