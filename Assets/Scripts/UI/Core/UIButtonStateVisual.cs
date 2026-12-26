using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable uGUI button visual state presenter.
/// Swaps one or more target <see cref="UnityEngine.UI.Image"/> sprites (default 2: Background &amp; Icon)
/// and optionally shows a label GameObject only while selected.
/// Supports explicit controller sync via <see cref="SetSelected"/> / <see cref="TrySetSelected"/>,
/// automatic <see cref="GameObject"/> panel tracking via <see cref="UIPanelVisibilityRelay"/>,
/// <see cref="UIManager"/> <see cref="UIPanelType"/> tracking, and optional click selection — all with zero per-frame polling.
/// </summary>
[DisallowMultipleComponent]
public class UIButtonStateVisual : MonoBehaviour
{
    [Serializable]
    public class SpriteSwapTarget
    {
        [Tooltip("UI Image whose sprite swaps between normal and selected states.")]
        public UnityEngine.UI.Image targetImage;

        [Tooltip("Sprite shown when unselected. If left empty, captures targetImage's initial sprite automatically.")]
        public Sprite normalSprite;

        [Tooltip("Sprite shown when selected or when the associated panel is active.")]
        public Sprite selectedSprite;

        [Tooltip("Call SetNativeSize() after swapping. Keep false for Sliced backgrounds to preserve RectTransform size.")]
        public bool setNativeSize;
    }

    [Serializable]
    public class TextStateTarget
    {
        [Tooltip("TMP_Text whose color (and optionally text content) changes between normal and selected states.")]
        public TMPro.TMP_Text targetText;

        [Tooltip("Text color when unselected (default: White).")]
        public Color normalColor = Color.white;

        [Tooltip("Text color when selected (default: Black).")]
        public Color selectedColor = Color.black;

        [Tooltip("Optional text string when unselected. Leave empty to keep existing text (or initial text when selectedText is set).")]
        public string normalText;

        [Tooltip("Optional text string when selected. Leave empty to keep existing text.")]
        public string selectedText;
    }

    [Header("Sprite Swaps")]
    [Tooltip("Images swapped between Normal and Selected sprites (pre-populated with 2 slots for Background and Icon).")]
    [SerializeField] private List<SpriteSwapTarget> spriteTargets = new List<SpriteSwapTarget>
    {
        new SpriteSwapTarget(),
        new SpriteSwapTarget()
    };

    [Header("Optional Text Swaps")]
    [Tooltip("TMP_Text elements swapped between Normal (default White) and Selected (default Black) colors, with optional text overrides.")]
    [SerializeField] private List<TextStateTarget> textTargets = new List<TextStateTarget>();

    [Header("Optional Selected Label")]
    [Tooltip("Optional label GameObject shown only when selected and hidden when unselected.")]
    [SerializeField] private GameObject selectedLabelObject;

    [Header("State Sync Sources (All Optional)")]
    [Tooltip("Optional panel GameObject whose active state automatically drives this button's visual state.")]
    [SerializeField] private GameObject targetPanel;

    [Tooltip("Optional UIManager panel type whose open state automatically drives this button's visual state.")]
    [SerializeField] private UIPanelType targetPanelType = UIPanelType.None;

    [Tooltip("Optional Button reference for Select On Click. Defaults to the Button on this GameObject.")]
    [SerializeField] private UnityEngine.UI.Button triggerButton;

    [Tooltip("When enabled, clicking the Button immediately marks this visual as selected.")]
    [SerializeField] private bool selectOnClick;

    private struct FallbackSpriteSlot
    {
        public Sprite sprite;
        public bool captured;
    }

    private struct FallbackTextSlot
    {
        public string text;
        public bool captured;
    }

    private FallbackSpriteSlot[] capturedFallbacks;
    private FallbackTextSlot[] capturedFallbackTexts;
    private UIPanelVisibilityRelay observedRelay;
    private UIManager subscribedUIManager;
    private UnityEngine.UI.Button boundButton;
    private bool isSelected;
    private bool hasAppliedVisuals;

    /// <summary>Current selected state reflected by this visual.</summary>
    public bool IsSelected => isSelected;

    /// <summary>Raised whenever <see cref="IsSelected"/> changes.</summary>
    public event Action<bool> OnSelectionChanged;

    /// <summary>
    /// Safely updates the <see cref="UIButtonStateVisual"/> attached to <paramref name="button"/>, if any.
    /// </summary>
    public static void TrySetSelected(UnityEngine.UI.Button button, bool selected)
    {
        if (button != null && button.TryGetComponent(out UIButtonStateVisual visual))
            visual.SetSelected(selected);
    }

