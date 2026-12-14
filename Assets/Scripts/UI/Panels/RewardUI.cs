using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the Reward popup (<see cref="UIPanelType.Reward"/>) for both:
/// <list type="bullet">
///   <item><description>Direct multi-reward bundles (level completion, Blind Box, Events, Shop, Missions).</description></item>
///   <item><description>Daily Coin Bonus claims with optional rewarded-ad doubling.</description></item>
/// </list>
/// </summary>
public class RewardUI : MonoBehaviour, IUIPanel
{
    public event Action OnCoinBonusClosed;

    [Header("Reward List")]
    [Tooltip("Layout container (e.g. IconResult) where reward items are spawned.")]
    [SerializeField] private Transform rewardListContainer;
    [Tooltip("Prefab with RewardItemWidget (or Image + TMP_Text) spawned for each reward.")]
    [SerializeField] private GameObject rewardItemPrefab;

    [Header("Reward Icons")]
    [SerializeField] private Sprite coinRewardSprite;
    [SerializeField] private Sprite gemRewardSprite;
    [SerializeField] private PowerUpData[] powerUpAssets;

    [Header("Actions")]
    [SerializeField] private Button collectButton;
    [SerializeField] private TMP_Text collectButtonLabel;
    [SerializeField] private Button collectAdButton;

    [Header("Animation")]
    [Tooltip("Leave empty for no panel animation.")]
    [SerializeField] private UIPanelAnimator panelAnimator;

    private struct RewardDisplayEntry
    {
        public RewardType Type;
        public int BaseAmount;
        public string ItemId;
        public Sprite Sprite;
        public Color Tint;
        public bool ShowNumber;
    }

    private CoinBonusService bonusService;
    private AdRewardService adService;
    private bool buttonsBound;
    private bool subscribed;
    private bool isWaitingForAd;

    private bool isDirectRewardMode;
    private int directRewardBaseCoins;
    private RewardBundle directRewardBundle;
    private Action pendingOnClosedCallback;
    private bool directRewardBaseAlreadyGranted;
    private bool hasDoubledInCurrentSession;
    private int displayedCoinValue;
    private bool allowDirectRewardAdDouble = true;

    private readonly List<RewardDisplayEntry> directEntries = new List<RewardDisplayEntry>();
    private readonly List<RewardDisplayEntry> dailyBonusEntries = new List<RewardDisplayEntry>(1);
    private readonly List<RewardItemWidget> itemPool = new List<RewardItemWidget>();
    private readonly List<RewardItemWidget> activeItems = new List<RewardItemWidget>();
    private int displayedEntryCount;

    public bool IsDirectRewardMode => isDirectRewardMode;
    public bool HasDoubledInCurrentSession => hasDoubledInCurrentSession;
    public int DisplayedCoinValue => displayedCoinValue;
    public int DisplayedRewardCount => Mathf.Max(activeItems.Count, displayedEntryCount);
    public IReadOnlyList<RewardItemWidget> ActiveRewardWidgets => activeItems;

    #region Unity Lifecycle

    private void Awake()
    {
        PowerUpController.RegisterCatalogAssets(powerUpAssets);
        ResolveServices();
        BindButtons();
    }

    private void OnEnable()
    {
        ResolveServices();
        BindButtons();
        Subscribe();
        isWaitingForAd = false;
        RefreshUI();
    }

    private void OnDisable()
    {
        KillPopupTweens();
        Unsubscribe();
        isWaitingForAd = false;
    }

    private void OnDestroy()
    {
        KillPopupTweens();
        Unsubscribe();
        UnbindButtons();
    }

    #endregion

    #region Public Static Entry Points

    /// <summary>
    /// Opens the <see cref="RewardUI"/> popup (<see cref="UIPanelType.Reward"/>) for a chest coin reward.
    /// </summary>
    public static bool TryShowCoinRewardPopup(int coinAmount, bool alreadyGrantedBase = true)
    {
        if (coinAmount <= 0)
            return false;

        var bundle = new RewardBundle();
        bundle.Add(RewardType.Coins, coinAmount);
        return TryShowRewardPopup(bundle, alreadyGrantedBase, null, allowAdDouble: true);
    }

