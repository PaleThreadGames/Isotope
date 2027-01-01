using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Plays a 2D ionizing spark burst + decaying Light2D flash on projectile impact.
/// </summary>
public class EnergyImpactEffect : MonoBehaviour
{
    [Header("Light Flash")]
    [SerializeField]
    Light2D impactLight;

    [SerializeField]
    float peakLightIntensity = 2.6f;

    [SerializeField]
    float lightFlashDuration = 0.18f;

    [Header("Spark Burst")]
    [SerializeField]
    ParticleSystem sparkParticles;

    [SerializeField]
    Material particleMaterial;

    [SerializeField]
    Texture2D sparkTexture;

    [SerializeField]
    Color coreColor = new Color(0.9f, 1f, 1f, 1f);

    [SerializeField]
    Color glowColor = new Color(0.2f, 0.85f, 1f, 1f);

    [SerializeField]
    int sparkCount = 18;

    [SerializeField]
    float lifetime = 0.6f;

    float _elapsed;
    bool _initialized;

    /// <summary>Configures direction & intensity multiplier (e.g. 1.0 for enemy hit, 0.55 for wall hit).</summary>
    public void PlayImpact(Vector2 hitDirection, float intensityScale = 1f)
    {
        _initialized = true;
        peakLightIntensity *= intensityScale;

        if (impactLight == null)
            impactLight = GetComponentInChildren<Light2D>();

        if (impactLight != null)
        {
            impactLight.intensity = peakLightIntensity;
            impactLight.pointLightOuterRadius *= Mathf.Lerp(0.65f, 1f, intensityScale);
        }

        ConfigureAndPlaySparks(hitDirection, intensityScale);
        Destroy(gameObject, lifetime);
    }

    void Start()
    {
        if (!_initialized)
            PlayImpact(Vector2.zero, 1f);
    }

    void Update()
    {
        if (impactLight == null)
            return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, lightFlashDuration));
        float eased = 1f - t;
        impactLight.intensity = peakLightIntensity * (eased * eased);

        if (t >= 1f)
            impactLight.enabled = false;
    }

    void ConfigureAndPlaySparks(Vector2 hitDirection, float scale)
    {
        if (sparkParticles == null)
            sparkParticles = GetComponent<ParticleSystem>();

        if (sparkParticles == null)
            sparkParticles = gameObject.AddComponent<ParticleSystem>();

        sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var renderer = sparkParticles.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            if (particleMaterial != null)
                renderer.sharedMaterial = particleMaterial;

            renderer.sortingOrder = 25;
        }

        var main = sparkParticles.main;
        main.duration = 0.35f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f * scale, 8.5f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f * scale, 0.24f * scale);
        main.gravityModifier = 0.65f;
        main.startColor = new ParticleSystem.MinMaxGradient(coreColor, glowColor);

        var emission = sparkParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        int burstAmt = Mathf.Max(5, Mathf.RoundToInt(sparkCount * scale));
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstAmt) });

        var shape = sparkParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;
        if (hitDirection.sqrMagnitude > 0.01f)
        {
            // Spray sparks mostly outward & bouncing back from the impact surface, plus scatter
            shape.arc = 240f;
            float backAngle = Mathf.Atan2(-hitDirection.y, -hitDirection.x) * Mathf.Rad2Deg;
            shape.rotation = new Vector3(0f, 0f, backAngle - 120f);
        }
        else
        {
            shape.arc = 360f;
        }

        var limitVelocity = sparkParticles.limitVelocityOverLifetime;
        limitVelocity.enabled = true;
        limitVelocity.dampen = 0.22f;
        limitVelocity.limit = 1.2f;

        var sizeOverLifetime = sparkParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve shrink = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.55f, 0.75f),
            new Keyframe(1f, 0f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, shrink);

        sparkParticles.Play();
    }
}
