using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Master coordinator for "Grey Hill: What I Forgot — Chapter 5: Floor 4 (The Finale)".
/// Orchestrates all 5 Acts inside Floor4.unity:
/// - Act I: Top-Down Floor 4 Exploration (Lounge + Rooms 401/402/403 + Toilets 401/402/403)
/// - Act II: Horizontal 2D Side-Scroller Nightmare Boss Domain (y = -120)
/// - Act III: Post-Boss Silent Walk from Lounge Safe Point (-11, 0) into Room 403 Crime Scene
/// - Act IV: Room 403 Closet / Memory Shard #4 & Doctor Twist Memory Review
/// - Act V: Branching Final Choice Modal -> CutsceneGoodEnding or CutsceneBadEnding
/// Works seamlessly both transitioning from Floor3 and standalone in Unity Play Mode.
/// </summary>
public class Floor4Controller : MonoBehaviour
{
    public enum Floor4State
    {
        ExplorationPreBoss,
        DomainWarpTransition,
        BossDomain,
        PostBossSilentWalk,
        CrimeSceneInspection,
        MemoryReview,
        FinalChoiceModal
    }

    /// <summary>
    /// Set true by Ending Cutscenes' "REPLAY CHOICE" / "TRY OTHER CHOICE" buttons so reloading Floor4
    /// jumps straight into Room 403 with the Final Choice Modal open.
    /// </summary>
    public static bool OpenChoiceOnLoad = false;

    [Header("Chapter 1-4 Integration")]
    public GameObject adultMiaPrefab;
    public GameObject uiManagerPrefab;
    public Light2D globalLight2D;
    public CinemachineCamera cinemachineCamera;

    [Header("Old Hotel UI Style")]
    public TMP_FontAsset pixelFont;
    public Sprite dialogueBoxSprite;
    public Sprite normalButtonSprite;
    public Sprite inventoryPanelSprite;

    [Header("Character & Item Assets")]
    public Sprite doctorPortraitSprite;
    public Sprite childMiaSprite;
    public ItemData memoryShard4Item;

    // Runtime subsystems
    private Floor4MapBuilder mapBuilder;
    private Floor4MapBuilder.BuiltFloor4 map;
    private Floor4HUDAndUI hud;
    private Floor4AudioSynth audioSynth;
    private Floor4BossDomainController domainController;
    private Floor4MemoryReviewDirector memoryDirector;

    // Player references
    private GameObject playerGO;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private FlashlightController flashlight;

    private Floor4State currentState = Floor4State.ExplorationPreBoss;
    private Floor4Interactable nearestInteractable;
    private bool bossDefeated;
    private bool mirrorScarePlayed;
    private bool memoryShardCollected;
    private bool legacyHealthWasActive;
    private GameObject legacyHealthBarGO;

