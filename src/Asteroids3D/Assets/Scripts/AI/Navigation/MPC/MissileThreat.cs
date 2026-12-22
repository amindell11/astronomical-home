using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MissileThreat
    {
        public byte active;
        public float2 pos;
        public float2 vel;
        public float2 nose;
        public float topSpeed;
        public float acceleration;
        public float turnRateRad;
        public float halfConeCos;
        public float hitRadius;
        public float secondsLeft;
        public float navGain;
        public float2 previousLos;

        internal struct RolloutState
        {
            internal byte alive;
            internal float2 pos;
            internal float2 vel;
            internal float2 nose;
            internal float2 previousLos;
            internal float secondsLeft;
            internal float closestGap;
            internal bool forgotTarget;
        }

        internal RolloutState Begin() => new()
        {
            alive = active,
            pos = pos,
            vel = vel,
            nose = nose,
            previousLos = previousLos,
            secondsLeft = secondsLeft,
            closestGap = float.PositiveInfinity,
        };

        internal float Advance(ref RolloutState missile, in State from, in State to, float hullRadius,
            in CostInput input, float time, float stepDt, bool concealed, bool terminal, float weight)
        {
            missile.forgotTarget |= concealed;
            var duration = math.min(stepDt, math.max(0f, missile.secondsLeft));
            var count = math.clamp((int)math.ceil(duration / 0.06f), 1, 4);
            var dt = duration / count;
            for (var i = 0; i < count && dt > 0f; i++)
            {
                var subTime = i * dt;
                var shipStart = math.lerp(from.pos, to.pos, subTime / stepDt);
                var shipEnd = math.lerp(from.pos, to.pos, (subTime + dt) / stepDt);
                var los = shipStart - missile.pos;
                var losDir = math.normalizesafe(los);
                var forward = math.normalizesafe(missile.vel, missile.nose);
                var tracking = CanTrack(in missile, forward, shipStart, losDir, in input, time + subTime);

                var desired = missile.nose;
                if (tracking && math.lengthsq(los) >= 0.01f)
                {
                    var change = Cross(missile.previousLos, losDir);
                    desired = math.lengthsq(missile.previousLos) == 0f
                        ? losDir
                        : math.normalizesafe(missile.nose + new float2(-missile.nose.y, missile.nose.x) * (navGain * change),
                            missile.nose);
                    missile.previousLos = losDir;
                }

                var turn = turnRateRad * dt;
                missile.nose = Turn(missile.nose, desired, turn);
                var speed = math.min(topSpeed, math.length(missile.vel) + acceleration * dt);
                missile.vel = (tracking ? Turn(forward, desired, turn) : forward) * speed;

                var start = missile.pos;
                var end = start + missile.vel * dt;
                var stop = float.PositiveInfinity;
                for (var rockIndex = 0; rockIndex < input.coverAsteroidCount; rockIndex++)
                {
                    var rock = input.coverAsteroids[rockIndex];
                    var rockStart = rock.position + rock.velocity * (time + subTime);
                    stop = math.min(stop, EntryFraction(start - rockStart, end - rockStart - rock.velocity * dt,
                        rock.radius + hitRadius));
                }

                var hitDistance = hullRadius + hitRadius;
                var relativeStart = start - shipStart;
                var relativeEnd = end - shipEnd;
                var hit = EntryFraction(relativeStart, relativeEnd, hitDistance);
                if (hit < stop && hit <= 1f)
                {
                    missile.pos = math.lerp(start, end, hit);
                    missile.alive = 0;
                    return weight;
                }

                var relativeStep = relativeEnd - relativeStart;
                var closest = -math.dot(relativeStart, relativeStep) / math.max(1e-12f, math.lengthsq(relativeStep));
                var fraction = math.min(1f, stop);
                var gap = math.length(relativeStart + relativeStep * math.clamp(closest, 0f, fraction)) - hitDistance;
                missile.closestGap = math.min(missile.closestGap, gap);
                missile.pos = math.lerp(start, end, fraction);
                if (stop <= 1f)
                {
                    missile.secondsLeft -= subTime + fraction * dt;
                    missile.alive = 0;
                    break;
                }
            }

            if (missile.alive != 0)
            {
                missile.secondsLeft -= duration;
                if (missile.secondsLeft <= 0f) missile.alive = 0;
            }

            if (weight == 0f || (missile.alive != 0 && !terminal)) return 0f;

            var scaledGap = math.max(0f, missile.closestGap) * 0.5f;
            var cost = weight * 0.25f * math.exp(-scaledGap * scaledGap);
            if (missile.alive == 0) return cost;

            var finalLos = to.pos - missile.pos;
            var finalLosDir = math.normalizesafe(finalLos);
            var closing = math.dot(missile.vel - to.vel, finalLosDir);
            if (closing > 0f && CanTrack(in missile, math.normalizesafe(missile.vel, missile.nose),
                    to.pos, finalLosDir, in input, time + stepDt))
                cost += weight * 0.25f * math.exp(-math.length(finalLos) / closing);
            return cost;
        }

        private bool CanTrack(in RolloutState missile, float2 forward, float2 target, float2 losDir,
            in CostInput input, float time) =>
            !missile.forgotTarget && math.dot(forward, losDir) >= halfConeCos
                && Actuators.HasClearLos(missile.pos, target, input.coverAsteroids, input.coverAsteroidCount, time);

        private static float Cross(float2 a, float2 b) => a.x * b.y - a.y * b.x;

        private static float2 Turn(float2 from, float2 toward, float limit)
        {
            var angle = math.clamp(math.atan2(Cross(from, toward), math.dot(from, toward)), -limit, limit);
            math.sincos(angle, out var sin, out var cos);
            return new float2(from.x * cos - from.y * sin, from.x * sin + from.y * cos);
        }

        private static float EntryFraction(float2 start, float2 end, float radius)
        {
            var outside = math.lengthsq(start) - radius * radius;
            if (outside <= 0f) return 0f;
            var delta = end - start;
            var lengthSq = math.lengthsq(delta);
            var approach = -math.dot(start, delta);
            var discriminant = approach * approach - lengthSq * outside;
            if (approach <= 0f || discriminant < 0f) return float.PositiveInfinity;
            var entry = outside / (approach + math.sqrt(discriminant));
            return entry <= 1f ? entry : float.PositiveInfinity;
        }
    }
}
