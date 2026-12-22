using UnityEngine;

namespace Utils
{
    [RequireComponent(typeof(ParticleSystem))]
    public class PooledVFX : MonoBehaviour
    {
        private ParticleSystem[] systems;
        private float maxDuration;

        /// <summary>Takes an instance from the pool at <paramref name="scale"/>; pooled instances keep their last scale, so every caller sets one.</summary>
        public static PooledVFX Play(PooledVFX prefab, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            var vfx = SimplePool<PooledVFX>.Get(prefab, position, rotation);
            vfx.transform.localScale = Vector3.one * scale;
            return vfx;
        }

        private void Awake()
        {
            systems = GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in systems)
                maxDuration = Mathf.Max(maxDuration, ps.main.duration + ps.main.startLifetime.constantMax);
        }

        private void OnEnable()
        {
            foreach (var ps in systems) ps.Play(true);
            Invoke(nameof(ReturnToPool), maxDuration);
        }

        private void OnDisable() => CancelInvoke(nameof(ReturnToPool));

        private void ReturnToPool() => SimplePool<PooledVFX>.Release(this);
    }
}
