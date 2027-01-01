using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Plays a compact horizontal ionizing puff under the player's feet on mid-air double jump.
/// </summary>
public class DoubleJumpPuffEffect : MonoBehaviour
{
    [SerializeField]
    ParticleSystem puffParticles;

    [SerializeField]
    Material particleMaterial;

    [SerializeField]
    Light2D puffLight;

    [SerializeField]
    float peakLightIntensity = 1.4f;

    [SerializeField]
    float lightFadeDuration = 0.16f;

    [SerializeField]
    Color innerColor = new Color(0.9f, 1f, 1f, 0.95f);

    [SerializeField]
    Color outerColor = new Color(0.25f, 0.85f, 1f, 0.85f);

    [SerializeField]
    int particleCount = 12;

    [SerializeField]
    float lifetime = 0.45f;

    float _elapsed;

    void Start()
    {
        if (puffLight == null)
            puffLight = GetComponentInChildren<Light2D>();

        if (puffLight != null)
            puffLight.intensity = peakLightIntensity;

        PlayBurst();
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        if (puffLight == null)
            return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, lightFadeDuration));
        float inv = 1f - t;
        puffLight.intensity = peakLightIntensity * (inv * inv);

        if (t >= 1f)
            puffLight.enabled = false;
    }

    void PlayBurst()
    {
        if (puffParticles == null)
            puffParticles = GetComponent<ParticleSystem>();

        if (puffParticles == null)
            puffParticles = gameObject.AddComponent<ParticleSystem>();

        puffParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var renderer = puffParticles.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            if (particleMaterial != null)
                renderer.sharedMaterial = particleMaterial;

            renderer.sortingOrder = 15;
        }

        var main = puffParticles.main;
        main.duration = 0.3f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
        main.gravityModifier = 0.15f;
        main.startColor = new ParticleSystem.MinMaxGradient(innerColor, outerColor);

        var emission = puffParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)particleCount) });

        var shape = puffParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.45f, 0.06f, 0.05f);

        // Spread horizontally left & right like a thruster ring under the boots
        var velocityOverLifetime = puffParticles.velocityOverLifetime;
        velocityOverLifetime.enabled = true;
        velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
        velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(-3.6f, 3.6f);
        velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.1f);
        velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var limitVel = puffParticles.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.dampen = 0.2f;
        limitVel.limit = 0.8f;

        var sizeOverLifetime = puffParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.5f, 0.75f),
                new Keyframe(1f, 0f)));

        puffParticles.Play();
    }
}