    /// <summary>
    /// Opens the <see cref="RewardUI"/> popup (<see cref="UIPanelType.Reward"/>) to display all
    /// reward entries simultaneously and invokes <paramref name="onClosedCallback"/> when finished.
    /// </summary>
    public static bool TryShowRewardPopup(
        RewardBundle bundle,
        bool alreadyGrantedBase = true,
        Action onClosedCallback = null,
        bool allowAdDouble = true)
    {
        if (bundle == null || bundle.IsEmpty)
            return false;

        RewardUI panel = ResolveInstance();
        if (panel == null)
            return false;

        panel.PrepareDirectReward(bundle, alreadyGrantedBase, onClosedCallback, allowAdDouble, null);
        PresentPanel(panel);
        return true;
    }

    /// <summary>
    /// Opens <see cref="RewardUI"/> immediately after a Shop purchase showing all rewards simultaneously with Ad-double disabled.
    /// </summary>
    public static bool TryShowShopPurchaseReward(
        ShopItemDefinition shopItem,
        RewardBundle grantedBundle,
        Action onClosedCallback = null)
    {
        RewardBundle effectiveBundle = (grantedBundle != null && !grantedBundle.IsEmpty)
            ? grantedBundle
            : (shopItem != null ? shopItem.CreateRewardBundle() : null);

        bool hasSpecialItemVisual = shopItem != null && (shopItem.GrantsRemoveInterstitialAds || shopItem.Icon != null);
        if ((effectiveBundle == null || effectiveBundle.IsEmpty) && !hasSpecialItemVisual)
            return false;

        RewardUI panel = ResolveInstance();
        if (panel == null)
            return false;

        panel.PrepareDirectReward(
            effectiveBundle,
            alreadyGrantedBase: true,
            onClosedCallback: onClosedCallback,
            allowAdDouble: false,
            sourceShopItem: shopItem);
        PresentPanel(panel);
        return true;
    }

    private static RewardUI ResolveInstance()
    {
        RewardUI panel = null;
        if (UIManager.Instance != null)
            panel = UIManager.Instance.GetPanel<RewardUI>(UIPanelType.Reward);

        if (panel == null)
            panel = FindAnyObjectByType<RewardUI>(FindObjectsInactive.Include);

        return panel;
    }

    private static void PresentPanel(RewardUI panel)
    {
        if (panel == null)
            return;

        if (UIManager.Instance != null && UIManager.Instance.IsPanelRegistered(UIPanelType.Reward))
        {
            if (!UIManager.Instance.IsPanelOpen(UIPanelType.Reward))
                UIManager.Instance.PushPopup(UIPanelType.Reward);
            else
                panel.OpenCoinBonus();
        }
        else
        {
            panel.OpenCoinBonus();
        }
    }

    #endregion

    #region Panel Open / Close & Setup

    public void Show() => OpenCoinBonus();
    public void Hide() => CloseCoinBonus();

    public void PrepareDirectCoinReward(int coinAmount, bool alreadyGrantedBase = true)
    {
        var bundle = new RewardBundle();
        if (coinAmount > 0)
            bundle.Add(RewardType.Coins, coinAmount);

        PrepareDirectReward(bundle, alreadyGrantedBase, null, allowAdDouble: true, sourceShopItem: null);
    }

    public void PrepareDirectReward(
        RewardBundle bundle,
        bool alreadyGrantedBase = true,
        Action onClosedCallback = null,
        bool allowAdDouble = true,
        ShopItemDefinition sourceShopItem = null)
    {
        isDirectRewardMode = true;
        directRewardBundle = CloneBundle(bundle);
        directRewardBaseCoins = directRewardBundle != null ? directRewardBundle.CoinCount : 0;
        pendingOnClosedCallback = onClosedCallback;
        directRewardBaseAlreadyGranted = alreadyGrantedBase;
        allowDirectRewardAdDouble = allowAdDouble;
        hasDoubledInCurrentSession = false;
        displayedCoinValue = 0;
        isWaitingForAd = false;

        BuildDirectEntries(directRewardBundle, sourceShopItem);
    }

    public void OpenCoinBonus()
    {
        ResolveServices();
        BindButtons();
        isWaitingForAd = false;

        if (panelAnimator != null)
            panelAnimator.PlayIn();
        else
            gameObject.SetActive(true);

        RefreshUI(animateCurrency: true);
    }

