using System;
using System.Collections;
using System.Collections.Generic;
using AI;
using AI.Context;
using Combat.Targeting;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Ships.Registry;
using Substrate.Services.Projectiles;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    /// <summary>The AI fire path over the real semi-auto weapons: the Missiles dumbfire window, and one Gunner press per entry into a firing solution.</summary>
    [Category("Weapons")]
    public class SemiAutoGunneryPlayModeTests : PlayModeWorldFixture
    {
        private const string MissilesPrefabPath = "Assets/Prefabs/Weapons/Missiles.prefab";

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();

            base.TearDown();
        }

        private Missiles SpawnMissiles()
        {
            var missiles = Object.Instantiate(TestAssets.Load<Missiles>(MissilesPrefabPath));
            spawned.Add(missiles.gameObject);
            return missiles;
        }

        /// <summary>One real weapon in the primary slot: the Gunner's read view and a recording actuator that fires it.</summary>
        private sealed class PrimaryMount : IWeaponContext, IWeapons
        {
            private static readonly WeaponSlot[] slots = { WeaponSlot.Primary };
            private readonly WeaponComponent weapon;
            private readonly Gunsight sight;
            private readonly IProjectileService projectiles;

            public readonly List<WeaponCommand> Commands = new();

            public PrimaryMount(WeaponComponent weapon, Func<Kinematics> pose, IProjectileService projectiles)
            {
                this.weapon = weapon;
                this.projectiles = projectiles;
                sight = new Gunsight(weapon, pose);
            }

            public IReadOnlyList<WeaponSlot> Slots => slots;
            public float ProjectileSpeed(WeaponSlot slot) => 0f;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) => targetPos;
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, Span<AI.Scanning.DetectedObstacle.PlaneCircle> circles) => 0;
            public Gunsight Sight(WeaponSlot slot) => sight;

            public void Fire(WeaponSlot slot, in WeaponCommand cmd)
            {
                Commands.Add(cmd);
                weapon.HandleTrigger(in cmd, projectiles);
            }
        }

        private static Kinematics NoseUpAtOrigin() => new(Vector2.zero, Vector2.zero, 0f, 0f, 0f);

        private Gunner MountGunner(WeaponComponent weapon, out PrimaryMount mount)
        {
            var go = new GameObject("Gunner");
            spawned.Add(go);
            var gunner = go.AddComponent<Gunner>();
            mount = new PrimaryMount(weapon, NoseUpAtOrigin, Projectiles);
            gunner.Initialize(mount, mount, NoseUpAtOrigin, TestAimSettings.Perfect, new SeedScope(1),
                ShipId.Invalid, new StubShipRegistry());
            return gunner;
        }

        private static TargetingContext OnTheNose(float distance, bool lineOfSight) => new()
        {
            distanceToTarget = distance,
            angleToTarget = 0f,
            hasLineOfSight = lineOfSight,
        };

        private sealed class LockTarget : ITargetable
        {
            public LockTarget(Transform targetPoint) => TargetPoint = targetPoint;
            public Transform TargetPoint { get; }
            public LockChannel Lock { get; } = new();
        }

        private (Missiles missiles, LockOnSensor sensor) FreshLock()
        {
            var missiles = SpawnMissiles();
            var sensor = missiles.GetComponent<LockOnSensor>();
            var targetGo = new GameObject("LockTarget");
            spawned.Add(targetGo);

            var targetLock = sensor.targetLock;
            Assert.IsNotNull(targetLock, "test premise: the sensor has a lock");
            Assert.IsTrue(targetLock.TryStartLock(new LockTarget(targetGo.transform)), "test premise: the lock starts");
            for (var i = 0; i < 30 && targetLock.State != LockState.Locked; i++)
                targetLock.Update(1f, true);
            Assert.AreEqual(LockState.Locked, sensor.State, "test premise: the lock just completed");
            Assert.AreEqual(0f, sensor.LockedFor, "test premise: a just-completed lock has not been held");
            return (missiles, sensor);
        }

        [Test]
        public void Missiles_DumbfireWindow_IsPointBlankAndNeedsLineOfSight()
        {
            var missiles = SpawnMissiles();
            var inside = missiles.FallbackRange * 0.9f;
            var outside = missiles.FallbackRange * 1.1f;

            Assert.IsFalse(missiles.HoldTrigger(OnTheNose(outside, lineOfSight: true)), "no unguided launch from further out");
            Assert.IsTrue(missiles.HoldTrigger(OnTheNose(inside, lineOfSight: true)), "a clear line inside the window launches");
            Assert.IsFalse(missiles.HoldTrigger(OnTheNose(inside, lineOfSight: false)), "a blocked line closes the window");
        }

        [Test]
        public void HoldTrigger_WaitsOutTheWindUp_AndABrokenLockNeverLaunches()
        {
            var (missiles, sensor) = FreshLock();
            var beyondFallback = OnTheNose(missiles.FallbackRange * 1.1f, lineOfSight: true);
            var windUp = missiles.AiLockWindUp;

            Assert.Greater(windUp, 0f, "the target gets a moment to react");
            Assert.IsFalse(missiles.HoldTrigger(beyondFallback), "a lock that just completed has not wound up");
            sensor.targetLock.Update(windUp * 0.5f, true);
            Assert.IsFalse(missiles.HoldTrigger(beyondFallback), "nor has one held for half the wind-up");
            sensor.targetLock.Update(windUp * 0.6f, true);
            Assert.IsTrue(missiles.HoldTrigger(beyondFallback), "a lock held past the wind-up launches");

            sensor.ResetLock();
            sensor.targetLock.Update(windUp * 2f, true);
            Assert.IsFalse(missiles.HoldTrigger(beyondFallback), "breaking the lock stops the launch");
        }

        [UnityTest]
        public IEnumerator Missiles_TargetHeldInTheWindow_LaunchAgainOneCooldownLater()
        {
            var missiles = SpawnMissiles();
            var cooldown = missiles.CooldownCondition.SecondsBetweenShots;
            var gunner = MountGunner(missiles, out _);
            var step = 0;
            var launchSteps = new List<int>();
            missiles.OnFire += () => launchSteps.Add(step);

            var target = new Vector2(0f, missiles.FallbackRange * 0.7f);
            gunner.Aim(new EnemyTarget { kinematics = new Kinematics(target, Vector2.zero, 0f, 0f, 0f) });
            var limit = Mathf.CeilToInt(2f * cooldown / Time.fixedDeltaTime);
            for (; step < limit && launchSteps.Count < 2; step++)
            {
                gunner.Fire(engagePrimary: true, engageSecondary: false);
                yield return new WaitForFixedUpdate();
            }

            Assert.AreEqual(2, launchSteps.Count,
                "The solution drops while the weapon cools down, so the press re-arms for the second round.");
            Assert.AreEqual(cooldown, (launchSteps[1] - launchSteps[0]) * Time.fixedDeltaTime, 2f * Time.fixedDeltaTime);
        }
    }
}
