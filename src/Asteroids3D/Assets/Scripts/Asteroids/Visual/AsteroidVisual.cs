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
        private Shader trailShader;

        private void Awake()
        {
            asteroid = GetComponent<AsteroidController>();
            damage = GetComponent<AsteroidDamage>();
            cachedRenderer = GetComponent<Renderer>();
            pooledExplosion = explosionPrefab ? explosionPrefab.GetComponent<PooledVFX>() : null;
            thrownBlock = new MaterialPropertyBlock();
            thrownBlock.SetColor(BaseColorId, thrownTint);
            hotTrail = GetComponentInChildren<TrailRenderer>(true);
            if (!hotTrail)
            {
                var trail = new GameObject("Shrapnel Trail");
                trail.transform.SetParent(transform, false);
                hotTrail = trail.AddComponent<TrailRenderer>();
            }
            hotTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hotTrail.receiveShadows = false;
            trailShader = Shader.Find("Sprites/Default");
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
            if (!asteroid) return;
            asteroid.OnDestroyed += HandleDestroyed;
            asteroid.OnInitialized += Cool;
            damage.Thrown += Heat;
            if (cachedRenderer) cachedRenderer.enabled = true;
        }

        private void OnDisable()
        {
            if (!asteroid) return;
            asteroid.OnDestroyed -= HandleDestroyed;
            asteroid.OnInitialized -= Cool;
            damage.Thrown -= Heat;
            Cool();
        }

        private void Heat()
        {
            if (cachedRenderer) cachedRenderer.SetPropertyBlock(thrownBlock);
            if (!trailMaterial)
            {
                trailMaterial = new Material(trailShader) { color = new Color(2f, 1.45f, 1f, 1f) };
                hotTrail.sharedMaterial = trailMaterial;
            }
            hotTrail.enabled = true;
            hotTrail.emitting = true;
        }

        private void Cool()
        {
            if (cachedRenderer) cachedRenderer.SetPropertyBlock(null);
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
            if (cachedRenderer) cachedRenderer.enabled = false;
            if (!explosionPrefab) return;
            if (pooledExplosion)
            {
                SimplePool<PooledVFX>.Get(pooledExplosion, position, Quaternion.identity);
                return;
            }

            Instantiate(explosionPrefab, position, Quaternion.identity);
        }
    }
}
