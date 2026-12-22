using UnityEngine;

namespace AI.Tactics
{
    internal sealed class CircleRead
    {
        private const float SmoothSeconds = 0.3f;
        private const float LapseSeconds = 0.8f;
        private const float MinSpeed = 6f;
        private const float MinTurnRate = 15f;

        private Vector2 previousVelocity;
        private Vector2 centre;
        private Vector2 radial;
        private float turnRate;
        private float lapse;
        private int turnSign;

        public float HeldDegrees { get; private set; }
        public bool HasCircle { get; private set; }

        public void Observe(Vector2 pos, Vector2 vel, float dt)
        {
            var speed = vel.magnitude;
            var moving = speed > MinSpeed;
            var rate = moving && previousVelocity != Vector2.zero ? Vector2.SignedAngle(previousVelocity, vel) / dt : 0f;
            previousVelocity = moving ? vel : Vector2.zero;
            turnRate = Mathf.Lerp(turnRate, rate, 1f - Mathf.Exp(-dt / SmoothSeconds));
            var sign = turnRate > 0f ? 1 : turnRate < 0f ? -1 : 0;
            if (sign != 0 && turnSign != 0 && sign != turnSign)
            {
                HeldDegrees = 0f;
                turnSign = 0;
            }

            var turnSpeed = Mathf.Abs(turnRate);
            var radius = speed / (turnSpeed * Mathf.Deg2Rad);
            HasCircle = moving && turnSpeed > MinTurnRate && radius is >= 6f and <= 45f;
            if (!HasCircle)
            {
                lapse += dt;
                if (lapse > LapseSeconds)
                {
                    HeldDegrees = 0f;
                    turnSign = 0;
                }
                return;
            }

            lapse = 0f;
            turnSign = sign;
            HeldDegrees += turnSpeed * dt;
            radial = -Vector2.Perpendicular(vel / speed) * (sign * radius);
            centre = pos - radial;
        }

        public Vector2 PointAfter(float seconds)
        {
            var angle = turnRate * seconds * Mathf.Deg2Rad;
            var sin = Mathf.Sin(angle);
            var cos = Mathf.Cos(angle);
            return centre + new Vector2(radial.x * cos - radial.y * sin, radial.x * sin + radial.y * cos);
        }

        public void Reset()
        {
            previousVelocity = Vector2.zero;
            turnRate = 0f;
            lapse = 0f;
            turnSign = 0;
            HeldDegrees = 0f;
            HasCircle = false;
        }
    }
}
