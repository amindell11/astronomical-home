using Asteroids.Spawning;
using UnityEngine;
using Substrate;

namespace Asteroids.Fields
{
    /// <summary>
    /// Base for hand-placed asteroid field elements: owns the settings asset
    /// and the sibling <see cref="Asteroids.Spawning.AsteroidSpawner"/>. The
    /// deterministic streaming brain lives in <see cref="UpdatingAsteroidField"/>.
    /// </summary>
    public class AsteroidField : MonoBehaviour
    {
        [SerializeField] protected internal AsteroidFieldSettings settings;

        protected AsteroidSpawner AsteroidSpawner { get; private set; }

        private bool presentationEnabled = true;
        private AsteroidSpawnSettings rocks;

        protected virtual void Awake()
        {
            gameObject.tag = TagNames.AsteroidField;
            AsteroidSpawner = GetComponent<AsteroidSpawner>();
            if (!AsteroidSpawner) AsteroidSpawner = gameObject.AddComponent<AsteroidSpawner>();
            AsteroidSpawner.SetPresentation(presentationEnabled);
            if (rocks) AsteroidSpawner.UseSettings(rocks);
            CacheSettings();
        }

        protected virtual void CacheSettings()
        {
        }

        /// <summary>Pre-Awake-safe stash (sector Produce runs before this field's Awake); forwarded to the spawner on wiring.</summary>
        public void SetPresentation(bool enabled)
        {
            presentationEnabled = enabled;
            if (AsteroidSpawner) AsteroidSpawner.SetPresentation(enabled);
        }

        /// <summary>Pre-Awake-safe stash; forwarded to the spawner on wiring.</summary>
        public void SetRocks(AsteroidSpawnSettings rocks)
        {
            this.rocks = rocks ? rocks : throw new System.ArgumentNullException(nameof(rocks));
            if (AsteroidSpawner) AsteroidSpawner.UseSettings(rocks);
        }

        public virtual void DespawnAll()
        {
            if (AsteroidSpawner) AsteroidSpawner.DespawnAll();
        }
    }
}
