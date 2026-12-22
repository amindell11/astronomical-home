using System;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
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

        private readonly Rounds rounds;
        private readonly float distance;
        private readonly float flight;
        private readonly float detonation;
        private readonly float burn;
        private readonly float launchSpeed;
        private readonly float braking;
        private readonly float blastLife;
        private readonly float blastRadius;
        private readonly float expandSpeed;
        private readonly float enemyHit;
        private readonly float enemyX;
        private readonly float enemyY;
        private readonly float pushSpeed;
        private readonly float pushX;
        private readonly float pushY;
        private readonly float drag;

        public GrenadeScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Grenades)weapon;
            var charge = gun.ProjectilePrefab;
            rounds = gun.Rounds;
            if (!charge || !charge.WavePrefab || charge.WavePrefab.ExpandSpeed <= 0f || !rounds)
                throw new InvalidOperationException($"{gun.name} needs its charge, expanding blast and rack.");
            var wave = charge.WavePrefab;
            var hull = look.Minion;

            var ahead = look.GrenadeEnemyAhead;
            var side = look.GrenadeEnemySide;
            var outDist = Mathf.Sqrt(ahead * ahead + side * side);
            if (outDist < 1e-4f)
                throw new InvalidOperationException($"{look.name} places the concussion target on the blast.");

            distance = gun.Range;
            burn = charge.BurnDistance;
            launchSpeed = charge.LaunchSpeed;
            braking = charge.brakingThrust;
            flight = charge.FlightTime(distance);
            detonation = Press + Mathf.Max(flight, charge.armingTime);
            blastRadius = wave.MaxRadius;
            expandSpeed = wave.ExpandSpeed;
            blastLife = blastRadius / expandSpeed;
            enemyX = distance + ahead;
            enemyY = side;
            var falloff = ConcussionWave.Falloff(outDist, blastRadius, wave.ImpulseFalloffPower);
            pushSpeed = wave.Impulse * falloff / hull.Mass;
            pushX = ahead / outDist;
            pushY = side / outDist;
            drag = hull.Drag;
            enemyHit = detonation + outDist / expandSpeed;
            Compress = look.OrdnanceDeadCompress;
            SimLength = Press + rounds.ReloadTime + Tail;
            var played = Mathf.Max(detonation + blastLife + look.BlastHold, enemyHit + look.HitHold) + Clear;
            Dead0 = Mathf.Min(SimLength, played);
        }

        internal float Press => PressLead;

        internal AmmoFill AmmoAt(float time) => SequentialAmmo.At(rounds, Press, time);

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var slide = StagedHull.Coast(pushSpeed, drag, tau - enemyHit);
            var nose = Lane.At(enemyX + pushX * slide, enemyY + pushY * slide) - new Vector2(Look.EnemyLength * .5f, 0f);
            var lit = t >= enemyHit && t < enemyHit + Look.HitHold;
            RangeShapes.Enemy(ink, Look, nose, -1f, Look.Enemy, lit, 2f, ShownLength(Compress), tau);
            if (t >= Press && t < detonation)
                ink.Disc(Lane.At(Flown(t - Press)), ChargeRadius, Look.Ink);
            var age = t - detonation;
            if (age >= 0f && age < blastLife + Look.BlastHold)
            {
                var radius = Mathf.Min(blastRadius, expandSpeed * age) * Lane.Ppu;
                ink.Ring(Lane.At(distance), radius, Look.InkWeight, Look.Ink);
            }

            RangeShapes.Kite(ink, Look, Lane.At(0f), tau);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            readouts.Pips("CHARGES", rounds.MaxAmmo, fill.Count, fill.Progress, 22f, 30f);
        }

        private float Flown(float age)
        {
            if (age >= flight) return distance;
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
