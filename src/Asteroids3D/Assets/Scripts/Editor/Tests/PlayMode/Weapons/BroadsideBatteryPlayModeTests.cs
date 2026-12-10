#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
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
            var slugs = 0;
            battery.SlugFired += _ => slugs++;

            yield return Steps(8);
            AssertQuiet(battery, slugs, "a target off the nose");

            Place(target, new Vector2(0f, -InRange));
            yield return Steps(8);
            AssertQuiet(battery, slugs, "a target astern");
        }

        [UnityTest]
        public IEnumerator EachFlank_TelegraphsThenRipplesFourSlugs_AndReturnsThem()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            RequireBattery(elite);
            var target = Spawn(TargetPath, 0, new Vector2(InRange, 0f));

            yield return Ripple(elite.Broadside, Vector3.right);

            Place(target, new Vector2(-InRange, 0f));
            elite.Broadside.ResetBattery();
            yield return Ripple(elite.Broadside, Vector3.left);
        }

        [UnityTest]
        public IEnumerator StallDuringTelegraph_CancelsAndFiresNothing()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            Spawn(TargetPath, 0, new Vector2(InRange, 0f));

            var cancelled = 0;
            var slugs = 0;
            battery.TelegraphCancelled += () => cancelled++;
            battery.SlugFired += _ => slugs++;

            for (var i = 0; i < 10 && !battery.IsTelegraphing; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(battery.IsTelegraphing, "the starboard target starts the wind-up");

            elite.Status.Apply(StatusEffect.Stalled, 3f);
            yield return new WaitForFixedUpdate();

            Assert.AreEqual(1, cancelled, "the stall cancels the telegraph");
            Assert.IsFalse(battery.IsTelegraphing);
            Assert.IsFalse(battery.IsFiring);
            Assert.AreEqual(0, battery.ActiveSide);
            Assert.AreEqual(0, slugs);
            Assert.AreEqual(0, Projectiles.ActiveCount);

            yield return Steps(40);
            Assert.AreEqual(0, slugs, "the cancelled volley fires nothing");
            Assert.AreEqual(0, Projectiles.ActiveCount);
        }

        [UnityTest]
        public IEnumerator ConcealedFlankTarget_DoesNotTelegraph()
        {
            var elite = Spawn(ElitePath, 1, Vector2.zero);
            var battery = RequireBattery(elite);
            var target = Spawn(TargetPath, 0, new Vector2(InRange, 0f));
            target.Lock.Conceal();

            var slugs = 0;
            battery.SlugFired += _ => slugs++;
            yield return Steps(8);
            AssertQuiet(battery, slugs, "a concealed target abeam");
        }

        private IEnumerator Ripple(BroadsideBattery battery, Vector3 expectedAxis)
        {
            var slugs = new List<Laser>();
            var sides = new List<int>();
            battery.SlugFired += slugs.Add;
            battery.VolleyStarted += sides.Add;

            Vector3 locked = Vector3.zero;
            var telegraphed = false;
            for (var i = 0; i < 80 && slugs.Count < 4; i++)
            {
                yield return new WaitForFixedUpdate();
                if (!battery.IsTelegraphing) continue;
                telegraphed = true;
                locked = battery.LockedWorldDirection;
            }

            battery.SlugFired -= slugs.Add;
            battery.VolleyStarted -= sides.Add;

            Assert.IsTrue(telegraphed, "the flank target starts a telegraph");
            Assert.That(Vector3.Dot(locked.normalized, expectedAxis), Is.GreaterThan(0.98f),
                "the locked lane is the flank axis");
            Assert.AreEqual(1, sides.Count);
            Assert.AreEqual(expectedAxis.x > 0f ? 1 : -1, sides[0]);
            Assert.AreEqual(4, slugs.Count, "four muzzles ripple");
            Assert.AreEqual(4, Projectiles.ActiveCount, "every slug is registered");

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

        private void AssertQuiet(BroadsideBattery battery, int slugs, string where)
        {
            Assert.IsFalse(battery.IsTelegraphing, where);
            Assert.IsFalse(battery.IsFiring, where);
            Assert.AreEqual(0, battery.ActiveSide, where);
            Assert.AreEqual(0, slugs, where);
            Assert.AreEqual(0, Projectiles.ActiveCount, where);
        }

        private static BroadsideBattery RequireBattery(Ship elite)
        {
            Assert.IsNotNull(elite.Broadside, "BulwarkElite.prefab needs BroadsideBattery on the hull");
            Assert.IsNotNull(elite.GetComponent<BroadsideTelegraphVisual>(),
                "BulwarkElite.prefab needs BroadsideTelegraphVisual");
            return elite.Broadside;
        }

        private Ship Spawn(string path, int team, Vector2 at)
        {
            var prefab = TestAssets.Load<Ship>(path);
            Assert.IsNotNull(prefab, path);
            var ship = units.SpawnShip(prefab, null, team, GamePlane.PlanePointToWorld(at), GamePlane.Rotation, Field);
            ship.Rigidbody.isKinematic = true;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            return ship;
        }

        private static void Place(Ship ship, Vector2 at)
        {
            var world = GamePlane.PlanePointToWorld(at);
            ship.transform.position = world;
            ship.Rigidbody.position = world;
            ship.KinematicsPoller.Poll();
        }
    }
}
#endif
