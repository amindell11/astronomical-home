using Asteroids;
using Combat.Projectiles.Visual;
using Combat.Tethers;
using Combat.Weapons.Arsenal;
using Damage;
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

        [Header("Throw cue")]
        [Tooltip("Color of the ring and arrow on a body the next press will throw. A trawled ship and a reeled boulder both use it. A dimmer color fades the cue; a brighter one reads farther from the cable.")]
        [SerializeField] private Color throwColor = new Color(1f, 0.78f, 0.25f, 0.9f);

        [Tooltip("Color of the ring on a loose asteroid Boulder Sling can still hook. It shows before the shot, while that rock is the throw the cursor would make. A dimmer color fades the hint; a brighter one separates it from the cable.")]
        [SerializeField] private Color boulderPreviewColor = new Color(1f, 0.78f, 0.25f, 0.68f);

        [Tooltip("Width in world units of the throw ring and the boulder preview ring. Range 0.01-0.5; higher values draw a thicker ring. The arrow uses its own width.")]
        [SerializeField, Min(0.01f)] private float throwRingWidth = 0.1f;

        [Tooltip("Extra radius in world units added outside the target's own radius for the throw ring and the boulder preview ring. Range 0-3; higher values sit the ring farther off the hull. Zero hugs the target's radius.")]
        [SerializeField, Min(0f)] private float throwRingPadding = 0.45f;

        [Tooltip("Width in world units of the arrow that shows which way the next press throws. Range 0.01-0.6; higher values draw a thicker arrow. The ring uses its own width.")]
        [SerializeField, Min(0.01f)] private float throwArrowWidth = 0.14f;

        [Tooltip("Shortest throw arrow in world units. Range 0.5-20; higher values keep a readable arrow when the cursor sits on the target. The arrow never draws shorter than this.")]
        [SerializeField, Min(0.5f)] private float throwArrowMinLength = 3.5f;

        [Tooltip("Longest throw arrow in world units. Range 0.5-40; higher values let the arrow reach farther toward a distant cursor. A cursor past this length stops growing the arrow.")]
        [SerializeField, Min(0.5f)] private float throwArrowMaxLength = 9f;

        [Tooltip("Size in world units of the throw arrow's head. Range 0.1-4; higher values draw larger barbs. The shaft length is separate.")]
        [SerializeField, Min(0.1f)] private float throwArrowHeadSize = 0.85f;

        [Tooltip("Radius in world units around the cursor that picks a loose asteroid for the Boulder Sling preview. Range 0.1-8; higher values highlight a rock the cursor is only near. A rock outside this radius is found only when the shot line hits it.")]
        [SerializeField, Min(0.1f)] private float boulderHoverRadius = 2.2f;

        [Header("Cable Scythe")]
        [Tooltip("Core cable width in world units while Cable Scythe burns. Range 0.1-0.8; higher values draw a heavier blade core over the taut cable.")]
        [SerializeField, Min(0.01f)] private float scytheCoreWidth = 0.34f;

        [Tooltip("Core cable colour while Cable Scythe burns; a hot near-white reads as the cutting edge.")]
        [SerializeField] private Color scytheCoreColor = new Color(0.85f, 1f, 1f, 1f);

        [Tooltip("Width in world units of the crackling plasma sheath around a scythe cable. Range 0.3-2; higher values draw a fatter glow, best kept near twice the sheath's cutting half-width.")]
        [SerializeField, Min(0.05f)] private float scytheSheathWidth = 0.9f;

        [Tooltip("Sheath colour at the shooter's end of the scythe cable.")]
        [SerializeField] private Color scytheSheathStartColor = new Color(0.35f, 0.95f, 1f, 0.75f);

        [Tooltip("Sheath colour at the hooked end of the scythe cable.")]
        [SerializeField] private Color scytheSheathEndColor = new Color(1f, 0.82f, 0.45f, 0.75f);

        [Tooltip("Points along the sheath, ends included. Range 6-24; higher values crackle in finer kinks.")]
        [SerializeField, Min(3)] private int scytheSegments = 11;

        [Tooltip("Largest sideways jitter in world units of a sheath point off the cable. Range 0-0.6; higher values crackle wilder. Zero draws a straight glow.")]
        [SerializeField, Min(0f)] private float scytheJitter = 0.22f;

        [Tooltip("Times per second the sheath picks a new crackle shape. Range 5-60; higher values flicker faster.")]
        [SerializeField, Min(1f)] private float scytheCrackleRate = 24f;

        private Harpoons weapon;
        private LineRenderer line;
        private LineRenderer ringLine;
        private LineRenderer arrowLine;
        private LineRenderer sheathLine;
        private int asteroidMask;
        private int shotMask;
        private readonly Collider[] overlapBuffer = new Collider[16];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

        internal bool ThrowRingVisible => ringLine && ringLine.enabled;
        internal bool ThrowArrowVisible => arrowLine && arrowLine.enabled;
        internal bool ScytheSheathVisible => sheathLine && sheathLine.enabled;

        private void Awake()
        {
            weapon = GetComponent<Harpoons>();
            line = GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.enabled = false;
            asteroidMask = LayerIds.Mask(LayerIds.Asteroid);
            shotMask = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid);
            ringLine = CreateCueLine("ThrowRing");
            arrowLine = CreateCueLine("ThrowArrow");
            sheathLine = CreateCueLine("ScytheSheath");
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            // Presentation can be applied before Awake.
            if (line) line.enabled = false;
            if (ringLine) ringLine.enabled = false;
            if (arrowLine) arrowLine.enabled = false;
            if (sheathLine) sheathLine.enabled = false;
        }

        private void OnDisable()
        {
            if (ringLine) ringLine.enabled = false;
            if (arrowLine) arrowLine.enabled = false;
            if (sheathLine) sheathLine.enabled = false;
        }

        private void LateUpdate()
        {
            DrawCable(weapon.GetVisualState());
            DrawThrowCue();
        }

        private void DrawCable(TetherVisualState state)
        {
            if (!state.Active)
            {
                line.enabled = false;
                sheathLine.enabled = false;
                return;
            }

            line.enabled = true;
            if (state.IsBeacon)
            {
                var radius = beaconRadius + Mathf.Sin(Time.time * beaconPulseSpeed) * beaconPulseAmplitude;
                DrawRing(line, state.To, radius, beaconWidth, beaconColor);
                sheathLine.enabled = false;
                return;
            }

            line.loop = false;
            line.positionCount = 2;
            line.SetPosition(0, state.From + ShotDepth.Offset);
            line.SetPosition(1, state.To + ShotDepth.Offset);
            line.widthMultiplier = Mathf.Lerp(baseWidth, tautWidth, state.Tension);
            line.startColor = line.endColor = Color.Lerp(slackColor, tautColor, state.Tension);
            if (weapon.ScytheActive)
            {
                line.widthMultiplier = scytheCoreWidth;
                line.startColor = line.endColor = scytheCoreColor;
                DrawSheath(state.From, state.To);
            }
            else
                sheathLine.enabled = false;
        }

        private void DrawSheath(Vector3 from, Vector3 to)
        {
            var planar = GamePlane.WorldDirToPlane(to - from);
            var perp = planar.sqrMagnitude > 1e-6f
                ? GamePlane.PlaneDirToWorld(new Vector2(-planar.y, planar.x).normalized)
                : GamePlane.Right;
            var seed = Mathf.Floor(Time.time * scytheCrackleRate);
            var depth = ShotDepth.Offset;
            var last = scytheSegments - 1;
            sheathLine.enabled = true;
            sheathLine.loop = false;
            sheathLine.positionCount = scytheSegments;
            sheathLine.widthMultiplier = scytheSheathWidth;
            sheathLine.startColor = scytheSheathStartColor;
            sheathLine.endColor = scytheSheathEndColor;
            for (var i = 0; i <= last; i++)
            {
                var t = i / (float)last;
                var jitter = i == 0 || i == last ? 0f : (Hash(seed, i) * 2f - 1f) * scytheJitter;
                sheathLine.SetPosition(i, Vector3.Lerp(from, to, t) + perp * jitter + depth);
            }
        }

        private static float Hash(float seed, int i)
        {
            var x = Mathf.Sin(seed * 12.9898f + i * 78.233f) * 43758.547f;
            return x - Mathf.Floor(x);
        }

        private void DrawThrowCue()
        {
            if (weapon.TryGetThrowCue(out var targetCenter, out var targetRadius, out var anchorCenter, out var aimPoint))
            {
                var ringRadius = targetRadius + throwRingPadding
                    + Mathf.Sin(Time.time * beaconPulseSpeed) * beaconPulseAmplitude * 0.5f;
                DrawRing(ringLine, targetCenter, ringRadius, throwRingWidth, throwColor);
                var dir = TetherLaw.WebThrowDirection(targetCenter, anchorCenter, aimPoint);
                if (dir.sqrMagnitude > 1e-6f)
                    DrawArrow(targetCenter, aimPoint, dir, ringRadius);
                else
                    arrowLine.enabled = false;
                return;
            }

            if (weapon.TryGetBoulderPreview(out var aimOrigin, out var previewAim, out var reach, out var shooterBody))
            {
                arrowLine.enabled = false;
                if (TryFindPreviewAsteroid(aimOrigin, previewAim, reach, shooterBody, out var center, out var radius))
                {
                    var ringRadius = radius + throwRingPadding
                        + Mathf.Sin(Time.time * beaconPulseSpeed) * beaconPulseAmplitude * 0.5f;
                    DrawRing(ringLine, center, ringRadius, throwRingWidth, boulderPreviewColor);
                }
                else
                    ringLine.enabled = false;
                return;
            }

            ringLine.enabled = false;
            arrowLine.enabled = false;
        }

        private void DrawArrow(Vector3 targetCenter, Vector3 aimPoint, Vector3 dir, float ringRadius)
        {
            var dist = GamePlane.WorldDirToPlane(aimPoint - targetCenter).magnitude;
            var len = dist > 0.15f
                ? Mathf.Clamp(dist - ringRadius, throwArrowMinLength, throwArrowMaxLength)
                : throwArrowMinLength;
            var start = targetCenter + dir * ringRadius;
            var tip = start + dir * len;
            var planar = GamePlane.WorldDirToPlane(dir);
            var perp = GamePlane.PlaneDirToWorld(new Vector2(-planar.y, planar.x));
            var leftBarb = tip + (-dir * 0.82f + perp * 0.57f) * throwArrowHeadSize;
            var rightBarb = tip + (-dir * 0.82f - perp * 0.57f) * throwArrowHeadSize;
            var depth = ShotDepth.Offset;
            arrowLine.enabled = true;
            arrowLine.loop = false;
            arrowLine.positionCount = 5;
            arrowLine.widthMultiplier = throwArrowWidth;
            arrowLine.startColor = arrowLine.endColor = throwColor;
            arrowLine.SetPosition(0, start + depth);
            arrowLine.SetPosition(1, tip + depth);
            arrowLine.SetPosition(2, leftBarb + depth);
            arrowLine.SetPosition(3, tip + depth);
            arrowLine.SetPosition(4, rightBarb + depth);
        }

        private void DrawRing(LineRenderer renderer, Vector3 center, float radius, float width, Color color)
        {
            renderer.enabled = true;
            renderer.loop = true;
            renderer.positionCount = beaconSegments;
            renderer.widthMultiplier = width;
            renderer.startColor = renderer.endColor = color;
            var depthCenter = center + ShotDepth.Offset;
            var step = Mathf.PI * 2f / beaconSegments;
            for (var i = 0; i < beaconSegments; i++)
            {
                var angle = step * i;
                var offset = GamePlane.Right * Mathf.Cos(angle) + GamePlane.Forward * Mathf.Sin(angle);
                renderer.SetPosition(i, depthCenter + offset * radius);
            }
        }

        private bool TryFindPreviewAsteroid(Vector3 aimOrigin, Vector3 aimPoint, float reach, Rigidbody shooterBody,
            out Vector3 center, out float radius)
        {
            if (TryCastAsteroid(aimOrigin, aimPoint, reach, shooterBody, out var blocked, out center, out radius))
                return true;
            if (blocked) return false;
            return TryHoverAsteroid(aimOrigin, aimPoint, reach, out center, out radius);
        }

        private bool TryHoverAsteroid(Vector3 aimOrigin, Vector3 aimPoint, float reach, out Vector3 center,
            out float radius)
        {
            center = default;
            radius = 0f;
            var count = Physics.OverlapSphereNonAlloc(aimPoint, boulderHoverRadius, overlapBuffer, asteroidMask);
            var bestScore = float.PositiveInfinity;
            var found = false;
            for (var i = 0; i < count; i++)
            {
                if (!TryLooseAsteroid(overlapBuffer[i], out var asteroid, out var body)) continue;
                var massCenter = GamePlane.WorldPointOnPlane(body.worldCenterOfMass);
                if (Vector3.Distance(aimOrigin, massCenter) > reach + asteroid.Radius) continue;
                var score = (massCenter - aimPoint).sqrMagnitude;
                if (score >= bestScore) continue;
                bestScore = score;
                center = massCenter;
                radius = asteroid.Radius;
                found = true;
            }

            return found;
        }

        private bool TryCastAsteroid(Vector3 aimOrigin, Vector3 aimPoint, float reach, Rigidbody shooterBody,
            out bool blocked, out Vector3 center, out float radius)
        {
            blocked = false;
            center = default;
            radius = 0f;
            var planar = GamePlane.WorldDirToPlane(aimPoint - aimOrigin);
            if (planar.sqrMagnitude <= 1e-4f) return false;
            var aimDir = GamePlane.PlaneDirToWorld(planar.normalized);
            var count = Physics.SphereCastNonAlloc(aimOrigin, 0.45f, aimDir, hitBuffer, reach, shotMask);
            var closest = float.PositiveInfinity;
            var closestIndex = -1;
            for (var i = 0; i < count; i++)
            {
                if (hitBuffer[i].rigidbody == shooterBody) continue;
                if (hitBuffer[i].distance >= closest) continue;
                closest = hitBuffer[i].distance;
                closestIndex = i;
            }

            if (closestIndex < 0) return false;
            blocked = true;
            if (!TryLooseAsteroid(hitBuffer[closestIndex].collider, out var asteroid, out var body)) return false;
            center = GamePlane.WorldPointOnPlane(body.worldCenterOfMass);
            radius = asteroid.Radius;
            return true;
        }

        private static bool TryLooseAsteroid(Collider collider, out AsteroidDamage asteroid, out Rigidbody body)
        {
            asteroid = null;
            body = null;
            if (!collider) return false;
            body = collider.attachedRigidbody;
            if (!body || body.isKinematic) return false;
            if (!DamageableColliders.TryGet(collider, out var owner)) return false;
            asteroid = owner as AsteroidDamage;
            return asteroid;
        }

        private LineRenderer CreateCueLine(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<LineRenderer>();
            renderer.sharedMaterial = line.sharedMaterial;
            renderer.useWorldSpace = true;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }
    }
}
