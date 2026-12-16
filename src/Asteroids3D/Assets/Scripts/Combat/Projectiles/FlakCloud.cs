using System;
using System.Collections.Generic;
using Balance;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Registry;
using Substrate;
using UnityEngine;
using Utils;

namespace Combat.Projectiles
{
    public sealed class FlakCloud : MonoBehaviour, IReleasable
    {
        [Tooltip("Cloud radius in metres; increasing it closes gaps in the wall and catches more crossing targets.")]
        [Stat, SerializeField, Min(0.1f)] private float radius = 1.25f;
        [Tooltip("Seconds of accumulated exposure before a missile is destroyed. Increase to make the screen weaker.")]
        [Stat, SerializeField, Min(0.02f)] private float missileExposure = 0.06f;
        [Tooltip("Fraction of the pellet's damage dealt at once to every enemy ship inside the cloud when it opens. 0 leaves only the lingering burn; 1 dumps the whole pellet as the pop. Around 0.65 so a curtain that lands on a ship hits immediately.")]
        [Stat, SerializeField, Range(0f, 1f)] private float burstDamageFraction = 0.65f;
        [Tooltip("Multiplier on lingering damage per second: pellet damage times this, divided by the cloud lifetime. 1 spreads the pellet across the cloud's life; higher shreds a ship that stays inside.")]
        [Stat, SerializeField, Min(0f)] private float dpsMultiplier = 2.2f;
        [Tooltip("Thrust scale applied to an enemy ship inside the cloud. 0 cuts its engines; 1 leaves thrust alone. Lower makes a crossing ship harder to fly.")]
        [Stat, SerializeField, Range(0f, 1f)] private float slowThrustScale = 0.35f;
        [Tooltip("Seconds the thrust slow keeps holding after a ship touches the cloud. Longer punishes a brief graze; shorter lets it accelerate again as soon as it leaves.")]
        [Stat, SerializeField, Min(0.01f)] private float slowHoldSeconds = 0.45f;
        [Tooltip("Per-second damping on an enemy ship's velocity while it is inside the cloud. 0 leaves speed untouched; higher bleeds a crossing ship's momentum. About 3 removes most of that speed over one second.")]
        [Stat, SerializeField, Min(0f)] private float linearDrag = 3.2f;

        private readonly HashSet<IDamageable> seen = new();
        private Collider[] buffer = new Collider[64];
        private readonly Dictionary<Missile, float> exposure = new();
        private Ship attacker;
        private IShooter shooter;
        private int team;
        private ShipId attackerId;
        private float damagePerSecond;
        private float duration;
        private float elapsed;
        private float radiusScale = 1f;

        public float Radius => radius;
        public float RadiusScale => radiusScale;
        public float EffectiveRadius => radius * radiusScale;
        public float Remaining => Mathf.Clamp01(1f - elapsed / duration);
        public event Action Released;

        public void Begin(IShooter source, float seconds, float pelletDamage, float radiusScale = 1f)
        {
            this.radiusScale = radiusScale;
            shooter = source;
            attacker = source as Ship;
            team = attacker ? attacker.teamNumber : int.MinValue;
            var sourceComponent = source as Component;
            attackerId = sourceComponent ? source.Id : ShipId.Invalid;
            duration = seconds;
            damagePerSecond = pelletDamage * dpsMultiplier / seconds;
            elapsed = 0f;
            OpeningBurst(pelletDamage * burstDamageFraction);
        }

        private void FixedUpdate()
        {
            var dt = Mathf.Min(Time.fixedDeltaTime, duration - elapsed);
            elapsed += dt;
            seen.Clear();
            var count = Overlap(EffectiveRadius, LayerIds.Mask(LayerIds.Ship, LayerIds.Missile));
            for (var i = 0; i < count; i++)
            {
                if (!DamageableColliders.TryGet(buffer[i], out var hit) || !seen.Add(hit)) continue;
                if (buffer[i].gameObject.layer == LayerIds.Ship)
                {
                    HitTarget(hit, buffer[i], damagePerSecond * dt, true, dt);
                    continue;
                }

                var missile = hit as Missile;
                if (!missile || !missile.gameObject.activeSelf || missile.Dead || missile.Shooter == shooter) continue;
                var ally = missile.Shooter as Ship;
                if (ally && ally.teamNumber == team) continue;
                exposure.TryGetValue(missile, out var time);
                time += dt;
                exposure[missile] = time;
                if (time < missileExposure) continue;
                exposure.Remove(missile);
                missile.TakeDamage(Hit(damagePerSecond * dt, buffer[i]));
            }
            if (elapsed >= duration) ReturnToPoolImmediate();
        }

        public void ReturnToPoolImmediate()
        {
            if (!gameObject.activeSelf) return;
            Released?.Invoke();
            shooter = null;
            attacker = null;
            radiusScale = 1f;
            exposure.Clear();
            seen.Clear();
            SimplePool<FlakCloud>.Release(this);
        }

        private void OpeningBurst(float pop)
        {
            if (pop <= 0f) return;
            seen.Clear();
            var count = Overlap(EffectiveRadius, LayerIds.Mask(LayerIds.Ship));
            for (var i = 0; i < count; i++)
            {
                if (!DamageableColliders.TryGet(buffer[i], out var hit) || !seen.Add(hit)) continue;
                HitTarget(hit, buffer[i], pop, false, 0f);
            }
        }

        private void HitTarget(IDamageable target, Collider collider, float amount, bool damp, float dt)
        {
            if (target is not DamageController hull)
            {
                target.TakeDamage(Hit(amount, collider));
                return;
            }
            var ship = hull.Ship;
            if (!ship || ship == attacker || (attacker && ship.teamNumber == team)) return;
            var info = Hit(amount, collider);
            hull.TakeDamage(info);
            if (!ship || hull.BlocksHitEffect(in info)) return;
            ship.Status.ApplyThrustDrag(slowThrustScale, slowHoldSeconds);
            if (!damp) return;
            var body = ship.Rigidbody;
            if (!body) return;
            var velocity = body.linearVelocity;
            body.linearVelocity = velocity * Mathf.Exp(-linearDrag * dt);
        }

        private DamageInfo Hit(float amount, Collider collider) =>
            new(amount, DamageKind.Laser, attackerId, 0f, Vector3.zero,
                collider.ClosestPoint(transform.position), attacker: attacker ? attacker : null);

        private int Overlap(float reach, int mask)
        {
            var count = Physics.OverlapSphereNonAlloc(transform.position, reach, buffer, mask, QueryTriggerInteraction.Collide);
            while (count == buffer.Length)
            {
                Array.Resize(ref buffer, buffer.Length * 2);
                count = Physics.OverlapSphereNonAlloc(transform.position, reach, buffer, mask, QueryTriggerInteraction.Collide);
            }
            return count;
        }
    }
}
