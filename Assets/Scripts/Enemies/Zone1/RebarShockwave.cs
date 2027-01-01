using UnityEngine;

/// <summary>
/// Short ground shockwave spawned by Rebar Amalgam's overhead slam.
/// Travels along the ground and deals 1 Proton damage + knockback to the player.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class RebarShockwave : MonoBehaviour
{
    [SerializeField]
    float speed = 9f;

    [SerializeField]
    float maxDistance = 3.5f;

    [SerializeField]
    float damage = 1f;

    [SerializeField]
    float knockbackForce = 18f;

    [SerializeField]
    LayerMask groundLayer;

    float _directionX = 1f;
    float _distanceTraveled;
    bool _hasHitPlayer;

    public void Initialize(float dirX, float waveSpeed, float waveDistance, float waveDamage, float knockback, LayerMask wallMask)
    {
        _directionX = dirX >= 0f ? 1f : -1f;
        speed = Mathf.Max(0.5f, waveSpeed);
        maxDistance = Mathf.Max(0.5f, waveDistance);
        damage = Mathf.Max(0f, waveDamage);
        knockbackForce = Mathf.Max(0f, knockback);
        groundLayer = wallMask;

        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * _directionX;
        transform.localScale = s;
    }

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;
    }

    void Update()
    {
        float step = speed * Time.deltaTime;
        transform.position += new Vector3(_directionX * step, 0f, 0f);
        _distanceTraveled += step;

        if (_distanceTraveled >= maxDistance)
        {
            Destroy(gameObject);
            return;
        }

        if (groundLayer != 0 && Physics2D.Raycast(transform.position, new Vector2(_directionX, 0f), 0.25f, groundLayer))
            Destroy(gameObject);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (_hasHitPlayer)
            return;

        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerHealth>() == null)
            return;

        _hasHitPlayer = true;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            Vector2 hitDir = new Vector2(_directionX, 0.2f).normalized;
            damageable.TakeDamage(new DamageInfo(damage, other.ClosestPoint(transform.position), hitDir));
        }

        Rigidbody2D playerRb = other.GetComponentInParent<Rigidbody2D>();
        if (playerRb != null && knockbackForce > 0f)
        {
            Vector2 knockVec = new Vector2(_directionX * 1.2f, 0.3f).normalized;
            playerRb.linearVelocity = Vector2.zero;
            playerRb.AddForce(knockVec * knockbackForce, ForceMode2D.Impulse);
        }
    }
}
