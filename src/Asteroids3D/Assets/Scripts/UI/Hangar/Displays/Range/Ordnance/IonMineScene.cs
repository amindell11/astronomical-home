using System;
using System.Collections.Generic;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    /// <summary>
    /// The lane holds still while both ships cross it. The mine stays where it dropped; the pursuer
    /// stalls, dims and sparks, and its guns keep firing through the stall.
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
        private const float JetScale = 2.1f;

        private readonly struct Bolt
        {
            public Bolt(float time, float behind, float off, float world, bool onLine)
            {
                Time = time;
                Behind = behind;
                Off = off;
                World = world;
                OnLine = onLine;
            }

            public float Time { get; }
            public float Behind { get; }
            public float Off { get; }
            public float World { get; }
            public bool OnLine { get; }
        }

        private readonly struct Steer
        {
            public Steer(float off, float yaw)
            {
                Off = off;
                Yaw = yaw;
            }

            public float Off { get; }
            public float Yaw { get; }
        }

        private readonly float[] shots;
        private readonly List<Bolt> bolts = new();
        private readonly float speed;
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
            if (!mine)
                throw new InvalidOperationException($"{gun.name} drops no mine.");
            var blast = mine.BlastPrefab;
            if (!blast)
                throw new InvalidOperationException($"{gun.name} has no blast.");
            if (blast.ExpandSpeed <= 0f)
                throw new InvalidOperationException($"{blast.name} has no expand speed.");
            var rounds = gun.Rounds;
            if (!rounds)
                throw new InvalidOperationException($"{gun.name} has no rack.");
            if (look.OrdnanceDeadCompress < 1f)
                throw new InvalidOperationException($"{look.name} compresses ordnance dead time below real time.");

            var engine = look.ChaseEngine;
            var pursuer = look.PursuerGun;
            var cooldown = pursuer.CooldownCondition;
            if (!cooldown)
                throw new InvalidOperationException($"{pursuer.name} has no cooldown.");
            if (cooldown.FireRate <= 0f)
                throw new InvalidOperationException($"{pursuer.name} has no fire rate.");
            var laser = pursuer.projectilePrefab;
            if (!laser)
                throw new InvalidOperationException($"{pursuer.name} fires no bolt.");

            speed = engine.maxSpeed;
            drag = engine.linearDrag;
            gap = look.MinePursuerGap;
            dropGap = mine.DropGap;
            arming = mine.ArmingTime;
            ChaseSpeed = speed;
            BoltSpeed = laser.LaserSpeed;
            BoltInterval = cooldown.FireRate;
            boltLength = look.BoltLength(FirePattern.Single);
            boltReach = laser.MaxDistance;
            blastRadius = blast.MaxRadius;
            expandSpeed = blast.ExpandSpeed;
            blastLife = blastRadius / expandSpeed;
            DropTime = DropLead;
            TripAge = Trip();
            Detonation = DropTime + TripAge;
            detU = Behind(TripAge);
            var meet = BlastMeet();
            stalled = meet < blastLife;
            StallStart = Detonation + meet;
            var stallFor = blast.StallSeconds;
            StallLength = stalled ? stallFor : 0f;
            var stallEnd = StallStart + stallFor;
            lagMax = Lag(stallFor);
            Compress = look.OrdnanceDeadCompress;
            SimLength = DropTime + rounds.ReloadTime + Tail;
            Dead0 = Mathf.Min(SimLength, stallEnd + Clear);
            shots = new[] { DropTime };
            for (var time = FirstBolt; time < stallEnd + AfterStall; time += BoltInterval)
                bolts.Add(Fired(time));
        }

        public override float SimLength { get; }
        public override float Dead0 { get; }
        public override float Compress { get; }

        internal float ChaseSpeed { get; }
        internal float BoltSpeed { get; }
        internal float BoltInterval { get; }
        internal float DropTime { get; }
        internal float TripAge { get; }
        internal float Detonation { get; }
        internal float StallStart { get; }
        internal float StallLength { get; }

        internal bool FiresDuringStall
        {
            get
            {
                if (!stalled) return false;
                var end = StallStart + StallLength;
                for (var i = 0; i < bolts.Count; i++)
                    if (bolts[i].Time >= StallStart && bolts[i].Time < end) return true;
                return false;
            }
        }

        internal AmmoFill AmmoAt(float time)
        {
            var rounds = ((IonMines)Weapon).Rounds;
            return SequentialAmmo.At(rounds.MaxAmmo, rounds.ReloadTime, shots, time);
        }

        public override RangeReach Reach() => RangeReach.None;

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var y = lane.Y(0f);
            var exhaust = Exhaust();
            for (var i = 0; i < bolts.Count; i++)
            {
                var bolt = bolts[i];
                var age = t - bolt.Time;
                if (age < 0f) break;
                if (bolt.World * age > boltReach) continue;
                var from = Aft(bolt.Time, bolt.Behind);
                var front = from + bolt.World * age;
                var stop = bolt.OnLine ? Mathf.Min(front, TailAt(t) - exhaust) : front;
                var lateral = lane.Y(bolt.Off);
                RangeShapes.Needle(ink,
                    new Vector2(lane.X(front - boltLength), lateral),
                    new Vector2(lane.X(front), lateral),
                    (from - front + boltLength) * lane.Ppu,
                    (stop - front + boltLength) * lane.Ppu,
                    Look.InkWeight, Look.Ink);
            }

            if (t >= DropTime && t < Detonation)
                DrawMine(ink, t, y);
            var blastAge = t - Detonation;
            if (blastAge >= 0f && blastAge < blastLife + Look.BlastHold)
            {
                var radius = Mathf.Min(blastRadius, expandSpeed * blastAge) * lane.Ppu;
                ink.Ring(new Vector2(lane.X(Aft(t, BlastBehind(t))), y), radius, Look.InkWeight, Look.Ink);
            }

            var steer = Swerve(t);
            var stalledNow = stalled && t >= StallStart && t < StallStart + StallLength;
            var nose = new Vector2(lane.X(Aft(t, PursuerBehind(t))), lane.Y(steer.Off));
            var color = stalledNow ? Dim(Look.Enemy, Look.MineStallDim) : Look.Enemy;
            var shown = ShownLength(Compress);
            RangeShapes.Enemy(ink, nose, Look.EnemyLength, 1f, color, false, Look.HitHalo, Look.FrameWeight,
                Look.Ink, 3f, Look.IdleSway, Look.IdleYaw, shown, tau, steer.Yaw, IdleScale(t),
                stalledNow ? 0f : Look.Plume, Look.JetGap, Look.Ink);
            if (stalledNow)
                RangeShapes.Sparks(ink, nose, Look.EnemyLength, tau, Look.Ink);
            RangeShapes.Kite(ink, new Vector2(lane.X(TailAt(t)) + Look.ShipLength, y), Look.ShipLength, 1f,
                Look.Blue, Look.Plume, Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            var rounds = ((IonMines)Weapon).Rounds;
            readouts.Pips("MINES", rounds.MaxAmmo, fill.Count, fill.Progress, 22f, 30f);
        }

        public override string Caution(float t) =>
            stalled && t >= StallStart && t < StallStart + StallLength ? "GUNS STILL LIVE" : null;

        private float Trip()
        {
            var age = arming;
            while (age < ((IonMines)Weapon).ProjectilePrefab.FuseTime && gap - Behind(age) > Proximity)
                age += Step;
            return age;
        }

        private float Proximity => ((IonMines)Weapon).ProjectilePrefab.ProximityRadius;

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
            var end = StallStart + StallLength;
            if (time < end) return gap + Lag(time - StallStart);
            var span = SimLength - .4f - end;
            var back = span <= 1e-4f ? 1f : Mathf.Clamp01((time - end) / span);
            return gap + lagMax * (1f - back);
        }

        private float PursuerSpeed(float time)
        {
            var end = StallStart + StallLength;
            if (stalled && time >= StallStart && time < end)
                return speed * Mathf.Exp(-drag * (time - StallStart));
            return speed;
        }

        private Bolt Fired(float time)
        {
            var steer = Swerve(time);
            var off = steer.Off;
            var half = RangeShapes.KiteShoulder.y * Look.ShipLength / Lane.Ppu;
            return new Bolt(time, PursuerBehind(time), off, BoltSpeed + PursuerSpeed(time), Mathf.Abs(off) <= half);
        }

        private Steer Swerve(float time)
        {
            var yaw = Look.MineSwerveYaw * Mathf.Deg2Rad;
            var lead = Look.MineSwerve * .25f;
            var start = StallStart - Look.MineSwerveLead;
            if (!stalled || time < start) return new Steer(0f, 0f);
            if (time < StallStart)
            {
                var span = Look.MineSwerveLead > 0f ? (time - start) / Look.MineSwerveLead : 1f;
                var shaped = span * span;
                return new Steer(lead * shaped, yaw * shaped * (3f - 2f * span));
            }

            var end = StallStart + StallLength;
            if (time < end)
            {
                var stallFor = end - StallStart;
                var along = drag > 1e-4f
                    ? (1f - Mathf.Exp(-drag * (time - StallStart))) / (1f - Mathf.Exp(-drag * stallFor))
                    : (time - StallStart) / stallFor;
                return new Steer(lead + (Look.MineSwerve - lead) * along, yaw);
            }

            var recover = Mathf.Clamp01((time - end) / .8f);
            var ease = recover * recover * (3f - 2f * recover);
            return new Steer(Look.MineSwerve * (1f - ease),
                yaw * (1f - ease) - .7f * yaw * Mathf.Sin(Mathf.PI * recover));
        }

        private float IdleScale(float time)
        {
            var start = StallStart - Look.MineSwerveLead;
            if (!stalled || time < start) return 1f;
            if (time < StallStart)
                return 1f - (time - start) / Mathf.Max(Look.MineSwerveLead, 1e-3f);
            return Mathf.Clamp01((time - (StallStart + StallLength) - .8f) / .6f);
        }

        private void DrawMine(RangeInk ink, float time, float y)
        {
            var age = time - DropTime;
            var at = new Vector2(Lane.X(Aft(time, Behind(age))), y);
            if (Look.MineDropFlash > 0f && age < Look.MineDropFlash)
            {
                var flash = age / Look.MineDropFlash;
                ink.Ring(at, Mathf.Lerp(FlashInner, FlashOuter, flash), Look.InkWeight * (1f - flash), Look.Ink);
            }

            ink.Disc(at, MineRadius, Look.Ink);
            if (age >= arming)
                ink.Ring(at, ArmRadius, Look.FrameWeight, Look.Ink);
        }

        private float Exhaust()
        {
            if (Look.Plume <= 0f) return 0f;
            return (Look.JetGap + Look.Plume * JetScale) / Lane.Ppu;
        }

        private static Color Dim(Color color, float scale) =>
            new(color.r * scale, color.g * scale, color.b * scale, color.a);
    }
}
