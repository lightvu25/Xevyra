using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[TestFixture]
public class ResultPanelUITests
{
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
    public void ShowFailure_RunnerNewBest_PopulatesSeparateTitleRoomsBestBadgeAndCoinsWithoutBulletOrReason()
    {
        MazeRunnerService runner = SpawnRunnerWithSummary(new RunnerRunSummary(
            RunnerModeKind.Endless,
            clearedRooms: 4,
            targetRooms: 0,
            inRunCoinsPickedUp: 118,
            totalCoinsGranted: 318,
            totalExpGranted: 40,
            bestRoomsRecord: 4,
            isNewBest: true,
            completedTarget: false,
            endReason: "Hazard"));

        ResultPanelHarness h = CreateResultPanelHarness(withCurrencyUIOnFailCoins: false);
        InvokeHandleFailedAndShow(h.Panel, "Hazard");

        Assert.IsTrue(h.FailurePanel.activeSelf);
        Assert.IsFalse(h.CompletionPanel.activeSelf);
        Assert.AreEqual("ROOM 5", h.FailTitleText.text);
        Assert.IsTrue(h.FailRoomsText.gameObject.activeSelf);
        Assert.AreEqual("CLEARED: 4", h.FailRoomsText.text);
        StringAssert.DoesNotContain("\u2022", h.FailRoomsText.text);
        StringAssert.DoesNotContain("318", h.FailRoomsText.text);
        StringAssert.DoesNotContain("COINS", h.FailRoomsText.text);
        StringAssert.DoesNotContain("Hazard", h.FailRoomsText.text);

        Assert.IsTrue(h.FailBestText.gameObject.activeSelf);
        Assert.AreEqual("NEW BEST: 4", h.FailBestText.text);
        Assert.IsTrue(h.FailNewBestObject.activeSelf);

        Assert.IsTrue(h.FailRewardRoot.activeSelf);
        Assert.IsTrue(h.FailCoinsText.gameObject.activeSelf);
        Assert.AreEqual("+318", h.FailCoinsText.text);
        Assert.IsNotNull(runner);
    }

    [Test]
    public void ShowFailure_RunnerNotNewBest_HidesNewBestBadgeAndUsesCurrencyUIWhenPresent()
    {
        SpawnRunnerWithSummary(new RunnerRunSummary(
            RunnerModeKind.Endless,
            clearedRooms: 2,
            targetRooms: 0,
            inRunCoinsPickedUp: 25,
            totalCoinsGranted: 75,
            totalExpGranted: 20,
            bestRoomsRecord: 6,
            isNewBest: false,
            completedTarget: false,
            endReason: "Laser"));

        ResultPanelHarness h = CreateResultPanelHarness(withCurrencyUIOnFailCoins: true);
        InvokeHandleFailedAndShow(h.Panel, "Laser");

        Assert.AreEqual("ROOM 3", h.FailTitleText.text);
        Assert.AreEqual("CLEARED: 2", h.FailRoomsText.text);
        Assert.AreEqual("BEST: 6", h.FailBestText.text);
        Assert.IsFalse(h.FailNewBestObject.activeSelf);
        Assert.IsTrue(h.FailRewardRoot.activeSelf);
        Assert.IsTrue(h.FailCoinsText.gameObject.activeSelf);
        Assert.AreEqual("+75", h.FailCoinsText.text);
    }

    [Test]
    public void ShowFailure_CampaignMode_ShowsStageTitleAndHidesRunnerOutputsAndCoins()
    {
        ResultPanelHarness h = CreateResultPanelHarness(withCurrencyUIOnFailCoins: false);
        InvokeHandleFailedAndShow(h.Panel, "Hit Hazard");

        Assert.IsTrue(h.FailurePanel.activeSelf);
        Assert.AreEqual("STAGE 0", h.FailTitleText.text);
        Assert.IsFalse(h.FailRoomsText.gameObject.activeSelf);
        Assert.IsFalse(h.FailBestText.gameObject.activeSelf);
        Assert.IsFalse(h.FailNewBestObject.activeSelf);
        Assert.IsFalse(h.FailRewardRoot.activeSelf);
        Assert.IsFalse(h.FailCoinsText.gameObject.activeSelf);
    }

