using UnityEngine;

namespace Objectives.Presentation
{
    public enum ObjectiveCueKind { None, Site, Threat, JumpGate }

    /// <summary>
    /// Sector-agnostic upper-left callout and beacon target carried on <see cref="SectorPhaseProgress"/>.
    /// Any active cue owns the objective callout, directional beacons and optional world area ring,
    /// and suppresses generic lull find calls.
    /// </summary>
    public readonly struct ObjectiveCue
    {
        public ObjectiveCueKind Kind { get; }
        public string Title { get; }
        public string Subtitle { get; }
        public Vector3? Target { get; }
        public Vector3? SecondaryTarget { get; }
        public float? Fill { get; }
        public float RingRadius { get; }
        public bool RingActive { get; }

        public bool Active => Kind != ObjectiveCueKind.None || !string.IsNullOrEmpty(Title);

        public ObjectiveCue(ObjectiveCueKind kind, string title, string subtitle = null,
            Vector3? target = null, Vector3? secondaryTarget = null,
            float? fill = null, float ringRadius = 0f, bool ringActive = false)
        {
            Kind = kind;
            Title = title;
            Subtitle = subtitle;
            Target = target;
            SecondaryTarget = secondaryTarget;
            Fill = fill;
            RingRadius = ringRadius;
            RingActive = ringActive;
        }
    }
}
