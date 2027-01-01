using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Lightweight runtime 4-frame sprite sheet animator for Zone 1 enemies.
/// Frame convention: [0] = Idle, [1] = Move, [2] = Windup/Telegraph, [3] = Attack/Special.
/// </summary>
[DisallowMultipleComponent]
public class EnemySpriteSheetAnimator : MonoBehaviour
{
    public enum AnimState
    {
        Idle,
        Moving,
        Windup,
        Attack,
        Recovery,
        Dead
    }

    [Header("Sprite Sheet Frames (4 Frames)")]
    [SerializeField]
    SpriteRenderer spriteRenderer;

    [SerializeField]
    Sprite[] frames = new Sprite[4];

    [Header("Frame Mapping")]
    [SerializeField]
    int windupFrameIndex = 2;

    [SerializeField]
    int attackFrameIndex = 3;

    [SerializeField]
    int recoveryFrameIndex = 3;

    [Header("Timing & Idle Motion")]
    [SerializeField]
    bool alternateIdleFrames;

    [SerializeField]
    float idleFps = 3.2f;

    [SerializeField]
    float moveFps = 7.5f;

    [SerializeField]
    bool enableIdleBreathing = true;

    [SerializeField]
    float breathingAmplitude = 0.018f;

    [SerializeField]
    float breathingFrequency = 2.4f;

    [Header("Death Dissolve")]
    [SerializeField]
    bool destroyOnDeath = true;

    [SerializeField]
    float deathFadeDuration = 0.35f;

    EnemyHealth _health;
    Light2D[] _lights;
    float[] _initialLightIntensities;

    AnimState _state = AnimState.Idle;
    float _animTimer;
    float _breathTimer;
    float _speedMultiplier = 1f;
    int _currentFrameIndex = -1;
    Vector3 _baseAbsScale = Vector3.one;

    float _deathElapsed;
    Color _deathStartColor = Color.white;

    public AnimState CurrentState => _state;
    public SpriteRenderer Renderer => spriteRenderer;

    public void ConfigureBindings(
        SpriteRenderer rendererRef,
        Sprite[] slicedFrames,
        float moveFrameRate = 7.5f,
        bool alternateIdle = false,
        int windupIdx = 2,
        int attackIdx = 3,
        int recoveryIdx = 3,
        bool idleBreathing = true)
    {
        spriteRenderer = rendererRef;
        frames = slicedFrames;
        moveFps = moveFrameRate;
        alternateIdleFrames = alternateIdle;
        windupFrameIndex = windupIdx;
        attackFrameIndex = attackIdx;
        recoveryFrameIndex = recoveryIdx;
        enableIdleBreathing = idleBreathing;
    }

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        _health = GetComponent<EnemyHealth>();
        _lights = GetComponentsInChildren<Light2D>(true);
        if (_lights != null && _lights.Length > 0)
        {
            _initialLightIntensities = new float[_lights.Length];
            for (int i = 0; i < _lights.Length; i++)
                _initialLightIntensities[i] = _lights[i] != null ? _lights[i].intensity : 0f;
        }

        _baseAbsScale = new Vector3(
            Mathf.Max(0.001f, Mathf.Abs(transform.localScale.x)),
            Mathf.Max(0.001f, Mathf.Abs(transform.localScale.y)),
            Mathf.Max(0.001f, Mathf.Abs(transform.localScale.z)));

        // Randomize initial idle breathing phase slightly so packs don't breathe in robotic lockstep
        _breathTimer = Random.Range(0f, Mathf.PI * 2f);
        ApplyFrame(0);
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

    public void SetState(AnimState newState, float speedMultiplier = 1f)
    {
        if (_state == AnimState.Dead)
            return;

        _speedMultiplier = Mathf.Max(0.2f, speedMultiplier);
        if (_state == newState)
            return;

        bool wasIdle = _state == AnimState.Idle;
        _state = newState;
        _animTimer = 0f;

        if (wasIdle && enableIdleBreathing)
            ResetBreathingScale();

        RefreshImmediateFrame();
    }

    /// <summary>
    /// Ensures the sprite faces the desired world horizontal direction regardless of whether
    /// transform.localScale.x is mirrored (EnemyGroundMovement) or positive (airborne controllers).
    /// Assumes source sprite sheets are drawn facing right (+X).
    /// </summary>
    public void SetFacing(bool faceRight)
    {
        if (spriteRenderer == null)
            return;

        bool scaleMirrored = transform.lossyScale.x < 0f;
        spriteRenderer.flipX = faceRight ? scaleMirrored : !scaleMirrored;
    }

