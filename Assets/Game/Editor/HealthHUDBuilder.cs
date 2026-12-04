using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HealthHUDBuilder
{
    private const string UIManagerPrefabPath = "Assets/Game/Prefabs/UIManager.prefab";
    private const string WhiteSquarePath = "Assets/Game/Palettes/Square.png";
    private const string RetroFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/VCR_OSD_MONO.asset";
    private const int UILayer = 5;

    [MenuItem("Tools/UI/Build HealthHUD (Steps 2.2 - 2.4)")]
    public static void BuildHealthHUD()
    {
        PrefabStage currentStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (currentStage != null && currentStage.assetPath == UIManagerPrefabPath)
        {
            BuildInsideRoot(currentStage.prefabContentsRoot, recordUndo: true);
            EditorSceneManager.MarkSceneDirty(currentStage.scene);
            Debug.Log("[HealthHUDBuilder] Built HealthHUD inside currently open UIManager Prefab Stage. Press Ctrl+S to save.");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(UIManagerPrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[HealthHUDBuilder] Could not load prefab at '{UIManagerPrefabPath}'.");
            return;
        }

        try
        {
            BuildInsideRoot(prefabRoot, recordUndo: false);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, UIManagerPrefabPath);
            Debug.Log($"[HealthHUDBuilder] Built and saved HealthHUD directly into '{UIManagerPrefabPath}'.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void BuildInsideRoot(GameObject uiManagerRoot, bool recordUndo)
    {
        Transform uiCanvasTransform = uiManagerRoot.transform.Find("Ui");
        if (uiCanvasTransform == null)
        {
            Debug.LogError("[HealthHUDBuilder] Child Canvas 'Ui' not found under UIManager.");
            return;
        }

        // Ensure CanvasScaler Match = 0.5 on Ui
        if (uiCanvasTransform.TryGetComponent<UnityEngine.UI.CanvasScaler>(out var scaler))
        {
            if (recordUndo) Undo.RecordObject(scaler, "Set CanvasScaler Match");
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        // Reuse existing HealthHUD (from Step 2.1) or create it if not yet present
        Transform existingHud = uiCanvasTransform.Find("HealthHUD");
        GameObject healthHudObj;
        RectTransform healthHudRt;
        if (existingHud != null)
        {
            healthHudObj = existingHud.gameObject;
            healthHudRt = existingHud as RectTransform ?? healthHudObj.AddComponent<RectTransform>();
        }
        else
        {
            healthHudObj = CreateUIObject("HealthHUD", uiCanvasTransform, recordUndo, out healthHudRt);
            healthHudRt.anchorMin = Vector2.one;
            healthHudRt.anchorMax = Vector2.one;
            healthHudRt.pivot = Vector2.one;
            healthHudRt.anchoredPosition = new Vector2(-32f, -24f);
            healthHudRt.sizeDelta = new Vector2(280f, 64f);
        }

        // Remove previous managed children so re-running stays clean with zero duplicates
        RemoveChildIfExists(healthHudObj.transform, "FrameBG", recordUndo);
        RemoveChildIfExists(healthHudObj.transform, "HeaderRow", recordUndo);
        RemoveChildIfExists(healthHudObj.transform, "BarTrack", recordUndo);

        Sprite whiteSprite = LoadWhiteSquareSprite();
        TMP_FontAsset retroFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RetroFontPath);

        // ── Bước 2.2: FrameBG ────────────────────────────────────────────
        GameObject frameObj = CreateUIObject("FrameBG", healthHudObj.transform, recordUndo, out RectTransform frameRt);
        SetStretch(frameRt, 0f);
        var frameImg = frameObj.AddComponent<UnityEngine.UI.Image>();
        frameImg.color = HexColor("#261D20", 235);
        frameImg.raycastTarget = false;

        var outline = frameObj.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = HexColor("#5A5A62", 255);
        outline.effectDistance = new Vector2(2f, -2f);

        // ── Bước 2.3: HeaderRow (LabelHP + ValueText) ───────────────────
        GameObject headerObj = CreateUIObject("HeaderRow", healthHudObj.transform, recordUndo, out RectTransform headerRt);
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0.5f, 1f);
        headerRt.offsetMin = new Vector2(12f, -30f); // Left = 12, Height = 24 below Y = -6
        headerRt.offsetMax = new Vector2(-12f, -6f); // Right = 12, Top = -6

        GameObject labelObj = CreateUIObject("LabelHP", headerObj.transform, recordUndo, out RectTransform labelRt);
        labelRt.anchorMin = new Vector2(0f, 0f);
        labelRt.anchorMax = new Vector2(0f, 1f);
        labelRt.pivot = new Vector2(0f, 0.5f);
        labelRt.offsetMin = new Vector2(0f, 0f);
        labelRt.offsetMax = new Vector2(80f, 0f);
        var labelTmp = labelObj.AddComponent<TextMeshProUGUI>();
        labelTmp.text = "HP";
        labelTmp.fontSize = 18f;
        labelTmp.fontStyle = FontStyles.Bold;
        labelTmp.color = HexColor("#B89A52", 255);
        labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
        labelTmp.raycastTarget = false;
        if (retroFont != null) labelTmp.font = retroFont;

        GameObject valueObj = CreateUIObject("ValueText", headerObj.transform, recordUndo, out RectTransform valueRt);
        valueRt.anchorMin = new Vector2(1f, 0f);
        valueRt.anchorMax = new Vector2(1f, 1f);
        valueRt.pivot = new Vector2(1f, 0.5f);
        valueRt.offsetMin = new Vector2(-100f, 0f);
        valueRt.offsetMax = new Vector2(0f, 0f);
        var valueTmp = valueObj.AddComponent<TextMeshProUGUI>();
        valueTmp.text = "3 / 3";
        valueTmp.fontSize = 18f;
        valueTmp.fontStyle = FontStyles.Bold;
        valueTmp.color = HexColor("#F0EAE0", 255);
        valueTmp.alignment = TextAlignmentOptions.MidlineRight;
        valueTmp.raycastTarget = false;
        if (retroFont != null) valueTmp.font = retroFont;

        // ── Bước 2.4: BarTrack (DamageTrail + HealthFill + SegmentTicks) ─
        GameObject trackObj = CreateUIObject("BarTrack", healthHudObj.transform, recordUndo, out RectTransform trackRt);
        trackRt.anchorMin = new Vector2(0f, 0f);
        trackRt.anchorMax = new Vector2(1f, 0f);
        trackRt.pivot = new Vector2(0.5f, 0f);
        trackRt.offsetMin = new Vector2(12f, 10f);  // Left = 12, Bottom = 10
        trackRt.offsetMax = new Vector2(-12f, 28f); // Right = 12, Height = 18
        var trackImg = trackObj.AddComponent<UnityEngine.UI.Image>();
        trackImg.color = HexColor("#141013", 255);
        trackImg.raycastTarget = false;

        // 1) DamageTrail
        GameObject trailObj = CreateUIObject("DamageTrail", trackObj.transform, recordUndo, out RectTransform trailRt);
        SetStretch(trailRt, 2f);
        var trailImg = trailObj.AddComponent<UnityEngine.UI.Image>();
        trailImg.sprite = whiteSprite;
        trailImg.color = HexColor("#DEC06B", 220);
        trailImg.type = UnityEngine.UI.Image.Type.Filled;
        trailImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        trailImg.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
        trailImg.fillAmount = 1f;
        trailImg.raycastTarget = false;

        // 2) HealthFill
        GameObject fillObj = CreateUIObject("HealthFill", trackObj.transform, recordUndo, out RectTransform fillRt);
        SetStretch(fillRt, 2f);
        var fillImg = fillObj.AddComponent<UnityEngine.UI.Image>();
        fillImg.sprite = whiteSprite;
        fillImg.color = HexColor("#A82E32", 255);
        fillImg.type = UnityEngine.UI.Image.Type.Filled;
        fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
        fillImg.fillAmount = 1f;
        fillImg.raycastTarget = false;

        // 3) SegmentTicks (Tick1 @ 0.333, Tick2 @ 0.666)
        GameObject ticksObj = CreateUIObject("SegmentTicks", trackObj.transform, recordUndo, out RectTransform ticksRt);
        SetStretch(ticksRt, 0f);

        CreateTick("Tick1", ticksObj.transform, 0.333f, recordUndo);
        CreateTick("Tick2", ticksObj.transform, 0.666f, recordUndo);

        // Ensure PlayerHealth is attached on UIManager root and wired to HealthFill + ValueText
        PlayerHealth playerHealth = uiManagerRoot.GetComponent<PlayerHealth>();
        bool addedHealth = false;
        if (playerHealth == null)
        {
            playerHealth = recordUndo
                ? Undo.AddComponent<PlayerHealth>(uiManagerRoot)
                : uiManagerRoot.AddComponent<PlayerHealth>();
            addedHealth = true;
        }

        SerializedObject so = new SerializedObject(playerHealth);
        if (addedHealth)
        {
            so.FindProperty("maxHP").intValue = 3;
            so.FindProperty("currentHP").intValue = 3;
        }
        so.FindProperty("healthBar").objectReferenceValue = fillImg;
        so.FindProperty("healthText").objectReferenceValue = valueTmp;
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = healthHudObj;
    }

    private static void CreateTick(string name, Transform parent, float anchorX, bool recordUndo)
    {
        GameObject tickObj = CreateUIObject(name, parent, recordUndo, out RectTransform tickRt);
        tickRt.anchorMin = new Vector2(anchorX, 0f);
        tickRt.anchorMax = new Vector2(anchorX, 1f);
        tickRt.pivot = new Vector2(0.5f, 0.5f);
        tickRt.anchoredPosition = Vector2.zero;
        tickRt.sizeDelta = new Vector2(3f, 0f);

        var tickImg = tickObj.AddComponent<UnityEngine.UI.Image>();
        tickImg.color = HexColor("#261D20", 255);
        tickImg.raycastTarget = false;
    }

    private static GameObject CreateUIObject(string name, Transform parent, bool recordUndo, out RectTransform rt)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = UILayer;
        rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.localScale = Vector3.one;
        if (recordUndo) Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
        return go;
    }

    private static void RemoveChildIfExists(Transform parent, string childName, bool recordUndo)
    {
        Transform child = parent.Find(childName);
        if (child == null) return;
        if (recordUndo) Undo.DestroyObjectImmediate(child.gameObject);
        else Object.DestroyImmediate(child.gameObject);
    }

    private static void SetStretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static Sprite LoadWhiteSquareSprite()
    {
        foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(WhiteSquarePath))
        {
            if (obj is Sprite sprite) return sprite;
        }
        return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
    }

    private static Color HexColor(string hex, byte alpha)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        c.a = alpha / 255f;
        return c;
    }
}