    public void CloseCoinBonus()
    {
        KillPopupTweens();
        isWaitingForAd = false;
        isDirectRewardMode = false;
        directRewardBundle = null;
        directEntries.Clear();
        displayedEntryCount = 0;
        allowDirectRewardAdDouble = true;
        hasDoubledInCurrentSession = false;

        if (panelAnimator != null && gameObject.activeInHierarchy)
            panelAnimator.PlayOut(FinishClose);
        else
            FinishClose();
    }

    private void FinishClose()
    {
        DeactivateUnusedWidgets(0);
        activeItems.Clear();

        gameObject.SetActive(false);

        Action callback = pendingOnClosedCallback;
        pendingOnClosedCallback = null;
        callback?.Invoke();
        OnCoinBonusClosed?.Invoke();
    }

    #endregion

    #region UI Refresh & Rendering

    public void RefreshUI() => RefreshUI(animateCurrency: false);

    public void RefreshUI(bool animateCurrency)
    {
        ResolveServices();

        if (isDirectRewardMode)
            RefreshDirectRewardUI(animateCurrency);
        else
            RefreshDailyBonusUI(animateCurrency);
    }

    private void RefreshDirectRewardUI(bool animateCurrency)
    {
        int multiplier = hasDoubledInCurrentSession ? 2 : 1;

        if (directEntries.Count == 0 && directRewardBaseCoins > 0)
            directEntries.Add(CreateCoinEntry(directRewardBaseCoins));

        displayedEntryCount = directEntries.Count;
        RenderEntries(directEntries, multiplier, animateCurrency);

        if (directRewardBaseCoins > 0)
            displayedCoinValue = directRewardBaseCoins * multiplier;
        else if (directEntries.Count > 0 && directEntries[0].ShowNumber)
            displayedCoinValue = directEntries[0].BaseAmount * multiplier;
        else
            displayedCoinValue = 0;

        bool showAdBtn = CanDoubleDirectRewardViaAd();
        SetActionButtons(
            collectInteractable: !isWaitingForAd,
            collectLabel: "COLLECT",
            showAdButton: showAdBtn,
            adInteractable: showAdBtn && !isWaitingForAd);
    }

    private void RefreshDailyBonusUI(bool animateCurrency)
    {
        if (hasDoubledInCurrentSession)
        {
            RenderDailyBonusCoinEntry(displayedCoinValue, animateCurrency);
            SetActionButtons(
                collectInteractable: true,
                collectLabel: "COLLECT",
                showAdButton: false,
                adInteractable: false);
            return;
        }

        if (bonusService == null)
        {
            RenderDailyBonusCoinEntry(0, animateCurrency: false);
            SetActionButtons(
                collectInteractable: false,
                collectLabel: "UNAVAILABLE",
                showAdButton: false,
                adInteractable: false);
            return;
        }

        int bonusAmount = bonusService.CalculateBonusAmount();
        RenderDailyBonusCoinEntry(bonusAmount, animateCurrency);

        bool canCollect = bonusService.CanCollectBonus();
        string collectLabel;
        if (canCollect)
        {
            collectLabel = "COLLECT";
        }
        else
        {
            TimeSpan remaining = bonusService.GetTimeUntilNextBonus();
            int hours = Mathf.Max(0, (int)remaining.TotalHours);
            int minutes = Mathf.Max(0, remaining.Minutes);
            collectLabel = $"{hours}H {minutes:D2}M";
        }

        bool adAvailable = canCollect
            && adService != null
            && adService.IsAdAvailable(RewardedAdPlacement.CoinBonusMultiplier);

        SetActionButtons(
            collectInteractable: canCollect && !isWaitingForAd,
            collectLabel: collectLabel,
            showAdButton: adAvailable,
            adInteractable: adAvailable && !isWaitingForAd);
    }

    private void RenderDailyBonusCoinEntry(int amount, bool animateCurrency)
    {
        int safeAmount = Mathf.Max(0, amount);
        displayedCoinValue = safeAmount;
        displayedEntryCount = 1;

        dailyBonusEntries.Clear();
        dailyBonusEntries.Add(CreateCoinEntry(safeAmount));
        RenderEntries(dailyBonusEntries, multiplier: 1, animateCurrency);
    }

