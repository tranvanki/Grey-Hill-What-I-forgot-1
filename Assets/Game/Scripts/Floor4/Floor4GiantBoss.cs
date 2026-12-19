using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The Giant Hunched Nightmare Boss of Floor 4 (Act II Horizontal 2D Side-Scroller Domain).
/// - 3.8x Mia's height, hunched forward ~35 deg, NO knife — oversized articulated black arm & 4-clawed hand.
/// - Slow, heavy, telegraphed attacks across 3 escalating zones (x = 0..72).
/// - Deals 3 HP per hit (1-hit lethal kill) + smashes destructible hotel furniture into bouncing pixel debris.
/// - Implements IDangerSource for CombatVFXManager proximity tension vignette.
/// </summary>
public class Floor4GiantBoss : MonoBehaviour, IDangerSource
{
    public enum BossState
    {
        Inactive,
        Stalking,
        Telegraph,
        SlamImpact,
        Recovery,
        DoublePullback,
        Shattered
    }

    private const float FloorY = -120.0f;

    [Header("Runtime State")]
    public BossState currentState = BossState.Inactive;

    private Floor4BossDomainController domainController;
    private Floor4AudioSynth audioSynth;
    private List<Floor4DestructibleProp> destructibleProps;

    // Articulated rig transforms
    private Transform torsoRoot;
    private Transform headPivot;
    private Transform shoulderPivot;
    private Transform forearmPivot;
    private Transform clawPivot;
    private SpriteRenderer eyesRenderer;
    private Light2D bossRedEyeLight;

    // Crimson floor danger zone telegraph
    private GameObject dangerZoneGO;
    private SpriteRenderer dangerZoneSR;

    // State timers & strike tracking
    private float stateTimer;
    private float stateDuration;
    private float strikeCenterX;
    private float strikeMinX;
    private float strikeMaxX;
    private bool impactAppliedThisSwing;
    private bool doubleSwingPending;
    private int totalAttacksStarted;
    private float footstepTimer;
    private float breatheClock;

    // IDangerSource
    public bool IsDangerActive => currentState != BossState.Inactive && currentState != BossState.Shattered && gameObject.activeInHierarchy;
    public Vector3 WorldPosition => transform.position;
    public float AttackRange => 4.6f;
    public float WarningRange => 9.5f;

    public bool IsBlockingForward => currentState == BossState.Telegraph || currentState == BossState.SlamImpact || currentState == BossState.DoublePullback;
    public float BossX => transform.position.x;

