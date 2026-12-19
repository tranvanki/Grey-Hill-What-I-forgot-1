using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Unified Old Hotel Top-Right 3-Segment Health HUD (identical to Floor 3's HP bar).
/// Automatically synchronizes across all gameplay scenes:
/// HospitalScene, NightmareScene, Entrance, Court_Yard, Reception, Corrider_Left, Room1, Room2, Floor3, Floor4.
/// Automatically hides in outgame, puzzle, and cutscene scenes (via UIManager.IsOutgameScene).
/// </summary>
public class HotelHealthHUD : MonoBehaviour
{
    public static HotelHealthHUD Instance { get; private set; }

    private static readonly Color ColHotelBg = new Color(0.090f, 0.086f, 0.098f, 0.95f);      // #171619
    private static readonly Color ColHotelBorder = new Color(0.478f, 0.431f, 0.392f, 1.0f);   // #7A6E64
    private static readonly Color ColCrimson = new Color(0.659f, 0.180f, 0.196f, 1.0f);       // #A82E32
    private static readonly Color ColCrimsonHi = new Color(0.81f, 0.18f, 0.20f, 1.0f);
    private static readonly Color ColEmptySeg = new Color(0.16f, 0.15f, 0.16f, 0.90f);
    private static readonly Color ColSegOutline = new Color(0.05f, 0.05f, 0.06f, 1.0f);

    private static readonly Vector2 BaseAnchoredPos = new Vector2(-24f, -20f);
    private static readonly Vector2 PanelSize = new Vector2(280f, 72f);

    private Canvas rootCanvas;
    private RectTransform hudRoot;
    private TMP_FontAsset pixelFont;
    private TMP_Text hpValueText;
    private readonly Image[] hpSegments = new Image[3];

    private PlayerHealth boundHealth;
    private int currentHP = 3;
    private int maxHP = 3;
    private bool forceHidden;

    // Subtle hit shake (+/- 6px over 0.22s)
    private float shakeTimer;
    private const float ShakeDuration = 0.22f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("HotelHealthHUD");
        go.AddComponent<HotelHealthHUD>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        pixelFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/VCR_OSD_MONO");
        BuildUI();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnbindPlayerHealth();
    }

    private void Start()
    {
        RefreshForScene(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        forceHidden = false;
        RefreshForScene(scene.name);
    }

    /// <summary>
    /// Allows modal sequences (e.g. Floor 4 Memory Review / Final Choice) to temporarily hide the HP bar.
    /// </summary>
    public void SetForceHidden(bool hidden)
    {
        forceHidden = hidden;
        UpdateVisibility(SceneManager.GetActiveScene().name);
    }

    public void SetHealth(int hp, int max)
    {
        int clampedMax = Mathf.Max(1, max);
        int clampedHp = Mathf.Clamp(hp, 0, clampedMax);

        if (clampedHp < currentHP)
        {
            shakeTimer = ShakeDuration;
        }

        currentHP = clampedHp;
        maxHP = clampedMax;
        ApplyVisuals();
    }

    private void RefreshForScene(string sceneName)
    {
        UnbindPlayerHealth();
        UpdateVisibility(sceneName);

        if (UIManager.IsOutgameScene(sceneName)) return;

        // Suppress any legacy UIManager healthBar object if present
        if (UIManager.Instance != null && UIManager.Instance.healthBar != null &&
            UIManager.Instance.healthBar != hudRoot.gameObject)
        {
            UIManager.Instance.healthBar.SetActive(false);
        }

        BindOrEnsurePlayerHealth();
    }

    private void UpdateVisibility(string sceneName)
    {
        if (hudRoot == null) return;
        bool show = !forceHidden && !UIManager.IsOutgameScene(sceneName);
        hudRoot.gameObject.SetActive(show);
    }

    private void BindOrEnsurePlayerHealth()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null)
        {
            GameObject playerGO = ResolvePlayerGameObject();
            if (playerGO != null)
            {
                ph = playerGO.GetComponent<PlayerHealth>();
                if (ph == null)
                {
                    ph = playerGO.AddComponent<PlayerHealth>();
                }
            }
        }

        if (ph != null)
        {
            // Normalize legacy default 100 HP to the unified 3-segment HP system
            if (ph.MaxHP != 3)
            {
                int startHp = 3;
                if (GameState.TryGet(out GameState state) && state.PlayerHP > 0 && state.PlayerHP <= 3)
                {
                    startHp = state.PlayerHP;
                }
                ph.ConfigureHealth(3, startHp);
            }

            boundHealth = ph;
            boundHealth.OnHealthChanged -= OnBoundHealthChanged;
            boundHealth.OnHealthChanged += OnBoundHealthChanged;
            currentHP = boundHealth.CurrentHP;
            maxHP = boundHealth.MaxHP;
            ApplyVisuals();
        }
        else
        {
            int fallbackHp = 3;
            if (GameState.TryGet(out GameState state) && state.PlayerHP > 0 && state.PlayerHP <= 3)
            {
                fallbackHp = state.PlayerHP;
            }
            currentHP = fallbackHp;
            maxHP = 3;
            ApplyVisuals();
        }
    }

    private void UnbindPlayerHealth()
    {
        if (boundHealth != null)
        {
            boundHealth.OnHealthChanged -= OnBoundHealthChanged;
            boundHealth = null;
        }
    }

    private void OnBoundHealthChanged(int hp, int max)
    {
        SetHealth(hp, max);
    }

    private static GameObject ResolvePlayerGameObject()
    {
        if (PlayerManager.Instance != null && PlayerManager.Instance.gameObject.activeInHierarchy)
        {
            return PlayerManager.Instance.gameObject;
        }

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null) return tagged;

        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        return pm != null ? pm.gameObject : null;
    }

    private void Update()
    {
        if (hudRoot == null || !hudRoot.gameObject.activeSelf) return;

        // Re-bind if player spawned slightly after scene load (e.g. Floor3/Floor4 runtime spawn)
        if (boundHealth == null)
        {
            PlayerHealth ph = PlayerHealth.Instance;
            if (ph != null)
            {
                BindOrEnsurePlayerHealth();
            }
        }

        // Low-HP warning pulse (identical to Floor 3)
        if (currentHP == 1 && hpSegments[0] != null)
        {
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
            hpSegments[0].color = Color.Lerp(ColCrimson, ColCrimsonHi, s);
        }

        // Subtle shake on damage
        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float decay = Mathf.Clamp01(shakeTimer / ShakeDuration);
            float ox = Mathf.Sin(Time.unscaledTime * 75f) * 6f * decay;
            float oy = Mathf.Cos(Time.unscaledTime * 62f) * 3f * decay;
            hudRoot.anchoredPosition = BaseAnchoredPos + new Vector2(ox, oy);
            if (shakeTimer <= 0f)
            {
                hudRoot.anchoredPosition = BaseAnchoredPos;
            }
        }
    }

    private void ApplyVisuals()
    {
        if (hpValueText != null)
        {
            hpValueText.text = $"{currentHP} / {maxHP}";
        }

        int filledSegments = maxHP == 3
            ? Mathf.Clamp(currentHP, 0, 3)
            : Mathf.CeilToInt((currentHP / (float)Mathf.Max(1, maxHP)) * 3f);

        for (int i = 0; i < 3; i++)
        {
            if (hpSegments[i] == null) continue;
            hpSegments[i].color = i < filledSegments ? ColCrimson : ColEmptySeg;
        }
    }

    private void BuildUI()
    {
        GameObject canvasGO = new GameObject("HotelHealthHUD_Canvas");
        canvasGO.transform.SetParent(transform, false);

        rootCanvas = canvasGO.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = -5; // Below UIManager (0) so Setting & Inventory panels render cleanly on top

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Top-Right Old Hotel box matching Floor3HUDAndUI.BuildTopRightHealthBar()
        GameObject rootGO = new GameObject("HealthHUD");
        rootGO.transform.SetParent(canvasGO.transform, false);
        Image bg = rootGO.AddComponent<Image>();
        bg.color = ColHotelBg;
        bg.raycastTarget = false;

        Outline border = rootGO.AddComponent<Outline>();
        border.effectColor = ColHotelBorder;
        border.effectDistance = new Vector2(2f, -2f);

        hudRoot = bg.rectTransform;
        hudRoot.anchorMin = new Vector2(1f, 1f);
        hudRoot.anchorMax = new Vector2(1f, 1f);
        hudRoot.pivot = new Vector2(1f, 1f);
        hudRoot.anchoredPosition = BaseAnchoredPos;
        hudRoot.sizeDelta = PanelSize;

        TMP_Text label = CreateText("LabelHP", hudRoot, "HP", 18, TextAlignmentOptions.Left);
        label.rectTransform.anchorMin = new Vector2(0f, 1f);
        label.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        label.rectTransform.pivot = new Vector2(0f, 1f);
        label.rectTransform.anchoredPosition = new Vector2(14f, -7f);
        label.rectTransform.sizeDelta = new Vector2(100f, 24f);

        hpValueText = CreateText("ValueHP", hudRoot, "3 / 3", 18, TextAlignmentOptions.Right);
        hpValueText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        hpValueText.rectTransform.anchorMax = new Vector2(1f, 1f);
        hpValueText.rectTransform.pivot = new Vector2(1f, 1f);
        hpValueText.rectTransform.anchoredPosition = new Vector2(-14f, -7f);
        hpValueText.rectTransform.sizeDelta = new Vector2(100f, 24f);

        for (int i = 0; i < 3; i++)
        {
            GameObject segObj = new GameObject($"HP_Seg_{i}");
            segObj.transform.SetParent(hudRoot, false);
            Image seg = segObj.AddComponent<Image>();
            seg.color = ColCrimson;
            seg.raycastTarget = false;

            Outline ol = segObj.AddComponent<Outline>();
            ol.effectColor = ColSegOutline;
            ol.effectDistance = new Vector2(1.5f, -1.5f);

            RectTransform rt = seg.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f + i * 86f, 10f);
            rt.sizeDelta = new Vector2(78f, 24f);

            hpSegments[i] = seg;
        }
    }

    private TMP_Text CreateText(string name, Transform parent, string text, int size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        if (pixelFont != null) tmp.font = pixelFont;
        return tmp;
    }
}
