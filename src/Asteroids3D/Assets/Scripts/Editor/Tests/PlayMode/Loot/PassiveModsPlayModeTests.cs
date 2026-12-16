#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using Damage;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Mods;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Loot
{
    /// <summary>
    /// The passives on shipped prefabs and keys: a Backstab holder's rear hit pops its word, a rock a Shrapnel rocks
    /// holder breaks throws its fragments away from it, armed against other ships, a Turret holder's guns swing to the
    /// aim point while its hull turns slower, until the run's mods clear, a Lie in wait holder hides beside a heavy
    /// rock until it thrusts or the rock drifts away, and a Duck and load holder's guns cool faster while nothing
    /// sights it.
    /// </summary>
    [Category("Ships")]
    public class PassiveModsPlayModeTests : PlayModeWorldFixture
    {
        private const string BackstabPath = "Assets/Settings/Ships/Passives/Backstab.asset";
        private const string ShrapnelPath = "Assets/Settings/Ships/Passives/ShrapnelRocks.asset";
        private const string TurretPath = "Assets/Settings/Ships/Passives/Turret.asset";
        private const string LieInWaitPath = "Assets/Settings/Ships/Passives/LieInWait.asset";
        private const string DuckAndLoadPath = "Assets/Settings/Ships/Passives/DuckAndLoad.asset";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";
        private const float Scale = 2f;

        private readonly List<Object> made = new();

        public override void TearDown()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
            base.TearDown();
        }

        private Ship SpawnCrimson(Vector3 position, params LullMod[] picks)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), position, GamePlane.Rotation);
            made.Add(ship.gameObject);
            ship.Initialize(0, 0, Projectiles);
            var stack = new LullModStack();
            ship.BindMods(stack);
            foreach (var pick in picks) stack.Add(pick);
            return ship;
        }

        [Test]
        public void TheShippedBackstab_ReachesTheShip_AndPopsItsWordOnARearHit()
        {
            var attacker = SpawnCrimson(new Vector3(0f, -40f, 0f), TestAssets.Load<PassiveMod>(BackstabPath));
            var victim = SpawnCrimson(Vector3.zero);
            var words = 0;
            attacker.Words.Raised += (_, _) => words++;

            void Hit(Vector3 point) => victim.Damage.TakeDamage(
                new DamageInfo(10f, DamageKind.Laser, attacker.Id, 0.1f, Vector3.zero, point, attacker: attacker));

            Hit(victim.transform.position + victim.transform.up * 2f);
            Assert.AreEqual(0, words, "a front hit pops nothing");
            Hit(victim.transform.position - victim.transform.up * 2f);
            Assert.AreEqual(1, words, "a rear hit pops the word on the attacker");
        }

        [UnityTest]
        public IEnumerator ARockAShrapnelHolderBreaks_ThrowsItsFragmentsAwayFromIt()
        {
            var thrower = SpawnCrimson(new Vector3(-60f, 0f, 0f), TestAssets.Load<PassiveMod>(ShrapnelPath));
            var plain = SpawnCrimson(new Vector3(-60f, 80f, 0f));
            var enemy = SpawnCrimson(new Vector3(0f, -80f, 0f));
            Assert.IsTrue(thrower.ShrapnelRocks.Held && !plain.ShrapnelRocks.Held);

            var spawner = NewSpawner(out var settings);
            var info = settings.meshInfos[0];
            var attributes = new AsteroidAttributes(info, 0, info.cachedVolume * Scale * Scale * Scale * settings.density,
                Scale, Vector3.zero, Vector3.zero);
            var thrown = spawner.Spawn(new Pose(Vector3.zero, Quaternion.identity), attributes, 713);
            var ordinary = spawner.Spawn(new Pose(new Vector3(0f, 80f, 0f), Quaternion.identity), attributes, 713);
            yield return null;

            var thrownFragments = Shatter(spawner, thrown, thrower);
            var ordinaryFragments = Shatter(spawner, ordinary, plain);
            for (var frame = 0; frame < 20; frame++) yield return null;

            Assert.IsNotEmpty(thrownFragments, "the rock broke into fragments");
            var thrownAway = thrownFragments.Average(fragment => fragment.Rb.linearVelocity.x);
            var ordinaryAway = ordinaryFragments.Average(fragment => fragment.Rb.linearVelocity.x);
            Debug.Log($"[Shrapnel] mean speed away from the breaker: thrown {thrownAway:F2} m/s, ordinary {ordinaryAway:F2} m/s");
            Assert.Greater(thrownAway, ordinaryAway + 6f, "shrapnel flies away from its thrower");

            var trail = thrownFragments[0].GetComponentInChildren<TrailRenderer>(true);
            Assert.That(trail, Is.Not.Null);
            Assert.That(trail.enabled && trail.emitting, Is.True);
            var visual = thrownFragments[0].GetComponent<Asteroids.Visual.AsteroidVisual>();
            visual.ApplyPresentation(false);
            Assert.That(trail.emitting || trail.enabled, Is.False);
            Assert.That(trail.positionCount, Is.Zero);
            var fragmentDamage = thrownFragments[0].Damage;
            Assert.Greater(fragmentDamage.DamageTo(enemy.Damage, 10f), fragmentDamage.DamageTo(thrower.Damage, 10f),
                "a thrown fragment hits an enemy harder than its thrower");
            Assert.AreEqual(ordinaryFragments[0].Damage.DamageTo(enemy.Damage, 10f), fragmentDamage.DamageTo(thrower.Damage, 10f),
                1e-4f, "an ordinary fragment hits like a thrown one hits its thrower");
        }

        [UnityTest]
        public IEnumerator ATurretHolder_AimsItsGunsAtTheAimPoint_AndTurnsSlower()
        {
            var turret = SpawnCrimson(new Vector3(0f, -40f, 0f), TestAssets.Load<PassiveMod>(TurretPath));
            var plain = SpawnCrimson(new Vector3(0f, 40f, 0f));
            Assert.Less(turret.MaxYawRate, plain.MaxYawRate, "the hull turns slower");
            Assert.Greater(turret.Stats.reverseForce, plain.Stats.reverseForce, "reverse thrust is stronger");

            var plainFacing = plain.Weapons.Primary.FireDirection;
            var turretNose = turret.Weapons.Primary.FireDirection;
            var aside = GamePlane.Right * 30f;
            Aim(turret, turret.transform.position + aside);
            Aim(plain, plain.transform.position + aside);
            yield return null;

            var gun = turret.Weapons.Primary;
            var toAim = GamePlane.WorldDirOnPlane(turret.transform.position + aside - gun.FireOrigin);
            Assert.Less(Vector3.Angle(gun.FireDirection, toAim), 1f, "the Turret's guns point at the aim point");
            Assert.Less(Vector3.Angle(plain.Weapons.Primary.FireDirection, plainFacing), 1f, "a plain ship's guns keep to the nose");

            turret.Mods.Clear();
            Aim(turret, turret.transform.position + aside);
            yield return null;
            Assert.Less(Vector3.Angle(turret.Weapons.Primary.FireDirection, turretNose), 1f,
                "once the run's mods clear, the guns return to the nose");
            Assert.AreEqual(plain.MaxYawRate, turret.MaxYawRate, 1e-3f, "and the hull turns at its own rate");
        }

        private void Aim(Ship ship, Vector3 point) =>
            ship.Weapons.Arm(Projectiles).Fire(WeaponSlot.Primary, new WeaponCommand { targetPoint = point });

        [UnityTest]
        public IEnumerator ALieInWaitHolder_HidesBesideAHeavyRock_UntilTheRockLeavesOrTheShipThrusts()
        {
            var ship = SpawnCrimson(Vector3.zero, TestAssets.Load<PassiveMod>(LieInWaitPath));
            var spawner = NewSpawner(out var settings);
            var info = settings.meshInfos[0];
            var attributes = new AsteroidAttributes(info, 0, info.cachedVolume * Scale * Scale * Scale * settings.density,
                Scale, Vector3.zero, Vector3.zero);
            var beside = ship.transform.position + GamePlane.Right *
                (ship.ShipRadius + info.colliderMesh.bounds.extents.x * Scale + ship.LieInWaitReach * 0.5f);
            var rock = spawner.Spawn(new Pose(beside, Quaternion.identity), attributes, 713);
            var heavy = rock.Rb.mass;
            yield return null;

            var start = Time.time;
            yield return Concealed(ship, true, "held still beside a heavy rock, the ship hides");
            var delay = Time.time - start;

            rock.UpdateKinematics(GamePlane.Right * 5f, Vector3.zero);
            yield return Concealed(ship, false, "the ship shows when the rock drifts away");

            rock.UpdateKinematics(Vector3.zero, Vector3.zero);
            rock.transform.position = beside;
            rock.Rb.mass = ship.Body.mass;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(delay * 1.5f);
            Assert.IsFalse(ship.Lock.IsConcealed, "a light rock hides nothing");

            rock.Rb.mass = heavy;
            start = Time.time;
            yield return Concealed(ship, true, "the ship can hide again");
            Assert.Greater(Time.time - start, delay * 0.8f, "returning cover does not skip the wait");

            ship.Movement.Drive(new FlightInput { thrust = 1f });
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(ship.Lock.IsConcealed, "thrusting shows the ship");
        }

        private static IEnumerator Concealed(Ship ship, bool concealed, string what) =>
            AsyncAssert.WaitUntil(() => ship.Lock.IsConcealed == concealed, 10f, what);

        [Test]
        public void DuckAndLoad_FitsStealthOrLieInWait()
        {
            var duck = TestAssets.Load<PassiveMod>(DuckAndLoadPath);
            var nightshade = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Nightshade.prefab");
            var vanguard = Object.Instantiate(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"));
            made.Add(vanguard.gameObject);
            vanguard.Initialize(0, 0, Projectiles);
            Assert.That(duck.Fits(nightshade), Is.True);
            Assert.That(duck.Fits(vanguard), Is.False);
            vanguard.Behaviours.Set(new[] { TestAssets.Load<PassiveMod>(LieInWaitPath) });
            Assert.That(duck.Fits(vanguard), Is.True);
        }

        [UnityTest]
        public IEnumerator ADuckAndLoadHolder_CoolsFaster_WhileNothingSightsIt()
        {
            var ship = SpawnCrimson(Vector3.zero, TestAssets.Load<PassiveMod>(LieInWaitPath), TestAssets.Load<PassiveMod>(DuckAndLoadPath));
            Assert.IsTrue(ship.DuckAndLoad.Held, "the shipped key reaches the prefab's Duck and load");
            var heat = ship.Weapons.Primary.GetComponent<Heat>();
            Assert.IsTrue(heat, "the Crimson's primary runs on heat");

            for (var shot = 0; shot < 3; shot++) heat.ProcessFire();
            var start = Time.time;
            while (Time.time - start < 0.8f) yield return null;
            var unseen = heat.CurrentHeat;

            heat.Reset();
            for (var shot = 0; shot < 3; shot++) heat.ProcessFire();
            start = Time.time;
            while (Time.time - start < 0.8f)
            {
                ship.Lock.NoteSighted(Time.time);
                yield return null;
            }
            var seen = heat.CurrentHeat;

            Debug.Log($"[DuckAndLoad] heat after 0.8 s: unseen {unseen:F1}, sighted {seen:F1}");
            Assert.Greater(seen, 0f, "sighted, the gun cools at its own rate");
            Assert.Less(unseen, seen - 15f, "unseen, the gun cools much faster");
        }

        private static List<AsteroidController> Shatter(AsteroidSpawner spawner, AsteroidController rock, Ship breaker)
        {
            var fragments = new List<AsteroidController>();
            spawner.OnFragmentSpawned += fragments.Add;
            rock.Damage.TakeDamage(new DamageInfo(rock.Damage.MaxHealth + 1, DamageKind.Laser, breaker.Id, 2f,
                new Vector3(0f, 4f, 0f), rock.transform.position, attacker: breaker));
            spawner.OnFragmentSpawned -= fragments.Add;
            return fragments;
        }

        private AsteroidSpawner NewSpawner(out AsteroidSpawnSettings settings)
        {
            settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var holder = new GameObject("Asteroid spawner");
            made.Add(holder);
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings",
                AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath));
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));
            return spawner;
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
