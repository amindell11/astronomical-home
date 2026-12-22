using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons.Arsenal;
using Ships;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// Slugs at the cooldown's pace into the staged rival, until one kills it, shoves it out of reach, or hits
    /// the four-shot cap. Each shot kicks the browsed ship back to drift before it returns to station. Each hit
    /// spends shield, then hull, and shoves the target, which coasts under its drag.
    /// </summary>
    internal sealed class CannonScene : RangeScene
    {
        private const float Lead = .45f;
        private const float Clear = .25f;
        private const int MaxShots = 4;
        private const float MuzzleFlash = .18f;
        private const float MuzzleSpan = .4f;
        private const float ImpactFlash = .35f;
        private const float ShieldBurst = 1.5f;

        private struct Shot
        {
            public float Fired;
            public float Ends;
            public float Stop;
            public bool Hit;
            public bool Dents;
            public bool Breaks;
            public bool Kills;
        }

        private readonly List<Shot> shots = new();
        private readonly CoastingTarget target;
        private readonly float speed;
        private readonly float mark;
        private readonly float interval;
        private readonly float stall;
        private readonly float drift;
        private readonly float recover;
        private readonly float kickSpeed;
        private readonly float drifted;
        private readonly float driftRate;
        private readonly float shooterDrag;
        private readonly float start;
        private readonly float shieldDownAt;
        private readonly float killedAt = float.PositiveInfinity;

        public CannonScene(Cannons weapon, Ship shooter, RangeLook look, RangeLane lane) : base(weapon, look, lane)
        {
            var slug = weapon.projectilePrefab;
            var cooldown = weapon.CooldownCondition;
            if (!slug || !cooldown || slug.LaserSpeed <= 0f || cooldown.SecondsBetweenShots <= 0f)
                throw new InvalidOperationException($"{weapon.name} needs its moving slug and positive cooldown.");
            var kicked = StagedHull.Of(shooter);
            var rival = look.Rival;

            speed = slug.LaserSpeed;
            mark = look.BoltLength(weapon.FirePattern);
            interval = cooldown.SecondsBetweenShots;
            Compress = look.DeadCompress(weapon.FirePattern);

            // The gun stalls thrust only on a shot that kicks.
            var kicks = weapon.Recoil > 0f;
            kickSpeed = weapon.Recoil / kicked.Mass;
            shooterDrag = kicked.Drag;
            stall = kicks ? weapon.ThrustStall : 0f;
            drift = kicks ? Mathf.Max(weapon.ThrustStall, look.RecoilDrift) : 0f;
            recover = Mathf.Max(interval - drift, interval * .5f);
            drifted = StagedHull.Coast(kickSpeed, shooterDrag, drift);
            driftRate = kickSpeed * Mathf.Exp(-shooterDrag * drift);

            var pellet = slug as Pellet;
            var pushSpeed = pellet ? pellet.Knockback / rival.Mass : 0f;
            var reach = slug.MaxDistance;
            start = Mathf.Min(look.TargetNear, reach);
            target = new CoastingTarget(start, rival.Drag);
            var shield = rival.Shield;
            var hull = rival.Hull;
            shieldDownAt = shield > 0f ? float.PositiveInfinity : float.NegativeInfinity;
            for (var n = 0; n < MaxShots; n++)
            {
                var fired = Lead + n * interval;
                var closing = 0f;
                // The target is still coasting while the slug closes.
                for (var pass = 0; pass < 16; pass++)
                    closing = Mathf.Min(target.At(fired + closing), reach) / speed;
                var ends = fired + closing;
                var nose = target.At(ends);
                if (nose > reach)
                {
                    shots.Add(new Shot { Fired = fired, Ends = ends, Stop = reach });
                    break;
                }

                var soaked = Mathf.Min(shield, weapon.Damage);
                var dent = Mathf.Min(hull, weapon.Damage - soaked);
                shield -= soaked;
                hull -= dent;
                var shot = new Shot
                {
                    Fired = fired, Ends = ends, Stop = nose, Hit = true, Dents = dent > 0f,
                    Breaks = soaked > 0f && shield <= 0f, Kills = hull <= 0f,
                };
                shots.Add(shot);
                target.Shove(ends, pushSpeed);
                if (shot.Breaks) shieldDownAt = ends;
                if (!shot.Kills) continue;
                killedAt = ends;
                break;
            }

            var last = shots[shots.Count - 1];
            var sinks = mark / speed;
            var shows = last.Hit
                ? Mathf.Max(sinks, ImpactFlash, last.Kills ? look.BreakTime : look.HitHold)
                : sinks;
            Dead0 = last.Ends + shows + Clear;
            SimLength = Mathf.Max(Dead0, last.Fired + drift + recover);
        }

        internal int Shots => shots.Count;

        internal float Fired(int shot) => shots[shot].Fired;

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var shown = ShownLength(Compress);
            DrawTarget(ink, Lane.At(target.At(t)), shown, t, tau);
            var back = 0f;
            foreach (var shot in shots)
            {
                var age = t - shot.Fired;
                if (age < 0f) break;
                back += Kicked(age);
                var head = speed * age;
                var tail = head - mark;
                if (tail < shot.Stop)
                    RangeShapes.HeavySlug(ink, Look, Lane.At(tail), Lane.At(head), -tail * Lane.Ppu,
                        (shot.Stop - tail) * Lane.Ppu);
                DrawImpact(ink, shot, Lane.At(shot.Stop), shown, t);
                if (age >= MuzzleFlash) continue;
                var flash = age / MuzzleFlash;
                ink.Disc(Lane.At(0f), Look.InkWeight * (1f - flash), Look.Ink);
                Burst(ink, Lane.At(0f), 0f, Look.ShipLength * MuzzleSpan, flash, Look.InkWeight, Look.Ink);
            }

            RangeShapes.Kite(ink, Look, Lane.At(-back), tau, burning: !Since(t, stall));
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var left = 0f;
            foreach (var shot in shots)
                if (t >= shot.Fired) left = 1f - (t - shot.Fired) / interval;
            readouts.Bar("COOLDOWN", left, false);
        }

        public override string Caution(float t) => Since(t, drift) ? "RECOIL" : null;

        private void DrawTarget(RangeInk ink, Vector2 nose, float shown, float t, float tau)
        {
            if (t >= killedAt)
            {
                var age = t - killedAt;
                if (age < Look.BreakTime)
                    RangeShapes.Shatter(ink, Look, nose + RangeShapes.Idle(Look, start, shown, killedAt).sway,
                        age / Look.BreakTime);
                return;
            }

            if (t < shieldDownAt)
                ink.Ring(Middle(nose, shown, tau), Look.ShieldRadius, Look.FrameWeight, Look.Blue);
            var lit = false;
            foreach (var shot in shots)
                if (shot.Dents && t >= shot.Ends && t - shot.Ends < Look.HitHold) lit = true;
            RangeShapes.Enemy(ink, Look, nose, -1f, Look.Enemy, lit, start, shown, tau);
        }

        private void DrawImpact(RangeInk ink, Shot shot, Vector2 at, float shown, float t)
        {
            var since = t - shot.Ends;
            if (!shot.Hit || since < 0f || since >= ImpactFlash) return;
            var flash = since / ImpactFlash;
            Burst(ink, at, 0f, Look.EnemyLength, flash, Look.InkWeight, Look.Ink);
            if (shot.Breaks)
                Burst(ink, Middle(at, shown, shot.Ends), Look.ShieldRadius, Look.ShieldRadius * ShieldBurst, flash,
                    Look.FrameWeight, Look.Blue);
        }

        private Vector2 Middle(Vector2 nose, float shown, float tau) =>
            nose + new Vector2(Look.EnemyLength * .5f, 0f) + RangeShapes.Idle(Look, start, shown, tau).sway;

        private bool Since(float time, float window)
        {
            foreach (var shot in shots)
                if (time >= shot.Fired && time - shot.Fired < window) return true;
            return false;
        }

        // The return starts at the drift's speed, so the hand-over has no kink.
        private float Kicked(float age)
        {
            if (age < drift) return StagedHull.Coast(kickSpeed, shooterDrag, age);
            var s = (age - drift) / recover;
            if (s >= 1f) return 0f;
            return drifted * (2f * s * s * s - 3f * s * s + 1f) + driftRate * recover * s * (1f - s) * (1f - s);
        }

        private static void Burst(RangeInk ink, Vector2 center, float inner, float outer, float progress,
            float weight, Color color)
        {
            var spread = 1f - (1f - progress) * (1f - progress);
            ink.Ring(center, Mathf.Lerp(inner, outer, spread), weight * (1f - progress), color);
        }
    }
}
