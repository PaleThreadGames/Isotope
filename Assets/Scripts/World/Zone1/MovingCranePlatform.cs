using System.Collections.Generic;
using UnityEngine;

namespace Isotope.World.Zone1
{
    /// <summary>
    /// Smooth waypoint-moving foundry crane platform that carries the player cleanly
    /// in FixedUpdate without fighting PlayerController's horizontal velocity assignment.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class MovingCranePlatform : MonoBehaviour
    {
        [Header("Waypoints (World Offsets from Start Position)")]
        [SerializeField] private Vector2[] localWaypoints = new Vector2[]
        {
            Vector2.zero,
            new Vector2(8f, 0f)
        };

        [Header("Motion Settings")]
        [SerializeField] private float moveSpeed = 2.5f;
        [SerializeField] private float waitAtWaypointSeconds = 0.8f;
        [SerializeField] private bool pingPong = true;

        private Vector3 _originPosition;
        private int _currentWaypointIndex;
        private int _direction = 1;
        private float _waitTimer;

        private readonly HashSet<Rigidbody2D> _riders = new HashSet<Rigidbody2D>();

        private void Awake()
        {
            _originPosition = transform.position;
            if (localWaypoints == null || localWaypoints.Length < 2)
            {
                localWaypoints = new[] { Vector2.zero, new Vector2(6f, 0f) };
            }
            _currentWaypointIndex = 1;
        }

        /// <summary>
        /// Configures waypoints in world space relative to the platform's starting position.
        /// </summary>
        public void ConfigureWorldWaypoints(Vector2[] worldPositions, float speed, float waitSeconds)
        {
            _originPosition = transform.position;
            moveSpeed = Mathf.Max(0.1f, speed);
            waitAtWaypointSeconds = Mathf.Max(0f, waitSeconds);

            if (worldPositions != null && worldPositions.Length >= 2)
            {
                localWaypoints = new Vector2[worldPositions.Length];
                for (int i = 0; i < worldPositions.Length; i++)
                {
                    localWaypoints[i] = worldPositions[i] - (Vector2)_originPosition;
                }
            }
        }

        private void FixedUpdate()
        {
            if (localWaypoints == null || localWaypoints.Length < 2) return;

            if (_waitTimer > 0f)
            {
                _waitTimer -= Time.fixedDeltaTime;
                return;
            }

            Vector3 targetPos = _originPosition + (Vector3)localWaypoints[_currentWaypointIndex];
            Vector3 previousPos = transform.position;
            Vector3 nextPos = Vector3.MoveTowards(previousPos, targetPos, moveSpeed * Time.fixedDeltaTime);
            Vector2 delta = (Vector2)(nextPos - previousPos);

            transform.position = nextPos;
            CarryRiders(delta);

            if ((nextPos - targetPos).sqrMagnitude <= 0.0001f)
            {
                transform.position = targetPos;
                _waitTimer = waitAtWaypointSeconds;
                AdvanceWaypoint();
            }
        }

        private void CarryRiders(Vector2 delta)
        {
            if (delta.sqrMagnitude <= 0f) return;

            foreach (Rigidbody2D rider in _riders)
            {
                if (rider == null) continue;
                rider.position += delta;
            }
        }

        private void AdvanceWaypoint()
        {
            if (pingPong)
            {
                if (_currentWaypointIndex >= localWaypoints.Length - 1)
                {
                    _direction = -1;
                }
                else if (_currentWaypointIndex <= 0)
                {
                    _direction = 1;
                }
                _currentWaypointIndex += _direction;
            }
            else
            {
                _currentWaypointIndex = (_currentWaypointIndex + 1) % localWaypoints.Length;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (!collision.collider.CompareTag("Player")) return;

            Rigidbody2D riderRb = collision.rigidbody;
            if (riderRb == null) return;

            // Only carry riders standing on top of the crane platform.
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y < -0.5f)
                {
                    _riders.Add(riderRb);
                    return;
                }
            }
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (collision.rigidbody != null)
            {
                _riders.Remove(collision.rigidbody);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (localWaypoints == null || localWaypoints.Length < 2) return;

            Vector3 origin = Application.isPlaying ? _originPosition : transform.position;
            Gizmos.color = new Color(0.91f, 0.60f, 0.24f, 0.9f);

            for (int i = 0; i < localWaypoints.Length; i++)
            {
                Vector3 wp = origin + (Vector3)localWaypoints[i];
                Gizmos.DrawWireCube(wp, new Vector3(0.4f, 0.4f, 0.1f));
                if (i > 0)
                {
                    Gizmos.DrawLine(origin + (Vector3)localWaypoints[i - 1], wp);
                }
            }
        }
    }
}
