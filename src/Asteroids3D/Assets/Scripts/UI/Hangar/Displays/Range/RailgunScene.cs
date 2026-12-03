using System;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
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
        private readonly struct Fragment
        {
            public Fragment(float ax, float ay, float dx, float dy, float speed, float size, float seed)
            {
                Ax = ax;
                Ay = ay;
                Dx = dx;
                Dy = dy;
                Speed = speed;
                Size = size;
                Seed = seed;
            }

            public float Ax { get; }
            public float Ay { get; }
            public float Dx { get; }
            public float Dy { get; }
            public float Speed { get; }
            public float Size { get; }
            public float Seed { get; }
        }

        private readonly float fireT;
        private readonly float fadeTime;
        private readonly BeamTarget[] targets;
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
            Beam = BeamStrike.Fire(gun.Damage, gun.BeamRange, targets);
            fragments = Fragments(look.RockHull, look.RockDamage, look.RockSpawn, look.RockFrag);
            SimLength = fireT + gun.CooldownCondition.FireRate;
            var killed = false;
            var lived = false;
            for (var i = 0; i < Beam.Hits.Count; i++)
            {
                if (Beam.Hits[i].Killed) killed = true;
                else lived = true;
            }

            var shows = Mathf.Max(fadeTime, killed ? look.BreakTime : 0f, lived ? look.HitHold : 0f);
            Dead0 = Mathf.Min(SimLength, fireT + shows + .25f);
            Compress = look.RailgunDeadCompress;
        }

        public override float SimLength { get; }
        public override float Dead0 { get; }
        public override float Compress { get; }

        internal BeamResult Beam { get; }

        public override RangeReach Reach()
        {
            var range = ((Railguns)Weapon).BeamRange;
            return new RangeReach(range, Mathf.RoundToInt(range).ToString());
        }

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var y = lane.Y(0f);
            var charging = t < fireT;
            var age = t - fireT;
            if (!charging && age < fadeTime)
                ink.Stroke(new Vector2(lane.X(0f), y), new Vector2(lane.X(Beam.End), y), Look.BeamWidth, Look.Ink);

            var shown = ShownLength(Compress);
            for (var i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                var struck = TryHit(target, out var hit);
                var x = lane.X(target.Distance);
                if (!charging && struck && hit.Killed)
                {
                    if (target.Rock)
                        DrawFragments(ink, lane, x, y, tau - fireT);
                    else if (age < Look.BreakTime)
                    {
                        var drift = RangeShapes.Idle(target.Distance, Look.IdleSway, Look.IdleYaw, shown, fireT);
                        RangeShapes.Shatter(ink, new Vector2(x + drift.X, y + drift.Y), Look.EnemyLength, -1f,
                            Look.Enemy, age / Look.BreakTime);
                    }

                    continue;
                }

                var lit = !charging && struck && age < Look.HitHold;
                if (target.Rock)
                    RangeShapes.Rock(ink, new Vector2(x, y), Look.RockSize, lit, 17f, 0f, Look.Leader, Look.HitHalo,
                        Look.FrameWeight, Look.Ink);
                else
                    RangeShapes.Enemy(ink, new Vector2(x, y), Look.EnemyLength, -1f, Look.Enemy, lit, Look.HitHalo,
                        Look.FrameWeight, Look.Ink, target.Distance, Look.IdleSway, Look.IdleYaw, shown, tau);
            }

            RangeShapes.Kite(ink, new Vector2(lane.X(0f), y), Look.ShipLength, 1f, Look.Blue,
                charging ? 0f : Look.Plume, Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var charging = t < fireT;
            readouts.Ramp("CHARGE", charging ? t / fireT : 0f, charging);
        }

        public override string Caution(float t) => t < fireT ? "ENGINES CUT" : null;

        private void DrawFragments(RangeInk ink, RangeLane lane, float x, float y, float drift)
        {
            var rock = Look.RockSize;
            for (var i = 0; i < fragments.Length; i++)
            {
                var piece = fragments[i];
                var px = x + piece.Ax * rock * .5f + piece.Dx * piece.Speed * drift * lane.Ppu;
                var py = y + piece.Ay * rock * .5f + piece.Dy * piece.Speed * drift * lane.Ppu;
                var turn = drift * (RangeShapes.Hash(piece.Seed) - .5f) * 1.6f;
                RangeShapes.Rock(ink, new Vector2(px, py), rock * piece.Size, false, piece.Seed, turn, Look.Leader,
                    Look.HitHalo, Look.FrameWeight, Look.Ink);
            }
        }

        private bool TryHit(BeamTarget target, out BeamHit hit)
        {
            for (var i = 0; i < Beam.Hits.Count; i++)
            {
                var candidate = Beam.Hits[i];
                if (candidate.Rock != target.Rock || candidate.Distance != target.Distance) continue;
                hit = candidate;
                return true;
            }

            hit = default;
            return false;
        }

        // Fixed at the middle roll, so the break repeats.
        private static Fragment[] Fragments(float health, AsteroidDamage damage, AsteroidSpawnSettings spawn,
            AsteroidFragSettings frag)
        {
            var mass = health / damage.HealthPerUnitVolume * spawn.density;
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
                pieces[i] = new Fragment(
                    (float)Math.Cos(angle), (float)Math.Sin(angle),
                    (float)(dx / span), (float)(dy / span),
                    frag.baseSeparationSpeed * (0.8f + 0.4f * RangeShapes.Hash(i + 53)),
                    (float)Math.Pow(frag.massLossFactor * share[i] / total, 1d / 3d),
                    40 + i * 11);
            }

            return pieces;
        }
    }
}
