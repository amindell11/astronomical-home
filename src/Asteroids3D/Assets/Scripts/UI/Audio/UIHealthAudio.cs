using FMOD.Studio;
using FMODUnity;
using Ships.Damage;
using UI.PlayerState.Alerts;
using UnityEngine;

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
            HeldSound.Stop(ref alarm);
            damage = damageEvents;
            ship = playerShip;
            damage.Shield.OnValueChanged += OnShieldChanged;
        }

        private void OnDisable()
        {
            HeldSound.Stop(ref alarm);
            UnsubscribeFromEvents();
        }

        private void OnShieldChanged(float current, float previous, float max)
        {
            if (previous > 0f && current <= 0f)
                RuntimeManager.PlayOneShot(shieldDepletedEvent);
        }

        private void Update()
        {
            // A parked ship keeps its critical hull, so the alarm needs a ship in play.
            if (ship && ship.gameObject.activeInHierarchy && HullCritical.Holds(damage))
                HeldSound.Start(ref alarm, lowHealthEvent);
            else HeldSound.Stop(ref alarm);
        }

        private void UnsubscribeFromEvents()
        {
            if (damage == null) return;
            damage.Shield.OnValueChanged -= OnShieldChanged;
        }
    }
}
