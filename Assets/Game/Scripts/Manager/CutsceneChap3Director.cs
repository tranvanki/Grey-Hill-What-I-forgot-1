using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Drives the complete real in-game Cinemachine Chapter 3 Cutscene:
/// - Real in-game AdultMia + CinemachineCamera tracking along the hotel hallway.
/// - Smoothly blends AdultMia IdleRight -> WalkRight -> RunRight -> WalkRight -> IdleRight.
/// - Weaves all 3 story memory images in exact sequence:
///     1. Mia holding photo of the bespectacled man (CutsceneImage1)
///     2. Sepia Piano memory (CutsceneImage2)
///     3. Child Mia's hands playing the piano keyboard (Imagecutscen4)
///   alongside world-space corridor memory glows, self-dialogue subtitles in the old hotel UI
///   (dialoguebox.png + NormalButton.png + VCR_OSD_MONO pixel font), and smooth fade to Floor3.
/// </summary>
public class CutsceneChap3Director : MonoBehaviour
{
    [Header("Scene Actors & Camera")]
    public Transform miaTransform;
    public UnityEngine.Animator miaAnimator;
    public CinemachineCamera cinemachineCamera;
    public Light2D globalLight2D;
    public AudioSource bgmSource;

    [Header("Cutscene Memory Images (Exact Sequence)")]
    [Tooltip("1. Mia holding the photo of the bespectacled man (CutsceneImage1.png)")]
    public Sprite memoryHoldPhotoSprite;
    [Tooltip("2. Piano memory flashback (CutsceneImage2.png)")]
    public Sprite memoryPianoSprite;
    [Tooltip("3. Child Mia's hands playing the piano keyboard (Imagecutscen4.png)")]
    public Sprite memoryChildPianoHandsSprite;

    [Header("World Echo & Old Hotel UI Style")]
    public Sprite memoryEcho1Sprite;
    public Sprite memoryEcho2Sprite;
    public Material unlitSpriteMaterial;
    public Sprite dialogueBoxSprite;
    public Sprite normalButtonSprite;
    public TMP_FontAsset pixelFont;

    [Header("Legacy Demo UI Objects To Hide")]
    public GameObject[] legacyDemoObjects;

    [Header("Path & Flow")]
    public Vector2 startPosition = new Vector2(2.575f, -1.158f);
    public Vector2 endPosition = new Vector2(13.85f, -0.75f);
    public string nextSceneName = "Floor3";

    private PlayerMovement miaMovement;
    private FlashlightController miaFlashlight;
    private Rigidbody2D miaRb;

    private TMP_Text speakerText;
    private TMP_Text subtitleText;
    private GameObject subtitleBox;
    private Image fadeImage;
    private GameObject skipButtonRoot;

    // Framed Memory Flashback overlay (shows the 3 memory images cleanly over the live Cinemachine scene)
    private CanvasGroup memoryCardGroup;
    private Image memoryCardImage;
    private RectTransform memoryCardRect;

    private bool isTransitioning;

    private GameObject echo1GO;
    private SpriteRenderer echo1SR;
    private Light2D echo1Light;

    private GameObject echo2GO;
    private SpriteRenderer echo2SR;
    private Light2D echo2Light;

    private void Start()
    {
        HideLegacyDemoUI();
        ResolveActors();
        BuildCinematicUI();
        BuildWorldMemoryEchoes();
        StartCoroutine(RunCutsceneSequence());
    }

    private void OnDestroy()
    {
        if (miaMovement != null) miaMovement.movementLocked = false;
    }

    private void HideLegacyDemoUI()
    {
        if (legacyDemoObjects == null) return;
        foreach (GameObject go in legacyDemoObjects)
        {
            if (go != null) go.SetActive(false);
        }
    }

