using UnityEngine;
using Ships.Registry;

namespace AI.Scanning
{
    /// <summary>
    /// Nearest hostile id from one ship scan. <see cref="AI.Scout"/> builds it once
    /// per tick so targeting reads a cached id; unaware clears it.
    /// </summary>
    public readonly struct ContactSummary
    {
        public readonly ShipId nearestEnemyId;

        public static readonly ContactSummary Empty = new(ShipId.Invalid);

        private ContactSummary(ShipId nearestEnemyId) => this.nearestEnemyId = nearestEnemyId;

        public static ContactSummary Build(in ShipScanResult scan, ShipId self, Vector3 selfPos, IShipRegistry registry)
        {
            if (registry == null) return Empty;
            return new ContactSummary(scan.NearestEnemy(self, selfPos, registry));
        }
    }
}
