using FMODUnity;
using Ships.Presentation;
using UnityEngine;

namespace Ships.Audio
{
    /// <summary>
    /// Plays energy-scaled collision one-shots when the ship hits an asteroid; ship-on-ship bumps stay
    /// silent. Uses square-root energy mapping so light taps through heavy slams spread evenly
    /// across FMOD's <c>CollisionEnergy</c> parameter sheet.
    /// </summary>
    public sealed class ShipCollisionAudio : MonoBehaviour, IShipVisual
    {
        private const string CollisionEnergyParameter = "CollisionEnergy";

        [Tooltip("3D FMOD one-shot event whose CollisionEnergy [0..1] parameter selects light-to-heavy impact clips.")]
        [SerializeField] private EventReference collisionEvent;

        [Tooltip("Minimum collision energy (joules) that plays a sound; maps to CollisionEnergy = 0. Typical grazing tap is ~1500 J. Raise to ignore light scrapes; lower to hear softer bumps.")]
        [SerializeField, Min(0f)] private float minEnergy = 1500f;

        [Tooltip("Collision energy (joules) mapped to CollisionEnergy = 1 (heaviest impact clip). High-speed ship/asteroid slam is ~200000 J. Raise if medium hits sound too heavy; lower to reach the heaviest clip sooner.")]
        [SerializeField, Min(1f)] private float maxEnergy = 200000f;

        [Tooltip("Minimum seconds between collision sounds on the same ship (0..1 s). Prevents multi-contact chatter during a single scrape; lower for rapid ricochets.")]
        [SerializeField, Min(0f)] private float cooldownSeconds = 0.08f;

        private CollisionChannel collisions;
        private Rigidbody body;
        private bool subscribed;
        private float lastPlayedAt = float.NegativeInfinity;
        private bool lastPlayedWasScrape;

        public void Bind(in ShipView view)
        {
            if (subscribed) Unsubscribe();
            collisions = view.Collisions;
            body = view.Body;
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            if (collisions != null) Subscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (subscribed || collisions == null) return;
            collisions.Occurred += HandleCollision;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || collisions == null) return;
            collisions.Occurred -= HandleCollision;
            subscribed = false;
        }

        private void HandleCollision(ShipCollision collision)
        {
            if (collisionEvent.IsNull || collision.Energy < minEnergy) return;
            if (Time.time - lastPlayedAt < cooldownSeconds && (collision.IsScrape || !lastPlayedWasScrape)) return;
            lastPlayedAt = Time.time;
            lastPlayedWasScrape = collision.IsScrape;

            var normalized = NormalizeEnergy(collision.Energy, minEnergy, maxEnergy);
            var instance = RuntimeManager.CreateInstance(collisionEvent);
            var attributes = RuntimeUtils.To3DAttributes(transform, body);
            attributes.position.x = collision.Point.x;
            attributes.position.y = collision.Point.y;
            attributes.position.z = collision.Point.z;
            instance.set3DAttributes(attributes);
            instance.setParameterByName(CollisionEnergyParameter, normalized);
            instance.start();
            instance.release();
        }

        internal static float NormalizeEnergy(float energy, float min, float max)
        {
            var lo = Mathf.Sqrt(Mathf.Max(0f, min));
            var hi = Mathf.Sqrt(Mathf.Max(min + 1f, max));
            return Mathf.InverseLerp(lo, hi, Mathf.Sqrt(Mathf.Max(0f, energy)));
        }
    }
}
