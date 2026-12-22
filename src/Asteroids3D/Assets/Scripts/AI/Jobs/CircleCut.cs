using AI.Navigation.MPC;
using AI.Strategy;
using AI.Tactics;
using Movement;
using Ships.Command;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    internal sealed class CircleCut
    {
        private const float CrawlSpeed = 3f;
        private const float DashSeconds = 3f;
        private const float MinDistance = 10f;
        private const float MaxDistance = 50f;
        private const float ClockTolerance = 0.00001f;

        private enum Phase { Idle, Windup, Dash, Recover }

        private Phase phase;
        private ShipId target;
        private Vector2 point;
        private Vector2 heading;
        private Vector2 recoveryVelocity;
        private float dashSpeed;
        private double phaseStarted;
        private double lastStarted = double.NegativeInfinity;

        public bool Active => phase != Phase.Idle;
        public Posture? CommittedPosture => phase switch
        {
            Phase.Windup or Phase.Dash => Posture.Committing,
            Phase.Recover => Posture.Spent,
            _ => null,
        };

        public bool BlocksStart(double now, float cooldown) => Active || now - lastStarted + ClockTolerance < cooldown;

        public static bool TryPickPoint(CircleRead read, Vector2 from, float maxSpeed, Temper temper, out Vector2 point)
        {
            point = read.PointAfter(0f);
            for (var i = 0; i < 2; i++)
                point = read.PointAfter(temper.cutWindup + Vector2.Distance(from, point) / (0.85f * maxSpeed));
            var distance = Vector2.Distance(from, point);
            return distance >= MinDistance && distance <= MaxDistance;
        }

        public void Start(ShipId anchor, Vector2 from, Vector2 cutPoint, float maxSpeed, double now)
        {
            target = anchor;
            point = cutPoint;
            heading = (point - from).normalized;
            dashSpeed = maxSpeed;
            lastStarted = now;
            Enter(Phase.Windup, now);
        }

        public void Advance(in Kinematics self, Temper temper, double now)
        {
            if (phase == Phase.Windup && Elapsed(now) >= temper.cutWindup)
                Enter(Phase.Dash, now);
            if (phase == Phase.Dash && (Elapsed(now) >= DashSeconds
                || Vector2.Dot(self.pos - point, heading) >= temper.cutOvershoot))
            {
                recoveryVelocity = self.vel * 0.5f;
                Enter(Phase.Recover, now);
            }
            if (phase == Phase.Recover && Elapsed(now) >= temper.cutRecover)
                Cancel();
        }

        public BrainDecision Fly()
        {
            var velocity = phase == Phase.Recover ? recoveryVelocity
                : heading * (phase == Phase.Windup ? Mathf.Min(dashSpeed, CrawlSpeed) : dashSpeed);
            var nav = NavObjective.Anchored(target).Planar(velocity).Facing(0f, 0f).Squad(SquadMod.Cut);
            var fires = phase == Phase.Dash;
            return new BrainDecision(nav, fires, fires, KeystoneUse.Hold);
        }

        public void Cancel() => phase = Phase.Idle;

        public void Reset()
        {
            Cancel();
            lastStarted = double.NegativeInfinity;
        }

        private double Elapsed(double now) => now - phaseStarted + ClockTolerance;

        private void Enter(Phase next, double now)
        {
            phase = next;
            phaseStarted = now;
        }
    }
}
