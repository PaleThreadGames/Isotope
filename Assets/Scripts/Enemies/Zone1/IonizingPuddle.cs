using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 2-second ionizing puddle left by Slag-Husk on death.
/// Triggers minor Nuclear Jitter / contact warning when the player steps in it.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class IonizingPuddle : MonoBehaviour
{
    public static event Action<float> OnNuclearJitterTriggered;

    [SerializeField]
    float duration = 2f;

    [SerializeField]
    float jitterIntensity = 0.25f;

    [SerializeField]
    float jitterTickInterval = 0.5f;

    [SerializeField]
    SpriteRenderer puddleRenderer;

    [SerializeField]
    Light2D puddleLight;

    float _elapsed;
    float _nextTickTime;
    Color _baseColor = new Color(1f, 1f, 1f, 0.92f);
    float _baseLightIntensity = 0.6f;

    public void Initialize(float lifetimeSeconds, float intensity = 0.25f)
    {
        duration = Mathf.Max(0.1f, lifetimeSeconds);
        jitterIntensity = Mathf.Max(0f, intensity);
    }

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        if (puddleRenderer == null)
            puddleRenderer = GetComponent<SpriteRenderer>();
        if (puddleLight == null)
            puddleLight = GetComponentInChildren<Light2D>();

        if (puddleRenderer != null)
            _baseColor = puddleRenderer.color;
        if (puddleLight != null)
            _baseLightIntensity = puddleLight.intensity;
    }

    void Update()
    {
        _elapsed += Time.deltaTime;
        if (_elapsed >= duration)
        {
            Destroy(gameObject);
            return;
        }

        float remaining = 1f - (_elapsed / duration);
        float fade = Mathf.Clamp01(remaining * 1.4f);

        if (puddleRenderer != null)
        {
            Color c = _baseColor;
            c.a = _baseColor.a * fade;
            puddleRenderer.color = c;
        }

        if (puddleLight != null)
            puddleLight.intensity = _baseLightIntensity * fade;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryTriggerJitter(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryTriggerJitter(other);
    }

    void TryTriggerJitter(Collider2D other)
    {
        if (Time.time < _nextTickTime)
            return;

        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        if (!other.CompareTag("Player") && playerHealth == null)
            return;

        _nextTickTime = Time.time + jitterTickInterval;
        if (playerHealth != null)
            playerHealth.DrainIons(0f, triggerJitter: true);
        OnNuclearJitterTriggered?.Invoke(jitterIntensity);
    }
}
