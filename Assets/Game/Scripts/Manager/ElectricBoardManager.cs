using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ElectricBoardManager : MonoBehaviour
{
    private const int GridSize = 5;

    [Header("Cell Prefab")]
    [SerializeField] private Wire cellPrefab;

    [Header("Scramble Settings")]
    [Range(1, 12)]
    [SerializeField] private int minScrambledWires = 3;
    [Range(1, 12)]
    [SerializeField] private int maxScrambledWires = 5;

    private readonly Wire[,] gridWires = new Wire[GridSize, GridSize];
    private readonly int[,] currentRotationSteps = new int[GridSize, GridSize];

    private bool isSolved = false;
    private bool _hasUserInteracted = false;
    private GameObject _hiddenPlayer;
    private GameObject _hiddenUIRoot;

    // 0 = trống, 1 = dây ngang khóa (Source/Target), 2 = dây thẳng (WireI), 3 = góc L (WireLLeft), 4 = ngã ba T (WireT)
    private readonly int[,] puzzleMap = new int[GridSize, GridSize] {
        { 0, 3, 2, 3, 0 },
        { 0, 2, 0, 2, 0 },
        { 1, 4, 0, 4, 1 },
        { 0, 2, 0, 2, 0 },
        { 0, 3, 2, 3, 0 }
    };

    // Số bước xoay 90° theo chiều kim đồng hồ đúng của từng ô (0 = 0°, 1 = -90°, 2 = -180°, 3 = -270°; -1 = ô trống)
    private readonly int[,] correctRotationMap = new int[GridSize, GridSize] {
        { -1,  1,  1,  2, -1 },
        { -1,  0, -1,  0, -1 },
        {  0,  0, -1,  2,  0 },
        { -1,  0, -1,  0, -1 },
        { -1,  0,  1,  3, -1 }
    };

    void Start()
    {
        HidePersistentObjects();
        CleanupDuplicateEventSystems();
        GeneratePuzzle();
    }

    private void HidePersistentObjects()
    {
        if (PlayerManager.Instance != null)
        {
            _hiddenPlayer = PlayerManager.Instance.gameObject;
            _hiddenPlayer.SetActive(false);
        }

        if (UIManager.Instance != null)
        {
            _hiddenUIRoot = UIManager.Instance.transform.root.gameObject;
            _hiddenUIRoot.SetActive(false);
        }
    }

    private void ShowPersistentObjects()
    {
        if (_hiddenPlayer != null)
        {
            _hiddenPlayer.SetActive(true);
        }

        if (_hiddenUIRoot != null)
        {
            _hiddenUIRoot.SetActive(true);
        }
    }

    private void CleanupDuplicateEventSystems()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>();
        if (systems.Length > 1)
        {
            for (int i = 1; i < systems.Length; i++)
            {
                Destroy(systems[i].gameObject);
            }
        }
    }

    private void GeneratePuzzle()
    {
        List<Vector2Int> rotatableCells = new List<Vector2Int>();

        for (int row = 0; row < GridSize; row++)
        {
            for (int col = 0; col < GridSize; col++)
            {
                int type = puzzleMap[row, col];

                Vector2 spawnPos = new Vector2(col, -row);
                Wire newWire = Instantiate(cellPrefab, spawnPos, Quaternion.identity, transform);
                newWire.Init(type);

                gridWires[row, col] = newWire;
                if (type == 0)
                {
                    currentRotationSteps[row, col] = 0;
                    newWire.isLocked = true;
                    continue;
                }

                currentRotationSteps[row, col] = correctRotationMap[row, col];
                ApplyRotation(row, col);

                bool isEndpoint = (row == 2 && col == 0) || (row == 2 && col == 4);
                newWire.isLocked = isEndpoint;

                if (!isEndpoint)
                {
                    rotatableCells.Add(new Vector2Int(row, col));
                }
            }
        }

        ScrambleSubset(rotatableCells);
        RefreshWireStates();

        if (Camera.main != null)
        {
            Camera.main.transform.position = new Vector3(2f, -2f, -10f);
            Camera.main.orthographicSize = 3.2f;
        }
    }

    private void ScrambleSubset(List<Vector2Int> rotatableCells)
    {
        // Xáo trộn danh sách ô có thể xoay (Fisher-Yates)
        for (int i = rotatableCells.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (rotatableCells[i], rotatableCells[j]) = (rotatableCells[j], rotatableCells[i]);
        }

        int minCount = Mathf.Clamp(minScrambledWires, 1, rotatableCells.Count);
        int maxCount = Mathf.Clamp(maxScrambledWires, minCount, rotatableCells.Count);
        int scrambleCount = Random.Range(minCount, maxCount + 1); // 3 đến 5 ô

        for (int i = 0; i < scrambleCount; i++)
        {
            int row = rotatableCells[i].x;
            int col = rotatableCells[i].y;
            int type = puzzleMap[row, col];

            // Dây thẳng (type 2) đối xứng 180° nên chỉ xoay +1 (90°) để chắc chắn sai hướng
            // Dây góc L (type 3) và ngã ba T (type 4) xoay ngẫu nhiên 1, 2 hoặc 3 bước
            int offset = (type == 2) ? 1 : Random.Range(1, 4);
            currentRotationSteps[row, col] = (currentRotationSteps[row, col] + offset) % 4;
            ApplyRotation(row, col);
        }
    }

    void Update()
    {
        if (isSolved) return;
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        if (Camera.main == null) return;

        // Tính thẳng ô lưới (1x1 unit quanh tâm (col, -row)) -> click bất kỳ đâu trên ô dây đều xoay được
        Vector2 mouseScreen = Mouse.current.position.ReadValue();
        Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, -Camera.main.transform.position.z));

        int col = Mathf.RoundToInt(mouseWorld.x);
        int row = Mathf.RoundToInt(-mouseWorld.y);

        if (row < 0 || row >= GridSize || col < 0 || col >= GridSize) return;

        Wire clickedWire = gridWires[row, col];
        if (clickedWire == null || clickedWire.isLocked) return;

        if (SFXManager.Instance != null)
        {
            SFXManager.Instance.PlaySFX(SFXManager.SFXType.PuzzleClick);
        }

        _hasUserInteracted = true;
        currentRotationSteps[row, col] = (currentRotationSteps[row, col] + 1) % 4;
        ApplyRotation(row, col);

        CheckCircuit();
    }

    private void ApplyRotation(int row, int col)
    {
        Wire wire = gridWires[row, col];
        if (wire != null)
        {
            wire.transform.localEulerAngles = new Vector3(0f, 0f, currentRotationSteps[row, col] * -90f);
        }
    }

    private bool IsWireCorrect(int row, int col)
    {
        int type = puzzleMap[row, col];
        if (type == 0) return true;

        int current = currentRotationSteps[row, col];
        int target = correctRotationMap[row, col];

        // Dây thẳng (type 1, 2) đối xứng 180°: 0° và 180° tương đương, -90° và -270° tương đương
        if (type == 1 || type == 2)
        {
            return (current % 2) == (target % 2);
        }

        return current == target;
    }

    private bool RefreshWireStates()
    {
        bool allCorrect = true;

        for (int row = 0; row < GridSize; row++)
        {
            for (int col = 0; col < GridSize; col++)
            {
                Wire wire = gridWires[row, col];
                if (wire == null) continue;

                bool correct = IsWireCorrect(row, col);
                wire.isFilled = correct;
                if (!correct)
                {
                    allCorrect = false;
                }
            }
        }

        return allCorrect;
    }

    private void CheckCircuit()
    {
        if (!RefreshWireStates() || !_hasUserInteracted) return;

        isSolved = true;
        StartCoroutine(WinFlashAndReturnCoroutine());
    }

    private IEnumerator WinFlashAndReturnCoroutine()
    {
        PlayPowerRestoredSurgeSFX();

        // Build full-screen flashy power-restoration light overlay (persists briefly across scene load to bloom into Reception)
        GameObject flashRoot = new GameObject("PowerRestoredFlashOverlay");
        DontDestroyOnLoad(flashRoot);
        Canvas canvas = flashRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        CanvasScaler scaler = flashRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject imgGO = new GameObject("FlashImage");
        imgGO.transform.SetParent(flashRoot.transform, false);
        Image flashImage = imgGO.AddComponent<Image>();
        flashImage.raycastTarget = false;
        flashImage.color = new Color(1f, 0.96f, 0.80f, 0f);
        RectTransform imgRt = flashImage.rectTransform;
        imgRt.anchorMin = Vector2.zero;
        imgRt.anchorMax = Vector2.one;
        imgRt.offsetMin = Vector2.zero;
        imgRt.offsetMax = Vector2.zero;

        GameObject txtGO = new GameObject("PowerRestoredLabel");
        txtGO.transform.SetParent(flashRoot.transform, false);
        TextMeshProUGUI label = txtGO.AddComponent<TextMeshProUGUI>();
        label.text = "POWER RESTORED";
        label.fontSize = 54f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.95f, 0.72f, 0f);
        label.raycastTarget = false;
        RectTransform txtRt = label.rectTransform;
        txtRt.anchorMin = new Vector2(0.5f, 0.5f);
        txtRt.anchorMax = new Vector2(0.5f, 0.5f);
        txtRt.sizeDelta = new Vector2(900f, 100f);

        Color warmFlash = new Color(1f, 0.96f, 0.82f, 1f);
        Color cyanSpark = new Color(0.68f, 0.96f, 1f, 1f);

        // Phase 1: Rapid electrical breaker flickers + energized wire glow on the 5x5 board
        float[] pulseDurations = { 0.09f, 0.08f, 0.10f, 0.09f, 0.14f };
        float[] pulseAlphas = { 0.82f, 0.14f, 0.94f, 0.22f, 0.98f };

        for (int p = 0; p < pulseDurations.Length; p++)
        {
            bool bright = (p % 2 == 0);
            TintAllWires(bright ? (p == 2 ? cyanSpark : warmFlash) : Color.white);
            Color baseCol = (p == 2) ? cyanSpark : warmFlash;
            flashImage.color = new Color(baseCol.r, baseCol.g, baseCol.b, pulseAlphas[p]);
            label.color = new Color(1f, 0.96f, 0.75f, bright ? 0.95f : 0.35f);
            yield return new WaitForSecondsRealtime(pulseDurations[p]);
        }

        // Phase 2: Full blinding warm-white surge before returning to the hotel
        TintAllWires(warmFlash);
        float surgeTime = 0.45f;
        float elapsed = 0f;
        while (elapsed < surgeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / surgeTime);
            flashImage.color = new Color(1f, 0.98f, 0.90f, Mathf.Lerp(0.88f, 1f, u));
            label.color = new Color(0.18f, 0.14f, 0.08f, Mathf.Lerp(0.95f, 0f, u));
            yield return null;
        }

        // Attach self-destroying fade-out runner so the bright light blooms smoothly into the hotel scene!
        PowerRestoredFadeRunner fader = flashRoot.AddComponent<PowerRestoredFadeRunner>();
        fader.BeginFadeOut(flashImage, label, 0.85f);

        if (GameState.TryGet(out GameState state))
        {
            state.RestorePowerAndUnlockElevator();
            ShowPersistentObjects();
            string targetScene = !string.IsNullOrEmpty(state.PreviousScene) ? state.PreviousScene : "Reception";
            SceneManager.LoadScene(targetScene);
        }
        else
        {
            ShowPersistentObjects();
            SceneManager.LoadScene("Reception");
        }
    }

    private void TintAllWires(Color tint)
    {
        for (int row = 0; row < GridSize; row++)
        {
            for (int col = 0; col < GridSize; col++)
            {
                Wire wire = gridWires[row, col];
                if (wire == null || puzzleMap[row, col] == 0) continue;
                SpriteRenderer[] renderers = wire.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) renderers[i].color = tint;
                }
            }
        }
    }

    private void PlayPowerRestoredSurgeSFX()
    {
        if (SFXManager.Instance != null)
        {
            SFXManager.Instance.PlaySFX(SFXManager.SFXType.PuzzleClick);
        }

        // Synthesize crisp electrical breaker snap + rising power-hum chime
        const int sampleRate = 22050;
        float duration = 0.85f;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float snap = Mathf.Exp(-t * 36f) * Mathf.Sin(2f * Mathf.PI * 1400f * t) * 0.65f;
            float humFreq = Mathf.Lerp(95f, 240f, Mathf.Clamp01(t / 0.55f));
            float humEnv = Mathf.Min(1f, t * 14f) * Mathf.Exp(-Mathf.Max(0f, t - 0.35f) * 4.5f);
            float hum = (Mathf.Sin(2f * Mathf.PI * humFreq * t) * 0.45f +
                         Mathf.Sin(2f * Mathf.PI * (humFreq * 2.0f) * t) * 0.25f) * humEnv;
            float chime = Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Exp(-t * 3.2f) * 0.28f;
            data[i] = Mathf.Clamp(snap + hum + chime, -1f, 1f);
        }

        AudioClip surgeClip = AudioClip.Create("ElectricPowerSurge", samples, 1, sampleRate, false);
        surgeClip.SetData(data, 0);
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.volume = 0.85f;
        src.PlayOneShot(surgeClip);
    }

    private class PowerRestoredFadeRunner : MonoBehaviour
    {
        public void BeginFadeOut(Image overlay, TextMeshProUGUI label, float duration)
        {
            StartCoroutine(FadeOutRoutine(overlay, label, duration));
        }

        private IEnumerator FadeOutRoutine(Image overlay, TextMeshProUGUI label, float duration)
        {
            if (label != null) label.gameObject.SetActive(false);
            yield return null; // Let the newly loaded scene render its first frame under the bright flash
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                if (overlay != null)
                {
                    Color c = overlay.color;
                    c.a = Mathf.Lerp(0.92f, 0f, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, duration)));
                    overlay.color = c;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        ShowPersistentObjects();
    }
}
