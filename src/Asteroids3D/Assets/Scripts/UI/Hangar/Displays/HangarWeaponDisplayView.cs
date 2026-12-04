using System;
using Combat.Weapons;
using Ships.Command;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The weapon glass's heading, description and equipped mount tabs. The tabs and the
    /// physical selector choose which slot is shown without changing either mount.
    /// </summary>
    public sealed class HangarWeaponDisplayView : MonoBehaviour
    {
        private const float LockedAlpha = .35f;
        private const float UnshownIconAlpha = .5f;

        [SerializeField]
        [Tooltip("The primary slot's footer tab.")]
        private SlotTab primaryTab;

        [SerializeField]
        [Tooltip("The ordnance slot's footer tab.")]
        private SlotTab ordnanceTab;

        [SerializeField]
        [Tooltip("The shown pick's hangar icon. Hidden when that pick has none, and while the shown slot is empty.")]
        private Image icon;

        [SerializeField]
        [Tooltip("The shown pick's name, in capitals. Cleared while the shown slot is empty.")]
        private Text title;

        [SerializeField]
        [Tooltip("The shown slot and the pick's place among that slot's offered weapons, as in PRIMARY · 2 / 5. Only the slot shows while the pick is outside the offer.")]
        private Text position;

        [SerializeField]
        [Tooltip("The shown pick's hangar description. Cleared while the shown slot is empty.")]
        private Text description;

        [SerializeField]
        [Tooltip("Copy, icon, panel and tabs. Fades to 35% while the browsed ship is locked.")]
        private CanvasGroup content;

        private HangarSelection selection;

        internal string Title => title.text;
        internal string Position => position.text;
        internal string Description => description.text;
        internal WeaponSlot Shown => selection.ShownWeaponSlot;
        internal bool Dimmed => content.alpha < 1f;

        internal bool Lit(WeaponSlot slot) => For(slot).Lit;
        internal string TabWeapon(WeaponSlot slot) => For(slot).Weapon;
        internal Button Tab(WeaponSlot slot) => For(slot).Button;

        private SlotTab For(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => primaryTab,
            WeaponSlot.Secondary => ordnanceTab,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        private void Awake()
        {
            if (primaryTab == null || !primaryTab.Wired || ordnanceTab == null || !ordnanceTab.Wired || !icon ||
                !title || !position || !description || !content)
                throw new InvalidOperationException(
                    "HangarWeaponDisplayView needs both tabs fully wired, and its icon, title, position, description and content.");
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            primaryTab.Button.onClick.AddListener(() => selection.SelectWeapon(WeaponSlot.Primary));
            ordnanceTab.Button.onClick.AddListener(() => selection.SelectWeapon(WeaponSlot.Secondary));
            selection.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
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
            var slotName = shown == WeaponSlot.Primary ? "PRIMARY" : "ORDNANCE";
            var (index, count) = selection.WeaponPosition(shown);
            position.text = index < 0 ? slotName : $"{slotName} · {index + 1} / {count}";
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
            [SerializeField]
            [Tooltip("Clear hit box over the tab. Clicking it shows this slot's weapon on the glass without equipping anything.")]
            private Button button;

            [SerializeField]
            [Tooltip("The lit fill and its bright top bar. Shown only while this slot is the shown one.")]
            private GameObject lit;

            [SerializeField]
            [Tooltip("The hairline outline. Shown only while the other slot is the shown one.")]
            private GameObject outline;

            [SerializeField]
            [Tooltip("HUD icon of the equipped weapon, half faded while the other slot is shown. Hidden while the slot is empty or the weapon has no icon.")]
            private Image icon;

            [SerializeField]
            [Tooltip("PRIMARY or ORDNANCE above the weapon name. Bright blue while this slot is shown, dim otherwise.")]
            private Text slotLabel;

            [SerializeField]
            [Tooltip("The equipped weapon's name, in capitals. Reads NONE while the slot is empty. Full ink while this slot is shown, label grey otherwise.")]
            private Text weapon;

            public bool Wired => button && lit && outline && icon && slotLabel && weapon;
            public Button Button => button;
            public bool Lit => lit.activeSelf;
            public string Weapon => weapon.text;

            public void Show(bool shown, WeaponComponent pick, string label)
            {
                lit.SetActive(shown);
                outline.SetActive(!shown);
                weapon.text = label.ToUpperInvariant();
                weapon.color = shown ? HangarPalette.Ink : HangarPalette.Label;
                slotLabel.color = shown ? HangarPalette.Accent : HangarPalette.Dim;
                SetIcon(icon, pick);
                icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, shown ? 1f : UnshownIconAlpha);
            }
        }
    }
}
