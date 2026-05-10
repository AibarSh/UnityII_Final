using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Represents a single flag in the UI list.
/// Updates color based on flag state: Red (Enemy) → White (Neutral) → Green (Player).
/// </summary>
public class FlagUIItem : MonoBehaviour
{
    [SerializeField] private RawImage flagIcon;

    [Header("Flag State Colors")]
    [SerializeField] private Color enemyCapturedColor = Color.red;
    [SerializeField] private Color neutralColor = Color.white;
    [SerializeField] private Color playerCapturedColor = Color.green;

    private FlagCapture flagCapture;

    /// <summary>
    /// Initialize this UI item with a flag reference.
    /// </summary>
    public void SetFlagData(FlagCapture flag)
    {
        flagCapture = flag;

        // Subscribe to state changes
        flagCapture.OnFlagStateChanged += OnFlagStateChanged;

        // Set initial color
        UpdateFlagColor();
    }

    private void OnFlagStateChanged(FlagState newState)
    {
        UpdateFlagColor();
    }

    private void UpdateFlagColor()
    {
        if (flagIcon == null || flagCapture == null) return;

        Color targetColor = flagCapture.CurrentState switch
        {
            FlagState.EnemyCaptured => enemyCapturedColor,
            FlagState.Neutral => neutralColor,
            FlagState.PlayerCaptured => playerCapturedColor,
            _ => Color.white
        };

        flagIcon.color = targetColor;
    }

    private void OnDestroy()
    {
        if (flagCapture != null)
        {
            flagCapture.OnFlagStateChanged -= OnFlagStateChanged;
        }
    }
}