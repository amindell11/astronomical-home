using Ships;
using UnityEngine;
using Ships.Registry;

namespace AI.Scanning
{
    /// <summary>The nearest enemy from one ship scan, cached for the tick by <see cref="Scout"/>.</summary>
    public readonly struct ContactSummary
    {
        public readonly ShipId nearestEnemyId;

        private ContactSummary(ShipId nearestEnemyId) => this.nearestEnemyId = nearestEnemyId;

        public static readonly ContactSummary Empty = new(ShipId.Invalid);

        public static ContactSummary Build(in ShipScanResult scan, ShipId self, Vector3 selfPos, IShipRegistry registry)
        {
            if (registry == null) return Empty;
            return new ContactSummary(scan.NearestEnemy(self, selfPos, registry));
        }
    }
}
