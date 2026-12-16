using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dynamic cannon muzzle flash synced to projectile launch: expands on frame 0 and smoothly
/// stretches and fades out with a decaying Light2D + directional spark burst so the shot never cuts off abruptly.
/// </summary>
public class PlayerMuzzleFlash : MonoBehaviour
{
    [Header("Flash Visual")]
    [SerializeField]
    SpriteRenderer flashRenderer;

    [SerializeField]
    float baseScale = 0.72f;

    [SerializeField]
    float flashDuration = 0.095f;

    [SerializeField]
    float followDuration = 0.055f;

    [Header("Light Flash")]
    [SerializeField]
    Light2D muzzleLight;

    [SerializeField]
    float peakLightIntensity = 2.1f;

    [Header("Muzzle Sparks")]
    [SerializeField]
    ParticleSystem sparkParticles;

    [SerializeField]
    Material particleMaterial;

    [SerializeField]
    Color coreColor = new Color(0.92f, 1f, 1f, 1f);

    [SerializeField]
    Color glowColor = new Color(0.22f, 0.88f, 1f, 1f);

    [SerializeField]
    int sparkCount = 6;

    [SerializeField]
    float lifetime = 0.26f;

    Transform _followTarget;
    PlayerController _followController;
    Vector3 _followLocalOffset;
    float _facingSign = 1f;
    float _elapsed;
    bool _initialized;
    Color _baseColor = Color.white;

    void Awake()
    {
        if (flashRenderer == null)
            flashRenderer = GetComponent<SpriteRenderer>();
        if (muzzleLight == null)
            muzzleLight = GetComponentInChildren<Light2D>();

        if (flashRenderer != null)
            _baseColor = flashRenderer.color;
    }

    public void Play(float facingDirection, Transform followTarget = null, Vector3 localMuzzleOffset = default)
    {
        _initialized = true;
        _elapsed = 0f;
        _facingSign = facingDirection < 0f ? -1f : 1f;
        _followTarget = followTarget;
        _followLocalOffset = localMuzzleOffset;
        _followController = followTarget != null ? followTarget.GetComponent<PlayerController>() : null;

        if (_followTarget != null)
            transform.position = _followTarget.TransformPoint(_followLocalOffset);

        if (flashRenderer != null)
            flashRenderer.flipX = _facingSign < 0f;

        if (muzzleLight != null && muzzleLight.transform != transform)
        {
            Vector3 lightLocal = muzzleLight.transform.localPosition;
            lightLocal.x = Mathf.Abs(lightLocal.x) * _facingSign;
            muzzleLight.transform.localPosition = lightLocal;
        }

        ApplyVisualState(0f);
        PlayMuzzleSparks();
        Destroy(gameObject, lifetime);
    }

    void Start()
    {
        if (!_initialized)
            Play(1f);
    }

    void LateUpdate()
    {
        _elapsed += Time.deltaTime;

        // Track the cannon mouth while the horizontal fire pose holds, then detach smoothly during recoil or turn.
        if (_followTarget != null && _elapsed <= followDuration)
        {
            if (_followController != null && Mathf.Sign(_followController.FacingDirection) != _facingSign)
            {
                _followTarget = null;
            }
            else
            {
                transform.position = _followTarget.TransformPoint(_followLocalOffset);
            }
        }
        else
        {
            _followTarget = null;
        }

        float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, flashDuration));
        ApplyVisualState(t);
    }

    void ApplyVisualState(float t)
    {
        const float peakTime = 0.22f;
        float scaleX;
        float scaleY;
        float alpha;

        if (t < peakTime)
        {
            float p = t / peakTime;
            float eased = 1f - (1f - p) * (1f - p);
            scaleX = Mathf.Lerp(0.85f, 1.12f, eased);
            scaleY = Mathf.Lerp(0.90f, 1.12f, eased);
            alpha = 1f;
        }
        else
        {
            float u = (t - peakTime) / (1f - peakTime);
            float easeOut = 1f - (1f - u) * (1f - u);
            scaleX = Mathf.Lerp(1.12f, 1.32f, easeOut);
            scaleY = Mathf.Lerp(1.12f, 0.26f, easeOut);
            alpha = (1f - u) * (1f - u);
        }

        transform.localScale = new Vector3(
            baseScale * scaleX,
            baseScale * scaleY,
            1f);

        if (flashRenderer != null)
        {
            Color c = _baseColor;
            c.a = _baseColor.a * alpha;
            flashRenderer.color = c;
            flashRenderer.enabled = t < 1f;
        }

        if (muzzleLight != null)
        {
            float lightFade = 1f - t;
            muzzleLight.intensity = peakLightIntensity * (lightFade * lightFade);
            muzzleLight.enabled = t < 1f;
        }
    }

    void PlayMuzzleSparks()
    {
        if (sparkCount <= 0)
            return;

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

            renderer.sortingOrder = 12;
        }

        var main = sparkParticles.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 9.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.gravityModifier = 0.15f;
        main.startColor = new ParticleSystem.MinMaxGradient(coreColor, glowColor);

        var emission = sparkParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)sparkCount) });

        var shape = sparkParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.04f;
        shape.arc = 52f;
        float baseAngle = _facingSign >= 0f ? 0f : 180f;
        shape.rotation = new Vector3(0f, 0f, baseAngle - 26f);

        var sizeOverLifetime = sparkParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f)));

        sparkParticles.Play();
    }
}