    private void ResolveActors()
    {
        if (PlayerManager.Instance != null && PlayerManager.Instance.gameObject.scene.name == "DontDestroyOnLoad")
        {
            PlayerManager.Instance.gameObject.SetActive(false);
        }

        if (miaTransform == null)
        {
            GameObject found = GameObject.Find("AdultMia");
            if (found != null) miaTransform = found.transform;
        }

        if (miaTransform != null)
        {
            miaTransform.position = new Vector3(startPosition.x, startPosition.y, 0f);
            if (miaAnimator == null) miaAnimator = miaTransform.GetComponent<UnityEngine.Animator>();
            miaMovement = miaTransform.GetComponent<PlayerMovement>();
            if (miaMovement != null) miaMovement.movementLocked = true;

            miaRb = miaTransform.GetComponent<Rigidbody2D>();
            if (miaRb != null)
            {
                miaRb.linearVelocity = Vector2.zero;
                miaRb.bodyType = RigidbodyType2D.Kinematic;
            }

            miaFlashlight = miaTransform.GetComponentInChildren<FlashlightController>(true);
            if (miaFlashlight != null) miaFlashlight.ForceSetFlashlight(false);
        }

        if (cinemachineCamera == null)
        {
            cinemachineCamera = FindAnyObjectByType<CinemachineCamera>();
        }

        if (cinemachineCamera != null && miaTransform != null)
        {
            cinemachineCamera.Follow = miaTransform;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = 3.35f;
            cinemachineCamera.Lens = lens;
        }

        if (bgmSource != null && !bgmSource.isPlaying)
        {
            bgmSource.Play();
        }
    }

    private void SetMiaAnim(float speedValue)
    {
        if (miaAnimator == null) return;
        miaAnimator.SetFloat("MoveX", 1f);
        miaAnimator.SetFloat("MoveY", 0f);
        miaAnimator.SetFloat("speed", speedValue);
    }

    private void SetCameraOrtho(float size)
    {
        if (cinemachineCamera == null) return;
        var lens = cinemachineCamera.Lens;
        lens.OrthographicSize = size;
        cinemachineCamera.Lens = lens;
    }

    private IEnumerator RunCutsceneSequence()
    {
        SetMiaAnim(0f);
        if (globalLight2D != null) globalLight2D.intensity = 0.65f;

        yield return FadeScreen(1f, 0f, 0.8f);
        StartCoroutine(ShowSkipButtonAfterDelay(1.5f));

        // ── BEAT 1: Intro Idle + Memory 1 (Mia holding photo of bespectacled man) ──
        SetSubtitle("Mia", "So the murderer could be a man wearing glasses... perhaps that missing neighbor?");
        yield return new WaitForSeconds(2.6f);

        // Show Memory 1: Mia holding the photograph (CutsceneImage1.png)
        if (memoryHoldPhotoSprite != null)
        {
            SetSubtitle("Mia", "Something isn't right... I don't have any other leads, yet I'm sure he's connected to that night.");
            yield return ShowFramedMemoryRoutine(memoryHoldPhotoSprite, 3.6f, 0.96f);
        }
        else
        {
            SetSubtitle("Mia", "Something isn't right... I don't have any other leads, yet it feels like I'm forgetting the truth.");
            yield return new WaitForSeconds(2.6f);
        }

        // ── BEAT 2: Smooth Idle -> Walk -> Right Run + Piano & Child Piano Hands Memories ──
        float runDuration = 12.2f;
        float elapsed = 0f;
        Vector3 startPos3 = new Vector3(startPosition.x, startPosition.y, 0f);
        Vector3 endPos3 = new Vector3(endPosition.x, endPosition.y, 0f);
        float totalDist = Vector3.Distance(startPos3, endPos3);
        float traveled = 0f;

        bool shownPianoMemory = false;
        bool shownChildHandsMemory = false;
        bool shownAfterMemoryLine = false;

        const float accelTime = 1.15f;
        const float decelTime = 1.15f;
        float cruiseTime = Mathf.Max(0.1f, runDuration - accelTime - decelTime);
        float effectiveTime = cruiseTime + 0.5f * accelTime + 0.5f * decelTime;
        float peakWorldSpeed = totalDist / effectiveTime;

        while (elapsed < runDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;

            float speedRatio;
            if (elapsed < accelTime)
            {
                speedRatio = Mathf.SmoothStep(0f, 1f, elapsed / accelTime);
            }
            else if (elapsed > runDuration - decelTime)
            {
                float rem = Mathf.Clamp01((runDuration - elapsed) / decelTime);
                speedRatio = Mathf.SmoothStep(0f, 1f, rem);
            }
            else
            {
                speedRatio = 1f;
            }

            SetMiaAnim(speedRatio * 6.0f);

            traveled = Mathf.Min(totalDist, traveled + peakWorldSpeed * speedRatio * dt);
            float pathT = totalDist > 0.001f ? traveled / totalDist : 1f;
            if (miaTransform != null)
            {
                miaTransform.position = Vector3.Lerp(startPos3, endPos3, pathT);
            }

            float targetOrtho = elapsed < accelTime
                ? Mathf.Lerp(3.35f, 4.45f, speedRatio)
                : (elapsed > runDuration - decelTime ? Mathf.Lerp(3.55f, 4.45f, speedRatio) : 4.45f);
            SetCameraOrtho(targetOrtho);

            // World-space glowing echoes along the real corridor
            UpdateEchoVisual(echo1GO, echo1SR, echo1Light, elapsed, 1.4f, 6.2f, 1.35f);
            UpdateEchoVisual(echo2GO, echo2SR, echo2Light, elapsed, 6.0f, 10.6f, 1.45f);

            // Memory 2 while running: Piano memory image (CutsceneImage2.png, 1.8s -> 5.4s)
            if (elapsed >= 1.8f && elapsed <= 5.4f)
            {
                if (!shownPianoMemory)
                {
                    shownPianoMemory = true;
                    SetSubtitle("Mia", "Wait... that sound in my head... an old piano?");
                }
                UpdateRunningMemoryOverlay(memoryPianoSprite, elapsed, 1.8f, 5.4f, 0.88f);
            }
            // Memory 3 while running: Child Mia playing piano / hands on keys (Imagecutscen4.png, 5.6s -> 9.8s)
            else if (elapsed >= 5.6f && elapsed <= 9.8f)
            {
                if (!shownChildHandsMemory)
                {
                    shownChildHandsMemory = true;
                    SetSubtitle("Mia", "Is that my memory? Playing the piano... my small hands on the keys—that was me!");
                }
                UpdateRunningMemoryOverlay(memoryChildPianoHandsSprite, elapsed, 5.6f, 9.8f, 0.90f);
            }
            else
            {
                HideMemoryOverlayImmediate();
            }

            // Corridor light flicker during memory flashbacks
            if (globalLight2D != null && elapsed >= 1.8f && elapsed <= 9.8f)
            {
                globalLight2D.intensity = 0.44f + 0.16f * Mathf.PerlinNoise(Time.time * 12f, 1.3f);
            }

            if (!shownAfterMemoryLine && elapsed >= 10.1f)
            {
                shownAfterMemoryLine = true;
                SetSubtitle("Mia", "So mysterious... so confusing. I have to keep going with my investigation.");
            }

            yield return null;
        }

        // ── BEAT 3: Smooth stop at stairwell door & transition into Floor 3 ──
        HideMemoryOverlayImmediate();
        SetMiaAnim(0f);
        if (echo1GO != null) echo1GO.SetActive(false);
        if (echo2GO != null) echo2GO.SetActive(false);
        if (globalLight2D != null) globalLight2D.intensity = 0.36f;

        SetSubtitle("Mia", "Floor 3 is just beyond this door... I need to remember everything.");
        yield return new WaitForSeconds(2.5f);

        CompleteCutscene();
    }

