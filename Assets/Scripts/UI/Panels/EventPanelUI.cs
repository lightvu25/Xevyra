using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Live-Ops Events Screen Overlay (<see cref="UIPanelType.Event"/>) hosted in MainMenu's TabBar.
/// Displays scrollable event banners (background, icon, title, countdown, reward) and opens the
/// event's detail popup or target action.
/// </summary>
public class EventPanelUI : MonoBehaviour, IUIPanel
{
    [Header("Data")]
    [SerializeField] private EventDatabase eventDatabase;

    [Header("Banner Feed")]
    [SerializeField] private Transform bannerContainer;
    [SerializeField] private GameObject bannerCardPrefab;
    [SerializeField] private GameObject emptyStateRoot;

    [Header("Detail UI & Navigation")]
    [Tooltip("Optional explicit reference; falls back to UIManager.GetPanel<EventDetailPopupUI>(UIPanelType.EventDetail).")]
    [SerializeField] private EventDetailPopupUI eventDetailPopup;
    [SerializeField] private Button closeButton;

    [Header("Optional Animation (Leave Empty for No Panel Animation)")]
    [SerializeField] private UIPanelAnimator panelAnimator;

    [Header("Card Expand Transition (DOTween)")]
    [SerializeField] private bool enableCardExpandTransition = true;
    [SerializeField] private EventCardHeroTransition.Settings transitionSettings = EventCardHeroTransition.Settings.Default;

    private readonly List<EventBannerCardWidget> spawnedCards = new List<EventBannerCardWidget>();
    private readonly List<GameEventDefinition> visibleEventsScratch = new List<GameEventDefinition>();
    private readonly EventCardHeroTransition heroTransition = new EventCardHeroTransition();
    private bool buttonsBound;
    private bool subscribed;
    private bool pendingBannerRebuildAfterTransition;

    public EventDatabase EventDatabase => eventDatabase;
    public IReadOnlyList<EventBannerCardWidget> SpawnedCards => spawnedCards;
    public EventCardHeroTransition HeroTransition => heroTransition;

    private void Awake()
    {
        BindButtons();
    }

    private void OnEnable()
    {
        BindButtons();
        Subscribe();
        RefreshBanners();
    }

    private void OnDisable()
    {
        heroTransition.ForceResetImmediate();
        pendingBannerRebuildAfterTransition = false;
        Unsubscribe();
    }

    private void OnDestroy()
    {
        heroTransition.ForceResetImmediate();
        pendingBannerRebuildAfterTransition = false;
        Unsubscribe();
        UnbindButtons();
    }

    public void Show()
    {
        BindButtons();
        if (eventDetailPopup != null
            && (UIManager.Instance == null || !UIManager.Instance.IsPanelOpen(UIPanelType.EventDetail))
            && eventDetailPopup.gameObject.activeSelf)
        {
            eventDetailPopup.gameObject.SetActive(false);
        }

        if (panelAnimator != null)
            panelAnimator.PlayIn();
        else
            gameObject.SetActive(true);

        RefreshBanners();
    }

    public void Hide()
    {
        heroTransition.ForceResetImmediate();
        pendingBannerRebuildAfterTransition = false;

        if (panelAnimator != null && gameObject.activeInHierarchy)
            panelAnimator.PlayOut(() => gameObject.SetActive(false));
        else
            gameObject.SetActive(false);
    }

