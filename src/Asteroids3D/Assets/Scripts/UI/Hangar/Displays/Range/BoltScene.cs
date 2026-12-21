using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class BoltScene : RangeScene
    {
        private readonly HoldSchedule schedule;
        private readonly Rippers rippers;
        private readonly float speed;
        private readonly float reach;
        private readonly float boltLength;

        public BoltScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            schedule = HoldReplay.Run(weapon, look);
            rippers = weapon as Rippers;
            var projectile = ((WeaponBase<Laser>)weapon).projectilePrefab;
            speed = projectile.LaserSpeed;
            reach = projectile.MaxDistance;
            boltLength = look.BoltLength(weapon.FirePattern);
            SimLength = schedule.EndT;
            Dead0 = schedule.Dead0;
            Compress = look.DeadCompress(weapon.FirePattern);
        }

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var paired = Weapon.FirePattern == FirePattern.Volley;
            var spread = Weapon.FirePattern == FirePattern.Single ? 0f : Look.GunSpread;
            foreach (var shot in schedule.Shots)
            {
                var age = t - shot.Time;
                if (age < 0f) break;
                var distance = speed * age;
                if (distance - boltLength >= reach) continue;
                var clipFrom = (boltLength - distance) * Lane.Ppu;
                var clipTo = (reach - distance + boltLength) * Lane.Ppu;
                for (var gun = 0; gun < (paired ? 2 : 1); gun++)
                {
                    var across = ((paired ? gun : shot.Side) - .5f) * spread;
                    var tail = Lane.At(distance - boltLength, across);
                    var head = Lane.At(distance, across);
                    if (rippers) RangeShapes.Slug(ink, Look, tail, head, clipFrom, clipTo);
                    else RangeShapes.Needle(ink, Look, tail, head, clipFrom, clipTo);
                }
            }

            RangeShapes.Kite(ink, Look, Lane.At(0f), tau);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            if (rippers)
                readouts.Pips("ROUNDS", rippers.Rounds.MaxAmmo, HoldReplay.At(schedule.Ammo, t), 0f, 2f, 4f);
            else
                readouts.Bar("HEAT", HoldReplay.At(schedule.Heat, t) / ((Lasers)Weapon).Heat.MaxHeat,
                    t >= schedule.LockT);
        }

        public override string Caution(float t) =>
            t < schedule.LockT ? null : rippers ? "RELOADING" : "OVERHEAT";
    }
}
