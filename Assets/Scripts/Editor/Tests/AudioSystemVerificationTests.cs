using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Verification tests for the Cyber-Retro 32x32px audio overhaul:
/// SoundConfig catalog completeness, Streaming music/ambient import settings,
/// Coin/Star prefab override cleanup, UIAudio suppression, and EntityAudio mechanic routing.
/// </summary>
public class AudioSystemVerificationTests
{
    private readonly List<UnityEngine.Object> trackedObjects = new List<UnityEngine.Object>();

    [SetUp]
    public void SetUp()
    {
        SoundManager.ResetStaticState();
        MusicManager.ResetStaticState();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = trackedObjects.Count - 1; i >= 0; i--)
        {
            if (trackedObjects[i] is GameObject go && go != null && !Application.isPlaying)
            {
                MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
                for (int b = 0; b < behaviours.Length; b++)
                {
                    MonoBehaviour mb = behaviours[b];
                    if (mb == null)
                        continue;

                    if (mb.enabled && mb.gameObject.activeInHierarchy)
                        TryInvokeMethod(mb, "OnDisable");

                    TryInvokeMethod(mb, "OnDestroy");
                }
            }

            if (trackedObjects[i] != null)
                UnityEngine.Object.DestroyImmediate(trackedObjects[i]);
        }
        trackedObjects.Clear();

