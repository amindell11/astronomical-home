using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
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
        public void TheSeed_FixesEveryRock_AndNeverMovesAWreck()
        {
            var scenery = Dressed();
            var first = scenery.Lay(42, null);
            Assert.That(scenery.Lay(42, null), Is.EqualTo(first), "The same seed lays the same pieces.");

            var other = scenery.Lay(43, null);
            var rocks = first.Length - scenery.wrecks.Length;
            for (var i = 0; i < first.Length; i++)
                if (i < rocks) Assert.AreNotEqual(first[i].Position, other[i].Position, $"Rock {i} moves with the seed.");
                else Assert.AreEqual(first[i], other[i], "A wreck stays as it was placed.");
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

        // A copy of the shipped first run sector on a bare layout, so no part reads the deal.
        private SectorBuildContext Context(bool presented)
        {
            var sector = ScratchDeals.RunSector(made, "SceneryRunSector", true);
            var run = Make(SectorRun.Create(sector));
            return new SectorBuildContext(null, null, presented, null, default, dealt: run.InOrder()[0]);
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }

        private T Make<T>(T thing) where T : Object
        {
            made.Add(thing);
            return thing;
        }
    }
}
