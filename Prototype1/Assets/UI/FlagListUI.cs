using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Displays a list of all flags in the scene with their capture states.
/// Updates in real-time as flags change state.
/// </summary>
public class FlagListUI : MonoBehaviour
{
    [SerializeField] private FlagUIItem flagItemPrefab;
    [SerializeField] private Transform flagItemsContainer;
    [SerializeField] private Text flagCountText;

    private List<FlagCapture> allFlags = new List<FlagCapture>();
    private List<FlagUIItem> flagUIItems = new List<FlagUIItem>();

    void Start()
    {
        InitializeFlagList();
    }

    private void InitializeFlagList()
    {
        // CHANGED: Get all flags from the newly combined InGameMenu
        if (InGameMenu.Instance != null)
        {
            allFlags.AddRange(InGameMenu.Instance.GetAllFlags());

            // Subscribe to flag state changes
            InGameMenu.Instance.OnFlagStateChanged += OnAnyFlagStateChanged;
        }
        else
        {
            Debug.LogWarning("InGameMenu instance not found! Make sure it is in the scene.");
            return;
        }

        // Create UI items for each flag
        foreach (var flag in allFlags)
        {
            var uiItem = Instantiate(flagItemPrefab, flagItemsContainer);
            uiItem.SetFlagData(flag);
            flagUIItems.Add(uiItem);
        }

        UpdateFlagCount();
    }

    private void OnAnyFlagStateChanged(FlagState newState)
    {
        UpdateFlagCount();
    }

    private void UpdateFlagCount()
    {
        if (flagCountText == null) return;

        // CHANGED: Pull counts from InGameMenu
        int playerCapturedCount = InGameMenu.Instance.GetCapturedFlagCount();
        int totalCount = InGameMenu.Instance.GetTotalFlagCount();

        flagCountText.text = $"{playerCapturedCount}/{totalCount} Flags Captured";
    }

    private void OnDestroy()
    {
        // CHANGED: Unsubscribe from InGameMenu
        if (InGameMenu.Instance != null)
        {
            InGameMenu.Instance.OnFlagStateChanged -= OnAnyFlagStateChanged;
        }
    }
}