using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// Pellets across the spread, and the enemy each landed one shoves. The hull takes that
    /// knockback along the pellet's flight, then coasts under its drag.
    /// </summary>
    internal sealed class ScattergunScene : RangeScene
    {
        private readonly struct CoastLeg
        {
            public CoastLeg(float time, float nose, float speed)
            {
                Time = time;
                Nose = nose;
                Speed = speed;
            }

            public float Time { get; }
            public float Nose { get; }
            public float Speed { get; }
        }

        private readonly struct ScatterPull
        {
            public ScatterPull(float time, float from, bool[] landed, int count)
            {
                Time = time;
                From = from;
                Landed = landed;
                Count = count;
            }

            public float Time { get; }
            public float From { get; }
            public bool[] Landed { get; }
            public int Count { get; }
        }

        private readonly HoldSchedule schedule;
        private readonly List<CoastLeg> legs = new();
        private readonly List<ScatterPull> pulls = new();
        private readonly float[] yaws;
        private readonly float speed;
        private readonly float reach;
        private readonly float drag;

        public ScattergunScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Scatterguns)weapon;
            if (gun.projectilePrefab is not Pellet pellet)
                throw new InvalidOperationException($"{gun.name} fires no pellet.");
            var hull = look.Minion;
            if (hull.Mass <= 0f)
                throw new InvalidOperationException($"{gun.name} target has no mass.");

            schedule = HoldReplay.Run(weapon, look);
            speed = pellet.LaserSpeed;
            reach = gun.Range;
            drag = hull.Drag;
            yaws = Yaws(gun.Pellets, gun.SpreadDegrees);
            var knockback = pellet.Knockback;
            var radius = look.TargetRadius;
            Compress = look.ScattergunDeadCompress;
            legs.Add(new CoastLeg(-1f, look.TargetStart, 0f));
            for (var s = 0; s < schedule.Shots.Count; s++)
            {
                var shot = schedule.Shots[s];
                var fly = 0f;
                // The target is still moving while the pellets fly.
                for (var pass = 0; pass < 8; pass++)
                    fly = Mathf.Min(Where(shot.Time + fly), reach) / speed;
                var meet = shot.Time + fly;
                var nose = Where(meet);
                var landed = new bool[yaws.Length];
                var count = 0;
                var push = 0f;
                for (var i = 0; i < yaws.Length; i++)
                {
                    landed[i] = nose <= reach && Mathf.Abs(nose * Mathf.Tan(yaws[i])) <= radius;
                    if (!landed[i]) continue;
                    count++;
                    push += Mathf.Cos(yaws[i]);
                }

                pulls.Add(new ScatterPull(shot.Time, nose, landed, count));
                if (count == 0) continue;
                var leg = Leg(meet);
                var coasting = leg.Speed * Mathf.Exp(-drag * (meet - leg.Time));
                legs.Add(new CoastLeg(meet, nose, coasting + push * knockback / hull.Mass));
            }
        }

        public override float SimLength => schedule.SimLength;
        public override float Dead0 => schedule.Dead0;
        public override float Compress { get; }

        internal int Pulls => pulls.Count;

        internal int Landed(int pull) => pulls[pull].Count;

        internal float NoseAt(int pull) => pulls[pull].From;

        public override RangeReach Reach() => new(reach, Mathf.RoundToInt(reach).ToString());

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var shown = ShownLength(Compress);
            RangeShapes.Enemy(ink, new Vector2(lane.X(Where(t)), lane.Y(0f)), Look.EnemyLength, -1f, Look.Enemy,
                false, Look.HitHalo, Look.FrameWeight, Look.Ink, 1f, Look.IdleSway, Look.IdleYaw, shown, tau);

            var length = Look.ScattergunBoltLength;
            var shoulder = RangeShapes.KiteShoulder;
            var back = -shoulder.x;
            var flank = shoulder.y;
            var wing = Look.EnemyLength / lane.Ppu;
            for (var n = 0; n < pulls.Count; n++)
            {
                var pull = pulls[n];
                var age = t - pull.Time;
                if (age < 0f) break;
                var head = speed * age;
                var tail = head - length;
                for (var i = 0; i < yaws.Length; i++)
                {
                    var yaw = yaws[i];
                    var cs = Mathf.Cos(yaw);
                    var sn = Mathf.Sin(yaw);
                    // The hull's leading edge runs from the nose back to the shoulder.
                    var stop = reach;
                    if (pull.Landed[i])
                    {
                        var along = Mathf.Min(wing * back, Mathf.Abs(pull.From * Mathf.Tan(yaw)) * back / flank);
                        stop = (pull.From + along) / cs;
                    }

                    RangeShapes.Pellet(ink,
                        new Vector2(lane.X(tail * cs), lane.Y(tail * sn)),
                        new Vector2(lane.X(head * cs), lane.Y(head * sn)),
                        -tail * lane.Ppu, (Mathf.Min(reach, stop) - tail) * lane.Ppu, Look.InkWeight, Look.Ink);
                }
            }

            RangeShapes.Kite(ink, new Vector2(lane.X(0f), lane.Y(0f)), Look.ShipLength, 1f, Look.Blue, Look.Plume,
                Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var rounds = ((Scatterguns)Weapon).Rounds;
            readouts.Pips("SHELLS", rounds.MaxAmmo, HoldReplay.At(schedule.Ammo, t), 0f, 13f, 19f);
        }

        public override string Caution(float t) => null;

        private float Where(float time)
        {
            var leg = Leg(time);
            return leg.Nose + Coast(leg.Speed, drag, time - leg.Time);
        }

        private CoastLeg Leg(float time)
        {
            var leg = legs[0];
            for (var i = 1; i < legs.Count; i++)
                if (time >= legs[i].Time) leg = legs[i];
            return leg;
        }

        private static float Coast(float speed, float drag, float seconds)
        {
            if (seconds <= 0f) return 0f;
            return drag > 1e-4f ? speed / drag * (1f - Mathf.Exp(-drag * seconds)) : speed * seconds;
        }

        private static float[] Yaws(int pellets, float spreadDegrees)
        {
            var yaws = new float[pellets];
            var half = spreadDegrees * .5f * Mathf.Deg2Rad;
            var last = pellets - 1;
            for (var i = 0; i < pellets; i++)
                yaws[i] = last <= 0 ? 0f : Mathf.Lerp(-half, half, i / (float)last);
            return yaws;
        }
    }
}
