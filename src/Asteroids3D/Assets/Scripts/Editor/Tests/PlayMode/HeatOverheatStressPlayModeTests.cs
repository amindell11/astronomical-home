using System.Collections;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Combat.Weapons.Conditions;

namespace Tests.PlayMode
{
    /// <summary>Thin smoke: overheat and recovery through the real fire path; detailed heat logic is pinned in Tests.EditMode/HeatEditModeTests.</summary>
    [Category("Weapons")]
    public class HeatOverheatStressPlayModeTests : PlayModeWorldFixture
    {
        private Ship ship;
        private Ship combatShip;
        private Flight flightPrefab;
        private Heat primaryHeat;
        private float savedTimeScale;
        private float savedCaptureDelta;

        private sealed class ContinuousFireFlight : Flight
        {
            public bool enablePrimaryFire = true;
            private IWeapons weapons;

            public override void Initialize(in ShipControl control) => weapons = control.WeaponActuator;

            private void FixedUpdate() =>
                weapons?.Fire(WeaponSlot.Primary, new WeaponCommand { pressed = enablePrimaryFire, held = enablePrimaryFire });
        }

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            savedTimeScale = Time.timeScale;
            savedCaptureDelta = Time.captureDeltaTime;
            // One Update per fixed step, so Update-ticked heat cools in step with the trigger.
            Time.timeScale = 1f;
            Time.captureDeltaTime = Time.fixedDeltaTime;

#if UNITY_EDITOR
            var shipPrefab = TestAssets.LoadCrimsonPrefab();

            Assert.IsNotNull(shipPrefab, "Crimson prefab failed to load");

            flightPrefab = new GameObject("ContinuousFireFlightPrefab").AddComponent<ContinuousFireFlight>();
            ship = Factory.CreateShip(shipPrefab, flightPrefab, team: 0, decisionSeed: 0, projectiles: Projectiles,
                                      position: Vector3.zero, rotation: Quaternion.identity);
            combatShip = ship;

            Assert.IsNotNull(combatShip.Weapons, "Ship must be armed (WeaponsController present)");
            Assert.IsNotNull(combatShip.Weapons?.Primary, "Primary weapon not instantiated");

            primaryHeat = combatShip.Weapons.Primary.GetComponent<Heat>();
            Assert.IsNotNull(primaryHeat, "Heat component missing on primary weapon");
#else
            Assert.Ignore("HeatOverheatStressPlayModeTests requires Unity Editor assets.");
#endif
        }

        [TearDown]
        public override void TearDown()
        {
            if (flightPrefab != null)
                DestroyTestObject(flightPrefab.gameObject);

            ShipTestFactory.DestroyShip(ship);
            Time.timeScale = savedTimeScale;
            Time.captureDeltaTime = savedCaptureDelta;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Weapon_OverheatsThenRecovers_ThroughRealFireFlow()
        {
            var flight = ship.Flight as ContinuousFireFlight;
            Assert.IsNotNull(flight, "Flight cast failed");
            var weaponGo = combatShip.Weapons.Primary.gameObject;

            flight.enablePrimaryFire = true;
            var elapsed = 0f;
            while (!primaryHeat.Overheated && elapsed < 10f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                Assert.IsTrue(weaponGo.activeSelf, $"Primary weapon GameObject deactivated during fire at t={elapsed:F2}s");
            }
            Assert.IsTrue(primaryHeat.Overheated, "Weapon should overheat under continuous fire");

            flight.enablePrimaryFire = false;
            elapsed = 0f;
            while (primaryHeat.Overheated && elapsed < 10f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }
            Assert.IsFalse(primaryHeat.Overheated, "Weapon should recover after firing stops (not stuck overheated)");
            Assert.IsTrue(weaponGo.activeSelf, "Primary weapon GameObject should remain active after recovery");
        }
    }
}
