using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    /// <summary>
    /// One lock, then one homing dart. The shield ring stays lit; a hit lights the hull and reads
    /// shield skipped. The path is a picture of the launch, not a second guidance system.
    /// </summary>
    internal sealed class MissilesScene : RangeScene
    {
        private const float Step = .02f;
        private const float Contact = 1.5f;
        private const float LockStart = .3f;
        private const float Tail = .3f;
        private const float Clear = .25f;
        private const float DartLength = 17f;
        private const float DartHalf = 6f;

        private struct Flight
        {
            public float End;
            public bool Hit;
            public List<Vector2> Positions;
            public List<Vector2> Headings;
        }

        private readonly Missile missile;
        private readonly Rounds rounds;
        private readonly float lockEnd;
        private readonly float cross;
        private readonly float weave;
        private readonly float distance;
        private readonly float period;
        private readonly Flight flight;
        private readonly List<Vector2> trail = new();

        public MissilesScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Missiles)weapon;
            var sensor = gun.TargetingComputer;
            missile = gun.projectilePrefab;
            rounds = gun.Rounds;
            if (!missile || !sensor || !rounds)
                throw new InvalidOperationException($"{gun.name} needs its missile, lock and rack.");
            if (look.MissileDrift <= 0f)
                throw new InvalidOperationException($"{look.name} gives the missile target no sideways speed.");

            lockEnd = LockStart + sensor.LockOnTime;
            LaunchTime = lockEnd + look.MissilePressDelay;
            cross = (LockStart + lockEnd) * .5f;
            weave = look.MissileWeave;
            distance = look.MissileTarget;
            Compress = look.OrdnanceDeadCompress;
            SimLength = LaunchTime + rounds.ReloadTime + Tail;

            // The loop holds whole weaves, so its end meets its start.
            var natural = 2f * Mathf.PI * Mathf.Max(weave, .01f) / look.MissileDrift;
            period = natural;
            flight = Fly();
            for (var pass = 0; pass < 8; pass++)
            {
                var shown = Played + (SimLength - Played) / Compress;
                period = shown / Mathf.Max(1, Mathf.RoundToInt(shown / natural));
                flight = Fly();
            }

            var end = Played + (SimLength - Played) / Compress;
            var cycles = Mathf.Max(1, Mathf.RoundToInt(end / period));
            SimLength = Mathf.Max(SimLength - Clear, Played + (cycles * period - Played) * Compress);
            Dead0 = Mathf.Min(SimLength, Played);
        }

        internal float LaunchTime { get; }
        private float Played => flight.End + Look.HitHold + Clear;

        internal AmmoFill AmmoAt(float time) => SequentialAmmo.At(rounds, LaunchTime, time);

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var target = Target(tau);
            var middle = Lane.At(target.x, target.y);
            var nose = middle + new Vector2(-Look.EnemyLength * .5f, 0f);
            ink.Ring(middle, Look.ShieldRadius, Look.FrameWeight, Look.Blue);
            RangeShapes.Enemy(ink, Look, nose, -1f, Look.Enemy, Struck(t), 0f, 1f, tau, idleScale: 0f);
            if (t >= LockStart && t < LaunchTime)
                DrawReticle(ink, middle, t);
            DrawDart(ink, t);
            RangeShapes.Kite(ink, Look, Lane.At(0f), tau);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            readouts.Pips("MISSILES", rounds.MaxAmmo, fill.Count, fill.Progress, 26f, 34f);
        }

        public override string Caution(float t) => Struck(t) ? "SHIELD SKIPPED" : null;

        private bool Struck(float t) => flight.Hit && t >= flight.End && t < flight.End + Look.HitHold;

        private Flight Fly()
        {
            var maxTurn = missile.HomingTurnRate * Mathf.Deg2Rad * Step;
            var accel = missile.Acceleration;
            var cap = missile.HomingSpeed;
            var gain = Missile.NavGain;
            var positions = new List<Vector2>();
            var headings = new List<Vector2>();
            var at = Vector2.zero;
            var heading = Vector2.right;
            var velocity = Vector2.right * missile.InitialSpeed;
            var alive = 0f;
            var hasLos = false;
            var previous = Vector2.zero;
            var hit = false;
            while (alive < missile.MaxLifetime)
            {
                var offset = Target(LaunchTime + alive) - at;
                var gap = offset.magnitude;
                positions.Add(at);
                headings.Add(heading);
                if (gap < Contact)
                {
                    hit = true;
                    break;
                }

                var los = offset / gap;
                var speed = velocity.magnitude;
                var desired = los;
                if (hasLos)
                {
                    var losRate = (previous.x * los.y - previous.y * los.x) / Step;
                    var pace = speed > .1f ? speed : cap;
                    var command = heading * pace + new Vector2(-heading.y, heading.x) * (gain * pace * losRate * Step);
                    desired = command.sqrMagnitude > .01f ? command.normalized : heading;
                }

                hasLos = true;
                previous = los;
                heading = RotateToward(heading, desired, maxTurn);
                var steered = speed > 1e-4f ? RotateToward(velocity / speed, desired, maxTurn) : desired;
                var next = Mathf.Min(cap, speed + Mathf.Clamp(cap - speed, -accel * Step, accel * Step));
                velocity = steered * next;
                at += velocity * Step;
                alive += Step;
            }

            return new Flight { End = LaunchTime + alive, Hit = hit, Positions = positions, Headings = headings };
        }

        private Vector2 Target(float time) =>
            new(distance, -weave * Mathf.Sin(2f * Mathf.PI * (time - cross) / period));

        private void DrawReticle(RangeInk ink, Vector2 center, float time)
        {
            var scale = Mathf.Lerp(1f, Look.ReticleLockedScale, (time - LockStart) / (lockEnd - LockStart));
            var pop = 0f;
            if (time >= lockEnd && time < lockEnd + Look.ReticleFlashTime)
            {
                pop = Smooth(1f - Mathf.Abs(2f * (time - lockEnd) / Look.ReticleFlashTime - 1f));
                scale = Mathf.Lerp(Look.ReticleLockedScale, Look.ReticleFlashScale, pop);
            }

            var half = Look.ReticleHalf * scale;
            RangeShapes.Brackets(ink, center, half, half * Look.ReticleArm, Look.InkWeight,
                Color.Lerp(Look.Enemy, Look.Ink, pop));
        }

        private void DrawDart(RangeInk ink, float time)
        {
            var age = time - LaunchTime;
            if (age < 0f || time >= flight.End) return;
            var index = Mathf.Min(flight.Positions.Count - 1, Mathf.FloorToInt(age / Step));
            trail.Clear();
            for (var i = 0; i <= index; i++)
                trail.Add(Lane.At(flight.Positions[i].x, flight.Positions[i].y));
            ink.StrokePolyline(trail, Look.FrameWeight, Look.Blue, false);
            RangeShapes.Dart(ink, trail[index], flight.Headings[index], DartLength, DartHalf, Look.Ink);
        }

        private static Vector2 RotateToward(Vector2 from, Vector2 to, float max)
        {
            var angle = Mathf.Atan2(from.x * to.y - from.y * to.x, from.x * to.x + from.y * to.y);
            var turn = Mathf.Clamp(angle, -max, max);
            var cos = Mathf.Cos(turn);
            var sin = Mathf.Sin(turn);
            return new Vector2(from.x * cos - from.y * sin, from.x * sin + from.y * cos);
        }
    }
}
