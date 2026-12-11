using System;
using System.Collections.Generic;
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
        [SerializeField, Min(0.1f)] private float radius = 0.85f;
        [Tooltip("Seconds of accumulated exposure before a missile is destroyed. Increase to make the screen weaker.")]
        [SerializeField, Min(0.02f)] private float missileExposure = 0.06f;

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
            attackerId = source?.Id ?? ShipId.Invalid;
            duration = seconds;
            damagePerSecond = pelletDamage / seconds;
            elapsed = 0f;
        }

        private void FixedUpdate()
        {
            var dt = Mathf.Min(Time.fixedDeltaTime, duration - elapsed);
            elapsed += dt;
            seen.Clear();
            var mask = LayerIds.Mask(LayerIds.Ship, LayerIds.Missile);
            var count = Physics.OverlapSphereNonAlloc(transform.position, EffectiveRadius, buffer, mask, QueryTriggerInteraction.Collide);
            while (count == buffer.Length)
            {
                Array.Resize(ref buffer, buffer.Length * 2);
                count = Physics.OverlapSphereNonAlloc(transform.position, EffectiveRadius, buffer, mask, QueryTriggerInteraction.Collide);
            }

            for (var i = 0; i < count; i++)
            {
                if (!DamageableColliders.TryGet(buffer[i], out var hit) || !seen.Add(hit)) continue;
                var info = new DamageInfo(damagePerSecond * dt, DamageKind.Laser, attackerId,
                    0f, Vector3.zero, buffer[i].ClosestPoint(transform.position), attacker: attacker ? attacker : null);
                if (hit is DamageController hull && hull.Ship && hull.Ship != attacker && hull.Ship.teamNumber != team)
                    hull.TakeDamage(info);
                else if (hit is Missile missile && missile.gameObject.activeSelf && !missile.Dead && missile.Shooter != shooter
                         && (!(missile.Shooter is Ship ally) || !ally || ally.teamNumber != team))
                {
                    exposure.TryGetValue(missile, out var time);
                    time += dt;
                    exposure[missile] = time;
                    if (time < missileExposure) continue;
                    exposure.Remove(missile);
                    missile.TakeDamage(info);
                }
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
    }
}
