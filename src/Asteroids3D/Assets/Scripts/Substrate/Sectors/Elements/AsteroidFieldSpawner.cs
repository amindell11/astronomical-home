using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>
    /// The sector builds its field under an inactive holder before the field's Awake.
    /// The field reads its clearings at Start, after modules place stations and the fixed jump gate.
    /// Presented fields also draw the faction's scenery using their layout seed.
    /// A sector laid out for the guided opening pins one rock at the opening's cover point.
    /// </summary>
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
            if (field && ctx.Row.faction && ctx.Row.faction.rocks) field.SetRocks(ctx.Row.faction.rocks);
            if (field) field.SetPresentation(ctx.PresentationEnabled);
            var opening = OpeningLayout.Of(ctx);
            if (opening.HasValue && field is not Asteroids.Fields.UpdatingAsteroidField)
                throw new InvalidOperationException(
                    $"The asteroid field on '{name}' cannot pin the opening's cover rock: the guided opening needs an updating field.");
            if (field is Asteroids.Fields.UpdatingAsteroidField updating)
            {
                // Unity lifetime check, NOT `?.` — the context can hold a destroyed ship and `?.` would pass it through to .transform.
                updating.SetAnchor(ctx.Hero ? ctx.Hero.transform : null);
                // Declared even in spectator/headless runs so the layout is identical regardless of who is flying.
                if (ctx.Sector) updating.SetStartPoint(ctx.Sector.StartPoint);
                var spine = ctx.Sector ? ctx.Sector.Module<PhaseSpineModule>() : null;
                updating.SetExclusionVolumes(() => SectorClearings(spine));
                if (opening is { } layout) updating.PinRock(layout.Cover);
                RaiseScenery(ctx, updating);
            }
            yield break;
        }

        private void RaiseScenery(SectorBuildContext ctx, Asteroids.Fields.UpdatingAsteroidField updating)
        {
            if (!ctx.PresentationEnabled || !ctx.Row.faction || !ctx.Row.faction.scenery) return;
            scenery = SceneryParallax.Raise(ctx.Row.faction.scenery, updating.seed, ctx.Row.locale, transform,
                updating.transform.position);
        }

        private ExclusionVolume[] SectorClearings(PhaseSpineModule spine)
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
            if (spine && spine.FixedGateClearing is { } gate)
                volumes.Add(gate);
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
