#if UNITY_EDITOR
using AI;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Unity.Mathematics;
using UnityEngine;
using Ships.Registry;
using AI.Strategy;

namespace Tests.EditMode
{
    /// <summary>Pins the intent-sentence additions: the POS term's normalization contract, frame resolution, the error-relative POS width law, the AIM (FacingCost) normalization contract, and the sentence-slot generalizations of idleness and the world velocity reference.</summary>
    [Category("MPC")]
    public class MpcIntentSentenceEditModeTests
    {
        private const float PosWidth = 10f;

        private static Config BareConfig() => new()
        {
            dt = 0.1f, horizon = 17,
            wFacing = 1f, facingWidth = 0.5f,
            wPos = 2f, posWidth = PosWidth,
            maxSpeedSq = 100f,
            wVelTrack = 5f,
        };

        private static IntentSentence PosSentence(float offsetR, float offsetThetaRad, float setpoint,
            float weight, ReferentFrame frame = ReferentFrame.Position) =>
            new()
            {
                pos = new PosSlot
                {
                    armed = true,
                    offsetR = offsetR,
                    offsetThetaRad = offsetThetaRad,
                    setpoint = setpoint,
                    weight = weight,
                    frame = frame,
                },
            };

        // ---- POS normalization contract (rule 6: 0-1-ish per step, tested not asserted) ----

        [Test]
        public void RingCost_ZeroAtThePoint_AndOnTheRing()
        {
            var point = new float2(3f, -4f);
            Assert.That(Cost.RingCost(point, point, setpoint: 0f, PosWidth), Is.EqualTo(0f),
                "setpoint 0 = be-at-point: standing on it costs nothing");
            Assert.That(Cost.RingCost(new float2(3f, 8f), point, setpoint: 12f, PosWidth), Is.EqualTo(0f).Within(1e-6f),
                "setpoint r₀ = hold-ring: standing anywhere on the ring costs nothing");
        }

        [Test]
        public void RingCost_HalfAtPosWidth_SaturatesBelowOne()
        {
            Assert.That(Cost.RingCost(new float2(PosWidth, 0f), float2.zero, 0f, PosWidth),
                Is.EqualTo(0.5f).Within(1e-5f), "posWidth is the half-cost error by construction");
            var far = Cost.RingCost(new float2(100f * PosWidth, 0f), float2.zero, 0f, PosWidth);
            Assert.That(far, Is.LessThan(1f), "the contract is a bounded 0-1 envelope");
            Assert.That(far, Is.GreaterThan(0.99f), "…that saturates toward 1, not a hard clip");
        }

        [Test]
        public void RingCost_SymmetricAboutTheRing()
        {
            // 5 m inside and 5 m outside a 20 m ring cost the same — the ring, not the point, is the geometry.
            var inside = Cost.RingCost(new float2(0f, 15f), float2.zero, 20f, PosWidth);
            var outside = Cost.RingCost(new float2(0f, 25f), float2.zero, 20f, PosWidth);
            Assert.That(inside, Is.EqualTo(outside).Within(1e-6f));
            Assert.That(inside, Is.GreaterThan(0f));
        }

        [Test]
        public void FacingCost_NormalizedZeroToOne()
        {
            Assert.That(Cost.FacingCost(0.3f, 0.3f, width: 0.5f), Is.EqualTo(0f), "on target costs nothing");
            Assert.That(Cost.FacingCost(math.PI, 0f, width: 0.5f), Is.EqualTo(1f).Within(1e-5f),
                "the worst possible error (π) is the 1.0 ceiling");
            Assert.That(Cost.FacingCost(0.5f, 0f, width: 0.5f),
                Is.LessThan(Cost.FacingCost(1.5f, 0f, width: 0.5f)), "monotone in error");
        }

        // ---- POS resolution: frames, invalidation ----

