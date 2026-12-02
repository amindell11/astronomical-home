using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using Cameras;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Placement;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    /// <summary>The guided opening's geometry: the lead point straight ahead of the start, the cover rock beside the route's midpoint and kept through every clearing, and the first patrol's first leg crossing the route from the far side, waiting outside the rest view and out of sight of the start, on the shipped hunt.</summary>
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
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>("Assets/Prefabs/Sectors/TrialSector.prefab");
            var hunt = prefab.Spawners.OfType<SectorHunt>().Single();
            using var serialized = new SerializedObject(hunt);
            var feel = (HuntFeelProfile)serialized.FindProperty("feel").objectReferenceValue;
            var ahead = serialized.FindProperty("openingCrossingAhead").floatValue;
            var swing = serialized.FindProperty("openingSwingDegrees").floatValue;
            var approach = feel.routeSpeed * serialized.FindProperty("openingCrossingSeconds").floatValue;
            var opening = new OpeningLayout(Start);

            var route = PatrolRoute.Opening(opening, Vector2.zero, ahead, swing, approach,
                approach + feel.arrivalRadius, out var spawn);
            var heading = (route[0] - spawn).normalized;

            Assert.Less(Vector2.Dot(spawn - Start, opening.CoverSide), 0f, "The patrol waits on the side away from the rock.");
            Assert.Greater(Vector2.Dot(route[0] - Start, opening.CoverSide), 0f, "Its first leg ends past the route.");
            Assert.IsTrue(Crosses(spawn, route[0], opening.Start, opening.Station, out var crossing),
                "Its first leg crosses the route from the start to the lead station.");
            Assert.AreEqual(Vector2.Dot(opening.Cover - Start, opening.Heading) + ahead,
                Vector2.Dot(crossing - Start, opening.Heading), 1e-3f, "It crosses just past the rock's level.");

            var toStart = Start - spawn;
            var seesStart = toStart.magnitude <= feel.closeSightRadius || toStart.magnitude <= feel.sightRadius
                && Vector2.Angle(heading, toStart) <= feel.coneDegrees * .5f;
            Assert.IsFalse(seesStart, "Waiting, nose on its leg, it cannot see the start.");

            var camera = AssetDatabase.LoadAssetAtPath<FlightCameraProfile>("Assets/Settings/Cameras/FlightCamera.asset");
            var fromStart = spawn - Start;
            var outsideRest = Mathf.Abs(fromStart.x) > camera.zoom * 16f / 9f || Mathf.Abs(fromStart.y) > camera.zoom;
            Assert.IsTrue(outsideRest, "Frame zero starts clear of the patrol so it glides in after the player thrusts.");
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
