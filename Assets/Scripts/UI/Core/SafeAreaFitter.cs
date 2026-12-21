using UnityEngine;

/// <summary>
/// Fits a full-stretch UI <see cref="RectTransform"/> inside <see cref="Screen.safeArea"/>
/// so notches, camera cutouts, and home gesture bars never obscure HUD or menu controls.
/// Attach to a child container inside a full-screen <see cref="Canvas"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    [Header("Safe Area Edges")]
    [SerializeField] private bool applyLeft = true;
    [SerializeField] private bool applyRight = true;
    [SerializeField] private bool applyTop = true;
    [SerializeField] private bool applyBottom = true;

    private RectTransform cachedRectTransform;
    private Rect lastSafeArea = Rect.zero;
    private Vector2Int lastScreenSize = Vector2Int.zero;
    private ScreenOrientation lastOrientation = ScreenOrientation.AutoRotation;
    private bool hasApplied;

    public Rect LastAppliedSafeArea => lastSafeArea;
    public Vector2Int LastAppliedScreenSize => lastScreenSize;

    private RectTransform TargetRectTransform
    {
        get
        {
            if (cachedRectTransform == null)
                cachedRectTransform = GetComponent<RectTransform>();
            return cachedRectTransform;
        }
    }

    private void Awake()
    {
        ApplyCurrentScreenSafeArea(force: true);
    }

    private void OnEnable()
    {
        ApplyCurrentScreenSafeArea(force: true);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled)
            ApplyCurrentScreenSafeArea(force: false);
    }

    private void Update()
    {
        ApplyCurrentScreenSafeArea(force: false);
    }

    public void ConfigureEdges(bool left, bool right, bool top, bool bottom)
    {
        applyLeft = left;
        applyRight = right;
        applyTop = top;
        applyBottom = bottom;
        ApplyCurrentScreenSafeArea(force: true);
    }

    /// <summary>Re-evaluates and applies <see cref="Screen.safeArea"/> immediately.</summary>
    public void ApplyCurrentScreenSafeArea(bool force = false)
    {
        Rect currentSafeArea = Screen.safeArea;
        var currentScreenSize = new Vector2Int(Screen.width, Screen.height);
        ScreenOrientation currentOrientation = Screen.orientation;

        if (!force && hasApplied &&
            currentSafeArea == lastSafeArea &&
            currentScreenSize == lastScreenSize &&
            currentOrientation == lastOrientation)
        {
            return;
        }

        lastOrientation = currentOrientation;
        ApplySafeArea(currentSafeArea, currentScreenSize);
    }

    /// <summary>
    /// Applies an explicit safe-area rectangle for a given screen resolution.
    /// Exposed directly for deterministic EditMode testing and Device Simulator checks.
    /// </summary>
    public void ApplySafeArea(Rect safeArea, Vector2Int screenSize)
    {
        RectTransform rectTransform = TargetRectTransform;
        if (rectTransform == null || screenSize.x <= 0 || screenSize.y <= 0)
            return;

        float minX = applyLeft ? Mathf.Clamp01(safeArea.xMin / screenSize.x) : 0f;
        float minY = applyBottom ? Mathf.Clamp01(safeArea.yMin / screenSize.y) : 0f;
        float maxX = applyRight ? Mathf.Clamp01(safeArea.xMax / screenSize.x) : 1f;
        float maxY = applyTop ? Mathf.Clamp01(safeArea.yMax / screenSize.y) : 1f;

        if (maxX < minX) maxX = minX;
        if (maxY < minY) maxY = minY;

        var anchorMin = new Vector2(minX, minY);
        var anchorMax = new Vector2(maxX, maxY);

        if (rectTransform.anchorMin != anchorMin)
            rectTransform.anchorMin = anchorMin;
        if (rectTransform.anchorMax != anchorMax)
            rectTransform.anchorMax = anchorMax;

        lastSafeArea = safeArea;
        lastScreenSize = screenSize;
        hasApplied = true;
    }
}
