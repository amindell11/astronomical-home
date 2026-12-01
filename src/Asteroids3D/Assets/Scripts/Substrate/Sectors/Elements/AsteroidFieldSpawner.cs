using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>Bridges the sector lifecycle to an <see cref="Asteroids.Fields.AsteroidField"/> sibling (its base class blocks deriving <see cref="SectorSpawner"/>); the sector builds under an inactive holder, so the field's Awake has not run during <see cref="Produce"/> — only pre-Awake-safe stashes here, wiring runs in the field's Start. A field that names no preset of its own takes the run row's. The station clearings are handed over as a source because the station modules pick their points after spawners produce, and the field reads it at Start. With presentation on, it also raises the row faction's scenery, seeded by the field's layout seed.</summary>
    public class AsteroidFieldSpawner : SectorSpawner, ISectorRowReader
    {
        [SerializeField] private Asteroids.Fields.AsteroidField field;
        [Tooltip("The sector's repair stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private RepairStation repairs;
        [Tooltip("The sector's mod stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private ModStation mods;
        [Tooltip("The sector's armories, read for their points and clear radius; unset for none.")]
        [SerializeField] private Armory armories;

        private SceneryParallax scenery;

        public void CheckRow(SectorEntry row)
        {
            var ownPreset = field && field.settings;
            if (ownPreset == (bool)row.field)
                throw new InvalidOperationException(ownPreset
                    ? $"The asteroid field on '{name}' names its own preset, and the row names another."
                    : $"The asteroid field on '{name}' takes the row's preset, and the row names none.");
        }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            if (!field) field = GetComponent<Asteroids.Fields.AsteroidField>();
            if (field && ctx.Row.field) field.settings = ctx.Row.field;
            if (field) field.SetPresentation(ctx.PresentationEnabled);
            if (field is Asteroids.Fields.UpdatingAsteroidField updating)
            {
                // Unity lifetime check, NOT `?.` — the context can hold a destroyed ship and `?.` would pass it through to .transform.
                updating.SetAnchor(ctx.Hero ? ctx.Hero.transform : null);
                // Declared even in spectator/headless runs so the layout is identical regardless of who is flying.
                if (ctx.Sector) updating.SetStartPoint(ctx.Sector.StartPoint);
                updating.SetExclusionVolumes(StationClearings);
                RaiseScenery(ctx, updating);
            }
            yield break;
        }

        // The row's faction opts in; headless runs never draw it.
        private void RaiseScenery(SectorBuildContext ctx, Asteroids.Fields.UpdatingAsteroidField updating)
        {
            if (!ctx.PresentationEnabled || ctx.Row == null || !ctx.Row.faction || !ctx.Row.faction.scenery) return;
            scenery = SceneryParallax.Raise(ctx.Row.faction.scenery, updating.seed, ctx.Row.locale, transform,
                updating.transform.position);
        }

        private ExclusionVolume[] StationClearings()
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
            return volumes.ToArray();
        }

        private static ExclusionVolume Clearing(Vector3 position, float radius) =>
            new() { Center = GamePlane.WorldPointToPlane(position), Radius = radius };

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            if (field) field.DespawnAll();
            if (scenery) Destroy(scenery.gameObject);
            scenery = null;
            yield break;
        }
    }
}
