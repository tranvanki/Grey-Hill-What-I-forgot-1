using UnityEngine;
using UnityEngine.SceneManagement;

public class GameState : MonoBehaviour
{
    public static GameState Instance { get; private set; }
    public static bool HasInstance => Instance != null;
    public string PreviousScene { get; private set; }
    public string CurrentScene => SceneManager.GetActiveScene().name;

    private SaveData _data; 
    private static bool _loggedMissingWarning;

 
    public bool DoctorQuestComplete => _data.quests.doctorQuestComplete;
    public bool ReceptionistQuestComplete => _data.quests.receptionistQuestComplete;
    public bool ReceptionistWelcomeComplete => _data.quests.receptionistWelcomeComplete;   // ➕ mới

    public bool MrGravesQuestComplete => _data.quests.mrGravesQuestComplete;
    public string LastCheckpointScene => _data.lastCheckpointScene;
    public int PlayerHP => _data.playerStats.hp;
    public bool ElectricityOut => _data.electricityOut;
    public bool ElevatorUnlocked => _data.elevatorUnlocked;
    public bool Floor4BossDefeated => _data.floor4BossDefeated;
    public bool Floor4MemoryReviewed => _data.floor4MemoryReviewed;
    public bool UnlockedGoodEnding => _data.unlockedGoodEnding;
    public bool UnlockedBadEnding => _data.unlockedBadEnding;
    public string LastEndingReached => _data.lastEndingReached;

    public static bool TryGet(out GameState gameState)
    {
        gameState = Instance;

        if (gameState != null)
        {
            return true;
        }

        if (!_loggedMissingWarning)
        {
            _loggedMissingWarning = true;
            string sceneName = SceneManager.GetActiveScene().name;
            Debug.LogError($"[GameState] Instance is NULL in scene '{sceneName}'. Add a GameState bootstrap object before gameplay scene loads.");
        }

        return false;
    }

    // ────────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _data = SaveManager.Load();
            MigrateLegacyInventoryIDs();
            PreviousScene = _data.previousScene;
            Debug.Log($"[GameState] Loaded. Checkpoint: {_data.lastCheckpointScene}");
            
