using System;
using UnityEngine;

namespace Combat.Tethers
{
    public enum TetherEnd { None, TimedOut, Lost, Snapped }

    /// <summary>
    /// Spring-damper between two <see cref="HookTarget"/> ends, built to one <see cref="TetherSpec"/>.
    /// Each physics step reels the rest length, then pulls along the line while it is taut. The owner
    /// drops the tether when <see cref="Step"/> reports that it timed out, lost an end, or stretched
    /// past its limit, and binds it on each hooked ship's <see cref="TetherChannel"/> while it lives.
    /// </summary>
    public sealed class Tether
    {
        private readonly HookTarget endA;
        private readonly HookTarget endB;
        private readonly Vector3 localA;
        private readonly Vector3 localB;
        private readonly bool pullCenterOfMassA;
        private readonly bool pullCenterOfMassB;
        private float elapsed;

        public Tether(HookTarget endA, Vector3 worldPointA, bool pullCenterOfMassA, HookTarget endB, Vector3 worldPointB,
            bool pullCenterOfMassB, in TetherSpec spec)
        {
            if (!endA.Body) throw new ArgumentNullException(nameof(endA));
            if (!endB.Body) throw new ArgumentNullException(nameof(endB));
            this.endA = endA;
            this.endB = endB;
            localA = endA.Body.transform.InverseTransformPoint(worldPointA);
            localB = endB.Body.transform.InverseTransformPoint(worldPointB);
            this.pullCenterOfMassA = pullCenterOfMassA;
            this.pullCenterOfMassB = pullCenterOfMassB;
            Spec = spec;
            Length = Vector3.Distance(ForcePointA, ForcePointB);
        }

        public TetherSpec Spec { get; }

        public HookTarget EndA => endA;
        public HookTarget EndB => endB;
        public Vector3 PointA => endA.WorldPoint(localA);
        public Vector3 PointB => endB.WorldPoint(localB);
        public Vector3 ForcePointA => pullCenterOfMassA ? endA.CenterOfMass : PointA;
        public Vector3 ForcePointB => pullCenterOfMassB ? endB.CenterOfMass : PointB;
        public float Length { get; private set; }
        public float TensionRatio { get; private set; }
        public float SecondsLeft => Mathf.Max(0f, Spec.MaxSeconds - elapsed);

        public TetherEnd Step(float dt)
        {
            var spec = Spec;
            elapsed += dt;
            if (elapsed >= spec.MaxSeconds)
            {
                TensionRatio = 0f;
                return TetherEnd.TimedOut;
            }

            if (!endA.Alive || !endB.Alive)
            {
                TensionRatio = 0f;
                return TetherEnd.Lost;
            }

            Length = TetherLaw.Reel(Length, spec.ReelRate, spec.MinLength, dt);
            var posA = ForcePointA;
            var posB = ForcePointB;
            var offset = posB - posA;
            var distance = offset.magnitude;
            if (TetherLaw.Overloaded(distance, Length, spec.MaxStretch))
            {
                TensionRatio = 1f;
                return TetherEnd.Snapped;
            }

            if (distance <= 1e-4f)
            {
                TensionRatio = 0f;
                return TetherEnd.None;
            }

            var dir = offset / distance;
            var velA = pullCenterOfMassA ? endA.Body.linearVelocity : endA.Body.GetPointVelocity(posA);
            var velB = pullCenterOfMassB ? endB.Body.linearVelocity : endB.Body.GetPointVelocity(posB);
            var separation = Vector3.Dot(velB - velA, dir);
            var tension = TetherLaw.Tension(distance, Length, separation, spec.Stiffness, spec.Damping, spec.MaxForce);
            TensionRatio = spec.MaxForce > 0f ? Mathf.Clamp01(tension / spec.MaxForce) : tension > 0f ? 1f : 0f;
            if (tension > 0f)
            {
                if (pullCenterOfMassA)
                    endA.Body.AddForce(dir * tension, ForceMode.Force);
                else
                    endA.Body.AddForceAtPosition(dir * tension, posA, ForceMode.Force);
                if (pullCenterOfMassB)
                    endB.Body.AddForce(-dir * tension, ForceMode.Force);
                else
                    endB.Body.AddForceAtPosition(-dir * tension, posB, ForceMode.Force);
            }

            return TetherEnd.None;
        }
    }
}
