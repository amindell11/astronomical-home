using Ships.Damage;
using Ships.Registry;
using Substrate;
using UnityEngine;

namespace Damage
{
    public readonly struct CollisionDamageLaw
    {
        public readonly float GraceDeltaV;
        public readonly float DamagePerDeltaV;
        public readonly float Lethality;
        public readonly float PlayerHitCap;

        public CollisionDamageLaw(float graceDeltaV, float damagePerDeltaV, float lethality,
            float playerHitCap = float.PositiveInfinity)
        {
            GraceDeltaV = graceDeltaV;
            DamagePerDeltaV = damagePerDeltaV;
            Lethality = lethality;
            PlayerHitCap = playerHitCap;
        }

        public float Damage(float deltaV) =>
            Mathf.Max(0f, deltaV - GraceDeltaV) * DamagePerDeltaV * Lethality;

        public float DamageTo(IDamageable struck, float deltaV, float multiplier = 1f)
        {
            var controller = struck as DamageController;
            var slamScale = controller && controller.Ship ? controller.Ship.Status.SlamDamageScale : 1f;
            var damage = Damage(deltaV) * multiplier * slamScale;
            return struck.gameObject.CompareTag(TagNames.Player) ? Mathf.Min(damage, PlayerHitCap) : damage;
        }

        internal static DamageInfo Hit(IDamageable struck, float damage, DamageKind kind, float mass,
            Vector3 velocity, Vector3 point)
        {
            var controller = struck as DamageController;
            var victim = controller ? controller.Ship : null;
            var attacker = victim ? victim.Status.SlamAttacker : null;
            return attacker && attacker != victim
                ? new DamageInfo(damage, DamageKind.HarpoonSlam, attacker.Id, mass, velocity, point, attacker: attacker)
                : new DamageInfo(damage, kind, ShipId.Invalid, mass, velocity, point);
        }

        internal static bool TryShipContact(Collision collision, out IDamageable struck, out float deltaV)
        {
            struck = null;
            deltaV = 0f;
            if (collision.gameObject.layer != LayerIds.Ship || !collision.rigidbody) return false;
            if (!DamageableColliders.TryGet(collision.collider, out struck)) return false;
            // Solver impulse measures the knock the ship actually receives, including glancing contacts.
            deltaV = collision.impulse.magnitude / collision.rigidbody.mass;
            return true;
        }
    }
}
