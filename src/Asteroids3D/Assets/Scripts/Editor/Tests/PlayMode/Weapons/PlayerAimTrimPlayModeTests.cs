#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class PlayerAimTrimPlayModeTests : PlayModeWorldFixture
    {
        private Ship ship;

        public override void TearDown()
        {
            if (ship) Object.Destroy(ship.gameObject);
            ship = null;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator PlayerLasers_TrimOntoACursorJustOffTheNose_AndNoFurtherThanTheLimit()
        {
            Spawn(player: true);
            var gun = ship.Weapons.Primary;
            Assert.IsNotNull(gun, "Crimson carries a primary");

            var near = Aim(gun, AimTrim.MaxDegrees * 0.6f);
            Fire(near);
            AssertTravel(gun, near, 0f, 0.15f);

            Projectiles.ReturnAllToPool();
            gun.Reset();
            var wide = Aim(gun, AimTrim.MaxDegrees + 8f);
            Fire(wide);
            AssertTravel(gun, wide, 8f, 0.25f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AiLasers_DoNotApplyPlayerAimTrim()
        {
            Spawn(player: false);
            var gun = ship.Weapons.Primary;
            Assert.IsNotNull(gun, "Crimson carries a primary");
            Assert.IsFalse(ship.Flight && ship.Flight.IsPlayer, "test premise: this hull is not player-commanded");

            var aim = Aim(gun, 1f);
            Fire(aim);
            var bolts = LiveBolts();
            Assert.IsNotEmpty(bolts, "the primary launched a bolt");
            foreach (var bolt in bolts)
            {
                var travel = GamePlane.WorldDirOnPlane(bolt.GetComponent<Rigidbody>().linearVelocity);
                Assert.That(Vector3.Angle(travel, gun.FireDirection), Is.LessThan(0.15f));
                Assert.That(Vector3.Angle(travel, GamePlane.WorldDirOnPlane(aim - gun.FireOrigin)), Is.EqualTo(1f).Within(0.15f));
            }
            yield return null;
        }

        private void Spawn(bool player)
        {
            ship = Factory.CreateShip(TestAssets.LoadCrimsonPrefab(), player ? TestAssets.LoadPlayerPilot() : null,
                team: 0, decisionSeed: 0, projectiles: Projectiles, position: Vector3.zero, rotation: GamePlane.Rotation);
            if (ship.Flight) ship.Flight.enabled = false;
        }

        private static Vector3 Aim(Combat.Weapons.WeaponComponent gun, float degrees) =>
            gun.FireOrigin + Quaternion.AngleAxis(degrees, GamePlane.Normal) * gun.FireDirection * 40f;

        private void Fire(Vector3 target) =>
            ship.Weapons.Arm(Projectiles).Fire(WeaponSlot.Primary, new WeaponCommand { held = true, pressed = true, targetPoint = target });

        private void AssertTravel(Combat.Weapons.WeaponComponent gun, Vector3 aim, float degreesOffCursor, float tolerance)
        {
            var bolts = LiveBolts();
            Assert.IsNotEmpty(bolts, "the primary launched a bolt");
            var cursor = GamePlane.WorldDirOnPlane(aim - gun.FireOrigin);
            foreach (var bolt in bolts)
            {
                var travel = GamePlane.WorldDirOnPlane(bolt.GetComponent<Rigidbody>().linearVelocity);
                Assert.That(Vector3.Angle(travel, cursor), Is.EqualTo(degreesOffCursor).Within(tolerance));
            }
        }

        private List<Laser> LiveBolts()
        {
            var bolts = new List<Laser>();
            Projectiles.ForEachLive(item =>
            {
                var laser = item as Laser;
                if (laser) bolts.Add(laser);
            });
            return bolts;
        }
    }
}
#endif
