using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Act IV — Room 403 Memory Review & The Shocking Doctor Twist.
/// Plays a 4-beat in-engine flashback inside Room 403 with:
/// - Closet-slat POV shutters echoing Floor 3 hiding
/// - Cold sepia-to-crimson lighting & lightning flashes
/// - Live world-space ghost actors re-enacting the night of the 14th (02:00 AM)
/// - Dramatic reveal of the Bald Hospital Doctor (balddoctoridle.png) echoing Chapter 1's Doctor line
/// - Supports Space/E/Click to advance, smooth auto-advance, and optional Skip button after 2s.
/// NEVER accuses Mr. Graves explicitly — keeps both branching choices genuinely tense!
/// </summary>
public class Floor4MemoryReviewDirector : MonoBehaviour
{
    private Floor4HUDAndUI hud;
    private Floor4AudioSynth audioSynth;
    private Light2D globalLight2D;
    private CinemachineCamera cinemachineCamera;
    private Transform ghostStageRoot;
    private Material unlitMaterial;

    private Sprite doctorSprite;
    private Sprite childMiaSprite;

    private readonly List<GameObject> spawnedGhosts = new List<GameObject>();
    private bool skipRequested;
    private bool isRunning;

    public void Initialize(
        Floor4HUDAndUI hudUI,
        Floor4AudioSynth synth,
        Light2D globalLight,
        CinemachineCamera cam,
        Transform stageRoot,
        Material unlitMat,
        Sprite doctorPortrait,
        Sprite childMiaIdle)
    {
        hud = hudUI;
        audioSynth = synth;
        globalLight2D = globalLight;
        cinemachineCamera = cam;
        ghostStageRoot = stageRoot;
        unlitMaterial = unlitMat;
        doctorSprite = doctorPortrait;
        childMiaSprite = childMiaIdle;
    }

    public void StartMemoryReview(Action onComplete)
    {
        if (isRunning) return;
        StartCoroutine(RunMemoryReviewCoroutine(onComplete));
    }

