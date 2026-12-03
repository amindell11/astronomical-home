using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors.Scenery
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorSceneryEditModeTests
    {
        private readonly List<Object> made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var thing in made)
                if (thing) Object.DestroyImmediate(thing);
            made.Clear();
        }

        [Test]
        public void TheSameSeed_LaysTheSamePieces()
        {
            var scenery = Dressed();
            var first = scenery.Lay(42, null);
            var second = scenery.Lay(42, null);
            Assert.AreEqual(first.Length, second.Length);
            for (var i = 0; i < first.Length; i++)
            {
                Assert.AreSame(first[i].Sprite, second[i].Sprite, $"Piece {i} picks the same sprite.");
                Assert.AreEqual(first[i].Position, second[i].Position, $"Piece {i} lands in the same place.");
                Assert.AreEqual(first[i].Scale, second[i].Scale, $"Piece {i} keeps its size.");
                Assert.AreEqual(first[i].Roll, second[i].Roll, $"Piece {i} keeps its roll.");
                Assert.AreEqual(first[i].Depth, second[i].Depth, $"Piece {i} keeps its depth.");
            }
        }

        [Test]
        public void AnotherSeed_MovesTheRocksAndKeepsTheWrecks()
        {
            var scenery = Dressed();
            var first = scenery.Lay(1, null);
            var second = scenery.Lay(2, null);
            var rocks = scenery.clusters[0].count + scenery.clusters[1].count;
            Assert.AreEqual(rocks + scenery.wrecks.Length, first.Length);

            var moved = 0;
            for (var i = 0; i < rocks; i++)
                if (first[i].Position != second[i].Position) moved++;
            Assert.AreEqual(rocks, moved, "Every seeded rock moves with the seed.");

            for (var i = rocks; i < first.Length; i++)
            {
                Assert.AreEqual(first[i].Position, second[i].Position, "A wreck stays where it was placed.");
                Assert.AreEqual(first[i].Roll, second[i].Roll, "A wreck keeps its authored roll.");
            }
        }

        [Test]
        public void EveryRock_StaysInsideItsCluster()
        {
            var scenery = Dressed();
            var pieces = scenery.Lay(7, null);
            var index = 0;
            foreach (var cluster in scenery.clusters)
                for (var r = 0; r < cluster.count; r++, index++)
                {
                    var piece = pieces[index];
                    Assert.LessOrEqual(Vector2.Distance(piece.Position, cluster.center), cluster.radius + 1e-4f);
                    Assert.That(piece.Scale, Is.InRange(cluster.size.x, cluster.size.y), "Sprites are 1 unit, so scale is size.");
                    Assert.That(piece.Depth, Is.InRange(cluster.depth - 0.05f, cluster.depth + 0.05f));
                }
        }

        [Test]
        public void ALocaleTint_ReplacesTheDefaultPairOnlyThere()
        {
            var scenery = Dressed();
            var listed = Make(new GameObject("Listed")).AddComponent<LocaleSky>();
            var other = Make(new GameObject("Other")).AddComponent<LocaleSky>();
            scenery.localeTints = new[] { new LocaleTint { locale = listed, tint = Color.red, haze = Color.red } };

            foreach (var piece in scenery.Lay(3, listed))
                Assert.AreEqual(Color.red, piece.Colour);
            var wreck = scenery.Lay(3, other)[^1];
            Assert.AreEqual(Color.Lerp(scenery.tint, scenery.haze, wreck.Depth), wreck.Colour);
        }

        [Test]
        public void WreckWithSpriteColours_KeepsItsColourAndOpacity()
        {
            var scenery = Dressed();
            scenery.wrecks[^1].useSpriteColours = true;
            Assert.AreEqual(Color.white, scenery.Lay(3, null)[^1].Colour);
        }

        [Test]
        public void Projection_FollowsTheDepthShareOfCameraTravel()
        {
            var rest = new Vector2(3f, -2f);
            var travel = new Vector2(40f, 10f);
            Assert.AreEqual(rest, SceneryParallax.Project(rest, 0f, travel, 1f), "Depth 0 stays fixed in the world.");
            AssertNear(rest + travel * 0.5f, SceneryParallax.Project(rest, 0.5f, travel, 1f));

            var nearOnScreen = SceneryParallax.Project(rest, 0.2f, travel, 1f) - travel;
            var farOnScreen = SceneryParallax.Project(rest, 0.8f, travel, 1f) - travel;
            Assert.Less((farOnScreen - rest).magnitude, (nearOnScreen - rest).magnitude,
                "A deeper piece drifts less across the screen for the same travel.");
        }

        [Test]
        public void Projection_ResistsZoomByDepth()
        {
            var rest = new Vector2(4f, 0f);
            Assert.AreEqual(rest, SceneryParallax.Project(rest, 0f, Vector2.zero, 2f), "Depth 0 zooms with the world.");
            AssertNear(rest * Mathf.Pow(2f, 0.5f), SceneryParallax.Project(rest, 0.5f, Vector2.zero, 2f));
        }

        [Test]
        public void TheSpawner_RaisesDrawOnlyScenery_ForAPresentedOptedInFaction()
        {
            var scenery = Dressed();
            scenery.material = Make(new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")));
            var spawner = Spawner(out var field, scenery);
            field.SetLayoutSeed(99);
            Drain(spawner.Build(Context(true)));

            var raised = spawner.GetComponentInChildren<SceneryParallax>(true);
            Assert.IsTrue(raised, "A presented sector that names scenery raises it.");
            var sprites = raised.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.AreEqual(scenery.Lay(99, null).Length, sprites.Length);
            Assert.IsEmpty(raised.GetComponentsInChildren<Collider>(true), "Scenery is never an obstacle.");
            Assert.IsEmpty(raised.GetComponentsInChildren<Rigidbody>(true));
            foreach (var renderer in sprites)
            {
                Assert.AreSame(scenery.material, renderer.sharedMaterial);
                Assert.AreEqual(LayerIds.Sky, renderer.gameObject.layer);
                Assert.Greater(Vector3.Dot(renderer.transform.position, GamePlane.Normal), 0f,
                    "Every piece sits below the flight plane.");
            }
        }

        [Test]
        public void TheSpawner_RaisesNothing_HeadlessOrForASectorWithoutScenery()
        {
            var headless = Spawner(out _, Dressed());
            Drain(headless.Build(Context(false)));
            Assert.IsFalse(headless.GetComponentInChildren<SceneryParallax>(true), "Headless runs draw no scenery.");

            var plain = Spawner(out _, null);
            Drain(plain.Build(Context(true)));
            Assert.IsFalse(plain.GetComponentInChildren<SceneryParallax>(true), "A sector without scenery opts out.");
        }

        private SectorScenery Dressed()
        {
            var scenery = Make(ScriptableObject.CreateInstance<SectorScenery>());
            scenery.rocks = new[] { UnitSprite("a"), UnitSprite("b"), UnitSprite("c") };
            scenery.clusters = new[]
            {
                new RockCluster { center = new Vector2(10f, 5f), radius = 8f, count = 6, depth = 0.4f, size = new Vector2(2f, 5f) },
                new RockCluster { center = new Vector2(-20f, 12f), radius = 12f, count = 5, depth = 0.7f, size = new Vector2(3f, 6f) },
            };
            scenery.wrecks = new[]
            {
                new Wreck { sprite = UnitSprite("wreck"), position = new Vector2(-8f, -15f), depth = 0.6f, size = 14f, roll = 20f },
            };
            return scenery;
        }

        private Sprite UnitSprite(string name)
        {
            var texture = Make(new Texture2D(4, 4));
            var sprite = Make(Sprite.Create(texture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 4f));
            sprite.name = name;
            return sprite;
        }


        private AsteroidFieldSpawner Spawner(out Asteroids.Fields.UpdatingAsteroidField field, SectorScenery scenery)
        {
            var host = Make(new GameObject("Field"));
            field = host.AddComponent<Asteroids.Fields.UpdatingAsteroidField>();
            var spawner = host.AddComponent<AsteroidFieldSpawner>();
            spawner.SetLook(null, scenery);
            return spawner;
        }

        // A copy of the shipped first run sector on a bare layout, naming no field preset.
        private SectorBuildContext Context(bool presented)
        {
            var sector = ScratchDeals.RunSector(made, "SceneryRunSector", true,
                first: ScratchDeals.Pacing(made, new PacingBlock()));
            var run = Make(SectorRun.Create(sector));
            return new SectorBuildContext(null, null, presented, null, default, dealt: run.InOrder()[0]);
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }

        private static void AssertNear(Vector2 expected, Vector2 actual) =>
            Assert.Less(Vector2.Distance(expected, actual), 1e-4f, $"Expected {expected}, got {actual}.");

        private T Make<T>(T thing) where T : Object
        {
            made.Add(thing);
            return thing;
        }
    }
}
