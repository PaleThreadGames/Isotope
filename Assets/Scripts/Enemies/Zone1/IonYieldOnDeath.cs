using UnityEngine;

/// <summary>
/// Grants Ion Concentration to PlayerHealth (or spawns an Anion pickup) when EnemyHealth dies.
/// Canonical Zone 1 yields: Slag-Husk 8%, Rebar Amalgam 22%, Cherenkov Midge-Swarm 12%.
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class IonYieldOnDeath : MonoBehaviour
{
    [SerializeField, Range(0f, 100f)]
    float ionYieldPercent = 8f;

    [SerializeField]
    PlayerReferenceSO playerReference;

    [Tooltip("Optional Anion pickup prefab. If null, ions are siphoned directly into PlayerHealth.")]
    [SerializeField]
    GameObject anionPickupPrefab;

    EnemyHealth _health;
    bool _hasGranted;

    public float IonYieldPercent => ionYieldPercent;

    public void ApplyBindings(float yieldPercent, PlayerReferenceSO playerRef = null, GameObject pickupPrefab = null)
    {
        ionYieldPercent = Mathf.Max(0f, yieldPercent);
        if (playerRef != null)
            playerReference = playerRef;
        if (pickupPrefab != null)
            anionPickupPrefab = pickupPrefab;
    }

    void Awake()
    {
        _health = GetComponent<EnemyHealth>();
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

    void HandleDeath()
    {
        if (_hasGranted || ionYieldPercent <= 0f)
            return;

        _hasGranted = true;

        if (anionPickupPrefab != null)
        {
            Instantiate(anionPickupPrefab, transform.position, Quaternion.identity);
            return;
        }

        PlayerHealth playerHealth = ResolvePlayerHealth();
        if (playerHealth != null)
            playerHealth.AddIons(ionYieldPercent);
    }

    PlayerHealth ResolvePlayerHealth()
    {
        if (playerReference != null && playerReference.Target != null)
        {
            var ph = playerReference.Target.GetComponent<PlayerHealth>();
            if (ph != null)
                return ph;
        }

        return FindFirstObjectByType<PlayerHealth>();
    }
}
