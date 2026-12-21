using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    /// <summary>
    /// The lane holds still while both ships cross it. The mine stays where it dropped; the pursuer
    /// stalls, dims and sparks, and its guns go quiet until the stall ends.
    /// </summary>
    internal sealed class IonMineScene : RangeScene
    {
        private const float Step = .02f;
        private const float DropLead = .5f;
        private const float Tail = .3f;
        private const float Clear = .5f;
        private const float FirstBolt = .12f;
        private const float AfterStall = .3f;
        private const float MineRadius = 7.5f;
        private const float FlashInner = 10f;
        private const float FlashOuter = 34f;
        private const float ArmRadius = 14f;

        private struct Bolt
        {
            public float Time;
            public float Behind;
            public float Off;
            public bool OnLine;
        }

        private readonly Rounds rounds;
        private readonly List<Bolt> bolts = new();
        private readonly float speed;
        private readonly float boltSpeed;
        private readonly float drag;
        private readonly float gap;
        private readonly float dropGap;
        private readonly float arming;
        private readonly float boltLength;
        private readonly float boltReach;
        private readonly float blastRadius;
        private readonly float expandSpeed;
        private readonly float blastLife;
        private readonly float detU;
        private readonly float lagMax;
        private readonly bool stalled;

        public IonMineScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (IonMines)weapon;
            var mine = gun.ProjectilePrefab;
            rounds = gun.Rounds;
            if (!mine || !mine.BlastPrefab || mine.BlastPrefab.ExpandSpeed <= 0f || !rounds)
                throw new InvalidOperationException($"{gun.name} needs its mine, expanding blast and rack.");
            var blast = mine.BlastPrefab;

            var engine = look.ChaseEngine;
            var pursuer = look.PursuerGun;
            var cooldown = pursuer.CooldownCondition;
            var laser = pursuer.projectilePrefab;
            if (!cooldown || cooldown.FireRate <= 0f || !laser)
                throw new InvalidOperationException($"{pursuer.name} needs its cooldown and bolt.");

            speed = engine.maxSpeed;
            drag = engine.linearDrag;
            gap = look.MinePursuerGap;
            dropGap = mine.DropGap;
            arming = mine.ArmingTime;
            // The pursuer carries its own speed into every bolt; it never fires while stalled.
            boltSpeed = laser.LaserSpeed + speed;
            boltLength = look.BoltLength(FirePattern.Single);
            boltReach = laser.MaxDistance;
            blastRadius = blast.MaxRadius;
            expandSpeed = blast.ExpandSpeed;
            blastLife = blastRadius / expandSpeed;
            var tripAge = Trip(mine);
            Detonation = DropTime + tripAge;
            detU = Behind(tripAge);
            var meet = BlastMeet();
            stalled = meet < blastLife;
            StallStart = Detonation + meet;
            var stallFor = blast.StallSeconds;
            StallLength = stalled ? stallFor : 0f;
            StallEnd = StallStart + stallFor;
            lagMax = Lag(stallFor);
            Compress = look.OrdnanceDeadCompress;
            SimLength = DropTime + rounds.ReloadTime + Tail;
            Dead0 = Mathf.Min(SimLength, StallEnd + Clear);
            for (var time = FirstBolt; time < StallEnd + AfterStall; time += cooldown.FireRate)
                if (!StalledAt(time))
                    bolts.Add(Fired(time));
        }

        internal float DropTime => DropLead;
        internal float Detonation { get; }
        internal float StallStart { get; }
        internal float StallLength { get; }
        internal float StallEnd { get; }

        internal bool FiresDuringStall => bolts.Any(bolt => StalledAt(bolt.Time));

        internal AmmoFill AmmoAt(float time) => SequentialAmmo.At(rounds, DropTime, time);

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var exhaust = Exhaust();
            foreach (var bolt in bolts)
            {
                var age = t - bolt.Time;
                if (age < 0f) break;
                if (boltSpeed * age > boltReach) continue;
                var from = Aft(bolt.Time, bolt.Behind);
                var front = from + boltSpeed * age;
                var stop = bolt.OnLine ? Mathf.Min(front, TailAt(t) - exhaust) : front;
                RangeShapes.Needle(ink, Look, Lane.At(front - boltLength, bolt.Off), Lane.At(front, bolt.Off),
                    (from - front + boltLength) * Lane.Ppu, (stop - front + boltLength) * Lane.Ppu);
            }

            if (t >= DropTime && t < Detonation)
                DrawMine(ink, t);
            var blastAge = t - Detonation;
            if (blastAge >= 0f && blastAge < blastLife + Look.BlastHold)
            {
                var radius = Mathf.Min(blastRadius, expandSpeed * blastAge) * Lane.Ppu;
                ink.Ring(Lane.At(Aft(t, BlastBehind(t))), radius, Look.InkWeight, Look.Ink);
            }

            var (off, yaw) = Swerve(t);
            var stalledNow = StalledAt(t);
            var nose = Lane.At(Aft(t, PursuerBehind(t)), off);
            RangeShapes.Enemy(ink, Look, nose, 1f, stalledNow ? Look.StalledEnemy : Look.Enemy, false, 3f,
                ShownLength(Compress), tau, yaw, IdleScale(t), stalledNow ? 0f : Look.Plume);
            if (stalledNow)
                RangeShapes.Sparks(ink, Look, nose, tau);
            RangeShapes.Kite(ink, Look, Lane.At(TailAt(t)) + new Vector2(Look.ShipLength, 0f), tau);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            readouts.Pips("MINES", rounds.MaxAmmo, fill.Count, fill.Progress, 22f, 30f);
        }

        public override string Caution(float t) => StalledAt(t) ? "NO DAMAGE" : null;

        private bool StalledAt(float time) => stalled && time >= StallStart && time < StallEnd;

        private float Trip(IonMine mine)
        {
            var age = arming;
            while (age < mine.FuseTime && gap - Behind(age) > mine.ProximityRadius)
                age += Step;
            return age;
        }

        private float BlastMeet()
        {
            var age = 0f;
            while (age < blastLife && Mathf.Abs(gap - BlastBehind(Detonation + age)) > expandSpeed * age)
                age += Step * .25f;
            return age;
        }

        private float Behind(float age)
        {
            var slide = age >= arming || arming <= 0f
                ? dropGap
                : 2f * dropGap / arming * age * (1f - age / (2f * arming));
            return speed * age + slide;
        }

        private float BlastBehind(float time) => detU + speed * (time - Detonation);

        private float TailAt(float time) => Look.MineDropAt + speed * (time - DropTime);

        private float Aft(float time, float behind) => TailAt(time) - behind;

        private float Lag(float seconds) => speed * seconds - StagedHull.Coast(speed, drag, seconds);

        private float PursuerBehind(float time)
        {
            if (!stalled || time < StallStart) return gap;
            if (time < StallEnd) return gap + Lag(time - StallStart);
            var span = SimLength - .4f - StallEnd;
            var back = span <= 1e-4f ? 1f : Mathf.Clamp01((time - StallEnd) / span);
            return gap + lagMax * (1f - back);
        }

        private Bolt Fired(float time)
        {
            var off = Swerve(time).off;
            var half = RangeShapes.KiteShoulder.y * Look.ShipLength / Lane.Ppu;
            return new Bolt { Time = time, Behind = PursuerBehind(time), Off = off, OnLine = Mathf.Abs(off) <= half };
        }

        private (float off, float yaw) Swerve(float time)
        {
            var yaw = Look.MineSwerveYaw * Mathf.Deg2Rad;
            var lead = Look.MineSwerve * .25f;
            var start = StallStart - Look.MineSwerveLead;
            if (!stalled || time < start) return default;
            if (time < StallStart)
            {
                var span = (time - start) / Look.MineSwerveLead;
                var shaped = span * span;
                return (lead * shaped, yaw * shaped * (3f - 2f * span));
            }

            if (time < StallEnd)
            {
                var stallFor = StallEnd - StallStart;
                var along = drag > 1e-4f
                    ? (1f - Mathf.Exp(-drag * (time - StallStart))) / (1f - Mathf.Exp(-drag * stallFor))
                    : (time - StallStart) / stallFor;
                return (lead + (Look.MineSwerve - lead) * along, yaw);
            }

            var recover = Mathf.Clamp01((time - StallEnd) / .8f);
            var ease = Smooth(recover);
            return (Look.MineSwerve * (1f - ease), yaw * (1f - ease) - .7f * yaw * Mathf.Sin(Mathf.PI * recover));
        }

        private float IdleScale(float time)
        {
            var start = StallStart - Look.MineSwerveLead;
            if (!stalled || time < start) return 1f;
            if (time < StallStart)
                return 1f - (time - start) / Look.MineSwerveLead;
            return Mathf.Clamp01((time - StallEnd - .8f) / .6f);
        }

        private void DrawMine(RangeInk ink, float time)
        {
            var age = time - DropTime;
            var at = Lane.At(Aft(time, Behind(age)));
            if (age < Look.MineDropFlash)
            {
                var flash = age / Look.MineDropFlash;
                ink.Ring(at, Mathf.Lerp(FlashInner, FlashOuter, flash), Look.InkWeight * (1f - flash), Look.Ink);
            }

            ink.Disc(at, MineRadius, Look.Ink);
            if (age >= arming)
                ink.Ring(at, ArmRadius, Look.FrameWeight, Look.Ink);
        }

        private float Exhaust() =>
            Look.Plume <= 0f ? 0f : (Look.JetGap + Look.Plume * RangeShapes.JetScale) / Lane.Ppu;
    }
}
