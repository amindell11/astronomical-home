#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Game.Player;
using NUnit.Framework;
using Ships.Command;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Prompts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Prompts
{
    [Category("UI")]
    public class FirstRunPromptPlayModeTests : PlayModeWorldFixture
    {
        private const string KeyFontPath = "Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf";
        private const string WordFontPath = "Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf";
        private const float Timeout = 2f;

        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private Mouse mouse;
        private PlayerInputReader reader;
        private GameObject hud;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            hud = new GameObject("Prompts HUD", typeof(RectTransform), typeof(Canvas));
            reader = new PlayerInputReader(_ => Vector3.zero);
            reader.Enable();
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(hud);
            reader.Dispose();
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator EachHint_ShowsOneChip_BelowCenter()
        {
            ShowChip(KeyHint.Thrust, () => false);
            yield return null;
            AssertChip("W/S", "THRUST");

            Clear();
            ShowChip(KeyHint.Aim, () => false);
            yield return null;
            AssertChip("MOUSE", "AIM");

            Clear();
            ShowChip(KeyHint.Strafe, () => false);
            yield return null;
            AssertChip("A/D", "STRAFE");

            Clear();
            ShowChip(KeyHint.Keystone, () => false);
            yield return null;
            AssertChip("SPACE", "BLINK");

            Clear();
            ShowChip(KeyHint.Primary, () => false);
            yield return null;
            AssertChip("LMB", "FIRE LASERS");

            Clear();
            ShowChip(KeyHint.Secondary, () => false);
            yield return null;
            AssertChip("RMB", "FIRE MISSILES");

            Clear();
            ShowChip(KeyHint.Reload, () => false);
            yield return null;
            AssertChip("R", "RELOAD");
        }

        [UnityTest]
        public IEnumerator PressingW_FadesTheThrustChip()
        {
            ShowChip(KeyHint.Thrust, () => false);
            yield return null;
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "W fades the thrust chip");
        }

        [UnityTest]
        public IEnumerator PressingD_FadesTheStrafeChip()
        {
            ShowChip(KeyHint.Strafe, () => false);
            yield return null;
            input.Press(keyboard.dKey);
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "D fades the strafe chip");
        }

        [UnityTest]
        public IEnumerator MovingTheMouse_FadesTheAimChip()
        {
            input.Set(mouse.position, new Vector2(400f, 300f));
            yield return null;
            ShowChip(KeyHint.Aim, () => false);
            yield return null;

            input.Set(mouse.position, new Vector2(410f, 305f));
            yield return null;
            Assert.AreEqual(1, Lines(hud).Length, "a nudge of the mouse is not yet aiming");

            input.Set(mouse.position, new Vector2(500f, 300f));
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "moving the mouse fades the aim chip");
        }

        [UnityTest]
        public IEnumerator PressingSpace_FadesTheKeystoneChip()
        {
            ShowChip(KeyHint.Keystone, () => false);
            yield return null;
            input.Press(keyboard.spaceKey);
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "Space fades the keystone chip");
        }

        [UnityTest]
        public IEnumerator LeftClick_FadesThePrimaryChip_AndRightClickTheSecondary()
        {
            ShowChip(KeyHint.Primary, () => false);
            yield return null;
            input.Press(mouse.leftButton);
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "a left click fades the primary chip");

            ShowChip(KeyHint.Secondary, () => false);
            yield return null;
            input.Press(mouse.rightButton);
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "a right click fades the secondary chip");
        }

        [UnityTest]
        public IEnumerator UsedProbe_SeesTheInput_BeforeAChipIsShown()
        {
            var primary = FirstRunPrompt.UsedProbe(KeyHint.Primary, reader);
            var thrust = FirstRunPrompt.UsedProbe(KeyHint.Thrust, reader);
            Assert.IsFalse(primary());
            Assert.IsFalse(thrust());

            input.Press(mouse.leftButton);
            input.Press(keyboard.wKey);
            yield return null;
            Assert.IsTrue(primary(), "firing is used even with no chip showing");
            Assert.IsTrue(thrust());
        }

        [UnityTest]
        public IEnumerator Dismissal_FadesTheChip()
        {
            var dismissed = false;
            ShowChip(KeyHint.Thrust, () => dismissed);
            yield return null;
            Assert.AreEqual(1, Lines(hud).Length);

            dismissed = true;
            yield return AsyncAssert.WaitUntil(() => Lines(hud).Length == 0, Timeout, "dismissal fades the chip");
        }

        [UnityTest]
        public IEnumerator WaitingChip_StaysHidden_ThenShows()
        {
            var waiting = true;
            ShowChip(KeyHint.Strafe, () => false, () => waiting);
            Assert.AreEqual(0f, Alpha(Lines(hud)[0]), "a chip that waits starts hidden");
            yield return null;
            Assert.AreEqual(0f, Alpha(Lines(hud)[0]), "a chip stays hidden while it waits");

            waiting = false;
            yield return null;
            Assert.AreEqual(1f, Alpha(Lines(hud)[0]), "the chip shows once it stops waiting");
        }

        [UnityTest]
        public IEnumerator DismissedWhileWaiting_GoesUnseen()
        {
            var dismissed = false;
            ShowChip(KeyHint.Keystone, () => dismissed, () => true);
            yield return null;
            Assert.AreEqual(0f, Alpha(Lines(hud)[0]));

            dismissed = true;
            yield return null;
            yield return null;
            Assert.IsEmpty(Lines(hud), "a chip dismissed while it waits goes without showing");
        }

        [UnityTest]
        public IEnumerator KitChips_ShowTheOfferedIcon_AndOtherChipsDoNot()
        {
            var icon = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * .5f);
            try
            {
                foreach (var hint in new[] { KeyHint.Primary, KeyHint.Secondary, KeyHint.Keystone, KeyHint.Thrust })
                {
                    var chip = FirstRunPrompt.Show(hud.transform, TestAssets.Load<Font>(KeyFontPath),
                        TestAssets.Load<Font>(WordFontPath), null, hint, "Blink",
                        new FakeWeapons(WeaponSlot.Primary, WeaponSlot.Secondary) { Sprite = icon },
                        reader, () => false, () => false, icon);
                    yield return null;
                    var image = chip.transform.Find("Icon").GetComponent<Image>();
                    Assert.AreEqual(hint != KeyHint.Thrust, image.enabled);
                    if (image.enabled)
                    {
                        Assert.AreSame(icon, image.sprite);
                        Assert.AreEqual(new Vector2(18f, 18f), image.rectTransform.sizeDelta);
                        Assert.That(image.rectTransform.anchoredPosition.x,
                            Is.LessThan(((RectTransform)chip.transform.Find("Press")).anchoredPosition.x));
                    }
                    Clear();
                    yield return null;
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(icon);
            }
        }

        private void ShowChip(KeyHint hint, Func<bool> dismissed, Func<bool> waiting = null) =>
            FirstRunPrompt.Show(hud.transform, TestAssets.Load<Font>(KeyFontPath), TestAssets.Load<Font>(WordFontPath),
                null, hint, "Blink", new FakeWeapons(WeaponSlot.Primary, WeaponSlot.Secondary), reader, dismissed,
                waiting ?? (() => false));

        private void AssertChip(string key, string action)
        {
            Assert.AreEqual(1, Lines(hud).Length, "one chip at a time");
            var line = Line(key);
            Assert.IsTrue(line, key);
            Assert.AreEqual(action, line.GetComponent<KeyPrompt>().Action);
            var rect = (RectTransform)line.transform;
            Assert.AreEqual(new Vector2(.5f, .37f), rect.anchorMin);
            Assert.AreEqual(rect.anchorMin, rect.anchorMax);
            Assert.AreEqual(Vector2.zero, rect.anchoredPosition);
            Assert.AreEqual(38f, rect.sizeDelta.y);
            Assert.That(line.GetComponent<Image>().color.a, Is.GreaterThan(.9f));
            Assert.AreEqual((Color)new Color32(95, 224, 192, 255),
                line.transform.Find("Key cap").GetComponent<Image>().color);
            Assert.That(line.transform.Find("Key cap/Key").GetComponent<Text>().color.grayscale, Is.LessThan(.15f));
            Assert.AreEqual(16, line.transform.Find("Action").GetComponent<Text>().fontSize);
            Assert.AreEqual(1f, Alpha(line));
        }

        private void Clear()
        {
            foreach (var line in Lines(hud))
                UnityEngine.Object.Destroy(line.gameObject);
        }

        private FirstRunPrompt Line(string key) =>
            Lines(hud).FirstOrDefault(line => line.GetComponent<KeyPrompt>().Key == key);
        private static FirstRunPrompt[] Lines(GameObject root) => root.GetComponentsInChildren<FirstRunPrompt>(true);

        private static float Alpha(FirstRunPrompt line) => line.GetComponent<CanvasGroup>().alpha;

        private sealed class FakeWeapons : IWeaponReadouts
        {
            private readonly WeaponSlot[] slots;

            public FakeWeapons(params WeaponSlot[] slots) => this.slots = slots;

            public IReadOnlyList<WeaponSlot> Slots => slots;

            public string DisplayName(WeaponSlot slot) => slot == WeaponSlot.Primary ? "Lasers" : "Missiles";

            public Sprite Sprite { get; set; }

            public Sprite Icon(WeaponSlot slot) => Sprite;

            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) => Array.Empty<IWeaponReadout>();
        }
    }
}
#endif

