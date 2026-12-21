using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Single Event Banner card inside <see cref="EventPanelUI"/>.
/// Displays per-event Background, Icon, Title, Date countdown ("Xd Xh Xm"), Reward Number, and Reward Icon.
/// </summary>
public class EventBannerCardWidget : MonoBehaviour
{
    [Header("Card Visuals")]
    [SerializeField] private Image backgroundImage;
    [Tooltip("Optional outer frame Image (e.g., FrameBackground) animated during the EventDetailPopup expand/collapse transition. Falls back to Background Image if empty.")]
    [SerializeField] private Image heroTransitionFrameImage;
    [FormerlySerializedAs("bannerImage")]
    [SerializeField] private Image iconImage;
    [Tooltip("Automatically apply SetNativeSize() whenever the banner icon sprite/frames update.")]
    [SerializeField] private bool setIconNativeSize = true;
    [SerializeField] private TMP_Text titleText;
    [FormerlySerializedAs("daysLeftText")]
    [SerializeField] private TMP_Text dateText;
    [SerializeField] private TMP_Text rewardNumberText;
    [SerializeField] private Image rewardIconImage;
    [SerializeField] private Button bannerButton;

    private GameEventDefinition eventDefinition;
    private Action<EventBannerCardWidget> onClicked;
    private bool buttonBound;
    private float nextCountdownCheckTime;
    private string lastRenderedDateText;

    public GameEventDefinition EventDefinition => eventDefinition;
    public Button BannerButton => bannerButton;
    public Image BackgroundImage => backgroundImage;
    public Image HeroTransitionFrameImage => heroTransitionFrameImage;
    public Image HeroTransitionTargetImage => heroTransitionFrameImage != null ? heroTransitionFrameImage : backgroundImage;
    public Image IconImage => iconImage;
    public TMP_Text TitleText => titleText;
    public TMP_Text DateText => dateText;
    public TMP_Text RewardNumberText => rewardNumberText;
    public Image RewardIconImage => rewardIconImage;

    private void Awake()
    {
        EnsureButtonBound();
    }

    private void OnEnable()
    {
        nextCountdownCheckTime = 0f;
        RefreshState();
    }

    private void Update()
    {
        if (eventDefinition == null || dateText == null)
            return;

        float nowUnscaled = Time.unscaledTime;
        if (nowUnscaled < nextCountdownCheckTime)
            return;

        nextCountdownCheckTime = nowUnscaled + 1f;
        RefreshCountdownText(force: false);
    }

    private void OnDestroy()
    {
        if (buttonBound && bannerButton != null)
        {
            bannerButton.onClick.RemoveListener(HandleCardClicked);
            buttonBound = false;
        }
    }

    public void Setup(GameEventDefinition definition, Action<EventBannerCardWidget> clickCallback)
    {
        eventDefinition = definition;
        onClicked = clickCallback;
        EnsureButtonBound();
        RefreshState();
    }

    public void RefreshState()
    {
        if (eventDefinition == null)
            return;

        UISpriteLoopAnimator.Bind(
            backgroundImage,
            eventDefinition.BannerBackgroundFrames,
            eventDefinition.BannerBackgroundSprite,
            eventDefinition.BannerAnimationFps);

        UISpriteLoopAnimator.Bind(
            iconImage,
            eventDefinition.BannerIconFrames,
            eventDefinition.BannerIconSprite,
            eventDefinition.BannerAnimationFps,
            useNativeSize: setIconNativeSize);

        if (titleText != null)
            titleText.text = eventDefinition.Title;

        RefreshCountdownText(force: true);

        if (rewardNumberText != null)
            rewardNumberText.text = eventDefinition.BannerRewardAmount.ToString();

        if (rewardIconImage != null && eventDefinition.BannerRewardIcon != null)
        {
            rewardIconImage.sprite = eventDefinition.BannerRewardIcon;
            rewardIconImage.color = Color.white;
        }
    }

    public void SetBannerInteractable(bool interactable)
    {
        if (bannerButton != null)
            bannerButton.interactable = interactable;
    }

    public void CollectNonBackgroundVisualChildren(List<RectTransform> results)
    {
        if (results == null)
            return;

        results.Clear();
        Image heroTarget = HeroTransitionTargetImage;
        Transform excludedDirectChild = null;
        if (heroTarget != null && heroTarget.transform != transform)
        {
            Transform cursor = heroTarget.transform;
            while (cursor != null && cursor.parent != transform)
                cursor = cursor.parent;
            excludedDirectChild = cursor;
        }

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null || child == excludedDirectChild || !child.gameObject.activeSelf)
                continue;

            if (child is RectTransform childRect)
                results.Add(childRect);
        }
    }

    private void RefreshCountdownText(bool force)
    {
        if (dateText == null || eventDefinition == null)
            return;

        string formatted = EventService.FormatBannerCountdown(eventDefinition);
        if (!force && string.Equals(lastRenderedDateText, formatted, StringComparison.Ordinal))
            return;

        lastRenderedDateText = formatted;
        dateText.text = formatted;
    }

    private void EnsureButtonBound()
    {
        if (bannerButton == null)
            bannerButton = GetComponent<Button>();

        if (buttonBound || bannerButton == null)
            return;

        bannerButton.onClick.AddListener(HandleCardClicked);
        buttonBound = true;
    }

    private void HandleCardClicked()
    {
        onClicked?.Invoke(this);
    }
}