            SceneManager.sceneLoaded += OnSceneLoaded;
            InventoryManager.Instance?.TryRestoreFromGameState();
        }
        else Destroy(gameObject);
    }

    private void MigrateLegacyInventoryIDs()
    {
        if (_data?.inventory?.itemIDs == null) return;

        var migrated = new System.Collections.Generic.List<string>();
        bool changed = false;

        foreach (string raw in _data.inventory.itemIDs)
        {
            string canonical = InventoryManager.NormalizeItemID(raw);
            if (string.IsNullOrEmpty(canonical))
            {
                changed = true;
                continue;
            }
            if (!string.Equals(raw, canonical, System.StringComparison.Ordinal))
            {
                changed = true;
            }
            if (!migrated.Contains(canonical))
            {
                migrated.Add(canonical);
            }
            else
            {
                changed = true;
            }
        }

        if (changed)
        {
            _data.inventory.itemIDs = migrated;
            SaveGame();
            Debug.Log($"[GameState] Migrated legacy saved inventory IDs ({migrated.Count} canonical item(s)).");
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Temporarily disable electricity in cutscene scenes (don't save)
        if (scene.name.Contains("Cutscene") || scene.name.Contains("cutscene"))
        {
            _data.electricityOut = false;
            Debug.Log($"[GameState] Cutscene detected - temporarily disabling electricity state");
            return;
        }
        
        // Bỏ qua các scene không phải là gameplay
        if (scene.name != "MainMenuScene" && scene.name != "LoadingScene")
        {
            SetCheckpoint(scene.name);
            Debug.Log($"[GameState] Auto-saved current scene as checkpoint: {scene.name}");
        }
    }

    // ── Save ─────────────────────────────────────────────────────
    public void SaveGame()
    {
        _data.previousScene = PreviousScene;
        SaveManager.SaveToJSON(_data);
    }

    // ── Scene ────────────────────────────────────────────────────
    public void SetPreviousScene(string sceneName)
    {
        PreviousScene = sceneName;
        _data.previousScene = sceneName;
        // Không SaveGame() — chỉ save ở checkpoint
    }

    public void SetCheckpoint(string sceneName)
    {
        _data.lastCheckpointScene = sceneName;
        SaveGame(); // ✅ auto save
    }

    public void RespawnFromCheckpoint() =>
        SceneManager.LoadScene(_data.lastCheckpointScene);

    // ── Quest ────────────────────────────────────────────────────
    public void CompleteDoctorQuest()
    {
        _data.quests.doctorQuestComplete = true; 
        SaveGame();
    }
    public void CompleteReceptionistWelcome()
{
    _data.quests.receptionistWelcomeComplete = true;
    SaveGame();
}

    public void CompleteReceptionistQuest()
    {
        _data.quests.receptionistQuestComplete = true; 
        SaveGame();
    }
    
    public void CompleteMrGravesQuest()
{
    _data.quests.mrGravesQuestComplete = true;
    SaveGame();
}
    public void TriggerBlackout()
    {
        _data.electricityOut = true;
        _data.elevatorUnlocked = false;
        SaveGame(); 
    }

    public void RestorePowerAndUnlockElevator()
    {
        _data.electricityOut = false;
        _data.elevatorUnlocked = true;
        SaveGame(); 
    }

    public void ResetElectricPuzzleFlow()
    {
        _data.electricityOut = false;
        _data.elevatorUnlocked = false;
        SaveGame(); 
    }

    // ── Chapter 5 (Floor 4 Finale) ───────────────────────────────
    public void MarkFloor4BossDefeated()
    {
        _data.floor4BossDefeated = true;
        SaveGame();
    }

    public void MarkFloor4MemoryReviewed()
    {
        _data.floor4MemoryReviewed = true;
        SaveGame();
    }

    public void RecordEnding(bool isGood)
    {
        if (isGood) _data.unlockedGoodEnding = true;
        else _data.unlockedBadEnding = true;
        _data.lastEndingReached = isGood ? "GoodEnding" : "BadEnding";
        SaveGame();
    }

    // ── Player Stats ─────────────────────────────────────────────
    public void SetHP(int value) => _data.playerStats.hp = value;

    // ── Inventory ────────────────────────────────────────────────
    public System.Collections.Generic.List<string> GetInventoryIDs() =>
        _data.inventory.itemIDs;

    public bool HasSavedItem(string itemID)
    {
        if (_data?.inventory?.itemIDs == null || string.IsNullOrWhiteSpace(itemID)) return false;
        string canonical = InventoryManager.NormalizeItemID(itemID);
        foreach (string saved in _data.inventory.itemIDs)
        {
            if (string.Equals(saved, itemID, System.StringComparison.Ordinal) ||
                string.Equals(InventoryManager.NormalizeItemID(saved), canonical, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public void AddItem(string itemID)
    {
        string canonical = InventoryManager.NormalizeItemID(itemID);
        if (string.IsNullOrEmpty(canonical)) return;

        if (!_data.inventory.itemIDs.Contains(canonical))
        {
            _data.inventory.itemIDs.Add(canonical);
            SaveGame();
        }
    }

    public void RemoveItem(string itemID)
    {
        string canonical = InventoryManager.NormalizeItemID(itemID);
        bool removed = _data.inventory.itemIDs.RemoveAll(
            id => string.Equals(id, itemID, System.StringComparison.Ordinal) ||
                  string.Equals(InventoryManager.NormalizeItemID(id), canonical, System.StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed)
        {
            SaveGame();
        }
    }

    // ── Puzzle ───────────────────────────────────────────────────
    public void SavePuzzleToJSON(PuzzleSaveData puzzleData)
    {
        _data.puzzle = puzzleData;
        _data.hasPuzzleSave = true;
        SaveGame();
    }

    public PuzzleSaveData LoadPuzzleFromJSON() =>
        _data.hasPuzzleSave ? _data.puzzle : null;

    public void DeletePuzzleSave()
    {
        _data.puzzle = new PuzzleSaveData();
        _data.hasPuzzleSave = false;
        SaveGame();
    }

    // ── Delete All ───────────────────────────────────────────────
    public void DeleteSave()
    {
        SaveManager.Delete();
        _data = new SaveData();
        PreviousScene = "";
        Debug.Log("[GameState] Save deleted.");
    }
}