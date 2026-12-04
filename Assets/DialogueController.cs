using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class DialogueController : MonoBehaviour
{
    public static DialogueController Instance { get; private set; }
    [Header("Options UI")]
    public GameObject optionsPanel;
    public Button yesButton;
    public Button noButton;
    public Button nextButton;

    [Header("Audio")]
    public AudioSource audioSource;

    private NPC activeNPC;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BindNextButton();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void BindNextButton()
    {
        if (nextButton == null) return;

        nextButton.onClick.RemoveListener(Next);
        if (!HasPersistentNextListener())
        {
            nextButton.onClick.AddListener(Next);
        }
    }

    private bool HasPersistentNextListener()
    {
        int count = nextButton.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            string methodName = nextButton.onClick.GetPersistentMethodName(i);
            if ((nextButton.onClick.GetPersistentTarget(i) == this && methodName == nameof(Next)) ||
                methodName == nameof(NPC.NextLine))
            {
                return true;
            }
        }

        return false;
    }

    public void RegisterNPC(NPC npc)
    {
        activeNPC = npc;
    }

    public void ClearNPC(NPC npc)
    {
        if (activeNPC == npc)
        {
            activeNPC = null;
        }
    }

    public void Next()
    {
        if (activeNPC != null)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXManager.SFXType.DialogueBlip);
            activeNPC.NextLine();
        }
    }
}
