using Combat.Projectiles.Visual;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using Utils;

namespace Combat.Weapons
{
    [RequireComponent(typeof(WeaponComponent))]
    public sealed class WeaponMuzzleVfx : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Pooled muzzle flash spawned at the barrel on each shot. Leave empty to fire with no flash. The prefab's particle size is its authored world size; this only places and scales that instance.")]
        [SerializeField] private PooledVFX muzzleEffect;

        [Tooltip("Multiplier on the muzzle flash's authored world size. 1 keeps the baked size. Raising it enlarges the flash around the muzzle; lowering it shrinks the flash. Sensible range is about 0.5 to 2; the floor is 0.05.")]
        [SerializeField, Min(0.05f)] private float scale = 1f;

        [Tooltip("Metres along the game-plane normal, away from the camera, that the flash is pushed off the muzzle. 0.6, the shot depth, tucks it under hulls. Raising it sinks the flash deeper; lowering it toward 0 lifts the flash toward the camera so a hull can no longer cover it.")]
        [SerializeField] private float depth = ShotDepth.BelowPlane;

        private WeaponComponent weapon;

        private void Awake()
        {
            weapon = GetComponent<WeaponComponent>();
            if (muzzleEffect) SimplePool<PooledVFX>.Warm(muzzleEffect);
        }

        private void OnEnable() => weapon.OnFire += Play;

        private void OnDisable() => weapon.OnFire -= Play;

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void Play()
        {
            if (!muzzleEffect) return;
            var rotation = Quaternion.LookRotation(GamePlane.Normal, weapon.FireDirection);
            PooledVFX.Play(muzzleEffect, weapon.FireOrigin + GamePlane.Normal * depth, rotation, scale);
        }
    }
}
