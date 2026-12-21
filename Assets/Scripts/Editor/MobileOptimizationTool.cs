using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// Idempotent Phase 4 Android mobile optimization tool for Xevyra (pixel-art safe):
///   1. Generates pixel-exact RGBA32 SpriteAtlases (Point filter, Padding=4, no TightPacking/Rotation)
///      for UI and Gameplay pixel-art sprites (&lt;= 512px) to collapse draw calls.
///   2. Applies Android ASTC 4x4 overrides and sane MaxTextureSize caps ONLY to large textures (&gt; 256px).
///   3. Optimizes all active SFX AudioClips referenced by <c>SoundConfig.asset</c> to Mono
///      with size-bucketed Android load/compression settings (ADPCM &lt; 200KB, CompressedInMemory Vorbis &gt;= 200KB).
/// Never modifies any Scene (.unity) or UI Prefab.
/// </summary>
public static class MobileOptimizationTool
{
    public const string AtlasDirectory = "Assets/Sprites/Atlases";
    public const string UiAtlasPath = "Assets/Sprites/Atlases/UI_PixelArt.spriteatlasv2";
    public const string GameplayAtlasPath = "Assets/Sprites/Atlases/Gameplay_PixelArt.spriteatlasv2";
    public const string SoundConfigPath = "Assets/Data/Sound/SoundConfig.asset";

    private const long SmallSfxThresholdBytes = 200L * 1024L;
    private const int AtlasMaxSpriteEdgePx = 512;
    private const int LargeTextureThresholdPx = 256;

    [MenuItem("Tools/Xevyra/Apply Phase 4 Mobile Optimizations")]
    public static void ApplyAllFromMenu()
    {
        string summary = ApplyAll();
        Debug.Log($"[MobileOptimizationTool] {summary}");
    }

    public static string ApplyAll()
    {
        int sfxUpdated = OptimizeActiveSfxInSoundConfig();
        int texUpdated = OptimizeLargeTexturesForAndroid();
        int atlasesCreatedOrUpdated = BuildPixelArtSpriteAtlases();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return $"Done — ActiveSFX updated: {sfxUpdated}, LargeTextures updated: {texUpdated}, Atlases written: {atlasesCreatedOrUpdated}.";
    }

    public static string BuildAuditReport()
    {
        var uiAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(UiAtlasPath);
        var gpAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(GameplayAtlasPath);
        HashSet<string> sfx = CollectActiveSfxPaths();
        int mono = 0, androidOvr = 0, adpcm = 0, vorbis = 0;
        foreach (string p in sfx)
        {
            if (AssetImporter.GetAtPath(p) is AudioImporter imp)
            {
                if (imp.forceToMono) mono++;
                if (imp.ContainsSampleSettingsOverride("Android"))
                {
                    androidOvr++;
                    var s = imp.GetOverrideSampleSettings("Android");
                    if (s.compressionFormat == AudioCompressionFormat.ADPCM) adpcm++;
                    else if (s.compressionFormat == AudioCompressionFormat.Vorbis) vorbis++;
                }
            }
        }

        int largePngAstc = 0;
        string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Sprites" });
        for (int i = 0; i < texGuids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(texGuids[i]);
            if (!p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            if (AssetImporter.GetAtPath(p) is TextureImporter ti)
            {
                ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                if (Mathf.Max(w, h) > LargeTextureThresholdPx)
                {
                    var android = ti.GetPlatformTextureSettings("Android");
                    if (android.overridden && android.format == TextureImporterFormat.ASTC_4x4)
                        largePngAstc++;
                }
            }
        }

        int uiPackCount = uiAtlas != null ? uiAtlas.spriteCount : -1;
        int gpPackCount = gpAtlas != null ? gpAtlas.spriteCount : -1;
        return $"UI_PixelArt(sprites={uiPackCount}), Gameplay_PixelArt(sprites={gpPackCount}), LargePNG_ASTC4x4={largePngAstc}, ActiveSFX(total={sfx.Count}, mono={mono}, androidOvr={androidOvr}, ADPCM={adpcm}, Vorbis={vorbis})";
    }

    public static HashSet<string> CollectActiveSfxPaths()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var soundConfig = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SoundConfigPath);
        if (soundConfig == null)
            return paths;

