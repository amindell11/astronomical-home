using System;
using AI.Strategy;
using Movement;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs.Search
{
    /// <summary>The hunt for a target that concealed itself: press to where its last observed velocity led, sweep past that point at inspection distance, then give up. It flies planar references with no enemy anchor, so no combat ring or nose-cone cost applies; guns stay cold and the keystone held. Ended by its brain when the target shows, dies, or a decision binds another live ship.</summary>
    internal sealed class SearchLastSeen
    {
        private readonly SearchSettings settings;
        private float elapsed;
        private bool sweeping;
        private int lane;
        private float startAngle;
        private int passIndex;
        private Vector2 passPoint;

        internal SearchLastSeen(SearchSettings settings) =>
            this.settings = settings ? settings : throw new ArgumentNullException(nameof(settings));

        internal bool Active { get; private set; }
        internal bool GaveUp { get; private set; }
        internal ShipId Hunted { get; private set; }
        internal Vector2 PressPoint { get; private set; }

        internal void Begin(ShipId target, in Kinematics seen)
        {
            Active = true;
            GaveUp = false;
            elapsed = 0f;
            sweeping = false;
            Hunted = target;
            PressPoint = seen.pos + seen.vel * settings.pressLeadSeconds;
        }

        internal void End()
        {
            Active = false;
            GaveUp = false;
        }

        internal bool StillHidden(IShipRegistry registry) =>
            registry.TryGetShip(Hunted, out var ship)
            && ship && ship.gameObject.activeInHierarchy && ship.Lock.IsConcealed;

        internal void Advance(in Kinematics self, float deltaTime)
        {
            if (!Active || GaveUp) return;
            elapsed += deltaTime;
            if (elapsed >= settings.giveUpSeconds)
            {
                GaveUp = true;
                return;
            }

            if (!sweeping)
            {
                if (Vector2.Distance(self.pos, PressPoint) > settings.inspectionDistance) return;
                var fromPress = self.pos - PressPoint;
                var cross = fromPress.x * self.vel.y - fromPress.y * self.vel.x;
                lane = cross >= 0f ? 1 : -1;
                startAngle = Mathf.Atan2(fromPress.y, fromPress.x);
                passIndex = 0;
                sweeping = true;
                passPoint = PassPoint(passIndex);
            }

            if (Vector2.Distance(self.pos, passPoint) > settings.passArrivalRadius) return;
            passIndex++;
            if (passIndex >= settings.sweepPasses)
            {
                GaveUp = true;
                return;
            }

            passPoint = PassPoint(passIndex);
        }

        internal BrainDecision Fly(in Kinematics self, float maxSpeed)
        {
            if (!Active || GaveUp)
                throw new InvalidOperationException("The last-seen search flies only while it is hunting.");
            var waypoint = sweeping ? passPoint : PressPoint;
            var velocity = (waypoint - self.pos).normalized * (settings.speedFraction * maxSpeed);
            return new BrainDecision(NavObjective.LastSeen(Hunted, velocity), keystone: KeystoneUse.Hold);
        }

        private Vector2 PassPoint(int index)
        {
            var step = 2f * Mathf.PI / settings.sweepPasses;
            return PressPoint + settings.inspectionDistance * Direction(startAngle + lane * step * (index + 1));
        }

        private static Vector2 Direction(float radians) => new(Mathf.Cos(radians), Mathf.Sin(radians));
    }
}