    private IEnumerator ShowFramedMemoryRoutine(Sprite sprite, float duration, float peakAlpha)
    {
        if (memoryCardGroup == null || memoryCardImage == null) yield break;

        memoryCardImage.sprite = sprite;
        memoryCardGroup.gameObject.SetActive(true);
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float norm = Mathf.Clamp01(t / duration);
            float fadeIn = Mathf.Clamp01(norm / 0.16f);
            float fadeOut = Mathf.Clamp01((1f - norm) / 0.18f);
            memoryCardGroup.alpha = Mathf.Min(fadeIn, fadeOut) * peakAlpha;

            // Gentle Ken Burns push-in
            float s = Mathf.Lerp(1.0f, 1.06f, norm);
            if (memoryCardRect != null) memoryCardRect.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        HideMemoryOverlayImmediate();
    }

    private void UpdateRunningMemoryOverlay(Sprite sprite, float t, float startT, float endT, float peakAlpha)
    {
        if (sprite == null || memoryCardGroup == null || memoryCardImage == null) return;

        if (!memoryCardGroup.gameObject.activeSelf) memoryCardGroup.gameObject.SetActive(true);
        if (memoryCardImage.sprite != sprite) memoryCardImage.sprite = sprite;

        float norm = Mathf.Clamp01((t - startT) / Mathf.Max(0.01f, endT - startT));
        float fadeIn = Mathf.Clamp01(norm / 0.16f);
        float fadeOut = Mathf.Clamp01((1f - norm) / 0.18f);
        memoryCardGroup.alpha = Mathf.Min(fadeIn, fadeOut) * peakAlpha;

        float s = Mathf.Lerp(1.0f, 1.07f, norm);
        if (memoryCardRect != null) memoryCardRect.localScale = new Vector3(s, s, 1f);
    }

