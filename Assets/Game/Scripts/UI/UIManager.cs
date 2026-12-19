using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    private static readonly string[] DefaultOutgameScenes =
    {
        "MainMenuScene",
        "LoadingScene",
        "SampleScene",
        "NightmarePuzzle",
        "ElectricPuzzle2"
    };

    [Header("Panels")]
    public GameObject settingsPanel;
    public GameObject inventoryPanel;

    [Header("Health HUD")]
    public GameObject healthBar;

    [Header("HUD Buttons")]
    public Button settingButton;
    public Button inventoryButton;

    [Header("Scene Visibility")]
    [SerializeField] private string[] outgameScenes =
    {
        "MainMenuScene",
        "LoadingScene",
        "SampleScene",
        "NightmarePuzzle",
        "ElectricPuzzle2"
    };

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;// 1. only one instance of UIManager  exists
            GameObject root = transform.root.gameObject;
            DontDestroyOnLoad(root);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(transform.root.gameObject);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    void Start()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (inventoryPanel != null) inventoryPanel.SetActive(false);

        if (settingButton != null) settingButton.onClick.AddListener(OpenSettings);
        if (inventoryButton != null) inventoryButton.onClick.AddListener(OpenInventory);

        ApplySceneHUDVisibility(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (inventoryPanel != null) inventoryPanel.SetActive(false);
        Time.timeScale = 1f;

        ApplySceneHUDVisibility(scene.name);
    }

    public static bool IsOutgameScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;

        if (sceneName.IndexOf("Cutscene", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        string[] scenes = Instance != null && Instance.outgameScenes != null && Instance.outgameScenes.Length > 0
            ? Instance.outgameScenes
            : DefaultOutgameScenes;

        foreach (string s in scenes)
        {
            if (string.Equals(sceneName, s, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private void ApplySceneHUDVisibility(string sceneName, bool? showHealthBarOverride = null)
    {
        if (healthBar == null)
        {
            Transform found = transform.root.Find("Ui/HealthHUD");
            if (found != null) healthBar = found.gameObject;
        }

        bool isOutgame = IsOutgameScene(sceneName);
        bool showHP = !isOutgame && (showHealthBarOverride ?? true);

        if (healthBar != null) healthBar.SetActive(showHP);
        if (inventoryButton != null) inventoryButton.gameObject.SetActive(!isOutgame);
        if (isOutgame && inventoryPanel != null) inventoryPanel.SetActive(false);
    }


    public void RegisterPanels(GameObject settings, GameObject inventory, GameObject hpBar,
                               bool showHealthBar,
                               Button settingsBtn = null, Button inventoryBtn = null)
    {
        settingsPanel = settings;
        inventoryPanel = inventory;
        if (hpBar != null) healthBar = hpBar;

        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (inventoryPanel != null) inventoryPanel.SetActive(false);

        if (settingsBtn != null)
        {
            settingButton = settingsBtn;
            settingButton.onClick.RemoveAllListeners();
            settingButton.onClick.AddListener(OpenSettings);
        }

        if (inventoryBtn != null)
        {
            inventoryButton = inventoryBtn;
            inventoryButton.onClick.RemoveAllListeners();
            inventoryButton.onClick.AddListener(OpenInventory);
        }

        ApplySceneHUDVisibility(SceneManager.GetActiveScene().name, showHealthBar);
    }


    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (settingsPanel == null || inventoryPanel == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            if (settingsPanel.activeSelf) CloseSettings();
            else OpenSettings();
        }

        if (kb[Key.I].wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
        {
            if (IsOutgameScene(SceneManager.GetActiveScene().name)) return;
            if (InventoryManager.Instance != null && !InventoryManager.Instance.IsInventoryEnabled())
                return; //
            if (inventoryPanel.activeSelf) CloseInventory();
            else OpenInventory();
        }
    }

    // ── Settings ─────────────────────────────────────────────────────────────
    public void OpenSettings()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXManager.SFXType.OpenPanel);
        settingsPanel.SetActive(true);
        inventoryPanel.SetActive(false);
        Time.timeScale = 0f; // 3. Stop when settings is open
    }

    public void CloseSettings()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXManager.SFXType.ClickX);
        settingsPanel.SetActive(false);
        Time.timeScale = 1f; // Resume game when settings is closed
        
    }
    
    public void OnQuitButton()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXManager.SFXType.ClickButton);
        Time.timeScale = 1f;
        Destroy(transform.root.gameObject); 
        SceneManager.LoadScene("MainMenuScene");
    }

    // ── Inventory ─────────────────────────────────────────────────────────────
    public void OpenInventory()
    {
        if (IsOutgameScene(SceneManager.GetActiveScene().name))
            return;
        if (InventoryManager.Instance != null && !InventoryManager.Instance.IsInventoryEnabled())
            return;
        if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXManager.SFXType.OpenPanel);
        inventoryPanel.SetActive(true);
        settingsPanel.SetActive(false);
        Time.timeScale = 0f; // Stop game when inventory is open
       
    }

    public void CloseInventory()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXManager.SFXType.ClickX);
        inventoryPanel.SetActive(false);
        Time.timeScale = 1f; // Continue when close inventory
        
    }
    
}
