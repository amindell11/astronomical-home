using System;
using Ships;
using UnityEngine;
using Ships.Registry;
using Substrate;

namespace AI.Scanning
{
    public struct ShipScanResult
    {
        public ShipId[] shipIds;
        public int count;

        public readonly ShipId NearestEnemy(ShipId self, Vector3 pos, IShipRegistry registry)
        {
            var nearestId = ShipId.Invalid;
            var nearestDist = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var id = shipIds[i];
                if (!registry.IsHostile(self, id)) continue;
                if (!registry.TryGetShip(id, out var ship) || ship.Lock.IsConcealed) continue;
                var dist = Vector3.Distance(pos, ship.transform.position);
                if (!(dist < nearestDist)) continue;
                nearestDist = dist;
                nearestId = id;
            }
            return nearestId;
        }
    }

    public class ShipScanner
    {
        private const int BufferSize = 32;

        private readonly Transform origin;
        private readonly float scanRadius;
        private readonly ShipId selfId;
        private readonly IShipRegistry registry;
        private readonly int shipMask = LayerIds.Mask(LayerIds.Ship);
        private readonly Collider[] hits = new Collider[BufferSize];
        private readonly ShipId[] shipIdBuffer = new ShipId[BufferSize];

        public ShipScanResult LastResult { get; private set; }

        public ShipScanner(Transform origin, float scanRadius, ShipId selfId, IShipRegistry registry)
        {
            this.origin = origin;
            this.scanRadius = scanRadius;
            this.selfId = selfId;
            this.registry = registry;
        }

        public void Scan()
        {
            var hitCount = Physics.OverlapSphereNonAlloc(origin.position, scanRadius, hits, shipMask,
                QueryTriggerInteraction.Ignore);
            var shipCount = 0;
            for (var i = 0; i < hitCount; i++)
            {
                if (!registry.TryGetShipId(hits[i], out var id) || id == selfId) continue;
                // One ship, several colliders; keep the first id.
                if (Array.IndexOf(shipIdBuffer, id, 0, shipCount) < 0) shipIdBuffer[shipCount++] = id;
            }
            LastResult = new ShipScanResult { shipIds = shipIdBuffer, count = shipCount };
        }
    }
}
