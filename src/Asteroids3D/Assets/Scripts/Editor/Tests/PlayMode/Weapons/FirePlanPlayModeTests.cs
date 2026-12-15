#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    /// <summary>
    /// Each weapon's fire plan over its authored prefab, stepped the way the Gunner steps it: the plan
    /// decides the trigger, then the weapon handles that trigger.
    /// </summary>
    [Category("Weapons")]
    public class FirePlanPlayModeTests : PlayModeWorldFixture
    {
        private const string RailgunPrefabPath = "Assets/Prefabs/Weapons/Railgun.prefab";
        private const string LasersPrefabPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string TurboLasersPrefabPath = "Assets/Prefabs/Weapons/TurboLasers.prefab";
        private const int MaxSteps = 1000;

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        private T InstantiateWeapon<T>(string path) where T : WeaponComponent
        {
            var prefab = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(prefab, $"Failed to load weapon prefab at {path}");
            var weapon = Object.Instantiate(prefab, Vector3.zero, GamePlane.Rotation);
            spawned.Add(weapon.gameObject);
            return weapon;
        }

        private static TargetingContext Target(float angle, float distance = 10f, bool lineOfSight = true) => new()
        {
            distanceToTarget = distance,
            angleToTarget = angle,
            hasLineOfSight = lineOfSight,
        };

        private bool Step(WeaponComponent weapon, TargetingContext context)
        {
            var held = weapon.HoldTrigger(context);
            var targetPoint = weapon.transform.position + weapon.transform.up * context.distanceToTarget;
            weapon.HandleTrigger(new WeaponCommand { held = held, targetPoint = targetPoint }, Projectiles);
            return held;
        }

        private void ChargeToTheCommitPoint(Railguns railgun)
        {
            Assert.IsTrue(Step(railgun, Target(railgun.StartAngle - 1f)), "Within the start angle, the plan starts a charge.");
            for (var i = 0; i < MaxSteps && railgun.Charge.ChargePct < railgun.CommitPoint; i++)
                Assert.IsTrue(Step(railgun, Target(railgun.BreakAngle - 1f)), "Before the commit point, the plan keeps charging within the break angle.");
        }

        [Test]
        public void Railgun_StartsOnlyWithinTheStartAngle_AndKeepsChargingWithinTheBreakAngle()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);

            Assert.IsFalse(railgun.HoldTrigger(Target(railgun.StartAngle + 1f)), "Outside the start angle, no charge starts.");
            ChargeToTheCommitPoint(railgun);
            Assert.GreaterOrEqual(railgun.Charge.ChargePct, railgun.CommitPoint);
        }

        [Test]
        public void Railgun_BeforeTheCommitPoint_DropsPastTheBreakAngle()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);

            Assert.IsTrue(Step(railgun, Target(railgun.StartAngle - 1f)));
            Assert.IsFalse(Step(railgun, Target(railgun.BreakAngle + 1f)), "Past the break angle, the plan releases.");
            Assert.AreEqual(0f, railgun.Charge.ChargePct, "The release drops the charge.");
        }

        [TestCase(180f, true, TestName = "Railgun_PastTheCommitPoint_FiresWhateverTheAngle")]
        [TestCase(0f, false, TestName = "Railgun_PastTheCommitPoint_FiresIntoCover")]
        public void Railgun_PastTheCommitPoint_Fires(float angle, bool lineOfSight)
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);
            var shots = 0;
            railgun.OnFire += () => shots++;

            ChargeToTheCommitPoint(railgun);
            for (var i = 0; i < MaxSteps && shots == 0; i++)
                Assert.IsTrue(Step(railgun, Target(angle, lineOfSight: lineOfSight)), "Past the commit point, the plan holds.");
            Assert.AreEqual(1, shots, "The committed charge fires at full.");
        }

        [Test]
        public void Railgun_WithoutLineOfSight_StartsNoCharge_AndDropsOneBeforeTheCommitPoint()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);

            Assert.IsFalse(railgun.HoldTrigger(Target(0f, lineOfSight: false)), "Behind cover, no charge starts.");
            Assert.IsTrue(Step(railgun, Target(0f)));
            Assert.IsFalse(Step(railgun, Target(0f, lineOfSight: false)), "Cover before the commit point releases.");
            Assert.AreEqual(0f, railgun.Charge.ChargePct, "The release drops the charge.");
        }

        [Test]
        public void Railgun_LeavingRange_DropsTheShotEvenPastTheCommitPoint()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);
            var shots = 0;
            railgun.OnFire += () => shots++;

            ChargeToTheCommitPoint(railgun);
            Assert.IsFalse(Step(railgun, Target(0f, railgun.FireRange + 1f)), "Out of range, the plan releases.");
            Assert.AreEqual(0, shots);
            Assert.AreEqual(0f, railgun.Charge.ChargePct, "The release drops the charge.");
        }

        [UnityTest]
        public IEnumerator Railgun_OnSolution_BuildsNoChargeUntilTheCooldownEnds()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);
            var cooldown = railgun.GetComponent<Cooldown>();
            var shots = 0;
            railgun.OnFire += () => shots++;

            for (var i = 0; i < MaxSteps && shots == 0; i++)
            {
                Step(railgun, Target(0f));
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(1, shots, "On solution the plan charges and fires.");

            var recoverySteps = 0;
            for (; recoverySteps < MaxSteps && !cooldown.CanFire(); recoverySteps++)
            {
                Assert.IsTrue(Step(railgun, Target(0f)), "On solution the plan holds the trigger through the cooldown.");
                Assert.AreEqual(0f, railgun.Charge.ChargePct, "No charge builds while the cooldown runs.");
                yield return new WaitForFixedUpdate();
            }
            Assert.Greater(recoverySteps, 0, "The shot started the cooldown.");

            Step(railgun, Target(0f));
            Assert.Greater(railgun.Charge.ChargePct, 0f, "The charge starts once the cooldown ends.");
        }

        [TestCase(TurboLasersPrefabPath, true, TestName = "TurboLasers_VentToColdBeforeFiringAgain")]
        [TestCase(LasersPrefabPath, false, TestName = "Lasers_FireAgainOnceTheNextShotFits")]
        public void HeatWeapon_AtTheOverheatBrink_HoldsFireUntilItsVentPoint(string path, bool ventsToCold)
        {
            var lasers = InstantiateWeapon<Lasers>(path);
            var heat = lasers.Heat;
            for (var i = 0; i < MaxSteps && !heat.WouldOverheatOnNextShot(); i++)
                heat.ProcessFire();
            Assert.IsTrue(lasers.Venting);
            Assert.IsFalse(lasers.HoldTrigger(Target(0f)), "The next shot would overheat.");

            for (var i = 0; i < MaxSteps && heat.WouldOverheatOnNextShot(); i++)
                heat.Tick(Time.fixedDeltaTime);
            Assert.Greater(heat.HeatPct, 0f);
            Assert.AreEqual(ventsToCold, lasers.Venting);
            Assert.AreEqual(!ventsToCold, lasers.HoldTrigger(Target(0f)), "Below the brink, still warm.");

            for (var i = 0; i < MaxSteps && heat.HeatPct > 0f; i++)
                heat.Tick(Time.fixedDeltaTime);
            Assert.IsFalse(lasers.Venting);
            Assert.IsTrue(lasers.HoldTrigger(Target(0f)), "Cold, the plan fires again.");
        }

        [Test]
        public void Reset_ClearsPlanState()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);
            var past = Target(railgun.StartAngle + 1f);
            Step(railgun, Target(railgun.StartAngle - 1f));
            Assert.IsTrue(railgun.HoldTrigger(past), "A started railgun keeps charging outside the start angle.");
            railgun.Reset();
            Assert.IsFalse(railgun.HoldTrigger(past), "Reset drops the railgun's charge.");

            var turbo = InstantiateWeapon<Lasers>(TurboLasersPrefabPath);
            for (var i = 0; i < MaxSteps && !turbo.Heat.WouldOverheatOnNextShot(); i++)
                turbo.Heat.ProcessFire();
            Assert.IsFalse(turbo.HoldTrigger(Target(0f)), "Venting.");
            turbo.Reset();
            Assert.IsTrue(turbo.HoldTrigger(Target(0f)), "Reset ends the vent.");
        }
    }
}
#endif