    private void HideMemoryOverlayImmediate()
    {
        if (memoryCardGroup == null) return;
        memoryCardGroup.alpha = 0f;
        if (memoryCardGroup.gameObject.activeSelf) memoryCardGroup.gameObject.SetActive(false);
    }

    private void UpdateEchoVisual(GameObject go, SpriteRenderer sr, Light2D light, float t, float startT, float endT, float peakLight)
    {
        if (go == null) return;
        if (t < startT || t > endT)
        {
            if (go.activeSelf) go.SetActive(false);
            return;
        }

        if (!go.activeSelf) go.SetActive(true);
        float norm = (t - startT) / Mathf.Max(0.01f, endT - startT);
        float fade = Mathf.Sin(norm * Mathf.PI);
        float flicker = 0.85f + 0.15f * Mathf.Sin(t * 18f);
        float alpha = Mathf.Clamp01(fade * flicker * 0.78f);

        if (sr != null)
        {
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }

        if (light != null)
        {
            light.intensity = peakLight * fade * flicker;
        }

        Vector3 p = go.transform.localPosition;
        p.y += Mathf.Sin(t * 2.8f) * Time.deltaTime * 0.12f;
        go.transform.localPosition = p;
    }

    private void BuildWorldMemoryEchoes()
    {
        Material unlit = unlitSpriteMaterial != null
            ? unlitSpriteMaterial
            : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default"));

        CreateMemoryEcho(
            "MemoryEcho_Piano",
            new Vector3(7.4f, -0.05f, 0f),
            memoryEcho1Sprite != null ? memoryEcho1Sprite : BuildProceduralPianoMemorySprite(),
            new Color(0.98f, 0.88f, 0.68f, 0f),
            new Color(0.95f, 0.78f, 0.45f, 1f),
            unlit,
            1.35f,
            out echo1GO, out echo1SR, out echo1Light);

        CreateMemoryEcho(
            "MemoryEcho_Family",
            new Vector3(11.6f, 0.05f, 0f),
            memoryEcho2Sprite != null ? memoryEcho2Sprite : BuildProceduralFamilyMemorySprite(),
            new Color(0.76f, 0.92f, 1f, 0f),
            new Color(0.65f, 0.85f, 1f, 1f),
            unlit,
            1.55f,
            out echo2GO, out echo2SR, out echo2Light);
    }

    private static void CreateMemoryEcho(
        string name,
        Vector3 pos,
        Sprite sprite,
        Color tint,
        Color lightColor,
        Material unlitMat,
        float scale,
        out GameObject go,
        out SpriteRenderer sr,
        out Light2D light)
    {
        go = new GameObject(name);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;

        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = tint;
        sr.sharedMaterial = unlitMat;
        sr.sortingLayerName = "Characters";
        sr.sortingOrder = 10;

        light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = lightColor;
        light.intensity = 0f;
        light.pointLightInnerRadius = 0.4f;
        light.pointLightOuterRadius = 3.2f;
        light.falloffIntensity = 0.6f;

        go.SetActive(false);
    }

