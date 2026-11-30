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
            public Mesh surface;
            public Mesh drawing;
            public Material paint;
        }

        [SerializeField] private Appearance[] shapes;
        [SerializeField] private MeshFilter drawing;
        [SerializeField] private MeshFilter contour;
        private AsteroidController asteroid;
        private MeshFilter surface;
        private MeshRenderer paint;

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

        public int ShapeCount => shapes.Length;

        /// <summary>
        /// A bare copy of shape <paramref name="index"/> under <paramref name="parent"/>: the painted surface with its
        /// crease drawing and contour, no rock behaviour. Reads only serialized fields, so it may be called on the
        /// prefab asset. Returns the surface's filter, on the copy's root.
        /// </summary>
        public MeshFilter BuildBareCopy(int index, Transform parent)
        {
            var shape = shapes[index];
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var surface = root.AddComponent<MeshFilter>();
            surface.sharedMesh = shape.surface;
            root.AddComponent<MeshRenderer>().sharedMaterial = shape.paint;
            Instantiate(drawing, root.transform, false).sharedMesh = shape.drawing;
            Instantiate(contour, root.transform, false).sharedMesh = shape.surface;
            return surface;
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
            contour.sharedMesh = shape.surface;
            drawing.gameObject.SetActive(true);
            contour.gameObject.SetActive(true);
        }
    }
}
