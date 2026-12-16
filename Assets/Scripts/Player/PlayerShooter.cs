using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fires horizontal energy beam projectiles in the player's facing direction on a cooldown.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerShooter : MonoBehaviour
{
    [Header("Energy Beam Settings")]
    [SerializeField]
    GameObject projectilePrefab;

    [SerializeField]
    GameObject muzzleFlashPrefab;

    [SerializeField]
    Transform firePoint;

    [SerializeField]
    Vector2 muzzleOffset = new Vector2(0.70f, 0.79f);

    [SerializeField]
    float projectileSpawnForwardOffset = 0.14f;

    [SerializeField]
    float projectileSpeed = 16f;

    [SerializeField]
    float fireCooldown = 0.25f;

    [SerializeField]
    bool allowHoldToFire = true;

    PlayerController _playerController;
    float _nextFireTime;
    bool _isFireHeld;

    public event Action OnFired;

    void Awake()
    {
        _playerController = GetComponent<PlayerController>();
    }

    void Update()
    {
        if (allowHoldToFire && _isFireHeld && Time.time >= _nextFireTime)
            Fire();
    }

    public void OnAttack(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            _isFireHeld = true;
            if (Time.time >= _nextFireTime)
                Fire();
        }
        else if (context.canceled)
        {
            _isFireHeld = false;
        }
    }

    void Fire()
    {
        if (projectilePrefab == null)
            return;

        _nextFireTime = Time.time + fireCooldown;

        float dirX = _playerController != null ? _playerController.FacingDirection : 1f;
        if (Mathf.Abs(dirX) < 0.01f)
            dirX = 1f;
        dirX = Mathf.Sign(dirX);

        Vector3 localMuzzle = GetMuzzleLocalPosition(dirX);
        Vector3 muzzlePos = transform.TransformPoint(localMuzzle);
        Vector3 spawnPos = GetSafeProjectileSpawnPosition(dirX, localMuzzle, muzzlePos);

        SpawnMuzzleFlash(dirX, localMuzzle, muzzlePos);

        GameObject spawned = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);

        PlayerProjectile beam = spawned.GetComponent<PlayerProjectile>();
        if (beam != null)
        {
            beam.Launch(new Vector2(dirX, 0f), projectileSpeed);
        }
        else
        {
            Rigidbody2D rb = spawned.GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.linearVelocity = new Vector2(dirX * projectileSpeed, 0f);
        }

        OnFired?.Invoke();
    }

    void SpawnMuzzleFlash(float dirX, Vector3 localMuzzle, Vector3 muzzlePos)
    {
        if (muzzleFlashPrefab == null)
            return;

        GameObject flashObj = Instantiate(muzzleFlashPrefab, muzzlePos, Quaternion.identity);
        PlayerMuzzleFlash flash = flashObj.GetComponent<PlayerMuzzleFlash>();
        if (flash != null)
            flash.Play(dirX, transform, localMuzzle);
        else
            Destroy(flashObj, 0.25f);
    }

    Vector3 GetMuzzleLocalPosition(float dirX)
    {
        if (firePoint != null)
        {
            Vector3 local = firePoint.localPosition;
            return new Vector3(Mathf.Abs(local.x) * dirX, local.y, local.z);
        }

        return new Vector3(Mathf.Abs(muzzleOffset.x) * dirX, muzzleOffset.y, 0f);
    }

    Vector3 GetMuzzleWorldPosition(float dirX)
    {
        return transform.TransformPoint(GetMuzzleLocalPosition(dirX));
    }

    Vector3 GetSafeProjectileSpawnPosition(float dirX, Vector3 localMuzzle, Vector3 muzzlePos)
    {
        Vector3 desiredPos = muzzlePos + new Vector3(dirX * projectileSpawnForwardOffset, 0f, 0f);

        if (_playerController != null && _playerController.groundLayer.value != 0)
        {
            Vector3 torsoOrigin = transform.TransformPoint(new Vector3(0f, localMuzzle.y, localMuzzle.z));
            float dist = Mathf.Abs(desiredPos.x - torsoOrigin.x);
            if (dist > 0.01f)
            {
                RaycastHit2D hit = Physics2D.Raycast(
                    torsoOrigin,
                    new Vector2(dirX, 0f),
                    dist,
                    _playerController.groundLayer);

                if (hit.collider != null)
                    return new Vector3(hit.point.x - dirX * 0.05f, muzzlePos.y, muzzlePos.z);
            }
        }

        return desiredPos;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        float dirX = Application.isPlaying && _playerController != null ? _playerController.FacingDirection : 1f;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(GetMuzzleWorldPosition(dirX), 0.08f);
    }
#endif
}
