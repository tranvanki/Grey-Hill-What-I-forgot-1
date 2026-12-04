using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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
                if (type == 0) continue;

                Vector2 spawnPos = new Vector2(col, -row);
                Wire newWire = Instantiate(cellPrefab, spawnPos, Quaternion.identity, transform);
                newWire.Init(type);

                gridWires[row, col] = newWire;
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
            Camera.main.orthographicSize = 4f;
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

    void OnDestroy()
    {
        ShowPersistentObjects();
    }
}
