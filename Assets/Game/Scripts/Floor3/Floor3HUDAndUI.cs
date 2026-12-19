using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds and controls Floor 3 HUD and interactive puzzle overlays using the exact same
/// old hotel UI aesthetic as Chapters 1-3:
/// - Pixel font: VCR_OSD_MONO.asset
/// - Dialogue box: dialoguebox.png (1080x190 bottom-centered matching Hospital/Reception/Room2)
/// - Buttons: NormalButton.png (weathered hotel espresso-brown)
/// - Panels: InventoryPanel.png (dark slate-teal hotel frame) & matte hotel charcoal (#171619)
/// - Inventory & Setting panels + top-right buttons come directly from the real UIManager.prefab!
/// </summary>
public class Floor3HUDAndUI : MonoBehaviour
{
    public struct HotelUITheme
    {
        public TMP_FontAsset pixelFont;
        public Sprite dialogueBoxSprite;
        public Sprite normalButtonSprite;
        public Sprite inventoryPanelSprite;
        public Sprite itemSlotSprite;
        public Sprite ghostFamilySprite;
    }

    // Old Hotel UI Palette (matches dialoguebox.png, NormalButton.png, InventoryPanel.png)
    private static readonly Color ColHotelBg = new Color(0.090f, 0.086f, 0.098f, 0.94f);     // #171619 matte charcoal
    private static readonly Color ColHotelSlot = new Color(0.075f, 0.125f, 0.145f, 0.92f);   // #132025 slate-teal interior
    private static readonly Color ColHotelBorder = new Color(0.478f, 0.431f, 0.392f, 0.92f); // #7A6E64 muted dusty stone trim
    private static readonly Color ColHotelButton = new Color(0.204f, 0.161f, 0.133f, 0.96f); // #342922 weathered brown fallback
    private static readonly Color ColCrimson = new Color(0.659f, 0.180f, 0.196f, 1f);        // #A82E32 HP crimson
    private static readonly Color ColCrimsonHi = new Color(0.88f, 0.24f, 0.24f, 1f);
    private static readonly Color ColGreenOk = new Color(0.24f, 0.68f, 0.34f, 1f);
    private static readonly Color ColTextWhite = Color.white;
    private static readonly Color ColTextMuted = new Color(0.74f, 0.72f, 0.70f, 1f);

    private Floor3Controller controller;
    private HotelUITheme theme;
    private Canvas canvas;

    // HUD
    private Image[] hpSegments = new Image[3];
    private TMP_Text hpValueText;
    private int currentHP = 3;
    private Image[] keySlotIcons = new Image[4];
    private TMP_Text[] keySlotLabels = new TMP_Text[4];
    private TMP_Text evidenceCounterText;

    // Contextual Prompt
    private GameObject promptRoot;
    private TMP_Text promptText;

    // Bottom Old Hotel Dialogue Box (matches Hospital/Reception/Room2)
    private GameObject dialogueRoot;
    private TMP_Text dialogueSpeakerText;
    private TMP_Text dialogueText;
    private Coroutine typewriterRoutine;
    private Coroutine dialogueHideRoutine;

    // Hide Overlay
    private GameObject hideOverlayRoot;
    private GameObject wardrobeBarsGroup;
    private GameObject underBedBarsGroup;
    private GameObject wardrobeNoteCard;

    // Ghost Screen Flash
    private Image ghostFlashOverlay;
    private Image ghostFlashSpriteImg;

    // Safe UI
    private GameObject safeModalRoot;
    private TMP_Text[] safeDigitTexts = new TMP_Text[4];
    private TMP_Text safeStatusText;

    // Timeline Board UI
    private GameObject timelineModalRoot;
    private Button[] cardButtons = new Button[4];
    private TMP_Text[] cardButtonTexts = new TMP_Text[4];
    private Image[] cardButtonBgs = new Image[4];
    private Button[] slotButtons = new Button[4];
    private TMP_Text[] slotTexts = new TMP_Text[4];
    private Image[] slotBgs = new Image[4];
    private TMP_Text timelineStatusText;
    private int selectedCardIndex = -1;
    private readonly int[] placedCards = { -1, -1, -1, -1 };

    // Victory UI
    private GameObject victoryRoot;

    public bool IsSafeOpen => safeModalRoot != null && safeModalRoot.activeSelf;
    public bool IsTimelineOpen => timelineModalRoot != null && timelineModalRoot.activeSelf;
    public bool IsVictoryOpen => victoryRoot != null && victoryRoot.activeSelf;
    public bool IsAnyModalOpen => IsSafeOpen || IsTimelineOpen || IsVictoryOpen;

    public void Initialize(Floor3Controller ctrl, HotelUITheme uiTheme)
    {
        controller = ctrl;
        theme = uiTheme;

        BuildCanvas();
        if (HotelHealthHUD.Instance == null) BuildTopRightHealthBar();
        BuildTopLeftKeyTracker();
        BuildPromptBox();
        BuildBottomDialogueBox();
        BuildHideOverlay();
        BuildGhostFlashOverlay(theme.ghostFamilySprite);
        BuildSafeModal();
        BuildTimelineModal();
        BuildVictoryOverlay();
    }

