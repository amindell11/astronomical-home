using System;
using Combat.Weapons;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// The animated weapon demonstration inside the weapon glass's inset panel, with the live
    /// readout and caution word on the panel's top edge.
    /// </summary>
    public sealed class HangarRangeView : MonoBehaviour
    {
        private const float LockedAlpha = .35f;
        [SerializeField]
        [Tooltip("Colours, strokes and range-lane geometry for this glass. Tuned on the range look asset.")]
        private RangeLook look;

        [SerializeField]
        [Tooltip("Ink under the range mask. The ship and its shots are drawn here, cropped to the inset panel.")]
        private RangeInk laneInk;

        [SerializeField]
        [Tooltip("Ink for the live readout cells and caution triangle, laid over the inset panel. Its width sets where the readout ends.")]
        private RangeInk frameInk;

        [SerializeField]
        [Tooltip("The readout's name, to the left of its cells. HEAT, ROUNDS, CHARGE or the weapon's rack.")]
        private Text readoutName;

        [SerializeField]
        [Tooltip("The caution word beside the red triangle. Cleared while nothing is locked out.")]
        private Text cautionWord;

        [SerializeField]
        [Tooltip("The whole picture. Fades to 35% while the browsed ship is locked.")]
        private CanvasGroup content;

        [SerializeField]
        [Tooltip("Width of this glass's design layout, in design pixels. Sets how many pixels one game unit of the 60-unit range lane gets. Raising it, with the margins fixed, makes that lane finer.")]
        private float designWidth;

        private HangarSelection selection;
        private WeaponComponent shown;
        private RangeScene scene;
        private RangeLane lane;
        private RangeReadouts readouts;
        private float tau;

        internal RangeScene Scene => scene;

        private void Awake()
        {
            if (!look || !laneInk || !frameInk || !readoutName || !cautionWord || !content ||
                designWidth <= 0f)
                throw new InvalidOperationException(
                    "HangarRangeView needs its look, range-lane ink, frame ink, readout name, caution word, content and design width.");
            readouts = new RangeReadouts(frameInk, look, frameInk.rectTransform.rect.width);
        }

        public void Bind(HangarSelection selection)
        {
            this.selection = selection;
            selection.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (selection != null) selection.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (lane == null) lane = new RangeLane(look, designWidth);
            content.alpha = selection.ShipLocked ? LockedAlpha : 1f;
            var weapon = selection.ShownWeapon;
            if (weapon == shown) return;
            var next = weapon ? RangeScenes.For(weapon, look, lane) : null;
            shown = weapon;
            scene = next;
            tau = 0f;
        }

        private void Update()
        {
            if (selection == null) return;
            laneInk.Clear();
            frameInk.Clear();
            if (scene == null)
            {
                readoutName.text = "";
                cautionWord.text = "";
                return;
            }

            var compress = scene.Compress;
            var shownLength = scene.ShownLength(compress);
            tau += Time.unscaledDeltaTime;
            if (shownLength > 0f && tau >= shownLength) tau %= shownLength;
            var t = scene.ToSim(tau, compress);
            scene.DrawLane(laneInk, t, tau);
            readouts.ClearLabel();
            scene.DrawReadout(readouts, t);
            readoutName.text = readouts.Name;
            if (readouts.Name.Length > 0)
            {
                var rect = readoutName.rectTransform;
                rect.pivot = new Vector2(1f, 1f);
                rect.sizeDelta = new Vector2(360f, 23f);
                rect.anchoredPosition = new Vector2(readouts.NameRight, -14f);
            }

            var word = scene.Caution(t);
            if (word == null)
                cautionWord.text = "";
            else
            {
                cautionWord.text = word;
                RangeShapes.CautionTriangle(frameInk, new Vector2(look.Pad - 4f, 17f), look.Caution);
            }
        }
    }
}
