using FMOD.Studio;
using FMODUnity;
using Ships.Damage;
using UI.PlayerState.Alerts;
using UnityEngine;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace UI.Audio
{
    /// Holds the low-hull alarm while a ship in play is critical, and cues each shield depletion.
    public class UIHealthAudio : MonoBehaviour
    {
        [Header("Events")]
        [Tooltip("Looping FMOD alarm held while health and shield are both critical.")]
        [SerializeField] private EventReference lowHealthEvent;
        [Tooltip("FMOD one-shot played when the player's shield reaches zero.")]
        [SerializeField] private EventReference shieldDepletedEvent;

        private IDamageEvents damage;
        private Transform ship;
        private EventInstance alarm;

        public void Initialize(IDamageEvents damageEvents, Transform playerShip)
        {
            // Re-bindable: the persistent HUD re-Initializes when the hangar rebuilds the player.
            UnsubscribeFromEvents();
            StopAlarm();
            damage = damageEvents;
            ship = playerShip;
            SubscribeToEvents();
        }

        private void OnDisable()
        {
            StopAlarm();
            UnsubscribeFromEvents();
        }

        /* ----------------- Event Handlers ----------------- */
        private void OnShieldChanged(float current, float previous, float max)
        {
            if (previous > 0f && current <= 0f)
                RuntimeManager.PlayOneShot(shieldDepletedEvent);
        }

        private void SubscribeToEvents()
        {
            if (damage == null) return;
            damage.Shield.OnValueChanged += OnShieldChanged;
        }

        /* ----------------- Alarm Logic ----------------- */
        private void Update()
        {
            // A parked ship keeps its critical hull, so the alarm needs a ship in play.
            var shouldPlayAlarm = ship && ship.gameObject.activeInHierarchy && HullCritical.Holds(damage);

            if (shouldPlayAlarm && !alarm.isValid())
            {
                PlayLowHealthAlarm();
            }
            else if (!shouldPlayAlarm)
            {
                StopAlarm();
            }
        }

        /* ----------------- Audio Control ----------------- */
        private void PlayLowHealthAlarm()
        {
            alarm = RuntimeManager.CreateInstance(lowHealthEvent);
            alarm.start();
        }

        private void StopAlarm()
        {
            if (!alarm.isValid()) return;
            alarm.stop(STOP_MODE.ALLOWFADEOUT);
            alarm.release();
            alarm = default;
        }

        private void UnsubscribeFromEvents()
        {
            if (damage == null) return;
            damage.Shield.OnValueChanged -= OnShieldChanged;
        }
    }
}
