using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Act VI-B — Bad Ending Cutscene Director (CutsceneBadEnding.unity).
/// Setting: Dimly lit Floor 2 Corridor outside Mr. Graves's room with a sickly flickering yellow bulb.
/// Exact Beat Sequence:
///   1. Fatal Trust: AdultMia runs up to Mr. Graves (Mrgraves idle.png) -> betrayal reveal.
///   2. THE BONK: Mia tries to flee -> Mr. Graves lunges -> heavy BONK SFX + white-crimson flash
///      + direct camera jolt + Mia collapses sideways onto the floorboards (rotation = 90 deg).
///   3. Semi-Conscious Blinking POV: Animated dark eyelids opening/drooping + muffled ambient drone
///      + smooth camera zoom (4.2 -> 2.9) watching Mr. Graves & Doctor (balddoctoridle.png) converse.
///   4. Climax BLACKOUT + VIOLENT SCREEN SHAKE (0.85s, 0.55 intensity with direct camera + UI jitter
///      and brief crimson hairline crack) -> 1.8s dead silence -> Bad Ending Card.
/// </summary>
public class CutsceneBadEndingDirector : MonoBehaviour
{
    [Header("Scene & Prefab References")]
    public GameObject adultMiaPrefab;
    public GameObject uiManagerPrefab;
    public CinemachineCamera cinemachineCamera;
    public Light2D globalLight2D;
    public Material spriteLitMaterial;
    public Material spriteUnlitMaterial;

    [Header("Character & Corridor Sprites")]
    public Sprite mrGravesSprite;
    public Sprite doctorSprite;
    public Sprite corridorFloorSprite;
    public Sprite corridorWallSprite;

    [Header("Character Idle Animators")]
    public RuntimeAnimatorController mrGravesAnimatorController;
    public RuntimeAnimatorController doctorAnimatorController;

    [Header("Old Hotel UI Style")]
    public TMP_FontAsset pixelFont;
    public Sprite dialogueBoxSprite;
    public Sprite normalButtonSprite;
    public Sprite endingCardBgSprite;

    private Floor4AudioSynth audioSynth;
    private Transform cameraTarget;
    private Vector3 camBasePos;
    private Transform miaTransform;
    private UnityEngine.Animator miaAnimator;
    private Transform gravesTransform;
    private Transform doctorTransform;
    private Light2D flickeringBulb;

    // UI elements
    private Canvas uiCanvas;
    private RectTransform jitterContainer;
    private RectTransform topEyelid;
    private RectTransform bottomEyelid;
    private Image dizzyRedTint;
    private Image impactFlash;
    private Image blackoutOverlay;
    private Image crimsonCrackLine;
    private GameObject dialogueRoot;
    private TMP_Text speakerText;
    private TMP_Text bodyText;
    private GameObject endingCardRoot;

    private bool blinkLoopActive;
    private float blinkPhase;
    private bool isTyping;
    private string currentFullLine = "";
    private Coroutine typeRoutine;

    private void Start()
    {
        if (UIManager.Instance == null && uiManagerPrefab != null) Instantiate(uiManagerPrefab);
        EventSystemGuard.EnforceSingleEventSystem();

        if (PlayerManager.Instance != null && PlayerManager.Instance.gameObject.scene.name == "DontDestroyOnLoad")
        {
            PlayerManager.Instance.gameObject.SetActive(false);
        }

        audioSynth = gameObject.AddComponent<Floor4AudioSynth>();
        BuildFloor2CorridorAndActors();
        BuildCutsceneUI();
        StartCoroutine(RunBadEndingSequence());
    }

    private void OnDestroy()
    {
        if (PlayerManager.Instance != null) PlayerManager.Instance.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (flickeringBulb != null)
        {
            float n = Mathf.PerlinNoise(Time.time * 9.5f, 1.3f);
            flickeringBulb.intensity = n > 0.28f ? Mathf.Lerp(0.75f, 1.25f, n) : 0.18f;
        }

        if (blinkLoopActive && topEyelid != null && bottomEyelid != null)
        {
            blinkPhase += Time.deltaTime;
            // Semi-conscious heavy eyelids: open halfway (~260px gap), tremble, slowly droop almost shut
            float wave = 0.5f + 0.5f * Mathf.Sin(blinkPhase * 1.45f);
            float tremble = Mathf.Sin(blinkPhase * 19f) * 10f;
            float eyelidHeight = Mathf.Lerp(495f, 315f, wave) + tremble;
            topEyelid.sizeDelta = new Vector2(0f, Mathf.Clamp(eyelidHeight, 260f, 540f));
            bottomEyelid.sizeDelta = new Vector2(0f, Mathf.Clamp(eyelidHeight, 260f, 540f));
        }
    }

