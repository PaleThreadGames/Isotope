using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Rebar Amalgam (Amalgam - Common Bruiser):
/// Advances behind a frontal concrete-slab guard that blocks light frontal projectiles,
/// winds up for 1.1s (rebar glowing molten orange), then performs an overhead slam
/// that spawns a short ground shockwave damaging the player (1 Proton).
/// 22% Ion Concentration yield on death.
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(EnemyHealth))]
[RequireComponent(typeof(EnemyPerception))]
[RequireComponent(typeof(EnemyGroundMovement))]
[RequireComponent(typeof(EnemyAnimatorBridge))]
[RequireComponent(typeof(EnemyHitFeedback))]
[RequireComponent(typeof(IonYieldOnDeath))]
public class RebarAmalgamController : MonoBehaviour, IDamageable
{
    public enum State
    {
        Patrolling,
        Advancing,
        Windup,
        SlamRecovery
    }

    public event Action<DamageInfo> OnShieldBlocked;

    [Header("Configs")]
    [SerializeField]
    EnemyMovementConfig movementConfig;

    [SerializeField]
    EnemyCombatConfig combatConfig;

    [SerializeField]
    EnemyPerceptionConfig perceptionConfig;

    [SerializeField]
    PlayerReferenceSO playerReference;

    [Header("Ground & Perception")]
    [SerializeField]
    Transform eyePoint;

    [SerializeField]
    Transform groundCheck;

    [SerializeField]
    LayerMask groundLayer;

    [SerializeField]
    LayerMask visionBlockers;

    [Header("Visuals & Lighting")]
    [SerializeField]
    EnemySpriteSheetAnimator sheetAnimator;

    [SerializeField]
    Light2D windupLight;

    [SerializeField]
    float idleLightIntensity = 0.35f;

    [SerializeField]
    float windupMaxLightIntensity = 1.65f;

    [Header("Frontal Concrete-Slab Guard")]
    [SerializeField]
    bool guardEnabled = true;

    [Tooltip("Projectiles with damage <= this value hitting the front are blocked.")]
    [SerializeField]
    float lightProjectileMaxDamage = 1.5f;

    [SerializeField]
    Color shieldBlockTint = new Color(0.82f, 0.90f, 1f, 1f);

    [Header("Overhead Slam & Shockwave")]
    [SerializeField]
    float slamWindupDuration = 1.1f;

    [SerializeField]
    float slamRecoveryDuration = 0.55f;

    [SerializeField]
    float slamCooldown = 1.6f;

    [SerializeField]
    float slamDamage = 1f;

    [SerializeField]
    float directSlamRadius = 1.5f;

    [SerializeField]
    Transform slamOrigin;

    [SerializeField]
    RebarShockwave shockwavePrefab;

    [SerializeField]
    float shockwaveSpeed = 9f;

    [SerializeField]
    float shockwaveDistance = 3.5f;

    [SerializeField]
    Color windupGlowColor = new Color(1f, 0.88f, 0.78f, 1f);

    [SerializeField]
    float ionYieldPercent = 22f;

    EnemyHealth _health;
    EnemyPerception _perception;
    EnemyGroundMovement _motor;
    EnemyAnimatorBridge _anim;
    IonYieldOnDeath _ionYield;
    SpriteRenderer _spriteRenderer;

    State _state = State.Patrolling;
    float _stateTimer;
    float _cooldownTimer;
    float _shieldFlashTimer;
    Color _baseSpriteColor = Color.white;

    public State CurrentState => _state;

    public void ApplyConfigBindings(
        EnemyMovementConfig moveCfg,
        EnemyCombatConfig combatCfg,
        EnemyPerceptionConfig perceptionCfg,
        PlayerReferenceSO playerRef,
        Transform eye,
        Transform groundChk,
        LayerMask groundMask,
        LayerMask blockerMask,
        Transform slamPoint = null,
        EnemySpriteSheetAnimator spriteAnim = null,
        Light2D moltenLight = null)
    {
        movementConfig = moveCfg;
        combatConfig = combatCfg;
        perceptionConfig = perceptionCfg;
        playerReference = playerRef;
        eyePoint = eye;
        groundCheck = groundChk;
        groundLayer = groundMask;
        visionBlockers = blockerMask;
        slamOrigin = slamPoint;
        if (spriteAnim != null)
            sheetAnimator = spriteAnim;
        if (moltenLight != null)
            windupLight = moltenLight;
    }

