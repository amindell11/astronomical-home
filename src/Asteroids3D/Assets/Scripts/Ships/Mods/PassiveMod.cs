using System;
using Balance;
using Loot;
using Ships.Keystones;
using UnityEngine;

namespace Ships.Mods
{
    [CreateAssetMenu(fileName = "PassiveMod", menuName = "Ship/Passive Mod")]
    public sealed class PassiveMod : BehaviourMod
    {
        public override bool LandsOnShip => true;

        [Tooltip("Optional qualifying keystone prefabs. A ship with any listed keystone can be offered this passive, even without a listed behaviour.")]
        [Stat, SerializeField] private Keystone[] requiresAnyKeystone = Array.Empty<Keystone>();

        [Tooltip("Optional qualifying held ship behaviours. Any non-null listed behaviour unlocks the offer; empty lists together leave it unrestricted.")]
        [Stat, SerializeField] private BehaviourMod[] requiresAnyBehaviour = Array.Empty<BehaviourMod>();

        public override bool Fits(Ship ship)
        {
            if (!ship) return false;
            if (requiresAnyKeystone.Length == 0 && requiresAnyBehaviour.Length == 0) return true;
            foreach (var keystone in requiresAnyKeystone)
                if (keystone && ship.KeystonePrefab == keystone) return true;
            foreach (var behaviour in requiresAnyBehaviour)
                if (behaviour && ship.Behaviours.Holds(behaviour)) return true;
            return false;
        }

        public override string Landing(Ship ship) => "Ship";

#if UNITY_EDITOR
        internal void Configure(string displayName, string effect)
        {
            SetDisplayName(displayName);
            SetEffect(effect);
        }

        internal void Configure(string displayName, string effect, Keystone[] keystones, BehaviourMod[] behaviours)
        {
            Configure(displayName, effect);
            requiresAnyKeystone = keystones;
            requiresAnyBehaviour = behaviours;
        }
#endif
    }
}
