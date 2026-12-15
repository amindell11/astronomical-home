#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using NUnit.Framework;
using Ships.Command;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class ScattergunPlayModeTests : PlayModeWorldFixture
    {
        private const string PrefabPath = "Assets/Prefabs/Weapons/Scattergun.prefab";
        private const string StoppingPowerPath = "Assets/Settings/Weapons/Mods/Behaviours/StoppingPower.asset";

        private readonly List<GameObject> spawned = new();
        private readonly List<int> landed = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            landed.Clear();
            base.TearDown();
        }

        [Test]
        public void OnePull_LaunchesEveryPelletInsideTheCone()
        {
            var gun = Spawn();
            var fires = 0;
            gun.OnFire += () => fires++;
            var before = gun.Rounds.AmmoCount;

            var first = gun.Fire(Ahead(gun), Projectiles);

            Assert.IsNotNull(first);
            Assert.AreEqual(1, fires);
            Assert.AreEqual(before - 1, gun.Rounds.AmmoCount);
            Assert.AreEqual(gun.Pellets, Projectiles.ActiveCount);

            var half = gun.SpreadDegrees * 0.5f;
            var directions = new List<Vector3>();
            Projectiles.ForEachLive(live =>
            {
                var body = live.GetComponent<Rigidbody>();
                Assert.IsNotNull(body, live.name);
                Assert.Greater(body.linearVelocity.sqrMagnitude, 0f, live.name);
                Assert.LessOrEqual(Vector3.Angle(body.linearVelocity, gun.FireDirection), half + 0.01f, live.name);
                directions.Add(body.linearVelocity);
            });

            Assert.AreEqual(gun.Pellets, directions.Count);
            if (directions.Count < 2) return;

            var widest = 0f;
            for (var i = 0; i < directions.Count; i++)
            for (var j = i + 1; j < directions.Count; j++)
                widest = Mathf.Max(widest, Vector3.Angle(directions[i], directions[j]));
            Assert.AreEqual(gun.SpreadDegrees, widest, 0.1f);
        }

        [UnityTest]
        public IEnumerator Pellets_ReturnToThePoolAtTheirRange()
        {
            var gun = Spawn();
            Assert.Greater(gun.ProjectileSpeed, 0f);
            Assert.Greater(gun.Range, 0f);
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(gun.Pellets, Projectiles.ActiveCount);

            var halfFlight = 0.5f * gun.Range / gun.ProjectileSpeed;
            var bound = Mathf.CeilToInt(gun.Range / gun.ProjectileSpeed / Time.fixedDeltaTime) + 5;
            var liveShortOfRange = -1;
            for (var step = 1; step <= bound; step++)
            {
                yield return new WaitForFixedUpdate();
                if (liveShortOfRange >= 0 || step * Time.fixedDeltaTime < halfFlight) continue;

                liveShortOfRange = Projectiles.ActiveCount;
                Projectiles.ForEachLive(live =>
                {
                    var shot = live as ProjectileBase;
                    Assert.IsNotNull(shot, live.name);
                    Assert.Less(shot.DistanceTraveled, gun.Range * 0.75f, live.name);
                });
            }

            Assert.AreEqual(gun.Pellets, liveShortOfRange, "still in flight well short of range");
            Assert.AreEqual(0, Projectiles.ActiveCount);

            var parked = SimplePool<Laser>.PoolSize;
            yield return Until(() => gun.CanFire(), Mathf.CeilToInt(1f / Time.fixedDeltaTime));
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(parked - gun.Pellets, SimplePool<Laser>.PoolSize, "the next pull reuses the returned pellets");
        }

        [Test]
        public void AiShip_MountsAndFiresIt()
        {
            var prefab = TestAssets.Load<Scatterguns>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(0, 0, Projectiles);
            ship.Reequip(prefab, null);

            var primary = (Scatterguns)ship.Weapons.Primary;
            var sight = ship.Weapons.Context.Sight(WeaponSlot.Primary);
            Assert.IsNotNull(sight);
            var near = primary.FireOrigin + primary.FireDirection * 8f;
            var far = primary.FireOrigin + primary.FireDirection * (primary.FireRange + 5f);
            Assert.IsTrue(sight.Evaluate(near), "inside fire distance and angle");
            Assert.IsFalse(sight.Evaluate(far), "past fire distance");
            Assert.AreEqual(prefab.HoldRange, ship.Weapons.Context.HoldRange(WeaponSlot.Primary));

            ship.Weapons.Arm(Projectiles).Fire(WeaponSlot.Primary, new WeaponCommand { held = true, targetPoint = near });
            Assert.AreEqual(primary.Pellets, Projectiles.ActiveCount);
        }

        [UnityTest]
        public IEnumerator StoppingPower_ShovesAPointBlankTargetFarHarder()
        {
            var plain = new List<float>();
            yield return BlastAlongTheShot(Vector3.zero, false, plain);
            Assert.That(landed, Is.Empty, "without Stopping power no landing is announced");
            var stopping = new List<float>();
            yield return BlastAlongTheShot(GamePlane.PlaneDirToWorld(new Vector2(80f, 0f)), true, stopping);

            Assert.Greater(plain[0], 0f, "the bare pellets still knock the target back");
            Assert.Greater(stopping[0], plain[0] * 1.5f, "landing together, the pellets shove harder than their sum");
            Assert.That(landed, Has.Count.GreaterThan(1), "each landing pellet is announced, for the shake and spark");
            Assert.That(landed, Is.EqualTo(Enumerable.Range(1, landed.Count)), "counting up as they land");
        }

        private IEnumerator BlastAlongTheShot(Vector3 at, bool stoppingPower, List<float> speedAlongShot)
        {
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            shooter.Reequip(TestAssets.Load<Scatterguns>(PrefabPath), null);
            var gun = (Scatterguns)shooter.Weapons.Primary;
            if (stoppingPower)
                gun.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(StoppingPowerPath) });
            gun.PelletLanded += (_, count) => landed.Add(count);

            var target = Object.Instantiate(TestAssets.LoadCrimsonPrefab(),
                gun.FireOrigin + gun.FireDirection * 4f, GamePlane.Rotation);
            spawned.Add(target.gameObject);
            target.Initialize(1, 0, Projectiles);
            var unhurt = target.ShieldPct + target.HealthPct;

            Assert.IsNotNull(gun.Fire(target.transform.position, Projectiles));
            for (var step = 0; step < 20; step++)
                yield return new WaitForFixedUpdate();
            Assert.Less(target.ShieldPct + target.HealthPct, unhurt, "the pellets hurt what they shove");
            speedAlongShot.Add(Vector3.Dot(target.Rigidbody.linearVelocity, gun.FireDirection));
        }

        private Scatterguns Spawn()
        {
            var prefab = TestAssets.Load<Scatterguns>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var gun = Object.Instantiate(prefab, Vector3.zero, GamePlane.Rotation);
            spawned.Add(gun.gameObject);
            return gun;
        }

        private static Vector3 Ahead(WeaponComponent gun) => gun.FireOrigin + gun.FireDirection * 10f;

        private static IEnumerator Until(Func<bool> ready, int maxSteps)
        {
            for (var step = 0; step < maxSteps && !ready(); step++)
                yield return new WaitForFixedUpdate();
        }
    }
}
#endif
