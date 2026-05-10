using UnityEngine;
using System;
using System.Collections.Generic;

/// <summary>
/// Singleton manager for all flags in the scene.
/// Checks for win condition when all flags are captured by the player.
/// </summary>
public class FlagManager : MonoBehaviour
{
    public static FlagManager Instance { get; private set; }

    [SerializeField] private GameObject winScreenUI;

    private FlagCapture[] allFlags;
    private bool gameWon = false;

    // Public events that other scripts can subscribe to
    public event Action<FlagState> OnFlagStateChanged;
    public event Action OnAllFlagsCaptured;

    void Awake()
    {
        // Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    void Start()
    {
        allFlags = FindObjectsOfType<FlagCapture>();

        // Subscribe to all flags
        foreach (var flag in allFlags)
        {
            flag.OnFlagStateChanged += OnFlagStateChangedHandler;
        }
    }

    private void OnFlagStateChangedHandler(FlagState newState)
    {
        if (gameWon) return;

        // Invoke event for other listeners
        OnFlagStateChanged?.Invoke(newState);

        // Check if all flags are player captured
        if (AllFlagsCaptured())
        {
            WinGame();
        }
    }

    /// <summary>
    /// Returns all flags in the scene.
    /// </summary>
    public FlagCapture[] GetAllFlags()
    {
        return allFlags;
    }

    /// <summary>
    /// Returns total number of flags.
    /// </summary>
    public int GetTotalFlagCount()
    {
        return allFlags != null ? allFlags.Length : 0;
    }

    /// <summary>
    /// Returns number of flags captured by player.
    /// </summary>
    public int GetCapturedFlagCount()
    {
        if (allFlags == null) return 0;

        int count = 0;
        foreach (var flag in allFlags)
        {
            if (flag.IsPlayerCaptured)
                count++;
        }
        return count;
    }

    /// <summary>
    /// Checks if all flags are captured by player.
    /// </summary>
    public bool AllFlagsCaptured()
    {
        if (allFlags == null || allFlags.Length == 0) return false;

        foreach (var flag in allFlags)
        {
            if (!flag.IsPlayerCaptured)
                return false;
        }
        return true;
    }

    private void WinGame()
    {
        gameWon = true;

        // Pause the game
        Time.timeScale = 0f;
        PauseState.IsPaused = true;

        // Invoke win event
        OnAllFlagsCaptured?.Invoke();

        // Show win screen
        if (winScreenUI != null)
            winScreenUI.SetActive(true);
    }

    private void OnDestroy()
    {
        if (allFlags != null)
        {
            foreach (var flag in allFlags)
            {
                if (flag != null)
                    flag.OnFlagStateChanged -= OnFlagStateChangedHandler;
            }
        }
    }
}