#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons.Broadside;
using NUnit.Framework;
using Ships;
using Ships.Status;
using Substrate;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public sealed class BroadsideBatteryPlayModeTests : PlayModeWorldFixture
    {
        private const string ElitePath = "Assets/Prefabs/Ships/BulwarkElite.prefab";
        private const string TargetPath = "Assets/Prefabs/Ships/Crimson.prefab";
        private const float InRange = 18f;

        private GameObject host;
        private UnitService units;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            host = new GameObject("BroadsideUnits");
            units = host.AddComponent<UnitService>();
            units.Initialize(Projectiles, presentationEnabled: false, host.transform);
        }

        [TearDown]
        public override void TearDown()
        {
            if (Projectiles != null) Projectiles.ReturnAllToPool();
            if (units) units.Clear();
            if (host) Object.DestroyImmediate(host);
            host = null;
            units = null;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator NoseAndTail_InRange_DoNotTelegraph()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            var target = Spawn(TargetPath, 0, new Vector2(0f, InRange));

            yield return Steps(8);
            AssertQuiet(battery, "a target off the nose");

            Place(target, new Vector2(0f, -InRange));
            yield return Steps(8);
            AssertQuiet(battery, "a target astern");
        }

        [UnityTest]
        public IEnumerator EachFlank_TelegraphsRipplesFourSlugs_RespectsCooldown_AndReturnsThem()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            var target = Spawn(TargetPath, 0, new Vector2(InRange, 0f));

            yield return Ripple(battery, Vector3.right);

            Assert.IsTrue(battery.IsOnCooldown, "completing a volley enters cooldown");
            yield return Steps(15);
            Assert.IsFalse(battery.IsTelegraphing, "cooldown blocks an immediate second lock");
            Assert.AreEqual(0, Projectiles.ActiveCount);

            Place(target, new Vector2(-InRange, 0f));
            battery.ResetBattery();
            yield return Ripple(battery, Vector3.left);
        }

        [UnityTest]
        public IEnumerator StallDuringTelegraph_CancelsAndSpendsCooldown()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            Spawn(TargetPath, 0, new Vector2(InRange, 0f));

            for (var i = 0; i < 10 && !battery.IsTelegraphing; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(battery.IsTelegraphing, "the starboard target starts the wind-up");

            elite.Status.Apply(StatusEffect.Stalled, 3f);
            yield return new WaitForFixedUpdate();

            Assert.IsFalse(battery.IsTelegraphing);
            Assert.IsFalse(battery.IsFiring);
            Assert.IsTrue(battery.IsOnCooldown, "cancelling a telegraph spends the cooldown");
            Assert.AreEqual(0, battery.ActiveSide);
            Assert.AreEqual(0, Projectiles.ActiveCount);

            yield return Steps(40);
            Assert.AreEqual(0, Projectiles.ActiveCount, "the cancelled volley fires nothing");
        }

        [UnityTest]
        public IEnumerator StallMidRipple_CancelsRemainingSlugs_AndSpendsCooldown()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            Spawn(TargetPath, 0, new Vector2(InRange, 0f));

            for (var i = 0; i < 60 && !battery.IsFiring; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(battery.IsFiring, "the battery enters its ripple after the telegraph");
            Assert.AreEqual(1, Projectiles.ActiveCount, "only the first slug has left the muzzle");

            elite.Status.Apply(StatusEffect.Stalled, 1f);
            yield return new WaitForFixedUpdate();

            Assert.IsFalse(battery.IsFiring, "the stall halts the ripple");
            Assert.IsTrue(battery.IsOnCooldown, "cancelling mid-ripple spends the full cooldown");
            Assert.AreEqual(0, battery.ActiveSide);

            yield return Steps(20);
            Assert.AreEqual(1, Projectiles.ActiveCount, "no further slugs fire after the mid-ripple stall");
            Projectiles.ReturnAllToPool();
        }

        [UnityTest]
        public IEnumerator ConcealedFlankTarget_DoesNotTelegraph()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            var target = Spawn(TargetPath, 0, new Vector2(InRange, 0f));
            target.Lock.Conceal();

            yield return Steps(8);
            AssertQuiet(battery, "a concealed target abeam");
        }

        private IEnumerator Ripple(BroadsideBattery battery, Vector3 expectedAxis)
        {
            var locked = Vector3.zero;
            var telegraphed = false;
            var side = 0;
            for (var i = 0; i < 80 && Projectiles.ActiveCount < 4; i++)
            {
                yield return new WaitForFixedUpdate();
                if (!battery.IsTelegraphing) continue;
                telegraphed = true;
                locked = battery.LockedWorldDirection;
                side = battery.ActiveSide;
            }

            Assert.IsTrue(telegraphed, "the flank target starts a telegraph");
            Assert.That(Vector3.Dot(locked.normalized, expectedAxis), Is.GreaterThan(0.98f),
                "the locked lane is the flank axis");
            Assert.AreEqual(expectedAxis.x > 0f ? 1 : -1, side);
            Assert.AreEqual(4, Projectiles.ActiveCount, "all four slugs are registered");

            var slugs = new List<Laser>();
            Projectiles.ForEachLive(instance =>
            {
                var laser = instance as Laser;
                if (laser) slugs.Add(laser);
            });
            Assert.AreEqual(4, slugs.Count);

            foreach (var slug in slugs)
            {
                Assert.That(Vector3.Dot(slug.transform.up.normalized, locked.normalized), Is.GreaterThan(0.98f));
                var body = slug.GetComponent<Rigidbody>();
                Assert.IsNotNull(body);
                Assert.That(body.linearVelocity.sqrMagnitude, Is.GreaterThan(1f));
                Assert.That(Vector3.Dot(body.linearVelocity.normalized, locked.normalized), Is.GreaterThan(0.98f));
            }

            Projectiles.ReturnAllToPool();
            Assert.AreEqual(0, Projectiles.ActiveCount, "ReturnAllToPool clears the volley");
            foreach (var slug in slugs)
                Assert.IsFalse(slug.gameObject.activeSelf);
        }

        private static IEnumerator Steps(int count)
        {
            for (var i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        private void AssertQuiet(BroadsideBattery battery, string where)
        {
            Assert.IsFalse(battery.IsTelegraphing, where);
            Assert.IsFalse(battery.IsFiring, where);
            Assert.AreEqual(0, battery.ActiveSide, where);
            Assert.AreEqual(0, Projectiles.ActiveCount, where);
        }

        private static BroadsideBattery RequireBattery(Ship elite)
        {
            Assert.IsNotNull(elite.Broadside, "BulwarkElite.prefab needs a BroadsideBattery kit prefab");
            Assert.IsNotNull(elite.Broadside.GetComponent<BroadsideTelegraphVisual>(),
                "BulwarkElite broadside kit needs BroadsideTelegraphVisual");
            return elite.Broadside;
        }

        private Ship Spawn(string path, int team, Vector2 at)
        {
            var prefab = TestAssets.Load<Ship>(path);
            return units.SpawnShip(prefab, null, team, GamePlane.PlanePointToWorld(at), GamePlane.Rotation, null);
        }

        private static void Place(Ship ship, Vector2 at)
        {
            var world = GamePlane.PlanePointToWorld(at);
            ship.transform.position = world;
            if (ship.Rigidbody) ship.Rigidbody.position = world;
            Physics.SyncTransforms();
            ship.KinematicsPoller.Poll();
        }
    }
}
#endif
