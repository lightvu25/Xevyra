using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime coordinator for the Event Card -> EventDetailPopup full-screen background stretch
/// transition and coordinated hide/restore animations on <see cref="EventPanelUI"/>.
/// </summary>
public sealed class EventCardHeroTransition
{
    public enum TransitionState
    {
        Idle = 0,
        Expanding = 1,
        Expanded = 2,
        Collapsing = 3
    }

    [Serializable]
    public struct Settings
    {
        [Min(0.01f)] public float panelHideDuration;
        [Min(0.01f)] public float panelShowDuration;
        [Min(0.01f)] public float expandDuration;
        [Min(0.01f)] public float collapseDuration;
        public float headerHideSlideY;
        [Range(0.5f, 1.2f)] public float otherCardHiddenScale;
        [Range(0.5f, 1.2f)] public float selectedCardContentHiddenScale;
        [Min(0f)] public float cardRestoreStagger;
        public Ease expandEase;
        public Ease collapseEase;
        public Ease panelHideEase;
        public Ease panelShowEase;

        public static Settings Default => new Settings
        {
            panelHideDuration = 0.15f,
            panelShowDuration = 0.22f,
            expandDuration = 0.35f,
            collapseDuration = 0.32f,
            headerHideSlideY = 24f,
            otherCardHiddenScale = 0.94f,
            selectedCardContentHiddenScale = 0.92f,
            cardRestoreStagger = 0.025f,
            expandEase = Ease.OutCubic,
            collapseEase = Ease.InOutCubic,
            panelHideEase = Ease.OutQuad,
            panelShowEase = Ease.OutCubic
        };
    }

    private struct BgSnapshot
    {
        public Transform originalParent;
        public int originalSiblingIndex;
        public Vector2 anchorMin;
        public Vector2 anchorMax;
        public Vector2 pivot;
        public Vector2 anchoredPosition;
        public Vector2 sizeDelta;
        public Vector3 localScale;
        public Quaternion localRotation;
        public bool raycastTarget;
        public bool maskable;
    }

    private struct TrackedElement
    {
        public RectTransform rect;
        public CanvasGroup canvasGroup;
        public Vector2 baseAnchoredPosition;
        public Vector3 baseLocalScale;
        public float baseAlpha;
        public bool baseInteractable;
        public bool baseBlocksRaycasts;
        public bool hadCanvasGroup;
        public bool slideOnHide;
        public float hiddenScaleFactor;
        public int restoreOrder;
    }

    /// <summary>
    /// Allows EditMode tests to inspect tween creation and intermediate animation states.
    /// Defaults to false so normal EditMode tests settle synchronously without frame delays.
    /// </summary>
    public static bool ForceAnimatedInEditModeForTesting;

    private static readonly Vector3[] CornersScratch = new Vector3[4];

    private readonly List<TrackedElement> trackedElements = new List<TrackedElement>();
    private readonly List<RectTransform> childScratch = new List<RectTransform>();
    private readonly HashSet<RectTransform> trackedSet = new HashSet<RectTransform>();

    private Sequence activeSequence;
    private GameObject ownerGameObject;
    private EventBannerCardWidget activeCard;
    private RectTransform hostRect;
    private RectTransform activeMovingRect;
    private Image activeMovingImage;
    private Image originalCardBgImage;
    private bool isProxyClone;
    private BgSnapshot bgSnapshot;

    private Vector2 savedStartPos;
    private Vector2 savedStartSize;
    private float insetLeft;
    private float insetBottom;
    private float insetRight;
    private float insetTop;

    private ScrollRect lockedScrollRect;
    private bool wasScrollEnabled;

    public TransitionState State { get; private set; } = TransitionState.Idle;
    public bool IsBusy => State == TransitionState.Expanding || State == TransitionState.Collapsing;
    public bool HasActiveHero => activeMovingRect != null && State != TransitionState.Idle;
    public EventBannerCardWidget ActiveCard => activeCard;
    public RectTransform ActiveMovingRect => activeMovingRect;

    private static bool ShouldAnimateNow => Application.isPlaying || ForceAnimatedInEditModeForTesting;

