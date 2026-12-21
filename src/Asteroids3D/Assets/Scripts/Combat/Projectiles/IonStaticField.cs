using Balance;
using System;
using Ships.Status;
using UnityEngine;
using Utils;

namespace Combat.Projectiles
{
    public sealed class IonStaticField : MonoBehaviour, IBlastFront
    {
        [Header("Field")]
        [Stat, SerializeField, Min(0.01f)] private float radius = 8f;
        [Stat, SerializeField, Min(0.01f)] private float seconds = 3f;

        [Header("Stealth")]
        [Tooltip("How long an enemy stays exposed after leaving the field.")]
        [Stat, SerializeField, Min(0.01f)] private float exposeSeconds = 0.25f;

        private IonStallLedger ledger;
        private float elapsed;

        public float Radius => radius;
        public float MaxRadius => radius;
        public bool Pulls => false;
        internal float Seconds => seconds;

        public event Action Begun;
        public event Action Released;

        public void Begin(IonStallLedger ledger)
        {
            this.ledger = ledger;
            ledger.Open();
            elapsed = 0f;
            Begun?.Invoke();
        }

        private void FixedUpdate()
        {
            elapsed += Time.fixedDeltaTime;
            Sweep();
            if (elapsed >= seconds)
                ReturnToPoolImmediate();
        }

        public void ReturnToPoolImmediate()
        {
            Released?.Invoke();
            ledger.Close();
            SimplePool<IonStaticField>.Release(this);
        }

        private void Sweep()
        {
            var hits = IonStallLedger.OverlapShips(transform.position, radius, out var count);
            for (var i = 0; i < count; i++)
            {
                if (!IonStallLedger.TryEnemy(hits[i], ledger.Team, out var ship)) continue;
                if (ship.Damage && ship.Damage.TryBlockEffect()) continue;
                ship.Status.Apply(StatusEffect.Exposed, exposeSeconds);
                ledger.TryStall(ship);
            }

            ledger.KillOrdnance(transform.position, radius);
        }
    }
}
