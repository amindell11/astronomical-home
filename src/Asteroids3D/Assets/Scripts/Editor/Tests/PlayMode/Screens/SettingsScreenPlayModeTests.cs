#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Screens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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
            screen = SettingsScreen.Create(root.transform, LoadFont(), new SettingsRow[]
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

        private string Text(string path) => screen.transform.Find(path).GetComponent<Text>().text;

        private RectTransform Rect(string path) => screen.transform.Find(path).GetComponent<RectTransform>();

        [UnityTest]
        public IEnumerator Create_ShowsTheRows_WithoutNotifying()
        {
            Open(.5f, false, 0);
            yield return null;

            Assert.AreEqual("SETTINGS", Text("Title"));
            Assert.AreEqual("MASTER", Text("Row0/Label"));
            Assert.AreEqual("TUTORIAL PROMPTS", Text("Row1/Label"));
            Assert.AreEqual("RESOLUTION", Text("Row2/Label"));
            Assert.AreEqual("50%", Text("Row0/Value"));
            Assert.AreEqual("OFF", Text("Row1/Value"));
            Assert.AreEqual("800 x 600", Text("Row2/Value"));
            Assert.AreEqual("BACK", Text("Back/Option"));
            Assert.AreEqual("ESC", Text("Back/Key"));
            Assert.AreEqual(0, sliderCalls + toggleCalls + choiceCalls, "the given values do not notify");
            Assert.IsFalse(screen.Closed);
            Assert.AreEqual(0, screen.Selected);
            Assert.IsTrue(screen.transform.Find("Row0/Marker").gameObject.activeSelf);
            Assert.IsFalse(screen.transform.Find("Row1/Marker").gameObject.activeSelf);

            Assert.AreEqual(new Vector2(0f, 250f), Rect("Title").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 180f), Rect("Row0").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 136f), Rect("Row1").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 92f), Rect("Row2").anchoredPosition);
            Assert.AreEqual(new Vector2(420f, 38f), Rect("Row0").sizeDelta);
            Assert.AreEqual(new Vector2(0f, 24f), Rect("Back").anchoredPosition);
            Assert.AreEqual(new Vector2(340f, 0f), Rect("Row0/Value").anchoredPosition);
            Assert.AreEqual(new Vector2(66f, 38f), Rect("Row0/Value").sizeDelta);
            Assert.AreEqual(new Vector2(130f, 0f), Rect("Row2/Value").anchoredPosition);
            Assert.AreEqual(new Vector2(276f, 38f), Rect("Row2/Value").sizeDelta);
            Assert.AreEqual(TextAnchor.MiddleRight, Rect("Row2/Value").GetComponent<Text>().alignment);
            Assert.IsNotNull(screen.transform.Find("Row0/Slider"));
            Assert.IsNull(screen.transform.Find("Row0/Control"));
            Assert.AreEqual(new Vector2(130f, 0f), Rect("Row1/Control").anchoredPosition);
            Assert.AreEqual(new Vector2(276f, 38f), Rect("Row1/Control").sizeDelta);
        }

        [UnityTest]
        public IEnumerator Slider_NotifiesOnceAndShowsThePercent()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(.5f, true, 0);
            yield return null;

            Assert.AreEqual("50%", Text("Row0/Value"));
            screen.transform.Find("Row0/Slider").GetComponent<Slider>().value = .4f;
            Assert.AreEqual(1, sliderCalls);
            Assert.AreEqual(.4f, sliderSeen, 1e-4f);
            Assert.AreEqual("40%", Text("Row0/Value"));

            input.Press(keyboard.rightArrowKey);
            yield return null;
            input.Release(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.AreEqual(2, sliderCalls);
            Assert.AreEqual(Mathf.Clamp01(.4f + .1f), sliderSeen, 1e-4f);
            Assert.AreEqual("50%", Text("Row0/Value"));

            screen.transform.Find("Row0/Slider").GetComponent<Slider>().value = 1f;
            Assert.AreEqual(3, sliderCalls);
            input.Press(keyboard.rightArrowKey);
            yield return null;
            input.Release(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.AreEqual(3, sliderCalls, "a step that cannot move does not notify");
            Assert.AreEqual("100%", Text("Row0/Value"));

            screen.transform.Find("Row0/Slider").GetComponent<Slider>().value = 0f;
            Assert.AreEqual(4, sliderCalls);
            input.Press(keyboard.leftArrowKey);
            yield return null;
            input.Release(keyboard.leftArrowKey);
            InputSystem.Update();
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
            screen.transform.Find("Row1/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, toggleCalls);
            Assert.IsFalse(toggleSeen);
            Assert.AreEqual("OFF", Text("Row1/Value"));

            screen.Select(1);
            input.Press(keyboard.rightArrowKey);
            yield return null;
            input.Release(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.AreEqual(2, toggleCalls);
            Assert.IsTrue(toggleSeen);
            Assert.AreEqual("ON", Text("Row1/Value"));

            input.Press(keyboard.leftArrowKey);
            yield return null;
            input.Release(keyboard.leftArrowKey);
            InputSystem.Update();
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

            input.Press(keyboard.leftArrowKey);
            yield return null;
            input.Release(keyboard.leftArrowKey);
            InputSystem.Update();
            Assert.AreEqual(0, choiceCalls, "left on the first option does not wrap");
            Assert.AreEqual("800 x 600", Text("Row2/Value"));

            input.Press(keyboard.rightArrowKey);
            yield return null;
            input.Release(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.AreEqual(1, choiceCalls);
            Assert.AreEqual(1, choiceSeen);
            Assert.AreEqual("1920 x 1080", Text("Row2/Value"));

            input.Press(keyboard.rightArrowKey);
            yield return null;
            input.Release(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.AreEqual(2, choiceCalls);
            Assert.AreEqual(2, choiceSeen);
            Assert.AreEqual("2560 x 1440", Text("Row2/Value"));

            input.Press(keyboard.rightArrowKey);
            yield return null;
            input.Release(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.AreEqual(2, choiceCalls, "right on the last option does not wrap");
            Assert.AreEqual("2560 x 1440", Text("Row2/Value"));

            screen.transform.Find("Row2/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(3, choiceCalls);
            Assert.AreEqual(0, choiceSeen);
            Assert.AreEqual("800 x 600", Text("Row2/Value"));

            screen.transform.Find("Row2/Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(4, choiceCalls);
            Assert.AreEqual(1, choiceSeen);
            Assert.AreEqual("1920 x 1080", Text("Row2/Value"));
            Assert.AreEqual(0, sliderCalls + toggleCalls);
        }

        [UnityTest]
        public IEnumerator Down_MovesTheMarker()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(1f, true, 0);
            yield return null;

            Assert.IsTrue(screen.transform.Find("Row0/Marker").gameObject.activeSelf);
            Assert.IsFalse(screen.transform.Find("Row1/Marker").gameObject.activeSelf);

            input.Press(keyboard.downArrowKey);
            yield return null;
            input.Release(keyboard.downArrowKey);
            InputSystem.Update();

            Assert.AreEqual(1, screen.Selected);
            Assert.IsFalse(screen.transform.Find("Row0/Marker").gameObject.activeSelf);
            Assert.IsTrue(screen.transform.Find("Row1/Marker").gameObject.activeSelf);
            Assert.AreEqual(0, sliderCalls + toggleCalls + choiceCalls, "moving the selection does not change a value");
        }

        [UnityTest]
        public IEnumerator Escape_Closes()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open(1f, true, 0);
            yield return null;

            input.Press(keyboard.escapeKey);
            yield return null;
            input.Release(keyboard.escapeKey);
            InputSystem.Update();
            Assert.IsTrue(screen.Closed);
            Assert.AreEqual(0, sliderCalls + toggleCalls + choiceCalls);
        }

        [UnityTest]
        public IEnumerator Section_IsNotASelectableRow_AndOnlySectionsThrow()
        {
            Assert.Throws<ArgumentException>(() => SettingsScreen.Create(root.transform, LoadFont(),
                new[] { SettingsRow.Section("DEVELOPER OPTIONS") }));
            Assert.Throws<ArgumentException>(() => SettingsScreen.Create(root.transform, LoadFont(),
                new[] { SettingsRow.Section("A"), SettingsRow.Section("B") }));

            var keyboard = InputSystem.AddDevice<Keyboard>();
            screen = SettingsScreen.Create(root.transform, LoadFont(), new[]
            {
                SettingsRow.Toggle("TUTORIAL PROMPTS", false, _ => { }),
                SettingsRow.Section("DEVELOPER OPTIONS"),
                SettingsRow.Toggle("TUTORIAL PROMPTS", true, _ => { }),
            });
            yield return null;

            Assert.AreEqual("DEVELOPER OPTIONS", Text("Section0/Label"));
            Assert.AreEqual(ScreenKit.Muted, screen.transform.Find("Section0/Label").GetComponent<Text>().color);
            Assert.IsNotNull(screen.transform.Find("Section0/Divider"));
            Assert.IsNull(screen.transform.Find("Section0/Marker"));
            Assert.IsNull(screen.transform.Find("Row2"));
            Assert.AreEqual(new Vector2(0f, 180f), Rect("Row0").anchoredPosition);
            Assert.AreEqual(new Vector2(420f, 22f), Rect("Section0").sizeDelta);
            Assert.AreEqual(new Vector2(0f, 140f), Rect("Section0").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 102f), Rect("Row1").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 34f), Rect("Back").anchoredPosition);
            Assert.AreEqual(0, screen.Selected);

            yield return Tap(keyboard.downArrowKey);
            Assert.AreEqual(1, screen.Selected);
            Assert.IsTrue(screen.transform.Find("Row1/Marker").gameObject.activeSelf);
            Assert.IsFalse(screen.transform.Find("Row0/Marker").gameObject.activeSelf);
            screen.Select(8);
            Assert.AreEqual(1, screen.Selected);
            yield return Tap(keyboard.enterKey);
            Assert.AreEqual("ON", Text("Row1/Value"));

            Object.DestroyImmediate(screen.gameObject);
            screen = SettingsScreen.Create(root.transform, LoadFont(), new[]
            {
                SettingsRow.Section("DEVELOPER OPTIONS"),
                SettingsRow.Toggle("TUTORIAL PROMPTS", false, _ => { }),
            });
            yield return null;

            Assert.AreEqual(new Vector2(0f, 180f), Rect("Section0").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 142f), Rect("Row0").anchoredPosition);
            Assert.AreEqual(new Vector2(0f, 74f), Rect("Back").anchoredPosition);
            Assert.IsNull(screen.transform.Find("Row1"));
            Assert.AreEqual(0, screen.Selected);
        }

        [UnityTest]
        public IEnumerator DeveloperRows_ShowTheirTooltipOnHover()
        {
            const string description = "Until the game restarts.";
            screen = SettingsScreen.Create(root.transform, LoadFont(), new[]
            {
                SettingsRow.Section("DEVELOPER OPTIONS"),
                SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", "UNLOCKED", false, () => { }, description),
                SettingsRow.Toggle("RANDOMIZE SECTOR ORDER", true, _ => { }, description),
            });
            yield return null;

            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, screen.GetComponent<CanvasScaler>().screenMatchMode);
            for (var i = 0; i < 2; i++)
            {
                var row = screen.transform.Find("Row" + i);
                var tooltip = row.Find("Tooltip").gameObject;
                var hover = row.GetComponent<EventTrigger>();
                Assert.IsFalse(tooltip.activeSelf);
                Assert.AreEqual(description, tooltip.transform.Find("Text").GetComponent<Text>().text);
                hover.OnPointerEnter(null);
                Assert.IsTrue(tooltip.activeSelf);
                hover.OnPointerExit(null);
                Assert.IsFalse(tooltip.activeSelf);
            }
        }

        [UnityTest]
        public IEnumerator Button_ActivatesOnceFromClickOrKeys_AndIgnoresArrows()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var calls = new int[5];
            screen = SettingsScreen.Create(root.transform, LoadFont(), new[]
            {
                SettingsRow.Button("CLICK", "UNLOCK", "UNLOCKED", false, () => calls[0]++),
                SettingsRow.Button("ENTER", "UNLOCK", "UNLOCKED", false, () => calls[1]++),
                SettingsRow.Button("NUMPAD", "UNLOCK", "UNLOCKED", false, () => calls[2]++),
                SettingsRow.Button("SPACE", "UNLOCK", "UNLOCKED", false, () => calls[3]++),
                SettingsRow.Button("SOUTH", "UNLOCK", "UNLOCKED", false, () => calls[4]++),
            });
            yield return null;

            Assert.AreEqual("UNLOCK", Text("Row0/Value"));
            Assert.AreEqual(ScreenKit.Ink, screen.transform.Find("Row0/Value").GetComponent<Text>().color);
            Assert.AreEqual(new Vector2(130f, 0f), Rect("Row0/Control").anchoredPosition);
            Assert.AreEqual(new Vector2(276f, 38f), Rect("Row0/Control").sizeDelta);
            Assert.AreEqual(new Vector2(130f, 0f), Rect("Row0/Value").anchoredPosition);
            Assert.AreEqual(new Vector2(276f, 38f), Rect("Row0/Value").sizeDelta);

            yield return Tap(keyboard.leftArrowKey);
            yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual(0, calls[0]);
            Assert.AreEqual("UNLOCK", Text("Row0/Value"));

            var clicked = screen.transform.Find("Row0/Control").GetComponent<Button>();
            clicked.onClick.Invoke();
            Assert.AreEqual(1, calls[0]);
            AssertUnlocked(0);
            clicked.onClick.Invoke();
            yield return Tap(keyboard.enterKey);
            yield return Tap(keyboard.leftArrowKey);
            Assert.AreEqual(1, calls[0]);

            yield return Activate(1, keyboard.enterKey);
            Assert.AreEqual(1, calls[1]);
            yield return Tap(keyboard.enterKey);
            Assert.AreEqual(1, calls[1]);

            yield return Activate(2, keyboard.numpadEnterKey);
            Assert.AreEqual(1, calls[2]);
            yield return Tap(keyboard.numpadEnterKey);
            Assert.AreEqual(1, calls[2]);

            yield return Activate(3, keyboard.spaceKey);
            Assert.AreEqual(1, calls[3]);
            yield return Tap(keyboard.spaceKey);
            Assert.AreEqual(1, calls[3]);

            yield return Activate(4, gamepad.buttonSouth);
            Assert.AreEqual(1, calls[4]);
            yield return Tap(gamepad.buttonSouth);
            Assert.AreEqual(1, calls[4]);
            Assert.AreEqual(1, calls[0]);
        }

        [UnityTest]
        public IEnumerator Button_CreatedDone_StartsUnlocked_AndNeverInvokes()
        {
            var calls = 0;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            screen = SettingsScreen.Create(root.transform, LoadFont(), new[]
            {
                SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", "UNLOCKED", true, () => calls++),
            });
            yield return null;

            var button = screen.transform.Find("Row0/Control").GetComponent<Button>();
            Assert.AreEqual("UNLOCKED", Text("Row0/Value"));
            Assert.AreEqual(ScreenKit.Muted, screen.transform.Find("Row0/Value").GetComponent<Text>().color);
            Assert.IsFalse(button.interactable);
            button.onClick.Invoke();
            yield return Tap(keyboard.enterKey);
            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.leftArrowKey);
            Assert.AreEqual(0, calls);
            Assert.AreEqual("UNLOCKED", Text("Row0/Value"));
        }

        private IEnumerator Activate(int row, ButtonControl control)
        {
            screen.Select(row);
            yield return Tap(control);
            AssertUnlocked(row);
        }

        private void AssertUnlocked(int row)
        {
            Assert.AreEqual("UNLOCKED", Text("Row" + row + "/Value"));
            Assert.AreEqual(ScreenKit.Muted, screen.transform.Find("Row" + row + "/Value").GetComponent<Text>().color);
            Assert.IsFalse(screen.transform.Find("Row" + row + "/Control").GetComponent<Button>().interactable);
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
