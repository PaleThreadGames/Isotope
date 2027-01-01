using System.Collections;
using UnityEngine;

/// <summary>
/// Shared enemy hit reaction: unlit silhouette hit flash, knockback delegation to IMovable, and perception alert.
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class EnemyHitFeedback : MonoBehaviour
{
    [Header("Hit Flash")]
    [SerializeField]
    Material hitFlashMaterial;

    [SerializeField]
    Color flashColor = Color.white;

    [SerializeField]
    float defaultFlashDuration = 0.1f;

    static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    EnemyHealth _health;
    SpriteRenderer _spriteRenderer;
    IMovable _motor;
    EnemyPerception _perception;

    Material _originalMaterial;
    Material _runtimeFlashMaterial;
    Coroutine _flashCoroutine;

    float EffectiveFlashDuration =>
        _health != null && _health.CombatConfig != null && _health.CombatConfig.hitFlashDuration > 0f
            ? _health.CombatConfig.hitFlashDuration
            : defaultFlashDuration;

    void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _spriteRenderer = GetComponent<SpriteRenderer>();
        if (_spriteRenderer == null)
            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        _motor = GetComponent<IMovable>();
        _perception = GetComponent<EnemyPerception>();

        if (_spriteRenderer != null)
            _originalMaterial = _spriteRenderer.sharedMaterial;

        EnsureFlashMaterialInstance();
    }

    void EnsureFlashMaterialInstance()
    {
        if (hitFlashMaterial != null)
        {
            _runtimeFlashMaterial = new Material(hitFlashMaterial);
        }
        else
        {
            Shader shader = Shader.Find("Isotope/2D/SpriteHitFlash");
            if (shader != null)
                _runtimeFlashMaterial = new Material(shader);
        }

        if (_runtimeFlashMaterial != null)
        {
            _runtimeFlashMaterial.SetColor(FlashColorId, flashColor);
            _runtimeFlashMaterial.SetFloat(FlashAmountId, 1f);
        }
    }

    void OnEnable()
    {
        if (_health != null)
            _health.OnDamaged += HandleDamaged;
    }

    void OnDisable()
    {
        if (_health != null)
            _health.OnDamaged -= HandleDamaged;

        RestoreMaterial();
    }

    void OnDestroy()
    {
        if (_runtimeFlashMaterial != null)
            Destroy(_runtimeFlashMaterial);
    }

    void HandleDamaged(DamageInfo info)
    {
        TriggerFlash();

        if (_perception != null)
            _perception.Alert();

        if (!_health.IsDead && _motor != null && info.KnockbackSpeed > 0f)
        {
            float resistance = _health.CombatConfig != null
                ? Mathf.Clamp01(_health.CombatConfig.knockbackResistance)
                : 0f;

            float effectiveSpeed = info.KnockbackSpeed * (1f - resistance);
            if (effectiveSpeed > 0.01f)
            {
                float duration = info.KnockbackDuration > 0f ? info.KnockbackDuration : 0.14f;
                _motor.ApplyKnockback(info.HitDirection, effectiveSpeed, duration);
            }
        }
    }

    public void TriggerFlash()
    {
        if (_spriteRenderer == null)
            return;

        if (_flashCoroutine != null)
            StopCoroutine(_flashCoroutine);

        _flashCoroutine = StartCoroutine(FlashRoutine());
    }

    IEnumerator FlashRoutine()
    {
        if (_runtimeFlashMaterial != null)
        {
            _runtimeFlashMaterial.SetColor(FlashColorId, flashColor);
            _runtimeFlashMaterial.SetFloat(FlashAmountId, 1f);
            _spriteRenderer.sharedMaterial = _runtimeFlashMaterial;
        }

        yield return new WaitForSeconds(EffectiveFlashDuration);

        RestoreMaterial();
        _flashCoroutine = null;
    }

    void RestoreMaterial()
    {
        if (_spriteRenderer != null && _originalMaterial != null)
            _spriteRenderer.sharedMaterial = _originalMaterial;
    }
}