    public static bool TryComputeRectInHostSpace(
        RectTransform source,
        RectTransform host,
        out Vector2 anchoredPos,
        out Vector2 size)
    {
        anchoredPos = Vector2.zero;
        size = Vector2.zero;

        if (source == null || host == null)
            return false;

        Canvas.ForceUpdateCanvases();
        source.GetWorldCorners(CornersScratch);

        Vector3 bl = host.InverseTransformPoint(CornersScratch[0]);
        Vector3 tr = host.InverseTransformPoint(CornersScratch[2]);

        size = new Vector2(Mathf.Abs(tr.x - bl.x), Mathf.Abs(tr.y - bl.y));
        Vector2 centerLocal = new Vector2((bl.x + tr.x) * 0.5f, (bl.y + tr.y) * 0.5f);
        anchoredPos = centerLocal - host.rect.center;

        return size.x > 0.01f && size.y > 0.01f;
    }

    public void BeginExpand(
        EventPanelUI panel,
        Transform bannerContainer,
        IReadOnlyList<EventBannerCardWidget> cards,
        EventBannerCardWidget selectedCard,
        EventDetailPopupUI popup,
        Settings settings,
        Action onExpandComplete)
    {
        if (IsBusy)
            return;

        if (HasActiveHero)
            ForceResetImmediate();

        if (panel == null || selectedCard == null || selectedCard.HeroTransitionTargetImage == null)
        {
            onExpandComplete?.Invoke();
            return;
        }

        settings = SanitizeSettings(settings);
        ownerGameObject = panel.gameObject;
        activeCard = selectedCard;
        hostRect = ResolveHostRect(panel, popup);

        if (hostRect == null || !PrepareHeroBackground(selectedCard, hostRect))
        {
            ClearState();
            onExpandComplete?.Invoke();
            return;
        }

        LockScrollRect(bannerContainer);
        CollectHideElements(panel, bannerContainer, cards, selectedCard, settings);
        selectedCard.SetBannerInteractable(false);

        ResolveTargetFullScreenRect(popup, hostRect, out Vector2 targetPos, out Vector2 targetSize);
        State = TransitionState.Expanding;

        if (!ShouldAnimateNow)
        {
            ApplyHiddenStatesImmediate(settings);
            activeMovingRect.anchoredPosition = targetPos;
            activeMovingRect.sizeDelta = targetSize;
            State = TransitionState.Expanded;
            onExpandComplete?.Invoke();
            PlaceHeroBehindPopup(popup);
            return;
        }

        KillActiveSequence();
        activeSequence = DOTween.Sequence().SetUpdate(true).SetLink(ownerGameObject);

        for (int i = 0; i < trackedElements.Count; i++)
        {
            TrackedElement elem = trackedElements[i];
            if (elem.canvasGroup != null)
            {
                elem.canvasGroup.DOKill();
                elem.canvasGroup.interactable = false;
                elem.canvasGroup.blocksRaycasts = false;
                activeSequence.Insert(0f, elem.canvasGroup
                    .DOFade(0f, settings.panelHideDuration)
                    .SetEase(settings.panelHideEase)
                    .SetUpdate(true));
            }

            if (elem.rect != null)
            {
                elem.rect.DOKill();
                if (elem.slideOnHide)
                {
                    Vector2 slidePos = elem.baseAnchoredPosition + new Vector2(0f, settings.headerHideSlideY);
                    activeSequence.Insert(0f, elem.rect
                        .DOAnchorPos(slidePos, settings.panelHideDuration)
                        .SetEase(settings.panelHideEase)
                        .SetUpdate(true));
                }

                activeSequence.Insert(0f, elem.rect
                    .DOScale(elem.baseLocalScale * elem.hiddenScaleFactor, settings.panelHideDuration)
                    .SetEase(settings.panelHideEase)
                    .SetUpdate(true));
            }
        }

        activeMovingRect.DOKill();
        activeSequence.Insert(0f, activeMovingRect
            .DOAnchorPos(targetPos, settings.expandDuration)
            .SetEase(settings.expandEase)
            .SetUpdate(true));
        activeSequence.Insert(0f, activeMovingRect
            .DOSizeDelta(targetSize, settings.expandDuration)
            .SetEase(settings.expandEase)
            .SetUpdate(true));

        activeSequence.OnComplete(() =>
        {
            activeSequence = null;
            State = TransitionState.Expanded;
            onExpandComplete?.Invoke();
            PlaceHeroBehindPopup(popup);
        });
    }

