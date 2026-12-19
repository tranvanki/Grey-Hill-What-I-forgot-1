using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public interface IDangerSource
{
    bool IsDangerActive { get; }
    Vector3 WorldPosition { get; }
    float AttackRange { get; }
    float WarningRange { get; }
}

/// <summary>
/// Manages combat feedback VFX across gameplay scenes:
/// - Red crimson edge vignette flickering every 0.5s when an active MonsterAI is within 2x its attack range.
/// - Camera screen shake and brief red hit flash ONLY when Mia actually gets attacked.
/// </summary>
public class CombatVFXManager : MonoBehaviour
{
    public static CombatVFXManager Instance { get; private set; }
    private static readonly List<IDangerSource> CustomDangerSources = new List<IDangerSource>();

    public static void RegisterDangerSource(IDangerSource source)
    {
        if (source != null && !CustomDangerSources.Contains(source))
        {
            CustomDangerSources.Add(source);
        }
    }

    public static void UnregisterDangerSource(IDangerSource source)
    {
        CustomDangerSources.Remove(source);
    }

    [Header("Danger Warning Vignette (2x Monster Attack Range)")]
    [Tooltip("Full pulse cycle duration in seconds when a dangerous monster is nearby.")]
    [SerializeField] private float warningFlickerInterval = 0.5f;
    [SerializeField] private float warningMinAlpha = 0.16f;
    [SerializeField] private float warningMaxAlphaFar = 0.56f;
    [SerializeField] private float warningMaxAlphaClose = 0.84f;
    [SerializeField] private float warningFadeOutSpeed = 3.5f;
    [SerializeField] private Color warningColor = new Color(0.58f, 0.02f, 0.04f, 1f);

    [Header("Attack Hit Flash (Only On Mia Damaged)")]
    [SerializeField] private float hitFlashPeakAlpha = 0.72f;
    [SerializeField] private float hitFlashDuration = 0.24f;
    [SerializeField] private Color hitFlashColor = new Color(0.78f, 0.03f, 0.05f, 1f);

    [Header("Attack Screen Shake (Only On Mia Damaged)")]
    [SerializeField] private float attackShakeDuration = 0.28f;
    [SerializeField] private float attackShakeMagnitude = 0.24f;
    [SerializeField] private float shakeFrequency = 38f;

    [Header("Overlay")]
    [SerializeField] private int canvasSortOrder = 50;

    private RawImage vignetteImage;
    private Texture2D vignetteTexture;

    private Transform cachedPlayer;
    private float warningTimer;
    private float currentWarningAlpha;

    private float hitFlashAlpha;
    private float hitFlashTimer;

    private float shakeTimer;
    private float shakeDuration;
    private float shakeMagnitude;
    private float shakeSeedX;
    private float shakeSeedY;
    private Vector3 currentShakeOffset;

    private Camera shakenCamera;
    private Vector3 savedCameraPosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (Instance != null) return;

        GameObject go = new GameObject("CombatVFXManager");
        go.AddComponent<CombatVFXManager>();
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

        BuildVignetteOverlay();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;

        RestoreShakenCamera();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (vignetteTexture != null)
        {
            Destroy(vignetteTexture);
            vignetteTexture = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        cachedPlayer = null;
        ResetAllEffects();
    }

    private void Update()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (UIManager.IsOutgameScene(sceneName))
        {
            ResetAllEffects();
            return;
        }

