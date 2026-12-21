using System;
using Ships;
using UnityEngine;
using Substrate.Services.Units;
using Substrate.Services.Projectiles;

namespace Harness.Episodes
{
    /// <summary>The 1v1 pair an episode runs on: agent and baseline ships, reset atomically to each episode's poses.</summary>
    public sealed class EpisodePair : IDisposable
    {
        public Ship Agent { get; }
        public Ship Baseline { get; }

        private readonly UnitService units;
        private readonly IProjectileService projectiles;

        internal EpisodePair(UnitService units, IProjectileService projectiles, Ship agent, Ship baseline)
        {
            this.units = units;
            this.projectiles = projectiles;
            Agent = agent;
            Baseline = baseline;
        }

        /// <summary>Atomic pair-reset to the (runSeed, episodeIndex) poses, flushing in-flight projectiles.</summary>
        public void Reset(in EpisodeSpec spec, int episodeIndex)
        {
            var poses = EpisodePoses.Derive(in spec, episodeIndex, Vector2.zero);
            units.RespawnShip(Agent.Id, poses.agentPos, poses.agentRotDeg);
            units.RespawnShip(Baseline.Id, poses.baselinePos, poses.baselineRotDeg);
            projectiles.ReturnAllToPool();
        }

        public void Dispose()
        {
            Remove(Agent);
            Remove(Baseline);
        }

        internal void Remove(Ship ship)
        {
            if (!ship) return;
            units.ActiveRegistry.ActiveShips.Remove(ship);
            UnityEngine.Object.DestroyImmediate(ship.gameObject);
        }
    }
}
