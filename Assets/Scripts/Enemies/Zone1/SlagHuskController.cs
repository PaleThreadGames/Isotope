using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Slag-Husk (Solute - Common Swarmer):
/// Jerky sprint toward player, telegraphed belly-flop lunge, 0.8s puddle recovery on miss,
/// and spawns a 2-second IonizingPuddle on death (8% Ion Concentration yield via IonYieldOnDeath).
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
public class SlagHuskController : MonoBehaviour, IDamageable
{
    public enum State
    {
        Patrolling,
        Sprinting,
        TelegraphLunge,
        Lunging,
        PuddleRecovery
    }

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
    Light2D lymphLight;

    [Header("Slag-Husk Combat")]
    [SerializeField]
    float lungeTelegraphDuration = 0.45f;

    [SerializeField]
    float lungeDuration = 0.4f;

    [SerializeField]
    float lungeSpeedX = 11f;

    [SerializeField]
    float lungeHopY = 3.2f;

    [SerializeField]
    float lungeDamage = 1f;

    [SerializeField]
    float lungeCooldown = 1.1f;

    [SerializeField]
    float puddleRecoveryDuration = 0.8f;

    [Header("Jerky Gait")]
    [SerializeField]
    float jerkyBurstPeriod = 0.45f;

    [SerializeField]
    float jerkyBurstRatio = 0.72f;

    [SerializeField]
    float jerkyStumbleMultiplier = 0.4f;

    [SerializeField]
    float jerkyBurstMultiplier = 1.25f;

    [Header("Death Puddle")]
    [SerializeField]
    IonizingPuddle ionizingPuddlePrefab;

    [SerializeField]
    float deathPuddleDuration = 2f;

    [SerializeField]
    float deathPuddleRadius = 0.95f;

    [SerializeField]
    float deathPuddleGroundOffsetY = -0.52f;

    [SerializeField]
    float deathPuddleJitterIntensity = 0.25f;

    [SerializeField]
    float ionYieldPercent = 8f;

    Rigidbody2D _rb;
    EnemyHealth _health;
    EnemyPerception _perception;
    EnemyGroundMovement _motor;
    EnemyAnimatorBridge _anim;
    IonYieldOnDeath _ionYield;
    SpriteRenderer _spriteRenderer;

