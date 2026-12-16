using System;
using UnityEngine;

namespace Asteroids.Visual
{
    [RequireComponent(typeof(AsteroidController), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DrawnAsteroidAppearance : MonoBehaviour
    {
        [Serializable]
        private struct Appearance
        {
            [Tooltip("The body mesh the rock shows for this shape, painted with the material below.")]
            public Mesh surface;

            [Tooltip("The ink crease lines drawn over the body for this shape.")]
            public Mesh drawing;

            [Tooltip("The body material this shape wears.")]
            public Material paint;

            [Tooltip("Optional mesh the outer outline is drawn from, e.g. a smoothed-normal copy of the surface so the " +
                     "outline stays unbroken along hard edges. Unset → the outline is drawn from the surface mesh.")]
            public Mesh contour;
        }

        [Tooltip("One appearance per mesh in the spawn settings, in the same order; a rock wears the entry at its mesh index.")]
        [SerializeField] private Appearance[] shapes;

        [Tooltip("Child filter the current shape's crease lines are drawn on; hidden while the rock is destroyed.")]
        [SerializeField] private MeshFilter drawing;

        [Tooltip("Child filter the current shape's outer outline is drawn on; hidden while the rock is destroyed.")]
        [SerializeField] private MeshFilter contour;
        private AsteroidController asteroid;
        private MeshFilter surface;
        private MeshRenderer paint;


#if UNITY_EDITOR
        internal void ApplyToPreview(int meshIndex, MeshFilter targetSurface, MeshRenderer targetPaint)
        {
            var shape = shapes[meshIndex];
            targetSurface.sharedMesh = shape.surface;
            targetPaint.sharedMaterial = shape.paint;
            AddPreviewLayer(targetSurface.transform, drawing, shape.drawing);
            AddPreviewLayer(targetSurface.transform, contour, shape.contour ? shape.contour : shape.surface);
        }

        private static void AddPreviewLayer(Transform parent, MeshFilter source, Mesh mesh)
        {
            var target = new GameObject(source.name) { layer = parent.gameObject.layer };
            target.transform.SetParent(parent, false);
            target.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            target.transform.localScale = source.transform.localScale;
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.AddComponent<MeshRenderer>();
            var template = source.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = template.sharedMaterials;
            renderer.shadowCastingMode = template.shadowCastingMode;
            renderer.receiveShadows = template.receiveShadows;
            renderer.renderingLayerMask = template.renderingLayerMask;
        }
#endif

        private void Awake()
        {
            asteroid = GetComponent<AsteroidController>();
            surface = GetComponent<MeshFilter>();
            paint = GetComponent<MeshRenderer>();
            if (!drawing || !contour || shapes == null || shapes.Length == 0)
                throw new InvalidOperationException("Drawn asteroid requires drawing, contour, and shape appearances.");
            foreach (var shape in shapes)
                if (!shape.surface || !shape.drawing || !shape.paint)
                    throw new InvalidOperationException("Every drawn asteroid shape requires surface, drawing, and paint assets.");
        }

        private void OnEnable()
        {
            asteroid.OnInitialized += Apply;
            asteroid.OnDestroyed += Hide;
        }

        private void OnDisable()
        {
            asteroid.OnInitialized -= Apply;
            asteroid.OnDestroyed -= Hide;
        }

        private void Hide(Vector3 position)
        {
            drawing.gameObject.SetActive(false);
            contour.gameObject.SetActive(false);
        }

        private void Apply()
        {
            var shape = shapes[asteroid.MeshIndex];
            surface.sharedMesh = shape.surface;
            paint.sharedMaterial = shape.paint;
            drawing.sharedMesh = shape.drawing;
            contour.sharedMesh = shape.contour ? shape.contour : shape.surface;
            drawing.gameObject.SetActive(true);
            contour.gameObject.SetActive(true);
        }
    }
}
