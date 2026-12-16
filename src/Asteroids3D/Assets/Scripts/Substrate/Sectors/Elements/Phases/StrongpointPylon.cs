using System;
using Damage;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Elements.Stations.Visual;
using UnityEngine;
using UnityEngine.UI;

namespace Substrate.Sectors.Elements.Phases
{
    [RequireComponent(typeof(SphereCollider))]
    internal sealed class StrongpointPylon : MonoBehaviour, IDamageable
    {
        private const float MaxHealth = 240f;
        private const float Radius = 4.5f;
        private const float BarWidth = 8f;
        private int team;
        private RectTransform healthFill;

        internal float Health { get; private set; } = MaxHealth;
        internal bool IsDestroyed => Health <= 0f;
        internal event Action<DamageInfo> Damaged;
        internal event Action Destroyed;

        private void Awake()
        {
            var sphere = GetComponent<SphereCollider>();
            sphere.radius = Radius;
            DamageableColliders.Register(this, new Collider[] { sphere });
        }

        internal static StrongpointPylon Spawn(Transform parent, Vector2 center, int team,
            bool presentationEnabled, StationDress dress)
        {
            var root = new GameObject("Shield pylon") { layer = LayerIds.Ship };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(center), Quaternion.identity);
            var pylon = root.AddComponent<StrongpointPylon>();
            pylon.team = team;
            if (presentationEnabled) pylon.Dress(dress);
            return pylon;
        }

        public float TakeDamage(in DamageInfo hit)
        {
            if (IsDestroyed || hit.Amount <= 0f || (hit.Attacker && hit.Attacker.teamNumber == team)) return 0f;

            Health -= hit.Amount;
            if (healthFill)
            {
                healthFill.parent.gameObject.SetActive(true);
                healthFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    BarWidth * Mathf.Clamp01(Health / MaxHealth));
            }
            Damaged?.Invoke(hit);
            if (!IsDestroyed) return 0f;

            DamageableColliders.Unregister(this);
            gameObject.SetActive(false);
            Destroyed?.Invoke();
            return -Health;
        }

        private void Dress(StationDress dress)
        {
            var model = dress.ModelFor(StationKind.Armory);
            if (model)
            {
                var copy = Instantiate(model, transform, false);
                copy.Wear(dress.PaletteAt(transform.position));
            }

            var canvas = new GameObject("Pylon health", typeof(RectTransform)).AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvas.transform;
            rect.SetParent(transform, false);
            rect.localPosition = new Vector3(0f, 6f, -1f);
            rect.sizeDelta = new Vector2(BarWidth, .65f);
            var track = BarImage("Track", rect, new Color(.12f, .05f, .04f, .9f));
            track.anchorMin = Vector2.zero;
            track.anchorMax = Vector2.one;
            track.sizeDelta = Vector2.zero;
            healthFill = BarImage("Hull", rect, new Color(1f, .46f, .31f));
            healthFill.anchorMin = healthFill.anchorMax = new Vector2(0f, .5f);
            healthFill.pivot = new Vector2(0f, .5f);
            healthFill.anchoredPosition = Vector2.zero;
            healthFill.sizeDelta = new Vector2(BarWidth, .45f);
            canvas.gameObject.SetActive(false);
        }

        private static RectTransform BarImage(string name, RectTransform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        internal void Remove()
        {
            DamageableColliders.Unregister(this);
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);
    }
}
