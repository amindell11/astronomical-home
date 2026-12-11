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
    /// slot is shown without changing either mount. A shown primary reads blue-white; a shown
    /// secondary reads amber. The tab under the pointer thickens its outline and fills softly.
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
        internal Color HeaderIconColor => icon.color;

        internal bool Lit(WeaponSlot slot) => For(slot).Lit;
        internal string TabWeapon(WeaponSlot slot) => For(slot).Weapon;
        internal Button Tab(WeaponSlot slot) => For(slot).Button;
        internal Color TabFrameColor(WeaponSlot slot) => For(slot).FrameColor;
        internal Color TabIconColor(WeaponSlot slot) => For(slot).IconColor;
        internal Color TabHoverFillColor(WeaponSlot slot) => For(slot).HoverFillColor;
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
            primaryTab.Show(shown == WeaponSlot.Primary, false, selection.Weapon,
                selection.WeaponLabel(WeaponSlot.Primary));
            ordnanceTab.Show(shown == WeaponSlot.Secondary, true, selection.Ordnance,
                selection.WeaponLabel(WeaponSlot.Secondary));

            var pick = selection.ShownWeapon;
            SetIcon(icon, pick);
            icon.color = shown == WeaponSlot.Secondary ? HangarPalette.SecondaryIcon : HangarPalette.Ink;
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
            private const float HoverStroke = 6f;

            [SerializeField]
            [Tooltip("Clear hit box over the tab. Clicking it shows this slot's weapon on the glass without equipping anything.")]
            private Button button;

            [SerializeField]
            [Tooltip("The tab's chamfered outline. Blue-white while a primary slot is shown, amber while a secondary slot is shown, dim leader ink otherwise. Thickens and brightens to the hover border while the pointer is over the tab.")]
            private ChamferedShape frame;

            [SerializeField]
            [Tooltip("Pointer hover listener on this slot tab's hit box. Triggers hover highlight on mouseover. Enter lights the outline and fill; exit clears them.")]
            private HangarTabHover hover;

            [SerializeField]
            [Tooltip("Filled chamfer backdrop inside the tab outline. Tints softly while hovered, in the slot's hover fill. Clear while the pointer is elsewhere. It does not take clicks.")]
            private Graphic hoverFill;

            [SerializeField]
            [Tooltip("HUD icon of the equipped weapon. Full strength while this slot is shown or hovered, half faded otherwise. Hidden while the slot is empty or the weapon has no icon. Primary icons stay ink; secondary icons read amber.")]
            private Image icon;

            [SerializeField]
            [Tooltip("PRIMARY or SECONDARY below the weapon name. Takes the slot's accent while that slot is shown, the hover border while the pointer is over it, and label grey otherwise.")]
            private Text slotLabel;

            [SerializeField]
            [Tooltip("The equipped weapon's name, in capitals, beside the icon. Reads NONE while the slot is empty. Full ink while this slot is shown or hovered, label grey otherwise.")]
            private Text weapon;

            private bool shown;
            private bool secondary;

            public bool Wired => button && frame && hover && hoverFill && icon && slotLabel && weapon;
            public Button Button => button;
            public bool Lit => shown;
            public Color FrameColor => frame.color;
            public Color IconColor => icon.color;
            public Color HoverFillColor => hoverFill.color;
            public string Weapon => weapon.text;
            public HangarTabHover Hover => hover;

            public void BindHover() => hover.HoveredChanged += ApplyVisuals;

            public void UnbindHover()
            {
                if (hover) hover.HoveredChanged -= ApplyVisuals;
            }

            public void Show(bool shown, bool secondary, WeaponComponent pick, string label)
            {
                this.shown = shown;
                this.secondary = secondary;
                weapon.text = label.ToUpperInvariant();
                SetIcon(icon, pick);
                ApplyVisuals();
            }

            private void ApplyVisuals()
            {
                var hovered = hover.Hovered;
                Color accent;
                Color dimFrame;
                Color iconBase;
                Color hoverBorder;
                Color hoverFillColor;
                if (secondary)
                {
                    accent = HangarPalette.SecondaryAccent;
                    dimFrame = HangarPalette.SecondaryLeaderInk;
                    iconBase = HangarPalette.SecondaryIcon;
                    hoverBorder = HangarPalette.HoverBorderSecondary;
                    hoverFillColor = HangarPalette.HoverFillSecondary;
                }
                else
                {
                    accent = HangarPalette.BlueWhite;
                    dimFrame = HangarPalette.LeaderInk;
                    iconBase = HangarPalette.Ink;
                    hoverBorder = HangarPalette.HoverBorderPrimary;
                    hoverFillColor = HangarPalette.HoverFillPrimary;
                }

                frame.color = hovered ? hoverBorder : (shown ? accent : dimFrame);
                frame.Stroke = hovered ? HoverStroke : RestStroke;
                hoverFill.color = hovered ? hoverFillColor : Color.clear;
                weapon.color = shown || hovered ? HangarPalette.Ink : HangarPalette.Label;
                slotLabel.color = shown ? accent : (hovered ? hoverBorder : HangarPalette.Label);
                icon.color = new Color(iconBase.r, iconBase.g, iconBase.b, shown || hovered ? 1f : UnshownIconAlpha);
            }
        }
    }
}
