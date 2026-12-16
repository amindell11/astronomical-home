#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Screens;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Screens
{
    [Category("UI")]
    public class SettingsScreenPlayModeTests
    {
        private static readonly string[] Resolutions = { "800 x 600", "1920 x 1080", "2560 x 1440" };

        private readonly PlayModeInputTestFixture input = new();
        private GameObject root;
        private SettingsScreen screen;
        private int sliderCalls;
        private float sliderSeen;
        private int toggleCalls;
        private bool toggleSeen;
        private int choiceCalls;
        private int choiceSeen;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            root = new GameObject("UI");
        }

        [TearDown]
        public void TearDown()
        {
            if (screen) Object.DestroyImmediate(screen.gameObject);
            if (root) Object.DestroyImmediate(root);
            input.TearDown();
        }

        private void Open(float slider, bool toggle, int choice)
        {
            sliderCalls = toggleCalls = choiceCalls = 0;
            screen = SettingsScreen.Create(root.transform, LoadFont(), "SETTINGS", new SettingsRow[]
            {
                SettingsRow.Slider("MASTER", slider, v =>
                {
                    sliderCalls++;
                    sliderSeen = v;
                }),
                SettingsRow.Toggle("TUTORIAL PROMPTS", toggle, on =>
                {
                    toggleCalls++;
                    toggleSeen = on;
                }),
                SettingsRow.Choice("RESOLUTION", Resolutions, choice, i =>
                {
                    choiceCalls++;
                    choiceSeen = i;
                })
            });
        }

        private static Font LoadFont() =>
            TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf");

        private string Text(string path) => Find(path).GetComponent<Text>().text;

        [UnityTest]
        public IEnumerator Opening_ShowsTheLiveValues_AndClosingUntouched_ChangesNothing()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(.5f, false, 1);
            yield return null;

            Assert.AreEqual("50%", Text("Row0/Value"));
            Assert.AreEqual(.5f, Find("Row0/Slider").GetComponent<Slider>().value, 1e-4f);
            Assert.AreEqual("OFF", Text("Row1/Value"));
            Assert.AreEqual(Resolutions[1], Text("Row2/Value"));
            Assert.IsFalse(screen.Closed);

            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(screen.Closed, "Escape closes");
            Assert.AreEqual(0, sliderCalls + toggleCalls + choiceCalls, "nothing was changed");
        }

        [UnityTest]
        public IEnumerator Down_VisitsOnlyRowsThatCanBeChanged()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var changed = new List<string>();
            SettingsRow Row(string name) => SettingsRow.Toggle(name, false, _ => changed.Add(name));
            screen = SettingsScreen.Create(root.transform, LoadFont(), "SETTINGS", new[]
            {
                SettingsRow.Section("SOUND"), Row("A"), SettingsRow.Section("DEVELOPER OPTIONS"), Row("B"), Row("C"),
            });
            yield return null;

            for (var i = 0; i < 4; i++)
            {
                yield return Tap(keyboard.rightArrowKey);
                yield return Tap(keyboard.downArrowKey);
            }

            CollectionAssert.AreEqual(new[] { "A", "B", "C", "C" }, changed,
                "a heading never takes the selection, and the last row keeps it");
        }

        [UnityTest]
        public IEnumerator AButton_FiresOnceByClickOrAnyKey_WhereALinkFiresEveryTime()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var confirms = new ButtonControl[]
            {
                keyboard.enterKey, keyboard.numpadEnterKey, keyboard.spaceKey, gamepad.buttonSouth
            };
            var calls = new int[confirms.Length + 3];
            SettingsRow Unlock(int row, bool done) =>
                SettingsRow.Button("ROW " + row, "UNLOCK", "UNLOCKED", done, () => calls[row]++);
            var clicked = confirms.Length;
            var finished = clicked + 1;
            var link = finished + 1;
            screen = SettingsScreen.Create(root.transform, LoadFont(), "SETTINGS", new[]
            {
                Unlock(0, false), Unlock(1, false), Unlock(2, false), Unlock(3, false),
                Unlock(clicked, false), Unlock(finished, true),
                SettingsRow.Link("MOD OFFERS", "EDIT", () => calls[link]++),
            });
            yield return null;

            yield return Tap(keyboard.leftArrowKey);
            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(0, calls[0], "an arrow never fires a button");
            Assert.AreEqual("UNLOCK", Text("Row0/Value"));

            for (var row = 0; row < confirms.Length; row++)
            {
                screen.Select(row);
                yield return Tap(confirms[row]);
                AssertSpent(row);
                yield return Tap(confirms[row]);
                Assert.AreEqual(1, calls[row], $"{confirms[row].name} fires it once");
            }

            for (var press = 0; press < 2; press++)
                Find($"Row{clicked}/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, calls[clicked], "a click fires it once");
            AssertSpent(clicked);

            AssertSpent(finished);
            screen.Select(finished);
            yield return Tap(keyboard.enterKey);
            Assert.AreEqual(0, calls[finished], "an unlock already done stays done");

            screen.Select(link);
            yield return Tap(keyboard.enterKey);
            yield return Tap(keyboard.enterKey);
            Assert.AreEqual(2, calls[link], "a link opens every time");
            Assert.AreEqual("EDIT", Text($"Row{link}/Value"));
        }

        [UnityTest]
        public IEnumerator Slider_NotifiesOnceAndShowsThePercent()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(.5f, true, 0);
            yield return null;

            Assert.AreEqual("50%", Text("Row0/Value"));
            Find("Row0/Slider").GetComponent<Slider>().value = .4f;
            Assert.AreEqual(1, sliderCalls);
            Assert.AreEqual(.4f, sliderSeen, 1e-4f);
            Assert.AreEqual("40%", Text("Row0/Value"));

            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(2, sliderCalls);
            Assert.AreEqual(Mathf.Clamp01(.4f + .1f), sliderSeen, 1e-4f);
            Assert.AreEqual("50%", Text("Row0/Value"));

            Find("Row0/Slider").GetComponent<Slider>().value = 1f;
            Assert.AreEqual(3, sliderCalls);
            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(3, sliderCalls, "a step that cannot move does not notify");
            Assert.AreEqual("100%", Text("Row0/Value"));

            Find("Row0/Slider").GetComponent<Slider>().value = 0f;
            Assert.AreEqual(4, sliderCalls);
            yield return Tap(keyboard.leftArrowKey);
            Assert.AreEqual(4, sliderCalls, "a step that cannot move does not notify");
            Assert.AreEqual("0%", Text("Row0/Value"));
            Assert.AreEqual(0, toggleCalls + choiceCalls);
        }

        [UnityTest]
        public IEnumerator Toggle_FlipsFromTheControlAndFromEitherKey()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(1f, true, 0);
            yield return null;

            Assert.AreEqual("ON", Text("Row1/Value"));
            Assert.AreEqual(0, toggleCalls);
            Find("Row1/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, toggleCalls);
            Assert.IsFalse(toggleSeen);
            Assert.AreEqual("OFF", Text("Row1/Value"));

            screen.Select(1);
            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(2, toggleCalls);
            Assert.IsTrue(toggleSeen);
            Assert.AreEqual("ON", Text("Row1/Value"));

            yield return Tap(keyboard.leftArrowKey);
            Assert.AreEqual(3, toggleCalls);
            Assert.IsFalse(toggleSeen);
            Assert.AreEqual("OFF", Text("Row1/Value"));
            Assert.AreEqual(0, sliderCalls + choiceCalls);
        }

        [UnityTest]
        public IEnumerator Choice_ClickWraps_KeysClamp()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(1f, true, 0);
            yield return null;

            Assert.AreEqual("800 x 600", Text("Row2/Value"));
            Assert.AreEqual(0, choiceCalls);
            screen.Select(2);

            yield return Tap(keyboard.leftArrowKey);
            Assert.AreEqual(0, choiceCalls, "left on the first option does not wrap");
            Assert.AreEqual("800 x 600", Text("Row2/Value"));

            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(1, choiceCalls);
            Assert.AreEqual(1, choiceSeen);
            Assert.AreEqual("1920 x 1080", Text("Row2/Value"));

            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(2, choiceCalls);
            Assert.AreEqual(2, choiceSeen);
            Assert.AreEqual("2560 x 1440", Text("Row2/Value"));

            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(2, choiceCalls, "right on the last option does not wrap");
            Assert.AreEqual("2560 x 1440", Text("Row2/Value"));

            Find("Row2/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(3, choiceCalls);
            Assert.AreEqual(0, choiceSeen);
            Assert.AreEqual("800 x 600", Text("Row2/Value"));

            Find("Row2/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(4, choiceCalls);
            Assert.AreEqual(1, choiceSeen);
            Assert.AreEqual("1920 x 1080", Text("Row2/Value"));
            Assert.AreEqual(0, sliderCalls + toggleCalls);
        }

        [UnityTest]
        public IEnumerator LongList_DownKeepsTheLastRowInView_AndShowsTheTitle()
        {
            const int count = 30;
            var rows = new SettingsRow[count + 3];
            rows[0] = SettingsRow.Section("WEAPON");
            rows[11] = SettingsRow.Section("KEYSTONE");
            rows[22] = SettingsRow.Section("PASSIVE");
            var choice = 0;
            for (var i = 0; i < rows.Length; i++)
            {
                if (rows[i] != null) continue;
                var index = choice++;
                rows[i] = SettingsRow.Choice("MOD " + index, new[] { "NORMAL", "ALWAYS", "NEVER" }, 0, _ => { });
            }

            var keyboard = InputSystem.AddDevice<Keyboard>();
            screen = SettingsScreen.Create(root.transform, LoadFont(), "MOD OFFERS", rows);
            yield return null;

            Assert.AreEqual("MOD OFFERS", Text("Title"));
            for (var i = 0; i < count - 1; i++)
                yield return Tap(keyboard.downArrowKey);
            yield return null;

            Assert.AreEqual(count - 1, screen.Selected);
            Assert.IsTrue(Find($"Row{count - 1}/Marker").gameObject.activeSelf, "the marker follows the selection");
            Assert.IsFalse(Find("Row0/Marker").gameObject.activeSelf);
            VerticalSpan(Find("Viewport").GetComponent<RectTransform>(), out var viewBottom, out var viewTop);
            VerticalSpan(Find("Row" + (count - 1)).GetComponent<RectTransform>(), out var rowBottom, out var rowTop);
            Assert.LessOrEqual(viewBottom, rowBottom + 1f);
            Assert.GreaterOrEqual(viewTop, rowTop - 1f);
        }

        private Transform Find(string path)
        {
            var slash = path.IndexOf('/');
            var head = slash < 0 ? path : path.Substring(0, slash);
            var node = Named(screen.transform, head);
            return node == null || slash < 0 ? node : node.Find(path.Substring(slash + 1));
        }

        private static Transform Named(Transform root, string name)
        {
            if (root.name == name) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Named(root.GetChild(i), name);
                if (found) return found;
            }
            return null;
        }

        private static void VerticalSpan(RectTransform rect, out float bottom, out float top)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            bottom = corners[0].y;
            top = corners[1].y;
        }

        private void AssertSpent(int row)
        {
            Assert.AreEqual("UNLOCKED", Text("Row" + row + "/Value"));
            Assert.IsFalse(Find("Row" + row + "/Control").GetComponent<Button>().interactable);
        }

        private IEnumerator Tap(ButtonControl control)
        {
            input.Press(control);
            yield return null;
            input.Release(control);
            InputSystem.Update();
        }
    }
}
#endif