    private void RenderEntries(IReadOnlyList<RewardDisplayEntry> entries, int multiplier, bool animateCurrency)
    {
        activeItems.Clear();

        Transform container = rewardListContainer != null ? rewardListContainer : transform;
        if (rewardListContainer != null)
        {
            rewardListContainer.gameObject.SetActive(true);
            DeactivateNonPooledChildren(rewardListContainer, itemPool);
        }

        int count = entries != null ? entries.Count : 0;
        for (int i = 0; i < count; i++)
        {
            RewardDisplayEntry entry = entries[i];
            RewardItemWidget widget = GetOrCreatePooledWidget(i, container);
            widget.gameObject.SetActive(true);
            widget.transform.SetSiblingIndex(i);
            widget.Setup(entry.Type, entry.Sprite, entry.Tint, entry.BaseAmount * multiplier, entry.ShowNumber, animateCurrency);
            activeItems.Add(widget);
        }

        DeactivateUnusedWidgets(count);

        if (container is RectTransform containerRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
    }

    private void SetActionButtons(bool collectInteractable, string collectLabel, bool showAdButton, bool adInteractable)
    {
        if (collectButton != null)
        {
            collectButton.gameObject.SetActive(true);
            collectButton.interactable = collectInteractable;
        }

        if (collectButtonLabel != null)
            collectButtonLabel.text = collectLabel;

        if (collectAdButton != null)
        {
            collectAdButton.gameObject.SetActive(showAdButton);
            collectAdButton.interactable = adInteractable;
        }
    }

    private RewardItemWidget GetOrCreatePooledWidget(int index, Transform parent)
    {
        while (itemPool.Count <= index)
        {
            RewardItemWidget widget;
            if (rewardItemPrefab != null)
            {
                GameObject instance = Instantiate(rewardItemPrefab, parent, false);
                if (!instance.TryGetComponent(out widget))
                    widget = instance.AddComponent<RewardItemWidget>();
                widget.EnsureReferences();
            }
            else
            {
                widget = CreateHeadlessRewardWidget(itemPool.Count, parent);
            }

            itemPool.Add(widget);
        }

        RewardItemWidget pooled = itemPool[index];
        if (pooled.transform.parent != parent)
            pooled.transform.SetParent(parent, false);

        return pooled;
    }

    private static RewardItemWidget CreateHeadlessRewardWidget(int index, Transform parent)
    {
        var root = new GameObject($"RewardItem_{index}", typeof(RectTransform));
        root.transform.SetParent(parent, false);

        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(root.transform, false);
        Image iconImage = iconGo.AddComponent<Image>();

        var amountGo = new GameObject("Amount", typeof(RectTransform));
        amountGo.transform.SetParent(root.transform, false);
        TextMeshProUGUI amountText = amountGo.AddComponent<TextMeshProUGUI>();

        RewardItemWidget widget = root.AddComponent<RewardItemWidget>();
        widget.BindReferences(iconImage, amountText);
        return widget;
    }

    private void DeactivateUnusedWidgets(int activeCount)
    {
        for (int i = activeCount; i < itemPool.Count; i++)
        {
            if (itemPool[i] != null && itemPool[i].gameObject.activeSelf)
                itemPool[i].gameObject.SetActive(false);
        }
    }

    private static void DeactivateNonPooledChildren(Transform container, List<RewardItemWidget> pool)
    {
        for (int i = 0; i < container.childCount; i++)
        {
            Transform child = container.GetChild(i);
            bool isPooled = false;

            for (int p = 0; p < pool.Count; p++)
            {
                if (pool[p] != null && pool[p].transform == child)
                {
                    isPooled = true;
                    break;
                }
            }

            if (!isPooled && child.gameObject.activeSelf)
                child.gameObject.SetActive(false);
        }
    }

    #endregion

    #region Button Handlers & Reward Granting

    private void OnCollectClicked()
    {
        if (isWaitingForAd)
            return;

        GameHaptics.Play(HapticEvent.UISelect);
        UIAudio.Play(UISoundType.ButtonClick);

        if (isDirectRewardMode || hasDoubledInCurrentSession)
        {
            EnsurePendingDirectBaseRewardGranted();
            UIAudio.Play(UISoundType.RewardClaim);
            CloseThroughManagerOrSelf();
            return;
        }

        if (bonusService == null)
            return;

        bonusService.CollectBonus(false, success =>
        {
            if (this == null)
                return;

            RefreshUI();
            if (success)
            {
                UIAudio.Play(UISoundType.RewardClaim);
                CloseThroughManagerOrSelf();
            }
        });
    }

    private void OnCollectAdClicked()
    {
        if (isWaitingForAd || hasDoubledInCurrentSession)
            return;

        GameHaptics.Play(HapticEvent.UISelect);
        UIAudio.Play(UISoundType.ButtonClick);

        if (isDirectRewardMode)
        {
            StartDirectRewardAdDouble();
            return;
        }

        if (bonusService == null || !bonusService.CanCollectBonus())
            return;

        int baseBonus = bonusService.CalculateBonusAmount();
        isWaitingForAd = true;
        RefreshUI(animateCurrency: false);

        bonusService.CollectBonus(true, success =>
        {
            isWaitingForAd = false;
            if (this == null)
                return;

            if (success)
            {
                hasDoubledInCurrentSession = true;
                displayedCoinValue = baseBonus * 2;
                UIAudio.Play(UISoundType.RewardClaim);
                RefreshUI(animateCurrency: true);
                PlayAllItemsPunchScale();
            }
            else
            {
                RefreshUI(animateCurrency: false);
            }
        });
    }

    private void StartDirectRewardAdDouble()
    {
        if (directRewardBaseCoins <= 0 && (directRewardBundle == null || directRewardBundle.IsEmpty))
            return;

        bool hasCoinsOnly = directRewardBundle == null
            || (directRewardBundle.CoinCount > 0 && directRewardBundle.GemCount == 0 && !directRewardBundle.HasType(RewardType.PowerUp));

        int multiplier = directRewardBaseAlreadyGranted ? 1 : 2;
        RewardBundle grantBundle = BuildDirectRewardBundle(multiplier);
        int extraCoins = directRewardBaseAlreadyGranted ? directRewardBaseCoins : (directRewardBaseCoins * 2);

        isWaitingForAd = true;
        RefreshUI(animateCurrency: false);
        ResolveServices();

        if (adService == null)
        {
            OnDirectAdDoubleCompleted(success: true, grantBundle);
            return;
        }

        if (hasCoinsOnly && extraCoins > 0)
        {
            RewardedAdPlacement placement = adService.IsAdAvailable(RewardedAdPlacement.CoinBonusMultiplier)
                ? RewardedAdPlacement.CoinBonusMultiplier
                : RewardedAdPlacement.LevelClearCoinDoubler;

            adService.WatchAdForReward(placement, extraCoins, success => OnDirectAdDoubleCompleted(success, bundleToGrant: null));
        }
        else
        {
            adService.WatchAdForReward(RewardedAdPlacement.BlindBoxDoubler, 0, success => OnDirectAdDoubleCompleted(success, grantBundle));
        }
    }

    private void OnDirectAdDoubleCompleted(bool success, RewardBundle bundleToGrant)
    {
        isWaitingForAd = false;
        if (this == null)
            return;

        if (success)
        {
            if (bundleToGrant != null)
                GrantDirectBundle(bundleToGrant, "RewardUI_AdDouble");

            directRewardBaseAlreadyGranted = true;
            hasDoubledInCurrentSession = true;
            UIAudio.Play(UISoundType.RewardClaim);
            RefreshUI(animateCurrency: true);
            PlayAllItemsPunchScale();
        }
        else
        {
            UIAudio.Play(UISoundType.ErrorOrLocked);
            RefreshUI(animateCurrency: false);
        }
    }

    private void EnsurePendingDirectBaseRewardGranted()
    {
        if (!isDirectRewardMode || directRewardBaseAlreadyGranted)
            return;

        RewardBundle baseBundle = BuildDirectRewardBundle(1);
        if (baseBundle.IsEmpty)
            return;

        GrantDirectBundle(baseBundle, "RewardUI_Collect");
        directRewardBaseAlreadyGranted = true;
    }

    private bool CanDoubleDirectRewardViaAd()
    {
        if (!allowDirectRewardAdDouble || hasDoubledInCurrentSession)
            return false;

        if (directRewardBundle != null && directRewardBundle.GemCount > 0)
            return false;

        bool hasCoins = directRewardBaseCoins > 0;
        bool hasPowerUp = directRewardBundle != null && directRewardBundle.HasType(RewardType.PowerUp);
        if (!hasCoins && !hasPowerUp)
            return false;

        if (adService == null)
            return true;

        if (hasPowerUp)
            return adService.IsAdAvailable(RewardedAdPlacement.BlindBoxDoubler);

        return adService.IsAdAvailable(RewardedAdPlacement.CoinBonusMultiplier)
            || adService.IsAdAvailable(RewardedAdPlacement.LevelClearCoinDoubler);
    }

    #endregion

    #region Entry & Bundle Helpers

    private RewardDisplayEntry CreateCoinEntry(int amount)
    {
        return new RewardDisplayEntry
        {
            Type = RewardType.Coins,
            BaseAmount = amount,
            Sprite = coinRewardSprite,
            Tint = Color.white,
            ShowNumber = true
        };
    }

    private void BuildDirectEntries(RewardBundle bundle, ShopItemDefinition sourceShopItem)
    {
        directEntries.Clear();

        if (bundle != null && !bundle.IsEmpty)
        {
            IReadOnlyList<RewardItem> items = bundle.Items;
            int totalCoins = 0;
            int totalGems = 0;
            int coinEntryIdx = -1;
            int gemEntryIdx = -1;
            var powerEntryIdxById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var addedCosmetics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < items.Count; i++)
            {
                RewardItem item = items[i];
                switch (item.Type)
                {
                    case RewardType.Coins:
                        if (item.Amount <= 0) break;
                        totalCoins += item.Amount;
                        if (coinEntryIdx < 0)
                        {
                            coinEntryIdx = directEntries.Count;
                            directEntries.Add(CreateCoinEntry(totalCoins));
                        }
                        else
                        {
                            RewardDisplayEntry updated = directEntries[coinEntryIdx];
                            updated.BaseAmount = totalCoins;
                            directEntries[coinEntryIdx] = updated;
                        }
                        break;

                    case RewardType.Gems:
                        if (item.Amount <= 0) break;
                        totalGems += item.Amount;
                        if (gemEntryIdx < 0)
                        {
                            gemEntryIdx = directEntries.Count;
                            directEntries.Add(new RewardDisplayEntry
                            {
                                Type = RewardType.Gems,
                                BaseAmount = totalGems,
                                Sprite = gemRewardSprite,
                                Tint = Color.white,
                                ShowNumber = true
                            });
                        }
                        else
                        {
                            RewardDisplayEntry updated = directEntries[gemEntryIdx];
                            updated.BaseAmount = totalGems;
                            directEntries[gemEntryIdx] = updated;
                        }
                        break;

                    case RewardType.PowerUp:
                        if (item.Amount <= 0 || string.IsNullOrEmpty(item.ItemId)) break;
                        if (powerEntryIdxById.TryGetValue(item.ItemId, out int existingPowerIdx))
                        {
                            RewardDisplayEntry updated = directEntries[existingPowerIdx];
                            updated.BaseAmount += item.Amount;
                            directEntries[existingPowerIdx] = updated;
                        }
                        else
                        {
                            ResolvePowerUpVisuals(item.ItemId, out _, out Sprite powerIcon);
                            powerEntryIdxById[item.ItemId] = directEntries.Count;
                            directEntries.Add(new RewardDisplayEntry
                            {
                                Type = RewardType.PowerUp,
                                BaseAmount = item.Amount,
                                ItemId = item.ItemId,
                                Sprite = powerIcon != null ? powerIcon : (sourceShopItem != null ? sourceShopItem.Icon : null),
                                Tint = Color.white,
                                ShowNumber = true
                            });
                        }
                        break;

                    case RewardType.Cosmetic:
                        if (string.IsNullOrEmpty(item.ItemId) || !addedCosmetics.Add(item.ItemId)) break;
                        CosmeticDefinition skinDef = CosmeticService.ResolveDefinition(item.ItemId);
                        Sprite skinSprite = skinDef != null && skinDef.Icon != null
                            ? skinDef.Icon
                            : (sourceShopItem != null ? sourceShopItem.Icon : null);
                        Color skinTint = skinDef != null ? skinDef.PlayerTint : Color.white;
                        directEntries.Add(new RewardDisplayEntry
                        {
                            Type = RewardType.Cosmetic,
                            BaseAmount = 1,
                            ItemId = item.ItemId,
                            Sprite = skinSprite,
                            Tint = skinTint,
                            ShowNumber = false
                        });
                        break;
                }
            }
        }

        if (directEntries.Count == 0 && sourceShopItem != null && sourceShopItem.Icon != null)
        {
            directEntries.Add(new RewardDisplayEntry
            {
                Type = RewardType.Coins,
                BaseAmount = 0,
                ItemId = sourceShopItem.ItemId,
                Sprite = sourceShopItem.Icon,
                Tint = Color.white,
                ShowNumber = false
            });
        }
        else if (directEntries.Count == 0 && directRewardBaseCoins > 0)
        {
            directEntries.Add(CreateCoinEntry(directRewardBaseCoins));
        }
    }

