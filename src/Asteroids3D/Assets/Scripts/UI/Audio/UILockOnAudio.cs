using Combat.Targeting;
using FMOD.Studio;
using FMODUnity;
using Substrate.Audio;
using UnityEngine;

namespace UI.Audio
{
    /// Plays audio cues driven by LockOnSensor state changes.
    public class UILockOnAudio : MonoBehaviour
    {
        [Header("Events")]
        [Tooltip("Looping FMOD event held while the launcher is locking on a target.")]
        [SerializeField] private EventReference lockingEvent;
        [Tooltip("FMOD one-shot played when the launcher has fully locked on a target.")]
        [SerializeField] private EventReference lockedEvent;

        private ILockStateSource lockStateSource;
        private EventInstance locking;

        public void Initialize(ILockStateSource targetingSource)
        {
            UnsubscribeFromSource();
            HeldSound.Stop(ref locking);
            lockStateSource = targetingSource;
            if (lockStateSource == null) return;

            if (isActiveAndEnabled)
                lockStateSource.OnStateChanged += HandleStateChanged;
            HandleStateChange(lockStateSource.State);
        }

        private void OnEnable()
        {
            if (lockStateSource == null) return;
            lockStateSource.OnStateChanged += HandleStateChanged;
            HandleStateChange(lockStateSource.State);
        }

        private void OnDisable()
        {
            UnsubscribeFromSource();
            HeldSound.Stop(ref locking);
        }

        // The stopped clock freezes the lock, so a menu releases the loop and live state restarts it.
        private void Update()
        {
            if (MenuMix.Held) HeldSound.Stop(ref locking);
            else if (lockStateSource != null && lockStateSource.State == LockState.Locking)
                HeldSound.Start(ref locking, lockingEvent);
        }

        private void HandleStateChanged(LockState _, LockState next) => HandleStateChange(next);

        private void HandleStateChange(LockState newState)
        {
            if (newState == LockState.Locking)
            {
                HeldSound.Start(ref locking, lockingEvent);
                return;
            }
            HeldSound.Stop(ref locking);
            if (newState == LockState.Locked) RuntimeManager.PlayOneShot(lockedEvent);
        }

        private void UnsubscribeFromSource()
        {
            if (lockStateSource == null) return;
            lockStateSource.OnStateChanged -= HandleStateChanged;
        }
    }
}
