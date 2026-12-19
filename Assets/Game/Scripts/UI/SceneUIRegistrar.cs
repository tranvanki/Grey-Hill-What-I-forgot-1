using UnityEngine;
using UnityEngine.UI;


public class SceneUIRegistrar : MonoBehaviour
{
    [Header("Panels ")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject inventoryPanel;

    [Header("Health HUD")]
    [SerializeField] private GameObject healthBar;
    [SerializeField] private bool showHealthBar;

    [Header("Buttons ")]
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button inventoryButton;

    void Awake()
    {
        // Keep scene HUDs hidden until their scene configuration is registered.
        // if (sceneName ={'MainMenuScene'; 'CutsceneChap2', 'CutsceneChap3'}) healthBar.SetActive(false);
    }

    void Start()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.RegisterPanels(settingsPanel, inventoryPanel, healthBar,
                                              showHealthBar, settingsButton, inventoryButton);
        }
        else
            Debug.LogWarning("[SceneUIRegistrar] UIManager.Instance was not found.", this);
    }
}
