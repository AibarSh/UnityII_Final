using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Combined GameManager / InGameMenu that handles Pause, Settings, Death, and Flag Win Conditions.
/// </summary>
[DisallowMultipleComponent]
public class InGameMenu : MonoBehaviour
{
    public static InGameMenu Instance { get; private set; }
    [Header("Current Level Name (for saving)")]
    public string currentLevelName = "";

    [Header("UI Windows")]
    public GameObject pauseMenuUI;
    public GameObject deathCanvasUI;
    [Tooltip("Root panel that is shown when the player captures all flags.")]
    public GameObject winScreenUI;

    [Header("UI Navigation (Controllers/Keyboard)")]
    public GameObject firstSelectedOnPause;
    public GameObject firstSelectedOnDeath;
    public GameObject firstSelectedOnWin;

    [Header("Settings")]
    public SettingsUI settingsManager;

    [Header("Main Menu")]
    public string mainMenuSceneName = "MainMenu";

    [Header("Input (optional)")]
    public InputActionReference pauseActionRef;
    public bool lockCursorOnResume = true;

    [Header("Player Death Notifier (optional)")]
    public PlayerDeathNotifier playerDeathNotifier;

    // --- Flag Management Events ---
    public event Action<FlagState> OnFlagStateChanged;
    public event Action OnAllFlagsCaptured;

    // --- Internal State ---
    private List<PlayerInput> disabledPlayerInputs = new List<PlayerInput>();
    private InputAction pauseAction;
    private bool isPaused = false;
    private CursorLockMode previousLockState;
    private bool previousCursorVisible;

    private FlagCapture[] allFlags;
    private bool gameWon = false;

    void Awake()
    {
        // Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Ensure UIs start hidden
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        if (deathCanvasUI != null) deathCanvasUI.SetActive(false);
        if (winScreenUI != null) winScreenUI.SetActive(false);

        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        // Setup pause action
        if (pauseActionRef != null && pauseActionRef.action != null)
            pauseAction = pauseActionRef.action;
        else
        {
            pauseAction = new InputAction("Pause", InputActionType.Button);
            pauseAction.AddBinding("<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");
        }

        allFlags = FindObjectsByType<FlagCapture>(FindObjectsSortMode.None);
        SubscribeToDeathNotifier();
    }

    void Start()
    { 
        foreach (var flag in allFlags)
        {
            flag.OnFlagStateChanged += OnFlagStateChangedHandler;
        }
    }

