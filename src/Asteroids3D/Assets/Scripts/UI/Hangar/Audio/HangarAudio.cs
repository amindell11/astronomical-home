using System;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace UI.Hangar.Audio
{
    public sealed class HangarAudio : MonoBehaviour
    {
        [Tooltip("Looping hangar bay ambience started when the console opens and faded out on launch.")]
        [SerializeField] private EventReference ambienceEvent;
        [Tooltip("Looping hologram hum played while the ship projector is live.")]
        [SerializeField] private EventReference holoAmbienceEvent;
        [Tooltip("One-shot played when the hologram opens and when the ship selection swaps.")]
        [SerializeField] private EventReference holoSwapEvent;
        [Tooltip("One-shot played when an accepted launch powers the console down.")]
        [SerializeField] private EventReference launchButtonEvent;
        [Tooltip("One-shot played when pressing Launch while a locked ship is selected.")]
        [SerializeField] private EventReference launchDeniedEvent;
        [Tooltip("One-shot played when stepping a weapon/ordnance option or changing the viewed weapon slot.")]
        [SerializeField] private EventReference stepButtonEvent;
        [Tooltip("One-shot radio pip played when a companion greeting appears on the hangar comm line.")]
        [SerializeField] private EventReference commMessageEvent;

        private EventInstance ambience;
        private EventInstance holoAmbience;

        private void Awake()
        {
            if (ambienceEvent.IsNull || holoAmbienceEvent.IsNull || holoSwapEvent.IsNull ||
                launchButtonEvent.IsNull || launchDeniedEvent.IsNull || stepButtonEvent.IsNull ||
                commMessageEvent.IsNull)
                throw new InvalidOperationException(
                    "HangarAudio needs its ambience, holo ambience, holo swap, launch button, launch denied, step button and comm message events.");
        }

        public void Open(bool igniteProjector = true)
        {
            StartLoop(ref ambience, ambienceEvent);
            if (igniteProjector) IgniteProjector();
        }

        public void IgniteProjector()
        {
            RuntimeManager.PlayOneShot(holoSwapEvent);
            StartLoop(ref holoAmbience, holoAmbienceEvent);
        }

        public void PlayHoloSwap() => RuntimeManager.PlayOneShot(holoSwapEvent);

        public void PlayStepButton() => RuntimeManager.PlayOneShot(stepButtonEvent);

        public void PlayLaunchDenied() => RuntimeManager.PlayOneShot(launchDeniedEvent);

        public void PlayCommMessage() => RuntimeManager.PlayOneShot(commMessageEvent);

        public void Launch()
        {
            RuntimeManager.PlayOneShot(launchButtonEvent);
            StopLoops();
        }

        private void OnDisable() => StopLoops();

        private static void StartLoop(ref EventInstance instance, EventReference reference)
        {
            if (instance.isValid()) return;
            instance = RuntimeManager.CreateInstance(reference);
            instance.start();
        }

        private void StopLoops()
        {
            StopLoop(ref ambience);
            StopLoop(ref holoAmbience);
        }

        private static void StopLoop(ref EventInstance instance)
        {
            if (!instance.isValid()) return;
            instance.stop(STOP_MODE.ALLOWFADEOUT);
            instance.release();
            instance = default;
        }
    }
}
