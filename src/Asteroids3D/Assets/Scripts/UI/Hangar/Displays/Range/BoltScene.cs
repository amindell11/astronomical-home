using System;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class BoltScene : RangeScene
    {
        private readonly HoldSchedule schedule;
        private readonly float speed;
        private readonly float reach;
        private readonly float boltLength;
        private readonly bool slug;

        public BoltScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            schedule = HoldReplay.Run(weapon, look);
            var projectile = ((WeaponBase<Laser>)weapon).projectilePrefab;
            speed = projectile.LaserSpeed;
            reach = projectile.MaxDistance;
            boltLength = look.BoltLength(weapon.FirePattern);
            slug = (weapon as Rippers) != null;
            Compress = look.DeadCompress(weapon.FirePattern);
        }

        public override float SimLength => schedule.SimLength;
        public override float Dead0 => schedule.Dead0;
        public override float Compress { get; }

        public int LaneCount => Weapon.FirePattern == FirePattern.Volley ? 2 : 1;

        public new float Lane(int side, int index)
        {
            if (index < 0 || index >= LaneCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            var half = Look.GunSpread * .5f;
            switch (Weapon.FirePattern)
            {
                case FirePattern.Volley:
                    return index == 0 ? -half : half;
                case FirePattern.Alternating:
                    return side == 0 ? -half : half;
                default:
                    return 0f;
            }
        }

        public override RangeReach Reach() => new(reach, Mathf.RoundToInt(reach).ToString());

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = base.Lane;
            for (var s = 0; s < schedule.Shots.Count; s++)
            {
                var shot = schedule.Shots[s];
                var age = t - shot.Time;
                if (age < 0f) break;
                var distance = speed * age;
                if (distance - boltLength >= reach) continue;
                var clipFrom = (boltLength - distance) * lane.Ppu;
                var clipTo = (reach - distance + boltLength) * lane.Ppu;
                var count = LaneCount;
                for (var i = 0; i < count; i++)
                {
                    var y = lane.Y(Lane(shot.Side, i));
                    var tail = new Vector2(lane.X(distance - boltLength), y);
                    var head = new Vector2(lane.X(distance), y);
                    if (slug)
                        RangeShapes.Slug(ink, tail, head, clipFrom, clipTo, Look.InkWeight, Look.Ink);
                    else
                        RangeShapes.Needle(ink, tail, head, clipFrom, clipTo, Look.InkWeight, Look.Ink);
                }
            }

            RangeShapes.Kite(ink, new Vector2(lane.X(0f), lane.Y(0f)), Look.ShipLength, 1f, Look.Blue,
                Look.Plume, Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var rippers = Weapon as Rippers;
            if (rippers)
            {
                readouts.Pips("ROUNDS", rippers.Rounds.MaxAmmo, HoldReplay.At(schedule.Ammo, t), 0f, 2f, 4f);
                return;
            }

            var max = ((Lasers)Weapon).Heat.MaxHeat;
            var frac = max > 0f ? HoldReplay.At(schedule.Heat, t) / max : 0f;
            readouts.Bar("HEAT", frac, t >= schedule.LockT);
        }

        public override string Caution(float t)
        {
            if (t < schedule.LockT) return null;
            return slug ? "RELOADING" : "OVERHEAT";
        }
    }
}
