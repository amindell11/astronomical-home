using Substrate.Presentation;
using UnityEngine;

namespace Substrate.Sectors.Elements.Terrain
{
    /// <summary>A thin beam between two points with pulses that travel along it, looping.</summary>
    public sealed class SignalPulse : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Where the signal leaves, e.g. the receiver bank's emitter.")]
        [SerializeField] private Transform from;
        [Tooltip("Where the signal arrives, e.g. the relay's core.")]
        [SerializeField] private Transform to;
        [Tooltip("The beam drawn from the source to the target each frame; its two positions are overwritten.")]
        [SerializeField] private LineRenderer beam;
        [Tooltip("Pulse marks moved along the beam, spaced evenly in time so one leaves as another arrives.")]
        [SerializeField] private Transform[] pulses = System.Array.Empty<Transform>();
        [Tooltip("Seconds one pulse takes from the source to the target. Lower reads as a busier signal.")]
        [SerializeField, Min(0.1f)] private float travelSeconds = 2.4f;

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void LateUpdate()
        {
            var start = from.position;
            var end = to.position;
            beam.positionCount = 2;
            beam.SetPosition(0, start);
            beam.SetPosition(1, end);
            var direction = end - start;
            var facing = direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            for (var i = 0; i < pulses.Length; i++)
            {
                var along = Mathf.Repeat(Time.time / travelSeconds + (float)i / pulses.Length, 1f);
                pulses[i].SetPositionAndRotation(Vector3.Lerp(start, end, along), facing);
            }
        }
    }
}
