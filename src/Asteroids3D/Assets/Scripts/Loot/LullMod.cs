using System;
using Ships;
using UnityEngine;

namespace Loot
{
    /// <summary>
    /// One pick kept for the run: a behaviour mod is a key the part it lands on asks about, a weapon
    /// mod reads through the carried mounts, a ship mod folds into the ship's own resolve. All answer
    /// the card the same way and ride <see cref="LullModStack"/>, which a ship binds once.
    /// </summary>
    public abstract class LullMod : ScriptableObject
    {
        [Tooltip("The mod copy file, ModCopy.csv. Its row named after this asset holds the card name, and a behaviour mod's effect line; edit the words there. Required.")]
        [SerializeField] private TextAsset copyFile;

        [Tooltip("Badge art on the flight HUD. Empty = the name's initials.")]
        [SerializeField] private Sprite icon;

        private ModCopy copy;

        public string DisplayName => Copy.DisplayName;

        protected ModCopy Copy => copy ??= LoadCopy();

        public Sprite Icon => icon;

        public abstract string Effect { get; }

        /// <summary>Whether a pick would land anywhere on <paramref name="ship"/>.</summary>
        public abstract bool Fits(Ship ship);

        /// <summary>What a pick lands on, for the card; asked only of a mod that fits.</summary>
        public abstract string Landing(Ship ship);

        /// <summary>The weapon or keystone glyph a pick lands on, or null for a ship-wide mod.</summary>
        public virtual Sprite LandingIcon(Ship ship) => null;

        private ModCopy LoadCopy()
        {
            if (!copyFile) throw new InvalidOperationException($"Lull mod '{name}' has no mod copy file.");
            return ModCopyTable.Parse(copyFile.text).Find(name);
        }

#if UNITY_EDITOR
        protected void SetCopy(string displayName, string effect = "") => copy = new ModCopy(displayName, effect);
#endif
    }
}
