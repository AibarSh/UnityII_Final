using UnityEngine;

/// <summary>
/// Simple runtime and persistent storage for game settings.
/// Call GameSettings.Load() at startup, and GameSettings.Save() when you want persistence flushed.
/// Other scripts can read GameSettings.Sensitivity, etc.
/// </summary>
public static class GameSettings
{
    // Runtime values (initialized by Load)
    public static float Sensitivity = 1f;
    public static float Brightness = 1f;
    public static float Volume = 1f;
    public static bool InvertY = false;

    // Keys used in PlayerPrefs
    private const string KEY_SENS = "settings_sensitivity";
    private const string KEY_BRIGHT = "settings_brightness";
    private const string KEY_VOLUME = "settings_volume";
    private const string KEY_INVERT = "settings_inverty";

    // Default values
    public const float DEFAULT_SENS = 1f;
    public const float DEFAULT_BRIGHT = 1f;
    public const float DEFAULT_VOLUME = 1f;
    public const bool DEFAULT_INVERT = false;

    // Load saved settings (or defaults if none)
    public static void Load()
    {
        Sensitivity = PlayerPrefs.GetFloat(KEY_SENS, DEFAULT_SENS);
        Brightness = PlayerPrefs.GetFloat(KEY_BRIGHT, DEFAULT_BRIGHT);
        Volume = PlayerPrefs.GetFloat(KEY_VOLUME, DEFAULT_VOLUME);
        InvertY = PlayerPrefs.GetInt(KEY_INVERT, DEFAULT_INVERT ? 1 : 0) == 1;
    }

    // Save current runtime values to disk
    public static void Save()
    {
        PlayerPrefs.SetFloat(KEY_SENS, Sensitivity);
        PlayerPrefs.SetFloat(KEY_BRIGHT, Brightness);
        PlayerPrefs.SetFloat(KEY_VOLUME, Volume);
        PlayerPrefs.SetInt(KEY_INVERT, InvertY ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Reset runtime values to defaults (does not auto-save)
    public static void ResetToDefaults()
    {
        Sensitivity = DEFAULT_SENS;
        Brightness = DEFAULT_BRIGHT;
        Volume = DEFAULT_VOLUME;
        InvertY = DEFAULT_INVERT;
    }
}