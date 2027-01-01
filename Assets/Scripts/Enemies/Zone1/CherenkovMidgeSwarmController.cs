using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Cherenkov Midge-Swarm (Phase-Lattice - Common Airborne Disruptor):
/// Hovers in a sine-wave pattern above melee reach, every 3s condenses for 0.6s telegraph
/// then dashes straight at player torso. On contact: deals ZERO direct Proton damage on first touch,
/// instead drains 15% Ion Concentration from PlayerHealth and triggers OnNuclearJitterTriggered.
/// 12% Ion Concentration yield on death.
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(EnemyHealth))]
[RequireComponent(typeof(EnemyPerception))]
[RequireComponent(typeof(EnemyAnimatorBridge))]
[RequireComponent(typeof(EnemyHitFeedback))]
[RequireComponent(typeof(IonYieldOnDeath))]
public class CherenkovMidgeSwarmController : MonoBehaviour, IMovable, IDamageable
{
    public enum State
    {
        HoverPatrol,
        HoverApproach,
        Condensing,
        Dashing
    }

    public static event Action<float> OnNuclearJitterTriggered;

    [Header("Configs")]
    [SerializeField]
    EnemyMovementConfig movementConfig;

    [SerializeField]
    EnemyCombatConfig combatConfig;

    [SerializeField]
    EnemyPerceptionConfig perceptionConfig;

    [SerializeField]
    PlayerReferenceSO playerReference;

    [Header("Perception")]
    [SerializeField]
    Transform eyePoint;

    [SerializeField]
    LayerMask visionBlockers;

    [Header("Visuals & Lighting")]
    [SerializeField]
    EnemySpriteSheetAnimator sheetAnimator;

    [SerializeField]
    Light2D cherenkovLight;

    [SerializeField]
    float hoverLightIntensity = 0.85f;

    [SerializeField]
    float condenseLightIntensity = 1.5f;

    [Header("Sine-Wave Hover")]
    [SerializeField]
    float hoverSpeed = 3.2f;

    [SerializeField]
    float hoverHeightAbovePlayer = 2.2f;

    [SerializeField]
    float hoverSineAmplitude = 0.45f;

    [SerializeField]
    float hoverSineFrequency = 2.8f;

    [SerializeField]
    float patrolAmplitudeX = 2.2f;

    [Header("Condense & Straight-Line Dash")]
    [SerializeField]
    float dashInterval = 3f;

    [SerializeField]
    float condenseDuration = 0.6f;

    [SerializeField]
    float dashSpeed = 14f;

    [SerializeField]
    float dashDuration = 0.45f;

    [SerializeField]
    float playerTorsoOffsetY = 0.5f;

    [Header("Contact Disruptor Payload")]
    [SerializeField]
    float ionDrainPercent = 15f;

    [SerializeField]
    float nuclearJitterIntensity = 0.85f;

    [SerializeField]
    float contactDrainCooldown = 1f;

    [SerializeField]
    float ionYieldPercent = 12f;

    Rigidbody2D _rb;
    EnemyHealth _health;
    EnemyPerception _perception;
    EnemyAnimatorBridge _anim;
    IonYieldOnDeath _ionYield;
    SpriteRenderer _spriteRenderer;

    State _state = State.HoverPatrol;
    Vector3 _spawnOrigin;
    Vector3 _baseAbsScale;
    Vector2 _dashDirection = Vector2.right;
    bool _facingRight = true;
    bool _scaleModified;

    float _sineTime;
    float _dashCooldownTimer;
    float _stateTimer;
    float _contactCooldownTimer;

    float _knockbackTimer;
    float _knockbackDuration;
    Vector2 _knockbackVelocity;

    public State CurrentState => _state;
    public Transform Transform => transform;
    public bool IsPatrolWaiting => false;
    public bool IsKnockedBack => _knockbackTimer > 0f;

    public void ApplyConfigBindings(
        EnemyMovementConfig moveCfg,
        EnemyCombatConfig combatCfg,
        EnemyPerceptionConfig perceptionCfg,
        PlayerReferenceSO playerRef,
        Transform eye,
        LayerMask blockerMask,
        EnemySpriteSheetAnimator spriteAnim = null,
        Light2D glowLight = null)
    {
        movementConfig = moveCfg;
        combatConfig = combatCfg;
        perceptionConfig = perceptionCfg;
        playerReference = playerRef;
        eyePoint = eye;
        visionBlockers = blockerMask;
        if (spriteAnim != null)
            sheetAnimator = spriteAnim;
        if (glowLight != null)
            cherenkovLight = glowLight;
    }

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.gravityScale = 0f;

        _health = GetComponent<EnemyHealth>();
        _perception = GetComponent<EnemyPerception>();
        _anim = GetComponent<EnemyAnimatorBridge>();
        _ionYield = GetComponent<IonYieldOnDeath>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (sheetAnimator == null)
            sheetAnimator = GetComponent<EnemySpriteSheetAnimator>();
        if (cherenkovLight == null)
            cherenkovLight = GetComponentInChildren<Light2D>();
        if (cherenkovLight != null)
            cherenkovLight.intensity = hoverLightIntensity;

