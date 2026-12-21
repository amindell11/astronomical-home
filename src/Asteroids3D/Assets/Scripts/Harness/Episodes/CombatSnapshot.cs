using System;
using Ships;

namespace Harness.Episodes
{
    /// <summary>One agent-centric read of the 1v1 state; the episode rules are pure functions over these.</summary>
    [Serializable]
    public struct CombatSnapshot
    {
        public float myPool;
        public float enemyPool;
        public bool myAlive;
        public bool enemyAlive;
        public float myDistFromCenter;
        public float enemyDistFromCenter;
    }

    /// <summary>The only episode-layer piece that touches live ships: reads pools, liveness and distance from the arena center into a <see cref="CombatSnapshot"/>.</summary>
    public static class CombatSnapshotExtractor
    {
        public static CombatSnapshot Capture(Ship self, Ship enemy) => new()
        {
            myPool = Pool(self),
            enemyPool = Pool(enemy),
            myAlive = Alive(self),
            enemyAlive = Alive(enemy),
            myDistFromCenter = self.Kinematics.pos.magnitude,
            enemyDistFromCenter = enemy.Kinematics.pos.magnitude,
        };

        private static float Pool(Ship ship) =>
            ship.Damage.Health.CurrentValue + ship.Damage.Shield.CurrentValue;

        internal static bool Alive(Ship ship) => ship.Damage.Health.CurrentValue > 0f;
    }
}
