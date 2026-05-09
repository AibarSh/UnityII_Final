using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

/// <summary>
/// Pause menu controller with support for the new Unity Input System.
/// - Automatically appears on scene load (configurable)
/// - Continue / Settings / Return to Main Menu buttons
/// - Spawn options: choose tank prefab and spawn point
/// - Works with either an explicit InputActionReference (pauseActionRef) or an InputActionAsset + action/map names
/// - Optionally toggles action maps (gameplay/ui) when menu is opened/closed
/// 
/// Usage:
/// - Assign UI references in inspector (or name them under PauseMenu panel so TryAutoWireUI can find them)
/// - If using new Input System, assign pauseActionRef (recommended) OR assign inputActions & pauseActionMap/pauseActionName
/// - If you have a "Gameplay" action map you want disabled while the menu is open, set gameActionMapName.
/// - For UI navigation with gamepad/keyboard, ensure Project has an InputSystemUIInputModule configured on the EventSystem (standard setup).
/// </summary>
public class PauseMenuController : MonoBehaviour
{
    [Header("UI Root")]
    public GameObject pauseMenuRoot;         // Root panel containing the pause UI (set active/inactive)
    public GameObject settingsPanel;         // Optional sub-panel for settings
    public GameObject spawnPanel;            // Optional sub-panel for spawn controls

    [Header("Buttons (optional -- auto-find if null)")]
    public Button continueButton;
    public Button returnMainMenuButton;
    public Button settingsToggleButton;
    public Button spawnButton;

    [Header("Spawn Options UI (UI Dropdowns)")]
    public Dropdown tankDropdown;            // Which tank prefab to spawn
    public Dropdown spawnPointDropdown;      // Which spawn point to use

    [Header("Spawn Data")]
    public GameObject[] tankPrefabs;         // Prefabs to choose from
    public Transform[] spawnPoints;          // Transforms (positions) to spawn at
    public bool hideMenuAfterSpawn = true;   // Hide menu and resume after spawning
    public string mainMenuSceneName = "MainMenu"; // Scene name to load for return to menu

    [Header("Behavior")]
    public bool showOnStart = true;          // Show the menu automatically when scene loads
    public bool allowMultipleSpawns = true;  // Allow spawning multiple tanks

    [Header("New Input System")]
    [Tooltip("Prefer assigning this reference to your Pause/ToggleMenu action directly.")]
    public InputActionReference pauseActionRef;
    [Tooltip("Alternatively, provide an InputActionAsset and the action map + action names to find the action at runtime.")]
    public InputActionAsset inputActions;
    public string pauseActionMap = "UI";
    public string pauseActionName = "Pause";
    [Tooltip("If you want to automatically disable your gameplay action map while the menu is open, provide its name.")]
    public string gameActionMapName = "Gameplay";

    // internal reference to the bound action (if found)
    private InputAction boundPauseAction;

    void Awake()
    {
        TryAutoWireUI();
        HookupButtons();

        // Resolve the pause action (prefer InputActionReference if assigned)
        if (pauseActionRef != null && pauseActionRef.action != null)
        {
            boundPauseAction = pauseActionRef.action;
        }
        else if (inputActions != null && !string.IsNullOrEmpty(pauseActionMap) && !string.IsNullOrEmpty(pauseActionName))
        {
            var map = inputActions.FindActionMap(pauseActionMap, false);
            if (map != null)
                boundPauseAction = map.FindAction(pauseActionName, false);
        }

        if (boundPauseAction != null)
        {
            boundPauseAction.performed -= OnPauseActionPerformed;
            boundPauseAction.performed += OnPauseActionPerformed;
            // If action is part of an enabled asset, ensure it's enabled so it receives input.
            // We intentionally don't enable the entire asset here; assume the asset is enabled by PlayerInput or elsewhere.
        }
        else
        {
            Debug.LogWarning($"{name}: No pause action bound. Assign pauseActionRef or inputActions+names to enable toggle via Input System.");
        }
    }

    void Start()
    {
        PopulateDropdowns();

        if (showOnStart)
            ShowMenu();
        else
            HideMenu();
    }