    private void BuildFloor2CorridorAndActors()
    {
        GameObject stage = new GameObject("BadEnding_Floor2Corridor");
        stage.transform.SetParent(transform, false);

        // Floor 2 Corridor Floor
        GameObject floor = new GameObject("CorridorFloor");
        floor.transform.SetParent(stage.transform, false);
        floor.transform.position = new Vector3(0f, -0.3f, 0f);
        SpriteRenderer flSR = floor.AddComponent<SpriteRenderer>();
        flSR.sprite = corridorFloorSprite != null ? corridorFloorSprite : Floor4PixelSpriteFactory.GetWhiteSquare();
        flSR.drawMode = SpriteDrawMode.Tiled;
        flSR.size = new Vector2(24f, 4.4f);
        flSR.color = new Color(0.55f, 0.50f, 0.46f, 1f);
        if (spriteLitMaterial != null) flSR.sharedMaterial = spriteLitMaterial;
        flSR.sortingLayerName = "Floor";
        flSR.sortingOrder = 0;

        // Corridor North Wall + Dark Doorway behind Mr. Graves
        GameObject wall = new GameObject("CorridorWallNorth");
        wall.transform.SetParent(stage.transform, false);
        wall.transform.position = new Vector3(0f, 2.5f, 0f);
        SpriteRenderer wSR = wall.AddComponent<SpriteRenderer>();
        wSR.sprite = corridorWallSprite != null ? corridorWallSprite : Floor4PixelSpriteFactory.GetDomainWallpaperTile();
        wSR.drawMode = SpriteDrawMode.Tiled;
        wSR.size = new Vector2(24f, 2.8f);
        wSR.color = new Color(0.42f, 0.36f, 0.32f, 1f);
        if (spriteLitMaterial != null) wSR.sharedMaterial = spriteLitMaterial;
        wSR.sortingLayerName = "Walls_Bottom";
        wSR.sortingOrder = 1;

        GameObject doorway = new GameObject("DarkRoomDoorway");
        doorway.transform.SetParent(stage.transform, false);
        doorway.transform.position = new Vector3(3.2f, 1.85f, 0f);
        doorway.transform.localScale = new Vector3(1.5f, 2.2f, 1f);
        SpriteRenderer dwSR = doorway.AddComponent<SpriteRenderer>();
        dwSR.sprite = Floor4PixelSpriteFactory.GetWhiteSquare();
        dwSR.color = new Color(0.03f, 0.02f, 0.03f, 1f);
        dwSR.sortingLayerName = "Walls_Bottom";
        dwSR.sortingOrder = 2;

        // Sickly flickering yellow corridor bulb
        GameObject bulbGO = new GameObject("SicklyYellowBulb");
        bulbGO.transform.SetParent(stage.transform, false);
        bulbGO.transform.position = new Vector3(1.1f, 0.8f, 0f);
        flickeringBulb = bulbGO.AddComponent<Light2D>();
        flickeringBulb.lightType = Light2D.LightType.Point;
        flickeringBulb.color = new Color(0.92f, 0.84f, 0.42f, 1f);
        flickeringBulb.intensity = 1.05f;
        flickeringBulb.pointLightOuterRadius = 7.2f;

        // Spawn visual-only Cutscene AdultMia (avoids PlayerManager/FlashlightController singleton conflicts when transitioning from Floor4)
        SpawnCutsceneMiaActor(stage.transform, new Vector3(-5.8f, -0.35f, 0f));

        // Mr. Graves standing center-right (0.5x scale)
        gravesTransform = CreateActor(stage.transform, "MrGraves", new Vector3(1.55f, -0.25f, 0f),
            mrGravesSprite != null ? mrGravesSprite : Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false),
            Vector3.one * (1.15f * 0.5f), mrGravesAnimatorController);

