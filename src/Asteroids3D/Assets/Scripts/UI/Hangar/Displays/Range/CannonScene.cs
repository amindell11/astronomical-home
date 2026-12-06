using System;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class CannonScene : RangeScene
    {
        private readonly float speed;
        private readonly float reach;
        private readonly float boltLength;
        private readonly float interval;

        public CannonScene(Cannons weapon, RangeLook look, RangeLane lane) : base(weapon, look, lane)
        {
            var projectile = weapon.projectilePrefab;
            if (!projectile || !weapon.CooldownCondition || projectile.LaserSpeed <= 0f ||
                weapon.CooldownCondition.SecondsBetweenShots <= 0f)
                throw new InvalidOperationException($"{weapon.name} needs its moving slug and positive cooldown.");
            speed = projectile.LaserSpeed;
            reach = projectile.MaxDistance;
            boltLength = look.BoltLength(weapon.FirePattern);
            interval = weapon.CooldownCondition.SecondsBetweenShots;
        }

        public override float SimLength => interval;
        public override float Dead0 => interval;
        public override float Compress => 1f;
        public override RangeReach Reach() => new(reach, Mathf.RoundToInt(reach).ToString());

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var y = Lane.Y(0f);
            for (var distance = speed * t; distance - boltLength < reach; distance += speed * interval)
            {
                var tail = new Vector2(Lane.X(distance - boltLength), y);
                var head = new Vector2(Lane.X(distance), y);
                RangeShapes.Slug(ink, tail, head, (boltLength - distance) * Lane.Ppu,
                    (reach - distance + boltLength) * Lane.Ppu, Look.InkWeight, Look.Ink);
            }
            RangeShapes.Kite(ink, new Vector2(Lane.X(0f), y), Look.ShipLength, 1f, Look.Blue,
                Look.Plume, Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t) =>
            readouts.Bar("COOLDOWN", 1f - t / interval, false);

        public override string Caution(float t) => null;
    }
}
