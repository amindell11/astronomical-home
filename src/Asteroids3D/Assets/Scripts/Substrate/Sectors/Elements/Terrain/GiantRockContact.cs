using Asteroids;
using Asteroids.Fields;
using Damage;
using UnityEngine;

namespace Substrate.Sectors.Elements.Terrain
{
    public sealed class GiantRockContact : MonoBehaviour
    {
        private UpdatingAsteroidField field;

        public void Initialize(UpdatingAsteroidField field) => this.field = field;

        private void OnCollisionEnter(Collision collision)
        {
            if (!CollisionDamageLaw.TryShipKnock(collision, out var struck, out var deltaV)) return;
            var damage = field.DamageLaw.DamageTo(struck, deltaV);
            if (damage <= 0f) return;
            struck.TakeDamage(new DamageInfo(damage, DamageKind.Collision, Ships.Registry.ShipId.Invalid,
                0f, Vector3.zero, collision.GetContact(0).point));
        }
    }
}