    private void BuildCinematicUI()
    {
        GameObject cgo = new GameObject("CutsceneChap3_CinematicUI");
        cgo.transform.SetParent(transform, false);

        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;

        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        cgo.AddComponent<GraphicRaycaster>();

        // Framed Memory Flashback panel (centered in upper-middle viewport so live Cinemachine hallway & bottom dialogue stay readable)
        GameObject memFrameGO = new GameObject("MemoryFlashbackFrame");
        memFrameGO.transform.SetParent(cgo.transform, false);
        memoryCardGroup = memFrameGO.AddComponent<CanvasGroup>();
        memoryCardGroup.alpha = 0f;
        memoryCardGroup.blocksRaycasts = false;

        Image frameBg = memFrameGO.AddComponent<Image>();
        frameBg.color = new Color(0.06f, 0.05f, 0.05f, 0.92f);
        frameBg.raycastTarget = false;
        Outline frameOl = memFrameGO.AddComponent<Outline>();
        frameOl.effectColor = new Color(0.45f, 0.40f, 0.36f, 0.9f);
        frameOl.effectDistance = new Vector2(3f, -3f);

        RectTransform mfrt = frameBg.rectTransform;
        mfrt.anchorMin = new Vector2(0.5f, 0.56f);
        mfrt.anchorMax = new Vector2(0.5f, 0.56f);
        mfrt.pivot = new Vector2(0.5f, 0.5f);
        mfrt.sizeDelta = new Vector2(680f, 430f);

        // Mask child for clean Ken Burns scale inside frame
        GameObject maskGO = new GameObject("ImageMask");
        maskGO.transform.SetParent(memFrameGO.transform, false);
        Image maskImg = maskGO.AddComponent<Image>();
        maskImg.color = Color.white;
        maskImg.raycastTarget = false;
        Mask mask = maskGO.AddComponent<Mask>();
        mask.showMaskGraphic = false;
        RectTransform mkrt = maskImg.rectTransform;
        mkrt.anchorMin = Vector2.zero;
        mkrt.anchorMax = Vector2.one;
        mkrt.offsetMin = new Vector2(12f, 12f);
        mkrt.offsetMax = new Vector2(-12f, -12f);

        GameObject memImgGO = new GameObject("MemoryImage");
        memImgGO.transform.SetParent(maskGO.transform, false);
        memoryCardImage = memImgGO.AddComponent<Image>();
        memoryCardImage.preserveAspect = true;
        memoryCardImage.raycastTarget = false;
        memoryCardRect = memoryCardImage.rectTransform;
        memoryCardRect.anchorMin = Vector2.zero;
        memoryCardRect.anchorMax = Vector2.one;
        memoryCardRect.offsetMin = Vector2.zero;
        memoryCardRect.offsetMax = Vector2.zero;

        memFrameGO.SetActive(false);

        // Old Hotel Dialogue Box (exact same dialoguebox.png + 1080x190 + VCR_OSD_MONO pixel font)
        GameObject subGO = new GameObject("SubtitleBox");
        subGO.transform.SetParent(cgo.transform, false);
        Image subBg = subGO.AddComponent<Image>();
        if (dialogueBoxSprite != null)
        {
            subBg.sprite = dialogueBoxSprite;
            subBg.color = Color.white;
        }
        else
        {
            subBg.color = new Color(0.09f, 0.086f, 0.098f, 0.94f);
        }
        subBg.raycastTarget = false;

        RectTransform srt = subBg.rectTransform;
        srt.anchorMin = new Vector2(0.5f, 0f);
        srt.anchorMax = new Vector2(0.5f, 0f);
        srt.pivot = new Vector2(0.5f, 0f);
        srt.anchoredPosition = new Vector2(0f, 28f);
        srt.sizeDelta = new Vector2(1080f, 190f);

        speakerText = CreateTMP("NameText", subGO.transform, "Mia", 28, TextAlignmentOptions.Left, Color.white, FontStyles.Bold);
        speakerText.rectTransform.anchorMin = new Vector2(0f, 1f);
        speakerText.rectTransform.anchorMax = new Vector2(0f, 1f);
        speakerText.rectTransform.pivot = new Vector2(0f, 1f);
        speakerText.rectTransform.anchoredPosition = new Vector2(36f, -16f);
        speakerText.rectTransform.sizeDelta = new Vector2(360f, 38f);

        subtitleText = CreateTMP("SubtitleText", subGO.transform, "", 24, TextAlignmentOptions.MidlineLeft, Color.white, FontStyles.Normal);
        subtitleText.textWrappingMode = TextWrappingModes.Normal;
        subtitleText.rectTransform.anchorMin = Vector2.zero;
        subtitleText.rectTransform.anchorMax = Vector2.one;
        subtitleText.rectTransform.offsetMin = new Vector2(36f, 22f);
        subtitleText.rectTransform.offsetMax = new Vector2(-36f, -58f);

        subtitleBox = subGO;
        subtitleBox.SetActive(false);

        // Standardized Top-Right Skip button (190 x 52, NormalButton.png + VCR_OSD_MONO)
        GameObject skipGO = new GameObject("Skip");
        skipGO.transform.SetParent(cgo.transform, false);
        Image skipBg = skipGO.AddComponent<Image>();
        if (normalButtonSprite != null)
        {
            skipBg.sprite = normalButtonSprite;
            skipBg.color = Color.white;
        }
        else
        {
            skipBg.color = new Color(0.20f, 0.16f, 0.13f, 0.96f);
        }

        RectTransform skrt = skipBg.rectTransform;
        skrt.anchorMin = new Vector2(1f, 1f);
        skrt.anchorMax = new Vector2(1f, 1f);
        skrt.pivot = new Vector2(1f, 1f);
        skrt.anchoredPosition = new Vector2(-24f, -24f);
        skrt.sizeDelta = new Vector2(190f, 52f);

        Button skipBtn = skipGO.AddComponent<Button>();
        skipBtn.onClick.AddListener(CompleteCutscene);

        TMP_Text skTmp = CreateTMP("Text (TMP)", skipGO.transform, "Skip", 24, TextAlignmentOptions.Center, Color.white, FontStyles.Normal);
        skTmp.rectTransform.anchorMin = Vector2.zero;
        skTmp.rectTransform.anchorMax = Vector2.one;
        skTmp.rectTransform.offsetMin = Vector2.zero;
        skTmp.rectTransform.offsetMax = Vector2.zero;

        skipButtonRoot = skipGO;
        skipButtonRoot.SetActive(false);

        // Fullscreen Fade Curtain
        GameObject fadeGO = new GameObject("FadeCurtain");
        fadeGO.transform.SetParent(cgo.transform, false);
        fadeImage = fadeGO.AddComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = false;
        RectTransform frt = fadeImage.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
    }

