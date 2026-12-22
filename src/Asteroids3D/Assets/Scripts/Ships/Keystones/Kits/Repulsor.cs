using System.Collections.Generic;
using Asteroids;
using Balance;
using Damage;
using Movement;
using Ships.Damage;
using Substrate;
using UnityEngine;
using Utils;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// Apsis prototype: a press opens a short field that pushes enemy ships and every asteroid
    /// away from the hull. Heavy bodies move less. Shots are untouched, and the ship can fire.
    /// Player use only.
    /// </summary>
    public sealed class Repulsor : Keystone
    {
        [Tooltip("Seconds the push field stays on after the press. Longer windows shove farther; 0.8 to 1.6 is the prototype band.")]
        [Stat, SerializeField, Min(0.01f)] private float window = 1.2f;

        [Tooltip("Push reach in world units from the ship's centre of mass. Larger radii catch more distant ships and rocks; force falls to zero at this rim.")]
        [Stat, SerializeField, Min(0.01f)] private float radius = 13f;

        [Tooltip("Peak push in newtons at the hull, falling linearly to zero at the radius. Raise to shove light bodies harder.")]
        [Stat, SerializeField, Min(0f)] private float force = 60000f;

        [Tooltip("Outward speed in units per second, relative to the ship, at which a body stops being pushed. Lower values cap the kick on light rocks.")]
        [Stat, SerializeField, Min(0f)] private float maxOutwardSpeed = 18f;

        private readonly HashSet<Rigidbody> pushed = new();

        public override string DisplayName => "Repulsor";
        public float Radius => radius;
        public override bool Active => SinceActivation < window && Activations > 0;
        public float WindowLeft => Active ? Mathf.Clamp01(1f - SinceActivation / window) : 0f;

        protected override KeystoneEffect Activate(in Kinematics kinematics, Vector2? target) => default;

        protected override KeystoneEffect Sustain(in Kinematics kinematics, float dt, float baseMaxSpeed)
        {
            if (!Active) return default;
            Push();
            return default;
        }

        private void Push()
        {
            var center = GamePlane.WorldPointOnPlane(Body.worldCenterOfMass);
            var buffer = PhysicsBuffers.GetColliderBuffer(64);
            var mask = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid);
            var hits = Physics.OverlapSphereNonAlloc(center, radius, buffer, mask, QueryTriggerInteraction.Ignore);
            while (hits == buffer.Length)
            {
                buffer = PhysicsBuffers.GetColliderBuffer(buffer.Length * 2);
                hits = Physics.OverlapSphereNonAlloc(center, radius, buffer, mask, QueryTriggerInteraction.Ignore);
            }

            pushed.Clear();
            var any = false;
            for (var i = 0; i < hits; i++)
            {
                var collider = buffer[i];
                var body = collider.attachedRigidbody;
                if (!body || body == Body || body.isKinematic || !pushed.Add(body)) continue;
                if (!TryTarget(collider, out var hull)) continue;
                if (hull && BlocksPush(hull, collider, center)) continue;
                if (Shove(collider, body, center)) any = true;
            }
            if (any) CreditActivation();
        }

        private bool TryTarget(Collider collider, out DamageController hull)
        {
            hull = null;
            if (TryEnemy(collider, out var enemy))
            {
                hull = enemy.Damage;
                return true;
            }
            return collider.GetComponentInParent<AsteroidController>();
        }

        private bool BlocksPush(DamageController hull, Collider collider, Vector3 center)
        {
            var point = NearestPoint(collider, center);
            var hit = new DamageInfo(0f, DamageKind.ConcussionWave, Host.Ship ? Host.Ship.Id : default,
                0f, Vector3.zero, point, attacker: Host.Ship);
            return hull.BlocksHitEffect(in hit);
        }

        private bool Shove(Collider collider, Rigidbody body, Vector3 center)
        {
            var bodyCenter = GamePlane.WorldPointOnPlane(body.worldCenterOfMass);
            var offset = bodyCenter - center;
            var distance = offset.magnitude;
            if (distance >= radius) return false;
            var outward = distance > 1e-4f ? offset / distance : Vector3.up;
            var relative = GamePlane.WorldDirToPlane(body.linearVelocity - Body.linearVelocity);
            if (Vector2.Dot(relative, GamePlane.WorldDirToPlane(outward)) > maxOutwardSpeed) return false;
            var falloff = 1f - distance / radius;
            var point = NearestPoint(collider, center);
            body.AddForceAtPosition(outward * (force * falloff), point, ForceMode.Force);
            return true;
        }

        private static Vector3 NearestPoint(Collider collider, Vector3 origin)
        {
            var mesh = collider as MeshCollider;
            var point = mesh && !mesh.convex ? collider.bounds.ClosestPoint(origin) : collider.ClosestPoint(origin);
            return GamePlane.WorldPointOnPlane(point);
        }
    }
}