        [Test]
        public void PosPoint_PositionFrame_OffsetsInWorldAxes()
        {
            // θ = 0 points world +Y (the yaw-0 forward); the offset rides the anchor's position, not its pose.
            var input = new CostInput
            {
                enemyPos = new float2(0f, 10f),
                enemyYaw = 2f,   // pose must not matter in the position frame
                sentence = PosSentence(offsetR: 5f, offsetThetaRad: 0f, setpoint: 0f, weight: 1f),
            };
            var ctx = Cost.EvalContext.Create(default, input, BareConfig(), 0);
            Assert.That(ctx.posPoint.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(ctx.posPoint.y, Is.EqualTo(15f).Within(1e-5f));
            Assert.That(ctx.posWeightScale, Is.EqualTo(1f));
        }

        [Test]
        public void PosPoint_FacingFrame_RotatesWithTheAnchorNose()
        {
            // Anchor yaw π/2 (CCW, nose toward −X): a forward offset lands 5 m to its −X.
            var input = new CostInput
            {
                enemyPos = new float2(0f, 10f),
                enemyYaw = 0.5f * math.PI,
                sentence = PosSentence(5f, 0f, 0f, 1f, ReferentFrame.Facing),
            };
            var ctx = Cost.EvalContext.Create(default, input, BareConfig(), 0);
            Assert.That(ctx.posPoint.x, Is.EqualTo(-5f).Within(1e-5f));
            Assert.That(ctx.posPoint.y, Is.EqualTo(10f).Within(1e-5f));
        }

        [Test]
        public void PosPoint_VelocityFrame_FollowsTheAnchorVelocity_WorldFallbackAtRest()
        {
            var moving = new CostInput
            {
                enemyPos = new float2(0f, 10f),
                enemyVel = new float2(1f, 0f),
                enemyYaw = 0f,
                sentence = PosSentence(5f, 0f, 0f, 1f, ReferentFrame.Velocity),
            };
            // Step 0: forward-of-velocity = +X, so the point sits 5 m down-track of the extrapolated anchor.
            var ctx = Cost.EvalContext.Create(default, moving, BareConfig(), 0);
            Assert.That(ctx.posPoint.x, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(ctx.posPoint.y, Is.EqualTo(10f).Within(1e-4f));

            var atRest = moving;
            atRest.enemyVel = default;
            var restCtx = Cost.EvalContext.Create(default, atRest, BareConfig(), 0);
            Assert.That(restCtx.posPoint.y, Is.EqualTo(15f).Within(1e-4f),
                "near rest the velocity direction is meaningless — the frame falls back to world axes");
        }

        [Test]
        public void Pos_NoAnchor_DropsToWeightZero()
        {
            var input = new CostInput
            {
                enemyYaw = float.NaN,
                sentence = PosSentence(5f, 0f, 0f, 1f),
            };
            var ctx = Cost.EvalContext.Create(default, input, BareConfig(), 0);
            Assert.That(ctx.posWeightScale, Is.EqualTo(0f), "anchor invalidation is defined behavior, not an error");
            Assert.That(Cost.Pos(default, ctx, BareConfig()), Is.EqualTo(0f));
        }

        // ---- POS in the evaluated cost: signed weight, terminal ramp ----

        [Test]
        public void Pos_SignedWeight_FlipsToRepulsion()
        {
            var cfg = BareConfig();
            var attract = new CostInput { enemyPos = new float2(0f, 10f), enemyYaw = 0f, sentence = PosSentence(0f, 0f, 0f, 1f) };
            var repel = attract;
            repel.sentence = PosSentence(0f, 0f, 0f, -1f);

            var s = new State { pos = new float2(0f, 30f) };
            var attractCost = Cost.Pos(s, Cost.EvalContext.Create(s, attract, cfg, 0), cfg);
            var repelCost = Cost.Pos(s, Cost.EvalContext.Create(s, repel, cfg, 0), cfg);

            Assert.That(attractCost, Is.GreaterThan(0f));
            Assert.That(repelCost, Is.EqualTo(-attractCost).Within(1e-6f),
                "attract/repel is the weight's sign, not a discrete branch");
        }

        [Test]
        public void Pos_RidesTheTerminalRamp()
        {
            var cfg = BareConfig();
            cfg.terminalMultiplier = 10f;
            cfg.terminalCurve = 1f;
            var input = new CostInput
            {
                velocityReference = new float2(float.NaN, float.NaN),   // no tracker, no priors: POS is the only live term
                enemyPos = new float2(0f, 10f),
                enemyYaw = 0f,
                sentence = PosSentence(0f, 0f, 0f, 1f),
            };
            var s = new State { pos = new float2(0f, 40f) };

            var early = Cost.Evaluate(s, default, default, input, cfg, step: 0);
            var late = Cost.Evaluate(s, default, default, input, cfg, step: cfg.horizon - 1);
            Assert.That(early, Is.GreaterThan(0f));
            Assert.That(late, Is.EqualTo(early * (1f + cfg.terminalMultiplier)).Within(1e-3f).Percent,
                "POS is a state cost: it must scale with the terminal ramp like facing does");
        }

        // ---- Error-relative POS width (per-solve law; the floor is the asset posWidth) ----

        [Test]
        public void EffectivePosWidth_FloorsAtPosWidth_NearThePoint()
        {
            var input = new CostInput { enemyPos = new float2(0f, 10f), enemyYaw = 0f, sentence = PosSentence(0f, 0f, 0f, 1f) };
            var initial = new State { pos = new float2(0f, 8f) };   // err₀ = 2 → slope·err₀ under the floor
            Assert.That(Cost.EffectivePosWidth(initial, input, BareConfig(), slope: 0.65f), Is.EqualTo(PosWidth));
        }

        [Test]
        public void EffectivePosWidth_ScalesWithInitialError()
        {
            var input = new CostInput { enemyPos = new float2(0f, 90f), enemyYaw = 0f, sentence = PosSentence(0f, 0f, 0f, 1f) };
            Assert.That(Cost.EffectivePosWidth(default, input, BareConfig(), slope: 2f / 3f),
                Is.EqualTo(60f).Within(1e-4f), "the 90 m minefield leg gets the hand-tuned 60 — the ratio that set the slope");
        }

        [Test]
        public void EffectivePosWidth_ErrorIsSetpointRelative()
        {
            // 52 m from the point with a 12 m hold-ring: the ring error 40, not the raw distance, drives the width.
            var input = new CostInput { enemyPos = new float2(0f, 52f), enemyYaw = 0f, sentence = PosSentence(0f, 0f, 12f, 1f) };
            Assert.That(Cost.EffectivePosWidth(default, input, BareConfig(), slope: 0.65f),
                Is.EqualTo(26f).Within(1e-4f));
        }

        [Test]
        public void EffectivePosWidth_UnarmedUnresolvedOrDisabled_KeepsTheFloor()
        {
            var cfg = BareConfig();
            var far = new CostInput { enemyPos = new float2(0f, 100f), enemyYaw = 0f, sentence = PosSentence(0f, 0f, 0f, 1f) };

            Assert.That(Cost.EffectivePosWidth(default, new CostInput { enemyYaw = 0f }, cfg, 0.65f),
                Is.EqualTo(PosWidth), "POS unarmed → the width law never runs");

            var unresolved = far;
            unresolved.enemyYaw = float.NaN;
            Assert.That(Cost.EffectivePosWidth(default, unresolved, cfg, 0.65f),
                Is.EqualTo(PosWidth), "no anchor → the slot is silent, the width stays the floor");

            Assert.That(Cost.EffectivePosWidth(default, far, cfg, slope: 0f),
                Is.EqualTo(PosWidth), "slope 0 disables — fixed width is still expressible");
        }

        // ---- World-reference NaN sentinel ----

        [Test]
        public void NaNVelocityReference_DropsTheTrackerInsteadOfCommandingAStop()
        {
            var input = new CostInput
            {
                velocityReference = new float2(float.NaN, float.NaN),
                enemyPos = new float2(0f, 10f),
                enemyYaw = 0f,
                sentence = PosSentence(0f, 0f, 0f, 1f),
            };
            var ctx = Cost.EvalContext.Create(default, input, BareConfig(), 0);
            Assert.That(ctx.velTrackScale, Is.EqualTo(0f),
                "a sentence-only objective has no velocity command; tracking to zero would fight POS");
            Assert.That(math.any(math.isnan(ctx.velocityRef)), Is.False, "no NaN may reach the tracker math");
        }

        // ---- NavObjective: sentence authoring and the generalized idle gate ----

        private static readonly ShipId AnchorId = new(1);

        [Test]
        public void Builder_Position_ArmsThePosSlot()
        {
            var objective = (NavObjective)NavObjective.Anchored(AnchorId)
                .Position(offsetR: 3f, offsetThetaRad: 0.5f, setpoint: 12f, authority: 0.7f, ReferentFrame.Facing);

            Assert.That(objective.sentence.pos.armed, Is.True);
            Assert.That(objective.sentence.pos.offsetR, Is.EqualTo(3f));
            Assert.That(objective.sentence.pos.offsetThetaRad, Is.EqualTo(0.5f));
            Assert.That(objective.sentence.pos.setpoint, Is.EqualTo(12f));
            Assert.That(objective.sentence.pos.weight, Is.EqualTo(0.7f));
            Assert.That(objective.sentence.pos.frame, Is.EqualTo(ReferentFrame.Facing));
            Assert.That(objective.IsIdle, Is.False, "a POS-only objective must solve, not reset");
        }

        [Test]
        public void IsIdle_ArmedZeroWeightSentence_IsNotIdle()
        {
            // The drift-hold distinction: an explicit all-weights-0 sentence solves on the priors; only an absent one idles.
            var driftHold = (NavObjective)NavObjective.Anchored(AnchorId)
                .Facing(0f, 0f).Position(0f, 0f, 0f, 0f);
            Assert.That(driftHold.IsIdle, Is.False);
            Assert.That(NavObjective.Drift.IsIdle, Is.True);
        }
    }
}
#endif
