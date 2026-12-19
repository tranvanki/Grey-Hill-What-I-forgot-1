using UnityEngine;

/// <summary>
/// Interactive objects across Floor 4 (Top-Down Lounge, Rooms 401/402/403, En-Suite Toilets 401/402/403).
/// </summary>
public class Floor4Interactable : MonoBehaviour
{
    public enum InteractType
    {
        Door,
        LoungeSafePoint,
        Room401Piano,
        Room401TornPhoto,
        Toilet401Mirror,
        Room402CrayonDrawing,
        Toilet402MedicineCabinet,
        Room403BloodStain,
        Toilet403EvidenceSink,
        Room403ClosetShard
    }

    [Header("Interaction")]
    public InteractType interactType;
    public string promptLabel = "Inspect";
    public float interactRange = 1.95f;
    public bool oneShot;
    public bool hasBeenUsed;

    [Header("Door Settings")]
    public bool isOpen;
    public bool isLocked;
    public BoxCollider2D doorCollider;
    public SpriteRenderer doorSpriteRenderer;

    public bool CanInteract(Floor4Controller controller)
    {
        if (controller == null) return false;
        if (oneShot && hasBeenUsed) return false;
        if (interactType == InteractType.Door && isOpen) return false;
        return true;
    }

    public string GetPromptText(Floor4Controller controller)
    {
        switch (interactType)
        {
            case InteractType.Door:
                return isLocked ? "[E] Sealed Door" : "[E] Open Door";
            case InteractType.LoungeSafePoint:
                return "[E] Warm Lamp";
            case InteractType.Room401Piano:
                return "[E] Touch Old Piano";
            case InteractType.Room401TornPhoto:
                return "[E] Inspect Torn Photo";
            case InteractType.Toilet401Mirror:
                return "[E] Look Into Mirror";
            case InteractType.Room402CrayonDrawing:
                return "[E] Inspect Crayon Drawing";
            case InteractType.Toilet402MedicineCabinet:
                return "[E] Check Medicine Cabinet";
            case InteractType.Room403BloodStain:
                return "[E] Inspect Crime Scene";
            case InteractType.Toilet403EvidenceSink:
                return "[E] Inspect Bathroom Sink";
            case InteractType.Room403ClosetShard:
                return "[E] Open Old Closet (Memory Shard #4)";
            default:
                return $"[E] {promptLabel}";
        }
    }

    public void SetDoorOpen(bool open)
    {
        isOpen = open;
        if (doorCollider != null) doorCollider.enabled = !open;
        if (doorSpriteRenderer != null)
        {
            Color c = doorSpriteRenderer.color;
            c.a = open ? 0.16f : 1f;
            doorSpriteRenderer.color = c;
        }
    }
}
