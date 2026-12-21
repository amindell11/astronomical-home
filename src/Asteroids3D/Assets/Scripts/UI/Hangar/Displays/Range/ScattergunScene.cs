using System;
using System.Collections.Generic;
using System.Linq;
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
        private struct Pull
        {
            public float Time;
            public float Nose;
            public bool[] Landed;
        }

        private readonly HoldSchedule schedule;
        private readonly CoastingTarget target;
        private readonly List<Pull> pulls = new();
        private readonly float[] yaws;
        private readonly float speed;
        private readonly float reach;

        public ScattergunScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Scatterguns)weapon;
            var pellet = gun.projectilePrefab as Pellet;
            if (!pellet)
                throw new InvalidOperationException($"{gun.name} fires no pellet.");
            var hull = look.Minion;

            schedule = HoldReplay.Run(weapon, look);
            target = new CoastingTarget(look.TargetStart, hull.Drag);
            speed = pellet.LaserSpeed;
            reach = gun.Range;
            yaws = Yaws(gun.Pellets, gun.SpreadDegrees);
            SimLength = schedule.EndT;
            Dead0 = schedule.Dead0;
            Compress = look.ScattergunDeadCompress;
            foreach (var shot in schedule.Shots)
            {
                var fly = 0f;
                // The target is still moving while the pellets fly.
                for (var pass = 0; pass < 8; pass++)
                    fly = Mathf.Min(target.At(shot.Time + fly), reach) / speed;
                var meet = shot.Time + fly;
                var nose = target.At(meet);
                var landed = new bool[yaws.Length];
                var push = 0f;
                for (var i = 0; i < yaws.Length; i++)
                {
                    landed[i] = nose <= reach && Mathf.Abs(nose * Mathf.Tan(yaws[i])) <= look.TargetRadius;
                    if (landed[i]) push += Mathf.Cos(yaws[i]);
                }

                pulls.Add(new Pull { Time = shot.Time, Nose = nose, Landed = landed });
                if (push > 0f) target.Shove(meet, push * pellet.Knockback / hull.Mass);
            }
        }

        internal int Landed(int pull) => pulls[pull].Landed.Count(landed => landed);

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            RangeShapes.Enemy(ink, Look, Lane.At(target.At(t)), -1f, Look.Enemy, false, 1f, ShownLength(Compress), tau);

            var shoulder = RangeShapes.KiteShoulder;
            var back = -shoulder.x;
            var flank = shoulder.y;
            var wing = Look.EnemyLength / Lane.Ppu;
            foreach (var pull in pulls)
            {
                var age = t - pull.Time;
                if (age < 0f) break;
                var head = speed * age;
                var tail = head - Look.ScattergunBoltLength;
                for (var i = 0; i < yaws.Length; i++)
                {
                    var yaw = yaws[i];
                    var cs = Mathf.Cos(yaw);
                    var sn = Mathf.Sin(yaw);
                    // The hull's leading edge runs from the nose back to the shoulder.
                    var stop = reach;
                    if (pull.Landed[i])
                    {
                        var along = Mathf.Min(wing * back, Mathf.Abs(pull.Nose * Mathf.Tan(yaw)) * back / flank);
                        stop = Mathf.Min(reach, (pull.Nose + along) / cs);
                    }

                    RangeShapes.Pellet(ink, Look, Lane.At(tail * cs, tail * sn), Lane.At(head * cs, head * sn),
                        -tail * Lane.Ppu, (stop - tail) * Lane.Ppu);
                }
            }

            RangeShapes.Kite(ink, Look, Lane.At(0f), tau);
        }

        public override void DrawReadout(RangeReadouts readouts, float t) =>
            readouts.Pips("SHELLS", ((Scatterguns)Weapon).Rounds.MaxAmmo, HoldReplay.At(schedule.Ammo, t), 0f, 13f, 19f);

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
