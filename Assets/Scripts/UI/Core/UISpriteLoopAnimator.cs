using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight, zero-allocation UI <see cref="Image"/> sprite-frame loop animator.
/// Works standalone in the Inspector (assign <see cref="frames"/> and enable) or data-driven
/// via <see cref="Bind"/> / <see cref="SetFrames"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public class UISpriteLoopAnimator : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Defaults to the Image on this GameObject.")]
    [SerializeField] private Image targetImage;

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
    private bool hasAppliedNativeSize;
    private Vector2 lastNativeRectSize;
    private float lastNativePpu;

    public Image TargetImage => targetImage != null ? targetImage : (targetImage = GetComponent<Image>());
    public IReadOnlyList<Sprite> Frames => activeFrames;
    public int FrameCount => activeFrames.Count;
    public int CurrentFrameIndex => currentFrameIndex;
    public bool IsPlaying => isPlaying;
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

        RebuildActiveFrames(frames);
    }

    private void OnEnable()
    {
        if (activeFrames.Count == 0 && frames != null && frames.Count > 0)
            RebuildActiveFrames(frames);

        if (playOnEnable && activeFrames.Count > 0)
            Play(resetFrame: resetOnEnable);
    }

    private void OnDisable()
    {
        isPlaying = false;
    }

    private void Update()
    {
        if (!isPlaying || activeFrames.Count < 2)
            return;

        Advance(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
    }

    /// <summary>
    /// Binds animated frames (or a static fallback sprite) to a UI <see cref="Image"/>.
    /// Automatically attaches/reuses <see cref="UISpriteLoopAnimator"/> only when 2+ valid frames exist.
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

        if (image.TryGetComponent(out UISpriteLoopAnimator existing))
            existing.ClearFrames();

        Sprite resolved = staticFallback != null ? staticFallback : firstValid;
        if (resolved != null)
        {
            if (useNativeSize)
                image.SetSpriteNative(resolved);
            else
                image.sprite = resolved;
            image.color = Color.white;
        }
    }

    public void SetFrames(IReadOnlyList<Sprite> newFrames, float fpsOverride = -1f, bool playImmediately = true)
    {
        if (fpsOverride > 0f)
            framesPerSecond = Mathf.Max(0.1f, fpsOverride);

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

    public void ClearFrames()
    {
        isPlaying = false;
        elapsedSeconds = 0f;
        currentFrameIndex = 0;
        hasAppliedNativeSize = false;
        activeFrames.Clear();
        frames.Clear();
    }

    public void Play(bool resetFrame = false)
    {
        if (activeFrames.Count == 0)
        {
            isPlaying = false;
            return;
        }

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
        isPlaying = false;
        elapsedSeconds = 0f;
    }

    /// <summary>
    /// Advances playback deterministically by <paramref name="deltaTime"/> seconds.
    /// </summary>
    public void Advance(float deltaTime)
    {
        if (!isPlaying || activeFrames.Count < 2 || deltaTime <= 0f)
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
