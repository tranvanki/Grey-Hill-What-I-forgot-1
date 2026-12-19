using UnityEngine;

public class MrGravesQuest : MonoBehaviour
{
    public enum QuestState { Intro, NeedMedicine, MedicineCollected, Completed }
    public QuestState currentState = QuestState.Intro;
    [SerializeField] private string itemID = "medicine01";
    private NPC npcScript;
    private GameState state;
    private bool _addedRuntimeListener;

    void Start()
    {
        npcScript = GetComponent<NPC>();
        if (npcScript == null)
        {
            Debug.LogError("[MrGravesQuest] Missing NPC component!", this);
            return;
        }

        EnsureDialogueCompleteListener();

        if (GameState.TryGet(out GameState gameState))
        {
            state = gameState;
        }
        else
        {
            Debug.LogError("[MrGravesQuest] GameState not found!", this);
        }

        // Check if quest already completed
        if (state != null && state.MrGravesQuestComplete)
        {
            currentState = QuestState.Completed;
            npcScript.SetStage(2);
            Debug.Log("[MrGravesQuest] Quest already completed - stage 2 (PostQuest)");
            return;
        }

        // Check if player already has medicine
        if (HasMedicine())
        {
            currentState = QuestState.MedicineCollected;
            npcScript.SetStage(2);
            Debug.Log("[MrGravesQuest] Player has medicine - starting at stage 2");
        }
        else
        {
            currentState = QuestState.Intro;
            npcScript.SetStage(0);
            Debug.Log("[MrGravesQuest] Starting at Intro stage 0");
        }
    }

    void OnDestroy()
    {
        if (_addedRuntimeListener && npcScript != null && npcScript.onDialogueComplete != null)
        {
            npcScript.onDialogueComplete.RemoveListener(OnFinishTalking);
        }
    }

    private void EnsureDialogueCompleteListener()
    {
        if (npcScript.onDialogueComplete == null) return;

        // Avoid double-subscribing if Room2.unity already has a persistent Inspector listener to OnFinishTalking
        int persistentCount = npcScript.onDialogueComplete.GetPersistentEventCount();
        for (int i = 0; i < persistentCount; i++)
        {
            if (npcScript.onDialogueComplete.GetPersistentTarget(i) == this &&
                npcScript.onDialogueComplete.GetPersistentMethodName(i) == nameof(OnFinishTalking))
            {
                return;
            }
        }

        npcScript.onDialogueComplete.AddListener(OnFinishTalking);
        _addedRuntimeListener = true;
    }

    private bool HasMedicine()
    {
        if (InventoryManager.Instance != null && InventoryManager.Instance.HasItem(itemID))
            return true;

        if (state == null) GameState.TryGet(out state);
        if (state != null && state.HasSavedItem(itemID))
            return true;

        return false;
    }

    void Update()
    {
        if (npcScript == null) return;
        if (state == null) GameState.TryGet(out state);

        // Auto-advance to stage 2 when player picks up the yellow medicine (whether before or after Intro talk)
        if ((currentState == QuestState.Intro || currentState == QuestState.NeedMedicine) && HasMedicine())
        {
            currentState = QuestState.MedicineCollected;
            npcScript.SetStage(2);
            Debug.Log("[MrGravesQuest] Medicine found! Advancing to stage 2");
        }
    }

    public void OnFinishTalking()
    {
        if (npcScript == null) npcScript = GetComponent<NPC>();

        if (state == null && !GameState.TryGet(out state))
        {
            Debug.LogError("[MrGravesQuest] GameState is null in OnFinishTalking!", this);
            return;
        }

        int stageNum = npcScript != null ? npcScript.currentStage : -1;
        Debug.Log($"[MrGravesQuest] OnFinishTalking called. Current state: {currentState}, Current NPC stage: {stageNum}");

        // If Mia is carrying the medicine (even if she collected it before talking), complete quest immediately
        if (currentState != QuestState.Completed && (currentState == QuestState.MedicineCollected || HasMedicine()))
        {
            CompleteQuestAndUnlockRoom1();
            return;
        }

        switch (currentState)
        {
            case QuestState.Intro:
                currentState = QuestState.NeedMedicine;
                npcScript.SetStage(1);
                Debug.Log("[MrGravesQuest] Stage 0->1: Now asking for medicine");
                break;

            case QuestState.NeedMedicine:
                Debug.Log("[MrGravesQuest] Still waiting for medicine. Stage stays at 1");
                break;

            case QuestState.Completed:
                Debug.Log("[MrGravesQuest] Quest already completed, casual conversation.");
                break;
        }
    }

    private void CompleteQuestAndUnlockRoom1()
    {
        currentState = QuestState.Completed;
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.ConsumeItem(itemID);
        }
        state.RemoveItem(itemID);
        state.CompleteMrGravesQuest();
        if (npcScript != null) npcScript.SetStage(2);
        Debug.Log($"[MrGravesQuest] Quest completed! Medicine consumed, MrGravesQuestComplete={state.MrGravesQuestComplete} -> Room 1 door unlocked.");
    }
}