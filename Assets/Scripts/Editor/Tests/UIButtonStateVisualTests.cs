using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

[TestFixture]
public class UIButtonStateVisualTests
{
    private sealed class StubUIPanel : MonoBehaviour, IUIPanel
    {
        public void Show() => gameObject.SetActive(true);
        public void Hide() => gameObject.SetActive(false);
    }

    private readonly List<Object> createdObjects = new List<Object>();
    private readonly List<MonoBehaviour> lifecycleComponents = new List<MonoBehaviour>();

    [TearDown]
    public void TearDown()
    {
        for (int i = lifecycleComponents.Count - 1; i >= 0; i--)
        {
            MonoBehaviour comp = lifecycleComponents[i];
            if (comp != null)
            {
                InvokeLifecycle(comp, "OnDisable");
                InvokeLifecycle(comp, "OnDestroy");
            }
        }
        lifecycleComponents.Clear();

        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
                Object.DestroyImmediate(createdObjects[i]);
        }
        createdObjects.Clear();
    }

    [Test]
    public void SetSelected_SwapsTwoSpritesAndTogglesOptionalLabel()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual visual = CreateVisualButton(
            "EquipBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image bgImage,
            out UnityEngine.UI.Image iconImage,
            out GameObject labelGo);

        int changedCount = 0;
        bool lastChangedValue = false;
        visual.OnSelectionChanged += value =>
        {
            changedCount++;
            lastChangedValue = value;
        };

        visual.SetSelected(true);
        Assert.IsTrue(visual.IsSelected);
        Assert.AreSame(bgSelected, bgImage.sprite);
        Assert.AreSame(iconSelected, iconImage.sprite);
        Assert.IsTrue(labelGo.activeSelf);
        Assert.AreEqual(1, changedCount);
        Assert.IsTrue(lastChangedValue);

        // Idempotent repeat call must not re-fire event.
        visual.SetSelected(true);
        Assert.AreEqual(1, changedCount);

        visual.SetSelected(false);
        Assert.IsFalse(visual.IsSelected);
        Assert.AreSame(bgNormal, bgImage.sprite);
        Assert.AreSame(iconNormal, iconImage.sprite);
        Assert.IsFalse(labelGo.activeSelf);
        Assert.AreEqual(2, changedCount);
        Assert.IsFalse(lastChangedValue);
    }

    [Test]
    public void SetSelected_FirstCallFalse_HidesInitiallyActiveLabelAndAppliesNormalSprites()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        GameObject root = CreateGameObject("InitialFalseBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", bgSelected);
        UnityEngine.UI.Image iconImage = CreateChildImage(root.transform, "Icon", iconSelected);
        GameObject labelGo = CreateChildObject(root.transform, "Label", active: true);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[]
            {
                (bgImage, bgNormal, bgSelected, false),
                (iconImage, iconNormal, iconSelected, false)
            },
            labelGo);

        // Invoke SetSelected(false) before any prior selection.
        visual.SetSelected(false);

        Assert.IsFalse(visual.IsSelected);
        Assert.AreSame(bgNormal, bgImage.sprite);
        Assert.AreSame(iconNormal, iconImage.sprite);
        Assert.IsFalse(labelGo.activeSelf);
    }

    [Test]
    public void SetSelected_OmittedNormalSprite_CapturesInitialSpriteAndRestoresOnDeselect()
    {
        Sprite initialBg = CreateSprite(16, 16);
        Sprite selectedBg = CreateSprite(16, 16);
        Sprite initialIcon = CreateSprite(16, 16);
        Sprite selectedIcon = CreateSprite(16, 16);

        GameObject root = CreateGameObject("FallbackNormalBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", initialBg);
        UnityEngine.UI.Image iconImage = CreateChildImage(root.transform, "Icon", initialIcon);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[]
            {
                (bgImage, (Sprite)null, selectedBg, false),
                (iconImage, (Sprite)null, selectedIcon, false)
            },
            selectedLabel: null);
        ActivateWithLifecycle(root, visual);

        visual.SetSelected(true);
        Assert.AreSame(selectedBg, bgImage.sprite);
        Assert.AreSame(selectedIcon, iconImage.sprite);

        visual.SetSelected(false);
        Assert.AreSame(initialBg, bgImage.sprite);
        Assert.AreSame(initialIcon, iconImage.sprite);
    }

    [Test]
    public void SetSelected_NullOptionalLabel_WorksWithoutError()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual visual = CreateVisualButton(
            "NoLabelBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: false,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image bgImage,
            out UnityEngine.UI.Image iconImage,
            out GameObject labelGo);

        Assert.IsNull(labelGo);
        Assert.DoesNotThrow(() => visual.SetSelected(true));
        Assert.AreSame(bgSelected, bgImage.sprite);
        Assert.AreSame(iconSelected, iconImage.sprite);

        Assert.DoesNotThrow(() => visual.SetSelected(false));
        Assert.AreSame(bgNormal, bgImage.sprite);
        Assert.AreSame(iconNormal, iconImage.sprite);
    }

    [Test]
    public void SetSelected_SelfAssignedLabelOrPanel_NeverDeactivatesButton()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);

        GameObject root = CreateGameObject("SelfGuardBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", bgNormal);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (bgImage, bgNormal, bgSelected, false) },
            selectedLabel: root,
            targetPanel: root);
        ActivateWithLifecycle(root, visual);

        visual.SetSelected(false);
        Assert.IsTrue(root.activeSelf);

        visual.SetSelected(true);
        Assert.IsTrue(root.activeSelf);

        visual.SyncFromObservedSources();
        Assert.IsTrue(root.activeSelf);
    }

    [Test]
    public void SetSelected_SlicedBackground_PreservesSizeDeltaAndColorWhenSetNativeSizeFalse()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(64, 32);

        GameObject root = CreateGameObject("SlicedBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", bgNormal);
        bgImage.type = UnityEngine.UI.Image.Type.Sliced;
        bgImage.color = Color.white;
        bgImage.rectTransform.sizeDelta = new Vector2(400f, 140f);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (bgImage, bgNormal, bgSelected, false) },
            selectedLabel: null);
        ActivateWithLifecycle(root, visual);

        visual.SetSelected(true);
        Assert.AreSame(bgSelected, bgImage.sprite);
        Assert.AreEqual(new Vector2(400f, 140f), bgImage.rectTransform.sizeDelta);
        Assert.AreEqual(Color.white, bgImage.color);

        visual.SetSelected(false);
        Assert.AreSame(bgNormal, bgImage.sprite);
        Assert.AreEqual(new Vector2(400f, 140f), bgImage.rectTransform.sizeDelta);
        Assert.AreEqual(Color.white, bgImage.color);
    }

    [Test]
    public void SetSelected_SetNativeSizeTrue_AppliesSpriteNativeSize()
    {
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(48, 24);

        GameObject root = CreateGameObject("NativeSizeBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image iconImage = CreateChildImage(root.transform, "Icon", iconNormal);
        iconImage.rectTransform.sizeDelta = new Vector2(100f, 100f);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (iconImage, iconNormal, iconSelected, true) },
            selectedLabel: null);
        ActivateWithLifecycle(root, visual);

        visual.SetSelected(true);
        Assert.AreEqual(new Vector2(48f, 24f), iconImage.rectTransform.sizeDelta);

        visual.SetSelected(false);
        Assert.AreEqual(new Vector2(16f, 16f), iconImage.rectTransform.sizeDelta);
    }

    [Test]
    public void TargetPanel_InitiallyInactive_AutoSyncsOnEnableDisable_SharesSingleRelay_AndCleansUpOnDestroy()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        GameObject panel = CreateGameObject("UpUI", active: false);

        UIButtonStateVisual visualA = CreateVisualButton(
            "UpBtnA",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image bgA,
            out UnityEngine.UI.Image iconA,
            out GameObject labelA,
            targetPanel: panel);

        UIButtonStateVisual visualB = CreateVisualButton(
            "UpBtnB",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image bgB,
            out UnityEngine.UI.Image _,
            out GameObject labelB,
            targetPanel: panel);

        // Two watchers must share a single relay component.
        UIPanelVisibilityRelay[] relays = panel.GetComponents<UIPanelVisibilityRelay>();
        Assert.AreEqual(1, relays.Length);
        Assert.IsFalse(visualA.IsSelected);
        Assert.IsFalse(visualB.IsSelected);
        Assert.IsFalse(labelA.activeSelf);
        Assert.IsFalse(labelB.activeSelf);

        SetPanelActiveWithRelay(panel, relays[0], true);
        Assert.IsTrue(visualA.IsSelected);
        Assert.IsTrue(visualB.IsSelected);
        Assert.AreSame(bgSelected, bgA.sprite);
        Assert.AreSame(iconSelected, iconA.sprite);
        Assert.AreSame(bgSelected, bgB.sprite);
        Assert.IsTrue(labelA.activeSelf);
        Assert.IsTrue(labelB.activeSelf);

        // Destroy one watcher before toggling panel off — must not throw.
        InvokeLifecycle(visualB, "OnDisable");
        InvokeLifecycle(visualB, "OnDestroy");
        Object.DestroyImmediate(visualB.gameObject);
        Assert.DoesNotThrow(() => SetPanelActiveWithRelay(panel, relays[0], false));
        Assert.IsFalse(visualA.IsSelected);
        Assert.AreSame(bgNormal, bgA.sprite);
        Assert.AreSame(iconNormal, iconA.sprite);
        Assert.IsFalse(labelA.activeSelf);
    }

    [Test]
    public void TargetPanelType_SyncsWithUIManagerScreenEvents()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        GameObject powerupsPanelGo = CreateGameObject("PowerupOverlayStub", active: false);
        powerupsPanelGo.AddComponent<StubUIPanel>();
        GameObject mapPanelGo = CreateGameObject("MapOverlayStub", active: false);
        mapPanelGo.AddComponent<StubUIPanel>();

        GameObject uiMgrGo = CreateGameObject("TestUIManager", active: false);
        UIManager uiManager = uiMgrGo.AddComponent<UIManager>();
        SerializedObject mgrSo = new SerializedObject(uiManager);
        SerializedProperty mappings = mgrSo.FindProperty("panelMappings");
        mappings.arraySize = 2;
        SetMapping(mappings.GetArrayElementAtIndex(0), UIPanelType.Powerups, powerupsPanelGo);
        SetMapping(mappings.GetArrayElementAtIndex(1), UIPanelType.Map, mapPanelGo);
        mgrSo.ApplyModifiedPropertiesWithoutUndo();
        ActivateWithLifecycle(uiMgrGo, uiManager);

        UIButtonStateVisual visual = CreateVisualButton(
            "PowerupsTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image bgImage,
            out UnityEngine.UI.Image iconImage,
            out GameObject labelGo,
            targetPanelType: UIPanelType.Powerups);

        Assert.IsFalse(visual.IsSelected);
        Assert.IsFalse(labelGo.activeSelf);

        uiManager.OpenPanel(UIPanelType.Powerups);
        Assert.IsTrue(visual.IsSelected);
        Assert.AreSame(bgSelected, bgImage.sprite);
        Assert.AreSame(iconSelected, iconImage.sprite);
        Assert.IsTrue(labelGo.activeSelf);

        uiManager.OpenPanel(UIPanelType.Map);
        Assert.IsFalse(visual.IsSelected);
        Assert.AreSame(bgNormal, bgImage.sprite);
        Assert.AreSame(iconNormal, iconImage.sprite);
        Assert.IsFalse(labelGo.activeSelf);
    }

    [Test]
    public void SelectOnClick_WhenEnabled_SelectsButtonOnClick_AndWhenDisabled_DoesNotChangeState()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual clickEnabled = CreateVisualButton(
            "ClickEnabledBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button btnEnabled,
            out UnityEngine.UI.Image bgEnabled,
            out UnityEngine.UI.Image _,
            out GameObject labelEnabled,
            selectOnClick: true);

        UIButtonStateVisual clickDisabled = CreateVisualButton(
            "ClickDisabledBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button btnDisabled,
            out UnityEngine.UI.Image bgDisabled,
            out UnityEngine.UI.Image _,
            out GameObject labelDisabled,
            selectOnClick: false);

        Assert.IsFalse(clickEnabled.IsSelected);
        btnEnabled.onClick.Invoke();
        Assert.IsTrue(clickEnabled.IsSelected);
        Assert.AreSame(bgSelected, bgEnabled.sprite);
        Assert.IsTrue(labelEnabled.activeSelf);

        Assert.IsFalse(clickDisabled.IsSelected);
        btnDisabled.onClick.Invoke();
        Assert.IsFalse(clickDisabled.IsSelected);
        Assert.AreSame(bgNormal, bgDisabled.sprite);
        Assert.IsFalse(labelDisabled.activeSelf);
    }

    [Test]
    public void PowerupPanelUI_SelectTab_UpdatesAttachedButtonStateVisualsAndLabels()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual equipVisual = CreateVisualButton(
            "EquipBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button equipBtn,
            out UnityEngine.UI.Image equipBg,
            out UnityEngine.UI.Image equipIcon,
            out GameObject equipLabel);

        UIButtonStateVisual upVisual = CreateVisualButton(
            "UpBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button upBtn,
            out UnityEngine.UI.Image upBg,
            out UnityEngine.UI.Image upIcon,
            out GameObject upLabel);

        GameObject equipRoot = CreateGameObject("EquipUI", active: false);
        GameObject upRoot = CreateGameObject("UpUI", active: false);

        GameObject panelGo = CreateGameObject("PowerupOverlay", active: false);
        PowerupPanelUI panel = panelGo.AddComponent<PowerupPanelUI>();
        SerializedObject so = new SerializedObject(panel);
        so.FindProperty("equipTabButton").objectReferenceValue = equipBtn;
        so.FindProperty("upTabButton").objectReferenceValue = upBtn;
        so.FindProperty("equipRoot").objectReferenceValue = equipRoot;
        so.FindProperty("upRoot").objectReferenceValue = upRoot;
        so.ApplyModifiedPropertiesWithoutUndo();
        panelGo.SetActive(true);

        panel.SelectTab(PowerupPanelUI.PowerupTab.Equip, playSound: false);
        Assert.IsTrue(equipVisual.IsSelected);
        Assert.AreSame(bgSelected, equipBg.sprite);
        Assert.AreSame(iconSelected, equipIcon.sprite);
        Assert.IsTrue(equipLabel.activeSelf);
        Assert.IsFalse(upVisual.IsSelected);
        Assert.AreSame(bgNormal, upBg.sprite);
        Assert.AreSame(iconNormal, upIcon.sprite);
        Assert.IsFalse(upLabel.activeSelf);

        panel.SelectTab(PowerupPanelUI.PowerupTab.Up, playSound: false);
        Assert.IsFalse(equipVisual.IsSelected);
        Assert.AreSame(bgNormal, equipBg.sprite);
        Assert.AreSame(iconNormal, equipIcon.sprite);
        Assert.IsFalse(equipLabel.activeSelf);
        Assert.IsTrue(upVisual.IsSelected);
        Assert.AreSame(bgSelected, upBg.sprite);
        Assert.AreSame(iconSelected, upIcon.sprite);
        Assert.IsTrue(upLabel.activeSelf);
    }

    [Test]
    public void MainMenuUI_UpdateTabVisuals_UpdatesAttachedButtonStateVisuals()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual mapVisual = CreateVisualButton(
            "MapTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button mapBtn,
            out UnityEngine.UI.Image mapBg,
            out UnityEngine.UI.Image _,
            out GameObject mapLabel);

        UIButtonStateVisual powerupsVisual = CreateVisualButton(
            "PowerupsTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button powerupsBtn,
            out UnityEngine.UI.Image powerupsBg,
            out UnityEngine.UI.Image _,
            out GameObject powerupsLabel);

        GameObject menuGo = CreateGameObject("MainMenuPanel", active: false);
        MainMenuUI menu = menuGo.AddComponent<MainMenuUI>();
        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("mapTabButton").objectReferenceValue = mapBtn;
        so.FindProperty("powerupsTabButton").objectReferenceValue = powerupsBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
        menuGo.SetActive(true);

        // Default currentTab is Tab.Map.
        InvokeLifecycle(menu, "UpdateTabVisuals");
        Assert.IsTrue(mapVisual.IsSelected);
        Assert.AreSame(bgSelected, mapBg.sprite);
        Assert.IsTrue(mapLabel.activeSelf);
        Assert.IsFalse(powerupsVisual.IsSelected);
        Assert.AreSame(bgNormal, powerupsBg.sprite);
        Assert.IsFalse(powerupsLabel.activeSelf);

        // Switch currentTab to Tab.Powerups and refresh tab visuals.
        FieldInfo currentTabField = typeof(MainMenuUI).GetField("currentTab", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(currentTabField);
        object powerupsEnumValue = System.Enum.Parse(currentTabField.FieldType, "Powerups");
        currentTabField.SetValue(menu, powerupsEnumValue);
        InvokeLifecycle(menu, "UpdateTabVisuals");

        Assert.IsFalse(mapVisual.IsSelected);
        Assert.AreSame(bgNormal, mapBg.sprite);
        Assert.IsFalse(mapLabel.activeSelf);
        Assert.IsTrue(powerupsVisual.IsSelected);
        Assert.AreSame(bgSelected, powerupsBg.sprite);
        Assert.IsTrue(powerupsLabel.activeSelf);
    }

    [Test]
    public void MainMenuUI_UpdateTabVisuals_ScalesSelectedTabInPlace_WithoutShiftingLayoutSiblings()
    {
        GameObject canvasGo = CreateGameObject("TabLayoutCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(1080f, 1920f);

        GameObject tabBarGo = new GameObject("TabBar", typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup));
        tabBarGo.transform.SetParent(canvasGo.transform, false);
        RectTransform tabBarRect = tabBarGo.GetComponent<RectTransform>();
        tabBarRect.anchorMin = new Vector2(0f, 0f);
        tabBarRect.anchorMax = new Vector2(1f, 0f);
        tabBarRect.pivot = new Vector2(0.5f, 0f);
        tabBarRect.sizeDelta = new Vector2(0f, 250f);

        var hlg = tabBarGo.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 0f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childScaleWidth = false;
        hlg.childScaleHeight = false;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        UnityEngine.UI.Button CreateTabButton(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(tabBarGo.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(150f, 150f);
            rt.pivot = new Vector2(0.5f, 0f);
            return go.GetComponent<UnityEngine.UI.Button>();
        }

        UnityEngine.UI.Button powerupsBtn = CreateTabButton("PowerupsTabBtn");
        UnityEngine.UI.Button runnerBtn = CreateTabButton("RunnerTabBtn");
        UnityEngine.UI.Button mapBtn = CreateTabButton("MapTabBtn");
        UnityEngine.UI.Button eventBtn = CreateTabButton("EventTabBtn");
        UnityEngine.UI.Button shopBtn = CreateTabButton("ShopTabBtn");
        UnityEngine.UI.Button[] allButtons = { powerupsBtn, runnerBtn, mapBtn, eventBtn, shopBtn };

        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(tabBarRect);
        Vector2[] baselinePositions = new Vector2[allButtons.Length];
        for (int i = 0; i < allButtons.Length; i++)
            baselinePositions[i] = ((RectTransform)allButtons[i].transform).anchoredPosition;

        GameObject menuGo = CreateGameObject("MainMenuScaleTest", active: false);
        MainMenuUI menu = menuGo.AddComponent<MainMenuUI>();
        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("powerupsTabButton").objectReferenceValue = powerupsBtn;
        so.FindProperty("runnerTabButton").objectReferenceValue = runnerBtn;
        so.FindProperty("mapTabButton").objectReferenceValue = mapBtn;
        so.FindProperty("eventsTabButton").objectReferenceValue = eventBtn;
        so.FindProperty("shopTabButton").objectReferenceValue = shopBtn;
        so.FindProperty("selectedTabScale").floatValue = 1.12f;
        so.FindProperty("tabScaleTweenDuration").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();
        menuGo.SetActive(true);

        FieldInfo currentTabField = typeof(MainMenuUI).GetField("currentTab", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(currentTabField);
        currentTabField.SetValue(menu, System.Enum.Parse(currentTabField.FieldType, "Runner"));
        InvokeLifecycle(menu, "UpdateTabVisuals");
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(tabBarRect);

        for (int i = 0; i < allButtons.Length; i++)
        {
            RectTransform rt = (RectTransform)allButtons[i].transform;
            float expectedScale = allButtons[i] == runnerBtn ? 1.12f : 1f;
            Assert.AreEqual(expectedScale, rt.localScale.x, 0.001f, $"Scale X mismatch on {rt.name}");
            Assert.AreEqual(expectedScale, rt.localScale.y, 0.001f, $"Scale Y mismatch on {rt.name}");
            Assert.AreEqual(150f, rt.sizeDelta.x, 0.01f, $"SizeDelta X mutated on {rt.name}");
            Assert.AreEqual(150f, rt.sizeDelta.y, 0.01f, $"SizeDelta Y mutated on {rt.name}");
            Assert.AreEqual(baselinePositions[i].x, rt.anchoredPosition.x, 0.01f, $"Anchored X shifted on {rt.name}");
            Assert.AreEqual(baselinePositions[i].y, rt.anchoredPosition.y, 0.01f, $"Anchored Y shifted on {rt.name}");
        }
    }

    [Test]
    public void ShopUI_SelectCategory_UpdatesAttachedButtonStateVisual()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual currencyVisual = CreateVisualButton(
            "CurrencyTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button currencyBtn,
            out UnityEngine.UI.Image currencyBg,
            out UnityEngine.UI.Image _,
            out GameObject currencyLabel);

        UIButtonStateVisual cosmeticVisual = CreateVisualButton(
            "CosmeticTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button cosmeticBtn,
            out UnityEngine.UI.Image cosmeticBg,
            out UnityEngine.UI.Image _,
            out GameObject cosmeticLabel);

        GameObject shopGo = CreateGameObject("ShopOverlay", active: false);
        ShopUI shop = shopGo.AddComponent<ShopUI>();
        SerializedObject so = new SerializedObject(shop);
        SerializedProperty tabs = so.FindProperty("categoryTabs");
        tabs.arraySize = 2;
        tabs.GetArrayElementAtIndex(0).FindPropertyRelative("category").enumValueIndex = (int)ShopTabCategory.Currency;
        tabs.GetArrayElementAtIndex(0).FindPropertyRelative("tabButton").objectReferenceValue = currencyBtn;
        tabs.GetArrayElementAtIndex(1).FindPropertyRelative("category").enumValueIndex = (int)ShopTabCategory.Cosmetic;
        tabs.GetArrayElementAtIndex(1).FindPropertyRelative("tabButton").objectReferenceValue = cosmeticBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
        shopGo.SetActive(true);

        shop.SelectCategory(ShopTabCategory.Currency);
        Assert.IsTrue(currencyVisual.IsSelected);
        Assert.AreSame(bgSelected, currencyBg.sprite);
        Assert.IsTrue(currencyLabel.activeSelf);
        Assert.IsFalse(cosmeticVisual.IsSelected);
        Assert.AreSame(bgNormal, cosmeticBg.sprite);
        Assert.IsFalse(cosmeticLabel.activeSelf);

        shop.SelectCategory(ShopTabCategory.Cosmetic);
        Assert.IsFalse(currencyVisual.IsSelected);
        Assert.AreSame(bgNormal, currencyBg.sprite);
        Assert.IsFalse(currencyLabel.activeSelf);
        Assert.IsTrue(cosmeticVisual.IsSelected);
        Assert.AreSame(bgSelected, cosmeticBg.sprite);
        Assert.IsTrue(cosmeticLabel.activeSelf);
    }

    [Test]
    public void MissionPanelUI_RefreshCategoryTabs_UpdatesAttachedButtonStateVisual()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual weeklyVisual = CreateVisualButton(
            "WeeklyTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button weeklyBtn,
            out UnityEngine.UI.Image weeklyBg,
            out UnityEngine.UI.Image _,
            out GameObject weeklyLabel);

        UIButtonStateVisual dailyVisual = CreateVisualButton(
            "DailyTabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button dailyBtn,
            out UnityEngine.UI.Image dailyBg,
            out UnityEngine.UI.Image _,
            out GameObject dailyLabel);

        GameObject missionGo = CreateGameObject("MissionPanel", active: false);
        MissionPanelUI missionPanel = missionGo.AddComponent<MissionPanelUI>();
        SerializedObject so = new SerializedObject(missionPanel);
        SerializedProperty tabs = so.FindProperty("categoryTabs");
        tabs.arraySize = 2;
        tabs.GetArrayElementAtIndex(0).FindPropertyRelative("category").enumValueIndex = (int)MissionCategory.Weekly;
        tabs.GetArrayElementAtIndex(0).FindPropertyRelative("button").objectReferenceValue = weeklyBtn;
        tabs.GetArrayElementAtIndex(1).FindPropertyRelative("category").enumValueIndex = (int)MissionCategory.Daily;
        tabs.GetArrayElementAtIndex(1).FindPropertyRelative("button").objectReferenceValue = dailyBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
        missionGo.SetActive(true);

        FieldInfo selectedCategoryField = typeof(MissionPanelUI).GetField("selectedCategory", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(selectedCategoryField);

        selectedCategoryField.SetValue(missionPanel, MissionCategory.Weekly);
        missionPanel.RefreshCategoryTabs();
        Assert.IsTrue(weeklyVisual.IsSelected);
        Assert.AreSame(bgSelected, weeklyBg.sprite);
        Assert.IsTrue(weeklyLabel.activeSelf);
        Assert.IsFalse(dailyVisual.IsSelected);
        Assert.AreSame(bgNormal, dailyBg.sprite);
        Assert.IsFalse(dailyLabel.activeSelf);

        selectedCategoryField.SetValue(missionPanel, MissionCategory.Daily);
        missionPanel.RefreshCategoryTabs();
        Assert.IsFalse(weeklyVisual.IsSelected);
        Assert.AreSame(bgNormal, weeklyBg.sprite);
        Assert.IsFalse(weeklyLabel.activeSelf);
        Assert.IsTrue(dailyVisual.IsSelected);
        Assert.AreSame(bgSelected, dailyBg.sprite);
        Assert.IsTrue(dailyLabel.activeSelf);
    }

    [Test]
    public void MissionDayTabWidget_RefreshState_UpdatesAttachedButtonStateVisual()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        UIButtonStateVisual dayVisual = CreateVisualButton(
            "Day1TabBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button dayBtn,
            out UnityEngine.UI.Image dayBg,
            out UnityEngine.UI.Image dayIcon,
            out GameObject dayLabel);

        MissionDayTabWidget widget = dayBtn.gameObject.AddComponent<MissionDayTabWidget>();
        SerializedObject so = new SerializedObject(widget);
        so.FindProperty("button").objectReferenceValue = dayBtn;
        so.ApplyModifiedPropertiesWithoutUndo();

        widget.RefreshState(true, isSelected: true, Color.cyan, Color.gray, Color.black);
        Assert.IsTrue(dayVisual.IsSelected);
        Assert.AreSame(bgSelected, dayBg.sprite);
        Assert.AreSame(iconSelected, dayIcon.sprite);
        Assert.IsTrue(dayLabel.activeSelf);

        widget.RefreshState(true, isSelected: false, Color.cyan, Color.gray, Color.black);
        Assert.IsFalse(dayVisual.IsSelected);
        Assert.AreSame(bgNormal, dayBg.sprite);
        Assert.AreSame(iconNormal, dayIcon.sprite);
        Assert.IsFalse(dayLabel.activeSelf);
    }

    [Test]
    public void ShopUI_MissionPanelUI_MissionDayTabWidget_PreserveBackgroundColor_WhenImageManagedByButtonStateVisual()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        // 1) ShopUI: managed tab keeps Color.white, unmanaged tab still receives legacy tint.
        CreateVisualButton(
            "ShopManagedTab",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: false,
            out UnityEngine.UI.Button shopManagedBtn,
            out UnityEngine.UI.Image shopManagedBg,
            out UnityEngine.UI.Image _,
            out GameObject _);
        shopManagedBg.color = Color.white;

        GameObject shopUnmanagedGo = CreateGameObject("ShopUnmanagedTab");
        UnityEngine.UI.Button shopUnmanagedBtn = shopUnmanagedGo.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image shopUnmanagedBg = CreateChildImage(shopUnmanagedGo.transform, "Background", bgNormal);
        shopUnmanagedBg.color = Color.white;

        GameObject shopGo = CreateGameObject("ShopOverlayColorTest", active: false);
        ShopUI shop = shopGo.AddComponent<ShopUI>();
        SerializedObject shopSo = new SerializedObject(shop);
        SerializedProperty shopTabs = shopSo.FindProperty("categoryTabs");
        shopTabs.arraySize = 2;
        shopTabs.GetArrayElementAtIndex(0).FindPropertyRelative("category").enumValueIndex = (int)ShopTabCategory.Currency;
        shopTabs.GetArrayElementAtIndex(0).FindPropertyRelative("tabButton").objectReferenceValue = shopManagedBtn;
        shopTabs.GetArrayElementAtIndex(0).FindPropertyRelative("tabBackground").objectReferenceValue = shopManagedBg;
        shopTabs.GetArrayElementAtIndex(1).FindPropertyRelative("category").enumValueIndex = (int)ShopTabCategory.Cosmetic;
        shopTabs.GetArrayElementAtIndex(1).FindPropertyRelative("tabButton").objectReferenceValue = shopUnmanagedBtn;
        shopTabs.GetArrayElementAtIndex(1).FindPropertyRelative("tabBackground").objectReferenceValue = shopUnmanagedBg;
        shopSo.ApplyModifiedPropertiesWithoutUndo();
        shopGo.SetActive(true);

        shop.SelectCategory(ShopTabCategory.Currency);
        Assert.AreEqual(Color.white, shopManagedBg.color, "ShopUI must not overwrite color of an Image managed by UIButtonStateVisual.");
        Assert.AreNotEqual(Color.white, shopUnmanagedBg.color, "ShopUI must preserve legacy tinting for unmanaged tabs.");

        // 2) MissionPanelUI: managed tab keeps Color.white, unmanaged tab still receives legacy tint.
        CreateVisualButton(
            "MissionManagedTab",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: false,
            out UnityEngine.UI.Button missionManagedBtn,
            out UnityEngine.UI.Image missionManagedBg,
            out UnityEngine.UI.Image _,
            out GameObject _);
        missionManagedBg.color = Color.white;

        GameObject missionUnmanagedGo = CreateGameObject("MissionUnmanagedTab");
        UnityEngine.UI.Button missionUnmanagedBtn = missionUnmanagedGo.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image missionUnmanagedBg = CreateChildImage(missionUnmanagedGo.transform, "Background", bgNormal);
        missionUnmanagedBg.color = Color.white;

        GameObject missionGo = CreateGameObject("MissionPanelColorTest", active: false);
        MissionPanelUI missionPanel = missionGo.AddComponent<MissionPanelUI>();
        SerializedObject missionSo = new SerializedObject(missionPanel);
        SerializedProperty missionTabs = missionSo.FindProperty("categoryTabs");
        missionTabs.arraySize = 2;
        missionTabs.GetArrayElementAtIndex(0).FindPropertyRelative("category").enumValueIndex = (int)MissionCategory.Weekly;
        missionTabs.GetArrayElementAtIndex(0).FindPropertyRelative("button").objectReferenceValue = missionManagedBtn;
        missionTabs.GetArrayElementAtIndex(0).FindPropertyRelative("backgroundImage").objectReferenceValue = missionManagedBg;
        missionTabs.GetArrayElementAtIndex(1).FindPropertyRelative("category").enumValueIndex = (int)MissionCategory.Daily;
        missionTabs.GetArrayElementAtIndex(1).FindPropertyRelative("button").objectReferenceValue = missionUnmanagedBtn;
        missionTabs.GetArrayElementAtIndex(1).FindPropertyRelative("backgroundImage").objectReferenceValue = missionUnmanagedBg;
        missionSo.ApplyModifiedPropertiesWithoutUndo();
        missionGo.SetActive(true);

        missionPanel.RefreshCategoryTabs();
        Assert.AreEqual(Color.white, missionManagedBg.color, "MissionPanelUI must not overwrite color of an Image managed by UIButtonStateVisual.");
        Assert.AreNotEqual(Color.white, missionUnmanagedBg.color, "MissionPanelUI must preserve legacy tinting for unmanaged tabs.");

        // 3) MissionDayTabWidget: unlocked managed background keeps Color.white, locked state still allows lock tint if desired, unmanaged keeps legacy tint.
        CreateVisualButton(
            "DayManagedTab",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: false,
            out UnityEngine.UI.Button dayManagedBtn,
            out UnityEngine.UI.Image dayManagedBg,
            out UnityEngine.UI.Image _,
            out GameObject _);
        dayManagedBg.color = Color.white;

        MissionDayTabWidget dayWidget = dayManagedBtn.gameObject.AddComponent<MissionDayTabWidget>();
        SerializedObject daySo = new SerializedObject(dayWidget);
        daySo.FindProperty("button").objectReferenceValue = dayManagedBtn;
        daySo.FindProperty("backgroundImage").objectReferenceValue = dayManagedBg;
        daySo.ApplyModifiedPropertiesWithoutUndo();

        dayWidget.RefreshState(isUnlocked: true, isSelected: true, Color.cyan, Color.gray, Color.black);
        Assert.AreEqual(Color.white, dayManagedBg.color, "MissionDayTabWidget must not overwrite color of an unlocked Image managed by UIButtonStateVisual.");
    }

    [Test]
    public void NonSceneAssetObjects_InTargetPanelOrLabel_AreIgnoredSafely()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);

        GameObject nonSceneObj = EditorUtility.CreateGameObjectWithHideFlags(
            "NonSceneStub",
            HideFlags.HideAndDontSave);
        createdObjects.Add(nonSceneObj);
        Assert.IsFalse(nonSceneObj.scene.IsValid(), "Precondition: HideAndDontSave object should not belong to a valid scene.");

        Assert.IsNull(UIPanelVisibilityRelay.GetOrAttach(nonSceneObj));
        Assert.IsNull(nonSceneObj.GetComponent<UIPanelVisibilityRelay>());

        GameObject root = CreateGameObject("SceneButtonWithNonSceneRefs", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", bgNormal);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (bgImage, bgNormal, bgSelected, false) },
            selectedLabel: nonSceneObj,
            targetPanel: nonSceneObj);

        Assert.DoesNotThrow(() => ActivateWithLifecycle(root, visual));
        Assert.IsNull(nonSceneObj.GetComponent<UIPanelVisibilityRelay>());
        Assert.IsTrue(nonSceneObj.activeSelf, "Non-scene object assigned to selectedLabelObject must not be mutated.");

        visual.SetSelected(true);
        visual.SetSelected(false);
        Assert.IsTrue(nonSceneObj.activeSelf, "Non-scene object assigned to selectedLabelObject must remain untouched.");
    }

    [Test]
    public void SelectedLabelObject_AncestorContainer_IsNeverDeactivated()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);

        GameObject ancestorPanel = CreateGameObject("PowerupOverlayContainer", active: true);
        GameObject buttonGo = CreateChildObject(ancestorPanel.transform, "EquipBtn", active: false);
        buttonGo.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(buttonGo.transform, "Background", bgNormal);

        UIButtonStateVisual visual = buttonGo.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (bgImage, bgNormal, bgSelected, false) },
            selectedLabel: ancestorPanel);
        ActivateWithLifecycle(buttonGo, visual);

        visual.SetSelected(false);
        Assert.IsTrue(ancestorPanel.activeSelf, "Ancestor container assigned to selectedLabelObject must never be deactivated.");
        Assert.IsTrue(buttonGo.activeSelf);

        visual.SetSelected(true);
        Assert.IsTrue(ancestorPanel.activeSelf);
    }

    [Test]
    public void SetSelected_OmittedNormalSpriteWithNullInitialImageSprite_RestoresNullInsteadOfCachingSelectedSprite()
    {
        Sprite selectedBg = CreateSprite(16, 16);

        GameObject root = CreateGameObject("NullInitialSpriteBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", null);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (bgImage, (Sprite)null, selectedBg, false) },
            selectedLabel: null);
        ActivateWithLifecycle(root, visual);

        Assert.IsNull(bgImage.sprite);

        visual.SetSelected(true);
        Assert.AreSame(selectedBg, bgImage.sprite);

        visual.SetSelected(false);
        Assert.IsNull(bgImage.sprite, "Deselecting an Image whose initial sprite was null must restore null rather than caching selectedSprite.");
    }

    [Test]
    public void OnEnable_WithTargetPanelTypeAndLateUIManager_AppliesInitialUnselectedVisuals_ThenSyncsInStart()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);

        GameObject root = CreateGameObject("LateUIManagerBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        UnityEngine.UI.Image bgImage = CreateChildImage(root.transform, "Background", bgSelected);
        GameObject labelGo = CreateChildObject(root.transform, "Label", active: true);

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[] { (bgImage, bgNormal, bgSelected, false) },
            selectedLabel: labelGo,
            targetPanelType: UIPanelType.Powerups);

        root.SetActive(true);
        lifecycleComponents.Add(visual);
        InvokeLifecycle(visual, "Awake");
        InvokeLifecycle(visual, "OnEnable");

        Assert.IsFalse(visual.IsSelected);
        Assert.AreSame(bgNormal, bgImage.sprite, "OnEnable must apply normal sprite even when UIManager is not yet initialized.");
        Assert.IsFalse(labelGo.activeSelf, "OnEnable must hide initially-active label even when UIManager is not yet initialized.");

        // Now UIManager initializes and opens Powerups before visual.Start() runs.
        GameObject powerupsPanelGo = CreateGameObject("PowerupsLateStub", active: false);
        powerupsPanelGo.AddComponent<StubUIPanel>();
        GameObject uiMgrGo = CreateGameObject("LateUIManager", active: false);
        UIManager uiManager = uiMgrGo.AddComponent<UIManager>();
        SerializedObject mgrSo = new SerializedObject(uiManager);
        SerializedProperty mappings = mgrSo.FindProperty("panelMappings");
        mappings.arraySize = 1;
        SetMapping(mappings.GetArrayElementAtIndex(0), UIPanelType.Powerups, powerupsPanelGo);
        mgrSo.ApplyModifiedPropertiesWithoutUndo();
        ActivateWithLifecycle(uiMgrGo, uiManager);
        uiManager.OpenPanel(UIPanelType.Powerups);

        InvokeLifecycle(visual, "Start");
        Assert.IsTrue(visual.IsSelected);
        Assert.AreSame(bgSelected, bgImage.sprite);
        Assert.IsTrue(labelGo.activeSelf);
    }

    [Test]
    public void TargetPanelType_SyncsWithUIManagerPopupAndCloseActiveScreenEvents()
    {
        Sprite bgNormal = CreateSprite(16, 16);
        Sprite bgSelected = CreateSprite(16, 16);
        Sprite iconNormal = CreateSprite(16, 16);
        Sprite iconSelected = CreateSprite(16, 16);

        GameObject powerupsPanelGo = CreateGameObject("PowerupScreenStub", active: false);
        powerupsPanelGo.AddComponent<StubUIPanel>();
        GameObject missionPopupGo = CreateGameObject("MissionPopupStub", active: false);
        missionPopupGo.AddComponent<StubUIPanel>();

        GameObject uiMgrGo = CreateGameObject("PopupAndCloseUIManager", active: false);
        UIManager uiManager = uiMgrGo.AddComponent<UIManager>();
        SerializedObject mgrSo = new SerializedObject(uiManager);
        SerializedProperty mappings = mgrSo.FindProperty("panelMappings");
        mappings.arraySize = 2;
        SetMapping(mappings.GetArrayElementAtIndex(0), UIPanelType.Powerups, powerupsPanelGo, UILayer.Screen);
        SetMapping(mappings.GetArrayElementAtIndex(1), UIPanelType.Mission, missionPopupGo, UILayer.Popup);
        mgrSo.ApplyModifiedPropertiesWithoutUndo();
        ActivateWithLifecycle(uiMgrGo, uiManager);

        UIButtonStateVisual screenVisual = CreateVisualButton(
            "PowerupsScreenBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image _,
            out UnityEngine.UI.Image _,
            out GameObject screenLabel,
            targetPanelType: UIPanelType.Powerups);

        UIButtonStateVisual popupVisual = CreateVisualButton(
            "MissionPopupBtn",
            bgNormal,
            bgSelected,
            iconNormal,
            iconSelected,
            withLabel: true,
            out UnityEngine.UI.Button _,
            out UnityEngine.UI.Image _,
            out UnityEngine.UI.Image _,
            out GameObject popupLabel,
            targetPanelType: UIPanelType.Mission);

        uiManager.OpenPanel(UIPanelType.Powerups);
        Assert.IsTrue(screenVisual.IsSelected);
        Assert.IsTrue(screenLabel.activeSelf);

        uiManager.PushPopup(UIPanelType.Mission);
        Assert.IsTrue(popupVisual.IsSelected);
        Assert.IsTrue(popupLabel.activeSelf);

        uiManager.CloseTopPopup();
        Assert.IsFalse(popupVisual.IsSelected);
        Assert.IsFalse(popupLabel.activeSelf);

        uiManager.CloseActiveScreen();
        Assert.IsFalse(screenVisual.IsSelected, "Closing the active screen via CloseActiveScreen must deselect its UIButtonStateVisual.");
        Assert.IsFalse(screenLabel.activeSelf);
    }

    [Test]
    public void TextTargets_DefaultColors_SwapsWhiteWhenUnselectedAndBlackWhenSelected_WithoutOverwritingText()
    {
        UIButtonStateVisual.TextStateTarget defaultTarget = new UIButtonStateVisual.TextStateTarget();
        Assert.AreEqual(Color.white, defaultTarget.normalColor);
        Assert.AreEqual(Color.black, defaultTarget.selectedColor);

        GameObject root = CreateGameObject("TextColorDefaultBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        TMP_Text label = CreateChildText(root.transform, "Label", "WEEKLY");
        label.color = Color.red;

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireTextTargets(visual, new[] { (label, Color.white, Color.black, (string)null, (string)null) });
        ActivateWithLifecycle(root, visual);

        Assert.IsFalse(visual.IsSelected);
        Assert.AreEqual(Color.white, label.color);
        Assert.AreEqual("WEEKLY", label.text);

        visual.SetSelected(true);
        Assert.AreEqual(Color.black, label.color);
        Assert.AreEqual("WEEKLY", label.text);

        // Dynamic text change while selected must not be clobbered when deselecting in color-only mode.
        label.text = "WEEKLY (2)";
        visual.SetSelected(false);
        Assert.AreEqual(Color.white, label.color);
        Assert.AreEqual("WEEKLY (2)", label.text);
    }

    [Test]
    public void TextTargets_OptionalTextOverrides_SwapAndRestoreFallbackText()
    {
        GameObject root = CreateGameObject("TextOverrideBtn", active: false);
        root.AddComponent<UnityEngine.UI.Button>();
        TMP_Text label = CreateChildText(root.transform, "Label", "EQUIP");

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireTextTargets(visual, new[] { (label, Color.white, Color.black, (string)null, "EQUIPPED") });
        ActivateWithLifecycle(root, visual);

        Assert.AreEqual("EQUIP", label.text);
        Assert.AreEqual(Color.white, label.color);

        visual.SetSelected(true);
        Assert.AreEqual("EQUIPPED", label.text);
        Assert.AreEqual(Color.black, label.color);

        visual.SetSelected(false);
        Assert.AreEqual("EQUIP", label.text);
        Assert.AreEqual(Color.white, label.color);
    }

    [Test]
    public void MissionPanelUI_And_MissionDayTabWidget_PreserveManagedTextColorAcrossRepeatedRefreshes()
    {
        // 1) MissionPanelUI: managed Weekly tab text stays black when selected even after repeated RefreshCategoryTabs;
        //    unmanaged Daily tab still receives legacy tint.
        GameObject weeklyGo = CreateGameObject("WeeklyManagedTextTab", active: false);
        UnityEngine.UI.Button weeklyBtn = weeklyGo.AddComponent<UnityEngine.UI.Button>();
        TMP_Text weeklyText = CreateChildText(weeklyGo.transform, "Text", "WEEKLY");
        UIButtonStateVisual weeklyVisual = weeklyGo.AddComponent<UIButtonStateVisual>();
        WireTextTargets(weeklyVisual, new[] { (weeklyText, Color.white, Color.black, (string)null, (string)null) });
        ActivateWithLifecycle(weeklyGo, weeklyVisual);

        GameObject dailyGo = CreateGameObject("DailyUnmanagedTextTab");
        UnityEngine.UI.Button dailyBtn = dailyGo.AddComponent<UnityEngine.UI.Button>();
        TMP_Text dailyText = CreateChildText(dailyGo.transform, "Text", "DAILY");
        dailyText.color = Color.magenta;

        GameObject missionGo = CreateGameObject("MissionPanelTextColorTest", active: false);
        MissionPanelUI missionPanel = missionGo.AddComponent<MissionPanelUI>();
        SerializedObject missionSo = new SerializedObject(missionPanel);
        SerializedProperty missionTabs = missionSo.FindProperty("categoryTabs");
        missionTabs.arraySize = 2;
        missionTabs.GetArrayElementAtIndex(0).FindPropertyRelative("category").enumValueIndex = (int)MissionCategory.Weekly;
        missionTabs.GetArrayElementAtIndex(0).FindPropertyRelative("button").objectReferenceValue = weeklyBtn;
        missionTabs.GetArrayElementAtIndex(0).FindPropertyRelative("categoryLabel").objectReferenceValue = weeklyText;
        missionTabs.GetArrayElementAtIndex(1).FindPropertyRelative("category").enumValueIndex = (int)MissionCategory.Daily;
        missionTabs.GetArrayElementAtIndex(1).FindPropertyRelative("button").objectReferenceValue = dailyBtn;
        missionTabs.GetArrayElementAtIndex(1).FindPropertyRelative("categoryLabel").objectReferenceValue = dailyText;
        missionSo.ApplyModifiedPropertiesWithoutUndo();
        missionGo.SetActive(true);

        // Call twice: the second call tests the non-state-changing RefreshAll path where legacy code would clobber color!
        missionPanel.RefreshCategoryTabs();
        missionPanel.RefreshCategoryTabs();

        Assert.AreEqual(Color.black, weeklyText.color, "Managed Mission category text must stay black when selected across repeated refreshes.");
        Assert.AreEqual("WEEKLY", weeklyText.text);
        Assert.AreNotEqual(Color.magenta, dailyText.color, "Unmanaged Mission category text must keep legacy tint behavior.");

        // 2) MissionDayTabWidget: managed unlocked day text stays black when selected and white when unselected across repeated refreshes.
        GameObject dayGo = CreateGameObject("DayManagedTextTab", active: false);
        UnityEngine.UI.Button dayBtn = dayGo.AddComponent<UnityEngine.UI.Button>();
        TMP_Text dayText = CreateChildText(dayGo.transform, "Label", "MON");
        UIButtonStateVisual dayVisual = dayGo.AddComponent<UIButtonStateVisual>();
        WireTextTargets(dayVisual, new[] { (dayText, Color.white, Color.black, (string)null, (string)null) });
        ActivateWithLifecycle(dayGo, dayVisual);

        MissionDayTabWidget dayWidget = dayGo.AddComponent<MissionDayTabWidget>();
        SerializedObject daySo = new SerializedObject(dayWidget);
        daySo.FindProperty("button").objectReferenceValue = dayBtn;
        daySo.FindProperty("dayLabel").objectReferenceValue = dayText;
        daySo.ApplyModifiedPropertiesWithoutUndo();

        dayWidget.RefreshState(isUnlocked: true, isSelected: true, Color.cyan, Color.gray, Color.black);
        dayWidget.RefreshState(isUnlocked: true, isSelected: true, Color.cyan, Color.gray, Color.black);
        Assert.AreEqual(Color.black, dayText.color, "Managed unlocked MissionDayTabWidget text must stay black when selected.");

        dayWidget.RefreshState(isUnlocked: true, isSelected: false, Color.cyan, Color.gray, Color.black);
        dayWidget.RefreshState(isUnlocked: true, isSelected: false, Color.cyan, Color.gray, Color.black);
        Assert.AreEqual(Color.white, dayText.color, "Managed unlocked MissionDayTabWidget text must stay white when unselected.");
    }

    private UIButtonStateVisual CreateVisualButton(
        string name,
        Sprite bgNormal,
        Sprite bgSelected,
        Sprite iconNormal,
        Sprite iconSelected,
        bool withLabel,
        out UnityEngine.UI.Button button,
        out UnityEngine.UI.Image bgImage,
        out UnityEngine.UI.Image iconImage,
        out GameObject labelGo,
        GameObject targetPanel = null,
        UIPanelType targetPanelType = UIPanelType.None,
        bool selectOnClick = false)
    {
        GameObject root = CreateGameObject(name, active: false);
        button = root.AddComponent<UnityEngine.UI.Button>();
        bgImage = CreateChildImage(root.transform, "Background", bgNormal);
        iconImage = CreateChildImage(root.transform, "Icon", iconNormal);
        labelGo = withLabel ? CreateChildObject(root.transform, "Label", active: true) : null;

        UIButtonStateVisual visual = root.AddComponent<UIButtonStateVisual>();
        WireVisual(
            visual,
            new[]
            {
                (bgImage, bgNormal, bgSelected, false),
                (iconImage, iconNormal, iconSelected, false)
            },
            labelGo,
            targetPanel,
            targetPanelType,
            button,
            selectOnClick);

        ActivateWithLifecycle(root, visual);
        return visual;
    }

    private void ActivateWithLifecycle(GameObject go, MonoBehaviour component)
    {
        go.SetActive(true);
        if (component != null)
        {
            lifecycleComponents.Add(component);
            if (!Application.isPlaying)
            {
                InvokeLifecycle(component, "Awake");
                InvokeLifecycle(component, "OnEnable");
                InvokeLifecycle(component, "Start");
            }
        }
    }

    private static void SetPanelActiveWithRelay(GameObject panel, UIPanelVisibilityRelay relay, bool active)
    {
        panel.SetActive(active);
        if (!Application.isPlaying && relay != null)
            InvokeLifecycle(relay, active ? "OnEnable" : "OnDisable");
    }

    private static void InvokeLifecycle(object target, string methodName)
    {
        if (target == null)
            return;

        MethodInfo method = target.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        method?.Invoke(target, null);
    }

    private static void WireVisual(
        UIButtonStateVisual visual,
        (UnityEngine.UI.Image image, Sprite normal, Sprite selected, bool nativeSize)[] targets,
        GameObject selectedLabel,
        GameObject targetPanel = null,
        UIPanelType targetPanelType = UIPanelType.None,
        UnityEngine.UI.Button triggerButton = null,
        bool selectOnClick = false)
    {
        SerializedObject so = new SerializedObject(visual);
        SerializedProperty listProp = so.FindProperty("spriteTargets");
        listProp.arraySize = targets.Length;
        for (int i = 0; i < targets.Length; i++)
        {
            SerializedProperty item = listProp.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("targetImage").objectReferenceValue = targets[i].image;
            item.FindPropertyRelative("normalSprite").objectReferenceValue = targets[i].normal;
            item.FindPropertyRelative("selectedSprite").objectReferenceValue = targets[i].selected;
            item.FindPropertyRelative("setNativeSize").boolValue = targets[i].nativeSize;
        }

        so.FindProperty("selectedLabelObject").objectReferenceValue = selectedLabel;
        so.FindProperty("targetPanel").objectReferenceValue = targetPanel;
        so.FindProperty("targetPanelType").enumValueIndex = (int)targetPanelType;
        so.FindProperty("triggerButton").objectReferenceValue = triggerButton;
        so.FindProperty("selectOnClick").boolValue = selectOnClick;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireTextTargets(
        UIButtonStateVisual visual,
        (TMP_Text text, Color normalColor, Color selectedColor, string normalText, string selectedText)[] targets)
    {
        SerializedObject so = new SerializedObject(visual);
        SerializedProperty listProp = so.FindProperty("textTargets");
        listProp.arraySize = targets.Length;
        for (int i = 0; i < targets.Length; i++)
        {
            SerializedProperty item = listProp.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("targetText").objectReferenceValue = targets[i].text;
            item.FindPropertyRelative("normalColor").colorValue = targets[i].normalColor;
            item.FindPropertyRelative("selectedColor").colorValue = targets[i].selectedColor;
            item.FindPropertyRelative("normalText").stringValue = targets[i].normalText ?? string.Empty;
            item.FindPropertyRelative("selectedText").stringValue = targets[i].selectedText ?? string.Empty;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetMapping(SerializedProperty mapping, UIPanelType type, GameObject panelObject, UILayer layer = UILayer.Screen)
    {
        mapping.FindPropertyRelative("panelType").enumValueIndex = (int)type;
        mapping.FindPropertyRelative("panelObject").objectReferenceValue = panelObject;
        mapping.FindPropertyRelative("layer").enumValueIndex = (int)layer;
    }

    private GameObject CreateGameObject(string name, bool active = true)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.SetActive(active);
        createdObjects.Add(go);
        return go;
    }

    private GameObject CreateChildObject(Transform parent, string name, bool active = true)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.SetActive(active);
        return go;
    }

    private UnityEngine.UI.Image CreateChildImage(Transform parent, string name, Sprite sprite)
    {
        GameObject go = CreateChildObject(parent, name, active: true);
        UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
        img.sprite = sprite;
        return img;
    }

    private TMP_Text CreateChildText(Transform parent, string name, string initialText)
    {
        GameObject go = CreateChildObject(parent, name, active: true);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = initialText;
        return text;
    }

    private Sprite CreateSprite(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        createdObjects.Add(tex);
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        createdObjects.Add(sprite);
        return sprite;
    }
}
