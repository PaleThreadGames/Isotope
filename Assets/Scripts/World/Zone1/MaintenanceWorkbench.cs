using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Isotope.World.Zone1
{
    /// <summary>
    /// Interactable stub for Maintenance Workbench #1 ("The Maker's Bench").
    /// Establishes a safe-zone trigger and analog schematic inspection log without an upgrade system.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class MaintenanceWorkbench : MonoBehaviour
    {
        [Header("Workbench Metadata")]
        [SerializeField] private string workbenchName = "Maintenance Workbench #1 — The Maker's Bench";
        [TextArea(2, 4)]
        [SerializeField] private string schematicInspectionNote =
            "Dr. Aris Thorne's analog schematic board: ISO-08 Paradox Core stabilized. Baseline systems nominal.";

        private BoxCollider2D _triggerCollider;
        private bool _playerInRange;

        public bool IsPlayerInRange => _playerInRange;
        public string WorkbenchName => workbenchName;

        public event Action OnWorkbenchEntered;
        public event Action OnWorkbenchExited;
        public event Action<string> OnSchematicInspected;

        private void Awake()
        {
            _triggerCollider = GetComponent<BoxCollider2D>();
            _triggerCollider.isTrigger = true;
        }

        private void Reset()
        {
            _triggerCollider = GetComponent<BoxCollider2D>();
            _triggerCollider.isTrigger = true;
        }

        private void Update()
        {
            if (!_playerInRange) return;

            if (IsInteractPressed())
            {
                InspectBench();
            }
        }

        private static bool IsInteractPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                return true;
            }

            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonNorth.wasPressedThisFrame;
        }

        private PlayerHealth _cachedPlayerHealth;

        /// <summary>
        /// Performs baseline Workbench Realignment (restores Protons & clears Decayed Shells, no upgrades)
        /// and triggers the schematic inspection log.
        /// </summary>
        public void InspectBench()
        {
            if (_cachedPlayerHealth != null)
            {
                _cachedPlayerHealth.WorkbenchRealign(_cachedPlayerHealth.ActiveCore);
            }

            Debug.Log($"[{workbenchName}] {schematicInspectionNote}", this);
            OnSchematicInspected?.Invoke(schematicInspectionNote);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;
            _playerInRange = true;
            _cachedPlayerHealth = other.GetComponentInParent<PlayerHealth>();
            Debug.Log($"[{workbenchName}] Entered safe zone. Press [E] / [Y] to realign Nucleus & inspect analog schematic board.", this);
            OnWorkbenchEntered?.Invoke();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;
            _playerInRange = false;
            _cachedPlayerHealth = null;
            OnWorkbenchExited?.Invoke();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.91f, 0.60f, 0.24f, 0.45f);
            BoxCollider2D col = GetComponent<BoxCollider2D>();
            Vector3 size = col != null ? (Vector3)col.size : new Vector3(3f, 2.5f, 0.1f);
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
