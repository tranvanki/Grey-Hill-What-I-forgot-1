using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Act VI-A — Good Ending Cutscene Director (CutsceneGoodEnding.unity).
/// Setting: Outside WoodVine Hotel Entrance as stormy rain gives way to pale dawn.
/// Actors: AdultMia, 2 Pixel-Art Police Officers, handcuffed Doctor (balddoctoridle.png).
/// VFX: Alternating red (#FF2233) & blue (#2266FF) URP Light2D sirens, dawn global light shift,
/// Cinemachine camera crane toward the lit 4th-floor window, and Old Hotel Good Ending Card.
/// </summary>
public class CutsceneGoodEndingDirector : MonoBehaviour
{
    [Header("Scene & Prefab References")]
    public GameObject adultMiaPrefab;
    public GameObject uiManagerPrefab;
    public CinemachineCamera cinemachineCamera;
    public Light2D globalLight2D;
    public Material spriteLitMaterial;
    public Material spriteUnlitMaterial;

    [Header("Character & Hotel Sprites")]
    public Sprite doctorSprite;
    public Sprite groundTileSprite;

    [Header("Old Hotel UI Style")]
    public TMP_FontAsset pixelFont;
    public Sprite dialogueBoxSprite;
    public Sprite normalButtonSprite;

    private Floor4AudioSynth audioSynth;
    private Transform cameraTarget;
    private Transform miaTransform;
    private UnityEngine.Animator miaAnimator;
    private Transform officer1Transform;
    private Transform officer2Transform;
    private Transform doctorTransform;
    private Light2D redSirenLight;
    private Light2D blueSirenLight;

    // UI elements
    private Canvas uiCanvas;
    private GameObject dialogueRoot;
    private TMP_Text speakerText;
    private TMP_Text bodyText;
    private Image fadeOverlay;
    private GameObject endingCardRoot;

    private bool sirensActive = true;
    private bool isTyping;
    private string currentFullLine = "";
    private Coroutine typeRoutine;

    private void Start()
    {
        if (UIManager.Instance == null && uiManagerPrefab != null) Instantiate(uiManagerPrefab);
        EventSystemGuard.EnforceSingleEventSystem();

        // Hide persistent DontDestroyOnLoad player if arriving from Floor4
        if (PlayerManager.Instance != null && PlayerManager.Instance.gameObject.scene.name == "DontDestroyOnLoad")
        {
            PlayerManager.Instance.gameObject.SetActive(false);
        }

        audioSynth = gameObject.AddComponent<Floor4AudioSynth>();
        BuildEntranceStageAndActors();
        BuildCutsceneUI();
        StartCoroutine(RunGoodEndingSequence());
    }

    private void OnDestroy()
    {
        // Restore persistent player object cleanly if needed on subsequent scene loads
        if (PlayerManager.Instance != null) PlayerManager.Instance.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (sirensActive && redSirenLight != null && blueSirenLight != null)
        {
            float pulse = Mathf.Sin(Time.time * 7.5f);
            redSirenLight.intensity = pulse > 0f ? 2.4f : 0.2f;
            blueSirenLight.intensity = pulse <= 0f ? 2.4f : 0.2f;
        }
    }