    public bool EnsureExpandedStateForExistingPopup(
        EventPanelUI panel,
        Transform bannerContainer,
        IReadOnlyList<EventBannerCardWidget> cards,
        EventBannerCardWidget selectedCard,
        EventDetailPopupUI popup,
        Settings settings)
    {
        if (HasActiveHero)
            return true;

        if (panel == null || selectedCard == null || selectedCard.HeroTransitionTargetImage == null)
            return false;

        settings = SanitizeSettings(settings);
        ownerGameObject = panel.gameObject;
        activeCard = selectedCard;
        hostRect = ResolveHostRect(panel, popup);

        if (hostRect == null || !PrepareHeroBackground(selectedCard, hostRect))
        {
            ClearState();
            return false;
        }

        LockScrollRect(bannerContainer);
        CollectHideElements(panel, bannerContainer, cards, selectedCard, settings);
        selectedCard.SetBannerInteractable(false);

        ApplyHiddenStatesImmediate(settings);
        ResolveTargetFullScreenRect(popup, hostRect, out Vector2 targetPos, out Vector2 targetSize);
        activeMovingRect.anchoredPosition = targetPos;
        activeMovingRect.sizeDelta = targetSize;

        State = TransitionState.Expanded;
        PlaceHeroBehindPopup(popup);
        return true;
    }

    public void PlaceHeroBehindPopup(EventDetailPopupUI popup)
    {
        if (activeMovingRect == null || popup == null)
            return;

        if (activeMovingRect.parent != popup.transform.parent)
            return;

        int popupIndex = popup.transform.GetSiblingIndex();
        int desiredIndex = activeMovingRect.GetSiblingIndex() < popupIndex
            ? Mathf.Max(0, popupIndex - 1)
            : popupIndex;
        activeMovingRect.SetSiblingIndex(desiredIndex);
    }

    public bool BeginCollapse(
        EventDetailPopupUI popup,
        Settings settings,
        Action onPopupReadyToClose,
        Action onCollapseComplete)
    {
        if (State == TransitionState.Collapsing)
            return true;

        if (!HasActiveHero || popup == null)
            return false;

        settings = SanitizeSettings(settings);
        State = TransitionState.Collapsing;
        KillActiveSequence();

        PlaceHeroBehindPopup(popup);

        popup.PlayContentHideAnimation(() =>
        {
            onPopupReadyToClose?.Invoke();

            if (activeMovingRect == null)
            {
                RestoreAllTrackedElementsImmediate();
                RestoreScrollRect();
                ClearState();
                onCollapseComplete?.Invoke();
                return;
            }

            ComputeCollapseDestination(out Vector2 destPos, out Vector2 destSize);

            if (!ShouldAnimateNow)
            {
                activeMovingRect.anchoredPosition = destPos;
                activeMovingRect.sizeDelta = destSize;
                RestoreHeroBackgroundImmediate();
                RestoreAllTrackedElementsImmediate();
                RestoreScrollRect();
                ClearState();
                onCollapseComplete?.Invoke();
                return;
            }

            GameObject linkTarget = ownerGameObject != null ? ownerGameObject : popup.gameObject;
            activeMovingRect.DOKill();
            activeSequence = DOTween.Sequence().SetUpdate(true).SetLink(linkTarget);

            activeSequence.Insert(0f, activeMovingRect
                .DOAnchorPos(destPos, settings.collapseDuration)
                .SetEase(settings.collapseEase)
                .SetUpdate(true));
            activeSequence.Insert(0f, activeMovingRect
                .DOSizeDelta(destSize, settings.collapseDuration)
                .SetEase(settings.collapseEase)
                .SetUpdate(true));

            activeSequence.InsertCallback(
                settings.collapseDuration,
                () => RestoreHeroBackgroundImmediate(killTweens: false));

            float revealStart = settings.collapseDuration;
            for (int i = 0; i < trackedElements.Count; i++)
            {
                TrackedElement elem = trackedElements[i];
                float itemDelay = revealStart + Mathf.Max(0, elem.restoreOrder) * settings.cardRestoreStagger;

                if (elem.canvasGroup != null)
                {
                    elem.canvasGroup.DOKill();
                    activeSequence.Insert(itemDelay, elem.canvasGroup
                        .DOFade(elem.baseAlpha, settings.panelShowDuration)
                        .SetEase(settings.panelShowEase)
                        .SetUpdate(true));
                }

                if (elem.rect != null)
                {
                    elem.rect.DOKill();
                    if (elem.slideOnHide)
                    {
                        activeSequence.Insert(itemDelay, elem.rect
                            .DOAnchorPos(elem.baseAnchoredPosition, settings.panelShowDuration)
                            .SetEase(settings.panelShowEase)
                            .SetUpdate(true));
                    }

                    activeSequence.Insert(itemDelay, elem.rect
                        .DOScale(elem.baseLocalScale, settings.panelShowDuration)
                        .SetEase(settings.panelShowEase)
                        .SetUpdate(true));
                }
            }

            activeSequence.OnComplete(() =>
            {
                activeSequence = null;
                RestoreAllTrackedElementsImmediate();
                RestoreScrollRect();
                ClearState();
                onCollapseComplete?.Invoke();
            });
        });

        return true;
    }

