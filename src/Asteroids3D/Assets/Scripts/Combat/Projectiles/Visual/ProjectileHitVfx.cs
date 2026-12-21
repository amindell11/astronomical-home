using Damage;
using Substrate.Presentation;
using UnityEngine;
using Utils;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(ProjectileBase))]
    public class ProjectileHitVfx : MonoBehaviour, IPresentationPart
    {
        [SerializeField] private GameObject hitEffect;
        [SerializeField] private bool alignWithProjectile;

        private ProjectileBase projectile;
        private PooledVFX pooledHitEffect;

        private void Awake()
        {
            projectile = GetComponent<ProjectileBase>();
            pooledHitEffect = hitEffect.GetComponent<PooledVFX>();
        }

        private void OnEnable() => projectile.Hit += HandleHit;

        private void OnDisable() => projectile.Hit -= HandleHit;

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void HandleHit(Vector3 position, IDamageable _) =>
            PooledVFX.Play(pooledHitEffect, position, alignWithProjectile ? transform.rotation : Quaternion.identity);
    }
}
