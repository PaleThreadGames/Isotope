using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Isotope.World.Zone1
{
    /// <summary>
    /// PlatformEffector2D-compatible one-way catwalk helper.
    /// Allows jumping up through from below and dropping down with Down+Jump or crouch input.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    [RequireComponent(typeof(PlatformEffector2D))]
    public class OneWayCatwalk : MonoBehaviour
    {
        [Header("One-Way Settings")]
        [SerializeField] private float surfaceArc = 160f;
        [SerializeField] private float dropThroughDuration = 0.25f;

        private static readonly HashSet<OneWayCatwalk> ActiveCatwalks = new HashSet<OneWayCatwalk>();

        private BoxCollider2D _platformCollider;
        private PlatformEffector2D _effector;
        private Collider2D _standingPlayerCollider;
        private bool _isDroppingThrough;

        public static bool IsColliderStandingOnAny(Collider2D playerCollider)
        {
            if (playerCollider == null) return false;

            GameObject playerObj = playerCollider.gameObject;
            foreach (OneWayCatwalk catwalk in ActiveCatwalks)
            {
                if (catwalk != null && !catwalk._isDroppingThrough &&
                    catwalk._standingPlayerCollider != null &&
                    catwalk._standingPlayerCollider.gameObject == playerObj)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnEnable()
        {
            ActiveCatwalks.Add(this);
        }

        private void OnDisable()
        {
            ActiveCatwalks.Remove(this);
            _standingPlayerCollider = null;
        }

        private void Awake()
        {
            _platformCollider = GetComponent<BoxCollider2D>();
            _effector = GetComponent<PlatformEffector2D>();
            ConfigureEffector();
        }

        private void Reset()
        {
            _platformCollider = GetComponent<BoxCollider2D>();
            _effector = GetComponent<PlatformEffector2D>();
            ConfigureEffector();
        }

        private void ConfigureEffector()
        {
            if (_platformCollider != null)
            {
                _platformCollider.usedByEffector = true;
            }

            if (_effector != null)
            {
                _effector.useOneWay = true;
                _effector.useOneWayGrouping = true;
                _effector.surfaceArc = surfaceArc;
                _effector.useColliderMask = true;
            }
        }

        private void Update()
        {
            if (_isDroppingThrough || _standingPlayerCollider == null) return;

            if (IsDropInputPressed())
            {
                StartCoroutine(DropThroughRoutine(_standingPlayerCollider));
            }
        }

        private static bool IsDropInputPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                bool holdingDown = kb.sKey.isPressed || kb.downArrowKey.isPressed;
                bool jumpPressed = kb.spaceKey.wasPressedThisFrame;
                bool crouchPressed = kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame;

                if ((holdingDown && jumpPressed) || crouchPressed)
                {
                    return true;
                }
            }

            Gamepad gp = Gamepad.current;
            if (gp != null)
            {
                bool holdingDown = gp.dpad.down.isPressed || gp.leftStick.ReadValue().y < -0.5f;
                bool jumpPressed = gp.buttonSouth.wasPressedThisFrame;

                if (holdingDown && jumpPressed)
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerator DropThroughRoutine(Collider2D playerCollider)
        {
            _isDroppingThrough = true;

            Collider2D[] playerColliders = playerCollider.attachedRigidbody != null
                ? playerCollider.attachedRigidbody.GetComponentsInChildren<Collider2D>()
                : playerCollider.GetComponents<Collider2D>();

            for (int i = 0; i < playerColliders.Length; i++)
            {
                if (playerColliders[i] != null && !playerColliders[i].isTrigger)
                {
                    Physics2D.IgnoreCollision(_platformCollider, playerColliders[i], true);
                }
            }

            yield return new WaitForSeconds(dropThroughDuration);

            if (_platformCollider != null)
            {
                for (int i = 0; i < playerColliders.Length; i++)
                {
                    if (playerColliders[i] != null && !playerColliders[i].isTrigger)
                    {
                        Physics2D.IgnoreCollision(_platformCollider, playerColliders[i], false);
                    }
                }
            }

            _isDroppingThrough = false;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.collider.CompareTag("Player"))
            {
                _standingPlayerCollider = collision.collider;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (_standingPlayerCollider == null && collision.collider.CompareTag("Player"))
            {
                _standingPlayerCollider = collision.collider;
            }
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (collision.collider == _standingPlayerCollider)
            {
                _standingPlayerCollider = null;
            }
        }
    }
}
