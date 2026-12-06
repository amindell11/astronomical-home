using Combat.Projectiles.Visual;
using Combat.Weapons.Arsenal;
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
            line.SetPosition(0, state.From + ShotDepth.Offset);
            line.SetPosition(1, state.To + ShotDepth.Offset);
            line.widthMultiplier = state.IsBeacon ? beaconWidth : Mathf.Lerp(baseWidth, tautWidth, state.Tension);
            line.startColor = line.endColor = state.IsBeacon ? beaconColor : Color.Lerp(slackColor, tautColor, state.Tension);
        }
    }
}
