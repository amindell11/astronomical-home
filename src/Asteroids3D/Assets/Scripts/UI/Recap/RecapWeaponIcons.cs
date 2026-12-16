using System;
using Ships.Loadout;
using UnityEngine;

namespace UI.Recap
{
    /// <summary>
    /// Run records keep weapon asset names. This finds a recorded weapon's HUD sprite in the hangar's offer.
    /// </summary>
    public sealed class RecapWeaponIcons : ScriptableObject
    {
        [Tooltip("The hangar's offer, which lists every weapon a player can record.")]
        [SerializeField] private ItemSubset offer;

        public static RecapWeaponIcons Load()
        {
            var catalog = Resources.Load<RecapWeaponIcons>("RunRecap/WeaponIcons");
            return catalog ? catalog : throw new InvalidOperationException("The recap requires RunRecap/WeaponIcons.");
        }

        public Sprite Find(string recordedName)
        {
            foreach (var weapon in offer.weapons)
                if (weapon.name == recordedName) return weapon.HudIcon;
            return null;
        }
    }
}
