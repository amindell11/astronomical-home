using Ships;
using Substrate;
using UnityEngine;
using Utils;

namespace AI.Context
{
    /// <summary>
    /// The pilot's senses: its current target, acquired via the <see cref="Scout"/>, the target's live
    /// kinematics, and a combat-exit grace period. Unlimited, an acquired target is kept at any
    /// range. Sight-limited, the target is held only while it is seen. A lost one can be handed
    /// back. Holding a target unlimited, or seeing it sight-limited, stamps the target's sighting.
    /// </summary>
    public class Senses
    {
        // Seconds after losing the target before the pilot leaves combat.
        private const float CombatExitDelay = 3f;

        private readonly Scout scout;

        private Ship cachedTarget;
        private Ship lostTarget;
        private float simTime;
        private float lastContactTime = -1f;
        private float lastSeenTime;

        public Senses(Scout scout) => this.scout = scout;

        public Ship Target => cachedTarget;

        /// <summary>The ship it lost while that ship still flew, until it holds one again.</summary>
        internal Ship Lost => lostTarget;

        public bool HasTarget => Alive(cachedTarget);
        public bool InCombat => HasTarget || TimeSinceCombat < CombatExitDelay;
        public float TimeSinceCombat { get; private set; } = float.MaxValue;
        internal bool SightLimited { get; private set; }

        public Vector2 TargetPos => HasTarget ? cachedTarget.Kinematics.pos : Vector2.zero;

        internal void LimitToSight(Ship known)
        {
            SightLimited = true;
            cachedTarget = known;
            lostTarget = null;
            lastSeenTime = simTime;
        }

        internal void ClearTarget()
        {
            cachedTarget = null;
            lostTarget = null;
            lastContactTime = -1f;
            TimeSinceCombat = float.MaxValue;
        }

        internal void Recall()
        {
            if (Alive(lostTarget))
            {
                cachedTarget = lostTarget;
                lastSeenTime = simTime;
            }

            lostTarget = null;
        }

        public void Update(float deltaTime)
        {
            simTime += deltaTime;

            if (SightLimited)
                UpdateSight();
            else if (!HasTarget)
            {
                if (cachedTarget && cachedTarget.gameObject.activeInHierarchy) lostTarget = cachedTarget;
                cachedTarget = null;
                AcquireTarget();
            }

            if (HasTarget && !SightLimited)
                cachedTarget.Lock.NoteSighted(Time.time);

            if (HasTarget)
            {
                lastContactTime = simTime;
                TimeSinceCombat = 0f;
            }
            else
            {
                TimeSinceCombat = lastContactTime >= 0f ? simTime - lastContactTime : float.MaxValue;
            }
        }

        private void UpdateSight()
        {
            if (cachedTarget && !cachedTarget.gameObject.activeInHierarchy)
                cachedTarget = null;
            else if (cachedTarget && cachedTarget.Lock.IsConcealed)
            {
                // A concealed enemy is lost, not dead, so the search can recall it once it shows.
                lostTarget = cachedTarget;
                cachedTarget = null;
            }
            else if (cachedTarget)
            {
                if (Sees(cachedTarget))
                {
                    lastSeenTime = simTime;
                    cachedTarget.Lock.NoteSighted(Time.time);
                }
                else if (simTime - lastSeenTime >= scout.loseSightAfter)
                {
                    lostTarget = cachedTarget;
                    cachedTarget = null;
                }
            }

            if (!HasTarget)
                AcquireSeen();
        }

        private void AcquireTarget()
        {
            if (!TryNearestEnemy(out var enemy)) return;
            cachedTarget = enemy;
            lostTarget = null;
        }

        private void AcquireSeen()
        {
            if (!TryNearestEnemy(out var enemy) || !Sees(enemy))
                return;
            cachedTarget = enemy;
            lostTarget = null;
            lastSeenTime = simTime;
            enemy.Lock.NoteSighted(Time.time);
        }

        private bool TryNearestEnemy(out Ship enemy)
        {
            enemy = null;
            var registry = scout.Registry;
            var enemyId = scout.Contacts.nearestEnemyId;
            return enemyId.IsValid && registry != null && registry.TryGetShip(enemyId, out enemy);
        }

        private bool Sees(Ship enemy)
        {
            var from = scout.Origin;
            var to = enemy.transform.position;
            var separation = GamePlane.WorldPointToPlane(to) - GamePlane.WorldPointToPlane(from);
            if (separation.magnitude > scout.sightRange) return false;
            return LineOfSight.IsClear(from, to, enemy.transform, scout.asteroidMask);
        }

        private static bool Alive(Ship ship) =>
            ship && ship.gameObject.activeInHierarchy && !ship.Lock.IsConcealed;
    }
}
