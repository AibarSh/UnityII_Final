using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.SceneManagement;

/// <summary>
/// In-game pause menu with Input blocking, Settings persistence fixes and player-death handling.
/// - Sets PauseState.IsPaused when menu opens/closes so gameplay scripts can early-out.
/// - Disables PlayerInput.action maps (or PlayerInput components) if present while paused, restores on resume.
/// - Calls GameSettings.Save() before loading Main Menu to persist current settings.
/// - Subscribes to PlayerDeathNotifier (if present) to show a dedicated death menu (deathCanvasUI).
///   When death menu is shown the normal pause menu and settings are disabled and pause action is ignored.
/// </summary>
[DisallowMultipleComponent]
public class InGameMenu : MonoBehaviour
{
    [Header("UI")]
    [Tooltip("Root panel for the usual pause menu (Continue / Settings / Return).")]
    public GameObject pauseMenuUI;

    [Tooltip("Root panel that is shown on player death (Retry / Return to Main Menu).")]
    public GameObject deathCanvasUI;

    [Tooltip("UI element to be selected when opening the pause menu (for controller/keyboard navigation).")]
    public GameObject firstSelectedOnPause;

    [Tooltip("UI element to be selected when opening the death menu (for controller/keyboard navigation).")]
    public GameObject firstSelectedOnDeath;

    [Header("Settings")]
    public SettingsManager settingsManager;

    [Header("Main Menu")]
    [Tooltip("Scene name to load when returning to main menu. Make sure it's added to Build Settings.")]
    public string mainMenuSceneName = "MainMenu";

    [Header("Input (optional)")]
    [Tooltip("Optional InputActionReference pointing to a Pause/Toggle action in your Input Actions asset.")]
    public InputActionReference pauseActionRef;

    [Tooltip("Should the cursor be locked again when the menu is closed?")]
    public bool lockCursorOnResume = true;

    [Header("Player Death Notifier (optional)")]
    [Tooltip("Optional reference to the player's PlayerDeathNotifier. If not set the script will attempt to find one at runtime.")]
    public PlayerDeathNotifier playerDeathNotifier;

    // Track PlayerInput components we disabled so we can restore the original enabled state
    private List<PlayerInput> disabledPlayerInputs = new List<PlayerInput>();

    private InputAction pauseAction;
    private bool isPaused = false;
    private CursorLockMode previousLockState;
    private bool previousCursorVisible;

    void Awake()
    {
        // Ensure UIs start hidden
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        if (deathCanvasUI != null) deathCanvasUI.SetActive(false);

        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        // Setup pause action (either from reference or fallback)
        if (pauseActionRef != null && pauseActionRef.action != null)
            pauseAction = pauseActionRef.action;
        else
        {
            pauseAction = new InputAction("Pause", InputActionType.Button);
            pauseAction.AddBinding("<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");
        }

        // Subscribe to player death notifier if available (or try to find one)
        SubscribeToDeathNotifier();
    }

    void OnEnable()
    {
        if (pauseAction != null)
        {
            pauseAction.performed += OnPausePerformed;
            pauseAction.Enable();
        }

        // In case the death notifier is added later, ensure we subscribe
        if (playerDeathNotifier == null)
            SubscribeToDeathNotifier();
    }

    void OnDisable()
    {
        if (pauseAction != null)
        {
            pauseAction.performed -= OnPausePerformed;
            pauseAction.Disable();
        }

        if (playerDeathNotifier != null)
        {
            playerDeathNotifier.onDeath -= OnPlayerDeath;
        }
    }

    private void SubscribeToDeathNotifier()
    {
        if (playerDeathNotifier != null)
        {
            playerDeathNotifier.onDeath -= OnPlayerDeath; // guard duplicate
            playerDeathNotifier.onDeath += OnPlayerDeath;
            return;
        }

        // Try to find any PlayerDeathNotifier in the scene (useful when inspector reference is not set)
        var found = FindAnyObjectByType<PlayerDeathNotifier>();
        if (found != null)
        {
            playerDeathNotifier = found;
            playerDeathNotifier.onDeath -= OnPlayerDeath;
            playerDeathNotifier.onDeath += OnPlayerDeath;
        }
    }

    private void OnPlayerDeath(GameObject deadObject)
    {
        // When player dies, show the death UI. We use the same logic as Pause but force a "death mode".
        ShowDeathMenu();
    }

    private void OnPausePerformed(InputAction.CallbackContext ctx)
    {
        // If death menu is active, ignore pause input entirely (so pause UI doesn't show)
        if (deathCanvasUI != null && deathCanvasUI.activeSelf)
            return;

        // If settings window is open, close it first (Escape backs out)
        if (settingsManager != null && settingsManager.settingsWindow != null && settingsManager.settingsWindow.activeSelf)
        {
            settingsManager.CloseSettings();
            return;
        }

        TogglePause();
    }

    public void TogglePause()
    {
        if (isPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (isPaused) return;

        // Mark global pause flag
        PauseState.IsPaused = true;

        // Save cursor state then unlock and show for UI interaction
        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Disable PlayerInput components' actions so PlayerInput-driven action maps stop delivering gameplay controls
        disabledPlayerInputs.Clear();
        var playerInputs = Object.FindObjectsByType<PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var pi in playerInputs)
        {
            if (pi.actions != null && pi.actions.enabled)
            {
                pi.actions.Disable();
                disabledPlayerInputs.Add(pi);
            }
        }

        // Show pause UI and pause time
        if (pauseMenuUI != null) pauseMenuUI.SetActive(true);
        Time.timeScale = 0f;

        if (firstSelectedOnPause != null)
            EventSystem.current?.SetSelectedGameObject(firstSelectedOnPause);

        isPaused = true;
    }

