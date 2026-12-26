using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight, zero-allocation UI <see cref="Image"/> sprite-frame loop animator.
/// Works standalone in the Inspector (assign <see cref="frames"/> and enable), reuses an existing
/// Unity <see cref="Animator"/> on the same GameObject when available, or runs data-driven
/// via <see cref="Bind"/> / <see cref="SetFrames"/> / <see cref="SetAnimator"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public class UISpriteLoopAnimator : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Defaults to the Image on this GameObject.")]
    [SerializeField] private Image targetImage;

    [Header("Animator Mode (Optional — Reuse Existing Unity Animator)")]
    [Tooltip("Existing Unity Animator on this GameObject (auto-resolved via GetComponent<Animator>() if empty). When valid, runs instead of sprite-frame looping unless overridden by SetFrames()/Bind().")]
    [SerializeField] private Animator targetAnimator;
    [Tooltip("Optional RuntimeAnimatorController to assign onto Target Animator.")]
    [SerializeField] private RuntimeAnimatorController animatorController;
    [Tooltip("Optional Layer 0 state name to play when Play(resetFrame: true) runs. Leave empty for the default entry state.")]
    [SerializeField] private string animatorStateName = string.Empty;
    [Tooltip("When true and Target Animator has a valid controller, use it by default instead of looping the frames list.")]
    [SerializeField] private bool useExistingAnimatorWhenAvailable = true;

    [Header("Frames")]
    [SerializeField] private List<Sprite> frames = new List<Sprite>();
    [SerializeField, Min(0.1f)] private float framesPerSecond = 8f;

    [Header("Playback")]
    [SerializeField] private bool playOnEnable = true;
    [SerializeField] private bool resetOnEnable = true;
    [Tooltip("Keep animating smoothly when Time.timeScale == 0 (e.g., Pause or UI overlays).")]
    [SerializeField] private bool useUnscaledTime = true;
    [Tooltip("Automatically resize the target Image to each sprite's native size.")]
    [SerializeField] private bool setNativeSize = false;

    private readonly List<Sprite> activeFrames = new List<Sprite>();
    private int currentFrameIndex;
    private float elapsedSeconds;
    private bool isPlaying;
    private bool usingAnimatorMode;
    private bool overriddenByRuntimeFrames;
    private bool isAnimatorPlaying;
    private float savedAnimatorSpeed = 1f;
    private bool hasAppliedNativeSize;
    private Vector2 lastNativeRectSize;
    private float lastNativePpu;

    public Image TargetImage => targetImage != null ? targetImage : (targetImage = GetComponent<Image>());
    public Animator TargetAnimator => ResolveAnimator();
    public bool HasValidAnimator => TryGetValidAnimator(out _);
    public bool IsUsingAnimator => usingAnimatorMode;
    public IReadOnlyList<Sprite> Frames => activeFrames;
    public IReadOnlyList<Sprite> ConfiguredFrames => activeFrames.Count > 0 ? activeFrames : frames;
    public int FrameCount => activeFrames.Count;
    public int CurrentFrameIndex => currentFrameIndex;
    public bool IsPlaying => usingAnimatorMode ? isAnimatorPlaying : isPlaying;
    public bool SetNativeSizeOnApply
    {
        get => setNativeSize;
        set
        {
            setNativeSize = value;
            hasAppliedNativeSize = false;
        }
    }
    public float FramesPerSecond
    {
        get => framesPerSecond;
        set => framesPerSecond = Mathf.Max(0.1f, value);
    }

    private void Awake()
    {
        if (targetImage == null)
            targetImage = GetComponent<Image>();

        ResolveAnimator();
        RebuildActiveFrames(frames);

        if (!overriddenByRuntimeFrames && TryGetValidAnimator(out Animator anim))
        {
            usingAnimatorMode = true;
            SyncAnimatorUpdateMode(anim);
        }
        else
        {
            usingAnimatorMode = false;
        }
    }

    private void OnEnable()
    {
        if (!overriddenByRuntimeFrames && TryGetValidAnimator(out Animator anim))
        {
            usingAnimatorMode = true;
            SyncAnimatorUpdateMode(anim);
            if (playOnEnable)
                Play(resetFrame: resetOnEnable);
            return;
        }

        usingAnimatorMode = false;
        if (activeFrames.Count == 0 && frames != null && frames.Count > 0)
            RebuildActiveFrames(frames);

        if (playOnEnable && activeFrames.Count > 0)
            Play(resetFrame: resetOnEnable);
    }

    private void OnDisable()
    {
        isPlaying = false;
        isAnimatorPlaying = false;
    }

    private void Update()
    {
        if (usingAnimatorMode || !isPlaying || activeFrames.Count < 2)
            return;

        Advance(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
    }

    /// <summary>
    /// Assigns/activates an existing Unity <see cref="Animator"/> (with optional controller &amp; state override)
    /// and switches playback out of sprite-frame loop mode.
    /// </summary>
    public bool SetAnimator(
        Animator animator,
        RuntimeAnimatorController controllerOverride = null,
        string stateName = null,
        bool playImmediately = true)
    {
        if (animator != null)
            targetAnimator = animator;
        if (controllerOverride != null)
            animatorController = controllerOverride;
        if (stateName != null)
            animatorStateName = stateName;

        overriddenByRuntimeFrames = false;
        useExistingAnimatorWhenAvailable = true;

        if (!TryGetValidAnimator(out Animator resolved))
        {
            usingAnimatorMode = false;
            return false;
        }

        isPlaying = false;
        usingAnimatorMode = true;
        SyncAnimatorUpdateMode(resolved);
        resolved.enabled = true;

        if (playImmediately && isActiveAndEnabled)
            Play(resetFrame: true);

        return true;
    }

    /// <summary>
    /// Binds animated frames (or a static fallback sprite) to a UI <see cref="Image"/>.
    /// Automatically attaches/reuses <see cref="UISpriteLoopAnimator"/> only when 2+ valid frames exist.
    /// Suspends any existing Unity <see cref="Animator"/> while runtime frames or a static sprite are bound,
    /// and resumes it when neither frames nor a static fallback are supplied.
    /// </summary>
    public static void Bind(
        Image image,
        IReadOnlyList<Sprite> frameList,
        Sprite staticFallback,
        float fps = 8f,
        bool useNativeSize = false)
    {
        if (image == null)
            return;

        int validCount = CountValidSprites(frameList, out Sprite firstValid);
        if (validCount >= 2)
        {
            if (!image.TryGetComponent(out UISpriteLoopAnimator animator))
                animator = image.gameObject.AddComponent<UISpriteLoopAnimator>();

            image.color = Color.white;
            animator.SetNativeSizeOnApply = useNativeSize;
            animator.SetFrames(frameList, fps, playImmediately: true);
            return;
        }

        Sprite resolved = staticFallback != null ? staticFallback : firstValid;
        if (resolved != null)
        {
            if (image.TryGetComponent(out UISpriteLoopAnimator existing))
            {
                existing.ClearFrames(allowAnimatorResume: false);
                existing.SuspendExistingAnimator();
            }
            else if (image.TryGetComponent(out Animator standaloneAnimator) && standaloneAnimator.enabled)
            {
                standaloneAnimator.enabled = false;
            }

            if (useNativeSize)
                image.SetSpriteNative(resolved);
            else
                image.sprite = resolved;
            image.color = Color.white;
            return;
        }

        if (image.TryGetComponent(out UISpriteLoopAnimator existingToResume))
        {
            existingToResume.ClearFrames(allowAnimatorResume: true);
        }
        else if (image.TryGetComponent(out Animator standaloneAnimator) && standaloneAnimator.runtimeAnimatorController != null)
        {
            standaloneAnimator.enabled = true;
        }
    }

    public void SetFrames(IReadOnlyList<Sprite> newFrames, float fpsOverride = -1f, bool playImmediately = true)
    {
        int validCount = CountValidSprites(newFrames, out _);
        if (validCount == 0)
        {
            ClearFrames(allowAnimatorResume: true);
            return;
        }

        if (fpsOverride > 0f)
            framesPerSecond = Mathf.Max(0.1f, fpsOverride);

        overriddenByRuntimeFrames = true;
        usingAnimatorMode = false;
        SuspendExistingAnimator();

        bool sameSequence = IsSameValidSequence(newFrames);
        if (!sameSequence)
        {
            hasAppliedNativeSize = false;
            RebuildActiveFrames(newFrames);
            frames.Clear();
            for (int i = 0; i < activeFrames.Count; i++)
                frames.Add(activeFrames[i]);
        }

        if (activeFrames.Count == 0)
        {
            Stop();
            return;
        }

        if (sameSequence && isPlaying)
        {
            ApplyCurrentFrame();
            return;
        }

        if (playImmediately && isActiveAndEnabled)
            Play(resetFrame: !sameSequence);
        else
            ApplyFrame(0);
    }

    public void ClearFrames() => ClearFrames(allowAnimatorResume: true);

    public void ClearFrames(bool allowAnimatorResume)
    {
        isPlaying = false;
        isAnimatorPlaying = false;
        elapsedSeconds = 0f;
        currentFrameIndex = 0;
        hasAppliedNativeSize = false;
        activeFrames.Clear();
        frames.Clear();

        if (allowAnimatorResume)
        {
            overriddenByRuntimeFrames = false;
            if (TryGetValidAnimator(out Animator anim))
            {
                usingAnimatorMode = true;
                SyncAnimatorUpdateMode(anim);
                anim.enabled = true;
                if (anim.speed <= 0f)
                    anim.speed = savedAnimatorSpeed > 0f ? savedAnimatorSpeed : 1f;
                if (isActiveAndEnabled && playOnEnable)
                    Play(resetFrame: resetOnEnable);
                return;
            }
        }

        usingAnimatorMode = false;
    }

    public void Play(bool resetFrame = false)
    {
        if (!overriddenByRuntimeFrames && TryGetValidAnimator(out Animator anim))
        {
            usingAnimatorMode = true;
            isPlaying = false;
            SyncAnimatorUpdateMode(anim);
            anim.enabled = true;
            anim.speed = savedAnimatorSpeed > 0f ? savedAnimatorSpeed : 1f;

            if (resetFrame && anim.isActiveAndEnabled && anim.runtimeAnimatorController != null)
            {
                if (!string.IsNullOrEmpty(animatorStateName))
                    anim.Play(animatorStateName, 0, 0f);
                else
                    anim.Play(0, 0, 0f);
                anim.Update(0f);
            }

            isAnimatorPlaying = true;
            return;
        }

        usingAnimatorMode = false;
        isAnimatorPlaying = false;

        if (activeFrames.Count == 0)
        {
            isPlaying = false;
            return;
        }

        SuspendExistingAnimator();

        if (resetFrame || currentFrameIndex >= activeFrames.Count)
        {
            currentFrameIndex = 0;
            elapsedSeconds = 0f;
        }

        ApplyCurrentFrame();
        isPlaying = activeFrames.Count >= 2;
    }

    public void Stop()
    {
        if (usingAnimatorMode)
        {
            Animator anim = ResolveAnimator();
            if (anim != null)
            {
                if (anim.speed > 0f)
                    savedAnimatorSpeed = anim.speed;
                anim.speed = 0f;
            }
            isAnimatorPlaying = false;
        }

        isPlaying = false;
        elapsedSeconds = 0f;
    }

    /// <summary>
    /// Advances sprite-frame playback deterministically by <paramref name="deltaTime"/> seconds.
    /// </summary>
    public void Advance(float deltaTime)
    {
        if (usingAnimatorMode || !isPlaying || activeFrames.Count < 2 || deltaTime <= 0f)
            return;

        float frameDuration = 1f / Mathf.Max(0.1f, framesPerSecond);
        elapsedSeconds += deltaTime;
        if (elapsedSeconds < frameDuration)
            return;

        int steps = Mathf.FloorToInt(elapsedSeconds / frameDuration);
        elapsedSeconds -= steps * frameDuration;
        currentFrameIndex = (currentFrameIndex + steps) % activeFrames.Count;
        ApplyCurrentFrame();
    }

    private Animator ResolveAnimator()
    {
        if (targetAnimator == null)
            targetAnimator = GetComponent<Animator>();

        if (targetAnimator != null
            && animatorController != null
            && targetAnimator.runtimeAnimatorController != animatorController)
        {
            targetAnimator.runtimeAnimatorController = animatorController;
        }

        return targetAnimator;
    }

    private bool TryGetValidAnimator(out Animator anim)
    {
        anim = ResolveAnimator();
        return useExistingAnimatorWhenAvailable
            && anim != null
            && (anim.runtimeAnimatorController != null || animatorController != null);
    }

    private void SyncAnimatorUpdateMode(Animator anim)
    {
        if (anim == null)
            return;

        anim.updateMode = useUnscaledTime ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
    }

    private void SuspendExistingAnimator()
    {
        Animator anim = ResolveAnimator();
        if (anim != null && anim.enabled)
            anim.enabled = false;
        isAnimatorPlaying = false;
    }

    private void ApplyFrame(int index)
    {
        if (activeFrames.Count == 0)
            return;

        currentFrameIndex = Mathf.Clamp(index, 0, activeFrames.Count - 1);
        elapsedSeconds = 0f;
        ApplyCurrentFrame();
    }

    private void ApplyCurrentFrame()
    {
        Image img = TargetImage;
        if (img == null || activeFrames.Count == 0)
            return;

        Sprite next = activeFrames[currentFrameIndex];
        if (next == null)
            return;

        if (setNativeSize)
        {
            Vector2 rectSize = next.rect.size;
            bool sizeChanged = !hasAppliedNativeSize
                || rectSize != lastNativeRectSize
                || !Mathf.Approximately(next.pixelsPerUnit, lastNativePpu);

            if (sizeChanged)
            {
                img.SetSpriteNative(next);
                hasAppliedNativeSize = true;
                lastNativeRectSize = rectSize;
                lastNativePpu = next.pixelsPerUnit;
            }
            else if (img.sprite != next)
            {
                img.sprite = next;
            }
            return;
        }

        if (img.sprite != next)
            img.sprite = next;
    }

    private void RebuildActiveFrames(IReadOnlyList<Sprite> source)
    {
        activeFrames.Clear();
        if (source == null)
            return;

        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                activeFrames.Add(source[i]);
        }
    }

    private bool IsSameValidSequence(IReadOnlyList<Sprite> candidate)
    {
        int validIdx = 0;
        if (candidate != null)
        {
            for (int i = 0; i < candidate.Count; i++)
            {
                Sprite s = candidate[i];
                if (s == null)
                    continue;

                if (validIdx >= activeFrames.Count || activeFrames[validIdx] != s)
                    return false;

                validIdx++;
            }
        }

        return validIdx == activeFrames.Count;
    }

    private static int CountValidSprites(IReadOnlyList<Sprite> source, out Sprite firstValid)
    {
        firstValid = null;
        if (source == null)
            return 0;

        int count = 0;
        for (int i = 0; i < source.Count; i++)
        {
            Sprite s = source[i];
            if (s == null)
                continue;

            if (firstValid == null)
                firstValid = s;
            count++;
        }

        return count;
    }

    private void OnValidate()
    {
        framesPerSecond = Mathf.Max(0.1f, framesPerSecond);
    }
}
