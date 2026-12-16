using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    public event Action<int> OnDamaged;
    public event Action OnCollapsed;
    [Header("Atomic Integrity")]
    public int currentProtons = 3;
    public int maxProtons = 5;

    [Header("Ionic Stabilization")]
    public float ionConcentration = 0f; 
    public float maxConcentration = 100f;
    public float healCost = 33f;

    public void AddIons(float amount)
    {
        ionConcentration = Mathf.Clamp(ionConcentration + amount, 0, maxConcentration);
    }

    public void StabilizeNucleus()
    {
        if (ionConcentration >= healCost && currentProtons < maxProtons)
        {
            ionConcentration -= healCost;
            currentProtons++;
            Debug.Log("Nucleus Stabilized. Current Protons: " + currentProtons);
        }
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0)
            return;

        currentProtons -= amount;
        OnDamaged?.Invoke(amount);
        if (currentProtons <= 0) Collapse();
    }

    void IDamageable.TakeDamage(float amount)
    {
        int dmg = Mathf.Max(1, Mathf.RoundToInt(amount));
        TakeDamage(dmg);
    }

    void IDamageable.TakeDamage(DamageInfo info)
    {
        ((IDamageable)this).TakeDamage(info.Amount);
    }

    void Collapse()
    {
        Debug.Log("Atomic Structure Collapsed: Game Over");
        OnCollapsed?.Invoke();
    }
}