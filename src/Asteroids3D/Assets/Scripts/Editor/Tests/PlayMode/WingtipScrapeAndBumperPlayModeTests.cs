#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Presentation;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    [Category("Core")]
    public class WingtipScrapeAndBumperPlayModeTests : PlayModeWorldFixture
    {
        private sealed class IdleFlight : Flight
        {
            public override void Initialize(in ShipControl control) { }
        }

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            for (var i = 0; i < spawned.Count; i++)
                DestroyTestObject(spawned[i]);
            spawned.Clear();
            base.TearDown();
        }

        [Test]
        public void BumperRadius_IsTighterForPlayer_AndUnchangedForEnemy_WithoutInflatingShipRadius()
        {
            var player = Spawn(TestAssets.LoadPlayerPilot(), Vector3.zero, 0);
            var enemyFlight = Track(new GameObject("EnemyFlight")).AddComponent<IdleFlight>();
            var enemy = Spawn(enemyFlight, GamePlane.Right * 40f, 1);

            Assert.Less(player.BodyBumperRadius, 0.65f, "player bumper is the 0.65 sphere tightened by 0.88");
            Assert.AreEqual(0.65f, enemy.BodyBumperRadius, 1e-4f, "enemy bumper stays at the authored 0.65 sphere (1.0x)");
            Assert.Less(player.BodyBumperRadius, enemy.BodyBumperRadius, "player gets tighter rock clearance than enemies");
            Assert.AreEqual(player.ShipRadius, enemy.ShipRadius, 1e-3f, "bumper scale leaves the derived ship radius alone");

            var latePlayer = Spawn(null, GamePlane.Right * 80f, 0);
            Assert.AreEqual(0.65f, latePlayer.BodyBumperRadius, 1e-4f, "unpiloted ship keeps its authored bumper radius");
            latePlayer.AddFlight(TestAssets.LoadPlayerPilot());
            Assert.Less(latePlayer.BodyBumperRadius, 0.65f, "attaching a player flight after Initialize tightens the bumper");
        }

        [UnityTest]
        public IEnumerator WingtipOverlapWithAsteroid_RaisesScrapeEventAndBleedsSpeed_WithoutInnerBumperCollision()
        {
            var ship = Spawn(null, Vector3.zero, 0);
            yield return null;

            var rock = PlaceWingtipRock(ship);
            var tangent = Vector3.Cross(GamePlane.Normal, rock.transform.position - ship.transform.position).normalized;
            if (Vector3.Dot(tangent, ship.transform.up) < 0f)
                tangent = -tangent;

            var scrapes = new List<ShipCollision>();
            ship.Collisions.Occurred += collision =>
            {
                if (collision.IsScrape)
                    scrapes.Add(collision);
            };

            ship.Rigidbody.linearDamping = 0f;
            ship.Rigidbody.linearVelocity = tangent * 15f;
            ship.Rigidbody.WakeUp();
            Physics.SyncTransforms();
            var startSpeed = ship.Rigidbody.linearVelocity.magnitude;

            for (var step = 0; step < 4; step++)
                yield return new WaitForFixedUpdate();

            Assert.Greater(scrapes.Count, 0, "an outer-wing overlap raises a scrape");
            Assert.IsTrue(scrapes[0].IsScrape);
            Assert.GreaterOrEqual(scrapes[0].Energy, 1500f);
            var speed = ship.Rigidbody.linearVelocity.magnitude;
            Assert.Less(speed, startSpeed, "scrape drag bleeds speed");
            Assert.Greater(speed, 10f, "the bleed does not slam the ship to a stop");
            Assert.AreEqual(ship.Damage.Health.MaxValue, ship.Damage.Health.CurrentValue, "a wing scrape deals no hull damage");
        }

        private Ship Spawn(Flight flight, Vector3 at, int team)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            Track(ship.gameObject);
            if (flight)
                ship.AddFlight(flight);
            ship.Initialize(team, team, Projectiles);
            return ship;
        }

        private GameObject PlaceWingtipRock(Ship ship)
        {
            SphereCollider bumper = null;
            for (var i = 0; i < ship.Colliders.Length; i++)
            {
                var sphere = ship.Colliders[i] as SphereCollider;
                if (!sphere || sphere.isTrigger || sphere.gameObject.layer != LayerMask.NameToLayer("ShipBody"))
                    continue;
                bumper = sphere;
                break;
            }

            Assert.IsTrue(bumper != null, "Crimson carries a ShipBody sphere");
            var center = bumper.transform.TransformPoint(bumper.center);

            MeshCollider wing = null;
            var tip = Vector3.zero;
            var outward = ship.transform.right;
            var reach = 0f;
            for (var h = 0; h < ship.Hulls.Count; h++)
            {
                var mesh = ship.Hulls[h] as MeshCollider;
                if (!mesh) continue;
                foreach (var dir in new[] { ship.transform.right, -ship.transform.right })
                {
                    var point = mesh.ClosestPoint(center + dir * 20f);
                    var along = Vector3.Dot(point - center, dir);
                    if (along <= reach) continue;
                    reach = along;
                    wing = mesh;
                    tip = point;
                    outward = dir;
                }
            }

            Assert.IsTrue(wing != null, "Crimson carries an outer wing mesh collider");
            Assert.Greater(reach, ship.BodyBumperRadius + 0.05f, "the wing tip sits outside the inner bumper");

            var rock = Track(new GameObject("WingtipRock"));
            rock.layer = LayerIds.Asteroid;
            var rockCollider = rock.AddComponent<SphereCollider>();
            rockCollider.radius = 0.04f;
            var body = rock.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var gap = Vector3.Distance(tip, center);
            var inward = (center - tip) / gap;
            var placed = false;
            for (var bite = 0.01f; bite <= 0.05f && gap - bite - rockCollider.radius > ship.BodyBumperRadius + 0.02f; bite += 0.005f)
            {
                rock.transform.position = tip + inward * bite;
                Physics.SyncTransforms();
                var hitsWing = Physics.ComputePenetration(wing, wing.transform.position, wing.transform.rotation,
                    rockCollider, rockCollider.transform.position, rockCollider.transform.rotation, out _, out _);
                var hitsBumper = Physics.ComputePenetration(bumper, bumper.transform.position, bumper.transform.rotation,
                    rockCollider, rockCollider.transform.position, rockCollider.transform.rotation, out _, out _);
                if (!hitsWing || hitsBumper) continue;
                placed = true;
                break;
            }

            Assert.IsTrue(placed, "the rock overlaps the outer wing and misses the inner bumper");
            return rock;
        }

        private GameObject Track(GameObject go)
        {
            spawned.Add(go);
            return go;
        }
    }
}
#endif
