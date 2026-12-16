using UnityEngine;

/// <summary>
/// Synchronizes PlayerController, PlayerShooter, and PlayerHealth state with the Player Animator and SpriteRenderer facing.
/// </summary>
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(PlayerController))]
public class PlayerAnimatorBridge : MonoBehaviour
{
    [SerializeField]
    Animator animator;

    [SerializeField]
    SpriteRenderer spriteRenderer;

    [SerializeField]
    PlayerController playerController;

    [SerializeField]
    PlayerShooter playerShooter;

    [SerializeField]
    PlayerHealth playerHealth;

    [SerializeField]
    Rigidbody2D rb;

    static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    static readonly int IsSlidingHash = Animator.StringToHash("IsSliding");
    static readonly int VerticalVelocityHash = Animator.StringToHash("VerticalVelocity");
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int JumpHash = Animator.StringToHash("Jump");
    static readonly int AttackHash = Animator.StringToHash("Attack");
    static readonly int SlideHash = Animator.StringToHash("Slide");
    static readonly int TakeDamageHash = Animator.StringToHash("TakeDamage");

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (playerController == null)
            playerController = GetComponent<PlayerController>();
        if (playerShooter == null)
            playerShooter = GetComponent<PlayerShooter>();
        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();
    }

    void OnEnable()
    {
        if (playerController != null)
        {
            playerController.OnJumped += HandleJumped;
            playerController.OnDashed += HandleDashed;
        }
        if (playerShooter != null)
            playerShooter.OnFired += HandleFired;
        if (playerHealth != null)
            playerHealth.OnDamaged += HandleDamaged;
    }

    void OnDisable()
    {
        if (playerController != null)
        {
            playerController.OnJumped -= HandleJumped;
            playerController.OnDashed -= HandleDashed;
        }
        if (playerShooter != null)
            playerShooter.OnFired -= HandleFired;
        if (playerHealth != null)
            playerHealth.OnDamaged -= HandleDamaged;
    }

    void Update()
    {
        if (playerController != null && spriteRenderer != null)
            spriteRenderer.flipX = playerController.FacingDirection < 0f;

        if (animator == null)
            return;

        if (playerController != null)
        {
            animator.SetBool(IsGroundedHash, playerController.IsGrounded);
            animator.SetBool(IsSlidingHash, playerController.IsDashing);
        }

        if (rb != null)
        {
            animator.SetFloat(VerticalVelocityHash, rb.linearVelocity.y);
            animator.SetFloat(SpeedHash, Mathf.Abs(rb.linearVelocity.x));
        }
    }

    void HandleJumped()
    {
        if (animator != null)
        {
            animator.SetBool(IsGroundedHash, false);
            animator.SetTrigger(JumpHash);
        }
    }

    void HandleDashed()
    {
        if (animator != null)
        {
            animator.SetBool(IsSlidingHash, true);
            animator.SetTrigger(SlideHash);
        }
    }

    void HandleFired()
    {
        if (animator != null)
            animator.SetTrigger(AttackHash);
    }

    void HandleDamaged(int amount)
    {
        if (animator != null)
            animator.SetTrigger(TakeDamageHash);
    }
}
