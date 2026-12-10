#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Damage;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using NUnit.Framework;
using Ships;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons.Mods
{
    [Category("Weapons")]
    public sealed class WeaponReworkPlayModeTests : PlayModeWorldFixture
    {
        private readonly List<GameObject> spawned = new();

        public override void TearDown()
        {
            Projectiles.ReturnAllToPool();
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        private Ship ShipAt(Vector3 at, int team)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(team, 0, Projectiles);
            return ship;
        }

        private T Mount<T>(Ship ship, string weapon, string key) where T : WeaponComponent
        {
            ship.Reequip(TestAssets.Load<T>($"Assets/Prefabs/Weapons/{weapon}.prefab"), null);
            var gun = (T)ship.Weapons.Primary;
            gun.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(
                $"Assets/Settings/Weapons/Mods/Behaviours/{key}.asset") });
            return gun;
        }

        private static Vector3 Ahead(WeaponComponent gun) => gun.FireOrigin + gun.FireDirection * 10f;

        private List<T> Live<T>() where T : MonoBehaviour
        {
            var items = new List<T>();
            Projectiles.ForEachLive(item =>
            {
                var match = item as T;
                if (match) items.Add(match);
            });
            return items;
        }

        [UnityTest]
        public IEnumerator FlakCurtain_LeavesARegisteredWallThatDamagesEnemiesNotAllies()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "FlakCurtain");
            yield return null;
            gun.Fire(Ahead(gun), Projectiles);
            for (var i = 0; i < 20 && Live<FlakCloud>().Count < gun.Pellets; i++)
                yield return new WaitForFixedUpdate();
            var wall = Live<FlakCloud>();
            Assert.AreEqual(gun.Pellets, wall.Count);
            foreach (var cloud in wall)
                Assert.That(Vector3.Distance(gun.FireOrigin, cloud.transform.position), Is.EqualTo(10f).Within(0.3f));

            var enemy = ShipAt(wall[0].transform.position, 1);
            var ally = ShipAt(wall[wall.Count - 1].transform.position, 0);
            yield return null;
            var enemyHits = 0;
            var allyHits = 0;
            enemy.Damage.OnDamaged += hit => { if (hit.Info.Kind == DamageKind.Laser) enemyHits++; };
            ally.Damage.OnDamaged += hit => { if (hit.Info.Kind == DamageKind.Laser) allyHits++; };
            for (var i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(enemyHits, 1);
            Assert.AreEqual(0, allyHits);
            Projectiles.ReturnAllToPool();
            Assert.AreEqual(0, Projectiles.ActiveCount);
            Assert.IsTrue(wall.All(cloud => !cloud.gameObject.activeSelf));
        }

        [UnityTest]
        public IEnumerator BreechKick_PushesTheHullBackwardAndPausesAssist()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "BreechKick");
            yield return null;
            shooter.Body.linearVelocity = Vector3.zero;
            var backward = -gun.FireDirection;
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.IsTrue(gun.PausesFlightAssist);
            Assert.IsTrue(gun.StallsThrusters);
            Assert.Greater(gun.SpeedCapBoost, 0f);
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Dot(shooter.Body.linearVelocity, backward), Is.EqualTo(4500f / shooter.Body.mass).Within(0.5f));
        }

        [UnityTest]
        public IEnumerator ChokeFocus_HoldingNarrowsTheFanAndReleaseFiresExtendedRangePellets()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "ChokeFocus");
            yield return null;
            var target = Ahead(gun);
            var held = new WeaponCommand { held = true, pressed = true, targetPoint = target };
            gun.HandleTrigger(in held, Projectiles);
            var wide = gun.ChokeSpread;
            held.pressed = false;
            for (var i = 0; i < 40; i++) gun.HandleTrigger(in held, Projectiles);
            Assert.AreEqual(0, Projectiles.ActiveCount);
            Assert.Less(gun.ChokeSpread, wide);
            Assert.That(gun.ChokeFocusProgress, Is.EqualTo(1f));
            var release = new WeaponCommand { targetPoint = target };
            gun.HandleTrigger(in release, Projectiles);
            var pellets = Live<Laser>();
            Assert.AreEqual(gun.Pellets, pellets.Count);
            Assert.AreEqual(0f, gun.ChokeFocusProgress);
            Assert.That(pellets[0].MaxDistance, Is.EqualTo(gun.Range * 1.55f).Within(0.01f));
            Assert.That(Vector3.Angle(pellets[0].rb.linearVelocity, pellets[pellets.Count - 1].rb.linearVelocity),
                Is.EqualTo(4f).Within(0.1f));
        }

        [UnityTest]
        public IEnumerator RivetDrift_AnOffCentreHitTwistsTheEnemyHull()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Rippers>(shooter, "Rippers", "RivetDrift");
            var enemy = ShipAt(Ahead(gun), 1);
            yield return null;

            var slug = (Laser)gun.Fire(Ahead(gun), Projectiles);
            Assert.IsNotNull(slug);
            var flight = slug.rb.linearVelocity.normalized;
            var side = Vector3.Cross(flight, GamePlane.Normal);
            var collider = enemy.GetComponentsInChildren<Collider>()
                .Where(c => c.gameObject.layer == LayerIds.Ship && c.enabled && !c.isTrigger)
                .OrderByDescending(c => Vector3.Dot(c.bounds.center - enemy.Body.worldCenterOfMass, side))
                .First();
            var point = collider.ClosestPoint(collider.bounds.center + side * 10f);
            var lever = Vector3.Dot(Vector3.Cross(point - enemy.Body.worldCenterOfMass, flight), GamePlane.Normal);
            Assert.Greater(Mathf.Abs(lever), 0.05f, "test premise: flank contact");
            var told = false;
            gun.RivetTwisted += (_, _) => told = true;
            slug.transform.position = point;
            slug.SendMessage("OnTriggerEnter", collider);
            Assert.IsTrue(told, "the flank hit applied the mod");
            yield return new WaitForFixedUpdate();
            Assert.Greater(Vector3.Dot(enemy.Body.angularVelocity, GamePlane.Normal) * Mathf.Sign(lever), 0f);
        }

        [UnityTest]
        public IEnumerator AirburstDetonator_RequiresReleaseAndSplitsTheLiveShellWithoutAnotherShot()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Cannons>(shooter, "Cannon", "AirburstDetonator");
            yield return null;
            var target = Ahead(gun);
            var press = new WeaponCommand { held = true, pressed = true, targetPoint = target };
            gun.HandleTrigger(in press, Projectiles);
            var shell = Live<Laser>().Single();
            Assert.IsTrue(shell.AirburstArmed);
            gun.HandleTrigger(in press, Projectiles);
            Assert.AreSame(shell, Live<Laser>().Single());
            yield return new WaitForFixedUpdate();
            var release = new WeaponCommand { targetPoint = target };
            gun.HandleTrigger(in release, Projectiles);
            var forward = shell.rb.linearVelocity.normalized;
            gun.HandleTrigger(in press, Projectiles);
            Assert.IsFalse(shell.gameObject.activeSelf);
            var fan = Live<Laser>();
            Assert.AreEqual(7, fan.Count);
            Assert.IsFalse(gun.CanFire(), "airburst did not reset the cannon cooldown");
            foreach (var fragment in fan)
                Assert.Less(Vector3.Angle(forward, fragment.rb.linearVelocity), 23f);
        }

        [UnityTest]
        public IEnumerator SiegeBrace_StationaryGunHasNoRecoilAndFiresFasterThanMovingGun()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Cannons>(shooter, "Cannon", "SiegeBrace");
            yield return null;
            shooter.Body.linearVelocity = Vector3.zero;
            Assert.IsTrue(gun.SiegeBraced);
            var braced = (Laser)gun.Fire(Ahead(gun), Projectiles);
            var fast = braced.rb.linearVelocity.magnitude;
            Assert.IsFalse(gun.PausesFlightAssist || gun.StallsThrusters);
            yield return new WaitForFixedUpdate();
            Assert.That(shooter.Body.linearVelocity.magnitude, Is.LessThan(0.1f));

            gun.Reset();
            shooter.Body.linearVelocity = Vector3.Cross(gun.FireDirection, GamePlane.Normal) * 5f;
            Assert.IsFalse(gun.SiegeBraced);
            var moving = (Laser)gun.Fire(Ahead(gun), Projectiles);
            Assert.That(fast / moving.rb.linearVelocity.magnitude, Is.EqualTo(1.85f).Within(0.05f));
            Assert.IsTrue(gun.PausesFlightAssist && gun.StallsThrusters);
        }
    }
}
#endif