    void OnDestroy()
    {
        UnhookPauseAction();
        // Make sure the game is not left paused if this object is destroyed
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnDisable()
    {
        UnhookPauseAction();
    }

    void UnhookPauseAction()
    {
        if (boundPauseAction != null)
        {
            boundPauseAction.performed -= OnPauseActionPerformed;
        }
    }

    void HookupButtons()
    {
        // Hook up listeners safely (avoid duplicate subscriptions)
        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(OnContinue);
            continueButton.onClick.AddListener(OnContinue);
        }
        if (returnMainMenuButton != null)
        {
            returnMainMenuButton.onClick.RemoveListener(OnReturnToMainMenu);
            returnMainMenuButton.onClick.AddListener(OnReturnToMainMenu);
        }
        if (settingsToggleButton != null)
        {
            settingsToggleButton.onClick.RemoveListener(OnToggleSettings);
            settingsToggleButton.onClick.AddListener(OnToggleSettings);
        }
        if (spawnButton != null)
        {
            spawnButton.onClick.RemoveListener(OnSpawnSelectedTank);
            spawnButton.onClick.AddListener(OnSpawnSelectedTank);
        }
    }

    void TryAutoWireUI()
    {
        // If pauseMenuRoot is not assigned, try to find a GameObject named "PauseMenu" in scene
        if (pauseMenuRoot == null)
            pauseMenuRoot = GameObject.Find("PauseMenu");

        // If buttons are not assigned attempt to find them as children
        if (pauseMenuRoot != null)
        {
            if (continueButton == null)
            {
                var t = pauseMenuRoot.transform.Find("ContinueButton");
                if (t != null) continueButton = t.GetComponent<Button>();
            }
            if (returnMainMenuButton == null)
            {
                var t = pauseMenuRoot.transform.Find("ReturnToMainMenuButton");
                if (t != null) returnMainMenuButton = t.GetComponent<Button>();
            }
            if (settingsToggleButton == null)
            {
                var t = pauseMenuRoot.transform.Find("SettingsButton");
                if (t != null) settingsToggleButton = t.GetComponent<Button>();
            }
            if (spawnButton == null)
            {
                var t = pauseMenuRoot.transform.Find("SpawnPanel/SpawnButton");
                if (t != null) spawnButton = t.GetComponent<Button>();
            }
            if (settingsPanel == null)
            {
                var t = pauseMenuRoot.transform.Find("SettingsPanel");
                if (t != null) settingsPanel = t.gameObject;
            }
            if (spawnPanel == null)
            {
                var t = pauseMenuRoot.transform.Find("SpawnPanel");
                if (t != null) spawnPanel = t.gameObject;
            }
            if (tankDropdown == null)
            {
                var t = pauseMenuRoot.transform.Find("SpawnPanel/TankDropdown");
                if (t != null) tankDropdown = t.GetComponent<Dropdown>();
            }
            if (spawnPointDropdown == null)
            {
                var t = pauseMenuRoot.transform.Find("SpawnPanel/SpawnPointDropdown");
                if (t != null) spawnPointDropdown = t.GetComponent<Dropdown>();
            }
        }
    }

