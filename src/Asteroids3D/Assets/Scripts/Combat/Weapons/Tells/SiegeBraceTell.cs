using Combat.Weapons.Arsenal;
using Ships;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Weapons.Tells
{
    [RequireComponent(typeof(Cannons))]
    public sealed class SiegeBraceTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("White-gold brace indicator on the left flank of the hull.")]
        [SerializeField] private LineRenderer left;
        [Tooltip("White-gold brace indicator on the right flank of the hull.")]
        [SerializeField] private LineRenderer right;
        [Tooltip("Distance of each bracket from the hull centre in metres; raise to clear wider hulls.")]
        [SerializeField, Min(0.1f)] private float halfWidth = 1.8f;

        private Cannons gun;
        private Ship ship;
        private void Awake()
        {
            gun = GetComponent<Cannons>();
            ship = GetComponentInParent<Ship>();
        }

        private void OnDisable() => left.enabled = right.enabled = false;
        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            var active = visible && gun && gun.SiegeBraced;
            if (left) left.enabled = active;
            if (right) right.enabled = active;
        }

        private void Update()
        {
            left.enabled = right.enabled = gun.SiegeBraced;
            if (!gun.SiegeBraced) return;
            var origin = (ship ? ship.transform.position : gun.transform.position) - GamePlane.Normal * 0.2f;
            var forward = gun.FireDirection;
            var across = Vector3.Cross(forward, GamePlane.Normal);
            Draw(left, origin, forward, -across);
            Draw(right, origin, forward, across);
        }

        private void Draw(LineRenderer line, Vector3 origin, Vector3 forward, Vector3 outward)
        {
            var centre = origin + outward * halfWidth;
            line.SetPosition(0, centre + forward * 0.75f - outward * 0.45f);
            line.SetPosition(1, centre + forward * 0.75f);
            line.SetPosition(2, centre - forward * 0.75f);
            line.SetPosition(3, centre - forward * 0.75f - outward * 0.45f);
        }
    }
}
