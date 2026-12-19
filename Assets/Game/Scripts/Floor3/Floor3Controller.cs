using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Master coordinator for "Grey Hill: What I Forgot — Chapter 4: Floor 3".
/// Integrates directly with Chapters 1-3 (AdultMia, PlayerManager, GameState, InventoryManager,
/// UIManager, PlayerHealth, FlashlightController, CombatVFXManager, SFXManager) while also
/// working standalone if Floor3.unity is played directly in the Editor.
/// </summary>
public class Floor3Controller : MonoBehaviour
{
    private static readonly int[] CorrectSafeCode = { 1, 4, 0, 2 };

    [Header("Chapter 1-3 Integration")]
    public GameObject adultMiaPrefab;
    public GameObject uiManagerPrefab;
    public Light2D globalLight2D;
    public CinemachineCamera cinemachineCamera;

    [Header("Old Hotel UI Style (Matches Chapters 1-3)")]
    public TMP_FontAsset pixelFont;
    public Sprite dialogueBoxSprite;
    public Sprite normalButtonSprite;
    public Sprite inventoryPanelSprite;
    public Sprite itemSlotSprite;

    [Header("Floor 3 ItemData Assets")]
    public ItemData room303KeyItem;
    public ItemData brokenGlassesItem;
    public ItemData floor4KeyItem;
    public ItemData memoryShard3Item;

    // Runtime subsystems
    private Floor3MapBuilder mapBuilder;
    private Floor3MapBuilder.BuiltMap map;
    private Floor3HUDAndUI hud;
    private Floor3AudioSynth audioSynth;

    // Player references
    private GameObject playerGO;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private FlashlightController flashlight;
    private SpriteRenderer playerSprite;
    private Collider2D playerCollider;

    // Progression state
    private bool hasRoom303Key;
    private bool hasBrokenGlasses;
    private bool hasFloor4Key;
    private bool hasMemoryShard3;
    private readonly bool[] evidenceDiscovered = new bool[4];
    private readonly bool[] evidenceFlashlightRevealed = new bool[4];
    private readonly int[] savedSafeDigits = { 0, 0, 0, 0 };
    private bool safeSolved;
    private bool timelineSolved;
    private bool room301Ajar;
    private bool trigger1Fired;
    private bool trigger2Fired;
    private bool trigger2DoorReached;
    private bool climaxBlackoutActive;

    // Hide state
    private bool isHiding;
    private Floor3Interactable activeHideSpot;
    private Vector3 preHidePosition;
    private bool previousLegacyHealthBarActive;
    private GameObject legacyHealthBarGO;

    // Public read-only accessors
    public Transform PlayerTransform => playerGO != null ? playerGO.transform : null;
    public FlashlightController Flashlight => flashlight;
    public Floor3AudioSynth Audio => audioSynth;
    public bool HasRoom303Key => hasRoom303Key;
    public bool HasFloor4Key => hasFloor4Key;
    public bool SafeSolved => safeSolved;
    public bool TimelineSolved => timelineSolved;
    public bool Room301Ajar => room301Ajar;
    public bool IsRoom301Passable => map != null && map.door301 != null && map.door301.isOpen;
    public bool IsHiding => isHiding;
    public bool IsFlashlightOn => flashlight != null && flashlight.IsOn;
    public Floor3Interactable ActiveHideSpot => activeHideSpot;
    public bool ClimaxBlackoutActive => climaxBlackoutActive;
    public bool IsVictoryShown => hud != null && hud.IsVictoryOpen;