    public void ForceResetImmediate()
    {
        KillActiveSequence();
        RestoreHeroBackgroundImmediate();
        RestoreAllTrackedElementsImmediate();
        RestoreScrollRect();
        ClearState();
    }

    private void KillActiveSequence()
    {
        if (activeSequence != null)
        {
            activeSequence.Kill();
            activeSequence = null;
        }
    }

    private static Settings SanitizeSettings(Settings s)
    {
        s.panelHideDuration = Mathf.Max(0.01f, s.panelHideDuration);
        s.panelShowDuration = Mathf.Max(0.01f, s.panelShowDuration);
        s.expandDuration = Mathf.Max(0.01f, s.expandDuration);
        s.collapseDuration = Mathf.Max(0.01f, s.collapseDuration);
        s.cardRestoreStagger = Mathf.Max(0f, s.cardRestoreStagger);
        if (s.otherCardHiddenScale <= 0f) s.otherCardHiddenScale = 0.94f;
        if (s.selectedCardContentHiddenScale <= 0f) s.selectedCardContentHiddenScale = 0.92f;
        return s;
    }

    private static RectTransform ResolveHostRect(EventPanelUI panel, EventDetailPopupUI popup)
    {
        if (popup != null && popup.transform.parent is RectTransform popupParent)
            return popupParent;

        Canvas rootCanvas = panel != null ? panel.GetComponentInParent<Canvas>(true) : null;
        if (rootCanvas != null && rootCanvas.rootCanvas.transform is RectTransform canvasRect)
            return canvasRect;

        return panel != null ? panel.transform as RectTransform : null;
    }

    private static void ResolveTargetFullScreenRect(
        EventDetailPopupUI popup,
        RectTransform host,
        out Vector2 targetPos,
        out Vector2 targetSize)
    {
        if (popup != null && popup.transform is RectTransform popupRect
            && TryComputeRectInHostSpace(popupRect, host, out targetPos, out targetSize)
            && targetSize.x > 1f && targetSize.y > 1f)
        {
            return;
        }

        targetPos = Vector2.zero;
        if (host != null && host.rect.width > 1f && host.rect.height > 1f)
            targetSize = host.rect.size;
        else
            targetSize = new Vector2(1080f, 1920f);
    }

