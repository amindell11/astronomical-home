using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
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
    /// Presented fields also draw the dealt sector's scenery using their layout seed.
    /// </summary>
    public class AsteroidFieldSpawner : SectorSpawner, IDealtSectorReader
    {
        [SerializeField] private Asteroids.Fields.AsteroidField field;
        [Tooltip("The sector's repair stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private RepairStation repairs;
        [Tooltip("The sector's mod stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private ModStation mods;
        [Tooltip("The sector's armories, read for their points and clear radius; unset for none.")]
        [SerializeField] private Armory armories;

        private SceneryParallax scenery;

        public void CheckDealt(DealtSector dealt)
        {
            var ownPreset = field && field.settings;
            if (ownPreset == (bool)dealt.Pacing.Field)
                throw new InvalidOperationException(ownPreset
                    ? $"The asteroid field on '{name}' names its own preset, and the sector's pacing names another."
                    : $"The asteroid field on '{name}' takes the sector's preset, and its pacing names none.");
        }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            if (!field) field = GetComponent<Asteroids.Fields.AsteroidField>();
            if (field && ctx.Dealt.Pacing.Field) field.settings = ctx.Dealt.Pacing.Field;
            if (field && ctx.Dealt.Rocks) field.SetRocks(ctx.Dealt.Rocks);
            if (field) field.SetPresentation(ctx.PresentationEnabled);
            if (field is Asteroids.Fields.UpdatingAsteroidField updating)
            {
                // Unity lifetime check, NOT `?.` — the context can hold a destroyed ship and `?.` would pass it through to .transform.
                updating.SetAnchor(ctx.Hero ? ctx.Hero.transform : null);
                // Declared even in spectator/headless runs so the layout is identical regardless of who is flying.
                if (ctx.Sector) updating.SetStartPoint(ctx.Sector.StartPoint);
                var spine = ctx.Sector ? ctx.Sector.Module<PhaseSpineModule>() : null;
                updating.SetExclusionVolumes(() => SectorClearings(spine));
                RaiseScenery(ctx, updating);
            }
            yield break;
        }

        private void RaiseScenery(SectorBuildContext ctx, Asteroids.Fields.UpdatingAsteroidField updating)
        {
            if (!ctx.PresentationEnabled || !ctx.Dealt.Scenery) return;
            scenery = SceneryParallax.Raise(ctx.Dealt.Scenery, updating.seed, ctx.Dealt.Locale, transform,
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
