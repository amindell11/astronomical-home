using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields.Core;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations;
using UnityEngine;

namespace Game.Preview.Sectors.Guides
{
    internal static class SectorTerrainSites
    {
        internal static IReadOnlyList<(string Label, ExclusionVolume Clearing, float InteractionRadius)> Read(Sector sector)
        {
            var sites = new List<(string Label, ExclusionVolume Clearing, float InteractionRadius)>();
            var spawner = sector.Spawners.OfType<AsteroidFieldSpawner>().FirstOrDefault();
            Add("Player start", sector.StartPoint, spawner ? spawner.PreviewStartClearRadius(sector) : 0f);

            var opening = OpeningLayout.Of(sector);
            var spine = sector.Module<PhaseSpineModule>();
            var guarded = spine && spine.GuardedSites;
            var relays = spine && spine.RepairRelays;
            if (spine)
            {
                if (spine.FixedGateClearing(sector) is { } gate)
                    Add("Jump gate", gate.Center, gate.Radius);
                var firstSite = 0;
                var routeCount = guarded ? PhaseSpineModule.GuardedSiteCount : relays ? RepairRelayRun.Count : 0;
                foreach (var clearing in spine.RouteClearings(sector))
                {
                    var index = firstSite++;
                    var label = index == routeCount ? "Elite arrival" : guarded ? $"Strongpoint {index + 1}" : $"Relay {index + 1}";
                    var radius = relays && index < routeCount ? RepairRelayRun.Radius : 0f;
                    Add(label, clearing.Center, clearing.Radius, radius);
                }
            }

            foreach (var station in sector.Modules.OfType<FindStation>())
            {
                if (!station) continue;
                foreach (var point in station.AuthoredSites(sector, opening))
                {
                    var at = sites.FindIndex(site => site.Clearing.Center == point && site.Label.StartsWith("Strongpoint", System.StringComparison.Ordinal));
                    if (guarded && station.Kind == StationKind.Mod && at >= 0)
                    {
                        var strongpoint = sites[at];
                        var clearing = strongpoint.Clearing;
                        clearing.Radius = Mathf.Max(clearing.Radius, station.ClearRadius);
                        sites[at] = (strongpoint.Label + " / Mod station", clearing, strongpoint.InteractionRadius);
                        continue;
                    }

                    var isLead = station.LeadsOpening && opening is { } guided && guided.Station == point;
                    Add(isLead ? "Opening mod station" : $"{station.Kind} station", point, station.ClearRadius);
                }
            }

            return sites;

            void Add(string label, Vector2 center, float radius, float interactionRadius = 0f) =>
                sites.Add((label, new ExclusionVolume { Center = center, Radius = radius }, interactionRadius));
        }
    }
}
