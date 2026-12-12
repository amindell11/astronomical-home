using System;
using System.Collections.Generic;
using Combat.Weapons;
using FMODUnity;
using Ships.Command;
using UI.Comms;
using UI.PlayerState;
using UnityEngine;

namespace UI.Audio
{
    public sealed class UIHudFeedbackAudio : MonoBehaviour
    {
        [Tooltip("One-shot played when a weapon finishes reloading, cooling from overheat, or cycling off cooldown.")]
        [SerializeField] private EventReference weaponReadyEvent;
        [Tooltip("One-shot radio pip played whenever a companion or faction line appears on the HUD comm line.")]
        [SerializeField] private EventReference commMessageEvent;
        [Tooltip("One-shot fanfare played when defeating an elite unlocks a new ship chassis.")]
        [SerializeField] private EventReference shipUnlockedEvent;
        [Tooltip("One-shot played when a MOD BEACON or EXTRACTION OPEN center banner appears.")]
        [SerializeField] private EventReference objectiveBannerEvent;
        [Tooltip("One-shot alert played when SPOTTED or ENEMIES INCOMING hunt banners trigger.")]
        [SerializeField] private EventReference huntAlarmEvent;

        private readonly List<IRecoveryReadout> recoveries = new();
        private CommLine commLine;
        private ObjectiveStatusReadout objectiveStatus;

        private void Awake()
        {
            if (weaponReadyEvent.IsNull || commMessageEvent.IsNull || shipUnlockedEvent.IsNull ||
                objectiveBannerEvent.IsNull || huntAlarmEvent.IsNull)
                throw new InvalidOperationException(
                    "UIHudFeedbackAudio needs its weapon ready, comm message, ship unlocked, objective banner and hunt alarm events.");
        }

        public void BindWeapons(IWeaponReadouts weapons)
        {
            UnsubscribeWeapons();
            if (weapons == null) return;
            foreach (var slot in weapons.Slots)
            foreach (var readout in weapons.Readouts(slot))
            {
                if (readout is not IRecoveryReadout recovery) continue;
                recovery.Recovered += PlayWeaponReady;
                recoveries.Add(recovery);
            }
        }

        public void BindComm(CommLine comm)
        {
            UnsubscribeComm();
            commLine = comm;
            if (commLine) commLine.Shown += PlayCommMessage;
        }

        public void BindObjectives(ObjectiveStatusReadout status)
        {
            UnsubscribeObjectives();
            objectiveStatus = status;
            if (!objectiveStatus) return;
            objectiveStatus.ObjectiveBannerShown += PlayObjectiveBanner;
            objectiveStatus.HuntAlarmShown += PlayHuntAlarm;
        }

        public void PlayShipUnlocked() => RuntimeManager.PlayOneShot(shipUnlockedEvent);

        private void OnDestroy()
        {
            UnsubscribeWeapons();
            UnsubscribeComm();
            UnsubscribeObjectives();
        }

        private void PlayWeaponReady() => RuntimeManager.PlayOneShot(weaponReadyEvent);
        private void PlayCommMessage() => RuntimeManager.PlayOneShot(commMessageEvent);
        private void PlayObjectiveBanner() => RuntimeManager.PlayOneShot(objectiveBannerEvent);
        private void PlayHuntAlarm() => RuntimeManager.PlayOneShot(huntAlarmEvent);

        private void UnsubscribeWeapons()
        {
            for (var i = 0; i < recoveries.Count; i++)
                recoveries[i].Recovered -= PlayWeaponReady;
            recoveries.Clear();
        }

        private void UnsubscribeComm()
        {
            if (commLine) commLine.Shown -= PlayCommMessage;
            commLine = null;
        }

        private void UnsubscribeObjectives()
        {
            if (!objectiveStatus) return;
            objectiveStatus.ObjectiveBannerShown -= PlayObjectiveBanner;
            objectiveStatus.HuntAlarmShown -= PlayHuntAlarm;
            objectiveStatus = null;
        }
    }
}