    private void Start()
    {
        EnsureUIManager();
        EventSystemGuard.EnforceSingleEventSystem();

        audioSynth = gameObject.AddComponent<Floor4AudioSynth>();
        mapBuilder = GetComponent<Floor4MapBuilder>();
        map = mapBuilder.BuildAll();

        hud = gameObject.AddComponent<Floor4HUDAndUI>();
        hud.Initialize(new Floor4HUDAndUI.HotelUITheme
        {
            pixelFont = pixelFont,
            dialogueBoxSprite = dialogueBoxSprite,
            normalButtonSprite = normalButtonSprite,
            inventoryPanelSprite = inventoryPanelSprite
        });

        domainController = gameObject.AddComponent<Floor4BossDomainController>();
        domainController.Initialize(this, map.giantBoss, hud, audioSynth, map.domainProps, map.domainCeilingLights, cinemachineCamera, globalLight2D);
        map.giantBoss.Initialize(domainController, audioSynth, map.domainProps);

        memoryDirector = gameObject.AddComponent<Floor4MemoryReviewDirector>();
        memoryDirector.Initialize(hud, audioSynth, globalLight2D, cinemachineCamera, map.room403GhostStageRoot,
            mapBuilder.spriteUnlitMaterial, doctorPortraitSprite, childMiaSprite);

        SetupPlayerAndCamera();
        RegisterMemoryShard4InInventory();
        SuppressLegacyHealthHUD();

        audioSynth.StartLoungeRainAmbient(0.22f);

        if (globalLight2D != null)
        {
            globalLight2D.intensity = 0.16f;
            globalLight2D.color = new Color(0.32f, 0.34f, 0.46f, 1f);
        }

        // Handle "REPLAY CHOICE" / "TRY OTHER CHOICE" jump from Ending Cutscenes
        if (OpenChoiceOnLoad)
        {
            OpenChoiceOnLoad = false;
            ApplyPostBossLoungeState();
            playerGO.transform.position = map.room403Center;
            if (playerMovement != null) playerMovement.movementLocked = true;
            currentState = Floor4State.FinalChoiceModal;
            OpenFinalChoiceModal();
            return;
        }

        hud.ShowDialogue("Floor 4... My childhood home. Room 403 is at the far east end of the lounge. [WASD: Move, Shift: Run, Q: Flashlight, E/F: Interact]", 6.2f);
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= OnPlayerHealthChanged;
            playerHealth.OnZeroHPOverride = null;
        }
        if (playerMovement != null) playerMovement.movementLocked = false;
        if (legacyHealthBarGO != null && legacyHealthWasActive)
        {
            legacyHealthBarGO.SetActive(true);
        }
    }

    private void EnsureUIManager()
    {
        if (UIManager.Instance == null && uiManagerPrefab != null)
        {
            Instantiate(uiManagerPrefab);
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
            if (existing != null) playerGO = existing;
            else if (adultMiaPrefab != null) playerGO = Instantiate(adultMiaPrefab, map.stairwellSpawn, Quaternion.identity);
        }

        if (playerGO == null)
        {
            Debug.LogError("[Floor4Controller] Could not locate or spawn AdultMia!", this);
            return;
        }

        playerGO.transform.position = map.stairwellSpawn;
        playerGO.transform.rotation = Quaternion.identity;

        playerMovement = playerGO.GetComponent<PlayerMovement>();
        if (playerMovement != null) playerMovement.movementLocked = false;

        flashlight = playerGO.GetComponentInChildren<FlashlightController>(true);
        if (flashlight != null)
        {
            flashlight.UnlockFlashlight();
            flashlight.ForceSetFlashlight(true);
        }

        playerHealth = playerGO.GetComponent<PlayerHealth>();
        if (playerHealth == null) playerHealth = playerGO.AddComponent<PlayerHealth>();
        playerHealth.ConfigureHealth(3, 3);
        playerHealth.OnHealthChanged -= OnPlayerHealthChanged;
        playerHealth.OnHealthChanged += OnPlayerHealthChanged;
        hud.UpdateHealth(playerHealth.CurrentHP, playerHealth.MaxHP);

        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = playerGO.transform;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = 4.5f;
            cinemachineCamera.Lens = lens;
        }
    }

    private void RegisterMemoryShard4InInventory()
    {
        if (memoryShard4Item == null || InventoryManager.Instance == null) return;
        if (InventoryManager.Instance.itemDatabase != null && !InventoryManager.Instance.itemDatabase.Contains(memoryShard4Item))
        {
            InventoryManager.Instance.itemDatabase.Add(memoryShard4Item);
        }
    }

    private void SuppressLegacyHealthHUD()
    {
        if (UIManager.Instance != null && UIManager.Instance.healthBar != null)
        {
            legacyHealthBarGO = UIManager.Instance.healthBar;
            legacyHealthWasActive = legacyHealthBarGO.activeSelf;
            legacyHealthBarGO.SetActive(false);
        }
    }

    private void OnPlayerHealthChanged(int current, int max)
    {
        hud?.UpdateHealth(current, max);
    }

    // ── Frame Update (Acts I & III Top-Down Exploration) ──────────────────────────

    private void Update()
    {
        if (playerGO == null || map == null) return;

        UpdateLoungeLightFlicker();

        if (currentState == Floor4State.BossDomain ||
            currentState == Floor4State.DomainWarpTransition ||
            currentState == Floor4State.MemoryReview ||
            currentState == Floor4State.FinalChoiceModal)
        {
            return;
        }

        // Act I: Trigger Boss Domain pull when approaching east end of Lounge near Room 403
        if (currentState == Floor4State.ExplorationPreBoss && !bossDefeated)
        {
            Vector3 p = playerGO.transform.position;
            if (p.x >= 14.8f && p.y <= 2.4f)
            {
                StartCoroutine(TriggerBossDomainPullCoroutine());
                return;
            }
        }

        // Act I: Toilet 401 Mirror Micro-Scare when shining flashlight (Q) onto mirror
        if (!mirrorScarePlayed && flashlight != null && flashlight.IsOn && map.mirrorGhostSilhouette != null)
        {
            Vector3 mirrorPos = map.mirrorGhostSilhouette.transform.position;
            if (Vector2.Distance(playerGO.transform.position, mirrorPos) <= 3.1f &&
                flashlight.IsPointIlluminated(mirrorPos, 14f))
            {
                StartCoroutine(PlayToilet401MirrorScare());
            }
        }

        // Act III: Post-Boss melancholic piano swells gently as Mia walks toward Room 403
        if (bossDefeated)
        {
            float distTo403 = Vector2.Distance(playerGO.transform.position, map.room403Center);
            float pianoVol = Mathf.Lerp(0.07f, 0.34f, 1f - Mathf.Clamp01(distTo403 / 30f));
            audioSynth.SetPostBossPianoVolume(pianoVol);

            if (currentState == Floor4State.PostBossSilentWalk && playerGO.transform.position.y >= 3.0f && playerGO.transform.position.x >= 13.0f)
            {
                currentState = Floor4State.CrimeSceneInspection;
                hud.ShowDialogue("Room 403... The air still smells like rain and copper. Check the old closet in the corner.", 5.0f);
            }
        }

        UpdateNearestInteractableAndInput();
    }

    private void UpdateLoungeLightFlicker()
    {
        if (map.loungeFlickerLights == null) return;
        for (int i = 0; i < map.loungeFlickerLights.Count; i++)
        {
            Light2D l = map.loungeFlickerLights[i];
            if (l == null) continue;
            if (currentState == Floor4State.DomainWarpTransition)
            {
                l.intensity = 0f;
            }
            else if (bossDefeated)
            {
                l.intensity = 0.42f; // Eerie calm post-boss
            }
            else
            {
                float n = Mathf.PerlinNoise(Time.time * 4.5f + i * 3.1f, i * 1.7f);
                l.intensity = n > 0.22f ? Mathf.Lerp(0.45f, 0.72f, n) : 0.12f;
            }
        }
    }

    private void UpdateNearestInteractableAndInput()
    {
        Floor4Interactable best = null;
        float bestDist = float.MaxValue;
        Vector2 playerPos = playerGO.transform.position;

        for (int i = 0; i < map.interactables.Count; i++)
        {
            Floor4Interactable inter = map.interactables[i];
            if (inter == null || !inter.CanInteract(this)) continue;

            float d = Vector2.Distance(playerPos, inter.transform.position);
            if (d <= inter.interactRange && d < bestDist)
            {
                bestDist = d;
                best = inter;
            }
        }

        nearestInteractable = best;
        hud.SetPrompt(best != null ? best.GetPromptText(this) : null);

        if (best != null && Keyboard.current != null &&
            (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame))
        {
            HandleInteraction(best);
        }
    }

    private void HandleInteraction(Floor4Interactable inter)
    {
        switch (inter.interactType)
        {
            case Floor4Interactable.InteractType.Door:
                if (inter.isLocked)
                {
                    SFXManager.Instance?.PlaySFX(SFXManager.SFXType.ClickDoor);
                    hud.ShowDialogue("Dark tendrils seal Room 403 shut. Something inside refuses to let me look.", 3.6f);
                }
                else
                {
                    audioSynth.PlayDoorCreak();
                    SFXManager.Instance?.PlaySFX(SFXManager.SFXType.ClickDoor);
                    inter.SetDoorOpen(true);
                }
                break;

            case Floor4Interactable.InteractType.LoungeSafePoint:
                hud.ShowDialogue("A warm floor lamp... the only steady light left on Floor 4.", 3.4f);
                break;

            case Floor4Interactable.InteractType.Room401Piano:
                audioSynth.PlayPianoThreeNotes();
                hud.ShowDialogue("The piano from my memory... Mom taught me this song.", 4.2f);
                break;

            case Floor4Interactable.InteractType.Room401TornPhoto:
                SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
                hud.ShowDialogue("A family photo on the table... Someone in a white coat was torn right out of the right side.", 4.6f);
                break;

            case Floor4Interactable.InteractType.Toilet401Mirror:
                if (!mirrorScarePlayed) StartCoroutine(PlayToilet401MirrorScare());
                else hud.ShowDialogue("Just my reflection in the cracked glass now... my hands won't stop shaking.", 3.6f);
                break;

            case Floor4Interactable.InteractType.Room402CrayonDrawing:
                SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
                hud.ShowDialogue("My old crayon drawing: \"Doctor visited Mom & Dad tonight — he gave me sweet candy to sleep.\"", 5.0f);
                break;

            case Floor4Interactable.InteractType.Toilet402MedicineCabinet:
                SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
                hud.ShowDialogue("An empty yellow sedative bottle prescribed by Grey Hill General... wait—these yellow capsules look identical to the medicine Mr. Graves asked me for on Floor 2...", 5.8f);
                break;

            case Floor4Interactable.InteractType.Room403BloodStain:
                hud.ShowDialogue("Mom... Dad... I'm finally here. Ten years of running ends tonight.", 4.2f);
                break;

            case Floor4Interactable.InteractType.Toilet403EvidenceSink:
                SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
                hud.ShowDialogue("A torn surgical glove and a cracked glass ampoule in the sink... the exact same sedative scent from the hospital.", 5.0f);
                break;

            case Floor4Interactable.InteractType.Room403ClosetShard:
                TriggerRoom403ClosetAndMemoryReview();
                break;
        }
    }

    private IEnumerator PlayToilet401MirrorScare()
    {
        mirrorScarePlayed = true;
        audioSynth.PlayMirrorKnock();
        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.22f, 0.16f);

        if (map.mirrorGhostSilhouette != null) map.mirrorGhostSilhouette.SetActive(true);
        yield return new WaitForSeconds(0.35f);
        if (map.mirrorGhostSilhouette != null) map.mirrorGhostSilhouette.SetActive(false);

        hud.ShowDialogue("Something enormous with glowing red eyes was standing right behind me in the mirror...!", 4.2f);
    }

    // ── Act I -> Act II: Pull Into Boss Domain ────────────────────────────────────

    private IEnumerator TriggerBossDomainPullCoroutine()
    {
        currentState = Floor4State.DomainWarpTransition;
        hud.SetPrompt(null);
        if (playerMovement != null) playerMovement.movementLocked = true;

        Rigidbody2D rb = playerGO.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (globalLight2D != null) globalLight2D.intensity = 0.03f;
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PowerDown);
        audioSynth.PlayBossRoar();

        // Spawn visible black shadow claws bursting from floor beneath Mia
        GameObject grabClaw = new GameObject("FloorGrabShadowClaw");
        grabClaw.transform.position = playerGO.transform.position + new Vector3(0.4f, -0.35f, 0f);
        grabClaw.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
        SpriteRenderer gsr = grabClaw.AddComponent<SpriteRenderer>();
        gsr.sprite = Floor4PixelSpriteFactory.GetBossClawHand();
        gsr.sortingLayerName = "Objects_Above";
        gsr.sortingOrder = 18;

        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.70f, 0.35f);
        hud.ShowDialogue("No—let go! It's pulling me under—!", 2.2f);

        float t = 0f;
        Vector3 startPos = playerGO.transform.position;
        while (t < 0.85f)
        {
            t += Time.deltaTime;
            grabClaw.transform.position = Vector3.Lerp(startPos + new Vector3(0.5f, -0.6f, 0f), startPos, t / 0.85f);
            yield return null;
        }

        hud.ShowScreenFlash(new Color(0.52f, 0.02f, 0.04f, 0.90f), 0.35f);
        hud.FadeOverlayTo(1f, 0.30f, Color.black);
        yield return new WaitForSeconds(0.35f);
        Destroy(grabClaw);

        // Seamless warp to Horizontal 2D Boss Domain (y = -120)
        currentState = Floor4State.BossDomain;
        domainController.EnterBossDomain(playerGO);
        hud.FadeOverlayTo(0f, 0.45f, Color.black);
    }

    // ── Act II -> Act III: Boss Domain Defeated -> Teleport Back To Safe Point ────

    public void OnBossDomainDefeated()
    {
        bossDefeated = true;
        GameState.Instance?.MarkFloor4BossDefeated();

        ApplyPostBossLoungeState();

        // Teleport back to Lounge Safe Point (-11, 0) with 3/3 HP
        playerGO.transform.position = map.loungeSafePoint;
        if (playerHealth != null)
        {
            playerHealth.OnZeroHPOverride = null;
            playerHealth.RestoreFullHealth();
        }
        if (playerMovement != null) playerMovement.movementLocked = false;
        if (flashlight != null) flashlight.ForceSetFlashlight(true);

        if (globalLight2D != null)
        {
            globalLight2D.intensity = 0.20f;
            globalLight2D.color = new Color(0.34f, 0.38f, 0.52f, 1f);
        }

        currentState = Floor4State.PostBossSilentWalk;
        hud.SetNormalSortOrder();
        hud.SetGameplayHUDVisible(true);
        hud.FadeOverlayTo(0f, 0.65f, Color.white);
        hud.ShowDialogue("I'm back in the lounge... the monster is gone. The door to my parents' room is open.", 5.4f);
    }

    private void ApplyPostBossLoungeState()
    {
        bossDefeated = true;
        if (map.room403ShadowBarrier != null) map.room403ShadowBarrier.SetActive(false);
        if (map.door403 != null)
        {
            map.door403.isLocked = false;
            map.door403.SetDoorOpen(true);
        }
        if (map.room403Moonlight != null) map.room403Moonlight.intensity = 0.95f;
        for (int i = 0; i < map.postBossClawScars.Count; i++)
        {
            if (map.postBossClawScars[i] != null) map.postBossClawScars[i].SetActive(true);
        }
    }

    // ── Act III -> Act IV: Room 403 Closet & Memory Review ────────────────────────

    private void TriggerRoom403ClosetAndMemoryReview()
    {
        if (currentState == Floor4State.MemoryReview || currentState == Floor4State.FinalChoiceModal) return;

        if (!memoryShardCollected)
        {
            memoryShardCollected = true;
            SFXManager.Instance?.PlaySFX(SFXManager.SFXType.PickupItem);
            if (memoryShard4Item != null && InventoryManager.Instance != null)
            {
                InventoryManager.Instance.AddItem(memoryShard4Item);
            }
            if (GameState.HasInstance)
            {
                GameState.Instance.AddItem("memory_shard_4");
            }
        }

        currentState = Floor4State.MemoryReview;
        if (playerMovement != null) playerMovement.movementLocked = true;
        Rigidbody2D rb = playerGO.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        audioSynth.SetPostBossPianoVolume(0.18f);
        memoryDirector.StartMemoryReview(OnMemoryReviewCompleted);
    }

    private void OnMemoryReviewCompleted()
    {
        GameState.Instance?.MarkFloor4MemoryReviewed();
        currentState = Floor4State.FinalChoiceModal;
        OpenFinalChoiceModal();
    }

    // ── Act V: Branching Final Choice Modal ───────────────────────────────────────

    private void OpenFinalChoiceModal()
    {
        hud.ShowFinalChoiceModal(
            policeCallback: () => StartCoroutine(TransitionToEndingScene("CutsceneGoodEnding")),
            gravesCallback: () => StartCoroutine(TransitionToEndingScene("CutsceneBadEnding"))
        );
    }

    private IEnumerator TransitionToEndingScene(string targetScene)
    {
        hud.FadeOverlayTo(1f, 0.75f, Color.black);
        yield return new WaitForSecondsRealtime(0.80f);
        SceneManager.LoadScene(targetScene);
    }
}
