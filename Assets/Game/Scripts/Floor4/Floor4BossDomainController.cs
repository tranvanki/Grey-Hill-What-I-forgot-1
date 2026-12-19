using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controls Act II — The Horizontal 2D Side-Scroller Boss Domain ("Mario View") at y = -120 (x = 0..72).
/// - Locks top-down PlayerMovement.movementLocked = true and drives AdultMia along a crisp 1D floorboard lane.
/// - D / RightArrow (+ Shift sprint) advances Right; tapping A / LeftArrow executes a snappy Backstep Evade
///   (-2.8u over 0.24s, 0.50s cooldown, 0.12s peak dodge grace), while holding A retreats continuously.
/// - Mid-Domain checkpoint at x = 36, instant respawn (< 1.2s) on lethal 3 HP claw hit, and Domain Shatter
///   victory sequence at x >= 70 returning Mia to the Top-Down Lounge Safe Point.
/// </summary>
public class Floor4BossDomainController : MonoBehaviour
{
    public const float DomainFloorY = -120.0f;
    public const float DomainMinX = 1.0f;
    public const float DomainMaxX = 70.5f;
    public const float CheckpointX = 36.0f;
    public const float VictoryDoorX = 70.0f;

    [Header("Movement & Backstep Tuning")]
    public float walkRightSpeed = 4.0f;
    public float sprintRightSpeed = 6.4f;
    public float retreatLeftSpeed = 4.2f;
    public float backstepDistance = 2.8f;
    public float backstepDuration = 0.24f;
    public float backstepCooldown = 0.50f;
    public float backstepGraceWindow = 0.12f;

    private Floor4Controller masterController;
    private Floor4GiantBoss boss;
    private Floor4HUDAndUI hud;
    private Floor4AudioSynth audioSynth;
    private List<Floor4DestructibleProp> destructibleProps;
    private List<Light2D> domainCeilingLights;

    private Transform playerTransform;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private UnityEngine.Animator playerAnimator;
    private FlashlightController playerFlashlight;
    private Rigidbody2D playerRb;

    private CinemachineCamera cinemachineCamera;
    private Light2D globalLight2D;
    private Transform domainCameraTarget;
    private float savedOrthoSize = 4.5f;

    private bool domainActive;
    private bool isRespawning;
    private bool victoryTriggered;
    private bool checkpointReached;
    private float domainRespawnX = 2.0f;

    // Backstep evade state
    private bool isBackstepping;
    private float backstepTimer;
    private float backstepCooldownTimer;
    private float backstepStartX;
    private float backstepTargetX;

    // Foot dust particles
    private readonly List<(Transform tr, SpriteRenderer sr, Vector2 vel, float t)> footDust =
        new List<(Transform, SpriteRenderer, Vector2, float)>();

    public bool IsDomainActive => domainActive && !isRespawning && !victoryTriggered;
    public float MiaX => playerTransform != null ? playerTransform.position.x : 0f;
    public bool IsInEvadeGraceWindow => isBackstepping && backstepTimer >= 0.03f && backstepTimer <= (0.03f + backstepGraceWindow);

    public void Initialize(
        Floor4Controller master,
        Floor4GiantBoss giantBoss,
        Floor4HUDAndUI hudUI,
        Floor4AudioSynth synth,
        List<Floor4DestructibleProp> props,
        List<Light2D> ceilingLights,
        CinemachineCamera cam,
        Light2D globalLight)
    {
        masterController = master;
        boss = giantBoss;
        hud = hudUI;
        audioSynth = synth;
        destructibleProps = props;
        domainCeilingLights = ceilingLights;
        cinemachineCamera = cam;
        globalLight2D = globalLight;

        GameObject camTargetGO = new GameObject("DomainCameraTarget");
        camTargetGO.transform.SetParent(transform, false);
        domainCameraTarget = camTargetGO.transform;
    }