    private bool PrepareHeroBackground(EventBannerCardWidget selectedCard, RectTransform host)
    {
        Image bgImage = selectedCard.HeroTransitionTargetImage;
        if (bgImage == null || !(bgImage.transform is RectTransform bgRect))
            return false;

        originalCardBgImage = bgImage;

        bool hasMeasuredBg = TryComputeRectInHostSpace(bgRect, host, out savedStartPos, out savedStartSize);
        if (!hasMeasuredBg)
        {
            savedStartPos = Vector2.zero;
            savedStartSize = new Vector2(
                Mathf.Max(100f, bgRect.rect.width > 1f ? bgRect.rect.width : bgRect.sizeDelta.x),
                Mathf.Max(100f, bgRect.rect.height > 1f ? bgRect.rect.height : bgRect.sizeDelta.y));
        }

        if (selectedCard.transform is RectTransform cardRect
            && TryComputeRectInHostSpace(cardRect, host, out Vector2 cardPos, out Vector2 cardSize))
        {
            insetLeft = (savedStartPos.x - savedStartSize.x * 0.5f) - (cardPos.x - cardSize.x * 0.5f);
            insetBottom = (savedStartPos.y - savedStartSize.y * 0.5f) - (cardPos.y - cardSize.y * 0.5f);
            insetRight = (cardPos.x + cardSize.x * 0.5f) - (savedStartPos.x + savedStartSize.x * 0.5f);
            insetTop = (cardPos.y + cardSize.y * 0.5f) - (savedStartPos.y + savedStartSize.y * 0.5f);
        }
        else
        {
            insetLeft = insetBottom = insetRight = insetTop = 0f;
        }

        if (bgImage.transform != selectedCard.transform)
        {
            isProxyClone = false;
            bgSnapshot = new BgSnapshot
            {
                originalParent = bgRect.parent,
                originalSiblingIndex = bgRect.GetSiblingIndex(),
                anchorMin = bgRect.anchorMin,
                anchorMax = bgRect.anchorMax,
                pivot = bgRect.pivot,
                anchoredPosition = bgRect.anchoredPosition,
                sizeDelta = bgRect.sizeDelta,
                localScale = bgRect.localScale,
                localRotation = bgRect.localRotation,
                raycastTarget = bgImage.raycastTarget,
                maskable = bgImage.maskable
            };

            bgRect.SetParent(host, false);
            bgRect.anchorMin = new Vector2(0.5f, 0.5f);
            bgRect.anchorMax = new Vector2(0.5f, 0.5f);
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.localRotation = Quaternion.identity;
            bgRect.localScale = Vector3.one;
            bgRect.anchoredPosition = savedStartPos;
            bgRect.sizeDelta = savedStartSize;

            bgImage.maskable = false;
            bgImage.raycastTarget = true;

            activeMovingRect = bgRect;
            activeMovingImage = bgImage;
        }
        else
        {
            isProxyClone = true;
            var proxyGo = new GameObject("EventCardHeroBgProxy", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform proxyRect = (RectTransform)proxyGo.transform;
            proxyRect.SetParent(host, false);
            proxyRect.anchorMin = new Vector2(0.5f, 0.5f);
            proxyRect.anchorMax = new Vector2(0.5f, 0.5f);
            proxyRect.pivot = new Vector2(0.5f, 0.5f);
            proxyRect.localRotation = Quaternion.identity;
            proxyRect.localScale = Vector3.one;
            proxyRect.anchoredPosition = savedStartPos;
            proxyRect.sizeDelta = savedStartSize;

            Image proxyImg = proxyGo.GetComponent<Image>();
            proxyImg.sprite = bgImage.sprite;
            proxyImg.type = bgImage.type;
            proxyImg.color = bgImage.color;
            proxyImg.material = bgImage.material;
            proxyImg.pixelsPerUnitMultiplier = bgImage.pixelsPerUnitMultiplier;
            proxyImg.fillCenter = bgImage.fillCenter;
            proxyImg.preserveAspect = bgImage.preserveAspect;
            proxyImg.maskable = false;
            proxyImg.raycastTarget = true;

            bgImage.enabled = false;

            activeMovingRect = proxyRect;
            activeMovingImage = proxyImg;
        }

        return true;
    }

    private void ComputeCollapseDestination(out Vector2 destPos, out Vector2 destSize)
    {
        if (activeCard != null && activeCard.transform is RectTransform cardRect && hostRect != null
            && TryComputeRectInHostSpace(cardRect, hostRect, out Vector2 cardPos, out Vector2 cardSize))
        {
            destSize = new Vector2(
                Mathf.Max(1f, cardSize.x - insetLeft - insetRight),
                Mathf.Max(1f, cardSize.y - insetBottom - insetTop));
            destPos = new Vector2(
                cardPos.x + (insetLeft - insetRight) * 0.5f,
                cardPos.y + (insetBottom - insetTop) * 0.5f);
            return;
        }

        destPos = savedStartPos;
        destSize = savedStartSize;
    }

    private void RestoreHeroBackgroundImmediate() => RestoreHeroBackgroundImmediate(killTweens: true);

    private void RestoreHeroBackgroundImmediate(bool killTweens)
    {
        if (activeMovingRect == null)
            return;

        if (killTweens)
            activeMovingRect.DOKill();

        if (isProxyClone)
        {
            if (originalCardBgImage != null)
                originalCardBgImage.enabled = true;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(activeMovingRect.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(activeMovingRect.gameObject);
        }
        else
        {
            if (bgSnapshot.originalParent != null)
            {
                activeMovingRect.SetParent(bgSnapshot.originalParent, false);
                int maxIdx = Mathf.Max(0, bgSnapshot.originalParent.childCount - 1);
                activeMovingRect.SetSiblingIndex(Mathf.Clamp(bgSnapshot.originalSiblingIndex, 0, maxIdx));
            }

            activeMovingRect.anchorMin = bgSnapshot.anchorMin;
            activeMovingRect.anchorMax = bgSnapshot.anchorMax;
            activeMovingRect.pivot = bgSnapshot.pivot;
            activeMovingRect.anchoredPosition = bgSnapshot.anchoredPosition;
            activeMovingRect.sizeDelta = bgSnapshot.sizeDelta;
            activeMovingRect.localScale = bgSnapshot.localScale;
            activeMovingRect.localRotation = bgSnapshot.localRotation;

            if (activeMovingImage != null)
            {
                activeMovingImage.raycastTarget = bgSnapshot.raycastTarget;
                activeMovingImage.maskable = bgSnapshot.maskable;
            }
        }

        activeMovingRect = null;
        activeMovingImage = null;
        originalCardBgImage = null;
        isProxyClone = false;
    }

    private void LockScrollRect(Transform bannerContainer)
    {
        if (bannerContainer == null)
            return;

        lockedScrollRect = bannerContainer.GetComponentInParent<ScrollRect>(true);
        if (lockedScrollRect != null)
        {
            wasScrollEnabled = lockedScrollRect.enabled;
            lockedScrollRect.StopMovement();
            lockedScrollRect.enabled = false;
        }
    }

    private void RestoreScrollRect()
    {
        if (lockedScrollRect != null)
        {
            lockedScrollRect.enabled = wasScrollEnabled;
            lockedScrollRect = null;
        }
    }

    private void CollectHideElements(
        EventPanelUI panel,
        Transform bannerContainer,
        IReadOnlyList<EventBannerCardWidget> cards,
        EventBannerCardWidget selectedCard,
        Settings settings)
    {
        trackedElements.Clear();
        trackedSet.Clear();

        // 1. Direct children of EventPanelUI outside the scroll branch (e.g., Title "EVENTS", Close button)
        if (panel != null)
        {
            Transform panelTransform = panel.transform;
            for (int i = 0; i < panelTransform.childCount; i++)
            {
                Transform child = panelTransform.GetChild(i);
                if (!child.gameObject.activeSelf)
                    continue;

                if (bannerContainer != null && (child == bannerContainer || bannerContainer.IsChildOf(child)))
                    continue;

                if (child is RectTransform childRect)
                {
                    AddTrackedElement(
                        childRect,
                        slideOnHide: true,
                        hiddenScaleFactor: 0.96f,
                        restoreOrder: 0);
                }
            }
        }

        // 2. Non-selected event cards inside BannerContainer (never tween anchoredPosition inside VerticalLayoutGroup)
        int cardOrder = 1;
        if (cards != null)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                EventBannerCardWidget card = cards[i];
                if (card == null || card == selectedCard || !card.gameObject.activeSelf)
                    continue;

                if (card.transform is RectTransform cardRect)
                {
                    AddTrackedElement(
                        cardRect,
                        slideOnHide: false,
                        hiddenScaleFactor: settings.otherCardHiddenScale,
                        restoreOrder: cardOrder++);
                }
            }
        }

        // 3. Selected card's own UI children (EventBanner, TitleText, Date, Reward), excluding Background
        if (selectedCard != null)
        {
            selectedCard.CollectNonBackgroundVisualChildren(childScratch);
            for (int i = 0; i < childScratch.Count; i++)
            {
                RectTransform innerRect = childScratch[i];
                if (innerRect == null || !innerRect.gameObject.activeSelf)
                    continue;

                AddTrackedElement(
                    innerRect,
                    slideOnHide: false,
                    hiddenScaleFactor: settings.selectedCardContentHiddenScale,
                    restoreOrder: 1);
            }
        }
    }