    private void Update()
    {
        if (currentHP == 1 && hpSegments[0] != null)
        {
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
            hpSegments[0].color = Color.Lerp(ColCrimson, ColCrimsonHi, s);
        }
    }

    public void UpdateHealth(int hp, int maxHp)
    {
        if (HotelHealthHUD.Instance != null)
        {
            HotelHealthHUD.Instance.SetHealth(hp, maxHp);
            return;
        }
        currentHP = Mathf.Clamp(hp, 0, 3);
        if (hpValueText != null) hpValueText.text = $"{currentHP} / {Mathf.Max(1, maxHp)}";
        for (int i = 0; i < 3; i++)
        {
            if (hpSegments[i] == null) continue;
            bool filled = i < currentHP;
            hpSegments[i].color = filled ? ColCrimson : new Color(0.16f, 0.15f, 0.16f, 0.9f);
        }
    }

    public void UpdateInventoryDisplay(bool has303Key, bool hasGlasses, bool hasF4Key, bool hasShard3, int evidenceCount, Sprite[] icons)
    {
        bool[] owned = { has303Key, hasGlasses, hasF4Key, hasShard3 };
        string[] names = { "303 Key", "Glasses", "F4 Key", "Shard #3" };

        for (int i = 0; i < 4; i++)
        {
            if (keySlotIcons[i] != null)
            {
                if (icons != null && i < icons.Length && icons[i] != null)
                    keySlotIcons[i].sprite = icons[i];
                keySlotIcons[i].color = owned[i] ? Color.white : new Color(0.4f, 0.4f, 0.42f, 0.25f);
            }
            if (keySlotLabels[i] != null)
            {
                keySlotLabels[i].text = names[i];
                keySlotLabels[i].color = owned[i] ? ColTextWhite : new Color(0.62f, 0.60f, 0.58f, 0.45f);
            }
        }

        if (evidenceCounterText != null)
        {
            evidenceCounterText.text = $"Evidence: {evidenceCount}/4";
        }
    }

    public void SetPrompt(string text)
    {
        if (promptRoot == null) return;
        bool show = !string.IsNullOrEmpty(text) && !IsAnyModalOpen;
        promptRoot.SetActive(show);
        if (show && promptText != null) promptText.text = text;
    }

    public void ShowDialogue(string message, float holdDuration = 4.2f)
    {
        if (dialogueRoot == null || dialogueText == null) return;

        if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);
        if (dialogueHideRoutine != null) StopCoroutine(dialogueHideRoutine);

