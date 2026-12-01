using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Elements.Terrain;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>Bridges the sector lifecycle to an <see cref="Asteroids.Fields.AsteroidField"/> sibling (its base class blocks deriving <see cref="SectorSpawner"/>); the sector builds under an inactive holder, so the field's Awake has not run during <see cref="Produce"/> — only pre-Awake-safe stashes here, wiring runs in the field's Start. A field that names no preset of its own takes the run row's. The clearings (stations, and the terrain's moats) are handed over as a source because the station modules pick their points after spawners produce, and the field reads it at Start; each terrain piece's covering circles go over as its live list.</summary>
    public class AsteroidFieldSpawner : SectorSpawner, ISectorRowReader
    {
        [SerializeField] private Asteroids.Fields.AsteroidField field;
        [Tooltip("The sector's repair stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private RepairStation repairs;
        [Tooltip("The sector's mod stations, read for their points and clear radius; unset for none.")]
        [SerializeField] private ModStation mods;
        [Tooltip("The sector's armories, read for their points and clear radius; unset for none.")]
        [SerializeField] private Armory armories;
        [Tooltip("The sector's giant rock: the field reports its covering circles to the AI beside its own rocks and " +
                 "leaves its moat empty. Unset for none.")]
        [SerializeField] private GiantRock giantRock;
        [Tooltip("The sector's Listening Arc: the field reports its cliffs' and relay's covering circles to the AI " +
                 "beside its own rocks and leaves the ground around them empty. Unset for none.")]
        [SerializeField] private ListeningArc listeningArc;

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
                updating.SetExclusionVolumes(Clearings);
                updating.SetFixedObstacles(FixedObstacles());
            }
            yield break;
        }

        internal ExclusionVolume[] Clearings()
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
            if (giantRock && giantRock.Moat is { } moat)
                volumes.Add(moat);
            if (listeningArc)
                volumes.AddRange(listeningArc.Clearings);
            return volumes.ToArray();
        }

        private IReadOnlyList<AI.Scanning.DetectedObstacle>[] FixedObstacles()
        {
            var pieces = new List<IReadOnlyList<AI.Scanning.DetectedObstacle>>();
            if (giantRock) pieces.Add(giantRock.Obstacles);
            if (listeningArc) pieces.Add(listeningArc.Obstacles);
            return pieces.ToArray();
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
