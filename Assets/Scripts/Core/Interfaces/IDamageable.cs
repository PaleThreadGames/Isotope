using UnityEngine;

/// <summary>
/// Contextual payload for hits that carry impact point, direction, and knockback.
/// </summary>
public struct DamageInfo
{
    public float Amount;
    public Vector2 HitPoint;
    public Vector2 HitDirection;
    public float KnockbackSpeed;
    public float KnockbackDuration;

    public DamageInfo(
        float amount,
        Vector2 hitPoint,
        Vector2 hitDirection,
        float knockbackSpeed = 0f,
        float knockbackDuration = 0.14f)
    {
        Amount = amount;
        HitPoint = hitPoint;
        HitDirection = hitDirection;
        KnockbackSpeed = knockbackSpeed;
        KnockbackDuration = knockbackDuration;
    }
}

/// <summary>
/// Shared damage contract for players, enemies, and destructibles.
/// </summary>
public interface IDamageable
{
    void TakeDamage(float amount);

    void TakeDamage(DamageInfo info) => TakeDamage(info.Amount);
}
