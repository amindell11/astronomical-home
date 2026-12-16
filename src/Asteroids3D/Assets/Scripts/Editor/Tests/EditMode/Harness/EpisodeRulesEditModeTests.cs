using Combat.Targeting;
using Combat.Weapons;
using Movement;
using NUnit.Framework;
using UnityEngine;
using Harness.Episodes;
using Substrate;

namespace Tests.EditMode
{
    [TestFixture]
    [Category("AI")]
    public class EpisodeRulesEditModeTests
    {
        private static EpisodeSpec Spec => EpisodeSpec.Default;

        [TestCase(true, true, false, false, EpisodeOutcome.Unresolved)]
        [TestCase(true, false, false, false, EpisodeOutcome.Win)]
        [TestCase(false, true, false, false, EpisodeOutcome.Loss)]
        [TestCase(false, false, false, false, EpisodeOutcome.Loss)]
        [TestCase(true, true, true, false, EpisodeOutcome.Loss)]
        [TestCase(true, true, false, true, EpisodeOutcome.Draw)]
        [TestCase(true, false, true, false, EpisodeOutcome.Win)]
        public void Outcome_DeathDecidesFirst_ThenTheArenaEdge(bool agentAlive, bool baselineAlive, bool agentOut,
            bool baselineOut, EpisodeOutcome expected)
        {
            var spec = Spec;
            var outside = spec.arenaRadius + 1f;
            var verdict = EpisodeRules.Evaluate(new CombatSnapshot
            {
                myAlive = agentAlive, enemyAlive = baselineAlive,
                myDistFromCenter = agentOut ? outside : 0f, enemyDistFromCenter = baselineOut ? outside : 0f,
            }, in spec);

            Assert.AreEqual(expected, verdict.outcome);
            Assert.AreEqual(!agentAlive && !baselineAlive, verdict.mutualKill);
            Assert.AreEqual(expected == EpisodeOutcome.Loss && agentOut, verdict.agentExitedBounds);
            Assert.AreEqual(expected == EpisodeOutcome.Draw, verdict.baselineExitedBounds);
        }

        private sealed class NarrowConeWeapon : WeaponComponent
        {
            public override bool InEnvelope(in TargetingContext context) =>
                context.hasLineOfSight
                && context.distanceToTarget <= 30f
                && context.angleToTarget <= 5f;

            public override Combat.Projectiles.ProjectileBase Fire(UnityEngine.Vector3 targetPoint, Substrate.Services.Projectiles.IProjectileService projectiles) => null;
        }

        [Test]
        public void Envelope_EvaluatesAtGunnerInterceptLead_NotTargetCenter()
        {
            var shooterPlanePos = new Vector2(500f, 500f);
            var shooterGo = new GameObject("EnvelopeShooter");
            try
            {
                shooterGo.transform.position = GamePlane.PlanePointToWorld(shooterPlanePos);
                var weapon = shooterGo.AddComponent<NarrowConeWeapon>();
                var pose = new Kinematics(shooterPlanePos, Vector2.zero, 0f, 0f, 0f);
                var sight = new Gunsight(weapon, () => pose);

                var targetPos = shooterPlanePos + new Vector2(-4f, 20f);
                var targetVel = new Vector2(4f, 0f);
                var lead = TargetingMath.AimPoint(in pose, targetPos, targetVel, projectileSpeed: 20f);

                Assert.IsFalse(sight.InEnvelope(GamePlane.PlanePointToWorld(targetPos)),
                    "A crossing target's CENTER sits outside the aim cone — center-testing must miss");
                Assert.IsTrue(sight.InEnvelope(GamePlane.PlanePointToWorld(lead)),
                    "The gunner fires at the intercept lead, which is on the nose — lead-testing must hit");
            }
            finally
            {
                Object.DestroyImmediate(shooterGo);
            }
        }

        [Test]
        public void Poses_ReplayFromSeedAndIndex_AndRespectSeparationBand()
        {
            var spec = Spec;
            var a = EpisodePoses.Derive(in spec, 7, Vector2.zero);
            var b = EpisodePoses.Derive(in spec, 7, Vector2.zero);
            Assert.AreEqual(a.agentPos, b.agentPos);
            Assert.AreEqual(a.baselinePos, b.baselinePos);
            Assert.AreEqual(a.agentRotDeg, b.agentRotDeg);
            Assert.AreEqual(a.baselineRotDeg, b.baselineRotDeg);

            var c = EpisodePoses.Derive(in spec, 8, Vector2.zero);
            Assert.AreNotEqual(a.agentPos, c.agentPos);

            var separation = (a.baselinePos - a.agentPos).magnitude;
            Assert.GreaterOrEqual(separation, spec.minSeparation - 1e-3f);
            Assert.LessOrEqual(separation, spec.maxSeparation + 1e-3f);
        }
    }
}