        SoundManager.ResetStaticState();
        MusicManager.ResetStaticState();
    }

    private T Track<T>(T obj) where T : UnityEngine.Object
    {
        trackedObjects.Add(obj);
        return obj;
    }

    [Test]
    public void SoundConfig_All53Entries_HaveCyberRetroClipsWithinSfxLengthBudget()
    {
        SoundConfig cfg = AssetDatabase.LoadAssetAtPath<SoundConfig>("Assets/Data/Sound/SoundConfig.asset");
        Assert.IsNotNull(cfg, "Assets/Data/Sound/SoundConfig.asset must exist.");

        FieldInfo[] fields = typeof(SoundConfig).GetFields(BindingFlags.Public | BindingFlags.Instance);
        int entryCount = 0;

        for (int i = 0; i < fields.Length; i++)
        {
            if (fields[i].FieldType != typeof(SoundEntry))
                continue;

            entryCount++;
            var entry = (SoundEntry)fields[i].GetValue(cfg);
            Assert.IsTrue(entry.HasClips, $"SoundConfig.{fields[i].Name} must have at least one clip assigned.");

            for (int c = 0; c < entry.clips.Length; c++)
            {
                AudioClip clip = entry.clips[c];
                Assert.IsNotNull(clip, $"SoundConfig.{fields[i].Name}.clips[{c}] must not be null.");
                Assert.LessOrEqual(clip.length, 3.5f,
                    $"SFX clip '{clip.name}' on SoundConfig.{fields[i].Name} ({clip.length:F2}s) exceeds 3.5s SFX budget.");
            }
        }

        Assert.AreEqual(53, entryCount, "SoundConfig must expose all 53 Cyber-Retro SoundEntry slots.");

        // Distinct Power-Up entries
        Assert.AreNotSame(cfg.powerUpShield.clips[0], cfg.powerUpMagnet.clips[0]);
        Assert.AreNotSame(cfg.powerUpBreaker.clips[0], cfg.powerUpTeleport.clips[0]);
        Assert.AreNotSame(cfg.powerUpEchoPlace.clips[0], cfg.powerUpEchoReturn.clips[0]);
        Assert.AreNotSame(cfg.powerUpFreeze.clips[0], cfg.powerUpShieldBlock.clips[0]);
    }

    [Test]
    public void PersistentRoot_MusicAndAmbientClips_AreCyberTracksConfiguredAsStreaming()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PersistentRoot.DefaultPrefabAssetPath);
        Assert.IsNotNull(prefab, "PersistentRoot.prefab must exist.");

        MusicManager music = prefab.GetComponentInChildren<MusicManager>(true);
        Assert.IsNotNull(music, "PersistentRoot.prefab must include MusicManager.");

        var so = new SerializedObject(music);
        SerializedProperty entries = so.FindProperty("sceneMusicEntries");
        Assert.IsNotNull(entries);
        Assert.AreEqual(3, entries.arraySize);

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty el = entries.GetArrayElementAtIndex(i);
            string sceneName = el.FindPropertyRelative("sceneName").stringValue;
            var musicClip = el.FindPropertyRelative("musicClip").objectReferenceValue as AudioClip;
            var ambientClip = el.FindPropertyRelative("ambientClip").objectReferenceValue as AudioClip;

            Assert.IsNotNull(musicClip, $"Scene '{sceneName}' must have a musicClip assigned.");
            Assert.AreEqual(AudioClipLoadType.Streaming, musicClip.loadType,
                $"Music clip '{musicClip.name}' for '{sceneName}' must use Streaming LoadType.");

            if (ambientClip != null)
            {
                Assert.AreEqual(AudioClipLoadType.Streaming, ambientClip.loadType,
                    $"Ambient clip '{ambientClip.name}' for '{sceneName}' must use Streaming LoadType.");
            }
        }

        var runnerMusic = so.FindProperty("runnerMusicClip").objectReferenceValue as AudioClip;
        var runnerAmbient = so.FindProperty("runnerAmbientClip").objectReferenceValue as AudioClip;
        Assert.IsNotNull(runnerMusic, "MusicManager.runnerMusicClip must be assigned.");
        Assert.IsNotNull(runnerAmbient, "MusicManager.runnerAmbientClip must be assigned.");
        Assert.AreEqual(AudioClipLoadType.Streaming, runnerMusic.loadType);
        Assert.AreEqual(AudioClipLoadType.Streaming, runnerAmbient.loadType);
    }

    [Test]
    public void CoinAndStarPrefabs_DoNotOverrideCollectSfx_SoSoundConfigDrivesPickups()
    {
        GameObject coinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Interactive/Coin.prefab");
        GameObject starPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Interactive/Star.prefab");
        Assert.IsNotNull(coinPrefab);
        Assert.IsNotNull(starPrefab);

        Collectible coin = coinPrefab.GetComponent<Collectible>();
        Collectible star = starPrefab.GetComponent<Collectible>();
        Assert.IsNotNull(coin);
        Assert.IsNotNull(star);
        Assert.IsFalse(coin.HasCustomCollectSfx, "Coin.prefab must not override collectSfx so SoundConfig.coinCollect plays.");
        Assert.IsFalse(star.HasCustomCollectSfx, "Star.prefab must not override collectSfx so SoundConfig.starCollect plays.");
    }

    [Test]
    public void UIAudio_SuppressButtonClickSound_PreventsDuplicateClickWithoutBreakingManualPlay()
    {
        AudioClip clickClip = Track(AudioClip.Create("ClickClip", 2205, 1, 44100, false));
        AudioClip tabClip = Track(AudioClip.Create("TabClip", 2205, 1, 44100, false));

        SoundConfig cfg = ScriptableObject.CreateInstance<SoundConfig>();
        Track(cfg);
        cfg.buttonClick = new SoundEntry { clips = new[] { clickClip }, volume = 1f, minInterval = 0f };
        cfg.tabSwitch = new SoundEntry { clips = new[] { tabClip }, volume = 1f, minInterval = 0f };

        SoundManager sm = CreateTestSoundManager(cfg, out AudioSource[] voices);

        var btnGo = Track(new GameObject("TestTabBtn", typeof(RectTransform), typeof(Button), typeof(UIAudio)));
        var btn = btnGo.GetComponent<Button>();
        var uiAudio = btnGo.GetComponent<UIAudio>();
        InvokeMethod(uiAudio, "Awake");
        InvokeMethod(uiAudio, "OnEnable");

        btn.onClick.Invoke();
        Assert.AreEqual(1, CountVoicesWithClip(voices, clickClip),
            "Unsuppressed UIAudio button click must play buttonClick.");

        for (int i = 0; i < voices.Length; i++)
            voices[i].clip = null;
        sm.ResetPlaybackTracking();

        uiAudio.SuppressButtonClickSound(true);
        btn.onClick.Invoke();
        Assert.AreEqual(0, CountAssignedVoices(voices),
            "Suppressed UIAudio button click must not trigger duplicate SFX.");

        UIAudio.Play(UISoundType.TabSwitch);
        Assert.AreEqual(1, CountVoicesWithClip(voices, tabClip),
            "Manual UIAudio.Play(TabSwitch) must still play when button auto-click is suppressed.");
    }

    [Test]
    public void EntityAudio_RoutesNewMechanicsAndPowerUps_WithoutDoublePlayingVectorPad()
    {
        AudioClip wedgeClip = Track(AudioClip.Create("WedgeClip", 2205, 1, 44100, false));
        AudioClip padClip = Track(AudioClip.Create("PadClip", 2205, 1, 44100, false));
        AudioClip switchClip = Track(AudioClip.Create("SwitchClip", 2205, 1, 44100, false));
        AudioClip gateOpenClip = Track(AudioClip.Create("GateOpenClip", 2205, 1, 44100, false));
        AudioClip gateCloseClip = Track(AudioClip.Create("GateCloseClip", 2205, 1, 44100, false));
        AudioClip shieldBlockClip = Track(AudioClip.Create("ShieldBlockClip", 2205, 1, 44100, false));
        AudioClip echoReturnClip = Track(AudioClip.Create("EchoReturnClip", 2205, 1, 44100, false));

        SoundConfig cfg = ScriptableObject.CreateInstance<SoundConfig>();
        Track(cfg);
        cfg.wedgeRedirect = new SoundEntry { clips = new[] { wedgeClip }, volume = 1f, minInterval = 0f };
        cfg.vectorPadRedirect = new SoundEntry { clips = new[] { padClip }, volume = 1f, minInterval = 0f };
        cfg.circuitSwitchToggle = new SoundEntry { clips = new[] { switchClip }, volume = 1f, minInterval = 0f };
        cfg.energyGateOpen = new SoundEntry { clips = new[] { gateOpenClip }, volume = 1f, minInterval = 0f };
        cfg.energyGateClose = new SoundEntry { clips = new[] { gateCloseClip }, volume = 1f, minInterval = 0f };
        cfg.powerUpShieldBlock = new SoundEntry { clips = new[] { shieldBlockClip }, volume = 1f, minInterval = 0f };
        cfg.powerUpEchoReturn = new SoundEntry { clips = new[] { echoReturnClip }, volume = 1f, minInterval = 0f };

        CreateTestSoundManager(cfg, out AudioSource[] voices);

        var entityGo = Track(new GameObject("TestEntityAudio"));
        var entityAudio = entityGo.AddComponent<EntityAudio>();
        InvokeMethod(entityAudio, "Awake");
        InvokeMethod(entityAudio, "OnEnable");

        // 1. VectorPad + same-frame OnRedirected must ONLY play vectorPadRedirect (no wedgeRedirect overlap)
        var padGo = Track(new GameObject("TestVectorPad", typeof(BoxCollider2D), typeof(VectorPad)));
        var pad = padGo.GetComponent<VectorPad>();
        MethodInfo raiseTile = typeof(MazeTile).GetMethod("RaisePlayerInteracted", BindingFlags.Instance | BindingFlags.NonPublic);
        raiseTile.Invoke(pad, new object[] { InteractionKind.Deflect, Vector2.right });

        MethodInfo handleRedirected = typeof(EntityAudio).GetMethod("HandlePlayerRedirected", BindingFlags.Instance | BindingFlags.NonPublic);
        handleRedirected.Invoke(entityAudio, new object[] { Vector2.right });

        Assert.AreEqual(1, CountVoicesWithClip(voices, padClip), "VectorPad must play vectorPadRedirect.");
        Assert.AreEqual(0, CountVoicesWithClip(voices, wedgeClip), "Same-frame OnRedirected after VectorPad must not double-play wedgeRedirect.");
        Assert.AreEqual(1, CountAssignedVoices(voices), "Only one voice should be assigned after VectorPad + same-frame OnRedirected.");

        // 2. EnergyGate open/close
        var gateGo = Track(new GameObject("TestGate", typeof(BoxCollider2D), typeof(EnergyGate)));
        var gate = gateGo.GetComponent<EnergyGate>();
        gate.SetPowered(true);
        Assert.AreEqual(1, CountVoicesWithClip(voices, gateOpenClip), "Opening EnergyGate must play energyGateOpen.");

        gate.SetPowered(false);
        Assert.AreEqual(1, CountVoicesWithClip(voices, gateCloseClip), "Closing EnergyGate must play energyGateClose.");

        // 3. CircuitSwitch toggle
        var switchGo = Track(new GameObject("TestSwitch", typeof(BoxCollider2D), typeof(CircuitSwitch)));
        var sw = switchGo.GetComponent<CircuitSwitch>();
        raiseTile.Invoke(sw, new object[] { InteractionKind.Switch, Vector2.up });
        Assert.AreEqual(1, CountVoicesWithClip(voices, switchClip), "CircuitSwitch must play circuitSwitchToggle.");

        // 4. Shield Block & Echo Return
        InvokeMethod(entityAudio, "HandleShieldBlocked");
        Assert.AreEqual(1, CountVoicesWithClip(voices, shieldBlockClip), "HandleShieldBlocked must play powerUpShieldBlock.");

        InvokeMethod(entityAudio, "HandleEchoReturned");
        Assert.AreEqual(1, CountVoicesWithClip(voices, echoReturnClip), "HandleEchoReturned must play powerUpEchoReturn.");
    }

    private SoundManager CreateTestSoundManager(SoundConfig cfg, out AudioSource[] voices)
    {
        var smGo = Track(new GameObject("TestSoundManager"));
        var poolGo = Track(new GameObject("Pool"));
        poolGo.transform.SetParent(smGo.transform, false);

        voices = new AudioSource[6];
        for (int i = 0; i < voices.Length; i++)
        {
            var vGo = Track(new GameObject($"Voice_{i}"));
            vGo.transform.SetParent(poolGo.transform, false);
            voices[i] = vGo.AddComponent<AudioSource>();
        }

        var sm = smGo.AddComponent<SoundManager>();
        SetPrivateField(sm, "soundConfig", cfg);
        SetPrivateField(sm, "poolContainer", poolGo.transform);
        SetPrivateField(sm, "fallbackAudioSource", voices[0]);

        sm.RegisterSingletonInstance();
        sm.InitializeService();
        return sm;
    }

    private static int CountVoicesWithClip(AudioSource[] voices, AudioClip clip)
    {
        int count = 0;
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] != null && voices[i].clip == clip)
                count++;
        }
        return count;
    }

    private static int CountAssignedVoices(AudioSource[] voices)
    {
        int count = 0;
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] != null && voices[i].clip != null)
                count++;
        }
        return count;
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static void InvokeMethod(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(method, $"Method '{methodName}' not found on {target.GetType().Name}.");
        method.Invoke(target, null);
    }

    private static void TryInvokeMethod(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        method?.Invoke(target, null);
    }
}
