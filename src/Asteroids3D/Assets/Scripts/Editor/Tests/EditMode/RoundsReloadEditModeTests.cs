using NUnit.Framework;
using UnityEngine;
using Combat.Weapons.Conditions;

namespace Tests.EditMode
{
    [Category("Weapons")]
    public class RoundsReloadEditModeTests
    {
        private GameObject go;
        private Rounds rounds;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("RoundsTest");
            rounds = go.AddComponent<Rounds>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
        }

        private void FireUntilEmpty()
        {
            while (rounds.AmmoCount > 0)
                rounds.ProcessFire();
        }

        [TestCase(Rounds.RefillMode.Magazine, 0f, 0, 0.5f, 2, 0f, 2)]
        [TestCase(Rounds.RefillMode.PerRound, 0.5f, 1, 0.5f, 2, 0f, 2)]
        [TestCase(Rounds.RefillMode.Sequential, 0.5f, 1, 0f, 1, 0.5f, 2)]
        public void TwoShotsASecondApart_ComeBackTheWayTheRefillModeSays(Rounds.RefillMode refill,
            float progressAtOne, int ammoAtTwo, float progressAtTwo, int ammoAtThree, float progressAtThree, int ammoAtFour)
        {
            rounds.Configure(maxAmmo: 2, reloadTime: 2f, refill);
            var started = 0;
            var completed = 0;
            var notified = -1;
            rounds.OnReloadStarted += () => started++;
            rounds.OnReloadCompleted += () => completed++;
            rounds.OnAmmoCountChanged += ammo => notified = ammo;

            void AfterASecond(int ammo, float progress)
            {
                rounds.Tick(1f);
                Assert.AreEqual(ammo, rounds.AmmoCount);
                Assert.AreEqual(ammo, notified, "the HUD hears every change");
                Assert.AreEqual(progress, rounds.ReloadProgress, 0.0001f);
                Assert.AreEqual(ammo > 0, rounds.CanFire());
                Assert.AreEqual(ammo < 2, rounds.IsReloading);
                Assert.AreEqual(ammo < 2 ? 0 : 1, completed, "completion is announced once, when the last round is back");
            }

            rounds.ProcessFire();
            Assert.AreEqual(refill != Rounds.RefillMode.Magazine, rounds.IsReloading,
                "a magazine waits until it is empty; the others recharge from the first shot");
            Assert.IsTrue(rounds.CanFire());
            rounds.Tick(1f);
            rounds.ProcessFire();
            Assert.IsFalse(rounds.CanFire());
            Assert.AreEqual(progressAtOne, rounds.ReloadProgress, 0.0001f);

            AfterASecond(ammoAtTwo, progressAtTwo);
            AfterASecond(ammoAtThree, progressAtThree);
            AfterASecond(ammoAtFour, 0f);
            Assert.AreEqual(1, started, "one recharge, announced once");
        }

        [Test]
        public void Reload_PartialMagazine_DumpsRoundsAndRefillsAfterReloadTime()
        {
            rounds.Configure(maxAmmo: 3, reloadTime: 1f);
            rounds.ProcessFire();

            rounds.Reload();

            Assert.IsTrue(rounds.IsReloading);
            Assert.AreEqual(0, rounds.AmmoCount, "the rounds left are dumped");
            Assert.IsFalse(rounds.CanFire());

            rounds.Tick(1.1f);
            Assert.IsFalse(rounds.IsReloading);
            Assert.AreEqual(3, rounds.AmmoCount);
        }

        [Test]
        public void Reload_FullMagazine_DoesNothing()
        {
            rounds.Configure(maxAmmo: 3, reloadTime: 1f);

            rounds.Reload();

            Assert.IsFalse(rounds.IsReloading);
            Assert.AreEqual(3, rounds.AmmoCount);
        }

        [TestCase(Rounds.RefillMode.PerRound)]
        [TestCase(Rounds.RefillMode.Sequential)]
        public void Reload_WhileRoundsRecharge_KeepsTheRoundsLeftAndTheProgress(Rounds.RefillMode refill)
        {
            rounds.Configure(maxAmmo: 3, reloadTime: 1f, refill);
            rounds.ProcessFire();
            rounds.Tick(0.5f);

            rounds.Reload();

            Assert.AreEqual(2, rounds.AmmoCount, "the loaded rounds stay");
            Assert.AreEqual(0.5f, rounds.ReloadProgress, 0.0001f);
            rounds.Tick(0.5f);
            Assert.AreEqual(3, rounds.AmmoCount, "the spent round still returns on time");
        }

        [Test]
        public void Reset_RefillsAndForgetsTheRecharge([Values] Rounds.RefillMode refill)
        {
            rounds.Configure(maxAmmo: 2, reloadTime: 10f, refill);
            FireUntilEmpty();
            rounds.Tick(5f);

            rounds.Reset();

            Assert.IsFalse(rounds.IsReloading);
            Assert.AreEqual(2, rounds.AmmoCount);
            FireUntilEmpty();
            rounds.Tick(5f);
            Assert.AreEqual(0, rounds.AmmoCount, "time waited before the reset does not count");
            Assert.AreEqual(0.5f, rounds.ReloadProgress, 0.0001f);
            rounds.Tick(20f);
            Assert.AreEqual(2, rounds.AmmoCount, "rounds owed before the reset do not come back as extras");
        }

        [Test]
        public void Sequential_FiringDuringRecharge_PreservesProgressTowardNextRound()
        {
            rounds.Configure(2, 10f, Rounds.RefillMode.Sequential);
            FireUntilEmpty();
            rounds.Tick(15f);
            Assert.That(rounds.AmmoCount, Is.EqualTo(1));
            rounds.ProcessFire();
            Assert.That(rounds.ReloadProgress, Is.EqualTo(.5f));
            Assert.That(rounds.RoundProgress(0), Is.EqualTo(.5f));
            Assert.That(rounds.RoundProgress(1), Is.Zero);
            rounds.Tick(5f);
            Assert.That(rounds.AmmoCount, Is.EqualTo(1));
            Assert.That(rounds.ReloadProgress, Is.Zero);
        }

        [TestCase(Rounds.RefillMode.PerRound)]
        [TestCase(Rounds.RefillMode.Sequential)]
        public void FullCapacity_DiscardsExtraTime_AndIdleDoesNotBankRecharge(Rounds.RefillMode refill)
        {
            rounds.Configure(2, 10f, refill);
            FireUntilEmpty();
            rounds.Tick(25f);
            Assert.That(rounds.AmmoCount, Is.EqualTo(2));
            rounds.Tick(60f);
            rounds.ProcessFire();
            Assert.That(rounds.ReloadProgress, Is.Zero);
            rounds.Tick(9f);
            Assert.That(rounds.AmmoCount, Is.EqualTo(1));
            rounds.Tick(1f);
            Assert.That(rounds.AmmoCount, Is.EqualTo(2));
        }
    }
}
