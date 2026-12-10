using Cameras.Shake;
using Combat.Weapons.Arsenal;
using Ships;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using Utils;

namespace Combat.Weapons.Tells
{
    [RequireComponent(typeof(Scatterguns))]
    public sealed class BreechKickTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Fiery flash spawned at the muzzle on a Breech kick shot.")]
        [SerializeField] private PooledVFX flash;
        [Tooltip("Camera shake on the shooter directed against the shot.")]
        [SerializeField] private CameraShakeProfile profile;

        private Scatterguns gun;
        private Ship ship;
        private void Awake()
        {
            gun = GetComponent<Scatterguns>();
            ship = GetComponentInParent<Ship>();
        }

        private void OnEnable() => gun.BreechKicked += Kick;
        private void OnDisable() => gun.BreechKicked -= Kick;
        public void ApplyPresentation(bool visible) => enabled = visible;

        private void Kick()
        {
            PooledVFX.Play(flash, gun.FireOrigin, GamePlane.PlanePose(GamePlane.Normal, gun.FireDirection), 2.8f);
            if (ship) ship.Shake.Raise(this, profile, -GamePlane.WorldDirToPlane(gun.FireDirection));
        }
    }
}