    private void AddTrackedElement(
        RectTransform rect,
        bool slideOnHide,
        float hiddenScaleFactor,
        int restoreOrder)
    {
        if (rect == null || !trackedSet.Add(rect))
            return;

        CanvasGroup existingCg = rect.GetComponent<CanvasGroup>();
        bool hadCg = existingCg != null;
        CanvasGroup cg = hadCg ? existingCg : rect.gameObject.AddComponent<CanvasGroup>();

        trackedElements.Add(new TrackedElement
        {
            rect = rect,
            canvasGroup = cg,
            baseAnchoredPosition = rect.anchoredPosition,
            baseLocalScale = rect.localScale,
            baseAlpha = hadCg ? cg.alpha : 1f,
            baseInteractable = hadCg ? cg.interactable : true,
            baseBlocksRaycasts = hadCg ? cg.blocksRaycasts : true,
            hadCanvasGroup = hadCg,
            slideOnHide = slideOnHide,
            hiddenScaleFactor = hiddenScaleFactor,
            restoreOrder = restoreOrder
        });
    }

    private void ApplyHiddenStatesImmediate(Settings settings)
    {
        for (int i = 0; i < trackedElements.Count; i++)
        {
            TrackedElement elem = trackedElements[i];
            if (elem.canvasGroup != null)
            {
                elem.canvasGroup.DOKill();
                elem.canvasGroup.alpha = 0f;
                elem.canvasGroup.interactable = false;
                elem.canvasGroup.blocksRaycasts = false;
            }

            if (elem.rect != null)
            {
                elem.rect.DOKill();
                if (elem.slideOnHide)
                    elem.rect.anchoredPosition = elem.baseAnchoredPosition + new Vector2(0f, settings.headerHideSlideY);
                elem.rect.localScale = elem.baseLocalScale * elem.hiddenScaleFactor;
            }
        }
    }

    private void RestoreAllTrackedElementsImmediate()
    {
        for (int i = 0; i < trackedElements.Count; i++)
        {
            TrackedElement elem = trackedElements[i];
            if (elem.canvasGroup != null)
            {
                elem.canvasGroup.DOKill();
                elem.canvasGroup.alpha = elem.baseAlpha;
                elem.canvasGroup.interactable = elem.baseInteractable;
                elem.canvasGroup.blocksRaycasts = elem.baseBlocksRaycasts;
            }

            if (elem.rect != null)
            {
                elem.rect.DOKill();
                if (elem.slideOnHide)
                    elem.rect.anchoredPosition = elem.baseAnchoredPosition;
                elem.rect.localScale = elem.baseLocalScale;
            }
        }

        if (activeCard != null)
            activeCard.SetBannerInteractable(true);

        trackedElements.Clear();
        trackedSet.Clear();
    }

    private void ClearState()
    {
        activeCard = null;
        hostRect = null;
        ownerGameObject = null;
        State = TransitionState.Idle;
    }
}
