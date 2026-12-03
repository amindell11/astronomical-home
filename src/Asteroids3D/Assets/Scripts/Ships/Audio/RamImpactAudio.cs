using System;
using FMODUnity;
using Ships.Keystones.Kits;
using Ships.Presentation;
using Substrate.Presentation;
using UnityEngine;

namespace Ships.Audio
{
    /// <summary>
    /// Plays an energy-scaled 3D ram impact one-shot when <see cref="RamDash"/> lands a hit.
    /// Rides the ram kit prefab so presentation policy gates it automatically.
    /// </summary>
    public sealed class RamImpactAudio : MonoBehaviour, IPresentationPart
    {
        private const string CollisionEnergyParameter = "CollisionEnergy";

        [Tooltip("RamDash kit whose impact events trigger this sound.")]
        [SerializeField] private RamDash ram;

        [Tooltip("3D FMOD one-shot event whose CollisionEnergy [0..1] parameter selects light-to-heavy ram impact clips.")]
        [SerializeField] private EventReference ramHitEvent;

        [Tooltip("Minimum ram impact energy (joules) mapped to CollisionEnergy = 0 (lightest ram clip). Glancing ram clip is ~10000 J. Lower to keep soft clips higher up the scale.")]
        [SerializeField, Min(0f)] private float minEnergy = 10000f;

        [Tooltip("Ram impact energy (joules) mapped to CollisionEnergy = 1 (heaviest ram clip). Full-speed head-on ram is ~220000 J. Raise if medium rams hit the heaviest clip too easily.")]
        [SerializeField, Min(1f)] private float maxEnergy = 220000f;

        private void Awake()
        {
            if (!ram)
                throw new InvalidOperationException($"{nameof(RamImpactAudio)} on '{name}' requires its RamDash reference.");
        }

        private void OnEnable() => ram.Impacted += HandleImpact;

        private void OnDisable() => ram.Impacted -= HandleImpact;

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void HandleImpact(ShipCollision impact)
        {
            if (ramHitEvent.IsNull) return;
            var normalized = ShipCollisionAudio.NormalizeEnergy(impact.Energy, minEnergy, maxEnergy);
            var instance = RuntimeManager.CreateInstance(ramHitEvent);
            var attributes = RuntimeUtils.To3DAttributes(transform, ram.Body);
            attributes.position.x = impact.Point.x;
            attributes.position.y = impact.Point.y;
            attributes.position.z = impact.Point.z;
            instance.set3DAttributes(attributes);
            instance.setParameterByName(CollisionEnergyParameter, normalized);
            instance.start();
            instance.release();
        }
    }
}
