using System;
using Combat.Projectiles.Visual;
using Ships.Keystones.Kits;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Ships.Keystones.Tells
{
    /// <summary>
    /// Placeholder line tell for Apsis's two prototype kits. Event Horizon draws a shrinking catch
    /// ring and one dash per caught shot; Repulsor draws rings that expand from the hull.
    /// </summary>
    public sealed class FieldRingTell : MonoBehaviour, IPresentationPart
    {
        private const int Segments = 64;
        private const int PulseRings = 3;
        private const int MaxDashes = 16;

        [Tooltip("The Event Horizon kit this tell draws, if this prefab carries that kit.")]
        [SerializeField] private EventHorizon horizon;

        [Tooltip("The Repulsor kit this tell draws, if this prefab carries that kit.")]
        [SerializeField] private Repulsor repulsor;

        [Tooltip("Unlit transparent line material that accepts vertex colour and alpha for the aqua rings.")]
        [SerializeField] private Material ringMaterial;

        [Tooltip("Aqua colour of the catch ring, orbit dashes and expanding push rings.")]
        [SerializeField] private Color aqua = new(0.3f, 0.95f, 0.9f, 0.9f);

        [Tooltip("Width of the main ring in world units. Higher values make the field edge bolder.")]
        [SerializeField, Min(0.01f)] private float width = 0.12f;

        [Tooltip("Length of each caught-shot dash in world units. Higher values make the orbit marks easier to see.")]
        [SerializeField, Min(0.01f)] private float dashLength = 0.45f;

        [Tooltip("Seconds one Repulsor ring takes to travel from the hull to the field radius. Shorter values pulse faster.")]
        [SerializeField, Min(0.01f)] private float pulseSeconds = 0.4f;

        [Tooltip("Local Z offset in world units; negative draws the rings over the hull.")]
        [SerializeField] private float depth = -0.15f;

        private LineRenderer ring;
        private LineRenderer[] pulses;
        private LineRenderer[] dashes;
        private Rigidbody body;
        private Ship ship;
        private bool visible = true;

        private void Awake()
        {
            if (!ringMaterial)
                throw new InvalidOperationException($"{name} needs a ring material.");
            if (!horizon && !repulsor)
                throw new InvalidOperationException($"{name} needs Event Horizon or Repulsor.");
            body = GetComponentInParent<Rigidbody>();
            ship = GetComponentInParent<Ship>();
            ring = WorldLine.Create(transform, "Field ring", ringMaterial, Segments, true);
            pulses = new LineRenderer[PulseRings];
            for (var i = 0; i < PulseRings; i++)
                pulses[i] = WorldLine.Create(transform, "Field pulse", ringMaterial, Segments, true);
            dashes = new LineRenderer[MaxDashes];
            for (var i = 0; i < MaxDashes; i++)
                dashes[i] = WorldLine.Create(transform, "Caught shot", ringMaterial, 2, false);
        }

        public void ApplyPresentation(bool visible)
        {
            this.visible = visible;
            enabled = visible;
            if (!visible) Hide();
        }

        private void OnDisable() => Hide();

        private void LateUpdate()
        {
            if (!visible)
            {
                Hide();
                return;
            }
            if (horizon && horizon.Active) DrawHorizon();
            else if (repulsor && repulsor.Active) DrawRepulsor();
            else Hide();
        }

        private void DrawHorizon()
        {
            HidePulses();
            var centre = Centre();
            var radius = Mathf.Lerp(horizon.OrbitRadius, horizon.CatchRadius, horizon.WindowLeft);
            Paint(ring, aqua, width);
            ring.DrawCircle(centre, radius);
            ring.enabled = true;

            var count = Mathf.Min(horizon.CaughtShots, dashes.Length);
            for (var i = 0; i < dashes.Length; i++)
            {
                if (i >= count)
                {
                    dashes[i].enabled = false;
                    continue;
                }
                var angle = (horizon.OrbitAngle + 360f * i / count) * Mathf.Deg2Rad;
                var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var tangent = new Vector2(-radial.y, radial.x);
                var mid = centre + GamePlane.PlaneDirToWorld(radial * horizon.OrbitRadius);
                var half = GamePlane.PlaneDirToWorld(tangent * (dashLength * 0.5f));
                Paint(dashes[i], Color.white, width * 1.4f);
                dashes[i].SetPosition(0, mid - half);
                dashes[i].SetPosition(1, mid + half);
                dashes[i].enabled = true;
            }
        }

        private void DrawRepulsor()
        {
            HideDashes();
            ring.enabled = false;
            var centre = Centre();
            var hull = ship ? Mathf.Max(0.5f, ship.ShipRadius) : 1f;
            var reach = Mathf.Max(hull + 0.1f, repulsor.Radius);
            for (var i = 0; i < pulses.Length; i++)
            {
                var t = Mathf.Repeat(Time.time / pulseSeconds + i / (float)PulseRings, 1f);
                var radius = Mathf.Lerp(hull, reach, t);
                var fade = aqua;
                fade.a *= 1f - t;
                Paint(pulses[i], fade, width);
                pulses[i].DrawCircle(centre, radius);
                pulses[i].enabled = true;
            }
        }

        private Vector3 Centre()
        {
            var at = body ? body.worldCenterOfMass : transform.position;
            return GamePlane.WorldPointOnPlane(at) + GamePlane.Normal * depth;
        }

        private static void Paint(LineRenderer line, Color color, float lineWidth)
        {
            line.widthMultiplier = lineWidth;
            line.startColor = line.endColor = color;
        }

        private void Hide()
        {
            if (ring) ring.enabled = false;
            HidePulses();
            HideDashes();
        }

        private void HidePulses()
        {
            if (pulses == null) return;
            for (var i = 0; i < pulses.Length; i++)
                if (pulses[i]) pulses[i].enabled = false;
        }

        private void HideDashes()
        {
            if (dashes == null) return;
            for (var i = 0; i < dashes.Length; i++)
                if (dashes[i]) dashes[i].enabled = false;
        }
    }
}
