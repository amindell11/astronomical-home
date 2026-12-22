using System;
using Combat.Weapons;
using Combat.Weapons.Mods;
using Loot;
using Ships.Weapons;
using UnityEngine;

namespace Substrate.Sectors.Elements.Elites
{
    [CreateAssetMenu(fileName = "EliteProfile", menuName = "Sectors/Elite Profile")]
    public sealed class EliteProfile : ScriptableObject
    {
        [Tooltip("Heavy weapon for the weapon slot, in place of its chassis' authored one; never an ordnance. Required.")]
        [SerializeField] private WeaponComponent primary;
        [Tooltip("Ordnance for the ordnance slot; regular enemies never carry one. Empty leaves the slot unarmed.")]
        [SerializeField] private WeaponComponent secondary;
        [Tooltip("Run mods stacked on the elite when it spawns; ship mods retune its hull, engine and shield.")]
        [SerializeField] private LullMod[] mods = Array.Empty<LullMod>();
        [Tooltip("When this elite's adds arrive. HullSteps sends each escalation step's adds once, as the hull falls to " +
                 "that step. Timer ignores those and keeps the add timer's slots filled. Fire mods follow the hull " +
                 "steps either way.")]
        [SerializeField] private EliteAddTiming addsArrive = EliteAddTiming.HullSteps;
        [Tooltip("Adds sent on a repeating beat, used only when Adds Arrive is Timer. Keep it authored on HullSteps " +
                 "too, so that one setting switches the fight.")]
        [SerializeField] private EliteAddTimer addTimer;
        [Tooltip("Steps fired as the elite's hull falls, in descending hull order. Each stacks its fire mods, and " +
                 "sends its adds when Adds Arrive is HullSteps. Empty = no escalation.")]
        [SerializeField] private EscalationStep[] escalation = Array.Empty<EscalationStep>();

        public WeaponComponent Primary => primary;
        public WeaponComponent Secondary => secondary;
        public LullMod[] Mods => mods;
        public EliteAddTiming AddsArrive => addsArrive;
        public EliteAddTimer AddTimer => addTimer;
        public EscalationStep[] Escalation => escalation;

        public void Validate()
        {
            if (!primary)
                throw new InvalidOperationException($"Elite profile '{name}' needs a primary weapon.");
            WeaponsController.RequireKinds($"Elite profile '{name}'", primary, secondary);
            if (Array.Exists(mods, mod => !mod))
                throw new InvalidOperationException($"Elite profile '{name}' has an empty mod slot.");
            for (var i = 0; i < escalation.Length; i++)
            {
                var step = escalation[i];
                if (i > 0 && step.hull >= escalation[i - 1].hull)
                    throw new InvalidOperationException(
                        $"Elite profile '{name}': escalation step {i} must sit below step {i - 1}'s hull.");
                if (step.adds != null && Array.Exists(step.adds, add => !add.kit))
                    throw new InvalidOperationException(
                        $"Elite profile '{name}': escalation step {i} has an empty add slot.");
                if (step.fireMods != null && Array.Exists(step.fireMods, mod => !mod))
                    throw new InvalidOperationException(
                        $"Elite profile '{name}': escalation step {i} has an empty fire mod slot.");
            }
            var timerAdds = addTimer.adds ?? Array.Empty<EliteAdd>();
            if (timerAdds.Length == 0)
            {
                if (addsArrive == EliteAddTiming.Timer)
                    throw new InvalidOperationException($"Elite profile '{name}' is on Timer with no timer adds.");
                return;
            }
            var emptySlot = Array.FindIndex(timerAdds, add => !add.kit);
            if (emptySlot >= 0)
                throw new InvalidOperationException(
                    $"Elite profile '{name}': timer add {emptySlot} has an empty add slot.");
            if (addTimer.everySeconds <= 0f)
                throw new InvalidOperationException(
                    $"Elite profile '{name}': timer adds need a repeat above 0 seconds.");
            if (addTimer.startSeconds < 0f)
                throw new InvalidOperationException(
                    $"Elite profile '{name}': timer adds need a start of 0 seconds or more.");
        }

#if UNITY_EDITOR
        internal void Configure(WeaponComponent primary,
            WeaponComponent secondary = null, LullMod[] mods = null, EscalationStep[] escalation = null,
            EliteAddTiming addsArrive = EliteAddTiming.HullSteps, EliteAddTimer addTimer = default)
        {
            this.primary = primary;
            this.secondary = secondary;
            this.mods = mods ?? Array.Empty<LullMod>();
            this.escalation = escalation ?? Array.Empty<EscalationStep>();
            this.addsArrive = addsArrive;
            this.addTimer = addTimer;
        }
#endif
    }

    public enum EliteAddTiming { HullSteps, Timer }

    [Serializable]
    public struct EliteAdd
    {
        [Tooltip("The one weapon or ordnance this add carries. It fills its own slot and leaves the other empty. " +
                 "Required.")]
        public WeaponComponent kit;
    }

    [Serializable]
    public struct EliteAddTimer
    {
        [Tooltip("Seconds after the elite is summoned before the first timer beat. 0 or more. Raising it delays " +
                 "the first adds; 0 sends them as the fight starts.")]
        public float startSeconds;
        [Tooltip("Seconds between timer beats. Above 0. Raising it slows refills of empty slots; lowering it " +
                 "brings the next beat sooner.")]
        public float everySeconds;
        [Tooltip("Add slots the timer keeps filled, one minion each; more slots mean more escorts at once. Each beat " +
                 "respawns only slots whose ship is gone. Timer needs at least one.")]
        public EliteAdd[] adds;
    }

    [Serializable]
    public struct EscalationStep
    {
        [Tooltip("Fires when the elite's hull fraction falls to or below this.")]
        [Range(0f, 1f)] public float hull;
        [Tooltip("Adds sent once when this step fires, one minion per slot. Empty sends none. Ignored when the " +
                 "profile's Adds Arrive is Timer.")]
        public EliteAdd[] adds;
        [Tooltip("Weapon mods added to the elite's stack when the step fires. Weapon mods only, so the AI's model of its handling stays true.")]
        public WeaponMod[] fireMods;
    }
}
