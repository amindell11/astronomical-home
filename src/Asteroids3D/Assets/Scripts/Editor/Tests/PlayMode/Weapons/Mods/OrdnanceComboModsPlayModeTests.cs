#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Combat.Weapons.Tells;
using Damage;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Mods;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons.Mods
{
    /// <summary>
    /// The ordnance and combo keys on shipped prefabs: an Asteroid Bomb charge rides the rock it hits,
    /// then shatters it into a ring of glowing shards; a Cable Scythe harpoon anchors on a rock and its
    /// taut cable cuts an enemy laid across it; Arrival Nova fits only with both the Scattergun and
    /// Blink carried, idles when either leaves, and a blink with a loaded Scattergun fires a full ring.
    /// </summary>
    [Category("Weapons")]
    public class OrdnanceComboModsPlayModeTests : PlayModeWorldFixture
    {
        private const string GrenadesPath = "Assets/Prefabs/Weapons/Grenades.prefab";
        private const string HarpoonsPath = "Assets/Prefabs/Weapons/Harpoons.prefab";
        private const string ScattergunPath = "Assets/Prefabs/Weapons/Scattergun.prefab";
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string VanguardDashPath = "Assets/Prefabs/Keystones/Vanguard_Dash.prefab";
        private const string KeysPath = "Assets/Settings/Weapons/Mods/Behaviours/";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";
        private const float RockScale = 2f;

        private readonly List<Object> made = new();

        public override void TearDown()
        {
            foreach (var item in made)
                if (item) Object.DestroyImmediate(item);
            made.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator AsteroidBomb_EmbedsInRock_ShattersItAndFiresRadialShards()
        {
            var shooter = SpawnCrimson(new Vector3(-20f, 0f, 0f), 0, Key<WeaponBehaviourMod>("AsteroidBomb"),
                secondary: TestAssets.Load<WeaponComponent>(GrenadesPath));
            var launcher = (Grenades)shooter.Weapons.Secondary;
            var rock = SpawnRock(Vector3.zero);
            yield return new WaitForFixedUpdate();

            var broken = false;
            rock.OnDestroyed += _ => broken = true;
            var center = GamePlane.WorldPointOnPlane(rock.transform.position);
            var radius = Mathf.Max(0.5f, rock.Damage.Radius);
            var charge = (Grenade)launcher.Fire(center, Projectiles);
            Assert.IsNotNull(charge, "the launcher fires");
            var shards = new List<(Color? tint, Vector3 at)>();
            charge.Spawned += (child, _) =>
            {
                var shard = child as Laser;
                if (shard) shards.Add((shard.Tint, shard.transform.position));
            };

            yield return Until(() => charge.EmbeddedInRock, 120, "the charge embeds in the rock it hits");
            Assert.IsFalse(broken, "the rock holds while the fuse burns");
            yield return Until(() => broken, 120, "the fuse shatters the rock");

            var serialized = new SerializedObject(launcher);
            var min = serialized.FindProperty("asteroidBombMinShards").intValue;
            var max = serialized.FindProperty("asteroidBombMaxShards").intValue;
            var tint = serialized.FindProperty("asteroidBombShardTint").colorValue;
            var expected = Mathf.RoundToInt(Mathf.Lerp(min, max, Mathf.InverseLerp(1.2f, 5.5f, radius)));
            Assert.AreEqual(expected, shards.Count, "the rock's size sets the shard count");
            Assert.IsTrue(shards.All(entry => entry.tint == tint), "every shard glows in the bomb's tint");

            var quadrants = new HashSet<int>();
            foreach (var (_, at) in shards)
            {
                var offset = GamePlane.WorldDirToPlane(at - center);
                Assert.Greater(offset.magnitude, 0.1f, "shards burst out around the rock, not from its centre");
                quadrants.Add((offset.x >= 0f ? 1 : 0) + (offset.y >= 0f ? 2 : 0));
            }
            Assert.AreEqual(4, quadrants.Count, "the shards ring the whole rock");
        }

        [UnityTest]
        public IEnumerator CableScythe_TautTetherSlicesEnemyShipCrossedByCable()
        {
            var shooter = SpawnCrimson(new Vector3(-30f, 0f, 0f), 0, Key<WeaponBehaviourMod>("CableScythe"),
                secondary: TestAssets.Load<WeaponComponent>(HarpoonsPath));
            var harpoons = (Harpoons)shooter.Weapons.Secondary;
            Assert.IsTrue(harpoons.HoldsCableScythe, "the bound ship hands the key to its harpoon");
            var enemy = SpawnCrimson(new Vector3(-15f, 30f, 0f), 1);
            if (enemy.Movement) enemy.Movement.enabled = false;
            var rock = SpawnRock(Vector3.zero);
            yield return new WaitForFixedUpdate();

            harpoons.Fire(GamePlane.WorldPointOnPlane(rock.transform.position), Projectiles);
            yield return Until(() => harpoons.ScytheActive, 160, "a hooked rock anchors the scythe cable");
            Assert.IsFalse(harpoons.HasPendingYank, "the scythe anchors instead of slinging past the rock");

            var dealt = new List<DamageInfo>();
            enemy.Damage.OnDamaged += applied => dealt.Add(applied.Info);
            var midpoint = GamePlane.WorldPointOnPlane((harpoons.Tether.PointA + harpoons.Tether.PointB) * 0.5f);
            enemy.Rigidbody.linearVelocity = Vector3.zero;
            enemy.Rigidbody.position = midpoint;
            enemy.transform.position = midpoint;
            Physics.SyncTransforms();
            var rockHealth = rock.Damage.Health;

            for (var i = 0; i < 10 && harpoons.ScytheActive; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsNotEmpty(dealt, "the cable cuts the enemy lying across it");
            Assert.IsTrue(dealt.All(hit => hit.Kind == DamageKind.Laser && hit.Attacker == shooter),
                "the cut is the shooter's plasma");
            Assert.AreEqual(rockHealth, rock.Damage.Health, "the anchor rock is never cut");
        }

        [Test]
        public void ArrivalNova_FitsOnlyWithBothParts_AndIdlesWhenTheScattergunLeaves()
        {
            var scattergun = TestAssets.Load<WeaponComponent>(ScattergunPath);
            var lasers = TestAssets.Load<WeaponComponent>(LasersPath);
            var nova = Key<ComboMod>("ArrivalNova");
            var ship = SpawnCrimson(Vector3.zero, 0, nova, primary: scattergun);

            Assert.IsTrue(nova.Fits(ship), "the Scattergun and Blink together");
            Assert.AreEqual($"{ship.Weapons.Primary.DisplayName} + Blink", nova.Landing(ship));
            Assert.IsTrue(ship.Weapons.Primary.Behaviours.Holds(nova) && ship.Keystone.Behaviours.Holds(nova),
                "both parts hold the key");

            var wrongKit = Made(ScriptableObject.CreateInstance<ComboMod>());
            wrongKit.Configure("Wrong kit", "effect", new[] { scattergun },
                new[] { TestAssets.Load<Keystone>(VanguardDashPath) });
            Assert.IsFalse(wrongKit.Fits(ship), "the Scattergun alone does not fit");

            ship.Reequip(lasers, ship.Weapons.SecondaryMountPrefab);
            Assert.IsFalse(nova.Fits(ship), "Blink alone does not fit");
            Assert.IsFalse(ship.Weapons.Primary.Behaviours.Holds(nova), "the lasers never take it");
            Assert.IsFalse(ship.Keystone.Behaviours.Holds(nova), "the swap idles it on Blink at once");

            ship.Reequip(scattergun, ship.Weapons.SecondaryMountPrefab);
            Assert.IsTrue(ship.Weapons.Primary.Behaviours.Holds(nova) && ship.Keystone.Behaviours.Holds(nova),
                "bringing the Scattergun back wakes it");
        }

        [UnityTest]
        public IEnumerator ArrivalNova_BlinkWithLoadedScattergunFires360Starburst()
        {
            var ship = SpawnCrimson(Vector3.zero, 0, Key<ComboMod>("ArrivalNova"),
                primary: TestAssets.Load<WeaponComponent>(ScattergunPath));
            var gun = (Scatterguns)ship.Weapons.Primary;
            var tell = gun.GetComponent<ArrivalNovaTell>();
            Assert.IsNotNull(tell, "the Scattergun carries the nova's tell");
            var pellets = new SerializedObject(gun).FindProperty("arrivalNovaPellets").intValue;
            var shells = gun.Rounds.AmmoCount;
            yield return new WaitForFixedUpdate();

            Vector3? burst = null;
            gun.ArrivalNovaFired += at => burst = at;
            var start = GamePlane.WorldPointToPlane(ship.Rigidbody.position);
            ship.Movement.Drive(new FlightInput { keystone = 1f, abilityTarget = start + new Vector2(10f, 0f) });
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(burst.HasValue, "the blink's arrival fires the nova");
            var arrival = burst.Value;
            Assert.Greater(GamePlane.WorldPointToPlane(arrival).x - start.x, 5f, "from where the blink landed");
            Assert.AreEqual(shells - 1, gun.Rounds.AmmoCount, "the burst spends one shell");

            var ring = Object.FindObjectsByType<Pellet>(FindObjectsSortMode.None)
                .Where(pellet => Vector3.Distance(pellet.transform.position, arrival) < 4f)
                .ToList();
            Assert.AreEqual(pellets, ring.Count, "every pellet of the starburst leaves");
            var headings = ring
                .Select(pellet => GamePlane.WorldDirToPlane(pellet.GetComponent<Rigidbody>().linearVelocity))
                .Select(v => Mathf.Repeat(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 360f))
                .OrderBy(angle => angle)
                .ToList();
            var widestGap = headings.Zip(headings.Skip(1), (a, b) => b - a)
                .Append(headings[0] + 360f - headings[headings.Count - 1])
                .Max();
            Assert.Less(widestGap, 360f / pellets * 2f, "the pellets fan all the way round");

            yield return null;
            Assert.IsTrue(tell.RingVisible, "the shock ring shows on arrival");
        }

        private Ship SpawnCrimson(Vector3 at, int team, LullMod pick = null, WeaponComponent primary = null,
            WeaponComponent secondary = null)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            made.Add(ship.gameObject);
            ship.Initialize(team, 0, Projectiles);
            ship.Reequip(primary ? primary : ship.Weapons.PrimaryMountPrefab,
                secondary ? secondary : ship.Weapons.SecondaryMountPrefab);
            var stack = new LullModStack();
            if (pick) stack.Add(pick);
            ship.BindMods(stack);
            Physics.SyncTransforms();
            return ship;
        }

        private static T Key<T>(string name) where T : BehaviourMod => TestAssets.Load<T>($"{KeysPath}{name}.asset");

        private T Made<T>(T item) where T : Object
        {
            made.Add(item);
            return item;
        }

        private AsteroidController SpawnRock(Vector3 at)
        {
            var settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var holder = new GameObject("Asteroid spawner");
            made.Add(holder);
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings",
                AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath));
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));
            var info = settings.meshInfos[0];
            var attributes = new AsteroidAttributes(info, 0,
                info.cachedVolume * RockScale * RockScale * RockScale * settings.density, RockScale, Vector3.zero, Vector3.zero);
            var rock = spawner.Spawn(new Pose(at, Quaternion.identity), attributes, 713);
            Physics.SyncTransforms();
            return rock;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static IEnumerator Until(System.Func<bool> done, int maxSteps, string label)
        {
            for (var i = 0; i < maxSteps && !done(); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(done(), label);
        }
    }
}
#endif