    void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _perception = GetComponent<EnemyPerception>();
        _motor = GetComponent<EnemyGroundMovement>();
        _anim = GetComponent<EnemyAnimatorBridge>();
        _ionYield = GetComponent<IonYieldOnDeath>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (sheetAnimator == null)
            sheetAnimator = GetComponent<EnemySpriteSheetAnimator>();
        if (windupLight == null)
            windupLight = GetComponentInChildren<Light2D>();
        if (windupLight != null)
            windupLight.intensity = idleLightIntensity;

        if (_spriteRenderer != null)
            _baseSpriteColor = _spriteRenderer.color;

        _health.ApplyBindings(combatConfig, 8f);
        _health.DamageInterceptor = ShouldAcceptDamage;

        _perception.ApplyBindings(
            perceptionConfig,
            eyePoint,
            playerReference,
            0f,
            10f,
            2.2f,
            3.5f,
            120f,
            2.5f,
            visionBlockers);
        _motor.ApplyBindings(
            movementConfig,
            groundCheck,
            groundLayer,
            1.65f,
            0.5f,
            0.65f,
            2f);
        _motor.IsPatrollingStateActive = () => _state == State.Patrolling;
        _anim.ApplyBindings(_health);
        _ionYield.ApplyBindings(ionYieldPercent, playerReference);
    }

    void FixedUpdate()
    {
        if (_health.IsDead)
            return;

        if (_cooldownTimer > 0f)
            _cooldownTimer -= Time.fixedDeltaTime;

        if (_shieldFlashTimer > 0f)
        {
            _shieldFlashTimer -= Time.fixedDeltaTime;
            if (_shieldFlashTimer <= 0f && _spriteRenderer != null && _state != State.Windup)
                _spriteRenderer.color = _baseSpriteColor;
        }

        if (_motor.TickKnockbackFixed())
        {
            _anim.SetLocomotionSpeed(0f);
            if (sheetAnimator != null)
            {
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Idle);
                sheetAnimator.SyncFacingFromScale();
            }
            return;
        }

        Transform player = playerReference != null ? playerReference.Target : null;
        PerceptionSnapshot snap = player != null ? _perception.Tick(player) : default;

        switch (_state)
        {
            case State.Patrolling:
                TickPatrolling(player, snap);
                break;

            case State.Advancing:
                TickAdvancing(player, snap);
                break;

            case State.Windup:
                TickWindup();
                break;

            case State.SlamRecovery:
                TickSlamRecovery();
                break;
        }
    }

    void TickPatrolling(Transform player, PerceptionSnapshot snap)
    {
        SetMoltenLightIntensity(idleLightIntensity);

        if (player != null && snap.RemembersPlayer)
        {
            _state = State.Advancing;
            return;
        }

        _motor.PatrolFixedUpdate();
        bool moving = !_motor.IsPatrolWaiting;
        _anim.SetLocomotionSpeed(moving ? 0.5f : 0f);

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(
                moving ? EnemySpriteSheetAnimator.AnimState.Moving : EnemySpriteSheetAnimator.AnimState.Idle,
                0.65f);
            sheetAnimator.SyncFacingFromScale();
        }
    }

    void TickAdvancing(Transform player, PerceptionSnapshot snap)
    {
        SetMoltenLightIntensity(idleLightIntensity);

        if (player == null || !snap.RemembersPlayer)
        {
            _state = State.Patrolling;
            return;
        }

        if (_cooldownTimer <= 0f && snap.DistanceToPlayer <= _perception.GetAttackRadius() && snap.HasClearLineOfSight)
        {
            EnterWindup(player);
            return;
        }

        bool moved = _motor.ChaseFixedUpdate(player, false);
        _anim.SetLocomotionSpeed(moved ? 1f : 0f);

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(
                moved ? EnemySpriteSheetAnimator.AnimState.Moving : EnemySpriteSheetAnimator.AnimState.Idle,
                1f);
            sheetAnimator.SyncFacingFromScale();
        }
    }

    void EnterWindup(Transform player)
    {
        _state = State.Windup;
        _stateTimer = slamWindupDuration;
        _motor.StopHorizontal();
        _motor.PrepareAttackFacing(player);
        _anim.SetLocomotionSpeed(0f);

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Windup);
            sheetAnimator.SyncFacingFromScale();
        }
    }

    void TickWindup()
    {
        _motor.StopHorizontal();

        float progress = 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.01f, slamWindupDuration));
        SetMoltenLightIntensity(Mathf.Lerp(idleLightIntensity, windupMaxLightIntensity, progress));

        if (_spriteRenderer != null)
        {
            float tintWeight = sheetAnimator != null ? progress * 0.4f : progress;
            _spriteRenderer.color = Color.Lerp(_baseSpriteColor, windupGlowColor, tintWeight);
        }

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Windup);
            sheetAnimator.SyncFacingFromScale();
        }

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer <= 0f)
        {
            ExecuteSlam();
            _state = State.SlamRecovery;
            _stateTimer = slamRecoveryDuration;
            _cooldownTimer = slamCooldown;
        }
    }

    void ExecuteSlam()
    {
        if (_spriteRenderer != null)
            _spriteRenderer.color = _baseSpriteColor;

        _anim.TriggerAttack();
        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Attack);
            sheetAnimator.SyncFacingFromScale();
        }

        float facingDir = transform.localScale.x >= 0f ? 1f : -1f;
        Vector3 impactOrigin = slamOrigin != null
            ? slamOrigin.position
            : transform.position + new Vector3(facingDir * 0.88f, -0.72f, 0f);

        // Direct close-range slam hit
        Collider2D[] hits = Physics2D.OverlapCircleAll(impactOrigin, directSlamRadius);
        foreach (Collider2D hit in hits)
        {
            if (!hit.CompareTag("Player") && hit.GetComponentInParent<PlayerHealth>() == null)
                continue;

            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                Vector2 dir = new Vector2(facingDir, 0.25f).normalized;
                damageable.TakeDamage(new DamageInfo(slamDamage, hit.ClosestPoint(impactOrigin), dir));
            }

            Rigidbody2D playerRb = hit.GetComponentInParent<Rigidbody2D>();
            if (playerRb != null)
            {
                float knock = combatConfig != null ? combatConfig.knockbackForceToPlayer : 20f;
                Vector2 knockVec = new Vector2(facingDir * 1.2f, 0.35f).normalized;
                playerRb.linearVelocity = Vector2.zero;
                playerRb.AddForce(knockVec * knock, ForceMode2D.Impulse);
            }
            break;
        }

        SpawnGroundShockwave(impactOrigin, facingDir);
    }

    void SpawnGroundShockwave(Vector3 origin, float facingDir)
    {
        float knock = combatConfig != null ? combatConfig.knockbackForceToPlayer : 18f;

        if (shockwavePrefab != null)
        {
            RebarShockwave wave = Instantiate(shockwavePrefab, origin, Quaternion.identity);
            wave.Initialize(facingDir, shockwaveSpeed, shockwaveDistance, slamDamage, knock, groundLayer);
            return;
        }

        var go = new GameObject("RebarAmalgam_Shockwave");
        go.transform.position = origin;
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(1.1f, 0.7f);

        var waveComp = go.AddComponent<RebarShockwave>();
        waveComp.Initialize(facingDir, shockwaveSpeed, shockwaveDistance, slamDamage, knock, groundLayer);
    }

    void TickSlamRecovery()
    {
        _motor.StopHorizontal();
        _anim.SetLocomotionSpeed(0f);

        float coolT = Mathf.Clamp01(_stateTimer / Mathf.Max(0.01f, slamRecoveryDuration));
        SetMoltenLightIntensity(Mathf.Lerp(idleLightIntensity, windupMaxLightIntensity * 0.85f, coolT));

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Recovery);
            sheetAnimator.SyncFacingFromScale();
        }

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer <= 0f)
            _state = State.Advancing;
    }

    void SetMoltenLightIntensity(float intensity)
    {
        if (windupLight != null)
            windupLight.intensity = intensity;
    }

    bool ShouldAcceptDamage(DamageInfo info)
    {
        // Guard is active during Patrolling and Advancing; exposed during Windup & SlamRecovery from behind, or SlamRecovery overall
        if (!guardEnabled || _health.IsDead || _state == State.SlamRecovery)
            return true;

        if (info.Amount > lightProjectileMaxDamage)
            return true;

        if (!IsFrontalHit(info))
            return true;

        // Blocked by concrete-slab guard
        _perception.Alert();
        _shieldFlashTimer = 0.08f;
        if (_spriteRenderer != null && _state != State.Windup)
            _spriteRenderer.color = shieldBlockTint;

        OnShieldBlocked?.Invoke(info);
        return false;
    }

    bool IsFrontalHit(DamageInfo info)
    {
        Vector2 facing = transform.localScale.x >= 0f ? Vector2.right : Vector2.left;

        if (info.HitDirection.sqrMagnitude > 0.001f)
            return Vector2.Dot(info.HitDirection.normalized, facing) < -0.25f;

        float dx = info.HitPoint.x - transform.position.x;
        return dx * facing.x > 0f;
    }

    public void TakeDamage(float amount)
    {
        _health.TakeDamage(amount);
    }

    public void TakeDamage(DamageInfo info)
    {
        _health.TakeDamage(info);
    }
}
