using System;
using System.Collections;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using Substrate.Presentation;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Terrain
{
    /// <summary>
    /// Owns an authored cluster of set-dressing and solid terrain props inside a sector prefab. At setup it applies
    /// the session's presentation flag to the cluster and builds static colliders, AI obstacle circles and field
    /// clearings for every baked <see cref="SolidTerrainProp"/>, feeding them into the sector's asteroid field through
    /// <see cref="AsteroidFieldSpawner"/>.
    /// </summary>
    public sealed class FixedTerrain : SectorSpawner
    {
        [Tooltip("The sector's asteroid field. Solid props use its collision damage law when ships strike them.")]
        [SerializeField] private UpdatingAsteroidField field;

        [Tooltip("Baked solid terrain props under this cluster whose footprints become static cover colliders, AI " +
                 "obstacles and asteroid-field clearings at sector setup.")]
        [SerializeField] private SolidTerrainProp[] solidProps = Array.Empty<SolidTerrainProp>();

        private readonly List<DetectedObstacle> obstacles = new();
        private readonly List<ExclusionVolume> clearings = new();

        /// <summary>Covering circles for every solid prop in this cluster, live from production to teardown.</summary>
        public IReadOnlyList<DetectedObstacle> Obstacles => obstacles;

        /// <summary>Cleared volumes around every solid prop in absolute plane space, live from production to teardown.</summary>
        public IReadOnlyList<ExclusionVolume> Clearings => clearings;

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            Clear();
            PresentationApplier.Apply(gameObject, ctx.PresentationEnabled);

            for (var i = 0; i < solidProps.Length; i++)
            {
                var prop = solidProps[i];
                if (!prop) continue;
                prop.Build(field, obstacles, clearings);
            }
            yield break;
        }

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            Clear();
            yield break;
        }

        private void Clear()
        {
            obstacles.Clear();
            clearings.Clear();
            for (var i = 0; i < solidProps.Length; i++)
                if (solidProps[i]) solidProps[i].Clear();
        }
    }
}