    State _state = State.Patrolling;
    float _stateTimer;
    float _cooldownTimer;
    float _jerkyTimer;
    float _lungeFacingDir = 1f;
    bool _lungeHitPlayer;
    bool _poseModified;
    float _baseLightIntensity = 0.55f;
    Vector3 _baseAbsScale;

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
        EnemySpriteSheetAnimator spriteAnim = null,
        Light2D glowLight = null)
    {
        movementConfig = moveCfg;
        combatConfig = combatCfg;
        perceptionConfig = perceptionCfg;
        playerReference = playerRef;
        eyePoint = eye;
        groundCheck = groundChk;
        groundLayer = groundMask;
        visionBlockers = blockerMask;
        if (spriteAnim != null)
            sheetAnimator = spriteAnim;
        if (glowLight != null)
            lymphLight = glowLight;
    }

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _health = GetComponent<EnemyHealth>();
        _perception = GetComponent<EnemyPerception>();
        _motor = GetComponent<EnemyGroundMovement>();
        _anim = GetComponent<EnemyAnimatorBridge>();
        _ionYield = GetComponent<IonYieldOnDeath>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (sheetAnimator == null)
            sheetAnimator = GetComponent<EnemySpriteSheetAnimator>();
        if (lymphLight == null)
            lymphLight = GetComponentInChildren<Light2D>();
        if (lymphLight != null)
            _baseLightIntensity = lymphLight.intensity;

        _baseAbsScale = new Vector3(
            Mathf.Abs(transform.localScale.x),
            Mathf.Abs(transform.localScale.y),
            Mathf.Abs(transform.localScale.z));

        _health.ApplyBindings(combatConfig, 3f);
        _perception.ApplyBindings(
            perceptionConfig,
            eyePoint,
            playerReference,
            0f,
            9f,
            2.4f,
            3.5f,
            140f,
            2f,
            visionBlockers);
        _motor.ApplyBindings(
            movementConfig,
            groundCheck,
            groundLayer,
            3.6f,
            0.35f,
            0.6f,
            1.5f);
        _motor.IsPatrollingStateActive = () => _state == State.Patrolling;
        _anim.ApplyBindings(_health);
        _ionYield.ApplyBindings(ionYieldPercent, playerReference);
    }

    void OnEnable()
    {
        if (_health != null)
            _health.OnDeath += HandleDeath;
    }

    void OnDisable()
    {
        if (_health != null)
            _health.OnDeath -= HandleDeath;
    }

    void FixedUpdate()
    {
        if (_health.IsDead)
            return;

        if (_cooldownTimer > 0f)
            _cooldownTimer -= Time.fixedDeltaTime;

        if (_motor.TickKnockbackFixed())
        {
            _anim.SetLocomotionSpeed(0f);
            RestoreVisualPose();
            if (sheetAnimator != null)
            {
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Idle);
                sheetAnimator.SyncFacingFromScale();
            }
            if (_state == State.TelegraphLunge || _state == State.Lunging)
                _state = State.Sprinting;
            return;
        }

        Transform player = playerReference != null ? playerReference.Target : null;
        PerceptionSnapshot snap = player != null ? _perception.Tick(player) : default;

        switch (_state)
        {
            case State.Patrolling:
                TickPatrolling(player, snap);
                break;

            case State.Sprinting:
                TickSprinting(player, snap);
                break;

            case State.TelegraphLunge:
                TickTelegraphLunge(player);
                break;

            case State.Lunging:
                TickLunging();
                break;

            case State.PuddleRecovery:
                TickPuddleRecovery();
                break;
        }
    }

    void TickPatrolling(Transform player, PerceptionSnapshot snap)
    {
        RestoreVisualPose();
        SetLymphGlow(_baseLightIntensity);

        if (player != null && snap.RemembersPlayer)
        {
            _state = State.Sprinting;
            return;
        }

        _motor.PatrolFixedUpdate();
        bool moving = !_motor.IsPatrolWaiting;
        _anim.SetLocomotionSpeed(moving ? 0.6f : 0f);

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(
                moving ? EnemySpriteSheetAnimator.AnimState.Moving : EnemySpriteSheetAnimator.AnimState.Idle,
                0.65f);
            sheetAnimator.SyncFacingFromScale();
        }
    }

    void TickSprinting(Transform player, PerceptionSnapshot snap)
    {
        RestoreVisualPose();
        SetLymphGlow(_baseLightIntensity * 1.15f);

        if (player == null || !snap.RemembersPlayer)
        {
            _state = State.Patrolling;
            return;
        }

        if (_cooldownTimer <= 0f && snap.DistanceToPlayer <= _perception.GetAttackRadius() && snap.HasClearLineOfSight)
        {
            EnterTelegraphLunge(player);
            return;
        }

        bool moved = _motor.ChaseFixedUpdate(player, false);
        if (moved)
        {
            _jerkyTimer = (_jerkyTimer + Time.fixedDeltaTime) % Mathf.Max(0.1f, jerkyBurstPeriod);
            float phase = _jerkyTimer / Mathf.Max(0.1f, jerkyBurstPeriod);
            float gaitMult = phase < jerkyBurstRatio ? jerkyBurstMultiplier : jerkyStumbleMultiplier;
            _rb.linearVelocity = new Vector2(_rb.linearVelocity.x * gaitMult, _rb.linearVelocity.y);
            _anim.SetLocomotionSpeed(1f);

            if (sheetAnimator != null)
            {
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Moving, 1.35f);
                sheetAnimator.SyncFacingFromScale();
            }
        }
        else
        {
            _anim.SetLocomotionSpeed(0f);
            if (sheetAnimator != null)
            {
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Idle);
                sheetAnimator.SyncFacingFromScale();
            }
        }
    }

    void EnterTelegraphLunge(Transform player)
    {
        _state = State.TelegraphLunge;
        _stateTimer = lungeTelegraphDuration;
        _motor.StopHorizontal();
        _motor.PrepareAttackFacing(player);
        _lungeFacingDir = transform.localScale.x >= 0f ? 1f : -1f;
        _anim.SetLocomotionSpeed(0f);
        _anim.TriggerAttack();

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Windup);
            sheetAnimator.SyncFacingFromScale();
        }
    }

    void TickTelegraphLunge(Transform player)
    {
        _motor.StopHorizontal();
        if (player != null)
        {
            _motor.PrepareAttackFacing(player);
            _lungeFacingDir = transform.localScale.x >= 0f ? 1f : -1f;
        }

        // Subtle coil compression to telegraph the belly-flop spring
        ApplyPoseScale(1.08f, 0.88f);
        SetLymphGlow(_baseLightIntensity * 1.6f);

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Windup);
            sheetAnimator.SyncFacingFromScale();
        }

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer <= 0f)
        {
            RestoreVisualPose();
            _state = State.Lunging;
            _stateTimer = lungeDuration;
            _lungeHitPlayer = false;
            _rb.linearVelocity = new Vector2(_lungeFacingDir * lungeSpeedX, lungeHopY);

            if (sheetAnimator != null)
            {
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Attack);
                sheetAnimator.SyncFacingFromScale();
            }
        }
    }

    void TickLunging()
    {
        SetLymphGlow(_baseLightIntensity * 1.75f);
        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Attack);
            sheetAnimator.SyncFacingFromScale();
        }

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer > 0f)
            return;

        _cooldownTimer = lungeCooldown;
        if (_lungeHitPlayer)
        {
            _state = State.Sprinting;
        }
        else
        {
            // Missed lunge: 0.8s puddle recovery before reforming
            _state = State.PuddleRecovery;
            _stateTimer = puddleRecoveryDuration;
            _motor.StopHorizontal();
            if (sheetAnimator != null)
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Recovery);
        }
    }

    void TickPuddleRecovery()
    {
        _motor.StopHorizontal();
        _anim.SetLocomotionSpeed(0f);
        SetLymphGlow(_baseLightIntensity * 1.25f);

        if (sheetAnimator != null)
        {
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Recovery);
            sheetAnimator.SyncFacingFromScale();
        }
        else
        {
            ApplyPoseScale(1.35f, 0.45f);
        }

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer <= 0f)
        {
            RestoreVisualPose();
            _state = State.Sprinting;
        }
    }

    void SetLymphGlow(float intensity)
    {
        if (lymphLight != null)
            lymphLight.intensity = intensity;
    }

    void ApplyPoseScale(float scaleMultX, float scaleMultY)
    {
        _poseModified = true;
        float sign = transform.localScale.x >= 0f ? 1f : -1f;
        transform.localScale = new Vector3(
            _baseAbsScale.x * scaleMultX * sign,
            _baseAbsScale.y * scaleMultY,
            _baseAbsScale.z);
    }

    void RestoreVisualPose()
    {
        if (!_poseModified)
            return;

        _poseModified = false;
        float sign = transform.localScale.x >= 0f ? 1f : -1f;
        transform.localScale = new Vector3(
            _baseAbsScale.x * sign,
            _baseAbsScale.y,
            _baseAbsScale.z);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryDamagePlayerOnContact(collision.gameObject, collision.collider);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        TryDamagePlayerOnContact(collision.gameObject, collision.collider);
    }

    void TryDamagePlayerOnContact(GameObject targetObj, Collider2D targetCollider)
    {
        if (_health.IsDead || _state != State.Lunging || _lungeHitPlayer)
            return;

        if (!targetObj.CompareTag("Player") && targetObj.GetComponentInParent<PlayerHealth>() == null)
            return;

        _lungeHitPlayer = true;
        IDamageable damageable = targetObj.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            Vector2 dir = new Vector2(_lungeFacingDir, 0.15f).normalized;
            Vector2 hitPoint = targetCollider != null ? targetCollider.ClosestPoint(transform.position) : (Vector2)targetObj.transform.position;
            damageable.TakeDamage(new DamageInfo(lungeDamage, hitPoint, dir));
        }

        Rigidbody2D playerRb = targetObj.GetComponentInParent<Rigidbody2D>();
        if (playerRb != null)
        {
            float knock = combatConfig != null ? combatConfig.knockbackForceToPlayer : 14f;
            Vector2 knockVec = new Vector2(_lungeFacingDir * 1.1f, 0.25f).normalized;
            playerRb.linearVelocity = Vector2.zero;
            playerRb.AddForce(knockVec * knock, ForceMode2D.Impulse);
        }
    }

    void HandleDeath()
    {
        RestoreVisualPose();
        SpawnDeathPuddle();
    }

    void SpawnDeathPuddle()
    {
        Vector3 puddlePos = transform.position + new Vector3(0f, deathPuddleGroundOffsetY, 0f);

        if (ionizingPuddlePrefab != null)
        {
            IonizingPuddle puddle = Instantiate(ionizingPuddlePrefab, puddlePos, Quaternion.identity);
            puddle.Initialize(deathPuddleDuration, deathPuddleJitterIntensity);
            return;
        }

        var go = new GameObject("SlagHusk_IonizingPuddle");
        go.transform.position = puddlePos;
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = deathPuddleRadius;

        var puddleComp = go.AddComponent<IonizingPuddle>();
        puddleComp.Initialize(deathPuddleDuration, deathPuddleJitterIntensity);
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
