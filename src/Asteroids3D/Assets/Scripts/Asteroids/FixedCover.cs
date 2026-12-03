using System;
using Damage;
using Ships.Registry;
using Substrate;
using UnityEngine;

namespace Asteroids
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FixedCover : MonoBehaviour, IDamageable
    {
        private CollisionDamageLaw? law;
        private Collider[] solidColliders;

        internal Collider[] SolidColliders => solidColliders;

        private void Awake()
        {
            var body = GetComponent<Rigidbody>();
            if (!body.isKinematic)
                throw new InvalidOperationException($"{name}: fixed cover requires a kinematic Rigidbody.");
            solidColliders = GetComponentsInChildren<Collider>(true);
            foreach (var collider in solidColliders)
                if (collider.isTrigger || collider.gameObject.layer != LayerIds.Asteroid || collider.attachedRigidbody != body)
                    throw new InvalidOperationException($"{collider.name}: fixed cover needs solid asteroid-layer colliders on its compound body.");
            DamageableColliders.Register(this, solidColliders);
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        internal void Initialize(CollisionDamageLaw collisionLaw) => law = collisionLaw;

        public float TakeDamage(in DamageInfo hit) => 0f;

        private void OnCollisionEnter(Collision collision)
        {
            if (!CollisionDamageLaw.TryShipContact(collision, out var struck, out var deltaV)) return;
            var collisionLaw = law ?? throw new InvalidOperationException($"{name}: fixed cover has no collision law.");
            var damage = collisionLaw.DamageTo(struck, deltaV);
            if (damage <= 0f) return;
            struck.TakeDamage(new DamageInfo(damage, DamageKind.FixedCoverCollision, ShipId.Invalid,
                0f, Vector3.zero, collision.GetContact(0).point));
        }
    }
}
