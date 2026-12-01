using System;
using Substrate;
using UnityEngine;

namespace Objectives
{
    public sealed class FixedJumpGate : ExtractionZone
    {
        [SerializeField, Tooltip("Model shown from sector arrival until extraction opens.")]
        private GameObject dormant;

        [SerializeField, Tooltip("Model shown when the pilot can jump from this landmark.")]
        private GameObject ready;

        public override float DepartureHeading => Vector2.SignedAngle(Vector2.up, GamePlane.WorldDirToPlane(transform.up));

        internal FixedJumpGate Place(Transform sector)
        {
            if (!dormant || !ready || dormant == ready)
                throw new InvalidOperationException($"Fixed jump gate '{name}' needs distinct dormant and ready objects.");
            var outbound = sector.rotation * transform.localRotation * Vector3.up;
            if (GamePlane.WorldDirToPlane(outbound).sqrMagnitude < 1e-8f)
                throw new InvalidOperationException($"Fixed jump gate '{name}' needs an outbound axis in the game plane.");

            return Instantiate(this, sector);
        }

        protected override void SetArmed(bool value)
        {
            base.SetArmed(value);
            dormant.SetActive(!value);
            ready.SetActive(value);
        }
    }
}
