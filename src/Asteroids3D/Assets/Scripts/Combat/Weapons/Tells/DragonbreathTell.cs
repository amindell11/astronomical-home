using System.Collections.Generic;
using Combat.Weapons.Arsenal;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Weapons.Tells
{
    [RequireComponent(typeof(Scatterguns))]
    public sealed class DragonbreathTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Outer ember boundary tracing the cone's edges and far arc, so the damaging area reads exactly.")]
        [SerializeField] private LineRenderer boundary;
        [Tooltip("Template for one flame tongue; cloned into the blazing orange fan and the white-hot core.")]
        [SerializeField] private LineRenderer tongueTemplate;
        [Tooltip("Orange tongues fanned across the cone. More fills the cone denser.")]
        [SerializeField, Range(1, 16)] private int fanTongues = 7;
        [Tooltip("White-yellow tongues in the cone's centre. More makes a hotter, brighter core.")]
        [SerializeField, Range(0, 8)] private int coreTongues = 3;
        [Tooltip("Points along each tongue. More gives smoother billowing; around 6 to 10 is plenty.")]
        [SerializeField, Range(3, 16)] private int tonguePoints = 7;
        [Tooltip("Sideways billow of each tongue in metres at full reach. Larger makes a wilder, more fluid flame.")]
        [SerializeField, Min(0f)] private float billow = 0.6f;

        private const int ArcPoints = 14;
        private static readonly Color Ember = new(1f, 0.28f, 0.05f);
        private static readonly Color Blaze = new(1f, 0.55f, 0.1f);
        private static readonly Color WhiteHot = new(1f, 0.95f, 0.7f);

        private Scatterguns gun;
        private readonly List<LineRenderer> tongues = new();

        private void Awake()
        {
            gun = GetComponent<Scatterguns>();
            boundary.positionCount = ArcPoints + 2;
            boundary.loop = true;
            boundary.useWorldSpace = true;
            tongueTemplate.positionCount = tonguePoints;
            tongueTemplate.useWorldSpace = true;
            tongueTemplate.widthCurve = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.55f, 1f), new Keyframe(1f, 0.1f));
            tongues.Add(tongueTemplate);
            for (var i = 1; i < fanTongues + coreTongues; i++)
                tongues.Add(Instantiate(tongueTemplate, tongueTemplate.transform.parent));
        }

        private void OnDisable() => Show(false);

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            Show(visible && gun && gun.DragonbreathActive);
        }

        private void Show(bool visible)
        {
            if (boundary) boundary.enabled = visible;
            if (tongues.Count == 0 && tongueTemplate) tongueTemplate.enabled = visible;
            foreach (var tongue in tongues)
                if (tongue) tongue.enabled = visible;
        }

        private void Update()
        {
            Show(gun.DragonbreathActive);
            if (!gun.DragonbreathActive) return;

            var origin = gun.FireOrigin - GamePlane.Normal * 0.12f;
            var forward = gun.FireDirection;
            var range = gun.DragonbreathRange;
            var half = gun.DragonbreathHalfAngle;
            var heat = gun.DragonbreathIntensity;
            var t = Time.time;

            DrawBoundary(origin, forward, range, half, heat, t);
            for (var i = 0; i < fanTongues; i++)
            {
                var spread = fanTongues == 1 ? 0f : Mathf.Lerp(-half, half, i / (float)(fanTongues - 1)) * 0.85f;
                var reach = range * Mathf.Lerp(0.72f, 1f, Mathf.PerlinNoise(t * 9f, i * 1.3f));
                DrawTongue(tongues[i], origin, forward, spread, reach, 0.55f, Color.Lerp(Ember, Blaze, Mathf.PerlinNoise(t * 6f, i)), heat, t, i);
            }
            for (var i = 0; i < coreTongues; i++)
            {
                var spread = coreTongues == 1 ? 0f : Mathf.Lerp(-half, half, i / (float)(coreTongues - 1)) * 0.3f;
                var reach = range * Mathf.Lerp(0.4f, 0.6f, Mathf.PerlinNoise(t * 13f, 20f + i));
                DrawTongue(tongues[fanTongues + i], origin, forward, spread, reach, 0.3f, WhiteHot, heat, t, 20 + i);
            }
        }

        private void DrawBoundary(Vector3 origin, Vector3 forward, float range, float half, float heat, float t)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(t * 20f);
            boundary.widthMultiplier = 0.06f + 0.04f * pulse;
            boundary.startColor = boundary.endColor = Ember * new Color(1f, 1f, 1f, heat * Mathf.Lerp(0.45f, 0.8f, pulse));
            boundary.SetPosition(0, origin);
            for (var k = 0; k <= ArcPoints; k++)
            {
                var angle = Mathf.Lerp(-half, half, k / (float)ArcPoints);
                boundary.SetPosition(k + 1, origin + Quaternion.AngleAxis(angle, GamePlane.Normal) * forward * range);
            }
        }

        private void DrawTongue(LineRenderer tongue, Vector3 origin, Vector3 forward, float angle, float reach,
            float width, Color color, float heat, float t, int seed)
        {
            var direction = Quaternion.AngleAxis(angle, GamePlane.Normal) * forward;
            var side = Vector3.Cross(direction, GamePlane.Normal);
            tongue.widthMultiplier = width * Mathf.Lerp(0.8f, 1.25f, Mathf.PerlinNoise(t * 11f, seed * 0.7f));
            tongue.startColor = color * new Color(1f, 1f, 1f, heat);
            tongue.endColor = color * new Color(1f, 1f, 1f, 0.15f * heat);
            for (var k = 0; k < tonguePoints; k++)
            {
                var along = k / (float)(tonguePoints - 1);
                var sway = (Mathf.PerlinNoise(t * 7f - along * 3f, seed * 1.7f) - 0.5f) * 2f * billow * along;
                tongue.SetPosition(k, origin + direction * (reach * along) + side * sway);
            }
        }
    }
}
