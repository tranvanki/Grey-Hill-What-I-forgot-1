using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Old Hotel UI & HUD controller for Chapter 5: Floor 4 (Acts I-V).
/// Matches Chapters 1-4 Old Hotel aesthetic: VCR_OSD_MONO, dialoguebox.png (1080x190),
/// NormalButton.png (190x52), matte charcoal #171619, dusty stone #7A6E64, crimson #A82E32.
/// Keeps canvas sortingOrder = -5 during normal play so UIManager Settings/Inventory stay on top,
/// and raises to 25 during Memory Review and the Branching Final Choice modal.
/// </summary>
public class Floor4HUDAndUI : MonoBehaviour
{
    public struct HotelUITheme
    {
        public TMP_FontAsset pixelFont;
        public Sprite dialogueBoxSprite;
        public Sprite normalButtonSprite;
        public Sprite inventoryPanelSprite;
    }

    private static readonly Color ColCharcoal = new Color(0.090f, 0.086f, 0.098f, 0.96f); // #171619
    private static readonly Color ColSlateTeal = new Color(0.075f, 0.125f, 0.145f, 0.94f); // #132025
    private static readonly Color ColStoneBorder = new Color(0.478f, 0.431f, 0.392f, 1f); // #7A6E64
    private static readonly Color ColBrownBtn = new Color(0.204f, 0.161f, 0.133f, 1f);    // #342922
    private static readonly Color ColCrimson = new Color(0.659f, 0.180f, 0.196f, 1f);     // #A82E32
    private static readonly Color ColMutedStone = new Color(0.741f, 0.722f, 0.698f, 1f);  // #BDB8B2

    private Canvas rootCanvas;
    private HotelUITheme theme;

    // Health bar (top-right 3-segment)
    private GameObject hpBarRoot;
    private Image[] hpSegments;
    private TMP_Text hpValueText;

    // Contextual interact prompt
    private GameObject promptRoot;
    private TMP_Text promptText;

    // Dialogue box (bottom 1080x190)
    private GameObject dialogueRoot;
    private TMP_Text dialogueSpeakerText;
    private TMP_Text dialogueBodyText;
    private Coroutine typewriterRoutine;
    private string fullDialogueLine = "";
    private bool isTypingDialogue;
    private float dialogueAutoHideTime = -1f;

    // Boss Domain HUD (progress bar, evade cue, checkpoint toast)
    private GameObject bossHudRoot;
    private Image bossProgressFill;
    private GameObject evadeCueRoot;
    private TMP_Text evadeCueText;
    private float evadeCueHideTime;
    private GameObject toastRoot;
    private TMP_Text toastText;
    private float toastHideTime;

    // Closet-Slat POV & Framed Reveal Panel (Memory Review)
    private GameObject closetPovRoot;
    private RectTransform leftShutter;
    private RectTransform rightShutter;
    private GameObject revealCardRoot;
    private Image revealCardImage;
    private TMP_Text revealCaptionText;
    private GameObject skipReviewBtnRoot;
    private Action onSkipReviewClicked;

    // Final Choice Modal
    private GameObject choiceModalRoot;
    private Action onChoosePolice;
    private Action onChooseGraves;
    public bool IsChoiceModalOpen => choiceModalRoot != null && choiceModalRoot.activeSelf;

    // Full-screen Flash & Fade
    private Image flashOverlay;
    private Image fadeOverlay;
    private Coroutine flashRoutine;
    private Coroutine fadeRoutine;

    public bool IsDialogueTyping => isTypingDialogue;

    public void Initialize(HotelUITheme uiTheme)
    {
        theme = uiTheme;
        BuildCanvas();
        if (HotelHealthHUD.Instance == null) BuildHealthHUD();
        BuildPromptPill();
        BuildBossDomainHUD();
        BuildClosetPovOverlay();
        BuildDialogueBox();
        BuildChoiceModal();
        BuildFlashAndFadeOverlays();
    }

    public void SetNormalSortOrder()
    {
        if (rootCanvas != null) rootCanvas.sortingOrder = -5;
    }

    public void SetModalSortOrder()
    {
        if (rootCanvas != null) rootCanvas.sortingOrder = 25;
    }

    public void SetGameplayHUDVisible(bool visible)
    {
        if (HotelHealthHUD.Instance != null) HotelHealthHUD.Instance.SetForceHidden(!visible);
        if (hpBarRoot != null) hpBarRoot.SetActive(visible);
        if (!visible && promptRoot != null) promptRoot.SetActive(false);
    }

