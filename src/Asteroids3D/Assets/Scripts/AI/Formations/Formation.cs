using UnityEngine;

namespace AI.Formations
{
    /// <summary>
    /// The body a wave's slots are fixed in. It moves and wheels on its own;
    /// a ship position-holds a point in it and can still be shoved off.
    /// </summary>
    public sealed class Formation
    {
        internal Vector2 pos;
        internal float headingDeg;
        internal Vector2 vel;
        internal float turnRateDeg;
        internal float stamp;

        internal void Place(Vector2 pos, float headingDeg, float now)
        {
            this.pos = pos;
            this.headingDeg = headingDeg;
            vel = Vector2.zero;
            turnRateDeg = 0f;
            stamp = now;
        }

        internal void Advance(float now, Vector2 goal, float goalHeadingDeg, float maxSpeed, float maxTurnDeg)
        {
            var dt = now - stamp;
            if (dt <= 0f) return;

            vel = Vector2.ClampMagnitude(goal - pos, maxSpeed);
            var maxStep = maxTurnDeg * dt;
            var step = Mathf.Clamp(Mathf.DeltaAngle(headingDeg, goalHeadingDeg), -maxStep, maxStep);
            turnRateDeg = step / dt;
            headingDeg += step;
            pos += vel * dt;
            stamp = now;
        }

        internal Vector2 ToWorld(Vector2 local, float now)
        {
            Basis(now, out var origin, out var forward, out var right);
            return origin + local.x * right + local.y * forward;
        }

        internal Vector2 VelocityAt(Vector2 local, float now) => VelocityAt(local, Vector2.zero, now);

        internal Vector2 VelocityAt(Vector2 local, Vector2 localVel, float now)
        {
            Basis(now, out _, out var forward, out var right);
            var offset = local.x * right + local.y * forward;
            var omega = turnRateDeg * Mathf.Deg2Rad;
            var worldLocalVel = localVel.x * right + localVel.y * forward;
            return vel + omega * Vector2.Perpendicular(offset) + worldLocalVel;
        }

        internal float HeadingAt(float now) => headingDeg + turnRateDeg * (now - stamp);

        // Perpendicular is counter-clockwise; its opposite is the frame's right.
        private void Basis(float now, out Vector2 origin, out Vector2 forward, out Vector2 right)
        {
            var rad = HeadingAt(now) * Mathf.Deg2Rad;
            forward = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
            right = -Vector2.Perpendicular(forward);
            origin = pos + vel * (now - stamp);
        }
    }
}