    private TMP_Text CreateTMP(string name, Transform parent, string text, float size, TextAlignmentOptions align, Color color, FontStyles style)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (pixelFont != null) tmp.font = pixelFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.raycastTarget = false;
        return tmp;
    }

    private IEnumerator ShowSkipButtonAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (skipButtonRoot != null && !isTransitioning) skipButtonRoot.SetActive(true);
    }

    private void SetSubtitle(string speaker, string text)
    {
        if (subtitleBox == null || subtitleText == null) return;
        subtitleBox.SetActive(!string.IsNullOrEmpty(text));
        if (speakerText != null) speakerText.text = speaker;
        subtitleText.text = text;
    }

    private IEnumerator FadeScreen(float from, float to, float duration)
    {
        if (fadeImage == null) yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float a = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            fadeImage.color = new Color(0f, 0f, 0f, a);
            yield return null;
        }
        fadeImage.color = new Color(0f, 0f, 0f, to);
    }

    public void CompleteCutscene()
    {
        if (isTransitioning) return;
        isTransitioning = true;
        if (skipButtonRoot != null) skipButtonRoot.SetActive(false);
        StartCoroutine(FinishAndLoadNext());
    }

    private IEnumerator FinishAndLoadNext()
    {
        yield return FadeScreen(0f, 1f, 0.85f);
        if (GameState.HasInstance)
        {
            GameState.Instance.SetPreviousScene(SceneManager.GetActiveScene().name);
        }
        SceneManager.LoadScene(nextSceneName);
    }

    private static Sprite BuildProceduralPianoMemorySprite()
    {
        Texture2D tex = new Texture2D(48, 36, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color[] px = new Color[48 * 36];
        Color body = new Color(0.95f, 0.85f, 0.65f, 0.85f);
        Color keys = new Color(1f, 0.98f, 0.92f, 0.95f);
        Color dark = new Color(0.25f, 0.18f, 0.12f, 0.9f);
        for (int y = 4; y < 30; y++)
            for (int x = 6; x < 42; x++)
                if (y > 14 || x < 10 || x > 37) px[y * 48 + x] = body;
        for (int y = 14; y < 19; y++)
            for (int x = 10; x < 38; x++)
                px[y * 48 + x] = (x % 4 == 0 && y > 15) ? dark : keys;
        tex.SetPixels(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 48, 36), new Vector2(0.5f, 0.5f), 32f);
    }

    private static Sprite BuildProceduralFamilyMemorySprite()
    {
        Texture2D tex = new Texture2D(48, 36, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color[] px = new Color[48 * 36];
        Color glow = new Color(0.82f, 0.94f, 1f, 0.88f);
        for (int y = 6; y < 28; y++)
        {
            for (int x = 10; x < 18; x++) px[y * 48 + x] = glow;
            for (int x = 30; x < 38; x++) px[y * 48 + x] = glow;
        }
        for (int y = 6; y < 20; y++)
            for (int x = 21; x < 27; x++) px[y * 48 + x] = glow;
        tex.SetPixels(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 48, 36), new Vector2(0.5f, 0.5f), 32f);
    }
}
