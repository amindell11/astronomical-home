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

        private readonly struct Shot
        {
            public Shot(float fired, float ends, float stop, bool hit, bool dents, bool breaks, bool kills,
                float speed)
            {
                Fired = fired;
                Ends = ends;
                Stop = stop;
                Hit = hit;
                Dents = dents;
                Breaks = breaks;
                Kills = kills;
                Speed = speed;
            }

            public float Fired { get; }
            public float Ends { get; }
            public float Stop { get; }
            public bool Hit { get; }
            public bool Dents { get; }
            public bool Breaks { get; }
            public bool Kills { get; }
            public float Speed { get; }
        }

        private readonly List<Shot> shots = new();
        private readonly float speed;
        private readonly float reach;
        private readonly float mark;
        private readonly float interval;
        private readonly float stall;
        private readonly float drift;
        private readonly float recover;
        private readonly float drifted;
        private readonly float driftRate;
        private readonly float shooterDrag;
        private readonly float start;
        private readonly float targetDrag;
        private readonly float shieldDownAt;
        private readonly float killedAt;

        public CannonScene(Cannons weapon, Ship shooter, RangeLook look, RangeLane lane) : base(weapon, look, lane)
        {
            if (!shooter) throw new ArgumentNullException(nameof(shooter));
            var slug = weapon.projectilePrefab;
            var cooldown = weapon.CooldownCondition;
            if (!slug || !cooldown || slug.LaserSpeed <= 0f || cooldown.SecondsBetweenShots <= 0f)
                throw new InvalidOperationException($"{weapon.name} needs its moving slug and positive cooldown.");
            var kicked = StagedHull.Of(shooter);
            var target = look.Rival;
            if (kicked.Mass <= 0f || target.Mass <= 0f)
                throw new InvalidOperationException($"{weapon.name} needs a shooter and a target with mass.");

            speed = slug.LaserSpeed;
            reach = slug.MaxDistance;
            mark = look.BoltLength(weapon.FirePattern);
            interval = cooldown.SecondsBetweenShots;
            Compress = look.DeadCompress(weapon.FirePattern);

            // The gun stalls thrust and pauses flight assist only on a shot that kicks.
            var kicks = weapon.Recoil > 0f;
            KickSpeed = weapon.Recoil / kicked.Mass;
            shooterDrag = kicked.Drag;
            stall = kicks ? weapon.ThrustStall : 0f;
            drift = kicks ? Mathf.Max(weapon.ThrustStall, weapon.AssistPause) : 0f;
            recover = Mathf.Max(interval - drift, interval * .5f);
            drifted = StagedHull.Coast(KickSpeed, shooterDrag, drift);
            driftRate = KickSpeed * Mathf.Exp(-shooterDrag * drift);

            var shove = slug as Pellet;
            PushSpeed = shove ? shove.Knockback / target.Mass : 0f;
            targetDrag = target.Drag;
            start = Mathf.Min(look.TargetNear, reach);
            var shield = target.Shield;
            var hull = target.Hull;
            shieldDownAt = shield > 0f ? float.PositiveInfinity : float.NegativeInfinity;
            killedAt = float.PositiveInfinity;
            for (var n = 0; n < MaxShots; n++)
            {
                var fired = Lead + n * interval;
                var closing = 0f;
                // The target is still coasting while the slug closes.
                for (var pass = 0; pass < 16; pass++)
                    closing = Mathf.Min(Target(fired + closing), reach) / speed;
                var ends = fired + closing;
                var nose = Target(ends);
                if (nose > reach)
                {
                    shots.Add(new Shot(fired, ends, reach, false, false, false, false, 0f));
                    break;
                }

                var soaked = Mathf.Min(shield, weapon.Damage);
                var dent = Mathf.Min(hull, weapon.Damage - soaked);
                shield -= soaked;
                hull -= dent;
                var breaks = soaked > 0f && shield <= 0f;
                var kills = hull <= 0f;
                shots.Add(new Shot(fired, ends, nose, true, dent > 0f, breaks, kills, Carried(ends) + PushSpeed));
                if (breaks) shieldDownAt = ends;
                if (!kills) continue;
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

        public override float SimLength { get; }
        public override float Dead0 { get; }
        public override float Compress { get; }

        internal float KickSpeed { get; }
        internal float PushSpeed { get; }
        internal int Shots => shots.Count;

        internal float Fired(int shot) => shots[shot].Fired;

        internal float Ends(int shot) => shots[shot].Ends;

        internal bool Landed(int shot) => shots[shot].Hit;

        internal bool Kills(int shot) => shots[shot].Kills;

        internal float Shooter(float time)
        {
            var back = 0f;
            for (var i = 0; i < shots.Count; i++)
                back += Kicked(time - shots[i].Fired);
            return -back;
        }

        internal float Target(float time)
        {
            var nose = start;
            for (var i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                if (shot.Hit && time >= shot.Ends)
                    nose = shot.Stop + StagedHull.Coast(shot.Speed, targetDrag, time - shot.Ends);
            }

            return nose;
        }

        public override RangeReach Reach() => new(reach, Mathf.RoundToInt(reach).ToString());

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var y = lane.Y(0f);
            var shown = ShownLength(Compress);
            DrawTarget(ink, new Vector2(lane.X(Target(t)), y), shown, t, tau);
            for (var i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                var age = t - shot.Fired;
                if (age < 0f) break;
                var head = speed * age;
                var tail = head - mark;
                if (tail < shot.Stop)
                    RangeShapes.HeavySlug(ink, new Vector2(lane.X(tail), y), new Vector2(lane.X(head), y),
                        -tail * lane.Ppu, (shot.Stop - tail) * lane.Ppu, Look.InkWeight, Look.Ink);
                DrawImpact(ink, shot, new Vector2(lane.X(shot.Stop), y), shown, t);
                if (age >= MuzzleFlash) continue;
                var flash = age / MuzzleFlash;
                var muzzle = new Vector2(lane.X(0f), y);
                ink.Disc(muzzle, Look.InkWeight * (1f - flash), Look.Ink);
                Burst(ink, muzzle, 0f, Look.ShipLength * MuzzleSpan, flash, Look.InkWeight, Look.Ink);
            }

            RangeShapes.Kite(ink, new Vector2(lane.X(Shooter(t)), y), Look.ShipLength, 1f, Look.Blue,
                Since(t, stall) ? 0f : Look.Plume, Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var left = 0f;
            for (var i = 0; i < shots.Count; i++)
            {
                var age = t - shots[i].Fired;
                if (age >= 0f) left = 1f - age / interval;
            }

            readouts.Bar("COOLDOWN", left, false);
        }

        public override string Caution(float t) => Since(t, drift) ? "RECOIL" : null;

        private void DrawTarget(RangeInk ink, Vector2 nose, float shown, float t, float tau)
        {
            if (t >= killedAt)
            {
                var age = t - killedAt;
                if (age >= Look.BreakTime) return;
                var sway = RangeShapes.Idle(start, Look.IdleSway, Look.IdleYaw, shown, killedAt);
                RangeShapes.Shatter(ink, new Vector2(nose.x + sway.X, nose.y + sway.Y), Look.EnemyLength, -1f,
                    Look.Enemy, age / Look.BreakTime);
                return;
            }

            if (t < shieldDownAt)
                ink.Ring(Middle(nose, shown, tau), Look.ShieldRadius, Look.FrameWeight, Look.Blue);
            var lit = false;
            for (var i = 0; i < shots.Count; i++)
            {
                var since = t - shots[i].Ends;
                if (shots[i].Dents && since >= 0f && since < Look.HitHold) lit = true;
            }

            RangeShapes.Enemy(ink, nose, Look.EnemyLength, -1f, Look.Enemy, lit, Look.HitHalo, Look.FrameWeight,
                Look.Ink, start, Look.IdleSway, Look.IdleYaw, shown, tau);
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

        private Vector2 Middle(Vector2 nose, float shown, float tau)
        {
            var sway = RangeShapes.Idle(start, Look.IdleSway, Look.IdleYaw, shown, tau);
            return new Vector2(nose.x + Look.EnemyLength * .5f + sway.X, nose.y + sway.Y);
        }

        private bool Since(float time, float window)
        {
            for (var i = 0; i < shots.Count; i++)
            {
                var age = time - shots[i].Fired;
                if (age >= 0f && age < window) return true;
            }

            return false;
        }

        private float Carried(float time)
        {
            var carried = 0f;
            for (var i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                if (shot.Hit && time >= shot.Ends)
                    carried = shot.Speed * Mathf.Exp(-targetDrag * (time - shot.Ends));
            }

            return carried;
        }

        // The return starts at the drift's speed, so the hand-over has no kink.
        private float Kicked(float age)
        {
            if (age <= 0f) return 0f;
            if (age < drift) return StagedHull.Coast(KickSpeed, shooterDrag, age);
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
