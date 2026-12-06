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

        public static Vector3 TangentialReleaseKick(Vector3 bodyVelocity, Vector3 anchorVelocity, Vector3 radialDir,
            float kickScale)
        {
            if (kickScale <= 0f) return Vector3.zero;
            // Keep the in-plane speed. WorldDirOnPlane would normalize it away.
            var rel = GamePlane.PlaneDirToWorld(GamePlane.WorldDirToPlane(bodyVelocity - anchorVelocity));
            var radial = GamePlane.WorldDirOnPlane(radialDir);
            if (radial.sqrMagnitude <= 1e-6f) return Vector3.zero;
            radial.Normalize();
            var tangent = rel - radial * Vector3.Dot(rel, radial);
            return tangent * kickScale;
        }
    }
}