    /// <summary>
    /// Returns true if <paramref name="button"/> has a <see cref="UIButtonStateVisual"/> that swaps
    /// sprites on <paramref name="image"/>, allowing legacy panels to skip tinting over swapped sprites.
    /// </summary>
    public static bool IsImageManaged(UnityEngine.UI.Button button, UnityEngine.UI.Image image)
    {
        return button != null
            && image != null
            && button.TryGetComponent(out UIButtonStateVisual visual)
            && visual.TargetsImage(image);
    }

    /// <summary>Returns true if any configured sprite swap target references <paramref name="image"/>.</summary>
    public bool TargetsImage(UnityEngine.UI.Image image)
    {
        if (image == null || spriteTargets == null)
            return false;

        for (int i = 0; i < spriteTargets.Count; i++)
        {
            SpriteSwapTarget entry = spriteTargets[i];
            if (entry != null && entry.targetImage == image)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns true if <paramref name="button"/> has a <see cref="UIButtonStateVisual"/> that manages
    /// color/content on <paramref name="text"/>, allowing legacy panels to skip overwriting its text color.
    /// </summary>
    public static bool IsTextManaged(UnityEngine.UI.Button button, TMPro.TMP_Text text)
    {
        return button != null
            && text != null
            && button.TryGetComponent(out UIButtonStateVisual visual)
            && visual.TargetsText(text);
    }

    /// <summary>Returns true if any configured text target references <paramref name="text"/>.</summary>
    public bool TargetsText(TMPro.TMP_Text text)
    {
        if (text == null || textTargets == null)
            return false;

        for (int i = 0; i < textTargets.Count; i++)
        {
            TextStateTarget entry = textTargets[i];
            if (entry != null && entry.targetText == text)
                return true;
        }

        return false;
    }

    private bool IsValidSceneReference(GameObject candidate) =>
        candidate != null && (!gameObject.scene.IsValid() || candidate.scene.IsValid());

    private bool IsSafeLabelObject(GameObject candidate) =>
        IsValidSceneReference(candidate) && !transform.IsChildOf(candidate.transform);

    private bool IsSafeTargetPanel(GameObject candidate) =>
        IsValidSceneReference(candidate) && candidate != gameObject;

    private bool HasObservedSource =>
        targetPanelType != UIPanelType.None || IsSafeTargetPanel(targetPanel);

    private void Awake()
    {
        CaptureFallbackSpritesIfNeeded();
        ResolveTriggerButton();
    }

    private void OnEnable()
    {
        CaptureFallbackSpritesIfNeeded();
        ResolveTriggerButton();
        BindObservedSources();

        if (HasObservedSource)
            SyncFromObservedSources();

        if (!hasAppliedVisuals)
            SetSelected(isSelected, forceRefresh: true);
    }

    private void Start()
    {
        if (targetPanelType != UIPanelType.None && subscribedUIManager == null)
        {
            BindUIManagerIfNeeded();
            if (subscribedUIManager != null)
                SyncFromObservedSources();
        }
    }

    private void OnDisable()
    {
        UnbindObservedSources();
    }

    private void OnDestroy()
    {
        UnbindObservedSources();
    }

    private void OnValidate()
    {
        if (spriteTargets == null)
            spriteTargets = new List<SpriteSwapTarget>();
        if (textTargets == null)
            textTargets = new List<TextStateTarget>();

        if (selectedLabelObject != null)
        {
            if (transform.IsChildOf(selectedLabelObject.transform))
                Debug.LogWarning("[UIButtonStateVisual] selectedLabelObject must not reference the button GameObject or any of its ancestors.", this);
            else if (gameObject.scene.IsValid() && !selectedLabelObject.scene.IsValid())
                Debug.LogWarning("[UIButtonStateVisual] selectedLabelObject must reference a scene object, not a Prefab asset.", this);
        }

        if (targetPanel != null)
        {
            if (targetPanel == gameObject)
                Debug.LogWarning("[UIButtonStateVisual] targetPanel must not reference the button GameObject itself.", this);
            else if (gameObject.scene.IsValid() && !targetPanel.scene.IsValid())
                Debug.LogWarning("[UIButtonStateVisual] targetPanel must reference a scene object, not a Prefab asset.", this);
        }
    }

    /// <summary>
    /// Updates the button's selected visual state (swapping sprites and toggling the optional label).
    /// </summary>
    public void SetSelected(bool selected, bool forceRefresh = false)
    {
        CaptureFallbackSpritesIfNeeded();

        bool stateChanged = isSelected != selected;
        if (hasAppliedVisuals && !stateChanged && !forceRefresh)
            return;

        isSelected = selected;
        hasAppliedVisuals = true;
        ApplyVisuals();

        if (stateChanged)
            OnSelectionChanged?.Invoke(isSelected);
    }

    /// <summary>Re-applies the current visual state to all configured sprite targets and optional label.</summary>
    public void RefreshVisuals()
    {
        CaptureFallbackSpritesIfNeeded();
        hasAppliedVisuals = true;
        ApplyVisuals();
    }

    /// <summary>
    /// Synchronizes selection state immediately from <see cref="UIManager"/> (when <see cref="targetPanelType"/> is set)
    /// or from <see cref="targetPanel"/>'s <c>activeInHierarchy</c>.
    /// </summary>
    public void SyncFromObservedSources()
    {
        if (targetPanelType != UIPanelType.None)
        {
            BindUIManagerIfNeeded();
            if (UIManager.Instance != null)
            {
                SetSelected(UIManager.Instance.IsPanelOpen(targetPanelType));
                return;
            }
        }

        if (IsSafeTargetPanel(targetPanel))
            SetSelected(targetPanel.activeInHierarchy);
    }

    private void ApplyVisuals()
    {
        if (spriteTargets != null)
        {
            for (int i = 0; i < spriteTargets.Count; i++)
            {
                SpriteSwapTarget entry = spriteTargets[i];
                if (entry == null || entry.targetImage == null)
                    continue;

                if (isSelected)
                {
                    if (entry.selectedSprite != null)
                    {
                        entry.targetImage.sprite = entry.selectedSprite;
                        if (entry.setNativeSize)
                            entry.targetImage.SetNativeSize();
                    }
                }
                else if (entry.normalSprite != null)
                {
                    entry.targetImage.sprite = entry.normalSprite;
                    if (entry.setNativeSize)
                        entry.targetImage.SetNativeSize();
                }
                else if (capturedFallbacks != null && i < capturedFallbacks.Length && capturedFallbacks[i].captured)
                {
                    Sprite fallbackSprite = capturedFallbacks[i].sprite;
                    entry.targetImage.sprite = fallbackSprite;
                    if (entry.setNativeSize && fallbackSprite != null)
                        entry.targetImage.SetNativeSize();
                }
            }
        }

        if (textTargets != null)
        {
            for (int i = 0; i < textTargets.Count; i++)
            {
                TextStateTarget entry = textTargets[i];
                if (entry == null || entry.targetText == null)
                    continue;

                entry.targetText.color = isSelected ? entry.selectedColor : entry.normalColor;

                if (isSelected)
                {
                    if (!string.IsNullOrEmpty(entry.selectedText))
                        entry.targetText.text = entry.selectedText;
                }
                else if (!string.IsNullOrEmpty(entry.normalText))
                {
                    entry.targetText.text = entry.normalText;
                }
                else if (!string.IsNullOrEmpty(entry.selectedText)
                    && capturedFallbackTexts != null
                    && i < capturedFallbackTexts.Length
                    && capturedFallbackTexts[i].captured)
                {
                    entry.targetText.text = capturedFallbackTexts[i].text;
                }
            }
        }

        if (IsSafeLabelObject(selectedLabelObject))
            selectedLabelObject.SetActive(isSelected);
    }

    private void CaptureFallbackSpritesIfNeeded()
    {
        if (spriteTargets != null && spriteTargets.Count > 0)
        {
            int count = spriteTargets.Count;
            if (capturedFallbacks == null || capturedFallbacks.Length != count)
            {
                FallbackSpriteSlot[] resized = new FallbackSpriteSlot[count];
                if (capturedFallbacks != null)
                {
                    int copyCount = Mathf.Min(capturedFallbacks.Length, count);
                    Array.Copy(capturedFallbacks, resized, copyCount);
                }
                capturedFallbacks = resized;
            }

            for (int i = 0; i < count; i++)
            {
                if (capturedFallbacks[i].captured)
                    continue;

                SpriteSwapTarget entry = spriteTargets[i];
                if (entry == null || entry.targetImage == null)
                    continue;

                capturedFallbacks[i] = new FallbackSpriteSlot
                {
                    sprite = entry.normalSprite != null ? entry.normalSprite : entry.targetImage.sprite,
                    captured = true
                };
            }
        }

        if (textTargets != null && textTargets.Count > 0)
        {
            int textCount = textTargets.Count;
            if (capturedFallbackTexts == null || capturedFallbackTexts.Length != textCount)
            {
                FallbackTextSlot[] resizedTexts = new FallbackTextSlot[textCount];
                if (capturedFallbackTexts != null)
                {
                    int copyCount = Mathf.Min(capturedFallbackTexts.Length, textCount);
                    Array.Copy(capturedFallbackTexts, resizedTexts, copyCount);
                }
                capturedFallbackTexts = resizedTexts;
            }

            for (int i = 0; i < textCount; i++)
            {
                if (capturedFallbackTexts[i].captured)
                    continue;

                TextStateTarget entry = textTargets[i];
                if (entry == null || entry.targetText == null)
                    continue;

                capturedFallbackTexts[i] = new FallbackTextSlot
                {
                    text = !string.IsNullOrEmpty(entry.normalText) ? entry.normalText : entry.targetText.text,
                    captured = true
                };
            }
        }
    }

    private void ResolveTriggerButton()
    {
        if (triggerButton == null)
            triggerButton = GetComponent<UnityEngine.UI.Button>();
    }

    private void BindObservedSources()
    {
        BindPanelRelayIfNeeded();
        BindUIManagerIfNeeded();
        BindTriggerButtonIfNeeded();
    }

    private void UnbindObservedSources()
    {
        if (observedRelay != null)
        {
            observedRelay.OnVisibilityChanged -= HandleTargetPanelVisibilityChanged;
            observedRelay = null;
        }

        if (subscribedUIManager != null)
        {
            subscribedUIManager.OnScreenChanged -= HandleUIManagerScreenChanged;
            subscribedUIManager.OnPopupStackChanged -= HandleUIManagerPopupStackChanged;
            subscribedUIManager = null;
        }

        if (boundButton != null)
        {
            boundButton.onClick.RemoveListener(HandleTriggerButtonClicked);
            boundButton = null;
        }
    }

    private void BindPanelRelayIfNeeded()
    {
        if (targetPanel == null || targetPanel == gameObject)
            return;

        if (!targetPanel.scene.IsValid())
        {
            Debug.LogWarning("[UIButtonStateVisual] targetPanel must reference a scene object, not a Prefab asset.", this);
            return;
        }

        UIPanelVisibilityRelay relay = UIPanelVisibilityRelay.GetOrAttach(targetPanel);
        if (relay == null || observedRelay == relay)
            return;

        if (observedRelay != null)
            observedRelay.OnVisibilityChanged -= HandleTargetPanelVisibilityChanged;

        observedRelay = relay;
        observedRelay.OnVisibilityChanged += HandleTargetPanelVisibilityChanged;
    }

    private void BindUIManagerIfNeeded()
    {
        if (targetPanelType == UIPanelType.None)
            return;

        UIManager currentManager = UIManager.Instance;
        if (currentManager == null || subscribedUIManager == currentManager)
            return;

        if (subscribedUIManager != null)
        {
            subscribedUIManager.OnScreenChanged -= HandleUIManagerScreenChanged;
            subscribedUIManager.OnPopupStackChanged -= HandleUIManagerPopupStackChanged;
        }

        subscribedUIManager = currentManager;
        subscribedUIManager.OnScreenChanged += HandleUIManagerScreenChanged;
        subscribedUIManager.OnPopupStackChanged += HandleUIManagerPopupStackChanged;
    }

    private void BindTriggerButtonIfNeeded()
    {
        if (!selectOnClick || triggerButton == null || boundButton == triggerButton)
            return;

        if (boundButton != null)
            boundButton.onClick.RemoveListener(HandleTriggerButtonClicked);

        boundButton = triggerButton;
        boundButton.onClick.AddListener(HandleTriggerButtonClicked);
    }

    private void HandleTargetPanelVisibilityChanged(bool isVisible)
    {
        if (targetPanelType != UIPanelType.None && UIManager.Instance != null)
        {
            SyncFromObservedSources();
            return;
        }

        SetSelected(isVisible);
    }

    private void HandleUIManagerScreenChanged(UIPanelType _)
    {
        SyncFromObservedSources();
    }

    private void HandleUIManagerPopupStackChanged()
    {
        SyncFromObservedSources();
    }

    private void HandleTriggerButtonClicked()
    {
        SetSelected(true);
    }
}
