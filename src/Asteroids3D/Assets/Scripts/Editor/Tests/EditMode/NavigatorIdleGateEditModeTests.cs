#if UNITY_EDITOR
using AI;
using AI.Context;
using AI.Navigation.MPC;
using AI.Strategy;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Tests.Common;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>Guards <see cref="Navigator.ShouldIdle"/> and what an objective leaves behind: the navigator idles only with no order at all, so a commanded stop and an armed weight-0 slot both keep it flying, and each objective clears the last one.</summary>
    [Category("MPC")]
    public class NavigatorIdleGateEditModeTests
    {
        // The host resolves the anchor, so any valid id serves here.
        private static readonly ShipId AnchorId = new(1);

        private Navigator nav;
        private MpcSettings createdSettings;

        [SetUp]
        public void SetUp()
        {
            var host = new GameObject("NavigatorIdleGate");
            var scout = host.AddComponent<Scout>();
            nav = host.AddComponent<Navigator>();
            nav.Initialize(new StubShipStatus(), default, scout, new SeedScope(1), primaryProjectileSpeed: 0f);
            createdSettings = nav.mpcSettings;
        }

        [TearDown]
        public void TearDown()
        {
            if (nav) Object.DestroyImmediate(nav.gameObject);
            if (createdSettings) Object.DestroyImmediate(createdSettings);
        }

        // Enemy heading 90° so the MPC-convention conversion (fwd = (−sin, cos)) is observable.
        private static EnemyTarget Anchor() => new()
        {
            kinematics = new Kinematics(new Vector2(0f, 10f), new Vector2(1f, 2f), 90f, 30f, 0f),
        };

        [Test]
        public void ZeroReference_IsAValidStop_DoesNotIdle()
        {
            nav.ApplyObjective(NavObjective.Planar(Vector2.zero), default);
            Assert.That(nav.ShouldIdle(), Is.False,
                "A zero reference commands 'stop' — the MPC must keep running to brake and hold.");
        }

        [Test]
        public void ApplyObjective_Drift_DisarmsToIdle()
        {
            Assert.That(nav.ShouldIdle(), Is.True, "with no orders yet there is nothing to fly");
            nav.ApplyObjective(NavObjective.Anchored(AnchorId).Planar(new Vector2(3f, 0f)).Facing(0f, 1f), Anchor());
            Assert.That(nav.ShouldIdle(), Is.False);
            nav.ApplyObjective(NavObjective.Drift, default);
            Assert.That(nav.ShouldIdle(), Is.True, "a drift objective drops both the velocity and the aim");
        }

        [TestCase(1f)]
        [TestCase(0f)]
        public void ApplyObjective_PositionOnly_ArmsTheNavigator(float authority)
        {
            nav.ApplyObjective(NavObjective.Anchored(AnchorId).Position(0f, 0f, 12f, authority), Anchor());
            Assert.That(nav.ShouldIdle(), Is.False, "an armed slot is an order even at zero weight");
            Assert.That(float.IsNaN(nav.CostVelocityReference.x), Is.True,
                "no velocity was asked for, so the tracker must not read a commanded stop");
            Assert.That(float.IsNaN(nav.enemyYaw), Is.False, "the slot needs its enemy in the solver");
        }

        [Test]
        public void ApplyObjective_Planar_ClearsEnemyStateSoTheCostModelCollapsesToPriors()
        {
            nav.ApplyObjective(NavObjective.Anchored(AnchorId).Facing(0f, 1f), Anchor());
            nav.ApplyObjective(NavObjective.Planar(new Vector2(3f, 0f)), Anchor());

            Assert.That(nav.sentence.aim.armed, Is.False,
                "an unanchored objective must not leak the prior anchored command");
            Assert.That(float.IsNaN(nav.enemyYaw), Is.True,
                "no instance slot → no enemy state → the cost model collapses to the priors");
        }

        [Test]
        public void AnchoredChannels_ConvertTheEnemySnapshotToMpcConventionAtTheBoundary()
        {
            nav.ApplyObjective(NavObjective.Anchored(AnchorId).Facing(0f, 1f), Anchor());

            Assert.That(nav.enemyPos.x, Is.EqualTo(0f));
            Assert.That(nav.enemyPos.y, Is.EqualTo(10f));
            Assert.That(nav.enemyVel.x, Is.EqualTo(1f));
            Assert.That(nav.enemyVel.y, Is.EqualTo(2f));
            // yaw 90° → fwd (−1, 0) → atan2(1, 0) = +π/2.
            Assert.That(nav.enemyYaw, Is.EqualTo(0.5f * Mathf.PI).Within(1e-5f));
            Assert.That(nav.enemyYawRate, Is.EqualTo(30f * Mathf.Deg2Rad).Within(1e-5f));
        }
    }
}
#endif
