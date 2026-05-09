using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach this to a MenuManager GameObject. Wire the Settings window (panel), the list of UI objects
/// to disable when settings window is open, and the UI controls (sliders/toggles/buttons).
/// - PlayButton/SettingsButton logic: SettingsButton -> OpenSettings(), PlayButton -> your PlaySelected() etc.
/// - This file now has an optional reference to an InputRebindingUI to show controls rebinding UI inside the settings.
/// </summary>
public class SettingsManager : MonoBehaviour
{
    [Header("UI Windows")]
    [Tooltip("Root GameObject of the settings window/panel. Will be SetActive(true/false) by this script.")]
    public GameObject settingsWindow;

    [Tooltip("UI GameObjects to disable while settings window is open (e.g. Play, Exit, other menu panels).")]
    public List<GameObject> objectsToDisableWhileSettingsOpen = new List<GameObject>();

    [Header("Controls (Legacy UI)")]
    public Slider sensitivitySlider; // set min/max in the Slider component (example 0.1 - 3.0)
    public Slider brightnessSlider;  // example range 0.0 - 2.0
    public Slider volumeSlider;      // example range 0.0 - 1.0
    public Toggle invertYToggle;

    [Header("Optional")]
    [Tooltip("Optional directional light that will have its intensity multiplied by brightness value.")]
    public Light directionalLight;

    [Tooltip("If true, the game will be paused (Time.timeScale=0) while settings window is open.")]
    public bool pauseGameWhileSettingsOpen = true;

    [Header("Controls Rebinding (Optional)")]
    [Tooltip("Optional component that provides the Runtime Rebinding UI. Assign the InputRebindingUI instance you create.")]
    public InputRebindingUI rebindUI;

    // internal
    private bool isOpen = false;
    private float baseDirectionalLightIntensity = 1f;
    private bool haveCachedLightIntensity = false;

    void Awake()
    {
        // Load saved settings into static holder
        GameSettings.Load();

        // Cache and apply initial runtime values
        ApplyAllSettingsToRuntime(forceApply: true);

        // Initialize UI controls from GameSettings
        if (sensitivitySlider != null) sensitivitySlider.value = GameSettings.Sensitivity;
        if (brightnessSlider != null) brightnessSlider.value = GameSettings.Brightness;
        if (volumeSlider != null) volumeSlider.value = GameSettings.Volume;
        if (invertYToggle != null) invertYToggle.isOn = GameSettings.InvertY;

        // Cache directional light base intensity
        if (directionalLight != null)
        {
            baseDirectionalLightIntensity = directionalLight.intensity;
            haveCachedLightIntensity = true;
        }

        // Ensure settings window starts closed
        if (settingsWindow != null) settingsWindow.SetActive(false);

        // Optionally hide rebind UI initially (if it's a child)
        if (rebindUI != null && rebindUI.gameObject != null)
            rebindUI.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        // Hook up UI callbacks if provided (so you can also wire them in inspector if you prefer)
        if (sensitivitySlider != null) sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
        if (brightnessSlider != null) brightnessSlider.onValueChanged.AddListener(OnBrightnessChanged);
        if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        if (invertYToggle != null) invertYToggle.onValueChanged.AddListener(OnInvertYChanged);
    }

    void OnDisable()
    {
        if (sensitivitySlider != null) sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
        if (brightnessSlider != null) brightnessSlider.onValueChanged.RemoveListener(OnBrightnessChanged);
        if (volumeSlider != null) volumeSlider.onValueChanged.RemoveListener(OnVolumeChanged);
        if (invertYToggle != null) invertYToggle.onValueChanged.RemoveListener(OnInvertYChanged);
    }

    // Open the settings: disable specified UI, show settings window, pause if desired
    public void OpenSettings()
    {
        if (isOpen) return;
        isOpen = true;

        foreach (var go in objectsToDisableWhileSettingsOpen)
        {
            if (go != null) go.SetActive(false);
        }

        if (settingsWindow != null) settingsWindow.SetActive(true);

        if (pauseGameWhileSettingsOpen)
        {
            Time.timeScale = 0f;
        }

        // Ensure UI reflects current values (in case changed elsewhere)
        if (sensitivitySlider != null) sensitivitySlider.value = GameSettings.Sensitivity;
        if (brightnessSlider != null) brightnessSlider.value = GameSettings.Brightness;
        if (volumeSlider != null) volumeSlider.value = GameSettings.Volume;
        if (invertYToggle != null) invertYToggle.isOn = GameSettings.InvertY;

        // If rebind UI assigned, refresh it and show it (you can hide it if you want it in a separate tab)
        if (rebindUI != null)
        {
            rebindUI.gameObject.SetActive(true);
            rebindUI.RefreshUI();
        }
    }

    // Close the settings: re-enable UI, hide settings window, resume game
    public void CloseSettings()
    {
        if (!isOpen) return;
        isOpen = false;

        GameSettings.Save();

        foreach (var go in objectsToDisableWhileSettingsOpen)
        {
            if (go != null) go.SetActive(true);
        }

        if (settingsWindow != null) settingsWindow.SetActive(false);

        if (pauseGameWhileSettingsOpen)
        {
            Time.timeScale = 1f;
        }

        // Hide the rebind UI while settings closed
        if (rebindUI != null)
            rebindUI.gameObject.SetActive(false);
    }

    // Reset sliders and runtime values to defaults (call from "Defaults" button)
    public void ResetDefaults()
    {
        GameSettings.ResetToDefaults();
        ApplyAllSettingsToRuntime(forceApply: true);

        if (sensitivitySlider != null) sensitivitySlider.value = GameSettings.Sensitivity;
        if (brightnessSlider != null) brightnessSlider.value = GameSettings.Brightness;
        if (volumeSlider != null) volumeSlider.value = GameSettings.Volume;
        if (invertYToggle != null) invertYToggle.isOn = GameSettings.InvertY;
    }

    // Individual callbacks for sliders/toggles
    public void OnSensitivityChanged(float val)
    {
        GameSettings.Sensitivity = val;
        // don't need to call Save every frame; Save on Close or Apply button
    }

    public void OnBrightnessChanged(float val)
    {
        GameSettings.Brightness = val;
        ApplyBrightnessToRuntime(val);
    }

    public void OnVolumeChanged(float val)
    {
        GameSettings.Volume = val;
        ApplyVolumeToRuntime(val);
    }

    public void OnInvertYChanged(bool val)
    {
        GameSettings.InvertY = val;
    }

    // An "Apply" button can call this to save immediately but keep window open
    public void Apply()
    {
        GameSettings.Save();
    }

    // Apply all settings to runtime values (call at startup and when resetting)
    private void ApplyAllSettingsToRuntime(bool forceApply = false)
    {
        ApplyVolumeToRuntime(GameSettings.Volume);
        ApplyBrightnessToRuntime(GameSettings.Brightness);
        // Sensitivity/invertY are just stored in GameSettings for other scripts to read
    }

    private void ApplyVolumeToRuntime(float volume)
    {
        // Simple global volume control
        AudioListener.volume = Mathf.Clamp01(volume);
    }

    private void ApplyBrightnessToRuntime(float brightness)
    {
        // Basic brightness application:
        // 1) Scale RenderSettings ambient intensity if available
        RenderSettings.ambientIntensity = brightness;

        // 2) Optionally scale directional light intensity if assigned
        if (directionalLight != null && haveCachedLightIntensity)
        {
            directionalLight.intensity = baseDirectionalLightIntensity * brightness;
        }
    }
}