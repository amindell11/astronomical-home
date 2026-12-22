#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Projectiles;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class EventHorizonPlayModeTests : PlayModeWorldFixture
    {
        private const string ApsisPath = "Assets/Prefabs/Ships/Apsis.prefab";
        private const string HorizonPath = "Assets/Prefabs/Keystones/Apsis_EventHorizon.prefab";
        private const string LaserPath = "Assets/Prefabs/Weapons/Projectiles/Laser.prefab";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";
        private const int MaxSteps = 90;

        private readonly List<GameObject> spawned = new();
        private Ship ship;
        private Ship rival;
        private EventHorizon horizon;

        public override void TearDown()
        {
            ShipTestFactory.DestroyShip(ship);
            ShipTestFactory.DestroyShip(rival);
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator OpenWindow_CatchesAnEnemyBolt_AndTheThrowSendsTheHostsShotTowardTheTarget()
        {
            yield return SpawnApsis();
            Park(ship);
            rival = SpawnRival(1, GamePlane.Right * 18f);
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;
            var bolt = SpawnIncomingLaser(ship.Rigidbody.position + GamePlane.Forward * 5f, -GamePlane.Forward);
            var damage = bolt.FullDamage;

            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(horizon.Active, Is.True);

            for (var i = 0; i < MaxSteps && horizon.CaughtShots == 0 && bolt && bolt.gameObject.activeInHierarchy; i++)
            {
                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(horizon.CaughtShots, Is.EqualTo(1), "the open window caught the bolt");
            Assert.That(ship.Damage.Health.CurrentValue, Is.EqualTo(health));
            Assert.That(ship.Damage.Shield.CurrentValue, Is.EqualTo(shield));

            var target = GamePlane.WorldPointToPlane(ship.Rigidbody.position) + new Vector2(12f, 0f);
            yield return Release();
            ship.Movement.Drive(new FlightInput { keystone = 1f, abilityTarget = target });
            yield return new WaitForFixedUpdate();

            Laser thrown = null;
            Projectiles.ForEachLive(live =>
            {
                var shot = live as Laser;
                if (shot && shot.Shooter == ship) thrown = shot;
            });
            Assert.That(thrown, Is.Not.Null, "the throw left a host laser");
            var flight = GamePlane.WorldDirToPlane(thrown.GetComponent<Rigidbody>().linearVelocity);
            Assert.That(flight.x, Is.GreaterThan(0.5f), "the thrown shot flies toward the target");
            Assert.That(thrown.Damage * thrown.DamageScale, Is.EqualTo(damage).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator HeldPress_DoesNotThrow_ReleaseThenPressDoes_AndTheWindowEndThrowsOnce()
        {
            yield return SpawnApsis();
            Park(ship);

            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(horizon.Active, Is.True);
            for (var i = 0; i < 8; i++)
            {
                ship.Movement.Drive(new FlightInput { keystone = 1f });
                yield return new WaitForFixedUpdate();
                Assert.That(horizon.Active, Is.True, "a held press does not throw");
            }

            for (var i = 0; i < 4; i++)
            {
                ship.Movement.Drive(new FlightInput { keystone = 1f });
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(horizon.Active, Is.True, "a held press does not throw when one frame runs two fixed steps");
            }

            yield return Release();
            Assert.That(horizon.Active, Is.True, "release alone does not throw");
            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(horizon.Active, Is.False, "a fresh press after a release throws");
            Assert.That(horizon.Activations, Is.EqualTo(1), "the second press is not a new activation");

            horizon.ResetKeystone();
            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            ship.Movement.Drive(default);
            var throws = 0;
            horizon.Thrown += () => throws++;
            while (horizon.Active)
            {
                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(throws, Is.EqualTo(1), "the window's end throws once");
            yield return new WaitForFixedUpdate();
            Assert.That(throws, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SmallRock_IsHeldAndThrownTowardTheTarget_ThenCollidesWithTheShipAgain()
        {
            yield return SpawnApsis();
            Park(ship);
            var rock = SpawnRock(ship.Rigidbody.position + GamePlane.Right * 5f, 400f);
            spawned.Add(rock.gameObject);
            rock.Rb.linearDamping = 0f;
            yield return null;

            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            for (var i = 0; i < 20; i++)
            {
                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }

            var rockCollider = rock.GetComponent<Collider>();
            Assert.That(IgnoringShip(rockCollider), Is.True, "a held rock does not collide with the ship");

            var target = GamePlane.WorldPointToPlane(ship.Rigidbody.position) + new Vector2(14f, 0f);
            ship.Movement.Drive(new FlightInput { keystone = 1f, abilityTarget = target });
            yield return new WaitForFixedUpdate();
            ship.Movement.Drive(default);
            yield return new WaitForFixedUpdate();
            ship.Movement.Drive(new FlightInput { keystone = 1f, abilityTarget = target });
            yield return new WaitForFixedUpdate();

            Assert.That(horizon.Active, Is.False);
            Assert.That(Vector3.Dot(rock.Rb.linearVelocity, GamePlane.Right), Is.GreaterThan(5f),
                "the rock is thrown toward the target");

            for (var i = 0; i < 40 && IgnoringShip(rockCollider); i++)
                yield return new WaitForFixedUpdate();
            Assert.That(IgnoringShip(rockCollider), Is.False, "collision with the ship returns after the throw");
        }

        private IEnumerator Release()
        {
            for (var i = 0; i < 8; i++)
            {
                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }
        }

        private IEnumerator SpawnApsis()
        {
            var prefab = TestAssets.Load<Ship>(ApsisPath);
            Assert.IsNotNull(prefab, ApsisPath);
            var holder = new GameObject("Apsis holder");
            holder.SetActive(false);
            spawned.Add(holder);
            ship = Object.Instantiate(prefab, holder.transform);
            var kit = LoadOrBuildHorizon();
            var so = new SerializedObject(ship);
            so.FindProperty("keystone").objectReferenceValue = kit;
            so.ApplyModifiedPropertiesWithoutUndo();
            holder.SetActive(true);
            ship.transform.SetParent(null, true);
            ship.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            horizon = ship.Keystone as EventHorizon;
            Assert.That(horizon, Is.Not.Null, "Apsis flies Event Horizon");
        }

        private EventHorizon LoadOrBuildHorizon()
        {
            var prefab = TestAssets.Load<EventHorizon>(HorizonPath);
            if (prefab) return prefab;
            var go = new GameObject("Event Horizon");
            spawned.Add(go);
            var kit = go.AddComponent<EventHorizon>();
            var so = new SerializedObject(kit);
            so.FindProperty("thrownShot").objectReferenceValue = TestAssets.Load<Laser>(LaserPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            return kit;
        }

        private Laser SpawnIncomingLaser(Vector3 at, Vector3 inward)
        {
            var laser = Object.Instantiate(TestAssets.Load<Laser>(LaserPath), at,
                GamePlane.PlanePose(GamePlane.Normal, inward));
            spawned.Add(laser.gameObject);
            laser.Initialize(rival);
            Projectiles.Register(laser, laser.ReturnToPoolImmediate);
            laser.Launch(inward, ship.Rigidbody.position);
            return laser;
        }

        private Ship SpawnRival(int team, Vector3 at)
        {
            var extra = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), GamePlane.WorldPointOnPlane(at),
                GamePlane.Rotation);
            extra.Initialize(team, 0, Projectiles);
            extra.Movement.enabled = false;
            extra.Rigidbody.linearVelocity = Vector3.zero;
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

        private bool IgnoringShip(Collider rock)
        {
            foreach (var hull in ship.Colliders)
                if (hull && rock && Physics.GetIgnoreCollision(rock, hull)) return true;
            return false;
        }

        private static void Park(Ship target)
        {
            target.Movement.enabled = true;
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
