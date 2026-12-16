#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI.Navigation;
using AI.Navigation.MPC;
using AI.Strategy;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    /// <summary>What a Shoal ship plans with its trawl while the cable is out: a second press would cut its own cable.</summary>
    [Category("AI")]
    public class TrawlCablePlayModeTests : PlayModeWorldFixture
    {
        private const string TrawlPath = "Assets/Prefabs/Weapons/Enemies/Shoal/ShoalHarpoonTrawl.prefab";
        private const int MaxSteps = 100;

        private readonly List<Ship> ships = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var ship in ships) DestroyTestObject(ship);
            ships.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator WithItsCableOut_AShoalShipPlansNoSecondShot_UntilTheCableEnds()
        {
            var trawler = ShipAt(Vector2.zero, team: 1);
            foreach (var collider in trawler.Colliders) collider.enabled = false;
            var trawl = Object.Instantiate(TestAssets.Load<Harpoons>(TrawlPath), trawler.transform);
            trawl.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var prey = ShipAt(GamePlane.WorldPointToPlane(trawl.FireOrigin + trawl.FireDirection * 14f), team: 0);

            var idle = PlannedTrawl(trawl);
            Assert.AreEqual(1, idle.canTriggerNow, "an idle trawl is ready to fire");
            Assert.That(idle.cadenceSeconds, Is.GreaterThanOrEqualTo(trawl.TrawlSpec.MaxSeconds),
                "one plan never counts on two cables");

            Press(trawl, prey);
            for (var i = 0; i < MaxSteps && !(trawl.Tether != null && trawl.CanFire()); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(trawl.Tether, "test premise: the cable is on the prey");
            Assert.IsTrue(trawl.CanFire(), "test premise: the next round is ready while the cable is out");
            Assert.AreEqual(0, PlannedTrawl(trawl).canTriggerNow, "the live cable holds the second press");

            Press(trawl, prey);
            Assert.IsNull(trawl.Tether, "test premise: the second press ends the cable");
            Assert.AreEqual(1, PlannedTrawl(trawl).canTriggerNow, "with the cable gone it can fire again");
        }

        private Ship ShipAt(Vector2 at, int team)
        {
            var ship = ShipTestFactory.CreateShip(TestAssets.LoadCrimsonPrefab(), null, Projectiles, team,
                GamePlane.PlanePointToWorld(at), GamePlane.Rotation);
            ships.Add(ship);
            ship.Movement.enabled = false;
            return ship;
        }

        private void Press(Harpoons trawl, Ship at) =>
            trawl.HandleTrigger(new WeaponCommand { pressed = true, held = true, targetPoint = at.transform.position }, Projectiles);

        private static ActuatorSpec PlannedTrawl(Harpoons trawl) =>
            ActuatorPackBuilder.Build(new OrdnanceMount(trawl), null, Dynamics.Default, hasAnchor: true,
                engagePrimary: false, engageSecondary: true, KeystoneUse.Hold, canUseKeystone: false,
                targetRadius: 1.5f, targetMass: 100f, fireConfidence: 1f, out _).secondary;

        private sealed class OrdnanceMount : IWeaponContext
        {
            private static readonly WeaponSlot[] slots = { WeaponSlot.Secondary };
            private readonly WeaponComponent mount;
            public OrdnanceMount(WeaponComponent mount) => this.mount = mount;
            public IReadOnlyList<WeaponSlot> Slots => slots;
            public float ProjectileSpeed(WeaponSlot slot) => mount.ProjectileSpeed;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) => targetPos;
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, System.Span<AI.Scanning.DetectedObstacle.PlaneCircle> circles) => 0;
            public WeaponComponent Mount(WeaponSlot slot) => slot == WeaponSlot.Secondary ? mount : null;
            public Gunsight Sight(WeaponSlot slot) => null;
        }
    }
}
#endif
