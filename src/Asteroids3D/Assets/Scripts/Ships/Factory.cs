using System;
using AI;
using Ships.Command;
using Ships.Loadout;
using Ships.Registry;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using Substrate.Services.Projectiles;
using Utils;

namespace Ships
{
    /// <summary>Centralised factory for spawning and wiring <see cref="Ship"/> instances; callers control composition and no gameplay code does runtime GetComponent look-ups.</summary>
    public static class Factory
    {
        public static Ship CreateShip(
             Ship prefab,
             Flight flight,
             int team,
             int decisionSeed,
             IProjectileService projectiles,
             Vector3 position,
             Quaternion rotation,
             Action<Ship> postInitialize = null)
        {
            var ship = UnityEngine.Object.Instantiate(prefab, position, rotation);
            Initialize(ship, flight, team, decisionSeed, projectiles);
            postInitialize?.Invoke(ship);
            return ship;
        }

        internal static void WarmShip(Ship prefab, Flight flight, int team, ShipLoadout loadout)
        {
            using var preloadSuppression = PoolsRoot.SuppressPreloading();
            var randomState = UnityEngine.Random.state;
            Ship ship = null;
            try
            {
                ship = UnityEngine.Object.Instantiate(prefab, GamePlane.PlanePointToWorld(Vector2.zero), GamePlane.Rotation);
                var projectiles = new ProjectileService(ship.transform, presentationEnabled: false);
                Initialize(ship, flight, team, decisionSeed: 0, projectiles: projectiles);
                ship.Reequip(loadout.PrimaryWeapon, loadout.SecondaryWeapon);
                if (ship.BankHitbox && ship.BankHitbox.isActiveAndEnabled)
                    ship.BankHitbox.FitAtSpawn();

                PresentationApplier.Apply(ship.gameObject, false);
                var pilot = ship.Flight as AIFlight;
                if (pilot)
                {
                    pilot.SetSensing(new ShipRegistry(), null);
                    pilot.WarmNavigation();
                }
            }
            finally
            {
                // Retire the ship before Unity can run Start or a simulation tick.
                if (ship)
                {
                    ship.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(ship.gameObject);
                }
                UnityEngine.Random.state = randomState;
            }
        }

        private static void Initialize(Ship ship, Flight flight, int team, int decisionSeed, IProjectileService projectiles)
        {
            ship.AddFlight(flight);
            ship.Initialize(team, decisionSeed, projectiles);
        }
    }
}