    public void RefreshBanners()
    {
        if (bannerContainer == null || bannerCardPrefab == null)
            return;

        if (heroTransition.HasActiveHero || heroTransition.IsBusy)
        {
            if (DoesSpawnedListMatchVisibleEvents())
            {
                RefreshExistingCardsInPlace();
                return;
            }

            RefreshExistingCardsInPlace();
            pendingBannerRebuildAfterTransition = true;
            return;
        }

        for (int i = 0; i < spawnedCards.Count; i++)
        {
            if (spawnedCards[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(spawnedCards[i].gameObject);
                else
                    DestroyImmediate(spawnedCards[i].gameObject);
            }
        }
        spawnedCards.Clear();

        if (eventDatabase != null)
        {
            eventDatabase.GetVisibleEvents(visibleEventsScratch);
            for (int i = 0; i < visibleEventsScratch.Count; i++)
            {
                GameEventDefinition def = visibleEventsScratch[i];
                GameObject cardObj = Instantiate(bannerCardPrefab, bannerContainer, false);
                if (!cardObj.TryGetComponent(out EventBannerCardWidget card))
                {
                    Debug.LogError("[EventPanelUI] Assigned bannerCardPrefab is missing EventBannerCardWidget component.", this);
                    if (Application.isPlaying)
                        Destroy(cardObj);
                    else
                        DestroyImmediate(cardObj);
                    break;
                }

                cardObj.transform.localScale = Vector3.one;
                cardObj.SetActive(true);
                card.Setup(def, HandleBannerClicked);
                spawnedCards.Add(card);
            }
        }

        if (bannerContainer is RectTransform containerRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
            ScrollRect scroll = containerRect.GetComponentInParent<ScrollRect>();
            if (scroll != null)
                scroll.verticalNormalizedPosition = 1f;
        }

        if (emptyStateRoot != null && emptyStateRoot != bannerCardPrefab)
            emptyStateRoot.SetActive(spawnedCards.Count == 0);
    }

    private void HandleBannerClicked(EventBannerCardWidget card)
    {
        if (card == null || card.EventDefinition == null)
            return;

        if (SceneLoader.State != SceneTransitionState.Idle)
            return;

        if (heroTransition.IsBusy)
            return;

        GameHaptics.Play(HapticEvent.UISelect);
        UIAudio.Play(UISoundType.ButtonClick);

        GameEventDefinition def = card.EventDefinition;
        if (def.BannerAction == EventBannerActionType.OpenEventDetailPopup)
        {
            EventDetailPopupUI popup = ResolveDetailPopup();

            if (enableCardExpandTransition && popup != null && card.HeroTransitionTargetImage != null)
            {
                heroTransition.BeginExpand(
                    this,
                    bannerContainer,
                    spawnedCards,
                    card,
                    popup,
                    transitionSettings,
                    onExpandComplete: () => OpenDetailPopupAfterExpand(popup, def));
                return;
            }

            OpenDetailPopupAfterExpand(popup, def);
            return;
        }

        if (def.BannerAction == EventBannerActionType.StartRunnerMode && !EventService.IsEventActive(def))
        {
            UIAudio.Play(UISoundType.ErrorOrLocked);
            Debug.LogError($"[EventPanelUI] Cannot launch Runner for expired event '{def.EventId}'.", this);
            RefreshBanners();
            return;
        }

        EventDetailPopupUI.ExecuteEventAction(def.BannerAction, def.CtaTargetPanel, def.CtaRunnerMode, originatingEvent: def);
    }

    private EventDetailPopupUI ResolveDetailPopup()
    {
        return eventDetailPopup != null
            ? eventDetailPopup
            : UIManager.Instance?.GetPanel<EventDetailPopupUI>(UIPanelType.EventDetail);
    }

    private static void OpenDetailPopupAfterExpand(EventDetailPopupUI popup, GameEventDefinition def)
    {
        if (popup != null)
            popup.BindEvent(def);

        if (UIManager.Instance != null && UIManager.Instance.IsPanelRegistered(UIPanelType.EventDetail))
            UIManager.Instance.PushPopup(UIPanelType.EventDetail);
        else if (popup != null)
            popup.Show();
    }

    public bool TryCloseDetailWithCardCollapse(EventDetailPopupUI popup)
    {
        if (!enableCardExpandTransition || popup == null || !gameObject.activeInHierarchy)
            return false;

        if (heroTransition.State == EventCardHeroTransition.TransitionState.Collapsing)
            return true;

        if (!heroTransition.HasActiveHero)
        {
            EventBannerCardWidget matchingCard = FindCardForEvent(popup.BoundEvent);
            if (matchingCard == null || matchingCard.HeroTransitionTargetImage == null)
                return false;

            if (!heroTransition.EnsureExpandedStateForExistingPopup(
                    this,
                    bannerContainer,
                    spawnedCards,
                    matchingCard,
                    popup,
                    transitionSettings))
            {
                return false;
            }
        }

        return heroTransition.BeginCollapse(
            popup,
            transitionSettings,
            onPopupReadyToClose: () => CloseDetailPopupImmediately(popup),
            onCollapseComplete: HandleAfterDetailCollapseComplete);
    }

    public void CancelHeroTransitionImmediate()
    {
        heroTransition.ForceResetImmediate();
        if (pendingBannerRebuildAfterTransition && gameObject.activeInHierarchy)
        {
            pendingBannerRebuildAfterTransition = false;
            RefreshBanners();
        }
    }

    public void NotifyDetailPopupHiddenExternally()
    {
        if (heroTransition.HasActiveHero && heroTransition.State != EventCardHeroTransition.TransitionState.Collapsing)
            CancelHeroTransitionImmediate();
    }

    private static void CloseDetailPopupImmediately(EventDetailPopupUI popup)
    {
        if (popup != null)
            popup.PrepareImmediateCloseFromHeroTransition();

        if (UIManager.Instance != null && UIManager.Instance.IsPanelOpen(UIPanelType.EventDetail))
            UIManager.Instance.ClosePanelIfOpen(UIPanelType.EventDetail);
        else if (popup != null)
            popup.Hide();
    }

    private void HandleAfterDetailCollapseComplete()
    {
        if (pendingBannerRebuildAfterTransition)
        {
            pendingBannerRebuildAfterTransition = false;
            RefreshBanners();
        }
        else
        {
            RefreshExistingCardsInPlace();
        }
    }

    private bool DoesSpawnedListMatchVisibleEvents()
    {
        if (eventDatabase == null)
            return spawnedCards.Count == 0;

        eventDatabase.GetVisibleEvents(visibleEventsScratch);
        if (visibleEventsScratch.Count != spawnedCards.Count)
            return false;

        for (int i = 0; i < spawnedCards.Count; i++)
        {
            EventBannerCardWidget card = spawnedCards[i];
            if (card == null || card.EventDefinition != visibleEventsScratch[i])
                return false;
        }

        return true;
    }

    private void RefreshExistingCardsInPlace()
    {
        for (int i = 0; i < spawnedCards.Count; i++)
        {
            if (spawnedCards[i] != null)
                spawnedCards[i].RefreshState();
        }
    }

    private EventBannerCardWidget FindCardForEvent(GameEventDefinition def)
    {
        if (def == null)
            return null;

        for (int i = 0; i < spawnedCards.Count; i++)
        {
            EventBannerCardWidget card = spawnedCards[i];
            if (card != null && card.EventDefinition == def)
                return card;
        }

        return null;
    }

    private bool IsDetailPopupCloseButton(Button candidate)
    {
        if (candidate == null)
            return false;

        if (eventDetailPopup != null && candidate.transform.IsChildOf(eventDetailPopup.transform))
            return true;

        return candidate.GetComponentInParent<EventDetailPopupUI>(true) != null;
    }

    private bool IsDetailPopupOpen()
    {
        if (UIManager.Instance != null && UIManager.Instance.IsPanelOpen(UIPanelType.EventDetail))
            return true;

        return eventDetailPopup != null && eventDetailPopup.gameObject.activeSelf;
    }

    private void OnCloseClicked()
    {
        GameHaptics.Play(HapticEvent.UISelect);
        UIAudio.Play(UISoundType.ButtonClick);

        if (IsDetailPopupOpen())
        {
            EventDetailPopupUI popup = ResolveDetailPopup();
            if (TryCloseDetailWithCardCollapse(popup))
                return;

            if (UIManager.Instance != null && UIManager.Instance.IsPanelOpen(UIPanelType.EventDetail))
                UIManager.Instance.ClosePanelIfOpen(UIPanelType.EventDetail);
            else if (popup != null)
                popup.Hide();

            RefreshBanners();
            return;
        }

        if (UIManager.Instance != null && UIManager.Instance.IsPanelOpen(UIPanelType.Event))
            UIManager.Instance.ClosePanelIfOpen(UIPanelType.Event);
        else
            Hide();
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;

        if (closeButton != null && !IsDetailPopupCloseButton(closeButton))
            closeButton.onClick.AddListener(OnCloseClicked);
    }

    private void UnbindButtons()
    {
        if (!buttonsBound)
            return;
        buttonsBound = false;

        if (closeButton != null)
            closeButton.onClick.RemoveListener(OnCloseClicked);
    }

    private void Subscribe()
    {
        if (subscribed)
            return;
        subscribed = true;

        EventService.EnsureInitialized();
        EventService.OnEventStateChanged += RefreshBanners;
    }

    private void Unsubscribe()
    {
        if (!subscribed)
            return;
        subscribed = false;

        EventService.OnEventStateChanged -= RefreshBanners;
    }
}