    private void BuildEntranceStageAndActors()
    {
        GameObject stage = new GameObject("GoodEnding_EntranceStage");
        stage.transform.SetParent(transform, false);

        // Wet stone exterior courtyard
        GameObject ground = new GameObject("WetCourtyard");
        ground.transform.SetParent(stage.transform, false);
        ground.transform.position = new Vector3(0f, -1.8f, 0f);
        SpriteRenderer gSR = ground.AddComponent<SpriteRenderer>();
        gSR.sprite = groundTileSprite != null ? groundTileSprite : Floor4PixelSpriteFactory.GetBathroomTile();
        gSR.drawMode = SpriteDrawMode.Tiled;
        gSR.size = new Vector2(28f, 9f);
        gSR.color = new Color(0.45f, 0.48f, 0.56f, 1f);
        if (spriteLitMaterial != null) gSR.sharedMaterial = spriteLitMaterial;
        gSR.sortingLayerName = "Floor";
        gSR.sortingOrder = 0;

        // WoodVine Hotel Entrance Facade with lit Floor 4 window
        GameObject facade = new GameObject("WoodVine_HotelFacade");
        facade.transform.SetParent(stage.transform, false);
        facade.transform.position = new Vector3(0f, 0.6f, 0f);
        facade.transform.localScale = new Vector3(3.6f, 3.6f, 1f);
        SpriteRenderer fSR = facade.AddComponent<SpriteRenderer>();
        fSR.sprite = Floor4PixelSpriteFactory.GetHotelEntranceFacade();
        if (spriteLitMaterial != null) fSR.sharedMaterial = spriteLitMaterial;
        fSR.sortingLayerName = "Walls_Bottom";
        fSR.sortingOrder = 1;

        // Spawn visual-only Cutscene AdultMia (avoids PlayerManager/FlashlightController singleton conflicts when transitioning from Floor4)
        SpawnCutsceneMiaActor(stage.transform, new Vector3(-2.4f, -0.55f, 0f));

        // Officer #1 (steps toward Mia from right)
        officer1Transform = CreateActor(stage.transform, "PoliceOfficer_1", new Vector3(2.2f, -0.55f, 0f),
            Floor4PixelSpriteFactory.GetPoliceOfficerSprite(facingLeft: true), Vector3.one * 1.15f);

        // Handcuffed Doctor (balddoctoridle.png) + Officer #2 escorting him
        doctorTransform = CreateActor(stage.transform, "Arrested_Doctor", new Vector3(0.4f, 0.65f, 0f),
            doctorSprite != null ? doctorSprite : Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false), Vector3.one * 1.1f);

        // Crisp silver pixel wrist-cuffs detail on Doctor
        GameObject cuffs = new GameObject("Handcuffs");
        cuffs.transform.SetParent(doctorTransform, false);
        cuffs.transform.localPosition = new Vector3(0f, -0.08f, 0f);
        cuffs.transform.localScale = new Vector3(0.28f, 0.08f, 1f);
        SpriteRenderer cSR = cuffs.AddComponent<SpriteRenderer>();
        cSR.sprite = Floor4PixelSpriteFactory.GetWhiteSquare();
        cSR.color = new Color(0.80f, 0.84f, 0.90f, 1f);
        cSR.sortingLayerName = "Characters";
        cSR.sortingOrder = 14;

        officer2Transform = CreateActor(stage.transform, "PoliceOfficer_2", new Vector3(1.25f, 0.65f, 0f),
            Floor4PixelSpriteFactory.GetPoliceOfficerSprite(facingLeft: true), Vector3.one * 1.15f);

        // Alternating Red & Blue Police Cruiser Siren Lights off-screen Right
        redSirenLight = CreateSirenLight(stage.transform, "RedSirenLight", new Vector3(6.8f, -1.2f, 0f), new Color(1.0f, 0.133f, 0.20f, 1f));
        blueSirenLight = CreateSirenLight(stage.transform, "BlueSirenLight", new Vector3(6.8f, -2.4f, 0f), new Color(0.133f, 0.40f, 1.0f, 1f));

        // Subtle warm glow on 4th-floor window
        GameObject winLightGO = new GameObject("Floor4WindowLight");
        winLightGO.transform.SetParent(stage.transform, false);
        winLightGO.transform.position = new Vector3(0f, 5.1f, 0f);
        Light2D wl = winLightGO.AddComponent<Light2D>();
        wl.lightType = Light2D.LightType.Point;
        wl.color = new Color(0.95f, 0.80f, 0.48f, 1f);
        wl.intensity = 1.1f;
        wl.pointLightOuterRadius = 4.2f;