    public void EnterBossDomain(GameObject playerGO)
    {
        if (playerGO == null) return;

        playerTransform = playerGO.transform;
        playerMovement = playerGO.GetComponent<PlayerMovement>();
        playerHealth = playerGO.GetComponent<PlayerHealth>();
        playerAnimator = playerGO.GetComponent<UnityEngine.Animator>();
        playerFlashlight = playerGO.GetComponentInChildren<FlashlightController>(true);
        playerRb = playerGO.GetComponent<Rigidbody2D>();

        if (playerMovement != null) playerMovement.movementLocked = true;
        if (playerRb != null) playerRb.linearVelocity = Vector2.zero;

        checkpointReached = false;
        domainRespawnX = 2.0f;
        isRespawning = false;
        victoryTriggered = false;
        isBackstepping = false;
        backstepCooldownTimer = 0f;

        ResetAllDestructibleProps();

        playerTransform.position = new Vector3(domainRespawnX, DomainFloorY, 0f);
        if (playerFlashlight != null)
        {
            playerFlashlight.UnlockFlashlight();
            playerFlashlight.ForceSetFlashlight(true);
            playerFlashlight.SetFacingDirection(Vector2.right);
        }

        if (playerHealth != null)
        {
            playerHealth.ConfigureHealth(3, 3);
            playerHealth.OnZeroHPOverride = HandleDomainZeroHP;
        }

        if (cinemachineCamera != null)
        {
            savedOrthoSize = cinemachineCamera.Lens.OrthographicSize;
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = 4.4f;
            cinemachineCamera.Lens = lens;

            UpdateCameraTargetPosition(immediate: true);
            cinemachineCamera.Follow = domainCameraTarget;
        }

        if (globalLight2D != null)
        {
            globalLight2D.intensity = 0.22f;
            globalLight2D.color = new Color(0.38f, 0.16f, 0.22f, 1f);
        }

        domainActive = true;
        boss.ResetAtPosition(domainRespawnX + 7.2f, resetTutorialCount: true);
        hud?.SetBossDomainHUDVisible(true);
        hud?.UpdateBossDomainProgress(0f);
        hud?.ShowDialogue("Run toward the white door on the right! [D / Right + Shift] Sprint  |  [Tap A / Left] Step Back when the floor glows red!", 5.2f);
    }

    public void ExitBossDomainCleanup()
    {
        domainActive = false;
        isRespawning = false;
        boss?.SetBossActive(false);
        hud?.SetBossDomainHUDVisible(false);

        if (cinemachineCamera != null)
        {
            var lens = cinemachineCamera.Lens;
            lens.OrthographicSize = savedOrthoSize;
            cinemachineCamera.Lens = lens;
            if (playerTransform != null) cinemachineCamera.Follow = playerTransform;
        }

        if (playerMovement != null) playerMovement.movementLocked = false;
        ClearFootDust();
    }

    public void ShowEvadeTutorialCue(float duration)
    {
        hud?.ShowEvadeCue("[A] STEP BACK TO EVADE!", duration);
    }

    public void OnMiaHitByBoss(GameObject bossSource)
    {
        if (!IsDomainActive || playerHealth == null) return;
        // Exact spec: 3 HP lethal hit (1-hit kill)
        playerHealth.TakeDamage(3, bossSource);
    }

    private void HandleDomainZeroHP()
    {
        if (isRespawning || victoryTriggered) return;
        StartCoroutine(RespawnInBossDomainCoroutine());
    }

    private IEnumerator RespawnInBossDomainCoroutine()
    {
        isRespawning = true;
        isBackstepping = false;
        if (playerAnimator != null) playerAnimator.SetFloat("speed", 0f);

        hud?.ShowScreenFlash(new Color(0.55f, 0.02f, 0.04f, 0.88f), 0.40f);
        hud?.FadeOverlayTo(1f, 0.32f);
        hud?.ShowDialogue("Its claws tore through the hall... Don't push into the red zone — press [A] to step back!", 1.4f);

        yield return new WaitForSeconds(0.45f);

        // Instant checkpoint reset (< 1.2s total downtime!)
        playerHealth?.RestoreFullHealth();
        playerTransform.position = new Vector3(domainRespawnX, DomainFloorY, 0f);
        if (playerFlashlight != null) playerFlashlight.SetFacingDirection(Vector2.right);

        ResetPropsAheadOf(domainRespawnX - 2f);
        boss.ResetAtPosition(Mathf.Min(68.0f, domainRespawnX + 7.0f), resetTutorialCount: false);
        UpdateCameraTargetPosition(immediate: true);

        hud?.FadeOverlayTo(0f, 0.35f);
        yield return new WaitForSeconds(0.35f);

        isRespawning = false;
    }

