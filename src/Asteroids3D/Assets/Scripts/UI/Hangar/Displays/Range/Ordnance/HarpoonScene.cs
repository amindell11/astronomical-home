using System;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    /// <summary>
    /// One harpoon flies to the hook, holds through the beat, then yanks. The pull coasts the staged
    /// minion with its engines cut. The shot deals no direct damage.
    /// </summary>
    internal sealed class HarpoonScene : RangeScene
    {
        private const float PressLead = .45f;
        private const float Tail = .3f;
        private const float Clear = .25f;
        private const float MinGap = 4f;

        private readonly float[] shots;
        private readonly float reach;
        private readonly float launchSpeed;
        private readonly float enemyStart;
        private readonly float drag;

        public HarpoonScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
            var gun = (Harpoons)weapon;
            var harpoon = gun.ProjectilePrefab;
            if (!harpoon)
                throw new InvalidOperationException($"{gun.name} fires no harpoon.");
            if (harpoon.LaunchSpeed <= 0f)
                throw new InvalidOperationException($"{harpoon.name} has no launch speed.");
            if (harpoon.MaxDistance <= 0f)
                throw new InvalidOperationException($"{harpoon.name} has no reach.");
            var rounds = gun.Rounds;
            if (!rounds)
                throw new InvalidOperationException($"{gun.name} has no rack.");
            var hull = look.Minion;
            if (hull.Mass <= 0f)
                throw new InvalidOperationException($"{gun.name} target has no mass.");
            if (look.OrdnanceDeadCompress < 1f)
                throw new InvalidOperationException($"{look.name} compresses ordnance dead time below real time.");

            reach = harpoon.MaxDistance;
            launchSpeed = harpoon.LaunchSpeed;
            enemyStart = Mathf.Min(look.TargetNear, reach);
            Press = PressLead;
            Flight = enemyStart / launchSpeed;
            HookTime = Press + Flight;
            YankTime = HookTime + gun.YankDelaySeconds;
            StallEnd = YankTime + gun.YankEnginesOutSeconds;
            PullSpeed = gun.YankImpulse / hull.Mass;
            drag = hull.Drag;
            shots = new[] { Press };
            Compress = look.OrdnanceDeadCompress;
            SimLength = Press + rounds.ReloadTime + Tail;
            var played = Mathf.Max(StallEnd, YankTime + look.HitHold) + Clear;
            Dead0 = Mathf.Min(SimLength, played);
        }

        public override float SimLength { get; }
        public override float Dead0 { get; }
        public override float Compress { get; }

        internal float Press { get; }
        internal float Flight { get; }
        internal float HookTime { get; }
        internal float YankTime { get; }
        internal float StallEnd { get; }
        internal float PullSpeed { get; }

        internal AmmoFill AmmoAt(float time)
        {
            var rounds = ((Harpoons)Weapon).Rounds;
            return SequentialAmmo.At(rounds.MaxAmmo, rounds.ReloadTime, shots, time);
        }

        public override RangeReach Reach() => new(reach, Mathf.RoundToInt(reach).ToString());

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
            var lane = Lane;
            var slide = StagedHull.Coast(PullSpeed, drag, tau - YankTime);
            var enemyX = Mathf.Max(MinGap, enemyStart - slide);
            var y = lane.Y(0f);
            var muzzle = new Vector2(lane.X(0f), y);
            var enemyCenter = new Vector2(lane.X(enemyX), y);
            var enemyNose = enemyCenter + new Vector2(-Look.EnemyLength * .5f, 0f);

            if (t >= Press && t < HookTime)
            {
                var tip = new Vector2(lane.X(launchSpeed * (t - Press)), y);
                ink.Stroke(muzzle, tip, Look.FrameWeight, Look.Leader);
                RangeShapes.Dart(ink, tip, Vector2.right, 10f, 3.5f, Look.Ink);
            }

            if (t >= HookTime && t < YankTime)
            {
                ink.Stroke(muzzle, enemyNose, Look.InkWeight, Look.Ink);
                ink.Ring(enemyNose, 6f, Look.FrameWeight, Look.Ink);
            }

            var stalled = t >= YankTime && t < StallEnd;
            var lit = t >= HookTime && t < YankTime + Look.HitHold;
            var color = stalled
                ? new Color(Look.Enemy.r * Look.MineStallDim, Look.Enemy.g * Look.MineStallDim,
                    Look.Enemy.b * Look.MineStallDim, Look.Enemy.a)
                : Look.Enemy;
            RangeShapes.Enemy(ink, enemyNose, Look.EnemyLength, -1f, color, lit, Look.HitHalo, Look.FrameWeight,
                Look.Ink, 2f, Look.IdleSway, Look.IdleYaw, ShownLength(Compress), tau, 0f, stalled ? 0f : 1f,
                stalled ? 0f : Look.Plume, Look.JetGap, Look.Ink);
            if (stalled)
                RangeShapes.Sparks(ink, enemyCenter + new Vector2(Look.EnemyLength * .5f, 0f), Look.EnemyLength, tau, Look.Ink);
            RangeShapes.Kite(ink, muzzle, Look.ShipLength, 1f, Look.Blue, Look.Plume, Look.JetGap, tau, Look.Ink);
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            var fill = AmmoAt(t);
            var rounds = ((Harpoons)Weapon).Rounds;
            readouts.Pips("HARPOONS", rounds.MaxAmmo, fill.Count, fill.Progress, 22f, 30f);
        }

        public override string Caution(float t) => null;
    }
}
