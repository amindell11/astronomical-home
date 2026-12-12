using System;
using Combat.Weapons;
using Ships.Command;
using UI.Hangar.Selection;
using UI.Screens.Windows;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The weapon glass's heading, description and equipped mount tabs. The tabs choose which
    /// slot is shown without changing either mount. The shown tab is a lit plate, the other a
    /// dim outline that brightens under the pointer.
    /// </summary>
    public sealed class HangarWeaponDisplayView : MonoBehaviour
    {
        private const float LockedAlpha = .35f;
        private const float UnshownIconAlpha = .5f;

        [SerializeField]
        [Tooltip("The primary slot's tab, bottom left of the glass.")]
        private SlotTab primaryTab;

        [SerializeField]
        [Tooltip("The ordnance slot's tab, bottom right of the glass.")]
        private SlotTab ordnanceTab;

        [SerializeField]
        [Tooltip("The shown pick's hangar icon. Hidden when that pick has none, and while the shown slot is empty.")]
        private Image icon;

        [SerializeField]
        [Tooltip("The shown pick's name, in capitals. Cleared while the shown slot is empty.")]
        private Text title;

        [SerializeField]
        [Tooltip("The shown pick's hangar description. Cleared while the shown slot is empty.")]
        private Text description;

        [SerializeField]
        [Tooltip("Copy, icon and tabs. Fades to 35% while the browsed ship is locked.")]
        private CanvasGroup content;

        private HangarSelection selection;

        internal string Title => title.text;
        internal string Description => description.text;
        internal WeaponSlot Shown => selection.ShownWeaponSlot;
        internal bool Dimmed => content.alpha < 1f;

        internal bool Lit(WeaponSlot slot) => For(slot).Lit;
        internal string TabWeapon(WeaponSlot slot) => For(slot).Weapon;
        internal Button Tab(WeaponSlot slot) => For(slot).Button;
        internal Color TabFrameColor(WeaponSlot slot) => For(slot).FrameColor;
        internal Color TabIconColor(WeaponSlot slot) => For(slot).IconColor;
        internal Color TabPlateColor(WeaponSlot slot) => For(slot).PlateColor;
        internal HangarTabHover TabHover(WeaponSlot slot) => For(slot).Hover;

        private SlotTab For(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => primaryTab,
            WeaponSlot.Secondary => ordnanceTab,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        private void Awake()
        {
            if (primaryTab == null || !primaryTab.Wired || ordnanceTab == null || !ordnanceTab.Wired || !icon ||
                !title || !description || !content)
                throw new InvalidOperationException(
                    "HangarWeaponDisplayView needs both tabs fully wired, and its icon, title, description and content.");
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            primaryTab.Button.onClick.AddListener(() => selection.SelectWeapon(WeaponSlot.Primary));
            ordnanceTab.Button.onClick.AddListener(() => selection.SelectWeapon(WeaponSlot.Secondary));
            primaryTab.BindHover();
            ordnanceTab.BindHover();
            selection.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            primaryTab.UnbindHover();
            ordnanceTab.UnbindHover();
            if (selection != null) selection.Changed -= Refresh;
        }

        private void Refresh()
        {
            var shown = selection.ShownWeaponSlot;
            primaryTab.Show(shown == WeaponSlot.Primary, selection.Weapon,
                selection.WeaponLabel(WeaponSlot.Primary));
            ordnanceTab.Show(shown == WeaponSlot.Secondary, selection.Ordnance,
                selection.WeaponLabel(WeaponSlot.Secondary));

            var pick = selection.ShownWeapon;
            SetIcon(icon, pick);
            title.text = pick ? pick.DisplayName.ToUpperInvariant() : "";
            description.text = pick ? pick.HangarDescription : "";
            content.alpha = selection.ShipLocked ? LockedAlpha : 1f;
        }

        private static void SetIcon(Image image, WeaponComponent pick)
        {
            image.sprite = pick ? pick.HudIcon : null;
            image.enabled = image.sprite;
        }

        [Serializable]
        private sealed class SlotTab
        {
            private const float RestStroke = 4f;
            private const float HoverStroke = 5f;

            [SerializeField]
            [Tooltip("Clear hit box over the tab. Clicking it shows this slot's weapon on the glass without equipping anything.")]
            private Button button;

            [SerializeField]
            [Tooltip("The tab's chamfered outline. Blue-white while this slot is the shown one, dim leader ink otherwise. Brightens to ink and thickens from 4 to 5 while the pointer is over an unshown tab. Hovering the shown tab changes nothing.")]
            private ChamferedShape frame;

            [SerializeField]
            [Tooltip("Pointer hover listener on this slot tab's hit box. Hovering an unshown tab brightens its outline and weapon name. Hovering the shown tab changes nothing.")]
            private HangarTabHover hover;

            [SerializeField]
            [Tooltip("Filled chamfer behind the tab. Shows a soft blue-white fill while this slot is the shown one, clear otherwise. Takes no clicks.")]
            private Graphic plate;

            [SerializeField]
            [Tooltip("HUD icon of the equipped weapon, in ink. Full strength while this slot is shown or the pointer is over an unshown tab, half faded otherwise. Hidden while the slot is empty or the weapon has no icon.")]
            private Image icon;

            [SerializeField]
            [Tooltip("PRIMARY or SECONDARY below the weapon name. Blue-white while this slot is shown, label grey otherwise.")]
            private Text slotLabel;

            [SerializeField]
            [Tooltip("The equipped weapon's name, in capitals, beside the icon. Reads NONE while the slot is empty. Full ink while this slot is shown or the pointer is over an unshown tab, label grey otherwise.")]
            private Text weapon;

            private bool shown;

            public bool Wired => button && frame && hover && plate && icon && slotLabel && weapon;
            public Button Button => button;
            public bool Lit => shown;
            public Color FrameColor => frame.color;
            public Color IconColor => icon.color;
            public Color PlateColor => plate.color;
            public string Weapon => weapon.text;
            public HangarTabHover Hover => hover;

            public void BindHover() => hover.HoveredChanged += ApplyVisuals;

            public void UnbindHover()
            {
                if (hover) hover.HoveredChanged -= ApplyVisuals;
            }

            public void Show(bool shown, WeaponComponent pick, string label)
            {
                this.shown = shown;
                weapon.text = label.ToUpperInvariant();
                SetIcon(icon, pick);
                ApplyVisuals();
            }

            private void ApplyVisuals()
            {
                var hovered = hover.Hovered;
                var lift = hovered && !shown;
                frame.color = shown ? HangarPalette.BlueWhite : lift ? HangarPalette.Ink : HangarPalette.LeaderInk;
                frame.Stroke = lift ? HoverStroke : RestStroke;
                plate.color = shown ? HangarPalette.SelectedPlate : Color.clear;
                weapon.color = shown || lift ? HangarPalette.Ink : HangarPalette.Label;
                slotLabel.color = shown ? HangarPalette.BlueWhite : HangarPalette.Label;
                var ink = HangarPalette.Ink;
                icon.color = new Color(ink.r, ink.g, ink.b, shown || lift ? 1f : UnshownIconAlpha);
            }
        }
    }
}
