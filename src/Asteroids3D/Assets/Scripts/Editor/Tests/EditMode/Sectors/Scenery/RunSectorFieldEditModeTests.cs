using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Asteroids.Fields.Core;
using Game.Travel;
using Objectives;
using NUnit.Framework;
using Ships.Loadout;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors.Scenery
{
    /// <summary>
    /// What the authored scenery of every run sector promises: what stops a ship draws an outline, background
    /// sits behind every hull, and cover leaves the start, the jump gate and each station site open.
    /// </summary>
    [TestFixture]
    [Category("Sectors")]
    public class RunSectorFieldEditModeTests
    {
        private const string HangarOfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";
        private const float StartClearing = 20f;
        private const float Approach = 30f;
        // DrawnBackgroundVeil ramps from world Z = 4.5 to full strength at Z = 6.
        private const float FlyOverFloor = 6f;

        private Sector sector;
        private float shipRadius;
        private float topSpeed;
        private int coverMask;

        [SetUp]
        public void SetUp()
        {
            var ships = AssetDatabase.LoadAssetAtPath<ItemSubset>(HangarOfferPath).ships;
            topSpeed = ships.Max(ship => ship.ResolveStats().maxSpeed);
            shipRadius = ships.Max(ship => ship.transform.Find("ShipBody").GetComponent<SphereCollider>().radius);
            coverMask = LayerIds.Mask(LayerIds.Asteroid);
        }

        [TearDown]
        public void TearDown()
        {
            if (sector) Object.DestroyImmediate(sector.gameObject);
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void WhatStopsAShip_IsCoverThatDrawsAnOutline(string path)
        {
            Place(path);
            var outline = Shader.Find("Astronomical/Drawn/Contour");
            foreach (var solid in sector.GetComponentsInChildren<Collider>(true).Where(collider => !collider.isTrigger))
            {
                Assert.IsTrue(solid.GetComponentInParent<FixedCover>(true), $"{solid.name} is solid and no cover owns it.");
                Assert.IsTrue(solid.GetComponentsInChildren<Renderer>(true)
                    .Any(piece => piece.sharedMaterial && piece.sharedMaterial.shader == outline),
                    $"{solid.name} looks like background and stops a ship.");
            }
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void FlyOverScenery_SitsBehindTheVeilFloor_AndHidesNoOutline(string path)
        {
            Place(path);
            var paint = Shader.Find("Astronomical/Drawn/Paint");
            Assert.IsNotEmpty(Fields(), "test premise: the sector places scenery");
            var checkedPieces = 0;
            foreach (var field in Fields())
            {
                foreach (var part in field.GetComponentsInChildren<Transform>(true))
                    part.gameObject.SetActive(true);
                foreach (var piece in field.GetComponentsInChildren<Renderer>())
                {
                    if (IsMinimapLayer(piece.gameObject.layer) || BelongsToSolidCover(piece, field)) continue;
                    checkedPieces++;
                    Assert.GreaterOrEqual(piece.bounds.min.z, FlyOverFloor - 0.01f,
                        $"{piece.name} sits ahead of the fly-over veil floor.");
                    foreach (var material in piece.sharedMaterials.Where(worn => worn && worn.shader == paint))
                        Assert.AreEqual(0f, material.GetFloat("_ContourMaskWrite"),
                            $"{material.name} masks outlines in front of it.");
                }
            }
            Assert.Greater(checkedPieces, 0, "test premise: the sector has fly-over scenery");
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void Locales_ApplyABackgroundVeil(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>(path);
            Assert.IsNotEmpty(prefab.Locales, "test premise: the sector shows at least one locale");
            foreach (var locale in prefab.Locales)
                Assert.Greater(locale.Lighting.backgroundVeilStrength, 0f,
                    $"{locale.name} has no background veil for fly-over scenery.");
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void Rocks_LeaveTheStartAndTwoSecondsOfArrivalMomentumClear(string path)
        {
            Place(path);
            var tuning = AssetDatabase.LoadAssetAtPath<SectorJumpProfile>("Assets/Settings/Game/SectorJumpTuning.asset");
            var runway = 2f * tuning.arrivalSpeedFraction * topSpeed;
            var directions = ScratchDeals.RunSectorPaths().Select(source =>
            {
                var layout = AssetDatabase.LoadAssetAtPath<Sector>(source);
                using var spine = new SerializedObject(layout.Module<PhaseSpineModule>());
                var gate = (FixedJumpGate)spine.FindProperty("jumpGate").objectReferenceValue;
                return new SectorJumpPassage(tuning, 0f, gate.DepartureHeading).StateAt(0f, 0f).JumpDirection;
            }).ToArray();

            var spawner = sector.GetComponentInChildren<AsteroidFieldSpawner>(true);
            var rocks = spawner.PreviewRocks(sector);
            foreach (var rock in sector.GetComponentsInChildren<PlacedRock>())
            {
                if (rock.GetComponent<FixedCover>()) continue;
                rock.gameObject.layer = LayerIds.Asteroid;
                var collider = rock.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = rocks.meshInfos[rock.meshIndex].colliderMesh;
                collider.convex = true;
            }
            Physics.SyncTransforms();
            var start = GamePlane.PlanePointToWorld(sector.StartPoint);
            Assert.IsFalse(Blocked(start, StartClearing), "The hero arrives in a rock.");
            foreach (var direction in directions)
                Assert.IsFalse(Physics.SphereCast(start, shipRadius, GamePlane.PlaneDirToWorld(direction),
                    out var hit, runway, coverMask, QueryTriggerInteraction.Ignore),
                    $"{hit.collider} blocks arrival along {direction} at {hit.distance}.");

            foreach (var seed in new[] { 2, 13, 440, 786 })
                CheckField(spawner, seed, runway, directions);
        }

        private void CheckField(AsteroidFieldSpawner spawner, int seed, float runway, Vector2[] directions)
        {
            var layout = spawner.PreviewLayout(sector, seed);
            var start = sector.StartPoint - spawner.PreviewOrigin(sector);
            var reach = Vector2.one * (runway + StartClearing);
            var min = layout.CellOf(start - reach);
            var max = layout.CellOf(start + reach);
            var specs = new List<FieldAsteroidSpec>();
            for (var x = min.x; x <= max.x; x++)
                for (var y = min.y; y <= max.y; y++)
                    layout.GenerateCell(x, y, specs);

            foreach (var rock in specs)
            {
                var delta = rock.PlanePosition - start;
                var radius = layout.HullReach(rock);
                Assert.Greater(delta.magnitude - radius, StartClearing, $"Seed {seed}, rock at {delta}");
                foreach (var direction in directions)
                {
                    var along = Mathf.Clamp(Vector2.Dot(delta, direction), 0f, runway);
                    Assert.Greater((delta - along * direction).magnitude, radius + shipRadius,
                        $"Seed {seed}, rock at {delta} blocks arrival along {direction}.");
                }
            }
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void Cover_LeavesTheGateAndEveryStationSite_OpenToAShip(string path)
        {
            Place(path);
            Physics.SyncTransforms();

            var gate = sector.Module<PhaseSpineModule>().FixedGateClearing(sector);
            if (gate is { } jump)
                Assert.IsTrue(Reachable(jump.Center), $"jump gate at {jump.Center}");

            foreach (var station in sector.GetComponentsInChildren<FindStation>(true))
                foreach (var site in SitesOf(station))
                {
                    Assert.IsTrue(Reachable(site), $"{station.Kind} site at {site}");
                    if (gate is { } clearing)
                        Assert.Greater(Vector2.Distance(site, clearing.Center), clearing.Radius + station.ClearRadius,
                            $"{station.Kind} site at {site} crowds the jump gate.");
                }
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        [Category("RequiresLfsPng")]
        public void Backdrop_LaysInEveryLocaleTheSectorShows_WithATintForEach(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>(path);
            var scenery = SceneryOf(prefab);
            if (!scenery) return;

            Assert.IsTrue(scenery.material, scenery.name);
            foreach (var locale in prefab.Locales)
            {
                Assert.IsNotEmpty(scenery.Lay(1, locale), locale.name);
                Assert.AreEqual(1, scenery.localeTints.Count(tint => tint.locale == locale), locale.name);
            }
        }

        private void Place(string path) => sector = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Sector>(path));

        /// <summary>The sector's placed scenery: children whose only scripts are fixed cover.</summary>
        private IEnumerable<Transform> Fields() => sector.transform.Cast<Transform>()
            .Where(child => child.GetComponentsInChildren<MonoBehaviour>(true).All(script => script as FixedCover));

        private static bool IsMinimapLayer(int layer) =>
            LayerMask.LayerToName(layer).StartsWith("Minimap", System.StringComparison.Ordinal);

        private static bool BelongsToSolidCover(Renderer piece, Transform field)
        {
            for (var cursor = piece.transform; cursor && cursor != field; cursor = cursor.parent)
                if (cursor.GetComponents<Collider>().Any(collider => !collider.isTrigger))
                    return true;
            return false;
        }

        private IEnumerable<Vector2> SitesOf(FindStation station)
        {
            if (station.LeadsOpening) yield return new OpeningLayout(sector.StartPoint).Station;
            using var serialized = new SerializedObject(station);
            var offsets = serialized.FindProperty("authoredOffsets");
            for (var i = 0; i < offsets.arraySize; i++)
                yield return sector.StartPoint + offsets.GetArrayElementAtIndex(i).vector2Value;
        }

        private static SectorScenery SceneryOf(Sector prefab)
        {
            using var spawner = new SerializedObject(prefab.GetComponentInChildren<AsteroidFieldSpawner>(true));
            return (SectorScenery)spawner.FindProperty("scenery").objectReferenceValue;
        }

        /// <summary>Some straight line into <paramref name="site"/> lets the widest player hull through.</summary>
        private bool Reachable(Vector2 site) => Enumerable.Range(0, 16).Any(step =>
        {
            var angle = step * Mathf.PI / 8f;
            var to = GamePlane.PlanePointToWorld(site);
            var from = GamePlane.PlanePointToWorld(site + Approach * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
            return !Blocked(from, shipRadius) && !Blocked(to, shipRadius)
                && !Physics.SphereCast(from, shipRadius, (to - from).normalized, out _, Approach, coverMask,
                    QueryTriggerInteraction.Ignore);
        });

        private bool Blocked(Vector3 point, float radius) =>
            Physics.CheckSphere(point, radius, coverMask, QueryTriggerInteraction.Ignore);
    }
}