    public void BuildRig(Material litMaterial, Material unlitMaterial)
    {
        gameObject.layer = 3; // Monster layer

        // Torso (3.8x Mia's height; BossTorso sprite is 64x88 @ 32PPU = 2.0 x 2.75 units -> scale 1.48 => ~4.07u tall)
        GameObject torsoGO = new GameObject("HunchedTorso");
        torsoGO.transform.SetParent(transform, false);
        torsoGO.transform.localPosition = Vector3.zero;
        torsoGO.transform.localScale = new Vector3(1.52f, 1.48f, 1f);
        SpriteRenderer torsoSR = torsoGO.AddComponent<SpriteRenderer>();
        torsoSR.sprite = Floor4PixelSpriteFactory.GetBossTorso();
        if (litMaterial != null) torsoSR.sharedMaterial = litMaterial;
        torsoSR.sortingLayerName = "Characters";
        torsoSR.sortingOrder = 6;
        torsoRoot = torsoGO.transform;

        // Head tucked low under hunched shoulders
        GameObject headGO = new GameObject("BossHead");
        headGO.transform.SetParent(torsoRoot, false);
        headGO.transform.localPosition = new Vector3(-0.55f, 1.92f, 0f);
        SpriteRenderer headSR = headGO.AddComponent<SpriteRenderer>();
        headSR.sprite = Floor4PixelSpriteFactory.GetBossHead();
        if (litMaterial != null) headSR.sharedMaterial = litMaterial;
        headSR.sortingLayerName = "Characters";
        headSR.sortingOrder = 7;
        headPivot = headGO.transform;

        // Unlit glowing crimson eyes
        GameObject eyesGO = new GameObject("GlowingRedEyes");
        eyesGO.transform.SetParent(headPivot, false);
        eyesGO.transform.localPosition = new Vector3(-0.22f, 0.08f, 0f);
        eyesRenderer = eyesGO.AddComponent<SpriteRenderer>();
        eyesRenderer.sprite = Floor4PixelSpriteFactory.GetBossGlowingEyes();
        if (unlitMaterial != null) eyesRenderer.sharedMaterial = unlitMaterial;
        eyesRenderer.sortingLayerName = "Characters";
        eyesRenderer.sortingOrder = 9;

        GameObject eyeLightGO = new GameObject("BossEyeLight2D");
        eyeLightGO.transform.SetParent(headPivot, false);
        eyeLightGO.transform.localPosition = new Vector3(-0.35f, 0.05f, 0f);
        bossRedEyeLight = eyeLightGO.AddComponent<Light2D>();
        bossRedEyeLight.lightType = Light2D.LightType.Point;
        bossRedEyeLight.color = new Color(0.95f, 0.14f, 0.16f, 1f);
        bossRedEyeLight.intensity = 1.4f;
        bossRedEyeLight.pointLightOuterRadius = 4.6f;
        bossRedEyeLight.pointLightInnerRadius = 0.6f;

        // Articulated Giant Black Arm: Shoulder -> Upper Arm -> Forearm -> Oversized 4-Clawed Hand
        GameObject shoulderGO = new GameObject("ShoulderPivot");
        shoulderGO.transform.SetParent(torsoRoot, false);
        shoulderGO.transform.localPosition = new Vector3(-0.35f, 1.62f, 0f);
        SpriteRenderer upperSR = shoulderGO.AddComponent<SpriteRenderer>();
        upperSR.sprite = Floor4PixelSpriteFactory.GetBossArmSegment();
        if (litMaterial != null) upperSR.sharedMaterial = litMaterial;
        upperSR.sortingLayerName = "Characters";
        upperSR.sortingOrder = 8;
        shoulderPivot = shoulderGO.transform;

        GameObject forearmGO = new GameObject("ForearmPivot");
        forearmGO.transform.SetParent(shoulderPivot, false);
        forearmGO.transform.localPosition = new Vector3(-1.22f, 0f, 0f);
        SpriteRenderer foreSR = forearmGO.AddComponent<SpriteRenderer>();
        foreSR.sprite = Floor4PixelSpriteFactory.GetBossArmSegment();
        if (litMaterial != null) foreSR.sharedMaterial = litMaterial;
        foreSR.sortingLayerName = "Characters";
        foreSR.sortingOrder = 8;
        forearmPivot = forearmGO.transform;

        GameObject clawGO = new GameObject("ClawHandPivot");
        clawGO.transform.SetParent(forearmPivot, false);
        clawGO.transform.localPosition = new Vector3(-1.18f, 0f, 0f);
        clawGO.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
        SpriteRenderer clawSR = clawGO.AddComponent<SpriteRenderer>();
        clawSR.sprite = Floor4PixelSpriteFactory.GetBossClawHand();
        if (litMaterial != null) clawSR.sharedMaterial = litMaterial;
        clawSR.sortingLayerName = "Characters";
        clawSR.sortingOrder = 11;
        clawPivot = clawGO.transform;

        // Crimson floor danger zone indicator (unlit)
        dangerZoneGO = new GameObject("BossDangerZone");
        dangerZoneGO.transform.SetParent(transform.parent, true);
        dangerZoneSR = dangerZoneGO.AddComponent<SpriteRenderer>();
        dangerZoneSR.sprite = Floor4PixelSpriteFactory.GetHazardFloorZone();
        if (unlitMaterial != null) dangerZoneSR.sharedMaterial = unlitMaterial;
        dangerZoneSR.sortingLayerName = "Floor_Details";
        dangerZoneSR.sortingOrder = 9;
        dangerZoneGO.SetActive(false);
    }

