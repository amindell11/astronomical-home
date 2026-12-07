using System.Reflection;
using Tests.Common;
using Combat.Projectiles;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public class GunRoleEditModeTests
    {
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string TurboLasersPath = "Assets/Prefabs/Weapons/TurboLasers.prefab";
        private const float Dt = 0.02f;

        [Test]
        public void Laser_AuthorsIntervalHeatAndDamage()
        {
            var lasers = Load<Lasers>(LasersPath);
            Assert.AreEqual(0.4f, lasers.GetComponent<Cooldown>().SecondsBetweenShots, 1e-4f);
            Assert.AreEqual(15f, lasers.Heat.HeatPerShot, 1e-4f);
            Assert.AreEqual(24f, lasers.Damage, 1e-4f);
        }

        [Test]
        public void Ripper_ReachesThirtyUnits_AndAiOpensFireInsideIt()
        {
            var slug = Load<Laser>("Assets/Prefabs/Weapons/Projectiles/RipperSlug.prefab");
            Assert.AreEqual(30f, slug.MaxDistance, 1e-4f);
            Assert.LessOrEqual(Load<Rippers>("Assets/Prefabs/Weapons/Rippers.prefab").FireRange, slug.MaxDistance);
        }

        [Test]
        public void TurboLaser_AuthorsFourDamageAndFortyReach()
        {
            var bolt = Load<Laser>("Assets/Prefabs/Weapons/Projectiles/TurboLaser.prefab");
            Assert.AreEqual(4f, bolt.Damage, 1e-4f);
            Assert.AreEqual(40f, bolt.MaxDistance, 1e-4f);
        }

        [Test]
        public void TurboLaser_HeldBurstSpinsUpThenOverheats_AndLocksOutUntilCold()
        {
            var turbo = Object.Instantiate(Load<Lasers>(TurboLasersPath).gameObject);
            try
            {
                var cooldown = turbo.GetComponent<Cooldown>();
                var heat = turbo.GetComponent<Heat>();
                typeof(Heat).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(heat, null);
                cooldown.Reset();
                heat.Reset();
                Assert.AreEqual(0.18f, cooldown.SecondsBetweenShots, 1e-4f, "starts cold");

                var maxSpin = 0f;
                for (var t = 0f; t < 5f && !heat.Overheated; t += Dt)
                {
                    if (cooldown.CanFire() && heat.CanFire())
                    {
                        cooldown.ProcessFire();
                        heat.ProcessFire();
                    }
                    cooldown.Tick(Dt);
                    heat.Tick(Dt);
                    maxSpin = Mathf.Max(maxSpin, cooldown.Spin);
                }

                Assert.IsTrue(heat.Overheated, "a held burst overheats");
                Assert.AreEqual(1f, maxSpin, 1e-4f, "the burst reaches full spin before it overheats");

                var lockout = 0f;
                while (!heat.CanFire() && lockout < 10f)
                {
                    cooldown.Tick(Dt);
                    heat.Tick(Dt);
                    lockout += Dt;
                }
                Assert.AreEqual(heat.MaxHeat / heat.EffectiveCoolingRate + heat.OverheatPenaltyTime,
                    lockout, 0.1f, "overheat lockout");
                Assert.AreEqual(0f, cooldown.Spin, 1e-4f, "spin wound down during the lockout");
            }
            finally
            {
                Object.DestroyImmediate(turbo);
            }
        }

        [Test]
        public void CanFire_SteadyReadyConditions_AllocatesNothing()
        {
            var lasers = Object.Instantiate(Load<Lasers>(LasersPath));
            try
            {
                Wake(lasers);
                Assert.IsTrue(lasers.GetComponent<Cooldown>().CanFire());
                Assert.IsTrue(lasers.GetComponent<Heat>().CanFire());
                var ready = true;
                Assert.AreEqual(0, AllocationProbe.LowestBatchCount(() => ready &= lasers.CanFire()),
                    "repeated ready checks must not allocate");
                Assert.IsTrue(ready);
            }
            finally
            {
                Object.DestroyImmediate(lasers.gameObject);
            }
        }

        [Test]
        public void CanFire_ShortCircuitsOnTheFirstBlockingCondition()
        {
            var host = new GameObject("CanFire short-circuit");
            host.SetActive(false);
            try
            {
                var lasers = Object.Instantiate(Load<Lasers>(LasersPath), host.transform);
                var probe = lasers.gameObject.AddComponent<CountingCondition>();
                host.SetActive(true);

                Wake(lasers);
                Assert.IsTrue(lasers.GetComponent<Cooldown>().CanFire());
                Assert.IsTrue(lasers.GetComponent<Heat>().CanFire());
                Assert.IsTrue(lasers.CanFire());
                Assert.AreEqual(1, probe.Calls, "the tail condition is in the walk when earlier ones allow fire");

                lasers.GetComponent<Cooldown>().ProcessFire();
                Assert.IsFalse(lasers.CanFire());
                Assert.AreEqual(1, probe.Calls, "a blocking cooldown skips later conditions");

                lasers.GetComponent<Cooldown>().Reset();
                var heat = lasers.GetComponent<Heat>();
                heat.Configure(100f, 100f, 0f, 0f, 0f);
                heat.ProcessFire();
                Assert.IsTrue(lasers.GetComponent<Cooldown>().CanFire());
                Assert.IsTrue(heat.Overheated);
                Assert.IsFalse(lasers.CanFire(), "a later blocking condition still fails the weapon");
                Assert.AreEqual(1, probe.Calls, "overheat stops the walk before the tail condition");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static void Wake(Lasers lasers) =>
            typeof(Lasers).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(lasers, null);

        private sealed class CountingCondition : WeaponCondition
        {
            public int Calls;

            public override bool CanFire()
            {
                Calls++;
                return true;
            }
        }

        private static T Load<T>(string path) where T : Component
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }
    }
}
