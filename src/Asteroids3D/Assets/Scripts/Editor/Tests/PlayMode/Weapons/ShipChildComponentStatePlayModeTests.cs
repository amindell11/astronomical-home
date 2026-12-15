using System.Collections;
using NUnit.Framework;
using Ships;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons
{
    [Category("Ships")]
    public class ShipChildComponentStatePlayModeTests : PlayModeWorldFixture
    {
        private Ship testShip;
        private Ship enemyShip;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();

#if UNITY_EDITOR
            var shipPrefab = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"); // Vanguard has UI components
            var flightPrefab = TestAssets.LoadTestPilotMpc();

            Assert.IsNotNull(shipPrefab, "Vanguard prefab failed to load");
            Assert.IsNotNull(flightPrefab, "TestPilotMPC prefab failed to load");

            testShip = ShipTestFactory.CreateShip(shipPrefab, flightPrefab, Projectiles, team: 0);
            Assert.IsNotNull(testShip, "Test ship failed to instantiate");
            Assert.IsNotNull(testShip.Weapons, "Test ship should be armed (WeaponsController present)");

            enemyShip = ShipTestFactory.CreateDefaultShipAt(
                new Vector3(10, 0, 0),
                Quaternion.identity,
                Projectiles,
                team: 1);
            Assert.IsNotNull(enemyShip, "Enemy ship failed to instantiate");
#else
            Assert.Ignore("ShipChildComponentStatePlayModeTests requires Unity Editor assets.");
#endif
        }

        [TearDown]
        public override void TearDown()
        {
            ShipTestFactory.DestroyShip(testShip);
            ShipTestFactory.DestroyShip(enemyShip);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator AfterShipReset_PrimaryWeaponCanFire()
        {
            yield return null;

            var weapons = testShip.Weapons;
            var shots = 0;
            weapons.Primary.OnFire += () => shots++;
            for (var life = 1; life <= 2; life++)
            {
                TestDamage.Kill(testShip, enemyShip);
                yield return null;
                Assert.IsFalse(testShip.gameObject.activeSelf, "A dead ship leaves play.");

                testShip.ResetShip();
                var before = shots;
                weapons.Arm(Projectiles).Fire(Ships.Command.WeaponSlot.Primary,
                    new Combat.Weapons.WeaponCommand { pressed = true, held = true });
                Assert.Greater(shots, before, $"The primary fires after reset {life}.");
                yield return null;
            }
        }
    }
}