    [Test]
    public void ShowCompletion_RunnerVictory_UsesCompactSingleLineTitleAndSeparateBestBadge()
    {
        SpawnRunnerWithSummary(new RunnerRunSummary(
            RunnerModeKind.Rooms10,
            clearedRooms: 10,
            targetRooms: 10,
            inRunCoinsPickedUp: 100,
            totalCoinsGranted: 500,
            totalExpGranted: 120,
            bestRoomsRecord: 10,
            isNewBest: true,
            completedTarget: true,
            endReason: "Target Cleared"));

        ResultPanelHarness h = CreateResultPanelHarness(withCurrencyUIOnFailCoins: false);
        InvokeHandleCompletedAndShow(h.Panel);

        Assert.IsTrue(h.CompletionPanel.activeSelf);
        Assert.AreEqual("10 ROOMS", h.CompletionTitleText.text);
        StringAssert.DoesNotContain("\u2022", h.CompletionTitleText.text);
        Assert.IsTrue(h.CompletionBestText.gameObject.activeSelf);
        Assert.AreEqual("NEW BEST: 10", h.CompletionBestText.text);
        Assert.IsTrue(h.CompletionNewBestObject.activeSelf);
        Assert.AreEqual("500", h.CompletionCoinsText.text);
    }

    [Test]
    public void ShowCompletion_CampaignMode_HidesRunnerBestOutputs()
    {
        ResultPanelHarness h = CreateResultPanelHarness(withCurrencyUIOnFailCoins: false);
        InvokeHandleCompletedAndShow(h.Panel);

        Assert.IsTrue(h.CompletionPanel.activeSelf);
        Assert.AreEqual("STAGE 0", h.CompletionTitleText.text);
        Assert.IsFalse(h.CompletionBestText.gameObject.activeSelf);
        Assert.IsFalse(h.CompletionNewBestObject.activeSelf);
    }

    [Test]
    public void ShowFailureAndCompletion_WithOptionalFieldsUnassigned_DoesNotThrow()
    {
        SpawnRunnerWithSummary(new RunnerRunSummary(
            RunnerModeKind.Endless,
            clearedRooms: 3,
            targetRooms: 0,
            inRunCoinsPickedUp: 10,
            totalCoinsGranted: 40,
            totalExpGranted: 10,
            bestRoomsRecord: 3,
            isNewBest: true,
            completedTarget: false,
            endReason: "Hazard"));

        GameObject root = CreateGameObject("MinimalResultPopup");
        ResultPanelUI panel = root.AddComponent<ResultPanelUI>();
        GameObject failPanel = CreateChild(root.transform, "FailPanel");
        GameObject compPanel = CreateChild(root.transform, "CompPanel");

        SerializedObject so = new SerializedObject(panel);
        so.FindProperty("failurePanel").objectReferenceValue = failPanel;
        so.FindProperty("completionPanel").objectReferenceValue = compPanel;
        so.ApplyModifiedPropertiesWithoutUndo();

        Assert.DoesNotThrow(() => InvokeHandleFailedAndShow(panel, "Hazard"));
        Assert.DoesNotThrow(() => InvokeHandleCompletedAndShow(panel));
    }

    private sealed class ResultPanelHarness
    {
        public ResultPanelUI Panel;
        public GameObject CompletionPanel;
        public TMP_Text CompletionTitleText;
        public TMP_Text CompletionBestText;
        public GameObject CompletionNewBestObject;
        public TMP_Text CompletionCoinsText;
        public GameObject FailurePanel;
        public TMP_Text FailTitleText;
        public TMP_Text FailRoomsText;
        public TMP_Text FailBestText;
        public GameObject FailNewBestObject;
        public GameObject FailRewardRoot;
        public TMP_Text FailCoinsText;
    }

