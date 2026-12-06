using Combat.Projectiles.Visual;
using Combat.Weapons.Arsenal;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Weapons
{
    [RequireComponent(typeof(Harpoons), typeof(LineRenderer))]
    public sealed class TetherVisual : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Line width in world units while the rope is slack. Range 0.02-0.4; higher values draw a thicker slack line. Full tension widens it toward the taut width.")]
        [SerializeField, Min(0.01f)] private float baseWidth = 0.12f;

        [Tooltip("Line width in world units at full tension. Range 0.05-0.6; higher values thicken the line as the pull grows. The drawn width blends from the slack width up to this.")]
        [SerializeField, Min(0.01f)] private float tautWidth = 0.28f;

        [Tooltip("Line width in world units for a pin anchor waiting on its second hook. Range 0.02-0.3; higher values make that waiting mark easier to see.")]
        [SerializeField, Min(0.01f)] private float beaconWidth = 0.08f;

        [Tooltip("Line color while the rope is slack. Rising tension blends this toward the taut color.")]
        [SerializeField] private Color slackColor = new Color(0.55f, 0.85f, 1f, 0.85f);

        [Tooltip("Line color at full tension. Lower tension blends this back toward the slack color.")]
        [SerializeField] private Color tautColor = new Color(1f, 0.72f, 0.25f, 1f);

        [Tooltip("Line color of a pin anchor waiting on its second hook.")]
        [SerializeField] private Color beaconColor = new Color(0.45f, 1f, 0.85f, 0.55f);

        [Tooltip("Radius in world units of the ring drawn on a pin anchor that is waiting for its second hook. Range 0.3-4; higher values draw a larger ring around the plant. The ring stays on the anchor.")]
        [SerializeField, Min(0f)] private float beaconRadius = 1.35f;

        [Tooltip("How far in world units the waiting-anchor ring grows and shrinks around its radius. Range 0-1.5; higher values pulse wider. Zero holds the ring at a steady size.")]
        [SerializeField, Min(0f)] private float beaconPulseAmplitude = 0.25f;

        [Tooltip("How fast the waiting-anchor ring pulses, in radians per second. Range 0-20; higher values throb faster. Zero freezes the ring at mid-pulse.")]
        [SerializeField, Min(0f)] private float beaconPulseSpeed = 6f;

        [Tooltip("Straight edges used to draw the waiting-anchor ring. Range 8-64; higher values make a rounder ring. Lower values read as a coarser polygon.")]
        [SerializeField, Min(8)] private int beaconSegments = 24;

        private Harpoons weapon;
        private LineRenderer line;

        private void Awake()
        {
            weapon = GetComponent<Harpoons>();
            line = GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.enabled = false;
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            // Presentation can be applied before Awake.
            if (line) line.enabled = false;
        }

        private void LateUpdate()
        {
            var state = weapon.GetVisualState();
            if (!state.Active)
            {
                line.enabled = false;
                return;
            }

            line.enabled = true;
            if (state.IsBeacon)
            {
                line.loop = true;
                line.positionCount = beaconSegments;
                var center = state.To + ShotDepth.Offset;
                var radius = beaconRadius + Mathf.Sin(Time.time * beaconPulseSpeed) * beaconPulseAmplitude;
                var step = Mathf.PI * 2f / beaconSegments;
                for (var i = 0; i < beaconSegments; i++)
                {
                    var angle = step * i;
                    var offset = GamePlane.Right * Mathf.Cos(angle) + GamePlane.Forward * Mathf.Sin(angle);
                    line.SetPosition(i, center + offset * radius);
                }
                line.widthMultiplier = beaconWidth;
                line.startColor = line.endColor = beaconColor;
                return;
            }

            line.loop = false;
            line.positionCount = 2;
            line.SetPosition(0, state.From + ShotDepth.Offset);
            line.SetPosition(1, state.To + ShotDepth.Offset);
            line.widthMultiplier = Mathf.Lerp(baseWidth, tautWidth, state.Tension);
            line.startColor = line.endColor = Color.Lerp(slackColor, tautColor, state.Tension);
        }
    }
}