    public void Initialize(Floor4BossDomainController controller, Floor4AudioSynth synth, List<Floor4DestructibleProp> props)
    {
        domainController = controller;
        audioSynth = synth;
        destructibleProps = props;
        SetBossActive(false);
    }

    private void OnEnable()
    {
        CombatVFXManager.RegisterDangerSource(this);
    }

    private void OnDisable()
    {
        CombatVFXManager.UnregisterDangerSource(this);
        if (dangerZoneGO != null) dangerZoneGO.SetActive(false);
    }

    public void SetBossActive(bool active)
    {
        gameObject.SetActive(active);
        if (!active)
        {
            currentState = BossState.Inactive;
            if (dangerZoneGO != null) dangerZoneGO.SetActive(false);
        }
    }

    public void ResetAtPosition(float startX, bool resetTutorialCount)
    {
        SetBossActive(true);
        transform.position = new Vector3(startX, FloorY - 0.35f, 0f);
        currentState = BossState.Stalking;
        stateTimer = 0f;
        stateDuration = 1.65f;
        impactAppliedThisSwing = false;
        doubleSwingPending = false;
        if (resetTutorialCount) totalAttacksStarted = 0;
        if (dangerZoneGO != null) dangerZoneGO.SetActive(false);
        SetPoseAngles(32f, 24f, -15f, 0f);
    }

    public void PlayShatterAndVanish()
    {
        currentState = BossState.Shattered;
        if (dangerZoneGO != null) dangerZoneGO.SetActive(false);
        SetBossActive(false);
    }

    private int GetZone(float miaX)
    {
        if (miaX >= 48f) return 3;
        if (miaX >= 24f) return 2;
        return 1;
    }

    private void Update()
    {
        if (currentState == BossState.Inactive || currentState == BossState.Shattered) return;
        if (domainController == null || !domainController.IsDomainActive) return;

        float dt = Time.deltaTime;
        breatheClock += dt;
        float miaX = domainController.MiaX;
        int zone = GetZone(miaX);

        // Breathing hunch motion on torso & head
        if (torsoRoot != null)
        {
            float bob = Mathf.Sin(breatheClock * 2.2f) * 0.08f;
            torsoRoot.localPosition = new Vector3(0f, bob, 0f);
        }
        if (headPivot != null)
        {
            headPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(breatheClock * 1.9f) * 4.5f - 6f);
        }

