using System;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    public sealed class OrdnanceFlameOut : MonoBehaviour, IPresentationPart
    {
        [Tooltip("The engine flames that go out when the ordnance dies.")]
        [SerializeField] private ParticleSystem[] flames;

        private ProjectileBase ordnance;

        private void Awake()
        {
            ordnance = GetComponent<ProjectileBase>();
            if (!ordnance)
                throw new InvalidOperationException("Flame-out needs its projectile.");
            if (flames == null || flames.Length == 0)
                throw new InvalidOperationException("Flame-out needs its flames.");
        }

        private void OnEnable()
        {
            ordnance.Killed += Extinguish;
            ordnance.Launched += Ignite;
        }

        private void OnDisable()
        {
            ordnance.Killed -= Extinguish;
            ordnance.Launched -= Ignite;
        }

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void Extinguish()
        {
            for (var i = 0; i < flames.Length; i++)
                flames[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Ignite()
        {
            for (var i = 0; i < flames.Length; i++)
                flames[i].Play(true);
        }
    }
}
