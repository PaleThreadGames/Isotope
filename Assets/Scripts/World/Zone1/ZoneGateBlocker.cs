using UnityEngine;

namespace Isotope.World.Zone1
{
    /// <summary>
    /// Gate descriptor and physical blocker for Zone 1's Four-Way Junction exits.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class ZoneGateBlocker : MonoBehaviour
    {
        public enum GateType
        {
            Open = 0,
            AlphaBlastDoor = 1,
            AlphaAndGammaSeal = 2
        }

        [Header("Gate Configuration")]
        [SerializeField] private string gateName = "West Quarantine Hatch";
        [SerializeField] private GateType gateType = GateType.Open;
        [SerializeField] private string destinationZone = "Zone 2: The Lead-Lined Crypts";
        [SerializeField] private string targetEntranceID = "";

        private BoxCollider2D _gateCollider;

        public string GateName => gateName;
        public GateType CurrentGateType => gateType;
        public string DestinationZone => destinationZone;
        public string TargetEntranceID => targetEntranceID;
        public bool IsLocked => gateType != GateType.Open;

        private void Awake()
        {
            ApplyGateState();
        }

        private void OnValidate()
        {
            ApplyGateState();
        }

        /// <summary>
        /// Configures the gate metadata and updates its collider state.
        /// </summary>
        public void Configure(string nameLabel, GateType type, string destination, string entranceId = "")
        {
            gateName = nameLabel;
            gateType = type;
            destinationZone = destination;
            targetEntranceID = entranceId;
            ApplyGateState();
        }

        private void ApplyGateState()
        {
            if (_gateCollider == null)
            {
                _gateCollider = GetComponent<BoxCollider2D>();
            }

            if (_gateCollider != null)
            {
                // Locked gates use a solid collider; open gates act as a pass-through trigger.
                _gateCollider.isTrigger = gateType == GateType.Open;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (gateType != GateType.Open || !other.CompareTag("Player")) return;
            Debug.Log($"[ZoneGateBlocker] '{gateName}' is OPEN -> {destinationZone}", this);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (gateType == GateType.Open || !collision.collider.CompareTag("Player")) return;

            string requirement = gateType == GateType.AlphaBlastDoor
                ? "Requires Alpha-Emitter Core"
                : "Requires Alpha-Emitter Core + Gamma-Scythe Core";

            Debug.Log($"[ZoneGateBlocker] '{gateName}' LOCKED ({requirement}) -> {destinationZone}", this);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = gateType switch
            {
                GateType.Open => new Color(0.2f, 0.9f, 0.4f, 0.7f),
                GateType.AlphaBlastDoor => new Color(0.95f, 0.6f, 0.15f, 0.8f),
                GateType.AlphaAndGammaSeal => new Color(0.95f, 0.2f, 0.45f, 0.8f),
                _ => Color.white
            };

            BoxCollider2D col = GetComponent<BoxCollider2D>();
            Vector3 size = col != null ? (Vector3)col.size : new Vector3(1f, 3f, 0.1f);
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