    private void Update()
    {
        UpdateFootDust(Time.deltaTime);

        if (!domainActive || isRespawning || victoryTriggered || playerTransform == null) return;

        float dt = Time.deltaTime;
        if (backstepCooldownTimer > 0f) backstepCooldownTimer -= dt;

        UpdateDomainLightingFlicker();
        HandleHorizontalInput(dt);
        UpdateCameraTargetPosition(immediate: false);

        float progress = Mathf.Clamp01((playerTransform.position.x - DomainMinX) / (VictoryDoorX - DomainMinX));
        hud?.UpdateBossDomainProgress(progress);

        // Heartbeat ramps up as Boss looms closer
        if (boss != null && boss.IsDangerActive)
        {
            float dist = Mathf.Abs(boss.BossX - playerTransform.position.x);
            float hb = Mathf.Clamp01(1f - (dist - 2.5f) / 7.5f);
            audioSynth?.TickHeartbeat(hb);
        }

        // Mid-domain checkpoint at x = 36
        if (!checkpointReached && playerTransform.position.x >= CheckpointX)
        {
            checkpointReached = true;
            domainRespawnX = CheckpointX;
            hud?.ShowToast("CHECKPOINT REACHED", 2.2f);
        }

        // Win condition: reach glowing Room 403 doorway at x >= 70
        if (playerTransform.position.x >= VictoryDoorX)
        {
            StartCoroutine(DomainVictorySequence());
        }
    }

    private void HandleHorizontalInput(float dt)
    {
        Keyboard kb = Keyboard.current;
        bool holdRight = kb != null && (kb.dKey.isPressed || kb.rightArrowKey.isPressed);
        bool holdLeft = kb != null && (kb.aKey.isPressed || kb.leftArrowKey.isPressed);
        bool tapLeft = kb != null && (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame);
        bool holdShift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);

        // Tap A / LeftArrow triggers crisp Backstep Evade burst
        if (tapLeft && !isBackstepping && backstepCooldownTimer <= 0f)
        {
            isBackstepping = true;
            backstepTimer = 0f;
            backstepCooldownTimer = backstepCooldown;
            backstepStartX = playerTransform.position.x;
            backstepTargetX = Mathf.Max(DomainMinX, backstepStartX - backstepDistance);
            audioSynth?.PlayBackstepScuffle();
            SpawnBackstepDust(playerTransform.position);
        }

        float currentX = playerTransform.position.x;
        float nextX = currentX;
        float animMoveX = 1f;
        float animSpeed = 0f;

        if (isBackstepping)
        {
            backstepTimer += dt;
            float u = Mathf.Clamp01(backstepTimer / backstepDuration);
            // Fast ease-out deceleration curve
            float eased = 1f - (1f - u) * (1f - u);
            nextX = Mathf.Lerp(backstepStartX, backstepTargetX, eased);
            animMoveX = -1f;
            animSpeed = 6.0f;

            if (backstepTimer >= backstepDuration)
            {
                isBackstepping = false;
            }
        }
        else
        {
            if (holdLeft && !holdRight)
            {
                nextX -= retreatLeftSpeed * dt;
                animMoveX = -1f;
                animSpeed = retreatLeftSpeed;
            }
            else if (holdRight && !holdLeft)
            {
                float spd = holdShift ? sprintRightSpeed : walkRightSpeed;
                nextX += spd * dt;
                animMoveX = 1f;
                animSpeed = spd;
            }
            else
            {
                animMoveX = 1f;
                animSpeed = 0f;
            }
        }

        // Clamp within Domain corridor and respect Boss body blocker when Boss is rearing up
        float maxAllowedX = DomainMaxX;
        if (boss != null && boss.IsBlockingForward)
        {
            maxAllowedX = Mathf.Min(maxAllowedX, boss.BossX - 1.2f);
        }

        nextX = Mathf.Clamp(nextX, DomainMinX, maxAllowedX);
        playerTransform.position = new Vector3(nextX, DomainFloorY, 0f);
        if (playerRb != null) playerRb.linearVelocity = Vector2.zero;

        // Drive AdultMia Animator cleanly
        if (playerAnimator != null)
        {
            playerAnimator.SetFloat("MoveX", animMoveX);
            playerAnimator.SetFloat("MoveY", 0f);
            playerAnimator.SetFloat("speed", animSpeed);
        }