    private void Start()
    {
        EnsureUIManager();
        EnsureEventSystem();

        audioSynth = gameObject.AddComponent<Floor3AudioSynth>();
        mapBuilder = GetComponent<Floor3MapBuilder>();
        map = mapBuilder.BuildFloor3(this);

        hud = gameObject.AddComponent<Floor3HUDAndUI>();
        hud.Initialize(this, new Floor3HUDAndUI.HotelUITheme
        {
            pixelFont = pixelFont,
            dialogueBoxSprite = dialogueBoxSprite,
            normalButtonSprite = normalButtonSprite,
            inventoryPanelSprite = inventoryPanelSprite,
            itemSlotSprite = itemSlotSprite,
            ghostFamilySprite = mapBuilder.ghostFamilySprite
        });

        SetupPlayerAndCamera();
        RegisterItemsInInventoryDatabase();
        SuppressDuplicateLegacyHealthHUD();
        RefreshAllHUD();

        if (globalLight2D != null)
        {
            globalLight2D.intensity = 0.14f;
            globalLight2D.color = new Color(0.28f, 0.30f, 0.42f, 1f);
        }

        hud.ShowDialogue("Floor 3... WoodVine has been rotting for ten years. Memory Shard #3 and the key to Floor 4 must be here. [WASD/Arrows: Move, Shift: Run, Q: Flashlight, E/F: Interact]", 6.5f);
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= OnPlayerHealthChanged;
            playerHealth.OnZeroHPOverride = null;
        }

