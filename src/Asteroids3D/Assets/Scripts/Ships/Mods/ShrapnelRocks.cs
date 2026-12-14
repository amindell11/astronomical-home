using System;
using System.Collections.Generic;
using Asteroids.Fragnetics;
using Balance;
using Loot;
using UnityEngine;

namespace Ships.Mods
{
    /// <summary>The Shrapnel rocks passive on the ship that holds it: a rock it breaks throws its fragments away from it, harder, and those fragments hit other ships harder.</summary>
    [Serializable]
    public sealed class ShrapnelRocks
    {
        [Tooltip("The Shrapnel rocks passive key this ship reads. Required on a ship that binds run mods.")]
        [SerializeField] private PassiveMod key;

        [Tooltip("Multiplier on the fragments' separation speed relative to the broken rock.")]
        [Stat, SerializeField, Min(0f)] private float spreadScale = 2f;

        [Tooltip("Speed (m/s) added to every fragment, straight away from the ship that broke the rock.")]
        [Stat, SerializeField, Min(0f)] private float throwSpeed = 12f;

        [Tooltip("Multiplier on a thrown fragment's collision damage to any ship but the thrower; 1 is normal, higher values make thrown rocks deadlier.")]
        [Stat, SerializeField, Min(0f)] private float enemyDamageScale = 5f;

        [Tooltip("Maximum distance in world units from the broken rock to an enemy eligible for scatter bias; 0 disables aiming.")]
        [Stat, SerializeField, Min(0f)] private float aimRange = 28f;

        [Tooltip("Minimum dot with the direction away from the thrower, 0 to 1; higher values narrow the forward cone.")]
        [Stat, SerializeField, Range(0f, 1f)] private float aimMinDot = 0.25f;

        [Tooltip("Fraction of the fragment's initial direction steered toward the nearest eligible enemy; 0 is natural scatter, 1 points every fragment toward it.")]
        [Stat, SerializeField, Range(0f, 1f)] private float aimBias = 0.45f;

        public bool Held { get; private set; }

        public float EnemyDamageScale => enemyDamageScale;
        public float AimRange => aimRange;

        public void Read(HeldBehaviours held) => Held = held.Holds(key);

        public void Throw(Frag[] frags, Vector3 rockVelocity, Vector3 away, Vector3 rockPosition = default,
            IEnumerable<Vector3> enemyPositions = null)
        {
            var aim = Vector3.zero;
            var nearest = aimRange * aimRange;
            if (enemyPositions != null)
                foreach (var position in enemyPositions)
                {
                    var offset = position - rockPosition;
                    var distance = offset.sqrMagnitude;
                    if (distance <= 0f || distance > nearest) continue;
                    var direction = offset.normalized;
                    if (Vector3.Dot(direction, away) < aimMinDot) continue;
                    if (distance == nearest && aim != Vector3.zero &&
                        (direction.x < aim.x || (direction.x == aim.x && direction.y <= aim.y))) continue;
                    nearest = distance;
                    aim = direction;
                }

            for (var i = 0; i < frags.Length; i++)
            {
                var relative = (frags[i].Velocity - rockVelocity) * spreadScale + away * throwSpeed;
                if (aim != Vector3.zero && aimBias > 0f && relative.sqrMagnitude > 0f)
                    relative = Vector3.Slerp(relative.normalized, aim, aimBias) * relative.magnitude;
                frags[i].Velocity = rockVelocity + relative;
            }
        }

#if UNITY_EDITOR
        internal void Configure(PassiveMod key, float spreadScale, float throwSpeed, float enemyDamageScale)
        {
            this.key = key;
            this.spreadScale = spreadScale;
            this.throwSpeed = throwSpeed;
            this.enemyDamageScale = enemyDamageScale;
        }
#endif
    }
}
