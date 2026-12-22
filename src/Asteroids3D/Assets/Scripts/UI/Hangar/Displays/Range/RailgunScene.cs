using System;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// A charge with the engines cut, then one beam through the rock and two enemies. A kill
    /// breaks and passes its overkill on; a survivor stops the beam.
    /// </summary>
    internal sealed class RailgunScene : RangeScene
    {
        private struct Fragment
        {
            public Vector2 Out;
            public Vector2 Heading;
            public float Speed;
            public float Size;
            public float Seed;
        }

        private readonly float fireT;
        private readonly float fadeTime;
        private readonly BeamTarget[] targets;
        private readonly BeamStrike beam;
        private readonly Fragment[] fragments;

        public RailgunScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Railguns)weapon;
            if (!gun.Charge || !gun.CooldownCondition)
                throw new InvalidOperationException($"{gun.name} needs its charge and cooldown.");
            fireT = gun.Charge.FullChargeTime;
            fadeTime = gun.BeamFadeTime;
            var hull = look.Minion;
            targets = new[]
            {
                new BeamTarget(look.RockAt, look.RockHull, 0f, true),
                new BeamTarget(look.TargetNear, hull.Hull, hull.Shield, false),
                new BeamTarget(look.TargetFar, hull.Hull, hull.Shield, false),
            };
            beam = BeamStrike.Fire(gun.Damage, gun.BeamRange, targets);
            fragments = Fragments(look);
            SimLength = fireT + gun.CooldownCondition.FireRate;
            var shows = Mathf.Max(fadeTime, beam.Hits.Any(hit => hit.Killed) ? look.BreakTime : 0f,
                beam.Hits.Any(hit => !hit.Killed) ? look.HitHold : 0f);
            Dead0 = Mathf.Min(SimLength, fireT + shows + .25f);
            Compress = look.RailgunDeadCompress;
        }

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var charging = t < fireT;
            var age = t - fireT;
            if (!charging && age < fadeTime)
                ink.Stroke(Lane.At(0f), Lane.At(beam.End), Look.BeamWidth, Look.Ink);

            var shown = ShownLength(Compress);
            foreach (var target in targets)
            {
                var struck = TryHit(target, out var hit);
                var at = Lane.At(target.Distance);
                if (!charging && struck && hit.Killed)
                {
                    if (target.Rock)
                        DrawFragments(ink, at, tau - fireT);
                    else if (age < Look.BreakTime)
                        RangeShapes.Shatter(ink, Look,
                            at + RangeShapes.Idle(Look, target.Distance, shown, fireT).sway, age / Look.BreakTime);
                    continue;
                }

                var lit = !charging && struck && age < Look.HitHold;
                if (target.Rock)
                    RangeShapes.Rock(ink, Look, at, Look.RockSize, 17f, hit: lit);
                else
                    RangeShapes.Enemy(ink, Look, at, -1f, Look.Enemy, lit, target.Distance, shown, tau);
            }

            RangeShapes.Kite(ink, Look, Lane.At(0f), tau, burning: !charging);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var charging = t < fireT;
            readouts.Ramp("CHARGE", charging ? t / fireT : 0f, charging);
        }

        public override string Caution(float t) => t < fireT ? "ENGINES CUT" : null;

        private void DrawFragments(RangeInk ink, Vector2 at, float drift)
        {
            var rock = Look.RockSize;
            foreach (var piece in fragments)
                RangeShapes.Rock(ink, Look,
                    at + piece.Out * rock * .5f + piece.Heading * piece.Speed * drift * Lane.Ppu, rock * piece.Size,
                    piece.Seed, drift * (RangeShapes.Hash(piece.Seed) - .5f) * 1.6f);
        }

        private bool TryHit(BeamTarget target, out BeamHit hit)
        {
            foreach (var candidate in beam.Hits)
            {
                if (candidate.Rock != target.Rock || candidate.Distance != target.Distance) continue;
                hit = candidate;
                return true;
            }

            hit = default;
            return false;
        }

        // Fixed at the middle roll, so the break repeats.
        private static Fragment[] Fragments(RangeLook look)
        {
            var frag = look.RockFrag;
            var mass = look.RockHull / look.RockDamage.HealthPerUnitVolume * look.RockSpawn.density;
            var feasible = (int)Math.Min(frag.maxFragments,
                Math.Floor(mass * (double)frag.massLossFactor / frag.minMass));
            if (feasible < frag.minFragments) return Array.Empty<Fragment>();
            var count = frag.minFragments +
                        (int)Math.Floor(Math.Pow(0.5, frag.highCountBias) * (feasible - 1));
            var share = new double[count];
            var total = 0d;
            for (var i = 0; i < count; i++)
            {
                share[i] = 0.7 + 0.6 * RangeShapes.Hash(i * 5 + 2);
                total += share[i];
            }

            var pieces = new Fragment[count];
            for (var i = 0; i < count; i++)
            {
                var angle = (i + 0.5) / count * Math.PI * 2 + 0.5;
                var spin = RangeShapes.Hash(i + 31) * Math.PI * 2;
                var dx = frag.outwardBias * Math.Cos(angle) + frag.bulletBias + frag.randomBias * Math.Cos(spin);
                var dy = frag.outwardBias * Math.Sin(angle) + frag.randomBias * Math.Sin(spin);
                var span = Math.Sqrt(dx * dx + dy * dy);
                if (span < 1e-6) span = 1;
                pieces[i] = new Fragment
                {
                    Out = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)),
                    Heading = new Vector2((float)(dx / span), (float)(dy / span)),
                    Speed = frag.baseSeparationSpeed * (0.8f + 0.4f * RangeShapes.Hash(i + 53)),
                    Size = (float)Math.Pow(frag.massLossFactor * share[i] / total, 1d / 3d),
                    Seed = 40 + i * 11,
                };
            }

            return pieces;
        }
    }
}
