using Combat.Weapons.Arsenal;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using Utils;

namespace Combat.Weapons.Tells
{
    [RequireComponent(typeof(Rippers))]
    public sealed class RivetDriftTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Metallic spark burst at a flank where a slug twists the struck ship.")]
        [SerializeField] private PooledVFX spark;
        private Rippers gun;

        private void Awake() => gun = GetComponent<Rippers>();
        private void OnEnable() => gun.RivetTwisted += Twist;
        private void OnDisable() => gun.RivetTwisted -= Twist;
        public void ApplyPresentation(bool visible) => enabled = visible;
        private void Twist(Vector3 point, Vector3 flight) =>
            PooledVFX.Play(spark, point, GamePlane.PlanePose(GamePlane.Normal, flight), 1.65f);
    }
}