        // Doctor hidden inside dark doorway until Beat 3
        doctorTransform = CreateActor(stage.transform, "TheDoctor", new Vector3(3.2f, 1.55f, 0f),
            doctorSprite != null ? doctorSprite : Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false),
            Vector3.one * 1.15f, doctorAnimatorController);
        doctorTransform.gameObject.SetActive(false);

        // Camera target
        GameObject camTargetGO = new GameObject("BadEndingCamTarget");
        camTargetGO.transform.SetParent(transform, false);
        camBasePos = new Vector3(-0.2f, 0.1f, -10f);
        camTargetGO.transform.position = camBasePos;
        cameraTarget = camTargetGO.transform;

        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = cameraTarget;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = 4.2f;
            cinemachineCamera.Lens = lens;
        }

        if (globalLight2D != null)
        {
            globalLight2D.color = new Color(0.24f, 0.22f, 0.20f, 1f);
            globalLight2D.intensity = 0.22f;
        }
    }

    private IEnumerator RunBadEndingSequence()
    {
        audioSynth.StartLoungeRainAmbient(0.14f);
        yield return FadeBlackout(0f, 0.85f);

        // ── BEAT 1: FATAL TRUST ───────────────────────────────────────────────────
        if (miaTransform != null)
        {
            if (miaAnimator != null)
            {
                miaAnimator.SetFloat("MoveX", 1f);
                miaAnimator.SetFloat("MoveY", 0f);
                miaAnimator.SetFloat("speed", 5.5f);
            }
            yield return MoveActor(miaTransform, new Vector3(-0.35f, -0.35f, 0f), 1.45f);
            if (miaAnimator != null) miaAnimator.SetFloat("speed", 0f);
        }

        yield return ShowLine("MIA",
            "\"Mr. Graves! You have to help me—it wasn't the neighbor with glasses! The real killer is the Doctor from Grey Hill Hospital! I found proof on Floor 4!\"", 5.4f);

        // Tense 1.1s pause — Graves's coughing stops completely
        dialogueRoot.SetActive(false);
        yield return new WaitForSeconds(1.1f);

        yield return ShowLine("MR. GRAVES",
            "\"Ah... the yellow sedatives finally wore off. I sent you after that missing neighbor so you'd hit a dead end, Mia. You really shouldn't have gone up to Floor 4.\"", 5.6f);

        yield return ShowLine("MIA",
            "\"Wait—what?! You—you were working with him?!\"", 3.0f);

        // ── BEAT 2: THE BONK (AMBUSH) ─────────────────────────────────────────────
        dialogueRoot.SetActive(false);
        if (miaAnimator != null)
        {
            miaAnimator.SetFloat("MoveX", -1f);
            miaAnimator.SetFloat("speed", 4.5f);
        }
        // Mia tries to turn left, Mr. Graves lunges immediately!
        StartCoroutine(MoveActor(miaTransform, new Vector3(-0.95f, -0.35f, 0f), 0.24f));
        yield return MoveActor(gravesTransform, new Vector3(0.05f, -0.25f, 0f), 0.22f);

        // IMPACT FRAME: Heavy BONK thud + white-crimson flash + camera jolt + Mia collapses sideways
        audioSynth.PlayHeavyBonk();
        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.45f, 0.36f);
        StartCoroutine(DirectCameraAndUIShake(0.45f, 0.36f, 22f));
        StartCoroutine(FlashImpact(new Color(0.95f, 0.16f, 0.14f, 0.90f), 0.42f));

        if (miaTransform != null)
        {
            if (miaAnimator != null) miaAnimator.SetFloat("speed", 0f);
            miaTransform.rotation = Quaternion.Euler(0f, 0f, 90f);
            miaTransform.position += new Vector3(-0.35f, -0.32f, 0f);
        }

        // Briefly cut to black as consciousness fades out
        yield return FadeBlackout(0.95f, 0.45f);
        yield return new WaitForSeconds(0.55f);

        // ── BEAT 3: SEMI-CONSCIOUS BLINKING POV (GRAVES & DOCTOR TALK) ───────────
        audioSynth.StartMuffledUnconsciousDrone(0.36f);
        if (doctorTransform != null) doctorTransform.gameObject.SetActive(true);
        if (gravesTransform != null) gravesTransform.position = new Vector3(0.75f, -0.15f, 0f);

        // Enable dark blinking eyelids & dizzy red tint
        topEyelid.gameObject.SetActive(true);
        bottomEyelid.gameObject.SetActive(true);
        dizzyRedTint.gameObject.SetActive(true);
        blinkLoopActive = true;
        blinkPhase = 0f;

        camBasePos = new Vector3(1.1f, -0.05f, -10f);
        cameraTarget.position = camBasePos;
        StartCoroutine(SmoothZoom(4.2f, 2.9f, 2.2f));
        StartCoroutine(FadeBlackout(0f, 1.0f));

        // Doctor steps calmly out of the dark doorway into the flickering yellow light beside Mr. Graves
        yield return MoveActor(doctorTransform, new Vector3(2.05f, -0.15f, 0f), 1.65f);

        yield return ShowLine("MR. GRAVES",
            "\"She remembered everything, Doctor. Even found the neighbor's timeline and your old vial.\"", 4.6f);

        yield return ShowLine("THE DOCTOR",
            "\"Careless... Just like ten years ago. I should never have left a witness alive.\"", 4.6f);

        yield return ShowLine("MR. GRAVES",
            "\"What do we do with her?\"", 3.2f);

        // Doctor steps forward right toward Mia's trembling floor-level viewpoint as shadows darken
        StartCoroutine(MoveActor(doctorTransform, new Vector3(0.35f, -0.40f, 0f), 1.9f));
        if (globalLight2D != null) globalLight2D.intensity = 0.08f;

        yield return ShowLine("THE DOCTOR",
            "\"Another tragic 'accident' at WoodVine. The police will never look twice. Goodnight, little sweetie...\"", 5.2f);

        // ── BEAT 4: CLIMAX BLACKOUT + VIOLENT SCREEN SHAKE ────────────────────────
        dialogueRoot.SetActive(false);
        blinkLoopActive = false;

        // Eyelids snap shut into 100% pitch BLACKOUT!
        topEyelid.sizeDelta = new Vector2(0f, 560f);
        bottomEyelid.sizeDelta = new Vector2(0f, 560f);
        blackoutOverlay.color = Color.black;
        audioSynth.StopAmbient();
        audioSynth.PlayBlackoutCrunch();

        // Brief crimson hairline crack flashes across pitch black during the violent shake
        crimsonCrackLine.gameObject.SetActive(true);
        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.85f, 0.55f);
        yield return DirectCameraAndUIShake(0.85f, 0.55f, 44f);
        crimsonCrackLine.gameObject.SetActive(false);

        // 1.8 seconds of dead silence
        yield return new WaitForSeconds(1.8f);

        // Bad Ending Card Overlay
        GameState.Instance?.RecordEnding(isGood: false);
        endingCardRoot.SetActive(true);
    }

    private IEnumerator DirectCameraAndUIShake(float duration, float camMagnitude, float uiPixels)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float decay = 1f - Mathf.Clamp01(t / duration);
            Vector2 rnd = Random.insideUnitCircle;
            if (cameraTarget != null)
            {
                cameraTarget.position = camBasePos + new Vector3(rnd.x * camMagnitude * decay, rnd.y * camMagnitude * decay, 0f);
            }
            if (jitterContainer != null)
            {
                jitterContainer.anchoredPosition = rnd * (uiPixels * decay);
            }
            yield return null;
        }
        if (cameraTarget != null) cameraTarget.position = camBasePos;
        if (jitterContainer != null) jitterContainer.anchoredPosition = Vector2.zero;
    }

    private IEnumerator SmoothZoom(float fromSize, float toSize, float duration)
    {
        if (cinemachineCamera == null) yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = Mathf.Lerp(fromSize, toSize, Mathf.SmoothStep(0f, 1f, t / duration));
            cinemachineCamera.Lens = lens;
            yield return null;
        }
    }

    private IEnumerator FlashImpact(Color color, float duration)
    {
        impactFlash.gameObject.SetActive(true);
        impactFlash.color = color;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            Color c = color;
            c.a = Mathf.Lerp(color.a, 0f, t / duration);
            impactFlash.color = c;
            yield return null;
        }
        impactFlash.gameObject.SetActive(false);
    }

    private IEnumerator FadeBlackout(float targetAlpha, float duration)
    {
        float startA = blackoutOverlay.color.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            blackoutOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(startA, targetAlpha, t / Mathf.Max(0.01f, duration)));
            yield return null;
        }
        blackoutOverlay.color = new Color(0f, 0f, 0f, targetAlpha);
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

    private Transform CreateActor(Transform parent, string name, Vector3 pos, Sprite sprite, Vector3 scale, RuntimeAnimatorController animatorController = null)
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
        if (animatorController != null)
        {
            UnityEngine.Animator anim = go.AddComponent<UnityEngine.Animator>();
            anim.runtimeAnimatorController = animatorController;
        }
        return go.transform;
    }

    private void BuildCutsceneUI()
    {
        GameObject cGO = new GameObject("BadEnding_Canvas");
        cGO.transform.SetParent(transform, false);
        uiCanvas = cGO.AddComponent<Canvas>();
        uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        uiCanvas.sortingOrder = 30;
        CanvasScaler sc = cGO.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        cGO.AddComponent<GraphicRaycaster>();

        // Jitter container so even pure blackout + crimson crack shakes violently!
        GameObject jGO = new GameObject("JitterRoot");
        jGO.transform.SetParent(cGO.transform, false);
        jitterContainer = jGO.AddComponent<RectTransform>();
        Stretch(jitterContainer);

        // Subtle blurred red-dark dizzy tint during Beat 3
        GameObject tintGO = new GameObject("DizzyRedTint");
        tintGO.transform.SetParent(jitterContainer, false);
        dizzyRedTint = tintGO.AddComponent<Image>();
        dizzyRedTint.color = new Color(0.28f, 0.02f, 0.04f, 0.28f);
        dizzyRedTint.raycastTarget = false;
        Stretch(dizzyRedTint.rectTransform);
        tintGO.SetActive(false);

        // Top & Bottom Animated Dark Eyelids
        GameObject topLidGO = new GameObject("TopEyelid");
        topLidGO.transform.SetParent(jitterContainer, false);
        Image topImg = topLidGO.AddComponent<Image>();
        topImg.color = Color.black;
        topImg.raycastTarget = false;
        topEyelid = topImg.rectTransform;
        topEyelid.anchorMin = new Vector2(0, 1); topEyelid.anchorMax = new Vector2(1, 1);
        topEyelid.pivot = new Vector2(0.5f, 1); topEyelid.anchoredPosition = Vector2.zero;
        topEyelid.sizeDelta = new Vector2(0, 500);
        topLidGO.SetActive(false);

        GameObject botLidGO = new GameObject("BottomEyelid");
        botLidGO.transform.SetParent(jitterContainer, false);
        Image botImg = botLidGO.AddComponent<Image>();
        botImg.color = Color.black;
        botImg.raycastTarget = false;
        bottomEyelid = botImg.rectTransform;
        bottomEyelid.anchorMin = new Vector2(0, 0); bottomEyelid.anchorMax = new Vector2(1, 0);
        bottomEyelid.pivot = new Vector2(0.5f, 0); bottomEyelid.anchoredPosition = Vector2.zero;
        bottomEyelid.sizeDelta = new Vector2(0, 500);
        botLidGO.SetActive(false);

        // Blackout overlay
        GameObject blkGO = new GameObject("BlackoutOverlay");
        blkGO.transform.SetParent(jitterContainer, false);
        blackoutOverlay = blkGO.AddComponent<Image>();
        blackoutOverlay.color = Color.black;
        blackoutOverlay.raycastTarget = false;
        Stretch(blackoutOverlay.rectTransform);

        // Crimson hairline crack flashing across blackout during violent final shake
        GameObject crackGO = new GameObject("CrimsonHairlineCrack");
        crackGO.transform.SetParent(jitterContainer, false);
        crimsonCrackLine = crackGO.AddComponent<Image>();
        crimsonCrackLine.color = new Color(0.85f, 0.08f, 0.10f, 0.85f);
        crimsonCrackLine.raycastTarget = false;
        RectTransform crRt = crimsonCrackLine.rectTransform;
        crRt.anchorMin = crRt.anchorMax = crRt.pivot = new Vector2(0.5f, 0.5f);
        crRt.sizeDelta = new Vector2(1650f, 6f);
        crRt.localRotation = Quaternion.Euler(0f, 0f, -14f);
        crackGO.SetActive(false);

        // Impact flash
        GameObject flGO = new GameObject("ImpactFlash");
        flGO.transform.SetParent(jitterContainer, false);
        impactFlash = flGO.AddComponent<Image>();
        impactFlash.color = Color.clear;
        impactFlash.raycastTarget = false;
        Stretch(impactFlash.rectTransform);
        flGO.SetActive(false);

        // Old Hotel Dialogue Box (1080x190)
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

        speakerText = MakeText("Speaker", dialogueRoot.transform, "", 24, new Color(0.92f, 0.45f, 0.40f, 1f), TextAlignmentOptions.Left);
        speakerText.rectTransform.anchorMin = new Vector2(0, 1); speakerText.rectTransform.anchorMax = new Vector2(1, 1);
        speakerText.rectTransform.pivot = new Vector2(0.5f, 1); speakerText.rectTransform.anchoredPosition = new Vector2(0, -18);
        speakerText.rectTransform.sizeDelta = new Vector2(-72, 30);

        bodyText = MakeText("Body", dialogueRoot.transform, "", 23, Color.white, TextAlignmentOptions.TopLeft);
        bodyText.rectTransform.anchorMin = Vector2.zero; bodyText.rectTransform.anchorMax = Vector2.one;
        bodyText.rectTransform.offsetMin = new Vector2(36, 18); bodyText.rectTransform.offsetMax = new Vector2(-36, -54);
        dialogueRoot.SetActive(false);

        // Bad Ending Card Overlay
        endingCardRoot = new GameObject("BadEndingCard");
        endingCardRoot.transform.SetParent(cGO.transform, false);
        Image cardBg = endingCardRoot.AddComponent<Image>();
        if (endingCardBgSprite != null)
        {
            cardBg.sprite = endingCardBgSprite;
            cardBg.type = endingCardBgSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            cardBg.color = Color.white;
        }
        else
        {
            cardBg.color = new Color(0.09f, 0.086f, 0.098f, 0.96f);
            Outline ol = endingCardRoot.AddComponent<Outline>();
            ol.effectColor = new Color(0.659f, 0.180f, 0.196f, 1f);
            ol.effectDistance = new Vector2(2f, -2f);
        }
        RectTransform crt = cardBg.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(960f, 430f);

        TMP_Text title = MakeText("Title", endingCardRoot.transform, "BAD ENDING — BURIED IN GREY HILL", 34, new Color(0.88f, 0.24f, 0.26f, 1f), TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = new Vector2(0, 1); title.rectTransform.anchorMax = new Vector2(1, 1);
        title.rectTransform.pivot = new Vector2(0.5f, 1); title.rectTransform.anchoredPosition = new Vector2(0, -56);
        title.rectTransform.sizeDelta = new Vector2(-140, 56);

        TMP_Text sub = MakeText("Subtitle", endingCardRoot.transform,
            "Mia trusted the wrong witness. Her body was never found,\nand the murders on Floor 4 were buried forever.",
            23, new Color(0.84f, 0.80f, 0.80f, 1f), TextAlignmentOptions.Center);
        sub.rectTransform.anchorMin = new Vector2(0, 0.5f); sub.rectTransform.anchorMax = new Vector2(1, 0.5f);
        sub.rectTransform.pivot = new Vector2(0.5f, 0.5f); sub.rectTransform.anchoredPosition = new Vector2(0, 14);
        sub.rectTransform.sizeDelta = new Vector2(-180, 110);

        MakeButton("TryOtherChoiceBtn", endingCardRoot.transform, "TRY OTHER CHOICE", new Vector2(-150f, -130f), () =>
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
        rt.sizeDelta = new Vector2(245f, 56f);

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
