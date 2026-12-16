using UnityEngine;

/// <summary>
/// Player energy beam projectile: carries Light2D illumination, deals damage + knockback, and spawns impact VFX.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PlayerProjectile : MonoBehaviour
{
    [Header("Combat")]
    [SerializeField]
    float damage = 1f;

    [SerializeField]
    float knockbackSpeed = 5.5f;

    [SerializeField]
    float knockbackDuration = 0.14f;

    [SerializeField]
    float lifetime = 1.8f;

    [Header("Collision")]
    [SerializeField]
    LayerMask environmentLayer;

    [Header("Impact Effects")]
    [SerializeField]
    GameObject impactVFXPrefab;

    [SerializeField, Range(0.2f, 1f)]
    float wallImpactScale = 0.55f;

    [Header("Trail")]
    [SerializeField]
    TrailRenderer beamTrail;

    [SerializeField]
    Color trailStartColor = new Color(0.35f, 0.92f, 1f, 0.85f);

    [SerializeField]
    Color trailEndColor = new Color(0.1f, 0.55f, 0.95f, 0f);

    [Header("Muzzle Emergence")]
    [SerializeField]
    float emergeDuration = 0.04f;

    [SerializeField, Range(0.2f, 1f)]
    float emergeStartScaleX = 0.48f;

    [SerializeField, Range(0.8f, 1.5f)]
    float emergeStartScaleY = 1.18f;

    Rigidbody2D _rb;
    Collider2D _collider;
    Vector2 _travelDirection = Vector2.right;
    Vector3 _baseScale = Vector3.one;
    float _facingSign = 1f;
    float _emergeElapsed;
    bool _isEmerging;
    bool _hasImpacted;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _collider = GetComponent<Collider2D>();
        _baseScale = new Vector3(
            Mathf.Abs(transform.localScale.x),
            transform.localScale.y,
            transform.localScale.z);
        ConfigureTrail();
    }

    void ConfigureTrail()
    {
        if (beamTrail == null)
            beamTrail = GetComponentInChildren<TrailRenderer>();

        if (beamTrail == null)
            return;

        beamTrail.time = 0.09f;
        beamTrail.minVertexDistance = 0.05f;
        beamTrail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.22f),
            new Keyframe(1f, 0.0f));

        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(trailStartColor, 0f),
                new GradientColorKey(trailEndColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(trailStartColor.a, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        beamTrail.colorGradient = grad;
        beamTrail.sortingOrder = 9;
    }

    void Start()
    {
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        if (!_isEmerging)
            return;

        _emergeElapsed += Time.deltaTime;
        float t = emergeDuration > 0.001f ? Mathf.Clamp01(_emergeElapsed / emergeDuration) : 1f;
        float eased = 1f - (1f - t) * (1f - t);

        ApplyScale(
            Mathf.Lerp(emergeStartScaleX, 1f, eased),
            Mathf.Lerp(emergeStartScaleY, 1f, eased));

        if (t >= 1f)
            _isEmerging = false;
    }

    public void Launch(Vector2 direction, float speed)
    {
        _travelDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        _facingSign = _travelDirection.x < 0f ? -1f : 1f;

        if (_rb == null)
            _rb = GetComponent<Rigidbody2D>();

        _rb.linearVelocity = _travelDirection * speed;

        if (beamTrail != null)
            beamTrail.Clear();

        if (emergeDuration > 0.001f)
        {
            _emergeElapsed = 0f;
            _isEmerging = true;
            ApplyScale(emergeStartScaleX, emergeStartScaleY);
        }
        else
        {
            _isEmerging = false;
            ApplyScale(1f, 1f);
        }
    }

    void ApplyScale(float scaleMultiplierX, float scaleMultiplierY)
    {
        transform.localScale = new Vector3(
            _baseScale.x * _facingSign * scaleMultiplierX,
            _baseScale.y * scaleMultiplierY,
            _baseScale.z);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (_hasImpacted)
            return;

        // Ignore shooter and other projectiles
        if (other.CompareTag("Player") || other.CompareTag("Projectile"))
            return;

        if (other.GetComponentInParent<PlayerController>() != null)
            return;

        // Check damageable targets (enemies, destructibles)
        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            // Let beams pass cleanly over already-dead ragdoll corpses
            EnemyHealth enemyHealth = other.GetComponentInParent<EnemyHealth>();
            if (enemyHealth != null && enemyHealth.IsDead)
                return;

            _hasImpacted = true;
            Vector2 hitPoint = other.ClosestPoint(transform.position);
            Vector2 hitDir = _rb != null && _rb.linearVelocity.sqrMagnitude > 0.01f
                ? _rb.linearVelocity.normalized
                : _travelDirection;

            damageable.TakeDamage(new DamageInfo(damage, hitPoint, hitDir, knockbackSpeed, knockbackDuration));
            SpawnImpactVFX(hitPoint, hitDir, 1f);
            ConsumeBeam();
            return;
        }

        // Ignore non-damageable trigger zones (spawn zones, doors, camera bounds)
        if (other.isTrigger)
            return;

        // Collide with solid environment / ground layers
        if (((1 << other.gameObject.layer) & environmentLayer) != 0)
        {
            _hasImpacted = true;
            Vector2 hitPoint = other.ClosestPoint(transform.position);
            SpawnImpactVFX(hitPoint, _travelDirection, wallImpactScale);
            ConsumeBeam();
        }
    }

    void SpawnImpactVFX(Vector2 position, Vector2 direction, float intensityScale)
    {
        if (impactVFXPrefab == null)
            return;

        GameObject vfx = Instantiate(impactVFXPrefab, position, Quaternion.identity);
        EnergyImpactEffect effect = vfx.GetComponent<EnergyImpactEffect>();
        if (effect != null)
            effect.PlayImpact(direction, intensityScale);
        else
            Destroy(vfx, 1.5f);
    }

    void ConsumeBeam()
    {
        if (_collider != null)
            _collider.enabled = false;

        if (_rb != null)
            _rb.linearVelocity = Vector2.zero;

        // Detach child trail briefly so the energy streak finishes fading smoothly instead of popping out
        if (beamTrail != null && beamTrail.gameObject != gameObject)
        {
            beamTrail.emitting = false;
            beamTrail.transform.SetParent(null, true);
            beamTrail.autodestruct = true;
        }

        Destroy(gameObject);
    }
}
