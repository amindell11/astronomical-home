using AI;
using AI.Scanning;
using Combat.Weapons;
using Ships;
using Ships.Loadout;
using UnityEngine;
using Utils;
using Substrate;
using Substrate.Services.Units;
using Substrate.Services.Projectiles;
using Harness.Hosts;

namespace Harness.Episodes
{
    /// <summary>Spawns the matrix lane's ships. A named shield or numeric capacity/delay/rate replaces the chassis module on an inactive copy used as the spawn template. The weapon is equipped before wiring, because the flight captures muzzle speed once at init.</summary>
    internal static class MatrixSpawner
    {
        // Per-side decision-seed streams, so a seed replays the same decision noise.
        private const uint AgentSeedStream = 101;
        private const uint BaselineSeedStream = 202;
        private static readonly uint[] ExtraSeedStreams = { 303, 404 };

        public static EpisodePair Spawn(UnitService units, IProjectileService projectiles, in EpisodeSpec spec,
            MatrixSide sideA, MatrixSide sideB, int enemies, out Ship[] extras,
            out ShieldModule runtimeShieldA, out ShieldModule runtimeShieldB)
        {
            var poses = EpisodePoses.Derive(in spec, 0, Vector2.zero);
            var root = new SeedScope(spec.runSeed);
            var shieldA = ShieldFor(sideA, out runtimeShieldA);
            var shieldB = ShieldFor(sideB, out runtimeShieldB);
            var shipA = SpawnShip(units, projectiles, sideA,
                poses.agentPos, poses.agentRotDeg, team: 0, root.Derive(AgentSeedStream).ToSeed(), shieldA);
            var shipB = SpawnShip(units, projectiles, sideB,
                poses.baselinePos, poses.baselineRotDeg, team: 1, root.Derive(BaselineSeedStream).ToSeed(), shieldB);
            units.WireShipDependencies(shipA, field: null);
            units.WireShipDependencies(shipB, field: null);
            extras = new Ship[enemies - 1];
            for (var i = 0; i < extras.Length; i++)
            {
                var pose = EpisodePoses.ExtraOnBaselineCircle(poses.agentPos, poses.baselinePos, i);
                extras[i] = SpawnShip(units, projectiles, sideB, pose.pos, pose.rotDeg, team: 1,
                    root.Derive(ExtraSeedStreams[i]).ToSeed(), shieldB);
                units.WireShipDependencies(extras[i], field: null);
            }
            return new EpisodePair(units, projectiles, shipA, shipB);
        }

        private static ShieldModule ShieldFor(in MatrixSide side, out ShieldModule runtime)
        {
            runtime = null;
            if (!side.shieldNumbers) return side.shield;
            runtime = ScriptableObject.CreateInstance<ShieldModule>();
            runtime.hideFlags = HideFlags.HideAndDontSave;
            runtime.maxShield = side.shieldCapacity;
            runtime.shieldRegenDelay = side.shieldDelay;
            runtime.shieldRegenRate = side.shieldRate;
            return runtime;
        }

        private static Ship SpawnShip(UnitService units, IProjectileService projectiles, in MatrixSide side,
            Vector2 planePos, float rotDeg, int team, int decisionSeed, ShieldModule shield)
        {
            var template = ChassisTemplate(side.chassis, shield);
            try
            {
                var ship = Factory.CreateShip(template, side.pilot, team, decisionSeed, projectiles,
                    GamePlane.PlanePointToWorld(planePos),
                    GamePlane.Rotation * Quaternion.AngleAxis(rotDeg, Vector3.forward));
                ship.transform.SetParent(units.UnitsRoot, true);
                units.ActiveRegistry.ActiveShips.Add(ship);
                ship.Reequip(side.weapon, null);
                return ship;
            }
            finally
            {
                if (template != side.chassis)
                    UnityEngine.Object.DestroyImmediate(template.transform.parent.gameObject);
            }
        }

        private static Ship ChassisTemplate(Ship prefab, ShieldModule shield)
        {
            if (!shield) return prefab;
            var holder = new GameObject("matrix-chassis-template");
            holder.hideFlags = HideFlags.HideAndDontSave;
            holder.SetActive(false);
            // Under an inactive holder the copy never wakes, so it stays a plain template.
            var copy = UnityEngine.Object.Instantiate(prefab, holder.transform);
            copy.shield = shield;
            return copy;
        }
    }
}
