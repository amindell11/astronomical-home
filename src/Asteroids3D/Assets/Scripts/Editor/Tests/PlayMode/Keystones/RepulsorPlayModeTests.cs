#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class RepulsorPlayModeTests : PlayModeWorldFixture
    {
        private const string ApsisPath = "Assets/Prefabs/Ships/Apsis.prefab";
        private const string RepulsorPath = "Assets/Prefabs/Keystones/Apsis_Repulsor.prefab";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";

        private readonly List<GameObject> spawned = new();
        private readonly List<Ship> extras = new();
        private Ship ship;
        private Repulsor repulsor;

        public override void TearDown()
        {
            ShipTestFactory.DestroyShip(ship);
            foreach (var extra in extras)
                ShipTestFactory.DestroyShip(extra);
            extras.Clear();
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Field_PushesAnEnemyAndALightRockOut_AHeavyRockFarLess_AndLeavesATeammate()
        {
            yield return SpawnApsis();
            Park(ship);
            var origin = GamePlane.WorldPointToPlane(ship.Rigidbody.worldCenterOfMass);
            var enemy = SpawnParked(1, GamePlane.PlanePointToWorld(origin + new Vector2(0f, 7f)));
            var mate = SpawnParked(0, GamePlane.PlanePointToWorld(origin + new Vector2(0f, -7f)));
            var light = SpawnRock(GamePlane.PlanePointToWorld(origin + new Vector2(7f, 0f)), 200f);
            var heavy = SpawnRock(GamePlane.PlanePointToWorld(origin + new Vector2(-7f, 0f)), 10000f);
            spawned.Add(light.gameObject);
            spawned.Add(heavy.gameObject);
            light.Rb.linearDamping = 0f;
            heavy.Rb.linearDamping = 0f;
            yield return null;
            Physics.SyncTransforms();

            var enemyStart = GamePlane.WorldPointToPlane(enemy.Rigidbody.worldCenterOfMass);
            var mateStart = GamePlane.WorldPointToPlane(mate.Rigidbody.worldCenterOfMass);
            var lightStart = GamePlane.WorldPointToPlane(light.Rb.worldCenterOfMass);
            var heavyStart = GamePlane.WorldPointToPlane(heavy.Rb.worldCenterOfMass);

            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(repulsor.Active, Is.True);

            while (repulsor.Active)
            {
                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }

            var enemyOut = Vector2.Distance(GamePlane.WorldPointToPlane(enemy.Rigidbody.worldCenterOfMass), origin)
                           - Vector2.Distance(enemyStart, origin);
            var mateOut = Vector2.Distance(GamePlane.WorldPointToPlane(mate.Rigidbody.worldCenterOfMass), origin)
                          - Vector2.Distance(mateStart, origin);
            var lightOut = Vector2.Distance(GamePlane.WorldPointToPlane(light.Rb.worldCenterOfMass), origin)
                           - Vector2.Distance(lightStart, origin);
            var heavyOut = Vector2.Distance(GamePlane.WorldPointToPlane(heavy.Rb.worldCenterOfMass), origin)
                           - Vector2.Distance(heavyStart, origin);

            Assert.That(enemyOut, Is.GreaterThan(0.15f), "the enemy moves outward");
            Assert.That(lightOut, Is.GreaterThan(0.4f), "the light rock moves outward");
            Assert.That(heavyOut, Is.LessThan(lightOut * 0.35f), "a rock fifty times heavier moves far less");
            Assert.That(Mathf.Abs(mateOut), Is.LessThan(0.08f), "a teammate is untouched");
        }

        private IEnumerator SpawnApsis()
        {
            var prefab = TestAssets.Load<Ship>(ApsisPath);
            Assert.IsNotNull(prefab, ApsisPath);
            var holder = new GameObject("Apsis holder");
            holder.SetActive(false);
            spawned.Add(holder);
            ship = Object.Instantiate(prefab, holder.transform);
            var kit = LoadOrBuildRepulsor();
            var so = new SerializedObject(ship);
            so.FindProperty("keystone").objectReferenceValue = kit;
            so.ApplyModifiedPropertiesWithoutUndo();
            holder.SetActive(true);
            ship.transform.SetParent(null, true);
            ship.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            repulsor = ship.Keystone as Repulsor;
            Assert.That(repulsor, Is.Not.Null, "Apsis flies Repulsor");
        }

        private Repulsor LoadOrBuildRepulsor()
        {
            var prefab = TestAssets.Load<Repulsor>(RepulsorPath);
            if (prefab) return prefab;
            var go = new GameObject("Repulsor");
            spawned.Add(go);
            return go.AddComponent<Repulsor>();
        }

        private Ship SpawnParked(int team, Vector3 at)
        {
            var extra = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), GamePlane.WorldPointOnPlane(at),
                GamePlane.Rotation);
            extra.Initialize(team, 0, Projectiles);
            extra.Movement.enabled = false;
            extra.Rigidbody.linearDamping = 0f;
            extra.Rigidbody.linearVelocity = Vector3.zero;
            extra.Rigidbody.angularVelocity = Vector3.zero;
            extras.Add(extra);
            return extra;
        }

        private AsteroidController SpawnRock(Vector3 at, float mass)
        {
            var settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var holder = new GameObject("Asteroid spawner");
            spawned.Add(holder);
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings",
                AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath));
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));
            var info = settings.meshInfos[0];
            return spawner.Spawn(new Pose(at, Quaternion.identity),
                new AsteroidAttributes(info, 0, mass, 1.2f, Vector3.zero, Vector3.zero), 713);
        }

        private static void Park(Ship target)
        {
            target.Movement.Drive(default);
            target.Rigidbody.linearVelocity = Vector3.zero;
            target.Rigidbody.angularVelocity = Vector3.zero;
            target.Rigidbody.constraints |= RigidbodyConstraints.FreezePosition;
            Physics.SyncTransforms();
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
