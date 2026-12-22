using Substrate.Presentation;
using UnityEngine;
using Utils;

namespace Asteroids.Visual
{
    [RequireComponent(typeof(AsteroidController))]
    public sealed class AsteroidVisual : MonoBehaviour, IPresentationPart
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private GameObject explosionPrefab;
        [Tooltip("Surface colour of a fragment thrown by Shrapnel rocks, while it hits harder.")]
        [SerializeField] private Color thrownTint = new(2.4f, 0.9f, 0.25f, 1f);

        private AsteroidController asteroid;
        private AsteroidDamage damage;
        private Renderer cachedRenderer;
        private PooledVFX pooledExplosion;
        private MaterialPropertyBlock thrownBlock;
        private TrailRenderer hotTrail;
        private Material trailMaterial;

        private void Awake()
        {
            asteroid = GetComponent<AsteroidController>();
            damage = GetComponent<AsteroidDamage>();
            cachedRenderer = GetComponent<Renderer>();
            pooledExplosion = explosionPrefab.GetComponent<PooledVFX>();
            thrownBlock = new MaterialPropertyBlock();
            thrownBlock.SetColor(BaseColorId, thrownTint);
            var trail = new GameObject("Shrapnel Trail");
            trail.transform.SetParent(transform, false);
            hotTrail = trail.AddComponent<TrailRenderer>();
            hotTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hotTrail.receiveShadows = false;
            hotTrail.time = 0.28f;
            hotTrail.minVertexDistance = 0.12f;
            hotTrail.startWidth = 0.38f;
            hotTrail.endWidth = 0.04f;
            hotTrail.startColor = new Color(1f, 0.72f, 0.2f, 1f);
            hotTrail.endColor = new Color(1f, 0.25f, 0.02f, 0f);
            Cool();
        }

        private void OnEnable()
        {
            asteroid.OnDestroyed += HandleDestroyed;
            asteroid.OnInitialized += Cool;
            damage.Thrown += Heat;
            cachedRenderer.enabled = true;
        }

        private void OnDisable()
        {
            asteroid.OnDestroyed -= HandleDestroyed;
            asteroid.OnInitialized -= Cool;
            damage.Thrown -= Heat;
            Cool();
        }

        private void Heat()
        {
            cachedRenderer.SetPropertyBlock(thrownBlock);
            if (!trailMaterial)
            {
                trailMaterial = new Material(Shader.Find("Sprites/Default")) { color = new Color(2f, 1.45f, 1f, 1f) };
                hotTrail.sharedMaterial = trailMaterial;
            }
            hotTrail.enabled = true;
            hotTrail.emitting = true;
        }

        private void Cool()
        {
            cachedRenderer.SetPropertyBlock(null);
            hotTrail.emitting = false;
            hotTrail.Clear();
            hotTrail.enabled = false;
        }

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void OnDestroy()
        {
            if (trailMaterial) Destroy(trailMaterial);
        }

        private void HandleDestroyed(Vector3 position)
        {
            cachedRenderer.enabled = false;
            SimplePool<PooledVFX>.Get(pooledExplosion, position, Quaternion.identity);
        }
    }
}