    private RewardBundle BuildDirectRewardBundle(int multiplier)
    {
        int factor = Mathf.Max(1, multiplier);
        var bundle = new RewardBundle();

        if (directRewardBundle != null && !directRewardBundle.IsEmpty)
        {
            IReadOnlyList<RewardItem> items = directRewardBundle.Items;
            for (int i = 0; i < items.Count; i++)
            {
                RewardItem item = items[i];
                if (item.Type == RewardType.Cosmetic)
                    bundle.Add(item);
                else if (item.Amount > 0)
                    bundle.Add(item.Type, item.Amount * factor, item.ItemId);
            }
        }
        else if (directRewardBaseCoins > 0)
        {
            bundle.Add(RewardType.Coins, directRewardBaseCoins * factor);
        }

        return bundle;
    }

    private static RewardBundle CloneBundle(RewardBundle source)
    {
        if (source == null || source.IsEmpty)
            return null;

        return new RewardBundle(source.Items);
    }

    private void ResolvePowerUpVisuals(string skillId, out string displayName, out Sprite icon)
    {
        PowerUpData resolvedData = PowerUpController.ResolveCatalogPowerUpData(skillId, powerUpAssets);
        if (resolvedData != null)
        {
            displayName = resolvedData.DisplayName;
            icon = resolvedData.Icon;
            return;
        }

        displayName = PowerUpController.GetFallbackDisplayName(skillId);
        icon = null;
    }

