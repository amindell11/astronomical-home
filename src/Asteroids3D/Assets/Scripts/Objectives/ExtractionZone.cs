using Utils;
using UnityEngine;

namespace Objectives
{
    public interface IExtractionZone
    {
        bool IsPlayerInZone { get; }
    }

    /// <summary>
    /// A trigger zone that reports the player inside only while armed; the extraction zone and the lull beacon
    /// both use it. Occupancy is a per-rigidbody level, so player identity and the blocker can arrive while
    /// the player is already parked inside. <see cref="IsPlayerPresent"/> reads that occupancy alone, armed
    /// or not and blocked or not, for a station that answers a fly-in while dark.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ExtractionZone : MonoBehaviour, IExtractionZone
    {
        [Tooltip("Distance in world units within which the hostile blocks an armed zone.")]
        [SerializeField] private float blockDistance = 20f;
        [Tooltip("Jump direction in degrees counterclockwise from game-plane up. Fixed jump gates use their own up axis.")]
        [SerializeField] private float departureHeading = 70f;

        public virtual float DepartureHeading => departureHeading;

        [Tooltip("Optional hostile whose proximity blocks extraction while the zone is armed (observation-only binding).")]
        [SerializeField] private Transform blocker;

        private readonly RigidbodyOccupancy occupancy = new();
        private Rigidbody playerBody;
        private bool armed;
        private Collider trigger;

        internal Bounds TriggerBounds => trigger.bounds;

        private void Awake() => trigger = GetComponent<Collider>();

        public bool Armed => armed;

        // Unarmed reads as not-in-zone: broken challenge wiring must never complete extraction silently.
        public bool IsPlayerInZone
        {
            get
            {
                if (!armed || !occupancy.Contains(playerBody)) return false;
                return !blocker ||
                       (blocker.position - playerBody.position).sqrMagnitude > blockDistance * blockDistance;
            }
        }

        public bool IsPlayerPresent => occupancy.Contains(playerBody);

        public void BindPlayer(Rigidbody playerBody) => this.playerBody = playerBody;

        public void Arm() => SetArmed(true);

        public void Disarm() => SetArmed(false);

        protected virtual void SetArmed(bool value) => armed = value;

#if UNITY_EDITOR
        internal void Bind(Transform blocker) => this.blocker = blocker;
#endif

        private void OnTriggerEnter(Collider other) => occupancy.Enter(other);

        private void OnTriggerExit(Collider other) => occupancy.Exit(other);

        private void OnDisable() => occupancy.Clear();
    }
}
