using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("References")]
    [SerializeField] public Image iconImage;       // Image child that shows the item icon
    [SerializeField] public Image highlightImage;  // Border overlay shown when slot is selected

    [HideInInspector] public int slotIndex;        // Set automatically by InventoryManager

    private ItemData _item;                        // Item currently stored in this slot (null = empty)
    private Image _slotBackground;

    private void Awake()
    {
        EnsureIconImage();
    }

    private void EnsureIconImage()
    {
        if (_slotBackground == null)
        {
            _slotBackground = GetComponent<Image>();
        }

        // If iconImage is missing or accidentally points to the slot's own background Image,
        // create/use a dedicated child Icon Image so ClearSlot() never hides the slot frame.
        if (iconImage == null || iconImage == _slotBackground)
        {
            Transform existing = transform.Find("Icon");
            if (existing != null && existing.TryGetComponent(out Image childImg))
            {
                iconImage = childImg;
            }
            else
            {
                GameObject iconGO = new GameObject("Icon");
                iconGO.transform.SetParent(transform, false);
                RectTransform rt = iconGO.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(8f, 8f);
                rt.offsetMax = new Vector2(-8f, -8f);

                Image img = iconGO.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = new Color(1f, 1f, 1f, 0f);
                iconImage = img;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  Public API
    // ─────────────────────────────────────────────────────────────

    public bool HasItem => _item != null;
    public ItemData Item => _item;

    /// <summary>Place an item in this slot and show its icon.</summary>
    public void SetItem(ItemData data)
    {
        EnsureIconImage();
        _item = data;
        if (iconImage != null)
        {
            iconImage.sprite = data != null ? data.icon : null;
            // Hiện icon khi có item, trong suốt khi trống (không tắt Image để slot nền vẫn hiện)
            Color c = iconImage.color;
            c.a = data != null && data.icon != null ? 1f : 0f;
            iconImage.color = c;
        }
    }

    /// <summary>Remove the item from this slot and clear the icon.</summary>
    public void ClearSlot()
    {
        EnsureIconImage();
        _item = null;
        if (iconImage != null)
        {
            iconImage.sprite = null;
            Color c = iconImage.color;
            c.a = 0f;
            iconImage.color = c;
        }
        SetHighlight(false);
    }

    /// <summary>Toggle the selection highlight border on/off.</summary>
    public void SetHighlight(bool active)
    {
        if (highlightImage != null)
            highlightImage.enabled = active;
    }

    // ─────────────────────────────────────────────────────────────
    //  Pointer events (required by the interfaces)
    // ─────────────────────────────────────────────────────────────

    // Called by Unity when player clicks this slot
    public void OnPointerClick(PointerEventData eventData)
    {
        InventoryManager.Instance?.OnSlotClicked(slotIndex);
    }

    // Called by Unity when mouse enters this slot
    public void OnPointerEnter(PointerEventData eventData) { }

    // Called by Unity when mouse leaves this slot
    public void OnPointerExit(PointerEventData eventData) { }
}