    void PopulateDropdowns()
    {
        if (tankDropdown != null)
        {
            tankDropdown.options = new List<Dropdown.OptionData>();
            if (tankPrefabs != null && tankPrefabs.Length > 0)
            {
                foreach (var p in tankPrefabs)
                    tankDropdown.options.Add(new Dropdown.OptionData(p != null ? p.name : "null"));
                tankDropdown.value = 0;
            }
            else
            {
                tankDropdown.options.Add(new Dropdown.OptionData("<no prefabs>"));
            }
            tankDropdown.RefreshShownValue();
        }

        if (spawnPointDropdown != null)
        {
            spawnPointDropdown.options = new List<Dropdown.OptionData>();
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                for (int i = 0; i < spawnPoints.Length; i++)
                {
                    var s = spawnPoints[i];
                    string label = s != null ? s.name : $"Point {i}";
                    spawnPointDropdown.options.Add(new Dropdown.OptionData(label));
                }
                spawnPointDropdown.value = 0;
            }
            else
            {
                spawnPointDropdown.options.Add(new Dropdown.OptionData("<no spawn points>"));
            }
            spawnPointDropdown.RefreshShownValue();
        }
    }

    // Input System callback
    private void OnPauseActionPerformed(InputAction.CallbackContext ctx)
    {
        // Toggle menu on performed (button pressed)
        // If the action uses "press and release", you might check ctx.phase if desired.
        if (pauseMenuRoot != null && pauseMenuRoot.activeSelf)
            HideMenu();
        else
            ShowMenu();
    }

    // PUBLIC UI CALLBACKS -------------------------------------------------
    public void OnContinue()
    {
        HideMenu();
    }

    public void OnReturnToMainMenu()
    {
        // Ensure game is running before switching scenes
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Load main menu scene (make sure scene name is valid/added to build)
        if (!string.IsNullOrEmpty(mainMenuSceneName))
            SceneManager.LoadScene(mainMenuSceneName);
        else
            Debug.LogWarning("PauseMenuController: mainMenuSceneName is empty.");
    }

    public void OnToggleSettings()
    {
        if (settingsPanel == null)
        {
            Debug.LogWarning("PauseMenuController: settingsPanel not assigned.");
            return;
        }
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    /// <summary>
    /// Spawns the selected tank prefab at the selected spawn point.
    /// </summary>
    public void OnSpawnSelectedTank()
    {
        int tankIndex = (tankDropdown != null) ? tankDropdown.value : 0;
        int spawnIndex = (spawnPointDropdown != null) ? spawnPointDropdown.value : 0;

        if (tankPrefabs == null || tankPrefabs.Length == 0)
        {
            Debug.LogWarning("PauseMenuController: No tank prefabs assigned.");
            return;
        }
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("PauseMenuController: No spawn points assigned.");
            return;
        }

        tankIndex = Mathf.Clamp(tankIndex, 0, tankPrefabs.Length - 1);
        spawnIndex = Mathf.Clamp(spawnIndex, 0, spawnPoints.Length - 1);

        var prefab = tankPrefabs[tankIndex];
        var spawn = spawnPoints[spawnIndex];

        if (prefab == null || spawn == null)
        {
            Debug.LogWarning("PauseMenuController: Selected prefab or spawn point is null.");
            return;
        }

        // Instantiate in scene
        var instance = Instantiate(prefab, spawn.position, spawn.rotation);
        instance.name = prefab.name + "_Spawned";

        if (hideMenuAfterSpawn)
            HideMenu();

        if (!allowMultipleSpawns)
        {
            // Remove prefab from list and refresh dropdown so it cannot be spawned again
            var newList = new List<GameObject>(tankPrefabs);
            newList.RemoveAt(tankIndex);
            tankPrefabs = newList.ToArray();
            PopulateDropdowns();
        }
    }

    // Menu visibility helpers ---------------------------------------------
    public void ShowMenu()
    {
        if (pauseMenuRoot != null)
            pauseMenuRoot.SetActive(true);

        // Pause game
        Time.timeScale = 0f;

        // Unlock cursor for menu use
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Optionally toggle action maps: disable gameplay, enable UI map
        ToggleActionMap(gameActionMapName, false);
        ToggleActionMap(pauseActionMap, true);
    }

    public void HideMenu()
    {
        if (pauseMenuRoot != null)
            pauseMenuRoot.SetActive(false);

        // Resume game
        Time.timeScale = 1f;

        // Optionally lock cursor again for gameplay
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Restore maps
        ToggleActionMap(pauseActionMap, false);
        ToggleActionMap(gameActionMapName, true);
    }

    private void ToggleActionMap(string mapName, bool enable)
    {
        if (string.IsNullOrEmpty(mapName) || inputActions == null) return;

        var map = inputActions.FindActionMap(mapName, false);
        if (map == null) return;

        if (enable)
            map.Enable();
        else
            map.Disable();
    }
}