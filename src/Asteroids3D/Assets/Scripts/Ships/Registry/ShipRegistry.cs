using System.Collections.Generic;
using UnityEngine;
using Utils;

namespace Ships.Registry
{
    public class ShipRegistry : IShipRegistry
    {
        public SubscribedSet<Ship> ActiveShips { get; } = new();

        private readonly Dictionary<Collider, ShipId> colliderToId = new();
        private readonly Dictionary<ShipId, Ship> idToShip = new();

        public ShipRegistry()
        {
            ActiveShips.OnAdd += RegisterShip;
            ActiveShips.OnRemove += UnregisterShip;
        }

        private void RegisterShip(Ship ship)
        {
            var id = new ShipId(ship.GetInstanceID());
            foreach (var col in ship.Colliders)
                colliderToId[col] = id;
            idToShip[id] = ship;
        }

        private void UnregisterShip(Ship ship)
        {
            foreach (var col in ship.Colliders)
                colliderToId.Remove(col);
            idToShip.Remove(new ShipId(ship.GetInstanceID()));
        }

        public bool TryGetShipId(Collider collider, out ShipId id)
        {
            if (collider && colliderToId.TryGetValue(collider, out id))
                return true;
            id = ShipId.Invalid;
            return false;
        }

        public bool TryGetShip(ShipId id, out Ship ship) => idToShip.TryGetValue(id, out ship) && ship;

        public bool TryGetShip(Collider collider, out Ship ship, ShipId? excludeId = null)
        {
            ship = null;
            return TryGetShipId(collider, out var id) && id != excludeId && TryGetShip(id, out ship);
        }

        public bool IsFriendly(ShipId a, ShipId b) => GetTeam(a) == GetTeam(b);

        public bool IsHostile(ShipId a, ShipId b) => !IsFriendly(a, b);

        public int GetTeam(ShipId id) => idToShip.TryGetValue(id, out var ship) ? ship.teamNumber : -1;

        public void Dispose()
        {
            ActiveShips.OnAdd -= RegisterShip;
            ActiveShips.OnRemove -= UnregisterShip;
            ActiveShips.Clear();

            colliderToId.Clear();
            idToShip.Clear();
        }
    }
}
