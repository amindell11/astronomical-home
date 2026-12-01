using AI.Scanning;
using Movement;
using UnityEngine;

namespace AI.Navigation.Flight
{
    /// <summary>
    /// Deterministic 2D velocity-obstacle avoidance over <see cref="ObstacleScan"/>. Returns the desired
    /// velocity untouched when space is clear; when blocked or penetrating, picks the closest collision-free
    /// candidate with left/right side-commitment hysteresis to prevent head-on dithering.
    /// </summary>
    public sealed class VelocityAvoidance
    {
        private const int MaxCircles = 96;
        private const float HorizonSeconds = 1.8f;
        private const float GrazingBand = 0.6f;
        private const float ClearResetSeconds = 0.25f;
        private const float SideFlipPenalty = 0.18f;
        private const float VelSmoothWeight = 0.08f;
        private const float SideDeadzone = 0.15f;

        private static readonly float[] AngleOffsetsDeg =
        {
            0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f,
            75f, -75f, 90f, -90f, 110f, -110f, 135f, -135f, 160f, -160f, 180f,
        };

        private static readonly float[] SpeedScales = { 1f, 0.65f, 0.35f };

        private struct ObstacleCircle
        {
            public Vector2 pos;
            public Vector2 vel;
            public float radius;
            public bool friendly;
        }

        private readonly ObstacleCircle[] circles = new ObstacleCircle[MaxCircles];
        private int lastAvoidSide;
        private float clearTime;
        private float friendlySeparationRadius;
        private float friendlySeparationWeight;

        public void Reset()
        {
            lastAvoidSide = 0;
            clearTime = 0f;
        }

        public Vector2 Resolve(in Kinematics self, in Dynamics dynamics, Vector2 desiredVel,
            in ObstacleScan scan, bool enableAvoidance, bool multiSphere, float safetyMargin,
            float dt, out bool avoiding, float separationRadius = 0f, float separationWeight = 0f)
        {
            var maxSpeed = dynamics.maxSpeed > 0f ? dynamics.maxSpeed : 20f;
            var clampedDesired = Vector2.ClampMagnitude(desiredVel, maxSpeed);

            if (!enableAvoidance || scan.count <= 0 || scan.buffer == null)
            {
                DecaySide(dt);
                avoiding = false;
                return clampedDesired;
            }

            friendlySeparationRadius = separationRadius;
            friendlySeparationWeight = separationWeight;
            var circleCount = Flatten(in scan, multiSphere);
            if (circleCount == 0)
            {
                DecaySide(dt);
                avoiding = false;
                return clampedDesired;
            }

            var hullRadius = dynamics.shipRadius + Mathf.Max(safetyMargin, 0f);
            Evaluate(self.pos, clampedDesired, hullRadius, circleCount,
                out var desiredCollides, out var penetrating, out var escapeDir, out var separationPenalty);

            if (!desiredCollides && !penetrating && separationPenalty < 0.05f)
            {
                DecaySide(dt);
                avoiding = false;
                return clampedDesired;
            }

            clearTime = 0f;
            var refDir = clampedDesired.sqrMagnitude > 0.25f
                ? clampedDesired.normalized
                : self.vel.sqrMagnitude > 0.25f
                    ? self.vel.normalized
                    : self.Forward;
            var baseSpeed = clampedDesired.magnitude;
            if ((penetrating || desiredCollides || separationPenalty >= 0.05f) && baseSpeed < 0.4f * maxSpeed)
                baseSpeed = 0.45f * maxSpeed;

            var maxSpeedSq = maxSpeed * maxSpeed;
            var bestVel = clampedDesired;
            var bestScore = ScoreCandidate(self.pos, self.vel, clampedDesired, clampedDesired,
                refDir, hullRadius, maxSpeedSq, circleCount);

            var zeroScore = ScoreCandidate(self.pos, self.vel, clampedDesired, Vector2.zero,
                refDir, hullRadius, maxSpeedSq, circleCount);
            if (zeroScore < bestScore)
            {
                bestScore = zeroScore;
                bestVel = Vector2.zero;
            }

            if (penetrating && escapeDir.sqrMagnitude > 1e-4f)
            {
                var escapeVel = escapeDir.normalized * Mathf.Min(Mathf.Max(baseSpeed, 0.4f * maxSpeed), maxSpeed);
                var escapeScore = ScoreCandidate(self.pos, self.vel, clampedDesired, escapeVel,
                    refDir, hullRadius, maxSpeedSq, circleCount);
                if (escapeScore < bestScore)
                {
                    bestScore = escapeScore;
                    bestVel = escapeVel;
                }
            }

            if (baseSpeed > 0.1f)
            {
                for (var a = 0; a < AngleOffsetsDeg.Length; a++)
                {
                    var dir = Rotate(refDir, AngleOffsetsDeg[a] * Mathf.Deg2Rad);
                    for (var s = 0; s < SpeedScales.Length; s++)
                    {
                        var candidate = dir * (baseSpeed * SpeedScales[s]);
                        var score = ScoreCandidate(self.pos, self.vel, clampedDesired, candidate,
                            refDir, hullRadius, maxSpeedSq, circleCount);
                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestVel = candidate;
                        }
                    }
                }
            }

            var bestSpeed = bestVel.magnitude;
            if (bestSpeed > 0.25f)
            {
                var cross = refDir.x * bestVel.y - refDir.y * bestVel.x;
                if (Mathf.Abs(cross) > SideDeadzone * bestSpeed)
                    lastAvoidSide = cross > 0f ? 1 : -1;
            }

