using System.Linq;
using Asteroids;
using Asteroids.Fields.Core;
using Game.Preview.Sectors;
using Game.Preview.Sectors.Guides;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Preview
{
    [Category("Sectors")]
    public sealed class SectorTerrainGuidesEditModeTests
    {
        [TestCase("Shoal", 2, 2, 0)]
        [TestCase("Bastion", 2, 0, PhaseSpineModule.GuardedSiteCount)]
        [TestCase("Veil", 2, 0, 0)]
        public void DemoPrefabSitesMatchTheirObjectiveRoute(string name, int modCount, int relayCount, int strongpointCount)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Sectors/Run/{name}Sector.prefab");
            var sector = prefab.GetComponent<Sector>();
            var spine = sector.Module<PhaseSpineModule>();
            var sites = SectorTerrainSites.Read(sector);
            Assert.That(sites.Single(site => site.Label == "Player start").Clearing.Center, Is.EqualTo(sector.StartPoint));
            Assert.That(sites.Single(site => site.Label == "Player start").Clearing.Radius, Is.Positive);
            Assert.That(sites.Single(site => site.Label == "Jump gate").Clearing, Is.EqualTo(spine.FixedGateClearing(sector).Value));
            Assert.That(sites.Count(site => site.Label.ToLowerInvariant().Contains("mod station")), Is.EqualTo(modCount));
            Assert.That(sites.Count(site => site.Label.StartsWith("Strongpoint")), Is.EqualTo(strongpointCount));
            if (strongpointCount > 0)
                Assert.That(sites.Single(site => site.Label == "Elite arrival").Clearing.Center,
                    Is.EqualTo(spine.StrongholdPosition(sector)));
            Assert.That(sites.Count(site => site.Label.StartsWith("Relay")), Is.EqualTo(relayCount));
            Assert.That(sites.Any(site => site.Label == "Repair station" || site.Label == "Armory station"), Is.False);
            foreach (var route in spine.RouteClearings(sector))
                Assert.That(sites.Any(site => site.Clearing.Center == route.Center && site.Clearing.Radius >= route.Radius), Is.True);

            if (relayCount > 0)
            {
                var lead = sites.Single(site => site.Label == "Opening mod station").Clearing;
                Assert.That(lead.Center, Is.EqualTo(new OpeningLayout(sector.StartPoint).Station));
                Assert.That(sites.All(site => site.Clearing.Center != sector.StartPoint + new Vector2(3f, -61f)), Is.True,
                    "The guided opening replaces the first authored mod site.");
                Assert.That(sites.Where(site => site.Label.StartsWith("Relay")).All(site => site.InteractionRadius == RepairRelayRun.Radius), Is.True);
            }
        }

        [Test]
        public void TerrainIntersectionChecksProjectedPolygonsInsideTheirBounds()
        {
            var lowerLeft = Triangle(new(0f, 0f), new(4f, 0f), new(0f, 4f));
            var outside = Triangle(new(4f, 4f), new(1f, 4f), new(4f, 1f));
            var crossing = Triangle(new(3f, 3f), new(0.5f, 3f), new(3f, 0.5f));
            Assert.That(lowerLeft.Bounds.Overlaps(outside.Bounds), Is.True);
            Assert.That(SectorTerrainOverlaps.Intersects(lowerLeft, outside), Is.False);
            Assert.That(SectorTerrainOverlaps.Intersects(lowerLeft, crossing), Is.True);
        }

        [Test]
        public void WarningsNameTheProtectedSiteAndIntersectingTerrain()
        {
            var root = new GameObject("Sector");
            try
            {
                var sector = root.AddComponent<Sector>();
                AddCover("Rock A", Vector3.zero);
                AddCover("Rock B", new Vector3(0.75f, 0f, 0f));
                AddCover("Rock C", new Vector3(3f, 0f, 0f));

                var warnings = SectorTerrainGuides.OverlapWarnings(sector);
                Assert.That(warnings.Count, Is.EqualTo(2));
                Assert.That(warnings, Has.Member("Rock A overlaps Player start clearance"));
                Assert.That(warnings.Any(warning => warning == "Rock B overlaps Rock A" || warning == "Rock A overlaps Rock B"), Is.True);

                AddCover("Rock C", new Vector3(3.2f, 0f, 0f));
                AddCover("Rock C", new Vector3(3.4f, 0f, 0f));
                var sameName = SectorTerrainGuides.OverlapWarnings(sector).Count(warning => warning == "Rock C overlaps Rock C");
                Assert.That(sameName, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            void AddCover(string name, Vector3 position)
            {
                var rock = new GameObject(name);
                rock.transform.SetParent(root.transform);
                rock.transform.position = position;
                rock.AddComponent<BoxCollider>();
                rock.AddComponent<FixedCover>();
            }
        }

        private static ExclusionFootprint Triangle(Vector2 a, Vector2 b, Vector2 c) =>
            new(new[] { new[] { a, b, c } });
    }
}
