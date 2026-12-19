using UnityEngine;

public enum Floor3InteractType
{
    Door301,
    Door303,
    Floor4Gate,
    HideWardrobe,
    HideUnderBed,
    CalendarClue,
    ClockClue,
    SafeLock,
    EvidenceNote,
    TimelineBoard
}

/// <summary>
/// Contextual E/F interactable prop for Chapter 4: Floor 3.
/// Supports wall-blocking doors, hide spots, flashlight-revealed clues, safe, notes, and timeline board.
/// </summary>
public class Floor3Interactable : MonoBehaviour
{
    public Floor3InteractType interactType;
    public float interactRange = 1.85f;
    public int evidenceIndex = -1; // 0..3 for EvidenceNote

    [Header("Optional Door / Visual References")]
    public SpriteRenderer spriteRenderer;
    public Collider2D solidWallCollider;
    public Sprite closedSprite;
    public Sprite openSprite;
    public Transform hideAnchor;
    public Transform exitAnchor;
    public SpriteRenderer flashlightRevealOverlay;

    [HideInInspector] public bool isOpen;
    [HideInInspector] public bool isUnlocked;
    [HideInInspector] public bool isRevealedByFlashlight;

    private Vector3 closedPos;
    private Quaternion closedRot;

    private void Awake()
    {
        closedPos = transform.position;
        closedRot = transform.rotation;
    }

    public void SetDoorState(bool open, bool ajarOnly = false)
    {
        isOpen = open;
        if (solidWallCollider != null)
        {
            solidWallCollider.enabled = !open;
        }

        if (spriteRenderer != null && openSprite != null && closedSprite != null)
        {
            spriteRenderer.sprite = open ? openSprite : closedSprite;
        }
        else if (spriteRenderer != null)
        {
            if (open)
            {
                transform.position = closedPos + new Vector3(0.52f, 0.12f, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, ajarOnly ? 28f : 72f);
            }
            else
            {
                transform.position = closedPos;
                transform.rotation = closedRot;
            }
        }
    }

    public void SetSafeOpenVisual()
    {
        if (spriteRenderer != null && openSprite != null)
        {
            spriteRenderer.sprite = openSprite;
        }
    }

    public void UpdateFlashlightReveal(bool lit)
    {
        if (lit) isRevealedByFlashlight = true;

        if (flashlightRevealOverlay != null)
        {
            Color c = flashlightRevealOverlay.color;
            float targetA = lit ? 0.95f : (isRevealedByFlashlight ? 0.22f : 0f);
            c.a = Mathf.MoveTowards(c.a, targetA, Time.deltaTime * 5f);
            flashlightRevealOverlay.color = c;
        }
    }

    public string GetPromptLabel(Floor3Controller ctrl)
    {
        switch (interactType)
        {
            case Floor3InteractType.Door301:
                if (!ctrl.Room301Ajar && !isOpen) return "[E] Inspect Room 301";
                return isOpen ? "[E] Close Door" : "[E] Open Room 301";

            case Floor3InteractType.Door303:
                if (isUnlocked) return isOpen ? "[E] Close Door" : "[E] Open Room 303";
                return ctrl.HasRoom303Key ? "[E] Unlock Room 303" : "[E] Try Room 303";

            case Floor3InteractType.Floor4Gate:
                if (isUnlocked) return "[E] Ascend to Floor 4";
                return ctrl.HasFloor4Key ? "[E] Unlock Floor 4 Gate" : "[E] Inspect Iron Gate";

            case Floor3InteractType.HideWardrobe:
                return ctrl.IsHiding ? "[E] Exit Wardrobe" : "[E] Hide in Wardrobe";

            case Floor3InteractType.HideUnderBed:
                return ctrl.IsHiding ? "[E] Crawl Out" : "[E] Hide Under Bed";

            case Floor3InteractType.CalendarClue:
                return "[E] Inspect Calendar";

            case Floor3InteractType.ClockClue:
                return "[E] Inspect Wall Clock";

            case Floor3InteractType.SafeLock:
                return ctrl.SafeSolved ? "[E] Inspect Open Safe" : "[E] Open 4-Digit Safe";

            case Floor3InteractType.EvidenceNote:
                return $"[E] Inspect Evidence Note";

            case Floor3InteractType.TimelineBoard:
                return ctrl.TimelineSolved ? "[E] Inspect Desk" : "[E] Examine Timeline Board";

            default:
                return "[E] Inspect";
        }
    }
}
