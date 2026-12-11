#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI;
using AI.Navigation;
using AI.Strategy;
using Asteroids;
using Combat.Tethers;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    /// <summary>A Veil minion on a tether, spawned through the unit service: pinned to a breakable rock it shoots itself free and then fights on, pinned to indestructible cover it never wastes fire on it, and carrying harpoons it fires a yank when its solver calls the shot. A Shoal minion with the trawl cable fires when its solver calls the shot, hooks the hero, and drags the hero's engines.</summary>
    [TestFixture]
    [Category("AI")]
    public class HarpoonAiPlayModeTests : PlayModeWorldFixture
    {
        private const string VeilPath = "Assets/Settings/Factions/Veil.asset";
        private const string ShoalPath = "Assets/Settings/Factions/Shoal.asset";
        private const string ShoalTrawlPath = "Assets/Prefabs/Weapons/Enemies/Shoal/ShoalHarpoonTrawl.prefab";
        private const float EnemyDistance = 22f;
        private const float RockOffset = 11f;
        private const float RockDiameter = 4f;
        private const float PinnedSeconds = 8f;
        private const float AfterSeconds = 3f;

        private UnitService _unitService;
        private readonly List<Object> _tracked = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: false);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();
            foreach (var item in _tracked)
                if (item) Object.DestroyImmediate(item);
            _tracked.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PinnedToBreakableRock_ShootsItFree_ThenResumesTheFight()
        {
            var hero = SpawnHero();
            var enemy = SpawnEnemy(Weapon("Lasers"), EnemyDistance);
            Assert.IsTrue(enemy.Weapons.Primary, "test premise: the lasers fill the weapon slot");
            var flight = (AIFlight)enemy.Flight;
            var (rock, rockBody) = Rock(new Vector2(RockOffset, EnemyDistance), breakable: true);
            var rockDamage = rock.GetComponent<AsteroidDamage>();
            var tether = Pin(enemy, new HookTarget(rockBody, rockDamage), rockBody);
            Assert.AreEqual(1, Navigator.TetherOn(enemy.Id, enemy.LiveTethers).active, "the solver reads the pin");

            var rockHits = 0;
            rockDamage.OnHit += _ => rockHits++;
            var shootingFree = 0;
            var noseOnRock = 0;
            for (var t = 0f; t < PinnedSeconds && rockHits < 3; t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                StepPin(enemy, ref tether);
                if (!flight.ShootingFree) continue;
                shootingFree++;
                if (Bearing(enemy, rockBody.position) < 15f) noseOnRock++;
            }

            TestContext.WriteLine($"pinned: shootingFree={shootingFree} noseOnRock={noseOnRock} rockHits={rockHits}");
            Assert.That(shootingFree, Is.GreaterThan(0), "a ship pinned to a breakable rock turns to shoot it");
            Assert.That(rockHits, Is.GreaterThan(0), $"and hits it within {PinnedSeconds} s");

            rock.SetActive(false);
            var freeAfter = 0;
            var closestToHero = 180f;
            for (var t = 0f; t < AfterSeconds; t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                StepPin(enemy, ref tether);
                if (flight.ShootingFree) freeAfter++;
                closestToHero = Mathf.Min(closestToHero, Bearing(enemy, hero.Body.position));
            }

            var aimMiss = Vector3.Distance(flight.Gunner.Target, hero.Body.position);
            TestContext.WriteLine($"released: liveTethers={enemy.LiveTethers.Count} shootingFree={freeAfter} " +
                                  $"closestNoseToHero={closestToHero:F1}deg aimMiss={aimMiss:F1}");
            Assert.IsNull(tether, "a lost rock drops the tether");
            Assert.IsEmpty(enemy.LiveTethers);
            Assert.AreEqual(0, freeAfter, "with the tether gone the reflex stops the same tick");
            Assert.IsTrue(flight.Gunner.HasTarget, "the gunner kept the hero through the reflex");
            Assert.That(aimMiss, Is.LessThan(8f), "the gunner aims at the hero");
            Assert.That(closestToHero, Is.LessThan(20f), "the nose comes back onto the hero");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PinnedToFixedCover_NeverShootsTheCover()
        {
            var hero = SpawnHero();
            var enemy = SpawnEnemy(Weapon("Lasers"), EnemyDistance);
            var flight = (AIFlight)enemy.Flight;
            var (_, coverBody) = Rock(new Vector2(RockOffset, EnemyDistance), breakable: false);
            var tether = Pin(enemy, new HookTarget(coverBody), coverBody);
            Assert.AreEqual(1, Navigator.TetherOn(enemy.Id, enemy.LiveTethers).active, "the solver reads the pin");

            var fired = 0;
            enemy.Weapons.Fired += slot => fired += slot == WeaponSlot.Primary ? 1 : 0;
            var shootingFree = 0;
            for (var t = 0f; t < PinnedSeconds; t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                StepPin(enemy, ref tether);
                if (flight.ShootingFree) shootingFree++;
            }

            TestContext.WriteLine($"cover: shootingFree={shootingFree} primaryShots={fired} pinned={tether != null}");
            Assert.IsNotNull(tether, "test premise: the tether holds the whole run");
            Assert.AreEqual(0, shootingFree, "indestructible cover never draws fire");
            Assert.That(fired, Is.GreaterThan(0), "the pinned ship still fights the hero");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HarpoonMinion_FiresAYankOnTheSolversCall()
        {
            var hero = SpawnHero();
            var enemy = SpawnEnemy(Weapon("Harpoons"), 18f);
            var harpoons = enemy.Weapons.Secondary as Harpoons;
            Assert.IsTrue(harpoons, "the harpoons fill the ordnance slot");
            var serialized = new SerializedObject(harpoons);
            var mode = serialized.FindProperty("mode");
            Assert.IsNotNull(mode, "mode");
            mode.intValue = (int)HarpoonMode.Yank;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(HarpoonMode.Yank, harpoons.EffectiveMode);
            var flight = (AIFlight)enemy.Flight;

            var pack = ActuatorPackBuilder.Build(flight.Scout.Weapons, null, enemy.Dynamics, hasAnchor: true,
                engagePrimary: false, engageSecondary: true, KeystoneUse.Hold, canUseKeystone: false,
                targetRadius: 1.5f, targetMass: 100f, fireConfidence: 1f, out _);
            Assert.AreEqual(1, pack.secondary.active, "the solver plans the yank");
            Assert.AreEqual(harpoons.YankImpulse, pack.secondary.yankImpulse);
            Assert.AreEqual(harpoons.YankDelaySeconds, pack.secondary.yankDelay);
            Assert.AreEqual(harpoons.YankEnginesOutSeconds, pack.secondary.yankEnginesOut);

            var shots = 0;
            var commanded = false;
            enemy.Weapons.Fired += slot =>
            {
                if (slot != WeaponSlot.Secondary) return;
                if (shots++ > 0) return;
                var solve = flight.Navigator.LastResult;
                commanded = solve.actuatorControlled != 0 && solve.engageSecondary != 0;
            };
            var landed = false;
            harpoons.YankCompleted += () => landed = true;
            var hooked = false;
            var firedAt = -1f;
            for (var t = 0f; t < 20f && !landed; t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                if (shots > 0 && firedAt < 0f) firedAt = t;
                hooked |= harpoons.HasPendingYank;
            }

            TestContext.WriteLine($"yank: shots={shots} firedAt={firedAt:F2}s commanded={commanded} hooked={hooked} landed={landed}");
            Assert.That(shots, Is.GreaterThan(0), "the minion fires its harpoon within 20 s");
            Assert.IsTrue(commanded, "the solver called the shot on the tick it fired");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ShoalTrawler_FiresTrawlAndDragsHeroEngines()
        {
            var hero = SpawnHero();
            var shoal = AssetDatabase.LoadAssetAtPath<Faction>(ShoalPath);
            Assert.IsNotNull(shoal, ShoalPath);
            var trawlPrefab = AssetDatabase.LoadAssetAtPath<WeaponComponent>(ShoalTrawlPath);
            Assert.IsNotNull(trawlPrefab, ShoalTrawlPath);
            var minion = shoal.Minion;
            var rank = new FactionRank(minion.ship, trawlPrefab, minion.pilot, null);
            var at = new Vector2(0f, 18f);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            var enemy = _unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                null, rank.Loadout);
            var harpoons = enemy.Weapons.Secondary as Harpoons;
            Assert.IsTrue(harpoons, "the trawl fills the ordnance slot");
            Assert.AreEqual(HarpoonMode.Trawl, harpoons.EffectiveMode);

            var flight = (AIFlight)enemy.Flight;
            var shots = 0;
            var commanded = false;
            enemy.Weapons.Fired += slot =>
            {
                if (slot != WeaponSlot.Secondary) return;
                if (shots++ > 0) return;
                var solve = flight.Navigator.LastResult;
                commanded = solve.actuatorControlled != 0 && solve.engageSecondary != 0;
            };
            var hooked = false;
            for (var t = 0f; t < 20f && !hooked; t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                var tether = harpoons.Tether;
                hooked = tether != null && tether.EndB.Alive && tether.EndB.Ship == hero && hero.Status.ThrustScale < 1f;
            }

            Assert.That(shots, Is.GreaterThan(0), "the trawler fires within 20 s");
            Assert.IsTrue(commanded, "the solver called the shot on the tick it fired");
            Assert.IsNotNull(harpoons.Tether, "the cable is live on the hero");
            Assert.IsTrue(harpoons.Tether.EndB.Ship == hero);
            Assert.Less(hero.Status.ThrustScale, 1f);
        }

        private Ship SpawnHero()
        {
            var hero = _unitService.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(Vector2.zero), GamePlane.Rotation, null);
            hero.Damage.AlwaysInvulnerable = true;
            return hero;
        }

        private static void Hold(Ship hero)
        {
            hero.Body.linearVelocity = Vector3.zero;
            hero.Body.angularVelocity = Vector3.zero;
        }

        private Ship SpawnEnemy(WeaponComponent kit, float distance)
        {
            var minion = Veil().Minion;
            var rank = new FactionRank(minion.ship, kit, minion.pilot, null);
            var at = new Vector2(0f, distance);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            return _unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                null, rank.Loadout);
        }

        private (GameObject rock, Rigidbody body) Rock(Vector2 at, bool breakable)
        {
            var rock = Track(new GameObject(breakable ? "Rock" : "Cover") { layer = LayerIds.Asteroid });
            rock.SetActive(false);
            rock.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(at), GamePlane.Rotation);
            rock.transform.localScale = Vector3.one * RockDiameter;
            var body = rock.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var law = new CollisionDamageLaw(0f, 0f, 1f);
            // AsteroidDamage and FixedCover both take a convex mesh.
            var collider = rock.AddComponent<MeshCollider>();
            collider.sharedMesh = SphereMesh();
            collider.convex = true;
            if (breakable)
                rock.AddComponent<AsteroidController>();
            else
                rock.AddComponent<FixedCover>().Initialize(law);
            rock.SetActive(true);
            // Health no laser run can spend: real breakup needs the spawner and fragger stack.
            if (breakable) rock.GetComponent<AsteroidDamage>().Initialize(1e6f, law);
            Physics.SyncTransforms();
            return (rock, body);
        }

        private static Mesh SphereMesh()
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        // The test owns the tether and steps it as a harpoon mount would.
        private static Tether Pin(Ship enemy, HookTarget far, Rigidbody farBody)
        {
            var tether = new Tether(far, farBody.worldCenterOfMass, false,
                new HookTarget(enemy.Body, null, enemy), enemy.Body.worldCenterOfMass, false,
                new TetherSpec(50000f, 5000f, 36000f, 0f, 0f, 0f, 60f));
            enemy.Tethers.Bind(tether);
            return tether;
        }

        private static void StepPin(Ship enemy, ref Tether tether)
        {
            if (tether == null || tether.Step(Time.fixedDeltaTime) == TetherEnd.None) return;
            enemy.Tethers.Release(tether);
            tether = null;
        }

        private static float Bearing(Ship ship, Vector3 world)
        {
            var k = ship.Kinematics;
            return Vector2.Angle(k.Forward, GamePlane.WorldPointToPlane(world) - k.pos);
        }

        private static Faction Veil()
        {
            var veil = AssetDatabase.LoadAssetAtPath<Faction>(VeilPath);
            Assert.IsNotNull(veil, VeilPath);
            return veil;
        }

        private static WeaponComponent Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private T Track<T>(T item) where T : Object
        {
            _tracked.Add(item);
            return item;
        }
    }
}
#endif