        // Cinemachine camera target
        GameObject camTargetGO = new GameObject("GoodEndingCamTarget");
        camTargetGO.transform.SetParent(transform, false);
        camTargetGO.transform.position = new Vector3(0f, 0.35f, -10f);
        cameraTarget = camTargetGO.transform;

        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = cameraTarget;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = 4.4f;
            cinemachineCamera.Lens = lens;
        }

        if (globalLight2D != null)
        {
            globalLight2D.color = new Color(0.133f, 0.157f, 0.227f, 1f); // Stormy indigo #22283A
            globalLight2D.intensity = 0.35f;
        }
    }

    private IEnumerator RunGoodEndingSequence()
    {
        audioSynth.StartLoungeRainAmbient(0.18f);
        audioSynth.SetPoliceSiren(true, 0.18f);
        yield return FadeTo(0f, 1.0f);

        // ── BEAT 1: POLICE ARRIVAL ────────────────────────────────────────────────
        yield return MoveActor(officer1Transform, new Vector3(-0.75f, -0.55f, 0f), 1.2f);
        yield return ShowLine("POLICE OFFICER",
            "\"Miss Mia, we verified the forged hospital logs and the sedative vial you handed us. Everything matches the unsolved murder on Floor 4 ten years ago.\"", 5.4f);

        // ── BEAT 2: CONFRONTING THE HANDCUFFED DOCTOR ─────────────────────────────
        StartCoroutine(ShiftLight(new Color(0.45f, 0.46f, 0.55f, 1f), 0.56f, 3.0f));
        StartCoroutine(MoveActor(officer2Transform, new Vector3(1.65f, -0.55f, 0f), 1.4f));
        yield return MoveActor(doctorTransform, new Vector3(0.65f, -0.55f, 0f), 1.4f);

        yield return ShowLine("THE DOCTOR",
            "\"You ungrateful little ghost... I let you live, gave you a clean slate, and you still crawled back up to Floor 4?\"", 5.2f);

        yield return ShowLine("MIA",
            "\"You didn't spare me out of mercy—you were afraid a child would speak. Now everyone knows what you did on the night of the 14th.\"", 5.2f);

        yield return ShowLine("THE DOCTOR",
            "\"Graves—! This isn't over—!\"", 3.4f);

        // Officer #2 escorts Doctor off-screen toward siren lights
        StartCoroutine(MoveActor(officer2Transform, new Vector3(8.5f, -1.1f, 0f), 2.4f));
        yield return MoveActor(doctorTransform, new Vector3(7.6f, -1.1f, 0f), 2.4f);

        // ── BEAT 3: RESOLUTION AT DAWN ────────────────────────────────────────────
        sirensActive = false;
        audioSynth.SetPoliceSiren(false);
        audioSynth.StopAmbient();
        audioSynth.PlayDawnChord();

        if (redSirenLight != null) redSirenLight.intensity = 0f;
        if (blueSirenLight != null) blueSirenLight.intensity = 0f;

        // Pale dawn gold (#D8C8A8, intensity 0.85) + slow crane pan upward toward lit 4th-floor window
        StartCoroutine(ShiftLight(new Color(0.847f, 0.784f, 0.659f, 1f), 0.85f, 3.2f));
        yield return MoveActor(cameraTarget, new Vector3(0f, 3.9f, -10f), 3.0f);

        yield return ShowLine("MIA",
            "\"Mom... Dad... Mr. Neighbor... you can finally rest. I remember everything now.\"", 5.0f);

        dialogueRoot.SetActive(false);
        yield return FadeTo(0.72f, 1.1f);

        GameState.Instance?.RecordEnding(isGood: true);
        endingCardRoot.SetActive(true);
    }

    private IEnumerator ShiftLight(Color targetColor, float targetIntensity, float duration)
    {
        if (globalLight2D == null) yield break;
        Color startColor = globalLight2D.color;
        float startInt = globalLight2D.intensity;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = Mathf.SmoothStep(0f, 1f, t / duration);
            globalLight2D.color = Color.Lerp(startColor, targetColor, u);
            globalLight2D.intensity = Mathf.Lerp(startInt, targetIntensity, u);
            yield return null;
        }
    }

    private static IEnumerator MoveActor(Transform tr, Vector3 dest, float duration)
    {
        if (tr == null) yield break;
        Vector3 start = tr.position;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            tr.position = Vector3.Lerp(start, dest, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, duration)));
            yield return null;
        }
        tr.position = dest;
    }

    private IEnumerator ShowLine(string speaker, string body, float duration)
    {
        dialogueRoot.SetActive(true);
        speakerText.text = speaker;
        currentFullLine = body;
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = StartCoroutine(TypeLine(body));

        float elapsed = 0f;
        yield return new WaitForSecondsRealtime(0.25f);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            bool skip = (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame)) ||
                        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (skip)
            {
                if (isTyping)
                {
                    if (typeRoutine != null) StopCoroutine(typeRoutine);
                    isTyping = false;
                    bodyText.text = currentFullLine;
                }
                else
                {
                    break;
                }
            }
            yield return null;
        }
    }

    private IEnumerator TypeLine(string line)
    {
        isTyping = true;
        bodyText.text = "";
        int n = 0;
        while (n < line.Length)
        {
            n = Mathf.Min(line.Length, n + 2);
            bodyText.text = line.Substring(0, n);
            yield return new WaitForSecondsRealtime(0.022f);
        }
        isTyping = false;
    }

    private IEnumerator FadeTo(float alpha, float duration)
    {
        float startA = fadeOverlay.color.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            fadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(startA, alpha, t / Mathf.Max(0.01f, duration)));
            yield return null;
        }
        fadeOverlay.color = new Color(0f, 0f, 0f, alpha);
    }

    private void SpawnCutsceneMiaActor(Transform parent, Vector3 pos)
    {
        GameObject miaGO = new GameObject("Cutscene_AdultMia");
        miaGO.transform.SetParent(parent, false);
        miaGO.transform.position = pos;

        SpriteRenderer sr = miaGO.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Characters";
        sr.sortingOrder = 10;

        if (adultMiaPrefab != null)
        {
            miaGO.transform.localScale = adultMiaPrefab.transform.localScale;
            SpriteRenderer prefabSR = adultMiaPrefab.GetComponent<SpriteRenderer>();
            if (prefabSR != null)
            {
                sr.sprite = prefabSR.sprite;
                sr.color = prefabSR.color;
                sr.sharedMaterial = spriteLitMaterial != null ? spriteLitMaterial : prefabSR.sharedMaterial;
                sr.sortingLayerName = prefabSR.sortingLayerName;
                sr.sortingOrder = Mathf.Max(10, prefabSR.sortingOrder);
            }

            UnityEngine.Animator prefabAnim = adultMiaPrefab.GetComponent<UnityEngine.Animator>();
            if (prefabAnim != null && prefabAnim.runtimeAnimatorController != null)
            {
                miaAnimator = miaGO.AddComponent<UnityEngine.Animator>();
                miaAnimator.runtimeAnimatorController = prefabAnim.runtimeAnimatorController;
                miaAnimator.SetFloat("MoveX", 1f);
                miaAnimator.SetFloat("MoveY", 0f);
                miaAnimator.SetFloat("speed", 0f);
            }
        }
        else
        {
            sr.sprite = Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false);
            if (spriteLitMaterial != null) sr.sharedMaterial = spriteLitMaterial;
        }

        miaTransform = miaGO.transform;
    }

    private Transform CreateActor(Transform parent, string name, Vector3 pos, Sprite sprite, Vector3 scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (spriteLitMaterial != null) sr.sharedMaterial = spriteLitMaterial;
        sr.sortingLayerName = "Characters";
        sr.sortingOrder = 10;
        return go.transform;
    }

    private static Light2D CreateSirenLight(Transform parent, string name, Vector3 pos, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light2D l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = 1.8f;
        l.pointLightOuterRadius = 11.5f;
        l.pointLightInnerRadius = 2.0f;
        return l;
    }

    private void BuildCutsceneUI()
    {
        GameObject cGO = new GameObject("GoodEnding_Canvas");
        cGO.transform.SetParent(transform, false);
        uiCanvas = cGO.AddComponent<Canvas>();
        uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        uiCanvas.sortingOrder = 30;
        CanvasScaler sc = cGO.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        cGO.AddComponent<GraphicRaycaster>();

        // Fade overlay
        GameObject fGO = new GameObject("FadeOverlay");
        fGO.transform.SetParent(cGO.transform, false);
        fadeOverlay = fGO.AddComponent<Image>();
        fadeOverlay.color = Color.black;
        fadeOverlay.raycastTarget = false;
        Stretch(fadeOverlay.rectTransform);

        // Old Hotel Dialogue Box (1080x190 bottom-centered)
        dialogueRoot = new GameObject("DialogueBox");
        dialogueRoot.transform.SetParent(cGO.transform, false);
        Image dbg = dialogueRoot.AddComponent<Image>();
        if (dialogueBoxSprite != null) { dbg.sprite = dialogueBoxSprite; dbg.type = Image.Type.Sliced; }
        else dbg.color = new Color(0.09f, 0.086f, 0.098f, 0.96f);
        dbg.raycastTarget = false;
        RectTransform drt = dbg.rectTransform;
        drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0f);
        drt.anchoredPosition = new Vector2(0f, 22f);
        drt.sizeDelta = new Vector2(1080f, 190f);

        speakerText = MakeText("Speaker", dialogueRoot.transform, "", 24, new Color(0.88f, 0.76f, 0.46f, 1f), TextAlignmentOptions.Left);
        speakerText.rectTransform.anchorMin = new Vector2(0, 1); speakerText.rectTransform.anchorMax = new Vector2(1, 1);
        speakerText.rectTransform.pivot = new Vector2(0.5f, 1); speakerText.rectTransform.anchoredPosition = new Vector2(0, -18);
        speakerText.rectTransform.sizeDelta = new Vector2(-72, 30);

        bodyText = MakeText("Body", dialogueRoot.transform, "", 23, Color.white, TextAlignmentOptions.TopLeft);
        bodyText.rectTransform.anchorMin = Vector2.zero; bodyText.rectTransform.anchorMax = Vector2.one;
        bodyText.rectTransform.offsetMin = new Vector2(36, 18); bodyText.rectTransform.offsetMax = new Vector2(-36, -54);
        dialogueRoot.SetActive(false);

        // Good Ending Card Overlay
        endingCardRoot = new GameObject("GoodEndingCard");
        endingCardRoot.transform.SetParent(cGO.transform, false);
        Image cardBg = endingCardRoot.AddComponent<Image>();
        cardBg.color = new Color(0.09f, 0.086f, 0.098f, 0.95f);
        Outline ol = endingCardRoot.AddComponent<Outline>();
        ol.effectColor = new Color(0.72f, 0.60f, 0.34f, 1f);
        ol.effectDistance = new Vector2(2f, -2f);
        RectTransform crt = cardBg.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(960f, 430f);

        TMP_Text title = MakeText("Title", endingCardRoot.transform, "GOOD ENDING — THE TRUTH UNFORGOTTEN", 34, new Color(0.95f, 0.86f, 0.60f, 1f), TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = new Vector2(0, 1); title.rectTransform.anchorMax = new Vector2(1, 1);
        title.rectTransform.pivot = new Vector2(0.5f, 1); title.rectTransform.anchoredPosition = new Vector2(0, -44);
        title.rectTransform.sizeDelta = new Vector2(-60, 56);

        TMP_Text sub = MakeText("Subtitle", endingCardRoot.transform,
            "The Doctor was arrested for the WoodVine murders and cover-up.\nTen years of silence finally came to an end.",
            23, new Color(0.86f, 0.84f, 0.80f, 1f), TextAlignmentOptions.Center);
        sub.rectTransform.anchorMin = new Vector2(0, 0.5f); sub.rectTransform.anchorMax = new Vector2(1, 0.5f);
        sub.rectTransform.pivot = new Vector2(0.5f, 0.5f); sub.rectTransform.anchoredPosition = new Vector2(0, 18);
        sub.rectTransform.sizeDelta = new Vector2(-100, 110);

        MakeButton("ReplayChoiceBtn", endingCardRoot.transform, "REPLAY CHOICE", new Vector2(-150f, -130f), () =>
        {
            SFXManager.Instance?.PlaySFX(SFXManager.SFXType.ClickButton);
            Floor4Controller.OpenChoiceOnLoad = true;
            SceneManager.LoadScene("Floor4");
        });

        MakeButton("MainMenuBtn", endingCardRoot.transform, "MAIN MENU", new Vector2(150f, -130f), () =>
        {
            SFXManager.Instance?.PlaySFX(SFXManager.SFXType.ClickButton);
            Floor4Controller.OpenChoiceOnLoad = false;
            SceneManager.LoadScene("MainMenuScene");
        });

        endingCardRoot.SetActive(false);
    }

    private TMP_Text MakeText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        if (pixelFont != null) tmp.font = pixelFont;
        return tmp;
    }

    private void MakeButton(string name, Transform parent, string label, Vector2 pos, System.Action onClick)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        if (normalButtonSprite != null) { img.sprite = normalButtonSprite; img.type = Image.Type.Sliced; }
        else img.color = new Color(0.204f, 0.161f, 0.133f, 1f);
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(240f, 56f);

        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text t = MakeText("Label", go.transform, label, 20, Color.white, TextAlignmentOptions.Center);
        Stretch(t.rectTransform);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }
}
