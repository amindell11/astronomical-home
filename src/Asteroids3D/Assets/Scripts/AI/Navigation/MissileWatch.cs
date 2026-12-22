using System.Collections.Generic;
using AI.Navigation.MPC;
using Combat.Targeting;
using Movement;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Navigation
{
    internal sealed class MissileWatch
    {
        internal const float ReactionDelay = 0.4f;
        private const float ClosingSpeedFloor = 15f;
        private double firstSight = double.NaN;
        private ITrackingMissile planned;

        internal void Reset()
        {
            firstSight = double.NaN;
            planned = null;
        }

        internal MissileThreat Observe(in Kinematics self, IReadOnlyList<ITrackingMissile> trackers,
            double now, bool fighting, out bool changed)
        {
            changed = false;
            if (trackers.Count == 0)
            {
                Reset();
                return default;
            }

            if (double.IsNaN(firstSight)) firstSight = now;
            if (!fighting || now - firstSight < ReactionDelay - 1e-6)
            {
                planned = null;
                return default;
            }

            var missile = MostUrgentTracker(in self, trackers, out _);
            changed = missile != planned;
            planned = missile;

            var kin = missile.Kinematics;
            var homing = missile.Homing;
            return new MissileThreat
            {
                active = 1,
                pos = kin.pos,
                vel = kin.vel,
                nose = kin.Forward,
                topSpeed = homing.topSpeed,
                acceleration = homing.acceleration,
                turnRateRad = homing.turnRateRad,
                halfConeCos = math.cos(homing.halfConeRad),
                hitRadius = homing.hitRadius,
                secondsLeft = homing.secondsLeft,
                navGain = homing.navGain,
                previousLos = homing.previousLos,
            };
        }

        internal static ITrackingMissile MostUrgentTracker(in Kinematics self,
            IReadOnlyList<ITrackingMissile> trackers, out float timeToImpact)
        {
            ITrackingMissile mostUrgent = null;
            timeToImpact = float.PositiveInfinity;
            for (var i = 0; i < trackers.Count; i++)
            {
                var missile = trackers[i];
                var kin = missile.Kinematics;
                var t = TimeToImpact(in self, in kin);
                if (t >= timeToImpact) continue;
                timeToImpact = t;
                mostUrgent = missile;
            }
            return mostUrgent;
        }

        private static float TimeToImpact(in Kinematics self, in Kinematics missile)
        {
            var los = self.pos - missile.pos;
            var range = los.magnitude;
            var closing = range > 1e-4f ? Vector2.Dot(missile.vel - self.vel, los / range) : 0f;
            return range / Mathf.Max(closing, ClosingSpeedFloor);
        }
    }
}
