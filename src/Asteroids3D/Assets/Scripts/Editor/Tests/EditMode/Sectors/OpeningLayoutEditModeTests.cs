using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using Cameras;
using NUnit.Framework;
using Objectives;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Placement;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    /// <summary>The guided opening's geometry: the lead point straight ahead of the start, the cover rock beside the route's midpoint and kept through every clearing, and the first patrol's first leg crossing the route from the far side, waiting outside the rest view and out of sight of the start, and nowhere on that leg seeing a player docked at the lead station, on the shipped hunt.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class OpeningLayoutEditModeTests
    {
        private static readonly Vector2 Start = new(12f, -7f);

        [Test]
        public void LeadPoint_IsTheLeadDistanceAlongTheStartHeading()
        {
            var opening = new OpeningLayout(Start);
            Assert.AreEqual(Vector2.up, opening.Heading, "The session starts the hero nose along plane +Y.");
            Assert.AreEqual(Start + Vector2.up * OpeningLayout.LeadDistance, opening.Station);
        }

        [Test]
        public void Cover_SitsBesideTheRouteMidpoint_ClearOfTheStraightLine()
        {
            var opening = new OpeningLayout(Start);
            var offset = opening.Cover - Start;
            Assert.AreEqual(OpeningLayout.LeadDistance * .5f, Vector2.Dot(offset, opening.Heading), 1e-4f,
                "The rock sits level with the route's midpoint.");
            var beside = Vector2.Dot(offset, opening.CoverSide);
            Assert.AreEqual(OpeningLayout.CoverOffset, beside, 1e-4f, "The rock sits square to the route.");
            var spawn = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>("Assets/Settings/Asteroids/SpawnSettings.asset");
            Assert.Greater(beside, spawn.MaxSpawnRadius, "Even the largest rock leaves the straight line clear.");
        }

        [Test]
        public void PinnedRock_IsTheFieldsLargestRock_AndSurvivesTheStartStationAndOwnClearings()
        {
            var opening = new OpeningLayout(Vector2.zero);
            var parameters = new FieldGenerationParams
            {
                CellSize = 40f,
                AverageAsteroidsPerCell = 6f,
                NoiseFrequency = .35f,
                DensityMultiplierRange = new Vector2(1f, 1f),
                FieldRadius = 400f,
                MeshVolumes = new[] { 1f, 8f, 3f },
                MeshDensity = 2f,
                MassScaleRange = new Vector2(.5f, 2f),
                ExclusionVolumes = new[]
                {
                    new ExclusionVolume { Center = opening.Start, Radius = 35f },
                    new ExclusionVolume { Center = opening.Station, Radius = 35f },
                    new ExclusionVolume { Center = opening.Cover, Radius = 8f },
                    new ExclusionVolume { Center = opening.Cover, Radius = 60f },
                },
            };
            var model = new AsteroidFieldModel(new AsteroidFieldLayout(4321, parameters));
            model.PinRock(opening.Cover);

            var contents = new List<FieldAsteroidSpec>();
            model.GetChunkContents(model.Layout.CellOf(opening.Cover), contents);
            var pinned = contents.Where(spec => spec.PlanePosition == opening.Cover).ToList();
            Assert.AreEqual(1, pinned.Count, "The pinned rock stands inside every clearing around it.");
            Assert.AreEqual(1, pinned[0].MeshIndex, "It is the field's largest mesh.");
            Assert.AreEqual(Mathf.Pow(2f, 1f / 3f), pinned[0].Scale, 1e-4f, "It is at the top of the mass range.");
            Assert.AreEqual(Vector2.zero, pinned[0].PlaneVelocity, "It sits still.");
        }

        [Test]
        public void OpeningPatrol_FirstLegCrossesTheRoute_FromTheFarSide_OutsideTheRestView_OutOfSightOfTheStart()
        {
            var opening = new OpeningLayout(Start);
            var route = ShippedOpeningRoute(opening, out var spawn, out var feel, out var ahead);
            var heading = (route[0] - spawn).normalized;

            Assert.Less(Vector2.Dot(spawn - Start, opening.CoverSide), 0f, "The patrol waits on the side away from the rock.");
            Assert.Greater(Vector2.Dot(route[0] - Start, opening.CoverSide), 0f, "Its first leg ends past the route.");
            Assert.IsTrue(Crosses(spawn, route[0], opening.Start, opening.Station, out var crossing),
                "Its first leg crosses the route from the start to the lead station.");
            Assert.AreEqual(Vector2.Dot(opening.Cover - Start, opening.Heading) + ahead,
                Vector2.Dot(crossing - Start, opening.Heading), 1e-3f, "It crosses just past the rock's level.");

            Assert.IsFalse(Sees(feel, spawn, heading, Start), "Waiting, nose on its leg, it cannot see the start.");

            var camera = AssetDatabase.LoadAssetAtPath<FlightCameraProfile>("Assets/Settings/Cameras/FlightCamera.asset");
            var fromStart = spawn - Start;
            var outsideRest = Mathf.Abs(fromStart.x) > camera.zoom * 16f / 9f || Mathf.Abs(fromStart.y) > camera.zoom;
            Assert.IsTrue(outsideRest, "Frame zero starts clear of the patrol so it glides in after the player thrusts.");
        }

        [Test]
        public void OpeningPatrol_NowhereOnItsFirstLeg_SeesAPlayerDockedAtTheLeadStation()
        {
            var opening = new OpeningLayout(Start);
            var route = ShippedOpeningRoute(opening, out var spawn, out var feel, out _);
            var station = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Objectives/Mod Station.prefab");
            var zone = station.GetComponentInChildren<ExtractionZone>(true).GetComponent<SphereCollider>();
            var reach = zone.radius * zone.transform.lossyScale.x;
            var heading = (route[0] - spawn).normalized;
            var leg = Vector2.Distance(spawn, route[0]);

            // Released at the flyby, it is somewhere on this leg when a straight flight docks and sight comes back.
            for (var along = 0f; along <= leg; along += .5f)
            {
                var patrol = spawn + heading * along;
                for (var into = 0f; into <= 2f * reach; into += .5f)
                {
                    var docked = opening.Station + opening.Heading * (into - reach);
                    Assert.IsFalse(Sees(feel, patrol, heading, docked),
                        $"At {patrol} on its first leg it sees a player docked at {docked}.");
                }
            }
        }

        private static Vector2[] ShippedOpeningRoute(OpeningLayout opening, out Vector2 spawn, out HuntFeelProfile feel,
            out float ahead)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>("Assets/Prefabs/Sectors/TrialSector.prefab");
            var hunt = prefab.Spawners.OfType<SectorHunt>().Single();
            using var serialized = new SerializedObject(hunt);
            feel = (HuntFeelProfile)serialized.FindProperty("feel").objectReferenceValue;
            ahead = serialized.FindProperty("openingCrossingAhead").floatValue;
            var swing = serialized.FindProperty("openingSwingDegrees").floatValue;
            var wait = feel.routeSpeed * serialized.FindProperty("openingWaitSeconds").floatValue;
            var approach = feel.routeSpeed * serialized.FindProperty("openingCrossingSeconds").floatValue;
            return PatrolRoute.Opening(opening, Vector2.zero, ahead, swing, wait, approach,
                approach + feel.arrivalRadius, out spawn);
        }

        private static bool Sees(HuntFeelProfile feel, Vector2 from, Vector2 nose, Vector2 to)
        {
            var offset = to - from;
            return offset.magnitude <= feel.closeSightRadius || offset.magnitude <= feel.sightRadius
                && Vector2.Angle(nose, offset) <= feel.coneDegrees * .5f;
        }

        private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 at)
        {
            var r = b - a;
            var s = d - c;
            var denominator = r.x * s.y - r.y * s.x;
            at = default;
            if (Mathf.Approximately(denominator, 0f)) return false;
            var t = ((c.x - a.x) * s.y - (c.y - a.y) * s.x) / denominator;
            var u = ((c.x - a.x) * r.y - (c.y - a.y) * r.x) / denominator;
            at = a + r * t;
            return t is >= 0f and <= 1f && u is >= 0f and <= 1f;
        }
    }
}
