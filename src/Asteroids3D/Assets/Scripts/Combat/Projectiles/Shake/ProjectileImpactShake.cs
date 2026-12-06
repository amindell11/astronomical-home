using Cameras.Shake;
using Damage;
using Ships.Damage;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Shake
{
    [RequireComponent(typeof(ProjectileBase))]
    public sealed class ProjectileImpactShake : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Camera shake played where this shot hits. Its inner and outer radius, in world units, set full-strength and zero-strength distance; a wider outer radius shakes from farther away, and a larger jitter or kick shakes harder.")]
        [SerializeField] private CameraShakeProfile profile;

        [Tooltip("On, a hit on a ship's hull also holds the shooter's frame at the impact. Off, the view still shakes and the frame does not hold. Only ship hulls hold; asteroids and other targets never do.")]
        [SerializeField] private bool holdFrameOnShipHit;

        private ProjectileBase projectile;

        private void Awake()
        {
            projectile = GetComponent<ProjectileBase>();
        }

        private void OnEnable() => projectile.Hit += PlayImpact;

        private void OnDisable() => projectile.Hit -= PlayImpact;

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void PlayImpact(Vector3 point, IDamageable target)
        {
            ShakeListener.Hear(point, profile);
            if (holdFrameOnShipHit && target is DamageController hull && hull.Ship && projectile.Shooter is Ships.Ship ship && ship)
                ship.Shake.RaiseImpact(point);
        }
    }
}