            avoiding = (bestVel - clampedDesired).sqrMagnitude > 0.25f || penetrating;
            return Vector2.ClampMagnitude(bestVel, maxSpeed);
        }

        private float ScoreCandidate(Vector2 shipPos, Vector2 shipVel, Vector2 desiredVel, Vector2 candidate,
            Vector2 refDir, float hullRadius, float maxSpeedSq, int circleCount)
        {
            var penalty = Evaluate(shipPos, candidate, hullRadius, circleCount, out _, out _, out _, out _);
            var track = (candidate - desiredVel).sqrMagnitude / maxSpeedSq;
            var smooth = VelSmoothWeight * (candidate - shipVel).sqrMagnitude / maxSpeedSq;

            var sidePenalty = 0f;
            if (lastAvoidSide != 0)
            {
                var speed = candidate.magnitude;
                if (speed > 0.25f)
                {
                    var cross = refDir.x * candidate.y - refDir.y * candidate.x;
                    if (cross * lastAvoidSide < -SideDeadzone * speed)
                        sidePenalty = SideFlipPenalty;
                }
            }

            return penalty + track + smooth + sidePenalty;
        }

        private float Evaluate(Vector2 shipPos, Vector2 candidate, float hullRadius, int circleCount,
            out bool collides, out bool penetrating, out Vector2 escapeDir, out float separationPenalty)
        {
            collides = false;
            penetrating = false;
            escapeDir = Vector2.zero;
            var penalty = 0f;
            separationPenalty = 0f;

            for (var i = 0; i < circleCount; i++)
            {
                var obs = circles[i];
                var toObs = obs.pos - shipPos;
                var distSq = toObs.sqrMagnitude;
                var combinedR = obs.radius + hullRadius;
                var combinedRSq = combinedR * combinedR;
                var relVel = candidate - obs.vel;
                if (obs.friendly && friendlySeparationRadius > 0f && friendlySeparationWeight > 0f)
                {
                    var futureDist = (toObs - relVel * HorizonSeconds).magnitude;
                    var proximity = Mathf.Clamp01((combinedR + friendlySeparationRadius - futureDist) / friendlySeparationRadius);
                    separationPenalty += friendlySeparationWeight * proximity * proximity;
                }

                if (distSq < combinedRSq)
                {
                    penetrating = true;
                    var dist = Mathf.Sqrt(distSq);
                    var outward = dist > 1e-4f ? -toObs / dist : Vector2.up;
                    var depth = combinedR - dist;
                    escapeDir += outward * (1f + depth);

                    var outSpeed = Vector2.Dot(relVel, outward);
                    if (outSpeed < 2f)
                        penalty += 100f + 40f * depth + 15f * (2f - outSpeed);
                    else
                        penalty += 5f * depth;
                    continue;
                }

                var speedSq = relVel.sqrMagnitude;
                if (speedSq < 1e-6f) continue;

                var b = Vector2.Dot(-toObs, relVel);
                if (b >= 0f) continue;

                var tClosest = -b / speedSq;
                var dClosestSq = distSq - (b * b) / speedSq;

                if (dClosestSq < combinedRSq)
                {
                    var ttc = tClosest - Mathf.Sqrt(Mathf.Max(0f, combinedRSq - dClosestSq) / speedSq);
                    if (ttc < HorizonSeconds)
                    {
                        collides = true;
                        var urgency = 1f - Mathf.Clamp01(ttc / HorizonSeconds);
                        penalty += 15f + 60f * urgency * urgency;
                    }
                    continue;
                }

                var softR = combinedR + GrazingBand;
                if (tClosest < HorizonSeconds && dClosestSq < softR * softR)
                {
                    var clearance = Mathf.Sqrt(dClosestSq) - combinedR;
                    var grazing = 1f - Mathf.Clamp01(clearance / GrazingBand);
                    penalty += 0.15f * grazing * grazing;
                }
            }

            return penalty + separationPenalty;
        }

        private int Flatten(in ObstacleScan scan, bool multiSphere)
        {
            var written = 0;
            var count = scan.count;
            for (var i = 0; i < count; i++)
            {
                var obs = scan.buffer[i];
                if (obs.UsesLobes(multiSphere))
                {
                    if (written + obs.lobeCount > MaxCircles) break;
                    for (var k = 0; k < obs.lobeCount; k++)
                    {
                        var lobe = obs.Lobe(k);
                        circles[written++] = new ObstacleCircle
                        {
                            pos = lobe.center,
                            vel = obs.velocity,
                            radius = lobe.radius,
                        };
                    }
                }
                else
                {
                    if (written + 1 > MaxCircles) break;
                    circles[written++] = new ObstacleCircle
                    {
                        pos = obs.position,
                        vel = obs.velocity,
                        radius = obs.radius,
                        friendly = obs.isFriendly,
                    };
                }
            }
            return written;
        }

        private void DecaySide(float dt)
        {
            if (lastAvoidSide == 0) return;
            clearTime += Mathf.Max(dt, 0f);
            if (clearTime >= ClearResetSeconds)
            {
                lastAvoidSide = 0;
                clearTime = 0f;
            }
        }

        private static Vector2 Rotate(Vector2 v, float rad)
        {
            var c = Mathf.Cos(rad);
            var s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
