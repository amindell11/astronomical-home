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
    }
}
