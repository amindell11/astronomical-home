using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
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
        private const float LockLead = .3f;
        private const float Tail = .3f;
        private const float Clear = .25f;
        private const float DartLength = 17f;
        private const float DartHalf = 6f;

        private readonly struct Flight
        {
            public Flight(float start, float end, bool hit, Vector2[] positions, Vector2[] headings)
            {
                Start = start;
                End = end;
                Hit = hit;
                Positions = positions;
                Headings = headings;
            }

            public float Start { get; }
            public float End { get; }
            public bool Hit { get; }
            public Vector2[] Positions { get; }
            public Vector2[] Headings { get; }
        }

        private readonly Missile missile;
        private readonly float[] launches;
        private readonly float lockStart;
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
            missile = gun.projectilePrefab;
            if (!missile)
                throw new InvalidOperationException($"{gun.name} fires no missile.");
            var sensor = gun.TargetingComputer;
            if (!sensor)
                throw new InvalidOperationException($"{gun.name} has no lock.");
            var rounds = gun.Rounds;
            if (!rounds)
                throw new InvalidOperationException($"{gun.name} has no rack.");
            if (look.MissileDrift <= 0f)
                throw new InvalidOperationException($"{look.name} gives the missile target no sideways speed.");
            if (look.OrdnanceDeadCompress < 1f)
                throw new InvalidOperationException($"{look.name} compresses ordnance dead time below real time.");
            if (rounds.MaxAmmo < 1)
                throw new InvalidOperationException($"{gun.name} has no missiles.");

            lockStart = LockLead;
            lockEnd = lockStart + sensor.LockOnTime;
            LaunchTime = lockEnd + look.MissilePressDelay;
            launches = new[] { LaunchTime };
            cross = (lockStart + lockEnd) * .5f;
            weave = look.MissileWeave;
            distance = look.MissileTarget;
            Compress = look.OrdnanceDeadCompress;
            var lenMin = LaunchTime + rounds.ReloadTime + Tail;
            period = Fit(lenMin, out flight, out var length, out var dead);
            SimLength = length;
            Dead0 = dead;
        }

        public override float SimLength { get; }
        public override float Dead0 { get; }
        public override float Compress { get; }

        internal float LockStart => lockStart;
        internal float LockDuration => lockEnd - lockStart;
        internal float LaunchTime { get; }
        internal float FlightEnd => flight.End;
        internal bool Hit => flight.Hit;

        internal AmmoFill AmmoAt(float time)
        {
            var rounds = ((Missiles)Weapon).Rounds;
            return SequentialAmmo.At(rounds.MaxAmmo, rounds.ReloadTime, launches, time);
        }

        public override RangeReach Reach()
        {
            var units = missile.Reach;
            return new RangeReach(units, Mathf.RoundToInt(units).ToString());
        }

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var target = Target(tau, period);
            var middle = new Vector2(lane.X(target.x), lane.Y(target.y));
            var nose = middle + new Vector2(-Look.EnemyLength * .5f, 0f);
            var hit = flight.Hit && t >= flight.End && t < flight.End + Look.HitHold;
            ink.Ring(middle, Look.ShieldRadius, Look.FrameWeight, Look.Blue);
            RangeShapes.Enemy(ink, nose, Look.EnemyLength, -1f, Look.Enemy, hit, Look.HitHalo, Look.FrameWeight,
                Look.Ink, 0f, 0f, 0f, 1f, tau);
            if (t >= lockStart && t < LaunchTime)
                DrawReticle(ink, middle, t);
            DrawDart(ink, t);
            RangeShapes.Kite(ink, new Vector2(lane.X(0f), lane.Y(0f)), Look.ShipLength, 1f, Look.Blue, Look.Plume,
                Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            var rounds = ((Missiles)Weapon).Rounds;
            readouts.Pips("MISSILES", rounds.MaxAmmo, fill.Count, fill.Progress, 26f, 34f);
        }

        public override string Caution(float t) =>
            flight.Hit && t >= flight.End && t < flight.End + Look.HitHold ? "SHIELD SKIPPED" : null;

        private float Fit(float lenMin, out Flight flown, out float length, out float dead)
        {
            var period0 = 2f * Mathf.PI * Mathf.Max(weave, .01f) / Look.MissileDrift;
            var compress = Compress;
            flown = Fly(LaunchTime, period0);
            dead = flown.End + Look.HitHold + Clear;
            var fitted = period0;
            for (var pass = 0; pass < 8; pass++)
            {
                var shown = dead + (lenMin - dead) / compress;
                fitted = shown / Mathf.Max(1, Mathf.RoundToInt(shown / period0));
                flown = Fly(LaunchTime, fitted);
                dead = flown.End + Look.HitHold + Clear;
            }

            var shownEnd = dead + (lenMin - dead) / compress;
            var cycles = Mathf.Max(1, Mathf.RoundToInt(shownEnd / fitted));
            length = Mathf.Max(lenMin - Clear, dead + (cycles * fitted - dead) * compress);
            dead = Mathf.Min(length, dead);
            return fitted;
        }

        private Flight Fly(float start, float span)
        {
            var maxTurn = missile.HomingTurnRate * Mathf.Deg2Rad * Step;
            var accel = missile.Acceleration;
            var cap = missile.HomingSpeed;
            var gain = Missile.NavGain;
            var positions = new List<Vector2>();
            var headings = new List<Vector2>();
            var x = 0f;
            var y = 0f;
            var heading = Vector2.right;
            var velocity = Vector2.right * missile.InitialSpeed;
            var alive = 0f;
            var hasLos = false;
            var previous = Vector2.zero;
            var hit = false;
            while (alive < missile.MaxLifetime)
            {
                var aimed = Target(start + alive, span);
                var offset = aimed - new Vector2(x, y);
                var gap = offset.magnitude;
                positions.Add(new Vector2(x, y));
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
                x += velocity.x * Step;
                y += velocity.y * Step;
                alive += Step;
            }

            return new Flight(start, start + alive, hit, positions.ToArray(), headings.ToArray());
        }

        private Vector2 Target(float time, float span)
        {
            var y = -weave * Mathf.Sin(2f * Mathf.PI * (time - cross) / span);
            return new Vector2(distance, y);
        }

        private void DrawReticle(RangeInk ink, Vector2 center, float time)
        {
            Reticle(time, out var scale, out var white);
            var half = Look.ReticleHalf * scale;
            var color = Color.Lerp(Look.Enemy, Look.Ink, white);
            RangeShapes.Brackets(ink, center, half, half * Look.ReticleArm, Look.InkWeight, color);
        }

        private void Reticle(float time, out float scale, out float white)
        {
            if (time < lockEnd)
            {
                var span = lockEnd - lockStart;
                var progress = span <= 0f ? 1f : Mathf.Clamp01((time - lockStart) / span);
                scale = Mathf.Lerp(1f, Look.ReticleLockedScale, progress);
                white = 0f;
                return;
            }

            var flash = Look.ReticleFlashTime > 0f ? (time - lockEnd) / Look.ReticleFlashTime : 1f;
            var pop = flash < 1f ? Smooth(1f - Mathf.Abs(2f * flash - 1f)) : 0f;
            scale = Mathf.Lerp(Look.ReticleLockedScale, Look.ReticleFlashScale, pop);
            white = pop;
        }

        private void DrawDart(RangeInk ink, float time)
        {
            var age = time - flight.Start;
            if (age < 0f || time >= flight.End || flight.Positions.Length == 0) return;
            var index = Mathf.Min(flight.Positions.Length - 1, Mathf.FloorToInt(age / Step));
            var lane = Lane;
            trail.Clear();
            for (var i = 0; i <= index; i++)
            {
                var point = flight.Positions[i];
                trail.Add(new Vector2(lane.X(point.x), lane.Y(point.y)));
            }

            if (trail.Count >= 2)
                ink.StrokePolyline(trail, Look.FrameWeight, Look.Blue, false);
            var at = flight.Positions[index];
            RangeShapes.Dart(ink, new Vector2(lane.X(at.x), lane.Y(at.y)), flight.Headings[index], DartLength,
                DartHalf, Look.Ink);
        }

        private static float Smooth(float value) => value * value * (3f - 2f * value);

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
