using System;
using UnityEngine;

public class EnemyHealth : MonoBehaviour, IDamageable
{
    [SerializeField]
    EnemyCombatConfig combatConfig;

    [SerializeField]
    float legacyMaxHealth = 3f;

    public event Action<DamageInfo> OnDamaged;
    public event Action OnDeath;

    /// <summary>Optional pre-damage filter (e.g., frontal shield guard). Return false to block damage.</summary>
    public Func<DamageInfo, bool> DamageInterceptor { get; set; }

    public bool IsDead { get; private set; }
    public float CurrentHealth { get; private set; }
    public EnemyCombatConfig CombatConfig => combatConfig;

    /// <summary>Optional orchestrator hook so combat SO + legacy fallback apply before first damage.</summary>
    public void ApplyBindings(EnemyCombatConfig config, float legacyMax)
    {
        combatConfig = config;
        legacyMaxHealth = legacyMax;
        float max = combatConfig != null ? combatConfig.maxHealth : legacyMaxHealth;
        CurrentHealth = max;
    }

    void Awake()
    {
        if (CurrentHealth <= 0f)
        {
            float max = combatConfig != null ? combatConfig.maxHealth : legacyMaxHealth;
            CurrentHealth = max;
        }
    }

    public void TakeDamage(float amount)
    {
        TakeDamage(new DamageInfo(amount, transform.position, Vector2.zero));
    }

    public void TakeDamage(DamageInfo info)
    {
        if (IsDead)
            return;

        if (DamageInterceptor != null && !DamageInterceptor(info))
            return;

        CurrentHealth -= info.Amount;
        bool fatal = CurrentHealth <= 0f;
        if (fatal)
            IsDead = true;

        OnDamaged?.Invoke(info);

        if (fatal)
            OnDeath?.Invoke();
    }
}
