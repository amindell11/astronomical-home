#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons.Mods;
using Loot;
using NUnit.Framework;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Screens
{
    /// <summary>The lull pick screen shows what each offered mod does and where it lands; a key or a click answers it once.</summary>
    [Category("UI")]
    public class LullPickScreenPlayModeTests
    {
        private readonly PlayModeInputTestFixture input = new();
        private readonly List<WeaponMod> made = new();
        private Keyboard keyboard;
        private GameObject root;
        private LullPickScreen screen;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            root = new GameObject("UI");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            foreach (var mod in made) Object.DestroyImmediate(mod);
            made.Clear();
            input.TearDown();
        }

        private WeaponMod Mod(string name, WeaponModField field, float amount)
        {
            var mod = ScriptableObject.CreateInstance<WeaponMod>();
            mod.Configure(name, field, amount);
            made.Add(mod);
            return mod;
        }

        private void Open(int cards)
        {
            if (screen) Object.DestroyImmediate(screen.gameObject);
            var offers = Enumerable.Range(1, cards).Select(i => Mod($"Mod {i}", WeaponModField.Damage, .25f)).ToList();
            screen = LullPickScreen.Create(root.transform, offers, _ => "Lasers", _ => null, null);
        }

        private string Text(string path) => screen.transform.Find(path).GetComponent<Text>().text;

        [Test]
        public void EachCard_ShowsItsModsNameEffectAndLandingWeapon_WithAGlyphOnlyWhereOneIsGiven()
        {
            var glyph = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * .5f);
            var rapid = Mod("Rapid fire", WeaponModField.FireRate, .25f);
            var extra = Mod("Extra missile", WeaponModField.Magazine, 1f);
            screen = LullPickScreen.Create(root.transform, new List<WeaponMod> { rapid, extra },
                mod => mod == extra ? "Missiles" : "Lasers", mod => mod == extra ? glyph : null, null);

            Assert.AreEqual(rapid.DisplayName, Text("Cards/Card1/Body/Name"));
            Assert.AreEqual(rapid.Effect, Text("Cards/Card1/Body/Effect"));
            StringAssert.AreEqualIgnoringCase("Lasers", Text("Cards/Card1/Body/Landing"));
            Assert.IsNull(screen.transform.Find("Cards/Card1/Body/LandingIcon"));
            Assert.AreEqual(extra.DisplayName, Text("Cards/Card2/Body/Name"));
            Assert.AreEqual(extra.Effect, Text("Cards/Card2/Body/Effect"));
            StringAssert.AreEqualIgnoringCase("Missiles", Text("Cards/Card2/Body/Landing"));
            Assert.AreSame(glyph, screen.transform.Find("Cards/Card2/Body/LandingIcon").GetComponent<Image>().sprite);
            Object.DestroyImmediate(glyph);
        }

        [UnityTest]
        public IEnumerator EachKeyAndPadButton_TakesItsOwnCardOrSkips_AndTheFirstAnswerStands()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var answers = new (ButtonControl key, int choice)[]
            {
                (keyboard.digit1Key, 0), (keyboard.digit2Key, 1), (keyboard.digit3Key, 2),
                (keyboard.escapeKey, LullPickScreen.Skip),
                (pad.buttonWest, 0), (pad.buttonNorth, 1), (pad.buttonEast, 2), (pad.buttonSouth, LullPickScreen.Skip),
            };
            for (var i = 0; i < answers.Length; i++)
            {
                Open(cards: 3);
                Assert.IsFalse(screen.Choice.HasValue, "unanswered until a key");
                yield return input.Tap(answers[i].key);
                Assert.AreEqual(answers[i].choice, screen.Choice, $"{answers[i].key.name} answers");
                yield return input.Tap(answers[(i + 1) % answers.Length].key);
                Assert.AreEqual(answers[i].choice, screen.Choice, "the first answer stands");
            }

            Open(cards: 2);
            yield return input.Tap(keyboard.digit3Key);
            Assert.IsFalse(screen.Choice.HasValue, "3 answers nothing with two cards up");
        }

        [UnityTest]
        public IEnumerator Click_ACardOrTheSkip_AnswersLikeItsKey()
        {
            Open(cards: 2);
            yield return null;
            var card = screen.transform.Find("Cards/Card2").GetComponent<Button>();
            Assert.IsTrue(card.targetGraphic.raycastTarget, "the card's overlay takes the click");
            Assert.AreEqual(Navigation.Mode.None, card.navigation.mode, "no gamepad focus to submit a card by accident");
            card.onClick.Invoke();
            Assert.AreEqual(1, screen.Choice, "clicking the second card picks it");

            Open(cards: 2);
            yield return null;
            screen.transform.Find("Skip").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(LullPickScreen.Skip, screen.Choice, "clicking skip skips");
        }

        [UnityTest]
        public IEnumerator ChoicePoint_IsTheChosenCardsCentre()
        {
            Open(cards: 3);
            yield return null;
            Canvas.ForceUpdateCanvases();
            screen.Choose(2);
            var third = screen.ChoicePoint;
            Assert.That(third.x, Is.GreaterThan(.5f), "the third card sits right of centre");
            Assert.That(third.y, Is.EqualTo(.5f).Within(.05f), "the card row is vertically centred");

            Open(cards: 3);
            yield return null;
            Canvas.ForceUpdateCanvases();
            screen.Choose(0);
            Assert.That(screen.ChoicePoint.x, Is.LessThan(.5f), "the first card sits left of centre");
        }

        [UnityTest]
        public IEnumerator EveryPooledEffect_WrapsInsideItsCard()
        {
            var pool = AssetDatabase.LoadAssetAtPath<LullModPool>("Assets/Settings/Weapons/Mods/LullMods.asset");
            Assert.IsNotNull(pool, "the lull pool loads");
            foreach (var mod in pool.mods)
            {
                if (screen) Object.DestroyImmediate(screen.gameObject);
                screen = LullPickScreen.Create(root.transform, new List<LullMod> { mod }, _ => "Lasers", _ => null,
                    null);
                yield return null;

                var effect = screen.transform.Find("Cards/Card1/Body/Effect").GetComponent<Text>();
                Assert.AreEqual(HorizontalWrapMode.Wrap, effect.horizontalOverflow, $"{mod.DisplayName} wraps");
                Assert.That(effect.preferredHeight, Is.LessThanOrEqualTo(effect.rectTransform.rect.height),
                    $"{mod.DisplayName}'s effect fits above the rule");
            }
        }
    }
}
#endif