    /// <summary>
    /// Synchronizes flipX for enemies whose facing is driven via transform.localScale.x sign.
    /// </summary>
    public void SyncFacingFromScale()
    {
        SetFacing(transform.localScale.x >= 0f);
    }

    void Update()
    {
        if (_state == AnimState.Dead)
        {
            TickDeathDissolve();
            return;
        }

        switch (_state)
        {
            case AnimState.Idle:
                TickIdle();
                break;

            case AnimState.Moving:
                TickMoving();
                break;

            case AnimState.Windup:
                ApplyFrame(windupFrameIndex);
                break;

            case AnimState.Attack:
                ApplyFrame(attackFrameIndex);
                break;

            case AnimState.Recovery:
                ApplyFrame(recoveryFrameIndex);
                break;
        }
    }

    void TickIdle()
    {
        if (alternateIdleFrames)
        {
            _animTimer += Time.deltaTime * Mathf.Max(0.5f, idleFps);
            int idx = Mathf.FloorToInt(_animTimer) % 2;
            ApplyFrame(idx);
        }
        else
        {
            ApplyFrame(0);
        }

        if (enableIdleBreathing && breathingAmplitude > 0.0001f)
        {
            _breathTimer += Time.deltaTime * breathingFrequency;
            float s = Mathf.Sin(_breathTimer) * breathingAmplitude;
            float signX = transform.localScale.x >= 0f ? 1f : -1f;
            transform.localScale = new Vector3(
                _baseAbsScale.x * (1f - s * 0.5f) * signX,
                _baseAbsScale.y * (1f + s),
                _baseAbsScale.z);
        }
    }

    void TickMoving()
    {
        float effectiveFps = Mathf.Max(0.5f, moveFps * _speedMultiplier);
        _animTimer += Time.deltaTime * effectiveFps;
        int idx = Mathf.FloorToInt(_animTimer) % 2;
        ApplyFrame(idx);
    }

    void RefreshImmediateFrame()
    {
        switch (_state)
        {
            case AnimState.Idle:
                ApplyFrame(0);
                break;
            case AnimState.Moving:
                ApplyFrame(1);
                break;
            case AnimState.Windup:
                ApplyFrame(windupFrameIndex);
                break;
            case AnimState.Attack:
                ApplyFrame(attackFrameIndex);
                break;
            case AnimState.Recovery:
                ApplyFrame(recoveryFrameIndex);
                break;
        }
    }

    void ApplyFrame(int index)
    {
        if (spriteRenderer == null || frames == null || frames.Length == 0)
            return;

        int clamped = Mathf.Clamp(index, 0, frames.Length - 1);
        if (clamped == _currentFrameIndex && spriteRenderer.sprite != null)
            return;

        if (frames[clamped] != null)
        {
            spriteRenderer.sprite = frames[clamped];
            _currentFrameIndex = clamped;
        }
    }

    void ResetBreathingScale()
    {
        float signX = transform.localScale.x >= 0f ? 1f : -1f;
        transform.localScale = new Vector3(_baseAbsScale.x * signX, _baseAbsScale.y, _baseAbsScale.z);
    }

    void HandleDeath()
    {
        if (_state == AnimState.Dead)
            return;

        _state = AnimState.Dead;
        _deathElapsed = 0f;
        ResetBreathingScale();
        ApplyFrame(recoveryFrameIndex);

        if (spriteRenderer != null)
            _deathStartColor = spriteRenderer.color;

        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = false;
        }

        if (_lights != null && _initialLightIntensities != null)
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] != null && i < _initialLightIntensities.Length)
                    _initialLightIntensities[i] = _lights[i].intensity;
            }
        }
    }

    void TickDeathDissolve()
    {
        _deathElapsed += Time.deltaTime;
        float t = deathFadeDuration > 0.01f ? Mathf.Clamp01(_deathElapsed / deathFadeDuration) : 1f;
        float alpha = 1f - t;

        if (spriteRenderer != null)
        {
            Color c = _deathStartColor;
            c.a = _deathStartColor.a * alpha;
            spriteRenderer.color = c;
        }

        if (_lights != null && _initialLightIntensities != null)
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] != null && i < _initialLightIntensities.Length)
                    _lights[i].intensity = _initialLightIntensities[i] * alpha;
            }
        }

        if (t >= 1f && destroyOnDeath)
            Destroy(gameObject);
    }
}
