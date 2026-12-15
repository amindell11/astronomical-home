#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Weapons;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class RechargingAmmoPlayModeTests : PlayModeWorldFixture
    {
        private const string WeaponFolder = "Assets/Prefabs/Weapons";

        private Ship ship;

        public override void TearDown()
        {
            DestroyTestObject(ship);
            base.TearDown();
        }

        [Test]
        public void ReloadCommand_OnAHalfUsedRechargingWeapon_KeepsItsLoadedRounds()
        {
            ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            ship.Initialize(0, 0, Projectiles);
            var trigger = ship.Weapons.Arm(Projectiles);
            var recharging = RechargingWeapons().ToList();
            Assert.That(recharging, Is.Not.Empty, "test premise: some weapons recharge round by round");

            foreach (var weapon in recharging)
            {
                var ordnance = WeaponsController.SlotFor(weapon) == WeaponSlot.Secondary;
                ship.Reequip(ordnance ? ship.Weapons.PrimaryMountPrefab : weapon,
                    ordnance ? weapon : ship.Weapons.SecondaryMountPrefab);
                var rounds = (ordnance ? ship.Weapons.Secondary : ship.Weapons.Primary).GetComponent<Rounds>();
                rounds.ProcessFire();
                rounds.Tick(rounds.ReloadTime * 0.5f);

                trigger.Fire(WeaponsController.SlotFor(weapon), new WeaponCommand { reload = true });

                Assert.AreEqual(rounds.MaxAmmo - 1, rounds.AmmoCount, $"{weapon.name} threw away loaded rounds");
                Assert.AreEqual(0.5f, rounds.ReloadProgress, 0.001f, $"{weapon.name} lost its recharge progress");
            }
        }

        private static IEnumerable<WeaponComponent> RechargingWeapons()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { WeaponFolder }))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>(AssetDatabase.GUIDToAssetPath(guid));
                if (weapon && weapon.TryGetComponent(out Rounds rounds) && rounds.Refill != Rounds.RefillMode.Magazine)
                    yield return weapon;
            }
        }
    }
}
#endif
