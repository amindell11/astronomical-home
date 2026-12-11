using Balance;
using System;
using System.Collections.Generic;
using Ships;
using UnityEngine;
using Utils;
using Substrate;

namespace Combat.Projectiles
{
    public sealed class IonBlast : MonoBehaviour, IBlastFront
    {
        [Header("Blast")]
        [Stat, SerializeField, Min(0.01f)] private float maxRadius = 12f;
        [Stat, SerializeField, Min(0.01f)] private float expandSpeed = 20f;

        [Header("Stall")]
        [Tooltip("Seconds the first stall on a ship lasts.")]
        [Stat, SerializeField, Min(0.01f)] private float stallSeconds = 2.5f;
        [Tooltip("Seconds after a stall during which another stall on that ship is shorter.")]
        [Stat, SerializeField, Min(0f)] private float repeatWindow = 6f;
        [Tooltip("Fraction of the stall a repeat within the window lasts.")]
        [Stat, SerializeField, Range(0f, 1f)] private float repeatScale = 0.5f;

        [Header("Ordnance")]
        [Tooltip("Seconds a dead missile, charge or mine drifts before it fizzles out.")]
        [Stat, SerializeField, Min(0.01f)] private float fizzleSeconds = 1.5f;

        private readonly HashSet<Ship> swept = new();
        private IonStallLedger ledger;
        private bool open;
        private float radius;

        public float Radius => radius;
        public float MaxRadius => maxRadius;
        public bool Pulls => false;
        public float StallSeconds => stallSeconds;
        internal float ExpandSpeed => expandSpeed;
        internal float RepeatWindow => repeatWindow;
        internal float RepeatScale => repeatScale;
        internal float FizzleSeconds => fizzleSeconds;

        public event Action Begun;
        public event Action Released;

        public void Begin(IonStallLedger ledger)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            this.ledger = ledger;
            ledger.Open();
            open = true;
            radius = 0f;
            swept.Clear();
            Begun?.Invoke();
        }

        private void FixedUpdate()
        {
            radius += expandSpeed * Time.fixedDeltaTime;
            Sweep();
            if (radius >= MaxRadius)
                ReturnToPoolImmediate();
        }

        public void ReturnToPoolImmediate()
        {
            swept.Clear();
            Released?.Invoke();
            if (open)
            {
                ledger.Close();
                open = false;
            }
            SimplePool<IonBlast>.Release(this);
        }

        private void Sweep()
        {
            var mask = 1 << LayerIds.Ship;
            // Regrow until the overlap fits, so inner hits cannot crowd out the frontier.
            var buffer = PhysicsBuffers.GetColliderBuffer(64);
            var hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, mask, QueryTriggerInteraction.Ignore);
            while (hitCount == buffer.Length)
            {
                buffer = PhysicsBuffers.GetColliderBuffer(buffer.Length * 2);
                hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, mask, QueryTriggerInteraction.Ignore);
            }

            for (var i = 0; i < hitCount; i++)
            {
                if (!IonStallLedger.TryEnemy(buffer[i], ledger.Team, out var ship)) continue;
                // The sphere meets each ship once, on the expanding front.
                if (!swept.Add(ship)) continue;
                ledger.TryStall(ship);
            }

            // Ordnance colliders are triggers, so the ship sweep's Ignore would miss them.
            mask = LayerIds.Mask(LayerIds.Projectile, LayerIds.Missile);
            buffer = PhysicsBuffers.GetColliderBuffer(64);
            hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, mask, QueryTriggerInteraction.Collide);
            while (hitCount == buffer.Length)
            {
                buffer = PhysicsBuffers.GetColliderBuffer(buffer.Length * 2);
                hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, mask, QueryTriggerInteraction.Collide);
            }

            for (var i = 0; i < hitCount; i++)
            {
                if (!IonStallLedger.TryEnemyOrdnance(buffer[i], ledger.Team, out var ordnance)) continue;
                ledger.Kill(ordnance);
            }
        }
    }
}
