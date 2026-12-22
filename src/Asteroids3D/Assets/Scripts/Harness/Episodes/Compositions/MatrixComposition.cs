using System;
using AI;
using Ships;
using Ships.Loadout;
using UnityEngine;
using Substrate.Services.Units;
using Substrate.Services.Projectiles;
using Harness.Episodes;
using Harness.Hosts;
using Harness.Hosts.Lanes;
using AI.Pilots;

namespace Harness.Episodes.Compositions
{
    /// <summary>The matrix lane's harness composition. The weapon-pair path installs a fixed Aggressor on both ships; a roster side flies its pilot prefab's authored brain. The loadout binds at spawn, so one seed's episodes share the ships and an odd episode only swaps poses.</summary>
    internal sealed class MatrixComposition : IDisposable
    {
        private static readonly OpponentDraw ShooterShape = new() { desiredRange = 10f, speedFraction = 0.85f };

        public EpisodeLoopDriver Driver { get; }
        public EpisodePair Pair { get; }

        private readonly UnitService units;
        private readonly AIFlight agentFlight;
        private readonly AIFlight baselineFlight;
        private readonly bool installAggressor;
        private readonly string rosterPilotName;
        private readonly ShieldModule runtimeShieldA;
        private readonly ShieldModule runtimeShieldB;
        private readonly Ship[] extras;
        private SpawnPoses poses;
        private bool swapPending;
        private bool applyingSwap;
        private int respawnCount;

        public MatrixComposition(UnitService units, IProjectileService projectiles, in EpisodeSpec spec,
            MatrixSide sideA, MatrixSide sideB, bool installAggressor, bool kitsOff = false,
            int enemies = 1)
        {
            this.units = units;
            this.installAggressor = installAggressor;
            rosterPilotName = sideB.pilot.name;
            Pair = MatrixSpawner.Spawn(units, projectiles, in spec, sideA, sideB,
                enemies, out extras, out runtimeShieldA, out runtimeShieldB);
            agentFlight = Pair.Agent.GetComponentInChildren<AIFlight>();
            baselineFlight = Pair.Baseline.GetComponentInChildren<AIFlight>();
            if (kitsOff)
            {
                agentFlight.suppressKeystone = true;
                baselineFlight.suppressKeystone = true;
                for (var i = 0; i < extras.Length; i++)
                    extras[i].GetComponentInChildren<AIFlight>().suppressKeystone = true;
            }
            Driver = new EpisodeLoopDriver(Pair, extras);
            units.OnShipRespawned += OnRespawned;
        }

        /// <summary>Installs the episode's brains and returns the draw that fingerprints its JSONL row.</summary>
        public OpponentDraw InstallOpponent(in EpisodeSpec spec, int episodeIndex)
        {
            var draw = new OpponentDraw { archetype = rosterPilotName };
            if (installAggressor)
            {
                InstallShooter(agentFlight, Pair.Baseline, spec.arenaRadius);
                InstallShooter(baselineFlight, Pair.Agent, spec.arenaRadius);
                draw = ShooterShape;
                draw.archetype = OpponentArchetype.Aggressor.ToString();
            }

            poses = EpisodePoses.Derive(in spec, MatrixLane.PoseIndex(episodeIndex), Vector2.zero);
            swapPending = MatrixLane.SidesSwapped(episodeIndex);
            respawnCount = 0;
            return draw;
        }

        private static void InstallShooter(AIFlight flight, Ship enemy, float arenaRadius) =>
            flight.InstallBrain<Pilot>().Configure(enemy, OpponentArchetype.Aggressor, in ShooterShape, roamSeed: 0,
                Vector2.zero, arenaRadius);

        public void Dispose()
        {
            if (units) units.OnShipRespawned -= OnRespawned;
            for (var i = 0; i < extras.Length; i++) Pair.Remove(extras[i]);
            Pair.Dispose();
            if (runtimeShieldA) UnityEngine.Object.DestroyImmediate(runtimeShieldA);
            if (runtimeShieldB) UnityEngine.Object.DestroyImmediate(runtimeShieldB);
        }

        // Odd episodes swap sides; extras then follow the baseline around the reference.
        private void OnRespawned(Ship ship)
        {
            if (applyingSwap || IsExtra(ship)) return;
            if (++respawnCount < 2) return;
            respawnCount = 0;
            if (!swapPending && extras.Length == 0) return;
            applyingSwap = true;
            var referencePos = poses.agentPos;
            var baselinePos = poses.baselinePos;
            if (swapPending)
            {
                swapPending = false;
                units.RespawnShip(Pair.Agent.Id, poses.baselinePos, poses.baselineRotDeg);
                units.RespawnShip(Pair.Baseline.Id, poses.agentPos, poses.agentRotDeg);
                referencePos = poses.baselinePos;
                baselinePos = poses.agentPos;
            }
            for (var i = 0; i < extras.Length; i++)
            {
                var pose = EpisodePoses.ExtraOnBaselineCircle(referencePos, baselinePos, i);
                units.RespawnShip(extras[i].Id, pose.pos, pose.rotDeg);
            }
            applyingSwap = false;
        }

        private bool IsExtra(Ship ship)
        {
            for (var i = 0; i < extras.Length; i++)
                if (extras[i] == ship) return true;
            return false;
        }
    }
}
