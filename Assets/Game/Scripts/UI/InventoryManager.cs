using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class InventoryManager : MonoBehaviour
{
    private const int MaxDynamicSlots = 24;

    private static readonly Dictionary<string, string> LegacyIDAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "flashlight_01", "flash_light" },
            { "Flashlight", "flash_light" },
            { "toolbox_01", "tool_box" },
        };

    [Header("Item Database")]
    public List<ItemData> itemDatabase = new List<ItemData>();
    public static InventoryManager Instance;

    [Header("Inventory Grid")]
    public Transform inventoryGrid;
    [SerializeField] private InventorySlotUI slotPrefab;

    [Header("Scene Restriction")]
    [SerializeField] private string[] disabledScenes = { "MainMenuScene" };

    private readonly List<InventorySlotUI> _slots = new List<InventorySlotUI>();
    private int _selectedSlot = -1;
    private bool _slotsCollected = false;
    private bool _restoredFromGameState = false;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AutoLoadResourcesItems();
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    void Start()
    {
        CollectSlots();
        TryRestoreFromGameState();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != this) return;
        TryRestoreFromGameState();
    }

    /// <summary>
    /// Maps legacy pickup/save IDs (e.g. "flashlight_01", "Flashlight", "toolbox_01")
    /// to their canonical ItemData.itemID without breaking or deleting old save files.
    /// </summary>
    public static string NormalizeItemID(string rawID)
    {
        if (string.IsNullOrWhiteSpace(rawID)) return string.Empty;
        string trimmed = rawID.Trim();
        return LegacyIDAliases.TryGetValue(trimmed, out string canonical) ? canonical : trimmed;
    }

    private void AutoLoadResourcesItems()
    {
        if (itemDatabase == null) itemDatabase = new List<ItemData>();

        ItemData[] resourceItems = Resources.LoadAll<ItemData>("Items");
        foreach (ItemData item in resourceItems)
        {
            RegisterItemData(item);
        }
    }

    public void RegisterItemData(ItemData data)
    {
        if (data == null) return;
        if (itemDatabase == null) itemDatabase = new List<ItemData>();

        for (int i = 0; i < itemDatabase.Count; i++)
        {
            if (itemDatabase[i] == data) return;
            if (itemDatabase[i] != null &&
                string.Equals(itemDatabase[i].itemID, data.itemID, StringComparison.Ordinal))
            {
                return;
            }
        }
        itemDatabase.Add(data);
    }

    /// <summary>
    /// Restores saved inventory items as soon as GameState is available (even if GameState
    /// initializes in a later scene than UIManager/InventoryManager). Safe to call multiple times.
    /// </summary>
    public void TryRestoreFromGameState()
    {
        if (_restoredFromGameState || !GameState.HasInstance) return;

        if (!_slotsCollected) CollectSlots();

        List<string> saveIDs = GameState.Instance.GetInventoryIDs();
        _restoredFromGameState = true;

        if (saveIDs != null && saveIDs.Count > 0)
        {
            RestoreItems(saveIDs);
        }
    }

    public bool IsInventoryEnabled()
    {
        string currentScene = SceneManager.GetActiveScene().name;
        if (UIManager.IsOutgameScene(currentScene)) return false;

        foreach (var scene in disabledScenes)
            if (currentScene == scene) return false;
        return true;
    }

    private void CollectSlots()
    {
        _slots.Clear();
        if (inventoryGrid == null)
        {
            Debug.LogWarning("[InventoryManager] inventoryGrid is not assigned!");
            return;
        }

        InventorySlotUI[] found = inventoryGrid.GetComponentsInChildren<InventorySlotUI>(includeInactive: true);
        for (int i = 0; i < found.Length; i++)
        {
            found[i].slotIndex = i;
            found[i].ClearSlot();
            _slots.Add(found[i]);
        }

        _slotsCollected = true;
    }

    private InventorySlotUI TryCreateExtraSlot()
    {
        if (inventoryGrid == null || slotPrefab == null || _slots.Count >= MaxDynamicSlots)
            return null;

        InventorySlotUI created = Instantiate(slotPrefab, inventoryGrid);
        created.slotIndex = _slots.Count;
        created.ClearSlot();
        _slots.Add(created);
        return created;
    }

    public bool AddItem(ItemData data)
    {
        return AddItemInternal(data, playSfx: true);
    }

    private bool AddItemInternal(ItemData data, bool playSfx)
    {
        if (data == null) return false;
        if (!_slotsCollected) CollectSlots();

        // Ensure item is registered in runtime database for consistent lookups.
        bool wasInDatabase = FindItemByID(data.itemID) != null;
        if (!wasInDatabase)
        {
            RegisterItemData(data);
            Debug.LogWarning($"[InventoryManager] ItemData '{data.name}' (itemID='{data.itemID}') was not in UIManager.prefab itemDatabase. Add it to itemDatabase (or place it in Resources/Items/) so it restores after loading a save.", this);
        }

        // Prevent duplicate slot entries for unique key/quest/tool items already held
        if (HasItem(data.itemID))
        {
            return true;
        }

        foreach (var slot in _slots)
        {
            if (!slot.HasItem)
            {
                slot.SetItem(data);
                if (playSfx) SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
                return true;
            }
        }

        InventorySlotUI extra = TryCreateExtraSlot();
        if (extra != null)
        {
            extra.SetItem(data);
            if (playSfx) SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
            return true;
        }

        Debug.LogWarning("[InventoryManager] Inventory is full! Assign slotPrefab or add more InventorySlotUI children under SlotGrid.", this);
        return false;
    }

    private ItemData RemoveItem(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || !_slots[slotIndex].HasItem)
            return null;

        ItemData item = _slots[slotIndex].Item;
        _slots[slotIndex].ClearSlot();
        if (_selectedSlot == slotIndex) _selectedSlot = -1;
        return item;
    }

    public ItemData FindItemByID(string rawID)
    {
        if (itemDatabase == null || string.IsNullOrWhiteSpace(rawID)) return null;

        string normalized = NormalizeItemID(rawID);
        for (int i = 0; i < itemDatabase.Count; i++)
        {
            ItemData entry = itemDatabase[i];
            if (entry == null) continue;
            if (string.Equals(entry.itemID, rawID, StringComparison.Ordinal) ||
                string.Equals(NormalizeItemID(entry.itemID), normalized, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }
        return null;
    }

    public bool HasItem(string itemID)
    {
        if (!_slotsCollected || string.IsNullOrWhiteSpace(itemID)) return false;

        string normalized = NormalizeItemID(itemID);
        foreach (var slot in _slots)
        {
            if (slot.HasItem &&
                string.Equals(NormalizeItemID(slot.Item.itemID), normalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public ItemData ConsumeItem(string itemID)
    {
        if (!_slotsCollected || string.IsNullOrWhiteSpace(itemID)) return null;

        string normalized = NormalizeItemID(itemID);
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].HasItem &&
                string.Equals(NormalizeItemID(_slots[i].Item.itemID), normalized, StringComparison.OrdinalIgnoreCase))
            {
                ItemData removed = RemoveItem(i);
                if (removed != null && GameState.HasInstance)
                {
                    GameState.Instance.RemoveItem(removed.itemID);
                }
                return removed;
            }
        }
        return null;
    }

    public ItemData GetSelectedItem()
    {
        return IsValidSlot(_selectedSlot) ? _slots[_selectedSlot].Item : null;
    }

    public void OnSlotClicked(int slotIndex)
    {
        if (!IsValidSlot(slotIndex)) return;

        if (!_slots[slotIndex].HasItem) { Deselect(); return; }

        if (_selectedSlot == slotIndex) Deselect();
        else Select(slotIndex);
    }

    private void Select(int slotIndex)
    {
        Deselect();
        _selectedSlot = slotIndex;
        _slots[slotIndex].SetHighlight(true);
    }

    private void Deselect()
    {
        if (IsValidSlot(_selectedSlot))
            _slots[_selectedSlot].SetHighlight(false);
        _selectedSlot = -1;
    }

    private bool IsValidSlot(int index) =>
        index >= 0 && index < _slots.Count;

    public List<string> GetItemIDs()
    {
        var ids = new List<string>();
        foreach (var slot in _slots)
            if (slot.HasItem) ids.Add(slot.Item.itemID);
        return ids;
    }

    public void RestoreItems(List<string> ids)
    {
        if (ids == null) return;
        if (!_slotsCollected) CollectSlots();

        foreach (var rawID in ids)
        {
            if (string.IsNullOrWhiteSpace(rawID)) continue;
            string canonical = NormalizeItemID(rawID);
            if (HasItem(canonical)) continue;

            ItemData item = FindItemByID(canonical);
            if (item != null)
            {
                AddItemInternal(item, playSfx: false);
            }
            else
            {
                Debug.LogWarning($"[InventoryManager] RestoreItems: No item with ID '{rawID}' (normalized: '{canonical}') found in itemDatabase!", this);
            }
        }
    }
}
