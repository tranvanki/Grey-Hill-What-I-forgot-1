using System.Collections;
using UnityEngine;

/// <summary>
/// Shadowy Floor 3 patrolling & hunting Monster AI.
/// - Patrols Floor 3 Corridor and periodically searches Room 301 (never enters Room 303).
/// - Switches to Chase on line-of-sight or when Mia shines her flashlight toward it.
/// - Enforces Hide Mechanic stealth rules (2.5u safe distance, 2s listen pause, pull-out on violation).
/// - Registers as IDangerSource with CombatVFXManager (0.5s red warning at 2x attack range + slash VFX).
/// </summary>
public class Floor3MonsterAI : MonoBehaviour, IDangerSource
{
    public enum AIState
    {
        Dormant,
        Patrol,
        Chase,
        InvestigateHideSpot,
        ClimaxChase,
        PullOutAttack
    }

    [Header("Movement & Detection")]
    public float patrolSpeed = 2.4f;
    public float chaseSpeed = 4.5f;
    public float climaxChaseSpeed = 5.05f;
    public float visionRange = 6.2f;
    public float attackRange = 1.45f;
    public float attackCooldown = 1.15f;
    public float hideSafeDistance = 2.5f;
    public float listenDuration = 2.0f;
    public LayerMask wallMask = 1 << 7; // Wall layer

    [Header("Room 303 Safe Boundary")]
    [Tooltip("Monster will never cross below this Y into Room 303.")]
    public float room303SafeY = -2.2f;

    [Header("Patrol Waypoints")]
    public Vector2[] patrolWaypoints;

    [Header("References")]
    public SpriteRenderer spriteRenderer;

    private Floor3Controller controller;
    private AIState state = AIState.Dormant;
    private int waypointIndex;
    private float waitTimer;
    private float attackTimer;
    private float loseSightTimer;
    private float listenTimer;
    private bool slashFlipToggle;
    private Vector2 investigateTarget;
    private Floor3Interactable targetHideSpot;
    private Vector2 lastMoveDir = Vector2.left;

    public bool IsDangerActive => state != AIState.Dormant && gameObject.activeInHierarchy;
    public Vector3 WorldPosition => transform.position;
    public float AttackRange => attackRange;
    public float WarningRange => attackRange * 2f;
    public AIState CurrentState => state;

    public void Initialize(Floor3Controller ctrl, Vector2[] waypoints)
    {
        controller = ctrl;
        patrolWaypoints = waypoints;
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

        SetDormant(true);
    }

    private void OnEnable()
    {
        CombatVFXManager.RegisterDangerSource(this);
    }

    private void OnDisable()
    {
        CombatVFXManager.UnregisterDangerSource(this);
    }

