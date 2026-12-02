using System;
using System.Collections.Generic;
using Ships;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The ship screen. The heading is the name and description. The body is a scanline silhouette,
    /// six rank bars with leader lines into the hull, and the keystone. A locked ship shows a LOCKED
    /// band and fades the body to 30% and the heading to 60%. The clear button on the hull selects the
    /// ship slot; while that slot is selected the arrows show and ask for a step through
    /// <see cref="ArrowPressed"/>.
    /// </summary>
    public sealed class HangarMainDisplayView : MonoBehaviour
    {
        public const string SilhouetteFolder = "Hangar/Ships";

        [SerializeField]
        [Tooltip("Ship name across the top of the glass. Long names shrink from 56 down to 40 so they stay on one line.")]
        private Text title;

        [SerializeField]
        [Tooltip("Prose under the ship name, across the top of the glass.")]
        private Text description;

        [SerializeField]
        [Tooltip("Title and description. Fades to 60% while the browsed ship is locked, and stays fully lit otherwise.")]
        private CanvasGroup heading;

        [SerializeField]
        [Tooltip("Silhouette, rank bars, leader lines and keystone. Fades to 30% while the browsed ship is locked.")]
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
        [Tooltip("Clear button over the silhouette. Selecting it makes the ship the active slot.")]
        private Button shipButton;

        [SerializeField]
        [Tooltip("Steps to the previous ship. Shown only while the ship slot is selected, just right of the name.")]
        private Button previousArrow;

        [SerializeField]
        [Tooltip("Steps to the next ship. Shown only while the ship slot is selected, just right of the previous arrow.")]
        private Button nextArrow;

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

        public event Action<int> ArrowPressed;

        internal Button ShipButton => shipButton;
        internal Button Arrow(int step) => step < 0 ? previousArrow : nextArrow;
        internal HangarStatBar Bar(HangarStat stat) => bars[(int)stat];
        internal string Title => title.text;
        internal string Description => description.text;
        internal string KeystoneName => keystoneName.text;
        internal bool Locked => lockBand.activeSelf;
        internal float BodyAlpha => body.alpha;
        internal float HeadingAlpha => heading.alpha;

        private void Awake()
        {
            if (!title || !description || !heading || !body || !lockBand || !silhouette || !keystoneIcon ||
                !keystoneName || !keystoneDescription || !shipButton || !previousArrow || !nextArrow ||
                bars == null || bars.Length != HangarStats.Count || Array.Exists(bars, bar => !bar))
                throw new InvalidOperationException(
                    "HangarMainDisplayView needs its title, description, heading, body, lock band, silhouette, six bars, the ship button, both arrows, and the keystone's icon, name and description.");
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            foreach (var ship in selection.Ships) silhouettes[ship] = Silhouette(ship);
            if (selection.Ship && !silhouettes.ContainsKey(selection.Ship))
                silhouettes[selection.Ship] = Silhouette(selection.Ship);
            shipButton.onClick.AddListener(() => selection.Select(HangarSlot.Ship));
            previousArrow.onClick.AddListener(() => ArrowPressed?.Invoke(-1));
            nextArrow.onClick.AddListener(() => ArrowPressed?.Invoke(1));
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
            var shipSelected = selection.Selected == HangarSlot.Ship;
            previousArrow.gameObject.SetActive(shipSelected);
            nextArrow.gameObject.SetActive(shipSelected);
            PlaceArrows();
        }

        private IReadOnlyList<Ship> ShipsForRank(Ship ship)
        {
            var ships = selection.Ships;
            for (var i = 0; i < ships.Count; i++)
                if (ships[i] == ship) return ships;
            return new List<Ship>(ships) { ship };
        }

        private void PlaceArrows()
        {
            const float rightLimit = 737f - 36f;
            const float arrowWidth = 48f;
            const float pitch = 56f;
            var previousX = title.rectTransform.anchoredPosition.x + RenderedTitleWidth() + 28f;
            var nextX = previousX + pitch;
            if (nextX + arrowWidth > rightLimit)
            {
                nextX = rightLimit - arrowWidth;
                previousX = nextX - pitch;
            }

            SetAnchoredX(previousArrow, previousX);
            SetAnchoredX(nextArrow, nextX);
        }

        // preferredWidth ignores best-fit; the generator's characters are at the fitted size.
        private float RenderedTitleWidth()
        {
            var settings = title.GetGenerationSettings(title.rectTransform.rect.size);
            var generator = title.cachedTextGenerator;
            generator.Populate(title.text, settings);
            var count = generator.characterCountVisible;
            if (count <= 0) return title.preferredWidth;
            var characters = generator.characters;
            var edge = 0f;
            for (var i = 0; i < count; i++)
            {
                var character = characters[i];
                edge = Mathf.Max(edge, character.cursorPos.x + character.charWidth);
            }

            return edge / title.pixelsPerUnit;
        }

        private static void SetAnchoredX(Button arrow, float x)
        {
            var rect = (RectTransform)arrow.transform;
            var position = rect.anchoredPosition;
            position.x = x;
            rect.anchoredPosition = position;
        }

        private static Texture2D Silhouette(Ship ship)
        {
            var texture = Resources.Load<Texture2D>(SilhouetteFolder + "/" + ship.name);
            if (!texture) throw new InvalidOperationException($"No hangar silhouette for '{ship.name}'.");
            return texture;
        }
    }
}