        if (playerFlashlight != null)
        {
            playerFlashlight.SetFacingDirection(animMoveX < 0f ? Vector2.left : Vector2.right);
        }
    }

    private void UpdateCameraTargetPosition(bool immediate)
    {
        if (domainCameraTarget == null || playerTransform == null) return;
        float targetX = Mathf.Clamp(playerTransform.position.x + 2.8f, 6.5f, 65.5f);
        Vector3 desired = new Vector3(targetX, DomainFloorY + 2.6f, -10f);
        domainCameraTarget.position = immediate
            ? desired
            : Vector3.Lerp(domainCameraTarget.position, desired, Time.deltaTime * 8.5f);
    }

    private void UpdateDomainLightingFlicker()
    {
        if (domainCeilingLights == null) return;
        bool inZone3 = playerTransform.position.x >= 48f;
        for (int i = 0; i < domainCeilingLights.Count; i++)
        {
            Light2D l = domainCeilingLights[i];
            if (l == null) continue;
            float wave = Mathf.Sin(Time.time * (inZone3 ? 11f : 4.2f) + i * 1.9f);
            l.intensity = inZone3
                ? (wave > 0.1f ? 1.5f : 0.25f)
                : (0.75f + 0.35f * wave);
        }
    }

    private IEnumerator DomainVictorySequence()
    {
        victoryTriggered = true;
        domainActive = false;
        if (playerAnimator != null) playerAnimator.SetFloat("speed", 0f);

        audioSynth?.PlayDomainShatter();
        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.45f, 0.26f);
        boss?.PlayShatterAndVanish();

        hud?.ShowScreenFlash(Color.white, 0.90f);
        hud?.FadeOverlayTo(1f, 0.45f, Color.white);
        yield return new WaitForSeconds(0.90f);

        ExitBossDomainCleanup();
        masterController?.OnBossDomainDefeated();
    }

    private void ResetAllDestructibleProps()
    {
        if (destructibleProps == null) return;
        for (int i = 0; i < destructibleProps.Count; i++)
        {
            destructibleProps[i]?.ResetProp();
        }
    }

    private void ResetPropsAheadOf(float minX)
    {
        if (destructibleProps == null) return;
        for (int i = 0; i < destructibleProps.Count; i++)
        {
            if (destructibleProps[i] != null && destructibleProps[i].transform.position.x >= minX)
            {
                destructibleProps[i].ResetProp();
            }
        }
    }

    private void SpawnBackstepDust(Vector3 feetPos)
    {
        Sprite sq = Floor4PixelSpriteFactory.GetWhiteSquare();
        for (int i = 0; i < 6; i++)
        {
            GameObject go = new GameObject("BackstepDust");
            go.transform.position = feetPos + new Vector3(Random.Range(-0.2f, 0.3f), -0.35f + Random.Range(0f, 0.2f), 0f);
            go.transform.localScale = Vector3.one * Random.Range(0.9f, 1.6f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sq;
            sr.sortingLayerName = "Objects_Above";
            sr.sortingOrder = 14;
            sr.color = new Color(0.75f, 0.70f, 0.65f, 0.65f);
            footDust.Add((go.transform, sr, new Vector2(Random.Range(0.8f, 2.4f), Random.Range(0.4f, 1.4f)), 0f));
        }
    }

    private void UpdateFootDust(float dt)
    {
        for (int i = footDust.Count - 1; i >= 0; i--)
        {
            var d = footDust[i];
            if (d.tr == null) { footDust.RemoveAt(i); continue; }
            d.t += dt;
            if (d.t >= 0.35f)
            {
                Destroy(d.tr.gameObject);
                footDust.RemoveAt(i);
                continue;
            }
            d.tr.position += (Vector3)(d.vel * dt);
            d.tr.localScale += Vector3.one * (dt * 1.8f);
            Color c = d.sr.color;
            c.a = 0.65f * (1f - d.t / 0.35f);
            d.sr.color = c;
            footDust[i] = d;
        }
    }

    private void ClearFootDust()
    {
        for (int i = 0; i < footDust.Count; i++)
        {
            if (footDust[i].tr != null) Destroy(footDust[i].tr.gameObject);
        }
        footDust.Clear();
    }
}