    private static void GrantDirectBundle(RewardBundle bundle, string reason)
    {
        if (bundle == null || bundle.IsEmpty)
            return;

        RewardService.ExecuteTransaction(new RewardTransaction
        {
            RequireUniqueRewardId = false,
            RejectIfSkillCapExceeded = false,
            Payout = bundle,
            Reason = reason
        });
    }

    #endregion

    #region Services, Bindings & Feedback

    private void ResolveServices()
    {
        if (bonusService == null)
            bonusService = CoinBonusService.Instance ?? FindAnyObjectByType<CoinBonusService>();

        if (adService == null)
            adService = AdRewardService.Instance ?? FindAnyObjectByType<AdRewardService>();
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;

        if (collectButton != null)
            collectButton.onClick.AddListener(OnCollectClicked);

        if (collectAdButton != null)
            collectAdButton.onClick.AddListener(OnCollectAdClicked);
    }

    private void UnbindButtons()
    {
        if (!buttonsBound)
            return;
        buttonsBound = false;

        if (collectButton != null)
            collectButton.onClick.RemoveListener(OnCollectClicked);

        if (collectAdButton != null)
            collectAdButton.onClick.RemoveListener(OnCollectAdClicked);
    }

    private void Subscribe()
    {
        if (subscribed)
            return;
        subscribed = true;

        if (bonusService != null)
            bonusService.OnCoinBonusClaimed += HandleBonusClaimed;
    }

    private void Unsubscribe()
    {
        if (!subscribed)
            return;
        subscribed = false;

        if (bonusService != null)
            bonusService.OnCoinBonusClaimed -= HandleBonusClaimed;
    }

    private void HandleBonusClaimed(int claimedAmount)
    {
        if (!isDirectRewardMode && !hasDoubledInCurrentSession)
            RefreshUI(animateCurrency: false);
    }

    private void PlayAllItemsPunchScale()
    {
        if (!Application.isPlaying)
            return;

        for (int i = 0; i < activeItems.Count; i++)
        {
            if (activeItems[i] != null && activeItems[i].gameObject.activeInHierarchy)
                activeItems[i].PlayPunchScale();
        }
    }

    private void KillPopupTweens()
    {
        for (int i = 0; i < itemPool.Count; i++)
        {
            if (itemPool[i] != null)
                itemPool[i].KillTweens();
        }
    }

    private void CloseThroughManagerOrSelf()
    {
        if (UIManager.Instance != null && UIManager.Instance.IsPanelOpen(UIPanelType.Reward))
            UIManager.Instance.ClosePanelIfOpen(UIPanelType.Reward);
        else
            CloseCoinBonus();
    }

    #endregion
}