    public void SpawnAndStartPatrol(Vector2 spawnPos)
    {
        transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
        SetDormant(false);
        state = AIState.Patrol;
        waypointIndex = 0;
        waitTimer = 0.4f;
        attackTimer = 0f;
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.MonsterSpawn);
    }

    public void StartClimaxChase(Vector2 eastGateSpawn)
    {
        transform.position = new Vector3(eastGateSpawn.x, eastGateSpawn.y, 0f);
        SetDormant(false);
        state = AIState.ClimaxChase;
        attackTimer = 0f;
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.MonsterSpawn);
    }

    public void ResetToSafePatrol(Vector2 resetPos)
    {
        if (state == AIState.Dormant) return;
        transform.position = new Vector3(resetPos.x, resetPos.y, 0f);
        state = controller != null && controller.ClimaxBlackoutActive ? AIState.ClimaxChase : AIState.Patrol;
        waitTimer = 0.8f;
        attackTimer = 0.5f;
        loseSightTimer = 0f;
        targetHideSpot = null;
    }

    public void SetDormant(bool dormant)
    {
        state = dormant ? AIState.Dormant : AIState.Patrol;
        if (spriteRenderer != null) spriteRenderer.enabled = !dormant;
    }

    /// <summary>
    /// Called immediately when Mia enters a hide spot in Room 301.
    /// Returns true if the Monster saw her hide (< 2.5 units away) and will pull her out.
    /// </summary>
    public bool NotifyPlayerHid(Floor3Interactable hideSpot, Vector2 playerPos)
    {
        if (state == AIState.Dormant) return false;

        float dist = Vector2.Distance(transform.position, playerPos);
        targetHideSpot = hideSpot;
        investigateTarget = hideSpot.exitAnchor != null
            ? (Vector2)hideSpot.exitAnchor.position
            : (Vector2)hideSpot.transform.position + Vector2.down * 1.1f;

        if (dist < hideSafeDistance)
        {
            state = AIState.PullOutAttack;
            return true;
        }

        if (state == AIState.Chase || state == AIState.ClimaxChase || dist < visionRange + 2.5f)
        {
            state = AIState.InvestigateHideSpot;
            listenTimer = listenDuration;
        }
        return false;
    }

    private void Update()
    {
        if (state == AIState.Dormant || controller == null || controller.IsVictoryShown) return;
        if (Time.timeScale <= 0f) return;

        Transform player = controller.PlayerTransform;
        if (player == null) return;

        if (attackTimer > 0f) attackTimer -= Time.deltaTime;

        // Subtle eerie breathing & sway animation
        float bob = Mathf.Sin(Time.time * (state == AIState.Chase || state == AIState.ClimaxChase ? 11f : 5.5f));
        transform.localScale = new Vector3(
            lastMoveDir.x < -0.05f ? -1.35f : 1.35f,
            1.35f + bob * 0.045f,
            1f);

        // If Mia is hiding, check flashlight violation immediately!
        if (controller.IsHiding)
        {
            if (controller.IsFlashlightOn && state != AIState.PullOutAttack)
            {
                targetHideSpot = controller.ActiveHideSpot;
                if (targetHideSpot != null)
                {
                    investigateTarget = targetHideSpot.exitAnchor != null
                        ? (Vector2)targetHideSpot.exitAnchor.position
                        : (Vector2)targetHideSpot.transform.position + Vector2.down * 1.1f;
                }
                state = AIState.PullOutAttack;
            }
        }

        switch (state)
        {
            case AIState.Patrol:
                UpdatePatrol(player);
                break;
            case AIState.Chase:
                UpdateChase(player, chaseSpeed, persistentChase: false);
                break;
            case AIState.ClimaxChase:
                UpdateChase(player, climaxChaseSpeed, persistentChase: true);
                break;
            case AIState.InvestigateHideSpot:
                UpdateInvestigateHideSpot(player);
                break;
            case AIState.PullOutAttack:
                UpdatePullOutAttack(player);
                break;
        }
    }

    private void UpdatePatrol(Transform player)
    {
        if (CanDetectPlayer(player))
        {
            state = AIState.Chase;
            loseSightTimer = 3.0f;
            return;
        }

        if (patrolWaypoints == null || patrolWaypoints.Length == 0) return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        Vector2 target = patrolWaypoints[waypointIndex];
        // Skip Room 301 interior waypoints if Room 301 door is still closed
        if (target.y > 2.3f && !controller.IsRoom301Passable)
        {
            waypointIndex = (waypointIndex + 1) % patrolWaypoints.Length;
            return;
        }

        MoveToward(target, patrolSpeed);
        if (Vector2.Distance(transform.position, target) < 0.35f)
        {
            waypointIndex = (waypointIndex + 1) % patrolWaypoints.Length;
            waitTimer = 0.85f;
        }
    }

    private void UpdateChase(Transform player, float speed, bool persistentChase)
    {
        // Room 303 is a safe study room — monster refuses to enter it
        if (player.position.y < room303SafeY)
        {
            if (!persistentChase)
            {
                state = AIState.Patrol;
                return;
            }
            // During climax, lurk outside Room 303 doorway waiting
            MoveToward(new Vector2(player.position.x, -0.6f), patrolSpeed);
            return;
        }

        if (controller.IsHiding)
        {
            state = AIState.InvestigateHideSpot;
            listenTimer = listenDuration;
            return;
        }

        Vector2 target = NavigateTowardTarget(player.position);
        MoveToward(target, speed);

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist <= attackRange && attackTimer <= 0f)
        {
            PerformAttack(player);
        }

        if (!persistentChase)
        {
            if (CanDetectPlayer(player))
            {
                loseSightTimer = 3.0f;
            }
            else
            {
                loseSightTimer -= Time.deltaTime;
                if (loseSightTimer <= 0f)
                {
                    state = AIState.Patrol;
                }
            }
        }
    }

    private void UpdateInvestigateHideSpot(Transform player)
    {
        if (!controller.IsHiding)
        {
            state = controller.ClimaxBlackoutActive ? AIState.ClimaxChase : AIState.Chase;
            return;
        }

        Vector2 nav = NavigateTowardTarget(investigateTarget);
        float dist = Vector2.Distance(transform.position, investigateTarget);
        if (dist > 0.45f)
        {
            MoveToward(nav, patrolSpeed * 1.15f);
        }
        else
        {
            // Pause to listen right outside the hiding spot for ~2 seconds
            listenTimer -= Time.deltaTime;
            if (listenTimer <= 0f)
            {
                // Leaves room and resumes patrol
                waypointIndex = 0;
                state = AIState.Patrol;
                waitTimer = 0.3f;
                controller.ShowThought("It moved away... I can breathe again.");
            }
        }
    }

    private void UpdatePullOutAttack(Transform player)
    {
        if (!controller.IsHiding)
        {
            state = controller.ClimaxBlackoutActive ? AIState.ClimaxChase : AIState.Chase;
            return;
        }

        Vector2 nav = NavigateTowardTarget(investigateTarget);
        float dist = Vector2.Distance(transform.position, investigateTarget);
        if (dist > 0.7f)
        {
            MoveToward(nav, chaseSpeed * 1.1f);
            return;
        }

        // Pull Mia out of the hiding spot and strike her for 1 HP!
        controller.ForcePullOutFromHiding(transform.position);
        PerformAttack(player);
        state = controller.ClimaxBlackoutActive ? AIState.ClimaxChase : AIState.Chase;
        loseSightTimer = 3.0f;
    }

    private bool CanDetectPlayer(Transform player)
    {
        if (controller.IsHiding || player.position.y < room303SafeY) return false;

        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        float dist = toPlayer.magnitude;

        // 1. Flashlight beam shone toward monster alerts it from extra range
        if (controller.Flashlight != null && controller.Flashlight.IsPointIlluminated(transform.position, 12f))
        {
            return true;
        }

        // 2. Direct line-of-sight inside vision range
        if (dist <= visionRange)
        {
            RaycastHit2D wallHit = Physics2D.Linecast(transform.position, player.position, wallMask);
            if (wallHit.collider == null)
            {
                return true;
            }
        }

        return false;
    }

    private Vector2 NavigateTowardTarget(Vector2 goal)
    {
        Vector2 pos = transform.position;
        // Clamp out of Room 303
        goal.y = Mathf.Max(goal.y, room303SafeY + 0.4f);

        // Simple 2-zone doorway routing between Corridor (y <= 2.2) and Room 301 (y > 2.2, doorway at x = -2.0, y = 2.2)
        bool monsterIn301 = pos.y > 2.2f;
        bool goalIn301 = goal.y > 2.2f;

        if (monsterIn301 != goalIn301)
        {
            Vector2 doorway = new Vector2(-2.0f, goalIn301 ? 3.0f : 1.1f);
            if (Mathf.Abs(pos.x - doorway.x) > 0.65f)
            {
                return new Vector2(doorway.x, monsterIn301 ? 3.2f : 0.4f);
            }
            return doorway;
        }

        return goal;
    }

    private void MoveToward(Vector2 target, float speed)
    {
        Vector2 pos = transform.position;
        Vector2 delta = target - pos;
        if (delta.sqrMagnitude < 0.002f) return;

        Vector2 dir = delta.normalized;
        lastMoveDir = dir;

        Vector2 step = dir * speed * Time.deltaTime;
        Vector2 next = pos + step;
        next.y = Mathf.Max(next.y, room303SafeY + 0.25f);

        // Avoid clipping straight through walls using a short probe
        if (!Physics2D.OverlapCircle(next, 0.28f, wallMask))
        {
            transform.position = new Vector3(next.x, next.y, 0f);
        }
        else
        {
            Vector2 slideX = new Vector2(pos.x + step.x, pos.y);
            Vector2 slideY = new Vector2(pos.x, Mathf.Max(pos.y + step.y, room303SafeY + 0.25f));
            if (!Physics2D.OverlapCircle(slideX, 0.28f, wallMask))
                transform.position = new Vector3(slideX.x, slideX.y, 0f);
            else if (!Physics2D.OverlapCircle(slideY, 0.28f, wallMask))
                transform.position = new Vector3(slideY.x, slideY.y, 0f);
        }
    }

    private void PerformAttack(Transform player)
    {
        attackTimer = attackCooldown;
        slashFlipToggle = !slashFlipToggle;

        MonsterSlashVFX.Spawn(transform.position, player.position, slashFlipToggle, 1.25f);
        SFXManager.Instance?.PlaySFX(SFXManager.SFXType.MonsterAttack);

        Vector2 knockDir = ((Vector2)player.position - (Vector2)transform.position).normalized;
        controller.DamageMia(1, knockDir, gameObject);
    }
}
