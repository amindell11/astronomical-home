using System;
using FMOD.Studio;
using FMODUnity;
using Ships.Presentation;
using Ships.Visuals;
using Substrate.Audio;
using UnityEngine;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace Ships.Audio
{
    /// <summary>
    /// Drives one 3D FMOD instance per RCS thruster socket: starts the event when a socket lights
    /// (transient burst once, then seamless loop while held) and fades it out when the socket
    /// shuts off or a menu holds the run. Stays silent until the rig is bound, so hangar previews
    /// make no sound.
    /// </summary>
    [RequireComponent(typeof(ThrusterVisuals))]
    public sealed class ThrusterAudio : MonoBehaviour, IShipVisual
    {
        [Tooltip("3D FMOD event started on each individual RCS socket when it fires (one-shot burst into sustained loop) and stopped with fade-out when it turns off.")]
        [SerializeField] private EventReference thrusterEvent;

        private ThrusterVisuals thrusters;
        private EventInstance[] instances;
        private Rigidbody body;
        private bool bound;

        private void Awake()
        {
            thrusters = GetComponent<ThrusterVisuals>();
            if (!thrusters)
                throw new InvalidOperationException($"ThrusterAudio on '{name}' requires ThrusterVisuals.");
            instances = new EventInstance[thrusters.RcsCount];
        }

        public void Bind(in ShipView view)
        {
            body = view.Body;
            bound = true;
        }

        private void OnDisable() => StopAll();

        private void LateUpdate()
        {
            if (!bound || thrusterEvent.IsNull) return;

            for (var i = 0; i < instances.Length; i++)
            {
                var firing = !MenuMix.Held && thrusters.IsRcsLit(i);
                if (firing && !instances[i].isValid())
                    instances[i] = StartSocket(thrusters.RcsSocket(i));
                else if (!firing && instances[i].isValid())
                    Stop(ref instances[i]);
            }
        }

        private EventInstance StartSocket(Transform socket)
        {
            var instance = RuntimeManager.CreateInstance(thrusterEvent);
            RuntimeManager.AttachInstanceToGameObject(instance, socket.gameObject, body);
            instance.start();
            return instance;
        }

        private void StopAll()
        {
            if (instances == null) return;
            for (var i = 0; i < instances.Length; i++)
                Stop(ref instances[i]);
        }

        private static void Stop(ref EventInstance playing)
        {
            if (!playing.isValid()) return;
            RuntimeManager.DetachInstanceFromGameObject(playing);
            playing.stop(STOP_MODE.ALLOWFADEOUT);
            playing.release();
            playing = default;
        }
    }
}
