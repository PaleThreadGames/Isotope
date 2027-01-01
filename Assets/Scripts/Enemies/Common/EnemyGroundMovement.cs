using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Ground motor: patrol edge/wall, chase, flip, and hit knockback. Does not decide why it moves.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyGroundMovement : MonoBehaviour, IMovable
{
    [SerializeField]
    EnemyMovementConfig movementConfig;

    [SerializeField]
    Transform groundCheck;

    [SerializeField]
    LayerMask groundLayer;

    [Header("Legacy (when movementConfig is null)")]
    [SerializeField]
    float moveSpeed = 2f;

    [SerializeField]
    float flipDeadzone = 0.5f;

    [SerializeField]
    float groundCheckDistance = 0.5f;

    [SerializeField]
    float patrolWaitTime = 2f;

    Rigidbody2D _rb;
    Collider2D _bodyCollider;
    int _moveDirection = 1;
    bool _isWaiting;

    float _knockbackTimer;
    float _knockbackDuration;
    float _knockbackInitialSpeedX;

    /// <summary>Set by orchestrator: still patrolling when patrol wait coroutine ends.</summary>
    public Func<bool> IsPatrollingStateActive { get; set; }

    public Transform Transform => transform;

    public bool IsPatrolWaiting => _isWaiting;

    public bool IsKnockedBack => _knockbackTimer > 0f;

    float EffectiveMoveSpeed => movementConfig != null ? movementConfig.moveSpeed : moveSpeed;
    float EffectiveFlipDeadzone => movementConfig != null ? movementConfig.flipDeadzone : flipDeadzone;
    float EffectiveGroundCheckDistance => movementConfig != null ? movementConfig.groundCheckDistance : groundCheckDistance;
    float EffectivePatrolWait => movementConfig != null ? movementConfig.patrolWaitTime : patrolWaitTime;
    float PatrolSpeedMult => movementConfig != null ? movementConfig.patrolSpeedMultiplier : 0.5f;
    float RetreatSpeedMult => movementConfig != null ? movementConfig.retreatSpeedMultiplier : 0.75f;
    float MinMass => movementConfig != null ? movementConfig.minRigidbodyMass : 100f;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _bodyCollider = GetComponent<Collider2D>();
        if (_rb.mass < 50f && movementConfig != null)
            _rb.mass = Mathf.Max(_rb.mass, MinMass);
        else if (_rb.mass < 50f)
            _rb.mass = 100f;

        if (_moveDirection == 0)
            _moveDirection = 1;
    }

    public void ApplyBindings(
        EnemyMovementConfig config,
        Transform groundCheckRef,
        LayerMask layer,
        float legacySpeed,
        float legacyFlipDeadzone,
        float legacyGroundDist,
        float legacyPatrolWait)
    {
        movementConfig = config;
        groundCheck = groundCheckRef;
        groundLayer = layer;
        if (movementConfig == null)
        {
            moveSpeed = legacySpeed;
            flipDeadzone = legacyFlipDeadzone;
            groundCheckDistance = legacyGroundDist;
            patrolWaitTime = legacyPatrolWait;
        }
    }

    public void ApplyKnockback(Vector2 direction, float speed, float duration)
    {
        if (speed <= 0f || duration <= 0f)
            return;

        float dirX = Mathf.Abs(direction.x) > 0.01f
            ? Mathf.Sign(direction.x)
            : (transform.localScale.x > 0f ? -1f : 1f);

        _isWaiting = false;
        _knockbackDuration = duration;
        _knockbackTimer = duration;
        _knockbackInitialSpeedX = dirX * speed;

        // Subtle upward jolt if resting on the ground
        float upVel = Mathf.Abs(_rb.linearVelocity.y) < 0.15f ? Mathf.Min(1.6f, speed * 0.3f) : _rb.linearVelocity.y;
        _rb.linearVelocity = new Vector2(_knockbackInitialSpeedX, upVel);
    }

    public bool TickKnockbackFixed()
    {
        if (_knockbackTimer <= 0f)
            return false;

        _knockbackTimer -= Time.fixedDeltaTime;
        if (_knockbackTimer <= 0f)
        {
            _knockbackTimer = 0f;
            _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
            return false;
        }

        float normalizedRemaining = Mathf.Clamp01(_knockbackTimer / Mathf.Max(0.001f, _knockbackDuration));
        // Ease-out curve so knockback starts snappy and settles smoothly
        float currentVelX = _knockbackInitialSpeedX * (normalizedRemaining * normalizedRemaining);

        // Stop horizontal push if backed up against a wall
        float dirX = Mathf.Sign(_knockbackInitialSpeedX);
        Vector2 castOrigin = _bodyCollider != null ? (Vector2)_bodyCollider.bounds.center : (Vector2)transform.position + Vector2.up * 0.6f;
        float halfWidth = _bodyCollider != null ? _bodyCollider.bounds.extents.x : 0.75f;
        bool blockedByWall = Physics2D.Raycast(castOrigin, new Vector2(dirX, 0f), halfWidth + 0.12f, groundLayer);

        if (blockedByWall)
            currentVelX = 0f;

        _rb.linearVelocity = new Vector2(currentVelX, _rb.linearVelocity.y);
        return true;
    }

    public void StopHorizontal()
    {
        _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
    }

    public void PatrolFixedUpdate()
    {
        if (_isWaiting)
            return;

        bool isGroundAhead = Physics2D.Raycast(groundCheck.position, Vector2.down, EffectiveGroundCheckDistance, groundLayer);
        bool isWallAhead = Physics2D.Raycast(groundCheck.position, new Vector2(_moveDirection, 0f), 0.2f, groundLayer);

        if (!isGroundAhead || isWallAhead)
        {
            StartCoroutine(WaitAndFlip());
            return;
        }

        _rb.linearVelocity = new Vector2(_moveDirection * (EffectiveMoveSpeed * PatrolSpeedMult), _rb.linearVelocity.y);
        HandleFlipping(_moveDirection);
    }

    /// <returns>True if horizontal move was applied (ground ahead).</returns>
    public bool ChaseFixedUpdate(Transform target, bool retreating)
    {
        if (_isWaiting)
            _isWaiting = false;

        float dx = target.position.x - transform.position.x;
        int moveDir = dx > 0f ? 1 : -1;

        if (Mathf.Abs(dx) > EffectiveFlipDeadzone)
            HandleFlipping(moveDir);

        if (retreating)
            moveDir *= -1;

        bool isGroundAhead = Physics2D.Raycast(groundCheck.position, Vector2.down, EffectiveGroundCheckDistance, groundLayer);

        if (isGroundAhead)
        {
            float mult = retreating ? RetreatSpeedMult : 1f;
            _rb.linearVelocity = new Vector2(moveDir * EffectiveMoveSpeed * mult, _rb.linearVelocity.y);
            return true;
        }

        StopHorizontal();
        return false;
    }

    public void PrepareAttackFacing(Transform target)
    {
        float dx = target.position.x - transform.position.x;
        if (Mathf.Abs(dx) > EffectiveFlipDeadzone)
            HandleFlipping(dx > 0f ? 1 : -1);
    }

    IEnumerator WaitAndFlip()
    {
        _isWaiting = true;
        _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
        yield return new WaitForSeconds(EffectivePatrolWait);

        bool ok = IsPatrollingStateActive != null && IsPatrollingStateActive();
        if (ok)
            Flip();

        _isWaiting = false;
    }

    void HandleFlipping(int direction)
    {
        if (direction > 0 && transform.localScale.x < 0f)
            Flip();
        else if (direction < 0 && transform.localScale.x > 0f)
            Flip();
    }

    void Flip()
    {
        _moveDirection *= -1;
        Vector3 newScale = transform.localScale;
        newScale.x *= -1f;
        transform.localScale = newScale;
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck == null)
            return;

        Gizmos.color = Color.cyan;
        float dist = movementConfig != null ? movementConfig.groundCheckDistance : groundCheckDistance;
        Gizmos.DrawLine(groundCheck.position, groundCheck.position + Vector3.down * dist);
    }
}
