using UnityEngine;
using UnityEngine.UI;

namespace UI.Objectives
{
    /// <summary>
    /// A dark disc behind a nav icon and its ring so they read over bright scenery.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NavBacking : MaskableGraphic
    {
        private const int Segments = 48;

        public static NavBacking Create(Transform parent, string name)
        {
            var backing = new GameObject(name, typeof(RectTransform)).AddComponent<NavBacking>();
            backing.gameObject.layer = parent.gameObject.layer;
            backing.transform.SetParent(parent, false);
            backing.raycastTarget = false;
            backing.enabled = false;
            return backing;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var radius = rectTransform.rect.width * .5f;
            mesh.AddVert(Vector2.zero, color, Vector2.zero);
            var step = 360f / Segments;
            for (var i = 0; i < Segments; i++)
            {
                var angle = (90f - i * step) * Mathf.Deg2Rad;
                mesh.AddVert(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }

            for (var i = 0; i < Segments; i++)
                mesh.AddTriangle(0, i + 1, (i + 1) % Segments + 1);
        }
    }
}
