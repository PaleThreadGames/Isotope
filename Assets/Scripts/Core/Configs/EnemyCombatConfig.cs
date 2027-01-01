using UnityEngine;

[CreateAssetMenu(fileName = "EnemyCombatConfig", menuName = "Isotope/Enemy/Combat Config")]
public class EnemyCombatConfig : ScriptableObject
{
    public float maxHealth = 3f;
    public float knockbackForceToPlayer = 18f;

    [Range(0f, 1f)]
    [Tooltip("0 = full knockback from player attacks, 1 = immune to knockback.")]
    public float knockbackResistance = 0f;

    [Tooltip("Duration in seconds of the hit flash when damaged.")]
    public float hitFlashDuration = 0.1f;
}
