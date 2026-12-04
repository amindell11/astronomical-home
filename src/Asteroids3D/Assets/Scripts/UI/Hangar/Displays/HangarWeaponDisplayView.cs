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
        [SerializeField]
        [Tooltip("Clear hit box over the primary tab. Clicking it selects the weapon slot.")]
        private Button primaryTab;

        [SerializeField]
        [Tooltip("Clear hit box over the ordnance tab. Clicking it selects the ordnance slot.")]
        private Button ordnanceTab;

        [SerializeField]
        [Tooltip("The weapon slot's current pick, in capitals, on the primary tab. Reads NONE while that slot is empty.")]
        private Text primaryTabWeapon;

        [SerializeField]
        [Tooltip("The ordnance slot's current pick, in capitals, on the ordnance tab. Reads NONE while that slot is empty.")]
        private Text ordnanceTabWeapon;

        [SerializeField]
        [Tooltip("HUD icon of the equipped primary weapon. Hidden while that slot is empty or has no icon.")]
        private Image primaryTabIcon;

        [SerializeField]
        [Tooltip("HUD icon of the equipped ordnance. Hidden while that slot is empty or has no icon.")]
        private Image ordnanceTabIcon;

        [SerializeField]
        [Tooltip("Corner brackets around the primary tab. Shown only while primary is shown.")]
        private GameObject primaryBracket;

        [SerializeField]
        [Tooltip("Corner brackets around the ordnance tab. Shown only while ordnance is shown.")]
        private GameObject ordnanceBracket;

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
        [Tooltip("Copy, icon and tab brackets on the panel. Fades to 35% while the browsed ship is locked.")]
        private CanvasGroup content;

        private HangarSelection selection;

        internal string Title => title.text;
        internal string Description => description.text;
        internal WeaponSlot Shown => selection.ShownWeaponSlot;
        internal bool Dimmed => content.alpha < 1f;

        internal bool Bracketed(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => primaryBracket.activeSelf,
            WeaponSlot.Secondary => ordnanceBracket.activeSelf,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        internal string TabWeapon(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => primaryTabWeapon.text,
            WeaponSlot.Secondary => ordnanceTabWeapon.text,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        internal Button Tab(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => primaryTab,
            WeaponSlot.Secondary => ordnanceTab,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        private void Awake()
        {
            if (!primaryTab || !ordnanceTab || !primaryTabWeapon || !ordnanceTabWeapon || !primaryTabIcon ||
                !ordnanceTabIcon || !primaryBracket || !ordnanceBracket || !icon || !title || !description ||
                !content)
                throw new InvalidOperationException(
                    "HangarWeaponDisplayView needs its primary and ordnance tabs, their equipped icons, weapon names and brackets, its icon, title, description and content.");
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            primaryTab.onClick.AddListener(() => selection.SelectWeapon(WeaponSlot.Primary));
            ordnanceTab.onClick.AddListener(() => selection.SelectWeapon(WeaponSlot.Secondary));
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
            primaryTabWeapon.text = selection.WeaponLabel(WeaponSlot.Primary).ToUpperInvariant();
            ordnanceTabWeapon.text = selection.WeaponLabel(WeaponSlot.Secondary).ToUpperInvariant();
            primaryBracket.SetActive(shown == WeaponSlot.Primary);
            ordnanceBracket.SetActive(shown == WeaponSlot.Secondary);
            SetIcon(primaryTabIcon, selection.Weapon);
            SetIcon(ordnanceTabIcon, selection.Ordnance);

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
    }
}
