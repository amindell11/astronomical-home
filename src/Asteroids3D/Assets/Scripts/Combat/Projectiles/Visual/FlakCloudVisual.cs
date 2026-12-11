using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(FlakCloud), typeof(LineRenderer))]
    public sealed class FlakCloudVisual : MonoBehaviour, IPresentationPart
    {
        private FlakCloud cloud;
        private LineRenderer ring;

        private void Awake()
        {
            cloud = GetComponent<FlakCloud>();
            ring = GetComponent<LineRenderer>();
            ring.positionCount = 32;
            ring.loop = true;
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
            var remaining = cloud.Remaining;
            var pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 24f);
            var radius = cloud.EffectiveRadius * Mathf.Lerp(0.7f, 1f, 1f - remaining) * pulse;
            var heavy = Mathf.Clamp01(cloud.RadiusScale - 1f);
            ring.enabled = true;
            ring.widthMultiplier = 0.11f * Mathf.Lerp(1f, 1.8f, heavy) * Mathf.Lerp(0.3f, 1f, remaining);
            ring.startColor = ring.endColor = Color.Lerp(new Color(1f, 0.42f, 0.08f), new Color(1f, 0.82f, 0.4f), heavy)
                                              * new Color(1f, 1f, 1f, remaining);
            for (var i = 0; i < ring.positionCount; i++)
            {
                var angle = 2f * Mathf.PI * i / ring.positionCount;
                ring.SetPosition(i, transform.position - GamePlane.Normal * 0.08f +
                    GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius));
            }
        }
    }
}