        switch (currentState)
        {
            case BossState.Stalking:
                UpdateStalking(dt, miaX, zone);
                break;
            case BossState.Telegraph:
                UpdateTelegraph(dt, zone);
                break;
            case BossState.SlamImpact:
                UpdateSlamImpact(dt, miaX, zone);
                break;
            case BossState.DoublePullback:
                UpdateDoublePullback(dt);
                break;
            case BossState.Recovery:
                UpdateRecovery(dt, miaX, zone);
                break;
        }
    }

    private void UpdateStalking(float dt, float miaX, int zone)
    {
        // Keep boss looming ahead of Mia on the Right, slowly backing toward Room 403 exit as Mia advances
        float desiredX = Mathf.Min(68.5f, miaX + 5.8f);
        float prevX = transform.position.x;
        float newX = Mathf.MoveTowards(prevX, desiredX, 3.2f * dt);
        transform.position = new Vector3(newX, FloorY - 0.35f, 0f);

        if (Mathf.Abs(newX - prevX) > 0.002f)
        {
            footstepTimer -= dt;
            if (footstepTimer <= 0f)
            {
                audioSynth?.PlayBossFootstep();
                footstepTimer = 0.72f;
            }
        }

        // Claws scrape low along floor while stalking
        float scrape = Mathf.Sin(breatheClock * 3.1f) * 7f;
        SetPoseAngles(28f + scrape, 32f - scrape * 0.5f, -12f, 0f);

        stateTimer += dt;
        float cooldown = zone == 1 ? 2.0f : (zone == 2 ? 1.65f : 1.35f);
        if (stateTimer >= cooldown && (transform.position.x - miaX) <= 7.8f)
        {
            BeginTelegraph(miaX, zone, isSecondBeat: false);
        }
    }

    private void BeginTelegraph(float miaX, int zone, bool isSecondBeat)
    {
        currentState = BossState.Telegraph;
        stateTimer = 0f;
        impactAppliedThisSwing = false;

        if (!isSecondBeat)
        {
            totalAttacksStarted++;
            doubleSwingPending = (zone == 3);
            stateDuration = zone == 1 ? 1.55f : (zone == 2 ? 1.40f : 1.25f);
            strikeCenterX = Mathf.Clamp(miaX + 0.6f, 2.2f, transform.position.x - 1.1f);
        }
        else
        {
            doubleSwingPending = false;
            stateDuration = 0.92f;
            // Second beat shifts slightly left to punish standing still
            strikeCenterX = Mathf.Clamp(miaX + 0.1f, 2.0f, transform.position.x - 1.1f);
        }

        float zoneWidth = zone == 1 ? 4.2f : (zone == 2 ? 5.0f : 5.2f);
        strikeMinX = strikeCenterX - zoneWidth * 0.5f;
        strikeMaxX = strikeCenterX + zoneWidth * 0.5f;

        if (dangerZoneGO != null)
        {
            dangerZoneGO.SetActive(true);
            dangerZoneGO.transform.position = new Vector3(strikeCenterX, FloorY - 0.16f, 0f);
            // Hazard sprite is 64px @ 32PPU = 2.0 world units wide
            dangerZoneGO.transform.localScale = new Vector3(zoneWidth / 2.0f, 1.35f, 1f);
        }

        audioSynth?.PlayBossRoar();

        // First 2 attacks show subtle diegetic evade cue
        if (totalAttacksStarted <= 2)
        {
            domainController?.ShowEvadeTutorialCue(stateDuration);
        }
    }

    private void UpdateTelegraph(float dt, int zone)
    {
        stateTimer += dt;
        float t = Mathf.Clamp01(stateTimer / Mathf.Max(0.1f, stateDuration));

        // Dramatic overhead wind-up raising the giant black clawed arm high above the hunched back
        float shoulderAngle = Mathf.Lerp(28f, -112f, Mathf.SmoothStep(0f, 1f, t));
        float elbowAngle = Mathf.Lerp(32f, -38f, t);
        float clawAngle = Mathf.Lerp(-12f, -32f, t);
        float tremble = t > 0.65f ? Mathf.Sin(Time.time * 48f) * 2.5f : 0f;
        SetPoseAngles(shoulderAngle + tremble, elbowAngle, clawAngle, t * 0.18f);

        // Pulse crimson floor danger zone faster as slam approaches
        if (dangerZoneSR != null)
        {
            float pulseSpeed = Mathf.Lerp(6f, 24f, t);
            float alpha = Mathf.Lerp(0.45f, 1.0f, 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed));
            dangerZoneSR.color = new Color(1f, Mathf.Lerp(0.28f, 0.72f, t), 0.25f, alpha);
        }

        if (bossRedEyeLight != null)
        {
            bossRedEyeLight.intensity = Mathf.Lerp(1.4f, 3.0f, t);
        }

        if (stateTimer >= stateDuration)
        {
            currentState = BossState.SlamImpact;
            stateTimer = 0f;
            stateDuration = 0.18f;
            impactAppliedThisSwing = false;
        }
    }

    private void UpdateSlamImpact(float dt, float miaX, int zone)
    {
        stateTimer += dt;
        float t = Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, stateDuration));

        // Whip giant clawed arm violently downward into the floorboards
        float shoulderAngle = Mathf.Lerp(-112f, 52f, t);
        float elbowAngle = Mathf.Lerp(-38f, 10f, t);
        float clawAngle = Mathf.Lerp(-32f, 18f, t);
        SetPoseAngles(shoulderAngle, elbowAngle, clawAngle, 0f);

        if (!impactAppliedThisSwing && t >= 0.35f)
        {
            impactAppliedThisSwing = true;
            ExecuteSlamImpact(miaX);
        }

        if (stateTimer >= stateDuration)
        {
            if (dangerZoneGO != null) dangerZoneGO.SetActive(false);
            if (bossRedEyeLight != null) bossRedEyeLight.intensity = 1.4f;

            if (doubleSwingPending)
            {
                currentState = BossState.DoublePullback;
                stateTimer = 0f;
                stateDuration = 0.85f;
            }
            else
            {
                currentState = BossState.Recovery;
                stateTimer = 0f;
                stateDuration = zone == 1 ? 1.35f : (zone == 2 ? 1.15f : 1.00f);
            }
        }
    }

    private void ExecuteSlamImpact(float miaX)
    {
        audioSynth?.PlayFurnitureSmash();
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.MonsterAttack);
        CombatVFXManager.Instance?.TriggerAttackHitEffect(0.35f, 0.32f);

        // Destroy ALL destructible hotel furniture / wall props inside [strikeMinX - 1.0, strikeMaxX + 1.0]
        if (destructibleProps != null)
        {
            Vector2 impactOrigin = new Vector2(strikeCenterX, FloorY);
            for (int i = 0; i < destructibleProps.Count; i++)
            {
                Floor4DestructibleProp prop = destructibleProps[i];
                if (prop == null || prop.IsDestroyed) continue;
                float px = prop.transform.position.x;
                if (px >= strikeMinX - 1.0f && px <= strikeMaxX + 1.0f)
                {
                    prop.Smash(impactOrigin);
                }
            }
        }

        // Check lethal hit on Mia (3 HP = instant 1-hit kill!)
        if (miaX >= strikeMinX && miaX <= strikeMaxX && !domainController.IsInEvadeGraceWindow)
        {
            domainController.OnMiaHitByBoss(gameObject);
        }
    }

    private void UpdateDoublePullback(float dt)
    {
        stateTimer += dt;
        float t = Mathf.Clamp01(stateTimer / Mathf.Max(0.1f, stateDuration));
        SetPoseAngles(Mathf.Lerp(52f, -30f, t), Mathf.Lerp(10f, -10f, t), 0f, 0f);

        if (stateTimer >= stateDuration)
        {
            BeginTelegraph(domainController.MiaX, 3, isSecondBeat: true);
        }
    }

    private void UpdateRecovery(float dt, float miaX, int zone)
    {
        stateTimer += dt;
        float t = Mathf.Clamp01(stateTimer / Mathf.Max(0.1f, stateDuration));

        // Claws embedded in splintered floorboards; boss groans and slowly heaves arm back up
        float shoulderAngle = Mathf.Lerp(52f, 28f, Mathf.SmoothStep(0f, 1f, t));
        float elbowAngle = Mathf.Lerp(10f, 32f, t);
        float clawAngle = Mathf.Lerp(18f, -12f, t);
        SetPoseAngles(shoulderAngle, elbowAngle, clawAngle, 0f);

        // Gently retreat rightward if Mia sprints right during the recovery push window!
        float desiredX = Mathf.Min(68.5f, miaX + 5.8f);
        if (desiredX > transform.position.x)
        {
            float newX = Mathf.MoveTowards(transform.position.x, desiredX, 4.8f * dt);
            transform.position = new Vector3(newX, FloorY - 0.35f, 0f);
        }

        if (stateTimer >= stateDuration)
        {
            currentState = BossState.Stalking;
            stateTimer = 0f;
        }
    }

    private void SetPoseAngles(float shoulderDeg, float elbowDeg, float clawDeg, float hunchLift)
    {
        if (shoulderPivot != null) shoulderPivot.localRotation = Quaternion.Euler(0f, 0f, shoulderDeg);
        if (forearmPivot != null) forearmPivot.localRotation = Quaternion.Euler(0f, 0f, elbowDeg);
        if (clawPivot != null) clawPivot.localRotation = Quaternion.Euler(0f, 0f, clawDeg);
        if (torsoRoot != null && hunchLift > 0f)
        {
            torsoRoot.localPosition = new Vector3(0f, hunchLift, 0f);
        }
    }
}
