using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>
    /// The sector builds under an inactive holder before the field wakes.
    /// The field reads its clearings at Start, after modules place stations and the fixed jump gate.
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
                var spine = ctx.Sector ? ctx.Sector.Module<PhaseSpineModule>() : null;
                updating.SetExclusionVolumes(() => SectorClearings(spine));
            }
            yield break;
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
            yield break;
        }
    }
}