    public void Resume()
    {
        if (!isPaused) return;

        // Hide pause UI and resume time
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        Time.timeScale = 1f;

        // Restore PlayerInput action maps we previously disabled
        foreach (var pi in disabledPlayerInputs)
        {
            if (pi != null && pi.actions != null)
            {
                pi.actions.Enable();
            }
        }
        disabledPlayerInputs.Clear();

        // Clear global pause flag
        PauseState.IsPaused = false;

        // Restore cursor lock state (or previous state)
        if (lockCursorOnResume)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = previousLockState;
            Cursor.visible = previousCursorVisible;
        }

        // If settings window is open, close it (save)
        if (settingsManager != null && settingsManager.settingsWindow != null && settingsManager.settingsWindow.activeSelf)
        {
            settingsManager.CloseSettings();
        }

        EventSystem.current?.SetSelectedGameObject(null);

        isPaused = false;
    }

    /// <summary>
    /// Show the dedicated death UI and disable normal pause/settings interactions.
    /// </summary>
    public void ShowDeathMenu()
    {
        // Save and set pause state
        PauseState.IsPaused = true;

        // Unlock cursor for menu interaction
        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Disable PlayerInput actions (same as Pause) so gameplay input stops
        disabledPlayerInputs.Clear();
        var playerInputs = Object.FindObjectsByType<PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var pi in playerInputs)
        {
            if (pi.actions != null && pi.actions.enabled)
            {
                pi.actions.Disable();
                disabledPlayerInputs.Add(pi);
            }
        }

        // Ensure regular pause UI is hidden
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);

        // Close settings if open
        if (settingsManager != null && settingsManager.settingsWindow != null && settingsManager.settingsWindow.activeSelf)
        {
            settingsManager.CloseSettings();
        }

        // Show death UI and stop time
        if (deathCanvasUI != null) deathCanvasUI.SetActive(true);
        Time.timeScale = 0.05f;

        // Set selected element in death menu for controller navigation
        if (firstSelectedOnDeath != null)
            EventSystem.current?.SetSelectedGameObject(firstSelectedOnDeath);

        // Also disable the pauseAction to prevent toggling pause while death menu is active
        if (pauseAction != null && pauseAction.enabled)
            pauseAction.Disable();

        // mark local state
        isPaused = true;
    }

    /// <summary>
    /// Hide death UI and restore inputs. Usually you call Retry() or return to main menu instead of hiding.
    /// </summary>
    public void HideDeathMenu()
    {
        if (deathCanvasUI != null) deathCanvasUI.SetActive(false);

        // Restore time and input maps
        Time.timeScale = 1f;

        foreach (var pi in disabledPlayerInputs)
        {
            if (pi != null && pi.actions != null) pi.actions.Enable();
        }
        disabledPlayerInputs.Clear();

        PauseState.IsPaused = false;

        // Restore cursor lock or previous values
        if (lockCursorOnResume)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = previousLockState;
            Cursor.visible = previousCursorVisible;
        }

        // Re-enable pause action if it was disabled
        if (pauseAction != null && !pauseAction.enabled)
            pauseAction.Enable();

        isPaused = false;
    }

    public void Retry()
    {
        // Ensure the game is unpaused and time scale is normal before reloading
        Time.timeScale = 1f;
        PauseState.IsPaused = false;

        // Optionally save settings before restarting
        GameSettings.Save();

        // Reload the currently active scene
        var activeScene = SceneManager.GetActiveScene();
        if (activeScene.IsValid())
        {
            SceneManager.LoadScene(activeScene.name);
        }
        else
        {
            Debug.LogWarning("InGameMenu.Retry: Active scene is not valid, unable to reload.");
        }
    }

    public void OnContinuePressed()
    {
        // Do nothing if death menu is active
        if (deathCanvasUI != null && deathCanvasUI.activeSelf) return;
        Resume();
    }

    public void OnSettingsPressed()
    {
        // Do nothing if death menu is active (settings should not open on death)
        if (deathCanvasUI != null && deathCanvasUI.activeSelf) return;

        if (settingsManager == null)
        {
            Debug.LogWarning("InGameMenu: SettingsManager is not assigned.");
            return;
        }

        // Ensure the pause panel is temporarily disabled while settings are open
        if (!settingsManager.objectsToDisableWhileSettingsOpen.Contains(pauseMenuUI))
            settingsManager.objectsToDisableWhileSettingsOpen.Add(pauseMenuUI);

        settingsManager.OpenSettings();
    }

    public void OnReturnToMainMenuPressed()
    {
        // Save settings first so they're persisted before scene change
        GameSettings.Save();

        // Restore time scale to avoid loading main menu paused
        Time.timeScale = 1f;
        PauseState.IsPaused = false;

        // Re-enable pauseAction if disabled (so scene switch can still use inputs as expected after load)
        if (pauseAction != null && !pauseAction.enabled)
            pauseAction.Enable();

        if (string.IsNullOrEmpty(mainMenuSceneName))
        {
            Debug.LogWarning("InGameMenu: mainMenuSceneName is empty. Please assign the main menu scene name in Build Settings.");
            return;
        }

        SceneManager.LoadScene(mainMenuSceneName);
    }
}