        _spawnOrigin = transform.position;
        _baseAbsScale = new Vector3(
            Mathf.Abs(transform.localScale.x),
            Mathf.Abs(transform.localScale.y),
            Mathf.Abs(transform.localScale.z));

        _health.ApplyBindings(combatConfig, 2.5f);
        _perception.ApplyBindings(
            perceptionConfig,
            eyePoint,
            playerReference,
            0f,
            11f,
            6.5f,
            4f,
            360f,
            2.5f,
            visionBlockers);
        _anim.ApplyBindings(_health);
        _ionYield.ApplyBindings(ionYieldPercent, playerReference);

        _dashCooldownTimer = dashInterval * 0.5f;
    }

    void FixedUpdate()
    {
        if (_health.IsDead)
            return;

        _sineTime += Time.fixedDeltaTime;

        if (_contactCooldownTimer > 0f)
            _contactCooldownTimer -= Time.fixedDeltaTime;

        if (TickKnockbackFixed())
        {
            _anim.SetLocomotionSpeed(0f);
            RestoreVisualScale();
            if (sheetAnimator != null)
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Idle);
            return;
        }

        Transform player = playerReference != null ? playerReference.Target : null;
        PerceptionSnapshot snap = player != null ? _perception.Tick(player) : default;

        switch (_state)
        {
            case State.HoverPatrol:
                TickHoverPatrol(player, snap);
                break;

            case State.HoverApproach:
                TickHoverApproach(player, snap);
                break;

            case State.Condensing:
                TickCondensing(player);
                break;

            case State.Dashing:
                TickDashing();
                break;
        }
    }

    void TickHoverPatrol(Transform player, PerceptionSnapshot snap)
    {
        RestoreVisualScale();
        SetCherenkovGlow(hoverLightIntensity + Mathf.Sin(_sineTime * 4.5f) * 0.1f);

        if (player != null && snap.RemembersPlayer)
        {
            _state = State.HoverApproach;
            return;
        }

        PatrolFixedUpdate();
        _anim.SetLocomotionSpeed(0.6f);
        if (sheetAnimator != null)
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Idle);
    }

    void TickHoverApproach(Transform player, PerceptionSnapshot snap)
    {
        RestoreVisualScale();
        SetCherenkovGlow(hoverLightIntensity * 1.1f + Mathf.Sin(_sineTime * 6f) * 0.12f);

        if (player == null || !snap.RemembersPlayer)
        {
            _state = State.HoverPatrol;
            return;
        }

        _dashCooldownTimer -= Time.fixedDeltaTime;
        if (_dashCooldownTimer <= 0f && snap.DistanceToPlayer <= _perception.GetAttackRadius())
        {
            EnterCondensing(player);
            return;
        }

        ChaseFixedUpdate(player, false);
        _anim.SetLocomotionSpeed(1f);
        if (sheetAnimator != null)
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Moving, 1.35f);
    }

    void EnterCondensing(Transform player)
    {
        _state = State.Condensing;
        _stateTimer = condenseDuration;
        _rb.linearVelocity = Vector2.zero;
        PrepareAttackFacing(player);
        _anim.SetLocomotionSpeed(0f);

        if (sheetAnimator != null)
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Windup);
    }

    void TickCondensing(Transform player)
    {
        _rb.linearVelocity = Vector2.zero;

        // Tighten into a condensed sphere during 0.6s telegraph
        float progress = 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.01f, condenseDuration));
        float minScale = sheetAnimator != null ? 0.88f : 0.55f;
        float condenseScale = Mathf.Lerp(1f, minScale, progress);
        ApplyVisualScale(condenseScale, condenseScale);
        SetCherenkovGlow(Mathf.Lerp(hoverLightIntensity, condenseLightIntensity, progress));

        if (sheetAnimator != null)
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Windup);

        if (player != null)
        {
            Vector2 torsoTarget = (Vector2)player.position + Vector2.up * playerTorsoOffsetY;
            Vector2 toTarget = torsoTarget - (Vector2)transform.position;
            if (toTarget.sqrMagnitude > 0.001f)
                _dashDirection = toTarget.normalized;
            PrepareAttackFacing(player);
        }

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer <= 0f)
        {
            RestoreVisualScale();
            _state = State.Dashing;
            _stateTimer = dashDuration;
            _anim.TriggerAttack();
            UpdateFacing(_dashDirection.x);
            if (sheetAnimator != null)
                sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Attack);
            _rb.linearVelocity = _dashDirection * dashSpeed;
        }
    }

    void TickDashing()
    {
        _rb.linearVelocity = _dashDirection * dashSpeed;
        SetCherenkovGlow(condenseLightIntensity);
        if (sheetAnimator != null)
            sheetAnimator.SetState(EnemySpriteSheetAnimator.AnimState.Attack);

        _stateTimer -= Time.fixedDeltaTime;
        if (_stateTimer <= 0f)
        {
            _rb.linearVelocity = Vector2.zero;
            _dashCooldownTimer = dashInterval;
            _state = State.HoverApproach;
        }
    }

    public void PatrolFixedUpdate()
    {
        float targetX = _spawnOrigin.x + Mathf.Sin(_sineTime * 0.9f) * patrolAmplitudeX;
        float targetY = _spawnOrigin.y + Mathf.Sin(_sineTime * hoverSineFrequency) * hoverSineAmplitude;
        Vector2 desired = new Vector2(targetX, targetY);
        Vector2 toDesired = desired - (Vector2)transform.position;

        float spd = movementConfig != null ? movementConfig.moveSpeed * movementConfig.patrolSpeedMultiplier : hoverSpeed * 0.5f;
        _rb.linearVelocity = toDesired.sqrMagnitude > 0.04f ? toDesired.normalized * spd : Vector2.zero;
        UpdateFacing(_rb.linearVelocity.x);
    }

    public bool ChaseFixedUpdate(Transform target, bool retreating)
    {
        if (target == null)
            return false;

        float spd = movementConfig != null ? movementConfig.moveSpeed : hoverSpeed;
        float sineOffsetY = Mathf.Sin(_sineTime * hoverSineFrequency) * hoverSineAmplitude;
        Vector2 hoverTarget = new Vector2(target.position.x, target.position.y + hoverHeightAbovePlayer + sineOffsetY);

        Vector2 toTarget = hoverTarget - (Vector2)transform.position;
        if (retreating)
            toTarget = -toTarget;

        _rb.linearVelocity = toTarget.sqrMagnitude > 0.04f ? toTarget.normalized * spd : Vector2.zero;
        UpdateFacing(target.position.x - transform.position.x);
        return true;
    }

    public void StopHorizontal()
    {
        _rb.linearVelocity = Vector2.zero;
    }

    public void PrepareAttackFacing(Transform target)
    {
        if (target != null)
            UpdateFacing(target.position.x - transform.position.x);
    }

    public void ApplyKnockback(Vector2 direction, float speed, float duration)
    {
        if (speed <= 0f || duration <= 0f)
            return;

        _knockbackDuration = duration;
        _knockbackTimer = duration;
        Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.left;
        _knockbackVelocity = dir * speed;
        _rb.linearVelocity = _knockbackVelocity;
    }

    public bool TickKnockbackFixed()
    {
        if (_knockbackTimer <= 0f)
            return false;

        _knockbackTimer -= Time.fixedDeltaTime;
        if (_knockbackTimer <= 0f)
        {
            _knockbackTimer = 0f;
            _rb.linearVelocity = Vector2.zero;
            return false;
        }

        float t = Mathf.Clamp01(_knockbackTimer / Mathf.Max(0.001f, _knockbackDuration));
        _rb.linearVelocity = _knockbackVelocity * (t * t);
        return true;
    }

    void UpdateFacing(float dx)
    {
        if (Mathf.Abs(dx) < 0.05f)
            return;

        _facingRight = dx > 0f;
        if (sheetAnimator != null)
        {
            sheetAnimator.SetFacing(_facingRight);
        }
        else if (_spriteRenderer != null)
        {
            _spriteRenderer.flipX = !_facingRight;
        }
    }

    void SetCherenkovGlow(float intensity)
    {
        if (cherenkovLight != null)
            cherenkovLight.intensity = intensity;
    }

    void ApplyVisualScale(float multX, float multY)
    {
        _scaleModified = true;
        transform.localScale = new Vector3(
            _baseAbsScale.x * multX,
            _baseAbsScale.y * multY,
            _baseAbsScale.z);
    }

    void RestoreVisualScale()
    {
        if (!_scaleModified)
            return;

        _scaleModified = false;
        transform.localScale = new Vector3(
            _baseAbsScale.x,
            _baseAbsScale.y,
            _baseAbsScale.z);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryDisruptPlayer(other.gameObject);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryDisruptPlayer(collision.gameObject);
    }

    void TryDisruptPlayer(GameObject targetObj)
    {
        if (_health.IsDead || _contactCooldownTimer > 0f)
            return;

        PlayerHealth playerHealth = targetObj.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null && !targetObj.CompareTag("Player"))
            return;

        _contactCooldownTimer = contactDrainCooldown;

        // Zero direct Proton damage on first touch: drain 15% Ion Concentration + trigger Nuclear Jitter
        if (playerHealth != null)
            playerHealth.DrainIons(ionDrainPercent, triggerJitter: true);

        OnNuclearJitterTriggered?.Invoke(nuclearJitterIntensity);

        // Bounce slightly away after contact
        _rb.linearVelocity = -_dashDirection * (hoverSpeed * 0.9f);
        _dashCooldownTimer = dashInterval;
        _state = State.HoverApproach;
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
