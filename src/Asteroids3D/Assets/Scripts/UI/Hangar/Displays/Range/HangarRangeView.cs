using System;
using Combat.Weapons;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// The top glass. It plays the weapon the bottom panel is showing, and keeps playing it while
    /// the knob is on the ship.
    /// </summary>
    public sealed class HangarRangeView : MonoBehaviour
    {
        private const float LockedAlpha = .35f;
        private const float Tick = 10f;
        private const float BarWeight = 5f;
        private const float EndTick = 10f;
        private const float EndWeight = 3f;
        private static readonly Color Navy = new(.012f, .022f, .06f, 1f);

        [SerializeField]
        [Tooltip("Colours, strokes and range-lane geometry for this glass. Tuned on the range look asset.")]
        private RangeLook look;

        [SerializeField]
        [Tooltip("Ink under the mask, from under the readout to just above the floor. The ship and its shots are drawn here, and the mask crops them.")]
        private RangeInk laneInk;

        [SerializeField]
        [Tooltip("Ink for the floor, the reach bar, the readout and the caution triangle. Drawn over the range lane.")]
        private RangeInk frameInk;

        [SerializeField]
        [Tooltip("The reach number, sitting in the reach bar. Cleared when the weapon has no reach.")]
        private Text reachLabel;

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
            if (!look || !laneInk || !frameInk || !reachLabel || !readoutName || !cautionWord || !content ||
                designWidth <= 0f)
                throw new InvalidOperationException(
                    "HangarRangeView needs its look, range-lane ink, frame ink, reach label, readout name, caution word, content and design width.");
            readouts = new RangeReadouts(frameInk, look, designWidth);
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
                DrawFloor(RangeReach.None);
                readoutName.text = "";
                cautionWord.text = "";
                return;
            }

            var compress = scene.Compress;
            var shownLength = scene.ShownLength(compress);
            tau += Time.unscaledDeltaTime;
            if (shownLength > 0f && tau >= shownLength) tau %= shownLength;
            var t = scene.ToSim(tau, compress);
            DrawFloor(scene.Reach());
            scene.DrawLane(laneInk, t, tau);
            readouts.ClearLabel();
            scene.DrawReadout(readouts, t);
            readoutName.text = readouts.Name;
            if (readouts.Name.Length > 0)
            {
                var rect = readoutName.rectTransform;
                rect.pivot = new Vector2(1f, 1f);
                rect.sizeDelta = new Vector2(360f, 22f);
                rect.anchoredPosition = new Vector2(readouts.NameRight, -11f);
            }

            var word = scene.Caution(t);
            if (word == null)
                cautionWord.text = "";
            else
            {
                cautionWord.text = word;
                RangeShapes.CautionTriangle(frameInk, new Vector2(lane.CautionX, 14f), look.Caution);
            }
        }

        private void DrawFloor(RangeReach reach)
        {
            var y = lane.FloorY;
            var start = lane.X(0f);
            frameInk.Stroke(new Vector2(start, y), new Vector2(lane.X(RangeLane.Units), y), look.FrameWeight,
                look.Leader);
            TickAt(0f, y);
            TickAt(look.BandClose, y);
            TickAt(look.BandMid, y);
            TickAt(RangeLane.Units, y);
            if (!reach.Drawn || reach.To <= 0f)
            {
                reachLabel.text = "";
                return;
            }

            var over = reach.To > RangeLane.Units;
            var end = lane.X(Mathf.Min(reach.To, RangeLane.Units));
            frameInk.Stroke(new Vector2(start, y), new Vector2(over ? end - 10f : end, y), BarWeight, look.Blue);
            if (over)
            {
                frameInk.FillPolygon(new[]
                {
                    new Vector2(end + 4f, y),
                    new Vector2(end - 12f, y - 9f),
                    new Vector2(end - 12f, y + 9f),
                }, look.Blue);
            }
            else
                frameInk.Stroke(new Vector2(end, y - EndTick), new Vector2(end, y + EndTick), EndWeight, look.Blue);

            reachLabel.text = reach.Label;
            var width = reachLabel.preferredWidth;
            var labelX = end - (over ? 18f : 9f);
            frameInk.FillRect(labelX - width - 6f, y - 12f, width + 12f, 24f, Navy);
            var rect = reachLabel.rectTransform;
            rect.pivot = new Vector2(1f, .5f);
            rect.sizeDelta = new Vector2(Mathf.Max(width, 1f), 24f);
            rect.anchoredPosition = new Vector2(labelX, -y);
        }

        private void TickAt(float units, float y)
        {
            var x = lane.X(units);
            frameInk.Stroke(new Vector2(x, y), new Vector2(x, y + Tick), look.FrameWeight, look.Leader);
        }
    }
}
