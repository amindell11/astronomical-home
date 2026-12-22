using System.Collections;
using System.Reflection;
using AI;
using AI.Navigation.MPC;
using AI.Pilots;
using AI.Scanning;
using Asteroids;
using Combat.Projectiles;
using Damage;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode.Tactics
{
    [Category("AI"), LockedPacing]
    public sealed class DodgeStudy : PlayModeWorldFixture
    {
        private const int Shots = 24;
        private GameObject unitsHost;
        private UnitService units;
        private readonly System.Collections.Generic.List<GameObject> rocks = new();

        private sealed class RockField : IObstacleField
        {
            internal DetectedObstacle[] all = System.Array.Empty<DetectedObstacle>();
            public int QueryObstacles(Vector2 c, float half, DetectedObstacle[] buffer)
            {
                var n = 0;
                foreach (var o in all)
                    if (n < buffer.Length && Mathf.Abs(o.position.x - c.x) <= half + o.radius && Mathf.Abs(o.position.y - c.y) <= half + o.radius) buffer[n++] = o;
                return n;
            }
            public bool AnyObstacleWithin(Vector2 c, float r)
            {
                foreach (var o in all) if (Vector2.Distance(c, o.position) <= r + o.radius) return true;
                return false;
            }
        }

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("DodgeStudyUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
        }

        public override void TearDown()
        {
            foreach (var r in rocks) DestroyTestObject(r);
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            SimplePool<Missile>.Clear();
            base.TearDown();
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator Run()
        {
            var weightField = typeof(MpcSettings).GetField("wMissile");
            var toggle = typeof(Pilot).GetField("evadeMissiles", BindingFlags.NonPublic | BindingFlags.Instance);
            var levels = weightField != null ? new[] { 0f, 60f, 400f } : new[] { 0f, 1f };
            var prefab = TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab");
            foreach (var faction in new[] { "Shoal", "Bastion", "Veil" })
            foreach (var isRival in new[] { false, true })
            foreach (var rocky in new[] { false, true })
            foreach (var level in levels)
            {
                Random.InitState(7);
                units.Clear();
                foreach (var r in rocks) DestroyTestObject(r);
                rocks.Clear();
                var field = new RockField();
                if (rocky)
                {
                    field.all = new DetectedObstacle[14];
                    for (var i = 0; i < 14; i++)
                    {
                        var a = i * 2.399f; var d = 7f + i * 2f;
                        var rock = new GameObject("StudyRock") { layer = LayerIds.Asteroid };
                        rock.transform.position = GamePlane.PlanePointToWorld(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
                        rock.AddComponent<Rigidbody>().isKinematic = true;
                        var col = rock.AddComponent<BoxCollider>(); col.size = new Vector3(3.4f, 3.4f, 4f);
                        rock.AddComponent<FixedCover>().Initialize(new CollisionDamageLaw(0f, 0f, 1f));
                        rocks.Add(rock);
                        field.all[i] = new DetectedObstacle(rock.transform.position, 2f, col, isAsteroid: true);
                    }
                    Physics.SyncTransforms();
                }
                ObstacleField.Inner = field;

                var f = TestAssets.Load<Faction>($"Assets/Settings/Factions/{faction}.asset");
                var rank = isRival ? f.Rival : f.Minion;
                var ship = units.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(new Vector2(0f, 24f)), GamePlane.Rotation, Field, rank.Loadout);
                var hero = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0, Vector3.zero, GamePlane.Rotation, null);
                ship.Damage.AlwaysInvulnerable = true;
                hero.Damage.AlwaysInvulnerable = true;
                var flight = (AIFlight)ship.Flight;
                if (weightField != null)
                {
                    var copy = Object.Instantiate(flight.Navigator.mpcSettings);
                    weightField.SetValue(copy, level);
                    flight.Navigator.mpcSettings = copy;
                    flight.Navigator.ResetState();
                }
                else toggle.SetValue(flight.GetComponent<Pilot>(), level > 0f);

                for (var t = 0; t < 150; t++) { Pin(hero); yield return new WaitForFixedUpdate(); }
                int hits = 0, rockHits = 0, lost = 0, keys = 0; float speed = 0f, range = 0f;
                for (var shot = 0; shot < Shots; shot++)
                {
                    var wait = 40 + Random.Range(0, 60);
                    for (var t = 0; t < wait; t++) { Pin(hero); yield return new WaitForFixedUpdate(); }
                    var to = ship.Kinematics.pos - hero.Kinematics.pos;
                    var dir = to.normalized;
                    range += to.magnitude; speed += ship.Kinematics.vel.magnitude;
                    var dirW = GamePlane.PlaneDirToWorld(dir);
                    var missile = Object.Instantiate(prefab, GamePlane.PlanePointToWorld(hero.Kinematics.pos + dir * 2f), Quaternion.LookRotation(GamePlane.Normal, dirW));
                    missile.Initialize(hero);
                    missile.Launch(dirW, GamePlane.PlanePointToWorld(ship.Kinematics.pos));
                    missile.SetTarget(ship, holdFor: 0f);
                    var hit = false; var rockHit = false; var wasTracking = true; var done = false;
                    missile.Hit += (_, target) => { if (target == ship.Damage) hit = true; else rockHit = true; };
                    missile.OnDetonated += _ => done = true;
                    var keyed = false;
                    for (var t = 0f; !done && t < 4f; t += Time.fixedDeltaTime)
                    {
                        Pin(hero);
                        yield return new WaitForFixedUpdate();
                        if (!done) wasTracking = ship.TrackingMissiles.Count > 0;
                        keyed |= ship.Keystone && !ship.Keystone.Ready;
                    }
                    if (hit) hits++; else if (rockHit) rockHits++; else if (!wasTracking) lost++;
                    if (keyed) keys++;
                    DestroyTestObject(missile);
                }
                Debug.Log($"STUDY {faction} {(isRival ? "rival" : "minion")} {(rocky ? "rocks" : "open")} level={level} hit={hits} rock={rockHits} lost={lost} of {Shots} keystoneBusy={keys} range={range / Shots:F0} speed={speed / Shots:F0}");
            }
        }

        private static void Pin(Ship hero)
        {
            hero.Body.linearVelocity = Vector3.zero;
            hero.transform.position = Vector3.zero;
        }
    }
}
