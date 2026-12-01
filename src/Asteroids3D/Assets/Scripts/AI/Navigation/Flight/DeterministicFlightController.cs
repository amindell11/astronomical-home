using AI.Navigation.MPC;
using Movement;
using Ships.Command;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Navigation.Flight
{
    /// <summary>
    /// Three-layer deterministic flight controller (Guidance -> VelocityAvoidance -> FlightAutopilot)
    /// executing the same <see cref="MpcInputs"/> seam as <see cref="Mpc"/> so formations and combat jobs
    /// can be flown and A/B tested directly against the legacy solver.
    /// </summary>
    public sealed class DeterministicFlightController
    {
        private const float PlanProjectionSeconds = 1f;
        private const float MinAimAuthority = 0.01f;
        private const float TravelFaceSpeedSq = 0.25f;

        private readonly VelocityAvoidance avoidance = new();
        private bool inTransit;

        public Vector2 LastDesiredVelocity { get; private set; }
        public Vector2 LastSafeVelocity { get; private set; }
        public FlightStage LastStage { get; private set; }
        public Vector2 LastTargetPoint { get; private set; }
        public bool HasLastTargetPoint { get; private set; }
        public Vector2? LastPlanEnd { get; private set; }

        public void Reset()
        {
            inTransit = false;
            avoidance.Reset();
            LastDesiredVelocity = Vector2.zero;
            LastSafeVelocity = Vector2.zero;
            LastStage = FlightStage.Idle;
            LastTargetPoint = Vector2.zero;
            HasLastTargetPoint = false;
            LastPlanEnd = null;
        }

        public FlightInput Solve(in MpcInputs inputs, in Dynamics dynamics, MpcSettings settings,
            in AimReference primaryAim, Vector2 evadeVelocity = default, float evadeUrgency = 0f)
        {
            var self = inputs.kinematics;
            var sentence = inputs.sentence;
            var hasAimCommand = sentence.aim.armed && sentence.aim.weight > MinAimAuthority;
            var hasFacingOverride = !float.IsNaN(inputs.facingRad);

            var desiredVel = Vector2.zero;
            var faceVelocity = false;
            var stage = FlightStage.Velocity;
            HasLastTargetPoint = false;

            if (sentence.pos.armed && Mathf.Abs(sentence.pos.weight) > MinAimAuthority
                && TryResolvePosTarget(in inputs, in self, out var targetPos, out var targetVel))
            {
                HasLastTargetPoint = true;
                LastTargetPoint = targetPos;

                if (sentence.pos.weight < 0f)
                {
                    var away = self.pos - targetPos;
                    var dir = away.sqrMagnitude > 1e-6f ? away.normalized : self.Forward;
                    desiredVel = dir * dynamics.maxSpeed;
                    inTransit = false;
                    faceVelocity = !hasAimCommand && !hasFacingOverride;
                }
                else
                {
                    ArrivalGuidance.Compute(in self, in dynamics, targetPos, targetVel,
                        hasAimCommand || hasFacingOverride, ref inTransit, out desiredVel, out faceVelocity);
                    stage = inTransit ? FlightStage.Transit : FlightStage.StationKeep;
                }
            }
            else
            {
                inTransit = false;
                if (!math.isnan(inputs.velocityReference.x))
                    desiredVel = new Vector2(inputs.velocityReference.x, inputs.velocityReference.y);
                else if (sentence.vel.armed && Mathf.Abs(sentence.vel.weight) > MinAimAuthority
                    && TryResolveVelSlot(in inputs, in self, out var slotVel))
                    desiredVel = slotVel;
            }

            if (evadeUrgency > 0.01f)
            {
                desiredVel = Vector2.Lerp(desiredVel, evadeVelocity, Mathf.Clamp01(evadeUrgency));
                stage = FlightStage.Evading;
            }

            var safeVel = avoidance.Resolve(in self, in dynamics, desiredVel, in inputs.obstacleScan,
                inputs.enableObstacleAvoidance, settings.multiSphereObstacles, settings.collisionSafetyMargin,
                inputs.dt, out var avoiding, settings.wingmanSeparationRadius, settings.wWingmanSeparation);

            if (avoiding) stage = FlightStage.Evading;

            var yawTarget = ResolveYawTarget(in inputs, in self, in primaryAim, safeVel,
                hasFacingOverride, hasAimCommand, faceVelocity);

            LastDesiredVelocity = desiredVel;
            LastSafeVelocity = safeVel;
            LastStage = stage;
            LastPlanEnd = self.pos + safeVel * PlanProjectionSeconds;

            return FlightAutopilot.Compute(in self, in dynamics, safeVel, in yawTarget, settings);
        }

        private static AimReference ResolveYawTarget(in MpcInputs inputs, in Kinematics self,
            in AimReference primaryAim, Vector2 safeVel, bool hasFacingOverride, bool hasAimCommand,
            bool faceVelocity)
        {
            if (hasFacingOverride)
                return new AimReference(inputs.facingRad, 0f);

            if (faceVelocity && safeVel.sqrMagnitude > TravelFaceSpeedSq)
                return new AimReference(Mathf.Atan2(-safeVel.x, safeVel.y), 0f);

            if (hasAimCommand)
            {
                if (primaryAim.live)
                    return primaryAim;

                if (TryResolveReferent(inputs.sentence.aim.referent, in inputs,
                        out var aimPos, out var aimVel, out _))
                {
                    var yaw = Cost.WrapRadians(
                        Cost.AnchorYaw(new float2(self.pos.x, self.pos.y), aimPos, aimVel, inputs.projectileSpeed)
                        + inputs.sentence.aim.offsetRad);
                    return new AimReference(yaw, 0f);
                }
            }

            if (!hasAimCommand && safeVel.sqrMagnitude > TravelFaceSpeedSq)
                return new AimReference(Mathf.Atan2(-safeVel.x, safeVel.y), 0f);

            return AimReference.None;
        }

        private static bool TryResolvePosTarget(in MpcInputs inputs, in Kinematics self,
            out Vector2 targetPos, out Vector2 targetVel)
        {
            var posSlot = inputs.sentence.pos;
            if (!TryResolveReferent(posSlot.referent, in inputs, out var refPos, out var refVel, out var refYaw))
            {
                targetPos = default;
                targetVel = default;
                return false;
            }

            var frameAngle = FrameAngle(posSlot.frame, refYaw, refVel);
            var offsetAngle = frameAngle + posSlot.offsetThetaRad;
            var offsetDir = new Vector2(-Mathf.Sin(offsetAngle), Mathf.Cos(offsetAngle));
            var anchorPoint = new Vector2(refPos.x, refPos.y) + offsetDir * posSlot.offsetR;

            if (posSlot.setpoint > 1e-4f)
            {
                var radial = self.pos - anchorPoint;
                var radialDir = radial.sqrMagnitude > 1e-6f ? radial.normalized : -self.Forward;
                targetPos = anchorPoint + radialDir * posSlot.setpoint;
            }
            else
            {
                targetPos = anchorPoint;
            }

            targetVel = new Vector2(refVel.x, refVel.y);
            return true;
        }

        private static bool TryResolveVelSlot(in MpcInputs inputs, in Kinematics self, out Vector2 velRef)
        {
            var velSlot = inputs.sentence.vel;
            if (!TryResolveReferent(velSlot.referent, in inputs, out var refPos, out var refVel, out var refYaw))
            {
                velRef = default;
                return false;
            }

            float2 computed;
            if (velSlot.frame == ReferentFrame.Position)
            {
                computed = Cost.AnchoredVelocityRef(new float2(self.pos.x, self.pos.y),
                    refPos, refVel, velSlot.radialSpeed, velSlot.tangentialSpeed);
            }
            else
            {
                var angle = FrameAngle(velSlot.frame, refYaw, refVel);
                var fwd = new float2(-math.sin(angle), math.cos(angle));
                var side = new float2(fwd.y, -fwd.x);
                computed = refVel + velSlot.radialSpeed * fwd + velSlot.tangentialSpeed * side;
            }

            velRef = new Vector2(computed.x, computed.y);
            return true;
        }

        private static bool TryResolveReferent(int referent, in MpcInputs inputs,
            out float2 pos, out float2 vel, out float yaw)
        {
            switch (referent)
            {
                case 1:
                    pos = inputs.referent1.pos;
                    vel = inputs.referent1.vel;
                    yaw = inputs.referent1.yaw;
                    return inputs.referent1.valid;
                case 2:
                    pos = inputs.referent2.pos;
                    vel = inputs.referent2.vel;
                    yaw = inputs.referent2.yaw;
                    return inputs.referent2.valid;
                case 3:
                    pos = inputs.referent3.pos;
                    vel = inputs.referent3.vel;
                    yaw = inputs.referent3.yaw;
                    return inputs.referent3.valid;
                default:
                    pos = inputs.enemyPos;
                    vel = inputs.enemyVel;
                    yaw = inputs.enemyYaw;
                    return !math.isnan(inputs.enemyYaw);
            }
        }

        private static float FrameAngle(ReferentFrame frame, float refYaw, float2 refVel)
        {
            switch (frame)
            {
                case ReferentFrame.Facing:
                    return refYaw;
                case ReferentFrame.Velocity:
                    return math.lengthsq(refVel) > 1e-4f ? math.atan2(-refVel.x, refVel.y) : 0f;
                default:
                    return 0f;
            }
        }
    }
}