    public void UpdateHealth(int current, int max)
    {
        if (HotelHealthHUD.Instance != null)
        {
            HotelHealthHUD.Instance.SetHealth(current, max);
            return;
        }
        if (hpSegments != null)
        {
            for (int i = 0; i < hpSegments.Length; i++)
            {
                hpSegments[i].color = (i < current) ? ColCrimson : new Color(0.18f, 0.14f, 0.15f, 0.75f);
            }
        }
        if (hpValueText != null) hpValueText.text = $"{current} / {max}";
    }

    public void SetPrompt(string text)
    {
        if (promptRoot == null) return;
        bool show = !string.IsNullOrEmpty(text);
        promptRoot.SetActive(show);
        if (show && promptText != null) promptText.text = text;
    }

    public void ShowDialogue(string body, float autoHideSeconds = 4.5f, string speaker = "MIA")
    {
        if (dialogueRoot == null) return;
        dialogueRoot.SetActive(true);
        if (dialogueSpeakerText != null)
        {
            dialogueSpeakerText.text = string.IsNullOrEmpty(speaker) ? "" : speaker;
        }
        fullDialogueLine = body ?? "";
        dialogueAutoHideTime = autoHideSeconds > 0f ? (Time.unscaledTime + autoHideSeconds) : -1f;

        if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);
        typewriterRoutine = StartCoroutine(TypewriterCoroutine(fullDialogueLine));
    }

    public void CompleteTypingImmediately()
    {
        if (!isTypingDialogue) return;
        if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);
        isTypingDialogue = false;
        if (dialogueBodyText != null) dialogueBodyText.text = fullDialogueLine;
    }

    public void HideDialogue()
    {
        if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);
        isTypingDialogue = false;
        dialogueAutoHideTime = -1f;
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
    }

    private IEnumerator TypewriterCoroutine(string line)
    {
        isTypingDialogue = true;
        dialogueBodyText.text = "";
        int shown = 0;
        while (shown < line.Length)
        {
            shown += 2;
            if (shown > line.Length) shown = line.Length;
            dialogueBodyText.text = line.Substring(0, shown);
            yield return new WaitForSecondsRealtime(0.022f);
        }
        isTypingDialogue = false;
    }

    // ── Boss Domain HUD ───────────────────────────────────────────────────────────

    public void SetBossDomainHUDVisible(bool visible)
    {
        if (bossHudRoot != null) bossHudRoot.SetActive(visible);
        if (!visible && evadeCueRoot != null) evadeCueRoot.SetActive(false);
    }

    public void UpdateBossDomainProgress(float progress01)
    {
        if (bossProgressFill != null) bossProgressFill.fillAmount = Mathf.Clamp01(progress01);
    }

    public void ShowEvadeCue(string message, float duration)
    {
        if (evadeCueRoot == null) return;
        evadeCueRoot.SetActive(true);
        if (evadeCueText != null) evadeCueText.text = message;
        evadeCueHideTime = Time.unscaledTime + duration;
    }

    public void ShowToast(string message, float duration = 2.2f)
    {
        if (toastRoot == null) return;
        toastRoot.SetActive(true);
        if (toastText != null) toastText.text = message;
        toastHideTime = Time.unscaledTime + duration;
    }

    // ── Closet-Slat POV & Doctor Reveal (Act IV Memory Review) ────────────────────

    public void SetClosetPovActive(bool active, float gapWidth = 420f)
    {
        if (closetPovRoot == null) return;
        closetPovRoot.SetActive(active);
        if (active)
        {
            SetModalSortOrder();
            SetClosetShutterGap(gapWidth);
        }
        else
        {
            SetRevealCardVisible(false, null, "");
            SetSkipReviewButtonVisible(false, null);
        }
    }

    public void SetClosetShutterGap(float gapWidth)
    {
        if (leftShutter == null || rightShutter == null) return;
        float halfScreen = 960f;
        float shutterWidth = Mathf.Clamp(halfScreen - gapWidth * 0.5f, 0f, halfScreen);
        leftShutter.sizeDelta = new Vector2(shutterWidth, 0f);
        rightShutter.sizeDelta = new Vector2(shutterWidth, 0f);
    }

    public void SetRevealCardVisible(bool visible, Sprite portrait, string caption)
    {
        if (revealCardRoot == null) return;
        revealCardRoot.SetActive(visible);
        if (visible)
        {
            if (revealCardImage != null)
            {
                revealCardImage.sprite = portrait;
                revealCardImage.preserveAspect = true;
            }
            if (revealCaptionText != null) revealCaptionText.text = caption ?? "";
        }
    }

    public void SetSkipReviewButtonVisible(bool visible, Action onSkip)
    {
        onSkipReviewClicked = onSkip;
        if (skipReviewBtnRoot != null) skipReviewBtnRoot.SetActive(visible);
    }

    // ── Branching Final Choice Modal (Act V) ──────────────────────────────────────

    public void ShowFinalChoiceModal(Action policeCallback, Action gravesCallback)
    {
        onChoosePolice = policeCallback;
        onChooseGraves = gravesCallback;
        HideDialogue();
        SetPrompt(null);
        SetGameplayHUDVisible(false);
        SetModalSortOrder();
        if (choiceModalRoot != null) choiceModalRoot.SetActive(true);
    }

    public void HideFinalChoiceModal()
    {
        if (choiceModalRoot != null) choiceModalRoot.SetActive(false);
    }

    // ── Flash & Fade ──────────────────────────────────────────────────────────────

    public void ShowScreenFlash(Color color, float duration)
    {
        if (flashOverlay == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashCoroutine(color, duration));
    }

    private IEnumerator FlashCoroutine(Color color, float duration)
    {
        flashOverlay.gameObject.SetActive(true);
        flashOverlay.color = color;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            Color c = color;
            c.a = Mathf.Lerp(color.a, 0f, t / Mathf.Max(0.01f, duration));
            flashOverlay.color = c;
            yield return null;
        }
        flashOverlay.color = Color.clear;
        flashOverlay.gameObject.SetActive(false);
    }

    public void FadeOverlayTo(float targetAlpha, float duration, Color? baseColor = null)
    {
        if (fadeOverlay == null) return;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeCoroutine(targetAlpha, duration, baseColor ?? Color.black));
    }

    private IEnumerator FadeCoroutine(float targetAlpha, float duration, Color baseColor)
    {
        fadeOverlay.gameObject.SetActive(true);
        float startA = fadeOverlay.color.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            Color c = baseColor;
            c.a = Mathf.Lerp(startA, targetAlpha, t / Mathf.Max(0.01f, duration));
            fadeOverlay.color = c;
            yield return null;
        }
        Color finalC = baseColor;
        finalC.a = targetAlpha;
        fadeOverlay.color = finalC;
        if (targetAlpha <= 0.005f) fadeOverlay.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (dialogueRoot != null && dialogueRoot.activeSelf && dialogueAutoHideTime > 0f && Time.unscaledTime >= dialogueAutoHideTime)
        {
            HideDialogue();
        }

        if (evadeCueRoot != null && evadeCueRoot.activeSelf && Time.unscaledTime >= evadeCueHideTime)
        {
            evadeCueRoot.SetActive(false);
        }

        if (toastRoot != null && toastRoot.activeSelf && Time.unscaledTime >= toastHideTime)
        {
            toastRoot.SetActive(false);
        }

        // Keyboard [1] / [2] shortcut for Branching Final Choice Modal
        if (IsChoiceModalOpen && Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame)
            {
                SelectPoliceChoice();
            }
            else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame)
            {
                SelectGravesChoice();
            }
        }
    }

    private void SelectPoliceChoice()
    {
        Action cb = onChoosePolice;
        HideFinalChoiceModal();
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.ClickButton);
        cb?.Invoke();
    }

    private void SelectGravesChoice()
    {
        Action cb = onChooseGraves;
        HideFinalChoiceModal();
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.ClickButton);
        cb?.Invoke();
    }

    // ── UI Hierarchy Construction ─────────────────────────────────────────────────

    private void BuildCanvas()
    {
        GameObject canvasGO = new GameObject("Floor4_HUDCanvas");
        canvasGO.transform.SetParent(transform, false);
        rootCanvas = canvasGO.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = -5;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();
    }

    private void BuildHealthHUD()
    {
        hpBarRoot = CreatePanel("HealthHUD", rootCanvas.transform, new Vector2(280f, 66f), ColCharcoal, ColStoneBorder);
        RectTransform rt = hpBarRoot.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -20f);
        rt.sizeDelta = new Vector2(280f, 72f);

        TMP_Text label = CreateText("LabelHP", hpBarRoot.transform, "HP", 20, new Color(0.72f, 0.60f, 0.32f, 1f), TextAlignmentOptions.Left);
        SetAnchors(label.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(12, -6), new Vector2(0, 24));

        hpValueText = CreateText("ValueHP", hpBarRoot.transform, "3 / 3", 20, Color.white, TextAlignmentOptions.Right);
        SetAnchors(hpValueText.rectTransform, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -6), new Vector2(0, 24));

        hpSegments = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject seg = new GameObject($"HPSeg_{i}");
            seg.transform.SetParent(hpBarRoot.transform, false);
            Image img = seg.AddComponent<Image>();
            img.color = ColCrimson;
            img.raycastTarget = false;
            RectTransform srt = img.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 0f);
            srt.anchoredPosition = new Vector2(12f + i * 86f, 10f);
            srt.sizeDelta = new Vector2(80f, 18f);
            hpSegments[i] = img;
        }
    }

    private void BuildPromptPill()
    {
        promptRoot = CreatePanel("InteractPrompt", rootCanvas.transform, new Vector2(460f, 46f), ColSlateTeal, ColStoneBorder);
        RectTransform rt = promptRoot.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 224f);

        promptText = CreateText("PromptText", promptRoot.transform, "[E] Inspect", 22, Color.white, TextAlignmentOptions.Center);
        StretchFull(promptText.rectTransform, 10f, 4f);
        promptRoot.SetActive(false);
    }

    private void BuildBossDomainHUD()
    {
        bossHudRoot = CreatePanel("BossDomainHUD", rootCanvas.transform, new Vector2(560f, 64f), ColCharcoal, ColStoneBorder);
        RectTransform rt = bossHudRoot.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -22f);

        TMP_Text title = CreateText("BossTitle", bossHudRoot.transform, "NIGHTMARE CORRIDOR — REACH ROOM 403", 18, ColMutedStone, TextAlignmentOptions.Center);
        SetAnchors(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(0, 24));

        GameObject track = new GameObject("ProgressTrack");
        track.transform.SetParent(bossHudRoot.transform, false);
        Image trackImg = track.AddComponent<Image>();
        trackImg.color = new Color(0.05f, 0.04f, 0.05f, 1f);
        trackImg.raycastTarget = false;
        SetAnchors(trackImg.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(-32, 16));

        GameObject fill = new GameObject("ProgressFill");
        fill.transform.SetParent(track.transform, false);
        bossProgressFill = fill.AddComponent<Image>();
        bossProgressFill.sprite = Floor4PixelSpriteFactory.GetWhiteSquare();
        bossProgressFill.type = Image.Type.Filled;
        bossProgressFill.fillMethod = Image.FillMethod.Horizontal;
        bossProgressFill.color = ColCrimson;
        bossProgressFill.raycastTarget = false;
        StretchFull(bossProgressFill.rectTransform, 2f, 2f);
        bossHudRoot.SetActive(false);

        // Subtle diegetic evade tutorial cue
        evadeCueRoot = CreatePanel("EvadeCue", rootCanvas.transform, new Vector2(520f, 54f), new Color(0.36f, 0.05f, 0.07f, 0.92f), new Color(0.95f, 0.42f, 0.35f, 1f));
        RectTransform ert = evadeCueRoot.GetComponent<RectTransform>();
        ert.anchorMin = ert.anchorMax = ert.pivot = new Vector2(0.5f, 0f);
        ert.anchoredPosition = new Vector2(0f, 240f);
        evadeCueText = CreateText("EvadeCueText", evadeCueRoot.transform, "[A] STEP BACK TO EVADE!", 26, Color.white, TextAlignmentOptions.Center);
        StretchFull(evadeCueText.rectTransform, 10f, 4f);
        evadeCueRoot.SetActive(false);

        // Checkpoint toast
        toastRoot = CreatePanel("ToastBanner", rootCanvas.transform, new Vector2(360f, 44f), ColSlateTeal, ColStoneBorder);
        RectTransform trt = toastRoot.GetComponent<RectTransform>();
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 1f);
        trt.anchoredPosition = new Vector2(0f, -98f);
        toastText = CreateText("ToastText", toastRoot.transform, "CHECKPOINT REACHED", 20, new Color(0.92f, 0.86f, 0.65f, 1f), TextAlignmentOptions.Center);
        StretchFull(toastText.rectTransform, 8f, 4f);
        toastRoot.SetActive(false);
    }

    private void BuildClosetPovOverlay()
    {
        closetPovRoot = new GameObject("ClosetPovOverlay");
        closetPovRoot.transform.SetParent(rootCanvas.transform, false);
        StretchFull(closetPovRoot.AddComponent<RectTransform>(), 0f, 0f);

        // Left wooden closet shutter
        GameObject leftGO = new GameObject("LeftShutter");
        leftGO.transform.SetParent(closetPovRoot.transform, false);
        Image lImg = leftGO.AddComponent<Image>();
        lImg.color = new Color(0.05f, 0.03f, 0.03f, 0.96f);
        lImg.raycastTarget = false;
        leftShutter = lImg.rectTransform;
        leftShutter.anchorMin = new Vector2(0f, 0f);
        leftShutter.anchorMax = new Vector2(0f, 1f);
        leftShutter.pivot = new Vector2(0f, 0.5f);
        leftShutter.anchoredPosition = Vector2.zero;
        leftShutter.sizeDelta = new Vector2(740f, 0f);

        // Right wooden closet shutter
        GameObject rightGO = new GameObject("RightShutter");
        rightGO.transform.SetParent(closetPovRoot.transform, false);
        Image rImg = rightGO.AddComponent<Image>();
        rImg.color = new Color(0.05f, 0.03f, 0.03f, 0.96f);
        rImg.raycastTarget = false;
        rightShutter = rImg.rectTransform;
        rightShutter.anchorMin = new Vector2(1f, 0f);
        rightShutter.anchorMax = new Vector2(1f, 1f);
        rightShutter.pivot = new Vector2(1f, 0.5f);
        rightShutter.anchoredPosition = Vector2.zero;
        rightShutter.sizeDelta = new Vector2(740f, 0f);

        // Center framed Doctor Reveal Portrait Card
        revealCardRoot = CreatePanel("RevealCard", closetPovRoot.transform, new Vector2(460f, 460f), ColCharcoal, ColStoneBorder);
        RectTransform crt = revealCardRoot.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.56f);
        crt.anchoredPosition = Vector2.zero;

        GameObject imgGO = new GameObject("Portrait");
        imgGO.transform.SetParent(revealCardRoot.transform, false);
        revealCardImage = imgGO.AddComponent<Image>();
        revealCardImage.raycastTarget = false;
        SetAnchors(revealCardImage.rectTransform, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.94f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        revealCaptionText = CreateText("Caption", revealCardRoot.transform, "", 20, new Color(0.92f, 0.48f, 0.46f, 1f), TextAlignmentOptions.Center);
        SetAnchors(revealCaptionText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.16f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        revealCardRoot.SetActive(false);

        // Optional Skip button (top-right, uniform 190x52)
        skipReviewBtnRoot = CreateHotelButton("SkipReviewBtn", closetPovRoot.transform, "SKIP >>", new Vector2(190f, 52f), () => onSkipReviewClicked?.Invoke());
        RectTransform skRt = skipReviewBtnRoot.GetComponent<RectTransform>();
        skRt.anchorMin = skRt.anchorMax = skRt.pivot = new Vector2(1f, 1f);
        skRt.anchoredPosition = new Vector2(-24f, -24f);
        skipReviewBtnRoot.SetActive(false);

        closetPovRoot.SetActive(false);
    }

    private void BuildDialogueBox()
    {
        dialogueRoot = new GameObject("OldHotelDialogueBox");
        dialogueRoot.transform.SetParent(rootCanvas.transform, false);
        Image bg = dialogueRoot.AddComponent<Image>();
        if (theme.dialogueBoxSprite != null)
        {
            bg.sprite = theme.dialogueBoxSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }
        else
        {
            bg.color = ColCharcoal;
            Outline ol = dialogueRoot.AddComponent<Outline>();
            ol.effectColor = ColStoneBorder;
            ol.effectDistance = new Vector2(2f, -2f);
        }
        bg.raycastTarget = false;

        RectTransform rt = bg.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 22f);
        rt.sizeDelta = new Vector2(1080f, 190f);

        dialogueSpeakerText = CreateText("Speaker", dialogueRoot.transform, "MIA", 24, new Color(0.86f, 0.72f, 0.44f, 1f), TextAlignmentOptions.Left);
        SetAnchors(dialogueSpeakerText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(-72, 30));

        dialogueBodyText = CreateText("Body", dialogueRoot.transform, "", 24, Color.white, TextAlignmentOptions.TopLeft);
        SetAnchors(dialogueBodyText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(-72, -66));
        dialogueRoot.SetActive(false);
    }

    private void BuildChoiceModal()
    {
        // Dim backdrop
        choiceModalRoot = new GameObject("FinalChoiceModal");
        choiceModalRoot.transform.SetParent(rootCanvas.transform, false);
        Image dim = choiceModalRoot.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.02f, 0.03f, 0.84f);
        StretchFull(dim.rectTransform, 0f, 0f);

        GameObject panel = CreatePanel("ChoicePanel", choiceModalRoot.transform, new Vector2(1100f, 520f), ColCharcoal, ColStoneBorder);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;

        TMP_Text header = CreateText("ChoiceHeader", panel.transform, "THE TRUTH IS IN YOUR HANDS", 34, Color.white, TextAlignmentOptions.Center);
        SetAnchors(header.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(-48, 46));

        TMP_Text sub = CreateText("ChoiceSubtext", panel.transform,
            "I have the neighbor's notes, the broken glasses, and the Doctor's sedative vial. Who can I trust to bring him down?",
            21, ColMutedStone, TextAlignmentOptions.Center);
        SetAnchors(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(-80, 62));

        // Option 1: CALL THE POLICE (Good Ending Path)
        BuildChoiceCard(panel.transform, "ChoiceCard_Police", new Vector2(-262f, -52f),
            "[1]  CALL THE POLICE",
            "Call the authorities from the hotel landline immediately and wait outside at the Entrance with all the evidence. Trust no one inside WoodVine.",
            SelectPoliceChoice);

        // Option 2: GO BACK TO MR. GRAVES (Bad Ending Path)
        BuildChoiceCard(panel.transform, "ChoiceCard_Graves", new Vector2(262f, -52f),
            "[2]  GO BACK TO MR. GRAVES (FLOOR 2)",
            "Run down to Floor 2 and tell Mr. Graves the truth. He knew my parents, unlocked the first clue, and has watched WoodVine for ten years—maybe he can help trap the Doctor.",
            SelectGravesChoice);

        choiceModalRoot.SetActive(false);
    }

    private void BuildChoiceCard(Transform parent, string name, Vector2 pos, string title, string desc, Action onClick)
    {
        GameObject card = CreatePanel(name, parent, new Vector2(490f, 290f), ColSlateTeal, ColStoneBorder);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;

        Button btn = card.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.22f, 1.16f, 1.08f, 1f);
        cb.pressedColor = new Color(0.85f, 0.80f, 0.78f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text tTitle = CreateText("Title", card.transform, title, 23, new Color(0.94f, 0.86f, 0.64f, 1f), TextAlignmentOptions.Center);
        SetAnchors(tTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(-28, 56));

        TMP_Text tDesc = CreateText("Desc", card.transform, desc, 19, Color.white, TextAlignmentOptions.TopLeft);
        SetAnchors(tDesc.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(-36, -110));
    }

    private void BuildFlashAndFadeOverlays()
    {
        GameObject flashGO = new GameObject("ScreenFlash");
        flashGO.transform.SetParent(rootCanvas.transform, false);
        flashOverlay = flashGO.AddComponent<Image>();
        flashOverlay.color = Color.clear;
        flashOverlay.raycastTarget = false;
        StretchFull(flashOverlay.rectTransform, 0f, 0f);
        flashGO.SetActive(false);

        GameObject fadeGO = new GameObject("ScreenFade");
        fadeGO.transform.SetParent(rootCanvas.transform, false);
        fadeOverlay = fadeGO.AddComponent<Image>();
        fadeOverlay.color = Color.clear;
        fadeOverlay.raycastTarget = false;
        StretchFull(fadeOverlay.rectTransform, 0f, 0f);
        fadeGO.SetActive(false);
    }

    // ── Small UI Utility Factories ────────────────────────────────────────────────

    private GameObject CreatePanel(string name, Transform parent, Vector2 size, Color bgColor, Color borderColor)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = bgColor;
        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = borderColor;
        ol.effectDistance = new Vector2(2f, -2f);
        img.rectTransform.sizeDelta = size;
        return go;
    }

    private GameObject CreateHotelButton(string name, Transform parent, string label, Vector2 size, Action onClick)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        if (theme.normalButtonSprite != null)
        {
            img.sprite = theme.normalButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            img.color = ColBrownBtn;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = ColStoneBorder;
            ol.effectDistance = new Vector2(2f, -2f);
        }
        img.rectTransform.sizeDelta = size;

        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text txt = CreateText("Label", go.transform, label, 20, Color.white, TextAlignmentOptions.Center);
        StretchFull(txt.rectTransform, 6f, 4f);
        return go;
    }

    private TMP_Text CreateText(string name, Transform parent, string content, float fontSize, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        if (theme.pixelFont != null) tmp.font = theme.pixelFont;
        return tmp;
    }

    private static void StretchFull(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
