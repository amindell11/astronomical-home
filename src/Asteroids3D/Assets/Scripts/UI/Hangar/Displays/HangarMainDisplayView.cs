using System;
using System.Collections.Generic;
using Ships;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The ship screen. The heading is the name, its place among the offered ships, and the
    /// description. The body is an inset panel holding a scanline silhouette and six rank bars with
    /// leader lines into the hull, then the keystone block. A locked ship shows a LOCKED band and
    /// fades the body to 30% and the heading to 60%.
    /// </summary>
    public sealed class HangarMainDisplayView : MonoBehaviour
    {
        public const string SilhouetteFolder = "Hangar/Ships";

        [SerializeField]
        [Tooltip("Ship name across the top of the glass. Long names shrink from 38 down to 30 so they stay on one line.")]
        private Text title;

        [SerializeField]
        [Tooltip("The browsed ship's place among the offered ships, as in SHIP · 3 / 6, beside the name. Only SHIP shows while the ship is outside the offer.")]
        private Text position;

        [SerializeField]
        [Tooltip("Prose under the ship name, across the top of the glass.")]
        private Text description;

        [SerializeField]
        [Tooltip("Title and description. Fades to 60% while the browsed ship is locked, and stays fully lit otherwise.")]
        private CanvasGroup heading;

        [SerializeField]
        [Tooltip("Inset panel, silhouette, rank bars, leader lines and keystone block. Fades to 30% while the browsed ship is locked.")]
        private CanvasGroup body;

        [SerializeField]
        [Tooltip("Red LOCKED band drawn across the silhouette. Shown only while the browsed ship is locked.")]
        private GameObject lockBand;

        [SerializeField]
        [Tooltip("Scanline silhouette of the browsed ship, tinted blue-white. Hidden when no ship is browsed.")]
        private RawImage silhouette;

        [SerializeField]
        [Tooltip("The six rank bars, in Hull, Shield, Regen, Speed, Accel, Turn order. Each lights a rank from 1 to 5.")]
        private HangarStatBar[] bars;

        [SerializeField]
        [Tooltip("Icon of the browsed ship's keystone, inside the chamfered square. Hidden when the ship has none.")]
        private Image keystoneIcon;

        [SerializeField]
        [Tooltip("Name of the browsed ship's keystone, beside the icon.")]
        private Text keystoneName;

        [SerializeField]
        [Tooltip("What the browsed ship's keystone does, under its name.")]
        private Text keystoneDescription;

        private readonly Dictionary<Ship, Texture2D> silhouettes = new();
        private HangarSelection selection;

        internal HangarStatBar Bar(HangarStat stat) => bars[(int)stat];
        internal string Title => title.text;
        internal string Position => position.text;
        internal string Description => description.text;
        internal string KeystoneName => keystoneName.text;
        internal bool Locked => lockBand.activeSelf;
        internal float BodyAlpha => body.alpha;
        internal float HeadingAlpha => heading.alpha;

        private void Awake()
        {
            if (!title || !position || !description || !heading || !body || !lockBand || !silhouette || !keystoneIcon ||
                !keystoneName || !keystoneDescription ||
                bars == null || bars.Length != HangarStats.Count || Array.Exists(bars, bar => !bar))
                throw new InvalidOperationException(
                    "HangarMainDisplayView needs its title, position, description, heading, body, lock band, silhouette, six bars, and the keystone's icon, name and description.");
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            foreach (var ship in selection.Ships) silhouettes[ship] = Silhouette(ship);
            if (selection.Ship && !silhouettes.ContainsKey(selection.Ship))
                silhouettes[selection.Ship] = Silhouette(selection.Ship);
            selection.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (selection != null) selection.Changed -= Refresh;
        }

        private void Refresh()
        {
            var ship = selection.Ship;
            title.text = ship ? ship.name.ToUpperInvariant() : "NONE";
            var (index, count) = selection.ShipPosition;
            position.text = index < 0 ? "SHIP" : $"SHIP · {index + 1} / {count}";
            description.text = ship ? ship.HangarDescription : "";
            var locked = selection.ShipLocked;
            lockBand.SetActive(locked);
            body.alpha = locked ? .3f : 1f;
            heading.alpha = locked ? .6f : 1f;
            silhouette.enabled = ship;
            if (ship)
            {
                silhouette.texture = silhouettes[ship];
                var ships = ShipsForRank(ship);
                for (var i = 0; i < HangarStats.Count; i++)
                {
                    var stat = (HangarStat)i;
                    bars[i].Show(HangarStats.Rank(ship, ships, stat));
                }
            }

            var keystone = ship ? ship.KeystonePrefab : null;
            keystoneIcon.enabled = keystone;
            keystoneIcon.sprite = keystone ? keystone.Icon : null;
            keystoneName.text = keystone ? keystone.DisplayName.ToUpperInvariant() : "";
            keystoneDescription.text = ship ? ship.HangarKeystoneDescription : "";
        }

        private IReadOnlyList<Ship> ShipsForRank(Ship ship)
        {
            var ships = selection.Ships;
            for (var i = 0; i < ships.Count; i++)
                if (ships[i] == ship) return ships;
            return new List<Ship>(ships) { ship };
        }

        private static Texture2D Silhouette(Ship ship)
        {
            var texture = Resources.Load<Texture2D>(SilhouetteFolder + "/" + ship.name);
            if (!texture) throw new InvalidOperationException($"No hangar silhouette for '{ship.name}'.");
            return texture;
        }
    }
}