        UpdateDangerWarning();
        UpdateHitFlash();
        UpdateScreenShake();
        ApplyVignetteVisual();
    }

    /// <summary>
    /// Call ONLY when Mia is attacked / takes damage. Triggers screen shake and a sharp crimson hit flash.
    /// </summary>
    public void TriggerAttackHitEffect(float durationOverride = -1f, float magnitudeOverride = -1f)
    {
        shakeDuration = durationOverride > 0f ? durationOverride : attackShakeDuration;
        shakeMagnitude = magnitudeOverride > 0f ? magnitudeOverride : attackShakeMagnitude;
        shakeTimer = shakeDuration;
        shakeSeedX = Random.Range(0f, 100f);
        shakeSeedY = Random.Range(0f, 100f);

        hitFlashTimer = hitFlashDuration;
        hitFlashAlpha = hitFlashPeakAlpha;
    }

    private void UpdateDangerWarning()
    {
        Transform player = ResolvePlayerTransform();
        bool inDanger = false;
        float closestDangerFactor = 0f;

        if (player != null)
        {
            Vector2 playerPos = player.position;

            for (int i = 0; i < MonsterAI.ActiveMonsters.Count; i++)
            {
                MonsterAI monster = MonsterAI.ActiveMonsters[i];
                if (monster == null || !monster.IsDangerActive) continue;

                EvaluateDangerDistance(playerPos, monster.transform.position, monster.AttackRange, monster.WarningRange, ref inDanger, ref closestDangerFactor);
            }

            for (int i = CustomDangerSources.Count - 1; i >= 0; i--)
            {
                IDangerSource src = CustomDangerSources[i];
                if (src == null)
                {
                    CustomDangerSources.RemoveAt(i);
                    continue;
                }
                if (!src.IsDangerActive) continue;

                EvaluateDangerDistance(playerPos, src.WorldPosition, src.AttackRange, src.WarningRange, ref inDanger, ref closestDangerFactor);
            }
        }

        if (inDanger)
        {
            warningTimer += Time.deltaTime;
            float period = Mathf.Max(0.1f, warningFlickerInterval);
            float phase = (warningTimer % period) / period; // 0..1 every 0.5s
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);

            float peakAlpha = Mathf.Lerp(warningMaxAlphaFar, warningMaxAlphaClose, closestDangerFactor);
            float targetAlpha = Mathf.Lerp(warningMinAlpha, peakAlpha, pulse);
            currentWarningAlpha = Mathf.MoveTowards(currentWarningAlpha, targetAlpha, Time.deltaTime * 8f);
        }
        else
        {
            currentWarningAlpha = Mathf.MoveTowards(currentWarningAlpha, 0f, Time.deltaTime * warningFadeOutSpeed);
            if (currentWarningAlpha <= 0.001f)
            {
                currentWarningAlpha = 0f;
                warningTimer = 0f;
            }
        }
    }

    private static void EvaluateDangerDistance(
        Vector2 playerPos,
        Vector3 dangerPos,
        float attackRange,
        float warnRange,
        ref bool inDanger,
        ref float closestDangerFactor)
    {
        if (warnRange <= 0f) return;

        float dist = Vector2.Distance(playerPos, dangerPos);
        if (dist <= warnRange)
        {
            inDanger = true;
            float span = Mathf.Max(0.01f, warnRange - attackRange);
            float closeness = 1f - Mathf.Clamp01((dist - attackRange) / span);
            if (closeness > closestDangerFactor)
            {
                closestDangerFactor = closeness;
            }
        }
    }

    private void UpdateHitFlash()
    {
        if (hitFlashTimer > 0f)
        {
            hitFlashTimer = Mathf.Max(0f, hitFlashTimer - Time.deltaTime);
            float t = hitFlashDuration > 0f ? hitFlashTimer / hitFlashDuration : 0f;
            hitFlashAlpha = hitFlashPeakAlpha * t;
        }
        else
        {
            hitFlashAlpha = 0f;
        }
    }

    private void UpdateScreenShake()
    {
        if (Time.timeScale <= 0f)
        {
            currentShakeOffset = Vector3.zero;
            return;
        }

        if (shakeTimer > 0f)
        {
            shakeTimer = Mathf.Max(0f, shakeTimer - Time.deltaTime);
            float normalized = shakeDuration > 0f ? Mathf.Clamp01(shakeTimer / shakeDuration) : 0f;
            float strength = normalized * normalized * shakeMagnitude;

            float t = Time.unscaledTime * shakeFrequency;
            float offsetX = (Mathf.PerlinNoise(t, shakeSeedX) * 2f - 1f) * strength;
            float offsetY = (Mathf.PerlinNoise(shakeSeedY, t) * 2f - 1f) * strength;
            currentShakeOffset = new Vector3(offsetX, offsetY, 0f);
        }
        else
        {
            currentShakeOffset = Vector3.zero;
        }
    }

    private void ApplyVignetteVisual()
    {
        if (vignetteImage == null) return;

        float finalAlpha = Mathf.Max(currentWarningAlpha, hitFlashAlpha);
        if (finalAlpha <= 0.001f)
        {
            if (vignetteImage.enabled) vignetteImage.enabled = false;
            return;
        }

        if (!vignetteImage.enabled) vignetteImage.enabled = true;

        float flashBlend = hitFlashPeakAlpha > 0f ? Mathf.Clamp01(hitFlashAlpha / hitFlashPeakAlpha) : 0f;
        Color c = Color.Lerp(warningColor, hitFlashColor, flashBlend);
        c.a = Mathf.Clamp01(finalAlpha);
        vignetteImage.color = c;
    }

    private void ResetAllEffects()
    {
        warningTimer = 0f;
        currentWarningAlpha = 0f;
        hitFlashTimer = 0f;
        hitFlashAlpha = 0f;
        shakeTimer = 0f;
        currentShakeOffset = Vector3.zero;

        RestoreShakenCamera();

        if (vignetteImage != null)
        {
            vignetteImage.enabled = false;
        }
    }

    private Transform ResolvePlayerTransform()
    {
        if (cachedPlayer != null && cachedPlayer.gameObject.activeInHierarchy)
        {
            return cachedPlayer;
        }

        if (PlayerManager.Instance != null && PlayerManager.Instance.gameObject.activeInHierarchy)
        {
            cachedPlayer = PlayerManager.Instance.transform;
            return cachedPlayer;
        }

        GameObject playerGO = GameObject.FindGameObjectWithTag("Player");
        if (playerGO != null)
        {
            cachedPlayer = playerGO.transform;
        }

        return cachedPlayer;
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (currentShakeOffset.sqrMagnitude <= 0.000001f) return;
        if (cam == null || !cam.CompareTag("MainCamera")) return;

        savedCameraPosition = cam.transform.position;
        shakenCamera = cam;
        cam.transform.position = savedCameraPosition + currentShakeOffset;
    }

    private void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (shakenCamera != null && cam == shakenCamera)
        {
            RestoreShakenCamera();
        }
    }

    private void RestoreShakenCamera()
    {
        if (shakenCamera != null)
        {
            shakenCamera.transform.position = savedCameraPosition;
            shakenCamera = null;
        }
    }

    private void BuildVignetteOverlay()
    {
        GameObject canvasGO = new GameObject("CombatVFX_Canvas");
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortOrder;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject imgGO = new GameObject("DangerRedVignette");
        imgGO.transform.SetParent(canvasGO.transform, false);

        RectTransform rt = imgGO.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        vignetteTexture = CreateRadialVignetteTexture(128);

        vignetteImage = imgGO.AddComponent<RawImage>();
        vignetteImage.texture = vignetteTexture;
        vignetteImage.color = new Color(warningColor.r, warningColor.g, warningColor.b, 0f);
        vignetteImage.raycastTarget = false;
        vignetteImage.enabled = false;
    }

    private static Texture2D CreateRadialVignetteTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ProceduralDangerVignette",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color[] pixels = new Color[size * size];
        float invHalf = 2f / (size - 1);

        for (int y = 0; y < size; y++)
        {
            float ny = y * invHalf - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = x * invHalf - 1f;
                // Slightly wider horizontal clear corridor to match 16:9 hallways
                float dist = Mathf.Sqrt(nx * nx * 0.92f + ny * ny * 1.05f);
                float edge = Mathf.SmoothStep(0.28f, 1.32f, dist);
                float alpha = Mathf.Pow(edge, 1.35f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
