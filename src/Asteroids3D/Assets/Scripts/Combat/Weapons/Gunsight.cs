using System;
using Movement;
using UnityEngine;
using Combat.Targeting;
using Substrate;
using Utils;

namespace Combat.Weapons
{
    /// <summary>Builds the <see cref="TargetingContext"/> for one weapon against a world-space target point and defers the fire/envelope policy to the weapon — target-supplier-agnostic.</summary>
    public sealed class Gunsight
    {
        private readonly WeaponComponent weapon;
        private readonly Func<Kinematics> pose;
        private readonly LosCache los = new();
        // Observation queries get their own cache so reward/telemetry reads never mutate the firing path's LOS state.
        private readonly LosCache observationLos = new();

        public Gunsight(WeaponComponent weapon, Func<Kinematics> pose)
        {
            this.weapon = weapon;
            this.pose = pose;
        }

        public Vector3 FirePoint => weapon ? weapon.FireOrigin : Vector3.zero;

        /// <summary>Whether the fire plan holds the trigger here; pass targetRoot when the target is itself an obstacle.</summary>
        public bool Evaluate(Vector3 targetWorld, Transform targetRoot = null) =>
            weapon && weapon.HoldTrigger(BuildContext(targetWorld, los, targetRoot));

        /// <summary>Whether the target sits in the weapon's geometric envelope (readiness excluded); read-only w.r.t. the firing path.</summary>
        public bool InEnvelope(Vector3 targetWorld)
        {
            if (!weapon) return false;
            var context = BuildContext(targetWorld, observationLos);
            return weapon.InEnvelope(in context);
        }

        private TargetingContext BuildContext(Vector3 targetWorld, LosCache losCache, Transform targetRoot = null)
        {
            var k = pose();
            var targetPlane = GamePlane.WorldPointToPlane(targetWorld);
            var angle = TargetingMath.AngleTo(k, targetPlane);

            return new TargetingContext
            {
                distanceToTarget = TargetingMath.DistanceTo(k, targetPlane),
                angleToTarget = angle,
                hasLineOfSight = targetRoot
                    ? LineOfSight.IsClear(FirePoint, targetWorld, targetRoot, TargetingMath.ObstacleMask)
                    : losCache.IsClear(FirePoint, targetWorld, angle, weapon.LineOfSightAngle),
            };
        }
    }
}
