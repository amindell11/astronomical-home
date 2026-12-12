using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>
    /// The sector builds its field under an inactive holder before the field's Awake.
    /// The field reads its clearings at Start, after modules place stations and the fixed jump gate.
    /// Presented fields also draw the sector's scenery using their layout seed.
    /// </summary>
    public class AsteroidFieldSpawner : SectorSpawner, IDealtSectorReader
    {
        [SerializeField] private Asteroids.Fields.AsteroidField field;
        [Tooltip("The rocks this sector spawns, and the rocks they break into: their meshes, prefab, size, speed and spin ranges. " +
                 "Unset → the field's own stock rocks.")]
        [SerializeField] private AsteroidSpawnSettings rocks;
        [Tooltip("Background rocks and wrecks drawn below the flight plane in this sector, seeded by its asteroid field. " +
                 "Unset → no scenery. Visual only: never an obstacle or target.")]
        [SerializeField] private SectorScenery scenery;
        [Tooltip("The sector's repair stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private RepairStation repairs;
        [Tooltip("The sector's mod stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private ModStation mods;
        [Tooltip("The sector's armories, read for their points and clear radius; unset for none.")]
        [SerializeField] private Armory armories;
        [Tooltip("The asteroid field preset (sparse, medium, dense) for a field that names none of its own. " +
                 "Set exactly when the field has no preset; a denser preset gives more cover and more collisions.")]
        [SerializeField] private Asteroids.Fields.AsteroidFieldSettings preset;
        [Tooltip("Authored rock-free circles, centred in the sector's local plane, for pockets in fixed cover that " +
                 "loose rocks would bury (a cavern open at the flight plane). A rock is culled when its centre lands " +
                 "inside, so the radius should reach past the pocket by about one rock radius. Empty → none.")]
        [SerializeField] private ExclusionVolume[] clearings = Array.Empty<ExclusionVolume>();

        private SceneryParallax parallax;

        public void CheckDealt(DealtSector dealt)
        {
            var ownPreset = field && field.settings;
            if (ownPreset == (bool)preset)
                throw new InvalidOperationException(ownPreset
                    ? $"The asteroid field on '{name}' names its own preset, and its spawner names another."
                    : $"The asteroid field on '{name}' takes its spawner's preset, and the spawner names none.");
        }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            if (!field) field = GetComponent<Asteroids.Fields.AsteroidField>();
            if (field && preset) field.settings = preset;
            if (field && rocks) field.SetRocks(rocks);
            if (field) field.SetPresentation(ctx.PresentationEnabled);
            if (field is Asteroids.Fields.UpdatingAsteroidField updating)
            {
                // Unity lifetime check, NOT `?.` — the context can hold a destroyed ship and `?.` would pass it through to .transform.
                updating.SetAnchor(ctx.Hero ? ctx.Hero.transform : null);
                // Declared even in spectator/headless runs so the layout is identical regardless of who is flying.
                if (ctx.Sector) updating.SetStartPoint(ctx.Sector.StartPoint);
                var spine = ctx.Sector ? ctx.Sector.Module<PhaseSpineModule>() : null;
                var sector = ctx.Sector;
                updating.SetExclusionVolumes(() => SectorClearings(sector, spine));
                RaiseScenery(ctx, updating);
            }
            yield break;
        }

        private void RaiseScenery(SectorBuildContext ctx, Asteroids.Fields.UpdatingAsteroidField updating)
        {
            if (!ctx.PresentationEnabled || !scenery) return;
            parallax = SceneryParallax.Raise(scenery, updating.seed, ctx.Dealt.Locale, transform,
                updating.transform.position);
        }

        private ExclusionVolume[] SectorClearings(Sector sector, PhaseSpineModule spine)
        {
            var volumes = new List<ExclusionVolume>();
            if (repairs)
                foreach (var station in repairs.Stations)
                    volumes.Add(Clearing(station.Position, repairs.ClearRadius));
            if (mods)
                foreach (var station in mods.Stations)
                    volumes.Add(Clearing(station.Position, mods.ClearRadius));
            if (armories)
                foreach (var station in armories.Stations)
                    volumes.Add(Clearing(station.Position, armories.ClearRadius));
            if (spine)
            {
                if (spine.FixedGateClearing(sector) is { } gate) volumes.Add(gate);
                volumes.AddRange(spine.RelayClearings(sector));
            }
            if (sector)
                foreach (var clearing in clearings)
                    volumes.Add(Clearing(sector.transform.TransformPoint(clearing.Center), clearing.Radius));
            return volumes.ToArray();
        }

        private static ExclusionVolume Clearing(Vector3 position, float radius) =>
            new() { Center = GamePlane.WorldPointToPlane(position), Radius = radius };

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            if (field) field.DespawnAll();
            if (parallax) Destroy(parallax.gameObject);
            parallax = null;
            yield break;
        }

#if UNITY_EDITOR
        internal void SetLook(AsteroidSpawnSettings rocks, SectorScenery scenery)
        {
            this.rocks = rocks;
            this.scenery = scenery;
        }
#endif
    }
}
