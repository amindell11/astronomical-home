using Damage;
using Substrate;
using UnityEngine;

namespace Asteroids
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

        /// <summary>The knock's damage times <paramref name="scale"/>, capped at <see cref="PlayerHitCap"/> on the player's hull.</summary>
        public float DamageTo(IDamageable struck, float deltaV, float scale = 1f)
        {
            var damage = Damage(deltaV) * scale;
            return struck.gameObject.CompareTag(TagNames.Player) ? Mathf.Min(damage, PlayerHitCap) : damage;
        }

        /// <summary>
        /// Reads a rock's collision with a ship: the struck hull and the delta-v the ship felt (solver impulse over
        /// ship mass, so damage tracks the knock the pilot experienced whatever the contact geometry). False for
        /// anything that is not a ship's damageable hull.
        /// </summary>
        public static bool TryShipKnock(Collision collision, out IDamageable struck, out float deltaV)
        {
            struck = null;
            deltaV = 0f;
            if (collision.gameObject.layer != LayerIds.Ship) return false;
            var shipBody = collision.rigidbody;
            if (!shipBody) return false;
            deltaV = collision.impulse.magnitude / shipBody.mass;
            return DamageableColliders.TryGet(collision.collider, out struck);
        }
    }
}
