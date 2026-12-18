using FMOD.Studio;
using FMODUnity;
using Ships.Command;
using Substrate.Audio;
using UnityEngine;

namespace UI.Audio
{
    /// Holds a warning while any missile tracks the player. Polls the bound IShipStatus.
    public sealed class UIMissileWarningAudio : MonoBehaviour
    {
        [Tooltip("Looping FMOD event held while at least one missile tracks the player.")]
        [SerializeField] private EventReference incomingMissileEvent;

        private IShipStatus status;
        private EventInstance warning;

        public void Initialize(IShipStatus status)
        {
            HeldSound.Stop(ref warning);
            this.status = status;
        }

        private void OnDisable() => HeldSound.Stop(ref warning);

        private void Update()
        {
            if (status == null) return;

            // Death leaves trackers registered, so the warning also needs a living player.
            var tracked = !MenuMix.Held && status.HealthPct > 0f && status.TrackingMissiles.Count > 0;
            if (tracked) HeldSound.Start(ref warning, incomingMissileEvent);
            else HeldSound.Stop(ref warning);
        }
    }
}
