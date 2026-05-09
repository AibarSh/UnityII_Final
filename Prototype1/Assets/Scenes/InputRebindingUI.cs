using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// Runtime UI for rebinding actions from an InputActionAsset.
/// - Assign actionsAsset (your .inputactions generated asset or reference).
/// - Set actionMapName (e.g. "Tank") to the action map to display.
/// - Provide a listParent (RectTransform) to hold rows and a rebindEntryPrefab (UI row prefab).
/// 
/// Rebind entry prefab should contain:
/// - Text component for action name (assigned to actionNameText)
/// - Text component for binding display (assigned to bindingText)
/// - Button for "Rebind" (assigned to rebindButton)
/// - Button for "Reset" (assigned to resetButton)
/// - Optional Button for "Cancel" that will be activated only during an interactive rebind
/// 
/// The script auto-saves binding overrides JSON to PlayerPrefs under the key "input_rebinds_{assetName}".
/// Call RefreshUI() to rebuild rows (SettingsManager will call this when opening the settings).
/// </summary>
public class InputRebindingUI : MonoBehaviour
{
    [Header("Input Asset")]
    public InputActionAsset actionsAsset;
    public string actionMapName = "Tank";

    [Header("UI Prefab / Parent")]
    [Tooltip("Parent transform under which row entries will be instantiated")]
    public RectTransform listParent;
    [Tooltip("Prefab for a single rebind row. See class comments for required child components.")]
    public GameObject rebindEntryPrefab;

    [Header("Optional")]
    [Tooltip("If true, automatically load saved overrides from PlayerPrefs on Start()")]
    public bool autoLoadSavedOverrides = true;

    // internal list of created rows so we can clear them
    private List<GameObject> createdRows = new List<GameObject>();

    // PlayerPrefs key base
    private string PrefsKey => actionsAsset != null ? $"input_rebinds_{actionsAsset.name}" : "input_rebinds_unknown";

    void Start()
    {
        if (autoLoadSavedOverrides)
            LoadOverridesFromPrefs();

        RefreshUI();
    }

    /// <summary>
    /// Remove existing UI rows and recreate from current asset action map.
    /// Call this whenever action map changes or when you want to refresh displayed binding strings.
    /// </summary>
    public void RefreshUI()
    {
        ClearRows();

        if (actionsAsset == null)
        {
            Debug.LogWarning("InputRebindingUI: actionsAsset is not assigned.");
            return;
        }
        var map = actionsAsset.FindActionMap(actionMapName, throwIfNotFound: false);
        if (map == null)
        {
            Debug.LogWarning($"InputRebindingUI: action map '{actionMapName}' not found in asset '{actionsAsset.name}'.");
            return;
        }

        foreach (var action in map.actions)
        {
            // For each action we will create rows for each binding that is not part of a composite (or show the composite root)
            for (int b = 0; b < action.bindings.Count; ++b)
            {
                var binding = action.bindings[b];

                // Skip internal bindings that are part of a composite (we'll display the composite root only)
                if (binding.isPartOfComposite) continue;

                // Create a UI row
                if (rebindEntryPrefab == null || listParent == null)
                {
                    Debug.LogWarning("InputRebindingUI: rebindEntryPrefab or listParent is not assigned.");
                    return;
                }

                var row = Instantiate(rebindEntryPrefab, listParent, worldPositionStays: false);
                createdRows.Add(row);

                // Try to find expected child components by name (common pattern)
                var actionNameText = row.transform.Find("ActionName")?.GetComponent<Text>();
                var bindingText = row.transform.Find("BindingText")?.GetComponent<Text>();
                var rebindButton = row.transform.Find("RebindButton")?.GetComponent<Button>();
                var resetButton = row.transform.Find("ResetButton")?.GetComponent<Button>();
                var cancelButton = row.transform.Find("CancelButton")?.GetComponent<Button>();

                if (actionNameText != null) actionNameText.text = action.name;
                if (bindingText != null) bindingText.text = GetBindingDisplayString(action, b);

                // Capture local vars for closures
                int bindingIndex = b;
                InputAction capturedAction = action;

                if (rebindButton != null)
                {
                    rebindButton.onClick.AddListener(() =>
                    {
                        StartRebind(capturedAction, bindingIndex, bindingText, cancelButton);
                    });
                }

                if (resetButton != null)
                {
                    resetButton.onClick.AddListener(() =>
                    {
                        ResetBinding(capturedAction, bindingIndex);
                        // Refresh the display
                        if (bindingText != null) bindingText.text = GetBindingDisplayString(capturedAction, bindingIndex);
                    });
                }

                if (cancelButton != null)
                {
                    // Cancel button is hidden by default; only used during a rebind session
                    cancelButton.gameObject.SetActive(false);
                    cancelButton.onClick.AddListener(() =>
                    {
                        // Cancel the currently running rebind (the running operation handles deactivation)
                        CancelCurrentRebind();
                    });
                }
            }
        }
    }

