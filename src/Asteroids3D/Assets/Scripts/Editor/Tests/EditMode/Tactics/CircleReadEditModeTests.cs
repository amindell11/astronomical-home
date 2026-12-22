using AI.Tactics;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Tactics
{
    [Category("AI")]
    public class CircleReadEditModeTests
    {
        private const float Step = 0.02f;
        private const float Radius = 18f;
        private const float TurnRate = 55f;
        private static readonly Vector2 Centre = new(23f, -11f);

        [TestCase(1f)]
        [TestCase(-1f)]
        public void HeldCircle_PredictsThePointAhead(float sign)
        {
            var read = new CircleRead();
            const float seconds = 6f;
            var angle = Fly(read, 0f, sign * TurnRate, seconds);
            Assert.That(read.HeldDegrees, Is.GreaterThan(280f));
            Assert.That(read.HasCircle, Is.True);

            var opposite = read.PointAfter(180f / TurnRate);
            Assert.That(Vector2.Distance((opposite + Point(angle)) / 2f, Centre), Is.LessThan(0.05f));
            var ahead = read.PointAfter(1.2f);
            Assert.That(Vector2.Distance(ahead, Point(angle + sign * TurnRate * 1.2f)), Is.LessThan(0.05f));
        }

        [TestCase(0f)]
        [TestCase(45f)]
        public void StraightOrWeaving_NeverHoldsACircle(float turnRate)
        {
            var read = new CircleRead();
            var pos = Vector2.zero;
            var angle = 0f;
            for (var step = 0; step < 400; step++)
            {
                angle += (step / 50 % 2 == 0 ? 1f : -1f) * turnRate * Step;
                var vel = (Point(angle) - Centre).normalized * 15f;
                read.Observe(pos, vel, Step);
                pos += vel * Step;
                Assert.That(read.HeldDegrees, Is.LessThanOrEqualTo(turnRate));
            }
        }

        [TestCase(-TurnRate)]
        [TestCase(0f)]
        public void ReversingOrStopping_DropsThePreviousSweep(float nextRate)
        {
            var read = new CircleRead();
            var angle = Fly(read, 0f, TurnRate, 6f);
            Assert.That(read.HeldDegrees, Is.GreaterThan(280f));

            var pos = Point(angle);
            var heading = angle + 90f;
            for (var step = 0; step < 75; step++)
            {
                heading += nextRate * Step;
                var velocity = Quaternion.Euler(0f, 0f, heading) * Vector2.right * (Radius * TurnRate * Mathf.Deg2Rad);
                pos += (Vector2)velocity * Step;
                read.Observe(pos, velocity, Step);
            }
            Assert.That(read.HeldDegrees, Is.LessThanOrEqualTo(Mathf.Abs(nextRate) * 1.5f));
        }

        private static float Fly(CircleRead read, float angle, float rate, float seconds)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / Step); step++)
            {
                angle += rate * Step;
                var pos = Point(angle);
                var velocity = Vector2.Perpendicular(pos - Centre) * (rate * Mathf.Deg2Rad);
                read.Observe(pos, velocity, Step);
            }
            return angle;
        }

        private static Vector2 Point(float angle) =>
            Centre + Radius * new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
    }
}
