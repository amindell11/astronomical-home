using Substrate;
using UnityEngine;

namespace Combat.Weapons
{
    public static class AimTrim
    {
        public const float MaxDegrees = 1.5f;
        public const float FullTrimShipRadii = 3f;

        public static float TrimLimitDegrees(float cursorDistance, float shipRadius, float maxDegrees = MaxDegrees)
        {
            if (maxDegrees <= 0f) return 0f;
            if (shipRadius <= 0f) return maxDegrees;
            var t = Mathf.Clamp01((cursorDistance - shipRadius) / (shipRadius * (FullTrimShipRadii - 1f)));
            return maxDegrees * t;
        }

        public static float SignedTrimDegrees(Vector2 nose, Vector2 toCursor, float maxDegrees = MaxDegrees)
        {
            if (maxDegrees <= 0f || nose.sqrMagnitude <= 1e-6f || toCursor.sqrMagnitude <= 1e-6f) return 0f;
            return Mathf.Clamp(Vector2.SignedAngle(nose, toCursor), -maxDegrees, maxDegrees);
        }

        public static float TrimYawDegrees(Vector3 noseWorld, Vector3 originWorld, Vector3 targetWorld,
            float shipRadius, float maxDegrees = MaxDegrees)
        {
            if (maxDegrees <= 0f) return 0f;
            var nose = GamePlane.WorldDirOnPlane(noseWorld);
            var toTarget = GamePlane.WorldPointOnPlane(targetWorld) - GamePlane.WorldPointOnPlane(originWorld);
            if (nose.sqrMagnitude <= 1e-6f || toTarget.sqrMagnitude <= 1e-6f) return 0f;
            var limit = TrimLimitDegrees(toTarget.magnitude, shipRadius, maxDegrees);
            if (limit <= 0f) return 0f;
            return Mathf.Clamp(Vector3.SignedAngle(nose, toTarget, GamePlane.Normal), -limit, limit);
        }
    }
}
