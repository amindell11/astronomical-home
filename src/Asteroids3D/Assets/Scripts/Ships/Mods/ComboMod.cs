using System;
using Balance;
using Combat.Weapons;
using Loot;
using Ships.Keystones;
using UnityEngine;

namespace Ships.Mods
{
    /// <summary>
    /// A behaviour key that needs a weapon and a keystone kit together: it lands on each listed part,
    /// but fits a ship, and stays in force on its parts, only while that ship carries both. The weapon
    /// owns the combined behaviour and its tunables; the kit only raises the moment it fires on.
    /// </summary>
    [CreateAssetMenu(fileName = "ComboMod", menuName = "Ship/Combo Mod")]
    public sealed class ComboMod : BehaviourMod
    {
        [Tooltip("Weapon or ordnance prefabs required for this combo mod to fit. Required.")]
        [Stat, SerializeField] private WeaponComponent[] weapons = Array.Empty<WeaponComponent>();

        [Tooltip("Keystone kit prefabs required for this combo mod to fit. Required.")]
        [Stat, SerializeField] private Keystone[] keystones = Array.Empty<Keystone>();

        public override bool LandsOn(WeaponComponent weaponPrefab)
        {
            if (weapons.Length == 0)
                throw new InvalidOperationException($"Combo mod '{name}' lists no weapon prefab to land on.");
            return weaponPrefab && Array.IndexOf(weapons, weaponPrefab) >= 0;
        }

        public override bool LandsOn(Keystone kitPrefab)
        {
            if (keystones.Length == 0)
                throw new InvalidOperationException($"Combo mod '{name}' lists no keystone kit to land on.");
            return kitPrefab && Array.IndexOf(keystones, kitPrefab) >= 0;
        }

        public override bool Fits(Ship ship) => ship && ship.Weapons && ship.Weapons.Fits(this) && LandsOn(ship.KeystonePrefab);

        public override string Landing(Ship ship) => $"{ship.Weapons.LandingNames(this)} + {ship.KeystonePrefab.DisplayName}";

        public override Sprite LandingIcon(Ship ship) => ship.Weapons.LandingIcon(this);

#if UNITY_EDITOR
        internal void Configure(string displayName, string effect, WeaponComponent[] weapons, Keystone[] keystones)
        {
            SetDisplayName(displayName);
            SetEffect(effect);
            this.weapons = weapons;
            this.keystones = keystones;
        }
#endif
    }
}
