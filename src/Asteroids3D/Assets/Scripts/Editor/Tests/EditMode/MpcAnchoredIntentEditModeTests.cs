#if UNITY_EDITOR
using AI.Navigation.MPC;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace Tests.EditMode
{
    /// <summary>Pins the anchored intent (doc/Glossary.md): the aim re-resolves per rollout step from both ships' rolled positions, weight 0 falls back to the facing prior, and a lost enemy drops every anchored slot.</summary>
    [Category("MPC")]
    public class MpcAnchoredIntentEditModeTests
    {
        private static Config BareConfig() => new()
        {
            dt = 0.1f, horizon = 17,
            wFacing = 1f, facingWidth = 0.5f,
        };

        [Test]
        public void Resolution_TracksTheEnemyRolloutPerStep()
        {
            var enemyStates = new NativeArray<State>(2, Allocator.Temp);
            try
            {
                // A hitscan aim takes the pure bearing, however fast the enemy crosses it.
                enemyStates[0] = new State { pos = new float2(0f, 10f), vel = new float2(99f, 0f) };
                enemyStates[1] = new State { pos = new float2(10f, 0f), vel = new float2(0f, 99f) };
                var input = new CostInput
                {
                    enemyPos = new float2(0f, 10f),
                    enemyYaw = 0f,
                    enemyStates = enemyStates,
                    enemyStateCount = 2,
                    sentence = new IntentSentence { aim = new AimSlot { armed = true, weight = 1f } },
                };
                float FacingFrom(float2 pos, int step) =>
                    Cost.EvalContext.Create(new State { pos = pos }, input, BareConfig(), step).facingTarget;

                Assert.That(FacingFrom(float2.zero, step: 0), Is.EqualTo(0f).Within(1e-4f), "the enemy is dead ahead");
                Assert.That(FacingFrom(float2.zero, step: 1), Is.EqualTo(-0.5f * math.PI).Within(1e-4f),
                    "a step later the enemy has rolled abeam, and the aim follows it");
                Assert.That(FacingFrom(new float2(10f, 10f), step: 0), Is.EqualTo(0.5f * math.PI).Within(1e-4f),
                    "the aim is taken from where this ship will be");
            }
            finally
            {
                enemyStates.Dispose();
            }
        }

        [Test]
        public void WeightZero_FacingFallsToThePriorAlone()
        {
            var cfg = BareConfig();
            cfg.wFacingPrior = 0.2f;
            var input = new CostInput
            {
                enemyPos = new float2(10f, 0f),
                enemyYaw = 0f,
                sentence = new IntentSentence { aim = new AimSlot { armed = true, weight = 0f } },
            };
            var s = new State { vel = new float2(0f, 5f), yaw = 0.5f * math.PI };
            var ctx = Cost.EvalContext.Create(s, input, cfg, 0);

            Assert.That(Cost.Aim(s, ctx, cfg), Is.EqualTo(0f), "zero authority silences the AIM slot");
            Assert.That(Cost.FacingPriorCost(s.yaw, s.vel, cfg), Is.GreaterThan(0f), "the prior still steers the nose");
            Assert.That(Cost.FacingPriorCost(0f, s.vel, cfg), Is.EqualTo(0f).Within(1e-5f), "until it flies nose-first");
            Assert.That(Cost.FacingPriorCost(s.yaw, new float2(0.001f, 0f), cfg), Is.EqualTo(0f), "near rest the nose is free");
        }

        [Test]
        public void TargetlessAnchored_CollapsesToThePriors()
        {
            // No enemy (yaw NaN) with sentence slots armed — the slots drop instead of throwing or tracking garbage.
            var input = new CostInput
            {
                enemyYaw = float.NaN,
                sentence = new IntentSentence
                {
                    aim = new AimSlot { armed = true, weight = 1f },
                    pos = new PosSlot { armed = true, setpoint = 5f, weight = 1f },
                },
            };
            var ctx = Cost.EvalContext.Create(default, input, BareConfig(), 0);
            Assert.That(float.IsNaN(ctx.facingTarget), Is.True, "no anchor → no facing target (FacingCost reads NaN as 0)");
            Assert.That(ctx.posWeightScale, Is.EqualTo(0f), "no anchor → the position term drops");
        }
    }
}
#endif
