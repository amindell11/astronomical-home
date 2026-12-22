using Substrate.Services.Units;
using Ships;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>Wires a producer-owned <see cref="RespawnPolicy"/> onto a ship: on death, queue a revive (reposition + reset, NOT re-instantiate) via <c>UnitService.WaitAndRespawnShip</c>.</summary>
    public static class Respawn
    {
        /// <summary>Anchors at the ship's position now, so a zero point revives it where it spawned.</summary>
        public static void Wire(Ship ship, RespawnPolicy policy, IUnitService units)
        {
            if (!policy.Enabled) return;

            var producerBase = GamePlane.WorldPointToPlane(ship.transform.position);
            ship.Damage.OnDeath += (victim, _) =>
                units.WaitAndRespawnShip(victim, Resolve(policy, producerBase), 0f, policy.delay);
        }

        public static Vector2 Resolve(RespawnPolicy policy, Vector2 producerBase) =>
            producerBase + policy.point + Random.insideUnitCircle * policy.radius;
    }
}