    private void ClearRows()
    {
        foreach (var go in createdRows)
        {
            if (go != null) Destroy(go);
        }
        createdRows.Clear();
    }

    private string GetBindingDisplayString(InputAction action, int bindingIndex)
    {
        if (action == null) return "";
        if (bindingIndex < 0 || bindingIndex >= action.bindings.Count) return "";

        var display = action.GetBindingDisplayString(bindingIndex, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        if (string.IsNullOrEmpty(display)) display = "<unbound>";
        return display;
    }

    // Keep reference to running rebind so we can cancel if needed
    private InputActionRebindingExtensions.RebindingOperation currentRebindOp;

    /// <summary>
    /// Starts an interactive rebind for the given action and binding index.
    /// Updates bindingText while waiting for the new key.
    /// Optionally shows a cancelButton when provided.
    /// </summary>
    private void StartRebind(InputAction action, int bindingIndex, Text bindingText, Button cancelButton = null)
    {
        if (action == null)
            return;

        if (currentRebindOp != null)
        {
            Debug.Log("InputRebindingUI: A rebind is already in progress. Cancel it first.");
            return;
        }

        // Disable the action so it doesn't trigger gameplay while rebinding
        action.Disable();

        // Update UI
        if (bindingText != null) bindingText.text = "Press a key...";
        if (cancelButton != null) cancelButton.gameObject.SetActive(true);

        // Start interactive rebind
        currentRebindOp = action.PerformInteractiveRebinding(bindingIndex)
            .WithControlsExcluding("Mouse") // optional: exclude mouse movement; keep mouse button if you want
            .OnCancel(operation =>
            {
                // Re-enable action and restore UI
                action.Enable();
                if (bindingText != null) bindingText.text = GetBindingDisplayString(action, bindingIndex);
                if (cancelButton != null) cancelButton.gameObject.SetActive(false);
                currentRebindOp = null;
                Debug.Log($"Rebind for {action.name} cancelled.");
            })
            .OnComplete(operation =>
            {
                // Apply and save
                action.Enable();
                if (bindingText != null) bindingText.text = GetBindingDisplayString(action, bindingIndex);
                if (cancelButton != null) cancelButton.gameObject.SetActive(false);

                // Persist overrides (save asset-level overrides to PlayerPrefs)
                SaveOverridesToPrefs();

                currentRebindOp.Dispose();
                currentRebindOp = null;

                Debug.Log($"Rebind for {action.name} completed. New binding: {GetBindingDisplayString(action, bindingIndex)}");
            })
            .Start();
    }

    /// <summary>
    /// Cancel the currently active rebind operation (if any).
    /// </summary>
    private void CancelCurrentRebind()
    {
        if (currentRebindOp != null)
        {
            currentRebindOp.Cancel();
        }
    }

    /// <summary>
    /// Reset a specific binding override back to its default.
    /// </summary>
    private void ResetBinding(InputAction action, int bindingIndex)
    {
        if (action == null) return;
        try
        {
            action.RemoveBindingOverride(bindingIndex);
            SaveOverridesToPrefs();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"InputRebindingUI: failed to reset binding for {action.name} index {bindingIndex}: {ex.Message}");
        }
    }

    /// <summary>
    /// Reset all overrides on the whole asset (useful for a "Reset All" button).
    /// </summary>
    public void ResetAllBindingsToDefault()
    {
        if (actionsAsset == null) return;
        foreach (var map in actionsAsset.actionMaps)
        {
            foreach (var action in map.actions)
            {
                action.RemoveAllBindingOverrides();
            }
        }

        PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.Save();

        RefreshUI();
    }

    /// <summary>
    /// Save current overrides from the InputActionAsset into PlayerPrefs as JSON.
    /// </summary>
    private void SaveOverridesToPrefs()
    {
        if (actionsAsset == null) return;
        try
        {
            string json = actionsAsset.SaveBindingOverridesAsJson();
            PlayerPrefs.SetString(PrefsKey, json);
            PlayerPrefs.Save();
            Debug.Log($"InputRebindingUI: saved binding overrides ({json?.Length ?? 0} chars).");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("InputRebindingUI: Failed to save binding overrides: " + ex.Message);
        }
    }

    /// <summary>
    /// Load any previously saved overrides from PlayerPrefs and apply them to the asset.
    /// </summary>
    private void LoadOverridesFromPrefs()
    {
        if (actionsAsset == null) return;
        if (!PlayerPrefs.HasKey(PrefsKey)) return;

        string json = PlayerPrefs.GetString(PrefsKey);
        if (string.IsNullOrEmpty(json)) return;

        try
        {
            actionsAsset.LoadBindingOverridesFromJson(json);
            Debug.Log("InputRebindingUI: loaded binding overrides from PlayerPrefs.");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("InputRebindingUI: Failed to load binding overrides: " + ex.Message);
        }
    }
}