using System;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// One combined panel on the bottom glass. It shows the knob's weapon slot, keeping the
    /// last one while the knob is on the ship, and its tabs select a slot. Stepping is requested
    /// through <see cref="ArrowPressed"/>.
    /// </summary>
    public sealed class HangarWeaponDisplayView : MonoBehaviour
    {
        private const float LockedAlpha = .35f;
        private static readonly Color Ink = new(.84f, .92f, 1f, 1f);
        private static readonly Color Label = new(.62f, .70f, .78f, 1f);
        private static readonly Color LeaderInk = new(.45f, .58f, .68f, 1f);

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
        [Tooltip("The PRIMARY label. Lit while the panel is showing the weapon slot, and dimmed while it is showing ordnance.")]
        private Text primaryTabSlot;

        [SerializeField]
        [Tooltip("The ORDNANCE label. Lit while the panel is showing the ordnance slot, and dimmed while it is showing the weapon.")]
        private Text ordnanceTabSlot;

        [SerializeField]
        [Tooltip("Corner brackets around the primary tab. Shown only while the knob is on the weapon slot.")]
        private GameObject primaryBracket;

        [SerializeField]
        [Tooltip("Corner brackets around the ordnance tab. Shown only while the knob is on the ordnance slot.")]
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
        [Tooltip("The shown pick's catch line, under the description. Cleared while the pick has none.")]
        private Text catchLine;

        [SerializeField]
        [Tooltip("Red triangle beside the catch line. Shown only while the catch line has text.")]
        private GameObject caution;

        [SerializeField]
        [Tooltip("Steps back through the knob's slot. Shown only while the knob is on the weapon or the ordnance.")]
        private Button previous;

        [SerializeField]
        [Tooltip("Steps forward through the knob's slot. Shown only while the knob is on the weapon or the ordnance.")]
        private Button next;

        [SerializeField]
        [Tooltip("Copy, icon and tab brackets on the panel. Fades to 35% while the browsed ship is locked.")]
        private CanvasGroup content;

        private HangarSelection selection;
        private HangarSlot shown = HangarSlot.Weapon;

        public event Action<int> ArrowPressed;

        internal string Title => title.text;
        internal string Description => description.text;
        internal string Catch => catchLine.text;
        internal HangarSlot Shown => shown;
        internal bool Dimmed => content.alpha < 1f;
        internal Button Arrow(int step) => step < 0 ? previous : next;

        internal bool Bracketed(HangarSlot slot) => slot switch
        {
            HangarSlot.Weapon => primaryBracket.activeSelf,
            HangarSlot.Ordnance => ordnanceBracket.activeSelf,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        internal string TabWeapon(HangarSlot slot) => slot switch
        {
            HangarSlot.Weapon => primaryTabWeapon.text,
            HangarSlot.Ordnance => ordnanceTabWeapon.text,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        internal Button Tab(HangarSlot slot) => slot switch
        {
            HangarSlot.Weapon => primaryTab,
            HangarSlot.Ordnance => ordnanceTab,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        private void Awake()
        {
            if (!primaryTab || !ordnanceTab || !primaryTabWeapon || !ordnanceTabWeapon || !primaryTabSlot ||
                !ordnanceTabSlot || !primaryBracket || !ordnanceBracket || !icon || !title || !description ||
                !catchLine || !caution || !previous || !next || !content)
                throw new InvalidOperationException(
                    "HangarWeaponDisplayView needs its primary and ordnance tabs, their slot labels, weapon names and brackets, its icon, title, description, catch line, caution mark, both arrows and content.");
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            primaryTab.onClick.AddListener(() => selection.Select(HangarSlot.Weapon));
            ordnanceTab.onClick.AddListener(() => selection.Select(HangarSlot.Ordnance));
            previous.onClick.AddListener(() => ArrowPressed?.Invoke(-1));
            next.onClick.AddListener(() => ArrowPressed?.Invoke(1));
            selection.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (selection != null) selection.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (selection.Selected == HangarSlot.Weapon || selection.Selected == HangarSlot.Ordnance)
                shown = selection.Selected;

            primaryTabWeapon.text = selection.Label(HangarSlot.Weapon).ToUpperInvariant();
            ordnanceTabWeapon.text = selection.Label(HangarSlot.Ordnance).ToUpperInvariant();
            primaryBracket.SetActive(selection.Selected == HangarSlot.Weapon);
            ordnanceBracket.SetActive(selection.Selected == HangarSlot.Ordnance);
            primaryTabSlot.color = shown == HangarSlot.Weapon ? Label : LeaderInk;
            primaryTabWeapon.color = shown == HangarSlot.Weapon ? Ink : LeaderInk;
            ordnanceTabSlot.color = shown == HangarSlot.Ordnance ? Label : LeaderInk;
            ordnanceTabWeapon.color = shown == HangarSlot.Ordnance ? Ink : LeaderInk;

            var pick = shown == HangarSlot.Ordnance ? selection.Ordnance : selection.Weapon;
            var sprite = pick ? pick.HudIcon : null;
            icon.sprite = sprite;
            icon.enabled = sprite;
            title.text = pick ? pick.DisplayName.ToUpperInvariant() : "";
            description.text = pick ? pick.HangarDescription : "";
            var line = pick ? pick.HangarCatch : "";
            catchLine.text = line;
            caution.SetActive(!string.IsNullOrEmpty(line));
            content.alpha = selection.ShipLocked ? LockedAlpha : 1f;
            var stepping = selection.Selected == HangarSlot.Weapon || selection.Selected == HangarSlot.Ordnance;
            previous.gameObject.SetActive(stepping);
            next.gameObject.SetActive(stepping);
        }
    }
}