    void OnEnable()
    {
        if (pauseAction != null)
        {
            pauseAction.performed += OnPausePerformed;
            pauseAction.Enable();
        }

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

    private void OnDestroy()
    {
        // Clean up flag subscriptions
        if (allFlags != null)
        {
            foreach (var flag in allFlags)
            {
                if (flag != null)
                    flag.OnFlagStateChanged -= OnFlagStateChangedHandler;
            }
        }
    }

    // ==========================================
    // FLAG & WIN LOGIC
    // ==========================================

    private void OnFlagStateChangedHandler(FlagState newState)
    {
        if (gameWon) return;

        OnFlagStateChanged?.Invoke(newState);

        if (AllFlagsCaptured())
        {
            ShowWinMenu();
        }
    }

    public FlagCapture[] GetAllFlags() => allFlags;
    public int GetTotalFlagCount() => allFlags != null ? allFlags.Length : 0;

    public int GetCapturedFlagCount()
    {
        if (allFlags == null) return 0;
        int count = 0;
        foreach (var flag in allFlags)
        {
            if (flag.IsPlayerCaptured) count++;
        }
        return count;
    }

    public bool AllFlagsCaptured()
    {
        if (allFlags == null || allFlags.Length == 0) return false;
        foreach (var flag in allFlags)
        {
            if (!flag.IsPlayerCaptured) return false;
        }
        return true;
    }

    public void ShowWinMenu()
    {
        if (gameWon) return;
        gameWon = true;

        OnAllFlagsCaptured?.Invoke();

        // Lock state and disable inputs using existing menu logic
        PrepareMenuState();

        if (winScreenUI != null) winScreenUI.SetActive(true);

        if (firstSelectedOnWin != null)
            EventSystem.current?.SetSelectedGameObject(firstSelectedOnWin);

        SaveSystem.SaveLevelCompletion(currentLevelName, true);
    }

    // ==========================================
    // DEATH LOGIC
    // ==========================================

    private void SubscribeToDeathNotifier()
    {
        if (playerDeathNotifier != null)
        {
            playerDeathNotifier.onDeath -= OnPlayerDeath;
            playerDeathNotifier.onDeath += OnPlayerDeath;
            return;
        }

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
        ShowDeathMenu();
    }

    public void ShowDeathMenu()
    {
        PrepareMenuState();
        Time.timeScale = 0.05f; // Slow motion for death

        if (deathCanvasUI != null) deathCanvasUI.SetActive(true);

        if (firstSelectedOnDeath != null)
            EventSystem.current?.SetSelectedGameObject(firstSelectedOnDeath);
    }

    public void HideDeathMenu()
    {
        if (deathCanvasUI != null) deathCanvasUI.SetActive(false);
        RestoreGameState();
    }

    // ==========================================
    // PAUSE LOGIC
    // ==========================================

    private void OnPausePerformed(InputAction.CallbackContext ctx)
    {
        // Block pause if Dead or Won
        if ((deathCanvasUI != null && deathCanvasUI.activeSelf) ||
            (winScreenUI != null && winScreenUI.activeSelf))
            return;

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

        PrepareMenuState();

        if (pauseMenuUI != null) pauseMenuUI.SetActive(true);

        if (firstSelectedOnPause != null)
            EventSystem.current?.SetSelectedGameObject(firstSelectedOnPause);
    }

    public void Resume()
    {
        if (!isPaused) return;

        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        RestoreGameState();
    }

    // ==========================================
    // HELPER METHODS (DRY Principle)
    // ==========================================

    /// <summary>
    /// Handles the boilerplate of pausing time, unlocking the cursor, disabling player inputs, and closing other UIs.
    /// </summary>
    private void PrepareMenuState()
    {
        PauseState.IsPaused = true;
        isPaused = true;
        Time.timeScale = 0f;

        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        disabledPlayerInputs.Clear();
        var playerInputs = FindObjectsByType<PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var pi in playerInputs)
        {
            if (pi.actions != null && pi.actions.enabled)
            {
                pi.actions.Disable();
                disabledPlayerInputs.Add(pi);
            }
        }

        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        if (settingsManager != null && settingsManager.settingsWindow != null && settingsManager.settingsWindow.activeSelf)
        {
            settingsManager.CloseSettings();
        }

        if (pauseAction != null && pauseAction.enabled)
            pauseAction.Disable();
    }

    /// <summary>
    /// Handles the boilerplate of resuming time, locking the cursor, and re-enabling player inputs.
    /// </summary>
    private void RestoreGameState()
    {
        Time.timeScale = 1f;
        PauseState.IsPaused = false;
        isPaused = false;

        foreach (var pi in disabledPlayerInputs)
        {
            if (pi != null && pi.actions != null) pi.actions.Enable();
        }
        disabledPlayerInputs.Clear();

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

        if (settingsManager != null && settingsManager.settingsWindow != null && settingsManager.settingsWindow.activeSelf)
        {
            settingsManager.CloseSettings();
        }

        EventSystem.current?.SetSelectedGameObject(null);

        if (pauseAction != null && !pauseAction.enabled)
            pauseAction.Enable();
    }

    // ==========================================
    // BUTTON CALLBACKS
    // ==========================================

    public void Retry()
    {
        Time.timeScale = 1f;
        PauseState.IsPaused = false;
        GameSettings.Save();

        var activeScene = SceneManager.GetActiveScene();
        if (activeScene.IsValid()) SceneManager.LoadScene(activeScene.name);
    }

    public void OnContinuePressed()
    {
        if (deathCanvasUI != null && deathCanvasUI.activeSelf) return;
        Resume();
    }

    public void OnSettingsPressed()
    {
        if ((deathCanvasUI != null && deathCanvasUI.activeSelf) || (winScreenUI != null && winScreenUI.activeSelf)) return;

        if (settingsManager == null) return;

        if (!settingsManager.objectsToDisableWhileSettingsOpen.Contains(pauseMenuUI))
            settingsManager.objectsToDisableWhileSettingsOpen.Add(pauseMenuUI);

        settingsManager.OpenSettings();
    }

    public void OnReturnToMainMenuPressed()
    {
        GameSettings.Save();
        Time.timeScale = 1f;
        PauseState.IsPaused = false;

        if (pauseAction != null && !pauseAction.enabled) pauseAction.Enable();

        SceneManager.LoadScene(mainMenuSceneName);
    }
}