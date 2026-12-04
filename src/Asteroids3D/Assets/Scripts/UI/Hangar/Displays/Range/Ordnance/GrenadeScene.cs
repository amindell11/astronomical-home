using System;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    /// <summary>
    /// One charge to the weapon's range, then the blast. The enemy takes the wave's push and coasts
    /// under the staged minion's drag. No friendly ship is on the lane.
    /// </summary>
    internal sealed class GrenadeScene : RangeScene
    {
        private const float PressLead = .45f;
        private const float Tail = .3f;
        private const float Clear = .25f;
        private const float ChargeRadius = 6f;

        private readonly float[] shots;
        private readonly float distance;
        private readonly float burn;
        private readonly float launchSpeed;
        private readonly float braking;
        private readonly float blastLife;
        private readonly float blastRadius;
        private readonly float expandSpeed;
        private readonly float enemyHit;
        private readonly float enemyX;
        private readonly float enemyY;
        private readonly float pushX;
        private readonly float pushY;
        private readonly float drag;

        public GrenadeScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Grenades)weapon;
            var charge = gun.ProjectilePrefab;
            if (!charge)
                throw new InvalidOperationException($"{gun.name} fires no charge.");
            var wave = charge.WavePrefab;
            if (!wave)
                throw new InvalidOperationException($"{gun.name} has no blast.");
            if (wave.ExpandSpeed <= 0f)
                throw new InvalidOperationException($"{wave.name} has no expand speed.");
            var rounds = gun.Rounds;
            if (!rounds)
                throw new InvalidOperationException($"{gun.name} has no rack.");
            var hull = look.Minion;
            if (hull.Mass <= 0f)
                throw new InvalidOperationException($"{gun.name} target has no mass.");
            if (look.OrdnanceDeadCompress < 1f)
                throw new InvalidOperationException($"{look.name} compresses ordnance dead time below real time.");

            var ahead = look.GrenadeEnemyAhead;
            var side = look.GrenadeEnemySide;
            var outDist = Mathf.Sqrt(ahead * ahead + side * side);
            if (outDist < 1e-4f)
                throw new InvalidOperationException($"{look.name} places the concussion target on the blast.");

            distance = gun.Range;
            burn = charge.BurnDistance;
            launchSpeed = charge.LaunchSpeed;
            braking = charge.brakingThrust;
            Flight = charge.FlightTime(distance);
            Press = PressLead;
            Detonation = Press + Mathf.Max(Flight, charge.armingTime);
            blastRadius = wave.MaxRadius;
            expandSpeed = wave.ExpandSpeed;
            blastLife = blastRadius / expandSpeed;
            enemyX = distance + ahead;
            enemyY = side;
            var falloff = ConcussionWave.Falloff(outDist, blastRadius, wave.ImpulseFalloffPower);
            PushSpeed = wave.Impulse * falloff / hull.Mass;
            pushX = ahead / outDist;
            pushY = side / outDist;
            drag = hull.Drag;
            enemyHit = Detonation + outDist / wave.ExpandSpeed;
            shots = new[] { Press };
            Compress = look.OrdnanceDeadCompress;
            SimLength = Press + rounds.ReloadTime + Tail;
            var played = Mathf.Max(Detonation + blastLife + look.BlastHold, enemyHit + look.HitHold) + Clear;
            Dead0 = Mathf.Min(SimLength, played);
        }

        public override float SimLength { get; }
        public override float Dead0 { get; }
        public override float Compress { get; }

        internal float Press { get; }
        internal float Flight { get; }
        internal float Detonation { get; }
        internal float PushSpeed { get; }

        internal AmmoFill AmmoAt(float time)
        {
            var rounds = ((Grenades)Weapon).Rounds;
            return SequentialAmmo.At(rounds.MaxAmmo, rounds.ReloadTime, shots, time);
        }

        public override RangeReach Reach() => new(distance, Mathf.RoundToInt(distance).ToString());

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var slide = StagedHull.Coast(PushSpeed, drag, tau - enemyHit);
            var middle = new Vector2(lane.X(enemyX + pushX * slide), lane.Y(enemyY + pushY * slide));
            var nose = middle + new Vector2(-Look.EnemyLength * .5f, 0f);
            var shown = ShownLength(Compress);
            var lit = t >= enemyHit && t < enemyHit + Look.HitHold;
            RangeShapes.Enemy(ink, nose, Look.EnemyLength, -1f, Look.Enemy, lit, Look.HitHalo, Look.FrameWeight,
                Look.Ink, 2f, Look.IdleSway, Look.IdleYaw, shown, tau);
            if (t >= Press && t < Detonation)
                ink.Disc(new Vector2(lane.X(Flown(t - Press)), lane.Y(0f)), ChargeRadius, Look.Ink);
            var age = t - Detonation;
            if (age >= 0f && age < blastLife + Look.BlastHold)
            {
                var radius = Mathf.Min(blastRadius, expandSpeed * age) * lane.Ppu;
                ink.Ring(new Vector2(lane.X(distance), lane.Y(0f)), radius, Look.InkWeight, Look.Ink);
            }

            RangeShapes.Kite(ink, new Vector2(lane.X(0f), lane.Y(0f)), Look.ShipLength, 1f, Look.Blue, Look.Plume,
                Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            var rounds = ((Grenades)Weapon).Rounds;
            readouts.Pips("CHARGES", rounds.MaxAmmo, fill.Count, fill.Progress, 28f, 34f);
        }

        public override string Caution(float t) => null;

        private float Flown(float age)
        {
            if (age >= Flight) return distance;
            if (distance <= burn)
            {
                var decel = launchSpeed * launchSpeed / (2f * distance);
                return launchSpeed * age - .5f * decel * age * age;
            }

            var coast = (distance - burn) / launchSpeed;
            if (age <= coast) return launchSpeed * age;
            var burnTime = age - coast;
            return distance - burn + launchSpeed * burnTime - .5f * braking * burnTime * burnTime;
        }
    }
}