    private IEnumerator RunMemoryReviewCoroutine(Action onComplete)
    {
        isRunning = true;
        skipRequested = false;

        Color prevLightColor = globalLight2D != null ? globalLight2D.color : Color.white;
        float prevLightIntensity = globalLight2D != null ? globalLight2D.intensity : 0.2f;
        float prevOrtho = cinemachineCamera != null ? cinemachineCamera.Lens.OrthographicSize : 4.5f;
        Transform prevFollow = cinemachineCamera != null ? cinemachineCamera.Follow : null;

        hud.SetGameplayHUDVisible(false);
        hud.SetPrompt(null);
        hud.SetClosetPovActive(true, gapWidth: 360f);

        if (cinemachineCamera != null && ghostStageRoot != null)
        {
            cinemachineCamera.Follow = ghostStageRoot;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = 3.4f;
            cinemachineCamera.Lens = lens;
        }

        if (globalLight2D != null)
        {
            globalLight2D.color = new Color(0.55f, 0.42f, 0.34f, 1f); // Cold sepia
            globalLight2D.intensity = 0.28f;
        }

        // Enable Skip button after 2 seconds
        StartCoroutine(EnableSkipAfterDelay(2.0f));

        // ── BEAT 1: THE AMBUSH (02:00 AM) ─────────────────────────────────────────
        SpawnGhost("Ghost_Father", new Vector3(-1.4f, 0.3f, 0f), Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false), new Color(0.85f, 0.88f, 0.96f, 0.78f));
        SpawnGhost("Ghost_Mother", new Vector3(-0.6f, 0.2f, 0f), Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false), new Color(0.85f, 0.88f, 0.96f, 0.72f));
        GameObject ghostNeighbor = SpawnGhost("Ghost_Neighbor", new Vector3(1.2f, -0.3f, 0f), Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false), new Color(0.75f, 0.82f, 0.94f, 0.75f));
        SpawnGhost("Ghost_ChildMia", new Vector3(-2.4f, 1.0f, 0f),
            childMiaSprite != null ? childMiaSprite : Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(true),
            new Color(0.95f, 0.92f, 0.96f, 0.85f));

        yield return ShowBeatLine("FATHER (02:00 AM)",
            "\"You forged those patient death reports—I'm handing the files to the police tonight!\"", 4.6f);
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        if (ghostNeighbor != null) ghostNeighbor.transform.localPosition = new Vector3(-1.8f, 0.9f, 0f);
        yield return ShowBeatLine("NEIGHBOR WITH GLASSES",
            "\"Mia! Get inside the closet, cover your ears—don't look out!\"", 4.4f);
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        // ── BEAT 2: THE KILLING (02:04 AM) ────────────────────────────────────────
        if (globalLight2D != null)
        {
            globalLight2D.color = new Color(0.72f, 0.16f, 0.18f, 1f); // Shift sepia -> crimson
            globalLight2D.intensity = 0.22f;
        }
        hud.ShowScreenFlash(new Color(0.95f, 0.96f, 1.0f, 0.88f), 0.35f);
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.MonsterAttack);
        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.32f, 0.24f);

        yield return ShowBeatLine("MEMORY — 02:04 AM",
            "Lightning tears across the bedroom. A glint of steel... a muffled cry... then unbearable silence.", 4.6f);
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        // ── BEAT 3: THE SHOCKING REVEAL — BALD HOSPITAL DOCTOR (02:08 AM) ─────────
        ClearGhosts();
        audioSynth?.PlayDoorCreak();

        // Closet slats slowly slide open wider!
        float openT = 0f;
        while (openT < 1.0f && !skipRequested)
        {
            openT += Time.deltaTime;
            hud.SetClosetShutterGap(Mathf.Lerp(360f, 1180f, Mathf.SmoothStep(0f, 1f, openT)));
            yield return null;
        }
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        // Spawn live Doctor ghost silhouette + large sharp framed Doctor reveal card
        SpawnGhost("Ghost_Doctor", new Vector3(0f, 0.25f, 0f),
            doctorSprite != null ? doctorSprite : Floor4PixelSpriteFactory.GetGhostSilhouetteSprite(false),
            new Color(1f, 0.88f, 0.88f, 0.92f), scale: 1.55f);

        hud.ShowScreenFlash(new Color(0.95f, 0.14f, 0.16f, 0.72f), 0.45f);
        audioSynth?.TickHeartbeat(1.0f);
        hud.SetRevealCardVisible(true, doctorSprite, "02:08 AM — GREY HILL HOSPITAL DOCTOR");

        yield return ShowBeatLine("THE DOCTOR",
            "\"Shhh... don't cry, Mia. You had a terrible little accident tonight.\"", 4.5f);
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        // Exact echo of Chapter 1 Doctor.asset!
        yield return ShowBeatLine("THE DOCTOR",
            "\"It's okay, little sweetie. You lost your memory... Take a rest now. You will go to a new home tomorrow.\"", 5.4f);
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        // Syringe whiteout flash
        hud.ShowScreenFlash(Color.white, 0.75f);
        audioSynth?.PlayDomainShatter();
        yield return new WaitForSeconds(0.55f);

        // ── BEAT 4: AWAKENING TO THE TRUTH (PRESENT DAY) ──────────────────────────
        ClearGhosts();
        hud.SetClosetPovActive(false);
        if (globalLight2D != null)
        {
            globalLight2D.color = prevLightColor;
            globalLight2D.intensity = prevLightIntensity;
        }
        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = prevFollow;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = prevOrtho;
            cinemachineCamera.Lens = lens;
        }

        yield return ShowBeatLine("MIA",
            "\"No... NO! The doctor who cared for me at the hospital... the man who told me to forget... HE murdered my parents!\"", 5.2f);
        if (skipRequested) { FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete); yield break; }

        yield return ShowBeatLine("MIA",
            "\"And that monster in the hall was my own mind trying to stop me from opening this door...\"", 4.6f);

        FinishCleanup(prevLightColor, prevLightIntensity, prevOrtho, prevFollow, onComplete);
    }

    private IEnumerator EnableSkipAfterDelay(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (isRunning && !skipRequested)
        {
            hud.SetSkipReviewButtonVisible(true, () => skipRequested = true);
        }
    }

    private IEnumerator ShowBeatLine(string speaker, string body, float autoAdvanceSeconds)
    {
        hud.ShowDialogue(body, -1f, speaker);
        float elapsed = 0f;
        // Brief guard so holding E from interacting doesn't skip Beat 1 instantaneously
        yield return new WaitForSecondsRealtime(0.22f);

        while (elapsed < autoAdvanceSeconds && !skipRequested)
        {
            elapsed += Time.unscaledDeltaTime;
            bool advancePressed =
                (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame)) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            if (advancePressed)
            {
                if (hud.IsDialogueTyping)
                {
                    hud.CompleteTypingImmediately();
                }
                else
                {
                    break;
                }
            }
            yield return null;
        }
    }

    private GameObject SpawnGhost(string label, Vector3 localPos, Sprite sprite, Color tint, float scale = 1.25f)
    {
        if (ghostStageRoot == null || sprite == null) return null;
        GameObject go = new GameObject(label);
        go.transform.SetParent(ghostStageRoot, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = tint;
        if (unlitMaterial != null) sr.sharedMaterial = unlitMaterial;
        sr.sortingLayerName = "Characters";
        sr.sortingOrder = 12;
        spawnedGhosts.Add(go);
        return go;
    }

    private void ClearGhosts()
    {
        for (int i = 0; i < spawnedGhosts.Count; i++)
        {
            if (spawnedGhosts[i] != null) Destroy(spawnedGhosts[i]);
        }
        spawnedGhosts.Clear();
    }

    private void FinishCleanup(Color prevColor, float prevIntensity, float prevOrtho, Transform prevFollow, Action onComplete)
    {
        ClearGhosts();
        hud.SetClosetPovActive(false);
        hud.HideDialogue();

        if (globalLight2D != null)
        {
            globalLight2D.color = prevColor;
            globalLight2D.intensity = prevIntensity;
        }
        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = prevFollow;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = prevOrtho;
            cinemachineCamera.Lens = lens;
        }

        isRunning = false;
        onComplete?.Invoke();
    }
}