        var so = new SerializedObject(soundConfig);
        SerializedProperty iter = so.GetIterator();
        bool enterChildren = true;
        while (iter.NextVisible(enterChildren))
        {
            enterChildren = true;
            if (iter.propertyType != SerializedPropertyType.ObjectReference)
                continue;

            if (iter.objectReferenceValue is AudioClip clip)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path);
            }
        }

        return paths;
    }

    public static int OptimizeActiveSfxInSoundConfig()
    {
        HashSet<string> sfxPaths = CollectActiveSfxPaths();
        if (sfxPaths.Count == 0)
            return 0;

        int updated = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string assetPath in sfxPaths)
            {
                var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                if (importer == null)
                    continue;

                string fullPath = Path.GetFullPath(assetPath);
                long fileBytes = File.Exists(fullPath) ? new FileInfo(fullPath).Length : 0L;
                bool isLargeSfx = fileBytes >= SmallSfxThresholdBytes;
                string lowerName = Path.GetFileName(assetPath).ToLowerInvariant();
                bool keepHigherSampleRate = isLargeSfx && (lowerName.Contains("complete") || lowerName.Contains("defeated") || lowerName.Contains("victory"));

                AudioImporterSampleSettings desired = new AudioImporterSampleSettings
                {
                    loadType = isLargeSfx ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                    compressionFormat = isLargeSfx ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM,
                    quality = 0.7f,
                    sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
                    sampleRateOverride = keepHigherSampleRate ? 44100u : 22050u,
                    preloadAudioData = true
                };

                bool changed = false;
                if (!importer.forceToMono)
                {
                    importer.forceToMono = true;
                    changed = true;
                }

                AudioImporterSampleSettings currentAndroid = importer.GetOverrideSampleSettings("Android");
                bool androidAlreadyMatches =
                    importer.ContainsSampleSettingsOverride("Android") &&
                    currentAndroid.loadType == desired.loadType &&
                    currentAndroid.compressionFormat == desired.compressionFormat &&
                    currentAndroid.sampleRateSetting == desired.sampleRateSetting &&
                    currentAndroid.sampleRateOverride == desired.sampleRateOverride &&
                    (!isLargeSfx || Mathf.Abs(currentAndroid.quality - desired.quality) < 0.01f);

                if (!androidAlreadyMatches)
                {
                    importer.SetOverrideSampleSettings("Android", desired);
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    updated++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        return updated;
    }

    public static int OptimizeLargeTexturesForAndroid()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Sprites" });
        int updated = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (path.IndexOf("Coupon by craftpix", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                    continue;

                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                int maxEdge = Mathf.Max(width, height);
                if (maxEdge <= LargeTextureThresholdPx)
                    continue;

                string fileName = Path.GetFileName(path);
                int targetMaxSize;
                if (string.Equals(fileName, "google.png", StringComparison.OrdinalIgnoreCase))
                    targetMaxSize = 256;
                else if (string.Equals(fileName, "Scan Loading.png", StringComparison.OrdinalIgnoreCase))
                    targetMaxSize = 4096;
                else if (maxEdge > 512)
                    targetMaxSize = 1024;
                else
                    targetMaxSize = 512;

                bool changed = false;
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }
                if (importer.isReadable)
                {
                    importer.isReadable = false;
                    changed = true;
                }

                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                if (!android.overridden ||
                    android.format != TextureImporterFormat.ASTC_4x4 ||
                    android.maxTextureSize != targetMaxSize)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.maxTextureSize = targetMaxSize;
                    android.format = TextureImporterFormat.ASTC_4x4;
                    android.textureCompression = TextureImporterCompression.Compressed;
                    importer.SetPlatformTextureSettings(android);
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    updated++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        return updated;
    }

    public static int BuildPixelArtSpriteAtlases()
    {
        if (!AssetDatabase.IsValidFolder(AtlasDirectory))
            AssetDatabase.CreateFolder("Assets/Sprites", "Atlases");

        var uiPackables = CollectSmallSprites(new[] { "Assets/Sprites/UI" });
        var gameplayPackables = CollectSmallSprites(new[]
        {
            "Assets/Sprites/Tilemap",
            "Assets/Sprites/Environment",
            "Assets/Sprites/Items",
            "Assets/Sprites/Entities",
            "Assets/Sprites/Gameplay",
            "Assets/Sprites/VFX"
        });

        WritePixelArtAtlas(UiAtlasPath, uiPackables);
        WritePixelArtAtlas(GameplayAtlasPath, gameplayPackables);
        return 2;
    }

    private static UnityEngine.Object[] CollectSmallSprites(string[] searchFolders)
    {
        var validFolders = new List<string>();
        foreach (string folder in searchFolders)
        {
            if (AssetDatabase.IsValidFolder(folder))
                validFolders.Add(folder);
        }

        if (validFolders.Count == 0)
            return Array.Empty<UnityEngine.Object>();

        var result = new List<UnityEngine.Object>();
        var visitedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string[] allGuids = AssetDatabase.FindAssets(string.Empty, validFolders.ToArray());
        for (int i = 0; i < allGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(allGuids[i]);
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                continue;
            if (path.StartsWith(AtlasDirectory, StringComparison.OrdinalIgnoreCase))
                continue;
            if (path.IndexOf("Coupon by craftpix", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            if (!visitedPaths.Add(path))
                continue;

            if (AssetImporter.GetAtPath(path) is TextureImporter texImporter)
            {
                if (texImporter.textureType != TextureImporterType.Sprite)
                    continue;

                texImporter.GetSourceTextureWidthAndHeight(out int w, out int h);
                if (Mathf.Max(w, h) > AtlasMaxSpriteEdgePx)
                    continue;

                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null)
                    result.Add(tex);
            }
            else if (path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ase", StringComparison.OrdinalIgnoreCase))
            {
                // .aseprite files import as GameObject main asset with Sprite sub-assets
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int j = 0; j < subAssets.Length; j++)
                {
                    if (subAssets[j] is Sprite sprite && sprite.texture != null)
                    {
                        if (Mathf.Max(sprite.texture.width, sprite.texture.height) <= AtlasMaxSpriteEdgePx)
                            result.Add(sprite);
                    }
                }
            }
        }

        return result.ToArray();
    }

    private static void WritePixelArtAtlas(string atlasPath, UnityEngine.Object[] packables)
    {
        var atlas = new SpriteAtlasAsset();
        if (packables != null && packables.Length > 0)
            atlas.Add(packables);

        SpriteAtlasAsset.Save(atlas, atlasPath);
        AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);

        if (AssetImporter.GetAtPath(atlasPath) is SpriteAtlasImporter importer)
        {
            importer.includeInBuild = true;
            importer.packingSettings = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = false,
                padding = 4
            };
            importer.textureSettings = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Point
            };
            importer.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.RGBA32,
                textureCompression = TextureImporterCompression.Uncompressed
            });
            importer.SaveAndReimport();
        }
    }
}
