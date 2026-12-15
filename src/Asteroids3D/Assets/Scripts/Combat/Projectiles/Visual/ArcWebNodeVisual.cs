using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(ArcWebNode))]
    public sealed class ArcWebNodeVisual : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Crackling ring drawn around the node's anchor point.")]
        [SerializeField] private LineRenderer ring;
        [Tooltip("Ring radius in metres. Larger makes nodes easier to spot on big hulls; around 0.5 to 0.9 sits on a fighter without hiding it.")]
        [SerializeField, Min(0.05f)] private float radius = 0.65f;

        private static readonly Color Charge = new(0.55f, 0.95f, 1f);
        private const int Points = 18;

        private ArcWebNode node;

        private void Awake()
        {
            node = GetComponent<ArcWebNode>();
            ring.positionCount = Points;
            ring.loop = true;
            ring.useWorldSpace = true;
        }

        private void OnDisable()
        {
            if (ring) ring.enabled = false;
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            if (ring) ring.enabled = visible;
        }

        private void Update()
        {
            var remaining = node.Remaining;
            var flicker = Mathf.PerlinNoise(Time.time * 18f, node.Serial * 0.37f);
            ring.enabled = true;
            ring.widthMultiplier = 0.07f + 0.05f * flicker;
            ring.startColor = ring.endColor = Color.Lerp(Charge, Color.white, flicker) * new Color(1f, 1f, 1f, Mathf.Lerp(0.25f, 1f, remaining));
            var centre = node.Position - GamePlane.Normal * 0.15f;
            for (var i = 0; i < Points; i++)
            {
                var angle = 2f * Mathf.PI * i / Points;
                var jag = 1f + 0.18f * (Mathf.PerlinNoise(i * 1.7f, Time.time * 22f) - 0.5f);
                ring.SetPosition(i, centre + GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * jag)));
            }
        }
    }
}
