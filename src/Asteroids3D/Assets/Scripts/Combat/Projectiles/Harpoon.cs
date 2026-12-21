using System;
using Asteroids;
using Balance;
using Combat.Tethers;
using Damage;
using Ships.Damage;
using Ships.Keystones.Kits;
using Substrate;
using UnityEngine;

namespace Combat.Projectiles
{
    public class Harpoon : Projectile<Harpoon>
    {
        [Header("Harpoon")]
        [Tooltip("Launch speed in units per second added to shooter forward motion along the shot. Range 30-100; higher values shorten travel time and make moving ships easier to hook.")]
        [Stat, SerializeField, Min(0.01f)] private float launchSpeed = 60f;

        public float LaunchSpeed => launchSpeed;

        private int hookableLayers;

        public event Action<HookTarget, Vector3> Hooked;

        protected override DamageKind Kind => throw new InvalidOperationException("A harpoon deals no damage, so it has no damage kind.");

        protected override void Awake()
        {
            base.Awake();
            hookableLayers = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid);
        }

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {
            var inheritAlong = Vector3.Project(Shooter.Velocity, direction);
            rb.linearVelocity = direction * launchSpeed + inheritAlong;
            base.Launch(direction, targetPoint);
        }

        protected override void OnHit(IDamageable other, Collider collider)
        {
            if ((hookableLayers & (1 << collider.gameObject.layer)) == 0 || !collider.attachedRigidbody) return;
            var decoy = other as CloakDecoy;
            if (decoy)
            {
                decoy.Shatter(AttackerShip);
                Dispose();
                return;
            }
            var damageController = other as DamageController;
            if (damageController && damageController.TryBlockEffect())
            {
                Dispose();
                return;
            }
            var ship = damageController ? damageController.Ship : null;
            var asteroid = other as AsteroidDamage;
            var radius = asteroid ? 0f : Mathf.Max(collider.bounds.extents.x, collider.bounds.extents.y);
            Hooked?.Invoke(new HookTarget(collider.attachedRigidbody, asteroid, ship, radius),
                GamePlane.WorldPointOnPlane(transform.position));
            Dispose();
        }
    }
}