        dialogueRoot.SetActive(true);
        if (dialogueSpeakerText != null) dialogueSpeakerText.text = "Mia";
        typewriterRoutine = StartCoroutine(TypewriterCoroutine(message, holdDuration));
    }

    private IEnumerator TypewriterCoroutine(string message, float holdDuration)
    {
        dialogueText.text = "";
        for (int i = 0; i < message.Length; i++)
        {
            dialogueText.text += message[i];
            yield return new WaitForSecondsRealtime(0.018f);
        }

        if (holdDuration > 0f)
        {
            dialogueHideRoutine = StartCoroutine(HideDialogueAfter(holdDuration));
        }
    }

    private IEnumerator HideDialogueAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
    }

    public void SetHideOverlay(bool visible, bool isWardrobe)
    {
        if (hideOverlayRoot == null) return;
        hideOverlayRoot.SetActive(visible);
        if (wardrobeBarsGroup != null) wardrobeBarsGroup.SetActive(visible && isWardrobe);
        if (underBedBarsGroup != null) underBedBarsGroup.SetActive(visible && !isWardrobe);
        if (wardrobeNoteCard != null) wardrobeNoteCard.SetActive(visible && isWardrobe);
    }

    public void TriggerGhostScreenFlash(float duration = 0.65f)
    {
        if (ghostFlashOverlay != null)
        {
            StartCoroutine(GhostFlashRoutine(duration));
        }
    }

    private IEnumerator GhostFlashRoutine(float duration)
    {
        ghostFlashOverlay.gameObject.SetActive(true);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float n = t / duration;
            float flicker = Mathf.Sin(n * Mathf.PI) * (0.65f + 0.35f * Mathf.Sin(t * 42f));
            ghostFlashOverlay.color = new Color(0.75f, 0.88f, 0.94f, flicker * 0.42f);
            if (ghostFlashSpriteImg != null)
                ghostFlashSpriteImg.color = new Color(0.85f, 0.95f, 1f, flicker * 0.88f);
            yield return null;
        }
        ghostFlashOverlay.gameObject.SetActive(false);
    }

    // ── SAFE MODAL ───────────────────────────────────────────────────────────
    public void OpenSafeModal(int[] savedDigits)
    {
        if (safeModalRoot == null) return;
        for (int i = 0; i < 4; i++)
        {
            if (safeDigitTexts[i] != null) safeDigitTexts[i].text = savedDigits[i].ToString();
        }
        if (safeStatusText != null)
        {
            safeStatusText.text = "Enter the 4-digit code. Closing preserves digits.";
            safeStatusText.color = ColTextMuted;
        }
        safeModalRoot.SetActive(true);
        if (canvas != null) canvas.sortingOrder = 20;
        SetPrompt(null);
    }

    public void CloseSafeModal()
    {
        if (safeModalRoot != null) safeModalRoot.SetActive(false);
        if (canvas != null && !IsAnyModalOpen) canvas.sortingOrder = -5;
    }

    public void RefreshSafeDigit(int index, int value)
    {
        if (index >= 0 && index < 4 && safeDigitTexts[index] != null)
        {
            safeDigitTexts[index].text = value.ToString();
        }
    }

    public void ShowSafeFeedback(string msg, bool success)
    {
        if (safeStatusText == null) return;
        safeStatusText.text = msg;
        safeStatusText.color = success ? ColGreenOk : ColCrimsonHi;
    }

    // ── TIMELINE BOARD MODAL ─────────────────────────────────────────────────
    public void OpenTimelineModal()
    {
        if (timelineModalRoot == null) return;
        selectedCardIndex = -1;
        RefreshTimelineCardsAndSlots();
        if (timelineStatusText != null)
        {
            timelineStatusText.text = "Order the 4 Memory Cards chronologically (I -> II -> III -> IV), then Confirm.";
            timelineStatusText.color = ColTextMuted;
        }
        timelineModalRoot.SetActive(true);
        if (canvas != null) canvas.sortingOrder = 20;
        SetPrompt(null);
    }

    public void CloseTimelineModal()
    {
        if (timelineModalRoot != null) timelineModalRoot.SetActive(false);
        if (canvas != null && !IsAnyModalOpen) canvas.sortingOrder = -5;
    }

    private void RefreshTimelineCardsAndSlots()
    {
        for (int i = 0; i < 4; i++)
        {
            bool discovered = controller.IsEvidenceDiscovered(i);
            bool revealed = controller.IsEvidenceFlashlightRevealed(i);
            bool alreadyPlaced = Array.IndexOf(placedCards, i) >= 0;

            if (cardButtonTexts[i] != null)
            {
                if (!discovered)
                    cardButtonTexts[i].text = $"Note #{i + 1}\n<size=12>(Search Room 303)</size>";
                else
                    cardButtonTexts[i].text = controller.GetEvidenceCardSummary(i, revealed);
            }

            if (cardButtons[i] != null)
                cardButtons[i].interactable = discovered && !alreadyPlaced;

            if (cardButtonBgs[i] != null)
            {
                if (!discovered) cardButtonBgs[i].color = new Color(0.10f, 0.10f, 0.11f, 0.65f);
                else if (alreadyPlaced) cardButtonBgs[i].color = new Color(0.14f, 0.16f, 0.18f, 0.55f);
                else if (selectedCardIndex == i) cardButtonBgs[i].color = new Color(0.28f, 0.34f, 0.38f, 0.96f);
                else cardButtonBgs[i].color = ColHotelSlot;
            }
        }

        string[] numerals = { "I", "II", "III", "IV" };
        for (int s = 0; s < 4; s++)
        {
            int cardIdx = placedCards[s];
            if (slotTexts[s] != null)
            {
                if (cardIdx < 0)
                    slotTexts[s].text = $"SLOT {numerals[s]}\n<size=12>[ Empty ]</size>";
                else
                    slotTexts[s].text = $"SLOT {numerals[s]}\n{controller.GetEvidenceShortTitle(cardIdx, controller.IsEvidenceFlashlightRevealed(cardIdx))}";
            }
            if (slotBgs[s] != null)
            {
                slotBgs[s].color = cardIdx >= 0 ? new Color(0.16f, 0.24f, 0.27f, 0.96f) : ColHotelBg;
            }
        }
    }

    private void OnTimelineCardClicked(int cardIndex)
    {
        controller.Audio?.PlaySafeClick();
        selectedCardIndex = cardIndex;

        for (int s = 0; s < 4; s++)
        {
            if (placedCards[s] < 0)
            {
                placedCards[s] = cardIndex;
                selectedCardIndex = -1;
                RefreshTimelineCardsAndSlots();
                return;
            }
        }
        RefreshTimelineCardsAndSlots();
    }

    private void OnTimelineSlotClicked(int slotIndex)
    {
        controller.Audio?.PlaySafeClick();
        if (selectedCardIndex >= 0)
        {
            placedCards[slotIndex] = selectedCardIndex;
            selectedCardIndex = -1;
        }
        else if (placedCards[slotIndex] >= 0)
        {
            placedCards[slotIndex] = -1;
        }
        RefreshTimelineCardsAndSlots();
    }

    private void OnTimelineConfirmClicked()
    {
        for (int s = 0; s < 4; s++)
        {
            if (placedCards[s] < 0)
            {
                if (timelineStatusText != null)
                {
                    timelineStatusText.text = "Fill all 4 timeline slots before confirming.";
                    timelineStatusText.color = ColCrimsonHi;
                }
                return;
            }
        }

        bool allCorrect = true;
        bool[] slotCorrect = new bool[4];
        for (int s = 0; s < 4; s++)
        {
            slotCorrect[s] = placedCards[s] == s;
            if (!slotCorrect[s]) allCorrect = false;
        }

        if (allCorrect)
        {
            for (int s = 0; s < 4; s++)
                if (slotBgs[s] != null) slotBgs[s].color = ColGreenOk;

            if (timelineStatusText != null)
            {
                timelineStatusText.text = "The hidden desk drawer clicks open!";
                timelineStatusText.color = ColGreenOk;
            }
            controller.OnTimelineSolved();
        }
        else
        {
            StartCoroutine(FlashTimelineFeedbackRoutine(slotCorrect));
            controller.OnTimelineWrongOrder();
        }
    }

    private IEnumerator FlashTimelineFeedbackRoutine(bool[] slotCorrect)
    {
        if (timelineStatusText != null)
        {
            timelineStatusText.text = "Wrong sequence! The whispers grow louder...";
            timelineStatusText.color = ColCrimsonHi;
        }

        for (int s = 0; s < 4; s++)
        {
            if (slotBgs[s] != null)
                slotBgs[s].color = slotCorrect[s] ? ColGreenOk : ColCrimsonHi;
        }

        yield return new WaitForSecondsRealtime(0.75f);
        RefreshTimelineCardsAndSlots();
    }

    // ── VICTORY OVERLAY ──────────────────────────────────────────────────────
    public void ShowVictoryScreen()
    {
        CloseSafeModal();
        CloseTimelineModal();
        SetHideOverlay(false, false);
        SetPrompt(null);
        if (victoryRoot != null) victoryRoot.SetActive(true);
        if (canvas != null) canvas.sortingOrder = 30;
    }

    // ── UI BUILDERS (OLD HOTEL STYLE + VCR_OSD_MONO PIXEL FONT) ─────────────
    private void BuildCanvas()
    {
        GameObject cgo = new GameObject("Floor3_HUD_Canvas");
        cgo.transform.SetParent(transform, false);

        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5; // Below UIManager (0) so Setting & Inventory panels render cleanly on top

        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        cgo.AddComponent<GraphicRaycaster>();
    }

    private void BuildTopRightHealthBar()
    {
        // Positioned at Top-Right directly above UIManager's SettingButton (-24,-104) & InventoryButton (-228,-104)
        RectTransform root = CreateHotelBox("Floor3_HealthHUD", canvas.transform, ColHotelBg, ColHotelBorder);
        root.anchorMin = new Vector2(1f, 1f);
        root.anchorMax = new Vector2(1f, 1f);
        root.pivot = new Vector2(1f, 1f);
        root.anchoredPosition = new Vector2(-24f, -20f);
        root.sizeDelta = new Vector2(280f, 72f);

        TMP_Text label = CreateText("LabelHP", root, "HP", 18, TextAlignmentOptions.Left, ColTextWhite, FontStyles.Normal);
        label.rectTransform.anchorMin = new Vector2(0f, 1f);
        label.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        label.rectTransform.pivot = new Vector2(0f, 1f);
        label.rectTransform.anchoredPosition = new Vector2(14f, -7f);
        label.rectTransform.sizeDelta = new Vector2(100f, 24f);

        hpValueText = CreateText("ValueHP", root, "3 / 3", 18, TextAlignmentOptions.Right, ColTextWhite, FontStyles.Normal);
        hpValueText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        hpValueText.rectTransform.anchorMax = new Vector2(1f, 1f);
        hpValueText.rectTransform.pivot = new Vector2(1f, 1f);
        hpValueText.rectTransform.anchoredPosition = new Vector2(-14f, -7f);
        hpValueText.rectTransform.sizeDelta = new Vector2(100f, 24f);

        for (int i = 0; i < 3; i++)
        {
            GameObject segObj = new GameObject($"HP_Seg_{i}");
            segObj.transform.SetParent(root, false);
            Image seg = segObj.AddComponent<Image>();
            seg.color = ColCrimson;
            seg.raycastTarget = false;
            Outline ol = segObj.AddComponent<Outline>();
            ol.effectColor = new Color(0.05f, 0.05f, 0.06f, 1f);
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

    private void BuildTopLeftKeyTracker()
    {
        // Compact hotel-styled Floor 3 key & evidence bar matching dialoguebox.png & Itemslot.png
        RectTransform root = CreateHotelBox("Floor3_KeyTrackerHUD", canvas.transform, ColHotelBg, ColHotelBorder);
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = new Vector2(24f, -20f);
        root.sizeDelta = new Vector2(364f, 114f);

        TMP_Text title = CreateText("InvTitle", root, "FLOOR 3 KEYS", 15, TextAlignmentOptions.Left, ColTextWhite, FontStyles.Normal);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(0.55f, 1f);
        title.rectTransform.pivot = new Vector2(0f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(12f, -6f);
        title.rectTransform.sizeDelta = new Vector2(170f, 22f);

        evidenceCounterText = CreateText("EvidenceCounter", root, "Evidence: 0/4", 15, TextAlignmentOptions.Right, ColTextMuted, FontStyles.Normal);
        evidenceCounterText.rectTransform.anchorMin = new Vector2(0.45f, 1f);
        evidenceCounterText.rectTransform.anchorMax = new Vector2(1f, 1f);
        evidenceCounterText.rectTransform.pivot = new Vector2(1f, 1f);
        evidenceCounterText.rectTransform.anchoredPosition = new Vector2(-12f, -6f);
        evidenceCounterText.rectTransform.sizeDelta = new Vector2(170f, 22f);

        for (int i = 0; i < 4; i++)
        {
            GameObject slotGO = new GameObject($"KeySlot_{i}");
            slotGO.transform.SetParent(root, false);
            Image slotBg = slotGO.AddComponent<Image>();
            if (theme.itemSlotSprite != null)
            {
                slotBg.sprite = theme.itemSlotSprite;
                slotBg.color = Color.white;
            }
            else
            {
                slotBg.color = ColHotelSlot;
            }
            slotBg.raycastTarget = false;

            RectTransform slot = slotBg.rectTransform;
            slot.anchorMin = new Vector2(0f, 0f);
            slot.anchorMax = new Vector2(0f, 0f);
            slot.pivot = new Vector2(0f, 0f);
            slot.anchoredPosition = new Vector2(12f + i * 86f, 10f);
            slot.sizeDelta = new Vector2(78f, 74f);

            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(slot, false);
            Image icon = iconObj.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = new Color(0.4f, 0.4f, 0.42f, 0.25f);
            RectTransform irt = icon.rectTransform;
            irt.anchorMin = new Vector2(0.5f, 1f);
            irt.anchorMax = new Vector2(0.5f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.anchoredPosition = new Vector2(0f, -6f);
            irt.sizeDelta = new Vector2(42f, 42f);
            keySlotIcons[i] = icon;

            TMP_Text lbl = CreateText("Label", slot, "", 12, TextAlignmentOptions.Center, ColTextMuted, FontStyles.Normal);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            lbl.rectTransform.sizeDelta = new Vector2(0f, 18f);
            keySlotLabels[i] = lbl;
        }
    }

    private void BuildPromptBox()
    {
        RectTransform rt = CreateHotelBox("Floor3_InteractPrompt", canvas.transform, ColHotelBg, ColHotelBorder);
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 228f);
        rt.sizeDelta = new Vector2(380f, 44f);

        promptText = CreateText("PromptLabel", rt, "[E] Inspect", 20, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Normal);
        StretchFull(promptText.rectTransform, 8f);
        promptRoot = rt.gameObject;
        promptRoot.SetActive(false);
    }

    private void BuildBottomDialogueBox()
    {
        // Exact same dialoguebox.png sprite + 1080x190 size & bottom position as HospitalScene, Reception, and Room2!
        GameObject go = new GameObject("Floor3_DialogueBox");
        go.transform.SetParent(canvas.transform, false);
        Image bg = go.AddComponent<Image>();
        if (theme.dialogueBoxSprite != null)
        {
            bg.sprite = theme.dialogueBoxSprite;
            bg.color = Color.white;
        }
        else
        {
            bg.color = ColHotelBg;
        }
        bg.raycastTarget = false;

        RectTransform rt = bg.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 28f);
        rt.sizeDelta = new Vector2(1080f, 190f);

        dialogueSpeakerText = CreateText("NameText", rt, "Mia", 28, TextAlignmentOptions.Left, ColTextWhite, FontStyles.Bold);
        dialogueSpeakerText.rectTransform.anchorMin = new Vector2(0f, 1f);
        dialogueSpeakerText.rectTransform.anchorMax = new Vector2(0f, 1f);
        dialogueSpeakerText.rectTransform.pivot = new Vector2(0f, 1f);
        dialogueSpeakerText.rectTransform.anchoredPosition = new Vector2(36f, -14f);
        dialogueSpeakerText.rectTransform.sizeDelta = new Vector2(360f, 40f);

        dialogueText = CreateText("DialogueText", rt, "", 24, TextAlignmentOptions.MidlineLeft, ColTextWhite, FontStyles.Normal);
        dialogueText.rectTransform.anchorMin = Vector2.zero;
        dialogueText.rectTransform.anchorMax = Vector2.one;
        dialogueText.rectTransform.offsetMin = new Vector2(36f, 22f);
        dialogueText.rectTransform.offsetMax = new Vector2(-36f, -58f);
        dialogueText.textWrappingMode = TextWrappingModes.Normal;

        dialogueRoot = go;
        dialogueRoot.SetActive(false);
    }

    private void BuildHideOverlay()
    {
        GameObject root = new GameObject("Floor3_HideOverlay");
        root.transform.SetParent(canvas.transform, false);
        RectTransform rrt = root.AddComponent<RectTransform>();
        StretchFull(rrt, 0f);
        root.transform.SetAsFirstSibling();

        wardrobeBarsGroup = new GameObject("WardrobeSlits");
        wardrobeBarsGroup.transform.SetParent(root.transform, false);
        RectTransform wrt = wardrobeBarsGroup.AddComponent<RectTransform>();
        StretchFull(wrt, 0f);

        CreateSolidBox(wrt, "LeftDoor", new Vector2(0f, 0f), new Vector2(0.39f, 1f), new Color(0.05f, 0.03f, 0.03f, 0.96f));
        CreateSolidBox(wrt, "RightDoor", new Vector2(0.61f, 0f), new Vector2(1f, 1f), new Color(0.05f, 0.03f, 0.03f, 0.96f));
        CreateSolidBox(wrt, "TopFrame", new Vector2(0.39f, 0.78f), new Vector2(0.61f, 1f), new Color(0.04f, 0.025f, 0.025f, 0.94f));
        CreateSolidBox(wrt, "BottomFrame", new Vector2(0.39f, 0f), new Vector2(0.61f, 0.22f), new Color(0.04f, 0.025f, 0.025f, 0.94f));

        RectTransform noteRt = CreateHotelBox("HiddenWardrobeNote", root.transform, ColHotelBg, ColHotelBorder);
        noteRt.anchorMin = new Vector2(0f, 0.5f);
        noteRt.anchorMax = new Vector2(0f, 0.5f);
        noteRt.pivot = new Vector2(0f, 0.5f);
        noteRt.anchoredPosition = new Vector2(40f, 0f);
        noteRt.sizeDelta = new Vector2(490f, 235f);

        TMP_Text noteTxt = CreateText(
            "ScratchedNoteText",
            noteRt,
            "SCRATCHED INSIDE WARDROBE:\n\n\"He wears glasses. He came down from Floor 4 when the clock stopped...\nCombine the circled day and the stopped hour.\"\n\n<size=15><color=#B8B0A8>[Press E/F to exit - keep flashlight OFF]</color></size>",
            18,
            TextAlignmentOptions.TopLeft,
            ColTextWhite,
            FontStyles.Normal);
        StretchFull(noteTxt.rectTransform, 18f);
        noteTxt.textWrappingMode = TextWrappingModes.Normal;
        wardrobeNoteCard = noteRt.gameObject;

        underBedBarsGroup = new GameObject("UnderBedFrame");
        underBedBarsGroup.transform.SetParent(root.transform, false);
        RectTransform brt = underBedBarsGroup.AddComponent<RectTransform>();
        StretchFull(brt, 0f);

        CreateSolidBox(brt, "TopMattress", new Vector2(0f, 0.58f), new Vector2(1f, 1f), new Color(0.04f, 0.03f, 0.04f, 0.96f));
        CreateSolidBox(brt, "BottomFloor", new Vector2(0f, 0f), new Vector2(1f, 0.14f), new Color(0.03f, 0.025f, 0.03f, 0.92f));
        TMP_Text bedHint = CreateText("BedHint", brt, "Hiding under the bed... [E/F to crawl out - keep flashlight OFF]", 20, TextAlignmentOptions.Center, ColTextMuted, FontStyles.Normal);
        bedHint.rectTransform.anchorMin = new Vector2(0.5f, 0.68f);
        bedHint.rectTransform.anchorMax = new Vector2(0.5f, 0.68f);
        bedHint.rectTransform.sizeDelta = new Vector2(820f, 40f);

        hideOverlayRoot = root;
        hideOverlayRoot.SetActive(false);
    }

    private void BuildGhostFlashOverlay(Sprite ghostSprite)
    {
        GameObject go = new GameObject("GhostFlashOverlay");
        go.transform.SetParent(canvas.transform, false);
        ghostFlashOverlay = go.AddComponent<Image>();
        ghostFlashOverlay.color = new Color(0.75f, 0.88f, 0.94f, 0f);
        ghostFlashOverlay.raycastTarget = false;
        StretchFull(ghostFlashOverlay.rectTransform, 0f);

        if (ghostSprite != null)
        {
            GameObject sgo = new GameObject("GhostFamilySilhouette");
            sgo.transform.SetParent(go.transform, false);
            ghostFlashSpriteImg = sgo.AddComponent<Image>();
            ghostFlashSpriteImg.sprite = ghostSprite;
            ghostFlashSpriteImg.preserveAspect = true;
            ghostFlashSpriteImg.raycastTarget = false;
            RectTransform srt = ghostFlashSpriteImg.rectTransform;
            srt.anchorMin = new Vector2(0.5f, 0.5f);
            srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(460f, 340f);
        }

        go.SetActive(false);
    }

    private void BuildSafeModal()
    {
        GameObject dimmer = CreateModalBackdrop("Floor3_SafeModal");
        RectTransform panel = CreateHotelModalPanel("SafePanel", dimmer.transform, new Vector2(640f, 450f));

        TMP_Text title = CreateText("SafeTitle", panel, "ROOM 301 - 4-DIGIT SAFE", 24, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Bold);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -34f);
        title.rectTransform.sizeDelta = new Vector2(0f, 36f);

        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            float x = -165f + i * 110f;

            CreateHotelButton($"Up_{i}", panel, "+", new Vector2(x, 66f), new Vector2(78f, 44f), () => controller.StepSafeDigit(idx, +1));

            RectTransform box = CreateHotelBox($"DigitBox_{i}", panel, ColHotelBg, ColHotelBorder);
            box.anchorMin = new Vector2(0.5f, 0.5f);
            box.anchorMax = new Vector2(0.5f, 0.5f);
            box.anchoredPosition = new Vector2(x, 4f);
            box.sizeDelta = new Vector2(78f, 68f);

            safeDigitTexts[i] = CreateText($"Digit_{i}", box, "0", 36, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Bold);
            StretchFull(safeDigitTexts[i].rectTransform, 4f);

            CreateHotelButton($"Down_{i}", panel, "-", new Vector2(x, -58f), new Vector2(78f, 44f), () => controller.StepSafeDigit(idx, -1));
        }

        safeStatusText = CreateText("SafeStatus", panel, "", 16, TextAlignmentOptions.Center, ColTextMuted, FontStyles.Normal);
        safeStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
        safeStatusText.rectTransform.anchorMax = new Vector2(1f, 0f);
        safeStatusText.rectTransform.pivot = new Vector2(0.5f, 0f);
        safeStatusText.rectTransform.anchoredPosition = new Vector2(0f, 92f);
        safeStatusText.rectTransform.sizeDelta = new Vector2(-48f, 36f);

        CreateHotelButton("SafeConfirmBtn", panel, "UNLOCK", new Vector2(-105f, -162f), new Vector2(190f, 52f), () => controller.SubmitSafeCode());
        CreateHotelButton("SafeCloseBtn", panel, "CLOSE", new Vector2(105f, -162f), new Vector2(190f, 52f), () => controller.CloseActiveModal());

        safeModalRoot = dimmer;
        safeModalRoot.SetActive(false);
    }

    private void BuildTimelineModal()
    {
        GameObject dimmer = CreateModalBackdrop("Floor3_TimelineModal");
        RectTransform panel = CreateHotelModalPanel("TimelinePanel", dimmer.transform, new Vector2(1120f, 680f));

        TMP_Text title = CreateText("BoardTitle", panel, "ROOM 303 - MEMORY TIMELINE", 26, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Bold);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -32f);
        title.rectTransform.sizeDelta = new Vector2(0f, 36f);

        TMP_Text sub1 = CreateText("SlotsHdr", panel, "TIMELINE SLOTS (Click to place or clear)", 16, TextAlignmentOptions.Center, ColTextMuted, FontStyles.Normal);
        sub1.rectTransform.anchorMin = new Vector2(0f, 1f);
        sub1.rectTransform.anchorMax = new Vector2(1f, 1f);
        sub1.rectTransform.pivot = new Vector2(0.5f, 1f);
        sub1.rectTransform.anchoredPosition = new Vector2(0f, -76f);
        sub1.rectTransform.sizeDelta = new Vector2(0f, 24f);

        for (int s = 0; s < 4; s++)
        {
            int slotIdx = s;
            float x = -360f + s * 240f;
            Button btn = CreateSolidCardButton($"SlotBtn_{s}", panel, "", new Vector2(x, 152f), new Vector2(220f, 128f), ColHotelBg, () => OnTimelineSlotClicked(slotIdx));
            slotButtons[s] = btn;
            slotBgs[s] = btn.GetComponent<Image>();
            slotTexts[s] = btn.GetComponentInChildren<TMP_Text>();
            slotTexts[s].fontSize = 16;
            slotTexts[s].textWrappingMode = TextWrappingModes.Normal;
        }

        TMP_Text sub2 = CreateText("CardsHdr", panel, "EVIDENCE CARDS (Click a card to place)", 16, TextAlignmentOptions.Center, ColTextMuted, FontStyles.Normal);
        sub2.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        sub2.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        sub2.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        sub2.rectTransform.anchoredPosition = new Vector2(0f, 48f);
        sub2.rectTransform.sizeDelta = new Vector2(0f, 24f);

        int[] visualOrder = { 1, 3, 0, 2 };
        for (int col = 0; col < 4; col++)
        {
            int cardIdx = visualOrder[col];
            float x = -360f + col * 240f;
            Button btn = CreateSolidCardButton($"CardBtn_{cardIdx}", panel, "", new Vector2(x, -68f), new Vector2(220f, 172f), ColHotelSlot, () => OnTimelineCardClicked(cardIdx));
            cardButtons[cardIdx] = btn;
            cardButtonBgs[cardIdx] = btn.GetComponent<Image>();
            cardButtonTexts[cardIdx] = btn.GetComponentInChildren<TMP_Text>();
            cardButtonTexts[cardIdx].fontSize = 14;
            cardButtonTexts[cardIdx].textWrappingMode = TextWrappingModes.Normal;
            StretchFull(cardButtonTexts[cardIdx].rectTransform, 10f);
        }

        timelineStatusText = CreateText("TimelineStatus", panel, "", 16, TextAlignmentOptions.Center, ColTextMuted, FontStyles.Normal);
        timelineStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
        timelineStatusText.rectTransform.anchorMax = new Vector2(1f, 0f);
        timelineStatusText.rectTransform.pivot = new Vector2(0.5f, 0f);
        timelineStatusText.rectTransform.anchoredPosition = new Vector2(0f, 92f);
        timelineStatusText.rectTransform.sizeDelta = new Vector2(-60f, 36f);

        CreateHotelButton("TimelineConfirmBtn", panel, "CONFIRM", new Vector2(-110f, -276f), new Vector2(190f, 52f), OnTimelineConfirmClicked);
        CreateHotelButton("TimelineCloseBtn", panel, "CLOSE", new Vector2(110f, -276f), new Vector2(190f, 52f), () => controller.CloseActiveModal());

        timelineModalRoot = dimmer;
        timelineModalRoot.SetActive(false);
    }

    private void BuildVictoryOverlay()
    {
        GameObject dimmer = CreateModalBackdrop("Floor3_VictoryOverlay");
        RectTransform panel = CreateHotelModalPanel("VictoryPanel", dimmer.transform, new Vector2(780f, 390f));

        TMP_Text header = CreateText("VictoryTitle", panel, "CHAPTER 4 COMPLETE", 34, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Bold);
        header.rectTransform.anchorMin = new Vector2(0f, 1f);
        header.rectTransform.anchorMax = new Vector2(1f, 1f);
        header.rectTransform.pivot = new Vector2(0.5f, 1f);
        header.rectTransform.anchoredPosition = new Vector2(0f, -48f);
        header.rectTransform.sizeDelta = new Vector2(0f, 46f);

        TMP_Text sub = CreateText(
            "VictorySub",
            panel,
            "Ascending to Floor 4: Mia's Home\n\n<size=18><color=#C8C2BC>Memory Shard #3 recovered. The truth behind the night of the 14th awaits upstairs...</color></size>",
            22,
            TextAlignmentOptions.Center,
            ColTextWhite,
            FontStyles.Normal);
        sub.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        sub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        sub.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        sub.rectTransform.anchoredPosition = new Vector2(0f, 6f);
        sub.rectTransform.sizeDelta = new Vector2(-80f, 130f);
        sub.textWrappingMode = TextWrappingModes.Normal;

        CreateHotelButton("ProceedFloor4Btn", panel, "FLOOR 4", new Vector2(-215f, -126f), new Vector2(190f, 52f), () => controller.ProceedToFloor4());
        CreateHotelButton("RestartFloor3Btn", panel, "RESTART", new Vector2(0f, -126f), new Vector2(190f, 52f), () => controller.RestartFloor3());
        CreateHotelButton("MainMenuBtn", panel, "MAIN MENU", new Vector2(215f, -126f), new Vector2(190f, 52f), () => controller.ReturnToMainMenu());

        victoryRoot = dimmer;
        victoryRoot.SetActive(false);
    }

    // ── PRIMITIVE OLD-HOTEL UI HELPERS ───────────────────────────────────────
    private GameObject CreateModalBackdrop(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(canvas.transform, false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.72f);
        StretchFull(img.rectTransform, 0f);
        return go;
    }

    private RectTransform CreateHotelModalPanel(string name, Transform parent, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        if (theme.inventoryPanelSprite != null)
        {
            img.sprite = theme.inventoryPanelSprite;
            img.color = Color.white;
        }
        else
        {
            img.color = ColHotelBg;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = ColHotelBorder;
            ol.effectDistance = new Vector2(2f, -2f);
        }
        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        return rt;
    }

    private static RectTransform CreateHotelBox(string name, Transform parent, Color bgColor, Color borderColor)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = bgColor;
        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = borderColor;
        ol.effectDistance = new Vector2(2f, -2f);
        return img.rectTransform;
    }

    private static void CreateSolidBox(Transform parent, string name, Vector2 minAnchor, Vector2 maxAnchor, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = minAnchor;
        rt.anchorMax = maxAnchor;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private TMP_Text CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions align, Color color, FontStyles style)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (theme.pixelFont != null) tmp.font = theme.pixelFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.raycastTarget = false;
        return tmp;
    }

    private Button CreateHotelButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, Action onClick)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        if (theme.normalButtonSprite != null)
        {
            img.sprite = theme.normalButtonSprite;
            img.color = Color.white;
        }
        else
        {
            img.color = ColHotelButton;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = ColHotelBorder;
            ol.effectDistance = new Vector2(2f, -2f);
        }

        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text txt = CreateText("Label", rt, label, 20, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Normal);
        StretchFull(txt.rectTransform, 6f);
        return btn;
    }

    private Button CreateSolidCardButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Action onClick)
    {
        RectTransform rt = CreateHotelBox(name, parent, bgColor, ColHotelBorder);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text txt = CreateText("Label", rt, label, 16, TextAlignmentOptions.Center, ColTextWhite, FontStyles.Normal);
        StretchFull(txt.rectTransform, 8f);
        return btn;
    }

    private static void StretchFull(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(pad, pad);
        rt.offsetMax = new Vector2(-pad, -pad);
    }
}
