using Combat.Weapons.Arsenal;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Weapons.Tells
{
    [RequireComponent(typeof(Scatterguns))]
    public sealed class ChokeFocusTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Guide line for the leftmost pellet in the focused fan.")]
        [SerializeField] private LineRenderer left;
        [Tooltip("Guide line for the rightmost pellet in the focused fan.")]
        [SerializeField] private LineRenderer right;
        [Tooltip("Length of the guide rails in metres; longer rails make narrowing easier to see.")]
        [SerializeField, Min(0.1f)] private float length = 7f;

        private Scatterguns gun;
        private void Awake() => gun = GetComponent<Scatterguns>();
        private void OnDisable() => left.enabled = right.enabled = false;
        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            var active = visible && gun && gun.ChokeFocusing;
            if (left) left.enabled = active;
            if (right) right.enabled = active;
        }

        private void Update()
        {
            left.enabled = right.enabled = gun.ChokeFocusing;
            if (!gun.ChokeFocusing) return;
            Draw(left, -gun.ChokeSpread * 0.5f);
            Draw(right, gun.ChokeSpread * 0.5f);
        }

        private void Draw(LineRenderer line, float angle)
        {
            var origin = gun.FireOrigin - GamePlane.Normal * 0.12f;
            var direction = Quaternion.AngleAxis(angle, GamePlane.Normal) * gun.FireDirection;
            line.SetPosition(0, origin);
            line.SetPosition(1, origin + direction * length);
        }
    }
}
