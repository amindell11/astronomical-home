using System;
using Combat.Tethers;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    /// <summary>
    /// Trawl and throw. One harpoon hooks the staged minion, and the cable reels it in on dragged
    /// engines under the throw ring and arrow. The second press spends no round: it drops the cable
    /// and throws the ship down the lane into the far rock with its engines out. The slam lights the
    /// hull and stops there, because the collision law that decides a kill belongs to the sector.
    /// </summary>
    internal sealed class HarpoonScene : RangeScene
    {
        private const float PressLead = .45f;
        private const float Tail = .3f;
        private const float Clear = .25f;
        private const float ThrowHold = 1.2f;
        private const float SnapTime = .15f;
        private const float StreakTime = .12f;
        private const float SlamFlash = .3f;
        private const float ReturnTime = 1.1f;
        private const float RockFace = .74f;
        private const float SlamYaw = 22f;
        private const float RingPulse = 6f;

        private readonly Rounds rounds;
        private readonly Vector2[] barbs = new Vector2[3];
        private readonly TetherSpec cable;
        private readonly float enemyStart;
        private readonly float rockAt;
        private readonly float throwAt;
        private readonly float slamAt;
        private readonly float returnStart;
        private readonly float thrustScale;
        private readonly float drag;

        public HarpoonScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Harpoons)weapon;
            if (gun.Mode != HarpoonMode.Trawl)
                throw new InvalidOperationException($"{gun.name} is a {gun.Mode} harpoon; the range pictures Trawl.");
            var harpoon = gun.ProjectilePrefab;
            rounds = gun.Rounds;
            if (!harpoon || harpoon.LaunchSpeed <= 0f || harpoon.MaxDistance <= 0f || !rounds)
                throw new InvalidOperationException($"{gun.name} needs its moving harpoon and rack.");
            var hull = look.Minion;
            cable = gun.TrawlSpec;
            if (cable.MaxSeconds <= ThrowHold)
                throw new InvalidOperationException($"{gun.name} drops its cable before the throw press.");
            var cap = gun.TrawlThrowMaxImpulse > 0f ? gun.TrawlThrowMaxImpulse / hull.Mass : float.PositiveInfinity;
            ThrowSpeed = Mathf.Min(gun.TrawlThrowSpeed, cap);
            if (ThrowSpeed <= 0f)
                throw new InvalidOperationException($"{gun.name} has no throw.");

            enemyStart = Mathf.Min(look.TargetNear, harpoon.MaxDistance);
            rockAt = look.TargetFar;
            thrustScale = gun.TrawlThrustScale;
            drag = hull.Drag;
            Flight = enemyStart / harpoon.LaunchSpeed;
            HookTime = Press + Flight;
            ThrowTime = HookTime + ThrowHold;
            throwAt = TetherLaw.Reel(enemyStart, cable.ReelRate, cable.MinLength, ThrowHold);
            slamAt = rockAt - (look.RockSize * RockFace + look.EnemyLength * .5f) / lane.Ppu;
            var travel = slamAt - throwAt;
            if (travel <= 0f)
                throw new InvalidOperationException($"{look.name} stages the far rock on the hooked ship.");
            if (drag > 1e-4f && travel * drag >= ThrowSpeed)
                throw new InvalidOperationException($"{gun.name} throws the staged ship short of the rock.");
            SlamTime = ThrowTime + (drag > 1e-4f
                ? -Mathf.Log(1f - travel * drag / ThrowSpeed) / drag
                : travel / ThrowSpeed);
            StallEnd = ThrowTime + gun.TrawlThrowEnginesOutSeconds;
            returnStart = Mathf.Max(StallEnd, SlamTime + SlamFlash);
            Compress = look.OrdnanceDeadCompress;
            Dead0 = returnStart + ReturnTime + Clear;
            SimLength = Mathf.Max(Press + rounds.ReloadTime + Tail, Dead0);
        }

        internal float Press => PressLead;
        internal float Flight { get; }
        internal float HookTime { get; }
        internal float ThrowTime { get; }
        internal float ThrowSpeed { get; }
        internal float SlamTime { get; }
        internal float StallEnd { get; }

        internal AmmoFill AmmoAt(float time) => SequentialAmmo.At(rounds, Press, time);

        private float EnemyAt(float time)
        {
            if (time < HookTime) return enemyStart;
            if (time < ThrowTime)
                return TetherLaw.Reel(enemyStart, cable.ReelRate, cable.MinLength, time - HookTime);
            if (time < SlamTime) return throwAt + StagedHull.Coast(ThrowSpeed, drag, time - ThrowTime);
            return Mathf.Lerp(slamAt, enemyStart, Smooth((time - returnStart) / ReturnTime));
        }

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var length = Look.EnemyLength;
            var muzzle = Lane.At(0f);
            var middle = Lane.At(EnemyAt(t));
            var nose = middle + new Vector2(-length * .5f, 0f);
            var rock = Lane.At(rockAt);
            var face = rock - new Vector2(Look.RockSize * RockFace, 0f);
            var slam = (t - SlamTime) / SlamFlash;
            var struck = slam >= 0f && slam < 1f;

            var jolt = struck ? Look.HitHalo * (1f - slam) * (1f - slam) : 0f;
            RangeShapes.Rock(ink, Look, rock + new Vector2(jolt, 0f), Look.RockSize, 17f);
            DrawCable(ink, t, muzzle, nose);

            var cabled = t >= HookTime && t < ThrowTime;
            var stalled = t >= ThrowTime && t < StallEnd;
            var plume = stalled ? 0f : cabled ? Look.Plume * thrustScale : Look.Plume;
            var lit = t >= SlamTime && t < SlamTime + Look.HitHold;
            RangeShapes.Enemy(ink, Look, nose, -1f, stalled ? Look.StalledEnemy : Look.Enemy, lit, 2f,
                ShownLength(Compress), tau, Yaw(t), IdleScale(t), plume);
            if (stalled)
                RangeShapes.Sparks(ink, Look, middle + new Vector2(length * .5f, 0f), tau);
            if (cabled)
                DrawThrowCue(ink, t, middle, face);
            if (t >= ThrowTime && t < SlamTime)
                DrawStreaks(ink, t, nose);

            var snap = (t - ThrowTime) / SnapTime;
            if (snap >= 0f && snap < 1f)
                ink.Ring(Lane.At(throwAt), CueRadius(ThrowTime) * (1f + .5f * snap),
                    Look.FrameWeight * (1f - snap), Look.Ink);
            if (struck)
                ink.Ring(face, Mathf.Lerp(.2f, .9f, slam) * length, Look.InkWeight * (1f - slam), Look.Ink);
            RangeShapes.Kite(ink, Look, muzzle, tau);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            readouts.Pips("HARPOONS", rounds.MaxAmmo, fill.Count, fill.Progress, 22f, 30f);
        }

        private void DrawCable(RangeInk ink, float t, Vector2 muzzle, Vector2 nose)
        {
            if (t < Press) return;
            var dartLength = Look.InkWeight * 2.6f;
            var dartHalf = Look.InkWeight * .72f;
            if (t >= HookTime && t < ThrowTime)
            {
                ink.Stroke(muzzle, nose, Look.FrameWeight, Look.Ink);
                RangeShapes.Dart(ink, nose + new Vector2(dartLength * .5f, 0f), Vector2.right, dartLength, dartHalf,
                    Look.Ink);
                return;
            }

            var flying = t < HookTime;
            var paid = flying ? (t - Press) / Flight : 1f - (t - ThrowTime) / SnapTime;
            if (paid <= 0f) return;
            var end = flying ? nose : new Vector2(Lane.X(throwAt) - Look.EnemyLength * .5f, muzzle.y);
            var tip = Vector2.Lerp(muzzle, end, paid);
            ink.Stroke(muzzle, tip, Look.FrameWeight * .5f, Look.Leader);
            RangeShapes.Dart(ink, tip, Vector2.right, dartLength, dartHalf, Look.Ink);
        }

        private void DrawThrowCue(RangeInk ink, float t, Vector2 middle, Vector2 face)
        {
            ink.Ring(middle, CueRadius(t), Look.FrameWeight, Look.Ink);
            var jet = Look.JetGap + Look.Plume * thrustScale * RangeShapes.JetScale;
            var from = middle + new Vector2(Look.EnemyLength * .5f + jet + Look.HitHalo, 0f);
            var tip = face + new Vector2(-Look.HitHalo, 0f);
            var head = Look.EnemyLength * .22f;
            ink.Stroke(from, tip, Look.FrameWeight, Look.Ink);
            barbs[0] = tip + new Vector2(-.82f, -.57f) * head;
            barbs[1] = tip;
            barbs[2] = tip + new Vector2(-.82f, .57f) * head;
            ink.StrokePolyline(barbs, Look.FrameWeight, Look.Ink, false);
        }

        private void DrawStreaks(RangeInk ink, float t, Vector2 nose)
        {
            var from = nose.x - Look.HitHalo;
            var speed = ThrowSpeed * Mathf.Exp(-drag * (t - ThrowTime));
            var trail = Mathf.Min(speed * StreakTime * Lane.Ppu, from - (Lane.X(throwAt) - Look.EnemyLength * .5f));
            if (trail <= 0f) return;
            for (var side = -1; side <= 1; side++)
            {
                var y = nose.y + side * Look.EnemyLength * .22f;
                ink.Stroke(new Vector2(from - trail * (side == 0 ? 1f : .6f), y), new Vector2(from, y),
                    Look.FrameWeight * .5f, Look.Leader);
            }
        }

        private float CueRadius(float t) =>
            Look.EnemyLength * .5f + Look.HitHalo + Look.FrameWeight * .5f * Mathf.Sin((t - HookTime) * RingPulse);

        private float Yaw(float t) =>
            t < SlamTime ? 0f : SlamYaw * Mathf.Deg2Rad * (1f - Smooth((t - returnStart) / ReturnTime));

        private float IdleScale(float t)
        {
            if (t < Press) return 1f;
            if (t < HookTime) return 1f - (t - Press) / Flight;
            return Smooth((t - returnStart) / ReturnTime);
        }
    }
}