    private ResultPanelHarness CreateResultPanelHarness(bool withCurrencyUIOnFailCoins)
    {
        GameObject root = CreateGameObject("ResultPopupTest");
        ResultPanelUI panel = root.AddComponent<ResultPanelUI>();

        GameObject compPanel = CreateChild(root.transform, "LevelCompletedPanel");
        TMP_Text compTitle = CreateText(compPanel.transform, "Title");
        TMP_Text compBest = CreateText(compPanel.transform, "BestText");
        GameObject compNewBest = CreateChild(compPanel.transform, "NewBestBadge");
        TMP_Text compCoins = CreateText(compPanel.transform, "CoinsText");

        GameObject failPanel = CreateChild(root.transform, "LevelFailedPanel");
        TMP_Text failTitle = CreateText(failPanel.transform, "Title");
        TMP_Text failRooms = CreateText(failPanel.transform, "RoomsText");
        TMP_Text failBest = CreateText(failPanel.transform, "BestText");
        GameObject failNewBest = CreateChild(failPanel.transform, "NewBestBadge");
        GameObject failRewardRoot = CreateChild(failPanel.transform, "Reward");
        TMP_Text failCoins = CreateText(failRewardRoot.transform, "CoinsText");

        if (withCurrencyUIOnFailCoins)
        {
            CurrencyUI currencyUI = failCoins.gameObject.AddComponent<CurrencyUI>();
            SerializedObject curSo = new SerializedObject(currencyUI);
            curSo.FindProperty("prefix").stringValue = "+";
            curSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedObject so = new SerializedObject(panel);
        so.FindProperty("completionPanel").objectReferenceValue = compPanel;
        so.FindProperty("completionTitleText").objectReferenceValue = compTitle;
        so.FindProperty("completionBestText").objectReferenceValue = compBest;
        so.FindProperty("completionNewBestObject").objectReferenceValue = compNewBest;
        so.FindProperty("coinsEarnedText").objectReferenceValue = compCoins;
        so.FindProperty("failurePanel").objectReferenceValue = failPanel;
        so.FindProperty("failTitleText").objectReferenceValue = failTitle;
        so.FindProperty("failRoomsText").objectReferenceValue = failRooms;
        so.FindProperty("failBestText").objectReferenceValue = failBest;
        so.FindProperty("failNewBestObject").objectReferenceValue = failNewBest;
        so.FindProperty("failRewardRoot").objectReferenceValue = failRewardRoot;
        so.FindProperty("failCoinsText").objectReferenceValue = failCoins;
        so.ApplyModifiedPropertiesWithoutUndo();

        lifecycleComponents.Add(panel);
        InvokeLifecycle(panel, "Awake");

        return new ResultPanelHarness
        {
            Panel = panel,
            CompletionPanel = compPanel,
            CompletionTitleText = compTitle,
            CompletionBestText = compBest,
            CompletionNewBestObject = compNewBest,
            CompletionCoinsText = compCoins,
            FailurePanel = failPanel,
            FailTitleText = failTitle,
            FailRoomsText = failRooms,
            FailBestText = failBest,
            FailNewBestObject = failNewBest,
            FailRewardRoot = failRewardRoot,
            FailCoinsText = failCoins
        };
    }

    private MazeRunnerService SpawnRunnerWithSummary(RunnerRunSummary summary)
    {
        GameObject go = CreateGameObject("TestMazeRunnerService");
        MazeRunnerService service = go.AddComponent<MazeRunnerService>();
        lifecycleComponents.Add(service);
        InvokeLifecycle(service, "Awake");

        SetAutoPropertyOrField(service, "IsShowingRunnerResult", true);
        SetAutoPropertyOrField(service, "HasLastRunSummary", true);
        SetAutoPropertyOrField(service, "LastRunSummary", summary);
        return service;
    }

    private static void InvokeHandleFailedAndShow(ResultPanelUI panel, string reason)
    {
        MethodInfo handleFailed = typeof(ResultPanelUI).GetMethod(
            "HandleLevelFailed",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(handleFailed);
        handleFailed.Invoke(panel, new object[] { reason });
        panel.Show();
    }

    private static void InvokeHandleCompletedAndShow(ResultPanelUI panel)
    {
        MethodInfo handleCompleted = typeof(ResultPanelUI).GetMethod(
            "HandleLevelCompleted",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(handleCompleted);
        handleCompleted.Invoke(panel, null);
        panel.Show();
    }

    private static void SetAutoPropertyOrField(object target, string propertyName, object value)
    {
        PropertyInfo prop = target.GetType().GetProperty(
            propertyName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(target, value);
            return;
        }

        FieldInfo backing = target.GetType().GetField(
            $"<{propertyName}>k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(backing, $"Could not locate backing field for {propertyName}");
        backing.SetValue(target, value);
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

    private GameObject CreateGameObject(string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        createdObjects.Add(go);
        return go;
    }

    private static GameObject CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static TMP_Text CreateText(Transform parent, string name)
    {
        GameObject go = CreateChild(parent, name);
        return go.AddComponent<TextMeshProUGUI>();
    }
}
