using Combat.Weapons.Conditions;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    [Category("Weapons")]
    public class CooldownSpinEditModeTests
    {
        private const float Dt = 0.02f;
        private const float FireRate = 0.075f;
        private const float ColdFireRate = 0.2f;
        private const float SpinUpTime = 1.5f;
        private const float SpinDownTime = 0.4f;

        private Cooldown cooldown;

        [SetUp]
        public void SetUp()
        {
            cooldown = new GameObject("CooldownSpin").AddComponent<Cooldown>();
            cooldown.Configure(FireRate, SpinUpTime, ColdFireRate, SpinDownTime);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cooldown.gameObject);

        [Test]
        public void HeldFire_RampsFromColdIntervalToFullSpin()
        {
            Assert.AreEqual(ColdFireRate, cooldown.SecondsBetweenShots, 1e-4f);

            for (var burst = 0; burst < 4; burst++)
            {
                Hold(0.3f);
                Idle(0.1f);
            }
            Assert.That(cooldown.SecondsBetweenShots, Is.GreaterThan(FireRate).And.LessThan(ColdFireRate),
                "short bursts wind the gun part way");

            Hold(1.6f);
            Assert.AreEqual(FireRate, cooldown.SecondsBetweenShots, 1e-4f, "held fire reaches the full rate");

            cooldown.Configure(FireRate);
            Assert.AreEqual(FireRate, cooldown.SecondsBetweenShots, 1e-4f, "a gun without spin-up starts there");
        }

        [Test]
        public void Release_WindsDownToCold()
        {
            Idle(3f);
            Assert.AreEqual(ColdFireRate, cooldown.SecondsBetweenShots, 1e-4f, "time without shots winds nothing up");

            Hold(1.6f);
            Idle(0.2f);
            Assert.That(cooldown.SecondsBetweenShots, Is.GreaterThan(FireRate).And.LessThan(ColdFireRate),
                "a short pause keeps some of the wind-up");

            Idle(0.3f);
            Assert.AreEqual(ColdFireRate, cooldown.SecondsBetweenShots, 1e-4f);
        }

        private void Hold(float seconds)
        {
            for (var i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                if (cooldown.CanFire()) cooldown.ProcessFire();
                cooldown.Tick(Dt);
            }
        }

        private void Idle(float seconds)
        {
            for (var i = 0; i < Mathf.RoundToInt(seconds / Dt); i++) cooldown.Tick(Dt);
        }
    }
}