        if (legacyHealthBarGO != null && previousLegacyHealthBarActive)
        {
            legacyHealthBarGO.SetActive(true);
        }
    }

    private void SetupPlayerAndCamera()
    {
        if (PlayerManager.Instance != null)
        {
            playerGO = PlayerManager.Instance.gameObject;
            playerGO.SetActive(true);
        }
        else
        {
            GameObject existing = GameObject.FindGameObjectWithTag("Player");
            if (existing != null)
            {
                playerGO = existing;
            }
            else if (adultMiaPrefab != null)
            {
                playerGO = Instantiate(adultMiaPrefab, map.spawnPosition, Quaternion.identity);
            }
        }

        if (playerGO == null)
        {
            Debug.LogError("[Floor3Controller] Could not find or spawn AdultMia player!", this);
            return;
        }

        playerGO.transform.position = map.spawnPosition;
        playerMovement = playerGO.GetComponent<PlayerMovement>();
        playerSprite = playerGO.GetComponent<SpriteRenderer>();
        playerCollider = playerGO.GetComponent<Collider2D>();
        flashlight = playerGO.GetComponentInChildren<FlashlightController>(true);

        if (flashlight != null)
        {
            flashlight.UnlockFlashlight();
            flashlight.ForceSetFlashlight(true);
        }

        playerHealth = playerGO.GetComponent<PlayerHealth>();
        if (playerHealth == null)
        {
            playerHealth = playerGO.AddComponent<PlayerHealth>();
        }
        playerHealth.ConfigureHealth(3, 3);
        playerHealth.OnHealthChanged -= OnPlayerHealthChanged;
        playerHealth.OnHealthChanged += OnPlayerHealthChanged;
        playerHealth.OnZeroHPOverride = RespawnAtFloor3Stairwell;

        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = playerGO.transform;
        }
    }

    private void RegisterItemsInInventoryDatabase()
    {
        if (InventoryManager.Instance == null || InventoryManager.Instance.itemDatabase == null) return;

        ItemData[] floor3Items = { room303KeyItem, brokenGlassesItem, floor4KeyItem, memoryShard3Item };
        foreach (ItemData item in floor3Items)
        {
            if (item != null && !InventoryManager.Instance.itemDatabase.Contains(item))
            {
                InventoryManager.Instance.itemDatabase.Add(item);
            }
        }
    }

    private void SuppressDuplicateLegacyHealthHUD()
    {
        if (UIManager.Instance != null && UIManager.Instance.healthBar != null)
        {
            legacyHealthBarGO = UIManager.Instance.healthBar;
            previousLegacyHealthBarActive = legacyHealthBarGO.activeSelf;
            legacyHealthBarGO.SetActive(false);
        }
    }

    private void EnsureUIManager()
    {
        if (UIManager.Instance == null && uiManagerPrefab != null)
        {
            Instantiate(uiManagerPrefab);
        }
    }

    private static void EnsureEventSystem()
    {
        EventSystemGuard.EnforceSingleEventSystem();
    }

    private void Update()
    {
        if (playerGO == null || map == null) return;

        UpdateCorridorBulbFlicker();
        UpdateHeartbeatAudio();

        if (hud.IsVictoryOpen) return;

        // Close open Safe / Timeline modal with Escape
        if (hud.IsAnyModalOpen)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseActiveModal();
            }
            return;
        }

        CheckCorridorStoryTriggers();
        UpdateFlashlightClueReveals();
        HandleInteractionInput();
    }

    // ── STORY TRIGGERS ───────────────────────────────────────────────────────
    private void CheckCorridorStoryTriggers()
    {
        Vector2 pos = playerGO.transform.position;

        // Trigger 1: Flickering Family Phantom (~x = -4.5 in corridor)
        if (!trigger1Fired && pos.y > -2f && pos.y < 2f && pos.x > -5.2f)
        {
            trigger1Fired = true;
            StartCoroutine(RunTrigger1FamilyPhantom());
        }

        // Trigger 2A: Phantom Door Sound from Room 303 (~x = 3.2 in corridor)
        if (!trigger2Fired && pos.y > -2f && pos.y < 2f && pos.x > 3.0f)
        {
            trigger2Fired = true;
            StartCoroutine(RunTrigger2PhantomDoor());
        }

        // Trigger 2B: Approaching Room 303 makes leak vanish + Room 301 creaks ajar + Monster spawns!
        if (trigger2Fired && !trigger2DoorReached && Vector2.Distance(pos, new Vector2(9.0f, -1.6f)) < 2.2f)
        {
            trigger2DoorReached = true;
            StartCoroutine(RunTrigger2Room303Arrival());
        }

        // Climax Blackout: Holding BOTH Shard #3 and Floor 4 Key and stepping back into Corridor!
        if (!climaxBlackoutActive && hasMemoryShard3 && hasFloor4Key && pos.y > -1.7f && pos.y < 2.1f)
        {
            TriggerClimaxBlackout();
        }
    }

    private IEnumerator RunTrigger1FamilyPhantom()
    {
        audioSynth.PlayGhostFlash();
        hud.ShowDialogue("Wait—who's there?! Mom... Dad...?!", 3.2f);

        // Rapid bulb flicker then bright 0.6s flash
        for (int i = 0; i < 4; i++)
        {
            SetCorridorBulbIntensity(i % 2 == 0 ? 1.8f : 0.05f);
            yield return new WaitForSeconds(0.08f);
        }

        SetCorridorBulbIntensity(1.9f);
        if (map.ghostFamilyObject != null)
        {
            map.ghostFamilyObject.SetActive(true);
            Vector3 start = new Vector3(11.5f, 0.2f, 0f);
            Vector3 end = new Vector3(16.2f, 0.2f, 0f);
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                map.ghostFamilyObject.transform.position = Vector3.Lerp(start, end, t / 0.6f);
                yield return null;
            }
            map.ghostFamilyObject.SetActive(false);
        }

        // Light cuts out briefly, leaving only wet footprints
        SetCorridorBulbIntensity(0.04f);
        if (map.wetFootprintsObject != null) map.wetFootprintsObject.SetActive(true);
        yield return new WaitForSeconds(0.45f);
        SetCorridorBulbIntensity(0.72f);
        hud.ShowDialogue("They vanished... only wet footprints leading toward the Floor 4 stairs.", 4.2f);
    }

    private IEnumerator RunTrigger2PhantomDoor()
    {
        audioSynth.PlayDoorCreak(0.72f);
        if (map.room303DoorLeakLight != null)
        {
            map.room303DoorLeakLight.intensity = 1.15f;
        }
        hud.ShowDialogue("A door creaked down the hall... there's light coming from under Room 303!", 4.0f);
        yield return null;
    }

    private IEnumerator RunTrigger2Room303Arrival()
    {
        if (map.room303DoorLeakLight != null) map.room303DoorLeakLight.intensity = 0f;
        audioSynth.PlayWhisper(0.55f);
        hud.ShowDialogue("The light went out... Nobody's here, and Room 303 is locked tight from the inside.", 4.2f);

        yield return new WaitForSeconds(1.1f);

        // Room 301 behind Mia slowly creaks ajar
        room301Ajar = true;
        if (map.door301 != null)
        {
            map.door301.isUnlocked = true;
            map.door301.SetDoorState(true, ajarOnly: true);
        }
        audioSynth.PlayDoorCreak(0.68f);
        hud.ShowDialogue("Behind me—Room 301 just creaked open by itself...", 3.8f);

        // Monster appears a few seconds after the Room 303 scare
        yield return new WaitForSeconds(4.0f);
        if (map.monsterAI != null && !climaxBlackoutActive)
        {
            map.monsterAI.SpawnAndStartPatrol(new Vector2(20.5f, 0.1f));
            hud.ShowDialogue("Heavy footsteps in the corridor...! Hide inside Room 301 if it gets close!", 4.2f);
        }
    }

    private void TriggerClimaxBlackout()
    {
        climaxBlackoutActive = true;
        audioSynth.SetBlackout(true);
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PowerDown);

        SetCorridorBulbIntensity(0f);
        if (globalLight2D != null) globalLight2D.intensity = 0.04f;

        if (map.monsterAI != null)
        {
            map.monsterAI.StartClimaxChase(new Vector2(21.4f, 0f));
        }

        hud.ShowDialogue("The lights are dead—IT'S COMING FROM THE GATE! Hold SHIFT to sprint, hide in Room 301 if cornered, and unlock the Floor 4 Gate!", 5.5f);
    }

    // ── INTERACTION & HIDE MECHANIC ──────────────────────────────────────────
    private void HandleInteractionInput()
    {
        bool interactPressed = Keyboard.current != null
            && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame);

        if (isHiding)
        {
            hud.SetPrompt(activeHideSpot != null ? activeHideSpot.GetPromptLabel(this) : "[E] Exit Hiding");
            if (interactPressed)
            {
                ExitHiding();
            }
            return;
        }

        Floor3Interactable nearest = FindNearestInteractable();
        hud.SetPrompt(nearest != null ? nearest.GetPromptLabel(this) : null);

        if (interactPressed && nearest != null)
        {
            InteractWith(nearest);
        }
    }

    private Floor3Interactable FindNearestInteractable()
    {
        Vector2 p = playerGO.transform.position;
        Floor3Interactable best = null;
        float bestDist = float.MaxValue;

        foreach (Floor3Interactable inter in map.interactables)
        {
            if (inter == null || !inter.gameObject.activeInHierarchy) continue;
            float d = Vector2.Distance(p, inter.transform.position);
            if (d <= inter.interactRange && d < bestDist)
            {
                bestDist = d;
                best = inter;
            }
        }
        return best;
    }

    private void InteractWith(Floor3Interactable target)
    {
        switch (target.interactType)
        {
            case Floor3InteractType.Door301:
                if (!room301Ajar && !target.isOpen)
                {
                    audioSynth.PlaySafeClick();
                    hud.ShowDialogue("Room 301 is stuck shut right now. Something further down the hall is drawing my attention...", 3.8f);
                }
                else
                {
                    target.SetDoorState(!target.isOpen);
                    audioSynth.PlayDoorCreak(0.45f);
                }
                break;

            case Floor3InteractType.Door303:
                if (!target.isUnlocked)
                {
                    if (hasRoom303Key)
                    {
                        target.isUnlocked = true;
                        target.SetDoorState(true);
                        audioSynth.PlayGateUnlock();
                        hud.ShowDialogue("Unlocked Room 303 with the brass key. It feels quieter in here—the monster won't follow me inside.", 4.5f);
                    }
                    else
                    {
                        audioSynth.PlaySafeClick();
                        hud.ShowDialogue("Locked tight from the inside. I need the Room 303 Key.", 3.5f);
                    }
                }
                else
                {
                    target.SetDoorState(!target.isOpen);
                    audioSynth.PlayDoorCreak(0.45f);
                }
                break;

            case Floor3InteractType.Floor4Gate:
                if (!target.isUnlocked)
                {
                    if (hasFloor4Key)
                    {
                        target.isUnlocked = true;
                        target.SetDoorState(true);
                        audioSynth.PlayGateUnlock();
                        TriggerVictory();
                    }
                    else
                    {
                        audioSynth.PlaySafeClick();
                        hud.ShowDialogue("A heavy iron stairwell gate leading up to Floor 4 — my childhood home. It needs the Floor 4 Key.", 4.0f);
                    }
                }
                else
                {
                    TriggerVictory();
                }
                break;

            case Floor3InteractType.HideWardrobe:
            case Floor3InteractType.HideUnderBed:
                EnterHiding(target);
                break;

            case Floor3InteractType.CalendarClue:
                hud.ShowDialogue("A water-stained desk calendar... The 14th is circled in faded red ink. '14' — the night my parents died.", 4.8f);
                break;

            case Floor3InteractType.ClockClue:
                if (flashlight != null && flashlight.IsPointIlluminated(target.transform.position, 22f))
                {
                    target.isRevealedByFlashlight = true;
                    hud.ShowDialogue("In the flashlight beam, the shattered clock hands are frozen solid at '02:00'.", 4.5f);
                }
                else
                {
                    hud.ShowDialogue("A cracked wall clock in the shadows... It's too dark to read the hands. Shine the flashlight [Q] on it.", 4.2f);
                }
                break;

            case Floor3InteractType.SafeLock:
                if (safeSolved)
                {
                    hud.ShowDialogue("The safe is already open and empty.", 3.0f);
                }
                else
                {
                    if (playerMovement != null) playerMovement.movementLocked = true;
                    hud.OpenSafeModal(savedSafeDigits);
                }
                break;

            case Floor3InteractType.EvidenceNote:
                InspectEvidenceNote(target);
                break;

            case Floor3InteractType.TimelineBoard:
                if (timelineSolved)
                {
                    hud.ShowDialogue("The timeline is complete and the hidden desk drawer is open.", 3.2f);
                }
                else
                {
                    if (playerMovement != null) playerMovement.movementLocked = true;
                    hud.OpenTimelineModal();
                }
                break;
        }
    }

    private void EnterHiding(Floor3Interactable spot)
    {
        isHiding = true;
        activeHideSpot = spot;
        preHidePosition = spot.exitAnchor != null ? spot.exitAnchor.position : playerGO.transform.position;

        if (spot.hideAnchor != null) playerGO.transform.position = spot.hideAnchor.position;
        if (playerMovement != null) playerMovement.movementLocked = true;
        if (playerSprite != null) playerSprite.enabled = false;
        if (playerCollider != null) playerCollider.enabled = false;

        // Automatically switch flashlight OFF when hiding
        if (flashlight != null) flashlight.ForceSetFlashlight(false);

        bool isWardrobe = spot.interactType == Floor3InteractType.HideWardrobe;
        hud.SetHideOverlay(true, isWardrobe);
        audioSynth.PlayDoorCreak(0.35f);

        bool spottedHiding = map.monsterAI != null && map.monsterAI.NotifyPlayerHid(spot, preHidePosition);
        if (spottedHiding)
        {
            hud.ShowDialogue("Oh no—it saw me crawl in!", 2.5f);
        }
        else if (isWardrobe)
        {
            hud.ShowDialogue("Something is scratched onto the inside of the wardrobe door...", 3.5f);
        }
    }

    private void ExitHiding()
    {
        isHiding = false;
        hud.SetHideOverlay(false, false);

        playerGO.transform.position = preHidePosition;
        if (playerMovement != null) playerMovement.movementLocked = false;
        if (playerSprite != null) playerSprite.enabled = true;
        if (playerCollider != null) playerCollider.enabled = true;

        activeHideSpot = null;
        audioSynth.PlayDoorCreak(0.32f);
    }

    public void ForcePullOutFromHiding(Vector3 monsterPos)
    {
        if (!isHiding) return;
        isHiding = false;
        hud.SetHideOverlay(false, false);

        Vector3 outPos = activeHideSpot != null && activeHideSpot.exitAnchor != null
            ? activeHideSpot.exitAnchor.position
            : preHidePosition;
        playerGO.transform.position = outPos;

        if (playerMovement != null) playerMovement.movementLocked = false;
        if (playerSprite != null) playerSprite.enabled = true;
        if (playerCollider != null) playerCollider.enabled = true;
        activeHideSpot = null;

        hud.ShowDialogue("It dragged me out of hiding!!", 2.8f);
    }

    // ── PUZZLE 1: SAFE LOGIC ─────────────────────────────────────────────────
    public void StepSafeDigit(int index, int delta)
    {
        if (index < 0 || index >= 4) return;
        savedSafeDigits[index] = (savedSafeDigits[index] + delta + 10) % 10;
        hud.RefreshSafeDigit(index, savedSafeDigits[index]);
        audioSynth.PlaySafeClick();
    }

    public void SubmitSafeCode()
    {
        bool match = true;
        for (int i = 0; i < 4; i++)
        {
            if (savedSafeDigits[i] != CorrectSafeCode[i]) match = false;
        }

        if (match)
        {
            safeSolved = true;
            audioSynth.PlaySafeUnlock();
            map.safeLock?.SetSafeOpenVisual();
            GrantItem(room303KeyItem, ref hasRoom303Key);
            GrantItem(brokenGlassesItem, ref hasBrokenGlasses);
            hud.ShowSafeFeedback("CLICK! Safe opened — obtained Room 303 Key & Broken Glasses!", true);
            StartCoroutine(CloseSafeAfterDelay());
        }
        else
        {
            audioSynth.PlaySafeClick();
            hud.ShowSafeFeedback("Incorrect combination. Check Room 301's calendar, clock, and inside the wardrobe.", false);
        }
    }

    private IEnumerator CloseSafeAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.95f);
        CloseActiveModal();
        hud.ShowDialogue("Inside the safe: Room 303 Key and a pair of Broken Glasses... Now I can unlock Room 303 across the hall.", 5.0f);
    }

    // ── PUZZLE 2: ROOM 303 EVIDENCE & MEMORY TIMELINE ────────────────────────
    private void InspectEvidenceNote(Floor3Interactable note)
    {
        int idx = Mathf.Clamp(note.evidenceIndex, 0, 3);
        evidenceDiscovered[idx] = true;

        bool lit = flashlight != null && flashlight.IsPointIlluminated(note.transform.position, 22f);
        if (lit)
        {
            evidenceFlashlightRevealed[idx] = true;
            note.isRevealedByFlashlight = true;
            SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
            hud.ShowDialogue(GetEvidenceFlashlightText(idx), 5.6f);
        }
        else
        {
            hud.ShowDialogue($"Evidence Note found, but faint markings are hidden in the dark. Shine the flashlight [Q] on it to read the Roman numeral and timestamp!", 4.6f);
        }

        RefreshAllHUD();
    }

    public bool IsEvidenceDiscovered(int idx) => idx >= 0 && idx < 4 && evidenceDiscovered[idx];
    public bool IsEvidenceFlashlightRevealed(int idx) => idx >= 0 && idx < 4 && evidenceFlashlightRevealed[idx];

    private static string GetEvidenceFlashlightText(int idx)
    {
        switch (idx)
        {
            case 0: return "[Card I — 23:50] Rain-soaked family photo on Floor 4 before the storm broke.";
            case 1: return "[Card II — 02:00] Broken glasses sketch: 'Ran upstairs hearing a struggle. Dropped my glasses confronting the intruder.'";
            case 2: return "[Card III — 02:02] Sketch of a dark closet door: 'Mia, get in the closet, cover your ears, don't come out!'";
            case 3: return "[Card IV — 02:15] Muddy stairwell key: 'Silence fell. A lone child walked downstairs, forgetting everything.'";
            default: return "";
        }
    }

    public string GetEvidenceCardSummary(int idx, bool revealed)
    {
        string hdr = revealed
            ? new[] { "<b>I (23:50)</b>", "<b>II (02:00)</b>", "<b>III (02:02)</b>", "<b>IV (02:15)</b>" }[idx]
            : "<color=#A8A4A0><b>? (Shine Q)</b></color>";
        string body = new[]
        {
            "Family photo on Floor 4 before the storm.",
            "Neighbor ran upstairs & dropped glasses fighting intruder.",
            "Closet sketch: 'Mia, get in, cover your ears!'",
            "Muddy stairwell key: lone child walks downstairs."
        }[idx];
        return $"{hdr}\n{body}";
    }

    public string GetEvidenceShortTitle(int idx, bool revealed)
    {
        string tag = revealed ? new[] { "I - 23:50", "II - 02:00", "III - 02:02", "IV - 02:15" }[idx] : "Unlit Note";
        string label = new[] { "Family Photo", "Broken Glasses", "Closet Sketch", "Stairwell Key" }[idx];
        return $"<b>{tag}</b>\n{label}";
    }

    public void OnTimelineWrongOrder()
    {
        audioSynth.PlayWhisper(0.75f);
        audioSynth.PlayGhostFlash();
        hud.TriggerGhostScreenFlash(0.7f);
    }

    public void OnTimelineSolved()
    {
        timelineSolved = true;
        audioSynth.PlaySafeUnlock();
        GrantItem(memoryShard3Item, ref hasMemoryShard3);
        GrantItem(floor4KeyItem, ref hasFloor4Key);
        StartCoroutine(FinishTimelineSolvedSequence());
    }

    private IEnumerator FinishTimelineSolvedSequence()
    {
        yield return new WaitForSecondsRealtime(1.0f);
        CloseActiveModal();
        audioSynth.PlayWhisper(0.8f);
        hud.TriggerGhostScreenFlash(0.8f);
        hud.ShowDialogue("\"Mia... come upstairs... come home...\" — He wasn't the killer. He hid me to save my life! Now get to the Floor 4 Iron Gate!", 6.0f);
    }

    public void CloseActiveModal()
    {
        hud.CloseSafeModal();
        hud.CloseTimelineModal();
        if (playerMovement != null && !isHiding)
        {
            playerMovement.movementLocked = false;
        }
    }

    public void ShowThought(string message, float duration = 3.5f)
    {
        hud?.ShowDialogue(message, duration);
    }

    // ── HEALTH, DAMAGE, RESPAWN & VICTORY ────────────────────────────────────
    public void DamageMia(int amount, Vector2 knockDir, GameObject source)
    {
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(amount, source);
        }
        else
        {
            CombatVFXManager.Instance?.TriggerAttackHitEffect();
        }

        // Brief knockback away from monster (respecting walls)
        if (playerGO != null && knockDir.sqrMagnitude > 0.01f)
        {
            Vector2 dest = (Vector2)playerGO.transform.position + knockDir.normalized * 0.85f;
            if (!Physics2D.OverlapCircle(dest, 0.25f, 1 << 7))
            {
                playerGO.transform.position = new Vector3(dest.x, dest.y, 0f);
            }
        }
    }

    private void OnPlayerHealthChanged(int hp, int maxHp)
    {
        hud.UpdateHealth(hp, maxHp);
    }

    private void RespawnAtFloor3Stairwell()
    {
        StartCoroutine(RespawnRoutine());
    }

    private IEnumerator RespawnRoutine()
    {
        if (isHiding) ExitHiding();
        CloseActiveModal();
        if (playerMovement != null) playerMovement.movementLocked = true;

        hud.ShowDialogue("Blacking out... Returning to the Floor 3 stairwell checkpoint (items preserved).", 2.4f);
        yield return new WaitForSeconds(1.2f);

        playerGO.transform.position = map.spawnPosition;
        playerHealth.RestoreFullHealth();
        if (playerMovement != null) playerMovement.movementLocked = false;

        map.monsterAI?.ResetToSafePatrol(new Vector2(20.5f, 0.1f));
        RefreshAllHUD();
    }

    private void TriggerVictory()
    {
        if (playerMovement != null) playerMovement.movementLocked = true;
        audioSynth.UpdateHeartbeat(0f);
        hud.ShowVictoryScreen();
    }

    public void ProceedToFloor4()
    {
        Time.timeScale = 1f;
        if (GameState.HasInstance)
            GameState.Instance.SetPreviousScene(SceneManager.GetActiveScene().name);
        SceneManager.LoadScene("Floor4");
    }

    public void RestartFloor3()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        if (UIManager.Instance != null) Destroy(UIManager.Instance.transform.root.gameObject);
        SceneManager.LoadScene("MainMenuScene");
    }

    // ── HELPERS ──────────────────────────────────────────────────────────────
    private void GrantItem(ItemData item, ref bool flag)
    {
        flag = true;
        if (item != null)
        {
            InventoryManager.Instance?.AddItem(item);
            if (GameState.HasInstance) GameState.Instance.AddItem(item.itemID);
        }
        else
        {
            SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
        }
        RefreshAllHUD();
    }

    private void RefreshAllHUD()
    {
        int evidenceCount = 0;
        for (int i = 0; i < 4; i++) if (evidenceDiscovered[i]) evidenceCount++;

        Sprite[] icons =
        {
            room303KeyItem != null ? room303KeyItem.icon : null,
            brokenGlassesItem != null ? brokenGlassesItem.icon : null,
            floor4KeyItem != null ? floor4KeyItem.icon : null,
            memoryShard3Item != null ? memoryShard3Item.icon : null,
        };

        hud.UpdateInventoryDisplay(hasRoom303Key, hasBrokenGlasses, hasFloor4Key, hasMemoryShard3, evidenceCount, icons);
        if (playerHealth != null) hud.UpdateHealth(playerHealth.CurrentHP, playerHealth.MaxHP);
    }

    private void UpdateFlashlightClueReveals()
    {
        if (flashlight == null) return;
        foreach (Floor3Interactable inter in map.interactables)
        {
            if (inter == null || inter.flashlightRevealOverlay == null) continue;
            bool lit = flashlight.IsPointIlluminated(inter.transform.position, 18f);
            inter.UpdateFlashlightReveal(lit);
        }
    }

    private void UpdateCorridorBulbFlicker()
    {
        if (climaxBlackoutActive || map.corridorBulbs == null) return;
        for (int i = 0; i < map.corridorBulbs.Count; i++)
        {
            Light2D bulb = map.corridorBulbs[i];
            if (bulb == null) continue;
            float n = Mathf.PerlinNoise(Time.time * (3.2f + i * 0.7f), i * 17.3f);
            bulb.intensity = n < 0.22f ? 0.14f : Mathf.Lerp(0.55f, 0.85f, n);
        }
    }

    private void SetCorridorBulbIntensity(float intensity)
    {
        if (map == null || map.corridorBulbs == null) return;
        foreach (Light2D bulb in map.corridorBulbs)
        {
            if (bulb != null) bulb.intensity = intensity;
        }
    }

    private void UpdateHeartbeatAudio()
    {
        if (audioSynth == null || map.monsterAI == null) return;

        float intensity = 0f;
        if (map.monsterAI.IsDangerActive)
        {
            float dist = Vector2.Distance(playerGO.transform.position, map.monsterAI.transform.position);
            intensity = Mathf.Clamp01(1f - (dist / 8.5f));
        }

        if (isHiding)
        {
            intensity = Mathf.Max(intensity, 0.42f);
        }

        audioSynth.UpdateHeartbeat(intensity);
    }
}
