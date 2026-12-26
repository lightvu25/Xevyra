using System;
using UnityEngine;

/// <summary>
/// Lightweight runtime visibility observer attached to a target panel GameObject by
/// <see cref="UIButtonStateVisual"/> so buttons can react to panel activation without per-frame polling.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class UIPanelVisibilityRelay : MonoBehaviour
{
    public event Action<bool> OnVisibilityChanged;

    public static UIPanelVisibilityRelay GetOrAttach(GameObject targetPanel)
    {
        if (targetPanel == null || !targetPanel.scene.IsValid())
            return null;

        if (targetPanel.TryGetComponent(out UIPanelVisibilityRelay existing))
            return existing;

        UIPanelVisibilityRelay relay = targetPanel.AddComponent<UIPanelVisibilityRelay>();
        if (Application.isPlaying)
            relay.hideFlags = HideFlags.HideInInspector;
        return relay;
    }

    private void OnEnable()
    {
        OnVisibilityChanged?.Invoke(true);
    }

    private void OnDisable()
    {
        OnVisibilityChanged?.Invoke(false);
    }
}
