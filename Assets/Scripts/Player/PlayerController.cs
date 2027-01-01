using System;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 8f;
    public float jumpForce = 12f;

    [Header("Double Jump Settings")]
    public int maxExtraJumps = 1;
    public float doubleJumpForce = 11f;
    public float coyoteTime = 0.1f;
    public GameObject doubleJumpVFXPrefab;

    [Header("Dash Settings")]
    public float dashForce = 24f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 1f;
    private bool canDash = true;
    private bool isDashing;

    [Header("Detection Settings")]
    public LayerMask groundLayer;
    public Transform groundCheck;
    public float wallCheckDistance = 0.1f;

    private Rigidbody2D rb;
    private Collider2D playerCollider;
    private Vector2 moveInput;
    private bool isGrounded;
    private float originalGravity;
    private float facingDirection = 1f;

    private int extraJumpsRemaining;
    private float coyoteTimeCounter;
    private float jumpGroundLockTimer;

    public float FacingDirection => facingDirection;
    public bool IsGrounded => isGrounded;
    public bool IsDashing => isDashing;
    public event Action OnJumped;
    public event Action OnDashed;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<Collider2D>();
        originalGravity = rb.gravityScale;
        extraJumpsRemaining = maxExtraJumps;
    }

    public void OnMove(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();

        if (Mathf.Abs(moveInput.x) < 0.15f)
        {
            moveInput.x = 0f;
        }
        else
        {
            facingDirection = Mathf.Sign(moveInput.x);
        }
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (isDashing || !context.started) return;

        if (isGrounded && moveInput.y < -0.5f && Isotope.World.Zone1.OneWayCatwalk.IsColliderStandingOnAny(playerCollider))
        {
            return;
        }

        if (isGrounded || coyoteTimeCounter > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            isGrounded = false;
            coyoteTimeCounter = 0f;
            jumpGroundLockTimer = 0.08f;
            OnJumped?.Invoke();
        }
        else if (extraJumpsRemaining > 0)
        {
            extraJumpsRemaining--;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, doubleJumpForce);
            OnJumped?.Invoke();

            if (doubleJumpVFXPrefab != null)
            {
                Vector3 puffPos = groundCheck != null
                    ? groundCheck.position
                    : transform.position + Vector3.down * 0.4f;
                Instantiate(doubleJumpVFXPrefab, puffPos, Quaternion.identity);
            }
        }
    }

    public void OnDash(InputAction.CallbackContext context)
    {
        if (context.started && canDash && !isDashing)
        {
            StartCoroutine(Dash());
        }
    }

    private IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;
        OnDashed?.Invoke();

        // Dash in current move direction, or continue facing direction when idle
        float dashDir = moveInput.x != 0f ? Mathf.Sign(moveInput.x) : facingDirection;

        rb.gravityScale = 0f; // Stay level during dash
        rb.linearVelocity = new Vector2(dashDir * dashForce, 0f);

        yield return new WaitForSeconds(dashDuration);

        rb.gravityScale = originalGravity;
        isDashing = false;

        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    void FixedUpdate()
    {
        if (isDashing) return; // Skip movement logic if dashing

        float horizontalMove = moveInput.x * moveSpeed;
        bool touchingWall = IsTouchingWall();

        if (!isGrounded && touchingWall)
        {
            bool pushingIntoWall = (moveInput.x > 0 && IsWallToRight()) || (moveInput.x < 0 && IsWallToLeft());

            if (pushingIntoWall)
            {
                rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            }
            else
            {
                rb.linearVelocity = new Vector2(horizontalMove, rb.linearVelocity.y);
            }
        }
        else
        {
            rb.linearVelocity = new Vector2(horizontalMove, rb.linearVelocity.y);
        }
    }

    bool IsWallToRight() => Physics2D.Raycast(transform.position + Vector3.up * 0.44f, Vector2.right, 0.55f, groundLayer);
    bool IsWallToLeft() => Physics2D.Raycast(transform.position + Vector3.up * 0.44f, Vector2.left, 0.55f, groundLayer);

    bool IsTouchingWall()
    {
        Vector2 origin = (Vector2)transform.position + Vector2.up * 0.44f;
        RaycastHit2D hitRight = Physics2D.BoxCast(origin, new Vector2(0.6f, 1.3f), 0, Vector2.right, wallCheckDistance, groundLayer);
        RaycastHit2D hitLeft = Physics2D.BoxCast(origin, new Vector2(0.6f, 1.3f), 0, Vector2.left, wallCheckDistance, groundLayer);
        return hitRight.collider != null || hitLeft.collider != null;
    }

    void Update()
    {
        if (jumpGroundLockTimer > 0f)
        {
            jumpGroundLockTimer -= Time.deltaTime;
            isGrounded = false;
        }
        else
        {
            isGrounded = groundCheck != null && Physics2D.OverlapCircle(groundCheck.position, 0.2f, groundLayer);
        }

        if (isGrounded)
        {
            coyoteTimeCounter = coyoteTime;
            extraJumpsRemaining = maxExtraJumps;
        }
        else if (coyoteTimeCounter > 0f)
        {
            coyoteTimeCounter -= Time.deltaTime;
        }
    }
}
