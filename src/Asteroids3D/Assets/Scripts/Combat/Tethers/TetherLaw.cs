using Substrate;
using UnityEngine;

namespace Combat.Tethers
{
    public static class TetherLaw
    {
        public static float Reel(float length, float reelRate, float minLength, float dt)
        {
            if (length <= minLength || reelRate <= 0f) return length;
            return Mathf.Max(minLength, length - reelRate * dt);
        }

        public static float Tension(float distance, float length, float separationSpeed, float stiffness, float damping,
            float maxForce)
        {
            var stretch = distance - length;
            if (stretch <= 0f) return 0f;
            var raw = stiffness * stretch + damping * separationSpeed;
            if (raw <= 0f) return 0f;
            return maxForce > 0f ? Mathf.Min(raw, maxForce) : raw;
        }

        public static bool Overloaded(float distance, float length, float maxStretch) =>
            maxStretch > 0f && distance - length > maxStretch;

        public static Vector3 SlingshotDirection(Vector3 shooterPos, Vector3 shooterVel, Vector3 targetCenter,
            Vector3 hookPoint, float targetRadius, float clearance)
        {
            var toTarget = GamePlane.WorldDirToPlane(targetCenter - shooterPos);
            var dist = toTarget.magnitude;
            if (dist <= 1e-4f) return Vector3.zero;
            var radial = toTarget / dist;
            var safeRadius = Mathf.Max(0f, targetRadius) + Mathf.Max(0f, clearance);
            if (safeRadius <= 0f) return GamePlane.PlaneDirToWorld(radial);
            var right = new Vector2(radial.y, -radial.x);
            var latVel = Vector2.Dot(GamePlane.WorldDirToPlane(shooterVel), right);
            float side;
            if (Mathf.Abs(latVel) > 0.5f)
                side = latVel > 0f ? 1f : -1f;
            else
            {
                var hookSide = Vector2.Dot(GamePlane.WorldDirToPlane(hookPoint - targetCenter), right);
                side = hookSide < -1e-3f ? -1f : 1f;
            }

            var sinTheta = Mathf.Clamp(safeRadius / dist, 0f, 0.96f);
            var cosTheta = Mathf.Sqrt(1f - sinTheta * sinTheta);
            var dir2 = radial * cosTheta + right * (side * sinTheta);
            return GamePlane.PlaneDirToWorld(dir2);
        }

        public static Vector3 WebThrowDirection(Vector3 bodyPos, Vector3 anchorPos, Vector3 targetPoint)
        {
            var aim = GamePlane.WorldDirToPlane(targetPoint - bodyPos);
            if (aim.sqrMagnitude <= 1e-6f)
                aim = GamePlane.WorldDirToPlane(bodyPos - anchorPos);
            if (aim.sqrMagnitude <= 1e-6f) return Vector3.zero;
            return GamePlane.PlaneDirToWorld(aim.normalized);
        }

        public static Vector3 WebThrowVelocityChange(Vector3 bodyPos, Vector3 bodyVel, Vector3 anchorPos,
            Vector3 targetPoint, float throwSpeed, float mass, float maxImpulse)
        {
            if (!(throwSpeed > 0f)) return Vector3.zero;
            var dir = WebThrowDirection(bodyPos, anchorPos, targetPoint);
            if (dir.sqrMagnitude <= 1e-6f) return Vector3.zero;
            var desired = dir * throwSpeed;
            var delta = desired - GamePlane.PlaneDirToWorld(GamePlane.WorldDirToPlane(bodyVel));
            if (!(maxImpulse > 0f)) return delta;
            if (!(mass > 0f)) return Vector3.zero;
            var cap = maxImpulse / mass;
            var mag = delta.magnitude;
            if (mag > cap && mag > 1e-8f)
                delta *= cap / mag;
            return delta;
        }

        public static Vector3 TangentialReleaseKick(Vector3 bodyVelocity, Vector3 anchorVelocity, Vector3 radialDir,
            float kickScale)
        {
            if (kickScale <= 0f) return Vector3.zero;
            var rel = GamePlane.WorldDirToPlane(bodyVelocity - anchorVelocity);
            var radial = GamePlane.WorldDirToPlane(radialDir);
            if (radial.sqrMagnitude <= 1e-6f) return Vector3.zero;
            radial.Normalize();
            var tangent = rel - radial * Vector2.Dot(rel, radial);
            return GamePlane.PlaneDirToWorld(tangent * kickScale);
        }
    }
}
