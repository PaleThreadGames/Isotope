using UnityEngine;

/// <summary>
/// Animator parameters and death handling. Attack payloads (projectiles, melee) live on enemy-specific components.
/// Safely no-ops Animator parameter calls when an enemy uses EnemySpriteSheetAnimator without a RuntimeAnimatorController.
/// </summary>
[RequireComponent(typeof(Animator))]
public class EnemyAnimatorBridge : MonoBehaviour
{
    [SerializeField]
    Animator animator;

    [SerializeField]
    EnemyHealth health;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int AttackHash = Animator.StringToHash("Attack");
    static readonly int IsDeadHash = Animator.StringToHash("isDead");

    [SerializeField]
    bool disablePhysicsOnDeath = true;

    bool HasController => animator != null && animator.runtimeAnimatorController != null;

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
    }

    public void ApplyBindings(EnemyHealth healthRef)
    {
        health = healthRef;
    }

    void OnEnable()
    {
        if (health != null)
            health.OnDeath += HandleDeath;
    }

    void OnDisable()
    {
        if (health != null)
            health.OnDeath -= HandleDeath;
    }

    void HandleDeath()
    {
        if (HasController)
            animator.SetBool(IsDeadHash, true);

        if (disablePhysicsOnDeath)
        {
            var rb = GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.simulated = false;
            }
        }
    }

    public bool IsMovementLockedByAttackAnimator
    {
        get
        {
            if (!HasController)
                return false;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            return state.IsName("Attack") || state.IsName("Spawn") || animator.IsInTransition(0);
        }
    }

    public void SetLocomotionSpeed(float speed)
    {
        if (HasController)
            animator.SetFloat(SpeedHash, speed);
    }

    public void TriggerAttack()
    {
        if (HasController)
            animator.SetTrigger(AttackHash);
    }

    /// <summary>Called from death animation event (same GameObject as Animator).</summary>
    public void HandleDeathCleanup()
    {
        Destroy(gameObject);
    }
}
